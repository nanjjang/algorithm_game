using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using Wizard.Solo.Net;

namespace Wizard.Solo.Tests.Integration
{
    /// <summary>
    /// 이메일·Google 로그인(11-online.md 7절): 진짜 TLS(127.0.0.1, 시험용 인증서 + 지문 핀)로 RoomServer에 붙는다.
    /// 서버는 따로 스레드에서 돈다(로그인 결과를 기다리는 동안).
    /// </summary>
    public class AuthTests
    {
        sealed class FakeGoogle : IGoogleVerifier
        {
            public string ClientId => "test-client";
            public GoogleIdentity Next = new GoogleIdentity { Sub = "g-123", Email = "g@example.com", EmailVerified = true, Name = "구글마법사" };
            public GoogleIdentity Exchange(string code, string verifier, string redirect)
                => code == "good" ? Next : new GoogleIdentity { Error = "bad code" };
        }

        sealed class FakeMailer : IRecoveryMailer
        {
            public bool Enabled { get; set; } = true;
            public readonly List<string> To = new List<string>();
            public string LastBody;
            public bool Broken;
            public bool Send(string toAddress, string subject, string textBody, out string error)
            {
                if (Broken) { error = "http 500"; return false; }
                lock (To) { To.Add(toAddress); LastBody = textBody; }
                error = null;
                return true;
            }
            public int Count { get { lock (To) return To.Count; } }
            public string LastCode { get { lock (To) return System.Text.RegularExpressions.Regex.Match(LastBody ?? string.Empty, @"\d{6}").Value; } }
        }

        IntegrationKit _k;
        IPipeListener _listener;
        RoomServer _server;
        Thread _thread;
        volatile bool _stop;
        string _acctFile;
        FakeGoogle _google;

        static string Fixture => Path.Combine(Application.dataPath, "Tests/EditMode/Integration/Fixtures/test-server.pfx");

        void Start(bool tls, bool allowInsecure = false)
        {
            _k = new IntegrationKit();
            _server = new RoomServer(_k.Db, null, 7) { AllowInsecureAuth = allowInsecure };
            _google = new FakeGoogle();
            _server.Google = _google;
            if (tls)
            {
                var cert = TlsPipeListener.LoadCertificate(Fixture, "wizard");
                _listener = new TlsPipeListener(0, cert, bindAll: false);
                OnlineServer.OverridePins = new List<string> { TlsPipe.Fingerprint(cert) };
            }
            else
            {
                _listener = new TcpPipeListener(0, bindAll: false);
                OnlineServer.OverridePins = null;
            }
            OnlineServer.Override = new List<string> { "127.0.0.1:" + _listener.Port };
            _acctFile = Path.Combine(Path.GetTempPath(), "wizard_auth_" + Guid.NewGuid().ToString("N") + ".json");
            OnlineAccount.FilePath = _acctFile;
            _stop = false;
            _thread = new Thread(() =>
            {
                while (!_stop)
                {
                    lock (_server)
                    {
                        INetPipe p;
                        while ((p = _listener.Poll()) != null) _server.Accept(p);
                        _server.Tick();
                    }
                    Thread.Sleep(2);
                }
            }) { IsBackground = true };
            _thread.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _stop = true;
            _thread?.Join(2000);
            OnlineServer.Override = null;
            OnlineServer.OverridePins = null;
            OnlineAccount.FilePath = null;
            OnlineAuth.AllowInsecure = false;
            try { File.Delete(_acctFile); } catch (Exception) { }
            _listener?.Stop();
            _k?.Dispose();
        }

        static T Await<T>(System.Threading.Tasks.Task<T> t)
        {
            Assert.IsTrue(t.Wait(20000), "timed out");
            return t.Result;
        }

