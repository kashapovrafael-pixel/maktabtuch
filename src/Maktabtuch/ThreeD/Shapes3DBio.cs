using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Maktabtuch.ThreeD
{
    /// <summary>
    /// Цветные учебные модели по биологии, анатомии, химии и географии. Строятся программно,
    /// поэтому ничего не весят и не требуют лицензий на чужие файлы.
    /// </summary>
    public static partial class Shapes3D
    {
        // ---------------- общие сетки ----------------

        /// <summary>Параметрическая поверхность f(u, v), u и v от 0 до 1.</summary>
        public static MeshGeometry3D Surface(Func<double, double, Point3D> f, int nu, int nv)
        {
            var m = new MeshGeometry3D();
            const double e = 1e-3;
            for (int i = 0; i <= nu; i++)
            {
                double u = (double)i / nu;
                for (int j = 0; j <= nv; j++)
                {
                    double v = (double)j / nv;
                    m.Positions.Add(f(u, v));
                    // Нормаль по соседним точкам; у полюсов слегка сдвигаемся, чтобы она не вырождалась
                    double vv = Math.Clamp(v, 2 * e, 1 - 2 * e), uu = Math.Clamp(u, 2 * e, 1 - 2 * e);
                    var n = Vector3D.CrossProduct(f(uu + e, vv) - f(uu - e, vv), f(uu, vv + e) - f(uu, vv - e));
                    if (n.Length > 1e-12) n.Normalize();
                    m.Normals.Add(n);
                }
            }
            int row = nv + 1;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    int a = i * row + j, b = a + row;
                    m.TriangleIndices.Add(a); m.TriangleIndices.Add(b); m.TriangleIndices.Add(a + 1);
                    m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b); m.TriangleIndices.Add(b + 1);
                }
            m.Freeze();
            return m;
        }

        /// <summary>Эллипсоид. Можно вырезать дольку: u от uFrom до uTo (доли полного круга).</summary>
        public static MeshGeometry3D Ellipsoid(Point3D c, double rx, double ry, double rz, int slices = 32, int stacks = 20, double uFrom = 0, double uTo = 1)
            => Surface((u, v) =>
            {
                double a = 2 * Math.PI * (uFrom + (uTo - uFrom) * u), b = Math.PI * v;
                return new Point3D(c.X + rx * Math.Sin(b) * Math.Sin(a), c.Y + ry * Math.Cos(b), c.Z + rz * Math.Sin(b) * Math.Cos(a));
            }, slices, stacks);

        /// <summary>Трубка вдоль кривой curve(t), t от 0 до 1, радиус может меняться по длине.</summary>
        public static MeshGeometry3D Tube(Func<double, Point3D> curve, Func<double, double> radius, int segments, int sides = 10)
        {
            var pts = new Point3D[segments + 1];
            for (int i = 0; i <= segments; i++) pts[i] = curve((double)i / segments);
            var m = new MeshGeometry3D();
            var t0 = pts[1] - pts[0]; t0.Normalize();
            var normal = Vector3D.CrossProduct(t0, Math.Abs(t0.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0));
            normal.Normalize();
            for (int i = 0; i <= segments; i++)
            {
                var t = i < segments ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1];
                t.Normalize();
                // Параллельный перенос рамки, чтобы трубка не перекручивалась
                normal -= t * Vector3D.DotProduct(normal, t);
                if (normal.Length < 1e-9) normal = Vector3D.CrossProduct(t, new Vector3D(0, 0, 1));
                normal.Normalize();
                var bin = Vector3D.CrossProduct(t, normal);
                double r = radius((double)i / segments);
                for (int j = 0; j <= sides; j++)
                {
                    double a = 2 * Math.PI * j / sides;
                    var n = normal * Math.Cos(a) + bin * Math.Sin(a);
                    m.Positions.Add(pts[i] + n * r);
                    m.Normals.Add(n);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * row + j, b = a + row;
                    m.TriangleIndices.Add(a); m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b);
                    m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b + 1); m.TriangleIndices.Add(b);
                }
            m.Freeze();
            return m;
        }

        private static GeometryModel3D Part(MeshGeometry3D mesh, Color front, Color? back = null)
            => new(mesh, Mat(front)) { BackMaterial = Mat(back ?? front) };

        private static Color Rgb(int hex) => Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

        private static Transform3D Orient(Point3D at, Vector3D axis, double angle)
        {
            var t = new Transform3DGroup();
            t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(axis, angle)));
            t.Children.Add(new TranslateTransform3D(at.X, at.Y, at.Z));
            return t;
        }

        // ---------------- биология ----------------

        private static Model3DGroup Dna()
        {
            var g = new Model3DGroup();
            const double r = 0.55, h = 3.2, turns = 2.2, offset = Math.PI * 0.8;
            Point3D Strand(double t, double phase) =>
                new(r * Math.Cos(2 * Math.PI * turns * t + phase), h * (t - 0.5), r * Math.Sin(2 * Math.PI * turns * t + phase));
            g.Children.Add(Part(Tube(t => Strand(t, 0), _ => 0.07, 240), Rgb(0x1E88E5)));
            g.Children.Add(Part(Tube(t => Strand(t, offset), _ => 0.07, 240), Rgb(0xFB8C00)));
            // Пары оснований: А–Т (красный–жёлтый) и Г–Ц (зелёный–синий)
            var pairs = new[] { (Rgb(0xE53935), Rgb(0xFDD835)), (Rgb(0x43A047), Rgb(0x8E24AA)) };
            var rnd = new Random(3);
            int n = 22;
            for (int i = 0; i < n; i++)
            {
                double t = (i + 0.5) / n;
                var a = Strand(t, 0);
                var b = Strand(t, offset);
                var mid = a + (b - a) / 2;
                var (ca, cb) = pairs[rnd.Next(2)];
                if (rnd.Next(2) == 1) (ca, cb) = (cb, ca);
                g.Children.Add(Part(Rod(a, mid, 0.045, 10), ca));
                g.Children.Add(Part(Rod(mid, b, 0.045, 10), cb));
                g.Children.Add(Part(Sphere(a, 0.1, 14, 10), Rgb(0x90CAF9)));
                g.Children.Add(Part(Sphere(b, 0.1, 14, 10), Rgb(0xFFCC80)));
            }
            return g;
        }

        private static Model3DGroup AnimalCell()
        {
            var g = new Model3DGroup();
            // Мембрана с вырезанной долькой, чтобы было видно, что внутри
            g.Children.Add(Part(Ellipsoid(new Point3D(), 1.2, 1.0, 1.2, 48, 32, 0.12, 0.88), Rgb(0xF48FB1), Rgb(0xFCE4EC)));
            // Ядро и ядрышко
            g.Children.Add(Part(Ellipsoid(new Point3D(0, 0.05, 0), 0.42, 0.4, 0.42, 36, 24, 0.15, 0.85), Rgb(0x7E57C2), Rgb(0xB39DDB)));
            g.Children.Add(Part(Sphere(new Point3D(0.05, 0.05, 0.1), 0.15, 20, 14), Rgb(0x4527A0)));
            // Эндоплазматическая сеть вокруг ядра
            for (int k = 0; k < 3; k++)
            {
                double rr = 0.52 + k * 0.07, y = -0.05 + k * 0.08;
                g.Children.Add(Part(Tube(t =>
                {
                    double a = Math.PI * (0.15 + 1.1 * t);
                    double wave = 0.05 * Math.Sin(14 * Math.PI * t);
                    return new Point3D((rr + wave) * Math.Sin(a), y + 0.08 * Math.Sin(6 * Math.PI * t), (rr + wave) * Math.Cos(a));
                }, _ => 0.03, 90, 8), Rgb(0x4DB6AC)));
            }
            // Митохондрии
            var mito = new[] { (0.55, -0.45, 0.45, 30.0), (-0.6, 0.35, 0.5, -40.0), (0.2, 0.55, 0.7, 70.0), (-0.35, -0.55, 0.65, 10.0) };
            foreach (var (x, y, z, ang) in mito)
            {
                var part = Part(Ellipsoid(new Point3D(), 0.22, 0.09, 0.09, 24, 14), Rgb(0xFF7043));
                part.Transform = Orient(new Point3D(x, y, z), new Vector3D(0.3, 1, 0.2), ang);
                g.Children.Add(part);
                var crista = Part(Tube(t => new Point3D(-0.17 + 0.34 * t, 0.05 * Math.Sin(8 * Math.PI * t), 0), _ => 0.02, 40, 6), Rgb(0xFFCCBC));
                crista.Transform = Orient(new Point3D(x, y, z + 0.03), new Vector3D(0.3, 1, 0.2), ang);
                g.Children.Add(crista);
            }
            // Аппарат Гольджи: стопка изогнутых пластинок
            for (int k = 0; k < 4; k++)
            {
                var plate = Part(Ellipsoid(new Point3D(0, k * 0.06, 0), 0.22 - k * 0.02, 0.022, 0.1), Rgb(0xFFD54F));
                plate.Transform = Orient(new Point3D(0.6, 0.2, 0.55), new Vector3D(0, 0, 1), 20);
                g.Children.Add(plate);
            }
            // Лизосомы и рибосомы
            var rnd = new Random(11);
            for (int i = 0; i < 70; i++)
            {
                var v = new Vector3D(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5);
                if (v.Length < 1e-3) continue;
                v.Normalize();
                double d = 0.55 + rnd.NextDouble() * 0.4;
                bool lyso = i % 10 == 0;
                g.Children.Add(Part(Sphere(new Point3D(v.X * d * 1.1, v.Y * d * 0.9, v.Z * d * 1.1), lyso ? 0.07 : 0.025, lyso ? 14 : 8, lyso ? 10 : 6), lyso ? Rgb(0x8D6E63) : Rgb(0x37474F)));
            }
            return g;
        }

        private static Model3DGroup PlantCell()
        {
            var g = new Model3DGroup();
            double w = 1.5, h = 1.0, d = 0.9;
            // Клеточная стенка без передней грани
            var wall = new MeshGeometry3D();
            void Face(Point3D a, Point3D b, Point3D c, Point3D e) { Quad(wall, a, b, c, e); }
            var p = new[]
            {
                new Point3D(-w, -h, -d), new Point3D(w, -h, -d), new Point3D(w, h, -d), new Point3D(-w, h, -d),
                new Point3D(-w, -h, d), new Point3D(w, -h, d), new Point3D(w, h, d), new Point3D(-w, h, d)
            };
            Face(p[1], p[0], p[3], p[2]); // задняя
            Face(p[0], p[4], p[7], p[3]); // левая
            Face(p[5], p[1], p[2], p[6]); // правая
            Face(p[3], p[7], p[6], p[2]); // верх
            Face(p[0], p[1], p[5], p[4]); // низ
            wall.Freeze();
            g.Children.Add(Part(wall, Rgb(0x7CB342), Rgb(0xC5E1A5)));
            // Обрез стенки спереди (толстая рамка)
            var frame = Rgb(0x558B2F);
            g.Children.Add(Part(Rod(p[4], p[5], 0.05, 8), frame));
            g.Children.Add(Part(Rod(p[5], p[6], 0.05, 8), frame));
            g.Children.Add(Part(Rod(p[6], p[7], 0.05, 8), frame));
            g.Children.Add(Part(Rod(p[7], p[4], 0.05, 8), frame));
            // Центральная вакуоль
            g.Children.Add(Part(Ellipsoid(new Point3D(0.25, 0, -0.1), 0.85, 0.62, 0.55, 40, 24), Rgb(0x81D4FA)));
            // Ядро
            g.Children.Add(Part(Sphere(new Point3D(-1.0, 0.45, 0.1), 0.3, 28, 18), Rgb(0x7E57C2)));
            g.Children.Add(Part(Sphere(new Point3D(-0.95, 0.5, 0.35), 0.1, 14, 10), Rgb(0x4527A0)));
            // Хлоропласты с гранами
            var rnd = new Random(5);
            var spots = new[] { (-1.1, -0.6, 0.3), (-0.6, -0.8, -0.4), (1.2, 0.7, 0.2), (1.25, -0.65, -0.3), (-1.2, 0.2, -0.55), (0.6, 0.8, 0.5), (-0.3, 0.8, 0.45), (0.9, -0.82, 0.45) };
            foreach (var (x, y, z) in spots)
            {
                double ang = rnd.Next(0, 180);
                var body = Part(Ellipsoid(new Point3D(), 0.2, 0.09, 0.11, 24, 14), Rgb(0x2E7D32));
                body.Transform = Orient(new Point3D(x, y, z), new Vector3D(0, 0, 1), ang);
                g.Children.Add(body);
                for (int k = -1; k <= 1; k++)
                {
                    var grana = Part(Lathe(new[] { (0.04, -0.035), (0.04, 0.035) }, 14, true, true), Rgb(0x9CCC65));
                    grana.Transform = Orient(new Point3D(x + k * 0.1 * Math.Cos(ang * Math.PI / 180), y + k * 0.1 * Math.Sin(ang * Math.PI / 180), z + 0.08), new Vector3D(1, 0, 0), 90);
                    g.Children.Add(grana);
                }
            }
            // Митохондрии
            foreach (var (x, y, z) in new[] { (-0.5, -0.75, 0.55), (1.1, 0.0, 0.55), (-1.25, -0.2, 0.5) })
                g.Children.Add(Part(Ellipsoid(new Point3D(x, y, z), 0.14, 0.07, 0.07, 18, 12), Rgb(0xFF7043)));
            return g;
        }

        private static Model3DGroup Virus()
        {
            var g = new Model3DGroup();
            g.Children.Add(Part(Sphere(new Point3D(), 0.8, 40, 28), Rgb(0x26A69A)));
            int n = 46;
            double golden = Math.PI * (3 - Math.Sqrt(5));
            for (int i = 0; i < n; i++)
            {
                double y = 1 - 2.0 * (i + 0.5) / n, rr = Math.Sqrt(1 - y * y), a = golden * i;
                var dir = new Vector3D(rr * Math.Cos(a), y, rr * Math.Sin(a));
                var start = new Point3D() + dir * 0.75;
                var end = new Point3D() + dir * 1.12;
                g.Children.Add(Part(Rod(start, end, 0.035, 8), Rgb(0xB0BEC5)));
                g.Children.Add(Part(Sphere(end, 0.09, 14, 10), Rgb(0xE53935)));
            }
            return g;
        }

        private static Model3DGroup RedBloodCells()
        {
            var g = new Model3DGroup();
            // Двояковогнутый диск (формула Эванса–Фанга)
            MeshGeometry3D Disc() => Surface((u, v) =>
            {
                double a = 2 * Math.PI * u;
                double s = 2 * v - 1; // -1..1: низ, край, верх
                double rho = 1 - Math.Abs(s); // 0 в центре, 1 на краю
                double z = 0.5 * Math.Sqrt(Math.Max(0, 1 - rho * rho)) * (0.207 + 2.003 * rho * rho - 1.123 * Math.Pow(rho, 4));
                z = Math.Max(z, 0.02);
                return new Point3D(rho * Math.Cos(a), Math.Sign(s) * z, rho * Math.Sin(a));
            }, 48, 32);
            var cells = new[] { (0.0, 0.0, 0.0, 15.0), (1.3, 0.6, -0.4, 70.0), (-1.2, -0.5, 0.3, -50.0), (0.4, -1.0, 0.8, 100.0) };
            foreach (var (x, y, z, ang) in cells)
            {
                var c = Part(Disc(), Rgb(0xC62828), Rgb(0x8E0000));
                c.Transform = Orient(new Point3D(x, y, z), new Vector3D(1, 0.3, 0), ang);
                g.Children.Add(c);
            }
            return g;
        }

        private static Model3DGroup Neuron()
        {
            var g = new Model3DGroup();
            var bodyColor = Rgb(0xAB47BC);
            g.Children.Add(Part(Sphere(new Point3D(-1.4, 0, 0), 0.3, 28, 18), bodyColor));
            g.Children.Add(Part(Sphere(new Point3D(-1.38, 0.02, 0.18), 0.12, 16, 10), Rgb(0x4A148C)));
            var rnd = new Random(9);
            // Дендриты
            for (int i = 0; i < 7; i++)
            {
                double a = Math.PI * 0.55 + i * Math.PI * 0.9 / 6;
                var dir = new Vector3D(Math.Cos(a), Math.Sin(a), (rnd.NextDouble() - 0.5) * 0.8);
                dir.Normalize();
                var start = new Point3D(-1.4, 0, 0) + dir * 0.25;
                var bend = new Vector3D((rnd.NextDouble() - 0.5) * 0.3, (rnd.NextDouble() - 0.5) * 0.3, (rnd.NextDouble() - 0.5) * 0.3);
                Point3D Den(double t) => start + dir * (0.8 * t) + bend * Math.Sin(Math.PI * t);
                g.Children.Add(Part(Tube(Den, t => 0.07 * (1 - t) + 0.015, 20, 8), bodyColor));
                for (int k = 0; k < 2; k++)
                {
                    var from = Den(0.5 + k * 0.25);
                    var side = Vector3D.CrossProduct(dir, new Vector3D(0, 0, 1));
                    side.Normalize();
                    side *= k == 0 ? 1 : -1;
                    var bdir = dir + side * 0.8;
                    bdir.Normalize();
                    g.Children.Add(Part(Tube(t => from + bdir * (0.35 * t), t => 0.03 * (1 - t) + 0.01, 8, 6), bodyColor));
                }
            }
            // Аксон с миелиновой оболочкой
            Point3D Axon(double t) => new(-1.1 + 2.6 * t, 0.12 * Math.Sin(2 * Math.PI * t), 0);
            g.Children.Add(Part(Tube(Axon, _ => 0.045, 80, 10), bodyColor));
            for (int i = 0; i < 6; i++)
            {
                double t0 = 0.08 + i * 0.14, t1 = t0 + 0.11;
                g.Children.Add(Part(Tube(t => Axon(t0 + (t1 - t0) * t), t => 0.1 * Math.Sqrt(Math.Sin(Math.PI * Math.Clamp(t, 0.03, 0.97))), 16, 12), Rgb(0xFFF59D)));
            }
            // Окончания аксона с синапсами
            var end = Axon(1);
            for (int i = 0; i < 4; i++)
            {
                double a = -0.6 + i * 0.4;
                var dir = new Vector3D(Math.Cos(a), Math.Sin(a), (i - 1.5) * 0.2);
                dir.Normalize();
                var tip = end + dir * 0.35;
                g.Children.Add(Part(Rod(end, tip, 0.025, 8), bodyColor));
                g.Children.Add(Part(Sphere(tip, 0.06, 12, 8), Rgb(0xEC407A)));
            }
            return g;
        }

        // ---------------- анатомия ----------------

        private static Model3DGroup Eye()
        {
            var g = new Model3DGroup();
            // Склера с вырезом; изнутри видна сетчатка
            g.Children.Add(Part(Ellipsoid(new Point3D(), 1, 1, 1, 48, 32, 0.4, 1.1), Rgb(0xF5F5F5), Rgb(0xE57373)));
            // Сосудистая оболочка в разрезе (тонкий слой)
            g.Children.Add(Part(Ellipsoid(new Point3D(), 0.95, 0.95, 0.95, 48, 32, 0.4, 1.1), Rgb(0x6D4C41), Rgb(0xEF9A9A)));
            // Роговица
            g.Children.Add(Part(Surface((u, v) =>
            {
                double a = 2 * Math.PI * u, b = 0.55 * v;
                return new Point3D(0.62 * Math.Sin(b) * Math.Cos(a), 0.62 * Math.Sin(b) * Math.Sin(a), 0.52 + 0.62 * Math.Cos(b));
            }, 32, 10), Rgb(0xB3E5FC)));
            // Радужка с зрачком
            g.Children.Add(Part(Surface((u, v) =>
            {
                double a = 2 * Math.PI * u, r = 0.16 + 0.32 * v;
                return new Point3D(r * Math.Cos(a), r * Math.Sin(a), 0.86);
            }, 40, 4), Rgb(0x5D8AA8), Rgb(0x3E2723)));
            g.Children.Add(Part(Surface((u, v) =>
            {
                double a = 2 * Math.PI * u, r = 0.16 * v;
                return new Point3D(r * Math.Cos(a), r * Math.Sin(a), 0.859);
            }, 24, 2), Rgb(0x111111)));
            // Хрусталик
            g.Children.Add(Part(Ellipsoid(new Point3D(0, 0, 0.7), 0.36, 0.36, 0.14, 32, 18), Rgb(0xFFF9C4)));
            // Стекловидное тело не рисуем, чтобы было видно сетчатку. Зрительный нерв:
            g.Children.Add(Part(Tube(t => new Point3D(0.1 * t, 0, -0.9 - 0.8 * t), _ => 0.17, 16, 16), Rgb(0xFFE082)));
            // Мышцы глаза идут по склере от передней части к задней
            foreach (var (x, y) in new[] { (0.0, 1.0), (0.0, -1.0), (-1.0, 0.0) })
            {
                var (sx, sy) = (x, y);
                g.Children.Add(Part(Tube(t =>
                {
                    double th = 0.7 + 1.9 * t;
                    return new Point3D(sx * 1.05 * Math.Sin(th), sy * 1.05 * Math.Sin(th), 1.05 * Math.Cos(th));
                }, t => 0.09 * (1 - 0.5 * t), 24, 8), Rgb(0xC62828)));
            }
            // Поворачиваем глаз роговицей влево, разрезом к зрителю
            g.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -50));
            return g;
        }

        private static Model3DGroup Tooth()
        {
            var g = new Model3DGroup();
            // Коронка
            g.Children.Add(Part(Lathe(new[] { (0.45, 0.0), (0.58, 0.35), (0.6, 0.7), (0.52, 0.95), (0.3, 1.05), (0.0, 1.0) }, 48, false, false), Rgb(0xFFFDE7)));
            // Шейка и корни
            g.Children.Add(Part(Lathe(new[] { (0.47, 0.02), (0.42, -0.25) }, 40, false, false), Rgb(0xF3E5AB)));
            foreach (var x in new[] { -0.2, 0.2 })
            {
                var root = Part(Lathe(new[] { (0.22, 0.0), (0.18, -0.6), (0.07, -1.1), (0.0, -1.15) }, 24, true, false), Rgb(0xF3E5AB));
                root.Transform = Orient(new Point3D(x, -0.2, 0), new Vector3D(0, 0, 1), x > 0 ? 8 : -8);
                g.Children.Add(root);
            }
            // Десна
            g.Children.Add(Part(Torus(0.5, 0.12, 48, 16), Rgb(0xF48FB1)));
            return g;
        }

        // ---------------- химия ----------------

        private static Model3DGroup Benzene()
        {
            var atoms = new List<(string, double, double, double)>();
            var bonds = new List<(int, int)>();
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 3 * i;
                atoms.Add(("C", 1.0 * Math.Cos(a), 1.0 * Math.Sin(a), 0));
            }
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 3 * i;
                atoms.Add(("H", 1.8 * Math.Cos(a), 1.8 * Math.Sin(a), 0));
                bonds.Add((i, (i + 1) % 6));
                bonds.Add((i, i + 6));
            }
            var g = Molecule(atoms.ToArray(), bonds.ToArray());
            // Кольцо делокализованных электронов
            g.Children.Add(Part(Torus(0.55, 0.03, 64, 8), Rgb(0xFFD54F)));
            return g;
        }

        private static Model3DGroup Diamond()
        {
            var g = new Model3DGroup();
            var atom = Mat(Rgb(0x546E7A));
            var bond = Mat(Rgb(0xB0BEC5));
            const double s = 1.1;
            var pts = new List<Point3D>();
            var basis = new[] { (0.0, 0.0, 0.0), (0.0, 0.5, 0.5), (0.5, 0.0, 0.5), (0.5, 0.5, 0.0) };
            foreach (var (x, y, z) in basis)
            {
                pts.Add(new Point3D(x, y, z));
                pts.Add(new Point3D(x + 0.25, y + 0.25, z + 0.25));
            }
            // Добавляем атомы на гранях и вершинах ячейки
            for (int i = 0; i <= 1; i++) for (int j = 0; j <= 1; j++) for (int k = 0; k <= 1; k++) pts.Add(new Point3D(i, j, k));
            foreach (var (x, y, z) in new[] { (1.0, 0.5, 0.5), (0.5, 1.0, 0.5), (0.5, 0.5, 1.0) }) pts.Add(new Point3D(x, y, z));
            var uniq = new List<Point3D>();
            foreach (var p in pts) if (!uniq.Exists(q => (q - p).Length < 1e-6)) uniq.Add(p);
            foreach (var p in uniq) g.Children.Add(new GeometryModel3D(Sphere(new Point3D((p.X - 0.5) * s * 2, (p.Y - 0.5) * s * 2, (p.Z - 0.5) * s * 2), 0.14, 18, 12), atom));
            for (int i = 0; i < uniq.Count; i++)
                for (int j = i + 1; j < uniq.Count; j++)
                    if (Math.Abs((uniq[i] - uniq[j]).Length - Math.Sqrt(3) / 4) < 1e-3)
                    {
                        Point3D S(Point3D p) => new((p.X - 0.5) * s * 2, (p.Y - 0.5) * s * 2, (p.Z - 0.5) * s * 2);
                        g.Children.Add(new GeometryModel3D(Rod(S(uniq[i]), S(uniq[j]), 0.045, 10), bond));
                    }
            return g;
        }

        private static Model3DGroup Graphite()
        {
            var g = new Model3DGroup();
            var atom = Mat(Rgb(0x424242));
            var bond = Mat(Rgb(0x9E9E9E));
            var link = Mat(Rgb(0x90CAF9));
            const double a = 0.35;
            for (int layer = 0; layer < 3; layer++)
            {
                double y = (layer - 1) * 0.75;
                double shift = layer % 2 == 0 ? 0 : a;
                var pts = new List<Point3D>();
                for (int i = -3; i <= 3; i++)
                    for (int j = -3; j <= 3; j++)
                    {
                        double cx = i * a * Math.Sqrt(3) + (j % 2 != 0 ? a * Math.Sqrt(3) / 2 : 0) + shift, cz = j * a * 1.5;
                        pts.Add(new Point3D(cx, y, cz));
                        pts.Add(new Point3D(cx, y, cz + a));
                    }
                pts.RemoveAll(p => p.X * p.X + p.Z * p.Z > 1.6 * 1.6);
                foreach (var p in pts) g.Children.Add(new GeometryModel3D(Sphere(p, 0.07, 12, 8), atom));
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 1; j < pts.Count; j++)
                        if (Math.Abs((pts[i] - pts[j]).Length - a) < 1e-3)
                            g.Children.Add(new GeometryModel3D(Rod(pts[i], pts[j], 0.025, 6), bond));
                if (layer < 2)
                    foreach (var p in pts.FindAll(q => Math.Abs(q.X) < 0.5 && Math.Abs(q.Z) < 0.5))
                        g.Children.Add(new GeometryModel3D(Rod(p, p + new Vector3D(0, 0.75, 0), 0.008, 4), link));
            }
            return g;
        }

        // ---------------- география ----------------

        private static Model3DGroup EarthLayers()
        {
            var g = new Model3DGroup();
            // Слои с вырезанной четвертью: кора, мантия, внешнее и внутреннее ядро
            var layers = new (double r, Color outer, Color cut)[]
            {
                (1.0, Rgb(0x2E7D32), Rgb(0x8D6E63)),
                (0.97, Rgb(0xE65100), Rgb(0xEF6C00)),
                (0.55, Rgb(0xFFA000), Rgb(0xFFB300)),
                (0.2, Rgb(0xFFF176), Rgb(0xFFF59D)),
            };
            for (int i = 0; i < layers.Length; i++)
            {
                var (r, outer, cut) = layers[i];
                if (i == layers.Length - 1)
                {
                    g.Children.Add(Part(Sphere(new Point3D(), r, 32, 20), outer));
                    continue;
                }
                g.Children.Add(Part(Ellipsoid(new Point3D(), r, r, r, 56, 36, 0.25, 1.0), outer, cut));
                // Плоские срезы слоя по краям выреза
                double inner = layers[i + 1].r;
                foreach (var ang in new[] { 0.0, Math.PI / 2 })
                {
                    double sa = Math.Sin(ang), ca = Math.Cos(ang);
                    g.Children.Add(Part(Surface((u, v) =>
                    {
                        double b = Math.PI * u, rr = inner + (r - inner) * v;
                        return new Point3D(rr * Math.Sin(b) * sa, rr * Math.Cos(b), rr * Math.Sin(b) * ca);
                    }, 36, 2), cut));
                }
            }
            // Синий океан поверх коры
            g.Children.Add(Part(Ellipsoid(new Point3D(), 1.005, 1.005, 1.005, 56, 36, 0.55, 0.95), Rgb(0x1E88E5)));
            return g;
        }
    }
}
