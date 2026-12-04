using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Maktabtuch.ThreeD
{
    public record ModelInfo(string Key, string Category, Func<Model3DGroup> Build, string? File = null);

    /// <summary>
    /// Встроенная библиотека 3D-моделей, построенных программно: геометрические тела,
    /// молекулы, кристалл, атом и Солнечная система. Ничего не скачивается и не весит.
    /// </summary>
    public static partial class Shapes3D
    {
        public static readonly List<ModelInfo> Library = new()
        {
            new("mCube", "catGeometry", () => Solid(Box(1, 1, 1), Color.FromRgb(0x42, 0xA5, 0xF5))),
            new("mCuboid", "catGeometry", () => Solid(Box(1.4, 0.8, 0.9), Color.FromRgb(0x26, 0xA6, 0x9A))),
            new("mSphere", "catGeometry", () => Solid(Sphere(new Point3D(), 0.8, 48, 32), Color.FromRgb(0xEF, 0x53, 0x50))),
            new("mCylinder", "catGeometry", () => Solid(Lathe(new[] { (0.6, -0.7), (0.6, 0.7) }, 64, true, true), Color.FromRgb(0xFF, 0xA7, 0x26))),
            new("mCone", "catGeometry", () => Solid(Lathe(new[] { (0.7, -0.7), (0.0, 0.7) }, 64, true, false), Color.FromRgb(0xAB, 0x47, 0xBC))),
            new("mFrustum", "catGeometry", () => Solid(Lathe(new[] { (0.7, -0.6), (0.35, 0.6) }, 64, true, true), Color.FromRgb(0x5C, 0x6B, 0xC0))),
            new("mPyramid", "catGeometry", () => Solid(Pyramid(4, 0.75, 1.3), Color.FromRgb(0xFF, 0xCA, 0x28))),
            new("mTetra", "catGeometry", () => Solid(Pyramid(3, 0.8, 1.1), Color.FromRgb(0x66, 0xBB, 0x6A))),
            new("mOcta", "catGeometry", () => Solid(Octahedron(0.9), Color.FromRgb(0x29, 0xB6, 0xF6))),
            new("mTriPrism", "catGeometry", () => Solid(Prism(3, 0.7, 1.2), Color.FromRgb(0xEC, 0x40, 0x7A))),
            new("mPrism", "catGeometry", () => Solid(Prism(6, 0.65, 1.2), Color.FromRgb(0x8D, 0x6E, 0x63))),
            new("mTorus", "catGeometry", () => Solid(Torus(0.6, 0.25, 64, 24), Color.FromRgb(0xFF, 0x70, 0x43))),

            new("mH2O", "catChemistry", () => Molecule(new[] { ("O", 0.0, 0.0, 0.0), ("H", 0.76, 0.59, 0.0), ("H", -0.76, 0.59, 0.0) }, new[] { (0, 1), (0, 2) })),
            new("mCO2", "catChemistry", () => Molecule(new[] { ("C", 0.0, 0.0, 0.0), ("O", 1.16, 0.0, 0.0), ("O", -1.16, 0.0, 0.0) }, new[] { (0, 1), (0, 2) }, doubleBonds: true)),
            new("mCH4", "catChemistry", () => Molecule(new[] { ("C", 0.0, 0.0, 0.0), ("H", 0.63, 0.63, 0.63), ("H", -0.63, -0.63, 0.63), ("H", -0.63, 0.63, -0.63), ("H", 0.63, -0.63, -0.63) }, new[] { (0, 1), (0, 2), (0, 3), (0, 4) })),
            new("mNH3", "catChemistry", () => Molecule(new[] { ("N", 0.0, 0.3, 0.0), ("H", 0.94, -0.08, 0.0), ("H", -0.47, -0.08, 0.81), ("H", -0.47, -0.08, -0.81) }, new[] { (0, 1), (0, 2), (0, 3) })),
            new("mO2", "catChemistry", () => Molecule(new[] { ("O", -0.6, 0.0, 0.0), ("O", 0.6, 0.0, 0.0) }, new[] { (0, 1) }, doubleBonds: true)),
            new("mC2H5OH", "catChemistry", () => Molecule(new[]
            {
                ("C", -1.2, -0.2, 0.0), ("C", 0.2, 0.4, 0.0), ("O", 1.2, -0.5, 0.0), ("H", 2.0, 0.0, 0.0),
                ("H", -1.2, -0.9, 0.85), ("H", -1.2, -0.9, -0.85), ("H", -2.0, 0.5, 0.0),
                ("H", 0.25, 1.1, 0.85), ("H", 0.25, 1.1, -0.85)
            }, new[] { (0, 1), (1, 2), (2, 3), (0, 4), (0, 5), (0, 6), (1, 7), (1, 8) })),
            new("mNaCl", "catChemistry", NaCl),
            new("mBenzene", "catChemistry", Benzene),
            new("mDiamond", "catChemistry", Diamond),
            new("mGraphite", "catChemistry", Graphite),

            new("mDNA", "catBiology", Dna),
            new("mAnimalCell", "catBiology", AnimalCell),
            new("mPlantCell", "catBiology", PlantCell),
            new("mVirus", "catBiology", Virus),
            new("mNeuron", "catBiology", Neuron),
            new("mBlood", "catBiology", RedBloodCells),

            new("mEye", "catAnatomy", Eye),
            new("mTooth", "catAnatomy", Tooth),

            new("mEarthLayers", "catGeography", EarthLayers),

            new("mAtom", "catAstronomy", Atom),
            new("mSolar", "catAstronomy", SolarSystem),
        };

        /// <summary>Папка «Мои модели»: Документы\Maktabtuch\3D. Подпапки становятся разделами библиотеки.</summary>
        public static string UserDir => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Maktabtuch", "3D");

        /// <summary>Свои модели учителя (.glb, .gltf) из папки «Мои модели».</summary>
        public static List<ModelInfo> UserModels()
        {
            var list = new List<ModelInfo>();
            try
            {
                if (!System.IO.Directory.Exists(UserDir)) return list;
                foreach (var f in System.IO.Directory.EnumerateFiles(UserDir, "*.*", System.IO.SearchOption.AllDirectories)
                             .Where(f => f.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase))
                             .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase))
                {
                    var dir = System.IO.Path.GetDirectoryName(f) ?? "";
                    var cat = string.Equals(dir.TrimEnd('\\', '/'), UserDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ? "catMyModels" : System.IO.Path.GetFileName(dir);
                    var path = f;
                    list.Add(new ModelInfo(System.IO.Path.GetFileNameWithoutExtension(f), cat, () => GlbLoader.Load(path), path));
                }
            }
            catch { /* папка недоступна — показываем только встроенные модели */ }
            return list;
        }

        // ---------------- материалы ----------------

        public static Material Mat(Color c)
        {
            var g = new MaterialGroup();
            g.Children.Add(new DiffuseMaterial(new SolidColorBrush(c)));
            g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 40));
            g.Freeze();
            return g;
        }

        private static Model3DGroup Solid(MeshGeometry3D mesh, Color c)
        {
            var g = new Model3DGroup();
            var m = Mat(c);
            g.Children.Add(new GeometryModel3D(mesh, m) { BackMaterial = m });
            return g;
        }

        // ---------------- сетки ----------------

        private static void Tri(MeshGeometry3D m, Point3D a, Point3D b, Point3D c)
        {
            // Плоские грани: у каждой свои вершины, чтобы рёбра были чёткими
            int i = m.Positions.Count;
            m.Positions.Add(a); m.Positions.Add(b); m.Positions.Add(c);
            var n = Vector3D.CrossProduct(b - a, c - a);
            n.Normalize();
            m.Normals.Add(n); m.Normals.Add(n); m.Normals.Add(n);
            m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 1); m.TriangleIndices.Add(i + 2);
        }

        private static void Quad(MeshGeometry3D m, Point3D a, Point3D b, Point3D c, Point3D d)
        {
            Tri(m, a, b, c);
            Tri(m, a, c, d);
        }

        public static MeshGeometry3D Box(double w, double h, double d)
        {
            double x = w / 2, y = h / 2, z = d / 2;
            var m = new MeshGeometry3D();
            var p = new[]
            {
                new Point3D(-x, -y, -z), new Point3D(x, -y, -z), new Point3D(x, y, -z), new Point3D(-x, y, -z),
                new Point3D(-x, -y, z), new Point3D(x, -y, z), new Point3D(x, y, z), new Point3D(-x, y, z)
            };
            Quad(m, p[4], p[5], p[6], p[7]);
            Quad(m, p[1], p[0], p[3], p[2]);
            Quad(m, p[0], p[4], p[7], p[3]);
            Quad(m, p[5], p[1], p[2], p[6]);
            Quad(m, p[7], p[6], p[2], p[3]);
            Quad(m, p[0], p[1], p[5], p[4]);
            m.Freeze();
            return m;
        }

        public static MeshGeometry3D Sphere(Point3D c, double r, int slices, int stacks)
        {
            var m = new MeshGeometry3D();
            for (int i = 0; i <= stacks; i++)
            {
                double phi = Math.PI * i / stacks;
                for (int j = 0; j <= slices; j++)
                {
                    double th = 2 * Math.PI * j / slices;
                    var n = new Vector3D(Math.Sin(phi) * Math.Cos(th), Math.Cos(phi), Math.Sin(phi) * Math.Sin(th));
                    m.Positions.Add(c + n * r);
                    m.Normals.Add(n);
                    m.TextureCoordinates.Add(new Point((double)j / slices, (double)i / stacks));
                }
            }
            int row = slices + 1;
            for (int i = 0; i < stacks; i++)
                for (int j = 0; j < slices; j++)
                {
                    int a = i * row + j, b = a + row;
                    m.TriangleIndices.Add(a); m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b);
                    m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b + 1); m.TriangleIndices.Add(b);
                }
            m.Freeze();
            return m;
        }

        /// <summary>Тело вращения по профилю (радиус, высота): цилиндр, конус, усечённый конус.</summary>
        public static MeshGeometry3D Lathe((double r, double y)[] profile, int slices, bool capBottom, bool capTop)
        {
            var m = new MeshGeometry3D();
            for (int s = 0; s < profile.Length - 1; s++)
            {
                var (r1, y1) = profile[s];
                var (r2, y2) = profile[s + 1];
                double slope = (r1 - r2) / Math.Max(1e-6, y2 - y1);
                int baseIdx = m.Positions.Count;
                for (int j = 0; j <= slices; j++)
                {
                    double th = 2 * Math.PI * j / slices;
                    double cx = Math.Cos(th), cz = Math.Sin(th);
                    var n = new Vector3D(cx, slope, cz);
                    n.Normalize();
                    m.Positions.Add(new Point3D(r1 * cx, y1, r1 * cz)); m.Normals.Add(n);
                    m.Positions.Add(new Point3D(r2 * cx, y2, r2 * cz)); m.Normals.Add(n);
                }
                for (int j = 0; j < slices; j++)
                {
                    int a = baseIdx + j * 2;
                    m.TriangleIndices.Add(a); m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(a + 2);
                    m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(a + 3); m.TriangleIndices.Add(a + 2);
                }
            }
            void Cap(double r, double y, bool up)
            {
                if (r <= 0) return;
                var center = new Point3D(0, y, 0);
                for (int j = 0; j < slices; j++)
                {
                    double t1 = 2 * Math.PI * j / slices, t2 = 2 * Math.PI * (j + 1) / slices;
                    var p1 = new Point3D(r * Math.Cos(t1), y, r * Math.Sin(t1));
                    var p2 = new Point3D(r * Math.Cos(t2), y, r * Math.Sin(t2));
                    if (up) Tri(m, center, p2, p1); else Tri(m, center, p1, p2);
                }
            }
            if (capBottom) Cap(profile[0].r, profile[0].y, false);
            if (capTop) Cap(profile[^1].r, profile[^1].y, true);
            m.Freeze();
            return m;
        }

        private static Point3D[] Ring(int n, double r, double y, double phase = 0) =>
            Enumerable.Range(0, n).Select(i =>
            {
                double t = phase + 2 * Math.PI * i / n;
                return new Point3D(r * Math.Cos(t), y, r * Math.Sin(t));
            }).ToArray();

        public static MeshGeometry3D Pyramid(int sides, double r, double h)
        {
            var m = new MeshGeometry3D();
            var b = Ring(sides, r, -h / 3, Math.PI / sides);
            var apex = new Point3D(0, h * 2 / 3, 0);
            for (int i = 0; i < sides; i++) Tri(m, b[i], apex, b[(i + 1) % sides]);
            for (int i = 1; i < sides - 1; i++) Tri(m, b[0], b[i + 1], b[i]);
            m.Freeze();
            return m;
        }

        public static MeshGeometry3D Prism(int sides, double r, double h)
        {
            var m = new MeshGeometry3D();
            var lo = Ring(sides, r, -h / 2, Math.PI / 2);
            var hi = Ring(sides, r, h / 2, Math.PI / 2);
            for (int i = 0; i < sides; i++)
            {
                int k = (i + 1) % sides;
                Quad(m, lo[i], hi[i], hi[k], lo[k]);
            }
            for (int i = 1; i < sides - 1; i++)
            {
                Tri(m, lo[0], lo[i + 1], lo[i]);
                Tri(m, hi[0], hi[i], hi[i + 1]);
            }
            m.Freeze();
            return m;
        }

        public static MeshGeometry3D Octahedron(double r)
        {
            var m = new MeshGeometry3D();
            var top = new Point3D(0, r, 0);
            var bottom = new Point3D(0, -r, 0);
            var ring = Ring(4, r, 0);
            for (int i = 0; i < 4; i++)
            {
                int k = (i + 1) % 4;
                Tri(m, ring[i], top, ring[k]);
                Tri(m, ring[k], bottom, ring[i]);
            }
            m.Freeze();
            return m;
        }

        public static MeshGeometry3D Torus(double R, double r, int seg, int sides)
        {
            var m = new MeshGeometry3D();
            for (int i = 0; i <= seg; i++)
            {
                double u = 2 * Math.PI * i / seg;
                for (int j = 0; j <= sides; j++)
                {
                    double v = 2 * Math.PI * j / sides;
                    var n = new Vector3D(Math.Cos(v) * Math.Cos(u), Math.Sin(v), Math.Cos(v) * Math.Sin(u));
                    m.Positions.Add(new Point3D((R + r * Math.Cos(v)) * Math.Cos(u), r * Math.Sin(v), (R + r * Math.Cos(v)) * Math.Sin(u)));
                    m.Normals.Add(n);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * row + j, b = a + row;
                    m.TriangleIndices.Add(a); m.TriangleIndices.Add(b); m.TriangleIndices.Add(a + 1);
                    m.TriangleIndices.Add(a + 1); m.TriangleIndices.Add(b); m.TriangleIndices.Add(b + 1);
                }
            m.Freeze();
            return m;
        }

        /// <summary>Цилиндр между двумя точками (связь в молекуле, орбита и т. п.).</summary>
        public static MeshGeometry3D Rod(Point3D a, Point3D b, double r, int slices = 16)
        {
            var m = new MeshGeometry3D();
            var axis = b - a;
            double len = axis.Length;
            if (len < 1e-6) return m;
            axis /= len;
            var tmp = Math.Abs(axis.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
            var u = Vector3D.CrossProduct(axis, tmp); u.Normalize();
            var v = Vector3D.CrossProduct(axis, u);
            for (int j = 0; j <= slices; j++)
            {
                double t = 2 * Math.PI * j / slices;
                var n = u * Math.Cos(t) + v * Math.Sin(t);
                m.Positions.Add(a + n * r); m.Normals.Add(n);
                m.Positions.Add(b + n * r); m.Normals.Add(n);
            }
            for (int j = 0; j < slices; j++)
            {
                int i = j * 2;
                m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 2); m.TriangleIndices.Add(i + 1);
                m.TriangleIndices.Add(i + 1); m.TriangleIndices.Add(i + 2); m.TriangleIndices.Add(i + 3);
            }
            m.Freeze();
            return m;
        }

        // ---------------- химия ----------------

        private static readonly Dictionary<string, (Color color, double r)> Elements = new()
        {
            ["H"] = (Color.FromRgb(0xF5, 0xF5, 0xF5), 0.25),
            ["C"] = (Color.FromRgb(0x42, 0x42, 0x42), 0.38),
            ["N"] = (Color.FromRgb(0x30, 0x50, 0xF8), 0.37),
            ["O"] = (Color.FromRgb(0xE5, 0x39, 0x35), 0.36),
            ["Na"] = (Color.FromRgb(0xAB, 0x5C, 0xF2), 0.32),
            ["Cl"] = (Color.FromRgb(0x1F, 0xD0, 0x1F), 0.42),
        };

        private static Model3DGroup Molecule((string el, double x, double y, double z)[] atoms, (int a, int b)[] bonds, bool doubleBonds = false)
        {
            var g = new Model3DGroup();
            var bondMat = Mat(Color.FromRgb(0xB0, 0xB8, 0xC4));
            foreach (var (a, b) in bonds)
            {
                var pa = new Point3D(atoms[a].x, atoms[a].y, atoms[a].z);
                var pb = new Point3D(atoms[b].x, atoms[b].y, atoms[b].z);
                if (doubleBonds)
                {
                    var off = Vector3D.CrossProduct(pb - pa, new Vector3D(0, 0, 1));
                    off.Normalize();
                    off *= 0.09;
                    g.Children.Add(new GeometryModel3D(Rod(pa + off, pb + off, 0.06), bondMat));
                    g.Children.Add(new GeometryModel3D(Rod(pa - off, pb - off, 0.06), bondMat));
                }
                else
                {
                    g.Children.Add(new GeometryModel3D(Rod(pa, pb, 0.08), bondMat));
                }
            }
            foreach (var (el, x, y, z) in atoms)
            {
                var (c, r) = Elements[el];
                g.Children.Add(new GeometryModel3D(Sphere(new Point3D(x, y, z), r, 28, 18), Mat(c)));
            }
            return g;
        }

        private static Model3DGroup NaCl()
        {
            var g = new Model3DGroup();
            var na = Mat(Elements["Na"].color);
            var cl = Mat(Elements["Cl"].color);
            var bond = Mat(Color.FromRgb(0x90, 0x98, 0xA4));
            const double s = 0.8;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        var p = new Point3D(i * s, j * s, k * s);
                        bool isNa = ((i + j + k) & 1) == 0;
                        g.Children.Add(new GeometryModel3D(Sphere(p, isNa ? 0.18 : 0.27, 20, 14), isNa ? na : cl));
                        if (i < 1) g.Children.Add(new GeometryModel3D(Rod(p, new Point3D((i + 1) * s, j * s, k * s), 0.03, 8), bond));
                        if (j < 1) g.Children.Add(new GeometryModel3D(Rod(p, new Point3D(i * s, (j + 1) * s, k * s), 0.03, 8), bond));
                        if (k < 1) g.Children.Add(new GeometryModel3D(Rod(p, new Point3D(i * s, j * s, (k + 1) * s), 0.03, 8), bond));
                    }
            return g;
        }

        // ---------------- физика и астрономия ----------------

        private static Model3DGroup Atom()
        {
            var g = new Model3DGroup();
            var proton = Mat(Color.FromRgb(0xE5, 0x39, 0x35));
            var neutron = Mat(Color.FromRgb(0x90, 0xA4, 0xAE));
            var rnd = new Random(7);
            for (int i = 0; i < 12; i++)
            {
                var v = new Vector3D(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5);
                if (v.Length > 0) v.Normalize();
                g.Children.Add(new GeometryModel3D(Sphere(new Point3D() + v * 0.14, 0.11, 16, 12), i % 2 == 0 ? proton : neutron));
            }
            var orbitMat = Mat(Color.FromRgb(0x4F, 0xC3, 0xF7));
            var electron = Mat(Color.FromRgb(0xFF, 0xEB, 0x3B));
            for (int k = 0; k < 3; k++)
            {
                var orbit = new GeometryModel3D(Torus(1.0, 0.012, 96, 8), orbitMat);
                var e = new GeometryModel3D(Sphere(new Point3D(1.0, 0, 0), 0.07, 16, 12), electron);
                var rot = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 60 * k + 20));
                var spin = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 120 * k));
                var t = new Transform3DGroup();
                t.Children.Add(rot);
                t.Children.Add(spin);
                orbit.Transform = t;
                var et = new Transform3DGroup();
                et.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 40 * k)));
                et.Children.Add(rot);
                et.Children.Add(spin);
                e.Transform = et;
                g.Children.Add(orbit);
                g.Children.Add(e);
            }
            return g;
        }

        private static Model3DGroup SolarSystem()
        {
            var g = new Model3DGroup();
            var sun = new GeometryModel3D(Sphere(new Point3D(), 0.35, 40, 28), new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x00))));
            ((GeometryModel3D)sun).BackMaterial = Mat(Color.FromRgb(0xFF, 0xB3, 0x00));
            g.Children.Add(sun);
            var planets = new (double dist, double r, Color c)[]
            {
                (0.55, 0.04, Color.FromRgb(0x9E, 0x9E, 0x9E)),
                (0.75, 0.07, Color.FromRgb(0xE6, 0xC2, 0x7A)),
                (0.97, 0.075, Color.FromRgb(0x1E, 0x88, 0xE5)),
                (1.18, 0.05, Color.FromRgb(0xD8, 0x4B, 0x2B)),
                (1.55, 0.17, Color.FromRgb(0xD9, 0xA0, 0x66)),
                (1.95, 0.14, Color.FromRgb(0xE8, 0xD3, 0x9A)),
                (2.3, 0.1, Color.FromRgb(0x80, 0xDE, 0xEA)),
                (2.6, 0.1, Color.FromRgb(0x3F, 0x51, 0xB5)),
            };
            var orbitMat = Mat(Color.FromRgb(0x55, 0x60, 0x70));
            for (int i = 0; i < planets.Length; i++)
            {
                var (d, r, c) = planets[i];
                double a = i * 0.9;
                var pos = new Point3D(d * Math.Cos(a), 0, d * Math.Sin(a));
                g.Children.Add(new GeometryModel3D(Torus(d, 0.004, 120, 4), orbitMat));
                g.Children.Add(new GeometryModel3D(Sphere(pos, r, 24, 16), Mat(c)));
                if (i == 5) g.Children.Add(new GeometryModel3D(Torus(0.24, 0.02, 48, 6), Mat(Color.FromRgb(0xC8, 0xB0, 0x80))) { Transform = new TranslateTransform3D(pos.X, pos.Y, pos.Z) });
            }
            return g;
        }
    }
}
