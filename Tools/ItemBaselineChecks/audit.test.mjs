import test from 'node:test';
import assert from 'node:assert/strict';
import { stripComments, parseNumeric, parseNumericDefaults, parseGuid, findComponents, numericComponentValues, decodeQuotedString, parseCatalog, parseManagerEntries, inferCatalogAfterAwake, compareDescriptionText, displayDescription, markdownReport } from './audit.mjs';

const guid='0123456789abcdef0123456789abcdef';
const component=(body,id=1,script=guid)=>`--- !u!114 &${id}\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: ${script}, type: 3}\n${body}`;
const special='new ItemDefinition("sample", "Name", "Text // not comment", PlayerItemCategory.BasicProjectile)';
const stat='new Definition("stat", "Stat", "Attack +1", CharacterStatType.AttackPower, 1f)';
const generatedConstructor = 'public Definition(string id, string name, PlayerItemStatType stat, float amount, CharacterStatModifierMode mode = CharacterStatModifierMode.Flat, bool enabledForRewards = false) {}';
const generatedStat = 'new Definition("generated", "Generated", PlayerItemStatType.AttackPower, 2f, enabledForRewards: true)';
const piercingConstructor = 'public Definition(string id, string name, int tier, int maxTargets, float subsequentDamageRatio, float conversionDamageBonus, bool enabledForRewards = false) {}';
const piercingFamily = 'public const string FamilyId = "piercing_mucus";';
const piercingRows = [
  'new Definition("dilute_mucus", "묽은 점액", 1, 2, .75f, .10f)',
  'new Definition("piercing_mucus", "관통 점액", 2, 3, .75f, .20f, enabledForRewards: true)',
  'new Definition("binding_mucus", "결속 점액", 3, 3, .90f, .30f, enabledForRewards: false)',
];
const piercingSource = [piercingFamily, piercingConstructor, ...piercingRows].join('\n');
const beamConstructor = 'public Definition(string id, string name, int tier, float damageMultiplier, int maxTargets, bool enabledForRewards = false) {}';
const beamFamily = 'public const string FamilyId = "beam_organ";';
const beamRows = [
  'new Definition("luminous_tissue", "발광 조직", 1, .80f, 1)',
  'new Definition("beam_organ", "광선 기관", 2, .80f, int.MaxValue, enabledForRewards: true)',
  'new Definition("focusing_organ", "집광 기관", 3, .95f, int.MaxValue, enabledForRewards: false)',
];
const beamSource = [beamFamily, beamConstructor, ...beamRows].join('\n');
const splitConstructor = 'public Definition(string id, string name, int tier, float childDamageRatio, bool enabledForRewards = false) {}';
const splitFamily = 'public const string FamilyId = "split_tissue";';
const splitGeometry = 'public const float SideAngleDegrees = 90f;\npublic const float ChildRangeRatio = .65f;';
const splitRows = [
  'new Definition("split_fragment", "갈라진 조직", 1, .20f)',
  'new Definition("split_tissue", "분열 조직", 2, .35f, enabledForRewards: true)',
  'new Definition("radial_tissue", "방사 조직", 3, .45f, enabledForRewards: false)',
];
const splitSource = [splitFamily, splitGeometry, splitConstructor, ...splitRows].join('\n');

test('optional fifth split source records geometry and ratios without generating text',()=>{
  const rows=parseCatalog(special,stat,piercingSource,beamSource,splitSource).slice(-3);
  assert.deepEqual(rows.map(d=>[d.id,d.family,d.tier,d.childDamageRatio,d.sideAngleDegrees,d.childRangeRatio,d.enabledForRewards]),[
    ['split_fragment','split_tissue',1,.2,90,.65,false],
    ['split_tissue','split_tissue',2,.35,90,.65,true],
    ['radial_tissue','split_tissue',3,.45,90,.65,false],
  ]);
  assert.deepEqual(rows.map(d=>d.line),[5,6,7]);
  assert.deepEqual(rows.map(d=>d.enabledForRewardsSource),['constructor-default','explicit-literal','explicit-literal']);
  for(const row of rows){
    assert.equal(row.kind,'special');assert.equal(row.category,'BasicProjectile');
    assert.equal(row.description,null);assert.equal(row.descriptionAvailability,'not-statically-observed');
    assert.equal(row.descriptionSource,'generated-by-csharp');
    assert.equal(row.source,'Assets/_Project/Scripts/Gameplay/Items/SplitItemCatalog.cs');
    assert.equal(compareDescriptionText('W 적중 시 35%',row),'not-statically-observed');
  }
});

test('split dependency is optional for old signatures but required for a declared loop',()=>{
  assert.equal(parseCatalog(special,stat,piercingSource,beamSource).length,8);
  assert.throws(()=>parseCatalog(special+'\nforeach(var d in SplitItemCatalog.Items) {}',stat,piercingSource,beamSource),/Split catalog source is required/);
  assert.equal(parseCatalog(special+'\n// SplitItemCatalog.Items',stat,piercingSource,beamSource).length,8);
  assert.equal(parseCatalog(special+'\nstring s="SplitItemCatalog.Items";',stat,piercingSource,beamSource).length,8);
});

