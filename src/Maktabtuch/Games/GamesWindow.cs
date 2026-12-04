using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Maktabtuch.Quiz;
using static Maktabtuch.Quiz.QuizWindow;

namespace Maktabtuch.Games
{
    /// <summary>Одно задание игры: вопрос (текст или картинка) и варианты ответа.</summary>
    public record GameTask(string Prompt, Func<FrameworkElement>? Visual, string[] Options, int Correct);

    /// <summary>
    /// Игры на скорость для младших классов. До четырёх учеников у доски одновременно:
    /// у каждого своя часть экрана, свои задания и очки. Касания обрабатываются отдельно,
    /// поэтому ученики могут нажимать одновременно.
    /// </summary>
    public class GamesWindow : Window
    {
        private static readonly Color[] PlayerColors =
        {
            Color.FromRgb(0x1E, 0x88, 0xE5), Color.FromRgb(0xFB, 0x8C, 0x00),
            Color.FromRgb(0x43, 0xA0, 0x47), Color.FromRgb(0x8E, 0x24, 0xAA)
        };

        private static readonly (string key, string glyph)[] GameList =
        {
            ("gMath", "➕"), ("gCompare", "⚖"), ("gOdd", "✱"), ("gCount", "●"), ("gLetter", "Аа"), ("gSequence", "…"),
        };

        private string _game = "gMath";
        private int _players = 2;
        private int _seconds = 60;
        private int _level = 1; // 1: 1–2 класс, 2: 3–4 класс
        private readonly List<string> _names = new() { "", "", "", "" };
        private readonly Grid _content = new();
        private DispatcherTimer? _timer;