        [Test]
        public void Email_Signup_Then_TokenLogin_Then_PasswordLogin()
        {
            Start(tls: true);
            var info = Await(OnlineAuth.Info(_k.Db));
            Assert.IsNotNull(info);
            Assert.IsTrue(info.Secure);
            Assert.AreEqual("test-client", info.GoogleClientId);
            Assert.AreEqual(AccountStore.PasswordMin, info.PasswordMin);

            var su = Await(OnlineAuth.EmailSignup(_k.Db, "Wizard@Example.com", "correct horse battery", "메일마법사"));
            Assert.IsTrue(su.Ok, "signup " + su.Error);
            Assert.AreEqual(AccountKind.Email, su.Account.Kind);
            Assert.AreEqual("메일마법사", su.Profile.Name);
            var saved = OnlineAccount.Load();
            Assert.IsNotNull(saved);
            Assert.AreNotEqual("correct horse battery", saved.Secret, "password is never stored on the device");

            // 같은 이메일(대소문자 무시)·같은 이름은 안 된다.
            Assert.AreEqual(AuthError.EmailTaken, Await(OnlineAuth.EmailSignup(_k.Db, "wizard@example.com", "another long password", "다른이름")).Error);
            Assert.AreEqual(AuthError.NameTaken, Await(OnlineAuth.EmailSignup(_k.Db, "b@example.com", "another long password", "메일마법사")).Error);
            Assert.AreEqual(AuthError.WeakPassword, Await(OnlineAuth.EmailSignup(_k.Db, "c@example.com", "short", "셋째")).Error);
            Assert.AreEqual(AuthError.BadEmail, Await(OnlineAuth.EmailSignup(_k.Db, "not-an-email", "another long password", "넷째")).Error);

            // 저장된 로그인 표로 서비스 연결(OnlineService)이 된다.
            using (var svc = OnlineService.Open(_k.Db))
            {
                Assert.IsNotNull(svc);
                Assert.IsFalse(svc.IsGuest);
                Assert.AreEqual("메일마법사", svc.Profile.Name);
            }

            OnlineAccount.Forget();
            var li = Await(OnlineAuth.EmailLogin(_k.Db, " wizard@example.com ", "correct horse battery"));
            Assert.IsTrue(li.Ok, "login " + li.Error);
            Assert.AreEqual(su.Account.Id, li.Account.Id);
            Assert.AreNotEqual(su.Account.Secret, li.Account.Secret, "each login gets its own token");
        }

        [Test]
        public void Email_WrongPassword_IsThrottled_AfterFiveTries()
        {
            Start(tls: true);
            Assert.IsTrue(Await(OnlineAuth.EmailSignup(_k.Db, "t@example.com", "the right password", "틀림마법사")).Ok);
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(AuthError.WrongLogin, Await(OnlineAuth.EmailLogin(_k.Db, "t@example.com", "the wrong password")).Error);
            var r = Await(OnlineAuth.EmailLogin(_k.Db, "t@example.com", "the right password"));
            Assert.AreEqual(AuthError.Throttled, r.Error);
            Assert.Greater(r.WaitSeconds, 0);
            // 없는 이메일도 같은 답(무엇이 틀렸는지 알려 주지 않는다).
            Assert.AreEqual(AuthError.WrongLogin, Await(OnlineAuth.EmailLogin(_k.Db, "nobody@example.com", "whatever password")).Error);
        }

        // ------------------------------------------------------------ 서버 한도

        static byte[] LastReply(INetPipe p)
        {
            byte[] last = null;
            while (p.TryReceive(out var d)) last = d;
            return last;
        }

        [Test]
        public void Throttle_IsPerAddress_OwnerIsNotLockedOut()
        {
            var st = new AccountStore((string)null);
            long now = DateTime.UtcNow.Ticks;
            string attacker = AccountStore.LoginKey("a@example.com", "10.0.0.1");
            for (int i = 0; i < 20; i++) st.LoginFailed(attacker, now);
            Assert.Greater(st.ThrottleSeconds(attacker, now), 0);
            Assert.AreEqual(0, st.ThrottleSeconds(AccountStore.LoginKey("a@example.com", "10.0.0.2"), now));
            st.ClearThrottle("A@example.com");
            Assert.AreEqual(0, st.ThrottleSeconds(attacker, now));
        }

