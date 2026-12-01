using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using Wizard.Solo.Art;
using Wizard.Solo.Net;
using Wizard.Solo.UI;
using UImage = UnityEngine.UI.Image;
using UInputField = UnityEngine.UI.InputField;

namespace Wizard.Solo.Screens.Online
{
    /// <summary>
    /// 온라인 로그인·가입(ScreenId.OnlineLogin, docs/spec/13-ui-flows.md 3절, docs/ui-assets.md 4.3절).
    /// 야영지 밤 장면 위, 왼쪽에 "서버 명부" 판(S-0301 서버 카드 그림을 머리에), 오른쪽은 장면(모닥불과 지금 캐릭터)이 그대로 보인다.
    /// 탭 두 개(로그인 / 새 계정) · 이메일 · 비밀번호(가림 점 + 눈) · [들어가기] · 또는 · [Google 계정으로 계속] · [비밀번호를 잊었다](복구 메일 꺼짐 꼬리표).
    /// 서버 일은 전부 Task — 기다리는 동안 버튼 자리에 작은 모닥불(K-44)이 돈다. Google 첫 가입이면 이름 정하기 판으로 바뀐다.
    /// 이메일로 가입하면 확인 코드 판으로 바뀐다(13-ui-flows 3.4, 인자 VerifyArg면 바로 그 판). 로그인하면 Close(true)로 부른 화면에 돌아간다(OnResult). 뒤로 가면 Close(null).
    /// </summary>
    public sealed class OnlineLoginScreen : ScreenBase
    {
        const float BoardX = 120f, BoardY = 72f, BoardW = 640f, BoardH = 936f, Pad = 56f;
        const float FieldW = BoardW - 2f * Pad;

        /// <summary>화면 인자(bool): 로그인해 있는 계정의 이메일 확인 판만 연다.</summary>
        public const string VerifyArg = "verify";

        enum Mode { Login, Signup, NeedName, Recover, Verify }

        Mode _mode = Mode.Login;
        RectTransform _board, _loginGroup, _nameGroup, _hero, _tabs;
        UiLabel _title;
        UiButton _tabLogin, _tabSignup, _submit, _google, _forgot, _back, _nameSubmit;
        UInputField _email, _password, _password2, _name, _googleName, _code, _newPassword;
        RectTransform _emailRow, _passwordRow, _password2Row, _nameRow, _emailNote, _lowerBlock, _orGroup, _codeRow, _newPasswordRow;
        int _recoverStep; // 0 = 이메일을 넣고 코드 받기, 1 = 코드와 새 비밀번호
        UiLabel _verifyNote, _resendWait;
        bool _verifyOnly;
        /// <summary>확인 코드를 다시 보낼 수 있는 때(realtimeSinceStartup).</summary>
        float _resendAt;
        int _resendShown = -1;
        UiLabel _working, _needNameTitle;
        UImage _spinner;
        UiLabel _mailOffTag;
        OnlineUi.ErrorLine _error, _nameError;

        Task<ServerInfo> _infoTask;
        ServerInfo _info;
        Task<AuthResult> _authTask;
        GoogleSignIn _googleFlow;
        AuthResult _pendingGoogle;

        public override ScreenId Id => ScreenId.OnlineLogin;
        protected override bool HasFrame => false;

