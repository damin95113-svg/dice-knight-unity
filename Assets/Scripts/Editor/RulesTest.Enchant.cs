// 대장장이 주사위 인첸트 (사용자 2026-12-25, Core/Enchant.cs): 족보 주사위 수 세기, 다섯 효과, 구매
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void EnchantTests()
    {
        // 판: 열 셋에 단단한 오크 하나씩 (방어도·룬 없음, 공격 대기 길게)
        State Setup()
        {
            var S = R.NewGame(7); S.stage = 0; R.StartStage(S); S.reinf.Clear(); S.goldTurn = 0; S.hp = S.max = 999; S.block = 0; S.relics.Clear();
            foreach (var c in S.cols) c.Clear();
            for (int c = 0; c < 3 && c < S.cols.Count; c++) { var o = R.Mk("orc", 0, null); o.hp = o.max = 500; o.armor = 0; o.rune = 0; o.ban = 0; o.atk = 10; o.every = o.cd = 9; S.cols[c].Add(o); }
            return S;
        }
        Die D(int v, int at, string e = null) => new Die { v = v, at = at, ench = e };

        // 족보 주사위만 센다
        {
            var S = Setup();
            S.dice = new List<Die> { D(5, 0, "poison"), D(5, 0, "poison"), D(2, 0) }; A(R.EnchHand(S, 0, "poison") == 2, "pair of two poison = 2");
            S.dice = new List<Die> { D(5, 0, "poison"), D(5, 0), D(2, 0, "poison") }; A(R.EnchHand(S, 0, "poison") == 1, "poison die outside the pair not counted");
            S.dice = new List<Die> { D(1, 0, "fire"), D(2, 0, "fire"), D(3, 0, "fire") }; A(R.EnchHand(S, 0, "fire") == 3, "straight of three fire = 3");
            S.dice = new List<Die> { D(1, 0, "fire"), D(4, 0, "fire") }; A(R.EnchHand(S, 0, "fire") == 0, "no hand = 0");
        }
        // 독 2개: 맞은 적에게 독
        {
            var S = Setup(); S.dice = new List<Die> { D(4, 0, "poison"), D(4, 0, "poison") }; R.ResolvePlayer(S);
            A(S.cols[0][0].psn == R.VenomTurns, "poison pair poisons target " + S.cols[0][0].psn);
            int hp = S.cols[0][0].hp; S.dice = new List<Die>(); R.ResolveEnemies(S); A(S.cols[0][0].hp == hp - R.VenomDmg, "poison ticks on enemy turn");
        }
        // 혼란 2개: 공격할 차례의 적이 한 턴 쉰다 (대기 그대로 → 다음 턴 공격)
        {
            var S = Setup(); var o = S.cols[0][0]; o.cd = 1; S.dice = new List<Die> { D(3, 0, "confuse"), D(3, 0, "confuse") }; R.ResolvePlayer(S);
            A(o.stun, "confuse pair stuns");
            int hp = S.hp; S.dice = new List<Die>(); R.ResolveEnemies(S); A(S.hp == hp && !o.stun && o.cd == 1, "stunned orc skips its attack " + (hp - S.hp) + " cd " + o.cd);
            R.ResolveEnemies(S); A(S.hp == hp - 10, "attacks the turn after " + (hp - S.hp));
        }
        // 화염 2개: 화상 / 3개: 배수 +0.5
        {
            var S = Setup(); S.dice = new List<Die> { D(2, 0, "fire"), D(2, 0, "fire") }; R.ResolvePlayer(S);
            A(S.cols[0][0].burn == R.BurnTurns, "fire pair burns");
            int hp = S.cols[0][0].hp; S.dice = new List<Die>(); R.ResolveEnemies(S); A(S.cols[0][0].hp == hp - R.BurnDmg && S.cols[0][0].burn == R.BurnTurns - 1, "burn ticks");
            S = Setup(); S.dice = new List<Die> { D(4, 0), D(4, 0), D(4, 0) }; var p0 = R.PowerAt(S, 0);
            S.dice = new List<Die> { D(4, 0, "fire"), D(4, 0, "fire"), D(4, 0, "fire") }; var p1 = R.PowerAt(S, 0);
            A(System.Math.Abs(p1.mult - p0.mult - R.FireMult) < 1e-9 && p1.val > p0.val, "fire triple adds x0.5 " + p0.mult + " -> " + p1.mult);
            S.dice = new List<Die> { D(4, 0, "fire"), D(4, 0, "fire"), D(4, 0) }; A(System.Math.Abs(R.PowerAt(S, 0).mult - p0.mult) < 1e-9, "two fire: no extra mult");
        }
        // 어둠 3개: 다음 적 턴 피해 −30%
        {
            var S = Setup(); var o = S.cols[0][0]; o.cd = 1; S.dice = new List<Die> { D(1, 0, "dark"), D(1, 0, "dark"), D(1, 0, "dark") }; R.ResolvePlayer(S);
            A(o.dark, "dark triple marks target");
            int hp = S.hp; S.dice = new List<Die>(); R.ResolveEnemies(S); A(hp - S.hp == 7 && !o.dark, "dark cuts 10 to 7: " + (hp - S.hp));
            S = Setup(); o = S.cols[0][0]; o.cd = 1; S.dice = new List<Die> { D(1, 0, "dark"), D(1, 0, "dark") }; R.ResolvePlayer(S); A(!o.dark, "two dark: nothing");
        }
        // 번개 2개: 양옆 20% / 3개: 모든 열 30%
        {
            var S = Setup(); S.dice = new List<Die> { D(6, 1, "bolt"), D(6, 1, "bolt") }; int val = R.PowerAt(S, 1).val; R.ResolvePlayer(S);
            int side = R.JsRound(val * R.BoltSide);
            A(S.cols[0][0].hp == 500 - side && S.cols[2][0].hp == 500 - side && S.cols[1][0].hp == 500 - val, "bolt pair chains 20% to both sides " + val + " " + S.cols[0][0].hp + " " + S.cols[2][0].hp);
            S = Setup(); S.dice = new List<Die> { D(6, 0, "bolt"), D(6, 0, "bolt"), D(6, 0, "bolt") }; val = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
            int all = R.JsRound(val * R.BoltAll);
            A(S.cols[1][0].hp == 500 - all && S.cols[2][0].hp == 500 - all, "bolt triple chains 30% to all columns " + val + " " + S.cols[2][0].hp);
        }
        // 구매: 30 쇠조각, 영구 주사위 번호대로 다음 턴 주사위에 붙는다, 복제에도 남는다
        {
            var S = R.NewGame(3); S.scrap = 29; A(!R.CanEnchant(S, 0, "fire"), "need 30 scrap");
            S.scrap = 60; A(R.Enchant(S, 1, "fire") && S.scrap == 30 && R.EnchOf(S, 1) == "fire", "enchant die 2 fire");
            A(!R.CanEnchant(S, 1, "fire") && R.CanEnchant(S, 1, "bolt"), "same enchant twice refused, other allowed");
            A(!R.CanEnchant(S, R.OwnedDice(S), "fire"), "only owned dice");
            R.StartStage(S); A(S.dice[1].ench == "fire" && S.dice[0].ench == null, "rolled die 2 carries fire");
            var T = R.Clone(S); A(T.ench[1] == "fire" && T.dice[1].ench == "fire" && !ReferenceEquals(T.ench, S.ench), "clone copies enchant");
            A(R.ForgeUnused(new State { scrap = 30, faces = new[] { 6, 6, 6 } }, false), "forge leave warning counts enchant");
        }
    }
}