        [Test]
        public void Email_SimultaneousTries_AreCountedBeforeHashing()
        {
            using (var k = new IntegrationKit())
            {
                var server = new RoomServer(k.Db, null, 7) { AllowInsecureAuth = true };
                var clients = new List<LoopbackPipe>();
                for (int i = 0; i < 12; i++)
                {
                    LoopbackPipe.CreatePair(out var serverEnd, out var clientEnd);
                    server.Accept(serverEnd);
                    var m = new NetWriter(NetMsg.EmailLogin);
                    m.Str("many@example.com"); m.Str("guess number " + i);
                    clientEnd.Send(m.ToArray());
                    clients.Add(clientEnd);
                }
                server.Tick();
                Assert.LessOrEqual(server.PendingJobs, 5, "five tries reach the hash, the rest are refused");
            }
        }

        [Test]
        public void DeviceRegister_IsLimited_PerAddress()
        {
            using (var k = new IntegrationKit())
            {
                var server = new RoomServer(k.Db, null, 7);
                var listener = new TcpPipeListener(0, bindAll: false);
                try
                {
                    var errors = new List<AuthError>();
                    int made = 0;
                    for (int i = 0; i < 11; i++)
                    {
                        var c = TcpPipe.Connect("127.0.0.1", listener.Port);
                        var m = new NetWriter(NetMsg.Register);
                        m.Str("가입" + i); m.Str(new string('k', 40) + i);
                        c.Send(m.ToArray());
                        byte[] reply = null;
                        for (int t = 0; t < 2000 && reply == null; t++)
                        {
                            INetPipe p = listener.Poll();
                            if (p != null) server.Accept(p);
                            server.Tick();
                            Thread.Sleep(2);
                            reply = LastReply(c);
                        }
                        Assert.IsNotNull(reply);
                        if ((NetMsg)reply[0] == NetMsg.AuthOk) made++;
                        else { var r = new NetReader(reply); r.Byte(); errors.Add((AuthError)r.Byte()); }
                        c.Close();
                    }
                    Assert.AreEqual(10, made);
                    CollectionAssert.AreEqual(new[] { AuthError.Throttled }, errors);
                }
                finally { listener.Stop(); }
            }
        }

        [Test]
        public void Listener_LimitsConnections_MessageSize_AndRate()
        {
            var listener = new TcpPipeListener(0, bindAll: false);
            var clients = new List<TcpPipe>();
            var accepted = new List<TcpPipe>();
            try
            {
                for (int i = 0; i < NetLimits.MaxConnectionsPerAddress + 4; i++) clients.Add(TcpPipe.Connect("127.0.0.1", listener.Port));
                for (int t = 0; t < 200; t++) { var p = listener.Poll(); if (p != null) accepted.Add(p); Thread.Sleep(1); }
                Assert.AreEqual(NetLimits.MaxConnectionsPerAddress, accepted.Count);

                for (int i = 0; i < NetLimits.MessageBurst * 3; i++) clients[0].Send(new byte[] { 1 });
                Thread.Sleep(50);
                int got = 0;
                while (got < NetLimits.MessageBurst * 3 && accepted[0].TryReceive(out _)) got++;
                Assert.GreaterOrEqual(got, 1);
                Assert.Less(got, NetLimits.MessageBurst * 2, "one drain is bounded");

                // 머리(길이)만 보고 끊는다.
                clients[1].Send(new byte[NetLimits.ClientMessageBytes + 1]);
                for (int t = 0; t < 200 && accepted[1].Connected; t++) { accepted[1].TryReceive(out _); Thread.Sleep(1); }
                Assert.IsFalse(accepted[1].Connected);
            }
            finally
            {
                foreach (var c in clients) c?.Close();
                foreach (var p in accepted) p.Close();
                listener.Stop();
            }
        }

