// 기댓값 밸런스 도구 설정 (tools/ev/ev-rules.json). 모든 가정은 그 파일 하나에 있다. 키 설명은 tools/ev/README.md
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    // 한 층(또는 층 범위)의 플레이어 빌드 가정
    public class ProfileRow
    {
        public int from, to;            // 층 (1부터, 양 끝 포함)
        public int bonusDice;           // 뼈 주사위 수 (막 이동 보상)
        public int[] faces = { 3, 3, 3 };   // 주사위별 새긴 눈 (모자라면 마지막 값 반복)
        public int relics;              // 고유 유물 말고 가진 유물 수 (게임의 제안 규칙으로 뽑는다)
        public string[] fixedRelics = new string[0];   // 꼭 넣을 유물 id
        public double dmgX = 1;         // 유물 화력 배수 (가정): 몹 체력을 이 값으로 나눈다
        public int blockAdd;            // 매 턴 덤 방어 (가정)
    }
    public class Dial { public bool use; public double min, max, step; }

    public class Cfg
    {
        public string path;
        public List<string> classes = new List<string> { "knight" };
        public int hp = 50, seed = 1;
        public List<string> overlay = new List<string>();   // "키=값" 줄 (LiveApply 형식), hp 포함
        public List<string> userOverlay = new List<string>();   // 사용자가 준 가정만 (리포트 표시용)
        // 표본
        public int nFloors = 40, nSynergy = 16, nPlacement = 16, nSuggest = 16, nValidate = 20, nSens = 16; public double fastScale = .4; public bool fast;
        // 목표
        public string stat = "mean", measure = "net"; public double tNormal = 10, tElite = 14, tBoss = 18, tol = 1.5; public double[][] tByAct; public bool budgetAll;   // 막별 목표 [막][일반, 엘리트, 보스] (없으면 위 셋)
        // 정책
        public int K = 6, keepCands = 6, rollBudget = 20, exhaustive = 200, maxTurns = 150; public bool allKeeps = false; public double margin = .3, startCharge = .5, turnCost = .8, hpWeight = 2; public List<int> sensFloors = new List<int> { 5, 10, 16, 22, 28 }; public List<double> sensW = new List<double> { 1, 3 }; public string relicPick = "best";
        public Dictionary<string, List<ProfileRow>> profiles = new Dictionary<string, List<ProfileRow>>();
        // 체력 예산
        public double healPct = .4, healWaste = .75, surviveTarget = .9; public string actHeal = "table"; public int budgetRuns = 20000, maxHeals = 4;
        // 시너지
        public int attackersPerSupport = 3, maxPairsPerAct = 14, countA = 0, countB = 1; public List<string> supports = new List<string>(); public List<string[]> pairs = new List<string[]>();
        // 배치
        public List<string> arms = new List<string> { "noRules", "noInject" }; public int passiveBoards = 400, passiveTurns = 8;
        // 제안
        public bool perFloor = true; public int maxEvals = 3;
        public Dial dAtk = new Dial { use = true, min = .4, max = 3, step = .05 }, dBoss = new Dial { use = true, min = .3, max = 2.5, step = 1 }, dBudget = new Dial { use = true, min = .6, max = 1.8, step = 1 }, dHp = new Dial { use = false, min = .6, max = 1.6, step = .05 };

        public int N(int n) => fast ? Math.Max(8, (int)Math.Round(n * fastScale)) : n;
        public double Target(int stage) { int a = Math.Min(R.Act(stage), 4); var t = tByAct != null && a < tByAct.Length ? tByAct[a] : new[] { tNormal, tElite, tBoss }; return R.ActEnd(stage) ? t[2] : R.EliteFloor(stage) ? t[1] : t[0]; }
        public static string Kind(int stage) => R.ActEnd(stage) ? "boss" : R.EliteFloor(stage) ? "elite" : "normal";
        public static string KindKo(int stage) => R.ActEnd(stage) ? "보스" : R.EliteFloor(stage) ? "엘리트" : "일반";

        public ProfileRow Profile(string ch, int floor1)
        {
            if (!profiles.TryGetValue(ch, out var rows)) rows = profiles["default"];
            ProfileRow best = null; foreach (var r in rows) if (floor1 >= r.from && floor1 <= r.to) best = r;
            return best ?? rows.OrderBy(r => Math.Min(Math.Abs(r.from - floor1), Math.Abs(r.to - floor1))).First();
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string V(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Array: return string.Join(",", e.EnumerateArray().Select(V));
                case JsonValueKind.True: return "1";
                case JsonValueKind.False: return "0";
                case JsonValueKind.Null: return "";
                case JsonValueKind.Number: return e.GetDouble().ToString("0.######", Inv);
                default: return e.GetString();
            }
        }
        // "char.*.hp" → 모든 캐릭터, "mon.*.x" → 모든 몬스터로 펼친다
        public static IEnumerable<string> Expand(string key, string val)
        {
            var p = key.Split('.');
            if (p.Length == 3 && p[1] == "*" && (p[0] == "char" || p[0] == "chars")) { foreach (var c in R.CHARS.Keys) yield return "char." + c + "." + p[2] + "=" + val; yield break; }
            if (p.Length == 3 && p[1] == "*" && p[0] == "mon") { foreach (var c in R.MON.Keys) yield return "mon." + c + "." + p[2] + "=" + val; yield break; }
            if (p.Length == 3 && p[0] == "chars") { yield return "char." + p[1] + "." + p[2] + "=" + val; yield break; }
            yield return key + "=" + val;
        }

        public static Cfg Load(string path)
        {
            var c = new Cfg { path = path };
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            bool Has(JsonElement o, string k, out JsonElement v) => o.TryGetProperty(k, out v);
            int I(JsonElement o, string k, int d) => Has(o, k, out var v) && v.ValueKind == JsonValueKind.Number ? (int)Math.Round(v.GetDouble()) : d;
            double D(JsonElement o, string k, double d) => Has(o, k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : d;
            bool B(JsonElement o, string k, bool d) => Has(o, k, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) ? v.GetBoolean() : d;
            string S(JsonElement o, string k, string d) => Has(o, k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : V(v)) : d;
            List<string> SL(JsonElement o, string k) => Has(o, k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString()).ToList() : new List<string>();

            if (Has(root, "classes", out var cl)) c.classes = cl.EnumerateArray().Select(x => x.GetString()).ToList();
            c.hp = I(root, "hp", c.hp); c.seed = I(root, "seed", c.seed);
            if (Has(root, "overlay", out var ov) && ov.ValueKind == JsonValueKind.Object) foreach (var p in ov.EnumerateObject()) if (!p.Name.StartsWith("_")) c.userOverlay.AddRange(Expand(p.Name, V(p.Value)));
            if (Has(root, "samples", out var sm)) { c.nFloors = I(sm, "floors", c.nFloors); c.nSynergy = I(sm, "synergy", c.nSynergy); c.nPlacement = I(sm, "placement", c.nPlacement); c.nSuggest = I(sm, "suggest", c.nSuggest); c.nValidate = I(sm, "validate", c.nValidate); c.nSens = I(sm, "sensitivity", c.nSens); c.fastScale = D(sm, "fastScale", c.fastScale); }
            if (Has(root, "targets", out var tg)) { c.stat = S(tg, "stat", c.stat); c.measure = S(tg, "measure", c.measure); c.tNormal = D(tg, "normal", c.tNormal); c.tElite = D(tg, "elite", c.tElite); c.tBoss = D(tg, "boss", c.tBoss); c.tol = D(tg, "tolerance", c.tol); if (tg.TryGetProperty("byAct", out var ba) && ba.ValueKind == JsonValueKind.Array) c.tByAct = ba.EnumerateArray().Select(r => new[] { r.GetProperty("normal").GetDouble(), r.GetProperty("elite").GetDouble(), r.GetProperty("boss").GetDouble() }).ToArray(); }
            if (Has(root, "policy", out var po))
            {
                c.K = I(po, "K", c.K); c.keepCands = I(po, "keepCands", c.keepCands); c.rollBudget = I(po, "rollBudget", c.rollBudget); c.exhaustive = I(po, "exhaustive", c.exhaustive); c.allKeeps = B(po, "allKeeps", c.allKeeps);
                c.margin = D(po, "margin", c.margin); c.startCharge = D(po, "startCharge", c.startCharge); c.relicPick = S(po, "relicPick", c.relicPick); c.maxTurns = I(po, "maxTurns", c.maxTurns); c.turnCost = D(po, "turnCost", c.turnCost); c.hpWeight = D(po, "hpWeight", c.hpWeight);
                if (Has(po, "sensitivity", out var se)) { if (Has(se, "floors", out var sf)) c.sensFloors = sf.EnumerateArray().Select(x => x.GetInt32()).ToList(); if (Has(se, "hpWeights", out var sw)) c.sensW = sw.EnumerateArray().Select(x => x.GetDouble()).ToList(); }
            }
            if (Has(root, "profiles", out var pr)) foreach (var p in pr.EnumerateObject())
                {
                    if (p.Name.StartsWith("_")) continue; var rows = new List<ProfileRow>();
                    foreach (var e in p.Value.EnumerateArray())
                    {
                        var r = new ProfileRow(); string fl = S(e, "floors", "1-30"); var ab = fl.Split('-'); r.from = int.Parse(ab[0]); r.to = int.Parse(ab[ab.Length - 1]);
                        r.bonusDice = I(e, "bonusDice", 0); r.relics = I(e, "relics", 0); r.dmgX = D(e, "dmgX", 1); r.blockAdd = I(e, "blockAdd", 0);
                        if (Has(e, "faces", out var fc)) r.faces = fc.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                        r.fixedRelics = SL(e, "fixedRelics").ToArray(); rows.Add(r);
                    }
                    c.profiles[p.Name] = rows;
                }
            if (!c.profiles.ContainsKey("default")) throw new Exception("ev-rules.json: profiles.default 가 없다");
            if (Has(root, "budget", out var bu)) { c.healPct = D(bu, "healPct", c.healPct); c.healWaste = D(bu, "healWaste", c.healWaste); c.surviveTarget = D(bu, "surviveTarget", c.surviveTarget); c.actHeal = S(bu, "actHeal", c.actHeal); c.budgetRuns = I(bu, "runs", c.budgetRuns); c.maxHeals = I(bu, "maxHeals", c.maxHeals); }
            if (Has(root, "synergy", out var sy))
            {
                c.attackersPerSupport = I(sy, "attackersPerSupport", c.attackersPerSupport); c.maxPairsPerAct = I(sy, "maxPairsPerAct", c.maxPairsPerAct); c.countA = I(sy, "countA", c.countA); c.countB = I(sy, "countB", c.countB);
                c.supports = SL(sy, "supports"); if (Has(sy, "pairs", out var pp) && pp.ValueKind == JsonValueKind.Array) c.pairs = pp.EnumerateArray().Select(x => x.EnumerateArray().Select(y => y.GetString()).ToArray()).ToList();
            }
            if (Has(root, "placement", out var pl)) { var a = SL(pl, "arms"); if (a.Count > 0) c.arms = a; c.passiveBoards = I(pl, "passiveBoards", c.passiveBoards); c.passiveTurns = I(pl, "passiveTurns", c.passiveTurns); }
            if (Has(root, "suggest", out var sg))
            {
                c.perFloor = B(sg, "perFloor", c.perFloor); c.budgetAll = B(sg, "budgetAll", c.budgetAll); c.maxEvals = I(sg, "maxEvals", c.maxEvals);
                if (Has(sg, "dials", out var dl))
                {
                    void Rd(string k, Dial d) { if (!Has(dl, k, out var e)) return; d.use = B(e, "use", d.use); d.min = D(e, "min", d.min); d.max = D(e, "max", d.max); d.step = D(e, "step", d.step); }
                    Rd("atk", c.dAtk); Rd("bossAtk", c.dBoss); Rd("budget", c.dBudget); Rd("hp", c.dHp);
                }
            }
            return c;
        }

        // 명령줄 덮어쓰기 뒤에 부른다: hp + 사용자 가정 → LiveApply 줄
        public void Finish()
        {
            overlay = new List<string>();
            if (hp > 0) foreach (var id in R.CHARS.Keys) overlay.Add("char." + id + ".hp=" + hp);
            overlay.AddRange(userOverlay);
        }
        public static void Apply(IEnumerable<string> lines)
        {
            var bad = new List<string>(); R.LiveApply(string.Join("\n", lines), bad);
            if (bad.Count > 0) throw new Exception("모르는 표 키 (balance.json 경로, LiveApply 형식): " + string.Join(", ", bad));
        }
    }
}
