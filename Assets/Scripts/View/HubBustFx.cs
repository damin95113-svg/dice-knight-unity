using UnityEngine;

namespace DiceKnight
{
    // 허브 가운데 반실사 상반신 연출 (사용자 2026-12-23 "넣어"): 숨쉬기 · 빛 띠 · 배경 후광 · 직업별 1px 파티클. 12fps, 페이드인 없음.
    // bigSr 의 자식으로 붙어 같은 배율(아트 1px = 1080p 2px)을 따른다. 좌표는 아트 px(왼쪽 위 원점), 직업이 바뀔 때만 굽고 매 프레임 할당 없음.
    public class HubBustFx : MonoBehaviour
    {
        enum Mode { Glint, Drift, Rise, Floor, Bubble }
        struct Def { public Vector2 p; public Color add; public float r; public Color hi, lo; public Mode mode; public float rate; }
        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1);
        static Def D(float x, float y, Color add, float r, Color hi, Color lo, Mode m, float rate) => new Def { p = new Vector2(x, y), add = add, r = r, hi = hi, lo = lo, mode = m, rate = rate };
        static Def Of(string id)
        {
            switch (id)
            {
                case "knight": return D(172, 162, C(80, 62, 20), 70, C(255, 236, 150), C(200, 150, 60), Mode.Glint, 3);
                case "mystic": return D(193, 172, C(70, 50, 10), 60, C(210, 150, 255), C(120, 70, 200), Mode.Drift, 6);
                case "monk": return D(307, 262, C(90, 45, 5), 120, C(255, 190, 90), C(230, 110, 40), Mode.Rise, 7);
                case "gambler": return D(178, 223, C(10, 70, 80), 70, C(170, 255, 250), C(60, 170, 190), Mode.Glint, 3);
                case "hunter": return D(67, 320, C(80, 60, 15), 90, C(255, 220, 140), C(210, 130, 50), Mode.Floor, 6);
                default: return D(194, 380, C(80, 20, 90), 90, C(240, 150, 255), C(150, 70, 200), Mode.Bubble, 4);   // storm
            }
        }

        const int Lv = 12, Pool = 64; const float Fps = 12, Seam = .62f, GMin = .42f, GMax = 1.08f;   // glow 범위 .75±.25±.08
        SpriteRenderer top, bot, lTop, lBot, halo; SpriteRenderer[] dots = new SpriteRenderer[Pool];
        Sprite[] lTopS = new Sprite[Lv], lBotS = new Sprite[Lv], haloS = new Sprite[Lv]; Texture2D[] tex = new Texture2D[Lv * 2];
        Sprite dot, star1, star2, bub;
        // 파티클: 위치(아트 px), 속도(px/프레임), 남은 수명, 처음 수명, 모양
        float[] px = new float[Pool], py = new float[Pool], vy = new float[Pool]; int[] life = new int[Pool], life0 = new int[Pool], shape = new int[Pool];
        Def d; int W, H, seam; float acc, spawn; int frame; bool built, up;

