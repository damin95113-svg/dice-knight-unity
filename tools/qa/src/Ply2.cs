// 2턴 앞보기 (--depth 2). 첫 수 = 이번 턴 배치(+스킬), 둘째 수 = 적 턴 뒤 다음 내 턴.
// 1) 한 턴 평가(기존 Value)로 첫 수 후보 상위 Beam개를 고른다 (스킬 끔 Beam개 + 충전이 있으면 켬 Beam개).
// 2) 후보마다 내 턴 + 적 턴을 실제 규칙으로 돌린 상태에서, 봇 난수로 다음 턴 주사위 S2개 표본을 굴리고 (StartTurn, 게임 난수 아님)
//    표본마다 싼 한 턴 배치 탐색(예산 B2, 리롤 없음, 충전이 있으면 스킬 켬/끔 둘 다)을 돌려 그 적 턴까지 평가한 값의 평균 = 후보 점수.
// 3) 끝 상태만 평가한다 (Future는 둘째 수 끝에서 한 번만, 첫 수 Value는 더하지 않음 → 겹쳐 세지 않음).
//    층을 깨면 1e4 보너스를 빼서 같은 척도로 (깬 상태 = 남은 일감 0), 죽으면 Death2. 첫 수에서 깨면 바로 그 수.
// 후보끼리 같은 표본·같은 적 턴 시드를 쓰고 (공통 난수), 같은 상태로 이어지는 후보는 표 캐시로 한 번만 잰다.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkQa
{
    public partial class Bot
    {
        public const double Death2 = -2000;   // 둘째 수에서 죽는 표본 (확실한 첫 수 사망 −1e6보다는 낫게)
        public static long Ply2Leaves, Ply2Hits, Ply2Cands;
        readonly Dictionary<string, double[]> tcache = new Dictionary<string, double[]>();

        // 끝 상태 값을 둘째 수 척도로 (깬 층 보너스 제거, 사망은 Death2)
        static double Leaf(double v) => v > 5000 ? v - 1e4 : v < -5e5 ? Death2 : v;

        public Plan Plan2(State S, int sd, bool canSkill, out Plan off, out int expanded)
        {
            expanded = 0; tcache.Clear();
            var topOff = new List<Plan>(); off = BestPlacement(S, false, sd, 0, false, topOff, C.Beam);
            if (off.r.cleared) return off;                       // 지금 깬다: 더 볼 것 없음
            var cands = new List<Plan>(topOff); if (cands.Count == 0) cands.Add(off);   // 놓을 주사위가 없던 턴 (Try 없이 Fin)
            if (canSkill && !R.InstantSkill(R.Ch(S).skill))
            {
                var topOn = new List<Plan>(); var on = BestPlacement(S, true, sd, 0, false, topOn, C.Beam);
                if (on.r.cleared) { on.perfAvail |= off.perfAvail; on.parryAvail |= off.parryAvail; return on; }
                cands.AddRange(topOn.Count > 0 ? topOn : new List<Plan> { on });
            }
            double top1 = cands.Max(c => c.r.v);
            var seeds = new int[C.S2 * 2]; for (int i = 0; i < seeds.Length; i++) seeds[i] = NewSeed();
            var live = new List<Node>();
            foreach (var c in cands) { if (c.r.v < top1 - C.Gap) continue; live.Add(Expand(S, c, sd)); }
            expanded = live.Count;
            // 표본을 나눠서 잰다: 첫 묶음 뒤 하위 절반을 버린다 (--halve, 공통 난수라 비교는 공정)
            int first = C.Halve && live.Count > 2 && C.S2 >= 2 ? Math.Max(1, C.S2 / 2) : C.S2;
            Leaves(live, 0, first, seeds);
            if (first < C.S2)
            {
                live = live.OrderByDescending(n => n.Score(first)).Take((live.Count + 1) / 2).ToList();
                Leaves(live, first, C.S2, seeds);
            }
            Node best = null; double bs = double.MinValue;
            foreach (var n in live) { double sc = n.Score(C.S2); n.p.worst = sc; if (sc > bs) { bs = sc; best = n; } }
            best.p.perfAvail = off.perfAvail || cands.Any(c => c.r.perfects > 0); best.p.parryAvail = off.parryAvail || cands.Any(c => c.r.parry);
            return best.p;
        }

        // 첫 수 하나: 내 턴 + 적 턴을 돌린 상태와 표본별 끝 값
        class Node
        {
            public Plan p; public Res r1; public double fixedScore = double.NaN; public double[] leaf; public int idle2; public bool skillPen; public double pen;
            public double Score(int n) { if (!double.IsNaN(fixedScore)) return fixedScore - pen; double s = 0; for (int j = 0; j < n; j++) s += leaf[j]; return r1.bonus + s / n - pen; }
        }
        Node Expand(State S, Plan c, int sd)
        {
            Ply2Cands++;
            var n = new Node { p = c, pen = c.skill ? C.Margin2 : 0 };
            var r1 = n.r1 = Sim(S, c.at, c.skill, sd, true);
            if (r1.T.hp <= 0) { n.fixedScore = r1.v; return n; }    // 이번 적 턴에 죽는다
            if (r1.cleared) { n.fixedScore = Leaf(r1.v); return n; }
            n.idle2 = r1.dealt > 0 || r1.kills > 0 ? 0 : Idle + 1;
            string key = n.idle2 + "#" + StateKey(r1.T);
            if (tcache.TryGetValue(key, out var arr)) Ply2Hits++; else tcache[key] = arr = Enumerable.Repeat(double.NaN, C.S2).ToArray();
            n.leaf = arr; return n;
        }
        // 표본 [j0, j1) 을 아직 안 잰 노드들에 대해 잰다. 같은 끝 배열(같은 상태)은 한 번만. --par면 일감을 프로세스끼리 나눈다
        void Leaves(List<Node> nodes, int j0, int j1, int[] seeds)
        {
            var jobs = new List<(Node n, int j)>(); var seen = new HashSet<(double[], int)>();
            foreach (var n in nodes) if (n.leaf != null) for (int j = j0; j < j1; j++) if (double.IsNaN(n.leaf[j]) && seen.Add((n.leaf, j))) jobs.Add((n, j));
            var vals = Lockstep.Gather(jobs.Count, i => Leaf1(jobs[i].n, jobs[i].j, seeds));
            for (int i = 0; i < jobs.Count; i++) jobs[i].n.leaf[jobs[i].j] = vals[i];
        }
        double Leaf1(Node n, int j, int[] seeds)
        {
            int keepIdle = Idle; Idle = n.idle2;
            try
            {
                var T2 = R.Clone(n.r1.T); T2.seed = seeds[2 * j]; R.StartTurn(T2);   // 봇 난수로 다음 턴 주사위
                int es = seeds[2 * j + 1];
                double v = BestPlacement(T2, false, es, C.B2).r.v;
                if (T2.charge > 0 && !R.InstantSkill(R.Ch(T2).skill) && v < 5000) v = Math.Max(v, BestPlacement(T2, true, es, C.B2).r.v);
                Ply2Leaves++; return Leaf(v);
            }
            finally { Idle = keepIdle; }
        }

        // ───────── 상태 지문 (표 캐시 키) ─────────
        // State의 모든 필드를 반사로 훑는다 (seed·dice·block 제외: 다음 StartTurn이 표본 시드로 새로 굴리고 block을 다시 정한다).
        // 규칙 코드에 필드가 늘어도 자동으로 따라간다.
        static readonly Dictionary<Type, FieldInfo[]> fieldsOf = new Dictionary<Type, FieldInfo[]>();
        static readonly HashSet<string> skipState = new HashSet<string> { "seed", "dice", "block" };
        static FieldInfo[] Fields(Type t)
        {
            if (!fieldsOf.TryGetValue(t, out var f))
            {
                f = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(x => !typeof(Delegate).IsAssignableFrom(x.FieldType) && !(t == typeof(State) && skipState.Contains(x.Name)))
                    .OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
                fieldsOf[t] = f;
            }
            return f;
        }
        public static string StateKey(State T) { var sb = new StringBuilder(512); W(sb, T, 0); return sb.ToString(); }
        static void W(StringBuilder sb, object o, int depth)
        {
            if (o == null) { sb.Append('~'); return; }
            switch (o)
            {
                case int i: sb.Append(i); break;
                case bool b: sb.Append(b ? '1' : '0'); break;
                case string s: sb.Append('"').Append(s).Append('"'); break;
                case double d: sb.Append(d.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); break;
                case IDictionary dict:
                    {
                        var ks = new List<string>(); foreach (DictionaryEntry e in dict) { var t = new StringBuilder(); W(t, e.Key, depth + 1); t.Append(':'); W(t, e.Value, depth + 1); ks.Add(t.ToString()); }
                        ks.Sort(StringComparer.Ordinal); sb.Append('{').Append(string.Join(",", ks)).Append('}'); break;
                    }
                case IEnumerable en: sb.Append('['); foreach (var x in en) { W(sb, x, depth + 1); sb.Append(','); } sb.Append(']'); break;
                default:
                    var ty = o.GetType();
                    if (ty.IsPrimitive || ty.IsEnum) { sb.Append(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)); break; }
                    if (depth > 6) { sb.Append('?'); break; }
                    if (o is MonDef || o is RelicDef || o is StageDef || o is CharDef) { sb.Append('#').Append(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o)); break; }   // 정적 정의 = 참조로
                    sb.Append('(');
                    foreach (var f in Fields(ty)) { W(sb, f.GetValue(o), depth + 1); sb.Append(';'); }
                    sb.Append(')'); break;
            }
        }
    }
}
