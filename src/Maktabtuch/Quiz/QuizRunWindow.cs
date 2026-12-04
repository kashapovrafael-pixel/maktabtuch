using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QRCoder;
using static Maktabtuch.Quiz.QuizWindow;

namespace Maktabtuch.Quiz
{
    /// <summary>Идущий тест: QR-код для учеников, кто ответил, результаты по вопросам и оценки.</summary>
    public class QuizRunWindow : Window
    {
        private readonly QuizData _quiz;
        private QuizServer? _server;
        private readonly StackPanel _right = new();
        private readonly TextBlock _status = new() { Foreground = Fg, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
        private bool _showResults;
        private Button _resultsBtn = null!, _closeTestBtn = null!;
        private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(400) };

        public QuizRunWindow(QuizData quiz)
        {
            _quiz = quiz;
            Title = quiz.Title;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30));
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            BorderThickness = new Thickness(1);
            Loaded += (_, _) => FitToOwner(this);
            Closed += (_, _) => { _refresh.Stop(); _server?.Dispose(); };

            var root = new DockPanel { Margin = new Thickness(24) };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var close = Btn("", Loc.T("close"), () => Close(), iconOnly: true);
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = quiz.Title, Foreground = Fg, FontSize = 30, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            _resultsBtn = Btn("", Loc.T("showResults"), () => { _showResults = !_showResults; UpdateButtons(); Render(); });
            _closeTestBtn = Btn("", Loc.T("closeTest"), () =>
            {
                if (_server == null) return;
                _server.Open = !_server.Open;
                UpdateButtons();
            });
            actions.Children.Add(_resultsBtn);
            actions.Children.Add(_closeTestBtn);
            actions.Children.Add(Btn("", Loc.T("exportResults"), Export));
            DockPanel.SetDock(actions, Dock.Bottom);
            root.Children.Add(actions);

            // Слева — QR-код и адрес
            var left = new StackPanel { Width = 420, Margin = new Thickness(0, 0, 24, 0) };
            DockPanel.SetDock(left, Dock.Left);
            root.Children.Add(left);

            root.Children.Add(new ScrollViewer { Content = _right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly });
            Content = root;