        public GamesWindow()
        {
            Title = Loc.T("games");
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x27));
            Stylus.SetIsPressAndHoldEnabled(this, false);
            Loaded += (_, _) => FitToOwner(this);
            Closed += (_, _) => _timer?.Stop();
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
            Content = _content;
            ShowSetup();
        }

        // =====================================================================
        //  Выбор игры
        // =====================================================================

        private void ShowSetup()
        {
            _timer?.Stop();
            var root = new DockPanel { Margin = new Thickness(24) };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var close = Btn("", Loc.T("close"), Close, iconOnly: true);
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("games"), Foreground = Fg, FontSize = 34, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            // Настройки внизу: число игроков, время, уровень, старт
            var settings = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            void Group(string title, IEnumerable<(string text, Func<bool> on, Action set)> items)
            {
                settings.Children.Add(new TextBlock { Text = title, Foreground = Muted, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) });
                foreach (var (text, on, set) in items)
                {
                    var b = Btn("", text, () => { set(); ShowSetup(); }, selected: on());
                    b.Margin = new Thickness(0, 4, 6, 4);
                    settings.Children.Add(b);
                }
            }
            Group(Loc.T("gPlayers"), Enumerable.Range(1, 4).Select(n => (n.ToString(), (Func<bool>)(() => _players == n), (Action)(() => _players = n))));
            Group(Loc.T("gTime"), new[] { 30, 60, 90 }.Select(s => ($"{s} " + Loc.T("gSec"), (Func<bool>)(() => _seconds == s), (Action)(() => _seconds = s))));
            Group(Loc.T("gLevel"), new[] { (1, "gLevel1"), (2, "gLevel2") }.Select(l => (Loc.T(l.Item2), (Func<bool>)(() => _level == l.Item1), (Action)(() => _level = l.Item1))));
            var names = Btn("", Loc.T("gNames"), EditNames);
            names.Margin = new Thickness(12, 4, 6, 4);
            settings.Children.Add(names);
            var start = Btn("", Loc.T("gStart"), StartGame, primary: true);
            start.Margin = new Thickness(12, 4, 0, 4);
            settings.Children.Add(start);
            DockPanel.SetDock(settings, Dock.Bottom);
            root.Children.Add(settings);

            // Плитки игр
            var tiles = new UniformGrid3();
            foreach (var (key, glyph) in GameList)
            {
                var k = key;
                bool sel = _game == k;
                var card = new Border
                {
                    CornerRadius = new CornerRadius(18),
                    Background = sel ? Accent : CardBg,
                    Margin = new Thickness(8),
                    Padding = new Thickness(20),
                    Cursor = Cursors.Hand
                };
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = glyph, Foreground = Brushes.White, FontSize = 44, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = Loc.T(k), Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 4) });
                sp.Children.Add(new TextBlock { Text = Loc.T(k + "Desc"), Foreground = sel ? Brushes.White : Muted, FontSize = 16, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
                card.Child = sp;
                OnTap(card, () => { _game = k; ShowSetup(); });
                tiles.Add(card);
            }
            root.Children.Add(tiles.Panel);
            SetScreen(root);
        }

        /// <summary>Для снимков на сборочном сервере.</summary>
        public void StartForPreview(string game, int players)
        {
            _game = game;
            _players = players;
            StartGame();
        }

        private void EditNames()
        {
            for (int i = 0; i < _players; i++)
            {
                var s = Dialog.Prompt(this, Loc.T("gNameOf") + " " + (i + 1), _names[i]);
                if (s == null) return;
                _names[i] = s.Trim();
            }
        }

        private string PlayerName(int i) => string.IsNullOrWhiteSpace(_names[i]) ? Loc.T("gPlayer") + " " + (i + 1) : _names[i];

        private void SetScreen(UIElement e)
        {
            _content.Children.Clear();
            _content.Children.Add(e);
        }

        // =====================================================================
        //  Игра
        // =====================================================================

        private sealed class Zone
        {
            public int Index;
            public int Score;
            public Random Rnd = new();
            public GameTask? Task;
            public bool Locked;
            public TextBlock ScoreText = null!;
            public Border Question = null!;
            public Grid Options = null!;
            public Border Root = null!;
        }

        private void StartGame()
        {
            var zones = new List<Zone>();
            var root = new DockPanel();
            var top = new DockPanel { Margin = new Thickness(16, 10, 16, 6) };
            var stop = Btn("", Loc.T("gStop"), () => Finish(zones));
            DockPanel.SetDock(stop, Dock.Right);
            top.Children.Add(stop);
            var clock = new TextBlock { Foreground = Fg, FontSize = 40, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = Loc.T(_game), Foreground = Muted, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(title, Dock.Left);
            top.Children.Add(title);
            top.Children.Add(clock);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var grid = new Grid { Margin = new Thickness(8) };
            for (int i = 0; i < _players; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var z = new Zone { Index = i, Rnd = new Random(Environment.TickCount + i * 7919) };
                var color = PlayerColors[i];
                var panel = new DockPanel();
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                z.ScoreText = new TextBlock { Text = "0", Foreground = Brushes.White, FontSize = 40, FontWeight = FontWeights.Bold };
                DockPanel.SetDock(z.ScoreText, Dock.Right);
                head.Children.Add(z.ScoreText);
                head.Children.Add(new TextBlock { Text = PlayerName(i), Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                DockPanel.SetDock(head, Dock.Top);
                panel.Children.Add(head);
                z.Options = new Grid { Height = 300 };
                DockPanel.SetDock(z.Options, Dock.Bottom);
                panel.Children.Add(z.Options);
                z.Question = new Border { CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFD)), Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(10) };
                panel.Children.Add(z.Question);
                z.Root = new Border
                {
                    CornerRadius = new CornerRadius(18),
                    Background = new SolidColorBrush(Color.FromArgb(0x55, color.R, color.G, color.B)),
                    BorderBrush = new SolidColorBrush(color),
                    BorderThickness = new Thickness(3),
                    Padding = new Thickness(12),
                    Margin = new Thickness(6),
                    Child = panel
                };
                Grid.SetColumn(z.Root, i);
                grid.Children.Add(z.Root);
                zones.Add(z);
                NextTask(z);
            }
            root.Children.Add(grid);
            SetScreen(root);

            var end = DateTime.Now.AddSeconds(_seconds);
            _timer?.Stop();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _timer.Tick += (_, _) =>
            {
                var left = end - DateTime.Now;
                if (left <= TimeSpan.Zero) { Finish(zones); return; }
                clock.Text = Math.Ceiling(left.TotalSeconds).ToString();
                clock.Foreground = left.TotalSeconds <= 10 ? new SolidColorBrush(Color.FromRgb(0xEF, 0x53, 0x50)) : Fg;
            };
            clock.Text = _seconds.ToString();
            _timer.Start();
        }

        private void NextTask(Zone z)
        {
            var t = GameTasks.Make(_game, _level, z.Rnd, Loc.Lang);
            z.Task = t;
            z.Locked = false;
            FrameworkElement q = t.Visual != null
                ? t.Visual()
                : new Viewbox
                {
                    StretchDirection = StretchDirection.DownOnly,
                    Child = new TextBlock { Text = t.Prompt, FontSize = 64, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x1C, 0x24, 0x30)), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 700 }
                };
            q.HorizontalAlignment = HorizontalAlignment.Center;
            q.VerticalAlignment = VerticalAlignment.Center;
            z.Question.Child = q;

            z.Options.Children.Clear();
            z.Options.RowDefinitions.Clear();
            z.Options.ColumnDefinitions.Clear();
            int n = t.Options.Length;
            int cols = n <= 3 ? n : 2;
            int rows = (n + cols - 1) / cols;
            for (int c = 0; c < cols; c++) z.Options.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < rows; r++) z.Options.RowDefinitions.Add(new RowDefinition());
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var tile = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    Background = new SolidColorBrush(Color.FromRgb(0x2F, 0x35, 0x40)),
                    Margin = new Thickness(5),
                    Child = new Viewbox
                    {
                        StretchDirection = StretchDirection.DownOnly,
                        Margin = new Thickness(6),
                        Child = new TextBlock { Text = t.Options[i], FontSize = 52, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                    }
                };
                Grid.SetColumn(tile, i % cols);
                Grid.SetRow(tile, i / cols);
                OnTap(tile, () => Answer(z, idx, tile));
                z.Options.Children.Add(tile);
            }
        }

        private void Answer(Zone z, int idx, Border tile)
        {
            if (z.Locked || z.Task == null || _timer == null || !_timer.IsEnabled) return;
            z.Locked = true;
            bool ok = idx == z.Task.Correct;
            tile.Background = new SolidColorBrush(ok ? Color.FromRgb(0x43, 0xA0, 0x47) : Color.FromRgb(0xE5, 0x39, 0x35));
            if (ok)
            {
                z.Score++;
                z.ScoreText.Text = z.Score.ToString();
            }
            // После верного ответа — сразу следующее задание, после ошибки — короткая пауза
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ok ? 250 : 900) };
            wait.Tick += (_, _) => { wait.Stop(); if (_timer != null && _timer.IsEnabled) NextTask(z); };
            wait.Start();
        }

        private void Finish(List<Zone> zones)
        {
            _timer?.Stop();
            var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            root.Children.Add(new TextBlock { Text = Loc.T("gResults"), Foreground = Fg, FontSize = 44, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 20) });
            var medals = new[] { "🥇", "🥈", "🥉", "" };
            int place = 0, prevScore = int.MinValue, shown = 0;
            foreach (var z in zones.OrderByDescending(z => z.Score))
            {
                shown++;
                if (z.Score != prevScore) place = shown;
                prevScore = z.Score;
                var color = PlayerColors[z.Index];
                var row = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Background = new SolidColorBrush(Color.FromArgb(0x66, color.R, color.G, color.B)),
                    BorderBrush = new SolidColorBrush(color),
                    BorderThickness = new Thickness(2),
                    Margin = new Thickness(0, 6, 0, 6),
                    Padding = new Thickness(20, 10, 20, 10),
                    MinWidth = 520
                };
                var dp = new DockPanel();
                var score = new TextBlock { Text = z.Score.ToString(), Foreground = Brushes.White, FontSize = 40, FontWeight = FontWeights.Bold };
                DockPanel.SetDock(score, Dock.Right);
                dp.Children.Add(score);
                dp.Children.Add(new TextBlock { Text = $"{place}.  {PlayerName(z.Index)}  {(place <= 3 ? medals[place - 1] : "")}", Foreground = Brushes.White, FontSize = 32, VerticalAlignment = VerticalAlignment.Center });
                row.Child = dp;
                root.Children.Add(row);
            }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
            buttons.Children.Add(Btn("", Loc.T("gAgain"), StartGame, primary: true));
            var other = Btn("", Loc.T("gOther"), ShowSetup);
            other.Margin = new Thickness(10, 0, 0, 0);
            buttons.Children.Add(other);
            var close = Btn("", Loc.T("close"), Close);
            close.Margin = new Thickness(10, 0, 0, 0);
            buttons.Children.Add(close);
            root.Children.Add(buttons);
            SetScreen(root);
        }

        /// <summary>
        /// Нажатие пальцем или мышью. Касания обрабатываем сразу (TouchDown), чтобы несколько учеников
        /// могли нажимать одновременно: обычный Click в WPF срабатывает только для одного касания.
        /// </summary>
        private static void OnTap(UIElement e, Action act)
        {
            e.TouchDown += (_, ev) => { ev.Handled = true; act(); };
            e.MouseLeftButtonDown += (_, ev) => { if (ev.StylusDevice != null) return; ev.Handled = true; act(); };
        }

        /// <summary>Сетка плиток игр: 3 в ряд.</summary>
        private sealed class UniformGrid3
        {
            public readonly System.Windows.Controls.Primitives.UniformGrid Panel = new() { Columns = 3 };
            public void Add(UIElement e) => Panel.Children.Add(e);
        }
    }

    /// <summary>Генераторы заданий для игр.</summary>
    public static class GameTasks
    {
        public static GameTask Make(string game, int level, Random r, string lang) => game switch
        {
            "gCompare" => Compare(level, r),
            "gOdd" => OddOneOut(r, lang),
            "gCount" => Count(level, r),
            "gLetter" => MissingLetter(r, lang),
            "gSequence" => Sequence(level, r),
            _ => MathRace(level, r),
        };

        private static GameTask Choices(string prompt, int answer, Random r, Func<FrameworkElement>? visual = null, int spread = 3)
        {
            var set = new HashSet<int> { answer };
            int guard = 0;
            while (set.Count < 4 && guard++ < 100)
            {
                int d = r.Next(1, spread + 1) * (r.Next(2) == 0 ? -1 : 1);
                if (answer + d >= 0) set.Add(answer + d);
            }
            var opts = set.OrderBy(_ => r.Next()).ToList();
            return new GameTask(prompt, visual, opts.Select(o => o.ToString()).ToArray(), opts.IndexOf(answer));
        }

        private static GameTask MathRace(int level, Random r)
        {
            int max = level == 1 ? 20 : 100;
            switch (r.Next(level == 1 ? 2 : 4))
            {
                case 0: { int a = r.Next(1, max), b = r.Next(1, max - a + 1); return Choices($"{a} + {b}", a + b, r); }
                case 1: { int a = r.Next(2, max + 1), b = r.Next(1, a); return Choices($"{a} − {b}", a - b, r); }
                case 2: { int a = r.Next(2, 10), b = r.Next(2, 10); return Choices($"{a} × {b}", a * b, r, spread: 6); }
                default: { int b = r.Next(2, 10), q = r.Next(2, 10); return Choices($"{b * q} ÷ {b}", q, r); }
            }
        }

        private static GameTask Compare(int level, Random r)
        {
            int max = level == 1 ? 20 : 100;
            string left;
            int lv;
            if (level == 2 && r.Next(2) == 0) { int a = r.Next(1, 50), b = r.Next(1, 50); left = $"{a} + {b}"; lv = a + b; }
            else { lv = r.Next(0, max + 1); left = lv.ToString(); }
            int rv = r.Next(4) == 0 ? lv : Math.Max(0, lv + r.Next(-5, 6));
            var opts = new[] { "<", "=", ">" };
            int correct = lv < rv ? 0 : lv == rv ? 1 : 2;
            return new GameTask($"{left}   ?   {rv}", null, opts, correct);
        }

        private static GameTask Count(int level, Random r)
        {
            int n = r.Next(3, level == 1 ? 11 : 16);
            var colors = new[] { Color.FromRgb(0xE5, 0x39, 0x35), Color.FromRgb(0x1E, 0x88, 0xE5), Color.FromRgb(0x43, 0xA0, 0x47), Color.FromRgb(0xFB, 0x8C, 0x00) };
            var color = colors[r.Next(colors.Length)];
            int seed = r.Next();
            FrameworkElement Visual()
            {
                var rr = new Random(seed);
                var c = new Canvas { Width = 400, Height = 240 };
                var placed = new List<Point>();
                for (int i = 0; i < n; i++)
                {
                    Point p = default;
                    for (int tries = 0; tries < 200; tries++)
                    {
                        p = new Point(rr.Next(30, 370), rr.Next(30, 210));
                        if (placed.All(q => (q - p).Length > 52)) break;
                    }
                    placed.Add(p);
                    var dot = new Ellipse { Width = 42, Height = 42, Fill = new SolidColorBrush(color) };
                    Canvas.SetLeft(dot, p.X - 21); Canvas.SetTop(dot, p.Y - 21);
                    c.Children.Add(dot);
                }
                return new Viewbox { Child = c };
            }
            return Choices("", n, r, Visual, spread: 2);
        }

        private static GameTask Sequence(int level, Random r)
        {
            int[] seq;
            int kind = r.Next(level == 1 ? 2 : 4);
            if (kind == 0) { int a = r.Next(1, 10), d = r.Next(1, level == 1 ? 4 : 10); seq = Enumerable.Range(0, 5).Select(i => a + d * i).ToArray(); }
            else if (kind == 1) { int d = r.Next(1, 4), a = r.Next(5 * d, 30); seq = Enumerable.Range(0, 5).Select(i => a - d * i).ToArray(); }
            else if (kind == 2) { int a = r.Next(1, 4); seq = Enumerable.Range(0, 5).Select(i => a * (1 << i)).ToArray(); }
            else { int a = r.Next(1, 10), p = r.Next(2, 6), m = r.Next(1, p); var l = new List<int> { a }; for (int i = 1; i < 5; i++) l.Add(l[^1] + (i % 2 == 1 ? p : -m)); seq = l.ToArray(); }
            string prompt = string.Join(",  ", seq.Take(4)) + ",  ?";
            return Choices(prompt, seq[4], r, spread: 4);
        }

        private static readonly Dictionary<string, string[][]> Categories = new()
        {
            ["ru"] = new[]
            {
                new[] { "яблоко", "груша", "банан", "слива", "персик", "вишня", "лимон", "арбуз" },
                new[] { "кошка", "собака", "корова", "лошадь", "заяц", "волк", "лиса", "медведь" },
                new[] { "автобус", "поезд", "самолёт", "машина", "корабль", "трамвай", "велосипед" },
                new[] { "ручка", "тетрадь", "книга", "линейка", "пенал", "портфель", "карандаш" },
                new[] { "красный", "синий", "зелёный", "жёлтый", "белый", "чёрный", "оранжевый" },
            },
            ["uz"] = new[]
            {
                new[] { "olma", "nok", "banan", "olxo'ri", "shaftoli", "gilos", "limon", "tarvuz" },
                new[] { "mushuk", "it", "sigir", "ot", "quyon", "bo'ri", "tulki", "ayiq" },
                new[] { "avtobus", "poyezd", "samolyot", "mashina", "kema", "tramvay", "velosiped" },
                new[] { "ruchka", "daftar", "kitob", "chizg'ich", "penal", "portfel", "qalam" },
                new[] { "qizil", "ko'k", "yashil", "sariq", "oq", "qora", "jigarrang" },
            },
            ["en"] = new[]
            {
                new[] { "apple", "pear", "banana", "plum", "peach", "cherry", "lemon", "melon" },
                new[] { "cat", "dog", "cow", "horse", "rabbit", "wolf", "fox", "bear" },
                new[] { "bus", "train", "plane", "car", "ship", "tram", "bicycle" },
                new[] { "pen", "notebook", "book", "ruler", "pencil", "bag", "eraser" },
                new[] { "red", "blue", "green", "yellow", "white", "black", "orange" },
            },
        };

        private static string[][] Cats(string lang) => Categories.TryGetValue(lang, out var c) ? c : Categories["ru"];

        private static GameTask OddOneOut(Random r, string lang)
        {
            var cats = Cats(lang);
            int main = r.Next(cats.Length), other;
            do other = r.Next(cats.Length); while (other == main);
            var items = cats[main].OrderBy(_ => r.Next()).Take(3).ToList();
            var odd = cats[other][r.Next(cats[other].Length)];
            items.Insert(r.Next(4), odd);
            return new GameTask(Loc.T("gOddQ"), null, items.ToArray(), items.IndexOf(odd));
        }

        private static GameTask MissingLetter(Random r, string lang)
        {
            var words = Cats(lang).SelectMany(c => c).Where(w => w.Length >= 4 && w.All(char.IsLetter)).ToList();
            var word = words[r.Next(words.Count)];
            int pos = r.Next(word.Length);
            char letter = word[pos];
            string alphabet = lang switch { "en" => "abcdefghijklmnopqrstuvwxyz", "uz" => "abdefghijklmnopqrstuvxyz", _ => "абвгдеёжзийклмнопрстуфхцчшщыэюя" };
            var opts = new HashSet<char> { letter };
            while (opts.Count < 4) opts.Add(alphabet[r.Next(alphabet.Length)]);
            var list = opts.OrderBy(_ => r.Next()).ToList();
            var prompt = word[..pos] + "_" + word[(pos + 1)..];
            return new GameTask(prompt, null, list.Select(c => c.ToString()).ToArray(), list.IndexOf(letter));
        }
    }
}
