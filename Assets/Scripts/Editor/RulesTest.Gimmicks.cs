// 기믹 라이브러리 (Core/Gimmicks.cs) + 배치 규칙 표 (Core/Placement.cs), 2026-12-22
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using UnityEngine;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static readonly HashSet<string> GimLib = new HashSet<string> { "moss", "beetle", "vampbat", "drummer", "berserker", "revenant", "specter", "egg", "spider", "rift", "twin" };

    static void GimTests()
    {
        int f0 = fails;
        foreach (var t in GimLib) A(R.MON.ContainsKey(t), "gim mob " + t);
        // 재생: 안 맞은 적 턴 끝에 +3, 맞은 턴에는 없음
        { var S = One(C(L("moss"))); var m = S.cols[0][0]; m.hp -= 5; m.cd = 9; R.ResolveEnemies(S); A(m.hp == m.max - 2, "moss regen 3 " + m.hp + "/" + m.max);
          S.dice = D((1, 0)); R.ResolvePlayer(S); int h = m.hp; m.cd = 9; R.ResolveEnemies(S); A(m.hp == h, "moss no regen when hit"); }
        // 단단한 껍질: 6 미만은 튕김, 6 이상은 들어감, 남은 체력과 같은 피해는 통과
        { var S = One(C(L("beetle"))); var m = S.cols[0][0]; m.armor = 0; int h = m.hp; S.dice = D((5, 0)); R.ResolvePlayer(S); A(m.hp == h, "beetle bounces 5");
          S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == h - 6, "beetle takes 6"); m.hp = 4; S.dice = D((4, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 0, "beetle perfect 4 passes"); }
        // 흡혈: 깎은 체력만큼 회복, 방어로 막으면 없음
        { var S = One(C(L("vampbat"))); var m = S.cols[0][0]; m.hp = 3; m.cd = 1; S.block = 0; R.ResolveEnemies(S); A(m.hp == System.Math.Min(m.max, 3 + m.atk), "vampbat leech " + m.hp);
          m.hp = 3; m.cd = 1; S.block = 99; R.ResolveEnemies(S); A(m.hp == 3, "vampbat no leech through block"); }
        // 북소리: 행동하면 다른 앞줄 공격 +2, 적마다 2번까지. 뒷줄에서도 친다
        { var S = One(C(L("goblin", "drummer"), L("slime"))); var g = S.cols[0][0]; var sl = S.cols[1][0]; int a0 = sl.atk, g0 = g.atk; var d = S.cols[0][1];
          for (int k = 0; k < 3; k++) { d.cd = 1; g.cd = 9; sl.cd = 9; S.block = 99; R.ResolveEnemies(S); }
          A(sl.atk == a0 + 4 && g.atk == g0 + 4, "drum +2 twice max " + sl.atk + " " + g.atk); }
        // 분노: 절반 이하가 되면 공격 ×1.5, 대기 1
        { var S = One(C(L("berserker"))); var m = S.cols[0][0]; m.cd = 4; m.armor = 0; int a = m.atk; m.hp = m.max / 2 + 7; S.dice = D((6, 0)); R.ResolvePlayer(S);
          A(m.atk == a && m.cd == 4, "berserker calm above half " + m.hp + "/" + m.max); S.dice = D((6, 0)); R.ResolvePlayer(S);
          A(m.hp * 2 <= m.max && m.atk == R.JsRound(a * 1.5) && m.cd == 1, "berserker enrage " + m.hp + "/" + m.max + " atk " + m.atk); }
        // 불사: 처음 쓰러지면 절반으로, 퍼펙트면 못 일어선다
        { var S = One(C(L("revenant"))); var m = S.cols[0][0]; m.armor = 0; m.hp = 3; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 1 && m.hp == m.max / 2, "revenant rises " + m.hp);
          m.hp = 3; S.dice = D((6, 0)); R.ResolvePlayer(S); A(S.cols[0].Count == 0, "revenant rises once");
          var P = One(C(L("revenant"))); var p = P.cols[0][0]; p.armor = 0; p.hp = 5; P.dice = D((5, 0)); R.ResolvePlayer(P); A(P.cols[0].Count == 0, "revenant perfect stays down"); }
        // 무형: 대기 2 이상이면 무효, 대기 1이면 맞는다
        { var S = One(C(L("specter"))); var m = S.cols[0][0]; m.cd = 2; int h = m.hp; S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp == h, "specter phased");
          m.cd = 1; S.dice = D((6, 0)); R.ResolvePlayer(S); A(m.hp < h, "specter solid at cd 1"); }
        // 부화: 차례가 오면 그 자리에서 독거미로, 공격하지 않는다
        { var S = One(C(L("egg", "slime"))); S.cols[0][0].cd = 1; int hp = S.hp; S.block = 0; R.ResolveEnemies(S); A(S.cols[0][0].t == "spider" && S.cols[0].Count == 2 && S.hp == hp, "egg hatches in place"); }
        // 차원 균열: 살아 있으면 증원 간격 절반
        { var S = One(C(L("rift"), L())); S.reinfEvery = 4; A(R.ReinfEveryNow(S) == 2, "rift halves waves"); S.cols[0].Clear(); A(R.ReinfEveryNow(S) == 4, "no rift normal waves"); }
        // 쌍둥이: 한쪽만 잡으면 적 턴 끝에 절반으로 다시, 둘 다 같은 턴에 잡으면 끝
        { var S = One(C(L("twin"), L("twin"), L())); foreach (var col in S.cols) foreach (var m in col) { m.cd = 9; m.armor = 0; } S.cols[0][0].hp = 2; S.dice = D((2, 0)); R.ResolvePlayer(S); S.block = 99; R.ResolveEnemies(S);
          A(S.cols.Sum(c => c.Count(m => m.t == "twin")) == 2, "twin revives");
          foreach (var col in S.cols) foreach (var m in col) { m.hp = 2; m.cd = 9; } var cs = Enumerable.Range(0, 3).Where(c => S.cols[c].Count > 0).ToList(); S.dice = D((2, cs[0]), (2, cs[1])); R.ResolvePlayer(S); R.ResolveEnemies(S);
          A(S.cols.Sum(c => c.Count(m => m.t == "twin")) == 0, "twins both down stay down"); }

        // 배치 표: 예전 하드코딩 규칙이 표로 옮겨졌다
        A(R.Place("orc").colMax == 1 && R.Place("bomb").noStack && R.Place("warlock").alone && R.Place("witch").group == "dark", "legacy rules in table");
        A(Enumerable.Range(0, 6).Select(R.DarkCount).SequenceEqual(new[] { 0, 0, 1, 1, 2, 0 }), "dark inject 0,0,1,1,2,0");
        // 판 위 상한·쌍 배치: 모든 층 생성에서
        int apart = 0, pairsN = 0;
        for (int seed = 1; seed <= 60; seed++) for (int st = 0; st < R.STAGES.Length; st++)
        {
            var S = R.NewGame(seed); S.stage = st; R.StartStage(S);
            foreach (var p in R.PLACE.Where(x => x.Value.boardMax > 0))
            {
                int n = p.Value.group == null ? S.cols.Sum(c => c.Count(m => m.t == p.Key)) : S.cols.Sum(c => c.Count(m => R.Place(m.t).group == p.Value.group));
                A(n <= p.Value.boardMax, $"boardMax {p.Key} {seed}/{st} {n}");
            }
            var tw = Enumerable.Range(0, S.cols.Count).Where(c => S.cols[c].Any(m => m.t == "twin")).ToList();
            if (tw.Count == 2 && S.form == null) { pairsN++; if (System.Math.Abs(tw[0] - tw[1]) != 1) apart++; }
        }
        A(apart * 5 <= pairsN,   /* 쌍둥이는 지금 풀에 없고 기믹 배치(14층 "사슬과 화약")로만 선다: 짠 배치는 여기서 세지 않는다 */ $"twins mostly adjacent {pairsN - apart}/{pairsN}");
        // 선호 열: 가장자리
        { var S = One(C(L(), L(), L(), L(), L())); int c = R.SlotFor(S, "rift", false); A(c == 0 || c == 4, "rift edge lane " + c); }
        Debug.Log("gimmick tests " + (fails == f0 ? "ok" : "FAIL " + (fails - f0)));
    }
}
