// 보물상자 (사용자 2026-12-22): 엘리트·보스 층마다 서로 다른 유물 3개, 보스는 희귀 이상 하나 보장, 고르면 유물이 는다
using System;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void ChestTests()
    {
        var want = new[] { 2, 5, 8, 11, 14, 17, 20, 23, 26, 29 };
        for (int st = 0; st < 30; st++) A(R.ChestFloor(st) == want.Contains(st), "chest floor " + st);
        A(R.ChestFloor(35) && !R.ChestFloor(32), "endless: boss chest only");
        foreach (int st in want.Append(35)) for (int seed = 1; seed <= 60; seed++)
            {
                var S = R.NewGame(seed); S.stage = st; var o = R.ChestOffer(S);
                A(o.Count == 3 && o.Select(x => x.id).Distinct().Count() == 3 && o.All(x => !S.relics.Contains(x.id)), $"chest 3 distinct new relics {st}/{seed}");
                if (R.ActEnd(st)) A(o.Any(x => x.rar >= 1), $"boss chest has rare+ {st}/{seed}");
                int n = S.relics.Count; R.PickRelic(S, o[1].id); A(S.relics.Count == n + 1 && S.relics.Contains(o[1].id), "chest pick adds the relic");
            }
        // 희귀 이상을 다 가졌으면 일반만, 전부 가졌으면 빈 상자 (Game이 완전 회복으로 대신)
        { var S = R.NewGame(3); S.stage = 5; S.relics.AddRange(R.RELICS.Where(r => r.rar > 0).Select(r => r.id)); A(R.ChestOffer(S).Count == 3, "boss chest without rares left still gives 3");
          S.relics.AddRange(R.RELICS.Where(r => r.rar == 0).Select(r => r.id)); A(R.ChestOffer(S).Count == 0, "chest empty when all owned"); }
        ChestGradeTests();
    }

    // 등급·미믹·5개 상자 (사용자 2026-12-23)
    static void ChestGradeTests()
    {
        // 상자에서는 반드시 하나를 고른다: 쉼터 상자에 "그냥 닫는다" 카드가 돌아오지 않게 (사용자 2026-12-23)
        A(!System.IO.File.ReadAllText("Assets/Scripts/View/BreakView.cs").Contains("boon_skip"), "break chest has no skip card");
        int N = 4000, mim = 0, big = 0, plain = 0;
        foreach (int st in new[] { 0, 1, 4, 9, 13, 21 })
            for (int seed = 1; seed <= N / 6; seed++)
            {
                var S = R.NewGame(seed); S.stage = st; var c = R.BreakChestRoll(S);
                if (c.mimic) { mim++; A(c.items.Count == 0 && c.grade == 0 && !c.big, "mimic chest is closed plain"); continue; }
                plain++; if (c.big) big++;
                A(c.items.Count == (c.big ? 5 : 3) && c.items.Select(x => x.id).Distinct().Count() == c.items.Count, $"break chest {c.items.Count} distinct {st}/{seed}");
                A(c.grade == c.items.Max(x => x.rar), "grade = top rarity");
                A(c.items.All(x => !x.id.StartsWith("boon_")), "chest offers relics only, no skip card");
                if (c.grade == 0) A(c.items.All(x => x.rar == 0), "plain chest holds commons only");
                var T = R.NewGame(seed); T.stage = st; var d = R.BreakChestRoll(T);
                A(d.mimic == c.mimic && d.big == c.big && d.items.Select(x => x.id).SequenceEqual(c.items.Select(x => x.id)), "chest roll follows run seed");
            }
        double pm = mim / (double)(mim + plain), pb = big / (double)plain;
        A(Math.Abs(pm - R.MimicPct) < .025, "mimic rate ~" + R.MimicPct + " got " + pm.ToString("0.000"));
        A(Math.Abs(pb - R.BigPct) < .025, "big chest rate ~" + R.BigPct + " got " + pb.ToString("0.000"));
        A(R.MimicPct == .10 && R.BigPct == .08, "chest pct from balance.json");
        // 엘리트·보스 상자: 미믹·5개 없음
        foreach (int st in new[] { 2, 5, 8, 11 }) for (int seed = 1; seed <= 200; seed++)
            { var S = R.NewGame(seed); S.stage = st; var c = R.EliteChest(S); A(!c.mimic && !c.big && c.items.Count == 3 && c.grade == c.items.Max(x => x.rar), "elite chest: no mimic/big " + st); }
        // 미믹: 쇠조각 15를 내주거나 체력 5 (1 밑으로 안 내려감), balance.json chest.MimicScrap·MimicDmg (사용자 2026-12-24)
        A(R.MimicDmg == 5 && R.MimicScrap == 15, "mimic: scrap 15 or hp 5");
        { var S = R.NewGame(1); S.hp = 20; A(R.MimicBiteAmt(S) == 5 && R.MimicBite(S) == 5 && S.hp == 15, "mimic bites 5");
          S.hp = 4; A(R.MimicBite(S) == 3 && S.hp == 1, "mimic leaves 1 hp"); A(R.MimicBite(S) == 0 && S.hp == 1, "mimic at 1 hp does nothing");
          S.scrap = 20; S.scrapSpent = 0; S.hp = 20; A(R.MimicCanPay(S) && R.MimicPay(S) && S.scrap == 5 && S.hp == 20 && S.scrapSpent == 0, "mimic takes 15 scrap, hp kept, not counted as spent");
          A(!R.MimicCanPay(S) && !R.MimicPay(S) && S.scrap == 5, "mimic: short of scrap -> cannot pay, nothing taken");
          S.scrap = 15; A(R.MimicPay(S) && S.scrap == 0, "mimic: exactly 15 is enough"); }
    }
}
