// 기댓값 밸런스 도구 (tools/ev). 사용법·가정은 tools/ev/README.md, 가정 값은 tools/ev/ev-rules.json.
//   dotnet DkEv.dll [all|floors|synergy|placement|suggest|report] [--fast] [--ch knight,monk] [--hp 50] [--set 키=값]... [--trials N] [--jobs N] [--seed N] [--rules 파일] [--out 폴더]
// 게임 표·규칙은 바꾸지 않는다: 가정은 프로세스 안에서만 Rules.LiveApply 로 덧씌운다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    static class Program
    {
        static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions { WriteIndented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };
        static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };

        static int Main(string[] a)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (a.Length >= 3 && a[0] == "--worker") return Jobs.Worker(a[1], a[2]);
            string Arg(string k, string d) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
            bool Flag(string k) => Array.IndexOf(a, k) >= 0;
            string mode = a.Length > 0 && !a[0].StartsWith("--") ? a[0] : "all";
            if (mode == "help" || Flag("--help")) { Console.WriteLine("사용: bash tools/ev/ev.sh [all|floors|synergy|placement|suggest|report] [--fast] [--ch knight,monk] [--hp 50] [--set 키=값]... [--trials N] [--jobs N] [--seed N] [--rules 파일] [--out 폴더]\n자세한 설명: tools/ev/README.md"); return 0; }
            string rules = Arg("--rules", Path.Combine("tools", "ev", "ev-rules.json")); string outDir = Arg("--out", Path.Combine("tools", "ev", "out"));
            if (!File.Exists(rules)) { Console.Error.WriteLine("설정 파일이 없다: " + rules + " (프로젝트 루트에서 실행)"); return 2; }
            var cfg = Cfg.Load(rules); cfg.fast = Flag("--fast");
            if (Flag("--ch")) cfg.classes = Arg("--ch", "knight") == "all" ? R.CharOrder.ToList() : Arg("--ch", "knight").Split(',').ToList();
            if (Flag("--hp")) cfg.hp = int.Parse(Arg("--hp", "50")); if (Flag("--seed")) cfg.seed = int.Parse(Arg("--seed", "1"));
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "--set") { int eq = a[i + 1].IndexOf('='); if (eq <= 0) { Console.Error.WriteLine("--set 키=값"); return 2; } cfg.userOverlay.AddRange(Cfg.Expand(a[i + 1].Substring(0, eq).Trim(), a[i + 1].Substring(eq + 1).Trim())); }
            foreach (var c in cfg.classes) if (!R.CHARS.ContainsKey(c)) { Console.Error.WriteLine("모르는 캐릭터: " + c); return 2; }
            var tableHp = R.CHARS.ToDictionary(kv => kv.Key, kv => kv.Value.hp); double tableActHeal = R.ActHeal;
            cfg.Finish(); Cfg.Apply(cfg.overlay);   // 부모도 같은 가정을 쓴다 (몹 수치 표시·다이얼 지금 값)
            Jobs.Procs = Math.Max(1, int.Parse(Arg("--jobs", Environment.ProcessorCount.ToString()))); Jobs.TmpDir = Path.Combine(outDir, "tmp");
            Directory.CreateDirectory(outDir);
            int trials = Flag("--trials") ? int.Parse(Arg("--trials", "0")) : 0;
            string evPath = Path.Combine(outDir, "ev.json");

            // 같은 가정으로 잰 지난 결과만 이어 쓴다
            string sig = Sig(cfg, rules); string commit = Git("rev-parse --short HEAD") + (Git("status --porcelain -- Assets/Scripts/Core balance").Length > 0 ? "+수정" : "");
            JsonObject root = null;
            if (File.Exists(evPath)) { try { root = JsonNode.Parse(File.ReadAllText(evPath)).AsObject(); } catch { root = null; } }
            if (root != null && (string)root["meta"]?["sig"] != sig && mode != "report") { Console.Error.WriteLine("가정·규칙이 지난 결과와 달라 ev.json 을 새로 만든다."); root = null; }
            if (root == null) { if (mode == "report") { Console.Error.WriteLine("ev.json 이 없다"); return 2; } root = new JsonObject { ["classes"] = new JsonObject() }; }
            if (mode != "report") root["meta"] = new JsonObject
            {
                ["tool"] = "tools/ev", ["sig"] = sig, ["commit"] = commit, ["date"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["seed"] = cfg.seed, ["hp"] = cfg.hp,
                ["overlay"] = new JsonArray(Summ(cfg).Select(x => (JsonNode)x).ToArray()), ["stat"] = cfg.stat, ["measure"] = cfg.measure, ["hpWeight"] = cfg.hpWeight, ["tNormal"] = cfg.tNormal, ["tElite"] = cfg.tElite, ["tBoss"] = cfg.tBoss, ["byAct"] = cfg.tByAct == null ? null : new JsonArray(cfg.tByAct.Select(t => (JsonNode)new JsonArray(t.Select(v => (JsonNode)v).ToArray())).ToArray()),
                ["policy"] = $"QA 봇 정책(후보 배치마다 실제 규칙으로 한 턴을 돌려 보고 고른다, 리롤 표본 K={cfg.K}) · 체력 값 배수 hpWeight={cfg.hpWeight:0.##} · 턴 비용 {cfg.turnCost:0.##} · 층 시작 스킬 충전 확률 {cfg.startCharge:0.##} · 유물은 게임 제안 규칙으로 뽑아 {(cfg.relicPick == "random" ? "무작위로" : "가중치가 가장 높은 것을")} 고름"
            };
            var sw = Stopwatch.StartNew();
            Sim.LoadWeights(Jobs.WeightsPath(rules));
            foreach (var ch in cfg.classes)
            {
                var classes = root["classes"].AsObject();
                if (mode == "report") { if (classes[ch] != null) classes[ch]["observations"] = Observe(cfg, ch, classes[ch].AsObject(), tableHp[ch], tableActHeal); continue; }
                if (classes[ch] == null) classes[ch] = new JsonObject(); var c = classes[ch].AsObject();
                c["name"] = R.CHARS[ch].name; c["hp"] = R.CHARS[ch].hp; c["tableHp"] = tableHp[ch];
                if (mode == "all" || mode == "floors")
                {
                    int n = trials > 0 ? trials : cfg.N(cfg.nFloors);
                    var stages = ParseFloors(Arg("--floors", "1-30"));
                    c["floors"] = Analysis.Floors(cfg, ch, stages, n); c["floorsFast"] = cfg.fast;
                    if (stages.Count == 30) c["budget"] = Analysis.Budget(cfg, ch, c["floors"].AsArray()); else c.Remove("budget");
                    Save(root, outDir);
                    if (cfg.sensW.Count > 0 && cfg.sensFloors.Count > 0 && !Flag("--no-sens")) c["sensitivity"] = Analysis.Sensitivity(cfg, ch, c["floors"].AsArray(), trials > 0 ? Math.Min(trials, cfg.nSens) : cfg.N(cfg.nSens));
                    Save(root, outDir);
                }
                if (mode == "all" || mode == "synergy") { c["synergy"] = Analysis.Synergy(cfg, ch, trials > 0 ? trials : cfg.N(cfg.nSynergy), c["floors"]?.AsArray()); Save(root, outDir); }
                if (mode == "all" || mode == "placement") { c["placement"] = Analysis.Placement(cfg, ch, trials > 0 ? trials : cfg.N(cfg.nPlacement), c["floors"]?.AsArray()); Save(root, outDir); }
                if (mode == "suggest")
                {
                    var sg = Suggest.Run(cfg, ch, trials > 0 ? trials : cfg.N(cfg.nSuggest), trials > 0 ? trials : cfg.N(cfg.nValidate), c["floors"]?.AsArray()); c["suggest"] = sg;
                    string suffix = cfg.classes.Count > 1 ? "-" + ch : "";
                    File.WriteAllText(Path.Combine(outDir, "suggest" + suffix + ".json"), sg["lab"].ToJsonString(Indented));
                    var sh = new List<string> { "#!/usr/bin/env bash", "# tools/ev suggest 가 만든 수정안 (" + R.CHARS[ch].name + " 기준, 규칙 커밋 " + commit + "). 아직 적용되지 않았다. 컨펌 뒤 프로젝트 루트에서 실행.", "# 전제(가정): " + (Summ(cfg).Count == 0 ? "없음" : string.Join(" · ", Summ(cfg))) + "  ← 이 값들은 아래 명령에 들어 있지 않다", "set -eu" };
                    foreach (var e in sg["edits"].AsArray()) sh.Add("# " + e["note"] + ": " + e["from"] + " → " + e["to"]);
                    foreach (var x in sg["commands"].AsArray()) sh.Add((string)x);
                    File.WriteAllText(Path.Combine(outDir, "suggest" + suffix + ".sh"), string.Join("\n", sh) + "\n");
                }
                c["observations"] = Observe(cfg, ch, c, tableHp[ch], tableActHeal);
                Save(root, outDir);
            }
            Save(root, outDir);
            try { if (Directory.Exists(Jobs.TmpDir) && !Directory.EnumerateFileSystemEntries(Jobs.TmpDir).Any()) Directory.Delete(Jobs.TmpDir); } catch { }
            Console.WriteLine($"끝 ({sw.Elapsed.TotalSeconds:0}s) → {Path.Combine(outDir, "report.md")} · {evPath}");
            Brief(root);
            return 0;
        }

        static void Save(JsonObject root, string outDir)
        {
            string json = root.ToJsonString(Pretty); File.WriteAllText(Path.Combine(outDir, "ev.json"), json);
            File.WriteAllText(Path.Combine(outDir, "report.md"), Report.Render(JsonNode.Parse(json).AsObject()));   // 파일에서 읽은 것과 같은 꼴로 그린다
        }
        static List<string> Summ(Cfg cfg)
        {
            var l = new List<string>(); if (cfg.hp > 0) l.Add("모든 캐릭터 체력=" + cfg.hp); l.AddRange(cfg.userOverlay); return l;
        }
        static string Sig(Cfg cfg, string rules)
        {
            // 표본 수·목표·제안 설정은 빼고, 결과를 바꾸는 가정만
            string s = string.Join("\n", cfg.overlay) + "|" + cfg.seed + "|" + cfg.K + cfg.keepCands + cfg.rollBudget + cfg.exhaustive + cfg.allKeeps + cfg.margin.ToString(CultureInfo.InvariantCulture) + cfg.startCharge.ToString(CultureInfo.InvariantCulture) + cfg.relicPick + cfg.maxTurns + "/" + cfg.turnCost.ToString(CultureInfo.InvariantCulture) + "/" + cfg.hpWeight.ToString(CultureInfo.InvariantCulture)
                + "|" + string.Join(";", cfg.profiles.Select(p => p.Key + ":" + string.Join(",", p.Value.Select(r => $"{r.from}-{r.to}/{r.bonusDice}/{string.Join("", r.faces)}/{r.relics}/{string.Join("+", r.fixedRelics)}/{r.dmgX.ToString(CultureInfo.InvariantCulture)}/{r.blockAdd}"))))
                + "|" + Git("rev-parse HEAD:Assets/Scripts/Core") + Git("rev-parse HEAD:balance");
            unchecked { ulong h = 14695981039346656037; foreach (char ch in s) { h ^= ch; h *= 1099511628211; } return h.ToString("x"); }
        }
        static string Git(string args)
        {
            try { var p = Process.Start(new ProcessStartInfo("git", args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false }); string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(); return p.ExitCode == 0 ? o : ""; } catch { return ""; }
        }
        static List<int> ParseFloors(string s)
        {
            var o = new List<int>();
            foreach (var part in s.Split(',')) { var m = part.Split('-'); if (m.Length == 2) for (int i = int.Parse(m[0]); i <= int.Parse(m[1]); i++) o.Add(i - 1); else o.Add(int.Parse(part) - 1); }
            return o.Where(x => x >= 0 && x < R.STAGES.Length).Distinct().OrderBy(x => x).ToList();
        }

        // 체력 압박을 약하게 만드는 규칙: 표 값(가정 전)과 이번 측정에서 읽는다
        static JsonArray Observe(Cfg cfg, string ch, JsonObject c, int tableHp, double tableActHeal)
        {
            var o = new JsonArray(); var ci = CultureInfo.InvariantCulture;
            o.Add($"막 이동 회복 `curve.ActHeal` = {tableActHeal.ToString("0.##", ci)}: 보스를 잡으면 최대 체력의 {tableActHeal * 100:0}%를 회복한다. 1이면 막이 바뀔 때마다 체력이 가득 차서, 한 막에서 깎인 체력이 다음 막으로 이어지지 않는다 (불씨 4단계부터만 `ActHealEmber` = {R.ActHealEmber.ToString("0.##", ci)}).");
            o.Add($"층 사이 회복 선택지가 거의 없다: 쉼터 주사위의 목적지는 {string.Join(" · ", R.BreakDest)} 이고 휴식은 빠져 있다 (`Core/Break.cs` 기준. 휴식 규칙 `Rules.Rest` = 최대 체력의 40% 는 코드에 남아 있다). 회복은 황금마차 물약(최대 체력의 {R.PotionPct * 100:0}%, 쇠조각 {R.PotionPrice}, 방문당 1개)과 유물뿐이라, '강화냐 회복이냐'는 지금 '유물 값이냐 물약 값이냐'로만 있다. 엘리트·보스층 뒤 보물상자에도 회복 선택지는 없다 (줄 유물이 없을 때만 완전 회복).");
            o.Add($"표의 최대 체력: {R.CHARS[ch].name} {tableHp}. 이 리포트는 가정값 {R.CHARS[ch].hp}으로 쟀다. 몹 수치를 그대로 두고 체력만 올리면 같은 피해가 체력의 더 작은 몫이 되어 압박은 오히려 준다 (7절 체력 예산).");
            var floors = c["floors"]?.AsArray();
            if (floors != null && floors.Count > 0)
            {
                double Avg(Func<JsonNode, double> f) => floors.Average(f);
                o.Add($"방어: 공격받은 턴 중 한 점도 안 뚫린 턴이 층 평균 {(1 - Avg(f => (double)f["def"]["leakRate"])) * 100:0}%. 퍼펙트 패링(공격 합 = 방어 → 피해 0 + 반사)은 공격받은 턴의 {Avg(f => (double)f["def"]["parryRate"]) * 100:0}% (실수 없는 정책 기준이라 사람보다 높다). 적 턴 중 공격이 아예 없는 턴이 {(1 - Avg(f => (double)f["def"]["atkTurnRate"])) * 100:0}%: 공격 주기가 2~3턴이라 방어 주사위를 아낄 턴이 많다.");
                if (R.CHARS[ch].relic == "kshield") o.Add("견습 기사 고유 유물 '기사의 방패': 매 턴 방어 3이 그냥 붙는다. 공격 2~3짜리 몹(박쥐·쥐떼·슬라임)의 피해는 주사위 없이 지워진다.");
                string sk = R.CHARS[ch].skill;
                o.Add($"스킬 '{R.SkillName(sk)}': 내 턴의 평균 {Avg(f => (double)f["def"]["skillRate"]) * 100:0}%에서 썼다." + (sk == "freeze" ? " 빙결은 적 턴 전체를 건너뛴다 (대기도 안 준다): 처치 3번마다 큰 한 방을 통째로 지운다." : sk == "heal" ? $" 적 턴 전에 체력 {R.MonkHeal} 회복: 처치 3번마다 층 안에서 회복한다 (순손실이 맞은 피해보다 작은 이유)." : ""));
                var zero = floors.Where(f => (double)f["p50"] <= 0).Select(f => f["floor"].ToString()).ToList();
                if (zero.Count > 0) o.Add($"절반 이상의 판에서 한 대도 안 맞고 끝나는 층: {string.Join(", ", zero)}층.");
                var zeroNet = floors.Where(f => (double)f["netP50"] <= 0 && (double)f["p50"] > 0).Select(f => f["floor"].ToString()).ToList();
                if (zeroNet.Count > 0) o.Add($"맞기는 하지만 절반 이상의 판에서 층 안 회복으로 전부 되돌리는 층(순손실 중앙값 0): {string.Join(", ", zeroNet)}층.");
                var healed = floors.GroupBy(f => (int)f["act"]).Select(g => { double d = g.Sum(f => (double)f["mean"]), nn = g.Sum(f => (double)f["netMean"]); return d < 1 ? null : $"{g.Key}막 {(d - nn) / d * 100:0}%"; }).Where(x => x != null).ToList();
                var rel = new Dictionary<string, double>(); foreach (var f in floors) if ((int)f["floor"] > 12) foreach (var kv in f["topRelics"].AsObject()) if (kv.Key != R.CHARS[ch].relic) { rel.TryGetValue(kv.Key, out double v); rel[kv.Key] = v + (double)kv.Value; }
                o.Add($"층 안 회복(유물·스킬)이 맞은 피해를 되돌리는 비율: {string.Join(" · ", healed)}. 이 빌드 가정(제안 3장 중 가중치 최고를 고름)에서 3막 이후 가장 자주 든 유물: {string.Join(", ", rel.OrderByDescending(k => k.Value).Take(6).Select(k => R.Relic(k.Key).name))}. 회복 유물이 쌓이면 '맞으면서 민다'가 체력 손해로 이어지지 않는다.");
                var sens = c["sensitivity"]?.AsArray();
                if (sens != null && sens.Count > 0)
                {
                    double lo = 0, hi = 0; foreach (var r in sens) { var arms = r["arms"].AsArray(); lo += (double)arms[arms.Count - 1]["dmg"]; hi += (double)arms[0]["dmg"]; }
                    if (hi > 0) o.Add($"맞는 피해는 플레이어가 얼마나 사리느냐에 크게 달렸다: 같은 판에서 정책의 체력 값 배수를 {(double)sens[0]["arms"][0]["hpWeight"]:0.#} → {(double)sens[0]["arms"][sens[0]["arms"].AsArray().Count - 1]["hpWeight"]:0.#} 로 올리면 맞은 피해가 {(1 - lo / hi) * 100:0}% 줄고 턴 수는 거의 같다 (2절 민감도 표). 방어에 주사위를 더 놓아도 처치가 늦어지지 않는다는 뜻 = 방어의 기회비용이 작다.");
                }
            }
            return o;
        }

        static void Brief(JsonObject root)
        {
            foreach (var kv in root["classes"].AsObject())
            {
                var fl = kv.Value["floors"]?.AsArray(); if (fl == null) continue;
                Console.WriteLine($"[{kv.Key}] 층별 평균 피해: " + string.Join(" ", fl.Select(f => ((string)f["kind"] == "normal" ? "" : (string)f["kind"] == "boss" ? "B" : "E") + ((double)f["mean"]).ToString("0.#", CultureInfo.InvariantCulture))));
            }
        }
    }
}
