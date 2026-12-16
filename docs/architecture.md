# 주사위 기사 Unity — 코드 구조 (technical contract)

Coordinator(Opus) 소유. 작업자는 자기 파일만 고치고, 다른 파일의 공개 API가 필요하면 이 문서의 계약을 따른다. 계약을 바꿔야 하면 바꾸지 말고 보고서에 적는다.

## 원칙
- **규칙은 `Core/Rules.cs`만** 바꾼다 (UnityEngine 의존 없음, coordinator 소유). 화면 코드는 `State`를 읽고, `Ev` 목록을 순서대로 연출로 재생할 뿐이다. 규칙을 화면에서 다시 계산하지 않는다 (예상 피해 = `Rules.ProjDmg`, 위협 = `Rules.Threat`, 칸 위력 = `Rules.PowerAt`).
- 주사위 눈은 **규칙 RNG가 정한다** (`Rules.StartTurn`/`Reroll`). 3D 주사위는 물리 시뮬레이션이 아니라 **키프레임 텀블**로 그 눈에 정확히 착지한다 (시드 재현·튜토리얼 강제 눈·테스트 일치 때문). 튜토리얼은 `S.dice[i].v`를 굴리기 전에 덮어써서 눈을 정한다.
- 씬은 비어 있고 `Boot`가 전부 코드로 만든다. 프리팹·에셋 참조 없음. 그림은 `Resources/Art/*.png`, 글꼴은 `Resources/Fonts/NotoSansKR-Regular.otf`.
- 연출은 코루틴 + `View/Tw.cs`. 히트스톱 금지 (사용자 결정). 카메라 흔들기는 작게.
- 매 프레임 할당 최소화: Update에서 `new`/LINQ 금지, 연출 시작 시점에만 할당.

## 좌표·정렬 규약
- 카메라: orthographic, size 5.4 → 화면 19.2 x 10.8 유닛, 원점 중앙, 카메라 z = -10. 1유닛 = 100px (1920x1080 기준).
- z 층 (작을수록 카메라에 가까움): 배경 10 · 보드/패널 0 · 몬스터 -0.1 · 3D 주사위 -1~-1.6 · 드래그 중 주사위 -3 · 팝업 숫자 -4 · 오버레이/튜토리얼 -6. 스프라이트는 ZWrite를 안 하지만 3D 주사위의 깊이에 가려지므로 **주사위 앞에 보여야 하는 건 z < -1.6**.
- sortingOrder: 배경 -100, 보드 0~19, 몬스터 20~39, 피드백 40~59, 파티클 60~69, HUD 70~89, 오버레이 100~, 튜토리얼 200~.
- 좌표값은 `View/Layout.cs` 한 곳에 상수로 (design/ui-structure.md 기준).

