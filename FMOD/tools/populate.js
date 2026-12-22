// Rebuilds event:/SFX/<cue> for every jsfxr WAV in Assets/Resources/Sfx (<cue><variant>.wav). Variants become a random Multi Instrument.
// Run: fmodstudiocl -script FMOD/tools/populate.js FMOD/DiceKnight.fspro   (idempotent: deletes and recreates the SFX folder)
var SRC = studio.project.filePath.replace(/\\/g, '/').replace(/FMOD\/DiceKnight\.fspro$/, 'Assets/Resources/Sfx/');
var CUES = {
  ui_click: 1, ui_hover: 1, ui_deny: 1, title_stamp: 1, wipe: 1, floor_banner: 1, tile_pop: 1, turn_tick: 1, dice_rattle: 3, dice_land: 2,
  dice_clack: 4, die_bounce: 3, combo_hint: 1, die_pick: 1, die_place: 1, die_return: 1, lock_on: 1, lock_off: 1, reroll_whoosh: 1,
  combo_pair: 1, combo_straight: 1, combo_triple: 1, combo_cancel: 1, strike_whoosh: 1, hit: 3, armor_clank: 1, rune_deny: 1,
  rune_shatter: 1, pierce_lance: 1, kill_pop: 1, soul_collect: 1, charge_chime: 1, land_thud: 1, split_squelch: 1, drop_thud: 1,
  warn_tick: 1, enemy_windup: 1, enemy_lunge: 1, block_clang: 1, hurt: 1, thorns: 1, heal_chime: 1, hex_cast: 1, hex_land: 1,
  bomb_tick: 1, bomb_boom: 1, summon_rise: 1, freeze_arm: 1, freeze_crack: 1, freeze_thaw: 1, relic_proc: 1, floor_clear: 1,
  card_deal: 1, relic_get: 1, rest: 1, defeat: 1, victory: 1, die_tip: 1, mark_glint: 1, storm_zap: 1, scrap_get: 1, scrap_tally: 1,
  forge_ambient: 1, anvil_strike: 1, quench: 1, face_unlock: 1, hub_select: 1, char_select: 1, char_unlock: 1, depart: 1,
  forge_whoosh: 1, sparks: 1
};
var ws = studio.project.workspace;
studio.project.model.MixerVCA.findInstances().forEach(function (o) { studio.project.deleteObject(o); });
var bank = studio.project.model.Bank.findInstances().filter(function (b) { return b.name === 'Master'; })[0];
ws.masterEventFolder.items.forEach(function (o) { if (o.name === 'SFX') studio.project.deleteObject(o); });
var folder = studio.project.create('EventFolder'); folder.name = 'SFX'; folder.folder = ws.masterEventFolder;
var n = 0, files = 0;
Object.keys(CUES).forEach(function (cue) {
  var afs = [];
  for (var v = 0; v < CUES[cue]; v++) {
    var af = studio.project.importAudioFile(SRC + cue + v + '.wav');
    if (!af) throw new Error('import failed ' + cue + v);
    afs.push(af); files++;
  }
  var len = Math.max.apply(null, afs.map(function (a) { return a.length; }));
  var ev = studio.project.create('Event'); ev.name = cue; ev.folder = folder;
  ev.relationships.banks.add(bank);
  var track = ev.addGroupTrack();
  if (afs.length === 1) {
    var s = track.addSound(ev.timeline, 'SingleSound', 0, len); s.audioFile = afs[0];
  } else {
    var m = track.addSound(ev.timeline, 'MultiSound', 0, len);
    afs.forEach(function (a) { var ss = studio.project.create('SingleSound'); ss.audioFile = a; m.relationships.sounds.add(ss); });
    if (n === 0 || cue === 'dice_rattle') console.log('multi playlistMode=' + m.playlistMode);
  }
  n++;
});
console.log('events ' + n + ' audio files ' + files + ' src ' + SRC);
studio.project.save();
