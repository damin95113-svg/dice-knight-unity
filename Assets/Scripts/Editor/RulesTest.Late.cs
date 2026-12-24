// 3막 이후 재밸런스 기믹 (Core/Late.cs), 2026-12-22
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void LateTests()
    {
        int f0 = fails;
        foreach (var t in new[] { "platebearer", "rammer", "bannerman", "mutemonk" }) A(R.MON.ContainsKey(t), "late mob " + t);
        // 겹방패: 주사위 공격 한 번에 한 겹만 벗겨지고 피해 없음, 유물 피해는 막힘, 다 벗기면 맞는다, 안 맞은 턴엔 1겹 재생
        { var S = One(C(L("platebearer"))); var m = S.cols[0][0]; int h = m.hp; m.cd = 9; var dv = new List<int> { 6 };
          R.Hit(S, 0, 50, false, new List<Ev>()); A(m.hp == h && R.Plates(m) == 2, "relic damage blocked by plates");
          R.Hit(S, 0, 50, false, new List<Ev>(), dv); A(m.hp == h && R.Plates(m) == 1, "plate 1 stripped, no damage");
          R.ResolveEnemies(S); A(R.Plates(m) == 1, "no plate regen on a hit turn " + R.Plates(m));
          R.ResolveEnemies(S); A(R.Plates(m) == 2, "plate regen when untouched " + R.Plates(m));
          R.Hit(S, 0, 1, false, new List<Ev>(), dv); R.Hit(S, 0, 1, false, new List<Ev>(), dv); R.Hit(S, 0, 3, false, new List<Ev>(), new List<int> { 3 }); A(m.hp == h - 3, "after plates, damage goes in " + m.hp); }
        // 파갑: 방어로 절반까지만
        { var S = One(C(L("rammer"))); var m = S.cols[0][0]; m.cd = 1; m.atk = 10; S.block = 20; int h = S.hp; R.ResolveEnemies(S); A(h - S.hp == 5, "sunder: block stops only half " + (h - S.hp)); }
        // 군기: 다른 앞줄 적은 한 방에 최대 체력 절반까지만
        { var S = One(C(L("slime"), L("goblin", "bannerman"))); var m = S.cols[0][0]; int cap = (m.max + 1) / 2; R.Hit(S, 0, 999, false, new List<Ev>()); A(S.cols[0].Count == 1 && m.hp == m.max - cap, "banner caps a hit to half max " + m.hp + "/" + m.max);
          S.cols[1].Clear(); R.Hit(S, 0, 999, false, new List<Ev>()); A(S.cols[0].Count == 0, "no banner: one hit kills"); }
        { var S = One(C(L("bomb"), L("goblin", "bannerman"))); R.Hit(S, 0, 999, false, new List<Ev>()); A(S.cols[0].Count == 0, "banner does not shield bombs (one hit kills a bomb)");
          S = One(C(L("bomb"), L("goblin"), L("goblin"))); S.stage = 15; S.cols[0][0].cd = 4; R.LateStagger(S); A(S.cols[0][0].cd == 4, "stagger leaves bomb countdown alone"); }
        // 침묵: 앞줄에서 행동하면 유물 하나가 잠든다 (고유 제외), 쓰러뜨리면 깨어난다
        { var S = One(C(L("mutemonk")), "kshield", "fourth", "thorns", "fang"); var m = S.cols[0][0]; m.cd = 1; S.block = 99; R.ResolveEnemies(S); A(S.mute == "fang" && !R.Has(S, "fang") && R.Has(S, "kshield") && R.Has(S, "fourth"), "silence mutes the newest eligible relic " + S.mute);
          R.Hit(S, 0, 999, false, new List<Ev>()); A(S.mute == null && R.Has(S, "fang"), "relic wakes when the monk dies"); }
        // 감소 하한: 3막부터 정액 감소를 다 합쳐도 원래 공격의 MinDmgFrac 밑으로 못 깎는다 (방어는 그대로)
        { var S = One(C(L("goblin")), "thickskin", "ironwill"); S.stage = 24; var m = S.cols[0][0]; m.atk = 20; m.cd = 1; int h = S.hp; R.ResolveEnemies(S); int fl = (int)System.Math.Ceiling(20 * R.MinDmgFrac[4]); A(h - S.hp == System.Math.Max(8, fl), "act5 reduction floor " + (h - S.hp)); }
        // 보스 관문: 한 턴에 다음 페이즈 경계 아래로 못 내려간다
        { var S = One(C(L(), L("fate"), L())); var f = S.cols[1][0]; R.Hit(S, 1, f.max, false, new List<Ev>()); A(f.hp == f.max * 2 / 3, "fate gate at 2/3 " + f.hp + "/" + f.max); }
        // 엇갈린 첫 대기: 3막부터 일반 몹 첫 대기가 2 … every 사이로 갈린다
        { var S = R.NewGame(3); S.stage = 18; R.StartStage(S); var cds = S.cols.SelectMany(c => c).Where(m => !m.Def.boss && m.every >= 3).Select(m => m.cd).ToList(); A(cds.Count == 0 || cds.All(c => c >= 2) && cds.Distinct().Count() >= (cds.Count > 2 ? 2 : 1), "stagger first cd " + string.Join(",", cds)); }
        // 고정 공격 배율: 3막부터 atk2 × AtkFixMul
        A(R.Mk("rat", 24, null).atk == R.JsRound(3 * R.AtkFixMul[4]) + R.AtkFixAdd[4], "fixed atk mul act5 rat " + R.Mk("rat", 24, null).atk);
        // 최악의 적 턴 (사용자 2026-12-24): 3~5막 모든 층에서 최대 방어 뒤 들어오는 피해 ≤ 10 (Core/WorstCase.cs)
        for (int s = 12; s < 30; s++) { var w = R.WorstTurn(s); A(w.leak <= R.CapLeak, "worst turn floor " + (s + 1) + " leak " + w.leak + " (" + w.combo + ")"); }
        // 3막부터 큰 한 방 몹(오크·폭탄벌레·파성추·광전사·불사 기사·유령)은 판 위에 함께 하나만
        { var S = One(C(L("orc"), L(), L())); S.stage = 16; A(!R.CanPlace(S, 1, "bomb", false), "late heavy group max 1"); S.stage = 9; A(R.CanPlace(S, 1, "bomb", false), "act 2 heavy group unchanged"); }
        // 1·2턴 몹도 이웃 칸끼리 첫 공격이 한 턴 어긋난다
        { var S = One(C(L("bat"), L("bat"), L("rat"), L("rat"))); S.stage = 16; R.LateStagger(S); A(S.cols[0][0].cd == 2 && S.cols[1][0].cd == 3 && S.cols[2][0].cd == 1 && S.cols[3][0].cd == 2, "every-2/1 stagger " + string.Join(",", S.cols.Select(c => c[0].cd))); }
        Debug.Log("late tests " + (fails == f0 ? "ok" : "FAIL " + (fails - f0)));
    }
}
