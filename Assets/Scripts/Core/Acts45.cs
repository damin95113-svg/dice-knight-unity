// 4막(톱니 시계탑)·5막(공허의 성좌) 몹 기믹·엘리트·보스 (사용자 2026-12-22 "4막 5막도 만들어줘. 몹 기믹 더 풍부하게", Fable 설계)
// 숫자는 몬스터 체력·공격·대기·비용만 balance/balance.json, 기믹 상수는 아래 (나중에 표로 옮긴다).
// Rules.cs 쪽 훅: Hit(Miss45·Cap45·Death45) · ResolveEnemies(Pre45·Act45·Boss45·Post45) · Reroll(Reroll45). Mon.g1/g2 는 기믹 상태.
//
// 엘리트·보스 공격 패턴 (사용자 2026-12-26 "4/5 막 엘리트와 보스 공격 패턴을 정교하게 짜줘. 주변 몹도 논리적으로 파훼 가능하게", Fable 검토 반영)
//  공통 문법: 큰 수는 한 턴 앞서 머리 위 표시·공격력·대기로 예고한다 / 방어 말고도 주사위로 푸는 길이 있다 / 큰 수 뒤엔 틈이 온다 / 같이 나오는 몹은 보스 규칙의 일부다
//  태엽 집행관 (21층): 하나·둘·셋·풀림 네 박자. ×N 박자엔 주사위 정확히 N개 + 공격 N배, 셋에서 다른 적 재촉, 풀림은 공격·규칙 없는 틈
//  종지기 (24층): 자정 시계 = 매 턴 −1, 시계공이 행동하면 −1 더, 시계공을 잡으면 되감긴다. 0이면 타종(강타) + 모두 다음 턴 공격. 2페이즈는 소환 없이 짧은 시계 + 턴 피해 상한, 타종 다음 턴엔 상한이 풀린다
//  거울 군주 (27층): 홀짝 방패 + 턴 피해 상한. 주사위 공격이 상한을 넘기면 그 열에 놓은 눈의 합만큼 적 턴에 되받아친다 (작은 눈으로 때리고 큰 눈으로 막는다)
//  마지막 눈 (30층): 운명의 눈 N 하나가 규칙·공격력·시한을 다 정한다. 매 턴 공격 N×FateK(+페이즈 가산), 1페이즈 N 금지 → 2페이즈 N과 같은 홀짝만 → 3페이즈 N이 없으면 절반, N이 1→6으로 차오른 뒤엔 종말 강타
//  숫자는 balance.json boss45 구역 (밸런스 랩·QA --sets 로 바로 바꿔 본다)
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class Mon { public int g1, g2; }   // g1·g2: 4·5막 기믹 상태 (몹마다 뜻이 다름, 아래 주석)

    public partial class MonDef { public string kin; }   // 이 몹의 4·5막 기믹을 그대로 쓰는 바리에이션 (Rules.Kin)
    public static partial class Rules
    {
        // ── 기믹 상수 ──
        // KegBlast · BellStart · BellStart2 · BellDmg · BellP2Atk · BellRewind · BellSummonMax · BellCapDiv · MirrorCapDiv · FateK · FateAdd1~3 · FateDoomDmg · FateSummonMax → balance/balance.json boss45
        public const int BellP1Every = 2, BellP2Every = 1;
        public const int MirrorMax = 10;   // 거울 기사: 되돌리는 피해 상한 (거울 군주의 되받아치기는 상한 없음)
        public static int FateAtk(int phase, int n) => FateK * n + (phase <= 0 ? FateAdd1 : phase == 1 ? FateAdd2 : FateAdd3);
        public static int FateMaxAtk => FateAtk(2, 6);
        public static int KegBlastOf() => Math.Max(1, MON["keg"].hp * KegBlast);   // 폭발은 막 체력 배수와 무관한 고정 값 (배수를 내려도 "보스 옆에서 터뜨린다"는 수가 줄지 않게)

        public static string Kin(Mon m) => MON[m.t].kin ?? m.t;   // 엘리트·보스 바리에이션: kin 이 있으면 그 몹의 기믹을 그대로 쓴다 (예: 감시탑장 kin watcher)
        static bool Is(Mon m, string id) => m != null && Kin(m) == id;

        // 공격이 통째로 빗나가나 (주사위 공격만). Rules.Miss 다음에 본다
        //  oddeye·mirrorlord·fate 2페이즈: mode 0 = 홀수만 / 1 = 짝수만, 다른 눈이 하나라도 섞이면 튕긴다
        //  winder: 이 열에 주사위가 정확히 N개 (N = mode, 1→2→3 순환)
        public static string Miss45(State S, int c, Mon m, List<int> vals)
        {
            if (vals == null || vals.Count == 0) return null;
            if (Parity(m) >= 0) { int p = Parity(m); if (vals.Any(v => v % 2 != (p == 0 ? 1 : 0))) return p == 0 ? "홀수만" : "짝수만"; }
            if (Is(m, "winder") && !WinderFree(m)) { int n = WinderN(m); if (vals.Count != n) return "주사위 " + n + "개"; }
            return null;
        }
        // 홀짝 방패를 가진 몹이면 0(홀)/1(짝), 아니면 -1
        public static int Parity(Mon m) => Is(m, "oddeye") || Is(m, "mirrorlord") || Is(m, "fate") && m.g1 == 1 ? m.mode & 1 : -1;
        public static int WinderN(Mon m) => m.mode < 1 || m.mode > 3 ? 1 : m.mode;
        public static bool WinderFree(Mon m) => m.g1 == 1;   // 풀림 박자: 공격도 개수 규칙도 없다

        // 한 턴(내 턴 + 이어지는 적 턴)에 받는 피해 상한. g2 = 이번 턴 받은 피해. 남은 상한만큼만 들어간다
        public static int Cap45(Mon m) => Is(m, "bulwark") ? Math.Max(1, (m.max + 1) / 2) : Is(m, "mirrorlord") ? (m.gx == 1 ? 0 : Math.Max(1, m.max / Math.Max(1, MirrorCapDiv))) : Is(m, "bellkeeper") && m.mode == 1 && m.gx != 1 ? Math.Max(1, m.max / Math.Max(1, BellCapDiv)) : 0;   // 종지기 gx = 1: 타종 다음 턴, 거울 군주 gx = 1: 공격한 다음 턴 (틈: 상한 없음)
        public static int Cap45(State S, int c, Mon m, int d, bool dice, List<Ev> ev)
        {
            if (m.t == "rift_lord" && m.g2 == 1 && d > 1) { d = (d + 1) / 2; ev.Add(new Ev { k = "pop", c = c, t = "균열 보호 ½", b = 3 }); }   // 균열의 군주: 균열이 열려 있는 동안은 피해를 절반만 받는다 (균열부터 닫아야 제대로 들어간다)
            int cap = Cap45(m); if (cap <= 0) { if (Is(m, "bellkeeper")) m.g2 += d; return d; }
            int left = Math.Max(0, cap - m.g2), got = Math.Min(d, left);
            if (got < d)
            {
                ev.Add(new Ev { k = "cap", c = c, v = cap });
                if (Is(m, "mirrorlord") && dice) m.g1 = Math.Max(m.g1, S.dice.Where(x => x.at == c && !x.rusty).Sum(x => x.v));   // 거울 군주: 상한을 넘긴 주사위 공격은 그 열 눈의 합으로 적 턴에 돌아온다 (Boss45 → MirrorStrike)
            }
            m.g2 += got; return got;
        }

        // 처치 직후 (Hit의 처치 갈래, OnKill 다음). over = 넘친 피해
        static int blastDepth;
        public static void Death45(State S, int c, Mon m, int over, bool exact, bool dice, List<Ev> ev)
        {
            if (Is(m, "clockwright")) for (int k = 0; k < S.cols.Count; k++) foreach (var b in S.cols[k]) if (b.t == "bellkeeper" && b.mode == 0 && b.g1 > 0 && b.g1 < BellStart) { b.g1 = Math.Min(BellStart, b.g1 + BellRewind); ev.Add(new Ev { k = "clock", c = k, v = b.g1 }); }   // 시계공을 잡으면 자정 시계가 되감긴다 (1페이즈만)
            if (m.t == "fissure") for (int k = 0; k < S.cols.Count; k++) foreach (var b in S.cols[k]) if (b.t == "rift_lord") { b.cd += RiftStagger; b.g1 = RiftReopen; b.g2 = 0; ev.Add(new Ev { k = "pop", c = k, t = "비틀 +" + RiftStagger, b = 2 }); }   // 균열을 닫으면 군주가 비틀거리고(대기 +) RiftReopen턴 뒤에야 다시 연다
            if (Is(m, "keg") && blastDepth < 4)   // 화약 고블린: 양옆 열 맨 앞 적에게 고정 피해 KegBlastOf (유물 피해: 방어도·룬·보호막은 그대로, 연쇄는 4번까지)
            {
                int bv = KegBlastOf(); blastDepth++; ev.Add(new Ev { k = "blast", c = c, v = bv });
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
            foreach (var col in S.cols) foreach (var m in col) if (m.t == "mirrorlord") m.gx = 0;   // 거울 군주의 틈은 한 턴뿐 (이번 적 턴에 다시 치면 Act45가 다시 연다)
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
            if (t == "clockwright")   // 시계공: 다른 앞줄 적 대기 −1 (최소 1), 종지기의 자정 시계도 1 당긴다 (2 밑으로는 못 당긴다: 타종 전 한 턴은 늘 "종 1"로 보인다)
            {
                Tick(S, m, ev, c);
                for (int k = 0; k < S.cols.Count; k++) foreach (var b in S.cols[k]) if (b.t == "bellkeeper" && b.g1 > 2) { b.g1--; ev.Add(new Ev { k = "clock", c = k, v = b.g1 }); }
            }
            if (t == "plate_warden" && Plates(m) < MON[m.t].plates) { m.pl++; ev.Add(new Ev { k = "pop", c = c, t = "겹방패 " + m.pl, b = 3 }); }   // 성좌의 방패지기: 공격할 때마다 방패를 한 겹 다시 든다 (벗기는 턴 → 열린 턴)
            if (t == "watcher" && m.g1 > 0) { m.atk = Math.Max(0, m.atk - m.g1); m.g1 = 0; }   // 감시탑장: 리롤로 쌓인 공격은 한 번 치면 풀린다
            if (t == "winder") Winder(S, c, m, ev);
            if (t == "oddeye" || t == "mirrorlord") { m.mode ^= 1; ev.Add(new Ev { k = "gim", c = c, v = m.mode }); }
            if (t == "mirrorlord") m.gx = 1;   // 거울을 휘두른 다음 턴은 틈: 한 턴 피해 상한이 없다 (큰 수 뒤의 빈틈)
            if (t == "bellkeeper" && m.mode == 0) { string s = (m.grown++ & 1) == 0 ? "clockwright" : "keg"; Call(S, s, c, ev, BellSummonMax); }
            if (t == "fate" && (m.grown++ & 1) == 0) { if (m.g1 == 1) Call(S, "mirror", c, ev, 1); else Call(S, "oddeye", c, ev, m.g1 == 0 ? FateSummonMax : 1); }   // 두 번 행동에 한 번 부른다. 3페이즈에도 점쟁이 하나 (처치로 차는 스킬이 죽지 않게)
        }
        // 태엽 집행관: mode = N(1~3), g1 = 1 풀림, g2 = 한 번 치는 힘 (처음 공격력). 하나(1배) → 둘(2배) → 셋(3배, 다른 적 재촉) → 풀림(공격·규칙 없음) → 하나 …
        static void Winder(State S, int c, Mon m, List<Ev> ev)
        {
            if (m.g2 <= 0) m.g2 = Math.Max(1, m.atk / Math.Max(1, WinderN(m)));
            if (WinderFree(m)) { m.g1 = 0; m.mode = 1; m.atk = m.g2; }
            else if (WinderN(m) < 3) { m.mode = WinderN(m) + 1; m.atk = m.g2 * m.mode; }
            else { Tick(S, m, ev, c); m.g1 = 1; m.mode = 1; m.atk = 0; }   // 셋을 치고 나면 태엽이 풀린다
            m.cd = 1; ev.Add(new Ev { k = "gim", c = c, v = m.mode });
        }
        static void Tick(State S, Mon src, List<Ev> ev, int c)
        {
            for (int k = 0; k < S.cols.Count; k++) { var col = S.cols[k]; if (col.Count == 0 || Held(S, k)) continue; var o = col[0]; if (o == src || o.cd <= 1 || (o.t == "bellkeeper" && o.g1 == 1)) continue; /* 타종 턴(종 1)의 종지기는 재촉받지 않는다: 종과 공격이 겹치지 않게 */ o.cd--; ev.Add(new Ev { k = "tick", c = k, v = c }); }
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
                else if (m.t == "rift_lord") RiftLord(S, c, m, ev);
                else if (m.t == "mirrorlord" && m.g1 > 0 && S.cols[c].Count > 0 && S.cols[c][0] == m) MirrorStrike(S, c, m, ev);
            }
        }
        // 균열의 군주: 판에 작은 균열을 하나 연다 (첫 적 턴 끝). 균열이 살아 있는 동안 증원이 두 배 빨리 온다 (fissure.portal).
        // 균열이 열려 있는 동안 군주는 피해를 절반만 받는다 (g2 = 1, Cap45). 균열을 닫으면(처치, Death45) 군주가 비틀거리고 RiftReopen턴 뒤에 다시 연다. g1 = 다시 열 때까지 남은 적 턴
        static void RiftLord(State S, int c, Mon m, List<Ev> ev)
        {
            if (S.cols.Any(col => col.Any(x => x.t == "fissure"))) return;
            if (m.g1 > 0 && --m.g1 > 0) return;
            Call(S, "fissure", c, ev, 1); m.g2 = S.cols.Any(col => col.Any(x => x.t == "fissure")) ? 1 : 0;   // g2 = 1: 균열이 열려 있다 (피해 절반)
        }
        // 거울 군주의 되받아치기: 이번 턴 상한을 넘긴 주사위 공격이 있었으면 그 열에 놓인 눈의 합 (g1) 만큼 친다. 방어로 막힌다
        static void MirrorStrike(State S, int c, Mon m, List<Ev> ev)
        {
            int raw = m.g1; m.g1 = 0; int b = Math.Min(S.block, raw); S.block -= b; S.hp -= raw - b;
            ev.Add(new Ev { k = "hit", c = c, v = raw - b, b = b, t = m.t });
        }
        // 종지기: g1 = 자정 시계, g2 = 이번 턴 받은 피해, mode 0/1 = 페이즈, grown = 소환 번갈아, gx = 1 타종 다음 턴 (2페이즈 상한 없음)
        //  시계는 매 적 턴 −1, 시계공이 행동할 때마다 −1 더 (Act45), 1페이즈에 시계공을 잡으면 +BellRewind (Death45). 크게 때려서 되감는 규칙은 없앴다 (센 빌드는 종을 한 번도 안 들었다)
        static void Bell(State S, int c, Mon m, List<Ev> ev)
        {
            if (m.g1 <= 0) m.g1 = BellStart;   // Init45 없이 세운 판 (시계공은 1 밑으로 당기지 않는다)
            m.gx = 0;
            if (m.mode == 0 && m.hp * 2 <= m.max) { m.mode = 1; m.atk = BellP2Atk; m.every = BellP2Every; m.cd = 2; m.g1 = BellStart2 + 1; ev.Add(new Ev { k = "phase2", c = c }); }   // 2페이즈: 1턴 비틀거림, 시계는 BellStart2 에서 다시 (되감기 없음)
            m.g2 = 0;
            if (--m.g1 > 0)
            {
                if (m.g1 == 1 && m.cd <= 1) m.cd = 2;   // 종을 치는 턴엔 종지기 본인은 치지 않는다 (타종과 공격이 겹쳐 한 턴에 몰리지 않게, 공격은 다음 턴으로)
                ev.Add(new Ev { k = "clock", c = c, v = m.g1 }); return;
            }
            HeavyHit(S, c, m, BellDmg, ev);   // 타종: 방어로 절반까지만
            for (int k = 0; k < S.cols.Count; k++) if (S.cols[k].Count > 0 && !Held(S, k) && S.cols[k][0] != m) S.cols[k][0].cd = 1;   // 종이 울리면 모두 다음 턴에 덤빈다
            m.g1 = m.mode == 0 ? BellStart : BellStart2; if (m.mode == 1) m.gx = 1;   // 타종 다음 턴은 틈: 2페이즈 상한이 없다
            ev.Add(new Ev { k = "clock", c = c, v = m.g1 });
        }
        // 마지막 눈: g1 = 페이즈 0/1/2, gx = 운명의 눈 N, g2 = 3페이즈에서 N이 6에 닿은 뒤 지난 턴 수 (1부터 종말), grown = 소환 번갈아
        //  매 적 턴 끝에 다음 턴의 N을 정하고 공격력을 맞춘다 (플레이어는 한 턴 내내 N을 보고 놓는다). 페이즈가 바뀌면 한 번 쉰다 (cd 2)
        //  1페이즈: N 금지 (ban) / 2페이즈: N과 같은 홀짝만 (mode) / 3페이즈: N 룬 (없으면 절반, SoftRune), N은 굴리지 않고 1 → 6, 6에 닿은 뒤엔 매 턴 FateDoomDmg 강타
        static void Fate(State S, int c, Mon m, List<Ev> ev)
        {
            int p = m.hp * 3 <= m.max ? 2 : m.hp * 3 <= 2 * m.max ? 1 : 0; bool turned = p > m.g1;
            if (turned) { m.g1 = p; m.cd = 2; m.ban = 0; m.rune = 0; m.g2 = 0; if (p == 2) m.gx = 0; ev.Add(new Ev { k = "phase2", c = c, v = p }); }
            int n;
            if (m.g1 == 2)
            {
                if (m.gx >= 6 && !turned) { if (m.g2++ > 0) HeavyHit(S, c, m, FateDoomDmg, ev); else ev.Add(new Ev { k = "pop", c = c, t = "종말이 온다", b = 3 }); }   // 6에 닿은 다음 턴부터 종말 (한 턴 앞서 알린다)
                n = Math.Min(6, turned ? FateStart3 : m.gx + 1); m.rune = n;
            }
            else { n = RuneRoll(S); if (m.g1 == 0) m.ban = n; else m.mode = n % 2 == 1 ? 0 : 1; }
            m.gx = n; m.atk = FateAtk(m.g1, n); m.every = 1;
            ev.Add(new Ev { k = "gim", c = c, v = n });
        }
        public static bool FateDoomOn(Mon m) => Is(m, "fate") && m.g1 == 2 && m.gx >= 6 && m.g2 > 0;
        // 3페이즈 마지막 눈의 룬은 무른 룬: 맞는 눈이 없어도 주사위 공격은 절반이 들어간다 (주사위가 적은 직업이 한 턴을 통째로 날리지 않게)
        public static bool SoftRune(Mon m) => Is(m, "fate") && m.g1 == 2;
        // 층 시작 (LateStagger 첫머리): 보스 첫 턴 상태. 마지막 눈은 첫 눈을 굴려 보여 주고 첫 적 턴은 쉰다
        public static void Init45(State S)
        {
            int tw = 0;
            foreach (var col in S.cols) foreach (var m in col)
            {
                if (MON[m.t].twin && MON[m.t].boss) { m.mode = tw & 1; m.every = m.cd = 2 + (tw++ & 1); m.kindled = true; }   // 쌍둥이 별: 홀짝이 서로 반대로 시작하고, 한쪽은 2턴·다른 쪽은 3턴마다 친다 → 6턴마다 둘이 겹쳐 함께 친다 (대기가 둘 다 1이면 예고)
                if (m.t == "bellkeeper") m.g1 = BellStart;
                else if (m.t == "winder") { m.mode = 1; m.g2 = Math.Max(1, m.atk); m.cd = 1; }
                else if (m.t == "fate") { int n = RuneRoll(S); m.gx = n; m.ban = n; m.atk = FateAtk(0, n); m.every = 1; m.cd = 2; }
            }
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
                    if (Is(m, "bulwark") || m.t == "mirrorlord") m.g2 = 0;   // 종지기는 Bell, 마지막 눈은 g2를 종말 카운트로 쓴다
                    if (m.t == "mirrorlord") m.g1 = 0;   // 못 친 되받아치기(빙결 턴)는 사라진다
                    if (m.t == "bellkeeper" && S.skillOn == "freeze") m.g2 = 0;   // 빙결 턴엔 Bell이 안 돈다: 상한이 다음 턴까지 닫혀 있지 않게
                }
            }
        }

        // 다시 굴릴 때마다: 감시의 눈(앞줄) 대기 −1 (최소 1)
        public static void Reroll45(State S)
        {
            for (int c = 0; c < S.cols.Count; c++) { var col = S.cols[c]; if (col.Count > 0 && !Held(S, c) && Is(col[0], "watcher")) { var w = col[0]; bool el = MON[w.t].elite; if (w.cd > (el ? Math.Max(1, WardenFloor) : 1)) w.cd--; if (el && WardenGrow > 0 && w.g1 < WardenGrowMax) { int g = Math.Min(WardenGrow, WardenGrowMax - w.g1); w.atk += g; w.g1 += g; } } }   /* 감시탑장(엘리트)은 WardenFloor 밑으로는 안 당겨진다: 리롤을 많이 해도 매 턴 치지는 않는다 */
        }

        // 몬스터 머리 위 작은 표시 (MonsterView). null = 없음
        public static string Badge45(Mon m)
        {
            int p = Parity(m); if (p >= 0) { string ps = p == 0 ? "홀" : "짝"; return m.t != "mirrorlord" ? ps : m.gx == 1 ? "틈! " + ps : ps + " ≤" + Math.Max(0, Cap45(m) - m.g2); }
            switch (Kin(m))
            {
                case "winder": return WinderFree(m) ? "풀림" : "×" + WinderN(m);
                case "bulwark": return "≤" + Math.Max(0, Cap45(m) - m.g2);
                case "bellkeeper": return m.gx == 1 && m.mode == 1 ? "틈! 종 " + Math.Max(1, m.g1) : "종 " + Math.Max(1, m.g1 <= 0 ? BellStart : m.g1);
                case "fate": return m.g1 == 2 ? (FateDoomOn(m) ? "종말!" : "눈 " + m.gx + "/6") : m.gx > 0 ? "눈 " + m.gx : null;
                case "rift_lord": return m.g2 == 1 ? "보호 ½" : "틈!";
                case "breaker": return "파쇄";
                case "watcher": return m.g1 > 0 ? "감시 +" + m.g1 : "감시";
                case "ambusher": return m.g1 == 1 ? "매복" : null;
                case "keg": return "폭발";
                case "mirror": return "반사";
                case "clockwright": return "태엽";
            }
            return null;
        }
    }
}
