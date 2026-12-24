// 4막(톱니 시계탑)·5막(공허의 성좌) 몹 기믹·엘리트·보스 (사용자 2026-12-22 "4막 5막도 만들어줘. 몹 기믹 더 풍부하게", Fable 설계)
// 숫자는 몬스터 체력·공격·대기·비용만 balance/balance.json, 기믹 상수는 아래 (나중에 표로 옮긴다).
// Rules.cs 쪽 훅: Hit(Miss45·Cap45·Death45) · ResolveEnemies(Pre45·Act45·Boss45·Post45) · Reroll(Reroll45). Mon.g1/g2 는 기믹 상태.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class Mon { public int g1, g2; }   // g1·g2: 4·5막 기믹 상태 (몹마다 뜻이 다름, 아래 주석)

    public static partial class Rules
    {
        // ── 기믹 상수 ──
        public const int BellStart = 5, BellStart2 = 4, BellDmg = 12;   // 2026-12-24 최악 피해 상한 16 → 12   // 2026-12-22 후반 재밸런스: 시계 5→4 (방어로 절반까지만)   // 종지기: 자정 시계 5에서 시작, 0이면 타종 28 (2페이즈는 3에서 다시)
        public const int BellP1Atk = 8, BellP1Every = 2, BellP2Atk = 6, BellP2Every = 1, BellSummonMax = 4;
        public const int FateP1K = 3, FateP1Add = 4, FateRageMax = 4;   // 2026-12-24 최악 피해 상한: 4N+4 → 3N+4, 격노 상한 +4
        public static int FateP1Max => FateP1K * 6 + FateP1Add;
        public const int FateP2Atk = 18, FateP3Atk = 12, FateDoom = 3, FateDoomDmg = 16, FateSummonMax = 2;   // 2026-12-24 최악 피해 상한: 24/18/60 → 18/12/16 (2026-12-22: 14/10/6/40 → 20/14/5/60)
        public const int MirrorMax = 10;   // 거울 기사·거울 군주: 되돌리는 피해 상한

        static bool Is(Mon m, string id) => m != null && m.t == id;

        // 공격이 통째로 빗나가나 (주사위 공격만). Rules.Miss 다음에 본다
        //  oddeye·mirrorlord·fate 2페이즈: mode 0 = 홀수만 / 1 = 짝수만, 다른 눈이 하나라도 섞이면 튕긴다
        //  winder: 이 열에 주사위가 정확히 N개 (N = mode, 1→2→3 순환)
        public static string Miss45(State S, int c, Mon m, List<int> vals)
        {
            if (vals == null || vals.Count == 0) return null;
            if (Parity(m) >= 0) { int p = Parity(m); if (vals.Any(v => v % 2 != (p == 0 ? 1 : 0))) return p == 0 ? "홀수만" : "짝수만"; }
            if (Is(m, "winder")) { int n = WinderN(m); if (vals.Count != n) return "주사위 " + n + "개"; }
            return null;
        }
        // 홀짝 방패를 가진 몹이면 0(홀)/1(짝), 아니면 -1
        public static int Parity(Mon m) => Is(m, "oddeye") || Is(m, "mirrorlord") || Is(m, "fate") && m.g1 == 1 ? m.mode & 1 : -1;
        public static int WinderN(Mon m) => m.mode < 1 || m.mode > 3 ? 1 : m.mode;

        // 한 턴(내 턴 + 이어지는 적 턴)에 받는 피해 상한. g2 = 이번 턴 받은 피해. 남은 상한만큼만 들어간다
        public static int Cap45(Mon m) => Is(m, "bulwark") ? Math.Max(1, (m.max + 1) / 2) : Is(m, "mirrorlord") ? Math.Max(1, m.max / 4) : Is(m, "bellkeeper") && m.mode == 1 ? Math.Max(1, m.max / 6) : 0;
        public static int Cap45(State S, int c, Mon m, int d, bool dice, List<Ev> ev)
        {
            int cap = Cap45(m); if (cap <= 0) { if (Is(m, "bellkeeper")) m.g2 += d; return d; }
            int left = Math.Max(0, cap - m.g2), got = Math.Min(d, left);
            if (got < d)
            {
                ev.Add(new Ev { k = "cap", c = c, v = cap });
                if (Is(m, "mirrorlord") && dice) Reflect(S, c, d - got, ev);   // 거울 군주: 상한을 넘긴 만큼 되돌린다
            }
            m.g2 += got; return got;
        }

        // 처치 직후 (Hit의 처치 갈래, OnKill 다음). over = 넘친 피해
        static int blastDepth;
        public static void Death45(State S, int c, Mon m, int over, bool exact, bool dice, List<Ev> ev)
        {
            if (Is(m, "keg") && blastDepth < 4)   // 화약 고블린: 양옆 열 맨 앞 적에게 자기 최대 체력의 절반 (유물 피해: 방어도·룬·보호막은 그대로, 연쇄는 4번까지)
            {
                int bv = Math.Max(1, m.max / 2); blastDepth++; ev.Add(new Ev { k = "blast", c = c, v = bv });
                foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)) Hit(S, n, bv, false, ev);
                blastDepth--;
            }
            if (Is(m, "mirror") && dice && !exact && over > 0) Reflect(S, c, over, ev);   // 거울 기사: 넘친 피해를 되돌린다 (퍼펙트면 없음)
        }
        // 플레이어에게 되돌리는 피해 (방어 먼저, 상한 MirrorMax). 가시 기사와 같은 barb 이벤트
        static void Reflect(State S, int c, int v, List<Ev> ev)
        {
            v = Math.Min(MirrorMax, v); if (v <= 0) return;
            int bb = Math.Min(S.block, v); S.block -= bb; S.hp -= v - bb; ev.Add(new Ev { k = "barb", c = c, v = v - bb, b = bb, t = "mirror" });
        }

        // 적 턴 시작 (빙결·혼란 턴 제외: 공격하지 않는다): 파쇄병이 이번에 공격하면 방어칸 가장 낮은 주사위 하나가 빠진다
        public static void Pre45(State S, List<Ev> ev)
        {
            if (S.skillOn == "freeze" || S.skillOn == "confuse") return;
            int bc = -1;
            for (int c = 0; c < S.cols.Count && bc < 0; c++) { var col = S.cols[c]; if (col.Count > 0 && !Held(S, c) && !IceAt(S, c) && Is(col[0], "breaker") && col[0].cd <= 1) bc = c; }
            if (bc < 0) return;
            var low = S.dice.Where(d => d.at == Def && !d.rusty).Select(d => d.v).DefaultIfEmpty(0).Min(); if (low <= 0) return;
            int cut = Math.Min(low, S.block); S.block -= cut; ev.Add(new Ev { k = "crush", c = bc, v = cut });
        }
        public static bool BreakerNext(State S) => S.cols.Select((col, c) => (col, c)).Any(x => x.col.Count > 0 && !Held(S, x.c) && Is(x.col[0], "breaker") && x.col[0].cd <= 1);

        // 몹 한 마리가 행동한 직후 (공격·기존 기믹 뒤)
        public static void Act45(State S, int c, Mon m, List<Ev> ev)
        {
            string t = m.t;
            if (t == "clockwright" || t == "winder") Tick(S, m, ev, c);   // 시계공·태엽 집행관: 다른 앞줄 적 대기 −1 (최소 1)
            if (t == "winder") { m.mode = WinderN(m) % 3 + 1; ev.Add(new Ev { k = "gim", c = c, v = m.mode }); }
            if (t == "oddeye" || t == "mirrorlord" || t == "fate" && m.g1 == 1) { m.mode ^= 1; ev.Add(new Ev { k = "gim", c = c, v = m.mode }); }
            if (t == "bellkeeper" && m.mode == 0) { string s = (m.grown++ & 1) == 0 ? "clockwright" : "keg"; Call(S, s, c, ev, BellSummonMax); }
            if (t == "fate") { if (m.g1 == 0) Call(S, "oddeye", c, ev, FateSummonMax); else if (m.g1 == 1) Call(S, "mirror", c, ev, 1); }
        }
        static void Tick(State S, Mon src, List<Ev> ev, int c)
        {
            for (int k = 0; k < S.cols.Count; k++) { var col = S.cols[k]; if (col.Count == 0 || Held(S, k)) continue; var o = col[0]; if (o == src || o.cd <= 1) continue; o.cd--; ev.Add(new Ev { k = "tick", c = k, v = c }); }
        }
        // 보스·엘리트가 부르는 몹 (쇠조각 없음, 동시에 max까지)
        static void Call(State S, string t, int src, List<Ev> ev, int max)
        {
            if (S.cols.Sum(col => col.Count(x => x.t == t && x.noScrap)) >= max) return;
            int o2 = SlotFor(S, t, false); if (o2 < 0) return;
            var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = t });
        }

        // 적 행동이 다 끝난 뒤 (KingTurn 옆): 종지기 시계, 마지막 눈 눈 굴림·페이즈
        public static void Boss45(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++) foreach (var m in S.cols[c].ToList())
            {
                if (m.t == "bellkeeper") Bell(S, c, m, ev);
                else if (m.t == "fate") Fate(S, c, m, ev);
            }
        }
        // 종지기: g1 = 자정 시계, g2 = 이번 턴 받은 피해, mode 0/1 = 페이즈, grown = 소환 번갈아
        static void Bell(State S, int c, Mon m, List<Ev> ev)
        {
            if (m.g1 <= 0) m.g1 = BellStart;
            if (m.mode == 0 && m.hp * 2 <= m.max) { m.mode = 1; m.atk = BellP2Atk; m.every = BellP2Every; m.cd = 2; m.g1 = Math.Min(m.g1, BellStart2); ev.Add(new Ev { k = "phase2", c = c }); }   // 2페이즈: 1턴 비틀거림
            if (m.g2 >= Math.Max(1, m.max * 3 / 20) && m.g1 < BellStart) { m.g1++; ev.Add(new Ev { k = "gim", c = c, v = m.g1 }); }   // 크게 맞으면 시계가 되감긴다
            m.g2 = 0;
            if (--m.g1 > 0) { ev.Add(new Ev { k = "clock", c = c, v = m.g1 }); return; }
            HeavyHit(S, c, m, BellDmg, ev);   // 타종: 방어로 절반까지만 (2026-12-22)
            for (int k = 0; k < S.cols.Count; k++) if (S.cols[k].Count > 0 && !Held(S, k) && S.cols[k][0] != m) S.cols[k][0].cd = 1;   // 종이 울리면 모두 다음 턴에 덤빈다
            m.g1 = m.mode == 0 ? BellStart : BellStart2;
        }
        // 마지막 눈: g1 = 페이즈 0/1/2, g2 = 3페이즈 종말 카운트, 매 적 턴 끝에 운명의 눈 N을 굴린다
        //  1페이즈: N 눈이 섞인 공격은 금지 (ban), 공격 = FateP1K·N+FateP1Add / 2페이즈: 홀짝 방패 / 3페이즈: N 룬, 매 턴 공격, 종말 0이면 매 턴 FateDoomDmg
        static void Fate(State S, int c, Mon m, List<Ev> ev)
        {
            int p = m.hp * 3 <= m.max ? 2 : m.hp * 3 <= 2 * m.max ? 1 : 0;
            if (p > m.g1)
            {
                m.g1 = p; m.cd = m.every + 1; ev.Add(new Ev { k = "phase2", c = c, v = p });
                if (p == 1) { m.atk = FateP2Atk; m.ban = 0; }
                if (p == 2) { m.atk = FateP3Atk; m.every = 1; m.cd = 2; m.ban = 0; m.g2 = FateDoom; }
            }
            int n = RuneRoll(S);
            if (m.g1 == 0) { m.ban = n; m.atk = FateP1K * n + FateP1Add; }   // 2026-12-22: 3N → 4N+4
            else if (m.g1 == 2)
            {
                m.rune = n;
                if (m.g2 > 0) { m.g2--; ev.Add(new Ev { k = "clock", c = c, v = m.g2 }); }
                else HeavyHit(S, c, m, FateDoomDmg, ev);   // 종말: 방어로 절반까지만 (2026-12-22)
            }
            if (S.turn > FateRageTurn) { m.atk = (m.g1 == 0 ? FateP1K * n + FateP1Add : m.g1 == 1 ? FateP2Atk : FateP3Atk) + Math.Min(FateRageMax, 2 * (S.turn - FateRageTurn)); }   // 소프트 격노: 오래 끌면 턴마다 공격 +2 (2026-12-22)
            ev.Add(new Ev { k = "gim", c = c, v = n });
        }
        public const int FateRageTurn = 14;

        // 적 턴 맨 끝 (위층 적이 내려온 뒤): 매복 암살자 무장/기습, 피해 상한 초기화
        //  ambusher g1 = 1: 뒷줄에서 기다리는 중 → 맨 앞에 서는 순간 대기 1
        public static void Post45(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++)
            {
                var col = S.cols[c];
                for (int r = 0; r < col.Count; r++)
                {
                    var m = col[r];
                    if (m.t == "ambusher") { if (r > 0) m.g1 = 1; else if (m.g1 == 1 && !Held(S, c)) { m.g1 = 0; if (m.cd > 1) { m.cd = 1; ev.Add(new Ev { k = "ambush", c = c }); } } }
                    if (m.t == "bulwark" || m.t == "mirrorlord") m.g2 = 0;   // 종지기는 Bell, 마지막 눈은 g2를 종말 카운트로 쓴다
                    if (m.t == "bellkeeper" && S.skillOn == "freeze") m.g2 = 0;   // 빙결 턴엔 Bell이 안 돈다: 상한이 다음 턴까지 닫혀 있지 않게
                }
            }
        }

        // 다시 굴릴 때마다: 감시의 눈(앞줄) 대기 −1 (최소 1)
        public static void Reroll45(State S)
        {
            for (int c = 0; c < S.cols.Count; c++) { var col = S.cols[c]; if (col.Count > 0 && !Held(S, c) && col[0].t == "watcher" && col[0].cd > 1) col[0].cd--; }
        }

        // 몬스터 머리 위 작은 표시 (MonsterView). null = 없음
        public static string Badge45(Mon m)
        {
            int p = Parity(m); if (p >= 0) return p == 0 ? "홀" : "짝";
            switch (m.t)
            {
                case "winder": return "×" + WinderN(m);
                case "bulwark": return "≤" + Math.Max(0, Cap45(m) - m.g2);
                case "bellkeeper": return "종 " + Math.Max(1, m.g1 <= 0 ? BellStart : m.g1);
                case "fate": return m.g1 == 2 ? (m.g2 > 0 ? "종말 " + m.g2 : "종말!") : null;
                case "breaker": return "파쇄";
                case "watcher": return "감시";
                case "ambusher": return m.g1 == 1 ? "매복" : null;
                case "keg": return "폭발";
                case "mirror": return "반사";
                case "clockwright": return "태엽";
            }
            return null;
        }
    }
}
