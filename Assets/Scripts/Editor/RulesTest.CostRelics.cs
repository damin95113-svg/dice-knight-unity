using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

// 대가 유물 16종 (2026-12-26, /mnt/project-files/relic-handicap/plan.md)
public static partial class RulesTest
{
    static void CostRelics()
    {
        int f0 = fails; State S;
        // 봉인된 계약: 2·3번에 같은 인챈트, 1번은 리롤 금지
        S = One(C(L("orc"))); S.ench = null; R.PickRelic(S, "pact");
        A(S.ench != null && S.ench[0] == null && S.ench[1] != null && S.ench[1] == S.ench[2] && S.ench[1] != "dark", "pact: same enchant on dice 2,3 " + string.Join(",", S.ench ?? new string[0]));
        R.StartTurn(S); A(S.dice[0].pin && !R.CanReroll(S.dice[0]) && R.CanReroll(S.dice[1]), "pact: die 1 can't reroll");
        A(R.Clone(S).dice[0].pin, "pact: clone keeps pin");
        S = One(C(L("orc")), "pact"); S.rv = new Dictionary<string, int> { { "pact", 1 } }; S.curse = 1; R.StartTurn(S); A(S.dice[0].curse && !S.dice[0].pin && R.CanReroll(S.dice[1]), "pact + curse overlap on die 1");
        // 고집 센 주사위
        S = One(C(L("orc")), "stubborn"); R.StartTurn(S); A(S.dice.Count == R.OwnedDice(S) + 1 && S.dice.Last().pin && !R.CanReroll(S.dice.Last()), "stubborn: +1 die, can't reroll");
        // 살점 주사위
        S = One(C(L("orc"))); int od = R.OwnedDice(S); R.PickRelic(S, "fleshdie"); A(S.max == 30 && S.hp == 30 && R.OwnedDice(S) == od + 1, "fleshdie: max -20, owned +1 " + S.max);
        A(R.SwapRelic(S, "fleshdie", "mirror") && S.max == 50, "fleshdie swap gives max back");
        // 침묵의 서약
        S = One(C(L("orc"))); S.charge = 1; R.PickRelic(S, "vowsilence"); A(S.charge == 0 && R.ChargeCap(S) == 0 && !R.ToggleFreeze(S) && !R.UseJoker(S), "vowsilence: no skill");
        // 단판 승부
        S = One(C(L("orc")), "oneshot", "ambush"); R.StartTurn(S); A(S.rerolls == 0 && !R.RerollReady(S), "oneshot: no rerolls " + S.rerolls);
        S = Play1(Fat(C(L("orc")), "oneshot"), (4, 0)); A(Lost(S) == 10, "oneshot +1.5 mult " + Lost(S));
        // 굶주린 검 · 무거운 일격 · 녹는 왕관 · 높은 안목
        S = Play1(Fat(C(L("orc")), "hungryblade"), (4, 0)); A(Lost(S) == 6, "hungryblade +0.5 " + Lost(S));
        { var a = One(C(L("orc")), "heavyblow"); A(R.Mk("orc", 0, a).armor == R.Mk("orc", 0, null).armor + 2, "heavyblow: enemies armor +2"); }
        { var a = One(C(L("orc")), "duel"); var m1 = R.Mk("orc", 0, a); var m0 = R.Mk("orc", 0, null); A(m1.hp == R.JsRound(m0.hp * .75) && m1.atk == m0.atk + System.Math.Max(1, R.JsRound(m0.atk * .25)), "duel: hp -25%, atk +25% " + m1.hp + "/" + m1.atk); }
        S = Fat(C(L("orc")), "meltcrown"); S.dice = D((4, 0)); A(R.PowerAt(S, 0).val == 8, "meltcrown fresh +1"); S.rv["meltcrown"] = 3; A(R.PowerAt(S, 0).val == 7, "meltcrown after 3 floors +0.7 " + R.PowerAt(S, 0).val); S.rv["meltcrown"] = 12; A(R.PowerAt(S, 0).val == 4, "meltcrown floors out at 0");
        S = Play1(Fat(C(L("orc")), "highbrow"), (3, 0), (3, 0)); A(Lost(S) == 6, "highbrow: pair has no mult " + Lost(S));
        { var b = Play1(Fat(C(L("orc"))), (4, 0), (4, 0), (4, 0)); S = Play1(Fat(C(L("orc")), "highbrow"), (4, 0), (4, 0), (4, 0)); A(Lost(S) == Lost(b) + 18, "highbrow: triple +1.5 " + Lost(S) + " vs " + Lost(b)); }
        // 한 손 방패 · 용의 알 · 마력 반동 · 선전포고
        { var b = One(C(L("orc"))); S = Fat(C(L("orc")), "onehand"); S.dice = D((5, DF), (3, DF)); A(R.PowerAt(S, R.Def).val == 5 && R.MaxRerolls(S) == R.MaxRerolls(b) + 2, "onehand: biggest die only, reroll +2"); }
        { var b = One(C(L("orc"))); S = One(C(L("orc")), "lateegg"); A(R.MaxRerolls(S) == R.MaxRerolls(b) - 1, "lateegg before hatch -1"); S.rv["lateegg"] = 1; A(R.MaxRerolls(S) == R.MaxRerolls(b) + 2, "lateegg hatched +2"); }
        { var b = One(C(L("orc"))); S = One(C(L("orc")), "backlash"); A(R.ChargeCap(S) == R.ChargeCap(b) + 1, "backlash: charge cap +1"); S.rv["backlash>"] = 1; R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S) - 1, "backlash: reroll -1 the turn after a skill"); R.StartTurn(S); A(S.rerolls == R.MaxRerolls(S), "backlash: back to normal"); }
        { var b = One(C(L("orc"))); S = One(C(L("orc")), "declare"); S.turn = 0; b.turn = 0; A(R.DiceCount(S) == R.DiceCount(b) + 2, "declare: first turn +2 dice"); }
        // 마지막 끌질 · 돌 심장
        S = One(C(L("orc"))); S.faces = new[] { 3, 4, 5 }; R.PickRelic(S, "lastcarve"); A(S.faces[0] == 5 && S.faces[1] == 6 && S.faces[2] == 6 && R.CarveRunCost(S, 0) == -1, "lastcarve: +2 faces, no more carving");
        S = One(C(L("bat")), "fang"); R.PickRelic(S, "stoneheart"); A(S.max == 70 && S.hp == 70, "stoneheart +20"); S.hp = 30; Play1(S, (6, 0)); A(S.hp == 30, "stoneheart: no heal in battle " + S.hp);
        // 제안: 보통 제안에는 안 나오고, cost 칸으로 한 장
        { S = One(C(L("orc"))); S.stage = 8; bool none = true; for (int k = 0; k < 300; k++) if (R.Offer(S).Any(R.IsCost)) none = false; A(none, "default offer has no cost relics"); }
        { S = One(C(L("orc"))); S.stage = 8; bool one = true; for (int k = 0; k < 100; k++) if (R.Offer(S, 3, 1).Count(R.IsCost) != 1) one = false; A(one, "cost=1 gives exactly one cost relic"); }
        { S = One(C(L("orc")), "hungryblade", "heavyblow", "meltcrown"); S.stage = 8; bool none = true; for (int k = 0; k < 100; k++) if (R.Offer(S, 3, 1).Any(R.IsCost)) none = false; A(none, "cost relics capped at 3 per run"); }
        { S = One(C(L("orc"))); S.stage = 3; bool none = true; for (int k = 0; k < 200; k++) if (R.Offer(S, 3, 1).Any(r => r.id == "oneshot")) none = false; A(none, "oneshot from act 2"); }
        Debug.Log("cost relics done, fails=" + (fails - f0));
    }
}