        protected override void BuildContent(RectTransform content)
        {
            BuildScene(content);
            var ledger = OnlineUi.OnlineImg(content, "frame_ledger", BoardX, BoardY, BoardW, BoardH);
            var boardImg = ledger ?? UiKit.Panel(Ctx, content, UiPanelKind.Board, BoardX, BoardY, BoardW, BoardH);
            _board = boardImg.rectTransform;
            _board.name = "LoginBoard";
            UiKit.Bevel(_board);
            // 받아 온 장부 그림은 밝은 양피지다: 그 위 글자는 먹 글자 계열로(분필·회청·노랑·호박은 1.2~1.7:1로 묻혔다).
            bool paper = ledger != null;
            Color body = UiTheme.TextOn(paper, UiTextRole.Body), muted = UiTheme.TextOn(paper, UiTextRole.Muted),
                accent = UiTheme.TextOn(paper, UiTextRole.Accent), warn = UiTheme.TextOn(paper, UiTextRole.Warn);
            // 머리 그림: 여럿이 앉은 모닥불(서버 프로필).
            _hero = OnlineUi.Img(Ctx, _board, "S-0301", "server_card", (BoardW - 496f) * 0.5f, 28f, 496f, 240f).rectTransform;
            OnlineUi.Img(Ctx, _board, "K-12", "crow_feather", BoardW - 40f, -8f, 32f, 32f);
            _title = UiKit.Label(Ctx, _board, T(OnlineKeys.LoginTitle), UiFontId.F32, Pad, 276f, FieldW, 44f, body, TextAnchor.MiddleCenter);
            if (!paper) UiKit.DropShadow(_title);

            _loginGroup = UiKit.Node(_board, "LoginGroup", 0f, 0f, BoardW, BoardH);
            float tabW = FieldW / 2f;
            _tabs = UiKit.Node(_loginGroup, "Tabs", 0f, 332f, BoardW, 48f);
            _tabLogin = UiKit.Button(Ctx, _tabs, T(OnlineKeys.LoginTabLogin), Pad, 0f, tabW, 48f, () => SetMode(Mode.Login), UiButtonStyle.Tab, Focus);
            _tabSignup = UiKit.Button(Ctx, _tabs, T(OnlineKeys.LoginTabSignup), Pad + tabW, 0f, tabW, 48f, () => SetMode(Mode.Signup), UiButtonStyle.Tab, Focus);

            _emailRow = UiKit.Node(_loginGroup, "EmailRow", 0f, 0f, BoardW, 80f);
            _email = OnlineUi.Field(Ctx, Focus, _emailRow, T(OnlineKeys.LoginEmail), T(OnlineKeys.LoginEmailHint), Pad, 0f, FieldW, AccountStore.EmailMax, false, UiFontId.F24, captionColor: muted);
            _email.contentType = UInputField.ContentType.EmailAddress;
            OnlineUi.OnlineImg((RectTransform)_email.transform, "icon_email_account", FieldW - 44f, 8f, 32f, 32f);
            _emailNote = UiKit.Node(_loginGroup, "EmailNote", Pad, 0f, FieldW, 22f);
            UiKit.Label(Ctx, _emailNote, T(OnlineKeys.LoginEmailNote), UiFontId.F12, 2f, 0f, FieldW, 22f, muted);
            _nameRow = UiKit.Node(_loginGroup, "NameRow", 0f, 0f, BoardW, 80f);
            _name = OnlineUi.Field(Ctx, Focus, _nameRow, T(OnlineKeys.LoginName), T(OnlineKeys.LoginNameHint), Pad, 0f, FieldW, AccountStore.NameMax, captionColor: muted);
            _passwordRow = UiKit.Node(_loginGroup, "PasswordRow", 0f, 0f, BoardW, 80f);
            _password = OnlineUi.Field(Ctx, Focus, _passwordRow, T(OnlineKeys.LoginPassword), T(OnlineKeys.LoginPasswordHint), Pad, 0f, FieldW, AccountStore.PasswordMax, true, UiFontId.F24, captionColor: muted);
            _password2Row = UiKit.Node(_loginGroup, "Password2Row", 0f, 0f, BoardW, 80f);
            _password2 = OnlineUi.Field(Ctx, Focus, _password2Row, T(OnlineKeys.LoginPassword2), T(OnlineKeys.LoginPassword2Hint), Pad, 0f, FieldW, AccountStore.PasswordMax, true, UiFontId.F24, captionColor: muted);
            _codeRow = UiKit.Node(_loginGroup, "CodeRow", 0f, 0f, BoardW, 80f);
            _code = OnlineUi.Field(Ctx, Focus, _codeRow, T(OnlineKeys.RecoverCode), T(OnlineKeys.RecoverCodeHint), Pad, 0f, FieldW, 6, false, UiFontId.F24, captionColor: muted);
            _code.onValidateInput = (s, i, c) => c >= '0' && c <= '9' ? c : '\0'; // 코드는 숫자 6자리
            _verifyNote = UiKit.Label(Ctx, _loginGroup, string.Empty, UiFontId.F16, Pad, 0f, FieldW, 32f, body, TextAnchor.MiddleCenter);
            _newPasswordRow = UiKit.Node(_loginGroup, "NewPasswordRow", 0f, 0f, BoardW, 80f);
            _newPassword = OnlineUi.Field(Ctx, Focus, _newPasswordRow, T(OnlineKeys.RecoverNewPassword), T(OnlineKeys.LoginPasswordHint), Pad, 0f, FieldW, AccountStore.PasswordMax, true, UiFontId.F24, captionColor: muted);

            // 아래 묶음(버튼·또는·Google·잊음·오류)은 칸 수에 따라 위아래로 옮긴다.
            _lowerBlock = UiKit.Node(_loginGroup, "Lower", 0f, 0f, BoardW, 360f);
            _submit = UiKit.Button(Ctx, _lowerBlock, T(OnlineKeys.LoginSubmit), Pad, 0f, FieldW, 64f, Submit, UiButtonStyle.Primary, Focus);
            _spinner = OnlineUi.AnimImg(Ctx, _lowerBlock, "K-44", null, Pad + 24f, 16f, 32f, 32f);
            _working = UiKit.Label(Ctx, _lowerBlock, T(OnlineKeys.LoginWorking), UiFontId.F16, Pad + 72f, 0f, FieldW - 72f, 64f, body, TextAnchor.MiddleLeft);
            _orGroup = UiKit.Node(_lowerBlock, "OrGroup", 0f, 0f, BoardW, 360f);
            UiKit.Divider(Ctx, _orGroup, Pad, 92f, FieldW / 2f - 40f);
            UiKit.Label(Ctx, _orGroup, T(OnlineKeys.LoginOr), UiFontId.F16, Pad + FieldW / 2f - 40f, 80f, 80f, 24f, muted, TextAnchor.MiddleCenter);
            UiKit.Divider(Ctx, _orGroup, Pad + FieldW / 2f + 40f, 92f, FieldW / 2f - 40f);
            // Google 버튼은 공식 자산(google_button.png, 브랜드 규정상 다시 그리지 않는다)이 있으면 그것만 보인다.
            var googleArt = OnlineUi.Online("google_button");
            if (googleArt != null)
            {
                const float GW = 252f, GH = 56f;
                _google = UiKit.Button(Ctx, _orGroup, null, Pad + (FieldW - GW) * 0.5f, 116f, GW, GH, StartGoogle, UiButtonStyle.Plain, Focus, null, UiFontId.F24, null, true);
                var gr = _google.ContentRoot != null ? _google.ContentRoot : _google.Rect;
                UiKit.Image(gr, googleArt, 0f, 0f, GW, GH, Color.white, true).name = "google_button";
            }
            else _google = UiKit.Button(Ctx, _orGroup, T(OnlineKeys.LoginGoogle), Pad, 116f, FieldW, 56f, StartGoogle, UiButtonStyle.Medium, Focus);
            _forgot = UiKit.Button(Ctx, _lowerBlock, T(OnlineKeys.LoginForgot), Pad, 188f, 220f, 32f, Forgot, UiButtonStyle.Plain, Focus, null, UiFontId.F16);
            if (paper && _forgot.Label != null) { _forgot.LabelColor = accent; _forgot.Refresh(); } // 바탕 없는 글 단추: 양피지 위 분필은 안 읽힌다
            _resendWait = UiKit.Label(Ctx, _lowerBlock, string.Empty, UiFontId.F16, Pad, 92f, FieldW, 32f, muted, TextAnchor.MiddleCenter);
            _mailOffTag = OnlineUi.Tag(Ctx, _lowerBlock, T(OnlineKeys.LoginMailOffTag), Pad + 228f, 192f, UiTheme.Amber);
            _error = OnlineUi.Error(Ctx, _lowerBlock, Pad, 236f, FieldW, warn);

            // Google 첫 가입: 이름 정하기.
            _nameGroup = UiKit.Node(_board, "NeedName", 0f, 0f, BoardW, BoardH);
            _needNameTitle = UiKit.Label(Ctx, _nameGroup, T(OnlineKeys.LoginNeedName), UiFontId.F24, Pad, 348f, FieldW, 40f, accent, TextAnchor.MiddleLeft);
            _googleName = OnlineUi.Field(Ctx, Focus, _nameGroup, T(OnlineKeys.LoginName), T(OnlineKeys.LoginNameHint), Pad, 404f, FieldW, AccountStore.NameMax, captionColor: muted);
            _nameSubmit = UiKit.Button(Ctx, _nameGroup, T(OnlineKeys.LoginNeedNameSubmit), Pad, 500f, FieldW, 64f, SubmitGoogleName, UiButtonStyle.Primary, Focus);
            _nameError = OnlineUi.Error(Ctx, _nameGroup, Pad, 580f, FieldW, warn);

            _back = UiKit.Button(Ctx, _board, T(OnlineKeys.LoginBack), Pad, BoardH - 72f, 180f, 40f, () => { if (_mode == Mode.Verify) Later(); else Close(); }, UiButtonStyle.Small, Focus, null, UiFontId.F16);
            UiKit.Label(Ctx, _board, T(OnlineKeys.LoginSecureNote), UiFontId.F12, Pad + 196f, BoardH - 72f, FieldW - 196f, 40f, muted, TextAnchor.MiddleRight, wrap: true);
        }

