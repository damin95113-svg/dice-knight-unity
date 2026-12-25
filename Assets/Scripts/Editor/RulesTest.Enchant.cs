// 대장장이 주사위 인첸트 (사용자 2026-12-25, Core/Enchant.cs): 족보 주사위 수 세기, 일곱 효과, 셋 제안, 구매 (다시 걸기 없음)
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
        // 강철 2개: 방어칸 방어 ×1.5 / 3개: ×2 (족보를 이룬 강철만 센다)
        {
            var S = Setup(); S.dice = new List<Die> { D(5, R.Def), D(5, R.Def) }; int plain = R.PowerAt(S, R.Def).val;
            S.dice = new List<Die> { D(5, R.Def, "steel"), D(5, R.Def, "steel") }; var p2 = R.PowerAt(S, R.Def);
            A(plain == 10 && p2.val == R.JsRound(10 * (1 + R.SteelMult)) && p2.val == 15, "steel pair: defense 10 -> 15, got " + plain + " -> " + p2.val);
            S.dice = new List<Die> { D(4, R.Def, "steel"), D(4, R.Def, "steel"), D(4, R.Def, "steel") }; A(R.PowerAt(S, R.Def).val == 24, "steel triple: defense 12 -> 24, got " + R.PowerAt(S, R.Def).val);
            S.dice = new List<Die> { D(5, R.Def, "steel"), D(5, R.Def) }; A(R.PowerAt(S, R.Def).val == 10, "one steel in the pair: nothing");
            S.dice = new List<Die> { D(3, R.Def, "steel"), D(5, R.Def, "steel") }; A(R.PowerAt(S, R.Def).val == 8, "two steel, no hand: nothing");
            S.dice = new List<Die> { D(5, 0, "steel"), D(5, 0, "steel") }; var a0 = R.PowerAt(S, 0); S.dice = new List<Die> { D(5, 0), D(5, 0) }; A(R.PowerAt(S, 0).val == a0.val, "steel does nothing in an attack slot");
            S = Setup(); S.dice = new List<Die> { D(5, R.Def), D(5, R.Def) }; R.ResolvePlayer(S); int b0 = S.block;
            S = Setup(); S.dice = new List<Die> { D(5, R.Def, "steel"), D(5, R.Def, "steel") }; R.ResolvePlayer(S); A(S.block - b0 == 5, "steel pair blocks 5 more: " + b0 + " -> " + S.block);
        }
        // 관통 2개: 처치하고 남은 피해가 바로 뒤 적에게 / 3개: 방어도도 무시
        {
            State Two() { var S = Setup(); var b = R.Mk("orc", 0, null); b.hp = b.max = 500; b.armor = 0; b.rune = 0; b.ban = 0; b.atk = 10; b.every = b.cd = 9; S.cols[0].Add(b); S.cols[0][0].hp = 5; return S; }
            var S = Two(); S.dice = new List<Die> { D(4, 0), D(4, 0) }; var back = S.cols[0][1]; R.ResolvePlayer(S);
            A(back.hp == 500 && S.cols[0].Count == 1, "plain pair: no pierce " + back.hp);
            S = Two(); S.dice = new List<Die> { D(4, 0, "pierce"), D(4, 0, "pierce") }; back = S.cols[0][1]; int val = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
            A(val > 5 && back.hp == 500 - (val - 5) && S.cols[0].Count == 1, "pierce pair: leftover " + (val - 5) + " hits the one behind, hp " + back.hp);
            S = Two(); S.dice = new List<Die> { D(4, 0, "pierce"), D(4, 0), D(2, 0, "pierce") }; back = S.cols[0][1]; R.ResolvePlayer(S); A(back.hp == 500, "one pierce die in the pair: no pierce");
            S = Setup(); S.cols[0][0].armor = 3; S.dice = new List<Die> { D(2, 0, "pierce"), D(2, 0, "pierce") }; val = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
            A(S.cols[0][0].hp == 500 - (val - 3), "pierce pair still stopped by armor " + S.cols[0][0].hp);
            S = Setup(); S.cols[0][0].armor = 3; S.dice = new List<Die> { D(2, 0, "pierce"), D(2, 0, "pierce"), D(2, 0, "pierce") }; val = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
            A(S.cols[0][0].hp == 500 - val && !S.pure, "pierce triple ignores armor " + val + " hp " + S.cols[0][0].hp);
            S = Setup(); S.cols[0][0].armor = 3; S.cols[1][0].armor = 3; S.dice = new List<Die> { D(2, 0, "pierce"), D(2, 0, "pierce"), D(2, 0, "pierce"), D(6, 1) }; R.ResolvePlayer(S);
            A(S.cols[1][0].hp == 500 - 3, "armor ignore only for the pierce slot " + S.cols[1][0].hp);
        }
        // 단계 설명 (대장장이 화면 1 > 2 > 3 탭): 모든 인첸트에 이름·색·설명이 있고, 효과 없는 단계는 Lv 0
        {
            foreach (var e in R.ENCH)
            {
                A(R.EnchName(e) != "" && R.EnchDesc(e) != "" && R.EnchColor(e) != 0xffffffu, "enchant " + e + " has name/desc/color");
                for (int n = 1; n <= 3; n++) A(R.EnchTier(e, n) != "" && (R.EnchTierLv(e, n) == 0) == R.EnchTier(e, n).StartsWith("효과 없음"), "tier text " + e + " " + n);
                A(R.EnchTierLv(e, 1) == 0 && R.EnchTierLv(e, 3) >= 1 && R.EnchTierLv(e, 3) >= R.EnchTierLv(e, 2), "tiers grow " + e);
            }
            A(R.EnchTierLv("dark", 2) == 0 && R.EnchTierLv("fire", 3) == 2 && R.EnchTierLv("poison", 3) == 1 && R.EnchDefSlot("steel") && !R.EnchDefSlot("pierce"), "tier levels");
        }
        // 제안: 일곱 가운데 서로 다른 셋, 같은 상태면 같은 셋, 시드를 흘리지 않는다, 층이 바뀌면 다시 뽑는다
        {
            var S = R.NewGame(3); int sd = S.seed, os = S.oseed; var o = R.EnchOffer(S);
            A(o.Length == R.EnchOfferN && o.Distinct().Count() == 3 && o.All(e => System.Array.IndexOf(R.ENCH, e) >= 0), "offer = 3 distinct enchants: " + string.Join(",", o));
            A(S.seed == sd && S.oseed == os, "offer does not consume seeds");
            A(ReferenceEquals(R.EnchOffer(S), o), "same break: same offer");
            var T = R.Clone(S); A(R.EnchOffer(T).SequenceEqual(o) && !ReferenceEquals(T.enchOffer, S.enchOffer), "clone keeps the offer");
            S.enchOffer = null; A(R.EnchOffer(S).SequenceEqual(o), "offer is a function of run seed + floor");
            S.stage++; var o2 = R.EnchOffer(S); A(S.enchOfferStage == S.stage && o2.Distinct().Count() == 3, "new floor: drawn again");
            var seen = new HashSet<string>(); for (int k = 1; k <= 60; k++) { var U = R.NewGame(k); foreach (var e in R.EnchOffer(U)) seen.Add(e); }
            A(seen.Count == R.ENCH.Length, "every enchant can be offered: " + seen.Count);
        }
        // 구매: 30 쇠조각, 영구 주사위 번호대로 다음 턴 주사위에 붙는다, 복제에도 남는다. 한 번 건 주사위는 못 바꾼다
        {
            var S = R.NewGame(3); S.scrap = 29; A(!R.CanEnchant(S, 0, "fire"), "need 30 scrap");
            S.scrap = 60; A(R.Enchant(S, 1, "fire") && S.scrap == 30 && R.EnchOf(S, 1) == "fire", "enchant die 2 fire");
            A(!R.CanEnchant(S, 1, "fire") && !R.CanEnchant(S, 1, "bolt") && !R.Enchant(S, 1, "bolt") && S.scrap == 30 && R.EnchOf(S, 1) == "fire", "enchanted die is fixed: no second enchant, no swap");
            A(R.SmithUsed(S) && !R.CanEnchant(S, 0, "bolt") && !R.CanCarveRun(S, 0) && !R.ForgeUnused(S, false), "one smith job per visit: no second enchant, no carve after an enchant");
            S.stage++; A(!R.SmithUsed(S) && R.CanEnchant(S, 0, "bolt") && !R.CanEnchant(S, 1, "bolt"), "next visit: another die can be enchanted, the fixed one still cannot");
            A(!R.CanEnchant(S, R.OwnedDice(S), "fire"), "only owned dice");
            R.StartStage(S); A(S.dice[1].ench == "fire" && S.dice[0].ench == null, "rolled die 2 carries fire");
            var T = R.Clone(S); A(T.ench[1] == "fire" && T.dice[1].ench == "fire" && !ReferenceEquals(T.ench, S.ench), "clone copies enchant");
            A(R.ForgeUnused(new State { scrap = 30, faces = new[] { 6, 6, 6 } }, false), "forge leave warning counts enchant");
        }
    }
}
