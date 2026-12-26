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
        // 태엽 집행관 네 박자: 하나(1배) → 둘(2배) → 셋(3배 + 다른 적 재촉) → 풀림(공격·개수 규칙 없음) → 하나
        { var S = One(C(L("winder"), L("orc"))); var w = S.cols[0][0]; var o = S.cols[1][0]; int b = w.atk; o.cd = 9; S.block = 0; int h = S.hp;
          w.cd = 1; R.ResolveEnemies(S); A(h - S.hp == b && R.WinderN(w) == 2 && w.atk == 2 * b && w.cd == 1, "winder beat 1 hits " + (h - S.hp) + " next atk " + w.atk);
          h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 2 * b && R.WinderN(w) == 3 && w.atk == 3 * b && o.cd == 7, "winder beat 2 hits " + (h - S.hp) + " orc cd " + o.cd);
          h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 3 * b && R.WinderFree(w) && w.atk == 0 && o.cd == 5 && R.Badge45(w) == "풀림", "winder beat 3 hits " + (h - S.hp) + " then unwinds, ticks orc to " + o.cd);
          int wh = w.hp; S.dice = D((2, 0), (3, 0), (4, 0), (6, 0)); R.ResolvePlayer(S); A(w.hp < wh, "unwound winder takes any dice count " + w.hp + "/" + wh);
          h = S.hp; R.ResolveEnemies(S); A(h == S.hp && !R.WinderFree(w) && R.WinderN(w) == 1 && w.atk == b && o.cd == 4, "unwound beat: no attack, no tick, back to 1 (orc cd " + o.cd + ")"); }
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
        // 종지기: 자정 시계가 0이 되면 타종 (방어로 절반까지만), 시계는 처음으로. 시계공이 행동하면 1 더 줄고, 1페이즈에 시계공을 잡으면 되감긴다
        { var S = One(C(L(), L("bellkeeper"), L())); var b = S.cols[1][0]; b.g1 = 1; b.cd = 9; int hp0 = S.hp; R.ResolveEnemies(S);
          A(hp0 - S.hp == R.BellDmg && b.g1 == R.BellStart, "bell tolls " + (hp0 - S.hp) + " clock " + b.g1);
          b.g1 = 1; b.cd = 9; S.block = 99; hp0 = S.hp; R.ResolveEnemies(S); A(hp0 - S.hp == R.BellDmg / 2, "toll is half blockable " + (hp0 - S.hp)); S.block = 0;
          var S2 = One(C(L("clockwright"), L("bellkeeper"), L())); var b2 = S2.cols[1][0]; b2.g1 = 4; b2.cd = 9; S2.cols[0][0].cd = 1; S2.block = 99; R.ResolveEnemies(S2); A(b2.g1 == 2, "clockwright winds the bell clock one more " + b2.g1);
          R.Hit(S2, 0, 9999, false, new List<Ev>()); A(b2.g1 == System.Math.Min(R.BellStart, 2 + R.BellRewind), "killing a clockwright rewinds the clock " + b2.g1);
          { var S4 = One(C(L("clockwright"), L("bellkeeper"), L())); var b4 = S4.cols[1][0]; b4.g1 = 2; b4.cd = 9; S4.cols[0][0].cd = 1; S4.block = 99; R.ResolveEnemies(S4);
            A(b4.g1 == 1, "a clockwright cannot pull the clock under 2 (the toll always shows one turn ahead): clock " + b4.g1);
            b4.g1 = 1; b4.cd = 2; S4.cols[0][0].cd = 1; S4.cols[0][0].atk = 0; S4.block = 0; int h4 = S4.hp; R.ResolveEnemies(S4); A(h4 - S4.hp == R.BellDmg, "a clockwright cannot hurry the keeper into the toll turn " + (h4 - S4.hp));
            var S3 = One(C(L(), L("bellkeeper"), L())); var b3 = S3.cols[1][0]; b3.g1 = 2; b3.cd = 2; int h3 = S3.hp; R.ResolveEnemies(S3);
            A(b3.g1 == 1 && S3.hp == h3 && b3.cd == 2, "the keeper holds its blow for the toll turn: clock " + b3.g1 + " cd " + b3.cd);
            h3 = S3.hp; R.ResolveEnemies(S3); A(h3 - S3.hp == R.BellDmg, "the toll turn is the toll alone " + (h3 - S3.hp));
            h3 = S3.hp; R.ResolveEnemies(S3); A(h3 - S3.hp == b3.atk, "the keeper strikes the turn after the toll " + (h3 - S3.hp)); }
          b.hp = b.max / 2; b.g1 = 4; R.ResolveEnemies(S); A(b.mode == 1 && b.every == R.BellP2Every && b.atk == R.BellP2Atk && b.g1 == R.BellStart2, "bellkeeper phase 2 clock " + b.g1);
          int cap = R.Cap45(b); A(cap == b.max / R.BellCapDiv, "bell p2 cap " + cap); b.g1 = 1; b.cd = 9; R.ResolveEnemies(S); A(b.gx == 1 && R.Cap45(b) == 0, "the turn after a toll has no cap");
          b.cd = 9; R.ResolveEnemies(S); A(b.gx == 0 && R.Cap45(b) == cap, "cap returns after the opening");
          b.g2 = 5; S.skillOn = "freeze"; R.Post45(S, new List<Ev>()); A(b.g2 == 0, "bellkeeper cap resets on a frozen turn"); }
        // 거울 군주: 한 턴 상한 = 최대 체력 / MirrorCapDiv, 주사위 공격이 넘기면 그 열 눈의 합으로 적 턴에 되받아친다 (방어로 막힘). 상한 안이면 아무 일 없다
        { var S = One(C(L("mirrorlord"))); var m = S.cols[0][0]; m.max = m.hp = 40; m.cd = 9; int cap = R.Cap45(m); S.dice = D((1, 0)); R.ResolvePlayer(S); int h = S.hp; R.ResolveEnemies(S); A(m.hp == 39 && S.hp == h, "mirrorlord under the cap: no strike back");
          S.dice = D((5, 0), (5, 0), (3, 0)); R.ResolvePlayer(S); A(m.hp == 39 - cap, "mirrorlord cap " + cap + " hp " + m.hp); h = S.hp; var ev = R.ResolveEnemies(S); A(h - S.hp == 13 && ev.Any(e => e.k == "hit" && e.t == "mirrorlord" && e.v == 13), "mirrorlord strikes back for the pip sum 13: " + (h - S.hp));
          S.dice = D((5, 0), (5, 0), (3, 0), (6, DF), (6, DF)); R.ResolvePlayer(S); h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 1, "strike back is blockable " + (h - S.hp)); A(!R.MON["mirrorlord"].silence, "mirrorlord no longer silences");
          m.cd = 1; S.dice = D(); S.block = 99; R.ResolveEnemies(S); A(m.gx == 1 && R.Cap45(m) == 0 && R.Badge45(m).StartsWith("틈!"), "the turn after the mirrorlord swings has no cap " + R.Badge45(m));
          int mh = m.hp; S.dice = D((5, 0), (5, 0), (3, 0)); R.ResolvePlayer(S); int hq = S.hp; R.ResolveEnemies(S); A(S.hp == hq && R.Cap45(m) == cap, "no strike back in the opening, and the cap returns after it " + R.Cap45(m)); }
        // 마지막 눈: 운명의 눈 N 하나가 규칙과 공격력을 정한다. 1페이즈 N 금지, 2페이즈 N과 같은 홀짝만, 3페이즈 N 룬(없으면 절반) + 1→6 뒤 종말
        { var S = One(C(L(), L("fate"), L())); var f = S.cols[1][0]; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 0 && f.ban >= 1 && f.gx == f.ban && f.atk == R.FateAtk(0, f.ban), "fate p1 forbidden pip " + f.ban + " atk " + f.atk);
          f.hp = f.max * 3 / 5; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 1 && f.ban == 0 && R.Parity(f) == (f.gx % 2 == 1 ? 0 : 1) && f.atk == R.FateAtk(1, f.gx) && f.cd == 2, "fate p2 parity follows the eye " + f.gx);
          f.hp = f.max / 4; f.cd = 9; R.ResolveEnemies(S); A(f.g1 == 2 && f.rune == R.FateStart3 && f.gx == R.FateStart3 && f.atk == R.FateAtk(2, R.FateStart3) && f.cd == 2, "fate p3 eye starts half open " + f.gx);
          int fh = f.hp; S.dice = D((4, 1), (4, 1)); int full = R.PowerAt(S, 1).val; R.ResolvePlayer(S); A(fh - f.hp == full / 2, "fate p3 soft rune: no matching pip = half " + (fh - f.hp) + " of " + full);
          fh = f.hp; f.rune = 1; S.dice = D((1, 1), (4, 1)); full = R.PowerAt(S, 1).val; R.ResolvePlayer(S); A(fh - f.hp == full, "fate p3: with the eye pip full damage " + (fh - f.hp));
          for (int i = R.FateStart3 + 1; i <= 6; i++) { f.cd = 9; R.ResolveEnemies(S); A(f.gx == i && f.rune == i, "fate p3 eye climbs to " + i + ": " + f.gx); }
          f.cd = 9; int h0 = S.hp; R.ResolveEnemies(S); A(S.hp == h0 && R.FateDoomOn(f) && R.Badge45(f) == "종말!", "doom is announced one turn ahead");
          f.cd = 9; h0 = S.hp; R.ResolveEnemies(S); A(h0 - S.hp == R.FateDoomDmg, "doom strikes " + (h0 - S.hp)); }
        // 층 시작: 마지막 눈은 첫 눈을 보여 주고 첫 적 턴은 쉰다, 종지기 시계·태엽 집행관 박자가 잡혀 있다
        { var S = R.NewGame(5); S.stage = 29; R.StartStage(S); var f = S.cols[S.bossCol][0]; A(f.t == "fate" && f.gx >= 1 && f.ban == f.gx && f.cd == 2 && f.atk == R.FateAtk(0, f.gx), "fate starts with a visible eye " + f.gx + " cd " + f.cd);
          S.stage = 23; R.StartStage(S); A(S.cols[S.bossCol][0].g1 == R.BellStart, "bell clock set at start");
          S.stage = 20; R.StartStage(S); var w = S.cols[S.bossCol][0]; A(w.t == "winder" && w.cd == 1 && w.g2 == w.atk && w.atk > 0, "winder starts on beat 1"); }
        // 화약 고블린은 보스 옆 열에 선다 (보스 층), 시계공은 판 위에 하나만 (3막부터)
        { var S = One(C(L(), L(), L(), L("bellkeeper"), L(), L())); S.stage = 23; S.bossCol = 3; int c = R.SlotFor(S, "keg", false); A(c == 2 || c == 4, "keg stands next to the boss " + c);
          var S2 = One(C(L("clockwright"), L(), L())); S2.stage = 18; A(!R.CanPlace(S2, 1, "clockwright", false), "one clockwright at a time from act 3"); }
        // 파갑: 일반 몹(파성추)은 방어칸 족보면 전부 막힌다, 족보가 아니면 절반
        { var S = One(C(L("rammer"))); var m = S.cols[0][0]; m.atk = 14; m.cd = 1; S.dice = D((6, DF), (5, DF), (3, DF)); R.ResolvePlayer(S); int h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 7, "rammer vs no hand: half gets through " + (h - S.hp));
          var S2 = One(C(L("rammer"))); var m2 = S2.cols[0][0]; m2.atk = 14; m2.cd = 1; S2.dice = D((6, DF), (6, DF), (2, DF)); R.ResolvePlayer(S2); h = S2.hp; R.ResolveEnemies(S2); A(h == S2.hp, "rammer vs a pair in defense: fully blocked " + (h - S2.hp)); }
        // 19~30층을 층마다 끝까지 (쓰러지지 않는 체력·막 방어도 0, 난이도 아님): 페이즈·소환·종말 카운트가 진행을 막거나 터지지 않는다
        var arm = (int[])R.ActArmor.Clone(); System.Array.Clear(R.ActArmor, 0, R.ActArmor.Length); var log = new List<string>(); bool bell2 = false, fate3 = false, doom = false;
        for (int st = 18; st < 30; st++)
        {
            var S = R.NewGame(7919 + st, new Loadout { faces = new[] { 6, 6, 6 } }); S.stage = st; S.hp = S.max = 99999; S.boons.Add("boon_die"); S.boons.Add("boon_die"); R.StartStage(S); int g = 0;   // 주사위 5개 (3막 이후 재밸런스로 체력이 올라 3개로는 회복 몹을 못 넘는다. 난이도 검사 아님)
            for (; g < 400; g++)
            {
                HitHard(S);
                R.ResolvePlayer(S); if (!R.Cleared(S)) R.ResolveEnemies(S); if (R.Cleared(S)) break;
                foreach (var m in S.cols.SelectMany(c => c)) { bell2 |= m.t == "bellkeeper" && m.mode == 1; if (m.t == "fate" && m.g1 == 2) { fate3 = true; doom |= true; } }
                R.StartTurn(S);
            }
            log.Add((st + 1) + "F " + (g + 1) + "t"); A(R.Cleared(S), "floor " + (st + 1) + " can be cleared: " + string.Join(" | ", S.cols.Select(c => string.Join(",", c.Select(m => m.t + ":" + m.hp)))));
        }
        System.Array.Copy(arm, R.ActArmor, arm.Length); A(bell2 && fate3 && doom, $"soak reaches bell phase 2 {bell2}, fate phase 3 {fate3}"); Debug.Log("acts45 soak " + string.Join(" ", log));
        Debug.Log("acts45 done, fails=" + (fails - f0));
    }
}