        [Test]
        public void Password_IsRefused_OnPlainConnection()
        {
            Start(tls: false);
            // 클라이언트가 먼저 막는다.
            Assert.AreEqual(AuthError.NotSecure, Await(OnlineAuth.EmailSignup(_k.Db, "p@example.com", "a long enough password", "평문")).Error);
            // 클라이언트를 속여도 서버가 막는다.
            OnlineAuth.AllowInsecure = true;
            Assert.AreEqual(AuthError.NotSecure, Await(OnlineAuth.EmailSignup(_k.Db, "p@example.com", "a long enough password", "평문")).Error);
            var info = Await(OnlineAuth.Info(_k.Db));
            Assert.IsFalse(info.Secure);
        }

        [Test]
        public void Tls_WrongPin_DoesNotConnect()
        {
            Start(tls: true);
            OnlineServer.OverridePins = new List<string> { new string('0', 64) };
            Assert.IsNull(OnlineServer.Connect(_k.Db));
        }

        [Test]
        public void Google_FirstTime_AsksName_ThenLogsIn()
        {
            Start(tls: true);
            var code = new GoogleCode { Code = "good", Verifier = "v", RedirectUri = "http://127.0.0.1:5555/" };
            Assert.IsTrue(Await(OnlineAuth.EmailSignup(_k.Db, "x@example.com", "some long password", "먼저온이")).Ok);

            var first = Await(OnlineAuth.GoogleExchange(_k.Db, code));
            Assert.IsTrue(first.NeedName);
            Assert.AreEqual("구글마법사", first.SuggestedName);
            var taken = Await(OnlineAuth.GoogleFinish(first, "먼저온이"));
            Assert.AreEqual(AuthError.NameTaken, taken.Error);
            Assert.IsTrue(taken.NeedName, "can retry with another name on the same connection");
            var done = Await(OnlineAuth.GoogleFinish(taken, "구글마법사"));
            Assert.IsTrue(done.Ok, "finish " + done.Error);
            Assert.AreEqual(AccountKind.Google, done.Account.Kind);

            var again = Await(OnlineAuth.GoogleExchange(_k.Db, code));
            Assert.IsTrue(again.Ok);
            Assert.AreEqual(done.Account.Id, again.Account.Id);

            var bad = Await(OnlineAuth.GoogleExchange(_k.Db, new GoogleCode { Code = "bad", Verifier = "v", RedirectUri = "http://127.0.0.1:5555/" }));
            Assert.AreEqual(AuthError.GoogleFailed, bad.Error);
        }

        [Test]
        public void Logout_RevokesToken()
        {
            Start(tls: true);
            var su = Await(OnlineAuth.EmailSignup(_k.Db, "o@example.com", "logout password", "나갈사람"));
            Assert.IsTrue(su.Ok);
            string token = su.Account.Secret;
            Assert.IsTrue(OnlineAuth.Logout(_k.Db).Wait(10000));
            Assert.IsNull(OnlineAccount.Load());
            lock (_server) Assert.IsNull(_server.Accounts.Login(su.Account.Id, token));
        }

        [Test]
        public void GoogleSignIn_LoopbackReceivesCode()
        {
            using (var s = GoogleSignIn.Begin("cid", "<html>ok</html>", 20))
            {
                Assert.IsNotNull(s.Url);
                StringAssert.Contains("code_challenge_method=S256", s.Url);
                var q = new Uri(s.Url).Query.TrimStart('?').Split('&');
                string state = null, redirect = null;
                foreach (var kv in q)
                {
                    var p = kv.Split('=');
                    if (p[0] == "state") state = Uri.UnescapeDataString(p[1]);
                    if (p[0] == "redirect_uri") redirect = Uri.UnescapeDataString(p[1]);
                }
                using (var http = new HttpClient())
                {
                    var body = http.GetStringAsync(redirect + "?code=abc&state=" + Uri.EscapeDataString(state)).Result;
                    Assert.AreEqual("<html>ok</html>", body);
                }
                Assert.IsTrue(s.Result.Wait(10000));
                Assert.IsNull(s.Result.Result.Error);
                Assert.AreEqual("abc", s.Result.Result.Code);
                Assert.AreEqual(redirect, s.Result.Result.RedirectUri);
            }
        }

