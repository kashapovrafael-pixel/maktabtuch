using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Maktabtuch
{
    /// <summary>Каталог учебников: выбор класса и языка, скачивание по запросу, открытие на доске.</summary>
    public class BooksWindow : Window
    {
        public string? SelectedPath { get; private set; }
        public bool OpenOwnPdfRequested { get; private set; }

        private static readonly Brush Fg = new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF2));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0xA0, 0xA9, 0xB8));
        private static readonly Brush Card = new SolidColorBrush(Color.FromRgb(0x2F, 0x35, 0x40));
        private static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0xC0));

        private int _grade;          // 0 = все классы
        private string _lang = "";   // "" = все языки
        private List<BookEntry> _books = new();
        private readonly WrapPanel _list = new() { Margin = new Thickness(8) };
        private readonly StackPanel _gradeRow = new() { Orientation = Orientation.Horizontal };
        private readonly StackPanel _langRow = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        private readonly CancellationTokenSource _cts = new();

        public BooksWindow()
        {
            Title = Loc.T("catalogTitle");
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30));
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            BorderThickness = new Thickness(1);
            Loaded += (_, _) =>
            {
                if (Owner != null)
                {
                    Width = Math.Max(700, Owner.ActualWidth * 0.9);
                    Height = Math.Max(500, Owner.ActualHeight * 0.9);
                    Left = Owner.Left + (Owner.ActualWidth - Width) / 2;
                    Top = Owner.Top + (Owner.ActualHeight - Height) / 2;
                    if (Owner.WindowState == WindowState.Maximized)
                    {
                        var wa = SystemParameters.WorkArea;
                        Left = wa.Left + (wa.Width - Width) / 2;
                        Top = wa.Top + (wa.Height - Height) / 2;
                    }
                    Topmost = Owner.Topmost;
                }
            };
            Closed += (_, _) => _cts.Cancel();

            var root = new DockPanel { Margin = new Thickness(20) };

            // Заголовок
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var close = Quiz.QuizWindow.Danger(Btn("", Loc.T("close"), () => Close(), icon: true));
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("catalogTitle"), Foreground = Fg, FontSize = 32, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            // Фильтры
            var filters = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            filters.Children.Add(new ScrollViewer { Content = _gradeRow, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.HorizontalOnly });
            filters.Children.Add(_langRow);
            DockPanel.SetDock(filters, Dock.Top);
            root.Children.Add(filters);

            // Действия
            var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 8) };
            actions.Children.Add(Btn("", Loc.T("openPdf"), () => { OpenOwnPdfRequested = true; Close(); }));
            actions.Children.Add(Btn("", Loc.T("addByLink"), AddByLink));
            actions.Children.Add(Btn("\uE774", Loc.T("natlib"), OpenNatlib));
            if (!string.IsNullOrWhiteSpace(Settings.Current.CatalogUrl))
                actions.Children.Add(Btn("", Loc.T("refresh"), Refresh));
            DockPanel.SetDock(actions, Dock.Top);
            root.Children.Add(actions);

            root.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly });
            Content = root;

            KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); };

            _books = Catalog.LoadAll();
            BuildFilters();
            Render();
            if (!string.IsNullOrWhiteSpace(Settings.Current.CatalogUrl)) Refresh();
        }

        private Button Btn(string glyph, string text, Action act, bool icon = false, bool selected = false)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 12, 0) };
            if (!string.IsNullOrEmpty(glyph))
                sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, icon ? 0 : 10, 0) });
            if (!icon) sp.Children.Add(new TextBlock { Text = text, FontSize = 19, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                Height = 56,
                MinWidth = icon ? 56 : 64,
                Margin = new Thickness(0, 0, 8, 0),
                Content = sp,
                Background = selected ? Accent : new SolidColorBrush(Color.FromRgb(0x33, 0x3A, 0x46)),
                ToolTip = text
            };
            b.Click += (_, _) => act();
            return b;
        }

        private void BuildFilters()
        {
            _gradeRow.Children.Clear();
            _gradeRow.Children.Add(Btn("", Loc.T("all"), () => { _grade = 0; BuildFilters(); Render(); }, selected: _grade == 0));
            for (int g = 1; g <= 11; g++)
            {
                int grade = g;
                _gradeRow.Children.Add(Btn("", $"{g}", () => { _grade = grade; BuildFilters(); Render(); }, selected: _grade == g));
            }
            _langRow.Children.Clear();
            foreach (var (code, name) in new[] { ("", Loc.T("all")), ("uz", "O'zbekcha"), ("ru", "Русский"), ("kaa", "Qaraqalpaqsha"), ("en", "English") })
            {
                var c = code;
                if (c != "" && !_books.Any(b => b.Lang == c)) continue;
                _langRow.Children.Add(Btn("", name, () => { _lang = c; BuildFilters(); Render(); }, selected: _lang == c));
            }
        }

        private void Render()
        {
            _list.Children.Clear();
            var shown = _books.Where(b => (_grade == 0 || b.Grade == _grade) && (_lang == "" || b.Lang == _lang)).ToList();
            if (shown.Count == 0)
            {
                _list.Children.Add(new TextBlock { Text = Loc.T("noBooks"), Foreground = Muted, FontSize = 20, TextWrapping = TextWrapping.Wrap, MaxWidth = 700, Margin = new Thickness(8, 24, 8, 8) });
                return;
            }
            foreach (var b in shown) _list.Children.Add(MakeCard(b));
        }

        private UIElement MakeCard(BookEntry b)
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = b.Title, Foreground = Fg, FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Height = 52, TextTrimming = TextTrimming.CharacterEllipsis });
            var meta = b.Grade > 0 ? $"{b.Grade} {Loc.T("grade")}" : "";
            if (!string.IsNullOrEmpty(b.Lang)) meta += (meta.Length > 0 ? " · " : "") + b.Lang.ToUpperInvariant();
            if (b.SizeMb > 0) meta += $" · {b.SizeMb:0} MB";
            panel.Children.Add(new TextBlock { Text = meta, Foreground = Muted, FontSize = 15, Margin = new Thickness(0, 4, 0, 10) });

            var progress = new ProgressBar { Height = 8, Minimum = 0, Maximum = 1, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 8) };
            panel.Children.Add(progress);

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            bool have = Catalog.IsDownloaded(b);
            Button main = null!;
            main = Btn(have ? "" : "", have ? Loc.T("openBook") : Loc.T("download"), async () =>
            {
                if (Catalog.IsDownloaded(b))
                {
                    SelectedPath = Catalog.LocalPath(b);
                    Close();
                    return;
                }
                main.IsEnabled = false;
                progress.Visibility = Visibility.Visible;
                progress.IsIndeterminate = true;
                try
                {
                    await Catalog.DownloadAsync(b, new Progress<double>(v => { progress.IsIndeterminate = false; progress.Value = v; }), _cts.Token);
                    SelectedPath = Catalog.LocalPath(b);
                    if (IsLoaded) Close();
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!IsLoaded) return;
                    progress.Visibility = Visibility.Collapsed;
                    main.IsEnabled = true;
                    Dialog.Info(this, Loc.T("downloadError") + "\n" + ex.Message);
                }
            }, selected: have);
            row.Children.Add(main);
            if (have || b.UserAdded)
                row.Children.Add(Btn("", Loc.T("deleteBook"), () =>
                {
                    if (!Dialog.Confirm(this, Loc.T("deleteBook") + "?\n" + b.Title)) return;
                    Catalog.DeleteDownloaded(b);
                    if (b.UserAdded) Catalog.RemoveUserBook(b);
                    _books = Catalog.LoadAll();
                    BuildFilters();
                    Render();
                }, icon: true));
            panel.Children.Add(row);

            return new Border { Width = 300, Margin = new Thickness(8), Padding = new Thickness(16), CornerRadius = new CornerRadius(24), Background = Card, Child = panel };
        }

        public const string NatlibUrl = "https://qr.natlib.uz/book/get/46?lang=ru";

        /// <summary>Открывает электронные учебники Национальной библиотеки в браузере. Скачанный PDF открывается кнопкой «Открыть свой PDF».</summary>
        private void OpenNatlib()
        {
            try
            {
                var url = NatlibUrl;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Dialog.Info(this, ex.Message);
            }
        }

        private async void Refresh()
        {
            try
            {
                if (await Catalog.RefreshAsync())
                {
                    _books = Catalog.LoadAll();
                    BuildFilters();
                    Render();
                }
            }
            catch
            {
                // Нет интернета — показываем последний сохранённый список
            }
        }

        private void AddByLink()
        {
            var url = Dialog.Prompt(this, Loc.T("linkPrompt"));
            if (string.IsNullOrWhiteSpace(url)) return;
            url = url.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http")) return;
            var title = Dialog.Prompt(this, Loc.T("titlePrompt"), System.IO.Path.GetFileNameWithoutExtension(uri.LocalPath));
            if (title == null) return;
            var gradeText = Dialog.Prompt(this, Loc.T("gradePrompt"), _grade > 0 ? _grade.ToString() : "", numeric: true);
            int.TryParse(gradeText, out int grade);
            Catalog.AddUserBook(new BookEntry
            {
                Id = Catalog.IdFor(url),
                Url = url,
                Title = string.IsNullOrWhiteSpace(title) ? url : title.Trim(),
                Grade = Math.Max(0, Math.Min(11, grade)),
                Lang = Loc.Lang
            });
            _books = Catalog.LoadAll();
            BuildFilters();
            Render();
        }
    }
}
