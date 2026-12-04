using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Maktabtuch
{
    public partial class App : Application
    {
        public static string SettingsDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Maktabtuch");

        private void OnStartup(object sender, StartupEventArgs e)
        {
            if (e.Args.Length == 2 && e.Args[0] == "--render-models")
            {
                ThreeD.ModelPreview.RenderAll(e.Args[1]);
                Shutdown();
                return;
            }
            Loc.Lang = Settings.Current.Lang;
            var win = new MainWindow();
            win.Show();
            if (e.Args.Length > 0 && File.Exists(e.Args[0]) && e.Args[0].EndsWith(".mkttest", StringComparison.OrdinalIgnoreCase))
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
            MessageBox.Show(e.Exception.Message, "Maktabtuch", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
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
                        }
                    }
            }
            catch { /* настройки по умолчанию */ }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(App.SettingsDir);
                File.WriteAllText(FilePath, $"lang={Lang}\ndock={Dock}\ncatalogUrl={CatalogUrl}\niconSize={IconSize}\n");
            }
            catch { /* не критично */ }
        }
    }
}
