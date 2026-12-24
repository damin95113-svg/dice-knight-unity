// Dice Knight 밸런스 랩: 왼쪽 게임(Unity 웹빌드), 오른쪽 표 값 편집. 값은 아티팩트 공유 DB(ov/<키>)에 있고 열어 둔 모두의 게임에 바로 들어간다.
// 키 = balance.json 경로 = 게임 Rules.LiveApply 키 (mon.orc.hp · stage.3.pool · char.knight.hp · curve.ActHpX · place.orc.colMax · inject.dark.floors)
// DB: ov/<키> {k,v,by,at} · log/<자동> {k,from,to,by,at} · chat/<자동> {t,k,by,at}. 사람 이름은 저장하지 않고 user.profiles 로 그때그때 찾는다.
{
const $ = s => document.querySelector(s);
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const same = (a, b) => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);
const ago = t => { const s = Math.max(0, (Date.now() - t) / 1000); return s < 60 ? '방금' : s < 3600 ? Math.floor(s / 60) + '분 전' : s < 86400 ? Math.floor(s / 3600) + '시간 전' : new Date(t).toLocaleDateString('ko-KR'); };
const hm = t => new Date(t).toLocaleTimeString('ko-KR', { hour: '2-digit', minute: '2-digit' });

// ───────────── 필드 이름 (한글) ─────────────
const MONF = {
  name: ['이름', 'str'], hp: ['체력 (기본)', 'int', '1막 기준. 막·층 배율이 곱해진다'], hp1: ['1막 체력 (고정)', 'int', '막별 고정이 켜졌을 때 1막 체력. 0 = 기본 사용'], hp2: ['2막 체력', 'int', '2막 1층(7층) 체력, 그 뒤는 곡선 비율'],
  atk: ['공격력 (기본)', 'int', '1막 곡선 기준'], atk2: ['2막부터 고정 공격', 'int', '곡선 대신, 막마다 +AtkFixAdd'], atkL: ['3~5막 보스·엘리트 공격 (고정)', 'int', '곡선 무시하고 이 값 그대로. 0 = 곡선'], every: ['행동 주기 (턴)', 'int'], cost: ['예산 비용', 'int', '층 예산에서 빠지는 값. 0 = 예산 밖'],
  armor: ['방어도', 'int', '맞을 때마다 피해 감소'], rune: ['룬 보호막', 'bool', '표시된 눈이 그 열에 있어야 피해'], heal: ['회복량', 'int'], back: ['뒷줄에서 시작', 'bool'], reinfOnly: ['증원으로만 나옴', 'bool'],
  hex: ['저주 (주사위 1로)', 'bool'], boom: ['자폭', 'bool'], boss: ['보스', 'bool'], elite: ['엘리트', 'bool'], split: ['쓰러지면 분열 → 몹', 'mob'], summon: ['소환하는 몹', 'mob'], summonMax: ['소환 최대 수', 'int'], summonLag: ['소환 지연 (턴)', 'int'],
  jinx: ['흑마법 (seal 리롤 봉인 / pair 페어 약화)', 'str'], ranged: ['뒷줄에서도 공격', 'bool'], lockDef: ['방어칸 잠금', 'bool'], tome: ['책장 (대마법사)', 'bool'], ban: ['금지된 눈', 'bool'], alt: ['공격·소환 번갈아', 'bool'],
  dodge: ['회피: 주사위 n개 이상 공격 피함', 'int'], guard: ['양옆 열 방어도 +', 'int'], grow: ['안 맞으면 공격 +', 'int'], maxFace: ['이 눈 초과가 섞이면 통과', 'int'], taunt: ['도발 (다른 열 피해 절반)', 'bool'], divine: ['천상의 보호막 (첫 피해 무효)', 'bool'],
  brittle: ['깨지는 갑옷', 'bool'], bind: ['가장 큰 주사위 잠금', 'bool'], royal: ['눈먼 왕', 'bool'], kguard: ['왕의 근위대', 'bool'], gold: ['황금 고블린', 'bool'], barb: ['가시: 되돌리는 피해', 'int'],
  regen: ['재생: 안 맞으면 체력 +', 'int'], tough: ['단단한 껍질: 이 미만 피해 튕김', 'int'], leech: ['흡혈', 'bool'], drum: ['북: 다른 적 공격 +', 'int'], enrage: ['분노 (절반 이하 공격 ×1.5)', 'bool'], undying: ['불사 (한 번 일어섬)', 'bool'],
  phase: ['무형 (대기 1일 때만 맞음)', 'bool'], hatch: ['부화 → 몹', 'mob'], portal: ['균열 (증원 두 배 빠름)', 'bool'], twin: ['쌍둥이', 'bool'], plates: ['겹방패 수', 'int'], sunder: ['파갑 (방어 절반까지만)', 'bool'], banner: ['군기 (한 방 피해 상한)', 'bool'], silence: ['침묵 (유물 잠재움)', 'bool'],
  desc: ['설명', 'text'],
};
const MON_CORE = ['hp', 'hp1', 'hp2', 'atk', 'atk2', 'every', 'cost', 'armor', 'rune'];
const STF = { cols: ['열 수', 'int'], rows: ['줄 수', 'int'], wide: ['동시에 서는 열 (0 = 전부)', 'int'], budget: ['예산', 'int', '몹 cost 합계만큼 뽑는다'], start: ['처음에 서는 마리', 'int'], every: ['증원 주기 (턴)', 'int'], boss: ['보스·엘리트', 'mob'], pool: ['몹 풀 (같은 몹 여러 장 = 더 자주)', 'mobs'], once: ['한 전투에 한 마리만', 'mobs'] };
const CHF = { name: ['이름', 'str'], hp: ['체력', 'int'], dice: ['주사위 수', 'int'], rerolls: ['리롤 횟수', 'int'], pair: ['페어 배수', 'num'], triple: ['트리플 배수', 'num'], pierce: ['관통', 'bool'], storm: ['폭풍', 'bool'],
  skill: ['스킬', 'str'], charges: ['스킬 최대 충전', 'int'], chargeBy: ['충전 방식 (kill / perfect)', 'str'], recoil: ['퍼펙트 아닌 처치 자해', 'bool'], apen: ['방어도 관통', 'int'], rpen: ['룬 관통', 'int'], relic: ['고유 유물', 'str'], cost: ['해금 쇠조각', 'int'], line: ['한 줄 소개', 'str'], desc: ['설명', 'text'] };
