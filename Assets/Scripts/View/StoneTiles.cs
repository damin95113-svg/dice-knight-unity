// 3D 바위 블록 바닥 타일 (사용자 2026-12-19, 시안 ArtConcepts/tile3d/mock_v2.png).
// 런타임에 3D 메시(어두운 심 + 옆면 바위 판 + 갈라진 이끼 윗면 + 자갈)를 저해상도로 찍어 스프라이트로 굽는다.
// 픽셀 외곽선(깊이 차), 윗면 모서리 밝은 선(법선 차), 이끼 얼룩은 읽어 온 픽셀에서 CPU로 처리한다.
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public static class StoneTiles
    {
        public const float Width = 1.22f;                      // 화면에서 윗면 가로 (줄 간격 1.38 안에 옆면까지 들어가게)
        const float PITCH = 58f, S = .46f, HT = .38f, Foot = 2 * S;
        const int PxW = 42;                                    // 윗면 가로 픽셀 (화면 1유닛 ≈ 34px → 화면 픽셀 3배)
        const int Variants = 8;
        static Sprite[] cache;
        static System.Random rng; static float R() => (float)rng.NextDouble();

        // 정해진 칸에 늘 같은 모양이 오게: 열·줄·층으로 고른다
        public static Sprite Pick(int c, int r, int stage)
        {
            if (cache == null) cache = Bake();
            return cache[(int)((uint)(c * 7 + r * 13 + stage * 5 + 3) % Variants)];
        }

        static readonly Color[] TopC = { Gfx.Hex(0x8f9389), Gfx.Hex(0x898d83), Gfx.Hex(0x969a8f) }, SideC = { Gfx.Hex(0x46454e), Gfx.Hex(0x3f3e47), Gfx.Hex(0x4d4c55) };
        static readonly Color CoreC = Gfx.Hex(0x2c2b33), ScratchC = Gfx.Hex(0x1e1d24), DentC = Gfx.Hex(0x6b6e66), OutlineC = Gfx.Hex(0x0b0814);
        static Color PickC(Color[] a) => a[(int)(R() * a.Length) % a.Length];

        // ───── 메시 조립 (면마다 꼭짓점을 따로 둬서 각진 그늘) ─────
        static readonly List<Vector3> V = new List<Vector3>(), Nm = new List<Vector3>(); static readonly List<Color> Cl = new List<Color>();
        static Matrix4x4 M = Matrix4x4.identity;
        static void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 hint, Color col)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); c = M.MultiplyPoint3x4(c); hint = M.MultiplyVector(hint);
            var n = Vector3.Cross(b - a, c - a); if (Vector3.Dot(n, hint) < 0) { n = -n; var t = b; b = c; c = t; }
            n.Normalize(); V.Add(a); V.Add(b); V.Add(c); for (int i = 0; i < 3; i++) { Nm.Add(n); Cl.Add(col); }
        }

        static Vector2 Cen(List<Vector2> P) { var s = Vector2.zero; foreach (var q in P) s += q; return s / P.Count; }
        static float Area(List<Vector2> P) { float s = 0; for (int i = 0; i < P.Count; i++) { var a = P[i]; var b = P[(i + 1) % P.Count]; s += a.x * b.y - b.x * a.y; } return Mathf.Abs(s / 2); }
        // 볼록 다각형을 직선(점 p, 방향 d)의 한쪽만 남긴다
        static List<Vector2> Clip(List<Vector2> P, Vector2 p, Vector2 d, float side)
        {
            var o = new List<Vector2>(); float F(Vector2 q) => side * ((q.x - p.x) * d.y - (q.y - p.y) * d.x);
            for (int i = 0; i < P.Count; i++)
            {
                var a = P[i]; var b = P[(i + 1) % P.Count]; float fa = F(a), fb = F(b);
                if (fa >= 0) o.Add(a);
                if (fa * fb < 0) o.Add(Vector2.Lerp(a, b, fa / (fa - fb)));
            }
            return o;
        }
        // 볼록 다각형을 안쪽으로 d 만큼 (변을 밀고 이웃 변과 교차)
        static List<Vector2> Inset(List<Vector2> P, float d)
        {
            int n = P.Count; var c = Cen(P); var lp = new Vector2[n]; var ld = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var a = P[i]; var b = P[(i + 1) % n]; var nr = new Vector2(-(b.y - a.y), b.x - a.x).normalized;
                if (Vector2.Dot(c - a, nr) < 0) nr = -nr; lp[i] = a + nr * d; ld[i] = b - a;
            }
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                int j = (i - 1 + n) % n; var p1 = lp[j]; var d1 = ld[j]; var p2 = lp[i]; var d2 = ld[i]; float den = d1.x * d2.y - d1.y * d2.x;
                if (Mathf.Abs(den) < 1e-6f) { o.Add(p2); continue; }
                float t = ((p2.x - p1.x) * d2.y - (p2.y - p1.y) * d2.x) / den; o.Add(p1 + d1 * t);
            }
            return o;
        }
        // 귀퉁이 깨짐: 꼭짓점 하나를 비스듬히 잘라 낸다
        static List<Vector2> Chip(List<Vector2> P)
        {
            int i = (int)(R() * P.Count) % P.Count; var q = P[i]; var a = P[(i + P.Count - 1) % P.Count]; var b = P[(i + 1) % P.Count];
            var o = new List<Vector2>(P); o.RemoveAt(i); o.Insert(i, q + (b - q) * (.12f + R() * .14f)); o.Insert(i, q + (a - q) * (.12f + R() * .14f)); return o;
        }

        // 모서리를 깎은 판: 다각형(x,z)을 y로 h만큼, 윗 모서리 bev 만큼 깎는다. deco면 긁힌 자국·홈.
        static void Slab(List<Vector2> P, float h, float bev, Color col, bool deco)
        {
            var Pi = Inset(P, bev); var c = Cen(P); int n = P.Count;
            float J() => (R() - .5f) * .018f;
            var top = new Vector3[n]; var mid = new Vector3[n]; var bot = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                top[i] = new Vector3(Pi[i].x, h, Pi[i].y); mid[i] = new Vector3(P[i].x, h - bev * .9f + J(), P[i].y);
                bot[i] = new Vector3(P[i].x * .97f + c.x * .03f, 0, P[i].y * .97f + c.y * .03f);
            }
            var tc = Cen(Pi); var tcen = new Vector3(tc.x, h, tc.y);
            for (int i = 0; i < n; i++) Tri(tcen, top[i], top[(i + 1) % n], Vector3.up, col);
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n; var m = new Vector3((P[i].x + P[k].x) / 2 - c.x, 0, (P[i].y + P[k].y) / 2 - c.y); var hc = new Vector3(m.x, .9f, m.z);
                Tri(top[i], top[k], mid[k], hc, col); Tri(top[i], mid[k], mid[i], hc, col);
                Tri(mid[i], mid[k], bot[k], m, col); Tri(mid[i], bot[k], bot[i], m, col);
            }
            if (!deco) return;
            int ns = R() < .55f ? 1 + (int)(R() * 2) : 0;
            for (int s = 0; s < ns; s++)
            {
                var a = Pi[(int)(R() * n) % n]; var b = Pi[(int)(R() * n) % n]; if (a == b) continue;
                var p1 = tc + (a - tc) * .7f; var p2 = tc + (b - tc) * .35f; var dir = p2 - p1; if (dir.magnitude < .15f) continue;
                var w = new Vector2(-dir.y, dir.x).normalized * .014f; float y = h + .006f;
                Vector3 Q(Vector2 v) => new Vector3(v.x, y, v.y);
                Tri(Q(p1 - w), Q(p2 - w), Q(p2 + w), Vector3.up, ScratchC); Tri(Q(p1 - w), Q(p2 + w), Q(p1 + w), Vector3.up, ScratchC);
            }
            if (R() < .4f)
            {
                var a = Pi[(int)(R() * n) % n]; var p = tc + (a - tc) * (.3f + R() * .35f); float rr = .03f + R() * .03f;
                Hex(p, rr, h + .007f, ScratchC); Hex(p + new Vector2(rr, rr) * .25f, rr * .62f, h + .009f, DentC);
            }
        }
        static void Hex(Vector2 p, float r, float y, Color col)
        {
            var cn = new Vector3(p.x, y, p.y);
            for (int i = 0; i < 6; i++) { float a0 = i * Mathf.PI / 3, a1 = a0 + Mathf.PI / 3; Tri(cn, cn + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), cn + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r), Vector3.up, col); }
        }
        static List<Vector2> Sq(float s) => new List<Vector2> { new Vector2(-s, -s), new Vector2(s, -s), new Vector2(s, s), new Vector2(-s, s) };

        // 바위 기둥 한 칸 (원점 기준, 윗면 높이 ≈ HT+.02)
        static void Block()
        {
            var at = Matrix4x4.identity;
            M = Matrix4x4.Translate(new Vector3(0, -.03f, 0)); Slab(Inset(Sq(S), .04f), HT, .002f, CoreC, false);
            // 윗면: 네 귀를 깎은 사각형을 0~2번 가른다
            var sq = Sq(S); var first = new List<Vector2>();
            for (int i = 0; i < 4; i++) { var q = sq[i]; var pv = sq[(i + 3) % 4]; var nx = sq[(i + 1) % 4]; first.Add(q + (pv - q) * (.05f + R() * .08f)); first.Add(q + (nx - q) * (.05f + R() * .08f)); }
            var pieces = new List<List<Vector2>> { first }; int splits = new[] { 0, 1, 1, 2 }[(int)(R() * 4) % 4];
            for (int k = 0; k < splits; k++)
            {
                pieces.Sort((a, b) => Area(b).CompareTo(Area(a))); var P = pieces[0]; pieces.RemoveAt(0); var cc = Cen(P); List<Vector2> A, B; int tries = 0;
                do
                {
                    var p = cc + new Vector2(R() - .5f, R() - .5f) * .3f; float an = (R() < .5f ? 0 : Mathf.PI / 2) + (R() - .5f) * .9f; var d = new Vector2(Mathf.Cos(an), Mathf.Sin(an));
                    A = Clip(P, p, d, 1); B = Clip(P, p, d, -1);
                } while (Mathf.Min(Area(A), Area(B)) < Area(P) * .25f && ++tries < 12);
                pieces.Add(A); pieces.Add(B);
            }
            foreach (var P in pieces)
            {
                if (P.Count < 3 || Area(P) < .01f) continue;
                var pc = Cen(P); var G = Inset(P, .018f); if (R() < .5f) G = Chip(G);
                var loc = new List<Vector2>(); foreach (var q in G) loc.Add(q - pc);
                M = Matrix4x4.TRS(new Vector3(pc.x, HT - .11f + (R() - .5f) * .02f, pc.y), Quaternion.Euler((R() - .5f) * 3f, 0, (R() - .5f) * 3f), Vector3.one);
                Slab(loc, .13f + R() * .03f, .045f, PickC(TopC), true);
            }
            // 옆면 바위 판: 네 면마다 2~3장, 위아래 들쭉날쭉. 판의 y가 바깥(n), z가 아래(dn)
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2; var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var t = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)); var dn = Vector3.Cross(t, n);
                int m = 2 + (int)(R() * 2); var cuts = new List<float> { -S - .02f }; for (int i = 1; i < m; i++) cuts.Add(-S + 2 * S * i / m + (R() - .5f) * .14f); cuts.Add(S + .02f);
                for (int i = 0; i < m; i++)
                {
                    float u0 = cuts[i] + .012f, u1 = cuts[i + 1] - .012f, uc = (u0 + u1) / 2;
                    float t0 = .1f + R() * .05f, t1 = .1f + R() * .05f, b0 = HT * (.85f + R() * .25f), b1 = HT * (.85f + R() * .25f), bm = Mathf.Max(b0, b1) + R() * .05f;
                    var P = new List<Vector2> { new Vector2(u0 - uc, t0), new Vector2(u1 - uc, t1), new Vector2(u1 - uc, b1), new Vector2(0, bm), new Vector2(u0 - uc, b0) }; if (R() < .6f) P = Chip(P);
                    var basis = new Matrix4x4(t, n, dn, new Vector4(0, 0, 0, 1));
                    var org = n * (S - .07f + R() * .03f) + t * uc + Vector3.up * HT;
                    M = Matrix4x4.Translate(org) * basis * Matrix4x4.Rotate(Quaternion.Euler((R() - .5f) * 6f, 0, (R() - .5f) * 5f));
                    Slab(P, .07f + R() * .06f, .035f, PickC(SideC), false);
                }
            }
            // 자갈
            int np = R() < .6f ? 1 + (int)(R() * 2) : 0;
            for (int i = 0; i < np; i++)
            {
                float r = .04f + R() * .03f; var H6 = new List<Vector2>(); for (int j = 0; j < 6; j++) { float an = j * Mathf.PI / 3 + R() * .3f; H6.Add(new Vector2(Mathf.Cos(an) * r, Mathf.Sin(an) * r * (.7f + R() * .3f))); }
                M = Matrix4x4.TRS(new Vector3((R() - .5f) * .6f, HT + .02f, (R() - .5f) * .6f), Quaternion.Euler(0, R() * 180, 0), Vector3.one);
                Slab(H6, .035f, .015f, PickC(TopC), false);
            }
            M = at;
        }

        // ───── 굽기 ─────
        static Sprite[] Bake()
        {
            rng = new System.Random(1218); var outp = new Sprite[Variants];
            var sh = Shader.Find("Hidden/DiceKnight/StoneBake");
            if (sh == null) { Debug.LogWarning("StoneBake shader missing: flat tiles"); var fb = new Sprite[Variants]; for (int i = 0; i < Variants; i++) fb[i] = Gfx.Pixel(); return fb; }
            var mat = new Material(sh);
            var O = new Vector3(1000, 0, 0);   // 메인 카메라 밖, 이 프레임 안에 지운다
            var cg = new GameObject("StoneBakeCam"); var cam = cg.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.allowMSAA = false;
            cam.transform.rotation = Quaternion.Euler(PITCH, 0, 0); cam.transform.position = O + new Vector3(0, HT * .5f, 0) - cam.transform.forward * 6;
            float near = 4, far = 8; cam.nearClipPlane = near; cam.farClipPlane = far;
            Vector3 light = new Vector3(-4, 6, -2).normalized;   // 왼쪽 위 앞에서 (Unity z+ = 화면 안쪽)
            Shader.SetGlobalVector("_DkLight", new Vector4(light.x, light.y, light.z, 1f)); Shader.SetGlobalVector("_DkAmb", new Vector4(.17f, .14f, .26f, 0));
            Shader.SetGlobalFloat("_DkNear", near); Shader.SetGlobalFloat("_DkFar", far);
            float topY = Mathf.Cos(PITCH * Mathf.Deg2Rad);   // 윗면 법선의 화면 위쪽 성분
            for (int v = 0; v < Variants; v++)
            {
                V.Clear(); Nm.Clear(); Cl.Clear(); Block();
                var tris = new int[V.Count]; for (int i = 0; i < tris.Length; i++) tris[i] = i;
                var mesh = new Mesh(); mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; mesh.SetVertices(V); mesh.SetNormals(Nm); mesh.SetColors(Cl); mesh.SetTriangles(tris, 0);
                var go = new GameObject("StoneBake"); go.transform.position = O; go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                // 화면에 비친 크기에 맞춰 틀을 잡는다 (외곽선 1px 여유)
                float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; var w2c = cam.worldToCameraMatrix;
                foreach (var p in V) { var q = w2c.MultiplyPoint3x4(p + O); x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); }
                float upx = Foot / PxW; int W = Mathf.CeilToInt((x1 - x0) / upx) + 2, H = Mathf.CeilToInt((y1 - y0) / upx) + 2;
                // 틀 중심을 정수 픽셀에 맞춘다 (픽셀 스냅)
                float cx = Mathf.Round((x0 + x1) / 2 / upx) * upx, cy = Mathf.Round((y0 + y1) / 2 / upx) * upx;
                cam.orthographicSize = H * upx / 2; cam.aspect = (float)W / H;
                var c2w = cam.cameraToWorldMatrix; cam.transform.position += c2w.MultiplyVector(new Vector3(cx, cy, 0));
                var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); rt.filterMode = FilterMode.Point; cam.targetTexture = rt;
                Shader.SetGlobalFloat("_DkMode", 0); cam.Render(); var col = Read(rt, W, H);
                Shader.SetGlobalFloat("_DkMode", 1); cam.Render(); var nrm = Read(rt, W, H);
                cam.transform.position -= c2w.MultiplyVector(new Vector3(cx, cy, 0)); cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(go); Object.DestroyImmediate(mesh);
                // 피벗은 그림 가운데: 위아래로 고르게 퍼져 줄 간격(1.38)과 아래 슬롯 사이에 들어간다
                var tex = Post(col, nrm, W, H, topY, v);
                outp[v] = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), PxW / Width);
            }
            Object.DestroyImmediate(cg); Object.DestroyImmediate(mat);
            return outp;
        }
        static Color32[] Read(RenderTexture rt, int W, int H)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
            t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); RenderTexture.active = prev; var px = t.GetPixels32(); Object.DestroyImmediate(t); return px;
        }

        // 깊이 차 → 어두운 외곽선(틈 포함), 윗면 모서리 → 밝은 선, 윗면 → 이끼 얼룩, 옆면 → 옅은 결
        const int DepthEdge = 12;   // 알파 깊이(0~255, 4유닛)로 ≈ .19유닛 이상 떨어지면 외곽선
        static Texture2D Post(Color32[] col, Color32[] nrm, int W, int H, float topY, int seed)
        {
            var o = new Color32[W * H];
            Vector3 N(int i) => new Vector3(nrm[i].r / 127.5f - 1, nrm[i].g / 127.5f - 1, nrm[i].b / 127.5f - 1);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; int d0 = col[i].a; if (d0 == 0) { o[i] = new Color32(0, 0, 0, 0); continue; }
                    Color c = col[i]; c.a = 1; var n0 = N(i); bool edge = false, rim = false;
                    for (int k = 0; k < 4; k++)
                    {
                        int xx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), yy = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        int d1 = xx < 0 || yy < 0 || xx >= W || yy >= H ? 0 : col[yy * W + xx].a;
                        if (d0 - d1 > DepthEdge) { edge = true; break; }
                        var n1 = N(yy * W + xx);
                        if (Mathf.Abs(d1 - d0) <= DepthEdge && Vector3.Dot(n0, n1) < .85f && n0.y > topY - .08f && n0.y > n1.y + .08f) rim = true;
                    }
                    if (edge) c = OutlineC;
                    else
                    {
                        float f = Noise(x / 5f + seed * 9, y / 5f) * .7f + Noise(x / 2.5f + seed * 9, y / 2.5f + 40) * .3f;
                        if (n0.y > topY - .08f) c *= f > .66f ? new Color(.69f, .78f, .59f) : f > .56f ? new Color(.83f, .89f, .78f) : f < .3f ? new Color(.93f, .93f, .94f) : Color.white;
                        else if (f < .38f) c *= .9f;
                        if (rim) c = new Color(Mathf.Min(c.r * 1.35f + .04f, 1), Mathf.Min(c.g * 1.35f + .04f, 1), Mathf.Min(c.b * 1.35f + .04f, 1));
                    }
                    c.a = 1; o[i] = c;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(o); t.Apply(); return t;
        }
        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h ^ (h >> 16)) / 4294967295f; }
        static float Noise(float x, float y)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float fx = x - i, fy = y - j; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), fx), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), fx), fy);
        }
    }
}
