// 보스 앞 쉼터 (사용자 2026-12-25 "b안"): 막의 5층 뒤 쉼터는 주사위를 굴리지 않고 카드 두 장 중 하나를 고른다.
// [1] 휴식 = 최대 체력의 RestAmt 회복 · [2] 대장장이 = 눈 새기기. 막마다 회복할 기회가 이 한 번이라 "고치냐 키우냐"를 고르게 한다.
// 카드 틀은 미믹 선택(ChestView.MimicReveal)과 같다. 흐름: ShopView.FloorBreak → 여기 → 고른 곳.
using System;
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        public static bool QaRestAsk;   // QA: 고를 카드가 떴다
        // done(true) = 휴식, done(false) = 대장장이
        IEnumerator RestChoice(State S, Action<bool> done)
        {
            active++; QaRestAsk = false; var root = NewRoot("restpick"); const int B = 100; bool live = false; int pick = -1;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var title = Gfx.TextS(root, "보스 앞 쉼터", Ds.D72, Pal.Gold, B + 10, new Vector3(0, 4.05f, 0));
            var sub = Gfx.Text(root, "쉬어서 회복하거나, 대장간에서 강화한다   (1~2 키)", Ds.T24, Pal.Mute, B + 10, new Vector3(0, 3.45f, 0));
            int amt = Rules.RestAmt(S); var cards = new Btn[2];
            for (int i = 0; i < 2; i++)
            {
                bool rest = i == 0; int ii = i; var rd = BreakCards[1]; Color col = rest ? Pal.Green : Gfx.Hex(rd.color);
                var b = cards[i] = new Btn(root, new Vector2((i * 2 - 1) * Layout.RewardPitch * .5f, BreakCardY), Layout.RewardCardSize, Pal.Panel, col, B + 20, "card");
                b.hoverLift = .12f; b.hoverScale = 1.05f; b.enabled = () => live; b.click = () => { if (pick < 0) pick = ii; };
                if (rest)
                {
                    var ig = RelicFace(b, null, col, col, null, "[1]", Pal.Mute, B);
                    Ui.LetterTile(ig, .9f, col, "", B + 24); Ui.Rect(ig, new Vector2(.5f, .14f), Pal.Pip, B + 26); Ui.Rect(ig, new Vector2(.14f, .5f), Pal.Pip, B + 26);
                    b.Label("휴식", Ds.T24, Pal.Ink, new Vector3(0, CardNameY, 0));
                    Gfx.Text(b.root, "체력 " + amt + " 회복\n" + S.hp + " → " + Mathf.Min(S.max, S.hp + amt), Ds.T24, col, B + 24, new Vector3(0, CardDescTop, 0), TextAnchor.UpperCenter).lineSpacing = Ui.DescSpacing;
                }
                else RelicFace(b, rd, col, col, null, "[2]", Pal.Mute, B);
                b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
            }
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k)));
            float t0 = Time.unscaledTime;
            while (pick < 0)
            {
                float t = Time.unscaledTime - t0; if (!live && t > .66f) { live = true; QaRestAsk = true; }
                if (Hud.AutoClick >= 0 && t >= Mathf.Max(.8f, Hud.AutoClick)) pick = S.hp < S.max * .6f ? 0 : 1;   // QA 자동 진행: 체력 60% 밑이면 휴식
                var m = Ui.Mouse(); foreach (var b in cards) b.Tick(m, true, Time.unscaledDeltaTime);
                if (live && !Paused)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) pick = 0;
                    if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) pick = 1;
                }
                yield return null;
            }
            live = false; QaRestAsk = false; bool chose = pick == 0;
            var cb = cards[pick]; cb.enabled = null; cb.forceHot = true; cb.hoverScale = 1.12f;
            if (chose) { Rules.Rest(S); hud.Sync(S); hud.Log("쉼터에서 쉬었다 — 체력 +" + amt); Ui.Snd("heal"); }
            Ui.Snd("wipe", 1, .6f);
            yield return Tw.Run(.25f, Ease.InQuad, k =>
            {
                title.color = A(Pal.Gold, 1 - k); sub.color = A(Pal.Mute, 1 - k);
                cards[1 - pick].offPos = new Vector3(0, -8 * k, 0); foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime);
            }, dim);
            dim.transform.SetParent(transform, true); Destroy(root.gameObject); active--;
            breakDim = dim;   // 대장간이 뜨는 사이 전투판이 비치지 않게 (FloorBreak → DropBreakDim)
            done(chose);
        }
    }
}
