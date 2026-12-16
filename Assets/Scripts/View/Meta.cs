// 메타 진행 저장 (design/gdd/meta-progression.md). PlayerPrefs JSON 하나. 허브(Hub.cs)와 Game이 쓴다.
// 면 번호는 모두 1~6(눈). 주사위 번호는 0~2.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    [Serializable] public class MarkSave { public string type = ""; public int lv; }

    [Serializable]
    public class MetaData
    {
        public int scrap;
        public int[] faces = { 3, 3, 3 };                       // 주사위별 해금 면 수 3..6
        public MarkSave[] marks = NewMarks();                   // 평탄화 [die*6 + face-1]
        public List<string> blueprints = new List<string> { "forge" };
        public List<string> chars = new List<string> { "knight" };
        public string selectedChar = "knight";
        public int best, wins, runs, lastResult;                // lastResult 0 없음 / 1 패배 / 2 승리
        public List<string> tips = new List<string>();
        public bool tutDone;
        public static MarkSave[] NewMarks() { var m = new MarkSave[18]; for (int i = 0; i < 18; i++) m[i] = new MarkSave(); return m; }
    }

    public static class Meta
    {
        public static bool QaKey;                               // Qa가 true로 두면 키 "dk_meta_qa" (실제 저장과 분리)
        static string Key => QaKey ? "dk_meta_qa" : "dk_meta";
        static MetaData d;
        public static readonly string[] MarkTypes = { "forge", "shield", "key" };

        public static MetaData D { get { if (d == null) Load(); return d; } }

        public static void Load()
        {
            d = null;
            try { var s = PlayerPrefs.GetString(Key, ""); if (!string.IsNullOrEmpty(s)) d = JsonUtility.FromJson<MetaData>(s); } catch (Exception) { d = null; }
            if (d == null) d = new MetaData();
            // 손상/구버전 방어
            if (d.faces == null || d.faces.Length != 3) d.faces = new[] { 3, 3, 3 };
            for (int i = 0; i < 3; i++) d.faces[i] = Mathf.Clamp(d.faces[i], 3, 6);
            if (d.marks == null || d.marks.Length != 18) d.marks = MetaData.NewMarks();
            for (int i = 0; i < 18; i++) if (d.marks[i] == null) d.marks[i] = new MarkSave();
            if (d.blueprints == null) d.blueprints = new List<string>(); if (!d.blueprints.Contains("forge")) d.blueprints.Add("forge");
            if (d.chars == null) d.chars = new List<string>(); foreach (var c in Rules.CharOrder) if (Rules.CHARS[c].cost == 0 && !d.chars.Contains(c)) d.chars.Add(c);   // 기본 캐릭터는 처음부터
            if (d.tips == null) d.tips = new List<string>();
            if (!d.chars.Contains(d.selectedChar)) d.selectedChar = "knight";
            d.scrap = Mathf.Max(0, d.scrap);
        }
        public static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(D)); PlayerPrefs.Save(); }
        // QA/테스트: 저장을 지우고 새 데이터로 (QaKey일 때만 실제 키를 지운다 → 진짜 저장은 건드리지 않음)
        public static void ResetForQa() { if (QaKey) PlayerPrefs.DeleteKey(Key); d = new MetaData(); }

        // ── 조회 ──
        public static int Faces(int die) => D.faces[die];
        public static MarkSave MarkAt(int die, int face) => D.marks[die * 6 + face - 1];
        public static bool HasMark(int die, int face) { var m = MarkAt(die, face); return m.lv > 0 && !string.IsNullOrEmpty(m.type); }
        public static bool HasBlueprint(string type) => D.blueprints.Contains(type);
        public static bool Owns(string ch) => D.chars.Contains(ch);
        public static int MarkCount(int die) { int n = 0; for (int f = 1; f <= 6; f++) if (HasMark(die, f)) n++; return n; }
        public static bool Tip(string id) => D.tips.Contains(id);
        public static void SetTip(string id) { if (!D.tips.Contains(id)) { D.tips.Add(id); Save(); } }

        public static Loadout ToLoadout()
        {
            var lo = new Loadout { faces = (int[])D.faces.Clone(), ch = D.selectedChar, marks = new global::DiceKnight.Mark[3][] };
            for (int i = 0; i < 3; i++)
            {
                lo.marks[i] = new global::DiceKnight.Mark[6];
                for (int f = 1; f <= 6; f++) if (HasMark(i, f) && f <= D.faces[i]) { var m = MarkAt(i, f); lo.marks[i][f - 1] = new global::DiceKnight.Mark { type = m.type, lv = m.lv }; }
            }
            return lo;
        }

        // ── 쇠조각·기록 ──
        public static void AddScrap(int n) { D.scrap = Mathf.Max(0, D.scrap + n); Save(); }
        public static void RecordRun(int floorReached, bool win)
        {
            D.best = Mathf.Max(D.best, floorReached); if (win) D.wins++; D.runs++; D.lastResult = win ? 2 : 1; Save();
        }

        // ── 구매 (모두 검증 후 bool) ──
        public static int NextFace(int die) => D.faces[die] + 1;                       // 7이면 더 없음
        public static int CarveCost(int die) => NextFace(die) <= 6 ? Rules.FaceCost[NextFace(die)] : -1;
        public static bool CanCarve(int die) => die >= 0 && die < 3 && NextFace(die) <= 6 && D.scrap >= CarveCost(die);
        public static bool Carve(int die) { if (!CanCarve(die)) return false; D.scrap -= CarveCost(die); D.faces[die]++; Save(); return true; }

        // 각인 비용: 새 25 / Lv2 강화 50 / 덮어쓰기 25. 불가능하면 -1 (이유는 MarkBlock)
        public static int MarkCostFor(int die, int face, string type) => MarkBlock(die, face, type) == null ? (IsUpgrade(die, face, type) ? Rules.MarkUpCost : Rules.MarkCost) : -1;
        public static bool IsUpgrade(int die, int face, string type) { var m = MarkAt(die, face); return m.lv == 1 && m.type == type; }
        // null이면 가능(쇠조각 제외). 아니면 허브 말풍선용 이유.
        public static string MarkBlock(int die, int face, string type)
        {
            if (die < 0 || die > 2 || face < 1 || face > 6) return "?";
            if (face > D.faces[die]) return "먼저 눈을 새겨야지.";
            if (!HasBlueprint(type)) return "도면이 있어야 해.";
            var m = MarkAt(die, face);
            if (m.lv >= 2 && m.type == type) return "더는 못 벼려. 이게 끝이야.";
            if (!HasMark(die, face) && MarkCount(die) >= Rules.MaxMarksPerDie) return "한 주사위에 둘까지야.";
            return null;
        }
        public static bool CanMark(int die, int face, string type) { int c = MarkCostFor(die, face, type); return c >= 0 && D.scrap >= c; }
        public static bool Mark(int die, int face, string type)
        {
            if (!CanMark(die, face, type)) return false;
            bool up = IsUpgrade(die, face, type); D.scrap -= up ? Rules.MarkUpCost : Rules.MarkCost;
            var m = MarkAt(die, face); m.type = type; m.lv = up ? 2 : 1; Save(); return true;
        }

        public static bool CanUnlockBlueprint(string type) => Array.IndexOf(MarkTypes, type) >= 0 && !HasBlueprint(type) && D.scrap >= Rules.BlueprintCost;
        public static bool UnlockBlueprint(string type) { if (!CanUnlockBlueprint(type)) return false; D.scrap -= Rules.BlueprintCost; D.blueprints.Add(type); Save(); return true; }

        public static bool CanRecruit(string ch) => Rules.CHARS.ContainsKey(ch) && !Owns(ch) && D.scrap >= Rules.CHARS[ch].cost;
        public static bool Recruit(string ch) { if (!CanRecruit(ch)) return false; D.scrap -= Rules.CHARS[ch].cost; D.chars.Add(ch); D.selectedChar = ch; Save(); return true; }
        public static bool Select(string ch) { if (!Owns(ch)) return false; D.selectedChar = ch; Save(); return true; }

        // 지금 살 수 있는 가장 싼 것 (허브 맥동 판정용). 없으면 int.MaxValue
        public static int CheapestOption()
        {
            int best = int.MaxValue;
            for (int i = 0; i < 3; i++) if (NextFace(i) <= 6) best = Mathf.Min(best, CarveCost(i));
            foreach (var t in MarkTypes) if (!HasBlueprint(t)) best = Mathf.Min(best, Rules.BlueprintCost);
            foreach (var c in Rules.CharOrder) if (!Owns(c)) best = Mathf.Min(best, Rules.CHARS[c].cost);
            return best;
        }
    }
}
