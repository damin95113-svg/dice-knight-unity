// 인첸트 아이콘 (사용자 2026-12-25 "인첸트별로 아이콘 만들어"): 코드로 찍는 32x32 픽셀 그림 여덟 장 (대장장이 인첸트 화면의 카드).
// 그림 1칸 = 화면 2px (PPU 50, Ds.Px). 색은 Rules.EnchColor 하나에서 밝은 면·그늘을 뽑는다: 왼쪽·위 가장자리는 밝게, 오른쪽·아래는 어둡게, 바깥 1칸은 어두운 외곽선.
// 모양은 칸 중심 (x+.5, y+.5, y는 아래로)에서 원·물방울·다각형·선분 판정으로 정한다. 같은 식의 미리보기 스크립트로 PNG를 뽑아 보고 다듬었다 (수치를 바꾸면 다시 눈으로 확인).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public static class EnchIcon
    {
        public const int N = 32;          // 그림 한 변 (칸)
        public const float Size = N / Ui.AtlasPPU;   // 화면 크기 (유닛) = .64
        const uint Outline = 0x1a1020;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string e)
        {
            if (e == null) return null;
            if (cache.TryGetValue(e, out var sp) && sp) return sp;
            var raw = Raw(e); var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    uint c = raw[y * N + x];   /* raw: 위 줄부터, 0xAARRGGBB. 텍스처는 아래 줄부터 */
                    px[(N - 1 - y) * N + x] = new Color32((byte)((c >> 16) & 255), (byte)((c >> 8) & 255), (byte)(c & 255), (byte)(c >> 24));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return cache[e] = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), Ui.AtlasPPU, 0, SpriteMeshType.FullRect);
        }

        // ── 색 ──
        static uint Mix(uint a, uint b, double k)
        {
            uint o = 0;
            for (int sh = 16; sh >= 0; sh -= 8) { double va = (a >> sh) & 255, vb = (b >> sh) & 255; o |= (uint)Math.Floor(va + (vb - va) * k + .5) << sh; }
            return o;
        }

        // ── 모양 판정 ──
        static bool Circ(double px, double py, double cx, double cy, double r) => (px - cx) * (px - cx) + (py - cy) * (py - cy) <= r * r;
        static bool InPoly(double px, double py, double[] p)
        {
            bool c = false; int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) c = !c;
            }
            return c;
        }
        static double Seg(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, t = ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy); t = Math.Max(0.0, Math.Min(1.0, t));
            double ex = px - (ax + dx * t), ey = py - (ay + dy * t); return Math.Sqrt(ex * ex + ey * ey);
        }
        // 물방울: 아래는 원(cx, cy, r), 위는 tip까지 좁아진다. bend = 끝이 옆으로 휘는 양, pw = 좁아지는 곡선
        static bool Drop(double px, double py, double cx, double tip, double cy, double r, double bend = 0, double pw = 1.25)
        {
            if (py >= cy) return Circ(px, py, cx, cy, r);
            if (py < tip) return false;
            double t = (py - tip) / (cy - tip); return Math.Abs(px - (cx + bend * (1 - t) * (1 - t))) <= r * Math.Pow(t, pw);
        }
        // 방패 (위는 반듯, 아래는 둥글게 모인다). g = 안으로 들인 칸 수
        static bool Shield(double qx, double qy, double g)
        {
            if (qy < 3.5 + g) return false;
            double hw = 11.5 - g;
            if (qy > 14) { double t = (qy - 14) / (29.5 - g * 1.6 - 14); hw = t < 1 ? hw * Math.Sqrt(Math.Max(0.0, 1 - t * t)) : -1; }
            return Math.Abs(qx - 16) <= hw;
        }
        static readonly double[] Bolt = { 20.5, 1, 7, 17.5, 14, 17.5, 10, 31, 25, 12.5, 17.5, 12.5, 24, 1 };
        static readonly double[] Head = { 30, 2, 15, 5, 19.5, 9, 23, 12.5, 27, 17 };
        static readonly double[] Dagger = { 29, 3, 17.2, 20.2, 11.8, 14.8 };
        static readonly double[] FletchA = { 11, 21, 5, 27, 0.5, 27, 6.5, 21 }, FletchB = { 11, 21, 5, 27, 5, 31.5, 11, 25.5 };

        // 칸 하나: '.' 빈 칸 · 'b' 몸 (가장자리 자동 명암) · 'c' 속/둘째 색 · 'w' 반짝임 · 'k' 그늘 · 'm' 살짝 밝은 면
        static char Cell(string e, int x, int y)
        {
            double px = x + .5, py = y + .5;
            switch (e)
            {
                case "poison":   // 독 방울 + 거품 둘
                    if (Circ(px, py, 25.5, 7.5, 2.6) || Circ(px, py, 27.5, 14.5, 1.6)) return 'c';
                    if (!Drop(px, py, 14.5, 2.5, 19.5, 9.6)) return '.';
                    if (Circ(px, py, 14.5, 19.5, 7.6) && !Circ(px, py, 12.3, 17.3, 7.4)) return 'k';   // 오른쪽 아래 안쪽 그늘
                    if (Circ(px, py, 10.5, 17, 1.6) || Circ(px, py, 9.8, 20.6, .8)) return 'w';
                    return 'b';
                case "confuse":   // 소용돌이 (아르키메데스 나선, 굵기 3칸)
                    {
                        double dx = px - 16, dy = py - 16, r = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(-dy, dx);
                        if (a < 0) a += 2 * Math.PI;
                        double best = 99.0;
                        for (int k = 0; k < 3; k++)
                        {
                            double th = a + 2 * Math.PI * k;
                            if (th < 1.2 || th > 15.3) continue;
                            best = Math.Min(best, Math.Abs(r - 0.95 * th));
                        }
                        if (best > 1.5)   // 양 끝은 둥글게
                            for (int k = 0; k < 2; k++)
                            {
                                double th = k == 0 ? 1.2 : 15.3, rr = 0.95 * th, ex = 16 + rr * Math.Cos(th), ey = 16 - rr * Math.Sin(th);
                                if (Circ(px, py, ex, ey, 1.5)) best = 0;
                            }
                        return best <= 1.5 ? 'b' : '.';
                    }
                case "fire":   // 불꽃 (큰 혀 + 양옆 작은 혀) + 밝은 속불
                    if (!(Drop(px, py, 16, 1.5, 20.5, 9.6, 3.5, 1.15) || Drop(px, py, 9.5, 9.5, 21.5, 5.2, -2.5, 1.2) || Drop(px, py, 23.5, 11.5, 22, 4.2, 2.0, 1.2))) return '.';
                    if (Drop(px, py, 16, 16.5, 25, 3.2, 1.0, 1.1)) return 'w';
                    if (Drop(px, py, 16, 10.5, 23.5, 5.8, 2.0, 1.15)) return 'c';
                    return 'b';
                case "dark":   // 초승달 + 별 셋
                    {
                        double sx = Math.Abs(px - 25), sy = Math.Abs(py - 8);
                        if (sx + sy <= 2.6 && (sx < .6 || sy < .6 || sx + sy <= 1.2)) return 'c';
                        if (Math.Abs(px - 27.5) + Math.Abs(py - 18.5) <= 1.2) return 'c';
                        if (Math.Abs(px - 20.5) + Math.Abs(py - 14.5) <= 1.2) return 'c';
                        if (Circ(px, py, 14.5, 16.5, 12.2) && !Circ(px, py, 20.5, 12.5, 10.6))
                        {
                            if (Circ(px, py, 9, 22, 1.7) || Circ(px, py, 13.5, 25.5, 1.1)) return 'k';   // 달 구덩이
                            return 'b';
                        }
                        return '.';
                    }
                case "bolt":   // 번개
                    return InPoly(px, py, Bolt) ? 'b' : '.';
                case "steel":   // 방패: 테두리 + 십자 띠, 왼쪽 밝고 오른쪽 어둡게
                    if (!Shield(px, py, 0)) return '.';
                    if (!Shield(px, py, 2.6)) return 'b';
                    if (Math.Abs(px - 16) <= 1.5 || Math.Abs(py - 11.5) <= 1.5) return 'c';
                    return px > 16 ? 'k' : 'm';
                case "pierce":   // 화살 (촉 · 대 · 깃)
                    if (InPoly(px, py, Head)) return 'b';
                    if (Seg(px, py, 6.5, 25.5, 21, 11) <= 1.8) return 'c';
                    if (InPoly(px, py, FletchA) || InPoly(px, py, FletchB)) return 'b';
                    return '.';
                case "blade":   // 단검 (오른쪽 위로 선 날 · 가로대 · 자루 · 자루 끝). 날은 등줄기 왼쪽 위가 밝고 오른쪽 아래가 어둡다
                    if (InPoly(px, py, Dagger)) return px + py < 32 ? 'm' : 'b';
                    if (Seg(px, py, 9.5, 14.5, 17.5, 22.5) <= 1.7) return 'c';
                    if (Circ(px, py, 5.5, 26.5, 2.3)) return 'c';
                    if (Seg(px, py, 12.5, 19.5, 7, 25) <= 1.5) return 'k';
                    return '.';
                default: return '.';
            }
        }

        // 32x32, 위 줄부터, 0xAARRGGBB (투명 = 0). Unity 형식을 쓰지 않아 에디터 밖에서도 그대로 돌려 볼 수 있다
        public static uint[] Raw(string e)
        {
            uint bas = Rules.EnchColor(e) & 0xffffffu, white = 0xffffffu;
            uint light = Mix(bas, white, .55), dark = Mix(bas, Outline, .42), mid = Mix(bas, white, .18);
            uint core = e == "fire" ? 0xffe08au : Mix(bas, white, .62), coreDk = Mix(core, Outline, .3), glint = e == "fire" ? 0xfff6d0u : Mix(bas, white, .88);
            var g = new char[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) g[y * N + x] = Cell(e, x, y);
            bool Empty(int x, int y) => x < 0 || y < 0 || x >= N || y >= N || g[y * N + x] == '.';
            var o = new uint[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    char ch = g[y * N + x]; uint c;
                    if (ch == '.')
                    {
                        if (!Empty(x - 1, y) || !Empty(x + 1, y) || !Empty(x, y - 1) || !Empty(x, y + 1)) o[y * N + x] = 0xff000000u | Outline;
                        continue;
                    }
                    bool lit = Empty(x - 1, y) || Empty(x, y - 1), shd = Empty(x + 1, y) || Empty(x, y + 1);   /* 왼쪽·위가 비면 밝게, 오른쪽·아래가 비면 어둡게 */
                    if (ch == 'b') c = lit && !shd ? light : shd && !lit ? dark : bas;
                    else if (ch == 'c') c = e == "pierce" && lit && !shd ? light : shd && !lit ? coreDk : core;
                    else if (ch == 'w') c = glint;
                    else if (ch == 'k') c = dark;
                    else if (ch == 'm') c = mid;
                    else c = bas;
                    o[y * N + x] = 0xff000000u | c;
                }
            return o;
        }
    }
}
