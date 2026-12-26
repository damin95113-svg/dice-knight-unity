// 보물상자 (사용자 2026-12-22): 엘리트 층(각 막 3층)과 보스 층을 깨면 상자를 열어 유물 3개 중 하나를 고른다. 연출은 View/ChestView.cs, 흐름은 Game.BetweenFloors
// 등급·미믹·5개 상자 (사용자 2026-12-23): 등급 = 안에 든 유물 중 가장 높은 희귀도 (일반 상자 = 일반만). 쉼터 상자만 미믹(MimicPct, 쇠조각 MimicScrap 또는 체력 MimicDmg 중 고른다)·5개(BigPct). 모두 제안 시드(ORnd)라 재현된다
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public class ChestRoll { public List<RelicDef> items; public int grade; public bool mimic, big; }

    public static partial class Rules
    {
        public static bool ChestFloor(int stage) => EliteFloor(stage) || ActEnd(stage);
        // 상점 제안과 같은 확률·조건으로 서로 다른 유물 3개 (남은 유물이 모자라면 그만큼). 보스 상자는 희귀 이상이 하나는 나올 때까지 다시 뽑는다
        public static List<RelicDef> ChestOffer(State S)
        {
            double cost = ActEnd(S.stage) ? 1 : CostChestPct; var o = Offer(S, 3, cost);
            if (ActEnd(S.stage)) for (int k = 0; k < 40 && o.All(r => r.rar == 0 || IsCost(r)); k++) o = Offer(S, 3, cost);   // 대가 유물은 희귀 보장을 대신하지 않는다   // 40번: 희귀 이상을 이미 다 가졌으면 일반만 준다
            return o;
        }
        public static int ChestGrade(List<RelicDef> items) => items.Count == 0 ? 0 : System.Math.Min(2, items.Max(r => r.rar));
        static ChestRoll Roll(List<RelicDef> items) => new ChestRoll { items = items, grade = ChestGrade(items) };
        // 엘리트·보스 상자: 미믹·5개 없음
        public static ChestRoll EliteChest(State S) => Roll(ChestOffer(S));
        // 쉼터 상자: 미믹이면 유물 없음 (닫힌 미믹은 일반 상자와 똑같다 → grade 0)
        public static ChestRoll BreakChestRoll(State S)
        {
            bool bonus = BreakBonus(S, BreakChest);   // 쉼터 같은 눈 덤: 미믹 없이 큰 상자 (Core/Break.cs). 굴림 수는 같게 둬서 시드 흐름이 안 바뀐다
            bool mimic = ORnd(S) < MimicPct && !bonus; if (mimic) return new ChestRoll { items = new List<RelicDef>(), mimic = true };
            bool big = ORnd(S) < BigPct || bonus; var r = Roll(Offer(S, big ? 5 : 3, CostChestPct)); r.big = big; return r;
        }
        // 미믹 (사용자 2026-12-24): 쇠조각 MimicScrap을 내주거나(모자라면 못 고른다) 물려서 체력 MimicDmg (1 밑으로는 안 내려간다). 전투 없음
        public static bool MimicCanPay(State S) => S.scrap >= MimicScrap;
        public static int MimicBiteAmt(State S) => System.Math.Max(0, System.Math.Min(MimicDmg, S.hp - 1));
        public static int MimicBite(State S) { int d = MimicBiteAmt(S); S.hp -= d; return d; }   // 실제로 깎인 양
        // 내준 쇠조각은 그냥 잃는다 (상점에서 쓴 것과 달리 정산에 안 든다, 황금 고블린이 훔친 것처럼). 못 내면 아무것도 안 하고 false
        public static bool MimicPay(State S) { if (!MimicCanPay(S)) return false; S.scrap -= MimicScrap; return true; }
    }
}
