// 한 층을 정해진 빌드로 실제 규칙(StartStage · ResolvePlayer · ResolveEnemies)대로 싸워 보고 피해·처치 턴·방어를 센다.
// 플레이어 정책 = Policy.cs (QA 봇 사본 + 손잡이): 미래 난수를 훔쳐보지 않고, 후보 배치를 실제 규칙으로 한 턴 돌려 보고 고른다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceKnight;
using R = DiceKnight.Rules;

namespace DkEv
{
    public class MobAgg
    {
        public int n, front, killed, pre, left;   // 나온 수 / 앞줄에 선 수 / 처치 / 앞에 서기 전에 처치 / 처치 못 함(자폭·도주·보스 처치로 정리·내가 죽음)
        public int[] ttk = new int[4];             // 앞줄에 선 뒤 처치까지 걸린 내 턴: 1 / 2 / 3 / 4+
        public long ttkSum; public int attacks; public long raw; public double leak;   // 공격 횟수 / 방어 전 공격 합 / 내 체력을 깎은 몫
        public void Add(MobAgg o) { n += o.n; front += o.front; killed += o.killed; pre += o.pre; left += o.left; for (int i = 0; i < 4; i++) ttk[i] += o.ttk[i]; ttkSum += o.ttkSum; attacks += o.attacks; raw += o.raw; leak += o.leak; }
    }
    public class FloorAgg
    {
        public List<int> dmg = new List<int>(), net = new List<int>(), turns = new List<int>(), idx = new List<int>();   // 표본별: 맞은 피해 / 순손실 / 턴 수 / 표본 번호
        public int dead, stall;
        public List<int> passSum = new List<int>(), passPeak = new List<int>();   // 가만히 있을 때(공격·방어 주사위 없이) 적 턴 N번의 방어 전 공격 합 / 한 턴 최대
        public long pTurns, eTurns, atkTurns, blockSum, blockAtkSum, incSum, leakSum, wasteSum; public int leakTurns, fullBlock, parry, skillTurns, maxInc;
        public Dictionary<string, MobAgg> mobs = new Dictionary<string, MobAgg>();
        public double otherLeak;   // 몹 공격이 아닌 손실 (피의 계약 등)
        public Dictionary<string, int> relicSeen = new Dictionary<string, int>();
        public void Add(FloorAgg o)
        {
            passSum.AddRange(o.passSum); passPeak.AddRange(o.passPeak); dmg.AddRange(o.dmg); net.AddRange(o.net); turns.AddRange(o.turns); idx.AddRange(o.idx); dead += o.dead; stall += o.stall;
            pTurns += o.pTurns; eTurns += o.eTurns; atkTurns += o.atkTurns; blockSum += o.blockSum; blockAtkSum += o.blockAtkSum; incSum += o.incSum; leakSum += o.leakSum; wasteSum += o.wasteSum;
            leakTurns += o.leakTurns; fullBlock += o.fullBlock; parry += o.parry; skillTurns += o.skillTurns; maxInc = Math.Max(maxInc, o.maxInc); otherLeak += o.otherLeak;
            foreach (var kv in o.mobs) { if (!mobs.TryGetValue(kv.Key, out var m)) mobs[kv.Key] = m = new MobAgg(); m.Add(kv.Value); }
            foreach (var kv in o.relicSeen) { relicSeen.TryGetValue(kv.Key, out int v); relicSeen[kv.Key] = v + kv.Value; }
        }
    }

