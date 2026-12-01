using System;
using System.Collections.Generic;
using UnityEngine;
using Wizard.Solo.Art;
using Wizard.Solo.Net;
using Wizard.Solo.UI;
using UImage = UnityEngine.UI.Image;
using UInputField = UnityEngine.UI.InputField;

namespace Wizard.Solo.Screens.Online
{
    /// <summary>시즌 화면 글자 열쇠(Resources/NamesSolo/OnlineSeason.ko.json).</summary>
    public static class SeasonKeys
    {
        public const string Title = "str.season.title";
        public const string Tab = "str.season.tab.";
        public const string SeasonLine = "str.season.line.season";
        public const string SettlingLine = "str.season.line.settling";
        public const string League = "str.season.league.";
        public const string TitleHeir = "str.season.title.heir";
        public const string TitleDisciple = "str.season.title.disciple";
        public const string OptUp = "str.season.opt_up";
        public const string LeagueResult = "str.season.league_result.";
        public const string QueueJoin = "str.season.queue.join";
        public const string QueueLeave = "str.season.queue.leave";
        public const string QueueWaiting = "str.season.queue.waiting";
        public const string QueueCheck = "str.season.queue.check.";
        public const string QueueDropped = "str.season.queue.dropped";
        public const string WatchHint = "str.season.watch.hint";
        public const string Watch = "str.season.watch.button";
        public const string WatchNote = "str.season.watch.note";
        public const string HallHead = "str.season.hall.head";
        public const string HallEmpty = "str.season.hall.empty";
        public const string Board = "str.season.board.";
        public const string BoardEmpty = "str.season.board.empty";
        public const string MailHead = "str.season.mail.head";
        public const string MailReason = "str.season.mail.reason.";
        public const string MailClaim = "str.season.mail.claim";
        public const string MailClaimAll = "str.season.mail.claim_all";
        public const string MailEmpty = "str.season.mail.empty";
        public const string MailResult = "str.season.mail.result.";
        public const string SafeNameHint = "str.season.safe.name_hint";
        public const string SafeBlock = "str.season.safe.block";
        public const string SafeUnblock = "str.season.safe.unblock";
        public const string SafeReport = "str.season.safe.report.";
        public const string SafeBlockedHead = "str.season.safe.blocked_head";
        public const string SafeBlockedEmpty = "str.season.safe.blocked_empty";
        public const string SafeNote = "str.season.safe.note";
        public const string BlockResult = "str.season.block_result.";
        public const string ReportResult = "str.season.report_result.";
        public const string Muted = "str.season.muted";
        public const string CardReward = "str.season.card.reward";
        public const string CardIl = "str.season.card.il";
        public const string CardRange = "str.season.card.range.";
        public const string CardLimits = "str.season.card.limits";
        public const string CardLimit = "str.season.card.limit.";
        public const string CardLimitNone = "str.season.card.limit_none";
        public const string CardStage = "str.season.card.stage";
        public const string OptUpNote = "str.season.opt_up_note";
        public const string OptUpDone = "str.season.opt_up_done";
        public const string OptUpTop = "str.season.opt_up_top";
        public const string OptUpTitle = "str.season.opt_up_title";
        public const string OptUpBody = "str.season.opt_up_body";
        public const string SecHeir = "str.season.sec.heir";
        public const string SecDuel = "str.season.sec.duel";
        public const string SecWave = "str.season.sec.wave";
        public const string SecQueue = "str.season.sec.queue";
        public const string SecWatch = "str.season.sec.watch";
        public const string HeirRank = "str.season.heir.rank";
        public const string HeirNone = "str.season.heir.none";
        public const string HeirE = "str.season.heir.e";
        public const string HeirP = "str.season.heir.p";
        public const string HeirPart = "str.season.heir.part";
        public const string DuelSub = "str.season.duel.sub";
        public const string WaveSub = "str.season.wave.sub";
        public const string Play = "str.season.play";
        public const string NoValue = "str.season.no_value";
        public const string HallLine = "str.season.hall.line";
        public const string HallNone = "str.season.hall.none";
        public const string Group = "str.season.board.group.";
        public const string Col = "str.season.board.col.";
        public const string ColStage = "str.season.board.stage";
        public const string BoardWaiting = "str.season.board.waiting";
        public const string BoardMineNone = "str.season.board.mine_none";
        public const string BoardPage = "str.season.board.page";
        public const string BoardGoMine = "str.season.board.go_mine";
        public const string BoardRank = "str.season.board.rank";
        public const string MailLeft = "str.season.mail.left";
        public const string MailMore = "str.season.mail.more";
        public const string MailSum = "str.season.mail.sum";
        public const string MailKeep = "str.season.mail.keep";
        public const string SafeWho = "str.season.safe.who";
        public const string SafeReportHead = "str.season.safe.report_head";
        public const string SafeReportNote = "str.season.safe.report_note";
    }

