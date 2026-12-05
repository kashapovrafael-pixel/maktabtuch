using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;

namespace Maktabtuch
{
    /// <summary>Оси координат с делениями поверх клетчатого фона.</summary>
    public class CoordAxes : FrameworkElement
    {
        public const double Step = 40;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            double cx = Math.Round(w / 2 / Step) * Step, cy = Math.Round(h / 2 / Step) * Step;
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x37, 0x47, 0x5A)), 2);
            dc.DrawLine(pen, new Point(0, cy), new Point(w, cy));
            dc.DrawLine(pen, new Point(cx, 0), new Point(cx, h));
            var arrow = new SolidColorBrush(Color.FromRgb(0x37, 0x47, 0x5A));
            dc.DrawGeometry(arrow, null, Geometry.Parse($"M{w},{cy} L{w - 14},{cy - 6} L{w - 14},{cy + 6} Z"));
            dc.DrawGeometry(arrow, null, Geometry.Parse($"M{cx},0 L{cx - 6},14 L{cx + 6},14 Z"));
            var tf = new Typeface("Segoe UI");
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            void Label(string t, double x, double y)
            {
                var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 14, arrow, dpi);
                dc.DrawText(ft, new Point(x, y));
            }
            for (int i = 1; cx + i * Step < w - 20; i++) { dc.DrawLine(pen, new Point(cx + i * Step, cy - 4), new Point(cx + i * Step, cy + 4)); Label(i.ToString(), cx + i * Step - 4, cy + 6); }
            for (int i = 1; cx - i * Step > 0; i++) { dc.DrawLine(pen, new Point(cx - i * Step, cy - 4), new Point(cx - i * Step, cy + 4)); Label((-i).ToString(), cx - i * Step - 8, cy + 6); }
            for (int i = 1; cy - i * Step > 20; i++) { dc.DrawLine(pen, new Point(cx - 4, cy - i * Step), new Point(cx + 4, cy - i * Step)); Label(i.ToString(), cx + 8, cy - i * Step - 9); }
            for (int i = 1; cy + i * Step < h; i++) { dc.DrawLine(pen, new Point(cx - 4, cy + i * Step), new Point(cx + 4, cy + i * Step)); Label((-i).ToString(), cx + 8, cy + i * Step - 9); }
            Label("0", cx - 14, cy + 4);
            Label("x", w - 16, cy - 26);
            Label("y", cx + 12, 2);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo info)
        {
            base.OnRenderSizeChanged(info);
            InvalidateVisual();
        }
    }

    /// <summary>Края инструмента, к которым притягивается линия ручки (в координатах тела инструмента).</summary>
    public class SnapShape
    {
        public List<(Point A, Point B)> Lines { get; } = new();
        public Point? ArcCenter { get; set; }
        public double ArcRadius { get; set; }
    }

    /// <summary>
    /// Плавающий инструмент на доске. Линейка и транспортир не сдвигаются, когда рядом рисуют:
    /// двигаются за ручку со стрелками или двумя пальцами, поворачиваются за круглую ручку или двумя пальцами,
    /// масштаб меняется кнопками −/+, двумя пальцами или колёсиком.
    /// </summary>
    public class FloatingWidget : Grid
    {
        private readonly TranslateTransform _move = new();
        private readonly RotateTransform _rotate = new();
        private readonly ScaleTransform _scale = new();
        private readonly bool _fixedBody;
        private Point? _dragStart;
        private bool _rotating;
        private TouchDevice? _moveTouch, _rotateTouch;
        private Point _moveTouchLast;

        public FrameworkElement Body { get; }
        public SnapShape? Snap => Body.Tag as SnapShape;

        public FloatingWidget(FrameworkElement body, bool rotatable, Action onClose)
        {
            Body = body;
            _fixedBody = rotatable;
            var tg = new TransformGroup();
            tg.Children.Add(_scale);
            tg.Children.Add(_rotate);
            tg.Children.Add(_move);
            RenderTransform = tg;
            Children.Add(body);
            // У линейки и транспортира включены жесты двумя пальцами. У панелей с кнопками жесты выключены,
            // иначе кнопки не нажимаются пальцем; их двигаем обычным перетаскиванием.
            // Жесты обрабатываем сами (а не через Manipulation), иначе кнопки внутри не нажимаются пальцем.
            IsManipulationEnabled = false;
            Stylus.SetIsPressAndHoldEnabled(this, false);

            var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 4, 0) };
            top.Children.Add(SmallButton("", () => ScaleBy(1 / 1.15)));
            top.Children.Add(SmallButton("", () => ScaleBy(1.15)));
            var closeBtn = SmallButton("", onClose);
            closeBtn.Background = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));
            top.Children.Add(closeBtn);
            Children.Add(top);

            if (rotatable)
            {
                // Ручка перемещения (слева снизу)
                var mover = Handle("", HorizontalAlignment.Left, Cursors.SizeAll);
                mover.MouseLeftButtonDown += (_, e) => { if (e.StylusDevice != null) return; _dragStart = e.GetPosition(Parent as UIElement); mover.CaptureMouse(); e.Handled = true; };
                mover.MouseMove += (_, e) =>
                {
                    if (_dragStart == null || e.StylusDevice != null) return;
                    var p = e.GetPosition(Parent as UIElement);
                    _move.X += p.X - _dragStart.Value.X;
                    _move.Y += p.Y - _dragStart.Value.Y;
                    _dragStart = p;
                };
                mover.MouseLeftButtonUp += (_, _) => { _dragStart = null; mover.ReleaseMouseCapture(); };
                mover.TouchDown += (_, e) => { _moveTouch = e.TouchDevice; _moveTouchLast = e.GetTouchPoint(Parent as UIElement).Position; mover.CaptureTouch(e.TouchDevice); e.Handled = true; };
                mover.TouchMove += (_, e) =>
                {
                    if (e.TouchDevice != _moveTouch) return;
                    var p = e.GetTouchPoint(Parent as UIElement).Position;
                    _move.X += p.X - _moveTouchLast.X;
                    _move.Y += p.Y - _moveTouchLast.Y;
                    _moveTouchLast = p;
                    e.Handled = true;
                };
                mover.TouchUp += (_, e) => { if (e.TouchDevice == _moveTouch) _moveTouch = null; mover.ReleaseTouchCapture(e.TouchDevice); e.Handled = true; };
                mover.LostTouchCapture += (_, e) => { if (e.TouchDevice == _moveTouch) _moveTouch = null; };
                Children.Add(mover);

                // Ручка поворота (справа снизу)
                var rotator = Handle("", HorizontalAlignment.Right, Cursors.Hand);
                rotator.MouseLeftButtonDown += (_, e) => { if (e.StylusDevice != null) return; _rotating = true; rotator.CaptureMouse(); e.Handled = true; };
                rotator.MouseMove += (_, e) => { if (_rotating && e.StylusDevice == null && Parent is UIElement layer) RotateTo(e.GetPosition(layer)); };
                rotator.MouseLeftButtonUp += (_, _) => { _rotating = false; rotator.ReleaseMouseCapture(); };
                rotator.TouchDown += (_, e) => { _rotateTouch = e.TouchDevice; rotator.CaptureTouch(e.TouchDevice); e.Handled = true; };
                rotator.TouchMove += (_, e) => { if (e.TouchDevice == _rotateTouch && Parent is UIElement layer) RotateTo(e.GetTouchPoint(layer).Position); e.Handled = true; };
                rotator.TouchUp += (_, e) => { if (e.TouchDevice == _rotateTouch) _rotateTouch = null; rotator.ReleaseTouchCapture(e.TouchDevice); e.Handled = true; };
                rotator.LostTouchCapture += (_, e) => { if (e.TouchDevice == _rotateTouch) _rotateTouch = null; };
                Children.Add(rotator);
            }

            Loaded += (_, _) =>
            {
                _rotate.CenterX = _scale.CenterX = ActualWidth / 2;
                _rotate.CenterY = _scale.CenterY = ActualHeight / 2;
            };

            // Панели с кнопками (секундомер и т.п.) двигаются перетаскиванием за любое место.
            // Линейку и транспортир за тело не тащим: иначе они ползут, когда рядом рисуют ручкой.
            MouseLeftButtonDown += (_, e) =>
            {
                if (_fixedBody || e.Handled || IsInInk(e.OriginalSource as DependencyObject)) return;
                _dragStart = e.GetPosition(Parent as UIElement);
                CaptureMouse();
            };
            MouseMove += (_, e) =>
            {
                if (_fixedBody || _dragStart == null) return;
                var p = e.GetPosition(Parent as UIElement);
                _move.X += p.X - _dragStart.Value.X;
                _move.Y += p.Y - _dragStart.Value.Y;
                _dragStart = p;
            };
            MouseLeftButtonUp += (_, _) => { if (_fixedBody) return; _dragStart = null; ReleaseMouseCapture(); };
            MouseWheel += (_, e) => { ScaleBy(e.Delta > 0 ? 1.08 : 1 / 1.08); e.Handled = true; };

            // Касания тела линейки и транспортира: один палец ничего не двигает, двумя пальцами двигаем, вращаем и масштабируем
            if (rotatable)
            {
                TouchDown += (_, e) =>
                {
                    if (IsOnControl(e.OriginalSource as DependencyObject)) return;
                    if (Parent is not UIElement layer) return;
                    _touches[e.TouchDevice] = e.GetTouchPoint(layer).Position;
                    CaptureTouch(e.TouchDevice);
                    e.Handled = true;
                };
                TouchMove += (_, e) =>
                {
                    if (!_touches.ContainsKey(e.TouchDevice) || Parent is not UIElement layer) return;
                    var p = e.GetTouchPoint(layer).Position;
                    if (_touches.Count >= 2)
                    {
                        var other = _touches.First(kv => kv.Key != e.TouchDevice).Value;
                        var old = _touches[e.TouchDevice];
                        // Двигаем на половину сдвига центра, поворачиваем и масштабируем вокруг второго пальца
                        var oldV = old - other;
                        var newV = p - other;
                        _move.X += (p.X - old.X) / 2;
                        _move.Y += (p.Y - old.Y) / 2;
                        if (oldV.Length > 20 && newV.Length > 20)
                        {
                            _rotate.Angle += Vector.AngleBetween(oldV, newV);
                            ScaleBy(newV.Length / oldV.Length);
                        }
                    }
                    _touches[e.TouchDevice] = p;
                    e.Handled = true;
                };
                TouchUp += (_, e) =>
                {
                    if (_touches.Remove(e.TouchDevice)) { ReleaseTouchCapture(e.TouchDevice); e.Handled = true; }
                };
                LostTouchCapture += (_, e) => _touches.Remove(e.TouchDevice);
            }
        }

        private readonly Dictionary<TouchDevice, Point> _touches = new();

        /// <summary>Нажатие внутри поля для письма (например, клетка ответа) не должно двигать панель.</summary>
        private bool IsInInk(DependencyObject? d)
        {
            while (d != null && d != this)
            {
                if (d is InkCanvas) return true;
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        /// <summary>Касание пришлось на кнопку или ручку — его обрабатывают они сами.</summary>
        private bool IsOnControl(DependencyObject? d)
        {
            while (d != null && d != this)
            {
                if (d is System.Windows.Controls.Primitives.ButtonBase || (d is FrameworkElement fe && fe.Tag as string == "handle")) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        /// <summary>Текущий масштаб инструмента.</summary>
        public double ScaleFactor => _scale.ScaleX;

        public void SetScale(double s)
        {
            _scale.ScaleX = _scale.ScaleY = Math.Max(0.4, Math.Min(3, s));
        }

        private void ScaleBy(double k)
        {
            double s = Math.Max(0.4, Math.Min(3, _scale.ScaleX * k));
            _scale.ScaleX = _scale.ScaleY = s;
        }

        private void RotateTo(Point p)
        {
            if (Parent is not UIElement layer) return;
            var center = TranslatePoint(new Point(ActualWidth / 2, ActualHeight / 2), layer);
            var corner = new Vector(ActualWidth / 2 - 26, ActualHeight / 2 - 26);
            double baseAngle = Math.Atan2(corner.Y, corner.X) * 180 / Math.PI;
            double a = Math.Atan2(p.Y - center.Y, p.X - center.X) * 180 / Math.PI - baseAngle;
            // Притягиваем к круглым углам: 0, 15, 30, 45, 90…
            double round = Math.Round(a / 15) * 15;
            if (Math.Abs(a - round) < 2.5) a = round;
            _rotate.Angle = a;
        }

        private static Button SmallButton(string glyph, Action act)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                MinWidth = 40, Width = 40, Height = 40, Margin = new Thickness(3, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x20, 0x24, 0x2B)),
                Content = new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 16, Foreground = Brushes.White }
            };
            b.Click += (_, _) => act();
            return b;
        }

        private static Border Handle(string glyph, HorizontalAlignment h, Cursor cursor) => new()
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x16, 0x65, 0xC0)),
            BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Cursor = cursor,
            HorizontalAlignment = h, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6), Tag = "handle",
            Child = new TextBlock { Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 16, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };

        public void PlaceAt(double x, double y)
        {
            _move.X = x;
            _move.Y = y;
        }
    }

    public static partial class WidgetFactory
    {
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x1C, 0x24, 0x30));
        private static readonly Brush Glass = new SolidColorBrush(Color.FromArgb(0xC8, 0xE3, 0xF2, 0xFD));
        public const double PxPerCm = 96 / 2.54;

        private static TextBlock Num(string t, double size = 14) => new() { Text = t, FontSize = size, Foreground = Ink, FontFamily = new FontFamily("Segoe UI") };

        public static FrameworkElement Ruler(int cm = 30)
        {
            double w = cm * PxPerCm + 40, h = 96;
            var c = new Canvas { Width = w, Height = h };
            c.Children.Add(new Rectangle { Width = w, Height = h, RadiusX = 8, RadiusY = 8, Fill = Glass, Stroke = new SolidColorBrush(Color.FromRgb(0x64, 0x8C, 0xB4)), StrokeThickness = 1.5 });
            for (int mm = 0; mm <= cm * 10; mm++)
            {
                double x = 20 + mm * PxPerCm / 10;
                double len = mm % 10 == 0 ? 28 : mm % 5 == 0 ? 20 : 12;
                c.Children.Add(new Line { X1 = x, X2 = x, Y1 = 0, Y2 = len, Stroke = Ink, StrokeThickness = mm % 10 == 0 ? 1.6 : 1 });
                if (mm % 10 == 0)
                {
                    var n = Num((mm / 10).ToString());
                    n.Measure(new Size(100, 100));
                    Canvas.SetLeft(n, x - n.DesiredSize.Width / 2);
                    Canvas.SetTop(n, 30);
                    c.Children.Add(n);
                }
            }
            var unit = Num("cm", 13);
            Canvas.SetLeft(unit, 64); Canvas.SetTop(unit, 60);
            c.Children.Add(unit);
            var snap = new SnapShape();
            snap.Lines.Add((new Point(0, 0), new Point(w, 0)));
            snap.Lines.Add((new Point(0, h), new Point(w, h)));
            c.Tag = snap;
            return c;
        }

        public static FrameworkElement Protractor(double r = 280)
        {
            double w = r * 2 + 20, h = r + 50;
            var c = new Canvas { Width = w, Height = h };
            var center = new Point(w / 2, r + 20);
            var arc = new PathGeometry(new[]
            {
                new PathFigure(new Point(center.X - r, center.Y), new PathSegment[]
                {
                    new ArcSegment(new Point(center.X + r, center.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true),
                    new LineSegment(new Point(center.X - r, center.Y), true)
                }, true)
            });
            c.Children.Add(new Path { Data = arc, Fill = Glass, Stroke = new SolidColorBrush(Color.FromRgb(0x64, 0x8C, 0xB4)), StrokeThickness = 1.5 });
            for (int deg = 0; deg <= 180; deg++)
            {
                double a = Math.PI * deg / 180;
                double len = deg % 10 == 0 ? 26 : deg % 5 == 0 ? 18 : 10;
                var p1 = new Point(center.X - r * Math.Cos(a), center.Y - r * Math.Sin(a));
                var p2 = new Point(center.X - (r - len) * Math.Cos(a), center.Y - (r - len) * Math.Sin(a));
                c.Children.Add(new Line { X1 = p1.X, Y1 = p1.Y, X2 = p2.X, Y2 = p2.Y, Stroke = Ink, StrokeThickness = deg % 10 == 0 ? 1.5 : 0.8 });
                if (deg % 10 == 0)
                {
                    var outer = Num(deg.ToString(), 13);
                    outer.Measure(new Size(100, 100));
                    var pt = new Point(center.X - (r - 40) * Math.Cos(a), center.Y - (r - 40) * Math.Sin(a));
                    Canvas.SetLeft(outer, pt.X - outer.DesiredSize.Width / 2);
                    Canvas.SetTop(outer, pt.Y - outer.DesiredSize.Height / 2);
                    c.Children.Add(outer);
                    var inner = Num((180 - deg).ToString(), 11);
                    inner.Foreground = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
                    inner.Measure(new Size(100, 100));
                    var pi = new Point(center.X - (r - 62) * Math.Cos(a), center.Y - (r - 62) * Math.Sin(a));
                    Canvas.SetLeft(inner, pi.X - inner.DesiredSize.Width / 2);
                    Canvas.SetTop(inner, pi.Y - inner.DesiredSize.Height / 2);
                    c.Children.Add(inner);
                }
            }
            c.Children.Add(new Line { X1 = center.X - r, Y1 = center.Y, X2 = center.X + r, Y2 = center.Y, Stroke = Ink, StrokeThickness = 1.5 });
            c.Children.Add(new Line { X1 = center.X, Y1 = center.Y, X2 = center.X, Y2 = center.Y - 30, Stroke = Ink, StrokeThickness = 1.5 });
            var dot = new Ellipse { Width = 8, Height = 8, Fill = Ink };
            Canvas.SetLeft(dot, center.X - 4); Canvas.SetTop(dot, center.Y - 4);
            c.Children.Add(dot);
            var snap = new SnapShape { ArcCenter = center, ArcRadius = r };
            snap.Lines.Add((new Point(center.X - r, center.Y), new Point(center.X + r, center.Y)));
            c.Tag = snap;
            return c;
        }

        private static Border Panel(UIElement content) => new()
        {
            Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x20, 0x24, 0x30)),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(18, 46, 18, 14),
            Child = content
        };

        private static Button Btn(string glyphOrText, Action act, bool glyph = true)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                MinWidth = 64, Height = 56, Margin = new Thickness(3),
                Background = new SolidColorBrush(Color.FromRgb(0x33, 0x3A, 0x46)),
                Content = glyph
                    ? new TextBlock { Text = glyphOrText, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 22 }
                    : new TextBlock { Text = glyphOrText, FontSize = 19, Margin = new Thickness(10, 0, 10, 0) }
            };
            b.Click += (_, _) => act();
            return b;
        }

        /// <summary>Секундомер. Возвращает панель и действие для остановки таймера при закрытии.</summary>
        public static (FrameworkElement view, Action stop) Stopwatch()
        {
            var sw = new System.Diagnostics.Stopwatch();
            var text = new TextBlock { Text = "00:00.0", Foreground = Brushes.White, FontSize = 64, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) => text.Text = $"{(int)sw.Elapsed.TotalMinutes:00}:{sw.Elapsed.Seconds:00}.{sw.Elapsed.Milliseconds / 100}";
            var playIcon = new TextBlock();
            Button play = null!;
            play = Btn("", () =>
            {
                if (sw.IsRunning) { sw.Stop(); timer.Stop(); ((TextBlock)play.Content).Text = ""; }
                else { sw.Start(); timer.Start(); ((TextBlock)play.Content).Text = ""; }
            });
            var reset = Btn("", () => { sw.Reset(); text.Text = "00:00.0"; if (!sw.IsRunning) timer.Stop(); });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(play);
            row.Children.Add(reset);
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("stopwatch"), Foreground = Brushes.LightGray, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(text);
            sp.Children.Add(row);
            return (Panel(sp), () => { timer.Stop(); sw.Stop(); });
        }

        private static string StudentsFile => System.IO.Path.Combine(App.SettingsDir, "students.txt");

        public static (FrameworkElement view, Action stop) RandomStudent(Window owner)
        {
            var names = new List<string>();
            try { if (File.Exists(StudentsFile)) names = File.ReadAllLines(StudentsFile).Select(l => l.Trim()).Where(l => l.Length > 0).ToList(); } catch { }
            var big = new TextBlock { Text = "?", Foreground = Brushes.White, FontSize = 54, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 520, MinWidth = 360 };
            var rnd = new Random();
            var anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
            int ticks = 0;
            var used = new HashSet<string>();
            anim.Tick += (_, _) =>
            {
                if (names.Count == 0) { anim.Stop(); return; }
                big.Text = names[rnd.Next(names.Count)];
                if (++ticks < 18) return;
                anim.Stop();
                var pool = names.Where(n => !used.Contains(n)).ToList();
                if (pool.Count == 0) { used.Clear(); pool = names.ToList(); }
                var pick = pool[rnd.Next(pool.Count)];
                used.Add(pick);
                big.Text = pick;
                big.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F));
            };
            void Edit()
            {
                var text = Dialog.Prompt(owner, Loc.T("studentsPrompt"), string.Join(Environment.NewLine, names), multiline: true);
                if (text == null) return;
                names = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                used.Clear();
                try { Directory.CreateDirectory(App.SettingsDir); File.WriteAllLines(StudentsFile, names); } catch { }
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            row.Children.Add(Btn(Loc.T("pick"), () =>
            {
                if (names.Count == 0) { Edit(); if (names.Count == 0) return; }
                big.Foreground = Brushes.White;
                ticks = 0;
                anim.Start();
            }, glyph: false));
            row.Children.Add(Btn(Loc.T("editList"), Edit, glyph: false));
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("randomStudent"), Foreground = Brushes.LightGray, FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(big);
            sp.Children.Add(row);
            return (Panel(sp), () => anim.Stop());
        }

        public static (FrameworkElement view, Action stop) Dice()
        {
            var rnd = new Random();
            var faces = new[] { new Canvas(), new Canvas() };
            int count = 2;
            var facesRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var sum = new TextBlock { Foreground = Brushes.White, FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            foreach (var f in faces) { f.Width = f.Height = 120; f.Margin = new Thickness(8); facesRow.Children.Add(f); }
            int[] values = { 1, 1 };
            void Draw(Canvas c, int v)
            {
                c.Children.Clear();
                c.Children.Add(new Rectangle { Width = 120, Height = 120, RadiusX = 18, RadiusY = 18, Fill = Brushes.White, Stroke = Brushes.LightGray, StrokeThickness = 2 });
                var pos = new Dictionary<int, (double, double)[]>
                {
                    [1] = new[] { (60.0, 60.0) },
                    [2] = new[] { (32.0, 32.0), (88.0, 88.0) },
                    [3] = new[] { (30.0, 30.0), (60.0, 60.0), (90.0, 90.0) },
                    [4] = new[] { (32.0, 32.0), (88.0, 32.0), (32.0, 88.0), (88.0, 88.0) },
                    [5] = new[] { (30.0, 30.0), (90.0, 30.0), (60.0, 60.0), (30.0, 90.0), (90.0, 90.0) },
                    [6] = new[] { (32.0, 28.0), (88.0, 28.0), (32.0, 60.0), (88.0, 60.0), (32.0, 92.0), (88.0, 92.0) },
                };
                foreach (var (x, y) in pos[v])
                {
                    var d = new Ellipse { Width = 22, Height = 22, Fill = v == 1 ? Brushes.Crimson : new SolidColorBrush(Color.FromRgb(0x1C, 0x24, 0x30)) };
                    Canvas.SetLeft(d, x - 11); Canvas.SetTop(d, y - 11);
                    c.Children.Add(d);
                }
            }
            void Show()
            {
                for (int i = 0; i < 2; i++) { faces[i].Visibility = i < count ? Visibility.Visible : Visibility.Collapsed; Draw(faces[i], values[i]); }
                sum.Text = count == 2 ? $"{values[0]} + {values[1]} = {values[0] + values[1]}" : values[0].ToString();
            }
            var anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            int ticks = 0;
            anim.Tick += (_, _) =>
            {
                for (int i = 0; i < 2; i++) values[i] = rnd.Next(1, 7);
                Show();
                if (++ticks >= 12) anim.Stop();
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            row.Children.Add(Btn(Loc.T("roll"), () => { ticks = 0; anim.Start(); }, glyph: false));
            row.Children.Add(Btn("1", () => { count = 1; Show(); }, glyph: false));
            row.Children.Add(Btn("2", () => { count = 2; Show(); }, glyph: false));
            var sp = new StackPanel();
            sp.Children.Add(facesRow);
            sp.Children.Add(sum);
            sp.Children.Add(row);
            Show();
            return (Panel(sp), () => anim.Stop());
        }
    }
}
