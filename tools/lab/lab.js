// Dice Knight 밸런스 랩: 왼쪽 게임(Unity 웹빌드), 오른쪽 표 값 편집. 값은 아티팩트 공유 DB(ov/<키>)에 있고 열어 둔 모두의 게임에 바로 들어간다.
// 키 = balance.json 경로 = 게임 Rules.LiveApply 키 (mon.orc.hp · stage.3.pool · char.knight.hp · curve.ActHpX · place.orc.colMax · inject.dark.floors)
// DB: ov/<키> {k,v,by,at} · log/<자동> {k,from,to,by,at} · chat/<자동> {t,k,v,by,at} · sets/<자동> {name,changes,by,at}. 사람 이름은 저장하지 않고 user.profiles 로 그때그때 찾는다.
// 빌드 폴더: builds/<id>/balance.json (기본값) · effective.json (RulesTest 가 쓰는 balance/effective.tsv 를 tools/lab/eff_json.py 로 바꾼 층별 실제 체력·공격, 없으면 실제 수치 칸을 숨김) · Build/ (게임)
{
const $ = s => document.querySelector(s);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const same = (a, b) => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
const ago = t => { const s = Math.max(0, (Date.now() - t) / 1000); return s < 60 ? '방금' : s < 3600 ? Math.floor(s / 60) + '분 전' : s < 86400 ? Math.floor(s / 3600) + '시간 전' : new Date(t).toLocaleDateString('ko-KR'); };
const hm = t => new Date(t).toLocaleTimeString('ko-KR', { hour: '2-digit', minute: '2-digit' });

// ───────────── 필드 이름 (한글) ─────────────
const MONF = {
  name: ['이름', 'str'], hp: ['기본 체력', 'int', '실제 체력 = 기본값 × 그 막의 일반 몹 체력 배수. 한 막 안에서는 층이 올라도 같고, 막이 오를 때만 커져요 (아래 실제 표)'], hp1: ['1막 체력 고정값', 'int', '0이 아니면 1막에서는 계산 없이 이 체력. 0 = 기본값 × 1막 배수'], hp2: ['2막 시작 체력', 'int', '0이 아니면 2막 첫 층(7층) 체력을 이 값으로 잡고, 그 뒤는 같은 비율로 커져요'],
  atk: ['기본 공격력', 'int', '실제 공격 = 기본값 × 그 막의 일반 몹 공격 배수 (보스·엘리트는 보스·엘리트 공격 배수). 한 막 안에서는 같아요'], atk2: ['2막부터 고정 공격', 'int', '0이 아니면 2막부터 배수 계산 대신 이 값 × 막별 고정 공격 배수'], atkL: ['3~5막 보스 공격 고정', 'int', '보스·엘리트만: 3~5막에서 계산 없이 이 공격력. 0 = 계산값'], every: ['공격 주기 (턴)', 'int', '이 턴 수마다 한 번 공격(행동)해요. 1 = 매 턴, 3 = 세 턴에 한 번'], cost: ['등장 비용', 'int', '층의 "몹 총량"에서 이 몹 한 마리가 차지하는 값. 클수록 같은 총량에서 덜 나와요'],
  armor: ['방어도', 'int', '맞을 때마다 피해를 이만큼 줄여요'], rune: ['룬 보호막', 'bool', '표시된 눈이 그 열에 있어야 피해'], heal: ['회복량', 'int', '행동할 때 다른 몹 체력을 이만큼 채워요'], back: ['뒷줄에서 시작', 'bool'], reinfOnly: ['증원으로만 나옴', 'bool'],
  hex: ['저주 (주사위 1로)', 'bool'], boom: ['자폭', 'bool'], boss: ['보스', 'bool'], elite: ['엘리트', 'bool'], split: ['쓰러지면 분열 → 몹', 'mob'], summon: ['소환하는 몹', 'mob'], summonMax: ['소환 최대 수', 'int'], summonLag: ['소환 지연 (턴)', 'int'],
  jinx: ['흑마법 (seal 리롤 봉인 / pair 페어 약화)', 'str'], ranged: ['뒷줄에서도 공격', 'bool'], lockDef: ['방어칸 잠금', 'bool'], tome: ['책장 (대마법사)', 'bool'], ban: ['금지된 눈', 'bool'], alt: ['공격·소환 번갈아', 'bool'],
  dodge: ['회피: 주사위 n개 이상 공격 피함', 'int'], guard: ['양옆 열 방어도 +', 'int'], grow: ['안 맞으면 공격 +', 'int'], maxFace: ['이 눈 초과가 섞이면 통과', 'int'], taunt: ['도발 (다른 열 피해 절반)', 'bool'], divine: ['천상의 보호막 (첫 피해 무효)', 'bool'],
  brittle: ['깨지는 갑옷', 'bool'], bind: ['가장 큰 주사위 잠금', 'bool'], royal: ['눈먼 왕', 'bool'], kguard: ['왕의 근위대', 'bool'], gold: ['황금 고블린', 'bool'], barb: ['가시: 되돌리는 피해', 'int'],
  regen: ['재생: 안 맞으면 체력 +', 'int'], tough: ['단단한 껍질: 이 미만 피해 튕김', 'int'], leech: ['흡혈', 'bool'], drum: ['북: 다른 적 공격 +', 'int'], enrage: ['분노 (절반 이하 공격 ×1.5)', 'bool'], undying: ['불사 (한 번 일어섬)', 'bool'],
  phase: ['무형 (대기 1일 때만 맞음)', 'bool'], hatch: ['부화 → 몹', 'mob'], portal: ['균열 (증원 두 배 빠름)', 'bool'], twin: ['쌍둥이', 'bool'], kin: ['기믹을 빌려 쓰는 몹', 'mob'], plates: ['겹방패 수', 'int'], sunder: ['파갑 (방어 절반까지만)', 'bool'], banner: ['군기 (한 방 피해 상한)', 'bool'], silence: ['침묵 (유물 잠재움)', 'bool'],
  desc: ['설명', 'text'],
};
// 몹 카드 묶음: 늘 보이는 칸
const MON_GROUPS = [['체력', [['hp', '기본값'], ['hp1', '1막 고정값'], ['hp2', '2막 시작']]], ['공격', [['atk', '기본값'], ['atk2', '2막부터 고정'], ['atkL', '3막 보스']]], ['행동', [['every', '몇 턴마다'], ['cost', '등장 비용']]], ['방어', [['armor', '방어도']]]];
const MON_CORE = ['hp', 'hp1', 'hp2', 'atk', 'atk2', 'atkL', 'every', 'cost', 'armor', 'rune', 'boss', 'elite', 'name', 'desc'];
const STF = {
  budget: ['몹 총량', 'int', '이 층에서 뽑는 몹들의 "등장 비용" 합계. 몹마다 등장 비용(보통 1~6)이 있어서, 합이 이 값에 닿을 때까지 몹 풀에서 뽑아요. 클수록 몹이 많아요'],
  start: ['처음 서 있는 몹', 'int', '전투 시작 때 판에 서 있는 마리 수. 뽑힌 나머지는 증원 줄에서 기다려요'],
  every: ['증원 간격 (턴)', 'int', '이 턴 수마다 증원 줄에서 몹이 한 번 내려와요 (한 번에 "몹이 서는 열 수"만큼)'],
  cols: ['판 열 수', 'int', '판의 세로줄 수. 열마다 내 공격칸이 하나'], rows: ['판 줄 수', 'int', '한 열에 앞뒤로 설 수 있는 몹 수'],
  wide: ['몹이 서는 열 수', 'int', '몹이 동시에 설 수 있는 열 수. 0 = 모든 열'],
  boss: ['보스·엘리트', 'mob', '이 층에 따로 나오는 보스나 엘리트. 몹 총량과 별개'],
  pool: ['몹 풀', 'mobs', '이 층에서 뽑을 몹 목록. 같은 몹을 여러 장 넣으면 더 자주 나와요'], once: ['한 전투에 한 번만', 'mobs', '이 몹은 이 층 전투에서 많아야 한 마리'] };
const CHF = { name: ['이름', 'str'], hp: ['체력', 'int'], dice: ['주사위 수', 'int'], rerolls: ['리롤 횟수', 'int'], pair: ['페어 배수', 'num'], triple: ['트리플 배수', 'num'], pierce: ['관통', 'bool'], storm: ['폭풍', 'bool'],
  skill: ['스킬', 'str'], charges: ['스킬 최대 충전', 'int'], chargeBy: ['충전 방식 (처치 / 퍼펙트)', 'cby'], recoil: ['퍼펙트 아닌 처치 자해', 'bool'], apen: ['방어도 관통', 'int'], rpen: ['룬 관통', 'int'], relic: ['고유 유물', 'str'], cost: ['해금 쇠조각', 'int'], line: ['한 줄 소개', 'str'], desc: ['설명', 'text'] };
const CH_GROUPS = [['기본', [['hp', '체력'], ['dice', '주사위'], ['rerolls', '리롤'], ['cost', '해금 값']]], ['족보', [['pair', '페어 ×'], ['triple', '트리플 ×']]], ['스킬', [['charges', '최대 충전'], ['chargeBy', '충전 방식']]], ['관통', [['apen', '방어도'], ['rpen', '룬']]]];
const PLF = { colMax: ['한 열에 최대', 'int0'], boardMax: ['판 위 동시 최대 (그룹 합계)', 'int0'], group: ['묶음 이름', 'str'], lane: ['선호 열', 'lane'], alone: ['빈 열에만', 'bool'], noStack: ['같은 종류 뒤에 안 섬', 'bool'], maxRow: ['이 줄보다 뒤에 안 섬 (1 = 맨 앞)', 'int0'], avoid: ['이 몹 있는 열 피함', 'mobs0'], pair: ['둘이 한 쌍', 'bool'], lateMax: ['3막부터 판 위 최대', 'int0', '3막부터 판 위 최대 대신 쓴다'], lateGroup: ['3막부터 같이 세는 묶음', 'str'] };
const LANES = { '': '아무 데나', edge: '가장자리', center: '가운데', near: '같은 종류 옆', far: '같은 종류와 떨어져' };
const INJF = { mobs: ['끼울 몹', 'mobs'], acts: ['막 (비우면 전부)', 'iarr'], floors: ['막 안 1~6층별 마리 수', 'arr6'], first: ['증원 줄 몇 번째부터', 'int'], spacing: ['몇 칸 간격', 'int'] };
const CON = {
  Act1HpF: '(안 씀) 옛 1막 층당 체력 +', Act1AtkF: '(안 씀) 옛 1막 층당 공격 +', ActHeal: '막 이동 회복 (최대 체력 비율)', ActHealEmber: '불씨 4단계+ 막 이동 회복', Act3Hp: '3막+ 체력 추가 (2막마다)', Act3Atk: '3막+ 공격 추가', Act3AtkF: '3막+ 층당 공격 추가', BossHp23: '2막+ 보스 체력 배수',
  NormHpX: '막별 일반 몹 체력 배수', NormAtkX: '막별 일반 몹 공격 배수', Act3HpX: '(안 씀) 옛 3막 층별 체력 배수', Act3AtkX: '(안 씀) 옛 3막 층별 공격 배수', ActAtkX: '무한 탑 보스·엘리트 공격 배수', EliteHp: '막별 엘리트 체력 배수', EliteAtk: '막별 엘리트 공격 배수', BossHp: '막별 보스 체력 배수', BossAtk: '막별 보스 공격 배수', AtkFixAdd: '막별 고정 공격 +', Act2Shift: '2막 곡선 시작 위치', Act2Slope: '2막 층당 곡선 기울기', HpBase: '2막+ 체력 곡선 기본', HpPerAct: '체력 곡선: 막당 +', HpPerFloor: '체력 곡선: 층 위치당 +',
  AtkBase: '2막+ 공격 곡선 기본', AtkPerAct: '공격 곡선: 막당 +', AtkPerFloor: '공격 곡선: 층 위치당 +', ActArmor: '막별 최소 방어도', ActHpX: '(안 씀) 옛 막별 체력 배수', BossHpX: '무한 탑 보스 체력 배수', MinDmgFrac: '막별 최소 피해 비율', QueueTick: '막별 증원 줄 단축', AtkFixMul: '막별 고정 공격 배수', ActFlat: '막별 고정 (1 = 고정 / 0 = 옛 층별 곡선, 테스트용)', EveryCut: '막별 공격 주기 단축 (3턴 이상 몹)', CapDefX: '막별 최대 방어 가정 배수 (최악 턴 테스트용)',
  EndlessBudget: '무한 탑 예산', EndlessHpX: '무한 탑 웨이브마다 체력 ×', EndlessBoss: '무한 탑 보스 순서',
  StraightMult: '스트레이트 배수', TwoPairMult: '투페어 배수', LongMult: '롱 스트레이트 배수', FullMult: '풀하우스 배수', FourMult: '포카드 배수', FiveMult: '파이브카드 배수',
  ScrapKill: '처치 쇠조각', ScrapBoss: '보스 쇠조각', ScrapMin: '정산 최소', PerfectCap: '퍼펙트 쇠조각 최대', SettleRate: '런 → 대장간 환산율', GoldChance: '황금 고블린 확률', GoldHit: '황금 고블린 맞을 때 쇠조각', FloorScrap: '층 돌파 쇠조각 (× 막 안 층 번호)', GoldBase: '황금 고블린 보너스 기본', GoldPerAct: '황금 고블린 보너스 막당 +',
  FaceCost: '대장간 눈 새기기 값 (눈별)', MarkCost: '각인 값', MarkUpCost: '각인 강화 값', BlueprintCost: '설계도 값',
  KingGuardAtk: '근위대 공격', KingGroggy: '근위대 전멸 뒤 비틀거림 (턴)', KingCallEvery: '특수 몹 부르기 주기', KingCallMax: '특수 몹 최대', KingBombEvery: '2페이즈 폭탄 주기', KingBombs: '폭탄 수', KingBombMax: '폭탄 최대', KingRuneEvery: '룬 보호막 주기',
  KillsPerCharge: '스킬 충전: 처치 몇 번에 1칸', MaxCharge: '스킬 최대 충전 (기본)', HealPct: '스킬 회복 (최대 체력 비율)', MonkHeal: '수도사 회복 (고정)',
  ShopReroll: '상점 다시 뽑기', PotionPrice: '물약 값', RelicPrice: '유물 값 (일반/희귀/전설)', DiePrice: '임시 주사위 값', ActMarkup: '막별 유물 값 +', CloverPrice: '네잎클로버 값', PotionPct: '물약 회복 (최대 체력 비율)', PotionPerAct: '물약 값 막마다 +', RunFaces: '런 시작 눈', RunFaceCost: '런 눈 강화 값 (눈별)', RelicSurcharge: '유물 추가 요금', SurchargeFrom: '추가 요금 시작 층',
  TiltAmp: '던지기 끝 명중 보정', LuckAmp: '행운 1당 보정 배율', LuckMax: '행운 상한', GaugeSec: '게이지 왕복 시간(초)', HitZone: '끝 명중 구간 폭',
  MimicPct: '미믹 확률', BigPct: '큰 상자 확률', MimicDmg: '미믹 피해', MimicScrap: '미믹 쇠조각',
  KegBlast: '화약 고블린 폭발 (기본 체력 ×)', BellStart: '종지기 자정 시계 시작', BellStart2: '종지기 2페이즈 시계', BellDmg: '타종 피해 (방어로 절반만)', BellP2Atk: '종지기 2페이즈 공격', BellRewind: '시계공 처치 시 되감기', BellSummonMax: '종지기 소환 최대', BellCapDiv: '종지기 2페이즈 한 턴 상한 (최대 체력 ÷)', MirrorCapDiv: '거울 군주 한 턴 상한 (최대 체력 ÷)',
  WardenFloor: '감시탑장 리롤로 줄어드는 대기 바닥', WardenGrow: '감시탑장 리롤 한 번에 다음 공격 +', WardenGrowMax: '감시탑장 리롤로 쌓이는 공격 상한', RiftStagger: '균열을 닫으면 군주 대기 +', RiftReopen: '균열이 다시 열릴 때까지 턴',
  FateK: '마지막 눈 공격 (눈 ×)', FateAdd1: '마지막 눈 1페이즈 공격 +', FateAdd2: '마지막 눈 2페이즈 공격 +', FateAdd3: '마지막 눈 3페이즈 공격 +', FateStart3: '마지막 눈 3페이즈 시작 눈', FateDoomDmg: '종말 피해 (방어로 절반만)', FateSummonMax: '마지막 눈 점쟁이 소환 최대',
};
// 곡선 낱값 묶음 (나머지는 '그 밖')
// 본편은 막별 숫자 하나 (사용자 2026-12-26 "막별곡선 사라지게해"): 안 쓰는 옛 곡선 칸은 숨기고, 무한 탑이 쓰는 곡선 칸은 무한 탑 아래에 보인다
const CURVE_HIDE = new Set(['Act1HpF', 'Act1AtkF', 'Act2Shift', 'Act2Slope', 'Act3HpX', 'Act3AtkX', 'ActHpX', 'ActFlat']);
const ENDLESS_CURVE = ['HpBase', 'HpPerAct', 'HpPerFloor', 'Act3Hp', 'BossHp23', 'AtkBase', 'AtkPerAct', 'AtkPerFloor', 'Act3Atk', 'Act3AtkF', 'BossHpX', 'ActAtkX'];
const CURVE_GROUPS = [['무한 탑 체력 곡선', ['Act1HpF', 'HpBase', 'HpPerAct', 'HpPerFloor', 'Act3Hp', 'BossHp23']], ['무한 탑 공격 곡선', ['Act1AtkF', 'AtkBase', 'AtkPerAct', 'AtkPerFloor', 'Act3Atk', 'Act3AtkF']], ['(안 씀) 옛 2막 곡선', ['Act2Shift', 'Act2Slope']], ['막 이동', ['ActHeal', 'ActHealEmber']]];
const CURVE_ARR_GROUPS = [['체력 · 막별', ['NormHpX', 'EliteHp', 'BossHp']], ['공격 · 막별', ['NormAtkX', 'EliteAtk', 'BossAtk', 'AtkFixAdd', 'AtkFixMul', 'MinDmgFrac']], ['방어 · 막별', ['ActArmor']], ['행동·증원 · 막별', ['EveryCut', 'QueueTick']], ['최악 턴 테스트용', ['CapDefX']]];
const SECN = { curve: '막별 배수', endless: '무한 탑', combo: '콤보 배수', scrap: '쇠조각', forge: '대장간', king: '눈먼 왕', player: '플레이어', shop: '상점', throw: '던지기', chest: '상자', boss45: '4·5막 엘리트·보스' };
const CATS = [['mon', '몬스터'], ['stage', '층 구성'], ['curve', '막별 배수'], ['place', '배치 규칙'], ['char', '캐릭터'], ['econ', '경제·상점'], ['misc', '전투·기타']];
const CAT_SECS = { curve: ['curve'], econ: ['scrap', 'shop', 'forge', 'player', 'chest'], misc: ['combo', 'king', 'boss45', 'throw', 'endless'] };
const arrLabels = (name, n) => n === 5 ? ['1막', '2막', '3막', '4막', '5막'] : n === 6 ? ['1층', '2층', '3층', '4층', '5층', '6층'] : n === 3 && name === 'RelicPrice' ? ['일반', '희귀', '전설'] : n === 3 && name !== 'RunFaces' ? ['1막', '2막', '3막'] : n === 7 ? ['0', '1', '2', '3', '4', '5', '6'].map(x => '눈 ' + x) : [...Array(n)].map((_, i) => String(i + 1));

// ───────────── 상태 ─────────────
let B = null, BUILD = null, builds = [], TH = null, EFF = null;
const ov = new Map();       // 공유 값 (DB)
const mine = new Map();     // 나만 시험 값 (이 탭, 새로 고치면 사라짐)
const applied = new Map();  // 게임에 마지막으로 보낸 문자열
const extra = new Set();    // 몹 카드에 펼쳐 둔 기믹 칸 (mon.id.f)
const undo = [];            // 내가 바꾼 것 {k, from}
let cat = 'mon', db = null, room = null, user = null, myId = null, unity = null, gameReady = false, myState = '', canWrite = true, inspK = null;
let votes = [], playFloors = new Set(), subOff = new Set(), propF = 'all', bulk = { open: false, kind: 'mon', mk: 'norm', act: 0, from: 1, to: 6, f: 'hp', op: 'mul', v: '1.2' };
let logs = [], chats = [], sets = [], peers = [], chatKey = null, lastChatSeen = 0, tab = 'edit';
const mf = { kind: 'all', act: 0, sort: 'list' };   // 몬스터 거르기
const names = new Map();

// ───────────── 키 → 기본값 ─────────────
const MON = () => B.mon, MID = id => B.mon.find(m => m.id === id);
const mname = id => (MID(id)?.name || id || '');
function baseOf(k) {
  const p = k.split('.');
  if (p[0] === 'mon') { const m = MID(p[1]); const t = MONF[p[2]]?.[1]; const v = m?.[p[2]]; return v ?? (t === 'bool' ? false : t === 'int' ? 0 : null); }
  if (p[0] === 'stage') { const s = B.stages[+p[1] - 1]; const v = s?.[p[2]]; return v ?? (p[2] === 'once' ? [] : null); }
  if (p[0] === 'char') { const c = B.chars.find(c => c.id === p[1]); const v = c?.[p[2]]; const t = CHF[p[2]]?.[1]; return v ?? (t === 'bool' ? false : t === 'int' ? (p[2] === 'dice' ? 3 : p[2] === 'charges' ? 1 : 0) : p[2] === 'chargeBy' ? 'kill' : null); }
  if (p[0] === 'place') { const r = B.place.rules[p[1]] || {}; const t = PLF[p[2]]?.[1]; const v = r[p[2]]; return v ?? (t === 'bool' ? false : t === 'int0' ? 0 : null); }
  if (p[0] === 'inject') { const d = B.place.inject.find(x => x.id === p[1]); return d?.[p[2]] ?? null; }
  return B[p[0]]?.[p[1]];
}
function helpOf(k) {
  const p = k.split('.');
  if (p[0] === 'mon') return MONF[p[2]]?.[2] || ''; if (p[0] === 'stage') return STF[p[2]]?.[2] || ''; if (p[0] === 'char') return CHF[p[2]]?.[2] || '';
  if (p[0] === 'place') return PLF[p[2]]?.[2] || ''; if (p[0] === 'inject') return '';
  return CURVE_HELP[p[1]] || noteOf(p[1]);
}
const CURVE_HELP = { EliteHp: '엘리트 체력에 그 막 내내 곱하는 값 하나', EliteAtk: '엘리트 공격에 그 막 내내 곱하는 값 하나', BossHp: '보스 체력에 그 막 내내 곱하는 값 하나', BossAtk: '보스 공격에 그 막 내내 곱하는 값 하나 (3막부터 "고정 공격"이 있는 보스는 그 값을 씀)', NormHpX: '일반 몹 체력에 그 막 내내 곱하는 값 하나. 막 안에서는 층이 올라도 그대로', NormAtkX: '일반 몹 공격에 그 막 내내 곱하는 값 하나 ("2막부터 고정 공격"이 있는 몹은 그 값을 씀)', ActHpX: '일반 몹 체력에 막마다 곱하는 값. 1.5 = 그 막 몹 체력 1.5배', BossHpX: '보스 체력에 막마다 곱하는 값', ActAtkX: '보스·엘리트 공격력에 막마다 곱하는 값', AtkFixMul: '"2막부터 고정 공격"이 있는 몹에 막마다 곱하는 값', AtkFixAdd: '"2막부터 고정 공격"에 막마다 더하는 값', ActArmor: '그 막 몹의 최소 방어도 (몹 방어도가 이보다 낮으면 이 값)', EveryCut: '3턴 이상 주기 몹의 공격 주기를 이만큼 줄여요 (최소 2턴)', QueueTick: '증원 간격을 이만큼 줄여요', MinDmgFrac: '방어해도 최소로 들어오는 피해 비율', ActFlat: '1 = 그 막 일반 몹은 층마다 같은 배수 (막 평균), 0 = 층마다 커짐' };
const shared = k => ov.has(k) ? ov.get(k).v : baseOf(k);
const eff = k => mine.has(k) ? mine.get(k) : shared(k);
const changed = k => ov.has(k) || mine.has(k);
const label = k => {
  const p = k.split('.');
  if (p[0] === 'mon') return mname(p[1]) + ' · ' + (MONF[p[2]]?.[0] || p[2]);
  if (p[0] === 'stage') return p[1] + '층 · ' + (STF[p[2]]?.[0] || p[2]);
  if (p[0] === 'char') return (B.chars.find(c => c.id === p[1])?.name || p[1]) + ' · ' + (CHF[p[2]]?.[0] || p[2]);
  if (p[0] === 'place') return mname(p[1]) + ' 배치 · ' + (PLF[p[2]]?.[0] || p[2]);
  if (p[0] === 'inject') return '끼워 넣기 ' + p[1] + ' · ' + (INJF[p[2]]?.[0] || p[2]);
  return (SECN[p[0]] || p[0]) + ' · ' + (CON[p[1]] || p[1]);
};
const show = v => v === null || v === undefined || v === '' ? '없음' : v === true ? '켬' : v === false ? '끔' : Array.isArray(v) ? (v.length ? v.map(x => typeof x === 'string' && MID(x) ? mname(x) : x).join(', ') : '없음') : typeof v === 'string' && MID(v) ? mname(v) : String(v);
const toGame = v => v === null || v === undefined ? '' : v === true ? 'true' : v === false ? 'false' : Array.isArray(v) ? v.join(',') : String(v);

// ───────────── 사람 ─────────────
const nm = id => id && id === myId ? '나' : (names.get(id) || '팀원');
async function resolveNames(ids) {
  ids = [...new Set(ids.filter(x => x && !names.has(x)))];
  if (!user || !ids.length) return;
  try { const ps = await user.profiles(ids); let any = false; for (const id of ids) { const n = ps?.[id]?.name; if (n) { names.set(id, n); any = true; } } if (any) { renderPeople(); patchRows(); if (tab !== 'edit') renderTab(); } } catch (e) {}
}

// ───────────── 썸네일 ─────────────
function thumb(key, size = 64, cls = 'th') {
  const at = TH?.at?.[key];
  if (!at) return `<span class="${cls} none" style="width:${size}px;height:${size}px">${esc((key.split('.')[1] || '?').slice(0, 1).toUpperCase())}</span>`;
  const s = size / TH.cell;
  return `<span class="${cls}" style="width:${size}px;height:${size}px;background-size:${TH.w * s}px ${TH.h * s}px;background-position:-${at[0] * s}px -${at[1] * s}px" aria-hidden="true"></span>`;
}

// ───────────── 칸 그리기 ─────────────
const fid = k => 'f_' + k.replace(/[^\w]/g, '_');
function ctl(k, t) {
  const v = eff(k), id = fid(k);
  if (t === 'bool') return `<input type="checkbox" id="${id}" data-k="${esc(k)}" data-t="bool" ${v ? 'checked' : ''} aria-label="${esc(label(k))}">`;
  if (t === 'mob') return `<select id="${id}" data-k="${esc(k)}" data-t="mob" aria-label="${esc(label(k))}"><option value="">없음</option>${MON().map(m => `<option value="${esc(m.id)}" ${v === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('')}</select>`;
  if (t === 'cby') return `<select id="${id}" data-k="${esc(k)}" data-t="lane" aria-label="${esc(label(k))}">${[['kill', '처치'], ['perfect', '퍼펙트']].map(([a, b]) => `<option value="${a}" ${(v || 'kill') === a ? 'selected' : ''}>${b}</option>`).join('')}</select>`;
  if (t === 'lane') return `<select id="${id}" data-k="${esc(k)}" data-t="lane" aria-label="${esc(label(k))}">${Object.entries(LANES).map(([a, b]) => `<option value="${a}" ${(v || '') === a ? 'selected' : ''}>${b}</option>`).join('')}</select>`;
  if (t === 'str') return `<input type="text" class="wide" id="${id}" data-k="${esc(k)}" data-t="str" value="${esc(v ?? '')}" aria-label="${esc(label(k))}">`;
  if (t === 'text' || t === 'mobs' || t === 'mobs0' || t === 'iarr' || t === 'arr' || t === 'arr6' || t === 'sarr') return '';
  return `<input type="text" inputmode="decimal" id="${id}" data-k="${esc(k)}" data-t="${t}" value="${esc(v ?? '')}" aria-label="${esc(label(k))}">`;
}
function wide(k, t, name) {
  const v = eff(k);
  if (t === 'text') return `<textarea data-k="${esc(k)}" data-t="text" aria-label="${esc(label(k))}">${esc(v ?? '')}</textarea>`;
  if (t === 'mobs' || t === 'mobs0') return `<div class="chips" data-k="${esc(k)}" data-t="${t}">${(v || []).map((x, i) => `<span class="chip">${thumb('mon.' + x, 24, 'ti')}${esc(mname(x))}<button type="button" data-rm="${i}" aria-label="${esc(mname(x))} 빼기">×</button></span>`).join('')}<select data-addmob aria-label="몹 넣기"><option value="">+ 몹 넣기</option>${MON().map(m => `<option value="${esc(m.id)}">${esc(m.name)}</option>`).join('')}</select></div>`;
  if (t === 'iarr') return `<div class="arr"><label>쉼표로<input type="text" data-k="${esc(k)}" data-t="iarr" value="${esc((v || []).join(','))}"></label></div>`;
  if (t === 'arr' || t === 'arr6' || t === 'sarr') {
    const L = arrLabels(name, (v || []).length);
    return `<div class="arr" data-k="${esc(k)}" data-t="${t}">${(v || []).map((x, i) => `<label><span>${esc(L[i])}</span>${t === 'sarr' ? `<select data-i="${i}">${MON().filter(m => m.boss).map(m => `<option value="${esc(m.id)}" ${x === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('')}</select>` : `<input type="text" inputmode="decimal" data-i="${i}" value="${esc(x)}">`}</label>`).join('')}</div>`;
  }
  return '';
}
// 긴 한 줄 (찾기 결과, 기믹, 텍스트)
function row(k, t, help, name, lab) {
  return `<div class="row" data-row="${esc(k)}"><div class="lab">${esc(lab || label(k).split(' · ').pop())}${help ? `<small>${esc(help)}</small>` : ''}</div><div class="ctl">${ctl(k, t)}</div>${wide(k, t, name)}</div>`;
}
// 작은 숫자 칸 (묶음 안)
function cell(k, t, lab, help) {
  return `<label class="cell" data-row="${esc(k)}" title="${esc(help || label(k))}"><span class="cl">${esc(lab)}</span><span class="ctl">${ctl(k, t)}</span><i class="was"></i></label>`;
}
function tog(k, lab) { return `<label class="tg" data-row="${esc(k)}"><span class="ctl">${ctl(k, 'bool')}</span><span>${esc(lab)}</span></label>`; }
const grp = (title, inner, cls = '') => `<div class="grp ${cls}"><h5>${esc(title)}</h5><div class="cells">${inner}</div></div>`;
const constType = (sec, n) => { const v = B[sec][n]; return Array.isArray(v) ? (typeof v[0] === 'string' ? 'sarr' : 'arr') : 'num'; };
const noteOf = n => B.notes?.[n] ? [].concat(B.notes[n]).join(' ') : '';
const chgCount = pre => [...new Set([...ov.keys(), ...mine.keys()])].filter(k => k.startsWith(pre)).length;
const usedOn = id => B.stages.map((s, i) => s.pool.includes(id) || s.boss === id ? i + 1 : 0).filter(Boolean);
const actsOf = id => [...new Set(usedOn(id).map(f => Math.floor((f - 1) / 6) + 1))];
const badge = n => n ? `<span class="badge">${n}</span>` : '';

// ───────────── 막별 실제 수치 (effective.tsv, 바꾼 기본값만큼 비례 추정) ─────────────
function realRow(m) {
  if (!EFF?.[m.id]) return '';
  const pre = 'mon.' + m.id + '.', acts = actsOf(m.id);
  const rat = f => { const b = baseOf(pre + f), v = eff(pre + f); return b > 0 && v !== b ? v / b : 1; };
  const curveChg = [...ov.keys(), ...mine.keys()].some(k => k.startsWith('curve.'));
  const cols = [0, 1, 2].map(a => {
    const fl = EFF[m.id].filter(r => r.f > a * 6 && r.f <= a * 6 + 6); if (!fl.length) return { h: '', a: '' };
    const rh = a === 0 && baseOf(pre + 'hp1') > 0 ? rat('hp1') : a >= 1 && baseOf(pre + 'hp2') > 0 ? rat('hp2') : rat('hp');
    const ra = a >= 2 && baseOf(pre + 'atkL') > 0 && (m.boss || m.elite) ? rat('atkL') : a >= 1 && baseOf(pre + 'atk2') > 0 && !m.boss && !m.elite ? rat('atk2') : rat('atk');
    const rg = (xs, r) => { const lo = Math.round(Math.min(...xs) * r), hi = Math.round(Math.max(...xs) * r); return lo === hi ? String(lo) : lo + '–' + hi; };
    return { h: rg(fl.map(r => r.hp), rh), a: rg(fl.map(r => r.atk), ra), est: rh !== 1 || ra !== 1, on: acts.includes(a + 1) };
  });
  const td = (c, x) => `<td class="${c.on ? 'on' : ''} ${c.est ? 'est' : ''}">${c.est ? '≈' : ''}${esc(x)}</td>`;
  return `<table class="real"><thead><tr><th>실제${curveChg ? '<b title="곡선이 바뀌어 이 칸은 예전 곡선 기준">*</b>' : ''}</th>${['1막', '2막', '3막'].map((x, a) => `<th class="${cols[a].on ? 'on' : ''}">${x}</th>`).join('')}</tr></thead>
    <tbody><tr><th>체력</th>${cols.map(c => td(c, c.h)).join('')}</tr><tr><th>공격</th>${cols.map(c => td(c, c.a)).join('')}</tr></tbody></table>`;
}

// ───────────── 지금 층 (게임 아래) ─────────────
const fp = { follow: true, floor: 1 };
function ratiosAt(m, a) {
  const pre = 'mon.' + m.id + '.', rat = f => { const b = baseOf(pre + f), v = eff(pre + f); return b > 0 && v !== b ? v / b : 1; };
  return [a === 0 && baseOf(pre + 'hp1') > 0 ? rat('hp1') : a >= 1 && baseOf(pre + 'hp2') > 0 ? rat('hp2') : rat('hp'),
    a >= 2 && baseOf(pre + 'atkL') > 0 && (m.boss || m.elite) ? rat('atkL') : a >= 1 && baseOf(pre + 'atk2') > 0 && !m.boss && !m.elite ? rat('atk2') : rat('atk')];
}
function realAt(id, fl) {
  const m = MID(id), r = EFF?.[id]?.find(x => x.f === fl); if (!m || !r) return null;
  const [rh, ra] = ratiosAt(m, Math.floor((fl - 1) / 6));
  return { hp: Math.round(r.hp * rh), atk: Math.round(r.atk * ra), est: rh !== 1 || ra !== 1 };
}
function fbox(k, t, lab, extra, wideCtl) {
  return `<div class="fb" data-row="${esc(k)}"><div class="ft">${esc(lab)}</div><div class="fc ctl">${ctl(k, t)}</div><i class="was"></i><p class="fh">${esc(helpOf(k))}</p>${extra ? `<p class="fx">${extra}</p>` : ''}</div>`;
}
function actCell(name, a, lab) {
  const k = 'curve.' + name, v = eff(k); if (!Array.isArray(v) || v.length <= a) return '';
  return `<div class="fb sm" data-row="${esc(k)}"><div class="ft">${esc(lab)}</div><div class="fc arr one" data-k="${esc(k)}" data-t="arr"><input type="text" inputmode="decimal" data-i="${a}" value="${esc(v[a])}" aria-label="${esc(lab)}"></div><p class="fh">${esc(CURVE_HELP[name] || '')}</p></div>`;
}
// ───────────── 일괄 수정 ─────────────
const BULK_MF = [['hp', '기본 체력'], ['atk', '기본 공격력'], ['every', '공격 주기'], ['cost', '등장 비용'], ['armor', '방어도'], ['hp2', '2막 시작 체력'], ['atk2', '2막부터 고정 공격']];
const BULK_SF = [['budget', '몹 총량'], ['start', '처음 서 있는 몹'], ['every', '증원 간격'], ['wide', '몹이 서는 열 수'], ['cols', '판 열 수'], ['rows', '판 줄 수']];
function bulkTargets() {
  if (bulk.kind === 'mon') return MON().filter(m => { const pre = 'mon.' + m.id + '.', b = eff(pre + 'boss'), e = eff(pre + 'elite');
    if (bulk.mk === 'norm' && (b || e)) return false; if (bulk.mk === 'elite' && !e) return false; if (bulk.mk === 'boss' && !b) return false;
    return !bulk.act || actsOf(m.id).includes(bulk.act); }).map(m => ({ k: 'mon.' + m.id + '.' + bulk.f, name: m.name, id: m.id }));
  const out = []; for (let f = Math.max(1, +bulk.from); f <= Math.min(B.stages.length, +bulk.to); f++) out.push({ k: 'stage.' + f + '.' + bulk.f, name: f + '층' }); return out;
}
function bulkNew(v) {
  const x = +bulk.v; if (isNaN(x) || typeof v !== 'number') return v;
  let n = bulk.op === 'mul' ? v * x : bulk.op === 'add' ? v + x : x; n = Math.round(n);
  const minV = ['every', 'cols', 'rows'].includes(bulk.f) ? 1 : 0; return Math.max(minV, n);
}
function bulkPlan() { return bulkTargets().map(t => ({ ...t, from: eff(t.k), to: bulkNew(eff(t.k)) })).filter(t => typeof t.from === 'number' && t.from !== t.to && !(bulk.kind === 'mon' && t.from === 0 && bulk.op !== 'set')); }
function renderBulk() {
  const el = $('#bulk'); el.hidden = !bulk.open; $('#bulkbtn')?.classList.toggle('on', bulk.open); if (!bulk.open) return;
  const fs = bulk.kind === 'mon' ? BULK_MF : BULK_SF; if (!fs.some(f => f[0] === bulk.f)) bulk.f = fs[0][0];
  const P = bulkPlan(), opt = (arr, v) => arr.map(([a, b]) => `<option value="${a}" ${String(v) === String(a) ? 'selected' : ''}>${esc(b)}</option>`).join('');
  const keep = el.contains(document.activeElement) ? document.activeElement.id : null;
  el.innerHTML = `<div class="bh"><b>일괄 수정</b><small>여러 몹이나 여러 층을 한 번에 바꿔요. 되돌리기 한 번이면 전부 돌아가요.</small><button type="button" class="sm" id="bulkx" aria-label="닫기">닫기</button></div>
    <div class="brow"><label>대상<select id="bk">${opt([['mon', '몬스터'], ['stage', '층']], bulk.kind)}</select></label>
    ${bulk.kind === 'mon' ? `<label>종류<select id="bmk">${opt([['all', '전체'], ['norm', '일반'], ['elite', '엘리트'], ['boss', '보스']], bulk.mk)}</select></label><label>나오는 막<select id="bact">${opt([[0, '모든 막'], [1, '1막'], [2, '2막'], [3, '3막']], bulk.act)}</select></label>`
      : `<label>층<span class="rng"><input id="bfrom" type="text" inputmode="numeric" value="${esc(bulk.from)}">~<input id="bto" type="text" inputmode="numeric" value="${esc(bulk.to)}"></span></label><span class="qk">${[1, 2, 3, 4, 5].map(a => `<button type="button" class="sm" data-bact="${a}">${a}막</button>`).join('')}</span>`}</div>
    <div class="brow"><label>항목<select id="bf">${opt(fs, bulk.f)}</select></label><label>방법<select id="bop">${opt([['mul', '× 곱하기'], ['add', '+ 더하기 (빼려면 -)'], ['set', '= 이 값으로']], bulk.op)}</select></label><label>값<input id="bv" type="text" inputmode="decimal" value="${esc(bulk.v)}"></label>
      <button type="button" id="bulkgo" class="pri" ${P.length ? '' : 'disabled'}>${P.length}개 바꾸기</button></div>
    <div class="bprev">${P.length ? P.slice(0, 40).map(t => `<span>${bulk.kind === 'mon' ? thumb('mon.' + t.id, 20, 'ti') : ''}${esc(t.name)} <s>${t.from}</s>→<b>${t.to}</b></span>`).join('') + (P.length > 40 ? `<span>외 ${P.length - 40}개</span>` : '') : '<span class="empty">바뀌는 값이 없어요 (반올림하면 그대로이거나 0인 값).</span>'}</div>`;
  if (keep) { const k = $('#' + keep); if (k) { k.focus(); if (k.setSelectionRange && k.type === 'text') k.setSelectionRange(k.value.length, k.value.length); } }
}
function bulkApply() {
  const P = bulkPlan(); if (!P.length) return;
  const g = P.map(t => ({ k: t.k, from: t.from })); for (const t of P) commit(t.k, t.to, true);
  undo.push({ g }); if (undo.length > 100) undo.shift(); patchRows();
  toast(`일괄 수정: ${P.length}개 바꿨어요`, false, ['되돌리기', doUndo]);
}

// 게임과 같은 뽑기: 남은 총량 안에 드는 풀 카드 중 하나를 고르게 뽑고 비용만큼 뺀다 (짝·끼워 넣기 제외)
function simCount(pool, once, budget) {
  const c = pool.map(x => +eff('mon.' + x + '.cost') || 0); if (!pool.length) return 0; let tot = 0;
  for (let r = 0; r < 300; r++) { let b = budget, n = 0; const used = new Set();
    for (;;) { const o = []; for (let i = 0; i < pool.length; i++) if (c[i] <= b && !(once.includes(pool[i]) && used.has(pool[i]))) o.push(i);
      if (!o.length || n > 200) break; const i = o[Math.floor(Math.random() * o.length)]; b -= c[i]; n++; used.add(pool[i]); if (c[i] <= 0 && n > 60) break; }
    tot += n; }
  return Math.round(tot / 300);
}
function renderFloorHead() {
  const h = $('#fhead .gs'); if (!h) return;
  const g = myState && myState !== 'hub' ? +myState.split('|')[0] : 0;
  h.textContent = !myState ? '게임 여는 중' : myState === 'hub' ? '게임: 대기실' : '게임: ' + g + '층' + (g !== fp.floor ? ' (다른 층을 보는 중)' : '');
}
function renderFloor() {
  const el = $('#floor'); if (!B || !el) return;
  const fl = fp.floor, i = fl - 1, a = Math.floor(i / 6), pre = 'stage.' + fl + '.';
  if (!B.stages[i]) { el.innerHTML = ''; return; }
  const num = f => +eff(pre + f) || 0;
  const pool = eff(pre + 'pool') || [], once = eff(pre + 'once') || [], cnt = {}; for (const x of pool) cnt[x] = (cnt[x] || 0) + 1;
  const costs = pool.map(x => +eff('mon.' + x + '.cost') || 0).filter(c => c > 0), avg = costs.length ? costs.reduce((s, c) => s + c, 0) / costs.length : 0;
  const estN = simCount(pool, once, num('budget')), startN = Math.min(num('start'), estN), wave = num('wide') || num('cols'), left = Math.max(0, estN - startN);
  const waves = wave ? Math.ceil(left / wave) : 0, boss = eff(pre + 'boss'), br = boss ? realAt(boss, fl) : null;
  const ids = Object.keys(cnt), n = pool.length;
  const rows = ids.map(id => {
    const r = realAt(id, fl), p = 'mon.' + id + '.';
    return `<tr><td class="mn"><button type="button" class="lnk" data-go="${esc(p + 'hp')}" title="몬스터 카드로">${thumb('mon.' + id, 36, 'ti')}<b>${esc(mname(id))}</b></button></td>
      <td class="pc"><button type="button" class="sm" data-padj="${esc(id)}:-1" aria-label="${esc(mname(id))} 한 장 빼기">−</button><b>${cnt[id]}</b><button type="button" class="sm" data-padj="${esc(id)}:1" aria-label="${esc(mname(id))} 한 장 더">+</button></td>
      <td class="pct">${Math.round(100 * cnt[id] / n)}%</td>
      <td>${cell(p + 'cost', 'int', '', MONF.cost[2])}</td>
      <td class="rv ${r?.est ? 'est' : ''}">${r ? (r.est ? '≈' : '') + r.hp : '–'}</td><td class="rv ${r?.est ? 'est' : ''}">${r ? (r.est ? '≈' : '') + r.atk : '–'}</td>
      <td>${cell(p + 'hp', 'int', '', MONF.hp[2])}</td><td>${cell(p + 'atk', 'int', '', MONF.atk[2])}</td><td>${cell(p + 'every', 'int', '', MONF.every[2])}</td>
      <td><button type="button" class="sm ${once.includes(id) ? 'on' : ''}" data-once="${esc(id)}" title="${esc(STF.once[2])}">${once.includes(id) ? '한 번만' : '여러 번'}</button></td></tr>`;
  }).join('');
  const html = `<div id="fhead"><b class="ttl">지금 층</b><button type="button" class="sm" data-fstep="-1" aria-label="이전 층">◀</button><span class="big">${fl}층</span><button type="button" class="sm" data-fstep="1" aria-label="다음 층">▶</button>
      <span class="sub">${a + 1}막 ${i % 6 + 1}층${boss ? ' · ' + (MID(boss)?.boss ? '보스' : '엘리트') + ' 층' : ''}</span>${badge(chgCount(pre))}
      <button type="button" id="ffollow" class="sm ${fp.follow ? 'on' : ''}" aria-pressed="${fp.follow}">${fp.follow ? '● 게임 층 따라가는 중' : '○ 게임 층 따라가기'}</button><span class="gs"></span></div>
    <div class="frs"><b>고친 값으로 이 층 다시</b><button type="button" class="pri" data-restart="start" title="이 층에 들어올 때의 체력·스킬·유물로">층 처음 상태로</button><button type="button" data-restart="now" title="지금 체력·스킬 충전·유물을 그대로 가져가서">지금 체력·유물 그대로</button><small>내 턴(주사위 놓는 중)에만 돼요. 몹은 지금 표 값으로 다시 뽑아요.</small></div>
    <div class="fsum">이 층은 몹 <b>약 ${estN}마리</b> (몹 총량 ${num('budget')} · 몹 평균 등장 비용 ${avg ? avg.toFixed(1) : '–'}). ${left ? `처음 <b>${startN}마리</b>가 서 있고, 나머지 <b>${left}마리</b>는 ${num('every')}턴마다 ${wave}마리씩 내려와서 <b>${waves * num('every')}턴쯤</b> 다 나와요.` : `<b>${startN}마리</b>가 처음부터 다 서 있어요 (증원 없음).`}${boss ? ` 여기에 ${esc(mname(boss))}${br ? ` (체력 ${br.hp} · 공격 ${br.atk})` : ''}가 따로 나와요.` : ''}</div>
    <div class="fgrid">${fbox(pre + 'budget', 'int', STF.budget[0], `지금 → 몹 약 ${estN}마리`)}${fbox(pre + 'start', 'int', STF.start[0], `나머지 ${left}마리는 증원 줄`)}${fbox(pre + 'every', 'int', STF.every[0], waves ? `증원 ${waves}번 → ${waves * num('every')}턴쯤 다 나옴` : '증원 없음')}
      ${fbox(pre + 'cols', 'int', STF.cols[0])}${fbox(pre + 'rows', 'int', STF.rows[0])}${fbox(pre + 'wide', 'int', STF.wide[0], num('wide') ? '' : '지금: 모든 열')}
      <div class="fb wide2" data-row="${esc(pre + 'boss')}"><div class="ft">${esc(STF.boss[0])}</div><div class="fc ctl">${boss ? thumb('mon.' + boss, 32, 'ti') : ''}${ctl(pre + 'boss', 'mob')}</div><p class="fh">${esc(STF.boss[2])}</p></div></div>
    <h4 class="mt">나오는 몹 · 몹 풀 ${n}장 <small>장수가 많을수록 자주 뽑혀요. 실제 체력·공격은 이 층 기준${EFF ? '' : ' (이 빌드는 실제 수치 표가 없어요)'}</small></h4>
    <div class="ftab"><table class="fmob"><thead><tr><th>몹</th><th>장수</th><th>뽑힐 확률</th><th>등장 비용</th><th>체력<small>이 층 실제</small></th><th>공격<small>이 층 실제</small></th><th>체력<small>기본값</small></th><th>공격<small>기본값</small></th><th>몇 턴마다</th><th>이 층에서</th></tr></thead><tbody>${rows || '<tr><td colspan="10" class="empty">몹 풀이 비었어요</td></tr>'}</tbody></table></div>
    <div class="add"><select data-addpool aria-label="몹 풀에 몹 넣기"><option value="">+ 이 층 몹 풀에 몹 넣기</option>${MON().filter(m => !m.boss).map(m => `<option value="${esc(m.id)}">${esc(m.name)}</option>`).join('')}</select></div>${injHtml(i, a)}
    <h4 class="mt">${a + 1}막 전체 배수 <small>이 값은 ${a + 1}막 모든 층에 같이 들어가요</small></h4>
    <div class="fgrid">${actCell('NormHpX', a, '일반 몹 체력 배수')}${actCell('EliteHp', a, '엘리트 체력 배수')}${actCell('BossHp', a, '보스 체력 배수')}${actCell('NormAtkX', a, '일반 몹 공격 배수')}${actCell('EliteAtk', a, '엘리트 공격 배수')}${actCell('BossAtk', a, '보스 공격 배수')}${actCell('AtkFixMul', a, '고정 공격 배수')}${actCell('ActArmor', a, '최소 방어도')}${actCell('EveryCut', a, '공격 주기 단축')}${actCell('QueueTick', a, '증원 간격 단축')}</div>`;
  el.innerHTML = html; renderFloorHead(); patchRows();
}
// 예산 밖 끼워 넣기(place.inject: 흑마법사·흑마녀 등)는 몹 풀이 아니라 배치 규칙에 있어서 층 패널에 따로 보여 준다 (사용자 2026-12-26 "1막 3층 흑마법사가 랩에 없음")
function injHtml(i, a) {
  const L = (B.place?.inject || []).map(d => { const fl = eff('inject.' + d.id + '.floors') ?? d.floors, ac = eff('inject.' + d.id + '.acts') ?? d.acts, mobs = eff('inject.' + d.id + '.mobs') ?? d.mobs;
    const c = !fl || fl.length < 6 || (ac && ac.length && !ac.includes(a + 1)) ? 0 : fl[i % 6]; return c ? { d, c, mobs } : null; }).filter(Boolean);
  if (!L.length) return '';
  return `<h4 class="mt">몹 풀 밖에서 더 나오는 몹 <small>몹 총량과 따로 증원 줄에 끼워 넣어요. 수정은 배치 규칙 탭의 끼워 넣기에서</small></h4><div class="fsum">` + L.map(x => `${(x.mobs || []).map(id => thumb('mon.' + id, 28, 'ti') + '<b>' + esc(mname(id)) + '</b>').join(' · ')} 중 <b>${x.c}마리</b> (층마다 번갈아) <button type="button" class="sm lnk" data-go="${esc('inject.' + x.d.id + '.floors')}">끼워 넣기 규칙으로</button>`).join('<br>') + '</div>';
}
function renderFloorSoft() { if ($('#floor').contains(document.activeElement)) patchRows(); else renderFloor(); }

// ───────────── 카테고리별 화면 ─────────────
const gimsOf = m => { const pre = 'mon.' + m.id + '.'; return Object.keys(MONF).filter(f => !MON_CORE.includes(f) && (extra.has(pre + f) || ((v => v !== null && v !== false && v !== 0 && v !== '')(eff(pre + f))))); };
function monCard(m) {
  const pre = 'mon.' + m.id + '.', n = chgCount(pre), g = gimsOf(m), u = usedOn(m.id);
  const kind = eff(pre + 'boss') ? '보스' : eff(pre + 'elite') ? '엘리트' : '';
  const rest = Object.keys(MONF).filter(f => !MON_CORE.includes(f) && !g.includes(f));
  const groups = MON_GROUPS.map(([t, fs]) => grp(t, fs.filter(([f]) => f !== 'atkL' || kind || eff(pre + f) || changed(pre + f)).map(([f, l]) => cell(pre + f, 'int', l, MONF[f][2])).join('') + (t === '방어' ? tog(pre + 'rune', '룬') : ''))).join('');
  return `<article class="card mc ${n ? 'hot' : ''}" data-card="${esc(pre)}">
    <header>${thumb('mon.' + m.id)}<div class="nm"><b>${esc(eff(pre + 'name') || m.name)}</b>${kind ? `<span class="tag inv">${kind}</span>` : ''}<small>${esc(m.id)} · ${u.length ? actsOf(m.id).map(a => a + '막').join(' ') + ' · ' + u.length + '개 층' : '층에 안 나옴'}</small>
      <div class="gl">${g.map(f => `<button type="button" class="tag" data-go="${esc(pre + f)}">${esc(MONF[f][0].split(' (')[0].split(':')[0])}${(v => v === true ? '' : ' ' + show(v))(eff(pre + f))}</button>`).join('')}</div></div>${badge(n)}</header>
    <div class="grps">${groups}</div>${realRow(m)}
    <details class="more" data-dk="${esc(pre)}more"><summary>기믹 ${g.length}개 · 설명 · 보스/엘리트</summary><div class="body">
      <div class="tgs">${tog(pre + 'boss', '보스')}${tog(pre + 'elite', '엘리트')}</div>
      ${g.map(f => row(pre + f, MONF[f][1], MONF[f][2])).join('')}
      <div class="add"><select data-addf="${esc(pre)}" aria-label="기믹 칸 추가"><option value="">+ 기믹·속성 더하기</option>${rest.map(f => `<option value="${f}">${esc(MONF[f][0])}</option>`).join('')}</select></div>
      ${row(pre + 'name', 'str')}${row(pre + 'desc', 'text')}
      <p class="note">나오는 층: ${u.length ? u.join(', ') : '없음'}${B.place.rules[m.id] ? ' · <button type="button" class="lnk" data-place="' + esc(m.id) + '">배치 규칙 보기</button>' : ''}</p></div></details></article>`;
}
function monView() {
  let list = MON().filter(m => {
    const pre = 'mon.' + m.id + '.', b = eff(pre + 'boss'), e = eff(pre + 'elite');
    if (mf.kind === 'norm' && (b || e)) return false; if (mf.kind === 'elite' && !e) return false; if (mf.kind === 'boss' && !b) return false;
    if (mf.kind === 'chg' && !chgCount(pre)) return false;
    return !mf.act || actsOf(m.id).includes(mf.act);
  });
  const sk = { hp: m => -eff('mon.' + m.id + '.hp'), atk: m => -eff('mon.' + m.id + '.atk'), every: m => eff('mon.' + m.id + '.every'), name: m => eff('mon.' + m.id + '.name') || m.name }[mf.sort];
  if (sk) list = [...list].sort((a, b) => { const x = sk(a), y = sk(b); return typeof x === 'string' ? x.localeCompare(y, 'ko') : x - y; });
  const seg = (k, arr) => `<div class="seg" role="group">${arr.map(([v, t]) => `<button type="button" data-mf="${k}:${v}" class="${String(mf[k]) === String(v) ? 'on' : ''}">${t}</button>`).join('')}</div>`;
  return `<div class="filters">${seg('kind', [['all', '전체'], ['norm', '일반'], ['elite', '엘리트'], ['boss', '보스'], ['chg', '바뀐 것']])}${seg('act', [[0, '모든 막'], [1, '1막'], [2, '2막'], [3, '3막']])}
    <label class="sortl">정렬 <select id="msort"><option value="list" ${mf.sort === 'list' ? 'selected' : ''}>표 순서</option><option value="name" ${mf.sort === 'name' ? 'selected' : ''}>이름</option><option value="hp" ${mf.sort === 'hp' ? 'selected' : ''}>체력 높은</option><option value="atk" ${mf.sort === 'atk' ? 'selected' : ''}>공격 높은</option><option value="every" ${mf.sort === 'every' ? 'selected' : ''}>빠른 행동</option></select></label></div>
    <p class="count">${list.length}마리</p><div class="grid">${list.map(monCard).join('')}</div>`;
}
function stageView() {
  let h = '<div class="legend"><b>몹 총량</b> 몹들의 등장 비용 합 (클수록 몹이 많음) · <b>처음 몹</b> 시작할 때 판에 선 마리 · <b>증원 턴</b> 몇 턴마다 증원이 내려오는지 · <b>열·줄</b> 판 크기 · <b>서는 열</b> 몹이 설 수 있는 열 수 (0 = 전부). 층 번호를 누르면 게임 아래 "지금 층"에서 자세히 보고 고쳐요.</div>';
  for (let a = 0; a < B.stages.length / 6; a++) {
    h += `<section class="act"><h3>${a + 1}막</h3><div class="sh"><span>층</span><span>보스·엘리트</span><span>몹 총량</span><span>처음 몹</span><span>증원 턴</span><span>열</span><span>줄</span><span>서는 열</span></div>`;
    for (let i = a * 6; i < a * 6 + 6 && i < B.stages.length; i++) {
      const pre = 'stage.' + (i + 1) + '.', n = chgCount(pre), pool = eff(pre + 'pool') || [];
      const cnt = {}; for (const x of pool) cnt[x] = (cnt[x] || 0) + 1;
      h += `<div class="srow card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><div class="sr"><button type="button" class="fl" data-showfloor="${i + 1}" title="게임 아래에서 이 층 자세히">${i + 1}<small>${i % 6 + 1}층 ▸</small></button>
        <span data-row="${esc(pre + 'boss')}" class="cell bs"><span class="ctl">${ctl(pre + 'boss', 'mob')}</span></span>
        ${['budget', 'start', 'every', 'cols', 'rows', 'wide'].map(f => `<span class="cell" data-row="${esc(pre + f)}" title="${esc(STF[f][0])}"><span class="ctl">${ctl(pre + f, 'int')}</span><i class="was"></i></span>`).join('')}</div>
        <details class="pool" data-dk="${esc(pre)}pool"><summary><span class="pt">몹 풀 ${pool.length}장</span>${Object.entries(cnt).map(([x, c]) => `<span class="pm" title="${esc(mname(x))}">${thumb('mon.' + x, 28, 'ti')}${c > 1 ? `<i>${c}</i>` : ''}</span>`).join('')}${badge(n)}</summary>
          <div class="body">${row(pre + 'pool', 'mobs')}${row(pre + 'once', 'mobs')}</div></details></div>`;
    }
    h += '</section>';
  }
  return h;
}
function charCard(c) {
  const pre = 'char.' + c.id + '.', n = chgCount(pre);
  return `<article class="card mc ${n ? 'hot' : ''}" data-card="${esc(pre)}"><header>${thumb('char.' + c.id)}<div class="nm"><b>${esc(eff(pre + 'name') || c.name)}</b><small>${esc(c.id)} · 스킬 ${esc(eff(pre + 'skill') || '없음')}</small></div>${badge(n)}</header>
    <div class="grps">${CH_GROUPS.map(([t, fs]) => grp(t, fs.map(([f, l]) => cell(pre + f, CHF[f][1], l)).join('') + (t === '관통' ? tog(pre + 'pierce', '관통') + tog(pre + 'storm', '폭풍') + tog(pre + 'recoil', '자해') : ''))).join('')}</div>
    <details class="more" data-dk="${esc(pre)}more"><summary>이름 · 스킬 · 고유 유물 · 소개</summary><div class="body">${['name', 'skill', 'relic', 'line', 'desc'].map(f => row(pre + f, CHF[f][1])).join('')}</div></details></article>`;
}
const PLS = { colMax: v => '열당 ' + v, boardMax: v => '판 위 ' + v, group: v => '묶음 ' + v, lane: v => LANES[v] || v, alone: () => '빈 열만', noStack: () => '안 쌓임', maxRow: v => v + '줄까지', avoid: v => show(v) + ' 피함', pair: () => '한 쌍', lateMax: v => '3막+ 판 위 ' + v, lateGroup: v => '3막+ 묶음 ' + v };
function placeView() {
  const ids = [...new Set([...Object.keys(B.place.rules), ...[...ov.keys(), ...mine.keys(), ...extra].filter(k => k.startsWith('place.')).map(k => k.split('.')[1])])];
  return `<p class="note">몹이 어느 열·줄에 설지. 빈 칸 = 제한 없음. 묶음 이름이 같은 몹은 판 위 최대를 함께 센다.</p>
    <div class="ph"><span>열당</span><span>판 위</span><span>3막+<br>판 위</span><span>묶음</span><span>3막+<br>묶음</span><span>선호 열</span><span>줄 제한</span></div>`
    + ids.map(id => {
      const pre = 'place.' + id + '.', n = chgCount(pre);
      return `<div class="prow card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><div class="pr">${thumb('mon.' + id, 40)}<b>${esc(mname(id))}</b>
        ${['colMax', 'boardMax', 'lateMax'].map(f => `<span class="cell" data-row="${esc(pre + f)}" title="${esc(PLF[f][0])}"><span class="ctl">${ctl(pre + f, 'int0')}</span><i class="was"></i></span>`).join('')}
        ${['group', 'lateGroup'].map(f => `<span class="cell s" data-row="${esc(pre + f)}" title="${esc(PLF[f][0])}"><span class="ctl">${ctl(pre + f, 'str')}</span></span>`).join('')}
        <span class="cell s" data-row="${esc(pre + 'lane')}"><span class="ctl">${ctl(pre + 'lane', 'lane')}</span></span>
        <span class="cell" data-row="${esc(pre + 'maxRow')}" title="${esc(PLF.maxRow[0])}"><span class="ctl">${ctl(pre + 'maxRow', 'int0')}</span><i class="was"></i></span>${badge(n)}</div>
        <div class="tgs">${tog(pre + 'alone', '빈 열에만')}${tog(pre + 'noStack', '같은 종류 뒤에 안 섬')}${tog(pre + 'pair', '둘이 한 쌍')}</div>
        <details class="more" data-dk="${esc(pre)}av"><summary>피하는 몹: ${esc(show(eff(pre + 'avoid')))}</summary><div class="body">${row(pre + 'avoid', 'mobs0')}</div></details></div>`;
    }).join('')
    + `<div class="add"><select id="addplace" aria-label="규칙 넣을 몹"><option value="">+ 다른 몹에 배치 규칙 넣기</option>${MON().filter(m => !ids.includes(m.id)).map(m => `<option value="${esc(m.id)}">${esc(m.name)}</option>`).join('')}</select></div>`
    + `<h3>예산 밖 끼워 넣기</h3><p class="note">층 예산과 따로, 정해 둔 몹을 증원 줄에 끼운다.</p>` + B.place.inject.map(d => `<div class="card"><h4>${esc(d.id)}</h4><div class="body">${Object.entries(INJF).map(([f, x]) => row('inject.' + d.id + '.' + f, x[1])).join('')}</div></div>`).join('');
}
// 낱값은 묶음 칸, 배열은 같은 길이끼리 한 표
function secView(sec, only) {
  const keys = only || Object.keys(B[sec]).filter(n => sec !== 'curve' || !(CURVE_HIDE.has(n) || ENDLESS_CURVE.includes(n)));
  const arrs = keys.filter(n => Array.isArray(B[sec][n])), nums = keys.filter(n => !Array.isArray(B[sec][n]));
  let h = '';
  const groups = sec === 'curve' ? CURVE_GROUPS.map(([t, ns]) => [t, ns.filter(n => nums.includes(n))]) : [];
  const left = nums.filter(n => !groups.some(g => g[1].includes(n)));
  if (left.length) groups.push([sec === 'curve' ? '그 밖' : '값', left]);
  if (groups.some(g => g[1].length)) h += `<div class="grps wide">${groups.filter(g => g[1].length).map(([t, ns]) => grp(t, ns.map(n => cell(sec + '.' + n, constType(sec, n), CON[n] || n, noteOf(n))).join(''), 'big')).join('')}</div>`;
  // 배열: 곡선은 체력·공격 등으로 묶고, 묶음 안에서 같은 길이끼리 한 표
  const ag = sec === 'curve' ? CURVE_ARR_GROUPS.map(([t, ns]) => [t, ns.filter(n => arrs.includes(n))]) : [];
  const rest = arrs.filter(n => !ag.some(g => g[1].includes(n))); if (rest.length) ag.push([sec === 'curve' ? (only ? '무한 탑 보스 · 막별' : '그 밖 · 막별') : '', rest]);
  for (const [title, list] of ag) {
    if (!list.length) continue;
    if (title) h += `<h4 class="mt">${esc(title)}</h4>`;
    const byLen = {}; for (const n of list) (byLen[B[sec][n].length] = byLen[B[sec][n].length] || []).push(n);
    for (const [len, ns] of Object.entries(byLen)) {
      const L = arrLabels(ns[0], +len), mixed = ns.some(n => arrLabels(n, +len).join() !== L.join());
      h += `<table class="mat"><colgroup><col class="c0">${'<col>'.repeat(+len)}</colgroup><thead><tr><th></th>${mixed ? '<th colspan="' + len + '"></th>' : L.map(x => `<th>${esc(x)}</th>`).join('')}</tr></thead>`
        + ns.map(n => { const k = sec + '.' + n, t = constType(sec, n), v = eff(k) || [];
          return `<tbody class="mrow" data-row="${esc(k)}"><tr class="arr" data-k="${esc(k)}" data-t="${t}"><th>${esc(CON[n] || n)}${noteOf(n) ? `<small>${esc(noteOf(n))}</small>` : ''}</th>${v.map((x, i) => `<td>${t === 'sarr' ? `<select data-i="${i}" aria-label="${esc(label(k))} ${i + 1}">${MON().filter(m => m.boss).map(m => `<option value="${esc(m.id)}" ${x === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('')}</select>` : `<input type="text" inputmode="decimal" data-i="${i}" value="${esc(x)}" aria-label="${esc(label(k))} ${esc(arrLabels(n, v.length)[i])}">`}</td>`).join('')}</tr></tbody>`; }).join('') + '</table>';
    }
  }
  return h;
}

function renderList() {
  if (!B) return;
  const q = $('#q').value.trim().toLowerCase(); let h = '';
  if (q) {
    const keys = allKeys().filter(([k]) => (label(k) + ' ' + k).toLowerCase().includes(q)).slice(0, 80);
    h = `<h3>찾은 칸 ${keys.length}개</h3>` + (keys.length ? keys.map(([k, t, help, name]) => row(k, t, help, name).replace('<div class="lab">', `<div class="lab"><small>${esc(label(k).split(' · ').slice(0, -1).join(' · '))}</small>`)).join('') : '<p class="empty">없어요. 다른 말로 찾아보세요.</p>');
  } else if (cat === 'mon') h = monView();
  else if (cat === 'stage') h = stageView();
  else if (cat === 'char') h = `<div class="grid">${B.chars.map(charCard).join('')}</div>`;
  else if (cat === 'place') h = placeView();
  else h = CAT_SECS[cat].map(sec => `<h3>${esc(SECN[sec])}</h3>${secView(sec)}${sec === 'endless' ? `<h4 class="mt">무한 탑 기준 곡선 (본편엔 안 씀)</h4>${secView('curve', ENDLESS_CURVE.filter(n => n in B.curve))}` : ''}`).join('');
  const open = [...document.querySelectorAll('#list details[open][data-dk]')].map(d => d.dataset.dk);
  $('#list').innerHTML = h;
  for (const c of open) document.querySelector(`#list details[data-dk="${CSS.escape(c)}"]`)?.setAttribute('open', '');
  patchRows();
}
function allKeys() {
  const r = [];
  for (const m of B.mon) for (const [f, d] of Object.entries(MONF)) r.push(['mon.' + m.id + '.' + f, d[1], d[2]]);
  B.stages.forEach((s, i) => { for (const [f, d] of Object.entries(STF)) r.push(['stage.' + (i + 1) + '.' + f, d[1], d[2]]); });
  for (const c of B.chars) for (const [f, d] of Object.entries(CHF)) r.push(['char.' + c.id + '.' + f, d[1], d[2]]);
  for (const id of Object.keys(B.place.rules)) for (const [f, d] of Object.entries(PLF)) r.push(['place.' + id + '.' + f, d[1]]);
  for (const sec of Object.keys(SECN)) for (const n of Object.keys(B[sec] || {})) r.push([sec + '.' + n, constType(sec, n), noteOf(n), n]);
  return r;
}
// 값·강조만 제자리에서 고친다 (입력 중인 칸은 건드리지 않음)
function patchRows() {
  const act = document.activeElement;
  for (const el of document.querySelectorAll('#list [data-row], #floor [data-row]')) {
    const k = el.dataset.row, v = eff(k), o = ov.get(k), m = mine.has(k);
    el.classList.toggle('chg', !!o && !m); el.classList.toggle('mine', m);
    el.classList.toggle('seen', peers.some(p => !p.isMe && p.presence?.k === k));
    const inp = el.querySelector('.ctl [data-k]');
    if (inp && inp !== act) { if (inp.type === 'checkbox') inp.checked = !!v; else inp.value = v ?? ''; }
    const ta = el.querySelector('textarea[data-k]'); if (ta && ta !== act) ta.value = v ?? '';
    const ar = el.querySelector('.arr[data-k]'); if (ar) ar.querySelectorAll('[data-i]').forEach(x => { if (x !== act) x.value = (v || [])[+x.dataset.i] ?? ''; });
    const ai = el.querySelector('.arr input[data-k]'); if (ai && ai !== act) ai.value = (v || []).join(',');
    const ch = el.querySelector('.chips[data-k]'); if (ch && !ch.contains(act)) { const t = ch.dataset.t; const tmp = document.createElement('div'); tmp.innerHTML = wide(k, t); ch.replaceWith(tmp.firstElementChild); }
    const w = el.querySelector('.was'); if (w) w.textContent = o || m ? show(baseOf(k)) : '';
  }
  const n = new Set([...ov.keys(), ...mine.keys()]).size; $('#nchg').textContent = n || ''; $('#nchg').classList.toggle('z', !n);
  $('#undo').disabled = !undo.length;
  renderInsp();
}
// 아래 띠: 지금 고르는 칸의 기본값·누가 바꿨나·보는 사람·버튼
function renderInsp() {
  const el = $('#insp'), k = inspK;
  if (!k || !B) { el.innerHTML = '<span class="dim">칸을 누르면 여기서 기본값, 누가 바꿨는지, 같이 보는 사람을 보여 줘요.</span>'; return; }
  const o = ov.get(k), m = mine.has(k), eyes = peers.filter(p => !p.isMe && p.presence?.k === k).map(p => nm(p.by || p.presence?.u));
  el.innerHTML = `<div class="il"><b>${esc(label(k))}</b>${helpOf(k) ? `<small class="hp">${esc(helpOf(k))}</small>` : ''}<span>지금 <em>${esc(show(eff(k)))}</em> · 기본 ${esc(show(baseOf(k)))}${o ? ` · ${esc(nm(o.by))} ${esc(ago(o.at))}` : ''}${m ? ' · <u>나만 시험 중</u>' : ''}${eyes.length ? ` · ${esc(eyes.join(', '))} 보는 중` : ''}</span></div>
    <div class="ib">${o || m ? `<button type="button" data-reset="${esc(k)}">기본값으로</button>` : ''}<button type="button" data-talk="${esc(k)}">말하기</button><button type="button" data-bugk="${esc(k)}">버그·요청</button><button type="button" data-look="${esc(k)}">여기 봐</button><button type="button" data-hist="${esc(k)}">기록</button></div>`;
  resolveNames([o?.by].filter(Boolean));
}

// ───────────── 고치기 ─────────────
function parse(t, raw, k) {
  if (t === 'bool') return !!raw;
  if (t === 'str' || t === 'text') return raw === '' ? null : raw;
  if (t === 'mob' || t === 'lane') return raw || null;
  if (t === 'iarr') return raw.trim() === '' ? [] : raw.split(',').map(x => { const n = Math.round(+x.trim()); if (!isFinite(n)) throw 0; return n; });
  const s = String(raw).trim();
  if (s === '' && (t === 'int0')) return null;
  const n = Number(s); if (s === '' || !isFinite(n)) throw 0;
  const b = baseOf(k);
  return t === 'int' || t === 'int0' || (Number.isInteger(b) && typeof b === 'number' && !/\./.test(s) && k.startsWith('mon.')) ? Math.round(n) : n;
}
const chains = new Map();
const queue = (k, f) => { const p = (chains.get(k) || Promise.resolve()).then(f, f); chains.set(k, p.catch(() => {})); return p; };
async function commit(k, v, noUndo) {
  const from = eff(k);
  if (same(from, v)) return;
  if (!noUndo) { undo.push({ k, from }); if (undo.length > 100) undo.shift(); }
  if ($('#sandbox').checked || !db || !canWrite) {
    if (same(v, shared(k))) mine.delete(k); else mine.set(k, v);
    if (!db || !canWrite) toast(db ? '공유 값을 쓸 권한이 없어 내 게임에만 넣었어요' : '공유 저장소에 연결되지 않아 내 게임에만 넣었어요', true);
    afterChange(); return;
  }
  mine.delete(k);
  const isBase = same(v, baseOf(k)), now = Date.now(), prev = ov.get(k);
  if (isBase) ov.delete(k); else ov.set(k, { k, v, by: myId, at: now });   // 바로 보이게 (DB 확인 전)
  afterChange();
  try {
    await queue(k, () => isBase ? db.doc('ov/' + k).delete() : db.doc('ov/' + k).set({ k, v, by: myId, at: now }));
    db.collection('log').add({ k, from, to: v, by: myId, at: now }).catch(() => {});
  } catch (e) {
    if (prev) ov.set(k, prev); else ov.delete(k);
    if (e?.code === 'invalid_argument' || e?.code === 'permission_denied') { canWrite = false; toast('공유 값을 쓸 권한이 없어요. 아티팩트 주인에게 편집 권한을 받아야 해요. 지금은 내 게임에만 넣었어요.', true); mine.set(k, v); }
    else if (e?.code === 'quota_exceeded') toast('저장 공간이 다 찼어요: ' + (e.message || ''), true);
    else toast('저장 실패: ' + (e?.message || e), true);
    afterChange();
  }
}
function withShared(f) { const sb = $('#sandbox').checked; $('#sandbox').checked = false; try { f(); } finally { $('#sandbox').checked = sb; } }
function afterChange() { patchRows(); pushToGame(); if (tab === 'changed') renderChanged(); refreshCards(); renderFloorSoft(); }
// 카드 머리 배지·강조만 다시
function refreshCards() {
  for (const d of document.querySelectorAll('#list [data-card]')) {
    const pre = d.dataset.card, n = chgCount(pre); d.classList.toggle('hot', !!n);
    const host = d.querySelector('header,.pr,.sr ~ details summary') || d; let b = host.querySelector(':scope > .badge');
    if (n && !b) { b = document.createElement('span'); b.className = 'badge'; host.appendChild(b); }
    if (b) { if (n) b.textContent = n; else b.remove(); }
  }
}

// ───────────── 게임 ─────────────
function pushToGame() {
  if (!unity || !gameReady) return;
  const keys = new Set([...ov.keys(), ...mine.keys(), ...applied.keys()]), lines = [];
  for (const k of keys) {
    const s = toGame(eff(k));
    if (applied.get(k) !== s) { lines.push(k + '=' + s); if (!ov.has(k) && !mine.has(k)) applied.delete(k); else applied.set(k, s); }
  }
  if (lines.length) try { unity.SendMessage('DKLive', 'Apply', lines.join('\n')); } catch (e) { toast('게임에 넣지 못함: ' + e, true); }
}
window.dkLive = {
  ready() { gameReady = true; applied.clear(); pushToGame(); },
  state(s) {
    myState = s; const p = s.split('|'); if (s !== 'hub' && +p[0]) playFloors.add(+p[0]);
    const ch = B?.chars.find(c => c.id === p[1])?.name || p[1];
    $('#gstate').textContent = s === 'hub' ? '대기실' : `${p[0]}층 · ${ch} · 체력 ${p[2]} · ${p[3]}턴`;
    if (s !== 'hub' && fp.follow && +p[0] !== fp.floor && +p[0] <= (B?.stages.length || 0)) { fp.floor = +p[0]; renderFloor(); } else renderFloorHead();
    room?.presence({ st: s }).catch(() => {});
  },
  result(s) { if (s.startsWith('R|')) { clearTimeout(rsT); const w = s.slice(2); if (w === 'ok') toast('이 층을 고친 값으로 처음부터 다시 해요'); else toast('다시 하지 못했어요: ' + w, true); return; }
    const [n, bad] = s.split('|'); if (bad) toast('게임이 모르는 키: ' + bad, true); else if (+n) flashGame(n); },
};
let flashT = 0, rsT = 0;
// 이 층 다시: now = 지금 체력·충전·유물 그대로, start = 층에 들어올 때 상태 (게임 Game.LiveRestart, 내 턴에만)
function restartFloor(mode) {
  if (!unity || !gameReady) { toast('게임이 아직 안 열렸어요', true); return; }
  if (!myState || myState === 'hub') { toast('전투 중일 때만 돼요', true); return; }
  pushToGame();
  try { unity.SendMessage('DKLive', 'Restart', mode); } catch (e) { toast('게임에 보내지 못함: ' + e, true); return; }
  clearTimeout(rsT); rsT = setTimeout(() => toast('이 빌드는 "이 층 다시"를 몰라요. 새 빌드가 필요해요.', true), 2000);
}
function flashGame(n) { const e = $('#applied'); e.textContent = '게임에 ' + n + '개 들어감'; e.classList.add('on'); clearTimeout(flashT); flashT = setTimeout(() => e.classList.remove('on'), 1800); }
function loadScript(src) { return new Promise((ok, no) => { const s = document.createElement('script'); s.src = src; s.onload = ok; s.onerror = () => no(new Error(src + ' 못 불러옴')); document.body.appendChild(s); }); }
async function startGame() {
  const base = 'builds/' + BUILD.id + '/Build/';
  // 키보드: Unity 웹빌드는 창 전체의 키 입력을 가져가 막는다 (WebGLInput.captureAllKeyboardInput). 그러면 랩의 글자 칸에 영문·숫자가 안 쳐진다.
  // 지금부터 window·document 에 붙는 키 리스너(= Unity 것)는 입력 칸에서 친 키를 받지 않게 감싼다. 랩 자신의 리스너는 이미 붙어 있어 그대로
  const field = e => { const t = e.target; return t && t.closest && !!t.closest('input,textarea,select,[contenteditable]'); };
  const addEL = EventTarget.prototype.addEventListener, rmEL = EventTarget.prototype.removeEventListener, wrapped = new WeakMap();
  EventTarget.prototype.addEventListener = function (type, fn, opt) {
    if ((this === window || this === document) && /^key(down|up|press)$/.test(type) && typeof fn === 'function') {
      let w = wrapped.get(fn); if (!w) { w = function (e) { if (field(e)) return; return fn.call(this, e); }; wrapped.set(fn, w); }
      return addEL.call(this, type, w, opt);
    }
    return addEL.call(this, type, fn, opt);
  };
  EventTarget.prototype.removeEventListener = function (type, fn, opt) { return rmEL.call(this, type, wrapped.get(fn) || fn, opt); };
  // 오디오: 입력마다 깨운다 (임베드 프레임)
  const O = window.AudioContext || window.webkitAudioContext;
  if (O) { const all = []; function W(...a) { const c = new O(...a); all.push(c); return c; } W.prototype = O.prototype; window.AudioContext = W; if (window.webkitAudioContext) window.webkitAudioContext = W;
    ['pointerdown', 'keydown', 'touchend'].forEach(e => addEventListener(e, () => all.forEach(c => c.state === 'suspended' && c.resume().catch(() => {})), true)); }
  try {
    await loadScript(base + 'banks.js');
    const BK = window.DK_BANKS || {}, U = {};
    for (const k of Object.keys(BK)) { const s = atob(BK[k]), a = new Uint8Array(s.length); for (let i = 0; i < s.length; i++) a[i] = s.charCodeAt(i); U[k] = URL.createObjectURL(new Blob([a])); }
    const map = u => { const m = /StreamingAssets\/([^\/?#]+\.bank)(?:[?#].*)?$/.exec(String(u)); return m && U[m[1]] ? U[m[1]] : u; };
    const xo = XMLHttpRequest.prototype.open; XMLHttpRequest.prototype.open = function (m, u, ...r) { return xo.call(this, m, map(u), ...r); };
    const f0 = window.fetch; window.fetch = function (i, n) { return f0.call(this, typeof i === 'string' || i instanceof URL ? map(i) : i, n); };
    await loadScript(base + 'stamp.js');
    const st = window.DK_STAMP; if (st) { $('#stamp').textContent = st.commit + ' · ' + st.built; $('#stamp').title = st.subject; }
    $('#msg').textContent = '게임 데이터 받는 중 (15MB 정도)';
    await loadScript(base + 'data.js'); await window.DK_DATA_READY;
    await loadScript(base + 'Web.loader.js');
    $('#msg').textContent = '게임 여는 중';
    unity = await createUnityInstance($('#unity-canvas'), {
      arguments: [], dataUrl: window.DK_DATA_URL, cacheControl: () => 'no-store', frameworkUrl: base + 'Web.framework.js', codeUrl: base + 'Web.wasm', streamingAssetsUrl: 'StreamingAssets',
      fullscreenElementID: 'box', companyName: 'DiceKnight', productName: 'Dice Knight', productVersion: '1.0', showBanner: (m, t) => toast(m, t === 'error'),
    }, p => { $('#fill').style.width = (100 * p) + '%'; if (p >= 1) $('#loading').style.display = 'none'; });
    $('#fs').addEventListener('click', () => unity.SetFullscreen(1));
    setTimeout(() => { if (!gameReady) { gameReady = true; pushToGame(); } }, 4000);   // 예전 빌드(수신기 없음)여도 진행
  } catch (e) { $('#msg').textContent = '게임을 열지 못했어요: ' + (e?.message || e); }
}

// ───────────── 바뀐 값 · 기록 · 대화 · 묶음 ─────────────
function itemHTML(k, v, who, at, extraBtn) {
  return `<div class="item"><span class="k" data-go="${esc(k)}">${esc(label(k))}</span><span class="t">${esc(show(baseOf(k)))} →</span><span class="v">${esc(show(v))}</span><span class="grow"></span><span class="t">${esc(who)} · ${esc(ago(at))}</span>${extraBtn}</div>`;
}
// 한 줄 설명: "무엇이 · 얼마에서 얼마로 · 얼마나"
function explain(k, v) {
  const b = baseOf(k), L = label(k);
  if (typeof b === 'number' && typeof +v === 'number' && !Array.isArray(v) && v !== '' && !isNaN(+v)) {
    const d = +v - b, pc = b ? Math.round(100 * d / b) : null, dir = d > 0 ? '올림' : d < 0 ? '내림' : '그대로';
    return { what: L, from: show(b), to: show(v), why: `${d > 0 ? '+' : ''}${+d.toFixed(3)}${pc !== null && d ? ` (${pc > 0 ? '+' : ''}${pc}%)` : ''} ${dir}` };
  }
  const numArr = a => Array.isArray(a) && a.length && a.every(x => typeof x === 'number' || (x !== '' && !isNaN(+x)));
  if (numArr(b) && numArr(v)) {
    const parts = []; for (let i = 0; i < Math.max(b.length, v.length); i++) if (b[i] !== v[i]) parts.push(`${i + 1}막 ${b[i] ?? '–'}→${v[i] ?? '–'}`);
    return { what: L, from: '', to: '', why: parts.join(' · ') || '그대로' };
  }
  if (Array.isArray(v) || Array.isArray(b)) {
    const cnt = a => { const c = {}; for (const x of a || []) c[x] = (c[x] || 0) + 1; return c; }, cb = cnt(b), cv = cnt(v), out = [];
    for (const id of new Set([...Object.keys(cb), ...Object.keys(cv)])) { const d = (cv[id] || 0) - (cb[id] || 0); if (d) out.push(`${mname(id)} ${d > 0 ? '+' : ''}${d}장`); }
    return { what: L, from: '', to: '', why: out.join(' · ') || '순서만 바뀜' };
  }
  return { what: L, from: show(b), to: show(v), why: '' };
}
function exHTML(k, v, tail) {
  const e = explain(k, v);
  return `<div class="ex"><div class="exl"><span class="k" data-go="${esc(k)}">${esc(e.what)}</span>${e.from || e.to ? `<span class="ft"><s>${esc(e.from)}</s> → <b>${esc(e.to)}</b></span>` : ''}${e.why ? `<span class="why">${esc(e.why)}</span>` : ''}</div>${tail || ''}</div>`;
}
function curChanges() { const o = {}; for (const [k, x] of ov) o[k] = x.v; for (const [k, v] of mine) o[k] = v; return o; }
function autoNote(ch) {
  const ks = Object.keys(ch); if (!ks.length) return '';
  const g = {}; for (const k of ks) { const p = k.split('.'); const t = p[0] === 'mon' ? '몬스터' : p[0] === 'stage' ? '층 구성' : p[0] === 'char' ? '캐릭터' : p[0] === 'place' || p[0] === 'inject' ? '배치 규칙' : p[0] === 'curve' ? '막별 배수' : '기타'; (g[t] = g[t] || []).push(k); }
  return Object.entries(g).map(([t, a]) => `${t} ${a.length}개`).join(', ');
}
let subOpen = false;
const STATUS = { open: '검토 중', ok: '채택', hold: '보류', no: '반려' };
const stripId = o => { const { id, ...r } = o; return r; };
function stateText(st) { const q = String(st).split('|'); if (!q[0] || q[0] === 'hub') return '대기실'; const ch = B?.chars.find(c => c.id === q[1])?.name || q[1] || ''; return `${q[0]}층 · ${ch}${q[2] ? ' · 체력 ' + q[2] : ''}${q[3] ? ' · ' + q[3] + '턴' : ''}`; }
function propHTML(x, cur) {
  const ch = x.changes || {}, ks = Object.keys(ch), V = votes.filter(v => v.p === x.id), up = V.filter(v => v.v > 0), dn = V.filter(v => v.v < 0), my = V.find(v => v.by === myId)?.v || 0;
  const C = chats.filter(c => c.p === x.id).sort((a, b) => a.at - b.at), live = ks.filter(k => same(cur[k] ?? baseOf(k), ch[k])).length, st = x.status || 'open';
  const extra = Object.keys(cur).filter(k => !(k in ch)).length;
  const inGame = live === ks.length && !extra ? '지금 게임에 이 수정안 그대로 들어가 있어요' : `지금 게임과 같은 값 ${live}/${ks.length}개${extra ? ` · 이 수정안에 없는 수정 ${extra}개가 더 들어가 있어요` : ''}`;
  return `<article class="prop st-${st}"><header><b>${esc(x.name)}</b><span class="badge">${STATUS[st]}</span><span class="t">${esc(nm(x.by))} · ${esc(ago(x.at))}${x.edited ? ' (고침)' : ''} · ${ks.length}개${x.build ? ' · 빌드 ' + esc(x.build) : ''}</span></header>
    ${x.note ? `<p class="pn">${esc(x.note)}</p>` : ''}
    ${x.play && (x.play.floors?.length || x.play.last) ? `<p class="pp">플레이: ${x.play.floors?.length ? esc(x.play.floors.join(', ')) + '층 봄' : ''}${x.play.last && x.play.last !== 'hub' ? ' · 제출 때 ' + esc(stateText(x.play.last)) : ''}</p>` : ''}
    <p class="pg ${live === ks.length && !extra ? 'eq' : ''}">${esc(inGame)}</p>
    <details><summary>들어간 내용 ${ks.length}개 <small>${esc(autoNote(ch))}</small></summary>${ks.map(k => exHTML(k, ch[k], same(cur[k] ?? baseOf(k), ch[k]) ? '<span class="t">지금 게임에 있음</span>' : `<span class="t">지금 ${esc(show(cur[k] ?? baseOf(k)))}</span>`)).join('')}</details>
    <div class="acts pv"><button class="sm ${my > 0 ? 'on' : ''}" type="button" data-vote="${esc(x.id)}:1" aria-pressed="${my > 0}">찬성 ${up.length}</button><button class="sm ${my < 0 ? 'on' : ''}" type="button" data-vote="${esc(x.id)}:-1" aria-pressed="${my < 0}">반대 ${dn.length}</button>
      ${V.length ? `<span class="t">${esc([...up.map(v => nm(v.by) + ' 찬성'), ...dn.map(v => nm(v.by) + ' 반대')].join(', '))}</span>` : ''}<span class="grow"></span>
      <label class="stl">상태 <select data-status="${esc(x.id)}">${Object.entries(STATUS).map(([k, n]) => `<option value="${k}" ${k === st ? 'selected' : ''}>${n}</option>`).join('')}</select></label></div>
    <div class="pcm">${C.map(c => `<div class="pc"><b>${esc(nm(c.by))}</b> <span class="t">${esc(hm(c.at))}</span> ${esc(c.t)}</div>`).join('')}
      <form class="pcf" data-p="${esc(x.id)}"><input type="text" maxlength="500" placeholder="이 수정안에 의견 남기기" autocomplete="off" aria-label="의견"><button type="submit" class="sm">남기기</button></form></div>
    <div class="acts"><button class="sm" type="button" data-loadset="${esc(x.id)}">불러와 플레이</button><button class="sm" type="button" data-copyset="${esc(x.id)}">글로 복사</button>${x.by === myId ? `<button class="sm" type="button" data-refresh="${esc(x.id)}" title="이 수정안의 값을 지금 게임의 수정사항으로 바꿔요">지금 값으로 고치기</button><button class="sm" type="button" data-delset="${esc(x.id)}">지우기</button>` : ''}</div></article>`;
}
function renderSubForm() {
  const f = $('#subform'); f.hidden = !subOpen; if (!subOpen) return;
  const ch = curChanges(), ks = Object.keys(ch);
  const on = k => !subOff.has(k), nOn = ks.filter(on).length;
  const incl = `<div class="ih"><b>이 수정안에 넣을 것 ${nOn}/${ks.length}개</b> <small>${esc(autoNote(ch))}</small><span class="grow"></span><button type="button" class="sm" data-pickall="1">전부</button><button type="button" class="sm" data-pickall="0">비우기</button></div>`
    + (ks.map(k => exHTML(k, ch[k], `<button type="button" class="pick ${on(k) ? 'on' : ''}" data-pick="${esc(k)}" aria-pressed="${on(k)}" aria-label="${esc(label(k))} 넣기">${on(k) ? '넣음' : '뺌'}</button>`)).join('') || '<p class="empty">아직 바꾼 값이 없어요.</p>')
    + `<p class="play">플레이 기록도 같이 남아요: ${playFloors.size ? '이번에 본 층 ' + [...playFloors].sort((a, b) => a - b).join(', ') : '아직 게임에서 층을 안 봤어요'}${myState && myState !== 'hub' ? ' · 지금 ' + esc(stateText(myState)) : ''}</p>`;
  if ($('#subfm')) { $('#subfm .incl').innerHTML = incl; $('#subfm [type=submit]').disabled = !nOn; $('#subfm [type=submit]').textContent = nOn + '개 제출하기'; return; }
  const keep = { t: $('#subt')?.value || '', n: $('#subn')?.value || '' };
  f.innerHTML = `<form id="subfm"><h3>수정안 제출</h3>
    <label class="fl2"><span>제목</span><input id="subt" type="text" maxlength="60" required placeholder="예: 2막 몹 수 줄이고 오크 체력 올림" autocomplete="off"></label>
    <label class="fl2"><span>설명 <small>왜 바꿨는지, 해 보니 어땠는지</small></span><textarea id="subn" rows="4" maxlength="1500" placeholder="예: 8층에서 몹이 너무 많이 몰려서 몹 총량을 줄였어요. 대신 오크가 너무 쉽게 죽어서 체력을 올렸어요."></textarea></label>
    <div class="incl">${incl}</div>
    <div class="acts"><button type="submit" class="pri" ${nOn ? '' : 'disabled'}>${nOn}개 제출하기</button><button type="button" id="subx">취소</button></div></form>`;
  $('#subt').value = keep.t; $('#subn').value = keep.n;
}
function renderChanged() {
  const M = [...mine.entries()], L = [...ov.values()].sort((a, b) => b.at - a.at), n = new Set([...ov.keys(), ...mine.keys()]).size;
  $('#subhead').innerHTML = `<div class="subh"><div><h2>수정사항 <span class="num">${n}</span></h2><p>지금 게임에 들어간 값 중 기본값과 다른 것이에요. 다 고쳤으면 수정안으로 제출해 팀에 남겨요.</p></div><button type="button" id="subopen" class="pri" ${n ? '' : 'disabled'}>수정 제출</button></div>`;
  renderSubForm();
  $('#mine').innerHTML = M.length ? `<h3>나만 시험 중 <span class="num">${M.length}</span></h3><p class="note">아직 팀과 공유하지 않은 값이에요.</p><div class="acts"><button type="button" id="pushmine">모두 공유로 올리기</button><button type="button" id="dropmine">버리기</button></div>`
    + M.map(([k, v]) => exHTML(k, v, `<div class="exr"><span class="t">나</span><button class="sm" type="button" data-pushone="${esc(k)}">올리기</button></div>`)).join('') : '';
  $('#chg').innerHTML = `<h3>팀이 같이 쓰는 수정사항 <span class="num">${L.length}</span></h3>` + (L.length ? L.map(o => exHTML(o.k, o.v, `<div class="exr"><span class="t">${esc(nm(o.by))} · ${esc(ago(o.at))}</span><button class="sm" type="button" data-reset="${esc(o.k)}">되돌리기</button></div>`)).join('') : '<p class="empty">아직 바뀐 값이 없어요. 기본값 그대로 플레이 중이에요.</p>');
  const SL = sets.filter(x => propF === 'all' || (x.status || 'open') === propF), cur = curChanges();
  $('#sets').innerHTML = `<h3>제출된 수정안 <span class="num">${sets.length}</span></h3>
    <div class="seg pfs" role="group">${[['all', '전체'], ...Object.entries(STATUS)].map(([k, n]) => `<button type="button" data-pf="${k}" class="${propF === k ? 'on' : ''}">${n} ${k === 'all' ? sets.length : sets.filter(x => (x.status || 'open') === k).length}</button>`).join('')}</div>`
    + (SL.length ? SL.map(x => propHTML(x, cur)).join('') : '<p class="empty">여기에 해당하는 수정안이 없어요.</p>');
  resolveNames([...votes.map(v => v.by), ...chats.filter(c => c.p).map(c => c.by)]);
  resolveNames([...L.map(o => o.by), ...sets.map(s => s.by)]);
}
let logKey = null;
function renderLog() {
  const L = logKey ? logs.filter(l => l.k === logKey) : logs;
  $('#logl').innerHTML = (logKey ? `<div class="acts"><span>${esc(label(logKey))} 기록만</span><button class="sm" type="button" id="logall">모두 보기</button></div>` : '')
    + (L.length ? L.map(l => `<div class="item"><span class="t">${esc(hm(l.at))}</span><b>${esc(nm(l.by))}</b><span class="k" data-go="${esc(l.k)}">${esc(label(l.k))}</span><span class="t">${esc(show(l.from))} →</span><span class="v">${esc(show(l.to))}</span><span class="grow"></span><button class="sm" type="button" data-undo="${esc(l.id)}">이 전으로</button></div>`).join('') : '<p class="empty">기록이 없어요.</p>');
  resolveNames(L.map(l => l.by));
}
function renderChat() {
  $('#chatl').innerHTML = chats.length ? [...chats].reverse().map(c => `<div class="msg ${c.by === myId ? 'me' : ''}"><div class="h"><b>${esc(nm(c.by))}</b> · ${esc(hm(c.at))}</div>${c.k ? `<span class="k" data-go="${esc(c.k)}">${esc(label(c.k))} = ${esc(show(c.v))}</span>` : ''}${c.r ? `<button type="button" class="k" data-tab="bug">버그·요청 덧글</button>` : ''}${c.p ? `<button type="button" class="k" data-openprop="${esc(c.p)}">수정안: ${esc(sets.find(x => x.id === c.p)?.name || '지워짐')}</button>` : ''}${esc(c.t)}</div>`).join('') : '<p class="empty">아직 대화가 없어요. 칸을 누르고 아래 띠의 "말하기"로 그 값을 붙여 의견을 남길 수 있어요.</p>';
  resolveNames(chats.map(c => c.by));
  const el = $('#tab-chat'); el.scrollTop = el.scrollHeight;
}
function renderTab() { if (tab === 'changed') renderChanged(); else if (tab === 'log') renderLog(); else if (tab === 'chat') { renderChat(); lastChatSeen = Date.now(); badgeChat(); } else if (tab === 'bug') renderBugs(); else if (tab === 'notes') renderNotes(); }
function badgeChat() { const n = tab === 'chat' ? 0 : chats.filter(c => c.at > lastChatSeen && c.by !== myId).length; $('#nchat').textContent = n || ''; }
function setTab(t) { tab = t; document.querySelectorAll('#tabs button').forEach(b => b.classList.toggle('on', b.dataset.tab === t)); for (const x of ['edit', 'changed', 'log', 'chat', 'bug', 'notes']) $('#tab-' + x).hidden = x !== t; renderTab(); }
// ───────────── 버그·요청 (Claude가 매시간 읽고 답함) ─────────────
let reports = [], bugKind = 'bug', bugFil = 'all', bugKey = null;
const RST = { new: '새 글', seen: '확인함', fixed: '고침', hold: '보류' };
function stHuman(s) { if (!s) return '게임 정보 없음'; if (s === 'hub') return '대기실'; const q = s.split('|'); return q[0] + '층 · ' + (B?.chars.find(c => c.id === q[1])?.name || q[1] || '') + (q[2] ? ' · 체력 ' + q[2] : '') + (q[3] ? ' · ' + q[3] + '턴' : ''); }
// 패치노트 탭 (notes.js의 window.PATCH): 날짜별 묶음 · 제목 · 한 줄 요약 · 세부 내용. 분류 거르기와 날짜 바로 가기.
let pnFil = 'all';
const PN_W = { '공개판': '공개 웹판에서 해 볼 수 있음', '랩': '이 랩의 게임 빌드에 들어 있음', '빌드 전': '코드만 있고 아직 빌드 전', '도구': '개발 도구 (게임 밖)' };
const pnDate = d => { const [y, m, dd] = d.split('-').map(Number); return `${m}월 ${dd}일 (${'일월화수목금토'[new Date(y, m - 1, dd).getDay()]})`; };
function renderNotes() {
  const P = window.PATCH || [];
  const cats = [...new Set(P.flatMap(g => g.items.map(i => i.c)))];
  const n = c => P.reduce((a, g) => a + g.items.filter(i => c === 'all' || i.c === c).length, 0);
  $('#pnfil').innerHTML = [['all', '전체'], ...cats.map(c => [c, c])].map(([k, nmx]) => `<button type="button" data-pn="${esc(k)}" class="${pnFil === k ? 'on' : ''}">${esc(nmx)} ${n(k)}</button>`).join('');
  const G = P.map(g => ({ d: g.d, items: g.items.filter(i => pnFil === 'all' || i.c === pnFil) })).filter(g => g.items.length);
  $('#pndates').innerHTML = G.map(g => `<button type="button" class="lnk" data-pnd="${esc(g.d)}">${esc(g.d.slice(5).replace('-', '.'))}</button>`).join('');
  $('#pnl').innerHTML = G.map(g => `<section class="pnday" id="pn-${esc(g.d)}">
    <h3><span class="pd">${esc(g.d)}</span><span class="pw">${esc(pnDate(g.d))}</span><span class="pc">${g.items.length}건</span></h3>
    ${g.items.map(i => `<details class="pni" open><summary><span class="pt">${esc(i.t)}</span><span class="pg">${esc(i.c)}</span><span class="pg w" title="${esc(PN_W[i.w] || '')}">${esc(i.w)}</span></summary>
      <p class="ps">${esc(i.s)}</p><ul>${i.b.map(x => `<li>${esc(x)}</li>`).join('')}</ul></details>`).join('')}
  </section>`).join('') || '<p class="note">이 분류에는 아직 없어요.</p>';
}
document.addEventListener('click', e => {
  const t = e.target.closest?.('[data-pn],[data-pnd]'); if (!t) return;
  if (t.dataset.pn) { pnFil = t.dataset.pn; renderNotes(); return; }
  document.getElementById('pn-' + t.dataset.pnd)?.scrollIntoView({ block: 'start', behavior: 'smooth' });
});

function renderBugs() {
  $('#bugst').textContent = '붙는 정보: 빌드 ' + (BUILD?.id || '?') + ' · ' + stHuman(myState);
  $('#bugfil').innerHTML = [['all', '전체'], ...Object.entries(RST)].map(([k, n]) => `<button type="button" data-bf="${k}" class="${bugFil === k ? 'on' : ''}">${n} ${k === 'all' ? reports.length : reports.filter(r => (r.status || 'new') === k).length}</button>`).join('');
  const L = reports.filter(r => bugFil === 'all' || (r.status || 'new') === bugFil);
  $('#bugl').innerHTML = L.length ? L.map(r => `<div class="rep st-${esc(r.status || 'new')}">
    <div class="rh"><span class="badge">${r.kind === 'req' ? '수정 요청' : '버그'}</span><span class="rs">${esc(RST[r.status || 'new'] || r.status)}</span><span class="t">${esc(nm(r.by))} · ${esc(ago(r.at))}</span></div>
    <div class="rt">${esc(r.t)}</div>
    ${r.k ? `<span class="k" data-go="${esc(r.k)}">${esc(label(r.k))} = ${esc(show(r.v))}</span>` : ''}
    <div class="t">빌드 ${esc(r.build || '?')} · ${esc(stHuman(r.st))}</div>
    ${r.reply ? `<div class="rr"><b>Claude</b> <span class="t">${esc(ago(r.replyAt || r.at))}</span><div>${esc(r.reply)}</div></div>` : (r.status || 'new') === 'new' ? '<div class="t wait">Claude가 다음 확인 때 읽어요 (매시간)</div>' : ''}
    ${chats.filter(c => c.r === r.id).reverse().map(c => `<div class="rc"><b>${esc(nm(c.by))}</b> <span class="t">${esc(ago(c.at))}</span> ${esc(c.t)}</div>`).join('')}
    <form class="rcf" data-r="${esc(r.id)}"><input type="text" maxlength="500" placeholder="덧붙이기 (어느 화면인지, 다시 해 보니 어떤지…)" autocomplete="off"><button type="submit" class="sm">남기기</button></form>
    ${r.by === myId ? `<div class="acts"><span class="grow"></span><button type="button" class="sm" data-bugdel="${esc(r.id)}">${r.reply ? '지우기' : '취소'}</button></div>` : ''}
  </div>`).join('') : '<p class="empty">아직 글이 없어요.</p>';
  resolveNames([...reports.map(r => r.by), ...chats.filter(c => c.r).map(c => c.by)]);
}
function badgeBug() { const n = reports.filter(r => r.reply && r.by === myId && (r.replyAt || 0) > (+localStorage.dkBugSeen || 0)).length; $('#nbug').textContent = tab === 'bug' ? '' : (n || ''); if (tab === 'bug') localStorage.dkBugSeen = Date.now(); }
function goTo(k) {
  setTab('edit'); const p = k.split('.');
  cat = p[0] === 'mon' ? 'mon' : p[0] === 'stage' ? 'stage' : p[0] === 'char' ? 'char' : p[0] === 'place' || p[0] === 'inject' ? 'place' : p[0] === 'curve' && ENDLESS_CURVE.includes(p[1]) ? 'misc' : Object.keys(CAT_SECS).find(c => CAT_SECS[c].includes(p[0])) || 'misc';
  $('#q').value = ''; if (p[0] === 'mon') { mf.kind = 'all'; mf.act = 0; if (!MON_CORE.includes(p[2])) extra.add(k); }
  renderCats(); renderList();
  const r = document.querySelector(`#list [data-row="${CSS.escape(k)}"]`);
  if (r) { r.closest('details')?.setAttribute('open', ''); r.scrollIntoView({ block: 'center', behavior: 'smooth' }); r.classList.remove('flash'); void r.offsetWidth; r.classList.add('flash'); inspK = k; renderInsp(); }
}
function renderCats() { $('#cats').innerHTML = CATS.map(([c, n]) => { const pre = c === 'mon' ? 'mon.' : c === 'stage' ? 'stage.' : c === 'char' ? 'char.' : null; const x = pre ? chgCount(pre) : c === 'place' ? chgCount('place.') + chgCount('inject.') : (CAT_SECS[c] || []).reduce((s, sec) => s + chgCount(sec + '.'), 0); return `<button type="button" data-cat="${c}" class="${c === cat ? 'on' : ''}">${n}${x ? `<i>${x}</i>` : ''}</button>`; }).join(''); }
function renderPeople() {
  const list = peers.filter(p => p.kind === 'viewer');
  $('#people').innerHTML = list.map(p => { const id = p.by || p.presence?.u, s = String(p.presence?.st || ''), q = s.split('|'); const ch = B?.chars.find(c => c.id === q[1])?.name || '';
    const n = p.isMe ? '나' : nm(id);
    return `<span class="who ${p.isMe ? 'me' : ''}" title="${esc(p.presence?.k ? label(p.presence.k) + ' 보는 중' : '')}"><i>${esc(n.slice(0, 1))}</i>${esc(n)}<small>${esc(s && s !== 'hub' ? q[0] + '층 ' + ch : s === 'hub' ? '대기실' : '')}${p.presence?.sb ? ' · 시험 중' : ''}</small></span>`; }).join('');
  resolveNames(list.map(p => p.by || p.presence?.u));
}
function toast(m, bad, btn) {
  const d = document.createElement('div'); d.textContent = m; if (bad) d.className = 'bad';
  if (btn) { const b = document.createElement('button'); b.textContent = btn[0]; b.addEventListener('click', () => { btn[1](); d.remove(); }); d.appendChild(b); }
  $('#toast').appendChild(d); setTimeout(() => d.remove(), bad ? 7000 : 4500);
}

// ───────────── 연결 (공유 DB · 접속자) ─────────────
async function connect() {
  const conn = $('#conn');
  const timer = setTimeout(() => { if (!db) { conn.textContent = '혼자 모드 (공유 연결 안 됨)'; conn.className = 'pill bad'; } }, 10000);
  try { user = await window.claude?.use?.('user'); myId = await user?.id?.() || null; } catch (e) {}
  try { db = await window.claude?.use?.('db'); } catch (e) { db = null; }
  if (!db) { clearTimeout(timer); conn.textContent = '혼자 모드 (공유 연결 안 됨)'; conn.className = 'pill bad'; return; }
  try { const w = await user?.can?.('data.write'); if (w === false) { canWrite = false; toast('보기 권한만 있어요. 바꾼 값은 내 게임에만 들어가요.'); } } catch (e) {}
  db.collection('ov').onSnapshot(snap => {
    clearTimeout(timer); conn.textContent = canWrite ? '실시간 공유 중' : '보기 전용 (내 게임만)'; conn.className = 'pill ok';
    const seen = new Set(), news = [];
    for (const d of snap.docs) { const o = d.data(); if (!o || !o.k) continue; seen.add(o.k); const old = ov.get(o.k); if (!old || old.at !== o.at || !same(old.v, o.v)) { if (o.by !== myId && !snap.metadata?.fromCache) news.push(o); ov.set(o.k, { k: o.k, v: o.v, by: o.by, at: o.at }); } }
    for (const k of [...ov.keys()]) if (!seen.has(k) && !snap.metadata?.hasPendingWrites) ov.delete(k);
    if (!first0) for (const o of news.slice(0, 3)) toast(`${nm(o.by)}: ${label(o.k)} → ${show(o.v)}`, false, ['보기', () => goTo(o.k)]);
    if (!snap.metadata?.fromCache) first0 = false;
    resolveNames([...ov.values()].map(o => o.by));
    renderListSoft(); renderFloorSoft(); renderCats(); pushToGame(); if (tab === 'changed') renderChanged();
  }, e => { conn.textContent = '공유 끊김'; conn.className = 'pill bad'; });
  db.collection('log').orderBy('at', 'desc').limit(200).onSnapshot(s => { logs = s.docs.map(d => ({ id: d.id, ...d.data() })); if (tab === 'log') renderLog(); }, () => {});
  db.collection('sets').orderBy('at', 'desc').limit(50).onSnapshot(s => { sets = s.docs.map(d => ({ id: d.id, ...d.data() })); if (tab === 'changed') renderChanged(); }, () => {});
  let first = true;
  db.collection('chat').orderBy('at', 'desc').limit(150).onSnapshot(s => {
    const old = new Set(chats.map(c => c.id)); chats = s.docs.map(d => ({ id: d.id, ...d.data() }));
    if (first) { first = false; lastChatSeen = chats[0]?.at || 0; }
    else for (const c of chats) if (!old.has(c.id) && c.by !== myId && tab !== 'chat') toast(`${nm(c.by)}: ${c.t}`, false, ['대화 열기', () => setTab('chat')]);
    if (tab === 'chat') renderChat(); else if (tab === 'changed') renderChanged(); else if (tab === 'bug') renderBugs(); badgeChat();
  }, () => {});
  let firstR = true;
  db.collection('reports').orderBy('at', 'desc').limit(100).onSnapshot(s => {
    const old = new Map(reports.map(r => [r.id, r.reply || ''])); reports = s.docs.map(d => ({ id: d.id, ...d.data() }));
    if (!firstR) for (const r of reports) if (r.reply && old.has(r.id) && old.get(r.id) !== r.reply && r.by === myId && tab !== 'bug') toast('Claude 답: ' + r.reply.slice(0, 80), false, ['보기', () => setTab('bug')]);
    firstR = false; if (tab === 'bug') renderBugs(); badgeBug();
  }, () => {});
  db.collection('votes').limit(500).onSnapshot(s => { votes = s.docs.map(d => ({ id: d.id, ...d.data() })); if (tab === 'changed') renderChanged(); }, () => {});
  try {
    room = await window.claude?.use?.('room');
    if (room) {
      room.presence({ u: myId, st: myState || null, sb: $('#sandbox').checked }).catch(() => {});
      room.onPeers(c => { peers = c.peers; renderPeople(); patchRows(); }, () => {});
      room.on('look', m => { if (m.isMe) return; const k = m.data?.k; if (typeof k === 'string') toast(`${nm(m.by)}: "${label(k)}" 봐 주세요`, false, ['보기', () => goTo(k)]); }, () => {});
      const cs = await room.canSendToClaudeSession().catch(() => 'off');
      if (cs === 'available' || cs === 'available_if_opened') $('#toclaude').hidden = false;
    }
  } catch (e) {}
}
let first0 = true;
// 입력 중이면 통째로 다시 그리지 않는다
function renderListSoft() { if ($('#list').contains(document.activeElement)) { patchRows(); refreshCards(); } else renderList(); }

// ───────────── 이벤트 ─────────────
function readInput(el) {
  const holder = el.closest('[data-k]'); if (!holder) return;
  const k = holder.dataset.k, t = holder.dataset.t;
  try {
    if (holder.classList.contains('arr')) { const v = [...(eff(k) || [])]; const i = +el.dataset.i; v[i] = t === 'sarr' ? el.value : (() => { const n = Number(el.value.trim()); if (el.value.trim() === '' || !isFinite(n)) throw 0; return Number.isInteger(baseOf(k)?.[i]) && !/\./.test(el.value) ? Math.round(n) : n; })(); commit(k, v); return; }
    commit(k, parse(t, t === 'bool' ? el.checked : el.value, k));
  } catch (e) { toast('숫자를 넣어 주세요', true); patchRows(); }
}
$('#bulk').addEventListener('input', e => { const m = { bk: 'kind', bmk: 'mk', bact: 'act', bfrom: 'from', bto: 'to', bf: 'f', bop: 'op', bv: 'v' }[e.target.id]; if (!m) return; bulk[m] = m === 'act' ? +e.target.value : e.target.value; renderBulk(); });
for (const host of ['#list', '#floor']) $(host).addEventListener('change', e => {
  const el = e.target;
  if (el.matches('[data-addf]')) { if (el.value) { extra.add(el.dataset.addf + el.value); goTo(el.dataset.addf + el.value); } return; }
  if (el.id === 'addplace') { if (el.value) { const k = 'place.' + el.value + '.colMax'; extra.add(k); goTo(k); } return; }
  if (el.id === 'msort') { mf.sort = el.value; renderList(); return; }
  if (el.matches('[data-addpool]')) { const k = 'stage.' + fp.floor + '.pool'; if (el.value) commit(k, [...(eff(k) || []), el.value]); return; }
  if (el.matches('[data-addmob]')) { const ch = el.closest('.chips'), k = ch.dataset.k; if (el.value) commit(k, [...(eff(k) || []), el.value]); return; }
  readInput(el);
});
for (const host of ['#list', '#floor']) $(host).addEventListener('keydown', e => {
  if (e.key === 'Enter' && e.target.matches('input[type=text]')) e.target.blur();
  if (e.key === 'Escape' && e.target.matches('input')) { patchRows(); e.target.blur(); }
  // 숫자 칸에서 ↑↓ = 1씩 (Shift = 10씩)
  if ((e.key === 'ArrowUp' || e.key === 'ArrowDown') && e.target.matches('input[inputmode=decimal]')) {
    e.preventDefault(); const n = Number(e.target.value); if (!isFinite(n)) return;
    const step = (e.shiftKey ? 10 : 1) * (Number.isInteger(n) && !/\./.test(e.target.value) ? 1 : .05);
    e.target.value = String(+(n + (e.key === 'ArrowUp' ? step : -step)).toFixed(3)); readInput(e.target);
  }
});
for (const host of ['#list', '#floor']) $(host).addEventListener('focusin', e => { const r = e.target.closest('[data-row]'); if (r) { inspK = r.dataset.row; renderInsp(); room?.presence({ k: inspK }).catch(() => {}); } });
document.addEventListener('keydown', e => { if ((e.ctrlKey || e.metaKey) && e.key === 'z' && !e.target.matches('input,textarea,select')) { e.preventDefault(); doUndo(); } });
function doUndo() { const u = undo.pop(); if (!u) { toast('되돌릴 게 없어요'); return; } if (u.g) { for (const x of u.g) commit(x.k, x.from, true); toast('되돌림: 일괄 수정 ' + u.g.length + '개'); return; } commit(u.k, u.from, true); toast('되돌림: ' + label(u.k) + ' → ' + show(u.from)); }
document.addEventListener('click', e => {
  const t = e.target.closest('button,[data-go]'); if (!t) return;
  if (t.dataset.cat) { cat = t.dataset.cat; $('#q').value = ''; renderCats(); renderList(); return; }
  if (t.dataset.tab) { setTab(t.dataset.tab); return; }
  if (t.dataset.mf) { const [a, b] = t.dataset.mf.split(':'); mf[a] = a === 'act' ? +b : b; renderList(); return; }
  if (t.dataset.showfloor) { fp.floor = +t.dataset.showfloor; fp.follow = false; renderFloor(); $('#floor').scrollIntoView({ behavior: 'smooth', block: 'start' }); return; }
  if (t.dataset.fstep) { const n = fp.floor + +t.dataset.fstep; if (n >= 1 && n <= B.stages.length) { fp.floor = n; fp.follow = false; renderFloor(); } return; }
  if (t.id === 'ffollow') { fp.follow = !fp.follow; const g = +myState.split('|')[0]; if (fp.follow && g) fp.floor = g; renderFloor(); return; }
  if (t.dataset.padj) { const [id, d] = t.dataset.padj.split(':'), k = 'stage.' + fp.floor + '.pool', v = [...(eff(k) || [])]; if (+d > 0) v.push(id); else { const j = v.lastIndexOf(id); if (j >= 0) v.splice(j, 1); } commit(k, v); return; }
  if (t.dataset.once) { const id = t.dataset.once, k = 'stage.' + fp.floor + '.once', v = [...(eff(k) || [])]; const j = v.indexOf(id); if (j >= 0) v.splice(j, 1); else v.push(id); commit(k, v); return; }
  if (t.dataset.place) { cat = 'place'; renderCats(); renderList(); return; }
  if (t.dataset.rm !== undefined) { const ch = t.closest('.chips'), k = ch.dataset.k, v = [...(eff(k) || [])]; v.splice(+t.dataset.rm, 1); commit(k, ch.dataset.t === 'mobs0' && !v.length ? null : v); return; }
  if (t.dataset.reset) { const k = t.dataset.reset; if (mine.has(k) && $('#sandbox').checked) { mine.delete(k); afterChange(); } else { mine.delete(k); withShared(() => commit(k, baseOf(k))); } return; }
  if (t.dataset.bugk) { bugKey = t.dataset.bugk; setTab('bug'); $('#bugk').hidden = false; $('#bugk').textContent = '붙인 값: ' + label(bugKey) + ' = ' + show(eff(bugKey)) + ' (지우려면 여기 누르기)'; $('#bugt').focus(); return; }
  if (t.dataset.talk) { chatKey = t.dataset.talk; setTab('chat'); $('#chatk').hidden = false; $('#chatk').textContent = '붙인 값: ' + label(chatKey) + ' = ' + show(eff(chatKey)) + ' (지우려면 여기 누르기)'; $('#chatt').focus(); return; }
  if (t.dataset.look) { const k = t.dataset.look; if (room) room.emit('look', { k }).then(() => toast('모두에게 "' + label(k) + '" 보라고 알렸어요'), () => toast('알리지 못했어요 (편집 권한 필요)', true)); else toast('접속자 연결이 없어요', true); return; }
  if (t.dataset.hist) { logKey = t.dataset.hist; setTab('log'); return; }
  if (t.id === 'logall') { logKey = null; renderLog(); return; }
  if (t.dataset.go) { goTo(t.dataset.go); return; }
  if (t.dataset.undo) { const l = logs.find(x => x.id === t.dataset.undo); if (l) withShared(() => commit(l.k, l.from)); return; }
  if (t.dataset.pushone) { const k = t.dataset.pushone, v = mine.get(k); mine.delete(k); withShared(() => commit(k, v, true)); return; }
  if (t.dataset.loadset) { const s = sets.find(x => x.id === t.dataset.loadset); if (!s) return; const ch = s.changes || {}; withShared(() => { for (const k of new Set([...ov.keys(), ...Object.keys(ch)])) commit(k, k in ch ? ch[k] : baseOf(k)); }); toast('"' + s.name + '" 불러옴'); return; }
  if (t.dataset.openprop) { propF = 'all'; setTab('changed'); setTimeout(() => document.querySelector(`[data-status="${CSS.escape(t.dataset.openprop)}"]`)?.closest('article')?.scrollIntoView({ block: 'center', behavior: 'smooth' }), 50); return; }
  if (t.dataset.restart) { if (fp.floor !== +String(myState).split('|')[0]) { toast('게임은 ' + (myState && myState !== 'hub' ? String(myState).split('|')[0] + '층' : '대기실') + '이에요. 게임에서 플레이 중인 층만 다시 할 수 있어요.', true); return; } restartFloor(t.dataset.restart); return; }
  if (t.id === 'bulkbtn') { bulk.open = !bulk.open; renderBulk(); return; }
  if (t.id === 'bulkx') { bulk.open = false; renderBulk(); return; }
  if (t.id === 'bulkgo') { bulkApply(); renderBulk(); return; }
  if (t.dataset.bact) { const a = +t.dataset.bact; bulk.from = a * 6 - 5; bulk.to = a * 6; renderBulk(); return; }
  if (t.dataset.vote) { const [id, v] = t.dataset.vote.split(':'); if (!db) return; const mineV = votes.find(x => x.p === id && x.by === myId);
    const d = db.doc('votes/' + id + '_' + myId); (mineV && mineV.v === +v ? d.delete() : d.set({ p: id, by: myId, v: +v, at: Date.now() })).catch(er => toast('못 남김: ' + (er?.message || er), true)); return; }
  if (t.dataset.pf) { propF = t.dataset.pf; renderChanged(); return; }
  if (t.dataset.pick) { const k = t.dataset.pick; if (subOff.has(k)) subOff.delete(k); else subOff.add(k); renderSubForm(); return; }
  if (t.dataset.pickall) { subOff = t.dataset.pickall === '1' ? new Set() : new Set(Object.keys(curChanges())); renderSubForm(); return; }
  if (t.dataset.refresh) { const s = sets.find(x => x.id === t.dataset.refresh); if (!s || !db) return; const ch = curChanges();
    db.doc('sets/' + s.id).set({ ...stripId(s), changes: ch, build: String(BUILD?.id || ''), edited: Date.now() }).then(() => toast('"' + s.name + '"을 지금 값 ' + Object.keys(ch).length + '개로 고쳤어요'), er => toast('못 고침: ' + (er?.message || er), true)); return; }
  if (t.id === 'subopen') { subOpen = true; renderSubForm(); $('#subt')?.focus(); return; }
  if (t.id === 'subx') { subOff.clear(); subOpen = false; $('#subform').innerHTML = ''; renderSubForm(); return; }
  if (t.dataset.copyset) { const s = sets.find(x => x.id === t.dataset.copyset); if (!s) return; const ch = s.changes || {};
    const txt = `[수정안] ${s.name} (${nm(s.by)}, ${new Date(s.at).toLocaleString('ko-KR')})\n${s.note ? s.note + '\n' : ''}` + Object.keys(ch).map(k => { const x = explain(k, ch[k]); return `- ${x.what}${x.from || x.to ? ': ' + x.from + ' → ' + x.to : ''}${x.why ? ' (' + x.why + ')' : ''}`; }).join('\n') + '\n\nJSON: ' + JSON.stringify(ch);
    navigator.clipboard.writeText(txt).then(() => toast('복사했어요'), () => toast('복사 못 함', true)); return; }
  if (t.dataset.delset) { db?.doc('sets/' + t.dataset.delset).delete().catch(er => toast('지우지 못함: ' + (er?.message || er), true)); return; }
  if (t.id === 'undo') { doUndo(); return; }
  if (t.id === 'widen') { document.body.classList.toggle('wide'); t.textContent = document.body.classList.contains('wide') ? '게임 크게' : '표 크게'; return; }
  if (t.id === 'pushmine') { withShared(() => { for (const [k, v] of [...mine.entries()]) { mine.delete(k); commit(k, v, true); } }); return; }
  if (t.id === 'dropmine') { mine.clear(); afterChange(); return; }
  if (t.id === 'copyjson') { const o = {}; for (const [k, x] of ov) o[k] = x.v; navigator.clipboard.writeText(JSON.stringify({ build: BUILD?.commit, changes: o }, null, 1)).then(() => toast('복사했어요 (' + ov.size + '개)'), () => toast('복사 못 함', true)); return; }
  if (t.id === 'toclaude') {
    const ch = [...ov.values()].slice(0, 60).map(o => ({ key: o.k, what: label(o.k), from: toGame(baseOf(o.k)), to: toGame(o.v) }));
    room?.sendToClaudeSession({ label: '밸런스 랩 변경값 ' + ov.size + '개', build: String(BUILD?.commit || ''), note: '이 값들을 balance.json 에 넣어 달라는 요청 (tools/bal.py lab)', changes: ch }).then(() => toast('Claude 대화창에 붙였어요. 보내면 반영해요.'), e => toast('보내지 못함: ' + (e?.message || e), true));
    return;
  }
  if (t.id === 'resetall') {
    if (t.dataset.sure !== '1') { t.dataset.sure = '1'; t.textContent = '정말요? 한 번 더 누르면 모두 기본값'; setTimeout(() => { t.dataset.sure = ''; t.textContent = '모두 기본값으로'; }, 4000); return; }
    t.dataset.sure = ''; t.textContent = '모두 기본값으로'; withShared(() => { for (const k of [...ov.keys()]) commit(k, baseOf(k)); }); mine.clear(); return;
  }
});
document.addEventListener('submit', async e => {
  if (e.target.id !== 'subfm') return; e.preventDefault();
  const n = $('#subt').value.trim(), note = $('#subn').value.trim(); if (!n) { toast('제목을 넣어 주세요', true); return; }
  if (!db) { toast('공유 연결이 없어 제출할 수 없어요', true); return; }
  const all = curChanges(), o = {}; for (const k of Object.keys(all)) if (!subOff.has(k)) o[k] = all[k]; const c = Object.keys(o).length; if (!c) { toast('넣을 값을 하나 이상 골라 주세요', true); return; }
  const play = { floors: [...playFloors].sort((a, b) => a - b), last: myState || '' };
  try { await db.collection('sets').add({ name: n, note, changes: o, play, status: 'open', build: String(BUILD?.id || ''), by: myId, at: Date.now() }); subOff.clear(); subOpen = false; $('#subform').innerHTML = ''; renderChanged(); toast('수정안 "' + n + '" 제출 (' + c + '개)');
    db.collection('chat').add({ t: '수정안 제출: ' + n + ' (' + c + '개)', by: myId, at: Date.now() }).catch(() => {}); } catch (er) { toast('제출 못 함: ' + (er?.message || er), true); }
});
document.addEventListener('change', e => {
  const el = e.target; if (!el.matches?.('[data-status]')) return; const s = sets.find(x => x.id === el.dataset.status); if (!s || !db) return;
  db.doc('sets/' + s.id).set({ ...stripId(s), status: el.value, statusBy: myId, statusAt: Date.now() }).then(() => db.collection('chat').add({ t: `수정안 "${s.name}" → ${STATUS[el.value]}`, p: s.id, by: myId, at: Date.now() }).catch(() => {}), er => toast('못 바꿈: ' + (er?.message || er), true));
});
document.addEventListener('submit', async e => {
  const f = e.target; if (!f.matches?.('form.pcf')) return; e.preventDefault(); const inp = f.querySelector('input'), t = inp.value.trim(); if (!t || !db) return;
  inp.value = ''; try { await db.collection('chat').add({ t, p: f.dataset.p, by: myId, at: Date.now() }); } catch (er) { inp.value = t; toast('못 남김: ' + (er?.message || er), true); }
});
document.addEventListener('click', e => {
  const t = e.target.closest?.('[data-bk],[data-bf],[data-bugdel],#bugk'); if (!t) return;
  if (t.dataset.bk) { bugKind = t.dataset.bk; document.querySelectorAll('#bugkind button').forEach(b => b.classList.toggle('on', b === t)); return; }
  if (t.dataset.bf) { bugFil = t.dataset.bf; renderBugs(); return; }
  if (t.id === 'bugk') { bugKey = null; t.hidden = true; return; }
  if (t.dataset.bugdel) { const r = reports.find(x => x.id === t.dataset.bugdel); if (!r || !db) return; if (!t.dataset.sure) { t.dataset.sure = '1'; t.textContent = '정말?'; return; } db.doc('reports/' + r.id).delete().catch(er => toast('못 지움: ' + (er?.message || er), true)); }
});
document.addEventListener('submit', async e => {
  const f = e.target; if (!f.matches?.('form.rcf')) return; e.preventDefault(); const inp = f.querySelector('input'), t = inp.value.trim(); if (!t || !db) return;
  inp.value = ''; try { await db.collection('chat').add({ t, r: f.dataset.r, by: myId, at: Date.now() }); } catch (er) { inp.value = t; toast('못 남김: ' + (er?.message || er), true); }
});
$('#bugf').addEventListener('submit', async e => {
  e.preventDefault(); const t = $('#bugt').value.trim(); if (!t) { toast('내용을 써 주세요', true); return; }
  if (!db) { toast('공유 연결이 없어 보낼 수 없어요', true); return; }
  const doc = { kind: bugKind, t, st: myState || '', build: String(BUILD?.id || ''), status: 'new', by: myId, at: Date.now() };
  if (bugKey) { doc.k = bugKey; doc.v = eff(bugKey); }
  $('#bugt').value = ''; bugKey = null; $('#bugk').hidden = true;
  try { await db.collection('reports').add(doc); toast('보냈어요. Claude가 다음 확인 때 읽고 답을 달아요.'); bugFil = 'all'; renderBugs(); } catch (er) { $('#bugt').value = t; toast('보내지 못함: ' + (er?.message || er), true); }
});
$('#chatk').addEventListener('click', () => { chatKey = null; $('#chatk').hidden = true; });
$('#chatf').addEventListener('submit', async e => {
  e.preventDefault(); const t = $('#chatt').value.trim(); if (!t) return;
  if (!db) { toast('공유 연결이 없어 보낼 수 없어요', true); return; }
  const doc = { t, by: myId, at: Date.now() }; if (chatKey) { doc.k = chatKey; doc.v = eff(chatKey); }
  $('#chatt').value = ''; chatKey = null; $('#chatk').hidden = true;
  try { await db.collection('chat').add(doc); } catch (er) { $('#chatt').value = t; toast('보내지 못함: ' + (er?.message || er), true); }
});
$('#q').addEventListener('input', () => renderList());
$('#sandbox').addEventListener('change', e => { document.body.classList.toggle('sb', e.target.checked); room?.presence({ sb: e.target.checked }).catch(() => {}); toast(e.target.checked ? '나만 시험: 지금부터 바꾸는 값은 내 게임에만. "수정사항"에서 공유로 올릴 수 있어요.' : '공유 모드: 바꾸는 값이 모두에게 바로 들어가요.'); });
$('#build').addEventListener('change', e => { location.hash = 'b-' + e.target.value; location.reload(); });
setInterval(() => { renderInsp(); }, 60000);

// ───────────── 시작 ─────────────
(async () => {
  try {
    builds = await (await fetch('builds.json', { cache: 'no-store' })).json();
    const want = location.hash.startsWith('#b-') ? location.hash.slice(3) : null;
    BUILD = builds.find(b => b.id === want) || builds[0];
    $('#build').innerHTML = builds.map(b => `<option value="${esc(b.id)}" ${b === BUILD ? 'selected' : ''}>${esc(b.label || b.id)}</option>`).join('');
    B = await (await fetch('builds/' + BUILD.id + '/balance.json', { cache: 'no-store' })).json();
  } catch (e) { $('#list').innerHTML = '<p class="empty">빌드 목록을 읽지 못했어요.</p>'; return; }
  try { TH = await (await fetch('thumbs.json')).json(); } catch (e) { TH = null; }
  try {
    const r = await fetch('builds/' + BUILD.id + '/effective.json', { cache: 'no-store' });
    if (r.ok) { EFF = {}; for (const [id, rows] of Object.entries(await r.json())) EFF[id] = rows.map(([f, hp, atk]) => ({ f, hp, atk })); }
  } catch (e) { EFF = null; }
  renderCats(); renderList(); renderFloor(); startGame(); connect();
})();
}