    /// <summary>
    /// 시즌(ScreenId.OnlineSeason, 11-online.md 6.14절, docs/ui-assets.md 4.24·4.25절). 위 띠에 시즌 번호와 남은 날, 탭 넷:
    ///   시즌 — 리그 카드(S-2501: 휘장, 보유 IL 막대, 경기 중 제한) · 내 점수(후계 E+P 막대, 결투, 웨이브) · 자동 매치와 관전 · 역대 후계자 비석.
    ///   순위표(OnlineSeasonScreen.Board.cs) — 왼쪽 종류, 가운데 줄(S-2503)과 고정된 내 줄, 오른쪽 고른 사람.
    ///   우편함 · 차단·신고(OnlineSeasonScreen.Mail.cs).
    /// 자동 매치가 잡히면 "join:코드", 관전을 누르면 "watch:코드"를 결과로 닫는다(온라인 방 화면이 그 방으로 들어간다).
    /// </summary>
    public sealed partial class OnlineSeasonScreen : ScreenBase
    {
        const float X0 = 48f, TabY = 96f, BodyY = 168f, BodyW = 1824f, BodyH = 800f, P = 28f;
        const int HallRows = 6;
        /// <summary>후계 점수의 두 부분(E, P)의 만점(docs/online.md 6.3절).</summary>
        const float HeirPartMax = 500f;
        static readonly string[] LeagueArt = { "sprout", "beast", "heir" };

        OnlineService _svc;
        OnlineRules _rules;
        long _myId;
        UiLabel _status, _seasonLine;
        readonly RectTransform[] _tabRoots = new RectTransform[4];
        int _tab;
        RectTransform _mailBadge;
        UiLabel _mailBadgeText;

        // 시즌 탭
        readonly UImage[] _leagueCards = new UImage[3], _leagueEmblems = new UImage[3];
        readonly UiLabel[] _leagueRanges = new UiLabel[3], _limitValues = new UiLabel[4];
        UiLabel _leagueName, _leagueReward, _ilValue, _optNote;
        UImage _ilFill, _ilYou, _barE, _barP;
        RectTransform _heirHas;
        UiLabel _heirTotal, _heirRank, _heirNone, _heirE, _heirP, _duelValue, _duelSub, _waveValue, _waveSub, _play, _titles;
        UiButton _optUp, _queueJoin, _queueLeave, _watch;
        UiLabel _queueLabel;
        UInputField _watchCode;
        SeasonInfo _info;
        bool _waiting;
        sealed class HallRowView { public RectTransform Root; public UImage Mark; public UiLabel Name, Sub; }
        readonly List<HallRowView> _hallRows = new List<HallRowView>();
        RectTransform _hallEmpty;

        public override ScreenId Id => ScreenId.OnlineSeason;
        protected override bool HasFrame => false;

