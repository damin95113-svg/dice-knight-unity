// W-ui 공용 도구: 모서리 하나가 깎인 패널(Box), 클릭/호버 버튼(Btn), 글 줄바꿈, 점선, 작은 도형. 월드 스페이스, uGUI 아님.
// 모든 좌표는 부모가 xy 원점에 있다는 가정(Hud/Overlays 루트는 z만 다름)이라 Btn의 히트 영역 = center/size 그대로 월드 좌표.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DiceKnight
{
    public static class Ui
    {
        static Sprite cutBig, cutSmall;

        // 우상단 모서리 하나가 45°로 깎인 9-slice 스프라이트 (art-bible §3 패널 서명)
        public static Sprite Cut(bool small) => small ? (cutSmall ? cutSmall : cutSmall = MakeCut(10, 2, 3)) : (cutBig ? cutBig : cutBig = MakeCut(16, 4, 6));
        // 픽셀 9-slice (텍셀 = Gfx.Texel): 우상단 계단식 45° 컷, 나머지 모서리 1텍셀 따냄, 맨 아래 줄은 어둡게(베벨). 색은 SpriteRenderer.color가 곱한다.
        static Sprite MakeCut(int n, int cut, int border)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    bool gone = (n - 1 - x) + (n - 1 - y) < cut || ((x == 0 || x == n - 1) && (y == 0 || y == n - 1));
                    byte v = (byte)(y == 0 ? 184 : 255);
                    px[y * n + x] = new Color32(v, v, v, (byte)(gone ? 0 : 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), Gfx.PxPPU, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // 봉인(흑마법사 등 리롤 잠금): 버튼을 X로 가로지르는 사슬 두 줄 + 가운데 자물쇠. 고리를 돌리면 텍셀이 격자를 벗어나니 계단식으로 찍어 한 장으로 굽는다.
        static Sprite sealX;
        public static Sprite SealChains(Vector2 size)
        {
            if (sealX) return sealX;
            int W = Mathf.RoundToInt(size.x * Gfx.PxPPU), H = Mathf.RoundToInt(size.y * Gfx.PxPPU);
            var m = new char[W, H];
            void Stamp(string[] p, int cx, int cy)
            {
                for (int r = 0; r < p.Length; r++) for (int c = 0; c < p[r].Length; c++)
                    {
                        int x = cx - p[r].Length / 2 + c, y = cy + p.Length / 2 - r;
                        if (p[r][c] != '.' && x >= 0 && y >= 0 && x < W && y < H) m[x, y] = p[r][c];
                    }
            }
            string[] ring = { ".hhhhh.", "hb...bh", ".sssss." }, side = { "hhhhh", "sssss" };
            for (int pass = 0; pass < 2; pass++)   // 옆고리 먼저, 둥근 고리를 위에: 고리 구멍으로 옆고리가 보여 맞물린다
                for (int d = 0; d < 2; d++)
                    for (int x = 4, i = 0; x <= W - 5; x += 4, i++)
                    {
                        if (i % 2 != 1 - pass) continue;
                        float t = (x - 4f) / (W - 9); int y = Mathf.RoundToInt(Mathf.Lerp(3, H - 4, d == 0 ? t : 1 - t));
                        Stamp(i % 2 == 0 ? ring : side, x, y);
                    }
            Stamp(new[] { "...hhhhh...", "..hb...bh..", "..b.....b..", "..b.....b..", "LLLLLLLLLLL", "LLLLLkLLLLL", "LLLLkkkLLLL", "LLLLLkLLLLL", "LLLLLkLLLLL", "MMMMMMMMMMM" }, W / 2, H / 2);
            Color32 ol = new Color32(21, 17, 31, 255), lk = Pal.Violet, lm = Pal.Dark(Pal.Violet);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    char ch = m[x, y];
                    if (ch == 0)   // 외곽선: 채워진 칸 옆 빈 칸 (고리 구멍 포함)
                    {
                        bool near = (x > 0 && m[x - 1, y] != 0) || (x < W - 1 && m[x + 1, y] != 0) || (y > 0 && m[x, y - 1] != 0) || (y < H - 1 && m[x, y + 1] != 0);
                        px[y * W + x] = near ? ol : new Color32(0, 0, 0, 0); continue;
                    }
                    px[y * W + x] = ch == 'h' ? new Color32(222, 222, 236, 255) : ch == 'b' ? new Color32(168, 168, 186, 255) : ch == 's' ? new Color32(104, 100, 128, 255)
                        : ch == 'L' ? lk : ch == 'M' ? lm : ol;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            tex.SetPixels32(px); tex.Apply();
            return sealX = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), Gfx.PxPPU, 0, SpriteMeshType.FullRect);
        }

        // 네잎클로버 픽셀 아이콘 13x14 (행운: 상점 카드·전투 화면)
        static Sprite clover;
        public static Sprite Clover()
        {
            if (clover) return clover;
            string[] p = { "..ooo...ooo..", ".oLLGo.oLLGo.", "oLLGGGoLLGGGo", "oLGGGGoLGGGGo", "oGGGGDoGGGGDo", ".oGGDDsDGGDo.", "..ooosssooo..", ".oLLGDsDLLGo.", "oLLGGGoLLGGGo", "oLGGGGoLGGGGo", "oGGGGDsGGGGDo", ".oGDDosoGDDo.", "..ooo.oso.oo.", ".......oso..." };
            int W = 13, H = p.Length; var px = new Color32[W * H];
            Color32 g = Gfx.Hex(0x4fae4a), l = Gfx.Hex(0x9be36b), d = Gfx.Hex(0x2d7a3c), o = Gfx.Hex(0x15301f), st = Gfx.Hex(0x3c8f42);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { char c = p[H - 1 - y][x]; px[y * W + x] = c == 'G' ? g : c == 'L' ? l : c == 'D' ? d : c == 's' ? st : c == 'o' ? o : new Color32(0, 0, 0, 0); }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            tex.SetPixels32(px); tex.Apply();
            return clover = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), Gfx.PxPPU, 0, SpriteMeshType.FullRect);
        }

        public static Vector2? QaMouse;   // QA 캡처: 마우스 자리 고정 (호버 상태 찍기)
        public static Vector2 Mouse() { if (QaMouse.HasValue) return QaMouse.Value; var c = Boot.Cam; return c ? (Vector2)c.ScreenToWorldPoint(Input.mousePosition) : Vector2.zero; }
        public static void Snd(string cue, float pitch = 1, float vol = 1) { var g = Game.I; if (g && g.sfx) g.sfx.Play(cue, pitch, vol); }

        // ── 패널: 하드 섀도 + 테두리 + 면 ──
        public class Box
        {
            public Transform t; public SpriteRenderer shadow, edge, fill; public Vector2 size; public float bw = .03f; public bool stone = true;
            public Sprite skin;   // 면 질감 (나무·양피지, Ui.Skin). null이면 단색
            public SpriteRenderer art;   // 통짜 아틀라스 그림 (Ui.ArtBox). 있으면 틀·면·그림자 대신 이것만 보인다
            // 강조색 바꾸기: 돌 틀이면 반만, 얇은 선 판이면 그대로
            public void SetEdge(Color c) => edge.color = stone && Mathf.Min(size.x, size.y) >= PlainBelow ? EdgeTint(c) : c;
            public void Resize(Vector2 s)
            {
                size = s;
                if (!stone || Mathf.Min(s.x, s.y) < PlainBelow)   // 예전 깎인 판: 나무 주사위 상자, 돌이 글자를 덮을 만큼 작은 칩
                {
                    var sp = Cut(Mathf.Min(s.x, s.y) < 1f); shadow.sprite = edge.sprite = fill.sprite = sp; edge.drawMode = SpriteDrawMode.Sliced;
                    shadow.size = edge.size = s; fill.size = s - new Vector2(bw * 2, bw * 2);
                    Under(edge, fill); SkinFill(); return;   // 테두리가 면 아래 (면이 bw만큼 안쪽)
                }
                Under(fill, edge); edge.drawMode = SpriteDrawMode.Tiled;   // 돌 틀은 면 위
                bool big = Mathf.Min(s.x, s.y) >= MidFrameMin;
                // 돌 틀: 바깥으로 2텍셀, 안으로 (돌두께-2)텍셀. 모서리 징은 over 텍셀만큼 틀 밖으로 튀어나온다.
                var fr = Frame(big); float o = ((big ? MidOver : ThinOver) + 2) * Gfx.Texel;
                edge.sprite = fr; edge.size = s + new Vector2(o * 2, o * 2);
                shadow.sprite = Cut(Mathf.Min(s.x, s.y) < 1f); shadow.size = s + new Vector2(4 * Gfx.Texel, 4 * Gfx.Texel);
                fill.sprite = Gfx.Pixel(); fill.size = s; SkinFill();
            }
            void SkinFill() { if (!skin) return; var sz = fill.size; fill.sprite = skin; fill.drawMode = SpriteDrawMode.Tiled; fill.size = sz; }
        }
        // 돌 테두리 9-slice (Art/ui/frame_*.png, ArtConcepts/ui_gemini/frames.py 가 만든다; 2026-12-22 안쪽 금선·금 징을 PNG에 구움, 원본 ArtConcepts/backup_art/20261222_frames/). 두께 통일: 전부 얇은 틀, 큰 오버레이 패널만 중간 틀.
        // a가 b 아래가 되게 두 렌더러의 order를 맞바꾼다 (MakeBox의 order+1/+2 두 칸 안에서)
        static void Under(SpriteRenderer a, SpriteRenderer b) { if (a.sortingOrder > b.sortingOrder) { int o = a.sortingOrder; a.sortingOrder = b.sortingOrder; b.sortingOrder = o; } }
        const float MidFrameMin = 7f, PlainBelow = .45f; const int ThinOver = 3, ThinBorder = 9, MidOver = 4, MidBorder = 12;
        static Sprite frameThin, frameMid;
        static Sprite Frame(bool mid)
        {
            if (mid ? frameMid : frameThin) return mid ? frameMid : frameThin;
            var tex = Resources.Load<Texture2D>(mid ? "Art/ui/frame_mid" : "Art/ui/frame_thin"); if (!tex) return Cut(false); tex.filterMode = FilterMode.Point; int b = mid ? MidBorder : ThinBorder;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), Gfx.PxPPU, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return mid ? frameMid = s : frameThin = s;
        }
        // 회색 돌에 강조색을 반만 입힌다 (그대로 곱하면 돌이 탁해짐). box.edge.color 를 바꿀 땐 이걸 거친다.
        public static Color EdgeTint(Color c) { var t = Color.Lerp(Color.white, c, .45f); t.a = c.a; return t; }   // 알파는 그대로: 투명 테두리 버튼(마차 상품·상인)은 계속 안 보이게
        // 금색 면(턴 종료·출정·떠나기 등)은 돌 틀 시트의 황토색으로 칠한다 (사용자 2026-12-19 "안쪽 색 이걸로"). 글자·강조의 Pal.Gold 는 그대로.
        public static readonly Color GoldFace = Gfx.Hex(0xbb8d3e);
        // 패널 면은 Pal.Panel 보다 진하고 채도 있는 남보라 (사용자 2026-12-19 "좀 더 색깔있고 어둡게")
        public static readonly Color PanelFace = Gfx.Hex(0x1c1b3c);   // 폴리싱 2026-12-22: 보라 → 남색 쪽으로 살짝 (돌 틀 금 테두리·은 주사위와 맞춤)
        public static Color Face(Color c) => c == Pal.Gold ? GoldFace : c == Pal.Panel ? PanelFace : c;
        // 전투 화면 재질 (사용자 시안 2026-12-19): 나무 판자·양피지. 질감은 흰 바탕 결이라 색은 곱해서 입힌다 (tools/art/ui_castle.py)
        public static readonly Color Wood = Gfx.Hex(0x5f4331), WoodDark = Gfx.Hex(0x4a3222), Parch = Gfx.Hex(0xdcc69a), Slate = Gfx.Hex(0x2f2c30), Stone = Gfx.Hex(0x8c8478);   // Stone = 돌 틀 색 (보라 Pal.Line 대신)
        public static readonly Color InkDark = Gfx.Hex(0x3b2818), InkMute = Gfx.Hex(0x7d6247), InkAccent = Gfx.Hex(0x9a4a1c);
        static Sprite woodTex, parchTex;
        public static Sprite Tex(bool parch)
        {
            if (parch ? parchTex : woodTex) return parch ? parchTex : woodTex;
            var tex = Resources.Load<Texture2D>(parch ? "Art/ui/tex_parch" : "Art/ui/tex_wood"); if (!tex) return null; tex.filterMode = FilterMode.Point;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), Gfx.PxPPU, 0, SpriteMeshType.FullRect);
            return parch ? parchTex = s : woodTex = s;
        }
        public static Box Skin(Box b, bool parch) { b.skin = Tex(parch); b.Resize(b.size); return b; }
        public static SpriteRenderer TexRect(Transform p, Vector2 size, bool parch, Color c, int order, Vector3 pos = default, string name = "tex")
        { var s = Gfx.Spr(p, Tex(parch) ?? Gfx.Pixel(), c, order, pos, name); s.drawMode = SpriteDrawMode.Tiled; s.size = size; return s; }
        // order, order+1, order+2 를 쓴다. 안쪽 내용은 order+3 이상.
        // ── 통짜 UI 아틀라스 (Art/ui/atlas/*.png, ArtConcepts/ui_atlas/applied_battle/snap.py). 도트 1칸 = .02u = 1080p 2px. 9-slice 없이 그린 크기 그대로 ──
        public const float AtlasPPU = 50;
        static readonly Dictionary<string, Sprite> atlas = new Dictionary<string, Sprite>();
        public static Sprite Atlas(string n)
        {
            if (atlas.TryGetValue(n, out var sp)) return sp;
            var tex = Resources.Load<Texture2D>("Art/ui/atlas/" + n); if (tex) tex.filterMode = FilterMode.Point;
            return atlas[n] = tex ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), AtlasPPU, 0, SpriteMeshType.FullRect) : null;
        }
        static Material uiLit;   // UI 틀 조명 (노말 + 마우스 광원, Backdrop 이 _DkMouse 를 넘긴다)
        public static SpriteRenderer AtlasSpr(Transform p, string n, int order, Vector3 pos = default, string name = "art")
        {
            var sr = Gfx.Spr(p, Atlas(n), Color.white, order, pos, name);
            if (!uiLit) { var sh = Resources.Load<Shader>("Shaders/UiLit"); if (sh) uiLit = new Material(sh); }
            if (uiLit) sr.sharedMaterial = uiLit; return sr;
        }
        // 상자의 틀·면·그림자를 끄고 아틀라스 그림 하나로 바꾼다 (Btn 판정·글자 자리는 그대로). off: 그림 중심을 상자 중심에서 옮길 때
        public static Box ArtBox(Box b, string n, Vector2 off = default)
        {
            b.shadow.enabled = b.edge.enabled = b.fill.enabled = false;
            if (!b.art) b.art = AtlasSpr(b.t, n, b.fill.sortingOrder, off); else b.art.sprite = Atlas(n);
            return b;
        }

        // 크기가 바뀌는 판: 미리 구운 고정 크기 단계(<pre>_0..n, screens_v2/steps/bake.py) 중 s를 덮는 가장 작은 것. 런타임 9-slice 아님
        public static readonly Vector2[] TipSteps = { new Vector2(3.7f, 2.2f), new Vector2(3.7f, 3f), new Vector2(3.7f, 3.8f), new Vector2(3.7f, 4.6f), new Vector2(3.7f, 5.4f), new Vector2(3.7f, 6.2f), new Vector2(3.7f, 7f) };
        public static readonly Vector2[] BubSteps = { new Vector2(3f, .88f), new Vector2(4.5f, .88f), new Vector2(6f, .88f), new Vector2(7.5f, .88f), new Vector2(9f, .88f), new Vector2(10.5f, .88f), new Vector2(12f, .88f), new Vector2(14f, .88f) };
        public static Vector2 StepArt(Box b, string pre, Vector2[] steps, Vector2 s)
        {
            int i = 0; while (i < steps.Length - 1 && (steps[i].x < s.x - .05f || steps[i].y < s.y - .05f)) i++;
            ArtBox(b, pre + "_" + i); return steps[i];
        }

        public static Box MakeBox(Transform parent, Vector2 size, Color fill, Color edge, int order, Vector3 pos = default, bool shadow = true, string name = "box", float bw = .03f, bool stone = true)
        {
            var b = new Box { bw = bw, stone = stone }; b.t = Gfx.Go(name, parent, pos).transform;
            b.shadow = Gfx.Spr(b.t, null, Pal.Shadow, order, new Vector3(.06f, -.06f, 0), "shadow"); b.shadow.drawMode = SpriteDrawMode.Sliced; b.shadow.enabled = shadow;
            b.fill = Gfx.Spr(b.t, null, Face(fill), order + 2, default, "fill"); b.fill.drawMode = SpriteDrawMode.Sliced;
            bool plain = !stone || Mathf.Min(size.x, size.y) < PlainBelow;
            b.edge = Gfx.Spr(b.t, null, plain ? edge : EdgeTint(edge), order + 1, default, "edge"); b.edge.drawMode = SpriteDrawMode.Tiled;
            b.Resize(size); return b;
        }

        public static SpriteRenderer Rect(Transform p, Vector2 size, Color c, int order, Vector3 pos = default, string name = "rect")
        { var s = Gfx.Spr(p, Gfx.Pixel(), c, order, pos, name); s.transform.localScale = new Vector3(size.x, size.y, 1); return s; }
        public static SpriteRenderer Disc(Transform p, float d, Color c, int order, Vector3 pos = default, string name = "disc")
        { var s = Gfx.Spr(p, Gfx.Disc(), c, order, pos, name); s.transform.localScale = Vector3.one * d; return s; }
        public static SpriteRenderer Diamond(Transform p, float size, Color c, int order, Vector3 pos = default, string name = "dia")
        { var s = Rect(p, Vector2.one * size, c, order, pos, name); s.transform.localEulerAngles = new Vector3(0, 0, 45); return s; }
        public static SpriteRenderer Ring(Transform p, float d, Color c, int order, Vector3 pos = default, string name = "ring")
        { var s = Gfx.Spr(p, Gfx.Ring(), c, order, pos, name); s.transform.localScale = Vector3.one * d; return s; }

        // 색 타일 + 첫 글자 (유물 아이콘 / 폴백 몬스터 아이콘). 루트를 돌려 줌.
        public static Transform LetterTile(Transform p, float size, Color col, string letter, int order, Vector3 pos = default, bool disc = false)
        {
            var g = Gfx.Go("tile", p, pos).transform;
            if (disc) Disc(g, size, col, order, default, "face");
            else { var s = Gfx.Spr(g, Cut(true), col, order, default, "face"); s.drawMode = SpriteDrawMode.Sliced; s.size = Vector2.one * size; }
            Gfx.Text(g, letter, size * .62f, Pal.Pip, order + 1, new Vector3(0, -size * .02f, 0), TextAnchor.MiddleCenter, "letter");
            return g;
        }

        // 점선 직사각형 (슬롯 빈 칸). 부모를 돌려 줌; Recolor로 색 바꿈
        public static Transform Dashed(Transform p, Vector2 size, Color col, int order, Vector3 pos = default, float dash = .12f, float gap = .08f)
        {
            var g = Gfx.Go("dashed", p, pos).transform;
            for (int side = 0; side < 4; side++)
            {
                bool horiz = side < 2; float len = horiz ? size.x : size.y; int n = Mathf.Max(1, Mathf.RoundToInt(len / (dash + gap)));
                float step = len / n;
                for (int i = 0; i < n; i++)
                {
                    float u = -len / 2 + step * (i + .5f), off = (side % 2 == 0 ? -1 : 1) * (horiz ? size.y : size.x) / 2;
                    Rect(g, horiz ? new Vector2(dash, .03f) : new Vector2(.03f, dash), col, order, horiz ? new Vector3(u, off, 0) : new Vector3(off, u, 0), "d");
                }
            }
            return g;
        }
        public static void Recolor(Transform g, Color c) { foreach (var s in g.GetComponentsInChildren<SpriteRenderer>(true)) s.color = c; }

        // ── 글 ──
        // 월드 글자 너비 근사 (한글 전각 = 1em, 영문/숫자 .56em, 공백 .3em)
        public static float CharW(char c, float size) => (c == ' ' ? .3f : c < 128 ? .56f : 1f) * size;
        public static float TextW(string s, float size) { float w = 0; for (int i = 0; i < s.Length; i++) w += CharW(s[i], size); return w; }
        // 줄바꿈: 띄어쓰기 단위로 끊는다(한글 낱말도 가운데서 자르지 않음). 낱말 하나가 한 줄보다 길 때만 글자 단위.
        // 리치 텍스트 태그(<color=…> 등)는 너비 0으로 세고 가운데서 끊지 않는다. 닫는 문장부호는 줄 머리에 오지 않게 붙인다.
        public static string Wrap(string s, float size, float maxW)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            var sb = new StringBuilder(); float w = 0; int lastSp = -1;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<') { int e = TagEnd(s, i); if (e > i) { sb.Append(s, i, e - i + 1); i = e; continue; } }
                if (c == '\n') { TrimEnd(sb); sb.Append('\n'); w = 0; lastSp = -1; continue; }
                if (c == ' ') { if (w == 0) continue; lastSp = sb.Length; sb.Append(c); w += CharW(c, size); continue; }
                float cw = CharW(c, size);
                if (w + cw > maxW && w > 0 && !NoHead(c))
                {
                    if (lastSp >= 0) { sb[lastSp] = '\n'; w = VisW(sb, lastSp + 1, size); }
                    else { sb.Append('\n'); w = 0; }
                    lastSp = -1;
                }
                sb.Append(c); w += cw;
            }
            TrimEnd(sb); return sb.ToString();
        }
        static bool NoHead(char c) => c == '.' || c == ',' || c == ')' || c == '%' || c == ':' || c == '·';
        static void TrimEnd(StringBuilder sb) { while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--; }
        // s[i]=='<' 에서 시작하는 리치 텍스트 태그의 끝('>') 위치, 태그가 아니면 -1
        static int TagEnd(string s, int i)
        {
            int e = s.IndexOf('>', i); if (e < 0 || e - i > 24) return -1;
            string t = s.Substring(i + 1, e - i - 1).TrimStart('/');
            return t.StartsWith("color") || t.StartsWith("size") || t == "b" || t == "i" ? e : -1;
        }
        static float VisW(StringBuilder sb, int from, float size)
        {
            float w = 0;
            for (int k = from; k < sb.Length; k++)
            {
                if (sb[k] == '<') { int e = k; while (e < sb.Length && sb[e] != '>') e++; if (e < sb.Length && e - k <= 24) { k = e; continue; } }
                w += CharW(sb[k], size);
            }
            return w;
        }
        public const float LineK = 4f / 3;   // 줄 높이 = 글자 크기 × LineK × lineSpacing (물마루 24px 글자 = 32px 줄)
        // maxH 안에 들어올 때까지 글자를 줄인다 (minSize까지). size에 쓴 크기를 돌려준다.
        public static string WrapFit(string s, ref float size, float maxW, float maxH, float minSize, float spacing = 1f)
        {
            while (true)
            {
                var w = Wrap(s, size, maxW);
                if (Lines(w) * size * LineK * spacing <= maxH || size <= minSize + .001f) return w;
                size = Mathf.Max(minSize, size - .01f);
            }
        }
        // 설명 글 (TextMesh)에 크기·줄간격을 입힌다. 기준 글자 크기 base로 만든 TextMesh를 size로 비례 축소.
        public static void SetDesc(TextMesh t, string wrapped, float baseSize, float size, float spacing = DescSpacing)
        {
            Set(t, wrapped); t.lineSpacing = spacing; t.transform.localScale = Vector3.one * (size / baseSize);
        }
        public const float DescSpacing = 1.125f;   // 24px 글자 줄 간격 36px (글자 + 12)
        public static float DescH(string wrapped, float size, float spacing) => size * (1 + (Lines(wrapped) - 1) * LineK * spacing);
        // 설명 글을 24px 격자 그대로 칸(maxW x maxH)에 넣는다: 줄 간격 36 → 32px 순으로 줄이고, 그래도 넘칠 때만 비율 축소. 쓴 높이를 돌려준다
        public static float DescFit(TextMesh t, string s, float maxW, float maxH, float baseSz = Ds.T24)   // baseSz: t 를 만든 글자 크기 (호버 카드는 36)
        {
            float sz = baseSz, sp = DescSpacing; string w = Wrap(s, sz, maxW);
            if (DescH(w, sz, sp) > maxH + .001f) sp = 1f;
            if (DescH(w, sz, sp) > maxH + .001f) w = WrapFit(s, ref sz, maxW, maxH, .16f, sp);   // shortcut: 32px 줄로도 넘치는 긴 설명은 글자를 비율로 줄인다(12px 격자를 벗어남), 칸 그림을 키우면 없앤다
            SetDesc(t, w, baseSz, sz, sp); return DescH(w, sz, sp);
        }

        // ── 아이템 설명 가독성: 문장마다 줄을 나누고, 끝의 (조건)은 따로 한 줄에 흐리게, 숫자는 금색으로 ──
        public const string NumHex = "#ffc94a", NoteHex = "#a79cc4";
        static readonly System.Text.RegularExpressions.Regex NumRx = new System.Text.RegularExpressions.Regex(@"[+\-−×]?\d+(?:\.\d+)?(?:[/~]\d+)?%?");
        public static string Desc(string s, bool notes = true)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            if (s.IndexOf('<') >= 0) return s;   // 이미 꾸민 글
            var lines = s.Replace(". ", ".\n").Split('\n'); var sb = new StringBuilder();
            for (int li = 0; li < lines.Length; li++)
            {
                string l = lines[li].Trim();
                int p = l.LastIndexOf(" (");
                if (p > 0 && l.EndsWith(")") && l.IndexOf(')', p) == l.Length - 1) l = l.Substring(0, p) + "\n" + l.Substring(p + 1);   // 끝의 (조건) → 다음 줄
                if (li > 0) sb.Append('\n');
                // 괄호 밖 숫자는 금색, 괄호 안은 통째로 흐리게
                int depth = 0, segStart = 0;
                for (int i = 0; i <= l.Length; i++)
                {
                    char c = i < l.Length ? l[i] : '\0';
                    if (i == l.Length || (c == '(' && depth == 0))
                    {
                        if (i > segStart) sb.Append(NumRx.Replace(l.Substring(segStart, i - segStart), m => "<color=" + NumHex + ">" + m.Value + "</color>"));
                        if (i == l.Length) break;
                        int e = l.IndexOf(')', i); if (e < 0) e = l.Length - 1;
                        string inner = l.Substring(i, e - i + 1);
                        sb.Append(notes ? "<color=" + NoteHex + ">" + inner + "</color>" : inner);
                        i = e; segStart = e + 1;
                    }
                }
            }
            return sb.ToString();
        }
        // 유물 부제 줄: 등급 · 대표 빌드 (예: "희귀 · 모으기")
        public static string RelicSub(RelicDef d)
        {
            if (d == null) return "유물";
            if (d.id.StartsWith("die_")) return "임시 주사위";
            if (d.id.StartsWith("boon_")) return "축복";
            int r = Rules.Rarity(d.id); string rn = r >= 0 && r < Rules.RarityName.Length ? Rules.RarityName[r] : "";
            return "유물 · " + rn + (string.IsNullOrEmpty(d.tag) ? "" : " · " + d.tag);
        }
        public static string Fit(string s, float size, float maxW)
        {
            if (TextW(s, size) <= maxW) return s;
            float w = CharW('…', size); int i = 0; for (; i < s.Length && w + CharW(s[i], size) <= maxW; i++) w += CharW(s[i], size);
            return s.Substring(0, i) + "…";
        }
        public static int Lines(string s) { int n = 1; for (int i = 0; i < s.Length; i++) if (s[i] == '\n') n++; return n; }
        public static void Set(TextMesh t, string s) { if (t.text != s) Gfx.SetText(t, s); }
        public static string Num(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        public static string First(string s) => string.IsNullOrEmpty(s) ? "?" : s.Substring(0, 1);

        // 몬스터 스탯 한 줄 (체력 14 · 공격 4 · 3턴마다 · 방어도 3). 층 보정 반영한 Mon으로.
        public static string StatLine(Mon m)
        {
            var d = m.Def; var sb = new StringBuilder("체력 " + m.max);
            if (m.atk > 0) sb.Append(" · 공격 " + m.atk);
            sb.Append(" · " + m.every + "턴마다");
            if (m.armor > 0) sb.Append(" · 방어도 " + m.armor);
            if (m.heal > 0) sb.Append(" · 회복 " + m.heal);
            return sb.ToString();
        }
        // 폴백 아이콘 색 (그림이 없을 때만 보이는 임시색, 팔레트 토큰)
        public static Color MonColor(string id)
        {
            switch (id)
            {
                case "slime": case "slimelet": case "split": return Pal.Green;
                case "bat": case "hexer": case "rune": case "lich": case "warlock": case "witch": case "archmage": case "wraith": return Pal.Violet;
                case "shade": case "jailer": case "runeknight": case "warden": return Pal.Blue;
                case "ghoul": return Pal.Green;
                case "imp": case "bomb": return Pal.Red;
                case "skel": return Pal.Ivory;
                case "priest": return Pal.Blue;
                default: return Pal.Gold;
            }
        }

        // 눈이 보이는 2D 주사위 (타이틀 장식용)
        public class Die2D
        {
            public Transform t; public Transform body; SpriteRenderer[] pips = new SpriteRenderer[9]; public int v = 1;
            static readonly int[][] P = { null, new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 } };
            public Die2D(Transform parent, float size, int order, Vector3 pos)
            {
                t = Gfx.Go("die", parent, pos).transform; body = Gfx.Go("body", t).transform;
                var sh = Gfx.Panel(body, Vector2.one * size, Pal.Shadow, order, new Vector3(.06f, -.09f, 0), 18); sh.name = "shadow";
                Gfx.Panel(body, Vector2.one * size, Pal.Dark(Pal.Ivory), order + 1, default, 18);
                Gfx.Panel(body, Vector2.one * (size - .08f), Pal.Ivory, order + 2, new Vector3(0, .02f, 0), 16);
                for (int i = 0; i < 9; i++) pips[i] = Disc(body, size * .17f, Pal.Pip, order + 3, new Vector3((i % 3 - 1) * size * .27f, (1 - i / 3) * size * .27f, 0), "pip");
                Set(1);
            }
            public void Set(int val) { v = val; for (int i = 0; i < 9; i++) pips[i].enabled = Array.IndexOf(P[val], i) >= 0; }
        }
    }

    // 클릭·호버 버튼. 면/테두리/섀도는 Box, 내용물은 root 아래에 붙인다. Tick(마우스, 입력가능, dt)을 매 프레임 불러 준다.
    public class Btn
    {
        public Transform root; public Ui.Box box; public Vector2 center, size; public Func<bool> enabled; public Action click;
        public Color face, edge;
        public float hoverScale = 1.04f, hoverLift, pulseAmp, pulsePeriod = 1.2f, scaleX = 1;
        public Vector3 offPos; public float offRot;
        public SpriteRenderer gemLit, gemGlow; public Vector3 gemAt; public Color gemCol; public float gemBoost;   // 카드 틀 보석 광원 (UiLit _DkGem): gemAt = root 기준 보석 자리, gemBoost 0..1 = 강조 (나온 카드·고른 카드)
        static MaterialPropertyBlock gemMpb;
        public Action<float> hoverFx; public bool forceHot; float hk;   // hoverFx: 호버 전환 0..1 (0.15초, 부드럽게)로 카드 내용 배치를 바꾼다. forceHot = 마우스 없이 호버 상태 유지 (고른 카드)
        public bool Hover, Pressed; public float held; public int order;   // held: 이번에 누르고 있던 시간(초)
        SpriteRenderer mask; Vector3 basePos; float sc = 1, lift, shake, flash; bool down, wasHot;
        static readonly Color MaskCol = new Color(21 / 255f, 17 / 255f, 31 / 255f, .6f);

        public Btn(Transform parent, Vector2 center, Vector2 size, Color face, Color edge, int order, string name = "btn", bool shadow = true)
        {
            this.center = center; this.size = size; this.face = face; this.edge = edge; this.order = order; basePos = center;
            root = Gfx.Go(name, parent, center).transform;
            box = Ui.MakeBox(root, size, face, edge, order, default, shadow);
            mask = Gfx.Spr(root, Ui.Cut(Mathf.Min(size.x, size.y) < 1f), MaskCol, order + 9, default, "mask"); mask.drawMode = SpriteDrawMode.Sliced; mask.size = size; mask.enabled = false;
        }
        // 보석 자리 고정 점광원: 느리게 맥동(2.6초), 마우스가 올라가면 조금, 강조(gemBoost)면 더 밝게. gemGlow = 보석 위 가산 후광 (사용자 2026-12-24)
        void GemLight(bool hot)
        {
            gemMpb ??= new MaterialPropertyBlock(); gemLit.GetPropertyBlock(gemMpb);
            var p = root.TransformPoint(gemAt); float s = root.lossyScale.y, pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6.2832f / 2.6f);
            if (gemGlow) gemGlow.color = new Color(gemCol.r, gemCol.g, gemCol.b, .3f + .3f * pulse + (hot ? .1f : 0) + .3f * gemBoost);
            gemMpb.SetVector("_DkGem", new Vector4(p.x, p.y, .55f + .35f * pulse + (hot ? .3f : 0) + .7f * gemBoost, 3.6f * s));
            gemMpb.SetVector("_DkGemCol", new Vector4(gemCol.r, gemCol.g, gemCol.b, 1));
            gemLit.SetPropertyBlock(gemMpb);
        }
        public TextMesh Label(string s, float sz, Color c, Vector3 pos, TextAnchor a = TextAnchor.MiddleCenter, int add = 3) => Gfx.TextS(root, s, sz, c, order + add, pos, a);
        public void Deny() { shake = .3f; flash = 1; }

        public void Tick(Vector2 m, bool live, float dt)
        {
            bool en = live && (enabled == null || enabled());
            Hover = live && Mathf.Abs(m.x - center.x) <= size.x / 2 && Mathf.Abs(m.y - center.y) <= size.y / 2;
            bool hot = Hover && en;
            if (hot && !wasHot) Ui.Snd("ui_hover");
            wasHot = hot;
            if (hot && Input.GetMouseButtonDown(0)) { down = true; held = 0; }
            if (!live) down = false;
            Pressed = down && hot && Input.GetMouseButton(0); if (Pressed) held += dt;
            if (down && Input.GetMouseButtonUp(0)) { down = false; if (hot) { Ui.Snd("ui_click"); click?.Invoke(); } }
            float k = 1 - Mathf.Exp(-20 * dt);
            sc += ((hot && !Pressed ? hoverScale : 1) - sc) * k; lift += ((hot ? hoverLift : 0) - lift) * k;
            if (shake > 0) shake -= dt; if (flash > 0) flash = Mathf.Max(0, flash - dt * 3);
            float pulse = pulseAmp > 0 ? pulseAmp * Mathf.Sin(Time.unscaledTime * 6.2832f / pulsePeriod) : 0;
            float s = sc * (1 + pulse);
            root.localScale = new Vector3(s * scaleX, s, 1);
            root.localPosition = basePos + offPos + new Vector3(shake > 0 ? Mathf.Sin(shake * 90) * .07f * Mathf.Clamp01(shake / .3f) : 0, Pressed ? -.04f : lift, 0);
            root.localEulerAngles = new Vector3(0, 0, offRot);
            if (gemLit) GemLight(hot);
            if (hoverFx != null) { hk = Mathf.MoveTowards(hk, Hover || forceHot ? 1 : 0, dt / .15f); hoverFx(hk * hk * (3 - 2 * hk)); }   // 쓸 수 없는 카드(고유)도 읽을 수 있게 hot 이 아니라 Hover
            var f = Ui.Face(face); if (hot) f = Color.Lerp(f, Pal.Ink, .1f); if (flash > 0) f = Color.Lerp(f, Pal.Red, flash);
            box.fill.color = f; box.SetEdge(hot ? Pal.Gold : (flash > 0 ? Color.Lerp(edge, Pal.Red, flash) : edge));
            if (box.art) box.art.color = flash > 0 ? Color.Lerp(Color.white, Pal.Red, flash * .6f) : Pressed ? new Color(.82f, .8f, .86f) : Color.white;   // 그림 버튼: 누르면 살짝 어둡게, 거부되면 붉게
            else box.shadow.enabled = !Pressed;
            mask.enabled = live && !en;
        }
    }
}
