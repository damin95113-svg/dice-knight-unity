// 쉼터 주사위 (사용자 2026-12-23): 1 황금마차 · 2 대장장이 · 3 보물상자, 굴림은 런 시드로 1~3 고르게. 휴식은 쉼터에 없다
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void BreakTests()
    {
        A(R.BreakOf(1) == R.BreakShop && R.BreakOf(2) == R.BreakSmith && R.BreakOf(3) == R.BreakChest, "break roll 1 shop · 2 smith · 3 chest");
        A(R.BreakDest.Length == 3 && !R.BreakDest.Contains(R.BreakRest), "break: no rest");
        var cnt = new int[4]; const int N = 3000;
        for (int seed = 1; seed <= N; seed++) { var S = R.NewGame(seed); S.stage = 1; int r = R.BreakRoll(S); A(r >= 1 && r <= 3, "break roll in 1..3 " + r); cnt[r]++; }
        for (int f = 1; f <= 3; f++) A(cnt[f] > N / 3 * .9 && cnt[f] < N / 3 * 1.1, $"break roll uniform face {f}: {cnt[f]}/{N}");
        { var a = R.NewGame(42); var b = R.NewGame(42); A(R.BreakRoll(a) == R.BreakRoll(b), "break roll follows run seed"); }
        for (int seed = 1; seed <= 200; seed++)
        {   // 다시 굴리기 한 번 (사용자 2026-12-24): 런 시드로 재현, 지금 눈이 아닌 나머지 둘 중 하나 (2026-12-25), 두 번째는 막힌다
            var a = R.NewGame(seed); var b = R.NewGame(seed); a.stage = b.stage = 1; int la = R.BreakRerolls, lb = R.BreakRerolls;
            int ra = R.BreakRoll(a), rb = R.BreakRoll(b), xa = R.BreakReroll(a, ref la, ra), xb = R.BreakReroll(b, ref lb, rb);
            A(ra == rb && xa == xb && xa >= 1 && xa <= 3 && xa != ra, $"break reroll deterministic, other face {seed}: {ra}->{xa}/{xb}");
            A(la == 0 && R.BreakReroll(a, ref la, ra) == 0 && la == 0, "break reroll only once");
            A(R.BreakRoll(a) == R.BreakRoll(b), "refused reroll leaves the seed alone");
        }
        A(R.BreakRerolls == 1, "break: one reroll");
        for (int seed = 1; seed <= 40; seed++)
            for (int st = 0; st < 18; st++)
            {
                if (!R.ShopFloor(st)) continue;
                var S = R.NewGame(seed); S.stage = st; var o = R.BreakChestOffer(S);
                A(o.Count == 3 && o.Select(x => x.id).Distinct().Count() == 3 && o.All(x => !S.relics.Contains(x.id)), $"break chest 3 distinct new relics {st}/{seed}");
            }
        UnityEngine.Debug.Log("RULE break ok " + string.Join("/", cnt.Skip(1)));
    }
}
