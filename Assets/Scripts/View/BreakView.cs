// 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자 카드, 아래에 1·2·3 주사위 하나. 클릭·Space로 한 번 굴리면
// 눈이 도는 동안 카드 테두리가 차례로 켜지고(룰렛), 착지한 눈에서 불똥이 그 카드로 올라가 떠오른 뒤 들어간다. 다시 굴리기 없음. 규칙은 Core/Break.cs, 흐름은 ShopView.FloorBreak.
// Overlays의 partial: active·NewRoot·RelicFace·CardIn·A를 같이 쓴다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public static int QaBreakRoll = -1; public static bool QaBreakLit;   // QA: 1~3이면 그 눈으로 고정 (캡처용)
        static readonly RelicDef[] BreakCards =   // boon_ id라 등급 표시가 없다
        {
            new RelicDef { id = "boon_break_" + Rules.BreakShop, name = "황금마차", desc = "상점 주인에게 산다: 회복 물약 · 네잎클로버 · 유물 3", color = 0xe8c26a },
            new RelicDef { id = "boon_break_" + Rules.BreakSmith, name = "대장장이", desc = "주사위에 눈을 새긴다 (이번 런 한정)", color = 0xff8a3d },
            new RelicDef { id = "boon_break_" + Rules.BreakChest, name = "보물상자", desc = "상자를 열어 유물 3개 중 하나를 고른다", color = 0xf2b33a },
        };
        const float BreakCardY = .75f, BreakDieY = -3.1f, BreakDie = 1.2f;   // 카드 4.3 높이: 부제(3.45) 아래 ~ -1.4, 그 아래 주사위

        public IEnumerator QaBreak(State S) => BreakRoll(S, _ => { });
        static void Fit(SpriteRenderer r, float w, float h) { var b = r.sprite.bounds.size; r.transform.localScale = new Vector3(w / b.x, h / b.y, 1); }
        // 굴린 눈(1~3)을 done으로 돌려준다. 클릭부터 입장까지 약 2.1초: 움츠림 .12 → 굴림 .7 → 튕김 .2 → 불똥 .18 → 머묾 .55(클릭으로 건너뜀) → 퇴장 .25
        IEnumerator BreakRoll(State S, Action<int> done)
        {
            active++; var root = NewRoot("break"); const int B = 100; bool alive = true;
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

            // 주사위: 상아색 면에 숫자 하나 (면은 1·2·3뿐). 바닥 그림자는 높이 h(0~1)만큼 작아지고 옅어진다
            var home = new Vector3(0, BreakDieY, 0); var g = Gfx.Go("die", root, home).transform;
            var shadow = Gfx.Spr(root, Gfx.Disc(), Color.clear, B + 28, home + new Vector3(0, -BreakDie / 2 - .08f, 0), "shadow");
            void Shade(float h, float a = 1) { float w = BreakDie * (1.2f - .4f * h); Fit(shadow, w, w * .2f); shadow.color = new Color(0, 0, 0, (.5f - .25f * h) * a); }
            var halo = Gfx.GlowSpr(root, A(Pal.Gold, 0), 3.4f, B + 29, home);
            var box = Ui.MakeBox(g, new Vector2(BreakDie, BreakDie), Pal.Ivory, Pal.Pip, B + 30, default, true, "face", .05f, false);
            var num = Gfx.TextS(g, "?", Ds.D72, Pal.Pip, B + 34);
            var hint = Gfx.Text(root, "클릭 · Space 주사위 굴리기", Ds.T24, A(Pal.Mute, 0), B + 10, new Vector3(0, BreakDieY - BreakDie / 2 - .36f, 0));
            g.localScale = Vector3.zero;
            IEnumerator DieIn() { yield return Tw.Wait(.3f); Ui.Snd("die_place"); yield return Tw.Scale(g, Vector3.one, .25f, Ease.OutBack); }   // 카드가 깔린 뒤 주사위가 톡 놓인다
            StartCoroutine(DieIn());
            float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - t0;
                if (t > .6f && (Tap() || Hud.AutoClick >= 0 && t > Hud.AutoClick)) break;
                float bob = .5f + .5f * Mathf.Sin(t * 4), on = Mathf.Clamp01((t - .5f) * 4);
                g.localPosition = home + new Vector3(0, .1f * bob, 0); Shade(.25f * bob, g.localScale.x);   // 살짝 떠서 누르게 한다
                halo.color = A(Pal.Gold, on * (.22f + .16f * Mathf.Sin(t * 5))); hint.color = A(Pal.Mute, on * (.7f + .3f * Mathf.Sin(t * 5)));
                yield return null;
            }
            hint.gameObject.SetActive(false); Destroy(halo.gameObject);
            int roll = QaBreakRoll >= 1 && QaBreakRoll <= 3 ? QaBreakRoll : Rules.BreakRoll(S);   // 결과를 먼저 정하고 그쪽으로 굴린다

            // 움츠림: 바닥에 붙은 채 납작해진다
            Ui.Snd("die_pick");
            yield return Tw.Run(.12f, Ease.OutQuad, k => { g.localScale = new Vector3(1 + .16f * k, 1 - .22f * k, 1); g.localPosition = home + new Vector3(0, -.11f * BreakDie * k, 0); Shade(0); }, g);

            // 굴림: 포물선으로 튀어 돌며 떨어진다. 눈이 바뀔 때마다 그 카드 테두리가 켜지고(룰렛), 점점 느려지다 나온 눈에서 멈춘다
            Ui.Snd("dice_rattle"); const int N = 8; int step = 0;
            yield return Tw.Run(.7f, null, k =>
            {
                float h = 4 * k * (1 - k), st = .2f * (1 - Mathf.Min(1, k * 4));   // 카드 아래(-1.4)에 닿지 않게 .8까지
                g.localPosition = home + new Vector3(0, .8f * h, 0); g.localScale = new Vector3(1 - st * .5f, 1 + st, 1); Shade(h);
                g.localEulerAngles = new Vector3(0, 0, Mathf.Round(720 * (1 - Ease.OutCubic(k)) / 15) * 15);   // 15도씩 끊어 돈다 (픽셀 그림이 뭉개지지 않게)
                while (step < N && k >= .9f * Mathf.Pow(step / (N - 1f), 1.5f))
                {
                    int f = ((roll - 1 - (N - 1 - step)) % 3 + 3) % 3;   // 마지막 칸이 나온 눈
                    Gfx.SetText(num, (f + 1).ToString()); for (int i = 0; i < 3; i++) cards[i].edge = i == f ? Pal.Gold : cols[i];
                    bump[f] = 1; Ui.Snd("turn_tick", .9f + .07f * step, .5f); step++;
                }
            }, g);
            g.localEulerAngles = Vector3.zero;

            // 착지: 쿵 + 먼지, 한 번 낮게 튕기고 숫자가 톡 튄다
            Ui.Snd("land_thud"); if (Game.I) Game.I.Shake(.05f, .14f);
            for (int s = -1; s <= 1; s += 2) Gfx.Burst(g.position + new Vector3(s * .5f, -BreakDie / 2, 0), A(Pal.Ivory, .6f), 7, 2.4f, .22f, .36f, -.3f, B + 29, false, Gfx.Disc());
            yield return Tw.Run(.2f, null, k =>
            {
                float h = 4 * k * (1 - k), q = .22f * (1 - Mathf.Min(1, k * 3));
                g.localScale = new Vector3(1 + q, 1 - q, 1); g.localPosition = home + new Vector3(0, .2f * h - q * BreakDie / 2, 0); Shade(.25f * h);
            }, g);
            g.localPosition = home; g.localScale = Vector3.one; Shade(0);
            Ui.Snd("die_bounce", 1, .6f); box.SetEdge(Pal.Gold);
            StartCoroutine(Tw.Squash(g, .1f, .18f)); StartCoroutine(Tw.Punch(num.transform, .4f, .25f));
            Lighting.Pulse(g.position, Pal.Gold, 3f, 1.4f, .45f, .1f, true, .35f, true, B + 18);

            // 불똥: 주사위에서 나온 카드의 번호 칸으로 금빛 줄기가 올라간다
            var cb = cards[roll - 1];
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
            Lighting.Pulse(cb.root.position, Pal.Gold, 4f, 1.2f, .8f, .1f, true, .35f, true, B + 18);
            var flash = Ui.Rect(transform, new Vector2(24, 14), A(Pal.Gold, 0), B + 50, new Vector3(0, 0, Layout.ZOverlay)); flash.sharedMaterial = Gfx.Additive();   // root 밖: 퇴장 뒤에도 남아 다음 화면 위에서 꺼진다
            StartCoroutine(Tw.Run(.3f, Ease.OutQuad, k => flash.color = A(Pal.Gold, .14f * (1 - k)), flash));
            var shades = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++) if (i != roll - 1) shades[i] = Ui.Rect(cards[i].root, Layout.RewardCardSize, A(Layout.Dim, 0), B + 40);
            StartCoroutine(Tw.Run(.3f, Ease.OutBack, k => { cb.offPos = new Vector3(0, .3f * k, 0); pop[roll - 1] = 1 + .06f * k; }));
            StartCoroutine(Tw.Run(.25f, Ease.OutCubic, k => { for (int i = 0; i < 3; i++) if (shades[i]) { shades[i].color = A(Layout.Dim, .65f * k); cards[i].offPos = new Vector3(0, -.18f * k, 0); pop[i] = 1 - .05f * k; } }, dim));
            QaBreakLit = true;
            for (float t = 0; t < .55f && !(t > .3f && Tap()); t += Time.deltaTime) { glowA[roll - 1] = Mathf.Min(1, t * 6) * (.65f + .2f * Mathf.Sin(t * 9)); yield return null; }   // 머묾: 클릭·Space로 건너뛴다

            // 퇴장: 나온 카드가 다가오고 나머지는 떨어진다. 금빛 번쩍임과 어둠이 장면 바뀌는 순간을 덮는다
            Ui.Snd("wipe", 1, .6f);
            yield return Tw.Run(.25f, Ease.InQuad, k =>
            {
                title.color = A(Pal.Gold, 1 - k); sub.color = A(Pal.Mute, 1 - k);
                for (int i = 0; i < 3; i++) if (i != roll - 1) cards[i].offPos = new Vector3(0, -.18f - 8 * k, 0);
                pop[roll - 1] = 1.06f + .16f * k; g.localScale = Vector3.one * (1 - k); Shade(0, 1 - k); flash.color = A(Pal.Gold, .16f * k);
            }, dim);
            alive = false; dim.transform.SetParent(transform, true); Destroy(root.gameObject); active--;   // 어둠은 남겨 다음 화면이 뜨는 사이 전투판이 비치지 않게 한다
            StartCoroutine(Tw.Run(.45f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - Mathf.Clamp01((k * .45f - .2f) / .25f))), dim)); Destroy(dim.gameObject, .6f);   // .2초 버틴 뒤 꺼진다 (다음 화면의 어둠이 올라올 시간)
            StartCoroutine(Tw.Run(.25f, null, k => flash.color = A(Pal.Gold, .16f * (1 - k)), flash)); Destroy(flash.gameObject, .4f);
            done(roll);
        }

        // 쉼터 보물상자: 상자 열기 → 유물 3개 중 하나 또는 그냥 닫기
        static readonly RelicDef BreakSkip = new RelicDef { id = "boon_skip", name = "그냥 닫는다", desc = "아무것도 가져가지 않는다", color = 0x8a8494 };
        IEnumerator BreakChest(State S)
        {
            var offer = Rules.BreakChestOffer(S);
            yield return Chest("보물상자", false);
            if (offer.Count == 0) { hud.Log("상자가 비어 있다"); yield break; }   // 남은 유물이 없다
            string pick = null; offer.Add(BreakSkip);
            yield return PickRelic(offer, false, id => pick = id, "보물상자", "유물 하나를 고른다");
            if (pick != null && pick != BreakSkip.id) Rules.PickRelic(S, pick);
        }
    }
}
