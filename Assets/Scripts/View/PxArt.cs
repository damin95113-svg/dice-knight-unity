// 픽셀 아트 스트립(Art/px/<key>_idle.png)을 SpriteRenderer에 붙여 반복 재생. 초상·툴팁·유물 아이콘·대장장이용 (design/pixel-art.md).
using UnityEngine;

namespace DiceKnight
{
    public class PxAnim : MonoBehaviour
    {
        Sprite[] f; float fps, ph; SpriteRenderer sr;

        // 프레임을 붙인다. f가 null이면 재생을 끈다(호출한 쪽이 스프라이트를 직접 정함).
        public static void On(SpriteRenderer sr, Sprite[] f, float fps = 6)
        {
            var a = sr.GetComponent<PxAnim>();
            if (f == null) { if (a) a.enabled = false; return; }
            if (!a) a = sr.gameObject.AddComponent<PxAnim>();
            a.sr = sr; a.f = f; a.fps = fps; a.ph = Random.value * 4; a.enabled = f.Length > 1; sr.sprite = f[0];
        }
        void Update() => sr.sprite = f[(int)((Time.time + ph) * fps) % f.Length];
    }

    public static class PxArt
    {
        // 가운데 피벗 idle 프레임. key 예: "char_knight", "mon_slime", "relic_echo"
        public static Sprite[] Frames(string key, float k = 1) => string.IsNullOrEmpty(key) ? null : Gfx.Strip(key + "_idle", false, k);

        // 픽셀 그림이 있으면 붙이고 fit 유닛 안에 정수 px 배율로 맞춘 뒤 true. 없으면 재생만 끄고 false.
        public static bool Show(SpriteRenderer sr, string key, float fit, bool still = false)   // still = 0번 프레임 고정 (초상)
        {
            var f = Frames(key); PxAnim.On(sr, still && f != null ? null : f); if (f == null) return false; if (still) sr.sprite = f[0];
            var b = f[0].bounds.size; float k = fit / Mathf.Max(b.x, b.y); sr.transform.localScale = Vector3.one * (still ? k : Gfx.PxStep(k)); return true;   // 초상(still)은 칸 안에 들어가는 게 먼저 — PxStep이 올려 반올림하면 칸 밖으로 튄다
        }

        // 픽셀 아이콘 하나를 새로 만든다 (이름 "ico"). 그림이 없으면 null → 호출한 쪽이 글자 타일로.
        public static SpriteRenderer Icon(Transform p, string key, float fit, int order, Vector3 pos = default)
        {
            if (Frames(key) == null) return null;
            var sr = Gfx.Spr(p, null, Color.white, order, pos, "ico"); Show(sr, key, fit); return sr;
        }
    }
}
