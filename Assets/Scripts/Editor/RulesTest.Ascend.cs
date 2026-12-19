// 승천(불씨) 자동 녹: 런 시작 눈(1·2·3)에서 단계별 녹 개수, 주사위마다 녹 안 슨 면 2개 이상
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void AscendTests()
    {
        foreach (var (L, n) in new[] { (1, 1), (2, 2), (5, 3) })
        {
            var lo = R.RunLoadout("knight"); lo.ember = L; lo.rust = MetaRules.AutoRust(L); var S = R.NewGame(3, lo); int c = 0;
            for (int i = 0; i < S.faces.Length; i++) { int open = 0; for (int f = 0; f < S.faces[i]; f++) if (R.Rusted(S, i, f)) c++; else open++; A(open >= 2, "ascend L" + L + " die " + i + " keeps 2 faces"); }
            A(S.ember == L && c == n, "ascend L" + L + " rust " + n);
        }
    }
}
