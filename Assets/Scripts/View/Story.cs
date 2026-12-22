// 게임 시작 스토리 컷신 (사용자 2026-12-22): 타이틀 "모험 시작" → 검은 페이드 → 6컷 → (검정으로 끝) → 허브가 밝아진다.
// 저장마다 처음 한 번만 (PlayerPrefs dk_story_seen). Esc 꾹(1초) = 전부 건너뛰기, 클릭·Space·Enter = 글자 다 보이기 → 다음 컷.
// 그림은 기존 에셋만 쓴다: 배경 title_dungeon·title_bg, px 스트립(눈먼 왕·리치·대마법사·견습 기사), 주사위는 코드로 그린다.
// 연출 값은 모두 컷 안 시각 t의 함수 (건너뛰어도 상태가 꼬이지 않게). 매 프레임 할당 없음.
using System;
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public static class Story
    {
        const string Key = "dk_story_seen";
        public static bool Force;   // QA·디버그: 본 적 있어도 한 번 더 (QA 중엔 Force일 때만 나온다)
        public static bool Pending => Force || (!Qa.Active && PlayerPrefs.GetInt(Key, 0) == 0);
        public static void MarkSeen() { Force = false; PlayerPrefs.SetInt(Key, 1); PlayerPrefs.Save(); }
        public const float HoldSkip = 1f;   // Esc를 이만큼 누르고 있으면 건너뛴다
        // QA: -autoshot ... -qastory → 컷마다 3장 STORY_cut<n>_<a|b|c>.png
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Parse() { foreach (var a in Environment.GetCommandLineArgs()) if (a == "-qastory") Force = true; }

        // 대사 (사용자가 바꾸기 쉽게 한곳에)
        public static readonly string[] Lines =
        {
            "옛날, 세상의 모든 일은 주사위 눈이 정했다.",
            "어느 밤, 하늘 끝 성좌에서 '운명'이 내려와\n세상의 눈을 모두 거두어 갔다.",
            "눈을 잃은 왕은 어둠에 갇히고, 죽은 자들이 깨어났다.\n그 자리에 끝을 알 수 없는 탑이 솟았다.",
            "불 꺼져 가는 대장간에 남은 것은\n눈이 겨우 하나, 둘, 셋뿐인 낡은 주사위 세 개.",
            "견습 기사는 그 주사위를 쥐고\n탑으로 첫발을 내디뎠다.",
            "쓰러지면 대장간으로 돌아와 다시 굴린다.\n잃어버린 눈을 모두 되찾을 때까지.",
        };
    }

    public partial class Overlays
    {
        delegate void CutTick(float t, float dt);
        const int StB = 303;   // 검은 페이드(300)·막 자막(302) 위

        public IEnumerator PlayStory()
        {
            active++;
            var root = NewRoot("story"); root.position = new Vector3(0, 0, Layout.ZTut - 1.2f);   // 페이드(ZTut-1)보다 카메라 쪽
            Ui.Rect(root, new Vector2(40, 24), Color.black, StB);
            var veil = Gfx.Spr(root, Gfx.Pixel(), Color.black, StB + 40, default, "veil"); veil.transform.localScale = new Vector3(40, 24, 1);
            // 대사: 아래 가운데, 한 글자씩
            var line = Gfx.TextS(root, "", .4f, Pal.Ink, StB + 30, new Vector3(0, -3.95f, -.05f));
            var lineBg = Ui.Rect(root, new Vector2(40, 2.2f), new Color(0, 0, 0, .55f), StB + 29, new Vector3(0, -4.05f, -.04f), "lineBg");
            // 건너뛰기 안내 + 게이지 (오른쪽 위)
            var hint = Gfx.Text(root, "ESC 길게 눌러 건너뛰기", .22f, A(Pal.Mute, 0), StB + 41, new Vector3(9.1f, 4.95f, -.06f), TextAnchor.MiddleRight);
            var barBg = Ui.Rect(root, new Vector2(2.8f, .07f), A(Pal.Line, 0), StB + 41, new Vector3(7.7f, 4.68f, -.06f), "barBg");
            var bar = Ui.Rect(root, new Vector2(0, .07f), Pal.Gold, StB + 42, new Vector3(6.3f, 4.68f, -.07f), "bar");
            float hold = 0, clock = 0; bool skip = false;

            for (int c = 0; c < Story.Lines.Length && !skip; c++)
            {
                var cut = Gfx.Go("cut" + c, root, new Vector3(0, 0, -.01f)).transform;
                CutTick tick = c switch { 0 => CutDice(cut), 1 => CutStars(cut), 2 => CutTower(cut), 3 => CutForge(cut), 4 => CutKnight(cut), _ => CutVow(cut) };
                string full = Story.Lines[c]; bool vow = c == Story.Lines.Length - 1;
                line.transform.localPosition = new Vector3(0, vow ? -.2f : -3.95f, -.05f); Gfx.SetSize(line, vow ? .5f : .4f); var sh = line.transform.Find("shadow"); if (sh) Gfx.SetSize(sh.GetComponent<TextMesh>(), vow ? .5f : .4f);
                line.color = vow ? Pal.Gold : Pal.Ink; lineBg.enabled = !vow;
                float typeDur = full.Length * .055f, dur = Mathf.Max(4.6f, .5f + typeDur + 2.6f), t = 0; int shown = -1, shot = 0; bool next = false;
                Ui.Snd("card_deal", .7f, .6f);
                if (Qa.Active) Qa.Burst("STORY" + (c + 1), Mathf.Min(99, (int)(dur * 10)), 6);   // GIF용 연속 프레임 (10fps)
                while (!next && !skip)
                {
                    float dt = Time.unscaledDeltaTime; t += dt; clock += dt;
                    // Esc 꾹: 1초 → 건너뛰기. 떼면 빠르게 줄어든다
                    hold = Input.GetKey(KeyCode.Escape) ? hold + dt : Mathf.Max(0, hold - dt * 3);
                    if (hold >= Story.HoldSkip) skip = true;
                    float ha = Mathf.Clamp01((clock - .6f) / .5f) * (hold > 0 ? 1 : .55f);
                    hint.color = A(Pal.Mute, ha); barBg.color = A(Pal.Line, ha * .6f);
                    float w = 2.8f * Mathf.Clamp01(hold / Story.HoldSkip); bar.transform.localScale = new Vector3(w, .07f, 1); bar.transform.localPosition = new Vector3(6.3f + w / 2, 4.68f, -.07f);
                    // 클릭·Space·Enter: 글자를 다 보이고, 다 보였으면 다음 컷
                    bool adv = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                    float tt = t - .5f;
                    if (adv && t > .35f) { if (tt < typeDur) t = .5f + typeDur; else next = true; }
                    int n = Mathf.Clamp(Mathf.FloorToInt((t - .5f) / .055f), 0, full.Length);
                    if (n != shown) { if (n > shown && n > 0 && n % 3 == 0 && n < full.Length && full[n - 1] != ' ') Ui.Snd("turn_tick", 1.6f, .25f); shown = n; Gfx.SetText(line, full.Substring(0, n)); }
                    tick(t, dt);
                    veil.color = A(Color.black, Mathf.Max(1 - Mathf.Clamp01(t / .5f), Mathf.Clamp01((t - (dur - .45f)) / .45f)));
                    if (Qa.Active && shot < 3 && t >= (shot == 0 ? .9f : shot == 1 ? dur * .5f : dur - .6f)) Qa.Shot("STORY_cut" + (c + 1) + "_" + (char)('a' + shot++));
                    if (t >= dur) next = true;
                    yield return null;
                }
                if (!skip) Destroy(cut.gameObject);
            }
            // 건너뛰었으면 현재 컷 위로 빠르게 검정 → 정리. 끝은 언제나 검정 (뒤에서 허브가 깔리고 타이틀의 페이드가 걷는다)
            if (skip) { Ui.Snd("ui_click"); float a0 = veil.color.a; for (float k = 0; k < .3f; k += Time.unscaledDeltaTime) { veil.color = A(Color.black, Mathf.Lerp(a0, 1, k / .3f)); yield return null; } }
            Story.MarkSeen(); Lighting.Clear();
            Destroy(root.gameObject); active--;
        }

        // ── 공용: 2D 주사위 (상아 면 + 눈). 눈 렌더러를 돌려줘서 컷이 하나씩 떼어 갈 수 있게 ──
        static readonly Vector2[][] StPipAt =
        {
            new Vector2[0],
            new[] { new Vector2(0, 0) },
            new[] { new Vector2(-1, 1), new Vector2(1, -1) },
            new[] { new Vector2(-1, 1), new Vector2(0, 0), new Vector2(1, -1) },
            new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) },
            new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-1, -1), new Vector2(1, -1) },
            new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, 0), new Vector2(1, 0), new Vector2(-1, -1), new Vector2(1, -1) },
        };
        static Transform StoryDie(Transform p, int pips, float size, int order, Vector3 pos, SpriteRenderer[] outPips = null)
        {
            var d = Gfx.Go("die", p, pos).transform;
            Gfx.Panel(d, new Vector2(size, size) * 1.06f, Pal.Shadow, order, new Vector3(.05f, -.07f, .01f), 18, "shadow");
            Gfx.Panel(d, new Vector2(size, size), Pal.Ivory, order + 1, default, 18, "face");
            var at = StPipAt[pips];
            for (int i = 0; i < at.Length; i++)
            {
                var s = Ui.Disc(d, size * .19f, Pal.Pip, order + 2, new Vector3(at[i].x * size * .26f, at[i].y * size * .26f, -.01f), "pip");
                if (outPips != null && i < outPips.Length) outPips[i] = s;
            }
            return d;
        }
        // 배경 그림을 화면 꽉 채운 뒤 zoom배, 그림 픽셀 (px,py)를 화면 가운데 쪽으로 (focus 0~1)
        static void StFrame(SpriteRenderer bg, float zoom, float px, float py, float focus)
        {
            if (!bg) return; Gfx.Cover(bg); float k = bg.transform.localScale.x * zoom; bg.transform.localScale = new Vector3(k, k, 1);
            // 그림 가장자리가 화면 안으로 들어오지 않게 이동량을 막는다
            var cam = Boot.Cam; if (!cam) return; float vh = cam.orthographicSize, vw = vh * cam.aspect, bw = bg.sprite.bounds.extents.x * k, bh = bg.sprite.bounds.extents.y * k;
            float x = Mathf.Clamp(-(px - 836) / 100f * k * focus, vw - bw, bw - vw), y = Mathf.Clamp(-(470.5f - py) / 100f * k * focus, vh - bh, bh - vh);
            bg.transform.localPosition = new Vector3(x, y, 0);
        }
        static SpriteRenderer StGlow(Transform p, Color c, float s, int order, Vector3 pos)
        { var g = Gfx.Spr(p, Gfx.Glow(), c, order, pos, "glow"); g.transform.localScale = Vector3.one * s; g.sharedMaterial = Gfx.Additive(); return g; }
        static SpriteRenderer StActor(Transform p, string strip, float h, int order, Vector3 pos, out Sprite[] frames)
        {
            frames = Gfx.Strip(strip); var sr = Gfx.Spr(p, frames != null ? frames[0] : null, Color.white, order, pos, strip); if (Lighting.LitMat) sr.sharedMaterial = Lighting.LitMat;   // 인물은 컷의 빛에서 림을 받는다
            if (frames != null) { float k = h / frames[0].bounds.size.y; sr.transform.localScale = new Vector3(k, k, 1); }
            return sr;
        }
        static void StAnim(SpriteRenderer sr, Sprite[] f, float t, float fps) { if (f != null && f.Length > 0) sr.sprite = f[(int)(t * fps) % f.Length]; }

        // 1. 세 주사위가 차례로 떨어져 구르고, 금빛이 감돈다
        CutTick CutDice(Transform r)
        {
            var glow = StGlow(r, A(Pal.Gold, 0), 9, StB + 2, new Vector3(0, .6f, 0));
            int[] face = { 6, 5, 4 }; var dice = new Transform[3]; bool[] landed = new bool[3];
            for (int i = 0; i < 3; i++) dice[i] = StoryDie(r, face[i], 1.5f, StB + 4, new Vector3((i - 1) * 2.4f, 9, 0));
            return (t, dt) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float k = Mathf.Clamp01((t - .6f - i * .35f) / .55f), y = .6f + 8 * (1 - Ease.OutBounce(k));
                    dice[i].localPosition = new Vector3((i - 1) * 2.4f, y, 0); dice[i].localEulerAngles = new Vector3(0, 0, (1 - Ease.OutCubic(k)) * (i == 1 ? -200 : 160));
                    if (!landed[i] && k >= .36f) { landed[i] = true; Ui.Snd("dice_land", 1 + i * .06f); Lighting.Pulse(dice[i].position + new Vector3(0, -.6f, 0), Pal.Gold, 3f, 1.2f, .7f, .08f, true, .5f, true, StB + 3); }   // 닿는 자리마다 금빛이 번진다
                }
                glow.color = A(Pal.Gold, .22f * Mathf.Clamp01((t - 1.8f) / 1f) * (.85f + .15f * Mathf.Sin(t * 2)));
            };
        }

        // 2. 별밤. 주사위 눈이 하나씩 떠올라 하늘의 별이 되고, 주사위는 민면만 남는다
        CutTick CutStars(Transform r)
        {
            Ui.Rect(r, new Vector2(40, 24), Gfx.Hex(0x0e0c1f), StB + 1);
            var fate = StGlow(r, A(Pal.Violet, 0), 7, StB + 2, new Vector3(0, 4.2f, 0));
            var rnd = new System.Random(7); const int NS = 46; var star = new SpriteRenderer[NS]; var sp = new float[NS];
            for (int i = 0; i < NS; i++) { float s = rnd.NextDouble() < .8 ? .05f : .09f; star[i] = Ui.Rect(r, new Vector2(s, s), Pal.Ink, StB + 3, new Vector3((float)rnd.NextDouble() * 19 - 9.5f, 1.2f + (float)rnd.NextDouble() * 4.2f, 0), "star"); sp[i] = (float)rnd.NextDouble() * 6.28f; }
            const int NP = 18; var pip = new SpriteRenderer[NP]; var from = new Vector3[NP]; var to = new Vector3[NP]; var trail = new SpriteRenderer[NP];
            for (int i = 0; i < 3; i++)
            {
                var ps = new SpriteRenderer[6]; StoryDie(r, 6, 1.3f, StB + 4, new Vector3((i - 1) * 2.2f, -1.2f, 0), ps);
                for (int j = 0; j < 6; j++) { int n = i * 6 + j; pip[n] = ps[j]; from[n] = ps[j].transform.position; }
            }
            // 별자리 목적지: 위쪽 가운데에 흩어진 18점 (고정 시드)
            for (int n = 0; n < NP; n++)
            {
                float a = n / (float)NP * 6.28f * 1.7f, rr = .8f + 2.6f * (float)rnd.NextDouble();
                to[n] = r.position + new Vector3(Mathf.Cos(a) * rr * 1.6f, 3.4f + Mathf.Sin(a) * rr * .45f, -.02f);
                trail[n] = StGlow(r, A(Pal.Gold, 0), .5f, StB + 5, default);
            }
            bool sang = false; int flown = 0;
            return (t, dt) =>
            {
                for (int i = 0; i < NS; i++) star[i].color = A(Pal.Ink, .25f + .35f * (.5f + .5f * Mathf.Sin(t * 1.7f + sp[i])));
                fate.color = A(Pal.Violet, .35f * Mathf.Clamp01((t - .3f) / 1.2f) * (.8f + .2f * Mathf.Sin(t * 3)));
                if (!sang && t > .9f) { sang = true; Ui.Snd("hex_cast", .8f); Lighting.Pulse(fate.transform.position, Pal.Violet, 6f, 1f, 3.2f, .35f, true, 1f, true, StB + 2); }   // 운명이 내려오는 빛
                int f = 0;
                for (int n = 0; n < NP; n++)
                {
                    float st = 1.1f + n * .11f, k = Mathf.Clamp01((t - st) / 1.1f), e = Ease.InOutQuad(k);
                    if (k > 0) f++;
                    var p = Vector3.Lerp(from[n], to[n], e); p.x += Mathf.Sin(k * Mathf.PI) * (n % 2 == 0 ? .9f : -.9f);
                    pip[n].transform.position = p; pip[n].color = Color.Lerp(Pal.Pip, Pal.Gold, Mathf.Clamp01(k * 3));
                    pip[n].transform.localScale = Vector3.one * (1.3f * .19f) * Mathf.Lerp(1, .45f, e);
                    trail[n].transform.position = p + new Vector3(0, 0, .005f); trail[n].color = A(Pal.Gold, k <= 0 ? 0 : k < 1 ? .45f : .2f + .12f * Mathf.Sin(t * 4 + n));
                }
                if (f > flown) { if (f % 3 == 1) Ui.Snd("soul_collect", 1 + f * .02f, .5f); flown = f; }
            };
        }

        // 3. 지하 묘지 문 쪽으로 천천히 다가가며 눈먼 왕·리치·대마법사가 어둠에서 드러난다
        CutTick CutTower(Transform r)
        {
            var bg = Gfx.Backdrop(r, "title_dungeon", StB + 1, .5f);
            var aura = StGlow(r, A(Pal.Violet, 0), 8, StB + 2, new Vector3(0, -.2f, -.01f));
            var king = StActor(r, "mon_blindking_idle", 4.6f, StB + 6, new Vector3(0, -2.9f, -.02f), out var fk);
            var lich = StActor(r, "mon_lich_idle", 3.4f, StB + 4, new Vector3(-4.6f, -2.9f, -.02f), out var fl);
            var mage = StActor(r, "mon_archmage_idle", 3.4f, StB + 4, new Vector3(4.6f, -2.9f, -.02f), out var fm);
            var who = new[] { lich, mage, king }; bool[] rose = new bool[3];
            return (t, dt) =>
            {
                StFrame(bg, Mathf.Lerp(1, 1.22f, Ease.OutCubic(Mathf.Clamp01(t / 6f))), 850, 400, Ease.InOutQuad(Mathf.Clamp01(t / 6f)));
                StAnim(king, fk, t, 5); StAnim(lich, fl, t + .3f, 5); StAnim(mage, fm, t + .6f, 5);
                for (int i = 0; i < 3; i++)
                {
                    // 어둠 속 실루엣이 뒤쪽 보랏빛 림으로 먼저 서고, 그다음 색이 돌아온다 (그래픽 2026-12-22)
                    float k = Mathf.Clamp01((t - .7f - i * .7f) / .9f), kc = Mathf.Clamp01((t - 1.2f - i * .7f) / 1.1f);
                    var lit = new Color(.92f, .9f, 1, 1); who[i].color = new Color(lit.r * Ease.OutCubic(kc) + .04f, lit.g * Ease.OutCubic(kc) + .03f, lit.b * Ease.OutCubic(kc) + .06f, Ease.OutCubic(k));
                    if (!rose[i] && k > 0) { rose[i] = true; Ui.Snd(i == 2 ? "summon_rise" : "enemy_windup", i == 2 ? .8f : 1); Lighting.Pulse(who[i].transform.position + new Vector3(0, i == 2 ? 2.7f : 2.0f, .05f),   // 머리 위 뒤쪽 낮은 광원 → 머리·어깨 윤곽 림
 i == 2 ? Pal.Violet : Gfx.Hex(0x40b0c0), i == 2 ? 3.4f : 2.6f, 3f, 2.4f, .25f, true, .12f, true, StB + 3); }
                }
                aura.color = A(Pal.Violet, .3f * Mathf.Clamp01((t - 2.1f) / 1f) * (.8f + .2f * Mathf.Sin(t * 2.4f)));
            };
        }

        // 4. 대장간 탁자의 주사위 세 개로 다가간다. 화로 불빛이 일렁이고 모루에서 불티가 튄다
        CutTick CutForge(Transform r)
        {
            var bg = Gfx.Backdrop(r, "title_bg", StB + 1, .35f);
            var fire = StGlow(bg ? bg.transform : r, A(Pal.Ember, 0), 9, StB + 2, new Vector3((1560 - 836) / 100f, (470.5f - 470) / 100f, -.02f));
            var dglow = StGlow(bg ? bg.transform : r, A(Pal.Gold, 0), 3.2f, StB + 2, new Vector3((975 - 836) / 100f, (470.5f - 745) / 100f, -.02f));
            float nextSpark = 1.4f;
            return (t, dt) =>
            {
                StFrame(bg, Mathf.Lerp(1.05f, 1.6f, Ease.InOutQuad(Mathf.Clamp01(t / 5.5f))), 1010, 730, Ease.InOutQuad(Mathf.Clamp01(t / 5.5f)));
                float fl = .85f + .08f * Mathf.Sin(t * 7.3f) + .2f * (Mathf.PerlinNoise(t * 2.3f, .5f) - .5f);
                fire.color = A(Pal.Ember, .22f * fl); dglow.color = A(Pal.Gold, .18f * Mathf.Clamp01((t - 1.5f) / 1.2f) * (.8f + .2f * Mathf.Sin(t * 2.2f)));
                if (t >= nextSpark && bg)
                {
                    nextSpark += 1.6f; Ui.Snd("anvil_strike", 1, .45f);
                    var p = bg.transform.TransformPoint(new Vector3((1330 - 836) / 100f, (470.5f - 640) / 100f, 0)); p.z = r.position.z - .1f;
                    Gfx.Burst(p, Pal.Ember, 14, 4, .09f, .6f, 1.2f, StB + 8, true, Gfx.Pixel()); Lighting.Pulse(p, Pal.Ember, 3.2f, 1.3f, .5f, .06f, true, .5f, true, StB + 3);   // 모루 불티가 대장간을 한 번씩 비춘다
                }
            };
        }

        // 5. 견습 기사 위로 눈이 1·2·3인 주사위 셋이 날아와 손에 쥐어진다
        CutTick CutKnight(Transform r)
        {
            var bg = Gfx.Backdrop(r, "title_bg", StB + 1, .78f); StFrame(bg, 1.1f, 600, 600, .3f);
            var halo = StGlow(r, A(Pal.Gold, 0), 7, StB + 2, new Vector3(0, -.3f, -.01f));
            var knight = StActor(r, "char_knight_idle", 4.2f, StB + 6, new Vector3(0, -3.1f, -.02f), out var fk);
            var dice = new Transform[3]; bool[] got = new bool[3];
            for (int i = 0; i < 3; i++) dice[i] = StoryDie(r, i + 1, .8f, StB + 8, new Vector3(9, 0, -.03f));
            return (t, dt) =>
            {
                StAnim(knight, fk, t, 4);
                knight.transform.localPosition = new Vector3(Mathf.Lerp(-.4f, 0, Ease.OutCubic(Mathf.Clamp01(t / .8f))), -3.1f, -.02f);
                halo.color = A(Pal.Gold, .25f * Mathf.Clamp01((t - 2.2f) / .8f) * (.85f + .15f * Mathf.Sin(t * 2.5f)));
                for (int i = 0; i < 3; i++)
                {
                    float k = Mathf.Clamp01((t - .8f - i * .3f) / .8f), e = Ease.OutCubic(k);
                    var a = new Vector3(7 + i * 1.2f, 3.5f - i * 1.3f, -.03f); var b = new Vector3((i - 1) * 1.05f, 1.6f + (i == 1 ? .25f : 0), -.03f);
                    var p = Vector3.Lerp(a, b, e); p.y += Mathf.Sin(k * Mathf.PI) * 1.2f + (k >= 1 ? .08f * Mathf.Sin(t * 2.4f + i) : 0);
                    dice[i].localPosition = p; dice[i].localEulerAngles = new Vector3(0, 0, (1 - e) * 300);
                    if (!got[i] && k >= 1) { got[i] = true; Ui.Snd("relic_get", 1 + i * .08f, .6f); Lighting.Pulse(dice[i].position, Pal.Gold, 3.4f, 1.8f, .8f, .08f, true, .3f, true, StB + 3); Gfx.Burst(dice[i].position + new Vector3(0, 0, -.1f), Pal.Gold, 10, 2.5f, .08f, .45f, 0, StB + 9, true, Gfx.Pixel()); }   // 손에 닿을 때 기사 윤곽에 금빛 림
                }
            };
        }

        // 6. 검은 화면, 불씨가 올라오고 금빛 맹세 글귀
        CutTick CutVow(Transform r)
        {
            const int NE = 36; var em = new SpriteRenderer[NE]; var age = new float[NE]; var life = new float[NE]; var sx = new float[NE];
            var rnd = new System.Random(3);
            for (int i = 0; i < NE; i++)
            {
                float s = rnd.NextDouble() < .7 ? .06f : .11f; em[i] = Ui.Rect(r, new Vector2(s, s), Pal.Ember, StB + 3, default, "ember");
                life[i] = 3 + (float)rnd.NextDouble() * 3; age[i] = -(float)rnd.NextDouble() * 4; sx[i] = (float)rnd.NextDouble() * 18 - 9;
            }
            bool whoosh = false;
            return (t, dt) =>
            {
                if (!whoosh && t > .3f) { whoosh = true; Ui.Snd("forge_whoosh", .9f, .7f); Lighting.Pulse(r.position + new Vector3(0, -5.8f, 0), Pal.Ember, 7f, .9f, 5f, .45f, true, 1f, true, StB + 2); }   // 아래에서 불씨의 온기가 차올랐다 잦아든다
                for (int i = 0; i < NE; i++)
                {
                    age[i] += dt; if (age[i] >= life[i]) age[i] -= life[i];
                    float k = Mathf.Clamp01(age[i] / life[i]); em[i].enabled = age[i] > 0;
                    em[i].transform.localPosition = new Vector3(sx[i] + Mathf.Sin(age[i] * 2 + i) * .3f, -5.6f + k * 8.5f, 0);
                    em[i].color = A(i % 4 == 0 ? Pal.Gold : Pal.Ember, Mathf.Min(1, age[i] / .3f) * (1 - k) * .8f);
                }
            };
        }
    }
}
