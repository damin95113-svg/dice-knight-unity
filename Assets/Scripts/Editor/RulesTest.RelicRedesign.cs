using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

// 유물 재편 140종 (2026-12-26, /mnt/project-files/relic-redesign/plan.md): 새 유물·바뀐 규칙 몇 가지
public static partial class RulesTest
{
    static void RelicRedesign()
    {
        int f0 = fails; State S;
        S = One(C(L("orc"))); int mx = S.max; R.PickRelic(S, "glasscannon"); A(S.max == mx - 15 && S.hp <= S.max, "glasscannon max -15 " + S.max);
        A(R.SwapRelic(S, "glasscannon", "mirror") && S.max == mx, "glasscannon swap gives max back " + S.max);
        S = Play1(Fat(C(L("orc")), "glasscannon"), (4, 0)); A(Lost(S) == 6, "glasscannon x+0.5 " + Lost(S));
        S = Fat(C(L("orc"))); S.dice = D((3, 0), (3, 0)); S.dice[0].ench = "fire"; A(R.EnchHand(S, 0, "fire") == 1, "one fire die in pair");
        S.relics.Add("catalyst"); A(R.EnchHand(S, 0, "fire") == 2, "catalyst counts one more " + R.EnchHand(S, 0, "fire"));
        S = One(C(L("orc")), "oath"); R.StartTurn(S); A(S.block == 0, "oath: turn-start block 0 " + S.block);
        S = Play1(Fat(C(L("orc")), "lastditch"), (4, 0)); A(Lost(S) == 4, "lastditch off above half");
        S = Fat(C(L("orc")), "lastditch"); S.hp = S.max / 2; Play1(S, (4, 0)); A(Lost(S) == 6, "lastditch at half hp " + Lost(S));
        A(R.RELICS.Length == 140 && R.RELICS.All(r => r.rar >= 0 && r.rar <= 2), "140 offered relics");
        Debug.Log("relic redesign done, fails=" + (fails - f0));
    }
}
