// 메타 진행 규칙 (design/gdd/meta-progression.md). UnityEngine 의존 없음 — RulesTest가 직접 검증한다.
// 저장·로드(PlayerPrefs, JSON)는 View/Meta.cs가 맡고, 여기는 데이터 모양·구매 검증·마이그레이션만.
// 면 번호는 모두 1~6(눈). 주사위 번호는 0~2.
using System;
using System.Collections.Generic;

namespace DiceKnight
{
    [Serializable] public class MarkSave { public string type = ""; public int lv; }
    // 불씨 단계 (design/gdd/ember-ascension.md): 캐릭터별 기록. unlocked = 고를 수 있는 최고 단계(불씨가 열리면 1부터), best = 깬 최고 단계
    [Serializable] public class EmberRec { public string ch = ""; public int unlocked = 1, best; }

    [Serializable]
    public class MetaData
    {
        public int ver;                                         // 0 = 버전 필드 이전 저장. MetaRules.Migrate가 Ver로 올린다
        public int scrap;
        public int endlessBest;                                 // 무한 탑 최고 층 (19층부터)
        public int[] faces = { 3, 3, 3 };                       // 주사위별 해금 면 수 3..6
        public MarkSave[] marks = NewMarks();                   // 평탄화 [die*6 + face-1]
        public List<string> blueprints = new List<string> { "forge" };
        public List<string> chars = new List<string> { "knight" };
        public string selectedChar = "knight";
        public int best, wins, runs, lastResult;                // lastResult 0 없음 / 1 패배 / 2 승리
        public List<string> flags = new List<string>();         // 튜토리얼·팁·허브 첫 방문 등 한 번만 뜨는 것 (v2부터 여기 하나)
        public List<string> tips;                               // v1 잔재 — Migrate가 flags로 옮기고 비운다
        // v3 불씨 단계: 첫 클리어로 열린다. emberSel 0 = 평소 대장간, 1~6 = 흑화한 대장장이 + 녹슨 탑
        public bool emberOpen;
        public int emberSel, emberLast = 1;
        public List<EmberRec> ember = new List<EmberRec>();
        public int[] rust = { 0, 0, 0 };                        // 주사위별 녹슨 면 비트 (bit f-1). 출정 전에 고르고 다음 출정의 기본값으로 남는다
        public int[] dark = { 0, 0, 0 };                        // 주사위별 그을린 각인 면 비트
        // v4 업적 (design/achievements.md): 해금한 업적 id, 평생 기록
        public List<string> ach = new List<string>();
        public AchStats st = new AchStats();
        public static MarkSave[] NewMarks() { var m = new MarkSave[MetaRules.Slots]; for (int i = 0; i < m.Length; i++) m[i] = new MarkSave(); return m; }
    }

    public static class MetaRules
    {
        public const int Ver = 4;
        public const int DiceN = 3, FaceMin = 3, FaceMax = 6, Slots = DiceN * FaceMax;
        public static readonly string[] MarkTypes = { "forge", "shield", "key" };

