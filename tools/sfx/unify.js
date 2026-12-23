// Final SFX transform: darker+crunch (crunch.js) then snap every pitched layer to A minor pentatonic (A C D E G),
// the notes shared by the battle music (A minor) and hub music (D minor), so cues never clash with music or each other.
// usage: node unify.js <plinkfx-dist> <sound> <pitchFactor>
const [,, dist, name, pf] = process.argv;
const { execFileSync } = require('child_process');
const s = JSON.parse(execFileSync('node', [__dirname + '/crunch.js', dist, name, pf]));
const PC = [0, 3, 5, 7, 10];               // semitones above A
const midi = f => 69 + 12 * Math.log2(f / 440), hz = m => 440 * Math.pow(2, (m - 69) / 12);
const snapM = m => { let best = null; for (let o = -60; o <= 60; o += 12) for (const p of PC) { const c = 69 + o + p; if (best === null || Math.abs(c - m) < Math.abs(best - m)) best = c; } return best; };
const snap = f => Math.round(hz(snapM(midi(f))) * 100) / 100;
const PITCHED = ['sine', 'triangle', 'square', 'saw', 'modal', 'pluck', 'metal', undefined];
for (const l of s.layers) {
  if (!PITCHED.includes(l.wave) || l.freq == null) continue;
  const base = snapM(midi(l.freq));
  if (l.arp) l.arp = l.arp.map(o => snapM(base + o) - base);
  l.freq = snap(l.freq);
  if (l.to != null && l.to > 20) l.to = snap(l.to);
  if (l.vib) l.vib = [l.vib[0], Math.min(l.vib[1], 0.15)];   // no wide wobble = stays in tune
}
s.vary = Math.min(s.vary ?? 0.4, 0.25);   // small pitch spread between variants
process.stdout.write(JSON.stringify(s));
