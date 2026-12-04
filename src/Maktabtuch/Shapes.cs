using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace Maktabtuch
{
    public enum ShapeKind { Line, Arrow, Rectangle, Ellipse, Triangle }

    /// <summary>Строит фигуры как обычные рукописные линии, чтобы ластик, выбор, отмена и сохранение работали одинаково.</summary>
    public static class ShapeBuilder
    {
        public static List<Point[]> Outline(ShapeKind kind, Point a, Point b)
        {
            var result = new List<Point[]>();
            double x1 = Math.Min(a.X, b.X), y1 = Math.Min(a.Y, b.Y);
            double x2 = Math.Max(a.X, b.X), y2 = Math.Max(a.Y, b.Y);
            switch (kind)
            {
                case ShapeKind.Line:
                    result.Add(new[] { a, b });
                    break;
                case ShapeKind.Arrow:
                    {
                        result.Add(new[] { a, b });
                        var v = a - b;
                        double len = v.Length;
                        if (len > 1)
                        {
                            v.Normalize();
                            double head = Math.Min(40, Math.Max(16, len * 0.25));
                            var m1 = new Matrix(); m1.Rotate(28);
                            var m2 = new Matrix(); m2.Rotate(-28);
                            var p1 = b + m1.Transform(v) * head;
                            var p2 = b + m2.Transform(v) * head;
                            result.Add(new[] { p1, b, p2 });
                        }
                        break;
                    }
                case ShapeKind.Rectangle:
                    result.Add(new[] { new Point(x1, y1), new Point(x2, y1), new Point(x2, y2), new Point(x1, y2), new Point(x1, y1) });
                    break;
                case ShapeKind.Triangle:
                    result.Add(new[] { new Point((x1 + x2) / 2, y1), new Point(x2, y2), new Point(x1, y2), new Point((x1 + x2) / 2, y1) });
                    break;
                case ShapeKind.Ellipse:
                    {
                        double cx = (x1 + x2) / 2, cy = (y1 + y2) / 2, rx = (x2 - x1) / 2, ry = (y2 - y1) / 2;
                        int n = 72;
                        var pts = new Point[n + 1];
                        for (int i = 0; i <= n; i++)
                        {
                            double t = 2 * Math.PI * i / n;
                            pts[i] = new Point(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t));
                        }
                        result.Add(pts);
                        break;
                    }
            }
            return result;
        }

        /// <summary>Добавляет промежуточные точки, чтобы ластик «по точкам» корректно резал длинные прямые отрезки.</summary>
        private static StylusPointCollection Densify(Point[] pts)
        {
            var spc = new StylusPointCollection();
            for (int i = 0; i < pts.Length; i++)
            {
                if (i > 0)
                {
                    var from = pts[i - 1];
                    var to = pts[i];
                    int steps = (int)Math.Max(1, (to - from).Length / 6);
                    for (int s = 1; s < steps; s++)
                    {
                        double t = (double)s / steps;
                        spc.Add(new StylusPoint(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t));
                    }
                }
                spc.Add(new StylusPoint(pts[i].X, pts[i].Y));
            }
            return spc;
        }

        public static StrokeCollection Build(ShapeKind kind, Point a, Point b, DrawingAttributes da)
        {
            var sc = new StrokeCollection();
            foreach (var poly in Outline(kind, a, b))
            {
                var attrs = da.Clone();
                attrs.FitToCurve = false;
                attrs.IgnorePressure = true;
                sc.Add(new Stroke(Densify(poly), attrs));
            }
            return sc;
        }

        public static Geometry Preview(ShapeKind kind, Point a, Point b)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                foreach (var poly in Outline(kind, a, b))
                {
                    ctx.BeginFigure(poly[0], false, false);
                    for (int i = 1; i < poly.Length; i++) ctx.LineTo(poly[i], true, true);
                }
            }
            g.Freeze();
            return g;
        }
    }
}
