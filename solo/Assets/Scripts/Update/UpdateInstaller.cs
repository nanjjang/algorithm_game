using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Wizard.Solo.Update
{
    /// <summary>
    /// 새 버전 풀기와 파일 교체. 교체는 풀어 둔 **새 버전이 직접** 한다: 새 실행 파일을 -batchmode -applyUpdate로 띄우고 지금 게임은 꺼진다.
    /// 새 버전은 앞 게임이 꺼지기를 기다려 옛 파일을 옆으로 옮기고 자기를 복사한 뒤 다시 켠다. 중간에 실패하면 옮긴 것을 되돌리고 옛 버전을 켠다.
    /// 새 버전이 아예 켜지지 않으면 아무것도 바뀌지 않는다.
    /// </summary>
    public static class UpdateInstaller
    {
        public const string Flag = "-applyUpdate", PidFlag = "-updatePid", TargetFlag = "-updateTarget", WorkFlag = "-updateWork";
        public const string ExeName = "Wizard.exe", ResultName = "result.json";
        const string OldSuffix = ".update-old", NewSuffix = ".update-new", BackupDir = ".update-backup";

        public static bool IsMac => Application.platform == RuntimePlatform.OSXPlayer;
        public static bool IsWindows => Application.platform == RuntimePlatform.WindowsPlayer;
        public static bool Supported => IsMac || IsWindows;
        public static string Platform => IsMac ? "mac" : "windows";

        /// <summary>지금 켜진 게임의 자리: 맥 = Wizard.app, 윈도우 = Wizard.exe가 있는 폴더.</summary>
        public static string Target => Path.GetDirectoryName(Application.dataPath);
        public static string WorkDir => Path.Combine(Application.persistentDataPath, "updates");

        /// <summary>그 자리를 바꿀 수 있는가(맥: 다운로드 폴더에서 바로 연 것·dmg 안은 안 된다. 윈도우: 쓰기 막힌 폴더).</summary>
        public static bool CanReplace(string target, bool mac)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (mac && (target.Contains("/AppTranslocation/") || !target.EndsWith(".app", StringComparison.Ordinal))) return false;
            try
            {
                string probe = Path.Combine(mac ? Path.GetDirectoryName(target) : target, ".update-probe-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }

        // ------------------------------------------------------------ 풀기

        /// <summary>zip을 풀고 새 버전의 자리(맥 = …/Wizard.app, 윈도우 = Wizard.exe가 든 폴더)를 준다. 못 찾으면 예외.</summary>
        public static string Extract(string zip, string into, bool mac)
        {
            if (Directory.Exists(into)) Directory.Delete(into, true);
            Directory.CreateDirectory(into);
            if (mac)
            {
                Run("/usr/bin/ditto", "-x", "-k", zip, into);
                foreach (var d in Directory.GetDirectories(into, "*.app"))
                {
                    Run("/usr/bin/codesign", "--verify", "--deep", "--strict", d);
                    return d;
                }
            }
            else
            {
                ZipFile.ExtractToDirectory(zip, into);
                if (File.Exists(Path.Combine(into, ExeName))) return into;
                foreach (var d in Directory.GetDirectories(into)) if (File.Exists(Path.Combine(d, ExeName))) return d;
            }
            throw new IOException("no game in the package");
        }

        static void Run(string exe, params string[] args)
        {
            var si = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in args) si.ArgumentList.Add(a);
            using (var p = Process.Start(si))
            {
                p.WaitForExit();
                if (p.ExitCode != 0) throw new IOException(Path.GetFileName(exe) + " exit " + p.ExitCode);
            }
        }

        // ------------------------------------------------------------ 교체 시작(지금 게임)

        static string Executable(string root, bool mac)
        {
            if (!mac) return Path.Combine(root, ExeName);
            foreach (var f in Directory.GetFiles(Path.Combine(root, "Contents", "MacOS"))) return f;
            throw new IOException("no executable");
        }

        /// <summary>새 버전을 교체 모드로 띄운다. 부른 쪽은 바로 게임을 끈다.</summary>
        public static void StartSwap(string staged)
        {
            var si = new ProcessStartInfo(Executable(staged, IsMac)) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = WorkDir };
            foreach (var a in new[] { "-batchmode", "-nographics", Flag, PidFlag, Process.GetCurrentProcess().Id.ToString(), TargetFlag, Target, WorkFlag, WorkDir, "-logFile", Path.Combine(WorkDir, "apply.log") })
                si.ArgumentList.Add(a);
            if (Process.Start(si) == null) throw new IOException("could not start the new version");
        }

        // ------------------------------------------------------------ 교체(새 버전)

        static string Arg(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == flag) return args[i + 1];
            return null;
        }

        public static bool RequestedByCommandLine() => Array.IndexOf(Environment.GetCommandLineArgs(), Flag) >= 0;

        /// <summary>교체 모드로 켜졌을 때(Bootstrap이 다른 것을 세우기 전에 부른다). 끝나면 스스로 꺼진다.</summary>
        public static void RunFromCommandLine()
        {
            string target = Arg(TargetFlag), work = Arg(WorkFlag);
            try
            {
                bool mac = IsMac;
                bool known = !string.IsNullOrEmpty(target) && (mac ? target.EndsWith(".app", StringComparison.Ordinal) && Directory.Exists(target) : File.Exists(Path.Combine(target, ExeName)));
                if (!known || !int.TryParse(Arg(PidFlag), out int pid)) throw new IOException("bad arguments");
                if (!WaitForExit(pid, 60000)) { WriteResult(work, false, "the old game did not close"); return; }
                string error = null;
                try { Swap(Target, target, mac); }
                catch (Exception ex) { error = ex.Message; Debug.LogException(ex); }
                WriteResult(work, error == null, error);
                Relaunch(target, mac);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                WriteResult(work, false, ex.Message);
            }
            finally { Application.Quit(); }
        }

        static bool WaitForExit(int pid, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                try { using (var p = Process.GetProcessById(pid)) if (p.HasExited) return true; }
                catch (Exception) { return true; } // 없는 번호 = 꺼졌다
                Thread.Sleep(200);
            }
            return false;
        }

        static void Relaunch(string target, bool mac)
        {
            if (mac) { Run("/usr/bin/open", "-n", target); return; }
            var si = new ProcessStartInfo(Path.Combine(target, ExeName)) { UseShellExecute = false, WorkingDirectory = target };
            Process.Start(si);
        }

        /// <summary>source의 게임으로 target을 바꾼다. 실패하면 되돌리고 예외.</summary>
        public static void Swap(string source, string target, bool mac)
        {
            if (mac) SwapBundle(source, target);
            else SwapFolder(source, target);
        }

        static void SwapBundle(string source, string target)
        {
            string old = target + OldSuffix, fresh = target + NewSuffix;
            DeleteDir(fresh);
            DeleteDir(old);
            try { Run("/usr/bin/ditto", source, fresh); }
            catch (Exception) { TryDelete(fresh); throw; }
            try { Directory.Move(target, old); }
            catch (Exception) { TryDelete(fresh); throw; }
            try { Directory.Move(fresh, target); }
            catch (Exception)
            {
                Directory.Move(old, target);
                TryDelete(fresh);
                throw;
            }
            TryDelete(old);
        }

        /// <summary>새 버전에 든 것만 바꾼다(제거 프로그램 등 폴더의 다른 파일은 그대로 둔다).</summary>
        static void SwapFolder(string source, string target)
        {
            string backup = Path.Combine(target, BackupDir);
            DeleteDir(backup);
            Directory.CreateDirectory(backup);
            var touched = new List<string>();
            try
            {
                foreach (var path in Directory.GetFileSystemEntries(source))
                {
                    string name = Path.GetFileName(path);
                    string to = Path.Combine(target, name), keep = Path.Combine(backup, name);
                    Move(to, keep);
                    touched.Add(name); // 옮긴 뒤에 적는다: 옮기지 못한 옛 파일은 되돌릴 때 건드리지 않는다
                    Copy(path, to);
                }
            }
            catch (Exception)
            {
                for (int i = touched.Count - 1; i >= 0; i--)
                {
                    string to = Path.Combine(target, touched[i]), keep = Path.Combine(backup, touched[i]);
                    TryDelete(to);
                    Move(keep, to);
                }
                TryDelete(backup);
                throw;
            }
            TryDelete(backup);
        }

        // 백신이 방금 생긴 파일을 잠깐 쥐고 있을 수 있어 몇 번 다시 한다.
        static void Move(string from, string to)
        {
            for (int n = 0; ; n++)
            {
                try
                {
                    if (Directory.Exists(from)) Directory.Move(from, to);
                    else if (File.Exists(from)) File.Move(from, to);
                    return;
                }
                catch (Exception) when (n < 9) { Thread.Sleep(300); }
            }
        }

        static void Copy(string from, string to)
        {
            if (File.Exists(from)) { File.Copy(from, to, true); return; }
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }

        static void DeleteDir(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); else DeleteDir(path); }
            catch (Exception ex) { Debug.Log("[update] leftover " + path + ": " + ex.Message); }
        }

        // ------------------------------------------------------------ 결과

        static void WriteResult(string work, bool ok, string error)
        {
            try
            {
                if (string.IsNullOrEmpty(work)) return;
                Directory.CreateDirectory(work);
                File.WriteAllText(Path.Combine(work, ResultName), new JObject { ["ok"] = ok, ["version"] = Application.version, ["error"] = error }.ToString());
            }
            catch (Exception ex) { Debug.Log("[update] result: " + ex.Message); }
        }

        /// <summary>지난 교체의 결과를 한 번 읽고 작업 폴더를 치운다. 교체한 적이 없으면 null, 실패했으면 error에 까닭.</summary>
        public static bool? TakeResult(string work, out string error)
        {
            error = null;
            bool? ok = null;
            try
            {
                string f = Path.Combine(work, ResultName);
                if (File.Exists(f))
                {
                    var jo = JObject.Parse(File.ReadAllText(f));
                    ok = (bool)jo["ok"];
                    error = (string)jo["error"];
                    File.Delete(f);
                }
            }
            catch (Exception ex) { Debug.Log("[update] result: " + ex.Message); }
            TryDelete(Path.Combine(work, "package.zip"));
            TryDelete(Path.Combine(work, "new"));
            return ok;
        }
    }
}
