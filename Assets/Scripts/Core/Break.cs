// 층 사이 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자, 아래 1·2·3 주사위를 한 번 굴려 나온 곳에 들어간다. 휴식은 없다.
// 연출은 View/BreakView.cs, 흐름은 ShopView.FloorBreak. 굴림은 런 시드(Rnd)라 테스트에서 재현된다.
using System.Collections.Generic;

namespace DiceKnight
{
    public static partial class Rules
    {
        public const string BreakChest = "chest";
        public static readonly string[] BreakDest = { BreakShop, BreakSmith, BreakChest };   // 눈 1·2·3 순
        public static int BreakRoll(State S) => 1 + (int)(Rnd(S) * 3);   // 1~3 고르게
        public static string BreakOf(int roll) => BreakDest[roll - 1];
        // 쉼터 보물상자: 그 층 상점과 같은 확률의 유물 3개 (쉼터 층은 막 끝이 아니라 ChestOffer = Offer)
        public static List<RelicDef> BreakChestOffer(State S) => ChestOffer(S);
    }
}
