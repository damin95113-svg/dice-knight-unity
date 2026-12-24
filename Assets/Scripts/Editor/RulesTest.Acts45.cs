// 4막·5막 (2026-12-22): 30층 표, 엘리트·보스 자리, 새 몹 기믹 규칙 (Core/Acts45.cs)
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
        A(R.STAGES.Length == 30, "30 stages " + R.STAGES.Length);
        A(R.STAGES[23].boss == "bellkeeper" && R.STAGES[29].boss == "fate" && R.MON["bellkeeper"].boss && R.MON["fate"].boss, "act 4·5 bosses");
        A(R.EliteOf(20) == "winder" && R.EliteOf(26) == "mirrorlord", "act 4·5 elites");
        A(R.Act(18) == 3 && R.Act(29) == 4 && !R.Endless(29) && R.Endless(30), "act index 3·4, endless from 31F");
        for (int st = 18; st < 30; st++) for (int seed = 1; seed <= 15; seed++)
            { var S = R.NewGame(seed); S.stage = st; R.StartStage(S); A(S.cols.Sum(c => c.Count) > 0, "act45 floor builds " + st); }
        A(R.Mk("goblin", 18, null).hp > R.Mk("goblin", 12, null).hp && R.Mk("goblin", 24, null).hp > R.Mk("goblin", 18, null).hp, "act 4·5 hp rises");
        A(R.Mk("fate", 29, null).hp > R.Mk("bellkeeper", 23, null).hp && R.Mk("bellkeeper", 23, null).hp > R.Mk("blindking", 17, null).hp, "final bosses get stronger");

        // 홀짝 점쟁이: 홀(mode 0)이면 짝수 눈이 섞인 공격은 튕긴다, 행동하면 뒤집힌다
        { var S = One(C(L("oddeye"))); int h = S.cols[0][0].hp; S.dice = D((2, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h, "oddeye odd: 2 bounces");
          S.dice = D((3, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h - 3, "oddeye odd: 3 hits " + S.cols[0][0].hp);
          S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.cols[0][0].mode == 1 && R.Badge45(S.cols[0][0]) == "짝", "oddeye flips on action"); }
        // 태엽 집행관: 주사위 정확히 N개 (처음 1, 행동마다 1→2→3)
        { var S = One(C(L("winder"))); int h = S.cols[0][0].hp; S.dice = D((3, 0), (3, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h, "winder N=1: two dice bounce");
          S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == h - 5, "winder N=1: one die hits");
          S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(R.WinderN(S.cols[0][0]) == 2, "winder cycles to 2"); }
        // 방벽 석상: 한 턴 피해 상한 = 최대 체력 절반 (적 턴 끝에 초기화)
        { var S = One(C(L("bulwark"))); var m = S.cols[0][0]; int cap = (m.max + 1) / 2; m.armor = 0; S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S);
          A(m.hp == m.max - cap, "bulwark caps a turn's damage at " + cap + " (hp " + m.hp + ")");
          S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == m.max - cap, "bulwark cap shared in the turn");
          m.cd = 9; R.ResolveEnemies(S); A(m.g2 == 0, "bulwark cap resets after enemy turn"); }
        // 화약 고블린: 잡히면 양옆 앞 적에게 자기 최대 체력 절반
        { var S = One(C(L("orc"), L("keg"), L("orc"))); int bv = S.cols[1][0].max / 2, h = S.cols[0][0].hp; S.dice = D((6, 1), (6, 1), (6, 1)); R.ResolvePlayer(S);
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
        // 종지기: 자정 시계가 0이 되면 타종 (방어 먼저), 시계는 처음으로
        { var S = One(C(L(), L("bellkeeper"), L())); var b = S.cols[1][0]; b.g1 = 1; b.cd = 9; int hp0 = S.hp; R.ResolveEnemies(S);
          A(hp0 - S.hp == R.BellDmg && b.g1 == R.BellStart, "bell tolls " + (hp0 - S.hp) + " clock " + b.g1);
          b.hp = b.max / 2; R.ResolveEnemies(S); A(b.mode == 1 && b.every == R.BellP2Every && b.atk == R.BellP2Atk, "bellkeeper phase 2");
          b.g2 = 5; S.skillOn = "freeze"; R.Post45(S, new List<Ev>()); A(b.g2 == 0, "bellkeeper cap resets on a frozen turn"); }
        // 마지막 눈: 1페이즈 금지 눈 = 운명의 눈, 체력 2/3·1/3 에서 페이즈 2·3, 3페이즈는 룬 + 종말 카운트
        { var S = One(C(L(), L("fate"), L())); var f = S.cols[1][0]; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 0 && f.ban >= 1 && f.atk == R.FateP1K * f.ban + R.FateP1Add, "fate p1 forbidden pip " + f.ban);
          f.hp = f.max * 3 / 5; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 1 && f.ban == 0 && R.Parity(f) >= 0, "fate p2 parity shield");
          f.hp = f.max / 4; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 2 && f.rune >= 1 && f.g2 == R.FateDoom - 1, "fate p3 rune + doom " + f.g2); }
        // 19~30층을 층마다 끝까지 (쓰러지지 않는 체력·막 방어도 0, 난이도 아님): 페이즈·소환·종말 카운트가 진행을 막거나 터지지 않는다
        var arm = (int[])R.ActArmor.Clone(); System.Array.Clear(R.ActArmor, 0, R.ActArmor.Length); var log = new List<string>(); bool bell2 = false, fate3 = false, doom = false;
        for (int st = 18; st < 30; st++)
        {
            var S = R.NewGame(7919 + st, new Loadout { faces = new[] { 6, 6, 6 } }); S.stage = st; S.hp = S.max = 99999; S.boons.Add("boon_die"); S.boons.Add("boon_die"); R.StartStage(S); int g = 0;   // 주사위 5개 (3막 이후 재밸런스로 체력이 올라 3개로는 회복 몹을 못 넘는다. 난이도 검사 아님)
            for (; g < 400; g++)
            {
                HitHard(S);
                R.ResolvePlayer(S); if (!R.Cleared(S)) R.ResolveEnemies(S); if (R.Cleared(S)) break;
                foreach (var m in S.cols.SelectMany(c => c)) { bell2 |= m.t == "bellkeeper" && m.mode == 1; if (m.t == "fate" && m.g1 == 2) { fate3 = true; doom |= m.g2 == 0; } }
                R.StartTurn(S);
            }
            log.Add((st + 1) + "F " + (g + 1) + "t"); A(R.Cleared(S), "floor " + (st + 1) + " can be cleared: " + string.Join(" | ", S.cols.Select(c => string.Join(",", c.Select(m => m.t + ":" + m.hp)))));
        }
        System.Array.Copy(arm, R.ActArmor, arm.Length); A(bell2 && fate3 && doom, $"soak reaches bell phase 2 {bell2}, fate phase 3 {fate3}, doom {doom}"); Debug.Log("acts45 soak " + string.Join(" ", log));
        Debug.Log("acts45 done, fails=" + (fails - f0));
    }
}
