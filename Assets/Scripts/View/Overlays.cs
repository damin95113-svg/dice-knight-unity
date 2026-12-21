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
            var tb = Gfx.TextS(g.transform, big, .9f, Pal.Gold, 302, new Vector3(0, .35f, 0)); var ts = Gfx.TextS(g.transform, small ?? "", .34f, Pal.Ink, 302, new Vector3(0, -.55f, 0));
            Ui.Snd("card_deal", .8f);
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur, a = Mathf.Clamp01(Mathf.Min(k / .25f, (1 - k) / .25f)); tb.color = A(Pal.Gold, a); ts.color = A(Pal.Ink, a * .85f);
                g.transform.localScale = Vector3.one * (.94f + .06f * Ease.OutCubic(Mathf.Min(1, k * 2.5f))); yield return null;
            }
            Destroy(g);
        }

        // ───────────────────────── 타이틀 (B01) ─────────────────────────
        const float LogoY = 2.6f;   // 로고: 상단 중앙, 버튼(-4.4) 위
        public IEnumerator Title()
        {
            active++; var root = NewRoot("title"); var btns = new List<Btn>(); const int B = 100;
            Ui.Rect(root, new Vector2(20, 12), Pal.Abyss, B);
            var backdrop = Gfx.Backdrop(root, "title_bg", B + 1, .25f);   // 대장간 그림 (없으면 예전 무대)
            bool forgeArt = backdrop;
            var spot = Gfx.Spr(root, Gfx.Glow(), A(Gfx.Hex(0x33244f), 0), B + 1, new Vector3(0, 4.2f, 0), "spot"); spot.transform.localScale = Vector3.one * 20;
            // 바닥 타일 (무대): 가운데가 밝고 가장자리로 사라짐
            if (!forgeArt) for (int r = 0; r < 2; r++) for (int c = -7; c <= 7; c++)
                {
                    float fade = Mathf.Lerp(.85f, .12f, Mathf.Abs(c) / 7f) * (r == 0 ? 1f : .65f);
                    Gfx.Panel(root, Vector2.one * 1.3f, A(Mix(0x231b35, 0x1f182f, (c + r) & 1), fade), B + 2, new Vector3(c * 1.4f, -1.9f - r * 1.4f, 0), 12);
                }
            // 떠다니는 불티
            int NM = 34; var motes = new Transform[NM]; var mv = new Vector3[NM];
            for (int i = 0; i < NM; i++)
            {
                motes[i] = Ui.Rect(root, Vector2.one * UnityEngine.Random.Range(.04f, .09f), A(i % 3 == 0 ? Pal.Gold : Pal.Ember, UnityEngine.Random.Range(.25f, .6f)), B + 3, new Vector3(UnityEngine.Random.Range(-9.5f, 9.5f), UnityEngine.Random.Range(-5.4f, 5.4f), 0), "mote").transform;
                mv[i] = new Vector3(UnityEngine.Random.Range(.15f, .5f), UnityEngine.Random.Range(0f, 6.28f), UnityEngine.Random.Range(.1f, .5f));
            }
            // 투구 (그림이 있을 때)
            Transform helm = null;
            if (!forgeArt)
            {
                var hs = Gfx.Art("char_knight");
                if (PxArt.Frames("char_knight") != null) { var sr = Gfx.Spr(root, null, Color.white, B + 6, new Vector3(HelmX, -7, 0), "helm"); PxArt.Show(sr, "char_knight", 2.3f); helm = sr.transform; }
                else if (hs != null) { var sr = Gfx.Spr(root, hs, Color.white, B + 6, new Vector3(HelmX, -7, 0), "helm"); helm = sr.transform; helm.localScale = Vector3.one * (2.3f / Mathf.Max(hs.bounds.size.x, hs.bounds.size.y)); }
            }
            // 주사위 3개 (장난감)
            // 무대: 왼쪽에 기사, 오른쪽 바닥 타일 위에 그의 주사위 3개 (예전엔 기사가 시작 버튼 뒤에 가려졌다)
            var dice = new Ui.Die2D[forgeArt ? 0 : 3]; float[] dx = { 0, 1.4f, 2.8f }; bool[] hop = new bool[dice.Length]; const float DY = -.68f;
            for (int i = 0; i < dice.Length; i++) { dice[i] = new Ui.Die2D(root, 1.15f, B + 8, new Vector3(dx[i], 6.5f, 0)); dice[i].Set(UnityEngine.Random.Range(1, 7)); }
            var logoArt = Gfx.Art("title_logo");
            SpriteRenderer logo = null;
            if (logoArt)
                logo = Gfx.Spr(root, logoArt, A(Color.white, 0), B + 12, new Vector3(0, LogoY, 0), "title logo");
            var letters = logo ? new List<TextMesh>() : Letters(root, "주사위 기사", 1.35f, Pal.Gold, 2.75f, B + 12);
            var titleGlow = Gfx.Spr(root, Gfx.Glow(), A(Pal.Gold, 0), B + 11, new Vector3(0, logo ? LogoY : 2.75f, 0), "tglow"); titleGlow.transform.localScale = new Vector3(9, 2.6f, 1); titleGlow.sharedMaterial = Gfx.Additive();
            TextMesh rec = Meta.D != null && (Meta.D.best > 0 || Meta.D.wins > 0) ? Gfx.Text(root, "최고 " + Meta.D.best + "층 · 승리 " + Meta.D.wins, .22f, A(Pal.Mute, 0), B + 12, new Vector3(0, -5.1f, 0)) : null;
            // 버튼
            var start = new Btn(root, new Vector2(0, -4.4f), new Vector2(3.2f, .9f), Pal.Gold, Pal.Dark(Pal.Gold), B + 14, "start"); start.Label("모험 시작", .42f, Pal.Pip, default); start.pulseAmp = .02f; btns.Add(start);
            var bRule = new Btn(root, new Vector2(-3.6f, -4.4f), new Vector2(1.5f, .62f), Pal.Btn, Pal.Line, B + 14, "rules"); bRule.Label("규칙", .3f, Pal.Ink, default); btns.Add(bRule);
            var bCodex = new Btn(root, new Vector2(3.6f, -4.4f), new Vector2(1.5f, .62f), Pal.Btn, Pal.Line, B + 14, "codex"); bCodex.Label("도감", .3f, Pal.Ink, default); btns.Add(bCodex);
            bool go = false, wantHelp = false, wantCodex = false, ready = false;
            start.click = () => go = true; bRule.click = () => wantHelp = true; bCodex.click = () => wantCodex = true;
            foreach (var b in btns) { b.root.gameObject.SetActive(false); b.enabled = () => ready; }

            // 연출
            yield return Tw.Run(.4f, Ease.OutCubic, k => spot.color = A(Gfx.Hex(0x33244f), forgeArt ? 0 : k));
            for (int i = 0; i < dice.Length; i++)
            {
                int ii = i; var d = dice[i]; float delay = .3f + i * .12f;
                StartCoroutine(DieFall(d, new Vector3(dx[i], DY, 0), delay, UnityEngine.Random.Range(-1, 2) * 360 + UnityEngine.Random.Range(-40, 40)));
            }
            if (logo)
            {
                var logoSize = logoArt.bounds.size;
                float scale = Mathf.Min(8f / logoSize.x, 4.4f / logoSize.y);
                yield return Tw.Run(.48f, Ease.OutCubic, k =>
                {
                    logo.color = A(Color.white, k);
                    logo.transform.localScale = Vector3.one * (scale * Mathf.Lerp(.94f, 1f, k));
                });
            }
            else
            {
                yield return Tw.Wait(1.2f);
                yield return Stamp(letters, .06f, 1.6f, true);
            }
            if (helm) StartCoroutine(HelmIn(helm));
            if (rec) StartCoroutine(Tw.Run(.5f, null, k => rec.color = A(Pal.Mute, k * .8f)));
            foreach (var b in btns) { b.root.gameObject.SetActive(true); b.offPos = new Vector3(0, -1.5f, 0); }
            StartCoroutine(Tw.Run(.35f, Ease.OutBack, k => { foreach (var b in btns) b.offPos = new Vector3(0, -1.5f * (1 - k), 0); }));
            yield return Tw.Wait(.3f); ready = true; float tStart = Time.unscaledTime, nextWave = tStart + 2.5f;

            // 대기
            while (!go)
            {
                Gfx.Cover(backdrop);
                float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); bool live = !Open || active == 1;
                foreach (var b in btns) b.Tick(m, true, dt);
                float now = Time.unscaledTime;
                for (int i = 0; i < dice.Length; i++) if (!hop[i]) dice[i].t.localPosition = new Vector3(dx[i], DY + .05f * Mathf.Sin(now * 2.2f + i * 1.3f), 0);   // 숨 쉬듯 살짝
                titleGlow.color = A(Pal.Gold, .08f + .05f * Mathf.Sin(now * 1.6f));
                if (!logo && now >= nextWave) { nextWave = now + 4.5f; StartCoroutine(LetterWave(letters)); }
                for (int i = 0; i < NM; i++)
                {
                    var p = motes[i].localPosition; p.y += mv[i].x * dt; p.x += Mathf.Sin(Time.unscaledTime * .7f + mv[i].y) * mv[i].z * dt; if (p.y > 5.6f) { p.y = -5.6f; p.x = UnityEngine.Random.Range(-9.5f, 9.5f); }
                    motes[i].localPosition = p;
                }
                if (Input.GetMouseButtonDown(0) && !start.Hover && !bRule.Hover && !bCodex.Hover)
                    for (int i = 0; i < dice.Length; i++) if (!hop[i] && Mathf.Abs(m.x - dice[i].t.localPosition.x) < .62f && Mathf.Abs(m.y - dice[i].t.localPosition.y) < .62f) { hop[i] = true; int ii = i; StartCoroutine(Hop(dice, ii, hop)); }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) go = true;
                if (Input.GetKeyDown(KeyCode.F1)) wantHelp = true;
                if (Hud.AutoClick >= 0 && Time.unscaledTime - tStart >= Hud.AutoClick) go = true;
                if (wantHelp) { wantHelp = false; yield return Help(); }
                if (wantCodex) { wantCodex = false; yield return Codex(); }
                yield return null;
            }
            // 퇴장: 글자·주사위가 위로 흩어짐 → 와이프
            Ui.Snd("ui_click");
            var outs = new List<IEnumerator>();
            if (logo) outs.Add(Tw.Run(.25f, Ease.OutCubic, k => logo.color = A(Color.white, 1 - k)));
            foreach (var t in letters) { var tr = t.transform; var p0 = tr.localPosition; float rz = UnityEngine.Random.Range(-40f, 40f); outs.Add(Tw.Run(.25f, Ease.InCubic, k => { if (tr) { tr.localPosition = p0 + new Vector3(0, 8 * k, 0); tr.localEulerAngles = new Vector3(0, 0, rz * k); } })); }
            foreach (var d in dice) { var tr = d.t; var p0 = tr.localPosition; outs.Add(Tw.Run(.25f, Ease.InCubic, k => { if (tr) tr.localPosition = p0 + new Vector3(0, 9 * k, 0); })); }
            foreach (var b in btns) b.root.gameObject.SetActive(false);
            yield return Tw.All(this, outs.ToArray());
            yield return Wipe(true);
            Destroy(root.gameObject); active--;
            yield return Wipe(false);
        }
        const float HelmX = -2.8f, HelmY = -.05f;
        // 기사가 아래에서 뛰어올라 바닥 타일에 착지 (먼지 + 쿵)
        IEnumerator HelmIn(Transform helm)
        {
            yield return Tw.Move(helm, new Vector3(HelmX, HelmY + .5f, 0), .28f, Ease.OutCubic);
            yield return Tw.Move(helm, new Vector3(HelmX, HelmY, 0), .12f, Ease.InQuad);
            Ui.Snd("land_thud", 1, .7f); Gfx.Burst(helm.position + new Vector3(0, -1.1f, 0), Pal.Mute, 10, 2.5f, .12f, .4f, 0, 140);
            var b = helm.localScale; yield return Tw.Run(.18f, null, k => { if (helm) helm.localScale = new Vector3(b.x * (1 + .12f * Mathf.Sin(k * Mathf.PI)), b.y * (1 - .1f * Mathf.Sin(k * Mathf.PI)), 1); });
            if (helm) helm.localScale = b;
        }
        // 제목 글자가 차례로 살짝 뛰는 물결 (대기 중 주기적으로)
        IEnumerator LetterWave(List<TextMesh> L)
        {
            foreach (var t in L)
            {
                var tr = t.transform; if (!tr) yield break; var p0 = tr.localPosition;
                StartCoroutine(Tw.Run(.3f, null, k => { if (tr) tr.localPosition = p0 + new Vector3(0, .14f * Mathf.Sin(k * Mathf.PI), 0); }));
                yield return Tw.Wait(.06f);
            }
        }
        IEnumerator DieFall(Ui.Die2D d, Vector3 to, float delay, float spin)
        {
            yield return Tw.Wait(delay); Ui.Snd("dice_rattle");
            StartCoroutine(Tw.Move(d.t, to, .75f, Ease.OutBounce)); StartCoroutine(Tw.Rotate(d.body, spin, .75f, Ease.OutCubic));
            yield return Tw.Wait(.4f); Ui.Snd("dice_land", 1 - .08f * d.v / 6f);
        }
        IEnumerator Hop(Ui.Die2D[] dice, int i, bool[] hop)
        {
            var d = dice[i]; var tr = d.t; var p0 = tr.localPosition; float rz = d.body.localEulerAngles.z; Ui.Snd("dice_clack");
            yield return Tw.Run(.55f, null, k =>
            {
                if (!tr) return; tr.localPosition = p0 + new Vector3(0, 6.4f * k * (1 - k), 0);
                d.body.localEulerAngles = new Vector3(0, 0, rz + 360 * Ease.OutCubic(k));
            });
            d.Set(UnityEngine.Random.Range(1, 7)); tr.localPosition = p0; Ui.Snd("dice_land");
            hop[i] = false;
            if (dice[0].v == dice[1].v && dice[1].v == dice[2].v)
            {
                Ui.Snd("combo_triple"); foreach (var o in dice) Gfx.Burst(o.t.position, Pal.Gold, 14, 5, .18f, .8f, .6f, 140);
            }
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
            Gfx.TextS(og, title ?? (canRest ? (offer.Count == 0 ? "유물 칸이 가득 찼다" : "유물 선택") : "시작 유물"), .9f, Pal.Gold, B + 10, new Vector3(0, Layout.RewardTitleY + .45f, 0));
            Gfx.Text(og, sub != null ? sub + "   (1~" + n + " 키)" : canRest ? "하나를 고르거나, 쉬어서 체력을 회복한다   (1~" + n + " 키)" : "첫 유물을 고른다   (1~" + n + " 키)", .24f, Pal.Mute, B + 10, new Vector3(0, Layout.RewardTitleY - .15f, 0));
            var cards = new List<Btn>(); int pick = -1; bool live = false;
            for (int i = 0; i < n; i++)
            {
                bool rest = i == offer.Count, tmp = !rest && offer[i].id.StartsWith("die_"); var rd = rest ? null : offer[i]; Color col = rest ? Pal.Green : Gfx.Hex(rd.color); int ii = i;
                int rare = rest || tmp || rd.id.StartsWith("boon_") || rd.id.StartsWith("elite_") ? -1 : Rules.Rarity(rd.id); Color edge = rare < 0 ? col : RareCol(rare);   // 테두리 = 등급색
                var b = new Btn(og, new Vector2((i - (n - 1) / 2f) * Layout.RewardPitch, 0), Layout.RewardCardSize, Pal.Panel, edge, B + 20, "card");
                float hx = Layout.RewardCardSize.x / 2 - .28f, hy = Layout.RewardCardSize.y / 2 - .32f;   // 카드 모서리 글자 자리
                if (rare >= 0) Gfx.Text(b.root, Rules.RarityName[rare] + (string.IsNullOrEmpty(rd.tag) ? "" : " · " + rd.tag), .2f, edge, B + 24, new Vector3(hx, hy, 0), TextAnchor.MiddleRight);
                else if (tmp) Gfx.Text(b.root, "임시", .2f, Pal.Mute, B + 24, new Vector3(hx, hy, 0), TextAnchor.MiddleRight);
                if (rare == 2) Gfx.GlowSpr(b.root, Pal.Gold, 3.4f, B + 19);   // 전설: 은은한 금빛
                b.hoverLift = .12f; b.hoverScale = 1.05f; b.enabled = () => live; b.click = () => { if (pick < 0) pick = ii; };
                var ig = Gfx.Go("icon", b.root, new Vector3(0, 1.2f, 0)).transform;
                if (rest)
                {
                    Ui.LetterTile(ig, .9f, col, "", B + 24); Ui.Rect(ig, new Vector2(.5f, .14f), Pal.Pip, B + 26); Ui.Rect(ig, new Vector2(.14f, .5f), Pal.Pip, B + 26);
                    b.Label("휴식", .34f, Pal.Ink, new Vector3(0, .47f, 0));
                    int amt = S != null ? Rules.RestAmt(S) : 0; string d = "체력 " + amt + " 회복" + (S != null ? "\n" + S.hp + " → " + Mathf.Min(S.max, S.hp + amt) : "");
                    Gfx.Text(b.root, d, .26f, Pal.Green, B + 24, new Vector3(0, .12f, 0), TextAnchor.UpperCenter);
                }
                else
                {
                    if (PxArt.Icon(ig, "relic_" + rd.id, .9f, B + 24) == null) Ui.LetterTile(ig, .9f, col, Ui.First(rd.name), B + 24);
                    b.Label(Ui.Fit(rd.name, .34f, 2.5f), .34f, Pal.Ink, new Vector3(0, .47f, 0));
                    Ui.Rect(b.root, new Vector2(1.9f, .025f), A(Pal.Line, .9f), B + 24, new Vector3(0, .18f, 0));   // 이름과 설명 사이 구분선
                    float sz = .24f, top = .02f; var w = Ui.WrapFit(Ui.Desc(rd.desc), ref sz, 2.4f, top + Layout.RewardCardSize.y / 2 - .15f, .19f, Ui.DescSpacing);
                    Ui.SetDesc(Gfx.Text(b.root, "", .24f, Pal.Ink, B + 24, new Vector3(0, top, 0), TextAnchor.UpperCenter), w, .24f, sz);
                }
                Gfx.Text(b.root, "[" + (i + 1) + "]", .2f, Pal.Mute, B + 24, new Vector3(-Layout.RewardCardSize.x / 2 + .28f, Layout.RewardCardSize.y / 2 - .32f, 0), TextAnchor.MiddleLeft);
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
            var cb = cards[pick]; cb.hoverScale = 1.15f; cb.face = Color.Lerp(Pal.Panel, Pal.Ink, .35f); StartCoroutine(Tw.Run(.12f, null, k => cb.face = Color.Lerp(Color.Lerp(Pal.Panel, Pal.Ink, .35f), Pal.Panel, k)));
            float tt = Time.unscaledTime; while (Time.unscaledTime - tt < .5f) { foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime); cb.offPos = new Vector3(0, .12f, 0); yield return null; }
            yield return Tw.Run(.2f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)));
            Destroy(root.gameObject); active--; if (discard != null) onDiscard(discard); done(restPick ? null : offer[pick].id);
        }
        // 교체 2단계: 위에 새 유물 한 장, 아래에 가진 유물 6장. 고른 유물 id를 result로, Esc면 null.
        IEnumerator DiscardStep(Transform root, State S, RelicDef nw, Action<string> result, int B)
        {
            var g = Gfx.Go("swap", root).transform; int n = S.relics.Count; bool live = false; int pick = -1;
            Gfx.TextS(g, "버릴 유물을 고른다", .9f, Pal.Gold, B + 10, new Vector3(0, 4.05f, 0));
            Gfx.Text(g, "1~" + n + " 키 선택 · Esc 돌아가기", .24f, Pal.Mute, B + 10, new Vector3(0, 3.5f, 0));
            // 세로 카드: 아이콘 · 이름 · 설명 (설명은 카드 안에 들어오게 글자를 줄인다)
            void Face(Btn b, RelicDef d, float icon)
            {
                float hh = b.size.y / 2;
                var ig = Gfx.Go("icon", b.root, new Vector3(0, hh - .5f, 0)).transform; var col = Gfx.Hex(d.color);
                if (PxArt.Icon(ig, "relic_" + d.id, icon, B + 24) == null) Ui.LetterTile(ig, icon, col, Ui.First(d.name), B + 24);
                b.Label(Ui.Fit(d.name, .26f, b.size.x - .2f), .26f, Pal.Ink, new Vector3(0, hh - 1.02f, 0));
                float sz = .2f, top = hh - 1.25f; var w = Ui.WrapFit(Ui.Desc(d.desc), ref sz, b.size.x - .24f, top + hh - .1f, .16f, Ui.DescSpacing);
                Ui.SetDesc(Gfx.Text(b.root, "", .2f, Pal.Ink, B + 24, new Vector3(0, top, 0), TextAnchor.UpperCenter), w, .2f, sz);
            }
            // 가로 카드 (새 유물): 왼쪽 아이콘, 오른쪽 이름 + 설명
            var nb = new Btn(g, new Vector2(0, 2.15f), new Vector2(5.4f, 1.85f), Pal.Panel, Gfx.Hex(nw.color), B + 20, "new");
            {
                var ig = Gfx.Go("icon", nb.root, new Vector3(-2.15f, 0, 0)).transform;
                if (PxArt.Icon(ig, "relic_" + nw.id, .8f, B + 24) == null) Ui.LetterTile(ig, .8f, Gfx.Hex(nw.color), Ui.First(nw.name), B + 24);
                nb.Label(Ui.Fit(nw.name, .3f, 3.2f), .3f, Pal.Ink, new Vector3(-1.55f, .6f, 0), TextAnchor.MiddleLeft);
                Gfx.Text(nb.root, "새 유물", .2f, Pal.Gold, B + 24, new Vector3(2.5f, .7f, 0), TextAnchor.MiddleRight);
                float sz = .22f; var w = Ui.WrapFit(Ui.Desc(nw.desc), ref sz, 3.95f, 1.15f, .17f, Ui.DescSpacing);
                Ui.SetDesc(Gfx.Text(nb.root, "", .22f, Pal.Ink, B + 24, new Vector3(-1.55f, .35f, 0), TextAnchor.UpperLeft), w, .22f, sz);
            }
            var cards = new List<Btn>();
            for (int i = 0; i < n; i++)
            {
                var d = Rules.Relic(S.relics[i]); int ii = i; bool uq = d.rar == 3;   // 고유 유물은 버릴 수 없다
                var b = new Btn(g, new Vector2((i - (n - 1) / 2f) * 2.3f, -1.45f), new Vector2(2.15f, 3.3f), Pal.Panel, Gfx.Hex(d.color), B + 20, "old");
                b.hoverLift = .1f; b.enabled = () => live && !uq; b.click = () => { if (pick < 0) pick = ii; }; Face(b, d, .6f);
                Gfx.Text(b.root, uq ? "고유 · 버릴 수 없다" : "[" + (i + 1) + "]", .2f, uq ? Pal.Violet : Pal.Mute, B + 24, new Vector3(-b.size.x / 2 + .25f, b.size.y / 2 - .3f, 0), TextAnchor.MiddleLeft); cards.Add(b);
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
            Ui.Snd(win ? "victory" : "defeat");
            // 색종이 (승리)
            Transform[] conf = new Transform[win ? 60 : 0]; var cv = new Vector3[conf.Length];
            for (int i = 0; i < conf.Length; i++) { conf[i] = Ui.Rect(root, Vector2.one * .09f, i % 3 == 0 ? Pal.Ivory : Pal.Gold, B + 30, new Vector3(UnityEngine.Random.Range(-9.6f, 9.6f), UnityEngine.Random.Range(5.5f, 12f), 0), "c").transform; cv[i] = new Vector3(UnityEngine.Random.Range(1.2f, 2.6f), UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-200f, 200f)); }
            yield return Tw.Wait(.5f);
            var ttl = Letters(root, s.endless ? "무한 탑 " + (s.stage + 1) + "층" : win ? Rules.MON[Rules.STAGES[Rules.STAGES.Length - 1].boss].name + " 격파!" : "쓰러졌다…", win ? 1.26f : .9f, win ? Pal.Gold : Pal.Ink, 2.5f, B + 12);
            yield return Stamp(ttl, win ? .06f : .05f, win ? 1.6f : 1f, win);
            string line = (s.ember > 0 ? "불씨 " + s.ember + " · " : "") + (s.endless ? Rules.MON[Rules.STAGES[Rules.STAGES.Length - 1].boss].name + " 격파 후 " + (s.stage + 1 - Rules.STAGES.Length) + "층 더 · 총 " + turns + "턴 · 처치 " + s.kills : win ? "체력 " + s.hp + "/" + s.max + " · 유물 " + s.relics.Count + "개 · 총 " + turns + "턴" : (s.stage + 1) + "층 " + turns + "턴 · 유물 " + s.relics.Count + "개 · 처치 " + s.kills);
            var gi = Game.I; if (gi != null && gi.S == s) line += " · 시간 " + Game.Clock(gi.RunClock);   // 런 타이머 (사용자 2026-12-21)
            Gfx.TextS(root, line, .34f, Pal.Ink, B + 12, new Vector3(0, 1.45f, 0));
            if (gi != null && gi.S == s && gi.ActSplits.Count > 0)   // 막별 시간
            {
                var parts = new List<string>(); float prev = 0; for (int i = 0; i < gi.ActSplits.Count; i++) { parts.Add((i + 1) + "막 " + Game.Clock(gi.ActSplits[i] - prev)); prev = gi.ActSplits[i]; }
                Gfx.TextS(root, string.Join("  ·  ", parts), .24f, A(Pal.Mute, 1), B + 12, new Vector3(0, 1.08f, 0));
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
            float rowY0 = rows.Count > 4 ? .75f : .55f, rowStep = rows.Count > 4 ? .46f : .55f;   // 줄이 많으면 촘촘히 (합계 줄 -2.35와 겹치지 않게)
            for (int i = 0; i < rows.Count; i++) { tms[i] = Gfx.TextS(root, "", .34f, Pal.Ember, B + 12, new Vector3(-3.5f, rowY0 - i * rowStep, 0)); tms[i].gameObject.SetActive(false); }
            var totalT = Gfx.TextS(root, "쇠조각 +" + total, .9f, Pal.Ember, B + 12, new Vector3(0, -2.35f, 0)); totalT.gameObject.SetActive(false);
            var btn = new Btn(root, new Vector2(0, -3.95f), new Vector2(3.4f, .9f), Pal.Gold, Pal.Dark(Pal.Gold), B + 14, "next"); btn.Label("돌아가기", .42f, Pal.Pip, default); btn.root.gameObject.SetActive(false);
            bool revealed = false, clicked = false; btn.click = () => clicked = true; LastScrap = total;
            StartCoroutine(Reveal());
            IEnumerator Reveal()
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var tm = tms[i]; var r = rows[i]; tm.gameObject.SetActive(true); int cnt = int.Parse(r[1]); int val; bool num = int.TryParse(r[2], out val); Ui.Snd("scrap_tally");
                    float x0 = -4.5f, x1 = -2.2f;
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
                totalT.gameObject.SetActive(true); Ui.Snd("scrap_get"); Gfx.Burst(new Vector3(0, -2.35f, Layout.ZOverlay), Pal.Ember, 12, 4, .16f, .7f, .8f, 140);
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
            public void Bar(Transform p, float x, int order) { Ui.Rect(p, new Vector2(.05f, top - bottom), Pal.Line, order, new Vector3(x, (top + bottom) / 2, 0)); thumb = Ui.Rect(p, new Vector2(.09f, 1), Pal.Mute, order + 1, new Vector3(x, 0, 0)).transform; trackH = top - bottom; trackY = (top + bottom) / 2; }
            public void Tick(bool hover)
            {
                float view = top - bottom, max = Mathf.Max(0, total - view);
                if (hover) off -= Input.mouseScrollDelta.y * .9f;
                if (Input.GetKey(KeyCode.DownArrow)) off += Time.unscaledDeltaTime * 6; if (Input.GetKey(KeyCode.UpArrow)) off -= Time.unscaledDeltaTime * 6;
                off = Mathf.Clamp(off, 0, max);
                foreach (var i in items)
                {
                    float wy = top - i.y + off; bool v = wy <= top + .001f && wy - i.h >= bottom - .001f;
                    if (v != i.vis) { i.vis = v; i.t.gameObject.SetActive(v); }
                    if (v) i.t.localPosition = new Vector3(i.x, wy, 0);
                }
                if (thumb) { bool on = max > 0; thumb.gameObject.SetActive(on); if (on) { float h = Mathf.Max(.4f, trackH * view / total); thumb.localScale = new Vector3(.09f, h, 1); thumb.localPosition = new Vector3(thumb.localPosition.x, trackY + trackH / 2 - h / 2 - (trackH - h) * (off / max), 0); } }
            }
        }
        class Doc
        {
            public Scroll sc; public Transform parent; public float y; public int order;
            public void P(string text, float size, Color col, float width, float x, float gap)
            {
                y += gap; string w = Ui.Wrap(text, size, width); var tm = Gfx.Text(parent, w, size, col, order, default, TextAnchor.UpperLeft); float h = Ui.Lines(w) * size * 1.32f; sc.Add(tm.transform, x, y, h); y += h;
            }
        }

        bool closing;

        // ───────────────────────── 규칙 ─────────────────────────
        public IEnumerator Help()
        {
            active++; var root = NewRoot("help"); const int B = 130; var btns = new List<Btn>(); closing = false;
            Ui.Rect(root, new Vector2(20, 12), Layout.Dim, B);
            Ui.MakeBox(root, Layout.BigPanelSize, Pal.Panel, Pal.Line, B + 1);
            Gfx.TextS(root, "규칙", .6f, Pal.Gold, B + 5, new Vector3(-5.6f, 3.95f, 0), TextAnchor.MiddleLeft);
            var close = new Btn(root, new Vector2(4.6f, 3.95f), new Vector2(1.9f, .62f), Pal.Btn, Pal.Line, B + 5, "close"); close.Label("닫기 [Esc]", .26f, Pal.Ink, default); close.click = () => closing = true; btns.Add(close);
            Gfx.Text(root, "마우스 휠로 스크롤 · F1 / Esc 닫기", .2f, Pal.Mute, B + 5, new Vector3(-5.6f, -4.15f, 0), TextAnchor.MiddleLeft);
            var sc = new Scroll { top = 3.45f, bottom = -3.85f }; sc.Bar(root, 5.65f, B + 4);
            var doc = new Doc { sc = sc, parent = root, order = B + 5 }; float W = 10.6f, X = -5.3f;
            var S = Game.I ? Game.I.S : null; var ch = Rules.CHARS[S != null ? S.ch : "knight"]; double pair = ch.pair * (S != null && Rules.Has(S, "mirror") ? 1.5 : 1), tri = ch.triple * (S != null && Rules.Has(S, "crown") ? 1.5 : 1);   // Rules.Combo와 같은 곱
            doc.P("기본", .34f, Pal.Gold, W, X, 0);
            doc.P("주사위를 굴려 눈을 확인하고, 아래 트레이의 주사위를 위쪽 공격칸(열마다 하나)이나 왼쪽 방어칸으로 끌어다 놓는다.", .24f, Pal.Ink, W, X, .12f);
            doc.P("턴을 끝내면 놓은 주사위가 한꺼번에 해결된다. 공격칸의 눈 합이 그 열 맨 앞 몬스터의 체력을 깎고, 방어칸의 합은 방어가 되어 이번 적 턴의 피해를 먼저 막는다.", .24f, Pal.Ink, W, X, .1f);
            doc.P("몬스터의 숫자(행동 대기)가 1이면 이번 적 턴에 공격한다. 왼쪽 아래 붉은 칩이 받을 공격의 합이고, 방어가 그 이상이면 파란 '안전'이 뜬다.", .24f, Pal.Ink, W, X, .1f);
            doc.P("트레이의 주사위를 짧게 클릭하면 고정되어 다시 굴려도 눈이 바뀌지 않는다. " + Hud.SkillDesc(ch.skill).Replace("결정", Rules.SkillName(ch.skill) + " 결정"), .24f, Pal.Ink, W, X, .1f);
            doc.P("콤보 (같은 칸 안의 주사위끼리, 방어칸도 같다)", .34f, Pal.Gold, W, X, .35f);
            doc.P("눈이 같은 2개 — 페어  ×" + Ui.Num(pair) + "\n눈이 같은 3개 — 트리플  ×" + Ui.Num(tri) + (ch.pierce ? "   (남는 피해가 뒤의 적에게 관통)" : "") + (Rules.StraightOn ? "\n서로 다른 연속 눈 3개 이상 — 스트레이트  ×" + Ui.Num(Rules.StraightMult) + "\n연속 눈 4개 이상 — 롱 스트레이트  ×" + Ui.Num(Rules.LongMult) : "") +
                "\n페어 두 쌍 (4개) — 투페어  ×" + Ui.Num(Rules.TwoPairMult) + "\n트리플 + 페어 (5개) — 풀하우스  ×" + Ui.Num(Rules.FullMult) + "\n눈이 같은 4개 — 포카드  ×" + Ui.Num(Rules.FourMult) + "\n눈이 같은 5개 — 파이브카드  ×" + Ui.Num(Rules.FiveMult) + "\n한 칸에 주사위 5개까지. 여러 족보가 겹치면 배수가 큰 것 하나", .24f, Pal.Ink, W, X, .12f);
            doc.P("퍼펙트", .34f, Pal.Gold, W, X, .35f);
            doc.P("적의 남은 체력과 똑같은 피해로 처치하면 퍼펙트 (또는 주사위 눈의 합이 남은 체력과 같을 때). 처치한 피해의 절반이 양옆 열의 맨 앞 적에게 튄다(파편으로 또 퍼펙트가 나면 이어서 튄다). 퍼펙트가 이어지면 콤보가 쌓이고(오른쪽 금 막대), 주사위로 넘치게 잡거나 층을 넘어가면 0부터. 퍼펙트마다 쇠조각 = 콤보(최대 2).", .24f, Pal.Ink, W, X, .12f);
            doc.P("퍼펙트 패링", .34f, Pal.Gold, W, X, .35f);
            doc.P("퍼펙트 패링: 방어가 받을 피해와 딱 같으면 피해 0, 막은 만큼 되받아친다 (공격한 앞줄 적마다 자기 공격만큼). 방어 칩이 금색으로 바뀌면 패링 가능.", .24f, Pal.Ink, W, X, .12f);
            doc.P("조작", .34f, Pal.Gold, W, X, .35f);
            doc.P("끌어서 놓기: 주사위 이동   클릭: 고정 / 트레이로 되돌리기\n칸을 클릭해 고른 뒤 주사위 클릭 또는 숫자키: 그 칸에 놓기 (칸 위에 마우스만 올려도 숫자키)\n우클릭: 방어칸 ↔ 트레이   Q: 모두 되돌리기\nR 던지기 · 다시 굴리기: 꾹 눌렀다 뗀다 (바늘이 왼쪽 끝 칸이면 낮은 눈, 오른쪽 끝 칸이면 높은 눈이 조금 더 잘 나온다)\nF 스킬   E 또는 Space 턴 종료\n1~4 보상 선택   F1 규칙   Esc 닫기\n연출 중 화면을 누르고 있으면 빨리 감기", .24f, Pal.Ink, W, X, .12f);
            doc.P("맵 규칙", .34f, Pal.Gold, W, X, .35f);
            foreach (var r in Rules.MAP_RULES) doc.P("· " + r, .24f, Pal.Ink, W - .3f, X, .08f);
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
            Ui.MakeBox(root, Layout.BigPanelSize, Pal.Panel, Pal.Line, B + 1);
            Gfx.TextS(root, "가방", .6f, Pal.Gold, B + 5, new Vector3(-5.6f, 3.95f, 0), TextAnchor.MiddleLeft);
            var close = new Btn(root, new Vector2(4.6f, 3.95f), new Vector2(1.9f, .62f), Pal.Btn, Pal.Line, B + 5, "close"); close.Label("닫기 [Tab / Esc]", .24f, Pal.Ink, default); close.click = () => closing = true; btns.Add(close);
            const float RX = -5.6f, CX = -1.15f, LX = 2.2f; const float Top = 3.2f;
            Gfx.Text(root, "유물 " + S.relics.Count + "개", .26f, Pal.Gold, B + 5, new Vector3(RX, Top, 0), TextAnchor.MiddleLeft);
            Gfx.Text(root, "콤보표 (같은 칸 안의 주사위끼리)", .26f, Pal.Gold, B + 5, new Vector3(CX, Top, 0), TextAnchor.MiddleLeft);
            Gfx.Text(root, "전투 기록", .26f, Pal.Gold, B + 5, new Vector3(LX, Top, 0), TextAnchor.MiddleLeft);
            // 유물 목록: 설명 길이만큼 줄 높이를 잡는다. 한 장에 안 들어가면 설명 글자를 줄이고, 그래도 넘치면 페이지로 나눈다 (휠 · ←→ · 버튼).
            // 빈 칸은 6개까지 점선으로 (개수 제한은 없다, 사용자 2026-12-21)
            const float DW = 3.35f, RowGap = .2f, NameH = .36f, Bottom = -4.3f, PageBottom = -3.65f, y0 = 2.65f; float ds = .21f; int n = S.relics.Count;
            var descs = new string[n]; for (int i = 0; i < n; i++) descs[i] = Ui.Desc(Hud.RelicDescNow(S, S.relics[i]));
            var wr = new string[n]; var starts = new List<int>();   // 페이지마다 첫 유물 번호
            float RowH(int i) => Mathf.Max(.7f, NameH + Ui.Lines(wr[i]) * ds * Ui.LineK * Ui.DescSpacing) + RowGap;
            int Paginate(float bottom)   // 마지막 장을 뺀 가장 적은 장의 유물 수
            {
                for (int i = 0; i < n; i++) wr[i] = Ui.Wrap(descs[i], ds, DW);
                starts.Clear(); starts.Add(0); float h = 0; int min = int.MaxValue;
                for (int i = 0; i < n; i++) { float r = RowH(i); if (h + r > y0 - bottom && i > starts[starts.Count - 1]) { min = Mathf.Min(min, i - starts[starts.Count - 1]); starts.Add(i); h = 0; } h += r; }
                return h + Mathf.Max(0, 6 - n) * .7f > y0 - bottom ? 0 : min;
            }
            while (Paginate(Bottom) != int.MaxValue && ds > .165f) ds -= .01f;
            if (starts.Count > 1) { ds = .21f; while (Paginate(PageBottom) < 4 && ds > .165f) ds -= .01f; }   // 한 장에 4개 이상: 글자를 줄이면 픽셀 글꼴 획이 끊겨 되도록 원래 크기로
            int page = 0; Transform pg = null; TextMesh pgTxt = null; float wheelT = 0;
            void ShowPage(int p)
            {
                p = Mathf.Clamp(p, 0, starts.Count - 1); if (pg != null) { if (p == page) return; Destroy(pg.gameObject); Ui.Snd("ui_hover"); }
                page = p; pg = Gfx.Go("relics", root).transform; float y = y0; int end = p + 1 < starts.Count ? starts[p + 1] : Mathf.Max(6, n);
                for (int i = starts[p]; i < end; i++)
                {
                    var ic = new Vector3(RX + .3f, y - .3f, 0);
                    if (i >= n) { if (n < 6) Ui.Dashed(pg, Vector2.one * .56f, Pal.Line, B + 5, ic); y -= .7f; continue; }
                    var d = Rules.Relic(S.relics[i]);
                    if (PxArt.Icon(pg, "relic_" + d.id, .6f, B + 5, ic) == null) Ui.LetterTile(pg, .56f, Gfx.Hex(d.color), Ui.First(d.name), B + 5, ic);
                    Gfx.TextS(pg, Ui.Fit(d.name, .28f, DW), .28f, Pal.Ink, B + 5, new Vector3(RX + .75f, y - .15f, 0), TextAnchor.MiddleLeft);
                    Ui.SetDesc(Gfx.Text(pg, "", .21f, Pal.Ink, B + 5, new Vector3(RX + .75f, y - NameH, 0), TextAnchor.UpperLeft), wr[i], .21f, ds);
                    y -= RowH(i);
                }
                if (pgTxt != null) Ui.Set(pgTxt, (page + 1) + "/" + starts.Count);
            }
            if (starts.Count > 1)
            {
                const float PX = RX + 2.05f, PY = -4.02f; pgTxt = Gfx.Text(root, "", .24f, Pal.Ink, B + 5, new Vector3(PX, PY, 0));
                foreach (int dir in new[] { -1, 1 })
                {
                    var b = new Btn(root, new Vector2(PX + dir * .85f, PY), new Vector2(.7f, .46f), Pal.Btn, Pal.Line, B + 5, "page"); b.Label(dir < 0 ? "◀" : "▶", .24f, Pal.Gold, default);
                    b.enabled = () => page + dir >= 0 && page + dir < starts.Count; b.click = () => ShowPage(page + dir); btns.Add(b);
                }
            }
            ShowPage(0);
            var rows = Hud.Combos(S);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = 2.6f - i * .42f;
                Gfx.Text(root, rows[i][0], .26f, Pal.Ink, B + 5, new Vector3(CX, y, 0), TextAnchor.MiddleLeft);
                Gfx.Text(root, rows[i][1], .26f, Pal.Gold, B + 5, new Vector3(CX + 3.1f, y, 0), TextAnchor.MiddleRight);
            }
            int ln = 0; for (int i = 0; i < log.Length; i++) if (log[i] != null) { Gfx.Text(root, Ui.Fit(log[i], .22f, 3.5f), .22f, i == log.Length - 1 ? Pal.Ink : Pal.Mute, B + 5, new Vector3(LX, 2.6f - ln * .46f, 0), TextAnchor.MiddleLeft); ln++; }
            if (ln == 0) Gfx.Text(root, "아직 기록이 없다", .22f, Pal.Mute, B + 5, new Vector3(LX, 2.6f, 0), TextAnchor.MiddleLeft);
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
            var root = NewRoot("achToast"); const int B = 400; float y1 = 3.85f, y0 = 6.3f;
            var box = Gfx.Go("box", root, new Vector3(0, y0, 0)).transform;
            Ui.MakeBox(box, new Vector2(5.6f, 1.05f), Pal.Panel, Pal.Gold, B);
            Trophy(box, 1.1f, Pal.Gold, B + 4, new Vector3(-2.25f, 0, 0));
            Gfx.Text(box, "업적 달성", .2f, Pal.Gold, B + 4, new Vector3(-1.7f, .28f, 0), TextAnchor.MiddleLeft);
            Gfx.TextS(box, Ui.Fit(a.name, .32f, 3.9f), .32f, Pal.Ink, B + 4, new Vector3(-1.7f, -.02f, 0), TextAnchor.MiddleLeft);
            Gfx.Text(box, Ui.Fit(a.desc, .19f, 3.9f), .19f, Pal.Mute, B + 4, new Vector3(-1.7f, -.3f, 0), TextAnchor.MiddleLeft);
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
            Ui.MakeBox(root, Layout.BigPanelSize, Pal.Panel, Pal.Line, B + 1);
            Gfx.TextS(root, "업적", .6f, Pal.Gold, B + 5, new Vector3(-5.6f, 3.95f, 0), TextAnchor.MiddleLeft);
            Gfx.Text(root, AchRules.Unlocked(d) + " / " + AchRules.All.Count + "  ·  퍼펙트 누적 " + d.st.perfects + " · 최고 콤보 " + d.st.bestChain, .24f, Pal.Mute, B + 5, new Vector3(-4.2f, 3.92f, 0), TextAnchor.MiddleLeft);
            var close = new Btn(root, new Vector2(4.6f, 3.95f), new Vector2(1.9f, .62f), Pal.Btn, Pal.Line, B + 5, "close"); close.Label("닫기 [Esc]", .26f, Pal.Ink, default); close.click = () => closing = true; btns.Add(close);
            Gfx.Text(root, "보상은 없다. 자랑만 남는다 · 마우스 휠로 스크롤", .2f, Pal.Mute, B + 5, new Vector3(-5.6f, -4.15f, 0), TextAnchor.MiddleLeft);
            var sc = new Scroll { top = 3.45f, bottom = -3.85f }; sc.Bar(root, 5.65f, B + 4);
            const float X0 = -5.6f, CW = 5.55f, RH = .82f; float y = 0;
            foreach (var grp in AchRules.Groups)
            {
                var items = AchRules.All.Where(a => a.group == grp).ToList(); int got = items.Count(a => d.ach.Contains(a.id));
                var h = Gfx.Text(root, grp + "  " + got + "/" + items.Count, .28f, Pal.Gold, B + 5, default, TextAnchor.UpperLeft); sc.Add(h.transform, X0, y + .05f, .45f); y += .5f;
                for (int i = 0; i < items.Count; i++)
                {
                    var a = items[i]; bool on = d.ach.Contains(a.id), hide = a.secret && !on;
                    var g = Gfx.Go("ach_" + a.id, root).transform;
                    Ui.Rect(g, new Vector2(CW - .15f, RH - .08f), on ? A(Pal.Gold, .1f) : A(Pal.Lane, .9f), B + 3, new Vector3((CW - .15f) / 2, -RH / 2, 0));
                    Trophy(g, .9f, on ? Pal.Gold : Pal.Line, B + 5, new Vector3(.35f, -RH / 2, 0));
                    Gfx.TextS(g, Ui.Fit(hide ? "???" : a.name, .26f, 3.4f), .26f, on ? Pal.Ink : Pal.Mute, B + 5, new Vector3(.75f, -.24f, 0), TextAnchor.MiddleLeft);
                    Gfx.Text(g, Ui.Fit(hide ? "숨겨진 업적" : a.desc, .18f, CW - 1.0f), .18f, on ? Pal.Mute : Pal.Line, B + 5, new Vector3(.75f, -.56f, 0), TextAnchor.MiddleLeft);
                    var pr = on ? null : AchRules.Progress(d, a);
                    if (pr != null && pr.Value.goal > 1) Gfx.Text(g, pr.Value.cur + "/" + pr.Value.goal, .2f, Pal.Ember, B + 5, new Vector3(CW - .3f, -.24f, 0), TextAnchor.MiddleRight);
                    else if (on) Gfx.Text(g, "달성", .2f, Pal.Gold, B + 5, new Vector3(CW - .3f, -.24f, 0), TextAnchor.MiddleRight);
                    sc.Add(g, X0 + (i % 2) * CW, y + (i / 2) * RH, RH);
                }
                y += (items.Count + 1) / 2 * RH + .2f;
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
            Ui.MakeBox(root, Layout.BigPanelSize, Pal.Panel, Pal.Line, B + 1);
            Gfx.TextS(root, "도감", .6f, Pal.Gold, B + 5, new Vector3(-5.6f, 3.95f, 0), TextAnchor.MiddleLeft);
            var close = new Btn(root, new Vector2(4.6f, 3.95f), new Vector2(1.9f, .62f), Pal.Btn, Pal.Line, B + 5, "close"); close.Label("닫기 [Esc]", .26f, Pal.Ink, default); close.click = () => closing = true; btns.Add(close);
            var card = new CardView(root, new Vector2(2.95f, .9f), 4.6f, B + 5);
            var sc = new Scroll { top = 3.45f, bottom = -3.95f }; sc.Bar(root, -1.05f, B + 4);
            const float LX = -5.6f, LW = 4.4f, RH = .62f;
            var rows = new List<(Scroll.Item it, SpriteRenderer sel, int kind, string id)>(); float y = 0;
            void Head(string s) { var t = Gfx.Text(root, s, .26f, Pal.Gold, B + 5, default, TextAnchor.UpperLeft); sc.Add(t.transform, LX, y + .05f, .45f); y += .5f; }
            void Row(int kind, string id)
            {
                var g = Gfx.Go("row", root).transform; var sel = Ui.Rect(g, new Vector2(LW, RH - .04f), A(Pal.Gold, .16f), B + 3, new Vector3(LW / 2, -RH / 2, 0)); sel.enabled = false;
                string name, let; Color tint; Sprite sp = null; bool hid = kind == 1 && !Meta.Seen(id);
                if (hid) { name = "???"; let = "?"; tint = Unseen; }
                else if (kind == 1) { var d = Rules.MON[id]; name = d.name; let = Ui.First(name); tint = Ui.MonColor(id); sp = Gfx.Art("mon_" + MonsterView.ArtOf(id)); }
                else { var d = Rules.Relic(id); name = d.name; let = Ui.First(name); tint = Gfx.Hex(d.color); }
                var ic = new Vector3(.35f, -RH / 2, 0);
                if (hid) Ui.LetterTile(g, .46f, tint, let, B + 5, ic);
                else if (PxArt.Icon(g, (kind == 1 ? "mon_" : "relic_") + id, .5f, B + 5, ic) != null) { }
                else if (sp != null) { var sr = Gfx.Spr(g, sp, Color.white, B + 5, ic, "ico"); var b = sp.bounds.size; sr.transform.localScale = Vector3.one * (.5f / Mathf.Max(b.x, b.y)); }
                else Ui.LetterTile(g, .46f, tint, let, B + 5, ic, kind == 1);
                Gfx.Text(g, Ui.Fit(name, .28f, LW - 1f), .28f, hid ? A(Pal.Ink, .5f) : Pal.Ink, B + 5, new Vector3(.8f, -RH / 2, 0), TextAnchor.MiddleLeft);
                rows.Add((sc.Add(g, LX, y, RH), sel, kind, id)); y += RH;
            }
            int seenN = 0; foreach (var id in Rules.MON.Keys) if (Meta.Seen(id)) seenN++;
            Head($"몬스터 ({seenN}/{Rules.MON.Count})"); foreach (var id in Rules.MON.Keys) Row(1, id);
            y += .15f; Head("유물"); foreach (var r in Rules.RELICS) Row(2, r.id);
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
