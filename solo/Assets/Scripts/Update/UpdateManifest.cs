using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Wizard.Solo.Update
{
    /// <summary>
    /// 업데이트 목록(GitHub Release의 update.json). 봉투 = { "payload": base64(JSON), "sig": base64(RSA-SHA256) }.
    /// 서명은 배포하는 사람의 개인 키(저장소 밖)로 하고 게임은 공개 키(DataSolo/Update.json)로 확인한다. 서명이 틀리면 없는 것과 같다.
    /// payload = { "version": "1.1.0", "files": { "mac"|"windows": { "url", "size", "sha256" } } }.
    /// </summary>
    public sealed class UpdateManifest
    {
        public string Version, Url, Sha256;
        public long Size;

        /// <summary>봉투를 읽고 서명을 확인한다. 이 기기의 파일이 없거나 하나라도 어긋나면 null.</summary>
        public static UpdateManifest Read(string envelope, string modulus, string exponent, string platform, bool allowFileUrl)
        {
            try
            {
                var env = JObject.Parse(envelope);
                byte[] payload = Convert.FromBase64String((string)env["payload"]);
                byte[] sig = Convert.FromBase64String((string)env["sig"]);
                if (!Verify(payload, sig, modulus, exponent)) return null;
                var jo = JObject.Parse(Encoding.UTF8.GetString(payload));
                var f = jo["files"]?[platform];
                if (f == null) return null;
                var m = new UpdateManifest { Version = (string)jo["version"], Url = (string)f["url"], Size = (long)f["size"], Sha256 = ((string)f["sha256"])?.ToLowerInvariant() };
                if (!TryParse(m.Version, out _) || m.Size <= 0 || m.Sha256 == null || m.Sha256.Length != 64) return null;
                bool https = m.Url != null && m.Url.StartsWith("https://", StringComparison.Ordinal);
                bool file = allowFileUrl && m.Url != null && m.Url.StartsWith("file://", StringComparison.Ordinal);
                return https || file ? m : null;
            }
            catch (Exception) { return null; }
        }

        public static bool Verify(byte[] payload, byte[] sig, string modulus, string exponent)
        {
            try
            {
                using (var sha = new SHA256Managed())
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(modulus), Exponent = Convert.FromBase64String(exponent) });
                    return rsa.VerifyHash(sha.ComputeHash(payload), sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (Exception) { return false; }
        }

        static bool TryParse(string v, out int[] parts)
        {
            parts = new int[4];
            if (string.IsNullOrEmpty(v)) return false;
            var s = v.TrimStart('v', 'V').Split('.');
            if (s.Length > 4) return false;
            for (int i = 0; i < s.Length; i++) if (!int.TryParse(s[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out parts[i])) return false;
            return true;
        }

        /// <summary>candidate가 current보다 새 버전인가. "1.0" = "1.0.0". 읽을 수 없으면 false.</summary>
        public static bool IsNewer(string candidate, string current)
        {
            if (!TryParse(candidate, out var a) || !TryParse(current, out var b)) return false;
            for (int i = 0; i < 4; i++) if (a[i] != b[i]) return a[i] > b[i];
            return false;
        }

        /// <summary>받은 파일의 크기와 SHA-256이 목록과 같은가.</summary>
        public bool Matches(string path)
        {
            try
            {
                if (new FileInfo(path).Length != Size) return false;
                using (var fs = File.OpenRead(path))
                using (var sha = new SHA256Managed())
                {
                    var sb = new StringBuilder();
                    foreach (byte b in sha.ComputeHash(fs)) sb.Append(b.ToString("x2"));
                    return sb.ToString() == Sha256;
                }
            }
            catch (Exception) { return false; }
        }
    }
}
