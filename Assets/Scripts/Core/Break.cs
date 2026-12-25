// 층 사이 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자, 아래 1·2·3 주사위를 한 번 굴려 나온 곳에 들어간다. 보스 앞(5층 뒤)만 굴리지 않고 휴식·대장장이 중 고른다 (2026-12-25).
// 연출은 View/BreakView.cs, 흐름은 ShopView.FloorBreak. 굴림은 런 시드(Rnd)라 테스트에서 재현된다.
using System.Collections.Generic;

namespace DiceKnight
{
    public static partial class Rules
    {
        public const string BreakChest = "chest";
        public static readonly string[] BreakDest = { BreakShop, BreakSmith, BreakChest };   // 눈 1·2·3 순
        public static int BreakRoll(State S) => 1 + (int)(Rnd(S) * 3);   // 1~3 고르게
        public const int BreakRerolls = 1;   // 첫 굴림 뒤 다시 굴리기 횟수 (사용자 2026-12-24)
        // 다시 굴리기: 남은 횟수가 있으면 하나 쓰고 지금 눈(cur)을 뺀 나머지 두 눈 중 하나 (사용자 2026-12-25). 없으면 0이고 시드를 건드리지 않는다
        public static int BreakReroll(State S, ref int left, int cur) { if (left <= 0) return 0; left--; int r = 1 + (int)(Rnd(S) * 2); return cur >= 1 && cur <= 3 && r >= cur ? r + 1 : r; }
        public static string BreakOf(int roll) => BreakDest[roll - 1];
        // 쉼터 보물상자: 그 층 상점과 같은 확률의 유물 3개 (쉼터 층은 막 끝이 아니라 ChestOffer = Offer)
        public static List<RelicDef> BreakChestOffer(State S) => ChestOffer(S);
        // 보스 앞 쉼터 (사용자 2026-12-25): 막의 5층 뒤 쉼터는 굴리지 않고 휴식(RestAmt) 또는 대장장이 중 하나를 고른다. 막마다 회복 기회는 이 한 번
        public static bool RestBreak(int stage) => stage % 6 == 4 && ShopFloor(stage);
    }
}
