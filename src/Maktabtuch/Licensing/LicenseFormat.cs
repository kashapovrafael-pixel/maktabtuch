using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Maktabtuch.Licensing
{
    /// <summary>Данные лицензии из ключа.</summary>
    public record LicenseInfo(byte[] Device, DateTime? Expires);

    /// <summary>
    /// Формат кода устройства и ключа лицензии. Общий для программы и генератора ключей.
    /// Код устройства: 9 байт отпечатка + 1 байт проверки = 16 знаков Base32 (XXXX-XXXX-XXXX-XXXX).
    /// Ключ: версия, отпечаток, срок (дни от 2026-01-01, 0 — бессрочно), подпись ECDSA P-256.
    /// Подписывает только генератор (секретный ключ у владельца), программа знает лишь открытый ключ.
    /// </summary>
    public static class LicenseFormat
    {
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // Crockford Base32
        private static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public const int DeviceBytes = 9;

        public static string Base32(byte[] data)
        {
            var sb = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (byte b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5) { sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
            }
            if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        public static byte[]? FromBase32(string text)
        {
            var bytes = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (char c0 in text.ToUpperInvariant())
            {
                char c = c0 switch { 'O' => '0', 'I' or 'L' => '1', _ => c0 };
                if (!char.IsLetterOrDigit(c)) continue; // тире, пробелы, переносы строк
                int v = Alphabet.IndexOf(c);
                if (v < 0) return null;
                buffer = (buffer << 5) | v;
                bits += 5;
                if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; buffer &= (1 << bits) - 1; }
            }
            return bytes.ToArray();
        }

        public static string Group(string s, int n = 5) =>
            string.Join("-", Enumerable.Range(0, (s.Length + n - 1) / n).Select(i => s.Substring(i * n, Math.Min(n, s.Length - i * n))));

        private static byte Check(byte[] device) => SHA256.HashData(device)[0];

        /// <summary>Код устройства для показа: XXXX-XXXX-XXXX-XXXX.</summary>
        public static string DeviceCode(byte[] device)
        {
            var b = device.Take(DeviceBytes).Append(Check(device.Take(DeviceBytes).ToArray())).ToArray();
            return Group(Base32(b), 4);
        }

        /// <summary>Разбор кода устройства (с проверкой опечаток). null — код неверный.</summary>
        public static byte[]? ParseDeviceCode(string code)
        {
            var b = FromBase32(code);
            if (b == null || b.Length != DeviceBytes + 1) return null;
            var dev = b.Take(DeviceBytes).ToArray();
            return Check(dev) == b[DeviceBytes] ? dev : null;
        }

        private const byte Version = 2;

        private static byte[] Payload(byte[] device, DateTime? expires)
        {
            int days = expires is DateTime d ? Math.Max(1, (int)(d.Date - Epoch).TotalDays) : 0;
            var p = new List<byte> { Version };
            p.AddRange(device.Take(DeviceBytes));
            p.Add((byte)(days >> 8)); p.Add((byte)(days & 0xFF));
            return p.ToArray();
        }

        /// <summary>Создать ключ (только в генераторе). privatePkcs8 — секретный ключ в Base64.</summary>
        public static string CreateKey(string privatePkcs8, byte[] device, DateTime? expires) =>
            CreateKey(privatePkcs8, new[] { device }, expires);

        /// <summary>Ключ для одного или нескольких устройств (например, панель и ноутбук учителя).</summary>
        public static string CreateKey(string privatePkcs8, IReadOnlyList<byte[]> devices, DateTime? expires)
        {
            using var ec = ECDsa.Create();
            ec.ImportPkcs8PrivateKey(Convert.FromBase64String(privatePkcs8), out _);
            byte[] payload;
            if (devices.Count == 1) payload = Payload(devices[0], expires);
            else
            {
                int days = expires is DateTime d ? Math.Max(1, (int)(d.Date - Epoch).TotalDays) : 0;
                var p = new List<byte> { 3, (byte)devices.Count };
                foreach (var dev in devices) p.AddRange(dev.Take(DeviceBytes));
                p.Add((byte)(days >> 8)); p.Add((byte)(days & 0xFF));
                payload = p.ToArray();
            }
            var sig = ec.SignData(payload, HashAlgorithmName.SHA256);
            return Group(Base32(payload.Concat(sig).ToArray()));
        }

        /// <summary>Проверить ключ. null — ключ поддельный, повреждён или от другого устройства.</summary>
        public static LicenseInfo? Verify(string publicSpki, string key, byte[] device)
        {
            try
            {
                var b = FromBase32(key);
                if (b == null || b.Length < 2) return null;
                int count, devStart;
                if (b[0] == Version) { count = 1; devStart = 1; }
                else if (b[0] == 3) { count = b[1]; devStart = 2; if (count < 1 || count > 10) return null; }
                else return null;
                int payloadLen = devStart + count * DeviceBytes + 2;
                if (b.Length < payloadLen + 64) return null;
                var payload = b.Take(payloadLen).ToArray();
                var sig = b.Skip(payloadLen).Take(64).ToArray();
                using var ec = ECDsa.Create();
                ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicSpki), out _);
                if (!ec.VerifyData(payload, sig, HashAlgorithmName.SHA256)) return null;
                var mine = device.Take(DeviceBytes).ToArray();
                bool match = Enumerable.Range(0, count).Any(i => payload.Skip(devStart + i * DeviceBytes).Take(DeviceBytes).SequenceEqual(mine));
                if (!match) return null;
                int days = (payload[payloadLen - 2] << 8) | payload[payloadLen - 1];
                return new LicenseInfo(mine, days == 0 ? null : Epoch.AddDays(days));
            }
            catch { return null; }
        }

        /// <summary>Новая пара ключей: (секретный PKCS#8, открытый SPKI), обе в Base64.</summary>
        public static (string privateKey, string publicKey) NewKeyPair()
        {
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return (Convert.ToBase64String(ec.ExportPkcs8PrivateKey()), Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo()));
        }
    }
}
