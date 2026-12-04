using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Threading;
using WinInk = Windows.UI.Input.Inking;

namespace Maktabtuch
{
    /// <summary>
    /// Ручка распознавания: учитель пишет от руки, через секунду после последнего штриха
    /// написанное превращается в печатный текст. Используется встроенный в Windows распознаватель (без интернета).
    /// </summary>
    public partial class MainWindow
    {
        private readonly List<Stroke> _recPending = new();
        private DispatcherTimer? _recTimer;
        private bool _recBusy;

        private void InitRecognition()
        {
            _recTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
            _recTimer.Tick += async (_, _) => { _recTimer.Stop(); await RecognizePendingAsync(); };
            Ink.StrokeCollected += (_, e) =>
            {
                if (_tool != Tool.Recognize) return;
                _recPending.Add(e.Stroke);
                _recTimer.Stop();
                _recTimer.Start();
            };
            // Пока учитель продолжает писать, не распознаём
            Ink.PreviewStylusDown += (_, _) => _recTimer?.Stop();
            Ink.PreviewTouchDown += (_, _) => _recTimer?.Stop();
            Ink.PreviewMouseLeftButtonDown += (_, _) => _recTimer?.Stop();
        }

        /// <summary>Распознаёт накопленные штрихи сразу (при смене инструмента или страницы).</summary>
        private void FlushRecognition()
        {
            _recTimer?.Stop();
            if (_recPending.Count > 0) _ = RecognizePendingAsync();
        }

        private async Task RecognizePendingAsync()
        {
            if (_recBusy) return;
            var strokes = _recPending.Where(s => Ink.Strokes.Contains(s)).ToList();
            _recPending.Clear();
            if (strokes.Count == 0) return;
            _recBusy = true;
            try
            {
                var lines = await RecognizeAsync(strokes);
                if (lines == null)
                {
                    ShowToast(Loc.T("recNoEngine"));
                    return;
                }
                var text = string.Join("\n", lines).Trim();
                if (text.Length == 0) return;

                var bounds = new StrokeCollection(strokes).GetBounds();
                double lineHeight = bounds.Height / Math.Max(1, lines.Count);
                double size = Math.Max(18, Math.Min(140, lineHeight * 0.8));

                FlushBatch();
                _batch = new CompositeAction();
                foreach (var s in strokes) if (Ink.Strokes.Contains(s)) Ink.Strokes.Remove(s);
                var color = strokes[0].DrawingAttributes.Color;
                var tb = MakeTextBox(new MktText { X = bounds.X, Y = bounds.Y, Text = text, Size = size, Color = color.ToString() });
                Ink.Children.Add(tb);
                _batch.Actions.Add(new ElementAction(Ink.Children, tb, true));
                FlushBatch();
            }
            catch (Exception ex)
            {
                ShowToast(Loc.T("recNoEngine") + " (" + ex.Message + ")");
            }
            finally
            {
                _recBusy = false;
            }
        }

        /// <summary>Распознавание штрихов. Возвращает строки текста или null, если в Windows нет распознавателя.</summary>
        public static async Task<List<string>?> RecognizeAsync(IList<Stroke> strokes)
        {
            var recognizers = new WinInk.InkRecognizerContainer();
            var list = recognizers.GetRecognizers();
            if (list.Count == 0) return null;
            var chosen = PickRecognizer(list, Loc.Lang);
            if (chosen != null) recognizers.SetDefaultRecognizer(chosen);

            var container = new WinInk.InkStrokeContainer();
            var builder = new WinInk.InkStrokeBuilder();
            foreach (var s in strokes)
            {
                var pts = s.StylusPoints.Select(p => new Windows.Foundation.Point(p.X, p.Y)).ToList();
                if (pts.Count == 1) pts.Add(new Windows.Foundation.Point(pts[0].X + 0.5, pts[0].Y + 0.5));
                container.AddStroke(builder.CreateStroke(pts));
            }
            var results = await recognizers.RecognizeAsync(container, WinInk.InkRecognitionTarget.All);

            // Слова раскладываем по строкам по их положению
            var words = results
                .Select(r => (rect: r.BoundingRect, text: r.GetTextCandidates().FirstOrDefault() ?? ""))
                .Where(w => w.text.Length > 0)
                .OrderBy(w => w.rect.Y)
                .ToList();
            var lines = new List<List<(Windows.Foundation.Rect rect, string text)>>();
            foreach (var w in words)
            {
                var line = lines.FirstOrDefault(l => l.Any(x => w.rect.Y < x.rect.Y + x.rect.Height * 0.6 && x.rect.Y < w.rect.Y + w.rect.Height * 0.6));
                if (line == null) lines.Add(line = new());
                line.Add(w);
            }
            return lines.Select(l => string.Join(" ", l.OrderBy(x => x.rect.X).Select(x => x.text))).ToList();
        }

        /// <summary>Подбирает распознаватель под язык программы. Для узбекского (латиница) подходит турецкий или английский.</summary>
        private static WinInk.InkRecognizer? PickRecognizer(IReadOnlyList<WinInk.InkRecognizer> list, string lang)
        {
            string[] wanted = lang switch
            {
                "ru" => new[] { "Рус", "Russian", "ru-" },
                "uz" => new[] { "Uzbek", "O'zbek", "Turk", "Türk", "English", "Англ" },
                _ => new[] { "English", "Англ" }
            };
            foreach (var w in wanted)
            {
                var r = list.FirstOrDefault(x => x.Name.Contains(w, StringComparison.OrdinalIgnoreCase));
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Список распознавателей, установленных в Windows (для проверки на сборочном сервере).</summary>
        public static string RecognizerNames()
        {
            try { return string.Join("\n", new WinInk.InkRecognizerContainer().GetRecognizers().Select(r => r.Name)); }
            catch (Exception ex) { return "error: " + ex.Message; }
        }
    }
}