test('split geometry must be observed once as literal constants',()=>{
  for(const altered of [
    splitSource.replace('90f','GetAngle()'),
    splitSource.replace('.65f','Other.Range'),
    splitSource.replace('public const float SideAngleDegrees = 90f;',''),
    splitSource+'\npublic const float ChildRangeRatio = .5f;',
    splitSource.replace('public const float SideAngleDegrees = 90f;','string fake="const float SideAngleDegrees = 90f;";'),
  ])assert.throws(()=>parseCatalog(special,stat,'','',altered),/observed literal|Unsupported/);
  const modified=parseCatalog(special,stat,'','',splitSource.replace('90f','120f').replace('.65f','.8f')).slice(-3);
  assert.ok(modified.every(d=>d.sideAngleDegrees===120&&d.childRangeRatio===.8));
});

test('split reward defaults come only from the matching constructor',()=>{
  assert.equal(parseCatalog(special,stat,'','',splitSource.replace('= false','= true'))[2].enabledForRewards,true);
  assert.throws(()=>parseCatalog(special,stat,'','',splitSource.replace('int tier, float childDamageRatio','float tier, int childDamageRatio')),/boolean literal|observed constructor default/);
  assert.throws(()=>parseCatalog(special,stat,'','',splitSource.replace(splitConstructor,'void Other(bool enabledForRewards = true) {}')),/boolean literal|observed constructor default/);
  assert.throws(()=>parseCatalog(special,stat,'','',splitSource+'\n'+splitConstructor),/Ambiguous split constructor defaults/);
});

test('split computed and partial rows are rejected rather than evaluated or omitted',()=>{
  for(const extra of [
    'new Definition("bad", "Bad", 4, ComputeRatio())',
    'new Definition("bad", "Bad", 4, .5f, true)',
    'new Definition("bad", "Bad", 4, .5f, enabledForRewards: ComputeFlag())',
    'new Definition("bad", "Bad", 4.5, .5f)',
    'new Definition("bad", "Bad", Tier, .5f)',
    'new Definition("bad", "Bad", 4, float.NaN)',
  ])assert.throws(()=>parseCatalog(special,stat,'','',splitSource+'\n'+extra),/incomplete|Unsupported|Non-integral|boolean literal/);
  assert.throws(()=>parseCatalog(special,stat,'','',splitSource.replace('"split_tissue";', 'FamilyName;')),/family ID/);
});

test('split duplicate tiers and IDs cannot shadow earlier catalogs',()=>{
  assert.throws(()=>parseCatalog(special,stat,'','',splitSource.replace('3, .45f','2, .45f')),/Duplicate split tiers/);
  for(const id of ['sample','STAT','dilute_mucus','focusing_organ','split_tissue'])
    assert.throws(()=>parseCatalog(special,stat,piercingSource,beamSource,splitSource.replace('"split_fragment"','"'+id+'"')),/Duplicate item IDs/);
  assert.throws(()=>parseCatalog(special,stat,piercingSource,beamSource,splitSource.replace('"split_tissue";', '"beam_organ";')),/Duplicate item family tiers across catalogs/);
});

test('all three families preserve unavailable generated text through Awake inference',()=>{
  const catalog=parseCatalog(special,stat,piercingSource,beamSource,splitSource);
  const inferred=inferCatalogAfterAwake([{id:'split_tissue',name:'Authored split',description:'Old35%'}],catalog,true);
  assert.equal(inferred.length,11);assert.equal(inferred[0].name,'Authored split');
  for(const id of ['dilute_mucus','beam_organ','split_fragment','split_tissue','radial_tissue']){
    const row=inferred.find(d=>d.id===id);
    assert.equal(row.description,null);assert.equal(row.descriptionAvailability,'not-statically-observed');
    assert.match(displayDescription(row.description,row.descriptionAvailability),/정적 텍스트 미관측/);
  }
});

