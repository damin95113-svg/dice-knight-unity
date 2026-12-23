D=node_modules/plinkfx/dist; mkdir -p j3 out3; rm -f out3/*
V4="ui_click ui_hover tile_pop turn_tick dice_rattle dice_land dice_clack die_bounce die_pick die_place hit hurt block_clang kill_pop strike_whoosh scrap_get scrap_tally armor_clank enemy_lunge thorns"
HI="ui_click ui_hover ui_deny tile_pop turn_tick dice_clack die_bounce die_pick die_place die_return die_tip lock_on lock_off card_deal hub_select bomb_tick"
LO="bomb_boom land_thud drop_thud depart title_stamp hex_land forge_ambient"
JG="victory defeat floor_clear floor_banner relic_get char_unlock heal_chime rest face_unlock combo_pair combo_straight combo_triple charge_chime"
node -e 'const m=require("./plinkfx_map.json");for(const k in m)console.log(k+" "+m[k])' | while read cue snd; do
  n=1; for x in $V4; do [ "$x" = "$cue" ] && n=4; done
  p=0.63; for x in $HI; do [ "$x" = "$cue" ] && p=0.72; done; for x in $LO; do [ "$x" = "$cue" ] && p=0.8; done; for x in $JG; do [ "$x" = "$cue" ] && p=0.75; done
  node crunch.js $D $snd $p > j3/$cue.json
  node $D/cli.js level j3/$cue.json --like $snd >/dev/null 2>&1 || echo LVFAIL $cue
  for ((v=0; v<n; v++)); do node $D/cli.js render j3/$cue.json --variant $v --rate 44100 -o out3/$cue$v.wav >/dev/null || echo FAIL $cue; done
done
