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
            dice.OnPlace += Place; dice.OnToggleLock += ToggleLock;
            hud.OnReroll += Reroll; hud.OnEnd += RequestEnd; hud.OnFreeze += Freeze;
        }

        void Start() { if (Qa.Active) Qa.Begin(this); else StartCoroutine(Flow()); }

        void Update()
        {
            // 빨리 감기: 공격·적 턴 연출 중 누르고 있으면 연출 시계 2.5배 (감속·정지는 없음)
            float ts = resolving && !hud.Modal && Input.GetMouseButton(0) ? 2.5f : 1f;
            if (!Qa.Active && Time.timeScale != ts) Time.timeScale = ts;
            if (dice) dice.InputEnabled = phase == Phase.Input && !hud.Modal;
            if (phase != Phase.Input || tut.BlocksKeys || hud.Modal) return;
            if (Input.GetKeyDown(KeyCode.R)) Reroll();
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)) RequestEnd();
            if (Input.GetKeyDown(KeyCode.F)) Freeze();
            // 칸을 클릭해 고른 뒤 숫자키 1~7: 접시의 그 번호 주사위를 그 칸으로
            // 고른 칸이 없으면 마우스 아래 칸
            int tgt = board.selAt != -99 ? board.selAt : dice.MouseSlot();
            if (tgt != -99) for (int k = 1; k <= 7; k++) if (Input.GetKeyDown(KeyCode.Alpha0 + k) || Input.GetKeyDown(KeyCode.Keypad0 + k)) { int i = dice.DieAtSpot(k); if (i >= 0) Place(i, tgt); else sfx.Play("ui_deny"); }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Backspace)) RecallAll();
        }

        // 타이틀 → (첫 실행: 튜토리얼 런) → 정산 → 대장간 → 출정 → 런 → 정산 → 대장간 …
        public IEnumerator Flow()
        {
            Meta.Load(); ShowBattle(true);
            phase = Phase.Title; yield return hud.Title(); sfx.PlayMusic("battle");
            for (; ; )   // 대장간에서 시작 → 출정. 첫 출정은 튜토리얼 판
            {
                yield return HubVisit();
                if (!Tutorial.Done) yield return tut.Run(this);
                else yield return Run(seed != 0 ? seed : System.Environment.TickCount, Meta.ToLoadout());
                Settle();
            }
        }

        // 런 결과를 저장 (쇠조각은 hub.Settle이 더하고 카운트업한다)
        public void Settle()
        {
            pendingSettle = Rules.ScrapSettle(S); Meta.RecordRun(S.stage + 1, lastWin); Meta.Save();
        }

        public IEnumerator HubVisit()
        {
            phase = Phase.Busy; ShowBattle(false); hub.gameObject.SetActive(true); hub.Show(true); sfx.PlayMusic("hub");
            if (pendingSettle > 0) { yield return hub.Settle(pendingSettle); pendingSettle = 0; }
            if (Tutorial.HubPending) StartCoroutine(tut.HubIntro(hub));
            bool go = false; yield return hub.Run(d => go = d);
            hub.Show(false); hub.gameObject.SetActive(false); ShowBattle(true); sfx.PlayMusic("battle");
        }

        public void ShowBattle(bool on) { board.gameObject.SetActive(on); dice.gameObject.SetActive(on); }

        // 한 판: 시작 유물(고유 유물 캐릭터는 생략) → 층 반복 → 승리/패배
        public IEnumerator Run(int sd, Loadout lo = null)
        {
            S = Rules.NewGame(sd, lo); lastWin = false;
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
                if (S.hp <= 0) { phase = Phase.Over; yield return hud.GameOver(S, false); yield break; }
                if (S.stage == Rules.STAGES.Length - 1) { lastWin = true; phase = Phase.Over; yield return hud.GameOver(S, true); yield break; }
                yield return BetweenFloors();
            }
        }

        // 층 사이: 막 끝이면 완전 회복 + 막 보상 3택 1, 그다음 유물 3개 + 임시 주사위 1개 + 휴식 (유물 6개면 고른 뒤 버릴 유물 선택)
        public IEnumerator BetweenFloors()
        {
            string pick = null;
            if (Rules.ActEnd(S.stage))
            {
                yield return hud.PickRelic(new List<RelicDef>(Rules.BOONS), false, id => pick = id, (Rules.Act(S.stage) + 1) + "막 돌파!", "체력이 모두 회복된다. 보상 하나를 고른다");
                Rules.ActBreak(S, pick); pick = null; hud.Sync(S);
            }
            var offer = Rules.Offer(S); string kind = Rules.DieOffer(S), drop = null;
            if (kind != null) offer.Add(new RelicDef { id = "die_" + kind, name = Rules.DieName(kind), desc = Rules.DieDesc(kind) + " (" + Rules.DieTurns(kind) + "턴)", color = 0x3a3446 });
            yield return hud.PickRelic(offer, true, id => pick = id, null, null, d => drop = d);
            if (pick == null) Rules.Rest(S);
            else if (pick.StartsWith("die_")) Rules.TakeDie(S, pick.Substring(4));
            else if (drop != null) Rules.SwapRelic(S, drop, pick); else Rules.PickRelic(S, pick);
            Rules.NextStage(S);
        }

        // 한 층: 끝나면 S.hp<=0 이거나 Cleared
        public IEnumerator Floor()
        {
            phase = Phase.Busy;
            board.Build(S); hud.Sync(S); dice.Sync(S);
            yield return board.FloorIntro(S);
            for (; ; )
            {
                yield return Turn();
                if (S.hp <= 0) yield break;
                if (Rules.Cleared(S)) { yield return board.FloorClear(S); yield break; }
                Rules.StartTurn(S);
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
            while (!endRequested) yield return null;
            dice.InputEnabled = false; phase = Phase.Busy;
            yield return Resolve();
        }

        public IEnumerator Resolve()
        {
            resolving = true;
            int k0 = S.kills; var ev = Rules.ResolvePlayer(S);
            yield return board.PlayPlayer(S, ev);
            LogPlayer(ev, S.kills - k0);
            hud.Sync(S); board.Sync(S);
            if (!Rules.Cleared(S))
            {
                var ev2 = Rules.ResolveEnemies(S);
                yield return board.PlayEnemies(S, ev2);
                LogEnemies(ev2);
                hud.Sync(S); board.Sync(S);
            }
            resolving = false; if (!Qa.Active) Time.timeScale = 1;
        }

        // 전투 로그 한두 줄 + 유물 발동 표시
        void LogPlayer(List<Ev> ev, int kills)
        {
            int dealt = 0; foreach (var e in ev) { if (e.k == "dmg") dealt += e.v; if (e.k == "echo") hud.PulseRelic("echo"); }
            if (dealt > 0) hud.Log(kills > 0 ? $"공격 {dealt} — {kills}마리 처치" : $"공격 {dealt}");
            if (kills > 0 && Rules.Has(S, "fang")) hud.PulseRelic("fang");
            foreach (var e in ev) { if (e.k == "bounce") hud.PulseRelic("ricochet"); if (e.k == "loot") { hud.PulseRelic("loot"); hud.Log("전리품 — 다음 턴 주사위 +1"); } }
        }
        void LogEnemies(List<Ev> ev)
        {
            int took = 0, blocked = 0; bool any = false;
            foreach (var e in ev) { if (e.k == "hit") { any = true; took += e.v; blocked += e.b; } if (e.k == "freeze") hud.Log("빙결 — 적 턴이 멈췄다"); if (e.k == "drop") hud.Log("증원이 떨어졌다"); if (e.k == "confuse") hud.Log("혼란 — 적이 공격을 잊었다"); if (e.k == "mend") hud.Log($"회복 — 체력 +{e.v}"); }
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

        public void Reroll()
        {
            if (phase != Phase.Input || !tut.AllowReroll()) return;
            var idx = Rules.Reroll(S);
            if (idx == null) { sfx.Play("ui_deny"); hud.Deny("reroll"); return; }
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
            bool was = S.freeze; Rules.ToggleFreeze(S);
            if (was == S.freeze) { sfx.Play("ui_deny"); hud.Deny("freeze"); return; }
            sfx.Play(S.freeze ? "freeze_arm" : "freeze_thaw"); board.SetFreezeArmed(S.freeze && Rules.Ch(S).skill == "freeze"); AfterChange();
        }

        public void RequestEnd() { if (phase == Phase.Input && tut.AllowEnd()) endRequested = true; }

        public void AfterChange() { dice.Sync(S); board.Sync(S); hud.Sync(S); tut.OnChange(S); }

        // 화면 흔들기 (작게, 히트스톱 없음)
        public void Shake(float amp, float dur = .25f) { StartCoroutine(Tw.Shake(world, amp, dur)); }
    }
}