        [Test]
        public void IdToken_ChecksIssuerAudienceExpiry()
        {
            string Jwt(string payload) => "x." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + ".sig";
            long now = 1_700_000_000;
            var ok = GoogleOAuthServer.ParseIdToken(Jwt("{\"iss\":\"https://accounts.google.com\",\"aud\":\"cid\",\"exp\":" + (now + 60) + ",\"sub\":\"42\",\"email\":\"a@b.c\",\"email_verified\":true,\"name\":\"A\"}"), "cid", now);
            Assert.IsNull(ok.Error);
            Assert.AreEqual("42", ok.Sub);
            Assert.IsTrue(ok.EmailVerified);
            Assert.AreEqual("aud", GoogleOAuthServer.ParseIdToken(Jwt("{\"iss\":\"accounts.google.com\",\"aud\":\"other\",\"exp\":" + (now + 60) + ",\"sub\":\"42\"}"), "cid", now).Error);
            Assert.AreEqual("iss", GoogleOAuthServer.ParseIdToken(Jwt("{\"iss\":\"evil.com\",\"aud\":\"cid\",\"exp\":" + (now + 60) + ",\"sub\":\"42\"}"), "cid", now).Error);
            Assert.AreEqual("exp", GoogleOAuthServer.ParseIdToken(Jwt("{\"iss\":\"accounts.google.com\",\"aud\":\"cid\",\"exp\":" + (now - 3600) + ",\"sub\":\"42\"}"), "cid", now).Error);
            Assert.IsFalse(GoogleOAuthServer.IsLoopback("https://evil.com/"));
            Assert.IsTrue(GoogleOAuthServer.IsLoopback("http://127.0.0.1:5000/"));
        }

        [Test]
        public void Recovery_SendsCode_ThenChangesPassword_AndRevokesOldSessions()
        {
            Start(tls: true);
            var mail = new FakeMailer();
            _server.Mailer = mail;
            _server.RecoveryMailEnabled = true;
            Assert.IsTrue(Await(OnlineAuth.Info(_k.Db)).RecoveryMail);

            var su = Await(OnlineAuth.EmailSignup(_k.Db, "lost@example.com", "the old password", "잃은마법사"));
            Assert.IsTrue(su.Ok);
            string oldSecret = su.Account.Secret;
            VerifyMail(mail);

            var req = Await(OnlineAuth.RecoveryRequest(_k.Db, "Lost@Example.com"));
            Assert.IsTrue(req.CodeSent, "request " + req.Error);
            Assert.AreEqual(2, mail.Count);
            Assert.AreEqual("Lost@Example.com", mail.To[1]);
            string code = mail.LastCode;
            Assert.AreEqual(6, code.Length);

            // 바로 또 요청하면 기다리게 한다.
            var again = Await(OnlineAuth.RecoveryRequest(_k.Db, "lost@example.com"));
            Assert.AreEqual(AuthError.Throttled, again.Error);
            Assert.Greater(again.WaitSeconds, 0);
            Assert.AreEqual(2, mail.Count);

            // 틀린 코드 / 약한 비밀번호는 안 바뀐다(약한 비밀번호는 코드를 쓰지 않는다).
            Assert.AreEqual(AuthError.BadCode, Await(OnlineAuth.RecoveryConfirm(_k.Db, "lost@example.com", code == "000000" ? "111111" : "000000", "the new password")).Error);
            Assert.AreEqual(AuthError.WeakPassword, Await(OnlineAuth.RecoveryConfirm(_k.Db, "lost@example.com", code, "short")).Error);

            var done = Await(OnlineAuth.RecoveryConfirm(_k.Db, "lost@example.com", code, "the new password"));
            Assert.IsTrue(done.PasswordReset, "confirm " + done.Error);

            // 코드는 한 번만 쓴다. 옛 비밀번호는 안 되고 새 비밀번호는 된다.
            Assert.AreEqual(AuthError.BadCode, Await(OnlineAuth.RecoveryConfirm(_k.Db, "lost@example.com", code, "another new password")).Error);
            Assert.AreEqual(AuthError.WrongLogin, Await(OnlineAuth.EmailLogin(_k.Db, "lost@example.com", "the old password")).Error);
            var li = Await(OnlineAuth.EmailLogin(_k.Db, "lost@example.com", "the new password"));
            Assert.IsTrue(li.Ok, "login " + li.Error);
            Assert.AreEqual(su.Account.Id, li.Account.Id);
            Assert.AreNotEqual(oldSecret, li.Account.Secret);
        }