        static Sprite Px(string key, int n, System.Func<int, int, bool> on)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = key }; var c = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) c[y * n + x] = on(x, y) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            t.SetPixels32(c); t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }

        void Build()
        {
            if (built) return; built = true;
            dot = Px("fx_dot", 1, (x, y) => true); bub = Px("fx_bub", 2, (x, y) => true);
            star1 = Px("fx_star1", 3, (x, y) => x == 1 || y == 1); star2 = Px("fx_star2", 5, (x, y) => x == 2 || y == 2);
            int o = transform.parent.GetComponent<SpriteRenderer>().sortingOrder;
            halo = Gfx.Spr(transform, null, Color.white, o - 1, default, "halo"); halo.sharedMaterial = Gfx.Additive();
            bot = Gfx.Spr(transform, null, Color.white, o, default, "bustBot"); top = Gfx.Spr(transform, null, Color.white, o + 1, default, "bustTop");
            lBot = Gfx.Spr(transform, null, Color.white, o + 2, default, "lightBot"); lTop = Gfx.Spr(transform, null, Color.white, o + 2, default, "lightTop");
            lBot.sharedMaterial = lTop.sharedMaterial = Gfx.Additive();
            for (int i = 0; i < Pool; i++) { dots[i] = Gfx.Spr(transform, dot, Color.white, o + 3, default, "p"); dots[i].enabled = false; }
        }

        // 보유 직업 상반신을 연출과 함께 보인다. 잠긴 직업이면 Off.
        public void Set(string id, Sprite bust)
        {
            Build(); d = Of(id); var bt = bust.texture; W = bt.width; H = bt.height; seam = Mathf.RoundToInt(H * Seam);
            var src = bt.GetPixels32();   // hub_bust png 는 .meta 에서 Read/Write 켬
            float hx = -W / 200f, by = -H / 200f, sy = (H - seam) / 100f;   // 부모(bigSr) 피벗 = 그림 가운데
            bot.sprite = Sprite.Create(bt, new Rect(0, 0, W, H - seam + 1), new Vector2(.5f, 0), 100); bot.transform.localPosition = new Vector3(0, by, 0);   // 이음새 한 줄 겹침: 위가 1px 올라가도 틈 없음
            top.sprite = Sprite.Create(bt, new Rect(0, H - seam, W, seam), new Vector2(.5f, 0), 100); top.transform.localPosition = new Vector3(0, by + sy, 0);
            lBot.transform.localPosition = bot.transform.localPosition; lTop.transform.localPosition = top.transform.localPosition;
            int hr = Mathf.CeilToInt(d.r * .6f), hn = hr * 2 + 1;
            halo.transform.localPosition = new Vector3(hx + (d.p.x + .5f) / 100f, -by - (d.p.y + .5f) / 100f, 0);
            for (int i = 0; i < tex.Length; i++) if (tex[i]) Destroy(tex[i]);
            var lc = new Color32[W * H]; var hc = new Color32[hn * hn];
            for (int l = 0; l < Lv; l++)
            {
                float g = Mathf.Lerp(GMin, GMax, l / (Lv - 1f));
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; if (src[i].a == 0) { lc[i] = default; continue; }
                    float dd = Vector2.Distance(new Vector2(x, H - 1 - y), d.p), q = Mathf.Round(Mathf.Pow(Mathf.Clamp01(1 - dd / d.r), 1.6f) * g * 4) / 4;
                    lc[i] = new Color(d.add.r * q, d.add.g * q, d.add.b * q, 1);
                }
                for (int y = 0; y < hn; y++) for (int x = 0; x < hn; x++)
                {
                    float dd = Vector2.Distance(new Vector2(x - hr, y - hr), Vector2.zero), q = Mathf.Round(Mathf.Pow(Mathf.Clamp01(1 - dd / (d.r * .6f)), 2) * .5f * g * 3) / 3 * 1.3f;
                    hc[y * hn + x] = new Color(d.add.r * q, d.add.g * q, d.add.b * q, 1);
                }
                var lt = tex[l * 2] = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; lt.SetPixels32(lc); lt.Apply(false, true);
                var ht = tex[l * 2 + 1] = new Texture2D(hn, hn, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; ht.SetPixels32(hc); ht.Apply(false, true);
                lBotS[l] = Sprite.Create(lt, new Rect(0, 0, W, H - seam + 1), new Vector2(.5f, 0), 100); lTopS[l] = Sprite.Create(lt, new Rect(0, H - seam, W, seam), new Vector2(.5f, 0), 100);
                haloS[l] = Sprite.Create(ht, new Rect(0, 0, hn, hn), new Vector2(.5f, .5f), 100);
            }
            for (int i = 0; i < Pool; i++) { life[i] = 0; dots[i].enabled = false; }
            acc = spawn = 0; frame = 0; up = false; gameObject.SetActive(true); Step(0);
        }

        public void Off() { if (built) for (int i = 0; i < Pool; i++) { life[i] = 0; dots[i].enabled = false; } gameObject.SetActive(false); }

        void Update()
        {
            acc += Time.deltaTime; if (acc < 1 / Fps) return;
            acc %= 1 / Fps; frame++; Step(frame / Fps);
        }

        void Step(float t)
        {
            float g = .75f + .25f * Mathf.Sin(t * 6.2832f / 1.2f) + .08f * Mathf.Sin(t * 17);
            int l = Mathf.Clamp(Mathf.RoundToInt((g - GMin) / (GMax - GMin) * (Lv - 1)), 0, Lv - 1);
            lBot.sprite = lBotS[l]; lTop.sprite = lTopS[l]; halo.sprite = haloS[l];
            bool u = Mathf.Sin(t * 6.2832f / 2.4f) > .35f;
            if (u != up) { up = u; float y = (-H / 200f) + (H - seam + (u ? 1 : 0)) / 100f; top.transform.localPosition = lTop.transform.localPosition = new Vector3(0, y, 0); }
            spawn += d.rate / Fps; while (spawn >= 1) { spawn--; Spawn(); }
            for (int i = 0; i < Pool; i++)
            {
                if (life[i] <= 0) continue;
                if (--life[i] <= 0) { dots[i].enabled = false; continue; }
                py[i] -= vy[i]; float wx = d.mode == Mode.Glint ? 0 : .3f * Mathf.Sin(py[i] * .2f);
                var s = dots[i]; s.color = life[i] > Mathf.Min(10, life0[i] / 2) ? d.hi : d.lo;
                s.enabled = d.mode != Mode.Bubble || (life[i] / 3) % 4 != 0;   // 기포는 깜빡
                float ox = d.mode == Mode.Bubble ? 0 : .5f;
                s.transform.localPosition = new Vector3((Mathf.Round(px[i] + wx) + ox - W / 2f) / 100f, (H / 2f - Mathf.Round(py[i]) - ox) / 100f, 0);
            }
        }

        void Spawn()
        {
            int i = -1; for (int k = 0; k < Pool; k++) if (life[k] <= 0) { i = k; break; }
            if (i < 0) return; var s = dots[i]; float x, y, v; int lf, sh = 0;
            switch (d.mode)
            {
                case Mode.Glint:
                    var o = Random.insideUnitCircle * d.r * .5f; x = d.p.x + o.x; y = d.p.y + o.y; v = 0; lf = 8; sh = Random.value < .5f ? 1 : 2; break;
                case Mode.Drift: x = Random.Range(0, W); y = Random.Range(0, H * .7f); v = Random.Range(.2f, .5f); lf = Random.Range(20, 41); break;
                case Mode.Rise: x = d.p.x + Random.Range(-6f, 6f); y = d.p.y + Random.Range(-4f, 4f); v = Random.Range(.6f, 1.2f); lf = Random.Range(18, 35); break;
                case Mode.Floor: x = Random.Range(0, W); y = H - 1; v = Random.Range(.5f, 1f); lf = Random.Range(24, 45); break;
                default: x = d.p.x + Random.Range(-5f, 5f); y = d.p.y + Random.Range(-3f, 3f); v = Random.Range(.5f, .9f); lf = Random.Range(24, 45); sh = 3; break;
            }
            px[i] = x; py[i] = y; vy[i] = v; life[i] = life0[i] = lf; shape[i] = sh;
            s.sprite = sh == 1 ? star1 : sh == 2 ? star2 : sh == 3 ? bub : dot; s.enabled = true;
        }

        void OnDestroy() { for (int i = 0; i < tex.Length; i++) if (tex[i]) Destroy(tex[i]); }
    }
}
