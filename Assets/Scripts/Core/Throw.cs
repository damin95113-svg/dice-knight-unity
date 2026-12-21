// 꾹 눌러 던지기 + 행운 (사용자 2026-12-22): 누르는 동안 게이지 g가 0→1→0 왕복, 떼는 순간의 g가 눈의 확률을 살짝 민다.
// 낮으면 낮은 눈, 높으면 높은 눈이 TiltAmp(5%p)까지 더 잘 나온다. 행운은 그 폭을 키울 뿐이라 가운데(중립)에서는 아무 효과가 없다.
// 난수는 주사위마다 하나(Die.u)만 쓰고 g는 그 값을 눈으로 바꾸는 표만 바꾼다 → 어떤 g로 던져도 뒤따르는 난수 순서는 같다.
using System;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        // TiltAmp, LuckAmp, LuckMax, GaugeSec, TapSec → balance/balance.json "throw"
        // 누른 시간(초) → 게이지. 짧은 탭은 중립(.5)이라 예전처럼 눌러도 손해가 없다
        public static double Gauge(double held) { if (held < TapSec) return .5; double t = held / GaugeSec % 2; return t <= 1 ? t : 2 - t; }

        // 면마다 가중치 1 + A·t·r. r = 나오는 눈의 크기 순위(-1 가장 낮음 ~ +1 가장 높음, 같은 눈은 같은 r, 녹슨 면은 0). A = 끝에서 밀리는 확률 × 면 수
        public static double[] FaceWeights(State S, int i, Die d, int n, double t)
        {
            var val = Enumerable.Range(0, n).Select(f => d.kind == null && Rusted(S, i, f) ? 0 : f + 1).ToArray();
            var rank = val.Distinct().OrderBy(v => v).ToList(); double a = Math.Min(.9, TiltAmp * (1 + LuckAmp * S.luck) * n);
            return val.Select(v => rank.Count < 2 ? 1 : 1 + a * t * (2.0 * rank.IndexOf(v) / (rank.Count - 1) - 1)).ToArray();
        }
        static int PickFace(State S, int i, Die d, int n, double g)
        {
            if (g == .5) return (int)Math.Floor(d.u * n);   // 중립 = 예전 식 그대로 (웹판 패리티)
            var w = FaceWeights(S, i, d, n, (g - .5) * 2); double x = d.u * w.Sum();
            for (int f = 0; f < n; f++) if ((x -= w[f]) < 0) return f;
            return n - 1;
        }

        // 턴 첫 던지기: StartTurn이 중립으로 뽑아 둔 주사위를 게이지에 맞춰 다시 읽는다 (난수는 더 안 쓴다). 저주·판돈·쌈지처럼 굴리지 않은 눈은 그대로
        public static void Retilt(State S, double g)
        {
            if (g == .5) return;
            for (int i = 0; i < S.dice.Count; i++) { var d = S.dice[i]; if (d.u < 0 || d.locked) continue; SetFace(S, i, d, g); if (d.kind == "joker") d.mark = null; }
            if (S.dice.Any(d => d.bound)) { foreach (var d in S.dice) d.bound = false; BindHighest(S); }
            foreach (var x in S.dice) if (x.shadow) x.v = ShadowVal(S);
        }
    }
}
