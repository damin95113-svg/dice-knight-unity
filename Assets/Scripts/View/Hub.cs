// 허브: 대장간 (design/ui-structure.md §2.9, presentation-bible B21~B26). 한 화면에서 눈 새기기·각인·도면·영입·출정.
// 사용: Game이 hub.Run(depart) → Rules.RunLoadout(선택 캐릭터)로 출정 (눈은 런마다 1·2·3에서 시작). 이 컴포넌트가 붙은 GameObject가 루트(Show로 켜고 끈다).
// 2026-12-18: 대장장이·영구 대장간은 SmithOn=false로 꺼 둠 (캐릭터 선택·영입·출정만 남음). 허브 재정비 때 다시 켠다.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public class Hub : MonoBehaviour
    {
        // ── 튜토리얼 훅 (tutorial.md §7) ──
        public bool TutorialMode;
        public Func<string, bool> AllowAction;              // "select_die:0" "select_face:3" "act" "depart"
        public bool Busy => busy;
        bool Allow(string id) => !TutorialMode || AllowAction == null || AllowAction(id);

        enum K { None, Carve, Mark, Blue, Recruit }
        struct Act { public K kind; public bool ok, warn; public int cost; public string label; }

        const int BG = -50;
        // 대장장이·영구 대장간(눈 새기기·각인·도면·불씨) 끔 (사용자 2026-12-18: 눈 강화는 층 사이 상점으로, 허브는 차후 재정비). 켜면 원래대로
        public const bool SmithOn = false;
        Transform fg;                                        // 대장간 전용 오브젝트 묶음 (SmithOn=false면 꺼 둔다)
        static readonly string[] BP = { "forge", "shield", "key" };
        bool built, live, busy, entered, departed, spinLock, charLock; Action<bool> departCb;
        int selDie, selFace; string pMark, pBlue, pRecruit; Act cur;
        bool dark; float darkK; SpriteRenderer bgSr, bgArt; TextMesh nameTx, departLbl; ParticleSystem flamePs;   // 흑화한 대장장이 (불씨 단계)
        int shown;                                           // 칩에 보이는 쇠조각
        int hov = -1; float hovClear; string baseLine = ""; float bubbleT = 1, glowK;
        float accT = 1; Color accFrom, accTo, acc; float nextBlink, nextTap, blinkT;

        Transform smith, anvil, bubble, scrapChip, ringT; SpriteRenderer smithSr, glowSr, ring; Sprite[] smithSp = new Sprite[4]; Vector3 smithBase;
        TextMesh scrapTx, recTx, bubbleTx, sumTx, comboTx, comboTitle, actLbl;
        Transform[] holder = new Transform[3]; GameObject[] dieGo = new GameObject[3];
        FaceV[] net = new FaceV[6]; FaceV carry; Ui.Box netBox;
        FaceV[] rowSample = new FaceV[3]; TextMesh[] rowName = new TextMesh[3], rowFx = new TextMesh[3], rowPrice = new TextMesh[3]; SpriteRenderer[] rowBuy = new SpriteRenderer[3], rowSel = new SpriteRenderer[3];
        // 캐릭터 선택창·스탯창 면: 돌 틀 시트의 청록 판 (사용자 2026-12-19 "괜찮은 색감 채워줘"), 칸은 한 단 어둡게
        static readonly Color TealFace = Gfx.Hex(0x3a5052), TealWell = Gfx.Hex(0x263838);
        static readonly Vector2 CharPanel = new Vector2(-6.56f, -3.96f);   // hub_char_panel 294칸(짝수): 왼쪽 여백 10px (전투 호버 카드·유물 판과 같은 값)
        static readonly int NC = Rules.CharOrder.Length; const float CB = .74f;   // 캐릭터 칸 수·크기 (6칸이 플레이어 패널에 들어가게)
        Ui.Box[] charBox = new Ui.Box[NC]; SpriteRenderer[] charSr = new SpriteRenderer[NC], charBuy = new SpriteRenderer[NC]; TextMesh[] charName = new TextMesh[NC], charCost = new TextMesh[NC];
        Btn actBtn, departBtn; List<SpriteRenderer> accents = new List<SpriteRenderer>();
        float[] faceSc = { 1, 1, 1, 1, 1, 1 }, charSc = { 1, 1, 1, 1, 1, 1 };

        static Color AccentOf(string ch) { switch (ch) { case "mystic": return Gfx.Hex(0x9b7fe0); case "monk": return Gfx.Hex(0xe07a9a); case "gambler": return Gfx.Hex(0xc2477a); case "hunter": return Gfx.Hex(0xd08b5b); case "storm": return Gfx.Hex(0x3fd0c0); default: return Gfx.Hex(0x9aa7bd); } }
        static Color MC(string type) => type == "shield" ? Pal.Blue : type == "key" ? Pal.Violet : Pal.Gold;
        static string MN(string type) => type == "shield" ? "방패" : type == "key" ? "열쇠" : "벼림";
        static string MFx(string type, int lv) => type == "shield" ? (lv >= 2 ? "방어칸에서 눈 2배 +2" : "방어칸에서 눈 2배") : type == "key" ? (lv >= 2 ? "룬을 깸 + 깬 공격 합 +4" : "어떤 룬이든 깸") : (lv >= 2 ? "놓인 칸의 기본 합 +2" : "놓인 칸의 기본 합 +1");
        static string Josa(int v) => v == 6 ? "이" : "가";
        string Cur => Meta.D.selectedChar;

        // ══════════ 구성 ══════════
        void Awake() { Build(); }
        void OnDisable() { Time.timeScale = 1; }

        public void Show(bool on)
        {
            Build(); gameObject.SetActive(on); live = on;
            if (!on) { Time.timeScale = 1; entered = false; busy = false; }
            if (Game.I && Game.I.hud) Game.I.hud.SetMode(on);
        }

        static readonly Color HubBg = Gfx.Hex(0x140c18);   // 전투 벽 가장 어두운 보라 (사용자 12-23: 많이 어둡게)
        void Build()
        {
            if (built) return; built = true;
            Vector3 P(Vector2 v, float z = 0) => new Vector3(v.x, v.y, z);
            bgSr = Ui.Rect(transform, new Vector2(21, 12), HubBg, BG, new Vector3(0, 0, 6), "bg");
            bgArt = Gfx.Backdrop(transform, "title_bg", BG, .45f, 5.9f);   // 타이틀과 같은 대장간 그림, UI 가독성 위해 더 어둡게
            fg = Gfx.Go("forge", transform).transform;
            glowSr = Gfx.GlowSpr(fg, Pal.Ember, 10f, BG + 1, P(Layout.HubForgeLight, 5));
            MakeFlame(P(Layout.HubForgeLight + new Vector2(0, -.6f)));
            bgArt.gameObject.SetActive(false); fg.gameObject.SetActive(false);   // 배경은 전투 필드 보라빛 단색 (사용자 2026-12-23 "배경 그냥 단색으로 가자 필드 보라빛")
            // 상단 바
            Ui.ArtBox(Ui.MakeBox(transform, new Vector2(3.2f, Layout.ChipH), Pal.Panel, Pal.Line, 20, P(Layout.FloorChip), true, "nameChip"), "chip_l"); nameTx = Gfx.TextS(transform, "대장간", Ds.T24, Pal.Ink, 24, P(Layout.FloorChip) + Ds.At(Ds.ChipLFace, Ds.T24));
            scrapChip = Gfx.Go("scrapChip", transform, new Vector3(0, 5.0f, 0)).transform;
            Ui.ArtBox(Ui.MakeBox(scrapChip, new Vector2(3.0f, .64f), Pal.Panel, Pal.Ember, 20, default, true, "box"), "chip_l");
            var icon = Gfx.Go("icon", scrapChip, new Vector3(-1.0f, 0, 0)).transform;
            for (int i = 0; i < 3; i++) { var r = Ui.Rect(icon, new Vector2(.2f, .2f), Color.Lerp(Pal.Ember, Pal.Ivory, i * .25f), 24, new Vector3((i - 1) * .13f, i == 1 ? .08f : -.05f, 0), "frag"); r.transform.localEulerAngles = new Vector3(0, 0, 30 + i * 40); }
            scrapTx = Gfx.TextS(scrapChip, "0", .6f, Pal.Ember, 25, new Vector3(.15f, -.02f, 0));
            Ui.ArtBox(Ui.MakeBox(transform, new Vector2(3.4f, Layout.ChipH), Pal.Panel, Pal.Line, 20, P(new Vector2(5.4f, 5.0f)), true, "recChip"), "chip_l");
            recTx = Gfx.TextS(transform, "", Ds.T24, Pal.Mute, 24, P(new Vector2(5.4f, 5.0f)));
            // 대장장이·모루
            string[] fr = { "smith", "smith_blink", "smith_up", "smith_down" }; for (int i = 0; i < 4; i++) smithSp[i] = Gfx.Art(fr[i], 160);
            var sIdle = Gfx.Strip("smith_idle", false, SmithK); var sHit = Gfx.Strip("smith_strike", false, SmithK);   // 픽셀 대장장이: idle 반복 + 내려치기 2프레임
            if (sIdle != null && sHit != null && sHit.Length >= 2) { smithPx = sIdle; smithSp = new[] { sIdle[0], sIdle[0], sHit[0], sHit[1] }; }
            smithBase = P(Layout.HubBlacksmith, 1);
            smithSr = Gfx.Spr(fg, smithSp[0], Color.white, 8, smithBase, "smith"); smith = smithSr.transform;
            var anPx = Gfx.Strip("smith_anvil_idle", false, 5 / 3f);
            anvil = Gfx.Spr(fg, anPx != null ? anPx[0] : Gfx.Art("smith_anvil", 200), Color.white, 9, P(Layout.HubAnvil, 1), "anvil").transform;
            bubble = Gfx.Go("bubble", fg, P(Layout.HubBubble)).transform;
            Ui.MakeBox(bubble, new Vector2(5.0f, 1.4f), Pal.Panel, Pal.Ember, 30, default, true, "box");
            Ui.Diamond(bubble, .3f, Pal.Panel, 32, new Vector3(-.4f, -.7f, 0), "tail");
            bubbleTx = Gfx.Text(bubble, "", Ds.T24, Pal.Ink, 36, new Vector3(-2.3f, 0, 0), TextAnchor.MiddleLeft);
            // 선반: 실제 3D 주사위
            for (int i = 0; i < 3; i++)
            {
                float x = Layout.HubShelfX[i];
                accents.Add(Ui.Rect(fg, new Vector2(1.3f, .07f), AccentOf("knight"), 10, new Vector3(x, Layout.HubShelfY - .62f, 0), "shelf"));
                holder[i] = Gfx.Go("shelfDie" + i, fg, new Vector3(x, Layout.HubShelfY, Layout.ZDice)).transform;
                dieGo[i] = Dice3D.MakeDieVisual(holder[i], Layout.DieSize); Dice3D.Tint(dieGo[i], Dice3D.DieTint(i));   // 전투와 같은 무지개 색
                Gfx.TextS(fg, (i + 1).ToString(), Ds.T24, Pal.Mute, 12, new Vector3(x + .62f, Layout.HubShelfY - .5f, 0));
            }
            ring = Gfx.Panel(fg, Vector2.one * (Layout.DieSize * 1.3f), Pal.Gold, 11, default, 16, "selRing"); ringT = ring.transform;
            // 면 전개도
            netBox = Ui.MakeBox(fg, new Vector2(6.0f, 4.6f), Pal.Lane, AccentOf("knight"), 2, P(new Vector2(0, .2f)), true, "netBox"); accents.Add(netBox.edge);
            for (int f = 1; f <= 6; f++) net[f - 1] = new FaceV(fg, Layout.NetFaceSize, 20 + f * 10, P(Layout.NetFace(f)));
            carry = new FaceV(fg, .9f, 120, P(Layout.HubAnvil + new Vector2(0, .55f), -1.5f)); carry.t.gameObject.SetActive(false);
            // 요약 + 실행 버튼
            sumTx = Gfx.Text(transform, "", Ds.T24, Pal.Ink, 40, P(Layout.HubSummary));
            actBtn = new Btn(transform, Layout.HubActBtn, Layout.HubActBtnSize, Pal.Gold, Pal.Gold, 40, "act");
            Ui.ArtBox(actBtn.box, "hub_name_plate"); actBtn.enabled = () => cur.kind != K.None && cur.ok && Allow("exec"); actBtn.click = () => { if (!busy) StartCoroutine(DoAct()); };
            actLbl = actBtn.Label("", Ds.T24, Pal.Pip, Ds.At(Ds.HubName, Ds.T24));   // 이름판 크림 면 가운데
            // 각인 목록
            Ui.MakeBox(fg, new Vector2(5.2f, 3.6f), Pal.Panel, Pal.Line, 2, P(Layout.HubEngraveList), true, "engrave");
            for (int r = 0; r < 3; r++)
            {
                float y = Layout.HubEngraveList.y + 1.1f - r * 1.1f, x0 = Layout.HubEngraveList.x - 2.6f, cx = Layout.HubEngraveList.x;
                rowSel[r] = Ui.Rect(fg, new Vector2(4.9f, 1.0f), Pal.Gold, 5, new Vector3(cx, y, 0), "rowSel"); rowSel[r].enabled = false;
                rowBuy[r] = Ui.Rect(fg, new Vector2(4.9f, 1.0f), Pal.Ember, 5, new Vector3(cx, y, 0), "rowBuy"); rowBuy[r].enabled = false;
                Ui.Rect(fg, new Vector2(4.8f, .92f), Pal.Lane, 6, new Vector3(cx, y, 0), "rowBg");
                rowSample[r] = new FaceV(fg, .8f, 10, new Vector3(x0 + .7f, y, 0));
                rowName[r] = Gfx.TextS(fg, MN(BP[r]), Ds.T24, Pal.Ink, 14, new Vector3(x0 + 1.35f, y + .24f, 0), TextAnchor.MiddleLeft);
                rowFx[r] = Gfx.Text(fg, MFx(BP[r], 1), Ds.T24, Pal.Mute, 14, new Vector3(x0 + 1.35f, y - .2f, 0), TextAnchor.MiddleLeft);
                rowPrice[r] = Gfx.TextS(fg, "", Ds.T24, Pal.Ember, 14, new Vector3(x0 + 5.0f, y + .24f, 0), TextAnchor.MiddleRight);
            }
            // 콤보표
            // hub_stat_card_tall (5.94 x 2.18): hub_stat_card 가운데 행 14칸을 이어 구운 판 (사용자 12-23: 환술사 설명 5줄이 아래 틀에 걸침). 아래끝은 예전 그대로(출정 버튼 위 20px), 위로만 28px 자람
            // 안쪽 면 위아래 10 · 왼쪽 20 · 제목 24 + 본문 5줄 (줄 28)
            var comboC = Layout.HubComboTable + new Vector2(0, .14f);
            Ui.ArtBox(Ui.MakeBox(transform, new Vector2(5.94f, 2.18f), TealFace, Pal.Line, 2, P(comboC), true, "combo"), "hub_stat_card_tall");
            comboTitle = Gfx.TextS(transform, "", Ds.T24, Pal.Gold, 14, P(comboC + new Vector2(-2.45f, .71f)), TextAnchor.MiddleLeft);
            comboTx = Gfx.Text(transform, "", Ds.T24, Pal.Ink, 14, P(comboC + new Vector2(-2.45f, .55f)), TextAnchor.UpperLeft); comboTx.lineSpacing = .875f;   // 줄 28px
            // 캐릭터 줄 (전투 화면의 플레이어 패널 자리)
            Ui.ArtBox(Ui.MakeBox(transform, new Vector2(5.88f, 3.28f), TealFace, Pal.Line, 2, P(CharPanel), true, "charPanel"), "hub_char_panel");   // 새 UI 통짜 (사용자 2026-12-22)
            Gfx.TextS(transform, "캐릭터", Ds.T24, Pal.Pip, 24, P(CharPanel) + Ds.At(Ds.HubCharTab, Ds.T24));   // 그림 위쪽 크림 탭
            for (int c = 0; c < NC; c++)
            {
                var p = new Vector3(Layout.HubCharX[c], Layout.HubCharY, 0);
                charBuy[c] = Ui.Rect(transform, new Vector2(CB + .14f, CB + .14f), Pal.Ember, 5, p, "buy"); charBuy[c].enabled = false;
                charBox[c] = Ui.MakeBox(transform, new Vector2(CB, CB), TealWell, Pal.Line, 6, p, true, "charBox", .03f, false);   // 패널 안쪽 칸은 얇은 선
                charSr[c] = Gfx.Spr(transform, null, Color.white, 10, p, "portrait");
                charName[c] = Gfx.TextS(transform, "", Ds.T24, Pal.Ink, 14, new Vector3(p.x, Layout.HubCharY - CB / 2 - Ds.S12, 0), TextAnchor.UpperCenter); charName[c].lineSpacing = .875f;   // 칸 아래 12px, 첫 줄을 한 줄에 맞춘다 (두 줄 이름은 아래로, 줄 28)
                charCost[c] = Gfx.TextS(transform, "", Ds.T24, Pal.Ember, 14, new Vector3(p.x, -4.08f, 0));   // 초상 칸 아래쪽 안: 이름이 두 줄이 될 자리
            }
            // 출정
            // 가운데 큰 캐릭터 idle + 양옆 화살표 (사용자 2026-12-18). 잠긴 캐릭터는 실루엣 + 영입 버튼
            if (!SmithOn) bigSr = Gfx.Spr(transform, null, Color.white, -10, new Vector3(0, BigY, 0), "bigChar");   // 패널(2)·버튼·화살표보다 뒤
            for (int s = 0; s < 2 && !SmithOn; s++)
            {
                int dir = s == 0 ? -1 : 1; var b = arrowBtn[s] = new Btn(transform, new Vector2(dir * (9.6f - .32f - .47f), BigY + .01f), new Vector2(.94f, 1.5f), Pal.Panel, Pal.Gold, 40, "arrow");   // 그림 47x75 (홀수 칸). 화면 맨 끝 양옆, 가장자리 32px (사용자 2026-12-23 "화면 맨 끝 양옆에 둬")
                b.enabled = () => !busy; b.click = () => StepChar(dir); Ui.ArtBox(b.box, dir < 0 ? "hub_arrow_l" : "hub_arrow_r");   // 화살표는 그림에 있음
            }
            if (!SmithOn) BuildAscend();
            departBtn = new Btn(transform, Layout.EndBtn, Layout.EndBtnSize, Pal.Gold, Pal.Gold, 40, "depart");
            Ui.ArtBox(departBtn.box, "end_turn_btn"); departBtn.enabled = () => Allow("go") && (!dark || Meta.EmberReady); departBtn.click = () => { if (!busy) StartCoroutine(Depart()); };
            departLbl = Gfx.Display(departBtn.Label("출정", Ds.T36, Pal.Pip, Ds.EndOne)); departBtn.Label("[E]", Ds.T12, Pal.Pip, Ds.EndKey, TextAnchor.MiddleLeft);   // 전투 턴 종료와 같은 자리: 금 면 가운데 한 줄, [E]는 오른쪽 위 구석
            fg.gameObject.SetActive(SmithOn);
            acc = AccentOf("knight"); RefreshAll(true);
        }

        // 할 일이 없으면 빈 크림 판을 숨긴다
        void SetAct(string s) { Ui.Set(actLbl, s); actBtn.root.gameObject.SetActive(s != "—"); }

        void MakeFlame(Vector3 pos)
        {
            var g = Gfx.Go("flame", fg, pos); var ps = flamePs = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = true; m.startLifetime = 1f; m.startSpeed = .3f; m.startSize = new ParticleSystem.MinMaxCurve(.12f, .24f); m.startColor = Pal.Ember; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.playOnAwake = false;
            var em = ps.emission; em.rateOverTime = 8;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(.8f, .1f, .1f);
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local; v.x = 0; v.y = 1.2f; v.z = 0;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Pal.Ember, 0), new GradientColorKey(Pal.Red, 1) }, new[] { new GradientAlphaKey(.9f, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sortingOrder = 5; var mat = new Material(Gfx.Additive()); mat.mainTexture = Gfx.Glow().texture; r.sharedMaterial = mat;
            ps.Play();
        }

        // ══════════ 화면 갱신 ══════════
        void RefreshAll(bool snap = false)
        {
            var d = Meta.D;
            for (int i = 0; i < 3; i++) if (dieGo[i]) Dice3D.ShowFace(dieGo[i], Mathf.Max(1, d.faces[i]));
            RefreshNet(); RefreshRows(); RefreshChars(); RefreshCombo(); RefreshAct();
            RefreshAscend();
            Ui.Set(recTx, dark ? "◀  불씨 " + d.emberSel + "단계  ▶" : "최고 " + d.best + "층 · 승리 " + d.wins); recTx.color = dark ? Theme.Patina : Pal.Mute;
            if (snap) { shown = d.scrap; SetScrapText(); }
        }
        void SetScrapText() { Ui.Set(scrapTx, shown.ToString()); if (Game.I && Game.I.hud) Game.I.hud.SetScrap(shown); } // Hud 상단 칩도 같은 값

        void RefreshNet()
        {
            int nextF = Meta.NextFace(selDie);
            for (int f = 1; f <= 6; f++)
            {
                var fv = net[f - 1]; bool lk = f > Meta.Faces(selDie); var m = Meta.MarkAt(selDie, f);
                bool nxt = lk && f == nextF; int cost = lk ? Rules.FaceCost[f] : 0;
                fv.Set(f, lk, lk ? null : m.type, lk ? 0 : m.lv, lk ? cost.ToString() : "", nxt ? Pal.Ember : Pal.Mute);
                fv.sel.enabled = selFace == f; fv.t.gameObject.SetActive(true);
                if (dark && !lk) { if (Meta.IsRusted(selDie, f)) fv.body.color = Theme.Rust; else if (Meta.IsDark(selDie, f)) fv.body.color = Theme.Soot; }
            }
        }
        void RefreshRows()
        {
            for (int r = 0; r < 3; r++)
            {
                string tp = BP[r]; bool has = Meta.HasBlueprint(tp);
                rowSample[r].Set(4, false, tp, 1); rowSample[r].body.color = has ? Pal.Ivory : Color.Lerp(Pal.Ivory, Pal.Abyss, .6f);
                rowFx[r].color = has ? Pal.Mute : Pal.Line; rowName[r].color = has ? Pal.Ink : Pal.Mute;
                Ui.Set(rowPrice[r], has ? "" : "🔒 도면 " + Rules.BlueprintCost);
                rowSel[r].enabled = pMark == tp || pBlue == tp;
            }
        }
        // 이름은 모두 24px: 칸(.91)보다 긴 이름은 두 줄로 ("견습 기사" → 견습/기사, "폭풍술사" → 폭풍/술사)
        static string NameLines(string n)
        {
            if (Ui.TextW(n, .24f) <= .76f) return n;
            int sp = n.IndexOf(' ');
            return sp > 0 ? n.Substring(0, sp) + "\n" + n.Substring(sp + 1) : n.Substring(0, n.Length / 2) + "\n" + n.Substring(n.Length / 2);
        }
        void RefreshChars()
        {
            for (int c = 0; c < NC; c++)
            {
                string id = Rules.CharOrder[c]; var def = Rules.CHARS[id]; bool own = Meta.Owns(id);
                SetCharArt(c, id, own);
                Ui.Set(charName[c], NameLines(def.name)); charName[c].color = own ? Pal.Ink : Pal.Mute;   // 잠겨도 이름은 보인다 (사용자 2026-12-22)
                Ui.Set(charCost[c], own ? "" : def.cost.ToString());
                charBox[c].SetEdge(id == View ? AccentOf(id) : Pal.Line);
            }
            RefreshBig();
        }
        // 가운데 큰 캐릭터: 보유면 idle 반복, 잠겼으면 실루엣 한 장
        const float BigY = 1.2f, BigFit = 5f, BustH = 9.62f;   // BustH: 962px = 1080 - 118
        SpriteRenderer bigSr; HubBustFx bustFx; Btn[] arrowBtn = new Btn[2];
        string View => pRecruit ?? Cur;
        void RefreshBig()
        {
            if (!bigSr) return; string id = View;
            // 새 도트 상반신 (사용자 2026-12-23): 위끝 ≈ y=118px(상단 바 아래) ~ 화면 맨 아래, 가운데. 잠겼으면 같은 그림 실루엣
            var bust = Gfx.Art("px/hub_bust/" + id + (Meta.Owns(id) ? "" : "_sil"), 100);
            if (!bustFx) bustFx = Gfx.Go("bustFx", bigSr.transform).AddComponent<HubBustFx>();
            if (bust) { PxAnim.On(bigSr, null); bigSr.sprite = bust; float h = bust.bounds.size.y, k = Mathf.Max(1, Mathf.Floor(BustH / h)); bigSr.transform.localScale = Vector3.one * k; bigSr.transform.localPosition = new Vector3(0, -5.4f + h * k / 2, 0); }   // 도트: 1080p에서 아트 1px = 화면 k px (정수배), 아래끝은 화면 맨 아래
            bool fx = bust && Meta.Owns(id); bigSr.enabled = !fx; if (fx) bustFx.Set(id, bust); else bustFx.Off();   // 보유: 숨쉬기·빛·후광·파티클 (HubBustFx 가 상반신을 두 조각으로 그림). 잠김: 실루엣 한 장, 연출 끔
            if (bust) return;
            bigSr.transform.localPosition = new Vector3(0, BigY, 0);
            // 큰 상반신 (160px 셀): 보유면 idle 반복, 잠겼으면 같은 그림의 실루엣. 없으면 아래 예전 초상으로
            if (Meta.Owns(id) ? PxArt.Show(bigSr, "char_" + id + "_big", BigFit) : ShowStill(Gfx.Strip("char_" + id + "_big_sil", false))) return;
            if (Meta.Owns(id) && PxArt.Show(bigSr, "char_" + id, BigFit)) return;
            var f = Gfx.Strip("char_" + id + (Meta.Owns(id) ? "_idle" : "_sil"), false); PxAnim.On(bigSr, null);
            bigSr.sprite = f != null ? f[0] : Gfx.Art("char_" + id + (Meta.Owns(id) ? "" : "_sil"));
            if (bigSr.sprite) { var sz = bigSr.sprite.bounds.size; bigSr.transform.localScale = Vector3.one * Gfx.PxStep(BigFit / Mathf.Max(sz.x, sz.y)); }
        }
        bool ShowStill(Sprite[] f)
        {
            if (f == null) return false; PxAnim.On(bigSr, null); bigSr.sprite = f[0];
            var sz = bigSr.sprite.bounds.size; bigSr.transform.localScale = Vector3.one * Gfx.PxStep(BigFit / Mathf.Max(sz.x, sz.y)); return true;
        }
        public void StepChar(int dir)
        {
            if (busy) return; int v = Array.IndexOf(Rules.CharOrder, View);
            ClickChar((v + dir + NC) % NC);
        }
        void RefreshCombo()
        {
            var def = Rules.CHARS[View]; bool own = Meta.Owns(View);   // 잠긴 캐릭터를 보는 중이면 그 캐릭터 정보 (출정은 Depart에서 막음)
            Ui.Set(comboTitle, (own ? "" : "잠김 · ") + def.name + " · 체력 " + def.hp + " · 리롤 " + def.rerolls);
            Ui.Set(comboTx, Ui.Wrap("페어 ×" + Ui.Num(def.pair) + " · 스트레이트 ×2 · 트리플 ×" + Ui.Num(def.triple) + "\n" + def.desc + "\n스킬 " + Rules.SkillName(def.skill) + (def.relic != null ? " · 고유 유물 " + Rules.Relic(def.relic).name : ""), Ds.T24, 5.04f));
        }

        void RefreshAct()
        {
            var d = Meta.D; var a = new Act { kind = K.None }; int n = selDie + 1; string sum = n + "번 주사위 · 면을 골라 봐.";
            if (!SmithOn && pRecruit == null) { cur = a; Ui.Set(sumTx, ""); sumTx.color = Pal.Ink; SetAct("—"); return; }
            if (dark) { cur = a; Ui.Set(sumTx, Ui.Wrap(DarkSummary(), Ds.T24, 5.8f)); sumTx.color = Meta.EmberReady ? Theme.Patina : Pal.Ink; SetAct("—"); return; }
            if (pRecruit != null) { var def = Rules.CHARS[pRecruit]; a.kind = K.Recruit; a.cost = def.cost; a.label = "영입 " + a.cost; sum = def.name + " 영입"; }
            else if (pBlue != null) { a.kind = K.Blue; a.cost = Rules.BlueprintCost; a.label = "도면 해금 " + a.cost; sum = MN(pBlue) + " 도면 해금 · " + MFx(pBlue, 1); }
            else if (selFace > Meta.Faces(selDie))
            {
                if (selFace == Meta.NextFace(selDie)) { a.kind = K.Carve; a.cost = Meta.CarveCost(selDie); a.label = "새기기 " + a.cost; sum = n + "번 주사위 · " + selFace + "의 눈 새기기"; }
            }
            else if (selFace > 0)
            {
                sum = n + "번 주사위 · " + selFace + "의 눈 · 각인을 골라 봐.";
                if (pMark != null)
                {
                    string block = Meta.MarkBlock(selDie, selFace, pMark);
                    if (block != null) sum = block;
                    else
                    {
                        var om = Meta.MarkAt(selDie, selFace); bool up = Meta.IsUpgrade(selDie, selFace, pMark); bool over = Meta.HasMark(selDie, selFace) && !up;
                        a.kind = K.Mark; a.cost = Meta.MarkCostFor(selDie, selFace, pMark); a.label = (up ? "강화 " : over ? "덮어쓰기 " : "벼리기 ") + a.cost;
                        sum = n + "번 주사위 · " + selFace + "의 눈 → " + MN(pMark) + " Lv" + (up ? 2 : 1) + " (" + MFx(pMark, up ? 2 : 1) + ")";
                        if (over) { sum += "\n기존 " + MN(om.type) + " Lv" + om.lv + "은 사라집니다"; a.warn = true; }
                    }
                }
            }
            else if (pMark != null) sum = n + "번 주사위 · " + MN(pMark) + "을 새길 면을 골라 봐.";
            if (a.kind != K.None) { a.ok = d.scrap >= a.cost; if (!a.ok) sum = "쇠조각 " + (a.cost - d.scrap) + " 부족"; }
            cur = a; Ui.Set(sumTx, Ui.Wrap(sum, Ds.T24, 5.8f)); sumTx.color = a.kind != K.None && !a.ok ? Pal.Red : a.warn ? Pal.Gold : Pal.Ink;
            SetAct(a.kind == K.None ? "—" : a.label);
        }

        // ══════════ 대사 ══════════
        static readonly string[] IdleLines = {
            "눈이 늘면 합은 커지지만, 같은 눈은 덜 나오지.", "한 주사위만 6까지 올려서 큰 한 방으로 쓰는 것도 길이야.",
            "각인은 면의 값을 안 바꿔. 덧붙일 뿐이지.", "모루는 거짓말을 안 해. 두들긴 만큼 단단해져.", "쇠조각은 쓰라고 있는 거야. 쌓아 두면 녹슬어." };
        public void Say(string line) { baseLine = line; ShowLine(line); }
        void ShowLine(string line) { Ui.Set(bubbleTx, line.IndexOf('<') >= 0 ? line : Ui.Wrap(line, .27f, 4.6f)); bubbleT = 0; } // 리치 텍스트(<color>)는 줄바꿈하지 않음
        string HoverLine(int id)
        {
            if (id == 1) return dark ? "불을 끄려면 날 다시 누르게." : Meta.EmberOpen ? "날 눌러 보게. 화덕에 불씨를 남겨 뒀지." : "뭘 쳐다보나. 일감이나 가져와.";
            if (id == 3 || id == 4) return EmberLine(Meta.EmberSel);
            if (id == 2) return "쇠조각은 거짓말을 안 해. 쓴 만큼 단단해지지.";
            if (id >= 10 && id < 13) { int i = id - 10; return (i + 1) + "번 주사위로군. 눈이 " + Meta.Faces(i) + "개 새겨져 있어." + (Meta.Faces(i) < 6 ? "" : " 더 새길 데가 없네."); }
            if (id >= 20 && id < 26)
            {
                int f = id - 19;
                if (f > Meta.Faces(selDie)) return f == Meta.NextFace(selDie) ? f + "의 눈이라… 쇠조각 " + Meta.CarveCost(selDie) + "개면 새겨 주지." : "앞 눈부터 새겨야지.";
                var m = Meta.MarkAt(selDie, f); return Meta.HasMark(selDie, f) ? "이 면엔 " + MN(m.type) + " Lv" + m.lv + "이 들어 있어. 더 벼리거나 덮어쓸 수 있네." : "잘 새겨진 " + f + "의 눈이야. 각인을 얹어 볼까?";
            }
            if (id >= 30 && id < 33)
            {
                string tp = BP[id - 30]; string fx = tp == "forge" ? "벼림은 이 면이 놓인 칸의 합을 올려. 싸구려 같아도 쌓이면 무섭지." : tp == "shield" ? "방패는 방어칸에서 눈을 두 배로 쳐 줘. 지키는 주사위에 써." : "열쇠는 어떤 룬이든 열고 들어가지. 룬 골렘 킬러야.";
                return Meta.HasBlueprint(tp) ? fx : fx + " 도면부터 사게, " + Rules.BlueprintCost + "개.";
            }
            if (id >= 40 && id < 40 + NC)
            {
                switch (Rules.CharOrder[id - 40]) { case "gambler": return "주사위를 굴리는 게 아니라 주사위에 굴려지는 친구지."; case "hunter": return "말수는 적은데, 빗맞히는 걸 못 봤어."; case "storm": return "저 친구 옆에선 쇠붙이를 들지 말게."; case "mystic": return "눈 한 번 깜빡이면 적이 할 일을 잊어버리지."; case "monk": return "숨 한 번 고르면 상처가 닫힌다더군."; default: return "견습 기사. 한 줄을 꿰뚫는 창이지."; }
            }
            if (id == 50) return "벌써 가나? 살아서 돌아와. 외상은 안 받아.";
            if (id == 51) return cur.kind != K.None && !cur.ok ? "쇠조각이 모자라네. 한 판 더 뛰고 오게." : "";
            return "";
        }

        // ══════════ 입력 ══════════
        static bool In(Vector2 m, Vector2 c, Vector2 s) => Mathf.Abs(m.x - c.x) <= s.x / 2 && Mathf.Abs(m.y - c.y) <= s.y / 2;
        int HitTest(Vector2 m)
        {
            if (SmithOn) for (int i = 0; i < 3; i++) if (In(m, new Vector2(Layout.HubShelfX[i], Layout.HubShelfY), Vector2.one)) return 10 + i;
            if (SmithOn) for (int f = 1; f <= 6; f++) if (In(m, Layout.NetFace(f), Vector2.one * Layout.NetFaceSize)) return 19 + f;
            if (SmithOn) for (int r = 0; r < 3; r++) if (In(m, new Vector2(Layout.HubEngraveList.x, Layout.HubEngraveList.y + 1.1f - r * 1.1f), new Vector2(4.9f, 1.0f))) return 30 + r;
            for (int c = 0; c < NC; c++) if (In(m, new Vector2(Layout.HubCharX[c], Layout.HubCharY), Vector2.one * CB)) return 40 + c;
            if (In(m, Layout.EndBtn, Layout.EndBtnSize)) return 50;
            if (In(m, Layout.HubActBtn, Layout.HubActBtnSize)) return 51;
            if (dark && In(m, new Vector2(5.4f, 5.0f), new Vector2(3.4f, Layout.ChipH))) return m.x < 5.4f ? 3 : 4;
            if (SmithOn && In(m, Layout.HubBlacksmith, Vector2.one * 3f)) return 1;
            if (In(m, new Vector2(0, 5f), new Vector2(3f, .64f))) return 2;
            return 0;
        }

        // 공개: QA/튜토리얼도 같은 경로로 클릭을 흉내 낸다
        public void ClickDie(int i)
        {
            if (!SmithOn || busy || i < 0 || i > 2 || !Allow("shelf" + i)) return;
            Ui.Snd("hub_select"); selDie = i; selFace = 0; pBlue = pRecruit = null;
            RefreshNet(); RefreshRows(); RefreshAct(); StartCoroutine(Unfold());
        }
        public void ClickFace(int f)
        {
            if (!SmithOn || busy || f < 1 || f > 6) return;
            if (dark) { DarkFace(f); return; }
            if (f > Meta.Faces(selDie) && f != Meta.NextFace(selDie)) { Ui.Snd("ui_deny"); Say("앞 눈부터 새겨야지."); return; }
            if (!Allow("face" + f)) return;
            Ui.Snd("hub_select"); selFace = f; pBlue = pRecruit = null; RefreshNet(); RefreshRows(); RefreshAct();
        }
        public void ClickRow(int r)
        {
            if (!SmithOn || busy || !Allow("mark_" + BP[r])) return; if (dark) { Ui.Snd("ui_deny"); Say("불씨를 지핀 동안엔 벼리지 않아. 날 다시 누르면 꺼지네."); return; } string tp = BP[r]; Ui.Snd("hub_select");
            if (!Meta.HasBlueprint(tp)) { pBlue = tp; pRecruit = null; Say(MFx(tp, 1) + ". 도면 " + Rules.BlueprintCost + "."); }
            else
            {
                pMark = tp; pBlue = pRecruit = null; if (selFace > Meta.Faces(selDie)) selFace = 0;
                var b = selFace > 0 ? Meta.MarkBlock(selDie, selFace, tp) : null; if (b != null) Say(b);
            }
            RefreshNet(); RefreshRows(); RefreshAct();
        }
        public void ClickChar(int c)
        {
            if (busy || !Allow("char_" + Rules.CharOrder[c])) return; string id = Rules.CharOrder[c];
            if (Meta.Owns(id)) { if (Cur == id && pRecruit == null) return; Meta.Select(id); if (dark) RefreshAll(); pRecruit = null; StartCoroutine(SelectFx(c)); }
            else { Ui.Snd("hub_select"); pRecruit = id; pBlue = null; Say(HoverLine(40 + c)); RefreshRows(); RefreshChars(); RefreshCombo(); RefreshAct(); }
        }

        // ══════════ 흑화한 대장장이 (불씨 단계, design/gdd/ember-ascension.md) ══════════
        static readonly string[] EmberRules = { "", "고른 눈이 나오면 0 (녹 덩어리, 다시 굴려 털어 낸다)", "각인 하나를 그을린다 (각인이 없으면 녹 하나 더)", "보스는 체력 절반에서 곧바로 움직인다", "막 사이 회복이 절반", "녹 하나 더", "휴식 회복 25%" };
        static string EmberLine(int L) => L <= 0 ? "" : "불씨 " + L + "단계 (쇠조각 +" + (L * 10) + "%) — " + EmberRules[L] + (L > 1 ? ". 앞 단계 것도 전부." : ".");
        string DarkSummary()
        {
            int L = Meta.EmberSel; string s = "불씨 " + L + "단계 · 녹 " + Meta.RustCount + "/" + Meta.RustNeed + (Meta.DarkNeed > 0 ? " · 그을림 " + Meta.DarkCount + "/" + Meta.DarkNeed : "");
            return s + "\n" + (Meta.EmberReady ? "준비됐어. 녹슨 탑으로." : DarkNeedLine());
        }
        string DarkNeedLine() => Meta.RustCount < Meta.RustNeed ? "면을 눌러 녹슬게 할 눈을 골라 (3 이상)." : Meta.DarkCount < Meta.DarkNeed ? "각인 있는 면을 눌러 그을릴 걸 골라." : "준비됐어.";
        void DarkLabels()
        {
            if (nameTx) Ui.Set(nameTx, dark ? "녹슨 대장간" : "대장간");
            if (departLbl) Ui.Set(departLbl, dark ? "녹슨 탑" : "출정");
            if (flamePs) { var m = flamePs.main; m.startColor = dark ? Theme.Patina : Pal.Ember; }
        }
        // 대장장이를 누르면 흑화 ↔ 평소 (불씨가 열린 뒤에만)
        public void ClickSmith()
        {
            if (!SmithOn || busy || TutorialMode) return;
            if (!Meta.EmberOpen) { Say("뭘 쳐다보나. 끝까지 갔다 오면 그때 보여 줄 게 있지."); return; }
            dark = !dark; Meta.SetEmber(dark ? Mathf.Max(1, Meta.D.emberLast) : 0);
            selFace = 0; pMark = pBlue = pRecruit = null; DarkLabels(); RefreshAll(); StartCoroutine(DarkFx());
            Ui.Snd("forge_whoosh", dark ? .6f : 1.1f, .8f);
            Say(dark ? "…망치를 거꾸로 들 시간이군. 불씨 " + Meta.EmberSel + "단계. 무엇을 녹여 주랴? (◀ ▶로 단계)" : "불씨는 덮어 두지. 평소대로 하세.");
        }
        IEnumerator DarkFx() { SmithPose(2, new Vector2(.2f, .1f), false); yield return Tw.Wait(.15f); SmithPose(0, Vector2.zero, false); }
        public void ClickEmber(int dir)
        {
            if (busy || !dark) return; int L = Meta.EmberSel + dir, max = Meta.EmberUnlocked();
            if (L < 1 || L > max) { Ui.Snd("ui_deny"); Say(L > max ? "아직 그 불은 못 지펴. " + max + "단계를 먼저 넘어 보게." : "더 낮출 순 없어. 끄려면 날 누르게."); return; }
            Meta.SetEmber(L); Ui.Snd("hub_select", 1 + L * .05f); RefreshAll(); Say(EmberLine(L));
        }
        void DarkFace(int f)
        {
            if (f > Meta.Faces(selDie)) { Ui.Snd("ui_deny"); Say("새기지도 않은 눈은 녹일 것도 없지."); return; }
            var why = Meta.ToggleFace(selDie, f);
            if (why != null) { Ui.Snd("ui_deny"); Say(why); return; }
            Ui.Snd("hub_select", Meta.IsRusted(selDie, f) || Meta.IsDark(selDie, f) ? .7f : 1.1f); selFace = f;
            Say(Meta.IsRusted(selDie, f) ? (selDie + 1) + "번 주사위의 " + f + ", 녹슬었네. 그 눈이 나오면 녹 덩어리야." : Meta.IsDark(selDie, f) ? "그 각인은 이번엔 잠들어 있겠지." : "도로 닦아 줬어.");
            RefreshNet(); RefreshAct();
        }

        void Update()
        {
            if (!live || !built) return; float dt = Time.deltaTime, tt = Time.time;
            glowK = Mathf.MoveTowards(glowK, entered ? 1 : 0, dt * 2.5f);
            darkK = Mathf.MoveTowards(darkK, dark ? 1 : 0, dt * 2f); var gc = Color.Lerp(Pal.Ember, Theme.Patina, darkK);
            glowSr.color = new Color(gc.r, gc.g, gc.b, Mathf.Lerp(.30f, .38f, Mathf.PerlinNoise(tt * 2.2f, 3.1f)) * glowK);
            smithSr.color = Color.Lerp(Color.white, Theme.DarkSmith, darkK); bgSr.color = Color.Lerp(HubBg, Theme.HubDark, darkK); if (bgArt) { var bc = Color.Lerp(new Color(.55f, .55f, .55f), Theme.DarkSmith * .55f, darkK); bc.a = 1; bgArt.color = bc; Gfx.Cover(bgArt); }
            if (!busy)
            {
                if (smithPx == null) smith.localScale = new Vector3(1, 1 + .015f * (1 + Mathf.Sin(tt * 6.2832f / 2.6f)), 1);
                if (tt > nextBlink) { nextBlink = tt + UnityEngine.Random.Range(2.5f, 5f); blinkT = tt + .12f; }
                smithSr.sprite = smithPx != null ? smithPx[(int)(tt * 6) % smithPx.Length] : tt < blinkT ? smithSp[1] : smithSp[0];
                if (SmithOn && entered && tt > nextTap) { nextTap = tt + UnityEngine.Random.Range(6f, 9f); StartCoroutine(IdleTap()); }
            }
            if (bubbleT < 1) { bubbleT = Mathf.Min(1, bubbleT + dt * 5); float s = Ease.OutBack(bubbleT); bubble.localScale = new Vector3(s, s, 1); }
            if (accT < 1) { accT = Mathf.Min(1, accT + dt * 4); acc = Color.Lerp(accFrom, accTo, accT); foreach (var s in accents) s.color = s == netBox.edge ? Ui.EdgeTint(acc) : acc; }
            for (int i = 0; i < 3; i++)
            {
                if (spinLock) continue;
                var p = holder[i].localPosition; float y = Layout.HubShelfY + (i == selDie ? .15f : 0); p.y += (y - p.y) * (1 - Mathf.Exp(-12 * dt)); holder[i].localPosition = p;
                holder[i].localRotation = Quaternion.Euler(0, tt * 20f + i * 70f, 0);
            }
            ringT.localPosition = new Vector3(Layout.HubShelfX[selDie], holder[selDie].localPosition.y, 1);
            ring.enabled = !spinLock || !busy;
            // 살 수 있는 것에 Ember 맥동 (바이블 B22-5)
            float pulse = .4f + .5f * (.5f + .5f * Mathf.Sin(tt * 6.2832f)); int scrap = Meta.D.scrap; bool can = scrap >= Meta.CheapestOption(); int nx = Meta.NextFace(selDie);
            for (int f = 1; f <= 6; f++) { var b = net[f - 1].buy; b.enabled = f == nx && nx <= 6 && scrap >= Meta.CarveCost(selDie) && !busy; if (b.enabled) b.color = new Color(Pal.Ember.r, Pal.Ember.g, Pal.Ember.b, pulse); }
            for (int r = 0; r < 3; r++) { rowBuy[r].enabled = !Meta.HasBlueprint(BP[r]) && scrap >= Rules.BlueprintCost && !busy; if (rowBuy[r].enabled) rowBuy[r].color = new Color(Pal.Ember.r, Pal.Ember.g, Pal.Ember.b, pulse * .5f); }
            for (int c = 0; c < NC; c++) { string id = Rules.CharOrder[c]; charBuy[c].enabled = !Meta.Owns(id) && scrap >= Rules.CHARS[id].cost && !busy; if (charBuy[c].enabled) charBuy[c].color = new Color(Pal.Ember.r, Pal.Ember.g, Pal.Ember.b, pulse); }
            departBtn.pulseAmp = can ? 0 : .03f;
            bool modal = Game.I && Game.I.hud && Game.I.hud.Modal;   // 업적·도감·규칙 창이 떠 있으면 대장간 입력·말풍선을 막는다
            var m = Ui.Mouse(); int h = busy || modal ? 0 : HitTest(m);
            for (int f = 0; f < 6; f++) { float tg = selFace == f + 1 ? 1.06f : h == 20 + f ? 1.03f : 1; faceSc[f] += (tg - faceSc[f]) * (1 - Mathf.Exp(-16 * dt)); if (!busy) net[f].t.localScale = new Vector3(net[f].t.localScale.x < .99f && faceSc[f] < 1.001f ? net[f].t.localScale.x : faceSc[f], faceSc[f], 1); }
            for (int c = 0; c < NC; c++)
            {
                float tg = Rules.CharOrder[c] == Cur ? 1.1f : h == 40 + c ? 1.04f : 1; charSc[c] += (tg - charSc[c]) * (1 - Mathf.Exp(-14 * dt));
                if (!charLock) { charBox[c].t.localScale = Vector3.one * charSc[c]; charSr[c].transform.localScale = Vector3.one * charSc[c]; }
            }
            if (!TutorialMode && h != hov)
            {
                hov = h; string line = h == 0 ? "" : HoverLine(h);
                if (line != "") { hovClear = 0; ShowLine(line); } else hovClear = .3f;
            }
            if (hov == 0 && hovClear > 0) { hovClear -= dt; if (hovClear <= 0) ShowLine(baseLine); }
            actBtn.Tick(m, !busy && !modal, dt); departBtn.Tick(m, !busy && !modal, dt); foreach (var ab in arrowBtn) ab?.Tick(m, !busy && !modal, dt); if (ascRoot && ascRoot.gameObject.activeSelf) foreach (var ab in ascBtn) ab.Tick(m, !busy && !modal, dt);
            if (busy) { Time.timeScale = Input.GetMouseButton(0) ? 2.5f : 1f; return; }
            if (modal) return;
            if (Input.GetMouseButtonDown(0))
            {
                if (h >= 10 && h < 13) ClickDie(h - 10); else if (h >= 20 && h < 26) ClickFace(h - 19);
                else if (h >= 30 && h < 33) ClickRow(h - 30); else if (h >= 40 && h < 40 + NC) ClickChar(h - 40);
                else if (h == 1) ClickSmith(); else if (h == 3 || h == 4) ClickEmber(h == 3 ? -1 : 1);
            }
            if (!SmithOn && (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))) StepChar(-1);
            if (!SmithOn && (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))) StepChar(1);
            if (!SmithOn && (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))) StepAscend(1);
            if (!SmithOn && (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))) StepAscend(-1);
            if (Input.GetKeyDown(KeyCode.Alpha1)) ClickDie(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ClickDie(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ClickDie(2);
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)) PressDepart();
            if (Input.GetKeyDown(KeyCode.F6)) { Meta.AddScrap(100); RefreshAll(); StartCoroutine(CountTo(Meta.D.scrap, .3f)); }   // 디버그: 쇠조각 +100 (사용자 2026-12-17)
        }

        // ══════════ 흐름 ══════════
        // 출정 버튼이 눌려 연출이 끝나면 끝난다. depart(true) 도 불러 준다.
        public IEnumerator Run(Action<bool> depart)
        {
            Build(); departCb = depart; departed = false; Show(true); yield return Enter();
            if (!SmithOn && !TutorialMode && Meta.EmberOpen && !Meta.Flag("ascendSeen")) yield return AscendIntro();
            while (!departed) yield return null;
            entered = false;
        }
        public void PressDepart() { if (!busy && Allow("go")) StartCoroutine(Depart()); }

        // B21: 런에서 번 쇠조각이 위에서 보유량 칩으로 쏟아지고 숫자가 올라간다. 연출만 한다 —
        // 쇠조각은 Game.CommitRun(→ Meta.CommitRun)이 결과 화면 전에 이미 더해 저장했다. 칩은 (보유 - earned)에서 센다.
        public IEnumerator Settle(int earned)
        {
            Build(); Show(true); shown = Mathf.Max(0, Meta.D.scrap - earned); SetScrapText(); busy = true;
            yield return Enter(); yield return Tw.Wait(.2f);
            Fly(new Vector3(0, 6.2f, 0), new Vector3(0, 5.0f, 0), Mathf.Min(20, 6 + earned / 4), .6f, Pal.Ember);
            yield return CountTo(Meta.D.scrap, .6f, true);
            busy = false; Time.timeScale = 1; RefreshAct();
        }

        // B22: 진입 — 화덕 불빛, 대장장이 고개 듦, 말풍선
        IEnumerator Enter()
        {
            if (entered) yield break; entered = true; departed = false;
            if (Game.I && Game.I.sfx) Game.I.sfx.PlayMusic("hub");
            if (SmithOn) Ui.Snd("forge_whoosh", 1, .6f); nextTap = Time.time + 5; nextBlink = Time.time + 2;
            dark = SmithOn && Meta.EmberOpen && Meta.EmberSel > 0; DarkLabels(); selFace = 0; pMark = pBlue = pRecruit = null; RefreshAll(!SmithOn);   // 대장장이가 없으면 불씨(흑화)도 없다 · 정산 연출이 없으면 보유 쇠조각을 바로 보인다
            string line = !Meta.Tip("hubSeen") ? "쇠조각을 주워 왔군. 그 주사위, 눈이 셋뿐이잖나." : Meta.D.lastResult == 2 ? Rules.MON[Rules.STAGES[Rules.STAGES.Length - 1].boss].name + "까지 쓰러뜨렸다고? 허, 그 주사위 좀 보세." : Meta.D.lastResult == 1 ? "살아 왔으면 됐어. 눈 하나 더 새기자고." : IdleLines[UnityEngine.Random.Range(0, IdleLines.Length)];
            if (!TutorialMode) Meta.SetTip("hubSeen");
            if (SmithOn && Meta.EmberOpen && !Meta.Tip("emberSeen") && !TutorialMode) { Meta.SetTip("emberSeen"); line = "허, 끝까지 갔다 왔군. 화덕에 불씨를 남겨 두지. 날 눌러 보게."; }
            else if (dark) line = "녹슨 탑에서 살아 왔나. 이번엔 뭘 녹여 줄까?";
            Say(line);
            StartCoroutine(Tw.Run(.25f, Ease.OutBack, k => smith.localRotation = Quaternion.Euler(0, 0, Mathf.LerpUnclamped(8, 0, k)), smith));
            yield return Tw.Wait(.25f);
        }

        IEnumerator CountTo(int target, float dur, bool tick = false)
        {
            int a = shown, last = a, acc2 = 0;
            yield return Tw.Run(dur, Ease.OutQuad, k => { shown = Mathf.RoundToInt(Mathf.Lerp(a, target, k)); if (shown != last) { acc2 += Mathf.Abs(shown - last); last = shown; SetScrapText(); if (tick && acc2 >= 2) { acc2 = 0; Ui.Snd("scrap_tally", 1, .5f); } } });
            shown = target; SetScrapText(); StartCoroutine(Tw.Punch(scrapChip, .12f, .25f));
        }

        void Fly(Vector3 from, Vector3 to, int n, float dur, Color col)
        {
            for (int i = 0; i < n; i++) StartCoroutine(FlyOne(from + new Vector3(UnityEngine.Random.Range(-.6f, .6f), 0, 0), to + new Vector3(UnityEngine.Random.Range(-.3f, .3f), 0, 0), dur, i * (dur * .5f / Mathf.Max(1, n)), col));
        }
        IEnumerator FlyOne(Vector3 a, Vector3 b, float dur, float delay, Color col)
        {
            yield return Tw.Wait(delay);
            var g = Ui.Diamond(transform, .16f, col, 90, a, "fly"); float rot = UnityEngine.Random.Range(0, 90f);
            yield return Tw.Run(dur, Ease.InQuad, k => { if (g) { g.transform.localPosition = Vector3.Lerp(a, b, k) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * .5f, 0); g.transform.localEulerAngles = new Vector3(0, 0, rot + k * 200); } });
            if (g) Destroy(g.gameObject);
        }

        // B22-6: 가운데 면에서부터 펼쳐짐
        IEnumerator Unfold()
        {
            int[] order = { 2, 6, 3, 4, 1, 5 };
            for (int i = 0; i < 6; i++) { var tr = net[order[i] - 1].t; StartCoroutine(Tw.Run(.15f, Ease.OutBack, k => { if (tr) tr.localScale = new Vector3(Mathf.Max(.01f, k), 1, 1); })); yield return Tw.Wait(.03f); }
        }

        IEnumerator IdleTap()
        {
            if (busy) yield break; smithSr.sprite = smithSp[2]; yield return Tw.Wait(.18f); if (busy) yield break;
            smithSr.sprite = smithSp[3]; Spark(AnvilTop(), 4); Ui.Snd("anvil_strike", 1, .4f); StartCoroutine(Tw.Squash(anvil, .04f, .2f)); yield return Tw.Wait(.12f);
        }
        Vector3 AnvilTop() => transform.TransformPoint(new Vector3(Layout.HubAnvil.x, Layout.HubAnvil.y + .45f, -1.6f));
        void Spark(Vector3 pos, int n) { Gfx.Burst(pos, Pal.Ember, n, 3f, .12f, .4f, 1.5f, 85); }

        // B25 선택
        IEnumerator SelectFx(int c)
        {
            Ui.Snd("char_select"); string id = Rules.CharOrder[c]; accFrom = acc; accTo = AccentOf(id); accT = 0;
            var tr = charSr[c].transform; StartCoroutine(Tw.Run(.4f, null, k => tr.localEulerAngles = new Vector3(0, 0, Mathf.Sin(k * Mathf.PI * 4) * 8 * (1 - k)), tr));
            RefreshBig();   // 펀치는 안 함: 빠르게 넘기면 캐릭터마다 다른 배율이 덮여 쓰인다
            var ct = comboTx.transform; var ctt = comboTitle.transform; Vector3 a = ct.localPosition, b = ctt.localPosition;
            yield return Tw.Run(.1f, null, k => { ct.localPosition = a + new Vector3(0, k * .2f, 0); ctt.localPosition = b + new Vector3(0, k * .2f, 0); });
            RefreshChars(); RefreshCombo(); RefreshAct(); RefreshAscend();
            yield return Tw.Run(.1f, null, k => { ct.localPosition = a - new Vector3(0, (1 - k) * .2f, 0); ctt.localPosition = b - new Vector3(0, (1 - k) * .2f, 0); });
            ct.localPosition = a; ctt.localPosition = b; Say(HoverLine(40 + c));
        }

        // ══════════ 실행 (구매 + 연출) ══════════
        public IEnumerator ActAndWait() { yield return DoAct(); }
        IEnumerator DoAct()
        {
            if (busy || cur.kind == K.None || !cur.ok || !Allow("exec")) yield break;
            busy = true; var a = cur; int die = selDie, face = selFace; string mk = pMark, bp = pBlue, rc = pRecruit;
            switch (a.kind)
            {
                case K.Carve: yield return ForgeFx(die, face, null, false); break;
                case K.Mark: yield return ForgeFx(die, face, mk, Meta.IsUpgrade(die, face, mk)); break;
                case K.Blue: yield return BlueFx(bp); break;
                case K.Recruit: yield return RecruitFx(rc); break;
            }
            busy = false; Time.timeScale = 1; RefreshAll();
        }

        // 캐릭터 카드 그림: 픽셀 스트립(2/3배 = 1080p 2px 텍셀)이 있으면 idle 반복, 잠긴 캐릭터는 실루엣 한 장
        void SetCharArt(int c, string id, bool own)
        {
            var th = Gfx.Art("px/hub_thumb/" + id, 50);   // 반실사 썸네일 36px → 72px (1080p 2배 nearest, 사용자 2026-12-23). 잠기면 어둡게
            if (th) { PxAnim.On(charSr[c], null); charSr[c].sprite = th; charSr[c].color = own ? Color.white : LockedThumb; return; }
            var f = Gfx.Strip("char_" + id + (own ? "_idle" : "_sil"), false, PxArt.Frames("char_" + id + "_big") != null ? 1 / 3f : .5f);   // 칸(.82u) 안에 내용물(72px셀 68px, 48px셀 45px)이 ~.68u로 들어가게 (예전 4/9·2/3은 .9u라 칸 밖으로 튐)
            PxAnim.On(charSr[c], own ? f : null);
            charSr[c].sprite = f != null ? f[0] : Gfx.Art("char_" + id + (own ? "" : "_sil"), 512f / .8f);
        }
        static readonly Color LockedThumb = new Color(.28f, .24f, .34f, 1);
        const float SmithK = 2;   // 대장장이 픽셀 배율 (1080p 6px 텍셀, 허브 전경 인물이라 크게). 모루는 5/3
        Sprite[] smithPx;

        void SmithPose(int frame, Vector2 off, bool squash)
        {
            smithSr.sprite = smithSp[frame]; smith.localPosition = smithBase + (Vector3)off; smith.localScale = squash ? new Vector3(.96f, 1.05f, 1) : Vector3.one;
        }

        // B23 눈 새기기 / B24 벼리기·강화
        IEnumerator ForgeFx(int die, int face, string type, bool up)
        {
            bool carve = type == null; var om = Meta.MarkAt(die, face); string oType = om.type; int oLv = om.lv;
            Color heat = carve ? Pal.Ember : MC(type); float[] tints = up ? new[] { .5f, 1f } : new[] { .3f, .6f, 1f };
            bool ok = carve ? Meta.Carve(die) : Meta.Mark(die, face, type); if (!ok) yield break;
            StartCoroutine(CountTo(Meta.D.scrap, .5f));
            Fly(new Vector3(0, 5f, 0), new Vector3(Layout.HubAnvil.x, Layout.HubAnvil.y + .3f, 0), carve ? 8 : 6, .25f, Pal.Ember);
            var fv = net[face - 1]; Vector3 np = fv.t.localPosition, ap = new Vector3(Layout.HubAnvil.x, Layout.HubAnvil.y + .62f, -1.5f); float big = Layout.NetFaceSize / .9f;
            if (carve) carry.Set(face, true, null, 0, ""); else carry.Set(face, false, oType, oLv);
            carry.Heat(Color.white, 0); carry.t.localScale = Vector3.one * big; carry.t.localPosition = np; carry.t.gameObject.SetActive(true); fv.t.gameObject.SetActive(false);
            yield return Tw.Wait(.1f);
            yield return Tw.Run(.3f, Ease.InOutQuad, k => { carry.t.localPosition = Vector3.Lerp(np, ap, k) + new Vector3(0, Mathf.Sin(k * Mathf.PI) * .8f, 0); carry.t.localScale = Vector3.one * Mathf.Lerp(big, 1, k); });
            Ui.Snd("land_thud"); StartCoroutine(Tw.Squash(anvil, .05f, .2f));
            SmithPose(2, new Vector2(.75f, -.2f), true); yield return Tw.Wait(.2f);
            for (int k = 0; k < tints.Length; k++)
            {
                bool last = k == tints.Length - 1;
                SmithPose(3, new Vector2(.75f, -.5f), false);
                Ui.Snd("anvil_strike", Mathf.Pow(2, 2 * k / 12f)); Spark(AnvilTop(), 14); Gfx.Burst(AnvilTop(), Pal.Ivory, 1, 0, .6f, .1f, 0, 86);
                StartCoroutine(Tw.Squash(anvil, .06f, .2f)); if (Game.I) Game.I.Shake(last ? .05f : .03f, .15f);
                carry.Heat(last ? Color.white : heat, last ? 1 : tints[k] * .6f);
                if (carve && k >= 1) carry.Ghost(true, new Color(1, 1, 1, last ? 1 : .6f));
                yield return Tw.Wait(.07f);
                SmithPose(2, new Vector2(.75f, -.2f), false); yield return Tw.Wait(.15f);
            }
            // 식힘: 흰 링 → 상아색 + 눈 찍힘 + 김
            var ringFx = Ui.Ring(transform, 1f, Pal.Ivory, 92, new Vector3(ap.x, ap.y, -1.5f), "fxRing"); Ui.Snd("quench");
            StartCoroutine(Tw.Run(.25f, Ease.OutCubic, k => { if (ringFx) { ringFx.transform.localScale = Vector3.one * 2.2f * k; ringFx.color = new Color(1, 1, 1, 1 - k); } }));
            Gfx.Burst(AnvilTop() + Vector3.up * .3f, new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, .3f), 8, 1.1f, .35f, .9f, -.3f, 85);
            carry.Set(face, false, carve ? null : type, carve ? 0 : (up ? 2 : 1)); int pc = carry.PipCount;
            for (int i = 0; i < pc; i++) carry.PipScale(i, 0);
            for (int i = 0; i < pc; i++) { int ii = i; carry.PipScale(ii, 1.4f); StartCoroutine(Tw.Run(.12f, Ease.OutQuad, k => carry.PipScale(ii, Mathf.Lerp(1.4f, 1, k)))); Ui.Snd("ui_hover", 1.2f + i * .08f, .5f); yield return Tw.Wait(.04f); }
            Ui.Snd(carve ? "face_unlock" : "relic_get", 1, .8f);
            if (up) Gfx.Burst(AnvilTop(), MC(type), 10, 2f, .12f, .4f, 0, 85);
            yield return Tw.Wait(.2f); if (ringFx) Destroy(ringFx.gameObject);
            SmithPose(0, Vector2.zero, false);
            yield return Tw.Run(.3f, Ease.OutBack, k => { carry.t.localPosition = Vector3.LerpUnclamped(ap, np, k); carry.t.localScale = Vector3.one * Mathf.LerpUnclamped(1, big, k); });
            carry.t.gameObject.SetActive(false); RefreshNet(); fv.t.gameObject.SetActive(true); StartCoroutine(Tw.Punch(fv.t, .12f, .25f));
            if (carve) { Dice3D.ShowFace(dieGo[die], face); StartCoroutine(SpinShelf(die)); }
            Say(carve ? "이제 " + face + Josa(face) + " 나온다." : MN(type) + (up ? " Lv2. 제법 단단해졌군." : " Lv1. 잘 박혔어."));
            yield return Tw.Wait(.25f);
        }
        IEnumerator SpinShelf(int die)
        {
            spinLock = true; var h = holder[die];
            yield return Tw.Run(.4f, Ease.OutCubic, k => h.localRotation = Quaternion.Euler(0, Mathf.Lerp(0, 360, k), 0));
            spinLock = false;
        }

        // B24 도면 해금
        IEnumerator BlueFx(string tp)
        {
            int r = Array.IndexOf(BP, tp); if (!Meta.UnlockBlueprint(tp)) yield break;
            StartCoroutine(CountTo(Meta.D.scrap, .4f)); Ui.Snd("relic_get");
            Gfx.Burst(transform.TransformPoint(rowSample[r].t.localPosition + new Vector3(0, 0, -1)), Pal.Mute, 6, 2.5f, .12f, .4f, 1.5f, 95);
            var tr = rowSample[r].t; StartCoroutine(Tw.Run(.5f, Ease.InOutQuad, k => tr.localEulerAngles = new Vector3(0, 0, k * 360), tr));
            yield return Tw.Wait(.3f); pBlue = null; pMark = tp; RefreshRows(); RefreshAct();
            Say(MN(tp) + " 도면이야. " + MFx(tp, 1) + ". 새길 면을 골라 보게."); yield return Tw.Wait(.3f);
        }

        // B25 영입
        IEnumerator RecruitFx(string id)
        {
            int c = Array.IndexOf(Rules.CharOrder, id); if (!Meta.Recruit(id)) yield break;
            StartCoroutine(CountTo(Meta.D.scrap, .5f)); Fly(new Vector3(0, 5f, 0), new Vector3(Layout.HubCharX[c], Layout.HubCharY, 0), 8, .25f, Pal.Ember);
            yield return Tw.Wait(.3f); var tr = charSr[c].transform; charLock = true; Vector3 b = tr.localPosition;
            yield return Tw.Run(.4f, null, k => tr.localPosition = b + new Vector3(Mathf.Sin(k * Mathf.PI * 6) * .04f, 0, 0)); tr.localPosition = b;
            var flash = Ui.Rect(transform, Vector2.one * 1.3f, Color.white, 95, b, "flash"); Ui.Snd("char_unlock");
            SetCharArt(c, id, true); Ui.Set(charName[c], NameLines(Rules.CHARS[id].name)); Ui.Set(charCost[c], "");
            if (bigSr) { Meta.Select(id); RefreshBig(); StartCoroutine(Tw.Punch(bigSr.transform, .12f, .3f)); }   // 영입하면 가운데 그 캐릭터로
            Color ac = AccentOf(id); var rg = Ui.Ring(transform, 1f, ac, 94, b, "burst");
            StartCoroutine(Tw.Run(.4f, Ease.OutCubic, k => { if (rg) { rg.transform.localScale = Vector3.one * 2f * k; rg.color = new Color(ac.r, ac.g, ac.b, 1 - k); } }));
            yield return Tw.Wait(.1f); Destroy(flash.gameObject); charLock = false; pRecruit = null;
            accFrom = acc; accTo = ac; accT = 0; RefreshChars(); RefreshCombo(); Say(HoverLine(40 + c)); yield return Tw.Wait(.5f); if (rg) Destroy(rg.gameObject);
        }

        // B26 출정
        IEnumerator Depart()
        {
            if (busy || !Allow("go")) yield break;
            if (dark && !Meta.EmberReady) { Ui.Snd("ui_deny"); Say(DarkNeedLine()); yield break; }
            if (!SmithOn && pRecruit != null) { Ui.Snd("ui_deny"); departBtn.Deny(); yield break; }   // 잠긴 캐릭터를 보는 중: 영입하거나 넘겨야 출정
            busy = true;
            Ui.Snd("depart"); SmithPose(2, new Vector2(.2f, .1f), false); Say(dark ? "녹슨 탑으로 가게. 살아 오면 또 녹여 주지." : "살아서 돌아와.");
            spinLock = true; for (int i = 0; i < 3; i++) StartCoroutine(DieHop(holder[i], i * .06f));
            int sc = Array.IndexOf(Rules.CharOrder, Cur); var ct = charBox[sc].t; var cs = charSr[sc].transform; charLock = true;
            yield return Tw.Run(.2f, Ease.OutQuad, k => { ct.localScale = cs.localScale = Vector3.one * Mathf.Lerp(1.1f, 1.3f, k); });
            yield return Tw.Run(.2f, Ease.OutQuad, k => { ct.localScale = cs.localScale = Vector3.one * Mathf.Lerp(1.3f, 1.0f, k); });
            yield return Tw.Wait(.2f);
            SmithPose(0, Vector2.zero, false); charLock = false; spinLock = false;
            departed = true; busy = false; Time.timeScale = 1; departCb?.Invoke(true);
        }
        IEnumerator DieHop(Transform h, float delay)
        {
            yield return Tw.Wait(delay); Vector3 a = h.localPosition, b = new Vector3(a.x, -3.4f, a.z); float rx = UnityEngine.Random.Range(180, 360);
            yield return Tw.Run(.3f, Ease.InQuad, k => { h.localPosition = Vector3.Lerp(a, b, k); h.localRotation = Quaternion.Euler(rx * k, 20, 0); });
        }

        // ══════════ 승천 (불씨 단계) — 대장간 없이 따로 고른다 (사용자 2026-12-19) ══════════
        // 눈먼 왕을 처음 쓰러뜨리면 열림 연출 뒤 오른쪽 위 패널이 나타난다. 녹은 고르지 않고 자동 (MetaRules.AutoRust)
        static readonly string[] AscRules = { "", "1번 주사위의 3이 녹슨다 (나오면 0)", "3번 주사위의 3도 녹슨다", "보스가 체력 절반에서 곧바로 움직인다", "막 사이 회복이 절반", "2번 주사위의 3도 녹슨다", "층 사이 휴식 회복 25%" };
        static readonly Vector2 AscPos = new Vector2(6.6f, 2.15f), AscSize = new Vector2(5.2f, 4.1f);
        Transform ascRoot; TextMesh ascLv, ascHead, ascTx; Btn[] ascBtn = new Btn[2]; Ui.Box ascBox;
        void BuildAscend()
        {
            ascRoot = Gfx.Go("ascend", transform, new Vector3(AscPos.x, AscPos.y, 0)).transform;
            ascBox = Ui.MakeBox(ascRoot, AscSize, TealFace, Theme.Patina, 2, default, true, "ascBox");
            ascHead = Gfx.TextS(ascRoot, "", Ds.T24, Pal.Gold, 14, new Vector3(-2.35f, 1.75f, 0), TextAnchor.MiddleLeft);
            for (int s = 0; s < 2; s++)
            {
                int dir = s == 0 ? -1 : 1; var b = ascBtn[s] = new Btn(ascRoot, new Vector2(dir * 1.5f, 1.12f), new Vector2(.7f, .7f), Pal.Panel, Pal.Gold, 20, "ascArrow");
                b.center = AscPos + b.center; b.enabled = () => !busy; b.click = () => StepAscend(dir); b.Label(dir < 0 ? "◀" : "▶", Ds.T24, Pal.Gold, default);   // center는 월드 좌표 (히트 테스트)
            }
            ascLv = Gfx.TextS(ascRoot, "", Ds.T36, Pal.Ember, 14, new Vector3(0, 1.12f, 0));
            ascTx = Gfx.Text(ascRoot, "", Ds.T24, Pal.Ink, 14, new Vector3(-2.35f, .62f, 0), TextAnchor.UpperLeft);
        }
        void RefreshAscend()
        {
            if (!ascRoot) return; bool open = Meta.EmberOpen && !TutorialMode && (Meta.Flag("ascendSeen") || ascIntro);
            ascRoot.gameObject.SetActive(open); if (!open) return;
            int L = Meta.RunEmber, max = Meta.EmberUnlocked(); var def = Rules.CHARS[Cur];
            Ui.Set(ascHead, "승천 · 불씨   " + def.name + " 최고 " + Meta.EmberBest() + " / 열림 " + max);
            Ui.Set(ascLv, L <= 0 ? "끔" : L + "단계"); ascLv.color = L <= 0 ? Pal.Mute : Pal.Ember;
            var sb = new System.Text.StringBuilder(L <= 0 ? "평소 난이도. ▶로 불씨를 지핀다 (W/S)." : "쇠조각 +" + L * 10 + "% · " + (L == Rules.EmberMax ? "마지막 단계" : L == max ? "깨면 " + (L + 1) + "단계가 열린다" : ""));
            for (int i = 1; i <= L; i++) sb.Append("\n" + i + ". " + AscRules[i]);
            Ui.Set(ascTx, sb.ToString()); ascTx.color = L <= 0 ? Pal.Mute : Pal.Ink;
            ascBox.SetEdge(L <= 0 ? Pal.Line : Theme.Patina);
            if (departLbl) Ui.Set(departLbl, L > 0 ? "승천 " + L : "출정");
        }
        public void StepAscend(int dir)
        {
            if (busy || SmithOn || !Meta.EmberOpen || TutorialMode) return;
            int L = Meta.RunEmber + dir, max = Meta.EmberUnlocked();
            if (L < 0 || L > max) { Ui.Snd("ui_deny"); ascBtn[dir < 0 ? 0 : 1].Deny(); return; }
            Meta.SetEmber(L); Ui.Snd("hub_select", 1 + L * .05f); RefreshAscend();
            if (L > 0) Gfx.Burst(new Vector3(AscPos.x, AscPos.y + 1.12f, -1), L >= 4 ? Theme.Patina : Pal.Ember, 6 + L * 2, 1.6f, .1f, .5f, -1.5f, 60);
        }
        // 열림 연출: 화면이 어두워지고 불씨 하나가 피어올라 글자가 뜬 뒤, 불씨가 패널로 날아가 패널이 켜진다
        bool ascIntro;
        IEnumerator AscendIntro()
        {
            busy = true; const int O = 200; var root = Gfx.Go("ascIntro", transform, new Vector3(0, 0, -3)).transform;
            var dim = Ui.Rect(root, new Vector2(24, 14), Pal.Abyss, O, default, "dim"); dim.color = new Color(0, 0, 0, 0);
            var glow = Gfx.GlowSpr(root, Pal.Ember, 0f, O + 1, new Vector3(0, .9f, 0)); glow.color = new Color(Pal.Ember.r, Pal.Ember.g, Pal.Ember.b, .55f); var core = Ui.Diamond(root, .5f, Pal.Gold, O + 2, new Vector3(0, .9f, 0)).transform; core.localScale = Vector3.zero;
            var title = Gfx.TextS(root, "승천 해금", 1.0f, Pal.Gold, O + 4, new Vector3(0, -.75f, 0)); title.transform.localScale = Vector3.zero;
            var sub = Gfx.Text(root, "눈먼 왕이 쓰러지고, 꺼진 탑에 불씨가 남았다.\n불씨 단계 1~6 · 단계마다 쇠조각 +10% · 캐릭터마다 따로 오른다", Ds.T24, Pal.Ink, O + 4, new Vector3(0, -1.85f, 0)); sub.color = new Color(1, 1, 1, 0);
            var hint = Gfx.Text(root, "클릭해서 계속", Ds.T24, Pal.Mute, O + 4, new Vector3(0, -2.6f, 0)); sumTx.gameObject.SetActive(false); actBtn.root.gameObject.SetActive(false); hint.color = new Color(1, 1, 1, 0);
            Ui.Snd("forge_whoosh", .7f, .9f);
            yield return Tw.Run(.5f, Ease.OutQuad, k => dim.color = new Color(0, 0, 0, .82f * k), dim);
            yield return Tw.Run(.6f, Ease.OutBack, k => { core.localScale = Vector3.one * k; core.localEulerAngles = new Vector3(0, 0, 45 + 180 * k); glow.transform.localScale = Vector3.one * 5f * k; }, core);
            Gfx.Burst(new Vector3(0, .9f, -3.5f), Pal.Ember, 40, 4f, .14f, .9f, -2f, O + 3); Gfx.Burst(new Vector3(0, .9f, -3.5f), Pal.Gold, 16, 2.5f, .1f, .7f, -1f, O + 3);
            Ui.Snd("relic_get", .8f, 1f);
            yield return Tw.Run(.35f, Ease.OutBack, k => title.transform.localScale = Vector3.one * k, title);
            yield return Tw.Run(.4f, null, k => { sub.color = new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, k); hint.color = new Color(Pal.Mute.r, Pal.Mute.g, Pal.Mute.b, k * .8f); }, sub);
            for (float t = 0; t < 5f && !(t > .4f && Input.GetMouseButtonDown(0)); t += Time.deltaTime) { core.localEulerAngles = new Vector3(0, 0, 45 + Time.time * 40); yield return null; }
            // 불씨가 패널로
            ascIntro = true; RefreshAscend(); ascRoot.localScale = Vector3.zero; Vector3 a = core.position, b = new Vector3(AscPos.x, AscPos.y, core.position.z);
            Ui.Snd("forge_whoosh", 1.2f, .7f);
            yield return Tw.Run(.45f, Ease.InQuad, k => { core.position = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f; core.localScale = Vector3.one * (1 - .6f * k); dim.color = new Color(0, 0, 0, .82f * (1 - k)); title.color = sub.color = hint.color = new Color(1, 1, 1, 1 - k); glow.color = new Color(Pal.Ember.r, Pal.Ember.g, Pal.Ember.b, .55f * (1 - k)); }, core);
            Gfx.Burst(new Vector3(AscPos.x, AscPos.y, -1), Pal.Ember, 30, 3.5f, .12f, .7f, -1.5f, 60); Ui.Snd("scrap_get", .9f, .8f);
            Destroy(root.gameObject);
            yield return Tw.Run(.35f, Ease.OutBack, k => ascRoot.localScale = Vector3.one * k, ascRoot);
            sumTx.gameObject.SetActive(true); actBtn.root.gameObject.SetActive(true); Meta.SetFlag("ascendSeen"); busy = false;
        }

        // ══════════ 튜토리얼 훅 ══════════
        public Vector3 WorldOf(string target)
        {
            Vector2 p = Vector2.zero;
            if (target == "smith") p = Layout.HubBlacksmith; else if (target == "scrap") p = new Vector2(0, 5.0f); else if (target == "exec") p = Layout.HubActBtn; else if (target == "go") p = Layout.EndBtn;
            else if (target.StartsWith("shelf")) p = new Vector2(Layout.HubShelfX[int.Parse(target.Substring(5))], Layout.HubShelfY);
            else if (target.StartsWith("face")) p = Layout.NetFace(int.Parse(target.Substring(4)));
            return transform.TransformPoint(new Vector3(p.x, p.y, 0));
        }
    }
}
