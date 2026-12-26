// 몬스터 한 마리의 화면: 스프라이트(idle/blink/wind), 성격별 아이들(B09), 공격 예고(B10), 배지·HP 바, 피격/처치 반응.
// 계층: root(발밑 위치, BoardView가 낙하·돌진에 사용) → fx(스쿼시·기울기 연출) → pivot(아이들) → spr.  배지(ui)는 root 아래라 스쿼시를 안 받는다.
using System.Collections;
using UnityEngine;

namespace DiceKnight
{
    public class MonsterView : MonoBehaviour
    {
        public Mon m; public string t; public bool boss;
        public int shownHp, shownCd, shownRune, shownBan, shownArmor, shownAtk, proj; public bool shownShield; SpriteRenderer shieldG; TextMesh tauntTx;
        public bool armed, kill, frozen, dying, twin, perfect;   // perfect = 지금 배치로 딱 맞게 처치 (노란 "퍼펙트!" 표시)
        public int splash;   // 이번 배치로 튈 퍼펙트 파편 피해 (옅은 노란빛)
        TextMesh perfTx; int perfKey = -1, bangKey = -99; SpriteRenderer aura; float punch;   // aura = 처치·퍼펙트·파편 예고 빛, punch = 켜지는 순간 번쩍
        public void Punch(float k) { punch = Mathf.Max(punch, k); }
        public int teleKind;                 // 0 없음 1 빨강 ! 2 초록 + 3 보라 !
        public float blend = 1;              // 0 뒷줄(미니) .. 1 앞줄
        public Transform fx, pivot, ui;
        public bool ShowDanger => armed && (teleKind == 1 || teleKind == 3);

