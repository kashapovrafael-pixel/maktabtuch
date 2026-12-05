using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Windows.Devices.WiFiDirect;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;
using Windows.Security.Credentials;

namespace Maktabtuch.Quiz
{
    /// <summary>
    /// Своя точка доступа Wi-Fi на панели или ноутбуке, чтобы ученики подключались без школьной сети.
    /// Сначала пробуем «Мобильный хот-спот» Windows (если есть подключение к сети),
    /// иначе — точку доступа Wi-Fi Direct (работает без интернета).
    /// </summary>
    public static class Hotspot
    {
        private static WiFiDirectAdvertisementPublisher? _publisher;
        private static NetworkOperatorTetheringManager? _tethering;

        public static bool Active { get; private set; }
        public static string Ssid { get; private set; } = "";
        public static string Password { get; private set; } = "";

        /// <summary>Строка для QR-кода: телефон сразу подключается к сети.</summary>
        public static string WifiQr => $"WIFI:T:WPA;S:{Escape(Ssid)};P:{Escape(Password)};;";

        private static string Escape(string s) => string.Concat(s.Select(c => "\\;,:\"".Contains(c) ? "\\" + c : c.ToString()));

        /// <summary>Есть ли у устройства сеть, к которой могут подключиться ученики (Wi-Fi или кабель).</summary>
        public static bool HasLocalNetwork()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces().Any(n =>
                    n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet &&
                    !n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) &&
                    n.GetIPProperties().UnicastAddresses.Any(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")) &&
                    n.GetIPProperties().GatewayAddresses.Any());
            }
            catch { return false; }
        }

        private static void MakeCredentials()
        {
            if (Ssid.Length > 0) return;
            var s = Settings.Current;
            if (string.IsNullOrEmpty(s.HotspotPassword))
            {
                var r = new Random();
                s.HotspotPassword = string.Concat(Enumerable.Range(0, 8).Select(_ => (char)('0' + r.Next(10))));
                s.Save();
            }
            Ssid = "Maktabtuch-" + Environment.MachineName.Where(char.IsLetterOrDigit).Take(6).Aggregate("", (a, c) => a + c).ToUpperInvariant();
            Password = s.HotspotPassword;
        }

        /// <summary>Включить точку доступа. Возвращает null при успехе или текст ошибки.</summary>
        public static async Task<string?> StartAsync()
        {
            if (Active) return null;
            MakeCredentials();
            string? error = null;

            // 1. Мобильный хот-спот Windows (раздаёт текущее подключение)
            try
            {
                var profile = NetworkInformation.GetInternetConnectionProfile();
                if (profile != null)
                {
                    var mgr = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
                    var cfg = new NetworkOperatorTetheringAccessPointConfiguration { Ssid = Ssid, Passphrase = Password };
                    await mgr.ConfigureAccessPointAsync(cfg);
                    if (mgr.TetheringOperationalState == TetheringOperationalState.On) { _tethering = mgr; Active = true; return null; }
                    var res = await mgr.StartTetheringAsync();
                    if (res.Status == TetheringOperationStatus.Success) { _tethering = mgr; Active = true; return null; }
                    error = res.AdditionalErrorMessage is { Length: > 0 } m ? m : res.Status.ToString();
                }
            }
            catch (Exception ex) { error = ex.Message; }

            // 2. Точка доступа Wi-Fi Direct (без интернета)
            try
            {
                var pub = new WiFiDirectAdvertisementPublisher();
                pub.Advertisement.IsAutonomousGroupOwnerEnabled = true;
                pub.Advertisement.LegacySettings.IsEnabled = true;
                pub.Advertisement.LegacySettings.Ssid = Ssid;
                pub.Advertisement.LegacySettings.Passphrase = new PasswordCredential { Password = Password };
                pub.Start();
                for (int i = 0; i < 30 && pub.Status == WiFiDirectAdvertisementPublisherStatus.Created; i++) await Task.Delay(100);
                if (pub.Status == WiFiDirectAdvertisementPublisherStatus.Started)
                {
                    _publisher = pub;
                    Active = true;
                    await Task.Delay(1500); // адаптер получает адрес 192.168.137.1
                    return null;
                }
                try { pub.Stop(); } catch { }
                error ??= pub.Status.ToString();
            }
            catch (Exception ex) { error ??= ex.Message; }
            return error ?? "Wi-Fi";
        }

        public static async Task StopAsync()
        {
            try { _publisher?.Stop(); } catch { }
            _publisher = null;
            try { if (_tethering != null) await _tethering.StopTetheringAsync(); } catch { }
            _tethering = null;
            Active = false;
        }

        /// <summary>Адрес панели в сети точки доступа (обычно 192.168.137.1), или null.</summary>
        public static string? HotspotIp()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Select(a => a.Address)
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.ToString())
                    .FirstOrDefault(a => a.StartsWith("192.168.137."));
            }
            catch { return null; }
        }
    }
}
