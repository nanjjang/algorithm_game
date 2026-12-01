using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Wizard.Solo.Net
{
    // 이메일 확인(docs/spec/13-ui-flows.md 3.4절, docs/online.md 7.3절). 가입한 주소로 6자리 코드를 보내고 게임 안에서 넣는다.
    // 코드는 메모리에만 해시로 둔다(서버를 다시 켜면 사라진다 — 15분짜리라 다시 받으면 된다). 로그인한 계정만 자기 주소로 요청한다.
    public sealed partial class AccountStore
    {
        public const int VerifyCodeMinutes = 15, VerifyCooldownSeconds = 60, VerifyPerDay = 5, VerifyMaxAttempts = 5;

        public enum VerifyResult : byte { Ok = 0, Wrong = 1, Expired = 2 }

        sealed class VerifyState
        {
            public string CodeHash;
            public long ExpiresTicks;
            public int Attempts;
            public readonly List<long> Requests = new List<long>();
        }

        readonly Dictionary<long, VerifyState> _verify = new Dictionary<long, VerifyState>();

        static string VerifyHash(AccountRecord rec, string code) => Sha256("verify|" + rec.Id + "|" + EmailKey(rec.Email) + "|" + code);

        /// <summary>이메일 계정인데 주소를 아직 확인하지 않았다.</summary>
        public static bool NeedsEmailVerify(AccountRecord rec)
            => rec != null && !rec.EmailVerified && !string.IsNullOrEmpty(rec.Email) && !string.IsNullOrEmpty(rec.PwHash);

        /// <summary>비밀번호 재설정 코드를 보내도 되나: 확인된 주소만. 확인 절차가 생기기 전에 가입한 계정은 예전대로 된다(길이 막히지 않게).</summary>
        public static bool CanRecover(AccountRecord rec)
            => rec != null && !string.IsNullOrEmpty(rec.PwHash) && (rec.EmailVerified || !X(rec.Profile).EmailVerifyRule);

        /// <summary>지금 확인 코드를 (다시) 보내도 되나. 아니면 기다릴 초(1 이상). 60초에 1번, 하루 5번.</summary>
        public int VerifyWaitSeconds(AccountRecord rec, long nowTicks)
        {
            if (rec == null || !_verify.TryGetValue(rec.Id, out var st)) return 0;
            st.Requests.RemoveAll(t => nowTicks - t >= TimeSpan.TicksPerDay);
            if (st.Requests.Count == 0) return 0;
            long until = st.Requests[st.Requests.Count - 1] + VerifyCooldownSeconds * TimeSpan.TicksPerSecond;
            if (st.Requests.Count >= VerifyPerDay) until = Math.Max(until, st.Requests[0] + TimeSpan.TicksPerDay);
            return nowTicks >= until ? 0 : (int)Math.Ceiling((until - nowTicks) / (double)TimeSpan.TicksPerSecond);
        }

        /// <summary>새 확인 코드(6자리)를 만든다. 앞 코드는 버린다.</summary>
        public string BeginVerify(AccountRecord rec, long nowTicks)
        {
            if (!NeedsEmailVerify(rec)) return null;
            if (!_verify.TryGetValue(rec.Id, out var st)) _verify[rec.Id] = st = new VerifyState();
            st.Requests.Add(nowTicks);
            var b = new byte[4];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            string code = (BitConverter.ToUInt32(b, 0) % 1000000u).ToString("D6");
            st.CodeHash = VerifyHash(rec, code);
            st.ExpiresTicks = nowTicks + TimeSpan.FromMinutes(VerifyCodeMinutes).Ticks;
            st.Attempts = 0;
            return code;
        }

        /// <summary>코드를 확인한다. 맞으면 주소가 확인된다. 5번 틀리거나 15분이 지나면 그 코드는 버린다(Expired).</summary>
        public VerifyResult ConfirmVerify(AccountRecord rec, string code, long nowTicks, out int attemptsLeft)
        {
            attemptsLeft = 0;
            if (rec == null || Peek(rec.Id) != rec) return VerifyResult.Expired;
            if (!NeedsEmailVerify(rec)) return VerifyResult.Ok;
            if (!_verify.TryGetValue(rec.Id, out var st) || st.CodeHash == null) return VerifyResult.Expired;
            if (nowTicks > st.ExpiresTicks) { st.CodeHash = null; return VerifyResult.Expired; }
            if (!FixedEquals(VerifyHash(rec, (code ?? string.Empty).Trim()), st.CodeHash))
            {
                attemptsLeft = VerifyMaxAttempts - ++st.Attempts;
                if (attemptsLeft > 0) return VerifyResult.Wrong;
                st.CodeHash = null;
                return VerifyResult.Expired;
            }
            _verify.Remove(rec.Id);
            rec.EmailVerified = true;
            Touch(rec.Id);
            Save();
            return VerifyResult.Ok;
        }

        /// <summary>가린 꼴: alice@daum.net → a***@d***.net (13-ui-flows 3.4).</summary>
        public static string MaskEmail(string email)
        {
            int at = email != null ? email.IndexOf('@') : -1;
            if (at < 1 || at + 1 >= email.Length) return string.Empty;
            string dom = email.Substring(at + 1);
            int dot = dom.LastIndexOf('.');
            return email[0] + "***@" + dom[0] + "***" + (dot >= 0 ? dom.Substring(dot) : string.Empty);
        }
    }
}