## 파일 소유
| 파일 | 소유 | 하는 일 |
|---|---|---|
| Core/Rules.cs | coordinator | 규칙 (웹판 1:1, RulesTest가 검증) |
| Editor/RulesTest.cs, BuildTools.cs, ArtImport.cs | coordinator | 테스트·빌드 |
| View/Tw.cs, Gfx.cs, Layout.cs, Pal.cs | coordinator | 공용 도구·상수 |
| View/Boot.cs, Game.cs | coordinator | 부팅, 게임 흐름 상태기계 (아래 API를 호출) |
| View/Dice3D.cs | W-dice | 3D 주사위 메시·텀블·잠금·드래그·드롭 판정 |
| View/BoardView.cs, MonsterView.cs | W-board | 타일·레인·공격 슬롯·몬스터 연출, Ev 재생 |
| Resources/Art/*.png, tools/art/* | W-board | 몬스터·기사 그림 (SVG → PNG) |
| View/Hud.cs, Overlays.cs | W-ui | 상단 바·플레이어 패널·버튼·툴팁·오버레이 화면 |
| View/Tutorial.cs, View/Sfx.cs | W-tut | 튜토리얼 스크립트, 합성 효과음 |
| View/Qa.cs | coordinator | -autoshot 연속 프레임 QA |

## Ev 종류 (Rules.cs)
dmg(c,v) armor(c) rune(c) runebreak(c) kill(c,t) split(c) charge · wave(v: 트리플 파동 캐릭터) echo(v: 메아리 종) — 이 둘 뒤에 오는 dmg/kill은 그 파동의 것
heal(c,v) hit(c,v=받은 피해,b=막은 양,t) hex(c) boom(c) summon(c,t) drop(c,t) freeze
연출 매핑은 design/presentation-bible.md 부록.

## 빨리 감기
공격·적 턴 연출 중 클릭(누르고 있기)하면 Game이 Time.timeScale = 2.5. 연출은 Time.deltaTime 기반이면 자동으로 빨라진다 (Tw가 그렇다). unscaledDeltaTime 쓰지 말 것 (UI 호버 애니메이션 제외).

## 화면 API 계약 (Game.cs가 부른다)
```csharp
// Dice3D (MonoBehaviour)
IEnumerator RollAll(State S, List<int> idx, bool first); // idx 주사위를 트레이로 던져 S.dice[i].v 눈으로 착지
void Sync(State S);                 // 잠금/저주/배치 상태 표시 갱신
event Action<int,int> OnPlace;      // (dieIndex, at) 드래그로 놓음 → Game이 S.dice[i].at 갱신 후 Sync 호출
event Action<int> OnToggleLock;     // 트레이 주사위 클릭
bool InputEnabled { set; }
IEnumerator FlyToTarget(int i, Vector3 world, float delay); // 공격 해결 때 주사위가 적에게 날아감
// at 판정: BoardView.SlotAt(Vector3 world) → 열 번호 / Rules.Def / Rules.Tray
// BoardView
void Build(State S);                // 층 시작: 레인·타일 생성
void Sync(State S);                 // 몬스터 위치·체력·카운트다운·예상 피해 표시 갱신 (애니메이션 없이 즉시)
int SlotAt(Vector3 world);          // 드롭 위치 → 열 번호(레인 기둥 전체가 판정) / Rules.Def / Rules.Tray(-1) / -99 없음
Vector3 SlotPos(int at, int k);     // 그 칸의 k번째 주사위 자리 (Layout.GridPos 기반, 방어칸 포함)
bool HoverInfo(Vector3 world, out string title, out string stats, out string desc, out string art); // 정보 카드용 (앞/뒷줄 몬스터, 증원 아이콘은 Hud)
Vector3 MonsterPos(int c);          // 그 레인 앞줄 몬스터 중심 (주사위 비행 목표)
void SetHover(int at);              // 드래그 중 강조 (-99 = 없음)
IEnumerator PlayPlayer(State S, List<Ev> ev);   // 플레이어 공격 해결 연출
IEnumerator PlayEnemies(State S, List<Ev> ev);  // 적 턴 연출 (예고 → 돌진 → 피격/방어)
IEnumerator FloorIntro(State S); IEnumerator FloorClear(State S);
// Hud
void Build(); void Sync(State S);   // HP·방어·위협·리롤 수·빙결 충전·유물·층/턴/증원
event Action OnReroll, OnEnd, OnFreeze, OnHelp;
IEnumerator Title(); IEnumerator PickRelic(List<RelicDef> offer, bool canRest, Action<string> done); // done(null)=휴식
IEnumerator GameOver(State S, bool win);
IEnumerator TurnBanner(State S);    // 턴 시작 띠 (짧게, 0.6초 이하)
void Deny(string what);             // "reroll"/"freeze"/"end": 버튼 흔들기+붉은 깜빡임
// BoardView 추가
void SetFreezeArmed(bool on);       // 빙결 예약 표시 (보드에 서리)
// Backdrop (static, W-board): static void Build(Transform world) — 던전 배경·비네트
// Tutorial
static bool Done;                    // PlayerPrefs "dk_tut_done"
bool BlocksKeys;                     // 튜토리얼 말풍선 중 단축키 막기
IEnumerator Run(Game g);             // 스크립트 튜토리얼 한 판 (g.S를 직접 구성, g.Floor()/g.Turn() 재사용 가능)
bool AllowPlace(int die, int at); bool AllowReroll();  // 단계별 허용 입력
void BeforeRoll(State S, List<int> idx);               // 리롤 직전 강제 눈 덮어쓰기
void OnChange(State S);                                // 배치·잠금이 바뀔 때 단계 진행 판정
// Sfx (MonoBehaviour on Game): void Play(string cue, float pitch = 1, float vol = 1)
// Qa (static): static bool Active — -autoshot 실행 중이면 Game.Start가 Flow를 직접 안 돌린다
```
Game 공개 멤버 (모두가 읽어도 됨): `Game.I`, `S`, `phase`, `board`, `dice`, `hud`, `tut`, `sfx`, `world`, `Place(i,at)`, `ToggleLock(i)`, `Reroll()`, `Freeze()`, `AfterChange()`, `Shake(amp,dur)`, `Floor()`, `Turn()`, `Resolve()`, `Run(seed)`.
