// Unity.exe -batchmode -quit -projectPath . -executeMethod RulesTest.Run -logFile test.log
// 1) 웹판과 같은 RNG·맵 생성인지 tools/parity_js.txt와 대조  2) 웹 test.mjs의 규칙 assert  3) 탐욕 봇 밸런스
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceKnight;
using UnityEditor;
using UnityEngine;
using R = DiceKnight.Rules;

public static class RulesTest
{
    static int fails;
    static void A(bool ok, string what) { if (!ok) { fails++; Debug.LogError("RULE FAIL: " + what); } }

    [MenuItem("DiceKnight/Rules test")]
    public static void Run()
    {
        fails = 0;
        int n = int.TryParse(Environment.GetEnvironmentVariable("DK_BOT") ?? "", out var nn) ? nn : 60;
        try
        {
            Parity(); Asserts(); TutorialReplay(); RuneWithinFaces();
            var sw = Environment.GetEnvironmentVariable("DK_SWEEP");
            if (string.IsNullOrEmpty(sw)) Bot(n); else Sweep(sw, n);
        }
        catch (Exception e) { fails++; Debug.LogError("RULE EXCEPTION " + e); }
        Debug.Log(fails == 0 ? "RULES OK" : "RULES FAILED " + fails);
        if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static void Parity()
    {
        var o = new List<string>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var Rs = new State { seed = seed }; o.Add("r" + seed + " " + string.Concat(Enumerable.Range(0, 50).Select(_ => R.D6(Rs))));
            var S = R.NewGame(seed * 7919);
            for (int st = 0; st < 6; st++)
            {
                S.stage = st; R.StartStage(S);
                o.Add($"s{seed}/{st} " + string.Join("|", S.cols.Select(c => string.Join(",", c.Select(m => $"{m.t}:{m.hp}:{m.atk}:{m.cd}:{m.rune}")))) + " R " + string.Join(",", S.reinf) + " D " + string.Concat(S.dice.Select(d => d.v)));
            }
        }
        var T = R.NewGame(1); T.relics.Clear(); T.dice = new List<Die> { new Die { v = 3, at = 0 }, new Die { v = 3, at = 0 }, new Die { v = 1, at = 0 } }; o.Add("round " + R.PowerAt(T, 0).val);
        var js = File.ReadAllLines("tools/parity_js.txt");
        int bad = 0; for (int i = 0; i < Math.Max(js.Length, o.Count); i++) { var a = i < js.Length ? js[i] : "<none>"; var b = i < o.Count ? o[i] : "<none>"; if (a != b && bad++ < 3) Debug.LogError($"PARITY line {i}\n js: {a}\n cs: {b}"); }
        A(bad == 0, "parity mismatches " + bad);
        Debug.Log("parity lines " + o.Count + " mismatches " + bad);
    }

    static State One(string[][] cols, params string[] relics)
    {
        var S = R.NewGame(1); S.relics = relics.ToList(); S.cols = cols.Select(c => c.Select(t => R.Mk(t, 0, null)).ToList()).ToList(); S.rows = 5; S.reinf = new List<string>(); S.bossCol = -1; S.block = 0; return S;
    }
    static string[][] C(params string[][] c) => c;
    static string[] L(params string[] c) => c;
    static List<Die> D(params (int v, int at)[] d) => d.Select(x => new Die { v = x.v, at = x.at }).ToList();
    const int T0 = R.Tray, DF = R.Def;

