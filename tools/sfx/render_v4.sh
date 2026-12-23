D=node_modules/plinkfx/dist; mkdir -p j5 out5; rm -f out5/*
V4="ui_click ui_hover tile_pop turn_tick dice_rattle dice_land dice_clack die_bounce die_pick die_place hit hurt block_clang kill_pop strike_whoosh scrap_get scrap_tally armor_clank enemy_lunge thorns"
HI="ui_click ui_hover ui_deny tile_pop turn_tick dice_clack die_bounce die_pick die_place die_return die_tip lock_on lock_off card_deal hub_select bomb_tick"
LO="bomb_boom land_thud drop_thud depart title_stamp hex_land forge_ambient"
JG="victory defeat floor_clear floor_banner relic_get char_unlock heal_chime rest face_unlock combo_pair combo_straight combo_triple charge_chime"
node -e 'const m=require("./plinkfx_map.json");for(const k in m)console.log(k+" "+m[k])' | while read cue snd; do
  n=1; for x in $V4; do [ "$x" = "$cue" ] && n=4; done
  p=0.63; for x in $HI; do [ "$x" = "$cue" ] && p=0.72; done; for x in $LO; do [ "$x" = "$cue" ] && p=0.8; done; for x in $JG; do [ "$x" = "$cue" ] && p=0.75; done
  c=$(awk -v k=$cue '$2==k{print $1}' cent.txt)
  x=$(python3 -c "c=$c;print(round(max(0.5,min(1,(1600/c)**0.8)),3) if c>1600 else 1)")
  p=$(python3 -c "print(round($p*$x,4))")
  echo "$cue $c x=$x p=$p" >> j5/log.txt
  node unify.js $D $snd $p > j5/$cue.json
  node $D/cli.js level j5/$cue.json --like $snd >/dev/null 2>&1 || echo LVFAIL $cue
  lpf=3500
  for ((v=0; v<n; v++)); do node $D/cli.js render j5/$cue.json --variant $v --rate 44100 -o /tmp/claude-0/pfx/tmp.wav >/dev/null || echo FAIL $cue
    ffmpeg -nostdin -loglevel error -y -i /tmp/claude-0/pfx/tmp.wav -af "lowpass=f=$lpf,lowpass=f=$lpf" -c:a pcm_s16le out5/$cue$v.wav; done
done
