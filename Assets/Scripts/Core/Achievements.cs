// 업적 (design/achievements.md). 보상 없음 — 해금과 목록만. UnityEngine 의존 없음, RulesTest가 직접 검증한다.
// 런 중 기록은 RunStats(Game이 Ev 목록으로 채운다), 평생 기록은 MetaData.st(AchStats, 런 정산 때 합친다), 해금 목록은 MetaData.ach.
// 조건은 가능한 한 저장된 기록으로 쓴다 → 예전 저장(승리·불씨·대장간)도 첫 확인 때 소급 해금된다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    // 평생 기록 (MetaData.st)
    [Serializable]
    public class AchStats
    {
        public int perfects, kills, bosses, skills, bestChain, maxHit, bestSettle;
        public List<string> hands = new List<string>();      // 공격·방어에 써 본 족보
        public List<string> relics = new List<string>();     // 손에 넣어 본 유물 (고유 제외)
        public List<string> winChars = new List<string>();   // 클리어한 캐릭터
    }

    // 런 하나 동안의 기록 (저장하지 않는다. 런이 끝나면 AchRules.EndRun이 평생 기록에 합친다)
    public class RunStats
    {
        public int maxHit, maxTurnDmg, maxTurnKills, maxOverkill, bosses, skills, legendMax;
        public bool perfBoss, five, flawless, flawlessBoss, hp1, revived, floorHurt;
        public List<string> hands = new List<string>(), relics = new List<string>();
    }

    public class AchDef
    {
        public string id, name, desc, group; public bool secret;
        public Func<AchRules.Ctx, bool> ok;
        public Func<AchRules.Ctx, (int cur, int goal)> prog;   // 진행도가 있는 업적 (목록에 "37/100")
    }

    public static class AchRules
    {
        public static readonly string[] Hands8 = { "페어", "투페어", "스트레이트", "트리플", "롱 스트레이트", "풀하우스", "포카드", "파이브카드" };
        public static readonly string[] Groups = { "퍼펙트", "화력", "생존", "정복", "수집", "대장간" };

        // 확인 문맥: d = 저장, S/r = 지금 런(없으면 null), live = 런 진행 중(아직 평생 기록에 안 합침), over/win = 방금 끝난 런
        public class Ctx
        {
            public MetaData d; public State S; public RunStats r; public bool live, over, win;
            public AchStats st => d.st;
            public int Perfects => st.perfects + (live && S != null ? S.perfects : 0);
            public int Kills => st.kills + (live && S != null ? S.kills : 0);
            public int Skills => st.skills + (live && r != null ? r.skills : 0);
            public int Chain => Math.Max(st.bestChain, S != null ? S.pbest : 0);
            public int MaxHit => Math.Max(st.maxHit, r != null ? r.maxHit : 0);
            public int HandsSeen => Hands8.Count(h => st.hands.Contains(h) || r != null && r.hands.Contains(h));
            public int RelicsSeen => RelicPool.Count(id => st.relics.Contains(id) || r != null && r.relics.Contains(id));
            public int Losses => d.runs - d.wins;
            public int EmberBest => d.ember.Count == 0 ? 0 : d.ember.Max(x => x.best);
            public int Marks { get { int n = 0; for (int i = 0; i < MetaRules.DiceN; i++) n += MetaRules.MarkCount(d, i); return n; } }
            public bool RunWon(Func<State, bool> f = null) => over && win && S != null && (f == null || f(S));
        }

        public static IEnumerable<string> RelicPool => Rules.RELICS.Where(x => x.rar < 3).Select(x => x.id);
        static RelicDef Rel(string id) => Rules.RELICS.Concat(Rules.UNIQUE).FirstOrDefault(x => x.id == id);

        static readonly List<AchDef> list = new List<AchDef>();
        public static IReadOnlyList<AchDef> All => list;
        static readonly Dictionary<string, AchDef> byId = new Dictionary<string, AchDef>();
        public static AchDef Get(string id) => byId.TryGetValue(id, out var a) ? a : null;
        static string G;
        static void A(string id, string name, string desc, Func<Ctx, bool> ok, Func<Ctx, (int, int)> prog = null, bool secret = false)
        { var a = new AchDef { id = id, name = name, desc = desc, group = G, ok = ok, prog = prog, secret = secret }; list.Add(a); byId[id] = a; }
        static void N(string id, string name, string desc, Func<Ctx, int> cur, int goal, bool secret = false) => A(id, name, desc, c => cur(c) >= goal, c => (Math.Min(cur(c), goal), goal), secret);

        static AchRules()
        {
            G = "퍼펙트";
            N("perf_first", "딱 맞췄다", "남은 체력과 똑같은 피해로 처치 (퍼펙트)", c => c.Perfects, 1);
            N("perf_chain3", "딱딱딱", "퍼펙트 콤보 3을 잇는다", c => c.Chain, 3);
            N("perf_chain7", "재단사", "퍼펙트 콤보 7을 잇는다", c => c.Chain, 7);
            A("perf_run15", "저울질의 달인", "한 판에 퍼펙트 15번", c => c.S != null && c.S.perfects >= 15);
            A("perf_boss", "마지막 한 땀", "보스를 퍼펙트로 쓰러뜨린다", c => c.r != null && c.r.perfBoss);
            N("perf_100", "백발백중", "퍼펙트 누적 100번", c => c.Perfects, 100);
            N("perf_500", "오차 없는 기사", "퍼펙트 누적 500번", c => c.Perfects, 500);

            G = "화력";
            N("hit_50", "묵직한 한 방", "한 번에 피해 50", c => c.MaxHit, 50);
            N("hit_100", "세 자릿수", "한 번에 피해 100", c => c.MaxHit, 100);
            N("hit_300", "삼백의 일격", "한 번에 피해 300", c => c.MaxHit, 300);
            A("turn_200", "쏟아붓기", "한 턴에 준 피해 합계 200", c => c.r != null && c.r.maxTurnDmg >= 200);
            A("turn_300", "300", "디스 이즈 스파르타! 한 턴에 준 피해 합계 300", c => c.r != null && c.r.maxTurnDmg >= 300);   // 사용자 2026-12-20 "300 이상 넣으면 스파르타"
            A("kill_5", "일망타진", "한 턴에 적 5마리 처치", c => c.r != null && c.r.maxTurnKills >= 5);
            A("overkill_100", "과유불급", "적을 쓰러뜨리고도 피해가 100 넘게 남는다", c => c.r != null && c.r.maxOverkill >= 100);
            A("five", "다섯 쌍둥이", "공격칸에서 파이브카드", c => c.r != null && c.r.five);
            N("hands_all", "족보 박사", "족보 8종을 모두 써 본다", c => c.HandsSeen, 8);

            G = "생존";
            A("hp1", "실낱", "체력 1로 적 턴을 버틴다", c => c.r != null && c.r.hp1, secret: true);
            A("flawless", "무결", "한 층을 피해 없이 돌파한다", c => c.r != null && c.r.flawless);
            A("flawless_boss", "털끝 하나 못 건드려", "보스 층을 피해 없이 돌파한다", c => c.r != null && c.r.flawlessBoss);
            A("phoenix", "잿더미에서", "불사조 깃털로 되살아난다", c => c.r != null && c.r.revived);
            A("close_win", "아슬아슬", "체력 5 이하로 눈먼 왕을 쓰러뜨린다", c => c.RunWon(s => s.hp <= 5 && !s.endless));
            N("skills_50", "단련된 기술", "스킬 누적 50번", c => c.Skills, 50);

            G = "정복";
            A("act1", "첫 관문", "1막을 돌파한다", c => c.d.best >= 7 || c.S != null && c.S.stage >= 6);
            A("act2", "검은 탑 너머", "2막을 돌파한다", c => c.d.best >= 13 || c.S != null && c.S.stage >= 12);
            A("win", "왕을 쓰러뜨린 자", "처음으로 탑을 정복한다", c => c.d.wins > 0);
            foreach (var (ch, nm) in new[] { ("knight", "기사 서임"), ("mystic", "사라진 왕관"), ("monk", "고요한 승리"), ("gambler", "잭팟"), ("hunter", "마지막 사냥감"), ("storm", "천둥 대관식") })
                A("win_" + ch, nm, Rules.CHARS[ch].name + "(으)로 탑을 정복한다", c => c.st.winChars.Contains(ch));
            N("win_all", "모두의 기사", "모든 동료로 한 번씩 정복한다", c => Rules.CharOrder.Count(x => c.st.winChars.Contains(x)), Rules.CharOrder.Length);
            A("ember_in", "녹슨 탑", "불씨 단계로 출정한다", c => c.live && c.S != null && c.S.ember > 0 || c.EmberBest > 0);
            N("ember3", "불씨 셋", "불씨 3단계 이상에서 정복한다", c => c.EmberBest, 3);
            N("ember6", "꺼지지 않는 불", "불씨 6단계에서 정복한다", c => c.EmberBest, 6);
            A("lose_first", "다시 대장간으로", "처음으로 쓰러진다", c => c.Losses > 0);
            A("lose_floor1", "발을 헛디뎌", "1층에서 쓰러진다", c => c.over && !c.win && c.S != null && c.S.stage == 0, secret: true);
            N("runs_30", "단골 손님", "출정 30번", c => c.d.runs, 30);
            N("kills_1000", "천의 영혼", "적 누적 1000마리 처치", c => c.Kills, 1000);
            N("bosses_10", "보스 사냥꾼", "보스 누적 10마리 처치", c => c.st.bosses + (c.live && c.r != null ? c.r.bosses : 0), 10);

            G = "수집";
            A("relic_full", "보따리", "유물 6칸을 가득 채운다", c => c.S != null && c.S.relics.Count >= Rules.MaxRelics);
            A("legend3", "전설의 무게", "한 판에 전설 유물 3개를 함께 든다", c => c.r != null && c.r.legendMax >= 3);
            N("relics_30", "수집가", "서로 다른 유물 30종을 손에 넣는다", c => c.RelicsSeen, 30);
            N("relics_all", "박물관", "모든 유물을 손에 넣어 본다 (고유 유물 제외)", c => c.RelicsSeen, RelicPool.Count());
            A("toss", "미련 없이", "유물을 버리고 새 유물로 바꾼다", c => c.S != null && c.S.tossed.Count > 0);
            N("settle_200", "두둑한 주머니", "한 번 정산에 쇠조각 200", c => c.st.bestSettle, 200);

            G = "대장간";
            N("faces_666", "완성된 주사위", "세 주사위 모두 여섯 눈", c => c.d.faces.Count(f => f >= 6), 3);
            A("mark_lv2", "다시 벼리기", "각인을 Lv2로 강화한다", c => c.d.marks.Any(m => m != null && m.lv >= 2));
            N("marks_6", "빽빽한 각인", "각인 6개 (주사위마다 둘)", c => c.Marks, MetaRules.DiceN * Rules.MaxMarksPerDie);
            N("bp_all", "도면 수집", "도면 3종을 모두 연다", c => c.d.blueprints.Count, MetaRules.MarkTypes.Length);
            N("chars_all", "원정대", "동료 여섯을 모두 모은다", c => c.d.chars.Count, Rules.CharOrder.Length);
        }

        // ── 런 중 기록 (Game이 부른다) ──
        // 내 공격 직전: 칸마다 족보 (공격·방어 모두)
        public static void BeforeResolve(State S, RunStats r)
        {
            if (S == null || r == null) return;
            for (int c = Rules.Def; c < S.cols.Count; c++)
            {
                if (c == Rules.Tray || !S.dice.Any(d => d.at == c)) continue;
                var tag = Rules.PowerAt(S, c).tag ?? "";
                if (Array.IndexOf(Hands8, tag) >= 0 && !r.hands.Contains(tag)) r.hands.Add(tag);
                if (c >= 0 && tag == "파이브카드") r.five = true;
            }
        }
        // 결과 이벤트를 읽어 기록. player = 내 공격 쪽 이벤트
        public static void Track(State S, RunStats r, List<Ev> ev, bool player)
        {
            if (S == null || r == null) return;
            int dealt = 0, kills = 0;   // 적 턴의 가시·반격 처치도 센다
            foreach (var e in ev)
            {
                if (e.k == "dmg" && e.b == 0) { dealt += e.v; r.maxHit = Math.Max(r.maxHit, e.v); }
                if (e.k == "kill")
                {
                    kills++; r.maxOverkill = Math.Max(r.maxOverkill, e.v);
                    if (e.t != null && Rules.MON.TryGetValue(e.t, out var md) && md.boss) { r.bosses++; if (e.b > 0) r.perfBoss = true; }
                }
            }
            if (player)
            {
                r.maxTurnDmg = Math.Max(r.maxTurnDmg, dealt); r.maxTurnKills = Math.Max(r.maxTurnKills, kills);
                if (S.skillOn != null) r.skills++;
            }
            else
            {
                foreach (var e in ev) { if (e.k == "hit" && e.v > 0) r.floorHurt = true; if (e.k == "revive") r.revived = true; }
                if (S.hp == 1) r.hp1 = true;
            }
            foreach (var id in S.relics) { var d = Rel(id); if (d != null && d.rar < 3 && !r.relics.Contains(id)) r.relics.Add(id); }
            r.legendMax = Math.Max(r.legendMax, S.relics.Count(id => Rel(id)?.rar == 2));
        }
        public static void FloorStart(RunStats r) { if (r != null) r.floorHurt = false; }
        public static void FloorClear(State S, RunStats r)
        {
            if (S == null || r == null || r.floorHurt || S.hp <= 0) return;
            r.flawless = true; if (Rules.Stage(S.stage).boss != null && Rules.MON[Rules.Stage(S.stage).boss].boss) r.flawlessBoss = true;   // 엘리트 층 제외
        }

        // 런 정산: 평생 기록에 합친다 (MetaRules.CommitRun 다음, 같은 저장 안에서)
        public static void EndRun(MetaData d, State S, RunStats r, bool win, int earned)
        {
            var st = d.st; if (S == null) return;
            st.perfects += S.perfects; st.kills += S.kills; st.bestChain = Math.Max(st.bestChain, S.pbest); st.bestSettle = Math.Max(st.bestSettle, earned);
            if (win && S.ch != null && Rules.CHARS.ContainsKey(S.ch) && !st.winChars.Contains(S.ch)) st.winChars.Add(S.ch);
            if (r == null) return;
            st.bosses += r.bosses; st.skills += r.skills; st.maxHit = Math.Max(st.maxHit, r.maxHit);
            foreach (var h in r.hands) if (!st.hands.Contains(h)) st.hands.Add(h);
            foreach (var x in r.relics) if (!st.relics.Contains(x)) st.relics.Add(x);
        }

        // 새로 해금된 업적을 d.ach에 넣고 돌려준다 (저장은 부른 쪽)
        public static List<AchDef> Check(MetaData d, State S = null, RunStats r = null, bool live = false, bool over = false, bool win = false)
        {
            var got = new List<AchDef>(); var c = new Ctx { d = d, S = S, r = r, live = live, over = over, win = win };
            foreach (var a in list) if (!d.ach.Contains(a.id) && a.ok(c)) { d.ach.Add(a.id); got.Add(a); }
            return got;
        }
        public static (int cur, int goal)? Progress(MetaData d, AchDef a) => a.prog == null ? ((int, int)?)null : a.prog(new Ctx { d = d });
        public static int Unlocked(MetaData d) => list.Count(a => d.ach.Contains(a.id));

        // 저장 정리 (MetaRules.Migrate가 부른다)
        public static void Clean(MetaData d)
        {
            var o = new List<string>(); if (d.ach != null) foreach (var id in d.ach) if (id != null && byId.ContainsKey(id) && !o.Contains(id)) o.Add(id); d.ach = o;
            if (d.st == null) d.st = new AchStats();
            var s = d.st;
            s.perfects = Math.Max(0, s.perfects); s.kills = Math.Max(0, s.kills); s.bosses = Math.Max(0, s.bosses); s.skills = Math.Max(0, s.skills);
            s.bestChain = Math.Max(0, s.bestChain); s.maxHit = Math.Max(0, s.maxHit); s.bestSettle = Math.Max(0, s.bestSettle);
            s.hands = Uniq(s.hands, h => Array.IndexOf(Hands8, h) >= 0);
            s.relics = Uniq(s.relics, x => Rel(x) != null);
            s.winChars = Uniq(s.winChars, x => Rules.CHARS.ContainsKey(x));
            if (d.ember != null) foreach (var e in d.ember) if (e != null && Rules.CHARS.ContainsKey(e.ch) && !s.winChars.Contains(e.ch)) s.winChars.Add(e.ch);   // v3 저장: 불씨 기록은 그 캐릭터로 이긴 적이 있다는 뜻
        }
        static List<string> Uniq(List<string> l, Func<string, bool> ok) { var o = new List<string>(); if (l != null) foreach (var s in l) if (s != null && ok(s) && !o.Contains(s)) o.Add(s); return o; }
    }
}
