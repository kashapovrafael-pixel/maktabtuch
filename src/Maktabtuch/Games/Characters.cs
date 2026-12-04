using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Maktabtuch.Games
{
    /// <summary>Собственные мультяшные персонажи для игр, нарисованные простыми фигурами.</summary>
    public static class Characters
    {
        public const int Count = 8;
        public static readonly string[] Keys = { "chFox", "chBear", "chBunny", "chCat", "chOwl", "chRobot", "chDragon", "chPenguin" };

        private static SolidColorBrush B(uint rgb) => new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));


        private static Ellipse E(double w, double h, Brush fill, Brush? stroke = null, double th = 0) => new() { Width = w, Height = h, Fill = fill, Stroke = stroke, StrokeThickness = th };

        private static Path P(string data, Brush fill, Brush? stroke = null, double th = 0) => new() { Data = Geometry.Parse(data), Fill = fill, Stroke = stroke, StrokeThickness = th, StrokeLineJoin = PenLineJoin.Round };

        /// <summary>Персонаж номер kind (0…7) размером size×size.</summary>
        public static FrameworkElement Draw(int kind, double size)
        {
            var c = new Canvas { Width = 100, Height = 100 };
            var dark = B(0x26272B);
            var white = Brushes.White;
            void Eyes(double y, double r = 7, double gap = 17)
            {
                c.Children.Add(E(r * 2 + 6, r * 2 + 6, white).At(50 - gap - r - 3, y - r - 3));
                c.Children.Add(E(r * 2 + 6, r * 2 + 6, white).At(50 + gap - r - 3, y - r - 3));
                c.Children.Add(E(r * 2, r * 2, dark).At(50 - gap - r + 2, y - r + 1));
                c.Children.Add(E(r * 2, r * 2, dark).At(50 + gap - r + 2, y - r + 1));
                c.Children.Add(E(4, 4, white).At(50 - gap + 2, y - 4));
                c.Children.Add(E(4, 4, white).At(50 + gap + 2, y - 4));
            }
            void Smile(double y) => c.Children.Add(P($"M40,{y} Q50,{y + 9} 60,{y}", Brushes.Transparent, dark, 3));
            switch (kind)
            {
                case 0: // лисёнок
                    c.Children.Add(P("M18,40 L22,6 L44,28 Z", B(0xF57C00)));
                    c.Children.Add(P("M82,40 L78,6 L56,28 Z", B(0xF57C00)));
                    c.Children.Add(P("M24,30 L25,14 L37,27 Z", B(0x4E2A12)));
                    c.Children.Add(P("M76,30 L75,14 L63,27 Z", B(0x4E2A12)));
                    c.Children.Add(E(76, 70, B(0xFB8C00)).At(12, 22));
                    c.Children.Add(P("M22,62 Q50,98 78,62 Q64,70 50,70 Q36,70 22,62 Z", white));
                    Eyes(50, 6);
                    c.Children.Add(E(12, 9, dark).At(44, 66));
                    break;
                case 1: // медвежонок
                    c.Children.Add(E(28, 28, B(0x8D5A3B)).At(10, 12));
                    c.Children.Add(E(28, 28, B(0x8D5A3B)).At(62, 12));
                    c.Children.Add(E(14, 14, B(0xD7A47F)).At(17, 19));
                    c.Children.Add(E(14, 14, B(0xD7A47F)).At(69, 19));
                    c.Children.Add(E(78, 72, B(0xA0693F)).At(11, 22));
                    c.Children.Add(E(36, 26, B(0xE3BC96)).At(32, 60));
                    Eyes(48, 6);
                    c.Children.Add(E(14, 10, dark).At(43, 63));
                    Smile(76);
                    break;
                case 2: // зайчик
                    c.Children.Add(E(20, 52, B(0xE0E3E8)).At(24, 0));
                    c.Children.Add(E(20, 52, B(0xE0E3E8)).At(56, 0));
                    c.Children.Add(E(10, 38, B(0xF8BBD0)).At(29, 8));
                    c.Children.Add(E(10, 38, B(0xF8BBD0)).At(61, 8));
                    c.Children.Add(E(74, 66, B(0xEEF0F3)).At(13, 30));
                    Eyes(58, 6);
                    c.Children.Add(E(10, 8, B(0xEC407A)).At(45, 70));
                    c.Children.Add(E(12, 8, B(0xF8BBD0)).At(20, 74));
                    c.Children.Add(E(12, 8, B(0xF8BBD0)).At(68, 74));
                    break;
                case 3: // котик
                    c.Children.Add(P("M14,46 L18,10 L42,30 Z", B(0x78909C)));
                    c.Children.Add(P("M86,46 L82,10 L58,30 Z", B(0x78909C)));
                    c.Children.Add(E(78, 68, B(0x90A4AE)).At(11, 24));
                    Eyes(52, 7);
                    c.Children.Add(P("M45,66 L55,66 L50,72 Z", B(0xF48FB1)));
                    foreach (var y in new[] { 68.0, 74.0 })
                    {
                        c.Children.Add(new Line { X1 = 6, Y1 = y, X2 = 32, Y2 = y + 1, Stroke = dark, StrokeThickness = 1.5 });
                        c.Children.Add(new Line { X1 = 68, Y1 = y + 1, X2 = 94, Y2 = y, Stroke = dark, StrokeThickness = 1.5 });
                    }
                    Smile(76);
                    break;
                case 4: // совёнок
                    c.Children.Add(P("M16,28 L22,8 L36,22 Z", B(0x6D4C41)));
                    c.Children.Add(P("M84,28 L78,8 L64,22 Z", B(0x6D4C41)));
                    c.Children.Add(E(80, 80, B(0x8D6E63)).At(10, 14));
                    c.Children.Add(E(34, 34, B(0xFFE0B2)).At(15, 30));
                    c.Children.Add(E(34, 34, B(0xFFE0B2)).At(51, 30));
                    c.Children.Add(E(18, 18, dark).At(23, 38));
                    c.Children.Add(E(18, 18, dark).At(59, 38));
                    c.Children.Add(E(5, 5, white).At(32, 41));
                    c.Children.Add(E(5, 5, white).At(68, 41));
                    c.Children.Add(P("M44,62 L56,62 L50,74 Z", B(0xFFA000)));
                    break;
                case 5: // робот
                    c.Children.Add(new Line { X1 = 50, Y1 = 4, X2 = 50, Y2 = 20, Stroke = B(0x90A4AE), StrokeThickness = 3 });
                    c.Children.Add(E(12, 12, B(0xEF5350)).At(44, 0));
                    c.Children.Add(new Rectangle { Width = 76, Height = 68, RadiusX = 14, RadiusY = 14, Fill = B(0xB0BEC5), Stroke = B(0x78909C), StrokeThickness = 3 }.At(12, 20));
                    c.Children.Add(new Rectangle { Width = 8, Height = 22, RadiusX = 3, RadiusY = 3, Fill = B(0x78909C) }.At(4, 42));
                    c.Children.Add(new Rectangle { Width = 8, Height = 22, RadiusX = 3, RadiusY = 3, Fill = B(0x78909C) }.At(88, 42));
                    c.Children.Add(new Rectangle { Width = 22, Height = 18, RadiusX = 5, RadiusY = 5, Fill = B(0x263238) }.At(24, 36));
                    c.Children.Add(new Rectangle { Width = 22, Height = 18, RadiusX = 5, RadiusY = 5, Fill = B(0x263238) }.At(54, 36));
                    c.Children.Add(E(10, 10, B(0x4FC3F7)).At(30, 40));
                    c.Children.Add(E(10, 10, B(0x4FC3F7)).At(60, 40));
                    for (int i = 0; i < 5; i++) c.Children.Add(new Rectangle { Width = 6, Height = 8, Fill = i % 2 == 0 ? white : B(0x263238) }.At(35 + i * 6, 68));
                    break;
                case 6: // дракончик
                    c.Children.Add(P("M26,30 L22,8 L38,24 Z", B(0xFFD54F)));
                    c.Children.Add(P("M74,30 L78,8 L62,24 Z", B(0xFFD54F)));
                    c.Children.Add(P("M8,46 L2,30 L20,38 Z", B(0x388E3C)));
                    c.Children.Add(P("M92,46 L98,30 L80,38 Z", B(0x388E3C)));
                    c.Children.Add(E(80, 72, B(0x43A047)).At(10, 20));
                    c.Children.Add(E(50, 30, B(0xA5D6A7)).At(25, 60));
                    Eyes(46, 7);
                    c.Children.Add(E(5, 5, dark).At(42, 68));
                    c.Children.Add(E(5, 5, dark).At(53, 68));
                    Smile(76);
                    break;
                default: // пингвин
                    c.Children.Add(E(82, 80, B(0x263238)).At(9, 12));
                    c.Children.Add(P("M24,42 Q24,26 40,28 Q50,34 60,28 Q76,26 76,42 Q80,86 50,90 Q20,86 24,42 Z", white));
                    Eyes(46, 6, 14);
                    c.Children.Add(P("M41,60 L59,60 L50,72 Z", B(0xFFA726)));
                    c.Children.Add(E(12, 7, B(0xF8BBD0)).At(24, 64));
                    c.Children.Add(E(12, 7, B(0xF8BBD0)).At(64, 64));
                    break;
            }
            return new Viewbox { Width = size, Height = size, Child = c };
        }
    }
}
