using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Maktabtuch.Licensing;
using Microsoft.Win32;

namespace Maktabtuch.KeyGen
{
    /// <summary>
    /// Генератор ключей лицензии Maktabtuch. Только для владельца.
    /// Секретный ключ хранится в %AppData%\MaktabtuchKeyGen\private-key.txt и никуда не отправляется.
    /// </summary>
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new KeyGenWindow());
        }
    }

    public class KeyGenWindow : Window
    {
        private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MaktabtuchKeyGen");
        private static string PrivatePath => Path.Combine(Dir, "private-key.txt");
        private static string PublicPath => Path.Combine(Dir, "public-key.txt");
        private static string LogPath => Path.Combine(Dir, "issued.csv");

        private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x20, 0x24, 0x2B));
        private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(0x2C, 0x32, 0x3B));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0xB8, 0xC0, 0xCC));
        private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0));
        private static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0x66, 0xBB, 0x6A));
        private static readonly Brush Red = new SolidColorBrush(Color.FromRgb(0xEF, 0x53, 0x50));

        private string _private = "", _public = "";
        private readonly TextBox _device = Input(), _device2 = Input(), _name = Input(), _keyOut = Input(true), _pubOut = Input(true);
        private readonly TextBlock _deviceOk = new() { FontSize = 14, Margin = new Thickness(0, 4, 0, 0) };
        private int _months = 12;
        private readonly TextBlock _untilText = new() { FontSize = 15, Margin = new Thickness(0, 6, 0, 0) };
        private readonly TextBlock _msg = new() { FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        private readonly TextBlock _firstRun = new() { FontSize = 15, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xCA, 0x28)), Margin = new Thickness(0, 0, 0, 8) };

        public KeyGenWindow()
        {
            Title = "Maktabtuch — генератор ключей";
            Width = 760; Height = 860;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Bg;
            Foreground = Brushes.White;

            bool created = LoadOrCreateKeys();

            var root = new StackPanel { Margin = new Thickness(26, 20, 26, 20) };
            root.Children.Add(new TextBlock { Text = "Генератор ключей лицензии", FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) });

            var paste = Btn("Вставить из сообщения клиента", PasteRequest);
            paste.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(paste);

            root.Children.Add(Label("Название (школа, учебный центр или имя)"));
            root.Children.Add(_name);

            root.Children.Add(Label("Код устройства (клиент видит его в Maktabtuch → Меню → Лицензия)"));
            _device.FontFamily = new FontFamily("Consolas");
            _device.FontSize = 22;
            _device.TextChanged += (_, _) => CheckDevice();
            root.Children.Add(_device);
            root.Children.Add(_deviceOk);

            root.Children.Add(Label("Второе устройство (необязательно, например ноутбук учителя)"));
            _device2.FontFamily = new FontFamily("Consolas");
            _device2.FontSize = 22;
            _device2.TextChanged += (_, _) => CheckDevice2();
            root.Children.Add(_device2);
            root.Children.Add(_device2Ok);

            root.Children.Add(Label("Срок подписки"));
            var periods = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            var periodButtons = new System.Collections.Generic.List<(Button b, int m)>();
            void Mark()
            {
                foreach (var (b, m) in periodButtons) b.Background = m == _months ? Blue : new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x4D));
                _untilText.Text = $"Ключ будет действовать до {DateTime.Today.AddMonths(_months):dd.MM.yyyy}";
                _untilText.Foreground = Muted;
            }
            foreach (var (m, t) in new[] { (1, "1 месяц"), (3, "3 месяца"), (6, "6 месяцев"), (12, "12 месяцев") })
            {
                var b = Btn(t, () => { _months = m; Mark(); });
                periodButtons.Add((b, m));
                periods.Children.Add(b);
            }
            root.Children.Add(periods);
            root.Children.Add(_untilText);
            Mark();

            var gen = Btn("Создать ключ", Generate, Blue);
            gen.Margin = new Thickness(0, 18, 0, 0);
            gen.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(gen);
            root.Children.Add(_msg);

            root.Children.Add(Label("Ключ лицензии"));
            _keyOut.Height = 110;
            _keyOut.FontFamily = new FontFamily("Consolas");
            root.Children.Add(_keyOut);
            var keyBtns = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            keyBtns.Children.Add(Btn("Копировать ключ", () => Copy(_keyOut.Text)));
            keyBtns.Children.Add(Btn("Сохранить файл ключа", SaveKeyFile));
            keyBtns.Children.Add(Btn("Список выданных ключей", () => { if (File.Exists(LogPath)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(LogPath) { UseShellExecute = true }); }));
            root.Children.Add(keyBtns);

            var sec = new StackPanel();
            sec.Children.Add(_firstRun);
            sec.Children.Add(Label("Открытый код (не секретный, он вшит в программу Maktabtuch)"));
            _pubOut.Text = _public;
            _pubOut.Height = 70;
            _pubOut.FontFamily = new FontFamily("Consolas");
            _pubOut.FontSize = 13;
            sec.Children.Add(_pubOut);
            var secBtns = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            secBtns.Children.Add(Btn("Копировать открытый код", () => Copy(_public)));
            secBtns.Children.Add(Btn("Резервная копия секретного ключа", BackupPrivate));
            secBtns.Children.Add(Btn("Загрузить секретный ключ", ImportPrivate));
            sec.Children.Add(secBtns);
            root.Children.Add(new Border { Background = Panel, CornerRadius = new CornerRadius(10), Padding = new Thickness(16), Margin = new Thickness(0, 22, 0, 0), Child = sec });

            if (created)
                _firstRun.Text = "Создан новый секретный ключ. Сделайте его резервную копию (на флешку) и пришлите открытый код, чтобы его вшили в Maktabtuch. Если секретный ключ потеряется, новые ключи для уже проданной версии создать будет нельзя.";

            Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        private bool LoadOrCreateKeys()
        {
            Directory.CreateDirectory(Dir);
            if (File.Exists(PrivatePath))
            {
                _private = File.ReadAllText(PrivatePath).Trim();
                _public = PublicFromPrivate(_private);
                return false;
            }
            (_private, _public) = LicenseFormat.NewKeyPair();
            File.WriteAllText(PrivatePath, _private);
            File.WriteAllText(PublicPath, _public);
            return true;
        }

        private static string PublicFromPrivate(string priv)
        {
            using var ec = System.Security.Cryptography.ECDsa.Create();
            ec.ImportPkcs8PrivateKey(Convert.FromBase64String(priv), out _);
            return Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
        }

        private readonly TextBlock _device2Ok = new() { FontSize = 14, Margin = new Thickness(0, 4, 0, 0) };

        /// <summary>null — поле пустое; пустой массив — код с ошибкой.</summary>
        private byte[]? CheckDevice2()
        {
            if (string.IsNullOrWhiteSpace(_device2.Text)) { _device2Ok.Text = ""; return null; }
            var dev = LicenseFormat.ParseDeviceCode(_device2.Text);
            _device2Ok.Text = dev != null ? "✓ Код верный" : "✗ Код с ошибкой, проверьте каждый знак";
            _device2Ok.Foreground = dev != null ? Green : Red;
            return dev ?? Array.Empty<byte>();
        }

        private byte[]? CheckDevice()
        {
            if (string.IsNullOrWhiteSpace(_device.Text)) { _deviceOk.Text = ""; return null; }
            var dev = LicenseFormat.ParseDeviceCode(_device.Text);
            _deviceOk.Text = dev != null ? "✓ Код верный" : "✗ Код с ошибкой, проверьте каждый знак";
            _deviceOk.Foreground = dev != null ? Green : Red;
            return dev;
        }

        private void Generate()
        {
            var dev = CheckDevice();
            if (dev == null) { Say("Введите правильный код устройства.", Red); return; }
            if (string.IsNullOrWhiteSpace(_name.Text)) { Say("Укажите название клиента (для вашего списка).", Red); return; }
            DateTime? until = DateTime.Today.AddMonths(_months);
            var dev2 = CheckDevice2();
            if (dev2 is { Length: 0 }) { Say("Исправьте код второго устройства или очистите поле.", Red); return; }
            var devices = dev2 != null ? new[] { dev, dev2 } : new[] { dev };
            var key = LicenseFormat.CreateKey(_private, devices, until);
            if (devices.Any(d => LicenseFormat.Verify(_public, key, d) == null)) { Say("Ошибка проверки ключа.", Red); return; }
            _keyOut.Text = key;
            try
            {
                if (!File.Exists(LogPath)) File.WriteAllText(LogPath, "\uFEFFДата;Клиент;Код устройства;Месяцев;До;Ключ\n", Encoding.UTF8);
                File.AppendAllText(LogPath, $"{DateTime.Now:dd.MM.yyyy HH:mm};{_name.Text.Replace(";", ",")};{LicenseFormat.DeviceCode(dev)}{(dev2 != null ? " + " + LicenseFormat.DeviceCode(dev2) : "")};{_months};{until:dd.MM.yyyy};{key}\n", Encoding.UTF8);
            }
            catch { }
            Say("Ключ создан. Отправьте его покупателю текстом или файлом.", Green);
        }

        /// <summary>Клиент присылает две строки: название и код. Разбираем текст из буфера обмена.</summary>
        private void PasteRequest()
        {
            string text;
            try { text = Clipboard.GetText(); } catch { return; }
            var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var codeLine = lines.LastOrDefault(l => LicenseFormat.ParseDeviceCode(l) != null);
            if (codeLine == null)
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, @"[0-9A-Za-z]{4}-[0-9A-Za-z]{4}-[0-9A-Za-z]{4}-[0-9A-Za-z]{4}");
                if (m.Success) codeLine = m.Value;
            }
            if (codeLine != null) _device.Text = codeLine;
            var name = lines.FirstOrDefault(l => l != codeLine);
            if (name != null) _name.Text = name;
            if (codeLine == null) Say("В скопированном тексте нет кода устройства.", Red);
        }

        private void SaveKeyFile()
        {
            if (string.IsNullOrEmpty(_keyOut.Text)) return;
            var safe = string.Concat(_name.Text.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            var dlg = new SaveFileDialog { Filter = "Ключ Maktabtuch (*.mktkey)|*.mktkey", FileName = (safe.Length > 0 ? safe : "license") + ".mktkey" };
            if (dlg.ShowDialog(this) == true) { File.WriteAllText(dlg.FileName, _keyOut.Text); Say("Файл сохранён. На компьютере покупателя его достаточно открыть двойным щелчком.", Green); }
        }

        private void BackupPrivate()
        {
            var dlg = new SaveFileDialog { Filter = "Секретный ключ (*.txt)|*.txt", FileName = "maktabtuch-private-key.txt" };
            if (dlg.ShowDialog(this) == true) { File.WriteAllText(dlg.FileName, _private); Say("Копия сохранена. Храните её в надёжном месте и никому не пересылайте.", Green); }
        }

        private void ImportPrivate()
        {
            var dlg = new OpenFileDialog { Filter = "Секретный ключ (*.txt)|*.txt|*.*|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var priv = File.ReadAllText(dlg.FileName).Trim();
                var pub = PublicFromPrivate(priv);
                if (MessageBox.Show(this, "Заменить текущий секретный ключ загруженным? Старые ключи, созданные текущим, перестанут создаваться.", "Maktabtuch", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                File.WriteAllText(PrivatePath, priv);
                File.WriteAllText(PublicPath, pub);
                _private = priv; _public = pub; _pubOut.Text = pub; _firstRun.Text = "";
                Say("Секретный ключ загружен.", Green);
            }
            catch { Say("Это не файл секретного ключа.", Red); }
        }

        private void Copy(string s) { if (s.Length > 0) { try { Clipboard.SetText(s); Say("Скопировано.", Green); } catch { } } }

        private void Say(string text, Brush color) { _msg.Text = text; _msg.Foreground = color; }

        private static TextBlock Label(string s) => new() { Text = s, FontSize = 15, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 4) };

        private static TextBox Input(bool readOnly = false) => new()
        {
            FontSize = 17, Padding = new Thickness(6), IsReadOnly = readOnly,
            TextWrapping = readOnly ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalScrollBarVisibility = readOnly ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled
        };

        private static Button Btn(string text, Action act, Brush? bg = null)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = text, FontSize = 16, Margin = new Thickness(12, 6, 12, 6), Foreground = Brushes.White },
                Background = bg ?? new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x4D)),
                BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 8, 8), Cursor = System.Windows.Input.Cursors.Hand
            };
            b.Click += (_, _) => act();
            return b;
        }
    }
}
