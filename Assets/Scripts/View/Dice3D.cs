// 3D 주사위: 코드로 만든 베벨 큐브 + 키프레임 텀블(눈은 규칙이 정함) + 잠금/저주/콤보 표시 + 드래그·드롭 + 공격 비행.
// 계약은 docs/architecture.md. 카메라는 z=-10에서 +Z를 보므로 "-Z를 향한 면"이 보이는 눈이다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public class Dice3D : MonoBehaviour
    {
        public event System.Action<int, int> OnPlace;   // (주사위 번호, at)
        public event System.Action<int> OnToggleLock;
        public event System.Action<int> OnBlankTip;
        public event System.Action<string, double, Vector3> OnHand;   // 칸에 족보가 새로 섰다 (태그, 배수, 주사위 중심)   // 민면으로 착지했다가 넘어져 진짜 눈이 된 주사위 번호
        static System.Reflection.MemberInfo suppressMi; static bool suppressLooked;
        static bool BlankTipSuppressed()   // Tutorial.SuppressBlankTip 을 방어적으로 읽음 (필드/프로퍼티 어느 쪽이든)
        {
            var t = Game.I != null ? Game.I.tut : null; if (t == null) return false;
            if (!suppressLooked) { suppressLooked = true; suppressMi = (System.Reflection.MemberInfo)typeof(Tutorial).GetField("SuppressBlankTip") ?? typeof(Tutorial).GetProperty("SuppressBlankTip"); }
            if (suppressMi is System.Reflection.FieldInfo fi) return fi.GetValue(t) is bool b1 && b1;
            if (suppressMi is System.Reflection.PropertyInfo pi) return pi.GetValue(t) is bool b2 && b2;
            return false;
        }
        bool inputEnabled;
        public bool InputEnabled { set { inputEnabled = value; if (!value) CancelDrag(); } }

        const float DIE = .85f, BEV = .12f;

        // ================= 공용 팩토리 (허브 선반·튜토리얼도 쓴다) =================
        static Mesh mesh; static Material matIvory; static Texture2D atlas; static MaterialPropertyBlock mpb;
        // 눈 v 의 법선 (마주보는 면의 합 = 7)
        static readonly Vector3[] N = { Vector3.zero, Vector3.back, Vector3.right, Vector3.up, Vector3.down, Vector3.left, Vector3.forward };

        // 지정 눈이 -Z(카메라 쪽)를 향하는 회전 + 보는 축(Z) 둘레 roll 도
        public static Quaternion FaceRot(int v, float rollDeg = 0) =>
            Quaternion.AngleAxis(rollDeg, Vector3.forward) * Quaternion.FromToRotation(N[Mathf.Clamp(v, 1, 6)], Vector3.back);

        public static GameObject MakeDieVisual(Transform parent, float size, int faces, Mark[] marks)
        {
            var g = MakeDieVisual(parent, size); SetFaces(g, faces, marks); return g;
        }
        // 해금 면 수(3..6)와 면 각인을 제자리에서 갱신 (허브·게임 공용)
        public static void SetFaces(GameObject die, int faces, Mark[] marks)
        {
            var r = die ? die.GetComponentInChildren<MeshRenderer>() : null; if (r) r.sharedMaterial = MatFor(faces, marks);
        }
        static string Key(int faces, Mark[] marks)
        {
            var sb = new System.Text.StringBuilder(); sb.Append(faces);
            for (int f = 0; f < 6; f++) { var m = marks != null && f < marks.Length ? marks[f] : null; sb.Append('|'); if (m != null && f < faces) sb.Append(m.type).Append(m.lv); }
            return sb.ToString();
        }
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        static Material MatFor(int faces, Mark[] marks)
        {
            EnsureAssets(); faces = Mathf.Clamp(faces, 3, 6); string k = Key(faces, marks);
            if (k == "6||||||") return matIvory;
            if (matCache.TryGetValue(k, out var m)) return m;
            m = new Material(matIvory) { name = "Die" + k, mainTexture = BuildAtlas(faces, marks) }; return matCache[k] = m;
        }

        public static GameObject MakeDieVisual(Transform parent, float size)
        {
            EnsureAssets();
            var g = new GameObject("Die"); g.transform.SetParent(parent, false);
            var b = new GameObject("body"); b.transform.SetParent(g.transform, false); b.transform.localScale = Vector3.one * (size / DIE);
            b.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = b.AddComponent<MeshRenderer>(); r.sharedMaterial = matIvory;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g;
        }

        // 주사위 번호별 색 (빨주노초파남보). 대장간에서 깎은 주사위가 전투에서도 같은 색
        static readonly Color[] Rainbow = { new Color(.92f, .22f, .26f), new Color(.98f, .55f, .12f), new Color(.98f, .90f, .20f), new Color(.36f, .75f, .42f), new Color(.30f, .56f, .88f), new Color(.36f, .37f, .78f), new Color(.61f, .42f, .84f) };
        public static Color DieTint(int i) => Color.white;   // 은·금 주사위: 색 구분 없음 (2026-12-22, Rainbow 는 미사용)
        public static void Tint(GameObject die, Color c)
        {
            var r = die ? die.GetComponentInChildren<MeshRenderer>() : null; if (!r) return; var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); b.SetColor("_Color", c); r.SetPropertyBlock(b);
        }

        // 임시 주사위 몸통색 (서리 하늘 / 되감기 금 / 꼬마 연두 / 큰 주홍)
        public static Color KindCol(string k) => k == "joker" ? new Color(1f, .4f, .8f) : k == "ice" ? new Color(.55f, .85f, 1f) : k == "reset" ? new Color(1f, .82f, .3f) : k == "low" ? new Color(.65f, .92f, .4f) : new Color(1f, .45f, .25f);

        public static void ShowFace(GameObject die, int value)
        {
            var b = die ? die.transform.Find("body") : null; if (b) b.localRotation = FaceRot(value);
        }

        static void EnsureAssets()
        {
            if (mesh) return;
            mesh = BuildMesh(); atlas = BuildAtlas(6, null);
            var sh = Shader.Find("Standard"); if (!sh) sh = Shader.Find("Legacy Shaders/Diffuse"); if (!sh) sh = Shader.Find("Sprites/Default");
            matIvory = new Material(sh) { name = "DieIvory", mainTexture = atlas };
            matIvory.SetFloat("_Glossiness", .38f); matIvory.SetFloat("_Metallic", 0f);
            matIvory.EnableKeyword("_EMISSION"); matIvory.SetColor("_EmissionColor", Color.black);
            mpb = new MaterialPropertyBlock();
        }

        // 베벨 큐브: 면마다 10x10 격자를 "안쪽 상자에 가둔 뒤 반경 BEV 만큼 밀어낸" 점으로 → 진짜 둥근 모서리 + 매끈한 법선
        static Mesh BuildMesh()
        {
            float h = DIE / 2, r = BEV; var c = new float[10]; c[0] = -h;
            for (int k = 1; k <= 4; k++) c[k] = -h + r * k / 4f;
            for (int k = 0; k < 5; k++) c[9 - k] = -c[k];
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int v = 1; v <= 6; v++)
            {
                Vector3 n = N[v], ua, va;
                if (Mathf.Abs(n.z) > .5f) { ua = Vector3.right; va = Vector3.up; }
                else if (Mathf.Abs(n.x) > .5f) { ua = Vector3.forward; va = Vector3.up; }
                else { ua = Vector3.right; va = Vector3.forward; }
                int cx = (v - 1) % 3, cy = (v - 1) / 3, b0 = vs.Count;
                for (int i = 0; i < 10; i++) for (int j = 0; j < 10; j++)
                    {
                        Vector3 p = n * h + ua * c[i] + va * c[j], inner = new Vector3(Mathf.Clamp(p.x, -(h - r), h - r), Mathf.Clamp(p.y, -(h - r), h - r), Mathf.Clamp(p.z, -(h - r), h - r));
                        Vector3 nn = (p - inner).normalized; vs.Add(inner + nn * r); ns.Add(nn);
                        uv.Add(new Vector2((cx + .004f + .992f * (c[i] + h) / DIE) / 3f, (cy + .004f + .992f * (c[j] + h) / DIE) / 2f));
                    }
                // 감김 방향: 첫 사각형의 외적이 바깥을 향하게
                bool flip = Vector3.Dot(Vector3.Cross(vs[b0 + 10] - vs[b0], vs[b0 + 11] - vs[b0]), n) < 0;
                for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++)
                    {
                        int a = b0 + i * 10 + j, b = a + 10, d = a + 1, e = a + 11; // a(i,j) b(i+1,j) d(i,j+1) e(i+1,j+1)
                        if (!flip) { tr.Add(a); tr.Add(b); tr.Add(e); tr.Add(a); tr.Add(e); tr.Add(d); }
                        else { tr.Add(a); tr.Add(e); tr.Add(b); tr.Add(a); tr.Add(d); tr.Add(e); }
                    }
            }
            var m = new Mesh { name = "BevelCube" }; m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds(); return m;
        }

        // 6면 아틀라스 (셀 192): 상아색 + 가장자리 그라데이션 + 오목한 눈. faces 초과 면은 무쇠 민면, marks 는 눈 모양·색만 바꾼다.
        static Texture2D BuildAtlas(int faces, Mark[] marks)
        {
            const int C = 192; var px = new Color32[C * 3 * C * 2];
            // 은 면 + 금 테두리(베벨·팔각 모서리) + 붉은 갈색 음각 스페이드 (참고: 은·금 카드 주사위)
            Color ivory = Gfx.Hex(0xe9e7ee), edge = Gfx.Hex(0xa9a6b4), pip = Gfx.Hex(0x9a3b24), iron = Gfx.Hex(0x5d6b84), shieldPip = Color.Lerp(Pal.Blue, Pal.Abyss, .35f);
            var pc = new Vector2[7][];
            float a = .25f, m = .5f;
            pc[1] = new[] { new Vector2(m, m) };
            pc[2] = new[] { new Vector2(m - a, m + a), new Vector2(m + a, m - a) };
            pc[3] = new[] { new Vector2(m - a, m + a), new Vector2(m, m), new Vector2(m + a, m - a) };
            pc[4] = new[] { new Vector2(m - a, m + a), new Vector2(m + a, m + a), new Vector2(m - a, m - a), new Vector2(m + a, m - a) };
            pc[5] = new[] { new Vector2(m - a, m + a), new Vector2(m + a, m + a), new Vector2(m - a, m - a), new Vector2(m + a, m - a), new Vector2(m, m) };
            pc[6] = new[] { new Vector2(m - a, m + a), new Vector2(m - a, m), new Vector2(m - a, m - a), new Vector2(m + a, m + a), new Vector2(m + a, m), new Vector2(m + a, m - a) };
            float R = .092f * C;
            for (int v = 1; v <= 6; v++)
            {
                int ox = ((v - 1) % 3) * C, oy = ((v - 1) / 3) * C; bool blank = v > faces;
                Mark mk = !blank && marks != null && v - 1 < marks.Length ? marks[v - 1] : null; string mt = mk != null ? mk.type : null; int lv = mk != null ? mk.lv : 1;
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                    {
                        float fa = (x + .5f) / C, fb = (y + .5f) / C, e = Mathf.Min(Mathf.Min(fa, 1 - fa), Mathf.Min(fb, 1 - fb));
                        float nz = (((x * 73856093) ^ (y * 19349663) ^ (v * 83492791)) & 255) / 255f - .5f;
                        if (blank)
                        {   // 무쇠 민면: 강철색 + 망치 자국 + 테두리
                            Color ic = iron * (.8f + .2f * Mathf.Clamp01(e / .15f)) * (1 + nz * .05f);
                            float ham = 0; Vector3[] hs = { new Vector3(.3f, .66f, .09f), new Vector3(.64f, .38f, .07f), new Vector3(.5f, .82f, .05f) };
                            foreach (var hh in hs) ham = Mathf.Max(ham, Mathf.Clamp01((hh.z - Vector2.Distance(new Vector2(fa, fb), new Vector2(hh.x, hh.y))) * C * .3f));
                            ic = Color.Lerp(ic, iron * .55f, ham * .8f); ic = Color.Lerp(ic, Pal.Line, Mathf.Clamp01((.03f - e) * 40f));
                            ic.a = 1; px[(oy + y) * C * 3 + ox + x] = ic; continue;
                        }
                        float t = Mathf.Clamp01((e - .085f) / .14f); t = t * t * (3 - 2 * t);       // 0=금 테 안쪽 경계
                        Color col = Color.Lerp(edge, ivory, t);
                        col = Color.Lerp(col, edge, .35f * (1 - fb) * (1 - fb) * t);               // 아랫쪽 음영
                        float scuff = Mathf.Sin(fa * 9.1f + v * 2.3f + Mathf.Sin(fb * 7.3f + v) * 1.7f) * Mathf.Sin(fb * 8.3f - v * 1.1f + Mathf.Sin(fa * 5.9f) * 1.3f);
                        col = Color.Lerp(col, edge * .9f, Mathf.Clamp01(scuff - .35f) * .9f);      // 닳은 얼룩
                        col *= 1 + nz * .05f;
                        {   // 금 테: 베벨 띠 + 팔각 모서리
                            float gx = Mathf.Min(fa, 1 - fa), gy = Mathf.Min(fb, 1 - fb), gd = Mathf.Min(e - .085f, (gx + gy - .3f) * .707f);
                            if (gd < 0)
                            {
                                Color gold = Color.Lerp(Gfx.Hex(0x9c7a32), Gfx.Hex(0xe2c46e), Mathf.Clamp01(.55f + (fa - fb) * .6f + nz * .25f));
                                gold = Color.Lerp(gold, Gfx.Hex(0x5e4720), Mathf.Clamp01((.025f - e) * 40f));   // 바깥 끝 어둡게
                                col = Color.Lerp(gold, Gfx.Hex(0x6b5326), Mathf.Clamp01((gd + .018f) * 55f)); // 안쪽 경계선
                            }
                        }
                        if (mt == "shield")
                        {   // 방패꼴 프레임 (Lv2는 두 겹)
                            float band = Mathf.Clamp01((.012f - Mathf.Abs(e - .13f)) * 90f); if (lv >= 2) band = Mathf.Max(band, Mathf.Clamp01((.01f - Mathf.Abs(e - .095f)) * 90f));
                            col = Color.Lerp(col, Pal.Blue, band * .9f);
                        }
                        if (mt == "forge" && lv >= 2)
                        {   // 모서리 금 꺾쇠 4개
                            float cx = Mathf.Min(fa, 1 - fa), cy = Mathf.Min(fb, 1 - fb);
                            bool ch = (Mathf.Abs(cx - .17f) < .012f && cy >= .17f && cy < .30f) || (Mathf.Abs(cy - .17f) < .012f && cx >= .17f && cx < .30f);
                            if (ch) col = Color.Lerp(col, Pal.Gold, .95f);
                        }
                        float best = 1e9f; Vector2 bc = default;
                        foreach (var p in pc[v]) { var q = new Vector2(p.x * C, p.y * C); float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), q); if (d < best) { best = d; bc = q; } }
                        if (mt == "key" && lv >= 2) col = Color.Lerp(col, Pal.Violet, .4f * Mathf.Clamp01(1 - best / (R * 1.9f)));   // 눈 뒤 글로우
                        Vector2 off = new Vector2(x + .5f, y + .5f) - bc; float cov; Color pc2;
                        if (mt == "forge")
                        {   // 마름모 + 금 테 + 엠버 광
                            float ry = R * (lv >= 2 ? 1.3f : 1.18f), dd = Mathf.Abs(off.x) / (R * (lv >= 2 ? .85f : 1.05f)) + Mathf.Abs(off.y) / ry; cov = Mathf.Clamp01((1 - dd) * R * .5f + .5f);
                            pc2 = Color.Lerp(Color.Lerp(pip, Pal.Ember, .22f * (1 - dd)), Pal.Gold, Mathf.Clamp01((dd - .7f) / .3f) * .9f);
                        }
                        else if (mt == "key")
                        {   // 열쇠구멍꼴
                            Vector2 u = off / R; float sdc = (u - new Vector2(0, .28f)).magnitude - .62f, sdr = Mathf.Max(Mathf.Abs(u.x) - .28f, Mathf.Max(-1f - u.y, u.y - .3f)); cov = Mathf.Clamp01(.5f - Mathf.Min(sdc, sdr) * R);
                            pc2 = Color.Lerp(Pal.Violet, Pal.Violet * .6f, Mathf.Clamp01(-u.y * .5f));
                        }
                        else
                        {   // 음각 스페이드: 왼쪽 위 테두리는 그늘, 오른쪽 아래는 밝게
                            float sc = R * (v == 1 ? 2.5f : 1.32f); Vector2 u = off / sc;
                            cov = Spade(u) ? 1 : 0;
                            Color pb = mt == "shield" ? shieldPip : pip;
                            pc2 = pb * (1 + nz * .08f);
                            if (!Spade(u + new Vector2(-3f, 3f) / sc)) pc2 = pb * .55f;
                            else if (!Spade(u + new Vector2(3f, -3f) / sc)) pc2 = Color.Lerp(pb, Gfx.Hex(0xd9826a), .45f);
                        }
                        if (cov > 0) col = Color.Lerp(col, pc2, cov);
                        col.a = 1; px[(oy + y) * C * 3 + ox + x] = col;
                    }
            }
            // 픽셀 면: 4px 블록마다 가운데 색 하나 → 면당 48텍셀 (스페이드가 읽히도록 8→4), 점 필터 (design/pixel-art.md)
            const int B = 4; int W = C * 3; var bp = new Color32[px.Length];
            for (int y = 0; y < C * 2; y++) for (int x = 0; x < W; x++) bp[y * W + x] = px[(y / B * B + B / 2) * W + x / B * B + B / 2];
            var tex = new Texture2D(W, C * 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, name = "DieAtlas" };
            tex.SetPixels32(bp); tex.Apply(false, true); return tex;
        }

        // 스페이드 (단위 좌표, 위로 뾰족, 대략 -1..1)
        static bool Spade(Vector2 u)
        {
            if ((u - new Vector2(-.44f, -.22f)).sqrMagnitude < .2025f || (u - new Vector2(.44f, -.22f)).sqrMagnitude < .2025f) return true;
            if (u.y >= -.3f && u.y <= 1f && Mathf.Abs(u.x) <= .86f * (1f - u.y) / 1.3f) return true;           // 위 삼각
            if (u.y >= -1f && u.y <= -.2f && Mathf.Abs(u.x) <= .34f * (-.2f - u.y) / .8f + .08f) return true;  // 꼬리
            return false;
        }

        static Sprite RingRR(int radius, int thick)
        {
            string key = "dring" + radius + "_" + thick; if (ringCache.TryGetValue(key, out var s)) return s;
            int n = radius * 2 + 4; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n]; float half = n / 2f, bx = half - radius;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float qx = Mathf.Abs(x + .5f - half) - bx, qy = Mathf.Abs(y + .5f - half) - bx;
                    float dist = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(.5f - dist) * Mathf.Clamp01(dist + thick + .5f)));
                }
            tex.SetPixels32(px); tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), Gfx.PPU, 0, SpriteMeshType.FullRect, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
            return ringCache[key] = s;
        }
        static readonly Dictionary<string, Sprite> ringCache = new Dictionary<string, Sprite>();

        // ================= 주사위 하나의 상태 =================
        class D
        {
            public int i; public Transform root, body; public BoxCollider col; public MeshRenderer mr;
            public SpriteRenderer shadow, ringG, ringV, outline, relicRing; public GameObject lockGo; public SpriteRenderer[] lockParts;
            public Vector3 pos; public float size = DIE, h, jump, arc, spin, spinZ, punch = 1, hoverK, glow, shadowK = 1, lift;
            public Quaternion rot = Quaternion.identity, tilt = Quaternion.identity, wobQ = Quaternion.identity;
            public bool rolled, gone, busy, dragging, visible, dirty, stateInit, lockedShown, curseShown, hint, hovered, bonus, appliedBonus, tinted, spotSet, bound, rusty, appliedRusty; public string kind, appliedKind, ench, appliedEnch; public TextMesh turnsT;
            public int homeAt = Rules.Tray, cell = -1, spot; public Vector2 jit; public float roll;
            public Vector3 tgt; public float tgtSize = DIE; public Coroutine co;
            public float hintA, ringGA, ringGS = 1, ringVA, ringFlash = 1; public float appliedGlow = -1; public Color glowCol = Pal.Gold; public int faces = 6; public bool appliedCurse;
            public TrailRenderer trail;
        }

        readonly List<D> ds = new List<D>();
        List<Die> lastList; int trayN = 3; float trayStep = 1.3f, nextRattle;
        bool comboReady; string[] prevTag = new string[8]; GameObject[] tagObj = new GameObject[8]; int[] masks = new int[8]; readonly int[] cnt = new int[7];
        public int HoveredDie => hoverD != null && hoverD.hovered && !hoverD.gone && !hoverD.dragging ? hoverD.i : -1;   // 왼쪽 패널 주사위 정보
        D drag; bool dragActive; float dragT; Vector2 dragP0, grab, tiltCur; int hoverAt = -99; D hoverD;
        static readonly Color RelicPurple = new Color(.58f, .27f, .96f, 1f);
        static readonly Color ShadowCol = new Color(11 / 255f, 8 / 255f, 20 / 255f, 1f), CurseTint = new Color(205 / 255f, 182 / 255f, 240 / 255f), RustTint = Color.Lerp(Theme.Rust, Color.black, .25f);   // 녹 덩어리: 몸통 녹빛, 눈은 곱해져 묻힌다

        static void Snd(string cue, float pitch = 1, float vol = 1) { var g = Game.I; if (g != null && g.sfx != null) g.sfx.Play(cue, pitch, vol); }

        D NewD(int i)
        {
            EnsureAssets();
            var d = new D { i = i }; var go = MakeDieVisual(transform, DIE); go.name = "Die" + i;
            d.root = go.transform; d.body = d.root.Find("body"); d.mr = d.body.GetComponent<MeshRenderer>();
            d.col = go.AddComponent<BoxCollider>(); d.col.size = Vector3.one * DIE;
            d.shadow = Gfx.Spr(transform, Gfx.Glow(), ShadowCol, 19, Vector3.zero, "shadow" + i);
            d.ringG = Ring(d.root, Pal.Gold, 5, DIE * 1.12f, 50, "ringG"); d.ringV = Ring(d.root, Pal.Violet, 5, DIE * 1.12f, 50, "ringV");
            d.outline = Ring(d.root, Pal.Gold, 3, DIE * 1.06f, 49, "combo");
            d.relicRing = Ring(d.root, RelicPurple, 7, DIE * 1.14f, 48, "relicDie");   // 유물로 얻은 주사위: 보라 굵은 외곽선 (사용자 2026-12-17)
            d.lockGo = Gfx.Go("lock", d.root, new Vector3(.36f, .36f, -.58f)); d.lockParts = new SpriteRenderer[4];
            d.lockParts[0] = Gfx.Spr(d.lockGo.transform, Gfx.Disc(), new Color(.04f, .03f, .08f, .85f), 50, Vector3.zero, "bk"); d.lockParts[0].transform.localScale = Vector3.one * .34f;
            d.lockParts[1] = Gfx.Spr(d.lockGo.transform, Gfx.Ring(), Pal.Gold, 51, new Vector3(0, .07f, 0), "shackle"); d.lockParts[1].transform.localScale = Vector3.one * .15f;
            d.lockParts[2] = Gfx.Panel(d.lockGo.transform, new Vector2(.2f, .15f), Pal.Gold, 52, new Vector3(0, -.03f, 0), 6, "lbody");
            d.lockParts[3] = Gfx.Spr(d.lockGo.transform, Gfx.Disc(), Pal.Pip, 53, new Vector3(0, -.03f, 0), "hole"); d.lockParts[3].transform.localScale = Vector3.one * .04f;
            d.lockGo.SetActive(false); d.ringG.enabled = d.ringV.enabled = d.outline.enabled = d.relicRing.enabled = false;
            SetVisible(d, false); return d;
        }
        static SpriteRenderer Ring(Transform p, Color c, int thick, float size, int order, string nm)
        {
            var sr = Gfx.Spr(p, RingRR(14, thick), c, order, new Vector3(0, 0, -.55f), nm); sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(size, size); return sr;
        }
        void Ensure(int n) { while (ds.Count < n) ds.Add(NewD(ds.Count)); }
        static void SetVisible(D d, bool v) { d.visible = v; d.root.gameObject.SetActive(v); d.shadow.enabled = v; }

        // ================= 위치 계산 =================
        // 7개부터 두 줄 (위 줄이 앞 번호). 6개 이하는 예전 한 줄 그대로
        Vector3 TraySpot(D d)
        {
            if (trayN <= 6) return new Vector3((d.spot - (trayN - 1) / 2f) * trayStep + d.jit.x, Layout.Tray.y + d.jit.y, Layout.ZDice);
            int cols = (trayN + 1) / 2, row = d.spot / cols, col = d.spot % cols; float step = cols > 1 ? Mathf.Min(1.35f, 5.4f / (cols - 1)) : 0;
            return new Vector3((col - (cols - 1) / 2f) * step + d.jit.x * .5f, Layout.Tray.y + (row == 0 ? .4f : -.4f) + d.jit.y * .25f, Layout.ZDice);
        }
        Quaternion TrayRot(D d, int v) => FaceRot(v, d.roll);
        Vector3 SlotWorld(int at, int cell) { var p = Game.I.board.SlotPos(at, Mathf.Max(0, cell)); p.z = Layout.ZDice - (cell >= 4 ? .5f : 0); return p; }

        // ================= Sync =================
        void NewSet(State S)
        {
            lastList = S.dice; Ensure(S.dice.Count);
            foreach (var d in ds) { StopMotion(d); d.rolled = d.gone = d.busy = d.dragging = false; d.stateInit = false; d.spotSet = false; d.cell = -1; d.homeAt = Rules.Tray; SetVisible(d, false); }
            for (int k = 0; k < prevTag.Length; k++) prevTag[k] = ""; comboReady = false;
        }

        public void Sync(State S)
        {
            if (S == null || S.dice == null) return;
            if (!ReferenceEquals(S.dice, lastList)) NewSet(S);
            int n = S.dice.Count; Ensure(n);
            int cols = S.cols.Count; if (masks.Length < cols + 2) { masks = new int[cols + 2]; prevTag = new string[cols + 2]; tagObj = new GameObject[cols + 2]; for (int k = 0; k < prevTag.Length; k++) prevTag[k] = ""; }
            System.Array.Clear(masks, 0, masks.Length);
            for (int i = 0; i < n; i++)   // 칸 안 자리: 기존 자리 유지, 새로 온 건 빈 자리
            {
                var d = ds[i]; int at = S.dice[i].at; d.cell = (d.rolled && !d.gone && at >= Rules.Def && at != Rules.Tray && d.homeAt == at && d.cell >= 0 && (masks[at + 2] & (1 << d.cell)) == 0) ? d.cell : -1;
                if (d.cell >= 0) masks[at + 2] |= 1 << d.cell;
            }
            System.Array.Clear(cnt, 0, 7);
            for (int i = 0; i < n; i++)
            {
                var d = ds[i]; var sd = S.dice[i];
                if (!d.rolled || d.gone) { if (!d.busy) SetVisible(d, false); continue; }
                if (sd.at != Rules.Tray && sd.at >= Rules.Def && d.cell < 0) { int m = masks[sd.at + 2], c = 0; while ((m & (1 << c)) != 0) c++; d.cell = c; masks[sd.at + 2] |= 1 << c; }
                if (sd.at == Rules.Tray) { d.cell = -1; if (!d.busy && sd.v >= 1 && sd.v <= 6) cnt[sd.v]++; }
                UpdateState(d, sd);
                if (d.busy || d.dragging) continue;
                // 눈이 바뀌었으면(튜토리얼 강제 등) 즉시 정면으로
                int v = Mathf.Clamp(sd.v, 1, 6);
                Vector3 tp; float ts;
                if (sd.at == Rules.Tray) { tp = TraySpot(d); ts = DIE; } else { tp = SlotWorld(sd.at, d.cell); ts = Layout.SlotDie; }
                Quaternion tr = sd.at == Rules.Tray ? TrayRot(d, v) : FaceRot(v);
                bool moved = d.dirty || d.homeAt != sd.at || (tp - d.tgt).sqrMagnitude > 1e-6f || Mathf.Abs(ts - d.tgtSize) > 1e-4f;
                if (!SetVisibleIfNeeded(d)) { }
                if (moved)
                {
                    int prev = d.homeAt; bool rejected = d.dirty && prev == sd.at;
                    d.dirty = false; d.homeAt = sd.at; d.tgt = tp; d.tgtSize = ts;
                    StopMotion(d); d.co = StartCoroutine(MoveHome(d, tp, ts, tr, rejected ? 2 : (sd.at == Rules.Tray ? 1 : 0), prev != sd.at || rejected));
                }
                else if (Quaternion.Angle(d.rot, tr) > .5f) d.rot = tr;
            }
            FindHand(S);
            for (int i = 0; i < n; i++) ds[i].hint = hand.Contains(ds[i]);
            UpdateHandLabel();
            DetectCombos(S);
        }
        static bool SetVisibleIfNeeded(D d) { if (!d.visible) { SetVisible(d, true); return true; } return false; }

        // 잠금·저주 표시 (B05). 처음 보이는 때는 애니메이션 없이 바로.
        void UpdateState(D d, Die sd)
        {
            bool lk = sd.locked && !sd.curse || sd.bound, cs = sd.curse; d.bonus = sd.bonus; d.kind = sd.kind; d.ench = sd.ench; d.bound = sd.bound; d.rusty = sd.rusty;
            d.relicRing.enabled = sd.bonus && !sd.kept && !sd.curse;   // 유물·보상으로 얻은 추가 주사위
            if (!d.stateInit)
            {
                d.stateInit = true; d.lockedShown = lk; d.curseShown = cs; d.ringGA = lk ? 1 : 0; d.ringGS = 1; d.ringVA = cs ? 1 : 0; d.shadowK = lk ? 1.4f : 1;
            }
            else
            {
                if (lk != d.lockedShown)
                {
                    d.lockedShown = lk; StartCoroutine(LockAnim(d, lk));
                }
                d.curseShown = cs; d.ringVA = cs ? 1 : 0;
            }
            d.lockGo.SetActive(lk || cs);
            var lc = cs ? Pal.Violet : sd.bound ? Pal.Red : Pal.Gold;   // 빨간 자물쇠 = 자물쇠 도둑이 잠근 주사위
            if (d.turnsT == null) d.turnsT = Gfx.TextS(d.root, "", .2f, Pal.Ivory, 62, new Vector3(-.36f, .36f, -.6f));
            d.turnsT.gameObject.SetActive(sd.kind != null && !sd.perm); if (sd.kind != null && !sd.perm) { Gfx.SetText(d.turnsT, Game.I.S.tturns.ToString()); d.turnsT.color = KindCol(sd.kind); } d.lockParts[1].color = lc; d.lockParts[2].color = lc;
        }
        IEnumerator LockAnim(D d, bool on)
        {
            if (on)
            {
                d.shadowK = 1.4f; d.ringGA = 1;
                StartCoroutine(Tw.Run(.12f, Ease.OutBack, k => d.ringGS = Mathf.LerpUnclamped(1.4f, 1, k), d.root));
                yield return Tw.Run(.1f, null, k => d.punch = 1 - .05f * Mathf.Sin(k * Mathf.PI), d.root); d.punch = 1;
            }
            else
            {
                d.shadowK = 1;
                float a0 = d.ringGA; yield return Tw.Run(.1f, null, k => { d.ringGS = Mathf.Lerp(1, 1.3f, k); d.ringGA = a0 * (1 - k); }, d.root); d.ringGA = 0; d.ringGS = 1;
            }
        }

        // ================= 이동 =================
        void StopMotion(D d) { if (d.co != null) { StopCoroutine(d.co); d.co = null; } d.arc = 0; d.punch = Mathf.Max(d.punch, .01f); }

        // kind 0 놓기(칸으로) / 1 되돌리기(트레이로, 포물선) / 2 무효 복귀(+작은 튐)
        IEnumerator MoveHome(D d, Vector3 to, float toSize, Quaternion toRot, int kind, bool sfx)
        {
            Vector3 p0 = d.pos; float s0 = d.size; Quaternion r0 = d.rot, t0 = d.tilt; float h0 = d.h, dur = kind == 0 ? .12f : kind == 1 ? .25f : .2f;
            System.Func<float, float> e = kind == 0 ? (System.Func<float, float>)Ease.OutBack : kind == 1 ? Ease.Linear : Ease.OutCubic;
            if (kind == 1) Snd("die_pick", 1.2f, .3f);
            yield return Tw.Run(dur, null, k =>
            {
                float kk = e(k); d.pos = Vector3.LerpUnclamped(p0, to, kk); if (kind == 1) d.pos = Vector3.Lerp(p0, to, Ease.OutQuad(k));
                d.size = Mathf.LerpUnclamped(s0, toSize, kind == 0 ? kk : Ease.OutCubic(k));
                d.rot = Quaternion.Slerp(r0, toRot, Ease.OutCubic(k)); d.tilt = Quaternion.Slerp(t0, Quaternion.identity, Ease.OutCubic(k)); d.h = Mathf.Lerp(h0, 0, k);
                if (kind == 1) d.arc = 4 * .8f * k * (1 - k);
            }, d.root);
            d.pos = to; d.size = toSize; d.rot = toRot; d.tilt = Quaternion.identity; d.h = 0; d.arc = 0; d.co = null;
            if (kind == 0) { if (sfx) Snd("die_place"); Gfx.Burst(new Vector3(to.x, to.y - toSize * .4f, Layout.ZDice - .6f), new Color(.65f, .61f, .77f, .4f), 4, .3f, .05f, .25f, 0, 60, false, Gfx.Disc()); }
            else if (kind == 1) { Snd("dice_land", 1, .5f); }
            else { Snd("die_return"); yield return Tw.Run(.15f, null, k => d.arc = .15f * Mathf.Sin(k * Mathf.PI), d.root); d.arc = 0; }
        }

        // 꼬마·큰·빙결 같은 특수 주사위는 해금 눈과 무관하게 여섯 면이 다 산다 (1막 상한 5에서 큰 주사위 6이 검은 면으로 그려지던 버그)
        static int ViewFaces(State S, int i) => i < S.dice.Count && S.dice[i].kind != null ? 6 : Rules.FacesOf(S, i);

        // ================= 굴리기 =================
        public IEnumerator RollAll(State S, List<int> idx, bool first)
        {
            if (!ReferenceEquals(S.dice, lastList)) NewSet(S);
            int n = S.dice.Count; Ensure(n); comboReady = false; CancelDrag();
            for (int i = 0; i < n; i++) { var dd = ds[i]; bool kd = S.dice[i].kind != null; dd.faces = ViewFaces(S, i); dd.mr.sharedMaterial = MatFor(dd.faces, kd || i >= S.marks.Length ? null : S.marks[i]); }
            var thrown = new bool[n]; foreach (int i in idx) if (i >= 0 && i < n) thrown[i] = true;
            pending = 0; landed = 0; landTotal = 0; for (int i = 0; i < n; i++) if (thrown[i]) landTotal++;
            if (first)
            {
                trayN = Mathf.Max(n, 1); trayStep = n > 1 ? Mathf.Min(1.35f, 5.4f / (n - 1)) : 0;
                var free = new List<int>(); int ncurse = 0;
                for (int i = 0; i < n; i++) if (S.dice[i].curse) ncurse++;
                for (int s = ncurse; s < n; s++) free.Add(s);
                int cs = 0;
                for (int i = 0; i < n; i++)
                {
                    var d = ds[i]; StopMotion(d); d.gone = false; d.busy = false; d.dragging = false; d.stateInit = false; d.homeAt = Rules.Tray; d.cell = -1; d.glow = 0; d.spin = d.spinZ = d.jump = d.h = 0; d.punch = 1; d.tilt = d.wobQ = Quaternion.identity;
                    if (S.dice[i].curse) d.spot = cs++; else { int r = Random.Range(0, free.Count); d.spot = free[r]; free.RemoveAt(r); }
                    d.spotSet = true;
                    d.jit = new Vector2(Random.Range(-.1f, .1f), Random.Range(-.2f, .2f)); d.roll = 90 * Random.Range(0, 4) + Random.Range(-4f, 4f);
                    d.rolled = true; SetVisible(d, false);
                }
                for (int k = 0; k < prevTag.Length; k++) prevTag[k] = "";
            }
            else   // 턴 도중 더해진 주사위(능력·증강): 빈 다음 자리
            {
                bool grew = false; for (int i = 0; i < n; i++) if (!ds[i].spotSet) { ds[i].spot = trayN++; ds[i].spotSet = true; grew = true; }
                if (grew) trayStep = trayN > 1 ? Mathf.Min(1.35f, 5.4f / (trayN - 1)) : 0;
            }
            if (Time.time > nextRattle) { Snd("dice_rattle"); nextRattle = Time.time + .5f; }
            if (!first) Snd("reroll_whoosh");
            int order = 0;
            for (int i = 0; i < n; i++)
            {
                var d = ds[i]; var sd = S.dice[i];
                if (thrown[i])
                {
                    pending++; float delay = (first ? .05f : .04f) * order++ + Random.Range(0f, .04f);
                    int v = Mathf.Clamp(sd.v, 1, 6); d.roll = 90 * Random.Range(0, 4) + Random.Range(-4f, 4f); d.jit = new Vector2(Random.Range(-.1f, .1f), Random.Range(-.2f, .2f));
                    d.busy = true; d.rolled = true; d.gone = false; StopMotion(d);
                    StartCoroutine(Tumble(d, v, delay, !first && d.visible, order - 1, thrown));
                }
                else if (first)   // 던지지 않는 주사위(저주): 연기 속에서 나타남
                {
                    pending++; d.busy = true; d.pos = TraySpot(d); d.size = DIE; d.rot = TrayRot(d, Mathf.Clamp(sd.v, 1, 6)); d.tgt = d.pos; d.tgtSize = DIE;
                    UpdateState(d, sd); StartCoroutine(CurseAppear(d));
                }
                else if (d.rolled && !d.gone) StartCoroutine(HeldReact(d, sd.locked && sd.at == Rules.Tray));
            }
            while (pending > 0) yield return null;
            yield return Tw.Wait(.08f);
            SortTray(S);
            Sync(S);
            for (int k = 0; k < prevTag.Length; k++) prevTag[k] = k >= 2 && k - 2 < S.cols.Count ? Rules.PowerAt(S, k - 2).tag ?? "" : (k == 0 ? Rules.PowerAt(S, Rules.Def).tag ?? "" : "");
            comboReady = true;
            if (cnt.Length > 0) { bool any = false; for (int v = 1; v <= 6; v++) if (cnt[v] >= 2) any = true; if (any) Snd("combo_hint", 1, .5f); }
        }
        int pending, landed, landTotal;

        static Material dotMat;
        LineRenderer NewLine(float width, Color c, bool dotted)
        {
            var g = new GameObject("line"); g.transform.SetParent(transform, false); var lr = g.AddComponent<LineRenderer>();
            if (dotted && !dotMat)
            {
                var t = new Texture2D(4, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                t.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) }); t.Apply();
                dotMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = t };
            }
            lr.sharedMaterial = dotted ? dotMat : new Material(Shader.Find("Sprites/Default")); lr.textureMode = LineTextureMode.Tile; lr.useWorldSpace = false;
            lr.widthMultiplier = width; lr.startColor = lr.endColor = c; lr.positionCount = 2; lr.sortingOrder = 48; return lr;
        }
        // ---- 트레이 족보 (굴린 뒤 정렬 + 노란 깜빡 글자) ----
        readonly List<D> hand = new List<D>(); string handTag = ""; TextMesh handLabel; string handShown;
        List<D> TrayDice(State S) { var l = new List<D>(); for (int i = 0; i < S.dice.Count && i < ds.Count; i++) if (S.dice[i].at == Rules.Tray && ds[i].rolled && !ds[i].gone) l.Add(ds[i]); return l; }
        // 트레이 주사위 전체로 선 가장 큰 족보와 그 주사위들
        void FindHand(State S)
        {
            hand.Clear(); handTag = ""; var tray = TrayDice(S); var vals = new List<int>(); var c = new int[8];
            foreach (var d in tray) { if (S.dice[d.i].rusty) continue; int v = Mathf.Clamp(S.dice[d.i].v, 1, 6); vals.Add(v); c[v]++; }   // 녹 덩어리는 족보에 안 든다
            var p = Rules.Combo(S, vals, true); if (p.tag == "" || p.tag == "망치") return;
            var want = new int[8];   // 눈마다 표시할 주사위 수
            if (p.tag.EndsWith("스트레이트"))
            {
                int bestLo = 0, bestLen = 0, lo = 0, len = 0;
                for (int v = 1; v <= 7; v++) { if (v <= 6 && c[v] > 0) { if (len == 0) lo = v; len++; if (len >= bestLen) { bestLen = len; bestLo = lo; } } else len = 0; }
                for (int v = bestLo; v < bestLo + bestLen; v++) want[v] = 1;
            }
            else
            {
                int top = 0; for (int v = 1; v <= 6; v++) top = Mathf.Max(top, c[v]);
                int g1 = 0, g2 = 0; for (int v = 6; v >= 1; v--) { if (g1 == 0 && c[v] == top) g1 = v; }
                want[g1] = top;
                if (p.tag == "투페어" || p.tag == "풀하우스") { for (int v = 6; v >= 1; v--) if (v != g1 && c[v] >= 2) { g2 = v; break; } if (g2 > 0) want[g2] = 2; }
            }
            foreach (var d in tray) { if (S.dice[d.i].rusty) continue; int v = Mathf.Clamp(S.dice[d.i].v, 1, 6); if (want[v] > 0) { want[v]--; hand.Add(d); } }
            handTag = p.tag + " ×" + (p.mult % 1 == 0 ? ((int)p.mult).ToString() : p.mult.ToString("0.0"));
        }
        // 굴린 뒤 트레이 정렬: 족보 주사위가 왼쪽, 그다음 같은 눈 많은 순·작은 눈 순. 자리 번호 집합은 그대로
        void SortTray(State S)
        {
            var tray = TrayDice(S); tray.RemoveAll(d => S.dice[d.i].curse); if (tray.Count < 2) return;
            FindHand(S); var c = new int[8]; foreach (var d in tray) c[Mathf.Clamp(S.dice[d.i].v, 1, 6)]++;
            var spots = new List<int>(); foreach (var d in tray) spots.Add(d.spot); spots.Sort();
            tray.Sort((a, b) =>
            {
                int ha = hand.Contains(a) ? 0 : 1, hb = hand.Contains(b) ? 0 : 1; if (ha != hb) return ha - hb;
                int va = S.dice[a.i].v, vb = S.dice[b.i].v; if (c[Mathf.Clamp(va, 1, 6)] != c[Mathf.Clamp(vb, 1, 6)]) return c[Mathf.Clamp(vb, 1, 6)] - c[Mathf.Clamp(va, 1, 6)];
                return va != vb ? va - vb : a.i - b.i;
            });
            for (int k = 0; k < tray.Count; k++) tray[k].spot = spots[k];
        }
        void UpdateHandLabel()
        {
            if (handLabel == null) handLabel = Gfx.Text(transform, "", .3f, Ui.InkAccent, 62, Vector3.zero);   // 양피지 트레이 위 (사용자 시안 2026-12-19)
            bool on = handTag != "" && hand.Count > 0 && inputEnabled && !dragActive; handLabel.gameObject.SetActive(on); if (!on) return;
            float x = 0; foreach (var d in hand) x += d.pos.x; x /= hand.Count;
            if (!ReferenceEquals(handShown, handTag)) { handShown = handTag; Gfx.SetText(handLabel, handTag); }   // TextMesh.text 읽기는 매번 새 문자열이라 마지막 값을 캐시
            handLabel.transform.localPosition = new Vector3(x, Layout.Tray.y + DIE * .72f, Layout.ZPop);
            var col = handLabel.color; col.a = .75f + .25f * Mathf.Abs(Mathf.Sin(Time.time * 4.5f)); handLabel.color = col;   // 노란 깜빡임
        }

        static float Flight(float h0, float vz, float g, float e, out float tFirst)
        {
            float disc = Mathf.Sqrt(vz * vz + 2 * g * h0); tFirst = (vz + disc) / g; float t = tFirst, v = disc * e;
            while (v > 1.3f) { t += 2 * v / g; v *= e; }
            return t;
        }

        IEnumerator Tumble(D d, int v, float delay, bool reroll, int order, bool[] thrown)
        {
            if (delay > 0) yield return Tw.Wait(delay);
            SetVisible(d, true); d.stateInit = true;
            var S = Game.I.S; if (S != null && d.i < S.dice.Count) { UpdateState(d, S.dice[d.i]); d.stateInit = true; }
            Vector3 land = TraySpot(d), start; float g = Random.Range(27f, 33f), e = Random.Range(.38f, .46f), h0, vz;
            if (reroll) { start = d.pos; h0 = 0; vz = Random.Range(8.5f, 10f); }
            else { start = new Vector3(Layout.Tray.x + ((order + .5f) / Mathf.Max(1, landTotal) - .5f) * 2.4f + Random.Range(-.2f, .2f), -5.7f, Layout.ZDice); h0 = Random.Range(2f, 2.6f); vz = Random.Range(-.5f, 1.5f); }
            float tFirst, tTot = Flight(h0, vz, g, e, out tFirst), tRot = tTot * .94f, tXY = tFirst + (reroll ? 0 : .14f);
            int fc = ViewFaces(S, d.i); bool tip = fc < 6 && Random.value < .25f && !BlankTipSuppressed(); Quaternion real = TrayRot(d, v), target = tip ? TrayRot(d, Random.Range(fc + 1, 7)) : real; Vector3 axis = Random.onUnitSphere; float A = Random.Range(2f, 3.4f) * 360f + Random.Range(0f, 360f);
            float wob = 0, wphi = Random.Range(0f, 6.28f); Vector3 wax = new Vector3(Mathf.Cos(wphi), Mathf.Sin(wphi), 0);
            d.size = DIE; d.pos = start; d.h = h0; d.punch = 1; d.tilt = Quaternion.identity; d.rot = Quaternion.AngleAxis(A, axis) * target;
            float h = h0, vh = vz, t = 0; bool first = true; int bounces = 0;
            while (t < 1.6f)
            {
                float dt = Time.deltaTime; t += dt; vh -= g * dt; h += vh * dt;
                if (h <= 0)
                {
                    float vi = -vh; h = 0;
                    if (vi <= 1.3f) break;
                    vh = vi * e; bounces++; wob += Mathf.Min(vi * .8f, 7f);
                    if (first)
                    {
                        first = false; landed++; Snd("dice_land", Random.Range(.92f, 1.1f));
                        Gfx.Burst(new Vector3(d.pos.x, d.pos.y - .2f, Layout.ZDice - .6f), new Color(.65f, .61f, .77f, .4f), 6, .4f, .06f, .3f, 0, 60, false, Gfx.Disc());
                        if (landed >= landTotal) Game.I.Shake(.03f, .1f);
                    }
                    else if (bounces <= 2) Snd("dice_clack", Random.Range(.9f, 1.15f), .6f);
                }
                float s = Mathf.Clamp01(t / tRot);
                d.rot = Quaternion.AngleAxis(A * Mathf.Pow(1 - s, 2f), axis) * target;
                d.pos = Vector3.Lerp(start, land, Ease.OutQuad(Mathf.Clamp01(t / tXY))); d.pos.z = Layout.ZDice;
                d.h = h; wob *= Mathf.Exp(-7f * dt); d.wobQ = Quaternion.AngleAxis(wob * Mathf.Sin(t * 34f), wax);
                yield return null;
            }
            // 착지 후 흔들림 정착 + 스냅 펀치 (B04-5)
            if (first) { landed++; if (landed >= landTotal) Game.I.Shake(.03f, .1f); }
            d.h = 0; d.rot = target; d.pos = land;
            StartCoroutine(Tw.Run(.12f, null, k => d.punch = 1 + .08f * Mathf.Sin(k * Mathf.PI), d.root));
            for (float st = 0; st < .22f; st += Time.deltaTime) { wob *= Mathf.Exp(-12f * Time.deltaTime); d.wobQ = Quaternion.AngleAxis(wob * Mathf.Sin(st * 40f), wax); yield return null; }
            if (tip)
            {   // B04 6-1: 민면으로 착지 → 잠깐 뒤 한 번 더 튀어 넘어져 진짜 눈
                yield return Tw.Wait(.2f); Snd("die_tip");
                Gfx.Burst(new Vector3(d.pos.x, d.pos.y - .3f, Layout.ZDice - 1.8f), Pal.Ember, 3, .9f, .07f, .3f, 0, 61);
                var r0 = target; yield return Tw.Run(.24f, Ease.OutCubic, k => { d.rot = Quaternion.Slerp(r0, real, k); d.arc = .14f * Mathf.Sin(k * Mathf.PI); }, d.root);
                d.rot = real; d.arc = 0; OnBlankTip?.Invoke(d.i);
            }
            var mk = S != null && d.i < S.dice.Count ? S.dice[d.i].mark : null;
            if (mk != null) { d.glowCol = mk.type == "forge" ? Pal.Ember : mk.type == "shield" ? Pal.Blue : Pal.Violet; Snd("mark_glint"); StartCoroutine(Tw.Run(.25f, null, k => d.glow = Mathf.Sin(k * Mathf.PI), d.root)); }
            d.wobQ = Quaternion.identity; d.punch = 1; d.tgt = land; d.tgtSize = DIE; d.homeAt = Rules.Tray; d.cell = -1; d.busy = false; d.co = null; pending--;
        }

        IEnumerator CurseAppear(D d)
        {
            yield return Tw.Wait(.15f);
            SetVisible(d, true); d.punch = 0;
            Gfx.Burst(new Vector3(d.pos.x, d.pos.y, Layout.ZDice - 1f), new Color(Pal.Violet.r, Pal.Violet.g, Pal.Violet.b, .7f), 12, .8f, .35f, .3f, -.3f, 62, true, Gfx.Glow());
            Snd("hex_land");
            yield return Tw.Run(.22f, Ease.OutBack, k => d.punch = k, d.root);
            d.punch = 1; d.busy = false; pending--;
        }

        // 던지지 않는 주사위의 "붙들림" 반응 (B05-③): 고정 = 링 번쩍 + 작게 떨림
        IEnumerator HeldReact(D d, bool strong)
        {
            if (strong) StartCoroutine(Tw.Run(.3f, null, k => d.ringFlash = 1 - .5f * Mathf.Sin(k * Mathf.PI), d.root));
            yield return Tw.Run(.18f, null, k => { float s = Mathf.Sin(k * Mathf.PI); d.punch = 1 + (strong ? .05f : .02f) * s; d.jump = (strong ? .04f : .015f) * s; }, d.root);
            d.punch = 1; d.jump = 0; d.ringFlash = 1;
        }

        // ================= 콤보 확정 (B07) =================
        void DetectCombos(State S)
        {
            int cols = S.cols.Count;
            for (int k = 0; k < cols + 1; k++)
            {
                int at = k == 0 ? Rules.Def : k - 1; if (k >= prevTag.Length) break;
                var p = Rules.PowerAt(S, at); string tag = p.tag ?? "";
                if (tag != prevTag[k])
                {
                    string old = prevTag[k]; prevTag[k] = tag;
                    if (!comboReady) continue;
                    if (tag != "") StartCoroutine(ComboBeat(S, at, k, tag, p.mult));
                    else if (old != "") { Snd("combo_cancel"); if (tagObj[k]) { Destroy(tagObj[k]); tagObj[k] = null; } }
                }
            }
        }

        IEnumerator ComboBeat(State S, int at, int k, string tag, double mult)
        {
            yield return Tw.Wait(.14f);
            var list = new List<D>(); foreach (var d in ds) if (d.rolled && !d.gone && d.i < S.dice.Count && S.dice[d.i].at == at) list.Add(d);
            if (list.Count == 0) yield break;
            bool pair = tag == "페어" || tag == "투페어", trip = Rules.Big(tag), strt = tag.EndsWith("스트레이트");
            if (strt) list.Sort((p, q) => S.dice[p.i].v.CompareTo(S.dice[q.i].v));
            // 같은 눈 쌍/삼중에 속한 주사위만 (그 외 태그는 전부)
            if (pair || trip) { var c = new int[7]; foreach (var d in list) c[Mathf.Clamp(S.dice[d.i].v, 1, 6)]++; list.RemoveAll(d => c[Mathf.Clamp(S.dice[d.i].v, 1, 6)] < 2); }
            Vector3 mid = Vector3.zero; foreach (var d in list) mid += d.pos; mid /= list.Count;
            OnHand?.Invoke(tag, mult, mid);
            Snd(pair ? "combo_pair" : trip ? "combo_triple" : strt ? "combo_straight" : "relic_proc");
            int n = 0;
            foreach (var d in list)
            {
                var dd = d; float dl = pair ? 0 : .05f * n; float hg = strt ? Mathf.Min(.10f + .04f * n, .24f) : .12f; n++;
                StartCoroutine(Bump(dd, dl, trip, hg));
            }
            // 금 링 버스트
            var ring = Gfx.Spr(transform, Gfx.Ring(), new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, .8f), 56, new Vector3(mid.x, mid.y, Layout.ZDice - 1.8f), "comboRing"); ring.sharedMaterial = Gfx.Additive();
            StartCoroutine(Tw.Run(.25f, Ease.OutCubic, q => { ring.transform.localScale = Vector3.one * 1.4f * q; var c = ring.color; c.a = .8f * (1 - q); ring.color = c; }, ring));
            Destroy(ring.gameObject, .3f);
            if (trip)
            {
                for (int r = 0; r < 3; r++)
                {
                    var ray = Gfx.Spr(transform, Gfx.Pixel(), new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, .8f), 55, new Vector3(mid.x, mid.y, Layout.ZDice - 1.8f), "ray"); ray.sharedMaterial = Gfx.Additive();
                    ray.transform.localRotation = Quaternion.Euler(0, 0, r * 60f + 15f); ray.transform.localScale = new Vector3(.06f, 1.8f, 1);
                    var rr = ray; StartCoroutine(Tw.Run(.3f, Ease.OutCubic, q => { rr.transform.localScale = new Vector3(.06f * (1 - q), 1.8f * (.4f + .6f * q), 1); }, rr)); Destroy(ray.gameObject, .32f);
                }
                Game.I.Shake(.03f, .1f);
            }
            if (strt && list.Count > 1)
            {   // 낮은 눈에서 높은 눈으로 금 선이 그어짐 (0.15s)
                var lr = NewLine(.05f, new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, .9f), false); lr.positionCount = list.Count; lr.sortingOrder = 55; Destroy(lr.gameObject, .7f);
                StartCoroutine(Tw.Run(.15f, null, q => { if (!lr) return; for (int i = 0; i < list.Count; i++) { float f = Mathf.Clamp01(q * (list.Count - 1) - (i - 1)); var a = i == 0 ? list[0].pos : list[i - 1].pos; var b = list[i].pos; lr.SetPosition(i, Vector3.Lerp(a, b, i == 0 ? 1 : f) + new Vector3(0, 0, -.8f)); } }, lr));
            }
            // 태그 도장
            if (tagObj[k]) Destroy(tagObj[k]);
            string txt = tag + " ×" + mult.ToString("0.##"); float sz = trip ? .6f : strt ? .42f : .34f;
            var tm = Gfx.TextS(transform, txt, sz, Pal.Gold, 56, new Vector3(mid.x, mid.y + .62f, Layout.ZPop)); tagObj[k] = tm.gameObject; tm.transform.localRotation = Quaternion.Euler(0, 0, -6);
            var go = tm.gameObject;
            yield return Tw.Run(.16f, Ease.OutBack, q => { if (go) go.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.5f, 1, q); }, tm);
            yield return Tw.Wait(.8f);
            if (go) yield return Tw.Run(.15f, Ease.InCubic, q => { if (go) go.transform.localScale = Vector3.one * (1 - q); }, tm);
            if (go) Destroy(go); if (tagObj[k] == go) tagObj[k] = null;
        }

        IEnumerator Bump(D d, float delay, bool spin, float hgt)
        {
            if (delay > 0) yield return Tw.Wait(delay);
            StartCoroutine(Tw.Run(.5f, null, k => d.glow = 1 - k, d.root));
            if (spin) { yield return Tw.Run(.3f, Ease.OutCubic, k => d.spin = 360 * k, d.root); d.spin = 0; }
            else { yield return Tw.Run(.15f, null, k => d.jump = hgt * Mathf.Sin(k * Mathf.PI), d.root); d.jump = 0; }
        }

        // ================= 공격 비행 (B11) =================
        public IEnumerator FlyToTarget(int i, Vector3 world, float delay) => Fly(i, world, delay, false);
        // 완전히 막힐 때: 닿았다가 튕겨 나와 떨어짐 (B11-5)
        // 다음 턴 NewSet이 모두 되살린다. 비행 중이 아니어도 숨기기
        public void Hide(int i) { if (i >= 0 && i < ds.Count) { ds[i].gone = true; SetVisible(ds[i], false); } }
        public Vector3 DiePos(int i) => i >= 0 && i < ds.Count ? ds[i].pos : Vector3.zero;

        IEnumerator Fly(int i, Vector3 world, float delay, bool bounce)
        {
            if (i < 0 || i >= ds.Count) yield break; var d = ds[i];
            if (delay > 0) yield return Tw.Wait(delay);
            if (!d.rolled || d.gone || !d.visible) yield break;
            StopMotion(d); d.busy = true; if (drag == d) { drag = null; dragActive = false; d.dragging = false; }
            var S = Game.I.S; bool gold = S != null && i < S.dice.Count && S.dice[i].at >= 0 && !S.dice[i].rusty && !string.IsNullOrEmpty(Rules.PowerAt(S, S.dice[i].at).tag);
            if (!d.trail) { var tg = Gfx.Go("trail", d.root, new Vector3(0, 0, -.6f)); d.trail = tg.AddComponent<TrailRenderer>(); d.trail.material = new Material(Shader.Find("Sprites/Default")); d.trail.sortingOrder = 55; d.trail.numCapVertices = 2; d.trail.minVertexDistance = .03f; }
            d.trail.Clear(); d.trail.time = .12f; d.trail.widthCurve = new AnimationCurve(new Keyframe(0, .2f), new Keyframe(1, 0));
            var tc = gold ? Pal.Gold : Pal.Ivory; d.trail.startColor = tc; d.trail.endColor = new Color(tc.r, tc.g, tc.b, 0); d.trail.emitting = false;
            // 모으기: 움츠림 + 살짝 뜸
            float h0 = d.h; yield return Tw.Run(.1f, Ease.OutQuad, k => { d.punch = Mathf.Lerp(1, .9f, k); d.h = Mathf.Lerp(h0, .4f, k); }, d.root);
            Vector3 p0 = d.pos, to = new Vector3(world.x, world.y, d.pos.z); d.trail.emitting = true; Snd("strike_whoosh");
            yield return Tw.Run(.16f, Ease.InCubic, k => { d.pos = Vector3.Lerp(p0, to, k); d.spinZ = 360 * k; }, d.root);
            d.pos = to; d.spinZ = 0; d.trail.emitting = false;
            if (!bounce)
            {   // 명중: 소멸 (스파크는 BoardView)
                Gfx.Burst(new Vector3(to.x, to.y, Layout.ZDice - 1.8f), tc, 5, 1.1f, .08f, .3f, 0, 61);
                yield return Tw.Run(.08f, Ease.InQuad, k => d.punch = Mathf.Lerp(.9f, 0, k), d.root);
            }
            else
            {
                Vector2 vel = new Vector2(Random.Range(-1.6f, 1.6f), 1.6f); float t0 = 0; Vector3 b0 = d.pos;
                for (; t0 < .3f; t0 += Time.deltaTime) { vel.y -= 14f * Time.deltaTime; d.pos += new Vector3(vel.x, vel.y, 0) * Time.deltaTime; d.spinZ += 520f * Time.deltaTime; d.punch = t0 > .2f ? Mathf.Lerp(.9f, 0, (t0 - .2f) / .1f) : .9f; yield return null; }
            }
            d.punch = 1; d.spinZ = 0; d.h = 0; d.busy = false; d.gone = true; SetVisible(d, false); d.trail.Clear();
        }

        // ================= 입력 =================
        Camera Cam() => Boot.Cam ? Boot.Cam : Camera.main;

        D Pick(Camera cam, Vector3 mouse)
        {
            Physics.SyncTransforms(); var ray = cam.ScreenPointToRay(mouse);
            if (!Physics.Raycast(ray, out var hit, 50f)) return null;
            foreach (var d in ds) if (d.visible && d.col == hit.collider) return d;
            return null;
        }

        void Update()
        {
            float dt = Time.deltaTime; float pulse = .4f + .5f * (.5f + .5f * Mathf.Sin(Time.time * (2 * Mathf.PI / .8f)));
            var cam = Cam();
            if (cam != null && inputEnabled && Game.I != null && Game.I.S != null) HandleInput(cam);
            if (Game.I != null && Game.I.board != null) SyncSpotNums();
            UpdateHandLabel();
            foreach (var d in ds)
            {
                if (!d.visible) continue;
                d.hintA = Mathf.MoveTowards(d.hintA, d.hint && inputEnabled ? 1 : 0, dt * 6);
                d.hoverK = Mathf.MoveTowards(d.hoverK, d.hovered && inputEnabled && !d.dragging ? 1 : 0, dt * 10);
                float a = Mathf.Max(d.hintA * pulse, d.hoverK * .9f); d.outline.enabled = a > .01f;
                if (d.outline.enabled) { var c = d.outline.color; c.a = a; d.outline.color = c; }
            }
        }

        void HandleInput(Camera cam)
        {
            var S = Game.I.S; Vector3 m = Input.mousePosition; Vector3 w = cam.ScreenToWorldPoint(new Vector3(m.x, m.y, -cam.transform.position.z)); Vector2 pw = w;
            if (drag == null)
            {
                var hov = Pick(cam, m); if (hov != null && (hov.busy || hov.i >= S.dice.Count)) hov = null;
                if (hov != hoverD) { if (hoverD != null) hoverD.hovered = false; hoverD = hov; if (hov != null) hov.hovered = true; }
                if (Input.GetMouseButtonDown(1) && hov != null && hov.i < S.dice.Count) { OnPlace?.Invoke(hov.i, S.dice[hov.i].at == Rules.Tray ? Rules.Def : Rules.Tray); return; }   // 우클릭: 방어칸 ↔ 트레이
                if (hov != null && hov.i < S.dice.Count && Rules.Has(S, "flip") && (Input.GetMouseButtonDown(2) || Input.GetKeyDown(KeyCode.T)) && (Game.I.tut == null || !Game.I.tut.BlocksKeys))
                {   // 뒤집개: 트레이 주사위를 7-눈으로
                    if (Rules.CanFlip(S, hov.i) && Rules.Flip(S, hov.i)) { Snd("ui_click"); Game.I.AfterChange(); StartCoroutine(HeldReact(hov, true)); Game.I.hud.PulseRelic("flip"); }
                    else { StartCoroutine(HeldReact(hov, true)); Snd("deny"); }
                    return;
                }
                if (Input.GetMouseButtonDown(0) && hov != null && hov.bound) { StartCoroutine(HeldReact(hov, true)); Snd("deny"); }   // 잠긴 주사위는 못 옮긴다
                else if (Input.GetMouseButtonDown(0) && hov != null) { drag = hov; dragActive = false; dragT = Time.unscaledTime; dragP0 = pw; grab = (Vector2)hov.pos - pw; }
                else if (Input.GetMouseButtonDown(0))
                {   // 빈 곳 클릭: 공격칸·방어칸이면 숫자키 배치 대상으로 고른다
                    var b = Game.I.board; int at = b.SlotAt(new Vector3(pw.x, pw.y, 0));
                    b.selAt = at == Rules.Tray || at == -99 || at == b.selAt ? -99 : at; if (b.selAt != -99) Snd("ui_click");
                }
                return;
            }
            if (!dragActive && (Time.unscaledTime - dragT > .2f || (pw - dragP0).magnitude >= .15f)) BeginDrag(drag);
            if (dragActive) UpdateDrag(drag, pw);
            if (Input.GetMouseButtonUp(0))
            {
                var d = drag; drag = null; bool act = dragActive; dragActive = false;
                if (!act) Click(d, S); else Drop(d, pw, S);
            }
        }

        // 숫자키 n(1부터) = 접시 왼쪽에서 n번째 자리의 주사위 (자리는 굴릴 때 정해지고 놓아도 번호가 안 바뀐다)
        // 마우스 아래 공격칸·방어칸 (없으면 -99). 숫자키는 고른 칸이 없을 때 이 칸에 놓는다
        public int MouseSlot()
        {
            var cam = Cam(); if (cam == null || Game.I == null || Game.I.board == null) return -99; Vector3 m = Input.mousePosition;
            int at = Game.I.board.SlotAt(cam.ScreenToWorldPoint(new Vector3(m.x, m.y, -cam.transform.position.z))); return at == Rules.Tray ? -99 : at;
        }
        public int DieAtSpot(int n)
        {
            var S = Game.I.S; foreach (var d in ds) if (d.spot == n - 1 && d.i < S.dice.Count && d.rolled && !d.gone && !d.busy && S.dice[d.i].at == Rules.Tray) return d.i;
            return -1;
        }
        TextMesh[] spotNum;
        void SyncSpotNums()
        {
            var S = Game.I ? Game.I.S : null; bool on = S != null && inputEnabled && (Game.I.board.selAt != -99 || MouseSlot() != -99);
            if (spotNum == null) { spotNum = new TextMesh[9]; for (int k = 0; k < 9; k++) { spotNum[k] = Gfx.Text(transform, (k + 1).ToString(), .26f, Ui.InkAccent, 60, Vector3.zero); } }   // 양피지 트레이 위라 진한 잉크
            for (int k = 0; k < 9; k++)
            {
                int i = on ? DieAtSpot(k + 1) : -1; spotNum[k].gameObject.SetActive(i >= 0);
                if (i >= 0) spotNum[k].transform.localPosition = new Vector3(ds[i].pos.x, trayN > 6 ? ds[i].pos.y - DIE * .58f : Layout.Tray.y - DIE * .75f, Layout.ZPop);
            }
        }

        void Click(D d, State S)
        {
            if (d.i >= S.dice.Count) return; var sd = S.dice[d.i];
            int sel = Game.I.board.selAt;
            if (sd.at == Rules.Tray && sel != -99) { OnPlace?.Invoke(d.i, sel); return; }   // 칸을 골라 둔 상태면 클릭 = 그 칸에 놓기
            if (sd.at == Rules.Tray) { if (!sd.curse) OnToggleLock?.Invoke(d.i); else StartCoroutine(HeldReact(d, true)); }
            else OnPlace?.Invoke(d.i, Rules.Tray);
        }

        void BeginDrag(D d)
        {
            dragActive = true; d.dragging = true; StopMotion(d); d.hovered = false; tiltCur = Vector2.zero; hoverAt = -99; Snd("die_pick");
            float s0 = d.size; StartCoroutine(Tw.Run(.08f, Ease.OutBack, k => d.size = Mathf.LerpUnclamped(s0, DIE * 1.15f, k), d.root));
        }

        void UpdateDrag(D d, Vector2 pw)
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f); Vector2 p = d.pos, tg = pw + grab * .3f, np = Vector2.Lerp(p, tg, 1 - Mathf.Exp(-18 * dt)); Vector2 vel = (np - p) / dt;
            d.pos = new Vector3(np.x, np.y, Mathf.Lerp(d.pos.z, Layout.ZDrag, 1 - Mathf.Exp(-20 * dt))); d.h = Mathf.MoveTowards(d.h, .6f, dt * 10);
            Vector2 want = new Vector2(Mathf.Clamp(vel.y * 1.6f, -15, 15), Mathf.Clamp(-vel.x * 1.6f, -15, 15)); tiltCur = Vector2.Lerp(tiltCur, want, 1 - Mathf.Exp(-12 * dt)); d.tilt = Quaternion.Euler(tiltCur.x, tiltCur.y, 0);
            int at = Game.I.board.SlotAt(new Vector3(pw.x, pw.y, 0)); if (at != hoverAt) { hoverAt = at; Game.I.board.SetHover(at); }
        }

        void Drop(D d, Vector2 pw, State S)
        {
            Game.I.board.SetHover(-99); hoverAt = -99; d.dragging = false; var sd = S.dice[d.i];
            int at = Game.I.board.SlotAt(new Vector3(pw.x, pw.y, 0)); bool ok = at != -99 && at != sd.at;
            if (ok && at != Rules.Tray) { int c = 0; for (int k = 0; k < S.dice.Count; k++) if (k != d.i && S.dice[k].at == at) c++; if (c >= Rules.MaxPerSlot) { ok = false; Snd("deny"); } }
            d.dirty = true;   // Sync가 안 불리면(거부) 아래에서 되돌림
            if (ok) { OnPlace?.Invoke(d.i, at); StartCoroutine(AfterDrop(d)); }
            else { Sync(S); }
        }
        IEnumerator AfterDrop(D d) { yield return null; if (d.dirty && Game.I.S != null) Sync(Game.I.S); }

        void CancelDrag()
        {
            if (drag == null) return; var d = drag; drag = null; bool act = dragActive; dragActive = false;
            if (act && Game.I != null) { Game.I.board.SetHover(-99); hoverAt = -99; d.dragging = false; d.dirty = true; if (Game.I.S != null) Sync(Game.I.S); }
        }

        // ================= 매 프레임 적용 =================
        void LateUpdate()
        {
            foreach (var d in ds)
            {
                if (!d.visible) continue;
                float sc = d.size / DIE * d.punch * (1 + d.h * .09f) * (1 + .04f * d.hoverK);
                d.root.localPosition = new Vector3(d.pos.x, d.pos.y + d.jump + d.arc, d.pos.z - d.h * .3f);
                d.root.localScale = Vector3.one * Mathf.Max(sc, .0001f); d.root.localRotation = d.tilt;
                d.body.localRotation = Quaternion.AngleAxis(d.spinZ, Vector3.forward) * Quaternion.AngleAxis(d.spin, Vector3.up) * d.wobQ * d.rot;
                // 블롭 그림자: 높이에 따라 멀어지고 커지고 옅어짐
                float he = d.h + (d.jump + d.arc) * 1.2f + (d.dragging ? .6f : 0), kk = Mathf.Clamp01(he / 2f), ss = d.size / DIE * d.punch;
                d.shadow.transform.localPosition = new Vector3(d.pos.x + (.05f + .13f * kk) * ss, d.pos.y - (.06f + .12f * kk) * ss - .02f, -.6f);
                d.shadow.transform.localScale = new Vector3(1.15f, .95f, 1) * (DIE * ss * (1 + .6f * kk));
                var shc = d.shadow.color; shc.a = Mathf.Clamp01(.5f * (1 - .6f * kk) * d.shadowK) * Mathf.Min(1, d.punch * 2); d.shadow.color = shc;
                // 링
                d.ringG.enabled = d.ringGA > .01f; if (d.ringG.enabled) { var c = Pal.Gold; c.a = d.ringGA * d.ringFlash; d.ringG.color = c; d.ringG.transform.localScale = Vector3.one * d.ringGS; }
                d.ringV.enabled = d.ringVA > .01f; if (d.ringV.enabled) { var c = Pal.Violet; c.a = d.ringVA * d.ringFlash; d.ringV.color = c; }
                if (!d.tinted || d.appliedKind != d.kind || d.appliedGlow != d.glow || d.appliedCurse != d.curseShown || d.appliedBonus != d.bonus || d.appliedRusty != d.rusty || d.appliedEnch != d.ench)
                {
                    d.tinted = true; d.appliedKind = d.kind; d.appliedGlow = d.glow; d.appliedCurse = d.curseShown; d.appliedBonus = d.bonus; d.appliedRusty = d.rusty; d.appliedEnch = d.ench; d.mr.GetPropertyBlock(mpb);
                    mpb.SetColor("_Color", d.rusty ? RustTint : d.curseShown ? CurseTint : d.kind != null ? Color.Lerp(Color.white, KindCol(d.kind), .8f) : d.ench != null ? Color.Lerp(Color.white, Gfx.Hex(Rules.EnchColor(d.ench)), .55f) : DieTint(d.i)); /* 인첸트 주사위는 그 색 (Core/Enchant.cs) */ mpb.SetColor("_EmissionColor", d.glowCol * (d.glow * .55f)); d.mr.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
