// -autoshot 시나리오 (coordinator 소유). 비트 ID는 design/presentation-bible.md 번호.
// 각 단계는 (id, 코루틴). 실패해도 Qa.Run이 다음 단계로 넘어간다.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DiceKnight
{
    public static class QaScript
    {
        static Game G; static State S => G.S;
        static IEnumerator Wait(float s) { float t = 0; while (t < s) { t += Time.deltaTime; yield return null; } }

        public static List<(string, IEnumerator)> Steps(Game g)
        {
            G = g; Hud.AutoClick = 1.2f; Meta.ResetForQa();
            return new List<(string, IEnumerator)>
            {
                ("B01_title", Title()),
                ("TUT", Tut()),
                ("B02_floor", NewFloor(7, new[] { 4, 4, 3 }, "knight", 0)),
                ("B04_roll", Roll()),
                ("THROW", Throw()),
                ("B05_lock", Lock()),
                ("B07_combo", Combo()),
                ("B10_telegraph", Telegraph()),
                ("B11_attack", Attack()),
                ("PL_polish", Polish()),
                ("FX_combo", FxCombo()),
                ("GFX_hit", GfxHit()),
                ("GFX_mood", GfxMood()),
                ("GFX_hurt", GfxHurt()),
                ("GFX_open", GfxOpen()),
                ("FX_boss", FxBossDie(false)),
                ("FX_elite", FxBossDie(true)),
                ("PL_calc", Calc()),
                ("BTN_states", BtnStates()),
                ("SEAL", Seal()),
                ("SWAP", Swap()),
                ("CAST", Cast()),
                ("SMOKE_floor", Smoke()),
                ("B04_blank", Blank()),
                ("B11_storm", Storm()),
                ("PIERCE", Pierce()),
                ("B02_boss", Boss()),
                ("RELIC_pick", Relic()),
                ("SHOP_receipt", Receipt()),
                ("SHOP_wagon", Wagon()),
                ("B19_over", Over()),
                ("ENDLESS", Endless()),
                ("ASCEND", Ascend()),
                ("CODEX", Codex()),
                ("HUB", HubTour()),
                ("HUB_bust", HubBust()),   // 반실사 상반신 6명 + 잠긴 실루엣
                ("FLOW", Flow()),
                ("PAUSE", PauseShot()),
                // 대장장이 (사용자 2026-12-26: 대화창 → 새기기 팝업 / 인첸트 팝업. 한 번 들를 때 한쪽만: 새기기는 한 번에 15씩 여러 번, 인첸트는 고를 때 30). 같은 층에서 여러 번 여니까 캡처마다 S.smithStage = -1 로 "이번 방문에 이미 한쪽을 함"을 푼다.
                // 인첸트 팝업 (QaForgeStep 2·3 · QaEnchBuy)은 Forge가 열면서 30을 낸다: 캡처의 쇠조각 = 여기서 준 값 - 30. 새기기 팝업 (QaForgeStep 1 · QaCarveRow)은 값 없이 열리고 새길 때마다 15
                ("UI_smith", UiShot("UI_smith", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 80; S.ench = null; S.enchOffer = new[] { "poison", "confuse", "dark" }; S.enchOfferStage = S.stage; return ov.QaForge(S); })),   // 대화창: 대장장이 말상자 + 선택지 두 줄 ([1] 주사위 눈 새기기 한 번에 15 / [2] 인첸트 걸기 30)
                ("UI_smith_poor", UiShot("UI_smith_poor", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 20; return ov.QaForge(S); })),   // 대화창, 쇠조각 20: 인첸트 쪽은 못 고른다 (붉은 값 · "쇠조각이 모자란다")
                ("UI_forge", UiShot("UI_forge", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 40; Overlays.QaForgeStep = 1; return ov.QaForge(S); })),   // 새기기 팝업 (원래 화면: 주사위 줄마다 새기기 버튼 + 값 15. 아직 안 새겨서 닫기 대신 뒤로)
                ("FORGE_fx", UiShot("FORGE_fx_end", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 40; Overlays.QaCarveRow = 2; Overlays.QaFxShot = "FORGE_fx"; return ov.QaForge(S); })),   // 새기기 연출 연속 66장 (2프레임 간격). 끝 장면 = 한 번 새긴 뒤 (쇠조각 40 → 25, 버튼은 그대로 살아 있고 뒤로가 닫기로 바뀐다. 불티는 남지 않는다)
                ("FORGE_fx2", UiShot("FORGE_fx2_end", new[] { 4, 4, 3 }, ov => { foreach (var id in new[] { "oath", "fourth" }) if (!S.relics.Contains(id)) S.relics.Add(id); S.smithStage = -1; S.scrap = 40; Overlays.QaCarveRow = 0; Overlays.QaFxShot = "FORGE_fx2"; return ov.QaForge(S); })),   // 두 단
                ("UI_enchant", UiShot("UI_enchant", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 80; S.ench = new[] { "poison", null, null }; S.enchOffer = new[] { "poison", "confuse", "dark" }; S.enchOfferStage = S.stage; Overlays.QaForgeStep = 2; return ov.QaForge(S); })),   // 인첸트 팝업 (값을 낸 뒤, 아직 아무것도 안 고름): 왼쪽 인첸트 셋 · 오른쪽 주사위 셋, 주사위 1은 이미 걸림 (독 고정, 어둡다). 걸기 버튼은 꺼져 있다 (Core/Enchant.cs)
                ("UI_enchpop_sel", UiShot("UI_enchpop_sel", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 80; S.ench = new[] { "poison", null, null }; S.enchOffer = new[] { "poison", "confuse", "dark" }; S.enchOfferStage = S.stage; Overlays.QaForgeStep = 3; Overlays.QaEnchDie = 2; Overlays.QaEnchSel = "confuse"; return ov.QaForge(S); })),   // 인첸트 팝업, 혼란 + 주사위 3 고름: 고른 칸 둘이 혼란 색, 주사위 3에 혼란 그림 미리보기, 탭 2, 걸기 버튼 "주사위 3에 걸기 / 혼란 인첸트"
                ("UI_enchtier", UiShot("UI_enchtier", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 50; S.ench = null; S.enchOffer = new[] { "bolt", "fire", "steel" }; S.enchOfferStage = S.stage; Overlays.QaForgeStep = 3; Overlays.QaEnchDie = 1; Overlays.QaEnchSel = "fire"; Overlays.QaEnchTier = 3; return ov.QaForge(S); })),   // 인첸트 팝업 (주사위 2 + 화염, 탭 3): 효과 띠에 3개일 때 효과, 닫기·뒤로 없음
                ("ENCH_fx", UiShot("ENCH_fx_end", new[] { 4, 4, 3 }, ov => { S.smithStage = -1; S.scrap = 50; S.ench = null; S.enchOffer = new[] { "bolt", "fire", "steel" }; S.enchOfferStage = S.stage; Overlays.QaEnchBuy = true; Overlays.QaEnchDie = 1; Overlays.QaEnchSel = "fire"; Overlays.QaFxShot = "ENCH_fx"; return ov.QaForge(S); })),   // 인첸트 걸기 연출 연속 36장 (2프레임 간격): 불티 → 망치 → 주사위 2가 화염 색으로. 끝 장면 = 주사위 2 "화염 고정", 버튼 "닫기 [Enter]", 닫기만 남는다
                ("UI_forge2", UiShot("UI_forge2", new[] { 4, 4, 3 }, ov => { foreach (var id in new[] { "oath", "fourth" }) if (!S.relics.Contains(id)) S.relics.Add(id); S.smithStage = -1; S.scrap = 10; Overlays.QaForgeStep = 1; return ov.QaForge(S); })),   // 새기기 화면, 주사위 6개 → 2단. 쇠조각 10: 값 15가 모두 붉다 (살 수 있는 2단은 FORGE_fx2_end)
                ("UI_enchant6", UiShot("UI_enchant6", new[] { 4, 4, 3 }, ov => { foreach (var id in new[] { "oath", "fourth" }) if (!S.relics.Contains(id)) S.relics.Add(id); S.smithStage = -1; S.scrap = 80; S.enchOffer = new[] { "pierce", "steel", "bolt" }; S.enchOfferStage = S.stage; Overlays.QaForgeStep = 2; return ov.QaForge(S); })),   // 인첸트 팝업, 주사위 6개 (유물을 스스로 더한다): 주사위 칸이 두 줄 (3 + 3, 작은 칸)
                ("UI_break", BreakShot()),
                ("UI_break_reroll", BreakRerollShot()),
                ("UI_break_two", BreakTwoShot()),   // 쉼터 주사위 2개 다른 눈 (1·3): 황금마차·보물상자가 떠오르고 대장장이는 가라앉음, "하나를 고른다 [1·3 · 클릭]"   // 쉼터 다시 굴리기: 고를 차례(1 → 들어가기/다시 굴리기) → 다시 굴려 3, 버튼 잠김
                ("BREAK_flow", BreakFlow()),   // 쉼터 굴림 → 보물상자 화면 넘어가는 사이 (전투판 네모 비침 수정 확인)
                ("CHEST_plain", ChestShot("CHEST_plain", r => !r.mimic && !r.big && r.grade == 0)),   // 쉼터 상자: 씨앗을 찾아 그 결과가 나오게 (등급·5개·미믹)
                ("CHEST_rare", ChestShot("CHEST_rare", r => !r.mimic && !r.big && r.grade == 1)),
                ("CHEST_legend", ChestShot("CHEST_legend", r => !r.mimic && !r.big && r.grade == 2)),
                ("CHEST_big", ChestShot("CHEST_big", r => r.big)),
                ("CHEST_mimic", ChestShot("CHEST_mimic", r => r.mimic, 40)),   // 미믹: 쇠조각 15 / 체력 5 고르기 (쇠조각 충분)
                ("CHEST_mimic_poor", ChestShot("CHEST_mimic_poor", r => r.mimic, 6)),   // 쇠조각 부족: 1번 잠김   // 쉼터 주사위: 3(보물상자)이 나온 뒤
                ("UI_confirm", UiShot("UI_confirm", new[] { 4, 4, 3 }, ov => ov.QaConfirm())),
                ("UI_help", UiShot("UI_help", new[] { 4, 4, 3 }, ov => { Overlays.QaHelpOff = 0; return ov.Help(); })),
                ("UI_help2", UiShot("UI_help2", new[] { 4, 4, 3 }, ov => { Overlays.QaHelpOff = 9.5f; return ov.Help(); })),
                ("UI_help3", UiShot("UI_help3", new[] { 4, 4, 3 }, ov => { Overlays.QaHelpOff = 15.5f; return ov.Help(); })),   // 층과 막 ~ 조작
                ("UI_help4", UiShot("UI_help4", new[] { 4, 4, 3 }, ov => { Overlays.QaHelpOff = 40f; return ov.Help(); })),   // 맨 아래 (스크롤 끝에서 멈춘다)
                ("UI_help_hunter", UiShot("UI_help_hunter", new[] { 4, 4, 3 }, ov => { S.ch = "hunter"; Overlays.QaHelpOff = 15.5f; return ov.Help(); })),   // 사냥꾼: 방어도·룬 관통 문단
                ("UI_help_rogue", UiShot("UI_help_rogue", new[] { 4, 4, 3 }, ov => { S.ch = "mystic"; Overlays.QaHelpOff = 15.5f; return ov.Help(); })),   // 도적: 급소 충전·독 문단
                ("UI_bag", UiShot("UI_bag", new[] { 4, 4, 3 }, ov => ov.Bag(S, new string[0]))),
                ("UI_ach", UiShot("UI_ach", new[] { 4, 4, 3 }, ov => ov.Achievements())),
                ("UI_relic", UiShot("UI_relic", new[] { 4, 4, 3 }, ov => ov.PickRelic(Rules.Offer(S), true, _ => { }))),
                ("UI_relichover", RelicHover()),   // 유물 카드 호버: 전·후·전환 프레임 (긴 설명 2장 + 고유 1장)
                ("UI_lose", UiShot("UI_lose", new[] { 4, 4, 3 }, ov => ov.GameOver(S, false, 12))),
                ("UI_win", UiShot("UI_win", new[] { 4, 4, 3 }, ov => ov.GameOver(S, true, 30))),
            };
        }

        static IEnumerator Title()
        {
            Qa.Burst("B01", 40, 6); yield return G.hud.Title();   // 풀 인트로 0.1초 간격 프레임 (단계 샷 B01_intro_*는 Overlays가 찍는다)
            Overlays.IntroSeen = false; G.StartCoroutine(ClickAt(1.2f)); yield return G.hud.Title();   // 인트로 도중 클릭 → 끝 상태로 건너뜀 (B01_skip_*)
        }
        static IEnumerator ClickAt(float s) { yield return Wait(s); Qa.ClickFrame = Time.frameCount; }

        static IEnumerator Tut()
        {
            foreach (int code in new[] { 11, 12, 13, 16, 17, 14, 20, 21, 22, 23, 24, 31, 32, 41, 44, 42 })
            {
                yield return G.tut.QaStep(G, code); yield return Qa.ShotWait("TUT_" + code);
            }
            G.tut.QaEnd();
        }

        // 새 판 + 층 등장 연출. faces = 주사위별 해금 눈 수
        static IEnumerator NewFloor(int seed, int[] faces, string ch, int stage)
        {
            G.S = Rules.NewGame(seed, new Loadout { faces = faces, ch = ch });
            for (int s = 0; s < stage; s++) Rules.NextStage(G.S);
            G.ShowBattle(true); G.phase = Phase.Busy; G.hud.Sync(S);
            G.board.Build(S); G.dice.Sync(S);
            Qa.Burst(stage == 0 ? "B02" : "B02boss", 16, 6);
            yield return G.board.FloorIntro(S);
            yield return G.hud.TurnBanner(S);
        }

        static List<int> All() => Enumerable.Range(0, S.dice.Count).Where(i => !S.dice[i].curse).ToList();

        static IEnumerator Roll()
        {
            Qa.Burst("B04", 20, 4); yield return G.dice.RollAll(S, All(), true); G.AfterChange(); yield return Wait(.4f);
            Qa.Burst("B04re", 14, 4); Rules.Reroll(S); yield return G.dice.RollAll(S, new List<int> { 0, 1 }, false); G.AfterChange(); yield return Wait(.3f);
        }

        // 꾹 눌러 다시 굴리기: 턴 첫 굴림은 자동(바늘 가운데) → 게이지 중간·오른쪽 끝·왼쪽 끝 (행운 2)
        static IEnumerator Throw()
        {
            yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0); S.luck = 2; Meta.SetTip("tip_blank");
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.4f); yield return Qa.ShotWait("THROW_idle");
            foreach (var k in new[] { .2f, .47f, 1.47f }) { G.hud.QaHold = k * (float)Rules.GaugeSec; yield return null; yield return null; yield return Qa.ShotWait("THROW_g" + (int)(Rules.Gauge(G.hud.QaHold) * 100)); }   // 가운데 시작: .7 · 오른쪽 끝 명중 .97 · 왼쪽 끝 명중 .03
            G.hud.QaHold = -1; G.phase = Phase.Busy;
        }

        static IEnumerator Lock()
        {
            S.dice[0].locked = true; G.phase = Phase.Input; G.AfterChange(); yield return Qa.BurstWait("B05", 8, 3);
            S.dice[0].locked = false; G.AfterChange(); yield return Wait(.3f);
        }

        static IEnumerator Combo()
        {
            // 페어: 0,1번을 같은 눈으로 0번 레인에
            S.dice[0].v = 3; S.dice[1].v = 3; S.dice[2].v = 1; foreach (var d in S.dice) d.at = Rules.Tray;
            G.AfterChange(); yield return Qa.ShotWait("B04_candidates"); yield return Wait(.2f);
            S.dice[0].at = 0; G.AfterChange(); yield return Wait(.3f);
            S.dice[1].at = 0; G.AfterChange(); yield return Qa.BurstWait("B07pair", 12, 3);
            // 스트레이트: 1·2·3을 1번 레인에
            S.dice[0].v = 1; S.dice[1].v = 2; S.dice[2].v = 3; foreach (var d in S.dice) d.at = Rules.Tray; G.AfterChange(); yield return Wait(.3f);
            S.dice[0].at = 1; S.dice[1].at = 1; G.AfterChange(); yield return Wait(.3f);
            S.dice[2].at = 1; G.AfterChange(); yield return Qa.BurstWait("B07straight", 12, 3);
            // 트리플 + 방어칸
            S.dice[0].v = S.dice[1].v = S.dice[2].v = 3; foreach (var d in S.dice) d.at = Rules.Tray; G.AfterChange(); yield return Wait(.3f);
            S.dice[0].at = S.dice[1].at = 2; G.AfterChange(); yield return Wait(.3f);
            S.dice[2].at = 2; G.AfterChange(); yield return Qa.BurstWait("B07triple", 12, 3);
            // 풀하우스: 증강 주사위 2개 + 칸당 5개
            S.dice.Add(new Die { v = 2, bonus = true }); S.dice.Add(new Die { v = 2, bonus = true });
            yield return G.dice.RollAll(S, new List<int> { 3, 4 }, false); G.AfterChange(); yield return Qa.ShotWait("B04_bonus"); yield return Wait(.2f);
            S.dice[3].at = 2; G.AfterChange(); yield return Wait(.3f);
            S.dice[4].at = 2; G.AfterChange(); yield return Qa.BurstWait("B07fullhouse", 12, 3);
        }

        static IEnumerator Telegraph()
        {
            for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) S.cols[c][0].cd = 1 + c % 3;
            G.board.Sync(S); G.hud.Sync(S); yield return Qa.BurstWait("B10", 16, 6);
        }

        static IEnumerator Attack()
        {
            G.phase = Phase.Busy; Qa.Burst("B11", 40, 4); yield return G.Resolve(); yield return Wait(.3f);
        }

        // 폴리싱 비트: 새 유물 아이콘 6개 HUD · 파편 점선 미리보기 · 배수 유물 발동(행운의 7·확대경·선봉) · 연속 처치 · 퍼펙트
        static IEnumerator Polish()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" });
            while (S.cols.Count < 3) S.cols.Add(new List<Mon>()); S.hold = null;
            for (int c = 0; c < S.cols.Count; c++) S.cols[c] = c < 3 ? new List<Mon> { Rules.Mk("goblin", 0, S) } : new List<Mon>();
            S.relics.Clear(); S.relics.AddRange(new[] { "lucky7", "mirror", "vanguard", "domino", "firecracker", "fang" });
            S.dice.Add(new Die { v = 1, bonus = true }); S.dice.Add(new Die { v = 1, bonus = true });
            int[] v = { 3, 4, 2, 2, 6 }, at = { 0, 0, 1, 1, 2 };
            for (int i = 0; i < S.dice.Count; i++) { S.dice[i].v = v[i]; S.dice[i].at = at[i]; S.dice[i].locked = false; }
            S.cols[0][0].hp = S.cols[0][0].max = Rules.PowerAt(S, 0).val;   // 0열 퍼펙트 → 1열로 파편 점선
            S.cols[1][0].hp = S.cols[1][0].max = 40;   // 살아남아야 파편을 받는다 S.cols[2][0].hp = S.cols[2][0].max = 5;
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S);
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.5f); yield return Qa.BurstWait("PL_preview", 6, 6);
            G.phase = Phase.Busy; Qa.Burst("PL_attack", 48, 3); yield return G.Resolve(); yield return Wait(.4f);
        }

        // 퍼펙트 콤보 카운터: 4콤보로 쾅 → 끊김 (사용자 2026-12-22 "박스 말고 콤보 카운트처럼")
        static IEnumerator FxCombo()
        {
            if (S == null) yield return Polish();
            G.phase = Phase.Busy; S.pchain = 4; Qa.Burst("FX_combo4", 20, 2); yield return Wait(.9f); yield return Qa.ShotWait("FX_combo4_rest");
            S.pchain = 9; Qa.Burst("FX_combo9", 12, 2); yield return Wait(.7f);
            S.pchain = 0; Qa.Burst("FX_break", 24, 2); yield return Wait(1f);
        }
        // 보스·엘리트 처치 연출: 체력 1로 두고 주사위를 그 열에 놓아 처치
        // 그래픽 스레드 GIF용: 보스층 등장 → 레인마다 6 주사위로 타격 (30fps 연속 프레임)
        static IEnumerator GfxHit()
        {
            G.S = Rules.NewGame(2, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); for (int s = 0; s < 5; s++) Rules.NextStage(G.S);
            G.ShowBattle(true); G.phase = Phase.Busy; G.hud.Sync(S); G.board.Build(S); G.dice.Sync(S);
            Qa.Burst("GFX_intro", 75, 2); yield return G.board.FloorIntro(S); yield return Wait(.3f);
            int k = 0; foreach (var d in S.dice) { d.locked = false; d.v = 6; d.at = (k++ * 2) % S.cols.Count; }
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.3f);
            G.phase = Phase.Busy; Qa.Burst("GFX_hit", 60, 2); yield return G.Resolve(); yield return Wait(.5f);
        }

        // 그래픽 스레드: 적 공격이 플레이어에게 맞는 장면 (1턴: 방어 없이 피격 / 2턴: 방어칸 6·6으로 막음)
        static IEnumerator GfxHurt()
        {
            yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0); yield return Wait(.3f);
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var col in S.cols) foreach (var m in col) { m.cd = 1; m.atk = pass == 0 ? Mathf.Max(m.atk, 12) : 2; }   // 2턴은 방어로 전부 막히게
                foreach (var d in S.dice) { d.locked = false; d.v = 6; d.at = pass == 0 ? Rules.Tray : Rules.Def; }
                S.hp = S.max; G.phase = Phase.Input; G.AfterChange(); yield return Wait(.3f);
                G.phase = Phase.Busy; Qa.Burst(pass == 0 ? "GFX_hurt" : "GFX_block", 45, 2); yield return G.Resolve(); yield return Wait(.4f);
            }
        }

        // 오프닝 연출: 타이틀 풀 인트로(0.05초 간격) → 1층 첫 진입(OpenBeat)
        static IEnumerator GfxOpen()
        {
            Overlays.IntroSeen = false; Qa.Burst("OPEN_title", 80, 3); yield return G.hud.Title();
            BoardView.OpenBeatQa = true; G.S = Rules.NewGame(7, new Loadout { faces = new[] { 4, 4, 3 }, ch = "knight" });
            G.ShowBattle(true); G.phase = Phase.Busy; G.hud.Sync(S); G.board.Build(S); G.dice.Sync(S);
            Qa.Burst("OPEN_floor", 50, 3); yield return G.board.FloorIntro(S); BoardView.OpenBeatQa = false; yield return Wait(.3f);
        }

        // 그래픽 스레드: 엘리트 대화 초상 빛 + 막별 배경 교차 (1→5막, 막마다 1.2초)
        static IEnumerator GfxMood()
        {
            yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0); yield return Wait(.3f);
            Qa.Burst("GFX_elite", 40, 3); yield return G.hud.EliteTalk(Enumerable.Range(0, 30).Where(Rules.EliteFloor).Select(Rules.EliteOf).First());
            Qa.Burst("GFX_mood", 75, 6);
            for (int a = 1; a < 5; a++) { Backdrop.SetAct(a); yield return Wait(1.2f); }
            Backdrop.SetAct(0); yield return Wait(1.4f);
        }

        static IEnumerator FxBossDie(bool elite)
        {
            int st = elite ? Enumerable.Range(0, 30).First(Rules.EliteFloor) : 5;
            yield return NewFloor(2, new[] { 6, 6, 6 }, "knight", st); yield return Wait(.3f);
            int bc = S.bossCol < 0 ? 0 : S.bossCol; var b = S.cols[bc][0]; b.hp = 1; b.max = Mathf.Max(b.max, 1);
            foreach (var d in S.dice) { d.at = Rules.Tray; d.locked = false; } foreach (var d in S.dice) { d.v = 6; d.at = bc; }   // 갑옷·룬이 있어도 넉넉히
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.3f);
            G.phase = Phase.Busy; Qa.Burst(elite ? "FX_elite" : "FX_boss", 50, 3); yield return G.Resolve(); yield return Wait(.5f);
        }

        // 연산식 패널: 기사 + 방패(다 막은 다음 턴) + 따라쟁이 포카드 2222, 작은 고추 1-1 페어 / 주사위 정보
        // 행동 버튼 글자 상태: 공짜 꼬리표 + 주사위 남음 / 체력 3 꼬리표 + 스킬 켜짐
        static IEnumerator BtnStates()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 5, 6, 4 }, ch = "knight" }); S.relics.Add("toss"); foreach (var d in S.dice) { d.at = Rules.Tray; d.locked = false; }
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); G.phase = Phase.Input; G.AfterChange(); yield return Wait(.5f); yield return Qa.ShotWait("BTN_toss");
            S.relics.Add("blood"); S.rerolls = 0; S.charge = 1; S.freeze = true; G.AfterChange(); yield return Wait(.3f); yield return Qa.ShotWait("BTN_blood_freeze");
            G.board.SetFreezeArmed(true); yield return Wait(.2f); yield return Qa.ShotWait("FROST_armed");   // 서리 테두리: 켜짐 → 빙결을 쓴 뒤(적 턴 소모) 꺼짐
            S.freeze = false; G.AfterChange(); yield return Wait(.2f); yield return Qa.ShotWait("FROST_used");
        }
        static IEnumerator Calc()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 5, 6, 4 }, ch = "knight" });
            while (S.cols.Count < 3) S.cols.Add(new List<Mon>()); S.hold = null;
            for (int c = 0; c < S.cols.Count; c++) S.cols[c] = c < 2 ? new List<Mon> { Rules.Mk("goblin", 0, S), Rules.Mk("orc", 0, S) } : new List<Mon>();
            S.relics.Clear(); S.relics.AddRange(new[] { "kshield", "shadow", "smallfry" }); S.guardNow = true;
            S.dice.Clear(); foreach (var (v, at) in new[] { (2, 0), (2, 0), (2, 0), (1, 1), (1, 1) }) S.dice.Add(new Die { v = v, at = at }); S.dice.Add(new Die { v = 2, at = 0, bonus = true, shadow = true });
            S.cols[0][0].hp = 13; S.cols[1][0].hp = 3;
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S);
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.5f);
            Debug.Log("QA chipAt " + G.board.ChipAt(new Vector2(Layout.LaneX(0, S.cols.Count) - .2f, Layout.ProjChipY)) + " " + G.board.ChipAt(new Vector2(Layout.LaneX(1, S.cols.Count) + .4f, Layout.ProjChipY)) + " " + G.board.ChipAt(new Vector2(Layout.LaneX(2, S.cols.Count), Layout.ProjChipY)));
            G.hud.QaPanel(Rules.Breakdown(S, 0)); yield return Wait(.2f); yield return Qa.ShotWait("PL_calc_four");
            G.hud.QaPanel(Rules.Breakdown(S, 1)); yield return Wait(.2f); yield return Qa.ShotWait("PL_calc_pair");
            G.hud.QaPanel(Rules.DieInfo(S, 5)); yield return Wait(.2f); yield return Qa.ShotWait("PL_die_shadow");
            G.hud.QaPanel(Rules.DieInfo(S, 0)); yield return Wait(.2f); yield return Qa.ShotWait("PL_die_base");
            G.hud.QaPanel(null);
        }

        // 새 캐스트 검수: 몬스터 전부를 레인마다 앞·뒤로 세워 찍고, 마지막 판에서 확정 처치 예고(놀람)와 처치(죽음)를 연속 프레임으로
        static IEnumerator Cast()
        {
            var ids = Rules.MON.Keys.ToList(); int n = 0;
            for (int k = 0; k < ids.Count; n++)
            {
                G.S = Rules.NewGame(3, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" });
                foreach (var col in S.cols) col.Clear();
                for (int c = 0; c < S.cols.Count && k < ids.Count; c++) for (int r = 0; r < 2 && k < ids.Count; r++) S.cols[c].Add(Rules.Mk(ids[k++], 0, S));
                Rules.StartTurn(S); G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); G.phase = Phase.Input; G.AfterChange();
                yield return Wait(.8f); yield return Qa.ShotWait($"CAST_lineup_{n}");
            }
            G.S = Rules.NewGame(3, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" });
            foreach (var col in S.cols) col.Clear();
            S.cols[0].Add(Rules.Mk("paladin", 0, S)); S.cols[0].Add(Rules.Mk("goblin", 0, S)); if (S.cols.Count > 1) S.cols[1].Add(Rules.Mk("orc", 0, S));
            Rules.StartTurn(S); G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); G.phase = Phase.Input; G.AfterChange(); yield return Wait(.6f);
            S.cols[0][0].hp = 5; G.board.Build(S);
            for (int i = 0; i < S.dice.Count; i++) { S.dice[i].v = 6; G.Place(i, 0); }
            G.AfterChange(); yield return Wait(.4f); yield return Qa.BurstWait("CAST_shock", 8, 4);
            G.endRequested = true; while (G.phase == Phase.Input) yield return null; yield return Qa.BurstWait("CAST_dead", 24, 3);
        }
        // 흑마법사 봉인: 다시 굴리기 버튼 X자 사슬
        static IEnumerator Seal()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); S.cols[0].Insert(0, Rules.Mk("warlock", 0, S)); Rules.StartTurn(S);
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); G.phase = Phase.Input; G.AfterChange(); yield return Wait(.5f); yield return Qa.ShotWait("SEAL_reroll");
        }
        // 예전 그림 복원 확인 (2026-12-23): 흑마법사·그림자 도적 + 그림자 그림을 빌려 쓰는 매복자는 그대로
        static IEnumerator Swap()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); foreach (var col in S.cols) col.Clear();
            S.cols[0].Add(Rules.Mk("warlock", 0, S)); if (S.cols.Count > 1) S.cols[1].Add(Rules.Mk("shade", 0, S)); if (S.cols.Count > 2) S.cols[2].Add(Rules.Mk("ambusher", 0, S)); Rules.StartTurn(S);
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); G.phase = Phase.Input; G.AfterChange(); yield return Wait(.6f); yield return Qa.ShotWait("SWAP_battle");
        }
        // 자동 플레이어: 입력 단계마다 주사위를 앞줄 적이 있는 레인에 몰아 넣고 턴 종료
        static IEnumerator AutoPlayer()
        {
            for (; ; )
            {
                while (G.phase != Phase.Input) yield return null;
                yield return Wait(.5f);
                int lane = Enumerable.Range(0, S.cols.Count).Where(c => S.cols[c].Count > 0).OrderBy(c => S.cols[c][0].cd).ThenByDescending(c => S.cols[c][0].hp).DefaultIfEmpty(0).First();
                for (int i = 0; i < S.dice.Count; i++) if (!S.dice[i].curse) G.Place(i, i == 2 && S.hp < 25 ? Rules.Def : lane);
                Qa.Shot($"SMOKE_s{S.stage}_t{S.turn}");
                yield return Wait(.3f); G.endRequested = true;
                while (G.phase == Phase.Input) yield return null;
            }
        }

        static IEnumerator Smoke()
        {
            G.S = Rules.NewGame(11, new Loadout { faces = new[] { 6, 6, 6 } });
            G.ShowBattle(true);
            var bot = G.StartCoroutine(AutoPlayer());
            int turns = 0; var floor = G.Floor();
            // 1층 끝까지 (최대 40초)
            float t = 0; bool done = false;
            G.StartCoroutine(Run(floor, () => done = true));
            while (!done && t < 40) { t += Time.deltaTime; turns++; yield return null; }
            G.StopCoroutine(bot); G.phase = Phase.Busy;
            yield return Qa.ShotWait(done ? "SMOKE_end" : "SMOKE_TIMEOUT"); Qa.Dump("SMOKE_renderers");
            Debug.Log($"QA smoke: done={done} hp={S.hp} stage={S.stage} turn={S.turn} kills={S.kills} scrap={S.scrap}");
        }
        static IEnumerator Run(IEnumerator e, System.Action fin) { yield return e; fin(); }

        static IEnumerator Blank()
        {
            G.S = Rules.NewGame(5, new Loadout { faces = new[] { 3, 3, 4 } });
            G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S);
            for (int k = 0; k < 4; k++) { Qa.Burst("B04blank_" + k, 10, 6); yield return G.dice.RollAll(S, All(), k == 0); yield return Wait(.3f); }
        }

        static IEnumerator Storm()
        {
            G.S = Rules.NewGame(3, new Loadout { ch = "storm" });
            G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S);
            yield return G.dice.RollAll(S, All(), true);
            foreach (var d in S.dice) { d.v = 4; d.at = 1; }
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.6f); G.phase = Phase.Busy;
            Qa.Burst("B11storm", 40, 4); yield return G.Resolve(); yield return Wait(.3f);
        }

        // 관통: 오른쪽 열 박쥐·고블린·박쥐, 6 트리플 → 남는 피해가 뒤 박쥐로 (사용자 2026-12-19 불꽃 위치 버그)
        static IEnumerator Pierce()
        {
            G.S = Rules.NewGame(7, new Loadout { faces = new[] { 6, 6, 6 }, ch = "knight" }); S.hold = null;
            for (int c = 0; c < S.cols.Count; c++) S.cols[c] = c == 2 ? new List<Mon> { Rules.Mk("bat", 0, S), Rules.Mk("goblin", 0, S), Rules.Mk("bat", 0, S) } : c == 0 ? new List<Mon> { Rules.Mk("slime", 0, S) } : new List<Mon>();
            G.ShowBattle(true); G.board.Build(S); G.hud.Sync(S); G.dice.Sync(S); yield return G.dice.RollAll(S, All(), true);
            foreach (var d in S.dice) { d.v = 6; d.at = 2; }
            G.phase = Phase.Input; G.AfterChange(); yield return Wait(.6f); G.phase = Phase.Busy;
            Qa.Burst("PIERCE", 40, 2); yield return G.Resolve(); yield return Wait(.3f);
        }

        static IEnumerator Boss() { yield return NewFloor(2, new[] { 6, 6, 6 }, "knight", 5); yield return Wait(.5f); yield return Qa.ShotWait("B02boss_end"); }

        static IEnumerator Relic()
        {
            string pick = null; Qa.Burst("RELIC", 10, 8);
            yield return G.hud.PickRelic(Rules.Offer(S), true, id => pick = id);
            Debug.Log("QA relic pick " + pick);
        }

        // 황금마차 영수증: 3층을 깬 셈으로 쇠조각을 쌓고 연출만 (상점은 열지 않는다)
        static IEnumerator Receipt()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);   // -qaonly로 혼자 돌 때
            S.stage = 2; S.paidStage = -1; S.scrapKill += 11; S.scrap += 11; S.perfects += 3; S.scrapPerfect += 5; S.scrap += 5; Rules.PayFloor(S); G.hud.Sync(S);
            Qa.Burst("RECEIPT", 12, 15); yield return G.hud.Receipt(S);
        }

        // 황금마차: 마차가 들어오고 첫 물건 설명창이 열린 채로 (QA가 자동으로 하나 사고 떠난다)
        static IEnumerator Wagon()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            S.shop = null; S.stage = 2; S.scrap = 60; Meta.SetTip("tip_shop"); Overlays.QaTip = 0; G.hud.Sync(S);
            Qa.Burst("WAGON", 30, 12); yield return G.hud.Shop(S); Overlays.QaTip = -1;
        }

        // 무한 탑: 눈먼 왕 뒤 선택 카드 → 무한 23층(보스 메아리) 등장 → 무한 탑 결과 화면
        static IEnumerator Endless()
        {
            yield return NewFloor(3, new[] { 6, 6, 6 }, "knight", 17);
            Qa.Burst("END_pick", 10, 8); bool go = false; yield return G.AskEndless(b => go = b); Debug.Log("QA endless pick " + go);
            yield return NewFloor(3, new[] { 6, 6, 6 }, "knight", 23); S.endless = true; yield return Wait(.5f); yield return Qa.ShotWait("END_floor");
            S.hp = 0; G.board.Sync(S); G.hud.Sync(S); Qa.Burst("END_over", 14, 10); yield return G.hud.GameOver(S, true);
        }

        static IEnumerator Over()
        {
            S.hp = 0; S.scrap = 23; G.board.Sync(S); G.hud.Sync(S);
            Qa.Burst("B19", 14, 10); yield return G.hud.GameOver(S, false);
        }

        // 실제 흐름: 새 저장 → 타이틀 → 튜토리얼 런 → 정산 → 대장간(첫 방문 안내) → 출정 → 두 번째 전투 첫 턴.
        // 입력은 Game/Hub의 공개 입력 함수만 쓴다 (튜토리얼 가드를 그대로 통과해야 함)
        static IEnumerator Flow()
        {
            Meta.ResetForQa();
            G.hud.ClearLog(); G.S = null;
            if (System.Environment.GetEnvironmentVariable("DK_QASKIP") != null) G.StartCoroutine(ClickAt(1.2f));   // 인트로 건너뛰기 경로
            var flow = G.StartCoroutine(G.Flow());
            float t0 = Time.time; string last = ""; int battles = 0; bool inHub = false, sawHubIntro = false; float stuck = 0; string stuckSig = "";
            void Mile(string m) { if (m == last) return; last = m; Debug.Log($"QA flow {Time.time - t0:0.0}s: {m}"); }
            float nextDiag = 0;
            while (Time.time - t0 < 240)
            {
                if (Time.time - t0 >= nextDiag) { nextDiag += 8; Debug.Log($"QA flow diag {Time.time - t0:0}s phase={G.phase} S={(G.S == null ? "null" : G.S.stage + "/" + G.S.turn)} hub={G.hub.gameObject.activeInHierarchy} modal={G.hud.Modal} tutDone={Tutorial.Done}"); Qa.Shot($"FLOW_diag_{Time.time - t0:000}"); }
                bool hubLive = G.hub && G.hub.gameObject.activeInHierarchy;
                if (hubLive && !inHub) { inHub = true; Mile("hub"); yield return Wait(2.5f); yield return Qa.ShotWait("FLOW_hub_" + battles); }
                if (!hubLive && inHub) { inHub = false; }
                if (hubLive)
                {
                    if (Tutorial.HubPending) sawHubIntro = true;
                    if (!G.hub.Busy)
                    {
                        Qa.ClickFrame = Time.frameCount + 1; yield return Wait(.5f);
                        // 첫 방문 안내가 막는 순서: 주사위 → 4의 눈 → 새기기 → 출정
                        G.hub.ClickDie(0); yield return Wait(.4f); G.hub.ClickFace(4); yield return Wait(.4f);
                        yield return G.hub.ActAndWait(); yield return Wait(.6f); G.hub.PressDepart(); yield return Wait(1f);
                    }
                    yield return null; continue;
                }
                if (G.phase == Phase.Input && G.S != null)
                {
                    if (G.S.turn == 1 && G.S.stage == 0 && last != "battle" + battles + "_t1") { if (!Tutorial.Done) Mile("tutorial turn1"); else { battles++; Mile("battle" + battles + "_t1"); yield return Qa.ShotWait("FLOW_battle" + battles); if (sawHubIntro) break; } }
                    // 튜토리얼이 끝난 런은 1층을 넘기면 바로 지게 해서 정산 → 대장간으로 (QA 시간 단축)
                    if (Tutorial.Done && G.S.stage >= 1 && G.S.hp > 0) { Mile("force defeat at stage " + G.S.stage); G.S.hp = 0; }
                    string sig = $"{G.S.stage}/{G.S.turn}/{string.Join(",", G.S.dice.Select(d => d.v + "@" + d.at + (d.locked ? "L" : "")))}";
                    stuck = sig == stuckSig ? stuck + Time.deltaTime : 0; stuckSig = sig;
                    yield return Wait(.35f);
                    // 1) 3인 주사위 고정 (튜토리얼 3턴용; 잘못된 고정은 튜토리얼이 되돌린다)
                    if (G.tut.AllowReroll() && G.S.rerolls > 0 && G.S.dice.Any(d => d.at == Rules.Tray && d.v != 3 && !d.curse) && !Tutorial.Done)
                    {
                        foreach (var i in Enumerable.Range(0, G.S.dice.Count)) if (G.S.dice[i].at == Rules.Tray && G.S.dice[i].v == 3 && !G.S.dice[i].locked) G.ToggleLock(i);
                        yield return Wait(.3f); G.Reroll(); yield return Wait(1.6f); continue;
                    }
                    // 2) 놓을 수 있는 곳에 놓기 (튜토리얼이 허락하는 칸만 받아들여진다)
                    var targets = Enumerable.Range(0, G.S.cols.Count).Where(c => G.S.cols[c].Count > 0).OrderBy(c => G.S.cols[c][0].cd).ToList(); targets.Add(Rules.Def);
                    for (int i = 0; i < G.S.dice.Count; i++)
                        if (G.S.dice[i].at == Rules.Tray && !G.S.dice[i].curse)
                            foreach (var at in targets) { G.Place(i, at); if (G.S.dice[i].at == at) break; }
                    yield return Wait(.3f);
                    G.RequestEnd();
                    if (stuck > 12) { Mile("STUCK " + sig); yield return Qa.ShotWait("FLOW_STUCK"); break; }
                    yield return Wait(.3f);
                }
                else yield return null;
            }
            Mile($"end: battles={battles} hubIntro={sawHubIntro} tutDone={Tutorial.Done} scrap={Meta.D.scrap} faces={string.Join("", Meta.D.faces)}");
            G.StopCoroutine(flow);
        }

        // 승천: 첫 클리어 뒤 허브 열림 연출 → 단계 고르기 → 녹슨 탑 1층
        static IEnumerator Ascend()
        {
            var hub = G.hub; G.ShowBattle(false); hub.gameObject.SetActive(true);
            Meta.D.emberOpen = true; MetaRules.Rec(Meta.D, Meta.D.selectedChar, true).unlocked = 6; Meta.SetFlag("ascendSeen", false);
            bool go = false; Qa.Burst("ASC_intro", 40, 4); G.StartCoroutine(hub.Run(d => go = d));
            while (!Meta.Flag("ascendSeen")) yield return null; yield return Wait(.6f); yield return Qa.ShotWait("ASC_panel0");
            hub.StepAscend(1); hub.StepAscend(1); yield return Wait(.5f); yield return Qa.ShotWait("ASC_panel2");
            hub.StepAscend(1); hub.StepAscend(1); hub.StepAscend(1); hub.StepAscend(1); yield return Wait(.5f); yield return Qa.ShotWait("ASC_panel_max");
            hub.ClickChar(System.Array.IndexOf(Rules.CharOrder, "mystic")); yield return Wait(.6f); yield return Qa.ShotWait("ASC_switch");   // 환술사는 1단계만 열림
            hub.ClickChar(0); yield return Wait(.4f);
            hub.PressDepart(); while (!go) yield return null; hub.Show(false); hub.gameObject.SetActive(false);
            var lo = Rules.RunLoadout(Meta.D.selectedChar); lo.ember = Meta.RunEmber; lo.rust = MetaRules.AutoRust(lo.ember); Debug.Log("QA ascend ember " + lo.ember);
            G.S = Rules.NewGame(5, lo); Theme.SetRusted(S.ember > 0); G.ShowBattle(true); G.phase = Phase.Busy; G.hud.Sync(S); G.board.Build(S); G.dice.Sync(S);
            yield return G.board.FloorIntro(S); yield return G.dice.RollAll(S, All(), true); G.AfterChange(); yield return Wait(.5f); yield return Qa.ShotWait("ASC_floor");
            Theme.SetRusted(false); Meta.SetEmber(0); Meta.D.emberOpen = false; Meta.D.ember.Clear(); Meta.SetFlag("ascendSeen", false);   // 뒤 비트(HUB·FLOW)에 새지 않게
        }

        // 도감 미발견 "?": 절반만 만난 상태로 첫 줄(만남) → 첫 줄을 안 만난 것으로 바꿔 다시
        // 화면 하나를 열고 한 장 (닫지 않는다: -qaonly에 이 비트 하나만)
        static IEnumerator RelicHover()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            var offer = Rules.RELICS.OrderByDescending(r => Ui.Desc(r.desc).Length).Take(2).Concat(Rules.UNIQUE.Take(1)).ToList();
            Hud.AutoClick = -1; Ui.QaMouse = new Vector2(99, 99); G.StartCoroutine(G.hud.GetComponent<Overlays>().PickRelic(offer, true, _ => { }));
            yield return Wait(2.5f); yield return Qa.ShotWait("RH_before");
            Ui.QaMouse = new Vector2(-1.5f * Layout.RewardPitch, .01f); yield return Qa.BurstWait("RH_anim", 16, 1); yield return Wait(.3f); yield return Qa.ShotWait("RH_after");
            Ui.QaMouse = new Vector2(.5f * Layout.RewardPitch, .01f); yield return Wait(.5f); yield return Qa.ShotWait("RH_after_uq");
            Ui.QaMouse = null; Hud.AutoClick = 1.2f;
        }
        static IEnumerator UiShot(string name, int[] faces, System.Func<Overlays, IEnumerator> open)
        {
            if (S == null) yield return NewFloor(7, faces, "knight", 0);
            G.StartCoroutine(open(G.hud.GetComponent<Overlays>())); yield return Wait(2.5f); yield return Qa.ShotWait(name);
        }

        static IEnumerator BreakFlow()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            Overlays.QaBreakRoll = 3; bool done = false; Qa.Burst("BREAK_flow", 140, 2); G.StartCoroutine(Run(G.hud.GetComponent<Overlays>().QaFloorBreak(S), () => done = true));
            float t = 0; while (!done && t < 12) { t += Time.deltaTime; yield return null; } Overlays.QaBreakRoll = -1; yield return Wait(.5f);
        }
        static IEnumerator ChestShot(string id, System.Func<ChestRoll, bool> want, int scrap = -1)
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            if (scrap >= 0) { S.scrap = scrap; S.hp = Mathf.Max(S.hp, 12); G.hud.Sync(S); }
            int keep = S.oseed; for (int k = 0; k < 20000; k++) { S.oseed = keep + k * 7919; int o = S.oseed; bool ok = want(Rules.BreakChestRoll(S)); S.oseed = o; if (ok) break; }
            bool done = false; Qa.Burst(id, 150, 3); G.StartCoroutine(Run(G.hud.GetComponent<Overlays>().QaChest(S), () => done = true));
            float t = 0; while (!done && t < 9) { t += Time.deltaTime; if (t > 1f && t - Time.deltaTime <= 1f) yield return Qa.ShotWait(id + "_closed"); if (Overlays.QaMimicAsk) { Overlays.QaMimicAsk = false; yield return Qa.ShotWait(id + "_choice"); } yield return null; }
            yield return Qa.ShotWait(id + "_end"); yield return Wait(.5f);
        }
        static IEnumerator BreakRerollShot()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            Overlays.QaBreakRoll = 1; Overlays.QaBreakReroll = 3; Overlays.QaBreakLit = false; Overlays.QaBreakAsk = false; G.StartCoroutine(G.hud.GetComponent<Overlays>().QaBreak(S));
            while (!Overlays.QaBreakAsk) yield return null; yield return Wait(.5f); yield return Qa.ShotWait("UI_break_choice");
            while (Overlays.QaBreakAsk || !Overlays.QaBreakLit) yield return null; yield return Wait(.3f); yield return Qa.ShotWait("UI_break_reroll"); yield return Wait(3f); Overlays.QaBreakRoll = Overlays.QaBreakReroll = -1;
        }
        static IEnumerator BreakTwoShot()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            Overlays.QaBreakRoll = 1; Overlays.QaBreakRoll2 = 3; Overlays.QaBreakPick = 3; Overlays.QaBreakAsk = false; G.StartCoroutine(G.hud.GetComponent<Overlays>().QaBreak(S));
            while (!Overlays.QaBreakAsk) yield return null; yield return Wait(.6f); yield return Qa.ShotWait("UI_break_two"); yield return Wait(3f); Overlays.QaBreakRoll = Overlays.QaBreakRoll2 = Overlays.QaBreakPick = -1;
        }
        static IEnumerator BreakShot()
        {
            if (S == null) yield return NewFloor(7, new[] { 4, 4, 3 }, "knight", 0);
            Overlays.QaBreakRoll = 3; Overlays.QaBreakLit = false; Qa.Burst("ROLL", 110, 3); G.StartCoroutine(G.hud.GetComponent<Overlays>().QaBreak(S)); while (!Overlays.QaBreakLit) yield return null; yield return Wait(.3f); yield return Qa.ShotWait("UI_break"); yield return Wait(3f); Overlays.QaBreakRoll = -1;
        }

        // ESC 메뉴 한 장 (닫지 않는다: -qaonly 맨 끝에 둘 것)
        static IEnumerator PauseShot()
        {
            var ov = G.hud.GetComponent<Overlays>(); G.StartCoroutine(ov.Pause(_ => { })); yield return Wait(.6f); yield return Qa.ShotWait("PAUSE_menu");
        }

        static IEnumerator Codex()
        {
            G.ShowBattle(false); var ov = G.hud.GetComponent<Overlays>(); var ids = new List<string>(Rules.MON.Keys);
            for (int pass = 0; pass < 2; pass++)
            {
                Meta.ResetForQa(); for (int i = pass; i < ids.Count; i += 2) Meta.MarkSeen(ids[i]);   // pass 0: 첫 몬스터 만남, pass 1: 첫 몬스터 못 만남
                bool done = false; G.StartCoroutine(Run(ov.Codex(), () => done = true)); yield return Wait(.6f); yield return Qa.ShotWait("CODEX_unseen_" + (pass + 1));
                while (!done) yield return null;
            }
            Meta.ResetForQa(); G.ShowBattle(true);
        }

        static IEnumerator HubBust()
        {
            var hub = G.hub; G.ShowBattle(false); hub.gameObject.SetActive(true); bool go = false; G.StartCoroutine(hub.Run(d => go = d)); yield return Wait(1.5f);
            var had = new List<string>(Meta.D.chars); foreach (var id in Rules.CharOrder) if (!Meta.Owns(id)) Meta.D.chars.Add(id);
            for (int c = 0; c < Rules.CharOrder.Length; c++)
            {
                string id = Rules.CharOrder[c]; hub.ClickChar(c); yield return Wait(1.2f); yield return Qa.ShotWait("HUBB_" + id);
            }
            Meta.D.chars.Clear(); Meta.D.chars.AddRange(had); string lk = System.Array.Find(Rules.CharOrder, i => !Meta.Owns(i));
            if (lk != null) { hub.ClickChar(System.Array.IndexOf(Rules.CharOrder, lk)); yield return Wait(.8f); yield return Qa.ShotWait("HUBB_locked_" + lk); }
            hub.Show(false); hub.gameObject.SetActive(false); G.ShowBattle(true);
        }

        static IEnumerator HubTour()
        {
            var hub = G.hub; G.ShowBattle(false); hub.gameObject.SetActive(true);
            Qa.Burst("B21", 14, 6); Meta.AddScrap(36); yield return hub.Settle(36);   // 실제 흐름처럼 먼저 더하고 연출 yield return Wait(.4f);
            hub.ClickDie(0); yield return Qa.BurstWait("B22", 8, 4);
            hub.ClickFace(4); Qa.Burst("B23", 20, 5); yield return hub.ActAndWait(); yield return Wait(.4f);
            hub.ClickFace(5); yield return Wait(.5f); yield return Qa.ShotWait("B23_order_bubble");
            Meta.AddScrap(300);
            hub.ClickRow(0); yield return hub.ActAndWait();          // 벼림 도면
            hub.ClickFace(1); hub.ClickRow(0); Qa.Burst("B24", 16, 5); yield return hub.ActAndWait(); yield return Wait(.3f);
            hub.ClickChar(3); yield return hub.ActAndWait(); yield return Qa.BurstWait("B25", 10, 5);
            hub.PressDepart(); yield return Qa.BurstWait("B26", 16, 5);
            hub.Show(false); hub.gameObject.SetActive(false); G.ShowBattle(true);
        }
    }
}
