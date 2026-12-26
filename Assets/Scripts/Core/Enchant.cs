// 대장장이 주사위 인첸트 (사용자 2026-12-25): 대장장이에서 눈 새기기 대신 영구 주사위 하나에 인첸트를 건다 (한 번 들를 때 새기기·인첸트 중 한쪽만: 새기기는 여러 번, 인첸트는 주사위 하나 · 2026-12-26 · Core/Shop.cs SmithUsed). 비용 30 쇠조각, 이번 런 한정.
// 대장장이는 들를 때마다 여덟 가운데 셋만 내놓는다 (EnchOffer, 같은 쉼터에서는 같은 셋). 한 번 건 인첸트는 바꿀 수 없다 (주사위 하나에 한 번).
// 효과는 칸 하나의 족보를 이룬 주사위 중 같은 인첸트 수로 정한다 (족보 밖 주사위는 세지 않는다). 강철만 방어칸, 나머지는 공격칸.
//   독   2개 이상: 맞은 앞 적에게 독 (독 바른 단검과 같은 독: VenomTurns턴 동안 VenomDmg)
//   혼란 2개 이상: 맞은 앞 적이 다음 적 턴 한 번 행동하지 않는다 (대기도 흐르지 않음)
//   화염 2개 이상: 맞은 앞 적에게 화상 (BurnTurns턴 동안 적 턴 시작마다 BurnDmg, 방어도 무시)  3개 이상: 그 칸 배수 +0.5 (PowerAt, 미리보기에 보인다)
//   어둠 3개 이상: 맞은 앞 적이 다음 적 턴에 주는 피해 −30%
//   번개 2개: 그 칸 피해의 20%가 양옆 열 앞 적에게  3개 이상: 30%가 다른 모든 열 앞 적에게 (유물 피해 취급, 룬 못 뚫음)
//   강철 2개: 방어칸 방어 ×1.5  3개 이상: ×2 (PowerAt 방어 갈래, 눈값 × 배수 + 가산)
//   관통 2개 이상: 그 칸 공격이 관통 (남은 피해가 바로 뒤 적 하나에게, 기사 관통과 같다)  3개 이상: 그 공격이 방어도도 무시 (룬은 그대로)
//   칼날 2개 이상: 그 칸 칼날 주사위의 눈 1·2·3 마다 눈 단위 가산 +3·+2·+1 (BladeK × (4 − 눈))  3개 이상: +6·+4·+2. 눈 4 이상은 가산 없음 → 새겨서 눈을 올리면 낮은 눈이 덜 나온다 (새기기는 막지 않는다)
// 모으기 (사용자 2026-12-26 "모을수록 세지는 효과는 주사위 인챈트 효과로"): 같은 인첸트를 건 영구 주사위 수(S.ench, CollCap 4개까지)에서 하나를 뺀 만큼 k. 족보 효과가 발동할 때만 얹힌다.
//   독 지속 +k턴 · 혼란: 기절한 적이 제 공격력의 25%×k 로 자신을 친다 · 화염: 화상 피해 +k · 어둠: 감소 +10%p×k · 번개: 연쇄 +5%p×k · 강철: 방어 배수 +0.1×k · 관통: 그 칸 피해 +2×k · 칼날: 낮은 눈 칼날 주사위마다 +k
// 대장장이 제안 쏠림 (EnchOffer): 이미 건 인첸트가 있으면 셋 중 첫 칸은 가장 많이 가진 인첸트 (같으면 시드로 하나). 나머지 둘은 그대로 무작위.
// 화상 수치(3 × 2턴)와 "칸 피해" 기준은 Claude가 정한 값. 숫자를 바꾸려면 아래 상수만 고치면 된다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class State { public string[] ench; public string[] enchOffer; public int enchOfferStage = -1, smithStage = -1; public string smithKind; public bool smithDone; }   // ench: 영구 주사위별 인첸트 (null = 없음, 인덱스 = faces와 같은 주사위 번호) / enchOffer: 이번 쉼터 대장장이가 내놓은 셋 (enchOfferStage 층에서 뽑음) / smithStage: 대장장이 일(새기기·인첸트)을 한 층 (그 층 쉼터는 smithKind 쪽으로 묶인다, Rules.SmithUsed) / smithKind · smithDone: 그 층에서 고른 쪽 (Rules.SmithCarve · SmithEnch)과 그 일을 했는지 (새기기 = 한 번 이상 새겼다, 인첸트 = 걸었다 · Core/Shop.cs SmithPay)
    public partial class Mon { public int burn, darkAdd; public bool stun, dark; }   // 화상 남은 턴 / 다음 적 턴 행동 없음 / 다음 적 턴 피해 −30% / darkAdd: 어둠 모으기로 더 깎는 %p (dark일 때만 본다, EnchHit이 dark와 함께 적는다)

    public static partial class Rules
    {
        public static readonly string[] ENCH = { "poison", "confuse", "fire", "dark", "bolt", "steel", "pierce", "blade" };   // 순서 = EnchCounts 인덱스 (EnchHit·SteelIx·PierceIx). 새 인첸트는 뒤에 붙인다
        const int SteelIx = 5, PierceIx = 6, BladeIx = 7;
        public const int EnchCost = 30, EnchOfferN = 3;
        public const int BurnTurns = 2, BurnDmg = 3;
        public const int PoisonNeed = 2, ConfuseNeed = 2, FireNeed = 2, FireBigNeed = 3, DarkNeed = 3, BoltNeed = 2, BoltAllNeed = 3, SteelNeed = 2, SteelBigNeed = 3, PierceNeed = 2, PierceBigNeed = 3;
        public const double FireMult = .5, DarkCut = .3, BoltSide = .2, BoltAll = .3, SteelMult = .5, SteelBigMult = 1.0;
        // 칼날 (낮은 눈 인첸트): 족보에 칼날 BladeNeed개 이상이면 그 칸 칼날 주사위의 눈 BladeMaxFace 이하마다 눈 단위 가산 BladeK × (BladeMaxFace + 1 − 눈), BladeBigNeed개 이상이면 BladeBigK ×
        public const int BladeNeed = 2, BladeBigNeed = 3, BladeMaxFace = 3, BladeK = 1, BladeBigK = 2;
        // 모으기: 같은 인첸트를 건 영구 주사위 수 (CollCap까지 센다) − 1 = k. 아래는 k 하나당 값
        public const int CollCap = 4, CollPoisonTurns = 1, CollBurnDmg = 1, CollPierceFlat = 2, CollBladeBse = 1;
        public const double CollConfuseAtk = .25, CollDarkCut = .1, CollBolt = .05, CollSteel = .1;

        public static string EnchName(string e) => e == "poison" ? "독" : e == "confuse" ? "혼란" : e == "fire" ? "화염" : e == "dark" ? "어둠" : e == "bolt" ? "번개" : e == "steel" ? "강철" : e == "pierce" ? "관통" : e == "blade" ? "칼날" : "";
        public static uint EnchColor(string e) => e == "poison" ? 0x8fd16au : e == "confuse" ? 0xc58cf0u : e == "fire" ? 0xff7a3au : e == "dark" ? 0x9a86d6u : e == "bolt" ? 0x7fd8ffu : e == "steel" ? 0xb4c4dcu : e == "pierce" ? 0xe8496au : e == "blade" ? 0xf2d65cu : 0xffffffu;
        public static string EnchDesc(string e) =>
            e == "poison" ? "족보에 독 2개↑: 맞은 적 독 (" + VenomTurns + "턴 동안 " + VenomDmg + ")" :
            e == "confuse" ? "족보에 혼란 2개↑: 맞은 적 한 턴 기절" :
            e == "fire" ? "족보에 화염 2개↑: 화상 (" + BurnTurns + "턴 동안 " + BurnDmg + ") · 3개↑: 그 칸 ×0.5 추가" :
            e == "dark" ? "족보에 어둠 3개↑: 맞은 적 다음 공격 −30%" :
            e == "bolt" ? "족보에 번개 2개: 양옆 열에 20% · 3개↑: 모든 열에 30%" :
            e == "steel" ? "방어칸 족보에 강철 2개: 방어 ×" + Num1(1 + SteelMult) + " · 3개↑: ×" + Num1(1 + SteelBigMult) :
            e == "pierce" ? "족보에 관통 2개↑: 뒤 적까지 관통 · 3개↑: 방어도 무시" :
            e == "blade" ? "족보에 칼날 2개↑: 칼날 주사위의 눈 1·2·3 피해 +" + BladeBonus(1, BladeNeed, 0) + "·+" + BladeBonus(2, BladeNeed, 0) + "·+" + BladeBonus(3, BladeNeed, 0) + " · 3개↑: 두 배" : "";
        static string Num1(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        static int Pct(double v) => JsRound(v * 100);

        // 대장장이 화면의 1 > 2 > 3 탭: 한 칸의 족보에 든 같은 인첸트 주사위가 정확히 n개일 때 (3 = 3개 이상)
        public static bool EnchDefSlot(string e) => e == "steel";   // 강철만 방어칸에서 센다
        // 0 = 효과 없음 · 1 = 기본 효과 · 2 = 강화된 효과
        public static int EnchTierLv(string e, int n)
        {
            switch (e)
            {
                case "poison": return n >= PoisonNeed ? 1 : 0;
                case "confuse": return n >= ConfuseNeed ? 1 : 0;
                case "fire": return n >= FireBigNeed ? 2 : n >= FireNeed ? 1 : 0;
                case "dark": return n >= DarkNeed ? 1 : 0;
                case "bolt": return n >= BoltAllNeed ? 2 : n >= BoltNeed ? 1 : 0;
                case "steel": return n >= SteelBigNeed ? 2 : n >= SteelNeed ? 1 : 0;
                case "pierce": return n >= PierceBigNeed ? 2 : n >= PierceNeed ? 1 : 0;
                case "blade": return n >= BladeBigNeed ? 2 : n >= BladeNeed ? 1 : 0;
                default: return 0;
            }
        }
        static int EnchFirstNeed(string e) => e == "poison" ? PoisonNeed : e == "confuse" ? ConfuseNeed : e == "fire" ? FireNeed : e == "dark" ? DarkNeed : e == "bolt" ? BoltNeed : e == "steel" ? SteelNeed : e == "pierce" ? PierceNeed : e == "blade" ? BladeNeed : 0;
        public static string EnchTier(string e, int n)
        {
            int lv = EnchTierLv(e, n); if (Array.IndexOf(ENCH, e) < 0) return "";
            if (lv == 0) return "효과 없음 · " + EnchFirstNeed(e) + "개부터 발동";
            switch (e)
            {
                case "poison": return "맞은 적 중독: " + VenomTurns + "턴 동안 적 턴마다 " + VenomDmg + " 피해 (방어도 무시)";
                case "confuse": return "맞은 적이 다음 적 턴에 행동하지 않는다";
                case "fire": return lv >= 2 ? "화상 (" + BurnTurns + "턴 동안 적 턴마다 " + BurnDmg + " 피해) + 그 칸 배수 +" + Num1(FireMult) : "맞은 적 화상: " + BurnTurns + "턴 동안 적 턴마다 " + BurnDmg + " 피해 (방어도 무시)";
                case "dark": return "맞은 적의 다음 공격 피해 −" + Pct(DarkCut) + "%";
                case "bolt": return lv >= 2 ? "그 칸 피해의 " + Pct(BoltAll) + "%가 다른 모든 열 앞 적에게 튄다" : "그 칸 피해의 " + Pct(BoltSide) + "%가 양옆 열 앞 적에게 튄다";
                case "steel": return "방어칸 방어 ×" + Num1(1 + (lv >= 2 ? SteelBigMult : SteelMult));
                case "pierce": return lv >= 2 ? "관통 + 그 공격이 방어도를 무시한다" : "관통: 처치하고 남은 피해가 바로 뒤 적에게";
                case "blade": { int nn = lv >= 2 ? BladeBigNeed : BladeNeed; return "칼날 주사위의 눈 1·2·3 피해 +" + BladeBonus(1, nn, 0) + "·+" + BladeBonus(2, nn, 0) + "·+" + BladeBonus(3, nn, 0) + " (눈 4↑ 없음)"; }
                default: return "";
            }
        }

        // ── 모으기 ──
        // 같은 인첸트를 건 영구 주사위 수 (지금 가진 주사위만)
        public static int EnchOwned(State S, string e) { if (S.ench == null || e == null) return 0; int n = 0, m = Math.Min(S.ench.Length, OwnedDice(S)); for (int i = 0; i < m; i++) if (S.ench[i] == e) n++; return n; }
        public static int EnchCollK(int owned) => Math.Max(0, Math.Min(owned, CollCap) - 1);   // 첫 주사위는 0, 둘째부터 하나씩, CollCap개에서 멈춘다
        static int EnchColl(State S, string e) => S.ench == null ? 0 : EnchCollK(EnchOwned(S, e));
        // 보유 owned개일 때 모으기 효과 글 (k = 0 이면 빈 글). 대장장이 인첸트 팝업
        public static string EnchCollDesc(string e, int owned)
        {
            int k = EnchCollK(owned); if (k <= 0) return "";
            switch (e)
            {
                case "poison": return "독 지속 +" + k * CollPoisonTurns + "턴";
                case "confuse": return "기절한 적이 제 공격력의 " + Pct(k * CollConfuseAtk) + "%로 자해";
                case "fire": return "화상 피해 +" + k * CollBurnDmg;
                case "dark": return "적 공격 감소 −" + Pct(DarkCut + k * CollDarkCut) + "%";
                case "bolt": return "연쇄 피해 +" + Pct(k * CollBolt) + "%p";
                case "steel": return "방어 배수 +" + Num1(k * CollSteel);
                case "pierce": return "관통한 칸 피해 +" + k * CollPierceFlat;
                case "blade": return "낮은 눈 칼날마다 피해 +" + k * CollBladeBse;
                default: return "";
            }
        }
        // 팝업의 모으기 줄. buying = 하나 더 걸 때 (지금 보유 → 걸면 얹히는 효과) / false = 지금 보유만
        public static string EnchCollLine(State S, string e, bool buying = true)
        {
            if (Array.IndexOf(ENCH, e) < 0) return ""; int own = EnchOwned(S, e), nx = own + 1; string now = EnchCollDesc(e, own), nxt = EnchCollDesc(e, nx);
            string from2 = " · 2개부터 " + EnchCollDesc(e, 2);   // 아직 모으기 효과가 없을 때: 언제부터 무엇이 붙는지
            if (!buying) return own <= 0 ? "" : "보유 " + own + "개" + (now != "" ? ": " + now : from2);
            if (own >= CollCap) return "보유 " + own + "개 (최대): " + now;
            return nxt != "" ? "보유 " + own + "개 → " + nx + "개: " + nxt : "보유 " + own + "개" + from2;
        }
        // 칼날: 눈 v 인 칼날 주사위 하나의 눈 단위 가산 (n = 그 칸 족보에 든 칼날 수, k = 모으기)
        public static int BladeBonus(int v, int n, int k) { int lv = EnchTierLv("blade", n); return lv <= 0 || v < 1 || v > BladeMaxFace ? 0 : (lv >= 2 ? BladeBigK : BladeK) * (BladeMaxFace + 1 - v) + k * CollBladeBse; }
        // PowerAt 공격 갈래 (Rules.cs 한 줄): 화염 3개 배수 · 관통 모으기 가산 · 칼날 눈 단위 가산
        static void EnchPower(State S, int at, ref int bse, ref double cm, ref int flat)
        {
            if (at < 0 || S.dice == null) return; bool any = false; foreach (var d in S.dice) if (d.at == at && d.ench != null && !d.rusty) { any = true; break; }
            if (!any) return;
            if (EnchHand(S, at, "fire") >= (Has(S, "kindling") ? FireNeed : FireBigNeed)) cm += FireMult;   /* 불쏘시개: 2개로 */
            if (EnchHand(S, at, "pierce") >= PierceNeed) flat += EnchColl(S, "pierce") * CollPierceFlat;
            int bl = EnchHand(S, at, "blade");
            if (bl >= BladeNeed) { int k = EnchColl(S, "blade"); foreach (var d in S.dice) if (d.at == at && !d.rusty && d.ench == "blade") bse += BladeBonus(d.v, bl, k); }
        }

        public static string EnchOf(State S, int i) => S.ench != null && i >= 0 && i < S.ench.Length ? S.ench[i] : null;
        // 한 번 건 인첸트는 바꿀 수 없다 (사용자 2026-12-25 "인첸트는 수정불가"): 인첸트가 없는 주사위에만
        public static bool CanEnchant(State S, int i, string e) => i >= 0 && i < OwnedDice(S) && Array.IndexOf(ENCH, e) >= 0 && EnchOf(S, i) == null && (SmithPaid(S, SmithEnch) || !SmithUsed(S) && S.scrap >= SmithCost(S, SmithEnch));   // 값은 대장장이에서 인첸트를 고를 때 낸다 (SmithPay). 안 냈으면 여기서 낸다
        public static bool CanEnchantAny(State S) { for (int i = 0, n = OwnedDice(S); i < n; i++) foreach (var e in ENCH) if (CanEnchant(S, i, e)) return true; return false; }
        // 대장장이가 이번 쉼터에 내놓는 인첸트 셋 (사용자 2026-12-25 "세개씩 랜덤으로"). 런 시드(oseed)와 층으로 정하고 S.seed·S.oseed는 흘리지 않는다.
        // 한 번 뽑으면 State에 적어 둬서 같은 쉼터를 다시 열어도 같은 셋 (층이 바뀌면 다시 뽑는다)
        public static string[] EnchOffer(State S)
        {
            if (S.enchOffer != null && S.enchOfferStage == S.stage && S.enchOffer.Length == EnchOfferN) return S.enchOffer;
            var pool = ENCH.ToList(); var pick = new string[Math.Min(EnchOfferN, pool.Count)];
            unchecked
            {
                uint x = (uint)(S.oseed * 31 + S.stage * 977 + 0x5bd1e995); int k0 = 0;
                // 쏠림: 이미 건 인첸트가 있으면 첫 칸은 가장 많이 가진 것 (같은 수면 시드로 하나). 모으는 빌드가 운에만 달리지 않게
                int top = 0; foreach (var e in ENCH) top = Math.Max(top, EnchOwned(S, e));
                if (top > 0 && pick.Length > 0)
                {
                    var favs = ENCH.Where(e => EnchOwned(S, e) == top).ToList();
                    uint h = x * 2654435761u; h ^= h >> 15; string fav = favs[(int)(h % (uint)favs.Count)];
                    pick[k0++] = fav; pool.Remove(fav);
                }
                for (int k = k0; k < pick.Length; k++)
                {
                    x ^= x << 13; x ^= x >> 17; x ^= x << 5; if (x == 0) x = 0x9e3779b9u;   // xorshift32
                    int j = (int)(x % (uint)pool.Count); pick[k] = pool[j]; pool.RemoveAt(j);
                }
            }
            S.enchOffer = pick; S.enchOfferStage = S.stage; return pick;
        }
        public static bool Enchant(State S, int i, string e)
        {
            if (!CanEnchant(S, i, e)) return false;
            int n = OwnedDice(S); if (S.ench == null) S.ench = new string[n]; else if (S.ench.Length < n) Array.Resize(ref S.ench, n);
            if (!SmithPaid(S, SmithEnch)) { int c = SmithCost(S, SmithEnch); S.scrap -= c; S.scrapSpent += c; S.smithStage = S.stage; S.smithKind = SmithEnch; if (S.shop != null) S.shopBought = true; }
            S.ench[i] = e; S.smithDone = true; return true;
        }
        // StartTurn: 영구 주사위 번호대로 굴린 주사위에 인첸트를 붙인다 (저주 주사위는 없음)
        static void EnchDice(State S) { int n = Math.Min(S.dice.Count, OwnedDice(S)); for (int i = 0; i < n; i++) S.dice[i].ench = S.dice[i].curse ? null : EnchOf(S, i); }

        // 칸 at의 족보를 이룬 주사위 중 인첸트 e 수. 같은 눈 족보 = 짝이 있는 눈의 주사위, 스트레이트 = 가장 긴 연속 눈마다 하나(인첸트 주사위 우선), 프리즘 = 전부
        public static int EnchHand(State S, int at, string e) { int n = EnchHand0(S, at, e); return n > 0 && Has(S, "catalyst") ? n + 1 : n; }   // 촉매: 1개 더 센다
        static int EnchHand0(State S, int at, string e)
        {
            if (S.dice == null) return 0; int has = 0; foreach (var d in S.dice) if (d.at == at && !d.rusty && d.ench == e) has++;
            if (has == 0) return 0;
            var ds = S.dice.Where(d => d.at == at && !d.rusty).ToList(); if (ds.Count < 2) return 0;
            string tag = ComboAt(S, at).tag; if (!Hand(tag)) return 0;
            if (tag == "프리즘") return has;
            if (tag.EndsWith("스트레이트"))
            {
                var vs = ds.Select(d => d.v).Distinct().OrderBy(x => x).ToList(); int bs = 0, bl = 0, s0 = 0;
                for (int k = 0; k < vs.Count; k++) { if (k > 0 && vs[k] != vs[k - 1] + 1) s0 = k; if (k - s0 + 1 > bl) { bl = k - s0 + 1; bs = s0; } }
                int cnt = 0; for (int k = bs; k < bs + bl; k++) if (ds.Any(d => d.v == vs[k] && d.ench == e)) cnt++;
                return cnt;
            }
            int nj = ds.Count(d => d.kind == "joker");   // 조커가 짝을 채운 눈도 족보로 본다
            return ds.Count(d => d.ench == e && ds.Count(x => x.v == d.v) + nj >= 2);
        }
        static int[] EnchCounts(State S, int at) { var o = new int[ENCH.Length]; for (int k = 0; k < ENCH.Length; k++) o[k] = EnchHand(S, at, ENCH[k]); return o; }
        // 강철: 방어칸 방어 배수 (PowerAt 방어 갈래). 족보가 아니면 1
        public static double SteelMultAt(State S) { int n = EnchHand(S, Def, "steel"); return n < SteelNeed ? 1 : 1 + (n >= SteelBigNeed ? SteelBigMult : SteelMult) + EnchColl(S, "steel") * CollSteel; }   // 모으기: 배수 +CollSteel × k
        // 관통: ResolvePlayer 열 루프에서 en(EnchCounts)으로 — 2개 이상 관통, 3개 이상 방어도 무시
        static bool EnchPierces(int[] en) => en != null && en[PierceIx] >= PierceNeed;
        static bool EnchArmorless(int[] en) => en != null && en[PierceIx] >= PierceBigNeed;

        // ResolvePlayer 열 루프: 때린 뒤 살아 있는 원래 앞 적에게 상태, 번개는 열 루프 뒤에 (bolts)
        static void EnchHit(State S, int c, int[] en, Mon tgt, int val, List<Ev> ev, List<(int c, int v, bool all)> bolts)
        {
            bool alive = tgt != null && tgt.hp > 0 && S.cols[c].Contains(tgt);
            if (alive && en[0] >= PoisonNeed) { tgt.psn = Math.Max(tgt.psn, VenomTurns + EnchColl(S, "poison") * CollPoisonTurns); ev.Add(new Ev { k = "ench", c = c, t = "poison" }); }
            if (alive && en[1] >= ConfuseNeed) { tgt.stun = true; ev.Add(new Ev { k = "ench", c = c, t = "confuse" }); }
            if (alive && en[2] >= FireNeed) { tgt.burn = Math.Max(tgt.burn, BurnTurns); ev.Add(new Ev { k = "ench", c = c, t = "fire" }); }
            if (alive && en[3] >= (Has(S, "dusk") ? 2 : DarkNeed)) { tgt.dark = true; tgt.darkAdd = Pct(EnchColl(S, "dark") * CollDarkCut); ev.Add(new Ev { k = "ench", c = c, t = "dark", v = Pct(DarkCut) + tgt.darkAdd }); }
            if (Has(S, "leyden")) val *= 2;   // 번개 담은 병: 튀는 피해 2배
            double bk = EnchColl(S, "bolt") * CollBolt;
            if (val > 0 && en[4] >= BoltAllNeed) bolts.Add((c, Math.Max(1, JsRound(val * (BoltAll + bk))), true));
            else if (val > 0 && en[4] >= BoltNeed) bolts.Add((c, Math.Max(1, JsRound(val * (BoltSide + bk))), false));
            if (alive && val > 0 && en[BladeIx] >= BladeNeed && S.dice.Any(d => d.at == c && !d.rusty && d.ench == "blade" && d.v <= BladeMaxFace)) ev.Add(new Ev { k = "ench", c = c, t = "blade" });
            // 혼란 모으기: 기절한 적이 제 공격력의 일부로 자신을 친다 (유물 피해 취급). 상태를 다 건 뒤 맨 끝에
            int ck = EnchColl(S, "confuse");
            if (alive && en[1] >= ConfuseNeed && ck > 0 && tgt.atk > 0) Burst(S, "ench_confuse", c, Math.Max(1, JsRound(tgt.atk * CollConfuseAtk * ck)), ev, new[] { c });
        }
        static void EnchBolts(State S, List<(int c, int v, bool all)> bolts, List<Ev> ev)
        {
            foreach (var (c, v, all) in bolts)
                Burst(S, "ench_bolt", c, v + (Has(S, "groundwire") ? 3 : 0), ev, all ? Enumerable.Range(0, S.cols.Count).Where(n => n != c) : new[] { c - 1, c + 1 });
        }

        // 화상: 적 턴이 시작할 때 (독 다음). 독과 같은 방식 — 앞줄은 피해 묶음, 뒷줄·쉬는 적은 체력만 (1은 남긴다)
        public static int BurnDmgNow(State S) => BurnDmg + EnchColl(S, "fire") * CollBurnDmg;   // 모으기: 틱마다 +CollBurnDmg × k (틱 시점의 보유 수)
        static void BurnTick(State S, List<Ev> ev)
        {
            int dmg = BurnDmgNow(S);
            for (int c = 0; c < S.cols.Count; c++)
            {
                var col = S.cols[c];
                for (int r = col.Count - 1; r >= 1; r--) { var m = col[r]; if (m.burn <= 0) continue; m.burn--; m.hp = Math.Max(1, m.hp - dmg); }
                if (col.Count == 0 || col[0].burn <= 0) continue;
                var f = col[0]; f.burn--;
                if (Held(S, c)) { f.hp = Math.Max(1, f.hp - dmg); continue; }
                bool pure = S.pure; S.pure = true; SetRV(S, "burnTick", 1); Burst(S, "ench_fire", c, dmg, ev, new[] { c }); SetRV(S, "burnTick", 0); S.pure = pure;
            }
        }
        static int DarkHit(State S, Mon m, int raw) => m.dark && raw > 0 ? raw - JsRound(raw * (DarkCut + m.darkAdd / 100.0 + (Has(S, "eclipse") ? .3 : 0))) : raw;   // 개기일식 +30%p, 어둠 모으기 darkAdd
    }
}
