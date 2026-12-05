using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Maktabtuch.Quiz
{
    /// <summary>
    /// Маленький веб-сервер прямо на панели: ученики подключаются к Wi-Fi класса,
    /// открывают страницу по QR-коду и отвечают с телефона. Интернет не нужен.
    /// </summary>
    public sealed class QuizServer : IDisposable
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

        private readonly QuizData _quiz;
        private readonly object _lock = new();
        private readonly Dictionary<string, StudentResult> _students = new();
        private TcpListener? _listener;
        private readonly CancellationTokenSource _cts = new();

        public int Port { get; private set; }
        public bool Open { get; set; } = true;
        public event Action? Changed;

        public QuizServer(QuizData quiz) { _quiz = quiz; }

        public List<StudentResult> Snapshot()
        {
            lock (_lock) return _students.Values.Select(Clone).ToList();
        }

        private static StudentResult Clone(StudentResult r) => new()
        {
            Id = r.Id, Name = r.Name, Joined = r.Joined, Finished = r.Finished, Score = r.Score,
            Answers = r.Answers.ToDictionary(kv => kv.Key, kv => kv.Value)
        };

        public void Start()
        {
            foreach (var port in new[] { 8090, 8091, 8092, 8093, 8180, 8280 })
            {
                try
                {
                    _listener = new TcpListener(IPAddress.Any, port);
                    _listener.Start();
                    Port = port;
                    break;
                }
                catch (SocketException)
                {
                    _listener = null;
                }
            }
            if (_listener == null) throw new IOException("No free port");
            _ = AcceptLoop();
        }

        public string Url => $"http://{(Hotspot.Active && Hotspot.HotspotIp() is string h ? h : LocalIp())}:{Port}/";

        public static string LocalIp()
        {
            try
            {
                var candidates = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                                n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .Select(n => (n, props: n.GetIPProperties()))
                    .SelectMany(x => x.props.UnicastAddresses
                        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                        .Select(a => (ip: a.Address, hasGateway: x.props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork),
                                      wifi: x.n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                                      virt: x.n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || x.n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase))))
                    .Where(c => !c.ip.ToString().StartsWith("169.254."))
                    .OrderByDescending(c => c.hasGateway)
                    .ThenBy(c => c.virt)
                    .ThenByDescending(c => c.wifi)
                    .ToList();
                if (candidates.Count > 0) return candidates[0].ip.ToString();
            }
            catch { }
            return "127.0.0.1";
        }

        private async Task AcceptLoop()
        {
            while (!_cts.IsCancellationRequested && _listener != null)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
                catch { break; }
                _ = Task.Run(() => Handle(client));
            }
        }

        private async Task Handle(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 10000;
                    client.SendTimeout = 10000;
                    var stream = client.GetStream();
                    var (method, path, body) = await ReadRequest(stream);
                    if (method == null) return;
                    var (status, type, payload) = Route(method, path ?? "/", body);
                    var head = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {payload.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                    var hb = Encoding.ASCII.GetBytes(head);
                    await stream.WriteAsync(hb);
                    await stream.WriteAsync(payload);
                }
                catch { /* обрыв связи с телефоном — не страшно */ }
            }
        }

        internal static async Task<(string? method, string? path, string body)> ReadRequest(NetworkStream s)
        {
            var buf = new byte[65536];
            int len = 0, headerEnd = -1;
            while (headerEnd < 0)
            {
                if (len >= buf.Length) return (null, null, "");
                int n = await s.ReadAsync(buf.AsMemory(len, buf.Length - len));
                if (n <= 0) return (null, null, "");
                len += n;
                for (int i = 3; i < len; i++)
                    if (buf[i - 3] == '\r' && buf[i - 2] == '\n' && buf[i - 1] == '\r' && buf[i] == '\n') { headerEnd = i + 1; break; }
            }
            var header = Encoding.ASCII.GetString(buf, 0, headerEnd);
            var lines = header.Split("\r\n");
            var first = lines[0].Split(' ');
            if (first.Length < 2) return (null, null, "");
            int contentLength = 0;
            foreach (var l in lines)
                if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(l.Substring(15).Trim(), out contentLength);
            contentLength = Math.Min(contentLength, buf.Length - headerEnd);
            while (len - headerEnd < contentLength)
            {
                int n = await s.ReadAsync(buf.AsMemory(len, buf.Length - len));
                if (n <= 0) break;
                len += n;
            }
            var body = Encoding.UTF8.GetString(buf, headerEnd, Math.Max(0, Math.Min(contentLength, len - headerEnd)));
            return (first[0], first[1], body);
        }

        private (string status, string type, byte[] payload) Route(string method, string path, string body)
        {
            var p = path.Split('?')[0];
            if (method == "GET" && (p == "/" || p == "/index.html"))
                return ("200 OK", "text/html; charset=utf-8", StudentPage());
            if (method == "GET" && p == "/api/quiz")
                return Ok(new
                {
                    title = _quiz.Title,
                    lang = Loc.Lang,
                    open = Open,
                    shuffle = _quiz.Shuffle,
                    questions = _quiz.Questions.Select((q, i) => new { index = i, text = q.Text, type = q.Type.ToString(), options = q.Options })
                });
            if (method == "POST" && p == "/api/join")
            {
                var req = JsonSerializer.Deserialize<JoinRequest>(body, Json);
                var name = (req?.Name ?? "").Trim();
                if (name.Length == 0) return Bad();
                if (name.Length > 60) name = name.Substring(0, 60);
                if (!Open) return Ok(new { closed = true });
                StudentResult r;
                lock (_lock)
                {
                    if (_students.Count >= 300) return Bad();
                    r = new StudentResult { Id = Guid.NewGuid().ToString("N"), Name = name };
                    _students[r.Id] = r;
                }
                Changed?.Invoke();
                return Ok(new { id = r.Id });
            }
            if (method == "POST" && p == "/api/submit")
            {
                var req = JsonSerializer.Deserialize<SubmitRequest>(body, Json);
                if (req == null) return Bad();
                int score;
                lock (_lock)
                {
                    if (!_students.TryGetValue(req.Id ?? "", out var r)) return Bad();
                    if (r.Finished != null) return Ok(new { score = r.Score, total = _quiz.Questions.Count, show = _quiz.ShowScoreToStudent });
                    if (!Open) return Ok(new { closed = true });
                    r.Answers = (req.Answers ?? new())
                        .Where(kv => int.TryParse(kv.Key, out int k) && k >= 0 && k < _quiz.Questions.Count)
                        .ToDictionary(kv => int.Parse(kv.Key), kv => kv.Value ?? new StudentAnswer());
                    r.Score = _quiz.Questions.Select((q, i) => q.IsCorrect(r.Answers.GetValueOrDefault(i))).Count(x => x);
                    r.Finished = DateTime.Now;
                    score = r.Score;
                }
                Changed?.Invoke();
                return Ok(new { score, total = _quiz.Questions.Count, show = _quiz.ShowScoreToStudent });
            }
            return ("404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found"));
        }

        private static (string, string, byte[]) Ok(object o) =>
            ("200 OK", "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(o, Json));

        private static (string, string, byte[]) Bad() =>
            ("400 Bad Request", "application/json", Encoding.UTF8.GetBytes("{}"));

        private static byte[]? _page;

        private static byte[] StudentPage()
        {
            if (_page != null) return _page;
            using var s = typeof(QuizServer).Assembly.GetManifestResourceStream("student.html")!;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return _page = ms.ToArray();
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener?.Stop(); } catch { }
        }

        private class JoinRequest { public string? Name { get; set; } }
        private class SubmitRequest
        {
            public string? Id { get; set; }
            public Dictionary<string, StudentAnswer?>? Answers { get; set; }
        }
    }
}