test('comment lexer preserves strings and source line count',()=>{
  const source='// [SerializeField] private float fake = 99f;\nstring url="https://example/*literal*/"; /* fake\nblock */\n[SerializeField] private float real = 0.5f;';
  const clean=stripComments(source);
  assert.ok(clean.includes('https://example/*literal*/'));
  assert.equal(clean.split('\n').length,source.split('\n').length);
  const fields=parseNumericDefaults(source);
  assert.equal(fields.length,1);assert.equal(fields[0].name,'real');assert.equal(fields[0].line,4);
});
test('separate attributes retain actual declaration line, not Header line',()=>{
  const source='[Header("Float settings")]\n[SerializeField, Range(0,1)]\nprivate float ratio = .25f;\n[SerializeField] private int count;';
  const fields=parseNumericDefaults(source);assert.equal(fields[0].line,3);assert.equal(fields[0].value,.25);assert.equal(fields[1].value,0);assert.equal(fields[1].implicitZero,true);
});
test('numeric literals include exponent/sign but never execute expressions',()=>{
  assert.equal(parseNumeric('-1.5e-2f'),-.015);assert.equal(parseNumeric('+3'),3);
  for(const value of ['Mathf.Max(1, 2)','1f + 2f','float.NaN','Infinity','0x20',''])assert.throws(()=>parseNumeric(value),/Unsupported/);
});
test('unsupported initializer is fatal rather than silently skipped',()=>{
  assert.throws(()=>parseNumericDefaults('[SerializeField] private float x = Other.Value;'),/Unsupported/);
  assert.throws(()=>parseNumericDefaults('[SerializeField] private int x = 1.2;'),/Non-integral/);
});
test('empty or duplicate fields are rejected',()=>{
  assert.throws(()=>parseNumericDefaults('// nothing'),/No serialized/);
  assert.throws(()=>parseNumericDefaults('[SerializeField] private int n=1;\n[SerializeField] private int n=2;'),/Duplicate/);
});
test('script GUID must exist exactly once and be valid',()=>{
  assert.equal(parseGuid('fileFormatVersion: 2\nguid: '+guid+'\n','fixture'),guid);
  assert.throws(()=>parseGuid('fileFormatVersion: 2','fixture'),/exactly one/);
  assert.throws(()=>parseGuid('guid: '+guid+'\nguid: '+guid,'fixture'),/exactly one/);
  assert.throws(()=>findComponents('', 'bad-guid'),/Invalid/);
});
test('component selection uses script GUID and component class, not class-name text',()=>{
  const source=component('  damage: 5\n',1)+component('  m_EditorClassIdentifier: CorrectLookingName\n  damage: 8\n',2,'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa')+'--- !u!1 &3\nGameObject:\n  m_Name: '+guid+'\n';
  const matches=findComponents(source,guid);assert.equal(matches.length,1);assert.equal(matches[0].fileId,'1');
});
test('direct serialized difference, explicit default equality, missing candidate are distinguished',()=>{
  const defaults=parseNumericDefaults('[SerializeField] private float damage=.7f;\n[SerializeField] private int cap=3;\n[SerializeField] private float missing=4;');
  const c=findComponents(component('  damage: 0.5\n  cap: 3\n'),guid)[0];const v=numericComponentValues(c,defaults);
  assert.equal(v[0].differs,true);assert.equal(v[0].serializedLine,4);assert.equal(v[1].differs,false);assert.equal(v[1].serialized,true);
  assert.equal(v[2].serialized,false);assert.equal(v[2].staticCandidate,4);assert.ok(v[2].reason.includes('Unity load not executed'));
});
test('malformed or duplicate YAML values cannot turn into clean comparison',()=>{
  const defs=parseNumericDefaults('[SerializeField] private float damage=.7f;');
  assert.throws(()=>numericComponentValues(findComponents(component('  damage: .nan\n'),guid)[0],defs),/Unsupported/);
  assert.throws(()=>numericComponentValues(findComponents(component('  damage: 1\n  damage: 2\n'),guid)[0],defs),/Duplicate/);
});
test('Unity quoted strings decode unicode,hex,wrapped lines,escaped slash correctly',()=>{
  assert.equal(decodeQuotedString('"\\uACF5\\uACA9\\xB7\\nnext"'),'공격·\nnext');
  assert.equal(decodeQuotedString('"left\n      right"'),'left right');
  assert.equal(decodeQuotedString('"path\\\\file"'),'path\\file');
  assert.throws(()=>decodeQuotedString('"\\q"'),/Unsupported escape/);
});
test('catalog parser retains exact text and repeatability metadata',()=>{
  const d=parseCatalog('// '+special+'\n'+special,stat);
  assert.equal(d.length,2);assert.equal(d[0].description,'Text // not comment');assert.equal(d[1].mode,'Flat');assert.equal(d[1].amount,1);
  const p=parseCatalog(special,stat.replace('1f)','0.15f, CharacterStatModifierMode.PercentAdd)'));
  assert.equal(p[1].mode,'PercentAdd');assert.equal(p[1].amount,.15);
});
test('catalog partial parse and duplicate IDs are fatal',()=>{
  assert.throws(()=>parseCatalog(special.replace('PlayerItemCategory.BasicProjectile','unknownCategory'),stat),/incomplete/);
  assert.throws(()=>parseCatalog(special,stat.replace('"stat"','"sample"')),/Duplicate item/);
  assert.throws(()=>parseCatalog(special,stat.replace('1f','ComputeValue()')),/Unsupported|incomplete/);
});

