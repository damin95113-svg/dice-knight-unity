// 옛 4·5막 몹 기믹 (사용자 2026-12-22 "몹 기믹 더 풍부하게"). 4·5막은 2026-12-26 폐지 (사용자 "4막 5막은 완전히 폐지"):
// 19~30층과 그 엘리트·보스는 지웠고, 일반 몹 기믹만 남겨 2·3막 배치에 쓴다.
// Rules.cs 쪽 훅: Hit(Miss45·Cap45·Death45) · ResolveEnemies(Pre45·Act45·Post45) · Reroll(Reroll45). Mon.g1/g2 는 기믹 상태.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class Mon { public int g1, g2; }   // g1·g2: 기믹 상태 (몹마다 뜻이 다름, 아래 주석)

    public partial class MonDef { public string kin; }   // 이 몹의 기믹을 그대로 쓰는 바리에이션 (Rules.Kin)
    public static partial class Rules
    {
        // ── 기믹 상수 ──
        // KegBlast → balance/balance.json boss45
        public const int MirrorMax = 10;   // 거울 기사: 되돌리는 피해 상한
        public static int KegBlastOf() => Math.Max(1, MON["keg"].hp * KegBlast);   // 폭발 기본값: 막 체력 배수와 무관한 고정 값 (1·2막의 모든 적, 그리고 어느 막이든 엘리트·보스에게)
        // 3막부터(체력 배수가 큰 막) 일반 몹에게는 KegBlastLate: 60 으로는 쥐·임프만 죽어 "옆에서 터뜨린다"는 수가 사라진다 (2026-12-26 기믹 배치)
        public static int KegBlastOf(State S, Mon target) => target != null && !MON[target.t].boss && !MON[target.t].elite && !MON[target.t].royal && Act(S.stage) >= 2 && KegBlastLate > 0 ? KegBlastLate : KegBlastOf();

        public static string Kin(Mon m) => MON[m.t].kin ?? m.t;   // 엘리트·보스 바리에이션: kin 이 있으면 그 몹의 기믹을 그대로 쓴다 (예: 감시탑장 kin watcher)
        static bool Is(Mon m, string id) => m != null && Kin(m) == id;

        // 공격이 통째로 빗나가나 (주사위 공격만). Rules.Miss 다음에 본다
        //  oddeye: mode 0 = 홀수만 / 1 = 짝수만, 다른 눈이 하나라도 섞이면 튕긴다
        public static string Miss45(State S, int c, Mon m, List<int> vals)
        {
            if (vals == null || vals.Count == 0) return null;
            if (Parity(m) >= 0) { int p = Parity(m); if (vals.Any(v => v % 2 != (p == 0 ? 1 : 0))) return p == 0 ? "홀수만" : "짝수만"; }
            return null;
        }
        // 홀짝 방패를 가진 몹이면 0(홀)/1(짝), 아니면 -1
        public static int Parity(Mon m) => Is(m, "oddeye") ? m.mode & 1 : -1;

        // 한 턴(내 턴 + 이어지는 적 턴)에 받는 피해 상한. g2 = 이번 턴 받은 피해. 남은 상한만큼만 들어간다
        public static int Cap45(Mon m) => Is(m, "bulwark") ? Math.Max(1, (m.max + 1) / 2) : 0;
        public static int Cap45(State S, int c, Mon m, int d, bool dice, List<Ev> ev)
        {
            int cap = Cap45(m); if (cap <= 0) return d;
            int left = Math.Max(0, cap - m.g2), got = Math.Min(d, left);
            if (got < d) ev.Add(new Ev { k = "cap", c = c, v = cap });
            m.g2 += got; return got;
        }

        // 처치 직후 (Hit의 처치 갈래, OnKill 다음). over = 넘친 피해
        static int blastDepth;
        public static void Death45(State S, int c, Mon m, int over, bool exact, bool dice, List<Ev> ev)
        {
            if (Is(m, "keg") && blastDepth < 4)   // 화약 고블린: 양옆 열 맨 앞 적에게 고정 피해 KegBlastOf (유물 피해: 방어도·룬·보호막은 그대로, 연쇄는 4번까지)
            {
                blastDepth++; ev.Add(new Ev { k = "blast", c = c, v = KegBlastOf(S, m) });
                foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)) Hit(S, n, KegBlastOf(S, S.cols[n][0]), false, ev);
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
            string t = Kin(m);
            if (t == "clockwright") Tick(S, m, ev, c);   // 시계공: 다른 앞줄 적 대기 −1 (최소 1)
            if (t == "oddeye") { m.mode ^= 1; ev.Add(new Ev { k = "gim", c = c, v = m.mode }); }
        }
        static void Tick(State S, Mon src, List<Ev> ev, int c)
        {
            for (int k = 0; k < S.cols.Count; k++) { var col = S.cols[k]; if (col.Count == 0 || Held(S, k)) continue; var o = col[0]; if (o == src || o.cd <= 1) continue; o.cd--; ev.Add(new Ev { k = "tick", c = k, v = c }); }
        }
        // 보스·엘리트가 부르는 몹 (쇠조각 없음, 동시에 max까지). 지금은 쓰는 곳이 없다 (새 보스용으로 남김)
        static void Call(State S, string t, int src, List<Ev> ev, int max)
        {
            if (S.cols.Sum(col => col.Count(x => x.t == t && x.noScrap)) >= max) return;
            int o2 = SlotFor(S, t, false); if (o2 < 0) return;
            var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = t });
        }

        // 층 시작 (LateStagger 첫머리): 쌍둥이 보스가 있으면 홀짝과 박자를 서로 어긋나게 세운다 (한쪽 2턴·다른 쪽 3턴)
        public static void Init45(State S)
        {
            int tw = 0;
            foreach (var col in S.cols) foreach (var m in col) if (MON[m.t].twin && MON[m.t].boss) { m.mode = tw & 1; m.every = m.cd = 2 + (tw++ & 1); m.kindled = true; }
        }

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
                    if (Is(m, "ambusher")) { if (r > 0) m.g1 = 1; else if (m.g1 == 1 && !Held(S, c)) { m.g1 = 0; if (m.cd > 1) { m.cd = 1; ev.Add(new Ev { k = "ambush", c = c }); } } }
                    if (Is(m, "bulwark")) m.g2 = 0;
                }
            }
        }

        // 다시 굴릴 때마다: 감시의 눈(앞줄) 대기 −1 (최소 1)
        public static void Reroll45(State S)
        {
            for (int c = 0; c < S.cols.Count; c++) { var col = S.cols[c]; if (col.Count > 0 && !Held(S, c) && Is(col[0], "watcher") && col[0].cd > 1) col[0].cd--; }
        }

        // 몬스터 머리 위 작은 표시 (MonsterView). null = 없음
        public static string Badge45(Mon m)
        {
            int p = Parity(m); if (p >= 0) return p == 0 ? "홀" : "짝";
            switch (Kin(m))
            {
                case "bulwark": return "≤" + Math.Max(0, Cap45(m) - m.g2);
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