            try
            {
                _server = new QuizServer(quiz);
                _server.Start();
                _server.Changed += () => Dispatcher.BeginInvoke(() => { if (!_refresh.IsEnabled) _refresh.Start(); });
                _refresh.Tick += (_, _) => { _refresh.Stop(); Render(); };

                var url = _server.Url;
                left.Children.Add(new Border
                {
                    Background = Brushes.White,
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(16),
                    Child = new Image { Source = Qr(url), Width = 380, Height = 380, Stretch = Stretch.Uniform }
                });
                left.Children.Add(new TextBlock { Text = url, Foreground = Fg, FontSize = 30, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 16, 0, 8), TextWrapping = TextWrapping.Wrap });
                left.Children.Add(new TextBlock { Text = Loc.T("joinHint"), Foreground = Muted, FontSize = 18, TextWrapping = TextWrapping.Wrap });
            }
            catch (Exception ex)
            {
                left.Children.Add(new TextBlock { Text = Loc.T("serverError") + "\n" + ex.Message, Foreground = Brushes.OrangeRed, FontSize = 20, TextWrapping = TextWrapping.Wrap });
            }

            UpdateButtons();
            Render();
        }

        private static ImageSource Qr(string text)
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data).GetGraphic(12);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(png);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private void UpdateButtons()
        {
            _resultsBtn.Background = _showResults ? Accent : ButtonBg;
            bool open = _server?.Open ?? false;
            ((TextBlock)((StackPanel)_closeTestBtn.Content).Children[1]).Text = Loc.T(open ? "closeTest" : "reopenTest");
            _closeTestBtn.Background = open ? ButtonBg : Accent;
        }

        private void Render()
        {
            _right.Children.Clear();
            var results = _server?.Snapshot() ?? new();
            int finished = results.Count(r => r.Finished != null);
            _status.Text = string.Format(Loc.T("answeredCount"), finished, results.Count);
            _right.Children.Add(_status);

            if (!_showResults)
            {
                // Кто подключился и кто уже ответил (без оценок, чтобы не стыдить учеников)
                var wrap = new WrapPanel();
                foreach (var r in results.OrderBy(r => r.Joined))
                {
                    bool done = r.Finished != null;
                    var sp = new StackPanel { Orientation = Orientation.Horizontal };
                    sp.Children.Add(new TextBlock { Text = done ? "" : "", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 18, Foreground = done ? Brushes.LightGreen : Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                    sp.Children.Add(new TextBlock { Text = r.Name, Foreground = Fg, FontSize = 20, VerticalAlignment = VerticalAlignment.Center });
                    wrap.Children.Add(new Border { Background = done ? new SolidColorBrush(Color.FromRgb(0x24, 0x4A, 0x2C)) : CardBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 8, 8), Child = sp });
                }
                _right.Children.Add(wrap);
                return;
            }

            var done2 = results.Where(r => r.Finished != null).ToList();
            int total = _quiz.Questions.Count;

            // Диаграмма по каждому вопросу (без имён)
            for (int i = 0; i < total; i++)
            {
                var q = _quiz.Questions[i];
                var card = new StackPanel();
                int correct = done2.Count(r => q.IsCorrect(r.Answers.GetValueOrDefault(i)));
                double pct = done2.Count == 0 ? 0 : 100.0 * correct / done2.Count;
                card.Children.Add(new TextBlock { Text = $"{i + 1}. {q.Text}", Foreground = Fg, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                card.Children.Add(new TextBlock { Text = string.Format(Loc.T("correctPct"), pct.ToString("0")), Foreground = pct >= 70 ? Brushes.LightGreen : pct >= 40 ? Brushes.Khaki : Brushes.Salmon, FontSize = 17, Margin = new Thickness(0, 4, 0, 8) });

                if (q.Type != QuestionType.Short)
                {
                    var opts = q.Type == QuestionType.TrueFalse ? new[] { Loc.T("true"), Loc.T("false") } : q.Options.ToArray();
                    for (int k = 0; k < opts.Length; k++)
                    {
                        int cnt = done2.Count(r => r.Answers.TryGetValue(i, out var a) && a.Choices.Contains(k));
                        double w = done2.Count == 0 ? 0 : (double)cnt / done2.Count;
                        bool isRight = q.Correct.Contains(k);
                        var row = new Grid { Margin = new Thickness(0, 0, 0, 6), Height = 34 };
                        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
                        row.ColumnDefinitions.Add(new ColumnDefinition());
                        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
                        var label = new TextBlock { Text = opts[k], Foreground = Fg, FontSize = 17, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = isRight ? FontWeights.Bold : FontWeights.Normal };
                        row.Children.Add(label);
                        var track = new Border { Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x50)), CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 4, 8, 4) };
                        var fill = new Border { Background = isRight ? Green : new SolidColorBrush(Color.FromRgb(0x5C, 0x6B, 0x80)), CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left };
                        track.Child = fill;
                        track.SizeChanged += (_, e) => fill.Width = Math.Max(0, e.NewSize.Width * w);
                        Grid.SetColumn(track, 1);
                        row.Children.Add(track);
                        var count = new TextBlock { Text = cnt.ToString(), Foreground = Fg, FontSize = 17, VerticalAlignment = VerticalAlignment.Center };
                        Grid.SetColumn(count, 2);
                        row.Children.Add(count);
                        card.Children.Add(row);
                    }
                }
                _right.Children.Add(new Border { Background = CardBg, CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 10), Child = card });
            }

            // Ведомость
            var table = new Grid { Margin = new Thickness(0, 10, 0, 20) };
            table.ColumnDefinitions.Add(new ColumnDefinition());
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            void Cell(string t, int row, int col, bool bold = false)
            {
                var tb = new TextBlock { Text = t, Foreground = Fg, FontSize = 19, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Margin = new Thickness(4, 6, 4, 6) };
                Grid.SetRow(tb, row);
                Grid.SetColumn(tb, col);
                table.Children.Add(tb);
            }
            table.RowDefinitions.Add(new RowDefinition());
            Cell(Loc.T("qStudent"), 0, 0, true);
            Cell(Loc.T("qScore"), 0, 1, true);
            Cell(Loc.T("qGrade"), 0, 2, true);
            int rowIdx = 1;
            foreach (var r in done2.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                table.RowDefinitions.Add(new RowDefinition());
                Cell(r.Name, rowIdx, 0);
                Cell($"{r.Score} / {total}", rowIdx, 1);
                Cell(Grading.Grade(r.Score, total).ToString(), rowIdx, 2, true);
                rowIdx++;
            }
            _right.Children.Add(new Border { Background = CardBg, CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Child = table });
        }

        private void Export()
        {
            try
            {
                var path = QuizStore.SaveCsv(_quiz, (_server?.Snapshot() ?? new()).Where(r => r.Finished != null));
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message);
            }
        }
    }
}