        [Test]
        public void Recovery_UnknownEmail_GetsSameAnswer_ButNoMail()
        {
            Start(tls: true);
            var mail = new FakeMailer();
            _server.Mailer = mail;
            _server.RecoveryMailEnabled = true;
            Assert.IsTrue(Await(OnlineAuth.RecoveryRequest(_k.Db, "nobody@example.com")).CodeSent);
            Assert.AreEqual(0, mail.Count, "no mail for an unknown address");
            Assert.AreEqual(AuthError.Throttled, Await(OnlineAuth.RecoveryRequest(_k.Db, "nobody@example.com")).Error, "same cooldown as a real address");
            Assert.AreEqual(AuthError.BadCode, Await(OnlineAuth.RecoveryConfirm(_k.Db, "nobody@example.com", "123456", "the new password")).Error);
        }

        [Test]
        public void Recovery_TooManyWrongCodes_BurnsTheCode()
        {
            Start(tls: true);
            var mail = new FakeMailer();
            _server.Mailer = mail;
            _server.RecoveryMailEnabled = true;
            Assert.IsTrue(Await(OnlineAuth.EmailSignup(_k.Db, "burn@example.com", "the old password", "태운마법사")).Ok);
            VerifyMail(mail);
            Assert.IsTrue(Await(OnlineAuth.RecoveryRequest(_k.Db, "burn@example.com")).CodeSent);
            string code = mail.LastCode;
            string wrong = code == "000000" ? "111111" : "000000";
            for (int i = 0; i < AccountStore.RecoveryMaxAttempts; i++)
                Assert.AreEqual(AuthError.BadCode, Await(OnlineAuth.RecoveryConfirm(_k.Db, "burn@example.com", wrong, "the new password")).Error);
            Assert.AreEqual(AuthError.BadCode, Await(OnlineAuth.RecoveryConfirm(_k.Db, "burn@example.com", code, "the new password")).Error, "the right code no longer works");
        }

        [Test]
        public void Recovery_IsOff_WithoutMailer()
        {
            Start(tls: true);
            Assert.IsFalse(Await(OnlineAuth.Info(_k.Db)).RecoveryMail);
            Assert.AreEqual(AuthError.MailOff, Await(OnlineAuth.RecoveryRequest(_k.Db, "a@example.com")).Error);
            Assert.AreEqual(AuthError.MailOff, Await(OnlineAuth.RecoveryConfirm(_k.Db, "a@example.com", "123456", "the new password")).Error);
        }

        // ------------------------------------------------------------ 이메일 확인

        /// <summary>지금 로그인한 계정의 이메일을 확인한다(코드 받기 → 넣기).</summary>
        void VerifyMail(FakeMailer mail)
        {
            Assert.IsTrue(Await(OnlineAuth.VerifySend(_k.Db)).VerifySent);
            Assert.AreEqual(AccountStore.VerifyResult.Ok, Await(OnlineAuth.VerifyConfirm(_k.Db, mail.LastCode)).Verify);
        }

        FakeMailer MailOn()
        {
            var mail = new FakeMailer();
            _server.Mailer = mail;
            _server.RecoveryMailEnabled = true;
            return mail;
        }

