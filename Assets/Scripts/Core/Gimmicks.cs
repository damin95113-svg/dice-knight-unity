// 몹 기믹 라이브러리 (사용자 2026-12-22 "몹 기믹 가벼운것부터 무거운것까지 기획해서 엔진내부에 배치", Fable 검토).
// 기믹은 MonDef 필드라서 어떤 몹에도 붙일 수 있다 (balance/balance.json mon 줄에 필드를 적으면 된다).
//  가벼움: regen N 재생 · tough N 단단한 껍질 · leech 흡혈 · drum N 북소리
//  중간:   enrage 분노 · undying 불사 · phase 무형 · hatch 부화
//  무거움: portal 차원 균열 · twin 쌍둥이
// Rules.cs 쪽 훅: Hit(Tough·Phase·Undying·Enrage·GimKill) · ResolveEnemies(GimAct·GimEnd·GimPost·PortalCd). 연출은 Ev "pop" (t = 글자, b = 색 0 금/1 빨강/2 초록/3 파랑)
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class MonDef
    {
        public int regen;      // 적 턴 끝, 이번 턴 안 맞았으면 체력 +N
        public int tough;      // (방어도 뒤) N 미만 피해는 튕긴다. 남은 체력과 똑같은 피해(퍼펙트)는 통과
        public bool leech;     // 공격으로 깎은 체력만큼 회복 (방어로 막힌 몫은 없음)
        public int drum;       // 행동할 때마다 다른 앞줄 적 공격 +N (적마다 DrumMax번까지). 공격하지 않는 지원형
        public bool enrage;    // 처음 체력 절반 이하가 되면 공격 ×1.5, 다음 적 턴에 바로 공격
        public bool undying;   // 처음 쓰러질 때 체력 절반으로 일어선다. 퍼펙트 처치면 일어서지 못한다
        public bool phase;     // 대기 2 이상일 때는 무형 (모든 피해 무효). 대기 1(공격 직전)에만 맞는다
        public string hatch;   // 행동할 차례가 오면 이 몹으로 깨어난다 (그 자리에서, 대기는 새 몹 값)
        public bool portal;    // 살아 있는 동안 증원 웨이브 간격 절반 (최소 1)
        public bool twin;      // 쌍둥이: 한쪽만 쓰러지면 적 턴 끝에 다른 쪽 옆에 체력 절반으로 다시 선다 (TwinRevives번까지). 같은 턴에 둘 다 잡아야 한다
    }
    public partial class Mon { public int dr, gx; }   // dr: 받은 북소리 횟수, gx: 이 라이브러리 기믹 상태 (불사 사용·분노·쌍둥이 부활 횟수)
    public partial class State { public int twinDown; }   // 이번 라운드(내 턴~적 턴)에 쓰러진 쌍둥이 수

    public static partial class Rules
    {
        public const int DrumMax = 2, TwinRevives = 2, DrumLate = 1;   // DrumLate: 3막부터 북 한 번에 오르는 공격 (적마다 한 번) (사용자 2026-12-24 최악 피해 상한)
        public static int DrumTimes(int stage) => Act(stage) >= 2 ? 1 : DrumMax;   // 3막부터 적마다 한 번만
        public static int DrumAmt(MonDef T, int stage) => Act(stage) >= 2 ? Math.Min(T.drum, DrumLate) : T.drum;

        static void GPop(List<Ev> ev, int c, string t, int color = 0) => ev.Add(new Ev { k = "pop", c = c, t = t, b = color });

        // Hit: 피해 d(방어도·보호막 뒤)를 실제로 넣기 직전. true = 이 피해는 통째로 무효 (튕김/무형)
        public static bool GimBlock(State S, int c, Mon m, int d, bool exact, List<Ev> ev)
        {
            var T = MON[m.t];
            if (T.phase && m.cd >= 2 && !(T.spells != null && m.dph > 0)) { ev.Add(new Ev { k = "miss", c = c, t = "무형" }); return true; }
            if (T.tough > 0 && d < T.tough && !exact && d < m.hp) { ev.Add(new Ev { k = "miss", c = c, t = "튕김 <" + T.tough }); return true; }
            return false;
        }
        // Hit: 쓰러질 피해를 맞았을 때. true = 쓰러지지 않고 일어섰다 (불사)
        public static bool GimUndying(State S, int c, Mon m, int d, bool exact, List<Ev> ev)
        {
            if (!MON[m.t].undying || exact || (m.gx & 1) != 0) return false;
            m.gx |= 1; m.hp = Math.Max(1, m.max / 2); m.hurt = true;
            GPop(ev, c, "불사! " + m.hp, 1); return true;
        }
        // Hit: 살아남는 피해를 맞은 뒤 (체력은 이미 깎였다)
        public static void GimHurt(State S, int c, Mon m, List<Ev> ev)
        {
            if (MON[m.t].enrage && (m.gx & 2) == 0 && m.hp * 2 <= m.max) { m.gx |= 2; m.atk = JsRound(m.atk * 1.5); m.cd = 1; GPop(ev, c, "분노! 공격 " + m.atk, 1); }
        }
        // Hit: 처치 직후
        public static void GimKill(State S, int c, Mon m, List<Ev> ev) { if (MON[m.t].twin) S.twinDown++; }

        // 적 행동 하나 (공격 뒤). dealt = 방어를 뚫고 깎은 체력
        public static void GimAct(State S, int c, int r, Mon m, int dealt, List<Ev> ev)
        {
            var T = MON[m.t];
            if (T.leech && dealt > 0 && m.hp < m.max) { int h = Math.Min(dealt, m.max - m.hp); m.hp += h; GPop(ev, c, "흡혈 +" + h, 2); }
            if (T.drum > 0)
            {
                bool any = false;
                for (int k = 0; k < S.cols.Count; k++) { var col = S.cols[k]; if (col.Count == 0 || Held(S, k)) continue; var o = col[0]; if (o == m || o.dr >= DrumTimes(S.stage) || MON[o.t].boss || o.atk <= 0) continue; o.dr++; int dn = DrumAmt(T, S.stage); o.atk += dn; any = true; GPop(ev, k, "공격 +" + dn, 1); }
                if (any) GPop(ev, c, "둥! 둥!", 0);
            }
        }
        // 행동 차례가 왔을 때 공격 대신 부화하나 (true = 이번 행동은 부화로 끝)
        public static bool GimHatch(State S, int c, int r, Mon m, List<Ev> ev)
        {
            var T = MON[m.t]; if (T.hatch == null || !MON.ContainsKey(T.hatch)) return false;
            var n = Mk(T.hatch, S.stage, S); n.noScrap = m.noScrap; S.cols[c][r] = n; GPop(ev, c, "부화!", 1); return true;
        }
        // 적 턴 끝 (구울 성장 뒤, hurt 초기화 전): 재생
        public static void GimEnd(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++) { var col = S.cols[c]; if (col.Count == 0) continue; var m = col[0]; int rg = MON[m.t].regen; if (rg > 0 && !m.hurt && m.hp < m.max && !Held(S, c)) { int h = Math.Min(rg, m.max - m.hp); m.hp += h; GPop(ev, c, "재생 +" + h, 2); } }
        }
        // 적 턴 맨 끝: 쌍둥이 부활
        public static void GimPost(State S, List<Ev> ev)
        {
            int down = S.twinDown; S.twinDown = 0; if (down <= 0) return;
            for (int k = 0; k < down; k++)
            {
                Mon mate = null; int mc = -1;
                for (int c = 0; c < S.cols.Count && mate == null; c++) foreach (var x in S.cols[c]) if (MON[x.t].twin) { mate = x; mc = c; break; }
                if (mate == null || mate.gx >= TwinRevives) return;   // 둘 다 쓰러졌거나 더 못 일어선다
                bool tb = MON[mate.t].boss; int o2 = tb ? TwinBossSlot(S, mc) : SlotFor(S, mate.t, false); if (o2 < 0) return;
                var n = Mk(mate.t, S.stage, S); n.hp = Math.Max(1, n.max / 2); n.noScrap = true; n.gx = ++mate.gx;
                if (tb) { n.kindled = true; n.every = mate.every == 2 ? 3 : 2; n.cd = 1; n.mode = mate.mode ^ 1; S.cols[o2].Insert(0, n); }   // 보스 쌍둥이: 맨 앞에 서고, 박자(2턴/3턴)와 홀짝은 짝의 반대. 다시 선 몸은 바로 다음 적 턴에 친다 (한쪽만 잡은 값)
                else S.cols[o2].Add(n);
                ev.Add(new Ev { k = "summon", c = o2, v = mc, t = mate.t });
            }
        }
        // 보스 쌍둥이가 다시 설 열: 짝 옆에서 가까운 빈 열, 없으면 자리가 남은 가까운 열
        static int TwinBossSlot(State S, int mc)
        {
            int best = -1, bd = int.MaxValue;
            for (int c = 0; c < S.cols.Count; c++) { if (c == mc || S.cols[c].Count >= S.rows) continue; int d = Math.Abs(c - mc) + (S.cols[c].Count == 0 ? 0 : 100); if (d < bd) { bd = d; best = c; } }
            return best;
        }
        // 차원 균열: 살아 있으면 증원 간격 절반
        public static bool PortalOn(State S) => S.cols.Any(col => col.Any(m => MON[m.t].portal));
        public static int ReinfEveryNow(State S) => PortalOn(S) ? Math.Max(1, S.reinfEvery / 2) : S.reinfEvery;

        // 머리 위 표시 (Badge45 다음)
        public static string BadgeGim(Mon m)
        {
            var T = MON[m.t];
            if (T.phase && !(T.spells != null && m.dph > 0)) return m.cd >= 2 ? "무형" : "실체";   // 흑마법 보스(창백한 왕비)는 1페이즈만 무형
            if (T.tough > 0) return "껍질 " + T.tough;
            if (T.undying) return (m.gx & 1) == 0 ? "불사" : null;
            if (T.twin) return "쌍둥이";
            if (T.hatch != null) return "알";
            if (T.portal) return "균열";
            if (T.drum > 0) return "북";
            if (T.regen > 0) return "재생";
            if (T.leech) return "흡혈";
            if (T.enrage) return (m.gx & 2) == 0 ? "광전" : "분노";
            return null;
        }
    }
}
