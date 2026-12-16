// 사용: node tools/art/smith/export.mjs   → Assets/Resources/Art/smith*.png, char_{gambler,hunter,storm}(_blink,_sil).png, tools/art/smith/contact.png
// char_knight 는 W-board 몫이라 건드리지 않는다. 래스터는 헤드리스 Edge (투명 배경).
import { writeFileSync, mkdirSync, existsSync, rmSync, statSync, unlinkSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { resolve, dirname } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import os from 'node:os';
import { smithSvg, anvilSvg, charSvg, SMITH_FRAMES, CHAR_IDS } from './smith.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const out = resolve(here, '../../../Assets/Resources/Art');
const tmp = resolve(os.tmpdir(), 'dk_art_smith'); mkdirSync(tmp, { recursive: true }); mkdirSync(out, { recursive: true });
const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
const sleep = ms => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
const win = p => p.replace(/\//g, '\\');
function shot(html, png, w, h, bg = '00000000') {
  const prof = resolve(tmp, 'prof_' + Math.random().toString(36).slice(2));
  if (existsSync(png)) unlinkSync(png);
  const page = resolve(tmp, 'p_' + Math.random().toString(36).slice(2) + '.html'); writeFileSync(page, html);
  try { execFileSync(EDGE, ['--headless=new', '--disable-gpu', '--hide-scrollbars', `--default-background-color=${bg}`, `--user-data-dir=${win(prof)}`, `--window-size=${w},${h}`, `--screenshot=${win(png)}`, pathToFileURL(page).href], { stdio: 'ignore', timeout: 30000 }); }
  catch (e) { if (!existsSync(png)) throw e; }
  let last = -1; for (let i = 0; i < 300; i++) { sleep(100); if (existsSync(png)) { const z = statSync(png).size; if (z > 0 && z === last) break; last = z; } }
  if (!existsSync(png)) throw new Error('no output ' + png);
  try { rmSync(prof, { recursive: true, force: true }); } catch {}
}
const page = s => `<!doctype html><html><body style="margin:0;background:transparent;overflow:hidden">${s}</body></html>`;
SMITH_FRAMES.forEach((n, s) => { shot(page(smithSvg(s)), resolve(out, n + '.png'), 512, 512); console.log('ok', n); });
shot(page(anvilSvg()), resolve(out, 'smith_anvil.png'), 440, 240); console.log('ok smith_anvil');
for (const id of CHAR_IDS) {
  shot(page(charSvg(id, 0)), resolve(out, 'char_' + id + '.png'), 512, 512);
  shot(page(charSvg(id, 1)), resolve(out, 'char_' + id + '_blink.png'), 512, 512);
  shot(page(charSvg(id, 0, true)), resolve(out, 'char_' + id + '_sil.png'), 512, 512); console.log('ok', id);
}
const names = [...SMITH_FRAMES, ...CHAR_IDS.flatMap(i => ['char_' + i, 'char_' + i + '_sil'])];
const cell = 200; let h = `<div style="position:relative;width:${cell * 5}px;height:${cell * 2}px;background:#1e1830">`;
names.forEach((n, k) => { h += `<img src="${pathToFileURL(resolve(out, n + '.png')).href}" style="position:absolute;left:${(k % 5) * cell}px;top:${Math.floor(k / 5) * cell}px;width:${cell}px;height:${cell}px">`; });
h += `<img src="${pathToFileURL(resolve(out, 'smith_anvil.png')).href}" style="position:absolute;left:${3 * cell}px;top:${cell}px;width:${cell * 2}px;height:${cell * 240 / 440}px">`;
shot(page(h + '</div>'), resolve(here, 'contact.png'), cell * 5, cell * 2, '1e1830ff'); console.log('contact done');
