using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Wizard.Solo.Update;

namespace Wizard.Solo.Tests.Integration
{
    /// <summary>앱 안 업데이트(Docs/17-app-update.md): 서명 확인, 버전 비교, 파일 교체와 되돌리기.</summary>
    public class AppUpdateTests
    {
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "wizard-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        string Write(string rel, string text)
        {
            string p = Path.Combine(_dir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, text);
            return p;
        }

        string Read(string rel) => File.ReadAllText(Path.Combine(_dir, rel));

        static string Envelope(RSACryptoServiceProvider rsa, string payload)
        {
            byte[] b = Encoding.UTF8.GetBytes(payload);
            byte[] sig = rsa.SignData(b, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return "{\"payload\":\"" + Convert.ToBase64String(b) + "\",\"sig\":\"" + Convert.ToBase64String(sig) + "\"}";
        }

        [Test]
        public void Versions()
        {
            Assert.IsTrue(UpdateManifest.IsNewer("1.1.0", "1.0"));
            Assert.IsTrue(UpdateManifest.IsNewer("v1.10.0", "1.9.9"));
            Assert.IsFalse(UpdateManifest.IsNewer("1.0.0", "1.0"));
            Assert.IsFalse(UpdateManifest.IsNewer("1.0.0", "1.1.0"), "옛 버전으로 내리지 않는다");
            Assert.IsFalse(UpdateManifest.IsNewer("abc", "1.0"));
            Assert.IsFalse(UpdateManifest.IsNewer(null, "1.0"));
        }

        [Test]
        public void Manifest_OnlyTrustsSignedHttps()
        {
            using (var rsa = new RSACryptoServiceProvider(2048))
            using (var other = new RSACryptoServiceProvider(2048))
            {
                var k = rsa.ExportParameters(false);
                string mod = Convert.ToBase64String(k.Modulus), exp = Convert.ToBase64String(k.Exponent);
                string sha = new string('a', 64);
                string Payload(string url) => "{\"version\":\"1.1.0\",\"files\":{\"mac\":{\"url\":\"" + url + "\",\"size\":5,\"sha256\":\"" + sha + "\"}}}";
                string good = Payload("https://example.com/a.zip");

                var m = UpdateManifest.Read(Envelope(rsa, good), mod, exp, "mac", false);
                Assert.IsNotNull(m);
                Assert.AreEqual("1.1.0", m.Version);
                Assert.AreEqual(5, m.Size);
                Assert.IsNull(UpdateManifest.Read(Envelope(rsa, good), mod, exp, "windows", false), "이 기기 파일이 없다");
                Assert.IsNull(UpdateManifest.Read(Envelope(other, good), mod, exp, "mac", false), "다른 키");
                string moved = Envelope(rsa, good);
                string forged = Convert.ToBase64String(Encoding.UTF8.GetBytes(Payload("https://evil.example/a.zip")));
                moved = moved.Replace(Convert.ToBase64String(Encoding.UTF8.GetBytes(good)), forged);
                Assert.IsNull(UpdateManifest.Read(moved, mod, exp, "mac", false), "내용이 바뀌었다");
                Assert.IsNull(UpdateManifest.Read(Envelope(rsa, Payload("http://example.com/a.zip")), mod, exp, "mac", false), "평문 주소");
                Assert.IsNull(UpdateManifest.Read(Envelope(rsa, Payload("file:///tmp/a.zip")), mod, exp, "mac", false));
                Assert.IsNotNull(UpdateManifest.Read(Envelope(rsa, Payload("file:///tmp/a.zip")), mod, exp, "mac", true), "시험용");
                Assert.IsNull(UpdateManifest.Read("<html>", mod, exp, "mac", false));
            }
        }

        [Test]
        public void Package_SizeAndHash()
        {
            string f = Write("a.zip", "hello");
            var m = new UpdateManifest { Size = 5, Sha256 = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824" };
            Assert.IsTrue(m.Matches(f));
            File.WriteAllText(f, "hellp");
            Assert.IsFalse(m.Matches(f));
            Assert.IsFalse(m.Matches(f + ".none"));
        }

        [Test]
        public void Folder_ReplacesOnlyGameFiles()
        {
            Write("game/Wizard.exe", "old"); Write("game/Wizard_Data/a", "old"); Write("game/Wizard_Data/gone", "old"); Write("game/Uninstall.exe", "keep");
            Write("new/Wizard.exe", "new"); Write("new/Wizard_Data/a", "new"); Write("new/D3D12/x", "new");
            UpdateInstaller.Swap(Path.Combine(_dir, "new"), Path.Combine(_dir, "game"), false);
            Assert.AreEqual("new", Read("game/Wizard.exe"));
            Assert.AreEqual("new", Read("game/Wizard_Data/a"));
            Assert.AreEqual("new", Read("game/D3D12/x"));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "game/Wizard_Data/gone")), "옛 버전에만 있던 파일은 남지 않는다");
            Assert.AreEqual("keep", Read("game/Uninstall.exe"));
            Assert.AreEqual(4, Directory.GetFileSystemEntries(Path.Combine(_dir, "game")).Length, "백업이 남지 않는다");
        }

