// 엘리트 (사용자 2026-12-21): 각 막 3층 가운데 열에 엘리트, 다 치우면 보상 (무작위 유물 / 스킬 최대 충전 +1; 완전 회복은 2026-12-25 뺌)
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void EliteTests()
    {
        var want = new[] { (2, "orc_chief"), (8, "iron_captain"), (14, "rune_lord"), (20, "winder"), (26, "mirrorlord") };
        for (int st = 0; st < R.STAGES.Length; st++) { var e = want.FirstOrDefault(w => w.Item1 == st).Item2; A(R.EliteOf(st) == e && R.EliteFloor(st) == (e != null), "elite floor " + st); }
        for (int st = 30; st < 60; st++) A(!R.EliteFloor(st), "no elite in endless " + st);
        foreach (var (st, id) in want)
        {
            A(R.MON[id].elite && !R.MON[id].boss && R.MON[id].cost == 0, "elite def " + id);
            A(R.Stage(st).pool.All(t => !R.MON[t].elite), "elite not in pool " + st);
            var m = R.Mk(id, st, null); A(m.hp == R.JsRound(R.MON[id].hp * R.BigHpK(R.MON[id], st)), "elite hp = base × act number " + id + " " + m.hp);
            for (int seed = 1; seed <= 40; seed++)
            {
                var S = R.NewGame(seed); S.stage = st; R.StartStage(S); int bc = S.bossCol;
                A(bc == S.cols.Count >> 1 && S.cols[bc].Count == 1 && S.cols[bc][0].t == id, $"elite alone mid {id}/{seed}");
                A(S.goldTurn == 0, "no gold goblin on elite floor");
                for (int t = 0; t < 30; t++) { foreach (var c in S.cols) if (c.Count > 0 && c[0].t != id) c.RemoveAt(0); R.DropReinf(S, new System.Collections.Generic.List<Ev>()); }
                A(S.cols[bc].Count == 1 && S.cols[bc][0].t == id, $"reinf never joins elite col {id}/{seed}");
                foreach (var c in S.cols) if (c.Count > 0 && c[0].t != id) c.Clear(); S.reinf.Clear();
                A(!R.Cleared(S), "floor not cleared while elite lives");
            }
        }
        // 처치: 보스 쇠조각 아님, 층 끝
        {
            var S = R.NewGame(5); S.stage = 2; R.StartStage(S); foreach (var c in S.cols) if (c.Count > 0 && !c[0].Def.elite) c.Clear(); S.reinf.Clear();
            int bc = S.bossCol; var el = S.cols[bc][0]; el.hp = 3; el.armor = 0; int sc = S.scrap, sb = S.scrapBoss;
            S.dice = new System.Collections.Generic.List<Die> { new Die { v = 3, at = bc } }; R.ResolvePlayer(S);
            A(S.cols[bc].Count == 0 && R.Cleared(S) && S.scrapBoss == sb && S.scrap > sc, "elite kill clears floor, normal scrap " + (S.scrap - sc));
        }
        // 보상
        {
            var S = R.NewGame(9, R.RunLoadout("knight")); S.stage = 2;
            var rw = R.EliteRewards(S); A(rw.Select(x => x.id).SequenceEqual(new[] { "elite_relic", "elite_charge" }), "elite rewards: relic + charge, no full heal");
            S.hp = 1; R.EliteReward(S, "elite_heal"); A(S.hp == 1, "no elite full heal");
            int c0 = R.ChargeCap(S); A(c0 == R.MaxCharge, "charge cap base");
            R.EliteReward(S, "elite_charge"); A(R.ChargeCap(S) == c0 + 1, "elite charge +1");
            R.EliteReward(S, "elite_charge"); R.EliteReward(S, "elite_charge"); R.EliteReward(S, "elite_charge");
            A(R.ChargeCap(S) == R.ChargeMax && R.EliteRewards(S).Count == 1, "charge cap tops at " + R.ChargeMax);
            var C = R.Clone(S); A(R.ChargeCap(C) == R.ChargeMax, "clone keeps chargeUp");
            var r = R.EliteRelic(S); A(r != null && !S.relics.Contains(r) && R.RELICS.Any(x => x.id == r), "elite relic is a new relic " + r);
        }
        ChestTests();
        Debug.Log("ELITE " + string.Join(" · ", want.Select(w => { var m = R.Mk(w.Item2, w.Item1, null); return $"{R.MON[w.Item2].name}@{w.Item1 + 1}층 hp {m.hp} atk {m.atk} 방어 {m.armor}"; })));
    }
}
