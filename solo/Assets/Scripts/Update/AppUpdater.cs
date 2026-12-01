using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using Wizard.Solo.Data;

namespace Wizard.Solo.Update
{
    public enum UpdateState
    {
        /// <summary>새 버전이 없거나 아직 모른다.</summary>
        None = 0,
        Available, Downloading, Verifying,
        /// <summary>풀어 두었다. Apply를 부르면 다시 켜지며 바뀐다.</summary>
        Ready,
        Restarting,
        Failed,
        /// <summary>이 자리(dmg·다운로드 폴더·쓰기 막힌 폴더)에서는 바꿀 수 없다.</summary>
        CannotReplace
    }

    /// <summary>
    /// 앱 안 업데이트. 켜질 때와 한 시간마다(메인 메뉴) GitHub Release의 update.json을 보고, 서명이 맞고 더 새 버전이면 Available.
    /// 플레이어 빌드에서만 돈다(에디터·테스트·전용 서버에서는 Current가 null이다). 실패해도 게임은 그대로 된다.
    /// </summary>
    public sealed class AppUpdater : MonoBehaviour
    {
        public static AppUpdater Current { get; private set; }

        public UpdateState State { get; private set; }
        public string Version { get; private set; }
        /// <summary>받은 비율(0~1).</summary>
        public float Progress { get; private set; }
        /// <summary>지난번 교체의 결과(한 번 읽으면 비운다).</summary>
        public bool? LastResult;
        public string PageUrl { get; private set; }

        const float CheckEverySeconds = 3600f, StallSeconds = 60f;
        string _feed, _modulus, _exponent, _staged;
        bool _allowFile, _checking, _now;
        float _nextCheck;
        UpdateManifest _manifest;

        public static void Launch(IContentDb content)
        {
            if (Current != null || !UpdateInstaller.Supported) return;
            JObject cfg = null;
            try { cfg = content != null ? content.SoloExtra("Update") : null; } catch (Exception) { }
            if (cfg == null) return;
            var go = new GameObject("AppUpdater");
            DontDestroyOnLoad(go);
            var u = go.AddComponent<AppUpdater>();
            u._feed = (string)cfg["feed"];
            u._modulus = (string)cfg["key_modulus"];
            u._exponent = (string)cfg["key_exponent"];
            u.PageUrl = (string)cfg["page"];
            // 배포 전 시험: -updateFeed file:///…/update.json (서명은 똑같이 확인한다)
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-updateFeed" && args[i + 1].StartsWith("file://", StringComparison.Ordinal)) { u._feed = args[i + 1]; u._allowFile = true; }
            u._now = u._allowFile && Array.IndexOf(args, "-updateNow") >= 0; // 시험: 단추를 누른 것처럼 끝까지 간다
            u.LastResult = UpdateInstaller.TakeResult(UpdateInstaller.WorkDir, out string error);
            if (error != null) Debug.Log("[update] last update failed: " + error);
            Current = u;
            u.CheckIfDue();
        }

