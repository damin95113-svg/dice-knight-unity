using System.Linq;
using UnityEngine;

namespace DiceKnight
{
    // 디버그 키 (사용자 2026-12-20): P 유물 고르기 창 · I 주사위 6면 모두 해금 · U 리롤 가득 · O 층 스킵 · Y 다음 막. 오른쪽 빈칸에 워터마크로 키 목록. F5~F8과 같은 조건(입력 단계)에서만
    public class DebugKeys : MonoBehaviour
    {
        public static bool Open;
        Game g; string q = ""; Vector2 scroll; Font font;

        // Game.Update에서 Esc 앞에 부른다 (F5~F8도 여기). true면 창이 열려 있으니 나머지 입력을 막는다
        public static bool Tick(Game g)
        {
            var k = g.GetComponent<DebugKeys>(); if (!k) k = g.gameObject.AddComponent<DebugKeys>(); k.g = g;
            if (Open)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || (Input.GetKeyDown(KeyCode.P) && GUIUtility.keyboardControl == 0)) Open = false;   // 검색칸에 p를 칠 땐 닫지 않는다
                g.dice.InputEnabled = false; return true;   // 창 뒤 주사위 클릭 막기
            }
            var S = g.S;
            if (Input.GetKeyDown(KeyCode.P)) { Open = true; g.dice.InputEnabled = false; return true; }
            if (Input.GetKeyDown(KeyCode.I)) { Rules.SyncFaces(S); S.faceStart = 6; for (int i = 0; i < S.faces.Length; i++) S.faces[i] = 6; g.hud.Sync(S); g.board.Sync(S); g.hud.Log("[디버그] 주사위 6면 모두 해금"); }
            if (Input.GetKeyDown(KeyCode.U)) { S.rerolls = Rules.MaxRerolls(S); g.hud.Sync(S); g.hud.Log("[디버그] 리롤 가득 (" + S.rerolls + ")"); }
            // F5 방 클리어 · F6 런 쇠조각 +100 · F7 체력 가득 · F8 스킬 충전 가득 (사용자 2026-12-17, Game.cs에서 옮김)
            bool f5 = Input.GetKeyDown(KeyCode.F5), o = Input.GetKeyDown(KeyCode.O);
            if (f5 || o) { g.DebugClear(); if (o) g.hud.Log("[디버그] 층 스킵"); return true; }
            if (Input.GetKeyDown(KeyCode.Y))   // 다음 막: 남은 층을 자동으로 넘기며 층 사이 선택을 고른 뒤 보스층 클리어 → 보통 막 끝 흐름(상자·회복·뼈 주사위·막 페이드)
            {
                int act = Rules.Act(S.stage);
                if (Rules.Endless(S.stage) || (act + 1) * 6 >= Rules.STAGES.Length) { g.hud.Log("[디버그] 마지막 막이라 막 이동 없음 (O로 층 스킵)"); return true; }
                foreach (var line in Rules.AutoToBoss(S)) g.hud.Log("[디버그 Y] " + line);   /* 남은 층을 깬 것으로 치고 상자·쉼터를 최선 규칙으로 골라 보스층까지 (Core/AutoAct.cs, 사용자 2026-12-27) */
                g.DebugClear(); g.hud.Log("[디버그] 다음 막으로"); return true;
            }
            if (Input.GetKeyDown(KeyCode.F6)) { S.scrap += 100; g.hud.Sync(S); g.hud.Log("[디버그] 쇠조각 +100 (이번 런 " + S.scrap + ")"); }   // 런 지갑 (상점용)
            if (Input.GetKeyDown(KeyCode.F7)) { S.hp = S.max; g.hud.Sync(S); g.hud.Log("[디버그] 체력 가득"); }
            if (Input.GetKeyDown(KeyCode.F8)) { S.charge = Rules.ChargeCap(S); g.hud.Sync(S); g.hud.Log("[디버그] 스킬 충전 가득"); }   // F5와 같은 경로: 보드를 비우고 턴을 끝내 보통 층 클리어(보상·상점) 흐름으로
            return false;
        }

        const string Mark = "디버그\nF5 방 클리어\nF6 쇠조각 +100\nF7 체력 가득\nF8 스킬 충전\nP 유물 고르기\nI 주사위 6면\nU 리롤 가득\nO 층 스킵\nY 다음 막";
        GUIStyle markSt;
        // 워터마크: 보드와 오른쪽 유물 칸 사이 빈자리에 흐리게. Label은 클릭을 먹지 않는다
        void DrawMark()
        {
            if (g.phase != Phase.Input || g.hud.Modal || g.tut.BlocksKeys || !g.board.gameObject.activeSelf) return;
            if (markSt == null) markSt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, wordWrap = false };
            markSt.fontSize = Mathf.RoundToInt(Screen.height / 48f); markSt.normal.textColor = new Color(1, 1, 1, .22f);
            GUI.Label(new Rect(Screen.width * .64f, Screen.height * .12f, Screen.width * .28f, Screen.height * .32f), Mark, markSt);
        }

        void OnGUI()
        {
            if (g == null || g.S == null) return;
            if (!font) font = Resources.Load<Font>("Fonts/NotoSansKR-Regular");
            if (font) GUI.skin.font = font;
            if (!Open) { DrawMark(); return; }
            var S = g.S;
            GUILayout.BeginArea(new Rect(20, 20, 460, Screen.height - 40), GUI.skin.box);
            GUILayout.Label("[디버그] 유물 (클릭: 추가 / 가진 것 클릭: 제거) · 보유 " + S.relics.Count + " · Esc/P 닫기");
            q = GUILayout.TextField(q);
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var r in Rules.RELICS.Concat(Rules.UNIQUE))
            {
                if (q.Length > 0 && !(r.name.Contains(q) || r.id.Contains(q) || (r.tag ?? "").Contains(q) || r.desc.Contains(q))) continue;
                bool has = Rules.Has(S, r.id);
                if (GUILayout.Button((has ? "● " : "○ ") + r.name + "  [" + r.tag + "] " + r.desc, GUILayout.ExpandWidth(true)))
                {
                    // shortcut: 제거는 목록에서만 뺀다 (성배의 최대 체력 +15는 되돌리지 않음)
                    if (has) S.relics.Remove(r.id); else Rules.PickRelic(S, r.id);   // 획득은 게임과 같은 경로
                    g.hud.Sync(S); g.board.Sync(S); g.hud.Log("[디버그] 유물 " + (has ? "제거 " : "추가 ") + r.name);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
