// 캐릭터 재설계 v5 (사용자 2026-12-24, design/characters-v5.md): 도적·도박사·사냥꾼·폭풍술사·수도사
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void CharsV5()
    {
        State S; List<Ev> ev;
        // 체력: 기사·수도사 20, 나머지 15. 리롤 모두 2
        A(R.CharOrder.All(id => R.CHARS[id].hp == (id == "knight" || id == "monk" ? 20 : 15) && R.CHARS[id].rerolls == 2), "v5 hp 20/15, rerolls 2");
        A(R.CHARS["mystic"].name == "도적" && R.CHARS["mystic"].dice == 2 && R.CHARS["mystic"].relic == "venom", "rogue replaces mystic");

        // 도적: 퍼펙트마다 충전 (최대 2), 처치로는 안 찬다, 급소 = 이번 턴 공격 ×2
        S = One(C(L("bat"))); S.ch = "mystic"; S.cols[0][0].hp = 5; S.dice = D((5, 0)); ev = R.ResolvePlayer(S); A(S.charge == 1 && S.ck == 0 && ev.Any(e => e.k == "charge"), "rogue perfect -> charge " + S.charge);
        for (int i = 0; i < 2; i++) { S.cols = new List<List<Mon>> { new List<Mon> { R.Mk("bat", 0, null) } }; S.cols[0][0].hp = 5; S.dice = D((5, 0)); R.ResolvePlayer(S); }
        A(S.charge == 2 && R.ChargeCap(S) == 2, "rogue max charge 2 " + S.charge);
        S = One(C(L("bat"), L("bat"), L("bat"))); S.ch = "mystic"; foreach (var c in S.cols) c[0].hp = 1; S.dice = D((6, 0), (6, 1), (6, 2)); R.ResolvePlayer(S); A(S.kills == 3 && S.charge == 0, "rogue: 3 overkills give no charge " + S.charge);
        S = Fat(C(L("orc"))); S.ch = "mystic"; S.charge = 1; A(R.ToggleFreeze(S), "vital arms"); S.dice = D((3, 0), (3, 0)); A(R.PowerAt(S, 0).val == JsR(6 * 1.5) * 2 || R.PowerAt(S, 0).val == JsR(6 * 3.0), "vital x2 preview " + R.PowerAt(S, 0).val);
        R.ResolvePlayer(S); A(Lost(S) == 18 && S.charge == 0, "vital pair 9 x2 = 18 " + Lost(S));

        // 독 바른 단검: 주사위로 때리면 3턴 동안 적 턴 시작마다 2 (방어도 무시), 다시 맞으면 3턴으로
        S = Fat(C(L("orc")), "venom"); S.ch = "mystic"; S.dice = D((1, 0)); R.ResolvePlayer(S); int l0 = Lost(S); A(S.cols[0][0].psn == 3, "venom applied");
        R.ResolveEnemies(S); A(Lost(S) == l0 + 2 && S.cols[0][0].psn == 2, "venom tick 1 " + Lost(S));
        for (int t = 0; t < 3; t++) { R.StartTurn(S); S.dice.ForEach(d => d.at = R.Tray); R.ResolvePlayer(S); R.ResolveEnemies(S); }
        A(Lost(S) == l0 + 6 && S.cols[0][0].psn == 0, "venom 3 ticks then stops " + Lost(S));
        S = One(C(L("bat")), "venom"); S.ch = "mystic"; S.cols[0][0].hp = 5; S.cols[0][0].psn = 1; S.cols[0][0].cd = 9; ev = R.ResolveEnemies(S); A(S.cols[0][0].hp == 3, "venom on 5 hp bat -> 3");
        S.cols[0][0].psn = 1; S.cols[0][0].hp = 2; int pf = S.perfects; R.ResolveEnemies(S); A(S.cols[0].Count == 0 && S.perfects == pf + 1 && S.charge == 1, "venom exact kill = perfect -> rogue charge");

        // 도박사: 주사위 4개, 퍼펙트가 아닌 처치는 넘친 피해만큼 자해, 퍼펙트로 충전 → 한 번 더 = 바로 리롤 +1
        S = One(C(L("bat"))); S.ch = "gambler"; S.cols[0][0].hp = 3; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.hp == 48 && S.charge == 0, "gambler overkill 2 -> self 2 " + S.hp);
        S = One(C(L("bat"))); S.ch = "gambler"; S.cols[0][0].hp = 5; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.hp == 50 && S.charge == 1, "gambler perfect: no recoil, charge");
        S.rerolls = 0; A(!R.ToggleFreeze(S) && R.UseJoker(S) && S.rerolls == 1 && S.charge == 0, "gambler skill reroll +1 now"); A(!R.UseJoker(S), "reroll skill needs charge");
        S = One(C(L("bat"))); S.ch = "knight"; S.cols[0][0].hp = 3; S.dice = D((5, 0)); R.ResolvePlayer(S); A(S.hp == 50, "no recoil for others");

        // 사냥꾼: 룬 = 마법 방어(룬 숫자), 관통 2. 맞추지 못해도 (룬 − 2)만 깎이고 룬은 남는다
        S = Fat(C(L("orc"))); S.ch = "hunter"; S.cols[0][0].rune = 5; int ar = System.Math.Max(0, R.ArmorAt(S, 0, S.cols[0][0]) - 2); S.dice = D((6, 0)); R.ResolvePlayer(S);
        A(Lost(S) == System.Math.Max(0, 6 - 3 - ar) && S.cols[0][0].rune == 5, "hunter rune pen: 6 - (5-2) " + Lost(S));
        S = Fat(C(L("orc"))); S.ch = "knight"; S.cols[0][0].rune = 5; S.dice = D((6, 0)); R.ResolvePlayer(S); A(Lost(S) == 0, "others: rune still blocks");
        S = Fat(C(L("orc"))); S.ch = "hunter"; S.cols[0][0].rune = 6; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.cols[0][0].rune == 0 && Lost(S) == System.Math.Max(0, 6 - ar), "hunter matching rune still breaks it");

        // 수도사: 회복 10 고정
        S = One(C(L("slime"))); S.ch = "monk"; S.hp = 30; A(R.HealAmt(S) == 10, "monk heal 10");
        Debug.Log("chars v5 done, fails=" + fails);
    }
}
