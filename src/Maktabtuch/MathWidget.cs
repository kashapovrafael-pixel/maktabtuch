using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace Maktabtuch
{
    /// <summary>Безопасный разбор и вычисление школьных примеров: + − × ÷, скобки, десятичные дроби.</summary>
    public static class MathExpr
    {
        public static string Normalize(string s) => s.Replace('*', '×').Replace('x', '×').Replace('х', '×').Replace('·', '×')
            .Replace('/', '÷').Replace(':', '÷').Replace('-', '−').Replace('.', ',').Trim().TrimEnd('=', '?', ' ');

        public static double? Evaluate(string text)
        {
            try
            {
                var s = Normalize(text).Replace(" ", "");
                int i = 0;
                double v = Sum(s, ref i);
                return i == s.Length && !double.IsNaN(v) && !double.IsInfinity(v) ? v : null;
            }
            catch { return null; }
        }

        private static double Sum(string s, ref int i)
        {
            double v = Product(s, ref i);
            while (i < s.Length && (s[i] == '+' || s[i] == '−'))
            {
                char op = s[i++];
                double r = Product(s, ref i);
                v = op == '+' ? v + r : v - r;
            }
            return v;
        }

        private static double Product(string s, ref int i)
        {
            double v = Atom(s, ref i);
            while (i < s.Length && (s[i] == '×' || s[i] == '÷'))
            {
                char op = s[i++];
                double r = Atom(s, ref i);
                v = op == '×' ? v * r : v / r;
            }
            return v;
        }

        private static double Atom(string s, ref int i)
        {
            if (i < s.Length && s[i] == '−') { i++; return -Atom(s, ref i); }
            if (i < s.Length && s[i] == '(')
            {
                i++;
                double v = Sum(s, ref i);
                if (i >= s.Length || s[i] != ')') throw new FormatException();
                i++;
                return v;
            }
            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == ',')) i++;
            if (start == i) throw new FormatException();
            return double.Parse(s[start..i].Replace(',', '.'), CultureInfo.InvariantCulture);
        }

        /// <summary>Ответ ученика (распознанный или набранный) в число. Похожие на цифры буквы исправляем.</summary>
        public static double? ParseAnswer(string text)
        {
            var map = new Dictionary<char, char> { ['O'] = '0', ['o'] = '0', ['О'] = '0', ['о'] = '0', ['l'] = '1', ['I'] = '1', ['|'] = '1', ['i'] = '1', ['З'] = '3', ['з'] = '3', ['S'] = '5', ['s'] = '5', ['B'] = '8', ['g'] = '9', ['б'] = '6', ['Б'] = '6', ['-'] = '−', ['—'] = '−', ['.'] = ',' };
            var s = new string(text.Where(c => !char.IsWhiteSpace(c)).Select(c => map.TryGetValue(c, out var r) ? r : c).ToArray());
            return Evaluate(s);
        }

        public static string Format(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.GetCultureInfo("ru-RU"));

        /// <summary>Случайный пример заданного уровня.</summary>
        public static string Generate(string level, Random rnd)
        {
            switch (level)
            {
                case "add20":
                {
                    int a = rnd.Next(1, 20), b = rnd.Next(1, 21 - a);
                    if (rnd.Next(2) == 0) return $"{a} + {b}";
                    int c = a + b;
                    return $"{c} − {b}";
                }
                case "add100":
                {
                    int a = rnd.Next(10, 90), b = rnd.Next(1, 100 - a);
                    return rnd.Next(2) == 0 ? $"{a} + {b}" : $"{a + b} − {a}";
                }
                case "mul":
                    return $"{rnd.Next(2, 10)} × {rnd.Next(2, 10)}";
                case "div":
                {
                    int b = rnd.Next(2, 10), q = rnd.Next(2, 10);
                    return $"{b * q} ÷ {b}";
                }
                default:
                {
                    int a = rnd.Next(100, 900), b = rnd.Next(10, 99);
                    return rnd.Next(3) switch { 0 => $"{a} + {b * 3}", 1 => $"{a} − {b}", _ => $"{b} × {rnd.Next(2, 10)}" };
                }
            }
        }
    }

    public static partial class WidgetFactory
    {
        /// <summary>
        /// Математический пример: «25 × 4 = ?». Ученик пишет ответ в клетке рукой или набирает на кнопках,
        /// «Проверить» показывает, верно ли. Учитель может открыть ответ, задать свой пример или взять случайный.
        /// </summary>
        public static (FrameworkElement view, Action stop) MathExample(Window owner)
        {
            var rnd = new Random();
            string level = "add20";
            string example = MathExpr.Generate(level, rnd);
            string typed = "";

            var expr = new TextBlock { Foreground = Brushes.White, FontSize = 64, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 14, 0) };
            var ink = new InkCanvas
            {
                Background = Brushes.White,
                Width = 260, Height = 110,
                DefaultDrawingAttributes = new DrawingAttributes { Color = Color.FromRgb(0x15, 0x3E, 0x9E), Width = 5, Height = 5, FitToCurve = true }
            };
            Stylus.SetIsPressAndHoldEnabled(ink, false);
            var placeholder = new TextBlock { Text = "?", FontSize = 72, Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0xB8, 0xC4)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            var typedText = new TextBlock { FontSize = 64, Foreground = new SolidColorBrush(Color.FromRgb(0x15, 0x3E, 0x9E)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            var slotGrid = new Grid();
            slotGrid.Children.Add(ink);
            slotGrid.Children.Add(placeholder);
            slotGrid.Children.Add(typedText);
            var slot = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(4), BorderBrush = new SolidColorBrush(Color.FromRgb(0x90, 0xA4, 0xAE)), Child = slotGrid, ClipToBounds = true };
            var verdict = new TextBlock { FontSize = 56, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), MinWidth = 60 };

            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(expr);
            top.Children.Add(slot);
            top.Children.Add(verdict);

            void Reset()
            {
                ink.Strokes.Clear();
                typed = "";
                typedText.Text = "";
                placeholder.Visibility = Visibility.Visible;
                verdict.Text = "";
                slot.BorderBrush = new SolidColorBrush(Color.FromRgb(0x90, 0xA4, 0xAE));
            }
            void SetExample(string e)
            {
                example = MathExpr.Normalize(e);
                expr.Text = example + " =";
                Reset();
            }
            void ShowVerdict(bool ok)
            {
                verdict.Text = ok ? "✓" : "✗";
                verdict.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47)) : new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));
                slot.BorderBrush = verdict.Foreground;
            }
            ink.StrokeCollected += (_, _) => { placeholder.Visibility = Visibility.Collapsed; verdict.Text = ""; };

            async void Check()
            {
                var correct = MathExpr.Evaluate(example);
                if (correct == null) return;
                string answerText = typed;
                if (answerText.Length == 0 && ink.Strokes.Count > 0)
                {
                    try
                    {
                        var lines = await MainWindow.RecognizeAsync(ink.Strokes.ToList());
                        if (lines == null) { Dialog.Info(owner, Loc.T("recNoEngine")); return; }
                        answerText = string.Join("", lines);
                    }
                    catch (Exception ex) { Dialog.Info(owner, ex.Message); return; }
                    typedText.Text = answerText;
                    typedText.FontSize = 30;
                    typedText.VerticalAlignment = VerticalAlignment.Bottom;
                }
                var given = MathExpr.ParseAnswer(answerText);
                ShowVerdict(given != null && Math.Abs(given.Value - correct.Value) < 1e-6);
            }

            void Reveal()
            {
                var correct = MathExpr.Evaluate(example);
                if (correct == null) return;
                ink.Strokes.Clear();
                placeholder.Visibility = Visibility.Collapsed;
                typed = MathExpr.Format(correct.Value);
                typedText.FontSize = 64;
                typedText.VerticalAlignment = VerticalAlignment.Center;
                typedText.Text = typed;
                ShowVerdict(true);
            }

            // Кнопки управления
            var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), MaxWidth = 760 };
            actions.Children.Add(Btn(Loc.T("mathCheck"), Check, glyph: false));
            actions.Children.Add(Btn(Loc.T("mathAnswer"), Reveal, glyph: false));
            actions.Children.Add(Btn("", Reset));
            actions.Children.Add(Btn(Loc.T("mathNext"), () => SetExample(MathExpr.Generate(level, rnd)), glyph: false));
            actions.Children.Add(Btn(Loc.T("mathOwn"), () =>
            {
                var s = Dialog.Prompt(owner, Loc.T("mathOwnPrompt"), example);
                if (s == null) return;
                if (MathExpr.Evaluate(s) == null) { Dialog.Info(owner, Loc.T("mathBad")); return; }
                SetExample(s);
            }, glyph: false));

            // Уровни случайных примеров
            var levels = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), MaxWidth = 760 };
            var levelButtons = new List<(Button b, string code)>();
            foreach (var (code, key) in new[] { ("add20", "mathAdd20"), ("add100", "mathAdd100"), ("mul", "mathMul"), ("div", "mathDiv"), ("big", "mathBig") })
            {
                var c = code;
                var b = Btn(Loc.T(key), () =>
                {
                    level = c;
                    foreach (var (lb, lc) in levelButtons) lb.Tag = lc == level ? "on" : null;
                    SetExample(MathExpr.Generate(level, rnd));
                }, glyph: false);
                b.Height = 46;
                b.Tag = c == level ? "on" : null;
                levelButtons.Add((b, c));
                levels.Children.Add(b);
            }

            // Цифровая клавиатура для ответа
            var keys = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), MaxWidth = 760 };
            foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "−", "," })
            {
                var key = k;
                var b = Btn(key, () =>
                {
                    ink.Strokes.Clear();
                    typed += key;
                    typedText.FontSize = 64;
                    typedText.VerticalAlignment = VerticalAlignment.Center;
                    typedText.Text = typed;
                    placeholder.Visibility = Visibility.Collapsed;
                    verdict.Text = "";
                }, glyph: false);
                b.MinWidth = 54; b.Height = 50;
                keys.Children.Add(b);
            }
            keys.Children.Add(Btn("", () =>
            {
                if (typed.Length > 0) typed = typed[..^1];
                typedText.Text = typed;
                if (typed.Length == 0 && ink.Strokes.Count == 0) placeholder.Visibility = Visibility.Visible;
            }));

            var col = new StackPanel();
            col.Children.Add(top);
            col.Children.Add(actions);
            col.Children.Add(levels);
            col.Children.Add(keys);
            SetExample(example);
            return (Panel(col), () => { });
        }
    }
}
