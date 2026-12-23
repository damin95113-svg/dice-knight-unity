// 보물상자 연출 (사용자 2026-12-22): 상자가 떨어지고 → 클릭하면 덜컹거리다 → 뚜껑이 열리며 빛. 유물 3택 1은 이어서 PickRelic (흐름은 Game.OpenChest).
// Overlays의 partial: active·NewRoot·A를 같이 쓴다. 상자 그림은 코드로 찍은 픽셀 (1텍셀 = 화면 3텍셀).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        static readonly Dictionary<string, Sprite> chestArt = new Dictionary<string, Sprite>();
        // part: "body" 몸통 32x15, "lid" 닫힌 뚜껑 32x11, "open" 젖힌 뚜껑 안쪽 32x12, "gold" 금화 24x5. 피벗은 아래 가운데
        static Sprite ChestArt(string part, bool boss)
        {
            string key = part + boss; if (chestArt.TryGetValue(key, out var s)) return s;
            int w = part == "gold" ? 24 : 32, h = part == "body" ? 15 : part == "lid" ? 11 : part == "open" ? 12 : 5; var px = new Color32[w * h];
            Color wood = Gfx.Hex(boss ? 0x8a3fd0u : 0xb0642eu), hi = Pal.Light(wood), lo = Pal.Dark(wood), gold = Pal.Gold, goldHi = Pal.Ivory, goldLo = Pal.Dark(gold), line = Pal.Pip;
            void F(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * w + x] = c; }
            void Cut(int x, int y) { px[y * w + x] = Color.clear; px[y * w + w - 1 - x] = Color.clear; }
            void Strap(int y0, int y1) { foreach (int x in new[] { 4, 24 }) { F(x, y0, x + 3, y1, gold); F(x + 3, y0, x + 3, y1, goldLo); } }
            if (part == "gold")
            {
                F(3, 0, 20, 2, goldLo); F(4, 1, 19, 3, gold); F(8, 3, 14, 4, gold); foreach (int x in new[] { 5, 9, 12, 17 }) F(x, 3, x + 1, 3, goldHi);
            }
            else
            {
                F(0, 0, w - 1, h - 1, line); F(1, 1, w - 2, h - 2, part == "open" ? Color.Lerp(lo, line, .5f) : wood);
                if (part == "body")
                {
                    F(1, 1, 30, 2, lo); F(1, 7, 30, 7, lo); Strap(1, 11); F(1, 12, 30, 13, gold); F(1, 12, 30, 12, goldLo);
                    F(12, 5, 19, 13, line); F(13, 6, 18, 13, gold); F(13, 12, 18, 13, goldHi); F(15, 8, 16, 10, line);   // 자물쇠
                    Cut(0, 0);
                }
                else
                {
                    if (part == "lid") { F(1, 8, 30, 9, hi); F(1, 1, 30, 2, lo); F(1, 5, 30, 5, lo); Strap(1, 9); }
                    else { F(1, h - 2, 30, h - 2, gold); F(1, 1, 1, h - 2, gold); F(30, 1, 30, h - 2, gold); }
                    Cut(0, h - 1); Cut(1, h - 1); Cut(0, h - 2); F(1, h - 2, 1, h - 2, line); F(30, h - 2, 30, h - 2, line);   // 둥근 모서리
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            tex.SetPixels32(px); tex.Apply();
            return chestArt[key] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, 0), Gfx.PxPPU, 0, SpriteMeshType.FullRect);
        }

        public IEnumerator Chest(string title, bool boss)
        {
            active++; var root = NewRoot("chest"); const int B = 100; const float T = Gfx.Texel;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            Gfx.TextS(root, title, Ds.D72, Pal.Gold, B + 10, new Vector3(0, Layout.RewardTitleY + .52f, 0));
            var hint = Gfx.Text(root, "클릭 · Space 상자 열기", Ds.T24, A(Pal.Mute, 0), B + 10, new Vector3(0, -2.6f, 0));
            var home = new Vector3(0, -1.5f, 0); var g = Gfx.Go("box", root, home).transform; g.localScale = Vector3.one * 3;
            var glow = Gfx.GlowSpr(g, boss ? Pal.Violet : Pal.Gold, 1.9f, B + 11, new Vector3(0, 13 * T, 0));
            Gfx.Spr(g, ChestArt("body", boss), Color.white, B + 14, default, "body");
            var lid = Gfx.Spr(g, ChestArt("lid", boss), Color.white, B + 15, new Vector3(0, 14 * T, 0), "lid");
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k), dim));
            StartCoroutine(ChestThud());
            yield return Tw.Run(.55f, Ease.OutBounce, k => g.localPosition = home + new Vector3(0, 8 * (1 - k), 0), g);
            hint.color = Pal.Mute; float t0 = Time.unscaledTime;
            while (true)
            {
                float t = Time.unscaledTime - t0;
                if (!Paused && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) || Hud.AutoClick >= 0 && t > Hud.AutoClick) break;
                float w = t % 1.4f; g.localEulerAngles = new Vector3(0, 0, w > 1.1f ? Mathf.Sin((w - 1.1f) * 60) * 2.5f : 0);   // 가끔 들썩여 누르게 한다
                yield return null;
            }
            g.localEulerAngles = Vector3.zero; hint.gameObject.SetActive(false); Ui.Snd("dice_rattle");
            yield return Tw.Shake(g, .12f, .35f, 14);
            // 열림: 뚜껑을 젖힌 그림으로 바꾸고 금화·빛·파편
            Ui.Snd("char_unlock"); if (Game.I) Game.I.Shake(.05f, .15f);
            lid.sprite = ChestArt("open", boss); lid.sortingOrder = B + 12; Gfx.Spr(g, ChestArt("gold", boss), Color.white, B + 13, new Vector3(0, 13 * T, 0), "gold");
            Gfx.Burst(g.position + new Vector3(0, 1.4f, 0), Pal.Gold, 26, 7, .2f, .9f, .8f, B + 30);
            var flash = Ui.Rect(root, new Vector2(20, 12), A(Pal.Ivory, .7f), B + 40);
            StartCoroutine(Tw.Run(.3f, Ease.OutQuad, k => flash.color = A(Pal.Ivory, .7f * (1 - k)), flash));
            StartCoroutine(Tw.Run(.5f, Ease.OutCubic, k => glow.transform.localScale = Vector3.one * Mathf.Lerp(1.9f, 3.2f, k), glow));
            yield return Tw.Squash(g, .12f, .3f); yield return Tw.Wait(.4f);
            yield return Tw.Run(.2f, Ease.InCubic, k => { g.localScale = Vector3.one * (3 * (1 - k)); dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)); }, g);
            Destroy(root.gameObject); active--;
        }
        IEnumerator ChestThud() { yield return Tw.Wait(.2f); Ui.Snd("land_thud"); if (Game.I) Game.I.Shake(.04f, .12f); }
    }
}