        /// <summary>야영지 밤 장면 + 모닥불 + 오른쪽에 서버에서 할 수 있는 것 세 줄(그림 + 짧은 글).</summary>
        void BuildScene(RectTransform content)
        {
            OnlineUi.Scene(Ctx, content, "S-0501", "camp_background", 0.35f, "bg_login");
            var fire = OnlineUi.AnimImg(Ctx, content, "S-0501", "campfire", 1236f - 64f, 780f - 100f, 128f, 128f);
            fire.name = "Campfire";
            float x = 880f, y = 168f;
            var head = UiKit.Label(Ctx, content, T(OnlineKeys.LoginSideTitle), UiFontId.F48, x, y, 900f, 64f, UiTheme.Chalk, TextAnchor.MiddleLeft);
            UiKit.DropShadow(head, 3f);
            y += 88f;
            string[] icons = { "duel", "square", "market" };
            string[] keys = { OnlineKeys.LoginSide1, OnlineKeys.LoginSide2, OnlineKeys.LoginSide3 };
            for (int i = 0; i < 3; i++)
            {
                OnlineUi.Img(Ctx, content, "I-F1", icons[i], x, y + 4f, 32f, 32f);
                var l = UiKit.Label(Ctx, content, T(keys[i]), UiFontId.F24, x + 48f, y, 860f, 40f, UiTheme.Chalk, TextAnchor.MiddleLeft);
                UiKit.DropShadow(l);
                y += 52f;
            }
        }