        [Test]
        public void Folder_RollsBackWhenCopyFails()
        {
            if (Path.DirectorySeparatorChar != '/') Assert.Ignore("chmod");
            Write("game/Wizard.exe", "old"); Write("game/Wizard_Data/a", "old"); Write("game/Broken", "old"); Write("game/Uninstall.exe", "keep");
            Write("new/Wizard.exe", "new"); Write("new/Wizard_Data/a", "new"); Write("new/Extra", "new");
            string broken = Write("new/Broken", "new"); // 읽을 수 없는 파일: 복사가 중간에 실패한다
            Process.Start("/bin/chmod", "000 \"" + broken + "\"").WaitForExit();
            Assert.Catch(() => UpdateInstaller.Swap(Path.Combine(_dir, "new"), Path.Combine(_dir, "game"), false));
            Assert.AreEqual("old", Read("game/Wizard.exe"));
            Assert.AreEqual("old", Read("game/Wizard_Data/a"));
            Assert.AreEqual("old", Read("game/Broken"));
            Assert.AreEqual("keep", Read("game/Uninstall.exe"));
            Assert.AreEqual(4, Directory.GetFileSystemEntries(Path.Combine(_dir, "game")).Length);
        }

        [Test]
        public void WindowsZip_FindsTheGame()
        {
            Write("src/Windows/Wizard.exe", "new"); Write("src/Windows/Wizard_Data/a", "new");
            string zip = Path.Combine(_dir, "p.zip");
            ZipFile.CreateFromDirectory(Path.Combine(_dir, "src"), zip);
            string root = UpdateInstaller.Extract(zip, Path.Combine(_dir, "out"), false);
            Assert.AreEqual("new", File.ReadAllText(Path.Combine(root, "Wizard.exe")));
            Write("src2/readme.txt", "x");
            string bad = Path.Combine(_dir, "bad.zip");
            ZipFile.CreateFromDirectory(Path.Combine(_dir, "src2"), bad);
            Assert.Catch(() => UpdateInstaller.Extract(bad, Path.Combine(_dir, "out"), false));
        }

        [Test]
        public void CannotReplace_TranslocatedApp()
        {
            Assert.IsFalse(UpdateInstaller.CanReplace("/private/var/folders/x/AppTranslocation/1/d/Wizard.app", true));
            Assert.IsFalse(UpdateInstaller.CanReplace(Path.Combine(_dir, "none", "Wizard.app"), true));
            Assert.IsTrue(UpdateInstaller.CanReplace(Path.Combine(_dir, "Wizard.app"), true));
            Assert.IsTrue(UpdateInstaller.CanReplace(_dir, false));
        }
    }
}
