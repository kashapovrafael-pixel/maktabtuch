using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Maktabtuch
{
    public partial class App : Application
    {
        public static string SettingsDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Maktabtuch");

        /// <summary>Снимки на сборочном сервере: ошибки пишем в журнал, окна с сообщениями не показываем.</summary>
        public static bool ScreenshotMode;

        static App()
        {
            // Мультитач через WM_POINTER включён в runtimeconfig; строка touchPointer=false в settings.txt возвращает старый способ
            try
            {
                var f = Path.Combine(SettingsDir, "settings.txt");
                if (File.Exists(f) && File.ReadAllLines(f).Any(l => l.Trim().Replace(" ", "") == "touchPointer=false"))
                    AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.EnablePointerSupport", false);
            }
            catch { }
        }

        private void OnStartup(object sender, StartupEventArgs e)
        {
            if (e.Args.Length == 2 && e.Args[0] == "--render-models")
            {
                ThreeD.ModelPreview.RenderAll(e.Args[1]);
                Shutdown();
                return;
            }
            void Trace(string m)
            {
                if (e.Args.Length == 2 && e.Args[0] == "--screenshot")
                    try { Directory.CreateDirectory(e.Args[1]); File.AppendAllText(Path.Combine(e.Args[1], "trace.txt"), $"{DateTime.Now:HH:mm:ss.fff} {m}\n"); } catch { }
            }
            Trace("start");
            AppDomain.CurrentDomain.UnhandledException += (_, ev) => Trace("unhandled: " + ev.ExceptionObject);
            Exit += (_, ev) => Trace("exit " + ev.ApplicationExitCode + "\n" + Environment.StackTrace);
            // Все окна программы (тесты, игры, шаблоны, вопросы) всегда поверх доски и видны на экране
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((o, _) =>
            {
                if (o is not Window w || w is Maktabtuch.MainWindow) return;
                if (w.Owner == null && MainWindow is Window main && main != w && main.IsLoaded) { try { w.Owner = main; } catch { } }
                w.Topmost = true;
                var wa = SystemParameters.WorkArea;
                if (w.ActualWidth > 0 && (w.Left < wa.Left - 20 || w.Top < wa.Top - 20 || w.Left + 80 > wa.Right || w.Top + 80 > wa.Bottom))
                {
                    w.Left = wa.Left + Math.Max(0, (wa.Width - w.ActualWidth) / 2);
                    w.Top = wa.Top + Math.Max(0, (wa.Height - w.ActualHeight) / 2);
                }
                w.Activate();
            }));
            // Esc закрывает любое дополнительное окно, даже если его не видно
            EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new System.Windows.Input.KeyEventHandler((o, ke) =>
            {
                if (ke.Key == System.Windows.Input.Key.Escape && o is Window w && w is not Maktabtuch.MainWindow && w is not Licensing.LicenseWindow) { ke.Handled = true; w.Close(); }
            }));
            Loc.Lang = Settings.Current.Lang;
            Theme.Apply(Settings.Current.Theme);
            Trace("theme");
            var win = new MainWindow();
            Trace("window");
            if (e.Args.Length == 2 && e.Args[0] == "--screenshot")
            {
                ScreenshotMode = true;
                win.WindowState = WindowState.Normal;
                win.Width = 1600;
                win.Height = 900;
                win.Loaded += async (_, _) =>
                {
                    Trace("loaded");
                    try { await win.CaptureScreensAsync(e.Args[1]); }
                    catch (Exception ex) { File.WriteAllText(Path.Combine(e.Args[1], "error.txt"), ex.ToString()); }
                    Shutdown();
                };
                win.Show();
                return;
            }
            string? keyFile = e.Args.Length > 0 && e.Args[0].EndsWith(".mktkey", StringComparison.OrdinalIgnoreCase) ? e.Args[0] : null;
            var state = Licensing.LicenseManager.Check();
            bool endingSoon = state == Licensing.LicenseState.Licensed && Licensing.LicenseManager.DaysLeft() <= 7;
            if (state != Licensing.LicenseState.Disabled && (state != Licensing.LicenseState.Licensed || keyFile != null || endingSoon))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var lw = new Licensing.LicenseWindow(keyFile);
                lw.ShowDialog();
                if (!lw.CanContinue) { Shutdown(); return; }
                ShutdownMode = ShutdownMode.OnMainWindowClose;
            }
            MainWindow = win;
            win.Show();
            if (keyFile != null) return;
            if (e.Args.Length > 0 && File.Exists(e.Args[0]) && e.Args[0].EndsWith(".mktgame", StringComparison.OrdinalIgnoreCase))
                win.OpenGameFile(e.Args[0]);
            else if (e.Args.Length > 0 && File.Exists(e.Args[0]) && e.Args[0].EndsWith(".mkttest", StringComparison.OrdinalIgnoreCase))
                win.OpenTestFile(e.Args[0]);
            else if (e.Args.Length > 0 && File.Exists(e.Args[0])) win.OpenFile(e.Args[0]);
            else if (Autosave.Exists) win.RecoverAutosave();
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                File.AppendAllText(Path.Combine(SettingsDir, "error.log"), $"{DateTime.Now:u} {e.Exception}\n\n");
            }
            catch { /* журнал не обязателен */ }
            if (ScreenshotMode) { e.Handled = true; return; }
            if (Environment.GetCommandLineArgs().Contains("--screenshot")) { e.Handled = true; return; }
            e.Handled = true;
            // Не модальное окно с ошибкой: оно не может спрятаться за доской и заблокировать программу
            try { (MainWindow as MainWindow)?.ShowError(e.Exception.Message); }
            catch { }
        }
    }

    public class Settings
    {
        public static Settings Current { get; } = Load();

        public string Lang { get; set; } = "ru";
        /// <summary>Край экрана для панели инструментов: Bottom, Top, Left, Right.</summary>
        public string Dock { get; set; } = "Bottom";
        /// <summary>Адрес списка учебников (JSON). Пусто — только встроенный список.</summary>
        public string CatalogUrl { get; set; } = "";
        /// <summary>Размер панели инструментов: S, M, L.</summary>
        public string IconSize { get; set; } = "M";
        /// <summary>Оформление панели и меню: dark или light.</summary>
        public string Theme { get; set; } = "dark";
        /// <summary>Масштаб содержимого окон тестов, 3D и игр.</summary>
        public double DialogScale { get; set; } = 1.0;
        /// <summary>Пароль своей точки доступа Wi-Fi (создаётся один раз).</summary>
        public string HotspotPassword { get; set; } = "";
        /// <summary>Язык, выбранный в установщике, который уже применён (чтобы переустановка с другим языком его сменила).</summary>
        public string InstallLang { get; set; } = "";
        /// <summary>Избранные инструменты на панели (ключи через запятую).</summary>
        public string Favorites { get; set; } = "";
        public System.Collections.Generic.List<string> FavoriteList
        {
            get => new(Favorites.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            set => Favorites = string.Join(",", value);
        }

        private static string FilePath => Path.Combine(App.SettingsDir, "settings.txt");

        private static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        var key = line.Substring(0, eq).Trim();
                        var val = line.Substring(eq + 1).Trim();
                        switch (key)
                        {
                            case "lang": s.Lang = val is "uz" or "en" ? val : "ru"; break;
                            case "dock": s.Dock = val; break;
                            case "catalogUrl": s.CatalogUrl = val; break;
                            case "iconSize": s.IconSize = val is "S" or "L" ? val : "M"; break;
                            case "theme": s.Theme = val == "light" ? "light" : "dark"; break;
                            case "favorites": s.Favorites = val; break;
                            case "hotspotPassword": s.HotspotPassword = val; break;
                            case "installLang": s.InstallLang = val; break;
                            case "dialogScale": if (double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ds)) s.DialogScale = Math.Max(0.6, Math.Min(1.6, ds)); break;
                        }
                    }
            }
            catch { /* настройки по умолчанию */ }
            // Язык из установщика: {app}\install.ini, строка lang=uz|ru|en
            try
            {
                var ini = Path.Combine(AppContext.BaseDirectory, "install.ini");
                if (File.Exists(ini))
                {
                    var lang = File.ReadAllLines(ini).Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("lang="))?.Substring(5).Trim();
                    if (lang is "uz" or "ru" or "en" && lang != s.InstallLang)
                    {
                        s.Lang = lang;
                        s.InstallLang = lang;
                        s.Save();
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(App.SettingsDir);
                File.WriteAllText(FilePath, $"lang={Lang}\ndock={Dock}\ncatalogUrl={CatalogUrl}\niconSize={IconSize}\ntheme={Theme}\ndialogScale={DialogScale.ToString(System.Globalization.CultureInfo.InvariantCulture)}\nhotspotPassword={HotspotPassword}\nfavorites={Favorites}\ninstallLang={InstallLang}\n");
            }
            catch { /* не критично */ }
        }
    }

    /// <summary>Тёмная или светлая тема панели инструментов и меню.</summary>
    public static class Theme
    {
        public static void Apply(string name)
        {
            bool light = name == "light";
            void Set(string key, uint argb) =>
                Application.Current.Resources[key] = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            Set("ThemeFg", light ? 0xFF1C2430 : 0xFFE8ECF2);
            Set("ThemeBar", light ? 0xFFF1F4F8 : 0xFF20242B);
            Set("ThemePanel", light ? 0xFFFFFFFF : 0xFF2A2F38);
            Set("ThemeBorder", light ? 0xFFC9D1DC : 0xFF454D5C);
            Set("ThemePressed", light ? 0xFFDCE3EC : 0xFF3A4250);
            Set("ThemeMuted", light ? 0xFF5A6575 : 0xFFB8C0CC);
        }
    }
}