        SpriteRenderer spr, glow, flash, tintSpr, barBg, barTrail, barFill, barProj, curseGlow;
        Sprite sIdle, sBlink, sWind; SpriteRenderer shadow; static Sprite shadowSpr;
        // 24×8 도트 타원 (가장자리 계단 그대로, 화면 3px = 1도트)
        static Sprite ShadowSpr()
        {
            if (shadowSpr) return shadowSpr; const int w = 31, h = 8; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; var px = new Color32[w * h];   // 그림자 가로 1.3배 (사용자 2026-12-19)
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float dx = (x + .5f - w / 2f) / (w / 2f), dy = (y + .5f - h / 2f) / (h / 2f); px[y * w + x] = new Color32(255, 255, 255, (byte)(dx * dx + dy * dy <= 1 ? 255 : 0)); }
            tex.SetPixels32(px); tex.Apply(); return shadowSpr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100f / 3f);
        }
        Sprite[] fIdle, fWind, fHit, fShock, fDead; Color baseTint = Color.white; float hitLeft, animT, deadT = -1;   // 픽셀 프레임 (design/pixel-art.md), 없으면 스틸
        const float CastK = 2f / 3;   // 새 캐스트 스트립은 셀이 1.5배(72·96) → 2/3로 불러 예전 화면 크기 유지 (design/decisions.md)
        TextMesh hpTx, atkTx, cdTx, armTx, runeTx, bang; SpriteRenderer atkB, cdB, armB, runeB, cdFill, skull;
        Transform atkT, cdT, armT, runeT, barT, skullT;
        SpriteRenderer[] uiSr; Color[] uiBase;
        float T, ph, nextBlink, blinkLeft, evT, evLeft, jx, jy, jt, trail = 1, fillShown = 1, trailHold, flashA, badgePunch, cdPunch;
        float tintA; Color tintC = Color.white; float size = 1, sparkT; int orbN;
        SpriteRenderer[] orbs; Vector3 baseScale = Vector3.one;
        public bool runeShake; public Transform shards;
        public void PunchRune(float k) { runeT.localScale = Vector3.one * k; }
        public float hurtJit;               // 처치 확정 떨림 보조
        public float bloat = 1;             // 폭탄 부풀기 연출용 배율
        public float liftY, extraRot;       // 연출용 추가 오프셋

        public static MonsterView Create(Transform parent, Mon mon, bool boss)
        {
            var g = Gfx.Go("mon_" + mon.t, parent); var v = g.AddComponent<MonsterView>(); v.boss = boss; v.Init(mon); return v;
        }

        // shortcut: 3막 새 몬스터는 기존 그림을 물들여 대신 쓴다. 도트 아트 세션이 mon_<id>를 만들면 자동으로 그 그림을 쓴다
        static readonly System.Collections.Generic.Dictionary<string, (string art, Color tint)> Stand = new System.Collections.Generic.Dictionary<string, (string, Color)>
        {
            ["warlock"] = ("hexer", new Color(.55f, .35f, .9f)), ["witch"] = ("priest", new Color(.75f, .3f, .7f)), ["wraith"] = ("bat", new Color(.7f, .9f, 1f, .8f)),
            // 왕의 근위대: 원래 몹 그림을 금빛으로 (전용 그림 전 임시)
            ["kg_shield"] = ("warden", new Color(1f, .84f, .45f)), ["kg_rune"] = ("runeknight", new Color(1f, .84f, .45f)), ["kg_shade"] = ("shadecast", new Color(1f, .84f, .45f)), ["kg_wraith"] = ("wraith", new Color(1f, .84f, .45f)), ["kg_holy"] = ("paladin", new Color(1f, .84f, .45f)),
            ["orc_chief"] = ("orc", new Color(1f, .62f, .55f)), ["iron_captain"] = ("ironclad", new Color(1f, .72f, .5f)),    // 엘리트 (각 막 3층, 사용자 2026-12-21): 전용 그림 전 원래 몹을 붉게
            ["rat"] = ("imp", new Color(.66f, .56f, .46f)), ["briar"] = ("ironclad", new Color(.55f, .85f, .45f)),   // 3막 쥐떼·가시 기사: 전용 그림 전 임시 (사용자 2026-12-20)
            // 4막 톱니 시계탑 (2026-12-22): 황동빛 / 5막 공허의 성좌: 보랏빛·창백한 금. 전용 그림 전 임시
            ["clockwright"] = ("goblin", new Color(.95f, .78f, .42f)), ["keg"] = ("goblin", new Color(1f, .5f, .32f)), ["watcher"] = ("bat", new Color(.95f, .85f, .5f)), ["bulwark"] = ("skel", new Color(.72f, .78f, .7f)), ["breaker"] = ("orc", new Color(.85f, .7f, .45f)),
            // 1~3막 엘리트·보스 바리에이션 (사용자 2026-12-26, Core/Variants.cs): 전용 그림 전 임시
            ["slime_king"] = ("slime", new Color(1f, .85f, .4f)), ["beetle_queen"] = ("skel", new Color(.85f, .55f, .35f)), ["bomb_queen"] = ("bomb", new Color(1f, .7f, .4f)),
            ["shade_boss"] = ("shadecast", new Color(1f, .6f, .6f)), ["berserk_chief"] = ("orc", new Color(1f, .35f, .25f)), ["spider_queen"] = ("shadecast", new Color(.75f, .5f, .9f)),
            ["pale_queen"] = ("wraith", new Color(.9f, .85f, 1f, .75f)),
            // 3막 흑마법 엘리트 (사용자 2026-12-26 "흑마법을 자유자재로 부리는 얘들", Core/DarkBoss.cs): 전용 그림 전 임시
            ["hex_weaver"] = ("hexer", new Color(.6f, .9f, 1f)), ["necromancer"] = ("lich", new Color(.6f, 1f, .7f)), ["abyss_bishop"] = ("archmage", new Color(.65f, .4f, 1f)),
            ["soul_seal"] = ("wraith", new Color(.55f, .4f, 1f, .8f)), ["soul_dull"] = ("wraith", new Color(.85f, .4f, .8f, .8f)),
            ["winder"] = ("ironclad", new Color(1f, .8f, .4f)), ["bellkeeper"] = ("lich", new Color(1f, .82f, .45f)),
            ["oddeye"] = ("hexer", new Color(.75f, .7f, 1f)), ["mirror"] = ("paladin", new Color(.7f, .9f, 1f)), ["ambusher"] = ("shadecast", new Color(.6f, .5f, .95f)),
            ["mirrorlord"] = ("paladin", new Color(.85f, .75f, 1f)), ["fate"] = ("archmage", new Color(.95f, .9f, .62f)),
            // 4·5막 엘리트·보스 바리에이션 (사용자 2026-12-26, Core/Variants.cs): 전용 그림 전 임시
            ["watch_warden"] = ("bat", new Color(1f, .7f, .35f)), ["powder_chief"] = ("orc", new Color(1f, .55f, .3f)), ["rift_lord"] = ("hexer", new Color(.6f, .45f, 1f)), ["fissure"] = ("hexer", new Color(.4f, .3f, .9f, .8f)),
            ["crusher"] = ("orc", new Color(.8f, .7f, 1f)), ["plate_warden"] = ("paladin", new Color(.95f, .88f, .6f)), ["twin_star"] = ("hexer", new Color(1f, .92f, .7f)),
            // shadecast = 12-23 전 그림자 도적 그림: shade가 예전 그림으로 돌아가도 빌려 쓰던 몹은 그대로 (사용자 2026-12-23)
            // 기믹 라이브러리 (2026-12-22, Core/Gimmicks.cs): 전용 그림 전 임시
            ["moss"] = ("slime", new Color(.45f, .75f, .4f)), ["beetle"] = ("skel", new Color(.7f, .6f, .45f)), ["vampbat"] = ("bat", new Color(1f, .45f, .45f)), ["drummer"] = ("goblin", new Color(1f, .75f, .55f)),
            ["berserker"] = ("orc", new Color(1f, .5f, .4f)), ["revenant"] = ("skel", new Color(.65f, .85f, .75f)), ["specter"] = ("wraith", new Color(.8f, .8f, 1f, .7f)),
            ["egg"] = ("slime", new Color(.92f, .88f, .78f)), ["spider"] = ("shadecast", new Color(.55f, .8f, .4f)), ["rift"] = ("hexer", new Color(.5f, .35f, 1f)), ["twin"] = ("ironclad", new Color(.8f, .65f, 1f)),
            // 3막 이후 재밸런스 (2026-12-22, Core/Late.cs): 전용 그림 전 임시
            ["platebearer"] = ("ironclad", new Color(.75f, .8f, .9f)), ["rammer"] = ("orc", new Color(.75f, .55f, .45f)), ["bannerman"] = ("goblin", new Color(1f, .4f, .35f)), ["mutemonk"] = ("priest", new Color(.6f, .6f, .75f)),
        };
        public static string ArtOf(string t) => Gfx.Art("mon_" + t) == null && Stand.ContainsKey(t) ? Stand[t].art : t;
        public static Color TintOf(string t) => ArtOf(t) != t ? Stand[t].tint : Color.white;   // 대체 그림이면 그 틴트 (엘리트 대화창 초상)

        void Init(Mon mon)
        {
            m = mon; t = mon.t; ph = Random.value * 50; nextBlink = Random.Range(2.5f, 5f); evT = Random.Range(2f, 5f);
            shadow = Gfx.Spr(transform, ShadowSpr(), new Color(0, 0, 0, .38f), 21, Vector3.zero, "shadow");   // 발밑 동그란 도트 그림자 (사용자 2026-12-19). root 아래라 뛰어도 바닥에 남는다
            fx = Gfx.Go("fx", transform).transform; pivot = Gfx.Go("pivot", fx).transform;
            string a = ArtOf(t); sIdle = Gfx.Art("mon_" + a); sBlink = Gfx.Art("mon_" + a + "_blink") ?? sIdle; sWind = Gfx.Art("mon_" + a + "_wind") ?? sIdle;
            var one = Gfx.Strip("mon_" + t + "_idle"); bool still = one != null && one.Length == 1;   // 새 캐스트 스틸(1프레임): 모션 스트립이 들어오면 자동으로 대체
            float ck = still || Gfx.Strip("mon_" + t + "_shock") != null ? CastK : 1;   // 새 캐스트(1.5배 셀)는 2/3로, 예전 스트립은 그대로
            string st = t; bool borrow = false;   // 대체 그림 몹(근위대 등)은 원래 몹의 모션 스트립을 빌린다 (틴트 유지)
            if (Gfx.Strip("mon_" + t + "_idle") == null && a != t && Gfx.Strip("mon_" + a + "_idle") != null) { st = a; borrow = true; one = Gfx.Strip("mon_" + a + "_idle"); still = one.Length == 1; ck = still || Gfx.Strip("mon_" + a + "_shock") != null ? CastK : 1; }
            fIdle = Gfx.Strip("mon_" + st + "_idle", true, ck);
            if (fIdle != null) { fWind = Gfx.Strip("mon_" + st + "_wind", true, ck) ?? fIdle; fHit = Gfx.Strip("mon_" + st + "_hit", true, ck); fShock = Gfx.Strip("mon_" + st + "_shock", true, ck); fDead = Gfx.Strip("mon_" + st + "_dead", true, ck); sIdle = fIdle[0]; }
            glow = Gfx.GlowSpr(pivot, Pal.Red, 1.6f, 20); glow.color = new Color(1, 1, 1, 0);
            aura = Gfx.GlowSpr(pivot, Color.white, 1.6f, 19); aura.sharedMaterial = Gfx.Additive(); aura.color = new Color(1, 1, 1, 0);
            baseTint = a == t || fIdle != null && !borrow ? Color.white : Stand[t].tint;   // 자기 그림(스틸이나 픽셀 스트립)이 있으면 대체 틴트 없음
            spr = Gfx.Spr(pivot, sIdle, baseTint, 22, Vector3.zero, "body"); if (Lighting.LitMat) spr.sharedMaterial = Lighting.LitMat;   // 사건 림 라이트 (광원 없으면 Sprites/Default와 같은 색)
            tintSpr = Gfx.Spr(pivot, sIdle, new Color(1, 1, 1, 0), 23, Vector3.zero, "tint");
            flash = Gfx.Spr(pivot, sIdle, new Color(1, 1, 1, 0), 24, Vector3.zero, "flash"); flash.sharedMaterial = Gfx.Additive();
            ui = Gfx.Go("ui", transform).transform;
            var l = new System.Collections.Generic.List<SpriteRenderer>();
            atkB = Badge(out atkT, out atkTx, l, new Vector3(-Layout.BadgeDX, .5f), Pal.Dark(Pal.Red)); cdB = Badge(out cdT, out cdTx, l, new Vector3(Layout.BadgeDX, .5f), Pal.Mute); cdFill = cdT.GetChild(1).GetComponent<SpriteRenderer>();
            armB = Badge(out armT, out armTx, l, new Vector3(-Layout.BadgeDX, -.35f), Pal.Blue); runeB = Badge(out runeT, out runeTx, l, new Vector3(Layout.BadgeDX, -.35f), m.Def.ban ? Pal.Red : Pal.Violet);   // 눈먼 왕: 같은 자리에 금지된 눈(빨강)
            shieldG = Gfx.GlowSpr(ui, Pal.Gold, 1.5f, 21); tauntTx = Gfx.TextS(ui, "도발", .2f, Pal.Red, 62, new Vector3(0, .66f, -.1f));
            perfKey = -1; bangKey = -99; perfTx = Gfx.TextS(ui, "퍼펙트!", .26f, Gfx.Hex(0xffd84a), 63, new Vector3(0, .92f, -.12f), TextAnchor.MiddleCenter, "perfect"); perfTx.gameObject.SetActive(false);   // 천상의 보호막 / 도발 표시
            curseGlow = Gfx.GlowSpr(runeT, m.Def.ban ? Pal.Red : Pal.Violet, 1.0f, 29); curseGlow.color = new Color(1, 1, 1, 0);
            barT = Gfx.Go("bar", ui, new Vector3(0, -.6f)).transform;
            barBg = Gfx.Panel(barT, new Vector2(1.1f, .12f), Gfx.Hex(0x0b0814, .85f), 31, Vector3.zero, 4); barTrail = Gfx.Panel(barT, new Vector2(1.1f, .12f), new Color(1, 1, 1, .7f), 32, Vector3.zero, 4);
            barFill = Gfx.Panel(barT, new Vector2(1.1f, .12f), Pal.Green, 33, Vector3.zero, 4); barProj = Gfx.Panel(barT, new Vector2(.2f, .12f), Pal.Gold, 34, Vector3.zero, 4);
            l.AddRange(new[] { barBg, barTrail, barFill, barProj });
            hpTx = Gfx.TextO(ui, "", .26f, new Color(1f, .97f, .88f), 35, new Vector3(0, -.8f));   // 밝은 크림 + 8방향 진한 외곽: 돌 타일 위에서 읽히게 (사용자 2026-12-22)
            skullT = Gfx.Go("skull", barT, new Vector3(.62f, 0)).transform; skull = Gfx.Spr(skullT, Gfx.Disc(), Pal.Ivory, 35); skull.transform.localScale = Vector3.one * .2f;
            var e1 = Gfx.Spr(skullT, Gfx.Disc(), Pal.Pip, 36, new Vector3(-.04f, 0)); e1.transform.localScale = Vector3.one * .06f; var e2 = Gfx.Spr(skullT, Gfx.Disc(), Pal.Pip, 36, new Vector3(.04f, 0)); e2.transform.localScale = Vector3.one * .06f;
            skullT.gameObject.SetActive(false);
            bang = Gfx.TextS(ui, "!", .42f, Pal.Red, 36, new Vector3(0, 1.25f)); bang.gameObject.SetActive(false);
            uiSr = l.ToArray(); uiBase = new Color[uiSr.Length]; for (int i = 0; i < uiSr.Length; i++) uiBase[i] = uiSr[i].color;
            if (t == "lich") { orbs = new SpriteRenderer[3]; for (int i = 0; i < 3; i++) orbs[i] = Gfx.GlowSpr(fx, Pal.Violet, .3f, 21); }
            Refresh(); ApplySize();
        }

        SpriteRenderer Badge(out Transform tr, out TextMesh tx, System.Collections.Generic.List<SpriteRenderer> l, Vector3 pos, Color ring)
        {
            tr = Gfx.Go("badge", ui, pos).transform;
            var r = Gfx.Spr(tr, Gfx.Disc(), ring, 30); r.transform.localScale = Vector3.one * Layout.BadgeD;
            var f = Gfx.Spr(tr, Gfx.Disc(), ring, 31); f.transform.localScale = Vector3.one * Layout.BadgeD;   // 단색 원 (사용자 2026-12-19)
            tx = Gfx.Text(tr, "", .22f, Pal.Ivory, 32); l.Add(r); l.Add(f); return r;
        }

        // ── 상태 반영 ──
        public void SyncFromMon() { shownHp = m.hp; shownCd = m.cd; shownRune = m.rune; shownBan = m.ban; { var S = Game.I.S; int c = S.cols.FindIndex(l => l.Contains(m)); shownArmor = c >= 0 ? Rules.ArmorAt(S, c, m) : Rules.ArmorOf(S, m); } shownAtk = m.atk; shownShield = m.shield; }   // 방어도는 피해 계산과 같은 ArmorAt (엘리트·방패지기 양옆 +2 포함)
        public void Refresh()
        {
            if (m == null) return;
            Gfx.SetText(hpTx, shownHp + "/" + m.max); Gfx.SetText(atkTx, shownAtk.ToString()); Gfx.SetText(cdTx, frozen || (Game.I && Game.I.S != null && Game.I.S.freeze && Rules.Ch(Game.I.S).skill == "freeze" && !dying && blend > .5f) ? "*" : shownCd.ToString());
            armT.gameObject.SetActive(shownArmor > 0 && blend > .5f); Gfx.SetText(armTx, shownArmor.ToString());
            shieldG.color = new Color(Pal.Gold.r, Pal.Gold.g, Pal.Gold.b, shownShield && blend > .5f ? .45f : 0); { string bd = Rules.MON[m.t].taunt ? "도발" : Rules.BadgeDark(m) ?? Rules.BadgeLate(m) ?? Rules.Badge45(m) ?? Rules.BadgeGim(m); tauntTx.gameObject.SetActive(bd != null && blend > .5f); if (bd != null) { Gfx.SetText(tauntTx, bd); tauntTx.color = Rules.MON[m.t].taunt ? Pal.Red : Pal.Gold; } }   // 도발 / 4·5막 기믹 표시 (Rules.Badge45)
            runeT.gameObject.SetActive((shownRune > 0 || shownBan > 0) && blend > .5f); Gfx.SetText(runeTx, (shownRune > 0 ? shownRune : shownBan).ToString());
            atkT.gameObject.SetActive(shownAtk > 0 && blend > .5f);
            fillTarget = m.max > 0 ? Mathf.Clamp01(shownHp / (float)m.max) : 0;
        }
        float fillTarget = 1;

        public void SetBlend(float k) { blend = k; ApplySize(); }
        void ApplySize()
        {
            float full = boss ? Layout.BossSize : Layout.MonSize; size = full;   // 뒷줄도 같은 크기, 어둡게만 (사용자 2026-12-19)
            spr.transform.localScale = tintSpr.transform.localScale = flash.transform.localScale = Vector3.one * (fIdle != null ? Mathf.Max(1, Mathf.Round(size * 3)) / 3 : size / 2f);   // 픽셀: 1080p 정수 px 배율 (2/3, 1, 4/3)
            spr.transform.localPosition = tintSpr.transform.localPosition = flash.transform.localPosition = fIdle != null ? Vector3.zero : new Vector3(0, size / 2, 0);
            glow.transform.localPosition = new Vector3(0, size * .5f, 0); glow.transform.localScale = Vector3.one * size * (t == "bomb" ? 3.2f : 1.7f);
            aura.transform.localPosition = glow.transform.localPosition; aura.transform.localScale = Vector3.one * size * 1.9f;
            ui.localPosition = new Vector3(0, size / 2, 0);
            shadow.transform.localScale = Vector3.one * Mathf.Max(1, Mathf.Round(size * 3)) / 3; shadow.color = new Color(0, 0, 0, .6f * Mathf.Lerp(.7f, 1, blend));   // 그림자 크게·진하게 (사용자 2026-12-19)
            spr.color = baseTint * Color.Lerp(Color.Lerp(Color.white, Pal.Abyss, .25f), Color.white, blend);
            bool f = blend > .5f;
            barT.gameObject.SetActive(f); cdT.gameObject.SetActive(f || m.Def.ranged); hpTx.transform.localPosition = new Vector3(0, -.8f);   // 뒷줄 궁수도 쏘므로 대기 숫자를 보인다 (사용자 2026-12-21 "뒷줄 궁수가 안 쏘는 듯"). 체력바 아래 (사용자 2026-12-19)
            Gfx.SetText(hpTx, f ? shownHp + "/" + m.max : shownHp.ToString()); hpTx.gameObject.SetActive(f);   // 뒷줄은 체력 숫자 없음 (사용자 2026-12-19)
            Refresh();
            if (orbs != null) foreach (var o in orbs) o.enabled = f;
        }

        public Vector3 Center => transform.position + new Vector3(0, size / 2, 0);
        public float Size => size;

        // ── 연출 코루틴 (BoardView가 시작) ──
        public IEnumerator Hit(float amt, bool big)
        {
            if (fIdle != null && fIdle.Length > 1)   // 픽셀: 스쿼시 대신 피격 프레임 + 텍셀 단위 좌우 흔들림
            {
                hitLeft = .3f; StartCoroutine(FlashTo(1, .08f));
                yield return Tw.Run(.24f, null, k => fx.localPosition = new Vector3(Gfx.SnapTexel(Mathf.Sin(k * 25) * (1 - k) * .07f), 0, 0), this);
                if (fx) fx.localPosition = Vector3.zero; yield break;
            }
            StartCoroutine(FlashTo(1, .08f));
            var b = new Vector3(1, 1, 1);
            yield return Tw.Run(.08f, null, k => { if (dying) return; fx.localScale = new Vector3(1 + .15f * k, 1 - .15f * k, 1); fx.localPosition = new Vector3(0, .1f * k, 0); }, this);   // 죽는 중이면 Die의 찌그러짐을 덮지 않는다
            yield return Tw.Run(.3f, Ease.OutElastic, k => { if (dying) return; fx.localScale = new Vector3(Mathf.LerpUnclamped(1.15f, 1, k), Mathf.LerpUnclamped(.85f, 1, k), 1); fx.localPosition = new Vector3(0, Mathf.LerpUnclamped(.1f, 0, k), 0); }, this);
            if (!fx || dying) yield break; // 맞는 도중 처치되어 삭제된 경우
            fx.localScale = b; fx.localPosition = Vector3.zero;
        }
        IEnumerator FlashTo(float a, float dur) { yield return Tw.Run(dur, null, k => flashA = Mathf.Lerp(a, 0, k), this); flashA = 0; }
        public void Flash(float a, float dur = .12f) { StartCoroutine(FlashTo(a, dur)); }
        // 보스 등장 실루엣 (그래픽 업그레이드 2026-12-22): k=0 검은 그림자(림 라이트만 받는다) → 1 원래 색
        public void Silhouette(float k) { var c = baseTint * Color.Lerp(Color.Lerp(Color.white, Pal.Abyss, .25f), Color.white, blend); spr.color = Color.Lerp(new Color(.05f, .03f, .08f, c.a), c, k); }
        public IEnumerator Wobble(float deg) { yield return Tw.Run(.3f, null, k => fx.localEulerAngles = new Vector3(0, 0, deg * Mathf.Sin(k * 18) * (1 - k)), this); fx.localEulerAngles = Vector3.zero; }
        public IEnumerator Squash(float sx, float sy, float dur = .06f, float back = .25f)
        {
            yield return Tw.Run(dur, null, k => fx.localScale = new Vector3(Mathf.Lerp(1, sx, k), Mathf.Lerp(1, sy, k), 1), this);
            yield return Tw.Run(back, Ease.OutElastic, k => fx.localScale = new Vector3(Mathf.LerpUnclamped(sx, 1, k), Mathf.LerpUnclamped(sy, 1, k), 1), this);
            fx.localScale = Vector3.one;
        }
        public IEnumerator Land()
        {
            yield return Tw.Run(.06f, null, k => fx.localScale = new Vector3(Mathf.Lerp(1, 1.2f, k), Mathf.Lerp(1, .8f, k), 1), this);
            yield return Tw.Run(.1f, null, k => fx.localScale = new Vector3(Mathf.Lerp(1.2f, .95f, k), Mathf.Lerp(.8f, 1.05f, k), 1), this);
            yield return Tw.Run(.25f, Ease.OutElastic, k => fx.localScale = new Vector3(Mathf.LerpUnclamped(.95f, 1, k), Mathf.LerpUnclamped(1.05f, 1, k), 1), this);
            fx.localScale = Vector3.one;
        }
        // 처치: 흰 번쩍 → 스쿼시 → 0으로 축소 후 삭제
        public IEnumerator Die()
        {
            dying = true; SetUiAlpha(0, true);
            if (fDead != null)   // 픽셀 죽음 프레임: 한 번 재생(10fps) → 마지막 프레임 잠깐 → 빠르게 사라짐
            {
                deadT = 0; flashA = .6f;
                yield return new WaitForSeconds(fDead.Length / 10f + .25f);
                yield return Tw.Run(.15f, null, k => spr.color = new Color(spr.color.r, spr.color.g, spr.color.b, 1 - k), this);
                Destroy(gameObject); yield break;
            }
            flashA = 1;
            yield return Tw.Run(.05f, null, k => { }, this);
            yield return Tw.Run(.06f, null, k => fx.localScale = new Vector3(Mathf.Lerp(1, 1.3f, k), Mathf.Lerp(1, .7f, k), 1), this);
            yield return Tw.Run(.12f, Ease.InCubic, k => fx.localScale = new Vector3(Mathf.Lerp(1.3f, 0, k), Mathf.Lerp(.7f, 0, k), 1), this);
            Destroy(gameObject);
        }
        public void SetUiAlpha(float a, bool instant = false) { ui.gameObject.SetActive(a > .01f); }
        public void SetTint(Color c, float a) { tintC = c; tintA = a; }
        public void Poof() { dying = true; Destroy(gameObject); }

        // ── 매 프레임: 아이들 · 예고 · 배지 · HP 바 ──
        void Update()
        {
            float dt = Time.deltaTime; if (m == null) return;
            bool f = blend > .5f;
            // HP 바
            fillShown = fillTarget < fillShown ? fillTarget : Mathf.MoveTowards(fillShown, fillTarget, dt * 3f);
            if (trail < fillShown) trail = fillShown;
            if (trailHold > 0) trailHold -= dt; else trail = Mathf.MoveTowards(trail, fillShown, dt * .9f);
            SetBar(barFill, fillShown); SetBar(barTrail, trail);
            float pj = m.max > 0 ? Mathf.Clamp(proj, 0, shownHp) / (float)m.max : 0;
            bool showProj = pj > 0 && f; barProj.enabled = showProj;
            if (showProj) { float w = Mathf.Max(.02f, pj * 1.1f); barProj.size = new Vector2(w, .12f); barProj.transform.localPosition = new Vector3(-.55f + fillShown * 1.1f - w / 2, 0, 0); var c = Pal.Gold; c.a = Mathf.Lerp(.35f, 1, .5f + .5f * Mathf.Sin(Time.time * 9f)); barProj.color = c; }
            skullT.gameObject.SetActive(kill && f);
            bool pf = perfect && kill && f && !dying, ptx = pf || (splash > 0 && f && !dying); if (perfTx.gameObject.activeSelf != ptx) perfTx.gameObject.SetActive(ptx);
            // 예고 빛: 퍼펙트 = 진한 노랑, 파편 대상 = 옅은 노랑, 그냥 처치 = 흰빛. 켜지는 순간 punch로 번쩍
            if (punch > 0) punch = Mathf.Max(0, punch - dt * 3.5f);
            { bool sp2 = splash > 0 && f && !dying && !pf; float ap = .5f + .5f * Mathf.Sin(Time.time * 6f); Color ac; float aa;
              if (pf) { ac = Gfx.Hex(0xffd84a); aa = Mathf.Lerp(.45f, .75f, ap); }
              else if (kill && f && !dying) { ac = Color.Lerp(Pal.Ivory, Color.white, .5f); aa = Mathf.Lerp(.22f, .4f, ap); }
              else if (sp2) { ac = Gfx.Hex(0xffe9a0); aa = Mathf.Lerp(.16f, .3f, ap); }
              else { ac = Color.white; aa = 0; }
              aa = Mathf.Min(1, aa + punch * .6f); aura.color = new Color(ac.r, ac.g, ac.b, aa); }
            if (!pf && splash > 0 && f && !dying) { if (!perfTx.gameObject.activeSelf) perfTx.gameObject.SetActive(true); if (perfKey != splash) { perfKey = splash; Gfx.SetText(perfTx, "파편 " + splash); } perfTx.transform.localScale = Vector3.one * (.8f + .3f * punch); perfTx.transform.localPosition = new Vector3(0, .9f, -.12f); var sc2 = Gfx.Hex(0xffe9a0); sc2.a = .85f; perfTx.color = sc2; }
            else if (pf && perfKey != -1) { perfKey = -1; Gfx.SetText(perfTx, "퍼펙트!"); }   // 글자는 바뀔 때만 (매 프레임 문자열 할당·메시 재생성 방지)
            if (pf) { float pp = .5f + .5f * Mathf.Sin(Time.time * 7f); perfTx.transform.localScale = Vector3.one * (1f + .08f * pp + .35f * punch); perfTx.transform.localPosition = new Vector3(0, .92f + .03f * pp, -.12f); var pc = Gfx.Hex(0xffd84a); pc.a = Mathf.Lerp(.75f, 1f, pp); perfTx.color = pc; }

            // 아이들
            float sp = (f ? 1f : .7f) * (frozen ? 0 : 1) * (shownCd == 2 ? 1.25f : 1f), amp = f ? 1f : .5f;
            T += dt * sp; float tt = T + ph;
            Vector2 off = Vector2.zero, sc = Vector2.one; float rot = 0;
            Idle(dt, tt, amp, ref off, ref sc, ref rot);
            if (fIdle == null || fIdle.Length == 1) { off = Vector2.zero; sc = Vector2.one; rot = 0; }   // 정지 그림은 아이들 흔들림 없이 가만히 (사용자 2026-12-19)

            // 예고 (B10)
            bool wind = armed && f && !frozen; float pulse = 0;
            if (wind)
            {
                rot += -6f; off.y += .05f; off.x += (Mathf.PerlinNoise(Time.time * 40, ph) - .5f) * .02f; off.y += (Mathf.PerlinNoise(ph, Time.time * 40) - .5f) * .02f;
                pulse = .5f + .5f * Mathf.Sin(Time.time * 12.5f);
            }
            if (kill && f && !frozen) { jt += dt; if (jt > .05f) { jt = 0; jx = Random.Range(-.015f, .015f); } off.x += jx; }
            // 특수 행동(소환·회복·방해·도주)이 다음 적 턴: 배지가 통통 뛰고 머리 위 표식이 까딱, 소리는 한 턴에 한 번 (사용자 2026-12-21)
            bool fr = Game.I && Game.I.S != null && Game.I.S.freeze && Rules.Ch(Game.I.S).skill == "freeze" && f;
            int rd = f && !dying && !frozen && !fr && m.cd == shownCd ? (m.sc == 1 ? 1 : shownCd == 1 ? Rules.SpecialNext(m) : 0) : 0;
            if (rd > 0 && spReady == 0 && Game.I && Time.time - spAlertT > .6f) { spAlertT = Time.time; Game.I.sfx.Play("special_ready"); }
            spReady = rd; spHop = Mathf.Sin((Time.time % .6f) / .6f * Mathf.PI); spSq = (1 - spHop) * (1 - spHop); spSq *= spSq;
            Color gc = teleKind == 2 ? Pal.Green : teleKind == 3 ? Pal.Violet : Pal.Red;
            float ga = wind ? Mathf.Lerp(.25f, .6f, .5f + .5f * Mathf.Sin(Time.time * 10.5f)) * (t == "bomb" ? 1.2f : 1) : 0;
            if (t == "priest" && !wind && f) { gc = Pal.Green; ga = Mathf.Lerp(.2f, .5f, .5f + .5f * S(tt, 2.6f)); }
            if (spReady > 0 && !wind) { gc = SpecialCol(spReady); ga = Mathf.Lerp(.2f, .55f, spHop); }
            if (hurtJit > 0) ga = Mathf.Max(ga, hurtJit);
            glow.color = new Color(gc.r, gc.g, gc.b, ga);
            bool bg = spReady > 0 || wind && teleKind != 0; bang.gameObject.SetActive(bg);
            if (bg)
            {
                int key = spReady > 0 ? 10 + spReady : teleKind; if (bangKey != key) { bangKey = key; Gfx.SetText(bang, key == 2 || key == 12 ? "+" : key == 14 ? "$" : "!"); }
                if (spReady > 0) { var sc0 = SpecialCol(spReady); bang.color = Color.Lerp(sc0, Color.white, .35f * spHop); bang.transform.localPosition = new Vector3(0, size * .5f + .75f + .16f * spHop, 0); bang.transform.localScale = new Vector3(1 + .2f * spSq - .08f * spHop, 1 - .18f * spSq + .14f * spHop, 1); }
                else { bang.color = gc; bang.transform.localPosition = new Vector3(0, size * .5f + .75f + .05f * Mathf.Sin(Time.time * 14), 0); bang.transform.localScale = Vector3.one; }
            }
            // 배지 색
            if (f) BadgeColors(pulse, fr);

            if (fIdle != null && fIdle.Length > 1) { sc = Vector2.one; rot = 0; off = new Vector2(Gfx.SnapTexel(off.x), Gfx.SnapTexel(off.y)); }   // 스틸(1프레임)은 예전처럼 숨쉬기·스쿼시   // 픽셀: 움직임은 프레임이, 흔들림은 텍셀 단위로
            pivot.localPosition = new Vector3(off.x, off.y + liftY, 0); pivot.localScale = new Vector3(sc.x * bloat, sc.y * bloat, 1); pivot.localEulerAngles = new Vector3(0, 0, rot + extraRot);
            // 프레임 선택
            if (blinkLeft > 0) blinkLeft -= dt; else { nextBlink -= dt * (frozen ? 0 : 1); if (nextBlink <= 0) { nextBlink = Random.Range(2.5f, 5f); blinkLeft = .1f; } }
            Sprite want;
            if (fIdle != null)
            {
                animT += dt * (frozen ? 0 : 1); if (hitLeft > 0) hitLeft -= dt;
                if (deadT >= 0) deadT += dt;
                bool shock = kill && f && !frozen && fShock != null;   // 확정 처치 예고 중: 놀람 루프
                var set = deadT >= 0 ? fDead : hitLeft > 0 && fHit != null ? fHit : shock ? fShock : wind ? fWind : fIdle;
                want = set == fDead ? set[Mathf.Min(set.Length - 1, (int)(deadT * 10))]
                     : set == fHit ? set[Mathf.Min(set.Length - 1, (int)((.3f - hitLeft) * 10))]
                     : set[(int)((animT + ph) * (set == fShock ? 10 : wind ? 8 : 6)) % set.Length];
            }
            else want = wind ? sWind : blinkLeft > 0 ? sBlink : sIdle;
            if (spr.sprite != want) spr.sprite = tintSpr.sprite = flash.sprite = want;
            float fa = Mathf.Max(flashA, shine);
            flash.color = new Color(1, 1, 1, fa); tintSpr.color = new Color(tintC.r, tintC.g, tintC.b, tintA + bombTint);
            if (badgePunch > 0) badgePunch -= dt;
        }
        float shine, bombTint;
        int spReady; float spHop, spSq; static float spAlertT = -9;   // 특수 행동 예고 (사용자 2026-12-21: 더 잘 보이게)

        void SetBar(SpriteRenderer sr, float k) { float w = Mathf.Max(.04f, k * 1.1f); sr.size = new Vector2(w, .12f); sr.transform.localPosition = new Vector3(-.55f + w / 2, 0, 0); }

        public void Punch() { badgePunch = .2f; StartCoroutine(Tw.Run(.2f, Ease.OutBack, k => cdT.localScale = Vector3.one * Mathf.LerpUnclamped(1.25f, 1, k), this)); }
        public void HpDropped() { trailHold = .4f; }

        public static Color SpecialCol(int sp) => sp == 1 ? Pal.Violet : sp == 2 ? Pal.Green : sp == 4 ? Pal.Gold : Color.Lerp(Pal.Violet, Pal.Red, .55f);   // 소환 보라 · 회복 초록 · 방해 자홍 · 도주(황금 고블린) 금색
        void BadgeColors(float pulse, bool fr)
        {
            Color ring = fr ? Pal.Blue : shownCd >= 3 ? Pal.Mute : shownCd == 2 ? Pal.Gold : Pal.Red; Color txt = ring;
            bool red = shownCd <= 1 && !fr && teleKind != 0 && armed;
            int sp = m != null && !dying && !fr ? Rules.SpecialNext(m) : 0;   // 특수 행동 차례면 그 색 (마지막 턴엔 속까지)
            if (sp > 0) { var sc = SpecialCol(sp); txt = Color.Lerp(sc, Pal.Ink, .35f); cdB.color = sc; cdFill.color = sc; cdTx.color = Pal.Ivory; }
            else { cdB.color = cdFill.color = red ? Pal.Red : ring; cdTx.color = (ring == Pal.Gold || ring == Pal.Mute) && !red ? Pal.Abyss : Pal.Ivory; }   // 밝은 원엔 어두운 숫자
            if (spReady > 0) { var sc1 = SpecialCol(spReady); cdB.color = cdFill.color = Color.Lerp(sc1, Color.white, .4f * spHop); cdT.localPosition = new Vector3(Layout.BadgeDX, .5f + .12f * spHop, 0); if (badgePunch <= 0) cdT.localScale = new Vector3(1.1f + .2f * spSq - .06f * spHop, 1.1f - .16f * spSq + .12f * spHop, 1); }
            else { cdT.localPosition = new Vector3(Layout.BadgeDX, .5f, 0); cdT.localScale = Vector3.one * (red ? 1f + .15f * pulse : cdT.localScale.x > 1.01f && badgePunch > 0 ? cdT.localScale.x : 1f); }
            atkT.localScale = Vector3.one * (armed ? 1.2f : 1f);
            runeT.localPosition = new Vector3(Layout.BadgeDX + (runeShake ? Mathf.Sin(Time.time * 50) * .04f : 0), -.35f, 0);
            if (shownRune > 0 || shownBan > 0) { curseGlow.color = new Color(1, 1, 1, Mathf.Lerp(.35f, .9f, .5f + .5f * Mathf.Sin(Time.time * 3.9f)) * .6f); }
            else curseGlow.color = new Color(1, 1, 1, 0);
        }

        // ── 성격별 아이들 (B09) ──
        float S(float tt, float period) => Mathf.Sin(tt * 6.2832f / period);
        void Idle(float dt, float tt, float amp, ref Vector2 off, ref Vector2 sc, ref float rot)
        {
            evT -= dt; if (evLeft > 0) evLeft -= dt;
            switch (t)
            {
                case "slime": { float s = .5f + .5f * S(tt, 1.6f); sc = new Vector2(1 + .06f * s * amp, 1 - .08f * s * amp); if (evT < 0) { evT = Random.Range(4f, 6f); evLeft = .25f; } if (evLeft > 0) off.y += .08f * amp * Mathf.Sin((1 - evLeft / .25f) * 3.14f); break; }
                case "bat": { off.y = .12f + .07f * amp * S(tt, .9f); sc.x = 1 - .18f * amp * (.5f + .5f * S(tt, .22f)); rot = 3 * amp * S(tt, 1.7f); break; }
                case "goblin": { off.x = .03f * amp * S(tt, 1.1f); rot = 4 * amp * S(tt, 1.1f); if (evT < 0) { evT = Random.Range(3f, 5f); evLeft = .12f; } if (evLeft > 0) sc.y = 1.06f; break; }
                case "imp": { jt -= 0; if (Time.frameCount % 5 == 0) { jx = Random.Range(-.02f, .02f); jy = Random.Range(-.01f, .02f); } off = new Vector2(jx, jy * amp + .06f * amp * Mathf.Max(0, S(tt, .35f))); break; }
                case "skel": { rot = 1.5f * amp * S(tt, 2.4f); if (evT < 0) { evT = 3f; evLeft = .18f; } if (evLeft > 0) off.x = .025f * Mathf.Sin(evLeft / .18f * 18.8f); shine = Mathf.Max(0, 1 - Mathf.Abs(((tt % 5f) - 2.5f) / .2f)) * .18f; break; }
                case "rune": { float s = .5f + .5f * S(tt, 3.2f); float k = 1 + .03f * s * amp; sc = new Vector2(k, k); break; }
                case "split": { float s = .5f + .5f * S(tt, .7f); sc.x = 1 + .05f * s * amp; if (evT < 0) { evT = 3f; evLeft = .6f; } if (evLeft > 0) { float u = 1 - evLeft / .6f; Vector2 a = new Vector2(1.12f, .9f); float k = u < .33f ? 1 : Ease.OutElastic((u - .33f) / .67f); sc = Vector2.LerpUnclamped(a, sc, k); } break; }
                case "slimelet": off.y = .05f * amp * Mathf.Max(0, S(tt + (twin ? .25f : 0), .5f)); break;
                case "orc": { float per = shownCd >= 3 ? 2.8f : shownCd == 2 ? 2f : 1.4f; sc.y = 1 + .04f * amp * (.5f + .5f * S(tt, per)); if (evT < 0 && blend > .5f && !frozen) { evT = 5f; for (int i = 0; i < 2; i++) BoardView.I.Spark(Center + new Vector3(i == 0 ? -.15f : .15f, .1f, -.2f), new Vector2(i == 0 ? -.3f : .3f, .35f), new Color(1, 1, 1, .5f), .22f, .8f, 0, false); } break; }
                case "priest":
                    { off.y = .04f + .04f * amp * S(tt, 2.6f); sparkT -= dt; if (sparkT < 0 && !frozen) { sparkT = 1f; BoardView.I.Spark(Center + new Vector3(Random.Range(-.3f, .3f), -.1f, -.2f), new Vector2(0, .4f), Pal.Green, .1f, 1.1f, 0, true, true); } break; }
                case "hexer": { off.x = .05f * amp * S(tt, 2f); rot = 5 * amp * S(tt, 2f); sparkT -= dt; if (sparkT < 0 && !frozen) { sparkT = .5f; BoardView.I.Spark(Center + new Vector3(Random.Range(-.3f, .3f), .1f, -.2f), new Vector2(0, .25f), Pal.Violet, .09f, 1f, 0, true, true); } break; }
                case "bomb":
                    {
                        float iv = shownCd >= 4 ? 1.2f : shownCd == 3 ? .9f : shownCd == 2 ? .6f : .3f; float u = (T % iv) / iv; sc = Vector2.one * (1 + .06f * (1 - u) * (1 - u) * (shownCd <= 4 ? 1 : 0) * amp);
                        if (u < dt / iv + .0001f && shownCd <= 2 && blend > .5f && !frozen && Time.time - lastTick > .15f) { lastTick = Time.time; Game.I.sfx.Play("bomb_tick"); }
                        bombTint = shownCd <= 3 ? (4 - shownCd) * .133f : 0; if (blend < .5f) bombTint = 0;
                        sparkT -= dt; if (sparkT < 0 && !frozen) { sparkT = .083f; BoardView.I.Spark(transform.position + new Vector3(size * .34f, size * .84f, -.2f), new Vector2(Random.Range(-.3f, .3f), Random.Range(.3f, .9f)), Pal.Ember, .1f, .35f, 0, true, true); }
                        break;
                    }
                case "lich":
                    {
                        off.y = .12f + .09f * amp * S(tt, 3f);
                        for (int i = 0; i < 3 && orbs != null; i++) { float a = tt * 6.2832f / 2.4f + i * 2.094f; float cs = Mathf.Cos(a), sn = Mathf.Sin(a); var o = orbs[i]; o.transform.localPosition = new Vector3(cs * .75f * size / 1.25f, size * .5f + sn * .3f + off.y, 0); o.sortingOrder = sn > 0 ? 21 : 25; float sa = sn > 0 ? .65f : 1; o.color = new Color(1, 1, 1, sa); o.transform.localScale = Vector3.one * (sn > 0 ? .26f : .36f); }
                        if (evT < 0) { evT = 6f; BoardView.I.Spark(transform.position + new Vector3(size * .39f, size * .52f, -.2f), Vector2.zero, Pal.Ivory, .4f, .25f, 0, true, true); }
                        break;
                    }
                default: sc.y = 1 + .02f * S(tt, 2.4f); break;
            }
        }
        float lastTick;
    }
}