test('optional piercing catalog records tier inputs but never fabricates generated descriptions',()=>{
  const result = parseCatalog(special, stat, piercingSource).slice(2);
  assert.deepEqual(result.map(d=>[d.id,d.family,d.tier,d.maxTargets,d.subsequentDamageRatio,d.conversionDamageBonus,d.enabledForRewards]), [
    ['dilute_mucus','piercing_mucus',1,2,.75,.10,false],
    ['piercing_mucus','piercing_mucus',2,3,.75,.20,true],
    ['binding_mucus','piercing_mucus',3,3,.90,.30,false],
  ]);
  assert.deepEqual(result.map(d=>d.line),[3,4,5]);
  assert.deepEqual(result.map(d=>d.enabledForRewardsSource),['constructor-default','explicit-literal','explicit-literal']);
  for (const item of result) {
    assert.equal(item.kind,'special'); assert.equal(item.category,'BasicProjectile');
    assert.equal(item.description,null); assert.equal(item.descriptionAvailability,'not-statically-observed');
    assert.equal(item.descriptionSource,'generated-by-csharp');
    assert.equal(item.source,'Assets/_Project/Scripts/Gameplay/Items/PiercingItemCatalog.cs');
    assert.equal(compareDescriptionText('old text',item),'not-statically-observed');
  }
});

test('piercing catalog input remains optional only for definitions without that dependency',()=>{
  assert.equal(parseCatalog(special,stat).length,2);
  assert.throws(()=>parseCatalog(special+'\nforeach(var d in PiercingItemCatalog.Items) {}',stat),/Piercing catalog source is required/);
  assert.equal(parseCatalog(special+'\n// PiercingItemCatalog.Items',stat).length,2);
});

test('piercing reward defaults come from the matching constructor only',()=>{
  assert.equal(parseCatalog(special,stat,piercingSource.replace('= false','= true'))[2].enabledForRewards,true);
  const wrong = piercingSource.replace('int tier, int maxTargets','string tier, string maxTargets');
  assert.throws(()=>parseCatalog(special,stat,wrong),/boolean literal|observed constructor default/);
  assert.throws(()=>parseCatalog(special,stat,piercingSource.replace('= false','= ComputeFlag()')),/boolean literal|observed constructor default/);
});

test('unsupported piercing inputs cannot disappear from a partial parse',()=>{
  for (const replacement of ['new Definition("bad", "Bad", 4, 4, ComputeRatio(), .1f)',
    'new Definition("bad", "Bad", 4, 4, .75f, .1f, enabledForRewards: ComputeFlag())',
    'new Definition("bad", "Bad", 4, 4, .75f, .1f, true)',
    'new Definition("bad", "Bad", 4.5, 4, .75f, .1f)'])
    assert.throws(()=>parseCatalog(special,stat,piercingSource+'\n'+replacement),/incomplete|Unsupported|Non-integral|boolean literal/);
  assert.throws(()=>parseCatalog(special,stat,piercingSource.replace('"piercing_mucus";', 'FamilyName;')),/family ID/);
});

test('duplicate family tiers and cross-catalog IDs fail rather than shadowing existing entries',()=>{
  assert.throws(()=>parseCatalog(special,stat,piercingSource.replace('3, 3, .90f','2, 3, .90f')),/Duplicate piercing tiers/);
  assert.throws(()=>parseCatalog(special,stat,piercingSource.replace('"dilute_mucus"','"sample"')),/Duplicate item IDs/);
  assert.throws(()=>parseCatalog(special,stat,piercingSource.replace('"dilute_mucus"','"STAT"')),/Duplicate item IDs/);
});

test('generated piercing descriptions retain unavailable evidence through Awake inference',()=>{
  const catalog = parseCatalog(special,stat,piercingSource);
  const inferred = inferCatalogAfterAwake([{id:'piercing_mucus',name:'Old',description:'Old text'}],catalog,true);
  assert.equal(inferred.length,5);
  for(const id of ['dilute_mucus','piercing_mucus','binding_mucus']){
    const item=inferred.find(x=>x.id===id);
    assert.equal(item.description,null);
    assert.equal(item.descriptionAvailability,'not-statically-observed');
    assert.match(displayDescription(item.description,item.descriptionAvailability),/정적 텍스트 미관측/);
  }
});

test('beam fourth source captures damage and explicit unbounded target constant without making text',()=>{
  const result = parseCatalog(special,stat,'',beamSource).slice(2);
  assert.deepEqual(result.map(d=>[d.id,d.family,d.tier,d.damageMultiplier,d.maxTargets,d.maxTargetsLiteral,d.enabledForRewards]),[
    ['luminous_tissue','beam_organ',1,.8,1,'1',false],
    ['beam_organ','beam_organ',2,.8,2147483647,'int.MaxValue',true],
    ['focusing_organ','beam_organ',3,.95,2147483647,'int.MaxValue',false],
  ]);
  assert.deepEqual(result.map(d=>d.line),[3,4,5]);
  assert.deepEqual(result.map(d=>d.enabledForRewardsSource),['constructor-default','explicit-literal','explicit-literal']);
  for(const item of result){
    assert.equal(item.kind,'special'); assert.equal(item.category,'BasicProjectile');
    assert.equal(item.description,null); assert.equal(item.descriptionAvailability,'not-statically-observed');
    assert.equal(item.descriptionSource,'generated-by-csharp');
    assert.equal(item.source,'Assets/_Project/Scripts/Gameplay/Items/BeamItemCatalog.cs');
    assert.equal(compareDescriptionText('80% beam',item),'not-statically-observed');
  }
});

