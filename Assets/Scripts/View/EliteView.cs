// 엘리트 격파 대화창 (사용자 2026-12-21): 각 막 3층을 다 치운 뒤(타일이 다 내려간 다음) 엘리트가 한마디 하고, 보물상자(ChestView)로 넘어간다.
// Overlays의 partial: active·NewRoot·A를 같이 쓴다. 규칙은 Rules.EliteOf, 흐름은 Game.BetweenFloors.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public partial class Overlays
    {
        // 엘리트 대사 (쓰러진 뒤). 없는 id면 기본 대사
        static readonly Dictionary<string, string> EliteLines = new Dictionary<string, string>
        {
            ["orc_chief"] = "크윽… 족장인 내가 고작 주사위에…\n좋다, 강한 자가 가져가는 법. 하나 골라라.",
            ["iron_captain"] = "갑옷이 깨진 건 처음이군…\n탑 위는 더 험하다. 가져갈 것을 골라라.",
            ["hex_weaver"] = "주문이… 다 풀렸구나…\n왕의 저주는 이보다 깊다. 하나 가져가라.",
            ["slime_king"] = "푸르르… 갈라져도… 갈라져도…\n다 주워 담았구나. 하나 가져가라.",
            ["beetle_queen"] = "내 껍질을… 한 방에…\n잔재주는 없었군. 골라라.",
            ["shade_boss"] = "둘이면 충분하다는 걸… 알았나.\n그림자는 약속을 지킨다. 하나 골라라.",
            ["berserk_chief"] = "하… 피가 식는군…\n네가 더 미쳤어. 가져가라.",
            ["necromancer"] = "묶어 둔 영혼부터 풀다니…\n죽은 자도 길을 비키는군. 골라라.",
            ["abyss_bishop"] = "영창을… 끊어 냈다고…\n심연이 너를 기억하겠지. 골라 가거라.",
            ["watch_warden"] = "다 지켜봤다… 굴릴 때마다 망설이더군.\n눈은 감겠다. 하나 가져가라.",
            ["powder_chief"] = "내 화약으로… 내 껍질을…\n불 다루는 솜씨는 인정하지. 골라라.",
            ["crusher"] = "버릴 패를 먼저 내밀다니…\n부술 게 없군. 하나 가져가라.",
            ["plate_warden"] = "방패를 드는 틈을… 셌구나.\n별 아래 예법이다. 골라 가거라.",
        };

        static Material rimMat;
        // 대화창: 아래쪽 긴 상자 + 왼쪽 엘리트 초상 + 이름판 + 한 글자씩 나오는 대사. 클릭·Space·Enter: 대사 다 보이기 → 닫기
        public IEnumerator EliteTalk(string id)
        {
            var def = Rules.MON[id]; string line = EliteLines.TryGetValue(id, out var l) ? l : "…훌륭하군. 하나 골라라.";
            active++; var root = NewRoot("elite"); const int B = 100;
            var dim = Ui.Rect(root, new Vector2(20, 12), A(Layout.Dim, 0), B);
            var g = Gfx.Go("talk", root, new Vector3(0, -2.6f, 0)).transform;
            Ui.MakeBox(g, new Vector2(13.2f, 2.7f), Pal.Panel, Pal.Red, B + 10);
            // 초상: 몬스터 그림(대체 그림이면 틴트까지), 상자 왼쪽 위로 살짝 올라온다
            var pg = Gfx.Go("portrait", g, new Vector3(-5.2f, .55f, 0)).transform;
            var halo = Gfx.GlowSpr(pg, Pal.Red, 3.6f, B + 11);
            string a = MonsterView.ArtOf(id); var fr = Gfx.Strip("mon_" + a + "_idle", false); Sprite sp = fr != null && fr.Length > 0 ? fr[0] : Gfx.Art("mon_" + a);
            var por = Gfx.Spr(pg, sp, MonsterView.TintOf(id), B + 13, default, "face"); if (Lighting.LitMat) { if (!rimMat) { rimMat = new Material(Lighting.LitMat); rimMat.SetFloat("_Flat", 1.4f); } por.sharedMaterial = rimMat; }   // 초상은 윤곽에 빛 색을 직접 얹어 림이 선처럼 읽히게
            // 붉은빛이 아래에서 위로 한 번 훑고 초상 뒤에 자리잡는다, 초상 윤곽엔 붉은 림 (그래픽 2026-12-22)
            StartCoroutine(Tw.Run(.7f, Ease.OutCubic, k => { if (!halo) return; halo.transform.localPosition = new Vector3(0, Mathf.Lerp(-1.6f, 0, k), 0); halo.color = A(Pal.Red, Mathf.Lerp(.2f, 1, k)); }, halo));
            Lighting.Pulse(pg.position + new Vector3(1.25f, .2f, -.1f), Pal.Red, 3.6f, 5.5f, 2.4f, .2f, true, .15f, true, B + 12);   // 오른쪽 옆에서 낮게 비추는 붉은 림 (어두운 초상의 윤곽을 따라 선다)
            Lighting.Pulse(pg.position + new Vector3(-1.3f, 1.3f, -.1f), Pal.Ember, 3.2f, 1.6f, 2.2f, .35f, true, .3f, false);    // 왼쪽 위 따뜻한 보조 림
            var pc = por.color;   // 초상은 어둠 속 실루엣(림만 보임)에서 색이 돌아온다 → 림이 또렷이 읽힌다
            por.color = new Color(pc.r * .12f, pc.g * .1f, pc.b * .14f, pc.a);
            StartCoroutine(Tw.Run(1.6f, Ease.InOutQuad, k => { k = Mathf.Clamp01((k - .3f) / .7f); if (por) por.color = new Color(pc.r * Mathf.Lerp(.12f, 1, k), pc.g * Mathf.Lerp(.1f, 1, k), pc.b * Mathf.Lerp(.14f, 1, k), pc.a); }, por));   // 앞 .5초는 실루엣+림만
            if (sp != null) { var bs = sp.bounds.size; por.transform.localScale = Vector3.one * (2.8f / Mathf.Max(.01f, Mathf.Max(bs.x, bs.y))); }
            else Ui.LetterTile(pg, 1.6f, Pal.Red, Ui.First(def.name), B + 13);
            // 이름판
            var np = Gfx.Go("name", g, new Vector3(-2.35f, 1.35f, 0)).transform;
            Ui.MakeBox(np, new Vector2(3.4f, .62f), Pal.Btn, Pal.Red, B + 14);
            Gfx.TextS(np, "엘리트 · " + def.name, .3f, Pal.Gold, B + 17);
            var tx = Gfx.Text(g, "", .3f, Pal.Ink, B + 14, new Vector3(-3.7f, .55f, 0), TextAnchor.UpperLeft);
            var hint = Gfx.Text(g, "클릭 · Space 계속", .2f, Pal.Mute, B + 14, new Vector3(6.3f, -1.05f, 0), TextAnchor.MiddleRight); hint.color = A(Pal.Mute, 0);
            g.localScale = new Vector3(1, 0, 1);
            StartCoroutine(Tw.Run(.25f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * k), dim));
            yield return Tw.Run(.25f, Ease.OutBack, k => g.localScale = new Vector3(1, Mathf.Max(.001f, k), 1), g);
            Ui.Snd("summon_rise", .8f, .6f);
            string full = Ui.Wrap(line, .3f, 9.6f); float t0 = Time.unscaledTime; bool done = false; int shown = -1;
            while (true)
            {
                bool tap = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Hud.AutoClick >= 0 && Time.unscaledTime - t0 > Mathf.Max(1.2f, Hud.AutoClick);
                if (!done)
                {
                    int n = Mathf.Min(full.Length, (int)((Time.unscaledTime - t0) * 28)); if (tap) { n = full.Length; tap = false; }
                    if (n != shown) { shown = n; Ui.Set(tx, full.Substring(0, n)); }
                    if (n >= full.Length) { done = true; hint.color = Pal.Mute; }
                }
                else if (tap) break;
                yield return null;
            }
            Ui.Snd("ui_click");
            StartCoroutine(Tw.Run(.2f, null, k => dim.color = A(Layout.Dim, Layout.Dim.a * (1 - k)), dim));
            yield return Tw.Run(.2f, Ease.InCubic, k => g.localScale = new Vector3(1, Mathf.Max(.001f, 1 - k), 1), g);
            Destroy(root.gameObject); active--;
        }
    }
}
