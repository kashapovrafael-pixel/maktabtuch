using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace Maktabtuch
{
    /// <summary>
    /// Циркуль на доске. Синяя точка (игла) двигает весь циркуль, зелёная меняет радиус,
    /// оранжевая — карандаш: её ведут по кругу, и на доске появляется дуга. Кнопка рисует всю окружность.
    /// Координаты — в слое инструментов, линия передаётся на доску через <see cref="DrawArc"/>.
    /// </summary>
    public class CompassWidget : Canvas
    {
        private Point _center = new(400, 300);
        private double _radius = 3 * WidgetFactory.PxPerCm;
        private double _angle; // угол карандаша, радианы
        private readonly Ellipse _needle, _radiusKnob, _pencil;
        private readonly Line _legA, _legB;
        private readonly Ellipse _hinge;
        private readonly Path _preview = new() { Stroke = new SolidColorBrush(Color.FromArgb(0xAA, 0xE6, 0x4A, 0x19)), StrokeThickness = 3, IsHitTestVisible = false };
        private readonly Ellipse _guide = new() { Stroke = new SolidColorBrush(Color.FromArgb(0x55, 0x16, 0x65, 0xC0)), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 4 }, IsHitTestVisible = false };
        private readonly Border _label;
        private readonly TextBlock _labelText = new() { Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.SemiBold };
        private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal };
        private string? _drag;
        private Point _dragLast;
        private double _arcStart, _arcSweep;

        /// <summary>Нарисовать дугу на доске: центр, радиус, начальный угол и размах (радианы).</summary>
        public event Action<Point, double, double, double>? DrawArc;
        public event Action? CloseRequested;

        public CompassWidget()
        {
            Children.Add(_guide);
            Children.Add(_preview);
            var legBrush = new SolidColorBrush(Color.FromRgb(0x78, 0x90, 0x9C));
            _legA = new Line { Stroke = legBrush, StrokeThickness = 8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
            _legB = new Line { Stroke = legBrush, StrokeThickness = 8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
            Children.Add(_legA);
            Children.Add(_legB);
            _hinge = new Ellipse { Width = 26, Height = 26, Fill = new SolidColorBrush(Color.FromRgb(0x45, 0x5A, 0x64)), Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
            Children.Add(_hinge);
            _needle = Knob(Color.FromRgb(0x16, 0x65, 0xC0), "needle", Cursors.SizeAll);
            _radiusKnob = Knob(Color.FromRgb(0x43, 0xA0, 0x47), "radius", Cursors.SizeWE);
            _pencil = Knob(Color.FromRgb(0xFB, 0x8C, 0x00), "pencil", Cursors.Pen);
            _label = new Border { Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x20, 0x24, 0x2B)), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 3, 8, 3), Child = _labelText, IsHitTestVisible = false };
            Children.Add(_label);

            _buttons.Children.Add(SmallButton(Loc.T("compassCircle"), () => DrawArc?.Invoke(_center, _radius, 0, 2 * Math.PI)));
            _buttons.Children.Add(SmallButton("", () => CloseRequested?.Invoke(), icon: true));
            Children.Add(_buttons);
            Layout();
        }

        public void PlaceAt(Point center)
        {
            _center = center;
            Layout();
        }

        /// <summary>Для снимков экрана: нарисовать дугу так же, как это делает карандаш.</summary>
        public void DrawArcForPreview(double start, double sweep)
        {
            _angle = start + sweep;
            Layout();
            DrawArc?.Invoke(_center, _radius, start, sweep);
        }

        private Ellipse Knob(Color c, string role, Cursor cursor)
        {
            var e = new Ellipse { Width = 40, Height = 40, Fill = new SolidColorBrush(c), Stroke = Brushes.White, StrokeThickness = 3, Cursor = cursor };
            Stylus.SetIsPressAndHoldEnabled(e, false);
            e.MouseLeftButtonDown += (_, ev) =>
            {
                _drag = role;
                _dragLast = ev.GetPosition(this);
                if (role == "pencil") { _arcStart = _angle; _arcSweep = 0; }
                e.CaptureMouse();
                ev.Handled = true;
            };
            e.MouseMove += (_, ev) =>
            {
                if (_drag != role) return;
                var p = ev.GetPosition(this);
                switch (role)
                {
                    case "needle":
                        _center += p - _dragLast;
                        break;
                    case "radius":
                    {
                        var v = p - _center;
                        _radius = Math.Max(0.5 * WidgetFactory.PxPerCm, Math.Min(25 * WidgetFactory.PxPerCm, v.Length / 0.55));
                        break;
                    }
                    case "pencil":
                    {
                        double a = Math.Atan2(p.Y - _center.Y, p.X - _center.X);
                        double d = a - _angle;
                        while (d > Math.PI) d -= 2 * Math.PI;
                        while (d < -Math.PI) d += 2 * Math.PI;
                        _angle += d;
                        _arcSweep = Math.Max(-2 * Math.PI, Math.Min(2 * Math.PI, _arcSweep + d));
                        _preview.Data = ArcGeometry(_center, _radius, _arcStart, _arcSweep);
                        break;
                    }
                }
                _dragLast = p;
                Layout();
                ev.Handled = true;
            };
            e.MouseLeftButtonUp += (_, ev) =>
            {
                if (_drag == "pencil" && Math.Abs(_arcSweep) * _radius > 4)
                    DrawArc?.Invoke(_center, _radius, _arcStart, _arcSweep);
                _preview.Data = null;
                _drag = null;
                e.ReleaseMouseCapture();
                ev.Handled = true;
            };
            Children.Add(e);
            return e;
        }

        public static Geometry ArcGeometry(Point c, double r, double start, double sweep)
        {
            var g = new StreamGeometry();
            using var ctx = g.Open();
            int n = Math.Max(8, (int)(Math.Abs(sweep) * r / 4));
            for (int i = 0; i <= n; i++)
            {
                double a = start + sweep * i / n;
                var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
                if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, false);
            }
            g.Freeze();
            return g;
        }

        private void Layout()
        {
            var tip = new Point(_center.X + _radius * Math.Cos(_angle), _center.Y + _radius * Math.Sin(_angle));
            // Шарнир над серединой отрезка игла–карандаш
            var mid = _center + (tip - _center) / 2;
            var normal = new Vector(-(tip.Y - _center.Y), tip.X - _center.X);
            if (normal.Length > 0) normal.Normalize();
            if (normal.Y > 0) normal = -normal;
            var hinge = mid + normal * Math.Max(60, _radius * 0.6);
            _legA.X1 = hinge.X; _legA.Y1 = hinge.Y; _legA.X2 = _center.X; _legA.Y2 = _center.Y;
            _legB.X1 = hinge.X; _legB.Y1 = hinge.Y; _legB.X2 = tip.X; _legB.Y2 = tip.Y;
            Place(_hinge, hinge);
            Place(_needle, _center);
            Place(_pencil, tip);
            Place(_radiusKnob, _center + (tip - _center) * 0.55);
            _guide.Width = _guide.Height = 2 * _radius;
            SetLeft(_guide, _center.X - _radius);
            SetTop(_guide, _center.Y - _radius);
            _labelText.Text = $"r = {_radius / WidgetFactory.PxPerCm:0.0} cm";
            SetLeft(_label, hinge.X + 18);
            SetTop(_label, hinge.Y - 14);
            SetLeft(_buttons, _center.X - 60);
            SetTop(_buttons, _center.Y + 30);
        }

        private static void Place(FrameworkElement e, Point p)
        {
            SetLeft(e, p.X - e.Width / 2);
            SetTop(e, p.Y - e.Height / 2);
        }

        private static Button SmallButton(string text, Action act, bool icon = false)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                MinWidth = 44, Height = 40, Margin = new Thickness(2, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x20, 0x24, 0x2B)),
                Content = new TextBlock
                {
                    Text = text, FontSize = icon ? 16 : 15, Foreground = Brushes.White, Margin = new Thickness(icon ? 0 : 8, 0, icon ? 0 : 8, 0),
                    FontFamily = icon ? (FontFamily)Application.Current.FindResource("IconFont") : new FontFamily("Segoe UI")
                }
            };
            b.Click += (_, _) => act();
            return b;
        }
    }
}