test('beam source is required only when the definitions declare that dependency',()=>{
  assert.equal(parseCatalog(special,stat,piercingSource).length,5);
  assert.throws(()=>parseCatalog(special+'\nforeach(var d in BeamItemCatalog.Items) {}',stat,piercingSource),/Beam catalog source is required/);
  assert.equal(parseCatalog(special+'\n// BeamItemCatalog.Items',stat,piercingSource).length,5);
  assert.equal(parseCatalog(special+'\nstring s="BeamItemCatalog.Items";',stat,piercingSource).length,5);
});

test('beam reward default is read from its matching constructor, not another method',()=>{
  assert.equal(parseCatalog(special,stat,'',beamSource.replace('= false','= true'))[2].enabledForRewards,true);
  assert.throws(()=>parseCatalog(special,stat,'',beamSource.replace('float damageMultiplier, int maxTargets','int damageMultiplier, float maxTargets')),/boolean literal|observed constructor default/);
  assert.throws(()=>parseCatalog(special,stat,'',beamSource.replace('= false','= ComputeFlag()')),/boolean literal|observed constructor default/);
  assert.throws(()=>parseCatalog(special,stat,'',beamSource.replace(beamConstructor,'void Other(bool enabledForRewards = true) {}')),/boolean literal|observed constructor default/);
});

test('beam computed or partial constructor inputs fail instead of being evaluated or skipped',()=>{
  for(const extra of [
    'new Definition("bad", "Bad", 4, ComputeRatio(), 1)',
    'new Definition("bad", "Bad", 4, .8f, MaxTargets)',
    'new Definition("bad", "Bad", 4, .8f, int.MaxValue - 1)',
    'new Definition("bad", "Bad", 4, .8f, 1, true)',
    'new Definition("bad", "Bad", 4, .8f, 1, enabledForRewards: ComputeFlag())',
    'new Definition("bad", "Bad", 4.5, .8f, 1)',
    'new Definition("bad", "Bad", 4, .8f, 1.5)',
  ])assert.throws(()=>parseCatalog(special,stat,'',beamSource+'\n'+extra),/incomplete|Unsupported|Non-integral|boolean literal/);
  assert.throws(()=>parseCatalog(special,stat,'',beamSource.replace('"beam_organ";', 'FamilyName;')),/family ID/);
});

test('beam tier and item duplicates cannot shadow earlier catalogs',()=>{
  assert.throws(()=>parseCatalog(special,stat,'',beamSource.replace('3, .95f','2, .95f')),/Duplicate beam tiers/);
  for(const id of ['sample','STAT','dilute_mucus'])
    assert.throws(()=>parseCatalog(special,stat,piercingSource,beamSource.replace('"luminous_tissue"','"'+id+'"')),/Duplicate item IDs/);
});

test('separate catalogs cannot silently register overlapping stages under one family ID',()=>{
  assert.throws(()=>parseCatalog(special,stat,piercingSource,beamSource.replace('"beam_organ";', '"piercing_mucus";')),/Duplicate item family tiers across catalogs/);
});

test('both generated families retain unavailable text through combined Awake inference',()=>{
  const catalog = parseCatalog(special,stat,piercingSource,beamSource);
  const inferred = inferCatalogAfterAwake([{id:'beam_organ',name:'Authored beam',description:'Old80%'}],catalog,true);
  assert.equal(inferred.length,8);
  assert.equal(inferred[0].name,'Authored beam');
  for(const id of ['dilute_mucus','piercing_mucus','binding_mucus','luminous_tissue','beam_organ','focusing_organ']){
    const item = inferred.find(row=>row.id===id);
    assert.equal(item.description,null);
    assert.equal(item.descriptionAvailability,'not-statically-observed');
    assert.match(displayDescription(item.description,item.descriptionAvailability),/정적 텍스트 미관측/);
  }
});
test('serialized manager entry boundaries do not consume following root fields',()=>{
  const body='  itemEntries:\n  - itemId: a\n    displayName: "\\uC774\\uB984"\n    description: "first\n      second"\n    descriptionMode: 0\n    icon: {fileID: 0}\n  - itemId: b\n    displayName: "Other"\n    description: "Text"\n    descriptionMode: 2\n  startingItemIds: []\n';
  const rows=parseManagerEntries(findComponents(component(body),guid)[0]);assert.equal(rows.length,2);assert.equal(rows[0].name,'이름');assert.equal(rows[0].description,'first second');assert.equal(rows[1].descriptionMode,'2');
});

test('serialized field-looking text in strings is not a declaration',()=>{
  const source='string fake="[SerializeField] private float fake = 88f;";\n[SerializeField] private float real=2f;';
  const fields=parseNumericDefaults(source);assert.deepEqual(fields.map(x=>x.name),['real']);assert.equal(fields[0].line,2);
});

