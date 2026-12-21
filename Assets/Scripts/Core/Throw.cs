// 꾹 눌러 던지기 + 행운 (사용자 2026-12-22, 2차): 누르는 동안 게이지 g가 가운데(.5)에서 출발해 1→0→1 왕복(삼각파), 떼는 순간의 g로 던진다.
// 끝 명중 구간(끝에서 HitZone 이내)일 때만 보정: 오른쪽 끝 = 가장 높은 눈, 왼쪽 끝 = 가장 낮은 눈이 TiltAmp(5%p) 더 잘 나온다. 그 밖은 기본 분포 그대로.
// 행운은 그 폭만 키운다. 난수는 주사위마다 하나(Die.u)만 쓰고 g는 그 값을 눈으로 바꾸는 표만 바꾼다 → 어떤 g로 던져도 뒤따르는 난수 순서는 같다.
using System;
using System.Linq;

namespace DiceKnight
{
    public static partial class Rules
    {
        // TiltAmp, LuckAmp, LuckMax, GaugeSec, HitZone → balance/balance.json "throw"
        // 누른 시간(초) → 게이지. 가운데에서 시작해 GaugeSec/2 뒤 오른쪽 끝, 1.5·GaugeSec 뒤 왼쪽 끝 (끝에서 끝 편도 GaugeSec)
        public static double Gauge(double held) { double t = (held / GaugeSec + .5) % 2; return t <= 1 ? t : 2 - t; }
        // 게이지 → 보정 방향: +1 오른쪽 끝 명중, -1 왼쪽 끝 명중, 0 보정 없음
        public static int Tilt(double g) => g >= 1 - HitZone ? 1 : g <= HitZone ? -1 : 0;

        // 면마다 가중치 1 + A·t·r. r = 나오는 눈의 크기 순위(-1 가장 낮음 ~ +1 가장 높음, 같은 눈은 같은 r, 녹슨 면은 0). A = 끝에서 밀리는 확률 × 면 수
        public static double[] FaceWeights(State S, int i, Die d, int n, double t)
        {
            var val = Enumerable.Range(0, n).Select(f => d.kind == null && Rusted(S, i, f) ? 0 : f + 1).ToArray();
            var rank = val.Distinct().OrderBy(v => v).ToList(); double a = Math.Min(.9, TiltAmp * (1 + LuckAmp * S.luck) * n);
            return val.Select(v => rank.Count < 2 ? 1 : 1 + a * t * (2.0 * rank.IndexOf(v) / (rank.Count - 1) - 1)).ToArray();
        }
        static int PickFace(State S, int i, Die d, int n, double g)
        {
            int t = Tilt(g); if (t == 0) return (int)Math.Floor(d.u * n);   // 보정 없음 = 예전 식 그대로 (웹판 패리티)
            var w = FaceWeights(S, i, d, n, t); double x = d.u * w.Sum();
            for (int f = 0; f < n; f++) if ((x -= w[f]) < 0) return f;
            return n - 1;
        }

        // 턴 첫 던지기: StartTurn이 중립으로 뽑아 둔 주사위를 게이지에 맞춰 다시 읽는다 (난수는 더 안 쓴다). 저주·판돈·쌈지처럼 굴리지 않은 눈은 그대로
        public static void Retilt(State S, double g)
        {
            if (Tilt(g) == 0) return;
            for (int i = 0; i < S.dice.Count; i++) { var d = S.dice[i]; if (d.u < 0 || d.locked) continue; SetFace(S, i, d, g); if (d.kind == "joker") d.mark = null; }
            if (S.dice.Any(d => d.bound)) { foreach (var d in S.dice) d.bound = false; BindHighest(S); }
            foreach (var x in S.dice) if (x.shadow) x.v = ShadowVal(S);
        }
    }
}
