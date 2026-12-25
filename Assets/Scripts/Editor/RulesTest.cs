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

public static partial class RulesTest
{
    static int fails;
    static void A(bool ok, string what) { if (!ok) { fails++; Debug.LogError("RULE FAIL: " + what); } }

    // 막별 체력 고정 (사용자 2026-12-23): 일반 몹은 한 막 안 모든 층에서 체력·공격이 같고, 막이 바뀔 때만 오른다. 보스는 그대로
    static void ActFlatTests()
    {
        A(Enumerable.Range(0, 5).All(a => Enumerable.Range(0, 6).All(f => R.Mk("slime", a * 6 + f, null).hp == R.Mk("slime", a * 6, null).hp && R.Mk("slime", a * 6 + f, null).atk == R.Mk("slime", a * 6, null).atk)) && R.Mk("slime", 6, null).hp > R.Mk("slime", 0, null).hp && R.Mk("slime", 12, null).hp > R.Mk("slime", 11, null).hp, "act flat: same hp/atk on every floor of an act, rises between acts");
        A(R.Mk("rat", 12, null).hp == R.JsRound(5 * R.NormHpK(12)) && R.Mk("blindking", 17, null).hp == R.JsRound(125 * (R.HpK(17) * (R.BossHp23 * R.BossHpX[2] / R.BossHpX[1]))), "act flat: normal mob = NormHpK, boss keeps floor curve");
        A(Enumerable.Range(0, 6).All(f => R.Mk("goblin", f, null).hp == 12) && R.Mk("goblin", 6, null).hp == R.JsRound(13 * R.NormHpK(6)), "goblin act1 hp1 12, act2+ unchanged");
    }

