// 보물상자 연출 (사용자 2026-12-22·23): 닫힌 상자가 떨어지고(색 = 등급) → 눌러야 열린다 → 뚜껑이 열리며 빛. 유물 고르기는 이어서 PickRelic (흐름은 Game.OpenChest·BreakChest).
// 등급 색: 일반 = 나무·쇠, 희귀 = 파란 쇠·빛, 전설 = 금빛 (열 때 흔들림 3번 + 틈새 금빛 + 빛 터짐, 약 1.8배 길게). 5개 상자 = 더 넓은 상자. 미믹 = 일반 상자와 똑같이 생겼다가 이빨을 드러낸다 → 쇠조각 15를 내주거나 체력 5를 잃는다 (고른다, 사용자 2026-12-24).
// Overlays의 partial: active·NewRoot·A를 같이 쓴다. 상자 그림은 코드로 찍은 픽셀 (1텍셀 = 화면 3텍셀).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        static readonly Dictionary<string, Sprite> chestArt = new Dictionary<string, Sprite>();
        static Color ChestMetal(int grade) => grade == 2 ? Pal.Gold : grade == 1 ? Gfx.Hex(0x4f8fe8u) : Gfx.Hex(0x9a8f86u);
        static Color ChestGlow(int grade) => grade == 2 ? Pal.Gold : grade == 1 ? Pal.Blue : Gfx.Hex(0xc9a36au);
        // part: "body" 몸통 w x15, "lid" 닫힌 뚜껑 w x11, "open" 젖힌 뚜껑 안쪽 w x12, "gold" 금화 (w-8) x5, "bite" 미믹의 벌린 뚜껑(이빨) w x12. w = 32 (5개 상자 44). 피벗은 아래 가운데
        static Color32[] ChestPx(string part, int grade, bool big, out int w, out int h)
        {
            w = (big ? 44 : 32) - (part == "gold" ? 8 : 0); h = part == "body" ? 15 : part == "gold" ? 5 : part == "lid" ? 11 : 12; int W = w, H = h; var px = new Color32[w * h];
            Color wood = Gfx.Hex(grade == 2 ? 0x7a3a1eu : 0xb0642eu), hi = Pal.Light(wood), lo = Pal.Dark(wood), gold = ChestMetal(grade), goldHi = grade == 0 ? Pal.Light(gold) : Pal.Ivory, goldLo = Pal.Dark(gold), line = Pal.Pip;
            void F(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * W + x] = c; }
            void Cut(int x, int y) { px[y * W + x] = Color.clear; px[y * W + W - 1 - x] = Color.clear; }
            void Strap(int y0, int y1) { foreach (int x in big ? new[] { 4, 20, W - 8 } : new[] { 4, W - 8 }) { F(x, y0, x + 3, y1, gold); F(x + 3, y0, x + 3, y1, goldLo); } }
            int mid = W / 2;
            if (part == "gold")
            {
                var coin = Pal.Gold; F(3, 0, W - 4, 2, Pal.Dark(coin)); F(4, 1, W - 5, 3, coin); F(mid - 4, 3, mid + 2, 4, coin); for (int x = 5; x < W - 6; x += 4) F(x, 3, x + 1, 3, Pal.Ivory);
            }
            else
            {
                F(0, 0, W - 1, H - 1, line); F(1, 1, W - 2, H - 2, part == "open" || part == "bite" ? Color.Lerp(lo, line, part == "bite" ? .8f : .5f) : wood);
                if (part == "body")
                {
                    F(1, 1, W - 2, 2, lo); F(1, 7, W - 2, 7, lo); Strap(1, 11); F(1, 12, W - 2, 13, gold); F(1, 12, W - 2, 12, goldLo);
                    F(mid - 4, 5, mid + 3, 13, line); F(mid - 3, 6, mid + 2, 13, gold); F(mid - 3, 12, mid + 2, 13, goldHi); F(mid - 1, 8, mid, 10, line);   // 자물쇠
                    Cut(0, 0);
                }
                else
                {
                    if (part == "lid") { F(1, 8, W - 2, 9, hi); F(1, 1, W - 2, 2, lo); F(1, 5, W - 2, 5, lo); Strap(1, 9); }
                    else { F(1, H - 2, W - 2, H - 2, gold); F(1, 1, 1, H - 2, gold); F(W - 2, 1, W - 2, H - 2, gold); }
                    if (part == "bite")
                    {
                        for (int x = 2; x < W - 2; x += 3) { F(x, 1, x + 1, 3, Pal.Ivory); F(x, H - 4, x + 1, H - 3, Pal.Ivory); }   // 위·아래 이빨
                        F(mid - 7, 6, mid - 5, 7, Pal.Red); F(mid + 4, 6, mid + 6, 7, Pal.Red); F(mid - 3, 1, mid + 2, 2, Gfx.Hex(0xd04a6au));   // 눈·혀
                    }
                    Cut(0, H - 1); Cut(1, H - 1); Cut(0, H - 2); F(1, H - 2, 1, H - 2, line); F(W - 2, H - 2, W - 2, H - 2, line);   // 둥근 모서리
                }
            }
            return px;
        }
        static Sprite ChestArt(string part, int grade, bool big = false)
        {
            string key = part + grade + big; if (chestArt.TryGetValue(key, out var s)) return s;
            var px = ChestPx(part, grade, big, out int w, out int h); return chestArt[key] = MakeSpr(px, w, h);
        }
        static Sprite MakeSpr(Color32[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, 0), Gfx.PxPPU, 0, SpriteMeshType.FullRect);
        }
        static bool ChestKey() => Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        public IEnumerator Chest(string title, ChestRoll roll)
        {
            active++; var root = NewRoot("chest"); const int B = 100; const float T = Gfx.Texel;
            int grade = roll.mimic ? 0 : roll.grade; bool big = roll.big, leg = grade == 2; Color gc = ChestGlow(grade);
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var titleT = Gfx.TextS(root, title, Ds.D72, Pal.Gold, B + 10, new Vector3(0, Layout.RewardTitleY + .52f, 0));
            var hint = Gfx.Text(root, "클릭 · Space 상자 열기", Ds.T24, A(Pal.Mute, 0), B + 10, new Vector3(0, -2.6f, 0));
            var home = new Vector3(0, -1.5f, 0); var g = Gfx.Go("box", root, home).transform; g.localScale = Vector3.one * 3;
            var glow = Gfx.GlowSpr(g, gc, big ? 2.4f : 1.9f, B + 11, new Vector3(0, 13 * T, 0));
            if (leg) glow.transform.localScale = Vector3.one * 1.25f;   // 전설: 닫혀 있어도 금빛이 더 크게
            Gfx.Spr(g, ChestArt("body", grade, big), Color.white, B + 14, default, "body");
            var lid = Gfx.Spr(g, ChestArt("lid", grade, big), Color.white, B + 15, new Vector3(0, 14 * T, 0), "lid");
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k), dim));
            StartCoroutine(ChestThud());
            yield return Tw.Run(.55f, Ease.OutBounce, k => g.localPosition = home + new Vector3(0, 8 * (1 - k), 0), g);
            hint.color = Pal.Mute; float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - t0;
                if (!Paused && ChestKey() || Hud.AutoClick >= 0 && t > Hud.AutoClick) break;
                float w = t % 1.4f; g.localEulerAngles = new Vector3(0, 0, w > 1.1f ? Mathf.Sin((w - 1.1f) * 60) * 2.5f : 0);   // 가끔 들썩여 누르게 한다
                if (grade > 0) glow.color = A(gc, .75f + .25f * Mathf.Sin(t * 3));   // 희귀·전설: 빛이 숨 쉰다
                yield return null;
            }
            g.localEulerAngles = Vector3.zero; hint.gameObject.SetActive(false); Ui.Snd("dice_rattle");
            if (roll.mimic) { yield return MimicReveal(root, g, lid, dim, titleT, B); yield break; }
            if (leg) yield return LegendBuild(g, glow, big, B);
            else yield return Tw.Shake(g, .12f, .35f, 14);
            // 열림: 뚜껑을 젖힌 그림으로 바꾸고 금화·빛·파편
            Ui.Snd("char_unlock"); if (Game.I) Game.I.Shake(leg ? .09f : .05f, leg ? .3f : .15f);
            lid.sprite = ChestArt("open", grade, big); lid.sortingOrder = B + 12; Gfx.Spr(g, ChestArt("gold", grade, big), Color.white, B + 13, new Vector3(0, 13 * T, 0), "gold");
            Gfx.Burst(g.position + new Vector3(0, 1.4f, 0), gc, leg ? 48 : 26, leg ? 10 : 7, .2f, .9f, .8f, B + 30);
            if (leg) Gfx.Burst(g.position + new Vector3(0, 1.4f, 0), Pal.Ivory, 30, 5, .14f, 1.3f, -.2f, B + 31);
            Color fc = leg ? Pal.Gold : Pal.Ivory; var flash = Ui.Rect(root, new Vector2(20, 12), A(fc, .7f), B + 40);
            StartCoroutine(Tw.Run(leg ? .7f : .3f, Ease.OutQuad, k => flash.color = A(fc, .7f * (1 - k)), flash));
            float g0 = glow.transform.localScale.x, g1 = leg ? 4.6f : 3.2f;
            StartCoroutine(Tw.Run(leg ? .9f : .5f, Ease.OutCubic, k => glow.transform.localScale = Vector3.one * Mathf.Lerp(g0, g1, k), glow));
            yield return Tw.Squash(g, .12f, .3f); yield return Tw.Wait(leg ? .8f : .4f);
            yield return Tw.Run(.2f, Ease.InCubic, k => { g.localScale = Vector3.one * (3 * (1 - k)); dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)); }, g);
            Destroy(root.gameObject); active--;
        }

        // 전설: 덜컹 3번 (점점 세게) + 뚜껑 틈새로 금빛이 샌다. 반쯤 지나면 클릭으로 바로 연다
        IEnumerator LegendBuild(Transform g, SpriteRenderer glow, bool big, int B)
        {
            const float T = Gfx.Texel, Dur = 1.5f; var home = g.localPosition; int beat0 = -1;
            var seam = Gfx.GlowSpr(g, Pal.Gold, 1f, B + 16, new Vector3(0, 14 * T, 0)); seam.color = A(Pal.Gold, 0);
            float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - t0; if (t >= Dur || t > Dur * .5f && !Paused && ChestKey()) break;
                int beat = Mathf.Min(2, (int)(t / .5f)); float bt = t - beat * .5f, amp = (.06f + .04f * beat) * (bt < .3f ? 1 - bt / .3f : 0);
                if (beat != beat0) { beat0 = beat; Ui.Snd("dice_rattle"); }
                g.localPosition = home + new Vector3(Mathf.Sin(bt * 70) * amp, Mathf.Abs(Mathf.Sin(bt * 35)) * amp * .6f, 0);
                float k = t / Dur; seam.transform.localScale = new Vector3((big ? 1.5f : 1.1f) * (.4f + .6f * k), .18f + .1f * k, 1); seam.color = A(Pal.Gold, .25f + .75f * k);
                glow.color = A(Pal.Gold, .7f + .3f * k);
                yield return null;
            }
            g.localPosition = home; Destroy(seam.gameObject);
        }

        // 미믹: 뚜껑이 이빨 난 입으로 벌어진다 → 양옆 카드 두 장 [1] 쇠조각 MimicScrap 내주기 / [2] 체력 MimicDmg 잃기 (쇠조각이 모자라면 1번은 잠김) → 고른 대로 빼앗고 닫는다
        public static bool QaMimicAsk;   // QA: 고를 카드가 떴다
        IEnumerator MimicReveal(Transform root, Transform g, SpriteRenderer lid, SpriteRenderer dim, TextMesh titleT, int B)
        {
            var S = Game.I.S; QaMimicAsk = false;
            yield return Tw.Shake(g, .1f, .25f, 14);
            Ui.Snd("land_thud"); lid.sprite = ChestArt("bite", 0); if (Game.I) Game.I.Shake(.1f, .3f);
            var flash = Ui.Rect(root, new Vector2(20, 12), A(Pal.Red, .55f), B + 40);
            StartCoroutine(Tw.Run(.45f, Ease.OutQuad, k => flash.color = A(Pal.Red, .55f * (1 - k)), flash));
            titleT.text = "미믹이다!"; titleT.color = Pal.Red;
            var sub = Gfx.Text(root, "무엇을 내줄까?   (1~2 키)", Ds.T24, Pal.Mute, B + 10, new Vector3(0, Layout.RewardTitleY - .08f, 0));
            var home = g.localPosition;
            yield return Tw.Run(.25f, Ease.OutBack, k => { g.localScale = Vector3.one * Mathf.Lerp(3, 3.4f, k); g.localPosition = home + new Vector3(0, .3f * k, 0); }, g);
            // 카드: 보상 고르기(PickRelic)의 휴식 카드 틀. 가운데 칸은 미믹 자리
            bool canPay = Rules.MimicCanPay(S); int bite = Rules.MimicBiteAmt(S), pick = -1; bool live = false;
            var cards = new Btn[2];
            for (int i = 0; i < 2; i++)
            {
                bool pay = i == 0; int ii = i; Color col = pay ? Pal.Gold : Pal.Red;
                var b = cards[i] = new Btn(root, new Vector2((i * 2 - 1) * Layout.RewardPitch, .01f), Layout.RewardCardSize, Pal.Panel, col, B + 20, "card");
                b.hoverLift = .12f; b.hoverScale = 1.05f; b.enabled = () => live && (!pay || canPay); b.click = () => { if (pick < 0) pick = ii; };
                var ig = RelicFace(b, null, col, col, null, "[" + (i + 1) + "]", Pal.Mute, B);
                Ui.LetterTile(ig, .9f, col, pay ? "쇠" : "피", B + 24);
                b.Label(pay ? "쇠조각을 내준다" : "물린다", Ds.T24, Pal.Ink, new Vector3(0, CardNameY, 0));
                string d = pay ? (canPay ? "쇠조각 -" + Rules.MimicScrap + "\n" + S.scrap + " → " + (S.scrap - Rules.MimicScrap) : "쇠조각 부족\n" + S.scrap + " / " + Rules.MimicScrap)
                               : bite > 0 ? "체력 -" + bite + "\n" + S.hp + " → " + (S.hp - bite) : "간신히 버틴다\n체력 " + S.hp;
                Gfx.Text(b.root, d, Ds.T24, pay && !canPay ? Pal.Mute : col, B + 24, new Vector3(0, CardDescTop, 0), TextAnchor.UpperCenter).lineSpacing = Ui.DescSpacing;
                b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
            }
            float t0 = Time.unscaledTime;
            while (pick < 0)
            {
                float t = Time.unscaledTime - t0; if (!live && t > .66f) { live = true; QaMimicAsk = true; }
                if (Hud.AutoClick >= 0 && t >= Mathf.Max(.8f, Hud.AutoClick)) pick = canPay ? 0 : 1;   // QA: 낼 수 있으면 쇠조각
                var m = Ui.Mouse(); foreach (var b in cards) b.Tick(m, true, Time.unscaledDeltaTime);
                if (live && !Paused)
                {
                    if (canPay && (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))) pick = 0;
                    else if (!canPay && (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))) { cards[0].Deny(); Ui.Snd("ui_deny"); }
                    if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) pick = 1;
                }
                g.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 9) * 2);   // 입을 벌린 채 들썩인다
                yield return null;
            }
            live = false; g.localEulerAngles = Vector3.zero; sub.gameObject.SetActive(false);
            bool paid = pick == 0 && Rules.MimicPay(S); int dmg = paid ? 0 : Rules.MimicBite(S);
            var other = cards[1 - pick]; StartCoroutine(Tw.Run(.2f, Ease.InCubic, k => other.offPos = new Vector3(0, -9 * k, 0)));
            var cb = cards[pick]; cb.enabled = null; cb.forceHot = true; cb.hoverScale = 1.12f;   // 고른 카드는 잠김 막(mask) 없이
            // 미믹이 고른 쪽으로 덤벼 문다
            Ui.Snd(paid ? "scrap_tally" : "land_thud"); if (Game.I) Game.I.Shake(paid ? .05f : .1f, .25f);
            var fx = Ui.Rect(root, new Vector2(20, 12), A(paid ? Pal.Gold : Pal.Red, .45f), B + 40);
            StartCoroutine(Tw.Run(.4f, Ease.OutQuad, k => fx.color = A(fx.color, .45f * (1 - k)), fx));
            string res = paid ? "쇠조각 -" + Rules.MimicScrap : dmg > 0 ? "체력 -" + dmg : "간신히 버텼다";
            var resT = Gfx.TextS(root, res, Ds.D72, paid ? Pal.Gold : dmg > 0 ? Pal.Red : Pal.Mute, B + 41, new Vector3(0, -3.1f, 0));
            hud.Sync(S); hud.Log(paid ? "미믹에게 쇠조각 " + Rules.MimicScrap + "개를 내줬다" : dmg > 0 ? "미믹에게 물렸다 — 체력 -" + dmg : "미믹이 물었지만 버텼다");
            Vector3 gh = g.localPosition, at = new Vector3(cb.center.x * .35f, gh.y, 0);
            float tt = Time.unscaledTime;
            while (Time.unscaledTime - tt < .9f)
            {
                float k = (Time.unscaledTime - tt) / .9f; g.localPosition = Vector3.Lerp(gh, at, Mathf.Sin(Mathf.Min(1, k * 2) * Mathf.PI));
                foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime); yield return null;
            }
            g.localPosition = gh; yield return Tw.Wait(.3f);
            yield return Tw.Run(.25f, Ease.InCubic, k =>
            {
                g.localScale = Vector3.one * (3.4f * (1 - k)); dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)); titleT.color = A(Pal.Red, 1 - k); resT.color = A(resT.color, 1 - k);
                cb.offPos = new Vector3(0, -9 * k, 0); foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime);
            }, g);
            Destroy(root.gameObject); active--;
        }
        public IEnumerator QaChest(State S) => BreakChest(S);   // QA CHEST_*
        IEnumerator ChestThud() { yield return Tw.Wait(.2f); Ui.Snd("land_thud"); if (Game.I) Game.I.Shake(.04f, .12f); }
    }
}
