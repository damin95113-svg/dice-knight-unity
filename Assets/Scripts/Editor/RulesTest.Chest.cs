// 보물상자 (사용자 2026-12-22): 엘리트·보스 층마다 서로 다른 유물 3개, 보스는 희귀 이상 하나 보장, 고르면 유물이 는다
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
    }
}