    [MenuItem("DiceKnight/Rules test")]
    public static void Run()
    {
        fails = 0;
        BotEmber = int.TryParse(Environment.GetEnvironmentVariable("DK_EMBER") ?? "", out var be) ? be : 0;   // 예: DK_EMBER=3 — 봇을 불씨 단계로 (녹은 BotRust)
        int n = int.TryParse(Environment.GetEnvironmentVariable("DK_BOT") ?? "", out var nn) ? nn : 60;
        try
        {
            BalanceTable();   // 밸런스 표 ↔ Balance.g.cs (RulesTest.Balance.cs), 값을 바꾸는 테스트보다 먼저
            if (Environment.GetEnvironmentVariable("DK_NOTEST") != "1") { int orcHp = R.MON["orc"].hp; A(orcHp == 36, "orc hp 36 " + orcHp); R.MON["orc"].hp = 24; var atkX = (double[])R.ActAtkX.Clone(); for (int i = 0; i < 3; i++) R.ActAtkX[i] = 1; var flat = (int[])R.ActFlat.Clone(); for (int i = 0; i < flat.Length; i++) R.ActFlat[i] = 0; try { Parity(); Asserts(); TutorialReplay(); RuneWithinFaces(); DarkMages(); Acts(); Acts45Tests(); GimTests(); LateTests(); NewRelics(); Relics50(); Rarity(); Batch1217b(); MetaTests(); EmberTests(); CharUniques(); AchTests(); Relics180(); ShopTests(); EndlessTests(); AscendTests(); KShieldTargetTests(); LuckTests(); } finally { R.MON["orc"].hp = orcHp; for (int i = 0; i < 3; i++) R.ActAtkX[i] = atkX[i]; for (int i = 0; i < flat.Length; i++) R.ActFlat[i] = flat[i]; } ActAtk(); EliteTests(); BreakTests(); ActFlatTests(); BossClearTests(); LiveTests(); EnchantTests(); }   // 오크 = 옛 체력 24 허수아비, 막별 공격 배수 1·막별 체력 고정(ActFlat) 끔으로 단위 검사 (웹판 대조가 층 곡선 전제) (실제 게임: 오크 36, ActAtkX). ActAtk가 실제 배수를 잰다. DK_NOTEST=1: 봇 측정만
            R.UniqueOn = Environment.GetEnvironmentVariable("DK_NOUNIQUE") != "1";   // 고유 유물 없이 측정 (옛 시작 유물 제안)
            var sw = Environment.GetEnvironmentVariable("DK_SWEEP");
            var rl = Environment.GetEnvironmentVariable("DK_RELICS");   // 예: DK_RELICS="none,allin,ricochet" — 시작 유물을 고정해 하나씩 잰다
            if (Environment.GetEnvironmentVariable("DK_SPAWN") == "1") Spawns();
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DK_ACT"))) BotAct(Environment.GetEnvironmentVariable("DK_ACT"), n);
            else if (Environment.GetEnvironmentVariable("DK_FULL") == "1") { BotFull(n, false); BotFull(n, true); }   // 18층 실제 런 (1·2·3 시작 + 상점) / 빌드 없이 대조
            else if (Environment.GetEnvironmentVariable("DK_ALL") == "1") Bot18(200);
            else if (!string.IsNullOrEmpty(rl)) { foreach (var r in rl.Split(',')) { StartRelic = r; Bot(n); } StartRelic = null; }
            else if (string.IsNullOrEmpty(sw)) { Bot(n); if (Environment.GetEnvironmentVariable("DK_SHOP") != "0") { BotShop = true; Bot(n); BotShop = false; } } else Sweep(sw, n);   // 두 번째 줄 = 상점 봇 (1·2·3 시작, 런 한정 강화)
        }
        catch (Exception e) { fails++; Debug.LogError("RULE EXCEPTION " + e); }
        Debug.Log(fails == 0 ? "RULES OK" : "RULES FAILED " + fails);
        if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    // 층 사이 대장장이 상점 + 런 한정 눈 강화 (사용자 2026-12-18)
    static void ShopTests()
    {
        var S = R.NewGame(7, R.RunLoadout("knight")); A(S.faces.SequenceEqual(new[] { 3, 3, 3 }) && S.marks.All(m => m.All(x => x == null)), "run starts 1-2-3");
        int fp = R.ScrapFloor(0);   // 1층 돌파 4
        S.scrap = 300; int f0 = S.scrapFloor; var sh = R.OpenShop(S);
        // 칸 순서 (사용자 2026-12-22): 1 물약 · 2 네잎클로버 · 3·4·5 유물(일반 20부터), 임시 주사위 없음
        A(sh.Count == 5 && sh[0].kind == "potion" && sh[1].kind == "clover" && sh[2].kind == "relic" && sh[3].kind == "relic" && sh[4].kind == "relic" && !sh.Any(x => x.kind == "die"), "shop 5 goods in order, no temp die");
        A(R.RelicPrice[0] == 20 && sh[2].price == 20 && sh[3].price == 20 && sh[4].price == 20, "first shop common relic 20");
        A(S.scrapFloor == f0 + fp && S.scrap == 300 + fp, "floor scrap paid at shop");
        A(R.OpenShop(S) == sh && S.scrapFloor == f0 + fp, "open shop idempotent");
        A(sh.Where(x => x.kind == "relic").All(x => x.price == R.RelicPrice[R.Rarity(x.id)]), "no gift: first shop relics full price");
        { int s0 = S.scrap; S.scrap = 0; A(!R.ShopUnused(S), "no warn when nothing affordable"); S.scrap = s0; A(R.ShopUnused(S), "warn when leaving with buyable goods"); }
        int sc = S.scrap, nr = S.relics.Count, p0 = sh[3].price; A(R.Buy(S, 3) && S.relics.Count == nr + 1 && S.scrap == sc - p0 && sh[3].sold && S.shopBought, "relic buy pays price");
        A(!R.Buy(S, 3), "sold twice refused");
        A(!R.ShopUnused(S), "no warn after a purchase"); A(R.ForgeUnused(S, false) && !R.ForgeUnused(S, true), "forge warns until carved");
        var before = sh.Select(x => x.id).ToList(); sc = S.scrap; A(R.RerollShop(S) && S.scrap == sc - R.ShopReroll && sh[3].sold && sh[3].id == before[3] && sh[0].id == "potion" && sh[1].id == "clover" && sh[4].id != before[4] && sh[2].id != before[2], "reroll refreshes unsold relics only");
        A(sh.Where(x => x.kind == "relic" && !x.sold).All(x => !S.relics.Contains(x.id)), "reroll no owned");
        S.hp = S.max; int pi = sh.FindIndex(x => x.kind == "potion"); A(!R.CanBuy(S, pi), "potion refused at full hp");
        S.hp = 1; sc = S.scrap; A(R.Buy(S, pi) && S.hp == 1 + R.PotionAmt(S) && S.scrap == sc - R.PotionPrice, "potion heals");
        // 네잎클로버: 행운 +1, CloverPrice 고정, 상점마다 1개, 행운이 가득이거나 쇠조각이 모자라면 못 산다
        int sv = S.scrap; S.scrap = R.CloverPrice - 1; A(!R.Buy(S, 1) && S.luck == 0 && S.scrap == R.CloverPrice - 1, "clover refused without scrap"); S.scrap = sv;
        S.luck = R.LuckMax; A(!R.CanBuy(S, 1), "clover refused at max luck"); S.luck = 0; int ch0 = S.charge;
        A(sh[1].price == R.CloverPrice && R.Buy(S, 1) && S.luck == 1 && S.charge == ch0 && S.scrap == sv - R.CloverPrice && sh[1].sold && !R.Buy(S, 1) && S.luck == 1, "clover buy luck +1 once per shop");
        int hp = S.hp; A(!R.LeaveShop(S) && S.hp == hp && S.shop == null, "leaving shop does not rest");
        R.NextStage(S); A(S.scrapFloor == f0 + fp && S.stage == 1, "next stage does not pay twice");
        var T = R.NewGame(8, R.RunLoadout("knight")); R.OpenShop(T); T.hp = 1; A(!R.LeaveShop(T) && T.hp == 1, "leave never rests");
        T.scrap = 0; R.OpenShop(T); A(!R.CanRerollShop(T) && !R.RerollShop(T) && Enumerable.Range(0, T.shop.Count).All(i => !R.CanBuy(T, i) || T.shop[i].price == 0), "broke");
        // 대장장이 (사용자 2026-12-26): 새기기는 눈과 상관없이 한 번에 15, 쇠조각이 닿는 만큼 몇 번이든 ("있는돈 다 털 수 있게끔. 대신 한번당 15원"). 한 번이라도 새기면 그 쉼터에서 인첸트는 못 한다
        R.LeaveShop(T); T.scrap = 100; A(R.SmithCarveCost == 15 && R.CarveRunCost(T, 0) == 15 && !R.SmithUsed(T) && R.CanEnchant(T, 1, "fire") && R.CarveRun(T, 0) && T.faces[0] == 4 && T.scrap == 85 && R.SmithUsed(T) && R.SmithTied(T, R.SmithCarve), "carve costs a flat 15");
        { int sp0 = T.scrapSpent; A(R.CanCarveRun(T, 1) && R.CarveRun(T, 1) && R.CarveRun(T, 2) && T.faces[1] == 4 && T.faces[2] == 4 && T.scrap == 55 && T.scrapSpent == sp0 + 30 && T.carved == 3, "carve twice costs 30 (any dice, same visit)"); }
        A(T.scrap >= R.EnchCost && !R.CanEnchant(T, 1, "fire") && !R.Enchant(T, 1, "fire") && !R.CanEnchantAny(T) && !R.CanSmithPay(T, R.SmithEnch) && !R.SmithPay(T, R.SmithEnch) && T.scrap == 55 && R.EnchOf(T, 1) == null && R.CanSmithPay(T, R.SmithCarve) && !R.ForgeUnused(T, false), "can't enchant after carving in the same visit");
        { var TC = R.Clone(T); A(R.SmithUsed(TC) && R.SmithTied(TC, R.SmithCarve) && !R.CanEnchant(TC, 1, "fire") && R.CanCarveRun(TC, 1), "clone keeps the smith side"); }
        A(R.CarveRun(T, 0) && T.faces[0] == 5 && T.scrap == 40 && R.CarveRunCost(T, 0) == -1 && !R.CanCarveRun(T, 0) && !R.CarveRun(T, 0) && T.scrap == 40, "same die again in the same visit, up to 5 in act 1");
        T.scrap = 29; A(R.CarveRun(T, 1) && T.scrap == 14 && !R.CanCarveRun(T, 2) && !R.CarveRun(T, 2) && T.scrap == 14 && T.faces[2] == 4 && !R.CanSmithPay(T, R.SmithCarve), "carving stops when scrap runs out");
        T.stage = 1; T.scrap = 45; A(!R.SmithUsed(T) && R.CanEnchant(T, 1, "fire") && (T.stage = 6) == 6 && R.CarveRunCost(T, 0) == 15 && R.CarveRun(T, 0) && T.faces[0] == 6 && T.scrap == 30 && R.CarveRunCost(T, 0) == -1 && !R.CarveRun(T, 0), "next floor's smith is open again: 6 from act 2 = 15 too");
        // 고르기 화면 (SmithPay): 새기기는 값 없이 열기만 (값은 새길 때마다), 인첸트는 고를 때 30 → 인첸트만 값 없이 한 번, 다른 쪽으로 못 바꾼다
        { var V = R.NewGame(21, R.RunLoadout("knight")); V.scrap = 14; A(!R.CanSmithPay(V, R.SmithCarve) && !R.SmithPay(V, R.SmithCarve) && V.scrap == 14 && !R.SmithUsed(V), "smith: carve choice disabled when scrap is short");
          V.scrap = 29; A(R.CanSmithPay(V, R.SmithCarve) && !R.CanSmithPay(V, R.SmithEnch) && !R.SmithPay(V, R.SmithEnch) && V.scrap == 29 && !R.SmithUsed(V), "smith: enchant choice disabled when scrap is short");
          int sp = V.scrapSpent; V.scrap = 100; A(R.SmithPay(V, R.SmithCarve) && V.scrap == 100 && V.scrapSpent == sp && !R.SmithUsed(V) && !R.SmithPaid(V, R.SmithCarve) && V.faces[0] == 3 && R.CanSmithPay(V, R.SmithEnch) && R.CanEnchant(V, 0, "fire") && R.ForgeUnused(V, false), "smith: choosing carve is free and does not close enchant yet");
          A(R.SmithPay(V, R.SmithEnch) && V.scrap == 70 && V.scrapSpent == sp + 30 && R.SmithUsed(V) && R.SmithPaid(V, R.SmithEnch) && R.SmithTied(V, R.SmithEnch), "smith: choosing enchant pays 30 at once");
          A(!R.CanSmithPay(V, R.SmithCarve) && !R.SmithPay(V, R.SmithCarve) && !R.CanCarveRun(V, 0) && !R.CarveRun(V, 0) && !R.SmithPay(V, R.SmithEnch) && V.scrap == 70 && V.faces[0] == 3 && !R.ForgeUnused(V, false), "smith: no carving and no second payment after paying for an enchant");
          { var VC = R.Clone(V); A(R.SmithPaid(VC, R.SmithEnch) && R.CanEnchant(VC, 1, "bolt") && !R.CanCarveRun(VC, 1), "clone keeps the paid enchant"); }
          V.scrap = 0; A(R.CanEnchant(V, 0, "fire") && R.Enchant(V, 0, "fire") && V.scrap == 0 && V.scrapSpent == sp + 30 && R.EnchOf(V, 0) == "fire" && !R.SmithPaid(V, R.SmithEnch), "smith: paid enchant applies once without a second charge");
          V.scrap = 100; A(!R.CanEnchant(V, 1, "bolt") && !R.Enchant(V, 1, "bolt") && !R.CanCarveRun(V, 1) && !R.CarveRun(V, 1) && V.scrap == 100 && V.faces[1] == 3, "smith: one enchant per visit, still no carving after it");
          V.stage = 2; V.ench = new[] { "fire", "bolt", "dark" }; A(!R.SmithHasJob(V, R.SmithEnch) && !R.CanSmithPay(V, R.SmithEnch) && R.CanSmithPay(V, R.SmithCarve), "smith: enchant choice disabled when every die is enchanted");
          V.faces = new[] { 5, 5, 5 }; A(!R.SmithHasJob(V, R.SmithCarve) && !R.CanSmithPay(V, R.SmithCarve) && !R.SmithPay(V, R.SmithCarve) && V.scrap == 100, "smith: carve choice disabled when no die can be carved (6 is act 2)"); }
        A(T.scrapSpent >= 45 && R.ScrapSettle(T) == Math.Max(R.ScrapMin, R.JsRound((T.scrap + T.scrapSpent) * R.SettleRate)), "settle counts spent");
        var U = R.NewGame(9, R.RunLoadout("knight")); U.scrap = 15; R.OpenShop(U); U.hp = 1; R.CarveRun(U, 1); A(U.faces[1] == 4 && !R.LeaveShop(U) && U.hp == 1, "carving forfeits rest");
        // 주사위별 눈 새기기 (사용자 2026-12-20): 새로 얻은 주사위는 1~3, 한 주사위를 새겨도 다른 주사위는 그대로, 런마다 초기화
        { var P = R.NewGame(12, R.RunLoadout("knight")); P.scrap = 999; P.faces[0] = 5; R.PickRelic(P, "fourth"); P.boons.Add("boon_die"); R.StartTurn(P);
          A(R.OwnedDice(P) == 5 && P.faces.Length == 5 && P.faces[3] == 3 && P.faces[4] == 3 && R.FacesOf(P, 3) == 3 && P.dice.Count == 5, "new dice start at 3 " + string.Join(",", P.faces));
          int s0 = P.scrap; A(R.CarveRunCost(P, 4) == 15 && R.CarveRun(P, 4) && R.CarveRunCost(P, 4) == 15 && R.CarveRun(P, 4) && P.faces[4] == 5 && P.faces[3] == 3 && P.faces[0] == 5 && P.faces[1] == 3 && s0 - P.scrap == 30, "carve one die only");
          P.stage = 6; A(R.CarveRunCost(P, 4) == 15 && R.CarveRun(P, 4) && P.faces[4] == 6 && R.CarveRunCost(P, 4) == -1 && R.CarveRunCost(P, 5) == -1 && !R.CarveRun(P, 5), "die 6 costs 15 too, no die past owned");
          var Q = R.NewGame(13, R.RunLoadout("knight")); A(Q.faces.Length == 3 && Q.faces.All(x => x == 3), "carving resets each run");
          var W6 = R.NewGame(14); R.PickRelic(W6, "oath"); R.StartTurn(W6); A(W6.faces.Length == 5 && W6.faces[4] == 6, "parity loadout keeps 6-face new dice"); }
        var F = R.NewGame(10, R.RunLoadout("knight")); F.scrap = 999; while (F.relics.Count < 6) R.PickRelic(F, R.Offer(F)[0].id); R.OpenShop(F);
        int fi = F.shop.FindIndex(x => x.kind == "relic"); var drop = F.relics.First(r => !R.UNIQUE.Any(u => u.id == r)); A(R.SwapRelic(F, drop, F.shop[fi].id) && F.relics.Count == 6 && !F.relics.Contains(drop) && F.tossed.Contains(drop), "swap still works");
        F.stage = 7; var it = new ShopItem { kind = "relic", id = F.shop[fi].id }; A(R.Price(F, it) == R.RelicPrice[R.Rarity(it.id)] + R.ActMarkup[1] && R.Price(F, new ShopItem { kind = "die", id = "high" }) == R.DiePrice, "act markup on relics only");
        // 쉼터 휴식 (사용자 2026-12-21): 상점 대신 고르면 RestAmt 회복
        { var Rs = R.NewGame(15, R.RunLoadout("knight")); Rs.hp = 1; R.Rest(Rs); A(Rs.hp == Math.Min(Rs.max, 1 + R.RestAmt(Rs)) && R.RestAmt(Rs) > 0, "rest heals " + Rs.hp); }
        // 보스 앞 쉼터만 휴식·대장장이 고르기 (사용자 2026-12-25): 막의 5층 뒤(stage%6==4)만, 엘리트·보스 층 뒤는 쉼터 자체가 없다
        for (int st = 0; st < 30; st++) A(R.RestBreak(st) == (st % 6 == 4), "rest break at " + st);
        // 물약 값 막마다 +PotionPerAct (사용자 2026-12-25)
        { var Ps = R.NewGame(16, R.RunLoadout("knight")); var pot = new ShopItem { kind = "potion" }; for (int a = 0; a < 5; a++) { Ps.stage = a * 6 + 1; A(R.Price(Ps, pot) == R.PotionPrice + R.PotionPerAct * a, "potion price act " + (a + 1) + " " + R.Price(Ps, pot)); } }
        // 1막 보스를 깬 뒤 대장장이는 6까지 새긴다 (상점을 안 열어도)
        { var Bs = R.NewGame(16, R.RunLoadout("knight")); Bs.stage = 5; bool lo5 = R.FaceCap(Bs) == 5; R.PayFloor(Bs); A(lo5 && R.FaceCap(Bs) == 6, "smith carves 6 after act 1 boss"); }
        var L1 = One(C(L("lich"), L())); L1.hp = L1.max = 999; var lich = L1.cols[0][0]; A(R.SpecialNext(lich) == 0, "lich first action is attack");
        var acts = new List<string>();
        for (int t = 1; t <= 12; t++) { int sk0 = L1.cols.Sum(c => c.Count(x => x.t == "skel")); var ev = R.ResolveEnemies(L1); bool hit = ev.Any(e => e.k == "hit" && e.t == "lich"); bool sum = L1.cols.Sum(c => c.Count(x => x.t == "skel")) > sk0; if (hit || sum) acts.Add(t + (hit ? "A" : "") + (sum ? "S" : "")); }
        A(string.Join(",", acts) == "3A,6S,9A,12S", "lich alternates " + string.Join(",", acts));
        var L2 = One(C(L(), L("lich"), L())); L2.hp = L2.max = 999; var sev = new List<Ev>(); for (int t = 1; t <= 6; t++) sev.AddRange(R.ResolveEnemies(L2)); var sum2 = sev.Where(e => e.k == "summon").ToList(); A(sum2.Count == 1 && sum2[0].v == 1 && sum2[0].c != 1, "summon ev names caster column (lich summon visible)");
        A(R.SpecialNext(R.Mk("priest", 0, null)) == 2 && R.SpecialNext(R.Mk("hexer", 0, null)) == 3 && R.SpecialNext(R.Mk("orc", 0, null)) == 0 && R.SpecialNext(R.Mk("archmage", 11, null)) == 1, "special next kinds");
        // 황금 고블린 (사용자 2026-12-19): 맞을 때마다 2, 처치 보너스, 한 번 행동하면 훔쳐 달아남, 2막부터 4%
        { var G = One(C(L("goldgob"), L())); G.stage = 6; G.scrap = 20; A(R.SpecialNext(G.cols[0][0]) == 4, "gold special color");
          G.dice = D((3, 0)); R.ResolvePlayer(G); A(G.scrap == 20 + R.GoldHit && G.cols[0].Count == 1, "gold hit drops " + G.scrap);
          var gev = R.ResolveEnemies(G); A(G.cols[0].Count == 0 && gev.Any(e => e.k == "steal" && e.v == R.GoldSteal(6)) && gev.Any(e => e.k == "flee") && G.scrap == 20 + R.GoldHit - R.GoldSteal(6) && G.scrapGold == R.GoldHit - R.GoldSteal(6), "gold steals and flees " + G.scrap);
          var G2 = One(C(L("goldgob"))); G2.stage = 6; G2.cols[0][0].hp = 1; G2.dice = D((3, 0)); R.ResolvePlayer(G2); A(G2.cols[0].Count == 0 && G2.scrap == R.GoldHit + R.ScrapKill + R.GoldBonus(6), "gold kill bonus " + G2.scrap);
          var G3 = One(C(L("goldgob"))); G3.stage = 12; G3.scrap = 2; R.ResolveEnemies(G3); A(G3.scrap == 0 && R.GoldSteal(12) == 9, "gold steal capped by wallet");
          var Sp = One(C(L("slime"), L())); Sp.goldTurn = 1; Sp.turn = 1; R.ResolveEnemies(Sp); A(Sp.cols[1].Count == 1 && Sp.cols[1][0].t == "goldgob" && Sp.goldTurn == 0, "gold spawns in empty front tile");
          int a1 = 0, a2 = 0; for (int sd = 0; sd < 3000; sd++) { var Q = R.NewGame(sd); if (Q.goldTurn > 0) a1++; Q.stage = 7; R.StartStage(Q); if (Q.goldTurn > 0) a2++; }
          A(a1 == 0 && a2 > 3000 * .02 && a2 < 3000 * .06, "gold only act 2+, ~4% (" + a2 + "/3000)"); }
        // 3막 재밸런스 (사용자 2026-12-20): 속공 쥐떼(1턴) · 가시 기사(주사위로 때릴 때마다 3 되찌름, 방어 먼저) · 13~17층 일반 몬스터 층별 배율
        { var B1 = One(C(L("briar"), L())); B1.dice = D((3, 0)); var bev = R.ResolvePlayer(B1); A(B1.hp == 47 && bev.Any(e => e.k == "barb" && e.v == 3 && e.b == 0) && B1.cols[0].Count == 1, "barb reflects 3 per dice hit " + B1.hp);
          var B2 = One(C(L("briar"), L("briar"))); B2.block = 4; B2.dice = D((3, 0), (2, 1)); R.ResolvePlayer(B2); A(B2.hp == 48 && B2.block == 0, "barb eats block first, once per hit " + B2.hp + "/" + B2.block);
          var B3 = One(C(L("briar"), L())); var e3 = new List<Ev>(); R.Hit(B3, 0, 5, false, e3); A(B3.hp == 50 && !e3.Any(e => e.k == "barb") && B3.cols[0][0].hp == 6, "barb ignores non-dice damage");
          A(R.MON["rat"].every == 1 && R.MON["rat"].cost == 1 && R.MON["briar"].barb == 3, "act3 new mobs");
          A(R.Mk("rat", 15, null).hp == R.JsRound(5 * R.NormHpK(15)) && R.Mk("rat", 15, null).atk == R.AtkFix(3, 15), "act3 normal mobs use NormHpK");
          A(R.Mk("slime", 9, null).hp == R.JsRound(9 * R.NormHpK(9)) && R.Mk("blindking", 17, null).hp == R.JsRound(125 * (R.HpK(17) * (R.BossHp23 * R.BossHpX[2] / R.BossHpX[1]))) && R.Mk("warlock", 15, null).hp == 10 && R.Mk("rat", 30, null).hp == R.JsRound(5 * R.HpK(30)), "act3 multipliers skip acts 1-2, bosses, jinx, endless");
          A(Enumerable.Range(12, 5).All(i => R.STAGES[i].pool.Contains("rat") && R.STAGES[i].pool.Contains("imp")) && Enumerable.Range(14, 3).All(i => R.STAGES[i].pool.Contains("bat")) && Enumerable.Range(13, 4).All(i => R.STAGES[i].pool.Contains("briar")) && !R.STAGES[12].pool.Contains("briar"), "act3 pools: fast trash on 13-17 (bat from 15), briar from 14"); }
        // 황금마차 영수증: 줄 합 = 지난 방문 뒤 번 쇠조각, 상점을 열면 0부터, 산 것은 번 것이 아니다
        { var Rc = R.NewGame(11, R.RunLoadout("knight")); Rc.stage = 2; Rc.scrapKill += 7; Rc.scrap += 7; Rc.scrapBoss += R.ScrapBoss; Rc.scrap += R.ScrapBoss; Rc.perfects += 2; Rc.scrapPerfect += 3; Rc.scrap += 3; R.PayFloor(Rc);
          var rl = R.Receipt(Rc); A(rl.Count == 4 && rl.Sum(x => x.v) == R.Gained(Rc) && R.Gained(Rc) == 7 + R.ScrapBoss + 3 + R.ScrapFloor(2) && R.ReceiptFloors(Rc) == "1~3층", "receipt sums " + string.Join(",", rl.Select(x => x.name + x.v)));
          R.OpenShop(Rc); A(R.Gained(Rc) == 0 && R.Receipt(Rc).Count == 0, "receipt resets at shop");
          Rc.hp = 1; R.Buy(Rc, 0); A(R.Gained(Rc) == 0, "buying is not earning"); R.LeaveShop(Rc);
          Rc.stage = 5; R.PayFloor(Rc); rl = R.Receipt(Rc); A(rl.Count == 1 && rl[0].v == R.ScrapFloor(5) && R.ReceiptFloors(Rc) == "4~6층", "receipt next visit " + R.ReceiptFloors(Rc)); }
        Debug.Log("shop done, fails=" + fails);
    }

    // 막별 적 공격 배수 (방어 = 눈의 합, 2026-12-21): 배수 1일 때와 비교, 공격 1 이상은 1 아래로 안 내려간다
    static void ActAtk()
    {
        var ax = (double[])R.ActAtkX.Clone(); var probe = new[] { ("slime", 0), ("orc", 0), ("goblin", 0), ("orc", 6), ("skel", 6), ("orc", 12), ("rat", 12), ("bat", 13), ("lich", 5), ("archmage", 11), ("blindking", 17) };
        var before = new int[probe.Length]; for (int i = 0; i < 3; i++) R.ActAtkX[i] = 1;
        try { for (int i = 0; i < probe.Length; i++) before[i] = R.Mk(probe[i].Item1, probe[i].Item2, null).atk; } finally { for (int i = 0; i < 3; i++) R.ActAtkX[i] = ax[i]; }
        var line = new List<string>();
        for (int i = 0; i < probe.Length; i++)
        {
            var (t, st) = probe[i]; int now = R.Mk(t, st, null).atk; line.Add($"{t}@{st + 1}층 {before[i]}→{now}");
            if (R.MON[t].atk2 > 0 && R.Act(st) >= 1) A(now == before[i] && now == R.AtkFix(R.MON[t].atk2, st), "fixed atk " + t + "@" + st + " " + now);   // 2막부터 고정 공격 (사용자 2026-12-22): 배수와 무관
            else if (R.MON[t].atkL > 0 && R.Act(st) >= 2) A(now == R.MON[t].atkL, "late fixed boss atk " + t + "@" + st + " " + now);   // 3~5막 보스 고정 공격 (2026-12-24 최악 피해 상한)
            else if (R.MON[t].boss || R.MON[t].elite) A(now == before[i] && now == Math.Max(1, R.JsRound(R.MON[t].atk * (R.MON[t].boss ? R.BossAtk : R.EliteAtk)[R.Act(st)])), "boss/elite atk = act number " + t + "@" + st + " " + before[i] + "->" + now);   // 보스·엘리트는 막별 숫자 하나 (사용자 2026-12-26 "막별로 전부 고정")
            else if (R.MON[t].jinx == null) A(now == Math.Max(before[i] >= 1 ? 1 : 0, R.JsRound(before[i] * ax[R.Act(st)])) || Math.Abs(now - before[i] * ax[R.Act(st)]) <= 1, "act atk x " + t + "@" + st + " " + before[i] + "->" + now);
        }
        { var bh = (double[])R.EliteHp.Clone(); R.EliteHp[1] *= 2; int h2 = R.Mk("iron_captain", 8, null).hp, h3 = R.Mk("iron_captain", 11, null).hp; R.EliteHp[1] = bh[1]; A(h2 == h3 && h2 > R.Mk("iron_captain", 11, null).hp, "elite hp fixed within act + EliteHp key " + h2 + "/" + h3); }
        A(R.Mk("orc", 0, null).atk <= R.JsRound(R.MON["orc"].atk * R.NormAtkK(0)) && R.Mk("orc", 6, null).atk < R.JsRound(R.MON["orc"].atk * R.AtkK(6)) && R.Mk("orc", 12, null).atk >= 1, "act atk lowers each act");
        Debug.Log("ACT ATK " + string.Join(" · ", line));
    }

    static void Parity()
    {
        var o = new List<string>(); int[] web = { 18, 28, 40, 50, 64, 46 }, mine = R.STAGES.Select(g => g.budget).ToArray();
        R.DarkOn = false; for (int i = 0; i < 6; i++) R.STAGES[i].budget = web[i]; var elite3 = R.STAGES[2].boss; R.STAGES[2].boss = null; var once5 = R.STAGES[5].once; R.STAGES[5].once = null;   // 웹판엔 엘리트 없음   // 웹판 예산·리치 체력으로 대조
        int lich = R.MON["lich"].hp, lichAtk = R.MON["lich"].atk; R.MON["lich"].hp = 150; R.MON["lich"].atk = 10; var ax = (double[])R.ActAtkX.Clone(); for (int i = 0; i < 3; i++) R.ActAtkX[i] = 1; var hpF = R.Act1HpF; R.Act1HpF = .2;   // 웹판엔 막별 공격 배수가 없고 1막 체력 곡선은 층당 +20%
        var pools = R.STAGES.Take(6).Select(g => g.pool).ToArray(); var place = new Dictionary<string, PlaceDef>(R.PLACE);   // 웹판엔 기믹 라이브러리 몹·새 배치 규칙이 없다 (2026-12-22)
        for (int i = 0; i < 6; i++) R.STAGES[i].pool = pools[i].Where(t => !GimLib.Contains(t)).ToArray(); R.PLACE.Clear(); foreach (var k in new[] { "orc", "bomb", "warlock", "witch" }) if (place.ContainsKey(k)) R.PLACE[k] = new PlaceDef { colMax = place[k].colMax, noStack = place[k].noStack, alone = place[k].alone, boardMax = place[k].boardMax, group = place[k].group };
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
        } finally { for (int i = 0; i < 6; i++) R.STAGES[i].pool = pools[i]; R.PLACE.Clear(); foreach (var kv in place) R.PLACE[kv.Key] = kv.Value; R.DarkOn = true; R.STAGES[2].boss = elite3; R.STAGES[5].once = once5; for (int i = 0; i < 6; i++) R.STAGES[i].budget = mine[i]; R.MON["lich"].hp = lich; R.MON["lich"].atk = lichAtk; for (int i = 0; i < 3; i++) R.ActAtkX[i] = ax[i]; R.Act1HpF = hpF; }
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
        S = One(C(L("orc"))); S.dice = D((2, DF), (2, DF), (6, T0)); R.ResolvePlayer(S); A(S.block == 4 && S.cols[0][0].hp == 24, "defense pair is plain sum 4 " + S.block);
        S = One(C(L("slime"))); int hp0 = S.hp; var log = new List<int>(); for (int t = 0; t < 4; t++) { S.block = 0; R.ResolveEnemies(S); log.Add(hp0 - S.hp); }
        A(log.SequenceEqual(new[] { 0, 0, 3, 3 }), "3-turn attack " + string.Join(",", log));
        S = One(C(L("skel"))); S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 12, "armor");
        S = One(C(L("bat", "goblin"))); S.dice = D((6, 0), (5, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 13, "no pierce");
        S = One(C(L("bat", "goblin", "orc"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].t == "orc" && S.cols[0][0].hp == S.cols[0][0].max, "triple pierce: one behind only");
        S = One(C(L("orc"), L("orc"), L("orc")), "echo"); S.dice = D((4, T0), (4, T0), (4, T0)); R.ResolvePlayer(S); A(S.cols.All(c => c[0].hp == 21), "echo 1/4");
        S = One(C(L("slime"), L("goblin"))); S.cols.ForEach(c => c[0].cd = 1); S.dice = D((6, 0), (5, 0), (1, T0)); A(R.Threat(S) == 5, "threat");
        S = One(C(L("bomb", "slime"))); S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.hp == 36 && S.cols[0][0].t == "slime", "bomb");
        S = One(C(L("orc"))); R.StartTurn(S); A(S.rerolls == 2, "rerolls 2");
        S.dice[0].locked = true; S.dice[1].at = 0; var keep = new[] { S.dice[0].v, S.dice[1].v };
        A(R.Reroll(S) != null && R.Reroll(S) != null && R.Reroll(S) == null && S.dice[0].v == keep[0] && S.dice[1].v == keep[1], "lock/reroll");
        S = One(C(L("bat", "bat", "slime"), L("bat"))); S.dice = D((6, 0), (6, 0), (6, 0), (6, 1)); R.ResolvePlayer(S); A(S.kills == 3 && S.charge == 1, "charge");
        S = One(C(L("slime"))); S.charge = 1; S.cols[0][0].cd = 1; S.reinf = new List<string> { "bat" }; S.reinfCd = 1; A(R.ToggleFreeze(S) && R.Threat(S) == 0, "freeze on");
        R.ResolveEnemies(S); A(S.hp == 50 && S.cols[0][0].cd == 1 && S.charge == 0 && !S.freeze && S.reinf.Count == 1, "freeze skip"); A(!R.ToggleFreeze(S), "freeze needs charge");
        S = One(C(L("slime"), L())); S.reinf = new List<string> { "bat", "bat" }; S.reinfEvery = S.reinfCd = 2; R.ResolveEnemies(S); A(S.cols[1].Count == 0, "reinf wait");
        R.ResolveEnemies(S); A(S.cols[1].Count >= 1 && S.cols.Sum(c => c.Count) == 3 && S.reinf.Count == 0, "reinf drops a wave (one per column)");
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
        S.dice = D((1, DF), (2, DF), (3, DF)); A(R.PowerAt(S, DF).val == 6, "straight def plain sum");
        S.dice = D((3, 0), (4, 0)); A(R.PowerAt(S, 0).val == 7, "no straight 2");
        S.dice = D((4, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).val == 36, "triple over straight");
        S.dice = D((2, 0), (3, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).val == 26, "straight 4 dice");
        S = One(C(L("orc")), "mirror"); S.dice = D((2, 0), (3, 0), (4, 0)); A(R.PowerAt(S, 0).tag == "스트레이트", "straight label on tie");
        // 새 족보 (2026-12-16): 투페어·롱 스트레이트·풀하우스·포카드·파이브카드
        string Tag(params int[] v) { var T = One(C(L("orc"))); T.dice = v.Select(x => new Die { v = x, at = 0 }).ToList(); return R.PowerAt(T, 0).tag + ":" + R.PowerAt(T, 0).val; }
        A(Tag(2, 2, 5, 5) == "투페어:35", "two pair " + Tag(2, 2, 5, 5)); A(Tag(1, 2, 3, 4) == "롱 스트레이트:40", "long straight " + Tag(1, 2, 3, 4));
        A(Tag(3, 3, 3, 5, 5) == "풀하우스:95", "full house " + Tag(3, 3, 3, 5, 5)); A(Tag(4, 4, 4, 4) == "포카드:96", "four " + Tag(4, 4, 4, 4));
        A(Tag(2, 2, 2, 2, 2) == "파이브카드:100", "five " + Tag(2, 2, 2, 2, 2)); A(Tag(1, 2, 3, 4, 5) == "롱 스트레이트:60", "long 5");
        S = One(C(L("bat", "goblin", "orc"))); S.dice = D((6, 0), (6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].t == "orc", "four-kind pierces one behind");
        // 처치 뒤 뒤 적은 적 턴 동안 위층에서 쉬고, 적 턴 끝에 내려온다
        S = One(C(L("bat", "imp"))); S.dice = D((6, 0)); R.ResolvePlayer(S); A(R.Held(S, 0) && S.cols[0][0].t == "imp", "hold after kill");
        ev = R.ResolveEnemies(S); A(S.hp == 50 && !R.Held(S, 0) && ev.Any(e => e.k == "fall"), "held enemy rests"); R.ResolveEnemies(S); A(S.hp == 46, "then acts");
        S = One(C(L("bat", "orc")), "echo"); S.dice = D((6, 0), (2, T0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 24, "echo skips held lane");
        // 혼란: 공격하려던 적은 건너뛰고 대기가 처음부터, 나머지는 평소대로
        { var ms = R.CHARS["mystic"].skill; R.CHARS["mystic"].skill = "confuse"; try {   // 혼란을 쓰는 캐릭터는 지금 없다 (환술사 → 도적, 2026-12-24). 규칙만 확인
        S = One(C(L("slime"), L("goblin"))); S.ch = "mystic"; S.charge = 1; S.cols[0][0].cd = 1; S.cols[1][0].cd = 3; A(R.ToggleFreeze(S) && R.Threat(S) == 0, "confuse threat");
        ev = R.ResolveEnemies(S); A(S.hp == 50 && S.cols[0][0].cd == 3 && S.cols[1][0].cd == 2 && S.charge == 0 && ev.Any(e => e.k == "confuse"), "confuse");
        } finally { R.CHARS["mystic"].skill = ms; } }
        // 모든 스킬 충전: 최대 1, 3처치마다 1 (사용자 2026-12-20)
        S = One(C(L("bat"))); S.ch = "monk"; S.ck = 2; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.charge == 1 && S.ck == 0 && R.ChargeCap(S) == 1 && R.KillsNeed(S) == 3, "3rd kill recharges to 1 " + S.charge + "/" + S.ck);
        S = One(C(L("bat"), L("bat"), L("bat"))); S.dice = D((6, 0), (6, 1), (6, 2)); R.ResolvePlayer(S); A(S.kills == 3 && S.charge == 1, "3 kills -> 1 charge " + S.charge); S = One(C(L("bat"))); S.charge = 1; S.ck = 2; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.charge == 1, "charge never above 1 " + S.charge);
        // 회복: 최대 체력 30%, 적 턴은 평소대로
        S = One(C(L("slime"))); S.ch = "monk"; S.max = 50; S.hp = 20; S.charge = 1; S.cols[0][0].cd = 1; R.ToggleFreeze(S); A(R.Threat(S) == 3, "heal threat");
        R.ResolveEnemies(S); A(S.hp == 24, "heal 7 then slime 3 " + S.hp);   // 수도사 회복 고정 MonkHeal (7, 2026-12-25)
        // 증강 (2026-12-16)
        S = One(C(L("orc")), "shadow"); R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].shadow && S.dice[3].bonus && S.dice[3].v == S.dice.Take(3).Min(d => d.v), "shadow");
        S.dice[0].at = 0; R.Reroll(S); A(S.dice[3].v == S.dice.Take(3).Min(d => d.v), "shadow reroll");
        S = One(C(L("orc")), "pouch"); S.dice = D((5, T0), (2, T0), (1, 0)); R.ResolvePlayer(S); R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].v == 5 && S.dice[3].locked && S.dice[3].bonus, "pouch");
        S = One(C(L("orc")), "brim"); S.charge = 1; R.StartTurn(S); A(S.dice.Count == 4 && S.dice[3].bonus, "brim"); S.charge = 0; R.StartTurn(S); A(S.dice.Count == 3, "brim off");
        S = One(C(L("orc")), "joker"); S.dice = D((1, 0), (4, 0), (4, 0)); A(R.PowerAt(S, 0).tag == "트리플" && R.PowerAt(S, 0).val == 27, "joker");
        S = One(C(L("bat", "goblin")), "ladder"); S.dice = D((2, 0), (3, 0), (4, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 1, "ladder pierce " + S.cols[0][0].hp);
        S = One(C(L("orc"), L("orc"), L("orc")), "fork"); S.dice = D((1, 1), (1, 1), (2, 1), (2, 1)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 9 && S.cols[0][0].hp == 17 && S.cols[2][0].hp == 17, "fork " + string.Join(",", S.cols.Select(c => c[0].hp)));
        S = One(C(L("goblin")), "parry"); S.cols[0][0].cd = 1; S.block = 3; R.ResolveEnemies(S); A(S.cols[0][0].hp == 10 && S.hp == 48, "parry");
        S = One(C(L("bat", "orc")), "spike"); S.dice = D((6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.cols[0][0].hp == 18, "spike");
        A(R.CharOrder.All(id => R.NewGame(3, new Loadout { ch = id }).rerolls == 2), "all chars rerolls 2 (사용자 2026-12-24)");
        // 해금 면: 3면 주사위는 1~3만, 룬은 minFaces 이하
        S = R.NewGame(5, new Loadout { faces = new[] { 3, 3, 3 } });
        for (int k = 0; k < 200; k++) { R.StartTurn(S); A(S.dice.All(d => d.v >= 1 && d.v <= 3), "faces 1-3"); }
        for (int k = 0; k < 100; k++) { var m = R.Mk("rune", 0, S); A(m.rune >= 1 && m.rune <= 3, "rune <= minFaces"); }
        A(!Enumerable.Range(0, 40).Any(_ => R.Offer(S).Any(o => o.id == "six")), "no six seal without 6 face");
        // 각인 예시 (§4): 방패 Lv1 3·3 방어칸 → 12 (방어는 배수 없음), 벼림 Lv1 2 + 보통 2 공격칸 → 8
        S = One(C(L("orc"))); S.dice = new List<Die> { new Die { v = 3, at = DF, mark = new Mark { type = "shield", lv = 1 } }, new Die { v = 3, at = DF, mark = new Mark { type = "shield", lv = 1 } } };
        A(R.PowerAt(S, DF).val == 12, "shield " + R.PowerAt(S, DF).val);
        S.dice = new List<Die> { new Die { v = 2, at = 0, mark = new Mark { type = "forge", lv = 1 } }, new Die { v = 2, at = 0 } }; A(R.PowerAt(S, 0).val == 8, "forge " + R.PowerAt(S, 0).val);
        // 열쇠: 어떤 룬이든 깬다
        S = One(C(L("rune"))); S.cols[0][0].rune = 6; S.dice = new List<Die> { new Die { v = 2, at = 0, mark = new Mark { type = "key", lv = 1 } }, new Die { v = 3, at = 0 } };
        A(R.ProjDmg(S, 0) == 5, "key proj"); R.ResolvePlayer(S); A(S.cols[0][0].hp == 11 && S.cols[0][0].rune == 0, "key breaks rune");
        // 폭풍술사: 방어칸 트리플에도 발동, 턴당 1회, 룬 못 뚫음
        S = One(C(L("orc"), L("orc"), L("rune"))); S.ch = "storm"; S.cols[2][0].rune = 5; S.dice = D((2, DF), (2, DF), (2, DF)); R.ResolvePlayer(S);
        A(S.block == 6 && S.cols[0][0].hp == 21 && S.cols[1][0].hp == 21 && S.cols[2][0].hp == 16, "storm " + string.Join(",", S.cols.Select(c => c[0].hp)));
        R.ResolvePlayer(S); A(S.cols[0][0].hp == 21, "storm once per turn"); R.StartTurn(S); A(!S.stormUsed, "storm resets");
        // 사냥꾼의 표식: 혼자 놓인 공격 주사위만 +3
        S = R.NewGame(3, new Loadout { ch = "hunter" }); A(S.relics.Contains("hmark") && S.hp == R.CHARS["hunter"].hp, "hunter start");
        S.cols = new List<List<Mon>> { new List<Mon> { R.Mk("orc", 0, null) }, new List<Mon> { R.Mk("orc", 0, null) } };
        S.dice = D((4, 0), (5, 1), (5, 1)); A(R.PowerAt(S, 0).val == 7 && R.PowerAt(S, 1).val == 15, "hunter mark");
        A(R.NewGame(3, new Loadout { ch = "gambler" }).dice.Count == 4 && R.NewGame(3, new Loadout { ch = "mystic" }).dice.Count == 3, "gambler 4 dice, rogue 3 (2026-12-25)");
        // 쇠조각: 처치 1, 조각·소환 0, 층 돌파 5×층, 정산 최소 15
        S = One(C(L("split"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.scrap == 1, "scrap split pierce " + S.scrap); // 분열 슬라임 1 + 관통으로 잡은 조각 2마리는 0
        S = One(C(L("orc"))); A(R.ScrapSettle(S) == 15, "scrap min"); S.stage = 0; S.scrap = 0; S.rows = 3; R.NextStage(S); A(S.scrap == 4, "floor scrap 4");
        A(Enumerable.Range(0, 6).Select(R.ScrapFloor).SequenceEqual(new[] { 4, 7, 11, 14, 18, 21 }) && R.ScrapBoss == 28 && R.ScrapKill == 1 && R.PerfectCap == 2, "scrap ~70% integers");
        A(Enumerable.Range(0, 30).All(i => R.ShopFloor(i) == !(R.ActEnd(i) || R.EliteFloor(i))) && R.ShopFloor(0) && !R.ShopFloor(2) && !R.ShopFloor(5) && !R.ShopFloor(17) && R.ShopFloor(R.STAGES.Length), "rest stop after every floor but boss/elite");   // 사용자 2026-12-22
        A(R.ActDieBoon(5) && R.ActDieBoon(11) && !R.ActDieBoon(17) && !R.ActDieBoon(23) && !R.ActDieBoon(4), "act die boon only at act 1-2 ends");
        { var DC = One(C(L("orc")), "fourth"); DC.boons.AddRange(new[] { "boon_die", "boon_die", "boon_die" }); R.StartTurn(DC); A(DC.dice.Count > 6, "no dice cap " + DC.dice.Count); }
        for (int seed = 1; seed <= 300; seed++) for (int st = 0; st < R.STAGES.Length; st++)
            {
                var G = R.STAGES[st]; var Sg = R.NewGame(seed); Sg.stage = st; R.StartStage(Sg);
                var all = Sg.cols.SelectMany(c => c.Select(m => m.t)).Concat(Sg.reinf).ToList();
                int pairs = Sg.cols.Sum(c => c.Count(m => R.Place(m.t).pair)) / 2, pairCost = Sg.cols.SelectMany(c => c).Where(m => R.Place(m.t).pair).Select(m => R.MON[m.t].cost).DefaultIfEmpty(0).First();   // 쌍둥이 짝은 예산·시작 수 밖
                A(Sg.cols.Count == G.cols && all.Sum(x => R.MON[x].cost) - pairs * pairCost <= G.budget && Sg.cols.Sum(c => c.Count) <= G.start + pairs + (G.boss != null ? 1 : 0), $"gen size {seed}/{st}");
                for (int c = 0; c < Sg.cols.Count; c++)
                {
                    var col = Sg.cols[c]; A(col.Count <= G.rows, "rows");
                    if (c == Sg.bossCol) { A(col.Count == 1 && col[0].t == G.boss, "boss col"); continue; }
                    A((col.Count >= 1 || G.wide > 0) && (col.Count == 0 || !R.MON[col[0].t].back) && !col.Any(m => R.MON[m.t].reinfOnly) && col.Count(m => m.t == "orc") <= 1, $"gen col {seed}/{st}/{c}");
                    for (int i = 1; i < col.Count; i++) A(!(col[i].t == "bomb" && col[i - 1].t == "bomb"), "bomb row");
                    foreach (var g in col.GroupBy(m => m.t)) { var p = R.Place(g.Key); A(p.colMax == 0 || g.Count() <= p.colMax, $"colMax {g.Key} {seed}/{st}/{c}"); }
                }
            }
        Debug.Log("asserts done, fails=" + fails);
    }

    public static State Clone(State s)
    {
        return R.Clone(s);   // 새 필드가 조용히 빠지지 않게 규칙 쪽 깊은 복사를 쓴다
    }

    static int Wk(State T) => T.cols.Sum(c => c.Count(m => m.shield || R.MON[m.t].brittle && m.armor > 0));   // 벗길 보호막 + 깰 갑옷

    // 탐욕 봇: 모든 배치를 시뮬레이션해 (피해+12·처치−3·받은 피해) 최대
    static int[] Best(State S)
    {
        // shortcut: 기본 5개까지, tg.Count^6 <= 60000 (열 4개 이하)이면 상한 6개까지 전수 탐색 (6열 층은 8^6=26만이라 느려서 5개), 넘는 주사위는 방어칸 (증강 주사위가 많으면 7^n이 터진다)
        var tg = new List<int> { T0, DF }; tg.AddRange(Enumerable.Range(0, S.cols.Count).Where(c => S.cols[c].Count > 0 && !R.Held(S, c)));   // 빈 열·쉬는 열은 대상 아님
        int n = S.dice.Count; var free = Enumerable.Range(0, n).Where(i => R.CanUse(S.dice[i])).OrderBy(i => S.dice[i].kind == null).ToList(); int nf = Math.Min(free.Count, R.DiceCap); while (nf > 5 && Math.Pow(tg.Count, nf) > 60000) nf--; double bs = -1e9; int[] ba = null;   // 임시 주사위 먼저, 잠긴 주사위는 트레이 고정
        int total = (int)Math.Pow(tg.Count, nf);
        for (int k = 0; k < total; k++)
        {
            var a = new int[n]; for (int j = 0; j < n; j++) a[j] = R.CanUse(S.dice[j]) ? DF : T0; for (int j = 0, x = k; j < nf; j++, x /= tg.Count) a[free[j]] = tg[x % tg.Count];
            if (a.Where(x => x != T0).GroupBy(x => x).Any(g => g.Count() > R.MaxPerSlot)) continue;
            var T = Clone(S); for (int i = 0; i < n; i++) T.dice[i].at = a[i];
            var mons = T.cols.SelectMany(c => c).ToList(); int h0 = mons.Sum(m => m.hp); int w0 = Wk(T); var pev = R.ResolvePlayer(T);
            double sc; if (R.Cleared(T)) sc = 1e6; else { int dealt = h0 - mons.Sum(m => Math.Max(0, m.hp)), kills = pev.Count(e => e.k == "kill"), hp = T.hp; R.ResolveEnemies(T); sc = dealt + 12 * kills - 3 * (hp - T.hp) + 6 * (w0 - Wk(T)); }   // 처치는 이벤트로 센다 (예전 마릿수 차이: 분열 슬라임을 잡으면 -1마리라 영영 안 때려 봇이 멈춤)
            if (sc > bs) { bs = sc; ba = a; }
        }
        return ba;
    }

    static string StartRelic;
    public static int Play(int seed, bool all = false)   // all = 18층 끝까지 (막간 포함), 아니면 1막(6층) 클리어 = 6
    {
        var S = LastS = Init != null ? Init(seed) : R.NewGame(seed, new Loadout { ch = BotChar, faces = BotFaces ?? new[] { 6, 6, 6 }, ember = BotEmber, rust = BotRust(BotEmber) }); if (StartRelic != null) { if (StartRelic != "none") R.PickRelic(S, StartRelic); } else if (S.relics.Count == 0) R.PickRelic(S, R.Offer(S)[0].id);
        int earn0 = Earned(S);
        for (int guard = 0; guard < 400; guard++)
        {
            bool firstRoll = true;
            if (R.InstantSkill(R.Ch(S).skill)) while (S.charge > 0 && R.UseJoker(S)) { }   // 도박사: 조커 주사위는 바로 가져온다
            while (S.rerolls > 0 || R.Has(S, "toss") && R.TossNext(S))
            {
                var cnt = S.dice.GroupBy(d => d.v).Select(g => (v: g.Key, n: g.Count())).OrderByDescending(g => g.n).ThenByDescending(g => g.v).First();
                if (cnt.n >= 3) break;
                if (R.Has(S, "calm") && firstRoll && cnt.n >= 2) break;   // 평정심: 첫 굴림에 족보가 있으면 멈춘다
                firstRoll = false;
                if (R.Has(S, "toss") && cnt.n < 2) foreach (var d in S.dice) if (!d.curse && !d.bound) { d.at = R.Tray; d.locked = false; }   // 던져 버려: 짝이 없으면 전부 트레이·해제로 굴려 공짜 리롤을 쓴다
                foreach (var d in S.dice) if (!d.curse) d.locked = cnt.n >= 2 && d.v == cnt.v; if (R.Reroll(S) == null) break;   // 봉인
            }
            if (R.Has(S, "flip") && !S.flipUsed)   // 뒤집개: 트레이 주사위 하나를 뒤집어 다른 트레이 주사위와 짝이 되면 뒤집는다 (이미 짝이 있으면 안 함)
            {
                var tr = Enumerable.Range(0, S.dice.Count).Where(i => S.dice[i].at == R.Tray).ToList();
                if (!tr.GroupBy(i => S.dice[i].v).Any(g => g.Count() >= 2))
                    foreach (int i in tr) { if (tr.Any(j => j != i && S.dice[j].v == 7 - S.dice[i].v) && R.CanFlip(S, i)) { R.Flip(S, i); break; } }
            }
            var b = Best(S); for (int i = 0; i < b.Length; i++) S.dice[i].at = b[i];
            var sk = R.Ch(S).skill;   // 스킬 정책 (design/characters-uniques.md 6절)
            if (!R.InstantSkill(sk) && S.charge > 0 && (R.Threat(S) >= 8 || sk == "bolt" && Enumerable.Range(0, S.cols.Count).Count(c => S.cols[c].Count > 0 && !R.Held(S, c)) >= 3))
            { R.ToggleFreeze(S); if (sk == "focus" || sk == "vital" || sk == "bolt") { b = Best(S); for (int i = 0; i < b.Length; i++) S.dice[i].at = b[i]; } }
            R.ResolvePlayer(S);
            if (!R.Cleared(S)) { R.ResolveEnemies(S); if (S.hp <= 0) return Init != null ? S.stage % 6 : S.stage; }
            if (R.Cleared(S))
            {
                TurnSum[S.stage] += S.turn; TurnCnt[S.stage]++; EarnSum[S.stage] += Earned(S) - earn0; FaceSum[S.stage] += S.faces.Sum(); RelicSum[S.stage] += S.relics.Count; HpPct[S.stage] += S.hp * 100 / Math.Max(1, S.max);
                if (!all && S.stage == 5) return 6;
                if (Init != null && S.stage % 6 == 5) return 6;   // 막 하나만 (BotAct)
                if (S.stage == 17 || S.stage == R.STAGES.Length - 1) return 18;   // 봇 통계는 1~3막 (4·5막 2026-12-22 뒤에도 18층 기준 유지)
                if (R.ActEnd(S.stage)) R.ActMend(S);   // 막 이동 회복 (사용자 2026-12-23)
                if (R.ActDieBoon(S.stage) && !NoBuild) R.ActBreak(S, "boon_die");   // 1·2막 끝 뼈 주사위 +1 (사용자 2026-12-22)
                if (!R.ShopFloor(S.stage)) { } else if (NoBuild) { if (S.hp < S.max * .45) R.Rest(S); } else if (BotShop) { ShopPolicy(S); LeftSum[S.stage] += S.scrap; } else { var o = R.Offer(S); bool full = R.RelicFull(S); if (S.hp < S.max * .45 || !full && o.Count == 0) R.Rest(S); else if (full) R.TakeDie(S, R.DieOffer(S)); else R.PickRelic(S, o[0].id); }
                R.NextStage(S);   // 교체는 안 한다 (과소평가) earn0 = Earned(S);
            }
            else R.StartTurn(S);
        }
        if (Init != null && TimeOut++ < 3) Debug.Log($"BOTSTALL stage {S.stage} turn {S.turn} hp {S.hp} cols " + string.Join(" | ", S.cols.Select(c => string.Join(",", c.Select(m => m.t + ":" + m.hp + (m.armor > 0 ? "a" + m.armor : "") + (m.rune > 0 ? "r" + m.rune : "") + (m.shield ? "s" : ""))))) + " dice " + string.Join(",", S.dice.Select(d => d.v + (d.curse ? "c" : "") + (d.bound ? "b" : ""))) + " held " + string.Join("", Enumerable.Range(0, S.cols.Count).Select(c => R.Held(S, c) ? "H" : ".")) + " seal " + S.seal + " best " + string.Join(",", Best(S)));
        return Init != null ? S.stage % 6 : S.stage;
    }

    // 층별 적 구성 (3막 밸런스 2026-12-19): 200시드 평균 마릿수·총 체력·최대 한 방 (보스 제외 일반 적)
    static void Spawns()
    {
        for (int st = 6; st < 30; st++)
        {
            double n = 0, hp = 0; int top = 0;
            for (int sd = 1; sd <= 200; sd++)
            {
                var S = R.NewGame(sd * 7919); S.stage = st; R.StartStage(S);
                var all = S.cols.SelectMany(c => c).Where(m => !R.MON[m.t].boss).Concat(S.reinf.Select(t => R.Mk(t, st, S))).ToList();
                n += all.Count; hp += all.Sum(m => m.hp); if (all.Count > 0) top = Math.Max(top, all.Max(m => m.atk));
            }
            Debug.Log($"SPAWN stage {st} mons {n / 200:0.0} hp {hp / 200:0} maxatk {top}");
        }
    }

    // 막 하나를 빌드 단계별로 (사용자 2026-12-19 밸런스). DK_ACT="12:555:2,12:666:5" = 시작 층:눈:유물 수(고유 제외, 막간 보상은 막 수만큼)
    static Func<int, State> Init; static int TimeOut;
    static void BotAct(string spec, int N)
    {
        BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight"; BotShop = true;
        foreach (var one in spec.Split(','))
        {
            var p = one.Split(':'); int st = int.Parse(p[0]); var fc = p[1].Select(ch => ch - '0').ToArray(); int nr = int.Parse(p[2]);
            Init = seed => { var S = R.NewGame(seed, new Loadout { ch = BotChar, faces = fc }); for (int a = 0; a < Math.Min(st / 6, 2); a++) R.ActBreak(S, "boon_die"); S.stage = st;   /* 1·2막 끝 뼈 주사위 (2026-12-22) */ for (int k = 0; k < nr; k++) { var o = R.Offer(S); if (o.Count > 0 && !R.RelicFull(S)) R.PickRelic(S, o[0].id); } S.hp = S.max; R.StartStage(S); return S; };
            TimeOut = 0; var hist = new int[7]; for (int s = 1; s <= N; s++) hist[Play(s * 7919, true)]++;
            double tt = Enumerable.Range(st, 6).Sum(i => TurnCnt[i] == 0 ? 0 : TurnSum[i] / (double)TurnCnt[i]);
            Debug.Log($"BOTACT {one} {BotChar} n={N} clear {hist[6] * 100 / N}%  hist {string.Join(" ", hist)}  turns {string.Join(" ", Enumerable.Range(st, 6).Select(i => TurnCnt[i] == 0 ? "-" : (TurnSum[i] / (double)TurnCnt[i]).ToString("0.0")))}  sum {tt:0}  timeout {TimeOut}  faces {string.Join(" ", Enumerable.Range(st, 6).Select(i => TurnCnt[i] == 0 ? "-" : (FaceSum[i] / (double)TurnCnt[i]).ToString("0.0")))}  relics {string.Join(" ", Enumerable.Range(st, 6).Select(i => TurnCnt[i] == 0 ? "-" : (RelicSum[i] / (double)TurnCnt[i]).ToString("0.0")))}  earn {string.Join(" ", Enumerable.Range(st, 6).Select(i => TurnCnt[i] == 0 ? "-" : (EarnSum[i] / (double)TurnCnt[i]).ToString("0.0")))}  hp% {string.Join(" ", Enumerable.Range(st, 6).Select(i => TurnCnt[i] == 0 ? "-" : (HpPct[i] / (double)TurnCnt[i]).ToString("0")))}");
            Array.Clear(EarnSum, 0, EarnSum.Length); Array.Clear(HpPct, 0, HpPct.Length);
            Array.Clear(FaceSum, 0, FaceSum.Length); Array.Clear(RelicSum, 0, RelicSum.Length);
            Array.Clear(TurnSum, 0, TurnSum.Length); Array.Clear(TurnCnt, 0, TurnCnt.Length);
        }
        Init = null; BotShop = false;
    }

    // 18층 실제 런 측정 (사용자 2026-12-19: 빌드가 막마다 자라고 3막은 빌드로 깨게). noBuild = 상점·유물 없이 시작 구성 그대로
    static int Earned(State S) => S.scrapKill + S.scrapBoss + S.scrapPerfect;   // 층 돌파 쇠조각(고정 225)을 뺀 층별 벌이
    static long[] EarnSum = new long[30]; static long[] HpPct = new long[30];   // 층을 깬 순간 남은 체력 %
    static bool NoBuild; static long[] FaceSum = new long[30], RelicSum = new long[30], LeftSum = new long[30];
    static void BotFull(int N, bool noBuild)
    {
        NoBuild = noBuild; BotShop = !noBuild; BotFaces = (int[])R.RunFaces.Clone(); BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight"; StartRelic = noBuild ? "none" : null;
        Array.Clear(FaceSum, 0, FaceSum.Length); Array.Clear(RelicSum, 0, RelicSum.Length); Array.Clear(LeftSum, 0, LeftSum.Length); ShopSpent = 0; ShopRuns = 0;
        var hist = new int[19]; for (int s = 1; s <= N; s++) hist[Play(s * 7919, true)]++;
        string Per(Func<int, string> f) => string.Join(" ", Enumerable.Range(0, 18).Select(f));
        string Avg(long[] a, int i, string fmt) => TurnCnt[i] == 0 ? "-" : (a[i] / (double)TurnCnt[i]).ToString(fmt);
        int reach(int st) => hist.Skip(st).Sum();
        Debug.Log($"BOTFULL {(noBuild ? "nobuild" : "shop")} char={BotChar} n={N} win {hist[18] * 100 / N}%  act1 {reach(6) * 100 / N}% act2 {reach(12) * 100 / N}%  hist {string.Join(" ", hist)}");
        Debug.Log("BOTFULL turns " + Per(i => Avg(TurnSum, i, "0.0")) + $"  | act2-3 total {Enumerable.Range(6, 12).Sum(i => TurnCnt[i] == 0 ? 0 : TurnSum[i] / (double)TurnCnt[i]):0}");
        Debug.Log("BOTFULL faces " + Per(i => Avg(FaceSum, i, "0.0")) + "\nBOTFULL relics " + Per(i => Avg(RelicSum, i, "0.0")) + "\nBOTFULL left " + Per(i => R.ShopFloor(i) ? Avg(LeftSum, i, "0") : "."));
        Array.Clear(TurnSum, 0, TurnSum.Length); Array.Clear(TurnCnt, 0, TurnCnt.Length); NoBuild = false; BotShop = false; BotFaces = null; StartRelic = null;
    }

    // 쉼터 봇 (Core/Shop.cs): 체력 50% 미만이면 휴식. 눈이 5 미만인 주사위가 있고 새길 돈이 있으면 대장장이(가장 낮은 눈부터, 한 번에 15씩 쇠조각이 닿는 만큼. 새기면 그 쉼터에서 인첸트는 못 한다).
    // 아니면 상점: 살 수 있는 유물 → 이번 방문에 유물을 하나도 못 샀으면 임시 주사위. 아무것도 못 샀고 쇠조각 30 이상이면 한 번 리롤해 다시 본다. 교체는 안 한다.
    static bool BotShop; public static int ShopSpent, ShopRuns;
    static void ShopPolicy(State S)
    {
        R.PayFloor(S);
        int Carvable() { int bi = -1; for (int i = 0; i < R.OwnedDice(S); i++) if (R.CanCarveRun(S, i) && (bi < 0 || S.faces[i] < S.faces[bi])) bi = i; return bi; }
        if (S.hp < S.max * .5) R.Rest(S);
        else if (S.faces.Min() < 5 && Carvable() >= 0) { for (int g = 0; g < 12; g++) { int bi = Carvable(); if (bi < 0) break; R.CarveRun(S, bi); } }
        else
        {
            R.OpenShop(S); bool gotRelic = false;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int g = 0; g < 12; g++)
                {
                    int ri = -1; for (int i = 0; i < S.shop.Count; i++) if (S.shop[i].kind == "relic" && R.CanBuy(S, i) && !R.NeedsDrop(S, i)) { ri = i; break; }
                    if (ri >= 0) { gotRelic |= R.Buy(S, ri); continue; }
                    int di = S.shop.FindIndex(x => x.kind == "die"); if (!gotRelic && S.tdie == null && di >= 0 && R.CanBuy(S, di)) { R.Buy(S, di); continue; }
                    break;
                }
                if (pass == 0 && !S.shopBought && S.scrap >= 30 && R.CanRerollShop(S)) R.RerollShop(S); else break;
            }
            R.LeaveShop(S);
        }
        ShopSpent += S.scrapSpent; ShopRuns++;
    }

    // DK_FACES=123 (모든 주사위 1~3만), DK_CHAR=knight — 진행 단계별 밸런스 측정
    static int[] BotFaces; static string BotChar = "knight";
    static long[] TurnSum = new long[30]; static int[] TurnCnt = new int[30];
    static string Turns() { var t = string.Join(" ", Enumerable.Range(0, 6).Select(i => TurnCnt[i] == 0 ? "-" : (TurnSum[i] / (double)TurnCnt[i]).ToString("0.0"))); Array.Clear(TurnSum, 0, TurnSum.Length); Array.Clear(TurnCnt, 0, TurnCnt.Length); return t; }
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
    // 무한 탑 (사용자 2026-12-19): 18층 뒤로 3막 배치 되풀이, 보스 순환, 세기는 계속 오른다
    static void EndlessTests()
    {
        A(R.Stage(29) == R.STAGES[29] && R.Endless(30) && !R.Endless(29) && R.ActEnd(29), "endless stage access");
        A(R.Stage(35).boss == "lich" && R.Stage(41).boss == "archmage" && R.Stage(47).boss == "blindking" && R.Stage(53).boss == "bellkeeper" && R.Stage(59).boss == "fate" && R.Stage(65).boss == "lich" && R.Stage(30).boss == null, "endless boss cycle");
        int prevHp = 0;
        for (int st = 30; st < 52; st++)
        {
            var S = R.NewGame(st); S.stage = st; R.StartStage(S); int n = S.cols.Sum(c => c.Count) + S.reinf.Count;
            A(n > 0 && S.cols.Count == R.Stage(st).cols, "endless floor builds " + st);
            int hp = R.Mk("wraith", st, null).hp; A(hp > prevHp, "endless gets harder " + st + " " + hp); prevHp = hp;
        }
        A(Math.Abs(R.HpK(32) / R.HpK(31) - R.EndlessHpX) < 1e-9 && Math.Abs(R.HpK(30) / R.HpK(29) - R.EndlessHpX) < 1e-9, "endless hp xEndlessHpX per wave");
        A(R.Stage(30).every == 1 && R.Stage(30).pool.Contains("jailer") && R.Stage(30).pool.Contains("oddeye") && !R.Stage(30).pool.Contains("lich"), "endless pours all non-boss monsters");
        var d = new MetaData(); MetaRules.CommitRun(d, 37, true, 100, "knight");
        A(d.best == 30 && d.endlessBest == 37 && d.wins == 1 && d.emberOpen, "endless commit keeps best 18, endless best 25");
    }

    static void Acts()
    {
        A(R.STAGES.Length == 30, "30 stages");
        for (int st = 0; st < R.STAGES.Length; st++)
        {
            var G = R.STAGES[st]; A((G.boss != null && R.MON[G.boss].boss) == (st % 6 == 5), "boss floor " + st); if (st >= 6) A(G.cols == 6, "6 cols " + st);
            A(G.pool.All(t => R.MON[t].cost > 0), "no cost-0 in pool " + st);
        }
        for (int s = 0; s < 6; s++) { A(Math.Abs(R.HpK(s) - (1 + .1 * s)) < 1e-9 && Math.Abs(R.AtkK(s) - (1 + .15 * s)) < 1e-9, "act1 curve " + s); }
        A(R.HpK(17) > R.HpK(11), "act curve rises");   // 1막 +10% 곡선(2026-12-21)부터 2막 첫 층이 1막 끝보다 높다: 톱니 검사 뺌
        { var C = R.NewGame(1); C.scrap = 9999; while (C.relics.Count < 12) R.PickRelic(C, R.Offer(C)[0].id); A(C.relics.Count == 12 && !R.RelicFull(C), "no relic cap (12 held)"); R.OpenShop(C); int ri = C.shop.FindIndex(x => x.kind == "relic"); A(!R.NeedsDrop(C, ri) && R.Buy(C, ri) && C.relics.Count == 13, "buy 13th relic without swap"); }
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
        A(R.ArmorAt(S, 0, S.cols[0][0]) == R.ActArmor[1] + 2 && R.ArmorAt(S, 1, S.cols[1][0]) == R.ActArmor[1], "warden guards neighbour");
        // 철갑 대장(엘리트) 옆 열: 방어 없는 적도 +2 → 6 하나는 4 (웹판 1.0.261222.0729 제보: 배지에 방어도가 안 보였다)
        foreach (var col in S.cols) col.Clear(); S.cols[3].Add(R.Mk("iron_captain", 8, S)); S.cols[4].Add(R.Mk("goblin", 8, S)); S.dice = new List<Die> { new Die { v = 6, at = 4 } };
        A(R.ArmorAt(S, 4, S.cols[4][0]) == System.Math.Max(R.MON["goblin"].armor, R.ActArmor[1]) + 2 && R.ProjDmg(S, 4) == 6 - R.ArmorAt(S, 4, S.cols[4][0]), "elite guards neighbour: 6 -> " + R.ProjDmg(S, 4));
        // 궁수: 뒷줄에서 쏜다
        foreach (var col in S.cols) col.Clear(); S.cols[2].Add(R.Mk("goblin", 8, S)); var ar = R.Mk("archer", 8, S); ar.cd = 1; S.cols[2].Add(ar); S.dice.Clear(); S.block = 0; int hp0 = S.hp = 99;
        A(R.Threat(S) >= ar.atk, "archer in threat"); R.ResolveEnemies(S); A(S.hp == hp0 - ar.atk, "archer fires from back " + S.hp);
        // 간수: 다음 턴 방어칸 잠금
        foreach (var col in S.cols) col.Clear(); var jl = R.Mk("jailer", 13, S); jl.cd = 1; S.cols[0].Add(jl); S.cols[1].Add(R.Mk("slime", 13, S)); R.ResolveEnemies(S); R.StartTurn(S);
        A(S.noDef, "jailer locks defense"); S.dice[0].at = R.Def; A(R.PowerAt(S, R.Def).val == 0, "locked def gives no block"); R.StartTurn(S); A(!S.noDef, "lock lasts one turn");
        // 구울: 안 맞으면 자란다
        foreach (var col in S.cols) col.Clear(); var gh = R.Mk("ghoul", 9, S); gh.cd = 9; S.cols[0].Add(gh); int a0 = gh.atk; R.ResolveEnemies(S); A(gh.atk == a0 + 1, "ghoul grows");
        // 대마법사: 행동마다 봉인↔무딤
        foreach (var col in S.cols) col.Clear(); var am = R.Mk("archmage", 11, S); S.cols[2].Add(am); R.StartTurn(S); A(S.seal && !S.dull, "tome starts sealed");
        am.cd = 1; R.ResolveEnemies(S); R.StartTurn(S); A(!S.seal && S.dull, "tome flips to dull");
        // 눈먼 왕: 근위대 5명 → 다 잡으면 2턴 비틀거림 → 다시 근위대 / 절반 아래면 2페이즈 (폭탄 2턴마다 2, 룬 3턴마다)
        var KS = R.NewGame(1); KS.stage = 17; R.StartStage(KS); KS.reinf.Clear(); var kg = R.King(KS); int kc = KS.bossCol;
        A(kg != null && kg.mode == 0 && R.Held(KS, kc) && R.GuardsLeft(KS) == 5, "king hides behind 5 guards " + R.GuardsLeft(KS));
        A(KS.cols.Where((col, i) => i != kc).All(col => col.Count > 0 && col[0].Def.kguard && col[0].atk == R.KingGuardAtk && col[0].cd == 1), "guards in front, atk 5, spears up");
        KS.dice = new List<Die> { new Die { v = 6, at = kc }, new Die { v = 6, at = kc } }; A(R.ProjDmg(KS, kc) == 0, "hidden king takes no damage"); KS.dice.Clear();
        foreach (var col in KS.cols) col.RemoveAll(m => m.Def.kguard); KS.block = 0; KS.hp = KS.max = 9999;
        R.ResolveEnemies(KS); A(kg.mode == 1 && !R.Held(KS, kc), "all guards down -> king staggers in front");
        R.ResolveEnemies(KS); A(kg.mode == 1 && KS.hp == 9999, "staggered king does not act");
        R.ResolveEnemies(KS); A(kg.mode == 0 && R.Held(KS, kc) && R.GuardsLeft(KS) == 5, "stagger ends -> guards return " + R.GuardsLeft(KS));
        foreach (var col in KS.cols) col.RemoveAll(m => m.Def.kguard || m.noScrap); R.ResolveEnemies(KS); kg.hp = kg.max / 2; R.ResolveEnemies(KS); R.ResolveEnemies(KS);
        A(kg.mode == 2 && !R.Held(KS, kc) && R.GuardsLeft(KS) == 0, "half hp -> phase 2 in front");
        R.ResolveEnemies(KS); R.ResolveEnemies(KS); A(KS.cols.Sum(col => col.Count(m => m.t == "bomb")) == 2, "phase 2: two bombs every 2 turns");
        R.ResolveEnemies(KS); A(kg.rune > 0, "phase 2: rune shield every 3 turns");
        // 막간
        var T = R.NewGame(1); T.hp = 5; R.ActBreak(T, "boon_heart"); A(T.max == R.CHARS["knight"].hp + 20 && T.hp == 5 && !T.relics.Contains("boon_heart"), "act break no heal, boon outside relics " + T.max);
        R.ActBreak(T, "boon_die"); R.StartTurn(T); A(T.dice.Count == 4, "bone die adds a die");
        A(R.ScrapFloor(6) == 4 && R.ScrapFloor(4) == 18, "scrap per act");
        // 18층 끝까지 예외 없이 (승률 아님)
        int deep = 0; for (int seed = 1; seed <= 3; seed++) deep = Math.Max(deep, Play(seed, true));
        Debug.Log("ACTS deepest stage reached (3 seeds, 6/6/6 bot): " + deep);
    }

    static void TutorialReplay()
    {
        // 대본 판 그대로 (DiceKnight.Tutorial): 1턴 가운데 페어 퍼펙트 · 2턴 3 잠금 + 리롤 [3,1] → 퍼펙트 둘 · 3턴 방어 · 4턴 트리플 관통
        var T = DiceKnight.Tutorial.BuildState(1); int hp0 = T.hp; Func<int, string> st = c => string.Join(",", T.cols[c].Select(m => m.t + m.hp + "/" + m.cd));
        DiceKnight.Tutorial.ScriptPlace(T, 1); A(R.PowerAt(T, 1).val == 9 && R.ProjPerfect(T, 1), "tut t1 middle pair 9 is perfect");
        R.ResolvePlayer(T); A(T.perfects == 1 && T.cols[1].Count == 0, "tut t1 perfect");
        R.ResolveEnemies(T); A(T.hp == hp0 && T.cols[2][0].cd == 2, "tut t1 no damage, goblin waits " + T.hp + " " + st(2));
        A(T.cols[0][0].t == "bat" && T.cols[0][0].hp == 1 && T.cols[2][0].t == "goblin" && T.cols[2][0].hp == 9, "tut t1 leaves bat 1 / goblin 9: " + st(0) + " | " + st(2));
        // 2턴: 3을 잠그고 리롤 → 풀린 주사위가 3과 1 (Tutorial.BeforeRoll과 같은 값)
        R.StartTurn(T); DiceKnight.Tutorial.ForceDice(T, 2); T.dice[0].locked = true;
        var rr = R.Reroll(T); A(rr != null && rr.SequenceEqual(new[] { 1, 2 }), "tut t2 reroll frees dice 1,2");
        DiceKnight.Tutorial.ScriptPlace(T, 2); A(string.Join(",", T.dice.Select(d => d.v)) == "3,3,1", "tut t2 dice after reroll 3,3,1");
        A(R.ProjPerfect(T, 2) && R.ProjPerfect(T, 0), "tut t2 both placements perfect");
        R.ResolvePlayer(T); A(T.perfects == 3 && T.cols[0][0].t == "slime" && T.cols[2][0].t == "bat", "tut t2 two perfects " + T.perfects);
        R.ResolveEnemies(T); A(T.hp == hp0, "tut t2 no damage " + T.hp);
        Debug.Log($"TUT after t2: L0={st(0)} L1={st(1)} L2={st(2)} reinfCd={T.reinfCd}");
        R.StartTurn(T); DiceKnight.Tutorial.ForceDice(T, 3); A(T.cols[0][0].cd == 1 && R.Threat(T) == 3, "tut t3 slime attacks for 3: " + st(0) + " threat " + R.Threat(T));
        DiceKnight.Tutorial.ScriptPlace(T, 3); R.ResolvePlayer(T); A(T.block == 4, "tut t3 block 4 (2+2)");
        R.ResolveEnemies(T); A(T.hp == hp0 && T.cols[0][0].cd == 3, "tut t3 blocked " + T.hp);
        Debug.Log($"TUT after t3: L0={st(0)} L1={st(1)} L2={st(2)} reinfCd={T.reinfCd}");
        R.StartTurn(T); DiceKnight.Tutorial.ForceDice(T, 4); DiceKnight.Tutorial.ScriptPlace(T, 4); A(R.PowerAt(T, 2).val == 27 && T.cols[2].Count == 2, "tut t4 triple 27 on stack");
        R.ResolvePlayer(T); A(T.cols[2].Count == 0, "tut t4 pierce");
        R.ResolveEnemies(T);
        Debug.Log($"TUT after t4: hp={T.hp} kills={T.kills} charge={T.charge} L0={st(0)} L1={st(1)} L2={st(2)}");
        A(T.hp == hp0, "tut t4 no damage " + T.hp);
    }

    // 등급: 1막 제안에서 전설은 드물고(목표 5%), 3막에선 늘어난다
    // 메타 진행 (MetaRules 순수 규칙 + Meta 저장·백업·마이그레이션). 실제 저장은 건드리지 않는다 (Meta.Prefix = "test_")
    // 불씨 단계 (design/gdd/ember-ascension.md): 녹·룬 범위·회복·보스 불씨·정산 보너스·해금·저장
    static int BotEmber;
    static int[] BotRust(int L) { if (L <= 0) return null; var r = new int[3]; r[0] = 1 << 5; if (L >= 2) r[2] = 1 << 5; if (L >= 5) r[1] = 1 << 5; return r; }   // 봇: 각인이 없으니 2단계부터 녹 하나 더
    static void EmberTests()
    {
        var S = R.NewGame(11, new Loadout { ember = 1, rust = new[] { 1 << 5, 0, 0 } }); bool six = false;
        bool wrong = false; for (int k = 0; k < 600; k++) { var dd = new Die(); R.RollDie(S, 0, dd); if (dd.rusty) six = true; if (dd.rusty != (dd.v == 6)) wrong = true; }
        A(six && !wrong, "rusted face still rolls as rust lump");
        S.dice = new List<Die> { new Die { v = 6, at = 0, rusty = true }, new Die { v = 3, at = 0 } }; int p2 = R.PowerAt(S, 0).val;
        S.dice = new List<Die> { new Die { v = 3, at = 0 } }; A(p2 == R.PowerAt(S, 0).val && p2 > 0, "rust lump scores 0 " + p2);
        var V = One(C(L("orc"), L("orc"), L("orc")), "volley"); V.dice = new List<Die> { new Die { v = 3, at = 0 } }; int v1 = R.PowerAt(V, 0).val; V.dice.Add(new Die { v = 6, at = 1, rusty = true }); V.dice.Add(new Die { v = 6, at = 2, rusty = true }); A(R.PowerAt(V, 0).val == v1, "rust lumps open no column (volley) " + R.PowerAt(V, 0).val + "/" + v1);
        var S2 = R.NewGame(12, new Loadout { ember = 1, rust = new[] { 1 << 4, 1 << 3, 1 << 2 } }); bool bad = false;
        for (int k = 0; k < 600; k++) { int v = R.RuneRoll(S2); if (v >= 3 && v <= 5) bad = true; }
        A(!bad, "rune avoids rusted faces");
        var a = R.NewGame(99); var b = R.NewGame(99, new Loadout { ember = 0, rust = new[] { 1 << 5, 0, 0 } });
        A(string.Join(",", a.dice.Select(x => x.v)) == string.Join(",", b.dice.Select(x => x.v)) && !R.AnyRust(b), "ember 0 ignores rust");
        var h = R.NewGame(3, new Loadout { ember = 6 }); h.hp = 10; R.Rest(h); A(h.hp == Math.Min(h.max, 10 + R.JsRound(h.max * .25)), "ember6 rest 25%");
        var h0 = R.NewGame(3); h0.hp = 1; R.ActBreak(h0, null); A(h0.hp == 1, "act break boon alone no heal"); h0.hp = 1; A(R.ActMend(h0) == h0.max - 1 && h0.hp == h0.max, "act move full heal"); var h4 = R.NewGame(3, new Loadout { ember = 4 }); h4.hp = 1; R.ActMend(h4); A(h4.hp == Math.Min(h4.max, 1 + R.JsRound(h4.max * .5)), "ember4 act move heal half");
        var sc = R.NewGame(3, new Loadout { ember = 3 }); sc.scrap = 400; A(R.ScrapSettle(sc) == 125, "ember scrap bonus " + R.ScrapSettle(sc));
        var bS = R.NewGame(5, new Loadout { ember = 3 }); var boss = R.Mk("lich", 5, bS); boss.cd = 3; boss.hp = boss.max / 2; R.Kindle(bS, boss);
        A(boss.kindled && boss.cd == 1, "ember3 boss kindles");
        var b2 = R.NewGame(5, new Loadout { ember = 2 }); var boss2 = R.Mk("lich", 5, b2); boss2.cd = 3; boss2.hp = 1; R.Kindle(b2, boss2); A(!boss2.kindled && boss2.cd == 3, "ember2 boss no kindle");
        // 메타: 첫 클리어로 열림, 캐릭터별 해금, 녹·그을림 고르기
        var d = MetaRules.Migrate(null); A(MetaRules.EmberUnlocked(d, "knight") == 0, "ember closed");
        MetaRules.CommitRun(d, 18, true, 100, "knight", 0); A(d.emberOpen && MetaRules.EmberUnlocked(d, "knight") == 1, "ember opens on first win");
        MetaRules.SetEmber(d, 1); A(d.emberSel == 1 && MetaRules.RustNeed(d) == 1 && !MetaRules.EmberReady(d), "ember1 needs rust");
        A(MetaRules.ToggleFace(d, 0, 2) != null, "face 2 cannot rust");
        A(MetaRules.ToggleFace(d, 0, 3) == null && MetaRules.EmberReady(d), "rust face 3");
        var lo = MetaRules.ToLoadout(d); A(lo.ember == 1 && lo.rust[0] == 1 << 2, "loadout ember");
        A(MetaRules.ToggleFace(d, 1, 3) != null, "no extra rust");
        MetaRules.SetEmber(d, 2); A(d.emberSel == 1, "ember2 locked");
        MetaRules.CommitRun(d, 18, true, 0, "knight", 1); A(MetaRules.EmberUnlocked(d, "knight") == 2 && MetaRules.EmberUnlocked(d, "mystic") == 1 && MetaRules.EmberBest(d, "knight") == 1, "ember unlock per char");
        MetaRules.SetEmber(d, 2); A(MetaRules.RustNeed(d) == 2 && MetaRules.DarkNeed(d) == 0, "ember2 no marks → extra rust");
        d.scrap = 100; A(MetaRules.Mark(d, 2, 1, "forge") && MetaRules.RustNeed(d) == 1 && MetaRules.DarkNeed(d) == 1, "ember2 with mark → dark");
        A(MetaRules.ToggleFace(d, 2, 1) == null && MetaRules.IsDark(d, 2, 1) && MetaRules.EmberReady(d), "dark mark");
        lo = MetaRules.ToLoadout(d); A(lo.ember == 2 && lo.marks[2][0] == null, "dark mark off in run");
        MetaRules.Select(d, "mystic"); A(d.emberSel == 1, "char switch clamps ember");
        MetaRules.SetEmber(d, 0); lo = MetaRules.ToLoadout(d); A(lo.ember == 0 && lo.rust == null && lo.marks[2][0] != null, "ember off: normal run");
        var m3 = MetaRules.Migrate(new MetaData { ver = 2, emberSel = 5, rust = null, dark = new[] { 63 }, ember = null });
        A(m3.ver == MetaRules.Ver && m3.emberSel == 0 && m3.rust.Length == 3 && m3.dark.All(x => x == 0), "migrate v3");
    }

    static void MetaTests()
    {
        var d = MetaRules.Migrate(null);
        A(d.ver == MetaRules.Ver && d.faces.All(f => f == 3) && d.selectedChar == "knight" && d.blueprints.SequenceEqual(new[] { "forge" }), "meta new save");
        A(R.CharOrder.Where(c => R.CHARS[c].cost == 0).All(d.chars.Contains), "meta free chars owned");
        var lo = MetaRules.ToLoadout(d); A(lo.faces.All(f => f == 3) && lo.ch == "knight", "meta loadout new");
        // 눈 새기기: 4→5→6 순서, 쇠조각 부족하면 실패, 6 다음은 없음
        A(!MetaRules.Carve(d, 0), "carve needs scrap"); d.scrap = 200;
        A(MetaRules.Carve(d, 0) && d.faces[0] == 4 && d.scrap == 185, "carve 4 = 15");
        A(MetaRules.Carve(d, 0) && MetaRules.Carve(d, 0) && d.faces[0] == 6 && d.scrap == 90, "carve 5,6 = 35+60");
        A(!MetaRules.Carve(d, 0) && MetaRules.CarveCost(d, 0) == -1 && !MetaRules.Carve(d, 3), "carve max / bad die");
        // 각인: 잠긴 면 불가, 도면 필요, 주사위당 2면, Lv2 상한, 덮어쓰기 25
        A(MetaRules.MarkBlock(d, 1, 4, "forge") != null, "mark locked face");
        A(MetaRules.MarkBlock(d, 0, 1, "shield") != null, "mark needs blueprint");
        A(MetaRules.Mark(d, 0, 1, "forge") && d.scrap == 65 && MetaRules.MarkAt(d, 0, 1).lv == 1, "mark new 25");
        A(MetaRules.Mark(d, 0, 1, "forge") && d.scrap == 15 && MetaRules.MarkAt(d, 0, 1).lv == 2, "mark up 50");
        d.scrap = 500;
        A(!MetaRules.Mark(d, 0, 1, "forge"), "mark lv2 cap");
        A(MetaRules.Mark(d, 0, 2, "forge") && MetaRules.MarkCount(d, 0) == 2, "mark second face");
        A(!MetaRules.Mark(d, 0, 3, "forge") && MetaRules.MarkBlock(d, 0, 3, "forge") != null, "mark max 2 per die");
        A(MetaRules.UnlockBlueprint(d, "shield") && !MetaRules.UnlockBlueprint(d, "shield") && !MetaRules.UnlockBlueprint(d, "nope"), "blueprint once");
        int sc = d.scrap; A(MetaRules.MarkCostFor(d, 0, 1, "shield") == R.MarkCost && MetaRules.Mark(d, 0, 1, "shield") && d.scrap == sc - R.MarkCost && MetaRules.MarkAt(d, 0, 1).type == "shield" && MetaRules.MarkAt(d, 0, 1).lv == 1, "mark overwrite 25 → Lv1");
        lo = MetaRules.ToLoadout(d); A(lo.marks[0][0].type == "shield" && lo.marks[0][1].type == "forge" && lo.marks[0][1].lv == 1, "meta loadout marks"); // 면2는 한 번만 각인됨 (Lv2였던 면1은 shield로 덮어씀)
        // 캐릭터: 영입하면 선택, 두 번 못 삼, 없는 캐릭터 선택 불가
        sc = d.scrap; A(MetaRules.Recruit(d, "gambler") && d.selectedChar == "gambler" && d.scrap == sc - R.CHARS["gambler"].cost, "recruit");
        A(!MetaRules.Recruit(d, "gambler") && !MetaRules.Select(d, "nope") && MetaRules.Select(d, "knight"), "recruit once / select");
        // 출정 맥동: 각인(빈 칸 25)만 살 수 있어도 '살 것 있음'
        var e = MetaRules.Migrate(null); for (int i = 0; i < 3; i++) e.faces[i] = 6; foreach (var t in MetaRules.MarkTypes) if (!e.blueprints.Contains(t)) e.blueprints.Add(t); foreach (var c in R.CharOrder) if (!e.chars.Contains(c)) e.chars.Add(c);
        A(MetaRules.CheapestOption(e) == R.MarkCost, "cheapest counts empty mark slot");
        for (int i = 0; i < 3; i++) for (int f = 1; f <= 2; f++) { var m = MetaRules.MarkAt(e, i, f); m.type = "forge"; m.lv = 2; }
        A(MetaRules.CheapestOption(e) == int.MaxValue, "cheapest ignores overwrite when all done");
        // 정산: 기록과 쇠조각 한 번에
        var r = MetaRules.Migrate(null); MetaRules.CommitRun(r, 6, false, 40); MetaRules.CommitRun(r, 3, true, 15);
        A(r.scrap == 55 && r.best == 6 && r.runs == 2 && r.wins == 1 && r.lastResult == 2, "commit run");
        // 런 중 쇠조각 출처별 집계 = 합계
        var S = R.NewGame(5); S.stage = 0; R.StartStage(S); R.NextStage(S); A(S.scrapFloor == 4 && S.scrap == S.scrapFloor + S.scrapKill + S.scrapBoss, "scrap sources");
        // 마이그레이션: v1 저장(tips, 이상한 값) → v2
        var v1 = new MetaData { ver = 0, scrap = -5, faces = new[] { 9, 1 }, tips = new List<string> { "hubSeen" }, chars = new List<string> { "ghost" }, selectedChar = "ghost", best = 99 };
        v1.marks = MetaData.NewMarks(); v1.marks[0] = new MarkSave { type = "forge", lv = 7 }; v1.marks[1] = new MarkSave { type = "bogus", lv = 1 }; v1.marks[2] = new MarkSave { type = "key", lv = 1 }; v1.marks[3] = new MarkSave { type = "key", lv = 1 };
        var m2 = MetaRules.Migrate(v1);
        A(m2.ver == MetaRules.Ver && m2.scrap == 0 && m2.faces.SequenceEqual(new[] { 6, 3, 3 }) && m2.flags.Contains("hubSeen") && m2.tips == null, "migrate basics");
        A(m2.selectedChar == "knight" && !m2.chars.Contains("ghost") && m2.best == R.STAGES.Length, "migrate chars/best");
        A(m2.marks[0].lv == 2 && m2.marks[1].lv == 0 && m2.marks[2].type == "key" && m2.marks[3].lv == 0 && MetaRules.MarkCount(m2, 0) == 2, "migrate marks");
        // 저장·백업: 깨진 저장은 백업에서 복구, 원본은 _corrupt로 남는다
        string keep = Meta.Prefix; Meta.Prefix = "test_";
        try
        {
            Meta.ResetForQa(); Meta.D.scrap = 7; Meta.Save(); Meta.D.scrap = 9; Meta.Save();
            PlayerPrefs.SetString("test_dk_meta", "{broken"); Meta.Load();
            A(Meta.D.scrap == 7 && Meta.LoadNote != null && PlayerPrefs.GetString("test_dk_meta_corrupt", "") == "{broken", "meta restore from backup " + Meta.D.scrap);
            Meta.Save(); A(Meta.Parse(PlayerPrefs.GetString("test_dk_meta_bak", "")) != null, "meta backup never broken");
            PlayerPrefs.SetString("test_dk_meta", "{x"); PlayerPrefs.SetString("test_dk_meta_bak", "{y"); Meta.Load();
            A(Meta.D.scrap == 0 && Meta.D.ver == MetaRules.Ver, "meta both broken → new");
            // v1 플래그 키 → flags
            Meta.ResetForQa(); PlayerPrefs.SetString("test_dk_meta", "{\"scrap\":3}"); PlayerPrefs.SetInt("test_tut_done", 1); Meta.Load();
            A(Meta.D.scrap == 3 && Meta.Flag("tut_done") && !Meta.Flag("tut_hub"), "meta legacy flags");
            Meta.CommitRun(2, false, 15); Meta.Load(); A(Meta.D.scrap == 18 && Meta.D.runs == 1, "meta commit persisted");
        }
        finally { Meta.ResetForQa(); Meta.Prefix = keep; Meta.Unload(); }
    }

    static void Rarity()
    {
        int[] Share(int stage) { var c = new int[3]; for (int s = 1; s <= 400; s++) { var S = R.NewGame(s); S.stage = stage; foreach (var r in R.Offer(S)) c[R.Rarity(r.id)]++; } return c; }
        var a0 = Share(0); var a1 = Share(1); var a3 = Share(12); int n1 = a1.Sum(), n3 = a3.Sum();
        A(a0[1] == 0 && a0[2] == 0 && a0[0] > 0, "first shop common only " + string.Join(",", a0));
        A(a1[1] * 100 < n1 * 12 && a1[2] * 100 < n1 * 4 && a1[0] > 0, "2nd shop rare/legend low " + string.Join(",", a1));
        A(a3[1] > 0 && a3[2] > 0 && a3[2] * n1 > a1[2] * n3 && a3[1] * n1 > a1[1] * n3, "rarity grows by floor " + string.Join(",", a3));
        A(R.RareOdds(0) == 0 && R.LegendOdds(0) == 0 && R.RareOdds(99) == 35 && R.LegendOdds(99) == 12, "rarity odds caps");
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

    // 2026-12-17 유물 50종 (design/relics-50.md §3, RELIC_CONTRACT.md). 지표: 기사(페어 ×1.5, 트리플 ×3, 스트레이트 ×2, 투페어 ×2.5, 롱 ×4, 풀하우스 ×5, 포카드 ×6, 파이브 ×10)
    static readonly string[] NEW50 = { "halfstep", "stairs", "twopair", "feast", "pairguard", "volley", "lonekey", "siege", "domino", "hone", "vanguard", "chase", "tiny", "bigdie", "oath", "flip", "pin", "blood", "toss", "calm", "even", "smallfry", "lucky7", "ace", "wild6", "brand", "chains", "bash", "gate", "bandage", "riposte", "ward", "overkill", "axe", "hydra", "shard", "twinbolt", "coil", "horn", "eye", "timethief", "growcrown", "ram", "prism", "resonance", "chainrx", "catapult", "phoenix" };   // 성벽 문장·외로운 방패는 방어 배수 삭제로 빠졌다 (2026-12-20)
    static readonly int[] NEW50_RAR = { 0, 1, 0, 1, 0, 0, 0, 1, 1, 1, 1, 0, 2, 2, 2, 0, 1, 0, 1, 0, 0, 0, 0, 1, 2, 0, 0, 1, 1, 0, 2, 1, 1, 1, 2, 1, 1, 1, 0, 0, 0, 2, 1, 2, 2, 2, 0, 2 };
    // 체력 1000짜리 허수아비 열 (피해량을 hp 차이로 잰다)
    static State Fat(string[][] cols, params string[] relics) { var S = One(cols, relics); foreach (var c in S.cols) foreach (var m in c) m.hp = m.max = 1000; return S; }
    static int Lost(State S, int c = 0, int r = 0) => 1000 - S.cols[c][r].hp;
    static State Play1(State S, params (int v, int at)[] d) { S.dice = D(d); S.rerolls = R.MaxRerolls(S); R.ResolvePlayer(S); return S; }   // 리롤을 쓰지 않은 턴 (평정심)
    static bool Chased(State S, int c) => S.chase != null && c < S.chase.Length && S.chase[c];

    static void Relics50()
    {
        R.PerfectSplash = false;   // 이 블록은 퍼펙트 파편 이전 수치로 검증
        try { Relics50Body(); } finally { R.PerfectSplash = true; }
    }

    static void Relics50Body()
    {
        State S; List<Ev> ev; int hp0;
        // --- 등록: 50종 id·등급·유효성
        A(NEW50.Length == 48 && NEW50.Distinct().Count() == 48, "48 distinct ids");
        for (int i = 0; i < NEW50.Length; i++) { var d = R.Relic(NEW50[i]); A(d != null && !string.IsNullOrEmpty(d.name) && !string.IsNullOrEmpty(d.desc) && R.Rarity(d.id) == NEW50_RAR[i], "relic def " + NEW50[i]); A(R.Rarity(NEW50[i]) == d.rar, "rar field " + NEW50[i]); }
        A(NEW50_RAR.Count(x => x == 0) == 19 && NEW50_RAR.Count(x => x == 1) == 18 && NEW50_RAR.Count(x => x == 2) == 11, "rarity table 19/18/11 (주사위 +1 유물은 전설)");
        A(R.RELICS.Select(r => r.id).Distinct().Count() == R.RELICS.Length && R.RELICS.Length >= 79, "relic list unique, >= 79");
        A(R.DiceCap > 6, "DiceCap lifted");
        // --- A. 모으기
        S = Play1(Fat(C(L("orc")), "halfstep"), (3, 0), (4, 0)); A(Lost(S) == 11, "halfstep 3,4 -> 11 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "halfstep"), (3, 0), (4, 0), (6, 0)); A(Lost(S) == 13, "halfstep not for 3 dice");
        S = Play1(Fat(C(L("orc")), "halfstep"), (3, 0), (3, 0)); A(Lost(S) == 9, "halfstep not on pair (pair 1.5 only)");
        S = Play1(Fat(C(L("orc")), "halfstep"), (4, 0)); A(Lost(S) == 4, "halfstep solo none");
        S = Play1(Fat(C(L("orc"))), (3, 0), (4, 0)); A(Lost(S) == 7, "no halfstep without relic");
        A(R.Combo(S, new List<int> { 3, 4 }, true).tag == "" , "combo tag empty without halfstep");
        S = Fat(C(L("orc")), "halfstep"); var cp = R.Combo(S, new List<int> { 3, 4 }, true); A(cp.tag == "아주 작은 스트레이트" && Math.Abs(cp.mult - 1.5) < 1e-9 && !R.Hand(cp.tag), "halfstep tag, not a hand");
        S = Play1(Fat(C(L("orc")), "stairs"), (2, 0), (3, 0), (4, 0)); A(Lost(S) == 23, "stairs 2,3,4 x2.5 -> 23 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "stairs"), (2, 0), (3, 0), (4, 0), (5, 0)); A(Lost(S) == 63, "stairs long x4.5 -> 63 " + Lost(S));
        S = Play1(Fat(C(L("orc"))), (2, 0), (3, 0), (4, 0)); A(Lost(S) == 18, "straight x2 without stairs");
        S = Fat(C(L("orc")), "stairs"); S.dice = D((1, DF), (2, DF), (3, DF)); A(R.PowerAt(S, DF).val == 6, "stairs not on defense");
        S = Play1(Fat(C(L("orc")), "twopair"), (2, 0), (2, 0), (5, 0), (5, 0)); A(Lost(S) == 42, "twopair x2.5+0.5 -> 42 " + Lost(S));
        S = Play1(Fat(C(L("orc"))), (2, 0), (2, 0), (5, 0), (5, 0)); A(Lost(S) == 35, "twopair baseline x2.5");
        S = Play1(Fat(C(L("orc")), "feast"), (3, 0), (3, 0), (3, 0), (5, 0), (5, 0)); A(Lost(S) == 105, "feast full house x5.5 -> 105 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "feast"), (2, 0), (2, 0), (2, 0), (2, 0)); A(Lost(S) == 52, "feast four x6.5 -> 52 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "feast"), (5, 0), (5, 0), (5, 0), (5, 0), (5, 0)); A(Lost(S) == 263, "feast five x10.5 -> 263 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "feast"), (3, 0), (3, 0), (3, 0)); A(Lost(S) == 27, "feast leaves triple");
        S = Play1(Fat(C(L("orc")), "pairguard"), (4, 0), (4, 0)); A(S.block == 3, "pairguard +3 block " + S.block);
        S = Play1(Fat(C(L("orc"), L("orc")), "pairguard"), (4, 0), (4, 0), (2, 1), (2, 1)); A(S.block == 6, "pairguard per slot " + S.block);
        S = Play1(Fat(C(L("orc")), "pairguard"), (3, 0), (4, 0)); A(S.block == 0, "pairguard needs a hand (halfstep-like not)");
        S = Play1(Fat(C(L("orc")), "pairguard"), (2, DF), (2, DF)); A(S.block == 4, "pairguard only attack slots " + S.block);
        // 방어 = 눈의 합 (족보·배수 없음, 2026-12-20)
        S = Play1(Fat(C(L("orc"))), (3, DF), (3, DF)); A(S.block == 6, "def pair is plain sum 6 " + S.block);
        S = Play1(Fat(C(L("orc"))), (1, DF), (2, DF), (3, DF)); A(S.block == 6, "def straight is plain sum 6 " + S.block);
        S = Play1(Fat(C(L("orc"))), (4, DF), (4, DF), (4, DF)); A(S.block == 12 && R.PowerAt(S, DF).mult == 1, "def triple no mult " + S.block);
        foreach (var gone in new[] { "turtle", "bulwark", "cornerstone", "lastwall" }) A(R.Rarity(gone) == 0 && !R.RELICS.Any(r => r.id == gone), "relic removed " + gone);
        { var md = new MetaData { st = new AchStats { relics = new List<string> { "turtle", "iron" } } }; AchRules.Clean(md); A(md.st.relics.Count == 1 && md.st.relics[0] == "iron", "old save drops removed relic id"); }
        // --- B. 흩기
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "volley"), (5, 0), (5, 1), (5, 2)); A(Lost(S, 0) == 8 && Lost(S, 1) == 8 && Lost(S, 2) == 8, "volley 3 slots +3 each");
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "volley"), (5, 0), (5, 1)); A(Lost(S, 0) == 5 && Lost(S, 1) == 5, "volley needs 3 slots");
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "volley"), (4, 0), (4, 0), (2, 1), (3, 2)); A(Lost(S, 0) == 15 && Lost(S, 1) == 5 && Lost(S, 2) == 6, "volley after multiplier (flat)");
        S = One(C(L("rune")), "lonekey"); S.cols[0][0].rune = 3; S.dice = D((5, 0)); A(R.ProjDmg(S, 0) > 0, "lonekey preview"); R.ResolvePlayer(S); A(S.cols[0][0].rune == 0 && S.cols[0][0].hp < S.cols[0][0].max, "lonekey solo ignores rune");
        S = One(C(L("rune")), "lonekey"); S.cols[0][0].rune = 3; S.dice = D((5, 0), (5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].rune == 3 && S.cols[0][0].hp == S.cols[0][0].max, "lonekey not for two dice");
        S = One(C(L("rune"))); S.cols[0][0].rune = 3; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[0][0].rune == 3, "no lonekey, rune holds");
        S = One(C(L("orc"), L("orc"), L("orc")), "siege"); foreach (var c in S.cols) c[0].cd = 1; hp0 = S.hp; S.dice = D((1, 0), (1, 1), (1, 2)); R.ResolvePlayer(S); ev = R.ResolveEnemies(S);
        A(hp0 - S.hp == 24 && ev.Where(e => e.k == "hit").All(e => e.v == 8), "siege 3 slots: -3 per attack " + (hp0 - S.hp));   // ASSUME: reduction applied to each attack before block
        S = One(C(L("orc"), L("orc")), "siege"); foreach (var c in S.cols) c[0].cd = 1; hp0 = S.hp; S.dice = D((1, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(hp0 - S.hp == 20, "siege 1 slot: -1 per attack " + (hp0 - S.hp));
        S = One(C(L("orc"), L("orc"))); foreach (var c in S.cols) c[0].cd = 1; hp0 = S.hp; S.dice = D((1, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(hp0 - S.hp == 22, "no siege baseline");
        S = One(C(L("bat"), L("orc")), "domino"); S.dice = D((6, 0), (4, 1)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 24 - 6, "domino kill left -> right x1.5 " + S.cols[1][0].hp);
        S = One(C(L("orc"), L("bat")), "domino"); S.dice = D((4, 0), (6, 1)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 20, "domino only boosts right");
        S = One(C(L("bat"), L("orc"))); S.dice = D((6, 0), (4, 1)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 20, "no domino baseline");
        S = One(C(L("bat"), L("orc"), L("orc")), "domino"); S.dice = D((6, 0), (4, 2)); R.ResolvePlayer(S); A(S.cols[2][0].hp == 20, "domino skips a gap " + S.cols[2][0].hp);
        S = One(C(L("bat"), L("orc")), "hone"); S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.honeUp == 1, "hone +1 after solo kill " + S.honeUp);
        S.dice = D((5, 1)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 24 - 6, "hone adds to solo sum");
        S = One(C(L("bat"), L("orc")), "hone"); S.honeUp = 3; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.honeUp == 3, "hone cap 3");
        S = One(C(L("bat"), L("orc")), "hone"); S.dice = D((6, 0), (1, 0)); R.ResolvePlayer(S); A(S.honeUp == 0, "hone needs a solo kill");
        S = Play1(Fat(C(L("orc"), L("orc")), "vanguard"), (4, 0), (4, 1)); A(Lost(S, 0) == 6 && Lost(S, 1) == 4, "vanguard leftmost x1.5");
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "vanguard"), (4, 1), (4, 2)); A(Lost(S, 1) == 6 && Lost(S, 2) == 4, "vanguard leftmost USED slot");
        S = Play1(Fat(C(L("orc"), L("orc")), "vanguard"), (4, 0)); A(Lost(S) == 4, "vanguard needs 2 slots");
        S = Fat(C(L("orc"), L("orc")), "chase"); S.dice = D((3, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(Chased(S, 0) && !Chased(S, 1), "chase armed on un-killed slot");   // ASSUME: armed during ResolvePlayer/ResolveEnemies, still set at next turn
        R.StartTurn(S); S.dice = D((3, 0)); R.ResolvePlayer(S); A(Lost(S) == 3 + 7, "chase +4 next turn " + Lost(S));   // ASSUME: +4 flat on that column's attack slot next turn
        S = One(C(L("bat"), L("orc")), "chase"); S.dice = D((6, 0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(!Chased(S, 0), "chase gone when the column changes (kill)");
        // --- C. 주사위
        S = One(C(L("orc")), "tiny"); R.StartTurn(S); A(S.dice.Count == 4 && S.dice.Last().kind == "low" && S.dice.Last().bonus && S.dice.Last().perm, "tiny die perm");
        for (int t = 0; t < 8; t++) { R.StartTurn(S); A(S.dice.Count == 4, "tiny lasts " + t); for (int k = 0; k < 20; k++) { S.rerolls = 2; R.Reroll(S); int v = S.dice.First(d => d.kind == "low").v; A(v >= 1 && v <= 3, "tiny range " + v); } }
        S = One(C(L("orc")), "bigdie"); R.StartTurn(S); A(S.dice.Count == 4 && S.dice.Any(d => d.kind == "high" && d.bonus && d.perm), "bigdie perm"); A(R.MaxRerolls(S) == R.Ch(S).rerolls - 1 && S.rerolls == R.MaxRerolls(S), "bigdie rerolls -1 " + S.rerolls);
        for (int k = 0; k < 30; k++) { S.rerolls = 2; R.Reroll(S); int v = S.dice.First(d => d.kind == "high").v; A(v >= 4 && v <= 6, "bigdie range " + v); }
        S = One(C(L("orc")), "oath"); R.StartTurn(S); A(S.dice.Count == 5, "oath +2 dice " + S.dice.Count);
        S = Play1(Fat(C(L("orc")), "oath"), (6, DF), (6, T0)); A(S.block == 0, "oath: defense dice give no block");
        S = Play1(Fat(C(L("orc")), "oath", "iron"), (6, DF)); A(S.block == 0 && R.Has(S, "iron"), "oath keeps relic block (iron adds at StartTurn)");
        S = One(C(L("orc")), "flip"); S.dice = D((2, T0), (5, T0), (4, 0)); A(R.CanFlip(S, 0) && !R.CanFlip(S, 2), "flip tray only"); A(R.Flip(S, 0) && S.dice[0].v == 5 && S.flipUsed, "flip 2 -> 5");
        A(!R.CanFlip(S, 1) && !R.Flip(S, 1) && S.dice[1].v == 5, "flip once per turn"); R.StartTurn(S); A(!S.flipUsed && R.CanFlip(S, 0), "flip resets next turn");
        S = One(C(L("orc"))); S.dice = D((2, T0)); A(!R.CanFlip(S, 0), "no flip without relic");
        S = One(C(L("orc")), "flip"); S.faces = new[] { 4, 4, 4 }; S.dice = D((3, T0), (1, T0)); A(R.CanFlip(S, 0) && !R.CanFlip(S, 1), "flip needs opposite face unlocked (7-v <= faces)");
        S = One(C(L("orc")), "flip"); S.dice = D((2, T0), (3, T0), (3, T0)); S.dice[0].locked = true; S.dice[1].curse = true; A(!R.CanFlip(S, 0) && !R.CanFlip(S, 1) && R.CanFlip(S, 2), "flip not locked/curse");   // ASSUME: locked dice can't flip (contract says 잠김 아님)
        // --- D. 리롤
        S = One(C(L("orc")), "pin"); S.dice = D((3, T0), (2, T0), (1, T0)); S.dice[0].locked = true; S.rerolls = 2; R.Reroll(S); A(S.dice[0].v == 4, "pin +1 on locked die " + S.dice[0].v);
        R.Reroll(S); A(S.dice[0].v == 4, "pin once per turn");
        S = One(C(L("orc")), "pin"); S.dice = D((3, T0), (5, T0), (1, T0)); S.dice[0].locked = S.dice[1].locked = true; S.rerolls = 2; R.Reroll(S); A(S.dice[0].v == 3 && S.dice[1].v == 6, "pin picks biggest locked die");
        S = One(C(L("orc")), "pin"); S.dice = D((6, T0), (1, T0)); S.dice[0].locked = true; S.rerolls = 2; R.Reroll(S); A(S.dice[0].v == 6, "pin cap 6");
        S = One(C(L("orc")), "pin"); S.dice = D((3, T0)); S.dice[0].locked = true; S.rerolls = 2; A(R.Reroll(S) == null && S.dice[0].v == 3 && S.rerolls == 2, "pin: no empty reroll, no bonus");
        S = One(C(L("orc")), "pin"); S.faces = new[] { 3, 3, 3 }; S.dice = D((3, T0), (1, T0)); S.dice[0].locked = true; S.rerolls = 2; R.Reroll(S); A(S.dice[0].v == 3, "pin capped by unlocked faces");
        S = One(C(L("orc")), "blood"); S.dice = D((3, T0), (2, T0)); S.rerolls = 0; hp0 = S.hp; A(R.BloodNext(S), "blood armed at 0 rerolls"); A(R.Reroll(S) != null && S.hp == hp0 - 3 && S.rerolls == 0 && S.bloodUsed, "blood reroll costs 3 hp");
        A(!R.BloodNext(S) && R.Reroll(S) == null && S.hp == hp0 - 3, "blood once per turn"); R.StartTurn(S); A(!S.bloodUsed, "blood resets");
        S = One(C(L("orc")), "blood"); S.dice = D((3, T0)); S.rerolls = 1; A(!R.BloodNext(S), "blood not while rerolls remain");
        S = One(C(L("orc")), "blood"); S.dice = D((3, 0)); S.rerolls = 0; hp0 = S.hp; A(R.Reroll(S) == null && S.hp == hp0, "blood: empty reroll refused, no hp lost");
        S = One(C(L("orc")), "toss"); S.dice = D((3, T0), (2, T0)); S.rerolls = 2; A(R.TossNext(S), "toss armed"); A(R.Reroll(S) != null && S.rerolls == 2 && S.tossUsed, "toss reroll is free");
        A(!R.TossNext(S) && R.Reroll(S) != null && S.rerolls == 1, "toss once per turn then normal"); R.StartTurn(S); A(!S.tossUsed, "toss resets");
        S = One(C(L("orc")), "toss"); S.dice = D((3, T0), (2, 0)); S.rerolls = 2; A(!R.TossNext(S), "toss not with a placed die");
        S = One(C(L("orc")), "toss"); S.dice = D((3, T0), (2, T0)); S.dice[1].locked = true; S.rerolls = 2; A(!R.TossNext(S), "toss not with a locked die");
        S = Play1(Fat(C(L("orc")), "calm"), (4, 0)); A(Lost(S) == 6, "calm no reroll x1.5 " + Lost(S));
        S = Fat(C(L("orc")), "calm"); S.dice = D((4, 0), (2, T0)); S.rerolls = R.MaxRerolls(S); R.Reroll(S); R.ResolvePlayer(S); A(Lost(S) == 4, "calm off after a reroll");
        S = Play1(Fat(C(L("orc")), "calm"), (4, 0), (4, 0)); A(Lost(S) == 16, "calm +0.5 on pair 1.5 -> 16 " + Lost(S));   // ASSUME: slot value rounded first, then x1.5
        S = Play1(Fat(C(L("orc"), L("orc")), "calm"), (4, 0), (2, 1)); A(Lost(S, 0) == 6 && Lost(S, 1) == 3, "calm every attack slot");
        // --- E. 눈 값
        S = Play1(Fat(C(L("orc")), "even"), (2, 0), (4, 0)); A(Lost(S) == 10, "even +2 per even die -> 10");
        S = Play1(Fat(C(L("orc")), "even"), (3, 0)); A(Lost(S) == 3, "even ignores odd");
        S = Play1(Fat(C(L("orc")), "even"), (4, 0), (4, 0)); A(Lost(S) == 18, "even then pair -> 18");
        S = Play1(Fat(C(L("orc")), "even"), (2, DF)); A(S.block == 2, "even attack only");
        S = Play1(Fat(C(L("orc")), "smallfry"), (1, 0), (2, 0)); A(Lost(S) == 6, "smallfry 1,2 x2 -> 6");
        S = Play1(Fat(C(L("orc")), "smallfry"), (1, 0)); A(Lost(S) == 1, "smallfry not solo");
        S = Play1(Fat(C(L("orc")), "smallfry"), (2, 0), (3, 0)); A(Lost(S) == 10, "smallfry sum 5 ok");
        S = Play1(Fat(C(L("orc")), "smallfry"), (3, 0), (3, 0)); A(Lost(S) == 9, "smallfry sum 6 no");
        S = Play1(Fat(C(L("orc")), "smallfry"), (1, 0), (1, 0), (1, 0)); A(Lost(S) == 12, "smallfry 1,1,1 triple x4 -> 12 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "lucky7"), (3, 0), (4, 0)); A(Lost(S) == 18, "lucky7 3,4 -> round(17.5)=18 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "lucky7"), (1, 0), (6, 0)); A(Lost(S) == 18, "lucky7 1,6");
        S = Play1(Fat(C(L("orc")), "lucky7"), (1, 0), (2, 0), (4, 0)); A(Lost(S) == 18, "lucky7 three dice sum 7");
        S = Play1(Fat(C(L("orc")), "lucky7"), (2, 0), (2, 0), (3, 0)); A(Lost(S) == 21, "lucky7 + pair: 7 x 3 -> 21 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "lucky7"), (3, 0), (5, 0)); A(Lost(S) == 8, "lucky7 sum 8 none");
        S = Fat(C(L("orc")), "lucky7"); cp = R.Combo(S, new List<int> { 3, 4 }, true); A(cp.tag == "행운의 7" && Math.Abs(cp.mult - 2.5) < 1e-9 && !R.Hand("행운의 7"), "lucky7 tag, not a hand");
        S = Play1(Fat(C(L("orc")), "ace"), (1, 0), (5, 0)); A(Lost(S) == 9, "ace 1 counts 4 -> 9");
        S = Play1(Fat(C(L("orc")), "ace"), (1, 0)); A(Lost(S) == 4, "ace solo 1 -> 4");
        S = Play1(Fat(C(L("orc")), "ace"), (1, 0), (1, 0)); A(Lost(S) == 12, "ace 1,1 pair keeps tag 1: (4+4)*1.5 -> 12");
        S = Play1(Fat(C(L("orc")), "ace"), (1, DF)); A(S.block == 1, "ace attack only");   // ASSUME: not on defense
        S = Play1(Fat(C(L("orc")), "wild6"), (5, 0), (5, 0), (6, 0)); A(Lost(S) == 48, "wild6 5,5,6 = triple of 5, sum 16 -> 48 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "wild6"), (2, 0), (3, 0), (6, 0)); A(Lost(S) == 22, "wild6 2,3,6 = straight (6 as 4) -> 22 " + Lost(S));
        S = Play1(Fat(C(L("orc"))), (5, 0), (5, 0), (6, 0)); A(Lost(S) == 24, "no wild6 baseline");
        S = Play1(Fat(C(L("orc")), "wild6"), (6, 0)); A(Lost(S) == 6, "wild6 solo sum 6");
        S = Fat(C(L("orc")), "brand"); S.dice = new List<Die> { new Die { v = 4, at = 0, mark = new Mark { type = "shield", lv = 1 } }, new Die { v = 2, at = 0 } }; R.ResolvePlayer(S); A(Lost(S) == 9, "brand +3 on marked face -> 9 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "brand"), (4, 0), (2, 0)); A(Lost(S) == 6, "brand needs a mark");
        S = One(C(L("orc")), "chains"); S.curse = 1; R.StartTurn(S); A(S.dice[0].curse && S.dice[0].v == 6, "chains: curse die is a 6 " + S.dice[0].v);   // ASSUME: curse die stays flagged curse (not rerollable) but is 6
        S = One(C(L("orc")), "chains"); S.bind = true; R.StartTurn(S); A(S.dice.All(d => !d.bound), "chains: bound die usable");   // ASSUME: implemented as no die getting bound
        S = One(C(L("orc")), "chains"); S.defLock = true; R.StartTurn(S); A(!S.noDef, "chains: defense slot usable");
        S = One(C(L("orc"))); S.defLock = true; R.StartTurn(S); A(S.noDef, "no chains: defense locked");
        // --- F. 방어
        S = One(C(L("orc"), L("orc")), "bash"); S.cols[0][0].cd = 1; S.dice = D((3, DF), (2, DF)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 19 && S.cols[1][0].hp == 24, "bash hits attackers for def sum 5 " + S.cols[0][0].hp + "/" + S.cols[1][0].hp);   // ASSUME: 'attacking enemy' = front enemy with cd==1 this enemy turn
        S = One(C(L("bat"), L("orc")), "bash"); S.cols[0][0].cd = 1; S.cols[1][0].cd = 3; S.dice = D((3, DF), (3, DF)); R.ResolvePlayer(S); hp0 = S.hp; R.ResolveEnemies(S); A(S.cols[0].Count == 0 && S.cols[1][0].hp == S.cols[1][0].max && S.hp == hp0, "bash kills the attacker (9 >= 6): it does not attack");
        S = One(C(L("slime"))); S.cols[0][0].cd = 1; S.block = 9; var m0 = S.cols[0][0]; R.ResolveEnemies(S); A(m0.cd == m0.every, "baseline: no gate delay");
        S = One(C(L("slime")), "gate"); m0 = S.cols[0][0]; m0.cd = 1; S.block = 9; ev = R.ResolveEnemies(S); A(m0.cd == m0.every + 1 && ev.Any(e => e.k == "delay" && e.c == 0 && e.t == "gate"), "gate delays fully blocked attacker +1 " + m0.cd);
        m0.cd = 1; S.block = 9; R.ResolveEnemies(S); A(m0.cd == m0.every, "gate not twice in a row on the same enemy");
        S = One(C(L("slime")), "gate"); m0 = S.cols[0][0]; m0.cd = 1; S.block = 2; R.ResolveEnemies(S); A(m0.cd == m0.every, "gate needs a full block");
        S = One(C(L("slime")), "bandage"); S.hp = 40; S.cols[0][0].cd = 1; S.block = 9; ev = R.ResolveEnemies(S); A(S.hp == 42 && ev.Any(e => e.k == "mend" && e.v == 2), "bandage +2 after a blocked attack " + S.hp);
        S = One(C(L("slime")), "bandage"); S.hp = 40; for (int k = 0; k < 5; k++) { S.cols[0][0].cd = 1; S.block = 9; R.ResolveEnemies(S); } A(S.hp == 44, "bandage 4 per floor cap " + S.hp);
        S = One(C(L("slime")), "bandage"); S.hp = 40; S.cols[0][0].cd = 3; S.block = 9; R.ResolveEnemies(S); A(S.hp == 40, "bandage needs an attack");
        S = One(C(L("slime")), "bandage"); S.hp = 40; S.cols[0][0].cd = 1; S.block = 0; R.ResolveEnemies(S); A(S.hp == 37, "bandage not when hurt");
        S = One(C(L("slime")), "bandage"); S.hp = 49; S.cols[0][0].cd = 1; S.block = 9; R.ResolveEnemies(S); A(S.hp == 50, "bandage capped by max hp");
        S = Play1(Fat(C(L("orc"))), (6, DF)); A(S.block == 6, "no cornerstone baseline");
        S = One(C(L("slime")), "riposte"); S.cols[0][0].cd = 1; S.block = 9; R.ResolveEnemies(S); A(S.riposte == 6, "riposte stores leftover block " + S.riposte);
        S = One(C(L("slime")), "riposte"); S.cols[0][0].cd = 1; S.block = 20; R.ResolveEnemies(S); A(S.riposte == 8, "riposte cap 8 " + S.riposte);
        S = One(C(L("slime")), "riposte"); S.cols[0][0].cd = 3; S.block = 20; R.ResolveEnemies(S); A(S.riposte == 0, "riposte needs a blocked attack");   // ASSUME: no attack -> 0
        S = One(C(L("slime")), "riposte"); S.cols[0][0].cd = 1; S.block = 2; R.ResolveEnemies(S); A(S.riposte == 0, "riposte not when hurt");
        S = Fat(C(L("orc"), L("orc")), "riposte"); S.riposte = 8; S.dice = D((4, 0), (1, 1)); R.ResolvePlayer(S); A(Lost(S, 0) == 12 && Lost(S, 1) == 1 && S.riposte == 0, "riposte +8 on first attack slot, after mult " + Lost(S, 0));   // ASSUME: first = leftmost used slot; consumed
        S = One(C(L("slime")), "ward"); m0 = S.cols[0][0]; m0.cd = 1; hp0 = S.hp; ev = R.ResolveEnemies(S); A(S.hp == hp0 && S.wardUsed && ev.Any(e => e.k == "ward" && e.v == 3), "ward blocks first attack (3 of 8)");
        m0.cd = 1; R.ResolveEnemies(S); A(S.hp == hp0 - 3, "ward only once per floor");
        S = One(C(L("orc")), "ward"); S.cols[0][0].cd = 1; hp0 = S.hp; R.ResolveEnemies(S); A(S.hp == hp0 - 3, "ward 8 of orc 11 -> 3 " + (hp0 - S.hp));
        S = One(C(L("slime")), "ward"); S.wardUsed = true; R.NextStage(S); A(!S.wardUsed, "ward resets next floor");
        // --- G. 처치·연쇄
        S = One(C(L("bat", "orc")), "overkill"); S.ch = "gambler"; S.dice = D((6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 24 - 6, "overkill half of 12 leftover -> 6 " + S.cols[0][0].hp);
        S = One(C(L("bat", "orc"))); S.ch = "gambler"; S.dice = D((6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 24, "no overkill baseline (no pierce)");
                S = One(C(L("orc")), "axe"); S.cols[0][0].hp = 7; S.dice = D((3, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 1, "axe x2 at <=1/3 hp " + S.cols[0][0].hp);
        S = One(C(L("orc")), "axe"); S.cols[0][0].hp = 12; S.dice = D((3, 0)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 9, "axe not above 1/3");
        S = One(C(L("bat"), L("orc")), "hydra"); S.dice = D((6, 0)); ev = R.ResolvePlayer(S); A(S.cols[1][0].hp == 19 && ev.Any(e => e.k == "burst" && e.t == "hydra"), "hydra kill -> 5 to the right " + S.cols[1][0].hp);
        S = One(C(L("orc"), L("bat")), "hydra"); S.dice = D((6, 1)); R.ResolvePlayer(S); A(S.cols[0][0].hp == 19, "hydra falls back to the left");
        S = One(C(L("bat"), L("orc"))); S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 24, "no hydra baseline");
        S = One(C(L("rune"), L("orc")), "shard"); S.cols[0][0].rune = 3; S.dice = D((3, 0)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 18, "shard: rune 3 -> 6 to all front enemies " + S.cols[1][0].hp);
        S = One(C(L("rune"), L("orc")), "shard"); S.cols[0][0].rune = 3; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 24, "shard needs the rune to break");
        S = One(C(L("rune"), L("orc")), "shard"); S.cols[0][0].rune = 0; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.cols[1][0].hp == 24, "shard no rune no bolt");
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "twinbolt"), (2, 0), (2, 0), (3, 1), (3, 1)); A(Lost(S, 0) == 12 && Lost(S, 1) == 15 && Lost(S, 2) == 6, "twinbolt: two hands -> 6 to all front " + Lost(S, 0) + "/" + Lost(S, 1) + "/" + Lost(S, 2));   // ASSUME: the hand columns also take the 6
        S = Play1(Fat(C(L("orc"), L("orc"), L("orc")), "twinbolt"), (2, 0), (2, 0), (3, 1), (4, 1)); A(Lost(S, 2) == 0, "twinbolt needs two hands");
        // --- H. 스킬
        S = Play1(Fat(C(L("orc"))), (3, 0), (3, 0), (3, 0)); A(S.charge == 0, "no coil baseline");
        S = Play1(Fat(C(L("orc")), "coil"), (3, 0), (3, 0), (3, 0)); A(S.charge == 1, "coil triple +1 charge");
        S = Play1(Fat(C(L("orc")), "coil"), (3, 0), (3, 0)); A(S.charge == 0, "coil needs triple");
        S = Play1(Fat(C(L("orc"), L("orc")), "coil"), (3, 0), (3, 0), (3, 0), (4, 1), (4, 1), (4, 1)); A(S.charge == 1, "coil once per turn");
        S = Fat(C(L("orc")), "coil"); S.charge = R.MaxCharge; S.dice = D((3, 0), (3, 0), (3, 0)); R.ResolvePlayer(S); A(S.charge == R.MaxCharge, "coil capped");
        S = One(C(L("bat"), L("bat"), L("orc")), "horn"); S.dice = D((6, 0), (6, 1)); R.ResolvePlayer(S); A(S.charge == 1, "horn 2 kills -> charge");
        S = One(C(L("bat"), L("orc"), L("orc")), "horn"); S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.charge == 0, "horn needs 2 kills");
        S = One(C(L("bat"), L("bat"), L("orc"))); S.dice = D((6, 0), (6, 1)); R.ResolvePlayer(S); A(S.charge == 0, "no horn baseline");
        S = One(C(L("orc"), L("orc")), "eye"); S.charge = 1; R.ToggleFreeze(S); R.ResolveEnemies(S); A(S.cols[0][0].hp == 18 && S.cols[1][0].hp == 18, "eye: skill -> 6 to all front " + S.cols[0][0].hp);
        S = One(C(L("orc"), L("orc")), "eye"); S.charge = 1; R.ResolveEnemies(S); A(S.cols[0][0].hp == 24, "eye only when the skill fires");
        // --- I. 템포·성장
        { var a = One(C(L("bat", "orc")), "timethief"); a.dice = D((6, 0)); R.ResolvePlayer(a); R.ResolveEnemies(a); var b = One(C(L("bat", "orc"))); b.dice = D((6, 0)); R.ResolvePlayer(b); R.ResolveEnemies(b);
          A(a.cols[0][0].t == "orc" && a.cols[0][0].cd == b.cols[0][0].cd + 1, "timethief: next enemy +1 wait " + a.cols[0][0].cd + " vs " + b.cols[0][0].cd); }
        S = Fat(C(L("orc")), "growcrown"); Play1(S, (3, 0), (3, 0), (3, 0)); A(Math.Abs(S.crownUp - .2) < 1e-9, "growcrown +0.2 " + S.crownUp);
        S.dice = D((3, 0), (3, 0), (3, 0)); int before = S.cols[0][0].hp; R.ResolvePlayer(S); A(before - S.cols[0][0].hp == 29 && Math.Abs(S.crownUp - .4) < 1e-9, "growcrown applies next resolve: 9 x 3.2 -> 29 " + (before - S.cols[0][0].hp));   // ASSUME: the bonus grows after the triple that earned it
        for (int k = 0; k < 8; k++) { S.dice = D((3, 0), (3, 0), (3, 0)); R.ResolvePlayer(S); } A(Math.Abs(S.crownUp - .6) < 1e-9, "growcrown cap +0.6 " + S.crownUp);
        S = Play1(Fat(C(L("orc")), "growcrown"), (3, 0), (3, 0)); A(S.crownUp == 0, "growcrown needs triple");
        S = One(C(L("shade")), "ram"); S.dice = D((6, 0), (6, 0), (6, 0)); ev = R.ResolvePlayer(S); A(S.cols[0].Count == 0 && !ev.Any(e => e.k == "miss"), "ram ignores dodge (3 dice)");
        S = One(C(L("shade"))); S.dice = D((6, 0), (6, 0), (6, 0)); ev = R.ResolvePlayer(S); A(S.cols[0].Count == 1 && ev.Any(e => e.k == "miss"), "shade dodges without ram");
        S = One(C(L("paladin")), "ram"); S.dice = D((2, 0), (2, 0), (2, 0)); R.ResolvePlayer(S); A(S.cols.All(c => c.Count == 0), "ram ignores divine shield (3 dice) " );
        S = One(C(L("paladin")), "ram"); S.dice = D((2, 0), (2, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && S.cols[0][0].hp == 8 && !S.cols[0][0].shield, "ram: shield still absorbs with 2 dice");
        // --- J. 전설
        S = Play1(Fat(C(L("orc")), "prism"), (1, 0), (3, 0), (6, 0)); A(Lost(S) == 30, "prism 1,3,6 -> 10 x3 = 30 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "prism"), (1, 0), (2, 0), (4, 0), (6, 0)); A(Lost(S) == 52, "prism 4 distinct -> 13 x4 = 52 " + Lost(S));
        S = Play1(Fat(C(L("orc")), "prism"), (1, 0), (3, 0)); A(Lost(S) == 4, "prism needs 3+ dice");
        S = Play1(Fat(C(L("orc")), "prism"), (1, 0), (2, 0), (3, 0)); A(Lost(S) == 24, "prism + straight: 6 x (3+2-1) -> 24 " + Lost(S));
        S = Fat(C(L("orc")), "prism"); cp = R.Combo(S, new List<int> { 1, 3, 6 }, true); A(cp.tag == "프리즘" && Math.Abs(cp.mult - 3) < 1e-9 && R.Hand("프리즘") && R.Hand("페어") && !R.Hand("망치"), "prism tag + Hand()");
        S = Play1(Fat(C(L("orc"), L("orc")), "resonance"), (2, 0), (2, 0), (3, 1), (3, 1)); A(Lost(S, 0) == 8 && Lost(S, 1) == 12, "resonance: two pairs x2 each -> 8/12 " + Lost(S, 0) + "/" + Lost(S, 1));
        S = Play1(Fat(C(L("orc"), L("orc")), "resonance"), (2, 0), (2, 0), (3, 1), (4, 1)); A(Lost(S, 0) == 6, "resonance needs the same hand twice");
        S = Play1(Fat(C(L("orc"), L("orc")), "resonance"), (2, 0), (2, 0), (3, 1), (3, 1), (3, 1)); A(Lost(S, 0) == 6 && Lost(S, 1) == 27, "resonance: pair + triple differ");
        S = Play1(Fat(C(L("orc"), L("orc")), "chainrx"), (2, 0), (2, 0), (4, 1)); A(Lost(S, 0) == 6 && Lost(S, 1) == 5, "chainrx: hand multiplies the next slot x1.25 " + Lost(S, 1));   // ASSUME: a non-hand slot counts as x1 base
        S = Play1(Fat(C(L("orc"), L("orc")), "chainrx"), (4, 0), (4, 1)); A(Lost(S, 1) == 4, "chainrx needs a hand to its left");
        S = Play1(Fat(C(L("orc"), L("orc")), "chainrx"), (2, 0), (2, 0), (3, 1), (3, 1)); A(Lost(S, 1) == 11, "chainrx on a hand slot: 6 x 1.5 x 1.25 = 11");
        S = Play1(Fat(C(L("orc", "orc"))), (3, 0), (3, 0), (3, 0)); A(Lost(S, 0, 1) == 0, "no catapult baseline");
        S = Play1(Fat(C(L("orc", "orc")), "catapult"), (3, 0), (3, 0), (3, 0)); A(Lost(S, 0, 0) == 27 && Lost(S, 0, 1) == 9, "catapult 1/3 of triple to the rear " + Lost(S, 0, 0) + "/" + Lost(S, 0, 1));   // ASSUME: rear gets 27/3 and the front still takes the full 27 (front is not the rear)
        S = Play1(Fat(C(L("orc", "orc")), "catapult"), (3, 0), (3, 0)); A(Lost(S, 0, 1) == 0, "catapult needs triple");
        S = One(C(L("orc")), "phoenix"); S.hp = 1; S.cols[0][0].cd = 1; ev = R.ResolveEnemies(S); A(S.hp == 25 && S.phoenixUsed && ev.Any(e => e.k == "revive"), "phoenix revives at half " + S.hp);   // ASSUME: half of max (50) = 25
        S.cols[0][0].cd = 1; S.hp = 1; R.ResolveEnemies(S); A(S.hp <= 0, "phoenix only once per run");
        S = One(C(L("orc"))); S.hp = 1; S.cols[0][0].cd = 1; R.ResolveEnemies(S); A(S.hp <= 0, "no phoenix, no revive");
        // --- 제안·상한
        S = One(C(L("orc")), "echo", "halfstep"); S.stage = 12; S.tossed.Add("stairs"); var seen = new HashSet<string>();
        for (int k = 0; k < 300; k++) { var o = R.Offer(S); A(o.Count == o.Select(x => x.id).Distinct().Count(), "offer unique"); foreach (var x in o) { seen.Add(x.id); A(!S.relics.Contains(x.id) && !S.tossed.Contains(x.id), "offer owned/tossed " + x.id); } }
        A(NEW50.Count(id => seen.Contains(id)) >= 25, "offers draw from the new relics " + NEW50.Count(id => seen.Contains(id)));
        HashSet<string> Seen(State T, int n) { var h = new HashSet<string>(); for (int k = 0; k < n; k++) foreach (var x in R.Offer(T)) h.Add(x.id); return h; }
        S = One(C(L("orc"))); S.stage = 6; var s0 = Seen(S, 1500); A(!s0.Contains("twopair") && !s0.Contains("feast") && !s0.Contains("twinbolt"), "cond: twopair/feast/twinbolt need dice");
        S = One(C(L("orc")), "fourth"); S.stage = 6; var s4 = Seen(S, 1500); A(s4.Contains("twopair") && s4.Contains("twinbolt") && !s4.Contains("feast"), "cond: 4 dice -> twopair/twinbolt, not feast");
        S = One(C(L("orc")), "fourth", "shadow"); S.stage = 6; var s5 = Seen(S, 1500); A(s5.Contains("feast"), "cond: 5 dice -> feast");
        S = One(C(L("orc"))); S.faces = new[] { 3, 3, 4 }; var f3 = Seen(S, 800); A(!f3.Contains("tiny") && !f3.Contains("flip"), "cond: no tiny/flip without 5+/6 faces");
        S = One(C(L("orc"))); S.faces = new[] { 3, 3, 5 }; S.stage = 12; f3 = Seen(S, 1500); A(f3.Contains("tiny") && !f3.Contains("flip"), "cond: tiny with a 5-face die, flip needs a 6");
        S = One(C(L("orc"))); S.faces = new[] { 3, 3, 6 }; S.stage = 12; f3 = Seen(S, 1500); A(f3.Contains("flip"), "cond: flip with a 6-face die");
        S = One(C(L("orc"))); S.stage = 0; A(!Seen(S, 600).Contains("ram"), "cond: ram not in act 1");
        S = One(C(L("orc"))); S.stage = 6; A(Seen(S, 1500).Contains("ram"), "cond: ram from act 2");
        S = One(C(L("orc"))); S.stage = 6; A(!Seen(S, 1500).Contains("overkill"), "cond: overkill not for pierce knight");
        S = One(C(L("orc"))); S.ch = "gambler"; S.stage = 6; A(Seen(S, 1500).Contains("overkill"), "cond: overkill for non-pierce");
        // 주사위 상한
        S = One(C(L("orc")), "fourth", "shadow", "tiny", "bigdie", "oath"); S.boons.Add("boon_die"); R.StartTurn(S); A(R.DiceCount(S) <= R.DiceCap && S.dice.Count <= R.DiceCap, "dice cap " + S.dice.Count + "/" + R.DiceCount(S));
        for (int t = 0; t < 5; t++) { R.StartTurn(S); A(S.dice.Count <= R.DiceCap, "dice cap turn " + t); }
        S = One(C(L("orc")), "tiny", "bigdie"); R.StartTurn(S); A(S.dice.Count == 5 && R.DiceCount(S) == 5, "DiceCount 3+tiny+bigdie");
        S = One(C(L("orc")), "fourth", "oath"); S.stage = 12; var capSeen = Seen(S, 600); A(R.DiceCount(S) == 6 && (capSeen.Contains("tiny") || capSeen.Contains("bigdie") || capSeen.Contains("shadow")), "no cap: dice-adding relics still offered at 6 dice");   // ASSUME: tiny/bigdie/shadow(/oath/fourth) are "dice-adding"
        // 빈 리롤
        S = One(C(L("orc"))); S.dice = D((3, 0), (4, 0)); S.rerolls = 2; A(R.Reroll(S) == null && S.rerolls == 2, "empty reroll refused (all placed)");
        S = One(C(L("orc"))); S.dice = D((3, T0), (4, T0)); S.dice[0].locked = S.dice[1].locked = true; S.rerolls = 2; A(R.Reroll(S) == null && S.rerolls == 2, "empty reroll refused (all locked)");
        S = One(C(L("orc"))); S.dice = D((3, T0)); S.dice[0].curse = true; S.rerolls = 2; A(R.Reroll(S) == null && S.rerolls == 2, "empty reroll refused (curse)");
        Debug.Log("relics50 done, fails=" + fails);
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
        S = Fat(C(L("orc"))); R.TakeDie(S, "ice"); for (int t = 0; t < 3; t++) { R.StartTurn(S); A(S.dice.Count == 4 && S.tturns == 5, "temp die not spent while unused " + t); R.ResolvePlayer(S); }
        for (int t = 0; t < 5; t++) { R.StartTurn(S); A(S.dice.Count == 4, "temp die on use " + t); S.dice.Last().at = 0; R.ResolvePlayer(S); }
        R.StartTurn(S); A(S.dice.Count == 3 && S.tdie == null, "temp die expired after 5 uses");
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
                if (R.STAGES[st].boss != null && R.MON[R.STAGES[st].boss].royal) continue;   // 눈먼 왕 단계는 근위대가 다섯 열을 채운다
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
        var f = Environment.GetEnvironmentVariable("DK_FACES"); BotFaces = string.IsNullOrEmpty(f) ? (BotShop ? (int[])R.RunFaces.Clone() : null) : f.Select(ch => ch - '0').ToArray(); // 예: DK_FACES=333, 644. 상점 봇은 1·2·3 시작
        if (BotShop && f == null) f = "333+shop"; ShopSpent = 0; ShopRuns = 0;
        BotChar = Environment.GetEnvironmentVariable("DK_CHAR") ?? "knight";
        var hist = new int[7]; long kills = 0, perf = 0, scrap = 0, sPerf = 0; int chain = 0;
        for (int s = 1; s <= N; s++) { hist[Play(s * 7919)]++; kills += LastS.kills; perf += LastS.perfects; scrap += LastS.scrap + LastS.scrapSpent; sPerf += LastS.scrapPerfect; chain = Math.Max(chain, LastS.pbest); }
        Debug.Log($"BOT perfect: {perf * 100.0 / Math.Max(1, kills):0.#}% of kills, {perf / (double)N:0.#}/run, scrap {scrap / (double)N:0.#}/run of which perfect {sPerf / (double)N:0.#} ({sPerf * 100.0 / Math.Max(1, scrap):0.#}%), best chain {chain}");
        Debug.Log($"BOT relic={StartRelic ?? "offer"} char={BotChar} faces={f ?? "666"} floors(0=died on 1 … 6=clear): {string.Join(" ", hist)}  win {hist[6] * 100 / N}%  turns/floor {Turns()}");
        if (BotShop) Debug.Log($"BOT shop: spent {ShopSpent / (double)Math.Max(1, ShopRuns):0.#} scrap per visit ({ShopRuns} visits)");
        A(hist[0] < N * .1, "floor 1 too hard");
    }

    // 캐릭터 스킬·고유 유물 (design/characters-uniques.md, 사용자 승인 2026-12-17)
    static void CharUniques()
    {
        State S; List<Ev> ev;
        // 시작 구성: 모두 고유 유물 하나 (등급 "고유", 제안 안 나옴, 버릴 수 없음)
        foreach (var id in R.CharOrder) { var g = R.NewGame(5, new Loadout { ch = id }); A(g.relics.Count == 1 && g.relics[0] == R.CHARS[id].relic && R.Rarity(g.relics[0]) == 3 && R.RarityName[3] == "고유", "unique start " + id); A(!R.SwapRelic(g, g.relics[0], "iron"), "unique not droppable " + id); }
        A(R.CHARS["gambler"].skill == "reroll" && R.CHARS["hunter"].skill == "focus" && R.CHARS["storm"].skill == "bolt" && R.CHARS["knight"].skill == "freeze" && R.CHARS["mystic"].skill == "vital" && R.CharOrder.All(id => R.CHARS[id].hp == 50), "char skills/hp");
        A(R.SkillName("joker") == "조커" && R.SkillName("focus") == "집중" && R.SkillName("bolt") == "폭풍" && R.SkillName("vital") == "급소" && R.SkillName("reroll") == "한 번 더", "skill names");
        for (int k = 0; k < 40; k++) { var g = R.NewGame(100 + k); g.stage = k % 18; A(!R.Offer(g).Any(o => R.UNIQUE.Any(u => u.id == o.id)), "uniques never offered"); }

        // 스킬은 ResolvePlayer에서 소모 (층을 끝내는 턴에도 쓰인다)
        S = One(C(L("bat")), "eye"); S.charge = 1; R.ToggleFreeze(S); S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.charge == 0 && !S.freeze && S.skillOn == "freeze", "skill spent in player phase");
        R.StartTurn(S); A(S.skillOn == null, "skillOn cleared next turn");

        // 기사의 방패: 매 턴 방어 3, 다 막은 다음 턴 가장 큰 공격칸 ×1.5 + 족보 관통
        S = One(C(L("goblin", "goblin"), L("bat")), "kshield"); S.cols[0][0].cd = 1; R.StartTurn(S); A(S.block == 3, "kshield block 3 " + S.block);
        S.dice = D((2, DF), (1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(S.hp == 50 && S.guard, "kshield clean -> guard");
        R.StartTurn(S); A(S.guardNow && S.block == 3, "guardNow");
        S.cols[0][0].hp = 1; S.dice = D((5, 0), (5, 0), (1, 1)); ev = R.ResolvePlayer(S);
        A(ev.Any(e => e.k == "relic" && e.t == "kshield") && S.cols[0].Count == 0 || S.cols[0].Count == 1 && S.cols[0][0].hp < 13, "kshield pair x1.5 pierces " + string.Join(",", S.cols[0].Select(m => m.hp)));
        A(S.cols[0].Count == 0, "kshield: 15*1.5=23 kills 1hp + 13hp goblin " + S.cols[0].Count);
        S = One(C(L("goblin")), "kshield"); S.dice = D((1, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); A(!S.guard, "no guard when not attacked");
        // 미리보기 피해는 관통으로 넘어간 피해를 다시 세지 않는다 (사용자 2026-12-18: 기사+방패 포카드 2222가 85, 1 페어가 7로 보이던 버그)
        S = One(C(L("goblin", "orc", "orc")), "kshield", "shadow"); S.ch = "knight"; S.guardNow = true; S.dice = D((2, 0), (2, 0), (2, 0), (2, 0));
        A(R.PowerAt(S, 0).val == 48 && R.KShieldCol(S) == 0 && R.ProjDmg(S, 0) == 52, "kshield 2222: 8x(6+0.5) = 52 " + R.ProjDmg(S, 0));
        S.guardNow = false; A(R.ProjDmg(S, 0) == 48, "knight 2222 pierce counted once " + R.ProjDmg(S, 0));
        S = One(C(L("goblin", "orc")), "kshield"); S.ch = "knight"; S.guardNow = true; S.cols[0][0].hp = 3; S.dice = D((1, 0), (1, 0)); A(R.ProjDmg(S, 0) == 4, "kshield 1-1 pair: 2x(1.5+0.5) = 4 " + R.ProjDmg(S, 0));
        // 연산식 패널 (더하기): 페어 1.5 + 작은 고추 1 + 방패 0.5 = ×3, 유물 아이콘에 작은 고추 + 기사의 방패
        { var k = R.Breakdown(S, 0); var ls = string.Join(" / ", k.lines); A(k.tag == "페어" && k.relics.Contains("kshield") && ls.Contains("배수 페어 1.5") && ls.EndsWith("2 × 2 = 4"), "breakdown kshield pair " + ls); }
        S.relics.Add("smallfry"); { var k = R.Breakdown(S, 0); var ls = string.Join(" / ", k.lines); A(k.relics.Contains("smallfry") && ls.Contains("+ 작은 고추 1") && R.PowerAt(S, 0).mult == 2.5 && ls.EndsWith("2 × 3 = 6"), "breakdown smallfry " + ls); }
        // 주사위 정보 패널: 따라쟁이는 유물 아이콘, 기본 주사위는 해금된 눈
        S = One(C(L("orc")), "shadow"); S.ch = "knight"; R.StartTurn(S); { int si = S.dice.FindIndex(d => d.shadow); var k = R.DieInfo(S, si); A(k.tag == "따라쟁이 주사위" && k.relics.Contains("shadow"), "dieinfo shadow " + k.tag); var b = R.DieInfo(S, 0); A(b.lines[0].StartsWith("해금된 눈: 1 2 3"), "dieinfo faces " + b.lines[0]); }

        // 판돈 주머니: 트레이에 남긴 눈이 다음 턴에 고정된 채 돌아온다
        S = One(C(L("orc")), "stash"); S.ch = "knight"; S.dice = D((6, 0), (4, T0), (2, T0)); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S);   // 판돈 주머니 규칙만 (도박사는 주사위 4개)
        A(S.dice.Count == 3 && S.dice[0].v == 4 && S.dice[0].locked && S.dice[1].v == 2 && S.dice[1].locked && !S.dice[2].locked, "stash returns 4,2 locked " + string.Join(",", S.dice.Select(d => d.v + (d.locked ? "L" : ""))));
        S.dice.ForEach(d => d.at = 0); R.ResolvePlayer(S); R.ResolveEnemies(S); R.StartTurn(S); A(!S.dice.Any(d => d.locked), "stash empty when all used");

        // 조커 주사위 (도박사 스킬): 바로 트레이에, 족보에서 아무 눈, 안 쓰면 다음 턴에도
        var gsk = R.CHARS["gambler"].skill; R.CHARS["gambler"].skill = "joker"; try {   // 조커를 쓰는 캐릭터는 지금 없다 (도박사 = 한 번 더). 규칙만 확인
        S = One(C(L("orc")), "stash"); S.ch = "gambler"; S.charge = 1; S.dice = D((5, 0), (3, T0));
        A(!R.ToggleFreeze(S) && R.UseJoker(S) && S.charge == 0 && S.dice.Count == 3 && S.dice[2].kind == "joker" && S.jokers == 1, "joker taken");
        S.dice[2].v = 2; S.dice[2].at = 0; A(R.ComboAt(S, 0).tag == "페어" && R.PowerAt(S, 0).val == JsR(7 * 1.5), "joker makes pair, sum stays " + R.PowerAt(S, 0).val);
        S.dice[2].at = T0; R.ResolvePlayer(S); A(S.jokers == 1, "unused joker kept"); R.ResolveEnemies(S); R.StartTurn(S); A(S.dice.Count(d => d.kind == "joker") == 1, "joker back next turn");
        S.dice.First(d => d.kind == "joker").at = 0; R.ResolvePlayer(S); A(S.jokers == 0, "used joker gone");
        S = One(C(L("orc"))); S.ch = "gambler"; S.charge = 1; S.dice = D((1, 0), (1, 0), (1, 0), (1, 0), (1, 0), (1, T0)); A(R.UseJoker(S) && S.charge == 0 && S.dice.Count == 7, "joker works past 6 dice (no cap)");
        } finally { R.CHARS["gambler"].skill = gsk; }

        // 사냥꾼의 표식: 혼자 놓은 주사위로 처치하면 다음 턴 리롤 +1 / 조준: 혼자 ×2, 방어도·보호막 무시
        S = One(C(L("bat"), L("orc")), "hmark"); S.ch = "hunter"; S.dice = D((4, 0)); R.ResolvePlayer(S); A(S.markRoll, "hmark lone kill"); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S) + 1 && !S.markRoll, "hmark +1 reroll");
        S = Fat(C(L("skel"))); S.ch = "hunter"; S.charge = 1; R.ToggleFreeze(S); S.dice = D((5, 0)); A(R.PowerAt(S, 0).val == 10, "focus preview x2"); R.ResolvePlayer(S); A(Lost(S) == 9, "focus x2, armor 3 - pen 2 " + Lost(S));
        S = Fat(C(L("skel"))); S.ch = "hunter"; S.dice = D((5, 0)); R.ResolvePlayer(S); A(Lost(S) == 4, "hunter armor pen 2: 5 - 1 " + Lost(S));

        // 낙뢰 + 뇌운의 홀
        S = Fat(C(L("bat"), L("bat"), L("bat"))); S.ch = "storm"; S.charge = 1; R.ToggleFreeze(S); S.dice = D((6, 0), (3, 1), (4, DF)); R.ResolvePlayer(S); A(Lost(S, 0) == 6 && Lost(S, 1) == 3 && Lost(S, 2) == 3, "storm skill: (6+3)/3 = 3 to the empty lane only " + Lost(S, 0) + "," + Lost(S, 1) + "," + Lost(S, 2));
        S = Fat(C(L("bat"), L("bat"))); S.ch = "storm"; S.charge = 1; R.ToggleFreeze(S); S.dice = D((3, 0), (3, 0), (3, 0)); ev = R.ResolvePlayer(S); A(ev.Count(e => e.k == "wave") == 2 && Lost(S, 1) == 4 + 6, "triple storm (half 4) + skill 18/3 = 6 on the empty lane " + Lost(S, 1));
        S = One(C(L("bat"), L("bat")), "stormrod"); S.ch = "storm"; S.dice = D((3, DF), (3, DF), (3, DF)); R.ResolvePlayer(S); A(S.cols.All(c => c.Count == 0) && S.charge == 1 && S.rodUsed == 1, "stormrod +2 (4+2=6 kills bats) refunds " + S.charge);
        S = One(C(L("bat"), L("bat")), "stormrod"); S.ch = "storm"; S.charge = 1; R.ToggleFreeze(S); S.dice = D((3, DF), (3, DF), (3, DF)); R.ResolvePlayer(S); A(S.charge == 0, "stormrod no refund on skill turn");
        A(R.ChargeCap(R.NewGame(3, new Loadout { ch = "storm" })) == 2, "storm max charge 2");

        // 환영 거울: 혼란에 빠진 적은 자기 공격력만큼, 나머지 앞줄 대기 +1, 시간 도둑 4
        { var ms = R.CHARS["mystic"].skill; R.CHARS["mystic"].skill = "confuse"; try {   // 환영 거울은 쓰는 캐릭터가 없다. 규칙만 확인
        S = Fat(C(L("orc"), L("goblin")), "phantom"); S.ch = "mystic"; S.charge = 1; S.cols[0][0].cd = 1; S.cols[1][0].cd = 3; R.ToggleFreeze(S); R.ResolvePlayer(S); R.ResolveEnemies(S);
        A(Lost(S, 0) == S.cols[0][0].atk && S.cols[1][0].cd == 3 && S.hp == 50, "phantom confuse self-hit " + Lost(S, 0) + " cd " + S.cols[1][0].cd);
        } finally { R.CHARS["mystic"].skill = ms; } }
        CharsV5();   // RulesTest.Chars.cs

        // 백팔 염주: 방어칸 족보 2 회복, 회복량만큼 앞줄 전체 (방어도 무시, 넘친 양 포함)
        S = One(C(L("skel"), L("skel")), "beads"); S.ch = "monk"; S.dice = D((2, DF), (2, DF)); ev = R.ResolvePlayer(S); A(S.hp == 50 && S.cols[0][0].hp == S.cols[0][0].max - 2 && S.cols[1][0].hp == S.cols[1][0].max - 2, "beads overflow 2 pure");
        S = Fat(C(L("skel"), L("skel")), "beads"); S.ch = "monk"; S.hp = 20; S.charge = 1; R.ToggleFreeze(S); R.ResolvePlayer(S); A(S.hp == 20 + R.HealAmt(S) && S.cols[0][0].max - S.cols[0][0].hp == R.HealAmt(S), "beads skill heal wave " + (S.cols[0][0].max - S.cols[0][0].hp));
        // 기사 관통: 바로 뒤 한 칸까지만 (사용자 2026-12-17). 징검다리·올인 관통은 그대로 끝까지
        S = One(C(L("bat", "bat", "bat"))); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1, "knight pierce stops after one behind " + S.cols[0].Count);
        S = One(C(L("bat", "bat", "bat")), "allin"); S.dice = D((6, 0), (6, 0), (6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 0, "allin pierce unlimited " + S.cols[0].Count);
        Debug.Log("char uniques done, fails=" + fails);
    }
    static int JsR(double x) => R.JsRound(x);
    static State LastS;

    // 퍼펙트 콤보 + 업적 (design/achievements.md, 사용자 요청 2026-12-17)
    static void AchTests()
    {
        int f0 = fails; State S; List<Ev> ev;
        // 퍼펙트: 슬라임 9 = 6+3 (족보 없음) → 처치 1 + 퍼펙트 콤보 1
        S = One(C(L("slime"))); S.dice = D((6, 0), (3, 0)); ev = R.ResolvePlayer(S);
        A(S.perfects == 1 && S.pchain == 1 && S.scrap == 2 && S.scrapPerfect == 1 && ev.Any(e => e.k == "kill" && e.b == 1 && e.v == 0), "perfect kill +1 " + S.scrap);
        A(S.pfloor == 1, "pfloor counts"); S.stage = 0; R.StartStage(S); A(S.pfloor == 0 && S.pchain == 0 && S.pbest == 1, "combo stack resets per floor");
        // 퍼펙트 파편: 처치 피해 절반이 양옆 앞 적에게 (사용자 2026-12-17)
        S = One(C(L("bat"), L("slime"), L("bat"))); S.dice = D((6, 1), (3, 1)); ev = R.ResolvePlayer(S);
        A(S.cols[1].Count == 0 && S.cols[0][0].hp == S.cols[0][0].max - 4 && S.cols[2][0].hp == S.cols[2][0].max - 4 && ev.Any(e => e.k == "burst" && e.t == R.PerfectId && e.v == 4), "perfect splash half to both sides");
        S = One(C(L("bat"), L("slime"), L("bat"))); S.cols[0][0].hp = 4; S.cols[2][0].hp = 4; S.dice = D((6, 1), (3, 1)); R.ResolvePlayer(S);
        A(S.cols.All(c => c.Count == 0) && S.perfects == 3 && S.pchain == 3, "splash perfect chains " + S.perfects);
        S = One(C(L("bat"), L("slime"), L("bat"))); S.dice = D((6, 1), (3, 1)); A(R.ProjPerfect(S, 1) && !R.ProjPerfect(S, 0) && S.cols[1].Count == 1 && R.ProjSplash(S, 0) == 4 && R.ProjSplash(S, 2) == 4 && R.ProjSplash(S, 1) == 0, "preview shows perfect + splash");
        S.dice = D((6, 1), (4, 1)); A(!R.ProjPerfect(S, 1), "preview: overkill is not perfect");
        S = One(C(L("bat"), L("slime"), L("bat"))); S.dice = D((6, 1), (4, 1)); R.ResolvePlayer(S); A(S.cols[0][0].hp == S.cols[0][0].max && S.splashQ == null, "no splash on overkill");
        // 두 열 모두 퍼펙트 → 콤보 2, 쇠조각 1+2
        S = One(C(L("slime"), L("slime"))); S.dice = D((6, 0), (3, 0), (5, 1), (4, 1)); ev = R.ResolvePlayer(S);
        A(S.perfects == 2 && S.pchain == 2 && S.pbest == 2 && S.scrapPerfect == 3 && S.scrap == 5 && ev.Count(e => e.k == "kill" && e.b > 0) == 2, "perfect chain 2 " + S.scrap);
        // 넘치게 잡으면 콤보가 끊긴다 (v = 넘친 피해)
        S.cols = new List<List<Mon>> { new List<Mon> { R.Mk("bat", 0, null) } }; S.dice = D((6, 0), (4, 0)); ev = R.ResolvePlayer(S);
        A(S.pchain == 0 && S.pbest == 2 && S.perfects == 2 && ev.Any(e => e.k == "kill" && e.b == 0 && e.v == 4), "overkill breaks chain");
        // 콤보 상한 3
        S = One(C(L("bat"), L("bat"), L("bat"), L("bat"))); S.pchain = 5; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.scrapPerfect == R.PerfectCap && S.pchain == 6, "perfect bonus capped " + S.scrapPerfect);
        // 방어도 뒤의 피해로 판정: 해골 14, 방어도 3 → 17이면 퍼펙트
        S = One(C(L("skel"))); S.cols[0][0].hp = 2; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.perfects == 1, "perfect after armor (5-3=2)");
        // 눈 합 퍼펙트 (사용자 2026-12-20): 눈의 순수 합 == 남은 체력이면 배수로 넘쳐도 퍼펙트, 파편은 체력 기준
        S = One(C(L("bat"), L("bat"), L("bat"))); int bhp = S.cols[1][0].hp; S.pchain = 1; S.dice = D((bhp / 2, 1), (bhp - bhp / 2, 1));
        A(R.PowerAt(S, 1).val > bhp, "pip: pair overshoots hp " + R.PowerAt(S, 1).val + "/" + bhp);
        A(R.ProjPerfect(S, 1) && R.ProjSplash(S, 0) == bhp / 2, "pip: preview perfect + splash");
        ev = R.ResolvePlayer(S);
        A(S.perfects == 1 && S.pchain == 2 && S.cols[1].Count == 0 && ev.Any(e => e.k == "kill" && e.b == 2) && ev.Any(e => e.k == "burst" && e.t == R.PerfectId && e.v == bhp / 2), "pip: perfect, chain kept, splash = hp/2");
        S = One(C(L("bat"))); S.pchain = 2; S.dice = D((bhp / 2 + 1, 0), (bhp - bhp / 2, 0)); R.ResolvePlayer(S);
        A(S.cols[0].Count == 0 && S.perfects == 0 && S.pchain == 0, "pip: sum != hp overkill breaks chain");
        S = One(C(L("skel"))); S.cols[0][0].hp = 5; S.dice = D((2, 0), (3, 0)); A(!R.ProjPerfect(S, 0), "pip: preview no perfect when armor blocks kill"); R.ResolvePlayer(S);
        A(S.cols[0].Count == 1 && S.perfects == 0, "pip: armor stops kill -> not perfect");
        // 정산: 퍼펙트 쇠조각도 불씨 배수에 들어간다
        S = R.NewGame(3, new Loadout { ember = 2 }); S.scrap = 500; S.scrapPerfect = 10; A(R.ScrapSettle(S) == 144, "settle includes perfect scrap");
        // 퍼펙트는 쇠조각 + 파편만 (경직 없음, 사용자 2026-12-21): 퍼펙트를 내도 다음 적 턴 공격은 그대로
        {
            S = One(C(L("slime"), L("bat"))); S.cols[1][0].cd = 1; S.dice = D((6, 0), (3, 0)); R.ResolvePlayer(S); A(S.perfects == 1, "no stun: perfect made");
            int hp0 = S.hp; ev = R.ResolveEnemies(S); A(ev.Any(e => e.k == "hit" && e.c == 1) && S.hp < hp0 && !ev.Any(e => e.k == "stun"), "no stun: next enemy still attacks " + S.hp + "/" + hp0);
        }
        // 퍼펙트 패링 (사용자 2026-12-21): 적 턴 공격 합 == 방어 → 피해 0, 공격한 앞 적마다 자기 공격만큼 되맞는다
        {
            Func<int, State> P = blk => { var T = One(C(L("bat"), L("slime"))); foreach (var (c, atk) in new[] { (0, 4), (1, 3) }) { var m = T.cols[c][0]; m.atk = atk; m.cd = 1; m.hp = m.max = 50; m.armor = 0; m.shield = false; m.rune = 0; } T.block = blk; T.dice = new List<Die>(); return T; };
            S = P(7); A(R.Preview(S).parry, "parry: preview flags exact block");
            int hp0 = S.hp; ev = R.ResolveEnemies(S);
            A(S.hp == hp0 && S.block == 0 && ev.Count(e => e.k == "pparry" && e.v == 7) == 1 && S.cols[0][0].hp == 46 && S.cols[1][0].hp == 47, "parry: exact -> 0 damage, each attacker takes its atk " + S.cols[0][0].hp + "/" + S.cols[1][0].hp);
            S = P(8); A(!R.Preview(S).parry, "parry: preview off when over"); hp0 = S.hp; ev = R.ResolveEnemies(S);
            A(!ev.Any(e => e.k == "pparry") && S.hp == hp0 && S.cols[0][0].hp == 50 && S.cols[1][0].hp == 50, "parry: block 1 over -> no parry");
            S = P(6); hp0 = S.hp; ev = R.ResolveEnemies(S); A(!ev.Any(e => e.k == "pparry") && S.hp == hp0 - 1 && S.cols[0][0].hp == 50, "parry: block 1 under -> no parry, 1 damage");
            S = P(0); ev = R.ResolveEnemies(S); A(!ev.Any(e => e.k == "pparry"), "parry: no block -> none");
            // 반사로 딱 맞게 쓰러뜨리면 퍼펙트 (콤보 +1·쇠조각, 사용자 2026-12-22), 넘치게 쓰러뜨리면 보통 처치 (콤보는 안 끊김)
            S = P(7); S.cols[0][0].hp = 4; S.pchain = 1; int k0 = S.kills, sc0 = S.scrap; ev = R.ResolveEnemies(S);
            A(S.cols[0].Count == 0 && S.kills == k0 + 1 && S.perfects == 1 && S.pchain == 2 && ev.Any(e => e.k == "kill" && e.b == 2) && S.scrapPerfect == 2 && S.scrap > sc0, "parry: exact reflect kill = perfect " + S.perfects + "/" + S.pchain);
            S = P(7); S.cols[0][0].hp = 3; S.pchain = 1; k0 = S.kills; ev = R.ResolveEnemies(S);
            A(S.cols[0].Count == 0 && S.kills == k0 + 1 && S.perfects == 0 && S.pchain == 1 && ev.Any(e => e.k == "kill" && e.b == 0), "parry: overkill reflect = normal kill, chain kept " + S.perfects + "/" + S.pchain);
            R.PerfectParry = false;
            try { S = P(7); ev = R.ResolveEnemies(S); A(!ev.Any(e => e.k == "pparry") && S.cols[0][0].hp == 50, "parry: flag off"); }
            finally { R.PerfectParry = true; }
        }

        // 업적 정의
        var all = AchRules.All; A(all.Count == 50 && all.Select(a => a.id).Distinct().Count() == all.Count, "ach ids unique " + all.Count);
        A(all.All(a => Array.IndexOf(AchRules.Groups, a.group) >= 0 && !string.IsNullOrEmpty(a.name) && !string.IsNullOrEmpty(a.desc)), "ach groups/text");
        { var md = new MetaData { ach = new List<string> { "toss", "perf_first" } }; AchRules.Clean(md); A(md.ach.Count == 1 && md.ach[0] == "perf_first", "old save drops removed ach id"); }
        // 빈 저장: 아무것도 안 열림
        var d = MetaRules.Migrate(null); A(AchRules.Check(d).Count == 0 && d.ver == 4, "fresh save no ach");
        // 런 중: 한 방 300, 퍼펙트
        var r = new RunStats(); S = One(C(L("slime"))); S.dice = D((6, 0), (3, 0)); AchRules.BeforeResolve(S, r); ev = R.ResolvePlayer(S); AchRules.Track(S, r, ev, true);
        var got = AchRules.Check(d, S, r, true).Select(a => a.id).ToList(); A(got.Contains("perf_first") && !got.Contains("perf_chain3"), "perf_first live " + string.Join(",", got));
        A(AchRules.Check(d, S, r, true).Count == 0, "ach unlock once");
        r.maxHit = 312; got = AchRules.Check(d, S, r, true).Select(a => a.id).ToList(); A(got.Contains("hit_300") && got.Contains("hit_100") && got.Contains("hit_50"), "hit 300 " + string.Join(",", got));
        // 족보 기록: 방어칸 페어 + 공격칸 트리플
        r = new RunStats(); S = One(C(L("orc"))); S.dice = D((2, DF), (2, DF), (4, 0), (4, 0), (4, 0)); AchRules.BeforeResolve(S, r); A(r.hands.Contains("페어") && r.hands.Contains("트리플") && !r.five, "hands tracked " + string.Join(",", r.hands));
        S.dice = D((3, 0), (3, 0), (3, 0), (3, 0), (3, 0)); AchRules.BeforeResolve(S, r); A(r.five, "five card");
        // 적 턴: 맞으면 무결 아님, 체력 1
        r = new RunStats(); S = One(C(L("slime"))); AchRules.FloorStart(r); S.cols[0][0].cd = 1; S.hp = 4; ev = R.ResolveEnemies(S); AchRules.Track(S, r, ev, false);
        A(r.floorHurt && r.hp1 && S.hp == 1, "hurt + hp1 " + S.hp); S.cols[0].Clear(); AchRules.FloorClear(S, r); A(!r.flawless, "not flawless when hurt");
        r.floorHurt = false; AchRules.FloorClear(S, r); A(r.flawless, "flawless floor");
        // 정산: 평생 기록에 합치고 소급 해금 (승리·불씨·대장간)
        d = MetaRules.Migrate(null); S = R.NewGame(9, new Loadout { ch = "gambler" }); S.perfects = 98; S.pbest = 7; S.kills = 1000; S.stage = 17;
        r = new RunStats { maxHit = 120, bosses = 3 }; r.hands.Add("페어"); r.relics.Add("echo");
        MetaRules.CommitRun(d, 18, true, 240, "gambler", 0); AchRules.EndRun(d, S, r, true, 240); got = AchRules.Check(d, S, r, false, true, true).Select(a => a.id).ToList();
        A(d.st.perfects == 98 && d.st.kills == 1000 && d.st.bestChain == 7 && d.st.maxHit == 120 && d.st.winChars.Contains("gambler") && d.st.relics.Contains("echo"), "end run merged");
        A(got.Contains("win") && got.Contains("win_gambler") && got.Contains("perf_chain7") && got.Contains("kills_1000") && got.Contains("settle_200") && got.Contains("act2") && !got.Contains("perf_100") && !got.Contains("win_knight"), "end run unlocks " + string.Join(",", got));
        var S2 = R.NewGame(10); S2.perfects = 2; got = AchRules.Check(d, S2, new RunStats(), true).Select(a => a.id).ToList(); A(got.Contains("perf_100"), "perf_100 = saved 98 + live 2");
        var p = AchRules.Progress(d, AchRules.Get("perf_500")); A(p != null && p.Value.cur == 98 && p.Value.goal == 500, "progress shows saved total " + p);
        d.faces = new[] { 6, 6, 6 }; got = AchRules.Check(d).Select(a => a.id).ToList(); A(got.Contains("faces_666") && !got.Contains("chars_all"), "hub ach faces");
        // 저장 정리: 모르는 id·중복 제거, st 없으면 새로
        var bad = new MetaData { ver = 3, ach = new List<string> { "win", "bogus", "win", null }, st = null }; bad = MetaRules.Migrate(bad);
        A(bad.ach.Count == 1 && bad.ach[0] == "win" && bad.st != null && bad.st.hands != null, "migrate ach");
        // 실제 저장 왕복 (JsonUtility)
        string keep = Meta.Prefix; Meta.Prefix = "test_";
        try
        {
            Meta.ResetForQa(); var T = R.NewGame(4); T.perfects = 3; T.pbest = 3; var tr = new RunStats { maxHit = 55 }; tr.hands.Add("트리플");
            Meta.CommitRun(T, tr, false, 20); Meta.Unload(); Meta.Load();
            A(Meta.D.st.perfects == 3 && Meta.D.st.maxHit == 55 && Meta.D.st.hands.Contains("트리플") && Meta.D.ach.Contains("perf_first") && Meta.D.ach.Contains("hit_50") && Meta.D.ach.Contains("lose_first") && Meta.D.runs == 1, "ach persisted " + string.Join(",", Meta.D.ach));
            A(Meta.NewAch.Count > 0, "new ach queued for toast"); Meta.NewAch.Clear();
        }
        finally { Meta.ResetForQa(); Meta.Prefix = keep; Meta.Unload(); Meta.NewAch.Clear(); }
        Debug.Log("ach done, fails=" + (fails - f0));
    }
}
