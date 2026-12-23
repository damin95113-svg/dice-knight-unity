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
        int N = 4000, mim = 0, big = 0, plain = 0;
        foreach (int st in new[] { 0, 1, 4, 9, 13, 21 })
            for (int seed = 1; seed <= N / 6; seed++)
            {
                var S = R.NewGame(seed); S.stage = st; var c = R.BreakChestRoll(S);
                if (c.mimic) { mim++; A(c.items.Count == 0 && c.grade == 0 && !c.big, "mimic chest is closed plain"); continue; }
                plain++; if (c.big) big++;
                A(c.items.Count == (c.big ? 5 : 3) && c.items.Select(x => x.id).Distinct().Count() == c.items.Count, $"break chest {c.items.Count} distinct {st}/{seed}");
                A(c.grade == c.items.Max(x => x.rar), "grade = top rarity");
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
        // 미믹 뒤 상자: 희귀 이상 보장 (희귀 확률 0인 0층에서도)
        foreach (int st in new[] { 0, 1, 3 }) for (int seed = 1; seed <= 100; seed++)
            { var S = R.NewGame(seed); S.stage = st; var c = R.MimicPrize(S); A(c.items.Count == 3 && c.grade >= 1 && c.items[0].rar >= 1, "mimic prize rare+ " + st); }
        // 미믹: 층 풀 밖, 그 막 엘리트보다 약하다
        A(R.MON["mimic"].cost == 0 && !R.MON["mimic"].boss && !R.MON["mimic"].elite, "mimic def");
        for (int st = 0; st < 30; st++)
        {
            if (!R.ShopFloor(st)) continue; var el = R.EliteOf(R.Act(st) * 6 + 2); if (el == null) continue;
            var m = R.Mk("mimic", st, null); var e = R.Mk(el, st, null);
            A(m.hp < e.hp && m.atk <= e.atk, $"mimic weaker than elite {st}: {m.hp}/{m.atk} vs {e.hp}/{e.atk}");
            if (st % 6 == 0) UnityEngine.Debug.Log($"[chest] mimic floor {st + 1}: hp {m.hp} atk {m.atk} / elite {el} hp {e.hp} atk {e.atk}");
        }
        { var S = R.NewGame(7); S.stage = 4; R.StartMimic(S);
          A(S.cols.Count == 3 && S.cols[1].Count == 1 && S.cols[1][0].t == "mimic" && S.cols[0].Count == 0 && S.cols[2].Count == 0 && S.reinf.Count == 0 && !R.MimicDone(S), "mimic fight board");
          S.cols[1].Clear(); A(R.MimicDone(S), "mimic fight done when killed"); }
    }
}
