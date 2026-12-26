// 층 사이 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자, 아래 1·2·3 주사위. 보스 앞(5층 뒤)만 굴리지 않고 휴식·대장장이 중 고른다 (2026-12-25).
// 굴리고 고르기 (사용자 2026-12-26 "3번 제안사항은 그대로 진행" · 로그라이크 점검 3번): 주사위 2개를 굴려 나온 두 곳 중 하나를 고른다. 같은 눈이면 그곳 하나에 덤이 붙는다.
// 다시 굴리기 한 번은 그대로 (사용자 2026-12-24): 두 주사위를 함께 다시 굴린다. 덤 내용은 Claude가 고른 값 (아래 BreakBonus*).
// 연출은 View/BreakView.cs, 흐름은 ShopView.FloorBreak. 굴림은 런 시드(Rnd)라 테스트에서 재현된다.
using System.Collections.Generic;

namespace DiceKnight
{
    // bonusStage · bonusDest: 이 층 쉼터에서 같은 눈이 나와 덤이 붙은 곳 (층이 바뀌면 저절로 풀린다)
    public partial class State { public int bonusStage = -1; public string bonusDest; }

    public static partial class Rules
    {
        public const string BreakChest = "chest";
        public static readonly string[] BreakDest = { BreakShop, BreakSmith, BreakChest };   // 눈 1·2·3 순
        public const int BreakDice = 2;   // 굴리는 주사위 수 (사용자 2026-12-26)
        public static int BreakRoll(State S) => 1 + (int)(Rnd(S) * 3);   // 주사위 하나, 1~3 고르게
        public static int[] BreakRollAll(State S) { var r = new int[BreakDice]; for (int i = 0; i < r.Length; i++) r[i] = BreakRoll(S); return r; }
        public const int BreakRerolls = 1;   // 첫 굴림 뒤 다시 굴리기 횟수 (사용자 2026-12-24)
        // 다시 굴리기: 남은 횟수가 있으면 하나 쓰고 두 주사위를 함께 새로 굴린다. 없으면 null이고 시드를 건드리지 않는다
        public static int[] BreakReroll(State S, ref int left) { if (left <= 0) return null; left--; return BreakRollAll(S); }
        public static bool BreakDouble(int[] r) => r != null && r.Length >= 2 && r[0] == r[1];
        // 고를 수 있는 눈: 나온 눈(중복 없이, 작은 눈부터). 같은 눈이면 하나뿐 → 고를 것 없이 그곳 + 덤
        public static List<int> BreakPicks(int[] r) { var L = new List<int>(); foreach (var v in r) if (v >= 1 && v <= 3 && !L.Contains(v)) L.Add(v); L.Sort(); return L; }
        public static string BreakOf(int roll) => BreakDest[roll - 1];

        // ── 같은 눈 덤 (Claude의 값, 2026-12-26) ──
        // 황금마차: 이번 방문 모든 물건 값 BonusShopOff% 할인 (리롤 값은 그대로) · 대장장이: 새기기 한 번 · 인첸트 값 절반 · 보물상자: 큰 보물상자(5개 중 하나), 미믹 없음
        public const int BonusShopOff = 30;
        public static void SetBreakBonus(State S, string dest) { S.bonusStage = S.stage; S.bonusDest = dest; }
        public static bool BreakBonus(State S, string dest) => S != null && S.bonusStage == S.stage && S.bonusDest == dest;
        public static int BonusPrice(State S, string dest, int p) => !BreakBonus(S, dest) ? p : dest == BreakShop ? p - p * BonusShopOff / 100 : dest == BreakSmith ? (p + 1) / 2 : p;
        public static string BonusText(string dest) => dest == BreakShop ? "모든 값 " + BonusShopOff + "% 할인" : dest == BreakSmith ? "새기기·인첸트 반값" : "큰 상자 · 미믹 없음";   // 쉼터 카드 위 덤 띠 (짧게)

        // 쉼터 보물상자: 그 층 상점과 같은 확률의 유물 3개 (쉼터 층은 막 끝이 아니라 ChestOffer = Offer)
        public static List<RelicDef> BreakChestOffer(State S) => ChestOffer(S);
        // 보스 앞 쉼터 (사용자 2026-12-25): 막의 5층 뒤 쉼터는 굴리지 않고 휴식(RestAmt) 또는 대장장이 중 하나를 고른다. 막마다 회복 기회는 이 한 번
        public static bool RestBreak(int stage) => stage % 6 == 4 && ShopFloor(stage);
    }
}
