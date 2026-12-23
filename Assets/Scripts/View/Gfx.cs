// 코드로 만드는 그래픽 공용 도구: 둥근 사각형·원·글로우 스프라이트, 한글 텍스트, 그림 로드, 파티클 버스트.
// 모든 월드 좌표는 1유닛 = 100px (카메라 orthographicSize 5.4 → 19.2 x 10.8 화면).
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public static class Gfx
    {
        public const float PPU = 100f;
        // 픽셀 아트 1텍셀 = 0.03u (1080p에서 3px, 기준 해상도 640x360). Art/px/ 와 픽셀 UI가 모두 이 값 (design/pixel-art.md).
        public const float PxPPU = 100f / 3, Texel = 1 / PxPPU;
        public static float SnapTexel(float v) => Mathf.Round(v / Texel) * Texel;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite[]> strips = new Dictionary<string, Sprite[]>();

        // Resources/Art/px/<name>.png 가로 스트립 → 정사각 프레임 배열 (feet: 피벗 아래 가운데 = 발밑, 아니면 가운데). k = 배율(PPU에 구워 넣음). 없으면 null.
        public static Sprite[] Strip(string name, bool feet = true, float k = 1)
        {
            string key = name + (feet ? "|f" : "|c") + k; if (strips.TryGetValue(key, out var a)) return a;
            var tex = Resources.Load<Texture2D>("Art/px/" + name);
            if (tex)
            {
                tex.filterMode = FilterMode.Point; int h = tex.height, n = Mathf.Max(1, tex.width / h); a = new Sprite[n];
                for (int i = 0; i < n; i++) a[i] = Sprite.Create(tex, new Rect(i * h, 0, h, h), new Vector2(.5f, feet ? 0 : .5f), PxPPU / k, 0, SpriteMeshType.FullRect);
            }
            return strips[key] = a;
        }
        // 1080p에서 텍셀이 정수 px가 되는 배율로 반올림 (1/3 단위)
        public static float PxStep(float k) => Mathf.Max(1, Mathf.Round(k * 3)) / 3;
        static Font font; static Material addMat; static readonly Dictionary<(bool, Texture2D), Material> burstMats = new Dictionary<(bool, Texture2D), Material>();
        public static bool PixelFont;   // 물마루(12px 격자)일 때만 정수배 크기·1픽셀 그림자
        public static float FontK = 1;   // 물마루는 대문자 높이가 em의 0.83 (Noto 0.73) → 0.88배로 맞춘다

        public static Color Hex(uint rgb, float a = 1) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        // 9-slice 픽셀 둥근 사각형 (radius = 예전 px 단위, 텍셀 반지름 = radius/3). SpriteRenderer.drawMode = Sliced 로 아무 크기나.
        public static Sprite Rounded(int radius = 24)
        {
            string key = "rr" + radius; if (cache.TryGetValue(key, out var s)) return s;
            int r = Mathf.Max(1, Mathf.RoundToInt(radius / 3f)), n = r * 2 + 2; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, r, n - r), cy = Mathf.Clamp(y + .5f, r, n - r);
                    bool on = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy)) <= r - .2f || r == 1 && !((x == 0 || x == n - 1) && (y == 0 || y == n - 1));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            tex.SetPixels32(px); tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), PxPPU, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return cache[key] = s;
        }

        // 부드러운 원형 글로우 (가산 합성과 함께 쓰면 빛). 지름 1유닛.
        public static Sprite Glow() => Radial("glow", 128, t => Mathf.Pow(1 - t, 2.2f));
        // 꽉 찬 원 (안티에일리어스). 지름 1유닛.
        public static Sprite Disc() => Radial("disc", 14, t => t <= 1 ? 1 : 0, true);   // 픽셀 원 14텍셀
        // 가장자리만 있는 링
        public static Sprite Ring() => Radial("ring", 14, t => t <= 1 && t > .72f ? 1 : 0, true);   // 픽셀 링
        static Sprite Radial(string key, int n, System.Func<float, float> f, bool point = false)
        {
            if (cache.TryGetValue(key, out var s)) return s;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = point ? FilterMode.Point : FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float t = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(t >= 1 ? 0 : f(t))));
                }
            tex.SetPixels32(px); tex.Apply();
            return cache[key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);   // Tight 메시는 반투명 가장자리를 다각형으로 잘라 가로 경계선이 생김
        }

        public static Sprite Pixel()
        {
            if (cache.TryGetValue("px", out var s)) return s;
            var tex = new Texture2D(4, 4); var c = new Color32[16]; for (int i = 0; i < 16; i++) c[i] = new Color32(255, 255, 255, 255); tex.SetPixels32(c); tex.Apply();
            return cache["px"] = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4);
        }

        // Resources/Art/<name>.png 를 스프라이트로 (중심 피벗). 없으면 null.
        public static Sprite Art(string name, float ppu = 256)
        {
            string key = "art/" + name + ppu; if (cache.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Art/" + name);
            s = tex ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), ppu) : null;
            return cache[key] = s;
        }

        // 화면 꽉 채우는 배경 그림 (cover·비율 유지·포인트 필터) + 가독성용 어둡게(dim)·비네트. 그림이 없으면 null.
        public static SpriteRenderer Backdrop(Transform parent, string art, int order, float dim, float z = 0)
        {
            var sp = Art(art, 100); if (!sp) return null; sp.texture.filterMode = FilterMode.Point;
            var sr = Spr(parent, sp, Color.Lerp(Color.white, Color.black, dim), order, new Vector3(0, 0, z), "backdrop");
            var v = Spr(sr.transform, Vignette(), Color.black, order, new Vector3(0, 0, -.01f), "vignette");
            v.transform.localScale = new Vector3(sp.bounds.size.x, sp.bounds.size.y, 1);
            Cover(sr); return sr;
        }
        public static void Cover(SpriteRenderer sr)
        {
            if (!sr || !Boot.Cam) return; var s = sr.sprite.bounds.size; float h = Boot.Cam.orthographicSize * 2;
            float k = Mathf.Max(h / s.y, h * Boot.Cam.aspect / s.x); sr.transform.localScale = new Vector3(k, k, 1);
        }
        static Sprite Vignette()   // 1유닛 정사각, 가장자리로 갈수록 진해짐
        {
            if (cache.TryGetValue("vignette", out var s)) return s; const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1).magnitude;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * .7f * Mathf.SmoothStep(0, 1, (d - .5f) / .9f)));
                }
            tex.SetPixels32(px); tex.Apply();
            return cache["vignette"] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n);
        }

        public static GameObject Go(string name, Transform parent, Vector3 pos = default)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; return g;
        }

        public static SpriteRenderer Spr(Transform parent, Sprite sp, Color col, int order, Vector3 pos = default, string name = "spr")
        {
            var sr = Go(name, parent, pos).AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.color = col; sr.sortingOrder = order; return sr;
        }

        // 둥근 패널: size는 유닛 단위
        public static SpriteRenderer Panel(Transform parent, Vector2 size, Color col, int order, Vector3 pos = default, int radius = 24, string name = "panel")
        {
            var sr = Spr(parent, Rounded(radius), col, order, pos, name); sr.drawMode = SpriteDrawMode.Sliced; sr.size = size; return sr;
        }

        public static Material Additive()
        {
            if (addMat) return addMat;
            var sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            return addMat = new Material(sh);
        }
        public static SpriteRenderer GlowSpr(Transform parent, Color col, float size, int order, Vector3 pos = default)
        {
            var sr = Spr(parent, Glow(), col, order, pos, "glow"); sr.sharedMaterial = Additive(); sr.transform.localScale = Vector3.one * size; return sr;
        }

        // 물마루는 12px 격자 픽셀 폰트: 화면에서 12px 의 정수배로만 찍어야 획 두께가 고르다 (사용자 2026-12-19)
        static void Point(Font f) { if (f.material && f.material.mainTexture) f.material.mainTexture.filterMode = FilterMode.Point; }
        public static void SetSize(TextMesh tm, float size)
        {
            if (disp && tm.font == disp) { float pd = Screen.height / 10.8f; tm.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * .96f * pd)); tm.characterSize = 10f / pd; return; }   // 검은고딕: 화면 픽셀 크기 그대로
            if (FontK == 1) { tm.fontSize = 96; tm.characterSize = size / (tm.fontSize * .1f); return; }   // 폴백 폰트는 예전대로
            if (!PixelFont) { float ppu0 = Screen.height / 10.8f; tm.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * FontK * ppu0)); tm.characterSize = 10f / ppu0; return; }   // 검은고딕: 화면 픽셀 크기 그대로
            float ppu = Screen.height / 10.8f; int k = Mathf.Max(1, Mathf.RoundToInt(size * FontK * ppu / 12f));
            tm.fontSize = 12 * k; tm.characterSize = 10f / ppu;   // 글자 높이 = 12k px
        }
        public static Font KFont()
        {
            if (font) return font;
            font = Resources.Load<Font>("Fonts/Mulmaru");   // 물마루 픽셀 폰트 (OFL 1.1, Fonts/Mulmaru-OFL.txt)
            if (font) { FontK = .88f; PixelFont = true; Point(font); Font.textureRebuilt += f => { if (f == font) Point(f); }; } else font = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 64);
            return font;
        }

        // 기본은 물마루, 화면에서 가장 큰 글자(제목·큰 숫자 연출)와 핵심 버튼만 검은고딕 (사용자 2026-12-23). DisplayMin 이상이면 자동.
        public const float DisplayMin = .5f;
        static Font disp;
        static Font DispFont() { if (!disp) disp = Resources.Load<Font>("Fonts/BlackHanSans"); return disp; }   // 검은고딕 (OFL 1.1, Fonts/BlackHanSans-OFL.txt)
        // 이미 만든 글자(그림자·외곽 자식 포함)를 검은고딕으로: 출정·턴 종료·모험 시작 같은 핵심 버튼, 퍼펙트 콤보 글자
        public static TextMesh Display(TextMesh tm)
        {
            if (!PixelFont || !DispFont() || tm.font == disp) return tm;
            float ppu = Screen.height / 10.8f, size = tm.fontSize / (.96f * ppu);   // 물마루로 찍힌 픽셀 높이(12k) 그대로 검은고딕으로 (Ds 글자 단계 유지)
            foreach (var t in tm.GetComponentsInChildren<TextMesh>(true)) { t.font = disp; SetSize(t, size); t.GetComponent<MeshRenderer>().sharedMaterial = disp.material; }
            var sh = tm.transform.Find("shadow");
            if (sh && tm.transform.childCount == 1) { float px = Mathf.Max(1f, Mathf.Round(tm.fontSize / 16f)) / ppu; sh.localPosition = new Vector3(px, -px, 0); }   // TextS 그림자만 (TextO 외곽은 화면 픽셀 단위라 그대로)
            return tm;
        }

        // 월드 텍스트. size = 글자 높이(유닛, TextMesh 높이 ≈ fontSize·characterSize·0.1). anchor 기본 가운데.
        public static TextMesh Text(Transform parent, string s, float size, Color col, int order, Vector3 pos = default, TextAnchor anchor = TextAnchor.MiddleCenter, string name = "txt")
        {
            var g = Go(name, parent, pos); var tm = g.AddComponent<TextMesh>();
            tm.font = KFont(); if (size >= DisplayMin && PixelFont && DispFont()) tm.font = disp; SetSize(tm, size); tm.anchor = anchor; tm.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft ? TextAlignment.Left : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight ? TextAlignment.Right : TextAlignment.Center;
            tm.text = s; tm.color = col; tm.richText = true;
            var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = tm.font.material; mr.sortingOrder = order;
            return tm;
        }
        // 글자 바꾸기는 이것으로: TextS 그림자도 같이 바뀐다
        public static void SetText(TextMesh t, string s) { t.text = s; var sh = t.GetComponent<ShadowSync>(); if (sh) sh.Push(s); }
        // 그림자 있는 텍스트 (가독성): 반환값은 앞 글자, 그림자는 자식
        public static TextMesh TextS(Transform parent, string s, float size, Color col, int order, Vector3 pos = default, TextAnchor anchor = TextAnchor.MiddleCenter, string name = "txt")
        {
            var tm = Text(parent, s, size, col, order + 1, pos, anchor, name);
            var sh = Text(tm.transform, s, size, new Color(0, 0, 0, .55f * col.a), order, new Vector3(size * .05f, -size * .07f, 0), anchor, "shadow");
            if (tm.font == disp) { float px = Mathf.Max(1f, Mathf.Round(tm.fontSize / 16f)) / (Screen.height / 10.8f); sh.transform.localPosition = new Vector3(px, -px, 0); }
            else if (PixelFont) { float px = tm.fontSize / 12 / (Screen.height / 10.8f); sh.transform.localPosition = new Vector3(px, -px, 0); }   // 그림자는 폰트 1픽셀만큼 (반픽셀이면 획이 깨져 보임)
            else if (FontK != 1) { float px = Mathf.Max(1f, Mathf.Round(tm.fontSize / 16f)) / (Screen.height / 10.8f); sh.transform.localPosition = new Vector3(px, -px, 0); }
            sh.transform.localScale = Vector3.one; tm.gameObject.AddComponent<ShadowSync>().Bind(tm, sh);
            return tm;
        }
        // 외곽선 텍스트: 진한 글자를 8방향으로 px 화면픽셀만큼 둘러 밝은 바닥(타일) 위에서도 읽힌다
        public static TextMesh TextO(Transform parent, string s, float size, Color col, int order, Vector3 pos = default, TextAnchor anchor = TextAnchor.MiddleCenter, string name = "txt", int px = 2)
        {
            var tm = Text(parent, s, size, col, order + 1, pos, anchor, name);
            float u = px / (Screen.height / 10.8f); var o = new TextMesh[8]; int k = 0;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (x != 0 || y != 0)
                { o[k] = Text(tm.transform, s, size, new Color(.04f, .03f, .08f, col.a), order, new Vector3(x * u, y * u, 0), anchor, "shadow"); o[k++].transform.localScale = Vector3.one; }
            tm.gameObject.AddComponent<ShadowSync>().Bind(tm, o);
            return tm;
        }
        // 칸이 좁아 키울 수 없는 작은 글자만: 획이 가는 Noto Sans KR로 (검은고딕은 1080p 14px 아래에서 뭉개진다, 사용자 2026-12-22). 그림자 자식도 같이.
        static Font noto;
        public static TextMesh Small(TextMesh tm)
        {
            if (PixelFont || FontK == 1) return tm;
            if (!noto) noto = Resources.Load<Font>("Fonts/NotoSansKR-Regular"); if (!noto) return tm;
            int fs = Mathf.RoundToInt(tm.fontSize / FontK);   // Noto는 em 1.0 기준 (검은고딕 .96)
            foreach (var t in tm.GetComponentsInChildren<TextMesh>(true)) { t.font = noto; t.fontSize = fs; t.GetComponent<MeshRenderer>().sharedMaterial = noto.material; }
            return tm;
        }

        // 파티클 버스트 (한 번 뿌리고 자동 삭제). 색·개수·속도·크기·수명·중력.
        public static ParticleSystem Burst(Vector3 pos, Color col, int count, float speed, float size, float life, float gravity = 0, int order = 60, bool additive = true, Sprite sprite = null)
        {
            var g = new GameObject("burst"); g.transform.position = pos;
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.duration = .1f; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life); m.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size); m.startColor = col; m.gravityModifier = gravity; m.simulationSpace = ParticleSystemSimulationSpace.World; m.stopAction = ParticleSystemStopAction.Destroy; m.playOnAwake = false;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .05f; sh.rotation = new Vector3(0, 0, 0);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sortingOrder = order;
            var tex = (sprite ?? Glow()).texture; var mk = (additive, tex);   // 머티리얼은 (가산 여부, 텍스처)마다 하나 (예전엔 부를 때마다 새로 만들고 안 지워 쌓였다)
            if (!burstMats.TryGetValue(mk, out var mat) || !mat) burstMats[mk] = mat = additive ? new Material(Additive()) { mainTexture = tex } : new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            r.sharedMaterial = mat;
            ps.Play(); return ps;
        }
    }

    // TextS 그림자가 본문 텍스트·알파를 따라가게
    public class ShadowSync : MonoBehaviour
    {
        TextMesh a; TextMesh[] b; float[] baseA;
        public void Bind(TextMesh main, params TextMesh[] shadows)
        {
            a = main; b = shadows; baseA = new float[b.Length];
            for (int i = 0; i < b.Length; i++) baseA[i] = b[i].color.a / Mathf.Max(.01f, a.color.a);   // TextS 그림자 .55, TextO 외곽 1
        }
        public void Push(string s) { foreach (var t in b) if (t) t.text = s; }
        // 글자는 Gfx.SetText가 밀어 준다: TextMesh.text를 읽으면 매번 새 문자열이 생겨서 매 프레임 비교하지 않는다
        void LateUpdate() { if (!a) return; for (int i = 0; i < b.Length; i++) { var t = b[i]; if (!t) continue; var c = t.color; c.a = baseA[i] * a.color.a; t.color = c; } }
    }
}
