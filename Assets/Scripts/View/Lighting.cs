// 사건 조명 (그래픽 업그레이드 2026-12-22, design/gfx-upgrade-plan.md P1·P2): 타격·퍼펙트·보스·컷신 순간에만 켜졌다 꺼지는 빛.
// Pulse 한 번 = 바닥·벽에 가산 빛 웅덩이 + 전역 광원 슬롯 (DK/SpriteLit 몬스터 몸이 그쪽 윤곽에 림을 받는다).
// 평상시엔 슬롯이 모두 0이라 화면은 그대로다 (상시 밝기 규칙). 슬롯 4개, 5번째는 가장 약한 슬롯을 덮는다. 매 프레임 할당 없음.
using UnityEngine;

namespace DiceKnight
{
    public class Lighting : MonoBehaviour
    {
        const int N = 4;
        static Lighting I;
        static readonly int PosId = Shader.PropertyToID("_DkLPos"), ColId = Shader.PropertyToID("_DkLCol");
        readonly Vector4[] pos = new Vector4[N], col = new Vector4[N];
        readonly Vector3[] at = new Vector3[N]; readonly Color[] c = new Color[N];
        readonly float[] age = new float[N], dur = new float[N], rad = new float[N], pow = new float[N], rise = new float[N], hgt = new float[N];
        readonly bool[] uns = new bool[N], pooled = new bool[N];
        readonly SpriteRenderer[] pool = new SpriteRenderer[N];
        static Material litMat;
        public static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nolight") >= 0;   // QA 전후 비교: 사건 조명 전부 끔

        // 몬스터 몸·컷신 인물용 머티리얼 (셰이더가 없으면 null → 호출하는 쪽은 Sprites/Default 그대로)
        public static Material LitMat { get { if (!litMat && !Off) { var sh = Resources.Load<Shader>("Shaders/SpriteLit"); if (sh) litMat = new Material(sh); } return litMat; } }

        static Lighting Get()
        {
            if (I) return I;
            I = new GameObject("Lighting").AddComponent<Lighting>();
            for (int i = 0; i < N; i++) { I.pool[i] = Gfx.GlowSpr(I.transform, Color.clear, 1, 8); I.pool[i].enabled = false; I.dur[i] = 1; I.age[i] = 1; }
            Shader.SetGlobalVectorArray(PosId, I.pos); Shader.SetGlobalVectorArray(ColId, I.col);   // 배열 길이는 첫 설정에서 굳는다 → 항상 N 전체
            return I;
        }

        // p 월드 위치, radius 빛이 닿는 거리(u), power 세기(1 ≈ 또렷한 림), dur 초, rise 켜지는 데 쓰는 비율(0~1, 나머지는 꺼짐)
        // height = 광원 높이(u): 낮으면 윤곽 림, 높으면 정면 채움. order = 웅덩이 정렬(컷신은 위로), pool=false면 림만
        public static void Pulse(Vector3 p, Color col, float radius, float power, float dur, float rise = .08f, bool unscaled = false, float height = .35f, bool pool = true, int order = 8)
        {
            if (Off) return;
            var L = Get(); int k = 0; float best = float.MaxValue;
            for (int i = 0; i < N; i++) { float e = L.Env(i) * L.pow[i]; if (e < best) { best = e; k = i; } }
            L.at[k] = p; L.c[k] = col; L.rad[k] = radius; L.pow[k] = power; L.dur[k] = Mathf.Max(.01f, dur); L.age[k] = 0; L.rise[k] = Mathf.Clamp(rise, .01f, .99f); L.uns[k] = unscaled; L.hgt[k] = height; L.pooled[k] = pool;
            var s = L.pool[k]; s.sortingOrder = order; s.transform.position = new Vector3(p.x, p.y, p.z + .2f); s.transform.localScale = Vector3.one * radius * 2.2f;
        }
        // 모두 끄기 (장면 전환)
        public static void Clear() { if (!I) return; for (int i = 0; i < N; i++) I.age[i] = I.dur[i]; }

        float Env(int i) { float k = age[i] / dur[i]; if (k >= 1) return 0; float r = rise[i]; if (k < r) return k / r; float f = 1 - (k - r) / (1 - r); return f * f; }

        void LateUpdate()
        {
            for (int i = 0; i < N; i++)
            {
                if (age[i] < dur[i]) age[i] += uns[i] ? Time.unscaledDeltaTime : Time.deltaTime;
                float e = Env(i) * pow[i];
                pos[i] = new Vector4(at[i].x, at[i].y, hgt[i], Mathf.Max(.01f, rad[i]));
                col[i] = new Vector4(c[i].r * e, c[i].g * e, c[i].b * e, 0);
                var s = pool[i]; s.enabled = pooled[i] && e > .002f;
                if (s.enabled) s.color = new Color(c[i].r, c[i].g, c[i].b, Mathf.Min(.3f, .26f * e));   // 웅덩이는 ≤.3 (가산이 겹치면 배경이 떠 보인다)
            }
            Shader.SetGlobalVectorArray(PosId, pos); Shader.SetGlobalVectorArray(ColId, col);
        }
    }
}