        [Test]
        public void Verify_Signup_IsUnverified_UntilCode()
        {
            Start(tls: true);
            var mail = MailOn();
            var su = Await(OnlineAuth.EmailSignup(_k.Db, "fresh@example.com", "a brand new secret", "새마법사"));
            Assert.IsTrue(su.Ok);
            Assert.IsTrue(su.EmailUnverified);
            Assert.IsTrue(su.MailOn);
            Assert.IsTrue(OnlineAccount.Load().EmailUnverified, "kept on the device so the menu can show it");
            using (var svc = OnlineService.Open(_k.Db)) Assert.IsNotNull(svc, "unverified accounts can still play");
            Assert.AreEqual(AccountStore.VerifyResult.Expired, Await(OnlineAuth.VerifyConfirm(_k.Db, "123456")).Verify, "no code yet");

            var sent = Await(OnlineAuth.VerifySend(_k.Db));
            Assert.IsTrue(sent.VerifySent, "send " + sent.Error);
            Assert.Greater(sent.WaitSeconds, 50);
            Assert.AreEqual("fresh@example.com", mail.To[0]);
            string code = mail.LastCode;
            Assert.AreEqual(6, code.Length);
            Assert.AreEqual(AuthError.Throttled, Await(OnlineAuth.VerifySend(_k.Db)).Error, "60 s cooldown");

            var wrong = Await(OnlineAuth.VerifyConfirm(_k.Db, code == "000000" ? "111111" : "000000"));
            Assert.AreEqual(AccountStore.VerifyResult.Wrong, wrong.Verify);
            Assert.AreEqual(4, wrong.AttemptsLeft);
            Assert.AreEqual(AccountStore.VerifyResult.Ok, Await(OnlineAuth.VerifyConfirm(_k.Db, code)).Verify);
            Assert.IsFalse(OnlineAccount.Load().EmailUnverified);
            lock (_server) Assert.IsTrue(_server.Accounts.FindByEmail("fresh@example.com").EmailVerified);
            Assert.IsFalse(Await(OnlineAuth.EmailLogin(_k.Db, "fresh@example.com", "a brand new secret")).EmailUnverified);
            Assert.AreEqual(AccountStore.VerifyResult.Ok, Await(OnlineAuth.VerifySend(_k.Db)).Verify, "already verified: no more mail");
            Assert.AreEqual(1, mail.Count);
        }

        [Test]
        public void Verify_UnverifiedAddress_GetsNoResetCode()
        {
            Start(tls: true);
            var mail = MailOn();
            Assert.IsTrue(Await(OnlineAuth.EmailSignup(_k.Db, "un@example.com", "a brand new secret", "미확인")).Ok);
            Assert.IsTrue(Await(OnlineAuth.RecoveryRequest(_k.Db, "un@example.com")).CodeSent, "same answer");
            Assert.AreEqual(0, mail.Count);
        }

        [Test]
        public void Verify_LegacyAccount_CanStillRecover_AndBecomesVerified()
        {
            Start(tls: true);
            var mail = MailOn();
            Assert.IsTrue(Await(OnlineAuth.EmailSignup(_k.Db, "legacy@example.com", "the old password", "옛마법사")).Ok);
            lock (_server) AccountStore.X(_server.Accounts.FindByEmail("legacy@example.com").Profile).EmailVerifyRule = false; // 확인 절차가 생기기 전에 가입
            Assert.IsTrue(Await(OnlineAuth.RecoveryRequest(_k.Db, "legacy@example.com")).CodeSent);
            Assert.AreEqual(1, mail.Count);
            Assert.IsTrue(Await(OnlineAuth.RecoveryConfirm(_k.Db, "legacy@example.com", mail.LastCode, "the new password")).PasswordReset);
            lock (_server) Assert.IsTrue(_server.Accounts.FindByEmail("legacy@example.com").EmailVerified);
        }