    static void Asserts()
    {
        var S = One(C(L("orc"), L("orc"))); S.dice = D((3, 0), (3, 0), (5, 1));
        A(R.PowerAt(S, 0).val == 9 && R.PowerAt(S, 0).tag == "페어" && R.PowerAt(S, 1).val == 5, "pair per slot");
        S.dice = D((4, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).val == 36, "triple");
        S = One(C(L("orc"))); S.dice = D((2, DF), (2, DF), (6, T0)); R.ResolvePlayer(S); A(S.block == 6 && S.cols[0][0].hp == 24, "defense pair");
        S = One(C(L("slime"))); int hp0 = S.hp; var log = new List<int>(); for (int t = 0; t < 4; t++) { S.block = 0; R.ResolveEnemies(S); log.Add(hp0 - S.hp); }
        A(log.SequenceEqual(new[] { 0, 0, 3, 3 }), "3-turn attack " + string.Join(",", log));
        S = One(C(L("skel"))); S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 12, "armor");
        S = One(C(L("bat", "goblin"))); S.dice = D((6, 0), (5, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 13, "no pierce");
        S = One(C(L("bat", "goblin", "orc"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 0, "triple pierce");
        S = One(C(L("orc"), L("orc"), L("orc")), "echo"); S.dice = D((4, T0), (4, T0), (4, T0)); R.ResolvePlayer(S); A(S.cols.All(c => c[0].hp == 18), "echo");
        S = One(C(L("slime"), L("goblin"))); S.cols.ForEach(c => c[0].cd = 1); S.dice = D((6, 0), (5, 0), (1, T0)); A(R.Threat(S) == 5, "threat");
        S = One(C(L("bomb", "slime"))); S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.hp == 36 && S.cols[0][0].t == "slime", "bomb");
        S = One(C(L("orc"))); R.StartTurn(S); A(S.rerolls == 2, "rerolls 2");
        S.dice[0].locked = true; S.dice[1].at = 0; var keep = new[] { S.dice[0].v, S.dice[1].v };
        A(R.Reroll(S) != null && R.Reroll(S) != null && R.Reroll(S) == null && S.dice[0].v == keep[0] && S.dice[1].v == keep[1], "lock/reroll");
        S = One(C(L("bat", "bat", "bat", "slime"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.kills == 4 && S.charge == 1, "charge");
        S = One(C(L("slime"))); S.charge = 1; S.cols[0][0].cd = 1; S.reinf = new List<string> { "bat" }; S.reinfCd = 1; A(R.ToggleFreeze(S) && R.Threat(S) == 0, "freeze on");
        R.ResolveEnemies(S); A(S.hp == 50 && S.cols[0][0].cd == 1 && S.charge == 0 && !S.freeze && S.reinf.Count == 1, "freeze skip"); A(!R.ToggleFreeze(S), "freeze needs charge");
        S = One(C(L("slime"), L())); S.reinf = new List<string> { "bat", "bat" }; S.reinfEvery = S.reinfCd = 2; R.ResolveEnemies(S); A(S.cols[1].Count == 0, "reinf wait");
        R.ResolveEnemies(S); A(S.cols[0].Count == 1 && S.cols[1].Count == 1, "reinf drop");
        S = One(C(L(), L())); S.reinf = new List<string> { "bat", "bat", "bat" }; R.ResolveEnemies(S); A(S.cols.Sum(c => c.Count) == 2, "empty board refill");
        S = One(C(L("imp"))); R.ResolveEnemies(S); R.ResolveEnemies(S); A(S.hp == 42, "imp");
        S = One(C(L("rune"))); S.cols[0][0].rune = 4; S.dice = D((5, 0), (5, 0)); var ev = R.ResolvePlayer(S);
        A(S.cols[0][0].hp == 16 && ev.Any(e => e.k == "rune") && R.ProjDmg(S, 0) == 0, "rune blocks");
        S.dice = D((4, 0), (2, 0)); A(R.ProjDmg(S, 0) == 6, "rune proj"); R.ResolvePlayer(S); A(S.cols[0][0].hp == 10 && S.cols[0][0].rune == 0, "rune break");
        S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.cols[0][0].rune >= 1 && S.cols[0][0].rune <= 6, "rune reform");
        S = One(C(L("rune")), "echo"); S.cols[0][0].rune = 3; S.dice = D((6, T0), (6, T0), (6, T0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 16, "echo vs rune");
        S = One(C(L("split", "bat"))); S.dice = D((6, 0), (6, 0), (3, 0)); R.ResolvePlayer(S); A(string.Join(",", S.cols[0].Select(m => m.t)) == "slimelet,slimelet,bat", "split");
        S = One(C(L("split", "bat", "bat"))); S.rows = 3; S.dice = D((6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 3, "split rows");
        S = One(C(L("hexer"))); S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.curse == 1, "hex"); R.StartTurn(S);
        A(S.dice[0].v == 1 && S.dice[0].curse && S.curse == 0, "curse die"); R.Reroll(S); R.Reroll(S); A(S.dice[0].v == 1, "curse fixed");
        // 스트레이트 (D3 예시): [2,3,4]→18, [1,2,3] 방어→12, [3,4]→7, [4,4,4]→36, [2,3,4,4]→26
        S = One(C(L("orc"))); S.dice = D((2, 0), (3, 0), (4, 0)); A(R.PowerAt(S, 0).val == 18 && R.PowerAt(S, 0).tag == "스트레이트", "straight");
        S.dice = D((1, DF), (2, DF), (3, DF)); A(R.PowerAt(S, DF).val == 12, "straight def");
        S.dice = D((3, 0), (4, 0)); A(R.PowerAt(S, 0).val == 7, "no straight 2");
        S.dice = D((4, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).val == 36, "triple over straight");
        S.dice = D((2, 0), (3, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).val == 26, "straight 4 dice");
        S = One(C(L("orc")), "mirror"); S.dice = D((2, 0), (3, 0), (4, 0)); A(R.PowerAt(S, 0).tag == "스트레이트", "straight label on tie");
        // 해금 면: 3면 주사위는 1~3만, 룬은 minFaces 이하
        S = R.NewGame(5, new Loadout { faces = new[] { 3, 3, 3 } });
        for (int k = 0; k < 200; k++) { R.StartTurn(S); A(S.dice.All(d => d.v >= 1 && d.v <= 3), "faces 1-3"); }
        for (int k = 0; k < 100; k++) { var m = R.Mk("rune", 0, S); A(m.rune >= 1 && m.rune <= 3, "rune <= minFaces"); }
        A(!Enumerable.Range(0, 40).Any(_ => R.Offer(S).Any(o => o.id == "six")), "no six seal without 6 face");
        // 각인 예시 (§4): 방패 Lv1 3·3 방어칸 → 18, 벼림 Lv1 2 + 보통 2 공격칸 → 8
        S = One(C(L("orc"))); S.dice = new List<Die> { new Die { v = 3, at = DF, mark = new Mark { type = "shield", lv = 1 } }, new Die { v = 3, at = DF, mark = new Mark { type = "shield", lv = 1 } } };
        A(R.PowerAt(S, DF).val == 18, "shield " + R.PowerAt(S, DF).val);
        S.dice = new List<Die> { new Die { v = 2, at = 0, mark = new Mark { type = "forge", lv = 1 } }, new Die { v = 2, at = 0 } }; A(R.PowerAt(S, 0).val == 8, "forge " + R.PowerAt(S, 0).val);
        // 열쇠: 어떤 룬이든 깬다
        S = One(C(L("rune"))); S.cols[0][0].rune = 6; S.dice = new List<Die> { new Die { v = 2, at = 0, mark = new Mark { type = "key", lv = 1 } }, new Die { v = 3, at = 0 } };
        A(R.ProjDmg(S, 0) == 5, "key proj"); R.ResolvePlayer(S); A(S.cols[0][0].hp == 11 && S.cols[0][0].rune == 0, "key breaks rune");
        // 폭풍술사: 방어칸 트리플에도 발동, 턴당 1회, 룬 못 뚫음
        S = One(C(L("orc"), L("orc"), L("rune"))); S.ch = "storm"; S.cols[2][0].rune = 5; S.dice = D((2, DF), (2, DF), (2, DF)); R.ResolvePlayer(S);
        A(S.block == 12 && S.cols[0][0].hp == 21 && S.cols[1][0].hp == 21 && S.cols[2][0].hp == 16, "storm " + string.Join(",", S.cols.Select(c => c[0].hp)));
        R.ResolvePlayer(S); A(S.cols[0][0].hp == 21, "storm once per turn"); R.StartTurn(S); A(!S.stormUsed, "storm resets");
        // 사냥꾼의 표식: 혼자 놓인 공격 주사위만 +3
        S = R.NewGame(3, new Loadout { ch = "hunter" }); A(S.relics.Contains("hmark") && S.hp == 45, "hunter start");
        S.cols = new List<List<Mon>> { new List<Mon> { R.Mk("orc", 0, null) }, new List<Mon> { R.Mk("orc", 0, null) } };
        S.dice = D((4, 0), (5, 1), (5, 1)); A(R.PowerAt(S, 0).val == 7 && R.PowerAt(S, 1).val == 15, "hunter mark");
        A(R.NewGame(3, new Loadout { ch = "gambler" }).rerolls == 3, "gambler rerolls");
        // 쇠조각: 처치 1, 조각·소환 0, 층 돌파 5×층, 정산 최소 15
        S = One(C(L("split"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.scrap == 1, "scrap split pierce " + S.scrap); // 분열 슬라임 1 + 관통으로 잡은 조각 2마리는 0
        S = One(C(L("orc"))); A(R.ScrapSettle(S) == 15, "scrap min"); S.stage = 0; S.scrap = 0; S.rows = 3; R.NextStage(S); A(S.scrap == 5, "floor scrap");
        for (int seed = 1; seed <= 300; seed++) for (int st = 0; st < R.STAGES.Length; st++)
            {
                var G = R.STAGES[st]; var Sg = R.NewGame(seed); Sg.stage = st; R.StartStage(Sg);
                var all = Sg.cols.SelectMany(c => c.Select(m => m.t)).Concat(Sg.reinf).ToList();
                A(Sg.cols.Count == G.cols && all.Sum(x => R.MON[x].cost) <= G.budget && Sg.cols.Sum(c => c.Count) <= G.start + (G.boss != null ? 1 : 0), $"gen size {seed}/{st}");
                for (int c = 0; c < Sg.cols.Count; c++)
                {
                    var col = Sg.cols[c]; A(col.Count <= G.rows, "rows");
                    if (c == Sg.bossCol) { A(col.Count == 1 && col[0].t == G.boss, "boss col"); continue; }
                    A(col.Count >= 1 && !R.MON[col[0].t].back && !col.Any(m => R.MON[m.t].reinfOnly) && col.Count(m => m.t == "orc") <= 1, $"gen col {seed}/{st}/{c}");
                    for (int i = 1; i < col.Count; i++) A(!(col[i].t == "bomb" && col[i - 1].t == "bomb"), "bomb row");
                }
            }
        Debug.Log("asserts done, fails=" + fails);
    }

    public static State Clone(State s)
    {
        var t = (State)typeof(State).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
        t.relics = new List<string>(s.relics); t.reinf = new List<string>(s.reinf);
        t.dice = s.dice.Select(d => new Die { v = d.v, at = d.at, locked = d.locked, curse = d.curse, mark = d.mark }).ToList();
        t.cols = s.cols.Select(c => c.Select(m => new Mon { t = m.t, hp = m.hp, max = m.max, atk = m.atk, every = m.every, cd = m.cd, armor = m.armor, heal = m.heal, rune = m.rune }).ToList()).ToList();
        return t;
    }

    // 탐욕 봇: 모든 배치를 시뮬레이션해 (피해+12·처치−3·받은 피해) 최대
    static int[] Best(State S)
    {
        var tg = new List<int> { T0, DF }; tg.AddRange(Enumerable.Range(0, S.cols.Count)); int n = S.dice.Count; double bs = -1e9; int[] ba = null;
        int total = (int)Math.Pow(tg.Count, n);
        for (int k = 0; k < total; k++)
        {
            var a = new int[n]; for (int j = 0, x = k; j < n; j++, x /= tg.Count) a[j] = tg[x % tg.Count];
            var T = Clone(S); for (int i = 0; i < n; i++) T.dice[i].at = a[i];
            int h0 = T.cols.Sum(c => c.Sum(m => m.hp)), c0 = T.cols.Sum(c => c.Count); R.ResolvePlayer(T);
            double sc; if (R.Cleared(T)) sc = 1e6; else { int dealt = h0 - T.cols.Sum(c => c.Sum(m => m.hp)), kills = c0 - T.cols.Sum(c => c.Count), hp = T.hp; R.ResolveEnemies(T); sc = dealt + 12 * kills - 3 * (hp - T.hp); }
            if (sc > bs) { bs = sc; ba = a; }
        }
        return ba;
    }

    public static int Play(int seed)
    {
        var S = R.NewGame(seed, new Loadout { ch = BotChar, faces = BotFaces ?? new[] { 6, 6, 6 } }); if (R.CHARS[BotChar].relic == null) R.PickRelic(S, R.Offer(S)[0].id);
        for (int guard = 0; guard < 400; guard++)
        {
            while (S.rerolls > 0)
            {
                var cnt = S.dice.GroupBy(d => d.v).Select(g => (v: g.Key, n: g.Count())).OrderByDescending(g => g.n).ThenByDescending(g => g.v).First();
                if (cnt.n >= 3) break; foreach (var d in S.dice) if (!d.curse) d.locked = cnt.n >= 2 && d.v == cnt.v; R.Reroll(S);
            }
            var b = Best(S); for (int i = 0; i < b.Length; i++) S.dice[i].at = b[i];
            if (S.charge > 0 && R.Threat(S) >= 8) R.ToggleFreeze(S);
            R.ResolvePlayer(S);
            if (!R.Cleared(S)) { R.ResolveEnemies(S); if (S.hp <= 0) return S.stage; }
            if (R.Cleared(S))
            {
                if (S.stage == R.STAGES.Length - 1) return 6;
                var o = R.Offer(S); if (S.hp < S.max * .45 || o.Count == 0) R.Rest(S); else R.PickRelic(S, o[0].id); R.NextStage(S);
            }
            else R.StartTurn(S);
        }
        return S.stage;
    }

    // DK_FACES=123 (모든 주사위 1~3만), DK_CHAR=knight — 진행 단계별 밸런스 측정
    static int[] BotFaces; static string BotChar = "knight";
    // DK_SWEEP="333,444,555,666,666:gambler" DK_STRAIGHT="2,1.5,0" — 한 번 실행으로 여러 구성 측정 (0 = 스트레이트 끔)
    static void Sweep(string spec, int N)
    {
        // DK_MOD="gambler:pierce=1,hp=45;hunter:pierce=1|storm:triple=3" → '|'로 나눈 변형마다 다시 잰다 (CharDef 필드를 바꿈)
        var mods = (Environment.GetEnvironmentVariable("DK_MOD") ?? "").Split('|');
        foreach (var mod in mods)
        {
            var saved = R.CHARS.ToDictionary(k => k.Key, k => (CharDef)typeof(CharDef).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(k.Value, null));
            foreach (var part in mod.Split(';').Where(x => x.Contains(':')))
            {
                var ch = R.CHARS[part.Split(':')[0]];
                foreach (var kv in part.Split(':')[1].Split(','))
                {
                    var f = typeof(CharDef).GetField(kv.Split('=')[0]); var v = kv.Split('=')[1];
                    f.SetValue(ch, f.FieldType == typeof(bool) ? (object)(v == "1") : f.FieldType == typeof(double) ? (object)double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : int.Parse(v));
                }
            }
            if (mod != "") Debug.Log("SWEEP mod " + mod);
            SweepOnce(spec, N);
            foreach (var k in saved.Keys.ToList()) R.CHARS[k] = saved[k];
        }
    }
    static void SweepOnce(string spec, int N)
    {
        var mults = (Environment.GetEnvironmentVariable("DK_STRAIGHT") ?? "2").Split(',');
        foreach (var ms in mults)
        {
            double m = double.Parse(ms, System.Globalization.CultureInfo.InvariantCulture); R.StraightOn = m > 0; R.StraightMult = m;
            foreach (var cfg in spec.Split(','))
            {
                var parts = cfg.Split(':'); BotFaces = parts[0].Select(ch => ch - '0').ToArray(); BotChar = parts.Length > 1 ? parts[1] : "knight";
                var hist = new int[7]; for (int s = 1; s <= N; s++) hist[Play(s * 7919)]++;
                Debug.Log($"SWEEP straight={ms} {cfg} floors: {string.Join(" ", hist)}  win {hist[6] * 100 / N}%");
            }
        }
        R.StraightOn = true; R.StraightMult = 2;
    }

    // 튜토리얼 1~3턴 검산 (design/tutorial.md §2~§5의 결과 줄)
    // 룬 골렘: 생길 때도, 행동 후 다시 생길 때도 룬 ≤ 해금된 눈
    static void RuneWithinFaces()
    {
        for (int seed = 1; seed <= 40; seed++)
        {
            var S = R.NewGame(seed, new Loadout { faces = new[] { 3, 3, 4 } });
            for (int k = 0; k < 30; k++) { var m = R.Mk("rune", 2, S); A(m.rune >= 1 && m.rune <= 3, "rune spawn " + m.rune); }
            S.cols = new List<List<Mon>> { new List<Mon> { R.Mk("rune", 0, S) } }; S.hp = 999;
            for (int t = 0; t < 12; t++) { S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.cols[0][0].rune <= 3, "rune reform " + S.cols[0][0].rune); }
        }
    }

    static void TutorialReplay()
    {
        var S = R.NewGame(1, new Loadout { faces = new[] { 3, 3, 3 } }); S.relics.Clear();
        Mon M(string t, int cd) { var m = R.Mk(t, 0, null); m.cd = cd; return m; }
        S.rows = 3; S.bossCol = -1; S.cols = new List<List<Mon>> { new List<Mon> { M("bat", 3), M("slime", 3) }, new List<Mon> { M("slime", 4) }, new List<Mon> { M("goblin", 2), M("bat", 2) } };
        S.reinf = new List<string> { "imp" }; S.reinfEvery = S.reinfCd = 3; S.block = 0; S.hp = 50;
        S.dice = D((3, 0), (3, 0), (1, 1)); A(R.PowerAt(S, 0).val == 9, "tut t1 pair 9");
        R.ResolvePlayer(S); A(S.kills == 1 && S.cols[0][0].t == "slime" && S.cols[1][0].hp == 8, "tut t1 result");
        R.ResolveEnemies(S); A(S.cols[2][0].cd == 1 && S.reinfCd == 2 && S.hp == 50, "tut t1 enemy");
        S.block = 0; S.dice = D((2, DF), (2, DF), (3, 1)); R.ResolvePlayer(S); A(S.block == 6 && S.cols[1][0].hp == 5, "tut t2 block 6");
        R.ResolveEnemies(S); A(S.hp == 50 && S.cols[2][0].cd == 3 && S.reinfCd == 1, "tut t2 blocked " + S.hp);
        S.block = 0; S.dice = D((3, 2), (3, 2), (3, 2)); A(R.PowerAt(S, 2).val == 27, "tut t3 triple 27");
        R.ResolvePlayer(S); A(S.cols[2].Count == 0 && S.kills == 3 && S.charge == 1, "tut t3 pierce");
        R.ResolveEnemies(S);
        Debug.Log($"TUT after t3: hp={S.hp} cd0={S.cols[0][0].cd} cd1={S.cols[1][0].cd} lane2={string.Join(",", S.cols[2].Select(m => m.t))} (tutorial.md says hp 47)");
        A(S.hp == 47 && S.cols[2].Count == 1 && S.cols[2][0].t == "imp", "tut t3 enemy: hp " + S.hp);
    }

    static void Bot(int N)
    {
        var f = Environment.GetEnvironmentVariable("DK_FACES"); BotFaces = string.IsNullOrEmpty(f) ? null : f.Select(ch => ch - '0').ToArray(); // 예: DK_FACES=333, 644
        BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight";
        var hist = new int[7]; for (int s = 1; s <= N; s++) hist[Play(s * 7919)]++;
        Debug.Log($"BOT char={BotChar} faces={f ?? "666"} floors(0=died on 1 … 6=clear): {string.Join(" ", hist)}  win {hist[6] * 100 / N}%");
        A(hist[0] < N * .1, "floor 1 too hard");
    }
}
