# 몹 배치 규칙 고치기 (말 → 명령)

배치 규칙은 `balance/balance.json` 의 `"place"` 구역에 있다. 손으로 고치지 말고 `python tools/bal.py …` 로 고치면 저장 → 검사 → `Balance.g.cs` 재생성까지 한 번에 된다. 고친 뒤 Unity 에서 컴파일 + RulesTest.

먼저 볼 것: `python tools/bal.py where <몹>` (나오는 층, 배치 규칙, 끼워 넣기, 누가 소환하는지). 한글 이름도 된다 (`where 오크`).

## 자주 쓰는 말과 명령

| 이렇게 말하면 | 명령 |
|---|---|
| 오크는 한 열에 하나만 | `place orc colMax 1` |
| 폭탄벌레는 겹쳐 세우지 마 | `place bomb noStack on` |
| 사제는 판에 둘까지만 | `place priest boardMax 2` |
| 저주술사·도둑·간수는 합쳐서 둘까지만 | `place hexer group disrupt boardMax 2` (셋 다 같은 group·boardMax) |
| 흑마법사는 빈 열에만, 하나씩만 | `place warlock alone on group dark boardMax 1` |
| 차원 균열은 가장자리 열에 | `place rift lane edge` |
| 북치기는 가운데로 | `place drummer lane center` |
| 거미 알은 뭉쳐서 / 박쥐는 흩어서 | `place egg lane near` / `place vampbat lane far` |
| 광전사는 앞 두 줄 안에서만 | `place berserker maxRow 2` |
| 사제는 저주술사 있는 열엔 서지 마 | `place priest avoid hexer` (여럿: `avoid hexer,thief`) |
| 쌍둥이는 붙어서 둘이 같이 | `place twin pair on lane near boardMax 2` |
| 6층(1막 보스)엔 오크가 한 전투에 한 마리만 | balance.json 그 층 줄에 `"once": ["orc"]` 를 넣고 `python tools/bal.py gen` (처음 판+증원 합쳐 1, 층별) |
| 13층에 "화약 고블린 양옆에 망령·그림자, 그 뒤에 쥐"처럼 미리 짠 배치를 세워 | balance.json 그 층 줄에 `"forms": ["화약 열쇠:wraith>rat\|keg\|shade>rat"]` 를 넣고 `python tools/bal.py gen`. 형식은 `이름:열\|열\|열` (표 밖에서는 그냥 `|`), 한 열 안은 앞에서 뒤로 `>`, 빈 열은 `-`, `oddeye*1` 은 짝수부터. 여러 줄이면 런마다 하나. 값은 층 예산에서 빠지고 나머지 열은 풀에서 앞줄 하나씩 |
| 그 규칙 빼 | `place orc -colMax` / 다 빼기 `place orc clear` |
| 처음 판엔 말고 증원으로만 | `set imp.reinfOnly true` |
| 앞에 누가 있어야 선다 (뒷줄형) | `set priest.back true` |
| 이끼 골렘을 1막 2~5층에 | `pool moss 1-2..1-5` (풀에 1장씩, 뽑힐 확률↑) |
| 2막 전체에서 빼 | `unpool moss 2-1..2-6 all` |
| 3층에 쥐떼 더 자주 | `stage 3 add rat 2` |
| 흑마법사 막마다 4·5층에만 하나씩 | `inject dark floors 0,0,0,1,1,0` |
| 흑마법사 2막부터만 | `inject dark acts 2,3,4,5` (모든 막: `inject dark acts -`) |
| 매 층 예산 밖으로 거미 알 하나 | `inject new eggs mobs egg floors 1,1,1,1,1,0` (지우기 `inject eggs rm`) |

층 쓰는 법: `7` = 7층, `3-2` = 3막 2층(14층), `2..5` = 2~5층, `2-1..2-5` = 2막 1~5층, `7,9,11` = 여러 층.

## 규칙 이름

| 규칙 | 뜻 |
|---|---|
| `colMax N` | 한 열에 이 종류 최대 N |
| `boardMax N` | 판 위 동시에 최대 N (group 이 있으면 그 묶음 합계). 자리가 없으면 증원 줄에서 다음 몹이 먼저 내려온다 |
| `group 이름` | boardMax 를 같이 세는 묶음 (예: dark, disrupt, support) |
| `alone on` | 빈 열에만 선다 |
| `noStack on` | 같은 종류 바로 뒤에 서지 않는다 |
| `lane edge/center/near/far/any` | 선호 열. 그런 열이 없으면 아무 데나 |
| `maxRow N` | N번째 줄보다 뒤에는 서지 않는다 |
| `avoid a,b` | 이 몹이 있는 열엔 서지 않는다 |
| `pair on` | 뽑히면 짝이 예산 밖으로 하나 더 (보통 `lane near`, `boardMax 2`) |
| 몬스터 표의 `back` | 처음 판에서 앞에 누가 있어야 선다 |
| 몬스터 표의 `reinfOnly` | 처음 판엔 없고 증원으로만 |

`inject` (예산 밖 끼워 넣기): `floors` 는 막 안 1~6층별 마리 수 6칸, `acts` 는 막 번호 (비우면 모든 막·무한 탑), `first`/`spacing` 은 증원 줄 몇 번째에 몇 칸 간격으로 끼우는지, `mobs` 가 여럿이면 층 번호로 번갈아.

## 지금 규칙 (2026-12-22)

- 예전 코드에 박혀 있던 것: 오크 열당 1, 폭탄 겹치지 않기, 흑마법사·흑마녀 빈 열·동시에 1 (dark), 흑마법 끼워 넣기 막마다 3·4층 1, 5층 2.
- 폴리싱: 사제 열당 1·판에 2 / 방해꾼(저주술사·도둑·간수·파쇄병·감시의 눈) 합쳐서 2 (disrupt) / 도발꾼 트롤 판에 1 / 방벽 석상 열당 1 / 폭탄·화약 고블린 흩어서.
- 새 기믹 몹: `where <id>` 로 확인 (moss beetle vampbat drummer berserker revenant specter egg rift twin).

순서 주의: 몬스터 줄과 풀 순서는 뽑기·무한 탑에 쓰이니 새 몹은 뒤에 붙인다 (`pool` 은 뒤에 붙인다).
