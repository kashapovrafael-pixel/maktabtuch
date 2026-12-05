using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Maktabtuch.Quiz.QuizWindow;

namespace Maktabtuch.Games
{
    /// <summary>
    /// Игра, которую учитель составил сам. Содержимое хранится текстом, по строке на задание,
    /// формат зависит от шаблона (см. <see cref="CustomGames.Templates"/>).
    /// </summary>
    public class CustomGame
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Title { get; set; } = "";
        public string Template { get; set; } = "quiz";
        public string Text { get; set; } = "";
    }

    public static class CustomGames
    {
        /// <summary>Шаблоны конструктора: ключ, значок.</summary>
        public static readonly (string key, string glyph)[] Templates =
        {
            ("quiz", "?"), ("pairs", "⇄"), ("truefalse", "✓✗"), ("odd", "✱"), ("sort", "▤"), ("letter", "А_"),
        };

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        public static string Dir => Path.Combine(App.SettingsDir, "Games");

        public static List<CustomGame> LoadAll()
        {
            var list = new List<CustomGame>();
            try
            {
                if (!Directory.Exists(Dir)) return list;
                foreach (var f in Directory.GetFiles(Dir, "*.json"))
                {
                    try { if (JsonSerializer.Deserialize<CustomGame>(File.ReadAllText(f), Json) is CustomGame g) list.Add(g); }
                    catch { /* повреждённый файл пропускаем */ }
                }
            }
            catch { }
            return list.OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static void Save(CustomGame g)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, g.Id + ".json"), JsonSerializer.Serialize(g, Json));
        }

        public static void Delete(CustomGame g)
        {
            try { File.Delete(Path.Combine(Dir, g.Id + ".json")); } catch { }
        }

        public static void Export(CustomGame g, string path) => File.WriteAllText(path, JsonSerializer.Serialize(g, Json));

        public static CustomGame Import(string path)
        {
            var g = JsonSerializer.Deserialize<CustomGame>(File.ReadAllText(path), Json) ?? throw new InvalidDataException();
            var existing = LoadAll().FirstOrDefault(x => x.Id == g.Id);
            if (string.IsNullOrWhiteSpace(g.Id) || (existing != null && existing.Title != g.Title)) g.Id = Guid.NewGuid().ToString("N").Substring(0, 10);
            Save(g);
            return g;
        }

        // ---------------- разбор текста ----------------

        private static IEnumerable<string> Lines(string text) =>
            text.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);

        /// <summary>«вопрос = ответ | неверный | неверный»</summary>
        public static List<(string q, string a, string[] wrong)> ParseQA(string text)
        {
            var list = new List<(string, string, string[])>();
            foreach (var line in Lines(text))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var q = line[..eq].Trim();
                var parts = line[(eq + 1)..].Split('|').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                if (q.Length == 0 || parts.Length == 0) continue;
                list.Add((q, parts[0], parts.Skip(1).ToArray()));
            }
            return list;
        }

        /// <summary>«Группа: слово, слово, слово»</summary>
        public static List<(string name, string[] items)> ParseGroups(string text)
        {
            var list = new List<(string, string[])>();
            foreach (var line in Lines(text))
            {
                int c = line.IndexOf(':');
                if (c <= 0) continue;
                var items = line[(c + 1)..].Split(',', ';').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                if (items.Length > 0) list.Add((line[..c].Trim(), items));
            }
            return list;
        }

        public static List<string> ParseWords(string text) =>
            text.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim()).Where(w => w.Length >= 2).ToList();

        private static readonly string[] Yes = { "да", "верно", "правда", "true", "yes", "ha", "to'g'ri", "+", "1" };

        /// <summary>Сколько заданий получится из текста (для проверки в редакторе).</summary>
        public static int CountTasks(CustomGame g) => g.Template switch
        {
            "odd" => ParseGroups(g.Text).Count >= 2 && ParseGroups(g.Text).Any(x => x.items.Length >= 3) ? ParseGroups(g.Text).Sum(x => x.items.Length) : 0,
            "sort" => ParseGroups(g.Text).Count >= 2 ? ParseGroups(g.Text).Sum(x => x.items.Length) : 0,
            "letter" => ParseWords(g.Text).Count,
            "pairs" => ParseQA(g.Text).Count >= 2 ? ParseQA(g.Text).Count : 0,
            _ => ParseQA(g.Text).Count,
        };

        // ---------------- задания ----------------

        public static GameTask MakeTask(CustomGame g, Random r)
        {
            switch (g.Template)
            {
                case "truefalse":
                {
                    var items = ParseQA(g.Text);
                    var (q, a, _) = items[r.Next(items.Count)];
                    bool yes = Yes.Contains(a.ToLowerInvariant());
                    return new GameTask(q, null, new[] { Loc.T("gTrue"), Loc.T("gFalse") }, yes ? 0 : 1);
                }
                case "pairs":
                {
                    var items = ParseQA(g.Text);
                    var (q, a, _) = items[r.Next(items.Count)];
                    var others = items.Select(x => x.a).Where(x => x != a).Distinct().OrderBy(_ => r.Next()).Take(3);
                    return Shuffle(q, a, others, r);
                }
                case "odd":
                {
                    var groups = ParseGroups(g.Text);
                    var big = groups.Where(x => x.items.Length >= 3).ToList();
                    var main = big[r.Next(big.Count)];
                    var rest = groups.Where(x => x.name != main.name).SelectMany(x => x.items).ToList();
                    var odd = rest[r.Next(rest.Count)];
                    var opts = main.items.OrderBy(_ => r.Next()).Take(3).ToList();
                    opts.Insert(r.Next(opts.Count + 1), odd);
                    return new GameTask(Loc.T("gOddQ"), null, opts.ToArray(), opts.IndexOf(odd));
                }
                case "sort":
                {
                    var groups = ParseGroups(g.Text);
                    var all = groups.SelectMany(x => x.items.Select(i => (item: i, group: x.name))).ToList();
                    var (item, group) = all[r.Next(all.Count)];
                    var names = groups.Select(x => x.name).Distinct().ToList();
                    if (names.Count > 4) names = names.Where(n => n != group).OrderBy(_ => r.Next()).Take(3).Append(group).ToList();
                    names = names.OrderBy(_ => r.Next()).ToList();
                    return new GameTask(item, null, names.ToArray(), names.IndexOf(group));
                }
                case "letter":
                {
                    var words = ParseWords(g.Text);
                    var word = words[r.Next(words.Count)];
                    var letters = Enumerable.Range(0, word.Length).Where(i => char.IsLetter(word[i])).ToList();
                    int pos = letters.Count > 0 ? letters[r.Next(letters.Count)] : 0;
                    char letter = word[pos];
                    bool cyr = word.Any(c => c >= 'а' && c <= 'я' || c >= 'А' && c <= 'Я');
                    string alphabet = cyr ? "абвгдеёжзийклмнопрстуфхцчшщыэюя" : "abcdefghijklmnopqrstuvwxyz";
                    if (char.IsUpper(letter)) alphabet = alphabet.ToUpperInvariant();
                    var opts = new HashSet<char> { letter };
                    while (opts.Count < 4) opts.Add(alphabet[r.Next(alphabet.Length)]);
                    var list = opts.OrderBy(_ => r.Next()).ToList();
                    return new GameTask(word[..pos] + "_" + word[(pos + 1)..], null, list.Select(c => c.ToString()).ToArray(), list.IndexOf(letter));
                }
                default:
                {
                    var items = ParseQA(g.Text);
                    var (q, a, wrong) = items[r.Next(items.Count)];
                    // Неверные варианты: свои, а если их мало — ответы из других вопросов
                    var others = wrong.Concat(items.Select(x => x.a).Where(x => x != a).OrderBy(_ => r.Next())).Distinct().Take(3);
                    return Shuffle(q, a, others, r);
                }
            }
        }

        private static GameTask Shuffle(string q, string a, IEnumerable<string> others, Random r)
        {
            var opts = others.Where(o => o != a).Append(a).OrderBy(_ => r.Next()).ToList();
            return new GameTask(q, null, opts.ToArray(), opts.IndexOf(a));
        }
    }

    /// <summary>Редактор своей игры: название, шаблон и задания текстом по строкам.</summary>
    public class GameEditorWindow : Window
    {
        private readonly CustomGame _game;
        private readonly TextBox _title = new() { FontSize = 24, Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 12) };
        private readonly TextBox _text = new() { FontSize = 20, Padding = new Thickness(8), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly TextBlock _hint = new() { Foreground = Muted, FontSize = 17, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
        private readonly TextBlock _count = new() { Foreground = Muted, FontSize = 17, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        private readonly WrapPanel _templates = new() { Margin = new Thickness(0, 0, 0, 4) };
        public bool Saved { get; private set; }

        public GameEditorWindow(CustomGame game)
        {
            _game = game;
            Title = Loc.T("gEditor");
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30));
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            BorderThickness = new Thickness(1);
            Loaded += (_, _) => FitToOwner(this);

            var root = new DockPanel { Margin = new Thickness(24) };
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var close = Quiz.QuizWindow.Danger(Btn("", Loc.T("close"), Close, iconOnly: true));
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("gEditor"), Foreground = Fg, FontSize = 32, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var top = new StackPanel();
            top.Children.Add(new TextBlock { Text = Loc.T("gGameTitle"), Foreground = Muted, FontSize = 17, Margin = new Thickness(0, 0, 0, 4) });
            _title.Text = game.Title;
            top.Children.Add(_title);
            top.Children.Add(new TextBlock { Text = Loc.T("gTemplate"), Foreground = Muted, FontSize = 17, Margin = new Thickness(0, 0, 0, 4) });
            top.Children.Add(_templates);
            top.Children.Add(_hint);
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var bottom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            bottom.Children.Add(Btn("", Loc.T("save"), SaveAndClose, primary: true));
            var example = Btn("", Loc.T("gExample"), () => _text.Text = Loc.T("gEx_" + _game.Template));
            example.Margin = new Thickness(8, 0, 0, 0);
            bottom.Children.Add(example);
            bottom.Children.Add(_count);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            _text.Text = game.Text;
            _text.TextChanged += (_, _) => UpdateCount();
            root.Children.Add(_text);
            Content = root;
            RenderTemplates();
            KeyDown += (_, e) => { if (e.Key == Key.Escape && e.OriginalSource is not TextBox) Close(); };
        }

        private void RenderTemplates()
        {
            _templates.Children.Clear();
            foreach (var (key, glyph) in CustomGames.Templates)
            {
                var k = key;
                var b = Btn("", glyph + "  " + Loc.T("gT_" + k), () => { _game.Template = k; RenderTemplates(); }, selected: _game.Template == k);
                b.Margin = new Thickness(0, 0, 6, 6);
                _templates.Children.Add(b);
            }
            _hint.Text = Loc.T("gH_" + _game.Template);
            UpdateCount();
        }

        private void UpdateCount()
        {
            int n = CustomGames.CountTasks(new CustomGame { Template = _game.Template, Text = _text.Text });
            _count.Text = Loc.T("gTasksCount") + ": " + n;
        }

        private void SaveAndClose()
        {
            _game.Title = string.IsNullOrWhiteSpace(_title.Text) ? Loc.T("gT_" + _game.Template) : _title.Text.Trim();
            _game.Text = _text.Text;
            if (CustomGames.CountTasks(_game) < 2)
            {
                Dialog.Info(this, Loc.T("gTooFew"));
                return;
            }
            CustomGames.Save(_game);
            Saved = true;
            Close();
        }
    }
}
