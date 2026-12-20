// 메타 진행 저장 (design/gdd/meta-progression.md). 규칙은 Core/MetaRules.cs, 여기는 PlayerPrefs 저장·백업과 얇은 호출만.
// 저장: PlayerPrefs[Prefix+"dk_meta"] = MetaData JSON 하나 (+ "_bak" 직전 정상 저장, "_corrupt" 읽지 못한 원본).
// 튜토리얼·팁 플래그도 MetaData.flags 하나에 있다 (v1의 개별 PlayerPrefs 키는 첫 로드 때 옮긴다).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceKnight
{
    public static class Meta
    {
        // Qa/테스트가 "qa_" 등으로 바꾸면 모든 진행 저장이 실제 저장과 분리된다 (설정 dk_mute는 진행이 아니라 그대로)
        public static string Prefix = "";
        static string Key => Prefix + "dk_meta";
        static string BakKey => Key + "_bak";
        static string BadKey => Key + "_corrupt";
        static MetaData d;
        public static readonly string[] MarkTypes = MetaRules.MarkTypes;
        public static string LoadNote { get; private set; }     // 마지막 로드가 백업에서 복구했거나 새로 시작했으면 이유 (로그·테스트용)

        public static MetaData D { get { if (d == null) Load(); return d; } }

        public static MetaData Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            try { return JsonUtility.FromJson<MetaData>(s); } catch (Exception) { return null; }
        }

        public static void Load()
        {
            LoadNote = null;
            string main = PlayerPrefs.GetString(Key, ""), bak = PlayerPrefs.GetString(BakKey, "");
            var m = Parse(main);
            if (m == null && !string.IsNullOrEmpty(main))
            {
                // 읽지 못한 원본은 지우지 않고 옮겨 둔다 → 다음 Save가 덮어써도 남는다
                PlayerPrefs.SetString(BadKey, main);
                m = Parse(bak);
                LoadNote = m != null ? "save unreadable, restored from backup" : "save and backup unreadable, starting new";
                Debug.LogWarning("Meta: " + LoadNote);
            }
            bool legacy = m == null || m.ver < 2, old = m == null || m.ver < MetaRules.Ver;
            d = MetaRules.Migrate(m);
            if (legacy) ImportLegacyFlags(d);
            if (old || LoadNote != null) Save();
        }

        public static void Save()
        {
            string cur = PlayerPrefs.GetString(Key, "");
            if (Parse(cur) != null) PlayerPrefs.SetString(BakKey, cur);   // 정상으로 읽히는 것만 백업 (깨진 것으로 백업을 덮지 않는다)
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }

        // QA/테스트: 이 Prefix의 진행 저장을 지우고 새 데이터로. Prefix가 비어 있으면(실제 저장) 지우지 않는다.
        public static void ResetForQa()
        {
            if (!string.IsNullOrEmpty(Prefix)) { PlayerPrefs.DeleteKey(Key); PlayerPrefs.DeleteKey(BakKey); PlayerPrefs.DeleteKey(BadKey); foreach (var k in LegacyFlagKeys()) PlayerPrefs.DeleteKey(Prefix + k); }
            d = MetaRules.Migrate(null);
        }

        public static void Unload() { d = null; }                // 다음 D 접근 때 다시 읽는다 (테스트가 Prefix를 되돌린 뒤)

        // v1: 튜토리얼·팁은 PlayerPrefs의 개별 int 키였다. 읽기만 하고 지우지 않는다 (예전 빌드로 돌아가도 안전).
        static void ImportLegacyFlags(MetaData m)
        {
            foreach (var k in LegacyFlagKeys()) if (PlayerPrefs.GetInt(Prefix + k, 0) == 1 && !m.flags.Contains(k)) m.flags.Add(k);
        }
        public static IEnumerable<string> LegacyFlagKeys()
        {
            foreach (var k in new[] { "tut_done", "tut_hub", "tip_armor", "tip_back", "tip_blank", "tip_bomb", "tip_freeze", "tip_imp", "tip_return", "tip_rune", "tip_straight" }) yield return k;
            foreach (var h in new[] { "페어", "투페어", "스트레이트", "트리플", "롱 스트레이트", "풀하우스", "포카드", "파이브카드" }) yield return "tip_hand_" + h;
            foreach (var t in new[] { "warlock", "witch", "archer", "shade", "warden", "ghoul", "wraith", "jailer", "runeknight", "archmage", "blindking" }) yield return "tip_m_" + t;   // Tutorial.NewMons (v1 시점 목록, View 의존을 피하려고 복사)
        }

        // ── 플래그 (튜토리얼·팁·첫 방문) ──
        public static bool Flag(string id) => MetaRules.HasFlag(D, id);
        public static void SetFlag(string id, bool on = true)
        {
            if (on == D.flags.Contains(id)) return;
            if (on) D.flags.Add(id); else D.flags.Remove(id);
            Save();
        }
        public static bool Tip(string id) => Flag(id);
        public static void SetTip(string id) => SetFlag(id);

        // ── 도감: 만난 몬스터. flags의 "seen_"+id로 저장 (스키마·Migrate 변경 없이 기존 세이브는 빈 목록) ──
        static MetaData seenFor; static readonly HashSet<string> seen = new HashSet<string>();
        static HashSet<string> SeenSet
        {
            get { if (seenFor != D) { seenFor = D; seen.Clear(); foreach (var f in D.flags) if (f.StartsWith("seen_", StringComparison.Ordinal)) seen.Add(f.Substring(5)); } return seen; }
        }
        public static bool Seen(string id) => SeenSet.Contains(id);
        public static void MarkSeen(string id) { if (SeenSet.Add(id)) { D.flags.Add("seen_" + id); Save(); } }   // 새 id일 때만 저장
        // 보드 위 몬스터 전부 (층 시작·보스·소환·분열 모두). 매 프레임 불러도 새 id가 없으면 할당 없음
        public static void SeeBoard(State S) { foreach (var c in S.cols) foreach (var m in c) if (m != null) MarkSeen(m.t); }

        // ── 조회 ──
        public static int Faces(int die) => D.faces[die];
        public static MarkSave MarkAt(int die, int face) => MetaRules.MarkAt(D, die, face);
        public static bool HasMark(int die, int face) => MetaRules.HasMark(D, die, face);
        public static bool HasBlueprint(string type) => D.blueprints.Contains(type);
        public static bool Owns(string ch) => D.chars.Contains(ch);
        public static int MarkCount(int die) => MetaRules.MarkCount(D, die);
        public static Loadout ToLoadout() => MetaRules.ToLoadout(D);

        // ── 쇠조각·기록 ──
        public static void AddScrap(int n) { D.scrap = Mathf.Max(0, D.scrap + n); Save(); }   // QA/디버그용. 런 정산은 CommitRun
        // 런 정산: 기록과 쇠조각을 같은 저장에 (결과 화면을 띄우기 전에 부른다 → 결과 화면에서 꺼도 남는다)
        public static void CommitRun(int floorReached, bool win, int earned, string ch = null, int ember = 0) { MetaRules.CommitRun(D, floorReached, win, earned, ch, ember); Save(); }
        // 업적까지: 기록·쇠조각·평생 기록·새 업적을 한 저장에. 새 업적은 NewAch에 쌓인다 (Hud가 알림으로 꺼낸다)
        public static void CommitRun(State S, RunStats r, bool win, int earned)
        {
            MetaRules.CommitRun(D, S.stage + 1, win, earned, S.ch, S.ember); AchRules.EndRun(D, S, r, win, earned);
            Queue(AchRules.Check(D, S, r, false, true, win)); Save();
        }

        // ── 업적 ──
        public static readonly Queue<AchDef> NewAch = new Queue<AchDef>();
        static void Queue(List<AchDef> got) { foreach (var a in got) NewAch.Enqueue(a); }
        // 런 중(live) 또는 대장간에서 확인. 새로 열린 게 있으면 저장
        public static void CheckAch(State S = null, RunStats r = null)
        {
            var got = AchRules.Check(D, S, r, S != null); if (got.Count == 0) return; Queue(got); Save();
        }

        // ── 불씨 단계 (흑화한 대장장이·녹슨 탑) ──
        public static bool EmberOpen => D.emberOpen;
        public static int EmberSel => D.emberSel;
        public static int RunEmber => MetaRules.RunEmber(D);
        public static int EmberUnlocked(string ch = null) => MetaRules.EmberUnlocked(D, ch ?? D.selectedChar);
        public static int EmberBest(string ch = null) => MetaRules.EmberBest(D, ch ?? D.selectedChar);
        public static void SetEmber(int n) { MetaRules.SetEmber(D, n); Save(); }
        public static bool IsRusted(int die, int f) => MetaRules.IsRusted(D, die, f);
        public static bool IsDark(int die, int f) => MetaRules.IsDark(D, die, f);
        public static int RustCount => MetaRules.RustCount(D);
        public static int RustNeed => MetaRules.RustNeed(D);
        public static int DarkCount => MetaRules.DarkCount(D);
        public static int DarkNeed => MetaRules.DarkNeed(D);
        public static bool EmberReady => MetaRules.EmberReady(D);
        public static string ToggleFace(int die, int f) { var why = MetaRules.ToggleFace(D, die, f); if (why == null) Save(); return why; }

        // ── 구매 (모두 검증 후 bool, 성공하면 저장) ──
        public static int NextFace(int die) => MetaRules.NextFace(D, die);
        public static int CarveCost(int die) => MetaRules.CarveCost(D, die);
        public static bool CanCarve(int die) => MetaRules.CanCarve(D, die);
        public static bool Carve(int die) => Saved(MetaRules.Carve(D, die));

        public static int MarkCostFor(int die, int face, string type) => MetaRules.MarkCostFor(D, die, face, type);
        public static bool IsUpgrade(int die, int face, string type) => MetaRules.IsUpgrade(D, die, face, type);
        public static string MarkBlock(int die, int face, string type) => MetaRules.MarkBlock(D, die, face, type);
        public static bool CanMark(int die, int face, string type) => MetaRules.CanMark(D, die, face, type);
        public static bool Mark(int die, int face, string type) => Saved(MetaRules.Mark(D, die, face, type));

        public static bool CanUnlockBlueprint(string type) => MetaRules.CanUnlockBlueprint(D, type);
        public static bool UnlockBlueprint(string type) => Saved(MetaRules.UnlockBlueprint(D, type));

        public static bool CanRecruit(string ch) => MetaRules.CanRecruit(D, ch);
        public static bool Recruit(string ch) => Saved(MetaRules.Recruit(D, ch));
        public static bool Select(string ch) => Saved(MetaRules.Select(D, ch));

        public static int CheapestOption() => MetaRules.CheapestOption(D);

        static bool Saved(bool ok) { if (ok) { Save(); CheckAch(); } return ok; }   // 대장간 업적 (눈·각인·도면·동료)
    }
}
