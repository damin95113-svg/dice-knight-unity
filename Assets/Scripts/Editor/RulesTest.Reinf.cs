// 증원 웨이브 나눠 떨어지기 (팀원 요청, 김다민 2026-12-26 승인): 한 웨이브는 열마다 하나씩, 덜 찬 열부터
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void ReinfSpreadTests()
    {
        // 1층(3열, 성긴 판 아님): 한 열만 2마리, 나머지 비었을 때 3마리 웨이브 → 세 열에 하나씩
        { var S = One(C(L("slime", "slime"), L(), L())); S.stage = 0; S.reinf = new List<string> { "bat", "bat", "bat" };
          var before = S.cols.Select(c => c.Count).ToArray(); R.DropWave(S, new List<Ev>());
          var add = S.cols.Select((c, i) => c.Count - before[i]).ToArray();
          A(add.All(x => x == 1), "wave spreads one per column " + string.Join(",", add)); }
        // 열 수보다 적은 웨이브: 빈 열로 먼저
        { var S = One(C(L("slime", "slime"), L("slime"), L(), L())); S.stage = 3; S.reinf = new List<string> { "bat", "bat" };
          R.DropReinf(S, new List<Ev>(), new HashSet<int>()); var w = new HashSet<int>(); R.DropReinf(S, new List<Ev>(), w); R.DropReinf(S, new List<Ev>(), w);
          A(S.cols[0].Count == 2, "least-filled columns first " + string.Join(",", S.cols.Select(c => c.Count))); }
    }
}