        // ── 마이그레이션 + 검증 (손상·구버전·손으로 고친 저장 방어). 같은 데이터를 다시 넣어도 결과가 같다 ──
        public static MetaData Migrate(MetaData d)
        {
            if (d == null) d = new MetaData();
            if (d.faces == null || d.faces.Length != DiceN) { var f = new int[DiceN]; for (int i = 0; i < DiceN; i++) f[i] = d.faces != null && i < d.faces.Length ? d.faces[i] : FaceMin; d.faces = f; }
            for (int i = 0; i < DiceN; i++) d.faces[i] = Clamp(d.faces[i], FaceMin, FaceMax);
            if (d.marks == null || d.marks.Length != Slots) { var m = MetaData.NewMarks(); if (d.marks != null) for (int i = 0; i < Math.Min(Slots, d.marks.Length); i++) if (d.marks[i] != null) m[i] = d.marks[i]; d.marks = m; }
            for (int die = 0; die < DiceN; die++)
            {
                int n = 0;
                for (int f = 1; f <= FaceMax; f++)
                {
                    var mk = d.marks[die * FaceMax + f - 1]; if (mk == null) mk = d.marks[die * FaceMax + f - 1] = new MarkSave();
                    bool ok = Array.IndexOf(MarkTypes, mk.type) >= 0 && mk.lv >= 1 && n < Rules.MaxMarksPerDie;
                    if (ok) { mk.lv = Math.Min(mk.lv, 2); n++; } else { mk.type = ""; mk.lv = 0; }
                }
            }
            d.blueprints = Clean(d.blueprints, t => Array.IndexOf(MarkTypes, t) >= 0); if (!d.blueprints.Contains("forge")) d.blueprints.Insert(0, "forge");
            d.chars = Clean(d.chars, c => Rules.CHARS.ContainsKey(c));
            foreach (var c in Rules.CharOrder) if (Rules.CHARS[c].cost == 0 && !d.chars.Contains(c)) d.chars.Add(c);   // 기본 캐릭터는 처음부터
            if (!d.chars.Contains(d.selectedChar)) d.selectedChar = "knight";
            d.flags = Clean(d.flags, s => !string.IsNullOrEmpty(s));
            if (d.tips != null) { foreach (var t in d.tips) if (!string.IsNullOrEmpty(t) && !d.flags.Contains(t)) d.flags.Add(t); d.tips = null; }
            d.scrap = Math.Max(0, d.scrap);
            d.best = Clamp(d.best, 0, Rules.STAGES.Length);
            d.wins = Math.Max(0, d.wins); d.runs = Math.Max(d.wins, d.runs); d.lastResult = Clamp(d.lastResult, 0, 2);
            // v3 불씨
            d.ember = CleanEmber(d.ember);
            d.rust = Bits(d.rust); d.dark = Bits(d.dark);
            d.emberLast = Clamp(d.emberLast, 1, Rules.EmberMax);
            d.emberSel = d.emberOpen ? Clamp(d.emberSel, 0, EmberUnlocked(d, d.selectedChar)) : 0;
            TrimEmber(d);
            AchRules.Clean(d);   // v4 업적
            d.ver = Ver;
            return d;
        }
        static List<string> Clean(List<string> l, Func<string, bool> ok) { var o = new List<string>(); if (l != null) foreach (var s in l) if (s != null && ok(s) && !o.Contains(s)) o.Add(s); return o; }
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        static int[] Bits(int[] a) { var o = new int[DiceN]; if (a != null) for (int i = 0; i < Math.Min(DiceN, a.Length); i++) o[i] = a[i] & 0x3f; return o; }
        static List<EmberRec> CleanEmber(List<EmberRec> l)
        {
            var o = new List<EmberRec>();
            if (l != null) foreach (var r in l) if (r != null && r.ch != null && Rules.CHARS.ContainsKey(r.ch) && !o.Exists(x => x.ch == r.ch))
                        o.Add(new EmberRec { ch = r.ch, unlocked = Clamp(r.unlocked, 1, Rules.EmberMax), best = Clamp(r.best, 0, Rules.EmberMax) });
            return o;
        }

        // ── 조회 ──
        public static MarkSave MarkAt(MetaData d, int die, int face) => d.marks[die * FaceMax + face - 1];
        public static bool HasMark(MetaData d, int die, int face) { var m = MarkAt(d, die, face); return m.lv > 0 && !string.IsNullOrEmpty(m.type); }
        public static int MarkCount(MetaData d, int die) { int n = 0; for (int f = 1; f <= FaceMax; f++) if (HasMark(d, die, f)) n++; return n; }
        public static bool HasFlag(MetaData d, string id) => d.flags.Contains(id);

        public static Loadout ToLoadout(MetaData d)
        {
            int ember = d.emberSel > 0 && d.emberSel <= EmberUnlocked(d, d.selectedChar) && EmberReady(d) ? d.emberSel : 0;
            var lo = new Loadout { faces = (int[])d.faces.Clone(), ch = d.selectedChar, marks = new Mark[DiceN][], ember = ember, rust = ember > 0 ? (int[])d.rust.Clone() : null };
            for (int i = 0; i < DiceN; i++)
            {
                lo.marks[i] = new Mark[FaceMax];
                for (int f = 1; f <= d.faces[i]; f++) if (HasMark(d, i, f) && !(ember > 0 && (IsRusted(d, i, f) || IsDark(d, i, f)))) { var m = MarkAt(d, i, f); lo.marks[i][f - 1] = new Mark { type = m.type, lv = m.lv }; }
            }
            return lo;
        }

