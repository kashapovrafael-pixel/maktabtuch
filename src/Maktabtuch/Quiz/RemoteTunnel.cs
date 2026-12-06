using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Maktabtuch.Quiz
{
    /// <summary>
    /// Доступ из дома: бесплатный туннель Cloudflare (без аккаунта) открывает страницу панели в интернете
    /// по адресу вида https://слова.trycloudflare.com. Работает, пока программа открыта и есть интернет.
    /// </summary>
    public sealed class RemoteTunnel : IDisposable
    {
        private Process? _proc;
        public string? Url { get; private set; }

        public static string ExePath => Path.Combine(AppContext.BaseDirectory, "cloudflared.exe");
        public static bool Available => File.Exists(ExePath);

        /// <summary>Запустить туннель к локальному порту. Возвращает адрес или null (и текст ошибки).</summary>
        public async Task<(string? url, string? error)> StartAsync(int port)
        {
            if (Url != null) return (Url, null);
            if (!Available) return (null, "cloudflared.exe");
            var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var rx = new Regex(@"https://[a-z0-9-]+\.trycloudflare\.com", RegexOptions.IgnoreCase);
            string lastLine = "";
            try
            {
                _proc = new Process
                {
                    StartInfo = new ProcessStartInfo(ExePath, $"tunnel --no-autoupdate --url http://127.0.0.1:{port}")
                    {
                        UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardError = true, RedirectStandardOutput = true
                    },
                    EnableRaisingEvents = true
                };
                void OnLine(string? line)
                {
                    if (line == null) return;
                    lastLine = line;
                    var m = rx.Match(line);
                    if (m.Success) tcs.TrySetResult(m.Value);
                }
                _proc.ErrorDataReceived += (_, e) => OnLine(e.Data);
                _proc.OutputDataReceived += (_, e) => OnLine(e.Data);
                _proc.Exited += (_, _) => tcs.TrySetResult(null);
                _proc.Start();
                _proc.BeginErrorReadLine();
                _proc.BeginOutputReadLine();
            }
            catch (Exception ex) { return (null, ex.Message); }

            var done = await Task.WhenAny(tcs.Task, Task.Delay(30000));
            var url = done == tcs.Task ? tcs.Task.Result : null;
            if (url == null) { Dispose(); return (null, lastLine.Length > 0 ? lastLine : "timeout"); }
            // Адрес появляется чуть раньше, чем туннель начинает принимать запросы
            await Task.Delay(2500);
            Url = url;
            return (url, null);
        }

        public void Dispose()
        {
            try { if (_proc != null && !_proc.HasExited) _proc.Kill(true); } catch { }
            _proc?.Dispose();
            _proc = null;
            Url = null;
        }
    }
}
