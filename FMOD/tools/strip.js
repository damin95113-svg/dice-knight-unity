// One-off: strip the seeded Examples metadata down to an empty project (Master bank, master bus, Desktop+HTML5 kept).
var ws = studio.project.workspace;
var keep = {};
[ws.masterEventFolder, ws.masterBankFolder, ws.masterAssetFolder, ws.masterEffectPresetFolder, ws.masterParameterPresetFolder,
 ws.masterSandboxFolder, ws.masterTagFolder, ws.mixer, ws.mixer.masterBus, ws.profilerSessionFolder].forEach(function (o) { if (o) keep[o.id] = 1; });
var classes = ['Event', 'EventFolder', 'Bank', 'BankFolder', 'AudioFile', 'DataFile', 'Snapshot', 'SnapshotGroup', 'VCA', 'Return', 'MixerGroup',
  'MixerReturn', 'EffectPreset', 'EffectPresetFolder', 'ParameterPreset', 'ParameterPresetFolder', 'Locale', 'SandboxScene', 'Tag', 'TagFolder', 'AudioTable', 'EncodableAsset', 'AssetFolder'];
classes.forEach(function (c) {
  var m = studio.project.model[c];
  if (!m) { console.log('no class ' + c); return; }
  var n = 0;
  m.findInstances().forEach(function (o) {
    if (keep[o.id]) return;
    if (c === 'Bank' && o.name === 'Master') { console.log('keep Master bank ' + o.id); return; }
    try { studio.project.deleteObject(o); n++; } catch (e) { console.log('fail ' + c + ' ' + o.name + ': ' + e); }
  });
  console.log(c + ' deleted ' + n);
});
console.log('banks left: ' + studio.project.model.Bank.findInstances().map(function (b) { return b.name + (b.isMaster ? '*' : ''); }).join(','));
console.log('platforms: ' + studio.project.model.Platform.findInstances().map(function (p) { return p.name; }).join(','));
studio.project.save();
