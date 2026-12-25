// 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자 카드, 아래에 전투의 3D 주사위(면 1·2·3) 하나. 전투의 다시 굴리기 버튼(R)으로 한 번 던지면
// 카메라를 향한 면이 바뀔 때마다 그 카드가 번쩍이고(룰렛), 착지한 눈에서 불똥이 그 카드로 올라가 떠오른다. 그다음 들어가기(Space) 또는 다시 굴리기 한 번(R, 사용자 2026-12-24): 다시 굴린 눈이 마지막이고 바로 들어간다. 규칙은 Core/Break.cs, 흐름은 ShopView.FloorBreak.
// Overlays의 partial: active·NewRoot·RelicFace·CardIn·A를 같이 쓴다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DiceKnight
{
    public partial class Overlays
    {
        SpriteRenderer breakDim;
        // 쉼터 굴림 화면의 어둠: 다음 화면(상점 .25초·상자 .25초·대장장이 즉시)의 어둠이 다 선 뒤 .35초 지나 .2초에 걸쳐 끈다
        IEnumerator DropBreakDim()
        {
            var d = breakDim; breakDim = null; if (!d) yield break;
            yield return Tw.Wait(.35f); if (d) yield return Tw.Run(.2f, null, k => d.color = A(Layout.Dim, Layout.Dim.a * (1 - k)), d); if (d) Destroy(d.gameObject);
        }
        public static int QaBreakRoll = -1, QaBreakReroll = -1; public static bool QaBreakLit, QaBreakAsk;   // QA: 1~3이면 그 눈으로 고정 (캡처용). QaBreakReroll 1~3이면 고를 차례를 띄우고 그 눈으로 한 번 다시 굴린다
        static readonly RelicDef[] BreakCards =   // boon_ id라 등급 표시가 없다
        {
            new RelicDef { id = "boon_break_" + Rules.BreakShop, name = "황금마차", desc = "상점 주인에게 산다: 회복 물약 · 네잎클로버 · 유물 3", color = 0xe8c26a },
            new RelicDef { id = "boon_break_" + Rules.BreakSmith, name = "대장장이", desc = "주사위 하나 새기기 또는 인첸트 (이번 런 한정)", color = 0xff8a3d },
            new RelicDef { id = "boon_break_" + Rules.BreakChest, name = "보물상자", desc = "상자를 열어 유물 3개 중 하나를 고른다", color = 0xf2b33a },
        };
        const float BreakAskY = -2.05f, BreakCardY = .75f, BreakDieY = -3.69f, BreakDie = 1.2f, DieZ = -1.6f;   // 카드 4.3 높이: 부제(3.45) 아래 ~ -1.4, 그 아래 주사위. BreakDieY: 전투 주사위 상자(Layout.Tray -4.09)보다 조금 위. DieZ: 불투명 메시라 어둠·카드 스프라이트(root z)보다 반대각선(~1.04) 넘게 앞에
        static readonly Vector3[] FaceN = { Vector3.zero, Inv(1), Inv(2), Inv(3), Inv(4), Inv(5), Inv(6) };   // 눈 v 면의 몸통 기준 법선
        static Vector3 Inv(int v) => Quaternion.Inverse(Dice3D.FaceRot(v)) * Vector3.back;
        static int FacingFace(Quaternion rot) { int best = 1; float bd = -2; for (int v = 1; v <= 6; v++) { float d = Vector3.Dot(rot * FaceN[v], Vector3.back); if (d > bd) { bd = d; best = v; } } return best; }   // 카메라 쪽 면
        static float Flight(float h0, float vz, float g, float e, out float tFirst) { float disc = Mathf.Sqrt(vz * vz + 2 * g * h0); tFirst = (vz + disc) / g; float t = tFirst, v = disc * e; while (v > 1.3f) { t += 2 * v / g; v *= e; } return t; }   // Dice3D.Flight 복사

        public IEnumerator QaBreak(State S) { yield return BreakRoll(S, _ => { }); StartCoroutine(DropBreakDim()); }
        public IEnumerator QaFloorBreak(State S) => FloorBreak(S);   // QA BREAK_flow: 쉼터 굴림 → 다음 화면 넘어가는 사이
        static void Fit(SpriteRenderer r, float w, float h) { var b = r.sprite.bounds.size; r.transform.localScale = new Vector3(w / b.x, h / b.y, 1); }
        // 굴린 눈(1~3)을 done으로 돌려준다. 던진 뒤 입장까지 약 2.2초: 굴림·튕김 ~.9 → 정착 .22 → 불똥 .18 → 머묾 .55(클릭으로 건너뜀) → 퇴장 .25
        IEnumerator BreakRoll(State S, Action<int> done)
        {
            active++; QaBreakAsk = false; var root = NewRoot("break"); const int B = 100; bool alive = true;
            bool Tap() => !Paused && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter));
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var title = Gfx.TextS(root, "쉼터", Ds.D72, Pal.Gold, B + 10, new Vector3(0, 4.05f, 0));
            var sub = Gfx.Text(root, "주사위를 굴려 나온 곳으로 간다", Ds.T24, Pal.Mute, B + 10, new Vector3(0, 3.45f, 0));
            var cards = new Btn[3]; var cols = new Color[3]; var pop = new[] { 1f, 1f, 1f }; var bump = new float[3]; var glows = new SpriteRenderer[3]; var glowA = new float[3];   // pop: 카드 크기 배율, bump: 눈이 스칠 때 톡 튀는 양, glows: 카드 뒤 후광(스칠 때 번쩍, 나온 카드는 glowA로 유지)
            for (int i = 0; i < 3; i++)
            {
                var rd = BreakCards[i]; Color col = cols[i] = Gfx.Hex(rd.color);
                var b = cards[i] = new Btn(root, new Vector2((i - 1) * Layout.RewardPitch, BreakCardY), Layout.RewardCardSize, Pal.Panel, col, B + 20, "card");
                RelicFace(b, rd, col, col, null, (i + 1).ToString(), Pal.Gold, B);
                b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
                glows[i] = Gfx.GlowSpr(b.root, A(Pal.Gold, 0), 1, B + 19); glows[i].transform.localScale = new Vector3(5.2f, 6.8f, 1);
            }
            IEnumerator TickCards()
            {
                while (alive)
                {
                    float dt = Time.unscaledDeltaTime;
                    for (int i = 0; i < 3; i++) { cards[i].Tick(new Vector2(99, 99), true, dt); bump[i] = Mathf.Max(0, bump[i] - dt * 7); cards[i].root.localScale *= pop[i] * (1 + .05f * bump[i]); glows[i].color = A(Pal.Gold, Mathf.Max(glowA[i], .7f * bump[i])); }
                    yield return null;
                }
            }
            StartCoroutine(TickCards());
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k), dim));

            // 주사위: 전투의 3D 주사위(면 3개 = 1·2·3, 나머지는 무쇠 민면)가 상자 자리에 놓인다. 그림자는 전투처럼 높이만큼 멀어지고 커지고 옅어진다
            var home = new Vector3(0, BreakDieY, 0); var g = Gfx.Go("die", root, home + new Vector3(0, 0, DieZ)).transform;
            var die = Dice3D.MakeDieVisual(g, BreakDie, 3, null); var body = die.transform.Find("body"); var mr = body.GetComponent<MeshRenderer>(); var mpb = new MaterialPropertyBlock();
            void Glow(float k) { mr.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", Pal.Gold * (.55f * k)); mr.SetPropertyBlock(mpb); }
            body.localRotation = Dice3D.FaceRot(1 + (int)(Time.unscaledTime * 7) % 3, 90 * Random.Range(0, 4));
            var shadow = Gfx.Spr(root, Gfx.Disc(), Color.clear, B + 28, home, "shadow");
            void Shade(float h, float a = 1) { float kk = Mathf.Clamp01(h / 2f); shadow.transform.localPosition = home + new Vector3(.05f + .13f * kk, -.06f - .12f * kk, 0) * (BreakDie / .85f); Fit(shadow, 1.15f * BreakDie * (1 + .6f * kk), .95f * BreakDie * (1 + .6f * kk)); shadow.color = new Color(11 / 255f, 8 / 255f, 20 / 255f, .5f * (1 - .6f * kk) * a); }
            void Pose(float h, float s) { g.localPosition = home + new Vector3(0, 0, DieZ); g.localScale = Vector3.one * Mathf.Max(.0001f, s * (1 + h * .09f)); Shade(h, Mathf.Clamp01(s)); }   // 전투 Dice3D.LateUpdate와 같은 높이 표현
            var halo = Gfx.GlowSpr(root, A(Pal.Gold, 0), 3.4f, B + 27, home);
            // 굴리기 버튼: 전투의 다시 굴리기 버튼 그림 + 위 글자 줄. 홈 3개 중 가운데 하나만 켜져 있다가 던지면 꺼진다 (한 번뿐)
            var btn = new Btn(root, Layout.RerollBtn, Layout.BtnSize, Ui.Wood, Ui.Stone, B + 20, "rollBtn"); Ui.ArtBox(btn.box, "reroll_btn");
            var pip = Ui.Disc(btn.root, .2f, Pal.Ivory, B + 25, new Vector3(-.02f, -.04f, 0));
            if (hud) hud.HideRrCaption(true);   // 어둠 너머로 "다시 굴리기 [R]"가 겹쳐 비치지 않게
            var cap = Gfx.TextS(root, "굴리기 [R]", Ds.T24, A(Pal.Ink, 0), B + 23, (Vector3)Layout.RerollCap);
            bool thrown = false; float held = -1, power = 0; btn.enabled = () => !thrown; btn.click = () => { if (!thrown) { power = btn.held; thrown = true; } };
            btn.scaleX = 0; StartCoroutine(Tw.Run(.25f, Ease.OutBack, k => btn.scaleX = k, btn.root));
            Pose(0, 0);
            IEnumerator DieIn() { yield return Tw.Wait(.3f); Ui.Snd("die_place"); yield return Tw.Run(.25f, Ease.OutBack, k => Pose(0, k), g); }   // 카드가 깔린 뒤 주사위가 상자에 톡 놓인다
            StartCoroutine(DieIn());
            float t0 = Time.unscaledTime;
            while (!thrown)
            {
                float t = Time.unscaledTime - t0, dt = Time.unscaledDeltaTime; bool ready = t > .6f && !Paused;
                btn.Tick(ready ? Ui.Mouse() : new Vector2(99, 99), ready, dt);
                if (ready)
                {
                    if (Input.GetKeyDown(KeyCode.R)) held = 0; else if (held >= 0) { if (Input.GetKey(KeyCode.R)) held += dt; else { power = held; thrown = true; } }   // 전투처럼 R을 떼는 순간 던진다
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) thrown = true;
                    if (Input.GetMouseButtonDown(0) && (Ui.Mouse() - (Vector2)home).magnitude < BreakDie * .7f) thrown = true;   // 주사위를 눌러도 던진다
                    if (Hud.AutoClick >= 0 && t > Hud.AutoClick) { power = .3f; thrown = true; }   // QA: 자동 던지기
                }
                float on = Mathf.Clamp01((t - .5f) * 4), w = .5f + .5f * Mathf.Sin(t * 5);
                halo.color = A(Pal.Gold, on * (.16f + .12f * w)); cap.color = A(Pal.Ink, on); pip.color = Color.Lerp(Pal.Ivory, Pal.Gold, on * w); btn.pulseAmp = .025f * on;
                yield return null;
            }
            Destroy(halo.gameObject);
            void BtnLock() { btn.pulseAmp = 0; pip.color = A(Pal.Line, .9f); cap.color = A(Pal.Mute, 1); }   // 홈이 꺼지고 글자가 흐려진다
            BtnLock();
            IEnumerator BtnOff() { while (alive && btn.root) { if (thrown) btn.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime); yield return null; } }
            StartCoroutine(BtnOff());
            int left = Rules.BreakRerolls, roll = QaBreakRoll >= 1 && QaBreakRoll <= 3 ? QaBreakRoll : Rules.BreakRoll(S);   // 결과를 먼저 정하고 그 눈으로 굴린다 (전투 주사위처럼 눈은 규칙이 정한다)
            Btn cb = null; SpriteRenderer flash = null; var shades = new SpriteRenderer[3];
            IEnumerator Land()   // 던짐 → 굴림 → 정착 → 불똥 → 나온 카드 떠오름. 다시 굴리기도 이걸 한 번 더 돈다
            {

                // 굴림: 전투 다시 굴리기(Dice3D.Tumble)와 같은 키프레임 — 제자리에서 튀어 올라 튕기며 돌다가 정해진 눈에 선다.
                // 카메라를 향한 면이 1·2·3이 될 때마다 그 카드가 톡 튀며 번쩍인다(룰렛). 마지막에 서는 면이 곧 나온 눈이다
                Ui.Snd("reroll_whoosh"); Ui.Snd("dice_rattle");
                float gr = Random.Range(27f, 33f), e = Random.Range(.38f, .46f), vz = Random.Range(9.5f, 10.5f) + 2.5f * Mathf.Clamp01(power), tFirst;
                float tTot = Flight(0, vz, gr, e, out tFirst), tRot = tTot * .94f;
                Quaternion target = Dice3D.FaceRot(roll, 90 * Random.Range(0, 4) + Random.Range(-4f, 4f)); Vector3 axis = Random.onUnitSphere; float spinA = Random.Range(2.4f, 3.4f) * 360f + Random.Range(0f, 360f);
                float wob = 0, wphi = Random.Range(0f, 6.28f); Vector3 wax = new Vector3(Mathf.Cos(wphi), Mathf.Sin(wphi), 0);
                float hh = 0, vh = vz, tt = 0; int bounces = 0, lastFace = -1;
                while (tt < 1.8f)
                {
                    float dt = Time.deltaTime; tt += dt; vh -= gr * dt; hh += vh * dt;
                    if (hh <= 0)
                    {
                        float vi = -vh; hh = 0;
                        if (vi <= 1.3f) break;
                        vh = vi * e; bounces++; wob += Mathf.Min(vi * .8f, 7f);
                        if (bounces == 1)
                        {   // 첫 착지: 쿵 + 먼지 + 흔들림
                            Ui.Snd("dice_land", Random.Range(.92f, 1.1f)); Ui.Snd("land_thud", 1, .7f); if (Game.I) Game.I.Shake(.05f, .14f);
                            for (int s = -1; s <= 1; s += 2) Gfx.Burst(root.TransformPoint(home + new Vector3(s * .5f, -BreakDie / 2, 0)), A(Pal.Ivory, .6f), 7, 2.4f, .22f, .36f, -.3f, B + 29, false, Gfx.Disc());
                        }
                        else if (bounces <= 2) Ui.Snd("dice_clack", Random.Range(.9f, 1.15f), .6f);
                    }
                    float sk = Mathf.Clamp01(tt / tRot); wob *= Mathf.Exp(-7f * dt);
                    body.localRotation = Quaternion.AngleAxis(wob * Mathf.Sin(tt * 34f), wax) * Quaternion.AngleAxis(spinA * Mathf.Pow(1 - sk, 2f), axis) * target;
                    Pose(hh, 1);
                    int f = FacingFace(body.rotation);
                    if (f != lastFace) { lastFace = f; if (f <= 3) { for (int i = 0; i < 3; i++) cards[i].edge = i == f - 1 ? Pal.Gold : cols[i]; bump[f - 1] = 1; Ui.Snd("turn_tick", .9f + .05f * bounces + .1f * sk, .45f); } }
                    yield return null;
                }
                // 정착: 흔들림이 잦아들고 스냅 펀치 (전투와 같음)
                Pose(0, 1); body.localRotation = target;
                Ui.Snd("die_bounce", 1, .6f);
                StartCoroutine(Tw.Run(.12f, null, k => Pose(0, 1 + .08f * Mathf.Sin(k * Mathf.PI)), g));
                for (float st = 0; st < .22f; st += Time.deltaTime) { wob *= Mathf.Exp(-12f * Time.deltaTime); body.localRotation = Quaternion.AngleAxis(wob * Mathf.Sin(st * 40f), wax) * target; yield return null; }
                body.localRotation = target;
                for (int i = 0; i < 3; i++) cards[i].edge = i == roll - 1 ? Pal.Gold : cols[i]; bump[roll - 1] = 1;
                StartCoroutine(Tw.Run(.45f, null, k => Glow(Mathf.Sin(k * Mathf.PI)), g));   // 나온 면이 금빛으로 한 번 달아오른다
                // 사건 조명(Lighting.Pulse)은 쓰지 않는다: 어둠 덮개 밑의 전투판(조명 받는 재질)까지 밝혀 네모로 비쳤다 (2026-12-23)
                // 불똥: 주사위에서 나온 카드의 번호 칸으로 금빛 줄기가 올라간다
                cb = cards[roll - 1];
                Vector3 from = home + new Vector3(0, BreakDie / 2, 0), to = new Vector3(cb.center.x, BreakCardY - Layout.RewardCardSize.y / 2 + .55f, 0);
                var spark = Gfx.GlowSpr(root, Pal.Gold, 1.3f, B + 46, from);
                var beam = Gfx.Spr(root, Gfx.Pixel(), A(Pal.Gold, .7f), B + 45, from, "beam"); beam.sharedMaterial = Gfx.Additive();
                beam.transform.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                Ui.Snd("strike_whoosh", 1.4f, .4f);
                yield return Tw.Run(.18f, Ease.InQuad, k => { var p = Vector3.Lerp(from, to, k); spark.transform.localPosition = p; beam.transform.localPosition = (from + p) / 2; Fit(beam, Mathf.Max(.01f, (p - from).magnitude), .07f); }, spark);
                Destroy(spark.gameObject); StartCoroutine(Tw.Run(.25f, null, k => beam.color = A(Pal.Gold, .7f * (1 - k)), beam));

                // 나온 카드: 금테 + 뒤 후광으로 떠오르고, 나머지는 어두워지며 가라앉는다
                Ui.Snd("relic_get"); cb.edge = Pal.Gold;
                Gfx.Burst(root.TransformPoint(to), Pal.Gold, 16, 4.5f, .12f, .5f, 1.2f, B + 45, true, Gfx.Pixel());
                flash = Ui.Rect(transform, new Vector2(24, 14), A(Pal.Gold, 0), B + 50, new Vector3(0, 0, Layout.ZOverlay)); flash.sharedMaterial = Gfx.Additive();   // root 밖: 퇴장 뒤에도 남아 다음 화면 위에서 꺼진다
                StartCoroutine(Tw.Run(.3f, Ease.OutQuad, k => flash.color = A(Pal.Gold, .14f * (1 - k)), flash));
                shades = new SpriteRenderer[3];
                for (int i = 0; i < 3; i++) if (i != roll - 1) shades[i] = Ui.Rect(cards[i].root, Layout.RewardCardSize, A(Layout.Dim, 0), B + 40);
                StartCoroutine(Tw.Run(.3f, Ease.OutBack, k => { cb.offPos = new Vector3(0, .3f * k, 0); pop[roll - 1] = 1 + .06f * k; }));
                StartCoroutine(Tw.Run(.25f, Ease.OutCubic, k => { for (int i = 0; i < 3; i++) if (shades[i]) { shades[i].color = A(Layout.Dim, .65f * k); cards[i].offPos = new Vector3(0, -.18f * k, 0); pop[i] = 1 - .05f * k; } }, dim));
                QaBreakLit = true; cb.gemBoost = 1;   // 나온 카드의 보석 빛이 밝아진다
            }
            yield return Land();
            bool entered = false;
            if (left > 0 && (QaBreakRoll < 0 ? Hud.AutoClick < 0 : QaBreakReroll >= 1))   // QA 자동 진행은 다시 굴리지 않고 바로 들어간다
            {   // 고를 차례 (사용자 2026-12-24): 들어가기(Space·Enter·나온 카드 클릭) 또는 다시 굴리기 한 번
                var ask = Gfx.Text(root, "들어가기 [Space] · 다시 굴리기 [R] (1회)", Ds.T24, A(Pal.Ivory, 0), B + 10, new Vector3(0, BreakAskY, 0));
                cap.text = "다시 굴리기 [R]"; thrown = false; held = -1; power = 0; QaBreakAsk = true;
                for (float t = 0; ; t += Time.unscaledDeltaTime)
                {
                    float dt = Time.unscaledDeltaTime, on = Mathf.Clamp01(t * 4), w = .5f + .5f * Mathf.Sin(t * 5); bool ready = t > .25f && !Paused;
                    btn.Tick(ready ? Ui.Mouse() : new Vector2(99, 99), ready, dt);
                    glowA[roll - 1] = .65f + .2f * Mathf.Sin(t * 9); ask.color = A(Pal.Ivory, on); cap.color = A(Pal.Ink, on); pip.color = Color.Lerp(Pal.Ivory, Pal.Gold, on * w); btn.pulseAmp = .025f * on;
                    if (thrown) break;   // 버튼 클릭
                    if (ready)
                    {
                        var m = Ui.Mouse(); bool onCard = Mathf.Abs(m.x - cb.center.x) < Layout.RewardCardSize.x / 2 && Mathf.Abs(m.y - BreakCardY) < Layout.RewardCardSize.y / 2;
                        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetMouseButtonDown(0) && onCard) { entered = true; break; }
                        if (Input.GetKeyDown(KeyCode.R)) held = 0; else if (held >= 0) { if (Input.GetKey(KeyCode.R)) held += dt; else { power = held; thrown = true; break; } }
                        if (QaBreakReroll >= 1 && t > 1.2f) { power = .3f; thrown = true; break; }   // QA: 한 번 다시 굴린다
                    }
                    yield return null;
                }
                QaBreakAsk = false; Destroy(ask.gameObject);
                if (!entered)
                {   // 다시 굴리기: 나온 카드를 내려놓고 같은 런 시드의 다음 눈으로 다시 던진다. 버튼은 잠기고 두 번째 눈이 마지막
                    BtnLock(); glowA[roll - 1] = 0; cb.gemBoost = 0; if (flash) Destroy(flash.gameObject);
                    var sh = (SpriteRenderer[])shades.Clone();
                    StartCoroutine(Tw.Run(.2f, Ease.OutCubic, k => { for (int i = 0; i < 3; i++) { cards[i].offPos = Vector3.Lerp(cards[i].offPos, Vector3.zero, k); pop[i] = Mathf.Lerp(pop[i], 1, k); if (sh[i]) sh[i].color = A(Layout.Dim, .65f * (1 - k)); } }, dim));
                    foreach (var s in sh) if (s) Destroy(s.gameObject, .25f);
                    int r2 = Rules.BreakReroll(S, ref left, roll); roll = QaBreakReroll >= 1 && QaBreakReroll <= 3 ? QaBreakReroll : r2;
                    QaBreakLit = false; yield return Land();
                }
            }
            if (!entered)
                for (float t = 0; t < .55f && !(t > .3f && Tap()); t += Time.deltaTime) { glowA[roll - 1] = Mathf.Min(1, t * 6) * (.65f + .2f * Mathf.Sin(t * 9)); yield return null; }   // 머묾: 클릭·Space로 건너뛴다

            // 퇴장: 나온 카드가 다가오고 나머지는 떨어진다. 금빛 번쩍임과 어둠이 장면 바뀌는 순간을 덮는다
            Ui.Snd("wipe", 1, .6f);
            yield return Tw.Run(.25f, Ease.InQuad, k =>
            {
                title.color = A(Pal.Gold, 1 - k); sub.color = A(Pal.Mute, 1 - k);
                for (int i = 0; i < 3; i++) if (i != roll - 1) cards[i].offPos = new Vector3(0, -.18f - 8 * k, 0);
                pop[roll - 1] = 1.06f + .16f * k; Pose(0, 1 - k); btn.scaleX = 1 - k; cap.color = A(Pal.Mute, 1 - k); flash.color = A(Pal.Gold, .16f * k);
            }, dim);
            alive = false; if (hud) hud.HideRrCaption(false); dim.transform.SetParent(transform, true); Destroy(root.gameObject); active--;   // 어둠은 남겨 다음 화면이 뜨는 사이 전투판이 비치지 않게 한다
            breakDim = dim;   // 다음 화면의 어둠이 다 올라온 뒤에 끈다 (FloorBreak → DropBreakDim). 겹쳐 꺼지면 합친 어둠이 옅어져 전투판 네모가 비쳤다 (2026-12-23)
            StartCoroutine(Tw.Run(.25f, null, k => flash.color = A(Pal.Gold, .16f * (1 - k)), flash)); Destroy(flash.gameObject, .4f);
            done(roll);
        }

        // 쉼터 보물상자: 상자 열기 → 유물 3개(큰 상자 5개) 중 반드시 하나 (건너뛰기 없음, 사용자 2026-12-23). 미믹이면 물리고 끝
        IEnumerator BreakChest(State S)
        {
            var roll = Rules.BreakChestRoll(S);   // 등급·미믹·5개 (사용자 2026-12-23, Core/Chest.cs)
            yield return Chest(roll.big ? "큰 보물상자" : "보물상자", roll);
            if (roll.mimic) yield break;   // 물려서 체력만 깎이고 끝 (ChestView.MimicReveal)
            var offer = roll.items;
            if (offer.Count == 0) { hud.Log("상자가 비어 있다"); yield break; }   // 남은 유물이 없다
            string pick = null;
            yield return PickRelic(offer, false, id => pick = id, roll.big ? "큰 보물상자" : "보물상자", "유물 " + offer.Count + "개 중 하나를 고른다");
            if (pick != null) Rules.PickRelic(S, pick);
        }
    }
}
