// 몬스터 SVG 정의 (64 격자, 외곽선 없음, 하이라이트 획 1개, 눈이 가장 밝은 점). s: 0 idle, 1 blink, 2 wind(공격 예고)
let uid = 0;
const DK = '#1a1020';
// 눈: side -1 왼쪽 / +1 오른쪽
function eye(x, y, r, s, side, c = '#ffe066', p = DK) {
  if (s === 1) return `<path d="M${x - r} ${y + r * .15}Q${x} ${y + r * .95} ${x + r} ${y + r * .15}" stroke="${p}" stroke-width="${Math.max(1.8, r * .55)}" fill="none" stroke-linecap="round"/>`;
  if (s === 2) {
    const ox = x + side * (r + .9), ix = x - side * (r + .9);
    return `<circle cx="${x}" cy="${y}" r="${r}" fill="#ff5a4f"/><ellipse cx="${x}" cy="${y + r * .1}" rx="${r * .32}" ry="${r * .7}" fill="${p}"/><circle cx="${x - r * .35}" cy="${y - r * .3}" r="${r * .26}" fill="#fff"/><path d="M${ox} ${y - r - 2.1}L${ix} ${y - r + 1.1}" stroke="${p}" stroke-width="${Math.max(2, r * .6)}" stroke-linecap="round"/>`;
  }
  return `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/><circle cx="${x}" cy="${y + r * .12}" r="${r * .5}" fill="${p}"/><circle cx="${x - r * .32}" cy="${y - r * .3}" r="${r * .26}" fill="#fff"/>`;
}
// 몸통: 본체 + 클립된 어두운 면(shade) + 하이라이트 획(hl)
function body(d, fill, shade = '', hl = '') {
  const id = 'c' + (uid++);
  return `<clipPath id="${id}"><path d="${d}"/></clipPath><path d="${d}" fill="${fill}"/><g clip-path="url(#${id})">${shade}</g>${hl}`;
}
const hl = (d, c = '#fff', w = 3) => `<path d="${d}" stroke="${c}" stroke-width="${w}" fill="none" stroke-linecap="round" opacity=".85"/>`;
const mouthOpen = (x, y, w, h, teeth = true, c = '#3a0d0a') => `<path d="M${x - w} ${y}Q${x} ${y + h * 1.6} ${x + w} ${y}Q${x} ${y - h * .25} ${x - w} ${y}Z" fill="${c}"/>${teeth ? `<path d="M${x - w * .55} ${y}l${w * .22} ${h * .55} ${w * .22}-${h * .55}ZM${x + w * .1} ${y}l${w * .22} ${h * .55} ${w * .22}-${h * .55}Z" fill="#fff"/>` : ''}`;

export const IDS = ['slime', 'bat', 'goblin', 'imp', 'skel', 'rune', 'split', 'slimelet', 'orc', 'priest', 'hexer', 'bomb', 'lich'];

