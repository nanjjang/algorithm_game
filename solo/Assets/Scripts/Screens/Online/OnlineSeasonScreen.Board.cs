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
    /// <summary>시즌 화면의 순위표 탭(docs/ui-assets.md 4.25절 "순위표"). 왼쪽 종류 · 가운데 10줄씩 쪽 넘김 + 고정된 내 줄 · 오른쪽 고른 사람.</summary>
    public sealed partial class OnlineSeasonScreen
    {
        const int PageRows = 10;
        const float NavW = 288f, ListX = 304f, ListW = 1096f, SideX = 1416f, SideW = 408f, RowH = 56f, RowW = ListW - 40f;

        static readonly BoardKind[] Kinds =
        {
            BoardKind.SeasonOverall, BoardKind.Weekly, BoardKind.WeeklyLow, BoardKind.AllTime, BoardKind.Friends, BoardKind.RankedLeague, BoardKind.Heir,
            BoardKind.Character, BoardKind.Character, BoardKind.Character, BoardKind.Character, BoardKind.Character,
        };

        /// <summary>순위 줄 하나(목록 줄과 내 줄이 같이 쓴다).</summary>
        sealed class RankRow
        {
            public RectTransform Root;
            public UiButton Button;
            public UImage BgTop, BgYou, Face, League;
            public readonly UImage[] Medals = new UImage[3];
            public UiLabel No, Name;
            public readonly UiLabel[] Cells = new UiLabel[3];
        }

        readonly List<UiButton> _boardButtons = new List<UiButton>();
        readonly List<RankRow> _rankRows = new List<RankRow>();
        readonly UiLabel[] _colHeads = new UiLabel[3];
        readonly UiButton[] _leagueButtons = new UiButton[3];
        RankRow _mine;
        UiLabel _boardTitle, _boardEmpty, _mineNone, _pageLabel;
        RectTransform _boardEmptyRoot, _leagueRoot;
        UiButton _prev, _next, _goMine;
        int _boardPick, _boardLeague = -1, _page, _pick;
        List<BoardRow> _board = new List<BoardRow>();

        // 고른 사람
        RectTransform _side;
        UImage _sideArt;
        readonly UImage[] _sideEmblems = new UImage[3];
        UiLabel _sideRank, _sideName, _sideLeague, _sideChar, _sideScore;
        readonly UiLabel[] _sideHeads = new UiLabel[3], _sideCells = new UiLabel[3];

        void BuildBoard(RectTransform root)
        {
            var nav = Board(root, 0f, 0f, NavW, BodyH);
            float y = 16f;
            for (int i = 0; i < Kinds.Length; i++)
            {
                int k = i;
                if (i == 0 || i == 5 || i == 7)
                {
                    if (i > 0) y += 12f;
                    UiKit.Label(Ctx, nav, T(SeasonKeys.Group + (i == 0 ? 0 : i == 5 ? 1 : 2)), UiFontId.F16, 20f, y, NavW - 40f, 28f, UiTheme.SlateBlue);
                    y += 34f;
                }
                if (i < 7)
                {
                    _boardButtons.Add(UiKit.Button(Ctx, nav, T(SeasonKeys.Board + Kinds[i]), 16f, y, NavW - 32f, 56f, () => ChooseBoard(k), UiButtonStyle.TabVertical, Focus));
                    y += 62f;
                }
                else
                {
                    // 캐릭터 다섯: 얼굴 칸 3 + 2
                    int c = i - 7;
                    var b = UiKit.Button(Ctx, nav, null, 16f + c % 3 * 88f, y + c / 3 * 88f, 80f, 80f, () => ChooseBoard(k), UiButtonStyle.Small, Focus);
                    UiKit.Image(b.ContentRoot, OnlineUi.Portrait(Ctx, CharId(c + 1)), 8f, 8f, 64f, 64f, Color.white, false);
                    string name = T(CharId(c + 1));
                    UiKit.AttachTooltip(b.gameObject, () => name);
                    _boardButtons.Add(b);
                }
            }

            var panel = Board(root, ListX, 0f, ListW, BodyH);
            _boardTitle = UiKit.Label(Ctx, panel, string.Empty, UiFontId.F32, 28f, 12f, 480f, 48f, UiTheme.Chalk);
            UiKit.DropShadow(_boardTitle);
            _leagueRoot = UiKit.Node(panel, "Leagues", ListW - 20f - 3f * 148f, 14f, 3f * 148f, 44f);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _leagueButtons[i] = UiKit.Button(Ctx, _leagueRoot, T(SeasonKeys.League + i), i * 148f + 8f, 0f, 140f, 44f, () => PickLeague(k), UiButtonStyle.Tab, Focus, null, UiFontId.F16, OnlineUi.Sprite(Ctx, "I-L1", "league_" + LeagueArt[i]));
            }
            UiKit.Label(Ctx, panel, T(SeasonKeys.Col + "rank"), UiFontId.F16, 20f, 66f, 72f, 28f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            UiKit.Label(Ctx, panel, T(SeasonKeys.Col + "name"), UiFontId.F16, 20f + 152f, 66f, 200f, 28f, UiTheme.SlateBlue);
            for (int i = 0; i < 3; i++) _colHeads[i] = UiKit.Label(Ctx, panel, string.Empty, UiFontId.F16, 20f + CellX(i), 66f, CellW(i), 28f, UiTheme.SlateBlue, TextAnchor.MiddleRight);
            UiKit.Divider(Ctx, panel, 20f, 94f, RowW);
            for (int i = 0; i < PageRows; i++)
            {
                int k = i;
                var r = BuildRow(panel, "Rank" + i, 20f, 104f + i * (RowH + 3f), i % 2 == 1);
                r.Button = UiKit.Button(Ctx, r.Root, null, 0f, 0f, RowW, RowH, () => PickRow(k), UiButtonStyle.Plain, Focus, null, UiFontId.F16);
                _rankRows.Add(r);
            }
            _boardEmptyRoot = UiKit.Node(panel, "Empty", 0f, 0f, ListW, BodyH);
            OnlineUi.OnlineImg(_boardEmptyRoot, "empty_ranking", (ListW - 256f) * 0.5f, 200f, 256f, 256f);
            _boardEmpty = UiKit.Label(Ctx, _boardEmptyRoot, string.Empty, UiFontId.F24, 40f, 476f, ListW - 80f, 48f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);

            // 아래 띠: 내 줄(항상 고정)과 쪽 넘김
            _mine = BuildRow(panel, "Mine", 20f, 0f, false);
            UiKit.Place(_mine.Root, 20f, 728f, 740f, RowH);
            _mineNone = UiKit.Label(Ctx, panel, T(SeasonKeys.BoardMineNone), UiFontId.F24, 36f, 728f, 700f, RowH, UiTheme.SlateBlue);
            _goMine = UiKit.Button(Ctx, panel, T(SeasonKeys.BoardGoMine), ListW - 20f - 296f, 732f, 140f, 48f, GoMine, UiButtonStyle.Small, Focus, null, UiFontId.F16);
            _prev = UiKit.IconButton(Ctx, panel, OnlineUi.Sprite(Ctx, "K-38", "page"), ListW - 20f - 148f, 732f, 44f, 48f, () => Turn(-1), UiButtonStyle.Small, Focus);
            _pageLabel = UiKit.Label(Ctx, panel, string.Empty, UiFontId.F16, ListW - 20f - 104f, 732f, 60f, 48f, UiTheme.Chalk, TextAnchor.MiddleCenter);
            _next = UiKit.IconButton(Ctx, panel, OnlineUi.Sprite(Ctx, "K-38", "page"), ListW - 20f - 44f, 732f, 44f, 48f, () => Turn(1), UiButtonStyle.Small, Focus);
            if (_next.Icon != null) _next.Icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // K-38은 왼쪽 화살표

            BuildSide(root);
        }

        static string CharId(int n) => "char." + n;
        // 숫자 칸 셋(오른쪽 맞춤)
        static float CellW(int i) => i == 0 ? 200f : 140f;
        static float CellX(int i) => i == 0 ? 540f : i == 1 ? 752f : 900f;

        RankRow BuildRow(RectTransform parent, string name, float x, float y, bool alt)
        {
            var r = new RankRow { Root = UiKit.Node(parent, name, x, y, RowW, RowH) };
            bool mine = name == "Mine";
            float w = mine ? 740f : RowW;
            OnlineUi.Nine(Ctx, r.Root, "S-2503", alt ? "leaderboard_row_alternate" : "leaderboard_row", 0f, 0f, w, RowH, null, alt ? UiTheme.WoodDark : UiTheme.Wood);
            r.BgTop = OnlineUi.Nine(Ctx, r.Root, "S-2503", "leaderboard_row_top_three", 0f, 0f, w, RowH, null, UiTheme.Wood);
            r.BgYou = OnlineUi.Nine(Ctx, r.Root, "S-2503", "leaderboard_row_you", 0f, 0f, w, RowH, null, UiTheme.WoodLight);
            for (int i = 0; i < 3; i++) r.Medals[i] = OnlineUi.Img(Ctx, r.Root, "I-L8", "place_" + (i + 1), 22f, 12f, 32f, 32f);
            r.No = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, 4f, 0f, 68f, RowH, UiTheme.Chalk, TextAnchor.MiddleCenter);
            r.Face = UiKit.Image(r.Root, null, 88f, 4f, 48f, 48f, Color.white, false);
            r.League = OnlineUi.Img(Ctx, r.Root, "I-L2", "league_" + LeagueArt[0], 88f, 4f, 48f, 48f);
            r.Name = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, 152f, 0f, 372f, RowH, UiTheme.Chalk);
            for (int i = 0; i < 3; i++)
                r.Cells[i] = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, CellX(i), 0f, CellW(i), RowH, i == 0 ? UiTheme.Chalk : UiTheme.SlateBlue, TextAnchor.MiddleRight);
            return r;
        }

        void BuildSide(RectTransform root)
        {
            var panel = Board(root, SideX, 0f, SideW, BodyH);
            _side = panel;
            float cx = (SideW - 192f) * 0.5f;
            UiKit.Panel(Ctx, _side, UiPanelKind.Recess, 28f, 28f, SideW - 56f, 248f);
            _sideArt = UiKit.Image(_side, null, cx, 56f, 192f, 192f, Color.white, false);
            for (int i = 0; i < 3; i++) _sideEmblems[i] = OnlineUi.Img(Ctx, _side, "I-L3", "league_" + LeagueArt[i], (SideW - 128f) * 0.5f, 88f, 128f, 128f);
            _sideRank = UiKit.Label(Ctx, _side, string.Empty, UiFontId.F32, 44f, 36f, 140f, 44f, UiTheme.Gold);
            UiKit.DropShadow(_sideRank);
            _sideName = UiKit.Label(Ctx, _side, string.Empty, UiFontId.F32, 28f, 292f, SideW - 56f, 44f, UiTheme.Chalk, TextAnchor.MiddleCenter);
            _sideLeague = UiKit.Label(Ctx, _side, string.Empty, UiFontId.F16, 28f, 338f, SideW - 56f, 24f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            UiKit.AccentRule(_side, 28f, 378f, SideW - 56f);
            _sideScore = UiKit.Label(Ctx, _side, string.Empty, UiFontId.F48, 28f, 396f, SideW - 56f, 64f, UiTheme.Chalk, TextAnchor.MiddleCenter);
            for (int i = 0; i < 2; i++)
            {
                var cell = UiKit.Panel(Ctx, _side, UiPanelKind.Recess, 28f, 484f + i * 76f, SideW - 56f, 64f).rectTransform;
                _sideHeads[i] = UiKit.Label(Ctx, cell, string.Empty, UiFontId.F16, 20f, 0f, 150f, 64f, UiTheme.SlateBlue);
                _sideCells[i] = UiKit.Label(Ctx, cell, string.Empty, UiFontId.F24, 160f, 0f, SideW - 56f - 180f, 64f, UiTheme.Chalk, TextAnchor.MiddleRight);
            }
            var who = UiKit.Panel(Ctx, _side, UiPanelKind.Recess, 28f, 484f + 2f * 76f, SideW - 56f, 64f).rectTransform;
            _sideHeads[2] = UiKit.Label(Ctx, who, T(SeasonKeys.Col + "char"), UiFontId.F16, 20f, 0f, 150f, 64f, UiTheme.SlateBlue);
            _sideChar = UiKit.Label(Ctx, who, string.Empty, UiFontId.F24, 160f, 0f, SideW - 56f - 180f, 64f, UiTheme.Chalk, TextAnchor.MiddleRight);
        }

        static bool ByLeague(BoardKind k) => k == BoardKind.RankedLeague || k == BoardKind.Heir;

        void PickLeague(int league) { _boardLeague = league; ChooseBoard(_boardPick); }

        void ChooseBoard(int pick) { _page = 0; PickBoard(pick); }

        void PickBoard(int pick)
        {
            if (pick != _boardPick) _page = 0;
            _boardPick = pick;
            var kind = Kinds[pick];
            if (_info == null && _svc != null && !_waiting) _info = _svc.Season();
            int league = _boardLeague >= 0 ? _boardLeague : MyLeague;
            int arg = kind == BoardKind.Character ? pick - 6 : ByLeague(kind) ? league : 0;
            for (int i = 0; i < _boardButtons.Count; i++) { _boardButtons[i].On = i == pick; }
            _leagueRoot.gameObject.SetActive(ByLeague(kind));
            for (int i = 0; i < 3; i++) _leagueButtons[i].On = i == league;
            _boardTitle.SetText(kind == BoardKind.Character ? T(CharId(arg)) : T(SeasonKeys.Board + kind));
            string[] cols = Columns(kind);
            for (int i = 0; i < 3; i++) _colHeads[i].SetText(T(SeasonKeys.Col + cols[i]));
            for (int i = 0; i < 2; i++) _sideHeads[i].SetText(T(SeasonKeys.Col + cols[i + 1]));
            _board = (_svc != null && !_waiting ? _svc.Board(kind, arg) : null) ?? new List<BoardRow>();
            _boardEmpty.SetText(T(_waiting ? SeasonKeys.BoardWaiting : SeasonKeys.BoardEmpty));
            _pick = 0;
            ShowPage();
        }

        static string[] Columns(BoardKind k)
            => k == BoardKind.RankedLeague ? new[] { "score", "win", "loss" }
             : k == BoardKind.Heir ? new[] { "score", "runs", "games" }
             : new[] { "score", "wave", "stage" };

        string Cell(BoardRow b, int i)
        {
            var kind = Kinds[_boardPick];
            if (i == 0) return N(b.Score);
            if (kind == BoardKind.RankedLeague) return N(i == 1 ? b.Wave : b.Stage);
            if (kind == BoardKind.Heir) return N(i == 1 ? b.Stage : b.Wave);
            return i == 1 ? N(b.Wave) : F(SeasonKeys.ColStage, "n", b.Stage);
        }

        int MyIndex()
        {
            if (_myId == 0) return -1;
            for (int i = 0; i < _board.Count; i++) if (_board[i].AccountId == _myId) return i;
            return -1;
        }

        int Pages => Mathf.Max(1, (_board.Count + PageRows - 1) / PageRows);

        void Turn(int d)
        {
            _page = Mathf.Clamp(_page + d, 0, Pages - 1);
            _pick = _page * PageRows;
            ShowPage();
        }

        void GoMine()
        {
            int i = MyIndex();
            if (i < 0) return;
            _page = i / PageRows;
            _pick = i;
            ShowPage();
        }

        void PickRow(int k)
        {
            int i = _page * PageRows + k;
            if (i >= _board.Count) return;
            _pick = i;
            ShowPage();
        }

        void FillRow(RankRow r, BoardRow b, bool mine)
        {
            bool top = b.Rank >= 1 && b.Rank <= 3;
            r.BgTop.gameObject.SetActive(top && !mine);
            r.BgYou.gameObject.SetActive(mine);
            for (int i = 0; i < 3; i++) r.Medals[i].gameObject.SetActive(b.Rank == i + 1);
            r.No.SetText(top ? string.Empty : N(b.Rank));
            var face = b.Character >= 1 && b.Character <= 5 ? OnlineUi.Portrait(Ctx, CharId(b.Character)) : null;
            r.Face.sprite = face;
            r.Face.gameObject.SetActive(face != null);
            r.League.sprite = OnlineUi.Sprite(Ctx, "I-L2", "league_" + LeagueArt[Mathf.Clamp(b.League, 0, 2)]) ?? r.League.sprite;
            r.League.gameObject.SetActive(face == null);
            r.Name.SetText(b.Name);
            r.Name.Text.color = mine ? UiTheme.SelectYellow : UiTheme.Chalk;
            for (int i = 0; i < 3; i++) r.Cells[i].SetText(Cell(b, i));
            r.Cells[0].Text.color = b.Rank == 1 ? UiTheme.Gold : UiTheme.Chalk;
        }

        void ShowPage()
        {
            int n = _board.Count, at = _page * PageRows, me = MyIndex();
            _boardEmptyRoot.gameObject.SetActive(n == 0);
            for (int i = 0; i < PageRows; i++)
            {
                bool on = at + i < n;
                _rankRows[i].Root.gameObject.SetActive(on);
                if (!on) continue;
                FillRow(_rankRows[i], _board[at + i], at + i == me);
                _rankRows[i].Button.Picked = at + i == _pick;
            }
            _mine.Root.gameObject.SetActive(me >= 0);
            _mineNone.gameObject.SetActive(me < 0 && n > 0);
            if (me >= 0)
            {
                FillRow(_mine, _board[me], true);
                // 고정된 내 줄은 좁다: 순위·이름·점수만
                _mine.Cells[1].SetText(string.Empty);
                _mine.Cells[2].SetText(string.Empty);
                UiKit.Place(_mine.Cells[0].GetComponent<RectTransform>(), 516f, 0f, 200f, RowH);
            }
            _goMine.gameObject.SetActive(n > 0);
            _prev.gameObject.SetActive(n > 0);
            _next.gameObject.SetActive(n > 0);
            _pageLabel.gameObject.SetActive(n > 0);
            _goMine.Enabled = me >= 0;
            _prev.Enabled = _page > 0;
            _next.Enabled = _page < Pages - 1;
            _pageLabel.SetText(F(SeasonKeys.BoardPage, "n", _page + 1, "max", Pages));
            ShowSide(_pick < n ? _board[_pick] : null);
        }

        void ShowSide(BoardRow b)
        {
            _side.gameObject.SetActive(b != null);
            if (b == null) return;
            bool hero = b.Character >= 1 && b.Character <= 5;
            var art = hero ? OnlineUi.CharacterArt(Ctx, CharId(b.Character)) : null;
            _sideArt.sprite = art;
            _sideArt.gameObject.SetActive(art != null);
            int l = Mathf.Clamp(b.League, 0, 2);
            for (int i = 0; i < 3; i++) _sideEmblems[i].gameObject.SetActive(art == null && i == l);
            _sideRank.SetText(F(SeasonKeys.BoardRank, "n", b.Rank));
            _sideRank.Text.color = b.Rank <= 3 ? UiTheme.Gold : UiTheme.Chalk;
            _sideName.SetText(b.Name);
            _sideLeague.SetText(T(SeasonKeys.League + l));
            _sideScore.SetText(N(b.Score));
            for (int i = 0; i < 2; i++) _sideCells[i].SetText(Cell(b, i + 1));
            _sideChar.SetText(hero ? T(CharId(b.Character)) : string.Empty);
            _sideHeads[2].transform.parent.gameObject.SetActive(hero);
        }
    }
}
