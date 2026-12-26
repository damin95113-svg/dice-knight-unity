// 캐릭터 재설계 (사용자 2026-12-24, design/characters-v5.md): 도적 독·폭풍술사 스킬 폭풍·충전 방식
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class State { public bool chargeEv; }   // Perfect()가 충전했나 (Hit이 Ev charge를 붙인다)

    public static partial class Rules
    {
        public const int VenomTurns = 3, VenomDmg = 2;   // 독 바른 단검: 3턴 동안 2씩
        // 처치 3번으로 충전하는 캐릭터 (기사·사냥꾼·폭풍술사·수도사). 도적·도박사는 퍼펙트마다
        public static bool ChargeByKill(State S) => Ch(S).chargeBy != "perfect";

        // 독: 적 턴이 시작할 때 독이 남은 적마다 2 (방어도 무시). 앞줄은 유물 피해(Ev burst venom)로, 뒷줄은 체력만 깎는다 (1은 남긴다)
        static void VenomTick(State S, List<Ev> ev)
        {
            for (int c = 0; c < S.cols.Count; c++)
            {
                var col = S.cols[c];
                for (int r = col.Count - 1; r >= 1; r--) { var m = col[r]; if (m.psn <= 0) continue; m.psn--; m.hp = Math.Max(1, m.hp - VenomDmg); }
                if (col.Count == 0 || col[0].psn <= 0) continue;
                var f = col[0]; f.psn--;
                if (Held(S, c)) { f.hp = Math.Max(1, f.hp - VenomDmg); continue; }
                bool pure = S.pure; S.pure = true; SetRV(S, "psnTick", 1); Burst(S, "venom", c, VenomDmg, ev, new[] { c }); SetRV(S, "psnTick", 0); S.pure = pure;
            }
        }

        // 폭풍술사 스킬 "폭풍": 이번 턴 공격칸 피해(칸에 보인 값)의 총합 1/3이, 주사위를 놓지 않은 열의 앞 적에게 (범위 피해: 뇌운의 홀 +2·환급 대상)
        static void StormSkill(State S, Power[] powers, List<int> atkCols, List<Ev> ev)
        {
            int total = atkCols.Where(c => c >= 0 && c < powers.Length).Sum(c => Math.Max(0, powers[c].val)), v = total / 3;
            var ts = Enumerable.Range(0, S.cols.Count).Where(c => !atkCols.Contains(c) && S.cols[c].Count > 0 && !Held(S, c)).ToList();
            if (v <= 0 || ts.Count == 0) return;
            if (Has(S, "stormrod")) v += 2; if (Has(S, "stormcloud")) v += 3;
            if (Has(S, "shock")) foreach (int n in ts) SetRV(S, "shock#", RV(S, "shock#") | 1 << n);
            int kb = S.kills; ev.Add(new Ev { k = "wave", v = v }); foreach (int n in ts) Hit(S, n, v, false, ev);
            if (S.kills > kb) S.aoeKill = true;
        }
    }
}
