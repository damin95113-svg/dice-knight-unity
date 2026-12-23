# SFX v4 (2026-12-23): low, dry, crunchy, in one key
Pipeline per cue: plinkfx sound (plinkfx_map.json) -> darken.js (pitch down, darker filters, saw, minor) -> crunch.js (no reverb/echo, drive, 10-bit)
-> unify.js (extra pitch drop for bright cues using cent.txt = old brightness, snap all pitched layers to A minor pentatonic A C D E G,
   which fits battle music (A minor) and hub music (D minor), vibrato <= .15 st, variant spread <= .25 st)
-> plinkfx level --like -> render 44.1k -> ffmpeg lowpass 3500 x2 -> highpass 30 -> finish.py (lufsMax -20 UI/dice, -15 big hits, -17 rest; TP <= -1.5; fades).
Run render_v4.sh from this folder's parent layout (needs plinkfx@0.3.0, ffmpeg, python3).