        // ── 런 정산: 기록과 쇠조각을 한 번에 (호출하는 쪽이 바로 저장) ──
        // 승리: 첫 클리어면 불씨가 열리고, 그 캐릭터의 최고 단계 기록·다음 단계 해금
        public static void CommitRun(MetaData d, int floorReached, bool win, int earned, string ch = null, int ember = 0)
        {
            d.best = Math.Max(d.best, Clamp(floorReached, 0, Rules.STAGES.Length)); if (floorReached > Rules.STAGES.Length) d.endlessBest = Math.Max(d.endlessBest, floorReached); if (win) d.wins++; d.runs++; d.lastResult = win ? 2 : 1;
            d.scrap = Math.Max(0, d.scrap + Math.Max(0, earned));
            if (!win) return;
            d.emberOpen = true;
            if (ch == null || !Rules.CHARS.ContainsKey(ch)) return;
            var r = Rec(d, ch, true); ember = Clamp(ember, 0, Rules.EmberMax);
            r.best = Math.Max(r.best, ember);
            if (ember > 0 && ember >= r.unlocked && r.unlocked < Rules.EmberMax) r.unlocked = ember + 1;
        }

        // ── 불씨 단계 ──
        public static EmberRec Rec(MetaData d, string ch, bool add = false)
        {
            var r = d.ember.Find(x => x.ch == ch); if (r == null && add) { r = new EmberRec { ch = ch }; d.ember.Add(r); } return r;
        }
        public static int EmberUnlocked(MetaData d, string ch) => !d.emberOpen ? 0 : Math.Min(Rules.EmberMax, Rec(d, ch)?.unlocked ?? 1);
        public static int EmberBest(MetaData d, string ch) => Rec(d, ch)?.best ?? 0;
        // 대장간 없이 고르는 승천 (2026-12-19): 런은 1·2·3에서 시작하니 녹은 자동으로 3에 — 1단계 1번, 2단계 3번, 5단계 2번 주사위
        public static int[] AutoRust(int L) { if (L <= 0) return null; var r = new int[DiceN]; r[0] = 1 << 2; if (L >= 2) r[2] = 1 << 2; if (L >= 5) r[1] = 1 << 2; return r; }
        public static int RunEmber(MetaData d) => Clamp(d.emberSel, 0, EmberUnlocked(d, d.selectedChar));
        // 0 = 끔. 켜면 지난번 단계(그 캐릭터가 열린 만큼)
        public static void SetEmber(MetaData d, int n)
        {
            d.emberSel = Clamp(n, 0, EmberUnlocked(d, d.selectedChar));
            if (d.emberSel > 0) d.emberLast = d.emberSel;
            TrimEmber(d);
        }
        static bool AnyMark(MetaData d) { for (int i = 0; i < DiceN; i++) for (int f = 1; f <= d.faces[i]; f++) if (HasMark(d, i, f)) return true; return false; }
        static int Pop(int x) { int n = 0; for (; x != 0; x &= x - 1) n++; return n; }
        static int Sum(int[] a) { int n = 0; foreach (var x in a) n += Pop(x); return n; }
        public static bool IsRusted(MetaData d, int die, int f) => (d.rust[die] >> (f - 1) & 1) != 0;
        public static bool IsDark(MetaData d, int die, int f) => (d.dark[die] >> (f - 1) & 1) != 0;
        public static int RustCount(MetaData d) => Sum(d.rust);
        public static int DarkCount(MetaData d) => Sum(d.dark);
        // 1단계 녹 1 · 2단계 각인 하나 그을림(각인이 없으면 녹 하나 더) · 5단계 녹 하나 더
        public static int RustNeed(MetaData d) { int L = d.emberSel; if (L <= 0) return 0; int n = 1; if (L >= 5) n++; if (L >= 2 && !AnyMark(d)) n++; return n; }
        public static int DarkNeed(MetaData d) => d.emberSel >= 2 && AnyMark(d) ? 1 : 0;
        public static bool EmberReady(MetaData d) => d.emberSel <= 0 || RustCount(d) == RustNeed(d) && DarkCount(d) == DarkNeed(d);
        // 녹: 3 이상의 해금된 면만, 주사위당 2면까지, 남는 면은 2개 이상 (1·2는 녹슬지 않아 룬·금지된 눈이 비지 않는다)
        public static string CanRust(MetaData d, int die, int f)
        {
            if (die < 0 || die >= DiceN || f < 1 || f > FaceMax) return "?";
            if (f > d.faces[die]) return "새기지도 않은 눈은 녹일 것도 없지.";
            if (f < 3) return "1과 2는 녹슬지 않아.";
            int n = Pop(d.rust[die]); if (n >= 2 || d.faces[die] - n - 1 < 2) return "이 주사위는 더 녹이면 굴러가지도 않아.";
            return null;
        }
        // 면 클릭: 녹·그을림을 켜고 끈다. null이면 바뀜, 아니면 대장장이 말풍선용 이유
        public static string ToggleFace(MetaData d, int die, int f)
        {
            if (die < 0 || die >= DiceN || f < 1 || f > FaceMax) return "?";
            int bit = 1 << (f - 1);
            if ((d.rust[die] & bit) != 0) { d.rust[die] &= ~bit; return null; }
            if ((d.dark[die] & bit) != 0) { d.dark[die] &= ~bit; return null; }
            if (DarkCount(d) < DarkNeed(d) && f <= d.faces[die] && HasMark(d, die, f)) { d.dark[die] |= bit; return null; }
            if (RustCount(d) < RustNeed(d)) { var why = CanRust(d, die, f); if (why != null) return why; d.rust[die] |= bit; return null; }
            return "벌써 다 골랐어. 하나를 풀고 다시 고르게.";
        }
        // 단계·면·각인이 바뀐 뒤 맞지 않는 녹·그을림을 걷어 낸다 (많으면 뒤에서부터)
        public static void TrimEmber(MetaData d)
        {
            for (int i = 0; i < DiceN; i++)
            {
                int keep = 0, n = 0;
                for (int f = 3; f <= d.faces[i]; f++) if ((d.rust[i] >> (f - 1) & 1) != 0 && n < 2 && d.faces[i] - n - 1 >= 2) { keep |= 1 << (f - 1); n++; }
                d.rust[i] = keep; int dk = 0;
                for (int f = 1; f <= d.faces[i]; f++) if ((d.dark[i] >> (f - 1) & 1) != 0 && HasMark(d, i, f) && (d.rust[i] >> (f - 1) & 1) == 0) dk |= 1 << (f - 1);
                d.dark[i] = dk;
            }
            if (d.emberSel <= 0) return;   // 꺼 두면 지난 선택을 기본값으로 남겨 둔다
            for (int i = DiceN - 1; i >= 0 && RustCount(d) > RustNeed(d); i--) while (d.rust[i] != 0 && RustCount(d) > RustNeed(d)) d.rust[i] &= ~(1 << 31 - LeadZ(d.rust[i]));
            for (int i = DiceN - 1; i >= 0 && DarkCount(d) > DarkNeed(d); i--) while (d.dark[i] != 0 && DarkCount(d) > DarkNeed(d)) d.dark[i] &= ~(1 << 31 - LeadZ(d.dark[i]));
        }
        static int LeadZ(int x) { int n = 0; for (int b = 31; b >= 0 && (x >> b & 1) == 0; b--) n++; return n; }

