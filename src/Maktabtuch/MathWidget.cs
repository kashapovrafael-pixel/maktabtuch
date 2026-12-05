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
            double v = Power(s, ref i);
            while (i < s.Length && (s[i] == '×' || s[i] == '÷' || s[i] == '⁄'))
            {
                char op = s[i++];
                double r = Power(s, ref i);
                v = op == '×' ? v * r : v / r;
            }
            return v;
        }

        /// <summary>Степени: a², a³, a^n.</summary>
        private static double Power(string s, ref int i)
        {
            double v = Atom(s, ref i);
            while (i < s.Length)
            {
                if (s[i] == '²') { i++; v *= v; }
                else if (s[i] == '³') { i++; v = v * v * v; }
                else if (s[i] == '^') { i++; v = Math.Pow(v, Atom(s, ref i)); }
                else break;
            }
            return v;
        }

        private static double Atom(string s, ref int i)
        {
            if (i < s.Length && s[i] == '−') { i++; return -Power(s, ref i); }
            if (i < s.Length && s[i] == '√') { i++; return Math.Sqrt(Power(s, ref i)); }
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

        /// <summary>Ответ для показа: целое, обыкновенная дробь (если знаменатель небольшой) или десятичная.</summary>
        public static string FormatAnswer(double v)
        {
            if (Math.Abs(v - Math.Round(v)) < 1e-9) return Format(v);
            for (int d = 2; d <= 100; d++)
            {
                double n = v * d;
                if (Math.Abs(n - Math.Round(n)) < 1e-7) return (v < 0 ? "−" : "") + $"{Math.Abs(Math.Round(n))}/{d}";
            }
            return Format(v);
        }

        private static int Gcd(int a, int b) { a = Math.Abs(a); b = Math.Abs(b); while (b != 0) (a, b) = (b, a % b); return Math.Max(1, a); }

        private static string Num(int v) => v < 0 ? "(−" + (-v) + ")" : v.ToString();

        /// <summary>Пример с готовым ответом — для старших классов (уравнения, логарифмы, тригонометрия и т.п.).</summary>
        public static (string text, double answer) GenerateEx(string level, Random r)
        {
            switch (level)
            {
                case "frac":
                {
                    int d1 = r.Next(2, 10), d2 = r.Next(2, 10), n1 = r.Next(1, d1), n2 = r.Next(1, d2);
                    return r.Next(3) switch
                    {
                        0 => ($"{n1}⁄{d1} + {n2}⁄{d2}", (double)n1 / d1 + (double)n2 / d2),
                        1 => ($"{n1}⁄{d1} × {n2}⁄{d2}", (double)n1 / d1 * n2 / d2),
                        _ => ($"{n1}⁄{d1} − {n2}⁄{d2}", (double)n1 / d1 - (double)n2 / d2),
                    };
                }
                case "neg":
                {
                    int a = r.Next(-20, 21), b = r.Next(-20, 21);
                    return r.Next(3) switch
                    {
                        0 => ($"{Num(a)} + {Num(b)}", a + b),
                        1 => ($"{Num(a)} − {Num(b)}", a - b),
                        _ => ($"{Num(a % 10)} × {Num(b % 10)}", (a % 10) * (b % 10)),
                    };
                }
                case "pct":
                {
                    int p = new[] { 5, 10, 15, 20, 25, 30, 40, 50, 75 }[r.Next(9)];
                    int baseV = r.Next(2, 40) * 20;
                    return ($"{p}% " + Loc.T("mathOf") + $" {baseV}", baseV * p / 100.0);
                }
                case "pow":
                {
                    switch (r.Next(4))
                    {
                        case 0: { int a = r.Next(2, 16); return ($"{a}²", a * a); }
                        case 1: { int a = r.Next(2, 6); return ($"{a}³", a * a * a); }
                        case 2: { int a = r.Next(2, 21); return ($"√{a * a}", a); }
                        default: { int a = r.Next(2, 4), n = r.Next(2, 7); return ($"{a}^{n}", Math.Pow(a, n)); }
                    }
                }
                case "eq":
                {
                    int x = r.Next(-9, 13), a = r.Next(2, 10), b = r.Next(-20, 21);
                    string bs = b >= 0 ? $"+ {b}" : $"− {-b}";
                    return ($"{a}x {bs} = {a * x + b};   x =", x);
                }
                case "quad":
                {
                    int x1 = r.Next(-9, 10), x2 = r.Next(-9, 10);
                    while (x2 == x1) x2 = r.Next(-9, 10);
                    int p = -(x1 + x2), q = x1 * x2;
                    string ps = p == 0 ? "" : p > 0 ? $" + {(p == 1 ? "" : p.ToString())}x" : $" − {(p == -1 ? "" : (-p).ToString())}x";
                    string qs = q == 0 ? "" : q > 0 ? $" + {q}" : $" − {-q}";
                    return ($"x²{ps}{qs} = 0;   x " + Loc.T("mathBigRoot") + " =", Math.Max(x1, x2));
                }
                case "hs":
                {
                    switch (r.Next(4))
                    {
                        case 0: { int b = r.Next(2, 6), n = r.Next(1, 5); return ($"log{Sub(b)} {Math.Pow(b, n)}", n); }
                        case 1:
                        {
                            var t = new (string s, double v)[] { ("sin 30°", 0.5), ("cos 60°", 0.5), ("sin 90°", 1), ("cos 0°", 1), ("tg 45°", 1), ("sin 0°", 0), ("cos 90°", 0), ("cos 180°", -1), ("sin 150°", 0.5) };
                            var e = t[r.Next(t.Length)];
                            return (e.s, e.v);
                        }
                        case 2: { int a = r.Next(1, 6), b = r.Next(1, 6); return ($"2^{a} × 2^{b} ÷ 2^{a + b - 1}", 2); }
                        default: { int n = r.Next(2, 6); return ($"{n}! ", Enumerable.Range(1, n).Aggregate(1, (x, y) => x * y)); }
                    }
                }
                default:
                {
                    var t = Normalize(Generate(level, r));
                    return (t, Evaluate(t) ?? 0);
                }
            }
        }

        private static string Sub(int n) => string.Concat(n.ToString().Select(c => (char)('₀' + (c - '0'))));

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
            var first = MathExpr.GenerateEx(level, rnd);
            string example = first.text;
            double? answer = first.answer;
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
            void SetExample(string e, double? ans = null)
            {
                example = ans == null ? MathExpr.Normalize(e) : e;
                answer = ans ?? MathExpr.Evaluate(example);
                expr.Text = example.TrimEnd().EndsWith("=") ? example : example + " =";
                expr.FontSize = expr.Text.Length > 18 ? 44 : 64;
                Reset();
            }
            void NewRandom() { var g = MathExpr.GenerateEx(level, rnd); SetExample(g.text, g.answer); }
            void ShowVerdict(bool ok)
            {
                verdict.Text = ok ? "✓" : "✗";
                verdict.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47)) : new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));
                slot.BorderBrush = verdict.Foreground;
            }
            ink.StrokeCollected += (_, _) => { placeholder.Visibility = Visibility.Collapsed; verdict.Text = ""; };

            async void Check()
            {
                var correct = answer;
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
                ShowVerdict(given != null && Math.Abs(given.Value - correct.Value) < 1e-6 + Math.Abs(correct.Value) * 1e-9);
            }

            void Reveal()
            {
                var correct = answer;
                if (correct == null) return;
                ink.Strokes.Clear();
                placeholder.Visibility = Visibility.Collapsed;
                typed = MathExpr.FormatAnswer(correct.Value);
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
            actions.Children.Add(Btn(Loc.T("mathNext"), NewRandom, glyph: false));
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
            foreach (var (code, key) in new[] { ("add20", "mathAdd20"), ("add100", "mathAdd100"), ("mul", "mathMul"), ("div", "mathDiv"), ("big", "mathBig"),
                ("frac", "mathFrac"), ("neg", "mathNeg"), ("pct", "mathPct"), ("pow", "mathPow"), ("eq", "mathEq"), ("quad", "mathQuad"), ("hs", "mathHs") })
            {
                var c = code;
                var b = Btn(Loc.T(key), () =>
                {
                    level = c;
                    foreach (var (lb, lc) in levelButtons) lb.Tag = lc == level ? "on" : null;
                    NewRandom();
                }, glyph: false);
                b.Height = 46;
                b.Tag = c == level ? "on" : null;
                levelButtons.Add((b, c));
                levels.Children.Add(b);
            }

            // Цифровая клавиатура для ответа
            var keys = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), MaxWidth = 760 };
            foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "−", ",", "/" })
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

