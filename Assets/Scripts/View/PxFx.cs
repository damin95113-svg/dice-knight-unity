using UnityEngine;

namespace DiceKnight
{
    // 한 번 재생하고 사라지는 픽셀 이펙트. key = "fx_hit" 등 (Resources/Art/px/<key>_idle.png). 흰색 위주 스트립은 tint 로 물들인다.
    public static class PxFx
    {
        public static void Play(Transform parent, string key, Vector3 worldPos, float sizeUnits, Color tint, int order, float fps = 18)
        {
            var fr = Gfx.Strip(key + "_idle", false, 1); if (fr == null || fr.Length == 0) return;
            var sr = Gfx.Spr(parent, fr[0], tint, order, worldPos, key);
            sr.transform.position = worldPos; sr.transform.localScale = Vector3.one * Gfx.PxStep(sizeUnits / fr[0].bounds.size.x);
            sr.gameObject.AddComponent<Runner>().Init(sr, fr, fps);
        }

        class Runner : MonoBehaviour
        {
            SpriteRenderer sr; Sprite[] fr; float fps, t;
            public void Init(SpriteRenderer s, Sprite[] f, float r) { sr = s; fr = f; fps = r; }
            void Update()
            {
                t += Time.unscaledDeltaTime; int i = (int)(t * fps);
                if (i >= fr.Length) Destroy(gameObject); else sr.sprite = fr[i];
            }
        }
    }
}
