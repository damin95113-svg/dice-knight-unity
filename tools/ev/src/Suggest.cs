// 7번: 난이도 조정 도우미. 목표 피해(일반·엘리트·보스 층)에 맞는 표 값을 가정(overlay) 위에서 찾아 수정안으로 내놓는다. 표에는 적용하지 않는다.
// 다이얼 (balance.json 에 이미 있는 값만):
//   막별 일반 몹 공격 배수  1막 curve.ActAtkX[0] · 2~5막 curve.AtkFixMul[막]     (hp 다이얼을 대신 고르면 3~5막 curve.ActHpX[막])
//   층별 몹 예산            stage.N.budget                                        (막 배수로 못 맞춘 층만)
//   엘리트·보스 공격력      mon.<id>.atk (1·2막) · mon.<id>.atkL (3~5막, 있으면)
// 탐색: 다이얼마다 1차원 탐색 (피해는 다이얼에 대해 늘어나는 함수라고 보고 할선·보간), 같은 시드로 비교한다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    public class Search
    {
        public string name, key, bal, note; public List<int> stages; public double target, x0, lo, hi, step, tol; public int maxEvals; public bool integer;
        public List<(double x, double y)> pts = new List<(double, double)>(); public Dictionary<double, Dictionary<int, double>> per = new Dictionary<double, Dictionary<int, double>>(), perSe = new Dictionary<double, Dictionary<int, double>>();
        public bool done; public Func<double, string[]> lines;
        double Snap(double x) { x = Math.Max(lo, Math.Min(hi, x)); x = Math.Round(x / step) * step; if (x < lo - 1e-9) x += step; if (x > hi + 1e-9) x -= step; return Math.Round(x, 4); }
        bool Have(double x) => pts.Any(p => Math.Abs(p.x - x) < 1e-6);
        public string Edge => Math.Abs(Best.y - target) > tol && (Best.x <= lo + 1e-9 || Best.x >= hi - 1e-9) ? " · **다이얼 범위 끝, 목표에 못 닿음**" : "";   // ev-rules.json suggest.dials 의 min/max 에 걸렸다
        public (double x, double y) Best => pts.OrderBy(p => Math.Abs(p.y - target)).ThenBy(p => Math.Abs(p.x - x0)).First();
        public double? Next()
        {
            if (done) return null;
            if (pts.Count == 0) return x0;
            if (Math.Abs(Best.y - target) <= tol || pts.Count > maxEvals) { done = true; return null; }
            var below = pts.Where(p => p.y < target).OrderByDescending(p => p.x).ToList(); var above = pts.Where(p => p.y > target).OrderBy(p => p.x).ToList();
            double x;
            if (below.Count > 0 && above.Count > 0 && below[0].x < above[0].x)
            {
                var b = below[0]; var a = above[0]; x = Snap(b.x + (target - b.y) * (a.x - b.x) / Math.Max(1e-9, a.y - b.y));
                if (Have(x)) x = Snap((a.x + b.x) / 2);
            }
            else if (above.Count == 0)   // 아직 모자라다 → 올린다
            {
                double mx = pts.Max(p => p.x); var top = pts.OrderByDescending(p => p.x).ToList();
                if (mx >= hi - 1e-9) { done = true; return null; }
                if (top.Count == 1 || top[0].y - top[1].y <= .05) x = mx * Math.Pow(target / Math.Max(.5, top[0].y), .7);
                else x = top[0].x + (target - top[0].y) * (top[0].x - top[1].x) / (top[0].y - top[1].y);
                x = Snap(Math.Max(mx + step, Math.Min(x, mx * 1.6 + step)));
            }
            else   // 넘친다 → 내린다
            {
                double mn = pts.Min(p => p.x); var bot = pts.OrderBy(p => p.x).ToList();
                if (mn <= lo + 1e-9) { done = true; return null; }
                if (bot.Count == 1 || bot[1].y - bot[0].y <= .05) x = mn * Math.Pow(target / Math.Max(.5, bot[0].y), .7);
                else x = bot[0].x + (target - bot[0].y) * (bot[1].x - bot[0].x) / (bot[1].y - bot[0].y);
                x = Snap(Math.Min(mn - step, Math.Max(x, mn * .55 - step)));
            }
            if (Have(x)) { done = true; return null; }
            return x;
        }
    }

    public static class Suggest
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.####", Inv);

        // 탐색 여럿을 한 박자씩 같이 돌린다 (한 박자 = 일감 한 묶음)
        static void RunAll(Cfg cfg, string ch, List<Search> ss, string[] fixedLines, int n, string label)
        {
            for (int round = 0; round < 12; round++)
            {
                var units = new List<Unit>(); var ask = new List<(Search s, double x)>();
                foreach (var s in ss) { var x = s.Next(); if (x == null) continue; ask.Add((s, x.Value)); foreach (int st in s.stages) units.Add(new Unit { id = s.name + "|" + F(x.Value) + "|" + st, ch = ch, stage = st, t0 = 0, n = n, overlay = fixedLines.Concat(s.lines(x.Value)).ToArray() }); }
                if (ask.Count == 0) break;
                var res = Jobs.Run(cfg, units, $"{ch} {label} {round + 1}차");
                foreach (var (s, x) in ask)
                {
                    var per = s.stages.ToDictionary(st => st, st => Analysis.Val(cfg, res[s.name + "|" + F(x) + "|" + st]));
                    s.per[x] = per; s.pts.Add((x, per.Values.Average())); s.perSe[x] = s.stages.ToDictionary(st => st, st => St.Se(Analysis.Meas(cfg, res[s.name + "|" + F(x) + "|" + st])));
                }
            }
        }

        public static JsonObject Run(Cfg cfg, string ch, int n, int nv, JsonArray baseFloors)
        {
            var edits = new List<(string key, double from, double to, string bal, string note)>(); var fixedLines = new List<string>();
            // ① 막별 일반 몹 다이얼
            var s1 = new List<Search>(); bool useHp = !cfg.dAtk.use && cfg.dHp.use;
            if (cfg.dAtk.use || cfg.dHp.use)
                for (int a = 0; a < R.STAGES.Length / 6; a++)
                {
                    var stages = Enumerable.Range(a * 6, 6).Where(Analysis.Normal).ToList(); string key; double x0; Dial d;
                    if (useHp) { if (a < 2) continue; key = $"curve.ActHpX[{a}]"; x0 = R.ActHpX[a]; d = cfg.dHp; }
                    else { key = a == 0 ? "curve.ActAtkX[0]" : $"curve.AtkFixMul[{a}]"; x0 = a == 0 ? R.ActAtkX[0] : R.AtkFixMul[a]; d = cfg.dAtk; }
                    string k = key;
                    s1.Add(new Search { name = "act" + a, key = key, bal = key, note = $"{a + 1}막 일반 몹 {(useHp ? "체력" : "공격")} 배수", stages = stages, target = cfg.tNormal, x0 = x0, lo = x0 * d.min, hi = x0 * d.max, step = d.step, tol = cfg.tol, maxEvals = cfg.maxEvals, lines = x => new[] { k + "=" + F(x) } });
                }
            RunAll(cfg, ch, s1, new string[0], n, "막 배수 탐색");
            var floorBase = new Dictionary<int, double>(); var floorSe = new Dictionary<int, double>();   // ① 뒤 층별 값과 표준오차 (같은 시드)
            foreach (var s in s1)
            {
                var b = s.Best; if (Math.Abs(b.x - s.x0) > 1e-9) { edits.Add((s.key, s.x0, b.x, s.bal, s.note + $" (일반층 평균 {s.pts[0].y:0.0} → {b.y:0.0}, 목표 {s.target:0.#}){s.Edge}")); fixedLines.Add(s.key + "=" + F(b.x)); }
                foreach (var kv in s.per[b.x]) floorBase[kv.Key] = kv.Value; foreach (var kv in s.perSe[b.x]) floorSe[kv.Key] = kv.Value;
            }
            // ② 층별 예산 (막 배수로 못 맞춘 일반층) + ③ 엘리트·보스 공격력
            var s2 = new List<Search>();
            if (cfg.perFloor && cfg.dBudget.use)
                for (int st = 0; st < R.STAGES.Length; st++)
                {
                    if (!Analysis.Normal(st)) continue; if (floorBase.TryGetValue(st, out double y0) && Math.Abs(y0 - cfg.tNormal) <= Math.Max(cfg.tol, 1.5 * floorSe[st])) continue;   // 표본 오차 안이면 건드리지 않는다 (잡음을 쫓지 않게)
                    int b0 = R.STAGES[st].budget, fl = st + 1; if (b0 <= 0) continue;
                    var s = new Search { name = "bud" + st, key = $"stage.{fl}.budget", bal = $"stage.{fl}.budget", note = $"{fl}층 몹 예산", stages = new List<int> { st }, target = cfg.tNormal, x0 = b0, lo = Math.Ceiling(b0 * cfg.dBudget.min), hi = Math.Floor(b0 * cfg.dBudget.max), step = 1, tol = cfg.tol, maxEvals = cfg.maxEvals, integer = true, lines = x => new[] { $"stage.{fl}.budget=" + F(x) } };
                    if (floorBase.ContainsKey(st)) { s.pts.Add((b0, y0)); s.per[b0] = new Dictionary<int, double> { [st] = y0 }; }
                    s2.Add(s);
                }
            if (cfg.dBoss.use)
                for (int st = 0; st < R.STAGES.Length; st++)
                {
                    if (Analysis.Normal(st)) continue; string id = R.STAGES[st].boss; if (id == null) continue; var m = R.MON[id];
                    bool useL = R.Act(st) >= 2 && m.atkL > 0; int a0 = useL ? m.atkL : m.atk; string f = useL ? "atkL" : "atk"; int fl = st + 1;
                    s2.Add(new Search { name = "boss" + st, key = $"mon.{id}.{f}", bal = $"{id}.{f}", note = $"{fl}층 {Cfg.KindKo(st)} {m.name} 공격력", stages = new List<int> { st }, target = cfg.Target(st), x0 = a0, lo = Math.Max(1, Math.Ceiling(a0 * cfg.dBoss.min)), hi = Math.Floor(a0 * cfg.dBoss.max), step = 1, tol = cfg.tol, maxEvals = cfg.maxEvals, integer = true, lines = x => new[] { $"mon.{id}.{f}=" + F(x) } });
                }
            RunAll(cfg, ch, s2, fixedLines.ToArray(), n, "층 예산·보스 탐색");
            foreach (var s in s2) { var b = s.Best; if (Math.Abs(b.x - s.x0) > 1e-9) { edits.Add((s.key, s.x0, b.x, s.bal, s.note + $" ({s.pts.OrderBy(p => Math.Abs(p.x - s.x0)).First().y:0.0} → {b.y:0.0}, 목표 {s.target:0.#}){s.Edge}")); fixedLines.Add(s.key + "=" + F(b.x)); } }

            // 확인: 새 시드로 수정 전·후를 모든 층에서
            var units = new List<Unit>();
            bool haveBase = baseFloors != null && baseFloors.Count == R.STAGES.Length;   // 수정 전 값은 층별 측정(floors)이 있으면 그것을 쓴다
            for (int st = 0; st < R.STAGES.Length; st++) { if (!haveBase) units.Add(new Unit { id = "v0|" + st, ch = ch, stage = st, n = nv, salt = 7 }); units.Add(new Unit { id = "v1|" + st, ch = ch, stage = st, n = nv, salt = 7, overlay = fixedLines.ToArray() }); }
            var vr = Jobs.Run(cfg, units, ch + " 수정안 확인");
            var floors = new JsonArray(); var after = new JsonArray();
            for (int st = 0; st < R.STAGES.Length; st++)
            {
                var a = vr["v1|" + st]; double bv, bd, bt;
                if (haveBase) { var bf = baseFloors[st]; bv = (double)bf["val"]; bd = (double)bf["mean"]; bt = (double)bf["turns"]; } else { var b = vr["v0|" + st]; bv = St.R2(Analysis.Val(cfg, b)); bd = St.R2(St.Mean(b.dmg)); bt = St.R1(St.Mean(b.turns)); }
                floors.Add(new JsonObject { ["floor"] = st + 1, ["kind"] = Cfg.Kind(st), ["target"] = cfg.Target(st), ["before"] = bv, ["after"] = St.R2(Analysis.Val(cfg, a)), ["beforeDmg"] = bd, ["afterDmg"] = St.R2(St.Mean(a.dmg)), ["afterP90"] = St.R1(St.Pct(Analysis.Meas(cfg, a), .9)), ["afterDead"] = St.R3(a.dead / (double)Math.Max(1, a.dmg.Count)), ["beforeTurns"] = bt, ["afterTurns"] = St.R1(St.Mean(a.turns)) });
                var fn = new JsonObject { ["floor"] = st + 1, ["net"] = new JsonArray(a.net.Select(x => (JsonNode)x).ToArray()) }; after.Add(fn);
            }
            // 수정안 출력: 랩 JSON (bal.py lab 형식, 배열 키는 배열 통째로) + bal.py 명령
            var changes = new JsonObject(); var cmds = new JsonArray(); var ed = new JsonArray();
            foreach (var e in edits)
            {
                ed.Add(new JsonObject { ["key"] = e.key, ["from"] = e.from, ["to"] = e.to, ["note"] = e.note });
                cmds.Add("python tools/bal.py set " + e.bal + " " + F(e.to));
                int br = e.key.IndexOf('[');
                if (br > 0)
                {
                    string ak = e.key.Substring(0, br); int i = int.Parse(e.key.Substring(br + 1, e.key.Length - br - 2));
                    if (!changes.ContainsKey(ak)) { double[] cur = ak == "curve.ActAtkX" ? R.ActAtkX : ak == "curve.AtkFixMul" ? R.AtkFixMul : R.ActHpX; changes[ak] = new JsonArray(cur.Select(x => (JsonNode)x).ToArray()); }
                    changes[ak].AsArray()[i] = e.to;
                }
                else changes[e.key] = e.to;
            }
            var o = new JsonObject
            {
                ["n"] = n, ["nValidate"] = nv, ["baseFromFloors"] = haveBase, ["stat"] = cfg.stat, ["measure"] = cfg.measure, ["targets"] = new JsonObject { ["normal"] = cfg.tNormal, ["elite"] = cfg.tElite, ["boss"] = cfg.tBoss, ["tolerance"] = cfg.tol },
                ["edits"] = ed, ["commands"] = cmds, ["lab"] = new JsonObject { ["changes"] = changes }, ["overlay"] = new JsonArray(fixedLines.Select(x => (JsonNode)x).ToArray()), ["floors"] = floors
            };
            var trace = new JsonArray(); foreach (var s in s1.Concat(s2)) trace.Add(new JsonObject { ["dial"] = s.key, ["note"] = s.note, ["target"] = s.target, ["tried"] = new JsonArray(s.pts.Select(p => (JsonNode)new JsonObject { ["x"] = p.x, ["y"] = St.R2(p.y) }).ToArray()) });
            o["trace"] = trace;
            o["budgetAfter"] = Analysis.Budget(cfg, ch, after);
            return o;
        }
    }
}
