// 런 진행 (View/Game.cs 흐름을 화면 없이 그대로): 층 → 턴 반복 → 상자(엘리트·보스) → 쉼터(상점/대장장이/휴식) → NextStage. 30층 보스를 깨면 승리 (무한 탑은 안 오른다).
// 던지기 게이지는 중립(.5, 짧은 탭)으로 고정 — 실제 빌드의 Retilt 효과는 측정하지 않는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkQa
{
    public class RunLog
    {
        public int seed, floor, turns, hp, max, scrapEarned, perfects, parries, chargesGot, chargesUsed, chargesWasted, perfAvail, perfTaken, parryAvail, rerollsUsed, rerollsHad;
        public bool win, stall; public string ch, error, killer, result;
        public double ms, cpu, auditRerollSum, auditPlaceSum; public int auditN, auditPN;
        public List<string> relics = new List<string>(); public int[] faces;
        public List<string> picks = new List<string>(); public List<string> breaks = new List<string>();
        public List<int> hpByFloor = new List<int>(), turnsByFloor = new List<int>(), lossByFloor = new List<int>();
        public long evals;
    }

    public partial class Bot
    {
        public static Dictionary<string, double[]> Weights;   // id → [act1 %, act3 %]
        public double RelicW(State S, string id)
        {
            double a = Math.Min(1, R.Act(S.stage) / 2.0);
            if (Weights != null && Weights.TryGetValue(id, out var w)) return w[0] * (1 - a) + w[1] * a;
            int rar = R.Rarity(id); return rar == 3 ? 0 : rar == 2 ? 22 : rar == 1 ? 15 : 9;   // 표 밖: 등급 평균
        }

        public string PickRelic(State S, List<RelicDef> offer) => offer.OrderByDescending(r => RelicW(S, r.id)).First().id;

        // 쉼터: 체력이 낮으면 휴식, 새길 눈이 있고 돈이 되면 대장장이, 아니면 황금마차
        public string Break(State S, RunLog L)
        {
            R.PayFloor(S);
            bool preBoss = R.RestBreak(S.stage); double hpf = S.hp / (double)S.max;   // 휴식은 보스 앞 쉼터에서만 (휴식 / 대장장이 고르기, 2026-12-25)
            if (preBoss && hpf < .6) { R.Rest(S); return "rest"; }
            int Carvable() { int bi = -1; for (int i = 0; i < R.OwnedDice(S); i++) if (R.CanCarveRun(S, i) && (bi < 0 || S.faces[i] < S.faces[bi])) bi = i; return bi; }
            // 상점 진열을 미리 볼 수는 없다 → 돈이 넉넉하고 눈이 이미 높으면 상점
            bool facesLow = S.faces.Take(R.OwnedDice(S)).Any(f => f < R.FaceCap(S));
            if (preBoss || facesLow && Carvable() >= 0 && !(S.scrap >= 45 && S.faces.Min() >= 5))
            {
                int n = 0; for (int g = 0; g < 20; g++) { int bi = Carvable(); if (bi < 0) break; R.CarveRun(S, bi); n++; }
                return "smith x" + n;
            }
            R.OpenShop(S); var bought = new List<string>();
            for (int pass = 0; pass < 3; pass++)
            {
                for (int g = 0; g < 8; g++)
                {
                    int bi = -1; double bs = 0;
                    for (int i = 0; i < S.shop.Count; i++)
                    {
                        var it = S.shop[i]; if (!R.CanBuy(S, i)) continue;
                        double v = it.kind == "relic" ? RelicW(S, it.id) : it.kind == "potion" ? (S.hp < S.max * .7 ? 25 * (1 - hpf) * 2 : 0) : it.kind == "clover" ? (S.scrap - it.price >= 30 ? 6 : 0) : 0;
                        if (v <= 0) continue; double score = v / Math.Max(1, it.price);
                        if (score > bs) { bs = score; bi = i; }
                    }
                    if (bi < 0) break; bought.Add(S.shop[bi].kind == "relic" ? S.shop[bi].id : S.shop[bi].kind); R.Buy(S, bi);
                }
                if (S.scrap < 40 || !R.CanRerollShop(S)) break; R.RerollShop(S);
            }
            R.LeaveShop(S);
            return "shop " + (bought.Count == 0 ? "-" : string.Join("+", bought));
        }
    }

    public static class Runner
    {
        static readonly int Until = int.TryParse(Environment.GetEnvironmentVariable("DK_UNTIL"), out var u) ? u : 0;
        static string Dice(State S) => string.Join("", S.dice.Select(d => d.curse ? "c" : d.rusty ? "r" : d.kind == "joker" ? "j" : d.v.ToString()));
        static string At(int a) => a == R.Tray ? "t" : a == R.Def ? "D" : a.ToString();

        public static RunLog Play(int seed, string ch, BotCfg cfg, TextWriter turns)
        {
            var sw = Stopwatch.StartNew(); var cpu0 = Process.GetCurrentProcess().TotalProcessorTime; var bot = new Bot(seed, cfg);
            var L = new RunLog { seed = seed, ch = ch };
            State S = null; int floorTurns = 0, floorHp0 = 0;
            try
            {
                S = R.NewGame(seed, R.RunLoadout(ch));
                if (R.Ch(S).relic == null) { var o = R.Offer(S); if (o.Count > 0) { var id = bot.PickRelic(S, o); R.PickRelic(S, id); L.picks.Add("start:" + id); } }
                floorHp0 = S.hp;
                for (int guard = 0; guard < 4000; guard++)
                {
                    var T = Turn(S, bot, L, turns);
                    floorTurns++;
                    if (S.hp <= 0) { L.result = "dead"; L.killer = T.hits.Count > 0 ? string.Join(",", T.hits) : "?"; break; }
                    if (R.Cleared(S))
                    {
                        L.hpByFloor.Add(S.hp); L.turnsByFloor.Add(floorTurns); L.lossByFloor.Add(Math.Max(0, floorHp0 - S.hp));
                        if (S.stage == R.STAGES.Length - 1 || Until > 0 && S.stage + 1 >= Until) { L.win = true; L.result = "win"; break; }   // DK_UNTIL=21: 그 층을 깨면 끝 (한 층만 짝지어 비교할 때 시간 절약)
                        if (R.ChestFloor(S.stage))
                        {
                            var off = R.ChestOffer(S);
                            if (off.Count == 0) L.picks.Add((S.stage + 1) + ":empty");
                            else { var id = bot.PickRelic(S, off); R.PickRelic(S, id); L.picks.Add((S.stage + 1) + ":" + id + "/" + string.Join("|", off.Select(x => x.id))); }
                        }
                        if (R.ActDieBoon(S.stage)) { R.ActBreak(S, "boon_die"); L.picks.Add((S.stage + 1) + ":boon_die"); }   // 1·2막 끝: 뼈 주사위 +1 (Game.BetweenFloors)
                        if (R.ActEnd(S.stage) && S.stage + 1 < R.STAGES.Length) R.ActMend(S);   // 막 이동 회복 (Game.BetweenFloors, b66b9b0)
                        if (R.ShopFloor(S.stage)) L.breaks.Add((S.stage + 1) + ":" + bot.Break(S, L));
                        R.NextStage(S); floorTurns = 0; floorHp0 = S.hp;
                        continue;
                    }
                    if (floorTurns > 150) { L.stall = true; L.result = "stall"; if (Environment.GetEnvironmentVariable("DK_STALLDUMP") == "1") Console.Error.WriteLine("STALL " + (S.stage + 1) + "F reinf " + S.reinf.Count + " | " + string.Join(" | ", S.cols.Select((c, i) => i + (R.Held(S, i) ? "H" : "") + ":" + string.Join(",", c.Select(m => m.t + " hp" + m.hp + " cd" + m.cd + " pl" + m.pl + " gx" + m.gx)))) + " | dice " + string.Join("", S.dice.Select(d => d.v)) + " relics " + string.Join(",", S.relics)); break; }
                    R.StartTurn(S);
                }
                if (L.result == null) { L.result = "guard"; L.stall = true; }
            }
            catch (Exception e) { L.result = "error"; L.error = e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n').FirstOrDefault(l => l.Contains("Rules") || l.Contains("Bot"))?.Trim(); }
            if (S != null) { L.floor = S.stage + 1; L.hp = S.hp; L.max = S.max; L.relics = S.relics.ToList(); L.faces = S.faces.ToArray(); L.scrapEarned = S.scrap + S.scrapSpent; L.perfects = S.perfects; }
            L.ms = sw.Elapsed.TotalMilliseconds; L.cpu = (Process.GetCurrentProcess().TotalProcessorTime - cpu0).TotalMilliseconds; L.evals = bot.Evals; return L;
        }

        static TurnLog Turn(State S, Bot bot, RunLog L, TextWriter tw)
        {
            var sw = Stopwatch.StartNew(); long e0 = bot.Evals;
            var T = new TurnLog { form = S.form, floor = S.stage + 1, turn = S.turn, hp0 = S.hp, max = S.max, charge0 = S.charge, dice0 = Dice(S), rerolls = S.rerolls };
            var C = bot.C;
            if (R.Ch(S).skill == "joker") while (S.charge > 0 && R.UseJoker(S)) { T.skill = true; T.skillName = "joker"; L.chargesUsed++; }
            bool audit = C.Audit > 0 && new Random(S.seed ^ S.turn).NextDouble() < C.Audit;

            // 리롤
            bot.BeginTurn(S); Dbg.Dump(S, bot);
            double firstStop = double.NaN;
            for (int g = 0; g < 8 && C.Smart; g++)
            {
                if (S.rerolls < 1 && !R.BloodNext(S) && C.GSkill && R.Ch(S).skill == "reroll" && S.charge > 0 && !S.seal && S.dice.Any(R.CanReroll))
                {
                    // 도박사 '한 번 더': 리롤 +1을 받았다고 치고 굴릴 가치가 충전 가치보다 크면 쓴다
                    var Q = R.Clone(S); Q.rerolls = 1; Q.charge--;
                    var (qk, qg, _) = bot.DecideReroll(Q, false, C.K);
                    double hold = Math.Max(2, Math.Min(12, ThreatNow(S))) * (S.charge >= R.ChargeCap(S) ? .5 : 1);
                    if (qk == null || qg < hold || !R.UseJoker(S)) break;
                    T.skill = true; T.skillName = "reroll"; L.chargesUsed++;
                }
                if (!R.RerollReady(S)) break;
                if (S.rerolls < 1 && !R.BloodNext(S)) break;
                var (keep, gain, stop) = bot.DecideReroll(S, false, C.K);
                if (double.IsNaN(firstStop)) firstStop = stop;
                if (audit && g == 0) T.auditReroll = AuditReroll(S, bot, keep);
                if (keep == null) break;
                for (int i = 0; i < keep.Length; i++) { var d = S.dice[i]; if (!d.curse && !d.kept && d.at == R.Tray) d.locked = keep[i]; }
                T.keeps.Add(string.Join("", S.dice.Select((d, i) => d.locked ? d.v.ToString() : "_")));
                if (R.Reroll(S) == null) break; L.rerollsUsed++;
            }
            if (!C.Smart) NaiveRerolls(S, L, T);
            L.rerollsHad += T.rerolls; T.rerollsLeft = S.rerolls; T.dice1 = Dice(S);

            // 배치 + 스킬
            T.msReroll = sw.Elapsed.TotalMilliseconds;
            int sd = new Random(S.seed * 7 + S.turn).Next();
            bool canSkill = S.charge > 0 && R.Ch(S).skill != "joker";
            T.skillAvail = canSkill;
            Bot.Plan off, plan;
            if (C.Depth >= 2) { plan = bot.Plan2(S, sd, canSkill, out off, out T.expanded); }
            else
            {
            off = bot.BestPlacement(S, false, sd, 0);
            plan = off;
            if (canSkill)
            {
                var on = bot.BestPlacement(S, true, sd, 0);
                // 충전 가치 = 아낀 것이 다음에 줄 가치. 가득 찬 채로 처치가 나면 낭비되므로 가치를 낮춘다
                double hold = Math.Max(2, Math.Min(12, ThreatNow(S))) * (S.charge >= R.ChargeCap(S) && off.r.kills > 0 ? .3 : 1);
                if (on.r.v - off.r.v > hold) plan = on;
            }
            }
            T.perfAvail = off.perfAvail || plan.perfAvail; T.parryAvail = off.parryAvail || plan.parryAvail;
            if (audit) T.auditPlace = AuditPlace(S, bot, plan, sd);
            for (int i = 0; i < plan.at.Length; i++) S.dice[i].at = plan.at[i];
            T.place = string.Join("", plan.at.Select(At));
            if (plan.skill && R.ToggleFreeze(S)) { T.skill = true; T.skillName = R.Ch(S).skill; L.chargesUsed++; }

            // 해결 (실제 상태, 실제 난수)
            int ch0 = S.charge; var pev = R.ResolvePlayer(S);
            foreach (var e in pev) { if (e.k == "dmg") T.dealt += e.v; else if (e.k == "kill") { T.kills++; if (e.b > 0) T.perfects++; } else if (e.k == "charge") L.chargesGot++; }
            T.block = S.block;
            if (!R.Cleared(S))
            {
                int hp = S.hp; var eev = R.ResolveEnemies(S);
                foreach (var e in eev) { if (e.k == "hit") { T.threat += e.v + e.b; if (e.c >= 0 && e.c < S.cols.Count && S.cols[e.c].Count > 0) T.hits.Add(S.cols[e.c][0].t); } else if (e.k == "pparry") T.parry = true; else if (e.k == "charge") L.chargesGot++; }
            }
            else T.cleared = true;
            bot.Observe(T.dealt); bot.Idle = T.cleared || T.dealt > 0 || T.kills > 0 ? 0 : bot.Idle + 1;
            T.perfTaken = T.perfects > 0; T.hp1 = S.hp; T.charge1 = S.charge;
            if (T.perfAvail) L.perfAvail++; if (T.perfTaken) L.perfTaken++; if (T.parryAvail) L.parryAvail++; if (T.parry) L.parries++;
            if (T.auditReroll >= 0) { L.auditRerollSum += T.auditReroll; L.auditN++; }
            if (T.auditPlace >= 0) { L.auditPlaceSum += T.auditPlace; L.auditPN++; }
            L.turns++; T.evals = (int)(bot.Evals - e0); T.ms = sw.Elapsed.TotalMilliseconds;
            tw?.WriteLine(Json.TurnLine(L.seed, L.ch, T));
            return T;
        }
        static double ThreatNow(State S) { double s = 0; foreach (var c in S.cols) if (c.Count > 0 && c[0].atk > 0) s += (double)c[0].atk / Math.Max(1, c[0].every); return s * 1.2; }

        static void NaiveRerolls(State S, RunLog L, TurnLog T)   // 옛 RulesTest 봇과 같은 리롤 (비교 기준선)
        {
            while (S.rerolls > 0)
            {
                var cnt = S.dice.GroupBy(d => d.v).Select(g => (v: g.Key, n: g.Count())).OrderByDescending(g => g.n).ThenByDescending(g => g.v).First();
                if (cnt.n >= 3) break;
                foreach (var d in S.dice) if (!d.curse) d.locked = cnt.n >= 2 && d.v == cnt.v; if (R.Reroll(S) == null) break; L.rerollsUsed++;
            }
        }

        // 오라클 감사: 큰 K로 모든 보관 후보(값 묶음 부분집합)의 기대값을 재고, 봇 선택의 (선택 − 안 굴림) / (최선 − 안 굴림)
        static double AuditReroll(State S, Bot bot, bool[] chosen)
        {
            var ob = new Bot(S.seed ^ 77, new BotCfg { RollBudget = 200 });
            var seeds = Enumerable.Range(0, bot.C.AuditK).Select(i => new Random(S.seed * 13 + i).Next()).ToArray();
            var cur = ob.BestPlacement(S, false, seeds[0], 400);
            double stop = seeds.Average(sd => ob.Sim(S, cur.at, false, sd).v);
            var tray = Enumerable.Range(0, S.dice.Count).Where(i => R.CanReroll(S.dice[i])).ToList(); if (tray.Count == 0 || tray.Count > 7) return -1;
            double best = stop, pick = stop;
            for (int mask = 0; mask < (1 << tray.Count) - 1; mask++)
            {
                var k = new bool[S.dice.Count]; for (int j = 0; j < tray.Count; j++) k[tray[j]] = (mask >> j & 1) != 0;
                double ev = 0; foreach (int sd in seeds) { var T = R.Clone(S); T.seed = sd; for (int i = 0; i < k.Length; i++) if (T.dice[i].at == R.Tray && !T.dice[i].curse) T.dice[i].locked = k[i]; if (R.Reroll(T) == null) { ev += stop; continue; } ev += ob.BestPlacement(T, false, sd ^ 0x1234, 200).r.v; }
                ev /= seeds.Length; if (ev > best) best = ev;
                if (chosen != null && Enumerable.Range(0, k.Length).All(i => !tray.Contains(i) || k[i] == chosen[i])) pick = ev;
            }
            if (best - stop < .5) return chosen == null ? 1 : Math.Clamp((pick - stop) / Math.Max(.5, best - stop) + 1, 0, 1);   // 굴릴 가치가 없던 턴
            return Math.Clamp((pick - stop) / (best - stop), 0, 1);
        }
        static double AuditPlace(State S, Bot bot, Bot.Plan plan, int sd)
        {
            var ob = new Bot(S.seed ^ 99, new BotCfg());
            var ex = ob.BestPlacement(S, plan.skill, sd, 0, true);
            double worst = ex.worst, best = ex.r.v, got = ob.Sim(S, plan.at, plan.skill, sd).v;
            if (best - worst < .5) return 1; return Math.Clamp((got - worst) / (best - worst), 0, 1);
        }
    }

    public static class Json
    {
        public static string Esc(string s) => s == null ? "null" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "") + "\"";
        static string Arr(IEnumerable<string> a) => "[" + string.Join(",", a.Select(Esc)) + "]";
        static string IArr(IEnumerable<int> a) => "[" + string.Join(",", a) + "]";
        static string B(bool b) => b ? "true" : "false";
        static string D(double d) => d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        public static string TurnLine(int seed, string ch, TurnLog t) =>
            $"{{\"seed\":{seed},\"ch\":{Esc(ch)},\"floor\":{t.floor},\"turn\":{t.turn},\"hp0\":{t.hp0},\"hp1\":{t.hp1},\"max\":{t.max},\"dice0\":{Esc(t.dice0)},\"dice1\":{Esc(t.dice1)},\"keeps\":{Arr(t.keeps)},\"rerolls\":{t.rerolls},\"left\":{t.rerollsLeft},\"place\":{Esc(t.place)},\"skill\":{Esc(t.skill ? t.skillName : null)},\"skillAvail\":{B(t.skillAvail)},\"dealt\":{t.dealt},\"kills\":{t.kills},\"perf\":{t.perfects},\"perfAvail\":{B(t.perfAvail)},\"parry\":{B(t.parry)},\"parryAvail\":{B(t.parryAvail)},\"block\":{t.block},\"threat\":{t.threat},\"hits\":{Arr(t.hits)},\"cleared\":{B(t.cleared)},\"aR\":{D(t.auditReroll)},\"aP\":{D(t.auditPlace)},\"evals\":{t.evals},\"ms\":{D(t.ms)},\"msR\":{D(t.msReroll)},\"x2\":{t.expanded},\"form\":{Esc(t.form)}}}";
        public static string RunLine(RunLog r) =>
            $"{{\"seed\":{r.seed},\"ch\":{Esc(r.ch)},\"result\":{Esc(r.result)},\"win\":{B(r.win)},\"floor\":{r.floor},\"hp\":{r.hp},\"max\":{r.max},\"turns\":{r.turns},\"killer\":{Esc(r.killer)},\"error\":{Esc(r.error)},\"relics\":{Arr(r.relics)},\"faces\":{IArr(r.faces ?? new int[0])},\"picks\":{Arr(r.picks)},\"breaks\":{Arr(r.breaks)},\"hpByFloor\":{IArr(r.hpByFloor)},\"turnsByFloor\":{IArr(r.turnsByFloor)},\"lossByFloor\":{IArr(r.lossByFloor)},\"scrap\":{r.scrapEarned},\"perfects\":{r.perfects},\"perfAvail\":{r.perfAvail},\"perfTaken\":{r.perfTaken},\"parryAvail\":{r.parryAvail},\"parries\":{r.parries},\"chargesGot\":{r.chargesGot},\"chargesUsed\":{r.chargesUsed},\"rerollsUsed\":{r.rerollsUsed},\"rerollsHad\":{r.rerollsHad},\"auditR\":{D(r.auditN == 0 ? -1 : r.auditRerollSum / r.auditN)},\"auditP\":{D(r.auditPN == 0 ? -1 : r.auditPlaceSum / r.auditPN)},\"evals\":{r.evals},\"cpu\":{D(r.cpu)},\"ms\":{D(r.ms)}}}";
    }
}
