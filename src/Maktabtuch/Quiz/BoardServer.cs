using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Maktabtuch.Quiz
{
    /// <summary>Линия на общей доске. Координаты — целые 0…10000 по ширине и высоте доски.</summary>
    public class SharedStroke
    {
        public int V { get; set; }
        public string T { get; set; } = "add"; // add, del
        public int Id { get; set; }
        public int[] P { get; set; } = Array.Empty<int>();
        public string C { get; set; } = "#000000";
        public double W { get; set; } // толщина в долях ширины × 10000
        public bool H { get; set; }   // маркер (полупрозрачный)
        public string? Sid { get; set; } // метка линии ученика, чтобы он убрал свой черновик
    }

    /// <summary>
    /// Совместная доска по Wi-Fi: ученики открывают страницу по QR-коду, видят всё, что пишет учитель,
    /// и могут рисовать сами — их линии появляются на доске панели. Интернет не нужен.
    /// </summary>
    public sealed class BoardServer : IDisposable
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

        private readonly object _lock = new();
        private readonly List<SharedStroke> _ops = new();
        private readonly Dictionary<string, DateTime> _clients = new();
        private int _version, _resetVersion;
        private double _aspect = 16.0 / 9;
        private TcpListener? _listener;
        private readonly CancellationTokenSource _cts = new();

        public int Port { get; private set; }
        public bool AllowDraw { get; set; } = true;
        public string Url => $"http://{(Hotspot.Active && Hotspot.HotspotIp() is string h ? h : QuizServer.LocalIp())}:{Port}/";

        /// <summary>Ученик нарисовал линию (вызывается не в потоке окна).</summary>
        public event Action<SharedStroke>? StrokeReceived;

        public int Connected
        {
            get { lock (_lock) return _clients.Count(c => (DateTime.UtcNow - c.Value).TotalSeconds < 6); }
        }

        public void Start()
        {
            foreach (var port in new[] { 8095, 8096, 8097, 8098, 8185, 8285 })
            {
                try { _listener = new TcpListener(IPAddress.Any, port); _listener.Start(); Port = port; break; }
                catch (SocketException) { _listener = null; }
            }
            if (_listener == null) throw new IOException("No free port");
            _ = AcceptLoop();
        }

        // ---------- Изменения со стороны учителя ----------

        /// <summary>Новая страница или очистка: ученики начинают с чистого листа.</summary>
        public void Reset(double aspect, IEnumerable<SharedStroke> strokes)
        {
            lock (_lock)
            {
                _ops.Clear();
                _aspect = aspect;
                _resetVersion = ++_version;
                foreach (var s in strokes) { s.V = ++_version; s.T = "add"; _ops.Add(s); }
            }
        }

        public void Add(SharedStroke s)
        {
            lock (_lock) { s.V = ++_version; s.T = "add"; _ops.Add(s); }
        }

        public void Remove(int id)
        {
            lock (_lock)
            {
                // Убираем линию из истории, чтобы новые ученики её не получали
                _ops.RemoveAll(o => o.Id == id && o.T == "add");
                _ops.Add(new SharedStroke { V = ++_version, T = "del", Id = id });
            }
        }

        public void SetAspect(double aspect)
        {
            lock (_lock)
            {
                if (Math.Abs(aspect - _aspect) < 0.01) return;
                _aspect = aspect;
                _resetVersion = ++_version; // ученикам нужно перерисовать всё
            }
        }

        // ---------- HTTP ----------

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
                    var (method, path, body) = await QuizServer.ReadRequest(stream);
                    if (method == null) return;
                    var (status, type, payload) = Route(method, path ?? "/", body);
                    var head = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {payload.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
                    await stream.WriteAsync(payload);
                }
                catch { }
            }
        }

        private static Dictionary<string, string> Query(string path)
        {
            var d = new Dictionary<string, string>();
            int q = path.IndexOf('?');
            if (q < 0) return d;
            foreach (var part in path[(q + 1)..].Split('&'))
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2) d[kv[0]] = Uri.UnescapeDataString(kv[1]);
            }
            return d;
        }

        private (string, string, byte[]) Route(string method, string path, string body)
        {
            var p = path.Split('?')[0];
            if (method == "GET" && (p == "/" || p == "/index.html"))
                return ("200 OK", "text/html; charset=utf-8", Page());
            if (method == "GET" && p == "/api/board")
            {
                var q = Query(path);
                int.TryParse(q.GetValueOrDefault("since", "0"), out int since);
                var cid = q.GetValueOrDefault("cid", "");
                lock (_lock)
                {
                    if (cid.Length is > 0 and < 40 && (_clients.ContainsKey(cid) || _clients.Count < 200)) _clients[cid] = DateTime.UtcNow;
                    bool reset = since < _resetVersion || since > _version;
                    var ops = reset ? _ops.Where(o => o.T == "add").ToList() : _ops.Where(o => o.V > since).ToList();
                    return Ok(new { v = _version, reset, aspect = _aspect, draw = AllowDraw, lang = Loc.Lang, ops });
                }
            }
            if (method == "POST" && p == "/api/draw")
            {
                if (!AllowDraw) return Ok(new { ok = false });
                var s = JsonSerializer.Deserialize<SharedStroke>(body, Json);
                if (s == null || s.P.Length < 2 || s.P.Length > 4000) return Bad();
                s.W = Math.Max(5, Math.Min(400, s.W));
                if (s.C.Length != 7 || s.C[0] != '#') s.C = "#1565C0";
                StrokeReceived?.Invoke(s);
                return Ok(new { ok = true });
            }
            return ("404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found"));
        }

        private static (string, string, byte[]) Ok(object o) =>
            ("200 OK", "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(o, Json));

        private static (string, string, byte[]) Bad() =>
            ("400 Bad Request", "application/json", Encoding.UTF8.GetBytes("{}"));

        private static byte[]? _page;

        private static byte[] Page()
        {
            if (_page != null) return _page;
            using var s = typeof(BoardServer).Assembly.GetManifestResourceStream("board.html")!;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return _page = ms.ToArray();
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener?.Stop(); } catch { }
        }
    }
}
