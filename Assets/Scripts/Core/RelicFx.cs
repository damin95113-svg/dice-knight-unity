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
        public static int EnchOwned(State S, string e) => S.ench == null ? 0 : S.ench.Count(x => x == e);
        // 3눈까지만 열린 주사위 (꼬마 주사위 포함). 저주·쌈지·따라쟁이·조커·큰 주사위는 아님
        static bool LowDie(State S, int i, Die d) => d.kind == "low" || d.kind == null && !d.curse && !d.kept && !d.shadow && i >= 0 && FacesOf(S, i) <= 3;
        // 잿더미: 화상 입은 적이 쓰러진 만큼 모든 앞줄에 4 (터진 피해로 또 죽으면 이어서, 20번까지)
        static void Ashes(State S, List<Ev> ev) { for (int g = 0; RV(S, "ashes#") > 0 && g < 20; g++) { AddRV(S, "ashes#", -1); Burst(S, "ashes", -1, 4, ev, AllCols(S), true); } }
        static void Flash(List<Ev> ev, string id) { if (ev != null) ev.Add(new Ev { k = "relic", t = id }); }
        // 다음 턴으로 넘기는 값들 (턴 시작에 "id>" → "id")
        static readonly string[] NextKeys = { "tripleroll", "rollsave", "rerollbank", "encore", "adrenaline" };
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
                if (Has(S, "rivet")) bse += 2 * ds.Count(d => d.ench == "steel");                       // 대갈못: 강철 주사위 방어칸 눈 +2
                if (Has(S, "lowguard")) bse += 2 * ds.Count(d => LowDie(S, S.dice.IndexOf(d), d));    // 낮은 자세: 3눈 주사위 방어칸 눈 +2
                return;
            }
            var front = Front(S, at); int first = cols.Count > 0 ? cols[0] : -9;
            int pairV = c.tag == "페어" ? vals.GroupBy(v => v).Where(g => g.Count() >= 2).Select(g => g.Key).DefaultIfEmpty(0).Max() : 0;
            if (Has(S, "bigpair") && pairV >= 5) cm += .5;
            if (Has(S, "lowpair") && pairV >= 1 && pairV <= 2) cm += 1;
            int ones = vals.Count(v => v == 1);
            if (Has(S, "snakeeyes") && ones >= 2) bse += (Has(S, "ace") ? 2 : 5) * ones;   // 1은 6으로 (1은 사실 4와 겹치면 큰 쪽)
            if (Has(S, "fivefinger") && n == 5) cm += 1;
            if (Has(S, "allin") && cols.Count == 1 && n >= 3) cm += .5;                                   // 올인: 한 칸에 3개 이상 (관통은 Rules.cs)
            if (Has(S, "toxicblade") && front != null && front.psn > 0) cm += .5;                         // 독 오른 칼끝
            if (Has(S, "rawstone")) bse += ds.Count(d => LowDie(S, S.dice.IndexOf(d), d));                // 깎지 않은 원석: 3눈 주사위 눈 +1
            if (Has(S, "smallgiant") && Big(c.tag) && vals.Max() <= 3) cm += 2;                           // 작은 거인
            if (Has(S, "lastditch") && S.hp * 2 <= S.max) cm += .5;                                       // 배수진
            if (Has(S, "glasscannon")) cm += .5;                                                          // 유리 대포
            if (Has(S, "junkhand") && cols.All(k => !Hand(ComboAt(S, k).tag))) cm += .5;                  // 꽝 패: 어느 칸에도 족보 없음
            if (Has(S, "allshake") && S.rerolls == 0 && S.rolled > 0) flat += 4;
            if (Has(S, "gambit")) cm += Math.Min(.5, .1 * S.rolled);
            if (Has(S, "triangle")) bse += 3 * vals.Count(v => v == 3);
            if (Has(S, "lowroad") && n >= 2 && vals.Max() <= 3) cm += .5;
            if (Has(S, "highroad") && n >= 1 && vals.Min() >= 5) cm += .3;
            if (Has(S, "perfect10") && sum == 10) cm += 1;
            if (Has(S, "overcharge") && ChargeNow(S) >= MaxCharge) cm += .3;
            if (Has(S, "spellecho") && SkillTurn(S)) cm += .5;
            if (Has(S, "alarm") && front != null && front.cd == 1 && front.atk > 0) cm += .5;
            if (Has(S, "blitz") && S.turn == 1) cm += .5;
            if (Has(S, "fame")) cm += .25 * Math.Min(3, RV(S, "fame"));   // 보스마다 +0.25, 최대 +0.75 (2026-12-26)
            if (Has(S, "scars")) flat += RV(S, "scars");
            if (Has(S, "jackpot") && n >= 2 && vals.All(v => v == 6)) cm += 1;
            if (at == first)   // 첫 공격칸 = 주사위가 놓인 가장 왼쪽 공격칸
            {
            }
        }

        // ── 방어칸 밖에서 이번 턴에 얻는 방어 (BonusBlock) ──
        static int FxBlock(State S)
        {
            int b = 0; var cols = AtkCols(S);
            if (Has(S, "stepwall")) foreach (int k in cols) { var t = ComboAt(S, k).tag; if (t == "스트레이트" || t == "롱 스트레이트") b += 3; }
            if (Has(S, "quadwall")) foreach (int k in cols) { var t = ComboAt(S, k).tag; if (t == "포카드" || t == "파이브카드") b += ValsAt(S, k).Sum(); }
            if (Has(S, "spreadguard")) b += cols.Count;
            if (Has(S, "rerollguard") && S.rolled > 0) b += 1;
            if (Has(S, "spellward") && SkillTurn(S)) b += 8;
            if (Has(S, "iron") && !S.noDef && !Has(S, "oath") && S.dice.Any(d => d.at == Def && !d.rusty)) b += 3;   // 철 방패: 방어칸에 주사위를 놓은 턴 +3
            return b;
        }

        // ── 한 턴 주사위 수 가산 (턴 시작 판정) ──
        static int FxDice(State S) => (Has(S, "sparedie") && S.hp * 2 <= S.max ? 1 : 0) + (Has(S, "finaldie") && S.turn <= 1 ? 1 : 0);

        // ── 턴 시작 (StartTurn 끝): 다음 턴 값 옮기기, 리롤·방어 ──
        static void FxTurnStart(State S)
        {
            foreach (var k in NextKeys) { SetRV(S, k, RV(S, k + ">")); SetRV(S, k + ">", 0); }
            S.rerolls += RV(S, "tripleroll") + RV(S, "rollsave") + RV(S, "rerollbank") + RV(S, "encore") + RV(S, "adrenaline");
            if (Has(S, "ambush") && S.turn == 1) S.rerolls += 2;                                          // 기습
            if (Has(S, "thinice") && S.hp * 2 <= S.max) S.block += 3;                                     // 살얼음판
            if (Has(S, "openguard") && S.turn == 1) S.block += 10;
            if (Has(S, "tempered")) S.block += RV(S, "tempered#");
        }

        // ── 층 시작 (StartStage, 첫 StartTurn 전) ──
        static void FxStageStart(State S)
        {
            foreach (var k in new[] { "tempered#", "scars", "secondwind#", "stall#", "rerollbank#", "tumble#", "refund#", "fang#", "coil#", "vampF#", "exact#", "meditate#", "plumb#", "ashes#" }) SetRV(S, k, 0);
            if (Has(S, "quickcharge") && S.charge < ChargeCap(S)) S.charge++;
        }

        // ── 처치 (Hit 안, OnKill 뒤) ──
        static void FxKill(State S, int c, Mon m, int over, bool perfect, bool dice, bool solo, List<Ev> ev)
        {
            if (Has(S, "vampstaff") && dice && over > 0 && RV(S, "vamp#") < 2 && RV(S, "vampF#") < 3) { int h = Math.Min(over, Math.Min(2 - RV(S, "vamp#"), 3 - RV(S, "vampF#"))); AddRV(S, "vamp#", h); AddRV(S, "vampF#", h); Heal(S, h, false, ev); }   // 턴당 2, 층당 3 (2026-12-26 재편)
            if (Has(S, "rerollbank")) { AddRV(S, "rerollbank#", 1); if (RV(S, "rerollbank#") % 3 == 0) { AddRV(S, "rerollbank>", 1); Flash(ev, "rerollbank"); } }
            if (Has(S, "exact") && perfect && RV(S, "exact#") < 2) { AddRV(S, "exact#", 1); Heal(S, 1, false, ev); }   // 딱 맞게: 층당 2
            if (Has(S, "encore") && perfect) SetRV(S, "encore>", 1);                                      // 앙코르: 다음 턴 리롤 +1
            if (Has(S, "plague") && (m.psn > 0 || RV(S, "psnTick") > 0)) foreach (int n in new[] { c - 1, c + 1 }) { var f = Front(S, n); if (f != null && f != m) { f.psn = Math.Max(f.psn, VenomTurns); Flash(ev, "plague"); } }   // 돌림병
            if (Has(S, "ashes") && (m.burn > 0 || RV(S, "burnTick") > 0)) AddRV(S, "ashes#", 1);          // 잿더미: 해결 끝에 터진다
            if (Has(S, "fame") && MON[m.t].boss) { AddRV(S, "fame", 1); Flash(ev, "fame"); }
            if (Has(S, "firecracker") && S.fxQ != null) S.fxQ.Add(c);
        }

        // ── 플레이어 해결 끝 (전리품 주머니 앞) ──
        static void FxAfterPlayer(State S, List<Ev> ev, Power[] powers, List<int> atkCols, int k0, bool tripled, int ev0)
        {
            int defN = S.dice.Count(d => d.at == Def && !d.rusty);
            if (Has(S, "longjump")) foreach (int c in atkCols) if (powers[c].tag == "롱 스트레이트" && powers[c].val > 0) Burst(S, "longjump", c, powers[c].val, ev, new[] { c - 1, c + 1 });
            if (Has(S, "fivebell")) foreach (int c in atkCols) if ((powers[c].tag == "포카드" || powers[c].tag == "파이브카드") && powers[c].val / 2 > 0) Burst(S, "fivebell", c, powers[c].val / 2, ev, AllCols(S), true);
            if (Has(S, "quake")) { int bc = -1, bv = 0; foreach (int c in atkCols) if (Big(powers[c].tag)) { int v = ValsAt(S, c).Sum(); if (v > bv) { bv = v; bc = c; } } if (bc >= 0 && (bv + 1) / 2 > 0) Burst(S, "quake", bc, (bv + 1) / 2, ev, AllCols(S), true); }   // 지진: 눈 합의 절반 (2026-12-26)
            if (Has(S, "meteor")) { int sixes = S.dice.Count(d => d.at >= 0 && !d.rusty && d.v == 6); if (sixes >= 2) Burst(S, "meteor", -1, 5 * sixes, ev, AllCols(S), true); }
            if (S.skillOn != null)
            {
                if (Has(S, "meditate") && RV(S, "meditate#") < 1) { AddRV(S, "meditate#", 1); Heal(S, 2, false, ev); Flash(ev, "meditate"); }   // 층당 1회
            }
            if (S.fxQ != null) { for (int i = 0; i < S.fxQ.Count && i < 3; i++) Burst(S, "firecracker", S.fxQ[i], 3, ev, new[] { S.fxQ[i] - 1, S.fxQ[i] + 1 }); S.fxQ = null; }
            bool fh = atkCols.Any(c => powers[c].tag == "풀하우스") || ComboAt(S, Def).tag == "풀하우스" && defN > 0;
            if (Has(S, "firstcontact") || Has(S, "dazzle")) Delays(S, ev, ev0);
            int kills = S.kills - k0;
            if (Has(S, "refund") && S.skillOn != null && kills >= 2 && S.charge < ChargeCap(S) && RV(S, "refund#") < 2) { S.charge++; AddRV(S, "refund#", 1); Flash(ev, "refund"); ev.Add(new Ev { k = "charge" }); }
            if (Has(S, "tripleroll")) SetRV(S, "tripleroll>", tripled ? 1 : 0);
            if (Has(S, "bunker")) SetRV(S, "bunker#", defN >= 3 ? 1 : 0);
            if (Has(S, "rollsave")) SetRV(S, "rollsave>", Math.Min(2, S.rerolls));
            if (Has(S, "aftershock") && S.aoeKill) Burst(S, "aftershock", -1, 3, ev, AllCols(S), true);    // 여진: 범위 피해로 처치한 턴
            Ashes(S, ev);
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
            if (Has(S, "bunker") && RV(S, "bunker#") > 0) raw = (raw + 1) / 2;
            if (Has(S, "ironwill")) raw = Math.Min(raw, 8);
            raw = Math.Max(raw, Math.Min(m.atk, floor));
            if (raw > 0 && Has(S, "tumble")) { AddRV(S, "tumble#", 1); if (RV(S, "tumble#") % 6 == 0) { Flash(ev, "tumble"); return 0; } }
            return raw;
        }

        // ── 적 턴 끝 (불사조 앞) ──
        static void FxAfterEnemies(State S, List<Ev> ev, bool attacked, int hpLost, bool clean, int ev0)
        {
            int hits = 0; for (int i = ev0; i < ev.Count; i++) if (ev[i].k == "hit") hits++;
            if (Has(S, "tempered") && hits > 0) SetRV(S, "tempered#", Math.Min(2, RV(S, "tempered#") + hits));
            if (Has(S, "scars") && hpLost > 0) SetRV(S, "scars", Math.Min(5, RV(S, "scars") + 1));
            if (Has(S, "stall") && clean && RV(S, "stall#") == 0) { SetRV(S, "stall#", 1); for (int c = 0; c < S.cols.Count; c++) { var m = Front(S, c); if (m != null && !MON[m.t].boss) { m.cd++; ev.Add(new Ev { k = "delay", c = c, t = "stall" }); } } }
            if (Has(S, "adrenaline")) SetRV(S, "adrenaline>", hpLost > 0 ? 1 : 0);                        // 아드레날린
            Ashes(S, ev);
            Delays(S, ev, ev0);
            if (Has(S, "secondwind") && S.hp > 0 && S.hp * 3 < S.max && RV(S, "secondwind#") == 0) { SetRV(S, "secondwind#", 1); Heal(S, 8, false, ev); Flash(ev, "secondwind"); }
            SetRV(S, "shock#", 0); SetRV(S, "bunker#", 0);
        }

        // ── 층을 깼을 때 (NextStage, 다음 층으로 넘어가기 전) ──
        static void FxClear(State S)
        {
        }
    }
}
