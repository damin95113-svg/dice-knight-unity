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
            Parity(); Asserts(); TutorialReplay(); RuneWithinFaces(); DarkMages(); Acts(); NewRelics(); Rarity(); Batch1217b();
            var sw = Environment.GetEnvironmentVariable("DK_SWEEP");
            var rl = Environment.GetEnvironmentVariable("DK_RELICS");   // 예: DK_RELICS="none,allin,ricochet" — 시작 유물을 고정해 하나씩 잰다
            if (Environment.GetEnvironmentVariable("DK_ALL") == "1") Bot18(200);
            else if (!string.IsNullOrEmpty(rl)) { foreach (var r in rl.Split(',')) { StartRelic = r; Bot(n); } StartRelic = null; }
            else if (string.IsNullOrEmpty(sw)) Bot(n); else Sweep(sw, n);
        }
        catch (Exception e) { fails++; Debug.LogError("RULE EXCEPTION " + e); }
        Debug.Log(fails == 0 ? "RULES OK" : "RULES FAILED " + fails);
        if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static void Parity()
    {
        var o = new List<string>(); int[] web = { 18, 28, 40, 50, 64, 46 }, mine = R.STAGES.Select(g => g.budget).ToArray();
        R.DarkOn = false; for (int i = 0; i < 6; i++) R.STAGES[i].budget = web[i];   // 웹판 예산·리치 체력으로 대조
        int lich = R.MON["lich"].hp; R.MON["lich"].hp = 150;
        try {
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
        } finally { R.DarkOn = true; for (int i = 0; i < 6; i++) R.STAGES[i].budget = mine[i]; R.MON["lich"].hp = lich; }
        var T = R.NewGame(1); T.relics.Clear(); T.dice = new List<Die> { new Die { v = 3, at = 0 }, new Die { v = 3, at = 0 }, new Die { v = 1, at = 0 } }; o.Add("round " + R.PowerAt(T, 0).val);
        var js = File.ReadAllLines("tools/parity_js.txt");
        int bad = 0; for (int i = 0; i < Math.Max(js.Length, o.Count); i++) { var a = i < js.Length ? js[i] : "<none>"; var b = i < o.Count ? o[i] : "<none>"; if (a != b && bad++ < 3) Debug.LogError($"PARITY line {i}\n js: {a}\n cs: {b}"); }
        A(bad == 0, "parity mismatches " + bad);
        Debug.Log("parity lines " + o.Count + " mismatches " + bad);
    }

    static State One(string[][] cols, params string[] relics)
    {
        var S = R.NewGame(1); S.relics = relics.ToList(); S.cols = cols.Select(c => c.Select(t => R.Mk(t, 0, null)).ToList()).ToList(); S.rows = 5; S.reinf = new List<string>(); S.bossCol = -1; S.block = 0; S.hp = S.max = 50; return S;   // 단위 테스트는 캐릭터 체력 조정과 무관하게 50 기준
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
        S = One(C(L("orc"), L("orc"), L("orc")), "echo"); S.dice = D((4, T0), (4, T0), (4, T0)); R.ResolvePlayer(S); A(S.cols.All(c => c[0].hp == 20), "echo");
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
        // 새 족보 (2026-12-16): 투페어·롱 스트레이트·풀하우스·포카드·파이브카드
        string Tag(params int[] v) { var T = One(C(L("orc"))); T.dice = v.Select(x => new Die { v = x, at = 0 }).ToList(); return R.PowerAt(T, 0).tag + ":" + R.PowerAt(T, 0).val; }
        A(Tag(2, 2, 5, 5) == "투페어:35", "two pair " + Tag(2, 2, 5, 5)); A(Tag(1, 2, 3, 4) == "롱 스트레이트:40", "long straight " + Tag(1, 2, 3, 4));
        A(Tag(3, 3, 3, 5, 5) == "풀하우스:95", "full house " + Tag(3, 3, 3, 5, 5)); A(Tag(4, 4, 4, 4) == "포카드:96", "four " + Tag(4, 4, 4, 4));
        A(Tag(2, 2, 2, 2, 2) == "파이브카드:100", "five " + Tag(2, 2, 2, 2, 2)); A(Tag(1, 2, 3, 4, 5) == "롱 스트레이트:60", "long 5");
        S = One(C(L("bat", "goblin", "orc"))); S.dice = D((6, 0), (6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 0, "four-kind pierces");
        // 처치 뒤 뒤 적은 적 턴 동안 위층에서 쉬고, 적 턴 끝에 내려온다
        S = One(C(L("bat", "imp"))); S.dice = D((6, 0)); R.ResolvePlayer(S); A(R.Held(S, 0) && S.cols[0][0].t == "imp", "hold after kill");
        ev = R.ResolveEnemies(S); A(S.hp == 50 && !R.Held(S, 0) && ev.Any(e => e.k == "fall"), "held enemy rests"); R.ResolveEnemies(S); A(S.hp == 46, "then acts");
        S = One(C(L("bat", "orc")), "echo"); S.dice = D((6, 0), (2, T0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 24, "echo skips held lane");
        // 혼란: 공격하려던 적은 건너뛰고 대기가 처음부터, 나머지는 평소대로
        S = One(C(L("slime"), L("goblin"))); S.ch = "mystic"; S.charge = 1; S.cols[0][0].cd = 1; S.cols[1][0].cd = 3; A(R.ToggleFreeze(S) && R.Threat(S) == 0, "confuse threat");
        ev = R.ResolveEnemies(S); A(S.hp == 50 && S.cols[0][0].cd == 3 && S.cols[1][0].cd == 2 && S.charge == 0 && ev.Any(e => e.k == "confuse"), "confuse");
        // 회복: 최대 체력 30%, 적 턴은 평소대로
        S = One(C(L("slime"))); S.ch = "monk"; S.max = 50; S.hp = 20; S.charge = 1; S.cols[0][0].cd = 1; R.ToggleFreeze(S); A(R.Threat(S) == 3, "heal threat");
        R.ResolveEnemies(S); A(S.hp == 32, "heal " + S.hp);
        // 증강 (2026-12-16)
        S = One(C(L("orc")), "shadow"); R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].shadow && S.dice[3].bonus && S.dice[3].v == S.dice.Take(3).Min(d => d.v), "shadow");
        S.dice[0].at = 0; R.Reroll(S); A(S.dice[3].v == S.dice.Take(3).Min(d => d.v), "shadow reroll");
        S = One(C(L("orc")), "pouch"); S.dice = D((5, T0), (2, T0), (1, 0)); R.ResolvePlayer(S); R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].v == 5 && S.dice[3].locked && S.dice[3].bonus, "pouch");
        S = One(C(L("orc")), "brim"); S.charge = 3; R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].bonus, "brim"); S.charge = 2; R.StartTurn(S); A(S.dice.Count == 3, "brim off");
        S = One(C(L("orc")), "joker"); S.dice = D((1, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).tag == "트리플" && R.PowerAt(S, 0).val == 27, "joker");
        S = One(C(L("bat", "goblin")), "ladder"); S.dice = D((2, 0), (3, 0), (4, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 1, "ladder pierce " + S.cols[0][0].hp);
        S = One(C(L("orc"), L("orc"), L("orc")), "fork"); S.dice = D((1, 1), (1, 1), (2, 1), (2, 1)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 9 && S.cols[0][0].hp == 17 && S.cols[2][0].hp == 17, "fork " + string.Join(",", S.cols.Select(c => c[0].hp)));
        S = One(C(L("goblin")), "parry"); S.cols[0][0].cd = 1; S.block = 3; R.ResolveEnemies(S); A(S.cols[0][0].hp == 10 && S.hp == 48, "parry");
        S = One(C(L("bat", "orc")), "spike"); S.dice = D((6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.cols[0][0].hp == 18, "spike");
        A(R.NewGame(3, new Loadout { ch = "mystic" }).rerolls == 3 && R.NewGame(3, new Loadout { ch = "monk" }).rerolls == 3, "new chars rerolls");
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
        S = R.NewGame(3, new Loadout { ch = "hunter" }); A(S.relics.Contains("hmark") && S.hp == R.CHARS["hunter"].hp, "hunter start");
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
                    A((col.Count >= 1 || G.wide > 0) && (col.Count == 0 || !R.MON[col[0].t].back) && !col.Any(m => R.MON[m.t].reinfOnly) && col.Count(m => m.t == "orc") <= 1, $"gen col {seed}/{st}/{c}");
                    for (int i = 1; i < col.Count; i++) A(!(col[i].t == "bomb" && col[i - 1].t == "bomb"), "bomb row");
                }
            }
        Debug.Log("asserts done, fails=" + fails);
    }

    public static State Clone(State s)
    {
        var t = (State)typeof(State).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
        t.relics = new List<string>(s.relics); t.boons = new List<string>(s.boons); t.reinf = new List<string>(s.reinf);
        t.dice = s.dice.Select(d => new Die { v = d.v, at = d.at, locked = d.locked, curse = d.curse, mark = d.mark, bonus = d.bonus, shadow = d.shadow, kind = d.kind, bound = d.bound }).ToList(); t.hold = s.hold?.ToArray(); t.taunt = s.taunt?.ToArray(); t.tossed = new List<string>(s.tossed);
        t.cols = s.cols.Select(c => c.Select(m => new Mon { t = m.t, hp = m.hp, max = m.max, atk = m.atk, every = m.every, cd = m.cd, armor = m.armor, heal = m.heal, rune = m.rune, ban = m.ban, mode = m.mode, grown = m.grown, hurt = m.hurt, rage = m.rage, noScrap = m.noScrap, shield = m.shield }).ToList()).ToList();
        return t;
    }

    static int Wk(State T) => T.cols.Sum(c => c.Count(m => m.shield || R.MON[m.t].brittle && m.armor > 0));   // 벗길 보호막 + 깰 갑옷

    // 탐욕 봇: 모든 배치를 시뮬레이션해 (피해+12·처치−3·받은 피해) 최대
    static int[] Best(State S)
    {
        // shortcut: 5개까지만 전수 탐색, 넘는 주사위는 방어칸 (증강 주사위가 많으면 7^n이 터진다)
        var tg = new List<int> { T0, DF }; tg.AddRange(Enumerable.Range(0, S.cols.Count).Where(c => S.cols[c].Count > 0 && !R.Held(S, c)));   // 빈 열·쉬는 열은 대상 아님
        int n = S.dice.Count; var free = Enumerable.Range(0, n).Where(i => R.CanUse(S.dice[i])).OrderBy(i => S.dice[i].kind == null).ToList(); int nf = Math.Min(free.Count, 5); double bs = -1e9; int[] ba = null;   // 임시 주사위 먼저, 잠긴 주사위는 트레이 고정
        int total = (int)Math.Pow(tg.Count, nf);
        for (int k = 0; k < total; k++)
        {
            var a = new int[n]; for (int j = 0; j < n; j++) a[j] = R.CanUse(S.dice[j]) ? DF : T0; for (int j = 0, x = k; j < nf; j++, x /= tg.Count) a[free[j]] = tg[x % tg.Count];
            if (a.Where(x => x != T0).GroupBy(x => x).Any(g => g.Count() > R.MaxPerSlot)) continue;
            var T = Clone(S); for (int i = 0; i < n; i++) T.dice[i].at = a[i];
            int h0 = T.cols.Sum(c => c.Sum(m => m.hp)), c0 = T.cols.Sum(c => c.Count); int w0 = Wk(T); R.ResolvePlayer(T);
            double sc; if (R.Cleared(T)) sc = 1e6; else { int dealt = h0 - T.cols.Sum(c => c.Sum(m => m.hp)), kills = c0 - T.cols.Sum(c => c.Count), hp = T.hp; R.ResolveEnemies(T); sc = dealt + 12 * kills - 3 * (hp - T.hp) + 6 * (w0 - Wk(T)); }
            if (sc > bs) { bs = sc; ba = a; }
        }
        return ba;
    }

    static string StartRelic;
    public static int Play(int seed, bool all = false)   // all = 18층 끝까지 (막간 포함), 아니면 1막(6층) 클리어 = 6
    {
        var S = R.NewGame(seed, new Loadout { ch = BotChar, faces = BotFaces ?? new[] { 6, 6, 6 } }); if (StartRelic != null) { if (StartRelic != "none") R.PickRelic(S, StartRelic); } else if (R.CHARS[BotChar].relic == null) R.PickRelic(S, R.Offer(S)[0].id);
        for (int guard = 0; guard < 400; guard++)
        {
            while (S.rerolls > 0)
            {
                var cnt = S.dice.GroupBy(d => d.v).Select(g => (v: g.Key, n: g.Count())).OrderByDescending(g => g.n).ThenByDescending(g => g.v).First();
                if (cnt.n >= 3) break; foreach (var d in S.dice) if (!d.curse) d.locked = cnt.n >= 2 && d.v == cnt.v; if (R.Reroll(S) == null) break;   // 봉인
            }
            var b = Best(S); for (int i = 0; i < b.Length; i++) S.dice[i].at = b[i];
            if (S.charge > 0 && R.Threat(S) >= 8) R.ToggleFreeze(S);
            R.ResolvePlayer(S);
            if (!R.Cleared(S)) { R.ResolveEnemies(S); if (S.hp <= 0) return S.stage; }
            if (R.Cleared(S))
            {
                TurnSum[S.stage] += S.turn; TurnCnt[S.stage]++;
                if (!all && S.stage == 5) return 6;
                if (S.stage == R.STAGES.Length - 1) return 18;
                if (R.ActEnd(S.stage)) R.ActBreak(S, R.BOONS[S.stage / 6 % 3].id);
                var o = R.Offer(S); bool full = R.RelicFull(S); if (S.hp < S.max * .45 || !full && o.Count == 0) R.Rest(S); else if (full) R.TakeDie(S, R.DieOffer(S)); else R.PickRelic(S, o[0].id); R.NextStage(S);   // 교체는 안 한다 (과소평가)
            }
            else R.StartTurn(S);
        }
        return S.stage;
    }

    // DK_FACES=123 (모든 주사위 1~3만), DK_CHAR=knight — 진행 단계별 밸런스 측정
    static int[] BotFaces; static string BotChar = "knight";
    static long[] TurnSum = new long[18]; static int[] TurnCnt = new int[18];
    static string Turns() { var t = string.Join(" ", Enumerable.Range(0, 6).Select(i => TurnCnt[i] == 0 ? "-" : (TurnSum[i] / (double)TurnCnt[i]).ToString("0.0"))); Array.Clear(TurnSum, 0, 18); Array.Clear(TurnCnt, 0, 18); return t; }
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
                Debug.Log($"SWEEP straight={ms} {cfg} floors: {string.Join(" ", hist)}  win {hist[6] * 100 / N}%  turns/floor {Turns()}");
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

    // 흑마법 몹: 3층부터 층당 1~2마리, 빈 앞 타일에만, 동시에 하나만; 봉인 = 리롤 불가, 마녀 = 페어 −0.5
    static void DarkMages()
    {
        for (int seed = 1; seed <= 30; seed++) for (int st = 0; st < 6; st++)
            {
                var S = R.NewGame(seed); S.stage = st; R.StartStage(S);
                int n = S.reinf.Count(R.Dark) + S.cols.Sum(c => c.Count(m => R.Dark(m.t)));
                A(n == R.DarkCount(st), $"dark count {seed}/{st} {n}");
                for (int t = 0; t < 40 && S.reinf.Count > 0; t++)
                {
                    foreach (var col in S.cols) if (col.Count > 0 && !R.Dark(col[0].t)) col.RemoveAt(0);   // 일반 적만 치워 가며 증원
                    R.DropReinf(S, new List<Ev>());
                    A(S.cols.Sum(c => c.Count(m => R.Dark(m.t))) <= 1, $"two dark alive {seed}/{st}");
                    for (int c = 0; c < S.cols.Count; c++) for (int r = 1; r < S.cols[c].Count; r++) A(!R.Dark(S.cols[c][r].t), $"dark not front {seed}/{st}");
                }
            }
        var G = R.NewGame(7); G.stage = 2; R.StartStage(G); foreach (var col in G.cols) col.Clear(); G.reinf.Clear(); G.rerolls = 2;
        G.cols[0].Add(R.Mk("warlock", 2, G)); R.StartTurn(G); int rr = G.rerolls; A(R.Reroll(G) == null && G.rerolls == rr, "warlock seals reroll");
        G.cols[0].Clear(); R.StartTurn(G); A(R.Reroll(G) != null, "reroll back after warlock dies");
        double pair = R.Combo(G, new List<int> { 4, 4 }, true).mult; G.cols[1].Add(R.Mk("witch", 2, G)); R.StartTurn(G);
        A(Math.Abs(R.Combo(G, new List<int> { 4, 4 }, true).mult - (pair - .5)) < 1e-9, "witch nerfs pair");
        A(Math.Abs(R.Combo(G, new List<int> { 2, 2, 5, 5 }, true).mult - (R.TwoPairMult - .5)) < 1e-9, "witch nerfs two pair");
        A(R.Combo(G, new List<int> { 3, 3, 3 }, true).tag == "트리플", "witch leaves triple");
    }

    // 3막: 18층, 보스층 5·11·17, 2·3막 6열, 곡선 1막 불변, 새 몬스터 규칙, 봇이 18층을 예외 없이 끝까지 (승률 아님)
    static void Acts()
    {
        A(R.STAGES.Length == 18, "18 stages");
        for (int st = 0; st < 18; st++)
        {
            var G = R.STAGES[st]; A((G.boss != null) == (st % 6 == 5), "boss floor " + st); if (st >= 6) A(G.cols == 6, "6 cols " + st);
            A(G.pool.All(t => R.MON[t].cost > 0), "no cost-0 in pool " + st);
        }
        for (int s = 0; s < 6; s++) { A(Math.Abs(R.HpK(s) - (1 + .2 * s)) < 1e-9 && Math.Abs(R.AtkK(s) - (1 + .15 * s)) < 1e-9, "act1 curve " + s); }
        A(R.HpK(6) < R.HpK(5) && R.HpK(17) > R.HpK(11), "act saw curve");
        A(R.STAGES[11].boss == "archmage" && R.STAGES[17].boss == "blindking", "act bosses");
        A(R.Mk("archmage", 11, null).hp > R.Mk("lich", 5, null).hp && R.Mk("blindking", 17, null).hp > R.Mk("archmage", 11, null).hp, "bosses get stronger");
        var S = R.NewGame(3); S.stage = 8; R.StartStage(S); foreach (var col in S.cols) col.Clear(); S.reinf.Clear();
        // 그림자 도적: 주사위 3개면 회피, 2개면 맞는다
        S.cols[0].Add(R.Mk("shade", 8, S)); S.dice = new List<Die> { new Die { v = 6, at = 0 }, new Die { v = 6, at = 0 }, new Die { v = 6, at = 0 } };
        A(R.ProjDmg(S, 0) == 0 && R.ResolvePlayer(S).Any(e => e.k == "miss"), "shade dodges 3 dice");
        S.dice[2].at = R.Tray; A(R.ProjDmg(S, 0) > 0, "shade hit by 2 dice");
        // 망령: 5·6이 섞이면 통과
        S.cols[0].Clear(); S.cols[0].Add(R.Mk("wraith", 12, S)); S.dice = new List<Die> { new Die { v = 4, at = 0 }, new Die { v = 5, at = 0 } };
        A(R.ProjDmg(S, 0) == 0, "wraith passes 5"); S.dice[1].v = 4; A(R.ProjDmg(S, 0) > 0, "wraith hit by low pips");
        // 방패지기: 옆 열 방어도 +2
        S.cols[0].Clear(); S.cols[1].Clear(); S.cols[0].Add(R.Mk("goblin", 8, S)); S.cols[1].Add(R.Mk("warden", 8, S));
        A(R.ArmorAt(S, 0, S.cols[0][0]) == 2 && R.ArmorAt(S, 1, S.cols[1][0]) == 0, "warden guards neighbour");
        // 궁수: 뒷줄에서 쏜다
        foreach (var col in S.cols) col.Clear(); S.cols[2].Add(R.Mk("goblin", 8, S)); var ar = R.Mk("archer", 8, S); ar.cd = 1; S.cols[2].Add(ar); S.dice.Clear(); S.block = 0; int hp0 = S.hp = 99;
        A(R.Threat(S) >= ar.atk, "archer in threat"); R.ResolveEnemies(S); A(S.hp == hp0 - ar.atk, "archer fires from back " + S.hp);
        // 간수: 다음 턴 방어칸 잠금
        foreach (var col in S.cols) col.Clear(); var jl = R.Mk("jailer", 13, S); jl.cd = 1; S.cols[0].Add(jl); S.cols[1].Add(R.Mk("slime", 13, S)); R.ResolveEnemies(S); R.StartTurn(S);
        A(S.noDef, "jailer locks defense"); S.dice[0].at = R.Def; A(R.PowerAt(S, R.Def).val == 0, "locked def gives no block"); R.StartTurn(S); A(!S.noDef, "lock lasts one turn");
        // 구울: 안 맞으면 자란다
        foreach (var col in S.cols) col.Clear(); var gh = R.Mk("ghoul", 9, S); gh.cd = 9; S.cols[0].Add(gh); int a0 = gh.atk; R.ResolveEnemies(S); A(gh.atk == a0 + 2, "ghoul grows");
        // 대마법사: 행동마다 봉인↔무딤
        foreach (var col in S.cols) col.Clear(); var am = R.Mk("archmage", 11, S); S.cols[2].Add(am); R.StartTurn(S); A(S.seal && !S.dull, "tome starts sealed");
        am.cd = 1; R.ResolveEnemies(S); R.StartTurn(S); A(!S.seal && S.dull, "tome flips to dull");
        // 눈먼 왕: 금지된 눈이 섞이면 빗나감
        foreach (var col in S.cols) col.Clear(); var bk = R.Mk("blindking", 17, S); S.cols[2].Add(bk); S.dice = new List<Die> { new Die { v = bk.ban, at = 2 } };
        A(R.ProjDmg(S, 2) == 0, "banned pip misses");
        // 막간
        var T = R.NewGame(1); T.hp = 5; R.ActBreak(T, "boon_heart"); A(T.max == R.CHARS["knight"].hp + 20 && T.hp == T.max && T.relics.Count == 0, "act break heals, boon outside relics " + T.max);
        R.ActBreak(T, "boon_die"); R.StartTurn(T); A(T.dice.Count == 4, "bone die adds a die");
        A(R.ScrapFloor(6) == 5 && R.ScrapFloor(4) == 25, "scrap per act");
        // 18층 끝까지 예외 없이 (승률 아님)
        int deep = 0; for (int seed = 1; seed <= 3; seed++) deep = Math.Max(deep, Play(seed, true));
        Debug.Log("ACTS deepest stage reached (3 seeds, 6/6/6 bot): " + deep);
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
        Debug.Log($"TUT after t3: hp={S.hp} cd0={S.cols[0][0].cd} cd1={S.cols[1][0].cd} lane2={string.Join(",", S.cols[2].Select(m => m.t))} (tutorial.md says hp 50, both slimes cd 1)");
        A(S.hp == 50 && S.cols[0][0].cd == 1 && S.cols[1][0].cd == 1 && S.cols[2].Count == 1 && S.cols[2][0].t == "imp", "tut t3 enemy: hp " + S.hp);
    }

    // 등급: 1막 제안에서 전설은 드물고(목표 5%), 3막에선 늘어난다
    static void Rarity()
    {
        int[] Share(int stage) { var c = new int[3]; for (int s = 1; s <= 400; s++) { var S = R.NewGame(s); S.stage = stage; foreach (var r in R.Offer(S)) c[R.Rarity(r.id)]++; } return c; }
        var a1 = Share(0); var a3 = Share(12); int n1 = a1.Sum(), n3 = a3.Sum();
        A(a1[2] * 100 < n1 * 10 && a1[2] > 0 && a1[0] > a1[1], "rarity act1 " + string.Join(",", a1));
        A(a3[2] * n1 > a1[2] * n3, "rarity grows by act " + string.Join(",", a3));
        A(R.RELICS.Count(r => R.Rarity(r.id) == 2) >= 3, "enough legendaries");
    }

    // 2026-12-17 증강 7종
    static void NewRelics()
    {
        var S = One(C(L("bat", "bat", "bat")), "allin"); S.dice = D((6, 0), (6, 0), (5, 0)); R.ResolvePlayer(S); int a1 = S.cols[0].Count;
        S = One(C(L("bat", "bat", "bat"))); S.dice = D((6, 0), (6, 0), (5, 0)); R.ResolvePlayer(S); A(a1 < S.cols[0].Count, "allin pierces");
        S = One(C(L("bat", "bat", "bat"), L("bat")), "allin"); S.dice = D((6, 0), (6, 0), (5, 1)); R.ResolvePlayer(S); A(S.cols[0].Count == 2, "allin needs one slot");
        S = One(C(L("bat"), L("orc")), "ricochet"); S.cols[0][0].hp = 2; S.dice = D((6, 0)); var ev = R.ResolvePlayer(S);
        A(S.cols[1][0].hp == S.cols[1][0].max - 4 && ev.Any(e => e.k == "bounce" && e.v == 1), "ricochet " + S.cols[1][0].hp);
        S = One(C(L("bat"), L("orc"))); S.cols[0][0].hp = 2; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.cols[1][0].hp == S.cols[1][0].max, "no ricochet without relic");
        S = One(C(L("orc")), "buckler"); S.dice = D((1, 0), (2, 0), (5, T0), (2, DF)); A(R.BlockPreview(S) == 5, "buckler preview"); R.ResolvePlayer(S); A(S.block == 5, "buckler block " + S.block);
        S = One(C(L("rune")), "nearrune"); S.cols[0][0].rune = 3; S.dice = D((4, 0), (4, 0)); A(R.RuneOk(S, 0, 3) && R.ProjDmg(S, 0) > 0, "nearrune preview"); R.ResolvePlayer(S); A(S.cols[0][0].rune == 0 && S.cols[0][0].hp < S.cols[0][0].max, "nearrune breaks");
        S = One(C(L("rune"))); S.cols[0][0].rune = 3; S.dice = D((4, 0)); A(!R.RuneOk(S, 0, 3), "rune exact without relic");
        S = One(C(L("slime")), "sandbag"); S.cols[0][0].cd = 9; S.block = 9; R.ResolveEnemies(S); A(S.carry == 4, "sandbag carry"); R.StartTurn(S); A(S.block == 4 && S.carry == 0, "sandbag start block " + S.block);
        S = One(C(L("slime")), "sandbag"); S.cols[0][0].cd = 9; S.block = 40; R.ResolveEnemies(S); A(S.carry == 10, "sandbag cap");
        S = One(C(L("slime")), "breath"); S.rerolls = 2; S.dice = D((1, T0)); A(R.BlockPreview(S) == 4, "breath preview"); R.ResolvePlayer(S); A(S.block == 4, "breath block");
        S = One(C(L("bat"), L("bat")), "loot"); S.dice = D((6, 0), (6, 1)); R.ResolvePlayer(S); A(S.loot == 1, "loot armed"); int n0 = R.Ch(S).dice; R.StartTurn(S); A(S.dice.Count == n0 + 1 && S.dice.Last().bonus && S.loot == 0, "loot die");
        S = One(C(L("bat"), L("orc")), "loot"); S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.loot == 0, "loot needs 2 kills");
    }

    // DK_ALL=1: 18층 측정. ① 봇 수정만 ② +성긴 판 ③ +인플레이션 ④ +새 몬스터. 목표 P(>=6) 40~50% / P(>=12|>=6) ~50% / P(18|>=12) ~40%
    static void Bot18(int N)
    {
        string[] NEW = { "thief", "brute", "paladin", "ironclad" }; int[] oldStart = { 6, 7, 8, 9, 11, 9 };
        var sv = R.STAGES.Select(g => (g.cols, g.start, g.wide, g.pool)).ToArray();
        BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight"; BotFaces = null;
        for (int mode = 0; mode < 4; mode++)
        {
            for (int i = 6; i < 18; i++) { var g = R.STAGES[i]; bool w = mode >= 1, m = mode >= 3; g.cols = w ? sv[i].cols : 5; g.start = w ? sv[i].start : oldStart[i % 6]; g.wide = w ? sv[i].wide : 0; g.pool = m ? sv[i].pool : sv[i].pool.Where(t => !NEW.Contains(t)).ToArray(); }
            R.Inflate = mode >= 2;
            var hist = new int[19]; for (int s = 1; s <= N; s++) hist[Play(s * 7919, true)]++;
            int a = hist.Skip(6).Sum(), b = hist.Skip(12).Sum();
            Debug.Log($"BOT18 mode={mode} n={N} hist: {string.Join(" ", hist)}  P(>=6)={a * 100 / N}% P(>=12|>=6)={(a == 0 ? 0 : b * 100 / a)}% P(18|>=12)={(b == 0 ? 0 : hist[18] * 100 / b)}%");
        }
        R.Inflate = true; for (int i = 0; i < 18; i++) { var g = R.STAGES[i]; (g.cols, g.start, g.wide, g.pool) = sv[i]; }
    }

    // 2026-12-17b: 임시 주사위, 새 몬스터 4종, 성긴 판, 유물 교체 (design/batch-1217b-rules.md §7)
    static void Batch1217b()
    {
        // 서리: 그 열은 위협 0, 적 턴에 체력·대기 그대로
        var S = One(C(L("slime"))); S.cols[0][0].cd = 1; S.dice = new List<Die> { new Die { v = 3, at = 0, kind = "ice" } };
        A(R.IceAt(S, 0) && R.Threat(S) == 0, "ice threat 0"); int hp0 = S.hp; var ev = R.ResolveEnemies(S); A(S.hp == hp0 && S.cols[0][0].cd == 1 && ev.Any(e => e.k == "ice"), "ice freezes lane");
        S.dice[0].at = R.Tray; A(!R.IceAt(S, 0) && R.Threat(S) == 3, "ice off lane");
        // 되감기: 턴당 1회만 회복
        S = One(C(L("orc"))); R.TakeDie(S, "reset"); R.StartTurn(S); A(S.dice.Last().kind == "reset" && S.dice.Count == 4, "reset die added");
        R.Reroll(S); A(S.rerolls == 1, "reset no refill yet"); R.Reroll(S); A(S.rerolls == 2 && S.rewound, "reset refills on last reroll");
        R.Reroll(S); R.Reroll(S); A(S.rerolls == 0, "reset once per turn"); R.StartTurn(S); A(S.rerolls == 2 && !S.rewound, "reset resets next turn");
        S.dice.Last().locked = true; R.Reroll(S); R.Reroll(S); A(S.rerolls == 0, "reset die must roll to refill");
        // 꼬마·큰 주사위 범위, 만료 뒤 복귀
        foreach (var (kd, lo) in new[] { ("low", 1), ("high", 4) })
        {
            S = One(C(L("orc"))); R.TakeDie(S, kd); R.StartTurn(S);
            for (int k = 0; k < 200; k++) { S.rerolls = 2; R.Reroll(S); int v = S.dice.Last().v; A(v >= lo && v <= lo + 2 && S.dice.Last().mark == null, kd + " range " + v); }
        }
        S = One(C(L("orc"))); R.TakeDie(S, "ice"); for (int t = 0; t < 5; t++) { R.StartTurn(S); A(S.dice.Count == 4, "temp die on turn " + t); }
        R.StartTurn(S); A(S.dice.Count == 3 && S.tdie == null, "temp die expired");
        // 잠금: 저주 제외 최고 눈 하나, 한 턴뿐
        S = One(C(L("thief"))); S.cols[0][0].cd = 1; ev = R.ResolveEnemies(S); A(S.bind && ev.Any(e => e.k == "bind"), "thief binds");
        S.curse = 1; R.StartTurn(S); var cand = S.dice.Skip(1).ToList(); var hi = cand.First(d => d.v == cand.Max(x => x.v));
        A(!S.bind && S.dice.Count(d => d.bound) == 1 && hi.bound && !S.dice[0].bound && !R.CanUse(hi) && !R.CanReroll(hi), "bind highest non-curse");
        R.StartTurn(S); A(!S.dice.Any(d => d.bound), "bind lasts one turn");
        // 도발: 옆 열은 절반 (미리보기 = 실제), 도발 열은 온전
        S = One(C(L("brute"), L("orc"))); R.StartTurn(S); S.dice = D((6, 0), (6, 1)); S.block = 0;
        A(S.taunt[0] && !S.taunt[1] && R.ProjDmg(S, 0) == 6 && R.ProjDmg(S, 1) == 3, "taunt preview"); R.ResolvePlayer(S);
        A(S.cols[0][0].hp == 12 && S.cols[1][0].hp == 21, "taunt actual " + S.cols[0][0].hp + "/" + S.cols[1][0].hp);
        // 보호막: 첫 타 0, 둘째 타 피해, 미리보기 0
        S = One(C(L("paladin"))); S.dice = D((5, 0)); A(S.cols[0][0].shield && R.ProjDmg(S, 0) == 0, "shield preview 0");
        ev = R.ResolvePlayer(S); A(S.cols[0][0].hp == 8 && !S.cols[0][0].shield && ev.Any(e => e.k == "shield"), "shield absorbs first hit");
        A(R.ProjDmg(S, 0) == 5, "shield gone preview"); R.ResolvePlayer(S); A(S.cols[0][0].hp == 3, "shield second hit");
        S = One(C(L("paladin"))); S.cols[0][0].armor = 9; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].shield && S.cols[0][0].hp == 8, "armor-zero hit does not strip");
        // 갑옷: 4는 튕김, 9는 4 → 깨져서 다음 4는 4
        S = One(C(L("ironclad"))); S.dice = D((4, 0)); ev = R.ResolvePlayer(S); A(S.cols[0][0].hp == 12 && S.cols[0][0].armor == 5 && ev.Any(e => e.k == "armor"), "ironclad bounces 4");
        S.dice = D((6, 0), (3, 0)); A(R.ProjDmg(S, 0) == 4, "ironclad 9 preview"); ev = R.ResolvePlayer(S); A(S.cols[0][0].hp == 8 && S.cols[0][0].armor == 0 && ev.Any(e => e.k == "crack"), "ironclad cracks");
        S.dice = D((4, 0)); A(R.ProjDmg(S, 0) == 4, "ironclad then 4"); R.ResolvePlayer(S); A(S.cols[0][0].hp == 4, "ironclad broken takes 4");
        // 성긴 판: 시작 찬 열 ≤ wide, 증원 내내 ≤ wide (흑마법 열 제외)
        for (int st = 6; st < 18; st++) for (int seed = 1; seed <= 30; seed++)
            {
                S = R.NewGame(seed); S.stage = st; R.StartStage(S); int w = R.STAGES[st].wide;
                A(S.cols.Count(c => c.Count > 0) <= w, $"sparse start {seed}/{st}");
                for (int t = 0; t < 40; t++)
                {
                    int f = Enumerable.Range(0, S.cols.Count).FirstOrDefault(c => c != S.bossCol && S.cols[c].Count > 0 && !R.Dark(S.cols[c][0].t) && !R.Held(S, c)); if (S.cols[f].Count > 0 && f != S.bossCol) S.cols[f].RemoveAt(0);
                    R.DropReinf(S, new List<Ev>());
                    A(S.cols.Count(c => c.Count > 0 && !c.Any(m => R.Dark(m.t))) <= w, $"sparse reinf {seed}/{st}/{t}");
                }
            }
        // 유물 교체
        S = R.NewGame(1); S.relics.Clear(); R.PickRelic(S, "grail"); R.PickRelic(S, "echo"); int mx = S.max;
        A(R.SwapRelic(S, "grail", "mirror") && S.max == mx - 15 && S.hp == S.max && !S.relics.Contains("grail") && S.relics.Contains("mirror"), "swap grail");
        A(!Enumerable.Range(0, 60).Any(_ => R.Offer(S).Any(o => o.id == "grail")), "tossed not offered again");
        A(!R.SwapRelic(S, "crown", "iron"), "swap unowned refused");
        var H = R.NewGame(3, new Loadout { ch = "hunter" }); A(!R.SwapRelic(H, "hmark", "echo") && H.relics.Contains("hmark") && !H.relics.Contains("echo"), "unique relic refused");
        S = R.NewGame(1); S.relics.Clear(); R.PickRelic(S, "pouch"); S.keep = 4; R.SwapRelic(S, "pouch", "echo"); A(S.keep == 0, "swap pouch clears keep");
        A(R.DieOffer(R.NewGame(1)) == R.DIE_KINDS[0], "die offer");
    }

    static void Bot(int N)
    {
        var f = Environment.GetEnvironmentVariable("DK_FACES"); BotFaces = string.IsNullOrEmpty(f) ? null : f.Select(ch => ch - '0').ToArray(); // 예: DK_FACES=333, 644
        BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight";
        var hist = new int[7]; for (int s = 1; s <= N; s++) hist[Play(s * 7919)]++;
        Debug.Log($"BOT relic={StartRelic ?? "offer"} char={BotChar} faces={f ?? "666"} floors(0=died on 1 … 6=clear): {string.Join(" ", hist)}  win {hist[6] * 100 / N}%  turns/floor {Turns()}");
        A(hist[0] < N * .1, "floor 1 too hard");
    }
}
