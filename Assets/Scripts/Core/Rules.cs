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
        public bool ranged, lockDef, tome, ban, alt; public int dodge, guard, grow, maxFace, summonMax, summonLag;   // summonLag: 소환을 공격과 떼어 n턴 늦게 (첫 소환 every+n턴째, 그 뒤 every턴마다)
        // 묶음 1217b: 도발(다른 열 주사위 피해 절반) / 천상 보호막(첫 피해 무효) / 깨지는 갑옷 / 행동하면 가장 큰 주사위 잠금
        public bool taunt, divine, brittle, bind;
        public bool royal, kguard;   // 눈먼 왕(근위대 보스) / 왕의 근위대 (사용자 2026-12-20)
        public bool gold;   // 황금 고블린: 맞을 때마다 쇠조각을 떨구고, 한 번 행동하면 쇠조각을 훔쳐 달아난다 (사용자 2026-12-19)
        public int barb;   // 가시: 주사위 공격에 맞을 때마다 플레이어에게 이만큼 되찌른다, 방어로 먼저 막힌다 (사용자 2026-12-20)
    }

    // 캐릭터 특성 (design/gdd/meta-progression.md §5). relic: 고유 시작 유물(시작 유물 선택 생략), storm: 트리플이면 턴당 1회 모든 앞줄에 전체 주사위 합의 절반
    public class CharDef { public string id, name, line, desc, relic; public int hp, dice = 3, rerolls, cost; public double pair, triple; public bool pierce, storm; public uint color = 0xe8c26a; public string skill = "freeze"; }

    // 면 각인 (§4): forge 벼림 / shield 방패 / key 열쇠, lv 1~2
    public class Mark { public string type; public int lv; }
    // 대장간에서 정한 출정 구성. 기본값 = 웹판과 같은 6/6/6·각인 없음·견습 기사
    public class Loadout { public int[] faces = { 6, 6, 6 }; public Mark[][] marks; public string ch = "knight"; public int ember; public int[] rust; }   // ember: 불씨 단계, rust: 주사위별 녹슨 면 비트

    public class StageDef { public int cols, rows, budget, start, every, wide;   // wide: 동시에 몬스터가 서는 열 수 상한 (0 = 제한 없음)
        public string[] pool; public string boss; }
    public class RelicDef { public string id, name, desc, tag; public uint color; public int rar, act; public Func<State, bool> cond; }   // rar 0 일반 / 1 희귀 / 2 전설, tag 대표 빌드, cond 제안 조건, act 첫 제안 막 (design/relics-50.md)

    public class Mon { public string t; public int hp, max, atk, every, cd, armor, heal, rune, ban, mode, grown, sc; public bool noScrap, hurt, rage, shield, gated, kindled, met; public MonDef Def => Rules.MON[t]; }

    // v = 눈(1~6), face = 굴려서 나온 면 번호(0~5, 눈-1), mark = 그 면의 각인(없으면 null)
    // bonus = 증강으로 더해진 주사위 (다른 색), shadow = 그림자 눈
    public class Die { public int v; public int at = Rules.Tray; public bool locked, curse, bonus, shadow, bound, perm, kept, rusty; public string kind; public Mark mark; }   // perm: 유물 주사위(꼬마·큰, 턴 수 없음), kept: 쌈지가 남긴 주사위   // kind: 임시 주사위 종류 (null = 보통), bound: 잠금 (CanUse)

    // 연출 레이어가 순서대로 재생하는 결과 이벤트 (k: dmg/armor/rune/runebreak/kill/split/charge/heal/hit/hex/boom/summon/drop/freeze)
    public struct Ev { public string k; public int c, v, b; public string t; }

    public struct Power { public int val; public string tag; public double mult; public int bse, flat; public double hand, cm; }   // bse·hand·cm·flat: 연산식 표시용 (PowerAt)

    public class State
    {
        public string ch = "knight";
        public int[] faces = { 6, 6, 6 };   // 주사위별 해금 면 수 (1..n의 눈만 나온다). 영구 주사위가 늘면 SyncFaces가 faceStart로 늘린다
        public int faceStart = 6;            // 런 중에 새로 얻은 주사위의 시작 눈 (런 = 3, 사용자 2026-12-20)
        public Mark[][] marks = new Mark[3][]; // 주사위별 면 각인 [die][face 0..5]
        public int scrap;                      // 이번 런에서 번 쇠조각 (런이 끝날 때 정산)
        public int ember; public int[] rust = new int[3];   // 불씨 단계 (design/gdd/ember-ascension.md), 주사위별 녹슨 면 비트 (bit 면-1)
        public int scrapKill, scrapFloor, scrapBoss; // 위 합계의 출처별 내역 (결과 화면 정산 줄)
        public int rcStage, rcFloor, rcKill, rcBoss, rcPerfect, rcPerfects, rcEarned;   // 황금마차 영수증: 지난 방문 때의 누계 (Rules.Receipt)
        public int perfects, pchain, pbest, scrapPerfect, pfloor;   // pfloor: 이번 층 퍼펙트 수. 콤보(pchain)는 층마다 0부터 (사용자 2026-12-17) // 퍼펙트 처치(남은 체력과 똑같은 피해) 수 / 지금 콤보 / 최고 콤보 / 퍼펙트 쇠조각 (design/achievements.md)
        public bool stormUsed, endless;   // endless: 눈먼 왕을 깨고 무한 탑을 오르는 중 (승리는 이미 확정)
        public int keep, carry, loot;          // carry: 모래주머니 이월 방어, loot: 전리품 주머니 다음 턴 주사위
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
        // 유물 50종 (design/relics-50.md)
        public int gseed, goldTurn;   // 황금 고블린 전용 시드 (전투 난수 순서를 흔들지 않는다) / 이 턴 적 차례 끝에 나타난다 (0 = 이번 층 없음)
        public int scrapGold, rcGold; // 황금 고블린 순익 (떨군 것 − 훔쳐 간 것, 런 누계) / 영수증 기준점
        public int oseed;                                         // 유물 제안 전용 시드 (주사위 굴림 순서를 흔들지 않는다)
        public bool flipUsed, bloodUsed, tossUsed, pinUsed, wardUsed, phoenixUsed, hornDone;   // 턴당/층당/런당 1회 표시
        public int honeUp, riposte, rolled, ck, siege, bandHeal;  // 숫돌 누적, 역습 다음 턴 가산, 이번 턴 리롤 수, 스킬 충전용 처치 수, 포위 감소, 붕대 층 회복
        public double crownUp;                                    // 자라는 왕관 누적 트리플 배수
        // 캐릭터 스킬·고유 유물 (design/characters-uniques.md)
        public string skillOn;                                    // 이번 턴에 발동한 스킬 (ResolvePlayer 첫머리에서 소모, 적 턴 끝에 해제)
        public int jokers, rodUsed, healPool;                     // 조커 주사위 보유 / 뇌운의 홀 층당 환급 / 염주 회복 누적
        public List<int> stash;                                   // 판돈 주머니: 다음 턴에 돌아올 눈 (안 쓴 주사위)
        public bool guard, guardNow, markRoll, aoeKill, beadsFiring, pure, phGlass;   // 기사의 방패 다음·이번 턴 / 표식 리롤 예약 / 범위 처치 / 염주 파동 중 / 방어도 무시 / 환영 거울+모래시계
        public bool[] chase, chaseNow;                            // 끈질긴 추격: 다음 턴 / 이번 턴 +4 열
        public int shardQ; public List<int> hydraQ; public int chainLeft;
        public Dictionary<string, int> rv = new Dictionary<string, int>();   // 유물 180종 상태 (RelicFx.cs)
        public List<int> fxQ;                                                  // 폭죽: 이번 턴 처치한 열 (해결 중에만)
        public List<(int c, int v)> splashQ;   // 퍼펙트 파편: (처치한 열, 양옆에 줄 피해) — ResolvePlayer 끝에서 터진다 (사용자 2026-12-17)   // 해결 중에만 쓰는 유물 피해 큐
        // 층 사이 대장장이 상점 (Core/Shop.cs, 사용자 2026-12-18)
        public List<ShopItem> shop;                                // 지금 진열 (null = 상점 밖)
        public bool shopBought;                                    // 이번 방문에 산 것이 있나 (첫 상점 선물은 뺐다, 사용자 2026-12-18)
        public int scrapSpent, shopRerolls, paidStage = -1, carved; // 런에서 쓴 쇠조각 / 이번 방문 리롤 수 / 층 쇠조각을 준 층 / 이번 런에 새긴 눈 수
    }

    public static partial class Rules
    {
        public const int Tray = -1, Def = -2;
        public const int MaxRelics = 6, KillsPerCharge = 3, MaxCharge = 1, MaxPerSlot = 5;   // 칸당 주사위 (Dice3D가 막는다)
        // 캐릭터 (허브에서 해금). 수치·목록은 design/gdd/meta-progression.md 기준으로 채운다. knight = 웹판 기본 캐릭터.
        public static readonly Dictionary<string, CharDef> CHARS = new Dictionary<string, CharDef>
        {
            ["knight"] = new CharDef { id = "knight", name = "견습 기사", line = "한 줄을 꿰뚫는 창.", hp = 30, rerolls = 2, pair = 1.5, triple = 3, pierce = true, relic = "kshield", cost = 0, color = 0xe8c26a, desc = "관통: 트리플 공격의 남는 피해가 뒤의 적에게 이어진다" },
            ["gambler"] = new CharDef { id = "gambler", name = "도박사", line = "한 번만 더. 딱 한 번만.", hp = 15, rerolls = 3, pair = 1.5, triple = 4, skill = "joker", relic = "stash", cost = 80, color = 0xffc94a, desc = "리롤 3회, 트리플 ×4. 관통 없음" },
            ["hunter"] = new CharDef { id = "hunter", name = "사냥꾼", line = "한 놈에 한 발.", hp = 20, rerolls = 2, pair = 1.5, triple = 3, skill = "aim", relic = "hmark", cost = 80, color = 0x6fdc8c, desc = "흩기: 열마다 주사위 하나씩 놓아 여러 적을 끊는다" },
            ["storm"] = new CharDef { id = "storm", name = "폭풍술사", line = "셋이 모이면 하늘이 연다.", hp = 20, rerolls = 2, pair = 1.5, triple = 2, storm = true, skill = "bolt", relic = "stormrod", cost = 120, color = 0x6cc4ff, desc = "폭풍: 어느 칸이든 트리플이면 턴당 1회, 모든 앞줄에 전체 주사위 합의 절반" },
            // 기본 캐릭터 (처음부터 보유): 리롤 3회, 빙결 대신 다른 스킬
            ["mystic"] = new CharDef { id = "mystic", name = "환술사", line = "방금 뭘 하려고 했더라?", hp = 20, rerolls = 3, pair = 1.5, triple = 3, skill = "confuse", relic = "phantom", cost = 0, color = 0xc9a7ff, desc = "리롤 3회. 스킬 혼란(최대 1회, 3처치마다 충전): 이번 적 턴에 공격하려던 적이 넘어가고 대기가 처음부터" },
            ["monk"] = new CharDef { id = "monk", name = "수도사", line = "숨을 고르면 상처도 닫힌다.", hp = 20, rerolls = 3, pair = 1.5, triple = 3, skill = "heal", relic = "beads", cost = 0, color = 0xff8fb1, desc = "리롤 3회. 스킬 회복: 적 턴이 오기 전 최대 체력의 30% 회복" },
        };
        public static readonly string[] CharOrder = { "knight", "mystic", "monk", "gambler", "hunter", "storm" };
        public static string SkillName(string skill) => skill == "confuse" ? "혼란" : skill == "heal" ? "회복" : skill == "joker" ? "조커" : skill == "aim" ? "조준" : skill == "bolt" ? "낙뢰" : "빙결";
        // 스킬이 이번 턴에 켜져 있나 (장전 중 미리보기 포함). design/characters-uniques.md 2-1
        public static bool SkillLive(State S, string k) => S.skillOn == k || S.freeze && Ch(S).skill == k;
        public static bool PerfectParry = true;   // 퍼펙트 패링 (사용자 2026-12-21): 이번 적 턴 공격 합 == 방어 → 피해 0, 공격한 앞 적마다 자기 공격만큼 되맞는다
        public const bool PerfectPipSum = true;   // 눈 합 퍼펙트: 주사위 눈의 순수 합 == 남은 체력이어도 퍼펙트 (사용자 2026-12-20)
        public static bool PerfectSplash = true;   // 퍼펙트 파편 on/off (옛 유물 테스트는 끄고 측정)
        public static bool UniqueOn = true;   // 측정·옛 테스트용: false면 사냥꾼의 표식 말고는 고유 유물 없이 시작 (웹판 패리티)
        public static int HealAmt(State S) => JsRound(S.max * .3);
        public static CharDef Ch(State S) => CHARS[S.ch];
        // 쇠조각 (§2)
        public const int ScrapKill = 1, ScrapBoss = 28, ScrapMin = 15;   // 쇠조각 약 30% 감소, 정수 (사용자 2026-12-18): 보스 40→28, 층 돌파 3.5×층, 퍼펙트 최대 2
        public static bool ShopFloor(int stage) => true;   // 상점은 매 층을 깨면 (사용자 2026-12-20, 예전 각 막 3층·6층)
        public const int PerfectCap = 2; public const string PerfectId = "perfect";   // Ev burst t (유물이 아님)   // 퍼펙트 처치 쇠조각 = 지금 콤보 (1, 2, 2, 2, …)
        public static int ScrapFloor(int stage) => JsRound(3.5 * (stage % 6 + 1));   // 막마다 4,7,11,14,18,21 (예전 5×층의 약 70%)
        public const double SettleRate = .24;   // 런 쇠조각 → 대장간 쇠조각 환산 (사용자 2026-12-19 "다 깨면 200 정도"): 봇 측정 완주 번 총량 약 830 (처치·보스·퍼펙트 ~610 + 층 225) × .24 ≈ 200. 런 안 상점 경제는 그대로
        public static int ScrapSettle(State S) { int e = JsRound((S.scrap + S.scrapSpent) * SettleRate); return S.ember > 0 ? JsRound(Math.Max(ScrapMin, e) * (1 + .1 * S.ember)) : Math.Max(ScrapMin, e); }   // 번 총량 기준 (상점에서 쓴 것도 정산에 든다)   // 불씨 단계당 +10%
        // 황금 고블린 (사용자 2026-12-19: 5% 이하, 2막부터, 한 턴만 산다, 때릴수록 많이 떨군다)
        public const double GoldChance = .04; public const int GoldHit = 2;
        public static int GoldBonus(int stage) => 3 + 3 * Act(stage);   // 처치 보너스 (2막 6, 3막 9)
        public static int GoldSteal(int stage) => 3 + 3 * Act(stage);   // 달아나며 훔치는 양 (가진 만큼까지)
        public const int EmberMax = 6;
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
            M(new MonDef { id = "orc", name = "오크", hp = 36, atk = 11, every = 5, cost = 6, desc = "느리지만 한 방이 크다. 5턴째에 맞춰 방어하자." });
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
            M(new MonDef { id = "blindking", name = "눈먼 왕", hp = 125, atk = 12, every = 3, royal = true, boss = true, cost = 0, desc = "보스. 1페이즈: 뒤 칸으로 물러나 근위대 5명을 앞세우고(손댈 수 없음) 3턴마다 특수 몹을 부른다. 근위대를 모두 쓰러뜨리면 2턴 동안 비틀거린다(공격 기회). 체력이 절반 아래면 2페이즈: 앞에서 싸우며 2턴마다 폭탄벌레 2마리, 3턴마다 룬 보호막." });
            // 왕의 근위대: 눈먼 왕 1페이즈에 다섯 열 앞에 선다. 나오자마자 창을 세우고 다음 적 턴에 공격 (공격력 5 고정), 저마다 특수 기믹
            M(new MonDef { id = "kg_shield", name = "근위 방패병", hp = 12, atk = 5, every = 3, cost = 0, kguard = true, armor = 1, guard = 2, desc = "왕의 근위대. 방어도 1, 양옆 열 앞줄 방어도 +2." });
            M(new MonDef { id = "kg_rune", name = "근위 룬창병", hp = 12, atk = 5, every = 3, cost = 0, kguard = true, rune = true, desc = "왕의 근위대. 룬 보호막: 표시된 눈이 그 열에 있어야 피해가 들어간다." });
            M(new MonDef { id = "kg_shade", name = "근위 그림자창", hp = 9, atk = 5, every = 3, cost = 0, kguard = true, dodge = 3, desc = "왕의 근위대. 주사위 3개 이상이 놓인 공격은 피한다." });
            M(new MonDef { id = "kg_wraith", name = "근위 망령창", hp = 9, atk = 5, every = 3, cost = 0, kguard = true, maxFace = 4, desc = "왕의 근위대. 5·6의 눈이 섞인 공격은 통과한다." });
            M(new MonDef { id = "kg_holy", name = "근위 성기사", hp = 10, atk = 5, every = 3, cost = 0, kguard = true, divine = true, desc = "왕의 근위대. 천상의 보호막: 첫 피해 한 번 무효." });
            M(new MonDef { id = "bomb", name = "폭탄벌레", hp = 8, atk = 14, every = 4, boom = true, cost = 4, desc = "4턴 뒤 크게 터지고 사라진다. 터지기 전에 잡거나 막자." });
            M(new MonDef { id = "thief", name = "자물쇠 도둑", hp = 9, atk = 2, every = 3, cost = 4, back = true, bind = true, desc = "행동하면 다음 턴 가장 큰 주사위가 잠긴다." });
            M(new MonDef { id = "brute", name = "도발꾼 트롤", hp = 18, atk = 3, every = 3, cost = 5, taunt = true, desc = "도발: 다른 열의 주사위 피해가 절반." });
            M(new MonDef { id = "paladin", name = "빛의 수호병", hp = 8, atk = 4, every = 3, cost = 4, divine = true, desc = "천상의 보호막: 첫 피해 한 번 무효." });
            M(new MonDef { id = "ironclad", name = "철갑 기사", hp = 12, atk = 5, every = 3, cost = 5, armor = 5, brittle = true, desc = "갑옷 5: 한 번 뚫리면 깨져 0이 된다." });
            M(new MonDef { id = "goldgob", name = "황금 고블린", hp = 12, atk = 0, every = 1, cost = 0, reinfOnly = true, gold = true, desc = "2막부터 드물게 나타난다. 맞을 때마다 쇠조각 2개를 떨구고 잡으면 더 준다. 다음 적 차례에 쇠조각을 훔쳐 달아난다." });
            // 3막 재밸런스 (사용자 2026-12-20): 속공 잡몹 + 가시 기믹몹
            M(new MonDef { id = "rat", name = "굶주린 쥐떼", hp = 5, atk = 2, every = 1, cost = 1, desc = "속공: 매 턴 문다. 약하지만 떼로 몰려온다." });
            M(new MonDef { id = "briar", name = "가시 기사", hp = 11, atk = 4, every = 3, cost = 4, barb = 3, desc = "가시 갑옷: 주사위 공격으로 때릴 때마다 3 피해를 되돌려준다(방어로 막을 수 있다). 한 칸에 몰아 한 번에 잡자." });
            M(new MonDef { id = "lich", name = "리치 왕", hp = 115, atk = 10, every = 3, summon = "skel", alt = true, boss = true, cost = 0, desc = "보스. 3턴마다 행동한다: 공격 → 해골 방패병 소환 → 공격 … 번갈아." });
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
            // 2막 검은 탑 (stage 6–11), 3막 눈먼 궁정 (12–17): 전 층 6열(wide 열만 동시에 선다). 난이도는 새 종류와 곡선(HpK/AtkK)이 만든다
            // 2026-12-19 예산 축소 (2막 24,24,30,32,40,26 → 18,18,24,26,30,20 / 3막 → 20,20,26,28,32,22): 2막 중반~3막 보스가 25분 걸려 늘어짐 (사용자)
            // 2026-12-19 일반층 6열 채움 (사용자 "2막부터 열에 몹들이 다 비어있음", 난이도 상승 감수 선택): 2·3막 일반층 wide 6, start 7(예산이 먼저 바닥나 몬스터가 모두 시작부터 선다). 보스층·예산·증원은 그대로. 봇 2막 클리어 47→21%
            // 2026-12-20 2막 일반층 젠량 상향 (사용자 "2막 일반층 젠량 똑같은거 같은데"): 박쥐 2장 + 예산 28/30/36/44/52, start 10~13 → 층당 11~17마리. 기댓값 계산기(4주사위, 유물 1.45배 가정) 필요 스펙 18/18/22/31/32% — 1막(11~46%)과 3막(유물 1.9배 13~50%) 사이
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 28, start = 10, every = 3, pool = new[] { "bat", "bat", "goblin", "imp", "skel", "rune", "archer" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 30, start = 10, every = 3, pool = new[] { "bat", "bat", "goblin", "imp", "skel", "split", "archer", "shade", "ironclad" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 36, start = 11, every = 2, pool = new[] { "bat", "bat", "goblin", "imp", "skel", "rune", "priest", "archer", "shade", "warden", "paladin" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 44, start = 12, every = 2, pool = new[] { "bat", "bat", "imp", "hexer", "orc", "bomb", "archer", "shade", "warden", "ghoul", "brute", "ironclad" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 52, start = 13, every = 2, pool = new[] { "bat", "bat", "imp", "rune", "hexer", "orc", "bomb", "archer", "shade", "warden", "ghoul", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 20, start = 5, every = 2, pool = new[] { "imp", "skel", "shade", "warden", "ghoul", "orc", "brute" }, boss = "archmage" },
            // 3막 2026-12-19 (사용자 "빌드 다 쌓였을 때라 3막이 젤 쉬움"): 채우기 몹(고블린·해골·분열·궁수)을 빼고 층마다 빌드를 시험하는 기믹 몹을 둘 이상 섞는다 — 회피(그림자·망령), 보호막(수호병·룬), 갑옷(철갑), 도발(트롤), 잠금(간수·도둑), 성장(구울)
            // 3막 13~17층 (사용자 2026-12-20): 속공 잡몹(쥐떼 1턴·박쥐 2턴·임프)을 풀에 여러 장 넣어 많이 나오게, 14층부터 가시 기사
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 34, start = 10, every = 2, pool = new[] { "rat", "rat", "rat", "bat", "bat", "imp", "shade", "wraith", "paladin", "ghoul", "orc" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 36, start = 10, every = 2, pool = new[] { "rat", "rat", "rat", "bat", "bat", "imp", "briar", "briar", "warden", "ironclad", "wraith", "jailer", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 42, start = 11, every = 1, pool = new[] { "rat", "rat", "rat", "bat", "bat", "imp", "briar", "priest", "warden", "ghoul", "wraith", "jailer", "runeknight", "ironclad", "brute" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 46, start = 11, every = 1, pool = new[] { "rat", "rat", "rat", "bat", "bat", "imp", "briar", "briar", "hexer", "orc", "bomb", "shade", "ghoul", "wraith", "jailer", "runeknight", "paladin", "thief" } },
            new StageDef { cols = 6, wide = 6, rows = 4, budget = 50, start = 12, every = 1, pool = new[] { "rat", "rat", "rat", "bat", "bat", "imp", "imp", "briar", "briar", "orc", "bomb", "shade", "warden", "ghoul", "wraith", "jailer", "runeknight", "brute", "ironclad" } },
            new StageDef { cols = 6, wide = 4, rows = 4, budget = 24, start = 5, every = 2, pool = new[] { "imp", "shade", "ghoul", "wraith", "runeknight", "orc", "paladin" }, boss = "blindking" },
        };
        // 다음 행동이 특수 행동인가 (대기 동그라미 색): 0 없음 / 1 소환 / 2 회복 / 3 방해
        public static int SpecialNext(Mon m) { var T = MON[m.t]; if (T.alt) return m.mode == 1 ? 1 : 0; if (T.summon != null && T.summonLag == 0) return 1; if (m.heal > 0) return 2; if (T.hex || T.bind || T.lockDef || T.tome) return 3; if (T.gold) return 4; return 0; }
        public static int Act(int stage) => stage / 6;                                    // 0,1,2
        public static bool ActEnd(int stage) => stage % 6 == 5;   // 3막 끝은 무한 탑으로 이어 오를 때만 지난다
        // 무한 탑 (사용자 2026-12-19 "뒤에 무한모드", 12-20 "계속 쏟아지고 웨이브마다 체력 강화"): 층 = 웨이브. 보스 아닌 모든 몬스터(기믹 포함)가 6열로 매 턴 증원,
        // 체력은 3막 마지막 층 기준 × EndlessHpX^웨이브. 6웨이브마다 보스(리치→대마법사→눈먼 왕 순환)
        public static readonly string[] EndlessBoss = { "lich", "archmage", "blindking" };
        public const int EndlessBudget = 36; public const double EndlessHpX = 1.2;   // 처음 요청 1.5배 → 사용자 12-20 "재밌는 밸런스로 점진성 강화"에 맞춰 웨이브마다 ×1.2 (5웨이브 2.5배, 10웨이브 6.2배)
        static StageDef[] endless;   // MON이 정적 생성자에서 채워진 뒤에 만든다
        static StageDef[] Endless18()
        {
            var pool = MON.Values.Where(d => !d.boss && d.cost > 0).Select(d => d.id).ToArray();
            return Enumerable.Range(0, 18).Select(i => new StageDef { cols = 6, wide = 6, rows = 4, budget = EndlessBudget, start = 7, every = 1, pool = pool, boss = i % 6 == 5 ? EndlessBoss[i / 6] : null }).ToArray();
        }
        public static StageDef Stage(int s) => s < STAGES.Length ? STAGES[s] : (endless ??= Endless18())[(s - STAGES.Length) % 18];
        public static int Wave(int s) => s - STAGES.Length + 1;   // 무한 19층 = 1웨이브
        public static bool Endless(int stage) => stage >= STAGES.Length;
        // 막 톱니 곡선: 1막은 예전 선형 그대로(패리티), 2·3막은 막 첫 층에서 낮아졌다가 완만히 오른다
        public static double Act1HpF = .1;   // 1막 층당 체력 +10% (사용자 2026-12-21, 웹판 .2)
        public static bool Inflate = true;   // 측정용: false = 묶음 1217b 이전 곡선
        public static double HpK(int s) { if (Endless(s)) return HpK(STAGES.Length - 1) * Math.Pow(EndlessHpX, Math.Min(Wave(s), 60)); int a = s / 6, f = s % 6; return a == 0 ? 1 + Act1HpF * s : Inflate ? 1.3 + .5 * a + .22 * f + Act3Hp * (a / 2) : 1.2 + .4 * a + .12 * f; }   // 무한: 60웨이브에서 배율 멈춤 (체력 int 넘침 방지)
        public static double AtkK(int s) { int a = s / 6, f = s % 6; return a == 0 ? 1 + .15 * s : Inflate ? 1.15 + .35 * a + .12 * f + (Act3Atk + Act3AtkF * f) * (a / 2) : 1.1 + .3 * a + .08 * f; }
        public static double Act3Hp = .5, Act3Atk = .55, Act3AtkF = .08, BossHp23 = .75;   // 3막 추가 (사용자 2026-12-19 "3막은 훨씬 어렵지만 빌드로 깨게"). 2·3막 보스는 체력 ×.75, 3막 공격 추가는 보스 제외(눈먼 왕 한 방이 15체력 캐릭터를 넘지 않게) — 보스 층이 봇 기준 28턴으로 막 시간의 3분의 1이었다
        // 3막 층별 배율 (사용자 2026-12-20 "1막보다 어렵게", 기댓값 계산기로 맞춤): 13~17층 일반 몬스터 체력·공격에 곱한다. 보스·18층·무한 모드는 1
        public static readonly double[] Act3HpX = { 1, 1.5, 1.75, 2, 1.9, 1 }, Act3AtkX = { 1, 1.25, 1.4, 1.5, 1.45, 1 };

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

        static RelicDef RD(string id, string name, uint color, int rar, string tag, string desc, Func<State, bool> cond = null, int act = 0) => new RelicDef { id = id, name = name, color = color, rar = rar, tag = tag, desc = desc, cond = cond, act = act };
        // 등급 0 일반 / 1 희귀 / 2 전설 (봇 실측 위력 기준, decisions.md 2026-12-17). tag = 빌드 끌림용 대표 태그 ("대응"·"성장"은 끌림 없음)
        public static readonly RelicDef[] RELICS =
        {
            RD("echo", "메아리 종", 0x7fd1ff, 2, "광역", "턴마다 굴린 주사위 총합의 1/3을 모든 앞줄 적에게"),
            RD("mirror", "페어 확대경", 0xc9a7ff, 1, "모으기", "페어 칸 ×1.5"),
            RD("crown", "트리플 왕관", 0xffc94a, 2, "모으기", "트리플 칸 ×1.5"),
            RD("weight", "납 추", 0xb0b8c4, 1, "리롤", "다시 굴리기 턴당 +1회"),
            RD("fourth", "네 번째 주사위", 0xf6ecd6, 2, "주사위", "매 턴 주사위 4개"),
            RD("thorns", "가시 갑옷", 0x8fd16a, 0, "방어", "공격받을 때마다 그 적에게 4 피해"),
            RD("iron", "철 방패", 0x6cc4ff, 1, "방어", "매 턴 방어 4를 갖고 시작"),
            RD("fang", "흡혈 송곳니", 0xff6b6b, 0, "처치", "적을 처치할 때마다 체력 3 회복"),
            RD("odd", "홀수 부적", 0xff9f43, 0, "눈값", "공격에 쓴 홀수 눈 주사위마다 +2 피해"),
            RD("six", "육면 인장", 0xffd76e, 0, "눈값", "공격에 쓴 6 주사위마다 +4 피해", S => S.faces.Max() >= 6),   // 6의 눈이 없으면 제외
            RD("glass", "모래시계", 0xe0c48c, 0, "템포", "층 시작 시 배치된 적의 행동 대기 +2턴"),
            RD("hammer", "거인의 망치", 0xd08b5b, 1, "흩기", "열에 혼자 놓인 공격 주사위는 ×2 (다른 배수와 곱)"),
            RD("grail", "생명의 성배", 0xff8fb1, 0, "방어", "최대 체력 +15, 즉시 15 회복"),
            RD("arrow", "관통 화살촉", 0x9ad0c2, 1, "대응", "적의 방어도 무시"),
            // 2026-12-16 증강 (design/decisions.md)
            RD("shadow", "따라쟁이 주사위", 0x8a7fb5, 2, "주사위", "주사위 +1. 가장 낮은 눈을 그대로 따라 한다"),
            RD("pouch", "하나 남겨 두기", 0xc8a26b, 2, "주사위", "남긴 가장 큰 주사위가 다음 턴에 그 눈 그대로 +1개"),
            // 주사위 수를 늘리는 유물은 전부 전설 (사용자 2026-12-17)
            RD("brim", "가득 차면 하나 더", 0x7fe0d0, 2, "스킬", "스킬 충전이 가득 차 있으면 주사위 +1"),
            RD("joker", "만능 1", 0xff7fb0, 2, "모으기", "눈 1은 족보 판정에서 아무 눈이 된다 (합은 1)"),
            RD("ladder", "꿰뚫는 스트레이트", 0x7fb2ff, 1, "모으기", "스트레이트 공격도 관통한다"),
            RD("fork", "쌍갈래 창", 0xe07a5f, 1, "광역", "투페어·풀하우스 피해의 절반이 양옆 앞줄에도", S => BaseDice(S) >= 4),
            RD("parry", "받아치기", 0x8fb8de, 0, "방어", "막아낸 피해만큼 그 적에게 되돌려 준다"),
            RD("spike", "가시 바닥", 0xb86f50, 0, "광역", "앞 타일로 내려온 적은 6 피해 (1은 남긴다)"),
            // 2026-12-17 묶음 (design/augment-ideas.md 3절)
            RD("allin", "올인", 0xf05a5a, 1, "모으기", "공격 주사위 3개 이상을 전부 한 칸에 놓으면 관통"),
            RD("ricochet", "튕겨 나간 한 발", 0xc0c8d8, 1, "흩기", "혼자 놓인 주사위로 처치하면 남은 피해가 옆 열로 튄다"),
            RD("buckler", "양손 방패", 0x9fb4c8, 0, "방어", "공격칸의 1·2 주사위는 그 눈만큼 방어도 준다"),
            RD("nearrune", "대충 맞는 열쇠", 0xa48bd6, 0, "대응", "룬은 눈 ±1도 맞는 것으로 친다"),
            RD("sandbag", "모래주머니", 0xc9a46a, 1, "방어", "적 턴 뒤 남은 방어의 절반을 다음 턴으로 (최대 10)"),
            RD("breath", "아껴 둔 리롤 방패", 0x8ad6e6, 0, "리롤", "턴을 끝낼 때 남은 다시 굴리기마다 방어 +2"),
            RD("loot", "전리품 주머니", 0xe6b35a, 2, "처치", "한 턴에 2마리 이상 처치하면 다음 턴 주사위 +1"),
            // 2026-12-17 유물 50종 (design/relics-50.md)
            RD("halfstep", "아주 작은 스트레이트", 0x9bc4a8, 0, "흩기", "주사위 2개뿐인 칸의 연속한 두 눈은 ×1.5 (다른 배수와 곱)"),
            RD("stairs", "계단 지팡이", 0x7fa8e0, 1, "모으기", "스트레이트·롱 스트레이트 칸 ×1.5"),
            RD("twopair", "투페어 반지", 0xd4a5e8, 0, "모으기", "투페어 칸 ×1.5", S => BaseDice(S) >= 4),
            RD("feast", "가득 찬 식탁", 0xe8b46a, 1, "모으기", "풀하우스·포카드·파이브카드 칸 ×1.5", S => BaseDice(S) >= 5),
            RD("pairguard", "짝꿍 방패", 0x8fc0e8, 0, "방어", "족보가 선 공격칸마다 방어 +3"),
            RD("volley", "일제 사격", 0xc9d46a, 0, "흩기", "공격칸 3곳 이상에 나눠 놓으면 칸마다 +3"),
            RD("lonekey", "외톨이 열쇠", 0xb8a0e0, 0, "흩기", "혼자 놓인 주사위는 룬을 무시한다"),
            RD("siege", "포위 진형", 0xa0b070, 1, "흩기", "주사위를 놓은 공격칸 1곳마다 이번 적 턴 적 공격 하나당 피해 −1"),
            RD("domino", "도미노", 0xeeeeee, 1, "흩기", "왼쪽 열에서 처치하면 바로 오른쪽 열 피해 ×1.5"),
            RD("hone", "숫돌", 0xa8a8b8, 1, "흩기", "혼자 놓인 주사위로 처치할 때마다 혼자 놓인 주사위 +1 (런 동안, 최대 +3)"),
            RD("vanguard", "선봉의 깃발", 0xe06a5a, 1, "흩기", "공격칸이 2곳 이상이면 가장 왼쪽 칸 ×1.5"),
            RD("chase", "끈질긴 추격", 0xc08850, 0, "흩기", "처치하지 못한 공격칸의 열은 다음 턴 그 열 공격 +4"),
            RD("tiny", "꼬마 주사위", 0x9ee0c8, 2, "주사위", "매 턴 1~3만 나오는 주사위 +1", S => S.faces.Max() >= 5),
            RD("bigdie", "큰 주사위", 0xf0a060, 2, "주사위", "매 턴 4~6만 나오는 주사위 +1, 다시 굴리기 −1"),
            RD("oath", "광전사의 맹세", 0xd04040, 2, "주사위", "주사위 +2. 방어칸 주사위는 방어를 주지 않는다"),
            RD("flip", "뒤집개", 0xe0d070, 0, "리롤", "턴당 1회: 트레이 주사위 하나를 반대 면(7−눈)으로 (가운데 클릭·T)", S => S.faces.Max() >= 6),
            RD("pin", "고정하면 +1", 0xb0c0d0, 1, "리롤", "다시 굴릴 때 고정한 주사위 하나가 눈 +1 (턴당 1회)"),
            RD("blood", "피의 계약", 0xb02030, 0, "리롤", "리롤이 떨어지면 체력 3으로 한 번 더 (턴당 1회)"),
            RD("toss", "통째로 다시", 0xf0c040, 1, "리롤", "모든 주사위가 트레이에 있고 고정이 없으면 다시 굴리기를 쓰지 않음 (턴당 1회)"),
            RD("calm", "한 번에 간다", 0x90d0e0, 0, "리롤", "다시 굴리지 않은 턴, 모든 공격칸 피해 ×1.5"),
            RD("even", "짝수 부적", 0x60b0f0, 0, "눈값", "공격에 쓴 짝수 눈 주사위마다 +2"),
            RD("smallfry", "작은 고추", 0xf05030, 0, "눈값", "주사위 2개 이상, 눈 합 5 이하인 공격칸 ×2"),
            RD("lucky7", "행운의 7", 0x50d070, 0, "흩기", "눈 합이 정확히 7인 칸은 ×2.5 (족보 배수와 곱한다)"),
            RD("ace", "1은 사실 4", 0xf0e0a0, 1, "눈값", "공격에 쓴 1은 합에서 4로 친다 (족보는 1)"),
            RD("wild6", "만능 6", 0xffd040, 2, "모으기", "6은 족보 판정에서 아무 눈이 된다 (합은 6)"),
            RD("brand", "대장장이 인두", 0xe07030, 0, "각인", "각인된 면이 나온 주사위 +3", S => S.marks.Any(m => m != null && m.Any(x => x != null))),
            RD("chains", "풀린 사슬", 0x8090a0, 0, "대응", "저주받은 주사위는 6이 되고, 잠긴 주사위·방어칸도 쓸 수 있다", S => PoolAhead(S, "hexer", "thief", "jailer")),
            RD("bash", "방패 밀치기", 0x7090c0, 1, "방어", "이번 턴 공격할 적 모두에게 방어칸 눈 합만큼 피해"),
            RD("gate", "무쇠 성문", 0x707880, 1, "방어", "공격을 전부 막아내면 그 적의 행동 대기 +1 (보스 제외, 같은 적 연속 불가)"),
            RD("bandage", "붕대", 0xf0f0e0, 0, "방어", "공격을 받았는데 체력을 잃지 않은 적 턴마다 체력 2 (층당 6)"),
            RD("riposte", "역습의 방패", 0x5080e0, 2, "방어", "공격을 막아낸 적 턴 뒤 남은 방어가 다음 턴 첫 공격칸에 더해진다 (최대 8)"),
            RD("ward", "수호 부적", 0xf0e080, 1, "방어", "층마다 처음 받는 공격에서 피해 8을 막는다"),
            RD("overkill", "남은 힘 넘기기", 0xe08040, 1, "처치", "처치하고 남은 피해의 절반이 같은 열 뒤 적에게", S => !Ch(S).pierce),
            RD("axe", "처형인의 도끼", 0x903030, 1, "처치", "체력이 1/3 이하인 적에게 주사위 피해 ×2"),
            RD("hydra", "연쇄 번개", 0x80e0ff, 2, "광역", "처치할 때마다 오른쪽(없으면 왼쪽) 열 앞 적에게 5 (턴당 4번)"),
            RD("shard", "룬 파편", 0xa080f0, 1, "광역", "룬을 깨면 모든 앞줄 적에게 (룬 숫자 × 2) 피해"),
            RD("twinbolt", "쌍둥이 번개", 0x70c0ff, 1, "광역", "서로 다른 두 공격칸에 족보가 서면 모든 앞줄에 6", S => BaseDice(S) >= 4),
            RD("coil", "충전 코일", 0x60e0b0, 1, "스킬", "트리플 이상이 서면 스킬 충전 +1 (턴당 1회)"),
            RD("horn", "사냥 나팔", 0xc0a060, 0, "스킬", "층마다 첫 스킬 충전은 처치 2번이면 된다"),
            RD("eye", "폭풍의 눈", 0x6080ff, 0, "스킬", "스킬을 쓸 때 모든 앞줄 적에게 6 피해"),
            RD("timethief", "시간 도둑", 0xc0b0e0, 0, "템포", "처치 뒤 내려온 적은 행동 대기 +1"),
            RD("growcrown", "자라는 왕관", 0xffb020, 2, "성장", "공격칸에 트리플 이상을 세울 때마다 트리플 이상 배수 +0.2 (런 동안, 최대 ×2)"),
            RD("ram", "파성퇴", 0x806040, 1, "대응", "주사위 3개 이상 놓인 칸은 회피와 천상 보호막을 무시", null, 1),
            RD("prism", "무지개 프리즘", 0xf080f0, 2, "모으기", "눈이 모두 다른 칸(3개 이상)은 주사위 수만큼 배수 (스트레이트와 곱한다)"),
            RD("resonance", "같은 족보 합창", 0x90f0d0, 2, "모으기", "같은 족보가 두 공격칸 이상에 서면 그 칸들 ×1.5"),
            RD("chainrx", "족보 릴레이", 0xf0a0c0, 2, "모으기", "족보가 선 공격칸마다 오른쪽 공격칸들 ×1.25 (쌓여서 곱)"),
            RD("catapult", "투석기", 0xa07050, 0, "광역", "트리플 이상 피해의 1/3이 그 열 맨 뒤 적에게 (1은 남긴다)"),
            RD("phoenix", "불사조 깃털", 0xff7040, 2, "방어", "런에 한 번, 쓰러지면 체력 절반으로 일어난다"),
            // 2026-12-17 유물 180종 (design/relics-180.md, 사용자 "센스있게 180종", 처음부터 전부 해금)
            RD("bigpair", "큰 짝", 0x81a4ea, 0, "모으기", "5·5나 6·6 페어 칸 ×1.5", S => S.faces.Max() >= 5),
            RD("lowpair", "작은 짝", 0xea819a, 0, "모으기", "1·1이나 2·2 페어 칸 ×2"),
            RD("snakeeyes", "1 두 개는 6 두 개", 0x81eac6, 1, "모으기", "1이 2개 이상인 칸은 1을 6으로 셈한다 (족보는 그대로)"),
            RD("stepwall", "계단식 방벽", 0xea81c2, 0, "모으기", "스트레이트가 선 공격칸마다 방어 +그 칸 주사위 수×2"),
            RD("longjump", "멀리뛰기", 0xbcea81, 2, "모으기", "롱 스트레이트 칸 피해가 양옆 열 앞 적에게도 같은 만큼"),
            RD("oddeven", "홀짝 맞추기", 0xea81c3, 0, "모으기", "주사위 3개 이상이 모두 홀수거나 모두 짝수인 칸 ×1.25"),
            RD("pyramid", "피라미드", 0xadea81, 2, "모으기", "페어와 트리플 이상이 서로 다른 공격칸에 함께 서면 모든 공격칸 ×1.5", S => BaseDice(S) >= 5),
            RD("crescendo", "점점 세게", 0xac81ea, 1, "모으기", "공격칸 족보 배수가 왼쪽부터 커지면 (2곳 이상) 가장 오른쪽 칸 ×2"),
            RD("fivefinger", "다섯 개 탑", 0x81eacf, 1, "모으기", "주사위 5개를 놓은 칸은 ×2", S => BaseDice(S) >= 5),
            RD("fhheal", "집들이 선물", 0x81eabc, 0, "모으기", "풀하우스가 서면 체력 4 회복"),
            RD("quadwall", "네 겹 방패", 0x81b3ea, 1, "모으기", "포카드 이상이 서면 그 칸 눈 합만큼 방어", S => BaseDice(S) >= 4),
            RD("fivebell", "네 쌍둥이 종", 0xe3ea81, 2, "모으기", "포카드 이상이 서면 모든 앞줄 적에게 그 칸 피해의 절반", S => BaseDice(S) >= 4),
            RD("tripleroll", "삼세판", 0xea81b9, 1, "모으기", "트리플 이상이 서면 다음 턴 리롤 +1"),
            RD("lonewolf", "외로운 늑대", 0x81ea83, 2, "흩기", "공격칸이 2곳 이상이고 모두 주사위 1개씩이면 칸마다 ×2"),
            RD("sniper", "혼자 온 6", 0xeac681, 0, "흩기", "혼자 놓인 6은 방어도를 무시한다", S => S.faces.Max() >= 6),
            RD("scatter", "흩뿌리기", 0x8cea81, 1, "흩기", "공격칸 4곳 이상에 나눠 놓으면 칸마다 +5", S => BaseDice(S) >= 4),
            RD("edges", "양 끝 지킴이", 0xea81b0, 0, "흩기", "맨 왼쪽·맨 오른쪽 열의 공격칸 ×1.5"),
            RD("bullseye", "한가운데", 0xa6ea81, 0, "흩기", "가운데 열 공격칸 ×1.5 (열이 짝수면 가운데 두 열)"),
            RD("checker", "한 칸 띄우기", 0x81a5ea, 0, "흩기", "공격칸이 2곳 이상이고 서로 붙어 있지 않으면 칸마다 ×1.3"),
            RD("onepunch", "몰빵", 0xac81ea, 2, "흩기", "방어칸까지 비우고 공격칸 1곳에만 주사위 2개 이상을 놓으면 ×1.5"),
            RD("twinshot", "똑같이 나눠 치기", 0x81eae2, 1, "흩기", "공격칸이 딱 2곳이고 두 칸 눈 합이 같으면 둘 다 ×2"),
            RD("pickoff", "약한 놈부터", 0x8192ea, 0, "흩기", "앞줄 적이 2마리 이상일 때, 체력이 가장 낮은 적의 열 공격칸 ×1.5"),
            RD("giantslayer", "센 놈부터", 0x818eea, 0, "흩기", "앞줄 적이 2마리 이상일 때, 체력이 가장 높은 적의 열 공격칸 ×1.5"),
            RD("soloheal", "혼자서도 잘해요", 0x81ea8b, 0, "흩기", "혼자 놓인 주사위로 처치할 때마다 체력 2"),
            RD("spreadguard", "산개 방어", 0x81eac9, 0, "흩기", "주사위를 놓은 공격칸 1곳마다 방어 +2"),
            RD("thickskin", "두꺼운 피부", 0xead681, 1, "방어", "적 공격 하나당 받는 피해 −1"),
            RD("heavysix", "육중한 방패", 0x8481ea, 0, "방어", "방어칸의 6은 9로 친다", S => S.faces.Max() >= 6),
            RD("openguard", "선빵 방어", 0xea81e1, 0, "방어", "층 첫 턴 방어 +10"),
            RD("tempered", "단련된 갑옷", 0xeab781, 1, "방어", "공격받을 때마다 이번 층 매 턴 시작 방어 +1 (최대 +6)"),
            RD("ironwill", "강철 의지", 0x81ea9c, 2, "방어", "한 번에 받는 피해는 최대 8"),
            RD("tumble", "구르기", 0x9981ea, 1, "방어", "적 공격 3번째마다 피한다"),
            RD("stance", "반격 자세", 0xea81b4, 0, "방어", "방어칸 주사위 하나당 다음 턴 첫 공격칸 +2"),
            RD("bunker", "벙커", 0xbeea81, 1, "방어", "방어칸에 주사위 3개 이상이면 이번 적 턴 받는 피해 절반"),
            RD("killstreak", "연속 처치", 0x81eac0, 2, "처치", "한 턴에 처치한 수만큼 다음 턴 첫 공격칸 ×(1+0.25×처치 수)"),
            RD("vampstaff", "흡혈 지팡이", 0xea8c81, 1, "처치", "주사위로 처치하고 남은 피해만큼 체력 회복 (턴당 최대 3)"),
            RD("finisher", "마무리 일격", 0xea81bc, 1, "처치", "주사위 공격을 받고 체력 4 이하로 남은 적은 쓰러진다 (보스 제외, 퍼펙트는 아님)"),
            RD("rerollbank", "3킬에 리롤 하나", 0x9eea81, 0, "처치", "층에서 처치 3번마다 다음 턴 리롤 +1"),
            RD("bloodrage", "피의 분노", 0x819bea, 0, "처치", "처치할 때마다 이번 턴 그 오른쪽 공격칸들 +3 (쌓임)"),
            RD("exact", "딱 맞게", 0xc0ea81, 0, "처치", "퍼펙트 처치(남은 체력과 같은 피해)마다 체력 2"),
            RD("momentum", "탄력", 0xc3ea81, 1, "처치", "직전 턴에 처치했으면 이번 턴 모든 공격칸 ×1.25"),
            RD("quake", "지진", 0xea81b3, 2, "광역", "트리플 이상이 서면 모든 앞줄 적에게 그 칸 눈 합"),
            RD("splash", "물보라", 0xd381ea, 1, "광역", "공격칸 피해의 1/5이 양옆 열 앞 적에게"),
            RD("firecracker", "폭죽", 0xc1ea81, 1, "광역", "처치할 때마다 양옆 열 앞 적에게 3 (턴당 3번)"),
            RD("thunderclock", "천둥 시계", 0xea81bb, 2, "광역", "5턴째마다 모든 앞줄 적에게 4"),
            RD("meteor", "운석", 0x81c4ea, 2, "광역", "공격칸에 6이 2개 이상이면 6 하나당 모든 앞줄 적에게 5", S => S.faces.Max() >= 6),
            RD("nova", "별빛 폭발", 0xeac281, 1, "광역", "스킬을 쓴 턴, 모든 앞줄 적에게 지금 방어의 절반 (최대 8)"),
            RD("shock", "감전", 0xe681ea, 1, "광역", "모든 앞줄 피해를 맞은 적은 이번 적 턴 공격 −2"),
            RD("allshake", "탈탈 털기", 0x8eea81, 0, "리롤", "리롤을 모두 쓴 턴 모든 공격칸 +4"),
            RD("rollsave", "리롤 저금", 0xbb81ea, 1, "리롤", "쓰지 않은 리롤은 다음 턴으로 넘어간다 (최대 +2)"),
            RD("rerollguard", "흔들수록 단단", 0x81c0ea, 0, "리롤", "이번 턴 리롤 1번마다 방어 +2"),
            RD("freeroll", "첫 리롤 공짜", 0x8188ea, 2, "리롤", "턴의 첫 리롤은 횟수를 쓰지 않는다"),
            RD("gambit", "굴릴수록 세진다", 0x81d6ea, 1, "리롤", "이번 턴 리롤 1번마다 모든 공격칸 ×1.1 (최대 ×1.5)"),
            RD("deepbreath", "숨 고르기", 0xeada81, 0, "리롤", "리롤하지 않은 턴 체력 2 (층당 6)"),
            RD("fiveglove", "5 좋아", 0x81eab7, 0, "눈값", "공격에 쓴 5마다 +3", S => S.faces.Max() >= 5),
            RD("triangle", "3은 사실 6", 0xda81ea, 1, "눈값", "공격에 쓴 3은 6으로 셈한다 (족보는 그대로)"),
            RD("lowroad", "밑바닥 인생", 0x81eacd, 0, "눈값", "눈이 모두 3 이하인 공격칸 (2개 이상) ×1.5"),
            RD("highroad", "상류 사회", 0xea81bd, 0, "눈값", "눈이 모두 5 이상인 공격칸 ×1.3", S => S.faces.Max() >= 5),
            RD("perfect10", "딱 10", 0xea8181, 0, "눈값", "눈 합이 정확히 10인 칸은 ×2"),
            RD("ascending", "오름차순", 0x81a3ea, 1, "눈값", "공격칸 눈 합이 왼쪽부터 커지면 (2곳 이상) 모든 공격칸 ×1.3"),
            RD("dicecount", "많을수록 세다", 0xdbea81, 1, "눈값", "칸에 놓은 주사위 하나당 그 칸 +2"),
            RD("quickcharge", "급속 충전", 0xc5ea81, 1, "스킬", "층 시작 시 스킬 충전 +1"),
            RD("spellward", "주문 방벽", 0xea81c1, 1, "스킬", "스킬을 쓴 턴 방어 +8"),
            RD("meditate", "명상", 0x8881ea, 0, "스킬", "스킬을 쓸 때 체력 4"),
            RD("overcharge", "과충전", 0xe1ea81, 1, "스킬", "충전이 가득 찬 동안 모든 공격칸 ×1.3"),
            RD("spellecho", "주문 뒤끝", 0x81ea97, 2, "스킬", "스킬을 쓴 턴 모든 공격칸 ×1.5"),
            RD("refund", "환불 정책", 0xea81d1, 1, "스킬", "스킬을 쓴 턴에 2마리 이상 처치하면 충전 +1 (층당 2회)"),
            RD("snooze", "늦잠", 0xca81ea, 0, "템포", "층 시작 시 가장 먼저 움직일 적의 대기 +2"),
            RD("stall", "시간 끌기", 0xea81a8, 1, "템포", "공격을 전부 막아낸 적 턴 뒤 모든 앞줄 적 대기 +1 (층당 1회)"),
            RD("alarm", "맞기 전에 때리기", 0x81eaa6, 0, "템포", "이번 적 턴에 공격할 적의 열 공격칸 ×1.5"),
            RD("firstcontact", "초면에 실례", 0xead581, 1, "템포", "주사위에 처음 맞은 적은 대기 +1 (보스 제외)"),
            RD("blitz", "선제공격", 0xea81aa, 0, "템포", "층 첫 턴 모든 공격칸 ×1.5"),
            RD("latebloom", "늦깎이", 0xead181, 0, "템포", "층에서 5번째 턴부터 모든 공격칸 ×1.5"),
            RD("strongbones", "튼튼한 뼈", 0xeadb81, 0, "성장", "층을 깰 때마다 최대 체력 +2"),
            RD("training", "수련의 흔적", 0xb981ea, 1, "성장", "층을 깰 때마다 모든 공격칸 +1 (런 동안, 최대 +6)"),
            RD("callus", "굳은살", 0xea81be, 0, "성장", "층을 깰 때마다 매 턴 시작 방어 +1 (최대 +5)"),
            RD("fame", "보스 사냥 훈장", 0xea8193, 2, "성장", "보스를 쓰러뜨릴 때마다 모든 공격칸 ×1.5 (런 동안 곱)"),
            RD("scars", "흉터", 0xeae181, 1, "성장", "체력을 잃은 적 턴마다 이번 층 모든 공격칸 +1 (최대 +5)"),
            RD("collector", "수집가", 0x81beea, 1, "성장", "가진 유물 하나당 모든 공격칸 +1"),
            RD("halfrune", "반쯤 뚫리는 룬", 0xead881, 1, "대응", "룬을 깨지 못한 주사위 공격도 절반은 들어간다", S => PoolAhead(S, "rune", "runeknight")),
            RD("canopener", "깡통 따개", 0xea81a1, 1, "대응", "방어도가 있는 적에게 주사위 피해 ×1.5", S => PoolAhead(S, "skel", "runeknight", "ironclad", "warden")),
            RD("lightsout", "빛 끄기", 0xeae781, 0, "대응", "회피·통과·금지 눈으로 빗나가거나 천상 보호막에 막힌 공격도 피해의 절반은 들어간다", S => PoolAhead(S, "paladin", "shade", "wraith", "blindking")),
            RD("exorcist", "퇴마사", 0xeac181, 1, "대응", "저주·흑마법 적(저주술사·흑마법사·흑마녀·사슬 간수·대마법사·리치)의 열 공격칸 ×1.5", S => PoolAhead(S, "hexer", "jailer") || S.stage < 12),
            RD("sparedie", "예비 주사위", 0xea8186, 2, "주사위", "체력이 절반 이하인 턴 주사위 +1"),
            RD("finaldie", "출발 주사위", 0xeac481, 2, "주사위", "층 첫 턴 주사위 +1"),
            RD("carver", "새김질 장인", 0xea81d4, 1, "각인", "각인된 면이 나온 주사위가 있는 공격칸 ×1.3", S => S.marks.Any(m => m != null && m.Any(x => x != null))),
            RD("jackpot", "잭팟", 0x97ea81, 1, "리롤", "눈이 모두 6인 공격칸 (2개 이상) ×2", S => S.faces.Max() >= 6),
            RD("overflowheal", "넘치는 생명", 0x81eace, 0, "방어", "체력이 가득 찬 상태에서 회복하면 그만큼 방어"),
            RD("dazzle", "어지럼 폭탄", 0xc081ea, 1, "템포", "적의 대기가 늘어날 때마다 그 적에게 4"),
            RD("stormcloud", "먹구름", 0xeace81, 1, "광역", "모든 앞줄 피해(폭풍·메아리·지진 등)는 맞는 적마다 +3"),
            RD("bastion", "막고 나서 한 대", 0xd281ea, 2, "방어", "공격을 전부 막아낸 다음 턴 첫 공격칸 ×1.5"),
            RD("pilgrim", "순례자의 지팡이", 0xa7ea81, 0, "방어", "방어칸에 족보가 서면 체력 2 (층당 6)"),
            RD("mirage", "첫 방은 헛방", 0x81eac1, 2, "템포", "층마다 처음으로 공격할 적의 공격은 빗나간다"),
            RD("secondwind", "아직 안 죽었다", 0xbe81ea, 1, "방어", "층마다 체력이 처음 1/3 아래로 떨어지면 체력 8"),
        };
        // 캐릭터 고유 유물 (제안 목록에는 안 나온다)
        public static readonly RelicDef[] UNIQUE =
        {
            RD("kshield", "기사의 방패", 0xe8c26a, 3, "방어", "매 턴 방어 3. 공격을 전부 막아낸 다음 턴, 가장 큰 공격칸 ×1.5, 족보가 선 칸은 관통"),
            RD("stash", "판돈 주머니", 0xffc94a, 3, "리롤", "턴을 끝낼 때 트레이에 남긴 주사위는 그 눈 그대로 다음 턴에 고정된 채 돌아온다"),
            RD("hmark", "사냥꾼의 표식", 0x6fdc8c, 3, "흩기", "공격칸에 혼자 놓인 주사위는 기본 합 +3. 혼자 놓인 주사위로 처치하면 다음 턴 리롤 +1"),
            RD("stormrod", "뇌운의 홀", 0x6cc4ff, 3, "광역", "범위 피해는 맞는 적마다 +2. 스킬을 쓰지 않은 턴에 범위 피해로 처치하면 스킬 충전 +1 (층당 2회)"),
            RD("phantom", "환영 거울", 0xc9a7ff, 3, "템포", "혼란에 빠진 적은 자기 공격력만큼 피해를 입고, 다른 앞줄 적은 대기 +1. 모래시계·시간 도둑·무쇠 성문으로 대기가 늘면 그 적에게 4 피해"),
            RD("beads", "백팔 염주", 0xff8fb1, 3, "방어", "방어칸에 족보가 서면 체력 2 회복. 한 턴에 회복한 양(넘친 양 포함)만큼 턴 끝에 모든 앞줄 적에게 피해 (방어도 무시)"),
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
        // 유물 50종 공용 (design/relics-50.md 2절)
        public const int DiceCap = 99;   // 한 턴 주사위 상한 없음 (사용자 2026-12-18). 채우는 순서: 기본 → 유물 주사위 → 임시 → 쌈지 → 그림자
        // 늘 가지고 시작하는 주사위 수 (제안 조건용: 쌍갈래·겹쌍·식탁·쌍둥이 번개, 상한이면 주사위 유물 제외)
        public static int BaseDice(State S) => Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "shadow") ? 1 : 0) + Boons(S, "boon_die") + (Has(S, "tiny") ? 1 : 0) + (Has(S, "bigdie") ? 1 : 0) + (Has(S, "oath") ? 2 : 0);
        public static int DiceCount(State S) => Math.Min(DiceCap, BaseDice(S) + (Has(S, "brim") && S.charge >= ChargeCap(S) ? 1 : 0) + S.loot + (S.tdie != null ? 1 : 0) + (S.keep > 0 ? 1 : 0) + FxDice(S));
        // 지금 층부터 끝까지 이 몬스터가 나오나 (대응 유물 제안 조건)
        public static bool PoolAhead(State S, params string[] t) { for (int i = S.stage; i < Math.Max(STAGES.Length, S.stage + 6); i++) if (Stage(i).pool.Any(t.Contains)) return true; return false; }
        // 유물 제안 전용 난수 (S.seed를 쓰지 않아 굴림 순서가 유물 제안과 무관)
        static double GRnd(State S) { int keep = S.seed; S.seed = S.gseed; double r = Rnd(S); S.gseed = S.seed; S.seed = keep; return r; }
        static double ORnd(State S) { int keep = S.seed; S.seed = S.oseed; double r = Rnd(S); S.oseed = S.seed; S.seed = keep; return r; }
        // 족보 = 같은 눈·연속 눈 족보 (반걸음·망치·행운의 7은 아님)
        public static bool Hand(string tag) => tag == "페어" || tag == "투페어" || tag == "스트레이트" || tag == "트리플" || tag == "롱 스트레이트" || tag == "풀하우스" || tag == "포카드" || tag == "파이브카드" || tag == "프리즘";
        public static State Clone(State s)
        {
            var t = (State)s.GetType().GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
            t.faces = (int[])s.faces.Clone(); t.relics = new List<string>(s.relics); t.boons = new List<string>(s.boons); t.reinf = new List<string>(s.reinf); t.tossed = new List<string>(s.tossed);
            t.dice = s.dice.Select(d => new Die { v = d.v, at = d.at, locked = d.locked, curse = d.curse, mark = d.mark, bonus = d.bonus, shadow = d.shadow, kind = d.kind, bound = d.bound, perm = d.perm, kept = d.kept, rusty = d.rusty }).ToList();
            t.hold = s.hold?.ToArray(); t.taunt = s.taunt?.ToArray(); t.chase = s.chase?.ToArray(); t.chaseNow = s.chaseNow?.ToArray(); t.hydraQ = null; t.splashQ = null; t.fxQ = null; t.rv = new Dictionary<string, int>(s.rv ?? new Dictionary<string, int>()); t.stash = s.stash?.ToList();
            t.cols = s.cols.Select(c => c.Select(m => new Mon { t = m.t, hp = m.hp, max = m.max, atk = m.atk, every = m.every, cd = m.cd, armor = m.armor, heal = m.heal, rune = m.rune, ban = m.ban, sc = m.sc, mode = m.mode, grown = m.grown, hurt = m.hurt, rage = m.rage, kindled = m.kindled, met = m.met, noScrap = m.noScrap, shield = m.shield, gated = m.gated }).ToList()).ToList();
            return t;
        }

        // 방어 = 눈의 합이 된 뒤 막별 적 공격 배수 (주사위 1막 3 · 2막 4 · 3막 5 기준 기대값으로 맞춤, 사용자 2026-12-21). 무한은 3막 값
        public static readonly double[] ActAtkX = { .55, .65, .55 };   // 1막 .85→.55 (사용자 2026-12-21, 기댓값 계산)
        public static Mon Mk(string t, int s, State S)
        {
            var m = MON[t]; bool b23 = m.boss && Act(s) > 0; bool a3 = !m.boss && s >= 12 && s < STAGES.Length; double k = HpK(s) * (b23 ? BossHp23 : 1) * (a3 ? Act3HpX[s % 6] : 1); int hp = m.jinx != null ? m.hp + 2 * Act(s) : JsRound(m.hp * k);   // 흑마법 계열은 막마다 +2만
            return new Mon { t = t, hp = hp, max = hp, atk = m.jinx != null ? m.atk : Math.Max(m.atk >= 1 ? 1 : 0, JsRound(m.atk * (AtkK(s) - (m.boss ? (Act3Atk + Act3AtkF * (s % 6)) * (Act(s) / 2) : 0)) * (a3 ? Act3AtkX[s % 6] : 1) * ActAtkX[Math.Min(Act(s), 2)])), ban = m.ban ? (S != null ? RuneRoll(S) : 3) : 0, every = m.every, cd = m.every, armor = m.armor, heal = m.heal > 0 ? JsRound(m.heal * k) : 0, rune = m.rune ? (S != null ? RuneRoll(S) : 3) : 0, shield = m.divine, sc = m.summonLag > 0 ? m.every + m.summonLag : 0 };
        }

        // faces: 주사위별 해금 면 (null = 모두 1~6, 웹판과 같은 수열). 고유 유물은 시작 시 장착
        // lo = 출정 구성 (null = 6/6/6, 각인 없음, 견습 기사 → 웹판과 같은 시드 결과). 고유 유물은 시작 시 장착
        public static State NewGame(int seed, Loadout lo = null)
        {
            lo = lo ?? new Loadout(); var c = CHARS[lo.ch]; var S = new State { seed = seed, oseed = seed * 31 + 7, gseed = seed * 131 + 17, ch = lo.ch, hp = c.hp, max = c.hp };
            S.faces = (int[])lo.faces.Clone(); S.faceStart = S.faces.Min();
            S.ember = Math.Max(0, Math.Min(EmberMax, lo.ember)); S.rust = new int[S.faces.Length]; if (S.ember > 0 && lo.rust != null) for (int i = 0; i < S.rust.Length && i < lo.rust.Length; i++) S.rust[i] = lo.rust[i] & 0x3c;   // 1·2는 녹슬지 않는다
            S.marks = new Mark[S.faces.Length][];
            for (int i = 0; i < S.faces.Length; i++) S.marks[i] = lo.marks != null && i < lo.marks.Length && lo.marks[i] != null ? lo.marks[i].Select(m => m == null ? null : new Mark { type = m.type, lv = m.lv }).ToArray() : new Mark[6];
            if (c.relic != null && (UniqueOn || c.relic == "hmark")) PickRelic(S, c.relic);
            StartStage(S); return S;
        }
        public static int MinFaces(State S) => S.faces.Min();
        // 룬 숫자: 모든 주사위가 낼 수 있는 눈 안에서 (6/6/6이면 D6와 같은 난수 → 웹판과 동일)
        public static int RuneRoll(State S) { if (!AnyRust(S)) return 1 + (int)Math.Floor(Rnd(S) * MinFaces(S)); var ok = RollableAll(S); return ok[(int)Math.Floor(Rnd(S) * ok.Count)]; }
        // 불씨 녹: 녹슨 면이 나오면 녹 덩어리(0). 룬·금지 눈은 녹슨 면을 고르지 않는다. 녹이 없으면 기존 식 그대로(패리티)
        public static bool AnyRust(State S) { if (S.rust == null) return false; foreach (var r in S.rust) if (r != 0) return true; return false; }
        public static bool Rusted(State S, int i, int face0) => S.rust != null && i >= 0 && i < S.rust.Length && (S.rust[i] >> face0 & 1) != 0;
        // 모든 기본 주사위가 낼 수 있는 눈 (1·2는 녹슬지 않아 비지 않는다)
        public static List<int> RollableAll(State S) { var o = new List<int>(); for (int v = 1; v <= MinFaces(S); v++) { bool all = true; for (int i = 0; i < S.faces.Length; i++) if (Rusted(S, i, v - 1)) all = false; if (all) o.Add(v); } return o; }
        // 녹슨 면도 그대로 굴림 표에 있다 (사용자 2026-12-17): 나오면 녹 덩어리 = 0, 다시 굴려 털어 낸다
        static int RollFace(State S, int i) => (int)Math.Floor(Rnd(S) * FacesOf(S, i));
        // 녹 덩어리: 보통 주사위가 녹슨 면을 보일 때. 눈을 바꾼 뒤마다 다시 정한다
        public static void Rerust(State S, int i, Die d) => d.rusty = d.kind == null && !d.curse && !d.kept && !d.shadow && d.v >= 1 && Rusted(S, i, d.v - 1);
        public static int Val(Die d) => d.rusty ? 0 : d.v;
        public static int FacesOf(State S, int i) => i < S.faces.Length && i < OwnedDice(S) ? S.faces[i] : S.faces.Max(); // 영구 주사위는 제 눈, 그 턴만의 주사위(가득·전리품·예비·임시·조커)는 가장 많이 해금된 눈
        // 영구 일반 주사위 수 = 대장장이가 새기는 주사위 (네 번째·뼈·맹세 포함, 꼬마·큰·따라쟁이는 제외). StartTurn에서 이 순서로 앞 번호를 받는다
        public static int OwnedDice(State S) => Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + Boons(S, "boon_die") + (Has(S, "oath") ? 2 : 0);
        // 새로 얻은 주사위 칸을 faceStart(런 = 3)로 채운다. 유물을 내놓아도 줄이지 않는다 (다시 얻으면 새긴 눈 그대로)
        public static void SyncFaces(State S) { int o = S.faces.Length, n = OwnedDice(S); if (o >= n) return; Array.Resize(ref S.faces, n); for (int i = o; i < n; i++) S.faces[i] = S.faceStart; }
        public static Mark MarkOf(State S, int i, int face) => i < S.marks.Length && S.marks[i] != null ? S.marks[i][face] : null;
        // 해금된 면 중 균등. 6면이면 D6과 같은 난수 소비 → 웹판 패리티 유지
        public static void RollDie(State S, int i, Die d) { if (d.kind == "low" || d.kind == "high") { d.v = 1 + (int)Math.Floor(Rnd(S) * 3) + (d.kind == "high" ? 3 : 0); d.mark = null; d.rusty = false; return; } int face = RollFace(S, i); d.v = face + 1; d.mark = MarkOf(S, i, face); Rerust(S, i, d); if (d.rusty) d.mark = null; }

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
        public static int MaxRerolls(State S) => Math.Max(0, Ch(S).rerolls + (Has(S, "weight") ? 1 : 0) + Boons(S, "boon_hand") - (Has(S, "bigdie") ? 1 : 0));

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
            var G = Stage(S.stage);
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
            var G = Stage(S.stage); S.pfloor = 0; S.pchain = 0; S.rows = G.rows; S.cols = new List<List<Mon>>(); for (int i = 0; i < G.cols; i++) S.cols.Add(new List<Mon>());
            S.bossCol = -1; S.reinf = new List<string>(); S.hold = new bool[G.cols];
            if (G.boss != null) { S.bossCol = G.cols >> 1; S.cols[S.bossCol].Add(Mk(G.boss, S.stage, S)); }
            int b = G.budget, placed = 0;
            if (G.boss != null && MON[G.boss].royal) { b = 0; Rally(S, null); }   // 눈먼 왕: 일반 몹 대신 근위대 5명, 증원은 왕이 직접 부른다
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
            S.goldTurn = GoldOn && Act(S.stage) >= 1 && G.boss == null && GRnd(S) < GoldChance ? 1 + (int)(GRnd(S) * 2) : 0;   // 황금 고블린: 1·2턴째 적 차례 끝에 빈 앞 타일로
            if (Has(S, "glass")) foreach (var col in S.cols) foreach (var m in col) m.cd += 2;
            S.reinfEvery = S.reinfCd = G.every; S.freeze = false; S.curse = 0; S.turn = 0;
            S.wardUsed = false; S.hornDone = false; S.bandHeal = 0; S.chase = null; S.riposte = 0; S.siege = 0; S.rodUsed = 0; S.healPool = 0; S.guard = false; S.phGlass = Has(S, "phantom") && Has(S, "glass");   // 층마다 (수호 부적·사냥 나팔·붕대·추격·역습)
            FxStageStart(S);
            StartTurn(S);
        }

        // 저주받은 주사위는 1로 고정되어 다시 굴릴 수 없다
        public static void StartTurn(State S)
        {
            SyncFaces(S); S.turn++; S.stormUsed = false; S.flipUsed = S.bloodUsed = S.tossUsed = S.pinUsed = false; S.rolled = 0; S.skillOn = null; S.guardNow = S.guard; S.guard = false;
            int n = Math.Min(DiceCap, Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "brim") && S.charge >= ChargeCap(S) ? 1 : 0) + Boons(S, "boon_die") + S.loot + (Has(S, "oath") ? 2 : 0) + FxDice(S)); S.loot = 0;
            S.dice = new List<Die>();
            for (int i = 0; i < n; i++) { if (i < S.curse) S.dice.Add(new Die { v = Has(S, "chains") ? 6 : 1, locked = true, curse = true }); else { var d = new Die { bonus = i >= Ch(S).dice }; RollDie(S, i, d); S.dice.Add(d); } }   // 풀린 사슬: 저주 = 6
            if (S.stash != null) { int si = 0; for (int i = 0; i < S.dice.Count && si < S.stash.Count; i++) { var d = S.dice[i]; if (d.curse || d.bonus) continue; d.v = S.stash[si++]; d.locked = true; d.mark = d.v <= FacesOf(S, i) ? MarkOf(S, i, d.v - 1) : null; Rerust(S, i, d); if (d.rusty) d.mark = null; } S.stash = null; }   // 판돈 주머니: 남긴 눈이 기본 주사위로 돌아온다 (굴림은 그대로 소비해 순서 유지)
            if (S.bind && !Has(S, "chains")) { Die hi = null; foreach (var d in S.dice) if (!d.curse && (hi == null || Val(d) > Val(hi))) hi = d; if (hi != null) hi.bound = true; }   // 잠금: 저주 아닌 최고 눈 (동률은 낮은 번호)
            S.bind = false; S.rewound = false; S.taunt = new bool[S.cols.Count];
            for (int c = 0; c < S.cols.Count; c++) S.taunt[c] = S.cols[c].Count > 0 && !Held(S, c) && MON[S.cols[c][0].t].taunt;
            if (S.tdie != null && S.dice.Count < DiceCap) { var td = new Die { kind = S.tdie, bonus = true }; RollDie(S, S.dice.Count, td); S.dice.Add(td); }   // 기본 주사위 뒤에 굴려 Rnd 순서 유지. 남은 횟수는 실제로 쓴 턴에만 준다 (ResolvePlayer)
            foreach (var pk in new[] { "tiny", "bigdie" }) if (Has(S, pk) && S.dice.Count < DiceCap) { var pd = new Die { kind = pk == "tiny" ? "low" : "high", bonus = true, perm = true }; RollDie(S, S.dice.Count, pd); S.dice.Add(pd); }   // 꼬마·큰 주사위 (영구)
            if (S.keep > 0) { if (S.dice.Count < DiceCap) S.dice.Add(new Die { v = S.keep, locked = true, bonus = true, kept = true }); S.keep = 0; }          // 쌈지
            for (int j = 0; j < S.jokers && S.dice.Count < DiceCap; j++) S.dice.Add(NewJoker(S));   // 조커 주사위: 쓸 때까지 남는다
            if (Has(S, "shadow") && S.dice.Count < DiceCap) S.dice.Add(new Die { v = S.dice.Where(d => !d.rusty).Select(d => d.v).DefaultIfEmpty(1).Min(), bonus = true, shadow = true });   // 그림자 눈은 항상 마지막
            S.seal = Jinx(S, "seal"); S.dull = Jinx(S, "pair"); S.noDef = S.defLock && !Has(S, "chains"); S.defLock = false;   // 효과는 턴 시작에 정한다 (미리보기 = 결과)
            S.chaseNow = S.chase; S.chase = null;
            S.curse = 0; S.rerolls = MaxRerolls(S); S.block = (Has(S, "iron") ? 4 : 0) + 3 * Boons(S, "boon_hand") + (Has(S, "kshield") ? 3 : 0) + S.carry; S.carry = 0;
            if (S.markRoll) { S.rerolls++; S.markRoll = false; }   // 사냥꾼의 표식: 혼자 놓은 주사위로 처치한 다음 턴
            FxTurnStart(S);
        }

        public static bool CanReroll(Die d) => d.at == Tray && !d.locked && !d.curse && !d.bound;
        // 피의 계약: 리롤이 떨어졌을 때 체력 3으로 한 번 더 / 던져 버려: 전부 트레이·고정 없음이면 공짜
        public static bool BloodNext(State S) => Has(S, "blood") && !S.bloodUsed && !S.seal && S.rerolls < 1 && S.hp > 3;
        public static bool TossNext(State S) => Has(S, "toss") && !S.tossUsed && !S.seal && S.rerolls >= 1 && S.dice.All(d => d.at == Tray) && !S.dice.Any(d => d.locked && !d.curse && !d.kept);

        // 다시 굴린 주사위 번호 목록 (null = 리롤 불가: 횟수 없음·봉인·굴릴 주사위 없음). 연출 레이어는 물리 결과로 값을 덮어쓴다.
        public static List<int> Reroll(State S)
        {
            if (S.seal) return null; bool blood = S.rerolls < 1 && BloodNext(S);
            if (S.rerolls < 1 && !blood) return null;
            if (!S.dice.Any(CanReroll)) return null;   // 빈 리롤 금지 (design/relics-50.md 0-6)
            if (TossNext(S)) S.tossUsed = true; else if (blood) { S.bloodUsed = true; S.hp -= 3; } else if (!(Has(S, "freeroll") && S.rolled == 0)) S.rerolls--;   // 첫 리롤 공짜
            if (Has(S, "pin") && !S.pinUsed)   // 오르막 핀: 가장 큰 고정 주사위 하나 +1 (해금된 최대 눈까지, 각인은 새 면 것)
            {
                int pi = -1; for (int i = 0; i < S.dice.Count; i++) { var d = S.dice[i]; if (d.at == Tray && d.locked && !d.curse && !d.kept && !d.shadow && d.v < TopFace(S, i, d) && (pi < 0 || d.v > S.dice[pi].v)) pi = i; }
                if (pi >= 0) { var d = S.dice[pi]; d.v++; if (d.kind == null) d.mark = MarkOf(S, pi, d.v - 1); Rerust(S, pi, d); if (d.rusty) d.mark = null; S.pinUsed = true; }
            }
            var o = new List<int>();
            for (int i = 0; i < S.dice.Count; i++) if (CanReroll(S.dice[i]))
                {
                    var d = S.dice[i];
                    if (d.shadow) d.v = S.dice.Where(x => !x.shadow && !x.rusty).Select(x => x.v).DefaultIfEmpty(1).Min(); else RollDie(S, i, d);
                    o.Add(i);
                }
            S.rolled++;
            if (S.rerolls == 0 && !S.rewound && o.Any(i => S.dice[i].kind == "reset")) { S.rerolls = MaxRerolls(S); S.rewound = true; }
            return o;
        }
        // 그 주사위가 낼 수 있는 가장 큰 눈
        public static int TopFace(State S, int i, Die d) => d.kind == "low" ? 3 : d.kind == "high" ? 6 : d.kept || d.shadow || d.curse ? d.v : FacesOf(S, i);
        // 뒤집개: 트레이의 (저주·잠김 아닌) 주사위 하나를 7−눈으로. 그 눈이 해금 안 됐으면 불가
        public static bool CanFlip(State S, int i)
        {
            if (!Has(S, "flip") || S.flipUsed || i < 0 || i >= S.dice.Count) return false; var d = S.dice[i]; int w = 7 - d.v;
            if (d.at != Tray || d.curse || d.locked || d.bound || d.kept || d.shadow) return false;
            return d.kind == "low" ? w <= 3 : d.kind == "high" ? w >= 4 : w <= FacesOf(S, i) && !Rusted(S, i, w - 1);
        }
        public static bool Flip(State S, int i)
        {
            if (!CanFlip(S, i)) return false; var d = S.dice[i]; d.v = 7 - d.v; if (d.kind == null) d.mark = MarkOf(S, i, d.v - 1); Rerust(S, i, d); S.flipUsed = true;
            foreach (var x in S.dice) if (x.shadow && CanReroll(x)) x.v = S.dice.Where(y => !y.shadow && !y.rusty).Select(y => y.v).DefaultIfEmpty(1).Min();   // 그림자 눈은 다시 따라 한다
            return true;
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
            // 배수는 더한다: 족보 배수 + Σ(유물 배수 − 1) (사용자 2026-12-18 "더하기로 바꿔", 페어 2 + 작은 고추 2 = ×3). 고르기도 더한 값으로
            double jx = S.dull ? .5 : 0, fx = Has(S, "feast") ? .5 : 0, st = Has(S, "stairs") ? .5 : 0, big = S.crownUp;
            Try(n == 2, "페어", Ch(S).pair - jx + (Has(S, "mirror") ? .5 : 0));
            Try(n == 2 && n2 == 2, "투페어", TwoPairMult - jx + (Has(S, "twopair") ? .5 : 0));
            Try(run >= 3, "스트레이트", StraightMult + st);
            Try(n == 3, "트리플", Ch(S).triple + (Has(S, "crown") ? .5 : 0) + big);
            Try(run >= 4, "롱 스트레이트", LongMult + st);
            Try(n == 3 && n2 == 2, "풀하우스", FullMult + fx + big);
            Try(n == 4, "포카드", FourMult + fx + big);
            Try(n >= 5, "파이브카드", FiveMult + fx + big);
            if (Has(S, "prism") && vals.Count >= 3 && n == 1) best = new Power { tag = "프리즘", mult = vals.Count + best.mult - 1 };   // 무지개 프리즘: 눈이 모두 다른 칸, 주사위 수만큼 (스트레이트와 더함)
            if (best.tag == "" && atk && vals.Count == 1 && Has(S, "hammer")) best = new Power { tag = "망치", mult = 2 };
            if (best.tag == "" && vals.Count == 2 && n == 1 && run == 2 && Has(S, "halfstep")) best = new Power { tag = "아주 작은 스트레이트", mult = 1.5 };   // 2개뿐인 칸의 연속 두 눈
            if (atk && vals.Count >= 2 && vals.Sum() == 7 && Has(S, "lucky7")) best = new Power { tag = best.tag == "" ? "행운의 7" : best.tag, mult = best.mult + 1.5 };   // 행운의 7: 족보 배수에 더함
            return best;
        }

        public static List<int> ValsAt(State S, int at) => S.dice.Where(d => d.at == at && !d.rusty).Select(d => d.v).ToList();   // 녹 덩어리는 없는 셈

        // 칸의 족보만 (광대 모자·황금 가면 치환 포함, 칸 단위 배수 없음). 공명·연쇄 반응·짝꿍 방패·쌍둥이 번개가 쓴다
        public static Power ComboAt(State S, int at)
        {
            var ds = S.dice.Where(d => d.at == at && !d.rusty).ToList(); var vals = ds.Select(d => d.v).ToList(); bool atk = at != Def;
            bool j = Has(S, "joker") && ds.Any(d => d.v == 1 && d.kind != "joker"), w6 = Has(S, "wild6") && ds.Any(d => d.v == 6 && d.kind != "joker");
            int nj = ds.Count(d => d.kind == "joker");
            if (!j && !w6 && nj == 0) return Combo(S, vals, atk);
            // 치환 묶음: 광대 모자의 1들(같은 눈), 황금 가면의 6들(같은 눈), 조커 주사위 각각. 합은 그대로
            var grp = new int[ds.Count]; int ng = 0, g1 = j ? ng++ : -1, g6 = w6 ? ng++ : -1;
            for (int i = 0; i < ds.Count; i++) grp[i] = ds[i].kind == "joker" ? ng++ : j && ds[i].v == 1 ? g1 : w6 && ds[i].v == 6 ? g6 : -1;
            Power best = new Power { tag = "", mult = 0 }; var pick = new int[ng]; int total = 1; for (int g = 0; g < ng; g++) total *= 6;
            var tv = new List<int>(vals);
            for (int k = 0; k < total; k++)
            {
                for (int g = 0, x = k; g < ng; g++, x /= 6) pick[g] = x % 6 + 1;
                for (int i = 0; i < ds.Count; i++) tv[i] = grp[i] >= 0 ? pick[grp[i]] : vals[i];
                var p = Combo(S, tv, atk); if (p.mult > best.mult) best = p;
            }
            return best;
        }
        static List<int> AtkCols(State S) => S.dice.Where(d => d.at >= 0 && !d.rusty).Select(d => d.at).Distinct().OrderBy(x => x).ToList();

        // at: 열 번호 또는 Def. 같은 칸 안의 주사위끼리 족보 판정.
        // 피해 순서 (design/relics-50.md 0-2): (눈 합 + 눈 단위 가산) × 족보 배수 → × 칸 배수 → + 칸 고정 가산. 도발 절반은 Hit 직전(DiceDmg).
        public static Power PowerAt(State S, int at)
        {
            var vals = ValsAt(S, at);
            if (vals.Count == 0 || at == Def && (S.noDef || Has(S, "oath"))) return new Power { val = 0, tag = vals.Count == 0 || S.noDef ? "" : ComboAt(S, at).tag, mult = 1 };   // 광전사의 맹세: 방어칸 방어 0
            bool atk = at != Def;
            var c = ComboAt(S, at); int bse = 0, n = 0, sum = 0; bool key2 = false;
            foreach (var d in S.dice)
            {
                if (d.at != at || d.rusty) continue; n++; int v = d.v; var mk = d.mark; sum += d.v;
                if (mk != null && mk.type == "shield" && !atk) v = v * 2 + (mk.lv >= 2 ? 2 : 0);   // 방패: 방어칸에서 2배
                if (mk != null && mk.type == "forge") v += mk.lv;                                  // 벼림: +1/+2
                if (mk != null && mk.type == "key" && mk.lv >= 2) key2 = true;
                if (mk != null && Has(S, "brand")) v += 3;                                          // 대장장이 인두
                bse += v;
                if (atk) { if (Has(S, "odd") && d.v % 2 == 1) bse += 2; if (Has(S, "six") && d.v == 6) bse += 4; if (Has(S, "even") && d.v % 2 == 0) bse += 2; if (Has(S, "ace") && d.v == 1) bse += 3; }
            }
            if (atk && n == 1 && Has(S, "hmark")) bse += 3;                                        // 사냥꾼의 표식
            if (atk && n == 1) bse += S.honeUp;                                                    // 숫돌
            if (atk && key2 && at >= 0 && at < S.cols.Count && S.cols[at].Count > 0 && S.cols[at][0].rune > 0) bse += 4; // 열쇠 Lv2: 룬을 깨는 공격 +4
            double cm = 1; int flat = 0;
            if (atk)
            {
                var cols = AtkCols(S);
                if (Has(S, "resonance") && Hand(c.tag) && cols.Count(k => ComboAt(S, k).tag == c.tag) >= 2) cm += .5;      // 같은 족보 합창
                if (Has(S, "chainrx")) cm += .25 * cols.Count(k => k < at && Hand(ComboAt(S, k).tag));            // 족보 릴레이
                if (Has(S, "smallfry") && n >= 2 && sum <= 5) cm += 1;                                                       // 작은 고추
                if (Has(S, "calm") && S.rolled == 0) cm += .5;                                                              // 평정심
                if (n == 1 && SkillLive(S, "aim")) cm += 1;                                                                  // 조준 (사냥꾼 스킬)
                if (Has(S, "vanguard") && cols.Count >= 2 && cols[0] == at) cm += .5;                                       // 선봉의 깃발
                if (Has(S, "volley") && cols.Count >= 3) flat += 3;                                                          // 일제 사격
                if (cols[0] == at) flat += S.riposte;                                                                        // 역습의 방패
                if (S.chaseNow != null && at < S.chaseNow.Length && S.chaseNow[at]) flat += 4;                               // 끈질긴 추격
            }
            FxPower(S, at, atk, S.dice.Where(d => d.at == at && !d.rusty).ToList(), c, atk ? AtkCols(S) : AtkCols(S), ref bse, ref cm, ref flat);
            if (!atk) { c.hand = c.mult = c.cm = 1; c.bse = bse; c.flat = flat; c.val = bse + flat; return c; }   // 방어 = 눈의 합 (족보·배수 없음, 사용자 2026-12-20). 족보 이름은 염주·순례자 조건용으로 남긴다
            c.hand = c.mult; c.bse = bse; c.cm = cm; c.flat = flat; c.mult += cm - 1; c.val = JsRound(bse * c.mult) + flat; return c;   // mult = 칸에 보이는 최종 배수
        }

        // 기사의 방패 ×1.5를 받을 열 (다 막아낸 다음 턴, 값이 가장 큰 공격칸). 없으면 -1. powers 생략 = 지금 배치로 계산 (칸 배지용)
        public static int KShieldCol(State S, Power[] powers = null)
        {
            if (!S.guardNow) return -1; int bc = -1; var vs = new int[S.cols.Count];
            foreach (int c in AtkCols(S)) { if (c >= vs.Length) continue; vs[c] = powers != null ? powers[c].val : PowerAt(S, c).val; if (vs[c] > 0 && (bc < 0 || vs[c] > vs[bc])) bc = c; }
            return bc;
        }
        // 칸 피해 연산식 (데미지 칩 호버). 유물마다 하나씩 빼고 다시 계산해 어디(눈값·족보 배수·칸 배수·가산)가 바뀌는지로 그 유물의 몫을 적는다
        public class Calc { public string tag; public List<string> relics = new List<string>(); public List<string> lines = new List<string>(); }
        public static Calc Breakdown(State S, int at)
        {
            var r = new Calc(); var p = PowerAt(S, at); r.tag = p.tag == "" ? "족보 없음" : p.tag;
            var vals = ValsAt(S, at); if (vals.Count == 0) return r; int sum = vals.Sum();
            string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var pipL = new List<string>(); var multL = new List<string>(); var flatL = new List<string>();
            double handR = 0, cmR = 0; int bseR = 0, flatR = 0;
            for (int i = 0; i < S.relics.Count; i++)
            {
                var id = S.relics[i]; S.relics[i] = "_"; var q = PowerAt(S, at); S.relics[i] = id;   // "_": 개수 유지 (수집가)
                if (q.val == p.val && q.tag == p.tag) continue; string nm = Relic(id)?.name ?? id; bool any = false;
                if (q.bse != p.bse) { pipL.Add($"+ {nm} {p.bse - q.bse}"); bseR += p.bse - q.bse; any = true; }
                double dm = (p.hand - q.hand) + (p.cm - q.cm);   // 배수는 더하기: 이 유물이 더한 배수
                if (Math.Abs(dm) > 1e-9) { multL.Add($"+ {nm} {N(dm)}"); handR += p.hand - q.hand; cmR += p.cm - q.cm; any = true; }
                if (q.flat != p.flat) { flatL.Add($"+ {nm} {p.flat - q.flat}"); flatR += p.flat - q.flat; any = true; }
                if (any) r.relics.Add(id);
            }
            double mult = p.mult; bool ks = at >= 0 && KShieldCol(S) == at;
            if (ks) { multL.Add("+ 기사의 방패 0.5"); mult += .5; if (!r.relics.Contains("kshield")) r.relics.Add("kshield"); }
            r.lines.Add(string.Join("+", vals) + " = " + sum);
            r.lines.AddRange(pipL); if (p.bse - sum - bseR != 0) r.lines.Add($"+ 각인·보너스 {p.bse - sum - bseR}");
            if (p.bse != sum) r.lines.Add("= " + p.bse);
            if (at == Def) return r;   // 방어는 배수 없이 눈의 합
            r.lines.Add("배수 " + (p.tag != "" ? p.tag + " " : "기본 ") + N(p.hand - handR));
            r.lines.AddRange(multL); double other = p.cm - 1 - cmR; if (Math.Abs(other) > 1e-6) r.lines.Add($"+ 그 밖 {N(other)}");
            int v = JsRound(p.bse * mult);
            r.lines.Add($"{p.bse} × {N(mult)} = {v}");
            r.lines.AddRange(flatL); if (p.flat - flatR != 0) r.lines.Add($"+ 그 밖 {p.flat - flatR}");
            v += p.flat; if (p.flat != 0) r.lines.Add("= " + v);
            if (at >= 0 && v > 0 && DiceDmg(S, at, v) != v) { v = DiceDmg(S, at, v); r.lines.Add("÷ 2 (도발) = " + v); }
            var front = at >= 0 && at < S.cols.Count && S.cols[at].Count > 0 ? S.cols[at][0] : null; int pj = at >= 0 ? ProjDmg(S, at) : v;
            if (front != null && pj != v) r.lines.Add($"적에게 {pj}" + (ArmorAt(S, at, front) > 0 && !S.pure ? $" (방어도 {ArmorAt(S, at, front)})" : ""));
            return r;
        }
        public static RelicDef RelicOrBoon(string id) => RELICS.Concat(UNIQUE).Concat(BOONS).FirstOrDefault(r => r.id == id);
        // 주사위 호버 (왼쪽 패널): 제목 = 주사위 이름, 아이콘 = 그 주사위를 준 유물·축복, 줄 = 해금된 눈·각인·녹·효과
        public static Calc DieInfo(State S, int i)
        {
            var r = new Calc(); if (i < 0 || i >= S.dice.Count) return r; var d = S.dice[i];
            string MkName(Mark m) => (m.type == "forge" ? "벼림" : m.type == "shield" ? "방패" : m.type == "key" ? "열쇠" : m.type) + (m.lv >= 2 ? " Lv" + m.lv : "");
            void Src(string id, string title, string fx) { r.tag = title; r.relics.Add(id != null && RelicOrBoon(id) != null ? id : "die"); if (fx != null) r.lines.Add(fx); }   // "die": 그림 없는 증강 주사위 = 글자 타일
            if (d.curse) Src(null, "저주 주사위", "잠긴 채 " + d.v + " 고정 (적 저주)");
            else if (d.shadow) Src("shadow", "따라쟁이 주사위", "가장 낮은 눈을 그대로 따라 한다 (리롤 때 다시 따라 함)");
            else if (d.kind == "joker") Src(null, "조커 주사위", "족보 판정에서 아무 눈이 된다. 합은 굴린 눈");
            else if (d.kept) Src("pouch", "쌈지 주사위", "지난 턴 남긴 가장 큰 눈 " + d.v + " 고정");
            else if (d.perm) Src(d.kind == "low" ? "tiny" : "bigdie", DieName(d.kind), DieDesc(d.kind) + " (영구)");
            else if (d.kind != null) Src(null, DieName(d.kind), DieDesc(d.kind) + " · 남은 " + S.tturns + "턴");
            else if (i >= Ch(S).dice)
            {   // 기본 풀 뒤의 추가 주사위: StartTurn이 더한 순서 (전리품은 이미 0이라 이름을 못 붙인다)
                var src = new List<string>(); if (Has(S, "fourth")) src.Add("fourth"); if (Has(S, "brim") && S.charge >= ChargeCap(S)) src.Add("brim");
                for (int k = 0; k < Boons(S, "boon_die"); k++) src.Add("boon_die");
                int j = i - Ch(S).dice; var id = j < src.Count ? src[j] : null; var rd = id != null ? RelicOrBoon(id) : null;
                Src(id, rd != null ? rd.name : "추가 주사위", rd?.desc);
            }
            else r.tag = "주사위 " + (i + 1);
            if (d.kind == null && !d.curse && !d.kept && !d.shadow)
            {
                int f = FacesOf(S, i); var open = new List<string>(); var rust = new List<int>(); var marks = new List<string>();
                for (int v = 1; v <= 6; v++) { if (v > f) continue; if (Rusted(S, i, v - 1)) rust.Add(v); else open.Add(v.ToString()); var m = MarkOf(S, i, v - 1); if (m != null) marks.Add(v + " " + MkName(m)); }
                r.lines.Insert(0, "해금된 눈: " + string.Join(" ", open) + (f < 6 ? "  (" + (f == 5 ? "6" : (f + 1) + "~6") + " 잠김)" : ""));
                if (rust.Count > 0) r.lines.Add("녹: " + string.Join(" ", rust));
                if (marks.Count > 0) r.lines.Add("각인: " + string.Join(", ", marks));
            }
            else if (d.kind == "low" || d.kind == "high") r.lines.Insert(0, "나오는 눈: " + (d.kind == "low" ? "1 2 3" : "4 5 6"));
            r.lines.Add("지금 눈: " + d.v + (d.mark != null ? " (" + MkName(d.mark) + ")" : "") + (d.rusty ? " · 녹슨 면" : ""));
            return r;
        }
        // 칸 값에 배수를 더 얹는다 (기사의 방패·도미노 +0.5): 눈값 × (배수 + d) + 가산
        public static int PlusMult(Power p, double d) => p.val <= 0 ? p.val : JsRound(p.bse * (p.mult + d)) + p.flat;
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
        public static bool RuneOk(State S, int c, int rune) => S.dice.Any(d => d.at == c && !d.rusty && (RuneMatch(S, d.v, rune) || d.mark != null && d.mark.type == "key"));

        // 반환: 관통 없이 처치하고 남은 피해 (도탄용), 그 밖에는 0
        // vals가 비어 있으면 유물 피해 (룬 못 뚫음, 빗나가지 않음, 도끼·여력·파성퇴 없음)
        public static int Hit(State S, int c, int dmg, bool pierce, List<Ev> ev, List<int> vals = null, bool key = false, int depth = 99)
        {
            vals = vals ?? new List<int>(); var col = S.cols[c]; bool dice = vals.Count > 0, over = false, carry = false; int pk = 0;   // depth: 관통으로 넘어갈 수 있는 적 수 (기사 = 바로 뒤 1)
            if (Held(S, c)) return 0;   // 앞 타일이 비어 있다 (뒤 적은 위층에서 쉬는 중)
            while (dmg > 0 && col.Count > 0)
            {
                var m = col[0];
                bool half = false;
                if (m.rune > 0 && !vals.Any(v => RuneMatch(S, v, m.rune)) && !key) { ev.Add(new Ev { k = "rune", c = c }); if (!(dice && Has(S, "halfrune"))) return 0; half = true; Flash(ev, "halfrune"); }   // 반쯤 뚫리는 룬: 룬은 남고 절반만
                else if (m.rune > 0) { if (Has(S, "shard")) S.shardQ += 2 * m.rune; m.rune = 0; ev.Add(new Ev { k = "runebreak", c = c }); }   // 룬 파편
                bool ram = dice && vals.Count >= 3 && Has(S, "ram");   // 파성퇴: 회피·천상 보호막 무시
                bool aim = dice && vals.Count == 1 && S.skillOn == "aim";   // 조준: 혼자 놓인 주사위는 방어도·천상 보호막·금지 눈·통과 무시
                var miss = Miss(m, vals); if (ram && miss == "회피") miss = null; if (aim && miss != null && miss != "회피") miss = null;
                if (miss != null) { ev.Add(new Ev { k = "miss", c = c, t = miss }); if (!Has(S, "lightsout")) return 0; half = true; Flash(ev, "lightsout"); }   // 빛 끄기: 빗나가도 절반
                int hitDmg = dice && Has(S, "axe") && m.hp * 3 <= m.max ? dmg * 2 : dmg;   // 처형인의 도끼
                if (half) { hitDmg /= 2; dmg /= 2; }
                bool snipe = dice && vals.Count == 1 && vals[0] == 6 && Has(S, "sniper");   // 혼자 온 6: 방어도 무시
                int d = Math.Max(0, hitDmg - (aim || snipe || S.pure ? 0 : ArmorAt(S, c, m)));
                if (d == 0) { ev.Add(new Ev { k = "armor", c = c }); return 0; }
                if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c }); if (!ram && !aim) { if (!Has(S, "lightsout")) return 0; d /= 2; Flash(ev, "lightsout"); if (d <= 0) return 0; } }
                bool first = !carry;   // 눈 합 퍼펙트는 이 공격이 처음 맞힌 적만
                ev.Add(new Ev { k = "dmg", c = c, v = d, b = carry ? 1 : 0 }); m.hurt = true; carry = true;
                if (MON[m.t].gold) { S.scrap += GoldHit; S.scrapGold += GoldHit; ev.Add(new Ev { k = "coin", c = c, v = GoldHit }); }   // 황금 고블린: 맞을 때마다 떨군다   // b = 1: 관통·여력으로 넘어간 피해 (같은 공격을 두 번 세지 않게)
                if (dice && MON[m.t].barb > 0) { int bb = Math.Min(S.block, MON[m.t].barb); S.block -= bb; S.hp -= MON[m.t].barb - bb; ev.Add(new Ev { k = "barb", c = c, v = MON[m.t].barb - bb, b = bb }); }   // 가시 기사: 주사위 공격에 맞을 때마다 되찌른다 (방어 먼저)
                if (dice && !m.met && Has(S, "firstcontact")) { m.met = true; if (!MON[m.t].boss && d < m.hp) { m.cd++; ev.Add(new Ev { k = "delay", c = c, t = "firstcontact" }); } }   // 초면에 실례
                if (MON[m.t].brittle && m.armor > 0) { m.armor = 0; ev.Add(new Ev { k = "crack", c = c }); }
                bool fin = false;
                if (d < m.hp) { if (!(dice && Has(S, "finisher") && !MON[m.t].boss && m.hp - d <= 4)) { m.hp -= d; Kindle(S, m); return 0; } fin = true; d = m.hp; Flash(ev, "finisher"); }   // 마무리 일격 (퍼펙트 아님)
                int hp0 = m.hp; bool pip = PerfectPipSum && dice && first && vals.Sum() == hp0;   // 눈 합 퍼펙트: 배수·유물·방어 전 눈 합 == 남은 체력이면 넘쳐도 퍼펙트
                dmg = d - m.hp; m.hp = 0; col.RemoveAt(0); bool exact = (dmg == 0 || pip) && !fin && !reflecting; Perfect(S, exact, dice, !m.noScrap || MON[m.t].boss, c, hp0);   // 파편은 남은 체력 기준 (넘친 배수로 커지지 않게)
                ev.Add(new Ev { k = "kill", c = c, t = m.t, v = dmg, b = exact ? S.pchain : 0 });   // v = 넘친 피해, b = 퍼펙트 콤보 (0 = 퍼펙트 아님)
                if (MON[m.t].boss) { S.scrap += ScrapBoss; S.scrapBoss += ScrapBoss; } else if (!m.noScrap) { S.scrap += ScrapKill; S.scrapKill += ScrapKill; }
                if (MON[m.t].gold) { int gb = GoldBonus(S.stage); S.scrap += gb; S.scrapGold += gb; ev.Add(new Ev { k = "coin", c = c, v = gb, b = 1 }); }   // 처치 보너스 (b = 1)
                var sp = MON[m.t].split; if (sp == null && col.Count > 0) SetHold(S, c); else if (col.Count == 0 && Held(S, c)) S.hold[c] = false;
                if (sp != null) { for (int k = 0; k < 2 && col.Count < S.rows; k++) { var piece = Mk(sp, S.stage, S); piece.noScrap = true; col.Insert(0, piece); } ev.Add(new Ev { k = "split", c = c }); }
                OnKill(S, c, ev); FxKill(S, c, m, dmg, exact, dice, vals.Count == 1, ev);
                if (!pierce)
                {
                    if (dice && !over && Has(S, "overkill") && col.Count > 0 && dmg / 2 > 0) { over = true; dmg /= 2; ev.Add(new Ev { k = "relic", t = "overkill" }); continue; }   // 여력: 남은 피해 절반이 뒤 적에게 (한 번)
                    return dmg;
                } else if (++pk > depth) return 0;
            }
            return 0;
        }
        static bool reflecting;   // 퍼펙트 패링 반사 중 (처치는 보통 보상, 퍼펙트·콤보 없음)
        // 퍼펙트 콤보: 남은 체력과 정확히 같은 피해(또는 주사위 눈의 합)로 처치하면 콤보 +1, 쇠조각 = min(콤보, PerfectCap). 주사위 공격으로 넘치게 잡으면 콤보가 끊긴다 (유물 피해는 끊지 않는다)
        // 퍼펙트를 기록하는 유일한 곳: 콤보·쇠조각·파편 큐
        static void Perfect(State S, bool exact, bool dice, bool pays, int c, int d)   // pays: 쇠조각 없는 적(분열 조각)은 콤보만
        {
            if (!exact) { if (dice) S.pchain = 0; return; }
            S.perfects++; S.pfloor++; S.pchain++; S.pbest = Math.Max(S.pbest, S.pchain);
            if (PerfectSplash && S.splashQ != null && d / 2 > 0) S.splashQ.Add((c, d / 2));   // 퍼펙트 파편: 처치 피해의 절반이 양옆 열 앞 적에게 (내 턴에만, 적 턴엔 큐가 null)
            if (!pays) return; int b = Math.Min(S.pchain, PerfectCap); S.scrap += b; S.scrapPerfect += b;
        }
        // 처치 공통: 스킬 충전(사냥 나팔은 층마다 첫 충전 2킬), 흡혈, 연쇄 번개 큐
        // 다음 충전까지 필요한 처치 수 (사냥 나팔: 층마다 첫 충전은 2)
        public static int KillsNeed(State S) => Has(S, "horn") && !S.hornDone ? KillsPer(S) - 1 : KillsPer(S);
        // 모든 스킬: 최대 1충전, 3처치마다 1 (사용자 2026-12-20)
        public static int ChargeCap(State S) => MaxCharge;
        public static int KillsPer(State S) => KillsPerCharge;
        static void OnKill(State S, int c, List<Ev> ev)
        {
            S.kills++; S.ck++; int need = KillsNeed(S);
            if (S.ck >= need) { S.ck = 0; if (need != KillsPer(S)) { S.hornDone = true; ev.Add(new Ev { k = "relic", t = "horn" }); } if (S.charge < ChargeCap(S)) { S.charge++; ev.Add(new Ev { k = "charge" }); } }
            if (Has(S, "fang")) Heal(S, 3, false, null);
            if (S.hydraQ != null) S.hydraQ.Add(c);
        }
        // 유물 피해 묶음: Ev burst 뒤의 피해는 그 유물의 것 (메아리 꼬리 연출)
        static void Burst(State S, string id, int c, int v, List<Ev> ev, IEnumerable<int> targets, bool aoe = false)
        {
            var ts = targets.Where(n => n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)).ToList(); if (ts.Count == 0 || v <= 0) return;
            if (aoe && Has(S, "stormrod")) v += 2;   // 뇌운의 홀: 범위 피해 +2
            if (aoe && Has(S, "stormcloud")) v += 3;   // 먹구름
            if (aoe && Has(S, "shock")) foreach (int n in ts) SetRV(S, "shock#", RV(S, "shock#") | 1 << n);   // 감전
            int kb = S.kills; ev.Add(new Ev { k = "burst", t = id, c = c, v = v }); foreach (int n in ts) Hit(S, n, v, false, ev);
            if (aoe && S.kills > kb) S.aoeKill = true;
        }
        // 범위 피해 (폭풍·메아리처럼 Ev 머리를 따로 쓰는 것): 뇌운의 홀 +2, 처치 기록
        static void AoeAll(State S, int v, List<Ev> ev)
        {
            if (Has(S, "stormrod")) v += 2; if (Has(S, "stormcloud")) v += 3; int kb = S.kills;
            if (Has(S, "shock")) for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0 && !Held(S, c)) SetRV(S, "shock#", RV(S, "shock#") | 1 << c);
            for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) Hit(S, c, v, false, ev);
            if (S.kills > kb) S.aoeKill = true;
        }
        // 회복 공통: 백팔 염주는 시도한 양(넘친 양 포함, overflow=false면 실제 양)을 모은다
        static int Heal(State S, int amt, bool overflow, List<Ev> ev)
        {
            int h = Math.Max(0, Math.Min(amt, S.max - S.hp)); S.hp += h;
            if (Has(S, "overflowheal") && amt > h) S.block += amt - h;   // 넘치는 생명: 넘친 회복은 방어로
            if (Has(S, "beads") && !S.beadsFiring) S.healPool += overflow ? amt : h;
            if (ev != null) ev.Add(new Ev { k = "mend", v = h }); return h;
        }
        // 스킬 소모: 장전돼 있으면 여기서 쓴다 (ResolvePlayer 첫머리, 테스트처럼 적 턴만 돌릴 때는 ResolveEnemies 첫머리)
        static void ArmSkill(State S, List<Ev> ev)
        {
            if (!S.freeze) return; S.freeze = false; S.charge--; S.skillOn = Ch(S).skill;
            if (S.skillOn == "heal") Heal(S, HealAmt(S), true, ev);
        }
        static Die NewJoker(State S) { var d = new Die { kind = "joker", perm = true }; RollDie(S, S.dice.Count, d); d.mark = null; return d; }
        // 도박사 스킬: 조커 주사위 하나를 지금 트레이로 (족보 판정에서 아무 눈, 합은 굴린 눈). 칸에 놓아 쓸 때까지 다음 턴에도 남는다
        public static bool UseJoker(State S)
        {
            if (Ch(S).skill != "joker" || S.charge <= 0 || S.dice.Count >= DiceCap) return false;
            S.charge--; S.jokers++; S.skillOn = "joker"; S.dice.Add(NewJoker(S)); return true;
        }
        static IEnumerable<int> AllCols(State S) => Enumerable.Range(0, S.cols.Count);

        public static List<Ev> ResolvePlayer(State S)
        {
            var ev = new List<Ev>(); S.aoeKill = false; ArmSkill(S, ev); SetRV(S, "vamp#", 0); SetRV(S, "rage#", 0); SetRV(S, "shock#", 0); S.fxQ = Has(S, "firecracker") ? new List<int>() : null;
            var dp = PowerAt(S, Def); S.block += dp.val + BonusBlock(S); int k0 = S.kills;
            if (Has(S, "beads") && Hand(dp.tag) && dp.val > 0) { Heal(S, 2, true, ev); ev.Add(new Ev { k = "relic", t = "beads" }); }   // 백팔 염주: 방어칸 족보
            int usedJ = S.dice.Count(d => d.kind == "joker" && d.at != Tray); if (usedJ > 0) S.jokers = Math.Max(0, S.jokers - usedJ);   // 조커 주사위: 칸에 놓아 쓴 것만 사라진다
            if (S.tdie != null && S.dice.Any(d => d.kind == S.tdie && !d.perm && d.at != Tray) && --S.tturns <= 0) S.tdie = null;   // 임시 주사위: 칸에 놓아 쓴 턴에만 1회 소모 (사용자 2026-12-17)
            var atkCols = AtkCols(S);
            bool allin = Has(S, "allin") && atkCols.Count == 1 && S.dice.Count(d => d.at >= 0 && !d.rusty) >= 3;
            if (Has(S, "stash")) { var left = S.dice.Where(d => d.at == Tray && !d.curse && d.kind == null && !d.shadow && !d.kept && !d.rusty).Select(d => d.v).ToList(); S.stash = left.Count > 0 ? left : null; }   // 판돈 주머니
            if (Has(S, "pouch")) S.keep = S.dice.Where(d => d.at == Tray && !d.curse && !d.rusty).Select(d => d.v).DefaultIfEmpty(0).Max();
            S.siege = Has(S, "siege") ? atkCols.Count : 0;   // 포위 진형: 이번 적 턴 공격마다 −공격칸 수
            S.shardQ = 0; S.hydraQ = Has(S, "hydra") ? new List<int>() : null; S.chainLeft = 4; S.splashQ = new List<(int c, int v)>();
            var powers = new Power[S.cols.Count]; for (int c = 0; c < S.cols.Count; c++) powers[c] = PowerAt(S, c);   // 열 루프 전에 확정 (앞 열 처치가 뒤 열 배수를 바꾸지 않게)
            S.riposte = 0;   // 역습의 방패: 이번 턴 첫 공격칸에 썼다
            if (S.guardNow)   // 기사의 방패: 다 막아낸 다음 턴, 가장 큰 공격칸 ×1.5
            {
                int bc = KShieldCol(S, powers);
                if (bc >= 0) { powers[bc].mult += .5; powers[bc].val = PlusMult(powers[bc], 0); ev.Add(new Ev { k = "relic", t = "kshield" }); }
            }
            var spill = new List<(int c, int v)>(); var cat = new List<(int c, int v)>(); var chase = new bool[S.cols.Count];
            bool tripled = Big(dp.tag), domino = false; int bigCols = 0;
            for (int c = 0; c < S.cols.Count; c++)
            {
                var p = powers[c]; if (Big(p.tag)) tripled = true; var vals = ValsAt(S, c); bool solo = vals.Count == 1;
                if (vals.Count > 0 && Big(p.tag)) bigCols++;
                bool relicPierce = Has(S, "ladder") && p.tag.EndsWith("스트레이트") || allin && p.val > 0;
                bool pierce = relicPierce || Ch(S).pierce && Big(p.tag) || S.guardNow && Hand(p.tag);   // 기사의 방패: 족보 칸 관통
                int depth = relicPierce ? 99 : 1;   // 기사 관통은 바로 뒤 한 칸까지 (사용자 2026-12-17)
                int kb = S.kills, val = domino ? PlusMult(p, .5) : p.val; if (domino && p.val > 0) ev.Add(new Ev { k = "relic", t = "domino" }); domino = false;   // 도미노는 바로 다음 열만
                if (val > 0 && RV(S, "rage#") > 0) val += RV(S, "rage#");   // 피의 분노
                bool key = S.dice.Any(d => d.at == c && !d.rusty && d.mark != null && d.mark.type == "key") || solo && Has(S, "lonekey");   // 외톨이 열쇠
                int left = val > 0 ? Hit(S, c, DiceDmg(S, c, val), pierce, ev, vals, key, depth) : 0;
                bool killed = S.kills > kb;
                if (val > 0 && Has(S, "domino") && killed) domino = true;                                            // 도미노: 바로 오른쪽 열 ×1.5
                if (val > 0 && solo && killed && Has(S, "hmark") && !S.markRoll) { S.markRoll = true; ev.Add(new Ev { k = "relic", t = "hmark" }); }   // 사냥꾼의 표식: 다음 턴 리롤 +1
                if (val > 0 && solo && killed && Has(S, "hone") && S.honeUp < 3) { S.honeUp++; ev.Add(new Ev { k = "relic", t = "hone" }); }   // 숫돌
                if (vals.Count > 0 && !killed && Has(S, "chase")) chase[c] = true;                                    // 끈질긴 추격
                // 도탄: 혼자 놓인 주사위의 남은 피해가 오른쪽(없으면 왼쪽) 앞 적에게. 유물 피해 취급 (룬 못 뚫음). Ev bounce: c → v
                if (left > 0 && Has(S, "ricochet") && solo) { int n = BounceTo(S, c); if (n >= 0) { ev.Add(new Ev { k = "bounce", c = c, v = n }); Hit(S, n, left, false, ev); } }
                if (Has(S, "fork") && (p.tag == "투페어" || p.tag == "풀하우스")) spill.Add((c, p.val / 2));
                if (Has(S, "catapult") && vals.Count > 0 && Big(p.tag)) cat.Add((c, p.val / 3));
            }
            if (Has(S, "chase")) S.chase = chase;
            // 쌍갈래 창: 유물 피해 취급 (룬 못 뚫음). Ev fork 뒤의 피해는 꼬리 연출
            if (spill.Count > 0) { ev.Add(new Ev { k = "fork", v = spill.Max(x => x.v) }); foreach (var (c, v) in spill) foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0) Hit(S, n, v, false, ev); }
            int half = S.dice.Sum(Val) / 2;
            // 폭풍술사: 어느 칸이든(방어칸 포함) 트리플이면 턴당 1회 모든 앞줄에 전체 눈 합의 절반 (유물 피해 취급: 룬 못 뚫음). Ev k="wave"
            // 낙뢰(폭풍술사 스킬): 트리플이 없어도 폭풍, 트리플까지 서면 한 번 더
            int storms = Ch(S).storm && !S.stormUsed ? (tripled ? 1 : 0) + (S.skillOn == "bolt" ? 1 : 0) : 0;
            for (int w = 0; w < storms; w++) { S.stormUsed = true; ev.Add(new Ev { k = "wave", v = half }); AoeAll(S, half, ev); }
            int third = S.dice.Sum(Val) / 3;   // 메아리 종: 1/3 (절반일 때 봇 승률 80%로 혼자 튐, 2026-12-17)
            if (Has(S, "echo")) { ev.Add(new Ev { k = "echo", v = third }); AoeAll(S, third, ev); }
            // 유물 피해 큐 (열 루프 뒤라 같은 턴 주사위가 헛치지 않는다, design/relics-50.md 0-2)
            foreach (var (c, v) in cat) Catapult(S, c, v, ev);                                                               // 투석기: 맨 뒤 적 (1은 남긴다)
            if (S.shardQ > 0) { int v = S.shardQ; S.shardQ = 0; Burst(S, "shard", -1, v, ev, AllCols(S), true); }                  // 룬 파편
            if (Has(S, "twinbolt") && atkCols.Count(c => Hand(powers[c].tag)) >= 2) Burst(S, "twinbolt", -1, 6, ev, AllCols(S), true);   // 쌍둥이 번개
            int defSum = S.dice.Where(d => d.at == Def).Sum(Val);
            if (S.phGlass) { S.phGlass = false; Burst(S, "phantom", -1, 4, ev, AllCols(S)); }   // 환영 거울 + 모래시계: 층 첫 공격 때 늦춘 적마다 4
            if (Has(S, "bash") && defSum > 0 && !(S.skillOn == "freeze" || S.skillOn == "confuse"))                                         // 방패 밀치기: 이번 적 턴에 공격할 앞 적
                Burst(S, "bash", -1, defSum, ev, AllCols(S).Where(c => S.cols[c].Count > 0 && !Held(S, c) && !IceAt(S, c) && S.cols[c][0].cd == 1 && S.cols[c][0].atk > 0).ToList(), true);
            if (Has(S, "coil") && tripled && S.charge < ChargeCap(S)) { S.charge++; ev.Add(new Ev { k = "relic", t = "coil" }); ev.Add(new Ev { k = "charge" }); }   // 충전 코일
            if (Has(S, "growcrown") && bigCols > 0 && S.crownUp < 1) { S.crownUp = Math.Min(1, Math.Round(S.crownUp + .2 * bigCols, 2)); ev.Add(new Ev { k = "relic", t = "growcrown" }); }   // 자라는 왕관 (다음 공격부터)
            if (S.hydraQ != null) { while (S.hydraQ.Count > 0 && S.chainLeft > 0) { int c = S.hydraQ[0]; S.hydraQ.RemoveAt(0); int n = BounceTo(S, c); if (n < 0) continue; S.chainLeft--; Burst(S, "hydra", c, 5, ev, new[] { n }); } S.hydraQ = null; }   // 연쇄 번개
            if (Has(S, "beads") && S.healPool > 0) { int v = S.healPool; S.healPool = 0; S.beadsFiring = S.pure = true; Burst(S, "beads", -1, v, ev, AllCols(S), true); S.beadsFiring = S.pure = false; }   // 백팔 염주 파동 (방어도 무시)
            if (Has(S, "stormrod") && S.aoeKill && S.skillOn == null && S.rodUsed < 2 && S.charge < ChargeCap(S)) { S.rodUsed++; S.charge++; ev.Add(new Ev { k = "relic", t = "stormrod" }); ev.Add(new Ev { k = "charge" }); }   // 뇌운의 홀 환급
            // 퍼펙트 파편: 양옆 열 앞 적에게 절반 (유물 피해 취급, 파편으로 또 퍼펙트가 나면 이어서 터진다. 절반씩 줄어 끝난다)
            for (int guard = 0; S.splashQ.Count > 0 && guard < 40; guard++) { var (sc, sv) = S.splashQ[0]; S.splashQ.RemoveAt(0); Burst(S, PerfectId, sc, sv, ev, new[] { sc - 1, sc + 1 }); }
            S.splashQ = null;
            FxAfterPlayer(S, ev, powers, atkCols, k0, tripled, 0);
            if (Has(S, "loot") && S.kills - k0 >= 2) { S.loot = 1; ev.Add(new Ev { k = "loot" }); }
            return ev;
        }
        static int BounceTo(State S, int c) { foreach (int n in new[] { c + 1, c - 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0 && !Held(S, n)) return n; return -1; }
        // 투석기: 그 열 맨 뒤 적에게 유물 피해, 죽이지는 않는다 (뒤 적이 없으면 앞 적에게 보통 유물 피해). Ev burst 뒤 Ev backhit(c, v, b = 줄)
        static void Catapult(State S, int c, int v, List<Ev> ev)
        {
            var col = S.cols[c]; if (v <= 0 || col.Count == 0) return;
            if (col.Count == 1 || Held(S, c) && col.Count == 1) { Burst(S, "catapult", c, v, ev, new[] { c }); return; }
            int r = col.Count - 1; var m = col[r]; ev.Add(new Ev { k = "burst", t = "catapult", c = c, v = v });
            if (m.rune > 0) { ev.Add(new Ev { k = "rune", c = c, b = r }); return; }
            if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c, b = r }); return; }
            int d = Math.Min(Math.Max(0, v - ArmorOf(S, m)), m.hp - 1); if (d > 0) { m.hp -= d; ev.Add(new Ev { k = "backhit", c = c, v = d, b = r }); }
        }

        // 방어칸 밖에서 이번 턴에 얻는 방어 (양손 방패·남은 숨·짝꿍 방패)
        public static int BonusBlock(State S) => (Has(S, "buckler") ? S.dice.Where(d => d.at >= 0 && !d.rusty && d.v <= 2).Sum(d => d.v) : 0) + (Has(S, "breath") ? 2 * S.rerolls : 0)
            + (Has(S, "pairguard") ? 3 * AtkCols(S).Count(c => Hand(ComboAt(S, c).tag)) : 0) + FxBlock(S);
        // 적 턴에 실제로 쓸 방어 (미리보기 = 결과)
        public static int BlockPreview(State S) => S.block + PowerAt(S, Def).val + BonusBlock(S);

        public static bool GoldOn = true;   // 옛 테스트·측정용 끄기
        // 황금 고블린 등장: 정한 턴 이후 적 차례 끝, 빈 앞 타일(위층 대기·보스 열 제외)이 생기면 (Ev drop t=goldgob)
        public static void GoldSpawn(State S, List<Ev> ev)
        {
            if (S.goldTurn <= 0 || S.turn < S.goldTurn) return;
            var ok = Enumerable.Range(0, S.cols.Count).Where(c => S.cols[c].Count == 0 && !Held(S, c) && c != S.bossCol).ToList(); if (ok.Count == 0) return;
            int c2 = ok[(int)(GRnd(S) * ok.Count)]; S.goldTurn = 0; S.cols[c2].Add(Mk("goldgob", S.stage, S)); ev.Add(new Ev { k = "drop", c = c2, t = "goldgob" });
        }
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
        public static bool ToggleFreeze(State S) { if (S.freeze) S.freeze = false; else if (S.charge > 0 && Ch(S).skill != "joker") S.freeze = true; return S.freeze; }

        // 소환 (T.summonMax 마리까지). Ev summon: c = 소환된 열, v = 소환한 몬스터의 열 (연출이 시전자를 찾는다)
        static void Summon(State S, MonDef T, int src, List<Ev> ev) { if (T.summonMax == 0 || S.cols.Sum(x => x.Count(y => y.t == T.summon && y.noScrap)) < T.summonMax) { int o2 = SlotFor(S, T.summon, false); if (o2 >= 0) { var sm = Mk(T.summon, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = T.summon }); } } }

        public static List<Ev> ResolveEnemies(State S)
        {
            var ev = new List<Ev>(); ArmSkill(S, ev); string on = S.skillOn; bool confuse = on == "confuse";
            var phq = new List<(int c, int v)>(); var phCols = new HashSet<int>();   // 환영 거울: 적 행동 루프 뒤에 처리
            int hp0 = S.hp; bool attacked = false;
            int inc = 0, blk0 = S.block; var atkd = new List<(int c, Mon m, int v)>();   // 퍼펙트 패링: 이번 적 턴 공격 합과 그 공격자들
            if (on != null && Has(S, "eye")) Burst(S, "eye", -1, 6, ev, AllCols(S), true);   // 폭풍의 눈
            if (on == "freeze") ev.Add(new Ev { k = "freeze" });
            else
            {
                for (int c = 0; c < S.cols.Count; c++)
                {
                    var col = S.cols[c]; if (col.Count == 0 || Held(S, c)) continue;
                    if (IceAt(S, c)) { ev.Add(new Ev { k = "ice", c = c }); continue; }   // 서리: 대기도 안 줄고 멈춘다
                    for (int r = 0; r < col.Count; r++)   // 앞줄 + 뒷줄 궁수
                    {
                    var m = col[r]; if (r > 0 && !MON[m.t].ranged) continue;
                    if (m.sc > 0 && --m.sc <= 0) { m.sc = m.every; Summon(S, MON[m.t], c, ev); }   // 리치: 소환은 공격과 따로, summonLag턴 늦게
                    if (MON[m.t].royal && m.mode != 2) continue;   // 눈먼 왕: 1페이즈(숨음·비틀거림)엔 KingTurn만
                    if (--m.cd > 0) continue; m.cd = m.every; var T = MON[m.t];
                    if (confuse) { ev.Add(new Ev { k = "confuse", c = c }); phCols.Add(c); if (r == 0 && m.atk > 0 && Has(S, "phantom")) phq.Add((c, m.atk)); continue; }   // 혼란: 이번 행동을 건너뛰고 대기가 처음부터 (환영 거울: 자기 공격력만큼)
                    if (T.gold) { int st = Math.Min(Math.Max(0, S.scrap), GoldSteal(S.stage)); S.scrap -= st; S.scrapGold -= st; ev.Add(new Ev { k = "steal", c = c, v = st }); if (col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "flee", c = c }); } break; }   // 황금 고블린: 훔쳐 달아난다
                    bool altSum = T.alt && m.mode == 1; if (T.alt) m.mode ^= 1;   // 번갈아: 소환 차례면 공격하지 않는다
                    if (m.heal > 0) { foreach (var o in S.cols) if (o.Count > 0) o[0].hp = Math.Min(o[0].max, o[0].hp + m.heal); ev.Add(new Ev { k = "heal", c = c, v = m.heal }); }
                    if (m.atk > 0 && !altSum)
                    {
                        attacked = true; int raw = FxIncoming(S, m, c, Math.Max(0, m.atk - S.siege), ev);   // 포위 진형 → 새 유물 (RelicFx)
                        if (Has(S, "ward") && !S.wardUsed && raw > 0) { int w = Math.Min(8, raw); raw -= w; S.wardUsed = true; ev.Add(new Ev { k = "ward", c = c, v = w }); }   // 수호 부적
                        int b = Math.Min(S.block, raw); S.block -= b; S.hp -= raw - b; ev.Add(new Ev { k = "hit", c = c, v = raw - b, b = b, t = m.t }); inc += raw; if (raw > 0) atkd.Add((c, m, raw));
                        if (Has(S, "gate") && raw > 0 && b == raw && !T.boss && !m.gated) { m.cd++; m.gated = true; ev.Add(new Ev { k = "delay", c = c, t = "gate" }); if (Has(S, "phantom") && r == 0) phq.Add((c, 4)); } else m.gated = false;   // 무쇠 성문 (같은 적 연속 불가)
                        if (Has(S, "thorns")) Hit(S, c, 4, false, ev); if (Has(S, "parry") && b > 0 && col.Count > 0 && col[0] == m) Hit(S, c, b, false, ev);
                    }
                    if (T.rune) m.rune = RuneRoll(S); // 다시 생길 때도 지금 나올 수 있는 눈 안에서
                    if (T.hex) { S.curse = Math.Min(S.curse + 1, 2); ev.Add(new Ev { k = "hex", c = c }); }
                    if (T.boom && col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "boom", c = c }); }
                    if (T.bind) { S.bind = true; ev.Add(new Ev { k = "bind", c = c }); }
                    if (T.lockDef) { S.defLock = true; ev.Add(new Ev { k = "chain", c = c }); }
                    if (T.tome) { m.mode ^= 1; ev.Add(new Ev { k = "page", c = c, v = m.mode }); }
                    if (T.ban) { m.ban = RuneRoll(S); if (!m.rage && m.hp * 2 <= m.max) { m.rage = true; m.every = 2; m.cd = 2; } }
                    if (T.summon != null && T.summonLag == 0 && (!T.alt || altSum)) Summon(S, T, c, ev);
                    }
                }
                // 퍼펙트 패링: 공격 합이 적 턴 시작 방어와 딱 같으면(전부 막힘) 맞은 만큼 공격한 적에게 되돌린다. 그 열 맨 앞에 남은 공격자만 (뒷줄 궁수·터진 폭탄은 없음). Ev pparry ~ pparryend
                if (PerfectParry && inc > 0 && inc == blk0 && S.block == 0)
                {
                    ev.Add(new Ev { k = "pparry", v = inc }); reflecting = true;
                    try { foreach (var (c, m, v) in atkd) if (S.cols[c].Count > 0 && S.cols[c][0] == m) { ev.Add(new Ev { k = "reflect", c = c, v = v }); Hit(S, c, v, false, ev); } }
                    finally { reflecting = false; }
                    ev.Add(new Ev { k = "pparryend" });
                }
                if (confuse && Has(S, "phantom")) for (int c = 0; c < S.cols.Count; c++) if (!phCols.Contains(c) && S.cols[c].Count > 0 && !Held(S, c)) { S.cols[c][0].cd++; ev.Add(new Ev { k = "delay", c = c, t = "phantom" }); }   // 환영 거울: 나머지 앞줄 대기 +1
                var phDone = new HashSet<int>(); foreach (var (c, v) in phq) if (phDone.Add(c)) Burst(S, "phantom", c, v, ev, new[] { c });   // 열마다 턴당 1회
                // 구울: 이번 턴 안 맞았으면 공격 +grow (최대 3번). 행동 뒤라 다음 턴 표시값 = 실제값
                for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) { var g = S.cols[c][0]; int gr = MON[g.t].grow; if (gr > 0 && !g.hurt && g.grown < 3) { g.grown++; g.atk += gr; ev.Add(new Ev { k = "grow", c = c, v = gr }); } }
                foreach (var col in S.cols) foreach (var x in col) { x.hurt = false; if (x.rage && x.cd != x.every) x.ban = RuneRoll(S); }   // 분노한 왕은 행동 안 한 턴에도 눈을 바꾼다
                KingTurn(S, ev);
                if (--S.reinfCd <= 0) { S.reinfCd = S.reinfEvery; DropReinf(S, ev); }
                GoldSpawn(S, ev);
            }
            // 위층에서 쉬던 적이 내려온다 (Ev fall)
            for (int c = 0; c < S.cols.Count; c++) if (RawHeld(S, c)) { S.hold[c] = false; if (S.cols[c].Count > 0) { ev.Add(new Ev { k = "fall", c = c }); Spike(S, c, ev); if (Has(S, "timethief") && S.cols[c].Count > 0) { S.cols[c][0].cd++; ev.Add(new Ev { k = "delay", c = c, t = "timethief" }); if (Has(S, "phantom")) Burst(S, "phantom", c, 4, ev, new[] { c }); } } }   // 시간 도둑 (환영 거울 4)
            if (S.cols.All(c => c.Count == 0)) for (int i = 0, n = Stage(S.stage).wide > 0 ? 2 : S.cols.Count; i < n; i++) DropReinf(S, ev);
            S.carry = Has(S, "sandbag") ? Math.Min(10, S.block / 2) : 0;
            bool clean = attacked && S.hp >= hp0;   // 공격을 받았는데 체력을 잃지 않음
            S.riposte = Has(S, "riposte") && clean ? Math.Min(8, S.block) : 0;   // 역습의 방패
            S.guard = Has(S, "kshield") && clean;                                 // 기사의 방패: 다음 턴 반격
            if (Has(S, "bandage") && clean && S.bandHeal < 6 && S.hp < S.max) { int h = Math.Min(Math.Min(2, 6 - S.bandHeal), S.max - S.hp); S.hp += h; S.bandHeal += h; if (Has(S, "beads")) S.healPool += h; ev.Add(new Ev { k = "mend", v = h }); ev.Add(new Ev { k = "relic", t = "bandage" }); }   // 붕대
            FxAfterEnemies(S, ev, attacked, Math.Max(0, hp0 - S.hp), clean, 0);
            S.siege = 0; S.skillOn = null;
            if (S.hp <= 0 && Has(S, "phoenix") && !S.phoenixUsed) { S.phoenixUsed = true; int h = JsRound(S.max * .5); S.hp = h; ev.Add(new Ev { k = "revive", v = h }); }   // 불사조 깃털
            return ev;
        }

        public static bool Held(State S, int c) => RawHeld(S, c) || KingHidden(S, c);
        static bool RawHeld(State S, int c) => S.hold != null && c < S.hold.Length && S.hold[c];

        // ═══ 눈먼 왕 (사용자 2026-12-20) ═══
        // Mon.mode 0 = 근위대 뒤에 숨음(앞 타일 빈 채로 한 칸 뒤, 피해 안 받음) / 1 = 비틀거림(앞으로 나와 grown턴 동안 행동 안 함) / 2 = 2페이즈(앞에서 싸움)
        // Mon.grown = 숨은 동안 행동 카운터 · 비틀거림 남은 턴 · 2페이즈 경과 턴
        public static readonly string[] KingGuards = { "kg_rune", "kg_shade", "kg_shield", "kg_holy", "kg_wraith" };   // 보스 열을 뺀 다섯 열, 왼쪽부터
        public static readonly string[] KingCalls = { "runeknight", "wraith", "shade", "jailer", "paladin", "warden" };   // 숨은 왕이 부르는 특수 몹
        public const int KingGuardAtk = 5, KingGroggy = 2, KingCallEvery = 3, KingCallMax = 3, KingBombEvery = 2, KingBombs = 2, KingBombMax = 4, KingRuneEvery = 3;
        public static Mon King(State S) => S.bossCol >= 0 && S.bossCol < S.cols.Count ? S.cols[S.bossCol].FirstOrDefault(m => MON[m.t].royal) : null;
        public static bool KingHidden(State S, int c) { if (c != S.bossCol || c < 0 || c >= S.cols.Count || S.cols[c].Count == 0) return false; var k = S.cols[c][0]; return MON[k.t].royal && k.mode == 0; }
        public static int GuardsLeft(State S) => S.cols.Sum(col => col.Count(m => MON[m.t].kguard));
        // 근위대 5명이 앞으로: 보스 열 밖 다섯 열 맨 앞에 끼어든다 (열이 꽉 찼으면 그 열은 건너뜀). 나오자마자 창을 세운다 (대기 1)
        public static void Rally(State S, List<Ev> ev)
        {
            var k = King(S); if (k == null) return; k.mode = 0; k.grown = 0; k.cd = k.every;
            int gi = 0;
            for (int c = 0; c < S.cols.Count; c++)
            {
                if (c == S.bossCol) continue; var t = KingGuards[gi++ % KingGuards.Length]; var col = S.cols[c]; if (col.Count >= S.rows) continue;
                var g = Mk(t, S.stage, S); g.atk = KingGuardAtk; g.cd = 1; g.noScrap = true; col.Insert(0, g); if (S.hold != null && c < S.hold.Length) S.hold[c] = false;
            }
            ev?.Add(new Ev { k = "rally", c = S.bossCol });
        }
        // 적 행동 뒤 왕의 차례 (빙결 턴엔 안 온다)
        static void KingTurn(State S, List<Ev> ev)
        {
            var k = King(S); if (k == null) return; int src = S.bossCol;
            if (k.mode == 0)
            {
                if (GuardsLeft(S) == 0) { k.mode = 1; k.grown = KingGroggy; k.cd = k.every; ev.Add(new Ev { k = "groggy", c = src, v = KingGroggy }); return; }
                if (++k.grown % KingCallEvery == 0 && S.cols.Sum(col => col.Count(m => m.noScrap && KingCalls.Contains(m.t))) < KingCallMax)
                {
                    var t = PickR(S, KingCalls); int o2 = SlotFor(S, t, false);
                    if (o2 >= 0) { var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = t }); }
                }
            }
            else if (k.mode == 1)
            {
                if (--k.grown > 0) return;
                if (k.hp * 2 <= k.max) { k.mode = 2; k.grown = 0; k.cd = k.every; ev.Add(new Ev { k = "phase2", c = src }); }
                else Rally(S, ev);
            }
            else
            {
                k.grown++;
                if (k.grown % KingBombEvery == 0) for (int i = 0; i < KingBombs && S.cols.Sum(col => col.Count(m => m.t == "bomb")) < KingBombMax; i++)
                    { int o2 = SlotFor(S, "bomb", false); if (o2 < 0) break; var bm = Mk("bomb", S.stage, S); bm.noScrap = true; S.cols[o2].Add(bm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = "bomb" }); }
                if (k.grown % KingRuneEvery == 0 && k.rune == 0) { k.rune = RuneRoll(S); ev.Add(new Ev { k = "kingrune", c = src, v = k.rune }); }
            }
        }
        static void SetHold(State S, int c) { if (S.hold == null || S.hold.Length < S.cols.Count) Array.Resize(ref S.hold, S.cols.Count); S.hold[c] = true; }

        public static bool Cleared(State S) => S.reinf.Count == 0 && S.cols.All(c => c.Count == 0);

        // 시뮬레이션 미리보기 (design/relics-50.md 0-1): 상태를 복제해 실제 해결을 돌린 결과. 미리보기 = 결과
        public class Sim { public int[] dealt, splash; public bool[] kills, perfect; public int threat, block, hpLoss; public bool parry; }   // parry = 이번 배치로 퍼펙트 패링   // perfect = 그 열 맨 앞 적이 딱 맞게 죽는다
        static Sim simCache; static State simState; static long simKey;
        static long SimKey(State S)
        {
            unchecked
            {
                long h = 17; foreach (var d in S.dice) h = h * 31 + Val(d) * 16 + (d.at + 3); h = h * 31 + S.rolled; h = h * 31 + (S.freeze ? 1 : 0); h = h * 31 + S.block; h = h * 31 + S.hp; h = h * 31 + S.relics.Count; h = h * 31 + S.turn; h = h * 31 + S.charge; h = h * 31 + S.riposte; h = h * 31 + S.honeUp; h = h * 31 + (int)(S.crownUp * 20); if (S.rv != null) foreach (var kv in S.rv) h = h * 31 + kv.Key.GetHashCode() * 7 + kv.Value; h = h * 31 + (S.stormUsed ? 1 : 0) + (S.noDef ? 2 : 0) + (S.guardNow ? 4 : 0) + (S.stash?.Count ?? 0) * 8 + S.healPool * 64 + (S.skillOn?.GetHashCode() ?? 0); h = h * 31 + S.jokers + S.dice.Count(d => d.kind == "joker") * 5; foreach (var r in S.relics) h = h * 31 + r.GetHashCode();
                foreach (var d in S.dice) h = h * 31 + (d.mark == null ? 0 : d.mark.type.GetHashCode() + d.mark.lv) + (d.locked ? 7 : 0) + (d.bound ? 13 : 0);
                if (S.chaseNow != null) foreach (var b in S.chaseNow) h = h * 31 + (b ? 1 : 0);
                foreach (var c in S.cols) { h = h * 31 + c.Count; foreach (var m in c) h = h * 31 + m.hp * 7 + m.cd + (m.shield ? 1000 : 0) + m.rune * 100 + m.armor * 10000 + m.ban * 100000 + m.sc * 13 + m.t.GetHashCode() + m.atk * 3 + m.mode * 17 + (m.rage ? 9 : 0); }
                return h;
            }
        }
        public static Sim Preview(State S)
        {
            long key = SimKey(S); if (simCache != null && ReferenceEquals(simState, S) && simKey == key) return simCache;
            var T = Clone(S); int n = S.cols.Count; var r = new Sim { dealt = new int[n], kills = new bool[n], perfect = new bool[n], splash = new int[n] }; var seen = new bool[n];
            var ev = ResolvePlayer(T);
            foreach (var e in ev) { if (e.k == "dmg" && e.b == 0 && e.c >= 0 && e.c < n) r.dealt[e.c] += e.v; if (e.k == "burst" && e.t == PerfectId) { if (e.c - 1 >= 0 && e.c - 1 < n) r.splash[e.c - 1] += e.v; if (e.c + 1 < n) r.splash[e.c + 1] += e.v; }   // 퍼펙트 파편이 갈 열
                if (e.k == "kill" && e.c >= 0 && e.c < n) { if (!seen[e.c]) { seen[e.c] = true; r.perfect[e.c] = e.b > 0; } r.kills[e.c] = true; } }
            r.block = T.block;
            if (!Cleared(T)) { int hp = T.hp; var en = ResolveEnemies(T); foreach (var e in en) { if (e.k == "hit") r.threat += e.v + e.b; if (e.k == "pparry") r.parry = true; } r.hpLoss = Math.Max(0, S.hp - T.hp); }
            simCache = r; simState = S; simKey = key; return r;
        }
        // 그 열 앞 적들이 이번 턴 받을 피해 (주사위·유물 피해 모두, 방어도·룬·빗나감 반영)
        public static int ProjDmg(State S, int c) => c < 0 || c >= S.cols.Count || S.cols[c].Count == 0 ? 0 : Preview(S).dealt[c];
        public static bool ProjPerfect(State S, int c) => c >= 0 && c < S.cols.Count && S.cols[c].Count > 0 && Preview(S).perfect[c];   // 주사위 배치대로면 맨 앞 적이 퍼펙트 처치
        public static int ProjSplash(State S, int c) => c >= 0 && c < S.cols.Count && S.cols[c].Count > 0 ? Preview(S).splash[c] : 0;   // 이번 배치로 그 열에 튈 퍼펙트 파편 피해
        public static bool RuneBlocked(State S, int c) => S.cols[c].Count > 0 && S.cols[c][0].rune > 0 && S.dice.Any(d => d.at == c) && !RuneOk(S, c, S.cols[c][0].rune);

        // 이번 적 턴에 실제로 들어올 공격 합 (방어 전, 현재 배치로 처치될 적 제외, 포위·수호 반영, 빙결 중이면 0)
        public static int Threat(State S) => Preview(S).threat;

        // 제안: 카드마다 등급을 먼저 뽑고(층별 확률, RareOdds·LegendOdds) 그 등급에서 하나 (그 등급이 바닥나면 한 등급 아래, 다 없으면 남은 전체).
        // 빌드 끌림: 가진 유물과 대표 태그가 같은 후보가 그 등급에 있으면 30%로 그 안에서. 난수는 제안 전용 시드 (design/relics-50.md 0-4)
        public static List<RelicDef> Offer(State S)
        {
            bool capped = BaseDice(S) >= DiceCap;
            var pool = RELICS.Where(r => !Has(S, r.id) && !S.tossed.Contains(r.id) && Act(S.stage) >= r.act && (r.cond == null || r.cond(S)) && !(capped && r.tag == "주사위")).ToList(); var o = new List<RelicDef>();
            var tags = new HashSet<string>(S.relics.Select(id => RELICS.Concat(UNIQUE).FirstOrDefault(x => x.id == id)?.tag).Where(t => t != null && t != "대응" && t != "성장"));
            double rare = RareOdds(S.stage), leg = LegendOdds(S.stage);
            while (o.Count < 3 && pool.Count > 0)
            {
                double r = ORnd(S) * 100; int t = r < leg ? 2 : r < leg + rare ? 1 : 0;
                var tier = pool.Where(x => x.rar == t).ToList(); while (tier.Count == 0 && t > 0) { t--; tier = pool.Where(x => x.rar == t).ToList(); } if (tier.Count == 0) tier = pool;   // 바닥나면 한 등급 아래
                var near = tier.Where(x => tags.Contains(x.tag)).ToList(); if (near.Count > 0 && ORnd(S) < .3) tier = near;
                var p = tier[(int)Math.Floor(ORnd(S) * tier.Count)]; o.Add(p); pool.Remove(p);
            }
            return o;
        }
        public static int Rarity(string id) => RELICS.Concat(UNIQUE).FirstOrDefault(r => r.id == id)?.rar ?? 0;
        public static readonly string[] RarityName = { "일반", "희귀", "전설", "고유" };
        // 첫 상점(0층)은 일반만, 뒤로는 층마다 조금씩 (사용자 2026-12-20): 희귀 5%+2%p/층 최대 35, 전설 1%+0.7%p/층 최대 12
        public static double RareOdds(int stage) => stage <= 0 ? 0 : Math.Min(35, 5 + 2.0 * (stage - 1));
        public static double LegendOdds(int stage) => stage <= 0 ? 0 : Math.Min(12, 1 + .7 * (stage - 1));
        public static void PickRelic(State S, string id) { S.relics.Add(id); if (id == "grail") { S.max += 15; S.hp += 15; } }
        // 유물 교체: 고유 유물은 못 버린다. 버린 유물은 다시 제안되지 않는다 (성배 회복 반복 차단)
        public static bool SwapRelic(State S, string outId, string inId)
        {
            if (UNIQUE.Any(u => u.id == outId) || !S.relics.Remove(outId)) return false;
            S.tossed.Add(outId);
            if (outId == "grail") { S.max -= 15; S.hp = Math.Min(S.hp, S.max); }
            if (outId == "pouch") S.keep = 0; if (outId == "sandbag") S.carry = 0; if (outId == "loot") S.loot = 0; if (outId == "chase") S.chase = S.chaseNow = null; if (outId == "riposte") S.riposte = 0; if (outId == "hone") S.honeUp = 0; if (outId == "growcrown") S.crownUp = 0; S.rv.Remove(outId); S.rv.Remove(outId + ">");
            PickRelic(S, inId); return true;
        }
        public static int RestAmt(State S) => JsRound(S.max * (S.ember >= 6 ? .25 : .4));   // 불씨 6단계: 25%
        // 불씨 3단계: 보스가 체력 절반 아래로 처음 내려가면 곧바로 움직인다 (대기 1)
        public static void Kindle(State S, Mon m) { if (S.ember >= 3 && !m.kindled && MON[m.t].boss && m.hp * 2 <= m.max) { m.kindled = true; m.cd = Math.Min(m.cd, 1); } }
        public static void Rest(State S) { S.hp = Math.Min(S.max, S.hp + RestAmt(S)); }
        // 층 돌파 쇠조각(막마다 3.5×층 반올림, 보스층 포함)을 더하고 다음 층
        public static bool RelicFull(State S) => S.relics.Count >= RelicCap(S);
        public static int RelicCap(State S) => MaxRelics - 2 + Math.Min(BuildAct(S), 2);
        public static int BuildAct(State S) => Act(S.stage % 6 == 5 && S.shop != null ? S.stage + 1 : S.stage);   // 보스를 깬 뒤 상점은 다음 막 칸으로 (막간 보상)   // 유물 칸 1막 4 · 2막 5 · 3막 6 (고유 포함) — 빌드가 막마다 자라게 (사용자 2026-12-19)
        // 막간: 보상 하나 (유물 칸을 쓰지 않는다). 회복 없음 (사용자 2026-12-18)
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
        }
        public static int Boons(State S, string id) => S.boons.Count(r => r == id);
        // 층 돌파 쇠조각: 상점 전에 먼저 준다 (같은 층에 두 번 주지 않는다)
        public static void PayFloor(State S) { if (S.paidStage == S.stage) return; S.paidStage = S.stage; int f = ScrapFloor(S.stage); S.scrap += f; S.scrapFloor += f; }
        public static void NextStage(State S) { FxClear(S); PayFloor(S); S.shop = null; S.stage++; StartStage(S); }
    }
}
