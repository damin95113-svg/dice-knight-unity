// 디버그 Y 자동 진행 (Core/AutoAct.cs): 막마다 보스층까지 가고, 에러 없이 유물·인첸트·새기기가 생긴다
using System.Linq;
using R = DiceKnight.Rules;
using DiceKnight;


public static partial class RulesTest
{
    static void AutoActTests()
    {
        int relics = 0, ench = 0, carved = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var S = R.NewGame(seed, R.RunLoadout("knight"));
            for (int act = 0; act < 3; act++)
            {
                var log = R.AutoToBoss(S);
                A(S.stage == act * 6 + 5 && log.Count == 5, "auto act " + seed + "/" + act + " stage " + S.stage);
                if (act < 2) { if (R.ChestFloor(S.stage)) { var o = R.ChestOffer(S); if (o.Count > 0) R.PickRelic(S, o[0].id); } if (R.ActDieBoon(S.stage)) R.ActBreak(S, "boon_die"); R.ActMend(S); R.AutoBreak(S); R.NextStage(S); }
            }
            relics += S.relics.Count; carved += S.carved; ench += R.ENCH.Sum(e => R.EnchOwned(S, e));
            A(S.scrap >= 0 && S.relics.Count <= R.RelicCap(S), "auto scrap/relic " + seed);
        }
        A(relics > 40 && ench > 0 && carved > 0, "auto picks " + relics + "/" + ench + "/" + carved);
        UnityEngine.Debug.Log("auto act 40 runs: relics " + relics + " ench " + ench + " carved " + carved);
    }
}
