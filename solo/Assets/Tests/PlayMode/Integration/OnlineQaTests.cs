using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Wizard.Solo.App;
using Wizard.Solo.Net;
using Wizard.Solo.Sim;
using Wizard.Solo.UI;

namespace Wizard.Solo.Tests.PlayMode.Integration
{
    /// <summary>
    /// 온라인 화면 QA(11-online.md): 진짜 앱(Bootstrap)을 띄우고, 같은 프로세스에 방 서버(127.0.0.1 TCP)를 돌리며 온라인 화면을 차례로 열고
    /// 단추를 눌러(화면의 private 처리기를 그대로 부른다) Logs/shots/qa-*.png를 남긴다. 사람이 그림을 보고 배치·글자를 확인하는 용도.
    /// 오류 로그(예외)는 러너가 실패로 잡는다.
    /// </summary>
    public class OnlineQaTests
    {
        string _dataRoot, _shotDir, _acct;
        BootResult _boot;
        TcpPipeListener _listener;
        RoomServer _server;

        // 서버는 따로 스레드에서 60Hz로 돈다(게임의 "요청 → 답" 연결은 답을 기다리며 메인 스레드를 잠깐 막기 때문 — 진짜 서버는 다른 기기에 있다).
        System.Threading.Thread _thread;
        volatile bool _stop;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _dataRoot = Path.Combine(Path.GetTempPath(), "wizard-qa-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dataRoot);
            _shotDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "shots");
            Directory.CreateDirectory(_shotDir);
            _acct = Path.Combine(_dataRoot, "online_account.json");
            OnlineAccount.FilePath = _acct;
            _boot = Bootstrap.Boot(new BootOptions { BuildVersion = "qa", DataRoot = _dataRoot, InputOverride = new BotInputSource() });
            _listener = new TcpPipeListener(0, bindAll: false);
            _server = new RoomServer(_boot.Context.Content) { AllowInsecureAuth = true };
            OnlineAuth.AllowInsecure = true; // 같은 프로세스의 평문 서버(진짜 서버는 TLS)
            OnlineServer.Override = new List<string> { "127.0.0.1:" + _listener.Port };
            _stop = false;
            _thread = new System.Threading.Thread(() =>
            {
                while (!_stop)
                {
                    lock (_server)
                    {
                        TcpPipe p;
                        while ((p = _listener.Poll()) != null) _server.Accept(p);
                        _server.Tick();
                    }
                    System.Threading.Thread.Sleep(16);
                }
            }) { IsBackground = true };
            _thread.Start();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _stop = true;
            _thread?.Join(1000);
            OnlineServer.Override = null;
            OnlineAuth.AllowInsecure = false;
            OnlineAccount.FilePath = null;
            _listener?.Stop();
            Bootstrap.Shutdown();
            yield return null;
            try { if (Directory.Exists(_dataRoot)) Directory.Delete(_dataRoot, true); } catch (Exception) { }
        }

        static IEnumerator RunFor(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            int frames = 0;
            while (Time.realtimeSinceStartup < end || frames < 5) { frames++; yield return null; }
        }

        IEnumerator Shot(string name)
        {
            string path = Path.Combine(_shotDir, "qa-" + name + ".png");
            var runner = (GameRunner)_boot.Context.Session;
            yield return SmokeCapture.Capture(runner.Host.Camera, path, _ => { });
            Debug.Log("[qa] " + path);
        }

        ScreenManager Mgr => (ScreenManager)_boot.Context.Screens;
        object Top => Mgr.Stack.TopScreen;

        void Call(string method, params object[] args)
        {
            var s = Top;
            var m = s.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(m, s.GetType().Name + "." + method);
            m.Invoke(s, args);
        }

        void CallEnum(string method, int value)
        {
            var s = Top;
            var m = s.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(m, s.GetType().Name + "." + method);
            m.Invoke(s, new[] { Enum.ToObject(m.GetParameters()[0].ParameterType, value) });
        }

