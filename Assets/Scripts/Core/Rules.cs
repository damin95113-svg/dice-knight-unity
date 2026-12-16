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
        public string jinx;   // 흑마법 계열 디버프: "seal" 리롤 봉인, "pair" 페어 배수 −0.5 (살아 있는 동안)
        // 3막 확장 (design/three-acts.md): 뒷줄에서도 쏨 / 주사위 n개 이상 공격 회피 / 양옆 방어도 / 안 맞으면 공격 증가 / 이 눈 초과가 섞이면 통과 / 방어칸 잠금 / 보스: 봉인↔무딤 책, 금지된 눈
        public bool ranged, lockDef, tome, ban; public int dodge, guard, grow, maxFace, summonMax;
        // 묶음 1217b: 도발(다른 열 주사위 피해 절반) / 천상 보호막(첫 피해 무효) / 깨지는 갑옷 / 행동하면 가장 큰 주사위 잠금
        public bool taunt, divine, brittle, bind;
    }

    // 캐릭터 특성 (design/gdd/meta-progression.md §5). relic: 고유 시작 유물(시작 유물 선택 생략), storm: 트리플이면 턴당 1회 모든 앞줄에 전체 주사위 합의 절반
    public class CharDef { public string id, name, line, desc, relic; public int hp, dice = 3, rerolls, cost; public double pair, triple; public bool pierce, storm; public uint color = 0xe8c26a; public string skill = "freeze"; }

    // 면 각인 (§4): forge 벼림 / shield 방패 / key 열쇠, lv 1~2
    public class Mark { public string type; public int lv; }
    // 대장간에서 정한 출정 구성. 기본값 = 웹판과 같은 6/6/6·각인 없음·견습 기사
    public class Loadout { public int[] faces = { 6, 6, 6 }; public Mark[][] marks; public string ch = "knight"; }

    public class StageDef { public int cols, rows, budget, start, every, wide;   // wide: 동시에 몬스터가 서는 열 수 상한 (0 = 제한 없음)
        public string[] pool; public string boss; }
    public class RelicDef { public string id, name, desc; public uint color; }

    public class Mon { public string t; public int hp, max, atk, every, cd, armor, heal, rune, ban, mode, grown; public bool noScrap, hurt, rage, shield; public MonDef Def => Rules.MON[t]; }

    // v = 눈(1~6), face = 굴려서 나온 면 번호(0~5, 눈-1), mark = 그 면의 각인(없으면 null)
    // bonus = 증강으로 더해진 주사위 (다른 색), shadow = 그림자 눈
    public class Die { public int v; public int at = Rules.Tray; public bool locked, curse, bonus, shadow, bound; public string kind; public Mark mark; }   // kind: 임시 주사위 종류 (null = 보통), bound: 잠금 (CanUse)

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
        public int keep, carry, loot;          // carry: 모래주머니 이월 방어, loot: 전리품 주머니 다음 턴 주사위
        public int keepUnused;                       // 쌈지: 다음 턴에 그대로 돌아올 눈 (0 = 없음)
        public int seed, stage, hp, max, turn, rerolls, block, rows, bossCol = -1, kills, charge, curse, reinfEvery, reinfCd;
        public bool seal, dull, defLock, noDef;  // 턴 시작 스냅샷: 리롤 봉인, 페어 무딤 / 다음 턴 방어칸 잠금, 이번 턴 잠김
        public bool freeze;                    // 스킬 장전 (캐릭터 skill: freeze/confuse/heal). 이름은 웹판 빙결에서 왔다
        public string tdie; public int tturns; public bool rewound, bind;   // 임시 주사위 (동시에 1개) / 되감기 사용 / 다음 턴 잠금 예약
        public bool[] taunt;                   // 턴 시작 스냅샷: 그 열 앞줄이 도발꾼
        public List<string> tossed = new List<string>();   // 버린 유물 (제안 제외)
        public bool[] hold;                    // 열 앞 적이 쓰러진 뒤 뒤 적이 위층에서 쉬는 중 (적 턴 끝에 내려온다)
        public List<string> relics = new List<string>();
        public List<string> boons = new List<string>();   // 막간 보상 (유물 칸 밖)
        public List<Die> dice = new List<Die>();
        public List<List<Mon>> cols = new List<List<Mon>>();
        public List<string> reinf = new List<string>();
    }

    public static class Rules
    {
        public const int Tray = -1, Def = -2;
        public const int MaxRelics = 6, KillsPerCharge = 3, MaxCharge = 3, MaxPerSlot = 5;   // 칸당 주사위 (Dice3D가 막는다)
        // 캐릭터 (허브에서 해금). 수치·목록은 design/gdd/meta-progression.md 기준으로 채운다. knight = 웹판 기본 캐릭터.
        public static readonly Dictionary<string, CharDef> CHARS = new Dictionary<string, CharDef>
        {
            ["knight"] = new CharDef { id = "knight", name = "견습 기사", line = "한 줄을 꿰뚫는 창.", hp = 50, rerolls = 2, pair = 1.5, triple = 3, pierce = true, cost = 0, color = 0xe8c26a, desc = "관통: 트리플 공격의 남는 피해가 뒤의 적에게 이어진다" },
            ["gambler"] = new CharDef { id = "gambler", name = "도박사", line = "한 번만 더. 딱 한 번만.", hp = 40, rerolls = 3, pair = 1.5, triple = 4, cost = 80, color = 0xffc94a, desc = "리롤 3회, 트리플 ×4. 관통 없음" },
            ["hunter"] = new CharDef { id = "hunter", name = "사냥꾼", line = "한 놈에 한 발.", hp = 45, rerolls = 2, pair = 1.5, triple = 3, relic = "hmark", cost = 80, color = 0x6fdc8c, desc = "사냥꾼의 표식: 공격칸에 혼자 놓인 주사위는 기본 합 +3" },
            ["storm"] = new CharDef { id = "storm", name = "폭풍술사", line = "셋이 모이면 하늘이 연다.", hp = 45, rerolls = 2, pair = 1.5, triple = 2, storm = true, cost = 120, color = 0x6cc4ff, desc = "폭풍: 어느 칸이든 트리플이면 턴당 1회, 모든 앞줄에 전체 주사위 합의 절반" },
            // 기본 캐릭터 (처음부터 보유): 리롤 3회, 빙결 대신 다른 스킬
            ["mystic"] = new CharDef { id = "mystic", name = "환술사", line = "방금 뭘 하려고 했더라?", hp = 45, rerolls = 3, pair = 1.5, triple = 3, skill = "confuse", cost = 0, color = 0xc9a7ff, desc = "리롤 3회. 스킬 혼란: 이번 적 턴에 공격하려던 적이 넘어가고 대기가 처음부터" },
            ["monk"] = new CharDef { id = "monk", name = "수도사", line = "숨을 고르면 상처도 닫힌다.", hp = 50, rerolls = 3, pair = 1.5, triple = 3, skill = "heal", cost = 0, color = 0xff8fb1, desc = "리롤 3회. 스킬 회복: 적 턴이 오기 전 최대 체력의 30% 회복" },
        };
        public static readonly string[] CharOrder = { "knight", "mystic", "monk", "gambler", "hunter", "storm" };
        public static string SkillName(string skill) => skill == "confuse" ? "혼란" : skill == "heal" ? "회복" : "빙결";
        public static int HealAmt(State S) => JsRound(S.max * .3);
        public static CharDef Ch(State S) => CHARS[S.ch];
        // 쇠조각 (§2)
        public const int ScrapKill = 1, ScrapBoss = 40, ScrapMin = 15;
        public static int ScrapFloor(int stage) => 5 * (stage % 6 + 1);   // 막마다 다시 5부터 (18층 경제)
        public static int ScrapFloorSum(int stage) { int t = 0; for (int i = 0; i < stage; i++) t += ScrapFloor(i); return t; }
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
            // 흑마법 계열: 예산 밖에서 층마다 1~2마리 끼워 넣는다 (cost 0), 빈 앞 타일에만, 동시에 하나만
            M(new MonDef { id = "warlock", name = "흑마법사", hp = 6, atk = 2, every = 3, cost = 0, jinx = "seal", desc = "살아 있는 동안 주사위를 다시 굴릴 수 없다. 체력이 낮으니 먼저 잡자." });
            M(new MonDef { id = "witch", name = "흑마녀", hp = 7, atk = 2, every = 3, cost = 0, jinx = "pair", desc = "살아 있는 동안 페어·투페어 배수가 0.5 줄어든다." });
            M(new MonDef { id = "archer", name = "해골 궁수", hp = 7, atk = 3, every = 3, cost = 3, back = true, ranged = true, desc = "뒷줄에서도 쏜다. 앞의 적을 치워야 닿는다." });
            M(new MonDef { id = "shade", name = "그림자 도적", hp = 7, atk = 5, every = 2, cost = 4, dodge = 3, desc = "주사위 3개 이상이 놓인 공격은 피한다." });
            M(new MonDef { id = "warden", name = "방패지기", hp = 10, atk = 3, every = 3, cost = 4, guard = 2, desc = "양옆 열 앞줄 적의 방어도 +2. 먼저 쓰러뜨리자." });
            M(new MonDef { id = "ghoul", name = "굶주린 구울", hp = 13, atk = 4, every = 2, cost = 5, grow = 2, desc = "한 턴 동안 맞지 않으면 공격 +2 (최대 +6)." });
            M(new MonDef { id = "wraith", name = "망령", hp = 5, atk = 5, every = 2, cost = 4, maxFace = 4, desc = "5·6의 눈이 섞인 공격은 통과해 버린다." });
            M(new MonDef { id = "jailer", name = "사슬 간수", hp = 6, atk = 3, every = 3, cost = 4, back = true, lockDef = true, desc = "행동하면 다음 턴 방어칸이 잠긴다." });
            M(new MonDef { id = "runeknight", name = "룬 기사", hp = 15, atk = 7, every = 3, cost = 7, rune = true, armor = 2, desc = "룬 보호막 + 방어도 2. 맞는 눈을 넣고 크게 쳐야 한다." });
            M(new MonDef { id = "archmage", name = "검은 서의 대마법사", hp = 120, atk = 11, every = 3, summon = "archer", summonMax = 2, tome = true, boss = true, cost = 0, desc = "보스. 행동할 때마다 책장이 넘어가 봉인(리롤 불가)과 무딤(페어 −0.5)이 바뀐다. 해골 궁수를 부른다." });
            M(new MonDef { id = "blindking", name = "눈먼 왕", hp = 125, atk = 12, every = 3, ban = true, boss = true, cost = 0, desc = "보스. 금지된 눈이 섞인 공격은 닿지 않는다. 체력이 절반 아래면 더 빨라지고 매 턴 눈이 바뀐다." });
            M(new MonDef { id = "bomb", name = "폭탄벌레", hp = 8, atk = 14, every = 4, boom = true, cost = 4, desc = "4턴 뒤 크게 터지고 사라진다. 터지기 전에 잡거나 막자." });
            M(new MonDef { id = "thief", name = "자물쇠 도둑", hp = 9, atk = 2, every = 3, cost = 4, back = true, bind = true, desc = "행동하면 다음 턴 가장 큰 주사위가 잠긴다." });
            M(new MonDef { id = "brute", name = "도발꾼 트롤", hp = 18, atk = 3, every = 3, cost = 5, taunt = true, desc = "도발: 다른 열의 주사위 피해가 절반." });
            M(new MonDef { id = "paladin", name = "빛의 수호병", hp = 8, atk = 4, every = 3, cost = 4, divine = true, desc = "천상의 보호막: 첫 피해 한 번 무효." });
            M(new MonDef { id = "ironclad", name = "철갑 기사", hp = 12, atk = 5, every = 3, cost = 5, armor = 5, brittle = true, desc = "갑옷 5: 한 번 뚫리면 깨져 0이 된다." });
            M(new MonDef { id = "lich", name = "리치 왕", hp = 115, atk = 10, every = 3, summon = "skel", boss = true, cost = 0, desc = "보스. 공격할 때마다 해골 방패병을 소환한다." });
        }

        // 맵 생성 규칙 (예산은 2026-12-16 층 길이 단축으로 웹판보다 ~35% 적다 — 패리티 테스트는 웹 예산을 따로 쓴다): 열×행 타일 격자, 예산만큼 뽑아 start마리 시작 배치, 나머지는 every턴마다 증원
        public static readonly StageDef[] STAGES =
        {
            new StageDef { cols = 3, rows = 3, budget = 13, start = 5, every = 3, pool = new[] { "slime", "bat", "goblin", "imp" } },
            new StageDef { cols = 3, rows = 3, budget = 19, start = 7, every = 3, pool = new[] { "slime", "bat", "goblin", "imp", "skel", "rune" } },
            new StageDef { cols = 4, rows = 4, budget = 26, start = 8, every = 2, pool = new[] { "bat", "goblin", "imp", "skel", "rune", "split", "priest", "orc" } },
            new StageDef { cols = 4, rows = 4, budget = 32, start = 9, every = 2, pool = new[] { "goblin", "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" } },
            new StageDef { cols = 5, rows = 4, budget = 40, start = 11, every = 2, pool = new[] { "goblin", "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" } },
            new StageDef { cols = 5, rows = 4, budget = 28, start = 9, every = 2, pool = new[] { "imp", "skel", "rune", "split", "priest", "hexer", "orc", "bomb" }, boss = "lich" },
            // 2막 검은 탑 (stage 6–11), 3막 눈먼 궁정 (12–17): 전 층 6열(wide 열만 동시에 선다), 예산은 1막과 같은 폭 — 난이도는 새 종류와 곡선(HpK/AtkK)이 만든다
            new StageDef { cols = 6, wide = 3, rows = 4, budget = 24, start = 4, every = 3, pool = new[] { "goblin", "imp", "skel", "rune", "archer" } },
            new StageDef { cols = 6, wide = 3, rows = 4, budget = 24, start = 4, every = 3, pool = new[] { "goblin", "imp", "skel", "split", "archer", "shade", "ironclad" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 30, start = 5, every = 2, pool = new[] { "goblin", "imp", "skel", "rune", "priest", "archer", "shade", "warden", "paladin" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 32, start = 5, every = 2, pool = new[] { "imp", "hexer", "orc", "bomb", "archer", "shade", "warden", "ghoul", "brute", "ironclad" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 40, start = 6, every = 2, pool = new[] { "imp", "rune", "hexer", "orc", "bomb", "archer", "shade", "warden", "ghoul", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 26, start = 5, every = 2, pool = new[] { "imp", "skel", "shade", "warden", "ghoul", "orc", "brute" }, boss = "archmage" },
            new StageDef { cols = 6, wide = 3, rows = 4, budget = 24, start = 4, every = 3, pool = new[] { "goblin", "imp", "skel", "archer", "shade", "wraith" } },
            new StageDef { cols = 6, wide = 3, rows = 4, budget = 24, start = 4, every = 3, pool = new[] { "imp", "skel", "split", "archer", "warden", "wraith", "jailer", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 30, start = 5, every = 2, pool = new[] { "goblin", "imp", "priest", "archer", "warden", "ghoul", "wraith", "jailer", "runeknight", "ironclad", "brute" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 32, start = 5, every = 2, pool = new[] { "imp", "hexer", "orc", "bomb", "shade", "ghoul", "wraith", "jailer", "runeknight", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 40, start = 6, every = 2, pool = new[] { "imp", "orc", "bomb", "archer", "shade", "warden", "ghoul", "wraith", "jailer", "runeknight", "brute", "ironclad" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 26, start = 5, every = 2, pool = new[] { "imp", "shade", "ghoul", "wraith", "runeknight", "orc", "paladin" }, boss = "blindking" },
        };
        public static int Act(int stage) => stage / 6;                                    // 0,1,2
        public static bool ActEnd(int stage) => stage % 6 == 5 && stage < STAGES.Length - 1;
        // 막 톱니 곡선: 1막은 예전 선형 그대로(패리티), 2·3막은 막 첫 층에서 낮아졌다가 완만히 오른다
        public static bool Inflate = true;   // 측정용: false = 묶음 1217b 이전 곡선
        public static double HpK(int s) { int a = s / 6, f = s % 6; return a == 0 ? 1 + .2 * s : Inflate ? 1.3 + .5 * a + .22 * f : 1.2 + .4 * a + .12 * f; }
        public static double AtkK(int s) { int a = s / 6, f = s % 6; return a == 0 ? 1 + .15 * s : Inflate ? 1.15 + .35 * a + .12 * f : 1.1 + .3 * a + .08 * f; }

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
            new RelicDef { id = "echo", name = "메아리 종", color = 0x7fd1ff, desc = "턴마다 굴린 주사위 총합의 1/3을 모든 앞줄 적에게" },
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
            // 2026-12-16 증강 (design/decisions.md)
            new RelicDef { id = "shadow", name = "그림자 눈", color = 0x8a7fb5, desc = "주사위 +1. 가장 낮은 눈을 그대로 따라 한다" },
            new RelicDef { id = "pouch", name = "쌈지", color = 0xc8a26b, desc = "남긴 가장 큰 주사위가 다음 턴에 그 눈 그대로 +1개" },
            new RelicDef { id = "brim", name = "넘친 잔", color = 0x7fe0d0, desc = "스킬 충전이 가득 차 있으면 주사위 +1" },
            new RelicDef { id = "joker", name = "광대 모자", color = 0xff7fb0, desc = "눈 1은 족보 판정에서 아무 눈이 된다 (합은 1)" },
            new RelicDef { id = "ladder", name = "징검다리", color = 0x7fb2ff, desc = "스트레이트 공격도 관통한다" },
            new RelicDef { id = "fork", name = "쌍갈래 창", color = 0xe07a5f, desc = "투페어·풀하우스 피해의 절반이 양옆 앞줄에도" },
            new RelicDef { id = "parry", name = "받아치기", color = 0x8fb8de, desc = "막아낸 피해만큼 그 적에게 되돌려 준다" },
            new RelicDef { id = "spike", name = "가시 바닥", color = 0xb86f50, desc = "앞 타일로 내려온 적은 6 피해 (1은 남긴다)" },
            // 2026-12-17 묶음 (design/augment-ideas.md 3절)
            new RelicDef { id = "allin", name = "올인", color = 0xf05a5a, desc = "공격 주사위 3개 이상을 전부 한 칸에 놓으면 관통" },
            new RelicDef { id = "ricochet", name = "도탄", color = 0xc0c8d8, desc = "혼자 놓인 주사위로 처치하면 남은 피해가 옆 열로 튄다" },
            new RelicDef { id = "buckler", name = "양손 방패", color = 0x9fb4c8, desc = "공격칸의 1·2 주사위는 그 눈만큼 방어도 준다" },
            new RelicDef { id = "nearrune", name = "어림 룬", color = 0xa48bd6, desc = "룬은 눈 ±1도 맞는 것으로 친다" },
            new RelicDef { id = "sandbag", name = "모래주머니", color = 0xc9a46a, desc = "적 턴 뒤 남은 방어의 절반을 다음 턴으로 (최대 10)" },
            new RelicDef { id = "breath", name = "남은 숨", color = 0x8ad6e6, desc = "턴을 끝낼 때 남은 다시 굴리기마다 방어 +2" },
            new RelicDef { id = "loot", name = "전리품 주머니", color = 0xe6b35a, desc = "한 턴에 2마리 이상 처치하면 다음 턴 주사위 +1" },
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
            var m = MON[t]; double k = HpK(s); int hp = m.jinx != null ? m.hp + 2 * Act(s) : JsRound(m.hp * k);   // 흑마법 계열은 막마다 +2만
            return new Mon { t = t, hp = hp, max = hp, atk = m.jinx != null ? m.atk : JsRound(m.atk * AtkK(s)), ban = m.ban ? (S != null ? RuneRoll(S) : 3) : 0, every = m.every, cd = m.every, armor = m.armor, heal = m.heal > 0 ? JsRound(m.heal * k) : 0, rune = m.rune ? (S != null ? RuneRoll(S) : 3) : 0, shield = m.divine };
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
        public static void RollDie(State S, int i, Die d) { if (d.kind == "low" || d.kind == "high") { d.v = 1 + (int)Math.Floor(Rnd(S) * 3) + (d.kind == "high" ? 3 : 0); d.mark = null; return; } int face = (int)Math.Floor(Rnd(S) * FacesOf(S, i)); d.v = face + 1; d.mark = MarkOf(S, i, face); }

        // 임시 주사위 (design/batch-1217b-rules.md §1)
        public static readonly string[] DIE_KINDS = { "ice", "reset", "low", "high" };
        public static string DieOffer(State S) => DIE_KINDS[(S.stage + S.kills) % 4];   // Rnd 안 씀
        public static void TakeDie(State S, string kind) { S.tdie = kind; S.tturns = DieTurns(kind); }
        public static string DieName(string k) => k == "ice" ? "서리 주사위" : k == "reset" ? "되감기 주사위" : k == "low" ? "꼬마 주사위" : "큰 주사위";
        public static string DieDesc(string k) => k == "ice" ? "놓은 열의 적은 이번 적 턴에 멈춘다" : k == "reset" ? "마지막 리롤에 함께 굴리면 리롤 횟수 회복" : k == "low" ? "1~3만 나온다" : "4~6만 나온다";
        public static int DieTurns(string k) => k == "ice" ? 5 : k == "low" ? 14 : 8;
        public static bool CanUse(Die d) => !d.bound;
        public static bool IceAt(State S, int c) => S.dice.Any(d => d.kind == "ice" && d.at == c);
        // 도발: 도발 열이 있으면 다른 열의 주사위 피해는 절반 (유물 피해는 온전)
        public static int DiceDmg(State S, int c, int val) => S.taunt != null && S.taunt.Any(x => x) && !(c < S.taunt.Length && S.taunt[c]) ? val / 2 : val;
        public static int MaxRerolls(State S) => Ch(S).rerolls + (Has(S, "weight") ? 1 : 0) + Boons(S, "boon_hand");

        public static bool Dark(string t) => MON[t].jinx != null;
        public static bool Jinx(State S, string j) => S.cols.Any(c => c.Any(m => MON[m.t].jinx == j || MON[m.t].tome && m.mode == (j == "seal" ? 0 : 1)));
        public static bool DarkOn = true;   // 패리티 테스트가 끈다 (웹판에는 없음)
        // 층당 흑마법 몹 수: 3층부터 1, 5층부터 2
        public static int DarkCount(int stage) { int f = stage % 6; return f == 2 || f == 3 ? 1 : f == 4 ? 2 : 0; }   // 막마다 3·4층 1마리, 5층 2마리, 보스층 없음

        public static bool CanPlace(State S, int c, string t, bool init)
        {
            var col = S.cols[c]; var d = MON[t];
            if (d.jinx != null && (col.Count > 0 || Held(S, c) || S.cols.Any(x => x.Any(m => Dark(m.t))))) return false;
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
            var G = STAGES[S.stage];
            if (G.wide > 0 && !Dark(t))   // 성긴 판: 찬 열 수가 wide에 닿았거나 뒷줄형이면 이미 선 열 안으로
            {
                int filled = S.cols.Count(x => x.Count > 0); var nar = filled >= G.wide || MON[t].back && filled > 0 ? ok.Where(c => S.cols[c].Count > 0).ToList() : ok;
                if (nar.Count > 0) ok = nar;
            }
            int m = ok.Min(c => S.cols[c].Count);
            return PickR(S, ok.Where(c => S.cols[c].Count == m).ToList());
        }

        public static void StartStage(State S)
        {
            var G = STAGES[S.stage]; S.rows = G.rows; S.cols = new List<List<Mon>>(); for (int i = 0; i < G.cols; i++) S.cols.Add(new List<Mon>());
            S.bossCol = -1; S.reinf = new List<string>(); S.hold = new bool[G.cols];
            if (G.boss != null) { S.bossCol = G.cols >> 1; S.cols[S.bossCol].Add(Mk(G.boss, S.stage, S)); }
            int b = G.budget, placed = 0;
            for (; ; )
            {
                bool front = placed < G.start && (G.wide > 0 ? S.cols.Count(c => c.Count > 0) < G.wide : S.cols.Where((c, i) => i != S.bossCol && c.Count == 0).Any());
                var opts = G.pool.Where(t => MON[t].cost <= b && !(front && (MON[t].back || MON[t].reinfOnly))).ToList();
                if (opts.Count == 0) opts = G.pool.Where(t => MON[t].cost <= b).ToList();
                if (opts.Count == 0) break;
                string pick = PickR(S, opts); b -= MON[pick].cost;
                int c2 = placed < G.start ? SlotFor(S, pick, true) : -1;
                if (c2 < 0) S.reinf.Add(pick); else { S.cols[c2].Add(Mk(pick, S.stage, S)); placed++; }
            }
            if (DarkOn) for (int k = 0; k < DarkCount(S.stage); k++)   // 난수 없이: 종류는 층 번호로 번갈아, 증원 줄 앞쪽에 띄엄띄엄
                    S.reinf.Insert(Math.Min(1 + 3 * k, S.reinf.Count), (S.stage + k) % 2 == 0 ? "warlock" : "witch");
            if (Has(S, "glass")) foreach (var col in S.cols) foreach (var m in col) m.cd += 2;
            S.reinfEvery = S.reinfCd = G.every; S.freeze = false; S.curse = 0; S.turn = 0; StartTurn(S);
        }

        // 저주받은 주사위는 1로 고정되어 다시 굴릴 수 없다
        public static void StartTurn(State S)
        {
            S.turn++; S.stormUsed = false; int n = Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "brim") && S.charge >= MaxCharge ? 1 : 0) + Boons(S, "boon_die") + S.loot; S.loot = 0;
            S.dice = new List<Die>();
            for (int i = 0; i < n; i++) { if (i < S.curse) S.dice.Add(new Die { v = 1, locked = true, curse = true }); else { var d = new Die { bonus = i >= Ch(S).dice }; RollDie(S, i, d); S.dice.Add(d); } }
            if (S.bind) { Die hi = null; foreach (var d in S.dice) if (!d.curse && (hi == null || d.v > hi.v)) hi = d; if (hi != null) hi.bound = true; }   // 잠금: 저주 아닌 최고 눈 (동률은 낮은 번호)
            S.bind = false; S.rewound = false; S.taunt = new bool[S.cols.Count];
            for (int c = 0; c < S.cols.Count; c++) S.taunt[c] = S.cols[c].Count > 0 && !Held(S, c) && MON[S.cols[c][0].t].taunt;
            if (S.tdie != null && S.dice.Count < 7) { var td = new Die { kind = S.tdie, bonus = true }; RollDie(S, S.dice.Count, td); S.dice.Add(td); if (--S.tturns <= 0) S.tdie = null; }   // 기본 주사위 뒤에 굴려 Rnd 순서 유지
            if (S.keep > 0) { S.dice.Add(new Die { v = S.keep, locked = true, bonus = true }); S.keep = 0; }          // 쌈지
            if (Has(S, "shadow")) S.dice.Add(new Die { v = S.dice.Min(d => d.v), bonus = true, shadow = true });   // 그림자 눈은 항상 마지막
            S.seal = Jinx(S, "seal"); S.dull = Jinx(S, "pair"); S.noDef = S.defLock; S.defLock = false;   // 효과는 턴 시작에 정한다 (미리보기 = 결과)
            S.curse = 0; S.rerolls = MaxRerolls(S); S.block = (Has(S, "iron") ? 4 : 0) + 3 * Boons(S, "boon_hand") + S.carry; S.carry = 0;
        }

        public static bool CanReroll(Die d) => d.at == Tray && !d.locked && !d.curse && !d.bound;

        // 다시 굴린 주사위 번호 목록 (null = 리롤 불가). 연출 레이어는 물리 결과로 값을 덮어쓴다.
        public static List<int> Reroll(State S)
        {
            if (S.rerolls < 1 || S.seal) return null; S.rerolls--;
            var o = new List<int>();
            for (int i = 0; i < S.dice.Count; i++) if (CanReroll(S.dice[i]))
                {
                    var d = S.dice[i];
                    if (d.shadow) d.v = S.dice.Where(x => !x.shadow).Select(x => x.v).DefaultIfEmpty(1).Min(); else RollDie(S, i, d);
                    o.Add(i);
                }
            if (S.rerolls == 0 && !S.rewound && o.Any(i => S.dice[i].kind == "reset")) { S.rerolls = MaxRerolls(S); S.rewound = true; }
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
        // 족보 배수 (페어·트리플은 캐릭터 값). 칸당 주사위 최대 5개
        public const double TwoPairMult = 2.5, LongMult = 4, FullMult = 5, FourMult = 6, FiveMult = 10;
        // 같은 눈 3개 이상을 품은 족보 (관통·폭풍 발동)
        public static bool Big(string tag) => tag == "트리플" || tag == "풀하우스" || tag == "포카드" || tag == "파이브카드";
        public static Power Combo(State S, List<int> vals, bool atk)
        {
            var g = vals.GroupBy(v => v).Select(x => x.Count()).OrderByDescending(x => x).ToList();
            int n = g.Count > 0 ? g[0] : 0, n2 = g.Count > 1 ? g[1] : 0, run = StraightOn ? RunLen(vals) : 0;
            // 성립한 족보 중 배수가 가장 큰 하나. 같으면 뒤의 것 (스트레이트 > 페어, 트리플 > 스트레이트 — game-concept D3)
            var best = new Power { tag = "", mult = 1 };
            void Try(bool ok, string tag, double m) { if (ok && m >= best.mult) best = new Power { tag = tag, mult = m }; }
            double jx = S.dull ? .5 : 0;
            Try(n == 2, "페어", Ch(S).pair + (Has(S, "mirror") ? .5 : 0) - jx);
            Try(n == 2 && n2 == 2, "투페어", TwoPairMult - jx);
            Try(run >= 3, "스트레이트", StraightMult);
            Try(n == 3, "트리플", Ch(S).triple + (Has(S, "crown") ? 1 : 0));
            Try(run >= 4, "롱 스트레이트", LongMult);
            Try(n == 3 && n2 == 2, "풀하우스", FullMult);
            Try(n == 4, "포카드", FourMult);
            Try(n >= 5, "파이브카드", FiveMult);
            if (best.tag == "" && atk && vals.Count == 1 && Has(S, "hammer")) best = new Power { tag = "망치", mult = 2 };
            return best;
        }

        public static List<int> ValsAt(State S, int at) => S.dice.Where(d => d.at == at).Select(d => d.v).ToList();

        // at: 열 번호 또는 Def. 같은 칸 안의 주사위끼리 페어/트리플 판정
        public static Power PowerAt(State S, int at)
        {
            var vals = ValsAt(S, at);
            if (vals.Count == 0 || at == Def && S.noDef) return new Power { val = 0, tag = "", mult = 1 };
            bool atk = at != Def;
            // 광대 모자: 칸 안의 1은 모두 같은 아무 눈으로 (합은 그대로)
            var c = Has(S, "joker") && vals.Contains(1) ? Enumerable.Range(1, 6).Select(w => Combo(S, vals.Select(x => x == 1 ? w : x).ToList(), atk)).Aggregate((a, b) => b.mult > a.mult ? b : a) : Combo(S, vals, atk); int bse = 0, n = 0; bool key2 = false;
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
        // 방패지기: 양옆 열 앞줄 방패지기마다 +guard (자기끼리는 안 지킨다)
        public static int ArmorAt(State S, int c, Mon m)
        {
            int a = ArmorOf(S, m); if (Has(S, "arrow") || MON[m.t].guard > 0) return a;
            foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)) a += MON[S.cols[n][0].t].guard;
            return a;
        }
        // 공격이 통째로 빗나가나 (주사위 공격만: vals 빈 목록 = 유물 피해는 맞는다)
        public static string Miss(Mon m, List<int> vals)
        {
            if (vals.Count == 0) return null; var T = MON[m.t];
            if (T.dodge > 0 && vals.Count >= T.dodge) return "회피";
            if (T.maxFace > 0 && vals.Any(v => v > T.maxFace)) return "통과";
            if (m.ban > 0 && vals.Contains(m.ban)) return "금지 " + m.ban;
            return null;
        }

        // vals: 이 공격에 쓰인 주사위 눈 (룬 판정용, 유물 피해는 빈 목록)
        // 이 칸에 룬을 맞출 주사위가 있나 (같은 눈 또는 열쇠 각인)
        public static bool RuneMatch(State S, int v, int rune) => v == rune || Has(S, "nearrune") && Math.Abs(v - rune) == 1;
        public static bool RuneOk(State S, int c, int rune) => S.dice.Any(d => d.at == c && (RuneMatch(S, d.v, rune) || d.mark != null && d.mark.type == "key"));

        // 반환: 관통 없이 처치하고 남은 피해 (도탄용), 그 밖에는 0
        public static int Hit(State S, int c, int dmg, bool pierce, List<Ev> ev, List<int> vals = null, bool key = false)
        {
            vals = vals ?? new List<int>(); var col = S.cols[c];
            if (Held(S, c)) return 0;   // 앞 타일이 비어 있다 (뒤 적은 위층에서 쉬는 중)
            while (dmg > 0 && col.Count > 0)
            {
                var m = col[0];
                if (m.rune > 0) { if (!vals.Any(v => RuneMatch(S, v, m.rune)) && !key) { ev.Add(new Ev { k = "rune", c = c }); return 0; } m.rune = 0; ev.Add(new Ev { k = "runebreak", c = c }); }
                if (Miss(m, vals) != null) { ev.Add(new Ev { k = "miss", c = c, t = Miss(m, vals) }); return 0; }
                int d = Math.Max(0, dmg - ArmorAt(S, c, m));
                if (d == 0) { ev.Add(new Ev { k = "armor", c = c }); return 0; }
                if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c }); return 0; }
                ev.Add(new Ev { k = "dmg", c = c, v = d }); m.hurt = true;
                if (MON[m.t].brittle && m.armor > 0) { m.armor = 0; ev.Add(new Ev { k = "crack", c = c }); }
                if (d < m.hp) { m.hp -= d; return 0; }
                dmg = d - m.hp; m.hp = 0; col.RemoveAt(0); ev.Add(new Ev { k = "kill", c = c, t = m.t });
                if (MON[m.t].boss) S.scrap += ScrapBoss; else if (!m.noScrap) S.scrap += ScrapKill;
                var sp = MON[m.t].split; if (sp == null && col.Count > 0) SetHold(S, c); else if (col.Count == 0 && Held(S, c)) S.hold[c] = false;
                if (sp != null) { for (int k = 0; k < 2 && col.Count < S.rows; k++) { var piece = Mk(sp, S.stage, S); piece.noScrap = true; col.Insert(0, piece); } ev.Add(new Ev { k = "split", c = c }); }
                if (++S.kills % KillsPerCharge == 0 && S.charge < MaxCharge) { S.charge++; ev.Add(new Ev { k = "charge" }); }
                if (Has(S, "fang")) S.hp = Math.Min(S.max, S.hp + 3);
                if (!pierce) return dmg;
            }
            return 0;
        }

        public static List<Ev> ResolvePlayer(State S)
        {
            var ev = new List<Ev>(); var dp = PowerAt(S, Def); S.block += dp.val + BonusBlock(S); int k0 = S.kills;
            var atkCols = S.dice.Where(d => d.at >= 0).Select(d => d.at).Distinct().ToList();
            bool allin = Has(S, "allin") && atkCols.Count == 1 && S.dice.Count(d => d.at >= 0) >= 3;
            if (Has(S, "pouch")) S.keep = S.dice.Where(d => d.at == Tray && !d.curse).Select(d => d.v).DefaultIfEmpty(0).Max();
            var spill = new List<(int c, int v)>();
            bool tripled = Big(dp.tag);
            for (int c = 0; c < S.cols.Count; c++)
            {
                var p = PowerAt(S, c); if (Big(p.tag)) tripled = true;
                bool pierce = Ch(S).pierce && Big(p.tag) || Has(S, "ladder") && p.tag.EndsWith("스트레이트") || allin && p.val > 0;
                int left = p.val > 0 ? Hit(S, c, DiceDmg(S, c, p.val), pierce, ev, ValsAt(S, c), S.dice.Any(d => d.at == c && d.mark != null && d.mark.type == "key")) : 0;
                // 도탄: 혼자 놓인 주사위의 남은 피해가 오른쪽(없으면 왼쪽) 앞 적에게. 유물 피해 취급 (룬 못 뚫음). Ev bounce: c → v
                if (left > 0 && Has(S, "ricochet") && ValsAt(S, c).Count == 1) { int n = BounceTo(S, c); if (n >= 0) { ev.Add(new Ev { k = "bounce", c = c, v = n }); Hit(S, n, left, false, ev); } }
                if (Has(S, "fork") && (p.tag == "투페어" || p.tag == "풀하우스")) spill.Add((c, p.val / 2));
            }
            // 쌍갈래 창: 유물 피해 취급 (룬 못 뚫음). Ev fork 뒤의 피해는 꼬리 연출
            if (spill.Count > 0) { ev.Add(new Ev { k = "fork", v = spill.Max(x => x.v) }); foreach (var (c, v) in spill) foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0) Hit(S, n, v, false, ev); }
            int half = S.dice.Sum(d => d.v) / 2;
            // 폭풍술사: 어느 칸이든(방어칸 포함) 트리플이면 턴당 1회 모든 앞줄에 전체 눈 합의 절반 (유물 피해 취급: 룬 못 뚫음). Ev k="wave"
            if (Ch(S).storm && tripled && !S.stormUsed) { S.stormUsed = true; ev.Add(new Ev { k = "wave", v = half }); for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) Hit(S, c, half, false, ev); }
            int third = S.dice.Sum(d => d.v) / 3;   // 메아리 종: 1/3 (절반일 때 봇 승률 80%로 혼자 튐, 2026-12-17)
            if (Has(S, "echo")) { ev.Add(new Ev { k = "echo", v = third }); for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) Hit(S, c, third, false, ev); }
            if (Has(S, "loot") && S.kills - k0 >= 2) { S.loot = 1; ev.Add(new Ev { k = "loot" }); }
            return ev;
        }
        static int BounceTo(State S, int c) { foreach (int n in new[] { c + 1, c - 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)) return n; return -1; }

        // 방어칸 밖에서 이번 턴에 얻는 방어 (양손 방패·남은 숨)
        public static int BonusBlock(State S) => (Has(S, "buckler") ? S.dice.Where(d => d.at >= 0 && d.v <= 2).Sum(d => d.v) : 0) + (Has(S, "breath") ? 2 * S.rerolls : 0);
        // 적 턴에 실제로 쓸 방어 (미리보기 = 결과)
        public static int BlockPreview(State S) => S.block + PowerAt(S, Def).val + BonusBlock(S);

        public static bool DropReinf(State S, List<Ev> ev)
        {
            if (S.reinf.Count == 0) return false;
            int i = Dark(S.reinf[0]) && S.reinf.Count > 1 && !Enumerable.Range(0, S.cols.Count).Any(x => CanPlace(S, x, S.reinf[0], false)) ? 1 : 0;   // 흑마법 몹이 설 자리가 없으면 다음 적이 먼저
            int c = SlotFor(S, S.reinf[i], false); if (c < 0) return false;
            var t = S.reinf[i]; S.reinf.RemoveAt(i); S.cols[c].Add(Mk(t, S.stage, S)); ev.Add(new Ev { k = "drop", c = c, t = t }); if (S.cols[c].Count == 1) Spike(S, c, ev); return true;
        }
        // 가시 바닥: 빈 앞 타일에 내려선 적 6 피해, 죽이지는 않는다 (Ev spike)
        static void Spike(State S, int c, List<Ev> ev) { if (!Has(S, "spike")) return; var m = S.cols[c][0]; if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c }); return; } int d = Math.Min(6, m.hp - 1); if (d > 0) { m.hp -= d; ev.Add(new Ev { k = "spike", c = c, v = d }); } }

        // 스킬 (빙결/혼란/회복): 3킬마다 1충전. 켜고 턴을 끝내면 이번 적 턴에 발동
        public static bool ToggleFreeze(State S) { if (S.freeze) S.freeze = false; else if (S.charge > 0) S.freeze = true; return S.freeze; }

        public static List<Ev> ResolveEnemies(State S)
        {
            var ev = new List<Ev>(); string sk = Ch(S).skill; bool armed = S.freeze, confuse = armed && sk == "confuse";
            if (armed) { S.freeze = false; S.charge--; }
            if (armed && sk == "heal") { int h = Math.Min(HealAmt(S), S.max - S.hp); S.hp += h; ev.Add(new Ev { k = "mend", v = h }); }
            if (armed && sk == "freeze") ev.Add(new Ev { k = "freeze" });
            else
            {
                for (int c = 0; c < S.cols.Count; c++)
                {
                    var col = S.cols[c]; if (col.Count == 0 || Held(S, c)) continue;
                    if (IceAt(S, c)) { ev.Add(new Ev { k = "ice", c = c }); continue; }   // 서리: 대기도 안 줄고 멈춘다
                    for (int r = 0; r < col.Count; r++)   // 앞줄 + 뒷줄 궁수
                    {
                    var m = col[r]; if (r > 0 && !MON[m.t].ranged) continue;
                    if (--m.cd > 0) continue; m.cd = m.every; var T = MON[m.t];
                    if (confuse) { ev.Add(new Ev { k = "confuse", c = c }); continue; }   // 혼란: 이번 행동을 건너뛰고 대기가 처음부터
                    if (m.heal > 0) { foreach (var o in S.cols) if (o.Count > 0) o[0].hp = Math.Min(o[0].max, o[0].hp + m.heal); ev.Add(new Ev { k = "heal", c = c, v = m.heal }); }
                    if (m.atk > 0) { int b = Math.Min(S.block, m.atk); S.block -= b; S.hp -= m.atk - b; ev.Add(new Ev { k = "hit", c = c, v = m.atk - b, b = b, t = m.t }); if (Has(S, "thorns")) Hit(S, c, 4, false, ev); if (Has(S, "parry") && b > 0 && col.Count > 0 && col[0] == m) Hit(S, c, b, false, ev); }
                    if (T.rune) m.rune = RuneRoll(S); // 다시 생길 때도 지금 나올 수 있는 눈 안에서
                    if (T.hex) { S.curse = Math.Min(S.curse + 1, 2); ev.Add(new Ev { k = "hex", c = c }); }
                    if (T.boom && col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "boom", c = c }); }
                    if (T.bind) { S.bind = true; ev.Add(new Ev { k = "bind", c = c }); }
                    if (T.lockDef) { S.defLock = true; ev.Add(new Ev { k = "chain", c = c }); }
                    if (T.tome) { m.mode ^= 1; ev.Add(new Ev { k = "page", c = c, v = m.mode }); }
                    if (T.ban) { m.ban = RuneRoll(S); if (!m.rage && m.hp * 2 <= m.max) { m.rage = true; m.every = 2; m.cd = 2; } }
                    if (T.summon != null && (T.summonMax == 0 || S.cols.Sum(x => x.Count(y => y.t == T.summon && y.noScrap)) < T.summonMax)) { int o2 = SlotFor(S, T.summon, false); if (o2 >= 0) { var sm = Mk(T.summon, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, t = T.summon }); } }
                    }
                }
                // 구울: 이번 턴 안 맞았으면 공격 +grow (최대 3번). 행동 뒤라 다음 턴 표시값 = 실제값
                for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) { var g = S.cols[c][0]; int gr = MON[g.t].grow; if (gr > 0 && !g.hurt && g.grown < 3) { g.grown++; g.atk += gr; ev.Add(new Ev { k = "grow", c = c, v = gr }); } }
                foreach (var col in S.cols) foreach (var x in col) { x.hurt = false; if (x.rage && x.cd != x.every) x.ban = RuneRoll(S); }   // 분노한 왕은 행동 안 한 턴에도 눈을 바꾼다
                if (--S.reinfCd <= 0) { S.reinfCd = S.reinfEvery; DropReinf(S, ev); }
            }
            // 위층에서 쉬던 적이 내려온다 (Ev fall)
            for (int c = 0; c < S.cols.Count; c++) if (Held(S, c)) { S.hold[c] = false; if (S.cols[c].Count > 0) { ev.Add(new Ev { k = "fall", c = c }); Spike(S, c, ev); } }
            if (S.cols.All(c => c.Count == 0)) for (int i = 0, n = STAGES[S.stage].wide > 0 ? 2 : S.cols.Count; i < n; i++) DropReinf(S, ev);
            S.carry = Has(S, "sandbag") ? Math.Min(10, S.block / 2) : 0;
            return ev;
        }

        public static bool Held(State S, int c) => S.hold != null && c < S.hold.Length && S.hold[c];
        static void SetHold(State S, int c) { if (S.hold == null || S.hold.Length < S.cols.Count) Array.Resize(ref S.hold, S.cols.Count); S.hold[c] = true; }

        public static bool Cleared(State S) => S.reinf.Count == 0 && S.cols.All(c => c.Count == 0);

        // 그 열 공격이 앞 적에게 실제로 줄 피해 (방어도·룬 반영)
        public static int ProjDmg(State S, int c)
        {
            if (S.cols[c].Count == 0) return 0; var m = S.cols[c][0]; var p = PowerAt(S, c);
            if (p.val == 0) return 0; if (m.rune > 0 && !RuneOk(S, c, m.rune)) return 0; if (Miss(m, ValsAt(S, c)) != null || m.shield) return 0;
            return Math.Max(0, DiceDmg(S, c, p.val) - ArmorAt(S, c, m));
        }
        public static bool RuneBlocked(State S, int c) => S.cols[c].Count > 0 && S.cols[c][0].rune > 0 && S.dice.Any(d => d.at == c) && !RuneOk(S, c, S.cols[c][0].rune);

        // 이번 적 턴에 실제로 들어올 공격 합 (현재 배치로 처치될 적 제외, 빙결 중이면 0)
        public static int Threat(State S)
        {
            if (S.freeze && Ch(S).skill != "heal") return 0; int a = 0;
            for (int c = 0; c < S.cols.Count; c++)
            {
                if (S.cols[c].Count == 0 || Held(S, c) || IceAt(S, c)) continue; var m = S.cols[c][0];
                if (m.cd == 1 && m.atk > 0 && ProjDmg(S, c) < m.hp) a += m.atk;
                for (int r = 1; r < S.cols[c].Count; r++) { var b = S.cols[c][r]; if (MON[b.t].ranged && b.cd == 1) a += b.atk; }   // 뒷줄 궁수
            }
            return a;
        }

        public static List<RelicDef> Offer(State S)
        {
            // 6의 눈이 없으면 육면 인장 제외
            var pool = RELICS.Where(r => !Has(S, r.id) && !S.tossed.Contains(r.id) && !(r.id == "six" && S.faces.Max() < 6) && !(r.id == "fork" && Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "shadow") ? 1 : 0) < 4)).ToList(); var o = new List<RelicDef>();
            // 카드마다 등급을 먼저 뽑고(막별 가중치) 그 등급에서 하나. 그 등급이 바닥나면 남은 전체에서
            var w = RareW[Math.Min(Act(S.stage), 2)];
            while (o.Count < 3 && pool.Count > 0)
            {
                double r = Rnd(S) * 100; int t = r < w[0] ? 0 : r < w[0] + w[1] ? 1 : 2;
                var tier = pool.Where(x => Rarity(x.id) == t).ToList(); if (tier.Count == 0) tier = pool;
                var p = tier[(int)Math.Floor(Rnd(S) * tier.Count)]; o.Add(p); pool.Remove(p);
            }
            return o;
        }
        // 등급 0 일반 / 1 희귀 / 2 전설 (봇 실측 위력 기준, decisions.md 2026-12-17)
        static readonly string[] Rare1 = { "iron", "mirror", "weight", "arrow", "hammer", "ricochet", "allin", "sandbag", "loot", "pouch", "fork", "ladder" }, Rare2 = { "echo", "fourth", "crown", "shadow", "joker" };
        public static int Rarity(string id) => Array.IndexOf(Rare2, id) >= 0 ? 2 : Array.IndexOf(Rare1, id) >= 0 ? 1 : 0;
        public static readonly string[] RarityName = { "일반", "희귀", "전설" };
        static readonly int[][] RareW = { new[] { 65, 30, 5 }, new[] { 50, 38, 12 }, new[] { 40, 40, 20 } };   // 1·2·3막 일반/희귀/전설 %
        public static void PickRelic(State S, string id) { S.relics.Add(id); if (id == "grail") { S.max += 15; S.hp += 15; } }
        // 유물 교체: 고유 유물은 못 버린다. 버린 유물은 다시 제안되지 않는다 (성배 회복 반복 차단)
        public static bool SwapRelic(State S, string outId, string inId)
        {
            if (UNIQUE.Any(u => u.id == outId) || !S.relics.Remove(outId)) return false;
            S.tossed.Add(outId);
            if (outId == "grail") { S.max -= 15; S.hp = Math.Min(S.hp, S.max); }
            if (outId == "pouch") S.keep = 0; if (outId == "sandbag") S.carry = 0; if (outId == "loot") S.loot = 0;
            PickRelic(S, inId); return true;
        }
        public static int RestAmt(State S) => JsRound(S.max * .4);
        public static void Rest(State S) { S.hp = Math.Min(S.max, S.hp + RestAmt(S)); }
        // 층 돌파 쇠조각(1~5층)을 더하고 다음 층
        public static bool RelicFull(State S) => S.relics.Count >= MaxRelics;
        // 막간: 완전 회복 + 보상 하나 (유물 칸을 쓰지 않는다)
        public static readonly RelicDef[] BOONS =
        {
            new RelicDef { id = "boon_die", name = "뼈 주사위", desc = "매 턴 주사위 +1", color = 0x6fd3b0 },
            new RelicDef { id = "boon_heart", name = "왕의 심장", desc = "최대 체력 +20", color = 0xe2483d },
            new RelicDef { id = "boon_hand", name = "숙련의 손", desc = "다시 굴리기 턴당 +1, 매 턴 방어 3을 갖고 시작", color = 0xe8c26a },
        };
        public static void ActBreak(State S, string boon)
        {
            if (boon == "boon_heart") S.max += 20;
            if (boon != null) S.boons.Add(boon);
            S.hp = S.max;
        }
        public static int Boons(State S, string id) => S.boons.Count(r => r == id);
        public static void NextStage(State S) { S.scrap += ScrapFloor(S.stage); S.stage++; StartStage(S); }
    }
}
