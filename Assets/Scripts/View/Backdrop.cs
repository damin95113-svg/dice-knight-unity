// 던전 배경 (art-bible: Abyss + 상단 광원 #33244F, 은은한 벽돌·횃불, 비네트, 느린 티끌). 주사위가 가장 밝아야 하므로 전부 낮은 대비.
using UnityEngine;

namespace DiceKnight
{
    public class Backdrop : MonoBehaviour
    {
        SpriteRenderer[] torch, torchGlow, dust; float[] dph; Vector3[] dbase;
        SpriteRenderer top, wall; static Backdrop I; float rustK, rustTo;
        static readonly Color TopN = Gfx.Hex(0x33244f), TopR = Gfx.Hex(0x4a2418), WallN = new Color(1, 1, 1, .5f), WallR = new Color(1f, .62f, .45f, .55f);
        // 녹슨 탑 (불씨 단계): 광원·벽돌은 녹빛, 횃불은 푸른 녹(파티나), 티끌은 쇳가루
        public static void Retint(bool rusted) { if (I != null) I.rustTo = rusted ? 1 : 0; }

        public static void Build(Transform world)
        {
            var root = Gfx.Go("Backdrop", world, new Vector3(0, 0, Layout.ZBack)); var bd = root.AddComponent<Backdrop>(); I = bd;
            // 상단 광원: 화면 위 중앙, 반경 9u (지름 18)
            var top = bd.top = Gfx.Spr(root.transform, Gfx.Glow(), Gfx.Hex(0x33244f), -100, new Vector3(0, 5.4f, 0), "topLight"); top.transform.localScale = new Vector3(18, 18, 1);
            // 벽돌 (한 장짜리 절차 텍스처)
            var wall = bd.wall = Gfx.Spr(root.transform, BrickSprite(), new Color(1, 1, 1, .5f), -99, Vector3.zero, "wall");
            // 기둥·아치 그림자
            for (int i = -1; i <= 1; i += 2) { var pil = Gfx.Panel(root.transform, new Vector2(.7f, 11f), Gfx.Hex(0x100c1a, .55f), -98, new Vector3(i * 5.0f, 0, 0), 6, "pillar"); var cap = Gfx.Panel(root.transform, new Vector2(1.0f, .3f), Gfx.Hex(0x1b1529, .6f), -97, new Vector3(i * 5.0f, 3.3f, 0), 4, "cap"); }
            // 횃불 두 개
            bd.torch = new SpriteRenderer[2]; bd.torchGlow = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -4.9f : 4.9f; var g = Gfx.Go("torch", root.transform, new Vector3(x, 2.9f, 0)).transform;
                Gfx.Panel(g, new Vector2(.12f, .5f), Gfx.Hex(0x2a2038), -96, new Vector3(0, -.25f, 0), 3); Gfx.Panel(g, new Vector2(.34f, .1f), Gfx.Hex(0x3a2f4f), -96, new Vector3(0, 0, 0), 3);
                bd.torchGlow[i] = Gfx.GlowSpr(g, Pal.Ember, 3.2f, -95, new Vector3(0, .35f, 0)); bd.torch[i] = Gfx.GlowSpr(g, Pal.Ember, .38f, -94, new Vector3(0, .25f, 0));
            }
            // 티끌
            bd.dust = new SpriteRenderer[14]; bd.dph = new float[14]; bd.dbase = new Vector3[14];
            for (int i = 0; i < 14; i++) { var d = Gfx.Spr(root.transform, Gfx.Disc(), new Color(.75f, .7f, .95f, .22f), -93, Vector3.zero, "dust"); d.transform.localScale = Vector3.one * Random.Range(.04f, .09f); bd.dust[i] = d; bd.dph[i] = Random.value * 60; bd.dbase[i] = new Vector3(Random.Range(-9f, 9f), Random.Range(-5f, 5f), 0); }
            // 비네트
            var vg = Gfx.Spr(root.transform, VignetteSprite(), Color.white, -50, Vector3.zero, "vignette"); vg.transform.localScale = new Vector3(19.2f, 10.8f, 1);
        }

        void Update()
        {
            float t = Time.time;
            if (rustK != rustTo) { rustK = Mathf.MoveTowards(rustK, rustTo, Time.unscaledDeltaTime * 1.5f); top.color = Color.Lerp(TopN, TopR, rustK); wall.color = Color.Lerp(WallN, WallR, rustK); }
            Color tc = Color.Lerp(new Color(1, .8f, .5f), new Color(.55f, 1f, .78f), rustK), dc = Color.Lerp(new Color(.75f, .7f, .95f), new Color(.95f, .55f, .35f), rustK);
            for (int i = 0; i < 2; i++)
            {
                float f = .8f + .2f * Mathf.PerlinNoise(t * 6 + i * 10, 0) + .08f * Mathf.Sin(t * 13 + i * 2);
                torchGlow[i].color = new Color(1, 1, 1, .1f * f); torch[i].color = new Color(tc.r, tc.g, tc.b, .55f * f); torch[i].transform.localScale = new Vector3(.3f, .38f * f, 1);
            }
            for (int i = 0; i < dust.Length; i++)
            {
                float tt = t * .15f + dph[i]; float y = Mathf.Repeat(dbase[i].y + 5f + t * .12f * (.6f + (i % 3) * .3f), 10f) - 5f;
                dust[i].transform.localPosition = new Vector3(dbase[i].x + Mathf.Sin(tt * 3) * .4f, y, 0);
                float edge = Mathf.Min(1, (5f - Mathf.Abs(y)) * 1.5f); dust[i].color = new Color(dc.r, dc.g, dc.b, .22f * Mathf.Clamp01(edge));
            }
        }

        static Sprite BrickSprite()
        {
            const int W = 960, H = 540; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var px = new Color32[W * H];
            int bw = 64, bh = 30; var line = new Color32(11, 8, 20, 90); var tone = new Color32(60, 48, 92, 22);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int row = y / bh; int xo = (x + (row % 2) * (bw / 2)); int col = xo / bw; bool mortar = (y % bh) < 2 || (xo % bw) < 2;
                    uint h = (uint)(row * 73856093 ^ col * 19349663); bool lit = ((h >> 4) & 3) == 0;
                    px[y * W + x] = mortar ? line : lit ? tone : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), W / 19.2f);
        }
        static Sprite VignetteSprite()
        {
            const int W = 256, H = 144; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var px = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float dx = (x / (float)(W - 1) - .5f) * 2f, dy = (y / (float)(H - 1) - .5f) * 2f; float d = Mathf.Sqrt(dx * dx * .75f + dy * dy); float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((d - .65f) / .85f)) * .7f;
                    px[y * W + x] = new Color32(11, 8, 20, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), W);
        }
    }
}