namespace Maktabtuch
{
    public static partial class WidgetFactory
    {
        /// <summary>Калькулятор на доске: крупные кнопки, скобки, степень, корень, проценты.</summary>
        public static (FrameworkElement view, Action stop) Calculator()
        {
            string expr = "";
            bool shown = false;
            var display = new TextBlock { FontSize = 44, Foreground = Brushes.White, TextAlignment = TextAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 0, 6, 0) };
            var history = new TextBlock { FontSize = 18, Foreground = new SolidColorBrush(Color.FromRgb(0xA0, 0xA9, 0xB8)), TextAlignment = TextAlignment.Right, Margin = new Thickness(6, 0, 6, 2), MinHeight = 24 };
            var screen = new Border { Background = new SolidColorBrush(Color.FromRgb(0x14, 0x18, 0x1F)), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Margin = new Thickness(3, 0, 3, 8), Width = 400 };
            var sp = new StackPanel();
            sp.Children.Add(history);
            sp.Children.Add(display);
            screen.Child = sp;
            void Show() => display.Text = expr.Length == 0 ? "0" : expr;
            void Press(string k)
            {
                switch (k)
                {
                    case "C": expr = ""; history.Text = ""; break;
                    case "⌫": if (expr.Length > 0) expr = expr[..^1]; break;
                    case "=":
                    {
                        var e = expr.Replace("%", "÷100");
                        var v = MathExpr.Evaluate(e);
                        history.Text = expr + " =";
                        expr = v == null ? "" : MathExpr.Format(v.Value).Replace(" ", "").Replace("-", "−");
                        if (v == null) { display.Text = Loc.T("calcError"); shown = true; return; }
                        shown = true;
                        break;
                    }
                    default:
                        // После результата цифра начинает новое выражение, знак действия продолжает
                        if (shown && (char.IsDigit(k[0]) || k == "√" || k == "(")) expr = "";
                        expr += k;
                        break;
                }
                shown = k == "=";
                Show();
            }
            var keys = new[]
            {
                "C", "(", ")", "⌫",
                "√", "²", "^", "÷",
                "7", "8", "9", "×",
                "4", "5", "6", "−",
                "1", "2", "3", "+",
                "%", "0", ",", "="
            };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Width = 400 };
            foreach (var k in keys)
            {
                var key = k;
                var b = Btn(k, () => Press(key), glyph: false);
                b.MinWidth = 0;
                b.Height = 60;
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                if (k == "=") b.Background = new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0xC0));
                else if (!char.IsDigit(k[0]) && k != ",") b.Background = new SolidColorBrush(Color.FromRgb(0x3D, 0x45, 0x54));
                grid.Children.Add(b);
            }
            var col = new StackPanel();
            col.Children.Add(screen);
            col.Children.Add(grid);
            Show();
            return (Panel(col), () => { });
        }
    }
}