        /// <summary>화면 시험용: 정한 상태를 보인다(아무것도 받지 않는다).</summary>
        public static AppUpdater Fake(UpdateState state, string version, float progress)
        {
            if (Current != null) DestroyImmediate(Current.gameObject);
            Current = new GameObject("AppUpdater").AddComponent<AppUpdater>();
            Current.State = state;
            Current.Version = version;
            Current.Progress = progress;
            return Current;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        public void CheckIfDue()
        {
            if (string.IsNullOrEmpty(_feed) || _checking || (State != UpdateState.None && State != UpdateState.Available)) return;
            if (Time.realtimeSinceStartup < _nextCheck) return;
            _nextCheck = Time.realtimeSinceStartup + CheckEverySeconds;
            StartCoroutine(Check());
        }

        IEnumerator Check()
        {
            _checking = true;
            using (var req = UnityWebRequest.Get(_feed))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                // 새 릴리스가 있을 때만 알린다. 묻는 사이에 받기를 시작했으면 건드리지 않는다.
                if (State != UpdateState.None && State != UpdateState.Available) { }
                else if (req.result == UnityWebRequest.Result.Success)
                {
                    var m = UpdateManifest.Read(req.downloadHandler.text, _modulus, _exponent, UpdateInstaller.Platform, _allowFile);
                    if (m == null) Debug.Log("[update] feed rejected");
                    else if (UpdateManifest.IsNewer(m.Version, Application.version))
                    {
                        _manifest = m;
                        Version = m.Version;
                        State = UpdateState.Available;
                        Debug.Log("[update] " + Application.version + " -> " + m.Version);
                        if (_now) Begin();
                    }
                    else Withdraw(); // 알렸던 릴리스가 내려갔다
                }
                else
                {
                    Debug.Log("[update] check: " + req.error);
                    if (req.responseCode == 404) Withdraw(); // 최신 릴리스에 목록이 없다(연결이 끊긴 것은 그대로 둔다)
                }
            }
            _checking = false;
        }

        void Withdraw()
        {
            _manifest = null;
            Version = null;
            State = UpdateState.None;
        }

        /// <summary>[업데이트]를 눌렀다: 받고 → 확인하고 → 풀어 둔다.</summary>
        public void Begin()
        {
            if (_manifest == null || (State != UpdateState.Available && State != UpdateState.Failed && State != UpdateState.CannotReplace)) return;
            if (!UpdateInstaller.CanReplace(UpdateInstaller.Target, UpdateInstaller.IsMac)) { State = UpdateState.CannotReplace; return; }
            StartCoroutine(Download());
        }

        IEnumerator Download()
        {
            State = UpdateState.Downloading;
            Progress = 0f;
            string work = UpdateInstaller.WorkDir, zip = Path.Combine(work, "package.zip");
            bool ok = false;
            try { Directory.CreateDirectory(work); if (File.Exists(zip)) File.Delete(zip); ok = true; }
            catch (Exception ex) { Debug.Log("[update] " + ex.Message); }
            if (!ok) { State = UpdateState.Failed; yield break; }

            using (var req = new UnityWebRequest(_manifest.Url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(zip) { removeFileOnAbort = true }, null))
            {
                req.SendWebRequest();
                ulong last = 0;
                float stall = 0f;
                while (!req.isDone)
                {
                    ulong n = req.downloadedBytes;
                    Progress = Mathf.Clamp01((float)((double)n / _manifest.Size));
                    stall = n == last ? stall + Time.unscaledDeltaTime : 0f;
                    last = n;
                    if (stall > StallSeconds || n > (ulong)_manifest.Size) { req.Abort(); break; }
                    yield return null;
                }
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.Log("[update] download: " + req.error);
                    State = UpdateState.Failed;
                    yield break;
                }
            }

            State = UpdateState.Verifying;
            Progress = 1f;
            var m = _manifest;
            bool mac = UpdateInstaller.IsMac;
            string into = Path.Combine(work, "new");
            var task = Task.Run(() =>
            {
                if (!m.Matches(zip)) throw new IOException("package does not match the signed list");
                string staged = UpdateInstaller.Extract(zip, into, mac);
                File.Delete(zip);
                return staged;
            });
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted)
            {
                Debug.Log("[update] " + task.Exception.GetBaseException().Message);
                State = UpdateState.Failed;
                yield break;
            }
            _staged = task.Result;
            State = UpdateState.Ready;
            Debug.Log("[update] ready " + _staged);
            if (_now) Apply();
        }

        /// <summary>다시 켜며 바꾼다(판이 없는 메인 메뉴에서만 부른다).</summary>
        public void Apply()
        {
            if (State != UpdateState.Ready) return;
            try
            {
                UpdateInstaller.StartSwap(_staged);
                State = UpdateState.Restarting;
                Application.Quit();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                State = UpdateState.Failed;
            }
        }
    }
}
