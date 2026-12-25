// 대장장이 주사위 인첸트 (사용자 2026-12-25): 대장장이에서 눈 새기기 대신(또는 함께) 영구 주사위 하나에 인첸트를 건다. 비용 30 쇠조각, 이번 런 한정.
// 효과는 공격칸 하나의 족보를 이룬 주사위 중 같은 인첸트 수로 정한다 (족보 밖 주사위는 세지 않는다).
//   독   2개 이상: 맞은 앞 적에게 독 (독 바른 단검과 같은 독: VenomTurns턴 동안 VenomDmg)
//   혼란 2개 이상: 맞은 앞 적이 다음 적 턴 한 번 행동하지 않는다 (대기도 흐르지 않음)
//   화염 2개 이상: 맞은 앞 적에게 화상 (BurnTurns턴 동안 적 턴 시작마다 BurnDmg, 방어도 무시)  3개 이상: 그 칸 배수 +0.5 (PowerAt, 미리보기에 보인다)
//   어둠 3개 이상: 맞은 앞 적이 다음 적 턴에 주는 피해 −30%
//   번개 2개: 그 칸 피해의 20%가 양옆 열 앞 적에게  3개 이상: 30%가 다른 모든 열 앞 적에게 (유물 피해 취급, 룬 못 뚫음)
// 화상 수치(3 × 2턴)와 "칸 피해" 기준은 Claude가 정한 값. 숫자를 바꾸려면 아래 상수만 고치면 된다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class State { public string[] ench; }                 // 영구 주사위별 인첸트 (null = 없음). 인덱스 = faces와 같은 주사위 번호
    public partial class Mon { public int burn; public bool stun, dark; }   // 화상 남은 턴 / 다음 적 턴 행동 없음 / 다음 적 턴 피해 −30%

    public static partial class Rules
    {
        public static readonly string[] ENCH = { "poison", "confuse", "fire", "dark", "bolt" };
        public const int EnchCost = 30;
        public const int BurnTurns = 2, BurnDmg = 3;
        public const int PoisonNeed = 2, ConfuseNeed = 2, FireNeed = 2, FireBigNeed = 3, DarkNeed = 3, BoltNeed = 2, BoltAllNeed = 3;
        public const double FireMult = .5, DarkCut = .3, BoltSide = .2, BoltAll = .3;

        public static string EnchName(string e) => e == "poison" ? "독" : e == "confuse" ? "혼란" : e == "fire" ? "화염" : e == "dark" ? "어둠" : e == "bolt" ? "번개" : "";
        public static uint EnchColor(string e) => e == "poison" ? 0x8fd16au : e == "confuse" ? 0xc58cf0u : e == "fire" ? 0xff7a3au : e == "dark" ? 0x5b4a8au : e == "bolt" ? 0x7fd8ffu : 0xffffffu;
        public static string EnchDesc(string e) =>
            e == "poison" ? "족보에 독 2개↑: 맞은 적 독 (" + VenomTurns + "턴 동안 " + VenomDmg + ")" :
            e == "confuse" ? "족보에 혼란 2개↑: 맞은 적 한 턴 기절" :
            e == "fire" ? "족보에 화염 2개↑: 화상 (" + BurnTurns + "턴 동안 " + BurnDmg + ") · 3개↑: 그 칸 ×0.5 추가" :
            e == "dark" ? "족보에 어둠 3개↑: 맞은 적 다음 공격 −30%" :
            e == "bolt" ? "족보에 번개 2개: 양옆 열에 20% · 3개↑: 모든 열에 30%" : "";

        public static string EnchOf(State S, int i) => S.ench != null && i >= 0 && i < S.ench.Length ? S.ench[i] : null;
        public static bool CanEnchant(State S, int i, string e) => i >= 0 && i < OwnedDice(S) && Array.IndexOf(ENCH, e) >= 0 && EnchOf(S, i) != e && S.scrap >= EnchCost;
        public static bool CanEnchantAny(State S) { for (int i = 0, n = OwnedDice(S); i < n; i++) foreach (var e in ENCH) if (CanEnchant(S, i, e)) return true; return false; }
        // 이미 걸린 인첸트는 새것으로 바뀐다 (다시 30)
        public static bool Enchant(State S, int i, string e)
        {
            if (!CanEnchant(S, i, e)) return false;
            int n = OwnedDice(S); if (S.ench == null) S.ench = new string[n]; else if (S.ench.Length < n) Array.Resize(ref S.ench, n);
            S.ench[i] = e; S.scrap -= EnchCost; S.scrapSpent += EnchCost; if (S.shop != null) S.shopBought = true; return true;
        }
        // StartTurn: 영구 주사위 번호대로 굴린 주사위에 인첸트를 붙인다 (저주 주사위는 없음)
        static void EnchDice(State S) { int n = Math.Min(S.dice.Count, OwnedDice(S)); for (int i = 0; i < n; i++) S.dice[i].ench = S.dice[i].curse ? null : EnchOf(S, i); }

        // 칸 at의 족보를 이룬 주사위 중 인첸트 e 수. 같은 눈 족보 = 짝이 있는 눈의 주사위, 스트레이트 = 가장 긴 연속 눈마다 하나(인첸트 주사위 우선), 프리즘 = 전부
        public static int EnchHand(State S, int at, string e)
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

        // ResolvePlayer 열 루프: 때린 뒤 살아 있는 원래 앞 적에게 상태, 번개는 열 루프 뒤에 (bolts)
        static void EnchHit(State S, int c, int[] en, Mon tgt, int val, List<Ev> ev, List<(int c, int v, bool all)> bolts)
        {
            bool alive = tgt != null && tgt.hp > 0 && S.cols[c].Contains(tgt);
            if (alive && en[0] >= PoisonNeed) { tgt.psn = Math.Max(tgt.psn, VenomTurns); ev.Add(new Ev { k = "ench", c = c, t = "poison" }); }
            if (alive && en[1] >= ConfuseNeed) { tgt.stun = true; ev.Add(new Ev { k = "ench", c = c, t = "confuse" }); }
            if (alive && en[2] >= FireNeed) { tgt.burn = Math.Max(tgt.burn, BurnTurns); ev.Add(new Ev { k = "ench", c = c, t = "fire" }); }
            if (alive && en[3] >= DarkNeed) { tgt.dark = true; ev.Add(new Ev { k = "ench", c = c, t = "dark" }); }
            if (val > 0 && en[4] >= BoltAllNeed) bolts.Add((c, Math.Max(1, JsRound(val * BoltAll)), true));
            else if (val > 0 && en[4] >= BoltNeed) bolts.Add((c, Math.Max(1, JsRound(val * BoltSide)), false));
        }
        static void EnchBolts(State S, List<(int c, int v, bool all)> bolts, List<Ev> ev)
        {
            foreach (var (c, v, all) in bolts)
                Burst(S, "ench_bolt", c, v, ev, all ? Enumerable.Range(0, S.cols.Count).Where(n => n != c) : new[] { c - 1, c + 1 });
        }

        // 화상: 적 턴이 시작할 때 (독 다음). 독과 같은 방식 — 앞줄은 피해 묶음, 뒷줄·쉬는 적은 체력만 (1은 남긴다)
        static void BurnTick(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++)
            {
                var col = S.cols[c];
                for (int r = col.Count - 1; r >= 1; r--) { var m = col[r]; if (m.burn <= 0) continue; m.burn--; m.hp = Math.Max(1, m.hp - BurnDmg); }
                if (col.Count == 0 || col[0].burn <= 0) continue;
                var f = col[0]; f.burn--;
                if (Held(S, c)) { f.hp = Math.Max(1, f.hp - BurnDmg); continue; }
                bool pure = S.pure; S.pure = true; Burst(S, "ench_fire", c, BurnDmg, ev, new[] { c }); S.pure = pure;
            }
        }
        static int DarkHit(Mon m, int raw) => m.dark && raw > 0 ? raw - JsRound(raw * DarkCut) : raw;
    }
}
