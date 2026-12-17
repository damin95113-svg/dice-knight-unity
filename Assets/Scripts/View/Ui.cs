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
        public const float LineK = 1.32f;   // 줄 높이 = 글자 크기 × LineK × lineSpacing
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
        public const float DescSpacing = 1.12f;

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
        public Color face, edge;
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
            var f = face; if (hot) f = Color.Lerp(f, Pal.Ink, .1f); if (flash > 0) f = Color.Lerp(f, Pal.Red, flash);
            box.fill.color = f; box.edge.color = hot ? Pal.Gold : (flash > 0 ? Color.Lerp(edge, Pal.Red, flash) : edge);
            box.shadow.enabled = !Pressed; mask.enabled = live && !en;
        }
    }
}