        public override void OnEnter(ScreenArgs args)
        {
            base.OnEnter(args);
            _info = null;
            _infoTask = OnlineAuth.Info(Ctx != null ? Ctx.Content : null);
            _authTask = null;
            _verifyOnly = args != null && args.Get(VerifyArg, false) && OnlineAccount.Load() != null;
            _resendAt = 0f;
            if (_verifyOnly) StartVerify(true);
            else SetMode(Mode.Login);
            Focus.SetCursor(0, false);
        }

        public override void OnExit()
        {
            _googleFlow?.Dispose();
            _googleFlow = null;
            _pendingGoogle?.Dispose();
            _pendingGoogle = null;
            if (Screens != null) Screens.CaptureKeys = false;
            base.OnExit();
        }

        bool Busy => _authTask != null || _googleFlow != null;

        void SetMode(Mode m)
        {
            _mode = m;
            bool signup = m == Mode.Signup, need = m == Mode.NeedName, recover = m == Mode.Recover, verify = m == Mode.Verify;
            if (m != Mode.Recover) _recoverStep = 0;
            _loginGroup.gameObject.SetActive(!need);
            _nameGroup.gameObject.SetActive(need);
            _tabLogin.On = m == Mode.Login;
            _tabSignup.On = signup;
            _tabs.gameObject.SetActive(!recover && !verify);
            _emailRow.gameObject.SetActive(!verify);
            _verifyNote.gameObject.SetActive(verify);
            _code.image.color = Color.white;
            bool step2 = recover && _recoverStep == 1;
            _nameRow.gameObject.SetActive(signup);
            _passwordRow.gameObject.SetActive(!recover && !verify);
            _password2Row.gameObject.SetActive(signup || step2);
            _codeRow.gameObject.SetActive(step2 || verify);
            _newPasswordRow.gameObject.SetActive(step2);
            _emailNote.gameObject.SetActive(signup);
            _orGroup.gameObject.SetActive(!recover && !verify);
            _forgot.gameObject.SetActive(!recover || step2);
            _forgot.SetText(T(recover ? OnlineKeys.RecoverResend : OnlineKeys.LoginForgot));
            _back.SetText(T(verify && !_verifyOnly ? OnlineKeys.VerifyLater : OnlineKeys.LoginBack));
            _title.SetText(T(verify ? OnlineKeys.VerifyTitle : recover ? OnlineKeys.RecoverTitle : OnlineKeys.LoginTitle));
            // 새 계정·비밀번호 찾기는 칸이 많아 머리 그림을 접고 제목·탭을 위로 올린다.
            _hero.gameObject.SetActive(!signup && !recover);
            UiKit.Place(_title.Rect, Pad, signup || recover ? 28f : 276f, FieldW, 44f);
            float top = signup ? 84f : recover ? 20f : 332f;
            UiKit.Place(_tabs, 0f, top, BoardW, 48f);
            // 칸 배치: 이메일 → [메모] → [이름] → 비밀번호 → [비밀번호 확인] → 아래 묶음.
            float y = recover ? 96f : top + 64f;
            if (verify)
            {
                UiKit.Place(_verifyNote.Rect, Pad, 340f, FieldW, 32f);
                UiKit.Place(_codeRow, 0f, 388f, BoardW, 80f);
                y = 468f;
            }
            else { UiKit.Place(_emailRow, 0f, y, BoardW, 80f); y += 80f; }
            if (step2)
            {
                UiKit.Place(_codeRow, 0f, y, BoardW, 80f); y += 80f;
                UiKit.Place(_newPasswordRow, 0f, y, BoardW, 80f); y += 80f;
            }
            if (signup) { UiKit.Place(_emailNote, Pad, y - 6f, FieldW, 22f); y += 20f; }
            if (signup) { UiKit.Place(_nameRow, 0f, y, BoardW, 80f); y += 80f; }
            if (!recover && !verify) { UiKit.Place(_passwordRow, 0f, y, BoardW, 80f); y += 80f; }
            if (signup || step2) { UiKit.Place(_password2Row, 0f, y, BoardW, 80f); y += 80f; }
            UiKit.Place(_lowerBlock, 0f, y + 12f, BoardW, 360f);
            _submit.SetText(T(verify ? OnlineKeys.VerifyConfirm : recover ? (step2 ? OnlineKeys.RecoverSubmit : OnlineKeys.RecoverSend) : signup ? OnlineKeys.LoginSubmitSignup : OnlineKeys.LoginSubmit));
            if (!verify) UiKit.Place(_forgot.Rect, Pad, 188f, 220f, 32f);
            UiKit.Place(_error.Root, Pad, verify ? 140f : 236f, FieldW, 32f);
            _error.Set(null);
            Refresh();
        }