    public static class Sim
    {
        public static Dictionary<string, double[]> Weights = new Dictionary<string, double[]>();
        public static void LoadWeights(string path)
        {
            if (!File.Exists(path)) return;
            foreach (Match m in Regex.Matches(File.ReadAllText(path), "\"([a-z0-9_]+)\"\\s*:\\s*\\[\\s*(-?\\d+)\\s*,\\s*(-?\\d+)\\s*\\]")) Weights[m.Groups[1].Value] = new[] { double.Parse(m.Groups[2].Value), double.Parse(m.Groups[3].Value) };
        }
        static double RelicW(int stage, string id)
        {
            double a = Math.Min(1, R.Act(stage) / 2.0);
            if (Weights.TryGetValue(id, out var w)) return w[0] * (1 - a) + w[1] * a;
            int rar = R.Rarity(id); return rar == 3 ? 0 : rar == 2 ? 22 : rar == 1 ? 15 : 9;
        }
        public static int Seed(int a, int b, int c, int d = 0)
        {
            unchecked { uint h = 2166136261; foreach (int x in new[] { a, b, c, d }) { h ^= (uint)x; h *= 16777619; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; } return (int)(h & 0x7fffffff); }
        }
        public static BotCfg BotCfg(Cfg c) => new BotCfg { K = c.K, KeepCands = c.keepCands, RollBudget = c.rollBudget, Exhaustive = c.exhaustive, AllKeeps = c.allKeeps, Margin = c.margin, Tau = c.turnCost, HpW = c.hpWeight };

        // 층에 들어서는 상태: 캐릭터 + 그 층 빌드 가정(주사위·눈·유물) + 가득 찬 체력. 몹은 실제 StartStage 가 뽑는다
        public static State Make(Cfg cfg, string ch, int stage, int seed, FloorAgg A)
        {
            var p = cfg.Profile(ch, stage + 1); var rng = new Random(seed ^ 0x2545f491);
            var S = R.NewGame(seed, R.RunLoadout(ch));
            for (int i = 0; i < p.bonusDice; i++) R.ActBreak(S, "boon_die");
            foreach (var id in p.fixedRelics) if (!S.relics.Contains(id)) R.PickRelic(S, id);
            for (int k = 0; k < p.relics; k++)
            {
                S.stage = (int)((long)stage * k / Math.Max(1, p.relics));   // 앞 층들에서 하나씩 얻었다고 본다 (등급 확률·제안 조건이 그 층 기준)
                var o = R.Offer(S); if (o.Count == 0) break;
                string pick = cfg.relicPick == "random" ? o[rng.Next(o.Count)].id : o.OrderByDescending(r => RelicW(S.stage, r.id)).First().id;
                R.PickRelic(S, pick);
            }
            S.stage = stage; R.SyncFaces(S);
            for (int i = 0, own = R.OwnedDice(S); i < own && i < S.faces.Length; i++) S.faces[i] = p.faces[Math.Min(i, p.faces.Length - 1)];
            S.hp = S.max; S.charge = rng.NextDouble() < cfg.startCharge ? Math.Min(1, R.ChargeCap(S)) : 0;
            if (A != null) foreach (var id in S.relics) { A.relicSeen.TryGetValue(id, out int v); A.relicSeen[id] = v + 1; }
            R.StartStage(S); S.block += p.blockAdd;
            return S;
        }

        // 통제된 판: 실제 판을 비우고 정한 몹만 실제 배치 규칙(SlotFor)으로 세운다. 증원 없음
        public static void Board(State S, IEnumerable<(string t, int n)> mobs, int blockAdd)
        {
            foreach (var col in S.cols) col.Clear(); S.reinf.Clear(); S.bossCol = -1; S.hold = new bool[S.cols.Count]; S.goldTurn = 0;
            foreach (var (t, n) in mobs) for (int i = 0; i < n; i++)
                {
                    int c = R.SlotFor(S, t, true); if (c < 0) c = R.SlotFor(S, t, false); if (c < 0) break;
                    S.cols[c].Add(R.Mk(t, S.stage, S));
                }
            R.LateStagger(S);
            S.turn = 0; R.StartTurn(S); S.block += blockAdd;   // 도발·봉인 같은 턴 시작 스냅샷을 새 판 기준으로
        }

        class Track { public string t; public int front; public bool scaled; }

