// 일감 나누기: 규칙 표(Rules 의 정적 값)를 가정(overlay)마다 따로 바꿔야 하므로, 가정 하나 = 프로세스 하나로 돌린다 (표를 되돌릴 필요가 없다).
// 부모가 일감 파일(JSON)을 쓰고 자식(--worker)이 결과 파일을 쓴다. 표본 시드는 (seed, 층, 표본 번호)로 정해져 어떻게 나눠도 결과가 같다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    public class Unit
    {
        public string id;          // 결과를 모을 이름 (같은 id 의 조각은 합친다)
        public string ch; public int stage, t0, n, salt; public double hpW; public int passive;   // passive > 0: 싸우지 않고 적 턴 passive번의 공격만 센다   // hpW > 0: 이 일감만 체력 값 배수를 바꾼다 (정책 민감도)
        public string[] mobs;      // 통제된 판 (null = 실제 층): "orc*3", "drummer*1"
        public string[] overlay;   // 이 일감만의 가정 (기본 가정 위에 덧씌움)
    }
    public class Work { public string cfg; public bool fast; public int seed; public string[] baseOverlay; public string[] overlay; public List<Unit> units = new List<Unit>(); }
    public class UnitOut { public string id; public FloorAgg agg; }

    public static class Jobs
    {
        static readonly JsonSerializerOptions JO = new JsonSerializerOptions { IncludeFields = true };
        public static int Procs = Environment.ProcessorCount;
        public static string TmpDir;

        // ── 자식 ──
        public static int Worker(string inPath, string outPath)
        {
            var w = JsonSerializer.Deserialize<Work>(File.ReadAllText(inPath), JO);
            var cfg = Cfg.Load(w.cfg); cfg.fast = w.fast; cfg.seed = w.seed; cfg.overlay = w.baseOverlay.ToList();
            Cfg.Apply(cfg.overlay); Cfg.Apply(w.overlay);
            Sim.LoadWeights(WeightsPath(w.cfg));
            var outs = new List<UnitOut>();
            foreach (var u in w.units)
            {
                List<(string, int)> micro = u.mobs?.Select(s => { var p = s.Split('*'); return (p[0], p.Length > 1 ? int.Parse(p[1]) : 1); }).ToList();
                outs.Add(new UnitOut { id = u.id, agg = Sim.RunFloor(cfg, u.ch, u.stage, u.t0, u.n, u.salt, micro, u.hpW, u.passive) });
            }
            File.WriteAllText(outPath, JsonSerializer.Serialize(outs, JO));
            return 0;
        }
        public static string WeightsPath(string cfgPath) { string p = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(cfgPath)), "..", "qa", "relic_weights.json"); return File.Exists(p) ? p : Path.Combine("tools", "qa", "relic_weights.json"); }   // 유물 가중치는 QA 봇 것을 같이 쓴다

        // ── 부모 ──
        static double Cost(Unit u) => u.passive > 0 ? u.n * .002 : u.n * (u.mobs != null ? .25 : 1 + u.stage / 5.0 + (u.stage % 6 == 5 ? 1 : 0));

        /// 일감을 모두 돌려 id 별로 합친 결과. 같은 가정끼리 묶어 프로세스로 나눈다
        public static Dictionary<string, FloorAgg> Run(Cfg cfg, List<Unit> units, string label)
        {
            var res = new Dictionary<string, FloorAgg>(); if (units.Count == 0) return res;
            var sw = Stopwatch.StartNew();
            // 큰 일감은 표본을 조각낸다 (코어마다 고르게)
            var parts = new List<Unit>();
            foreach (var u in units)
            {
                int chunk = u.passive > 0 ? u.n : Math.Max(4, (int)Math.Ceiling(u.n / (double)Math.Max(1, Procs)));
                for (int a = 0; a < u.n; a += chunk) parts.Add(new Unit { id = u.id, ch = u.ch, stage = u.stage, t0 = u.t0 + a, n = Math.Min(chunk, u.n - a), salt = u.salt, mobs = u.mobs, overlay = u.overlay, hpW = u.hpW, passive = u.passive });
            }
            double total = parts.Sum(Cost), target = Math.Max(total / (Procs * 6.0), 1);
            var batches = new List<Work>();
            foreach (var g in parts.GroupBy(u => string.Join("\n", u.overlay ?? new string[0])))
            {
                Work cur = null; double acc = 0;
                foreach (var u in g.OrderByDescending(Cost))
                {
                    if (cur == null || acc >= target) { cur = new Work { cfg = cfg.path, fast = cfg.fast, seed = cfg.seed, baseOverlay = cfg.overlay.ToArray(), overlay = u.overlay ?? new string[0] }; batches.Add(cur); acc = 0; }
                    cur.units.Add(u); acc += Cost(u);
                }
            }
            batches = batches.OrderByDescending(b => b.units.Sum(Cost)).ToList();
            Directory.CreateDirectory(TmpDir);
            int next = -1, done = 0; string err = null; var lockO = new object();
            var tasks = Enumerable.Range(0, Math.Max(1, Math.Min(Procs, batches.Count))).Select(_ => Task.Run(() =>
            {
                for (; ; )
                {
                    int i = Interlocked.Increment(ref next); if (i >= batches.Count || err != null) return;
                    string tag = Guid.NewGuid().ToString("N").Substring(0, 10), inP = Path.Combine(TmpDir, tag + ".in.json"), outP = Path.Combine(TmpDir, tag + ".out.json");
                    File.WriteAllText(inP, JsonSerializer.Serialize(batches[i], JO));
                    var psi = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                    if (!Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("DkEv", StringComparison.OrdinalIgnoreCase)) psi.ArgumentList.Add(typeof(Jobs).Assembly.Location);
                    psi.ArgumentList.Add("--worker"); psi.ArgumentList.Add(inP); psi.ArgumentList.Add(outP);
                    using var p = Process.Start(psi); var eo = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEnd(); p.WaitForExit();
                    if (p.ExitCode != 0 || !File.Exists(outP)) { lock (lockO) err = "일감 실패: " + eo.Result; return; }
                    var outs = JsonSerializer.Deserialize<List<UnitOut>>(File.ReadAllText(outP), JO);
                    lock (lockO)
                    {
                        foreach (var o in outs) { if (!res.TryGetValue(o.id, out var a)) res[o.id] = a = new FloorAgg(); a.Add(o.agg); }
                        done++; Console.Error.Write($"\r  {label}: {done}/{batches.Count} 묶음 ({sw.Elapsed.TotalSeconds:0}s)   ");
                    }
                    File.Delete(inP); File.Delete(outP);
                }
            })).ToArray();
            Task.WaitAll(tasks); Console.Error.WriteLine();
            if (err != null) throw new Exception(err);
            return res;
        }
    }
}
