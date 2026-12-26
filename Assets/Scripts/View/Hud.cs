// W-ui: 전투 HUD (상단 바·호버 카드·유물 아이콘 줄·주사위 상자·플레이어 패널·행동 버튼). 월드 스페이스 SpriteRenderer + TextMesh, 히트 판정은 직접.
// 계약: docs/architecture.md "Hud". 오버레이(타이틀·보상·결과·규칙·도감)는 Overlays.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    // 정보 카드 한 장 (HUD 호버 / 도감 공용): 큰 그림 + 이름 + 수치 줄 + 설명. center는 카드 중심.
    public class CardView
    {
        public Transform t; SpriteRenderer art, disc; TextMesh name, stats, desc, letter; float width, fit;
        // ay = 그림 중심 y (카드 중심 기준), 나머지 줄은 같이 내려간다. fit = 그림 최대 크기
        bool parch;   // 양피지 카드: 진한 잉크 글자 (전투 호버 카드)
        public CardView(Transform parent, Vector2 center, float width, int order, float ay = 2.2f, float fit = 1.6f, bool parch = false)
        {
            this.width = width; this.fit = fit; this.parch = parch; t = Gfx.Go("card", parent, center).transform; float d = ay - 2.2f;
            art = Gfx.Spr(t, null, Color.white, order, new Vector3(0, ay, 0), "art");
            disc = Ui.Disc(t, 1.3f, Pal.Gold, order, new Vector3(0, ay, 0), "disc");
            letter = Gfx.Text(t, "", .8f, Pal.Pip, order + 1, new Vector3(0, ay, 0));
            // 이름 36 · 12 · 수치 24 · 20 · 설명 24 (Ds)
            name = parch ? Gfx.Text(t, "", Ds.T36, Ui.InkDark, order, new Vector3(0, 1.1f + d, 0)) : Gfx.TextS(t, "", Ds.T36, Pal.Ink, order, new Vector3(0, 1.1f + d, 0));
            stats = Gfx.Text(t, "", Ds.T24, parch ? Ui.InkMute : Pal.Mute, order, new Vector3(0, .68f + d, 0));
            desc = Gfx.Text(t, "", Ds.T24, parch ? Ui.InkDark : Pal.Ink, order, new Vector3(-width / 2, .36f + d, 0), TextAnchor.UpperLeft);
            descTop = .36f + d;
        }
        float descTop; public float maxDescH = 99, DescBottom;   // DescBottom = 설명 마지막 줄 아래 (카드 중심 기준 y)
        public void Show(string title, string st, string ds, string artKey, Color tint, string let)
        {
            bool px = PxArt.Show(art, artKey, fit) || !string.IsNullOrEmpty(artKey) && PxArt.Show(art, "mon_" + artKey, fit);   // 픽셀 그림 먼저
            var sp = px ? art.sprite : string.IsNullOrEmpty(artKey) ? null : (Gfx.Art(artKey) ?? Gfx.Art("mon_" + MonsterView.ArtOf(artKey)));
            art.sprite = sp; art.enabled = sp != null; disc.enabled = sp == null; letter.gameObject.SetActive(sp == null);
            if (sp != null && !px) { var b = sp.bounds.size; art.transform.localScale = Vector3.one * (fit / Mathf.Max(b.x, b.y)); }
            else { disc.color = tint; Gfx.SetText(letter, let ?? "?"); }
            Ui.Set(name, Ui.Fit(title ?? "", Ds.T36, width + .3f)); Ui.Set(stats, Ui.Fit(st ?? "", Ds.T24, width + .1f)); var dd = Ui.Desc(ds); if (parch) dd = dd.Replace(Ui.NumHex, "#9a4a1c").Replace(Ui.NoteHex, "#8a7258");   // 금색 숫자는 양피지에서 안 읽힌다
            DescBottom = descTop - Ui.DescFit(desc, dd, width, maxDescH);
        }
    }

    public partial class Hud : MonoBehaviour
    {
        public static float AutoClick = -1;   // QA: 0 이상이면 클릭 대기 오버레이가 그 초 뒤 자동 진행
        public event Action<float> OnReroll; public event Action OnEnd, OnFreeze, OnHelp;   // OnReroll(누른 시간)
        public bool Modal => ov != null && ov.Open;     // 오버레이가 떠 있으면 true — Game이 R/E/F·주사위 입력을 막는 데 쓸 것
        public static readonly string[] FloorNames = { "지하 입구", "해골 회랑", "룬 공방", "저주의 예배당", "화약고", "리치의 옥좌",
            "검은 탑 문턱", "궁수의 계단", "봉인의 서고", "마녀의 부엌", "굶주린 감방", "검은 서의 방",
            "심연의 문", "망령 회랑", "사슬 감옥", "룬 기사단 묘", "꺼진 연회장", "눈먼 왕의 옥좌" };
        public static string FloorTag(int stage) => Rules.Endless(stage) ? "무한 탑 " + (stage + 1) + "층" : (stage / 6 + 1) + "막 " + (stage % 6 + 1) + "층";   // 왼쪽 칩은 막·층만, 이름은 가운데 (사용자 2026-12-20)
        public static string FloorName(int stage) => Rules.Endless(stage) ? (stage % 6 == 5 ? Rules.MON[Rules.Stage(stage).boss].name + "의 메아리" : "끝없는 탑") : FloorNames[Mathf.Clamp(stage, 0, FloorNames.Length - 1)];
        const int O = 70;

        Overlays ov; State S; bool hub;
        Transform rTop, rBattle, rBack;
        readonly List<Btn> btns = new List<Btn>();
        Btn bReroll, bFreeze, bEnd, bSound, bHelp, bCodex, bBag, bSpeed;
        TextMesh speedTxt;
        static string SpeedLabel() => "×" + Game.AnimSpeed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        class Hot { public Rect r; public string t, s, d, art, letter; public Color tint = Pal.Gold; public bool on = true, battle = true; }
        readonly List<Hot> hots = new List<Hot>();
        Hot AddHot(Vector2 c, Vector2 sz, string t, string s, string d, bool battle = true) { var h = new Hot { r = new Rect(c - sz / 2, sz), t = t, s = s, d = d, battle = battle }; hots.Add(h); return h; }

        // top bar
        TextMesh floorTxt, turnA, turnOld, scrapTxt; Ui.Box scrapBox; Transform scrapIcon; static readonly Vector3 TurnAt = (Vector3)Layout.TurnChip + Ds.At(Ds.ChipS1Face, Ds.T24);
        TextMesh stageTxt;
        readonly TextMesh[] phTxt = new TextMesh[4]; SpriteRenderer phHl; float hlX; int phIdx = -2; bool enemyPh;
        const float PhStep = .66f;   // 단계 칸 간격: 리본 그림 안쪽 면(2.72u) 안에 4칸
        SpriteRenderer soundSlash;
        // info card
        Transform cardG; CardView card;
        string tipKey; bool tipDirty; float noHover = 1; Vector2 lastM; float boardT; string bT, bS, bD, bA;
        // relic rack
        // 유물 개수 제한 없음 (사용자 2026-12-21): 오른쪽 위 세로 6칸, 7개·13개부터 왼쪽에 둘째·셋째 줄(18칸까지), 더 많으면 "+N" (전부는 가방에서)
        const int RkSlots = 18, RkCol = 6; const float RkColW = 1.1f;   // 유물 판 그림 폭
        const float RkIcon = .34f;   // 유물 칸 안쪽 면 높이 (.44 x .34) 안에 들어가게
        static Vector3 RkPos(int i) => new Vector3(Layout.RelicIconX - (i / RkCol) * RkColW, Layout.RelicRow0Y - (i % RkCol) * Layout.RelicRowH, 0);
        int RkCols => Mathf.Clamp((relicCount + RkCol - 1) / RkCol, 1, RkSlots / RkCol);   // 지금 쓰는 줄 수
        float RkNameX => Layout.RelicIconX - (RkCols - 1) * RkColW - .5f;   // 발동 이름은 가장 왼쪽 줄의 왼쪽에
        Ui.Box rkPlate2, rkPlate3; TextMesh rkMore;
        readonly Transform[] rkTile = new Transform[RkSlots], rkEmpty = new Transform[RkSlots]; readonly SpriteRenderer[] rkGlow = new SpriteRenderer[RkSlots]; readonly TextMesh[] rkName = new TextMesh[RkSlots];
        readonly float[] rkPulse = new float[RkSlots]; readonly Hot[] rkHot = new Hot[RkSlots]; readonly string[] rkId = new string[RkSlots]; int relicCount;
        // log (가방 창에서만 보인다)
        readonly string[] logS = new string[12];
        // player
        SpriteRenderer pArt, pFb; TextMesh pLet, pName, pHp, blockT, incT, curseT; Ui.Box blockB, incB, curseB; SpriteRenderer hpG, hpR, hpH; TextMesh pHeal; float dispHp, lossHp = 0, hpMax = 1, healHp = 0; Hot hotCurse, hotInc, hotBlock, hotPlayer;
        string portraitFor;
        // buttons
        readonly SpriteRenderer[] rrOn = new SpriteRenderer[3], rrOff = new SpriteRenderer[3], fzOn = new SpriteRenderer[3], fzKill = new SpriteRenderer[3], fzOff = new SpriteRenderer[6];
        TextMesh fzLab, fzKey, endHint, endLab, rrTag, rrLab, rrKey, luckT; SpriteRenderer rrSeal, gaMark, gaHiL, gaHiR; Hot hotRr, hotFz, hotEnd, hotLuck;
        Transform gaG, luckG; const float GaW = 2.0f, GaX = .05f; float gaK = .5f, gaKeep; public float QaHold = -1;   // 던지기 게이지 (QaHold: 스크린샷용 강제 누름 시간)
        // log/stat
        int totalTurns; bool bannerAnim;
        // 업적 (대장간 상단 버튼 + 해금 알림)
        Transform rHub; Btn bAch; TextMesh achLbl; bool toasting; Hot achHot;
        // 퍼펙트 콤보 카운터 (전투 화면 오른쪽): 상자 없이 큰 숫자만 — 퍼펙트마다 금빛 불씨가 날아와 쾅 박히고, 끊기면 부서져 떨어진다 (사용자 2026-12-22)
        Transform pfG, pfNumT; TextMesh pfNum, pfX, pfLbl; readonly TextMesh[] pfOl = new TextMesh[4]; SpriteRenderer pfGlow; Hot pfHot;
        int pfShown, pfStage = -1, pfGen; State pfS; float pfSlam, pfFlash, pfAge; bool pfOuting;
        public static readonly Vector2 PfPanel = new Vector2(8.3f, -.95f), PfSize = new Vector2(1.9f, 1.9f);
        public static Vector3 PfAnchor => new Vector3(PfPanel.x, PfPanel.y + .25f, 0);   // 퍼펙트 불씨가 날아올 자리 (BoardView)

        // ───────────────────────── Build ─────────────────────────
        public void Build()
        {
            transform.localPosition = new Vector3(0, 0, -2);
            rTop = Gfx.Go("top", transform).transform; rBattle = Gfx.Go("battle", transform).transform;
            rBack = Gfx.Go("back", transform, new Vector3(0, 0, 2.2f)).transform;   // 3D 주사위 뒤 (방어칸 아래)
            BuildTop(); BuildInfo(); BuildCalc(); BuildRelics(); BuildDiceBox(); BuildPlayer(); BuildButtons(); BuildAch(); BuildPerfect();
            ov = gameObject.AddComponent<Overlays>(); ov.Init(this);
            soundSlash.enabled = Sfx.Muted;   // 음소거 상태는 Sfx 한 곳에서 (AudioListener.volume도 Sfx가 맞춘다)
        }

        TextMesh Chip(Transform p, Vector2 c, Vector2 sz, string s, float fs, Color col, out Ui.Box box, Vector3 face = default)
        {
            box = Ui.Skin(Ui.MakeBox(p, sz, Ui.WoodDark, Ui.Stone, O, c), false);
            return Gfx.TextS(p, s, fs, col, O + 3, (Vector3)c + Ds.At(face, fs));
        }

        void BuildTop()
        {
            Ui.AtlasSpr(rTop, "topbar_rail_empty", O - 2, new Vector3(0, 4.77f, 0), "bar");   // 통짜 아틀라스 위 바 (칩·판은 따로 얹는다)
            Ui.Box b; floorTxt = Chip(rTop, Layout.FloorChip, Layout.FloorChipSize, FloorTag(0), Ds.T24, Pal.Gold, out b, Ds.ChipLFace); Ui.ArtBox(b, "chip_l");
            // 런 타이머: 층 칩 바로 아래 작게 (위 바가 꽉 차서 바 밖, 보드·호버 카드보다 위)
            clockTxt = Gfx.Text(rBattle, "", Ds.T24, new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, .7f), O + 3, new Vector3(Layout.FloorChip.x - 1.55f, 4.32f, 0), TextAnchor.MiddleLeft, "clock");
            AddHot(new Vector2(Layout.FloorChip.x - 1.0f, 4.32f), new Vector2(1.2f, .3f), "런 시간", "이번 런", "출정부터 흐른 시간. 막을 깰 때마다 그 막에 걸린 시간을 보여 준다. 대장간·일시 정지 중엔 멈춘다.");
            Chip(rBattle, Layout.TurnChip, Layout.TurnChipSize, "", Ds.T24, Pal.Ink, out b); Ui.ArtBox(b, "chip_s1");
            turnA = Gfx.TextS(rBattle, "1턴", Ds.T24, Pal.Ink, O + 3, TurnAt); turnOld = Gfx.TextS(rBattle, "", Ds.T24, Pal.Mute, O + 3, TurnAt);
            Ui.Set(turnOld, ""); turnOld.color = new Color(1, 1, 1, 0);
            scrapTxt = Chip(rTop, Layout.ScrapChip, Layout.ScrapChipSize, "0", Ds.T24, Pal.Ember, out scrapBox); Ui.ArtBox(scrapBox, "chip_s2");
            scrapTxt.transform.localPosition = new Vector3(Layout.ScrapChip.x + .18f, Layout.ScrapChip.y, 0) + Ds.At(Ds.ChipS2Face, Ds.T24);
            scrapIcon = Ui.Diamond(rTop, .18f, Pal.Ember, O + 3, new Vector3(Layout.ScrapChip.x - .34f, Layout.ScrapChip.y, 0)).transform;
            AddHot(Layout.ScrapChip, Layout.ScrapChipSize, "쇠조각", "이번 런 보유량", "처치·퍼펙트·층 돌파로 모은다. 쉼터의 황금마차에서 물건을 사고, 대장장이에게 이번 런 주사위의 눈을 새기는 데 쓴다.", false);

            // 스테이지 이름 (예전 증원 대기열 자리, 사용자 2026-12-20: 증원 정보는 뺀다)
            Ui.AtlasSpr(rBattle, "title_plate", O, new Vector3(-.01f, 4.99f, 0), "titlePlate");   // 크림 제목판: 글자는 어두운 잉크
            stageTxt = Gfx.Text(rBattle, FloorName(0), Ds.T24, Ui.InkDark, O + 3, new Vector3(-.01f, 4.99f, 0) + Ds.At(Ds.StageTitle, Ds.T24));
            BuildBossBar(rBattle);   // 보스 체력바 (View/BossBar.cs)

            // 단계 리본
            var pr = Layout.PhaseRibbon; Ui.AtlasSpr(rBattle, "phase_ribbon", O, new Vector3(4.59f, 5.0f, 0), "ribbon");   // 크림 리본
            phHl = Gfx.Spr(rBattle, Ui.Cut(true), Ui.InkAccent, O + 3, new Vector3(pr.x - 1.5f * PhStep, pr.y, 0), "hl"); phHl.drawMode = SpriteDrawMode.Sliced; phHl.size = new Vector2(.64f, .28f);
            string[] ph = { "굴리기", "배치", "공격", "적 턴" };
            for (int i = 0; i < 4; i++) phTxt[i] = Gfx.Text(rBattle, ph[i], Ds.T12, Ui.InkMute, O + 4, new Vector3(pr.x + (i - 1.5f) * PhStep, pr.y, 0));
            hlX = pr.x - 1.5f * PhStep;

            // 소리/도움말/도감
            bSound = IconBtn(Layout.SoundBtn, "sound"); bHelp = IconBtn(Layout.HelpBtn, "help"); bCodex = IconBtn(Layout.CodexBtn, "codex");
            for (int i = 0; i < 3; i++) Ui.Rect(bSound.root, new Vector2(.05f, .1f + i * .09f), Pal.Ink, O + 4, new Vector3(-.12f + i * .1f, -.08f + (.1f + i * .09f) / 2 - .04f, 0));
            soundSlash = Ui.Rect(bSound.root, new Vector2(.4f, .045f), Pal.Red, O + 6, default); soundSlash.transform.localEulerAngles = new Vector3(0, 0, 45); soundSlash.enabled = false;
            bSound.click = () => { bool m = !Sfx.Muted; if (Game.I && Game.I.sfx) Game.I.sfx.SetMuted(m); soundSlash.enabled = Sfx.Muted; };   // 예전엔 AudioListener.volume과 dk_mute를 따로 들고 있어 어긋날 수 있었다
            Gfx.TextS(bHelp.root, "?", Ds.T36, Pal.Ink, O + 4, default); bHelp.click = () => { OnHelp?.Invoke(); OpenHelp(); };
            for (int i = 0; i < 3; i++) Ui.Rect(bCodex.root, new Vector2(.3f, .06f), Pal.Ink, O + 4, new Vector3(0, .1f - i * .1f, 0));
            bCodex.click = OpenCodex;
            bBag = new Btn(rBattle, Layout.BagBtn, IconSize, Ui.WoodDark, Ui.Stone, O, "bag"); Ui.ArtBox(bBag.box, "icon_btn"); btns.Add(bBag); bBag.enabled = CanBag; bBag.click = OpenBag;
            Ui.Rect(bBag.root, new Vector2(.26f, .2f), Pal.Ink, O + 4, new Vector3(0, -.05f, 0)); Ui.Rect(bBag.root, new Vector2(.12f, .05f), Pal.Ink, O + 4, new Vector3(0, .1f, 0)); Ui.Rect(bBag.root, new Vector2(.04f, .1f), Pal.Ink, O + 4, new Vector3(-.06f, .06f, 0)); Ui.Rect(bBag.root, new Vector2(.04f, .1f), Pal.Ink, O + 4, new Vector3(.06f, .06f, 0));
            // 공격 연출 배속 (사용자 2026-12-25): 누를 때마다 ×1 → ×1.5 → ×2 → ×3. 판 안쪽 면(.36)에 맞게 두 줄 작은 글자
            bSpeed = new Btn(rBattle, Layout.SpeedBtn, IconSize, Ui.WoodDark, Ui.Stone, O, "speed"); Ui.ArtBox(bSpeed.box, "icon_btn"); btns.Add(bSpeed);
            Gfx.TextS(bSpeed.root, "배속", Ds.T12, Pal.Ink, O + 4, new Vector3(0, .07f, 0));
            speedTxt = Gfx.TextS(bSpeed.root, SpeedLabel(), Ds.T12, Pal.Ink, O + 4, new Vector3(0, -.08f, 0));
            bSpeed.click = () => { Game.NextAnimSpeed(); speedTxt.text = SpeedLabel(); };
            AddHot(Layout.SpeedBtn, IconSize, "연출 배속", "×1 / ×1.5 / ×2 / ×3", "공격·적 턴 연출 속도. 누를 때마다 바뀌고 다음 판에도 남는다. 연출 중 화면을 누르고 있으면 더 빨라진다.");
            AddHot(Layout.BagBtn, IconSize, "가방 [Tab]", "", "유물 목록, 콤보표, 전투 기록을 한 창에서 본다.");
            AddHot(Layout.SoundBtn, IconSize, "소리", "켜기 / 끄기", "효과음을 끄거나 켠다.", false);
            AddHot(Layout.HelpBtn, IconSize, "규칙·족보 [F1]", "", "조작법과 족보(콤보) 배수표, 맵 규칙을 본다.", false);
            AddHot(Layout.CodexBtn, IconSize, "도감", "", "몬스터와 유물 목록을 본다.", false);
        }
        void BuildAch()   // 대장간에서만 보이는 업적 버튼 (이름 칩과 쇠조각 칩 사이)
        {
            rHub = Gfx.Go("hubOnly", transform).transform; rHub.gameObject.SetActive(false);
            var c = new Vector2(-4.21f, 4.97f);   // chip_l 165x35 (홀수 칸), 이름 칩과 같은 높이
            bAch = new Btn(rHub, c, Ds.ChipL, Pal.Btn, Pal.Gold, O, "ach"); btns.Add(bAch);
            Ui.ArtBox(bAch.box, "chip_l"); bAch.enabled = () => !Modal && Game.I != null && Game.I.hub != null && !Game.I.hub.Busy && !Game.I.hub.TutorialMode;
            bAch.click = OpenAch;
            var g = Gfx.Go("cup", bAch.root, new Vector3(-.82f, 0, 0)).transform;
            Ui.Rect(g, new Vector2(.2f, .14f), Pal.Gold, O + 4, new Vector3(0, .05f, 0)); Ui.Rect(g, new Vector2(.28f, .05f), Pal.Gold, O + 4, new Vector3(0, .11f, 0));
            Ui.Rect(g, new Vector2(.04f, .08f), Pal.Gold, O + 4, new Vector3(0, -.06f, 0)); Ui.Rect(g, new Vector2(.15f, .04f), Pal.Gold, O + 4, new Vector3(0, -.11f, 0));
            achLbl = bAch.Label("업적", Ds.T24, Pal.Ink, new Vector3(.15f, 0, 0) + Ds.At(Ds.ChipLFace, Ds.T24));
            achHot = AddHot(c, Ds.ChipL, "업적", "", "퍼펙트 처치·한 방 피해·정복 기록. 보상은 없고 자랑만 남는다.", false);
        }
        void BuildPerfect()
        {
            var c = PfPanel; pfG = Gfx.Go("pfcombo", rBattle, new Vector3(c.x, c.y, 0)).transform;
            pfGlow = Gfx.GlowSpr(pfG, Pal.Gold, 2.6f, O + 2, new Vector3(0, .25f, 0));
            pfNumT = Gfx.Go("num", pfG, new Vector3(0, .25f, 0)).transform;
            var ink = Gfx.Hex(0x1a0e08);
            for (int i = 0; i < 4; i++) pfOl[i] = Gfx.Text(pfNumT, "", Ds.D96, ink, O + 5, new Vector3((i % 2 * 2 - 1) * .04f, (i / 2 * 2 - 1) * .04f, 0));   // 두꺼운 외곽선 (픽셀 폰트를 4방향으로)
            pfNum = Gfx.Text(pfNumT, "", Ds.D96, Pal.Gold, O + 6);
            pfX = Gfx.TextS(pfNumT, "×", Ds.D48, Pal.Gold, O + 6, new Vector3(-.4f, -.18f, 0), TextAnchor.MiddleRight);
            pfLbl = Gfx.Display(Gfx.TextS(pfG, "퍼펙트 콤보", Ds.T24, Pal.Ivory, O + 6, new Vector3(0, -.55f, 0)));
            pfHot = AddHot(c, PfSize, "퍼펙트 콤보", "이어진 퍼펙트 수", "남은 체력과 똑같은 피해로, 또는 주사위 눈의 순수 합이 남은 체력과 같게 처치하면 퍼펙트(눈 합이 맞으면 넘쳐도 된다). 쓰러진 적 체력의 절반이 양옆 적에게 튀고, 이어질수록 콤보가 오른다. 주사위로 넘치게 잡으면 끊기고, 층마다 0부터. 퍼펙트마다 쇠조각 = 콤보(최대 " + Rules.PerfectCap + ").");
            pfHot.on = false; pfG.gameObject.SetActive(false);
        }
        // 콤보 단계 색: 금 → 불씨 → 붉은 불꽃 → 무지개
        static Color PfTier(int n) => n >= 8 ? Color.HSVToRGB(Time.time * .6f % 1, .45f, 1) : n >= 5 ? Gfx.Hex(0xff5a3c) : n >= 3 ? Pal.Ember : Pal.Gold;
        // BoardView가 퍼펙트 처치 박자에 부른다 (n = 그 처치로 이어진 콤보)
        public void PfBump(int n) { if (pfG == null || n <= 0) return; PfSet(n, true); }
        void PfSet(int n, bool slam)
        {
            bool restart = n < pfShown; pfShown = n; pfGen++; pfOuting = false; pfAge = 0;
            pfG.gameObject.SetActive(true); pfHot.on = true; pfG.localScale = Vector3.one;
            var s = n.ToString(); Ui.Set(pfNum, s); foreach (var o in pfOl) o.text = s;
            pfX.transform.localPosition = new Vector3(-.36f * s.Length - .04f, -.18f, 0);
            Ui.Set(pfLbl, n >= 10 ? "퍼펙트 콤보!!" : n >= 5 ? "퍼펙트 콤보!" : "퍼펙트 콤보");
            if (!slam) { pfSlam = .25f; return; }
            pfSlam = 1; pfFlash = 1; var col = PfTier(n); var at = pfNumT.position;
            Gfx.Burst(at, col, 12 + 3 * Mathf.Min(n, 8), 3.2f + .3f * Mathf.Min(n, 6), .3f, .5f, .4f, O + 8);
            Gfx.Burst(at, Color.white, 6, 1.6f, .22f, .25f, 0, O + 8);
            StartCoroutine(PfRing(col, n >= 5 ? 3.4f : 2.6f, 0)); if (n >= 3) StartCoroutine(PfRing(Color.white, 2f, .06f));
            if (restart && Game.I) Game.I.Shake(.03f, .1f);
            if (Game.I && Game.I.sfx) Game.I.sfx.Play("combo_pair", 1 + .06f * Mathf.Min(n - 1, 8), .55f);
        }
        IEnumerator PfRing(Color c, float d1, float delay)
        {
            if (delay > 0) yield return Tw.Wait(delay);
            var r = Gfx.Spr(pfG, Gfx.Ring(), c, O + 7, new Vector3(0, .25f, 0), "ring"); r.sharedMaterial = Gfx.Additive();
            yield return Tw.Run(.32f, Ease.OutCubic, k => { r.transform.localScale = Vector3.one * Mathf.Lerp(.6f, d1, k); var cc = c; cc.a = .9f * (1 - k); r.color = cc; }, r);
            if (r) Destroy(r.gameObject);
        }
        // 콤보가 사라질 때: 끊김(broke) = 회색으로 금 가며 떨어짐, 새 층 = 조용히 흐려짐
        IEnumerator PfOut(bool broke)
        {
            int gen = ++pfGen; pfOuting = true; pfHot.on = false; pfShown = 0;
            if (broke) { Ui.Set(pfLbl, "콤보 끊김"); pfLbl.color = Pal.Red; Gfx.Burst(pfNumT.position, Pal.Mute, 10, 2.2f, .2f, .5f, 2f, O + 8, false); if (Game.I && Game.I.sfx) Game.I.sfx.Play("rune_shatter", .9f, .5f); }
            var p0 = pfNumT.localPosition; float dur = broke ? .7f : .35f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (gen != pfGen || !pfNumT) yield break; float k = t / dur;
                if (broke) { float jit = k < .25f ? .05f * (1 - k / .25f) : 0; pfNumT.localPosition = p0 + new Vector3(UnityEngine.Random.Range(-jit, jit), k < .25f ? 0 : -1.1f * Mathf.Pow((k - .25f) / .75f, 2), 0); pfNumT.localEulerAngles = new Vector3(0, 0, k < .25f ? 0 : -28 * (k - .25f) / .75f); }
                float a = broke ? (k < .4f ? 1 : 1 - (k - .4f) / .6f) : 1 - k; var g = Color.Lerp(Pal.Gold, Pal.Mute, broke ? Mathf.Min(1, k * 4) : 0); g.a = a;
                pfNum.color = g; pfX.color = g; foreach (var o in pfOl) { var oc = o.color; oc.a = a; o.color = oc; } var lc = pfLbl.color; lc.a = a; pfLbl.color = lc; var gc = pfGlow.color; gc.a = .3f * a * (broke ? 1 - k : 1); pfGlow.color = gc;
                yield return null;
            }
            if (gen != pfGen) yield break;
            pfG.gameObject.SetActive(false); pfNumT.localPosition = p0; pfNumT.localEulerAngles = Vector3.zero; pfLbl.color = Pal.Ivory; foreach (var o in pfOl) { var oc = o.color; oc.a = 1; o.color = oc; } pfOuting = false;
        }
        void TickPerfect(float dt)
        {
            if (pfG == null || S == null) return;
            if (S != pfS || S.stage != pfStage) { pfS = S; pfStage = S.stage; if (pfShown > 0) StartCoroutine(PfOut(false)); pfShown = 0; }   // 새 층·새 런: 0부터
            else if (!(Game.I && Game.I.resolving) && S.pchain != pfShown && !pfOuting)   // 연출이 끝난 뒤 실제 값과 맞춘다 (끊김은 여기서)
            { if (S.pchain == 0) StartCoroutine(PfOut(true)); else PfSet(S.pchain, S.pchain > pfShown); }
            if (!pfG.gameObject.activeSelf || pfOuting) return;
            pfAge += dt; pfSlam = Mathf.Max(0, pfSlam - dt * 3.4f); pfFlash = Mathf.Max(0, pfFlash - dt * 4f);
            float k = pfSlam, beat = 4.5f + .4f * Mathf.Min(pfShown, 8);
            float sc = 1 + 1.3f * k * k; if (k < .02f) sc = 1;   // 쾅: 크게 박혔다가 제자리 (쉴 때는 정확히 1배 — 픽셀 폰트 획이 고르게)
            pfNumT.localScale = Vector3.one * sc;
            float jit = k > .4f ? .07f * k : 0; pfNumT.localPosition = new Vector3(UnityEngine.Random.Range(-jit, jit), .25f + UnityEngine.Random.Range(-jit, jit), 0);
            pfNumT.localEulerAngles = new Vector3(0, 0, k > .02f ? 12 * k * Mathf.Sin(pfAge * 55) : 0);   // 박힐 때만 떨림 (쉴 때 기울이면 픽셀 글자가 깨진다)
            var tier = PfTier(pfShown); var nc = Color.Lerp(tier, Color.white, pfFlash); pfNum.color = nc; pfX.color = nc;
            var gl = tier; gl.a = .28f + .08f * Mathf.Sin(pfAge * beat) + .5f * pfFlash + .04f * Mathf.Min(pfShown, 6); pfGlow.color = gl; pfGlow.transform.localScale = Vector3.one * (2.6f + 1.4f * k);
            var lc = Color.Lerp(Pal.Ivory, tier, .35f + .25f * Mathf.Sin(pfAge * 3)); pfLbl.color = lc;
        }
        public void OpenAch() { if (!Modal) StartCoroutine(ov.Achievements()); }
        void RefreshAch() { if (achLbl != null) Ui.Set(achLbl, "업적 " + AchRules.Unlocked(Meta.D) + "/" + AchRules.All.Count); }
        IEnumerator ToastCo()
        {
            toasting = true; RefreshAch();
            while (Meta.NewAch.Count > 0)
            {
                if (Meta.NewAch.Count >= 3)   // 한꺼번에 많이 열리면 (예전 저장 소급) 한 장으로
                {
                    var names = new List<string>(); while (Meta.NewAch.Count > 0) names.Add(Meta.NewAch.Dequeue().name);
                    yield return ov.AchToast(new AchDef { name = "업적 " + names.Count + "개 달성", desc = string.Join(" · ", names) });
                }
                else yield return ov.AchToast(Meta.NewAch.Dequeue());
            }
            toasting = false; RefreshAch();
        }
        static readonly Vector2 IconSize = new Vector2(.62f, .7f);   // 아이콘 버튼 그림 (안쪽 면 .36 x .34)
        Btn IconBtn(Vector2 c, string n) { var b = new Btn(rTop, c, IconSize, Ui.WoodDark, Ui.Stone, O, n); Ui.ArtBox(b.box, "icon_btn"); btns.Add(b); return b; }

        void BuildInfo()   // 호버 중에만 보이는 카드
        {
            var c = Layout.InfoCard; cardG = Gfx.Go("hover", rBattle).transform;
            cardBox = Ui.Skin(Ui.MakeBox(cardG, Layout.InfoCardSize, Ui.Parch, Ui.Stone, O, c), true);
            Ui.StepArt(cardBox, "tip", Ui.TipSteps, Layout.InfoCardSize);
            card = new CardView(cardG, c, 3.0f, O + 4, 1.45f, 1.3f, false); card.maxDescH = 3.2f; cardG.gameObject.SetActive(false);   // 새 UI 어두운 판: 밝은 글자
        }
        Ui.Box cardBox;
        // 데미지 칩 호버: 왼쪽 패널에 족보(제목) → 기여 유물 아이콘 → 연산식 (사용자 2026-12-18)
        Transform calcG; Ui.Box calcBox; TextMesh calcTitle, calcBody; readonly List<GameObject> calcIcons = new List<GameObject>(); string calcSig;
        void BuildCalc()
        {
            var c = Layout.InfoCard; calcG = Gfx.Go("calc", rBattle).transform;
            calcBox = Ui.Skin(Ui.MakeBox(calcG, Layout.InfoCardSize, Ui.Parch, Ui.Stone, O, c), true);
            Ui.StepArt(calcBox, "tip", Ui.TipSteps, new Vector2(Layout.InfoCardSize.x, 2.2f));
            calcTitle = Gfx.Text(calcG, "", Ds.T36, Pal.Gold, O + 4, new Vector3(c.x, CalcTop - .5f, 0));   // 틀 20 · 12 · 족보 36 · 12 · 유물 44 · 12 · 식 24(줄 32) · 12 · 틀 20
            calcBody = Gfx.Text(calcG, "", Ds.T24, Pal.Ink, O + 4, new Vector3(c.x - Layout.InfoCardSize.x / 2 + .38f, CalcTop - 1.3f, 0), TextAnchor.UpperLeft);
            calcG.gameObject.SetActive(false);
        }
        bool qaHold; string calcKey; public void QaPanel(Rules.Calc r) { qaHold = r != null; if (r != null) ShowCalc("qa" + r.tag, r); else calcG.gameObject.SetActive(false); }   // QA: 마우스 없이 패널 고정
        static float CalcTop => Layout.InfoCard.y + Layout.InfoCardSize.y / 2;
        void ShowCalc(string key, Rules.Calc r)
        {
            string sig = key + r.tag + string.Join("|", r.lines) + string.Join(",", r.relics);
            calcG.gameObject.SetActive(true); cardG.gameObject.SetActive(false); tipKey = null;
            if (sig == calcSig) return; calcSig = sig;
            Ui.Set(calcTitle, r.tag);
            foreach (var g in calcIcons) Destroy(g); calcIcons.Clear();
            var c = Layout.InfoCard; const float sz = .44f, gap = .52f; const int per = 6;
            for (int i = 0; i < r.relics.Count; i++)
            {
                var pos = new Vector3(c.x + (i % per - (Mathf.Min(r.relics.Count, per) - 1) / 2f) * gap, CalcTop - 1.02f - i / per * gap, 0); var d = Rules.RelicOrBoon(r.relics[i]);
                var ico = PxArt.Icon(calcG, "relic_" + r.relics[i], sz, O + 5, pos);
                calcIcons.Add(ico != null ? ico.gameObject : Ui.LetterTile(calcG, sz, d != null ? Gfx.Hex(d.color) : Pal.Blue, Ui.First(d != null ? d.name : r.tag), O + 5, pos).gameObject);
            }
            float bodyY = CalcTop - (r.relics.Count == 0 ? .88f : 1.36f + (r.relics.Count - 1) / per * gap);
            calcBody.transform.localPosition = new Vector3(c.x - Layout.InfoCardSize.x / 2 + .32f, bodyY, 0);
            var wl = new List<string>(); foreach (var l in r.lines) wl.Add(Ui.Wrap(l, Ds.T24, Layout.InfoCardSize.x - .64f)); string body = string.Join("\n", wl); Ui.Set(calcBody, body);
            float h = Mathf.Max(2.2f, CalcTop - bodyY + Ui.DescH(body, Ds.T24, 1) + Ds.S12 + .2f);
            calcBox.Resize(new Vector2(Layout.InfoCardSize.x, h)); h = Ui.StepArt(calcBox, "tip", Ui.TipSteps, calcBox.size).y; calcBox.t.localPosition = new Vector3(c.x, CalcTop - h / 2, 0);
        }
        // 설명 길이에 맞춰 호버 카드 아래쪽을 늘인다 (위 모서리는 고정)
        void FitCard()
        {
            var c = Layout.InfoCard; float top = c.y + Layout.InfoCardSize.y / 2, bottom = c.y + card.DescBottom - Ds.S12 - .2f;   // 설명 아래 12 + 틀 20
            float h = Mathf.Max(Layout.InfoCardSize.y, top - bottom);
            cardBox.Resize(new Vector2(Layout.InfoCardSize.x, h)); h = Ui.StepArt(cardBox, "tip", Ui.TipSteps, cardBox.size).y; cardBox.t.localPosition = new Vector3(c.x, top - h / 2, 0);
        }

        void BuildRelics()
        {
            Ui.ArtBox(Ui.MakeBox(rBattle, Layout.RelicPlateSize, Ui.Wood, Ui.Stone, O, Layout.RelicPlate), "relic_plate");
            rkPlate2 = Ui.ArtBox(Ui.MakeBox(rBattle, Layout.RelicPlateSize, Ui.Wood, Ui.Stone, O - 1, Layout.RelicPlate - new Vector2(RkColW, 0)), "relic_plate");   // 첫 줄 판 뒤로
            rkPlate3 = Ui.ArtBox(Ui.MakeBox(rBattle, Layout.RelicPlateSize, Ui.Wood, Ui.Stone, O - 2, Layout.RelicPlate - new Vector2(RkColW * 2, 0)), "relic_plate");
            rkPlate2.t.gameObject.SetActive(false); rkPlate3.t.gameObject.SetActive(false);
            rkMore = Gfx.TextS(rBattle, "", Ds.T24, Pal.Gold, O + 6, RkPos(RkSlots - RkCol) + new Vector3(-.5f, .3f, 0), TextAnchor.MiddleRight, "more");   // 맨 왼쪽 줄 첫 칸의 왼쪽 위: 같은 높이에 뜨는 발동 이름과 안 겹치게
            for (int i = 0; i < RkSlots; i++)
            {
                var pos = RkPos(i); float y = pos.y;
                rkEmpty[i] = Gfx.Go("empty", rBattle, pos).transform;   // 빈칸은 판 그림의 홈 그대로
                rkTile[i] = Ui.LetterTile(rBattle, RkIcon, Pal.Gold, "", O + 4, pos); rkTile[i].gameObject.SetActive(false);
                rkGlow[i] = Gfx.Spr(rBattle, Gfx.Glow(), new Color(1, .8f, .3f, 0), O + 3, pos, "pulse"); rkGlow[i].transform.localScale = Vector3.one * 1.1f; rkGlow[i].sharedMaterial = Gfx.Additive();
                rkName[i] = Gfx.TextS(rBattle, "", Ds.T24, Pal.Gold, O + 6, pos + new Vector3(-.5f, 0, 0), TextAnchor.MiddleRight, "procName"); rkName[i].gameObject.SetActive(false);   // 발동 때 아이콘 왼쪽에 이름
                rkHot[i] = AddHot(new Vector2(pos.x, y), new Vector2(.44f, .34f), "", "", ""); rkHot[i].on = false;
            }
        }

        // 주사위 상자: 그림만 (물리·판정은 Layout.Tray/TraySize 그대로). 보라 패널 사이에서 재질이 다른 유일한 물건.
        void BuildDiceBox()
        {
            var c = Layout.Tray; int o = -30;   // 시안: 돌 틀 + 나무 테 + 양피지 바닥
            Ui.AtlasSpr(rBack, "dice_tray", o, Layout.TrayFrame, "dicebox");   // 통짜 아틀라스: 틀 + 크림 탭 + 어두운 바닥 (안쪽 면 = Layout.TraySize)
            var pool = Gfx.GlowSpr(rBack, Gfx.Hex(0xffb060, .08f), 1, o + 5, new Vector3(c.x, c.y + .05f, 0)); pool.transform.localScale = new Vector3(5.8f, 1.4f, 1);   // 주사위 밑 따뜻한 불빛 (안쪽 면 안)
            Gfx.Text(rBack, "주사위", Ds.T24, Ui.InkDark, o + 6, (Vector3)Layout.TrayFrame + Ds.At(Ds.TrayTab, Ds.T24));   // 크림 탭
        }

        void BuildPlayer()
        {
            // 통짜 아틀라스 패널: 초상 홈·하트 체력바 틀·칩 2개·방어칸·이름판까지 한 장 (Art/ui/atlas/player_panel.png). 방어칸(보드 order 0~)보다 아래에 깔림
            var pp = Layout.PlayerPanel; Ui.AtlasSpr(rBack, "player_panel", -20, pp, "panel");
            var pc = Layout.Portrait;
            pArt = Gfx.Spr(rBattle, null, Color.white, O + 3, pc, "portrait");
            pFb = Ui.Disc(rBattle, .8f, Pal.Ivory, O + 3, pc); pLet = Gfx.Text(rBattle, "", .5f, Pal.Pip, O + 4, pc);
            pName = Gfx.Text(rBattle, "", Ds.T24, Ui.InkDark, O + 4, (Vector3)pp + Ds.At(Ds.NameTab, Ds.T24));   // 크림 이름판 면 가운데
            pHp = Gfx.TextS(rBattle, "", Ds.T12, Pal.Ink, O + 7, new Vector3(Layout.HpBar.x + Layout.HpBarSize.x / 2 - .1f, Layout.HpBar.y, 0), TextAnchor.MiddleRight);   // 바 안쪽 오른쪽
            var hb = Layout.HpBar;
            hpG = Ui.Rect(rBattle, new Vector2(1, .18f), Pal.Green, O + 4, default, "hpG"); hpR = Ui.Rect(rBattle, new Vector2(1, .18f), Pal.Red, O + 5, default, "hpR");
            hpH = Ui.Rect(rBattle, new Vector2(1, .18f), HealCol, O + 4, default, "hpH"); hpH.transform.localScale = Vector3.zero;   // 회복 미리보기 구간 (수도사 회복 장전 중)
            pHeal = Gfx.TextS(rBattle, "", Ds.T12, HealCol, O + 7, new Vector3(Layout.HpBar.x, Layout.HpBar.y, 0), TextAnchor.MiddleRight);
            blockB = Ui.ArtBox(Ui.MakeBox(rBattle, new Vector2(1.34f, .7f), Ui.Slate, Pal.Blue, O, Layout.BlockChip, true, "box", .03f, false), "chip_block"); blockT = Gfx.TextS(rBattle, "방어 0", Ds.T24, Pal.Blue, O + 4, (Vector3)Layout.BlockChip + Ds.At(Ds.ChipBlockFace, Ds.T24));
            incB = Ui.ArtBox(Ui.MakeBox(rBattle, new Vector2(1.32f, .7f), Ui.Slate, Pal.Blue, O, Layout.IncomingChip, true, "box", .03f, false), "chip_safe"); incT = Gfx.TextS(rBattle, "안전", Ds.T24, Pal.Blue, O + 4, (Vector3)Layout.IncomingChip + Ds.At(Ds.ChipSafeFace, Ds.T24));
            curseB = Ui.MakeBox(rBattle, new Vector2(2.2f, .44f), Ui.Slate, Pal.Violet, O, Layout.CurseChip, true, "box", .03f, false); curseT = Gfx.TextS(rBattle, "", Ds.T24, Pal.Violet, O + 4, Layout.CurseChip);
            hotPlayer = AddHot(pc, Vector2.one * 1.4f, "", "", "");
            hotBlock = AddHot(Layout.BlockChip, new Vector2(1.34f, .7f), "방어", "이번 적 턴의 피해를 먼저 막는다", "방어칸에 놓은 주사위와 유물로 쌓인다. 적 턴이 끝나면 사라진다.");
            hotInc = AddHot(Layout.IncomingChip, new Vector2(1.32f, .7f), "받을 공격", "행동 대기 1인 적의 공격 합", "방어가 이보다 크거나 같으면 안전. 처치하거나 빙결하면 줄어든다.");
            hotCurse = AddHot(Layout.CurseChip, new Vector2(2.2f, .44f), "저주", "다음 턴 주사위가 1로 고정", "저주술사가 걸었다. 저주받은 주사위는 눈이 1이고 다시 굴릴 수 없다."); hotCurse.on = false;
            AddHot(Layout.HpFrame, new Vector2(2.64f, .62f), "체력", "붉게 깜빡이는 구간 = 이번 턴 예상 손실", "밝은 초록 구간 = 회복 스킬로 채워질 체력. 체력이 0이 되면 런이 끝난다.");
        }

        void BuildButtons()
        {
            bReroll = Act(Layout.RerollBtn, Layout.BtnSize, Ui.Wood, "reroll"); bFreeze = Act(Layout.FreezeBtn, Layout.FreezeBtnSize, Ui.Wood, "freeze"); bEnd = Act(Layout.EndBtn, Layout.EndBtnSize, Pal.Gold, "end");
            Ui.ArtBox(bReroll.box, "reroll_btn"); Ui.ArtBox(bFreeze.box, "freeze_btn"); Ui.ArtBox(bEnd.box, "end_turn_btn");   // 통짜 아틀라스 (pip 홈 3개는 다시 굴리기 그림에 있다)
            Func<bool> can = () => Game.I != null && Game.I.phase == Phase.Input && !Modal;
            bReroll.enabled = bFreeze.enabled = bEnd.enabled = can;
            bReroll.click = () => OnReroll?.Invoke(bReroll.held); bFreeze.click = () => OnFreeze?.Invoke(); bEnd.click = () => OnEnd?.Invoke();
            // 글자·표시는 그림의 안쪽 면 안에만 (다시 굴리기 2.26 x .72, 빙결 2.24 x .58, 턴 종료 금 면 1.76 x .86)
            rrLab = Gfx.TextS(rBattle, "다시 굴리기", Ds.T24, Pal.Ink, O + 3, default); rrKey = Gfx.TextS(rBattle, "[R]", Ds.T24, Pal.Mute, O + 3, default); rrTag = Gfx.TextS(rBattle, "", Ds.T24, Pal.Green, O + 3, default, TextAnchor.MiddleLeft); RrCaption("");   // 버튼 그림 안은 홈 3개뿐, 글자는 버튼 위 바깥 줄
            rrSeal = Gfx.Spr(bReroll.root, Ui.SealChains(new Vector2(2.2f, .7f)), Color.white, O + 7, new Vector3(0, .02f, 0), "seal"); rrSeal.enabled = false;   // 봉인: X자 사슬 (안쪽 면 크기)
            fzLab = bFreeze.Label("빙결", Ds.T24, Pal.Ink, Ds.At(Ds.FreezeFace, Ds.T24) + new Vector3(-.87f, 0, 0)); fzKey = bFreeze.Label("[F]", Ds.T24, Pal.Mute, Ds.At(Ds.FreezeFace, Ds.T24) + new Vector3(.92f, 0, 0));   // 면(248x54px) 좌우 끝에서 16px, 세로 가운데
            for (int i = 0; i < 3; i++)
            {
                rrOn[i] = Ui.Disc(bReroll.root, .2f, Pal.Ivory, O + 5, new Vector3(-.51f + i * .49f, -.04f, 0));   // 그림의 pip 홈 3개 위
                var d = new Vector3(-.3f + i * .28f, Ds.FreezeFace.y, 0);
                var off = fzOff[i] = Ui.Diamond(bFreeze.root, .22f, Pal.Line, O + 4, d); fzOn[i] = Ui.Diamond(bFreeze.root, .17f, Pal.Blue, O + 5, d); off.name = "crystalOff";
                fzKill[i] = Ui.Disc(bFreeze.root, .09f, Pal.Ivory, O + 5, new Vector3(.3f + i * .16f, Ds.FreezeFace.y, 0));
                fzOff[3 + i] = Ui.Ring(bFreeze.root, .13f, Pal.Line, O + 4, new Vector3(.3f + i * .16f, Ds.FreezeFace.y, 0));
            }
            // 금 면(Ds.EndFace, 190x70px) 가운데에 "턴 종료" 한 줄 (사용자 2026-12-23: "준비 완료"는 뺀다). 주사위가 남았을 때만 두 줄(36 · 8 · 24) 묶음이 가운데 (Sync). [E]는 12px로 면 오른쪽 위 구석
            endLab = Gfx.Display(bEnd.Label("턴 종료", Ds.T36, Pal.Pip, Ds.EndOne)); bEnd.Label("[E]", Ds.T12, Pal.Pip, Ds.EndKey, TextAnchor.MiddleLeft);
            endHint = bEnd.Label("", Ds.T24, Pal.Pip, Ds.EndTwoHint);
            // 던지기 게이지 (버튼 위, 상시): 눈금자 + 바늘. 양끝 강조 칸 = 명중 구간(Rules.HitZone), 왼쪽 파랑 = 낮은 눈, 오른쪽 주황 = 높은 눈
            gaG = Gfx.Go("gauge", rBattle, Layout.Gauge).transform; Ui.AtlasSpr(gaG, "gauge_frame", O + 6);   // 안쪽 면 2.12 x .2 (중심 +.05)
            float zw = (float)Rules.HitZone * GaW;
            gaHiL = Ui.Rect(gaG, new Vector2(zw, .18f), Pal.Blue, O + 9, new Vector3(GaX - GaW / 2 + zw / 2, 0, 0)); gaHiR = Ui.Rect(gaG, new Vector2(zw, .18f), Pal.Ember, O + 9, new Vector3(GaX + GaW / 2 - zw / 2, 0, 0));
            Ui.Rect(gaG, new Vector2(GaW, .02f), Pal.Line, O + 10, new Vector3(GaX, -.08f, 0));
            for (int i = 0; i <= 8; i++) { bool big = i % 4 == 0; Ui.Rect(gaG, new Vector2(.03f, big ? .18f : .08f), big ? Ui.InkMute : Pal.Line, O + 10, new Vector3(GaX - GaW / 2 + i * GaW / 8, big ? 0 : -.05f, 0)); }
            gaMark = Ui.Rect(gaG, new Vector2(.06f, .2f), Pal.Ink, O + 11);   // 낮/높 글자는 뺐다: 틀 밖으로 나가서 (파랑 = 낮은 눈, 주황 = 높은 눈)
            // 행운 (1 이상일 때만): 네잎클로버 + 숫자
            luckG = Gfx.Go("luck", rBattle, Layout.LuckChip).transform; Gfx.Spr(luckG, Ui.Clover(), Color.white, O + 4, new Vector3(-.2f, 0, 0), "clover");
            luckT = Gfx.TextS(luckG, "", Ds.T24, Pal.Green, O + 4, new Vector3(.08f, 0, 0), TextAnchor.MiddleLeft); luckG.gameObject.SetActive(false);
            hotLuck = AddHot(Layout.LuckChip, new Vector2(.9f, .5f), "행운", "", "게이지 끝 칸을 맞췄을 때 노린 눈이 더 잘 나온다. 상점의 네잎클로버로 오른다."); hotLuck.on = false;
            // 턴 종료 버튼은 Gold 면: 글자 그림자 대신 자연스럽게 (TextS 그림자는 약함)
            hotRr = AddHot(Layout.RerollBtn, Layout.BtnSize, "다시 굴리기 [R]", "", RrDesc);
            hotFz = AddHot(Layout.FreezeBtn, Layout.BtnSize, "빙결 [F]", "", "처치 3번마다 결정 1개. 켜 두고 턴을 끝내면 이번 적 턴이 통째로 멈춘다.");
            hotEnd = AddHot(Layout.EndBtn, Layout.EndBtnSize, "턴 종료 [E / Space]", "", "놓은 주사위로 공격과 방어를 한꺼번에 해결하고 적 턴을 시작한다. 놓지 않은 주사위는 쓰이지 않는다.");
        }
        // 다시 굴리기 글자 줄 (버튼 위 바깥): "다시 굴리기 [R] (+ 공짜·체력 3)" 묶음을 버튼 가운데에. 잉크 폭 110 · 사이 12 · 32px (가운데 기준 글자의 잉크는 기준점 1px 왼쪽)
        public void HideRrCaption(bool hide) { rrLab.gameObject.SetActive(!hide); rrKey.gameObject.SetActive(!hide); rrTag.gameObject.SetActive(!hide); }   // 쉼터 굴리기 버튼이 같은 자리에 제 글자 줄을 띄울 때 (BreakView)
        void RrCaption(string tag)
        {
            Ui.Set(rrTag, tag); float dx = tag == "" ? 0 : -Mathf.Round((Ds.S12 + Ui.TextW(tag, Ds.T24) - .04f) * 50) / 100;   // 꼬리표가 붙으면 그 폭(잉크 ≈ TextW - 4px)의 반만큼 왼쪽으로
            var c = (Vector3)Layout.RerollCap + new Vector3(dx, -.01f, 0);
            rrLab.transform.localPosition = c + new Vector3(-.21f, 0, 0); rrKey.transform.localPosition = c + new Vector3(.62f, 0, 0); rrTag.transform.localPosition = c + new Vector3(.89f, 0, 0);
        }
        public const string GaugeDesc = "꾹 누르면 바늘이 가운데에서 출발해 좌우로 오간다. 오른쪽 끝 칸에서 떼면 가장 높은 눈, 왼쪽 끝 칸에서 떼면 가장 낮은 눈이 조금 더 잘 나온다(행운이 높을수록 더). 그 밖에서는 그냥 굴린다.";
        const string RrDesc = "트레이에 있는 주사위 중 고정하지 않은 것만 다시 굴린다. " + GaugeDesc;
        // 게이지: 상시 표시. 버튼(Btn.held)이나 R 키(Game.rHold)를 누르는 동안 바늘이 움직이고, 떼면 그 자리에 잠깐 섰다가 가운데로 돌아온다
        void TickGauge(float dt)
        {
            var g = Game.I; float h = QaHold >= 0 ? QaHold : bReroll.Pressed ? bReroll.held : g != null ? g.rHold : -1;
            bool live = g != null && !Modal && g.phase == Phase.Input && Rules.RerollReady(S);
            if (h >= 0 && live) { gaK = (float)Rules.Gauge(h); gaKeep = .6f; } else if ((gaKeep -= dt) <= 0) gaK = .5f;
            int t = Rules.Tilt(gaK); gaMark.color = t > 0 ? Pal.Ember : t < 0 ? Pal.Blue : Pal.Ink;
            gaHiL.color = t < 0 ? Color.white : Pal.Blue; gaHiR.color = t > 0 ? Color.white : Pal.Ember;   // 명중하면 그 칸이 번쩍
            gaMark.transform.localPosition = new Vector3(GaX + (gaK - .5f) * GaW, 0, 0);
        }
        Btn Act(Vector2 c, Vector2 sz, Color face, string n) { var b = new Btn(rBattle, c, sz, face, Ui.Stone, O, n); btns.Add(b); return b; }

        // ───────────────────────── 공개 API ─────────────────────────
        public void SetScrap(int n) { Ui.Set(scrapTxt, n.ToString()); }
        public void SetMode(bool hubMode)
        {
            hub = hubMode; rBattle.gameObject.SetActive(!hub); rBack.gameObject.SetActive(!hub); rHub.gameObject.SetActive(hub); if (achHot != null) achHot.on = hub; if (hub) RefreshAch();
            if (hub) Ui.Set(floorTxt, "대장간"); else if (S != null) Sync(S);
            Vector2 c = hub ? new Vector2(0, 5.0f) : Layout.ScrapChip; scrapBox.t.localPosition = new Vector3(c.x, c.y, 0);
            scrapTxt.transform.localPosition = new Vector3(c.x + .18f, c.y, 0) + Ds.At(Ds.ChipS2Face, Ds.T24); scrapIcon.localPosition = new Vector3(c.x - .34f, c.y, 0);   // 통짜 칩 그림이라 대장간에서도 같은 크기
        }
        public void Log(string line) { for (int i = 0; i < logS.Length - 1; i++) logS[i] = logS[i + 1]; logS[logS.Length - 1] = line; }
        public void ClearLog() { for (int i = 0; i < logS.Length; i++) logS[i] = null; }
        readonly bool[] rkLit = new bool[RkSlots];
        readonly bool[] rkMute = new bool[64];   // 침묵으로 흐리게 그린 칸
        public void SetLit(HashSet<string> ids) { for (int i = 0; i < RkSlots; i++) rkLit[i] = rkId[i] != null && ids.Contains(rkId[i]); }   // 배치 중 칸 값에 기여하는 유물
        public void PulseRelic(string id) { for (int i = 0; i < RkSlots; i++) if (rkId[i] == id) { rkPulse[i] = 1; for (int j = i % RkCol; j < RkSlots; j += RkCol) rkName[j].gameObject.SetActive(false); /* 같은 높이의 이름은 한 자리에 뜬다: 마지막 것만 */ var d = Rules.Relic(id); Gfx.SetText(rkName[i], d.name); rkName[i].color = Gfx.Hex(d.color); rkName[i].gameObject.SetActive(true); } }   // 18개 넘는 유물은 칸이 없어 펄스 생략
        public Vector3 RelicPos(string id) { for (int i = 0; i < RkSlots; i++) if (rkId[i] == id) return RkPos(i); return RkPos(Mathf.Min(relicCount, RkSlots - 1)); }
        public void Deny(string what)
        {
            var b = what == "reroll" ? bReroll : what == "freeze" ? bFreeze : what == "end" ? bEnd : null; if (b != null) b.Deny();
        }
        public void OpenHelp() { if (!Modal) StartCoroutine(ov.Help()); }
        bool CanBag() => !hub && Game.I != null && Game.I.phase == Phase.Input && !Modal;
        public void OpenBag() { if (CanBag() && S != null) StartCoroutine(ov.Bag(S, logS)); }
        public void OpenCodex() { if (!Modal) StartCoroutine(ov.Codex()); }
        public IEnumerator Title(System.Action covered = null) => ov.Title(covered);
        public IEnumerator PickRelic(List<RelicDef> offer, bool canRest, Action<string> done, string title = null, string sub = null, Action<string> onDiscard = null) => ov.PickRelic(offer, canRest, done, title, sub, onDiscard);
        public IEnumerator GameOver(State s, bool win) => ov.GameOver(s, win, totalTurns);
        // 매 층 뒤 황금마차: 열기(층 쇠조각 지급) → 사기·리롤·눈 강화 → 떠나기. 끝나면 S.shop = null
        public IEnumerator Shop(State S) => ov.Shop(S);
        public IEnumerator FloorBreak(State S) => ov.FloorBreak(S);   // 층 사이 쉼터: 영수증 → 상점 / 대장장이 / 휴식 중 하나 (사용자 2026-12-21)
        public IEnumerator EliteTalk(string id) => ov.EliteTalk(id);
        public IEnumerator Chest(string title, ChestRoll roll) => ov.Chest(title, roll);
        public IEnumerator Receipt(State S) => ov.Receipt(S);   // QA용 (평소엔 Shop 안에서)
        public IEnumerator Wipe(bool cover, bool ember = false) => ov.Wipe(cover, ember);
        public IEnumerator Fade(bool cover, float dur) => ov.Fade(cover, dur);
        public IEnumerator FadeCaption(string big, string small, float dur) => ov.FadeCaption(big, small, dur);   // 검은 화면 위 막 이름 (막 전환)
        TextMesh clockTxt;
        public void SetClock(string s) { if (clockTxt) Ui.Set(clockTxt, s); }   // 런 타이머 (Game.TickClock 이 초마다)   // 검은 화면 페이드 (출정)

        public IEnumerator TurnBanner(State s)
        {
            if (s.stage == 0 && s.turn == 1) totalTurns = 0; totalTurns++;
            Ui.Snd("turn_tick"); bannerAnim = true;
            Ui.Set(turnOld, s.turn > 1 ? (s.turn - 1) + "턴" : ""); Ui.Set(turnA, s.turn + "턴");
            var big = Gfx.TextS(rBattle, s.turn + "턴", .6f, Pal.Ink, O + 20, new Vector3(0, 1.0f, 0)); var bt = big.transform; var by = TurnAt.y;
            yield return Tw.Run(.32f, null, k =>
            {
                float e = Ease.OutCubic(Mathf.Min(1, k * 1.8f));
                turnA.transform.localPosition = new Vector3(TurnAt.x, by - .2f * (1 - e), 0); turnA.color = new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, e);
                turnOld.transform.localPosition = new Vector3(TurnAt.x, by + .2f * e, 0); turnOld.color = new Color(Pal.Mute.r, Pal.Mute.g, Pal.Mute.b, 1 - e);
                float a = Mathf.Sin(k * Mathf.PI); big.color = new Color(1, 1, 1, Mathf.Clamp01(a * 1.5f)); bt.localScale = Vector3.one * (.85f + .15f * Ease.OutBack(k));
            });
            turnA.transform.localPosition = new Vector3(TurnAt.x, by, 0); turnA.color = Pal.Ink; turnOld.color = new Color(1, 1, 1, 0);
            if (big) Destroy(big.gameObject); bannerAnim = false;
        }

        // ───────────────────────── Sync ─────────────────────────
        public void Sync(State s)
        {
            S = s; tipDirty = true; if (s == null) return; var ch = Rules.Ch(s);
            var g = Game.I; if (g != null) { if (g.phase == Phase.Busy && g.endRequested) enemyPh = true; if (g.phase == Phase.Input || !g.endRequested) enemyPh = false; }
            if (!hub) Ui.Set(floorTxt, Ui.Fit(FloorTag(s.stage), .34f, 3.0f));
            SetScrap(s.scrap);
            if (!bannerAnim) Ui.Set(turnA, s.turn + "턴");
            if (!SyncBossBar(s)) { stageTxt.transform.localPosition = new Vector3(-.01f, 4.99f, 0) + Ds.At(Ds.StageTitle, Ds.T24); Ui.Set(stageTxt, Ui.Fit(FloorName(s.stage), .36f, Layout.ReinfQueueSize.x - .4f)); }   // 보스·엘리트 층: 보스 이름·체력·페이즈 (View/BossBar.cs)
            // 유물
            relicCount = s.relics.Count; int cols = RkCols; rkPlate2.t.gameObject.SetActive(cols > 1); rkPlate3.t.gameObject.SetActive(cols > 2);
            Ui.Set(rkMore, relicCount > RkSlots ? "+" + (relicCount - RkSlots) + " (가방)" : "");
            for (int i = 0; i < RkSlots; i++)
            {
                string id = i < s.relics.Count ? s.relics[i] : null; bool has = id != null; rkHot[i].on = has;
                if (rkId[i] != id)
                {
                    bool added = id != null && rkId[i] == null; rkId[i] = id; rkEmpty[i].gameObject.SetActive(!has); rkTile[i].gameObject.SetActive(has);
                    if (has)
                    {
                        var d = Rules.Relic(id); var face = rkTile[i].Find("face").GetComponent<SpriteRenderer>(); var let = rkTile[i].GetComponentInChildren<TextMesh>(true); face.color = Gfx.Hex(d.color); Gfx.SetText(let, Ui.First(d.name));
                        var old = rkTile[i].Find("ico"); if (old) Destroy(old.gameObject);
                        bool ico = PxArt.Icon(rkTile[i], "relic_" + id, RkIcon, face.sortingOrder + 1) != null; face.enabled = !ico; let.gameObject.SetActive(!ico);   // 픽셀 유물 아이콘
                        rkHot[i].t = d.name; rkHot[i].s = Ui.RelicSub(d); rkHot[i].d = d.desc; rkHot[i].letter = Ui.First(d.name); rkHot[i].tint = Gfx.Hex(d.color); rkHot[i].art = ico ? "relic_" + id : null;
                        if (added) rkPulse[i] = 1;
                    }
                }
                if (has) rkHot[i].d = RelicDesc(s, id, Rules.Relic(id).desc);
                bool mu = has && s.mute == id; if (rkMute[i] != mu) { rkMute[i] = mu; foreach (var sr in rkTile[i].GetComponentsInChildren<SpriteRenderer>(true)) { var cc = sr.color; cc.a = mu ? .3f : 1f; sr.color = cc; } }   // 침묵 수도승: 잠든 유물은 흐리게 (Core/Late.cs)
                if (mu) rkHot[i].d = "[침묵] 침묵 수도승이 잠재웠다. 쓰러뜨리면 깨어난다.\n" + rkHot[i].d;
                else rkEmpty[i].gameObject.SetActive(i < cols * RkCol);   // 빈칸은 쓰는 줄만
            }
            // 플레이어
            if (portraitFor != s.ch)
            {
                portraitFor = s.ch; bool px = PxArt.Show(pArt, "char_" + s.ch, .9f, true); var sp = px ? pArt.sprite : Gfx.Art("char_" + s.ch); pArt.sprite = sp; pArt.enabled = sp != null; pFb.enabled = sp == null; pLet.gameObject.SetActive(sp == null);
                if (sp != null && !px) { var b = sp.bounds.size; pArt.transform.localScale = Vector3.one * (.86f / Mathf.Max(b.x, b.y)); } else if (sp == null) Gfx.SetText(pLet, Ui.First(ch.name));
            }
            hotPlayer.t = ch.name; hotPlayer.s = "체력 " + s.hp + "/" + s.max + " · 주사위 " + s.dice.Count + "개 · 굴리기 " + (ch.rerolls + (Rules.Has(s, "weight") ? 1 : 0)) + "회"; hotPlayer.d = ch.desc; hotPlayer.art = "char_" + s.ch; hotPlayer.letter = Ui.First(ch.name);
            Ui.Set(pName, Ui.Fit(ch.name, .26f, 1.4f)); Ui.Set(pHp, s.hp + "/" + s.max);
            hpMax = Mathf.Max(1, s.max); if (dispHp <= 0 || dispHp > s.max) dispHp = s.hp;
            bool input = Game.I != null && Game.I.phase == Phase.Input; int healAmt = input && s.freeze && ch.skill == "heal" ? Rules.HealAmt(s) : 0, heal = Mathf.Clamp(healAmt, 0, Mathf.Max(0, s.max - s.hp)); healHp = heal;   // 회복 장전: 적 턴 전에 이만큼 찬다 (사용자 2026-12-22)
            Ui.Set(pHeal, heal > 0 ? "+" + heal : ""); if (heal > 0) pHeal.transform.localPosition = new Vector3(Layout.HpBar.x + Layout.HpBarSize.x / 2 - .1f - Ui.TextW(s.hp + "/" + s.max, .2f) - .06f, Layout.HpBar.y, 0);
            int th = Rules.Threat(s), bp = input ? Rules.BlockPreview(s) + (Rules.Has(s, "overflowheal") ? healAmt - heal : 0) : s.block; int hv = input ? Rules.Preview(s).enemyLoss : 0; lossHp = Mathf.Clamp(Mathf.Max(th - bp, hv), 0, Mathf.Max(0, s.hp + heal));   // 방어칸·양손 방패·남은 숨까지 (미리보기 = 결과). hv: 강타·파갑처럼 방어로 절반만 막히는 공격까지 친 실제 피해
            bool parry = Game.I != null && Game.I.phase == Phase.Input && Rules.Preview(s).parry;   // 퍼펙트 패링: 방어 == 받을 공격 (미리보기 = 결과)
            Ui.Set(blockT, "방어 " + bp); blockT.color = parry ? Pal.Gold : Pal.Blue; blockB.SetEdge(parry ? Pal.Gold : Pal.Blue);
            bool safe = bp >= th && hv <= 0;
            Ui.Set(incT, parry ? "패링 가능" : safe ? "안전" : "받을 " + th); var ic = parry ? Pal.Gold : safe ? Pal.Blue : Pal.Red; incT.color = ic; incB.SetEdge(ic);
            hotInc.s = parry ? "방어 " + bp + " = 받을 " + th + " · 피해 0, 막은 만큼 되받아친다" : safe ? "방어가 충분하다" : bp >= th ? "방어 " + bp + " 로도 " + hv + " 피해가 뚫고 들어온다 (방어로 절반만 막히는 공격)" : "방어 " + bp + " 로 " + Mathf.Max(th - bp, hv) + " 피해를 입는다";
            var deb = new List<string>(); if (s.curse > 0) deb.Add("저주 " + s.curse + "개 · 1로 고정"); if (s.seal) deb.Add("봉인 · 굴리기 불가"); if (s.dull) deb.Add("무딤 · 페어 −0.5"); if (s.noDef) deb.Add("방어칸 잠김"); else if (s.defLock) deb.Add("다음 턴 방어칸 잠김");
            bool anyDeb = deb.Count > 0; hotCurse.on = anyDeb; hotCurse.t = anyDeb ? deb[0] : "저주"; hotCurse.d = "흑마법·저주 효과. 건 적을 쓰러뜨리면 풀린다 (방어칸 잠금은 한 턴).";
            Ui.Set(curseT, anyDeb ? Ui.Fit(string.Join(" / ", deb), .22f, 2.1f) : ""); curseB.t.gameObject.SetActive(anyDeb); curseT.gameObject.SetActive(anyDeb);
            // 버튼
            int slots = Mathf.Max(s.rerolls, ch.rerolls + (Rules.Has(s, "weight") ? 1 : 0));
            for (int i = 0; i < 3; i++) { rrOn[i].enabled = i < s.rerolls && !s.seal; } rrSeal.enabled = s.seal;
            luckG.gameObject.SetActive(s.luck > 0); hotLuck.on = s.luck > 0; Ui.Set(luckT, s.luck.ToString());
            hotLuck.s = "행운 " + s.luck + " · 게이지 끝 칸에서 확률 +" + Ui.Num(100 * Rules.TiltAmp * (1 + Rules.LuckAmp * s.luck)) + "%p";
            { bool toss = Rules.TossNext(s), blood = !toss && Rules.BloodNext(s); RrCaption(toss ? "공짜" : blood ? "체력 3" : ""); rrTag.color = toss ? Pal.Green : Pal.Red; }
            var skc = SkillColor(ch.skill); int cap = Rules.ChargeCap(s), need = Rules.KillsNeed(s); bool byKill = Rules.ChargeByKill(s); /* 도적·도박사는 퍼펙트로 충전: 처치 칸 없음 */ for (int i = 0; i < 3; i++) { fzOn[i].enabled = i < s.charge; fzOn[i].color = skc; fzKill[i].enabled = byKill && s.charge < cap && i < s.ck; fzOff[i].enabled = i < cap; fzOff[3 + i].enabled = byKill && i < need; }   // 환술사는 결정 1칸·처치 2칸
            string skn = Rules.SkillName(ch.skill);
            bFreeze.face = s.freeze ? skc : Color.Lerp(Ui.Wood, skc, .38f); foreach (var o in fzOff) o.color = Color.Lerp(bFreeze.face, Pal.Abyss, .5f); fzLab.color = s.freeze ? skc : Pal.Ink; Ui.Set(fzLab, skn); /* 켜짐 = 스킬 색 글자: 통짜 그림 면은 어두워 Pip 글자가 안 보였고 " 중"은 결정 칸까지 70px에 안 들어간다 */   // 스킬마다 패널 색 (사용자 2026-12-19), 빈 칸 표시는 패널보다 어둡게
            int left = 0; foreach (var d in s.dice) if (d.at == Rules.Tray) left++;
            Ui.Set(endHint, left > 0 ? "주사위 " + left + "개 남음" : ""); endLab.transform.localPosition = left > 0 ? Ds.EndTwoTitle : Ds.EndOne;
            hotRr.s = s.seal ? "봉인됨 · 건 적을 쓰러뜨리면 풀린다" : "남은 횟수 " + s.rerolls + "/" + slots; hotFz.t = skn + " [F]"; hotFz.d = SkillDesc(ch, s);
            hotFz.s = "결정 " + s.charge + "/" + Rules.ChargeCap(s) + (Rules.ChargeByKill(s) ? " · 처치 " + s.ck + "/" + Rules.KillsNeed(s) : " · 퍼펙트마다 충전") + (s.freeze ? " · 켜짐" : "");
            hotEnd.s = left > 0 ? "놓지 않은 주사위 " + left + "개" : "모든 주사위를 놓았다";
        }
        public static string RelicDescNow(State s, string id) => RelicDesc(s, id, Rules.Relic(id).desc);
        // 런 상태가 있는 유물의 설명에 지금 값을 덧붙인다
        static string RelicDesc(State s, string id, string desc)
        {
            switch (id)
            {
                case "hone": return desc + " (지금 +" + s.honeUp + ")";
                case "growcrown": return desc + " (지금 ×" + Ui.Num(1 + s.crownUp) + ")";
                case "riposte": return desc + " (다음 턴 +" + s.riposte + ")";
                case "phoenix": return s.phoenixUsed ? desc + " (사용함)" : desc;
            }
            return desc;
        }
        static readonly Color HealCol = Color.Lerp(Pal.Green, Pal.Ink, .45f);   // 회복 미리보기 (밝은 초록)
        public static Color SkillColor(string sk) => sk == "heal" ? Pal.Green : sk == "bolt" ? Pal.Gold : sk == "aim" || sk == "focus" ? Pal.Red : sk == "confuse" || sk == "vital" ? Pal.Violet : sk == "joker" || sk == "reroll" ? Pal.Ivory : Pal.Blue;
        // 족보 한 줄 (공격칸 툴팁·트레이 안내). 배수는 Overlays.Help와 같은 곱
        public static string ComboLine(State S)
        {
            var ch = Rules.CHARS[S != null ? S.ch : "knight"]; double pair = ch.pair * (S != null && Rules.Has(S, "mirror") ? 1.5 : 1), tri = ch.triple * (S != null && Rules.Has(S, "crown") ? 1.5 : 1);
            return "같은 칸 안 족보: 페어 ×" + Ui.Num(pair) + " · 트리플 ×" + Ui.Num(tri) + (Rules.StraightOn ? " · 스트레이트(연속 3) ×" + Ui.Num(Rules.StraightMult) : "") + " · 투페어 ×" + Ui.Num(Rules.TwoPairMult) + " · 풀하우스 ×" + Ui.Num(Rules.FullMult) + " · 포카드 ×" + Ui.Num(Rules.FourMult) + ". 전체 표는 F1.";
        }
        // 스킬 설명. 충전 방식·최대 충전은 코드 값(chargeBy·ChargeCap·KillsNeed)에서 읽는다. s == null 이면 캐릭터 기본값
        public static string SkillDesc(CharDef ch, State s)
        {
            string sk = ch.skill; int cap = s != null ? Rules.ChargeCap(s) : ch.charges, need = s != null ? Rules.KillsNeed(s) : Rules.KillsPerCharge;
            string head = (ch.chargeBy == "perfect" ? "퍼펙트 처치마다" : "처치 " + need + "번마다") + " 결정 1개" + (cap > 1 ? " (최대 " + cap + ")" : "") + ". ";
            return head + (sk == "vital" || sk == "focus" ? "켜 두고 턴을 끝내면 이번 턴 공격 피해 ×2 (독·유물 피해는 그대로)."
                : sk == "reroll" ? "누르면 바로 리롤 +1."
                : sk == "joker" ? "누르면 바로 조커 주사위 하나를 가져온다: 족보에서는 아무 눈, 합은 굴린 눈. 칸에 놓아 쓸 때까지 다음 턴에도 남는다."
                : sk == "aim" ? "켜 두고 턴을 끝내면 이번 턴 공격칸에 혼자 놓인 주사위는 피해 ×2, 방어도·천상 보호막·금지 눈·통과를 무시한다."
                : sk == "bolt" ? "켜 두고 턴을 끝내면 공격칸 피해 총합의 1/3이 주사위를 놓지 않은 열의 앞 적에게 떨어진다."
                : "켜 두고 턴을 끝내면 " + (sk == "confuse" ? "이번 적 턴에 공격하려던 적이 넘어가고 대기가 처음부터 다시 시작한다." : sk == "heal" ? "적 턴이 오기 전 체력 " + (s != null ? Rules.HealAmt(s).ToString() : ch.id == "monk" ? Rules.MonkHeal.ToString() : "최대치의 30%") + "을 회복한다." : "이번 적 턴이 통째로 멈춘다."));
        }
        // 가방 창 콤보표: 이 런의 실제 배수 (유물 반영)
        public static List<string[]> Combos(State s)
        {
            var ch = Rules.Ch(s); var L = new List<string[]>(); void R(string a, string b) => L.Add(new[] { a, b });
            R("페어", "×" + Ui.Num(ch.pair + (Rules.Has(s, "mirror") ? .5 : 0)));
            R("트리플", "×" + Ui.Num(ch.triple + (Rules.Has(s, "crown") ? .5 : 0) + s.crownUp) + (ch.pierce ? " 관통" : "") + (ch.storm ? " 폭풍" : ""));
            if (Rules.Has(s, "halfstep")) R("아주 작은 스트레이트 (연속 2개)", "×1.5");
            if (Rules.Has(s, "stairs")) { R("스트레이트 (3+)", "×" + Ui.Num(Rules.StraightMult + .5)); R("롱 스트레이트 (4+)", "×" + Ui.Num(Rules.LongMult + .5)); }
            else if (Rules.StraightOn) { R("스트레이트 (3+)", "×" + Ui.Num(Rules.StraightMult)); R("롱 스트레이트 (4+)", "×" + Ui.Num(Rules.LongMult)); }
            double fx = (Rules.Has(s, "feast") ? .5 : 0) + s.crownUp; R("투페어", "×" + Ui.Num(Rules.TwoPairMult + (Rules.Has(s, "twopair") ? .5 : 0))); R("풀하우스", "×" + Ui.Num(Rules.FullMult + fx)); R("포카드", "×" + Ui.Num(Rules.FourMult + fx)); R("파이브카드", "×" + Ui.Num(Rules.FiveMult + fx));
            if (Rules.Has(s, "lucky7")) R("행운의 7 (합계 7)", "배수 +1.5");
            if (Rules.Has(s, "prism")) R("프리즘 (눈이 모두 다름)", "배수 +주사위 수−1");
            if (Rules.Has(s, "hammer")) R("혼자 공격", "×2");
            if (Rules.Has(s, "odd")) R("홀수 눈", "+2");
            if (Rules.Has(s, "six")) R("6의 눈", "+4");
            if (Rules.Has(s, "arrow")) R("방어도", "무시");
            if (Rules.Has(s, "echo")) R("메아리", "합÷3");
            return L;
        }

        // ───────────────────────── Update ─────────────────────────
        void Update()
        {
            float dt = Time.unscaledDeltaTime; var m = Ui.Mouse(); bool live = !Modal;
            if (live && Input.GetKeyDown(KeyCode.F1)) OpenHelp();
            if (live && Input.GetKeyDown(KeyCode.Tab)) OpenBag();
            if (!toasting && Meta.NewAch.Count > 0) StartCoroutine(ToastCo());
            foreach (var b in btns) { bool battle = b == bReroll || b == bFreeze || b == bEnd || b == bBag || b == bSpeed; if (b == bAch && !hub) continue; b.Tick(m, live && !(hub && battle), dt); }
            if (S == null) return;
            TickPerfect(dt); TickGauge(dt); TickBossBar(dt);
            // 단계 리본
            var g = Game.I; int idx = -1;
            if (g != null) { if (g.phase == Phase.Input) idx = 1; else if (g.phase == Phase.Busy) idx = g.endRequested ? (enemyPh ? 3 : 2) : 0; }
            if (idx != phIdx) { phIdx = idx; for (int i = 0; i < 4; i++) phTxt[i].color = i == idx ? Pal.Ivory : Ui.InkMute; phHl.enabled = idx >= 0; }
            if (idx >= 0) { hlX += (Layout.PhaseRibbon.x + (idx - 1.5f) * PhStep - hlX) * (1 - Mathf.Exp(-16 * dt)); phHl.transform.localPosition = new Vector3(hlX, Layout.PhaseRibbon.y, 0); }
            // HP 바
            dispHp += (S.hp - dispHp) * (1 - Mathf.Exp(-8 * dt)); if (Mathf.Abs(dispHp - S.hp) < .02f) dispHp = S.hp;
            float W = Layout.HpBarSize.x - .08f, x0 = Layout.HpBar.x - W / 2, y = Layout.HpBar.y;
            float tot = dispHp + healHp, loss = Mathf.Min(lossHp, tot), fin = tot - loss;   // 회복 → 적 공격 순서: 초록 [0, 남는 체력], 밝은 초록 [지금, 회복 후], 빨강 [남는 체력, 회복 후] (빨강이 위)
            float gw = Mathf.Min(dispHp, fin) / hpMax * W, hx = dispHp / hpMax * W, hw = healHp / hpMax * W, rx = fin / hpMax * W, rw = loss / hpMax * W;
            hpG.transform.localScale = new Vector3(gw, .18f, 1); hpG.transform.localPosition = new Vector3(x0 + gw / 2, y, 0);
            hpH.transform.localScale = new Vector3(hw, .18f, 1); hpH.transform.localPosition = new Vector3(x0 + hx + hw / 2, y, 0);
            if (hw > 0) hpH.color = new Color(HealCol.r, HealCol.g, HealCol.b, .6f + .3f * Mathf.Sin(Time.unscaledTime * 4f));
            hpR.transform.localScale = new Vector3(rw, .18f, 1); hpR.transform.localPosition = new Vector3(x0 + rx + rw / 2, y, 0);
            hpR.color = new Color(Pal.Red.r, Pal.Red.g, Pal.Red.b, .5f + .5f * Mathf.Sin(Time.unscaledTime * 7f));
            // 유물 펄스
            for (int i = 0; i < RkSlots; i++)
            {
                if (rkPulse[i] <= 0) { rkGlow[i].color = new Color(1, .8f, .3f, rkLit[i] ? .8f + .2f * Mathf.Sin(Time.unscaledTime * 4f) : 0); continue; }   // 기여 중: 은은한 숨쉬기
                rkPulse[i] = Mathf.Max(0, rkPulse[i] - dt / .9f); float k = rkPulse[i];
                rkTile[i].localScale = Vector3.one * (1 + .45f * Mathf.Sin((1 - k) * Mathf.PI) * (k > 0 ? 1 : 0)); rkGlow[i].color = new Color(1, .8f, .3f, k * .8f);
                if (rkName[i].gameObject.activeSelf) { var nc = rkName[i].color; nc.a = Mathf.Clamp01(k * 3); rkName[i].color = nc; rkName[i].transform.localPosition = new Vector3(RkNameX - .25f * Ease.OutCubic(Mathf.Clamp01((1 - k) * 4)), RkPos(i).y, 0); if (k <= 0) rkName[i].gameObject.SetActive(false); }
            }
            if (!live && calcG.gameObject.activeSelf && !qaHold) { calcG.gameObject.SetActive(false); calcSig = calcKey = null; }
            if (!live) { if (tipKey != null) { tipKey = null; cardG.gameObject.SetActive(false); } return; }
            if (!hub && Input.GetMouseButtonDown(0)) for (int i = 0; i < RkSlots; i++) if (rkHot[i].on && rkHot[i].r.Contains(m)) { OpenBag(); break; }   // 유물 아이콘 클릭 = 가방
            Hover(m, dt);
        }

        void Hover(Vector2 m, float dt)
        {
            Hot best = null;
            for (int i = 0; i < hots.Count; i++) { var h = hots[i]; if (h.on && !(hub && h.battle) && h.r.Contains(m)) { best = h; break; } }
            string key = null, t = null, s = null, d = null, a = null, let = null; Color tint = Pal.Gold;
            if (qaHold) return;
            int chip = best == null && !hub && Game.I != null && Game.I.board != null && Game.I.phase == Phase.Input ? Game.I.board.ChipAt(m) : -99;
            int die = best == null && !hub && Game.I != null && Game.I.dice != null && Game.I.phase == Phase.Input ? Game.I.dice.HoveredDie : -1;   // 주사위가 칩 위에 겹치면 주사위 먼저
            string ck = die >= 0 ? "d" + die : chip != -99 ? "c" + chip : null;
            if (ck != null)
            {
                if (ck != calcKey || tipDirty || !calcG.gameObject.activeSelf) { calcKey = ck; tipDirty = false; ShowCalc(ck, die >= 0 ? Rules.DieInfo(S, die) : Rules.Breakdown(S, chip)); }   // 대상이 바뀌거나 Sync 뒤에만 다시 계산
                noHover = 0; return;
            }
            calcKey = null;
            if (calcG.gameObject.activeSelf) { calcG.gameObject.SetActive(false); calcSig = null; }
            if (best != null) { key = best.t; t = best.t; s = best.s; d = best.d; a = best.art; let = best.letter; tint = best.tint; }
            else if (!hub && Game.I != null && Game.I.board != null && Mathf.Abs(m.x) < 5.7f && m.y > -2.7f && m.y < 4.5f)
            {
                boardT += dt;
                if ((m - lastM).sqrMagnitude > 1e-4f || boardT > .25f) { boardT = 0; lastM = m; if (!Game.I.board.HoverInfo(new Vector3(m.x, m.y, 0), out bT, out bS, out bD, out bA)) bT = null; }
                if (bT != null) { key = bT; t = bT; s = bS; d = bD; a = bA; let = Ui.First(bT); tint = Pal.Gold; }
            }
            if (key == null && best == null && !hub && Game.I != null && Game.I.board != null && Game.I.S != null)   // 빈 칸 설명: 공격칸·방어칸 (빠진 설명 보충)
            {
                int at = Game.I.board.SlotAt(new Vector3(m.x, m.y, 0));
                if (at == Rules.Def) { key = "slot_def"; t = "방어칸"; s = "이번 적 턴의 피해를 먼저 막는다"; d = "놓은 주사위 눈의 합이 그대로 방어가 된다 (족보 배수는 붙지 않는다). 우클릭으로 트레이와 방어칸을 오간다. 방어는 적 턴이 끝나면 사라진다."; a = null; let = "방"; tint = Pal.Blue; }
                else if (at >= 0 && m.y < -1.25f) { key = "slot_atk"; t = "공격칸"; s = "이 열 맨 앞 적을 친다"; d = "놓은 주사위 눈의 합 × 족보 배수만큼 피해. " + ComboLine(Game.I.S) + " 숫자키로 고른 칸에 놓고, Q는 모두 트레이로 되돌린다."; a = null; let = "공"; tint = Pal.Gold; }
            }
            if (key == null) { noHover += dt; if (noHover > .3f && tipKey != null) { tipKey = null; cardG.gameObject.SetActive(false); } return; }
            noHover = 0;
            if (tipKey != key) { tipKey = key; cardG.gameObject.SetActive(true); card.Show(t, s, d, a, tint, let); FitCard(); }
            else if (best != null && tipDirty) { tipDirty = false; card.Show(t, s, d, a, tint, let); FitCard(); }   // Sync 뒤에만 갱신
        }
    }
}
