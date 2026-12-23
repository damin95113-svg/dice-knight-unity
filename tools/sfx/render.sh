#!/bin/bash
# plinkfx 0.3.0 (CC0 sounds) → Assets/Resources/Sfx/<cue><v>.wav, 44.1kHz mono 16-bit.
# Run from repo root: npm i plinkfx@0.3.0 (anywhere) then  bash tools/sfx/render.sh <path-to-plinkfx-cli.js>
CLI=${1:-node_modules/plinkfx/dist/cli.js}; DIR=$(dirname "$0"); OUT=Assets/Resources/Sfx
V4="ui_click ui_hover tile_pop turn_tick dice_rattle dice_land dice_clack die_bounce die_pick die_place hit hurt block_clang kill_pop strike_whoosh scrap_get scrap_tally armor_clank enemy_lunge thorns"
node -e 'const m=require(process.argv[1]);for(const k in m)console.log(k+" "+m[k])' "$(realpath $DIR/plinkfx_map.json)" | while read cue snd; do
  n=1; for x in $V4; do [ "$x" = "$cue" ] && n=4; done
  for ((v=0; v<n; v++)); do node "$CLI" render "$snd" --variant $v --rate 44100 -o $OUT/$cue$v.wav >/dev/null || echo FAIL $cue $snd; done
done
