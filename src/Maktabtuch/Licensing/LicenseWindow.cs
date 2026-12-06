using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Maktabtuch.Licensing
{
    /// <summary>Окно лицензии: код устройства, ввод ключа, пробный период.</summary>
    public class LicenseWindow : Window
    {
        /// <summary>true — можно работать (ключ принят или пробный период).</summary>
        public bool CanContinue { get; private set; }

        private readonly TextBlock _status = new() { FontSize = 17, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) };
        private readonly TextBox _key = new()
        {
            FontSize = 16, FontFamily = new FontFamily("Consolas"), Height = 96, TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(6)
        };
        private readonly TextBlock _error = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35)), FontSize = 15, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        private readonly TextBox _owner = new() { FontSize = 18, Padding = new Thickness(6), Margin = new Thickness(0, 4, 0, 0) };
        private readonly Button _continue;
        private LicenseState _state;

        public LicenseWindow(string? keyFile = null)
        {
            Title = "Maktabtuch — " + Loc.T("license");
            Width = 640;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "ThemePanel");
            SetResourceReference(ForegroundProperty, "ThemeFg");

            var root = new StackPanel { Margin = new Thickness(28, 22, 28, 22) };
            root.Children.Add(new TextBlock { Text = Loc.T("license"), FontSize = 28, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });
            root.Children.Add(_status);

            root.Children.Add(Muted(Loc.T("licOwner")));
            _owner.Text = LicenseManager.OwnerName;
            _owner.LostFocus += (_, _) => LicenseManager.OwnerName = _owner.Text;
            root.Children.Add(_owner);
            root.Children.Add(new Border { Height = 12 });

            root.Children.Add(Muted(Loc.T("licDeviceCode")));
            var codeRow = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var copy = Btn(Loc.T("licCopy"), () =>
            {
                LicenseManager.OwnerName = _owner.Text;
                var text = (_owner.Text.Trim().Length > 0 ? _owner.Text.Trim() + "\n" : "") + LicenseManager.DeviceCode;
                try { Clipboard.SetText(text); _error.Text = ""; ShowInfo(Loc.T("licCopied")); } catch { }
            });
            DockPanel.SetDock(copy, Dock.Right);
            codeRow.Children.Add(copy);
            codeRow.Children.Add(new TextBox
            {
                Text = LicenseManager.DeviceCode, IsReadOnly = true, FontSize = 24, FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center
            }.Also(t => t.SetResourceReference(ForegroundProperty, "ThemeFg")));
            root.Children.Add(codeRow);
            root.Children.Add(Muted(Loc.T("licSendCode")));

            root.Children.Add(new Border { Height = 16 });
            root.Children.Add(Muted(Loc.T("licEnterKey")));
            root.Children.Add(_key);
            root.Children.Add(_error);

            var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            buttons.Children.Add(Btn(Loc.T("licActivate"), () => TryActivate(_key.Text), primary: true));
            buttons.Children.Add(Btn(Loc.T("licFromFile"), PickFile));
            _continue = Btn("", () => { CanContinue = true; Close(); });
            buttons.Children.Add(_continue);
            root.Children.Add(buttons);
            Content = root;

            Refresh();
            if (keyFile != null && File.Exists(keyFile)) { _key.Text = File.ReadAllText(keyFile); TryActivate(_key.Text); }
        }

        private void Refresh()
        {
            _state = LicenseManager.Check();
            switch (_state)
            {
                case LicenseState.Licensed:
                    var lic = LicenseManager.Current!;
                    _status.Text = Loc.T("licActive") +
                        (lic.Expires is DateTime d ? " " + string.Format(Loc.T("licUntil"), d.ToString("dd.MM.yyyy"), LicenseManager.DaysLeft()) : " " + Loc.T("licForever"));
                    _continue.Content = Text(Loc.T("licContinue"));
                    ((TextBlock)_continue.Content).SetResourceReference(TextBlock.ForegroundProperty, "ThemeFg");
                    _continue.Visibility = Visibility.Visible;
                    break;
                case LicenseState.Trial:
                    _status.Text = string.Format(Loc.T("licTrial"), LicenseManager.TrialDaysLeft());
                    _continue.Content = Text(Loc.T("licTrialContinue"));
                    ((TextBlock)_continue.Content).SetResourceReference(TextBlock.ForegroundProperty, "ThemeFg");
                    _continue.Visibility = Visibility.Visible;
                    break;
                case LicenseState.Disabled:
                    _status.Text = Loc.T("licActive");
                    _continue.Content = Text(Loc.T("licContinue"));
                    ((TextBlock)_continue.Content).SetResourceReference(TextBlock.ForegroundProperty, "ThemeFg");
                    _continue.Visibility = Visibility.Visible;
                    break;
                default:
                    // Пробный период или подписка закончились: можно работать в бесплатной версии
                    _status.Text = Loc.T(_state == LicenseState.Expired ? "licExpired" : "licTrialOver") + " " + Loc.T("licFreeInfo");
                    _continue.Content = Text(Loc.T("licFreeContinue"));
                    ((TextBlock)_continue.Content).SetResourceReference(TextBlock.ForegroundProperty, "ThemeFg");
                    _continue.Visibility = Visibility.Visible;
                    break;
            }
        }

        private void TryActivate(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            LicenseManager.OwnerName = _owner.Text;
            var info = LicenseManager.Activate(key);
            if (info == null)
            {
                _error.Foreground = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));
                _error.Text = Loc.T("licBadKey");
                return;
            }
            Refresh();
            ShowInfo(Loc.T("licDone"));
            if (_state == LicenseState.Licensed) { CanContinue = true; }
        }

        private void ShowInfo(string text)
        {
            _error.Foreground = new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47));
            _error.Text = text;
        }

        private void PickFile()
        {
            var dlg = new OpenFileDialog { Filter = "Maktabtuch (*.mktkey;*.txt)|*.mktkey;*.txt|*.*|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            _key.Text = File.ReadAllText(dlg.FileName);
            TryActivate(_key.Text);
        }

        private static TextBlock Text(string s) => new() { Text = s, FontSize = 17, Margin = new Thickness(14, 0, 14, 0) };

        private static TextBlock Muted(string s)
        {
            var t = new TextBlock { Text = s, FontSize = 15, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "ThemeMuted");
            return t;
        }

        private Button Btn(string text, Action act, bool primary = false)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.FindResource("ToolButton"),
                Height = 46, Margin = new Thickness(0, 0, 8, 0), Content = Text(text)
            };
            if (primary) { b.Background = new SolidColorBrush(Color.FromRgb(0x15, 0x65, 0xC0)); ((TextBlock)b.Content).Foreground = Brushes.White; }
            else { b.SetResourceReference(BackgroundProperty, "ThemeBar"); ((TextBlock)b.Content).SetResourceReference(TextBlock.ForegroundProperty, "ThemeFg"); }
            b.Click += (_, _) => act();
            return b;
        }
    }

    internal static class Fluent
    {
        public static T Also<T>(this T o, Action<T> a) { a(o); return o; }
    }
}