        IEnumerator WaitFor(Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        void SetInput(string field, string text)
        {
            var s = Top;
            var f = s.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(f, field);
            ((UnityEngine.UI.InputField)f.GetValue(s)).text = text;
        }

        sealed class QaMailer : IRecoveryMailer
        {
            public bool Enabled => true;
            public volatile string LastCode;
            public bool Send(string to, string subject, string body, out string error)
            {
                error = null;
                LastCode = System.Text.RegularExpressions.Regex.Match(body, @"\d{6}").Value;
                return true;
            }
        }

        [UnityTest]
        public IEnumerator Qa_EmailVerify()
        {
            var mail = new QaMailer();
            lock (_server) { _server.Mailer = mail; _server.RecoveryMailEnabled = true; }
            var ctx = _boot.Context;
            ctx.Screens.Replace(ScreenId.MainMenu);
            yield return RunFor(0.5f);
            ctx.Screens.Push(ScreenId.CoopLobby, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            CallEnum("SetMode", 1);
            SetInput("_email", "qa-verify@example.com");
            SetInput("_name", "확인마법사");
            SetInput("_password", "qa password 123");
            SetInput("_password2", "qa password 123");
            Call("Submit");
            yield return WaitFor(() => mail.LastCode != null, 10f);
            yield return RunFor(0.5f);
            Assert.AreEqual(ScreenId.OnlineLogin, Mgr.Stack.TopScreen.Id, "verify board after signup");
            yield return Shot("verify-01-sent");
            string code = mail.LastCode;
            SetInput("_code", code == "000000" ? "111111" : "000000");
            Call("Submit");
            yield return RunFor(1f);
            yield return Shot("verify-02-wrong");
            Mgr.Dispatch(MenuKey.Back);
            yield return RunFor(0.5f);
            yield return Shot("verify-03-later");
            Mgr.Dispatch(MenuKey.Confirm);
            yield return WaitFor(() => Mgr.Stack.TopScreen.Id == ScreenId.CoopLobby, 5f);
            yield return RunFor(1.5f);
            Assert.AreEqual(ScreenId.CoopLobby, Mgr.Stack.TopScreen.Id);
            yield return Shot("verify-04-hub");
            ctx.Screens.Pop();
            yield return RunFor(2.5f);
            Assert.AreEqual(ScreenId.MainMenu, Mgr.Stack.TopScreen.Id);
            yield return Shot("verify-05-menu");
            ctx.Screens.Push(ScreenId.Settings, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.5f);
            Call("SelectCategory", 5);
            yield return RunFor(0.5f);
            yield return Shot("verify-06-settings");
            ctx.Screens.Pop();
            yield return RunFor(0.3f);
            Call("OpenVerify");
            yield return RunFor(1f);
            Assert.AreEqual(ScreenId.OnlineLogin, Mgr.Stack.TopScreen.Id);
            yield return Shot("verify-07-from-menu");
            SetInput("_code", code);
            Call("Submit");
            yield return WaitFor(() => Mgr.Stack.TopScreen.Id == ScreenId.MainMenu, 10f);
            Assert.AreEqual(ScreenId.MainMenu, Mgr.Stack.TopScreen.Id);
            Assert.IsFalse(OnlineAccount.Load().EmailUnverified);
            yield return RunFor(0.5f);
            yield return Shot("verify-08-done");
        }

        [UnityTest]
        public IEnumerator Qa_OnlineScreens()
        {
            var ctx = _boot.Context;
            ctx.Screens.Replace(ScreenId.MainMenu);
            yield return RunFor(1f);
            yield return Shot("01-mainmenu");

            // 온라인(계정 없음) → 로그인 화면이 먼저 뜬다.
            ctx.Screens.Push(ScreenId.CoopLobby, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            Assert.AreEqual(ScreenId.OnlineLogin, Mgr.Stack.TopScreen.Id, "login first");
            yield return Shot("02-login");
            CallEnum("SetMode", 1);
            SetInput("_email", "qa@example.com");
            SetInput("_name", "QA마법사");
            SetInput("_password", "qa password 123");
            SetInput("_password2", "qa password 123");
            yield return RunFor(0.3f);
            yield return Shot("02b-signup");
            Call("Submit");
            yield return WaitFor(() => Mgr.Stack.TopScreen.Id == ScreenId.CoopLobby, 10f);
            Assert.AreEqual(ScreenId.CoopLobby, Mgr.Stack.TopScreen.Id, "back to hub after signup");
            Assert.IsNotNull(OnlineAccount.Load(), "account saved");
            yield return RunFor(1.5f);
            yield return Shot("03-hub");

            // 이 기기에서 협동 + 봇 둘 → 시작
            Call("OnCreateLocal");
            Call("OnAddBot");
            Call("OnAddBot");
            yield return RunFor(0.5f);
            yield return Shot("04-lobby-local-bots");
            Call("OnStart");
            yield return RunFor(2f);
            yield return Shot("05-coop-battle-start");
            Mgr.Dispatch(MenuKey.Back);
            yield return RunFor(0.4f);
            yield return Shot("05b-coop-esc-confirm");
            Mgr.Dispatch(MenuKey.Cancel);
            yield return RunFor(0.3f);
            yield return RunFor(8f);
            yield return Shot("06-coop-battle-8s");
            var w = ctx.Session.MainWorld;
            Assert.IsNotNull(w);
            Debug.Log("[qa] coop phase " + w.Run.Phase + ", players " + w.Players[0].Active + w.Players[1].Active + w.Players[2].Active + ", enemies " + w.Enemies.Count);

            // 나가기(Esc 확인 창)
            Mgr.Dispatch(MenuKey.Back);
            yield return RunFor(0.5f);
            yield return Shot("07-coop-leave-confirm");
            ctx.Session.EndRun();
            ctx.Screens.PopTo(ScreenId.MainMenu);
            ctx.Screens.Push(ScreenId.CoopLobby, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.5f);

            // 결투(이 기기, 봇 상대)
            Call("SelectMode", RoomMode.Duel);
            Call("OnCreateLocal");
            Call("OnAddBot");
            yield return RunFor(0.3f);
            yield return Shot("08-lobby-duel");
            Call("OnStart");
            yield return RunFor(1f);
            yield return Shot("09-duel-countdown");
            yield return RunFor(6f);
            yield return Shot("10-duel-fight");
            w = ctx.Session.MainWorld;
            Debug.Log("[qa] duel phase " + w.Run.Phase + " hp " + w.Players[0].Hp + "/" + w.Players[1].Hp + " round " + w.Run.Duel.Round);
            ctx.Session.EndRun();
            ctx.Screens.PopTo(ScreenId.MainMenu);
            ctx.Screens.Push(ScreenId.CoopLobby, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.5f);

            // 온라인 방(코드)
            Call("SelectMode", RoomMode.Coop);
            Call("OnCreateOnline");
            yield return RunFor(1f);
            yield return Shot("11-lobby-online-code");
            Call("OnLeave");
            yield return RunFor(0.3f);
            Call("PickCard", 2);
            yield return RunFor(0.3f);
            yield return Shot("11b-hub-plaza-card");

            // 광장: 나 + 다른 사람 하나(말풍선)
            Call("OnPlaza");
            var other = new PlazaClient();
            other.Connect(OnlineServer.Connect(ctx.Content), "다른사람", "char.3");
            yield return RunFor(1.5f);
            other.Say("안녕! 거래할래?");
            other.Emote(3);
            yield return RunFor(1f);
            yield return Shot("12-plaza");
            other.Leave();
            ctx.Screens.PopTo(ScreenId.MainMenu);

            // 내 기록·강화 (재료를 넣어 둔다)
            var acct = OnlineAccount.Load();
            lock (_server)
            {
                var prof = _server.Accounts.Get(acct.Id).Profile;
                prof.Gold = 50000;
                prof.Add(Ids.Item.StoneLow, 5);
                prof.Add(Ids.Item.Charm, 1);
                foreach (var b in ctx.Content.Blocks) { if (b.Id != Ids.Block.MagicBolt) prof.Add(b.Id, 1); if (prof.Items.Count > 10) break; }
                // 장터에 다른 사람이 올린 것 하나, 친구 신청 하나
                _server.Accounts.Register("장사꾼", new string('x', 40), out var seller);
                seller.Profile.Add(Ids.Item.StoneMid, 3);
                seller.Profile.Gold = 100;
                _server.Accounts.List(seller.Id, Ids.Item.StoneMid, 3, 900, DateTime.UtcNow.Ticks, out _);
                _server.Accounts.RequestFriend(seller.Id, "QA마법사");
            }
            ctx.Screens.Push(ScreenId.OnlineProfile, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            yield return Shot("13-profile");
            Call("OnEnhance", 1);
            yield return RunFor(0.5f);
            yield return Shot("14-profile-after-enhance");
            Call("OpenAssembly", 1);
            yield return RunFor(0.8f);
            yield return Shot("15-assembly");
            ctx.Screens.Pop();
            yield return RunFor(0.3f);
            Call("OpenChild", ScreenId.OnlineMarket);
            yield return RunFor(0.8f);
            yield return Shot("16-market");
            ctx.Screens.Pop();
            yield return RunFor(0.3f);
            Call("OpenChild", ScreenId.OnlineFriends);
            yield return RunFor(0.8f);
            yield return Shot("17-friends");
        }

        /// <summary>시즌 화면의 네 탭과 순위표 종류(빈 표 포함)를 그린다(qa-season-*.png).</summary>
        [UnityTest]
        public IEnumerator Qa_SeasonScreen()
        {
            var ctx = _boot.Context;
            ctx.Screens.Replace(ScreenId.MainMenu);
            yield return RunFor(0.5f);
            ctx.Screens.Push(ScreenId.CoopLobby, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            CallEnum("SetMode", 1);
            SetInput("_email", "qa@example.com");
            SetInput("_name", "QA마법사");
            SetInput("_password", "qa password 123");
            SetInput("_password2", "qa password 123");
            Call("Submit");
            yield return WaitFor(() => Mgr.Stack.TopScreen.Id == ScreenId.CoopLobby, 10f);
            Assert.AreEqual(ScreenId.CoopLobby, Mgr.Stack.TopScreen.Id);
            ctx.Screens.PopTo(ScreenId.MainMenu);

            // 기록이 하나도 없을 때
            ctx.Screens.Push(ScreenId.OnlineSeason, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            yield return Shot("season-00-empty");
            Call("ShowTab", 1);
            yield return RunFor(0.4f);
            yield return Shot("season-01-board-empty");
            ctx.Screens.Pop();
            yield return RunFor(0.3f);

            long me = OnlineAccount.Load().Id, now = DateTime.UtcNow.Ticks;
            lock (_server)
            {
                var acc = _server.Accounts;
                string[] names = { "별가루", "한밤중의마법사", "모닥불", "이슬", "느티나무아래", "돌멩이", "까마귀밥", "서리꽃", "달무리", "북두", "안개", "송곳니", "풀피리", "물수제비", "여우볕", "하늘소" };
                for (int i = 0; i < names.Length; i++)
                {
                    acc.Register(names[i], new string((char)('a' + i), 40), out var a);
                    Assert.IsNotNull(a, names[i]);
                    for (int k = 0; k < 3; k++) acc.RecordRun(a.Id, 1 + (i + k) % 5, i % 9, 34 - i, 248300 - i * 13140 - k * 900, 10, 2, now + i);
                    var x = AccountStore.X(a.Profile);
                    x.Ranked[0].Games = 34; x.Ranked[0].Wins = 25 - i; x.Ranked[0].Losses = 9 + i; x.Ranked[0].Rating = 1820 - i * 31;
                    x.SeasonRanked[0] = 34;
                }
                acc.Block(me, names[15]);
                acc.Block(me, names[14]);
                for (int k = 0; k < 4; k++) acc.RecordRun(me, 2, 5, 17, 121300 - k * 1500, 10, 2, now);
                var mx = AccountStore.X(acc.Get(me).Profile);
                mx.Ranked[0].Games = 31; mx.Ranked[0].Wins = 17; mx.Ranked[0].Losses = 14; mx.Ranked[0].Rating = 1571;
                mx.SeasonRanked[0] = 31;
                mx.PlaySeconds = 9300;
                acc.SendMail(me, AccountStore.MailSeasonReward, 15000, new Dictionary<string, int> { { Ids.Item.StoneHigh, 3 }, { Ids.Item.StoneMid, 10 } }, null, now);
                acc.SendMail(me, AccountStore.MailMarketSold, 855, null, null, now);
                acc.SendMail(me, AccountStore.MailSystem, 0, new Dictionary<string, int> { { Ids.Item.Charm, 1 } }, null, now);
                var hall = (List<SeasonArchive>)acc.Hall;
                hall.Add(new SeasonArchive { SeasonId = 1, HeirName = "한밤중의마법사", HeirTotal = 962 });
                hall.Add(new SeasonArchive { SeasonId = 2 });
                hall.Add(new SeasonArchive { SeasonId = 3, HeirName = "별가루", HeirTotal = 988 });
            }
            ctx.Screens.Push(ScreenId.OnlineSeason, ScreenArgs.From(ScreenId.MainMenu));
            yield return RunFor(0.8f);
            yield return Shot("season-02-season");
            Call("ShowTab", 1);
            yield return RunFor(0.4f);
            yield return Shot("season-03-board-overall");
            Call("PickBoard", 5);
            yield return RunFor(0.4f);
            yield return Shot("season-04-board-duel");
            Call("PickBoard", 6);
            yield return RunFor(0.4f);
            yield return Shot("season-05-board-heir");
            Call("ShowTab", 2);
            yield return RunFor(0.4f);
            yield return Shot("season-06-mail");
            Call("ShowTab", 3);
            yield return RunFor(0.4f);
            yield return Shot("season-07-safety");
        }

        /// <summary>메인 메뉴의 업데이트 단추 모습(qa-update-*.png). 아무것도 받지 않는다.</summary>
        [UnityTest]
        public IEnumerator Qa_UpdateButton()
        {
            // 새 릴리스가 없으면(확인 전·같은 버전) 단추가 없다.
            UiButton UpdateBtn() => ((Wizard.Solo.Screens.Start.UpdateButton)Top.GetType().GetField("_update", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Top)).Button;
            _boot.Context.Screens.Replace(ScreenId.MainMenu);
            yield return RunFor(0.5f);
            Assert.IsFalse(UpdateBtn().gameObject.activeSelf, "hidden: no updater");
            try
            {
                Wizard.Solo.Update.AppUpdater.Fake(Wizard.Solo.Update.UpdateState.None, null, 0f);
                yield return RunFor(0.5f);
                Assert.IsFalse(UpdateBtn().gameObject.activeSelf, "hidden: no new release");
                foreach (var s in new[] { Wizard.Solo.Update.UpdateState.Available, Wizard.Solo.Update.UpdateState.Downloading, Wizard.Solo.Update.UpdateState.Ready, Wizard.Solo.Update.UpdateState.CannotReplace })
                {
                    Wizard.Solo.Update.AppUpdater.Fake(s, "1.1.0", 0.42f);
                    _boot.Context.Screens.Replace(ScreenId.MainMenu);
                    yield return RunFor(0.8f);
                    Assert.IsTrue(UpdateBtn().gameObject.activeSelf, s.ToString());
                    yield return Shot("update-" + s);
                }
                Wizard.Solo.Update.AppUpdater.Fake(Wizard.Solo.Update.UpdateState.None, null, 0f);
                yield return RunFor(0.5f);
                Assert.IsFalse(UpdateBtn().gameObject.activeSelf, "hidden again: release withdrawn");
            }
            finally { UnityEngine.Object.DestroyImmediate(Wizard.Solo.Update.AppUpdater.Current.gameObject); }
        }
    }
}