        void Refresh()
        {
            bool busy = Busy;
            _submit.gameObject.SetActive(!busy);
            _spinner.gameObject.SetActive(busy);
            _working.gameObject.SetActive(busy);
            _working.SetText(T(_googleFlow != null ? OnlineKeys.LoginGoogleWait : OnlineKeys.LoginWorking));
            bool googleOn = _info != null && _info.GoogleOn;
            _google.Enabled = !busy && googleOn;
            _google.DisabledReasonKey = googleOn ? null : OnlineKeys.LoginGoogleOff;
            _tabLogin.Enabled = !busy;
            _tabSignup.Enabled = !busy;
            _mailOffTag.transform.parent.gameObject.SetActive(_mode != Mode.Recover && _mode != Mode.Verify && (_info == null || !_info.RecoveryMail));
            _nameSubmit.Enabled = !busy;
            _back.Enabled = !(busy && _mode == Mode.Verify);
            _resendShown = -1;
            UpdateResend();
        }

        /// <summary>[다시 보내기]: 60초(서버가 준 초)가 지나야 켜지고, 그동안 남은 시간을 적는다.</summary>
        void UpdateResend()
        {
            if (_mode != Mode.Verify) { _forgot.Enabled = true; _resendWait.gameObject.SetActive(false); return; }
            int left = Mathf.Max(0, Mathf.CeilToInt(_resendAt - Time.realtimeSinceStartup));
            _forgot.Enabled = left == 0 && !Busy;
            if (left == _resendShown) return;
            _resendShown = left;
            UiKit.Place(_forgot.Rect, Pad, 92f, FieldW, 32f);
            _forgot.SetText(T(OnlineKeys.VerifyResend));
            // 꺼진 글 단추는 양피지 위에서 읽히지 않는다: 기다리는 동안은 글로 적는다.
            _forgot.gameObject.SetActive(left == 0);
            _resendWait.gameObject.SetActive(left > 0);
            _resendWait.SetText(F(OnlineKeys.VerifyResendWait, "time", F(OnlineKeys.VerifyWaitSec, "sec", left)));
        }

