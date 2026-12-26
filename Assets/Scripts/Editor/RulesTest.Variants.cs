// 막별 엘리트·보스 바리에이션 (사용자 2026-12-26, Core/Variants.cs): 층 후보 중 런마다 시드로 하나
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    // 옛 단위 검사(웹판 대조 등)는 기본 후보 전제: 그동안 후보 목록을 비운다
    static string[][] VarOff() { var k = R.STAGES.Select(g => g.bosses).ToArray(); foreach (var g in R.STAGES) g.bosses = null; return k; }
    static void VarBack(string[][] k) { for (int i = 0; i < k.Length; i++) R.STAGES[i].bosses = k[i]; }

    static void VariantTests()
    {
        int[] st = { 2, 5, 8, 11, 14, 17 };
        foreach (var s in st)
        {
            var c = R.BossCands(s); A(c.Length >= 2 && c[0] == R.STAGES[s].boss, "variant cands " + s);
            A(c.All(x => R.MON[x].elite == R.MON[c[0]].elite && (R.MON[x].elite || R.MON[x].boss)), "variant kind " + s);
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 60; seed++) { var S = R.NewGame(seed); var b = R.BossOf(S, s); seen.Add(b); A(b == R.BossOf(R.NewGame(seed), s), "variant same seed " + s); }
            A(seen.Count == c.Length, "variant all picked " + s + " " + string.Join(",", seen));
            if (R.MON[c[0]].elite) A(seen.All(x => true) && R.EliteFloor(s), "elite floor stays " + s);
        }
        // 전투에 실제로 그 후보가 선다 + 엘리트 대사 id 도 같은 후보
        for (int seed = 1; seed <= 12; seed++)
            foreach (var s in st)
            {
                var S = R.NewGame(seed); S.stage = s; R.StartStage(S); var want = R.BossOf(S, s);
                A(S.bossCol >= 0 && S.cols[S.bossCol].Count >= 1 && S.cols[S.bossCol][0].t == want, "variant on board " + s + " " + want);
                A(R.MON[want].elite ? R.EliteOf(S, s) == want : R.EliteOf(S, s) == null, "variant EliteOf " + s);
            }
        // 다른 층(후보 없는 층·무한)은 그대로
        A(R.BossOf(R.NewGame(3), 0) == null && R.BossOf(R.NewGame(3), 35) == R.Stage(35).boss, "variant others");
        // 물약 값은 막마다 오르지 않는다 (사용자 2026-12-26)
        { var P = R.NewGame(16, R.RunLoadout("knight")); var pot = new ShopItem { kind = "potion" }; for (int a = 0; a < 5; a++) { P.stage = a * 6 + 1; A(R.Price(P, pot) == R.PotionPrice, "potion flat " + a); } }
        System.Console.WriteLine("variants done, fails=" + fails);
    }
}
