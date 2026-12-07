using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Media.Animation;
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
            ("gAlgebra", "x²"), ("gPhys", "⚡"), ("gChem", "⚗"),
        };

        private string _game = "gMath";
        private string _theme = "classic"; // classic, basket, race
        private List<CustomGame> _custom = new();
        private CustomGame? CurrentCustom => _game.StartsWith("custom:") ? _custom.FirstOrDefault(g => "custom:" + g.Id == _game) : null;
        private string GameTitle => CurrentCustom?.Title ?? Loc.T(_game);
        private int RaceTarget => CurrentCustom != null ? Math.Max(1, _shared.Count) : Math.Max(5, _seconds / 6);
        private readonly int[] _chars = { 0, 1, 2, 3 };
        private List<GameTask> _shared = new();
        private int _sharedIndex;
        private Border? _sharedQuestion;
        private TextBlock? _clock;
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
            Loaded += (_, _) =>
            {
                FitToOwner(this);
                // Игра — на весь рабочий стол: на ноутбуке 1366×768 каждый пиксель на счету
                var wa = SystemParameters.WorkArea;
                Left = wa.Left; Top = wa.Top; Width = wa.Width; Height = wa.Height;
            };
            Closed += (_, _) => { _timer?.Stop(); _anim?.Stop(); };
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
            var close = Quiz.QuizWindow.Danger(Btn("", Loc.T("close"), Close, iconOnly: true));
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
            Group(Loc.T("gTheme"), new[] { ("classic", "gThClassic"), ("basket", "gThBasket"), ("race", "gThRace") }.Select(t => (Loc.T(t.Item2), (Func<bool>)(() => _theme == t.Item1), (Action)(() => _theme = t.Item1))));
            var names = Btn("", Loc.T("gNames"), EditNames);
            names.Margin = new Thickness(12, 4, 6, 4);
            settings.Children.Add(names);
            var start = Btn("\uE768", Loc.T("gStart"), ShowCharacterPick, primary: true);
            start.Margin = new Thickness(12, 4, 0, 4);
            settings.Children.Add(start);
            DockPanel.SetDock(settings, Dock.Bottom);
            root.Children.Add(settings);

            // Плитки встроенных игр и игр учителя
            _custom = CustomGames.LoadAll();
            if (_game.StartsWith("custom:") && CurrentCustom == null) _game = "gMath";
            var list = new StackPanel();
            var tiles = new UniformGrid3();
            foreach (var (key, glyph) in GameList) tiles.Add(Card(key, glyph, Loc.T(key), Loc.T(key + "Desc")));
            list.Children.Add(tiles.Panel);
            list.Children.Add(new TextBlock { Text = Loc.T("gMyGames"), Foreground = Fg, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 14, 0, 4) });
            var mine = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            foreach (var g in _custom)
            {
                var glyph = CustomGames.Templates.FirstOrDefault(t => t.key == g.Template).glyph ?? "?";
                mine.Children.Add(Card("custom:" + g.Id, glyph, g.Title, Loc.T("gT_" + g.Template)));
            }
            var create = Card("", "+", Loc.T("gCreate"), Loc.T("gCreateDesc"), () => EditCustom(new CustomGame()));
            mine.Children.Add(create);
            list.Children.Add(mine);
            if (CurrentCustom is CustomGame cg)
            {
                var acts = new WrapPanel { Margin = new Thickness(8, 4, 0, 0) };
                acts.Children.Add(Btn("\uE70F", Loc.T("gEdit"), () => EditCustom(cg)));
                var save = Btn("\uE74E", Loc.T("saveTestFile"), () => ExportCustom(cg));
                save.Margin = new Thickness(8, 0, 0, 0);
                acts.Children.Add(save);
                var del = Btn("\uE74D", Loc.T("delete"), () =>
                {
                    if (!Dialog.Confirm(this, Loc.T("delete") + " «" + cg.Title + "»?")) return;
                    CustomGames.Delete(cg);
                    _game = "gMath";
                    ShowSetup();
                });
                del.Margin = new Thickness(8, 0, 0, 0);
                acts.Children.Add(del);
                list.Children.Add(acts);
            }
            var open = Btn("\uE8E5", Loc.T("gOpenFile"), ImportCustom);
            open.Margin = new Thickness(8, 10, 0, 0);
            open.HorizontalAlignment = HorizontalAlignment.Left;
            list.Children.Add(open);
            root.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly });
            SetScreen(root);
        }

        /// <summary>Для снимков на сборочном сервере.</summary>
        public void StartForPreview(string game, int players)
        {
            _game = game;
            _players = players;
            StartGame();
        }

        private Border Card(string key, string glyph, string title, string desc, Action? onTap = null)
        {
            bool sel = key.Length > 0 && _game == key;
            var card = new Border
            {
                CornerRadius = new CornerRadius(28),
                Background = sel ? Accent : CardBg,
                Margin = new Thickness(8),
                Padding = new Thickness(16),
                Height = 170,
                Cursor = Cursors.Hand
            };
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = glyph, Foreground = Brushes.White, FontSize = 40, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 24, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 6, 0, 4) });
            sp.Children.Add(new TextBlock { Text = desc, Foreground = sel ? Brushes.White : Muted, FontSize = 16, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
            card.Child = sp;
            OnTap(card, onTap ?? (() => { _game = key; ShowSetup(); }));
            return card;
        }

        private void EditCustom(CustomGame g)
        {
            var ed = new GameEditorWindow(g) { Owner = this };
            ed.ShowDialog();
            if (ed.Saved) _game = "custom:" + g.Id;
            ShowSetup();
        }

        private void ExportCustom(CustomGame g)
        {
            var safe = string.Concat(g.Title.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = Loc.T("gameFilter"), FileName = safe + ".mktgame" };
            if (dlg.ShowDialog(this) != true) return;
            try { CustomGames.Export(g, dlg.FileName); Dialog.Info(this, Loc.T("saved")); }
            catch (Exception ex) { Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message); }
        }

        private void ImportCustom()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("gameFilter") };
            if (dlg.ShowDialog(this) == true) ImportFile(dlg.FileName);
        }

        /// <summary>Добавляет игру из файла .mktgame и выбирает её.</summary>
        public void ImportFile(string path)
        {
            try
            {
                var g = CustomGames.Import(path);
                _game = "custom:" + g.Id;
                ShowSetup();
            }
            catch (Exception ex) { Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message); }
        }

        /// <summary>Для снимков на сборочном сервере: игра учителя в заданном оформлении.</summary>
        public void StartCustomForPreview(CustomGame g, string theme, int players)
        {
            CustomGames.Save(g);
            _custom = CustomGames.LoadAll();
            _game = "custom:" + g.Id;
            _theme = theme;
            _players = players;
            StartGame();
        }

        public void SetThemeForPreview(string theme) => _theme = theme;

        public void ShowCharactersForPreview(int players)
        {
            _players = players;
            _chars[1] = 5; _chars[2] = 6; _chars[3] = 7;
            ShowCharacterPick();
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
            public Canvas? Court;
            public FrameworkElement? Car;
            public double CarShown;
        }

        private void StartGame()
        {
            var zones = new List<Zone>();
            _zones = zones;
            bool shared = CurrentCustom != null;
            if (shared)
            {
                // Своя игра учителя: до 10 разных вопросов, один вопрос для всех сразу
                var rnd = new Random();
                _shared = new List<GameTask>();
                var seen = new HashSet<string>();
                for (int k = 0; k < 300 && _shared.Count < 10; k++)
                {
                    var t = CustomGames.MakeTask(CurrentCustom!, rnd);
                    // Один и тот же вопрос не повторяем (у «Найди лишнее» вопрос всегда одинаковый, сравниваем варианты)
                    var key = CurrentCustom!.Template == "odd" ? string.Join("|", t.Options.OrderBy(o => o)) : t.Prompt;
                    if (seen.Add(key)) _shared.Add(t);
                }
                _sharedIndex = -1;
            }
            // Высоты частей — доли окна, поэтому на маленьком экране всё сжимается и вопросы видны
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void AddRow(UIElement el, double weight)
            {
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(weight, GridUnitType.Star) });
                Grid.SetRow(el, root.RowDefinitions.Count - 1);
                root.Children.Add(el);
            }
            var top = new DockPanel { Margin = new Thickness(16, 10, 16, 6) };
            var stop = Quiz.QuizWindow.Danger(Btn("", Loc.T("gStop"), () => Finish(zones)));
            DockPanel.SetDock(stop, Dock.Right);
            top.Children.Add(stop);
            var clock = new TextBlock { Foreground = Fg, FontSize = 40, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = GameTitle, Foreground = Muted, FontSize = 24, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(title, Dock.Left);
            top.Children.Add(title);
            top.Children.Add(clock);
            _clock = clock;
            root.Children.Add(top);
            _sharedQuestion = null;
            if (shared)
            {
                _sharedQuestion = new Border { CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFD)), Margin = new Thickness(14, 4, 14, 4), Padding = new Thickness(12), MinHeight = 60 };
            }

            var grid = new Grid { Margin = new Thickness(8) };
            for (int i = 0; i < _players; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var z = new Zone { Index = i, Rnd = new Random(Environment.TickCount + i * 7919) };
                var color = PlayerColors[i];
                var panel = new Grid();
                void Row(UIElement el, double weight)
                {
                    panel.RowDefinitions.Add(new RowDefinition { Height = weight <= 0 ? GridLength.Auto : new GridLength(weight, GridUnitType.Star) });
                    Grid.SetRow(el, panel.RowDefinitions.Count - 1);
                    panel.Children.Add(el);
                }
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                z.ScoreText = new TextBlock { Text = "0", Foreground = Brushes.White, FontSize = 40, FontWeight = FontWeights.Bold };
                DockPanel.SetDock(z.ScoreText, Dock.Right);
                head.Children.Add(z.ScoreText);
                var ch = Characters.Draw(_chars[i], 52);
                ch.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(ch, Dock.Left);
                head.Children.Add(ch);
                head.Children.Add(new TextBlock { Text = PlayerName(i), Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                Row(head, 0);
                if (_theme == "basket")
                {
                    z.Court = MakeCourt(color);
                    Row(new Viewbox { Child = z.Court, MaxHeight = 140, Margin = new Thickness(0, 0, 0, 8) }, 0.55);
                }
                z.Options = new Grid { MinHeight = 80 };
                z.Question = new Border { CornerRadius = new CornerRadius(24), Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFD)), Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(10), MinHeight = 50 };
                if (shared) Row(z.Options, 1); // общий вопрос сверху, в зоне игрока только кнопки ответов
                else { Row(z.Question, 1); Row(z.Options, 1.5); }
                z.Root = new Border
                {
                    CornerRadius = new CornerRadius(28),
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
                if (!shared) NextTask(z);
            }
            if (_theme == "race") AddRow(MakeTrack(zones), shared ? 0.7 : 0.9);
            if (_sharedQuestion != null) AddRow(_sharedQuestion, 0.8);
            AddRow(grid, 3);
            SetScreen(root);

            if (shared)
            {
                // Без ограничения времени: игра идёт, пока не кончатся вопросы
                _timer?.Stop();
                _timer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
                _timer.Start();
                NextShared();
                return;
            }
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
            var t = CurrentCustom is CustomGame cg ? CustomGames.MakeTask(cg, z.Rnd) : GameTasks.Make(_game, _level, z.Rnd, Loc.Lang);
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
            RenderOptions(z, t);
        }

        private static FrameworkElement QuestionView(GameTask t) => t.Visual != null
            ? t.Visual()
            : new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Child = new TextBlock { Text = t.Prompt, FontSize = 64, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x1C, 0x24, 0x30)), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 1400 }
            };

        /// <summary>Следующий общий вопрос своей игры.</summary>
        private void NextShared()
        {
            _sharedIndex++;
            if (_sharedIndex >= _shared.Count) { Finish(_zones); return; }
            var t = _shared[_sharedIndex];
            if (_clock != null) _clock.Text = $"{Loc.T("gQuestion")} {_sharedIndex + 1} / {_shared.Count}";
            if (_sharedQuestion != null)
            {
                var q = QuestionView(t);
                q.HorizontalAlignment = HorizontalAlignment.Center;
                q.VerticalAlignment = VerticalAlignment.Center;
                _sharedQuestion.Child = q;
            }
            foreach (var z in _zones)
            {
                z.Task = t;
                z.Locked = false;
                RenderOptions(z, t);
            }
        }

        private void RenderOptions(Zone z, GameTask t)
        {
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
                    CornerRadius = new CornerRadius(26),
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
                z.Score += _theme == "basket" ? 2 : 1;
                z.ScoreText.Text = z.Score.ToString();
            }
            if (z.Court != null) Throw(z.Court, ok);
            if (_theme == "race" && ok && CurrentCustom == null && z.Score >= RaceTarget)
            {
                // Первый, кто проехал круг, выигрывает гонку
                var fin = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                fin.Tick += (_, _) => { fin.Stop(); if (_timer != null && _timer.IsEnabled) Finish(_zones); };
                fin.Start();
            }
            if (CurrentCustom != null && _shared.Count > 0)
            {
                if (ok)
                {
                    // Очко получает первый, кто ответил верно; остальные ждут следующий вопрос
                    foreach (var other in _zones) other.Locked = true;
                    if (_sharedQuestion != null) _sharedQuestion.Background = new SolidColorBrush(Color.FromArgb(0xFF, PlayerColors[z.Index].R, PlayerColors[z.Index].G, PlayerColors[z.Index].B));
                    After(1300, () => { if (_sharedQuestion != null) _sharedQuestion.Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFD)); NextShared(); });
                }
                else if (_zones.All(x => x.Locked))
                {
                    // Никто не ответил верно — показываем правильный ответ
                    foreach (var other in _zones)
                        if (other.Options.Children.Count > z.Task.Correct && other.Options.Children[z.Task.Correct] is Border right)
                            right.Background = new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47));
                    After(1800, NextShared);
                }
                return;
            }
            // После верного ответа — сразу следующее задание, после ошибки — короткая пауза
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ok ? 250 : 900) };
            wait.Tick += (_, _) => { wait.Stop(); if (_timer != null && _timer.IsEnabled) NextTask(z); };
            wait.Start();
        }

        private List<Zone> _zones = new();

        private static void After(int ms, Action act)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (_, _) => { t.Stop(); act(); };
            t.Start();
        }

        // =====================================================================
        //  Выбор персонажей
        // =====================================================================

        private void ShowCharacterPick()
        {
            var root = new DockPanel { Margin = new Thickness(20) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var go = Btn("\uE768", Loc.T("gGo"), StartGame, primary: true);
            DockPanel.SetDock(go, Dock.Right);
            top.Children.Add(go);
            var back = Btn("\uE72B", Loc.T("back"), ShowSetup);
            back.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(back, Dock.Right);
            top.Children.Add(back);
            top.Children.Add(new TextBlock { Text = Loc.T("gPickChar"), Foreground = Fg, FontSize = 32, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var grid = new Grid();
            for (int i = 0; i < _players; i++)
            {
                int p = i;
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var color = PlayerColors[i];
                var panel = new DockPanel();
                var big = new ContentControl { Content = Characters.Draw(_chars[p], 150), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 4) };
                var name = new TextBlock { Text = PlayerName(p), Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
                var charName = new TextBlock { Text = Loc.T(Characters.Keys[_chars[p]]), Foreground = Brushes.White, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
                var head = new StackPanel();
                head.Children.Add(name);
                head.Children.Add(big);
                head.Children.Add(charName);
                DockPanel.SetDock(head, Dock.Top);
                panel.Children.Add(head);
                var choices = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, VerticalAlignment = VerticalAlignment.Top };
                var cells = new List<Border>();
                for (int k = 0; k < Characters.Count; k++)
                {
                    int kind = k;
                    var cell = new Border { CornerRadius = new CornerRadius(20), Margin = new Thickness(4), Padding = new Thickness(4), BorderThickness = new Thickness(3), Width = 86, Height = 86, Child = Characters.Draw(k, 70) };
                    cells.Add(cell);
                    OnTap(cell, () =>
                    {
                        _chars[p] = kind;
                        big.Content = Characters.Draw(kind, 150);
                        charName.Text = Loc.T(Characters.Keys[kind]);
                        for (int n = 0; n < cells.Count; n++) Mark(cells[n], n == kind);
                    });
                    Mark(cell, k == _chars[p]);
                    choices.Children.Add(cell);
                }
                void Mark(Border b, bool on)
                {
                    b.Background = on ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
                    b.BorderBrush = on ? new SolidColorBrush(color) : Brushes.Transparent;
                }
                panel.Children.Add(new Viewbox { Child = choices, StretchDirection = StretchDirection.Both, VerticalAlignment = VerticalAlignment.Top, MaxHeight = 260 });
                var zone = new Border
                {
                    CornerRadius = new CornerRadius(28),
                    Background = new SolidColorBrush(Color.FromArgb(0x55, color.R, color.G, color.B)),
                    BorderBrush = new SolidColorBrush(color),
                    BorderThickness = new Thickness(3),
                    Padding = new Thickness(12),
                    Margin = new Thickness(6),
                    Child = panel
                };
                Grid.SetColumn(zone, i);
                grid.Children.Add(zone);
            }
            root.Children.Add(grid);
            SetScreen(root);
        }

        private void Finish(List<Zone> zones)
        {
            _timer?.Stop();
            _anim?.Stop();
            var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var best = zones.Count > 0 ? zones.Max(x => x.Score) : 0;
            var winners = zones.Where(x => x.Score == best && best > 0).ToList();
            if (winners.Count > 0)
                root.Children.Add(new TextBlock { Text = (winners.Count == 1 ? Loc.T("gWinner") + ": " : Loc.T("gDraw") + ": ") + string.Join(", ", winners.Select(w => PlayerName(w.Index))), Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F)), FontSize = 38, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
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
                    CornerRadius = new CornerRadius(24),
                    Background = new SolidColorBrush(Color.FromArgb(0x66, color.R, color.G, color.B)),
                    BorderBrush = new SolidColorBrush(color),
                    BorderThickness = new Thickness(2),
                    Margin = new Thickness(0, 6, 0, 6),
                    Padding = new Thickness(20, 10, 20, 10),
                    MinWidth = 520
                };
                var dp = new DockPanel();
                var face = Characters.Draw(_chars[z.Index], place == 1 ? 84 : 60);
                face.Margin = new Thickness(0, 0, 14, 0);
                DockPanel.SetDock(face, Dock.Left);
                dp.Children.Add(face);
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
            var close = Quiz.QuizWindow.Danger(Btn("", Loc.T("close"), Close));
            close.Margin = new Thickness(10, 0, 0, 0);
            buttons.Children.Add(close);
            root.Children.Add(buttons);
            SetScreen(root);
        }

        // =====================================================================
        //  Оформление: баскетбол и гонки
        // =====================================================================

        private DispatcherTimer? _anim;

        /// <summary>Площадка с кольцом. Мяч бросается из левого нижнего угла.</summary>
        private static Canvas MakeCourt(Color player)
        {
            var c = new Canvas { Width = 400, Height = 140, Background = new SolidColorBrush(Color.FromRgb(0xC9, 0x8B, 0x4E)), ClipToBounds = true };
            c.Children.Add(new Rectangle { Width = 400, Height = 6, Fill = Brushes.White, Opacity = 0.7 }.At(0, 120));
            c.Children.Add(new Ellipse { Width = 120, Height = 40, Stroke = Brushes.White, StrokeThickness = 3, Opacity = 0.7 }.At(-40, 100));
            c.Children.Add(new Rectangle { Width = 8, Height = 110, Fill = new SolidColorBrush(Color.FromRgb(0x55, 0x5B, 0x66)) }.At(372, 20));
            c.Children.Add(new Rectangle { Width = 10, Height = 60, Fill = Brushes.White, Stroke = new SolidColorBrush(player), StrokeThickness = 3 }.At(360, 10));
            for (int i = 0; i < 5; i++)
                c.Children.Add(new Line { X1 = 322 + i * 9, Y1 = 50, X2 = 328 + i * 6, Y2 = 78, Stroke = Brushes.White, StrokeThickness = 2 });
            c.Children.Add(new Ellipse { Width = 46, Height = 12, Stroke = new SolidColorBrush(Color.FromRgb(0xE6, 0x4A, 0x19)), StrokeThickness = 4 }.At(316, 44));
            return c;
        }

        private static void Throw(Canvas court, bool score)
        {
            var ball = new Ellipse
            {
                Width = 30, Height = 30,
                Fill = new RadialGradientBrush(Color.FromRgb(0xFF, 0xA7, 0x26), Color.FromRgb(0xE6, 0x5C, 0x00)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x5D, 0x2B, 0x00)), StrokeThickness = 1.5
            };
            court.Children.Add(ball.At(20, 96));
            var dur = TimeSpan.FromMilliseconds(650);
            var x = new DoubleAnimationUsingKeyFrames();
            var y = new DoubleAnimationUsingKeyFrames();
            x.KeyFrames.Add(new LinearDoubleKeyFrame(20, KeyTime.FromPercent(0)));
            y.KeyFrames.Add(new LinearDoubleKeyFrame(96, KeyTime.FromPercent(0)));
            if (score)
            {
                // Дуга в кольцо и падение сквозь сетку
                x.KeyFrames.Add(new SplineDoubleKeyFrame(180, KeyTime.FromPercent(0.45)));
                y.KeyFrames.Add(new SplineDoubleKeyFrame(-10, KeyTime.FromPercent(0.45), new KeySpline(0, 0.6, 0.6, 1)));
                x.KeyFrames.Add(new SplineDoubleKeyFrame(324, KeyTime.FromPercent(0.8)));
                y.KeyFrames.Add(new SplineDoubleKeyFrame(36, KeyTime.FromPercent(0.8), new KeySpline(0.4, 0, 1, 0.6)));
                x.KeyFrames.Add(new LinearDoubleKeyFrame(324, KeyTime.FromPercent(1)));
                y.KeyFrames.Add(new LinearDoubleKeyFrame(110, KeyTime.FromPercent(1)));
            }
            else
            {
                // Мяч бьётся о дужку и отскакивает
                x.KeyFrames.Add(new SplineDoubleKeyFrame(180, KeyTime.FromPercent(0.45)));
                y.KeyFrames.Add(new SplineDoubleKeyFrame(-10, KeyTime.FromPercent(0.45), new KeySpline(0, 0.6, 0.6, 1)));
                x.KeyFrames.Add(new SplineDoubleKeyFrame(300, KeyTime.FromPercent(0.75)));
                y.KeyFrames.Add(new SplineDoubleKeyFrame(30, KeyTime.FromPercent(0.75), new KeySpline(0.4, 0, 1, 0.6)));
                x.KeyFrames.Add(new LinearDoubleKeyFrame(250, KeyTime.FromPercent(1)));
                y.KeyFrames.Add(new LinearDoubleKeyFrame(110, KeyTime.FromPercent(1)));
            }
            x.Duration = y.Duration = new Duration(dur);
            y.Completed += (_, _) =>
            {
                court.Children.Remove(ball);
                if (!score) return;
                var plus = new TextBlock { Text = "+2", FontSize = 34, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
                court.Children.Add(plus.At(250, 20));
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(700));
                fade.Completed += (_, _) => court.Children.Remove(plus);
                plus.BeginAnimation(OpacityProperty, fade);
            };
            ball.BeginAnimation(Canvas.LeftProperty, x);
            ball.BeginAnimation(Canvas.TopProperty, y);
        }

        /// <summary>Овальная трасса: каждая верная ответ продвигает машинку игрока. Круг = RaceTarget ответов.</summary>
        private FrameworkElement MakeTrack(List<Zone> zones)
        {
            const double W = 1200, H = 230, cx = W / 2, cy = H / 2, rx = 540, ry = 82;
            var c = new Canvas { Width = W, Height = H };
            c.Children.Add(new Ellipse { Width = 2 * rx + 120, Height = 2 * ry + 120, Fill = new SolidColorBrush(Color.FromRgb(0x5A, 0x8F, 0x3C)) }.At(cx - rx - 60, cy - ry - 60));
            c.Children.Add(new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = new SolidColorBrush(Color.FromRgb(0x4A, 0x4F, 0x58)), StrokeThickness = 78 }.At(cx - rx, cy - ry));
            c.Children.Add(new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = Brushes.White, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 8, 8 } }.At(cx - rx, cy - ry));
            // Клетчатая линия старта и финиша внизу трассы
            for (int k = 0; k < 8; k++)
                for (int m = 0; m < 2; m++)
                    c.Children.Add(new Rectangle { Width = 10, Height = 10, Fill = (k + m) % 2 == 0 ? Brushes.White : Brushes.Black }.At(cx - 10 + m * 10, cy + ry - 40 + k * 10));
            var label = new TextBlock { Text = Loc.T("gFinishAt") + " " + RaceTarget, Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.SemiBold };
            c.Children.Add(label.At(cx - 90, cy - 16));

            foreach (var z in zones)
            {
                var color = PlayerColors[z.Index];
                var car = new Grid { Width = 46, Height = 24 };
                car.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(color), BorderBrush = Brushes.White, BorderThickness = new Thickness(1.5) });
                car.Children.Add(new Border { Width = 12, Height = 16, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(Color.FromArgb(0xCC, 0xE3, 0xF2, 0xFD)), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 9, 0) });
                var driver = Characters.Draw(_chars[z.Index], 22);
                driver.HorizontalAlignment = HorizontalAlignment.Left;
                driver.Margin = new Thickness(3, 0, 0, 0);
                car.Children.Add(driver);
                car.RenderTransformOrigin = new Point(0.5, 0.5);
                car.RenderTransform = new RotateTransform();
                c.Children.Add(car);
                z.Car = car;
                z.CarShown = 0;
            }

            void Place(Zone z)
            {
                if (z.Car == null) return;
                double lane = -27 + 18 * z.Index;
                double t = Math.Min(1, z.CarShown / RaceTarget);
                double a = Math.PI / 2 - 2 * Math.PI * t; // старт внизу, едем против часовой стрелки
                double x = cx + (rx + lane) * Math.Cos(a), y = cy + (ry + lane) * Math.Sin(a);
                double dx = (rx + lane) * Math.Sin(a), dy = -(ry + lane) * Math.Cos(a);
                Canvas.SetLeft(z.Car, x - 23);
                Canvas.SetTop(z.Car, y - 12);
                ((RotateTransform)z.Car.RenderTransform).Angle = Math.Atan2(dy, dx) * 180 / Math.PI;
            }
            foreach (var z in zones) Place(z);

            _anim?.Stop();
            _anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _anim.Tick += (_, _) =>
            {
                foreach (var z in zones)
                {
                    if (Math.Abs(z.CarShown - z.Score) < 0.01) continue;
                    z.CarShown += Math.Sign(z.Score - z.CarShown) * Math.Min(0.06, Math.Abs(z.Score - z.CarShown));
                    Place(z);
                }
            };
            _anim.Start();
            return new Viewbox { Child = c, MaxHeight = 210, Margin = new Thickness(8, 0, 8, 0) };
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
    public static partial class GameTasks
    {
        public static GameTask Make(string game, int level, Random r, string lang) => game switch
        {
            "gCompare" => Compare(level, r),
            "gOdd" => OddOneOut(r, lang),
            "gCount" => Count(level, r),
            "gLetter" => MissingLetter(r, lang),
            "gSequence" => Sequence(level, r),
            "gAlgebra" => Algebra(level, r),
            "gPhys" => Physics(level, r, lang),
            "gChem" => Chemistry(level, r, lang),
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

    internal static class CanvasExt
    {
        public static T At<T>(this T e, double x, double y) where T : UIElement
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            return e;
        }
    }
}
