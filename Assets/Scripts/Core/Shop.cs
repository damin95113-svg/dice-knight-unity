// 층 사이 쉼터 (사용자 2026-12-21): 매 층을 깨면 황금마차(상점) · 대장장이 · 보물상자 중 하나 (12-23부터 주사위로, Core/Break.cs).
// 황금마차: 상점 주인이 판다. 1 회복 물약 · 2 네잎클로버(행운 +1) · 3·4·5 유물(일반 20부터, 막마다 +ActMarkup). 리롤 10. 눈 새기기는 없다.
// 대장장이: 한 번 들를 때 새기기·인첸트 중 한쪽만 (사용자 2026-12-26). 눈 새기기 = 한 번에 SmithCarveCost 15, 쇠조각이 닿는 만큼 몇 번이든 (사용자 2026-12-26 "있는돈 다 털 수 있게끔. 대신 한번당 15원" · 이번 런 주사위에 4→5→6, 런이 끝나면 1·2·3으로). 인첸트 = 주사위 하나, 고를 때 30 (SmithPay · Core/Enchant.cs). 휴식: 체력 RestAmt 회복.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    // kind: "relic" | "die" | "clover" | "potion". id: 유물 id / 임시 주사위 종류 / "clover" / "potion"
    public class ShopItem { public string kind, id; public int price; public bool sold; }

    public static partial class Rules
    {
        // ShopReroll, PotionPrice, RelicPrice, DiePrice, ActMarkup, CloverPrice, PotionPct, RunFaces, RunFaceCost → balance/balance.json

        // 출정 구성: 런마다 1·2·3 눈, 각인 없음 (강화는 런 안 상점에서)
        public static Loadout RunLoadout(string ch) => new Loadout { faces = (int[])RunFaces.Clone(), ch = ch ?? "knight", marks = null, ember = 0 };

        public static int PotionAmt(State S) => JsRound(S.max * PotionPct);
        public static int Price(State S, ShopItem it) => BonusPrice(S, BreakShop, BasePrice(S, it));   // 쉼터 같은 눈 덤이면 할인 (Core/Break.cs)
        static int BasePrice(State S, ShopItem it)
        {
            int up = ActMarkup[Math.Min(Act(S.stage), ActMarkup.Length - 1)] + RelicSurcharge * Math.Max(0, S.relics.Count - SurchargeFrom + 1);   // 막별 할증 + 유물 SurchargeFrom개째부터 개당 할증 (2026-12-22)
            if (it.kind == "relic") return RelicPrice[Math.Max(0, Math.Min(2, Rarity(it.id)))] + up;
            if (it.kind == "die") return DiePrice;   // 30 고정 (사용자 2026-12-21)
            if (it.kind == "clover") return CloverPrice;
            return PotionPrice + PotionPerAct * Act(S.stage);   // 막마다 오르던 값은 없앰 (사용자 2026-12-26 "막마다 5씩 오르는 물약값도 없애", PotionPerAct 0)
        }

        // 상점 열기 (층 돌파 쇠조각을 먼저 준다). 이미 열려 있으면 그대로 (다시 그려도 진열이 안 바뀐다)
        public static List<ShopItem> OpenShop(State S)
        {
            PayFloor(S); if (S.shop != null) return S.shop;
            S.shopBought = false; S.shopRerolls = 0; S.shop = new List<ShopItem>(); MarkReceipt(S);
            // 칸 순서 고정 (사용자 2026-12-21, 2번은 12-22 스킬 충전 → 네잎클로버, 12-22 임시 주사위 빼고 3·4·5 유물): 1 물약 · 2 네잎클로버 · 3·4·5 유물
            S.shop.Add(new ShopItem { kind = "potion", id = "potion" });
            S.shop.Add(new ShopItem { kind = "clover", id = "clover" });
            foreach (var r in Offer(S, 3, CostShopPct).Take(ShopRelics)) S.shop.Add(new ShopItem { kind = "relic", id = r.id });
            Reprice(S); return S.shop;
        }
        public const int ShopRelics = 3;
        static void Reprice(State S) { foreach (var it in S.shop) it.price = Price(S, it); }

        // 황금마차 영수증 (사용자 2026-12-18): 지난 방문 뒤 번 쇠조각을 출처별로. 상점을 열 때 누계를 찍어 둔다
        public class RcLine { public string name, detail; public int v; }
        public static int Gained(State S) => S.scrap + S.scrapSpent - S.rcEarned;   // 산 것은 scrap↓ scrapSpent↑라 상쇄
        public static string ReceiptFloors(State S) { int a = S.rcStage + 1, b = S.stage + 1; return a >= b ? b + "층" : a + "~" + b + "층"; }
        public static List<RcLine> Receipt(State S)
        {
            var L = new List<RcLine>();
            void Add(string n, string d, int v) { if (v > 0) L.Add(new RcLine { name = n, detail = d, v = v }); }
            Add("층 돌파", ReceiptFloors(S), S.scrapFloor - S.rcFloor);
            int k = S.scrapKill - S.rcKill; Add("처치", k + "마리 × " + ScrapKill, k);
            int bs = S.scrapBoss - S.rcBoss; Add("보스", bs / ScrapBoss + "마리 × " + ScrapBoss, bs);
            Add("퍼펙트", (S.perfects - S.rcPerfects) + "번", S.scrapPerfect - S.rcPerfect);
            int gg = S.scrapGold - S.rcGold; if (gg != 0) L.Add(new RcLine { name = "황금 고블린", detail = gg > 0 ? "떨군 것" : "도둑맞음", v = gg });   // 음수일 수 있다
            Add("기타", "", Gained(S) - L.Sum(x => x.v));   // 디버그 F6 등
            return L;
        }
        public static void MarkReceipt(State S) { S.rcStage = S.stage + 1; S.rcFloor = S.scrapFloor; S.rcKill = S.scrapKill; S.rcBoss = S.scrapBoss; S.rcPerfect = S.scrapPerfect; S.rcPerfects = S.perfects; S.rcGold = S.scrapGold; S.rcEarned = S.scrap + S.scrapSpent; }

        public static bool CanBuy(State S, int i) => S.shop != null && i >= 0 && i < S.shop.Count && !S.shop[i].sold && S.scrap >= S.shop[i].price && !(S.shop[i].kind == "potion" && S.hp >= S.max) && !(S.shop[i].kind == "clover" && S.luck >= LuckMax);
        // 유물 칸이 가득이면 drop(버릴 유물)을 함께 준다. 실패하면 아무것도 바뀌지 않는다
        public static bool NeedsDrop(State S, int i) => S.shop != null && i >= 0 && i < S.shop.Count && S.shop[i].kind == "relic" && RelicFull(S);
        public static bool Buy(State S, int i, string drop = null)
        {
            if (!CanBuy(S, i)) return false; var it = S.shop[i];
            if (it.kind == "relic") { if (RelicFull(S)) { if (drop == null || !SwapRelic(S, drop, it.id)) return false; } else PickRelic(S, it.id); }
            else if (it.kind == "die") TakeDie(S, it.id);
            else if (it.kind == "clover") S.luck++;   // CanBuy가 LuckMax를 지킨다
            else S.hp = Math.Min(S.max, S.hp + PotionAmt(S));
            S.scrap -= it.price; S.scrapSpent += it.price; it.sold = true; if (it.price > 0) S.shopBought = true; Reprice(S); return true;
        }

        public static bool CanRerollShop(State S) => S.shop != null && S.scrap >= ShopReroll && S.shop.Any(x => !x.sold && (x.kind == "relic" || x.kind == "die"));
        // 리롤: 안 팔린 유물 칸만 새로 (팔린 칸은 빈 채로, 클로버·물약은 그대로. 임시 주사위 칸은 12-22부터 없지만 코드는 남김)
        public static bool RerollShop(State S)
        {
            if (!CanRerollShop(S)) return false;
            var keep = new HashSet<string>(S.shop.Where(x => x.kind == "relic").Select(x => x.id));
            var fresh = new List<RelicDef>(); for (int t = 0; t < 4 && fresh.Count < ShopRelics; t++) foreach (var r in Offer(S, 3, t == 0 ? CostShopPct : 0)) if (!keep.Contains(r.id) && !fresh.Any(f => f.id == r.id)) fresh.Add(r);
            if (fresh.Count == 0 && !S.shop.Any(x => !x.sold && x.kind == "die")) return false;   // 바꿀 것이 없으면 돈을 받지 않는다
            S.scrap -= ShopReroll; S.scrapSpent += ShopReroll; S.shopRerolls++;
            int k = 0;
            foreach (var it in S.shop)
            {
                if (it.sold) continue;
                if (it.kind == "relic" && k < fresh.Count) it.id = fresh[k++].id;
                else if (it.kind == "die") it.id = DIE_KINDS[(Array.IndexOf(DIE_KINDS, it.id) + 1) % DIE_KINDS.Length];
            }
            Reprice(S); return true;
        }

        // 떠나기: 그냥 떠난다. 쉬려면 쉼터에서 휴식을 골라야 한다
        public static bool LeaveShop(State S) { S.shop = null; return false; }

        // 쓰지 않고 떠나면 확인창 (사용자 2026-12-22). 살 것·새길 것이 하나도 없으면 묻지 않는다. 리롤만 한 것은 안 산 것
        public static bool ShopUnused(State S) { if (S.shop == null || S.shopBought) return false; for (int i = 0; i < S.shop.Count; i++) if (CanBuy(S, i)) return true; return false; }
        public static bool ForgeUnused(State S, bool carved) { if (carved || SmithUsed(S)) return false; for (int i = 0, n = OwnedDice(S); i < n; i++) if (CanCarveRun(S, i)) return true; return CanEnchantAny(S); }   // 인첸트도 대장장이 일 (Core/Enchant.cs). 한 번이라도 새겼거나 인첸트 값을 냈으면 (SmithUsed) 묻지 않는다

        // ── 층 사이 쉼터: 셋 중 하나 (사용자 2026-12-21) ──
        // 휴식 = Rules.Rest (최대 체력 40%, 불씨 6단계 25%). 영수증은 쉼터에 들어설 때 한 번 (View가 PayFloor → Receipt → MarkReceipt)
        public const string BreakShop = "shop", BreakSmith = "smith", BreakRest = "rest";

        // ── 런 한정 눈 강화: 영구 주사위마다 따로 (OwnedDice). 새로 얻은 주사위도 3부터 (사용자 2026-12-20) ──
        public static int NextRunFace(State S, int i) { SyncFaces(S); return i >= 0 && i < OwnedDice(S) ? S.faces[i] + 1 : 99; }
        // 대장장이는 한 번 들를 때 한쪽 일만 한다 (사용자 2026-12-26 "선택지는 두개: 새기기 or 인챈트하기"): 새기기를 한 번이라도 하면 그 쉼터에서 인첸트는 못 하고, 인첸트를 고르면 새기기는 못 한다.
        // 새기기: 한 번에 SmithCarveCost, 새길 때마다 낸다. 쇠조각이 닿는 만큼 어느 주사위든 몇 번이든 (사용자 2026-12-26 "눈금 해금은 있는돈 다 털 수 있게끔. 대신 한번당 15원"). 고르는 것만으로는 값도 없고 묶이지도 않는다 (첫 새기기에서 묶인다).
        // 인첸트: 값은 고를 때 바로 낸다 (사용자 2026-12-26 "인챈트는 선택시 30 사용"): SmithPay(SmithEnch) 가 30을 받고 그 방문을 인첸트로 묶는다. 그 뒤 Enchant 는 값 없이 한 번만 된다 (SmithPaid).
        //   값을 낸 뒤에는 바꿀 수 없다 (돌려받지도 못한다 → 화면은 인첸트를 걸 때까지 닫히지 않는다). SmithPay 없이 바로 Enchant 를 부르면 (봇 · 테스트) 그 자리에서 30을 내고 한다: 결과는 같다
        // 쉼터는 층마다 한 번이라 "쓴 층"으로 적는다 (State.smithStage == S.stage 면 이번 방문은 smithKind 쪽으로 묶였다). 층이 바뀌면 저절로 풀려서 봇·테스트가 따로 여닫지 않아도 된다
        public const int SmithCarveCost = 15;   // 새기기 한 번 값: 눈과 상관없이 15 (전에는 눈마다 RunFaceCost 8/14/20). 나중에 balance/balance.json shop으로 옮길 값
        public const string SmithCarve = "carve", SmithEnch = "ench";   // State.smithKind
        public static bool SmithUsed(State S) => S.smithStage == S.stage;
        public static bool SmithTied(State S, string kind) => SmithUsed(S) && S.smithKind == kind;   // 이번 방문이 그쪽으로 묶였다 (새기기 = 한 번 이상 새겼다, 인첸트 = 30을 냈다)
        public static bool SmithPaid(State S, string kind) => kind == SmithEnch && SmithTied(S, kind) && !S.smithDone;   // 인첸트 값을 냈고 아직 안 걸었다 (새기기는 미리 내지 않는다)
        public static int SmithCost(string kind) => kind == SmithCarve ? SmithCarveCost : kind == SmithEnch ? EnchCost : -1;   // 새기기 = 한 번 값, 인첸트 = 고를 때 내는 값 (기본)
        public static int SmithCost(State S, string kind) { int c = SmithCost(kind); return c < 0 ? c : BonusPrice(S, BreakSmith, c); }   // 이번 방문 값 (쉼터 같은 눈 덤이면 절반, Core/Break.cs)
        // 맡길 일이 있나: 새기기 = 더 새길 수 있는 주사위, 인첸트 = 인첸트가 없는 주사위
        public static bool SmithHasJob(State S, string kind) { for (int i = 0, n = OwnedDice(S); i < n; i++) if (kind == SmithCarve ? CarveRunCost(S, i) >= 0 : kind == SmithEnch && EnchOf(S, i) == null) return true; return false; }
        // 고를 수 있나: 새기기 = 인첸트로 묶이지 않았고 한 번 값(15)이 있고 새길 눈이 있다 / 인첸트 = 이번 방문에 아무것도 안 했고 30이 있고 걸 주사위가 있다
        public static bool CanSmithPay(State S, string kind) { int c = SmithCost(S, kind); return c >= 0 && S.scrap >= c && SmithHasJob(S, kind) && (kind == SmithCarve ? !SmithTied(S, SmithEnch) : !SmithUsed(S)); }
        // 고른다: 인첸트는 여기서 30을 내고 묶인다. 새기기는 값 없이 화면만 연다 (값은 CarveRun 이 새길 때마다 받는다) → 아직 안 새겼으면 인첸트로 돌아갈 수 있다
        public static bool SmithPay(State S, string kind)
        {
            if (!CanSmithPay(S, kind)) return false; if (kind == SmithCarve) return true;
            int c = SmithCost(S, kind); S.scrap -= c; S.scrapSpent += c; S.smithStage = S.stage; S.smithKind = kind; S.smithDone = false; if (S.shop != null) S.shopBought = true; return true;
        }
        public static int CarveRunCost(State S, int i) { if (Has(S, "lastcarve")) return -1; int f = NextRunFace(S, i); return f <= FaceCap(S) ? SmithCost(S, SmithCarve) : -1; }   // 새기기 한 번 값. -1 = 더 못 새긴다 (다 새겼거나 1막의 눈 6)
        public static int FaceCap(State S) => Act(S.paidStage == S.stage ? S.stage + 1 : S.stage) == 0 ? 5 : 6;   // 눈 6은 2막부터 (사용자 2026-12-19: 빌드가 1막에서 끝나지 않게). 1막 보스를 깬 뒤 쉼터(층 쇠조각 지급됨)부터는 새길 수 있다
        public static bool CanCarveRun(State S, int i) { int c = CarveRunCost(S, i); return c >= 0 && S.scrap >= c && !SmithTied(S, SmithEnch); }
        public static bool CarveRun(State S, int i)
        {
            if (!CanCarveRun(S, i)) return false; int c = CarveRunCost(S, i);
            S.scrap -= c; S.scrapSpent += c; S.smithStage = S.stage; S.smithKind = SmithCarve; S.smithDone = true; if (S.shop != null) S.shopBought = true;   // 새길 때마다 낸다. 강화도 산 것 (휴식과 둘 중 하나). 이번 방문은 새기기로 묶인다 (인첸트 불가)
            S.faces[i]++; S.carved++; return true;
        }
    }
}
