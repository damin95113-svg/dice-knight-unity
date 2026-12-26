// 대장장이 주사위 인첸트 (사용자 2026-12-25, Core/Enchant.cs): 족보 주사위 수 세기, 여덟 효과, 모으기, 셋 제안 (쏠림), 구매 (다시 걸기 없음)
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
        // 제안: 여덟 가운데 서로 다른 셋, 같은 상태면 같은 셋, 시드를 흘리지 않는다, 층이 바뀌면 다시 뽑는다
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
        // ── 모으기 (2026-12-26): 같은 인첸트를 건 영구 주사위 수 1/2/3/4 (5개도 4로 센다) ──
        // 보유 n개로 맞춘 판 (주사위 5개: 막 보상 주사위 둘)
        State Own(string e, int n) { var S = Setup(); S.boons.Add("boon_die"); S.boons.Add("boon_die"); S.ench = new string[R.OwnedDice(S)]; for (int i = 0; i < n; i++) S.ench[i] = e; return S; }
        {
            A(R.EnchCollK(0) == 0 && R.EnchCollK(1) == 0 && R.EnchCollK(2) == 1 && R.EnchCollK(3) == 2 && R.EnchCollK(4) == 3 && R.EnchCollK(5) == 3 && R.CollCap == 4, "collection k = owned - 1, capped at 4 owned");
            var S0 = Own("fire", 5); A(R.OwnedDice(S0) == 5 && R.EnchOwned(S0, "fire") == 5 && R.EnchOwned(S0, "bolt") == 0 && R.EnchOwned(Setup(), "fire") == 0, "owned count");
            foreach (var e in R.ENCH) { A(R.EnchCollDesc(e, 1) == "" && R.EnchCollDesc(e, 2) != "" && R.EnchCollDesc(e, 3) != R.EnchCollDesc(e, 2) && R.EnchCollDesc(e, 5) == R.EnchCollDesc(e, 4), "collection text " + e); A(R.EnchCollLine(Own(e, 1), e).Contains("보유 1개") && R.EnchCollLine(Own(e, 1), e).Contains(R.EnchCollDesc(e, 2)) && R.EnchCollLine(Setup(), e, false) == "" && R.EnchCollLine(Own(e, 4), e).Contains("최대"), "collection line " + e); }
            for (int n = 1; n <= 5; n++)
            {
                int k = System.Math.Min(n, 4) - 1; string tag = " owned " + n;
                // 독: 지속 +k턴
                var S = Own("poison", n); S.dice = new List<Die> { D(4, 0, "poison"), D(4, 0, "poison") }; R.ResolvePlayer(S); A(S.cols[0][0].psn == R.VenomTurns + k * R.CollPoisonTurns, "poison turns" + tag + ": " + S.cols[0][0].psn);
                // 혼란: 기절한 적이 제 공격력(10)의 25%×k 로 자신을 친다
                S = Own("confuse", n); S.dice = new List<Die> { D(3, 0, "confuse"), D(3, 0, "confuse") }; int val = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
                int self = k == 0 ? 0 : System.Math.Max(1, R.JsRound(10 * R.CollConfuseAtk * k)); A(S.cols[0][0].stun && S.cols[0][0].hp == 500 - val - self, "confuse self-hit" + tag + ": " + (500 - val - S.cols[0][0].hp));
                // 화염: 화상 틱 +k
                S = Own("fire", n); S.dice = new List<Die> { D(2, 0, "fire"), D(2, 0, "fire") }; R.ResolvePlayer(S); int hp = S.cols[0][0].hp; S.dice = new List<Die>(); R.ResolveEnemies(S);
                A(hp - S.cols[0][0].hp == R.BurnDmg + k * R.CollBurnDmg && R.BurnDmgNow(S) == R.BurnDmg + k, "burn dmg" + tag + ": " + (hp - S.cols[0][0].hp));
                // 어둠: 10 → 30% + 10%p×k 감소
                S = Own("dark", n); var o = S.cols[0][0]; o.cd = 1; S.dice = new List<Die> { D(1, 0, "dark"), D(1, 0, "dark"), D(1, 0, "dark") }; R.ResolvePlayer(S); var T = R.Clone(S);
                hp = S.hp; S.dice = new List<Die>(); R.ResolveEnemies(S); A(hp - S.hp == 7 - k, "dark cut" + tag + ": " + (hp - S.hp));
                hp = T.hp; T.dice = new List<Die>(); R.ResolveEnemies(T); A(hp - T.hp == 7 - k && T.cols[0][0].darkAdd == 0 + S.cols[0][0].darkAdd, "clone keeps dark collection" + tag + ": " + (hp - T.hp));
                // 번개: 양옆 20% + 5%p×k
                S = Own("bolt", n); S.dice = new List<Die> { D(5, 1, "bolt"), D(5, 1, "bolt") }; val = R.PowerAt(S, 1).val; R.ResolvePlayer(S);
                int side = System.Math.Max(1, R.JsRound(val * (R.BoltSide + k * R.CollBolt))); A(S.cols[0][0].hp == 500 - side && S.cols[2][0].hp == 500 - side, "bolt side" + tag + ": " + (500 - S.cols[0][0].hp) + " of " + val);
                // 강철: 방어 배수 +0.1×k (2개 ×1.5 기준)
                S = Own("steel", n); S.dice = new List<Die> { D(4, R.Def, "steel"), D(4, R.Def, "steel") }; A(System.Math.Abs(R.SteelMultAt(S) - (1 + R.SteelMult + k * R.CollSteel)) < 1e-9 && R.PowerAt(S, R.Def).val == R.JsRound(8 * (1.5 + k * .1)), "steel mult" + tag + ": " + R.SteelMultAt(S));
                S.dice = new List<Die> { D(4, R.Def, "steel"), D(3, R.Def, "steel") }; A(R.SteelMultAt(S) == 1, "steel: no hand, no collection" + tag);
                // 관통: 관통이 발동한 칸 피해 +2×k
                S = Own("pierce", n); S.dice = new List<Die> { D(4, 0, "pierce"), D(4, 0, "pierce") }; var pp = R.PowerAt(S, 0); S.ench = null; var p0 = R.PowerAt(S, 0); A(pp.val == p0.val + k * R.CollPierceFlat, "pierce flat" + tag + ": " + p0.val + " -> " + pp.val);
                // 칼날: 낮은 눈 칼날 주사위마다 +k (아래 눈별 값 참고)
                S = Own("blade", n); S.dice = new List<Die> { D(2, 0, "blade"), D(2, 0, "blade") }; pp = R.PowerAt(S, 0); A(pp.bse == 2 * (2 + 2 * R.BladeK + k * R.CollBladeBse), "blade pair of 2s" + tag + ": bse " + pp.bse);
            }
            // 족보가 안 되면 모으기도 없다
            { var S = Own("pierce", 4); S.dice = new List<Die> { D(4, 0, "pierce"), D(2, 0, "pierce") }; var pp = R.PowerAt(S, 0); S.ench = null; A(pp.val == R.PowerAt(S, 0).val, "collection needs the hand effect"); }
            // 셋을 모은 쪽이 서로 다른 셋보다 세다: 같은 눈 트리플, 화염 셋 (배수 +0.5, 화상 5) 대 화염·독·번개 (효과 없음)
            {
                var S = Own("fire", 3); S.dice = new List<Die> { D(4, 0, "fire"), D(4, 0, "fire"), D(4, 0, "fire") }; int same = R.PowerAt(S, 0).val;
                S.ench = new[] { "fire", "poison", "bolt", null, null }; S.dice = new List<Die> { D(4, 0, "fire"), D(4, 0, "poison"), D(4, 0, "bolt") }; int mixed = R.PowerAt(S, 0).val; R.ResolvePlayer(S);
                A(same > mixed && S.cols[0][0].burn == 0 && S.cols[0][0].psn == 0, "3 of a kind beats 3 different: " + same + " vs " + mixed);
            }
        }
        // ── 칼날 (낮은 눈 인첸트): 눈 1..6, 족보에 2개 / 3개 ──
        {
            int[] want2 = { 3, 2, 1, 0, 0, 0 }, want3 = { 6, 4, 2, 0, 0, 0 };
            for (int v = 1; v <= 6; v++)
            {
                A(R.BladeBonus(v, 2, 0) == want2[v - 1] && R.BladeBonus(v, 3, 0) == want3[v - 1] && R.BladeBonus(v, 1, 0) == 0 && R.BladeBonus(v, 1, 3) == 0, "blade bonus face " + v + ": " + R.BladeBonus(v, 2, 0) + "/" + R.BladeBonus(v, 3, 0));
                A(R.BladeBonus(v, 2, 2) == (v <= 3 ? want2[v - 1] + 2 : 0), "blade collection only on low faces " + v);
                var S = Setup(); S.dice = new List<Die> { D(v, 0), D(v, 0) }; int b0 = R.PowerAt(S, 0).bse; S.dice = new List<Die> { D(v, 0, "blade"), D(v, 0, "blade") }; var p = R.PowerAt(S, 0);
                A(p.bse == b0 + 2 * want2[v - 1] && p.val == R.JsRound(p.bse * p.mult) + p.flat, "blade pair of " + v + ": bse " + b0 + " -> " + p.bse);
                S.dice = new List<Die> { D(v, 0), D(v, 0), D(v, 0) }; b0 = R.PowerAt(S, 0).bse; S.dice = new List<Die> { D(v, 0, "blade"), D(v, 0, "blade"), D(v, 0, "blade") }; A(R.PowerAt(S, 0).bse == b0 + 3 * want3[v - 1], "blade triple of " + v + ": bse " + R.PowerAt(S, 0).bse);
            }
            {
                var S = Setup(); S.dice = new List<Die> { D(1, 0, "blade"), D(2, 0, "blade"), D(3, 0, "blade") }; var p = R.PowerAt(S, 0); A(p.bse == 6 + 6 + 4 + 2, "blade straight 1-2-3 = 7+6+5: " + p.bse);
                S.dice = new List<Die> { D(1, 0, "blade"), D(3, 0, "blade") }; A(R.PowerAt(S, 0).bse == 4, "blade: no hand, no bonus");
                S.dice = new List<Die> { D(1, 0, "blade") }; A(R.PowerAt(S, 0).bse == 1, "blade: single die, no bonus");
                S.dice = new List<Die> { D(1, R.Def, "blade"), D(1, R.Def, "blade") }; A(R.PowerAt(S, R.Def).val == 2, "blade: nothing in the defense slot");
                // 새기기와의 거래: 눈 3짜리 칼날 주사위 둘의 페어 평균 눈 단위 값이 눈 6까지 새긴 것보다 높다 (새기기는 막지 않는다)
                double a3 = 0, a6 = 0; for (int v = 1; v <= 3; v++) a3 += (v + R.BladeBonus(v, 2, 0)) / 3.0; for (int v = 1; v <= 6; v++) a6 += (v + R.BladeBonus(v, 2, 0)) / 6.0;
                A(a3 == 4 && a6 == 4.5 && R.BladeBonus(1, 3, 0) + 1 > 6, "blade: uncarved pair die = 4 flat, carved to 6 = 4.5 with fewer pairs; triple 1s beat 6s");
                var V = R.NewGame(3); V.scrap = 100; A(R.Enchant(V, 0, "blade") && !R.CanCarveRun(V, 0), "blade enchant ties the visit"); V.stage++; V.faces[0] = 3; A(R.CanCarveRun(V, 0) && R.CarveRun(V, 0) && V.faces[0] == 4 && R.EnchOf(V, 0) == "blade", "blade die can still be carved on a later visit " + V.faces[0] + " " + R.CarveRunCost(V, 0));
                S = Setup(); S.dice = new List<Die> { D(2, 0, "blade"), D(2, 0, "blade") }; var ev = R.ResolvePlayer(S); A(ev.Any(e => e.k == "ench" && e.t == "blade"), "blade hit event");
            }
        }
        // ── 제안 쏠림: 가진 인첸트가 있으면 첫 칸은 가장 많이 가진 것 ──
        {
            int hit = 0, tieA = 0, tieB = 0;
            for (int k = 1; k <= 80; k++)
            {
                var S = R.NewGame(k); S.stage = k % 28; int sd = S.seed, os = S.oseed; var plain = (string[])R.EnchOffer(S).Clone();
                S.enchOffer = null; S.ench = new[] { "dark", null, "dark" }; var o = R.EnchOffer(S);
                A(o[0] == "dark" && o.Distinct().Count() == 3 && S.seed == sd && S.oseed == os, "offer bias: most-owned first, 3 distinct, no seed use: " + string.Join(",", o)); if (plain.Contains("dark")) hit++;
                S.enchOffer = null; A(R.EnchOffer(S).SequenceEqual(o), "offer bias is deterministic");
                S.enchOffer = null; S.ench = new[] { "dark", "fire", "fire" }; A(R.EnchOffer(S)[0] == "fire", "offer bias follows the most owned");
                S.enchOffer = null; S.ench = new[] { "steel", "blade", null }; string f = R.EnchOffer(S)[0]; A(f == "steel" || f == "blade", "offer bias tie: one of the tied"); if (f == "steel") tieA++; else tieB++;
                S.enchOffer = null; var T = R.Clone(S); A(R.EnchOffer(T).SequenceEqual(R.EnchOffer(S)), "offer bias: clone draws the same");
                S.enchOffer = null; S.ench = new string[3]; A(R.EnchOffer(S).SequenceEqual(plain), "no enchant owned: offer unchanged");
            }
            A(hit > 10 && hit < 55 && tieA > 15 && tieB > 15, "unbiased offer shows one enchant ~3/8 of the time (" + hit + "/80), ties split by seed (" + tieA + "/" + tieB + ")");
        }
    }
}
