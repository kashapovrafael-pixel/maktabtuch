using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using SharpGLTF.Schema2;
using Material = System.Windows.Media.Media3D.Material;
using MeshPrimitive = SharpGLTF.Schema2.MeshPrimitive;

namespace Maktabtuch.ThreeD
{
    /// <summary>Загрузка моделей glTF/GLB (открытый формат) в WPF 3D.</summary>
    public static class GlbLoader
    {
        public static Model3DGroup Load(string path) => Build(ModelRoot.Load(path));

        public static Model3DGroup LoadGlb(byte[] glb)
        {
            using var ms = new MemoryStream(glb);
            return Build(ModelRoot.ReadGLB(ms));
        }

        /// <summary>Переводит .glb или .gltf (с внешними файлами) в один GLB, чтобы хранить модель внутри урока.</summary>
        public static byte[] ToGlbBytes(string path)
        {
            if (path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) return File.ReadAllBytes(path);
            var root = ModelRoot.Load(path);
            using var ms = new MemoryStream();
            root.WriteGLB(ms);
            return ms.ToArray();
        }

        private static Model3DGroup Build(ModelRoot root)
        {
            var group = new Model3DGroup();
            var scene = root.DefaultScene ?? root.LogicalScenes.FirstOrDefault();
            var nodes = scene != null ? scene.VisualChildren.SelectMany(n => Flatten(n)) : root.LogicalNodes;
            foreach (var node in nodes)
            {
                if (node.Mesh == null) continue;
                var world = node.WorldMatrix;
                foreach (var prim in node.Mesh.Primitives)
                {
                    var model = Primitive(prim, world);
                    if (model != null) group.Children.Add(model);
                }
            }
            return group;
        }

        private static System.Collections.Generic.IEnumerable<Node> Flatten(Node n)
        {
            yield return n;
            foreach (var c in n.VisualChildren)
                foreach (var x in Flatten(c))
                    yield return x;
        }

        private static GeometryModel3D? Primitive(MeshPrimitive prim, Matrix4x4 world)
        {
            if (prim.DrawPrimitiveType != PrimitiveType.TRIANGLES) return null;
            var posAcc = prim.GetVertexAccessor("POSITION");
            if (posAcc == null) return null;
            var positions = posAcc.AsVector3Array();
            var normals = prim.GetVertexAccessor("NORMAL")?.AsVector3Array();
            var uvs = prim.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array();

            var mesh = new MeshGeometry3D();
            Matrix4x4.Invert(world, out var inv);
            var normalM = Matrix4x4.Transpose(inv);
            for (int i = 0; i < positions.Count; i++)
            {
                var p = Vector3.Transform(positions[i], world);
                mesh.Positions.Add(new Point3D(p.X, p.Y, p.Z));
                if (normals != null)
                {
                    var n = Vector3.Normalize(Vector3.TransformNormal(normals[i], normalM));
                    mesh.Normals.Add(new Vector3D(n.X, n.Y, n.Z));
                }
                if (uvs != null) mesh.TextureCoordinates.Add(new System.Windows.Point(uvs[i].X, uvs[i].Y));
            }
            foreach (var (a, b, c) in prim.GetTriangleIndices())
            {
                mesh.TriangleIndices.Add(a);
                mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(c);
            }
            mesh.Freeze();

            Material material = Shapes3D.Mat(Color.FromRgb(0xC0, 0xC4, 0xCC));
            var mat = prim.Material;
            if (mat != null)
            {
                var ch = mat.FindChannel("BaseColor");
                if (ch.HasValue)
                {
                    var c = ch.Value.Color;
                    var color = Color.FromArgb((byte)(255 * Math.Clamp(c.W, 0, 1)), (byte)(255 * Math.Clamp(c.X, 0, 1)), (byte)(255 * Math.Clamp(c.Y, 0, 1)), (byte)(255 * Math.Clamp(c.Z, 0, 1)));
                    Brush brush = new SolidColorBrush(color);
                    var tex = ch.Value.Texture?.PrimaryImage?.Content;
                    if (tex.HasValue && uvs != null)
                    {
                        try
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = new MemoryStream(tex.Value.Content.ToArray());
                            bmp.DecodePixelWidth = 1024;
                            bmp.EndInit();
                            bmp.Freeze();
                            brush = new ImageBrush(bmp) { ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile, Viewport = new System.Windows.Rect(0, 0, 1, 1) };
                        }
                        catch { /* текстура не обязательна */ }
                    }
                    brush.Freeze();
                    var g = new MaterialGroup();
                    g.Children.Add(new DiffuseMaterial(brush));
                    g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 30));
                    material = g;
                }
            }
            return new GeometryModel3D(mesh, material) { BackMaterial = material };
        }
    }
}
