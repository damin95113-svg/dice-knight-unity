// 사용: dotnet DkQa.dll [--depth 1|2] [--one] [--par 4] [--seeds 1-100] [--ch knight|all] [--jobs 8] [--out qa_out] [--k 6] [--audit 0.1] [--naive] [--trace]
// 결과 (기본 tools/qa/out): <out>/runs.jsonl (런마다 한 줄), --trace면 <out>/turns.jsonl (턴마다 한 줄). 요약은 표준 출력. 리뷰: python tools/qa/review.py tools/qa/out
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceKnight;

namespace DkQa
{
    static class Program
    {
        static int Main(string[] a)
        {
            string Arg(string k, string d) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
            bool Flag(string k) => Array.IndexOf(a, k) >= 0;
            var seeds = ParseSeeds(Arg("--seeds", "1-20"));
            string chArg = Arg("--ch", "knight"); var chars = chArg == "all" ? Rules.CharOrder.ToList() : chArg.Split(',').ToList();
            int jobs = int.Parse(Arg("--jobs", Environment.ProcessorCount.ToString()));
            string outDir = Arg("--out", "tools/qa/out"); Directory.CreateDirectory(outDir);
            var cfg = new BotCfg { K = int.Parse(Arg("--k", "12")), Audit = double.Parse(Arg("--audit", "0"), System.Globalization.CultureInfo.InvariantCulture), Smart = !Flag("--naive") };
            cfg.KeepCands = int.Parse(Arg("--cands", "10")); cfg.RollBudget = int.Parse(Arg("--budget", "30")); cfg.Exhaustive = int.Parse(Arg("--exh", "400")); cfg.Margin = double.Parse(Arg("--margin", ".3"), System.Globalization.CultureInfo.InvariantCulture);
            bool one = Flag("--one");   // 한 런 최대한 빨리: --fast 리롤 + 가벼운 2턴 앞보기 + --par (CPU 수, 4까지)
            if (one) { cfg.Beam = 4; cfg.B2 = 24; }
            if (Flag("--fast") || one) { cfg.K = 6; cfg.KeepCands = 6; cfg.RollBudget = 20; cfg.Exhaustive = 200; cfg.AllKeeps = false; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            cfg.Depth = int.Parse(Arg("--depth", "2")); cfg.Beam = int.Parse(Arg("--beam", cfg.Beam.ToString())); cfg.S2 = int.Parse(Arg("--s2", cfg.S2.ToString()));
            cfg.B2 = int.Parse(Arg("--b2", cfg.B2.ToString())); cfg.Gap = double.Parse(Arg("--gap", cfg.Gap.ToString(inv)), inv); cfg.Margin2 = double.Parse(Arg("--margin2", cfg.Margin2.ToString(inv)), inv);
            if (Flag("--no-gskill")) cfg.GSkill = false; if (Flag("--no-halve")) cfg.Halve = false;
            bool trace = Flag("--trace");
            LoadWeights(Arg("--weights", Path.Combine(AppContext.BaseDirectory, "relic_weights.json")));
            // --sets "키=값;키=값": 표 값 가정 (balance.json 경로, 밸런스 랩 LiveApply 형식, tools/ev 의 --set 과 같음). 표는 안 바뀐다. 일꾼 프로세스에도 그대로 넘어간다
            if (Flag("--sets")) { var bad = new List<string>(); Rules.LiveApply(Arg("--sets", "").Replace(';', '\n'), bad); if (bad.Count > 0) { Console.Error.WriteLine("모르는 표 키: " + string.Join(", ", bad)); return 2; } }
            // --force "21=powder_chief;27=plate_warden": 그 층의 엘리트·보스 후보를 하나로 고정 (층 번호는 1부터, "21=" 처럼 비우면 기본 후보만). 바리에이션별 승률을 잴 때
            if (Flag("--force")) foreach (var kv in Arg("--force", "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var q = kv.Split('='); int f = int.Parse(q[0]) - 1; var id = q.Length > 1 && q[1].Length > 0 ? q[1] : Rules.STAGES[f].boss; if (!Rules.MON.ContainsKey(id)) { Console.Error.WriteLine("모르는 몬스터: " + id); return 2; } Rules.STAGES[f].bosses = new[] { id }; }

            // --par N: 한 런을 N개 프로세스가 같이 돌린다 (Lockstep.cs). 런은 차례로. --jobs는 무시
            int par = int.Parse(Arg("--par", one ? FreeCores().ToString() : "1"));
            if (par > 1 && !Flag("--lockstep"))
            {
                var sw = Stopwatch.StartNew(); var psis = new List<ProcessStartInfo>(); var parts = new List<string>();
                var drop = new[] { "--out", "--jobs" };
                var rest = a.Where((x, i) => !drop.Contains(x) && !(i > 0 && drop.Contains(a[i - 1]))).ToList();
                for (int j = 0; j < par; j++)
                {
                    string pd = j == 0 ? outDir : Path.Combine(outDir, "lockstep" + j); if (j > 0) parts.Add(pd);
                    var psi = new ProcessStartInfo(Environment.ProcessPath, $"\"{typeof(Program).Assembly.Location}\" --worker --lockstep {j} --out \"{pd}\" --jobs 1 " + string.Join(" ", rest.Select(x => "\"" + x + "\"")));
                    if (Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("DkQa", StringComparison.OrdinalIgnoreCase)) psi.Arguments = psi.Arguments.Substring(psi.Arguments.IndexOf("--worker"));
                    psis.Add(psi);
                }
                Lockstep.Hub(psis);
                foreach (var pd in parts) if (Directory.Exists(pd)) Directory.Delete(pd, true);
                foreach (var l in File.ReadAllLines(Path.Combine(outDir, "runs.jsonl"))) Console.WriteLine(Regex.Replace(l, "^.*?\"ch\":\"(\\w+)\",\"result\":\"(\\w+)\".*?\"floor\":(\\d+),\"hp\":(-?\\d+),\"max\":(\\d+),\"turns\":(\\d+).*\"ms\":([\\d.]+).*$", m => $"{m.Groups[1]} {m.Groups[2]} floor {m.Groups[3]} hp {m.Groups[4]}/{m.Groups[5]} turns {m.Groups[6]} {double.Parse(m.Groups[7].Value, inv) / 1000:0.0}s"));
                Summary(outDir, sw.Elapsed.TotalSeconds);
                return 0;
            }
            if (Flag("--lockstep")) { Lockstep.InitWorker(int.Parse(Arg("--lockstep", "0")), par); }

            // 여러 프로세스로 나눠 돌린다 (Rules에 스레드 안전하지 않은 정적 상태가 있어 스레드 대신 프로세스)
            if (jobs > 1 && !Flag("--worker") && seeds.Count * chars.Count > 1)
            {
                var sw = Stopwatch.StartNew(); var procs = new List<Process>(); var parts = new List<string>();
                var all = chars.SelectMany(c => seeds.Select(s => (c, s))).ToList(); int per = (all.Count + jobs - 1) / jobs;
                for (int j = 0; j < jobs && j * per < all.Count; j++)
                {
                    var chunk = all.Skip(j * per).Take(per).ToList(); string pd = Path.Combine(outDir, "part" + j); parts.Add(pd);
                    var rest = a.Where((x, i) => !new[] { "--seeds", "--ch", "--jobs", "--out" }.Contains(x) && !(i > 0 && new[] { "--seeds", "--ch", "--jobs", "--out" }.Contains(a[i - 1]))).ToList();
                    string list = string.Join(";", chunk.Select(x => x.c + ":" + x.s));
                    var psi = new ProcessStartInfo(Environment.ProcessPath, $"\"{typeof(Program).Assembly.Location}\" --worker --list \"{list}\" --out \"{pd}\" --jobs 1 " + string.Join(" ", rest.Select(x => "\"" + x + "\""))) { UseShellExecute = false, RedirectStandardOutput = true };
                    if (Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("DkQa", StringComparison.OrdinalIgnoreCase)) psi.Arguments = psi.Arguments.Substring(psi.Arguments.IndexOf("--worker"));
                    var p = Process.Start(psi); procs.Add(p);
                }
                foreach (var p in procs) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); }
                Merge(outDir, parts, "runs.jsonl"); if (trace) Merge(outDir, parts, "turns.jsonl");
                foreach (var pd in parts) Directory.Delete(pd, true);
                Summary(outDir, sw.Elapsed.TotalSeconds);
                return 0;
            }
            var work = Flag("--list") ? Arg("--list", "").Split(';').Select(x => { var p = x.Split(':'); return (c: p[0], s: int.Parse(p[1])); }).ToList() : chars.SelectMany(c => seeds.Select(s => (c, s))).ToList();
            var sw1 = Stopwatch.StartNew();
            using (var runs = new StreamWriter(Path.Combine(outDir, "runs.jsonl")))
            using (var turns = trace ? new StreamWriter(Path.Combine(outDir, "turns.jsonl")) : null)
                foreach (var (c, s) in work)
                {
                    var L = Runner.Play(s, c, cfg, turns); runs.WriteLine(Json.RunLine(L)); runs.Flush();
                    if (!Flag("--worker")) Console.WriteLine($"{c} seed {s}: {L.result} floor {L.floor} hp {L.hp}/{L.max} turns {L.turns} {L.ms / 1000:0.0}s");
                }
            Lockstep.Done();
            if (!Flag("--worker")) Summary(outDir, sw1.Elapsed.TotalSeconds);
            if (Bot.Prof && Lockstep.Id == 0) { double f = 1000.0 / Stopwatch.Frequency; Console.Error.WriteLine($"prof: ply2 cands {Bot.Ply2Cands} hits {Bot.Ply2Hits} leaves {Bot.Ply2Leaves} | sim {Bot.PSim * f:0}ms (clone {Bot.PClone * f:0}, value {Bot.PVal * f:0}) total {sw1.Elapsed.TotalMilliseconds:0}ms"); }
            return 0;
        }

        static void Merge(string outDir, List<string> parts, string name)
        {
            using var w = new StreamWriter(Path.Combine(outDir, name));
            foreach (var pd in parts) { var f = Path.Combine(pd, name); if (File.Exists(f)) foreach (var l in File.ReadLines(f)) w.WriteLine(l); }
        }

        static void Summary(string outDir, double sec)
        {
            var lines = File.ReadAllLines(Path.Combine(outDir, "runs.jsonl"));
            int n = lines.Length, win = lines.Count(l => l.Contains("\"win\":true")), err = lines.Count(l => l.Contains("\"result\":\"error\"")), stall = lines.Count(l => l.Contains("\"result\":\"stall\"") || l.Contains("\"result\":\"guard\""));
            double avgFloor = lines.Select(l => int.Parse(Regex.Match(l, "\"floor\":(\\d+)").Groups[1].Value)).DefaultIfEmpty(0).Average();
            Console.WriteLine($"QA {n} runs in {sec:0.0}s ({(n == 0 ? 0 : sec / n):0.00}s/run wall) | win {win * 100.0 / Math.Max(1, n):0}% | avg floor {avgFloor:0.0} | errors {err} | stalls {stall} -> {Path.Combine(outDir, "runs.jsonl")}");
        }

        // --one 기본 --par: 비어 있는 코어 수 (리눅스는 /proc/loadavg로 다른 작업을 뺀다), 1~4
        static int FreeCores()
        {
            int n = Environment.ProcessorCount; double load = 0;
            try { if (File.Exists("/proc/loadavg")) load = double.Parse(File.ReadAllText("/proc/loadavg").Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture); } catch { }
            return Math.Max(1, Math.Min(4, (int)Math.Round(n - load)));
        }
        static List<int> ParseSeeds(string s)
        {
            var o = new List<int>();
            foreach (var part in s.Split(',')) { var m = part.Split('-'); if (m.Length == 2) for (int i = int.Parse(m[0]); i <= int.Parse(m[1]); i++) o.Add(i); else o.Add(int.Parse(part)); }
            return o;
        }
        static void LoadWeights(string path)
        {
            if (!File.Exists(path)) return; Bot.Weights = new Dictionary<string, double[]>();
            foreach (Match m in Regex.Matches(File.ReadAllText(path), "\"([a-z0-9_]+)\"\\s*:\\s*\\[\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\]"))
                Bot.Weights[m.Groups[1].Value] = new[] { double.Parse(m.Groups[2].Value), double.Parse(m.Groups[3].Value) };
        }
    }
}
