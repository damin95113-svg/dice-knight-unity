// 사용: node tools/art/export.mjs [id ...]   → Assets/Resources/Art/mon_*.png, char_knight*.png, tools/art/contact.png
// 헤드리스 Edge로 SVG 페이지를 래스터(투명 배경). 프로필 폴더는 TEMP 아래.
import { writeFileSync, mkdirSync, existsSync, rmSync, statSync, unlinkSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { resolve, dirname } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import os from 'node:os';
import { svg, IDS } from './monsters.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const out = resolve(here, '../../Assets/Resources/Art');
const tmp = resolve(os.tmpdir(), 'dk_art'); mkdirSync(tmp, { recursive: true }); mkdirSync(out, { recursive: true });
const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const sleep = ms => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
const win = p => p.replace(/\//g, '\\');

function shot(html, png, w, h, bg = '00000000') {
  const prof = resolve(tmp, "prof_" + Math.random().toString(36).slice(2));
  if (existsSync(png)) unlinkSync(png);
  const page = resolve(tmp, 'p_' + Math.random().toString(36).slice(2) + '.html'); writeFileSync(page, html);
  try {
    execFileSync(EDGE, ['--headless=new', '--disable-gpu', '--hide-scrollbars', `--default-background-color=${bg}`, `--user-data-dir=${win(prof)}`, `--window-size=${w},${h}`, `--screenshot=${win(png)}`, pathToFileURL(page).href], { stdio: 'ignore', timeout: 30000 });
  } catch (e) { if (!existsSync(png)) throw e; }
  // Edge 런처는 바로 반환하고 스크린샷은 뒤에서 쓴다 → 파일이 안정될 때까지 기다림
  let last = -1; for (let i = 0; i < 300; i++) { sleep(100); if (existsSync(png)) { const z = statSync(png).size; if (z > 0 && z === last) break; last = z; } }
  if (!existsSync(png)) throw new Error('no output ' + png);
  try { rmSync(prof, { recursive: true, force: true }); } catch {}
}
const page = s => `<!doctype html><html><body style="margin:0;background:transparent;overflow:hidden">${s}</body></html>`;
const only = process.argv.slice(2);
const jobs = [...IDS.map(i => ['mon_' + i, i]), ['char_knight', 'knight'], ['char_mystic', 'mystic'], ['char_monk', 'monk']].filter(([, i]) => !only.length || only.includes(i));
for (const [name, id] of jobs) {
  const isChar = name.startsWith('char_');
  [['', 0], ['_blink', 1], ...(isChar ? [] : [['_wind', 2]])].forEach(([suf, s]) => shot(page(svg(id, s)), resolve(out, name + suf + '.png'), 512, 512));
  if (isChar && id !== 'knight') shot(page(svg(id, 0).replace(/(fill|stroke)="#[0-9a-fA-F]{3,6}"/g, '$1="#9388aa"').replace(/ opacity="\.\d+"/g, '')), resolve(out, name + '_sil.png'), 512, 512);
  console.log('ok', name);
}
// 컨택트 시트: 한 줄에 2마리 x (idle, blink, wind)
const all = [...IDS.map(i => 'mon_' + i), 'char_knight'];
const cell = 170, cols = 6, rows = Math.ceil(all.length / 2);
let h = `<div style="position:relative;width:${cols * cell}px;height:${rows * cell}px;background:#1e1830;font:12px sans-serif;color:#a79cc4">`;
all.forEach((n, k) => ['', '_blink', '_wind'].forEach((suf, j) => {
  if (n === 'char_knight' && suf === '_wind') return;
  h += `<img src="${pathToFileURL(resolve(out, n + suf + '.png')).href}" style="position:absolute;left:${(k % 2) * 3 * cell + j * cell}px;top:${Math.floor(k / 2) * cell}px;width:${cell}px;height:${cell}px">`;
}));
shot(page(h + '</div>'), resolve(here, 'contact.png'), cols * cell, rows * cell, '1e1830ff');
console.log('contact done');
