// 유물 180종 확장 (design/relics-180.md): 새 유물 효과. Rules.cs의 정해진 자리(훅)에서 부른다.
// 상태는 S.rv (문자열 키 → 정수)에 둔다. 키 규칙: "id" = 이번 턴에 쓰는 값, "id>" = 다음 턴 값 (턴 시작에 옮긴다), "id#" = 층·턴 카운터.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        public static int RV(State S, string k) => S.rv != null && S.rv.TryGetValue(k, out var v) ? v : 0;
        static void SetRV(State S, string k, int v) { if (S.rv == null) S.rv = new Dictionary<string, int>(); if (v == 0) S.rv.Remove(k); else S.rv[k] = v; }
        static void AddRV(State S, string k, int d) => SetRV(S, k, RV(S, k) + d);
        static Mon Front(State S, int c) => c >= 0 && c < S.cols.Count && S.cols[c].Count > 0 && !Held(S, c) ? S.cols[c][0] : null;
        static IEnumerable<Mon> Fronts(State S) { for (int c = 0; c < S.cols.Count; c++) { var m = Front(S, c); if (m != null) yield return m; } }
        static readonly string[] DarkFoes = { "hexer", "warlock", "witch", "jailer", "archmage", "lich" };
        static void Flash(List<Ev> ev, string id) { if (ev != null) ev.Add(new Ev { k = "relic", t = id }); }
        // 다음 턴으로 넘기는 값들 (턴 시작에 "id>" → "id")
        static readonly string[] NextKeys = { "killstreak", "momentum", "stance", "bastion", "tripleroll", "rollsave", "rerollbank" };
        // 공격칸 배지의 배수 글자: 칸 최종 배수 + 기사의 방패 0.5. 족보가 없어도 배수가 1이 아니면 보인다 (예전엔 족보 칸만 보여서 방패 ×1.5가 페어 칸에 붙은 것처럼 보였다)
        public static double SlotMult(State S, int c) => PowerAt(S, c).mult + (KShieldCol(S) == c ? .5 : 0);
        public static string SlotTag(State S, int c)
        {
            var p = PowerAt(S, c); if (p.val <= 0) return ""; double mu = SlotMult(S, c);
            if (p.tag == "" && Math.Abs(mu - 1) < 1e-9) return "";
            return "×" + (mu % 1 == 0 ? ((int)mu).ToString() : mu.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }
        // 스킬을 쓰는 턴인가 (장전 중 미리보기 포함)
        static bool SkillTurn(State S) => S.freeze || S.skillOn != null;
        static int ChargeNow(State S) => S.charge - (S.freeze ? 1 : 0);   // 장전한 결정은 해결 첫머리에서 쓰인다 (미리보기 = 결과)

        // ── 칸 피해·방어 배수 (PowerAt 끝, 반올림 전). 조건은 실제 눈으로, 피해는 보정값으로 ──
        static void FxPower(State S, int at, bool atk, List<Die> ds, Power c, List<int> cols, ref int bse, ref double cm, ref int flat)
        {
            var vals = ds.Select(d => d.v).ToList(); int n = vals.Count, sum = vals.Sum();
            if (!atk)
            {
                if (Has(S, "heavysix")) bse += 3 * vals.Count(v => v == 6);
                return;
            }
            var front = Front(S, at); int first = cols.Count > 0 ? cols[0] : -9;
            int pairV = c.tag == "페어" ? vals.GroupBy(v => v).Where(g => g.Count() >= 2).Select(g => g.Key).DefaultIfEmpty(0).Max() : 0;
            if (Has(S, "bigpair") && pairV >= 5) cm += .5;
            if (Has(S, "lowpair") && pairV >= 1 && pairV <= 2) cm += 1;
            int ones = vals.Count(v => v == 1);
            if (Has(S, "snakeeyes") && ones >= 2) bse += (Has(S, "ace") ? 2 : 5) * ones;   // 1은 6으로 (1은 사실 4와 겹치면 큰 쪽)
            if (Has(S, "oddeven") && n >= 3 && (vals.All(v => v % 2 == 1) || vals.All(v => v % 2 == 0))) cm += .25;
            if (Has(S, "pyramid"))
            {
                var tags = cols.Select(k => ComboAt(S, k).tag).ToList();
                if (tags.Any(t => t == "페어" || t == "투페어") && tags.Any(Big)) cm += .5;
            }
            if (Has(S, "crescendo") && cols.Count >= 2 && at == cols[cols.Count - 1])
            {
                var ms = cols.Select(k => ComboAt(S, k).mult).ToList(); bool up = true; for (int i = 1; i < ms.Count; i++) if (ms[i] <= ms[i - 1]) up = false;
                if (up) cm += 1;
            }
            if (Has(S, "fivefinger") && n == 5) cm += 1;
            if (Has(S, "lonewolf") && cols.Count >= 2 && cols.All(k => ValsAt(S, k).Count == 1)) cm += 1;
            if (Has(S, "scatter") && cols.Count >= 4) flat += 5;
            if (Has(S, "edges") && (at == 0 || at == S.cols.Count - 1)) cm += .5;
            if (Has(S, "bullseye") && (S.cols.Count % 2 == 1 ? at == S.cols.Count / 2 : at == S.cols.Count / 2 || at == S.cols.Count / 2 - 1)) cm += .5;
            if (Has(S, "checker") && cols.Count >= 2) { bool apart = true; for (int i = 1; i < cols.Count; i++) if (cols[i] - cols[i - 1] < 2) apart = false; if (apart) cm += .3; }
            if (Has(S, "onepunch") && cols.Count == 1 && n >= 2 && !S.dice.Any(d => d.at == Def && !d.rusty)) cm += .5;
            if (Has(S, "twinshot") && cols.Count == 2 && ValsAt(S, cols[0]).Sum() == ValsAt(S, cols[1]).Sum()) cm += 1;
            if (front != null && (Has(S, "pickoff") || Has(S, "giantslayer")))
            {
                var fr = Fronts(S).ToList();
                if (fr.Count >= 2)
                {
                    if (Has(S, "pickoff") && front.hp == fr.Min(m => m.hp)) cm += .5;
                    if (Has(S, "giantslayer") && front.hp == fr.Max(m => m.hp)) cm += .5;
                }
            }
            if (Has(S, "allshake") && S.rerolls == 0 && S.rolled > 0) flat += 4;
            if (Has(S, "gambit")) cm += Math.Min(.5, .1 * S.rolled);
            if (Has(S, "fiveglove")) bse += 3 * vals.Count(v => v == 5);
            if (Has(S, "triangle")) bse += 3 * vals.Count(v => v == 3);
            if (Has(S, "lowroad") && n >= 2 && vals.Max() <= 3) cm += .5;
            if (Has(S, "highroad") && n >= 1 && vals.Min() >= 5) cm += .3;
            if (Has(S, "perfect10") && sum == 10) cm += 1;
            if (Has(S, "ascending") && cols.Count >= 2) { var ss = cols.Select(k => ValsAt(S, k).Sum()).ToList(); bool up = true; for (int i = 1; i < ss.Count; i++) if (ss[i] <= ss[i - 1]) up = false; if (up) cm += .3; }
            if (Has(S, "dicecount")) flat += 2 * n;
            if (Has(S, "overcharge") && ChargeNow(S) >= MaxCharge) cm += .3;
            if (Has(S, "spellecho") && SkillTurn(S)) cm += .5;
            if (Has(S, "alarm") && front != null && front.cd == 1 && front.atk > 0) cm += .5;
            if (Has(S, "blitz") && S.turn == 1) cm += .5;
            if (Has(S, "latebloom") && S.turn >= 5) cm += .5;
            if (Has(S, "training")) flat += RV(S, "training");
            if (Has(S, "fame")) cm += .5 * RV(S, "fame");
            if (Has(S, "scars")) flat += RV(S, "scars");
            if (Has(S, "collector")) flat += S.relics.Count / 2;   // 수집가: 유물 2개마다 +1 (2026-12-26 약화)
            if (Has(S, "canopener") && front != null && ArmorAt(S, at, front) > 0) cm += .5;
            if (Has(S, "exorcist") && front != null && DarkFoes.Contains(front.t)) cm += .5;
            if (Has(S, "carver") && ds.Any(d => d.mark != null)) cm += .3;
            if (Has(S, "jackpot") && n >= 2 && vals.All(v => v == 6)) cm += 1;
            if (Has(S, "momentum") && RV(S, "momentum") > 0) cm += .25;
            if (at == first)   // 첫 공격칸 = 주사위가 놓인 가장 왼쪽 공격칸
            {
                if (Has(S, "killstreak") && RV(S, "killstreak") > 0) cm += .25 * Math.Min(4, RV(S, "killstreak"));
                if (Has(S, "stance")) flat += RV(S, "stance");
                if (Has(S, "bastion") && RV(S, "bastion") > 0) cm += .5;
            }
        }

        // ── 방어칸 밖에서 이번 턴에 얻는 방어 (BonusBlock) ──
        static int FxBlock(State S)
        {
            int b = 0; var cols = AtkCols(S);
            if (Has(S, "stepwall")) foreach (int k in cols) { var t = ComboAt(S, k).tag; if (t == "스트레이트" || t == "롱 스트레이트") b += 2 * ValsAt(S, k).Count; }
            if (Has(S, "quadwall")) foreach (int k in cols) { var t = ComboAt(S, k).tag; if (t == "포카드" || t == "파이브카드") b += ValsAt(S, k).Sum(); }
            if (Has(S, "spreadguard")) b += 2 * cols.Count;
            if (Has(S, "rerollguard")) b += 2 * S.rolled;
            if (Has(S, "spellward") && SkillTurn(S)) b += 8;
            return b;
        }

        // ── 한 턴 주사위 수 가산 (턴 시작 판정) ──
        static int FxDice(State S) => (Has(S, "sparedie") && S.hp * 2 <= S.max ? 1 : 0) + (Has(S, "finaldie") && S.turn <= 1 ? 1 : 0);

        // ── 턴 시작 (StartTurn 끝): 다음 턴 값 옮기기, 리롤·방어 ──
        static void FxTurnStart(State S)
        {
            foreach (var k in NextKeys) { SetRV(S, k, RV(S, k + ">")); SetRV(S, k + ">", 0); }
            S.rerolls += RV(S, "tripleroll") + RV(S, "rollsave") + RV(S, "rerollbank");
            if (Has(S, "openguard") && S.turn == 1) S.block += 10;
            if (Has(S, "tempered")) S.block += RV(S, "tempered#");
            if (Has(S, "callus")) S.block += RV(S, "callus");
        }

        // ── 층 시작 (StartStage, 첫 StartTurn 전) ──
        static void FxStageStart(State S)
        {
            foreach (var k in new[] { "tempered#", "scars", "mirage#", "secondwind#", "stall#", "rerollbank#", "tumble#", "deepbreath#", "pilgrim#", "refund#", "fang#", "coil#", "vampF#" }) SetRV(S, k, 0);
            if (Has(S, "quickcharge") && S.charge < ChargeCap(S)) S.charge++;
            if (Has(S, "snooze")) { var fr = Fronts(S).Where(m => !MON[m.t].boss).ToList(); if (fr.Count > 0) fr.OrderBy(m => m.cd).First().cd += 2; }
        }

        // ── 처치 (Hit 안, OnKill 뒤) ──
        static void FxKill(State S, int c, Mon m, int over, bool perfect, bool dice, bool solo, List<Ev> ev)
        {
            if (Has(S, "soloheal") && dice && solo) Heal(S, 1, false, ev);
            if (Has(S, "vampstaff") && dice && over > 0 && RV(S, "vamp#") < 3 && RV(S, "vampF#") < 6) { int h = Math.Min(over, Math.Min(3 - RV(S, "vamp#"), 6 - RV(S, "vampF#"))); AddRV(S, "vamp#", h); AddRV(S, "vampF#", h); Heal(S, h, false, ev); }   // 층당 6 (2026-12-26 약화)
            if (Has(S, "rerollbank")) { AddRV(S, "rerollbank#", 1); if (RV(S, "rerollbank#") % 3 == 0) { AddRV(S, "rerollbank>", 1); Flash(ev, "rerollbank"); } }
            if (Has(S, "bloodrage")) AddRV(S, "rage#", 3);
            if (Has(S, "exact") && perfect) Heal(S, 1, false, ev);
            if (Has(S, "fame") && MON[m.t].boss) { AddRV(S, "fame", 1); Flash(ev, "fame"); }
            if (Has(S, "firecracker") && S.fxQ != null) S.fxQ.Add(c);
        }

        // ── 플레이어 해결 끝 (전리품 주머니 앞) ──
        static void FxAfterPlayer(State S, List<Ev> ev, Power[] powers, List<int> atkCols, int k0, bool tripled, int ev0)
        {
            int defN = S.dice.Count(d => d.at == Def && !d.rusty);
            if (Has(S, "longjump")) foreach (int c in atkCols) if (powers[c].tag == "롱 스트레이트" && powers[c].val > 0) Burst(S, "longjump", c, powers[c].val, ev, new[] { c - 1, c + 1 });
            if (Has(S, "fivebell")) foreach (int c in atkCols) if ((powers[c].tag == "포카드" || powers[c].tag == "파이브카드") && powers[c].val / 2 > 0) Burst(S, "fivebell", c, powers[c].val / 2, ev, AllCols(S), true);
            if (Has(S, "quake")) { int bc = -1, bv = 0; foreach (int c in atkCols) if (Big(powers[c].tag)) { int v = ValsAt(S, c).Sum(); if (v > bv) { bv = v; bc = c; } } if (bc >= 0) Burst(S, "quake", bc, bv, ev, AllCols(S), true); }
            if (Has(S, "splash")) foreach (int c in atkCols) if (powers[c].val / 5 > 0) Burst(S, "splash", c, powers[c].val / 5, ev, new[] { c - 1, c + 1 });
            if (Has(S, "meteor")) { int sixes = S.dice.Count(d => d.at >= 0 && !d.rusty && d.v == 6); if (sixes >= 2) Burst(S, "meteor", -1, 5 * sixes, ev, AllCols(S), true); }
            if (Has(S, "thunderclock") && S.turn % 5 == 0) Burst(S, "thunderclock", -1, 4, ev, AllCols(S), true);
            if (S.skillOn != null)
            {
                if (Has(S, "nova")) Burst(S, "nova", -1, Math.Min(8, S.block / 2), ev, AllCols(S), true);
                if (Has(S, "meditate")) { Heal(S, 2, false, ev); Flash(ev, "meditate"); }
            }
            if (S.fxQ != null) { for (int i = 0; i < S.fxQ.Count && i < 3; i++) Burst(S, "firecracker", S.fxQ[i], 3, ev, new[] { S.fxQ[i] - 1, S.fxQ[i] + 1 }); S.fxQ = null; }
            bool fh = atkCols.Any(c => powers[c].tag == "풀하우스") || ComboAt(S, Def).tag == "풀하우스" && defN > 0;
            if (Has(S, "fhheal") && fh) { Heal(S, 2, false, ev); Flash(ev, "fhheal"); }
            if (Has(S, "deepbreath") && S.rolled == 0 && RV(S, "deepbreath#") < 6) { int h = Heal(S, Math.Min(2, 6 - RV(S, "deepbreath#")), false, ev); AddRV(S, "deepbreath#", h); }
            if (Has(S, "pilgrim") && defN > 0 && !S.noDef && Hand(ComboAt(S, Def).tag) && RV(S, "pilgrim#") < 6) { int h = Heal(S, Math.Min(2, 6 - RV(S, "pilgrim#")), false, ev); AddRV(S, "pilgrim#", h); Flash(ev, "pilgrim"); }
            if (Has(S, "firstcontact") || Has(S, "dazzle")) Delays(S, ev, ev0);
            int kills = S.kills - k0;
            if (Has(S, "refund") && S.skillOn != null && kills >= 2 && S.charge < ChargeCap(S) && RV(S, "refund#") < 2) { S.charge++; AddRV(S, "refund#", 1); Flash(ev, "refund"); ev.Add(new Ev { k = "charge" }); }
            if (Has(S, "tripleroll")) SetRV(S, "tripleroll>", tripled ? 1 : 0);
            if (Has(S, "stance")) SetRV(S, "stance>", 2 * defN);
            if (Has(S, "bunker")) SetRV(S, "bunker#", defN >= 3 ? 1 : 0);
            if (Has(S, "killstreak")) SetRV(S, "killstreak>", kills);
            if (Has(S, "momentum")) SetRV(S, "momentum>", kills > 0 ? 1 : 0);
            if (Has(S, "rollsave")) SetRV(S, "rollsave>", Math.Min(2, S.rerolls));
        }
        // 어지럼 폭탄: ev0 뒤에 대기가 늘어난 적마다 4 (열마다 한 번)
        static void Delays(State S, List<Ev> ev, int ev0)
        {
            if (!Has(S, "dazzle")) return; var hit = new HashSet<int>();
            for (int i = ev0; i < ev.Count; i++) if (ev[i].k == "delay" && ev[i].c >= 0) hit.Add(ev[i].c);
            foreach (int c in hit) Burst(S, "dazzle", c, 4, ev, new[] { c });
        }

        // ── 적 공격 하나가 들어오기 직전 (포위 뒤, 수호 부적 앞): −고정 → 절반 → 상한 → 무효 ──
        static int FxIncoming(State S, Mon m, int c, int raw, List<Ev> ev)
        {
            if (m == null || m.atk <= 0) return raw;
            int floor = (int)Math.Ceiling(m.atk * MinDmgFrac[Math.Min(Act(S.stage), MinDmgFrac.Length - 1)]);   // 3막부터: 감소 유물을 다 합쳐도 원래 공격의 이 비율 밑으로는 못 깎는다 (방어 주사위는 그대로 다 막음, 2026-12-22)
            if (raw <= 0 && floor <= 0) return raw;
            if (Has(S, "shock") && (RV(S, "shock#") >> c & 1) != 0) raw = Math.Max(0, raw - 2);
            if (Has(S, "thickskin")) raw = Math.Max(0, raw - 1);
            if (Has(S, "bunker") && RV(S, "bunker#") > 0) raw = (raw + 1) / 2;
            if (Has(S, "ironwill")) raw = Math.Min(raw, 8);
            raw = Math.Max(raw, Math.Min(m.atk, floor));
            if (raw > 0 && Has(S, "mirage") && RV(S, "mirage#") == 0) { SetRV(S, "mirage#", 1); Flash(ev, "mirage"); return 0; }
            if (raw > 0 && Has(S, "tumble")) { AddRV(S, "tumble#", 1); if (RV(S, "tumble#") % 4 == 0) { Flash(ev, "tumble"); return 0; } }
            return raw;
        }

        // ── 적 턴 끝 (불사조 앞) ──
        static void FxAfterEnemies(State S, List<Ev> ev, bool attacked, int hpLost, bool clean, int ev0)
        {
            int hits = 0; for (int i = ev0; i < ev.Count; i++) if (ev[i].k == "hit") hits++;
            if (Has(S, "tempered") && hits > 0) SetRV(S, "tempered#", Math.Min(6, RV(S, "tempered#") + hits));
            if (Has(S, "scars") && hpLost > 0) SetRV(S, "scars", Math.Min(5, RV(S, "scars") + 1));
            if (Has(S, "bastion")) SetRV(S, "bastion>", clean ? 1 : 0);
            if (Has(S, "stall") && clean && RV(S, "stall#") == 0) { SetRV(S, "stall#", 1); for (int c = 0; c < S.cols.Count; c++) { var m = Front(S, c); if (m != null && !MON[m.t].boss) { m.cd++; ev.Add(new Ev { k = "delay", c = c, t = "stall" }); } } }
            Delays(S, ev, ev0);
            if (Has(S, "secondwind") && S.hp > 0 && S.hp * 3 < S.max && RV(S, "secondwind#") == 0) { SetRV(S, "secondwind#", 1); Heal(S, 8, false, ev); Flash(ev, "secondwind"); }
            SetRV(S, "shock#", 0); SetRV(S, "bunker#", 0);
        }

        // ── 층을 깼을 때 (NextStage, 다음 층으로 넘어가기 전) ──
        static void FxClear(State S)
        {
            if (Has(S, "strongbones")) { S.max += 2; S.hp += 2; }
            if (Has(S, "training")) SetRV(S, "training", Math.Min(6, RV(S, "training") + 1));
            if (Has(S, "callus")) SetRV(S, "callus", Math.Min(5, RV(S, "callus") + 1));
        }
    }
}
