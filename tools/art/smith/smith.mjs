// 대장장이·모루·캐릭터 초상 SVG (art-bible §4, §4-1). 64 그리드, 외곽선 없음, 하이라이트 획 1개, 눈은 가장 밝은 점.
const FILTER = '<filter id="ps" x="-10%" y="-10%" width="125%" height="125%"><feDropShadow dx="0.7" dy="1.1" stdDeviation="0" flood-color="#0B0814" flood-opacity="0.55"/></filter>';
// 실루엣: RGB를 Line(#4a3f66)로 고정, 알파만 유지
const SIL = '<filter id="sil"><feColorMatrix type="matrix" values="0 0 0 0 .29  0 0 0 0 .247  0 0 0 0 .4  0 0 0 1 0"/></filter>';
const hl = (d, c = '#fff', w = 2) => `<path d="${d}" stroke="${c}" stroke-width="${w}" fill="none" stroke-linecap="round" opacity=".55"/>`;
const wrap = (inner, sil) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="512" height="512"><defs>${FILTER}${SIL}</defs><g${sil ? ' filter="url(#sil)"' : ''}><g filter="url(#ps)">${inner}</g></g></svg>`;

// 대장장이: s 0 idle / 1 blink / 2 hammer up / 3 hammer down
function smith(s) {
  const ang = [62, 62, -8, 100][s];
  const hammer = `<g transform="rotate(${ang} 41 43)"><rect x="39.6" y="29" width="3.4" height="15" rx="1.4" fill="#8a6a3c"/><rect x="36" y="20" width="10" height="10" rx="1.6" fill="#f6ecd6"/><rect x="36" y="27.5" width="10" height="2.5" fill="#d6c7a4"/><circle cx="39.5" cy="23.5" r="1.1" fill="#2a1d14"/><circle cx="42.5" cy="26.5" r="1.1" fill="#2a1d14"/><circle cx="39.5" cy="26.5" r="1.1" fill="#2a1d14"/><circle cx="42.5" cy="23.5" r="1.1" fill="#2a1d14"/></g>`;
  const eye = s === 1 ? '<path d="M34.5 22.5H40.5" stroke="#ff9f43" stroke-width="2.2" stroke-linecap="round"/>' : '<circle cx="37.5" cy="22.5" r="2.4" fill="#ff9f43"/><circle cx="36.8" cy="21.8" r=".8" fill="#fff3b0"/>';
  const squash = s === 3 ? 'transform="translate(0 1.2)"' : s === 2 ? 'transform="translate(0 -.6)"' : '';
  return '<ellipse cx="25" cy="63" rx="22" ry="2.2" fill="#0B0814" opacity=".35"/>' +
    `<g ${squash}>` +
    // 왼팔(뒤)
    '<path d="M11 46L8 57" stroke="#b97d5a" stroke-width="7.5" stroke-linecap="round"/>' +
    // 몸: 둥근 사다리꼴
    '<path d="M4 62Q4 37 25 35Q46 37 46 62Z" fill="#7b5a48"/><path d="M4 62Q4 37 25 35L21 62Z" fill="#664a3b"/>' + hl('M10 45Q13 40 19 38', '#e8c8a8') +
    // 앞치마(가죽 네모)
    '<rect x="14" y="42" width="22" height="20" rx="2.5" fill="#4e3322"/><rect x="14" y="55" width="22" height="7" fill="#3d2818"/><circle cx="17" cy="46" r="1.2" fill="#c0c8d6"/><circle cx="33" cy="46" r="1.2" fill="#c0c8d6"/><path d="M17 36L21 42M33 36L29 42" stroke="#3d2818" stroke-width="2.2"/>' +
    // 머리
    '<path d="M13 24Q13 10 25 10Q37 10 37 24Q37 36 25 36Q13 36 13 24Z" fill="#c98f6b"/><path d="M0 28Q25 24 50 28V40H0Z" fill="#b97d5a" opacity="0"/>' +
    '<path d="M13.5 27Q13 36 25 37Q37 36 36.5 27Q31 33 25 32Q19 33 13.5 27Z" fill="#3a2a22"/>' +
    '<path d="M13 22Q13 9 25 9Q37 9 37 22Q31 15 25 15Q19 15 13 22Z" fill="#3a2a22"/>' + hl('M17 14Q21 11 26 11', '#c9a07a') +
    // 용접 가리개(왼쪽 눈) + 오른쪽 Ember 눈
    '<circle cx="19.5" cy="22.5" r="5.6" fill="#5d6b84"/><circle cx="19.5" cy="22.5" r="3.8" fill="#1a1428"/><circle cx="18.2" cy="21.2" r="1.2" fill="#9cf5ff" opacity=".8"/><path d="M13 17.5L26 15" stroke="#3d2818" stroke-width="2.2" stroke-linecap="round" opacity="0"/>' + eye +
    '<path d="M22 29Q25 31 29 29" stroke="#3a2a22" stroke-width="1.6" fill="none" stroke-linecap="round" opacity="0"/>' +
    '</g>' +
    // 오른팔 + 망치
    '<path d="M36 46L41 43" stroke="#c98f6b" stroke-width="7" stroke-linecap="round"/>' + hammer + '<circle cx="41" cy="43" r="3.6" fill="#c98f6b"/>';
}

// 모루: 220x120 뷰박스, 윗면 정사각이 주사위 면(상아 1.3u)이 올라가는 곳
export function anvilSvg() {
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 220 120" width="440" height="240"><defs>${FILTER}</defs><g filter="url(#ps)">` +
    '<path d="M34 112H186L176 94Q160 90 150 82H70Q60 90 44 94Z" fill="#46526a"/><path d="M34 112H110V90H70Q60 90 44 94Z" fill="#3b455b" opacity=".6"/>' +
    '<path d="M62 82L66 62H150L158 82Z" fill="#5d6b84"/>' +
    '<path d="M18 40Q18 32 28 32H192Q206 32 208 40L190 60H30Z" fill="#6f7c93"/><path d="M18 40Q18 32 28 32H192L190 40H20Z" fill="#8795ad"/>' +
    '<path d="M22 40Q24 35 30 35H100" stroke="#dfe6f2" stroke-width="3" fill="none" stroke-linecap="round" opacity=".7"/>' +
    '<path d="M208 40Q222 40 214 52L190 60Z" fill="#5d6b84"/>' +
    '</g></svg>';
}