test('unknown serialized entries stop incomplete Awake inference rather than disappearing',()=>{
  const catalog=parseCatalog(special,stat);
  assert.throws(()=>inferCatalogAfterAwake([{id:'custom',name:'Custom'}],catalog,true),/absent from catalog/);
  assert.throws(()=>inferCatalogAfterAwake([{id:'sample'},{id:'SAMPLE'}],catalog,false),/Duplicate serialized/);
});
test('Awake inference preserves serialized identity/name/order and adds only missing templates',()=>{
  const catalog=parseCatalog(special,stat);
  const entries=[{id:'STAT',name:'Authored stat name'}];
  const filled=inferCatalogAfterAwake(entries,catalog,true);
  assert.deepEqual(filled.map(x=>x.id),['STAT','sample']);
  assert.equal(filled[0].name,'Authored stat name');
  assert.equal(filled[0].description,'Attack +1');
  assert.equal(inferCatalogAfterAwake(entries,catalog,false).length,1);
});

test('W1 typed constructor captures inputs without pretending to execute Description',()=>{
  const catalog = parseCatalog(special, generatedConstructor + '\n' + generatedStat);
  const entry = catalog[1];
  assert.equal(entry.id, 'generated');
  assert.equal(entry.name, 'Generated');
  assert.equal(entry.statType, 'PlayerItemStatType');
  assert.equal(entry.stat, 'AttackPower');
  assert.equal(entry.amount, 2);
  assert.equal(entry.mode, 'Flat');
  assert.equal(entry.enabledForRewards, true);
  assert.equal(entry.enabledForRewardsSource, 'explicit-literal');
  assert.equal(entry.description, null);
  assert.equal(entry.descriptionSource, 'generated-by-csharp');
  assert.equal(entry.descriptionAvailability, 'not-statically-observed');
  assert.equal(entry.line, 2);
});

test('W1 explicit mode and disabled rewards preserve false rather than defaulting true',()=>{
  const source = 'new Definition("speed", "Speed", PlayerItemStatType.AttackSpeed, .15f, CharacterStatModifierMode.PercentAdd, enabledForRewards: false)';
  const entry = parseCatalog(special, source)[1];
  assert.equal(entry.amount, .15);
  assert.equal(entry.mode, 'PercentAdd');
  assert.equal(entry.enabledForRewards, false);
  assert.equal(entry.description, null);
});

test('omitted W1 arguments use observed constructor defaults, never guessed booleans',()=>{
  const call = 'new Definition("generated", "Generated", PlayerItemStatType.AttackPower, 2f)';
  const disabled = parseCatalog(special, generatedConstructor + '\n' + call)[1];
  assert.equal(disabled.mode, 'Flat');
  assert.equal(disabled.enabledForRewards, false);
  assert.equal(disabled.enabledForRewardsSource, 'constructor-default');
  const enabled = parseCatalog(special, generatedConstructor.replace('= false', '= true') + '\n' + call)[1];
  assert.equal(enabled.enabledForRewards, true);
  assert.throws(()=>parseCatalog(special, call), /default not statically observed|boolean literal/);
});

test('unrelated method defaults cannot fill omitted W1 constructor arguments',()=>{
  const unrelated = 'void Other(CharacterStatModifierMode mode = CharacterStatModifierMode.Flat, bool enabledForRewards = true) {}';
  assert.throws(()=>parseCatalog(special, unrelated + '\n' + generatedStat), /default not statically observed/);
});

test('legacy and generated definitions retain source order and distinct evidence',()=>{
  const first = generatedStat.replace('"generated"', '"first"');
  const last = generatedStat.replace('"generated"', '"last"');
  const entries = parseCatalog(special, [generatedConstructor, first, stat, last].join('\n')).slice(1);
  assert.deepEqual(entries.map(x=>x.id), ['first','stat','last']);
  assert.equal(entries[1].description, 'Attack +1');
  assert.equal(entries[1].descriptionAvailability, 'statically-observed');
  assert.equal(entries[1].enabledForRewards, null);
  assert.equal(entries[2].description, null);
});

test('W1 malformed flags, unknown arguments, and computed inputs are not silently skipped',()=>{
  const invalid = [
    generatedStat.replace('true', 'True'),
    generatedStat.replace('true', 'true || false'),
    generatedStat.replace('enabledForRewards', 'eligibleForRewards'),
    generatedStat.replace('2f', 'GetAmount()'),
    generatedStat.replace('2f', 'float.NaN'),
    generatedStat.replace('2f', '2f, extra: 1'),
    generatedStat.replace('enabledForRewards: true', 'enabledForRewards: true, enabledForRewards: false'),
    generatedStat.replace('"generated"', 'itemId'),
  ];
  for (const call of invalid)
    assert.throws(()=>parseCatalog(special, generatedConstructor + '\n' + stat + '\n' + call), /incomplete|boolean literal|Unsupported/);
});

test('duplicate IDs across old and new constructor shapes are rejected',()=>{
  assert.throws(()=>parseCatalog(special, generatedConstructor + '\n' + stat + '\n' + generatedStat.replace('"generated"', '"stat"')), /Duplicate item/);
});

