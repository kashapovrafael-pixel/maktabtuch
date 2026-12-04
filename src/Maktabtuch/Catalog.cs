using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Maktabtuch
{
    public class BookEntry
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public int Grade { get; set; }
        public string Subject { get; set; } = "";
        /// <summary>uz, ru, en, kk, kaa, tg, tk, ky</summary>
        public string Lang { get; set; } = "uz";
        public string Url { get; set; } = "";
        public double SizeMb { get; set; }
        public bool UserAdded { get; set; }
    }

    public class CatalogFile
    {
        public int Version { get; set; } = 1;
        public List<BookEntry> Books { get; set; } = new();
    }

    /// <summary>
    /// Каталог учебников. Сами PDF не входят в установщик: они скачиваются по запросу
    /// с сайта, указанного в каталоге, и хранятся в папке пользователя.
    /// </summary>
    public static class Catalog
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, PropertyNameCaseInsensitive = true };

        private static readonly HttpClient Http = CreateHttp();

        private static HttpClient CreateHttp()
        {
            var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("Maktabtuch/0.2");
            return h;
        }

        public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Maktabtuch");
        public static string BooksDir => Path.Combine(DataDir, "Books");
        private static string RemoteCache => Path.Combine(DataDir, "catalog-remote.json");
        private static string UserFile => Path.Combine(App.SettingsDir, "user-books.json");

        public static string LocalPath(BookEntry b) => Path.Combine(BooksDir, b.Id + ".pdf");
        public static bool IsDownloaded(BookEntry b) => File.Exists(LocalPath(b));

        private static List<BookEntry> Read(Stream s) =>
            JsonSerializer.Deserialize<CatalogFile>(s, Json)?.Books ?? new List<BookEntry>();

        private static List<BookEntry> ReadFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return new List<BookEntry>();
                using var fs = File.OpenRead(path);
                return Read(fs);
            }
            catch { return new List<BookEntry>(); }
        }

        public static List<BookEntry> LoadAll()
        {
            var all = new List<BookEntry>();
            try
            {
                using var s = typeof(Catalog).Assembly.GetManifestResourceStream("catalog.json");
                if (s != null) all.AddRange(Read(s));
            }
            catch { /* встроенный список не обязателен */ }
            all.AddRange(ReadFile(RemoteCache));
            var user = ReadFile(UserFile);
            foreach (var u in user) u.UserAdded = true;
            all.AddRange(user);
            foreach (var b in all.Where(b => string.IsNullOrEmpty(b.Id))) b.Id = IdFor(b.Url);
            return all
                .GroupBy(b => b.Id)
                .Select(g => g.Last())
                .OrderBy(b => b.Grade)
                .ThenBy(b => b.Title, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>Скачивает свежий список учебников по адресу из настроек.</summary>
        public static async Task<bool> RefreshAsync()
        {
            var url = Settings.Current.CatalogUrl;
            if (string.IsNullOrWhiteSpace(url)) return false;
            var json = await Http.GetStringAsync(url);
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json))) Read(ms); // проверяем, что это наш формат
            Directory.CreateDirectory(DataDir);
            await File.WriteAllTextAsync(RemoteCache, json);
            return true;
        }

        public static string IdFor(string url)
        {
            var hash = SHA1.HashData(Encoding.UTF8.GetBytes(url.Trim()));
            return "u" + Convert.ToHexString(hash).Substring(0, 12).ToLowerInvariant();
        }

        public static void AddUserBook(BookEntry b)
        {
            var list = ReadFile(UserFile);
            list.RemoveAll(x => x.Id == b.Id);
            list.Add(b);
            Directory.CreateDirectory(App.SettingsDir);
            File.WriteAllText(UserFile, JsonSerializer.Serialize(new CatalogFile { Books = list }, Json));
        }

        public static void RemoveUserBook(BookEntry b)
        {
            var list = ReadFile(UserFile);
            if (list.RemoveAll(x => x.Id == b.Id) > 0)
                File.WriteAllText(UserFile, JsonSerializer.Serialize(new CatalogFile { Books = list }, Json));
        }

        public static async Task DownloadAsync(BookEntry b, IProgress<double> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(BooksDir);
            var target = LocalPath(b);
            var part = target + ".part";
            using (var resp = await Http.GetAsync(b.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                long? total = resp.Content.Headers.ContentLength;
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(part);
                var buf = new byte[81920];
                long done = 0;
                int n;
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    done += n;
                    if (total > 0) progress.Report((double)done / total.Value);
                }
            }
            if (!PdfService.LooksLikePdf(part))
            {
                File.Delete(part);
                throw new InvalidDataException(Loc.T("notPdf"));
            }
            File.Move(part, target, true);
        }

        public static void DeleteDownloaded(BookEntry b)
        {
            try { File.Delete(LocalPath(b)); } catch { /* файл занят — удалим в другой раз */ }
        }
    }
}