        // ── 눈 새기기 ──
        public static int NextFace(MetaData d, int die) => d.faces[die] + 1;           // 7이면 더 없음
        public static int CarveCost(MetaData d, int die) => NextFace(d, die) <= FaceMax ? Rules.FaceCost[NextFace(d, die)] : -1;
        public static bool CanCarve(MetaData d, int die) => die >= 0 && die < DiceN && NextFace(d, die) <= FaceMax && d.scrap >= CarveCost(d, die);
        public static bool Carve(MetaData d, int die) { if (!CanCarve(d, die)) return false; d.scrap -= CarveCost(d, die); d.faces[die]++; TrimEmber(d); return true; }

        // ── 각인: 새 25 / Lv2 강화 50 / 덮어쓰기 25. 불가능하면 -1 (이유는 MarkBlock) ──
        public static bool IsUpgrade(MetaData d, int die, int face, string type) { var m = MarkAt(d, die, face); return m.lv == 1 && m.type == type; }
        public static int MarkCostFor(MetaData d, int die, int face, string type) => MarkBlock(d, die, face, type) == null ? (IsUpgrade(d, die, face, type) ? Rules.MarkUpCost : Rules.MarkCost) : -1;
        // null이면 가능(쇠조각 제외). 아니면 허브 말풍선용 이유.
        public static string MarkBlock(MetaData d, int die, int face, string type)
        {
            if (die < 0 || die >= DiceN || face < 1 || face > FaceMax || Array.IndexOf(MarkTypes, type) < 0) return "?";
            if (face > d.faces[die]) return "먼저 눈을 새겨야지.";
            if (!d.blueprints.Contains(type)) return "도면이 있어야 해.";
            var m = MarkAt(d, die, face);
            if (m.lv >= 2 && m.type == type) return "더는 못 벼려. 이게 끝이야.";
            if (!HasMark(d, die, face) && MarkCount(d, die) >= Rules.MaxMarksPerDie) return "한 주사위에 둘까지야.";
            return null;
        }
        public static bool CanMark(MetaData d, int die, int face, string type) { int c = MarkCostFor(d, die, face, type); return c >= 0 && d.scrap >= c; }
        public static bool Mark(MetaData d, int die, int face, string type)
        {
            if (!CanMark(d, die, face, type)) return false;
            bool up = IsUpgrade(d, die, face, type); d.scrap -= up ? Rules.MarkUpCost : Rules.MarkCost;
            var m = MarkAt(d, die, face); m.type = type; m.lv = up ? 2 : 1; TrimEmber(d); return true;
        }

