// 보물상자 (사용자 2026-12-22): 엘리트 층(각 막 3층)과 보스 층을 깨면 상자를 열어 유물 3개 중 하나를 고른다. 연출은 View/ChestView.cs, 흐름은 Game.BetweenFloors
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        public static bool ChestFloor(int stage) => EliteFloor(stage) || ActEnd(stage);
        // 상점 제안과 같은 확률·조건으로 서로 다른 유물 3개 (남은 유물이 모자라면 그만큼). 보스 상자는 희귀 이상이 하나는 나올 때까지 다시 뽑는다
        public static List<RelicDef> ChestOffer(State S)
        {
            var o = Offer(S);
            if (ActEnd(S.stage)) for (int k = 0; k < 40 && o.All(r => r.rar == 0); k++) o = Offer(S);   // 40번: 희귀 이상을 이미 다 가졌으면 일반만 준다
            return o;
        }
    }
}
