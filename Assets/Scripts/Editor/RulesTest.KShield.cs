// 기사의 방패 대상 칸 (사용자 2026-12-21 "1.5배가 더 작은 주사위·두 번째 칸에 들어감"):
// 규칙은 "배수 적용 전 피해가 가장 큰 공격칸, 같으면 왼쪽". 실제 해결·미리보기·호버·배지가 모두 같은 칸을 가리키는지,
// 그리고 족보 없는 칸도 배지에 배수가 보이는지 (예전엔 페어 칸의 ×1.5만 보여 방패가 그 칸에 붙은 듯 보였다)
using System;
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void KShieldTargetTests()
    {
        // 신고 장면: 6 한 개(왼쪽, 6) vs 2·2 페어(오른쪽, 4×1.5=6) → 같으면 왼쪽, 6 칸이 ×1.5를 받는다
        var S = One(C(L("orc"), L("orc")), "kshield"); S.ch = "knight"; S.guardNow = true;
        foreach (var col in S.cols) foreach (var m in col) { m.hp = 999; m.armor = 0; }
        S.dice = D((2, 1), (2, 1), (6, 0));   // 페어를 먼저 놓고 6을 나중에 놓아도 (주사위 순서 무관)
        A(R.KShieldCol(S) == 0, "kshield tie -> left lone 6 " + R.KShieldCol(S));
        A(R.ProjDmg(S, 0) == 9 && R.ProjDmg(S, 1) == 6, "kshield on lone 6: 9 / pair 6 " + R.ProjDmg(S, 0) + "/" + R.ProjDmg(S, 1));
        A(R.SlotTag(S, 0) == "×1.5" && R.SlotTag(S, 1) == "×1.5", "badge: lone 6 shows x1.5 too " + R.SlotTag(S, 0) + " " + R.SlotTag(S, 1));
        S.dice = D((6, 0), (5, 1), (5, 1));   // 페어 5·5 = 15 > 6
        A(R.KShieldCol(S) == 1 && R.SlotTag(S, 1) == "×2" && R.SlotTag(S, 0) == "", "kshield -> bigger pair col, lone 6 no badge " + R.KShieldCol(S) + " " + R.SlotTag(S, 0) + "|" + R.SlotTag(S, 1));
        S.guardNow = false; A(R.KShieldCol(S) == -1 && R.SlotTag(S, 0) == "", "no guard -> no kshield");

        // 무작위 배치: 해결에서 실제로 +0.5를 받은 칸 = KShieldCol = 배수 전 피해가 가장 큰 칸 (같으면 왼쪽), 배지 배수 = 실제 배수
        var rnd = new System.Random(7); int bad = 0;
        for (int it = 0; it < 3000; it++)
        {
            S = One(C(L("orc", "orc"), L("orc", "orc"), L("orc", "orc"), L("orc", "orc")), "kshield"); S.ch = "knight"; S.guardNow = true;
            foreach (var col in S.cols) foreach (var m in col) { m.hp = 999; m.armor = 0; }
            int nd = rnd.Next(2, 7); S.dice = new List<Die>();
            for (int i = 0; i < nd; i++) S.dice.Add(new Die { v = rnd.Next(1, 7), at = rnd.Next(0, 5) - 1 });
            var pv = Enumerable.Range(0, 4).Select(c => R.PowerAt(S, c).val).ToArray();
            int want = -1; for (int c = 0; c < 4; c++) if (pv[c] > 0 && (want < 0 || pv[c] > pv[want])) want = c;
            var with = R.Preview(S).dealt.ToArray(); var T = R.Clone(S); T.guardNow = false; var without = R.Preview(T).dealt.ToArray();
            int got = -1; for (int c = 0; c < 4; c++) if (with[c] > without[c]) got = c;
            bool ok = R.KShieldCol(S) == want && (got == want || got == -1 && want >= 0 && R.PowerAt(S, want).bse == 0);
            for (int c = 0; c < 4 && ok; c++) if (pv[c] > 0) { var k = R.Breakdown(S, c); bool ks = k.relics.Contains("kshield") && k.lines.Any(l => l.Contains("기사의 방패")); if (ks != (c == want)) ok = false; }
            if (!ok && bad++ < 3) Debug.LogError($"kshield random: dice {string.Join(" ", S.dice.Select(d => d.v + "@" + d.at))} pv {string.Join(",", pv)} want {want} got {got} col {R.KShieldCol(S)}");
        }
        A(bad == 0, "kshield random target mismatches " + bad);
    }
}