        /// <summary>이메일 확인 판을 연다. send면 코드도 보낸다.</summary>
        void StartVerify(bool send)
        {
            var acct = OnlineAccount.Load();
            _code.text = string.Empty;
            _verifyNote.SetText(F(OnlineKeys.VerifySentTo, "email", AccountStore.MaskEmail(acct != null ? acct.Email : null)));
            SetMode(Mode.Verify);
            if (send) SendVerify();
        }

        void SendVerify()
        {
            if (Busy) return;
            _authTask = OnlineAuth.VerifySend(Ctx != null ? Ctx.Content : null);
            _error.Set(null);
            _code.image.color = Color.white;
            Refresh();
        }

        /// <summary>[나중에 하기]: 가입 직후면 경고를 한 번 보여 주고 넘어간다. 로그인은 이미 되어 있다.</summary>
        void Later()
        {
            if (Busy) return;
            if (_verifyOnly || Screens == null) { Close(true); return; }
            Screens.Confirm(OnlineKeys.VerifyLater, OnlineKeys.VerifyLaterWarning, false, ok => { if (ok) Close(true); });
        }

        /// <summary>이메일 확인 판에서 받은 답.</summary>
        void FinishVerify(AuthResult r)
        {
            string error = null;
            bool bad = false;
            if (r.Verify == AccountStore.VerifyResult.Ok)
            {
                PlayUi(UiSounds.ConfirmCheck);
                Screens?.Toast(T(OnlineKeys.VerifyDone));
                Close(true);
                return;
            }
            if (r.VerifySent) { _code.text = string.Empty; _resendAt = Time.realtimeSinceStartup + r.WaitSeconds; }
            else if (r.Verify == AccountStore.VerifyResult.Wrong) { bad = true; error = T(OnlineKeys.VerifyWrong) + " · " + F(OnlineKeys.VerifyAttemptsLeft, "n", r.AttemptsLeft); }
            else if (r.Verify == AccountStore.VerifyResult.Expired) { bad = true; error = T(OnlineKeys.VerifyExpired); }
            // 방금 보낸 코드가 아직 살아 있을 수 있다: 남은 시간만 적고 코드 칸은 그대로 쓴다.
            else if (r.Error == AuthError.Throttled) _resendAt = Time.realtimeSinceStartup + r.WaitSeconds;
            else if (r.Error == AuthError.MailOff) error = T(OnlineKeys.VerifyMailOff);
            else error = ErrorText(r);
            _error.Set(error);
            _code.image.color = bad ? UiTheme.Amber : Color.white;
            Refresh();
        }

