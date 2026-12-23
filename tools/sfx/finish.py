# Same loudness band per group (lufsMax), true peak <= -1.5 dB, 15 ms fade-out, 2 ms fade-in.
import json, subprocess, glob, wave, array, os, sys
D = 'node_modules/plinkfx/dist/cli.js'
UI = "ui_click ui_hover ui_deny tile_pop turn_tick dice_clack die_bounce die_pick die_place die_return die_tip lock_on lock_off card_deal hub_select bomb_tick scrap_tally dice_rattle dice_land".split()
BIG = "hit bomb_boom kill_pop hurt block_clang title_stamp land_thud drop_thud anvil_strike".split()
def target(c): return -20 if c in UI else -15 if c in BIG else -17
for f in sorted(glob.glob(sys.argv[1] + '/*.wav')):
    c = os.path.basename(f)[:-5]
    m = json.loads(subprocess.check_output(['node', D, 'measure', f, '--json']))
    g = target(c) - m['lufsMax']; g = min(g, -1.5 - m['truePeak']); k = 10 ** (g / 20)
    w = wave.open(f); p = w.getparams(); a = array.array('h', w.readframes(p.nframes)); w.close()
    n = len(a); fo = int(0.015 * p.framerate); fi = int(0.002 * p.framerate)
    for i in range(n):
        e = 1.0
        if i < fi: e = i / fi
        if i >= n - fo: e = min(e, (n - 1 - i) / fo)
        a[i] = max(-32768, min(32767, int(a[i] * k * e)))
    w = wave.open(f, 'wb'); w.setparams(p); w.writeframes(a.tobytes()); w.close()