const body = (d, fill, shade) => `<path d="${d}" fill="${fill}"/>${shade}`;
const dot = (x, y, r, c) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/>`;

// 초상: 도박사 / 사냥꾼 / 폭풍술사. s 0 idle, 1 blink
const CH = {
  gambler: s =>
    body('M12 62V40Q12 24 32 24Q52 24 52 40V62Z', '#c2477a', '<path d="M12 62V40Q12 24 32 24L27 62Z" fill="#a03662"/><path d="M0 54H64V64H0Z" fill="#8a2d52" opacity=".7"/>') +
    '<path d="M17 36H47V47Q32 53 17 47Z" fill="#e8b48e"/>' +
    '<path d="M2 28Q32 14 62 28Q62 34 52 34H12Q2 34 2 28Z" fill="#2a1d3a"/><path d="M14 30Q14 6 32 6Q50 6 50 30Z" fill="#35244a"/><path d="M14 27H50V32H14Z" fill="#ffc94a"/>' + hl('M20 14Q28 8 36 9', '#9a7ac8') +
    (s === 1 ? '<path d="M24 41H30M35 41H41" stroke="#2a1d14" stroke-width="2" stroke-linecap="round"/>' : dot(27, 41, 2, '#2a1d14') + dot(38, 41, 2, '#2a1d14') + dot(27.6, 40.4, .7, '#fff')) +
    '<rect x="30" y="46" width="8" height="8" rx="1.4" fill="#f6ecd6" transform="rotate(14 34 50)"/><circle cx="32.5" cy="48.5" r="1" fill="#2a1d14"/><circle cx="36" cy="52" r="1" fill="#2a1d14"/>',
  hunter: s =>
    '<path d="M50 4L54 16L46 14Z" fill="#c0c8d6"/><path d="M50 14L52 52" stroke="#8a6a3c" stroke-width="2.6" stroke-linecap="round"/>' +
    body('M10 62V42Q10 26 32 24Q54 26 54 42V62Z', '#6e5a3c', '<path d="M10 62V42Q10 26 32 24L26 62Z" fill="#584630"/><path d="M0 54H64V64H0Z" fill="#4a3a26" opacity=".7"/>') +
    '<path d="M32 38V62" stroke="#d08b5b" stroke-width="2.4"/>' +
    '<path d="M14 36Q14 16 33 1Q50 16 50 36Q50 44 32 46Q14 44 14 36Z" fill="#d08b5b"/><path d="M14 36Q14 16 33 1L26 44Q14 42 14 36Z" fill="#b5724a"/>' + hl('M25 18Q29 11 33 8', '#f0c8a0') +
    '<ellipse cx="32" cy="36" rx="13" ry="8" fill="#1a1428"/>' +
    (s === 1 ? '<path d="M24 36H29M35 36H40" stroke="#ffc94a" stroke-width="2" stroke-linecap="round"/>' : dot(26.5, 36, 2.2, '#ffe39a') + dot(37.5, 36, 2.2, '#ffe39a')),
  storm: s =>
    '<path d="M20 22L12 8L19 11L15 0L26 14L22 14Z" fill="#3fd0c0"/><path d="M44 22L52 8L45 11L49 0L38 14L42 14Z" fill="#3fd0c0"/><path d="M32 16L27 2L33 6L32 -2L38 10L35 12Z" fill="#7ff0e4"/>' +
    body('M11 62V42Q11 30 32 28Q53 30 53 42V62Z', '#27486b', '<path d="M11 62V42Q11 30 32 28L26 62Z" fill="#1d3552"/><path d="M0 54H64V64H0Z" fill="#183049" opacity=".7"/>') +
    '<path d="M22 50L30 44L27 52L36 46" stroke="#3fd0c0" stroke-width="2.2" fill="none" stroke-linecap="round" stroke-linejoin="round"/>' +
    body('M17 28Q17 14 32 14Q47 14 47 28Q47 40 32 40Q17 40 17 28Z', '#dcc8b4', '<path d="M0 32Q32 28 64 32V64H0Z" fill="#c3ad98" opacity="0"/>') + hl('M22 21Q28 17 35 17', '#fff') +
    '<path d="M17 24Q32 8 47 24Q40 18 32 18Q24 18 17 24Z" fill="#3fd0c0"/>' +
    (s === 1 ? '<path d="M23 29H29M35 29H41" stroke="#3fd0c0" stroke-width="2" stroke-linecap="round"/>' : dot(26, 29, 2.6, '#3fd0c0') + dot(38, 29, 2.6, '#3fd0c0') + dot(25.3, 28.3, .8, '#fff') + dot(37.3, 28.3, .8, '#fff')),
};

export const SMITH_FRAMES = ['smith', 'smith_blink', 'smith_up', 'smith_down'];
export const CHAR_IDS = Object.keys(CH);
export const smithSvg = s => wrap(smith(s));
export const charSvg = (id, s, sil) => wrap(CH[id](s), sil);