        // ── 도면·캐릭터 ──
        public static bool CanUnlockBlueprint(MetaData d, string type) => Array.IndexOf(MarkTypes, type) >= 0 && !d.blueprints.Contains(type) && d.scrap >= Rules.BlueprintCost;
        public static bool UnlockBlueprint(MetaData d, string type) { if (!CanUnlockBlueprint(d, type)) return false; d.scrap -= Rules.BlueprintCost; d.blueprints.Add(type); return true; }
        public static bool CanRecruit(MetaData d, string ch) => ch != null && Rules.CHARS.ContainsKey(ch) && !d.chars.Contains(ch) && d.scrap >= Rules.CHARS[ch].cost;
        public static bool Recruit(MetaData d, string ch) { if (!CanRecruit(d, ch)) return false; d.scrap -= Rules.CHARS[ch].cost; d.chars.Add(ch); d.selectedChar = ch; ClampEmber(d); return true; }
        public static bool Select(MetaData d, string ch) { if (ch == null || !d.chars.Contains(ch)) return false; d.selectedChar = ch; ClampEmber(d); return true; }
        static void ClampEmber(MetaData d) { if (d.emberSel > 0) SetEmber(d, Math.Min(d.emberLast, EmberUnlocked(d, d.selectedChar))); }

        // 지금 살 수 있는 가장 싼 "새 것" (출정 버튼 맥동 판정용). 없으면 int.MaxValue
        // 각인은 빈 칸에 새로 벼리기(25)와 Lv2 강화(50)만 센다 — 덮어쓰기는 늘 가능해서 세면 맥동이 영영 꺼진다.
        public static int CheapestOption(MetaData d)
        {
            int best = int.MaxValue;
            for (int i = 0; i < DiceN; i++) if (NextFace(d, i) <= FaceMax) best = Math.Min(best, CarveCost(d, i));
            foreach (var t in MarkTypes) if (!d.blueprints.Contains(t)) best = Math.Min(best, Rules.BlueprintCost);
            foreach (var c in Rules.CharOrder) if (!d.chars.Contains(c)) best = Math.Min(best, Rules.CHARS[c].cost);
            for (int i = 0; i < DiceN; i++)
            {
                bool room = MarkCount(d, i) < Rules.MaxMarksPerDie;
                for (int f = 1; f <= d.faces[i]; f++)
                {
                    var m = MarkAt(d, i, f);
                    if (!HasMark(d, i, f)) { if (room) best = Math.Min(best, Rules.MarkCost); }
                    else if (m.lv == 1 && d.blueprints.Contains(m.type)) best = Math.Min(best, Rules.MarkUpCost);
                }
            }
            return best;
        }
    }
}
