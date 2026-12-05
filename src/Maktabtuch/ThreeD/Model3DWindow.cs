using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Microsoft.Win32;
using Maktabtuch.Quiz;
using static Maktabtuch.Quiz.QuizWindow;

namespace Maktabtuch.ThreeD
{
    /// <summary>3D-просмотрщик: вращение пальцем или мышью, масштаб двумя пальцами или колёсиком, снимок на доску.</summary>
    public class Model3DWindow : Window
    {
        /// <summary>PNG снимка, если учитель нажал «Вставить на доску».</summary>
        public byte[]? Snapshot { get; private set; }

        /// <summary>Живая модель для доски, если учитель нажал «Вставить на доску».</summary>
        public MktModel? Result { get; private set; }

        private byte[]? _glb;

        private readonly Viewport3D _view = new() { ClipToBounds = true };
        private readonly ModelVisual3D _holder = new();
        private readonly PerspectiveCamera _camera = new() { FieldOfView = 40 };
        private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), 25);
        private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), 15);
        private readonly Border _viewHost;
        private readonly TextBlock _title = new() { Foreground = Fg, FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        private double _distance = 5.5;
        private Point? _last;
        private readonly DispatcherTimer _spin = new() { Interval = TimeSpan.FromMilliseconds(33) };
        private Button _spinBtn = null!;
        private readonly StackPanel _list = new();
        private string? _selectedKey;
        private Button _addBtn = null!;
        private List<ModelInfo> _userModels = new();

        public Model3DWindow()
        {
            Title = Loc.T("models3d");
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30));
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C));
            BorderThickness = new Thickness(1);
            Loaded += (_, _) => FitToOwner(this);
            Closed += (_, _) => _spin.Stop();

            // Сцена: свет и камера
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(0x60, 0x60, 0x68)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0xD0, 0xD0, 0xD0), new Vector3D(-1, -1, -2)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0x50, 0x50, 0x58), new Vector3D(1, 0.5, 1)));
            _view.Children.Add(new ModelVisual3D { Content = lights });
            var rot = new Transform3DGroup();
            rot.Children.Add(new RotateTransform3D(_yaw));
            rot.Children.Add(new RotateTransform3D(_pitch));
            _holder.Transform = rot;
            _view.Children.Add(_holder);
            _view.Camera = _camera;
            UpdateCamera();

            var root = new DockPanel { Margin = new Thickness(20) };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var close = Quiz.QuizWindow.Danger(Btn("", Loc.T("close"), () => Close(), iconOnly: true));
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock { Text = Loc.T("models3d"), Foreground = Fg, FontSize = 32, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            // Слева — библиотека
            var left = new DockPanel { Width = 330, Margin = new Thickness(0, 0, 16, 0) };
            var openGlb = Btn("", Loc.T("openGlb"), OpenGlb);
            openGlb.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(openGlb, Dock.Bottom);
            left.Children.Add(openGlb);
            _addBtn = Btn("\uE710", Loc.T("addToLibrary"), AddToLibrary);
            _addBtn.Margin = new Thickness(0, 10, 0, 0);
            _addBtn.Visibility = Visibility.Collapsed;
            DockPanel.SetDock(_addBtn, Dock.Bottom);
            left.Children.Add(_addBtn);
            left.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, PanningMode = PanningMode.VerticalOnly });
            DockPanel.SetDock(left, Dock.Left);
            root.Children.Add(left);

            // Кнопки под сценой
            var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            actions.Children.Add(Btn("", Loc.T("insertSnapshot"), InsertLive, primary: true));
            actions.Children.Add(Btn("\uEB9F", Loc.T("insertPicture"), InsertSnapshot));
            _spinBtn = Btn("", Loc.T("autoRotate"), ToggleSpin);
            actions.Children.Add(_spinBtn);
            actions.Children.Add(Btn("", Loc.T("resetView"), ResetView));
            actions.Children.Add(new TextBlock { Text = Loc.T("model3dHint"), Foreground = Muted, FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 520 });
            DockPanel.SetDock(actions, Dock.Bottom);
            root.Children.Add(actions);

            var center = new DockPanel();
            DockPanel.SetDock(_title, Dock.Top);
            center.Children.Add(_title);
            _viewHost = new Border
            {
                CornerRadius = new CornerRadius(26),
                Background = new RadialGradientBrush(Color.FromRgb(0x3A, 0x44, 0x55), Color.FromRgb(0x1B, 0x1F, 0x27)),
                Child = _view,
                IsManipulationEnabled = true
            };
            center.Children.Add(_viewHost);
            root.Children.Add(center);
            Content = root;

            // Мышь
            _viewHost.MouseLeftButtonDown += (_, e) => { if (e.StylusDevice != null) return; _last = e.GetPosition(_viewHost); _viewHost.CaptureMouse(); };
            _viewHost.MouseMove += (_, e) =>
            {
                if (_last == null || e.StylusDevice != null) return;
                var p = e.GetPosition(_viewHost);
                Rotate(p.X - _last.Value.X, p.Y - _last.Value.Y);
                _last = p;
            };
            _viewHost.MouseLeftButtonUp += (_, _) => { _last = null; _viewHost.ReleaseMouseCapture(); };
            _viewHost.MouseWheel += (_, e) => Zoom(e.Delta > 0 ? 0.9 : 1.1);

            // Касания: один палец вращает, два — масштаб
            _viewHost.ManipulationStarting += (_, e) => { e.ManipulationContainer = _viewHost; e.Mode = ManipulationModes.All; e.Handled = true; };
            _viewHost.ManipulationDelta += (_, e) =>
            {
                Rotate(e.DeltaManipulation.Translation.X, e.DeltaManipulation.Translation.Y);
                var s = (e.DeltaManipulation.Scale.X + e.DeltaManipulation.Scale.Y) / 2;
                if (s > 0.01 && Math.Abs(s - 1) > 0.001) Zoom(1 / s);
                e.Handled = true;
            };

            _spin.Tick += (_, _) => _yaw.Angle += 1.2;

            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

            BuildList();
            Show(Shapes3D.Library[0]);
        }

        private void BuildList()
        {
            _list.Children.Clear();
            _userModels = Shapes3D.UserModels();
            foreach (var group in Shapes3D.Library.Concat(_userModels).GroupBy(m => m.Category))
            {
                _list.Children.Add(new TextBlock { Text = Loc.T(group.Key), Foreground = Muted, FontSize = 17, Margin = new Thickness(4, 10, 0, 6) });
                foreach (var m in group)
                {
                    var model = m;
                    var b = Btn("", Loc.T(m.Key), () => Show(model), selected: m.Key == _selectedKey);
                    b.Margin = new Thickness(0, 0, 0, 6);
                    b.HorizontalAlignment = HorizontalAlignment.Stretch;
                    _list.Children.Add(b);
                }
            }
        }

        private void Show(ModelInfo m)
        {
            _selectedKey = m.Key;
            _glb = null;
            if (m.File != null)
            {
                try
                {
                    _glb = GlbLoader.ToGlbBytes(m.File);
                    SetModel(GlbLoader.LoadGlb(_glb), m.Key);
                }
                catch (Exception ex)
                {
                    Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message);
                    return;
                }
            }
            else SetModel(m.Build(), Loc.T(m.Key));
            _addBtn.Visibility = Visibility.Collapsed;
            BuildList();
        }

        private void SetModel(Model3DGroup model, string title)
        {
            // Центрируем и приводим к единому размеру
            var b = model.Bounds;
            if (!b.IsEmpty)
            {
                double size = Math.Max(b.SizeX, Math.Max(b.SizeY, b.SizeZ));
                double k = size > 0 ? 2.0 / size : 1;
                var t = new Transform3DGroup();
                t.Children.Add(new TranslateTransform3D(-(b.X + b.SizeX / 2), -(b.Y + b.SizeY / 2), -(b.Z + b.SizeZ / 2)));
                t.Children.Add(new ScaleTransform3D(k, k, k));
                var wrapper = new Model3DGroup { Transform = t };
                wrapper.Children.Add(model);
                model = wrapper;
            }
            _holder.Content = model;
            _title.Text = title;
            ResetView();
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
        }

        private void UpdateCamera()
        {
            _camera.Position = new Point3D(0, 0, _distance);
            _camera.LookDirection = new Vector3D(0, 0, -_distance);
            _camera.UpDirection = new Vector3D(0, 1, 0);
        }

        private void ResetView()
        {
            _yaw.Angle = 25;
            _pitch.Angle = 15;
            _distance = 5.5;
            UpdateCamera();
        }

        private void ToggleSpin()
        {
            if (_spin.IsEnabled) _spin.Stop(); else _spin.Start();
            _spinBtn.Background = _spin.IsEnabled ? Accent : ButtonBg;
        }

        private void OpenGlb()
        {
            var dlg = new OpenFileDialog { Filter = Loc.T("glbFilter") };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                Cursor = Cursors.Wait;
                var bytes = GlbLoader.ToGlbBytes(dlg.FileName);
                var model = GlbLoader.LoadGlb(bytes);
                _glb = bytes;
                _selectedKey = null;
                SetModel(model, Path.GetFileNameWithoutExtension(dlg.FileName));
                BuildList();
                _addBtn.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("openError") + "\n" + ex.Message);
            }
            finally
            {
                Cursor = null;
            }
        }

        /// <summary>Копирует открытую модель в «Мои модели», чтобы она всегда была в списке.</summary>
        private void AddToLibrary()
        {
            if (_glb == null) return;
            try
            {
                Directory.CreateDirectory(Shapes3D.UserDir);
                var name = string.Concat(_title.Text.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                if (string.IsNullOrWhiteSpace(name)) name = "model";
                var path = Path.Combine(Shapes3D.UserDir, name + ".glb");
                for (int i = 2; File.Exists(path); i++) path = Path.Combine(Shapes3D.UserDir, $"{name} {i}.glb");
                File.WriteAllBytes(path, _glb);
                _selectedKey = Path.GetFileNameWithoutExtension(path);
                _addBtn.Visibility = Visibility.Collapsed;
                BuildList();
                Dialog.Info(this, Loc.T("addedToLibrary"));
            }
            catch (Exception ex)
            {
                Dialog.Info(this, Loc.T("saveError") + "\n" + ex.Message);
            }
        }

        private void InsertLive()
        {
            Result = new MktModel
            {
                Key = _selectedKey ?? "",
                Glb = _glb != null ? Convert.ToBase64String(_glb) : "",
                Title = _title.Text,
                Yaw = _yaw.Angle,
                Pitch = _pitch.Angle,
                Distance = _distance,
                W = 460,
                H = 420
            };
            Close();
        }

        private void InsertSnapshot()
        {
            var dpi = VisualTreeHelper.GetDpi(_view);
            int w = Math.Max(1, (int)(_view.ActualWidth * dpi.DpiScaleX));
            int h = Math.Max(1, (int)(_view.ActualHeight * dpi.DpiScaleY));
            var rtb = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            rtb.Render(_view);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var ms = new MemoryStream();
            enc.Save(ms);
            Snapshot = ms.ToArray();
            Close();
        }
    }
}