test('generated null descriptions are unavailable, not equal or unequal text',()=>{
  const generated = parseCatalog(special, generatedConstructor + '\n' + generatedStat)[1];
  assert.equal(compareDescriptionText('공격력 +2', generated), 'not-statically-observed');
  assert.equal(compareDescriptionText(null, generated), 'not-statically-observed');
  assert.equal(compareDescriptionText('', {description:'',descriptionAvailability:'statically-observed'}), 'literal-equal');
  assert.equal(compareDescriptionText('Other', {description:'Text'}), 'different-wording-not-a-semantic-verdict');
  assert.equal(compareDescriptionText('Any', undefined), 'not-registered');
});

test('Awake inference carries generated-description availability for both stored and appended entries',()=>{
  const catalog = parseCatalog(special, generatedConstructor + '\n' + generatedStat);
  for (const entries of [[{id:'generated',name:'Authored'}], [{id:'sample',name:'Special'}]]) {
    const inferred = inferCatalogAfterAwake(entries, catalog, true).find(x=>x.id==='generated');
    assert.equal(inferred.description, null);
    assert.equal(inferred.descriptionAvailability, 'not-statically-observed');
    assert.equal(inferred.descriptionSource, 'generated-by-csharp');
    assert.equal(inferred.descriptionMode, 'Custom');
  }
});

