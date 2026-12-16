// 트윈·연출 타이밍 공용 도구. 모든 연출 코드는 이걸로 움직인다 (코루틴 기반, 히트스톱 없음).
// 사용 예: yield return Tw.Move(tr, to, .25f, Ease.OutBack);  StartCoroutine(Tw.Punch(tr, .15f, .2f));
using System;
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float InQuad(float t) => t * t;
        public static float OutQuad(float t) => 1 - (1 - t) * (1 - t);
        public static float InOutQuad(float t) => t < .5f ? 2 * t * t : 1 - Mathf.Pow(-2 * t + 2, 2) / 2;
        public static float OutCubic(float t) => 1 - Mathf.Pow(1 - t, 3);
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < .5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutQuint(float t) => 1 - Mathf.Pow(1 - t, 5);
        public static float InBack(float t) { const float c = 1.70158f; return (c + 1) * t * t * t - c * t * t; }
        public static float OutBack(float t) { const float c = 1.70158f; return 1 + (c + 1) * Mathf.Pow(t - 1, 3) + c * Mathf.Pow(t - 1, 2); }
        public static float OutElastic(float t) => t <= 0 ? 0 : t >= 1 ? 1 : Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - .75f) * (2 * Mathf.PI / 3)) + 1;
        public static float OutBounce(float t)
        {
            const float n = 7.5625f, d = 2.75f;
            if (t < 1 / d) return n * t * t; if (t < 2 / d) return n * (t -= 1.5f / d) * t + .75f;
            if (t < 2.5 / d) return n * (t -= 2.25f / d) * t + .9375f; return n * (t -= 2.625f / d) * t + .984375f;
        }
    }

    public static class Tw
    {
        // 기본 진행기: dur 동안 f(eased t) 호출. 대상이 파괴되면 조용히 끝난다.
        public static IEnumerator Run(float dur, Func<float, float> ease, Action<float> f, UnityEngine.Object owner = null)
        {
            ease = ease ?? Ease.Linear;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (owner is object && owner == null) yield break;
                f(ease(Mathf.Clamp01(t / dur))); yield return null;
            }
            if (owner is object && owner == null) yield break;
            f(1);
        }
        public static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }

        public static IEnumerator Move(Transform tr, Vector3 to, float dur, Func<float, float> e = null)
        { var a = tr.localPosition; return Run(dur, e ?? Ease.OutCubic, k => tr.localPosition = Vector3.LerpUnclamped(a, to, k), tr); }
        public static IEnumerator Scale(Transform tr, Vector3 to, float dur, Func<float, float> e = null)
        { var a = tr.localScale; return Run(dur, e ?? Ease.OutCubic, k => tr.localScale = Vector3.LerpUnclamped(a, to, k), tr); }
        public static IEnumerator Rotate(Transform tr, float toZ, float dur, Func<float, float> e = null)
        { float a = tr.localEulerAngles.z; if (a > 180) a -= 360; return Run(dur, e ?? Ease.OutCubic, k => tr.localEulerAngles = new Vector3(0, 0, Mathf.LerpUnclamped(a, toZ, k)), tr); }
        public static IEnumerator Fade(SpriteRenderer sr, float toA, float dur, Func<float, float> e = null)
        { float a = sr.color.a; return Run(dur, e ?? Ease.Linear, k => { var c = sr.color; c.a = Mathf.Lerp(a, toA, k); sr.color = c; }, sr); }
        public static IEnumerator Fade(TextMesh tm, float toA, float dur, Func<float, float> e = null)
        { float a = tm.color.a; return Run(dur, e ?? Ease.Linear, k => { var c = tm.color; c.a = Mathf.Lerp(a, toA, k); tm.color = c; }, tm); }
        public static IEnumerator Tint(SpriteRenderer sr, Color to, float dur, Func<float, float> e = null)
        { var a = sr.color; return Run(dur, e ?? Ease.Linear, k => sr.color = Color.LerpUnclamped(a, to, k), sr); }

        // 펀치: 스케일을 순간 키웠다가 탄성 있게 원래대로
        public static IEnumerator Punch(Transform tr, float amount, float dur)
        { var b = tr.localScale; return Run(dur, null, k => tr.localScale = b * (1 + amount * Mathf.Sin(k * Mathf.PI) * (1 - k)), tr); }
        // 스쿼시: 착지할 때 가로로 퍼지고 세로로 눌림 (부피 보존)
        public static IEnumerator Squash(Transform tr, float amount, float dur)
        {
            var b = tr.localScale;
            return Run(dur, null, k => { float s = amount * Mathf.Sin(k * Mathf.PI * 2) * (1 - k); tr.localScale = new Vector3(b.x * (1 + s), b.y * (1 - s), b.z); }, tr);
        }
        // 흔들기: 위치 기준 감쇠 진동 (적 피격, 방어 충돌)
        public static IEnumerator Shake(Transform tr, float amp, float dur, float freq = 38)
        {
            var b = tr.localPosition;
            return Run(dur, null, k => tr.localPosition = b + new Vector3(Mathf.Sin(k * dur * freq * 6.283f) * amp * (1 - k), 0, 0), tr);
        }

        // 여러 연출을 동시에 돌리고 모두 끝날 때까지 기다린다
        public static IEnumerator All(MonoBehaviour host, params IEnumerator[] its)
        {
            int left = its.Length;
            foreach (var it in its) host.StartCoroutine(Track(it, () => left--));
            while (left > 0) yield return null;
        }
        static IEnumerator Track(IEnumerator it, Action done) { yield return it; done(); }
    }
}