const PLF = { colMax: ['한 열에 최대', 'int0'], boardMax: ['판 위 동시 최대 (그룹 합계)', 'int0'], group: ['묶음 이름', 'str'], lane: ['선호 열', 'lane'], alone: ['빈 열에만', 'bool'], noStack: ['같은 종류 뒤에 안 섬', 'bool'], maxRow: ['이 줄보다 뒤에 안 섬 (1 = 맨 앞)', 'int0'], avoid: ['이 몹 있는 열 피함', 'mobs0'], pair: ['둘이 한 쌍', 'bool'], lateMax: ['3막부터 판 위 최대', 'int0', '3막부터 판 위 최대 대신 쓴다'], lateGroup: ['3막부터 같이 세는 묶음', 'str'] };
const LANES = { '': '아무 데나', edge: '가장자리', center: '가운데', near: '같은 종류 옆', far: '같은 종류와 떨어져' };
const INJF = { mobs: ['끼울 몹', 'mobs'], acts: ['막 (비우면 전부)', 'iarr'], floors: ['막 안 1~6층별 마리 수', 'arr6'], first: ['증원 줄 몇 번째부터', 'int'], spacing: ['몇 칸 간격', 'int'] };
const CON = {
  Act1HpF: '1막 층당 체력 +', Act1AtkF: '1막 층당 공격 +', ActHeal: '막 이동 회복 (최대 체력 비율)', ActHealEmber: '불씨 4단계+ 막 이동 회복', Act3Hp: '3막+ 체력 추가 (2막마다)', Act3Atk: '3막+ 공격 추가', Act3AtkF: '3막+ 층당 공격 추가', BossHp23: '2막+ 보스 체력 배수',
  Act3HpX: '3막 층별 체력 배수', Act3AtkX: '3막 층별 공격 배수', ActAtkX: '막별 공격 배수', AtkFixAdd: '막별 고정 공격 +', Act2Shift: '2막 곡선 시작 위치', Act2Slope: '2막 층당 곡선 기울기', HpBase: '2막+ 체력 곡선 기본', HpPerAct: '체력 곡선: 막당 +', HpPerFloor: '체력 곡선: 층 위치당 +',
  AtkBase: '2막+ 공격 곡선 기본', AtkPerAct: '공격 곡선: 막당 +', AtkPerFloor: '공격 곡선: 층 위치당 +', ActArmor: '막별 최소 방어도', ActHpX: '막별 일반 몹 체력 배수', BossHpX: '막별 보스 체력 배수', MinDmgFrac: '막별 최소 피해 비율', QueueTick: '막별 증원 줄 단축', AtkFixMul: '막별 고정 공격 배수', ActFlat: '막별 체력 고정 (1 켜기 / 0 층별)', EveryCut: '막별 공격 주기 단축 (3턴 이상 몹)', CapDefX: '막별 최대 방어 가정 배수 (최악 턴 테스트용)',
  EndlessBudget: '무한 탑 예산', EndlessHpX: '무한 탑 웨이브마다 체력 ×', EndlessBoss: '무한 탑 보스 순서',
  StraightMult: '스트레이트 배수', TwoPairMult: '투페어 배수', LongMult: '롱 스트레이트 배수', FullMult: '풀하우스 배수', FourMult: '포카드 배수', FiveMult: '파이브카드 배수',
  ScrapKill: '처치 쇠조각', ScrapBoss: '보스 쇠조각', ScrapMin: '정산 최소', PerfectCap: '퍼펙트 쇠조각 최대', SettleRate: '런 → 대장간 환산율', GoldChance: '황금 고블린 확률', GoldHit: '황금 고블린 맞을 때 쇠조각', FloorScrap: '층 돌파 쇠조각 (× 막 안 층 번호)', GoldBase: '황금 고블린 보너스 기본', GoldPerAct: '황금 고블린 보너스 막당 +',
  FaceCost: '대장간 눈 새기기 값 (눈별)', MarkCost: '각인 값', MarkUpCost: '각인 강화 값', BlueprintCost: '설계도 값',
  KingGuardAtk: '근위대 공격', KingGroggy: '근위대 전멸 뒤 비틀거림 (턴)', KingCallEvery: '특수 몹 부르기 주기', KingCallMax: '특수 몹 최대', KingBombEvery: '2페이즈 폭탄 주기', KingBombs: '폭탄 수', KingBombMax: '폭탄 최대', KingRuneEvery: '룬 보호막 주기',
  KillsPerCharge: '스킬 충전: 처치 몇 번에 1칸', MaxCharge: '스킬 최대 충전 (기본)', HealPct: '스킬 회복 (최대 체력 비율)', MonkHeal: '수도사 회복 (고정)',
  ShopReroll: '상점 다시 뽑기', PotionPrice: '물약 값', RelicPrice: '유물 값 (일반/희귀/전설)', DiePrice: '임시 주사위 값', ActMarkup: '막별 유물 값 +', CloverPrice: '네잎클로버 값', PotionPct: '물약 회복 (최대 체력 비율)', RunFaces: '런 시작 눈', RunFaceCost: '런 눈 강화 값 (눈별)', RelicSurcharge: '유물 추가 요금', SurchargeFrom: '추가 요금 시작 층',
  TiltAmp: '던지기 끝 명중 보정', LuckAmp: '행운 1당 보정 배율', LuckMax: '행운 상한', GaugeSec: '게이지 왕복 시간(초)', HitZone: '끝 명중 구간 폭',
  MimicPct: '미믹 확률', BigPct: '큰 상자 확률', MimicDmg: '미믹 피해', MimicScrap: '미믹 쇠조각',
};
const SECN = { curve: '막별 곡선', endless: '무한 탑', combo: '콤보 배수', scrap: '쇠조각', forge: '대장간', king: '눈먼 왕', player: '플레이어', shop: '상점', throw: '던지기', chest: '상자' };
const CATS = [['mon', '몬스터'], ['stage', '층 구성'], ['curve', '막별 곡선'], ['place', '배치 규칙'], ['char', '캐릭터'], ['econ', '경제·상점'], ['misc', '전투·기타']];
const CAT_SECS = { curve: ['curve'], econ: ['scrap', 'shop', 'forge', 'player', 'chest'], misc: ['combo', 'king', 'throw', 'endless'] };
const arrLabels = (name, n) => n === 5 ? ['1막', '2막', '3막', '4막', '5막'] : n === 6 ? ['1층', '2층', '3층', '4층', '5층', '6층'] : n === 3 && name === 'RelicPrice' ? ['일반', '희귀', '전설'] : n === 7 ? ['0', '1', '2', '3', '4', '5', '6'].map(x => '눈 ' + x) : [...Array(n)].map((_, i) => String(i + 1));

