// ev.json → report.md (한국어 표). 리포트는 JSON 에 든 값만 쓴다 (웹 페이지도 같은 JSON 을 읽으면 된다).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace DkEv
{
    public static class Report
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string N(JsonNode v, string f = "0.0") => v == null ? "-" : ((double)v).ToString(f, Inv);
        static string P(JsonNode v) => v == null ? "-" : ((double)v * 100).ToString("0", Inv) + "%";
        static string P(double v) => (v * 100).ToString("0", Inv) + "%";
        static double D(JsonNode v) => v == null ? 0 : (double)v;
        static string KindKo(string k) => k == "boss" ? "**보스**" : k == "elite" ? "*엘리트*" : "일반";
        static string Sg(double v, string f = "0.0") => (v >= 0 ? "+" : "") + v.ToString(f, Inv);
        static string MeasKo(JsonNode meta) => (string)meta["measure"] == "dmg" ? "맞은 피해" : "순손실";
        static string StatKo(string s) => s == "p50" ? "중앙값" : s == "p90" ? "상위 10%" : "평균";

        public static string Render(JsonObject root)
        {
            var sb = new StringBuilder(); var meta = root["meta"].AsObject();
            sb.AppendLine("# 주사위 기사 — 층별 피해 기댓값 리포트 (tools/ev)");
            sb.AppendLine();
            sb.AppendLine($"- 만든 때: {meta["date"]} · 규칙 코드 커밋: `{meta["commit"]}` · 표본 시드 {meta["seed"]}");
            sb.AppendLine($"- 가정(what-if, 게임 표에는 적용 안 됨): {(meta["overlay"].AsArray().Count == 0 ? "없음" : string.Join(" · ", meta["overlay"].AsArray().Select(x => "`" + x + "`")))}");
            sb.AppendLine($"- 플레이어 모델: {meta["policy"]}");
            sb.AppendLine($"- 목표({MeasKo(meta)} {StatKo((string)meta["stat"])}): 일반층 ≤ {meta["tNormal"]} · 엘리트층 ≤ {meta["tElite"]} · 보스층 ≤ {meta["tBoss"]}" + (meta["byAct"] is JsonNode bA ? " · 막별: " + bA.ToJsonString() : ""));
            sb.AppendLine("- 모든 층은 **체력이 가득 찬 채로** 들어간다고 보고 잰다. `맞은 피해` = 그 층에서 방어를 뚫고 들어온 양, `순손실` = 층 안 회복(유물·스킬)을 뺀 체력 감소 = 다음 층에 들고 가는 손해. 죽은 판의 순손실은 최대 체력.");
            sb.AppendLine();
            foreach (var kv in root["classes"].AsObject()) Class(sb, kv.Key, kv.Value.AsObject(), meta);
            return sb.ToString();
        }

        static void Class(StringBuilder sb, string ch, JsonObject c, JsonObject meta)
        {
            sb.AppendLine($"# {c["name"]} ({ch}) — 최대 체력 {c["hp"]} (표의 값 {c["tableHp"]})");
            sb.AppendLine();
            var floors = c["floors"]?.AsArray();
            if (floors != null)
            {
                // ── 막별 요약 ──
                sb.AppendLine("## 1. 막별 요약");
                sb.AppendLine();
                sb.AppendLine($"표본: 층마다 {floors[0]["n"]}판{(c["floorsFast"] != null && (bool)c["floorsFast"] ? " (--fast)" : "")}.");
                sb.AppendLine();
                sb.AppendLine($"값 = {MeasKo(meta)} {StatKo((string)meta["stat"])} (괄호 = 맞은 피해 평균).");
                sb.AppendLine();
                sb.AppendLine("| 막 | 일반층 평균 | 엘리트층 | 보스층 | 막 합계 | 일반층 중 최악 | 가득 찬 체력에서 죽는 층 |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
                foreach (var g in floors.GroupBy(f => (int)f["act"]))
                {
                    var nm = g.Where(f => (string)f["kind"] == "normal").ToList(); var el = g.FirstOrDefault(f => (string)f["kind"] == "elite"); var bo = g.FirstOrDefault(f => (string)f["kind"] == "boss");
                    var worst = nm.OrderByDescending(f => D(f["val"])).FirstOrDefault(); var deadly = g.Where(f => D(f["dead"]) > 0).Select(f => $"{f["floor"]}층 {P(f["dead"])}");
                    string VD(JsonNode f) => f == null ? "-" : $"{N(f["val"])} ({N(f["mean"])})";
                    sb.AppendLine($"| {g.Key}막 | {(nm.Count == 0 ? "-" : nm.Average(f => D(f["val"])).ToString("0.0", Inv) + " (" + nm.Average(f => D(f["mean"])).ToString("0.0", Inv) + ")")} | {VD(el)} | {VD(bo)} | {g.Sum(f => D(f["val"])).ToString("0.0", Inv)} ({g.Sum(f => D(f["mean"])).ToString("0.0", Inv)}) | {(worst == null ? "-" : worst["floor"] + "층 " + N(worst["val"]))} | {(deadly.Any() ? string.Join(", ", deadly) : "없음")} |");
                }
                sb.AppendLine();
                // ── 층별 ──
                sb.AppendLine("## 2. 층별 피해 기댓값");
                sb.AppendLine();
                sb.AppendLine($"빌드 = 주사위 수 [새긴 눈] + 고유 유물 말고 가진 유물 수. 목표와 견주는 값은 **{MeasKo(meta)}**: `P(≥목표)` = 그 층에서 {MeasKo(meta)}이 목표 이상일 확률. 주 피해원 = 그 층에서 맞은 피해 중 그 몹 몫.");
                sb.AppendLine();
                sb.AppendLine("| 층 | 종류 | 빌드 | 맞은 피해 평균 | 순손실 평균 | 순손실 중앙 | 상위10% | 최대 | 목표 | P(≥목표) | 턴 | 사망 | 주 피해원 |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
                foreach (var f in floors)
                {
                    var b = f["build"]; string build = $"{b["dice"]}개 [{string.Join("", b["faces"].AsArray().Select(x => x.ToString()))}] 유물 {b["relics"]}" + (D(b["dmgX"]) != 1 ? $" ×{N(b["dmgX"], "0.##")}" : "");
                    var top = f["mobs"].AsArray().Where(m => D(m["share"]) >= .12).Take(3).Select(m => $"{m["name"]} {P(m["share"])}");
                    string mark = D(f["val"]) > D(f["target"]) ? " ▲" : "";
                    sb.AppendLine($"| {f["floor"]} | {KindKo((string)f["kind"])} | {build} | {N(f["mean"])} | **{N(f["netMean"])}**{mark} | {N(f["netP50"], "0")} | {N(f["netP90"], "0")} | {f["netMax"]} | {f["target"]} | {P(f["pOver"])} | {N(f["turns"])} | {(D(f["dead"]) > 0 ? P(f["dead"]) : "-")} | {string.Join(", ", top)} |");
                }
                sb.AppendLine();
                sb.AppendLine($"▲ = {MeasKo(meta)} {StatKo((string)meta["stat"])}이 목표를 넘는 층. 표준오차는 ev.json `se`·`netSe`.");
                sb.AppendLine();
                var sens = c["sensitivity"]?.AsArray();
                if (sens != null && sens.Count > 0)
                {
                    sb.AppendLine("### 플레이어 성향에 따른 차이 (정책 민감도)");
                    sb.AppendLine();
                    sb.AppendLine("같은 층·같은 시드에서 정책의 체력 값 배수(`policy.hpWeight`)만 바꿨다. 1 = 맞더라도 빨리 미는 플레이(QA 봇 그대로), 클수록 체력을 아끼는 플레이. 칸 = 맞은 피해 / 순손실 / 턴.");
                    sb.AppendLine();
                    var ws = sens[0]["arms"].AsArray().Select(a => D(a["hpWeight"])).ToList();
                    sb.AppendLine("| 층 | " + string.Join(" | ", ws.Select(w => "hpWeight " + w.ToString("0.##", Inv) + (Math.Abs(w - D(meta["hpWeight"])) < 1e-9 ? " (기본)" : ""))) + " |");
                    sb.AppendLine("| --- | " + string.Join(" | ", ws.Select(_ => "---")) + " |");
                    foreach (var r in sens) sb.AppendLine($"| {r["floor"]} | " + string.Join(" | ", r["arms"].AsArray().Select(a => $"{N(a["dmg"])} / {N(a["net"])} / {N(a["turns"], "0")}턴")) + " |");
                    sb.AppendLine();
                }
                // ── 방어 ──
                sb.AppendLine("## 3. 방어 기댓값");
                sb.AppendLine();
                sb.AppendLine("`방어 여력` = 주사위를 전부 방어에 놓았을 때 (평균 / 최대, 리롤 없이, 기본 방어 포함). `실제 방어` = 정책이 실제로 적 턴에 들고 있던 방어(공격받은 턴 평균). `들어온 공격` = 공격받은 턴의 방어 전 공격 합.");
                sb.AppendLine();
                sb.AppendLine("| 층 | 방어 여력 평균/최대 | 실제 방어 | 들어온 공격 | 한 턴 최대 | 공격받는 턴 | 방어가 뚫린 턴 | 뚫릴 때 평균 | 퍼펙트 패링 | 남긴 방어 | 스킬 쓴 턴 |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
                foreach (var f in floors)
                {
                    var d = f["def"]; double lr = D(d["leakRate"]);
                    sb.AppendLine($"| {f["floor"]} | {N(d["expAllDef"])} / {d["maxDef"]} | {N(d["blockAtk"])} | {N(d["inc"])} | {d["maxInc"]} | {P(d["atkTurnRate"])} | {P(d["leakRate"])} | {(lr <= 0 ? "-" : (D(d["leakPerAtk"]) / lr).ToString("0.0", Inv))} | {P(d["parryRate"])} | {N(d["waste"])} | {P(d["skillRate"])} |");
                }
                sb.AppendLine();
                // ── 몹별 ──
                sb.AppendLine("## 4. 몹별: 처치까지 걸리는 턴 · 피해 몫");
                sb.AppendLine();
                sb.AppendLine("`1턴/2턴/3턴/4턴+` = 앞줄에 선 뒤 처치될 때까지 내 턴 수의 분포. `앞에 서기 전` = 관통·파편·유물로 뒷줄에서 죽은 비율. `못 잡음` = 자폭·도주·보스 처치로 정리된 비율. `층당 피해` = 그 몹이 나오는 층에서 한 판에 깎는 체력(평균), `막 피해 몫` = 그 막 전체 피해 중 몫.");
                sb.AppendLine();
                foreach (var g in floors.GroupBy(f => (int)f["act"]))
                {
                    sb.AppendLine($"### {g.Key}막");
                    sb.AppendLine();
                    sb.AppendLine("| 몹 | 공격/주기 | 체력 | 나오는 층 | 판당 마리 | 1턴 | 2턴 | 3턴 | 4턴+ | 평균 턴 | 앞에 서기 전 | 못 잡음 | 판당 공격 횟수 | 층당 피해 | 마리당 피해 | 막 피해 몫 |");
                    sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
                    double actLeak = g.Sum(f => f["mobs"].AsArray().Sum(m => D(m["leak"])) + D(f["otherLeak"]));
                    var rows = g.SelectMany(f => f["mobs"].AsArray().Select(m => (f, m))).GroupBy(x => (string)x.m["id"]).Select(mg =>
                    {
                        var l = mg.ToList(); double w = l.Sum(x => D(x.m["ttkN"])); double[] t = new double[4]; foreach (var x in l) for (int i = 0; i < 4; i++) t[i] += D(x.m["ttk"][i]) * D(x.m["ttkN"]);
                        double nsum = l.Sum(x => D(x.m["n"])), leak = l.Sum(x => D(x.m["leak"]));
                        return new { id = mg.Key, l, w, t, nsum, leak, first = l[0].m };
                    }).OrderByDescending(x => x.leak).ThenByDescending(x => x.nsum).ToList();
                    foreach (var x in rows.Take(18))
                    {
                        var fl = x.l.Select(y => (int)y.f["floor"]).ToList(); string fls = fl.Count >= 5 ? fl.Min() + "~" + fl.Max() : string.Join("·", fl);
                        double pre = x.nsum <= 0 ? 0 : x.l.Sum(y => D(y.m["pre"]) * D(y.m["n"])) / x.nsum, left = x.nsum <= 0 ? 0 : x.l.Sum(y => D(y.m["left"]) * D(y.m["n"])) / x.nsum;
                        double ttkMean = x.w <= 0 ? 0 : x.l.Sum(y => D(y.m["ttkMean"]) * D(y.m["ttkN"])) / x.w;
                        string T(int i) => x.w <= 0 ? "-" : P(x.t[i] / x.w);
                        sb.AppendLine($"| {x.first["name"]} | {((int)x.first["atk"] > 0 ? x.first["atk"] + " / " + x.first["every"] + "턴" : "-")} | {((int)x.first["hp"] > 0 ? x.first["hp"].ToString() : "-")} | {fls} | {(x.nsum / x.l.Count).ToString("0.0", Inv)} | {T(0)} | {T(1)} | {T(2)} | {T(3)} | {(x.w <= 0 ? "-" : ttkMean.ToString("0.00", Inv))} | {P(pre)} | {P(left)} | {(x.l.Sum(y => D(y.m["attacks"])) / x.l.Count).ToString("0.0", Inv)} | {(x.leak / x.l.Count).ToString("0.00", Inv)} | {(x.nsum <= 0 ? 0 : x.leak / x.nsum).ToString("0.00", Inv)} | {(actLeak <= 0 ? "-" : P(x.leak / actLeak))} |");
                    }
                    sb.AppendLine();
                }
                sb.AppendLine("공격/주기·체력은 그 막에서 처음 나오는 층 기준 (보스·엘리트는 자기 층). 층별 전체 표는 ev.json `floors[].mobs`.");
                sb.AppendLine();
            }
            var syn = c["synergy"]?.AsArray();
            if (syn != null)
            {
                sb.AppendLine("## 5. 시너지 (통제된 판)");
                sb.AppendLine();
                sb.AppendLine($"실제 배치 규칙으로 `A` 만 앞줄 가득 세운 판(배치 규칙이 막으면 그만큼만), `B` 만 세운 판, 둘 다 세운 판을 같은 빌드·같은 시드로 각각 {syn[0]["n"]}번 싸워 {MeasKo(meta)}을 비교한다 (증원 없음, 그 막 4번째 층의 수치·빌드). **시너지 Δ = 같이 − (A만 + B만)**: 0보다 크면 같이 나올 때 따로 나올 때의 합보다 더 아프다. ±는 표준오차.");
                sb.AppendLine();
                foreach (var a in syn)
                {
                    var pairs = a["pairs"].AsArray(); if (pairs.Count == 0) continue;
                    sb.AppendLine($"### {a["act"]}막 (기준 {a["refFloor"]}층)");
                    sb.AppendLine();
                    sb.AppendLine("| A (공격) | B (짝) | 같이 나오는 층 | A만 | B만 | 같이 | 시너지 Δ | 배율 | 턴 (A만→같이) |");
                    sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
                    foreach (var p in pairs.Take(14))
                    {
                        double dl = D(p["delta"]), se = D(p["se"]); string strong = dl > 2 * se && dl >= 1 ? "**" : "";
                        sb.AppendLine($"| {p["aName"]} ×{N(p["nA"], "0.#")} | {p["bName"]} ×{N(p["nB"], "0.#")} | {string.Join("·", p["floors"].AsArray().Select(x => x.ToString()))} | {N(p["dA"])} | {N(p["dB"])} | {N(p["dAB"])} | {strong}{Sg(dl)}{strong} ±{N(p["se"])} | {(D(p["ratio"]) <= 0 ? "-" : "×" + N(p["ratio"], "0.00"))} | {N(p["turnsA"])}→{N(p["turnsAB"])} |");
                    }
                    if (pairs.Count > 14) sb.AppendLine($"\n(아래 {pairs.Count - 14}쌍은 ev.json `synergy`)");
                    sb.AppendLine();
                }
            }
            var pl = c["placement"]?.AsObject();
            if (pl != null)
            {
                var arms = pl["arms"].AsArray().Select(x => (string)x).ToList();
                sb.AppendLine("## 6. 배치 규칙의 효과");
                sb.AppendLine();
                sb.AppendLine($"같은 층·같은 시드에서 표의 배치 규칙을 끈 판과 비교한다 (층마다 {pl["n"]}판, 값 = {MeasKo(meta)} 평균). `배치 규칙 없음` = place 규칙(선호 열·열당/판당 최대·3막 lateMax·쌍)과 once 를 모두 끔 → 가장 덜 찬 열에 무작위. `끼워 넣기 없음` = 예산 밖 몹(흑마법사·흑마녀)을 뺌. Δ = 실제 − 비교: 음수면 규칙이 피해를 줄이고 있다.");
                sb.AppendLine();
                sb.AppendLine("싸워서 잰 값:");
                sb.AppendLine();
                sb.AppendLine("| 막 | 실제 규칙 (층 평균) | " + string.Join(" | ", arms.Skip(1).Select(x => Analysis.ArmKo(x) + " | Δ")) + " |");
                sb.AppendLine("| --- | --- | " + string.Join(" | ", arms.Skip(1).Select(_ => "--- | ---")) + " |");
                foreach (var a in pl["acts"].AsArray())
                    sb.AppendLine($"| {a["act"]}막 | {N(a["real"], "0.00")} ±{N(a["realSe"], "0.00")} | " + string.Join(" | ", arms.Skip(1).Select(x => $"{N(a[x], "0.00")} | {Sg(D(a["real"]) - D(a[x]), "0.00")} ±{Math.Sqrt(Math.Pow(D(a["realSe"]), 2) + Math.Pow(D(a[x + "Se"]), 2)).ToString("0.00", Inv)}")) + " |");
                sb.AppendLine();
                sb.AppendLine($"싸움 없이 판만 본 값 (층마다 {pl["boards"]}판, 정밀): 플레이어가 아무것도 놓지 않을 때 적 턴 {pl["passiveTurns"]}번 동안 들어오는 공격 합 / 그중 한 턴 최대. 판 구성·배치·증원 순서만의 압박이다.");
                sb.AppendLine();
                sb.AppendLine("| 막 | 실제: 공격 합 / 한 턴 최대 | " + string.Join(" | ", arms.Skip(1).Select(x => Analysis.ArmKo(x) + " | Δ 합 / Δ 최대")) + " |");
                sb.AppendLine("| --- | --- | " + string.Join(" | ", arms.Skip(1).Select(_ => "--- | ---")) + " |");
                foreach (var a in pl["acts"].AsArray())
                    sb.AppendLine($"| {a["act"]}막 | {N(a["realPass"])} / {N(a["realPeak"])} | " + string.Join(" | ", arms.Skip(1).Select(x => $"{N(a[x + "Pass"])} / {N(a[x + "Peak"])} | {Sg(D(a["realPass"]) - D(a[x + "Pass"]))} ±{Math.Sqrt(Math.Pow(D(a["realPassSe"]), 2) + Math.Pow(D(a[x + "PassSe"]), 2)).ToString("0.0", Inv)} / {Sg(D(a["realPeak"]) - D(a[x + "Peak"]))} ±{Math.Sqrt(Math.Pow(D(a["realPeakSe"]), 2) + Math.Pow(D(a[x + "PeakSe"]), 2)).ToString("0.0", Inv)}")) + " |");
                sb.AppendLine();
                var pk = pl["floors"].AsArray().SelectMany(f => arms.Skip(1).Select(x => (f, x, d: D(f["realPeak"]) - D(f[x + "Peak"])))).Where(t => Math.Abs(t.d) >= 1).OrderBy(t => t.d).ToList();
                if (pk.Count > 0) { sb.AppendLine("한 턴 최대 공격이 1 이상 달라지는 층: " + string.Join(" · ", pk.Take(14).Select(t => $"{t.f["floor"]}층 {Analysis.ArmKo(t.x)} {Sg(t.d)} (실제 {N(t.f["realPeak"])})")) + "."); sb.AppendLine(); }
                var big = pl["floors"].AsArray().SelectMany(f => arms.Skip(1).Select(x => (f, x, d: D(f["real"]) - D(f[x]), se: Math.Sqrt(Math.Pow(D(f["realSe"]), 2) + Math.Pow(D(f[x + "Se"]), 2))))).Where(t => Math.Abs(t.d) >= 2 * t.se && Math.Abs(t.d) >= 1).OrderBy(t => t.d).ToList();
                if (big.Count > 0)
                {
                    sb.AppendLine("싸워서 잰 값의 차이가 뚜렷한 층 (|Δ| ≥ 1 이고 표준오차의 2배 이상):");
                    sb.AppendLine();
                    foreach (var t in big.Take(12)) sb.AppendLine($"- {t.f["floor"]}층 · {Analysis.ArmKo(t.x)}: 실제 {N(t.f["real"])} vs {N(t.f[t.x])} (Δ {Sg(t.d)})");
                    sb.AppendLine();
                }
                else { sb.AppendLine("싸워서 잰 값은 층 단위로 표준오차를 넘는 차이가 없다 (표본을 늘리면 더 잘 보인다)."); sb.AppendLine(); }
            }
            var bu = c["budget"]?.AsObject();
            if (bu != null) Budget(sb, bu, "## 7. 런 체력 예산", c);
            var sg = c["suggest"]?.AsObject();
            if (sg != null)
            {
                sb.AppendLine("## 8. 조정 제안 (적용 안 됨)");
                sb.AppendLine();
                var tg = sg["targets"];
                sb.AppendLine($"목표: {MeasKo(sg)} {StatKo((string)sg["stat"])} 기준 일반 {tg["normal"]} · 엘리트 {tg["elite"]} · 보스 {tg["boss"]} (허용 오차 ±{tg["tolerance"]}). 탐색 표본 층마다 {sg["n"]}판, 확인은 새 시드로 {sg["nValidate"]}판{(sg["baseFromFloors"] != null && (bool)sg["baseFromFloors"] ? " (수정 전 값은 2절의 층별 측정)" : "")}.");
                sb.AppendLine();
                if (sg["edits"].AsArray().Count == 0) sb.AppendLine("바꿀 값이 없다 (이미 목표 안이거나, 허용한 다이얼로는 못 맞춘다).");
                else
                {
                    sb.AppendLine("| 표 키 | 지금 | 제안 | 무엇 |");
                    sb.AppendLine("| --- | --- | --- | --- |");
                    foreach (var e in sg["edits"].AsArray()) sb.AppendLine($"| `{e["key"]}` | {N(e["from"], "0.###")} | **{N(e["to"], "0.###")}** | {e["note"]} |");
                    sb.AppendLine();
                    sb.AppendLine("적용하려면 (컨펌 뒤): `tools/ev/out/suggest.sh` 의 명령을 돌리거나 `python tools/bal.py lab tools/ev/out/suggest.json`.");
                }
                sb.AppendLine();
                sb.AppendLine("확인 (수정 전 → 수정 후):");
                sb.AppendLine();
                sb.AppendLine("| 층 | 종류 | 목표 | 수정 전 | 수정 후 | 수정 후 상위10% | 수정 후 사망 | 턴 (전→후) |");
                sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
                foreach (var f in sg["floors"].AsArray())
                {
                    double af = D(f["after"]), t = D(f["target"]); string ok = Math.Abs(af - t) <= D(tg["tolerance"]) ? "" : af > t ? " ▲" : " ▽";
                    sb.AppendLine($"| {f["floor"]} | {KindKo((string)f["kind"])} | {f["target"]} | {N(f["before"])} | **{N(f["after"])}**{ok} | {N(f["afterP90"], "0")} | {(D(f["afterDead"]) > 0 ? P(f["afterDead"]) : "-")} | {N(f["beforeTurns"])}→{N(f["afterTurns"])} |");
                }
                sb.AppendLine();
                sb.AppendLine("▲/▽ = 확인에서 목표보다 허용 오차 넘게 높다/낮다 (탐색 표본이 적으면 생긴다. 표본을 늘리거나 그 층 다이얼을 손으로 한 칸 더).");
                sb.AppendLine();
                if (sg["budgetAfter"] != null) Budget(sb, sg["budgetAfter"].AsObject(), "### 수정안을 넣었을 때 체력 예산", c);
            }
            var obs = c["observations"]?.AsArray();
            if (obs != null && obs.Count > 0)
            {
                sb.AppendLine("## 9. 체력 압박을 약하게 만드는 규칙 (관찰)");
                sb.AppendLine();
                foreach (var o in obs) sb.AppendLine("- " + o);
                sb.AppendLine();
            }
        }

        static void Budget(StringBuilder sb, JsonObject bu, string title, JsonObject c)
        {
            sb.AppendLine(title);
            sb.AppendLine();
            sb.AppendLine($"층별 순손실 표본을 뽑아 막을 2만 번 걸어 본 값. 최대 체력 {bu["hp"]}, 회복 1번 = {bu["heal"]} (최대 체력의 {P(bu["healPct"])}), 회복은 쉼터가 있는 층 뒤(막의 1·2·4·5층 뒤)에서 잃은 체력이 회복량의 {P(bu["healWaste"])} 이상일 때만 쓴다. `필요 회복` = 그 막을 {P(bu["surviveTarget"])} 이상 살아서 끝내는 데 필요한 가장 적은 회복 횟수.");
            sb.AppendLine();
            sb.AppendLine("| 막 | 막 합계 순손실 평균 | 중앙 | 상위10% | 회복 0번 생존 | 평균으로 체력 0이 되는 층 | **필요 회복** | 회복 1번 생존 | 2번 | 3번 | 회복 없이 층별 누적 사망 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var a in bu["acts"].AsArray())
            {
                var by = a["byHeals"].AsArray(); string S(int h) => h < by.Count ? P(by[h]["survive"]) : "-";
                int need = (int)a["healsNeeded"]; int z = (int)a["zeroFloorByMean"];
                sb.AppendLine($"| {a["act"]}막 | {N(a["sumMean"])} | {N(a["sumP50"], "0")} | {N(a["sumP90"], "0")} | {S(0)} | {(z == 0 ? "안 됨" : z + "층")} | **{(need < 0 ? "회복으로 못 채움 (최대 " + P(a["bestSurvive"]) + ")" : need + "번")}** | {S(1)} | {S(2)} | {S(3)} | {string.Join(" ", a["deadByFloorNoHeal"].AsArray().Select(x => P(x)))} |");
            }
            sb.AppendLine();
            var run = bu["run"].AsArray();
            sb.AppendLine("런 전체(1→30층) 생존율: 막마다 회복을 H번까지 쓸 때.");
            sb.AppendLine();
            sb.AppendLine("| 막 이동 회복 | H=0 | H=1 | H=2 | H=3 | H=4 | 죽는 막 (H=1) |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
            foreach (var g in run.GroupBy(r => D(r["actHeal"])))
            {
                var l = g.OrderBy(r => (int)r["heals"]).ToList(); string S(int h) => h < l.Count ? P(l[h]["survive"]) : "-";
                var d1 = l.Count > 1 ? l[1]["deadByAct"].AsArray() : null;
                sb.AppendLine($"| 최대 체력의 {P(g.Key)}{(g.Key == D(bu["actHeal"]) ? " (지금 표)" : " (가정)")} | {S(0)} | {S(1)} | {S(2)} | {S(3)} | {S(4)} | {(d1 == null ? "-" : string.Join(" ", d1.Select((x, i) => (i + 1) + "막 " + P(x))))} |");
            }
            sb.AppendLine();
        }
    }
}
