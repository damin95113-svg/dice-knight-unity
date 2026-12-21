// 꾹 눌러 던지기 게이지 + 행운 (사용자 2026-12-22, 2차: 가운데 시작·끝 명중 구간만 보정, Core/Throw.cs)
using System;
using System.Collections.Generic;
using System.Linq;
using DiceKnight;
using R = DiceKnight.Rules;

public static partial class RulesTest
{
    static void LuckTests()
    {
        // 게이지: 가운데에서 출발 → 오른쪽 끝 → 왼쪽 끝 → … (끝에서 끝 GaugeSec)
        bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;
        A(R.Gauge(0) == .5 && Near(R.Gauge(R.GaugeSec * .25), .75) && Near(R.Gauge(R.GaugeSec * .5), 1) && Near(R.Gauge(R.GaugeSec), .5) && Near(R.Gauge(R.GaugeSec * 1.5), 0) && Near(R.Gauge(R.GaugeSec * 2), .5), "gauge starts mid, mid-1-0-mid");
        // 끝 명중 구간: 끝에서 HitZone 이내만, 바로 밖은 보정 없음
        A(R.Tilt(.5) == 0 && R.Tilt(1) == 1 && R.Tilt(1 - R.HitZone) == 1 && R.Tilt(1 - R.HitZone - 1e-6) == 0 && R.Tilt(0) == -1 && R.Tilt(R.HitZone) == -1 && R.Tilt(R.HitZone + 1e-6) == 0, "hit zone edges");

        // 확률: 3~6면, 끝에서 최고(최저) 눈 +5%p, 행운 1이면 +7.5%p. 행운이 아무리 커도 음수 없음, 중립은 행운과 무관하게 균등
        foreach (int n in new[] { 3, 4, 5, 6 })
        {
            var S = R.NewGame(7, new Loadout { faces = new[] { n, n, n }, ch = "knight" }); var d = new Die();
            double P(double t, int f) { var w = R.FaceWeights(S, 0, d, n, t); return w[f] / w.Sum(); }
            foreach (int L in new[] { 0, 1 })
            {
                S.luck = L; double up = R.TiltAmp * (1 + R.LuckAmp * L);
                A(Math.Abs(P(1, n - 1) - 1.0 / n - up) < 1e-9 && Math.Abs(P(-1, 0) - 1.0 / n - up) < 1e-9 && Math.Abs(P(0, 0) - 1.0 / n) < 1e-9, $"tilt +{up} on d{n} luck {L}: {P(1, n - 1)}");
            }
            for (S.luck = 0; S.luck <= 40; S.luck++) foreach (var t in new[] { -1.0, -.4, .4, 1.0 }) A(R.FaceWeights(S, 0, d, n, t).All(w => w >= 0), "weight >= 0 d" + n + " luck " + S.luck);
        }

        // 실제로 굴린 빈도 (같은 시드, 6만 번) + 어떤 g로 굴려도 난수 순서는 같다
        const int N = 60000; double[] Freq(double g, int luck)
        {
            var S = R.NewGame(11, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); S.luck = luck; var c = new double[7]; var d = new Die();
            for (int k = 0; k < N; k++) { R.RollDie(S, 0, d, g); c[d.v] += 1.0 / N; } c[0] = S.seed; return c;
        }
        var lo = Freq(0, 0); var mid = Freq(.5, 0); var hi = Freq(1 - R.HitZone / 2, 0); var hi1 = Freq(1, 1);
        foreach (var g in new[] { .2, .7, .9, R.HitZone + 1e-6, 1 - R.HitZone - 1e-6 }) A(Freq(g, 0).SequenceEqual(mid) && Freq(g, 4).SequenceEqual(mid), "no tilt outside hit zone g=" + g);
        A(Math.Abs(hi[6] - mid[6] - .05) < .01 && hi[1] < mid[1] - .03, $"g=1 raises 6: {mid[6]:0.000} -> {hi[6]:0.000}");
        A(Math.Abs(lo[1] - mid[1] - .05) < .01 && lo[6] < mid[6] - .03, $"g=0 raises 1: {mid[1]:0.000} -> {lo[1]:0.000}");
        A(Math.Abs(hi1[6] - mid[6] - .075) < .01, $"luck 1 widens: {hi1[6]:0.000}");
        A(Freq(.5, 3).SequenceEqual(mid), "neutral ignores luck"); A(lo[0] == mid[0] && hi[0] == mid[0], "same rng use for any g");

        // 첫 던지기(Retilt)와 리롤: 같은 시드면 눈이 g를 따라 단조, 중립은 그대로, 특수 주사위는 제 범위 안
        int up6 = 0, dn = 0;
        for (int sd = 1; sd <= 300; sd++)
        {
            State At(double g) { var s = R.NewGame(sd, new Loadout { faces = new[] { 3, 5, 6 }, ch = "knight" }); s.relics.AddRange(new[] { "tiny", "bigdie", "shadow" }); R.StartTurn(s); R.Retilt(s, g); return s; }
            var a = At(0); var b = At(.5); var c = At(1);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < b.dice.Count; i++) { var k = b.dice[i].kind; A(a.dice[i].v <= b.dice[i].v && b.dice[i].v <= c.dice[i].v, "monotone in g"); if (c.dice[i].v > b.dice[i].v) up6++; if (a.dice[i].v < b.dice[i].v) dn++; foreach (var s in new[] { a, c }) { int v = s.dice[i].v; A(k == "low" ? v <= 3 : k == "high" ? v >= 4 && v <= 6 : i >= 3 || v <= s.faces[i], "die range"); } }
                foreach (var s in new[] { a, b, c }) A(s.dice.Last().shadow && s.dice.Last().v == s.dice.Take(s.dice.Count - 1).Min(d => d.v), "shadow follows retilt");
                R.Reroll(a, 0); R.Reroll(b); R.Reroll(c, 1); A(a.seed == b.seed && b.seed == c.seed, "reroll same rng use");
                if (pass == 0) { var m = At(.7); A(m.dice.Select(d => d.v).SequenceEqual(At(.5).dice.Select(d => d.v)), "retilt mid-zone = plain roll"); }
            }
        }
        A(up6 > 0 && dn > 0, "tilt changes some dice " + up6 + "/" + dn);

        // 굴리지 않은 눈은 그대로: 저주·판돈. 잠금은 새 눈에서 가장 높은 주사위로 다시
        for (int sd = 1; sd <= 100; sd++)
        {
            var S = R.NewGame(sd, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); S.curse = 1; S.stash = new List<int> { 5 }; S.bind = true; R.StartTurn(S); R.Retilt(S, 0);
            A(S.dice[0].curse && S.dice[0].v == 1 && S.dice[1].v == 5 && S.dice[1].locked, "curse/stash keep faces");
            var hb = S.dice.Where(d => !d.curse).OrderByDescending(d => d.v).First(); A(S.dice.Count(d => d.bound) == 1 && hb.bound, "bind rechecked after retilt");
        }

        // 녹슨 면은 0이라 높게 노리면 덜 나온다
        { var S = R.NewGame(3, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); S.rust = new[] { 1 << 5, 0, 0 }; var w = R.FaceWeights(S, 0, new Die(), 6, 1); A(w[5] == w.Min() && w[4] == w.Max(), "rusted face ranks lowest"); }
        { var S = R.NewGame(3, R.RunLoadout("knight")); S.luck = 2; A(R.Clone(S).luck == 2, "clone keeps luck"); }

        // 리롤 개수 회귀 (사용자 2026-12-22 "리롤이 3개가 됨"): 캐릭터 표 값 그대로, 첫 던지기(Retilt)는 리롤을 쓰지도 주지도 않는다, 딱 그만큼만 다시 굴린다
        A(R.CHARS["knight"].rerolls == 2, "knight base rerolls 2");
        foreach (var ch in R.CHARS.Keys) foreach (var g in new[] { 0, .5, 1 })
            {
                var S = R.NewGame(5, R.RunLoadout(ch)); R.StartTurn(S); int n = R.CHARS[ch].rerolls;
                A(S.rerolls == n, ch + " turn rerolls " + S.rerolls + " != " + n); R.Retilt(S, g); A(S.rerolls == n, ch + " retilt keeps rerolls");
                int ok = 0; while (R.Reroll(S, g) != null && ok < 10) ok++; A(ok == n, ch + " rerolls usable " + ok + " != " + n);
            }
    }
}
