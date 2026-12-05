using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace Maktabtuch.Quiz
{
    /// <summary>
    /// Как подключиться ученикам: QR-код страницы и кнопка «Своя точка доступа».
    /// Когда точка доступа включена, сначала показывается QR-код сети Wi-Fi, затем QR-код страницы.
    /// Если у устройства нет сети, точка доступа включается сама.
    /// </summary>
    public class JoinPanel : StackPanel
    {
        private readonly Func<string> _url;
        private readonly double _qrSize;
        private readonly StackPanel _content = new();
        private readonly Button _hotspotBtn;
        private readonly TextBlock _hotspotText = new() { FontSize = 17, Foreground = Brushes.White, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _note = new() { FontSize = 15, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xB7, 0x4D)), Margin = new Thickness(0, 6, 0, 0) };
        private bool _busy;

        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0xB8, 0xC0, 0xCC));

        public JoinPanel(Func<string> url, double qrSize = 380, string? hint = null)
        {
            _url = url;
            _qrSize = qrSize;
            Children.Add(_content);
            _hotspotBtn = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                Height = 50, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0),
                Content = _hotspotText
            };
            _hotspotBtn.Click += async (_, _) => await Toggle();
            Children.Add(_hotspotBtn);
            Children.Add(_note);
            if (hint != null) Children.Add(new TextBlock { Text = hint, Foreground = Muted, FontSize = 17, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            Render();
            Loaded += async (_, _) =>
            {
                if (!Hotspot.Active && !App.ScreenshotMode && !Hotspot.HasLocalNetwork()) await Toggle();
            };
        }

        private async System.Threading.Tasks.Task Toggle()
        {
            if (_busy) return;
            _busy = true;
            _hotspotText.Text = Loc.T("hotspotStarting");
            if (Hotspot.Active) { await Hotspot.StopAsync(); _note.Text = ""; }
            else
            {
                var err = await Hotspot.StartAsync();
                _note.Text = err == null ? "" : Loc.T("hotspotFailed") + " (" + err + ")";
            }
            _busy = false;
            Render();
        }

        public void Render()
        {
            _content.Children.Clear();
            _hotspotBtn.Background = new SolidColorBrush(Hotspot.Active ? Color.FromRgb(0x43, 0xA0, 0x47) : Color.FromRgb(0x3A, 0x42, 0x4D));
            _hotspotText.Text = " " + Loc.T(Hotspot.Active ? "hotspotOn" : "hotspotOff");
            if (Hotspot.Active)
            {
                double s = _qrSize * 0.55;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(Step("1. " + Loc.T("hotspotStep1"), Hotspot.WifiQr, s, $"{Hotspot.Ssid}\n{Loc.T("hotspotPass")}: {Hotspot.Password}"));
                row.Children.Add(Step("2. " + Loc.T("hotspotStep2"), _url(), s, _url()));
                _content.Children.Add(row);
            }
            else
            {
                _content.Children.Add(QrBox(_url(), _qrSize));
                _content.Children.Add(new TextBlock { Text = _url(), Foreground = Brushes.White, FontSize = 30, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 16, 0, 0), TextWrapping = TextWrapping.Wrap });
            }
        }

        private static StackPanel Step(string title, string qr, double size, string caption)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 18, 0), Width = size + 24 };
            sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(QrBox(qr, size));
            sp.Children.Add(new TextBlock { Text = caption, Foreground = Brushes.White, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        private static Border QrBox(string text, double size) => new()
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(26), Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left,
            Child = new Image { Source = Qr(text), Width = size, Height = size, Stretch = Stretch.Uniform }
        };

        public static ImageSource Qr(string text)
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data).GetGraphic(12);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(png);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
    }
}