// ───────────── 상태 ─────────────
let B = null, BUILD = null, builds = [];
const ov = new Map();       // 공유 값 (DB)
const mine = new Map();     // 나만 시험 값 (이 탭, 새로 고치면 사라짐)
const applied = new Map();  // 게임에 마지막으로 보낸 문자열
const extra = new Set();    // 몹 카드에 펼쳐 둔 기믹 칸 (mon.id.f)
let cat = 'mon', db = null, room = null, user = null, myId = null, unity = null, gameReady = false, myState = '', canWrite = true;
let logs = [], chats = [], peers = [], chatKey = null, lastChatSeen = 0, tab = 'edit';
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
const shared = k => ov.has(k) ? ov.get(k).v : baseOf(k);
const eff = k => mine.has(k) ? mine.get(k) : shared(k);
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
const COLORS = ['#e8c26a', '#6cc4ff', '#ff8fb1', '#6fdc8c', '#c9a7ff', '#ffb35c', '#7fe0d8'];
const colorOf = id => { let h = 0; for (const c of String(id || '?')) h = (h * 31 + c.charCodeAt(0)) | 0; return COLORS[Math.abs(h) % COLORS.length]; };
const nm = id => id && id === myId ? '나' : (names.get(id) || '팀원');
async function resolveNames(ids) {
  ids = [...new Set(ids.filter(x => x && !names.has(x)))];
  if (!user || !ids.length) return;
  try { const ps = await user.profiles(ids); let any = false; for (const id of ids) { const n = ps?.[id]?.name; if (n) { names.set(id, n); any = true; } } if (any) { renderPeople(); patchRows(); if (tab !== 'edit') renderTab(); } } catch (e) {}
}

