using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Maktabtuch
{
    /// <summary>
    /// Открытие PDF встроенными средствами Windows (без сторонних библиотек).
    /// Страницы рисуются по одной, когда до них дошли, чтобы большой учебник не занимал память.
    /// </summary>
    public static class PdfService
    {
        private static readonly Dictionary<string, PdfDocument> Docs = new(StringComparer.OrdinalIgnoreCase);

        public static async Task<PdfDocument> OpenAsync(string path)
        {
            if (Docs.TryGetValue(path, out var doc)) return doc;
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
            doc = await PdfDocument.LoadFromFileAsync(file);
            Docs[path] = doc;
            return doc;
        }

        public static async Task<int> PageCountAsync(string path) => (int)(await OpenAsync(path)).PageCount;

        /// <summary>Рисует страницу так, чтобы она чётко смотрелась при заданной высоте в пикселях.</summary>
        public static async Task<ImageSource?> RenderAsync(string path, int pageIndex, double targetHeightPx)
        {
            var doc = await OpenAsync(path);
            if (pageIndex < 0 || pageIndex >= doc.PageCount) return null;
            using var page = doc.GetPage((uint)pageIndex);
            double scale = Math.Min(2.0, Math.Max(0.5, targetHeightPx / Math.Max(1, page.Size.Height)));
            uint height = (uint)Math.Min(3000, page.Size.Height * scale);
            uint width = (uint)(page.Size.Width * height / Math.Max(1, page.Size.Height));

            using var ras = new InMemoryRandomAccessStream();
            var opts = new PdfPageRenderOptions
            {
                DestinationWidth = width,
                DestinationHeight = height,
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255)
            };
            await page.RenderToStreamAsync(ras, opts);

            using var ms = new MemoryStream();
            using (var src = ras.AsStreamForRead())
                await src.CopyToAsync(ms);
            ms.Position = 0;

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        public static bool LooksLikePdf(string path)
        {
            try
            {
                using var fs = File.OpenRead(path);
                var head = new byte[5];
                return fs.Read(head, 0, 5) == 5 && head[0] == '%' && head[1] == 'P' && head[2] == 'D' && head[3] == 'F';
            }
            catch { return false; }
        }
    }
}