        protected override void BuildContent(RectTransform content)
        {
            _rules = OnlineRules.Load(Ctx != null ? Ctx.Content : null);
            OnlineUi.Scene(Ctx, content, "S-2506", "tower_wall", 0.9f, "bg_records_hall");
            OnlineUi.HeaderBand(Ctx, content, "I-F1", "season", T(SeasonKeys.Title), out var band);
            _seasonLine = OnlineUi.IconText(Ctx, band, "I-F2", "hourglass", string.Empty, 248f, 0f, 1360f, OnlineUi.Band);
            UiKit.Button(Ctx, band, T(OnlineKeys.Leave), UiScale.RefWidth - OnlineUi.Edge - 176f, 16f, 176f, 48f, () => Close(), UiButtonStyle.Medium, Focus, null, UiFontId.F16, OnlineUi.Sprite(Ctx, "I-F2", "back"));

            var names = new string[4];
            for (int i = 0; i < 4; i++) names[i] = T(SeasonKeys.Tab + i);
            Tabs = UiKit.Tabs(Ctx, content, names, X0, TabY, 248f, 56f, ShowTab, 0, false, 8f, Focus);
            string[] icons = { "season", "ranking", "mail", "friends" };
            for (int i = 0; i < 4; i++)
            {
                OnlineUi.Img(Ctx, Tabs.Buttons[i].ContentRoot, i == 3 ? "I-F3" : "I-F1", i == 3 ? "blocked" : icons[i], 20f, 12f, 32f, 32f);
                _tabRoots[i] = UiKit.Node(content, "Tab" + i, X0, BodyY, BodyW, BodyH);
            }
            // 안 받은 우편 수(탭 오른쪽 위)
            _mailBadge = UiKit.Rect(Tabs.Buttons[2].ContentRoot, 200f, 14f, 36f, 28f, UiTheme.Amber, false, "MailBadge").rectTransform;
            _mailBadgeText = UiKit.Label(Ctx, _mailBadge, string.Empty, UiFontId.F16, 0f, 0f, 36f, 28f, UiTheme.Ink, TextAnchor.MiddleCenter);

            BuildSeason(_tabRoots[0]);
            BuildBoard(_tabRoots[1]);
            BuildMail(_tabRoots[2]);
            BuildSafety(_tabRoots[3]);
            _status = UiKit.Label(Ctx, content, string.Empty, UiFontId.F24, X0, 984f, BodyW, 40f, UiTheme.Amber);
            UiKit.DropShadow(_status);
        }

        RectTransform Board(RectTransform parent, float x, float y, float w, float h)
        {
            var p = UiKit.Panel(Ctx, parent, UiPanelKind.Board, x, y, w, h).rectTransform;
            UiKit.Bevel(p);
            return p;
        }

        void BuildSeason(RectTransform root)
        {
            BuildLeagueCard(root);
            BuildScores(root, 552f, 752f);
            BuildHall(root, 1328f, 496f);
        }

