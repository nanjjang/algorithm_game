using System;
using UnityEngine;
using Wizard.Solo.Art;
using Wizard.Solo.UI;
using Wizard.Solo.Update;

namespace Wizard.Solo.Screens.Start
{
    /// <summary>
    /// 메인 메뉴 위 띠의 업데이트 단추. 새 버전이 있을 때만 보인다. 한 번 누르면 받고 확인한 뒤 다시 켜진다.
    /// 받는 동안 다른 화면에 다녀왔으면 저절로 끄지 않고 [다시 켜서 업데이트]를 누르게 한다.
    /// </summary>
    public sealed class UpdateButton
    {
        readonly GameContext _ctx;
        readonly UiButton _button;
        readonly UiProgressBar _bar;
        readonly Func<IScreenManager> _screens;
        readonly Func<bool> _runActive;
        UpdateState _shown = (UpdateState)(-1);
        int _percent = -1;
        bool _auto;

        public UiButton Button => _button;

        public UpdateButton(GameContext ctx, RectTransform parent, float x, float y, float w, float h, UiFocusGroup focus, Func<IScreenManager> screens, Func<bool> runActive)
        {
            _ctx = ctx;
            _screens = screens;
            _runActive = runActive;
            var icon = UiKit.KitSprite(ctx, "I-F2", "refresh", null);
            _button = UiKit.Button(ctx, parent, T("str.update.ready"), x, y, w, h, Press, UiButtonStyle.Primary, focus, null, UiFontId.F24, icon.IsValid ? icon.Sprite : null);
            _bar = UiKit.ProgressBar(ctx, _button.Rect, 8f, h - 12f, w - 16f, 8f);
            _button.gameObject.SetActive(false);
        }

        string F(string key, params object[] kv) => _ctx != null && _ctx.Names != null ? _ctx.Names.Format(key, kv) : key;
        string T(string key) => _ctx != null && _ctx.Names != null ? _ctx.Names.Get(key) : key;

        public void OnEnter()
        {
            var u = AppUpdater.Current;
            if (u == null) return;
            u.CheckIfDue();
            if (u.LastResult == null) return;
            bool ok = u.LastResult.Value;
            u.LastResult = null;
            _screens()?.Toast(ok ? F("str.update.done", "version", Application.version) : T("str.update.failed_toast"), 5f);
        }

        /// <summary>메인 메뉴에서 다른 화면으로 간다: 다 받아도 저절로 끄지 않는다.</summary>
        public void OnLeave() { _auto = false; }

        public void Tick()
        {
            var u = AppUpdater.Current;
            var s = u != null ? u.State : UpdateState.None;
            int percent = u != null ? (int)(u.Progress * 100f) : 0;
            if (s != _shown || percent != _percent)
            {
                var before = _shown;
                _shown = s;
                _percent = percent;
                bool vis = s != UpdateState.None;
                if (_button.gameObject.activeSelf != vis) _button.gameObject.SetActive(vis);
                bool busy = s == UpdateState.Downloading || s == UpdateState.Verifying || s == UpdateState.Restarting;
                _button.Enabled = !busy;
                _bar.gameObject.SetActive(s == UpdateState.Downloading || s == UpdateState.Verifying);
                if (u != null) _bar.Value01 = u.Progress;
                _button.SetText(Text(s, u, percent));
                if (s == UpdateState.Failed && before != s) _screens()?.Toast(T("str.update.failed_toast"), 4f);
            }
            if (s == UpdateState.Ready && _auto && !_runActive()) { _auto = false; u.Apply(); }
        }

        string Text(UpdateState s, AppUpdater u, int percent)
        {
            switch (s)
            {
                case UpdateState.Available: return F("str.update.available", "version", u.Version);
                case UpdateState.Downloading: return F("str.update.downloading", "percent", percent);
                case UpdateState.Verifying: return T("str.update.verifying");
                case UpdateState.Ready: return T("str.update.ready");
                case UpdateState.Restarting: return T("str.update.restarting");
                case UpdateState.Failed: return T("str.update.failed");
                case UpdateState.CannotReplace: return T("str.update.move");
                default: return string.Empty;
            }
        }

        void Press()
        {
            var u = AppUpdater.Current;
            if (u == null) return;
            if (u.State == UpdateState.Ready) { if (!_runActive()) u.Apply(); return; }
            u.Begin();
            _auto = true;
            if (u.State != UpdateState.CannotReplace) return;
            _screens()?.Confirm("str.update.title_move", "str.update.body_move", false, ok => { if (ok && !string.IsNullOrEmpty(u.PageUrl)) Application.OpenURL(u.PageUrl); });
        }
    }
}
