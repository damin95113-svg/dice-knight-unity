// Rebuilds event:/SFX/<cue> for every WAV in Assets/Resources/Sfx (<cue><variant>.wav). Variants become a random Multi Instrument.
// Run: fmodstudiocl -script FMOD/tools/populate.js FMOD/DiceKnight.fspro   (idempotent: deletes and recreates the SFX folder)
var SRC = studio.project.filePath.replace(/\\/g, '/').replace(/FMOD\/DiceKnight\.fspro$/, 'Assets/Resources/Sfx/');
// Variant counts come from the files themselves: <cue>0.wav .. <cue>N.wav.
var CUES = {};
studio.system.readDir(SRC, studio.system.readDirFilters.Files).forEach(function (f) {
  var m = /^(.*?)(\d+)\.wav$/.exec(f); if (m) CUES[m[1]] = Math.max(CUES[m[1]] || 0, +m[2] + 1);
});
if (!Object.keys(CUES).length) throw new Error('no wavs in ' + SRC);
var ws = studio.project.workspace;
studio.project.model.MixerVCA.findInstances().forEach(function (o) { studio.project.deleteObject(o); });
var bank = studio.project.model.Bank.findInstances().filter(function (b) { return b.name === 'Master'; })[0];
ws.masterEventFolder.items.forEach(function (o) { if (o.name === 'SFX') studio.project.deleteObject(o); });
// Drop every old AudioFile so replaced WAVs do not linger in FMOD/Assets.
studio.project.model.AudioFile.findInstances().forEach(function (o) { studio.project.deleteObject(o); });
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
