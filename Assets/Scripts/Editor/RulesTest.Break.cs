// 쉼터 주사위 (사용자 2026-12-23): 1 황금마차 · 2 대장장이 · 3 보물상자, 굴림은 런 시드로 1~3 고르게. 휴식은 쉼터에 없다. 2026-12-26: 주사위 2개, 나온 곳 중 고르기 + 같은 눈 덤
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
        int dbl = 0;
        for (int seed = 1; seed <= 600; seed++)
        {   // 주사위 2개 (사용자 2026-12-26): 둘 다 1~3, 런 시드로 재현, 같은 눈이면 고를 곳 하나, 다른 눈이면 둘
            var a = R.NewGame(seed); var b = R.NewGame(seed); a.stage = b.stage = 1;
            int[] ra = R.BreakRollAll(a), rb = R.BreakRollAll(b);
            A(ra.Length == 2 && ra[0] == rb[0] && ra[1] == rb[1] && ra.All(v => v >= 1 && v <= 3), $"break two dice deterministic {seed}");
            var p = R.BreakPicks(ra); A(p.Count == (R.BreakDouble(ra) ? 1 : 2) && p.All(v => ra.Contains(v)), $"break picks = faces shown {seed}");
            if (R.BreakDouble(ra)) dbl++;
            // 다시 굴리기 한 번: 두 주사위를 함께, 두 번째는 막히고 시드를 안 건드린다
            int la = R.BreakRerolls, lb = R.BreakRerolls; var xa = R.BreakReroll(a, ref la); var xb = R.BreakReroll(b, ref lb);
            A(xa != null && xa.Length == 2 && xa[0] == xb[0] && xa[1] == xb[1], $"break reroll both dice, deterministic {seed}");
            A(la == 0 && R.BreakReroll(a, ref la) == null && la == 0, "break reroll only once");
            A(R.BreakRoll(a) == R.BreakRoll(b), "refused reroll leaves the seed alone");
        }
        A(dbl > 600 / 3 * .8 && dbl < 600 / 3 * 1.2, "break doubles about 1/3: " + dbl);
        {   // 같은 눈 덤: 그 층 쉼터에서만. 황금마차 30% 할인 · 대장장이 반값 · 보물상자 미믹 없는 큰 상자
            var S = R.NewGame(7, R.RunLoadout("knight")); S.stage = 1; var pot = new ShopItem { kind = "potion", id = "potion" }; int p0 = R.Price(S, pot), c0 = R.SmithCost(S, R.SmithCarve), e0 = R.SmithCost(S, R.SmithEnch);
            R.SetBreakBonus(S, R.BreakShop); A(R.BreakBonus(S, R.BreakShop) && !R.BreakBonus(S, R.BreakSmith) && R.Price(S, pot) == p0 - p0 * R.BonusShopOff / 100 && R.SmithCost(S, R.SmithCarve) == c0, "shop bonus: 30% off, smith untouched");
            S.stage = 2; A(!R.BreakBonus(S, R.BreakShop) && R.Price(S, pot) == R.Price(S, pot), "bonus ends with the floor");
            S.stage = 1; R.SetBreakBonus(S, R.BreakSmith); A(R.SmithCost(S, R.SmithCarve) == (c0 + 1) / 2 && R.SmithCost(S, R.SmithEnch) == (e0 + 1) / 2 && R.Price(S, pot) == p0, "smith bonus: half price, shop untouched");
            S.scrap = 100; S.smithStage = -1; int before = S.scrap; A(R.CarveRun(S, 0) && before - S.scrap == (c0 + 1) / 2, "smith bonus carve pays half");
            for (int seed = 1; seed <= 300; seed++) { var C = R.NewGame(seed); C.stage = 1; R.SetBreakBonus(C, R.BreakChest); var cr = R.BreakChestRoll(C); A(!cr.mimic && cr.big && cr.items.Count == 5, $"chest bonus: big, no mimic {seed}"); }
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
