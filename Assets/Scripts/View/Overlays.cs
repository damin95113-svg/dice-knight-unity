// W-ui 오버레이 화면: 타이틀(B01) · 보상(B18) · 게임오버/승리+정산(B19~B21) · 규칙 · 도감 · 타일 와이프. Hud가 호출한다.
// 모든 오버레이는 열 때 만들고 닫을 때 지운다(할당은 열 때만). 입력은 Hud.Modal로 HUD/게임에 알린다.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays : MonoBehaviour   // 상점·눈 강화·상점 안내는 ShopView.cs
    {
        Hud hud; int active; public bool Open => active > 0;
        public int LastScrap;
        public void Init(Hud h) { hud = h; }

        Transform NewRoot(string n) { var g = Gfx.Go(n, transform).transform; g.position = new Vector3(0, 0, Layout.ZOverlay); return g; }
        static Color A(Color c, float a) { c.a = a; return c; }
        static Color Mix(uint a, uint b, float t) => Color.Lerp(Gfx.Hex(a), Gfx.Hex(b), t);

        // 글자 하나씩 찍는 큰 제목
        List<TextMesh> Letters(Transform p, string s, float size, Color col, float y, int order)
        {
            var L = new List<TextMesh>(); float tot = 0; foreach (char c in s) tot += c == ' ' ? size * .45f : Ui.CharW(c, size) * 1.04f;
            float x = -tot / 2;
            foreach (char c in s)
            {
                float w = c == ' ' ? size * .45f : Ui.CharW(c, size) * 1.04f;
                if (c != ' ') { var t = Gfx.TextS(p, c.ToString(), size, col, order, new Vector3(x + w / 2, y, 0)); t.gameObject.SetActive(false); L.Add(t); }
                x += w;
            }
            return L;
        }
        IEnumerator Stamp(List<TextMesh> L, float gap, float from, bool shake)
        {
            foreach (var t in L)
            {
                t.gameObject.SetActive(true); var tr = t.transform; Ui.Snd("title_stamp"); if (shake && Game.I) Game.I.Shake(.03f, .1f);
                StartCoroutine(Tw.Run(.18f, Ease.OutBack, k => { if (tr) tr.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1, k); }));
                yield return Tw.Wait(gap);
            }
        }

        // ───────────────────────── 타일 와이프 (B01-6) ─────────────────────────
        const int WC = 15, WR = 9; Transform wroot; SpriteRenderer[] wt;
        public IEnumerator Wipe(bool cover, bool ember = false)
        {
            if (!wroot)
            {
                wroot = Gfx.Go("wipe", transform).transform; wroot.position = new Vector3(0, 0, Layout.ZOverlay - 3); wt = new SpriteRenderer[WC * WR];
                for (int c = 0; c < WC; c++) for (int r = 0; r < WR; r++) wt[c * WR + r] = Gfx.Spr(wroot, Gfx.Pixel(), Color.white, 190, new Vector3((c - (WC - 1) / 2f) * 1.3f, (r - (WR - 1) / 2f) * 1.3f, 0), "t");
            }
            for (int c = 0; c < WC; c++) for (int r = 0; r < WR; r++) { var col = Mix(0x231b35, 0x1f182f, (c + r) % 2); wt[c * WR + r].color = ember ? Color.Lerp(col, Pal.Ember, .15f) : col; }
            wroot.gameObject.SetActive(true); Ui.Snd("wipe"); float total = .2f + .03f * (WC - 1);
            for (float t = 0; t <= total + .02f; t += Time.deltaTime)
            {
                for (int c = 0; c < WC; c++) { float k = Mathf.Clamp01((t - c * .03f) / .2f); float sx = (cover ? k : 1 - k) * 1.31f; for (int r = 0; r < WR; r++) wt[c * WR + r].transform.localScale = new Vector3(sx, 1.31f, 1); }
                yield return null;
            }
            for (int i = 0; i < wt.Length; i++) wt[i].transform.localScale = new Vector3(cover ? 1.31f : 0, 1.31f, 1);
            if (!cover) wroot.gameObject.SetActive(false);
        }

        // ───────────────────────── 검은 페이드 (출정 로딩, 사용자 2026-12-20) ─────────────────────────
        SpriteRenderer fadeSr;
        public IEnumerator Fade(bool cover, float dur)
        {
            if (!fadeSr) { var g = Gfx.Go("fade", transform); g.transform.position = new Vector3(0, 0, Layout.ZTut - 1);   /* 카메라(z -10) 바로 앞: 모든 것 위, near clip 안 */ fadeSr = Gfx.Spr(g.transform, Gfx.Pixel(), Color.black, 300, default, "black"); fadeSr.transform.localScale = new Vector3(40, 24, 1); }
            fadeSr.gameObject.SetActive(true); float a0 = cover ? 0 : 1, a1 = cover ? 1 : 0;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime) { fadeSr.color = new Color(0, 0, 0, Mathf.Lerp(a0, a1, Ease.InOutQuad(t / dur))); yield return null; }
            fadeSr.color = new Color(0, 0, 0, a1); if (!cover) fadeSr.gameObject.SetActive(false);
        }
        // 검은 화면이 덮인 동안 가운데 큰 글씨 + 작은 글씨가 떠올랐다 사라진다 (막 전환, 사용자 2026-12-21)
        public IEnumerator FadeCaption(string big, string small, float dur)
        {
            var g = Gfx.Go("fadeCap", transform); g.transform.position = new Vector3(0, 0, Layout.ZTut - 1.1f);
            var tb = Gfx.TextS(g.transform, big, .9f, Pal.Gold, 302, new Vector3(0, .35f, 0)); var ts = Gfx.TextS(g.transform, small ?? "", Ds.T24, Pal.Ink, 302, new Vector3(0, -.55f, 0));
            Ui.Snd("card_deal", .8f);
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur, a = Mathf.Clamp01(Mathf.Min(k / .25f, (1 - k) / .25f)); tb.color = A(Pal.Gold, a); ts.color = A(Pal.Ink, a * .85f);
                g.transform.localScale = Vector3.one * (.94f + .06f * Ease.OutCubic(Mathf.Min(1, k * 2.5f))); yield return null;
            }
            Destroy(g);
        }

        // ───────────────────────── 타이틀 (B01) ─────────────────────────
        // 인트로 (사용자 2026-12-22): 검정 → 불씨 → 용광로 쪽부터 빛이 열리며 줌아웃 → 로고 '쾅' → 버튼이 차례로.
        // 화면 값은 모두 시각 t의 함수라 건너뛰기 = t를 끝으로 옮기기. 실행 후 처음 한 번만 풀버전, 다시 오면 0.5초 페이드.
        const float LogoY = 2.6f, IntroEnd = 3.75f, Slam = 2.22f;   // 로고: 상단 중앙, 버튼(-4.4) 위
        public static bool IntroSeen;   // QA가 두 번째 풀 인트로(건너뛰기 검사)를 위해 되돌린다
        static readonly float[] QaAt = { .3f, 1.2f, 1.5f, 2f, 2.25f, 2.3f, 3f, 3.8f };
        static Sprite rampSp;
        static Sprite Ramp()   // 1유닛 폭: 왼쪽 2/3 검정, 오른쪽 1/3에서 투명으로. 왼쪽으로 밀면 오른쪽(용광로)부터 밝아진다
        {
            if (rampSp) return rampSp; const int n = 96;
            var tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n];
            for (int x = 0; x < n; x++) px[x] = new Color32(0, 0, 0, (byte)(255 * (1 - Mathf.SmoothStep(0, 1, (x - 64f) / 32f))));
            tex.SetPixels32(px); tex.Apply();
            return rampSp = Sprite.Create(tex, new Rect(0, 0, n, 1), new Vector2(.5f, .5f), n);
        }
        // 버튼 통째 알파 (Btn.Tick이 칠한 뒤 곱한다)
        class Fader
        {
            readonly SpriteRenderer[] s; readonly TextMesh[] t; readonly float[] sa, ta;
            public Fader(Transform r) { s = r.GetComponentsInChildren<SpriteRenderer>(true); t = r.GetComponentsInChildren<TextMesh>(true); sa = Array.ConvertAll(s, x => x.color.a); ta = Array.ConvertAll(t, x => x.color.a); }
            public void Set(float k) { for (int i = 0; i < s.Length; i++) s[i].color = A(s[i].color, sa[i] * k); for (int i = 0; i < t.Length; i++) t[i].color = A(t[i].color, ta[i] * k); }
        }

        public IEnumerator Title(Action covered = null)
        {
            active++; var root = NewRoot("title"); const int B = 100;
            bool full = !IntroSeen; IntroSeen = true; int startFrame = Time.frameCount;
            Ui.Rect(root, new Vector2(20, 12), Pal.Abyss, B);
            var backdrop = Gfx.Backdrop(root, "title_bg", B + 1, .25f);   // 대장간 그림
            // 용광로·횃불 불빛: 그림 픽셀 좌표(1672x941, ppu 100) → 배경의 자식이라 화면비·줌을 그대로 따라간다
            SpriteRenderer Light(float px, float py, float s)
            {
                var g = Gfx.Spr(backdrop ? backdrop.transform : root, Gfx.Glow(), Color.clear, B + 2, new Vector3((px - 836) / 100f, (470.5f - py) / 100f, -.02f), "light");
                g.transform.localScale = Vector3.one * s; g.sharedMaterial = Gfx.Additive(); return g;
            }
            var furnace = Light(1560, 470, 9); var core = Light(1590, 500, 3.6f); var torchA = Light(45, 405, 1.5f); var torchB = Light(345, 485, 1.5f);
            // 검정 속 횃불 불꽃 (사용자 2026-12-23 오프닝 연출): 막(B+3) 위라 방이 열리기 전에 왼쪽·오른쪽 차례로 켜진다
            var flA = Light(45, 405, .9f); var flB = Light(345, 485, .9f); flA.sortingOrder = flB.sortingOrder = B + 4;
            var ring = Gfx.Spr(root, Gfx.Glow(), Color.clear, B + 11, new Vector3(0, LogoY - .4f, 0), "slamRing"); ring.sharedMaterial = Gfx.Additive();   // 로고 쾅 금빛 고리
            bool[] lit2 = { !full, !full };
            var reveal = Gfx.Spr(root, Ramp(), Color.white, B + 3, default, "reveal"); reveal.transform.localScale = new Vector3(60, 14 * 96, 1);
            // 불씨: 풀 (아래에서 떠올라 흔들리며 사라짐). 매 프레임 할당 없음
            const int NM = 40; var em = new SpriteRenderer[NM]; var eAge = new float[NM]; var eLife = new float[NM]; var eV = new Vector3[NM]; float spawn = 0;
            for (int i = 0; i < NM; i++) { em[i] = Ui.Rect(root, Vector2.one, Pal.Ember, B + 4, default, "ember"); em[i].enabled = false; }
            void Embers(float dt, float rate)
            {
                for (spawn += rate * dt; spawn >= 1; spawn--)
                    for (int i = 0; i < NM; i++)
                    {
                        if (em[i].enabled) continue;
                        float sz = UnityEngine.Random.value < .7f ? .06f : .11f;   // 그림 픽셀 1~2칸
                        em[i].transform.localPosition = new Vector3(UnityEngine.Random.value < .6f ? UnityEngine.Random.Range(3.5f, 10f) : UnityEngine.Random.Range(-10f, 10f), -6.2f, 0);   // 60%는 용광로 쪽
                        em[i].transform.localScale = new Vector3(sz, sz, 1); em[i].color = A(UnityEngine.Random.value < .3f ? Pal.Gold : Pal.Ember, 0);
                        eAge[i] = 0; eLife[i] = UnityEngine.Random.Range(2.5f, 5f); eV[i] = new Vector3(UnityEngine.Random.Range(.6f, 1.6f), UnityEngine.Random.Range(0f, 6.28f), UnityEngine.Random.Range(.2f, .6f));
                        em[i].enabled = true; break;
                    }
                for (int i = 0; i < NM; i++)
                {
                    if (!em[i].enabled) continue; eAge[i] += dt; float k = eAge[i] / eLife[i]; if (k >= 1) { em[i].enabled = false; continue; }
                    var tr = em[i].transform; var p = tr.localPosition; p.y += eV[i].x * dt; p.x += Mathf.Sin(eAge[i] * 2.1f + eV[i].y) * eV[i].z * dt; tr.localPosition = p;
                    em[i].color = A(em[i].color, Mathf.Min(1, eAge[i] / .3f) * (1 - k) * .9f);
                }
            }
            var logoArt = Gfx.Art("title_logo");
            var logo = Gfx.Spr(root, logoArt, Color.clear, B + 12, new Vector3(0, LogoY, 0), "title logo");
            float ls = logoArt ? Mathf.Min(8f / logoArt.bounds.size.x, 4.4f / logoArt.bounds.size.y) : 1;
            var titleGlow = Gfx.Spr(root, Gfx.Glow(), Color.clear, B + 11, new Vector3(0, LogoY, 0), "tglow"); titleGlow.transform.localScale = new Vector3(9, 2.6f, 1); titleGlow.sharedMaterial = Gfx.Additive();
            var flash = Gfx.Spr(root, Gfx.Pixel(), Color.clear, B + 20, default, "flash"); flash.transform.localScale = new Vector3(40, 24, 1);
            var veil = Gfx.Spr(root, Gfx.Pixel(), full ? Color.clear : Color.black, B + 21, default, "veil"); veil.transform.localScale = new Vector3(40, 24, 1);
            TextMesh rec = Meta.D != null && (Meta.D.best > 0 || Meta.D.wins > 0) ? Gfx.Text(root, "최고 " + Meta.D.best + "층 · 승리 " + Meta.D.wins, Ds.T24, A(Pal.Mute, 0), B + 12, new Vector3(0, -5.12f, 0)) : null;
            var build = Game.I ? Game.I.transform.Find("build") : null; var buildTm = build ? build.GetComponent<TextMesh>() : null;   // Game이 만든 빌드 번호 (맨 위층) — 검은 화면 위에 뜨지 않게
            // 버튼: 나오는 순서대로 (규칙 · 모험 시작 · 도감). 사이 84px, 화면 아래 여백 52px, 기록 줄은 버튼 아래 12px (Ds)
            const float TitleBtnY = -5.4f + Ds.S52 + .45f, TitleBtnX = 1.4f + Ds.S84 + .76f;
            var bRule = new Btn(root, new Vector2(-TitleBtnX, TitleBtnY), Ds.ChipS, Pal.Btn, Pal.Line, B + 14, "rules"); bRule.Label("규칙", Ds.T24, Pal.Ink, Ds.At(Ds.ChipS2Face, Ds.T24));
            var start = new Btn(root, new Vector2(0, TitleBtnY), Ds.BtnGold, Pal.Gold, Pal.Dark(Pal.Gold), B + 14, "start"); Gfx.Display(start.Label("모험 시작", Ds.T36, Pal.Pip, Ds.GoldLabel + Ds.InkD36)); start.pulseAmp = .02f;
            var bCodex = new Btn(root, new Vector2(TitleBtnX, TitleBtnY), Ds.ChipS, Pal.Btn, Pal.Line, B + 14, "codex"); bCodex.Label("도감", Ds.T24, Pal.Ink, Ds.At(Ds.ChipS2Face, Ds.T24));
            Ui.ArtBox(bRule.box, "chip_s2"); Ui.ArtBox(start.box, "start_btn"); Ui.ArtBox(bCodex.box, "chip_s2");   // 새 UI 통짜 그림 (사용자 2026-12-22)
            var btns = new[] { bRule, start, bCodex }; var fade = Array.ConvertAll(btns, b => new Fader(b.root));
            bool go = false, wantHelp = false, wantCodex = false, ready = false, slammed = !full, skipShot = false;
            start.click = () => go = true; bRule.click = () => wantHelp = true; bCodex.click = () => wantCodex = true;
            float t = full ? 0 : IntroEnd, age = 0, tStart = 0, skipAge = 0; int skipFrame = -1, shot = 0;

            while (!go)
            {
                float dt = Time.unscaledDeltaTime, now = Time.unscaledTime; t += dt; age += dt;
                // 건너뛰기: 아무 키·클릭·터치 → 끝 상태. 이 입력은 여기서 소비 (손을 뗀 다음 프레임부터 버튼이 산다)
                if (t < IntroEnd && (Input.anyKeyDown || Qa.Active && Qa.ClickFrame > startFrame)) { t = IntroEnd; slammed = true; lit2[0] = lit2[1] = true; skipFrame = Time.frameCount; skipAge = age; }
                // 횃불 점화: .3초 왼쪽, .55초 오른쪽. 켜질 때 한 번 확 타올랐다(×2.2) 가라앉는다
                for (int f = 0; f < 2; f++)
                {
                    float t0 = f == 0 ? .3f : .55f, s = t - t0, on = Mathf.Clamp01(s / .08f), flare = 1 + 1.2f * Mathf.Clamp01(1 - s / .45f);
                    var fs = f == 0 ? flA : flB; float flick = .75f + .25f * Mathf.PerlinNoise(now * 7, f * 3.1f);
                    fs.color = A(Pal.Ember, s < 0 ? 0 : .42f * on * flare * flick); fs.transform.localScale = Vector3.one * (.9f * (s < 0 ? 1 : flare * .6f + .4f));
                    if (!lit2[f] && s >= 0) { lit2[f] = true; Ui.Snd("forge_whoosh", 1.25f + .15f * f, .35f); Gfx.Burst(fs.transform.position, Pal.Ember, 7, 2.2f, .06f, .45f, 1.2f, B + 5, true, Gfx.Pixel()); }
                }
                // 배경: 오른쪽부터 열리는 검은 막 + 1.08→1 줌아웃
                float rev = Ease.InOutQuad(Mathf.Clamp01((t - .8f) / 1.4f));
                reveal.transform.localPosition = new Vector3(-40 * rev, 0, 0); reveal.enabled = rev < 1;
                Gfx.Cover(backdrop); if (backdrop) backdrop.transform.localScale *= Mathf.Lerp(1.08f, 1, Ease.OutCubic(Mathf.Clamp01((t - .8f) / 1.8f)));
                // 상시: 용광로 불빛 일렁임 · 횃불 깜빡임 · 불씨
                float lit = Mathf.Clamp01((t - .9f) / 1.2f), fl = .85f + .08f * Mathf.Sin(now * 7.3f) + .05f * Mathf.Sin(now * 12.9f + 1) + .2f * (Mathf.PerlinNoise(now * 2.3f, .5f) - .5f);
                furnace.color = A(Pal.Ember, .2f * lit * fl); core.color = A(Pal.Gold, .16f * lit * fl);
                torchA.color = A(Pal.Ember, .3f * lit * (.7f + .3f * Mathf.PerlinNoise(now * 6, 1.7f))); torchB.color = A(Pal.Ember, .3f * lit * (.7f + .3f * Mathf.PerlinNoise(now * 6, 4.2f)));
                Embers(dt, t < .4f ? 0 : t < IntroEnd ? 5 : 7);
                // 로고: 위에서 떨어져 '쾅' (1.3→1, 살짝 눌렸다 복귀) + 1프레임~0.1초 흰 플래시
                float lk = Mathf.Clamp01((t - (Slam - .24f)) / .24f), since = t - Slam, sq = since >= 0 ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / .22f)) : 0;
                logo.color = A(Color.white, Mathf.Clamp01(lk * 4));
                logo.transform.localPosition = new Vector3(0, LogoY + 3.2f * (1 - lk * lk), 0);
                logo.transform.localScale = Vector3.one * (ls * Mathf.Lerp(1.3f, 1, lk * lk) * (1 - .06f * sq));
                titleGlow.color = A(Pal.Gold, since < 0 ? 0 : (.08f + .05f * Mathf.Sin(now * 1.6f)) * Mathf.Clamp01(since / .3f) + .4f * (1 - Mathf.Clamp01(since / .4f)));
                flash.color = A(Color.white, since < 0 || since > .1f ? 0 : .75f * (1 - since / .1f));
                { float rk = Mathf.Clamp01(since / .55f); ring.color = A(Pal.Gold, since < 0 || rk >= 1 ? 0 : .38f * (1 - rk) * (1 - rk)); ring.transform.localScale = new Vector3(3 + 15 * Ease.OutCubic(rk), 1.2f + 4.5f * Ease.OutCubic(rk), 1); }   // 쾅 → 금빛 고리가 퍼지며 사라진다
                if (!slammed && since >= 0)
                {
                    slammed = true; Ui.Snd("anvil_strike"); StartCoroutine(Tw.Shake(root, .1f, .28f));
                    var lp = logo.transform.position;
                    for (int s = -1; s <= 1; s += 2) Gfx.Burst(lp + new Vector3(s * 2.6f, -1.1f, 0), s < 0 ? Pal.Gold : Pal.Ember, 16, 6, .1f, .6f, 1.4f, B + 13, true, Gfx.Pixel());
                    Gfx.Burst(lp + new Vector3(0, -1.3f, 0), Pal.Ember, 12, 4, .08f, .5f, 1.4f, B + 13, true, Gfx.Pixel());
                }
                veil.color = A(Color.black, full ? 0 : 1 - Mathf.Clamp01(age / .5f));
                // 버튼: 아래에서 차례로 페이드+슬라이드, 마지막에 기록·빌드 번호
                var m = Ui.Mouse(); bool live = ready && (!Open || active == 1);
                for (int i = 0; i < btns.Length; i++)
                {
                    float k = Ease.OutCubic(Mathf.Clamp01((t - 2.8f - i * .15f) / .3f));
                    btns[i].root.gameObject.SetActive(k > 0); btns[i].offPos = new Vector3(0, -1.2f * (1 - k), 0);
                    btns[i].Tick(m, live, dt); if (!ready) fade[i].Set(k);
                }
                float tail = Mathf.Clamp01((t - 3.3f) / .4f);
                if (rec) rec.color = A(Pal.Mute, .8f * tail);
                if (buildTm && !ready) buildTm.color = A(Pal.Mute, .55f * tail);
                if (!ready && t >= IntroEnd && Time.frameCount != skipFrame && !Input.anyKey) { ready = true; tStart = now; }
                if (Qa.Active)
                {
                    if (skipFrame < 0 && shot < QaAt.Length && t >= QaAt[shot]) Qa.Shot("B01_intro_" + QaAt[shot++].ToString("0.00") + "s");
                    if (skipFrame >= 0 && Time.frameCount == skipFrame + 1) Qa.Shot("B01_skip_next");
                    if (skipFrame >= 0 && !skipShot && age >= skipAge + .5f) { skipShot = true; Qa.Shot("B01_skip_0.5s"); }
                }
                if (ready)
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) go = true;
                    if (Input.GetKeyDown(KeyCode.F1)) wantHelp = true;
                    if (Hud.AutoClick >= 0 && now - tStart >= Hud.AutoClick) go = true;
                    if (wantHelp) { wantHelp = false; yield return Help(); }
                    if (wantCodex) { wantCodex = false; yield return Codex(); }
                }
                yield return null;
            }
            // 퇴장: 로고가 사라짐 → 검은 페이드 → (검은 화면 뒤에서 covered가 다음 화면을 깐다) → 걷힘
            Ui.Snd("ui_click");
            if (Qa.Active) Qa.Burst("TRANS", 60, 6);   // 모험 시작 뒤 6초를 0.1초 간격으로 (전환 검수)
            foreach (var b in btns) b.root.gameObject.SetActive(false);
            yield return Tw.Run(.25f, Ease.OutCubic, k => logo.color = A(Color.white, 1 - k));
            yield return Fade(true, .35f);
            Destroy(root.gameObject); active--;
            covered?.Invoke(); StartCoroutine(Fade(false, .45f));   // 걷히는 동안 다음 화면(허브) 진입 연출이 바로 돈다
        }

        // ───────────────────────── 보상 선택 (B18) ─────────────────────────
        static Color RareCol(int r) => r == 3 ? Pal.Violet : r == 2 ? Pal.Gold : r == 1 ? Pal.Blue : Gfx.Hex(0x9a94a8);   // 3 = 고유 (캐릭터 유물)
        public IEnumerator PickRelic(List<RelicDef> offer, bool canRest, Action<string> done, string title = null, string sub = null, Action<string> onDiscard = null)
        {
            var S = Game.I ? Game.I.S : null; int n = offer.Count + (canRest ? 1 : 0);
            if (n == 0) { done(null); yield break; }
            active++; var root = NewRoot("relic"); const int B = 100; string discard = null;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var og = Gfx.Go("offer", root).transform;   // 교체 단계에서 통째로 숨긴다
            Gfx.TextS(og, title ?? (canRest ? (offer.Count == 0 ? "유물 칸이 가득 찼다" : "유물 선택") : "시작 유물"), Ds.D72, Pal.Gold, B + 10, new Vector3(0, Layout.RewardTitleY + .52f, 0));   // 제목 72 · 12 · 부제 24 · 84 · 카드
            Gfx.Text(og, sub != null ? sub + "   (1~" + n + " 키)" : canRest ? "하나를 고르거나, 쉬어서 체력을 회복한다   (1~" + n + " 키)" : "첫 유물을 고른다   (1~" + n + " 키)", Ds.T24, Pal.Mute, B + 10, new Vector3(0, Layout.RewardTitleY - .08f, 0));
            var cards = new List<Btn>(); int pick = -1; bool live = false;
            for (int i = 0; i < n; i++)
            {
                bool rest = i == offer.Count, tmp = !rest && offer[i].id.StartsWith("die_"); var rd = rest ? null : offer[i]; Color col = rest ? Pal.Green : Gfx.Hex(rd.color); int ii = i;
                int rare = rest || tmp || rd.id.StartsWith("boon_") || rd.id.StartsWith("elite_") ? -1 : Rules.Rarity(rd.id); Color edge = rare < 0 ? col : RareCol(rare);   // 테두리 = 등급색
                var b = new Btn(og, new Vector2((i - (n - 1) / 2f) * Layout.RewardPitch, .01f), Layout.RewardCardSize, Pal.Panel, edge, B + 20, "card");
                if (rare == 2) Gfx.GlowSpr(b.root, Pal.Gold, 3.4f, B + 19);   // 전설: 은은한 금빛
                b.hoverLift = .12f; b.hoverScale = 1.05f; b.enabled = () => live; b.click = () => { if (pick < 0) pick = ii; };
                if (rest)
                {
                    int amt = S != null ? Rules.RestAmt(S) : 0; string d = "체력 " + amt + " 회복" + (S != null ? "\n" + S.hp + " → " + Mathf.Min(S.max, S.hp + amt) : "");
                    var ig = RelicFace(b, null, col, edge, null, "[" + (i + 1) + "]", Pal.Mute, B);
                    Ui.LetterTile(ig, .9f, col, "", B + 24); Ui.Rect(ig, new Vector2(.5f, .14f), Pal.Pip, B + 26); Ui.Rect(ig, new Vector2(.14f, .5f), Pal.Pip, B + 26);
                    b.Label("휴식", Ds.T24, Pal.Ink, new Vector3(0, CardNameY, 0));
                    Gfx.Text(b.root, d, Ds.T24, Pal.Green, B + 24, new Vector3(0, CardDescTop, 0), TextAnchor.UpperCenter).lineSpacing = Ui.DescSpacing;
                }
                else RelicFace(b, rd, col, edge, rare >= 0 ? Rules.RarityName[rare] + (string.IsNullOrEmpty(rd.tag) ? "" : " · " + rd.tag) : tmp ? "임시" : null, "[" + (i + 1) + "]", Pal.Mute, B, rare < 0 && tmp);
                cards.Add(b); b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
            }
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k)));
            float t0 = Time.unscaledTime;
            while (true)
            {
                while (pick < 0)
                {
                    live = Time.unscaledTime - t0 > .5f + .08f * n; if (Hud.AutoClick >= 0 && Time.unscaledTime - t0 >= Mathf.Max(.6f + .08f * n, Hud.AutoClick)) pick = 0; float dt = Time.unscaledDeltaTime; var m = Ui.Mouse();
                    foreach (var b in cards) b.Tick(m, true, dt);
                    if (live) for (int i = 0; i < n; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) pick = i;
                    yield return null;
                }
                // 유물 6칸이 찼는데 유물을 골랐다 → 버릴 유물을 고르는 2단계. Esc = 보상으로 되돌아감
                if (onDiscard == null || S == null || pick == offer.Count || !Rules.RelicFull(S) || offer[pick].id.StartsWith("die_")) break;   // 임시 주사위 카드는 유물 칸을 안 쓴다
                live = false; og.gameObject.SetActive(false);
                yield return DiscardStep(root, S, offer[pick], r => discard = r, B);
                if (discard != null) break;
                og.gameObject.SetActive(true); pick = -1; t0 = Time.unscaledTime - 1f; Ui.Snd("ui_click");
            }
            og.gameObject.SetActive(true); live = false; bool restPick = pick == offer.Count; Ui.Snd(restPick ? "rest" : "relic_get");
            for (int i = 0; i < n; i++)
                if (i != pick) { var b = cards[i]; StartCoroutine(Tw.Run(.2f, Ease.InCubic, k => b.offPos = new Vector3(0, -9 * k, 0))); }
            var cb = cards[pick]; cb.hoverScale = 1.15f; cb.gemBoost = 1; cb.forceHot = true; cb.face = Color.Lerp(Pal.Panel, Pal.Ink, .35f); StartCoroutine(Tw.Run(.12f, null, k => cb.face = Color.Lerp(Color.Lerp(Pal.Panel, Pal.Ink, .35f), Pal.Panel, k)));
            float tt = Time.unscaledTime; while (Time.unscaledTime - tt < .5f) { foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime); cb.offPos = new Vector3(0, .12f, 0); yield return null; }
            yield return Tw.Run(.2f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)));
            Destroy(root.gameObject); active--; if (discard != null) onDiscard(discard); done(restPick ? null : offer[pick].id);
        }
        // 유물 카드 한 장 (card_reward 2.8 x 4.3, 보상 선택·버릴 유물 공용). 안쪽 면(위 1.71 ~ 아래 홈 -1.31) 세로 배치: 8 · 등급 24 · 8 · 그림 90 · 8 · 이름 24 · 8 · 선 2 · 12 · 설명 · 홈 안 키 (Ds 여백)
        const float CardTagY = 1.47f, CardIconY = .86f, CardNameY = .21f, CardRuleY = 0, CardDescTop = -.13f, CardDescH = 1.1f, CardKeyY = -1.49f;
        // 호버 배치: 아이콘 48 (등급 줄 아래) · 이름 12 · 선 · 설명 36 이 홈 위까지
        const float HotIconY = .98f, HotNameY = .62f, HotRuleY = .52f, HotDescTop = .42f, HotDescBot = -1.27f;
        Transform RelicFace(Btn b, RelicDef rd, Color col, Color edge, string tag, string key, Color keyCol, int B, bool muteTag = false)
        {
            Ui.ArtBox(b.box, "card_reward");   // 위·아래 보석은 그림(아틀라스 도트) 그대로 보인다 — 덧그리던 등급색 마름모 없앰 (사용자 2026-12-24)
            b.gemLit = b.box.art; b.gemAt = new Vector3(0, 2.06f, 0); b.gemCol = Color.Lerp(Pal.Violet, Color.white, .35f);   // 위 보석: 라벤더 빛이 느리게 맥동하며 틀을 비춘다 (UiLit + 가산 후광)
            b.gemGlow = Gfx.GlowSpr(b.root, A(b.gemCol, 0), .9f, B + 23, b.gemAt);
            if (tag != null) Gfx.Text(b.root, tag, Ds.T24, muteTag ? Pal.Mute : edge, B + 24, new Vector3(b.size.x / 2 - .4f, CardTagY, 0), TextAnchor.MiddleRight);
            var ig = Gfx.Go("icon", b.root, new Vector3(0, CardIconY, 0)).transform;
            Gfx.Text(b.root, key, Ds.T24, keyCol, B + 24, new Vector3(0, CardKeyY, 0));   // 그림 아래 홈 가운데
            if (rd == null) return ig;
            if (PxArt.Icon(ig, "relic_" + rd.id, .9f, B + 24) == null) Ui.LetterTile(ig, .9f, col, Ui.First(rd.name), B + 24);
            var nameT = b.Label(Ui.Fit(rd.name, Ds.T24, 2.4f), Ds.T24, Pal.Ink, new Vector3(0, CardNameY, 0));
            var rule = Ui.Rect(b.root, new Vector2(1.92f, .02f), A(Pal.Line, .9f), B + 24, new Vector3(0, CardRuleY, 0));   // 이름과 설명 사이 구분선
            var dT = Gfx.Text(b.root, "", Ds.T24, Pal.Ink, B + 24, new Vector3(0, CardDescTop, 0), TextAnchor.UpperCenter); string ds = Ui.Desc(rd.desc); Ui.DescFit(dT, ds, 2.4f, CardDescH);   // 아래 홈 위까지
            HoverFace(b, ig, nameT, rd.name, rule.transform, dT, ds, 2.4f, B + 24, new Vector4(CardIconY, CardNameY, CardRuleY, CardDescTop), new Vector4(HotIconY, HotNameY, HotRuleY, HotDescTop), HotDescBot);
            return ig;
        }
        // 호버 카드 (사용자 2026-12-24): 아이콘·이름이 작아지며 위로, 설명은 36px로 커져 아래 넓은 칸을 채운다. lo/hi = 평소/호버 y (아이콘·이름·선·설명 위), hiBot = 호버 설명 아래 끝.
        // 글자는 24·12·36 격자 그대로 찍히게 두 벌을 만들어 전환 가운데서 바꿔 낀다 (색 글자 <color>는 알파로 못 섞는다). 카드 확대(hoverScale)는 끈다: 1.05배면 36px 획이 깨진다
        static void HoverFace(Btn b, Transform ig, TextMesh name, string nm, Transform rule, TextMesh desc, string text, float w, int ord, Vector4 lo, Vector4 hi, float hiBot)
        {
            var d36 = Gfx.Text(desc.transform.parent, "", Ds.T36, Pal.Ink, ord, desc.transform.localPosition, TextAnchor.UpperCenter, "desc36"); Ui.DescFit(d36, text, w, hi.w - hiBot, Ds.T36);
            var n12 = Gfx.TextS(name.transform.parent, Ui.Fit(nm, Ds.T12, w), Ds.T12, name.color, ord, name.transform.localPosition, TextAnchor.MiddleCenter, "name12");
            d36.gameObject.SetActive(false); n12.gameObject.SetActive(false); b.hoverScale = 1;
            Vector3 dS = desc.transform.localScale, d36S = d36.transform.localScale, nS = name.transform.localScale, n12S = n12.transform.localScale; float dx = desc.transform.localPosition.x, f = -1;
            b.hoverFx = e =>
            {
                if (f < 0) { var ico = ig.Find("ico"); var sr = ico ? ico.GetComponent<SpriteRenderer>() : null; f = sr && sr.sprite ? .48f / (sr.sprite.bounds.size.y * ico.localScale.y) : .55f; }   // 픽셀 아이콘은 48px (24칸 x2) 로 끝난다
                bool big = e >= .5f; Vector3 Y(float y) => new Vector3(0, Ds.Snap(y), 0);
                ig.localPosition = Y(Mathf.Lerp(lo.x, hi.x, e)); ig.localScale = Vector3.one * Mathf.Lerp(1, f, e);
                name.gameObject.SetActive(!big); n12.gameObject.SetActive(big); name.transform.localPosition = n12.transform.localPosition = Y(Mathf.Lerp(lo.y, hi.y, e));
                name.transform.localScale = nS * Mathf.Lerp(1, .5f, e); n12.transform.localScale = n12S * Mathf.Lerp(2, 1, e);
                rule.localPosition = Y(Mathf.Lerp(lo.z, hi.z, e));
                desc.gameObject.SetActive(!big); d36.gameObject.SetActive(big); desc.transform.localPosition = d36.transform.localPosition = Y(Mathf.Lerp(lo.w, hi.w, e)) + new Vector3(dx, 0, 0);
                desc.transform.localScale = dS * Mathf.Lerp(1, 1.5f, e); d36.transform.localScale = d36S * Mathf.Lerp(2 / 3f, 1, e);
            };
        }
        // 교체 2단계: 위에 새 유물 한 장, 아래에 가진 유물 6장. 고른 유물 id를 result로, Esc면 null.
        IEnumerator DiscardStep(Transform root, State S, RelicDef nw, Action<string> result, int B)
        {
            var g = Gfx.Go("swap", root).transform; int n = S.relics.Count; bool live = false; int pick = -1;
            // 세로 배치 (화면 가운데 맞춤, Ds 여백): 제목 72 · 12 · 부제 24 · 32 · 새 유물 184 · 52 · 가진 유물 카드 430
            Gfx.TextS(g, "버릴 유물을 고른다", Ds.D72, Pal.Gold, B + 10, new Vector3(0, 3.67f, 0));
            Gfx.Text(g, "1~" + n + " 키 선택 · Esc 돌아가기", Ds.T24, Pal.Mute, B + 10, new Vector3(0, 3.07f, 0));
            // 가로 카드 (새 유물): 왼쪽 아이콘, 오른쪽 이름 + 설명. 안쪽 여백 12
            var nb = new Btn(g, new Vector2(0, 1.71f), new Vector2(5.4f, 1.84f), Pal.Panel, Gfx.Hex(nw.color), B + 20, "new");
            {
                var ig = Gfx.Go("icon", nb.root, new Vector3(-2.12f, 0, 0)).transform;
                if (PxArt.Icon(ig, "relic_" + nw.id, .8f, B + 24) == null) Ui.LetterTile(ig, .8f, Gfx.Hex(nw.color), Ui.First(nw.name), B + 24);
                nb.Label(Ui.Fit(nw.name, Ds.T24, 3f), Ds.T24, Pal.Ink, new Vector3(-1.52f, .68f, 0), TextAnchor.MiddleLeft);
                Gfx.Text(nb.root, "새 유물", Ds.T24, Pal.Gold, B + 24, new Vector3(2.58f, .68f, 0), TextAnchor.MiddleRight);
                Ui.DescFit(Gfx.Text(nb.root, "", Ds.T24, Pal.Ink, B + 24, new Vector3(-1.52f, .48f, 0), TextAnchor.UpperLeft), Ui.Desc(nw.desc), 4.1f, 1.28f);
            }
            float pitch = Ds.Snap(Mathf.Min(2.8f + Ds.S12, (19.2f - 2 * Ds.S52 - 2.8f) / Mathf.Max(1, n - 1)));   // 6장까지 12px 간격, 더 많으면 겹친다
            var cards = new List<Btn>();
            for (int i = 0; i < n; i++)
            {
                var d = Rules.Relic(S.relics[i]); int ii = i; bool uq = d.rar == 3;   // 고유 유물은 버릴 수 없다
                var b = new Btn(g, new Vector2(Ds.Snap((i - (n - 1) / 2f) * pitch), -1.89f), Layout.RewardCardSize, Pal.Panel, Gfx.Hex(d.color), B + 20 + i * 10, "old");   // 보상 카드와 같은 판
                b.hoverLift = .1f; b.enabled = () => live && !uq; b.click = () => { if (pick < 0) pick = ii; };
                int rare = Rules.Rarity(d.id); RelicFace(b, d, Gfx.Hex(d.color), rare >= 0 ? RareCol(rare) : Gfx.Hex(d.color), uq ? "고유" : null, uq ? "버릴 수 없다" : "[" + (i + 1) + "]", uq ? Pal.Violet : Pal.Mute, B + i * 10); cards.Add(b);
            }
            yield return null; float t0 = Time.unscaledTime; live = true;
            while (pick < 0)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { Destroy(g.gameObject); result(null); yield break; }
                if (Hud.AutoClick >= 0 && Time.unscaledTime - t0 >= Mathf.Max(.6f, Hud.AutoClick)) pick = S.relics.FindIndex(id => Rules.Rarity(id) < 3);
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in cards) b.Tick(m, true, dt);
                for (int i = 0; i < n; i++) if ((Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) && Rules.Rarity(S.relics[i]) < 3) pick = i;
                yield return null;
            }
            live = false; Ui.Snd("ui_click"); var gone = cards[pick]; result(S.relics[pick]);
            StartCoroutine(Tw.Run(.25f, Ease.InCubic, k => gone.offPos = new Vector3(0, -9 * k, 0)));
            yield return Tw.Wait(.3f); Destroy(g.gameObject);
        }
        IEnumerator CardIn(Btn b, int i)
        {
            yield return Tw.Wait(.08f * i); Ui.Snd("card_deal", 1 + .08f * i);
            yield return Tw.Run(.35f, Ease.OutBack, k => { b.offPos = new Vector3(0, -8 * (1 - k), 0); b.offRot = -8 * (1 - k); b.scaleX = Mathf.Min(1, k * 1.5f); });
            b.offPos = Vector3.zero; b.offRot = 0; b.scaleX = 1;
        }

        // ───────────────────────── 게임 오버 / 승리 + 정산 (B19~B21) ─────────────────────────
        public IEnumerator GameOver(State s, bool win, int turns)
        {
            active++; var root = NewRoot("over"); const int B = 100; bool fast = false;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(win ? Layout.Dim : Pal.Abyss, 0), B);
            StartCoroutine(Tw.Run(.8f, Ease.OutCubic, k => dim.color = A(win ? Layout.Dim : Pal.Abyss, (win ? .85f : .78f) * k)));
            // 결과 판 (ov_big_panel, 중심 y -.36). 가운데 열 안쪽 면 2.92 ~ -4.08 세로 배치 (Ds 여백): 32 · 표제 96 · 32 · 요약 24 (+8 · 막별 24) · 정산 줄(가운데) · 합계 72 · 32 · 버튼 90 · 32
            float HeadY = win ? 2.13f : 2.25f; /* 표제 잉크 위 = 안쪽 면 위에서 32px (96은 73px, 72는 53px 잉크) */ const float PY = -.36f, StatY = 1.2f, SplitY = StatY - Ds.Line24, RowMid = -.53f, TotalY = -2.18f, BtnY = -3.31f;
            Ui.ArtBox(Ui.MakeBox(root, Ds.BigPanel, Pal.Panel, Pal.Line, B + 2, new Vector3(0, PY, 0)), "ov_big_panel");
            Gfx.TextS(root, win ? "승리" : "패배", Ds.T36, Pal.Pip, B + 5, new Vector3(0, PY, 0) + Ds.At(Ds.BigTitle, Ds.T36));
            Ui.Snd(win ? "victory" : "defeat");
            // 색종이 (승리)
            Transform[] conf = new Transform[win ? 60 : 0]; var cv = new Vector3[conf.Length];
            for (int i = 0; i < conf.Length; i++) { conf[i] = Ui.Rect(root, Vector2.one * .09f, i % 3 == 0 ? Pal.Ivory : Pal.Gold, B + 30, new Vector3(UnityEngine.Random.Range(-9.6f, 9.6f), UnityEngine.Random.Range(5.5f, 12f), 0), "c").transform; cv[i] = new Vector3(UnityEngine.Random.Range(1.2f, 2.6f), UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-200f, 200f)); }
            yield return Tw.Wait(.5f);
            var ttl = Letters(root, s.endless ? "무한 탑 " + (s.stage + 1) + "층" : win ? Rules.MON[Rules.BossOf(s, Rules.STAGES.Length - 1)].name + " 격파!" : "쓰러졌다…", win ? Ds.D96 : Ds.D72, win ? Pal.Gold : Pal.Ink, HeadY, B + 12);
            yield return Stamp(ttl, win ? .06f : .05f, win ? 1.6f : 1f, win);
            string line = (s.ember > 0 ? "불씨 " + s.ember + " · " : "") + (s.endless ? Rules.MON[Rules.BossOf(s, Rules.STAGES.Length - 1)].name + " 격파 후 " + (s.stage + 1 - Rules.STAGES.Length) + "층 더 · 총 " + turns + "턴 · 처치 " + s.kills : win ? "체력 " + s.hp + "/" + s.max + " · 유물 " + s.relics.Count + "개 · 총 " + turns + "턴" : (s.stage + 1) + "층 " + turns + "턴 · 유물 " + s.relics.Count + "개 · 처치 " + s.kills);
            var gi = Game.I; if (gi != null && gi.S == s) line += " · 시간 " + Game.Clock(gi.RunClock);   // 런 타이머 (사용자 2026-12-21)
            Gfx.TextS(root, line, Ds.T24, Pal.Ink, B + 12, new Vector3(0, StatY, 0) + Ds.Ink(Ds.T24));
            if (gi != null && gi.S == s && gi.ActSplits.Count > 0)   // 막별 시간
            {
                var parts = new List<string>(); float prev = 0; for (int i = 0; i < gi.ActSplits.Count; i++) { parts.Add((i < Rules.STAGES.Length / 6 ? (i + 1) + "막 " : "무한 " + (i + 1 - Rules.STAGES.Length / 6) + " ") + Game.Clock(gi.ActSplits[i] - prev)); prev = gi.ActSplits[i]; }
                Gfx.TextS(root, string.Join("  ·  ", parts), Ds.T24, A(Pal.Mute, 1), B + 12, new Vector3(0, SplitY, 0) + Ds.Ink(Ds.T24));
            }
            // 정산
            // 출처별로 런 중에 센 값을 그대로 쓴다. 출처가 없는 나머지(디버그로 넣은 값 등)는 처치 줄에 붙인다
            int f = s.stage, flo = s.scrapFloor, bos = s.scrapBoss, pf = s.scrapPerfect, sum = s.scrap + s.scrapSpent, total = Rules.ScrapSettle(s), kl = s.scrapKill + Mathf.Max(0, sum - s.scrapKill - flo - bos - pf);
            var rows = new List<string[]>();   // label, count(-1 = 없음), value
            rows.Add(new[] { "처치", kl.ToString(), kl.ToString() });
            if (f > 0) rows.Add(new[] { "층 돌파", f.ToString(), flo.ToString() });
            if (bos > 0) rows.Add(new[] { "보스", (bos / Rules.ScrapBoss).ToString(), bos.ToString() });
            if (pf > 0) rows.Add(new[] { "퍼펙트 (최고 콤보 " + s.pbest + ")", s.perfects.ToString(), pf.ToString() });   // 남은 체력과 똑같은 피해로 처치
            rows.Add(new[] { "대장간 환산 (합 " + sum + ")", "-1", "×" + Mathf.RoundToInt((float)Rules.SettleRate * 100) + "%" });
            if (Rules.JsRound(sum * Rules.SettleRate) < Rules.ScrapMin) rows.Add(new[] { "대장장이의 외상", "-1", Rules.ScrapMin + "로 올림" });
            if (s.ember > 0) rows.Add(new[] { "불씨 " + s.ember + "단계", "-1", "+" + (s.ember * 10) + "%" });
            var tms = new TextMesh[rows.Count];
            float rowStep = rows.Count > 4 ? Ds.Line24 : Ds.T24 + Ds.S20, rowY0 = RowMid + (rows.Count - 1) / 2f * rowStep;   // 요약과 합계 사이 가운데. 줄이 많으면 촘촘히 (7줄까지 20px 여백이 남는다)
            for (int i = 0; i < rows.Count; i++) { tms[i] = Gfx.TextS(root, "", Ds.T24, Pal.Ember, B + 12, new Vector3(0, rowY0 - i * rowStep, 0) + Ds.Ink(Ds.T24)); tms[i].gameObject.SetActive(false); }
            var totalT = Gfx.TextS(root, "쇠조각 +" + total, Ds.D72, Pal.Ember, B + 12, new Vector3(0, TotalY, 0)); totalT.gameObject.SetActive(false);
            var btn = new Btn(root, new Vector2(0, BtnY), Ds.BtnGold, Pal.Gold, Pal.Dark(Pal.Gold), B + 14, "next"); Ui.ArtBox(btn.box, "start_btn"); Gfx.Display(btn.Label("돌아가기", Ds.T36, Pal.Pip, Ds.GoldLabel + Ds.InkD36)); btn.root.gameObject.SetActive(false);
            bool revealed = false, clicked = false; btn.click = () => clicked = true; LastScrap = total;
            StartCoroutine(Reveal());
            IEnumerator Reveal()
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var tm = tms[i]; var r = rows[i]; tm.gameObject.SetActive(true); int cnt = int.Parse(r[1]); int val; bool num = int.TryParse(r[2], out val); Ui.Snd("scrap_tally");
                    float x0 = -1.2f, x1 = 0;   // 가운데 정렬
                    for (float t = 0; t < .35f; t += Time.deltaTime * (fast ? 30 : 1))
                    {
                        float k = Mathf.Clamp01(t / .35f); tm.transform.localPosition = new Vector3(Mathf.Lerp(x0, x1, Ease.OutCubic(Mathf.Min(1, k * 2))), tm.transform.localPosition.y, 0);
                        Gfx.SetText(tm, cnt >= 0 ? r[0] + " " + Mathf.RoundToInt(cnt * k) + " → " + (num ? Mathf.RoundToInt(val * k).ToString() : r[2]) : r[0] + " → " + (num ? Mathf.RoundToInt(val * k).ToString() : r[2]));
                        yield return null;
                    }
                    tm.transform.localPosition = new Vector3(x1, tm.transform.localPosition.y, 0);   // 빨리 넘겨도 제자리
                    Gfx.SetText(tm, cnt >= 0 ? r[0] + " " + cnt + " → " + r[2] : r[0] + " → " + r[2]);
                    for (float t = 0; t < .15f; t += Time.deltaTime * (fast ? 30 : 1)) yield return null;
                }
                totalT.gameObject.SetActive(true); Ui.Snd("scrap_get"); Gfx.Burst(new Vector3(0, TotalY, Layout.ZOverlay), Pal.Ember, 12, 4, .16f, .7f, .8f, 140);
                var tt = totalT.transform; yield return Tw.Run(.3f, Ease.OutBack, k => tt.localScale = Vector3.one * Mathf.LerpUnclamped(1.4f, 1, k));
                btn.root.gameObject.SetActive(true); revealed = true;
            }
            float rt = 0;
            float revT = -1;
            while (!clicked)
            {
                if (revealed && revT < 0) revT = Time.unscaledTime; if (Hud.AutoClick >= 0) { if (!revealed) fast = true; else if (Time.unscaledTime - revT >= Hud.AutoClick) clicked = true; }
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); rt += dt;
                if (!revealed) { if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)) fast = true; }
                else
                {
                    btn.Tick(m, true, dt);
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0)) clicked = true;
                }
                for (int i = 0; i < conf.Length; i++)
                {
                    var p = conf[i].localPosition; p.y -= cv[i].x * dt; p.x += cv[i].y * dt; conf[i].localPosition = p; conf[i].Rotate(0, 0, cv[i].z * dt);
                    if (p.y < -5.6f) { p.y = 5.6f; p.x = UnityEngine.Random.Range(-9.6f, 9.6f); conf[i].localPosition = p; }
                }
                yield return null;
            }
            Ui.Snd("ui_click");
            float a0 = dim.color.a; yield return Tw.Run(.25f, null, k => dim.color = A(dim.color, a0 * (1 - k)));
            Destroy(root.gameObject); active--;
        }

        // ───────────────────────── 스크롤 목록 (규칙/도감 공용) ─────────────────────────
        class Scroll
        {
            public class Item { public Transform t; public float x, y, h; public bool vis = true; }
            public float top, bottom, off, total; public List<Item> items = new List<Item>(); Transform thumb; float trackH, trackY;
            public Item Add(Transform t, float x, float y, float h) { var i = new Item { t = t, x = x, y = y, h = h }; items.Add(i); total = Mathf.Max(total, y + h); return i; }
            public void Bar(Transform p, float x, int order) { Ui.Rect(p, new Vector2(.04f, top - bottom), Pal.Line, order, new Vector3(x, (top + bottom) / 2, 0)); thumb = Ui.Rect(p, new Vector2(.08f, 1), Pal.Mute, order + 1, new Vector3(x, 0, 0)).transform; trackH = top - bottom; trackY = (top + bottom) / 2; }
            public void Tick(bool hover)
            {
                float view = top - bottom, max = Mathf.Max(0, total - view);
                if (hover) off -= Input.mouseScrollDelta.y * .9f;
                if (Input.GetKey(KeyCode.DownArrow)) off += Time.unscaledDeltaTime * 6; if (Input.GetKey(KeyCode.UpArrow)) off -= Time.unscaledDeltaTime * 6;
                off = Mathf.Clamp(off, 0, max);
                foreach (var i in items)
                {
                    float wy = top - i.y + off; bool v = wy <= top + .001f && wy - i.h >= bottom - .2f;   // 높이 추정이 넉넉해 .2 여유
                    if (v != i.vis) { i.vis = v; i.t.gameObject.SetActive(v); }
                    if (v) i.t.localPosition = new Vector3(i.x, wy, 0);
                }
                if (thumb) { bool on = max > 0; thumb.gameObject.SetActive(on); if (on) { float h = Mathf.Max(.4f, trackH * view / total); thumb.localScale = new Vector3(.08f, h, 1); thumb.localPosition = new Vector3(thumb.localPosition.x, trackY + trackH / 2 - h / 2 - (trackH - h) * (off / max), 0); } }
            }
        }
        class Doc
        {
            public Scroll sc; public Transform parent; public float y; public int order;
            public void P(string text, float size, Color col, float width, float x, float gap)
            {
                y += gap; string w = Ui.Wrap(text, size, width); var tm = Gfx.Text(parent, w, size, col, order, default, TextAnchor.UpperLeft); float h = Ui.DescH(w, size, 1); sc.Add(tm.transform, x, y, h); y += h;   // 줄 높이 = 글자 그대로, 사이 여백은 gap 으로
            }
        }

        bool closing;

        // ───────────────────────── 규칙 ─────────────────────────
        public static float QaHelpOff;
        public IEnumerator Help()
        {
            active++; var root = NewRoot("help"); const int B = 130; var btns = new List<Btn>(); closing = false;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.ArtBox(Ui.MakeBox(root, Ds.BigPanel, Pal.Panel, Pal.Line, B + 1), "ov_big_panel");
            Gfx.TextS(root, "규칙", Ds.T36, Pal.Pip, B + 5, Ds.At(Ds.BigTitle, Ds.T36));   // 큰 창 그림 위 크림 판
            var close = new Btn(root, Ds.BigClose, Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => closing = true; btns.Add(close);
            var sc = new Scroll { top = Ds.WinTop, bottom = Ds.WinBot }; sc.Bar(root, Ds.WinBarX, B + 4);
            var doc = new Doc { sc = sc, parent = root, order = B + 5 }; float W = Ds.WinBarX - Ds.S20 - Ds.WinL, X = Ds.WinL;   // 제목 36 · 12 · 본문 24(줄 32) · 문단 사이 12 · 묶음 사이 32
            var S = Game.I ? Game.I.S : null; var ch = Rules.CHARS[S != null ? S.ch : "knight"]; double pair = ch.pair * (S != null && Rules.Has(S, "mirror") ? 1.5 : 1), tri = ch.triple * (S != null && Rules.Has(S, "crown") ? 1.5 : 1);   // Rules.Combo와 같은 곱
            doc.P("기본", Ds.T36, Pal.Gold, W, X, 0);
            doc.P("턴이 시작되면 주사위가 저절로 한 번 굴러간다. 아래 트레이의 주사위를 위쪽 공격칸(열마다 하나)이나 왼쪽 방어칸으로 끌어다 놓는다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("턴을 끝내면 놓은 주사위가 한꺼번에 해결된다. 공격칸은 눈의 합 × 족보 배수만큼 그 열 맨 앞 몬스터를 친다. 방어칸은 눈의 합이 그대로 방어가 되어(족보 배수 없음, 방패 각인 눈은 2배) 이번 적 턴의 피해를 먼저 막고, 적 턴이 끝나면 사라진다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("몬스터의 숫자(행동 대기)가 1이면 이번 적 턴에 행동한다. 그 적이 실제로 때리는 차례일 때만 아래 공격칸이 빨갛게 빛난다(소환·회복·부화만 하는 차례엔 없음). 왼쪽 아래 붉은 칩이 받을 공격의 합이고, 방어가 그 이상이면 파란 '안전'이 뜬다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("트레이의 주사위를 짧게 클릭하면 고정되어 다시 굴려도 눈이 바뀌지 않는다. " + Hud.SkillDesc(ch, S).Replace("결정", Rules.SkillName(ch.skill) + " 결정"), Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("다시 굴리기", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("턴마다 " + (S != null ? Rules.MaxRerolls(S) : ch.rerolls) + "번 (캐릭터·유물에 따라 다르다). 고정하지 않은 주사위만 다시 굴린다. " + Hud.GaugeDesc, Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("콤보 (같은 공격칸 안의 주사위끼리)", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("눈이 같은 2개 — 페어  ×" + Ui.Num(pair) + "\n눈이 같은 3개 — 트리플  ×" + Ui.Num(tri) + (ch.pierce ? "   (남는 피해가 뒤의 적에게 관통)" : "") + (Rules.StraightOn ? "\n서로 다른 연속 눈 3개 이상 — 스트레이트  ×" + Ui.Num(Rules.StraightMult) + "\n연속 눈 4개 이상 — 롱 스트레이트  ×" + Ui.Num(Rules.LongMult) : "") +
                "\n페어 두 쌍 (4개) — 투페어  ×" + Ui.Num(Rules.TwoPairMult) + "\n트리플 + 페어 (5개) — 풀하우스  ×" + Ui.Num(Rules.FullMult) + "\n눈이 같은 4개 — 포카드  ×" + Ui.Num(Rules.FourMult) + "\n눈이 같은 5개 — 파이브카드  ×" + Ui.Num(Rules.FiveMult) + "\n한 칸에 주사위 5개까지. 여러 족보가 겹치면 배수가 큰 것 하나", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("퍼펙트", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("둘 중 하나로 처치하면 퍼펙트: ① 방어도를 뺀 피해가 남은 체력과 똑같다. ② 그 칸 주사위 눈의 순수 합(족보 배수·유물·방어도 전)이 처음 맞은 적의 남은 체력과 같다 — 이때는 피해가 넘쳐도 오버킬이 아니다. 관통으로 뒤에 닿은 적에게는 ②가 없다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("보상: 쇠조각 = 콤보 (최대 " + Rules.PerfectCap + "), 파편 — 쓰러진 적 체력의 절반이 양옆 열 맨 앞 적에게 튄다(파편으로 또 퍼펙트가 나면 이어서 튄다). 퍼펙트가 이어지면 콤보가 쌓이고(오른쪽 금 막대), 주사위 공격으로 넘치게 처치하면 끊긴다(유물 피해로는 안 끊김). 콤보는 층마다 0부터.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("퍼펙트 패링", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("적 턴 공격의 합이 방어(1 이상)와 딱 같으면 피해 0. 공격하고 그 열 맨 앞에 남은 적마다 자기 공격만큼 되맞는다(뒷줄 궁수·터진 폭탄벌레는 없음). 되맞은 피해가 남은 체력과 딱 같으면 그것도 퍼펙트. 방어 칩이 금색 '패링 가능'으로 바뀌면 성립.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("방어도와 룬", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("방어도: 맞을 때마다 피해에서 그만큼 빠진다." + (ch.apen > 0 ? " " + ch.name + "의 주사위 공격은 방어도 " + ch.apen + "를 뚫는다." : ""), Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P(ch.rpen > 0 ? "룬 = 마법 방어. 룬 숫자와 같은 눈이 그 칸에 있으면 룬이 깨지고 피해가 모두 들어간다. " + ch.name + "은 룬 " + ch.rpen + "를 뚫어, 눈을 못 맞춰도 피해 − (룬 숫자 − " + ch.rpen + ")가 들어가고 룬은 남는다(주사위 공격만)."
                : "룬: 룬 숫자와 같은 눈이 그 칸에 있어야 룬이 깨지고 피해가 들어간다. 못 맞추면 0 (사냥꾼은 룬을 마법 방어로 보고 일부 뚫는다).", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P(ch.name, Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P(ch.desc + "." + (ch.relic == "venom" || S != null && Rules.Has(S, "venom") ? " 독: 주사위로 때린 적은 " + Rules.VenomTurns + "턴 동안 적 턴이 시작할 때마다 " + Rules.VenomDmg + " 피해 (방어도 무시, 다시 맞으면 " + Rules.VenomTurns + "턴으로 갱신, 뒷줄은 체력 1까지). 독으로 딱 맞게 잡아도 퍼펙트." : ""), Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("층과 막", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("보스를 쓰러뜨리면 그 층은 바로 끝난다(남은 몬스터·증원은 보상 없이 사라진다). 엘리트 층은 몬스터를 모두 치워야 끝난다. 보스·엘리트 층을 깨면 보물상자에서 유물 3개 중 하나를 고른다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("보통 층을 깨면 쉼터: 주사위를 굴려 1 황금마차(상점) · 2 대장장이(눈 새기기 여러 번 또는 인첸트 하나, 한쪽만) · 3 보물상자 중 나온 곳에 들른다. 보스·엘리트 층 뒤에는 쉼터가 없다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("한 막은 6층. 막이 바뀌면 체력을 모두 회복하고(불씨 4단계부터는 절반), 1→2막·2→3막 때는 뼈 주사위로 매 턴 주사위 +1. 몬스터 체력·공격은 한 막 안에서는 같고 막이 오를 때 세진다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("유물은 개수 제한 없이 모인다. 캐릭터 고유 유물은 버릴 수 없다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P(Rules.STAGES.Length / 6 + "막 " + Rules.STAGES.Length + "층 보스(" + Rules.MON[Rules.STAGES[Rules.STAGES.Length - 1].boss].name + ")를 쓰러뜨리면 승리. 그 뒤에는 끝없는 탑으로 계속 오를 수 있다.", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("조작", Ds.T36, Pal.Gold, W, X, Ds.S32);
            doc.P("끌어서 놓기: 주사위 이동   클릭: 고정 / 트레이로 되돌리기\n칸을 클릭해 고른 뒤 주사위 클릭 또는 숫자키: 그 칸에 놓기 (칸 위에 마우스만 올려도 숫자키)\n우클릭: 방어칸 ↔ 트레이   Q: 모두 되돌리기\nR 다시 굴리기: 꾹 눌렀다 뗀다\nF 스킬   E 또는 Space 턴 종료\n1~4 보상 선택   F1 규칙   Esc 닫기\n연출 중 화면을 누르고 있으면 빨리 감기   위쪽 배속 버튼: 공격 연출 ×1·×1.5·×2·×3", Ds.T24, Pal.Ink, W, X, Ds.S12);
            doc.P("맵 규칙", Ds.T36, Pal.Gold, W, X, Ds.S32);
            foreach (var r in Rules.MAP_RULES) doc.P("· " + r, Ds.T24, Pal.Ink, W, X, Ds.S8);
            sc.off = QaHelpOff;   // QA 캡처: 아래 문단까지 찍기 (평소 0)
            yield return null;
            float hT = Time.unscaledTime;
            while (!closing && !Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.F1) && !(Hud.AutoClick >= 0 && Time.unscaledTime - hT >= Hud.AutoClick))
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in btns) b.Tick(m, true, dt); sc.Tick(true); yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }

        // ───────────────────────── 가방: 유물 · 콤보표 · 전투 기록 ─────────────────────────
        public IEnumerator Bag(State S, string[] log)
        {
            active++; var root = NewRoot("bag"); const int B = 130; var btns = new List<Btn>(); closing = false;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.ArtBox(Ui.MakeBox(root, Ds.BigPanel, Pal.Panel, Pal.Line, B + 1), "ov_big_panel");
            Gfx.TextS(root, "가방", Ds.T36, Pal.Pip, B + 5, Ds.At(Ds.BigTitle, Ds.T36));   // 큰 창 그림 위 크림 판
            var close = new Btn(root, Ds.BigClose, Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Tab]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => closing = true; btns.Add(close);
            // 세 단 (내용 폭 10.36, 단 사이 32px): 유물 3.52 · 콤보표 3.2 · 전투 기록 3.0. 단 제목 36 · 20 · 줄
            const float RX = Ds.WinL, CX = RX + 3.52f + Ds.S32, CW = 3.2f, LX = CX + CW + Ds.S32, LW = Ds.WinR - LX; const float Top = Ds.WinTop - Ds.T36 / 2, Row0 = Ds.WinTop - Ds.T36 - Ds.S20 - Ds.T24 / 2, RowStep = Ds.T24 + Ds.S20;
            Gfx.Text(root, "유물 " + S.relics.Count + "개", Ds.T36, Pal.Gold, B + 5, new Vector3(RX, Top, 0), TextAnchor.MiddleLeft);
            Gfx.Text(root, "콤보표", Ds.T36, Pal.Gold, B + 5, new Vector3(CX, Top, 0), TextAnchor.MiddleLeft);
            Gfx.Text(root, "전투 기록", Ds.T36, Pal.Gold, B + 5, new Vector3(LX, Top, 0), TextAnchor.MiddleLeft);
            // 유물 목록: 설명 길이만큼 줄 높이를 잡는다. 한 장에 안 들어가면 설명 글자를 줄이고, 그래도 넘치면 페이지로 나눈다 (휠 · ←→ · 버튼).
            // 빈 칸은 6개까지 점선으로 (개수 제한은 없다, 사용자 2026-12-21)
            const float IconW = .6f, DX = IconW + Ds.S12, DW = 3.52f - DX, RowGap = Ds.S20, NameH = Ds.T24 + Ds.S8, Bottom = Ds.WinBot, PageBottom = Ds.WinBot + .48f + Ds.S20, y0 = Row0 + Ds.T24 / 2, ds = Ds.T24; int n = S.relics.Count;   // 글자는 24px 그대로, 넘치면 쪽으로 나눈다
            var descs = new string[n]; for (int i = 0; i < n; i++) descs[i] = Ui.Desc(Hud.RelicDescNow(S, S.relics[i]));
            var wr = new string[n]; var starts = new List<int>();   // 페이지마다 첫 유물 번호
            float RowH(int i) => Mathf.Max(IconW, NameH + Ui.DescH(wr[i], ds, 1)) + RowGap;
            int Paginate(float bottom)   // 마지막 장을 뺀 가장 적은 장의 유물 수
            {
                for (int i = 0; i < n; i++) wr[i] = Ui.Wrap(descs[i], ds, DW);
                starts.Clear(); starts.Add(0); float h = 0; int min = int.MaxValue;
                for (int i = 0; i < n; i++) { float r = RowH(i); if (h + r > y0 - bottom && i > starts[starts.Count - 1]) { min = Mathf.Min(min, i - starts[starts.Count - 1]); starts.Add(i); h = 0; } h += r; }
                return h + Mathf.Max(0, 6 - n) * (IconW + RowGap) - RowGap > y0 - bottom ? 0 : min;
            }
            Paginate(Bottom); if (starts.Count > 1) Paginate(PageBottom);   // 쪽 버튼 자리만큼 위에서 끊는다
            int page = 0; Transform pg = null; TextMesh pgTxt = null; float wheelT = 0;
            void ShowPage(int p)
            {
                p = Mathf.Clamp(p, 0, starts.Count - 1); if (pg != null) { if (p == page) return; Destroy(pg.gameObject); Ui.Snd("ui_hover"); }
                page = p; pg = Gfx.Go("relics", root).transform; float y = y0; int end = p + 1 < starts.Count ? starts[p + 1] : Mathf.Max(6, n);
                for (int i = starts[p]; i < end; i++)
                {
                    var ic = new Vector3(RX + IconW / 2, y - IconW / 2, 0);
                    if (i >= n) { if (n < 6) Ui.Dashed(pg, Vector2.one * (IconW - .04f), Pal.Line, B + 5, ic); y -= IconW + RowGap; continue; }
                    var d = Rules.Relic(S.relics[i]);
                    if (PxArt.Icon(pg, "relic_" + d.id, IconW, B + 5, ic) == null) Ui.LetterTile(pg, IconW - .04f, Gfx.Hex(d.color), Ui.First(d.name), B + 5, ic);
                    Gfx.TextS(pg, Ui.Fit(d.name, Ds.T24, DW), Ds.T24, Pal.Ink, B + 5, new Vector3(RX + DX, y - Ds.T24 / 2, 0), TextAnchor.MiddleLeft);
                    Ui.SetDesc(Gfx.Text(pg, "", Ds.T24, Pal.Ink, B + 5, new Vector3(RX + DX, y - NameH, 0), TextAnchor.UpperLeft), wr[i], ds, ds, 1);
                    y -= RowH(i);
                }
                if (pgTxt != null) Ui.Set(pgTxt, (page + 1) + "/" + starts.Count);
            }
            if (starts.Count > 1)
            {
                const float PX = RX + 1.76f, PY = Ds.WinBot + .24f; pgTxt = Gfx.Text(root, "", Ds.T24, Pal.Ink, B + 5, new Vector3(PX, PY, 0));
                foreach (int dir in new[] { -1, 1 })
                {
                    var b = new Btn(root, new Vector2(PX + dir * .84f, PY), new Vector2(.72f, .48f), Pal.Btn, Pal.Line, B + 5, "page"); b.Label(dir < 0 ? "◀" : "▶", Ds.T24, Pal.Gold, default);
                    b.enabled = () => page + dir >= 0 && page + dir < starts.Count; b.click = () => ShowPage(page + dir); btns.Add(b);
                }
            }
            ShowPage(0);
            var rows = Hud.Combos(S);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = Row0 - i * RowStep;
                Gfx.Text(root, rows[i][0], Ds.T24, Pal.Ink, B + 5, new Vector3(CX, y, 0), TextAnchor.MiddleLeft);
                Gfx.Text(root, rows[i][1], Ds.T24, Pal.Gold, B + 5, new Vector3(CX + CW, y, 0), TextAnchor.MiddleRight);
            }
            Gfx.Text(root, "같은 칸 안의 주사위끼리", Ds.T24, Pal.Mute, B + 5, new Vector3(CX, Row0 - rows.Count * RowStep - Ds.S12, 0), TextAnchor.MiddleLeft);
            int ln = 0; for (int i = 0; i < log.Length; i++) if (log[i] != null) { Gfx.Text(root, Ui.Fit(log[i], Ds.T24, LW), Ds.T24, i == log.Length - 1 ? Pal.Ink : Pal.Mute, B + 5, new Vector3(LX, Row0 - ln * RowStep, 0), TextAnchor.MiddleLeft); ln++; }
            if (ln == 0) Gfx.Text(root, "아직 기록이 없다", Ds.T24, Pal.Mute, B + 5, new Vector3(LX, Row0, 0), TextAnchor.MiddleLeft);
            yield return null;
            float bT = Time.unscaledTime;
            while (!closing && !Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.Tab) && !(Hud.AutoClick >= 0 && Time.unscaledTime - bT >= Hud.AutoClick))
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in btns) b.Tick(m, true, dt);
                float wh = Input.mouseScrollDelta.y; int flip = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
                if (flip == 0 && wh != 0 && Time.unscaledTime >= wheelT) { flip = wh < 0 ? 1 : -1; wheelT = Time.unscaledTime + .15f; }   // 트랙패드가 잘게 보내는 휠은 한 번에 한 장
                if (flip != 0) ShowPage(page + flip);
                yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }

        // ───────────────────────── 업적 (design/achievements.md) ─────────────────────────
        static void Trophy(Transform p, float s, Color c, int order, Vector3 pos)
        {
            var g = Gfx.Go("trophy", p, pos).transform;
            Ui.Rect(g, new Vector2(.5f, .36f) * s, c, order, new Vector3(0, .12f, 0) * s); Ui.Rect(g, new Vector2(.7f, .12f) * s, c, order, new Vector3(0, .26f, 0) * s);
            Ui.Rect(g, new Vector2(.1f, .2f) * s, c, order, new Vector3(0, -.14f, 0) * s); Ui.Rect(g, new Vector2(.36f, .1f) * s, c, order, new Vector3(0, -.27f, 0) * s);
        }
        // 해금 알림: 화면 위에서 내려왔다 올라간다. 입력을 막지 않는다 (active를 세지 않음)
        public IEnumerator AchToast(AchDef a)
        {
            var root = NewRoot("achToast"); const int B = 400; float y1 = 3.84f, y0 = 6.3f;
            var box = Gfx.Go("box", root, new Vector3(0, y0, 0)).transform;
            Ui.MakeBox(box, new Vector2(6.4f, 1.36f), Pal.Panel, Pal.Gold, B);   // 안쪽 여백 12: 머리 24 · 8 · 이름 24 · 8 · 설명 24
            Trophy(box, 1.1f, Pal.Gold, B + 4, new Vector3(-2.64f, 0, 0));
            Gfx.Text(box, "업적 달성", Ds.T24, Pal.Gold, B + 4, new Vector3(-2.08f, Ds.Line24, 0), TextAnchor.MiddleLeft);
            Gfx.TextS(box, Ui.Fit(a.name, Ds.T24, 5f), Ds.T24, Pal.Ink, B + 4, new Vector3(-2.08f, 0, 0), TextAnchor.MiddleLeft);
            Gfx.Text(box, Ui.Fit(a.desc, Ds.T24, 5f), Ds.T24, Pal.Mute, B + 4, new Vector3(-2.08f, -Ds.Line24, 0), TextAnchor.MiddleLeft);
            Ui.Snd("relic_get", 1.1f, .8f);
            yield return Tw.Run(.3f, Ease.OutBack, k => { if (box) box.localPosition = new Vector3(0, Mathf.LerpUnclamped(y0, y1, k), 0); });
            for (float t = 0; t < 2.6f; t += Time.unscaledDeltaTime) yield return null;
            yield return Tw.Run(.25f, Ease.OutCubic, k => { if (box) box.localPosition = new Vector3(0, Mathf.Lerp(y1, y0, k), 0); });
            if (root) Destroy(root.gameObject);
        }

        public IEnumerator Achievements()
        {
            active++; var root = NewRoot("ach"); const int B = 130; var btns = new List<Btn>(); closing = false; var d = Meta.D;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.ArtBox(Ui.MakeBox(root, Ds.BigPanel, Pal.Panel, Pal.Line, B + 1), "ov_big_panel");
            Gfx.TextS(root, "업적", Ds.T36, Pal.Pip, B + 5, Ds.At(Ds.BigTitle, Ds.T36));   // 큰 창 그림 위 크림 판
            Gfx.Text(root, AchRules.Unlocked(d) + " / " + AchRules.All.Count + "  ·  퍼펙트 누적 " + d.st.perfects + " · 최고 콤보 " + d.st.bestChain, Ds.T24, Pal.Mute, B + 5, new Vector3(Ds.WinL, Ds.WinTop - Ds.T24 / 2, 0), TextAnchor.MiddleLeft);   // 요약 줄 24 · 20 · 목록
            var close = new Btn(root, Ds.BigClose, Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => closing = true; btns.Add(close);
            var sc = new Scroll { top = Ds.WinTop - Ds.T24 - Ds.S20, bottom = Ds.WinBot }; sc.Bar(root, Ds.WinBarX, B + 4);
            // 두 단 카드 (사이 12px): 카드 = 12 · 이름 24 · 8 · 설명 24 · 12 = 80px. 묶음 제목 36 · 12 · 카드 · 묶음 사이 32
            const float X0 = Ds.WinL, Gap = Ds.S12, CW = (Ds.WinBarX - Ds.S20 - X0 - Gap) / 2, CH = .8f, RH = CH + Gap, TX = Ds.S12 + .64f + Ds.S12; float y = 0;
            foreach (var grp in AchRules.Groups)
            {
                var items = AchRules.All.Where(a => a.group == grp).ToList(); int got = items.Count(a => d.ach.Contains(a.id));
                var h = Gfx.Text(root, grp + "  " + got + "/" + items.Count, Ds.T36, Pal.Gold, B + 5, default, TextAnchor.UpperLeft); sc.Add(h.transform, X0, y, Ds.T36); y += Ds.T36 + Ds.S12;
                for (int i = 0; i < items.Count; i++)
                {
                    var a = items[i]; bool on = d.ach.Contains(a.id), hide = a.secret && !on;
                    var g = Gfx.Go("ach_" + a.id, root).transform;
                    Ui.Rect(g, new Vector2(CW, CH), on ? A(Pal.Gold, .1f) : A(Pal.Lane, .9f), B + 3, new Vector3(CW / 2, -CH / 2, 0));
                    Trophy(g, .9f, on ? Pal.Gold : Pal.Line, B + 5, new Vector3(Ds.S12 + .32f, -CH / 2, 0));
                    var pr = on ? null : AchRules.Progress(d, a); string tag = pr != null && pr.Value.goal > 1 ? pr.Value.cur + "/" + pr.Value.goal : on ? "달성" : ""; float tw = tag == "" ? 0 : Ui.TextW(tag, Ds.T24) + Ds.S12;
                    Gfx.TextS(g, Ui.Fit(hide ? "???" : a.name, Ds.T24, CW - TX - Ds.S12 - tw), Ds.T24, on ? Pal.Ink : Pal.Mute, B + 5, new Vector3(TX, -Ds.S12 - Ds.T24 / 2, 0), TextAnchor.MiddleLeft);
                    Gfx.Text(g, Ui.Fit(hide ? "숨겨진 업적" : a.desc, Ds.T24, CW - TX - Ds.S12), Ds.T24, on ? Pal.Mute : Pal.Line, B + 5, new Vector3(TX, -CH + Ds.S12 + Ds.T24 / 2, 0), TextAnchor.MiddleLeft);
                    if (tag != "") Gfx.Text(g, tag, Ds.T24, on ? Pal.Gold : Pal.Ember, B + 5, new Vector3(CW - Ds.S12, -Ds.S12 - Ds.T24 / 2, 0), TextAnchor.MiddleRight);
                    sc.Add(g, X0 + (i % 2) * (CW + Gap), y + (i / 2) * RH, CH);
                }
                y += (items.Count + 1) / 2 * RH - Gap + Ds.S32;
            }
            yield return null;
            float aT = Time.unscaledTime;
            while (!closing && !Input.GetKeyDown(KeyCode.Escape) && !(Hud.AutoClick >= 0 && Time.unscaledTime - aT >= Hud.AutoClick))
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in btns) b.Tick(m, true, dt); sc.Tick(true); yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }

        // ───────────────────────── 도감 ─────────────────────────
        static readonly Color Unseen = new Color(.36f, .36f, .4f);   // 도감: 아직 만나지 못한 몬스터 타일
        public IEnumerator Codex()
        {
            active++; var root = NewRoot("codex"); const int B = 130; var btns = new List<Btn>(); closing = false;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.ArtBox(Ui.MakeBox(root, Ds.BigPanel, Pal.Panel, Pal.Line, B + 1), "ov_big_panel");
            Gfx.TextS(root, "도감", Ds.T36, Pal.Pip, B + 5, Ds.At(Ds.BigTitle, Ds.T36));   // 큰 창 그림 위 크림 판
            var close = new Btn(root, Ds.BigClose, Ds.BtnClose, Pal.Btn, Pal.Line, B + 5, "close"); Ui.ArtBox(close.box, "shop_close_btn"); close.Label("닫기 [Esc]", Ds.T24, Pal.Ink, Ds.At(Ds.CloseLabel, Ds.T24)); close.click = () => closing = true; btns.Add(close);
            // 왼쪽 목록 4.0 · 12 · 막대 · 20 · 오른쪽 카드 (남은 폭 가운데)
            const float LX = Ds.WinL, LW = 4f, RH = .64f, BarX = LX + LW + Ds.S12 + .02f, CardX = (BarX + Ds.S20 + Ds.WinR) / 2;
            var card = new CardView(root, new Vector2(CardX, .9f), 4.6f, B + 5);
            var sc = new Scroll { top = Ds.WinTop, bottom = Ds.WinBot }; sc.Bar(root, BarX, B + 4);
            var rows = new List<(Scroll.Item it, SpriteRenderer sel, int kind, string id)>(); float y = 0;
            void Head(string s) { var t = Gfx.Text(root, s, Ds.T36, Pal.Gold, B + 5, default, TextAnchor.UpperLeft); sc.Add(t.transform, LX, y, Ds.T36); y += Ds.T36 + Ds.S12; }
            void Row(int kind, string id)
            {
                var g = Gfx.Go("row", root).transform; var sel = Ui.Rect(g, new Vector2(LW, RH - .04f), A(Pal.Gold, .16f), B + 3, new Vector3(LW / 2, -RH / 2, 0)); sel.enabled = false;
                string name, let; Color tint; Sprite sp = null; bool hid = kind == 1 && !Meta.Seen(id);
                if (hid) { name = "???"; let = "?"; tint = Unseen; }
                else if (kind == 1) { var d = Rules.MON[id]; name = d.name; let = Ui.First(name); tint = Ui.MonColor(id); sp = Gfx.Art("mon_" + MonsterView.ArtOf(id)); }
                else { var d = Rules.Relic(id); name = d.name; let = Ui.First(name); tint = Gfx.Hex(d.color); }
                var ic = new Vector3(.36f, -RH / 2, 0);
                if (hid) Ui.LetterTile(g, .46f, tint, let, B + 5, ic);
                else if (PxArt.Icon(g, (kind == 1 ? "mon_" : "relic_") + id, .5f, B + 5, ic) != null) { }
                else if (sp != null) { var sr = Gfx.Spr(g, sp, Color.white, B + 5, ic, "ico"); var b = sp.bounds.size; sr.transform.localScale = Vector3.one * (.5f / Mathf.Max(b.x, b.y)); }
                else Ui.LetterTile(g, .46f, tint, let, B + 5, ic, kind == 1);
                Gfx.Text(g, Ui.Fit(name, Ds.T24, LW - .8f - Ds.S12), Ds.T24, hid ? A(Pal.Ink, .5f) : Pal.Ink, B + 5, new Vector3(.8f, -RH / 2, 0), TextAnchor.MiddleLeft);
                rows.Add((sc.Add(g, LX, y, RH), sel, kind, id)); y += RH;
            }
            int seenN = 0; foreach (var id in Rules.MON.Keys) if (Meta.Seen(id)) seenN++;
            Head($"몬스터 ({seenN}/{Rules.MON.Count})"); foreach (var id in Rules.MON.Keys) Row(1, id);
            y += Ds.S32; Head("유물"); foreach (var r in Rules.RELICS) Row(2, r.id);
            int selI = -1;
            void Select(int i)
            {
                if (selI >= 0) rows[selI].sel.enabled = false; selI = i; rows[i].sel.enabled = true; var r = rows[i];
                if (r.kind == 1 && !Meta.Seen(r.id)) card.Show("???", "", "아직 만나지 못한 몬스터.", null, Unseen, "?");
                else if (r.kind == 1) { var d = Rules.MON[r.id]; var m = Rules.Mk(r.id, 0, null); card.Show(d.name, Ui.StatLine(m), d.desc, r.id, Ui.MonColor(r.id), Ui.First(d.name)); }
                else { var d = Rules.Relic(r.id); card.Show(d.name, Ui.RelicSub(d), d.desc, null, Gfx.Hex(d.color), Ui.First(d.name)); }
            }
            Select(0);
            yield return null;
            float cT = Time.unscaledTime;
            while (!closing && !Input.GetKeyDown(KeyCode.Escape) && !(Hud.AutoClick >= 0 && Time.unscaledTime - cT >= Hud.AutoClick))
            {
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); foreach (var b in btns) b.Tick(m, true, dt);
                bool inList = m.x > LX - .1f && m.x < LX + LW && m.y < sc.top && m.y > sc.bottom; sc.Tick(true);
                if (inList && Input.GetMouseButtonDown(0))
                    for (int i = 0; i < rows.Count; i++) { var it = rows[i].it; if (!it.vis || rows[i].kind == 0) continue; float wy = sc.top - it.y + sc.off; if (m.y <= wy && m.y >= wy - it.h) { if (i != selI) { Ui.Snd("ui_click"); Select(i); } break; } }
                yield return null;
            }
            Ui.Snd("ui_click"); Destroy(root.gameObject); active--;
        }
    }
}
