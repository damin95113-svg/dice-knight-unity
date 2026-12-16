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

        public static Vector2 Mouse() { var c = Boot.Cam; return c ? (Vector2)c.ScreenToWorldPoint(Input.mousePosition) : Vector2.zero; }
        public static void Snd(string cue, float pitch = 1, float vol = 1) { var g = Game.I; if (g && g.sfx) g.sfx.Play(cue, pitch, vol); }

        // ── 패널: 하드 섀도 + 테두리 + 면 ──
        public class Box
        {
            public Transform t; public SpriteRenderer shadow, edge, fill; public Vector2 size; public float bw = .03f;
            public void Resize(Vector2 s)
            {
                size = s; var sp = Cut(Mathf.Min(s.x, s.y) < 1f);
                shadow.sprite = edge.sprite = fill.sprite = sp; shadow.size = edge.size = s; fill.size = s - new Vector2(bw * 2, bw * 2);
            }
        }
        // order, order+1, order+2 를 쓴다. 안쪽 내용은 order+3 이상.
        public static Box MakeBox(Transform parent, Vector2 size, Color fill, Color edge, int order, Vector3 pos = default, bool shadow = true, string name = "box", float bw = .03f)
        {
            var b = new Box { bw = bw }; b.t = Gfx.Go(name, parent, pos).transform;
            b.shadow = Gfx.Spr(b.t, null, Pal.Shadow, order, new Vector3(.06f, -.06f, 0), "shadow"); b.shadow.drawMode = SpriteDrawMode.Sliced; b.shadow.enabled = shadow;
            b.edge = Gfx.Spr(b.t, null, edge, order + 1, default, "edge"); b.edge.drawMode = SpriteDrawMode.Sliced;
            b.fill = Gfx.Spr(b.t, null, fill, order + 2, default, "fill"); b.fill.drawMode = SpriteDrawMode.Sliced;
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
        public static string Wrap(string s, float size, float maxW)
        {
            var sb = new StringBuilder(); float w = 0; int lastSp = -1, lineStart = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\n') { sb.Append(c); w = 0; lastSp = -1; lineStart = sb.Length; continue; }
                float cw = CharW(c, size);
                if (w + cw > maxW && c != ' ')
                {
                    if (lastSp > lineStart && c < 128 && s[i - 1] != ' ')
                    { sb[lastSp] = '\n'; w = 0; for (int k = lastSp + 1; k < sb.Length; k++) w += CharW(sb[k], size); lineStart = lastSp + 1; lastSp = -1; }
                    else { sb.Append('\n'); w = 0; lastSp = -1; lineStart = sb.Length; }
                }
                if (c == ' ') { if (w == 0) continue; lastSp = sb.Length; }
                sb.Append(c); w += cw;
            }
            return sb.ToString();
        }
        public static string Fit(string s, float size, float maxW)
        {
            if (TextW(s, size) <= maxW) return s;
            float w = CharW('…', size); int i = 0; for (; i < s.Length && w + CharW(s[i], size) <= maxW; i++) w += CharW(s[i], size);
            return s.Substring(0, i) + "…";
        }
        public static int Lines(string s) { int n = 1; for (int i = 0; i < s.Length; i++) if (s[i] == '\n') n++; return n; }
        public static void Set(TextMesh t, string s) { if (t.text != s) t.text = s; }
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
        public Color face, edge; public Transform wiggle;
        public float hoverScale = 1.04f, hoverLift, pulseAmp, pulsePeriod = 1.2f, scaleX = 1;
        public Vector3 offPos; public float offRot;
        public bool Hover, Pressed; public int order;
        SpriteRenderer mask; Vector3 basePos; float sc = 1, lift, shake, flash; bool down, wasHot;
        static readonly Color MaskCol = new Color(21 / 255f, 17 / 255f, 31 / 255f, .6f);

        public Btn(Transform parent, Vector2 center, Vector2 size, Color face, Color edge, int order, string name = "btn", bool shadow = true)
        {
            this.center = center; this.size = size; this.face = face; this.edge = edge; this.order = order; basePos = center;
            root = Gfx.Go(name, parent, center).transform;
            box = Ui.MakeBox(root, size, face, edge, order, default, shadow);
            mask = Gfx.Spr(root, Ui.Cut(Mathf.Min(size.x, size.y) < 1f), MaskCol, order + 9, default, "mask"); mask.drawMode = SpriteDrawMode.Sliced; mask.size = size; mask.enabled = false;
        }
        public TextMesh Label(string s, float sz, Color c, Vector3 pos, TextAnchor a = TextAnchor.MiddleCenter, int add = 3) => Gfx.TextS(root, s, sz, c, order + add, pos, a);
        public void Deny() { shake = .3f; flash = 1; }
        public void SetCenter(Vector2 c) { center = c; basePos = c; }

        public void Tick(Vector2 m, bool live, float dt)
        {
            bool en = live && (enabled == null || enabled());
            Hover = live && Mathf.Abs(m.x - center.x) <= size.x / 2 && Mathf.Abs(m.y - center.y) <= size.y / 2;
            bool hot = Hover && en;
            if (hot && !wasHot) Ui.Snd("ui_hover");
            wasHot = hot;
            if (hot && Input.GetMouseButtonDown(0)) down = true;
            if (!live) down = false;
            Pressed = down && hot && Input.GetMouseButton(0);
            if (down && Input.GetMouseButtonUp(0)) { down = false; if (hot) { Ui.Snd("ui_click"); click?.Invoke(); } }
            float k = 1 - Mathf.Exp(-20 * dt);
            sc += ((hot && !Pressed ? hoverScale : 1) - sc) * k; lift += ((hot ? hoverLift : 0) - lift) * k;
            if (shake > 0) shake -= dt; if (flash > 0) flash = Mathf.Max(0, flash - dt * 3);
            float pulse = pulseAmp > 0 ? pulseAmp * Mathf.Sin(Time.unscaledTime * 6.2832f / pulsePeriod) : 0;
            float s = sc * (1 + pulse);
            root.localScale = new Vector3(s * scaleX, s, 1);
            root.localPosition = basePos + offPos + new Vector3(shake > 0 ? Mathf.Sin(shake * 90) * .07f * Mathf.Clamp01(shake / .3f) : 0, Pressed ? -.04f : lift, 0);
            root.localEulerAngles = new Vector3(0, 0, offRot);
            if (wiggle) wiggle.localEulerAngles = new Vector3(0, 0, hot ? 6 * Mathf.Sin(Time.unscaledTime * 10.5f) : 0);
            var f = face; if (hot) f = Color.Lerp(f, Pal.Ink, .1f); if (flash > 0) f = Color.Lerp(f, Pal.Red, flash);
            box.fill.color = f; box.edge.color = hot ? Pal.Gold : (flash > 0 ? Color.Lerp(edge, Pal.Red, flash) : edge);
            box.shadow.enabled = !Pressed; mask.enabled = live && !en;
        }
    }
}
