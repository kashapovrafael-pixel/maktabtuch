using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SharpGLTF.Schema2;

namespace Maktabtuch.ThreeD
{
    /// <summary>Описание 3D-модели на странице для сохранения в файл урока.</summary>
    public class MktModel
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public double Yaw { get; set; } = 25;
        public double Pitch { get; set; } = 15;
        public double Distance { get; set; } = 5.5;
        /// <summary>Встроенная модель (ключ из библиотеки) или пусто.</summary>
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        /// <summary>Своя модель в формате GLB (base64).</summary>
        public string Glb { get; set; } = "";
        /// <summary>Модель закреплена: не двигается и не меняет размер.</summary>
        public bool Locked { get; set; }
    }

    /// <summary>
    /// Живая 3D-модель прямо на странице доски, без рамки. Один палец или мышь вращают,
    /// два пальца меняют размер, колёсико — приближение. После касания появляются кнопки:
    /// красная «закрыть», замок (закрепить на месте), перемещение и уголок размера.
    /// </summary>
    public class Model3DItem : Grid
    {
        public string Key { get; }
        public byte[]? GlbBytes { get; }
        public string ModelTitle { get; }

        private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), 25);
        private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), 15);
        private readonly PerspectiveCamera _camera = new() { FieldOfView = 40 };
        private double _distance = 5.5;
        private Point? _rotateLast, _moveLast, _resizeLast;

        public event Action<Model3DItem>? DeleteRequested;
        public event Action? Changed;

        private bool _locked;
        private readonly Grid _overlay = new() { Visibility = Visibility.Collapsed };
        private readonly Border _moveHandle, _grip;
        private readonly TextBlock _lockIcon = new() { FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 18, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly System.Windows.Threading.DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromSeconds(4) };

        /// <summary>Закреплённую модель нельзя сдвинуть или изменить её размер, но можно вращать.</summary>
        public bool Locked
        {
            get => _locked;
            set
            {
                _locked = value;
                _lockIcon.Text = value ? "\uE72E" : "\uE785"; // закрытый / открытый замок
                _moveHandle.Visibility = _grip.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        public Model3DItem(string key, byte[]? glb, string title, Model3DGroup model)
        {
            Key = key;
            GlbBytes = glb;
            ModelTitle = title;
            Width = 420;
            Height = 380;
            Stylus.SetIsPressAndHoldEnabled(this, false);
            ToolTip = title;

            // Сцена без рамки: на доске видна только сама фигура
            var view = new Viewport3D { ClipToBounds = false };
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(0x60, 0x60, 0x68)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0xD0, 0xD0, 0xD0), new Vector3D(-1, -1, -2)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0x50, 0x50, 0x58), new Vector3D(1, 0.5, 1)));
            view.Children.Add(new ModelVisual3D { Content = lights });
            var rot = new Transform3DGroup();
            rot.Children.Add(new RotateTransform3D(_yaw));
            rot.Children.Add(new RotateTransform3D(_pitch));
            view.Children.Add(new ModelVisual3D { Content = Normalize(model), Transform = rot });
            view.Camera = _camera;
            UpdateCamera();

            // Почти прозрачный фон нужен, чтобы касание пустого места рядом с фигурой тоже вращало её
            var body = new Border { Background = new SolidColorBrush(Color.FromArgb(0x01, 0xFF, 0xFF, 0xFF)), Child = view, IsManipulationEnabled = true };
            Children.Add(body);

            body.MouseLeftButtonDown += (_, e) => { ShowControls(); if (e.StylusDevice != null) return; _rotateLast = e.GetPosition(body); body.CaptureMouse(); };
            body.MouseMove += (_, e) =>
            {
                if (_rotateLast == null || e.StylusDevice != null) return;
                var p = e.GetPosition(body);
                Rotate(p.X - _rotateLast.Value.X, p.Y - _rotateLast.Value.Y);
                _rotateLast = p;
                ShowControls();
            };
            body.MouseLeftButtonUp += (_, _) => { if (_rotateLast != null) Changed?.Invoke(); _rotateLast = null; body.ReleaseMouseCapture(); };
            body.MouseWheel += (_, e) => { Zoom(e.Delta > 0 ? 0.9 : 1.1); e.Handled = true; };
            body.TouchDown += (_, _) => ShowControls();
            body.ManipulationStarting += (_, e) => { e.ManipulationContainer = this; e.Mode = ManipulationModes.All; e.Handled = true; };
            body.ManipulationDelta += (_, e) =>
            {
                Rotate(e.DeltaManipulation.Translation.X, e.DeltaManipulation.Translation.Y);
                double s = (e.DeltaManipulation.Scale.X + e.DeltaManipulation.Scale.Y) / 2;
                if (!_locked && s > 0.01 && Math.Abs(s - 1) > 0.001)
                {
                    // Два пальца: меняем размер самой модели на доске
                    Width = Math.Max(160, Math.Min(1600, Width * s));
                    Height = Math.Max(160, Math.Min(1200, Height * s));
                }
                ShowControls();
                e.Handled = true;
            };
            body.ManipulationCompleted += (_, _) => Changed?.Invoke();

            // Кнопки появляются после касания и прячутся через несколько секунд
            Children.Add(_overlay);
            _overlay.Children.Add(new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x70, 0x16, 0x65, 0xC0)), BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(24), IsHitTestVisible = false
            });

            var close = Round(Color.FromRgb(0xE5, 0x39, 0x35), new TextBlock { Text = "\uE711", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 18, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            close.HorizontalAlignment = HorizontalAlignment.Right; close.VerticalAlignment = VerticalAlignment.Top;
            close.Margin = new Thickness(0, -18, -18, 0);
            Tap(close, () => DeleteRequested?.Invoke(this));
            _overlay.Children.Add(close);

            var lockBtn = Round(Color.FromRgb(0x45, 0x5A, 0x64), _lockIcon);
            lockBtn.HorizontalAlignment = HorizontalAlignment.Left; lockBtn.VerticalAlignment = VerticalAlignment.Top;
            lockBtn.Margin = new Thickness(-18, -18, 0, 0);
            Tap(lockBtn, () => { Locked = !Locked; Changed?.Invoke(); ShowControls(); });
            _overlay.Children.Add(lockBtn);

            _moveHandle = Round(Color.FromRgb(0x16, 0x65, 0xC0), new TextBlock { Text = "\uE7C2", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 18, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            _moveHandle.HorizontalAlignment = HorizontalAlignment.Center; _moveHandle.VerticalAlignment = VerticalAlignment.Top;
            _moveHandle.Margin = new Thickness(0, -18, 0, 0);
            _moveHandle.Cursor = Cursors.SizeAll;
            _overlay.Children.Add(_moveHandle);
            _moveHandle.MouseLeftButtonDown += (_, e) => { _moveLast = e.GetPosition(Parent as UIElement); _moveHandle.CaptureMouse(); e.Handled = true; };
            _moveHandle.MouseMove += (_, e) =>
            {
                if (_moveLast == null) return;
                var p = e.GetPosition(Parent as UIElement);
                Canvas.SetLeft(this, Canvas.GetLeft(this) + p.X - _moveLast.Value.X);
                Canvas.SetTop(this, Canvas.GetTop(this) + p.Y - _moveLast.Value.Y);
                _moveLast = p;
                ShowControls();
            };
            _moveHandle.MouseLeftButtonUp += (_, _) => { if (_moveLast != null) Changed?.Invoke(); _moveLast = null; _moveHandle.ReleaseMouseCapture(); };

            _grip = Round(Color.FromRgb(0x16, 0x65, 0xC0), new TextBlock { Text = "\uE740", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = 16, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            _grip.HorizontalAlignment = HorizontalAlignment.Right; _grip.VerticalAlignment = VerticalAlignment.Bottom;
            _grip.Margin = new Thickness(0, 0, -18, -18);
            _grip.Cursor = Cursors.SizeNWSE;
            _overlay.Children.Add(_grip);
            _grip.MouseLeftButtonDown += (_, e) => { _resizeLast = e.GetPosition(Parent as UIElement); _grip.CaptureMouse(); e.Handled = true; };
            _grip.MouseMove += (_, e) =>
            {
                if (_resizeLast == null) return;
                var p = e.GetPosition(Parent as UIElement);
                Width = Math.Max(160, Width + p.X - _resizeLast.Value.X);
                Height = Math.Max(160, Height + p.Y - _resizeLast.Value.Y);
                _resizeLast = p;
                ShowControls();
                e.Handled = true;
            };
            _grip.MouseLeftButtonUp += (_, _) => { if (_resizeLast != null) Changed?.Invoke(); _resizeLast = null; _grip.ReleaseMouseCapture(); };

            _hideTimer.Tick += (_, _) =>
            {
                if (_moveLast != null || _resizeLast != null || _rotateLast != null) return;
                _hideTimer.Stop();
                _overlay.Visibility = Visibility.Collapsed;
            };
            Locked = false;
        }

        /// <summary>Показать кнопки (закрыть, замок, перемещение, размер) на несколько секунд.</summary>
        public void ShowControls()
        {
            _overlay.Visibility = Visibility.Visible;
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        private static Border Round(Color c, UIElement child) => new()
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(c),
            BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Child = child, Cursor = Cursors.Hand,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.35 }
        };

        private static void Tap(UIElement e, Action act)
        {
            e.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; act(); };
            e.MouseLeftButtonDown += (_, ev) => ev.Handled = true;
        }

        internal static Model3DGroup Normalize(Model3DGroup model)
        {
            var b = model.Bounds;
            if (b.IsEmpty) return model;
            double size = Math.Max(b.SizeX, Math.Max(b.SizeY, b.SizeZ));
            double k = size > 0 ? 2.0 / size : 1;
            var t = new Transform3DGroup();
            t.Children.Add(new TranslateTransform3D(-(b.X + b.SizeX / 2), -(b.Y + b.SizeY / 2), -(b.Z + b.SizeZ / 2)));
            t.Children.Add(new ScaleTransform3D(k, k, k));
            var wrapper = new Model3DGroup { Transform = t };
            wrapper.Children.Add(model);
            return wrapper;
        }

        public void SetView(double yaw, double pitch, double distance)
        {
            _yaw.Angle = yaw;
            _pitch.Angle = pitch;
            _distance = distance;
            UpdateCamera();
        }

        private void Rotate(double dx, double dy)
        {
            _yaw.Angle += dx * 0.5;
            _pitch.Angle = Math.Max(-89, Math.Min(89, _pitch.Angle + dy * 0.5));
        }

        private void Zoom(double factor)
        {
            _distance = Math.Max(1.8, Math.Min(12, _distance * factor));
            UpdateCamera();
            Changed?.Invoke();
        }

        private void UpdateCamera()
        {
            _camera.Position = new Point3D(0, 0, _distance);
            _camera.LookDirection = new Vector3D(0, 0, -_distance);
            _camera.UpDirection = new Vector3D(0, 1, 0);
        }

        public MktModel ToMkt() => new()
        {
            X = Canvas.GetLeft(this),
            Y = Canvas.GetTop(this),
            W = Width,
            H = Height,
            Yaw = _yaw.Angle,
            Pitch = _pitch.Angle,
            Distance = _distance,
            Locked = _locked,
            Key = Key,
            Title = ModelTitle,
            Glb = GlbBytes != null ? Convert.ToBase64String(GlbBytes) : ""
        };

        /// <summary>Восстанавливает модель из файла урока. Возвращает null, если модель не читается.</summary>
        public static Model3DItem? FromMkt(MktModel m)
        {
            try
            {
                Model3DItem item;
                if (!string.IsNullOrEmpty(m.Glb))
                {
                    var bytes = Convert.FromBase64String(m.Glb);
                    item = new Model3DItem("", bytes, m.Title, GlbLoader.LoadGlb(bytes));
                }
                else
                {
                    var info = Shapes3D.Library.FirstOrDefault(x => x.Key == m.Key);
                    if (info == null) return null;
                    item = new Model3DItem(info.Key, null, Loc.T(info.Key), info.Build());
                }
                item.Width = m.W > 0 ? m.W : 420;
                item.Height = m.H > 0 ? m.H : 380;
                Canvas.SetLeft(item, m.X);
                Canvas.SetTop(item, m.Y);
                item.SetView(m.Yaw, m.Pitch, m.Distance > 0 ? m.Distance : 5.5);
                item.Locked = m.Locked;
                return item;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Снимки всех встроенных моделей в PNG (для проверки на сборочном сервере: --render-models папка).</summary>
    public static class ModelPreview
    {
        public static void RenderAll(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (var m in Shapes3D.Library)
            {
                const int size = 480;
                var lights = new Model3DGroup();
                lights.Children.Add(new AmbientLight(Color.FromRgb(0x60, 0x60, 0x68)));
                lights.Children.Add(new DirectionalLight(Color.FromRgb(0xD0, 0xD0, 0xD0), new Vector3D(-1, -1, -2)));
                lights.Children.Add(new DirectionalLight(Color.FromRgb(0x50, 0x50, 0x58), new Vector3D(1, 0.5, 1)));
                var rot = new Transform3DGroup();
                rot.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 25)));
                rot.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 15)));
                var vp = new Viewport3DVisual
                {
                    Viewport = new Rect(0, 0, size, size),
                    Camera = new PerspectiveCamera(new Point3D(0, 0, 5.5), new Vector3D(0, 0, -5.5), new Vector3D(0, 1, 0), 40)
                };
                vp.Children.Add(new ModelVisual3D { Content = lights });
                vp.Children.Add(new ModelVisual3D { Content = Model3DItem.Normalize(m.Build()), Transform = rot });
                var bg = new DrawingVisual();
                using (var dc = bg.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x2A, 0x30, 0x3A)), null, new Rect(0, 0, size, size));
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(bg);
                rtb.Render(vp);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using var fs = File.Create(Path.Combine(dir, m.Key + ".png"));
                enc.Save(fs);
            }
        }
    }
}
