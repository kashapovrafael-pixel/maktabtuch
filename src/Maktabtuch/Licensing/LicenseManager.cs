using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Maktabtuch.Licensing
{
    public enum LicenseState { Disabled, Licensed, Trial, TrialOver, Expired }

    /// <summary>
    /// Лицензия, привязанная к устройству. Работает без интернета:
    /// код устройства считается по железу, ключ проверяется открытым ключом, вшитым в программу.
    /// </summary>
    public static class LicenseManager
    {
        public const int TrialDays = 30;

        private static byte[]? _device;
        public static byte[] Device => _device ??= ComputeDevice();
        public static string DeviceCode => LicenseFormat.DeviceCode(Device);

        /// <summary>Открытый ключ из Assets/license-public.txt. Пусто — лицензирование выключено (сборка для разработки).</summary>
        public static string PublicKey { get; } = ReadPublicKey();

        public static LicenseInfo? Current { get; private set; }

        /// <summary>Полная версия: есть ключ, идёт пробный период или лицензирование выключено.</summary>
        public static bool IsFull => Check() is LicenseState.Licensed or LicenseState.Trial or LicenseState.Disabled;

        private static string Dir
        {
            get
            {
                var common = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Maktabtuch");
                try
                {
                    Directory.CreateDirectory(common);
                    var probe = Path.Combine(common, ".w");
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    return common;
                }
                catch { return App.SettingsDir; }
            }
        }

        private static string KeyPath => Path.Combine(Dir, "license.mktkey");

        private static string ReadPublicKey()
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("license-public.txt");
                if (s == null) return "";
                using var r = new StreamReader(s);
                return string.Concat(r.ReadToEnd().Where(c => !char.IsWhiteSpace(c)));
            }
            catch { return ""; }
        }

        public static LicenseState Check()
        {
            if (PublicKey.Length == 0) return LicenseState.Disabled;
            Current = null;
            foreach (var path in new[] { KeyPath, Path.Combine(App.SettingsDir, "license.mktkey") })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var info = LicenseFormat.Verify(PublicKey, File.ReadAllText(path), Device);
                    if (info == null) continue;
                    Current = info;
                    if (info.Expires is DateTime exp && Today() > exp) return LicenseState.Expired;
                    return LicenseState.Licensed;
                }
                catch { }
            }
            return TrialDaysLeft() > 0 ? LicenseState.Trial : LicenseState.TrialOver;
        }

        /// <summary>Ввести ключ. Возвращает данные лицензии или null, если ключ не подходит к этому устройству.</summary>
        public static LicenseInfo? Activate(string key)
        {
            var info = LicenseFormat.Verify(PublicKey, key, Device);
            if (info == null) return null;
            var text = key.Trim();
            try { File.WriteAllText(KeyPath, text); }
            catch
            {
                Directory.CreateDirectory(App.SettingsDir);
                File.WriteAllText(Path.Combine(App.SettingsDir, "license.mktkey"), text);
            }
            Current = info;
            return info;
        }

        /// <summary>Название школы или владельца, которое клиент вписал в окне лицензии.</summary>
        public static string OwnerName
        {
            get { try { var f = Path.Combine(Dir, "owner.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; } catch { return ""; } }
            set { try { File.WriteAllText(Path.Combine(Dir, "owner.txt"), value.Trim()); } catch { } }
        }

        /// <summary>Дней до конца подписки (int.MaxValue — бессрочно или нет лицензии).</summary>
        public static int DaysLeft() =>
            Current?.Expires is DateTime exp ? Math.Max(0, (int)Math.Ceiling((exp - Today()).TotalDays)) : int.MaxValue;

        /// <summary>Напоминание о ключе в бесплатной версии — раз в день.</summary>
        public static bool ShouldRemindFree()
        {
            var last = ReadDate("r");
            var today = Today();
            if (last == today) return false;
            WriteDate("r", today);
            return true;
        }

        // ---------- Пробный период ----------

        private const string RegPath = @"Software\Maktabtuch";

        /// <summary>Сегодня, но не раньше последнего запуска (защита от перевода часов назад).</summary>
        private static DateTime Today()
        {
            var now = DateTime.UtcNow.Date;
            var last = ReadDate("l");
            if (last is DateTime l && now < l) now = l;
            else WriteDate("l", now);
            return now;
        }

        public static int TrialDaysLeft()
        {
            var today = Today();
            var start = ReadDate("s");
            if (start == null || start > today) { start = today; WriteDate("s", today); }
            return Math.Max(0, TrialDays - (int)(today - start.Value).TotalDays);
        }

        // Дата хранится в двух местах; берём самую раннюю (для «s») или самую позднюю (для «l»)
        private static DateTime? ReadDate(string name)
        {
            DateTime? a = null, b = null;
            try { if (Registry.CurrentUser.OpenSubKey(RegPath)?.GetValue(name) is string s) a = Decode(s); } catch { }
            try { var f = Path.Combine(Dir, "." + name); if (File.Exists(f)) b = Decode(File.ReadAllText(f)); } catch { }
            if (a == null) return b;
            if (b == null) return a;
            return name == "s" ? (a < b ? a : b) : (a > b ? a : b); // для «l» и «r» — самая поздняя
        }

        private static void WriteDate(string name, DateTime d)
        {
            var s = Encode(d);
            try { using var k = Registry.CurrentUser.CreateSubKey(RegPath); k.SetValue(name, s); } catch { }
            try { File.WriteAllText(Path.Combine(Dir, "." + name), s); } catch { }
        }

        private static string Encode(DateTime d)
        {
            long days = (long)(d.Date - DateTime.UnixEpoch).TotalDays;
            var raw = BitConverter.GetBytes(days ^ 0x5A17C3L);
            var mac = SHA256.HashData(raw.Concat(Device).ToArray()).Take(4);
            return Convert.ToBase64String(raw.Concat(mac).ToArray());
        }

        private static DateTime? Decode(string s)
        {
            try
            {
                var b = Convert.FromBase64String(s.Trim());
                if (b.Length != 12) return null;
                var raw = b.Take(8).ToArray();
                if (!SHA256.HashData(raw.Concat(Device).ToArray()).Take(4).SequenceEqual(b.Skip(8))) return null;
                return DateTime.UnixEpoch.AddDays(BitConverter.ToInt64(raw) ^ 0x5A17C3L);
            }
            catch { return null; }
        }

        // ---------- Отпечаток устройства ----------

        private static byte[] ComputeDevice()
        {
            var parts = new[]
            {
                Wmi("Win32_ComputerSystemProduct", "UUID"),
                Wmi("Win32_BaseBoard", "SerialNumber"),
                Wmi("Win32_Processor", "ProcessorId"),
            };
            var input = "MKT1|" + string.Join("|", parts.Select(p => Meaningful(p) ? p.ToUpperInvariant() : ""));
            if (!parts.Any(Meaningful))
            {
                string guid = "";
                try { guid = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography")?.GetValue("MachineGuid") as string ?? ""; } catch { }
                input += "|" + (guid.Length > 0 ? guid : Environment.MachineName);
            }
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return hash.Take(LicenseFormat.DeviceBytes).ToArray();
        }

        private static bool Meaningful(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            var t = s.Trim().ToLowerInvariant();
            if (t.Distinct().Count() <= 2) return false; // 0000..., FFFF-FFFF...
            string[] junk = { "default string", "to be filled", "not specified", "none", "system serial", "o.e.m", "oem", "not applicable", "123456789" };
            return !junk.Any(t.Contains);
        }

        private static string Wmi(string cls, string prop)
        {
            try
            {
                using var s = new ManagementObjectSearcher($"SELECT {prop} FROM {cls}");
                foreach (var o in s.Get())
                    if (o[prop]?.ToString() is string v && v.Trim().Length > 0) return v.Trim();
            }
            catch { }
            return "";
        }
    }
}
