// 최악의 적 턴 계산기 (사용자 2026-12-24 "3~5막 … 막당 주사위 갯수 최대방어 + 유물 가중치 … 가장 극단적 상황이 딜량 총합 10초과하지 않게").
// 한 층에서 판에 설 수 있는 몹 조합(배치 규칙·한 판 최대 수·보스 소환 포함) 중 적 턴 한 번에 가장 많이 들어오는 경우를 찾는다.
// 모두 같은 턴에 공격한다고 본다 (엇갈림·대기 무시) → 실제 판은 항상 이보다 가볍다.
//   들어오는 피해 = 막히지 않는 몫(파갑·강타의 절반) + max(0, 막을 수 있는 몫 − 최대 방어)
//   최대 방어 = 주사위 수 × 6 × CapDefX[막] (유물 가중치), 방해꾼(잠금·저주·빼기)이 행동하면 그만큼 줄어든다
// RulesTest 가 3~5막 모든 층에서 들어오는 피해 ≤ CapLeak 를 확인한다. 게임 규칙에는 쓰이지 않는다 (확인용).
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        public const int CapLeak = 25;   // 예전 상한 (사용자 2026-12-24 "10초과하지 않게" → 2026-12-26 카드 25 → 같은 날 "최악 공격력 상한 조정도 풀되": 이제 검사에 쓰지 않는다. 랩·도구가 참고 값으로만 읽는다)
        public class Worst { public int stage, leak, raw, def; public string combo; }

        public static int MaxDice(int a) => a <= 0 ? 3 : a == 1 ? 4 : 5;   // 기본 3 + 1막·2막 뒤 뼈 주사위 (유물 주사위는 CapDefX 에 넣는다)
        public static int MaxDef(int a) => (int)Math.Round(MaxDice(a) * 6 * CapDefX[Math.Min(a, CapDefX.Length - 1)]);

        class WItem { public string t, g; public int raw, lim, cut; public bool sunder, jail, boss; }

        static int Lim(string t, StageDef G, int a)
        {
            var p = Place(t); int l = p.lateMax > 0 && a >= 2 ? p.lateMax : p.boardMax > 0 ? p.boardMax : 99;
            if (G.once != null && G.once.Contains(t)) l = 1; return l;
        }
        static string Grp(string t) => LateGroup(t);

        // 한 마리가 한 적 턴에 낼 수 있는 가장 큰 공격 (성장 끝까지·분노·북소리 포함)
        static int WorstAtk(string t, int s, bool drum)
        {
            var T = MON[t]; var m = Mk(t, s, null); int a = m.atk; if (a <= 0 && !T.lockDef && !T.bind && !T.hex) return 0;
            a += 3 * T.grow; if (T.enrage) a = JsRound(a * 1.5); if (drum && !T.boss && !T.elite) a += DrumTimes(s) * DrumOf(s);
            return a;
        }
        static int DrumOf(int s) { int d = 0; foreach (var T in MON.Values) if (T.drum > 0) d = Math.Max(d, DrumAmt(T, s)); return d; }
        static int Cut(MonDef T) => T.bind ? 6 : T.hex ? 5 : (T.kin ?? T.id) == "breaker" ? 6 : 0;   // 방해꾼이 줄이는 방어 (가장 큰 눈 잠금 6 · 1로 저주 5 · 가장 낮은 방어 주사위 빼기 6)

        public static Worst WorstTurn(int s)
        {   // 바리에이션 층은 후보마다 재서 가장 나쁜 것 (Core/Variants.cs)
            Worst w = null; var bc = BossCands(s);
            foreach (var bid in bc.Length == 0 ? new string[] { null } : bc) { var x = WorstTurn(s, bid); if (w == null || x != null && x.leak > w.leak) w = x; }
            return w;
        }
        public static Worst WorstTurn(int s, string boss)
        {
            var G = STAGES[s]; int a = Act(s); int lanes = G.wide > 0 ? Math.Min(G.cols, G.wide) : G.cols;
            var cand = new HashSet<string>(G.pool);
            foreach (var inj in INJECT) if ((inj.acts == null || inj.acts.Length == 0 || inj.acts.Contains(a + 1)) && inj.floors[s % 6] > 0) foreach (var t in inj.mobs) cand.Add(t);
            if (boss != null) { var B = MON[boss]; if (B.summon != null) cand.Add(B.summon); if (boss == "bellkeeper") { cand.Add("clockwright"); cand.Add("keg"); } if (boss == "fate") { cand.Add("oddeye"); cand.Add("mirror"); } if (boss == "mirrorlord") cand.Add("ambusher"); if (B.royal) cand.Add("bomb"); }
            var from = new Dictionary<string, string>();   // 판에 직접 서지 않고 부화로만 생기는 몹은 알의 수를 넘지 못한다
            for (int k = 0; k < 2; k++) foreach (var t in cand.ToList()) { var T = MON[t]; if (T.summon != null) cand.Add(T.summon); if (T.split != null) cand.Add(T.split); if (T.hatch != null && cand.Add(T.hatch)) from[T.hatch] = t; }
            bool drum = cand.Any(t => MON[t].drum > 0);
            var items = new List<WItem>();
            foreach (var t in cand)
            {
                var T = MON[t]; if (T.boss || T.elite || T.royal || T.kguard) continue;
                int r = WorstAtk(t, s, drum); int cut = Cut(T); if (r <= 0 && cut == 0 && !T.lockDef) continue;
                items.Add(new WItem { t = t, g = Grp(t), raw = r, lim = boss != null && MON[boss].royal && t == "bomb" ? KingBombMax : from.TryGetValue(t, out var par) ? Lim(par, G, a) : Lim(t, G, a), cut = cut, sunder = T.sunder, jail = T.lockDef });
            }
            var bosses = BossOptions(boss, s, lanes);
            Worst best = null;
            foreach (var bo in bosses)
            {
                int free = lanes - bo.lanes; var pick = new List<WItem>(bo.items);
                var front = items.Where(x => !MON[x.t].back || MON[x.t].ranged || true).ToList();
                Search(front, 0, free, pick, new Dictionary<string, int>(), s, a, G, ref best);
            }
            return best;
        }

        class BossOpt { public int lanes; public List<WItem> items = new List<WItem>(); }
        static WItem Heavy(string t, int raw) => new WItem { t = t, raw = raw, sunder = true, boss = true };
        static WItem Plain(string t, int raw, bool sunder = false) => new WItem { t = t, raw = raw, sunder = sunder, boss = true };

        // 보스·엘리트 층: 보스가 차지하는 열과 그 열들의 가장 센 한 턴 (페이즈마다 하나씩 후보)
        static List<BossOpt> BossOptions(string boss, int s, int lanes)
        {
            var L = new List<BossOpt>(); if (boss == null) { L.Add(new BossOpt()); return L; }
            var B = MON[boss]; int atk = Mk(boss, s, null).atk;
            BossOpt O(int n, params WItem[] w) { var o = new BossOpt { lanes = n }; o.items.AddRange(w); L.Add(o); return o; }
            switch (boss)
            {
                case "blindking":   // 1페이즈: 왕은 뒤에 숨고 근위대가 앞을 막는다 (근위대 열마다 하나) / 2페이즈: 왕이 앞에서 파갑
                    O(lanes, Enumerable.Range(0, lanes).Select(i => Plain("kguard", KingGuardAtk)).ToArray());
                    O(1, Plain(boss, atk, B.sunder)); break;
                case "bellkeeper": O(1, Plain(boss, atk), Heavy("bell", BellDmg)); O(1, Plain(boss, BellP2Atk), Heavy("bell", BellDmg)); break;
                case "fate": O(1, Plain(boss, FateAtk(0, 6))); O(1, Plain(boss, FateAtk(1, 6))); O(1, Plain(boss, FateMaxAtk), Heavy("doom", FateDoomDmg)); break;
                case "winder": O(1, Plain(boss, atk * 3)); break;   // 셋 박자
                case "watch_warden": O(1, Plain(boss, atk + WardenGrowMax)); break;   // 리롤로 다 쌓인 한 방
                case "twin_star": O(2, Plain(boss, atk), Plain(boss, atk)); break;   // 두 몸이 겹쳐 치는 턴 (2박·3박이 만나는 6턴째)
                default: O(1, Plain(boss, atk, B.sunder)); break;
            }
            return L;
        }

        // 남은 열을 몹으로 채우는 모든 조합 (종류 순서대로 개수만 고르므로 중복 없음)
        static void Search(List<WItem> it, int i, int free, List<WItem> pick, Dictionary<string, int> used, int s, int a, StageDef G, ref Worst best)
        {
            if (free == 0 || i == it.Count)
            {   // 뒷줄: 원거리 몹은 뒤에서도 쏜다 (남은 한 판 최대 수만큼)
                int back = (G.rows - 1) * (G.wide > 0 ? Math.Min(G.cols, G.wide) : G.cols), n0 = pick.Count; var u2 = new Dictionary<string, int>(used);
                foreach (var r in it.Where(x => MON[x.t].ranged && x.raw > 0).OrderByDescending(x => x.raw))
                    while (back > 0) { u2.TryGetValue(r.g, out int q); if (q >= r.lim) break; u2[r.g] = q + 1; pick.Add(r); back--; }
                Score(pick, s, a, ref best); pick.RemoveRange(n0, pick.Count - n0); return;
            }
            var x = it[i]; used.TryGetValue(x.g, out int u); int max = Math.Min(free, x.lim - u);
            for (int n = Math.Max(0, max); n >= 0; n--)
            {
                for (int k = 0; k < n; k++) pick.Add(x); used[x.g] = u + n;
                Search(it, i + 1, free - n, pick, used, s, a, G, ref best);
                pick.RemoveRange(pick.Count - n, n); used[x.g] = u;
            }
        }
        static void Score(List<WItem> pick, int s, int a, ref Worst best)
        {
            int D = MaxDef(a); bool jail = false; int cut = 0, U = 0, Bk = 0, raw = 0;
            foreach (var x in pick) { if (x.jail) jail = true; cut += x.cut; raw += x.raw; int un = x.sunder && x.boss ? x.raw / 2 : 0; /* 일반 몹 파갑은 방어칸 족보로 전부 막힌다 (최대 방어 = 주사위 전부 방어칸) */ U += un; Bk += x.raw - un; }
            int d = jail ? 0 : Math.Max(0, D - Math.Min(cut, 10));   // 저주는 최대 2개 (S.curse 상한)
            int leak = U + Math.Max(0, Bk - d);
            if (best == null || leak > best.leak) best = new Worst { stage = s, leak = leak, raw = raw, def = d, combo = string.Join(" ", pick.Select(x => MON.ContainsKey(x.t) ? MON[x.t].name + x.raw + (x.sunder ? "*" : "") : x.t + x.raw + "*")) };
        }
    }
}
