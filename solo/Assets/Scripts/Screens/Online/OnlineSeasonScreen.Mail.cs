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
    /// <summary>시즌 화면의 우편함 탭과 차단·신고 탭(docs/ui-assets.md 4.24절).</summary>
    public sealed partial class OnlineSeasonScreen
    {
        const int MailRows = 8, MailChips = 4, SumRows = 7, BlockRows = 9;

        sealed class MailChip { public RectTransform Root; public UImage Icon; public UiLabel Text; }
        sealed class MailRow
        {
            public RectTransform Root;
            public UiLabel Text, Left;
            public readonly MailChip[] Chips = new MailChip[MailChips];
        }
        readonly List<MailRow> _mailRows = new List<MailRow>();
        readonly List<MailChip> _sumRows = new List<MailChip>();
        UiLabel _mailHead, _mailMore;
        RectTransform _mailEmpty;
        UiButton _claimAll;
        List<MailItem> _mail = new List<MailItem>();

        sealed class BlockRow { public RectTransform Root; public UiLabel Name; }
        readonly List<BlockRow> _blockRows = new List<BlockRow>();
        UInputField _safeName;
        UiLabel _blockedHead;
        RectTransform _blockedEmpty;
        List<FriendInfo> _blocked = new List<FriendInfo>();

        MailChip Chip(RectTransform parent, float x, float y, float w, float h, float icon)
        {
            var c = new MailChip { Root = UiKit.Node(parent, "Chip", x, y, w, h) };
            c.Icon = UiKit.Image(c.Root, null, 0f, (h - icon) * 0.5f, icon, icon, Color.white, false);
            c.Text = UiKit.Label(Ctx, c.Root, string.Empty, UiFontId.F24, icon + 10f, 0f, w - icon - 10f, h, UiTheme.Chalk);
            return c;
        }

        void SetChip(MailChip c, string id, long n, bool named)
        {
            bool gold = id == null;
            c.Icon.sprite = gold ? OnlineUi.Sprite(Ctx, "I-C2", "gold") : UiKit.IconSprite(Ctx, id, 32);
            c.Text.SetText(gold ? N(n) : (named ? T(id) + " ×" : "×") + N(n));
            c.Text.Text.color = gold ? UiTheme.Gold : UiTheme.Chalk;
            c.Root.gameObject.SetActive(true);
        }

        void BuildMail(RectTransform root)
        {
            const float W = 1272f, SX = 1296f, SW = 528f;
            var panel = Board(root, 0f, 0f, W, BodyH);
            float inner = W - 2f * P;
            _mailHead = UiKit.SectionHeader(Ctx, panel, string.Empty, P, 20f, inner);
            for (int i = 0; i < MailRows; i++)
            {
                int k = i;
                var r = new MailRow { Root = UiKit.Node(panel, "Mail" + i, P, 76f + i * 84f, inner, 76f) };
                UiKit.Panel(Ctx, r.Root, UiPanelKind.Recess, 0f, 0f, inner, 76f);
                OnlineUi.Img(Ctx, r.Root, "I-F7", "mail_attach", 20f, 22f, 32f, 32f);
                r.Text = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, 68f, 8f, 280f, 36f, UiTheme.Chalk);
                r.Left = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F16, 68f, 44f, 280f, 24f, UiTheme.SlateBlue);
                for (int c = 0; c < MailChips; c++) r.Chips[c] = Chip(r.Root, 356f + c * 172f, 0f, 164f, 76f, 32f);
                UiKit.Button(Ctx, r.Root, T(SeasonKeys.MailClaim), inner - 152f, 14f, 136f, 48f, () => ClaimRow(k), UiButtonStyle.Medium, Focus);
                _mailRows.Add(r);
            }
            _mailMore = UiKit.Label(Ctx, panel, string.Empty, UiFontId.F16, P, 752f, inner, 28f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            _mailEmpty = UiKit.Node(panel, "MailEmpty", 0f, 0f, W, BodyH);
            OnlineUi.Img(Ctx, _mailEmpty, "I-F7", "mail_open", (W - 128f) * 0.5f, 264f, 128f, 128f, null, UiTheme.WithAlpha(Color.white, 0.6f));
            UiKit.Label(Ctx, _mailEmpty, T(SeasonKeys.MailEmpty), UiFontId.F24, 0f, 416f, W, 48f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);

            var side = Board(root, SX, 0f, SW, BodyH);
            UiKit.SectionHeader(Ctx, side, T(SeasonKeys.MailSum), P, 20f, SW - 2f * P);
            for (int i = 0; i < SumRows; i++) _sumRows.Add(Chip(side, P + 12f, 84f + i * 72f, SW - 2f * P - 24f, 64f, 48f));
            UiKit.Label(Ctx, side, F(SeasonKeys.MailKeep, "d", _rules.MailDays), UiFontId.F16, P, 632f, SW - 2f * P, 48f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
            _claimAll = UiKit.Button(Ctx, side, T(SeasonKeys.MailClaimAll), P, 700f, SW - 2f * P, 72f, () => Claim(0), UiButtonStyle.Primary, Focus, null, UiFontId.F32);
        }

        void BuildSafety(RectTransform root)
        {
            const float W = 880f, SX = 904f, SW = 920f;
            var panel = Board(root, 0f, 0f, W, BodyH);
            float inner = W - 2f * P;
            UiKit.SectionHeader(Ctx, panel, T(SeasonKeys.SafeWho), P, 20f, inner);
            _safeName = OnlineUi.Field(Ctx, Focus, panel, null, T(SeasonKeys.SafeNameHint), P, 76f, inner - 216f, AccountStore.NameMax);
            UiKit.Button(Ctx, panel, T(SeasonKeys.SafeBlock), P + inner - 200f, 76f, 200f, 48f, OnBlock, UiButtonStyle.Medium, Focus, null, UiFontId.F24, OnlineUi.Sprite(Ctx, "I-F3", "blocked"));
            UiKit.Label(Ctx, panel, T(SeasonKeys.SafeNote), UiFontId.F16, P, 140f, inner, 56f, UiTheme.SlateBlue, TextAnchor.UpperLeft, wrap: true);
            UiKit.SectionHeader(Ctx, panel, T(SeasonKeys.SafeReportHead), P, 216f, inner);
            UiKit.Label(Ctx, panel, T(SeasonKeys.SafeReportNote), UiFontId.F16, P, 272f, inner, 32f, UiTheme.SlateBlue);
            float bw = (inner - 16f) * 0.5f;
            for (int i = 1; i <= 5; i++)
            {
                int reason = i, c = i - 1;
                UiKit.Button(Ctx, panel, T(SeasonKeys.SafeReport + i), P + c % 2 * (bw + 16f), 320f + c / 2 * 76f, bw, 64f, () => OnReport(reason), UiButtonStyle.Medium, Focus, null, UiFontId.F24, OnlineUi.Sprite(Ctx, "I-F3", "report"));
            }

            var list = Board(root, SX, 0f, SW, BodyH);
            float lin = SW - 2f * P;
            _blockedHead = UiKit.SectionHeader(Ctx, list, string.Empty, P, 20f, lin);
            for (int i = 0; i < BlockRows; i++)
            {
                int k = i;
                var r = new BlockRow { Root = UiKit.Node(list, "Block" + i, P, 76f + i * 76f, lin, 68f) };
                UiKit.Panel(Ctx, r.Root, UiPanelKind.Recess, 0f, 0f, lin, 68f);
                OnlineUi.Img(Ctx, r.Root, "I-F3", "blocked", 20f, 22f, 24f, 24f);
                r.Name = UiKit.Label(Ctx, r.Root, string.Empty, UiFontId.F24, 60f, 0f, lin - 240f, 68f, UiTheme.Chalk);
                UiKit.Button(Ctx, r.Root, T(SeasonKeys.SafeUnblock), lin - 152f, 10f, 136f, 48f, () => Unblock(k), UiButtonStyle.Medium, Focus);
                _blockRows.Add(r);
            }
            _blockedEmpty = UiKit.Node(list, "BlockedEmpty", 0f, 0f, SW, BodyH);
            OnlineUi.Img(Ctx, _blockedEmpty, "I-F3", "blocked", (SW - 96f) * 0.5f, 280f, 96f, 96f, null, UiTheme.WithAlpha(Color.white, 0.5f));
            UiKit.Label(Ctx, _blockedEmpty, T(SeasonKeys.SafeBlockedEmpty), UiFontId.F24, 0f, 400f, SW, 48f, UiTheme.SlateBlue, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ 우편함 탭

        void RefreshMail()
        {
            _mail = _svc != null && !_waiting ? _svc.Mail() ?? new List<MailItem>() : new List<MailItem>();
            long now = DateTime.UtcNow.Ticks, gold = 0;
            var sum = new List<KeyValuePair<string, int>>();
            foreach (var m in _mail)
            {
                gold += m.Gold;
                if (m.Items == null) continue;
                foreach (var kv in m.Items)
                {
                    int at = sum.FindIndex(s => s.Key == kv.Key);
                    if (at < 0) sum.Add(kv);
                    else sum[at] = new KeyValuePair<string, int>(kv.Key, sum[at].Value + kv.Value);
                }
            }
            _mailHead.SetText(F(SeasonKeys.MailHead, "n", _mail.Count));
            _mailEmpty.gameObject.SetActive(_mail.Count == 0);
            _claimAll.Enabled = _mail.Count > 0;
            _mailMore.SetText(_mail.Count > MailRows ? F(SeasonKeys.MailMore, "n", _mail.Count - MailRows) : string.Empty);
            SetMailBadge(_mail.Count);
            for (int i = 0; i < _mailRows.Count; i++)
            {
                var r = _mailRows[i];
                bool on = i < _mail.Count;
                r.Root.gameObject.SetActive(on);
                if (!on) continue;
                var m = _mail[i];
                r.Text.SetText(T(SeasonKeys.MailReason + (m.Reason ?? AccountStore.MailSystem)));
                r.Left.SetText(F(SeasonKeys.MailLeft, "d", Math.Max(0, (m.ExpiresTicks - now + TimeSpan.TicksPerDay - 1) / TimeSpan.TicksPerDay)));
                int c = 0;
                foreach (var chip in r.Chips) chip.Root.gameObject.SetActive(false);
                if (m.Gold > 0) SetChip(r.Chips[c++], null, m.Gold, false);
                if (m.Items != null)
                    foreach (var kv in m.Items) { if (c >= MailChips) break; SetChip(r.Chips[c++], kv.Key, kv.Value, false); }
            }
            int n = 0;
            foreach (var chip in _sumRows) chip.Root.gameObject.SetActive(false);
            if (gold > 0) SetChip(_sumRows[n++], null, gold, true);
            foreach (var kv in sum) { if (n >= SumRows) break; SetChip(_sumRows[n++], kv.Key, kv.Value, true); }
        }

        void ClaimRow(int k)
        {
            if (k < _mail.Count) Claim(_mail[k].Id);
        }

        void Claim(long mailId)
        {
            if (_svc == null || _waiting) return;
            var r = _svc.ClaimMail(mailId);
            Say(r == null ? T(OnlineKeys.ErrorServer) : T(SeasonKeys.MailResult + r.Value), r == AccountStore.MailResult.Ok);
            RefreshMail();
        }

        // ------------------------------------------------------------ 차단·신고 탭

        void RefreshSafety()
        {
            _blocked = _svc != null && !_waiting ? _svc.Blocked() ?? new List<FriendInfo>() : new List<FriendInfo>();
            _blockedHead.SetText(F(SeasonKeys.SafeBlockedHead, "n", _blocked.Count));
            _blockedEmpty.gameObject.SetActive(_blocked.Count == 0);
            for (int i = 0; i < _blockRows.Count; i++)
            {
                bool on = i < _blocked.Count;
                _blockRows[i].Root.gameObject.SetActive(on);
                if (on) _blockRows[i].Name.SetText(_blocked[i].Name);
            }
        }

        void OnBlock()
        {
            if (_svc == null || _waiting) return;
            var r = _svc.Block(_safeName.text);
            Say(r == null ? T(OnlineKeys.ErrorServer) : T(SeasonKeys.BlockResult + r.Value), r == AccountStore.BlockResult.Ok);
            if (r == AccountStore.BlockResult.Ok) _safeName.text = string.Empty;
            RefreshSafety();
        }

        void Unblock(int k)
        {
            if (_svc == null || _waiting || k >= _blocked.Count) return;
            var r = _svc.Unblock(_blocked[k].Id);
            Say(r == null ? T(OnlineKeys.ErrorServer) : T(SeasonKeys.BlockResult + r.Value), r == AccountStore.BlockResult.Ok);
            RefreshSafety();
        }

        void OnReport(int reason)
        {
            if (_svc == null || _waiting) return;
            var r = _svc.Report(_safeName.text, reason);
            Say(r == null ? T(OnlineKeys.ErrorServer) : T(SeasonKeys.ReportResult + r.Value), r == AccountStore.ReportResult.Ok);
        }
    }
}
