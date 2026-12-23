// 보물상자 (사용자 2026-12-22): 엘리트 층(각 막 3층)과 보스 층을 깨면 상자를 열어 유물 3개 중 하나를 고른다. 연출은 View/ChestView.cs, 흐름은 Game.BetweenFloors
// 등급·미믹·5개 상자 (사용자 2026-12-23): 등급 = 안에 든 유물 중 가장 높은 희귀도 (일반 상자 = 일반만). 쉼터 상자만 미믹(MimicPct)·5개(BigPct). 모두 제안 시드(ORnd)라 재현된다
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
            var o = Offer(S);
            if (ActEnd(S.stage)) for (int k = 0; k < 40 && o.All(r => r.rar == 0); k++) o = Offer(S);   // 40번: 희귀 이상을 이미 다 가졌으면 일반만 준다
            return o;
        }
        public static int ChestGrade(List<RelicDef> items) => items.Count == 0 ? 0 : System.Math.Min(2, items.Max(r => r.rar));
        static ChestRoll Roll(List<RelicDef> items) => new ChestRoll { items = items, grade = ChestGrade(items) };
        // 엘리트·보스 상자: 미믹·5개 없음
        public static ChestRoll EliteChest(State S) => Roll(ChestOffer(S));
        // 쉼터 상자: 미믹이면 유물은 이긴 뒤 MimicPrize로 (닫힌 미믹은 일반 상자와 똑같다 → grade 0)
        public static ChestRoll BreakChestRoll(State S)
        {
            if (ORnd(S) < MimicPct) return new ChestRoll { items = new List<RelicDef>(), mimic = true };
            bool big = ORnd(S) < BigPct; var r = Roll(Offer(S, big ? 5 : 3)); r.big = big; return r;
        }
        // 미믹을 이긴 뒤 진짜 상자: 첫 카드가 희귀 이상 (희귀 이상이 바닥났으면 일반)
        public static ChestRoll MimicPrize(State S) => Roll(Offer(S, 3, 1));

        // 미믹 전투: 3×3 작은 판 가운데 미믹 한 마리, 증원 없음 (흑마법사 끼워 넣기도 지운다). 층 판정(Cleared)과 따로 둔다
        static readonly StageDef MimicStage = new StageDef { cols = 3, rows = 3, budget = 0, start = 0, every = 99, pool = new string[0], boss = "mimic" };
        public static void StartMimic(State S) { StartStage(S, MimicStage); S.reinf.Clear(); }
        public static bool MimicDone(State S) => S.hp <= 0 || S.cols.All(c => c.Count == 0);
    }
}