        // 한 층을 끝까지. 결과는 A 에 더한다
        public static void Fight(State S, Bot bot, Cfg cfg, ProfileRow p, FloorAgg A, int trialIdx)
        {
            var tr = new Dictionary<Mon, Track>(); int hpStart = S.hp, gross = 0, turns = 0; bool dead = false, stall = false;
            MobAgg MA(string t) { if (!A.mobs.TryGetValue(t, out var m)) A.mobs[t] = m = new MobAgg(); return m; }
            void Scan(bool turnStart)
            {
                for (int c = 0; c < S.cols.Count; c++) for (int r = 0; r < S.cols[c].Count; r++)
                    {
                        var m = S.cols[c][r];
                        if (!tr.TryGetValue(m, out var k))
                        {
                            tr[m] = k = new Track { t = m.t }; MA(m.t).n++;
                            if (p.dmgX != 1 && p.dmgX > 0) { m.hp = Math.Max(1, (int)Math.Round(m.hp / p.dmgX)); m.max = Math.Max(1, (int)Math.Round(m.max / p.dmgX)); }
                        }
                        if (turnStart && r == 0 && !R.Held(S, c)) { if (k.front == 0) MA(k.t).front++; k.front++; }
                    }
            }
            void Sweep(bool final)
            {
                var here = new HashSet<Mon>(); foreach (var col in S.cols) foreach (var m in col) here.Add(m);
                foreach (var kv in tr.ToList())
                {
                    if (!final && here.Contains(kv.Key)) continue; var a = MA(kv.Value.t);
                    if (kv.Key.hp <= 0 && !here.Contains(kv.Key)) { a.killed++; if (kv.Value.front == 0) a.pre++; else { a.ttk[Math.Min(4, kv.Value.front) - 1]++; a.ttkSum += kv.Value.front; } }
                    else a.left++;
                    tr.Remove(kv.Key);
                }
            }
            string skill = R.Ch(S).skill; var C = bot.C;
            for (; ; )
            {
                Scan(true); turns++; A.pTurns++;
                bot.BeginTurn(S);
                // 리롤
                for (int g = 0; g < 8; g++)
                {
                    if (S.rerolls < 1 && skill == "reroll" && S.charge > 0 && !S.seal && S.dice.Any(R.CanReroll))
                    {   // 도박사 "한 번 더": 리롤이 떨어졌을 때 굴릴 가치가 있으면 충전을 쓴다
                        var T = R.Clone(S); T.rerolls = 1; if (bot.DecideReroll(T, false, C.K).keep == null) break; R.UseJoker(S);
                    }
                    if (!R.RerollReady(S)) break;
                    if (S.rerolls < 1 && !R.BloodNext(S)) break;
                    var (keep, gain, stop) = bot.DecideReroll(S, false, C.K);
                    if (keep == null) break;
                    for (int i = 0; i < keep.Length; i++) { var d = S.dice[i]; if (!d.curse && !d.kept && d.at == R.Tray) d.locked = keep[i]; }
                    int hb = S.hp; if (R.Reroll(S) == null) break; if (S.hp < hb) { gross += hb - S.hp; A.otherLeak += hb - S.hp; }
                }
                // 배치 + 스킬
                int sd = new Random(S.seed * 7 + S.turn).Next();
                var off = bot.BestPlacement(S, false, sd, 0); var plan = off;
                if (S.charge > 0 && !R.InstantSkill(skill))
                {
                    var on = bot.BestPlacement(S, true, sd, 0);
                    double threat = 0; foreach (var col in S.cols) if (col.Count > 0 && col[0].atk > 0) threat += (double)col[0].atk / Math.Max(1, col[0].every);
                    double hold = Math.Max(2, Math.Min(12, threat * 1.2)) * (S.charge >= R.ChargeCap(S) && off.r.kills > 0 ? .3 : 1);
                    if (on.r.v - off.r.v > hold) plan = on;
                }
                for (int i = 0; i < plan.at.Length; i++) S.dice[i].at = plan.at[i];
                if (plan.skill) { R.ToggleFreeze(S); A.skillTurns++; }
                // 해결 (실제 상태·실제 난수)
                int dealt = 0, kills = 0;
                var pev = R.ResolvePlayer(S);
                foreach (var e in pev)
                {
                    if (e.k == "dmg") dealt += e.v; else if (e.k == "kill") kills++;
                    else if (e.k == "barb" && e.v > 0) { gross += e.v; MA(e.t == "mirror" ? "mirror" : R.Ch(S).recoil ? "(반동)" : "briar").leak += e.v; }
                }
                Scan(false); Sweep(false);
                int block = S.block; A.blockSum += block;
                if (S.hp > 0 && !R.Cleared(S))
                {
                    var eev = R.ResolveEnemies(S); A.eTurns++;
                    int inc = 0, leak = 0; bool parry = false; var hits = new List<(string t, int raw, int v)>();
                    foreach (var e in eev)
                    {
                        if (e.k == "hit") { inc += e.v + e.b; leak += e.v; hits.Add((e.t ?? "?", e.v + e.b, e.v)); }
                        else if (e.k == "pparry") parry = true;
                        else if (e.k == "barb" && e.v > 0) { gross += e.v; MA(e.t == "mirror" ? "mirror" : "briar").leak += e.v; }
                    }
                    gross += leak;
                    foreach (var h in hits) { var a = MA(h.t); a.attacks++; a.raw += h.raw; if (inc > 0) a.leak += (double)leak * h.raw / inc; }   // 넘친 피해는 그 턴 공격량 비율로 나눈다 (방어가 왼쪽 열부터 깎이는 순서 효과를 없앤다)
                    if (inc > 0)
                    {
                        A.atkTurns++; A.blockAtkSum += block; A.incSum += inc; A.leakSum += leak; A.maxInc = Math.Max(A.maxInc, inc);
                        if (leak > 0) A.leakTurns++; else A.fullBlock++; if (parry) A.parry++; A.wasteSum += Math.Max(0, block - inc);
                    }
                    Scan(false); Sweep(false);
                }
                bot.Observe(dealt); bot.Idle = dealt > 0 || kills > 0 ? 0 : bot.Idle + 1;
                if (S.hp <= 0) { dead = true; break; }
                if (R.Cleared(S)) break;
                if (turns >= cfg.maxTurns) { stall = true; break; }
                R.StartTurn(S); S.block += p.blockAdd;
            }
            Sweep(true);
            A.dmg.Add(gross); A.net.Add(Math.Max(0, hpStart - Math.Max(0, S.hp))); A.turns.Add(turns); A.idx.Add(trialIdx); if (dead) A.dead++; if (stall) A.stall++;
        }

