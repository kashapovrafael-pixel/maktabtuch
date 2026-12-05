using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Maktabtuch.Quiz
{
    /// <summary>Список тестов и редактор вопросов.</summary>
    public class QuizWindow : Window
    {
        public static readonly Brush Fg = new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF2));
        public static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0xA0, 0xA9, 0xB8));
        public static readonly Brush CardBg = new SolidColorBrush(Color.FromRgb(0x2F, 0x35, 0x40));
        public static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0xC0));
        public static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
        public static readonly Brush ButtonBg = new SolidColorBrush(Color.FromRgb(0x3F, 0x48, 0x57));
        public static readonly Brush DangerBg = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));

        /// <summary>Красная кнопка (закрыть, завершить).</summary>
        public static Button Danger(Button b)
        {
            b.Background = DangerBg;
            b.Foreground = Brushes.White;
            return b;
        }

        private List<QuizData> _quizzes = new();
        private QuizData? _current;
        private readonly StackPanel _listPanel = new();
        private readonly StackPanel _editor = new();
        private readonly ScrollViewer _editorScroll;

        public QuizWindow()
        {
            Title = Loc.T("tests");
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30));
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            BorderThickness = new Thickness(1);
            Loaded += (_, _) => FitToOwner(this);

            var root = new DockPanel { Margin = new Thickness(20) };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var close = Danger(Btn("", Loc.T("close"), () => { SaveCurrent(); Close(); }, iconOnly: true));
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("tests"), Foreground = Fg, FontSize = 32, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var left = new DockPanel { Width = 320, Margin = new Thickness(0, 0, 16, 0) };
            var add = Btn("", Loc.T("newTest"), NewQuiz, primary: true);
            add.Margin = new Thickness(0, 0, 0, 10);
            DockPanel.SetDock(add, Dock.Top);
            left.Children.Add(add);
            var open = Btn("\uE8E5", Loc.T("openTestFile"), OpenTestFile);
            open.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(open, Dock.Bottom);
            left.Children.Add(open);
            left.Children.Add(new ScrollViewer { Content = _listPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly });
            DockPanel.SetDock(left, Dock.Left);
            root.Children.Add(left);

            _editorScroll = new ScrollViewer { Content = _editor, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly };
            root.Children.Add(_editorScroll);
            Content = root;

            KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape && !(e.OriginalSource is TextBox)) { SaveCurrent(); Close(); } };

            _quizzes = QuizStore.LoadAll();
            if (_quizzes.Count == 0)
            {
                var sample = SampleQuiz();
                QuizStore.Save(sample);
                _quizzes.Add(sample);
            }
            RenderList();
            Select(_quizzes[0]);
        }

        /// <summary>
        /// Размер окна (тесты, 3D, игры): по умолчанию 80% экрана. Окно можно перетаскивать за пустое место,
        /// менять размер за край или уголок, а масштаб содержимого — кнопками A− / A+ или Ctrl + колёсико.
        /// </summary>
        public static void FitToOwner(Window w)
        {
            var wa = SystemParameters.WorkArea;
            w.Width = Math.Min(wa.Width, Math.Max(800, wa.Width * 0.8));
            w.Height = Math.Min(wa.Height, Math.Max(560, wa.Height * 0.82));
            w.Left = wa.Left + (wa.Width - w.Width) / 2;
            w.Top = wa.Top + (wa.Height - w.Height) / 2;
            w.MinWidth = 640;
            w.MinHeight = 420;
            w.ResizeMode = ResizeMode.CanResizeWithGrip;
            // Эти окна всегда тёмные: текст кнопок светлый в любой теме
            w.Resources["ThemeFg"] = new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF8));
            w.Resources["ThemeMuted"] = new SolidColorBrush(Color.FromRgb(0xC8, 0xD0, 0xDC));
            w.Resources["ThemePressed"] = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x72));
            w.Resources["ThemeBar"] = new SolidColorBrush(Color.FromRgb(0x20, 0x24, 0x2B));
            w.Resources["ThemePanel"] = new SolidColorBrush(Color.FromRgb(0x2A, 0x2F, 0x38));
            w.Resources["ThemeBorder"] = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            if (w.Owner != null) w.Topmost = w.Owner.Topmost;
            if (w.Content is not FrameworkElement inner || w.Tag as string == "scaled") return;
            w.Tag = "scaled";

            var scale = new ScaleTransform(Settings.Current.DialogScale, Settings.Current.DialogScale);
            w.Content = null;
            inner.LayoutTransform = scale;
            var host = new Grid();
            host.Children.Add(inner);
            void Zoom(double k)
            {
                double v = Math.Max(0.6, Math.Min(1.6, scale.ScaleX * k));
                scale.ScaleX = scale.ScaleY = v;
                Settings.Current.DialogScale = Math.Round(v, 2);
                Settings.Current.Save();
            }
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 22, 6) };
            foreach (var (text, k) in new[] { ("A−", 1 / 1.1), ("A+", 1.1) })
            {
                var b = new Button { Style = (Style)Application.Current.FindResource("ToolButton"), MinWidth = 46, Width = 46, Height = 38, Margin = new Thickness(2, 0, 0, 0), Background = ButtonBg, Content = new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White } };
                var kk = k;
                b.Click += (_, _) => Zoom(kk);
                bar.Children.Add(b);
            }
            host.Children.Add(bar);
            w.Content = host;
            w.PreviewMouseWheel += (_, e) =>
            {
                if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == 0) return;
                Zoom(e.Delta > 0 ? 1.1 : 1 / 1.1);
                e.Handled = true;
            };
            // Перетаскивание окна за пустое место (фон, заголовок)
            w.MouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource is Panel or Border or TextBlock && e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                {
                    try { w.DragMove(); } catch { }
                }
            };
        }

        public static Button Btn(string glyph, string text, Action act, bool iconOnly = false, bool primary = false, bool selected = false)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 12, 0) };
            if (!string.IsNullOrEmpty(glyph))
                sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, iconOnly ? 0 : 10, 0) });
            if (!iconOnly) sp.Children.Add(new TextBlock { Text = text, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                Height = 56,
                MinWidth = iconOnly ? 56 : 64,
                Margin = new Thickness(0, 0, 8, 0),
                Content = sp,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = primary || selected ? Accent : ButtonBg,
                ToolTip = text
            };
            b.Click += (_, _) => act();
            return b;
        }

        private static TextBox Box(string text, double size = 20, bool multi = false) => new()
        {
            Text = text,
            FontSize = size,
            Padding = new Thickness(8),
            AcceptsReturn = multi,
            TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multi ? 80 : 0,
            VerticalContentAlignment = VerticalAlignment.Center
        };

        private void RenderList()
        {
            _listPanel.Children.Clear();
            foreach (var q in _quizzes)
            {
                var quiz = q;
                var b = Btn("", string.IsNullOrWhiteSpace(q.Title) ? Loc.T("untitledTest") : q.Title, () => { SaveCurrent(); Select(quiz); }, selected: q == _current);
                b.Margin = new Thickness(0, 0, 0, 6);
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                _listPanel.Children.Add(b);
            }
        }

        private void NewQuiz()
        {
            SaveCurrent();
            var q = new QuizData { Title = Loc.T("untitledTest") };
            q.Questions.Add(new Question { Options = new List<string> { "", "" }, Correct = new List<int> { 0 } });
            _quizzes.Insert(0, q);
            QuizStore.Save(q);
            Select(q);
        }

        private void SaveCurrent()
        {
            if (_current != null) QuizStore.Save(_current);
        }

        private void Select(QuizData q)
        {
            _current = q;
            RenderList();
            RenderEditor();
        }

        private void SaveTestFile()
        {
            if (_current == null) return;
            SaveCurrent();
            var safe = string.Concat((string.IsNullOrWhiteSpace(_current.Title) ? Loc.T("untitledTest") : _current.Title)
                .Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = Loc.T("testFilter"), FileName = safe + ".mkttest" };
            if (dlg.ShowDialog(this) != true) return;
            try { QuizStore.Export(_current, dlg.FileName); Dialog.Info(this, Loc.T("saved")); }
            catch (Exception ex) { Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message); }
        }

        private void OpenTestFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("testFilter") };
            if (dlg.ShowDialog(this) != true) return;
            ImportFile(dlg.FileName);
        }

        /// <summary>Добавляет тест из файла и сразу открывает его.</summary>
        public void ImportFile(string path)
        {
            SaveCurrent();
            try
            {
                var q = QuizStore.Import(path);
                _quizzes.RemoveAll(x => x.Id == q.Id);
                _quizzes.Add(q);
                RenderList();
                Select(q);
                Dialog.Info(this, Loc.T("testImported") + ": " + q.Title);
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message);
            }
        }

        private void RenderEditor()
        {
            _editor.Children.Clear();
            var q = _current;
            if (q == null) return;

            var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            actions.Children.Add(Btn("", Loc.T("startTest"), StartTest, primary: true));
            actions.Children.Add(Btn("\uE74E", Loc.T("saveTestFile"), SaveTestFile));
            actions.Children.Add(Btn("", Loc.T("deleteTest"), () =>
            {
                if (!Dialog.Confirm(this, Loc.T("deleteTest") + "?")) return;
                QuizStore.Delete(q);
                _quizzes.Remove(q);
                _current = null;
                if (_quizzes.Count == 0) NewQuiz(); else Select(_quizzes[0]);
            }));
            _editor.Children.Add(actions);

            _editor.Children.Add(Label(Loc.T("testTitle")));
            var title = Box(q.Title, 24);
            title.TextChanged += (_, _) => q.Title = title.Text;
            title.LostFocus += (_, _) => RenderList();
            _editor.Children.Add(title);

            var opts = new WrapPanel { Margin = new Thickness(0, 10, 0, 6) };
            opts.Children.Add(Check(Loc.T("shuffle"), q.Shuffle, v => q.Shuffle = v));
            opts.Children.Add(Check(Loc.T("showScore"), q.ShowScoreToStudent, v => q.ShowScoreToStudent = v));
            _editor.Children.Add(opts);

            for (int i = 0; i < q.Questions.Count; i++) _editor.Children.Add(QuestionCard(q, i));

            var addQ = Btn("", Loc.T("addQuestion"), () =>
            {
                q.Questions.Add(new Question { Options = new List<string> { "", "" }, Correct = new List<int> { 0 } });
                RenderEditor();
                _editorScroll.ScrollToEnd();
            });
            addQ.Margin = new Thickness(0, 8, 0, 40);
            addQ.HorizontalAlignment = HorizontalAlignment.Left;
            _editor.Children.Add(addQ);
        }

        private static TextBlock Label(string t) => new() { Text = t, Foreground = Muted, FontSize = 16, Margin = new Thickness(0, 6, 0, 4) };

        private static CheckBox Check(string text, bool value, Action<bool> set)
        {
            var c = new CheckBox
            {
                IsChecked = value,
                Foreground = Fg,
                FontSize = 18,
                Margin = new Thickness(0, 0, 24, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = text,
                LayoutTransform = new ScaleTransform(1.2, 1.2)
            };
            c.Checked += (_, _) => set(true);
            c.Unchecked += (_, _) => set(false);
            return c;
        }

        private UIElement QuestionCard(QuizData quiz, int index)
        {
            var q = quiz.Questions[index];
            var panel = new StackPanel();

            var head = new DockPanel();
            var del = Btn("", Loc.T("delete"), () => { quiz.Questions.RemoveAt(index); RenderEditor(); }, iconOnly: true);
            DockPanel.SetDock(del, Dock.Right);
            head.Children.Add(del);
            head.Children.Add(new TextBlock { Text = $"{Loc.T("question")} {index + 1}", Foreground = Fg, FontSize = 22, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(head);

            var types = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
            foreach (var (type, key) in new[] { (QuestionType.Single, "qtSingle"), (QuestionType.Multiple, "qtMultiple"), (QuestionType.TrueFalse, "qtTrueFalse"), (QuestionType.Short, "qtShort") })
            {
                var t = type;
                types.Children.Add(Btn("", Loc.T(key), () =>
                {
                    if (q.Type == t) return;
                    q.Type = t;
                    if (t == QuestionType.TrueFalse) q.Correct = new List<int> { 0 };
                    if ((t == QuestionType.Single || t == QuestionType.Multiple) && q.Options.Count < 2) q.Options = new List<string> { "", "" };
                    if (t == QuestionType.Single && q.Correct.Count != 1) q.Correct = new List<int> { 0 };
                    RenderEditor();
                }, selected: q.Type == t));
            }
            panel.Children.Add(types);

            var text = Box(q.Text, 20, multi: true);
            text.TextChanged += (_, _) => q.Text = text.Text;
            panel.Children.Add(text);

            switch (q.Type)
            {
                case QuestionType.Single:
                case QuestionType.Multiple:
                    panel.Children.Add(Label(Loc.T("optionsHint")));
                    for (int k = 0; k < q.Options.Count; k++)
                    {
                        int opt = k;
                        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                        bool correct = q.Correct.Contains(opt);
                        var mark = Btn(correct ? "" : "", "", () =>
                        {
                            if (q.Type == QuestionType.Single) q.Correct = new List<int> { opt };
                            else if (q.Correct.Contains(opt)) q.Correct.Remove(opt);
                            else q.Correct.Add(opt);
                            RenderEditor();
                        }, iconOnly: true);
                        mark.Background = correct ? Green : ButtonBg;
                        DockPanel.SetDock(mark, Dock.Left);
                        row.Children.Add(mark);
                        if (q.Options.Count > 2)
                        {
                            var rm = Btn("", Loc.T("delete"), () =>
                            {
                                q.Options.RemoveAt(opt);
                                q.Correct = q.Correct.Where(c => c != opt).Select(c => c > opt ? c - 1 : c).ToList();
                                if (q.Correct.Count == 0) q.Correct.Add(0);
                                RenderEditor();
                            }, iconOnly: true);
                            DockPanel.SetDock(rm, Dock.Right);
                            row.Children.Add(rm);
                        }
                        var box = Box(q.Options[opt]);
                        box.TextChanged += (_, _) => q.Options[opt] = box.Text;
                        row.Children.Add(box);
                        panel.Children.Add(row);
                    }
                    if (q.Options.Count < 8)
                    {
                        var addOpt = Btn("", Loc.T("addOption"), () => { q.Options.Add(""); RenderEditor(); });
                        addOpt.HorizontalAlignment = HorizontalAlignment.Left;
                        panel.Children.Add(addOpt);
                    }
                    break;
                case QuestionType.TrueFalse:
                    panel.Children.Add(Label(Loc.T("correctAnswer")));
                    var tf = new WrapPanel();
                    tf.Children.Add(Btn("", Loc.T("true"), () => { q.Correct = new List<int> { 0 }; RenderEditor(); }, selected: q.Correct.Contains(0)));
                    tf.Children.Add(Btn("", Loc.T("false"), () => { q.Correct = new List<int> { 1 }; RenderEditor(); }, selected: q.Correct.Contains(1)));
                    panel.Children.Add(tf);
                    break;
                case QuestionType.Short:
                    panel.Children.Add(Label(Loc.T("shortHint")));
                    var ans = Box(q.CorrectText);
                    ans.TextChanged += (_, _) => q.CorrectText = ans.Text;
                    panel.Children.Add(ans);
                    break;
            }

            return new Border { Background = CardBg, CornerRadius = new CornerRadius(24), Padding = new Thickness(16), Margin = new Thickness(0, 10, 0, 0), Child = panel };
        }

        private void StartTest()
        {
            var q = _current;
            if (q == null) return;
            SaveCurrent();
            var problems = Validate(q);
            if (problems != null) { Dialog.Info(this, problems); return; }
            var run = new QuizRunWindow(q) { Owner = this };
            run.ShowDialog();
        }

        private static string? Validate(QuizData q)
        {
            if (q.Questions.Count == 0) return Loc.T("needQuestions");
            for (int i = 0; i < q.Questions.Count; i++)
            {
                var x = q.Questions[i];
                bool bad = string.IsNullOrWhiteSpace(x.Text)
                    || ((x.Type is QuestionType.Single or QuestionType.Multiple) && (x.Options.Count(o => !string.IsNullOrWhiteSpace(o)) < 2 || x.Correct.Count == 0 || x.Correct.Any(c => c >= x.Options.Count || string.IsNullOrWhiteSpace(x.Options[c]))))
                    || (x.Type == QuestionType.Short && string.IsNullOrWhiteSpace(x.CorrectText));
                if (bad) return string.Format(Loc.T("questionIncomplete"), i + 1);
            }
            foreach (var x in q.Questions.Where(x => x.Type is QuestionType.Single or QuestionType.Multiple))
            {
                // Пустые варианты не показываем ученикам
                var keep = x.Options.Select((o, i) => (o, i)).Where(t => !string.IsNullOrWhiteSpace(t.o)).ToList();
                x.Correct = x.Correct.Select(c => keep.FindIndex(t => t.i == c)).Where(c => c >= 0).ToList();
                x.Options = keep.Select(t => t.o).ToList();
            }
            QuizStore.Save(q);
            return null;
        }

        private static QuizData SampleQuiz()
        {
            bool uz = Loc.Lang == "uz";
            return new QuizData
            {
                Title = uz ? "Namuna test: matematika" : "Пример теста: математика",
                Questions =
                {
                    new Question { Text = "7 × 8 = ?", Type = QuestionType.Single, Options = { "54", "56", "64", "48" }, Correct = { 1 } },
                    new Question { Text = uz ? "Qaysi sonlar tub sonlar?" : "Какие числа простые?", Type = QuestionType.Multiple, Options = { "2", "9", "13", "21" }, Correct = { 0, 2 } },
                    new Question { Text = uz ? "Kvadratning barcha tomonlari teng." : "У квадрата все стороны равны.", Type = QuestionType.TrueFalse, Correct = { 0 } },
                    new Question { Text = "144 : 12 = ?", Type = QuestionType.Short, CorrectText = "12" }
                }
            };
        }
    }
}
