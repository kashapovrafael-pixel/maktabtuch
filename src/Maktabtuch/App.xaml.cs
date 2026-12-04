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
            Loc.Lang = Settings.Load().Lang;
            var win = new MainWindow();
            win.Show();
            if (e.Args.Length > 0 && File.Exists(e.Args[0])) win.OpenFile(e.Args[0]);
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
        public string Lang { get; set; } = "ru";

        private static string FilePath => Path.Combine(App.SettingsDir, "settings.txt");

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadAllLines(FilePath))
                        if (line.StartsWith("lang=")) s.Lang = line.Substring(5).Trim() == "uz" ? "uz" : "ru";
            }
            catch { /* настройки по умолчанию */ }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(App.SettingsDir);
                File.WriteAllText(FilePath, "lang=" + Lang + "\n");
            }
            catch { /* не критично */ }
        }
    }
}
