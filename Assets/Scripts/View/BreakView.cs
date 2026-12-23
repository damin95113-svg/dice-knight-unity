// 쉼터 주사위 (사용자 2026-12-23): 위에 1 황금마차 · 2 대장장이 · 3 보물상자 카드, 아래에 1·2·3 주사위 하나. 클릭·Space로 한 번 굴리면
// 굴러 떨어져 눈이 나오고, 그 카드가 떠오른 뒤 들어간다. 다시 굴리기 없음. 규칙은 Core/Break.cs, 흐름은 ShopView.FloorBreak.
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
        // 굴린 눈(1~3)을 done으로 돌려준다
        IEnumerator BreakRoll(State S, Action<int> done)
        {
            active++; var root = NewRoot("break"); const int B = 100; bool alive = true;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            Gfx.TextS(root, "쉼터", Ds.D72, Pal.Gold, B + 10, new Vector3(0, 4.05f, 0));
            Gfx.Text(root, "주사위를 굴려 나온 곳으로 간다", Ds.T24, Pal.Mute, B + 10, new Vector3(0, 3.45f, 0));
            var cards = new Btn[3];
            for (int i = 0; i < 3; i++)
            {
                var rd = BreakCards[i]; Color col = Gfx.Hex(rd.color);
                var b = cards[i] = new Btn(root, new Vector2((i - 1) * Layout.RewardPitch, BreakCardY), Layout.RewardCardSize, Pal.Panel, col, B + 20, "card");
                b.enabled = () => false; RelicFace(b, rd, col, col, null, (i + 1).ToString(), Pal.Gold, B);
                b.offPos = new Vector3(0, -8, 0); b.scaleX = 0; StartCoroutine(CardIn(b, i));
            }
            IEnumerator TickCards() { while (alive) { foreach (var b in cards) b.Tick(new Vector2(99, 99), true, Time.unscaledDeltaTime); yield return null; } }
            StartCoroutine(TickCards());
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k), dim));

            // 주사위: 상아색 면에 숫자 하나 (면은 1·2·3뿐)
            var home = new Vector3(0, BreakDieY, 0); var g = Gfx.Go("die", root, home).transform;
            Ui.MakeBox(g, new Vector2(BreakDie, BreakDie), Pal.Ivory, Pal.Pip, B + 30, default, true, "face", .05f, false);
            var num = Gfx.TextS(g, "?", Ds.D72, Pal.Pip, B + 34);
            var hint = Gfx.Text(root, "클릭 · Space 주사위 굴리기", Ds.T24, Pal.Mute, B + 10, new Vector3(0, BreakDieY - BreakDie / 2 - .36f, 0));
            float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - t0;
                if (t > .6f && (!Paused && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) || Hud.AutoClick >= 0 && t > Hud.AutoClick)) break;
                g.localPosition = home + new Vector3(0, .06f * Mathf.Sin(t * 4), 0);   // 살짝 떠서 누르게 한다
                yield return null;
            }
            hint.gameObject.SetActive(false);
            int roll = QaBreakRoll >= 1 && QaBreakRoll <= 3 ? QaBreakRoll : Rules.BreakRoll(S);   // 결과를 먼저 정하고 그쪽으로 굴린다

            // 굴림: 위로 튀었다가 돌며 떨어진다. 눈은 도는 동안 1·2·3을 번갈아
            Ui.Snd("dice_rattle"); int shown = 0; float swap = 0;
            yield return Tw.Run(.85f, null, k =>
            {
                float h = Mathf.Sin(Mathf.PI * Mathf.Min(1, k * 1.15f)) * .8f;   // 카드 아래(-1.4)에 닿지 않게
                g.localPosition = home + new Vector3(0, h, 0); g.localEulerAngles = new Vector3(0, 0, 720 * (1 - Ease.OutCubic(k)));
                swap -= Time.unscaledDeltaTime; if (swap <= 0) { swap = .07f; shown = shown % 3 + 1; Gfx.SetText(num, shown.ToString()); }
            }, g);
            g.localPosition = home; g.localEulerAngles = Vector3.zero; Gfx.SetText(num, roll.ToString());
            Ui.Snd("land_thud"); if (Game.I) Game.I.Shake(.04f, .12f);
            yield return Tw.Squash(g, .14f, .25f);

            // 나온 카드: 금빛으로 떠오르고 나머지는 내려간다
            var cb = cards[roll - 1]; Ui.Snd("relic_get");
            Gfx.GlowSpr(cb.root, Gfx.Hex(BreakCards[roll - 1].color), 3.4f, B + 19);
            for (int i = 0; i < 3; i++) if (i != roll - 1) { var sh = Ui.Rect(cards[i].root, Layout.RewardCardSize, A(Layout.Dim, 0), B + 40); StartCoroutine(Tw.Run(.25f, null, k => sh.color = A(Layout.Dim, .65f * k), sh)); }   // 나머지는 제자리에서 어두워진다
            StartCoroutine(Tw.Run(.2f, Ease.OutBack, k => cb.offPos = new Vector3(0, .25f * k, 0)));
            cb.edge = Pal.Gold; QaBreakLit = true;
            yield return Tw.Wait(.8f);
            alive = false;
            yield return Tw.Run(.2f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)), dim);
            Destroy(root.gameObject); active--; done(roll);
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