        public override void Tick(float dt)
        {
            UpdateResend();
            if (Screens != null)
                Screens.CaptureKeys = _email.isFocused || _password.isFocused || _password2.isFocused || _name.isFocused || _googleName.isFocused || _code.isFocused || _newPassword.isFocused;
            HandleKeys();
            if (_infoTask != null && _infoTask.IsCompleted)
            {
                _info = _infoTask.Status == TaskStatus.RanToCompletion ? _infoTask.Result : null;
                _infoTask = null;
                if (_info == null && _mode != Mode.Verify) _error.Set(T(OnlineKeys.LoginNoServer));
                Refresh();
            }
            if (_googleFlow != null && _googleFlow.Result.IsCompleted)
            {
                var code = _googleFlow.Result.Result;
                _googleFlow.Dispose();
                _googleFlow = null;
                if (code.Error != null) { _error.Set(T(OnlineKeys.LoginErrorPrefix + "GoogleFailed")); Refresh(); }
                else { _authTask = OnlineAuth.GoogleExchange(Ctx != null ? Ctx.Content : null, code); Refresh(); }
            }
            if (_authTask != null && _authTask.IsCompleted)
            {
                var r = _authTask.Status == TaskStatus.RanToCompletion ? _authTask.Result : new AuthResult { NoServer = true };
                _authTask = null;
                Finish(r);
            }
        }

