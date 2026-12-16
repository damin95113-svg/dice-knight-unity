// 주사위 기사 규칙 코어. UnityEngine 의존 없음 — 웹 프로토타입(../dice-knight/index.html의 logic 스크립트)을 1:1 이식.
// RulesTest(Editor)가 assert와 밸런스 봇으로 검증한다. 연출 레이어는 State를 읽고 Ev 목록을 재생만 한다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public class MonDef
    {
        public string id, name, desc;
        public int hp, atk, every, cost, armor, heal;
        public bool rune, back, reinfOnly, hex, boom, boss;
        public string split, summon;
    }

    // 캐릭터 특성 (design/gdd/meta-progression.md §5). relic: 고유 시작 유물(시작 유물 선택 생략), storm: 트리플이면 턴당 1회 모든 앞줄에 전체 주사위 합의 절반
    public class CharDef { public string id, name, line, desc, relic; public int hp, dice = 3, rerolls, cost; public double pair, triple; public bool pierce, storm; public uint color = 0xe8c26a; }

    // 면 각인 (§4): forge 벼림 / shield 방패 / key 열쇠, lv 1~2
    public class Mark { public string type; public int lv; }
    // 대장간에서 정한 출정 구성. 기본값 = 웹판과 같은 6/6/6·각인 없음·견습 기사
    public class Loadout { public int[] faces = { 6, 6, 6 }; public Mark[][] marks; public string ch = "knight"; }

    public class StageDef { public int cols, rows, budget, start, every; public string[] pool; public string boss; }
    public class RelicDef { public string id, name, desc; public uint color; }

    public class Mon { public string t; public int hp, max, atk, every, cd, armor, heal, rune; public bool noScrap; public MonDef Def => Rules.MON[t]; }

    // v = 눈(1~6), face = 굴려서 나온 면 번호(0~5, 눈-1), mark = 그 면의 각인(없으면 null)
    public class Die { public int v; public int at = Rules.Tray; public bool locked, curse; public Mark mark; }

    // 연출 레이어가 순서대로 재생하는 결과 이벤트 (k: dmg/armor/rune/runebreak/kill/split/charge/heal/hit/hex/boom/summon/drop/freeze)
    public struct Ev { public string k; public int c, v, b; public string t; }

    public struct Power { public int val; public string tag; public double mult; }

    public class State
    {
        public string ch = "knight";
        public int[] faces = { 6, 6, 6 };   // 주사위별 해금 면 수 (1..n의 눈만 나온다)
        public Mark[][] marks = new Mark[3][]; // 주사위별 면 각인 [die][face 0..5]
        public int scrap;                      // 이번 런에서 번 쇠조각 (런이 끝날 때 정산)
        public bool stormUsed;
        public int seed, stage, hp, max, turn, rerolls, block, rows, bossCol = -1, kills, charge, curse, reinfEvery, reinfCd;
        public bool freeze;
        public List<string> relics = new List<string>();
        public List<Die> dice = new List<Die>();
        public List<List<Mon>> cols = new List<List<Mon>>();
        public List<string> reinf = new List<string>();
    }

    public static class Rules
    {
        public const int Tray = -1, Def = -2;
        public const int MaxRelics = 6, KillsPerCharge = 3, MaxCharge = 3;
        // 캐릭터 (허브에서 해금). 수치·목록은 design/gdd/meta-progression.md 기준으로 채운다. knight = 웹판 기본 캐릭터.
        public static readonly Dictionary<string, CharDef> CHARS = new Dictionary<string, CharDef>
        {
            ["knight"] = new CharDef { id = "knight", name = "견습 기사", line = "한 줄을 꿰뚫는 창.", hp = 50, rerolls = 2, pair = 1.5, triple = 3, pierce = true, cost = 0, color = 0xe8c26a, desc = "관통: 트리플 공격의 남는 피해가 뒤의 적에게 이어진다" },
            ["gambler"] = new CharDef { id = "gambler", name = "도박사", line = "한 번만 더. 딱 한 번만.", hp = 40, rerolls = 3, pair = 1.5, triple = 4, cost = 80, color = 0xffc94a, desc = "리롤 3회, 트리플 ×4. 관통 없음" },
            ["hunter"] = new CharDef { id = "hunter", name = "사냥꾼", line = "한 놈에 한 발.", hp = 45, rerolls = 2, pair = 1.5, triple = 3, relic = "hmark", cost = 80, color = 0x6fdc8c, desc = "사냥꾼의 표식: 공격칸에 혼자 놓인 주사위는 기본 합 +3" },
            ["storm"] = new CharDef { id = "storm", name = "폭풍술사", line = "셋이 모이면 하늘이 연다.", hp = 45, rerolls = 2, pair = 1.5, triple = 2, storm = true, cost = 120, color = 0x6cc4ff, desc = "폭풍: 어느 칸이든 트리플이면 턴당 1회, 모든 앞줄에 전체 주사위 합의 절반" },
        };
        public static readonly string[] CharOrder = { "knight", "gambler", "hunter", "storm" };
        public static CharDef Ch(State S) => CHARS[S.ch];
        // 쇠조각 (§2)
        public const int ScrapKill = 1, ScrapBoss = 40, ScrapMin = 15;
        public static int ScrapFloor(int stage) => 5 * (stage + 1);
        public static int ScrapSettle(State S) => Math.Max(ScrapMin, S.scrap);
        public static readonly int[] FaceCost = { 0, 0, 0, 0, 15, 35, 60 }; // [새길 눈]
        public const int MarkCost = 25, MarkUpCost = 50, BlueprintCost = 40, MaxMarksPerDie = 2;

        public static readonly Dictionary<string, MonDef> MON = new Dictionary<string, MonDef>();
        static void M(MonDef d) => MON[d.id] = d;
        static Rules()
        {
            M(new MonDef { id = "slime", name = "슬라임", hp = 9, atk = 3, every = 3, cost = 2, desc = "기본 적. 무난하게 3턴마다 공격." });
            M(new MonDef { id = "bat", name = "박쥐", hp = 6, atk = 2, every = 2, cost = 1, desc = "약하지만 2턴마다 문다." });
            M(new MonDef { id = "goblin", name = "고블린", hp = 13, atk = 5, every = 3, cost = 3, desc = "체력과 공격이 균형 잡힌 보병." });
            M(new MonDef { id = "imp", name = "돌격 임프", hp = 5, atk = 4, every = 1, cost = 2, reinfOnly = true, desc = "체력이 낮은 대신 매 턴 공격한다. 증원으로 떨어져 바로 다음 턴에 덤빈다." });
            M(new MonDef { id = "skel", name = "해골 방패병", hp = 14, atk = 4, every = 3, armor = 3, cost = 4, desc = "방어도 3: 맞을 때마다 피해 3 감소. 주사위를 모아 큰 한 방으로 뚫자." });
            M(new MonDef { id = "rune", name = "룬 골렘", hp = 16, atk = 6, every = 3, rune = true, cost = 5, desc = "룬 보호막: 표시된 눈의 주사위가 그 열에 있어야 피해가 들어간다. 행동할 때마다 룬이 새로 생긴다." });
            M(new MonDef { id = "split", name = "분열 슬라임", hp = 14, atk = 3, every = 3, split = "slimelet", cost = 4, desc = "쓰러지면 꼬마 슬라임 2마리로 갈라져 앞 타일로 떨어진다." });
            M(new MonDef { id = "slimelet", name = "꼬마 슬라임", hp = 5, atk = 2, every = 2, cost = 0, desc = "분열 슬라임의 조각." });
            M(new MonDef { id = "orc", name = "오크", hp = 24, atk = 11, every = 5, cost = 6, desc = "느리지만 한 방이 크다. 5턴째에 맞춰 방어하자." });
            M(new MonDef { id = "priest", name = "사제", hp = 10, atk = 0, every = 3, heal = 6, cost = 4, back = true, desc = "공격 대신 앞줄 적 전체를 회복한다. 시작할 때는 뒤에 숨는다." });
            M(new MonDef { id = "hexer", name = "저주술사", hp = 11, atk = 2, every = 3, hex = true, cost = 4, back = true, desc = "행동하면 다음 턴 주사위 하나를 1로 저주한다(다시 굴릴 수 없음)." });
            M(new MonDef { id = "bomb", name = "폭탄벌레", hp = 8, atk = 14, every = 4, boom = true, cost = 4, desc = "4턴 뒤 크게 터지고 사라진다. 터지기 전에 잡거나 막자." });
            M(new MonDef { id = "lich", name = "리치 왕", hp = 150, atk = 10, every = 3, summon = "skel", boss = true, cost = 0, desc = "보스. 공격할 때마다 해골 방패병을 소환한다." });
        }

        // 맵 생성 규칙: 열×행 타일 격자, 예산만큼 뽑아 start마리 시작 배치, 나머지는 every턴마다 증원
        public static readonly StageDef[] STAGES =
        {
            new StageDef { cols = 3, rows = 3, budget = 18, start = 5, every = 3, pool = new[] { "slime", "bat", "goblin", "imp" } },
            new StageDef { cols = 3, rows = 3, budget = 28, start = 7, every = 3, pool = new[] { "slime", "bat", "goblin", "imp", "skel", "rune" } },
            new StageDef { cols = 4, rows = 4, budget = 40, start = 8, every = 2, pool = new[] { "bat", "goblin", "imp", "skel", "rune", "split", "priest", "orc" } },
            new StageDef { cols = 4, rows = 4, budget = 50, start = 9, every = 2, pool = new[] { "goblin", "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" } },
            new StageDef { cols = 5, rows = 4, budget = 64, start = 11, every = 2, pool = new[] { "goblin", "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" } },
            new StageDef { cols = 5, rows = 4, budget = 46, start = 9, every = 2, pool = new[] { "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" }, boss = "lich" },
        };

        public static readonly string[] MAP_RULES =
        {
            "빈 앞줄 타일이 남아 있는 동안은 앞줄에 설 수 있는 몬스터만 뽑는다.",
            "몬스터는 규칙을 지키는 열 중 몬스터가 가장 적은 열에 놓인다(동률은 무작위).",
            "타일은 앞줄 위로 1~2층은 2단, 3~6층은 3단까지만 쌓인다.",
            "사제·저주술사는 시작 때 맨 앞 타일에 설 수 없다.",
            "돌격 임프는 증원으로만 떨어진다.",
            "분열 조각은 그 열 맨 앞으로 들어온다(열이 차면 들어갈 수 있는 만큼).",
            "폭탄벌레는 다른 폭탄벌레 바로 뒤에 놓이지 않는다. 한 열에 오크는 1마리까지.",
            "보스 열에는 보스만 선다.",
            "앞 몬스터가 쓰러지면 뒤 몬스터가 한 칸씩 떨어진다. 앞줄만 행동 대기가 줄어든다.",
            "남은 몬스터는 증원 주기마다 1마리씩 가장 빈 열 맨 뒤로 떨어진다. 판이 비면 바로.",
        };

        public static readonly RelicDef[] RELICS =
        {
            new RelicDef { id = "echo", name = "메아리 종", color = 0x7fd1ff, desc = "턴마다 굴린 주사위 총합의 절반을 모든 앞줄 적에게" },
            new RelicDef { id = "mirror", name = "쌍둥이 거울", color = 0xc9a7ff, desc = "페어 배수 +0.5 (×2)" },
            new RelicDef { id = "crown", name = "삼위 왕관", color = 0xffc94a, desc = "트리플 배수 +1 (×4)" },
            new RelicDef { id = "weight", name = "납 추", color = 0xb0b8c4, desc = "다시 굴리기 턴당 +1회" },
            new RelicDef { id = "fourth", name = "네 번째 주사위", color = 0xf6ecd6, desc = "매 턴 주사위 4개" },
            new RelicDef { id = "thorns", name = "가시 갑옷", color = 0x8fd16a, desc = "공격받을 때마다 그 적에게 4 피해" },
            new RelicDef { id = "iron", name = "철 방패", color = 0x6cc4ff, desc = "매 턴 방어 4를 갖고 시작" },
            new RelicDef { id = "fang", name = "흡혈 송곳니", color = 0xff6b6b, desc = "적을 처치할 때마다 체력 3 회복" },
            new RelicDef { id = "odd", name = "홀수 부적", color = 0xff9f43, desc = "공격에 쓴 홀수 눈 주사위마다 +2 피해" },
            new RelicDef { id = "six", name = "육면 인장", color = 0xffd76e, desc = "공격에 쓴 6 주사위마다 +4 피해" },
            new RelicDef { id = "glass", name = "모래시계", color = 0xe0c48c, desc = "층 시작 시 배치된 적의 행동 대기 +2턴" },
            new RelicDef { id = "hammer", name = "거인의 망치", color = 0xd08b5b, desc = "열에 혼자 놓인 공격 주사위는 ×2" },
            new RelicDef { id = "grail", name = "생명의 성배", color = 0xff8fb1, desc = "최대 체력 +15, 즉시 15 회복" },
            new RelicDef { id = "arrow", name = "관통 화살촉", color = 0x9ad0c2, desc = "적의 방어도 무시" },
        };
        // 캐릭터 고유 유물 (제안 목록에는 안 나온다)
        public static readonly RelicDef[] UNIQUE =
        {
            new RelicDef { id = "hmark", name = "사냥꾼의 표식", color = 0x6fdc8c, desc = "공격칸에 혼자 놓인 주사위는 기본 합 +3" },
        };
        public static RelicDef Relic(string id) => RELICS.Concat(UNIQUE).First(r => r.id == id);

        // JS Math.round 와 같게 (반올림 .5는 위로). C# Math.Round는 짝수 반올림이라 쓰지 않는다.
        public static int JsRound(double x) => (int)Math.Floor(x + 0.5);

        // mulberry32 — 웹판과 같은 수열 (unchecked 32비트)
        public static double Rnd(State S)
        {
            unchecked
            {
                S.seed = S.seed + 0x6D2B79F5;
                uint t = (uint)S.seed;
                t = (t ^ (t >> 15)) * (1u | t);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public static int D6(State S) => 1 + (int)Math.Floor(Rnd(S) * 6);
        static T PickR<T>(State S, IList<T> a) => a[(int)Math.Floor(Rnd(S) * a.Count)];
        public static bool Has(State S, string id) => S.relics.Contains(id);

        public static Mon Mk(string t, int s, State S)
        {
            var m = MON[t]; double k = 1 + .2 * s; int hp = JsRound(m.hp * k);
            return new Mon { t = t, hp = hp, max = hp, atk = JsRound(m.atk * (1 + .15 * s)), every = m.every, cd = m.every, armor = m.armor, heal = m.heal > 0 ? JsRound(m.heal * k) : 0, rune = m.rune ? (S != null ? RuneRoll(S) : 3) : 0 };
        }

        // faces: 주사위별 해금 면 (null = 모두 1~6, 웹판과 같은 수열). 고유 유물은 시작 시 장착
        // lo = 출정 구성 (null = 6/6/6, 각인 없음, 견습 기사 → 웹판과 같은 시드 결과). 고유 유물은 시작 시 장착
        public static State NewGame(int seed, Loadout lo = null)
        {
            lo = lo ?? new Loadout(); var c = CHARS[lo.ch]; var S = new State { seed = seed, ch = lo.ch, hp = c.hp, max = c.hp };
            S.faces = (int[])lo.faces.Clone();
            S.marks = new Mark[S.faces.Length][];
            for (int i = 0; i < S.faces.Length; i++) S.marks[i] = lo.marks != null && i < lo.marks.Length && lo.marks[i] != null ? lo.marks[i].Select(m => m == null ? null : new Mark { type = m.type, lv = m.lv }).ToArray() : new Mark[6];
            if (c.relic != null) PickRelic(S, c.relic);
            StartStage(S); return S;
        }
        public static int MinFaces(State S) => S.faces.Min();
        // 룬 숫자: 모든 주사위가 낼 수 있는 눈 안에서 (6/6/6이면 D6와 같은 난수 → 웹판과 동일)
        public static int RuneRoll(State S) => 1 + (int)Math.Floor(Rnd(S) * MinFaces(S));
        public static int FacesOf(State S, int i) => i < S.faces.Length ? S.faces[i] : S.faces.Max(); // 네 번째 주사위 = 가장 많이 해금된 것과 같은 면 수
        public static Mark MarkOf(State S, int i, int face) => i < S.marks.Length && S.marks[i] != null ? S.marks[i][face] : null;
        // 해금된 면 중 균등. 6면이면 D6과 같은 난수 소비 → 웹판 패리티 유지
        public static void RollDie(State S, int i, Die d) { int face = (int)Math.Floor(Rnd(S) * FacesOf(S, i)); d.v = face + 1; d.mark = MarkOf(S, i, face); }

        public static bool CanPlace(State S, int c, string t, bool init)
        {
            var col = S.cols[c]; var d = MON[t];
            if (col.Count >= S.rows || c == S.bossCol) return false;
            if (init && ((d.back && col.Count == 0) || d.reinfOnly)) return false;
            if (t == "bomb" && col.Count > 0 && col[col.Count - 1].t == "bomb") return false;
            if (t == "orc" && col.Any(m => m.t == "orc")) return false;
            return true;
        }

        public static int SlotFor(State S, string t, bool init)
        {
            var ok = Enumerable.Range(0, S.cols.Count).Where(c => CanPlace(S, c, t, init)).ToList();
            if (ok.Count == 0) return -1;
            int m = ok.Min(c => S.cols[c].Count);
            return PickR(S, ok.Where(c => S.cols[c].Count == m).ToList());
        }

        public static void StartStage(State S)
        {
            var G = STAGES[S.stage]; S.rows = G.rows; S.cols = new List<List<Mon>>(); for (int i = 0; i < G.cols; i++) S.cols.Add(new List<Mon>());
            S.bossCol = -1; S.reinf = new List<string>();
            if (G.boss != null) { S.bossCol = G.cols >> 1; S.cols[S.bossCol].Add(Mk(G.boss, S.stage, S)); }
            int b = G.budget, placed = 0;
            for (; ; )
            {
                bool front = placed < G.start && S.cols.Where((c, i) => i != S.bossCol && c.Count == 0).Any();
                var opts = G.pool.Where(t => MON[t].cost <= b && !(front && (MON[t].back || MON[t].reinfOnly))).ToList();
                if (opts.Count == 0) opts = G.pool.Where(t => MON[t].cost <= b).ToList();
                if (opts.Count == 0) break;
                string pick = PickR(S, opts); b -= MON[pick].cost;
                int c2 = placed < G.start ? SlotFor(S, pick, true) : -1;
                if (c2 < 0) S.reinf.Add(pick); else { S.cols[c2].Add(Mk(pick, S.stage, S)); placed++; }
            }
            if (Has(S, "glass")) foreach (var col in S.cols) foreach (var m in col) m.cd += 2;
            S.reinfEvery = S.reinfCd = G.every; S.freeze = false; S.curse = 0; S.turn = 0; StartTurn(S);
        }

        // 저주받은 주사위는 1로 고정되어 다시 굴릴 수 없다
        public static void StartTurn(State S)
        {
            S.turn++; S.stormUsed = false; int n = Ch(S).dice + (Has(S, "fourth") ? 1 : 0);
            S.dice = new List<Die>();
            for (int i = 0; i < n; i++) { if (i < S.curse) S.dice.Add(new Die { v = 1, locked = true, curse = true }); else { var d = new Die(); RollDie(S, i, d); S.dice.Add(d); } }
            S.curse = 0; S.rerolls = Ch(S).rerolls + (Has(S, "weight") ? 1 : 0); S.block = Has(S, "iron") ? 4 : 0;
        }

        public static bool CanReroll(Die d) => d.at == Tray && !d.locked && !d.curse;

        // 다시 굴린 주사위 번호 목록 (null = 리롤 불가). 연출 레이어는 물리 결과로 값을 덮어쓴다.
        public static List<int> Reroll(State S)
        {
            if (S.rerolls < 1) return null; S.rerolls--;
            var o = new List<int>();
            for (int i = 0; i < S.dice.Count; i++) if (CanReroll(S.dice[i])) { RollDie(S, i, S.dice[i]); o.Add(i); }
            return o;
        }

        // D3 스트레이트: 한 칸의 서로 다른 연속 눈 3개 이상 ×2 (관통 없음, 방어칸도). 끄려면 StraightOn = false
        public static bool StraightOn = true; public static double StraightMult = 2;
        static int RunLen(List<int> vals)
        {
            int best = 0, run = 0, prev = -9;
            foreach (var v in vals.Distinct().OrderBy(x => x)) { run = v == prev + 1 ? run + 1 : 1; prev = v; if (run > best) best = run; }
            return best;
        }
        public static Power Combo(State S, List<int> vals, bool atk)
        {
            int n = vals.Count == 0 ? 0 : vals.GroupBy(v => v).Max(g => g.Count());
            // 여러 콤보가 성립하면 배수가 가장 큰 하나 (트리플 > 스트레이트 > 페어), 같으면 스트레이트로 표기 (game-concept D3)
            var best = new Power { tag = "", mult = 1 };
            if (n == 2) best = new Power { tag = "페어", mult = Ch(S).pair + (Has(S, "mirror") ? .5 : 0) };
            if (StraightOn && RunLen(vals) >= 3 && StraightMult >= best.mult) best = new Power { tag = "스트레이트", mult = StraightMult };
            if (n >= 3) { var t = new Power { tag = "트리플", mult = Ch(S).triple + (Has(S, "crown") ? 1 : 0) }; if (t.mult >= best.mult) best = t; } // 트리플+스트레이트 동시 성립은 주사위 5개부터라 없다
            if (best.tag == "" && atk && vals.Count == 1 && Has(S, "hammer")) best = new Power { tag = "망치", mult = 2 };
            return best;
        }

        public static List<int> ValsAt(State S, int at) => S.dice.Where(d => d.at == at).Select(d => d.v).ToList();

        // at: 열 번호 또는 Def. 같은 칸 안의 주사위끼리 페어/트리플 판정
        public static Power PowerAt(State S, int at)
        {
            var vals = ValsAt(S, at);
            if (vals.Count == 0) return new Power { val = 0, tag = "", mult = 1 };
            bool atk = at != Def; var c = Combo(S, vals, atk); int bse = 0, n = 0; bool key2 = false;
            foreach (var d in S.dice)
            {
                if (d.at != at) continue; n++; int v = d.v; var mk = d.mark;
                if (mk != null && mk.type == "shield" && !atk) v = v * 2 + (mk.lv >= 2 ? 2 : 0);   // 방패: 방어칸에서 2배
                if (mk != null && mk.type == "forge") v += mk.lv;                                  // 벼림: +1/+2
                if (mk != null && mk.type == "key" && mk.lv >= 2) key2 = true;
                bse += v;
                if (atk) { if (Has(S, "odd") && d.v % 2 == 1) bse += 2; if (Has(S, "six") && d.v == 6) bse += 4; }
            }
            if (atk && n == 1 && Has(S, "hmark")) bse += 3;                                        // 사냥꾼의 표식
            if (atk && key2 && at >= 0 && at < S.cols.Count && S.cols[at].Count > 0 && S.cols[at][0].rune > 0) bse += 4; // 열쇠 Lv2: 룬을 깨는 공격 +4
            c.val = JsRound(bse * c.mult); return c;
        }

        public static int ArmorOf(State S, Mon m) => Has(S, "arrow") ? 0 : m.armor;

        // vals: 이 공격에 쓰인 주사위 눈 (룬 판정용, 유물 피해는 빈 목록)
        // 이 칸에 룬을 맞출 주사위가 있나 (같은 눈 또는 열쇠 각인)
        public static bool RuneOk(State S, int c, int rune) => S.dice.Any(d => d.at == c && (d.v == rune || d.mark != null && d.mark.type == "key"));

        public static void Hit(State S, int c, int dmg, bool pierce, List<Ev> ev, List<int> vals = null, bool key = false)
        {
            vals = vals ?? new List<int>(); var col = S.cols[c];
            while (dmg > 0 && col.Count > 0)
            {
                var m = col[0];
                if (m.rune > 0) { if (!vals.Contains(m.rune) && !key) { ev.Add(new Ev { k = "rune", c = c }); return; } m.rune = 0; ev.Add(new Ev { k = "runebreak", c = c }); }
                int d = Math.Max(0, dmg - ArmorOf(S, m));
                if (d == 0) { ev.Add(new Ev { k = "armor", c = c }); return; }
                ev.Add(new Ev { k = "dmg", c = c, v = d });
                if (d < m.hp) { m.hp -= d; return; }
                dmg = d - m.hp; m.hp = 0; col.RemoveAt(0); ev.Add(new Ev { k = "kill", c = c, t = m.t });
                if (MON[m.t].boss) S.scrap += ScrapBoss; else if (!m.noScrap) S.scrap += ScrapKill;
                var sp = MON[m.t].split; if (sp != null) { for (int k = 0; k < 2 && col.Count < S.rows; k++) { var piece = Mk(sp, S.stage, S); piece.noScrap = true; col.Insert(0, piece); } ev.Add(new Ev { k = "split", c = c }); }
                if (++S.kills % KillsPerCharge == 0 && S.charge < MaxCharge) { S.charge++; ev.Add(new Ev { k = "charge" }); }
                if (Has(S, "fang")) S.hp = Math.Min(S.max, S.hp + 3);
                if (!pierce) return;
            }
        }

        public static List<Ev> ResolvePlayer(State S)
        {
            var ev = new List<Ev>(); var dp = PowerAt(S, Def); S.block += dp.val;
            bool tripled = dp.tag == "트리플";
            for (int c = 0; c < S.cols.Count; c++)
            {
                var p = PowerAt(S, c); if (p.tag == "트리플") tripled = true;
                if (p.val > 0) Hit(S, c, p.val, Ch(S).pierce && p.tag == "트리플", ev, ValsAt(S, c), S.dice.Any(d => d.at == c && d.mark != null && d.mark.type == "key"));
            }
            int half = S.dice.Sum(d => d.v) / 2;
            // 폭풍술사: 어느 칸이든(방어칸 포함) 트리플이면 턴당 1회 모든 앞줄에 전체 눈 합의 절반 (유물 피해 취급: 룬 못 뚫음). Ev k="wave"
            if (Ch(S).storm && tripled && !S.stormUsed) { S.stormUsed = true; ev.Add(new Ev { k = "wave", v = half }); for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) Hit(S, c, half, false, ev); }
            if (Has(S, "echo")) { ev.Add(new Ev { k = "echo", v = half }); for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) Hit(S, c, half, false, ev); }
            return ev;
        }

        public static bool DropReinf(State S, List<Ev> ev)
        {
            if (S.reinf.Count == 0) return false; int c = SlotFor(S, S.reinf[0], false); if (c < 0) return false;
            var t = S.reinf[0]; S.reinf.RemoveAt(0); S.cols[c].Add(Mk(t, S.stage, S)); ev.Add(new Ev { k = "drop", c = c, t = t }); return true;
        }

        // 빙결: 3킬마다 1충전. 켜고 턴을 끝내면 이번 적 턴이 통째로 멈춘다
        public static bool ToggleFreeze(State S) { if (S.freeze) S.freeze = false; else if (S.charge > 0) S.freeze = true; return S.freeze; }

        public static List<Ev> ResolveEnemies(State S)
        {
            var ev = new List<Ev>();
            if (S.freeze) { S.freeze = false; S.charge--; ev.Add(new Ev { k = "freeze" }); }
            else
            {
                for (int c = 0; c < S.cols.Count; c++)
                {
                    var col = S.cols[c]; if (col.Count == 0) continue; var m = col[0];
                    if (--m.cd > 0) continue; m.cd = m.every; var T = MON[m.t];
                    if (m.heal > 0) { foreach (var o in S.cols) if (o.Count > 0) o[0].hp = Math.Min(o[0].max, o[0].hp + m.heal); ev.Add(new Ev { k = "heal", c = c, v = m.heal }); }
                    if (m.atk > 0) { int b = Math.Min(S.block, m.atk); S.block -= b; S.hp -= m.atk - b; ev.Add(new Ev { k = "hit", c = c, v = m.atk - b, b = b, t = m.t }); if (Has(S, "thorns")) Hit(S, c, 4, false, ev); }
                    if (T.rune) m.rune = RuneRoll(S); // 다시 생길 때도 지금 나올 수 있는 눈 안에서
                    if (T.hex) { S.curse = Math.Min(S.curse + 1, 2); ev.Add(new Ev { k = "hex", c = c }); }
                    if (T.boom && col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "boom", c = c }); }
                    if (T.summon != null) { int o2 = SlotFor(S, T.summon, false); if (o2 >= 0) { var sm = Mk(T.summon, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, t = T.summon }); } }
                }
                if (--S.reinfCd <= 0) { S.reinfCd = S.reinfEvery; DropReinf(S, ev); }
            }
            if (S.cols.All(c => c.Count == 0)) for (int i = 0; i < S.cols.Count; i++) DropReinf(S, ev);
            return ev;
        }

        public static bool Cleared(State S) => S.reinf.Count == 0 && S.cols.All(c => c.Count == 0);

        // 그 열 공격이 앞 적에게 실제로 줄 피해 (방어도·룬 반영)
        public static int ProjDmg(State S, int c)
        {
            if (S.cols[c].Count == 0) return 0; var m = S.cols[c][0]; var p = PowerAt(S, c);
            if (p.val == 0) return 0; if (m.rune > 0 && !RuneOk(S, c, m.rune)) return 0;
            return Math.Max(0, p.val - ArmorOf(S, m));
        }
        public static bool RuneBlocked(State S, int c) => S.cols[c].Count > 0 && S.cols[c][0].rune > 0 && S.dice.Any(d => d.at == c) && !RuneOk(S, c, S.cols[c][0].rune);

        // 이번 적 턴에 실제로 들어올 공격 합 (현재 배치로 처치될 적 제외, 빙결 중이면 0)
        public static int Threat(State S)
        {
            if (S.freeze) return 0; int a = 0;
            for (int c = 0; c < S.cols.Count; c++) { if (S.cols[c].Count == 0) continue; var m = S.cols[c][0]; if (m.cd != 1 || m.atk == 0) continue; if (ProjDmg(S, c) < m.hp) a += m.atk; }
            return a;
        }

        public static List<RelicDef> Offer(State S)
        {
            // 6의 눈이 없으면 육면 인장 제외
            var pool = RELICS.Where(r => !Has(S, r.id) && !(r.id == "six" && S.faces.Max() < 6)).ToList(); var o = new List<RelicDef>();
            while (o.Count < 3 && pool.Count > 0) { int i = (int)Math.Floor(Rnd(S) * pool.Count); o.Add(pool[i]); pool.RemoveAt(i); }
            return o;
        }
        public static void PickRelic(State S, string id) { S.relics.Add(id); if (id == "grail") { S.max += 15; S.hp += 15; } }
        public static int RestAmt(State S) => JsRound(S.max * .4);
        public static void Rest(State S) { S.hp = Math.Min(S.max, S.hp + RestAmt(S)); }
        // 층 돌파 쇠조각(1~5층)을 더하고 다음 층
        public static void NextStage(State S) { S.scrap += ScrapFloor(S.stage); S.stage++; StartStage(S); }
    }
}