// ───────────── 목록 그리기 ─────────────
function ctl(k, t) {
  const v = eff(k), id = 'f_' + k.replace(/[^\w]/g, '_');
  if (t === 'bool') return `<input type="checkbox" id="${id}" data-k="${esc(k)}" data-t="bool" ${v ? 'checked' : ''} aria-label="${esc(label(k))}">`;
  if (t === 'mob') return `<select id="${id}" data-k="${esc(k)}" data-t="mob"><option value="">없음</option>${MON().map(m => `<option value="${esc(m.id)}" ${v === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('')}</select>`;
  if (t === 'lane') return `<select id="${id}" data-k="${esc(k)}" data-t="lane">${Object.entries(LANES).map(([a, b]) => `<option value="${a}" ${(v || '') === a ? 'selected' : ''}>${b}</option>`).join('')}</select>`;
  if (t === 'str') return `<input type="text" class="wide" id="${id}" data-k="${esc(k)}" data-t="str" value="${esc(v ?? '')}">`;
  if (t === 'text') return '';
  if (t === 'mobs' || t === 'mobs0' || t === 'iarr' || t === 'arr' || t === 'arr6' || t === 'sarr') return '';
  return `<input type="text" inputmode="decimal" id="${id}" data-k="${esc(k)}" data-t="${t}" value="${esc(v ?? '')}">`;
}
function wide(k, t, name) {
  const v = eff(k);
  if (t === 'text') return `<textarea data-k="${esc(k)}" data-t="text" aria-label="${esc(label(k))}">${esc(v ?? '')}</textarea>`;
  if (t === 'mobs' || t === 'mobs0') return `<div class="chips" data-k="${esc(k)}" data-t="${t}">${(v || []).map((x, i) => `<span class="chip">${esc(mname(x))}<button type="button" data-rm="${i}" aria-label="${esc(mname(x))} 빼기">×</button></span>`).join('')}<select data-addmob aria-label="몹 넣기"><option value="">+ 몹 넣기</option>${MON().map(m => `<option value="${esc(m.id)}">${esc(m.name)}</option>`).join('')}</select></div>`;
  if (t === 'iarr') return `<div class="arr"><label>쉼표로<input type="text" data-k="${esc(k)}" data-t="iarr" value="${esc((v || []).join(','))}"></label></div>`;
  if (t === 'arr' || t === 'arr6' || t === 'sarr') {
    const L = arrLabels(name, (v || []).length);
    return `<div class="arr" data-k="${esc(k)}" data-t="${t}">${(v || []).map((x, i) => `<label>${esc(L[i])}${t === 'sarr' ? `<select data-i="${i}">${MON().filter(m => m.boss).map(m => `<option value="${esc(m.id)}" ${x === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('')}</select>` : `<input type="text" inputmode="decimal" data-i="${i}" value="${esc(x)}">`}</label>`).join('')}</div>`;
  }
  return '';
}
function row(k, t, help, name) {
  return `<div class="row" data-row="${esc(k)}"><div class="lab">${esc(label(k).split(' · ').pop())}${help ? `<small>${esc(help)}</small>` : ''}</div><div class="ctl">${ctl(k, t)}</div>${wide(k, t, name)}<div class="meta"></div></div>`;
}
const constType = (sec, n) => { const v = B[sec][n]; return Array.isArray(v) ? (typeof v[0] === 'string' ? 'sarr' : 'arr') : 'num'; };
const constRow = (sec, n) => row(sec + '.' + n, constType(sec, n), B.notes?.[n] ? [].concat(B.notes[n]).join(' ') : '', n);
const chgCount = pre => [...new Set([...ov.keys(), ...mine.keys()])].filter(k => k.startsWith(pre)).length;
const usedOn = id => B.stages.map((s, i) => s.pool.includes(id) || s.boss === id ? i + 1 : 0).filter(Boolean);

function monCard(m) {
  const pre = 'mon.' + m.id + '.', n = chgCount(pre);
  const fields = Object.keys(MONF).filter(f => f !== 'name' && f !== 'desc' && (MON_CORE.includes(f) || extra.has(pre + f) || (baseOf(pre + f) !== null && baseOf(pre + f) !== false && baseOf(pre + f) !== 0) || ov.has(pre + f) || mine.has(pre + f)));
  const rest = Object.keys(MONF).filter(f => !fields.includes(f) && f !== 'name' && f !== 'desc');
  const u = usedOn(m.id);
  return `<details class="card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><summary><b>${esc(m.name)}</b><span class="id">${esc(m.id)}</span>${n ? `<span class="badge">${n}</span>` : ''}<span class="sum">체력 ${esc(eff(pre + 'hp'))} · 공격 ${esc(eff(pre + 'atk'))} · ${esc(eff(pre + 'every'))}턴${u.length ? ' · ' + u.length + '개 층' : ''}</span></summary><div class="body">
    ${fields.map(f => row(pre + f, MONF[f][1], MONF[f][2])).join('')}
    <div class="add"><select data-addf="${esc(pre)}" aria-label="기믹 칸 추가"><option value="">+ 기믹·속성 칸 열기</option>${rest.map(f => `<option value="${f}">${esc(MONF[f][0])}</option>`).join('')}</select></div>
    ${row(pre + 'desc', 'text')}
    <p class="note">나오는 층: ${u.length ? u.join(', ') : '없음'}${B.place.rules[m.id] ? ' · 배치 규칙 있음' : ''}</p></div></details>`;
}
function stageCard(s, i) {
  const pre = 'stage.' + (i + 1) + '.', n = chgCount(pre), a = Math.floor(i / 6) + 1, b = eff(pre + 'boss');
  return `<details class="card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><summary><b>${i + 1}층</b><span class="id">${a}막 ${i % 6 + 1}층</span>${n ? `<span class="badge">${n}</span>` : ''}<span class="sum">예산 ${esc(eff(pre + 'budget'))} · ${esc(eff(pre + 'cols'))}×${esc(eff(pre + 'rows'))}${b ? ' · ' + esc(mname(b)) : ''}</span></summary><div class="body">
    ${Object.entries(STF).map(([f, d]) => row(pre + f, d[1], d[2])).join('')}</div></details>`;
}
function charCard(c) {
  const pre = 'char.' + c.id + '.', n = chgCount(pre);
  return `<details class="card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><summary><b>${esc(c.name)}</b><span class="id">${esc(c.id)}</span>${n ? `<span class="badge">${n}</span>` : ''}<span class="sum">체력 ${esc(eff(pre + 'hp'))} · 리롤 ${esc(eff(pre + 'rerolls'))}</span></summary><div class="body">
    ${Object.entries(CHF).map(([f, d]) => row(pre + f, d[1], d[2])).join('')}</div></details>`;
}
const PLS = { colMax: v => '열당 ' + v, boardMax: v => '판 위 ' + v, group: v => '묶음 ' + v, lane: v => LANES[v] || v, alone: () => '빈 열만', noStack: () => '안 쌓임', maxRow: v => v + '줄까지', avoid: v => show(v) + ' 피함', pair: () => '한 쌍' };
const placeSum = pre => Object.keys(PLF).map(f => { const v = eff(pre + f); return v && !(Array.isArray(v) && !v.length) ? PLS[f](v) : ''; }).filter(Boolean).join(' · ');
function placeCard(id) {
  const pre = 'place.' + id + '.', n = chgCount(pre);
  return `<details class="card ${n ? 'hot' : ''}" data-card="${esc(pre)}"><summary><b>${esc(mname(id))}</b><span class="id">${esc(id)}</span>${n ? `<span class="badge">${n}</span>` : ''}<span class="sum">${esc(placeSum(pre) || '규칙 없음')}</span></summary><div class="body">
    ${Object.entries(PLF).map(([f, d]) => row(pre + f, d[1])).join('')}</div></details>`;
}
function renderList() {
  if (!B) return;
  const q = $('#q').value.trim().toLowerCase(); let h = '';
  if (q) {
    const keys = allKeys().filter(([k]) => (label(k) + ' ' + k).toLowerCase().includes(q)).slice(0, 80);
    h = `<h3>찾은 칸 ${keys.length}개</h3>` + (keys.length ? keys.map(([k, t, help, name]) => row(k, t, help, name).replace('<div class="lab">', `<div class="lab"><small>${esc(label(k).split(' · ').slice(0, -1).join(' · '))}</small>`)).join('') : '<p class="empty">없어요. 다른 말로 찾아보세요.</p>');
  } else if (cat === 'mon') h = MON().map(monCard).join('');
  else if (cat === 'stage') h = B.stages.map((s, i) => (i % 6 === 0 ? `<h3>${i / 6 + 1}막</h3>` : '') + stageCard(s, i)).join('');
  else if (cat === 'char') h = B.chars.map(charCard).join('');
  else if (cat === 'place') {
    const ids = [...new Set([...Object.keys(B.place.rules), ...[...ov.keys(), ...mine.keys(), ...extra].filter(k => k.startsWith('place.')).map(k => k.split('.')[1])])];
    h = `<p class="note">몹이 어느 열·줄에 설지 정하는 규칙. 빈 칸 = 제한 없음.</p>` + ids.map(placeCard).join('')
      + `<div class="add"><select id="addplace" aria-label="규칙 넣을 몹"><option value="">+ 다른 몹에 배치 규칙 넣기</option>${MON().filter(m => !ids.includes(m.id)).map(m => `<option value="${esc(m.id)}">${esc(m.name)}</option>`).join('')}</select></div>`
      + `<h3>예산 밖 끼워 넣기</h3>` + B.place.inject.map(d => `<div class="card"><div class="body"><p class="note"><b>${esc(d.id)}</b></p>${Object.entries(INJF).map(([f, x]) => row('inject.' + d.id + '.' + f, x[1])).join('')}</div></div>`).join('');
  } else h = CAT_SECS[cat].map(sec => `<h3>${esc(SECN[sec])}</h3><div class="card"><div class="body">${Object.keys(B[sec]).map(n => constRow(sec, n)).join('')}</div></div>`).join('');
  const open = [...document.querySelectorAll('#list details[open]')].map(d => d.dataset.card);
  $('#list').innerHTML = h;
  for (const c of open) document.querySelector(`#list details[data-card="${CSS.escape(c)}"]`)?.setAttribute('open', '');
  patchRows();
}
function allKeys() {
  const r = [];
  for (const m of B.mon) for (const [f, d] of Object.entries(MONF)) r.push(['mon.' + m.id + '.' + f, d[1], d[2]]);
  B.stages.forEach((s, i) => { for (const [f, d] of Object.entries(STF)) r.push(['stage.' + (i + 1) + '.' + f, d[1], d[2]]); });
  for (const c of B.chars) for (const [f, d] of Object.entries(CHF)) r.push(['char.' + c.id + '.' + f, d[1], d[2]]);
  for (const id of Object.keys(B.place.rules)) for (const [f, d] of Object.entries(PLF)) r.push(['place.' + id + '.' + f, d[1]]);
  for (const sec of Object.keys(SECN)) for (const n of Object.keys(B[sec] || {})) r.push([sec + '.' + n, constType(sec, n), B.notes?.[n] ? [].concat(B.notes[n]).join(' ') : '', n]);
  return r;
}
// 값·강조·누가 바꿨나만 제자리에서 고친다 (입력 중인 칸은 건드리지 않음)
function patchRows() {
  const act = document.activeElement;
  for (const el of document.querySelectorAll('#list [data-row]')) {
    const k = el.dataset.row, v = eff(k), o = ov.get(k), m = mine.has(k);
    el.classList.toggle('chg', ov.has(k)); el.classList.toggle('mine', m);
    const inp = el.querySelector('.ctl [data-k]');
    if (inp && inp !== act) { if (inp.type === 'checkbox') inp.checked = !!v; else inp.value = v ?? ''; }
    const ta = el.querySelector('textarea[data-k]'); if (ta && ta !== act) ta.value = v ?? '';
    const ar = el.querySelector('.arr[data-k]'); if (ar) ar.querySelectorAll('[data-i]').forEach(x => { if (x !== act) x.value = (v || [])[+x.dataset.i] ?? ''; });
    const ai = el.querySelector('.arr input[data-k]'); if (ai && ai !== act) ai.value = (v || []).join(',');
    const ch = el.querySelector('.chips[data-k]'); if (ch && !ch.contains(act)) { const t = ch.dataset.t; const tmp = document.createElement('div'); tmp.innerHTML = wide(k, t); ch.replaceWith(tmp.firstElementChild); }
    const eyes = peers.filter(p => !p.isMe && p.presence?.k === k).map(p => nm(p.by || p.presence?.u));
    const meta = [];
    if (o || m) meta.push(`<span class="base">기본 ${esc(show(baseOf(k)))}</span>`);
    if (o) meta.push(`<span>${esc(nm(o.by))} · ${esc(ago(o.at))}${m ? ' · 공유값 ' + esc(show(o.v)) : ''}</span>`);
    if (m) meta.push(`<span class="eye">나만 시험 중</span>`);
    if (eyes.length) meta.push(`<span class="eye">${esc(eyes.join(', '))} 보는 중</span>`);
    if (o || m) meta.push(`<button type="button" class="ibtn" data-reset="${esc(k)}">기본값으로</button>`);
    meta.push(`<button type="button" class="ibtn x" data-talk="${esc(k)}">말하기</button><button type="button" class="ibtn x" data-look="${esc(k)}">여기 봐</button>`);
    const me = el.querySelector('.meta'); me.innerHTML = meta.join(''); me.classList.toggle('only', !(o || m || eyes.length));
  }
  const n = new Set([...ov.keys(), ...mine.keys()]).size; $('#nchg').textContent = n || ''; $('#nchg').classList.toggle('z', !n);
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
async function commit(k, v) {
  const from = eff(k);
  if (same(from, v)) return;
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
    if (e?.code === 'invalid_argument') { canWrite = false; toast('공유 값을 쓸 권한이 없어요. 아티팩트 주인에게 편집 권한을 받아야 해요. 지금은 내 게임에만 넣었어요.', true); mine.set(k, v); }
    else if (e?.code === 'quota_exceeded') toast('저장 공간이 다 찼어요: ' + (e.message || ''), true);
    else toast('저장 실패: ' + (e?.message || e), true);
    afterChange();
  }
}
function afterChange() { patchRows(); pushToGame(); if (tab === 'changed') renderChanged(); refreshCards(); }
// 카드 머리(요약·배지)만 다시
function refreshCards() {
  for (const d of document.querySelectorAll('#list details[data-card]')) {
    const pre = d.dataset.card, n = chgCount(pre); d.classList.toggle('hot', !!n);
    const s = d.querySelector('summary'); let b = s.querySelector('.badge');
    if (n && !b) { b = document.createElement('span'); b.className = 'badge'; s.querySelector('.id').after(b); }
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
    myState = s; const p = s.split('|');
    const ch = B?.chars.find(c => c.id === p[1])?.name || p[1];
    $('#gstate').textContent = s === 'hub' ? '대기실' : `${p[0]}층 · ${ch} · 체력 ${p[2]} · ${p[3]}턴`;
    room?.presence({ st: s }).catch(() => {});
  },
  result(s) { const [n, bad] = s.split('|'); if (bad) toast('게임이 모르는 키: ' + bad, true); },
};
function loadScript(src) { return new Promise((ok, no) => { const s = document.createElement('script'); s.src = src; s.onload = ok; s.onerror = () => no(new Error(src + ' 못 불러옴')); document.body.appendChild(s); }); }
async function startGame() {
  const base = 'builds/' + BUILD.id + '/Build/';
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
    const st = window.DK_STAMP; if (st) $('#stamp').textContent = st.commit + ' · ' + st.built + ' · ' + st.subject;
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

// ───────────── 바뀐 값 · 기록 · 대화 ─────────────
function itemHTML(k, v, who, at, extraBtn) {
  return `<div class="item"><span class="k" data-go="${esc(k)}">${esc(label(k))}</span><span class="t">${esc(show(baseOf(k)))} →</span><span class="v">${esc(show(v))}</span><span class="grow"></span><span class="t">${esc(who)} · ${esc(ago(at))}</span>${extraBtn}</div>`;
}
function renderChanged() {
  const M = [...mine.entries()];
  $('#mine').innerHTML = M.length ? `<h3>나만 시험 중 ${M.length}개</h3><div class="acts"><button type="button" id="pushmine">모두 공유로 올리기</button><button type="button" id="dropmine">버리기</button></div>`
    + M.map(([k, v]) => itemHTML(k, v, '나', Date.now(), `<button class="sm" type="button" data-pushone="${esc(k)}">올리기</button>`)).join('') : '';
  const L = [...ov.values()].sort((a, b) => b.at - a.at);
  $('#chg').innerHTML = `<h3>공유된 변경 ${L.length}개</h3>` + (L.length ? L.map(o => itemHTML(o.k, o.v, nm(o.by), o.at, `<button class="sm" type="button" data-reset="${esc(o.k)}">되돌리기</button>`)).join('') : '<p class="empty">아직 바뀐 값이 없어요. 기본값 그대로 플레이 중.</p>');
  resolveNames(L.map(o => o.by));
}
function renderLog() {
  $('#logl').innerHTML = logs.length ? logs.map(l => `<div class="item"><span class="t">${esc(hm(l.at))}</span><b>${esc(nm(l.by))}</b><span class="k" data-go="${esc(l.k)}">${esc(label(l.k))}</span><span class="t">${esc(show(l.from))} →</span><span class="v">${esc(show(l.to))}</span><span class="grow"></span><button class="sm" type="button" data-undo="${esc(l.id)}">이 전으로</button></div>`).join('') : '<p class="empty">기록이 없어요.</p>';
  resolveNames(logs.map(l => l.by));
}
function renderChat() {
  $('#chatl').innerHTML = chats.length ? [...chats].reverse().map(c => `<div class="msg"><div class="h"><b style="color:${colorOf(c.by)}">${esc(nm(c.by))}</b> · ${esc(hm(c.at))}</div>${c.k ? `<span class="k" data-go="${esc(c.k)}">${esc(label(c.k))} = ${esc(show(c.v))}</span>` : ''}${esc(c.t)}</div>`).join('') : '<p class="empty">아직 대화가 없어요. 값 옆 "말하기"로 그 값을 붙여 의견을 남길 수 있어요.</p>';
  resolveNames(chats.map(c => c.by));
  const el = $('#tab-chat'); el.scrollTop = el.scrollHeight;
}
function renderTab() { if (tab === 'changed') renderChanged(); else if (tab === 'log') renderLog(); else if (tab === 'chat') { renderChat(); lastChatSeen = Date.now(); badgeChat(); } }
function badgeChat() { const n = tab === 'chat' ? 0 : chats.filter(c => c.at > lastChatSeen && c.by !== myId).length; $('#nchat').textContent = n || ''; }
function setTab(t) { tab = t; document.querySelectorAll('#tabs button').forEach(b => b.classList.toggle('on', b.dataset.tab === t)); for (const x of ['edit', 'changed', 'log', 'chat']) $('#tab-' + x).hidden = x !== t; renderTab(); }
function goTo(k) {
  setTab('edit'); const p = k.split('.');
  cat = p[0] === 'mon' ? 'mon' : p[0] === 'stage' ? 'stage' : p[0] === 'char' ? 'char' : p[0] === 'place' || p[0] === 'inject' ? 'place' : Object.keys(CAT_SECS).find(c => CAT_SECS[c].includes(p[0])) || 'misc';
  $('#q').value = ''; if (p[0] === 'mon' && !MON_CORE.includes(p[2])) extra.add(k); renderCats(); renderList();
  const r = document.querySelector(`[data-row="${CSS.escape(k)}"]`);
  if (r) { r.closest('details')?.setAttribute('open', ''); r.scrollIntoView({ block: 'center', behavior: 'smooth' }); r.classList.remove('flash'); void r.offsetWidth; r.classList.add('flash'); }
}
function renderCats() { $('#cats').innerHTML = CATS.map(([c, n]) => `<button type="button" data-cat="${c}" class="${c === cat ? 'on' : ''}">${n}</button>`).join(''); }
function renderPeople() {
  const list = peers.filter(p => p.kind === 'viewer');
  $('#people').innerHTML = list.map(p => { const id = p.by || p.presence?.u, s = String(p.presence?.st || ''), q = s.split('|'); const ch = B?.chars.find(c => c.id === q[1])?.name || '';
    return `<span class="who" title="${esc(p.presence?.k ? label(p.presence.k) + ' 보는 중' : '')}"><i style="background:${colorOf(id)}">${esc((p.isMe ? '나' : nm(id)).slice(0, 1))}</i>${esc(p.isMe ? '나' : nm(id))}<small>${esc(s && s !== 'hub' ? q[0] + '층 ' + ch : s === 'hub' ? '대기실' : '')}${p.presence?.sb ? ' · 시험 중' : ''}</small></span>`; }).join('');
  resolveNames(list.map(p => p.by || p.presence?.u));
}
let toastN = 0;
function toast(m, bad, btn) {
  const d = document.createElement('div'); d.textContent = m; if (bad) d.className = 'bad';
  if (btn) { const b = document.createElement('button'); b.textContent = btn[0]; b.addEventListener('click', () => { btn[1](); d.remove(); }); d.appendChild(b); }
  $('#toast').appendChild(d); const id = ++toastN; setTimeout(() => d.remove(), bad ? 7000 : 4500);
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
    clearTimeout(timer); conn.textContent = '함께 고치는 중'; conn.className = 'pill ok';
    const seen = new Set(), news = [];
    for (const d of snap.docs) { const o = d.data(); if (!o || !o.k) continue; seen.add(o.k); const old = ov.get(o.k); if (!old || old.at !== o.at || !same(old.v, o.v)) { if (o.by !== myId && snap.metadata && !snap.metadata.fromCache && old !== undefined) news.push(o); ov.set(o.k, { k: o.k, v: o.v, by: o.by, at: o.at }); } }
    for (const k of [...ov.keys()]) if (!seen.has(k) && !snap.metadata?.hasPendingWrites) ov.delete(k);
    for (const o of news.slice(0, 3)) toast(`${nm(o.by)}: ${label(o.k)} → ${show(o.v)}`, false, ['보기', () => goTo(o.k)]);
    resolveNames([...ov.values()].map(o => o.by));
    renderListSoft(); pushToGame(); if (tab === 'changed') renderChanged();
  }, e => { conn.textContent = '공유 끊김'; conn.className = 'pill bad'; });
  db.collection('log').orderBy('at', 'desc').limit(150).onSnapshot(s => { logs = s.docs.map(d => ({ id: d.id, ...d.data() })); if (tab === 'log') renderLog(); }, () => {});
  let first = true;
  db.collection('chat').orderBy('at', 'desc').limit(150).onSnapshot(s => {
    const old = new Set(chats.map(c => c.id)); chats = s.docs.map(d => ({ id: d.id, ...d.data() }));
    if (first) { first = false; lastChatSeen = chats[0]?.at || 0; }
    else for (const c of chats) if (!old.has(c.id) && c.by !== myId && tab !== 'chat') toast(`${nm(c.by)}: ${c.t}`, false, ['대화 열기', () => setTab('chat')]);
    if (tab === 'chat') renderChat(); badgeChat();
  }, () => {});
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
$('#list').addEventListener('change', e => {
  const el = e.target;
  if (el.matches('[data-addf]')) { if (el.value) { extra.add(el.dataset.addf + el.value); renderList(); goTo(el.dataset.addf + el.value); } return; }
  if (el.id === 'addplace') { if (el.value) { extra.add('place.' + el.value + '.colMax'); const k = 'place.' + el.value + '.colMax'; renderList(); goTo(k); } return; }
  if (el.matches('[data-addmob]')) { const ch = el.closest('.chips'), k = ch.dataset.k; if (el.value) commit(k, [...(eff(k) || []), el.value]); return; }
  readInput(el);
});
$('#list').addEventListener('keydown', e => { if (e.key === 'Enter' && e.target.matches('input[type=text]')) e.target.blur(); if (e.key === 'Escape' && e.target.matches('input')) { patchRows(); e.target.blur(); } });
$('#list').addEventListener('focusin', e => { const r = e.target.closest('[data-row]'); if (r) room?.presence({ k: r.dataset.row }).catch(() => {}); });
document.addEventListener('click', e => {
  const t = e.target.closest('button,[data-go]'); if (!t) return;
  if (t.dataset.cat) { cat = t.dataset.cat; $('#q').value = ''; renderCats(); renderList(); return; }
  if (t.dataset.tab) { setTab(t.dataset.tab); return; }
  if (t.dataset.rm !== undefined) { const ch = t.closest('.chips'), k = ch.dataset.k, v = [...(eff(k) || [])]; v.splice(+t.dataset.rm, 1); commit(k, ch.dataset.t === 'mobs0' && !v.length ? null : v); return; }
  if (t.dataset.reset) { const k = t.dataset.reset; if (mine.has(k) && $('#sandbox').checked) { mine.delete(k); afterChange(); } else { mine.delete(k); const sb = $('#sandbox').checked; $('#sandbox').checked = false; commit(k, baseOf(k)); $('#sandbox').checked = sb; } return; }
  if (t.dataset.talk) { chatKey = t.dataset.talk; setTab('chat'); $('#chatk').hidden = false; $('#chatk').textContent = '붙인 값: ' + label(chatKey) + ' = ' + show(eff(chatKey)) + ' (지우려면 여기 누르기)'; $('#chatt').focus(); return; }
  if (t.dataset.look) { const k = t.dataset.look; if (room) room.emit('look', { k }).then(() => toast('모두에게 "' + label(k) + '" 보라고 알렸어요'), () => toast('알리지 못했어요 (편집 권한 필요)', true)); else toast('접속자 연결이 없어요', true); return; }
  if (t.dataset.go) { goTo(t.dataset.go); return; }
  if (t.dataset.undo) { const l = logs.find(x => x.id === t.dataset.undo); if (l) { const sb = $('#sandbox').checked; $('#sandbox').checked = false; commit(l.k, l.from); $('#sandbox').checked = sb; } return; }
  if (t.dataset.pushone) { const k = t.dataset.pushone, v = mine.get(k); mine.delete(k); const sb = $('#sandbox').checked; $('#sandbox').checked = false; commit(k, v); $('#sandbox').checked = sb; return; }
  if (t.id === 'pushmine') { const sb = $('#sandbox').checked; $('#sandbox').checked = false; for (const [k, v] of [...mine.entries()]) { mine.delete(k); commit(k, v); } $('#sandbox').checked = sb; return; }
  if (t.id === 'dropmine') { mine.clear(); afterChange(); return; }
  if (t.id === 'copyjson') { const o = {}; for (const [k, x] of ov) o[k] = x.v; navigator.clipboard.writeText(JSON.stringify({ build: BUILD?.commit, changes: o }, null, 1)).then(() => toast('복사했어요 (' + ov.size + '개)'), () => toast('복사 못 함', true)); return; }
  if (t.id === 'toclaude') {
    const ch = [...ov.values()].slice(0, 60).map(o => ({ key: o.k, what: label(o.k), from: toGame(baseOf(o.k)), to: toGame(o.v) }));
    room?.sendToClaudeSession({ label: '밸런스 랩 변경값 ' + ov.size + '개', build: String(BUILD?.commit || ''), note: '이 값들을 balance.json 에 넣어 달라는 요청 (tools/bal.py lab)', changes: ch }).then(() => toast('Claude 대화창에 붙였어요. 보내면 반영해요.'), e => toast('보내지 못함: ' + (e?.message || e), true));
    return;
  }
  if (t.id === 'resetall') {
    if (t.dataset.sure !== '1') { t.dataset.sure = '1'; t.textContent = '정말요? 한 번 더 누르면 모두 기본값'; setTimeout(() => { t.dataset.sure = ''; t.textContent = '모두 기본값으로'; }, 4000); return; }
    t.dataset.sure = ''; t.textContent = '모두 기본값으로'; const sb = $('#sandbox').checked; $('#sandbox').checked = false; for (const k of [...ov.keys()]) commit(k, baseOf(k)); mine.clear(); $('#sandbox').checked = sb; return;
  }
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
$('#sandbox').addEventListener('change', e => { document.body.classList.toggle('sb', e.target.checked); room?.presence({ sb: e.target.checked }).catch(() => {}); toast(e.target.checked ? '나만 시험: 지금부터 바꾸는 값은 내 게임에만. "바뀐 값"에서 공유로 올릴 수 있어요.' : '공유 모드: 바꾸는 값이 모두에게 바로 들어가요.'); });
$('#build').addEventListener('change', e => { location.hash = 'b-' + e.target.value; location.reload(); });
setInterval(() => { patchRows(); }, 60000);

// ───────────── 시작 ─────────────
(async () => {
  try {
    builds = await (await fetch('builds.json', { cache: 'no-store' })).json();
    const want = location.hash.startsWith('#b-') ? location.hash.slice(3) : null;
    BUILD = builds.find(b => b.id === want) || builds[0];
    $('#build').innerHTML = builds.map(b => `<option value="${esc(b.id)}" ${b === BUILD ? 'selected' : ''}>${esc(b.label || b.id)}</option>`).join('');
    B = await (await fetch('builds/' + BUILD.id + '/balance.json', { cache: 'no-store' })).json();
  } catch (e) { $('#list').innerHTML = '<p class="empty">빌드 목록을 읽지 못했어요.</p>'; return; }
  renderCats(); renderList(); startGame(); connect();
})();
}
