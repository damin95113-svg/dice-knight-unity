// 몹 배치 규칙 (사용자 2026-12-22 "몹 배치 규칙 … 내가 어떤식으로 배치하라고 하면 쉽게 규칙 수정할수있게끔").
// 규칙 값은 balance/balance.json "place" 구역에 있고 tools/bal.py place/inject 명령으로 고친다 (Balance.g.cs 의 BalPlace·INJECT).
// 여기에는 규칙을 읽는 코드만 둔다. 예전에 Rules.CanPlace 에 박혀 있던 오크·폭탄·흑마법 규칙도 이제 표에 있다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    // 몹 한 종류의 배치 규칙 (없으면 제한 없음). back·reinfOnly 는 예전처럼 몬스터 표(mon)에 있다
    public class PlaceDef
    {
        public bool alone;      // 빈 열(위층 대기도 아닌)에만 선다
        public bool noStack;    // 같은 종류 바로 뒤에 서지 않는다
        public int colMax;      // 한 열에 이 종류 최대 수 (0 = 제한 없음)
        public int boardMax;    // 판 위에 동시에 최대 수 (group 이 있으면 그룹 합계, 0 = 제한 없음)
        public string lateGroup;   // lateMax 를 함께 세는 묶음 (3막부터만, 비면 group 또는 같은 종류)
        public int lateMax;     // 3막부터 boardMax 대신 쓰는 판 위 최대 수 (0 = boardMax 그대로, 사용자 2026-12-24 최악 피해 상한)
        public string group;    // boardMax 를 함께 세는 묶음 이름 (예: dark = 흑마법사·흑마녀)
        public string lane;     // 선호 열: null/any, edge 가장자리, center 가운데, near 같은 종류 옆, far 같은 종류와 떨어져, boss 보스 옆 열 (보스가 없으면 far)
        public string[] avoid;  // 이 몹들이 있는 열에는 서지 않는다
        public int maxRow;
        public bool pair;       // 둘이 한 쌍으로 선다 (뽑히면 짝이 예산 밖으로 같은 종류 하나 더, 보통 lane near 와 함께)      // 이 줄(1 = 맨 앞)보다 뒤에는 서지 않는다 (0 = 제한 없음)
    }
    // 예산 밖 끼워 넣기 (예: 흑마법사): 해당 막·층에서 count 마리를 증원 줄 first, first+spacing, … 자리에 끼운다. 종류는 mobs 를 층 번호로 번갈아
    public class InjectDef
    {
        public string id;
        public string[] mobs;
        public int[] acts;      // 1부터 막 번호. 비면 모든 막 (무한 탑 포함)
        public int[] floors;    // 막 안 층(1~6)별 마리 수, 6칸
        public int first = 1, spacing = 3;
    }

    // 기믹 배치 (사용자 2026-12-26 "플레이 서순에 신경써야되는 배치 … 기믹배치 활용해"): 층 표의 forms = 미리 짠 배치 후보.
    // 한 줄 = "이름:열|열|열", 열은 왼쪽부터, 한 열 안은 앞에서 뒤로 '>' 로 잇고 빈 열은 '-'. 예) "화약 미끼:vampbat|keg|ghoul"
    // 몹 뒤에 *N 을 붙이면 처음 상태(mode)를 N 으로 둔다 (홀짝 점쟁이 oddeye*1 = 짝수부터).
    // 런마다 하나를 골라 층 시작에 먼저 세우고(좌우 뒤집기·열 위치는 난수), 그 값은 층 예산에서 뺀다.
    // 처음 판의 나머지는 빈 열마다 앞줄 하나씩만 서고(짠 열에는 안 끼어든다), 남은 예산은 증원으로 온다
    public partial class StageDef { public string[] forms; }
    public partial class State { public string form; public bool[] formMask; }   // 이번 층에 선 기믹 배치 이름 (없으면 null) · 그 배치가 선 열

    public static partial class Rules
    {
        public static string FormName(string f) { int k = f.IndexOf(':'); return k < 0 ? "" : f.Substring(0, k); }
        public static string[] FormLanes(string f) => f.Substring(f.IndexOf(':') + 1).Split('|');
        public static string FormId(string x) { int k = x.IndexOf('*'); return k < 0 ? x : x.Substring(0, k); }
        // 층 시작: 기믹 배치 하나를 세운다. 선 마리 수를 돌려주고 b 에서 값을 뺀다. 배치 규칙(선호 열·판 위 최대 수)은 따르지 않는다: 짠 그대로 선다
        static int PlaceForm(State S, StageDef G, ref int b)
        {
            S.form = null; S.formMask = null; if (G.forms == null || G.forms.Length == 0) return 0;
            string f = PickR(S, G.forms); var lanes = FormLanes(f); if (Rnd(S) < .5) Array.Reverse(lanes);
            var offs = Enumerable.Range(0, Math.Max(0, S.cols.Count - lanes.Length + 1)).Where(o => !lanes.Where((x, i) => x != "-" && o + i == S.bossCol).Any()).ToList();
            if (offs.Count == 0) return 0;
            int at = PickR(S, offs), n = 0; S.formMask = new bool[S.cols.Count];
            for (int i = 0; i < lanes.Length; i++)
            {
                if (lanes[i] == "-") continue;
                foreach (var x in lanes[i].Split('>'))
                {
                    string id = FormId(x); if (!MON.ContainsKey(id) || S.cols[at + i].Count >= S.rows) continue;
                    var m = Mk(id, S.stage, S); if (id.Length < x.Length && int.TryParse(x.Substring(id.Length + 1), out int md)) m.mode = md;
                    S.cols[at + i].Add(m); S.formMask[at + i] = true; b -= Place(id).pair ? MON[id].cost / 2 : MON[id].cost; n++;   /* 쌍으로 서는 몹은 풀에서 둘이 한 값이라 여기서는 반값씩 */
                }
            }
            S.form = FormName(f); return n;
        }

        public static readonly Dictionary<string, PlaceDef> PLACE = new Dictionary<string, PlaceDef>();
        static readonly PlaceDef NoRule = new PlaceDef();
        static void P(string id, PlaceDef p) => PLACE[id] = p;
        public static PlaceDef Place(string t) => PLACE.TryGetValue(t, out var p) ? p : NoRule;

        // 판 위 같은 그룹(또는 같은 종류) 수
        static int GroupCount(State S, string t, PlaceDef p) => p.group == null ? S.cols.Sum(col => col.Count(m => m.t == t)) : S.cols.Sum(col => col.Count(m => Place(m.t).group == p.group));
        // 표 규칙만 본다 (줄 수·보스 열·처음 배치 뒷줄형은 CanPlace)
        static bool PlaceOk(State S, int c, string t, bool late = true)   // late false: 보스가 직접 부르는 몹은 3막 판 위 최대 수(lateMax)를 따르지 않는다 (보스 소환 상한이 따로 있다)
        {
            var p = Place(t); if (ReferenceEquals(p, NoRule)) return true; var col = S.cols[c];
            if (p.alone && (col.Count > 0 || Held(S, c))) return false;
            if (p.lateMax > 0 && Act(S.stage) >= 2) { if (late) { string g = LateGroup(t); if (S.cols.Sum(col => col.Count(m => LateGroup(m.t) == g)) >= p.lateMax) return false; } }
            else if (p.boardMax > 0 && GroupCount(S, t, p) >= p.boardMax) return false;
            if (p.colMax > 0 && col.Count(m => m.t == t) >= p.colMax) return false;
            if (p.noStack && col.Count > 0 && col[col.Count - 1].t == t) return false;
            if (p.maxRow > 0 && col.Count >= p.maxRow) return false;
            if (p.avoid != null && col.Any(m => p.avoid.Contains(m.t))) return false;
            return true;
        }
        // 자리 제약이 있어서 기다릴 수 있는 몹 (증원 줄에서 설 곳이 없으면 다음 몹이 먼저)
        public static bool Picky(string t) { var p = Place(t); return p.alone || p.boardMax > 0 || p.lateMax > 0; }
        public static string LateGroup(string t) { var p = Place(t); return p.lateGroup ?? p.group ?? t; }
        // 선호 열로 좁힌다 (후보가 남을 때만). 난수를 쓰지 않는다
        static List<int> LanePref(State S, string t, List<int> ok)
        {
            var p = Place(t); if (p.lane == null || p.lane == "any" || ok.Count < 2) return ok; int n = S.cols.Count; List<int> r = null;
            bool Same(int c) => c >= 0 && c < n && S.cols[c].Any(m => m.t == t);
            switch (p.lane)
            {
                case "edge": r = ok.Where(c => c == 0 || c == n - 1).ToList(); break;
                case "center": { double mid = (n - 1) / 2.0; double best = ok.Min(c => Math.Abs(c - mid)); r = ok.Where(c => Math.Abs(c - mid) <= best + .01).ToList(); } break;
                case "near": r = ok.Where(c => Same(c - 1) || Same(c + 1)).ToList(); break;
                case "far": r = ok.Where(c => !Same(c - 1) && !Same(c) && !Same(c + 1)).ToList(); break;
                case "boss": r = S.bossCol >= 0 ? ok.Where(c => Math.Abs(c - S.bossCol) == 1).ToList() : ok.Where(c => !Same(c - 1) && !Same(c) && !Same(c + 1)).ToList(); break;   // 보스 옆 열 (화약 고블린: 보스 옆에서 터뜨리는 수). 보스가 없으면 far
            }
            return r != null && r.Count > 0 ? r : ok;
        }

        // 층 시작에 예산 밖 몹을 증원 줄에 끼운다 (예전 DarkCount 하드코딩을 표로)
        public static int InjectCount(InjectDef d, int stage) => d.floors == null || d.floors.Length < 6 ? 0 : d.acts != null && d.acts.Length > 0 && !d.acts.Contains(Act(stage) + 1) ? 0 : d.floors[stage % 6];
        static void Inject(State S)
        {
            foreach (var d in INJECT)
            {
                if (d.mobs == null || d.mobs.Length == 0) continue;
                for (int k = 0, n = InjectCount(d, S.stage); k < n; k++)
                    S.reinf.Insert(Math.Min(d.first + d.spacing * k, S.reinf.Count), d.mobs[(S.stage + k) % d.mobs.Length]);
            }
        }
    }
}
