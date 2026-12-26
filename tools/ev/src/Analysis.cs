// 측정 묶음: 층별 피해(1·2·5번) · 시너지(3번) · 배치 효과(4번) · 체력 예산(6번). 결과는 JSON 노드로 만들어 ev.json 에 넣고, 리포트는 그 JSON 만 보고 그린다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    public static class St
    {
        public static double Mean(IList<int> a) => a.Count == 0 ? 0 : a.Average();
        public static double Sd(IList<int> a) { if (a.Count < 2) return 0; double m = a.Average(); return Math.Sqrt(a.Sum(x => (x - m) * (x - m)) / (a.Count - 1)); }
        public static double Se(IList<int> a) => a.Count < 2 ? 0 : Sd(a) / Math.Sqrt(a.Count);
        public static double Pct(IList<int> a, double p) { if (a.Count == 0) return 0; var s = a.OrderBy(x => x).ToList(); double k = p * (s.Count - 1); int i = (int)Math.Floor(k); return i + 1 < s.Count ? s[i] + (k - i) * (s[i + 1] - s[i]) : s[i]; }
        public static double Of(IList<int> a, string stat) => stat == "p50" ? Pct(a, .5) : stat == "p90" ? Pct(a, .9) : Mean(a);
        public static double R1(double v) => Math.Round(v, 1);
        public static double R2(double v) => Math.Round(v, 2);
        public static double R3(double v) => Math.Round(v, 3);
    }

    public static class Analysis
    {
        public static string Name(string t) => R.MON.TryGetValue(t, out var d) ? d.name : t == "(반동)" ? "넘친 피해 반동" : t;
        public static bool Normal(int s) => !R.ActEnd(s) && !R.EliteFloor(s);
        /// 목표와 견주는 값의 표본: 순손실(net, 기본) 또는 맞은 피해(dmg)
        public static List<int> Meas(Cfg cfg, FloorAgg A) => cfg.measure == "dmg" ? A.dmg : A.net;
        public static double Val(Cfg cfg, FloorAgg A) => St.Of(Meas(cfg, A), cfg.stat);
        static void SortByIdx(FloorAgg A)
        {
            var ord = Enumerable.Range(0, A.idx.Count).OrderBy(i => A.idx[i]).ToArray();
            A.dmg = ord.Select(i => A.dmg[i]).ToList(); A.net = ord.Select(i => A.net[i]).ToList(); A.turns = ord.Select(i => A.turns[i]).ToList(); A.idx = ord.Select(i => A.idx[i]).ToList();
        }
        static JsonArray Arr(IEnumerable<int> a) { var j = new JsonArray(); foreach (var x in a) j.Add(x); return j; }
        static JsonArray ArrD(IEnumerable<double> a) { var j = new JsonArray(); foreach (var x in a) j.Add(x); return j; }
        static JsonArray ArrS(IEnumerable<string> a) { var j = new JsonArray(); foreach (var x in a) j.Add(x); return j; }

        // ───────── 1·2·5: 층별 ─────────
        public static JsonObject FloorNode(Cfg cfg, string ch, int s, FloorAgg A)
        {
            SortByIdx(A); int n = A.dmg.Count; double tgt = cfg.Target(s); var p = cfg.Profile(ch, s + 1); var ms = Meas(cfg, A);
            int dice = R.CHARS[ch].dice + p.bonusDice; int flat = (R.CHARS[ch].relic == "kshield" ? 3 : 0) + p.blockAdd;
            int maxDef = flat, sumF = 0; for (int i = 0; i < dice; i++) { int f = p.faces[Math.Min(i, p.faces.Length - 1)]; maxDef += f; sumF += f; }
            var o = new JsonObject
            {
                ["floor"] = s + 1, ["act"] = R.Act(s) + 1, ["kind"] = Cfg.Kind(s), ["boss"] = R.STAGES[s].boss, ["target"] = tgt, ["n"] = n,
                ["mean"] = St.R2(St.Mean(A.dmg)), ["se"] = St.R2(St.Se(A.dmg)), ["p50"] = St.R1(St.Pct(A.dmg, .5)), ["p90"] = St.R1(St.Pct(A.dmg, .9)), ["max"] = n > 0 ? A.dmg.Max() : 0,
                ["netMean"] = St.R2(St.Mean(A.net)), ["netSe"] = St.R2(St.Se(A.net)), ["netP50"] = St.R1(St.Pct(A.net, .5)), ["netP90"] = St.R1(St.Pct(A.net, .9)), ["netMax"] = n > 0 ? A.net.Max() : 0,
                ["val"] = St.R2(St.Of(ms, cfg.stat)), ["pOver"] = St.R3(n == 0 ? 0 : ms.Count(x => x >= tgt) / (double)n), ["turns"] = St.R1(St.Mean(A.turns)),
                ["dead"] = St.R3(n == 0 ? 0 : A.dead / (double)n), ["stall"] = St.R3(n == 0 ? 0 : A.stall / (double)n),
                ["build"] = new JsonObject { ["dice"] = dice, ["faces"] = Arr(Enumerable.Range(0, dice).Select(i => p.faces[Math.Min(i, p.faces.Length - 1)])), ["relics"] = p.relics, ["dmgX"] = p.dmgX, ["blockAdd"] = p.blockAdd },
                ["def"] = new JsonObject
                {
                    ["maxDef"] = maxDef, ["expAllDef"] = St.R1(flat + (sumF + dice) / 2.0),
                    ["block"] = St.R2(A.pTurns == 0 ? 0 : A.blockSum / (double)A.pTurns), ["blockAtk"] = St.R2(A.atkTurns == 0 ? 0 : A.blockAtkSum / (double)A.atkTurns),
                    ["inc"] = St.R2(A.atkTurns == 0 ? 0 : A.incSum / (double)A.atkTurns), ["maxInc"] = A.maxInc, ["atkTurnRate"] = St.R3(A.eTurns == 0 ? 0 : A.atkTurns / (double)A.eTurns),
                    ["leakRate"] = St.R3(A.atkTurns == 0 ? 0 : A.leakTurns / (double)A.atkTurns), ["parryRate"] = St.R3(A.atkTurns == 0 ? 0 : A.parry / (double)A.atkTurns),
                    ["leakPerAtk"] = St.R2(A.atkTurns == 0 ? 0 : A.leakSum / (double)A.atkTurns), ["waste"] = St.R2(A.atkTurns == 0 ? 0 : A.wasteSum / (double)A.atkTurns),
                    ["skillRate"] = St.R3(A.pTurns == 0 ? 0 : A.skillTurns / (double)A.pTurns), ["incPerTurn"] = St.R2(A.eTurns == 0 ? 0 : A.incSum / (double)A.eTurns)
                },
                ["net"] = Arr(A.net), ["dmg"] = Arr(A.dmg)
            };
            double tot = A.mobs.Values.Sum(m => m.leak) + A.otherLeak; var mobs = new JsonArray();
            foreach (var kv in A.mobs.OrderByDescending(k => k.Value.leak).ThenByDescending(k => k.Value.n))
            {
                var m = kv.Value; bool real = R.MON.ContainsKey(kv.Key); var mk = real ? R.Mk(kv.Key, s, null) : null; int kf = m.ttk.Sum();
                mobs.Add(new JsonObject
                {
                    ["id"] = kv.Key, ["name"] = Name(kv.Key), ["atk"] = mk?.atk ?? 0, ["every"] = mk?.every ?? 0, ["hp"] = mk?.hp ?? 0,
                    ["n"] = St.R2(m.n / (double)Math.Max(1, n)), ["killed"] = St.R3(m.n == 0 ? 0 : m.killed / (double)m.n), ["pre"] = St.R3(m.n == 0 ? 0 : m.pre / (double)m.n), ["left"] = St.R3(m.n == 0 ? 0 : m.left / (double)m.n),
                    ["ttk"] = ArrD(m.ttk.Select(x => St.R3(kf == 0 ? 0 : x / (double)kf))), ["ttkMean"] = St.R2(kf == 0 ? 0 : m.ttkSum / (double)kf), ["ttkN"] = kf,
                    ["attacks"] = St.R2(m.attacks / (double)Math.Max(1, n)), ["raw"] = St.R2(m.raw / (double)Math.Max(1, n)), ["leak"] = St.R2(m.leak / Math.Max(1, n)), ["share"] = St.R3(tot <= 0 ? 0 : m.leak / tot),
                    ["leakEach"] = St.R2(m.n == 0 ? 0 : m.leak / m.n)
                });
            }
            o["mobs"] = mobs; o["otherLeak"] = St.R2(A.otherLeak / Math.Max(1, n));
            var rel = new JsonObject(); foreach (var kv in A.relicSeen.OrderByDescending(k => k.Value).Take(8)) rel[kv.Key] = St.R2(kv.Value / (double)Math.Max(1, n)); o["topRelics"] = rel;
            return o;
        }

        public static JsonArray Floors(Cfg cfg, string ch, List<int> stages, int n)
        {
            var units = stages.Select(s => new Unit { id = "f|" + s, ch = ch, stage = s, t0 = 0, n = n }).ToList();
            var res = Jobs.Run(cfg, units, ch + " 층별 피해");
            var arr = new JsonArray(); foreach (int s in stages) arr.Add(FloorNode(cfg, ch, s, res["f|" + s])); return arr;
        }

        // 정책 민감도: 같은 층·같은 시드에서 체력 값 배수(hpWeight)만 바꿔 본다. 숫자가 플레이어 성향에 얼마나 달렸는지 보여 준다
        public static JsonArray Sensitivity(Cfg cfg, string ch, JsonArray floors, int n)
        {
            var units = new List<Unit>(); var ws = cfg.sensW.Where(w => Math.Abs(w - cfg.hpWeight) > 1e-9).ToList(); var fl = cfg.sensFloors.Where(f => f >= 1 && f <= R.STAGES.Length).ToList();
            foreach (int f in fl) foreach (double w in ws) units.Add(new Unit { id = $"w|{f}|{w}", ch = ch, stage = f - 1, n = n, hpW = w });
            var res = Jobs.Run(cfg, units, ch + " 정책 민감도"); var o = new JsonArray();
            foreach (int f in fl)
            {
                var row = new JsonObject { ["floor"] = f, ["kind"] = Cfg.Kind(f - 1) }; var arms = new JsonArray();
                var basef = floors?.FirstOrDefault(x => (int)x["floor"] == f);
                if (basef != null) { int k = Math.Min(n, basef["dmg"].AsArray().Count); arms.Add(new JsonObject { ["hpWeight"] = cfg.hpWeight, ["base"] = true, ["n"] = k, ["dmg"] = St.R2(basef["dmg"].AsArray().Take(k).Average(x => (double)(int)x)), ["net"] = St.R2(basef["net"].AsArray().Take(k).Average(x => (double)(int)x)), ["turns"] = basef["turns"].DeepClone() }); }
                foreach (double w in ws) { var r = res[$"w|{f}|{w}"]; arms.Add(new JsonObject { ["hpWeight"] = w, ["base"] = false, ["n"] = r.dmg.Count, ["dmg"] = St.R2(St.Mean(r.dmg)), ["net"] = St.R2(St.Mean(r.net)), ["turns"] = St.R1(St.Mean(r.turns)), ["dead"] = St.R3(r.dead / (double)Math.Max(1, r.dmg.Count)) }); }
                var sorted = new JsonArray(); foreach (var a in arms.OrderBy(a => (double)a["hpWeight"]).ToList()) { arms.Remove(a); sorted.Add(a); }
                row["arms"] = sorted; o.Add(row);
            }
            return o;
        }

        // ───────── 6: 체력 예산 ─────────
        // 층별 순손실 표본(가득 찬 체력에서 잰 것)을 뽑아 한 막·한 런을 2만 번 걸어 본다
        public static JsonObject Budget(Cfg cfg, string ch, JsonArray floors, double? actHealOverride = null)
        {
            var net = new int[R.STAGES.Length][]; foreach (var f in floors) { int fl = (int)f["floor"]; net[fl - 1] = f["net"].AsArray().Select(x => (int)x).ToArray(); }
            if (net.Any(a => a == null || a.Length == 0)) return null;
            int max = R.CHARS[ch].hp; int heal = (int)Math.Round(max * cfg.healPct);
            double actHeal = actHealOverride ?? (cfg.actHeal == "table" ? R.ActHeal : double.Parse(cfg.actHeal, System.Globalization.CultureInfo.InvariantCulture));
            var rng = new Random(cfg.seed * 7919 + 13); int runs = cfg.budgetRuns;
            var o = new JsonObject { ["hp"] = max, ["heal"] = heal, ["healPct"] = cfg.healPct, ["healWaste"] = cfg.healWaste, ["surviveTarget"] = cfg.surviveTarget, ["actHeal"] = actHeal };
            // 한 막: 가득 찬 체력으로 시작, 회복 H번까지 (쉼터 층 뒤, 잃은 체력이 회복량×healWaste 이상일 때)
            (double surv, double used, double endHp, double[] deadBy) Act(int a, int H, Func<int> startHp)
            {
                int ok = 0; long usedS = 0, endS = 0; var deadBy = new double[6];
                for (int r = 0; r < runs; r++)
                {
                    int hp = startHp(), used = 0; bool dead = false;
                    for (int f = 0; f < 6; f++)
                    {
                        var smp = net[a * 6 + f]; hp -= smp[rng.Next(smp.Length)];
                        if (hp <= 0) { dead = true; for (int k = f; k < 6; k++) deadBy[k]++; break; }
                        if (R.ShopFloor(a * 6 + f) && used < H && max - hp >= heal * cfg.healWaste) { hp = Math.Min(max, hp + heal); used++; }
                    }
                    if (!dead) { ok++; endS += hp; }
                    usedS += used;
                }
                return (ok / (double)runs, usedS / (double)runs, ok == 0 ? 0 : endS / (double)ok, deadBy.Select(x => x / runs).ToArray());
            }
            var acts = new JsonArray();
            for (int a = 0; a < R.STAGES.Length / 6; a++)
            {
                double sum = 0; var cum = new List<double>(); int zeroAt = 0; for (int f = 0; f < 6; f++) { sum += net[a * 6 + f].Average(); cum.Add(St.R1(sum)); if (zeroAt == 0 && sum >= max) zeroAt = a * 6 + f + 1; }
                var tot = new int[4000]; for (int i = 0; i < tot.Length; i++) for (int f = 0; f < 6; f++) { var smp = net[a * 6 + f]; tot[i] += smp[rng.Next(smp.Length)]; }
                var by = new JsonArray(); int need = -1; double[] dead0 = null; double best = 0;
                for (int H = 0; H <= cfg.maxHeals; H++)
                {
                    var r = Act(a, H, () => max); if (H == 0) dead0 = r.deadBy;
                    by.Add(new JsonObject { ["heals"] = H, ["survive"] = St.R3(r.surv), ["used"] = St.R2(r.used), ["endHp"] = St.R1(r.endHp) });
                    if (need < 0 && r.surv >= cfg.surviveTarget) need = H; best = Math.Max(best, r.surv);
                }
                acts.Add(new JsonObject
                {
                    ["act"] = a + 1, ["sumMean"] = St.R1(sum), ["sumP50"] = St.R1(St.Pct(tot, .5)), ["sumP90"] = St.R1(St.Pct(tot, .9)), ["cumMean"] = ArrD(cum), ["zeroFloorByMean"] = zeroAt,
                    ["healsByMean"] = (int)Math.Ceiling(Math.Max(0, sum - (max - 1)) / Math.Max(1, heal)), ["healsNeeded"] = need, ["bestSurvive"] = St.R3(best), ["deadByFloorNoHeal"] = ArrD(dead0.Select(St.R3)), ["byHeals"] = by
                });
            }
            o["acts"] = acts;
            // 런 전체: 막마다 회복 H번, 막 이동 회복 = actHeal (표 값) 과 0 (가정) 둘 다
            var run = new JsonArray();
            foreach (double ah in new[] { actHeal, 0.0 }.Distinct())
                for (int H = 0; H <= cfg.maxHeals; H++)
                {
                    int ok = 0; var deadAct = new int[R.STAGES.Length / 6];
                    for (int r = 0; r < runs / 4; r++)
                    {
                        int hp = max; bool dead = false;
                        for (int a = 0; a < R.STAGES.Length / 6 && !dead; a++)
                        {
                            int used = 0;
                            for (int f = 0; f < 6; f++)
                            {
                                var smp = net[a * 6 + f]; hp -= smp[rng.Next(smp.Length)];
                                if (hp <= 0) { dead = true; deadAct[a]++; break; }
                                if (R.ShopFloor(a * 6 + f) && used < H && max - hp >= heal * cfg.healWaste) { hp = Math.Min(max, hp + heal); used++; }
                            }
                            if (!dead) hp = Math.Min(max, hp + (int)Math.Round(max * ah));
                        }
                        if (!dead) ok++;
                    }
                    run.Add(new JsonObject { ["actHeal"] = ah, ["heals"] = H, ["survive"] = St.R3(ok / (double)(runs / 4)), ["deadByAct"] = ArrD(deadAct.Select(x => St.R3(x / (double)(runs / 4)))) });
                }
            o["run"] = run;
            return o;
        }

        // ───────── 3: 시너지 (통제된 판) ─────────
        static readonly HashSet<string> GimIds = new HashSet<string> { "clockwright", "watcher", "breaker", "oddeye", "mirror", "bulwark" };
        public static bool Support(Cfg cfg, string t)
        {
            if (cfg.supports.Count > 0) return cfg.supports.Contains(t);
            var T = R.MON[t]; if (T.boss || T.elite || T.kguard) return false;
            return T.drum > 0 || T.banner || T.heal > 0 || T.hex || T.bind || T.lockDef || T.taunt || T.guard > 0 || T.ranged || T.silence || T.portal || T.jinx != null || T.summon != null || GimIds.Contains(t);
        }
        static List<string> PoolOf(int s)
        {
            var l = R.STAGES[s].pool.Distinct().ToList();
            foreach (var d in R.INJECT) if (d.mobs != null && R.InjectCount(d, s) > 0) foreach (var t in d.mobs) if (!l.Contains(t)) l.Add(t);
            return l;
        }
        public static JsonArray Synergy(Cfg cfg, string ch, int n, JsonArray floors)
        {
            var units = new List<Unit>(); var plan = new List<(int a, int s, string A, string B, List<int> fl, int nA, int nB)>();
            for (int a = 0; a < R.STAGES.Length / 6; a++)
            {
                int s = a * 6 + 3; var pools = Enumerable.Range(a * 6, 6).ToDictionary(x => x, PoolOf); var all = pools.Values.SelectMany(x => x).Distinct().Where(t => !R.MON[t].boss && !R.MON[t].elite).ToList();
                // 공격 쪽 후보의 순위: 층별 측정이 있으면 그 막에서 실제로 깎은 체력, 없으면 공격/주기
                var leakOf = new Dictionary<string, double>();
                if (floors != null) foreach (var f in floors) if ((int)f["act"] == a + 1) foreach (var m in f["mobs"].AsArray()) { string id = (string)m["id"]; leakOf.TryGetValue(id, out double v); leakOf[id] = v + (double)m["leak"]; }
                double Threat(string t) { var m = R.Mk(t, s, null); if (m.atk <= 0) return 0; double b = (double)m.atk / Math.Max(1, m.every); return leakOf.Count > 0 ? .01 * b + (leakOf.TryGetValue(t, out double v) ? v : 0) : b; }
                var G = R.STAGES[s]; int lanes = G.wide > 0 ? Math.Min(G.cols, G.wide) : G.cols;
                List<int> Co(string x, string y) => pools.Where(kv => kv.Value.Contains(x) && kv.Value.Contains(y)).Select(kv => kv.Key + 1).ToList();
                var cand = new List<(double sc, string A, string B, List<int> fl)>();
                foreach (var B in all.Where(t => Support(cfg, t)))
                {
                    var As = all.Where(t => t != B && Threat(t) > 0).Select(t => (t, fl: Co(t, B))).Where(x => x.fl.Count > 0).OrderByDescending(x => Threat(x.t) * x.fl.Count).Take(cfg.attackersPerSupport);
                    foreach (var x in As) if (!cand.Any(c => c.A == B && c.B == x.t)) cand.Add((Threat(x.t) * x.fl.Count, x.t, B, x.fl));
                }
                var pick = cand.OrderByDescending(c => c.sc).Take(cfg.maxPairsPerAct).ToList();
                foreach (var fp in cfg.pairs) if (fp.Length == 2 && all.Contains(fp[0]) && all.Contains(fp[1]) && !pick.Any(c => c.A == fp[0] && c.B == fp[1])) pick.Add((0, fp[0], fp[1], Co(fp[0], fp[1])));
                foreach (var c in pick)
                {
                    int nB = Math.Max(cfg.countB, R.Place(c.B).pair ? 2 : 1), nA = cfg.countA > 0 ? cfg.countA : Math.Max(1, lanes - (R.Place(c.B).alone ? nB : 0));   // 빈 열에만 서는 짝(흑마법 계열)은 설 열을 남긴다
                    plan.Add((a, s, c.A, c.B, c.fl, nA, nB));
                    void U(string id, params string[] mobs) { if (!units.Any(u => u.id == id)) units.Add(new Unit { id = id, ch = ch, stage = s, t0 = 0, n = n, salt = 31, mobs = mobs }); }
                    U($"s|{a}|{c.A}*{nA}", c.A + "*" + nA); U($"s|{a}|{c.B}*{nB}", c.B + "*" + nB); U($"s|{a}|{c.A}*{nA}+{c.B}*{nB}", c.A + "*" + nA, c.B + "*" + nB);
                }
            }
            var res = Jobs.Run(cfg, units, ch + " 시너지");
            var outA = new JsonArray();
            for (int a = 0; a < R.STAGES.Length / 6; a++)
            {
                var pairs = new List<JsonObject>();
                foreach (var p in plan.Where(x => x.a == a))
                {
                    var rA = res[$"s|{a}|{p.A}*{p.nA}"]; var rB = res[$"s|{a}|{p.B}*{p.nB}"]; var rAB = res[$"s|{a}|{p.A}*{p.nA}+{p.B}*{p.nB}"];
                    var mA = Meas(cfg, rA); var mB = Meas(cfg, rB); var mAB = Meas(cfg, rAB);
                    double dA = St.Mean(mA), dB = St.Mean(mB), dAB = St.Mean(mAB), se = Math.Sqrt(Math.Pow(St.Se(mA), 2) + Math.Pow(St.Se(mB), 2) + Math.Pow(St.Se(mAB), 2));
                    pairs.Add(new JsonObject
                    {
                        ["a"] = p.A, ["b"] = p.B, ["aName"] = Name(p.A), ["bName"] = Name(p.B), ["floors"] = Arr(p.fl),
                        ["nA"] = St.R1(rAB.mobs.TryGetValue(p.A, out var ca) ? ca.n / (double)Math.Max(1, rAB.dmg.Count) : 0), ["nB"] = St.R1(rAB.mobs.TryGetValue(p.B, out var cb) ? cb.n / (double)Math.Max(1, rAB.dmg.Count) : 0),
                        ["dA"] = St.R2(dA), ["dB"] = St.R2(dB), ["dAB"] = St.R2(dAB), ["delta"] = St.R2(dAB - dA - dB), ["se"] = St.R2(se), ["ratio"] = St.R2(dA + dB <= 0.05 ? 0 : dAB / (dA + dB)),
                        ["turnsA"] = St.R1(St.Mean(rA.turns)), ["turnsB"] = St.R1(St.Mean(rB.turns)), ["turnsAB"] = St.R1(St.Mean(rAB.turns)), ["deadAB"] = St.R3(rAB.dead / (double)Math.Max(1, rAB.dmg.Count))
                    });
                }
                var ja = new JsonArray(); foreach (var p in pairs.Where(p => (double)p["nB"] > 0 && (double)p["nA"] > 0).OrderByDescending(p => (double)p["delta"])) ja.Add(p);
                outA.Add(new JsonObject { ["act"] = a + 1, ["refFloor"] = a * 6 + 4, ["n"] = n, ["pairs"] = ja });
            }
            return outA;
        }

        // ───────── 4: 배치 효과 ─────────
        public static string[] ArmOverlay(string arm)
        {
            var l = new List<string>();
            if (arm == "noRules") { foreach (var id in R.PLACE.Keys) l.Add("place." + id + ".clear=1"); for (int s = 0; s < R.STAGES.Length; s++) if (R.STAGES[s].once != null && R.STAGES[s].once.Length > 0) l.Add("stage." + (s + 1) + ".once="); }
            else if (arm == "noInject") foreach (var d in R.INJECT) l.Add("inject." + d.id + ".floors=0,0,0,0,0,0");
            else if (arm == "noStagger") l.Add("curve.QueueTick=" + string.Join(",", R.QueueTick.Select(_ => "0")));
            else throw new Exception("모르는 배치 비교: " + arm + " (noRules · noInject · noStagger)");
            return l.ToArray();
        }
        public static string ArmKo(string arm) => arm == "noRules" ? "배치 규칙 없음" : arm == "noInject" ? "끼워 넣기 없음" : arm == "noStagger" ? "대기 엇갈림 없음" : arm;
        public static JsonObject Placement(Cfg cfg, string ch, int n, JsonArray floors)
        {
            var units = new List<Unit>(); var arms = new List<string> { "real" }; arms.AddRange(cfg.arms);
            // 실제 규칙 판은 층별 측정(같은 시드 0..n-1)이 있으면 그것을 쓴다
            bool reuse = floors != null && floors.Count == R.STAGES.Length && floors.All(f => f["dmg"].AsArray().Count >= n);
            foreach (var arm in arms) for (int s = 0; s < R.STAGES.Length; s++) if (!(reuse && arm == "real")) units.Add(new Unit { id = "p|" + arm + "|" + s, ch = ch, stage = s, t0 = 0, n = n, salt = 0, overlay = arm == "real" ? null : ArmOverlay(arm) });
            foreach (var arm in arms) for (int s = 0; s < R.STAGES.Length; s++) units.Add(new Unit { id = "q|" + arm + "|" + s, ch = ch, stage = s, t0 = 0, n = cfg.passiveBoards, salt = 5, passive = cfg.passiveTurns, overlay = arm == "real" ? null : ArmOverlay(arm) });
            var res = Jobs.Run(cfg, units, ch + " 배치 효과");
            if (reuse) foreach (var f in floors) { var A = new FloorAgg(); A.dmg = f["dmg"].AsArray().Take(n).Select(x => (int)x).ToList(); A.net = f["net"].AsArray().Take(n).Select(x => (int)x).ToList(); A.turns = Enumerable.Repeat((int)Math.Round((double)f["turns"]), n).ToList(); res["p|real|" + ((int)f["floor"] - 1)] = A; }
            var fl = new JsonArray(); var acts = new JsonArray();
            for (int s = 0; s < R.STAGES.Length; s++)
            {
                var o = new JsonObject { ["floor"] = s + 1, ["kind"] = Cfg.Kind(s) };
                foreach (var arm in arms) { var r = res["p|" + arm + "|" + s]; var m = Meas(cfg, r); o[arm] = St.R2(St.Mean(m)); o[arm + "Se"] = St.R2(St.Se(m)); o[arm + "Turns"] = St.R1(St.Mean(r.turns)); var q = res["q|" + arm + "|" + s]; o[arm + "Pass"] = St.R2(St.Mean(q.passSum)); o[arm + "Peak"] = St.R2(St.Mean(q.passPeak)); o[arm + "PeakP90"] = St.R1(St.Pct(q.passPeak, .9)); }
                fl.Add(o);
            }
            for (int a = 0; a < R.STAGES.Length / 6; a++)
            {
                var o = new JsonObject { ["act"] = a + 1 };
                foreach (var arm in arms)
                {
                    double m = 0, v = 0; for (int s = a * 6; s < a * 6 + 6; s++) { var r = Meas(cfg, res["p|" + arm + "|" + s]); m += St.Mean(r); v += Math.Pow(St.Se(r), 2); }
                    o[arm] = St.R2(m / 6); o[arm + "Se"] = St.R2(Math.Sqrt(v) / 6);
                    double ps = 0, pk = 0, pse = 0, pke = 0; for (int s = a * 6; s < a * 6 + 6; s++) { var q = res["q|" + arm + "|" + s]; ps += St.Mean(q.passSum); pk += St.Mean(q.passPeak); pse += Math.Pow(St.Se(q.passSum), 2); pke += Math.Pow(St.Se(q.passPeak), 2); }
                    o[arm + "Pass"] = St.R2(ps / 6); o[arm + "PassSe"] = St.R2(Math.Sqrt(pse) / 6); o[arm + "Peak"] = St.R2(pk / 6); o[arm + "PeakSe"] = St.R2(Math.Sqrt(pke) / 6);
                }
                acts.Add(o);
            }
            return new JsonObject { ["n"] = n, ["boards"] = cfg.passiveBoards, ["passiveTurns"] = cfg.passiveTurns, ["arms"] = ArrS(arms), ["floors"] = fl, ["acts"] = acts };
        }
    }
}