const M = {
  slime: s => body('M5 57Q4 21 32 15Q60 21 59 57Z', '#59d17d', '<path d="M0 49Q32 43 64 49V64H0Z" fill="#3fb566"/><ellipse cx="46" cy="30" rx="8" ry="5" fill="#74e096" opacity=".35"/>', hl('M13 34Q17 25 27 21', '#d4ffe0')) +
    `<ellipse cx="17" cy="45" rx="4" ry="2.5" fill="#ff9fb0" opacity=".55"/><ellipse cx="47" cy="45" rx="4" ry="2.5" fill="#ff9fb0" opacity=".55"/>` +
    eye(24, 38, 4.2, s, -1, '#fff') + eye(40, 38, 4.2, s, 1, '#fff') +
    (s === 2 ? mouthOpen(32, 46, 6.5, 4) : '<path d="M27 46Q32 51 37 46" stroke="#1a1020" stroke-width="2.5" fill="none" stroke-linecap="round"/>') +
    '<ellipse cx="9" cy="58.2" rx="4" ry="1.6" fill="#59d17d"/><ellipse cx="55" cy="58.2" rx="4" ry="1.6" fill="#59d17d"/>',

  bat: s => '<path d="M32 28L2 16Q9 33 5 47Q9 41 14 44Q18 37 26 44ZM32 28L62 16Q55 33 59 47Q55 41 50 44Q46 37 38 44Z" fill="#5a3a9c"/><path d="M32 28L9 28M32 28L12 38M32 28L18 43M32 28L55 28M32 28L52 38M32 28L46 43" stroke="#43297a" stroke-width="1.6" fill="none"/>' +
    '<path d="M24 28L21 14L31 24ZM40 28L43 14L33 24Z" fill="#9a6ae0"/><path d="M25 26L23.5 18L29 24ZM39 26L40.5 18L35 24Z" fill="#e0a8ff"/>' +
    body('M32 22Q46 22 46 37Q46 51 32 53Q18 51 18 37Q18 22 32 22Z', '#9a6ae0', '<path d="M0 45Q32 40 64 45V64H0Z" fill="#7e52c4"/>', hl('M23 29Q28 25 34 25', '#d9c2ff', 2.4)) +
    eye(27, 36, 3.1, s, -1) + eye(37, 36, 3.1, s, 1) +
    (s === 2 ? '<path d="M27 43L37 43L35.5 51L32 45.5L28.5 51Z" fill="#3a0d0a"/><path d="M28.4 43l1.2 4.6 1.6-4.6M32.8 43l1.6 4.6 1.2-4.6" fill="#fff"/>' : '<path d="M28 43l1.6 4 1.6-4M32.8 43l1.6 4 1.6-4" fill="#fff"/><path d="M28 43H36" stroke="#1a1020" stroke-width="1.3"/>'),

  goblin: s => '<path d="M2 21L22 29L19 43ZM62 21L42 29L45 43Z" fill="#6f9a3e"/><path d="M6 24L19 30L18 37ZM58 24L45 30L46 37Z" fill="#c07a6a" opacity=".7"/>' +
    '<path d="M13 62Q13 50 32 49Q51 50 51 62Z" fill="#7a5233"/><path d="M26 49L32 56L38 49" stroke="#5a3a22" stroke-width="2.2" fill="none"/><circle cx="32" cy="57" r="1.8" fill="#ffc94a"/>' +
    body('M14 38Q14 20 32 20Q50 20 50 38Q50 54 32 54Q14 54 14 38Z', '#8fbf55', '<path d="M0 46Q32 41 64 46V64H0Z" fill="#76a644"/>', hl('M20 28Q25 23 32 23', '#d6f2a4')) +
    eye(25, 34, 4.8, s, -1) + eye(39, 34, 4.8, s, 1) +
    '<path d="M30 38L32 42L34 38Z" fill="#6f9a3e"/>' +
    (s === 2 ? mouthOpen(32, 46, 8, 5, true, '#2a0d0a') : '<path d="M23 46Q32 53 41 46" stroke="#2a1d14" stroke-width="2.5" fill="none" stroke-linecap="round"/><path d="M28 49l2 3.5 2-3.5" fill="#fff"/>'),

  imp: s => '<path d="M2 28H13M4 37H15M2 46H12" stroke="#ffb3a8" stroke-width="2.6" stroke-linecap="round"/><path d="M48 52Q61 54 58 40l4 2-2-7" stroke="#b8322a" stroke-width="3.2" fill="none" stroke-linecap="round"/>' +
    '<path d="M21 26L21 6L32 21ZM47 26L47 6L36 21Z" fill="#7a1a1a"/><path d="M23 22L22.5 11L28 20Z" fill="#c0392f"/><path d="M20 62Q20 51 34 51Q48 51 48 62Z" fill="#b8322a"/>' +
    body('M17 38Q17 22 34 22Q51 22 51 38Q51 54 34 54Q17 54 17 38Z', '#e2483d', '<path d="M0 47Q34 42 64 47V64H0Z" fill="#c23a30"/>', hl('M24 29Q29 25 36 25', '#ffc2b8')) +
    eye(27, 36, 3.6, s, -1) + eye(41, 36, 3.6, s, 1) + (s === 0 ? '<path d="M22 30L31 33M46 30L37 33" stroke="#3a0d0a" stroke-width="3" stroke-linecap="round"/>' : '') +
    (s === 2 ? mouthOpen(34, 45, 7.5, 5) : '<path d="M26 45Q34 52 42 45" stroke="#3a0d0a" stroke-width="2.6" fill="none" stroke-linecap="round"/><path d="M29 46l2 4 2-4M35 46l2 4 2-4" fill="#fff"/>'),

  skel: s => '<path d="M21 62V52H45V62Z" fill="#cfc6b0"/>' +
    body('M17 33Q17 10 33 10Q49 10 49 33Q49 41 43 43V53H23V43Q17 41 17 33Z', '#eee6d2', '<path d="M0 44Q33 40 64 44V64H0Z" fill="#d6ccb4"/>', hl('M23 20Q28 14 36 14', '#fff')) +
    (s === 1 ? '<path d="M22 31Q27 35 32 31M34 31Q39 35 44 31" stroke="#1a1020" stroke-width="2.4" fill="none" stroke-linecap="round"/>' :
      `<ellipse cx="27" cy="31" rx="5.2" ry="6.2" fill="#1a1020"/><ellipse cx="39" cy="31" rx="5.2" ry="6.2" fill="#1a1020"/><circle cx="27" cy="32" r="${s === 2 ? 2.6 : 1.8}" fill="${s === 2 ? '#ff5a4f' : '#7fe8ff'}"/><circle cx="39" cy="32" r="${s === 2 ? 2.6 : 1.8}" fill="${s === 2 ? '#ff5a4f' : '#7fe8ff'}"/>`) +
    (s === 2 ? '<path d="M21 23L31 28M45 23L35 28" stroke="#1a1020" stroke-width="3" stroke-linecap="round"/>' : '') +
    '<path d="M33 37l-2.6 5h5.2Z" fill="#1a1020"/><path d="M27 46V53M31 46V53M35 46V53M39 46V53" stroke="#a89d86" stroke-width="1.7"/>' +
    '<path d="M2 33H21V50Q21 57 11.5 62Q2 57 2 50Z" fill="#5d6b84"/><path d="M2 33H21V50Q21 57 11.5 62Z" fill="#4a5770"/><path d="M5 36H18V49Q18 54 11.5 58Q5 54 5 49Z" fill="none" stroke="#c0c8d6" stroke-width="2"/><path d="M11.5 38V56M6 45H17" stroke="#c0c8d6" stroke-width="1.6"/>',

  rune: s => '<rect x="4" y="22" width="13" height="23" rx="5.5" fill="#5a5670"/><rect x="47" y="22" width="13" height="23" rx="5.5" fill="#5a5670"/><rect x="5" y="24" width="4" height="14" rx="2" fill="#77728c" opacity=".6"/>' +
    body('M13 21Q13 12 22 12H42Q51 12 51 21V52Q51 60 43 60H21Q13 60 13 52Z', '#77728c', '<path d="M0 50H64V64H0Z" fill="#5f5a76"/>', hl('M17 18Q18 15 23 15H33', '#c8c3dc', 2.4)) +
    '<rect x="18" y="17" width="28" height="13" rx="4" fill="#5d5874"/>' +
    eye(26, 23.5, 3.1, s, -1, '#7fe8ff', '#10304a') + eye(38, 23.5, 3.1, s, 1, '#7fe8ff', '#10304a') +
    `<circle cx="32" cy="45" r="10.5" fill="#2a1f45" stroke="${s === 2 ? '#ff7fd0' : '#c38bff'}" stroke-width="3"/><path d="M32 37.5V52.5M25.5 41.5L38.5 48.5M38.5 41.5L25.5 48.5" stroke="${s === 2 ? '#ff7fd0' : '#c38bff'}" stroke-width="2.2"/>`,

  split: s => body('M3 58Q3 15 32 11Q61 15 61 58Z', '#4fb7e0', '<path d="M0 49Q32 43 64 49V64H0Z" fill="#3a9cc6"/>', hl('M11 31Q15 22 24 18', '#d4f4ff')) +
    '<path d="M32 12L29 22L35 31L30 41L34 51L32 58" stroke="#1f6f94" stroke-width="2.8" fill="none" stroke-linejoin="round"/>' +
    eye(18, 39, 3.2, s, -1, '#fff') + eye(25, 39, 3.2, s, -1, '#fff') + eye(39, 39, 3.2, s, 1, '#fff') + eye(46, 39, 3.2, s, 1, '#fff') +
    (s === 2 ? mouthOpen(32, 49, 9, 3.6, true, '#10202c') : '<path d="M20 48Q25 52 29 48M35 48Q39 52 44 48" stroke="#10202c" stroke-width="2.2" fill="none" stroke-linecap="round"/>'),

  slimelet: s => body('M12 57Q12 26 32 24Q52 26 52 57Z', '#82d6f2', '<path d="M0 50Q32 45 64 50V64H0Z" fill="#62bde0"/>', hl('M19 37Q22 31 28 29', '#f0fbff', 2.6)) +
    '<ellipse cx="19" cy="49" rx="3" ry="2" fill="#ff9fb0" opacity=".5"/><ellipse cx="45" cy="49" rx="3" ry="2" fill="#ff9fb0" opacity=".5"/>' +
    eye(26, 43, 3.4, s, -1, '#fff') + eye(38, 43, 3.4, s, 1, '#fff') +
    (s === 2 ? mouthOpen(32, 50, 4.5, 3, false, '#10202c') : '<path d="M29 50Q32 53 35 50" stroke="#10202c" stroke-width="2" fill="none" stroke-linecap="round"/>'),

  orc: s => '<path d="M5 62Q5 48 18 46H46Q59 48 59 62Z" fill="#7a4a2e"/><path d="M5 62Q5 48 18 46L22 62Z" fill="#6a3e26"/><path d="M16 48H48" stroke="#4a2c18" stroke-width="3"/><circle cx="32" cy="50" r="3" fill="#c0c8d6"/>' +
    body('M7 38Q7 10 32 10Q57 10 57 38Q57 56 32 56Q7 56 7 38Z', '#b5654a', '<path d="M0 46Q32 41 64 46V64H0Z" fill="#9a4f38"/>', hl('M15 22Q21 14 32 13', '#f0b9a0')) +
    '<path d="M2 29L11 24L12 37Z" fill="#9a4f38"/><path d="M62 29L53 24L52 37Z" fill="#9a4f38"/>' +
    (s === 1 ? '' : '<path d="M16 27L28 33M48 27L36 33" stroke="#3a140c" stroke-width="4.4" stroke-linecap="round"/>') +
    eye(25, 38, 3.6, s, -1, '#ffd23f', '#3a140c') + eye(39, 38, 3.6, s, 1, '#ffd23f', '#3a140c') +
    (s === 2 ? '<path d="M17 49Q32 59 47 49Q32 46 17 49Z" fill="#2a0d0a"/>' : '<path d="M18 50H46" stroke="#3a140c" stroke-width="3.2" stroke-linecap="round"/>') +
    '<path d="M19 50L22.5 38L27.5 50ZM45 50L41.5 38L36.5 50Z" fill="#fff4dc"/>',

  priest: s => '<path d="M32 3Q52 13 55 61H9Q12 13 32 3Z" fill="#4b5fc1"/><path d="M32 3Q12 13 9 61H20Q21 22 32 3Z" fill="#3b4ca3"/>' +
    '<path d="M32 3Q42 8 46 21" stroke="#9aaaf0" stroke-width="2.6" fill="none" stroke-linecap="round"/>' +
    '<ellipse cx="32" cy="29" rx="11.5" ry="12.5" fill="#121027"/>' +
    eye(28, 29, 2.6, s, -1, s === 2 ? '#d8ffe0' : '#9cf5ff', '#1a2a4a') + eye(36, 29, 2.6, s, 1, s === 2 ? '#d8ffe0' : '#9cf5ff', '#1a2a4a') +
    `<circle cx="32" cy="47" r="${s === 2 ? 8.5 : 7}" fill="#9cffb0" opacity="${s === 2 ? .55 : .3}"/><path d="M32 39V56M24.5 46H39.5" stroke="#ffe39a" stroke-width="3.8" stroke-linecap="round"/>` +
    '<path d="M9 61H55" stroke="#2f3d8a" stroke-width="3"/>',

  hexer: s => '<path d="M13 62Q15 40 32 38Q49 40 51 62Z" fill="#3a2458"/><path d="M13 62Q15 40 32 38L28 62Z" fill="#2c1944"/>' +
    body('M20 38Q20 24 32 24Q44 24 44 38Q44 49 32 49Q20 49 20 38Z', '#7fbf6a', '<path d="M0 43Q32 40 64 43V64H0Z" fill="#69a857"/>') +
    '<path d="M33 1L48 27H16Z" fill="#3a2458"/><path d="M33 1L16 27H27Z" fill="#2c1944"/><path d="M33 1Q40 8 43 17" stroke="#8a62c8" stroke-width="2.2" fill="none" stroke-linecap="round"/><rect x="10" y="25" width="44" height="5.5" rx="2.7" fill="#2a1840"/><rect x="26" y="25.8" width="12" height="3.8" rx="1" fill="#ffc94a"/>' +
    eye(27, 37, 3, s, -1) + eye(37, 37, 3, s, 1) +
    (s === 2 ? mouthOpen(32, 44, 4.6, 3.2, false, '#2a1d14') : '<path d="M27 43.5Q32 41.5 37 43.5" stroke="#2a1d14" stroke-width="2" fill="none" stroke-linecap="round"/>') +
    `<circle cx="53" cy="50" r="7.5" fill="#b06bff"/><circle cx="53" cy="50" r="${s === 2 ? 5.5 : 4}" fill="#d9b0ff" opacity=".6"/><circle cx="50.8" cy="47.8" r="2.3" fill="#fff"/>`,

  bomb: s => '<path d="M41 22Q46 12 54 10" stroke="#c9a46b" stroke-width="3.2" fill="none" stroke-linecap="round"/>' +
    '<path d="M16 56Q10 60 8 58M44 56Q50 60 56 58" stroke="#575468" stroke-width="3" fill="none" stroke-linecap="round"/>' +
    body('M10 40Q10 19 30 19Q50 19 50 40Q50 59 30 59Q10 59 10 40Z', '#2c2a35', '<path d="M0 50Q30 44 64 50V64H0Z" fill="#1d1b25"/>', '') +
    '<ellipse cx="21" cy="30" rx="6" ry="4.4" fill="#575468" transform="rotate(-30 21 30)"/>' +
    `<circle cx="30" cy="40" r="${s === 2 ? 14 : 0}" fill="#ff5a4f" opacity=".25"/>` +
    '<circle cx="54" cy="10" r="6" fill="#ff9f43"/><circle cx="54" cy="10" r="2.8" fill="#fff3b0"/>' +
    (s === 1 ? '<path d="M17 38L26 41M43 38L34 41" stroke="#ff5a4f" stroke-width="3" stroke-linecap="round"/>' :
      s === 2 ? '<path d="M16 34L26 40M44 34L34 40" stroke="#ff5a4f" stroke-width="3.6" stroke-linecap="round"/><circle cx="23" cy="42" r="3" fill="#ffe066"/><circle cx="37" cy="42" r="3" fill="#ffe066"/>' :
        '<path d="M19 37l8 3M41 37l-8 3" stroke="#ff5a4f" stroke-width="3" stroke-linecap="round"/><circle cx="23" cy="42" r="2.6" fill="#ffe066"/><circle cx="37" cy="42" r="2.6" fill="#ffe066"/>') +
    (s === 2 ? mouthOpen(30, 49, 6.5, 3.5, true, '#ff5a4f') : '<path d="M24 50Q30 46 36 50" stroke="#ff5a4f" stroke-width="2.6" fill="none" stroke-linecap="round"/>'),

  lich: s => '<path d="M57 39V63" stroke="#8a6a3c" stroke-width="3.2" stroke-linecap="round"/><path d="M53 36L57 28L61 36" stroke="#8a6a3c" stroke-width="2.4" fill="none"/><circle cx="57" cy="33" r="5.5" fill="#b06bff"/><circle cx="55.3" cy="31.3" r="1.8" fill="#fff"/>' +
    body('M9 63Q9 30 32 28Q55 30 55 63Z', '#3c2a63', '<path d="M9 63Q9 30 32 28L26 63Z" fill="#2c1d4d"/>', '') +
    '<path d="M32 40V62" stroke="#ffc94a" stroke-width="2.2"/><path d="M20 63Q22 54 32 52Q42 54 44 63" stroke="#ffc94a" stroke-width="1.8" fill="none" opacity=".7"/>' +
    body('M19 27Q19 10 32 10Q45 10 45 27Q45 34 41 36V41H23V36Q19 34 19 27Z', '#e6dcf5', '<path d="M0 36Q32 32 64 36V64H0Z" fill="#cfc2e6"/>', hl('M23 17Q27 13 33 13', '#fff', 2.2)) +
    '<path d="M19 13L21 2L26.5 8L32 -.5L37.5 8L43 2L45 13Z" fill="#ffc94a"/><path d="M19 13H45V16H19Z" fill="#e0a526"/><circle cx="32" cy="9" r="1.7" fill="#b06bff"/>' +
    (s === 1 ? '<path d="M23 25Q27 28 31 25M33 25Q37 28 41 25" stroke="#b06bff" stroke-width="2.4" fill="none" stroke-linecap="round"/>' :
      `<circle cx="27" cy="25" r="${s === 2 ? 4.4 : 3.6}" fill="${s === 2 ? '#ff5a4f' : '#b06bff'}"/><circle cx="37" cy="25" r="${s === 2 ? 4.4 : 3.6}" fill="${s === 2 ? '#ff5a4f' : '#b06bff'}"/><circle cx="26" cy="24" r="1.2" fill="#fff"/><circle cx="36" cy="24" r="1.2" fill="#fff"/>`) +
    (s === 2 ? '<path d="M21 20L30 24M43 20L34 24" stroke="#2a1840" stroke-width="2.6" stroke-linecap="round"/>' : '') +
    '<path d="M27 36.5V41M31 36.5V41M35 36.5V41" stroke="#8d82a8" stroke-width="1.5"/>',

  knight: s => '<path d="M32 11V3" stroke="#ff5a4f" stroke-width="6.5" stroke-linecap="round"/><path d="M32 6Q40 2 44 8" stroke="#c23a30" stroke-width="4" fill="none" stroke-linecap="round"/>' +
    body('M12 61V34Q12 11 32 9Q52 11 52 34V61Z', '#9aa7bd', '<path d="M12 61V34Q12 11 32 9L28 61Z" fill="#7c8aa3"/><path d="M0 52H64V64H0Z" fill="#8795ad"/>', hl('M20 21Q32 14 44 21', '#dfe6f2')) +
    '<rect x="17" y="29" width="30" height="7" rx="3.5" fill="#1a1428"/>' +
    (s === 1 ? '' : '<circle cx="26" cy="32.5" r="1.8" fill="#9cf5ff"/><circle cx="38" cy="32.5" r="1.8" fill="#9cf5ff"/>') +
    '<path d="M32 36V51M12 46H52" stroke="#6f7c93" stroke-width="3"/><circle cx="32" cy="46" r="3.2" fill="#ffc94a"/>',

  mystic: s => '<circle cx="50" cy="12" r="7.5" fill="#6b4aa8"/><path d="M50 12m-4 0a4 4 0 1 1 4 4M50 12m-1.6 0a1.6 1.6 0 1 1 1.6 1.6" stroke="#c9a7ff" stroke-width="1.5" fill="none" stroke-linecap="round"/>' +
    body('M10 61V40Q10 8 32 6Q54 8 54 40V61Z', '#4a3578', '<path d="M10 61V40Q10 8 32 6L26 61Z" fill="#392860"/><path d="M0 52H64V64H0Z" fill="#41306b"/>', hl('M19 20Q32 11 45 20', '#c9a7ff')) +
    '<path d="M32 20Q47 22 47 38Q47 50 32 52Q17 50 17 38Q17 22 32 20Z" fill="#150d24"/>' +
    (s === 1 ? '<path d="M22 37Q26 40 30 37M34 37Q38 40 42 37" stroke="#c9a7ff" stroke-width="2" fill="none" stroke-linecap="round"/>' :
      '<circle cx="26" cy="37" r="2.8" fill="#e6d4ff"/><circle cx="38" cy="37" r="2.8" fill="#e6d4ff"/><circle cx="25.2" cy="36.2" r=".9" fill="#fff"/><circle cx="37.2" cy="36.2" r=".9" fill="#fff"/>') +
    '<path d="M25 46Q32 49 39 46" stroke="#6b4aa8" stroke-width="1.8" fill="none" stroke-linecap="round"/>',

  monk: s => body('M8 61V40Q8 12 32 10Q56 12 56 40V61Z', '#d9cfc0', '<path d="M8 61V40Q8 12 32 10L26 61Z" fill="#c2b6a5"/><path d="M0 54H64V64H0Z" fill="#b8ab99"/>', '') +
    body('M17 29Q17 14 32 14Q47 14 47 29Q47 40 41 43H23Q17 40 17 29Z', '#f0d4c0', '<path d="M0 36Q32 33 64 36V64H0Z" fill="#e0bba4"/>', hl('M22 21Q27 17 33 17', '#fff', 2.2)) +
    '<path d="M16 28Q16 10 32 10Q48 10 48 28Q44 19 32 19Q20 19 16 28Z" fill="#8a6f5a"/>' +
    (s === 1 ? '<path d="M24 30Q27 33 30 30M34 30Q37 33 40 30" stroke="#1a1020" stroke-width="2" fill="none" stroke-linecap="round"/>' :
      '<circle cx="27" cy="31" r="2.6" fill="#ffe066"/><circle cx="37" cy="31" r="2.6" fill="#ffe066"/><circle cx="27" cy="31.3" r="1.3" fill="#1a1020"/><circle cx="37" cy="31.3" r="1.3" fill="#1a1020"/><circle cx="26.2" cy="30.3" r=".7" fill="#fff"/><circle cx="36.2" cy="30.3" r=".7" fill="#fff"/>') +
    '<path d="M28 38Q32 40.5 36 38" stroke="#b5705f" stroke-width="1.8" fill="none" stroke-linecap="round"/>' +
    [[21, 47, 2.2], [24.5, 52, 2.2], [32, 55, 3], [39.5, 52, 2.2], [43, 47, 2.2]].map(([x, y, r]) => `<circle cx="${x}" cy="${y}" r="${r}" fill="#ff8fb1"/>`).join('') +
    '<rect x="47" y="46" width="7" height="10" rx="3" fill="#7fcf9a"/><rect x="48.5" y="43" width="4" height="4" fill="#ff8fb1"/><path d="M49 50V54" stroke="#e6ffee" stroke-width="1.4" stroke-linecap="round"/>',
};

const FILTER = '<filter id="ps" x="-10%" y="-10%" width="125%" height="125%"><feDropShadow dx="0.7" dy="1.1" stdDeviation="0" flood-color="#0B0814" flood-opacity="0.55"/></filter>';
export function svg(id, s) { uid = 0; return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="512" height="512"><defs>${FILTER}</defs><g filter="url(#ps)">${M[id](s)}</g></svg>`; }
export const hasChar = ['knight', 'mystic', 'monk'];
