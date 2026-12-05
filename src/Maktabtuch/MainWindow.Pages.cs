using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Maktabtuch
{
    /// <summary>Панель страниц: миниатюры всех страниц, переход, удаление, сохранение.</summary>
    public partial class MainWindow
    {
        private Button? _pageBtn;

        private void ShowPagesPanel()
        {
            CommitTextEditing();
            Popup? popup = null;
            var root = new StackPanel { MaxWidth = 980 };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var close = Quiz.QuizWindow.Danger(Quiz.QuizWindow.Btn("", Loc.T("close"), () => popup!.IsOpen = false, iconOnly: true));
            close.Height = 48; close.MinWidth = 48;
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            var title = new TextBlock { Text = Loc.T("pages") + $" ({_pages.Count})", FontSize = 24, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(title);
            root.Children.Add(header);

            var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            Button Action(string glyph, string key, Action act, bool primary = false)
            {
                var b = Quiz.QuizWindow.Btn(glyph, Loc.T(key), () => { popup!.IsOpen = false; act(); }, primary: primary);
                b.Height = 50; b.Margin = new Thickness(0, 0, 8, 8);
                b.Foreground = Brushes.White;
                return b;
            }
            actions.Children.Add(Action("", "addPage", AddPage, primary: true));
            actions.Children.Add(Action("", "save", () => Save(false)));
            actions.Children.Add(Action("", "export", ExportPng));
            var del = Action("", "delPage", DeletePage);
            Quiz.QuizWindow.Danger(del);
            actions.Children.Add(del);
            root.Children.Add(actions);

            var grid = new WrapPanel();
            double aspect = BoardHost.ActualHeight > 10 ? BoardHost.ActualWidth / BoardHost.ActualHeight : 16.0 / 9;
            const double tw = 200;
            double th = tw / aspect;
            for (int i = 0; i < _pages.Count; i++)
            {
                int index = i;
                bool current = i == _current;
                var thumb = new Border
                {
                    Width = tw, Height = th, CornerRadius = new CornerRadius(14), ClipToBounds = true,
                    Background = new ImageBrush(Thumbnail(i, tw, th)) { Stretch = Stretch.Fill },
                    BorderBrush = new SolidColorBrush(current ? Color.FromRgb(0x15, 0x65, 0xC0) : Color.FromRgb(0x90, 0x9A, 0xA8)),
                    BorderThickness = new Thickness(current ? 4 : 1)
                };
                var card = new StackPanel { Margin = new Thickness(0, 0, 14, 14) };
                card.Children.Add(thumb);
                var label = new TextBlock { Text = (i + 1).ToString(), FontSize = 18, FontWeight = current ? FontWeights.Bold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
                card.Children.Add(label);
                var b = new Button { Style = (Style)FindResource("ToolButton"), Height = double.NaN, Padding = new Thickness(4), Content = card, Background = Brushes.Transparent };
                b.Click += (_, _) => { popup!.IsOpen = false; GoToPage(index); };
                grid.Children.Add(b);
            }
            root.Children.Add(new ScrollViewer
            {
                Content = grid, MaxHeight = Math.Max(260, ActualHeight * 0.55),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly
            });
            root.Children.Add(new TextBlock { Text = Loc.T("pagesHint"), FontSize = 15, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
            popup = MakePopup((UIElement?)_pageBtn ?? Bar, root);
            _lastMenu = popup;
        }

        /// <summary>Миниатюра страницы: фон и линии (текущая страница — снимок доски целиком).</summary>
        private ImageSource Thumbnail(int index, double w, double h)
        {
            double bw = Math.Max(1, BoardHost.ActualWidth), bh = Math.Max(1, BoardHost.ActualHeight);
            if (index == _current)
            {
                var rtb = new RenderTargetBitmap((int)(w * 2), (int)(h * 2), 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(w * 2 / bw, h * 2 / bh));
                    dc.DrawRectangle(new VisualBrush(BoardHost), null, new Rect(0, 0, bw, bh));
                }
                rtb.Render(dv);
                rtb.Freeze();
                return rtb;
            }
            var page = _pages[index];
            var g = new DrawingGroup();
            using (var dc = g.Open())
            {
                dc.DrawRectangle(BackgroundBrush(page.Background), null, new Rect(0, 0, bw, bh));
                page.Strokes.Draw(dc);
                foreach (var el in page.Elements)
                    if (el is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
                    {
                        double x = InkCanvas.GetLeft(tb), y = InkCanvas.GetTop(tb);
                        var ft = new FormattedText(tb.Text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                            new Typeface("Segoe UI"), tb.FontSize, tb.Foreground ?? Brushes.Black, 1.0);
                        dc.DrawText(ft, new Point(double.IsNaN(x) ? 0 : x + 4, double.IsNaN(y) ? 0 : y + 2));
                    }
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, bw, bh)); // фиксируем размер рисунка
            }
            g.ClipGeometry = new RectangleGeometry(new Rect(0, 0, bw, bh));
            var img = new DrawingImage(g);
            img.Freeze();
            return img;
        }
    }
}