test('Markdown exposes generated text gaps rather than rendering them as empty or false mismatches',()=>{
  const catalog = parseCatalog(special, generatedConstructor + '\n' + generatedStat);
  assert.match(displayDescription(null, 'not-statically-observed'), /정적 텍스트 미관측/);
  assert.equal(displayDescription('', 'statically-observed'), '');
  const report = {
    commit:'fixture', status:'NO_DIRECT_NUMERIC_DIFFERENCES', catalog,
    summary:{catalogCount:2,specialCount:1,repeatableCount:1,numericDefaults:0,serializedComponents:0,numericDifferenceCount:0,
      descriptionCoverage:{literalDescriptionsObserved:1,generatedDescriptionsNotObserved:1}},
    components:[],fieldUsage:[],decisions:[],limitations:[],
    managers:[{file:'fixture.prefab',entries:[{id:'generated',description:'old text',descriptionAfterRebuild:null,descriptionAfterRebuildAvailability:'not-statically-observed',serializedTextEqualsCatalog:null}]}],
  };
  const markdown = markdownReport(report);
  assert.match(markdown, /C# 생성으로 정적 텍스트 미관측 1개/);
  assert.match(markdown, /미비교\(정적 텍스트 미관측\)/);
  assert.ok(!markdown.includes('| false |'));
  assert.ok(!markdown.includes('| null |'));
});

const acidConstructor='public Definition(string id, string name, int tier, float radius, int maxPuddles, float duration, float tickInterval, float tickDamage, bool enabledForRewards = false) {}';
const acidSource=[
  'public const string FamilyId = "acidic_rupture";',acidConstructor,
  'new Definition("acid_leak", "산성 누출", 1, 1.5f, 1, 4f, 1f, .5f)',
  'new Definition("acidic_rupture", "산성 파열", 2, 2f, 2, 4f, 1f, .5f, enabledForRewards: true)',
  'new Definition("acid_cyst", "위산 낭종", 3, 2.5f, 2, 4f, 1f, .5f, enabledForRewards: false)',
].join('\n');
const acidRows=text=>parseCatalog(special,stat,piercingSource,beamSource,splitSource,text).slice(-3);
test('acid catalog captures independent radius, cap, lifetime, tick and publication values',()=>{
  const rows=acidRows(acidSource);
  assert.deepEqual(rows.map(x=>[x.id,x.tier,x.radius,x.maxPuddles,x.duration,x.tickInterval,x.tickDamage,x.enabledForRewards]),[
    ['acid_leak',1,1.5,1,4,1,.5,false],['acidic_rupture',2,2,2,4,1,.5,true],['acid_cyst',3,2.5,2,4,1,.5,false],
  ]);
  assert.ok(rows.every(x=>x.family==='acidic_rupture'&&x.description===null&&x.descriptionSource==='generated-by-csharp'));
});
test('required acid source cannot be silently omitted',()=>{
  assert.throws(()=>parseCatalog(special+'\nforeach(var d in AcidItemCatalog.Items) {}',stat),/Acid catalog source is required/);
  assert.equal(parseCatalog(special+'\n// AcidItemCatalog.Items',stat).length,2);
});
test('acid parser rejects computed and non-integral configuration instead of guessing',()=>{
  assert.throws(()=>acidRows(acidSource.replace('1.5f','Radius()')),/parse incomplete/);
  assert.throws(()=>acidRows(acidSource.replace('1.5f','1f + .5f')),/Unsupported acid radius/);
  assert.throws(()=>acidRows(acidSource.replace('1.5f, 1,','1.5f, 1.5f,')),/Non-integral/);
});
test('acid parser detects repeated tiers and IDs across mechanism catalogs',()=>{
  assert.throws(()=>acidRows(acidSource.replace('"acid_cyst", "위산 낭종", 3','"acid_cyst", "위산 낭종", 2')),/Duplicate acid tiers/);
  assert.throws(()=>acidRows(acidSource.replace('"acid_leak"','"beam_organ"')),/Duplicate item IDs/);
});
test('acid publication defaults must come from its observed constructor',()=>{
  assert.throws(()=>acidRows(acidSource.replace(acidConstructor,'')),/boolean literal|constructor default/);
  assert.throws(()=>acidRows(acidSource.replace('enabledForRewards: true','enabledForRewards: PublishAcid')),/boolean literal/);
});

test('wall reflections require observed tier, count, beam bonus and publication values', () => {
  const definitions = special + '\nforeach (var item in WallReflectionCatalog.Items) {}';
  const wall = 'public const string FamilyId = "vascular_reflection";\nnew Definition("elastic_vessel", "탄성 혈관", 1, 1, 5, enabledForRewards: true)';
  const parse = source => parseCatalog(definitions, stat, '', '', '', '', source).at(-1);
  assert.throws(() => parse(''), /Wall reflection catalog source/);
  assert.throws(() => parse(wall.replace('1, 1, 5', '1, 1, Bonus')), /parse incomplete/);
  const row = parse(wall);
  assert.deepEqual([row.family,row.tier,row.maxBounces,row.beamBonusPercent,row.enabledForRewards],
    ['vascular_reflection',1,1,5,true]);
});

test('poison tier inspection reads duration and percentage from each definition', () => {
  const definitions = special + '\nforeach (var item in PoisonItemCatalog.Items) {}';
  const source = 'public const string FamilyId = "toxic_mucosa";\nnew Definition("concentrated_mucosa", "농축 점막", 3, 4, 22, enabledForRewards: true)';
  const parse = text => parseCatalog(definitions, stat, '', '', '', '', '', text).at(-1);
  assert.throws(() => parse(''), /Poison catalog source is required/);
  assert.throws(() => parse(source.replace('3, 4, 22', '3, 4, Percent')), /parse incomplete/);
  const row = parse(source);
  assert.deepEqual([row.family, row.tier, row.duration, row.tickDamagePercent, row.enabledForRewards], ['toxic_mucosa', 3, 4, 22, true]);
});

test('slow tiers expose their own duration, percentage, and publication flag', () => {
  const definitions = special + '\nforeach (var item in SlowItemCatalog.Items) {}';
  const source = 'public const string FamilyId = "freezing_nerve";\nnew Definition("cooling_nerve", "냉각 신경", 1, 2, 15, enabledForRewards: false)';
  const parse = text => parseCatalog(definitions, stat, '', '', '', '', '', '', text).at(-1);
  assert.throws(() => parse(''), /Slow catalog source is required/);
  assert.throws(() => parse(source.replace('1, 2, 15', '1, 2, computed')), /parse incomplete/);
  const row = parse(source);
  assert.deepEqual([row.family,row.tier,row.duration,row.slowPercent,row.enabledForRewards], ['freezing_nerve',1,2,15,false]);
});

test('bleed exposes separate tick counts and percentages for all three durations', () => {
  const definitions = special + '\nforeach (var item in BleedItemCatalog.Items) {}';
  const source = 'public const string FamilyId = "hemorrhage_organ";\nnew Definition("spurting_vessel", "분출 혈관", 3, 5, 15, enabledForRewards: true)';
  const parse = value => parseCatalog(definitions, stat, '', '', '', '', '', '', '', value).at(-1);
  assert.throws(() => parse(''), /Bleed catalog source is required/);
  assert.throws(() => parse(source.replace('3, 5, 15', '3, 5, unknown')), /parse incomplete/);
  const row = parse(source);
  assert.deepEqual([row.family, row.tickCount, row.tickDamagePercent, row.enabledForRewards], ['hemorrhage_organ', 5, 15, true]);
});

test('shield exposes capacity, recharge duration and publication flag', () => {
  const definitions = special + '\nforeach (var item in ShieldItemCatalog.Items) {}';
  const source = 'public const string FamilyId = "platelet_membrane";\nnew Definition("aggregated_platelets", "응집 혈소판", 3, 2, 20, enabledForRewards: true)';
  const parse = value => parseCatalog(definitions, stat, '', '', '', '', '', '', '', '', value).at(-1);
  assert.throws(() => parse(''), /Shield catalog source is required/);
  assert.throws(() => parse(source.replace('3, 2, 20', '3, 2, unknown')), /parse incomplete/);
  const row = parse(source);
  assert.deepEqual([row.family, row.capacity, row.rechargeSeconds, row.enabledForRewards], ['platelet_membrane', 2, 20, true]);
});

test('compact card caption does not replace the rules in the balance audit', () => {
  const withCaption = special.replace('BasicProjectile)', 'BasicProjectile,\n  cardDescription: "short card")');
  const item = parseCatalog(withCaption, stat).find(row => row.id === 'sample');
  assert.equal(item.description, 'Text // not comment');
});
