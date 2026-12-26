// 주사위 기사 규칙 코어. UnityEngine 의존 없음 — 웹 프로토타입(../dice-knight/index.html의 logic 스크립트)을 1:1 이식.
// RulesTest(Editor)가 assert와 밸런스 봇으로 검증한다. 연출 레이어는 State를 읽고 Ev 목록을 재생만 한다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceKnight
{
    public partial class MonDef
    {
        public string id, name, desc;
        public int hp, atk, every, cost, armor, heal, atk2, hp2;   // hp2: 2막 1층(7층) 체력. 그 뒤로는 같은 곡선 비율로 오른다 (보스·엘리트 제외, 사용자 2026-12-22 "2막 오크 54")   // atk2: 2막부터 고정 공격력 (곡선 대신, 막마다 +AtkFixAdd. 보스·엘리트 제외, 사용자 2026-12-22)
        public bool rune, back, reinfOnly, hex, boom, boss;
        public string split, summon;
        public string jinx;   // 흑마법 계열 디버프: "seal" 리롤 봉인, "pair" 페어 배수 −0.5 (살아 있는 동안)
        // 3막 확장 (design/three-acts.md): 뒷줄에서도 쏨 / 주사위 n개 이상 공격 회피 / 양옆 방어도 / 안 맞으면 공격 증가 / 이 눈 초과가 섞이면 통과 / 방어칸 잠금 / 보스: 봉인↔무딤 책, 금지된 눈
        public bool ranged, lockDef, tome, ban, alt; public int dodge, guard, grow, maxFace, summonMax, summonLag;   // summonLag: 소환을 공격과 떼어 n턴 늦게 (첫 소환 every+n턴째, 그 뒤 every턴마다)
        // 묶음 1217b: 도발(다른 열 주사위 피해 절반) / 천상 보호막(첫 피해 무효) / 깨지는 갑옷 / 행동하면 가장 큰 주사위 잠금
        public bool taunt, divine, brittle, bind;
        public bool royal, kguard;   // 눈먼 왕(근위대 보스) / 왕의 근위대 (사용자 2026-12-20)
        public bool gold;   // 황금 고블린: 맞을 때마다 쇠조각을 떨구고, 한 번 행동하면 쇠조각을 훔쳐 달아난다 (사용자 2026-12-19)
        public bool elite;   // 엘리트: 각 막 3층 가운데 열에 홀로 선다 (보스처럼 자리 잡지만 막 보스는 아님). 쓰러뜨린 뒤 보상 3택 1 (사용자 2026-12-21)
        public int barb;   // 가시: 주사위 공격에 맞을 때마다 플레이어에게 이만큼 되찌른다, 방어로 먼저 막힌다 (사용자 2026-12-20)
    }

    // 캐릭터 특성 (design/gdd/meta-progression.md §5). relic: 고유 시작 유물(시작 유물 선택 생략), storm: 트리플이면 턴당 1회 모든 앞줄에 전체 주사위 합의 절반
    public class CharDef { public string id, name, line, desc, relic; public int hp, dice = 3, rerolls, cost; public double pair, triple; public bool pierce, storm, recoil; public uint color = 0xe8c26a; public string skill = "freeze", chargeBy = "kill"; public int charges = 1, apen, rpen; }   // charges: 최대 충전, chargeBy: kill(3처치)/perfect(퍼펙트마다), recoil: 퍼펙트 아닌 처치는 넘친 피해만큼 자해, apen/rpen: 방어도·룬 관통 (사용자 2026-12-24)

    // 면 각인 (§4): forge 벼림 / shield 방패 / key 열쇠, lv 1~2
    public class Mark { public string type; public int lv; }
    // 대장간에서 정한 출정 구성. 기본값 = 웹판과 같은 6/6/6·각인 없음·견습 기사
    public class Loadout { public int[] faces = { 6, 6, 6 }; public Mark[][] marks; public string ch = "knight"; public int ember; public int[] rust; }   // ember: 불씨 단계, rust: 주사위별 녹슨 면 비트

    public partial class StageDef { public int cols, rows, budget, start, every, wide;   // wide: 동시에 몬스터가 서는 열 수 상한 (0 = 제한 없음)
        public string[] pool; public string boss; public string[] once; }   // once: 이 층 한 전투에 (처음 판 + 증원 합쳐) 한 마리만 나오는 몹 (사용자 2026-12-22 "1막 보스에서 오크 한마리")
    public class RelicDef { public string id, name, desc, tag; public uint color; public int rar, act; public Func<State, bool> cond; }   // rar 0 일반 / 1 희귀 / 2 전설, tag 대표 빌드, cond 제안 조건, act 첫 제안 막 (design/relics-50.md)

    public partial class Mon { public string t; public int hp, max, atk, every, cd, armor, heal, rune, ban, mode, grown, sc; public bool noScrap, hurt, rage, shield, gated, kindled, met; public int psn; public MonDef Def => Rules.MON[t]; }   // psn: 남은 독 턴 (도적 독 바른 단검)

    // v = 눈(1~6), face = 굴려서 나온 면 번호(0~5, 눈-1), mark = 그 면의 각인(없으면 null)
    // bonus = 증강으로 더해진 주사위 (다른 색), shadow = 그림자 눈
    public class Die { public double u = -1; public int v; public int at = Rules.Tray; public bool locked, curse, bonus, shadow, bound, perm, kept, rusty, pin; public string kind, ench; public Mark mark; }   // perm: 유물 주사위(꼬마·큰, 턴 수 없음), kept: 쌈지가 남긴 주사위   // kind: 임시 주사위 종류 (null = 보통), bound: 잠금 (CanUse)   // u: 굴릴 때 뽑은 난수 (-1 = 안 굴림, Core/Throw.cs)

    // 연출 레이어가 순서대로 재생하는 결과 이벤트 (k: dmg/armor/rune/runebreak/kill/split/charge/heal/hit/hex/boom/summon/drop/freeze)
    public struct Ev { public string k; public int c, v, b; public string t; }

    public struct Power { public int val; public string tag; public double mult; public int bse, flat; public double hand, cm; }   // bse·hand·cm·flat: 연산식 표시용 (PowerAt)

    public partial class State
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
        public int luck;                       // 행운: 던지기 게이지가 미는 확률을 키운다 (상점 네잎클로버, Core/Throw.cs)
        public int chargeUp;                   // 엘리트 보상: 스킬 최대 충전 +1 누적 (ChargeCap)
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
        public const int MaxPerSlot = 5;   // 칸당 주사위 (Dice3D가 막는다). 유물은 개수 제한 없음 (사용자 2026-12-21)
        // 캐릭터 CHARS 는 balance/balance.json "chars" (Balance.g.cs)
        public static readonly string[] CharOrder = { "knight", "mystic", "monk", "gambler", "hunter", "storm" };
        public static string SkillName(string skill) => skill == "confuse" ? "혼란" : skill == "heal" ? "회복" : skill == "joker" ? "조커" : skill == "aim" ? "조준" : skill == "bolt" ? "폭풍" : skill == "focus" ? "집중" : skill == "vital" ? "급소" : skill == "reroll" ? "한 번 더" : "빙결";
        public static bool InstantSkill(string skill) => skill == "joker" || skill == "reroll";   // 누르면 바로 쓰는 스킬 (장전 없음)
        // 스킬이 이번 턴에 켜져 있나 (장전 중 미리보기 포함). design/characters-uniques.md 2-1
        public static bool SkillLive(State S, string k) => S.skillOn == k || S.freeze && Ch(S).skill == k;
        public static bool PerfectParry = true;   // 퍼펙트 패링 (사용자 2026-12-21): 이번 적 턴 공격 합 == 방어 → 피해 0, 공격한 앞 적마다 자기 공격만큼 되맞는다
        public const bool PerfectPipSum = true;   // 눈 합 퍼펙트: 주사위 눈의 순수 합 == 남은 체력이어도 퍼펙트 (사용자 2026-12-20)
        public static bool PerfectSplash = true;   // 퍼펙트 파편 on/off (옛 유물 테스트는 끄고 측정)
        public static bool UniqueOn = true;   // 측정·옛 테스트용: false면 사냥꾼의 표식 말고는 고유 유물 없이 시작 (웹판 패리티)
        public static int HealAmt(State S) => Ch(S).id == "monk" ? MonkHeal : JsRound(S.max * HealPct);   // 수도사 회복 고정 MonkHeal (7, 2026-12-25)
        public static CharDef Ch(State S) => CHARS[S.ch];
        // 쇠조각 (§2)
        // ScrapKill, ScrapBoss, ScrapMin → balance/balance.json
        public static bool ShopFloor(int stage) => !ActEnd(stage) && !EliteFloor(stage);   // 쉼터는 매 층 뒤, 보스(막 끝)·엘리트 층 뒤만 빼고 (사용자 2026-12-22)
        public const string PerfectId = "perfect";   // Ev burst t (유물이 아님)   // 퍼펙트 처치 쇠조각 = 지금 콤보 (1, 2, 2, 2, …)
        public static int ScrapFloor(int stage) => JsRound(FloorScrap * (stage % 6 + 1));   // 막마다 4,7,11,14,18,21 (예전 5×층의 약 70%)
        // SettleRate → balance/balance.json
        public static int ScrapSettle(State S) { int e = JsRound((S.scrap + S.scrapSpent) * SettleRate); return S.ember > 0 ? JsRound(Math.Max(ScrapMin, e) * (1 + .1 * S.ember)) : Math.Max(ScrapMin, e); }   // 번 총량 기준 (상점에서 쓴 것도 정산에 든다)   // 불씨 단계당 +10%
        // 황금 고블린 (사용자 2026-12-19: 5% 이하, 2막부터, 한 턴만 산다, 때릴수록 많이 떨군다)
        // GoldChance, GoldHit → balance/balance.json
        public static int GoldBonus(int stage) => GoldBase + GoldPerAct * Act(stage);   // 처치 보너스 (2막 6, 3막 9)
        public static int GoldSteal(int stage) => GoldBase + GoldPerAct * Act(stage);   // 달아나며 훔치는 양 (가진 만큼까지)
        public const int EmberMax = 6;
        // FaceCost → balance/balance.json
        public const int MaxMarksPerDie = 2;

        public static readonly Dictionary<string, MonDef> MON = new Dictionary<string, MonDef>();
        static void M(MonDef d) => MON[d.id] = d;
        static Rules()
        {
            BalMon();   // 몬스터 표: balance/balance.json → Balance.g.cs
            BalPlace();   // 배치 규칙 표 (Core/Placement.cs)
        }

        // 층 구성 STAGES 는 balance/balance.json "stages" (Balance.g.cs)
        // 다음 행동이 특수 행동인가 (대기 동그라미 색): 0 없음 / 1 소환 / 2 회복 / 3 방해
        public static int SpecialNext(Mon m) { var T = MON[m.t]; if (T.alt) return m.mode == 1 ? 1 : 0; if (T.spells != null) return SpellNext(m); if (T.summon != null && T.summonLag == 0) return 1; if (m.heal > 0) return 2; if (T.hex || T.bind || T.lockDef || T.tome) return 3; if (T.gold) return 4; return 0; }
        public static int Act(int stage) => stage / 6;                                    // 0,1,2
        public static bool ActEnd(int stage) => stage % 6 == 5;
        public static bool ActDieBoon(int stage) => ActEnd(stage) && Act(stage) < 2;   // 막 이동 뼈 주사위 +1은 1·2막 끝에만 (사용자 2026-12-22)   // 3막 끝은 무한 탑으로 이어 오를 때만 지난다
        // 무한 탑 (사용자 2026-12-19 "뒤에 무한모드", 12-20 "계속 쏟아지고 웨이브마다 체력 강화"): 층 = 웨이브. 보스 아닌 모든 몬스터(기믹 포함)가 6열로 매 턴 증원,
        // 체력은 3막 마지막 층 기준 × EndlessHpX^웨이브. 6웨이브마다 보스(리치→대마법사→눈먼 왕 순환)
        // EndlessBoss, EndlessBudget, EndlessHpX → balance/balance.json
        static StageDef[] endless;   // MON이 정적 생성자에서 채워진 뒤에 만든다
        static StageDef[] Endless18()
        {
            var pool = MON.Values.Where(d => !d.boss && d.cost > 0).Select(d => d.id).ToArray();
            return Enumerable.Range(0, 6 * EndlessBoss.Length).Select(i => new StageDef { cols = 6, wide = 6, rows = 4, budget = EndlessBudget, start = 7, every = 1, pool = pool, boss = i % 6 == 5 ? EndlessBoss[i / 6] : null }).ToArray();
        }
        public static StageDef Stage(int s) => s < STAGES.Length ? STAGES[s] : (endless ??= Endless18())[(s - STAGES.Length) % (6 * EndlessBoss.Length)];
        public static int Wave(int s) => s - STAGES.Length + 1;   // 무한 19층 = 1웨이브
        public static bool Endless(int stage) => stage >= STAGES.Length;
        // 막 톱니 곡선: 1막은 예전 선형 그대로(패리티), 2·3막은 막 첫 층에서 낮아졌다가 완만히 오른다
        // Act1HpF → balance/balance.json
        public static bool Inflate = true;   // 측정용: false = 묶음 1217b 이전 곡선
        public static double HpK(int s) { if (Endless(s)) return HpK(STAGES.Length - 1) * Math.Pow(EndlessHpX, Math.Min(Wave(s), 60)); int a = s / 6, f = s % 6; return a == 0 ? 1 + Act1HpF * s : Inflate ? HpBase + HpPerAct * a + HpPerFloor * CurveF(s) + Act3Hp * (a / 2) : 1.2 + .4 * a + .12 * f; }   // 무한: 60웨이브에서 배율 멈춤 (체력 int 넘침 방지)
        public static double AtkK(int s) { int a = s / 6, f = s % 6; return a == 0 ? 1 + Act1AtkF * s : Inflate ? AtkBase + AtkPerAct * a + AtkPerFloor * CurveF(s) + (Act3Atk + Act3AtkF * f) * (a / 2) : 1.1 + .3 * a + .08 * f; }
        // 2막 일반층 곡선 위치 (사용자 2026-12-21 "2막 5층 밸런스가 1층부터"): 7~11층 = Act2Shift + 층×Act2Slope (보스층은 그대로). Act2Shift·Act2Slope → balance/balance.json
        static double CurveF(int s) { int a = s / 6, f = s % 6; return a == 1 && f < 5 ? Act2Shift + f * Act2Slope : f; }
        // Act3Hp, Act3Atk, Act3AtkF, BossHp23 → balance/balance.json
        // 3막 층별 배율 (사용자 2026-12-20 "1막보다 어렵게", 기댓값 계산기로 맞춤): 13~17층 일반 몬스터 체력·공격에 곱한다. 보스·18층·무한 모드는 1
        // Act3HpX, Act3AtkX → balance/balance.json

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
            "앞 몬스터가 쓰러지면 뒤 몬스터가 한 칸씩 떨어진다. 앞줄과 뒷줄 궁수만 행동 대기가 줄어든다.",
            "남은 몬스터는 증원 주기(3턴)마다 한 웨이브(열 수만큼)가 가장 빈 열 맨 뒤로 떨어진다. 판이 비면 바로.",
        };

        static RelicDef RD(string id, string name, uint color, int rar, string tag, string desc, Func<State, bool> cond = null, int act = 0) => new RelicDef { id = id, name = name, color = color, rar = rar, tag = tag, desc = desc, cond = cond, act = act };
        // 등급 0 일반 / 1 희귀 / 2 전설 (봇 실측 위력 기준, decisions.md 2026-12-17). tag = 빌드 끌림용 대표 태그 ("대응"·"성장"은 끌림 없음)
        public static readonly RelicDef[] RELICS =
        {
            // 2026-12-26 유물 풀 재편 (/mnt/project-files/relic-redesign/plan.md, Fable 설계): 170 → 140종, "×N"은 "배수 +(N−1)"로 표기 (족보 배수에 더한다)
            RD("echo", "메아리 종", 0x7fd1ff, 2, "광역", "턴마다 굴린 주사위 총합의 1/7을 모든 앞줄 적에게"),
            RD("mirror", "페어 확대경", 0xc9a7ff, 0, "모으기", "페어 칸 배수 +0.5"),
            RD("crown", "트리플 왕관", 0xffc94a, 1, "모으기", "트리플 칸 배수 +1"),
            RD("weight", "납 추", 0xb0b8c4, 1, "리롤", "다시 굴리기 턴당 +1회"),
            RD("fourth", "네 번째 주사위", 0xf6ecd6, 2, "주사위", "주사위 +1 (새기고 인챈트할 수 있다)"),
            RD("thorns", "가시 갑옷", 0x8fd16a, 0, "방어", "공격받을 때마다 그 적에게 4 피해"),
            RD("iron", "철 방패", 0x6cc4ff, 1, "방어", "방어칸에 주사위를 놓은 턴 방어 +3"),
            RD("fang", "흡혈 송곳니", 0xff6b6b, 0, "처치", "적을 처치할 때마다 체력 1 (층당 2)"),
            RD("six", "육면 인장", 0xffd76e, 1, "큰 눈", "공격에 쓴 6 주사위마다 +3 피해", S => S.faces.Max() >= 6),
            RD("glass", "모래시계", 0xe0c48c, 0, "템포", "층 시작 시 배치된 적의 행동 대기 +1턴"),
            RD("hammer", "거인의 망치", 0xd08b5b, 1, "흩기", "열에 혼자 놓인 공격 주사위는 배수 +1"),
            RD("grail", "생명의 성배", 0xff8fb1, 0, "방어", "최대 체력 +10, 즉시 10 회복"),
            RD("arrow", "관통 화살촉", 0x9ad0c2, 1, "대응", "적의 방어도 무시", S => PoolAhead(S, "skel", "runeknight", "ironclad", "warden")),
            RD("shadow", "따라쟁이 주사위", 0x8a7fb5, 2, "모으기", "주사위 +1. 가장 낮은 눈을 그대로 따라 한다"),
            RD("pouch", "하나 남겨 두기", 0xc8a26b, 2, "주사위", "트레이에 남긴 가장 큰 주사위가 다음 턴에 그 눈 그대로 하나 더 온다"),
            RD("brim", "가득 차면 하나 더", 0x7fe0d0, 2, "스킬", "스킬 충전이 1 이상이면 주사위 +1"),
            RD("joker", "만능 1", 0xff7fb0, 2, "낮은 눈", "눈 1은 족보 판정에서 아무 눈이 된다 (합은 1)"),
            RD("ladder", "꿰뚫는 스트레이트", 0x7fb2ff, 1, "모으기", "스트레이트 공격도 관통한다"),
            RD("fork", "쌍갈래 창", 0xe07a5f, 1, "광역", "투페어·풀하우스 피해의 절반이 양옆 앞줄에도", S => BaseDice(S) >= 4),
            RD("parry", "받아치기", 0x8fb8de, 0, "방어", "막아낸 피해만큼 그 적에게 되돌려 준다"),
            RD("spike", "가시 바닥", 0xb86f50, 0, "광역", "앞 타일로 내려온 적은 6 피해 (1은 남긴다)"),
            RD("allin", "올인", 0xf05a5a, 1, "모으기", "공격 주사위 3개 이상을 전부 한 칸에 놓으면 관통하고 배수 +0.5"),
            RD("ricochet", "튕겨 나간 한 발", 0xc0c8d8, 0, "흩기", "혼자 놓인 주사위로 처치하면 남은 피해가 옆 열로 튄다"),
            RD("buckler", "양손 방패", 0x9fb4c8, 0, "낮은 눈", "공격칸의 1·2 주사위는 그 눈만큼 방어도 준다", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("nearrune", "대충 맞는 열쇠", 0xa48bd6, 0, "대응", "룬은 눈 ±1도 맞는 것으로 친다", S => PoolAhead(S, "rune", "runeknight")),
            RD("sandbag", "모래주머니", 0xc9a46a, 1, "방어", "적 턴 뒤 남은 방어의 절반을 다음 턴으로 (최대 6)"),
            RD("breath", "아껴 둔 리롤 방패", 0x8ad6e6, 0, "리롤", "턴을 끝낼 때 남은 다시 굴리기마다 방어 +2"),
            RD("loot", "전리품 주머니", 0xe6b35a, 2, "처치", "한 턴에 2마리 이상 처치하면 다음 턴 주사위 +1"),
            RD("halfstep", "아주 작은 스트레이트", 0x9bc4a8, 0, "흩기", "주사위 2개만 놓은 칸의 연속한 두 눈은 배수 +0.5"),
            RD("stairs", "계단 지팡이", 0x7fa8e0, 1, "모으기", "스트레이트·롱 스트레이트 칸 배수 +0.5"),
            RD("twopair", "투페어 반지", 0xd4a5e8, 0, "모으기", "투페어 칸 배수 +0.5", S => BaseDice(S) >= 4),
            RD("feast", "가득 찬 식탁", 0xe8b46a, 1, "모으기", "풀하우스·포카드·파이브카드 칸 배수 +1.5", S => BaseDice(S) >= 5),
            RD("pairguard", "짝꿍 방패", 0x8fc0e8, 0, "방어", "족보가 선 공격칸마다 방어 +2"),
            RD("volley", "일제 사격", 0xc9d46a, 0, "흩기", "공격칸 3곳 이상에 나눠 놓으면 칸마다 +3"),
            RD("lonekey", "외톨이 열쇠", 0xb8a0e0, 0, "흩기", "혼자 놓인 주사위는 룬을 무시한다", S => PoolAhead(S, "rune", "runeknight")),
            RD("siege", "포위 진형", 0xa0b070, 1, "흩기", "공격칸 3곳 이상에 나눠 놓은 턴, 적 공격 하나당 받는 피해 −2"),
            RD("hone", "숫돌", 0xa8a8b8, 1, "흩기", "혼자 놓인 주사위로 처치할 때마다 혼자 놓인 주사위 +1 (런 동안, 최대 +3)"),
            RD("tiny", "꼬마 주사위", 0x9ee0c8, 2, "낮은 눈", "매 턴 1~3만 나오는 주사위 +1"),
            RD("bigdie", "큰 주사위", 0xf0a060, 2, "큰 눈", "매 턴 4~6만 나오는 주사위 +1, 다시 굴리기 −1"),
            RD("oath", "광전사의 맹세", 0xd04040, 2, "주사위", "주사위 +2. 방어칸 주사위가 0이 된다"),
            RD("flip", "뒤집개", 0xe0d070, 0, "리롤", "턴당 1회: 트레이 주사위 하나를 반대 면(7−눈)으로 (가운데 클릭·T)", S => S.faces.Max() >= 6),
            RD("blood", "피의 계약", 0xb02030, 0, "배수진", "리롤이 떨어지면 체력 2를 내고 한 번 더 (턴당 1회)"),
            RD("calm", "한 번에 간다", 0x90d0e0, 0, "리롤", "다시 굴리지 않은 턴, 모든 공격칸 배수 +0.5"),
            RD("smallfry", "작은 고추", 0xf05030, 0, "낮은 눈", "주사위 2개 이상, 눈 합 5 이하인 공격칸 배수 +1", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("lucky7", "행운의 7", 0x50d070, 0, "흩기", "눈 합이 정확히 7인 칸(주사위 2개 이상)은 배수 +1.5"),
            RD("ace", "1은 사실 4", 0xf0e0a0, 1, "낮은 눈", "공격에 쓴 1은 합에서 4로 친다 (족보는 1)", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("wild6", "만능 6", 0xffd040, 2, "큰 눈", "6은 족보 판정에서 아무 눈이 된다 (합은 6)"),
            RD("chains", "풀린 사슬", 0x8090a0, 0, "대응", "저주받은 주사위는 6이 되고, 잠긴 주사위·방어칸도 쓸 수 있다", S => PoolAhead(S, "hexer", "thief", "jailer")),
            RD("bash", "방패 밀치기", 0x7090c0, 1, "방어", "이번 턴 공격할 적 모두에게 방어칸 눈 합만큼 피해"),
            RD("ward", "수호 부적", 0xf0e080, 1, "방어", "층마다 처음 받는 공격에서 피해 8을 막는다"),
            RD("overkill", "남은 힘 넘기기", 0xe08040, 0, "처치", "처치하고 남은 피해의 절반이 같은 열 뒤 적에게", S => !Ch(S).pierce),
            RD("axe", "처형인의 도끼", 0x903030, 1, "처치", "체력이 1/3 이하인 적에게 주사위 피해 2배"),
            RD("shard", "룬 파편", 0xa080f0, 1, "광역", "룬을 깨면 모든 앞줄 적에게 룬 숫자의 2배 피해", S => PoolAhead(S, "rune", "runeknight")),
            RD("twinbolt", "쌍둥이 번개", 0x70c0ff, 1, "광역", "서로 다른 두 공격칸에 족보가 서면 모든 앞줄에 6", S => BaseDice(S) >= 4),
            RD("coil", "충전 코일", 0x60e0b0, 1, "스킬", "트리플 이상이 서면 스킬 충전 +1 (층당 1회)"),
            RD("horn", "사냥 나팔", 0xc0a060, 0, "스킬", "층마다 첫 스킬 충전은 처치 2번이면 된다", S => ChargeByKill(S)),
            RD("eye", "폭풍의 눈", 0x6080ff, 0, "스킬", "스킬을 쓸 때 모든 앞줄 적에게 6 피해"),
            RD("timethief", "시간 도둑", 0xc0b0e0, 0, "템포", "처치 뒤 내려온 적은 행동 대기 +1"),
            RD("prism", "무지개 프리즘", 0xf080f0, 2, "모으기", "눈이 모두 다른 칸(3개 이상)은 배수가 주사위 수가 된다 (스트레이트면 +1, 롱 스트레이트면 +3 더)"),
            RD("resonance", "족보 합창", 0x90f0d0, 1, "모으기", "족보가 선 공격칸이 2곳 이상이면 그 칸들 배수 +0.5", S => BaseDice(S) >= 4),
            RD("phoenix", "불사조 깃털", 0xff7040, 2, "방어", "런에 한 번, 쓰러지면 체력 절반으로 일어난다"),
            RD("bigpair", "큰 짝", 0x81a4ea, 0, "큰 눈", "5·5나 6·6 페어 칸 배수 +0.5", S => S.faces.Max() >= 5),
            RD("lowpair", "작은 짝", 0xea819a, 0, "낮은 눈", "1·1이나 2·2 페어 칸 배수 +1", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("snakeeyes", "1 두 개는 6 두 개", 0x81eac6, 1, "낮은 눈", "1이 2개 이상인 칸은 1을 6으로 셈한다 (족보는 그대로)", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("stepwall", "계단식 방벽", 0xea81c2, 0, "모으기", "스트레이트가 선 공격칸마다 방어 +3"),
            RD("longjump", "멀리뛰기", 0xbcea81, 2, "모으기", "롱 스트레이트 칸 피해가 양옆 열 앞 적에게도 같은 만큼", S => BaseDice(S) >= 4),
            RD("fivefinger", "다섯 개 탑", 0x81eacf, 1, "모으기", "주사위 5개를 놓은 칸은 배수 +1", S => BaseDice(S) >= 5),
            RD("quadwall", "네 겹 방패", 0x81b3ea, 1, "모으기", "포카드 이상이 서면 그 칸 눈 합만큼 방어", S => BaseDice(S) >= 4),
            RD("fivebell", "네 쌍둥이 종", 0xe3ea81, 2, "모으기", "포카드 이상이 서면 모든 앞줄 적에게 그 칸 피해의 절반", S => BaseDice(S) >= 4),
            RD("tripleroll", "삼세판", 0xea81b9, 0, "모으기", "트리플 이상이 서면 다음 턴 리롤 +1"),
            RD("spreadguard", "산개 방어", 0x81eac9, 0, "흩기", "주사위를 놓은 공격칸 1곳마다 방어 +1"),
            RD("heavysix", "육중한 방패", 0x8481ea, 0, "큰 눈", "방어칸의 6은 9로 친다", S => S.faces.Max() >= 6),
            RD("tempered", "단련된 갑옷", 0xeab781, 1, "방어", "공격받을 때마다 이번 층 동안 매 턴 방어 +1 (최대 +2)"),
            RD("ironwill", "강철 의지", 0x81ea9c, 1, "방어", "한 번에 받는 피해는 최대 8"),
            RD("tumble", "구르기", 0x9981ea, 1, "방어", "적 공격 6번째마다 피한다"),
            RD("bunker", "벙커", 0xbeea81, 1, "방어", "방어칸에 주사위 3개 이상이면 이번 적 턴 받는 피해 절반"),
            RD("vampstaff", "흡혈 지팡이", 0xea8c81, 1, "처치", "주사위로 처치하고 남은 피해만큼 체력 회복 (턴당 2, 층당 3)"),
            RD("finisher", "마무리 일격", 0xea81bc, 1, "처치", "주사위 공격을 맞고 체력이 4 이하로 남은 적은 쓰러진다 (보스 제외)"),
            RD("rerollbank", "3킬에 리롤 하나", 0x9eea81, 0, "처치", "층에서 처치 3번마다 다음 턴 리롤 +1"),
            RD("exact", "딱 맞게", 0xc0ea81, 0, "처치", "퍼펙트 처치마다 체력 1 (층당 2)"),
            RD("quake", "지진", 0xea81b3, 2, "광역", "트리플 이상이 서면 모든 앞줄 적에게 그 칸 눈 합의 절반"),
            RD("firecracker", "폭죽", 0xc1ea81, 1, "광역", "처치할 때마다 양옆 열 앞 적에게 3 (턴당 3번)"),
            RD("meteor", "운석", 0x81c4ea, 2, "큰 눈", "공격칸에 6이 2개 이상이면 6 하나당 모든 앞줄 적에게 5", S => S.faces.Max() >= 6),
            RD("shock", "감전", 0xe681ea, 1, "광역", "범위 피해를 맞은 적은 이번 적 턴 공격 −2"),
            RD("allshake", "탈탈 털기", 0x8eea81, 0, "리롤", "리롤을 모두 쓴 턴 모든 공격칸 +4"),
            RD("rollsave", "리롤 저금", 0xbb81ea, 1, "리롤", "쓰지 않은 리롤은 다음 턴으로 넘어간다 (최대 +2)"),
            RD("rerollguard", "흔들수록 단단", 0x81c0ea, 1, "리롤", "이번 턴 리롤했으면 방어 +1"),
            RD("gambit", "굴릴수록 세진다", 0x81d6ea, 1, "리롤", "이번 턴 리롤 1번마다 모든 공격칸 배수 +0.1 (최대 +0.5)"),
            RD("triangle", "3은 사실 6", 0xda81ea, 1, "낮은 눈", "공격에 쓴 3은 6으로 셈한다 (족보는 그대로)", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("lowroad", "밑바닥 인생", 0x81eacd, 0, "낮은 눈", "눈이 모두 3 이하인 공격칸(2개 이상) 배수 +0.5", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("highroad", "상류 사회", 0xea81bd, 0, "큰 눈", "눈이 모두 5 이상인 공격칸 배수 +0.3", S => S.faces.Max() >= 5),
            RD("perfect10", "딱 10", 0xea8181, 0, "흩기", "눈 합이 정확히 10인 칸은 배수 +1"),
            RD("quickcharge", "급속 충전", 0xc5ea81, 1, "스킬", "층 시작 시 스킬 충전 +1"),
            RD("spellward", "주문 방벽", 0xea81c1, 0, "스킬", "스킬을 쓴 턴 방어 +8"),
            RD("meditate", "명상", 0x8881ea, 0, "스킬", "스킬을 쓸 때 체력 2 (층당 1회)"),
            RD("overcharge", "과충전", 0xe1ea81, 1, "스킬", "스킬 충전이 1 이상인 동안 모든 공격칸 배수 +0.3"),
            RD("spellecho", "주문 뒤끝", 0x81ea97, 1, "스킬", "스킬을 쓴 턴 모든 공격칸 배수 +0.5"),
            RD("refund", "환불 정책", 0xea81d1, 1, "스킬", "스킬을 쓴 턴에 2마리 이상 처치하면 충전 +1 (층당 2회)"),
            RD("stall", "시간 끌기", 0xea81a8, 1, "템포", "공격을 전부 막아낸 적 턴 뒤 모든 앞줄 적 대기 +1 (층당 1회)"),
            RD("alarm", "맞기 전에 때리기", 0x81eaa6, 0, "템포", "곧 공격할 적(대기 1)의 열 공격칸 배수 +0.5"),
            RD("firstcontact", "초면에 실례", 0xead581, 1, "템포", "주사위에 처음 맞은 적은 대기 +1 (보스 제외)"),
            RD("blitz", "선제공격", 0xea81aa, 0, "템포", "층 첫 턴 모든 공격칸 배수 +0.5"),
            RD("fame", "보스 사냥 훈장", 0xea8193, 2, "처치", "보스를 쓰러뜨릴 때마다 모든 공격칸 배수 +0.25 (최대 +0.75)"),
            RD("scars", "흉터", 0xeae181, 1, "배수진", "체력을 잃은 적 턴마다 이번 층 모든 공격칸 +1 (최대 +5)"),
            RD("lightsout", "빛 끄기", 0xeae781, 0, "대응", "빗나가거나 보호막에 막힌 공격도 피해의 절반은 들어간다", S => PoolAhead(S, "paladin", "shade", "wraith", "blindking")),
            RD("sparedie", "예비 주사위", 0xea8186, 2, "배수진", "체력이 절반 이하인 턴 주사위 +1"),
            RD("finaldie", "출발 주사위", 0xeac481, 2, "주사위", "층 첫 턴 주사위 +1"),
            RD("jackpot", "잭팟", 0x97ea81, 1, "큰 눈", "눈이 모두 6인 공격칸(2개 이상) 배수 +1", S => S.faces.Max() >= 6),
            RD("dazzle", "어지럼 폭탄", 0xc081ea, 1, "템포", "적의 대기가 늘어날 때마다 그 적에게 4"),
            RD("stormcloud", "먹구름", 0xeace81, 1, "광역", "범위 피해는 맞는 적마다 +3"),
            RD("secondwind", "아직 안 죽었다", 0xbe81ea, 1, "배수진", "층마다 체력이 처음 1/3 아래로 떨어지면 체력 8"),
            RD("plague", "돌림병", 0x8fd16a, 1, "인챈트", "중독된 적이 쓰러지면 양옆 열 앞 적에게 독이 옮는다 (3턴)", S => EnchOwned(S, "poison") >= 1 || Has(S, "venom")),
            RD("toxicblade", "독 오른 칼끝", 0x8fd16a, 1, "인챈트", "중독된 적을 때리는 공격칸 배수 +0.5", S => EnchOwned(S, "poison") >= 1 || Has(S, "venom")),
            RD("kindling", "불쏘시개", 0xff7a3a, 1, "인챈트", "화염 주사위 2개 족보도 그 칸 배수 +0.5 (원래 3개부터)", S => EnchOwned(S, "fire") >= 1),
            RD("ashes", "잿더미", 0xff7a3a, 1, "인챈트", "화상 입은 적이 쓰러지면 모든 앞줄 적에게 4", S => EnchOwned(S, "fire") >= 1),
            RD("slapstick", "제 발에 걸려", 0xc58cf0, 1, "인챈트", "혼란 인챈트로 기절한 적은 자기 공격력의 절반만큼 피해를 입는다", S => EnchOwned(S, "confuse") >= 1),
            RD("dizzy", "빙글빙글", 0xc58cf0, 0, "인챈트", "혼란 인챈트로 기절한 적은 대기 +1 (보스 제외)", S => EnchOwned(S, "confuse") >= 1),
            RD("eclipse", "개기일식", 0x9a86d6, 1, "인챈트", "어둠 인챈트가 깎는 피해가 30%에서 60%로", S => EnchOwned(S, "dark") >= 1),
            RD("dusk", "땅거미", 0x9a86d6, 0, "인챈트", "어둠 주사위 2개 족보로도 어둠이 걸린다 (원래 3개)", S => EnchOwned(S, "dark") >= 1),
            RD("leyden", "번개 담은 병", 0x7fd8ff, 1, "인챈트", "번개 인챈트로 튀는 피해 2배", S => EnchOwned(S, "bolt") >= 1),
            RD("groundwire", "피뢰침", 0x7fd8ff, 0, "인챈트", "번개 인챈트가 튀어 맞는 적마다 +3", S => EnchOwned(S, "bolt") >= 1),
            RD("rivet", "대갈못", 0xb4c4dc, 0, "인챈트", "강철 주사위는 방어칸에서 눈 +2", S => EnchOwned(S, "steel") >= 1),
            RD("drill", "송곳", 0xe8496a, 1, "인챈트", "관통 인챈트 공격은 열 끝까지 꿰뚫는다", S => EnchOwned(S, "pierce") >= 1),
            RD("skewer", "꼬치 꿰기", 0xe8496a, 0, "인챈트", "관통해 뒤 적에게 넘어간 피해 +3", S => EnchOwned(S, "pierce") >= 1 || Ch(S).pierce || Has(S, "ladder") || Has(S, "allin")),
            RD("catalyst", "촉매", 0xffd36a, 2, "인챈트", "인챈트 발동에 필요한 주사위가 1개 줄어든다", S => S.ench != null && S.ench.Any(e => e != null)),
            RD("rawstone", "깎지 않은 원석", 0xc8c8c8, 0, "낮은 눈", "3눈까지만 열린 주사위는 공격칸에서 눈 +1", S => S.faces.Count(f => f <= 3) >= 2 || Has(S, "tiny")),
            RD("lowguard", "낮은 자세", 0xc8c8c8, 0, "낮은 눈", "3눈까지만 열린 주사위는 방어칸에서 눈 +2", S => S.faces.Count(f => f <= 3) >= 2 || Has(S, "tiny")),
            RD("smallgiant", "작은 거인", 0xc8c8c8, 2, "낮은 눈", "눈이 모두 3 이하인 트리플 이상 칸 배수 +2", S => S.faces.Min() <= 4 || Has(S, "tiny")),
            RD("encore", "앙코르", 0xff6b6b, 0, "처치", "퍼펙트 처치를 한 다음 턴 다시 굴리기 +1"),
            RD("shrapnel", "파편 폭탄", 0xff6b6b, 1, "처치", "퍼펙트 파편이 절반이 아니라 전부 튄다"),
            RD("plumbline", "칼같이 막기", 0x8fd16a, 1, "방어", "퍼펙트 패링에 성공하면 스킬 충전 +1 (층당 1회)"),
            RD("lastditch", "배수진", 0xc8c8c8, 1, "배수진", "체력이 절반 이하인 턴 모든 공격칸 배수 +0.5"),
            RD("glasscannon", "유리 대포", 0xc8c8c8, 2, "배수진", "최대 체력 −15. 모든 공격칸 배수 +0.5"),
            RD("adrenaline", "아드레날린", 0xc8c8c8, 0, "배수진", "체력을 잃은 다음 턴 다시 굴리기 +1"),
            RD("thinice", "살얼음판", 0xc8c8c8, 0, "배수진", "체력이 절반 이하면 매 턴 방어 +3"),
            RD("junkhand", "꽝 패", 0xd08b5b, 1, "흩기", "공격칸 어디에도 족보가 없으면 칸마다 배수 +0.5"),
            RD("needle", "바늘 끝", 0xd08b5b, 1, "흩기", "혼자 놓인 주사위는 방어도를 무시한다", S => PoolAhead(S, "skel", "runeknight", "ironclad", "warden")),
            RD("aftershock", "여진", 0x7fd1ff, 0, "광역", "범위 피해로 적을 처치한 턴, 모든 앞줄 적에게 3", S => Ch(S).storm || S.relics.Any(id => Relic(id).tag == "광역")),
            RD("ambush", "기습", 0xe0c48c, 0, "템포", "층 첫 턴 다시 굴리기 +2"),
            // 대가 유물 16종 (/mnt/project-files/relic-handicap/plan.md, 2026-12-26): 이득 한 문장 + 대가 한 문장. 보통 제안에는 안 나오고 상자·상점의 대가 칸으로만 나온다 (Offer cost)
            RD("pact", "봉인된 계약", 0xc8323c, 1, "대가", "인챈트 없는 주사위 2개에 같은 무작위 인챈트를 건다. 1번 주사위는 더 이상 다시 굴릴 수 없다", S => Enumerable.Range(1, Math.Max(0, OwnedDice(S) - 1)).Count(i => EnchOf(S, i) == null) >= 2),
            RD("stubborn", "고집 센 주사위", 0xc8323c, 2, "대가", "주사위 +1. 이 주사위는 다시 굴릴 수 없다"),
            RD("fleshdie", "살점 주사위", 0xc8323c, 2, "대가", "주사위 +1 (새기고 인챈트할 수 있다). 최대 체력 −20", S => S.max >= 40),
            RD("vowsilence", "침묵의 서약", 0xc8323c, 2, "대가", "주사위 +1 (새기고 인챈트할 수 있다). 더 이상 스킬을 쓸 수 없다", S => !Has(S, "backlash") && !Has(S, "brim")),
            RD("oneshot", "단판 승부", 0xc8323c, 2, "대가", "모든 공격칸 배수 +1.5. 더 이상 다시 굴릴 수 없다", S => Ch(S).skill != "reroll" && !Has(S, "lateegg") && !Has(S, "onehand"), 1),
            RD("hungryblade", "굶주린 검", 0xc8323c, 1, "대가", "모든 공격칸 배수 +0.5. 층을 시작할 때마다 체력 3을 잃는다 (1 밑으로는 안 내려간다)"),
            RD("heavyblow", "무거운 일격", 0xc8323c, 1, "대가", "모든 공격칸 배수 +0.5. 모든 적의 방어도 +2"),
            RD("meltcrown", "녹는 왕관", 0xc8323c, 1, "대가", "모든 공격칸 배수 +1. 층을 깰 때마다 0.1씩 줄어든다"),
            RD("highbrow", "높은 안목", 0xc8323c, 0, "대가", "트리플 이상 칸 배수 +1.5. 페어는 족보 배수를 받지 못한다", S => BaseDice(S) >= 4),
            RD("duel", "단판 결투", 0xc8323c, 1, "대가", "일반 적의 체력 −25%. 일반 적의 공격력 +25%"),
            RD("onehand", "한 손 방패", 0xc8323c, 0, "대가", "다시 굴리기 턴당 +2회. 방어칸은 가장 큰 주사위 하나만 방어가 된다", S => !Has(S, "oath") && !Has(S, "oneshot") && EnchOwned(S, "steel") == 0),
            RD("lateegg", "용의 알", 0xc8323c, 1, "대가", "다음 보스를 쓰러뜨리면 다시 굴리기 턴당 +2회. 그 전까지는 다시 굴리기 −1회", S => Act(S.stage) < STAGES.Length / 6 - 1 && !Has(S, "oneshot")),
            RD("backlash", "마력 반동", 0xc8323c, 0, "대가", "스킬 최대 충전 +1. 스킬을 쓴 다음 턴에는 다시 굴리기 −1회", S => !Has(S, "vowsilence") && Ch(S).charges + S.chargeUp < ChargeMax),
            RD("declare", "선전포고", 0xc8323c, 1, "대가", "층 첫 턴 주사위 +2. 층 시작 시 배치된 적의 행동 대기 −1 (최소 1)"),
            RD("lastcarve", "마지막 끌질", 0xc8323c, 1, "대가", "얻을 때 모든 주사위에 눈 2개를 새긴다 (최대 6). 더 이상 대장장이에게 눈을 새길 수 없다", S => S.faces.Take(OwnedDice(S)).Any(f => f <= 4)),
            RD("stoneheart", "돌 심장", 0xc8323c, 0, "대가", "최대 체력 +20, 즉시 20 회복. 전투 중에는 더 이상 체력을 회복할 수 없다", S => Ch(S).skill != "heal" && !Has(S, "beads")),
        };
        // 캐릭터 고유 유물 (제안 목록에는 안 나온다)
        public static readonly RelicDef[] UNIQUE =
        {
            RD("kshield", "기사의 방패", 0xe8c26a, 3, "방어", "매 턴 방어 3. 적 공격을 전부 막아낸 다음 턴, 피해가 가장 높은 공격칸 하나 ×1.5. 그 턴엔 족보가 선 공격칸이 바로 뒤 적까지 관통"),
            RD("stash", "판돈 주머니", 0xffc94a, 3, "리롤", "턴을 끝낼 때 트레이에 남긴 주사위는 그 눈 그대로 다음 턴에 고정된 채 돌아온다"),
            RD("hmark", "사냥꾼의 표식", 0x6fdc8c, 3, "흩기", "공격칸에 혼자 놓인 주사위는 기본 합 +3. 혼자 놓인 주사위로 처치하면 다음 턴 리롤 +1"),
            RD("stormrod", "뇌운의 홀", 0x6cc4ff, 3, "광역", "범위 피해는 맞는 적마다 +2. 스킬을 쓰지 않은 턴에 범위 피해로 처치하면 스킬 충전 +1 (층당 2회)"),
            RD("phantom", "환영 거울", 0xc9a7ff, 3, "템포", "혼란에 빠진 적은 자기 공격력만큼 피해를 입고, 다른 앞줄 적은 대기 +1. 모래시계·시간 도둑으로 대기가 늘면 그 적에게 4 피해"),   // 쓰는 캐릭터 없음 (환술사 → 도적, 2026-12-24)
            RD("venom", "독 바른 단검", 0x8fd16a, 3, "독", "공격칸 주사위로 때린 적은 독: 3턴 동안 적 턴이 시작할 때마다 2 피해 (방어도 무시, 다시 맞으면 3턴으로)"),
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
        public static bool Has(State S, string id) => S.relics.Contains(id) && (S.mute == null || S.mute != id);   // 침묵 (Core/Late.cs)
        // 유물 50종 공용 (design/relics-50.md 2절)
        public const int DiceCap = 99;   // 한 턴 주사위 상한 없음 (사용자 2026-12-18). 채우는 순서: 기본 → 유물 주사위 → 임시 → 쌈지 → 그림자
        // 늘 가지고 시작하는 주사위 수 (제안 조건용: 쌍갈래·겹쌍·식탁·쌍둥이 번개, 상한이면 주사위 유물 제외)
        public static int BaseDice(State S) => Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "shadow") ? 1 : 0) + Boons(S, "boon_die") + (Has(S, "tiny") ? 1 : 0) + (Has(S, "bigdie") ? 1 : 0) + (Has(S, "oath") ? 2 : 0) + (Has(S, "stubborn") ? 1 : 0) + CostDice(S);
        public static int DiceCount(State S) => Math.Min(DiceCap, BaseDice(S) + (Has(S, "brim") && S.charge >= MaxCharge ? 1 : 0) + S.loot + (S.tdie != null ? 1 : 0) + (S.keep > 0 ? 1 : 0) + FxDice(S));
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
            t.dice = s.dice.Select(d => new Die { u = d.u, v = d.v, at = d.at, locked = d.locked, curse = d.curse, mark = d.mark, bonus = d.bonus, shadow = d.shadow, kind = d.kind, bound = d.bound, pin = d.pin, perm = d.perm, kept = d.kept, rusty = d.rusty, ench = d.ench }).ToList(); t.ench = s.ench?.ToArray(); t.enchOffer = s.enchOffer?.ToArray();
            t.hold = s.hold?.ToArray(); t.taunt = s.taunt?.ToArray(); t.chase = s.chase?.ToArray(); t.chaseNow = s.chaseNow?.ToArray(); t.hydraQ = null; t.splashQ = null; t.fxQ = null; t.rv = new Dictionary<string, int>(s.rv ?? new Dictionary<string, int>()); t.stash = s.stash?.ToList();
            t.cols = s.cols.Select(c => c.Select(m => new Mon { t = m.t, hp = m.hp, max = m.max, atk = m.atk, every = m.every, cd = m.cd, armor = m.armor, heal = m.heal, rune = m.rune, ban = m.ban, sc = m.sc, mode = m.mode, grown = m.grown, hurt = m.hurt, rage = m.rage, kindled = m.kindled, met = m.met, psn = m.psn, burn = m.burn, stun = m.stun, dark = m.dark, darkAdd = m.darkAdd, noScrap = m.noScrap, shield = m.shield, gated = m.gated, g1 = m.g1, g2 = m.g2, dr = m.dr, gx = m.gx, pl = m.pl, dph = m.dph, dsp = m.dsp, dfoc = m.dfoc, daura = m.daura, dbase = m.dbase, dchan = m.dchan }).ToList()).ToList();
            return t;
        }

        // 방어 = 눈의 합이 된 뒤 막별 적 공격 배수 (주사위 1막 3 · 2막 4 · 3막 5 기준 기대값으로 맞춤, 사용자 2026-12-21). 무한은 3막 값
        // ActAtkX → balance/balance.json
        public static Mon Mk(string t, int s, State S)
        {
            var m = MON[t]; double k = !m.boss && !m.elite ? NormHpK(s) : BigHpK(m, s); int hp = Act1Hp(m, s) > 0 ? Act1Hp(m, s) : m.jinx != null ? m.hp + 2 * Act(s) : m.hp2 > 0 && Act(s) >= 1 && !m.boss && !m.elite ? JsRound(m.hp2 * k / HpK(6)) : JsRound(m.hp * k);   // 흑마법 계열은 막마다 +2만   // ActHpX·BossHpX: 막별 체력 배율 (3막 이후 재밸런스 2026-12-22, BossHpX[1] = 2막 기준 1)
            var o = new Mon { t = t, hp = hp, max = hp, atk = m.jinx != null ? m.atk : m.atkL > 0 && (m.boss || m.elite) && Act(s) >= 2 && s < STAGES.Length ? m.atkL : m.atk2 > 0 && Act(s) >= 1 && !m.boss && !m.elite ? AtkFix(m.atk2, s) : Math.Max(m.atk >= 1 ? 1 : 0, JsRound(m.atk * (!m.boss && !m.elite ? NormAtkK(s) : BigAtkK(m, s)))), ban = m.ban ? (S != null ? RuneRoll(S) : 3) : 0, every = LateEvery(m, s), cd = m.every, armor = m.gold ? m.armor : Math.Max(m.armor, ActArmor[Math.Min(Act(s), ActArmor.Length - 1)]), heal = m.heal > 0 ? JsRound(m.heal * k / HealDiv(m, s)) : 0, rune = m.rune ? (S != null ? RuneRoll(S) : 3) : 0, shield = m.divine, sc = m.summonLag > 0 ? m.every + m.summonLag : 0 }; FxMk(S, o); return o;
        }

        // faces: 주사위별 해금 면 (null = 모두 1~6, 웹판과 같은 수열). 고유 유물은 시작 시 장착
        // lo = 출정 구성 (null = 6/6/6, 각인 없음, 견습 기사 → 웹판과 같은 시드 결과). 고유 유물은 시작 시 장착
        public static State NewGame(int seed, Loadout lo = null)
        {
            lo = lo ?? new Loadout(); var c = CHARS[lo.ch]; var S = new State { seed = seed, oseed = seed * 31 + 7, gseed = seed * 131 + 17, vseed = seed * 977 + 53, ch = lo.ch, hp = c.hp, max = c.hp };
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
        // 녹 덩어리: 보통 주사위가 녹슨 면을 보일 때. 눈을 바꾼 뒤마다 다시 정한다
        public static void Rerust(State S, int i, Die d) => d.rusty = d.kind == null && !d.curse && !d.kept && !d.shadow && d.v >= 1 && Rusted(S, i, d.v - 1);
        public static int Val(Die d) => d.rusty ? 0 : d.v;
        public static int FacesOf(State S, int i) => i < S.faces.Length && i < OwnedDice(S) ? S.faces[i] : S.faces.Max(); // 영구 주사위는 제 눈, 그 턴만의 주사위(가득·전리품·예비·임시·조커)는 가장 많이 해금된 눈
        // 영구 일반 주사위 수 = 대장장이가 새기는 주사위 (네 번째·뼈·맹세 포함, 꼬마·큰·따라쟁이는 제외). StartTurn에서 이 순서로 앞 번호를 받는다
        public static int OwnedDice(State S) => Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + Boons(S, "boon_die") + (Has(S, "oath") ? 2 : 0) + CostDice(S);
        // 새로 얻은 주사위 칸을 faceStart(런 = 3)로 채운다. 유물을 내놓아도 줄이지 않는다 (다시 얻으면 새긴 눈 그대로)
        public static void SyncFaces(State S) { int o = S.faces.Length, n = OwnedDice(S); if (o >= n) return; Array.Resize(ref S.faces, n); for (int i = o; i < n; i++) S.faces[i] = Math.Min(6, S.faceStart + (Has(S, "lastcarve") ? 2 : 0)); }   // 마지막 끌질: 새 주사위도 +2
        public static Mark MarkOf(State S, int i, int face) => i < S.marks.Length && S.marks[i] != null ? S.marks[i][face] : null;
        // 해금된 면 중 균등. 6면이면 D6과 같은 난수 소비 → 웹판 패리티 유지
        public static void RollDie(State S, int i, Die d, double g = .5) { d.u = Rnd(S); SetFace(S, i, d, g); }   // g: 던지기 게이지 (.5 = 중립, 봇·자동 굴림)
        static void SetFace(State S, int i, Die d, double g) { if (d.kind == "low" || d.kind == "high") { d.v = 1 + PickFace(S, i, d, 3, g) + (d.kind == "high" ? 3 : 0); d.mark = null; d.rusty = false; return; } int face = PickFace(S, i, d, FacesOf(S, i), g); d.v = face + 1; d.mark = MarkOf(S, i, face); Rerust(S, i, d); if (d.rusty) d.mark = null; }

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
        public static int MaxRerolls(State S) => Has(S, "oneshot") ? 0 : Math.Max(0, Ch(S).rerolls + (Has(S, "weight") ? 1 : 0) + Boons(S, "boon_hand") - (Has(S, "bigdie") ? 1 : 0) + (Has(S, "onehand") ? 2 : 0) + (Has(S, "lateegg") ? (RV(S, "lateegg") > 0 ? 2 : -1) : 0));   // 단판 승부 0 · 한 손 방패 +1 · 용의 알 −1/+2

        public static bool Dark(string t) => MON[t].jinx != null;
        public static bool Jinx(State S, string j) => S.cols.Any(c => c.Any(m => MON[m.t].jinx == j || MON[m.t].tome && m.mode == (j == "seal" ? 0 : 1) || SpellAura(m, j)));
        public static bool DarkOn = true;   // 패리티 테스트가 끈다 (웹판에는 없음)
        // 층당 흑마법 몹 수: 3층부터 1, 5층부터 2
        public static int DarkCount(int stage) => INJECT.Where(d => d.mobs != null && d.mobs.Any(Dark)).Sum(d => InjectCount(d, stage));   // 표 place.inject (기본: 막마다 3·4층 1마리, 5층 2마리, 보스층 없음)

        public static bool CanPlace(State S, int c, string t, bool init, bool late = true)
        {
            var col = S.cols[c]; var d = MON[t];
            if (col.Count >= S.rows || c == S.bossCol) return false;
            if (init && ((d.back && col.Count == 0) || d.reinfOnly)) return false;
            return PlaceOk(S, c, t, late);   // 표 규칙 (Core/Placement.cs, balance.json place): 흑마법 홀로·하나만, 오크 열당 1, 폭탄 겹치지 않기 …
        }

        public static int SlotFor(State S, string t, bool init, bool late = true, HashSet<int> wave = null)
        {
            var ok = Enumerable.Range(0, S.cols.Count).Where(c => CanPlace(S, c, t, init, late)).ToList();
            if (ok.Count == 0) return -1;
            if (init && S.formMask != null) { var free = ok.Where(c => !S.formMask[c] && S.cols[c].Count == 0).ToList(); if (free.Count == 0) free = ok.Where(c => !S.formMask[c]).ToList(); if (free.Count > 0) ok = free; }   /* 기믹 배치가 선 열에는 처음 판의 다른 몹이 끼어들지 않는다 (Core/Placement.cs) */
            var G = Stage(S.stage);
            if (G.wide > 0 && !Place(t).alone)   // 성긴 판: 찬 열 수가 wide에 닿았거나 뒷줄형이면 이미 선 열 안으로
            {
                int filled = S.cols.Count(x => x.Count > 0); var nar = filled >= G.wide || MON[t].back && filled > 0 ? ok.Where(c => S.cols[c].Count > 0).ToList() : ok;
                if (nar.Count > 0) ok = nar;
            }
            if (wave != null)   /* 증원 웨이브 (팀원 요청, 김다민 2026-12-26 승인): 이번 웨이브에 아직 안 받은 열 → 가장 덜 찬 열 먼저, 선호 열은 그 안에서만 */
            {
                var fresh = ok.Where(c => !wave.Contains(c)).ToList(); if (fresh.Count > 0) ok = fresh;
                int lo = ok.Min(c => S.cols[c].Count); ok = LanePref(S, t, ok.Where(c => S.cols[c].Count == lo).ToList());
                return PickR(S, ok);
            }
            ok = LanePref(S, t, ok);   // 표의 선호 열 (가장자리·가운데·같은 종류 옆/떨어져)
            int m = ok.Min(c => S.cols[c].Count);
            return PickR(S, ok.Where(c => S.cols[c].Count == m).ToList());
        }

        public static void StartStage(State S)
        {
            LiveMark(S);   // 밸런스 랩: 층 시작 직전 상태를 남겨 "이 층 다시"에 쓴다 (Core/Live.cs)
            var G = Stage(S.stage); var BS = BossOf(S, S.stage); S.pfloor = 0; S.pchain = 0; S.rows = G.rows; S.cols = new List<List<Mon>>(); for (int i = 0; i < G.cols; i++) S.cols.Add(new List<Mon>());
            S.bossCol = -1; S.reinf = new List<string>(); S.hold = new bool[G.cols];
            if (BS != null) { S.bossCol = G.cols >> 1; S.cols[S.bossCol].Add(Mk(BS, S.stage, S)); if (MON[BS].twin && MON[BS].boss && S.bossCol > 0) { var tw = Mk(BS, S.stage, S); tw.noScrap = true; S.cols[S.bossCol - 1].Add(tw); } }   /* 쌍둥이 보스: 옆 열에 한 몸 더 (보상은 한 번만) */   /* 바리에이션: 런마다 후보 중 하나 (Core/Variants.cs) */
            int b = G.budget, placed = PlaceForm(S, G, ref b);   /* 기믹 배치 (Core/Placement.cs, 표 stages.forms): 먼저 세우고 값은 예산에서 뺀다 */
            int start = S.form == null ? G.start : placed + S.cols.Where((c, i) => i != S.bossCol && c.Count == 0).Count();   /* 기믹 배치 층: 처음 판 = 배치 + 빈 열마다 하나 */
            if (BS != null && MON[BS].royal) { b = 0; Rally(S, null); }   // 눈먼 왕: 일반 몹 대신 근위대 5명, 증원은 왕이 직접 부른다
            for (; ; )
            {
                bool front = placed < start && (G.wide > 0 ? S.cols.Count(c => c.Count > 0) < G.wide : S.cols.Where((c, i) => i != S.bossCol && c.Count == 0).Any());
                bool Used(string t) => G.once != null && G.once.Contains(t) && (S.reinf.Contains(t) || S.cols.Any(col => col.Any(m => m.t == t)));
                var opts = G.pool.Where(t => MON[t].cost <= b && !Used(t) && !(front && (MON[t].back || MON[t].reinfOnly)) && !(front && !Enumerable.Range(0, S.cols.Count).Any(c => CanPlace(S, c, t, true)))).ToList();   /* 빈 열이 남았을 땐 지금 설 자리가 있는 몹만 (사제 판 2마리 상한에 막힌 사제가 증원 줄로 예산을 다 써 열이 비던 것, 저주술사·사제 앞줄 허용 랩 팀 수정 2026-12-27) */
                if (opts.Count == 0) opts = G.pool.Where(t => MON[t].cost <= b && !Used(t)).ToList();
                if (opts.Count == 0) break;
                string pick = PickR(S, opts); b -= MON[pick].cost;
                int c2 = placed < start ? SlotFor(S, pick, true) : -1;
                if (c2 < 0) S.reinf.Add(pick); else { S.cols[c2].Add(Mk(pick, S.stage, S)); placed++; if (Place(pick).pair) { int c3 = SlotFor(S, pick, true); if (c3 >= 0) { S.cols[c3].Add(Mk(pick, S.stage, S)); placed++; } } }   // 쌍으로 서는 몹 (표 place.pair): 짝은 예산 밖, 설 자리가 없으면 짝 없이
            }
            if (DarkOn) Inject(S);   // 예산 밖 끼워 넣기 (표 place.inject: 흑마법사·흑마녀). 난수 없이 층 번호로 번갈아, 증원 줄 앞쪽에 띄엄띄엄
            S.goldTurn = GoldOn && Act(S.stage) >= 1 && BS == null && GRnd(S) < GoldChance ? 1 + (int)(GRnd(S) * 2) : 0;   // 황금 고블린: 1·2턴째 적 차례 끝에 빈 앞 타일로
            LateStagger(S);   // 3막부터 시작 대기를 엇갈리게 (한 턴에 다 같이 덤비는 몰아치기 방지)
            if (Has(S, "glass")) foreach (var col in S.cols) foreach (var m in col) m.cd += 1;   // 모래시계 +1 (2026-12-26)
            S.reinfEvery = S.reinfCd = G.every; S.twinDown = 0; S.freeze = false; S.curse = 0; S.turn = 0;
            S.mute = null; S.wardUsed = false; S.hornDone = false; S.bandHeal = 0; S.chase = null; S.riposte = 0; S.siege = 0; S.rodUsed = 0; S.healPool = 0; S.guard = false; S.phGlass = Has(S, "phantom") && Has(S, "glass");
            SpellInit(S);   // 흑마법 주문서: 1페이즈 들어가는 주문 (저주·침묵이 위 초기화 뒤에 남게)   // 층마다 (수호 부적·사냥 나팔·붕대·추격·역습)
            FxStageStart(S);
            StartTurn(S);
        }

        // 저주받은 주사위는 1로 고정되어 다시 굴릴 수 없다
        public static void StartTurn(State S)
        {
            SyncFaces(S); S.turn++; S.stormUsed = false; S.flipUsed = S.bloodUsed = S.tossUsed = S.pinUsed = false; S.rolled = 0; S.skillOn = null; S.guardNow = S.guard; S.guard = false;
            int n = Math.Min(DiceCap, Ch(S).dice + (Has(S, "fourth") ? 1 : 0) + (Has(S, "brim") && S.charge >= MaxCharge ? 1 : 0) + Boons(S, "boon_die") + S.loot + (Has(S, "oath") ? 2 : 0) + CostDice(S) + FxDice(S)); S.loot = 0;
            S.dice = new List<Die>();
            for (int i = 0; i < n; i++) { if (i < S.curse) S.dice.Add(new Die { v = Has(S, "chains") ? 6 : 1, locked = true, curse = true }); else { var d = new Die { bonus = i >= Ch(S).dice }; RollDie(S, i, d); S.dice.Add(d); } }   // 풀린 사슬: 저주 = 6
            EnchDice(S);   // 대장장이 인첸트 (Core/Enchant.cs)
            PinDice(S);    // 봉인된 계약: 1번 주사위 리롤 금지
            if (S.stash != null) { int si = 0; for (int i = 0; i < S.dice.Count && si < S.stash.Count; i++) { var d = S.dice[i]; if (d.curse || d.bonus) continue; d.v = S.stash[si++]; d.locked = true; d.mark = d.v <= FacesOf(S, i) ? MarkOf(S, i, d.v - 1) : null; Rerust(S, i, d); if (d.rusty) d.mark = null; } S.stash = null; }   // 판돈 주머니: 남긴 눈이 기본 주사위로 돌아온다 (굴림은 그대로 소비해 순서 유지)
            if (S.bind && !Has(S, "chains")) BindHighest(S);   // 잠금: 저주 아닌 최고 눈 (동률은 낮은 번호)
            S.bind = false; S.rewound = false; S.taunt = new bool[S.cols.Count];
            for (int c = 0; c < S.cols.Count; c++) S.taunt[c] = S.cols[c].Count > 0 && !Held(S, c) && MON[S.cols[c][0].t].taunt;
            if (S.tdie != null && S.dice.Count < DiceCap) { var td = new Die { kind = S.tdie, bonus = true }; RollDie(S, S.dice.Count, td); S.dice.Add(td); }   // 기본 주사위 뒤에 굴려 Rnd 순서 유지. 남은 횟수는 실제로 쓴 턴에만 준다 (ResolvePlayer)
            foreach (var pk in new[] { "tiny", "bigdie" }) if (Has(S, pk) && S.dice.Count < DiceCap) { var pd = new Die { kind = pk == "tiny" ? "low" : "high", bonus = true, perm = true }; RollDie(S, S.dice.Count, pd); S.dice.Add(pd); }   // 꼬마·큰 주사위 (영구)
            if (Has(S, "stubborn") && S.dice.Count < DiceCap) { var pd = new Die { bonus = true, perm = true, pin = true, locked = true }; RollDie(S, S.dice.Count, pd); S.dice.Add(pd); }   // 고집 센 주사위: 리롤 금지
            if (S.keep > 0) { if (S.dice.Count < DiceCap) S.dice.Add(new Die { v = S.keep, locked = true, bonus = true, kept = true }); S.keep = 0; }          // 쌈지
            for (int j = 0; j < S.jokers && S.dice.Count < DiceCap; j++) S.dice.Add(NewJoker(S));   // 조커 주사위: 쓸 때까지 남는다
            if (Has(S, "shadow") && S.dice.Count < DiceCap) S.dice.Add(new Die { v = ShadowVal(S), bonus = true, shadow = true });   // 그림자 눈은 항상 마지막
            S.seal = Jinx(S, "seal"); S.dull = Jinx(S, "pair"); S.noDef = S.defLock && !Has(S, "chains"); S.defLock = false;   // 효과는 턴 시작에 정한다 (미리보기 = 결과)
            S.chaseNow = S.chase; S.chase = null;
            S.curse = 0; S.rerolls = MaxRerolls(S); S.block = 3 * Boons(S, "boon_hand") + (Has(S, "kshield") ? 3 : 0) + S.carry; S.carry = 0;
            if (S.markRoll) { S.rerolls++; S.markRoll = false; }   // 사냥꾼의 표식: 혼자 놓은 주사위로 처치한 다음 턴
            FxTurnStart(S);
        }

        // 자물쇠 도둑: 저주 아닌 기본 주사위 중 최고 눈 (동률은 낮은 번호)
        static void BindHighest(State S) { Die hi = null; foreach (var d in S.dice) if (!d.curse && d.kind == null && !d.kept && !d.shadow && (hi == null || Val(d) > Val(hi))) hi = d; if (hi != null) hi.bound = true; }
        static int ShadowVal(State S) => S.dice.Where(x => !x.shadow && !x.rusty).Select(x => x.v).DefaultIfEmpty(1).Min();   // 그림자 눈 = 가장 작은 눈
        public static bool CanReroll(Die d) => d.at == Tray && !d.locked && !d.curse && !d.bound && !d.pin;
        // 피의 계약: 리롤이 떨어졌을 때 체력 3으로 한 번 더 / 던져 버려: 전부 트레이·고정 없음이면 공짜
        public static bool BloodNext(State S) => Has(S, "blood") && !S.bloodUsed && !S.seal && S.rerolls < 1 && S.hp > 2;
        public static bool TossNext(State S) => Has(S, "toss") && !S.tossUsed && !S.seal && S.rerolls >= 1 && S.dice.All(d => d.at == Tray) && !S.dice.Any(d => d.locked && !d.curse && !d.kept);

        // 다시 굴린 주사위 번호 목록 (null = 리롤 불가: 횟수 없음·봉인·굴릴 주사위 없음). 연출 레이어는 물리 결과로 값을 덮어쓴다.
        public static bool RerollReady(State S) => !Has(S, "oneshot") && !S.seal && (S.rerolls >= 1 || BloodNext(S)) && S.dice.Any(CanReroll);   // 빈 리롤 금지 (design/relics-50.md 0-6)
        public static List<int> Reroll(State S, double g = .5)
        {
            if (!RerollReady(S)) return null; bool blood = S.rerolls < 1;
            if (TossNext(S)) S.tossUsed = true; else if (blood) { S.bloodUsed = true; S.hp -= 2; } else if (!(Has(S, "freeroll") && S.rolled == 0)) S.rerolls--;   // 첫 리롤 공짜
            var o = new List<int>();
            for (int i = 0; i < S.dice.Count; i++) if (CanReroll(S.dice[i]))
                {
                    var d = S.dice[i];
                    if (d.shadow) d.v = ShadowVal(S); else RollDie(S, i, d, g);
                    o.Add(i);
                }
            S.rolled++; Reroll45(S);   // 감시의 눈
            if (S.rerolls == 0 && !S.rewound && o.Any(i => S.dice[i].kind == "reset")) { S.rerolls = MaxRerolls(S); S.rewound = true; }
            return o;
        }
        // 그 주사위가 낼 수 있는 가장 큰 눈
        public static int TopFace(State S, int i, Die d) => d.kind == "low" ? 3 : d.kind == "high" ? 6 : d.kept || d.shadow || d.curse ? d.v : FacesOf(S, i);
        // 뒤집개: 트레이의 (저주·잠김 아닌) 주사위 하나를 7−눈으로. 그 눈이 해금 안 됐으면 불가
        public static bool CanFlip(State S, int i)
        {
            if (!Has(S, "flip") || S.flipUsed || i < 0 || i >= S.dice.Count) return false; var d = S.dice[i]; int w = 7 - d.v;
            if (d.at != Tray || d.curse || d.locked && !d.pin || d.bound || d.kept || d.shadow) return false;
            return d.kind == "low" ? w <= 3 : d.kind == "high" ? w >= 4 : w <= FacesOf(S, i) && !Rusted(S, i, w - 1);
        }
        public static bool Flip(State S, int i)
        {
            if (!CanFlip(S, i)) return false; var d = S.dice[i]; d.v = 7 - d.v; if (d.kind == null) d.mark = MarkOf(S, i, d.v - 1); Rerust(S, i, d); S.flipUsed = true;
            foreach (var x in S.dice) if (x.shadow && CanReroll(x)) x.v = ShadowVal(S);   // 그림자 눈은 다시 따라 한다
            return true;
        }

        // D3 스트레이트: 한 칸의 서로 다른 연속 눈 3개 이상 ×2 (관통 없음, 방어칸도). 끄려면 StraightOn = false
        public static bool StraightOn = true;
        static int RunLen(List<int> vals)
        {
            int best = 0, run = 0, prev = -9;
            foreach (var v in vals.Distinct().OrderBy(x => x)) { run = v == prev + 1 ? run + 1 : 1; prev = v; if (run > best) best = run; }
            return best;
        }
        // 족보 배수 (페어·트리플은 캐릭터 값). 칸당 주사위 최대 5개
        // TwoPairMult, LongMult, FullMult, FourMult, FiveMult → balance/balance.json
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
            double jx = S.dull ? .5 : 0, fx = Has(S, "feast") ? 1.5 : 0, st = Has(S, "stairs") ? .5 : 0, big = 0;
            Try(n == 2, "페어", Ch(S).pair - jx + (Has(S, "mirror") ? .5 : 0));
            Try(n == 2 && n2 == 2, "투페어", TwoPairMult - jx + (Has(S, "twopair") ? .5 : 0));
            Try(run >= 3, "스트레이트", StraightMult + st);
            Try(n == 3, "트리플", Ch(S).triple + (Has(S, "crown") ? 1 : 0) + big);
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
            Die only = !atk && Has(S, "onehand") ? S.dice.Where(d => d.at == Def && !d.rusty).OrderByDescending(d => d.v).FirstOrDefault() : null;   // 한 손 방패: 방어칸은 가장 큰 주사위 하나만
            foreach (var d in S.dice)
            {
                if (d.at != at || d.rusty || only != null && d != only) continue; n++; int v = d.v; var mk = d.mark; sum += d.v;
                if (mk != null && mk.type == "shield" && !atk) v = v * 2 + (mk.lv >= 2 ? 2 : 0);   // 방패: 방어칸에서 2배
                if (mk != null && mk.type == "forge") v += mk.lv;                                  // 벼림: +1/+2
                if (mk != null && mk.type == "key" && mk.lv >= 2) key2 = true;
                if (mk != null && Has(S, "brand")) v += 3;                                          // 대장장이 인두
                bse += v;
                if (atk) { if (Has(S, "six") && d.v == 6) bse += 3; if (Has(S, "ace") && d.v == 1) bse += 3; }
            }
            if (atk && n == 1 && Has(S, "hmark")) bse += 3;                                        // 사냥꾼의 표식
            if (atk && n == 1) bse += S.honeUp;                                                    // 숫돌
            if (atk && key2 && at >= 0 && at < S.cols.Count && S.cols[at].Count > 0 && S.cols[at][0].rune > 0) bse += 4; // 열쇠 Lv2: 룬을 깨는 공격 +4
            double cm = 1; int flat = 0;
            if (atk)
            {
                var cols = AtkCols(S);
                if (Has(S, "resonance") && Hand(c.tag) && cols.Count(k => Hand(ComboAt(S, k).tag)) >= 2) cm += .5;      // 족보 합창: 족보 칸 2곳 이상
                EnchPower(S, at, ref bse, ref cm, ref flat);                                                                 // 인첸트: 화염 3개 배수 · 관통 모으기 · 칼날 낮은 눈 (Core/Enchant.cs)
                if (Has(S, "smallfry") && n >= 2 && sum <= 5) cm += 1;                                                       // 작은 고추
                if (Has(S, "calm") && S.rolled == 0) cm += .5;                                                              // 평정심
                if (Has(S, "volley") && cols.Count >= 3) flat += 3;                                                          // 일제 사격
                if (cols[0] == at) flat += S.riposte;                                                                        // 역습의 방패
                if (S.chaseNow != null && at < S.chaseNow.Length && S.chaseNow[at]) flat += 4;                               // 끈질긴 추격
            }
            FxPower(S, at, atk, S.dice.Where(d => d.at == at && !d.rusty).ToList(), c, atk ? AtkCols(S) : AtkCols(S), ref bse, ref cm, ref flat);
            if (!atk) { double sm = SteelMultAt(S); c.hand = 1; c.mult = c.cm = sm; c.bse = bse; c.flat = flat; c.val = JsRound(bse * sm) + flat; return c; }   // 방어 = 눈의 합 (족보·배수 없음, 사용자 2026-12-20). 족보 이름은 염주·순례자 조건용으로 남긴다. 강철 인첸트 족보만 ×1.5 / ×2 (Core/Enchant.cs)
            c.hand = c.mult; c.bse = bse; c.cm = cm; c.flat = flat; c.mult += cm - 1;
            if (SkillLive(S, "focus") || SkillLive(S, "vital")) { c.mult *= 2; c.flat = flat *= 2; }   // 집중(사냥꾼)·급소(도적): 이번 턴 공격 ×2 (칸에 보이는 최종 배수도 ×2)
            c.val = JsRound(bse * c.mult) + flat; return c;   // mult = 칸에 보이는 최종 배수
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
            if (at == Def) { if (Math.Abs(p.mult - 1) > 1e-9) r.lines.Add($"{p.bse} × {N(p.mult)} (강철 인첸트) = {JsRound(p.bse * p.mult)}"); return r; }   // 방어는 배수 없이 눈의 합 (강철 인첸트 족보만 배수)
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
            if (d.curse) Src(null, "저주 주사위", "잠긴 채 " + d.v + " 고정 (적 저주)"); if (d.pin) Src(Has(S, "pact") && !d.bonus ? "pact" : "stubborn", "묶인 주사위", "다시 굴릴 수 없다");
            else if (d.shadow) Src("shadow", "따라쟁이 주사위", "가장 낮은 눈을 그대로 따라 한다 (리롤 때 다시 따라 함)");
            else if (d.kind == "joker") Src(null, "조커 주사위", "족보 판정에서 아무 눈이 된다. 합은 굴린 눈");
            else if (d.kept) Src("pouch", "쌈지 주사위", "지난 턴 남긴 가장 큰 눈 " + d.v + " 고정");
            else if (d.perm) Src(d.kind == "low" ? "tiny" : "bigdie", DieName(d.kind), DieDesc(d.kind) + " (영구)");
            else if (d.kind != null) Src(null, DieName(d.kind), DieDesc(d.kind) + " · 남은 " + S.tturns + "턴");
            else if (i >= Ch(S).dice)
            {   // 기본 풀 뒤의 추가 주사위: StartTurn이 더한 순서 (전리품은 이미 0이라 이름을 못 붙인다)
                var src = new List<string>(); if (Has(S, "fourth")) src.Add("fourth"); if (Has(S, "brim") && S.charge >= MaxCharge) src.Add("brim");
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
            vals = vals ?? new List<int>(); var col = S.cols[c]; bool dice = vals.Count > 0, over = false, carry = false, skw = false; int pk = 0;   // depth: 관통으로 넘어갈 수 있는 적 수 (기사 = 바로 뒤 1)
            if (Held(S, c)) return 0;   // 앞 타일이 비어 있다 (뒤 적은 위층에서 쉬는 중)
            while (dmg > 0 && col.Count > 0)
            {
                var m = col[0];
                bool half = false;
                int mdef = 0; if (m.rune > 0 && !vals.Any(v => RuneMatch(S, v, m.rune)) && !key && dice && Ch(S).rpen > 0) mdef = Math.Max(0, m.rune - Ch(S).rpen);   // 사냥꾼: 룬 = 마법 방어력(룬 숫자), 관통 2. 룬은 남는다
                else if (m.rune > 0 && !vals.Any(v => RuneMatch(S, v, m.rune)) && !key) { ev.Add(new Ev { k = "rune", c = c }); if (!(dice && Has(S, "halfrune"))) return 0; half = true; Flash(ev, "halfrune"); }   // 반쯤 뚫리는 룬: 룬은 남고 절반만
                else if (m.rune > 0) { if (Has(S, "shard")) S.shardQ += 2 * m.rune; m.rune = 0; ev.Add(new Ev { k = "runebreak", c = c }); }   // 룬 파편
                bool ram = dice && vals.Count >= 3 && Has(S, "ram");   // 파성퇴: 회피·천상 보호막 무시
                bool aim = dice && vals.Count == 1 && S.skillOn == "aim";   // 조준: 혼자 놓인 주사위는 방어도·천상 보호막·금지 눈·통과 무시
                var miss = Miss(m, vals) ?? Miss45(S, c, m, vals); if (ram && miss == "회피") miss = null; if (aim && miss != null && miss != "회피") miss = null;
                if (miss != null) { ev.Add(new Ev { k = "miss", c = c, t = miss }); if (!Has(S, "lightsout")) return 0; half = true; Flash(ev, "lightsout"); }   // 빛 끄기: 빗나가도 절반
                int hitDmg = dice && Has(S, "axe") && m.hp * 3 <= m.max ? dmg * 2 : dmg;   // 처형인의 도끼
                if (half) { hitDmg /= 2; dmg /= 2; }
                bool snipe = dice && vals.Count == 1 && Has(S, "needle");   // 바늘 끝: 혼자 놓인 주사위는 방어도 무시
                int d = Math.Max(0, hitDmg - mdef - (aim || snipe || S.pure ? 0 : Math.Max(0, ArmorAt(S, c, m) - (dice ? Ch(S).apen : 0))));   // 사냥꾼: 방어도 관통 2
                if (d == 0) { ev.Add(new Ev { k = "armor", c = c }); return 0; }
                if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c }); if (!ram && !aim) { if (!Has(S, "lightsout")) return 0; d /= 2; Flash(ev, "lightsout"); if (d <= 0) return 0; } }
                bool ex0 = d == m.hp || PerfectPipSum && dice && !carry && vals.Sum() == m.hp;   // 퍼펙트가 될 피해 (단단한 껍질 통과·불사 막음)
                if (LateBlock(S, c, m, ref d, dice, ev)) return 0; if (GimBlock(S, c, m, d, ex0, ev)) return 0;   // 기믹 라이브러리: 무형·단단한 껍질 (Core/Gimmicks.cs)
                d = SpellHit(S, c, m, d, ev); d = Gate(S, c, m, d, ev); d = Cap45(S, c, m, d, dice, ev); if (d <= 0) return 0;   // 4·5막 한 턴 피해 상한 (방벽 석상·거울 군주·종지기)
                bool first = !carry;   // 눈 합 퍼펙트는 이 공격이 처음 맞힌 적만
                ev.Add(new Ev { k = "dmg", c = c, v = d, b = carry ? 1 : 0 }); m.hurt = true; carry = true; if (dice && Has(S, "venom")) m.psn = VenomTurns;   // 독 바른 단검
                if (MON[m.t].gold) { S.scrap += GoldHit; S.scrapGold += GoldHit; ev.Add(new Ev { k = "coin", c = c, v = GoldHit }); }   // 황금 고블린: 맞을 때마다 떨군다   // b = 1: 관통·여력으로 넘어간 피해 (같은 공격을 두 번 세지 않게)
                if (dice && MON[m.t].barb > 0) { int bb = Math.Min(S.block, MON[m.t].barb); S.block -= bb; S.hp -= MON[m.t].barb - bb; ev.Add(new Ev { k = "barb", c = c, v = MON[m.t].barb - bb, b = bb }); }   // 가시 기사: 주사위 공격에 맞을 때마다 되찌른다 (방어 먼저)
                if (dice && !m.met && Has(S, "firstcontact")) { m.met = true; if (!MON[m.t].boss && d < m.hp) { m.cd++; ev.Add(new Ev { k = "delay", c = c, t = "firstcontact" }); } }   // 초면에 실례
                if (MON[m.t].brittle && m.armor > 0) { m.armor = 0; ev.Add(new Ev { k = "crack", c = c }); }
                bool fin = false;
                if (d < m.hp) { if (!(dice && Has(S, "finisher") && !MON[m.t].boss && m.hp - d <= 4)) { m.hp -= d; Kindle(S, m); GimHurt(S, c, m, ev); return 0; } fin = true; d = m.hp; Flash(ev, "finisher"); }   // 마무리 일격 (퍼펙트 아님)
                if (GimUndying(S, c, m, d, ex0 && !fin, ev)) return 0;   // 불사: 처음 쓰러질 때 일어선다 (퍼펙트면 못 일어선다)
                int hp0 = m.hp; bool pip = PerfectPipSum && dice && first && vals.Sum() == hp0;   // 눈 합 퍼펙트: 배수·유물·방어 전 눈 합 == 남은 체력이면 넘쳐도 퍼펙트
                dmg = d - m.hp; m.hp = 0; col.RemoveAt(0); bool exact = (dmg == 0 || pip) && !fin; S.chargeEv = false; Perfect(S, exact, dice, !m.noScrap || MON[m.t].boss, c, hp0); if (S.chargeEv) ev.Add(new Ev { k = "charge" });
                if (dice && !exact && Ch(S).recoil && dmg > 0 && first) { int rc = (dmg + 1) / 2; S.hp -= rc; ev.Add(new Ev { k = "barb", c = c, v = rc, b = 0 }); }   // 도박사: 퍼펙트가 아닌 처치는 넘친 피해의 절반(올림)만큼 자기가 맞는다 (2026-12-25) (방어 무시, 가시 연출)   // 파편은 남은 체력 기준 (넘친 배수로 커지지 않게)
                ev.Add(new Ev { k = "kill", c = c, t = m.t, v = dmg, b = exact ? S.pchain : 0 });   // v = 넘친 피해, b = 퍼펙트 콤보 (0 = 퍼펙트 아님)
                if (MON[m.t].boss) { if (!m.noScrap) { S.scrap += ScrapBoss; S.scrapBoss += ScrapBoss; } } else if (!m.noScrap) { S.scrap += ScrapKill; S.scrapKill += ScrapKill; }
                if (MON[m.t].gold) { int gb = GoldBonus(S.stage); S.scrap += gb; S.scrapGold += gb; ev.Add(new Ev { k = "coin", c = c, v = gb, b = 1 }); }   // 처치 보너스 (b = 1)
                var sp = MON[m.t].split; if (sp == null && col.Count > 0) SetHold(S, c); else if (col.Count == 0 && Held(S, c)) S.hold[c] = false;
                if (sp != null) { for (int k = 0; k < 2 && col.Count < S.rows; k++) { var piece = Mk(sp, S.stage, S); piece.noScrap = true; col.Insert(0, piece); } ev.Add(new Ev { k = "split", c = c }); }
                OnKill(S, c, ev); LateMuteCheck(S); FxKill(S, c, m, dmg, exact, dice, vals.Count == 1, ev); Death45(S, c, m, dmg, exact, dice, ev); GimKill(S, c, m, ev);
                if (!pierce)
                {
                    if (dice && !over && Has(S, "overkill") && col.Count > 0 && dmg / 2 > 0) { over = true; dmg /= 2; ev.Add(new Ev { k = "relic", t = "overkill" }); continue; }   // 여력: 남은 피해 절반이 뒤 적에게 (한 번)
                    return dmg;
                } else { if (++pk > depth) return 0; if (dice && !skw && dmg > 0 && col.Count > 0 && Has(S, "skewer")) { skw = true; dmg += 3; ev.Add(new Ev { k = "relic", t = "skewer" }); } }   // 꼬치 꿰기: 관통해 넘어간 피해 +3 (한 번)
            }
            return 0;
        }
        // 퍼펙트 콤보: 남은 체력과 정확히 같은 피해(또는 주사위 눈의 합)로 처치하면 콤보 +1, 쇠조각 = min(콤보, PerfectCap). 주사위 공격으로 넘치게 잡으면 콤보가 끊긴다 (유물 피해는 끊지 않는다)
        // 퍼펙트를 기록하는 유일한 곳: 콤보·쇠조각·파편 큐
        static void Perfect(State S, bool exact, bool dice, bool pays, int c, int d)   // pays: 쇠조각 없는 적(분열 조각)은 콤보만
        {
            if (!exact) { if (dice) S.pchain = 0; return; }
            S.perfects++; S.pfloor++; S.pchain++; S.pbest = Math.Max(S.pbest, S.pchain);
            if (Ch(S).chargeBy == "perfect" && S.charge < ChargeCap(S)) { S.charge++; S.chargeEv = true; }   // 도적·도박사: 퍼펙트 한 번에 충전 1 (Ev는 Hit이 붙인다)
            int sv = Has(S, "shrapnel") ? d : d / 2; if (PerfectSplash && S.splashQ != null && sv > 0) S.splashQ.Add((c, sv));   // 파편 폭탄: 전부   // 퍼펙트 파편: 처치 피해의 절반이 양옆 열 앞 적에게 (내 턴에만, 적 턴엔 큐가 null)
            if (!pays) return; int b = Math.Min(S.pchain, PerfectCap); S.scrap += b; S.scrapPerfect += b;
        }
        // 처치 공통: 스킬 충전(사냥 나팔은 층마다 첫 충전 2킬), 흡혈, 연쇄 번개 큐
        // 다음 충전까지 필요한 처치 수 (사냥 나팔: 층마다 첫 충전은 2)
        public static int KillsNeed(State S) => Has(S, "horn") && !S.hornDone ? KillsPer(S) - 1 : KillsPer(S);
        // 모든 스킬: 최대 1충전, 3처치마다 1 (사용자 2026-12-20)
        public static int ChargeCap(State S) => Has(S, "vowsilence") ? 0 : Math.Min(ChargeMax, Ch(S).charges + S.chargeUp + (Has(S, "backlash") ? 1 : 0));   // 침묵의 서약 0 · 마력 반동 +1   // 캐릭터별 최대 충전 (기본 1, 도적·도박사·폭풍술사 2)   // 엘리트 보상으로 +1씩 (HUD 결정 칸이 3개라 3까지)
        public const int ChargeMax = 3;
        public static int KillsPer(State S) => KillsPerCharge;
        static void OnKill(State S, int c, List<Ev> ev)
        {
            S.kills++; if (ChargeByKill(S)) S.ck++; int need = KillsNeed(S);
            if (ChargeByKill(S) && S.ck >= need) { S.ck = 0; if (need != KillsPer(S)) { S.hornDone = true; ev.Add(new Ev { k = "relic", t = "horn" }); } if (S.charge < ChargeCap(S)) { S.charge++; ev.Add(new Ev { k = "charge" }); } }
            if (Has(S, "fang") && RV(S, "fang#") < 2) { AddRV(S, "fang#", 1); Heal(S, 1, false, null); }   // 흡혈 송곳니: 층당 2 (2026-12-26 재편)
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
            if (Has(S, "stoneheart")) return 0;   // 돌 심장: 전투 중 회복 금지 (휴식·물약·막 이동은 Heal을 거치지 않는다)
            int h = Math.Max(0, Math.Min(amt, S.max - S.hp)); S.hp += h;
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
            if (Has(S, "vowsilence")) return false;
            if (Ch(S).skill == "reroll") { if (S.charge <= 0) return false; S.charge--; S.rerolls++; S.skillOn = "reroll"; return true; }   // 도박사 스킬 한 번 더: 바로 리롤 +1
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
            S.siege = Has(S, "siege") && atkCols.Count >= 3 ? 2 : 0;   // 포위 진형: 공격칸 3곳 이상이면 이번 적 턴 공격마다 −2
            S.shardQ = 0; S.hydraQ = Has(S, "hydra") ? new List<int>() : null; S.chainLeft = 4; S.splashQ = new List<(int c, int v)>();
            var powers = new Power[S.cols.Count]; for (int c = 0; c < S.cols.Count; c++) powers[c] = PowerAt(S, c);   // 열 루프 전에 확정 (앞 열 처치가 뒤 열 배수를 바꾸지 않게)
            S.riposte = 0;   // 역습의 방패: 이번 턴 첫 공격칸에 썼다
            if (S.guardNow)   // 기사의 방패: 다 막아낸 다음 턴, 가장 큰 공격칸 ×1.5
            {
                int bc = KShieldCol(S, powers);
                if (bc >= 0) { powers[bc].mult += .5; powers[bc].val = PlusMult(powers[bc], 0); ev.Add(new Ev { k = "relic", t = "kshield" }); }
            }
            var spill = new List<(int c, int v)>(); var cat = new List<(int c, int v)>(); var chase = new bool[S.cols.Count]; var bolts = new List<(int c, int v, bool all)>();
            bool tripled = Big(dp.tag), domino = false; int bigCols = 0;
            for (int c = 0; c < S.cols.Count; c++)
            {
                var p = powers[c]; if (Big(p.tag)) tripled = true; var vals = ValsAt(S, c); bool solo = vals.Count == 1;
                if (vals.Count > 0 && Big(p.tag)) bigCols++;
                bool relicPierce = Has(S, "ladder") && p.tag.EndsWith("스트레이트") || allin && p.val > 0;
                var en = vals.Count >= 2 ? EnchCounts(S, c) : null; var etg = S.cols[c].Count > 0 ? S.cols[c][0] : null;   // 인첸트: 때리기 전 앞 적
                bool pierce = relicPierce || Ch(S).pierce && Big(p.tag) || S.guardNow && Hand(p.tag) || EnchPierces(en);   // 기사의 방패: 족보 칸 관통 · 관통 인첸트 2개 족보
                int depth = relicPierce || Has(S, "drill") && EnchPierces(en) ? 99 : 1;   // 송곳: 관통 인첸트는 열 끝까지   // 기사 관통은 바로 뒤 한 칸까지 (사용자 2026-12-17)
                int kb = S.kills, val = domino ? PlusMult(p, .5) : p.val; if (domino && p.val > 0) ev.Add(new Ev { k = "relic", t = "domino" }); domino = false;   // 도미노는 바로 다음 열만
                if (val > 0 && RV(S, "rage#") > 0) val += RV(S, "rage#");   // 피의 분노
                bool key = S.dice.Any(d => d.at == c && !d.rusty && d.mark != null && d.mark.type == "key") || solo && Has(S, "lonekey");   // 외톨이 열쇠
                bool pure0 = S.pure; if (EnchArmorless(en)) S.pure = true;   // 관통 인첸트 3개 족보: 이 공격은 방어도 무시 (룬은 그대로)
                int left = val > 0 ? Hit(S, c, DiceDmg(S, c, val), pierce, ev, vals, key, depth) : 0;
                S.pure = pure0;
                if (en != null) EnchHit(S, c, en, etg, val, ev, bolts);
                bool killed = S.kills > kb;
                if (val > 0 && Has(S, "domino") && killed) domino = true;                                            // 도미노: 바로 오른쪽 열 ×1.5
                if (val > 0 && solo && killed && Has(S, "hmark") && !S.markRoll) { S.markRoll = true; ev.Add(new Ev { k = "relic", t = "hmark" }); }   // 사냥꾼의 표식: 다음 턴 리롤 +1
                if (val > 0 && solo && killed && Has(S, "hone") && S.honeUp < 3) { S.honeUp++; ev.Add(new Ev { k = "relic", t = "hone" }); }   // 숫돌
                if (vals.Count > 0 && !killed && Has(S, "chase")) chase[c] = true;                                    // 끈질긴 추격
                // 도탄: 혼자 놓인 주사위의 남은 피해가 오른쪽(없으면 왼쪽) 앞 적에게. 유물 피해 취급 (룬 못 뚫음). Ev bounce: c → v
                if (left > 0 && Has(S, "ricochet") && solo) { int n = BounceTo(S, c); if (n >= 0) { ev.Add(new Ev { k = "bounce", c = c, v = n }); Hit(S, n, left, false, ev); } }
                if (Has(S, "fork") && (p.tag == "투페어" || p.tag == "풀하우스")) spill.Add((c, p.val / 2));
            }
            EnchBolts(S, bolts, ev);   // 번개 인첸트 연쇄 (유물 피해 취급)
            // 쌍갈래 창: 유물 피해 취급 (룬 못 뚫음). Ev fork 뒤의 피해는 꼬리 연출
            if (spill.Count > 0) { ev.Add(new Ev { k = "fork", v = spill.Max(x => x.v) }); foreach (var (c, v) in spill) foreach (int n in new[] { c - 1, c + 1 }) if (n >= 0 && n < S.cols.Count && S.cols[n].Count > 0) Hit(S, n, v, false, ev); }
            int half = S.dice.Sum(Val) / 2;
            // 폭풍술사: 어느 칸이든(방어칸 포함) 트리플이면 턴당 1회 모든 앞줄에 전체 눈 합의 절반 (유물 피해 취급: 룬 못 뚫음). Ev k="wave"
            // 낙뢰(폭풍술사 스킬): 트리플이 없어도 폭풍, 트리플까지 서면 한 번 더
            int storms = Ch(S).storm && !S.stormUsed && tripled ? 1 : 0;
            for (int w = 0; w < storms; w++) { S.stormUsed = true; ev.Add(new Ev { k = "wave", v = half }); AoeAll(S, half, ev); }
            if (S.skillOn == "bolt") StormSkill(S, powers, atkCols, ev);   // 폭풍(폭풍술사 스킬): 공격칸 피해 총합의 1/3이 공격하지 않은 열로 (Core/Chars.cs)
            int third = S.dice.Sum(Val) / 7;   // 1/7 (2026-12-26 재편 2차, 1/5에서 층당 +3.7)   // 메아리 종: 1/4 (2026-12-22 후반 재밸런스, 전 1/3) (절반일 때 봇 승률 80%로 혼자 튐, 2026-12-17)
            if (Has(S, "echo")) { ev.Add(new Ev { k = "echo", v = third }); AoeAll(S, third, ev); }
            // 유물 피해 큐 (열 루프 뒤라 같은 턴 주사위가 헛치지 않는다, design/relics-50.md 0-2)
            foreach (var (c, v) in cat) Catapult(S, c, v, ev);                                                               // 투석기: 맨 뒤 적 (1은 남긴다)
            if (S.shardQ > 0) { int v = S.shardQ; S.shardQ = 0; Burst(S, "shard", -1, v, ev, AllCols(S), true); }                  // 룬 파편
            if (Has(S, "twinbolt") && atkCols.Count(c => Hand(powers[c].tag)) >= 2) Burst(S, "twinbolt", -1, 6, ev, AllCols(S), true);   // 쌍둥이 번개
            int defSum = S.dice.Where(d => d.at == Def).Sum(Val);
            if (S.phGlass) { S.phGlass = false; Burst(S, "phantom", -1, 4, ev, AllCols(S)); }   // 환영 거울 + 모래시계: 층 첫 공격 때 늦춘 적마다 4
            if (Has(S, "bash") && defSum > 0 && !(S.skillOn == "freeze" || S.skillOn == "confuse"))                                         // 방패 밀치기: 이번 적 턴에 공격할 앞 적
                Burst(S, "bash", -1, defSum, ev, AllCols(S).Where(c => S.cols[c].Count > 0 && !Held(S, c) && !IceAt(S, c) && S.cols[c][0].cd == 1 && S.cols[c][0].atk > 0).ToList(), true);
            if (Has(S, "coil") && tripled && S.charge < ChargeCap(S) && RV(S, "coil#") < 1) { AddRV(S, "coil#", 1); S.charge++; ev.Add(new Ev { k = "relic", t = "coil" }); ev.Add(new Ev { k = "charge" }); }   // 충전 코일
            if (S.hydraQ != null) { while (S.hydraQ.Count > 0 && S.chainLeft > 0) { int c = S.hydraQ[0]; S.hydraQ.RemoveAt(0); int n = BounceTo(S, c); if (n < 0) continue; S.chainLeft--; Burst(S, "hydra", c, 5, ev, new[] { n }); } S.hydraQ = null; }   // 연쇄 번개
            if (Has(S, "beads") && S.healPool > 0) { int v = S.healPool; S.healPool = 0; S.beadsFiring = S.pure = true; Burst(S, "beads", -1, v, ev, AllCols(S), true); S.beadsFiring = S.pure = false; }   // 백팔 염주 파동 (방어도 무시)
            if (Has(S, "stormrod") && S.aoeKill && S.skillOn == null && S.rodUsed < 2 && S.charge < ChargeCap(S)) { S.rodUsed++; S.charge++; ev.Add(new Ev { k = "relic", t = "stormrod" }); ev.Add(new Ev { k = "charge" }); }   // 뇌운의 홀 환급
            // 퍼펙트 파편: 양옆 열 앞 적에게 절반 (유물 피해 취급, 파편으로 또 퍼펙트가 나면 이어서 터진다. 절반씩 줄어 끝난다)
            for (int guard = 0; S.splashQ.Count > 0 && guard < 40; guard++) { var (sc, sv) = S.splashQ[0]; S.splashQ.RemoveAt(0); Burst(S, PerfectId, sc, sv, ev, new[] { sc - 1, sc + 1 }); }
            S.splashQ = null;
            FxAfterPlayer(S, ev, powers, atkCols, k0, tripled, 0);
            if (Has(S, "loot") && S.kills - k0 >= 2) { S.loot = 1; ev.Add(new Ev { k = "loot" }); }
            BossClear(S, ev);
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
            + (Has(S, "pairguard") ? 2 * AtkCols(S).Count(c => Hand(ComboAt(S, c).tag)) : 0) + FxBlock(S);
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
        // 증원 웨이브 (사용자 2026-12-21 "3턴당 한 웨이브, 한 마리씩 말고"): 주기(every)마다 열 수만큼(성긴 판은 wide) 한꺼번에. 판이 비어도 한 웨이브. 무한 탑은 매 턴 1마리 그대로
        public static int WaveSize(State S, bool empty = false) { var G = Stage(S.stage); return Endless(S.stage) ? (empty ? 2 : 1) : G.wide > 0 ? G.wide : S.cols.Count; }
        public static void DropWave(State S, List<Ev> ev, bool empty = false) { var w = new HashSet<int>(); for (int i = 0, n = WaveSize(S, empty); i < n; i++) if (!DropReinf(S, ev, w)) break; }   /* 한 웨이브는 열마다 나눠 떨어진다 */
        public static bool DropReinf(State S, List<Ev> ev, HashSet<int> wave = null)
        {
            if (S.reinf.Count == 0) return false;
            int i = Picky(S.reinf[0]) && S.reinf.Count > 1 && !Enumerable.Range(0, S.cols.Count).Any(x => CanPlace(S, x, S.reinf[0], false)) ? 1 : 0;   // 흑마법 몹이 설 자리가 없으면 다음 적이 먼저
            int c = SlotFor(S, S.reinf[i], false, true, wave); if (c < 0) return false; wave?.Add(c);
            var t = S.reinf[i]; S.reinf.RemoveAt(i); S.cols[c].Add(Mk(t, S.stage, S)); ev.Add(new Ev { k = "drop", c = c, t = t }); if (S.cols[c].Count == 1) Spike(S, c, ev);
            if (Place(t).pair) { int c3 = SlotFor(S, t, false, true, wave); if (c3 >= 0) { wave?.Add(c3); S.cols[c3].Add(Mk(t, S.stage, S)); ev.Add(new Ev { k = "drop", c = c3, t = t }); if (S.cols[c3].Count == 1) Spike(S, c3, ev); } }   // 짝도 같이 내려온다 (자리가 없으면 짝 없이)
            return true;
        }
        // 가시 바닥: 빈 앞 타일에 내려선 적 6 피해, 죽이지는 않는다 (Ev spike)
        static void Spike(State S, int c, List<Ev> ev) { if (!Has(S, "spike")) return; var m = S.cols[c][0]; if (m.shield) { m.shield = false; ev.Add(new Ev { k = "shield", c = c }); return; } int d = Math.Min(6, m.hp - 1); if (d > 0) { m.hp -= d; ev.Add(new Ev { k = "spike", c = c, v = d }); } }

        // 스킬 (빙결/혼란/회복): 3킬마다 1충전. 켜고 턴을 끝내면 이번 적 턴에 발동
        public static bool ToggleFreeze(State S) { if (Has(S, "vowsilence")) return S.freeze = false; if (S.freeze) S.freeze = false; else if (S.charge > 0 && !InstantSkill(Ch(S).skill)) S.freeze = true; return S.freeze; }

        // 소환 (T.summonMax 마리까지). Ev summon: c = 소환된 열, v = 소환한 몬스터의 열 (연출이 시전자를 찾는다)
        static void Summon(State S, MonDef T, int src, List<Ev> ev) { if (T.summonMax == 0 || S.cols.Sum(x => x.Count(y => y.t == T.summon && y.noScrap)) < T.summonMax) { int o2 = SlotFor(S, T.summon, false); if (o2 >= 0) { var sm = Mk(T.summon, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = T.summon }); } } }

        public static List<Ev> ResolveEnemies(State S)
        {
            var ev = new List<Ev>(); ArmSkill(S, ev); string on = S.skillOn; bool confuse = on == "confuse"; VenomTick(S, ev); BurnTick(S, ev); Pre45(S, ev);   // 파쇄병: 방어칸 가장 낮은 주사위
            var phq = new List<(int c, int v)>(); var phCols = new HashSet<int>(); var slq = new List<(int c, int v)>();   // 환영 거울: 적 행동 루프 뒤에 처리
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
                    var m = col[r]; if (r > 0 && !MON[m.t].ranged) { if (QueueTick[Math.Min(Act(S.stage), QueueTick.Length - 1)] > 0 && m.cd > 1 && !Held(S, c)) m.cd--; continue; }   // 3막부터 뒷줄도 대기가 흐른다: 앞이 쓰러지면 준비된 적이 나선다 (2026-12-22)
                    if (m.stun) { m.stun = false; ev.Add(new Ev { k = "confuse", c = c }); if (r == 0 && m.atk > 0 && Has(S, "slapstick")) slq.Add((c, (m.atk + 1) / 2)); if (Has(S, "dizzy") && !MON[m.t].boss) { m.cd++; ev.Add(new Ev { k = "delay", c = c, t = "dizzy" }); } continue; }   // 제 발에 걸려 · 빙글빙글   // 혼란 인첸트: 이번 적 턴 행동 없음 (대기도 그대로)
                    if (m.sc > 0 && --m.sc <= 0) { m.sc = m.every; Summon(S, MON[m.t], c, ev); }   // 리치: 소환은 공격과 따로, summonLag턴 늦게
                    if (MON[m.t].royal && m.mode != 2) continue;   // 눈먼 왕: 1페이즈(숨음·비틀거림)엔 KingTurn만
                    if (--m.cd > 0) continue; m.cd = m.every; var T = MON[m.t];
                    if (!confuse && GimHatch(S, c, r, m, ev)) continue;   // 거미 알: 공격 대신 부화
                    if (confuse) { ev.Add(new Ev { k = "confuse", c = c }); phCols.Add(c); if (r == 0 && m.atk > 0 && Has(S, "phantom")) phq.Add((c, m.atk)); continue; }   // 혼란: 이번 행동을 건너뛰고 대기가 처음부터 (환영 거울: 자기 공격력만큼)
                    if (T.gold) { int st = Math.Min(Math.Max(0, S.scrap), GoldSteal(S.stage)); S.scrap -= st; S.scrapGold -= st; ev.Add(new Ev { k = "steal", c = c, v = st }); if (col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "flee", c = c }); } break; }   // 황금 고블린: 훔쳐 달아난다
                    SpellPre(S, c, m, ev);   // 흑마법 영창: 집중만큼 맞았으면 끊긴다 (Core/DarkBoss.cs)
                    bool altSum = T.alt && m.mode == 1; if (T.alt) m.mode ^= 1;   // 번갈아: 소환 차례면 공격하지 않는다
                    if (m.heal > 0) { foreach (var o in S.cols) if (o.Count > 0) o[0].hp = Math.Min(o[0].max, o[0].hp + m.heal); ev.Add(new Ev { k = "heal", c = c, v = m.heal }); }
                    int dealt = 0;
                    if (m.atk > 0 && !altSum)
                    {
                        attacked = true; int raw = DarkHit(S, m, FxIncoming(S, m, c, Math.Max(0, m.atk - S.siege), ev));   // 포위 진형 → 새 유물 (RelicFx)
                        if (Has(S, "ward") && !S.wardUsed && raw > 0) { int w = Math.Min(8, raw); raw -= w; S.wardUsed = true; ev.Add(new Ev { k = "ward", c = c, v = w }); }   // 수호 부적
                        int b = Sundered(S, m, raw); S.block -= b; S.hp -= raw - b; dealt = raw - b; ev.Add(new Ev { k = "hit", c = c, v = raw - b, b = b, t = m.t }); inc += raw; if (raw > 0) atkd.Add((c, m, raw));
                        if (Has(S, "thorns")) Hit(S, c, 4, false, ev); if (Has(S, "parry") && b > 0 && col.Count > 0 && col[0] == m) Hit(S, c, b, false, ev);
                    }
                    if (T.rune) m.rune = RuneRoll(S); // 다시 생길 때도 지금 나올 수 있는 눈 안에서
                    if (T.hex) { S.curse = Math.Min(S.curse + 1, 2); ev.Add(new Ev { k = "hex", c = c }); }
                    if (T.boom && col.Count > 0 && col[0] == m) { col.RemoveAt(0); ev.Add(new Ev { k = "boom", c = c }); }
                    if (T.bind) { S.bind = true; ev.Add(new Ev { k = "bind", c = c }); }
                    if (T.lockDef) { S.defLock = true; ev.Add(new Ev { k = "chain", c = c }); }
                    GimAct(S, c, r, m, dealt, ev); LateAct(S, c, r, m, ev);   // 기믹 라이브러리: 흡혈·북소리
                    Act45(S, c, m, ev);   // 4·5막 기믹 (시계공·홀짝·태엽·보스 소환)
                    if (T.spells != null && r == 0) SpellAct(S, c, m, ev);   // 흑마법 주문서 (Core/DarkBoss.cs)
                    if (T.tome) { m.mode ^= 1; ev.Add(new Ev { k = "page", c = c, v = m.mode }); }
                    if (T.ban) { m.ban = RuneRoll(S); if (!m.rage && m.hp * 2 <= m.max) { m.rage = true; m.every = 2; m.cd = 2; } }
                    if (T.summon != null && T.summonLag == 0 && (!T.alt || altSum)) Summon(S, T, c, ev);
                    }
                }
                // 퍼펙트 패링: 공격 합이 적 턴 시작 방어와 딱 같으면(전부 막힘) 맞은 만큼 공격한 적에게 되돌린다. 그 열 맨 앞에 남은 공격자만 (뒷줄 궁수·터진 폭탄은 없음). Ev pparry ~ pparryend
                if (PerfectParry && inc > 0 && inc == blk0 && S.block == 0)
                {
                    if (Has(S, "plumbline") && RV(S, "plumb#") < 1 && S.charge < ChargeCap(S)) { AddRV(S, "plumb#", 1); S.charge++; ev.Add(new Ev { k = "relic", t = "plumbline" }); ev.Add(new Ev { k = "charge" }); }   // 칼같이 막기
                    ev.Add(new Ev { k = "pparry", v = inc });   // 반사 처치도 남은 체력과 딱 같으면 퍼펙트 (콤보·쇠조각, 사용자 2026-12-22). 넘쳐도 콤보는 안 끊긴다 (유물 피해), 파편은 적 턴이라 없음
                    foreach (var (c, m, v) in atkd) if (S.cols[c].Count > 0 && S.cols[c][0] == m) { ev.Add(new Ev { k = "reflect", c = c, v = v }); Hit(S, c, v, false, ev); }
                    ev.Add(new Ev { k = "pparryend" });
                }
                if (confuse && Has(S, "phantom")) for (int c = 0; c < S.cols.Count; c++) if (!phCols.Contains(c) && S.cols[c].Count > 0 && !Held(S, c)) { S.cols[c][0].cd++; ev.Add(new Ev { k = "delay", c = c, t = "phantom" }); }   // 환영 거울: 나머지 앞줄 대기 +1
                foreach (var (c, v) in slq) Burst(S, "slapstick", c, v, ev, new[] { c });   // 제 발에 걸려: 기절한 적이 자기 공격 절반
                var phDone = new HashSet<int>(); foreach (var (c, v) in phq) if (phDone.Add(c)) Burst(S, "phantom", c, v, ev, new[] { c });   // 열마다 턴당 1회
                // 구울: 이번 턴 안 맞았으면 공격 +grow (최대 3번). 행동 뒤라 다음 턴 표시값 = 실제값
                for (int c = 0; c < S.cols.Count; c++) if (S.cols[c].Count > 0) { var g = S.cols[c][0]; int gr = MON[g.t].grow; if (gr > 0 && !g.hurt && g.grown < 3) { g.grown++; g.atk += gr; ev.Add(new Ev { k = "grow", c = c, v = gr }); } }
                GimEnd(S, ev); LateEnd(S, ev);   // 재생 (이번 턴 안 맞은 적) · 겹방패
                foreach (var col in S.cols) foreach (var x in col) { x.hurt = false; x.stun = false; x.dark = false; if (x.rage && x.cd != x.every) x.ban = RuneRoll(S); }   // 분노한 왕은 행동 안 한 턴에도 눈을 바꾼다
                KingTurn(S, ev); SpellEnd(S, ev);   // 흑마법 페이즈 전환
                if (--S.reinfCd > ReinfEveryNow(S)) S.reinfCd = ReinfEveryNow(S);   // 차원 균열: 증원 간격 절반
                if (S.reinfCd <= 0) { S.reinfCd = ReinfEveryNow(S); DropWave(S, ev); }
                GoldSpawn(S, ev);
            }
            // 위층에서 쉬던 적이 내려온다 (Ev fall)
            for (int c = 0; c < S.cols.Count; c++) if (RawHeld(S, c)) { S.hold[c] = false; if (S.cols[c].Count > 0) { ev.Add(new Ev { k = "fall", c = c }); Spike(S, c, ev); if (Has(S, "timethief") && S.cols[c].Count > 0) { S.cols[c][0].cd++; ev.Add(new Ev { k = "delay", c = c, t = "timethief" }); if (Has(S, "phantom")) Burst(S, "phantom", c, 4, ev, new[] { c }); } } }   // 시간 도둑 (환영 거울 4)
            Post45(S, ev);   // 매복 암살자·피해 상한 초기화
            GimPost(S, ev);   // 쌍둥이 부활
            if (S.cols.All(c => c.Count == 0)) DropWave(S, ev, true);
            S.carry = Has(S, "sandbag") ? Math.Min(6, S.block / 2) : 0;
            bool clean = attacked && S.hp >= hp0;   // 공격을 받았는데 체력을 잃지 않음
            S.riposte = Has(S, "riposte") && clean ? Math.Min(8, S.block) : 0;   // 역습의 방패
            S.guard = Has(S, "kshield") && clean;                                 // 기사의 방패: 다음 턴 반격
            FxAfterEnemies(S, ev, attacked, Math.Max(0, hp0 - S.hp), clean, 0);
            S.siege = 0; S.skillOn = null;
            if (S.hp <= 0 && Has(S, "phoenix") && !S.phoenixUsed) { S.phoenixUsed = true; int h = JsRound(S.max * .5); S.hp = h; ev.Add(new Ev { k = "revive", v = h }); }   // 불사조 깃털
            BossClear(S, ev);   // 적 턴 처치 (가시·받아치기·퍼펙트 패링·폭풍의 눈)
            return ev;
        }

        public static bool Held(State S, int c) => RawHeld(S, c) || KingHidden(S, c);
        static bool RawHeld(State S, int c) => S.hold != null && c < S.hold.Length && S.hold[c];

        // ═══ 눈먼 왕 (사용자 2026-12-20) ═══
        // Mon.mode 0 = 근위대 뒤에 숨음(앞 타일 빈 채로 한 칸 뒤, 피해 안 받음) / 1 = 비틀거림(앞으로 나와 grown턴 동안 행동 안 함) / 2 = 2페이즈(앞에서 싸움)
        // Mon.grown = 숨은 동안 행동 카운터 · 비틀거림 남은 턴 · 2페이즈 경과 턴
        public static readonly string[] KingGuards = { "kg_rune", "kg_shade", "kg_shield", "kg_holy", "kg_wraith" };   // 보스 열을 뺀 다섯 열, 왼쪽부터
        public static readonly string[] KingCalls = { "runeknight", "wraith", "shade", "jailer", "paladin", "warden" };   // 숨은 왕이 부르는 특수 몹
        // KingGuardAtk, KingGroggy, KingCallEvery, KingCallMax, KingBombEvery, KingBombs, KingBombMax, KingRuneEvery → balance/balance.json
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
                if (MON[k.t].spells != null) { if (++k.grown % 2 == 0) { DropAura(S, k); Cast(S, src, k, NextSpell(k), ev); k.dsp++; } return; }   // 흑마법 왕: 숨은 채 2턴마다 주문
                if (++k.grown % KingCallEvery == 0 && S.cols.Sum(col => col.Count(m => m.noScrap && KingCalls.Contains(m.t))) < KingCallMax)
                {
                    var t = PickR(S, KingCalls); int o2 = SlotFor(S, t, false);
                    if (o2 >= 0) { var sm = Mk(t, S.stage, S); sm.noScrap = true; S.cols[o2].Add(sm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = t }); }
                }
            }
            else if (k.mode == 1)
            {
                if (--k.grown > 0) return;
                if (MON[k.t].spells != null ? k.hp * 3 <= k.max * 2 : k.hp * 2 <= k.max) { k.mode = 2; k.grown = 0; k.cd = k.every; if (MON[k.t].spells != null) NextPhase(S, src, k, ev); else ev.Add(new Ev { k = "phase2", c = src }); }
                else Rally(S, ev);
            }
            else
            {
                k.grown++; if (MON[k.t].spells != null) return;   // 흑마법 왕: 2·3페이즈는 주문서대로 (폭탄·룬 없음)
                if (k.grown % KingBombEvery == 0) for (int i = 0; i < KingBombs && S.cols.Sum(col => col.Count(m => m.t == "bomb")) < KingBombMax; i++)
                    { int o2 = SlotFor(S, "bomb", false, false); if (o2 < 0) break; var bm = Mk("bomb", S.stage, S); bm.noScrap = true; S.cols[o2].Add(bm); ev.Add(new Ev { k = "summon", c = o2, v = src, t = "bomb" }); }
                if (k.grown % KingRuneEvery == 0 && k.rune == 0) { k.rune = RuneRoll(S); ev.Add(new Ev { k = "kingrune", c = src, v = k.rune }); }
            }
        }
        static void SetHold(State S, int c) { if (S.hold == null || S.hold.Length < S.cols.Count) Array.Resize(ref S.hold, S.cols.Count); S.hold[c] = true; }

        public static bool Cleared(State S) => S.reinf.Count == 0 && S.cols.All(c => c.Count == 0);
        // 보스 층: 이번 처리에서 보스(Def.boss, 엘리트 아님)가 쓰러지고 판에 보스가 남지 않으면 남은 몹·증원을 보상 없이 치워 바로 층 끝 (사용자 2026-12-23). 뷰는 Sync가 남은 몹을 지운다
        static void BossClear(State S, List<Ev> ev)
        {
            if (!ev.Any(e => e.k == "kill" && e.t != null && MON.TryGetValue(e.t, out var d) && d.boss) || S.cols.Any(col => col.Any(m => MON[m.t].boss))) return;
            foreach (var col in S.cols) col.Clear(); S.reinf.Clear(); if (S.hold != null) Array.Clear(S.hold, 0, S.hold.Length);
        }

        // 시뮬레이션 미리보기 (design/relics-50.md 0-1): 상태를 복제해 실제 해결을 돌린 결과. 미리보기 = 결과
        public class Sim { public int[] dealt, splash; public bool[] kills, perfect; public int threat, block, hpLoss, enemyLoss; public bool parry; }   // enemyLoss = 적 턴에 실제로 잃는 체력 (강타·파갑은 방어로 절반만 막혀 threat − block 보다 클 수 있다)   // parry = 이번 배치로 퍼펙트 패링   // perfect = 그 열 맨 앞 적이 딱 맞게 죽는다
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
            if (!Cleared(T)) { int hp = T.hp; var en = ResolveEnemies(T); foreach (var e in en) { if (e.k == "hit") r.threat += e.v + e.b; if (e.k == "pparry") r.parry = true; } r.hpLoss = Math.Max(0, S.hp - T.hp); r.enemyLoss = Math.Max(0, hp - T.hp); }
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
        public static List<RelicDef> Offer(State S, int n = 3, double cost = 0)   // n: 큰 보물상자 5 (Core/Chest.cs). cost: 한 칸을 대가 유물로 바꿀 확률 (0이면 난수를 더 안 쓴다)
        {
            bool capped = BaseDice(S) >= DiceCap; int extra = S.relics.Sum(id => DiceGive.TryGetValue(id, out var g) ? g : 0);
            var pool = RELICS.Where(r => !IsCost(r) && !Has(S, r.id) && !S.tossed.Contains(r.id) && Act(S.stage) >= r.act && (r.cond == null || r.cond(S)) && !(DiceGive.TryGetValue(r.id, out var g) && (capped || extra + g > DiceGiveMax))).ToList(); var o = new List<RelicDef>();
            var owned = S.relics.Select(id => RELICS.Concat(UNIQUE).FirstOrDefault(x => x.id == id)?.tag).Where(t => t != null && t != "대응" && t != "성장" && t != "주사위" && t != "대가").ToList();
            var tags = new HashSet<string>(OfferPullTop > 0 ? owned.GroupBy(t => t).OrderByDescending(g => g.Count()).Take(OfferPullTop).Select(g => g.Key) : owned);   // 가장 많이 가진 태그 OfferPullTop개 쪽으로 (동률은 먼저 얻은 순)
            double rare = RareOdds(S.stage), leg = LegendOdds(S.stage);
            while (o.Count < n && pool.Count > 0)
            {
                double r = ORnd(S) * 100; int t = r < leg ? 2 : r < leg + rare ? 1 : 0;
                var tier = pool.Where(x => x.rar == t).ToList(); while (tier.Count == 0 && t > 0) { t--; tier = pool.Where(x => x.rar == t).ToList(); } if (tier.Count == 0) tier = pool;   // 바닥나면 한 등급 아래
                var near = tier.Where(x => tags.Contains(x.tag)).ToList(); if (near.Count > 0 && ORnd(S) < OfferPull) tier = near;
                var p = tier[(int)Math.Floor(ORnd(S) * tier.Count)]; o.Add(p); pool.Remove(p);
            }
            if (cost > 0 && o.Count > 0 && S.relics.Count(id => IsCost(Relic(id))) < CostMax)   // 대가 칸: 가장 낮은 등급 카드 한 장을 대가 유물로
            {
                var cp = RELICS.Where(r => IsCost(r) && !Has(S, r.id) && !S.tossed.Contains(r.id) && Act(S.stage) >= r.act && (r.cond == null || r.cond(S)) && !(DiceGive.TryGetValue(r.id, out var g) && (capped || extra + g > DiceGiveMax))).ToList();
                if (cp.Count > 0 && ORnd(S) < cost) { int lo = o.Min(x => x.rar), ix = o.FindLastIndex(x => x.rar == lo); o[ix] = cp[(int)Math.Floor(ORnd(S) * cp.Count)]; }
            }
            return o;
        }
        // 유물 재편 (2026-12-26, relic-redesign/plan.md): 주사위를 늘리는 유물은 런 전체 +2개까지만 제안. 끌림 = 가진 태그 쪽으로 기울 확률
        static readonly Dictionary<string, int> DiceGive = new Dictionary<string, int> { { "fourth", 1 }, { "shadow", 1 }, { "tiny", 1 }, { "bigdie", 1 }, { "oath", 2 }, { "stubborn", 1 }, { "fleshdie", 1 }, { "vowsilence", 1 } };
        public const int DiceGiveMax = 2;
        public static double OfferPull = .5; public static int OfferPullTop = 2;   // 50%·상위 2태그 (진행 중 정한 값, 사용자 확인 전)
        public static int Rarity(string id) => RELICS.Concat(UNIQUE).FirstOrDefault(r => r.id == id)?.rar ?? 0;
        public static readonly string[] RarityName = { "일반", "희귀", "전설", "고유" };
        // 첫 상점(0층)은 일반만, 뒤로는 층마다 조금씩 (사용자 2026-12-20): 희귀 5%+2%p/층 최대 35, 전설 1%+0.7%p/층 최대 12
        public static double RareOdds(int stage) => stage <= 0 ? 0 : Math.Min(35, 5 + 2.0 * (stage - 1));
        public static double LegendOdds(int stage) => stage <= 0 ? 0 : Math.Min(12, 1 + .7 * (stage - 1));
        public static void PickRelic(State S, string id) { S.relics.Add(id); CostPick(S, id); if (id == "grail") { S.max += 10; S.hp += 10; } if (id == "glasscannon") { S.max = Math.Max(1, S.max - 15); S.hp = Math.Min(S.hp, S.max); } }
        // 유물 교체: 고유 유물은 못 버린다. 버린 유물은 다시 제안되지 않는다 (성배 회복 반복 차단)
        public static bool SwapRelic(State S, string outId, string inId)
        {
            if (UNIQUE.Any(u => u.id == outId) || !S.relics.Remove(outId)) return false;
            S.tossed.Add(outId);
            if (outId == "grail") { S.max -= 10; S.hp = Math.Min(S.hp, S.max); } if (outId == "glasscannon") S.max += 15; CostDrop(S, outId);
            if (outId == "pouch") S.keep = 0; if (outId == "sandbag") S.carry = 0; if (outId == "loot") S.loot = 0; if (outId == "chase") S.chase = S.chaseNow = null; if (outId == "riposte") S.riposte = 0; if (outId == "hone") S.honeUp = 0; if (outId == "growcrown") S.crownUp = 0; S.rv.Remove(outId); S.rv.Remove(outId + ">");
            PickRelic(S, inId); return true;
        }
        public static int RestAmt(State S) => JsRound(S.max * (S.ember >= 6 ? .25 : .4));   // 불씨 6단계: 25%
        // 불씨 3단계: 보스가 체력 절반 아래로 처음 내려가면 곧바로 움직인다 (대기 1)
        public static void Kindle(State S, Mon m) { if (S.ember >= 3 && !m.kindled && MON[m.t].boss && m.hp * 2 <= m.max) { m.kindled = true; m.cd = Math.Min(m.cd, 1); } }
        public static int ActMend(State S) { if (S.hp <= 0) return 0; int h = Math.Min(S.max - S.hp, JsRound(S.max * (S.ember >= 4 ? ActHealEmber : ActHeal))); S.hp += h; return h; }   // 막 이동 회복 (ActHeal·ActHealEmber → balance/balance.json)
        public static void Rest(State S) { S.hp = Math.Min(S.max, S.hp + RestAmt(S)); }
        // 층 돌파 쇠조각(막마다 3.5×층 반올림, 보스층 포함)을 더하고 다음 층
        // 보유 유물 개수 제한 없음 (사용자 2026-12-21, 6칸 폐지): 가득 차는 일이 없어 교체 단계도 안 뜬다
        public static bool RelicFull(State S) => S.relics.Count >= RelicCap(S);
        public static int RelicCap(State S) => int.MaxValue;
        public static int BuildAct(State S) => Act(S.stage % 6 == 5 && S.shop != null ? S.stage + 1 : S.stage);   // 보스를 깬 뒤 상점은 다음 막 칸으로 (막간 보상)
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
        // 엘리트 (사용자 2026-12-21): 각 막 3층(2·8·14) 가운데 열에 엘리트 한 마리. 층을 다 치우면 보상 하나: 무작위 유물 / 스킬 최대 충전 +1 (완전 회복은 뺌, 사용자 2026-12-25)
        public static string EliteOf(int stage) { if (Endless(stage) || stage < 0 || stage >= STAGES.Length) return null; var b = STAGES[stage].boss; return b != null && MON[b].elite ? b : null; }
        public static bool EliteFloor(int stage) => EliteOf(stage) != null;
        public static List<RelicDef> EliteRewards(State S)
        {
            var o = new List<RelicDef> { ELITE_REWARDS[0] };
            if (ChargeCap(S) < ChargeMax) o.Add(ELITE_REWARDS[1]);   // 최대 충전이 이미 가득이면 한 장만
            return o;
        }
        public static readonly RelicDef[] ELITE_REWARDS =
        {
            new RelicDef { id = "elite_relic", name = "무작위 유물", desc = "유물 하나를 무작위로 얻는다. 층이 높을수록 희귀·전설이 잘 나온다", color = 0xb07be8 },
            new RelicDef { id = "elite_charge", name = "충전 확장", desc = "스킬 최대 충전 +1 (이번 런)", color = 0x6fb8e8 },
        };
        // 무작위 유물: 상점 제안과 같은 등급 확률·조건으로 하나 (제안 전용 시드를 쓴다). 줄 유물이 없으면 null
        public static string EliteRelic(State S) { var o = Offer(S); return o.Count > 0 ? o[0].id : null; }
        // 유물 외 보상 적용. elite_relic 은 연출 쪽이 EliteRelic → PickRelic/SwapRelic (가득 차면 버릴 유물 고르기)
        public static void EliteReward(State S, string id)
        {
            if (id == "elite_charge" && ChargeCap(S) < ChargeMax) S.chargeUp++;
        }
        // 층 돌파 쇠조각: 상점 전에 먼저 준다 (같은 층에 두 번 주지 않는다)
        public static void PayFloor(State S) { if (S.paidStage == S.stage) return; S.paidStage = S.stage; int f = ScrapFloor(S.stage); S.scrap += f; S.scrapFloor += f; }
        public static void NextStage(State S) { FxClear(S); PayFloor(S); S.shop = null; S.stage++; StartStage(S); }
    }
}