        void BuildLeagueCard(RectTransform root)
        {
            const float W = 528f, In = 40f, IW = W - 2f * In;
            var card = UiKit.Node(root, "LeagueCard", 0f, 0f, W, 640f);
            for (int i = 0; i < 3; i++)
            {
                _leagueCards[i] = OnlineUi.Img(Ctx, card, "S-2501", "league_card_" + LeagueArt[i], 0f, 0f, W, 640f);
                _leagueEmblems[i] = OnlineUi.Img(Ctx, card, "I-L3", "league_" + LeagueArt[i], (W - 128f) * 0.5f, 28f, 128f, 128f);
            }
            _leagueName = UiKit.Label(Ctx, card, string.Empty, UiFontId.F48, 0f, 156f, W, 56f, UiTheme.Chalk, TextAnchor.MiddleCenter);
            UiKit.DropShadow(_leagueName);
            _leagueReward = UiKit.Label(Ctx, card, string.Empty, UiFontId.F16, 0f, 212f, W, 24f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            UiKit.Divider(Ctx, card, In, 244f, IW);

            OnlineUi.IconText(Ctx, card, "I-S5", "item_level", F(SeasonKeys.CardIl, "d", _rules.IlWindowDays), In, 256f, IW - 110f, 32f, UiFontId.F16, UiTheme.SlateBlue);
            _ilValue = UiKit.Label(Ctx, card, string.Empty, UiFontId.F32, In + IW - 110f, 252f, 110f, 40f, UiTheme.Chalk, TextAnchor.MiddleRight);
            // 막대: 리그마다 같은 너비의 세 구간(경계 = LeagueMaxIl)
            OnlineUi.Nine(Ctx, card, "S-2502", "item_level_rail", In, 332f, IW, 32f, null, UiTheme.WoodDark);
            _ilFill = OnlineUi.Nine(Ctx, card, "S-2502", "item_level_fill", In, 332f, 1f, 32f, null, UiTheme.Chalk);
            for (int i = 1; i < 3; i++) OnlineUi.Img(Ctx, card, "S-2502", "item_level_tick", In + IW * i / 3f - 4f, 324f, 8f, 48f);
            _ilYou = OnlineUi.Img(Ctx, card, "S-2502", "item_level_you", In, 298f, 24f, 32f);
            for (int i = 0; i < 3; i++)
            {
                float rx = In + IW * i / 3f;
                int bound = i < 2 ? _rules.LeagueMaxIl[i] : _rules.LeagueMaxIl[1] + 1;
                _leagueRanges[i] = UiKit.Label(Ctx, card, F(SeasonKeys.CardRange + i, "league", T(SeasonKeys.League + i), "il", bound), UiFontId.F16, rx, 376f, IW / 3f, 24f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            }
            UiKit.Divider(Ctx, card, In, 412f, IW);

            UiKit.Label(Ctx, card, T(SeasonKeys.CardLimits), UiFontId.F16, In, 424f, IW, 24f, UiTheme.SlateBlue);
            float cw = (IW - 16f) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                var cell = UiKit.Panel(Ctx, card, UiPanelKind.Recess, In + (i % 2) * (cw + 16f), 456f + (i / 2) * 76f, cw, 64f).rectTransform;
                UiKit.Label(Ctx, cell, T(SeasonKeys.CardLimit + i), UiFontId.F16, 16f, 0f, 100f, 64f, UiTheme.SlateBlue);
                _limitValues[i] = UiKit.Label(Ctx, cell, string.Empty, UiFontId.F24, 90f, 0f, cw - 106f, 64f, UiTheme.Chalk, TextAnchor.MiddleRight);
            }

            var foot = Board(root, 0f, 656f, W, 144f);
            _optUp = UiKit.Button(Ctx, foot, T(SeasonKeys.OptUp), P, 24f, W - 2f * P, 56f, OnOptUp, UiButtonStyle.Caution, Focus, null, UiFontId.F24);
            _optNote = UiKit.Label(Ctx, foot, string.Empty, UiFontId.F16, P, 92f, W - 2f * P, 28f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
        }

        void BuildScores(RectTransform root, float x, float w)
        {
            var heir = Board(root, x, 0f, w, 296f);
            UiKit.SectionHeader(Ctx, heir, T(SeasonKeys.SecHeir), 20f, 16f, w - 40f);
            _heirHas = UiKit.Node(heir, "Heir", 0f, 0f, w, 296f);
            _heirTotal = UiKit.Label(Ctx, _heirHas, string.Empty, UiFontId.F64, P, 72f, 320f, 80f, UiTheme.Gold);
            UiKit.DropShadow(_heirTotal);
            _heirRank = UiKit.Label(Ctx, _heirHas, string.Empty, UiFontId.F32, w - P - 380f, 72f, 380f, 80f, UiTheme.Chalk, TextAnchor.MiddleRight);
            _barE = HeirBar(_heirHas, T(SeasonKeys.HeirE), "heir_score_expedition", 176f, w, out _heirE);
            _barP = HeirBar(_heirHas, T(SeasonKeys.HeirP), "heir_score_pvp", 228f, w, out _heirP);
            _heirNone = UiKit.Label(Ctx, heir, T(SeasonKeys.HeirNone), UiFontId.F24, P, 72f, w - 2f * P, 208f, UiTheme.SlateBlue, TextAnchor.MiddleCenter, wrap: true);

            float tw = (w - 16f) * 0.5f;
            Tile(root, x, 312f, tw, "duel", T(SeasonKeys.SecDuel), out _duelValue, out _duelSub);
            Tile(root, x + tw + 16f, 312f, tw, "expedition", T(SeasonKeys.SecWave), out _waveValue, out _waveSub);

            var strip = Board(root, x, 480f, w, 56f);
            _play = OnlineUi.IconText(Ctx, strip, "I-F2", "clock", string.Empty, 20f, 0f, 320f, 56f, UiFontId.F16);
            _titles = UiKit.Label(Ctx, strip, string.Empty, UiFontId.F16, 350f, 0f, w - 350f - 20f, 56f, UiTheme.Gold, TextAnchor.MiddleRight);

            var q = Board(root, x, 552f, tw, 248f);
            UiKit.SectionHeader(Ctx, q, T(SeasonKeys.SecQueue), 16f, 14f, tw - 32f);
            _queueLabel = UiKit.Label(Ctx, q, string.Empty, UiFontId.F16, 20f, 64f, tw - 40f, 96f, UiTheme.SlateBlue, TextAnchor.UpperLeft, wrap: true);
            _queueJoin = UiKit.Button(Ctx, q, T(SeasonKeys.QueueJoin), 20f, 168f, tw - 40f, 60f, OnQueueJoin, UiButtonStyle.Primary, Focus);
            _queueLeave = UiKit.Button(Ctx, q, T(SeasonKeys.QueueLeave), 20f, 168f, tw - 40f, 60f, OnQueueLeave, UiButtonStyle.Medium, Focus);

            var v = Board(root, x + tw + 16f, 552f, tw, 248f);
            UiKit.SectionHeader(Ctx, v, T(SeasonKeys.SecWatch), 16f, 14f, tw - 32f);
            UiKit.Label(Ctx, v, T(SeasonKeys.WatchNote), UiFontId.F16, 20f, 64f, tw - 40f, 56f, UiTheme.SlateBlue, TextAnchor.UpperLeft, wrap: true);
            _watchCode = OnlineUi.Field(Ctx, Focus, v, null, T(SeasonKeys.WatchHint), 20f, 120f, tw - 40f, RoomServer.CodeLength + 2);
            _watch = UiKit.Button(Ctx, v, T(SeasonKeys.Watch), 20f, 180f, tw - 40f, 48f, OnWatch, UiButtonStyle.Medium, Focus, null, UiFontId.F24, OnlineUi.Sprite(Ctx, "I-F2", "spectate"));
        }

        UImage HeirBar(RectTransform parent, string name, string fill, float y, float w, out UiLabel value)
        {
            UiKit.Label(Ctx, parent, name, UiFontId.F24, P, y, 96f, 40f, UiTheme.Chalk);
            OnlineUi.Nine(Ctx, parent, "S-2406", "heir_score_rail", P + 108f, y + 8f, w - 2f * P - 248f, 24f, null, UiTheme.WoodDark);
            value = UiKit.Label(Ctx, parent, string.Empty, UiFontId.F24, w - P - 130f, y, 130f, 40f, UiTheme.Chalk, TextAnchor.MiddleRight);
            return OnlineUi.Nine(Ctx, parent, "S-2406", fill, P + 108f, y + 8f, 1f, 24f, null, UiTheme.Chalk);
        }

        /// <summary>막대 채움. 0이면 감추고, 9조각 모서리가 겹치지 않게 최소 너비를 둔다.</summary>
        static void SetBar(UImage fill, float full, float k)
        {
            k = Mathf.Clamp01(k);
            fill.gameObject.SetActive(k > 0f);
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(16f, Mathf.Round(full * k)), fill.rectTransform.sizeDelta.y);
        }

        void Tile(RectTransform root, float x, float y, float w, string icon, string name, out UiLabel value, out UiLabel sub)
        {
            var p = Board(root, x, y, w, 152f);
            OnlineUi.IconText(Ctx, p, "I-F1", icon, name, 20f, 12f, w - 40f, 36f, UiFontId.F16, UiTheme.SlateBlue, 32f);
            value = UiKit.Label(Ctx, p, string.Empty, UiFontId.F48, 20f, 48f, w - 40f, 60f, UiTheme.Chalk);
            sub = UiKit.Label(Ctx, p, string.Empty, UiFontId.F16, 20f, 112f, w - 40f, 24f, UiTheme.SlateBlue);
        }

        void BuildHall(RectTransform root, float x, float w)
        {
            var tablet = OnlineUi.OnlineImg(root, "frame_tablet", x, 0f, w, 800f);
            var panel = (tablet ?? UiKit.Panel(Ctx, root, UiPanelKind.Board, x, 0f, w, 800f)).rectTransform;
            UiKit.TextPlate(panel, 112f, 112f, w - 224f, 44f, "HallPlate");
            UiKit.Label(Ctx, panel, T(SeasonKeys.HallHead), UiFontId.F24, 112f, 112f, w - 224f, 44f, UiTheme.Gold, TextAnchor.MiddleCenter);
            float rw = w - 104f;
            for (int i = 0; i < HallRows; i++)
            {
                var r = new HallRowView { Root = UiKit.Node(panel, "Hall" + i, 52f, 172f + i * 80f, rw, 72f) };
                OnlineUi.Nine(Ctx, r.Root, "S-2505", i == 0 ? "monument_inscription_latest" : "monument_inscription_ordinary", 0f, 0f, rw, 72f, null, UiTheme.WoodDark);
                r.Mark = OnlineUi.Img(Ctx, r.Root, "I-L7", "heir", 18f, 20f, 32f, 32f);
                r.Name = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, 66f, 6f, rw - 82f, 36f, UiTheme.Chalk);
                r.Sub = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F16, 66f, 40f, rw - 82f, 24f, UiTheme.SlateBlue);
                _hallRows.Add(r);
            }
            _hallEmpty = UiKit.Node(panel, "HallEmpty", 0f, 0f, w, 800f);
            OnlineUi.OnlineImg(_hallEmpty, "empty_ranking", (w - 256f) * 0.5f, 220f, 256f, 256f);
            UiKit.TextPlate(_hallEmpty, 52f, 500f, rw, 64f);
            UiKit.Label(Ctx, _hallEmpty, T(SeasonKeys.HallEmpty), UiFontId.F24, 52f, 500f, rw, 64f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ 수명

        public override void OnEnter(ScreenArgs args)
        {
            base.OnEnter(args);
            _status.SetText(string.Empty);
            _waiting = false;
            _boardLeague = -1;
            _page = 0;
            var account = OnlineAccount.Load();
            _myId = account != null ? account.Id : 0;
            _svc?.Dispose();
            _svc = OnlineService.Open(Ctx != null ? Ctx.Content : null);
            if (_svc == null) Say(T(OnlineKeys.ErrorServer), false);
            ShowTab(0);
            Focus.SetCursor(Tabs.Buttons[0], false);
        }

        public override void OnExit()
        {
            _svc?.Dispose();
            _svc = null;
            _waiting = false;
            if (Screens != null) Screens.CaptureKeys = false;
            base.OnExit();
        }

        public override void Tick(float dt)
        {
            if (Screens != null) Screens.CaptureKeys = (_watchCode != null && _watchCode.isFocused) || (_safeName != null && _safeName.isFocused);
            if (!_waiting || _svc == null) return;
            string code = _svc.PollMatch(out bool still);
            if (code != null)
            {
                _waiting = false;
                Close("join:" + code);
                return;
            }
            if (!still)
            {
                _waiting = false;
                Say(T(SeasonKeys.QueueDropped), false);
                RefreshSeason();
            }
        }

        void Say(string text, bool good)
        {
            _status.Text.color = good ? UiTheme.Good : UiTheme.Amber;
            _status.SetText(text ?? string.Empty);
        }

        void ShowTab(int tab)
        {
            _tab = tab;
            Tabs.Select(tab, false);
            for (int i = 0; i < 4; i++) _tabRoots[i].gameObject.SetActive(i == tab);
            // Q/E로 넘겨도 커서가 감춰진 칸이나 앞 탭에 남지 않게 한다.
            var cur = Focus.Current;
            if (cur == null || cur.Rect == null || !cur.Rect.gameObject.activeInHierarchy || cur.Rect.parent == Tabs.Buttons[tab].transform.parent)
                Focus.SetCursor(Tabs.Buttons[tab], false);
            if (tab == 0) RefreshSeason();
            else if (tab == 1) PickBoard(_boardPick);
            else if (tab == 2) RefreshMail();
            else RefreshSafety();
        }

        void SetMailBadge(int n)
        {
            _mailBadge.gameObject.SetActive(n > 0);
            _mailBadgeText.SetText(n.ToString());
        }

        int MyLeague => _info != null ? Mathf.Clamp(_info.League, 0, OnlineRules.LeagueCount - 1) : 0;

        // ------------------------------------------------------------ 시즌 탭

        string TitleText(string id)
        {
            // "title.heir:3" → "제3대 후계자"
            int colon = id != null ? id.IndexOf(':') : -1;
            string n = colon >= 0 ? id.Substring(colon + 1) : string.Empty;
            bool heir = id != null && id.StartsWith("title.heir", StringComparison.Ordinal);
            return F(heir ? SeasonKeys.TitleHeir : SeasonKeys.TitleDisciple, "n", n);
        }

        /// <summary>보유 IL → 막대 위 자리(0~1). 리그마다 한 구간이 같은 너비.</summary>
        float IlPos(int il)
        {
            float a = Mathf.Max(1f, _rules.LeagueMaxIl[0]), b = Mathf.Max(a + 1f, _rules.LeagueMaxIl[1]);
            float seg = il <= a ? il / a : il <= b ? 1f + (il - a) / (b - a) : 2f + (il - b) / (b - a);
            return Mathf.Clamp01(seg / 3f);
        }

        string Limit(int[] caps, int league) => league < caps.Length ? N(caps[league]) : T(SeasonKeys.CardLimitNone);

        void RefreshSeason()
        {
            _info = _svc != null && !_waiting ? _svc.Season() ?? _info : _info;
            var s = _info;
            bool has = s != null && _svc != null && !_svc.IsGuest;
            string none = T(SeasonKeys.NoValue);
            int l = MyLeague;
            if (s != null)
            {
                long left = Math.Max(0, (s.Phase == 0 ? s.EndTicks : s.SettleUntilTicks) - s.NowTicks);
                long days = left / TimeSpan.TicksPerDay, hours = left % TimeSpan.TicksPerDay / TimeSpan.TicksPerHour;
                _seasonLine.SetText(F(s.Phase == 0 ? SeasonKeys.SeasonLine : SeasonKeys.SettlingLine, "n", s.SeasonId, "d", days, "h", hours));
                _seasonLine.Text.color = s.Phase == 0 ? UiTheme.Chalk : UiTheme.Amber;
            }
            else _seasonLine.SetText(none);

            for (int i = 0; i < 3; i++)
            {
                _leagueCards[i].gameObject.SetActive(i == l);
                _leagueEmblems[i].gameObject.SetActive(i == l);
                _leagueRanges[i].Text.color = i == l ? UiTheme.Chalk : UiTheme.SlateBlue;
            }
            _leagueName.SetText(T(SeasonKeys.League + l));
            _leagueReward.SetText(F(SeasonKeys.CardReward, "coef", _rules.LeagueRewardCoef[l].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
            _limitValues[0].SetText(l < _rules.LeagueStageCap.Length ? F(SeasonKeys.CardStage, "n", _rules.LeagueStageCap[l]) : T(SeasonKeys.CardLimitNone));
            _limitValues[1].SetText(Limit(_rules.LeagueHeroCap, l));
            _limitValues[2].SetText(Limit(_rules.LeagueMutationCap, l));
            _limitValues[3].SetText(Limit(_rules.LeagueExtraSlotCap, l));

            float ilW = 448f, pos = has ? IlPos(s.HoldingIl) : 0f;
            _ilValue.SetText(has ? N(s.HoldingIl) : none);
            SetBar(_ilFill, ilW, pos);
            _ilYou.gameObject.SetActive(has);
            _ilYou.rectTransform.anchoredPosition = new Vector2(Mathf.Round(40f + ilW * pos - 12f), _ilYou.rectTransform.anchoredPosition.y);

            bool ranked = has && s.Rank > 0;
            _heirHas.gameObject.SetActive(ranked);
            _heirNone.gameObject.SetActive(!ranked);
            if (ranked)
            {
                float bw = 752f - 2f * P - 248f;
                _heirTotal.SetText(N(s.Total));
                _heirRank.SetText(F(SeasonKeys.HeirRank, "rank", s.Rank, "n", s.Population));
                SetBar(_barE, bw, s.E / HeirPartMax);
                SetBar(_barP, bw, s.P / HeirPartMax);
                _heirE.SetText(F(SeasonKeys.HeirPart, "n", s.E, "max", (int)HeirPartMax));
                _heirP.SetText(F(SeasonKeys.HeirPart, "n", s.P, "max", (int)HeirPartMax));
            }
            _duelValue.SetText(has ? N(s.Rating[l]) : none);
            _duelSub.SetText(has ? F(SeasonKeys.DuelSub, "w", s.RatedWins[l], "l", s.RatedLosses[l], "games", s.SeasonRanked) : string.Empty);
            _waveValue.SetText(has ? N(s.SeasonScore) : none);
            _waveSub.SetText(has ? F(SeasonKeys.WaveSub, "top", _rules.SeasonTopRuns, "runs", s.SeasonRuns) : string.Empty);
            _play.SetText(has ? F(SeasonKeys.Play, "h", s.PlaySeconds / 3600, "m", s.PlaySeconds % 3600 / 60) : none);

            string titles = string.Empty;
            bool muted = false;
            if (has && s.Titles != null && s.Titles.Count > 0)
            {
                var names = new List<string>();
                foreach (var t in s.Titles) names.Add(TitleText(t));
                titles = string.Join(", ", names.ToArray());
            }
            else if (has && s.ChatMutedSeconds > 0)
            {
                muted = true;
                titles = F(SeasonKeys.Muted, "m", (s.ChatMutedSeconds + 59) / 60);
            }
            _titles.Text.color = muted ? UiTheme.Amber : UiTheme.Gold;
            _titles.SetText(titles);
            SetMailBadge(has ? s.MailCount : 0);

            bool top = has && s.League >= OnlineRules.LeagueTop;
            _optUp.Enabled = has && !_waiting && !s.OptedUp && !top;
            _optNote.SetText(T(top ? SeasonKeys.OptUpTop : has && s.OptedUp ? SeasonKeys.OptUpDone : SeasonKeys.OptUpNote));
            _queueJoin.gameObject.SetActive(!_waiting);
            _queueLeave.gameObject.SetActive(_waiting);
            _queueJoin.Enabled = has;
            _watch.Enabled = _svc != null && !_waiting;
            if (_waiting) _queueLabel.SetText(T(SeasonKeys.QueueWaiting));
            else if (has) _queueLabel.SetText(F(SeasonKeys.QueueCheck + (AccountStore.QueueCheck)s.Queue, "m", (s.QueueWaitSeconds + 59) / 60));
            else _queueLabel.SetText(T(SeasonKeys.QueueCheck + AccountStore.QueueCheck.NoAccount));
            RefreshHall();
        }

        void RefreshHall()
        {
            if (_waiting) return; // 대기 중에는 같은 연결로 다른 것을 묻지 않는다(MatchFound를 놓치지 않게)
            var hall = _svc != null ? _svc.Hall() : null;
            int n = hall != null ? hall.Count : 0;
            _hallEmpty.gameObject.SetActive(n == 0);
            for (int i = 0; i < HallRows; i++)
            {
                var r = _hallRows[i];
                r.Root.gameObject.SetActive(i < n);
                if (i >= n) continue;
                var h = hall[n - 1 - i];
                bool heir = !string.IsNullOrEmpty(h.HeirName);
                r.Mark.gameObject.SetActive(heir);
                r.Name.SetText(heir ? h.HeirName : T(SeasonKeys.HallNone));
                r.Name.Text.color = heir ? (i == 0 ? UiTheme.Gold : UiTheme.Chalk) : UiTheme.SlateBlue;
                r.Sub.SetText(heir ? F(SeasonKeys.HallLine, "n", h.SeasonId, "total", h.Total) : F(SeasonKeys.HallLine + "_none", "n", h.SeasonId));
            }
        }

        /// <summary>위 리그로. 되돌릴 수 없으므로 한 번 묻는다(ui-assets.md 4.25절).</summary>
        void OnOptUp()
        {
            if (_svc == null || _waiting) return;
            Screens?.Confirm(SeasonKeys.OptUpTitle, SeasonKeys.OptUpBody, true, ok => { if (ok) OptUp(); });
        }

        void OptUp()
        {
            if (_svc == null || _waiting) return;
            var r = _svc.OptUpLeague(out _);
            Say(r == null ? T(OnlineKeys.ErrorServer) : T(SeasonKeys.LeagueResult + r.Value), r == AccountStore.LeagueResult.Ok);
            RefreshSeason();
        }

        void OnQueueJoin()
        {
            if (_svc == null || _waiting) return;
            var r = _svc.QueueJoin();
            if (r == null) { Say(T(OnlineKeys.ErrorServer), false); return; }
            _waiting = r.Value.Waiting;
            if (_waiting) Say(string.Empty, true);
            else Say(F(SeasonKeys.QueueCheck + r.Value.Check, "m", (r.Value.WaitSeconds + 59) / 60), false);
            RefreshSeason();
        }

        void OnQueueLeave()
        {
            if (_svc == null || !_waiting) return;
            // 나가기 직전에 잡혔을 수 있다: 먼저 받은 것을 본다.
            string code = _svc.PollMatch(out _);
            if (code != null) { _waiting = false; Close("join:" + code); return; }
            _svc.QueueLeave();
            _waiting = false;
            RefreshSeason();
        }

        void OnWatch()
        {
            if (_waiting) return;
            string code = RoomServer.Normalize(_watchCode.text);
            if (string.IsNullOrEmpty(code) || code.Length != RoomServer.CodeLength) { Say(T(OnlineKeys.ErrorCode), false); return; }
            Close("watch:" + code);
        }
    }
}
