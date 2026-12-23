// Darken a plinkfx sound: lower pitch, darker filters, saw instead of chip square, minor arps, bigger room.
// usage: node darken.js <plinkfx-cli-dir> <sound> <pitchFactor> > out.json
const [,, dist, name, pf] = process.argv;
const { execFileSync } = require('child_process');
const s = JSON.parse(execFileSync('node', [dist + '/cli.js', 'show', name]));
const P = +pf;
const minor = o => { const r = ((o % 12) + 12) % 12; return [4, 9, 11].includes(r) ? o - 1 : o; };
const mul = (l, k, f) => { if (l[k] != null) l[k] = Math.round(l[k] * f); };
for (const l of s.layers) {
  mul(l, 'freq', P); mul(l, 'to', P);
  for (const k of ['lp', 'lpTo']) mul(l, k, Math.min(1, P * 0.85));
  for (const k of ['hp', 'hpTo', 'bp', 'bpTo']) mul(l, k, P);
  if (l.formant) l.formant = l.formant.map(f => Math.round(f * 0.85));
  if (l.arp) l.arp = l.arp.map(minor);
  if (l.wave === 'square') { l.wave = 'saw'; delete l.duty; l.lp = Math.min(l.lp || 2600, 2600); }
  const noisy = ['noise', 'crunch', 'metal'].includes(l.wave);
  if (noisy && !l.lp && !l.bp) l.lp = Math.round(7000 * P);
  if (l.d != null) l.d = +(l.d * 1.15).toFixed(4);
}
delete s.bits; delete s.rate;

delete s.verb; delete s.echo;
for (const l of s.layers) { const tonal = !["noise","pink","brown","crunch"].includes(l.wave); l.drive = Math.max(l.drive || 0, tonal ? 2.5 : 1.5); if (l.d != null) l.d = +(l.d / 1.15 * 0.9).toFixed(4); }
s.bits = 10;
s.vary = Math.min(s.vary ?? 0.4, 0.8);
process.stdout.write(JSON.stringify(s));
