// 튜토리얼 연출 (W-tut): 고정 판 4턴 스크립트, 어둡게+꺾쇠+손가락+말풍선, 한 번만 뜨는 팁, 대장간 첫 방문 안내. 규격: design/tutorial.md
// 어둡게 = 강조 영역을 뺀 직사각형들로 화면을 덮는다(구멍 뚫기). 그래서 3D 주사위·HUD의 정렬 순서를 건드리지 않는다.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DiceKnight
{
    public class Tutorial : MonoBehaviour
    {
        // ── 영속 플래그: Meta 저장(MetaData.flags) 하나에 둔다. QA 분리는 Meta.Prefix ──
        public static bool Done { get => Flag("tut_done"); set => Meta.SetFlag("tut_done", value); }
        public static bool HubPending => Hub.SmithOn && Done && !Flag("tut_hub") && Meta.D.scrap >= Rules.FaceCost[4];   // 대장간 안내. 대장장이를 허브에서 뺀 동안(SmithOn=false)은 안 뜬다
        static bool Flag(string k) => Meta.Flag(k);
        static void SetFlag(string k) => Meta.SetFlag(k);

        public bool BlocksKeys => scripted || hubMode;
        public bool SuppressBlankTip => scripted;       // 스크립트 3턴 동안 민면 넘어짐 팁 금지 (tutorial.md §8)

        // ── 스크립트 데이터 (RulesTest도 쓴다) ──
        public static readonly int[][] TurnDice = { new[] { 3, 3, 1 }, new[] { 3, 2, 2 }, new[] { 2, 2, 3 }, new[] { 3, 3, 3 } };
        public static readonly int[] Reroll2 = { 3, 1 };   // 2턴: 3을 잠그고 리롤하면 주사위 1·2가 나올 눈 → 페어 9 + 1 = 퍼펙트 둘
        public const int Turns = 4;   // 대본 턴 수 (1 퍼펙트 · 2 잠금+리롤 · 3 방어 · 4 트리플 관통)

        // §2 고정 판. 시작 유물 없음, 체력은 캐릭터 기본
        public static State BuildState(int seed)
        {
            var S = Rules.NewGame(seed, new Loadout { faces = new[] { 3, 3, 3 } }); S.relics.Clear(); S.block = 0;   // 대본 판은 유물 없이 (고유 유물은 1층 뒤에 받는다)
            Mon M(string t, int hp, int cd) { var m = Rules.Mk(t, 0, S); m.hp = m.max = hp; m.cd = cd; return m; }
            S.cols = new List<List<Mon>> {
                new List<Mon> { M("bat", 6, 3), M("slime", 9, 1) },   // 1턴: 박쥐 6-1-파편 4 = 1. 뒤 슬라임은 3턴에 내려와 바로 공격 (방어 단계)
                new List<Mon> { M("slime", 9, 4) },                   // 1턴 가운데: 페어 9 = 퍼펙트
                new List<Mon> { M("goblin", 13, 3), M("bat", 6, 2), M("slime", 9, 3) } };   // 고블린 13-파편 4 = 9 → 2턴 페어 9 (대기 3: 2턴에 받을 공격 없음). 뒤 박쥐+슬라임은 4턴 관통 대상
            S.rows = 3; S.bossCol = -1; S.reinf = new List<string> { "imp" }; S.reinfEvery = 3; S.reinfCd = 4;   // 적 턴마다 증원 카운트가 준다 → 4턴 끝에 증원
            S.freeze = false; S.curse = 0; S.turn = 1;
            ForceDice(S, 1); return S;
        }
        public static void ForceDice(State S, int turn)
        {
            var v = TurnDice[turn - 1];
            for (int i = 0; i < S.dice.Count && i < 3; i++) { var d = S.dice[i]; d.v = v[i]; d.mark = null; d.at = Rules.Tray; d.locked = false; }
        }
        // 스크립트가 바라는 최종 배치 (2턴은 리롤이 끝난 [3,3,1])
        public static void ScriptPlace(State S, int turn)
        {
            var D = S.dice;
            if (turn == 1) { D[0].at = 1; D[1].at = 1; D[2].at = 0; }   // 가운데 슬라임 9에 페어 9 = 퍼펙트
            else if (turn == 2) { D[1].v = Reroll2[0]; D[2].v = Reroll2[1]; D[0].at = 2; D[1].at = 2; D[2].at = 0; }   // 리롤 뒤 [3,3,1]: 고블린 9에 페어 9, 박쥐 1에 1
            else if (turn == 3) { D[0].at = Rules.Def; D[1].at = Rules.Def; D[2].at = 0; }
            else { for (int i = 0; i < 3; i++) { D[i].v = 3; D[i].at = 2; } }
        }

        // ── 상태 ──
        Game g; State S => g.S;
        bool scripted, hubMode, relicDone, picking, stepActive, handShown, tipBusy, returnWatch, blockShown;
        int curCode, rollCount, stepsDone; float lastAct = -99;
        Func<int, int, bool> curPlace; bool curReroll, curEnd;
        Func<PtrCmd> ptrFn; Coroutine ptrCo;

        struct PtrCmd { public bool ok, click; public Vector3 a, b; public int val; }
        static readonly Vector3 TipOff = new Vector3(-.071f, .257f, 0);   // hand.png 스프라이트 중심 → 검지 끝 (0.7u 크기 기준)

        // ── 시각 요소 ──
        Transform root, ghost; TextMesh ghostTxt; SpriteRenderer handSr;
        readonly List<SpriteRenderer> dimPool = new List<SpriteRenderer>();
        readonly List<Transform[]> frames = new List<Transform[]>(); int frameN; readonly List<Transform> frameRoots = new List<Transform>();
        GameObject stepBubble, sideBubble;
        readonly List<float> xs = new List<float>(); readonly List<Vector2> ivs = new List<Vector2>();
        static readonly Color DimCol = new Color(11 / 255f, 8 / 255f, 20 / 255f, .6f);
        const int OrdDim = 200, OrdFrame = 205, OrdBubble = 210, OrdGhost = 238, OrdHand = 240;

        void Awake()
        {
            root = Gfx.Go("TutVis", transform, new Vector3(0, 0, Layout.ZTut)).transform;
            var hf = Gfx.Strip("hand_idle", false, 2 / 3f); var hs = hf != null ? hf[0] : Gfx.Art("hand", 256 / .7f);   // 픽셀 손
            handSr = Gfx.Spr(root, hs != null ? hs : Gfx.Disc(), Color.white, OrdHand, default, "hand"); handSr.enabled = false;
            if (hs == null) handSr.transform.localScale = Vector3.one * .3f;
            var gp = Gfx.Panel(root, new Vector2(.6f, .6f), new Color(Pal.Ivory.r, Pal.Ivory.g, Pal.Ivory.b, .4f), OrdGhost, default, 12, "ghost");
            ghost = gp.transform; ghostTxt = Gfx.Text(ghost, "", Ds.T36, new Color(Pal.Pip.r, Pal.Pip.g, Pal.Pip.b, .6f), OrdGhost + 1); ghost.gameObject.SetActive(false);
        }
        void Start() { g = Game.I; if (g && g.dice) { g.dice.OnBlankTip += OnBlank; g.dice.OnHand += OnHand; } }
        void OnDestroy() { if (g && g.dice) { g.dice.OnBlankTip -= OnBlank; g.dice.OnHand -= OnHand; } }

        void Update()
        {
            float s = 1.075f + .075f * Mathf.Cos(Time.time * Mathf.PI * 2 / .6f);
            for (int i = 0; i < frameN; i++) frameRoots[i].localScale = new Vector3(s, s, 1);
            // 안전망: 허용 안 된 턴 종료는 되돌린다 (Game.Turn 쪽 AllowEnd 검사가 정식 방법)
            if (scripted && stepActive && !curEnd && g.phase == Phase.Input && g.endRequested) g.endRequested = false;
        }

        // ═══════════════ 계약 API (Game이 부른다) ═══════════════
        public bool AllowPlace(int die, int at)
        {
            if (!scripted) return true;
            bool ok = curPlace != null && curPlace(die, at);
            if (!ok) lastAct = -99;     // 되돌리고 손가락이 다시 시범
            return ok;
        }
        public bool AllowReroll() => !scripted || curReroll;
        public bool AllowEnd() => !scripted || curEnd;

        public void BeforeRoll(State s, List<int> idx)
        {
            if (!scripted || s.turn != 2) return;
            rollCount++;
            foreach (int i in idx) { s.dice[i].v = i == 0 ? 3 : Reroll2[Mathf.Min(i, 2) - 1]; s.dice[i].mark = null; }
        }

        public void OnChange(State s)
        {
            if (g == null) g = Game.I;
            if (scripted && s.turn <= Turns)
            {
                bool ch = false;
                for (int i = 0; i < s.dice.Count; i++)
                {
                    var d = s.dice[i]; if (d.at != Rules.Tray || d.curse) continue;
                    bool want = curCode == 22 ? i == 0 : curCode == 21 ? d.locked && i == 0 : false;   // 2턴: 3(0번)만 잠글 수 있다
                    if (d.locked != want) { d.locked = want; ch = true; if (curCode == 21) lastAct = -99; }
                }
                if (ch) { g.dice.Sync(s); g.hud.Sync(s); }
            }
            else if (!scripted && !returnWatch && !Flag("tip_return") && s.dice.Exists(d => d.at != Rules.Tray)) { returnWatch = true; StartCoroutine(ReturnWatch(s.turn)); }
        }

        // 방패가 막는 순간 (BoardView가 부르면 정확, 안 불러도 BlockWatch가 상태 변화로 대신 띄운다)
        public void OnBlock()
        {
            if (blockShown || !scripted) return; blockShown = true;
            StartCoroutine(Side("**막았다!** 방어는 매 턴 사라진다", 1.5f, new Vector2(-4.6f, -1.6f), Layout.DefSlot));
        }

        // ═══════════════ 튜토리얼 한 판 ═══════════════
        public IEnumerator Run(Game game)
        {
            g = game; var S0 = BuildState(g.seed != 0 ? g.seed : Environment.TickCount); g.S = S0;
            scripted = true; relicDone = false; picking = false; blockShown = false; stepsDone = 0;   // 첫 판은 강제: 건너뛰기 없음 (사용자 2026-12-20)
            g.phase = Phase.Busy;
            g.board.Build(S0); g.hud.Sync(S0); g.dice.Sync(S0);
            yield return g.board.FloorIntro(S0);
            for (; ; )
            {
                int turn = S.turn; Coroutine sc = null;
                if (scripted && turn <= Turns) { if (turn > 1) ForceDice(S, turn); rollCount = 0; sc = StartCoroutine(TurnScript(turn)); }
                yield return g.Turn();
                if (sc != null) StopCoroutine(sc);
                Hide();
                while (picking) yield return null;
                if (S.hp <= 0) break;
                if (Rules.Cleared(S)) { yield return g.board.FloorClear(S); break; }
                if (!relicDone && turn >= Turns)
                {
                    if (scripted) { scripted = false; yield return Side("이제 직접! 먼저 **유물**을 하나 고르자", 1.5f, new Vector2(0, 1.5f), new Vector2(0, 0)); }
                    yield return RelicPick();
                }
                scripted = false;
                Rules.StartTurn(S);
            }
            scripted = false; Done = true;
            // 이하 Game.Run 루프 본문과 동일 (튜토리얼 런도 진짜 런)
            for (; ; )
            {
                if (S.hp <= 0) { g.CommitRun(false); g.phase = Phase.Over; yield return g.hud.GameOver(S, false); yield break; }
                if (S.stage == Rules.STAGES.Length - 1) { g.CommitRun(true); g.phase = Phase.Over; yield return g.hud.GameOver(S, true); yield break; }
                yield return g.BetweenFloors();
                yield return g.Floor();
            }
        }

        IEnumerator RelicPick()
        {
            if (relicDone) yield break; relicDone = true; picking = true; Hide();
            var uq = Rules.Ch(S).relic; var list = uq != null ? new List<RelicDef> { Rules.Relic(uq) } : Rules.Offer(S);   // 고유 유물이 있으면 그것을 받는다
            string pick = null; yield return g.hud.PickRelic(list, false, id => pick = id, uq != null ? "고유 유물" : null, uq != null ? Rules.Ch(S).name + "의 유물. 버릴 수 없다" : null);
            if (pick == null && uq != null) pick = uq;
            if (pick != null) Rules.PickRelic(S, pick);
            g.hud.Sync(S); picking = false; Done = true;
        }

        // ═══════════════ 단계표 ═══════════════
        IEnumerator TurnScript(int turn)
        {
            while (g.phase != Phase.Input) yield return null;
            int[] codes = turn == 1 ? new[] { 11, 12, 13, 16, 17, 14, 15 } : turn == 2 ? new[] { 21, 22, 23, 24, 25, 26 } : turn == 3 ? new[] { 31, 32, 33, 34, 35 } : new[] { 41, 44, 45, 42, 43 };
            foreach (int c in codes)
            {
                yield return StepOf(c);
                if (c == 35) StartCoroutine(BlockWatch());
            }
            Hide();
        }

        IEnumerator StepOf(int code)
        {
            var A = new Vector2(0, 2.9f); float lx0 = Layout.LaneX(0, 3), lx1 = Layout.LaneX(1, 3);
            switch (code)
            {
                case 11: return Step(code, "주사위를 끌어 **적 아래 칸**에 놓자", A, Top(1), () => H(DieRects(3), Lane(1)), Drag(3, 1), (d, at) => at == 1 && S.dice[d].v == 3, cond: () => CountAt(1) >= 1);
                case 12: return Step(code, "같은 눈을 **같은 칸**에 하나 더!", A, Top(1), () => H(DieRects(3), Lane(1)), Drag(3, 1), (d, at) => at == 1 && S.dice[d].v == 3, cond: () => CountAt(1) >= 2);
                case 13: return Step(code, "**페어 ×1.5** — 합 6이 9가 됐다", A, new Vector2(lx1, -1.2f), () => H(R(new Vector3(lx1 - .2f, Layout.ProjChipY), new Vector2(1.3f, .55f))), null, auto: 1.5f, click: true);
                case 16: SetFlag("tip_perfect"); return Step(code, "체력 **9**에 딱 **9** = **퍼펙트!**", A, Top(1), () => H(Lane(1)), null, auto: 2f, click: true);
                case 17: return Step(code, "**쇠조각** + 양옆에 **파편**", A, Top(1), () => H(Lane(0), Lane(1), Lane(2)), null, auto: 2.5f, click: true);
                case 14: { int n = SpotOf(TrayDie(1)); return Step(code, "남은 **1**은 키보드로! 왼쪽 칸에 마우스를 올리고 숫자키 **" + (n > 0 ? n.ToString() : "1~7") + "**", A, Top(0), () => H(DieRects(1), Lane(0)), ClickAt(g.board.SlotPos(0, 0)), (d, at) => at == 0 && S.dice[d].v == 1, keys: true, cond: () => CountAt(0) >= 1); }   // 숫자키 = 주사위 아래 번호 (사용자 2026-12-22)
                case 15: return Step(code, "**턴 종료**를 누르면 공격한다", new Vector2(6f, -1.9f), Layout.EndBtn, () => H(R(Layout.EndBtn, Layout.EndBtnSize)), ClickAt(Layout.EndBtn), end: true, cond: () => g.endRequested);
                // 2턴: 잠금 + 리롤 → 퍼펙트 둘
                case 21: return Step(code, "지킬 눈은 **눌러서 잠금** — **3**을 눌러 보자", A, new Vector2(0, -3f), () => H(DieRect(0)), () => new PtrCmd { ok = true, click = true, a = g.dice.DiePos(0) }, cond: () => S.dice[0].locked);
                case 22: return Step(code, "나머지만 **다시 굴리기** (턴마다 " + Rules.MaxRerolls(g.S) + "번)", new Vector2(5.6f, -1.9f), Layout.RerollBtn, () => H(R(Layout.RerollBtn + new Vector2(0, .16f), Layout.BtnSize + new Vector2(0, .32f))), ClickAt(Layout.RerollBtn), reroll: true, cond: () => rollCount >= 1 && g.phase == Phase.Input);
                case 23: return Step(code, "**3**과 **1**! **퍼펙트**를 두 번 낼 수 있다", A, default, () => H(DieRects(-1), Lane(0), Lane(2)), null, auto: 2f, click: true);
                case 24: return Step(code, "**3** 둘을 **고블린**에게 — 페어 **9** = 체력 **9**", A, Top(2), () => H(DieRects(3), Lane(2)), Drag(3, 2), (d, at) => at == 2 && S.dice[d].v == 3, cond: () => CountAt(2) >= 2);
                case 25: return Step(code, "**1**은 체력 **1**인 **박쥐**에게", A, Top(0), () => H(DieRects(1), Lane(0)), Drag(1, 0), (d, at) => at == 0 && S.dice[d].v == 1, cond: () => CountAt(0) >= 1);
                // 3턴: 공격 예고와 방어칸
                case 31: return Step(code, "숫자가 **1** — 이번 턴에 **3**으로 때린다", A, new Vector2(lx0, .1f), () => H(R(new Vector3(lx0, -1.275f), new Vector2(1.7f, 2.75f))), null, auto: 2f, click: true);
                case 32: return Step(code, "**방어칸**에 놓으면 막는다", new Vector2(-5.2f, -1.6f), Layout.DefSlot, () => H(R(Layout.IncomingChip, new Vector2(1.7f, .6f)), R(Layout.DefSlot, Layout.DefSlotSize), DieRects(2)), Drag(2, Rules.Def), (d, at) => at == Rules.Def && S.dice[d].v == 2, cond: () => CountAt(Rules.Def) >= 1);
                case 33: return Step(code, "하나 더 — 방어는 **눈의 합**만큼", new Vector2(-5.2f, -1.6f), Layout.DefSlot, () => H(R(Layout.DefSlot, Layout.DefSlotSize), DieRects(2)), Drag(2, Rules.Def), (d, at) => at == Rules.Def && S.dice[d].v == 2, cond: () => CountAt(Rules.Def) >= 2);
                case 34: return Step(code, "남은 건 공격에", A, Top(0), () => H(DieRects(3), Lane(0)), Drag(3, 0), (d, at) => at == 0 && S.dice[d].v == 3, cond: () => CountAt(0) >= 1);
                // 4턴: 트리플 관통
                case 41: return Step(code, "셋 다 **박쥐**에게", A, Top(2), () => H(DieRects(-1), Lane(2)), Drag(-1, 2), (d, at) => at == 2, cond: () => CountAt(2) >= 3);
                case 44: return Step(code, "잘못 놓았으면 **Q** — 놓은 주사위가 한꺼번에 돌아온다", A, Top(2), () => H(Lane(2), R(Layout.Tray, new Vector2(4f, 1.2f))), null, (d, at) => at == Rules.Tray, keys: true, cond: () => CountAt(Rules.Tray) == S.dice.Count);   // Q 되돌리기 (사용자 2026-12-22)
                case 45: return Step(code, "다시 셋 다 **박쥐**에게 — 숫자키로도 된다", A, Top(2), () => H(DieRects(-1), Lane(2)), Drag(-1, 2), (d, at) => at == 2, keys: true, cond: () => CountAt(2) >= 3);
                case 42: return Step(code, "**트리플 ×3** — 남는 피해는 뒤까지 **관통**", A, Top(2), () => H(Lane(2)), null, auto: 1.8f, click: true);
                default: return Step(code, null, A, default, () => H(R(Layout.EndBtn, Layout.EndBtnSize)), ClickAt(Layout.EndBtn), end: true, cond: () => g.endRequested);
            }
        }

        // 한 단계: 강조·말풍선·손가락을 세우고 조건(또는 자동 시간/클릭)을 기다린다
        IEnumerator Step(int code, string text, Vector2 bpos, Vector2 tail, Func<List<Rect>> hi, Func<PtrCmd> ptr, Func<int, int, bool> place = null,
            bool reroll = false, bool end = false, Func<bool> cond = null, float auto = 0, bool click = false, bool keys = false)
        {
            curCode = code; curPlace = place; curReroll = reroll; curEnd = end; stepActive = true;
            var shown = hi(); SetHoles(shown, true);
            KillBubble(ref stepBubble); if (text != null) stepBubble = MakeBubble(text, Ds.T24, bpos, tail, true);
            if (stepsDone++ > 0) Ui.Snd("combo_pair");
            ptrFn = ptr; handShown = ptr != null; lastAct = Time.time; if (ptr != null) StartPtr(); else StopPtr();
            float t0 = Time.time; bool met = false;
            for (; ; )
            {
                if (auto > 0 && (Time.time - t0 >= auto || click && Input.GetMouseButtonDown(0))) break;
                if (cond != null && cond()) { met = true; break; }
                if (keys) StepKeys();
                { var now = hi(); if (!SameRects(now, shown)) { shown = now; SetHoles(shown, true); } }   // 굴린 뒤 SortTray로 주사위 자리가 바뀌므로 강조는 매 프레임 따라간다
                if (Input.GetMouseButton(0)) { lastAct = Time.time; if (handShown) { StopPtr(); handShown = false; } }
                else if (!handShown && ptrFn != null && Time.time - lastAct >= 3f) { StartPtr(); handShown = true; }   // 3초 가만히 있으면 시범 처음부터
                yield return null;
            }
            curPlace = null; curReroll = false; curEnd = false;
            if (met && !end) { StopPtr(); yield return Tw.Wait(.3f); }
            Hide();
        }

        void Hide()
        {
            StopPtr(); handShown = false; stepActive = false; curPlace = null; curReroll = false; curEnd = false;
            KillBubble(ref stepBubble); SetHoles(null, false);
        }

        // 키보드 단계 (대본 중엔 Game이 키를 막으므로 여기서 Game.Update와 같은 규칙으로 받는다): 칸(고른 칸 또는 마우스 아래) + 숫자키 = 그 번호 주사위, Q·Backspace = 모두 되돌리기
        void StepKeys()
        {
            if (g.phase != Phase.Input || g.hud.Modal) return;
            int tgt = g.board.selAt != -99 ? g.board.selAt : g.dice.MouseSlot();
            if (tgt != -99) for (int k = 1; k <= 9; k++) if (Input.GetKeyDown(KeyCode.Alpha0 + k) || Input.GetKeyDown(KeyCode.Keypad0 + k)) { int i = g.dice.DieAtSpot(k); if (i >= 0) g.Place(i, tgt); else g.sfx.Play("ui_deny"); lastAct = Time.time; }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Backspace)) { g.RecallAll(); lastAct = Time.time; }
        }
        int SpotOf(int i) { if (i < 0) return 0; for (int k = 1; k <= 9; k++) if (g.dice.DieAtSpot(k) == i) return k; return 0; }

        // 3초 안 건드리는 사이 막았다 말풍선 (BoardView가 OnBlock을 안 불러도 동작)
        IEnumerator BlockWatch()
        {
            float t0 = Time.time;
            while (Time.time - t0 < 6 && !(S.cols[0].Count > 0 && S.cols[0][0].t == "slime" && S.cols[0][0].cd >= 3)) yield return null;   // 3턴 슬라임이 공격하면 대기가 3으로
            yield return Tw.Wait(1.0f); OnBlock();
        }

        // ═══════════════ 한 번만 뜨는 팁 (§6) ═══════════════
        public void TurnTips(State s)
        {
            if (g == null) g = Game.I;
            if (scripted || hubMode || tipBusy) return;
            StartCoroutine(TipCo(s));
        }
        IEnumerator TipCo(State s)
        {
            float t0 = Time.time; while (g.phase != Phase.Input && Time.time - t0 < 8) yield return null;
            if (g.phase != Phase.Input || scripted || tipBusy || g.S != s) yield break;
            yield return Tw.Wait(.3f);
            int nc = s.cols.Count; Vector2 tile = new Vector2(1.4f, 1.4f);
            if (!Flag("tip_def") && Rules.Threat(s) > 0)   // 받을 공격이 처음 생긴 턴: 방어칸 안내 (튜토리얼을 건너뛴 사람용, 빠진 설명 보충)
            { SetFlag("tip_def"); yield return TipShow("붉은 칩이 **받을 공격**. 왼쪽 **방어칸**에 주사위를 놓으면 눈의 합만큼 막는다", R(Layout.DefSlot, Layout.DefSlotSize), false); yield break; }
            if (!Flag("tip_parry") && Flag("tip_def") && Rules.Threat(s) > 0)   // 퍼펙트 패링 (Rules.PerfectParry)
            { SetFlag("tip_parry"); yield return TipShow("방어가 받을 공격과 **딱 같으면** 퍼펙트 패링 — 피해 0, 막은 만큼 **되받아친다**", R(Layout.DefSlot, Layout.DefSlotSize), false); yield break; }
            if (!Flag("tip_help") && s.turn >= 2)   // 둘째 턴: 족보표·조작키 위치
            { SetFlag("tip_help"); yield return TipShow("족보 배수표와 조작키는 **?** 버튼 (**F1**). 빈 칸에 마우스를 올려도 설명이 뜬다", R(Layout.HelpBtn, new Vector2(.6f, .6f)), false); yield break; }
            if (!Flag("tip_freeze") && s.charge >= 1 && Rules.Threat(s) > 0)
            { SetFlag("tip_freeze"); var sk = Rules.Ch(s).skill; yield return TipShow("**" + Rules.SkillName(sk) + "** — " + (Rules.InstantSkill(sk) ? "" : "켜고 턴을 끝내면 ") + (sk == "confuse" ? "공격하려던 적이 넘어간다" : sk == "heal" ? "체력을 " + Rules.MonkHeal + " 회복한다" : sk == "reroll" ? "누르면 바로 리롤 +1" : sk == "focus" || sk == "vital" ? "이번 턴 공격 ×2" : sk == "joker" ? "누르면 조커 주사위를 바로 가져온다 (족보에서 아무 눈)" : sk == "aim" ? "혼자 놓인 주사위가 ×2, 방어를 무시한다" : sk == "bolt" ? "공격 총합의 1/3이 빈 열에 떨어진다" : "적 턴이 통째로 멈춘다"), R(Layout.FreezeBtn, Layout.BtnSize), true); yield break; }
            for (int pass = 0; pass < 6; pass++)
                for (int c = 0; c < nc; c++)
                    for (int r = 0; r < s.cols[c].Count; r++)
                    {
                        var m = s.cols[c][r]; string key = null, txt = null; bool front = r == 0;
                        if (pass == 0 && m.t == "imp") { key = "tip_imp"; txt = "돌격 임프는 **매 턴** 때린다. 먼저 잡자"; }
                        else if (pass == 1 && front && m.armor > 0) { key = "tip_armor"; txt = $"**방어도 {m.armor}** — 맞을 때마다 {m.armor}씩 깎는다. 한 칸에 모아 치자"; }
                        else if (pass == 2 && front && m.rune > 0) { key = "tip_rune"; txt = $"**룬 {m.rune}** — {m.rune}의 눈이 이 칸에 있어야 피해가 들어간다"; }
                        else if (pass == 3 && (m.t == "priest" || m.t == "hexer")) { key = "tip_back"; txt = m.t == "priest" ? "**사제**는 앞줄에 서면 적을 회복시킨다" : "**저주술사**는 행동하면 주사위 하나가 1로 굳는다"; }
                        else if (pass == 4 && front && m.t == "bomb") { key = "tip_bomb"; txt = $"카운트다운이 끝나면 **{m.atk}**로 터진다"; }
                        else if (pass == 5 && System.Array.IndexOf(NewMons, m.t) >= 0) { key = "tip_m_" + m.t; txt = "**" + Rules.MON[m.t].name + "** — " + Rules.MON[m.t].desc; }
                        if (key == null || Flag(key)) continue;
                        SetFlag(key); yield return TipShow(txt, R(Layout.TilePos(c, r, nc), tile), false); yield break;
                    }
            if (!Flag("tip_perfect") && s.perfects > 0)   // 첫 퍼펙트 다음 턴 (design/achievements.md)
            { SetFlag("tip_perfect"); yield return TipShow("**퍼펙트!** 남은 체력만큼 딱 맞게(눈 합만 맞아도) 치면 절반이 **양옆 적**에게, 퍼펙트로만 쇠조각", R(Hud.PfPanel, Hud.PfSize), false); yield break; }
            if (!Flag("tip_straight") && Rules.StraightOn && HasRun3(s))
            { SetFlag("tip_straight"); yield return TipShow("**연속 눈 셋**을 한 칸에 = 스트레이트 ×2", R(Layout.Tray, new Vector2(4f, 1.2f)), false); }
        }
        // 흑마법·2막·3막 몬스터: 처음 보면 설명 한 번
        public static readonly string[] NewMons = { "warlock", "witch", "archer", "shade", "warden", "ghoul", "wraith", "jailer", "runeknight", "archmage", "blindking" };
        static bool HasRun3(State s)
        {
            var has = new bool[8]; foreach (var d in s.dice) if (d.at == Rules.Tray && d.v >= 1 && d.v <= 6) has[d.v] = true;
            for (int v = 1; v <= 4; v++) if (has[v] && has[v + 1] && has[v + 2]) return true; return false;
        }
        // 족보마다 처음 섰을 때 한 번 (스크립트 튜토리얼이 가르친 페어·트리플은 그때 표시만 해 둔다)
        static string HandHow(string tag) => tag switch
        {
            "페어" => "같은 눈 **2개**를 한 칸에", "투페어" => "페어 **두 쌍**을 한 칸에", "스트레이트" => "**연속 눈 3개**를 한 칸에",
            "트리플" => "같은 눈 **3개**를 한 칸에", "롱 스트레이트" => "**연속 눈 4개 이상**을 한 칸에", "풀하우스" => "**트리플 + 페어**를 한 칸에 (5개)",
            "포카드" => "같은 눈 **4개**를 한 칸에", "파이브카드" => "같은 눈 **5개**를 한 칸에", _ => null
        };
        void OnHand(string tag, double mult, Vector3 mid)
        {
            string how = HandHow(tag), key = "tip_hand_" + tag; if (how == null || Flag(key) || g == null) return;
            if (scripted) { SetFlag(key); return; }
            if (hubMode || tipBusy || g.phase != Phase.Input) return;   // 다음에 다시 서면 그때
            SetFlag(key); if (tag == "스트레이트") SetFlag("tip_straight");
            StartCoroutine(TipShow($"**{tag} ×{mult:0.##}** — {how}", R(mid, new Vector2(1.6f, 1.4f)), false));
        }
        void OnBlank(int die)
        {
            if (SuppressBlankTip || tipBusy || Flag("tip_blank") || g == null) return;
            SetFlag("tip_blank"); StartCoroutine(TipShow("빈 면은 넘어간다. 층을 깬 뒤 쉼터 주사위가 **대장장이**(2)로 나오면 눈을 새겨 준다", R(g.dice.DiePos(die), new Vector2(.95f, .95f)), false));
        }
        IEnumerator ReturnWatch(int turn)
        {
            float t0 = Time.time;
            while (Time.time - t0 < 5) { if (g.phase != Phase.Input || g.S.turn != turn || scripted) { returnWatch = false; yield break; } yield return null; }
            returnWatch = false; if (tipBusy || Flag("tip_return")) yield break;
            for (int i = 0; i < g.S.dice.Count; i++) if (g.S.dice[i].at != Rules.Tray)
                { SetFlag("tip_return"); yield return TipShow("놓은 주사위를 누르면 되돌아온다. **Q**는 모두 한꺼번에", R(g.dice.DiePos(i), new Vector2(.7f, .7f)), false); yield break; }
        }
        // 작은 말풍선 4초 (클릭하거나 턴이 끝나면 사라짐). 어둡게·입력 잠금 없음
        IEnumerator TipShow(string text, Rect hi, bool clickDemo)
        {
            tipBusy = true; SetHoles(H(hi), false);
            float by = hi.center.y < 2f ? hi.yMax + .6f : hi.yMin - .6f;
            KillBubble(ref stepBubble); stepBubble = MakeBubble(text, Ds.T24, new Vector2(hi.center.x, by), hi.center, false);
            if (clickDemo) { ptrFn = ClickAt(hi.center); StartPtr(); }
            float t0 = Time.time; yield return Tw.Wait(.25f);
            while (Time.time - t0 < 4f && g.phase == Phase.Input && !scripted && !Input.GetMouseButtonDown(0)) { if (clickDemo && Time.time - t0 > 1.6f) StopPtr(); yield return null; }
            Hide(); tipBusy = false;
        }
        IEnumerator Side(string text, float sec, Vector2 pos, Vector2 tail)
        {
            KillBubble(ref sideBubble); sideBubble = MakeBubble(text, Ds.T24, pos, tail, true);
            yield return Tw.Wait(sec); KillBubble(ref sideBubble);
        }

        // ═══════════════ 대장간 첫 방문 안내 (§7) ═══════════════
        // Hub 훅 (W-hub가 맞춰 줄 것): bool hub.TutorialMode {set}; Func<string,bool> hub.AllowAction;  // 허브가 행동 직전에 id로 묻는다: "shelf0" "face4" "exec" "go"
        // Vector3 hub.WorldOf(string target) // "smith" "scrap" "shelf0" "face4" "exec" "go";  void hub.Say(string richLine)
        public IEnumerator HubIntro(Hub hub)
        {
            if (g == null) g = Game.I;
            if (Flag("tut_hub")) yield break;
            hubMode = true; string allow = null, hit = null;
            hub.TutorialMode = true;
            hub.AllowAction = id => { bool ok = allow == "*" || allow == id; if (ok) hit = id; else lastAct = -99; return ok; };
            var sz = new Dictionary<string, Vector2> { ["smith"] = new Vector2(2.6f, 3.2f), ["scrap"] = new Vector2(1.8f, .7f), ["shelf0"] = new Vector2(1.4f, 1.4f), ["face4"] = new Vector2(1.4f, 1.4f), ["exec"] = Layout.HubActBtnSize, ["go"] = Layout.HubActBtnSize };
            IEnumerator HS(string say, string[] tg, string click, string al, bool anyClick)
            {
                allow = al; hit = null; var hs = new List<Rect>(); foreach (var t in tg) hs.Add(R(hub.WorldOf(t), sz[t]));
                SetHoles(hs, true); if (say != null) hub.Say(Fmt(say));
                ptrFn = click != null ? ClickAt(hub.WorldOf(click)) : null; handShown = ptrFn != null; lastAct = Time.time; if (ptrFn != null) StartPtr(); else StopPtr();
                float t0 = Time.time; if (stepsDone++ > 0) Ui.Snd("combo_pair");
                while (!(al != "*" && al != null && hit == al) && !(al == "*" && hit == "go") && !(anyClick && Time.time - t0 > .6f && (Input.GetMouseButtonDown(0) || Qa.Clicked)))
                {
                    if (Input.GetMouseButton(0)) { lastAct = Time.time; if (handShown) { StopPtr(); handShown = false; } }
                    else if (!handShown && ptrFn != null && Time.time - lastAct >= 3f) { StartPtr(); handShown = true; }
                    yield return null;
                }
                Hide();
            }
            stepsDone = 0;
            yield return HS("쇠조각을 주워 왔군. 그 주사위, 눈이 **셋뿐**이잖나.", new[] { "smith", "scrap" }, null, null, true);
            yield return HS("어디 보세. **하나 골라** 봐.", new[] { "shelf0" }, "shelf0", "shelf0", false);
            yield return HS("이 빈 면에 **4**를 새겨 주지.", new[] { "face4" }, "face4", "face4", false);
            yield return HS(null, new[] { "exec" }, "exec", "exec", false);
            { hub.Say(Fmt("높은 눈은 세지만 **같은 눈**은 덜 나온다. 잘 골라.")); yield return HS(null, new[] { "go" }, null, "*", false); }
            allow = "*"; hub.AllowAction = null; hub.TutorialMode = false; hubMode = false; Hide();
            SetFlag("tut_hub"); Done = true;
        }

        // ═══════════════ QA ═══════════════
        // -autoshot용: 튜토리얼 판의 해당 단계 직전 상태를 규칙으로 재생해 세우고 그 단계의 연출(어둡게·꺾쇠·말풍선·손가락)을 띄운 채 약 1.5초 뒤 반환.
        // code = 턴*10+단계 (11, 12, 21, 31, 35 …). 연출은 유지되며 QaEnd()를 부르면 걷는다. 이 모드에서는 입력 허용 조건이 실제와 같다.
        public IEnumerator QaStep(Game game, int code)
        {
            g = game; Hide(); int turn = code / 10; var s = BuildState(7);
            for (int t = 1; t < turn; t++)
            {
                ForceDice(s, t); ScriptPlace(s, t); Rules.ResolvePlayer(s); Rules.ResolveEnemies(s); Rules.StartTurn(s);
            }
            ForceDice(s, turn); var D = s.dice;
            if (code == 12) D[0].at = 1;
            if (code == 13 || code == 14 || code == 16 || code == 17) { D[0].at = 1; D[1].at = 1; }
            rollCount = 0;
            if (code == 22) D[0].locked = true;
            if (code >= 23 && code <= 26) { D[1].v = Reroll2[0]; D[2].v = Reroll2[1]; rollCount = 1; s.rerolls--; }
            if (code >= 25 && code <= 26) { D[0].at = 2; D[1].at = 2; }
            if (code == 26) D[2].at = 0;
            if (code == 33) D[0].at = Rules.Def;
            if (code == 34) { D[0].at = Rules.Def; D[1].at = Rules.Def; }
            if (code == 44) foreach (var d in D) d.at = 2;
            g.S = s; scripted = true; stepsDone = 0;
            g.phase = Phase.Busy; g.board.Build(s); g.hud.Sync(s); g.board.Sync(s);
            var all = new List<int>(); for (int i = 0; i < D.Count; i++) all.Add(i);
            yield return g.dice.RollAll(s, all, true);
            g.dice.Sync(s); g.board.Sync(s); g.hud.Sync(s); g.phase = Phase.Input; g.dice.InputEnabled = true;
            StartCoroutine(StepOf(code)); yield return Tw.Wait(1.5f);
        }
        public void QaEnd() { StopAllCoroutines(); ptrFn = null; scripted = false; Hide(); }

        // ═══════════════ 도구 ═══════════════
        static Rect R(Vector3 c, Vector2 size) => new Rect(c.x - size.x / 2, c.y - size.y / 2, size.x, size.y);
        static Rect R(Vector2 c, Vector2 size) => new Rect(c.x - size.x / 2, c.y - size.y / 2, size.x, size.y);
        static List<Rect> H(params object[] o)
        {
            var l = new List<Rect>(); foreach (var x in o) { if (x is Rect r) l.Add(r); else if (x is List<Rect> ls) l.AddRange(ls); }
            return l;
        }
        Rect Lane(int c) => R(new Vector3(Layout.LaneX(c, S.cols.Count), -.3f), new Vector2(1.6f, 4.85f));
        Vector2 Top(int c) => new Vector2(Layout.LaneX(c, S.cols.Count), 2.1f);
        static bool SameRects(List<Rect> a, List<Rect> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i].center - b[i].center).sqrMagnitude > 1e-4f || (a[i].size - b[i].size).sqrMagnitude > 1e-4f) return false;
            return true;
        }
        Rect DieRect(int i) => R(g.dice.DiePos(i), new Vector2(.95f, .95f));
        List<Rect> DieRects(int v)   // v<0: 트레이의 모든 주사위
        {
            var l = new List<Rect>(); for (int i = 0; i < S.dice.Count; i++) if (S.dice[i].at == Rules.Tray && (v < 0 || S.dice[i].v == v)) l.Add(DieRect(i)); return l;
        }
        int CountAt(int at) { int n = 0; foreach (var d in S.dice) if (d.at == at) n++; return n; }
        int TrayDie(int v) { for (int i = 0; i < S.dice.Count; i++) if (S.dice[i].at == Rules.Tray && (v < 0 || S.dice[i].v == v)) return i; return -1; }
        Func<PtrCmd> Drag(int v, int at) => () =>
        {
            int i = TrayDie(v); if (i < 0) return default;
            return new PtrCmd { ok = true, a = g.dice.DiePos(i), b = g.board.SlotPos(at, CountAt(at)), val = S.dice[i].v };
        };
        static Func<PtrCmd> ClickAt(Vector2 p) => () => new PtrCmd { ok = true, click = true, a = p };

        // 어둡게(구멍 뚫린 직사각형들) + 꺾쇠. hs==null이면 모두 끔
        void SetHoles(List<Rect> hs, bool dim)
        {
            int n = 0;
            if (dim && hs != null)
            {
                const float L = -9.6f, Rr = 9.6f, B = -5.4f, T = 5.4f;
                xs.Clear(); xs.Add(L); xs.Add(Rr);
                foreach (var h in hs) { xs.Add(Mathf.Clamp(h.xMin, L, Rr)); xs.Add(Mathf.Clamp(h.xMax, L, Rr)); }
                xs.Sort();
                for (int k = 0; k < xs.Count - 1; k++)
                {
                    float x0 = xs[k], x1 = xs[k + 1]; if (x1 - x0 < 1e-4f) continue;
                    ivs.Clear(); foreach (var h in hs) if (h.xMin < x1 - 1e-4f && h.xMax > x0 + 1e-4f) ivs.Add(new Vector2(h.yMin, h.yMax));
                    ivs.Sort((a, b) => a.x.CompareTo(b.x));
                    float y = B;
                    foreach (var iv in ivs) { if (iv.x > y) Dim(n++, x0, x1, y, Mathf.Min(iv.x, T)); y = Mathf.Max(y, iv.y); }
                    if (y < T) Dim(n++, x0, x1, y, T);
                }
            }
            for (int i = n; i < dimPool.Count; i++) dimPool[i].enabled = false;
            frameN = 0;
            if (hs != null) foreach (var h in hs) Frame(frameN++, h);
            for (int i = frameN; i < frameRoots.Count; i++) frameRoots[i].gameObject.SetActive(false);
        }
        void Dim(int i, float x0, float x1, float y0, float y1)
        {
            while (dimPool.Count <= i) dimPool.Add(Ui.Rect(root, Vector2.one, DimCol, OrdDim, default, "dim"));
            var s = dimPool[i]; s.enabled = true; s.transform.localPosition = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0); s.transform.localScale = new Vector3(x1 - x0, y1 - y0, 1);
        }
        void Frame(int i, Rect r)
        {
            while (frameRoots.Count <= i)
            {
                var fr = Gfx.Go("frame", root).transform; frameRoots.Add(fr); var bars = new Transform[8];
                for (int k = 0; k < 8; k++) bars[k] = Ui.Rect(fr, Vector2.one, Pal.Gold, OrdFrame, default, "br").transform;
                frames.Add(bars);
            }
            var f = frameRoots[i]; f.gameObject.SetActive(true); f.localPosition = new Vector3(r.center.x, r.center.y, 0);
            float hw = r.width / 2 + .06f, hh = r.height / 2 + .06f, a = Mathf.Min(.24f, hw, hh), t = .06f; var b = frames[i]; int q = 0;
            for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2)
                {
                    Bar(b[q++], sx * (hw - a / 2), sy * hh, a, t); Bar(b[q++], sx * hw, sy * (hh - a / 2), t, a);
                }
        }
        static void Bar(Transform tr, float x, float y, float w, float h) { tr.localPosition = new Vector3(x, y, 0); tr.localScale = new Vector3(w, h, 1); }

        static string Plain(string s) => s.Replace("**", "");
        static string Fmt(string s)
        {
            var p = s.Split(new[] { "**" }, StringSplitOptions.None); var sb = new StringBuilder();
            for (int i = 0; i < p.Length; i++) { if (i % 2 == 1) sb.Append("<color=#FFC94A>").Append(p[i]).Append("</color>"); else sb.Append(p[i]); }
            return sb.ToString();
        }

        // 말풍선: Panel 면 + 대상 쪽 꼬리. 등장 0→1 (0.15s OutBack)
        GameObject MakeBubble(string text, float size, Vector2 pos, Vector2 tailTo, bool pop)
        {
            float w = Ui.TextW(Plain(text), size) + 2 * Ds.S32, h = size + .5f; pos.x = Mathf.Clamp(pos.x, -9.5f + w / 2, 9.5f - w / 2);   // 글자 좌우 32px 이상 (구운 단계 그림이 그보다 넓다)
            var go = Gfx.Go("bubble", root, new Vector3(pos.x, pos.y, 0));
            var bx = Ui.MakeBox(go.transform, new Vector2(w, h), Pal.Panel, Pal.Line, OrdBubble, default, true, "box", .035f);
            var st = Ui.StepArt(bx, "bub", Ui.BubSteps, new Vector2(w, h)); w = st.x; h = st.y; pos.x = Mathf.Clamp(pos.x, -9.5f + w / 2, 9.5f - w / 2); go.transform.localPosition = new Vector3(pos.x, pos.y, 0);   // 구운 크기 단계 통짜
            var d = tailTo - pos; if (d.sqrMagnitude > .01f)
            {
                d.Normalize(); float tx = Mathf.Abs(d.x) < 1e-3f ? 99 : w / 2 / Mathf.Abs(d.x), ty = Mathf.Abs(d.y) < 1e-3f ? 99 : h / 2 / Mathf.Abs(d.y); var tp = d * Mathf.Min(tx, ty);
                Ui.Diamond(go.transform, .34f, Pal.Line, OrdBubble - 2, tp, "tail"); Ui.Diamond(go.transform, .27f, Pal.Panel, OrdBubble - 1, tp, "tailfill");
            }
            Gfx.Text(go.transform, Fmt(text), size, Pal.Ink, OrdBubble + 5);
            if (pop) { go.transform.localScale = Vector3.zero; StartCoroutine(Tw.Scale(go.transform, Vector3.one, .15f, Ease.OutBack)); }
            return go;
        }
        static void KillBubble(ref GameObject b) { if (b) Destroy(b); b = null; }

        // ── 손가락 ──
        static float Sine(float t) => (1 - Mathf.Cos(Mathf.PI * t)) / 2;
        void StartPtr() { StopPtr(); if (ptrFn != null && handSr) ptrCo = StartCoroutine(PtrLoop()); }
        void StopPtr() { if (ptrCo != null) StopCoroutine(ptrCo); ptrCo = null; if (handSr) { handSr.enabled = false; handSr.transform.localScale = Vector3.one; } if (ghost) ghost.gameObject.SetActive(false); }
        void Hand(Vector3 p) { handSr.transform.localPosition = new Vector3(p.x, p.y, 0) - TipOff; }
        IEnumerator PtrLoop()
        {
            var ht = handSr.transform;
            for (; ; )
            {
                var c = ptrFn(); if (!c.ok) { handSr.enabled = false; yield return null; continue; }
                handSr.enabled = true; ht.localScale = Vector3.one; Hand(c.a);
                if (c.click)
                {
                    yield return Tw.Wait(.1f); yield return Tw.Scale(ht, Vector3.one * .9f, .15f); yield return Tw.Scale(ht, Vector3.one, .15f); yield return Tw.Wait(.1f);
                }
                else
                {
                    ghost.gameObject.SetActive(true); ghost.localPosition = new Vector3(c.a.x, c.a.y, 0); Gfx.SetText(ghostTxt, c.val > 0 ? c.val.ToString() : "");
                    yield return Tw.Wait(.1f);
                    yield return Tw.Scale(ht, Vector3.one * .9f, .2f);
                    Vector3 a = c.a, b = c.b;
                    yield return Tw.Run(.7f, Sine, k => { var p = Vector3.Lerp(a, b, k); Hand(p); ghost.localPosition = new Vector3(p.x, p.y, 0); }, handSr);
                    yield return Tw.Scale(ht, Vector3.one, .2f);
                    ghost.gameObject.SetActive(false); yield return Tw.Wait(.4f);
                }
            }
        }
    }
}