        /// <summary>Tab = 다음 칸, Enter = 보내기.</summary>
        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame)
            {
                var order = _mode == Mode.Signup ? new[] { _email, _name, _password, _password2 }
                    : _mode == Mode.Recover ? (_recoverStep == 1 ? new[] { _email, _code, _newPassword, _password2 } : new[] { _email })
                    : _mode == Mode.Verify ? new[] { _code }
                    : new[] { _email, _password };
                for (int i = 0; i < order.Length; i++)
                    if (order[i].isFocused) { order[(i + 1) % order.Length].Select(); order[(i + 1) % order.Length].ActivateInputField(); break; }
            }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && !Busy)
            {
                if (_mode == Mode.NeedName) { if (_googleName.isFocused) SubmitGoogleName(); }
                else if (_email.isFocused || _password.isFocused || _password2.isFocused || _name.isFocused || _code.isFocused || _newPassword.isFocused) Submit();
            }
        }

        string ErrorText(AuthResult r)
        {
            if (r.NoServer) return T(OnlineKeys.LoginNoServer);
            if (r.Error == null) return null;
            if (r.Error == AuthError.Throttled) return F(OnlineKeys.LoginErrorPrefix + "Throttled", "sec", r.WaitSeconds);
            return T(OnlineKeys.LoginErrorPrefix + r.Error.Value);
        }

        void Finish(AuthResult r)
        {
            if (_mode == Mode.Verify) { FinishVerify(r); return; }
            if (r.CodeSent)
            {
                _recoverStep = 1;
                _code.text = string.Empty;
                SetMode(Mode.Recover);
                _error.Set(T(OnlineKeys.RecoverSent));
                return;
            }
            if (r.PasswordReset)
            {
                _newPassword.text = string.Empty;
                _password2.text = string.Empty;
                _code.text = string.Empty;
                _password.text = string.Empty;
                SetMode(Mode.Login);
                _error.Set(T(OnlineKeys.RecoverDone));
                return;
            }
            if (r.Ok)
            {
                PlayUi(UiSounds.ConfirmCheck);
                _pendingGoogle?.Dispose();
                _pendingGoogle = null;
                if (_mode == Mode.Signup && r.EmailUnverified)
                {
                    if (r.MailOn) { StartVerify(true); return; }
                    Screens?.Toast(T(OnlineKeys.VerifyMailOff));
                }
                Close(true);
                return;
            }
            if (r.NeedName)
            {
                _pendingGoogle = r;
                SetMode(Mode.NeedName);
                if (string.IsNullOrEmpty(_googleName.text)) _googleName.text = r.SuggestedName ?? string.Empty;
                _nameError.Set(r.Error != null ? ErrorText(r) : null);
                Refresh();
                return;
            }
            if (_mode == Mode.NeedName) _nameError.Set(ErrorText(r));
            else _error.Set(ErrorText(r));
            Refresh();
        }

        void Submit()
        {
            if (Busy) return;
            var db = Ctx != null ? Ctx.Content : null;
            if (_mode == Mode.Verify)
            {
                if (_code.text == null || _code.text.Length != 6) { _error.Set(T(OnlineKeys.RecoverCodeHint)); return; }
                _authTask = OnlineAuth.VerifyConfirm(db, _code.text);
                _error.Set(null);
                Refresh();
                return;
            }
            string email = _email.text != null ? _email.text.Trim() : string.Empty;
            if (!AccountStore.IsValidEmail(email)) { _error.Set(T(OnlineKeys.LoginErrorPrefix + AuthError.BadEmail)); return; }
            if (_mode == Mode.Recover)
            {
                if (_recoverStep == 0) _authTask = OnlineAuth.RecoveryRequest(db, email);
                else
                {
                    if (string.IsNullOrWhiteSpace(_code.text)) { _error.Set(T(OnlineKeys.LoginErrorPrefix + AuthError.BadCode)); return; }
                    if (_newPassword.text != _password2.text) { _error.Set(T(OnlineKeys.LoginMismatch)); return; }
                    if (!AccountStore.IsValidPassword(_newPassword.text, email)) { _error.Set(T(OnlineKeys.LoginErrorPrefix + AuthError.WeakPassword)); return; }
                    _authTask = OnlineAuth.RecoveryConfirm(db, email, _code.text, _newPassword.text);
                }
                _error.Set(null);
                Refresh();
                return;
            }
            if (_mode == Mode.Signup)
            {
                if (_password.text != _password2.text) { _error.Set(T(OnlineKeys.LoginMismatch)); return; }
                if (!AccountStore.IsValidPassword(_password.text, email)) { _error.Set(T(OnlineKeys.LoginErrorPrefix + AuthError.WeakPassword)); return; }
                _authTask = OnlineAuth.EmailSignup(db, email, _password.text, _name.text);
            }
            else _authTask = OnlineAuth.EmailLogin(db, email, _password.text);
            _error.Set(null);
            Refresh();
        }

        void StartGoogle()
        {
            if (Busy || _info == null || !_info.GoogleOn) return;
            string html = "<!doctype html><html><head><meta charset=\"utf-8\"><title>Wizard</title></head>"
                + "<body style=\"background:#1F2130;color:#F2EDE0;font-family:sans-serif;text-align:center;padding-top:20vh\">"
                + "<h2>" + System.Net.WebUtility.HtmlEncode(T(OnlineKeys.LoginBrowserDone)) + "</h2>"
                + "<p>" + System.Net.WebUtility.HtmlEncode(T(OnlineKeys.LoginBrowserClose)) + "</p></body></html>";
            _googleFlow = GoogleSignIn.Begin(_info.GoogleClientId, html);
            if (_googleFlow.Url != null) Application.OpenURL(_googleFlow.Url);
            _error.Set(null);
            Refresh();
        }

        void SubmitGoogleName()
        {
            if (Busy || _pendingGoogle == null) return;
            _authTask = OnlineAuth.GoogleFinish(_pendingGoogle, _googleName.text);
            _nameError.Set(null);
            Refresh();
        }

        void Forgot()
        {
            if (Busy) return;
            if (_mode == Mode.Verify) { if (Time.realtimeSinceStartup >= _resendAt) SendVerify(); return; }
            if (_mode == Mode.Recover) { _recoverStep = 0; SetMode(Mode.Recover); return; } // "코드를 다시 받기"
            // 서버에서 복구 메일이 꺼져 있으면 안내만(13-ui-flows 3.5 "복구 메일 꺼짐 안내").
            if (_info == null || !_info.RecoveryMail) { _error.Set(T(OnlineKeys.LoginMailOff)); return; }
            SetMode(Mode.Recover);
        }

        public override bool OnBack()
        {
            if (_mode == Mode.NeedName) { _pendingGoogle?.Dispose(); _pendingGoogle = null; SetMode(Mode.Login); return true; }
            if (_mode == Mode.Verify) { Later(); return true; }
            if (_mode == Mode.Recover) { SetMode(Mode.Login); return true; }
            Close();
            return true;
        }
    }
}
