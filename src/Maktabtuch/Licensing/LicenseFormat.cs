using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Maktabtuch.Licensing
{
    /// <summary>Данные лицензии из ключа.</summary>
    public record LicenseInfo(byte[] Device, string Licensee, DateTime? Expires);

    /// <summary>
    /// Формат кода устройства и ключа лицензии. Общий для программы и генератора ключей.
    /// Код устройства: 11 байт отпечатка + 1 байт проверки, 20 знаков Base32.
    /// Ключ: версия, отпечаток, срок (дни от 2026-01-01, 0 — бессрочно), имя владельца, подпись ECDSA P-256.
    /// Подписывает только генератор (секретный ключ у владельца), программа знает лишь открытый ключ.
    /// </summary>
    public static class LicenseFormat
    {
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // Crockford Base32
        private static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public const int DeviceBytes = 11;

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

        /// <summary>Код устройства для показа: XXXXX-XXXXX-XXXXX-XXXXX.</summary>
        public static string DeviceCode(byte[] device)
        {
            var b = device.Take(DeviceBytes).Append(Check(device.Take(DeviceBytes).ToArray())).ToArray();
            return Group(Base32(b));
        }

        /// <summary>Разбор кода устройства (с проверкой опечаток). null — код неверный.</summary>
        public static byte[]? ParseDeviceCode(string code)
        {
            var b = FromBase32(code);
            if (b == null || b.Length != DeviceBytes + 1) return null;
            var dev = b.Take(DeviceBytes).ToArray();
            return Check(dev) == b[DeviceBytes] ? dev : null;
        }

        private static byte[] Payload(byte[] device, string licensee, DateTime? expires)
        {
            var name = Encoding.UTF8.GetBytes(licensee.Trim());
            if (name.Length > 60) name = name.Take(60).ToArray();
            int days = expires is DateTime d ? Math.Max(1, (int)(d.Date - Epoch).TotalDays) : 0;
            var p = new List<byte> { 1 };
            p.AddRange(device);
            p.Add((byte)(days >> 8)); p.Add((byte)(days & 0xFF));
            p.Add((byte)name.Length);
            p.AddRange(name);
            return p.ToArray();
        }

        /// <summary>Создать ключ (только в генераторе). privatePkcs8 — секретный ключ в Base64.</summary>
        public static string CreateKey(string privatePkcs8, byte[] device, string licensee, DateTime? expires)
        {
            using var ec = ECDsa.Create();
            ec.ImportPkcs8PrivateKey(Convert.FromBase64String(privatePkcs8), out _);
            var payload = Payload(device, licensee, expires);
            var sig = ec.SignData(payload, HashAlgorithmName.SHA256);
            return Group(Base32(payload.Concat(sig).ToArray()));
        }

        /// <summary>Проверить ключ. null — ключ поддельный, повреждён или от другого устройства.</summary>
        public static LicenseInfo? Verify(string publicSpki, string key, byte[] device)
        {
            try
            {
                var b = FromBase32(key);
                if (b == null || b.Length < 1 + DeviceBytes + 3 + 64 || b[0] != 1) return null;
                int nameLen = b[1 + DeviceBytes + 2];
                int payloadLen = 1 + DeviceBytes + 3 + nameLen;
                if (b.Length < payloadLen + 64) return null;
                var payload = b.Take(payloadLen).ToArray();
                var sig = b.Skip(payloadLen).Take(64).ToArray();
                using var ec = ECDsa.Create();
                ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicSpki), out _);
                if (!ec.VerifyData(payload, sig, HashAlgorithmName.SHA256)) return null;
                var dev = payload.Skip(1).Take(DeviceBytes).ToArray();
                if (!dev.SequenceEqual(device.Take(DeviceBytes))) return null;
                int days = (payload[1 + DeviceBytes] << 8) | payload[2 + DeviceBytes];
                var name = Encoding.UTF8.GetString(payload, 1 + DeviceBytes + 3, nameLen);
                return new LicenseInfo(dev, name, days == 0 ? null : Epoch.AddDays(days));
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