        [Test]
        public void Verify_MailOff_And_MailBroken()
        {
            Start(tls: true);
            var su = Await(OnlineAuth.EmailSignup(_k.Db, "off@example.com", "a brand new secret", "꺼진이"));
            Assert.IsTrue(su.Ok);
            Assert.IsFalse(su.MailOn);
            Assert.AreEqual(AuthError.MailOff, Await(OnlineAuth.VerifySend(_k.Db)).Error);
            MailOn().Broken = true;
            Assert.AreEqual(AuthError.MailFailed, Await(OnlineAuth.VerifySend(_k.Db)).Error);
        }

        [Test]
        public void Verify_NeedsLogin()
        {
            using (var k = new IntegrationKit())
            {
                var server = new RoomServer(k.Db, null, 7) { AllowInsecureAuth = true, RecoveryMailEnabled = true, Mailer = new FakeMailer() };
                foreach (var kind in new[] { NetMsg.EmailVerifySend, NetMsg.EmailVerifyConfirm })
                {
                    LoopbackPipe.CreatePair(out var serverEnd, out var clientEnd);
                    server.Accept(serverEnd);
                    var m = new NetWriter(kind);
                    m.Str("123456");
                    clientEnd.Send(m.ToArray());
                    server.Tick();
                    var r = new NetReader(LastReply(clientEnd));
                    Assert.AreEqual(NetMsg.AuthFail, (NetMsg)r.Byte());
                    Assert.AreEqual(AuthError.WrongLogin, (AuthError)r.Byte());
                }
            }
        }

        [Test]
        public void Verify_Limits_FiveTries_FifteenMinutes_FivePerDay()
        {
            var st = new AccountStore((string)null);
            Assert.AreEqual(AccountStore.SignupResult.Ok, st.CreateEmailAccount("lim@example.com", "한도", "s", "h", out var rec));
            long now = DateTime.UtcNow.Ticks, min = TimeSpan.TicksPerMinute;
            string code = st.BeginVerify(rec, now), wrong = code == "000000" ? "111111" : "000000";
            for (int i = 4; i > 0; i--) { Assert.AreEqual(AccountStore.VerifyResult.Wrong, st.ConfirmVerify(rec, wrong, now, out int left)); Assert.AreEqual(i, left); }
            Assert.AreEqual(AccountStore.VerifyResult.Expired, st.ConfirmVerify(rec, wrong, now, out _));
            Assert.AreEqual(AccountStore.VerifyResult.Expired, st.ConfirmVerify(rec, code, now, out _), "burned");
            Assert.AreEqual(60, st.VerifyWaitSeconds(rec, now));
            code = st.BeginVerify(rec, now + 2 * min);
            Assert.AreEqual(AccountStore.VerifyResult.Expired, st.ConfirmVerify(rec, code, now + 18 * min, out _), "15 minutes");
            for (int i = 0; i < 3; i++) st.BeginVerify(rec, now + (20 + 2 * i) * min);
            Assert.Greater(st.VerifyWaitSeconds(rec, now + 60 * min), 3600, "five a day");
            Assert.AreEqual(0, st.VerifyWaitSeconds(rec, now + TimeSpan.TicksPerDay));
            Assert.AreEqual("a***@d***.net", AccountStore.MaskEmail("alice@daum.net"));
        }

        [Test]
        public void PasswordRules()
        {
            Assert.IsFalse(AccountStore.IsValidPassword("short", "a@b.c"));
            Assert.IsFalse(AccountStore.IsValidPassword("aaaaaaaaaaaa", "a@b.c"));
            Assert.IsFalse(AccountStore.IsValidPassword("wizard12345678", "wizard@b.c"), "contains the email's local part");
            Assert.IsTrue(AccountStore.IsValidPassword("correct horse battery", "wizard@b.c"));
            Assert.IsTrue(AccountStore.IsValidEmail("a.b@c.de"));
            Assert.IsFalse(AccountStore.IsValidEmail("a@b"));
            Assert.IsFalse(AccountStore.IsValidEmail("a b@c.de"));
        }
    }
}
