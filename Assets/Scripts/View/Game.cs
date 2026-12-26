// 게임 흐름 상태기계 (coordinator 소유). 규칙은 Rules, 연출은 각 View가 한다. 계약: docs/architecture.md
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public enum Phase { Title, Busy, Input, Over }

    public class Game : MonoBehaviour
    {
        public static Game I;
        public State S;
        public Phase phase = Phase.Title;
        public BoardView board; public Dice3D dice; public Hud hud; public Tutorial tut; public Sfx sfx; public Hub hub;
        public Transform world;          // 화면 흔들기는 이 루트를 움직인다
        public bool endRequested, resolving, lastWin;
        public int seed, pendingSettle;
        RunStats run; State runS;                                       // 업적용 런 기록 (Core/Achievements.cs)
        public RunStats Stats { get { if (runS != S || run == null) { runS = S; run = new RunStats(); } return run; } }

        void Awake()
        {
            I = this;
            world = Gfx.Go("World", transform).transform;
            sfx = gameObject.AddComponent<Sfx>();
            board = Gfx.Go("Board", world).AddComponent<BoardView>();
            dice = Gfx.Go("Dice", world).AddComponent<Dice3D>();
            hud = Gfx.Go("Hud", transform).AddComponent<Hud>();
            tut = Gfx.Go("Tutorial", transform).AddComponent<Tutorial>();
            Backdrop.Build(world);
            hud.Build();
            hub = Gfx.Go("HubRoot", transform).AddComponent<Hub>(); hub.gameObject.SetActive(false); // Hud 다음 (Hub.Build가 hud 칩을 쓴다)
            // 빌드 번호: 타이틀·대장간·전투 어디서나 오른쪽 아래 맨 위층에 작게 (BuildTools가 빌드 시각으로 찍음, 사용자 2026-12-19)
            buildLbl = Gfx.Text(transform, "빌드 " + Application.version, .16f, new Color(Pal.Mute.r, Pal.Mute.g, Pal.Mute.b, .55f), 1000, new Vector3(9.52f, -5.37f, 0), TextAnchor.LowerRight, "build");
            dice.OnPlace += Place; dice.OnToggleLock += ToggleLock;
            hud.OnReroll += Throw; hud.OnEnd += RequestEnd; hud.OnFreeze += Freeze;
        }

        void Start() { if (Qa.Active) Qa.Begin(this); else StartCoroutine(Flow()); }

        // 공격 연출 배속 (Hud 배속 버튼이 돌린다). PlayerPrefs dk_anim_speed = 단계 번호
        public static readonly float[] AnimSpeeds = { 1f, 1.5f, 2f, 3f };
        static int animStep = -1;
        public static int AnimStep { get { if (animStep < 0) animStep = Mathf.Clamp(PlayerPrefs.GetInt("dk_anim_speed", 0), 0, AnimSpeeds.Length - 1); return animStep; } }
        public static float AnimSpeed => AnimSpeeds[AnimStep];
        public static void NextAnimSpeed() { animStep = (AnimStep + 1) % AnimSpeeds.Length; PlayerPrefs.SetInt("dk_anim_speed", animStep); PlayerPrefs.Save(); }

        TextMesh buildLbl; bool buildAtHub;   // 대장간에선 출정 버튼 아래 색 띠를 피해 왼쪽으로
        void Update()
        {
            TickClock();
            if (hub.gameObject.activeInHierarchy != buildAtHub) { buildAtHub = !buildAtHub; buildLbl.transform.localPosition = new Vector3(buildAtHub ? 6.5f : 9.52f, -5.37f, 0); }
            // 공격·적 턴 연출 시계 = 배속 설정(1·1.5·2·3배, 사용자 2026-12-25). 누르고 있으면 빨리 감기: 설정의 2배, 최소 2.5배 (감속·정지는 없음)
            float ts = !resolving || hud.Modal ? 1f : Input.GetMouseButton(0) ? Mathf.Max(2.5f, AnimSpeed * 2f) : AnimSpeed;
            if (!Qa.Active && Time.timeScale != ts) Time.timeScale = ts;
            if (dice) dice.InputEnabled = phase == Phase.Input && !hud.Modal;
            if (S != null && board.gameObject.activeSelf) Meta.SeeBoard(S);   // 도감: 보드에 나온 몬스터 = 만난 몬스터 (튜토리얼 포함)
            if (phase != Phase.Input || tut.BlocksKeys || hud.Modal) { rHold = -1; return; }
            if (DebugKeys.Tick(this)) return;   // 디버그 P 유물 창 · I 6면 해금 · U 리롤 가득 · O 층 스킵 (사용자 2026-12-20)
            if (Input.GetKeyDown(KeyCode.Escape)) { StartCoroutine(hud.GetComponent<Overlays>().Pause(Leave)); return; }   // Esc 메뉴 (사용자 2026-12-19)
            HoldKey();
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)) RequestEnd();
            if (Input.GetKeyDown(KeyCode.F)) Freeze();
            // 칸을 클릭해 고른 뒤 숫자키 1~7: 접시의 그 번호 주사위를 그 칸으로
            // 고른 칸이 없으면 마우스 아래 칸
            int tgt = board.selAt != -99 ? board.selAt : dice.MouseSlot();
            if (tgt != -99) for (int k = 1; k <= 9; k++) if (Input.GetKeyDown(KeyCode.Alpha0 + k) || Input.GetKeyDown(KeyCode.Keypad0 + k)) { int i = dice.DieAtSpot(k); if (i >= 0) Place(i, tgt); else sfx.Play("ui_deny"); }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Backspace)) RecallAll();
        }

        // ── 꾹 눌러 던지기 (사용자 2026-12-22): 버튼은 Hud(Btn.held), R 키는 여기서 누른 시간을 잰다. 떼는 순간 던진다 (규칙 Core/Throw.cs)
        [System.NonSerialized] public float rHold = -1;
        void HoldKey()
        {
            if (Input.GetKeyDown(KeyCode.R)) rHold = 0;
            else if (rHold >= 0) { if (Input.GetKey(KeyCode.R)) rHold += Time.unscaledDeltaTime; else { float h = rHold; rHold = -1; Throw(h); } }
        }
        void Throw(float held) => Reroll(Rules.Gauge(held));

        // ── 런 타이머 (사용자 2026-12-21): 런 중 실제 시간. 대장간·타이틀·결과 화면·Esc 일시 정지 동안은 멈춘다. 빨리 감기와 무관 (unscaled)
        public float RunClock; public readonly List<float> ActSplits = new List<float>();   // ActSplits[i] = i막을 깬 시점의 총 시간
        State clockS; int clockSec = -1;
        void TickClock()
        {
            if (S != clockS) { clockS = S; RunClock = 0; ActSplits.Clear(); clockSec = -1; splitStage = -1; }
            if (S != null && (phase == Phase.Busy || phase == Phase.Input) && !hub.gameObject.activeInHierarchy && !Overlays.Paused) RunClock += Time.unscaledDeltaTime;
            int sec = (int)RunClock; if (sec != clockSec) { clockSec = sec; hud.SetClock(S != null ? Clock(RunClock) : ""); }
        }
        public static string Clock(float t) { int s = Mathf.Max(0, (int)t); return s >= 3600 ? (s / 3600) + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00") : (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }
        // 막을 깬 순간 기록하고 "N막 mm:ss · 총 mm:ss" 한 줄을 돌려준다
        int splitStage = -1; string splitTxt;   // 3막 끝(눈먼 왕)은 무한 탑 질문과 막 보상에서 두 번 불린다 → 한 번만 기록
        public string SplitAct()
        {
            if (S.stage == splitStage && clockS == S) return splitTxt;
            float prev = ActSplits.Count > 0 ? ActSplits[ActSplits.Count - 1] : 0; ActSplits.Add(RunClock); splitStage = S.stage;
            return splitTxt = (Rules.Endless(S.stage) ? "무한 " + (Rules.Act(S.stage) + 1 - Rules.STAGES.Length / 6) + " " : (Rules.Act(S.stage) + 1) + "막 ") + Clock(RunClock - prev) + " · 총 " + Clock(RunClock);
        }

        // 타이틀 → 허브(캐릭터 선택) → 출정 → 런(층 사이 상점) → 정산 → 허브 … 첫 출정은 튜토리얼 판
        public IEnumerator Flow()
        {
            Meta.Load();
            int nx = Next; Next = 0;   // Esc 메뉴에서 왔으면 타이틀을 건너뛴다 (1이면 허브도)
            ShowBattle(nx == 1);   // 타이틀이 걷힐 때 빈 전투 보드가 비치지 않게 (사용자 2026-12-22)
            if (nx == 0) { phase = Phase.Title; yield return hud.Title(EnterHub); }   // 검은 화면 뒤에서 허브를 깔아 둔다
            if (nx == 1) sfx.PlayMusic("battle");
            for (; ; )   // 허브에서 시작 → 출정. 첫 출정은 튜토리얼 판
            {
                if (nx != 1) yield return HubVisit();
                nx = 0;
                if (!Tutorial.Done) yield return tut.Run(this);
                else { var lo = Rules.RunLoadout(Meta.D.selectedChar); lo.ember = Meta.RunEmber; lo.rust = MetaRules.AutoRust(lo.ember); yield return Run(seed != 0 ? seed : System.Environment.TickCount, lo); }   // 승천(불씨) 단계는 허브 패널에서 고른다   // 눈은 런마다 1·2·3에서 (3층·6층 뒤 대장장이에서 강화)
                Settle(); if (Qa.Active) Qa.Burst("RUNHUB", 24, 3); yield return hud.Fade(true, .4f); hubDark = true;   // 런 끝 → 검은 화면 → 허브
            }
        }

        // Esc 메뉴: 1 다시 시작(같은 캐릭터로 새 런), 2 메인화면(허브). 런은 패배로 정산하고 게임 전체를 새로 만든다.
        public static int Next;
        void Leave(int k)
        {
            if (k == 0) return;
            CommitRun(false); Next = k; Time.timeScale = 1;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go != Boot.Cam.gameObject && go.name != "Key") Destroy(go);
            new GameObject("Game").AddComponent<Game>();
        }

        // 런 결과를 저장: 기록과 쇠조각을 한 번에. 결과 화면을 띄우기 전에 부른다 (결과 화면에서 꺼도 남는다).
        // 같은 런에 두 번 불러도 한 번만 반영. (허브 정산 연출은 대장장이와 함께 꺼 둠: Hub.SmithOn)
        State committed;
        public void CommitRun(bool win)
        {
            if (S == null || committed == S) return; win |= S.endless; committed = S; lastWin = win;   // 무한 탑에서 쓰러지거나 나가도 눈먼 왕 승리로 정산
            pendingSettle = Rules.ScrapSettle(S); Meta.CommitRun(S, Stats, win, pendingSettle);   // 업적 평생 기록·해금도 같은 저장에
        }
        // 안전망: 결과 화면 없이 끝난 경로가 있어도 정산은 한 번 된다
        public void Settle() => CommitRun(lastWin);

        bool hubDark;
        void EnterHub() { phase = Phase.Busy; ShowBattle(false); hub.gameObject.SetActive(true); hub.Show(true); sfx.PlayMusic("hub"); }
        public IEnumerator HubVisit()
        {
            EnterHub(); if (hubDark) { hubDark = false; StartCoroutine(hud.Fade(false, .45f)); }
            if (pendingSettle > 0) { if (Hub.SmithOn) yield return hub.Settle(pendingSettle); pendingSettle = 0; }
            Meta.CheckAch();   // 대장간 업적 + 예전 저장 소급 해금 (승리·불씨·눈 새기기)
            if (Tutorial.HubPending) StartCoroutine(tut.HubIntro(hub));
            bool go = false; yield return hub.Run(d => go = d);
            yield return hud.Fade(true, DepartFadeIn);   // 출정: 검은 화면으로 페이드 → 런 시작 → 페이드 아웃 (사용자 2026-12-20, 합계 약 2초)
            hub.Show(false); hub.gameObject.SetActive(false); ShowBattle(true); sfx.PlayMusic("battle");
            StartCoroutine(DepartReveal());   // 런(층 보드·시작 유물)이 검은 화면 뒤에서 시작되고, 잠시 뒤 걷힌다
        }
        const float DepartFadeIn = .6f, DepartHold = .8f, DepartFadeOut = .6f;
        IEnumerator DepartReveal() { yield return new WaitForSecondsRealtime(DepartHold); yield return hud.Fade(false, DepartFadeOut); }

        public void ShowBattle(bool on) { board.gameObject.SetActive(on); dice.gameObject.SetActive(on); }

        // 한 판: 시작 유물(고유 유물 캐릭터는 생략) → 층 반복 → 승리/패배
        public IEnumerator Run(int sd, Loadout lo = null)
        {
            S = Rules.NewGame(sd, lo); lastWin = false; Theme.SetRusted(S.ember > 0);   // 불씨 단계면 녹슨 탑
            Backdrop.SetAct(0);   // 지난 런의 2·3막 배경색이 출정 화면에 남지 않게
            phase = Phase.Busy; hud.ClearLog(); hud.Sync(S);
            if (Rules.Ch(S).relic == null)
            {
                string pick = null; yield return hud.PickRelic(Rules.Offer(S), false, id => pick = id);
                if (pick != null) Rules.PickRelic(S, pick);
            }
            yield return RunFloors();
        }

        // 층 반복 (튜토리얼 런도 1층 뒤로는 이걸 쓴다)
        public IEnumerator RunFloors()
        {
            for (; ; )
            {
                yield return Floor();
                if (S.hp <= 0) { CommitRun(false); phase = Phase.Over; yield return hud.GameOver(S, S.endless); yield break; }
                if (S.stage == Rules.STAGES.Length - 1)
                {
                    actClear = SplitAct();   // 3막(눈먼 왕) 기록
                    bool go = false; yield return AskEndless(b => go = b);
                    if (!go) { CommitRun(true); phase = Phase.Over; yield return hud.GameOver(S, true); yield break; }
                    S.endless = true; lastWin = true;
                }
                int act0 = Rules.Act(S.stage);
                yield return BetweenFloors();
                if (Rules.Act(S.stage) != act0) actFade = true; else climb = true;   // 막이 바뀌면 검은 화면 페이드, 같은 막이면 벽이 흐르는 층 오르기
            }
        }

        public IEnumerator AskEndless(System.Action<bool> done)
        {
            string id = null; yield return hud.PickRelic(new List<RelicDef>(EndlessOffer), false, x => id = x, Rules.MON[Rules.BossOf(S, Rules.STAGES.Length - 1)].name + " 격파!", (actClear != null ? actClear + "   " : "") + "끝없는 탑을 오를까? 승리는 이미 기록된다"); actClear = null;
            done(id == EndlessOffer[0].id);   // Esc = 내려간다
        }
        static readonly RelicDef[] EndlessOffer =
        {
            new RelicDef { id = "boon_endless", name = "끝없는 탑", desc = "계속 오른다. 모든 몬스터가 쏟아지고 층마다 더 세진다. 쓰러져도 승리와 쇠조각은 남는다", color = 0xff8a3d },
            new RelicDef { id = "boon_home", name = "탑을 내려간다", desc = "여기서 런을 마치고 정산한 뒤 대장간으로 돌아간다", color = 0xeac481 },
        };

        // 층 사이: 엘리트·보스 층이면 보물상자(유물 3택 1), 그다음 쉼터 (상점 / 대장장이 / 휴식 중 하나 — Hud.FloorBreak/ShopView).
        // 막 돌파 보상 3택 1은 없앴고, 1·2막 끝에는 뼈 주사위(+1)를 그냥 준다 (사용자 2026-12-22). 막 기록은 막 전환 페이드 글자로 보여 준다 (actSplit)
        public IEnumerator BetweenFloors()
        {
            if (Rules.ActEnd(S.stage)) actSplit = SplitAct();   // 막 기록은 상자를 여는 시간 앞에서 끊는다
            if (Rules.EliteFloor(S.stage)) yield return hud.EliteTalk(Rules.EliteOf(S, S.stage));
            if (Rules.ChestFloor(S.stage)) yield return OpenChest();   // 사용자 2026-12-22
            if (Rules.ActEnd(S.stage) && S.stage + 1 < Rules.STAGES.Length) { int h = Rules.ActMend(S); if (h > 0) { hud.Log("막 이동: 체력 +" + h + " 회복"); hud.Sync(S); actSplit += "   ·   체력 +" + h + " 회복"; } }   // 막 이동 회복 (사용자 2026-12-23)
            if (Rules.ActDieBoon(S.stage)) { Rules.ActBreak(S, "boon_die"); hud.Log("뼈 주사위: 매 턴 주사위 +1"); hud.Sync(S); actSplit += "   ·   주사위 +1"; }
            if (Rules.ShopFloor(S.stage)) { hud.Sync(S); yield return hud.FloorBreak(S); }   // 보스·엘리트 층이 아니면 쉼터 (상점 / 대장장이 / 휴식 중 하나, ShopView.FloorBreak)
            Rules.NextStage(S); hud.Sync(S);
        }

        // 보물상자: 열기 연출 → 유물 3개 중 하나. 남은 유물이 하나도 없으면 빈 상자 (완전 회복 대체 보상은 뺌, 사용자 2026-12-25)
        IEnumerator OpenChest()
        {
            var roll = Rules.EliteChest(S); var offer = roll.items; string pick = null;
            if (offer.Count == 0) { hud.Log("상자가 비어 있다"); yield break; }
            yield return hud.Chest(Rules.MON[Rules.BossOf(S, S.stage)].name + " 격파!", roll);
            yield return hud.PickRelic(offer, false, id => pick = id, "보물상자", "유물 하나를 고른다");
            Rules.PickRelic(S, pick); hud.Sync(S);
        }

        bool climb, actFade; string actClear, actSplit;
        // 막 사이 (사용자 2026-12-21): 검은 화면으로 페이드 → 새 막 이름 → 배경색을 바꾼 채로 걷힌다. 1막은 원래 배경, 2막 푸른빛, 3막 붉은빛
        IEnumerator ActFade()
        {
            yield return hud.Fade(true, ActFadeIn);
            board.gameObject.SetActive(false); Backdrop.SetAct(Rules.Act(S.stage));
            yield return hud.FadeCaption(Rules.Endless(S.stage) ? "무한 탑" : (Rules.Act(S.stage) + 1) + "막", Hud.FloorName(S.stage) + (actSplit != null ? "   ·   " + actSplit : ""), ActHold); actSplit = null;   // 지난 막 기록
            yield return hud.Fade(false, ActFadeOut);
            if (board) board.gameObject.SetActive(true);   // Build 가 새 층을 깔고 FloorIntro 가 타일을 키운다
        }
        const float ActFadeIn = .6f, ActHold = 1.1f, ActFadeOut = .6f;
        IEnumerator Climb()
        {
            // 보드는 제자리에서 흐려진 뒤 통째로 숨는다 (아래 UI 패널 위로 지나가지 않게, 페이드 안 받는 뱃지도 함께, 사용자 2026-12-20)
            var bt = board.transform; var a = bt.localPosition;
            var sr = bt.GetComponentsInChildren<SpriteRenderer>(); var tm = bt.GetComponentsInChildren<TextMesh>();
            var sc = new Color[sr.Length]; var tc = new Color[tm.Length];
            for (int i = 0; i < sr.Length; i++) sc[i] = sr[i].color; for (int i = 0; i < tm.Length; i++) tc[i] = tm[i].color;
            StartCoroutine(Tw.Run(.3f, Ease.InQuad, k =>
            {
                for (int i = 0; i < sr.Length; i++) if (sr[i]) { var c = sc[i]; c.a *= 1 - k; sr[i].color = c; }
                for (int i = 0; i < tm.Length; i++) if (tm[i]) { var c = tm[i].color; c.a = tc[i].a * (1 - k); tm[i].color = c; }
                if (k >= 1) bt.gameObject.SetActive(false);
            }, bt));
            yield return Backdrop.Ascend(1.1f);   // 벽은 한 장 흘러내린다
            if (!bt) yield break;
            for (int i = 0; i < sr.Length; i++) if (sr[i]) sr[i].color = sc[i]; for (int i = 0; i < tm.Length; i++) if (tm[i]) tm[i].color = tc[i];
            bt.localPosition = a; bt.gameObject.SetActive(true);   // Build 가 새 층을 제자리에 다시 깐다 (FloorIntro 가 타일을 0에서 키우고 레인을 아래에서 올림)
        }

        // 밸런스 랩 "이 층 다시" (LiveBalance.Restart): 내 턴 입력 중에만. 지금 턴을 접고 Floor 가 이 상태로 층을 새로 깐다. null = 됨, 아니면 못 한 이유
        State liveNext;
        public string LiveRestart(bool keepNow)
        {
            if (!Tutorial.Done) return "튜토리얼 중에는 안 돼요";
            if (phase != Phase.Input || hud.Modal || resolving) return "내 턴(주사위 놓는 중)에만 돼요";
            var T = Rules.LiveRestart(S, keepNow); if (T == null) return "이 층 시작 기록이 없어요";
            liveNext = T; return null;
        }

        // 한 층: 끝나면 S.hp<=0 이거나 Cleared
        public IEnumerator Floor()
        {
          for (; ; )
          {
            phase = Phase.Busy;
            if (actFade) { actFade = climb = false; yield return ActFade(); }
            if (climb) { climb = false; yield return Climb(); }   // 층 오르기: 지난 보드는 흐려지고 벽이 흘러내린다 (사용자 2026-12-19)
            Backdrop.SetAct(Rules.Act(S.stage));
            board.Build(S); hud.Sync(S); dice.Sync(S); AchRules.FloorStart(Stats);
            yield return board.FloorIntro(S);
            for (; ; )
            {
                yield return Turn();
                if (liveNext != null) break;
                if (S.hp <= 0) yield break;
                if (Rules.Cleared(S)) { AchRules.FloorClear(S, Stats); Meta.CheckAch(S, Stats); yield return board.FloorClear(S); yield break; }
                Rules.StartTurn(S);
            }
            S = liveNext; liveNext = null; runS = S;   // 런 기록(업적)은 이어서
            hud.Log("[밸런스 랩] " + (S.stage + 1) + "층을 처음부터 다시");
          }
        }

        // 한 턴: 굴림 → 입력 → 내 공격 → 적 턴
        public IEnumerator Turn()
        {
            phase = Phase.Busy; endRequested = false; board.selAt = -99;   // 고른 칸은 턴마다 풀린다 (클릭 = 고정으로 돌아감)
            hud.Sync(S); board.Sync(S); dice.Sync(S); tut.TurnTips(S);
            yield return hud.TurnBanner(S);
            yield return dice.RollAll(S, AllIdx(), true);
            phase = Phase.Input; dice.InputEnabled = true; AfterChange();   // 입력 단계에서 동기화해야 방어 미리보기가 맞다
            while (!endRequested && liveNext == null) yield return null;
            dice.InputEnabled = false; phase = Phase.Busy;
            if (liveNext != null) yield break;   // 밸런스 랩: 이 층 다시
            yield return Resolve();
        }

        public IEnumerator Resolve()
        {
            resolving = true;
            int k0 = S.kills; AchRules.BeforeResolve(S, Stats); board.Snapshot(S); var ev = Rules.ResolvePlayer(S); AchRules.Track(S, Stats, ev, true);
            yield return board.PlayPlayer(S, ev);
            LogPlayer(ev, S.kills - k0);
            hud.Sync(S); board.Sync(S);
            if (!Rules.Cleared(S))
            {
                var ev2 = Rules.ResolveEnemies(S); AchRules.Track(S, Stats, ev2, false);
                yield return board.PlayEnemies(S, ev2);
                LogEnemies(ev2);
                hud.Sync(S); board.Sync(S);
            }
            Meta.CheckAch(S, Stats);   // 런 중 업적 (한 방 300, 퍼펙트 누적 …) → Hud 알림
            resolving = false; if (!Qa.Active) Time.timeScale = 1;
        }

        // 전투 로그 한두 줄 + 유물 발동 표시
        void LogPlayer(List<Ev> ev, int kills)
        {
            int dealt = 0; foreach (var e in ev) if (e.k == "dmg" && e.b == 0) dealt += e.v;   // 유물 반짝임은 BoardView가 박자에 맞춰
            if (dealt > 0) hud.Log(kills > 0 ? $"공격 {dealt} — {kills}마리 처치" : $"공격 {dealt}");
            int pf = 0; foreach (var e in ev) if (e.k == "kill" && e.b > 0) pf++; if (pf > 0) hud.Log($"퍼펙트 {pf}번 — 콤보 {S.pchain}");
            foreach (var e in ev) if (e.k == "loot") hud.Log("전리품 — 다음 턴 주사위 +1");
        }
        void LogEnemies(List<Ev> ev)
        {
            int took = 0, blocked = 0; bool any = false;
            foreach (var e in ev) { if (e.k == "hit") { any = true; took += e.v; blocked += e.b; } if (e.k == "freeze") hud.Log("빙결 — 적 턴이 멈췄다"); if (e.k == "drop") hud.Log("증원이 떨어졌다"); if (e.k == "confuse") hud.Log("혼란 — 적이 공격을 잊었다"); if (e.k == "mend") hud.Log($"회복 — 체력 +{e.v}");
                if (e.k == "burst" || e.k == "delay") hud.PulseRelic(e.t);
                if (e.k == "ward") { hud.PulseRelic("ward"); hud.Log($"수호 부적 — 피해 {e.v} 막음"); }
                if (e.k == "revive") { hud.PulseRelic("phoenix"); hud.Log($"불사조 깃털 — 체력 +{e.v}로 부활"); } }
            if (any) hud.Log(blocked > 0 ? $"적의 공격: {took} 피해 ({blocked} 막음)" : $"적의 공격: {took} 피해");
            if (any && Rules.Has(S, "thorns")) hud.PulseRelic("thorns");
            if (S.carry > 0) hud.PulseRelic("sandbag");
        }

        List<int> AllIdx() { var l = new List<int>(); for (int i = 0; i < S.dice.Count; i++) if (!S.dice[i].curse) l.Add(i); return l; }

        // ── 입력 처리 (Dice3D·Hud·Tutorial이 부른다) ──
        public void Place(int i, int at)
        {
            if (phase != Phase.Input || i < 0 || i >= S.dice.Count) return;
            if (!tut.AllowPlace(i, at)) { dice.Sync(S); return; }
            if (!Rules.CanUse(S.dice[i])) { sfx.Play("ui_deny"); dice.Sync(S); return; }   // 자물쇠 도둑
            int inSlot = 0; foreach (var d in S.dice) if (d != S.dice[i] && d.at == at) inSlot++;
            if (at == Rules.Def && S.noDef || at != Rules.Tray && inSlot >= Rules.MaxPerSlot) { sfx.Play("ui_deny"); if (at == Rules.Def && S.noDef) board.Popup(new Vector3(Layout.DefSlot.x, Layout.DefSlot.y + .9f, 0), "방어칸 잠김", Pal.Violet, .3f); dice.Sync(S); return; }
            S.dice[i].at = at; if (at != Rules.Tray) S.dice[i].locked = S.dice[i].curse;
            AfterChange();
        }

        // 놓은 주사위를 모두 트레이로 (Q / Backspace)
        public void RecallAll()
        {
            bool any = false; for (int i = 0; i < S.dice.Count; i++) if (S.dice[i].at != Rules.Tray && tut.AllowPlace(i, Rules.Tray)) { S.dice[i].at = Rules.Tray; S.dice[i].locked = S.dice[i].curse; any = true; }
            if (any) { sfx.Play("die_return"); AfterChange(); } else sfx.Play("ui_deny");
        }

        public void ToggleLock(int i)
        {
            if (phase != Phase.Input || i < 0 || i >= S.dice.Count) return;
            var d = S.dice[i]; if (d.curse || d.at != Rules.Tray) return;
            d.locked = !d.locked; sfx.Play(d.locked ? "lock_on" : "lock_off"); AfterChange();
        }

        public void Reroll(double g = .5)
        {
            if (phase != Phase.Input || !tut.AllowReroll()) return;
            bool blood = Rules.BloodNext(S);
            var idx = Rules.Reroll(S, g);
            if (idx == null) { sfx.Play("ui_deny"); hud.Deny("reroll"); return; }
            if (blood) { hud.Log("피의 계약 — 체력 3"); hud.PulseRelic("blood"); }
            board.selAt = -99; StartCoroutine(RerollCo(idx));
        }
        IEnumerator RerollCo(List<int> idx)
        {
            phase = Phase.Busy; dice.InputEnabled = false;
            tut.BeforeRoll(S, idx);
            yield return dice.RollAll(S, idx, false);
            phase = Phase.Input; dice.InputEnabled = true; AfterChange();
        }

        public void Freeze()
        {
            if (phase != Phase.Input) return;
            if (Rules.Ch(S).skill == "reroll")   // 도박사: 한 번 더 = 바로 리롤 +1 (장전 없음)
            {
                if (!Rules.UseJoker(S)) { sfx.Play("ui_deny"); hud.Deny("freeze"); return; }
                sfx.Play("freeze_arm"); hud.Log("한 번 더 — 리롤 +1"); AfterChange(); return;
            }
            if (Rules.Ch(S).skill == "joker")   // 조커 주사위를 바로 트레이로 (장전 없음, 지금 쓰는 캐릭터 없음)
            {
                if (!Rules.UseJoker(S)) { sfx.Play("ui_deny"); hud.Deny("freeze"); return; }
                sfx.Play("freeze_arm"); hud.Log("조커 주사위 — 족보에서 아무 눈이 된다"); StartCoroutine(JokerCo()); return;
            }
            bool was = S.freeze; Rules.ToggleFreeze(S);
            if (was == S.freeze) { sfx.Play("ui_deny"); hud.Deny("freeze"); return; }
            sfx.Play(S.freeze ? "freeze_arm" : "freeze_thaw"); board.SetFreezeArmed(S.freeze && Rules.Ch(S).skill == "freeze"); AfterChange();
        }

        IEnumerator JokerCo()
        {
            phase = Phase.Busy; dice.InputEnabled = false;
            yield return dice.RollAll(S, new List<int> { S.dice.Count - 1 }, false);
            phase = Phase.Input; dice.InputEnabled = true; AfterChange();
        }

        // 디버그: 지금 층의 적·증원을 모두 없애고 턴을 끝내 층 클리어 흐름으로 (처치·쇠조각은 안 준다)
        public void DebugClear()
        {
            foreach (var col in S.cols) col.Clear(); S.reinf.Clear(); if (S.hold != null) System.Array.Clear(S.hold, 0, S.hold.Length);
            foreach (var d in S.dice) d.at = Rules.Tray;
            board.Sync(S); dice.Sync(S); hud.Sync(S); hud.Log("[디버그] 방 클리어"); endRequested = true;
        }
        public void RequestEnd() { if (phase == Phase.Input && tut.AllowEnd()) endRequested = true; }

        public void AfterChange() { dice.Sync(S); board.Sync(S); hud.Sync(S); tut.OnChange(S); }

        // 화면 흔들기 (작게, 히트스톱 없음)
        // 겹친 흔들기가 흔들리는 중 위치를 기준으로 잡으면 오프셋이 누적된다 → 기준은 항상 원점
        public void Shake(float amp, float dur = .25f) { world.localPosition = Vector3.zero; StartCoroutine(Tw.Shake(world, amp, dur)); }
    }
}
