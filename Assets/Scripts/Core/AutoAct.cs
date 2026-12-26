// 디버그 Y 자동 진행 (사용자 2026-12-27): 이 막의 남은 층을 깬 것으로 치고, 층 사이 선택(보물상자·쉼터·황금마차·대장장이)을 아래 규칙대로 골라 막 보스층까지 간다.
// 쉼터 굴림: 같은 눈(덤)이 아니면 다시 굴리기를 쓴다 (다시 굴리기는 게임처럼 BreakRerolls번). 같은 눈이면 그곳, 아니면 나온 곳 중 대장장이 > 보물상자 > 황금마차.
// 대장장이: 같은 인첸트 2개(시너지)가 생길 때까지 인첸트 먼저, 그다음엔 쇠조각 40 이상일 때 눈금 새기기(있는 돈만큼). 유물은 QA 봇이 잰 가치(RelicWeights)가 높은 것.
// 층 쇠조각은 받고, 건너뛴 층의 처치·퍼펙트 쇠조각과 체력 손실은 없다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        public const int AutoCarveAt = 40;   // 이 쇠조각 이상이면 대장장이에서 눈금을 새긴다 (사용자 2026-12-27)

        // 1막 값 → 3막 값을 막에 따라 섞는다 (QA 봇 Bot.RelicW와 같은 식). 표 밖은 등급 평균
        public static double RelicValue(State S, string id)
        {
            double a = Math.Min(1, Act(S.stage) / 2.0);
            if (RelicWeights.TryGetValue(id, out var w)) return w[0] * (1 - a) + w[1] * a;
            int rar = Rarity(id); return rar == 3 ? 0 : rar == 2 ? 22 : rar == 1 ? 15 : 9;
        }

        // 유물 하나 얻기: 칸이 차면 고유 유물이 아닌 것 중 가치가 가장 낮은 것과 바꾼다 (새 것이 더 높을 때만). 얻었으면 true
        static bool AutoTake(State S, string id)
        {
            if (!RelicFull(S)) { PickRelic(S, id); return true; }
            var drop = S.relics.Where(r => !UNIQUE.Any(u => u.id == r)).OrderBy(r => RelicValue(S, r)).FirstOrDefault();
            return drop != null && RelicValue(S, drop) < RelicValue(S, id) && SwapRelic(S, drop, id);
        }
        static string AutoPick(State S, List<RelicDef> offer, string what)
        {
            if (offer == null || offer.Count == 0) return what + " 빈 상자";
            var best = offer.OrderByDescending(r => RelicValue(S, r.id)).First();
            return what + " " + best.name + (AutoTake(S, best.id) ? "" : " (칸이 차서 안 가짐)");
        }

        static bool EnchSynergy(State S) => ENCH.Any(e => EnchOwned(S, e) >= 2);
        static int AutoEnchDie(State S) { SyncFaces(S); int bi = -1; for (int i = 0, n = OwnedDice(S); i < n; i++) if (EnchOf(S, i) == null && (bi < 0 || S.faces[i] > S.faces[bi])) bi = i; return bi; }
        static bool WantEnch(State S) => !EnchSynergy(S) && AutoEnchDie(S) >= 0 && CanSmithPay(S, SmithEnch);
        static bool WantCarve(State S) => S.scrap >= AutoCarveAt && Enumerable.Range(0, OwnedDice(S)).Any(i => CanCarveRun(S, i));

        static string AutoSmith(State S)
        {
            if (WantEnch(S))
            {
                var offer = EnchOffer(S); string e = offer.FirstOrDefault(x => EnchOwned(S, x) == 1) ?? offer[0];   // 하나 가진 인첸트가 나오면 그걸로 2개를 맞춘다
                int i = AutoEnchDie(S); SmithPay(S, SmithEnch);
                return Enchant(S, i, e) ? "대장장이 인첸트 " + EnchName(e) + " (주사위 " + (i + 1) + ")" : "대장장이 (인첸트 실패)";
            }
            if (WantCarve(S))
            {
                int n = 0; SyncFaces(S);
                for (int g = 0; g < 40; g++) { int bi = -1; for (int i = 0, k = OwnedDice(S); i < k; i++) if (CanCarveRun(S, i) && (bi < 0 || S.faces[i] < S.faces[bi])) bi = i; if (bi < 0) break; CarveRun(S, bi); n++; }
                return "대장장이 눈금 새기기 ×" + n;
            }
            return "대장장이 (할 일 없음)";
        }

        static string AutoShop(State S)
        {
            OpenShop(S); var got = new List<string>();
            for (int g = 0; g < 8; g++)
            {
                int bi = -1; double bs = 0;
                for (int i = 0; i < S.shop.Count; i++)
                {
                    var it = S.shop[i]; if (!CanBuy(S, i)) continue;
                    double v = it.kind == "relic" ? RelicValue(S, it.id) : it.kind == "potion" && S.hp < S.max * .6 ? 30 : 0;
                    if (it.kind == "relic" && RelicFull(S)) continue;
                    if (v <= 0) continue; double sc = v / Math.Max(1, it.price); if (sc > bs) { bs = sc; bi = i; }
                }
                if (bi < 0) break;
                var x = S.shop[bi]; got.Add(x.kind == "relic" ? Relic(x.id).name : x.kind == "potion" ? "물약" : x.kind); Buy(S, bi);
            }
            LeaveShop(S);
            return "황금마차 " + (got.Count == 0 ? "산 것 없음" : string.Join("·", got));
        }

        static string AutoChest(State S)
        {
            var roll = BreakChestRoll(S);
            if (roll.mimic) { if (S.hp > S.max / 2 || !MimicCanPay(S)) return "보물상자 미믹 (체력 -" + MimicBite(S) + ")"; MimicPay(S); return "보물상자 미믹 (쇠조각 -" + MimicScrap + ")"; }
            return AutoPick(S, roll.items, roll.big ? "큰 보물상자" : "보물상자");
        }

        // 쉼터 하나 (ShopView.FloorBreak와 같은 순서)
        public static string AutoBreak(State S)
        {
            PayFloor(S); MarkReceipt(S);
            if (RestBreak(S.stage))
            {
                if (S.hp < S.max * .6) { int h0 = S.hp; Rest(S); return "휴식 (체력 +" + (S.hp - h0) + ")"; }
                return AutoSmith(S);
            }
            int left = BreakRerolls; var r = BreakRollAll(S); int rolls = 1;
            while (!BreakDouble(r) && left > 0) { r = BreakReroll(S, ref left); rolls++; }
            string dest;
            if (BreakDouble(r)) { dest = BreakOf(r[0]); SetBreakBonus(S, dest); }
            else
            {
                var can = BreakPicks(r).Select(BreakOf).ToList();
                dest = can.Contains(BreakSmith) && (WantEnch(S) || WantCarve(S)) ? BreakSmith : can.Contains(BreakChest) ? BreakChest : can.Contains(BreakShop) ? BreakShop : can[0];
            }
            string head = "쉼터 [" + string.Join(",", r) + "]" + (rolls > 1 ? " 다시 굴림" : "") + (BreakDouble(r) ? " 같은 눈 덤" : "") + " → ";
            return head + (dest == BreakShop ? AutoShop(S) : dest == BreakSmith ? AutoSmith(S) : AutoChest(S));
        }

        // 지금 층부터 이 막 보스층 앞까지: 층마다 상자(엘리트)·쉼터를 고르고 다음 층으로. 보스층에 서면 멈춘다 (보스층 클리어는 화면 흐름이 한다). 층마다 한 줄
        public static List<string> AutoToBoss(State S)
        {
            var log = new List<string>(); int boss = Act(S.stage) * 6 + 5;
            while (S.stage < boss && S.hp > 0)
            {
                string line = (S.stage + 1) + "층";
                if (ChestFloor(S.stage)) line += " · " + AutoPick(S, ChestOffer(S), "상자");
                if (ShopFloor(S.stage)) line += " · " + AutoBreak(S);
                log.Add(line); NextStage(S);
            }
            return log;
        }
    }
}
