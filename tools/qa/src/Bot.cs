// QA 자동 플레이 봇 (tools/qa). Unity 없이 Core/*.cs 규칙을 그대로 돌린다.
// 원칙: 봇은 미래 난수를 훔쳐보지 않는다. 모든 탐색 복제본은 봇 전용 난수로 시드를 바꾼 뒤 해결한다 (Rules.Clone은 S.seed를 그대로 복사하므로).
// 턴: (도박사 조커) → 리롤 결정(보관 후보 × 표본 K개, 같은 표본을 후보끼리 공유) → 배치 탐색(정규 다중집합 전수 / 넘치면 시드+국소 탐색) → 스킬 켜기/끄기 비교 → 해결.
// 평가: 실제 ResolvePlayer + ResolveEnemies 한 턴을 돌린 뒤 남은 체력 효용 − 남은 적이 앞으로 줄 피해 추정 + 쇠조각·충전 가치.
using System;
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkQa
{
    public class BotCfg
    {
        public int K = 12;              // 리롤 결정 표본 수
        public int KeepCands = 10;      // 리롤 보관 후보 수 상한
        public int Exhaustive = 400;  // 배치 경우 수가 이 이하면 전수
        public int RollBudget = 30;    // 표본 평가용 빠른 배치 탐색 예산 (평가 횟수)
        public double ScrapVal = .25;  // 쇠조각 1 = 체력 0.25 (상점 유물로 돌아온다)
        public double Margin = .3;     // 리롤 이득이 이보다 커야 굴린다 (체력 단위)
        public double Audit = 0;       // 0~1: 이 비율의 턴에 오라클(전수 + 큰 K)로 효율 측정 (느림)
        public int AuditK = 48;
        public bool AllKeeps = true;   // 굴릴 주사위 6개 이하면 보관 조합 전수
        public bool Smart = true;      // false = 옛 RulesTest 수준의 단순 정책 (비교용)
        // ── 2턴 앞보기 (--depth 2, 기본) ──
        public int Depth = 2;          // 1 = 예전 한 턴 평가 그대로, 2 = 내 턴 + 적 턴 + 다음 내 턴(표본) + 그 적 턴
        public int Beam = 6;           // 둘째 수를 펼칠 첫 수 후보 수 (스킬 켬/끔 각각)
        public int S2 = 4;             // 다음 턴 주사위 표본 수 (봇 난수, 후보끼리 같은 표본 공유)
        public int B2 = 40;            // 다음 턴 배치 탐색 예산 (평가 횟수)
        public double Gap = 25;        // 한 턴 점수가 1등보다 이만큼 낮은 후보는 펼치지 않는다 (체력 단위)
        public double Margin2 = .3;    // 스킬을 켠 수가 끈 수보다 이만큼 나아야 쓴다 (충전 가치는 끝 상태 평가에 이미 들어 있다)
        public bool Halve = true;      // 표본 절반 뒤 하위 절반 후보를 버린다
        public bool GSkill = true;     // 도박사 '한 번 더'(리롤 +1)를 리롤이 떨어졌을 때 쓴다 (false = 예전처럼 안 씀)
    }

    public class TurnLog
    {
        public string form; public int floor, turn, hp0, hp1, max, block, threat, dealt, kills, perfects, rerolls, rerollsLeft, evals, charge0, charge1;
        public bool perfAvail, perfTaken, parryAvail, parry, skill, skillAvail, cleared;
        public string dice0, dice1, place, skillName; public List<string> keeps = new List<string>(); public List<string> hits = new List<string>();
        public double gainReroll, auditReroll = -1, auditPlace = -1, ms, msReroll; public int expanded;
    }

    public partial class Bot
    {
        public readonly BotCfg C; readonly Random rng; public long Evals; public static bool Prof = Environment.GetEnvironmentVariable("DKQA_PROF") == "1"; public static long PClone, PVal, PSim, PBest, NBest;
        public Bot(int seed, BotCfg cfg) { rng = new Random(seed ^ 0x5eed); C = cfg; }
        int NewSeed() => rng.Next(int.MinValue, int.MaxValue);

        // ───────── 평가 ─────────
        double rate = 10;   // 우리 턴당 평균 피해 (추정, 런 동안 갱신)
        public int Idle;   // 이번 층에서 연속으로 피해·처치가 없던 턴 수. 3턴째부터 진척(피해·처치)에 가산점 → 불사·보호막 몹 앞 교착 방지
        public void Observe(int dealt) => rate = Math.Max(3, rate * .85 + dealt * .15);
        Dictionary<string, int> reinfHp = new Dictionary<string, int>();
        Dictionary<string, Mon> proto = new Dictionary<string, Mon>();
        Mon Proto(State S, string t) { string k = t + "@" + S.stage; if (!proto.TryGetValue(k, out var m)) proto[k] = m = R.Mk(t, S.stage, null); return m; }
        int ReinfHp(State S, string t) => Proto(S, t).hp;

        // 턴당 위협: 공격/주기 + 회복·소환·디버프 몹은 가짜 위협 (오래 둘수록 손해)
        static double Rate(Mon m)
        {
            var D = m.Def; double r = m.atk <= 0 ? 0 : (double)m.atk / Math.Max(1, m.every);
            if (m.heal > 0) r += .5 * m.heal / Math.Max(1, m.every);
            if (D.summon != null) r += 2.0 / Math.Max(1, m.every);
            if (D.hex || D.bind || D.lockDef || D.jinx != null || D.tome) r += 1.2;
            if (D.grow > 0) r += .5 * D.grow;
            return r;
        }
        int EffHp(State T, Mon m) { int h = Math.Max(0, m.hp) + m.armor * 2; if (m.Def.split != null) h += 2 * ReinfHp(T, m.Def.split); if (m.shield) h += 4; int pl = R.Plates(m); if (pl > 0) h += pl * (6 + m.hp / 3); if (m.Def.banner) h -= 4; return h; }
        public static bool OwnHp = Environment.GetEnvironmentVariable("DKQA_OWN") != "0";   // 몹마다 제 체력으로 센다 (0 = 열 누적, 비교용)
        public const double Tau = .8;   // 한 턴이 더 걸릴 때마다 드는 기본 비용 (체력 단위): 버티기만 하는 교착을 막는다
        // 남은 적이 앞으로 줄 피해 추정: 위협/체력 비가 큰 적부터 쓰러뜨린다고 보고, 각 적의 (턴당 위협) × (그 적이 쓰러질 때까지의 턴) + 남은 일감 × Tau
        public double Future(State T)
        {
            double f = 0, cum = 0, r = rate;
            var fronts = new List<(double rt, double hp)>();
            for (int c = 0; c < T.cols.Count; c++) { double acc = 0; for (int i = 0; i < T.cols[c].Count; i++) { var m = T.cols[c][i]; if (m.hp <= 0) continue; double own = EffHp(T, m); acc += own; double rt = Rate(m) * (i == 0 || m.Def.ranged ? 1 : .7) * (m.cd <= 1 ? 1.15 : 1); fronts.Add((rt, OwnHp ? own : acc)); } }
            // 증원 대기 몹도 판 위 몹과 똑같이 센다 (안 그러면 '앞 몹을 죽이면 증원이 내려와 손해'라는 왜곡으로 교착)
            foreach (var t in T.reinf) { var m = Proto(T, t); fronts.Add((Rate(m), EffHp(T, m) + 4)); }
            foreach (var x in fronts.OrderByDescending(x => x.rt / Math.Max(1, x.hp))) { cum += x.hp; f += x.rt * (cum / r); }
            return f + Tau * cum / r;
        }
        static double U(State T) { double h = Math.Max(0, T.hp), m = Math.Max(1, T.max); return h + .6 * m * (1 - Math.Pow(1 - Math.Min(1, h / m), 2)); }
        // 충전 가치는 턴 시작 보드로 한 번 정한다 (후보마다 바뀌면 '적을 죽이면 충전 가치가 떨어진다'는 왜곡이 생겨 교착)
        double chargeVal = 4; public void BeginTurn(State S) => chargeVal = Math.Max(2, Math.Min(12, ThreatGuess(S)));
        double ChargeVal(State T) => chargeVal;
        double ThreatGuess(State T) { double s = 0; foreach (var col in T.cols) if (col.Count > 0) s += Rate(col[0]); return s * 1.2; }

        public double Value(State T)
        {
            if (T.hp <= 0) return -1e6 + T.stage * 1000;
            double v = U(T) + C.ScrapVal * T.scrap + ChargeVal(T) * (T.charge + T.ck / 3.0 * .5);
            if (R.Cleared(T)) return 1e4 + v;
            return v - Future(T);
        }

        // 한 배치를 실제로 해결한 결과 (복제본, 봇 난수로 시드 교체)
        public class Res { public double v, bonus; public int dealt, kills, perfects, hpLoss, threat, block; public bool parry, cleared; public State T; public List<Ev> pev, eev; }
        public Res Sim(State S, int[] at, bool skill, int seed, bool keep = false)
        {
            Evals++; long t0 = Prof ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var T = R.Clone(S); T.seed = seed; if (Prof) PClone += System.Diagnostics.Stopwatch.GetTimestamp() - t0; for (int i = 0; i < at.Length; i++) T.dice[i].at = at[i];
            if (skill && !T.freeze) R.ToggleFreeze(T);
            if (!skill) T.freeze = false;
            int h0 = 0; foreach (var col in T.cols) foreach (var m in col) h0 += m.hp;
            var r = new Res(); var pev = R.ResolvePlayer(T);
            foreach (var e in pev) { if (e.k == "dmg") r.dealt += e.v; else if (e.k == "kill") { r.kills++; if (e.b > 0) r.perfects++; } }
            List<Ev> eev = null;
            if (!R.Cleared(T)) { int hp = T.hp; r.block = T.block; eev = R.ResolveEnemies(T); foreach (var e in eev) { if (e.k == "hit") r.threat += e.v + e.b; else if (e.k == "pparry") r.parry = true; } r.hpLoss = Math.Max(0, hp - T.hp); }
            else r.cleared = true;
            long t1 = Prof ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            r.bonus = Idle > 2 ? (Idle - 2) * (.5 * r.dealt + 6 * r.kills) : 0; r.v = Value(T) + r.bonus; if (keep) { r.T = T; r.pev = pev; r.eev = eev; }
            if (Prof) { long t2 = System.Diagnostics.Stopwatch.GetTimestamp(); PVal += t2 - t1; PSim += t2 - t0; }
            return r;
        }

        // ───────── 배치 탐색 ─────────
        List<int> Targets(State S)
        {
            var t = new List<int>();
            for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0 && !R.Held(S, c)) t.Add(c);
            if (!S.noDef) t.Add(R.Def);
            if (R.Has(S, "stash") || R.Has(S, "pouch") || t.Count == 0) t.Add(R.Tray);
            return t;
        }
        static string DieKey(Die d) => d.v + "|" + (d.kind ?? "") + "|" + (d.mark?.type ?? "") + (d.rusty ? "r" : "") + (d.curse ? "c" : "");

        public class Plan { public int[] at; public bool skill; public Res r; public bool perfAvail, parryAvail; public double worst; }

        // 정규 배치 열거: 같은 키의 주사위는 목표 번호가 줄지 않게 (순열 중복 제거). 칸당 MaxPerSlot
        IEnumerable<int[]> Canonical(State S, List<int> tg, List<int> use)
        {
            int n = S.dice.Count; var a = new int[n]; for (int i = 0; i < n; i++) a[i] = R.Tray;
            var keys = use.Select(i => DieKey(S.dice[i])).ToArray(); var cnt = new Dictionary<int, int>();
            IEnumerable<int[]> Rec(int j, int minT)
            {
                if (j == use.Count) { yield return (int[])a.Clone(); yield break; }
                int start = j > 0 && keys[j] == keys[j - 1] ? minT : 0;
                for (int ti = start; ti < tg.Count; ti++)
                {
                    int t = tg[ti]; cnt.TryGetValue(t, out int k); if (t != R.Tray && k >= R.MaxPerSlot) continue;
                    cnt[t] = k + 1; a[use[j]] = t; foreach (var x in Rec(j + 1, ti)) yield return x; cnt[t] = k;
                }
                a[use[j]] = R.Tray;
            }
            return Rec(0, 0);
        }
        static long CountCanon(List<string> keys, int T)
        {
            long tot = 1; foreach (var g in keys.GroupBy(k => k)) { int m = g.Count(); tot *= Binom(m + T - 1, m); if (tot > 1_000_000) return tot; } return tot;
        }
        static long Binom(int n, int k) { long r = 1; for (int i = 1; i <= k; i++) r = r * (n - k + i) / i; return r; }

        // 배치 하나 고르기. budget: 평가 상한 (0 = 기본). fast = 표본 평가용
        public Plan BestPlacement(State S, bool skill, int seed, int budget, bool forceExhaustive = false, List<Plan> top = null, int topN = 0)
        {
            var tg = Targets(S);
            var use = Enumerable.Range(0, S.dice.Count).Where(i => R.CanUse(S.dice[i]) && !(S.dice[i].rusty)).OrderBy(i => DieKey(S.dice[i])).ToList();
            var baseA = new int[S.dice.Count]; for (int i = 0; i < baseA.Length; i++) baseA[i] = R.Tray;
            var best = new Plan { at = baseA, skill = skill, worst = double.MaxValue }; double bv = double.MinValue;
            int evals = 0;
            void Try(int[] a, Res pre = null)
            {
                evals++; var r = pre ?? Sim(S, a, skill, seed);
                if (r.perfects > 0) best.perfAvail = true; if (r.parry) best.parryAvail = true;
                if (r.v < best.worst) best.worst = r.v;
                if (r.v > bv) { bv = r.v; best.at = (int[])a.Clone(); best.r = r; }
                if (top != null && (top.Count < topN || r.v > top[top.Count - 1].r.v))
                {
                    bool dup = false; foreach (var q in top) if (q.r.v == r.v && q.at.SequenceEqual(a)) { dup = true; break; }
                    if (!dup) { int ix = top.FindIndex(q => q.r.v < r.v); var np = new Plan { at = (int[])a.Clone(), skill = skill, r = r }; if (ix < 0) top.Add(np); else top.Insert(ix, np); if (top.Count > topN) top.RemoveAt(top.Count - 1); }
                }
            }
            long total = CountCanon(use.Select(i => DieKey(S.dice[i])).ToList(), tg.Count);
            int lim = budget > 0 ? budget : C.Exhaustive;
            if (forceExhaustive ? total <= 200000 : total <= lim)
            {
                if (Lockstep.W > 1 && !Lockstep.Busy && total >= 24 && !forceExhaustive)
                {
                    // --par: 전수 배치를 프로세스끼리 나눠 잰다 (값·퍼펙트·패링만 받고, 뽑힌 수는 다시 돌려 온전한 결과를 얻는다)
                    var list = Canonical(S, tg, use).ToList();
                    var got = Lockstep.GatherK(list.Count, i => { var r = Sim(S, list[i], skill, seed); return new[] { r.v, r.perfects, r.parry ? 1 : 0 }; });
                    for (int i = 0; i < list.Count; i++) Try(list[i], new Res { v = got[i][0], perfects = (int)got[i][1], parry = got[i][2] > 0 });
                    best.r = Sim(S, best.at, skill, seed);
                    if (top != null) foreach (var q in top) q.r = Sim(S, q.at, skill, seed);
                    return Fin();
                }
                foreach (var a in Canonical(S, tg, use)) Try(a); return Fin();
            }

            // 시드: 전부 방어 / 열마다 몰빵 / 열마다 퍼펙트 부분집합 / 큰 눈 공격·작은 눈 방어
            var seeds = new List<int[]>();
            int[] Fill(int t) { var a = (int[])baseA.Clone(); foreach (int i in use) a[i] = t; return a; }
            if (!S.noDef) seeds.Add(Fill(R.Def));
            var cols = tg.Where(t => t >= 0).ToList();
            foreach (int c in cols) seeds.Add(Fill(c));
            // 퍼펙트 후보: 앞 적 체력 == 눈 합인 부분집합 (최대 2^6), 나머지는 방어
            if (use.Count <= 7) foreach (int c in cols)
                {
                    int hp = S.cols[c][0].hp;
                    for (int mask = 1; mask < 1 << use.Count && seeds.Count < 40; mask++)
                    {
                        int sum = 0; for (int j = 0; j < use.Count; j++) if ((mask >> j & 1) != 0) sum += R.Val(S.dice[use[j]]);
                        if (sum != hp) continue; var a = Fill(S.noDef ? R.Tray : R.Def); for (int j = 0; j < use.Count; j++) if ((mask >> j & 1) != 0) a[use[j]] = c; seeds.Add(a);
                    }
                }
            // 같은 눈끼리 묶어 가장 위협적인 열로 (족보), 나머지 방어
            var byV = use.GroupBy(i => S.dice[i].v).OrderByDescending(g => g.Count() * 10 + g.Key).ToList();
            if (cols.Count > 0)
            {
                int hot = cols.OrderByDescending(c => Rate(S.cols[c][0]) * (S.cols[c][0].cd <= 1 ? 2 : 1)).First();
                var a = Fill(S.noDef ? hot : R.Def); foreach (int i in byV[0]) a[i] = hot; seeds.Add(a);
                var b = Fill(S.noDef ? hot : R.Def); foreach (int i in use.Where(i => S.dice[i].v >= 4)) b[i] = hot; seeds.Add(b);
            }
            int bud = lim;
            foreach (var s in seeds.Take(Math.Max(4, bud / 4))) Try(s);
            // 국소 탐색: 상위 몇 개 출발점에서 주사위 하나씩 목표를 바꿔 본다 (좋아지면 계속)
            var starts = new List<int[]> { (int[])best.at.Clone() };
            for (int round = 0; round < 3 && evals < bud; round++)
            {
                bool improved = false; var cur = (int[])best.at.Clone();
                foreach (int i in use) foreach (int t in tg)
                    {
                        if (evals >= bud) break; if (cur[i] == t) continue;
                        var a = (int[])cur.Clone(); a[i] = t; if (t != R.Tray && a.Count(x => x == t) > R.MaxPerSlot) continue;
                        double before = bv; Try(a); if (bv > before) { improved = true; cur = (int[])best.at.Clone(); }
                    }
                // 두 주사위 맞바꾸기
                for (int x = 0; x < use.Count && evals < bud; x++) for (int y = x + 1; y < use.Count && evals < bud; y++)
                    {
                        int i = use[x], j = use[y]; if (cur[i] == cur[j]) continue; var a = (int[])cur.Clone(); (a[i], a[j]) = (a[j], a[i]);
                        double before = bv; Try(a); if (bv > before) { improved = true; cur = (int[])best.at.Clone(); }
                    }
                if (!improved) break;
            }
            return Fin();
            Plan Fin() { Evals += 0; if (best.r == null) best.r = Sim(S, best.at, skill, seed); return best; }
        }

        // ───────── 리롤 결정 ─────────
        // 보관 후보: 아무것도(전부 굴림) / 지금 최선 배치에서 공격·방어에 쓰인 주사위 / 가장 많은 눈 묶음 / 높은 눈 / 퍼펙트 조각
        List<bool[]> KeepCands(State S, Plan cur)
        {
            var tray = Enumerable.Range(0, S.dice.Count).Where(i => R.CanReroll(S.dice[i]) || S.dice[i].locked && !S.dice[i].curse && !S.dice[i].kept).ToList();
            var outs = new List<bool[]>(); var seen = new HashSet<string>();
            void Add(Func<int, bool> keep) { var k = new bool[S.dice.Count]; foreach (int i in tray) k[i] = keep(i); if (tray.All(i => k[i])) return; string s = string.Join("", k.Select(b => b ? 1 : 0)); if (seen.Add(s)) outs.Add(k); }
            int top = S.dice.Where(d => d.kind == null).Select(d => d.v).DefaultIfEmpty(6).Max();
            Add(i => false);
            Add(i => cur.at[i] >= 0);                       // 공격에 쓴 것만
            Add(i => cur.at[i] >= 0 || cur.at[i] == R.Def && S.dice[i].v >= top - 1);
            var groups = tray.GroupBy(i => S.dice[i].v).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count() * 10 + g.Key).ToList();
            foreach (var g in groups.Take(2)) { var set = new HashSet<int>(g); Add(i => set.Contains(i)); }
            if (groups.Count >= 2) { var set = new HashSet<int>(groups[0].Concat(groups[1])); Add(i => set.Contains(i)); }
            Add(i => S.dice[i].v >= Math.Max(4, top - 1));
            // 스트레이트 조각: 서로 다른 연속 눈
            var dv = tray.Select(i => S.dice[i].v).Distinct().OrderBy(v => v).ToList();
            if (dv.Count >= 3) { var run = new HashSet<int>(); foreach (int v in dv) { var one = tray.First(i => S.dice[i].v == v); run.Add(one); } Add(i => run.Contains(i)); }
            var res = outs.Take(C.KeepCands).ToList();
            // 굴릴 주사위가 적으면 보관 부분집합 전수 (같은 눈 묶음은 개수만 다르게: 순서 중복 제거)
            if (C.AllKeeps && tray.Count <= 6)
            {
                var keyed = tray.GroupBy(i => DieKey(S.dice[i])).Select(g => g.ToList()).ToList();
                void Rec(int gi, List<int> kept)
                {
                    if (gi == keyed.Count) { var set = new HashSet<int>(kept); Add(i => set.Contains(i)); return; }
                    for (int n = 0; n <= keyed[gi].Count; n++) { var k2 = new List<int>(kept); k2.AddRange(keyed[gi].Take(n)); Rec(gi + 1, k2); }
                }
                Rec(0, new List<int>()); return outs;
            }
            return res;
        }

        // 보관 집합 k로 굴렸을 때 기대 가치 (같은 표본 시드를 후보끼리 공유)
        Dictionary<string, (double v, bool perf)> pcache = new Dictionary<string, (double, bool)>();   // 한 리롤 결정 안에서 같은 눈 묶음은 한 번만 배치 탐색
        static string DiceKey(State T) { var k = new List<string>(T.dice.Count); foreach (var d in T.dice) k.Add(DieKey(d) + (d.bound ? "b" : "")); k.Sort(StringComparer.Ordinal); return string.Join(",", k); }
        double RollEV(State S, bool[] keep, int[] seeds, bool skill, out bool perf)
        {
            double s = 0; perf = false;
            foreach (int sd in seeds)
            {
                var T = R.Clone(S); T.seed = sd; for (int i = 0; i < keep.Length; i++) { var d = T.dice[i]; if (!d.curse && !d.kept && d.at == R.Tray) d.locked = keep[i]; }
                if (R.Reroll(T) == null) return double.MinValue;
                foreach (var d in T.dice) d.locked = false;
                string key = DiceKey(T) + "|" + T.hp + "|" + T.rerolls;
                if (!pcache.TryGetValue(key, out var pv)) { var p = BestPlacement(T, skill, sd ^ 0x1234, C.RollBudget); pv = (p.r.v, p.perfAvail); pcache[key] = pv; }
                s += pv.v; perf |= pv.perf;
            }
            return s / seeds.Length;
        }

        public (bool[] keep, double gain, double stop) DecideReroll(State S, bool skill, int k)
        {
            int ps = NewSeed(); var cur = BestPlacement(S, skill, ps, C.RollBudget * 2);
            // 같은 시드로 현재 배치를 다시 재야 표본과 비교가 공정하다 (적 턴 난수)
            double stop = cur.r.v;
            if (stop > 5000) return (null, 0, stop);   // 이미 층을 깬다
            pcache.Clear();
            var seeds = Enumerable.Range(0, k).Select(_ => NewSeed()).ToArray();
            double stopAvg = 0; foreach (int sd in seeds) stopAvg += Sim(S, cur.at, skill, sd).v; stopAvg /= seeds.Length;
            bool blood = S.rerolls < 1; double cost = blood ? 3 * (1 + (1 - S.hp / (double)S.max)) : 0;
            bool[] bk = null; double bg = C.Margin + cost;
            var kc = KeepCands(S, cur);
            var evs = Lockstep.Gather(kc.Count, i => RollEV(S, kc[i], seeds, skill, out _));   // --par: 후보를 프로세스끼리 나눠 잰다
            for (int i = 0; i < kc.Count; i++) { double ev = evs[i] - stopAvg; if (ev > bg) { bg = ev; bk = kc[i]; } }
            return (bk, bk == null ? 0 : bg - cost, stopAvg);
        }
    }
}
