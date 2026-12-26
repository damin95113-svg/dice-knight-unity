// 옛 4·5막 몹 기믹 규칙 (Core/Acts45.cs). 4·5막 자체는 2026-12-26 폐지: 18층이 마지막 층, 그 엘리트·보스는 없다
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    // 방어 없이 가장 많이 깎는 한 열 공격 (Best는 위협이 크면 방어만 해서 끝이 안 난다)
    static void HitHard(State S)
    {
        int n = S.dice.Count, bc = 0, bm = 0; long low = long.MaxValue;
        for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0 && !R.Held(S, c)) for (int k = 1; k < 1 << n; k++)
        {
            var T = R.Clone(S); for (int i = 0; i < n; i++) if ((k >> i & 1) == 1 && R.CanUse(T.dice[i])) T.dice[i].at = c;
            R.ResolvePlayer(T); long left = T.cols.Sum(x => x.Sum(m => m.hp * (m.Def.elite || m.Def.boss ? 30L : 10L) + R.Plates(m) * 60L + (m.shield ? 1 : 0) + (m.rune > 0 ? 1 : 0))); if (left < low) { low = left; bc = c; bm = k; }   // 엘리트·보스 우선, 겹방패도 진척으로 (3막 이후 재밸런스)
        }
        for (int i = 0; i < n; i++) if ((bm >> i & 1) == 1 && R.CanUse(S.dice[i])) S.dice[i].at = bc;
    }

    static void Acts45Tests()
    {
        int f0 = fails;
        A(R.STAGES.Length == 18 && R.Act(17) == 2 && !R.Endless(17) && R.Endless(18), "18 stages, endless from 19F " + R.STAGES.Length);
        A(R.STAGES[17].boss != null && R.MON[R.STAGES[17].boss].boss && R.EndlessBoss.Length == 3, "act 3 boss is the last boss, endless cycles three bosses");
        foreach (var id in new[] { "winder", "bellkeeper", "mirrorlord", "fate", "watch_warden", "powder_chief", "rift_lord", "fissure", "crusher", "plate_warden", "twin_star" }) A(!R.MON.ContainsKey(id), "act 4·5 elite/boss removed: " + id);
        foreach (var a in new[] { R.NormHpX.Length, R.NormAtkX.Length, R.EliteHp.Length, R.BossHp.Length, R.AtkFixMul.Length, R.ActAtkX.Length, R.ActHpX.Length, R.MinDmgFrac.Length, R.QueueTick.Length }) A(a == 3, "per-act tables have three columns " + a);
        // 무한 탑 (19층~): 막별 표는 3막 칸을 쓰고, 층이 서고 몹이 만들어진다
        for (int st = 18; st < 42; st++) for (int seed = 1; seed <= 6; seed++)
            { var S = R.NewGame(seed); S.stage = st; S.endless = true; R.StartStage(S); A(S.cols.Sum(c => c.Count) > 0, "endless floor builds " + (st + 1)); }
        A(R.Stage(23).boss == "lich" && R.Stage(29).boss == "archmage" && R.Stage(35).boss == "blindking" && R.Stage(41).boss == "lich", "endless boss cycle " + R.Stage(23).boss + " " + R.Stage(29).boss + " " + R.Stage(35).boss);
        foreach (var id in R.MON.Keys) for (int st = 18; st < 30; st++) { var m = R.Mk(id, st, null); A(m.hp > 0 && m.atk >= 0, "endless Mk " + id + " " + (st + 1)); }

        // 홀짝 점쟁이: 홀(mode 0)이면 짝수 눈이 섞인 공격은 튕긴다, 행동하면 뒤집힌다
        { var S = One(C(L("oddeye"))); int h = S.cols[0][0].hp; S.dice = D((2, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h, "oddeye odd: 2 bounces");
          S.dice = D((3, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h - 3, "oddeye odd: 3 hits " + S.cols[0][0].hp);
          S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.cols[0][0].mode == 1 && R.Badge45(S.cols[0][0]) == "짝", "oddeye flips on action"); }
        // 방벽 석상: 한 턴 피해 상한 = 최대 체력 절반 (적 턴 끝에 초기화)
        { var S = One(C(L("bulwark"))); var m = S.cols[0][0]; int cap = (m.max + 1) / 2; m.armor = 0; S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S);
          A(m.hp == m.max - cap, "bulwark caps a turn's damage at " + cap + " (hp " + m.hp + ")");
          S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == m.max - cap, "bulwark cap shared in the turn");
          m.cd = 9; R.ResolveEnemies(S); A(m.g2 == 0, "bulwark cap resets after enemy turn"); }
        // 화약 고블린: 잡히면 양옆 앞 적에게 자기 최대 체력 절반
        { var S = One(C(L("orc"), L("keg"), L("orc"))); int bv = R.KegBlastOf(), h = S.cols[0][0].hp; S.cols[0][0].hp = S.cols[0][0].max = S.cols[2][0].hp = S.cols[2][0].max = h = bv + 20; S.dice = D((6, 1), (6, 1), (6, 1)); R.ResolvePlayer(S);
          A(S.cols[1].Count == 0 && S.cols[0][0].hp == h - bv && S.cols[2][0].hp == h - bv, "keg blasts neighbours for " + bv); }
        // 거울 기사: 넘친 피해를 되돌린다 (방어 먼저, 최대 10), 퍼펙트면 없음
        { var S = One(C(L("mirror"))); S.cols[0][0].hp = 2; S.block = 1; S.dice = D((6, 0)); R.ResolvePlayer(S);
          A(S.cols[0].Count == 0 && S.hp == 50 - 3, "mirror reflects overkill 4 minus block 1 " + S.hp);
          var S2 = One(C(L("mirror"))); S2.cols[0][0].hp = 1; S2.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S2); A(S2.hp == 50 - R.MirrorMax, "mirror reflect capped " + S2.hp); }
        // 시계공: 행동하면 다른 앞줄 적 대기 −1 (최소 1)
        { var S = One(C(L("clockwright"), L("orc"), L("bat"))); S.cols[0][0].cd = 1; S.cols[1][0].cd = 4; S.cols[2][0].cd = 3; R.ResolveEnemies(S);
          A(S.cols[1][0].cd == 2 && S.cols[2][0].cd == 1, "clockwright ticks others " + S.cols[1][0].cd + "," + S.cols[2][0].cd); }
        // 파쇄병: 공격하는 적 턴에 방어칸 가장 낮은 주사위가 빠진다
        { var S = One(C(L("breaker"))); var m = S.cols[0][0]; m.cd = 1; S.dice = D((2, DF), (5, DF)); R.ResolvePlayer(S); int blk = S.block; A(blk == 7, "def 7 " + blk);
          var ev = R.ResolveEnemies(S); A(ev.Any(e => e.k == "crush" && e.v == 2), "breaker crushes the lowest defense die (2)");
          var S2 = One(C(L("breaker"))); S2.cols[0][0].cd = 3; S2.dice = D((2, DF)); R.ResolvePlayer(S2); A(!R.ResolveEnemies(S2).Any(e => e.k == "crush"), "breaker idle: no crush");
          var S3 = One(C(L("breaker"))); S3.cols[0][0].cd = 1; S3.dice = D((2, DF), (5, DF)); R.ResolvePlayer(S3); S3.skillOn = "confuse"; R.Pre45(S3, new List<Ev>()); A(S3.block == 7, "confused breaker: no crush " + S3.block); }
        // 감시의 눈: 다시 굴릴 때마다 대기 −1 (최소 1)
        { var S = One(C(L("watcher"))); S.cols[0][0].cd = 4; S.rerolls = 2; S.dice = D((1, T0), (2, T0)); R.Reroll(S); A(S.cols[0][0].cd == 3, "watcher cd -1 on reroll " + S.cols[0][0].cd); }
        // 매복 암살자: 뒤에서 기다리다 맨 앞에 서면 대기 1
        { var S = One(C(L("bat", "ambusher"))); S.cols[0][1].cd = 4; S.cols[0][0].cd = 9; R.ResolveEnemies(S); A(S.cols[0][1].g1 == 1, "ambusher arms behind");
          S.dice = D((6, 0), (6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.cols[0].Count == 1 && S.cols[0][0].t == "ambusher" && S.cols[0][0].cd == 1, "ambusher strikes next turn on arrival " + (S.cols[0].Count > 0 ? S.cols[0][0].cd : -1)); }
        // 시계공은 판 위에 하나만 (3막부터)
        { var S2 = One(C(L("clockwright"), L(), L())); S2.stage = 12; A(!R.CanPlace(S2, 1, "clockwright", false), "one clockwright at a time from act 3"); }
        // 기믹 배치 (표 stages.forms, Core/Placement.cs): 층 시작에 짠 배치 하나가 그대로 서고, 나머지 열은 앞줄 하나씩
        {
            int withForms = 0;
            for (int st = 0; st < R.STAGES.Length; st++)
            {
                var G = R.STAGES[st]; if (G.forms == null || G.forms.Length == 0) continue; withForms++;
                var seen = new HashSet<string>(); int hpSum = 0, nSum = 0, N = 60;
                for (int seed = 1; seed <= N; seed++)
                {
                    var S = R.NewGame(seed); S.stage = st; R.StartStage(S);
                    A(S.form != null && S.formMask != null, "form placed on floor " + (st + 1)); if (S.form == null) continue; seen.Add(S.form);
                    string f = G.forms.First(x => R.FormName(x) == S.form); var lanes = R.FormLanes(f); int at = System.Array.IndexOf(S.formMask, true);
                    string Got(int c) => string.Join(">", S.cols[c].Select(m => m.t));
                    string Want(int i) => string.Join(">", lanes[i].Split('>').Select(R.FormId));
                    bool fwd = true, rev = true;
                    for (int i = 0; i < lanes.Length; i++) { if (lanes[i] == "-") continue; if (at + i >= S.cols.Count || Got(at + i) != Want(i)) fwd = false; int j = lanes.Length - 1 - i; if (at + j >= S.cols.Count || at + j < 0 || Got(at + j) != Want(i)) rev = false; }
                    A(fwd || rev, "form lanes stand as authored on floor " + (st + 1) + " (" + S.form + ")");
                    for (int c = 0; c < S.cols.Count; c++) if (!S.formMask[c] && c != S.bossCol) A(S.cols[c].Count <= 1, "free lanes get one front mob at most, floor " + (st + 1) + " lane " + c + " has " + S.cols[c].Count);
                    hpSum += S.cols.Sum(c => c.Sum(m => m.hp)) + S.reinf.Sum(t => R.Mk(t, st, S).hp); nSum += S.cols.Sum(c => c.Count) + S.reinf.Count;
                }
                A(seen.Count == G.forms.Length, "every form shows up on floor " + (st + 1) + ": " + seen.Count + "/" + G.forms.Length);
                Debug.Log("FORMS floor " + (st + 1) + ": mobs " + (nSum / (double)N).ToString("0.0") + " total hp " + (hpSum / N));
            }
            A(withForms >= 8, "acts 2-3 normal floors carry formations: " + withForms);
            { var S = R.NewGame(1); S.stage = 12; R.StartStage(S); S.cols.Clear(); for (int i = 0; i < 3; i++) S.cols.Add(new List<Mon>()); S.bossCol = -1; S.hold = new bool[3];
              S.cols[0].Add(R.Mk("orc", 12, S)); S.cols[1].Add(R.Mk("keg", 12, S)); S.cols[2].Add(R.Mk("hex_weaver", 12, S)); S.cols[0][0].hp = S.cols[0][0].max = 400; S.cols[0][0].armor = 0; int e0 = S.cols[2][0].hp; S.cols[2][0].rune = 0; S.cols[2][0].armor = 0;
              S.cols[1][0].hp = 1; S.dice = D((6, 1)); R.ResolvePlayer(S);
              A(S.cols[0][0].hp == 400 - R.KegBlastLate, "act 3 keg blast on a normal mob = " + R.KegBlastLate + " (hp " + S.cols[0][0].hp + ")");
              A(S.cols[2][0].hp == e0 - R.KegBlastOf(), "act 3 keg blast on an elite stays " + R.KegBlastOf() + " (" + e0 + " -> " + S.cols[2][0].hp + ")"); }
            { var G = R.STAGES[12]; var keep = G.forms; G.forms = new[] { "t:oddeye|rat|oddeye*1" }; var S = R.NewGame(3); S.stage = 12; R.StartStage(S); G.forms = keep;
              var od = S.cols.Where(c => c.Count > 0 && c[0].t == "oddeye").Select(c => c[0].mode).OrderBy(x => x).ToArray(); A(od.Length == 2 && od[0] == 0 && od[1] == 1, "form suffix *1 sets the starting state (odd + even oddeye)"); }
        }
        // 파갑: 일반 몹(파성추)은 방어칸 족보면 전부 막힌다, 족보가 아니면 절반
        { var S = One(C(L("rammer"))); var m = S.cols[0][0]; m.atk = 14; m.cd = 1; S.dice = D((6, DF), (5, DF), (3, DF)); R.ResolvePlayer(S); int h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 7, "rammer vs no hand: half gets through " + (h - S.hp));
          var S2 = One(C(L("rammer"))); var m2 = S2.cols[0][0]; m2.atk = 14; m2.cd = 1; S2.dice = D((6, DF), (6, DF), (2, DF)); R.ResolvePlayer(S2); h = S2.hp; R.ResolveEnemies(S2); A(h == S2.hp, "rammer vs a pair in defense: fully blocked " + (h - S2.hp)); }
        Debug.Log("acts45 done, fails=" + (fails - f0));
    }
}