        // 가만히 있는 판: 플레이어가 아무것도 놓지 않을 때 적 턴 turns번 동안 들어오는 공격 (실제 ResolveEnemies: 대기·증원·북소리·성장 그대로). 판 구성·배치만의 압박을 싸움 없이 잰다
        public static void Passive(State S, FloorAgg A, int turns)
        {
            S.max = S.hp = 1000000; int sum = 0, peak = 0;
            for (int t = 0; t < turns; t++)
            {
                foreach (var d in S.dice) d.at = R.Tray; S.block = 0;
                var ev = R.ResolveEnemies(S); int inc = 0; foreach (var e in ev) if (e.k == "hit") inc += e.v + e.b;
                sum += inc; peak = Math.Max(peak, inc); R.StartTurn(S);
            }
            A.passSum.Add(sum); A.passPeak.Add(peak);
        }

        public static FloorAgg RunFloor(Cfg cfg, string ch, int stage, int t0, int n, int salt, List<(string t, int n)> micro, double hpW = 0, int passive = 0)
        {
            var A = new FloorAgg(); var p = cfg.Profile(ch, stage + 1); var bc = BotCfg(cfg); if (hpW > 0) bc.HpW = hpW;
            for (int i = t0; i < t0 + n; i++)
            {
                int seed = Seed(cfg.seed, stage, i, salt);
                var S = Make(cfg, ch, stage, seed, A);
                if (micro != null) Board(S, micro, p.blockAdd);
                if (passive > 0) Passive(S, A, passive); else Fight(S, new Bot(seed, bc), cfg, p, A, i);
            }
            return A;
        }
    }
}
