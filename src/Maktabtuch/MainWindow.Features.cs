using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Maktabtuch
{
    /// <summary>Перемещаемая панель, PDF и учебники, шторка, таймер, картинки.</summary>
    public partial class MainWindow
    {
        // =====================================================================
        //  Перемещаемая панель инструментов
        // =====================================================================

        private Border _grip = null!;
        private bool _gripDragging;
        private string _dock = "Bottom";

        private PlacementMode PopupPlacement => _dock switch
        {
            "Top" => PlacementMode.Bottom,
            "Left" => PlacementMode.Right,
            "Right" => PlacementMode.Left,
            _ => PlacementMode.Top
        };

        private UIElement MakeGrip()
        {
            var dots = new UniformGrid { Columns = 2, Rows = 3, Width = 18, Height = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 6; i++)
                dots.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(Color.FromRgb(0x8A, 0x97, 0xAA)) });
            _grip = new Border
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.SizeAll,
                CornerRadius = new CornerRadius(20),
                Child = dots,
                ToolTip = Loc.T("moveBar")
            };
            Stylus.SetIsPressAndHoldEnabled(_grip, false);
            _grip.MouseLeftButtonDown += (_, e) =>
            {
                _gripDragging = true;
                _grip.CaptureMouse();
                _grip.Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x50));
                e.Handled = true;
            };
            _grip.MouseMove += (_, e) =>
            {
                if (!_gripDragging) return;
                ShowDockHint(NearestEdge(e.GetPosition(RootGrid)));
            };
            _grip.MouseLeftButtonUp += (_, e) =>
            {
                if (!_gripDragging) return;
                _gripDragging = false;
                _grip.ReleaseMouseCapture();
                _grip.Background = Brushes.Transparent;
                DockHint.Visibility = Visibility.Collapsed;
                var edge = NearestEdge(e.GetPosition(RootGrid));
                if (edge != _dock)
                {
                    ApplyDock(edge);
                    Settings.Current.Dock = edge;
                    Settings.Current.Save();
                }
                e.Handled = true;
            };
            _grip.LostMouseCapture += (_, _) =>
            {
                _gripDragging = false;
                _grip.Background = Brushes.Transparent;
                DockHint.Visibility = Visibility.Collapsed;
            };
            return _grip;
        }

        private string NearestEdge(Point p)
        {
            double w = RootGrid.ActualWidth, h = RootGrid.ActualHeight;
            var d = new (string edge, double dist)[]
            {
                ("Left", p.X), ("Right", w - p.X), ("Top", p.Y), ("Bottom", h - p.Y)
            };
            return d.OrderBy(x => x.dist).First().edge;
        }

        private void ShowDockHint(string edge)
        {
            const double t = 96;
            DockHint.Visibility = Visibility.Visible;
            bool vertical = edge is "Left" or "Right";
            DockHint.Width = vertical ? t : double.NaN;
            DockHint.Height = vertical ? double.NaN : t;
            DockHint.HorizontalAlignment = edge == "Left" ? HorizontalAlignment.Left : edge == "Right" ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
            DockHint.VerticalAlignment = edge == "Top" ? VerticalAlignment.Top : edge == "Bottom" ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        }

        private void ApplyDock(string dock)
        {
            if (dock is not ("Bottom" or "Top" or "Left" or "Right")) dock = "Bottom";
            _dock = dock;
            DockPanel.SetDock(ToolbarBorder, dock switch
            {
                "Top" => System.Windows.Controls.Dock.Top,
                "Left" => System.Windows.Controls.Dock.Left,
                "Right" => System.Windows.Controls.Dock.Right,
                _ => System.Windows.Controls.Dock.Bottom
            });
            bool vertical = dock is "Left" or "Right";
            Bar.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
            ToolbarBorder.BorderThickness = dock switch
            {
                "Top" => new Thickness(0, 0, 0, 1),
                "Left" => new Thickness(0, 0, 1, 0),
                "Right" => new Thickness(1, 0, 0, 0),
                _ => new Thickness(0, 1, 0, 0)
            };
            foreach (var s in _separators) SizeSeparator(s);
            _grip.Width = vertical ? 78 : 36;
            _grip.Height = vertical ? 36 : 76;
            _grip.Margin = vertical ? new Thickness(0, 0, 0, 4) : new Thickness(0, 0, 4, 0);
            if (_grip.Child is UniformGrid dots)
            {
                dots.Columns = vertical ? 3 : 2;
                dots.Rows = vertical ? 2 : 3;
                dots.Width = vertical ? 28 : 18;
                dots.Height = vertical ? 18 : 28;
            }
        }

        // =====================================================================
        //  Меню «Инструменты»
        // =====================================================================

        /// <summary>Все инструменты из меню «Инструменты».</summary>
        private List<(string glyph, string key, Action act)> ToolEntries() => new()
        {
            ("\uE7B3", "curtain", ShowCurtain),
            ("\uE916", "timer", ShowTimer),
            ("\uEB9F", "image", InsertImage),
            ("\uEA90", "openPdf", OpenOwnPdf),
            ("\uED5E", "ruler", () => AddWidget(WidgetFactory.Ruler(), null, true)),
            ("\uE7AD", "protractor", () => AddWidget(WidgetFactory.Protractor(), null, true)),
            ("\uE916", "stopwatch", () => { var (v, stop) = WidgetFactory.Stopwatch(); AddWidget(v, stop); }),
            ("\uE716", "randomStudent", () => { var (v, stop) = WidgetFactory.RandomStudent(this); AddWidget(v, stop); }),
            ("\uE8EF", "mathExample", () => { var (v, stop) = WidgetFactory.MathExample(this); AddWidget(v, stop); }),
            ("\uE8B1", "dice", () => { var (v, stop) = WidgetFactory.Dice(); AddWidget(v, stop); }),
            ("\uE72D", "collab", ShowCollab),
            ("\uE70F", "compass", ShowCompass),
            ("\uE8EF", "calculator", () => { var (v, stop) = WidgetFactory.Calculator(); AddWidget(v, stop); }),
        };

        private readonly List<Button> _favButtons = new();

        /// <summary>Избранные инструменты — отдельные кнопки на панели сразу после «Инструменты».</summary>
        private void RebuildFavorites()
        {
            foreach (var b in _favButtons) { Bar.Children.Remove(b); _labelKeys.Remove(b); }
            _favButtons.Clear();
            int at = Bar.Children.IndexOf(_toolsBtn) + 1;
            var favs = Settings.Current.FavoriteList;
            foreach (var (glyph, key, act) in ToolEntries().Where(t => favs.Contains(t.key)).OrderBy(t => favs.IndexOf(t.key)))
            {
                var b = MakeButton(glyph, key, act);
                LabelOf(b).Text = Loc.T(key);
                Bar.Children.Insert(at++, b);
                _favButtons.Add(b);
            }
            ApplyIconSize();
        }

        private void ShowToolsMenu()
        {
            Popup? popup = null;
            var root = new StackPanel { Width = 380 };
            root.Children.Add(new TextBlock { Text = Loc.T("favHint"), FontSize = 14, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 8, 6) });

            foreach (var (glyph, key, act) in ToolEntries())
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
                sp.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 24, Width = 40, VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = Loc.T(key), FontSize = 19, VerticalAlignment = VerticalAlignment.Center });
                var b = new Button { Style = (Style)FindResource("MenuButton"), Content = sp };
                var a = act;
                b.Click += (_, _) => { popup!.IsOpen = false; a(); };

                // Звёздочка: добавить в избранное на панель
                bool fav = Settings.Current.FavoriteList.Contains(key);
                var starText = new TextBlock { Text = fav ? "\uE735" : "\uE734", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 24, Foreground = new SolidColorBrush(fav ? Color.FromRgb(0xFF, 0xB3, 0x00) : Color.FromRgb(0x90, 0x9A, 0xA8)), HorizontalAlignment = HorizontalAlignment.Center };
                var star = new Button { Style = (Style)FindResource("ToolButton"), MinWidth = 56, Width = 56, Height = 56, Content = starText, ToolTip = Loc.T("favAdd") };
                var k = key;
                star.Click += (_, _) =>
                {
                    var list = Settings.Current.FavoriteList;
                    bool now = !list.Contains(k);
                    if (now) list.Add(k); else list.Remove(k);
                    Settings.Current.FavoriteList = list;
                    Settings.Current.Save();
                    starText.Text = now ? "\uE735" : "\uE734";
                    starText.Foreground = new SolidColorBrush(now ? Color.FromRgb(0xFF, 0xB3, 0x00) : Color.FromRgb(0x90, 0x9A, 0xA8));
                    RebuildFavorites();
                };
                var row = new DockPanel();
                DockPanel.SetDock(star, Dock.Right);
                row.Children.Add(star);
                row.Children.Add(b);
                root.Children.Add(row);
            }
            popup = MakePopup(_toolsBtn, root);
            _lastMenu = popup;
        }

        private void ShowCompass()
        {
            var c = new CompassWidget();
            c.PlaceAt(new Point(Math.Max(200, BoardHost.ActualWidth / 2), Math.Max(200, BoardHost.ActualHeight / 2)));
            c.DrawArc += (center, r, start, sweep) =>
            {
                var o = ToolsLayer.TranslatePoint(center, Ink);
                int n = Math.Max(16, (int)(Math.Abs(sweep) * r / 3));
                var pts = new System.Windows.Input.StylusPointCollection();
                for (int i = 0; i <= n; i++)
                {
                    double a = start + sweep * i / n;
                    pts.Add(new System.Windows.Input.StylusPoint(o.X + r * Math.Cos(a), o.Y + r * Math.Sin(a)));
                }
                var da = PenAttributes();
                da.FitToCurve = false;
                Ink.Strokes.Add(new System.Windows.Ink.Stroke(pts, da));
            };
            c.CloseRequested += () => ToolsLayer.Children.Remove(c);
            ToolsLayer.Children.Add(c);
            ShowToast(Loc.T("compassHint"));
        }

        // =====================================================================
        //  Шторка
        // =====================================================================

        private bool _curtainDragging;

        private void InitCurtain()
        {
            CurtainClose.Click += (_, _) => Curtain.Visibility = Visibility.Collapsed;
            Stylus.SetIsPressAndHoldEnabled(CurtainHandle, false);
            CurtainHandle.MouseLeftButtonDown += (_, e) =>
            {
                _curtainDragging = true;
                CurtainHandle.CaptureMouse();
                e.Handled = true;
            };
            CurtainHandle.MouseMove += (_, e) =>
            {
                if (!_curtainDragging) return;
                double y = e.GetPosition(BoardHost).Y + 28;
                Curtain.Height = Math.Max(56, Math.Min(BoardHost.ActualHeight, y));
            };
            CurtainHandle.MouseLeftButtonUp += (_, _) =>
            {
                _curtainDragging = false;
                CurtainHandle.ReleaseMouseCapture();
            };
            CurtainHandle.LostMouseCapture += (_, _) => _curtainDragging = false;
        }

        private void ShowCurtain()
        {
            Curtain.Height = Math.Max(56, BoardHost.ActualHeight);
            Curtain.Visibility = Visibility.Visible;
        }

        // =====================================================================
        //  Таймер
        // =====================================================================

        private readonly DispatcherTimer _countdown = new() { Interval = TimeSpan.FromSeconds(1) };
        private int _timerSet = 300;
        private int _timerLeft = 300;
        private TextBlock _timerPlayIcon = null!;

        private void InitTimer()
        {
            Button TB(string glyph, string text, Action act)
            {
                UIElement content = string.IsNullOrEmpty(glyph)
                    ? new TextBlock { Text = text, FontSize = 22, FontWeight = FontWeights.SemiBold }
                    : new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 22 };
                var b = new Button { Style = (Style)FindResource("ToolButton"), MinWidth = 56, Height = 52, Margin = new Thickness(2), Content = content };
                b.Click += (_, _) => act();
                return b;
            }

            TimerButtons.Children.Add(TB("", "−1", () => AdjustTimer(-60)));
            TimerButtons.Children.Add(TB("", "+1", () => AdjustTimer(60)));
            var play = TB("", "", ToggleTimer);
            _timerPlayIcon = (TextBlock)play.Content;
            TimerButtons.Children.Add(play);
            TimerButtons.Children.Add(TB("", "", ResetTimer));
            TimerButtons.Children.Add(TB("", "", () => { _countdown.Stop(); TimerPanel.Visibility = Visibility.Collapsed; }));

            _countdown.Tick += (_, _) =>
            {
                _timerLeft--;
                if (_timerLeft <= 0)
                {
                    _timerLeft = 0;
                    _countdown.Stop();
                    _timerPlayIcon.Text = "";
                    TimerText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x52, 0x52));
                    SystemSounds.Exclamation.Play();
                }
                UpdateTimerText();
            };
            UpdateTimerText();
        }

        private void ShowTimer()
        {
            TimerPanel.Visibility = Visibility.Visible;
        }

        private void AdjustTimer(int delta)
        {
            _timerLeft = Math.Max(0, Math.Min(99 * 60, _timerLeft + delta));
            if (!_countdown.IsEnabled) _timerSet = _timerLeft;
            TimerText.Foreground = Brushes.White;
            UpdateTimerText();
        }

        private void ToggleTimer()
        {
            if (_countdown.IsEnabled)
            {
                _countdown.Stop();
                _timerPlayIcon.Text = "";
            }
            else if (_timerLeft > 0)
            {
                TimerText.Foreground = Brushes.White;
                _countdown.Start();
                _timerPlayIcon.Text = "";
            }
        }

        private void ResetTimer()
        {
            _countdown.Stop();
            _timerPlayIcon.Text = "";
            _timerLeft = _timerSet;
            TimerText.Foreground = Brushes.White;
            UpdateTimerText();
        }

        private void UpdateTimerText() => TimerText.Text = $"{_timerLeft / 60:00}:{_timerLeft % 60:00}";

        // =====================================================================
        //  Картинки на доске
        // =====================================================================

        private void InsertImage()
        {
            var dlg = new OpenFileDialog { Filter = Loc.T("imageFilter") };
            if (dlg.ShowDialog(this) != true) return;
            try { InsertImageBytes(File.ReadAllBytes(dlg.FileName)); }
            catch (Exception ex) { Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message); }
        }

        public void InsertImageBytes(byte[] bytes)
        {
            try
            {
                var bmp = Decode(bytes, 1600);
                // Большие фото пережимаем, чтобы файл урока оставался лёгким
                if (bytes.Length > 1_500_000)
                {
                    var enc = new JpegBitmapEncoder { QualityLevel = 85 };
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var ms = new MemoryStream();
                    enc.Save(ms);
                    bytes = ms.ToArray();
                }
                double maxW = Math.Max(200, BoardHost.ActualWidth * 0.5), maxH = Math.Max(200, BoardHost.ActualHeight * 0.6);
                double k = Math.Min(1, Math.Min(maxW / bmp.PixelWidth, maxH / bmp.PixelHeight));
                double w = bmp.PixelWidth * k, h = bmp.PixelHeight * k;
                var img = MakeImage(new MktImage
                {
                    X = (BoardHost.ActualWidth - w) / 2,
                    Y = (BoardHost.ActualHeight - h) / 2,
                    W = w,
                    H = h
                }, bytes, bmp) ?? throw new InvalidDataException();
                Ink.Children.Add(img);
                PushUndo(new ElementAction(Ink.Children, img, true));
                SetTool(Tool.Select);
                Ink.Select(new[] { img });
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message);
            }
        }

        private static BitmapSource Decode(byte[] bytes, int maxWidth)
        {
            var probe = BitmapFrame.Create(new MemoryStream(bytes), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            if (probe.PixelWidth > maxWidth) bmp.DecodePixelWidth = maxWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        public Image? MakeImage(MktImage m) => MakeImage(m, null, null);

        private Image? MakeImage(MktImage m, byte[]? bytes, BitmapSource? src)
        {
            try
            {
                bytes ??= Convert.FromBase64String(m.Data);
                src ??= Decode(bytes, 1600);
                var img = new Image { Source = src, Stretch = Stretch.Fill, Width = m.W, Height = m.H, Tag = bytes };
                InkCanvas.SetLeft(img, m.X);
                InkCanvas.SetTop(img, m.Y);
                return img;
            }
            catch
            {
                return null;
            }
        }

        // =====================================================================
        //  PDF и учебники
        // =====================================================================

        private void OpenOwnPdf()
        {
            var dlg = new OpenFileDialog { Filter = Loc.T("pdfFilter") };
            if (dlg.ShowDialog(this) == true) _ = OpenPdfAsLessonAsync(dlg.FileName);
        }

        private void ShowBooks()
        {
            var w = new BooksWindow { Owner = this };
            w.ShowDialog();
            if (w.OpenOwnPdfRequested) OpenOwnPdf();
            else if (w.SelectedPath != null) _ = OpenPdfAsLessonAsync(w.SelectedPath);
        }

        public async Task OpenPdfAsLessonAsync(string path)
        {
            if (!ConfirmDiscard()) return;
            try
            {
                Cursor = Cursors.Wait;
                int count = await PdfService.PageCountAsync(path);
                var pages = Enumerable.Range(0, Math.Max(1, count))
                    .Select(i => new BoardPage { PdfPath = path, PdfPage = i })
                    .ToList();
                ResetDocument(pages, null);
                SetTool(Tool.Pen);
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("pdfError") + "\n" + ex.Message);
            }
            finally
            {
                Cursor = null;
            }
        }

        private int _renderTicket;

        private Task? _pageRenderTask;

        private void RenderPageImage(BoardPage page) => _pageRenderTask = RenderPageImageAsync(page);

        private async Task RenderPageImageAsync(BoardPage page)
        {
            int ticket = ++_renderTicket;
            PageImage.Source = null;
            if (page.PdfPath == null) return;
            if (!File.Exists(page.PdfPath))
            {
                ShowToast(Loc.T("pdfMissing") + " " + System.IO.Path.GetFileName(page.PdfPath));
                return;
            }
            try
            {
                var dpi = VisualTreeHelper.GetDpi(BoardHost);
                double h = (BoardHost.ActualHeight > 0 ? BoardHost.ActualHeight : SystemParameters.PrimaryScreenHeight) * dpi.DpiScaleY;
                var src = await PdfService.RenderAsync(page.PdfPath, page.PdfPage, h);
                if (ticket == _renderTicket && ReferenceEquals(_pages[_current], page)) PageImage.Source = src;
            }
            catch (Exception ex)
            {
                if (ticket == _renderTicket) ShowToast(Loc.T("pdfError") + " " + ex.Message);
            }
        }

        private void AskPageNumber()
        {
            if (_pages.Count < 2) return;
            var answer = Dialog.Prompt(this, string.Format(Loc.T("goToPage"), _pages.Count), (_current + 1).ToString(), numeric: true);
            if (answer != null && int.TryParse(answer.Trim(), out int n)) GoToPage(Math.Max(1, Math.Min(_pages.Count, n)) - 1);
        }
    }
}
