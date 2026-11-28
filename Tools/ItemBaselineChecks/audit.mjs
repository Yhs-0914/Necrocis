import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';

const sources = {
  effects: 'Assets/_Project/Scripts/Gameplay/Items/PlayerItemCombatEffects.cs',
  manager: 'Assets/_Project/Scripts/Gameplay/Items/PlayerItemManager.cs',
  definitions: 'Assets/_Project/Scripts/Gameplay/Items/ItemDefinition.cs',
  statItems: 'Assets/_Project/Scripts/Gameplay/Items/PlayerStatItemCatalog.cs',
  piercingItems: 'Assets/_Project/Scripts/Gameplay/Items/PiercingItemCatalog.cs',
  beamItems: 'Assets/_Project/Scripts/Gameplay/Items/BeamItemCatalog.cs',
  splitItems: 'Assets/_Project/Scripts/Gameplay/Items/SplitItemCatalog.cs',
  acidItems: 'Assets/_Project/Scripts/Gameplay/Items/AcidItemCatalog.cs',
  wallItems: 'Assets/_Project/Scripts/Gameplay/Items/WallReflectionCatalog.cs',
  slowItems: 'Assets/_Project/Scripts/Gameplay/Items/SlowItemCatalog.cs',
  bleedItems: 'Assets/_Project/Scripts/Gameplay/Items/BleedItemCatalog.cs',
  shieldItems: 'Assets/_Project/Scripts/Gameplay/Items/ShieldItemCatalog.cs',
  recoveryItems: 'Assets/_Project/Scripts/Gameplay/Items/RecoveryItemCatalog.cs',
  poisonItems: 'Assets/_Project/Scripts/Gameplay/Items/PoisonItemCatalog.cs',
  readModel: 'Assets/_Project/Scripts/Gameplay/Items/ItemDescriptionReadModel.cs',
  notion: 'Docs/Items/NOTION_160_SNAPSHOT_2026-11-15.json',
  maintained: 'Docs/Items/ITEM_REVIEW_2026-11-15.md',
};
const hash = value => crypto.createHash('sha256').update(value).digest('hex');
const lineAt = (text, offset) => text.slice(0, offset).split('\n').length;
const slash = p => p.split(path.sep).join('/');

// Preserve offsets/newlines so references still point at the original source.
// String literals are retained for catalog extraction; comment-looking strings are not stripped.
export function stripComments(text, maskStrings = false) {
  let result = '', state = 'code';
  for (let i = 0; i < text.length; i++) {
    const c = text[i], next = text[i + 1];
    if (state === 'line') {
      result += c === '\n' ? '\n' : ' ';
      if (c === '\n') state = 'code';
    } else if (state === 'block') {
      if (c === '*' && next === '/') { result += '  '; i++; state = 'code'; }
      else result += c === '\n' ? '\n' : ' ';
    } else if (state === 'string' || state === 'char') {
      result += maskStrings && c !== '\n' ? ' ' : c;
      if (c === '\\' && next !== undefined) { result += maskStrings && next !== '\n' ? ' ' : next; i++; }
      else if ((state === 'string' && c === '"') || (state === 'char' && c === "'")) state = 'code';
    } else if (state === 'verbatim') {
      result += maskStrings && c !== '\n' ? ' ' : c;
      if (c === '"' && next === '"') { result += maskStrings ? ' ' : next; i++; }
      else if (c === '"') state = 'code';
    } else if (c === '/' && next === '/') { result += '  '; i++; state = 'line'; }
    else if (c === '/' && next === '*') { result += '  '; i++; state = 'block'; }
    else if (c === '@' && next === '"') { result += maskStrings ? '  ' : '@"'; i++; state = 'verbatim'; }
    else { result += maskStrings && (c === '"' || c === "'") ? ' ' : c; if (c === '"') state = 'string'; else if (c === "'") state = 'char'; }
  }
  if (state === 'block' || state === 'string' || state === 'char' || state === 'verbatim') throw new Error('Unterminated C# comment/string');
  return result;
}

export function parseNumeric(expression, label = 'numeric value') {
  const raw = expression.trim();
  if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?[fFdDmM]?$/.test(raw))
    throw new Error(`Unsupported ${label}: ${raw}`);
  const value = Number(raw.replace(/[fFdDmM]$/, ''));
  if (!Number.isFinite(value)) throw new Error(`Non-finite ${label}: ${raw}`);
  return value;
}

export function parseNumericDefaults(text) {
  const clean = stripComments(text, true), found = [];
  const field = /((?:\[[^\]]*\]\s*)+)(?:private|public|protected|internal)\s+(float|int|double)\s+(\w+)\s*(?:=\s*([^;]+))?;/g;
  for (const m of clean.matchAll(field)) {
    if (!/\bSerializeField\b/.test(m[1])) continue;
    if (found.some(x => x.name === m[3])) throw new Error(`Duplicate serialized field: ${m[3]}`);
    const value = m[4] === undefined ? 0 : parseNumeric(m[4], `${m[3]} initializer`);
    if (m[2] === 'int' && !Number.isInteger(value)) throw new Error(`Non-integral int default: ${m[3]}`);
    const declarationOffset = m[0].search(new RegExp("\\b"+m[2]+"\\s+"+m[3]+"\\b"));
    found.push({ name: m[3], type: m[2], value, initializer: m[4]?.trim() ?? null, implicitZero: m[4] === undefined, line: lineAt(text, m.index + declarationOffset) });
  }
  if (!found.length) throw new Error('No serialized numeric fields found; refusing an empty successful audit');
  // Ensure every numeric SerializeField declaration was accounted for, including unsupported layouts.
  const candidates = [...clean.matchAll(/\[SerializeField[^\]]*\][^;]*\b(?:float|int|double)\s+(\w+)[^;]*;/g)];
  for (const m of candidates) if (!found.some(x => x.name === m[1])) throw new Error(`Unparsed numeric serialized declaration: ${m[1]}`);
  return found;
}

export function parseGuid(meta, label) {
  const ids = [...meta.matchAll(/^guid:\s*([a-f0-9]{32})\s*$/gm)];
  if (ids.length !== 1) throw new Error(`Expected exactly one GUID in ${label}`);
  return ids[0][1];
}

export function findComponents(text, guid) {
  if (!/^[a-f0-9]{32}$/.test(guid)) throw new Error('Invalid script GUID');
  const heads = [...text.matchAll(/^--- !u!(\d+) &(-?\d+)[^\n]*\n/gm)], results = [];
  for (let i = 0; i < heads.length; i++) {
    const h = heads[i], end = heads[i + 1]?.index ?? text.length;
    const body = text.slice(h.index, end);
    if (h[1] === '114' && new RegExp('^  m_Script: \\{[^\\n]*guid: '+guid+'[,}]','m').test(body))
      results.push({ fileId: h[2], line: lineAt(text, h.index), offset: h.index, body });
  }
  return results;
}

export function numericComponentValues(component, defaults) {
  return defaults.map(field => {
    const rows = [...component.body.matchAll(new RegExp('^  '+field.name+': ([^\\n]+)$','gm'))];
    if (rows.length > 1) throw new Error(`Duplicate YAML numeric field: ${field.name}`);
    if (!rows.length) return { ...field, serialized: false, serializedValue: null, serializedLine: null, differs: false,
      staticCandidate: field.value, reason: 'No direct serialized value; C# initializer candidate only. Unity load not executed.' };
    const raw = rows[0][1].replace(/\s+#.*$/, '').trim();
    const value = parseNumeric(raw, `YAML ${field.name}`);
    return { ...field, serialized: true, serializedValue: value, serializedLine: component.line + lineAt(component.body, rows[0].index) - 1,
      differs: value !== field.value, staticCandidate: value };
  });
}

export function decodeQuotedString(raw, label = 'string') {
  if (!raw.startsWith('"') || !raw.endsWith('"')) throw new Error(`Unsupported ${label} scalar`);
  const value = raw.slice(1, -1).replace(/\\\r?\n[ \t]*/g, '').replace(/\r?\n[ \t]*/g, ' ');
  const escapes = { '0':'\0', a:'\x07', b:'\b', t:'\t', n:'\n', v:'\v', f:'\f', r:'\r', e:'\x1b', ' ':' ', '"':'"', '/':'/', '\\':'\\', N:'\x85', _:'\xa0', L:'\u2028', P:'\u2029' };
  return value.replace(/\\(x[0-9a-fA-F]{2}|u[0-9a-fA-F]{4}|U[0-9a-fA-F]{8}|.)/g, (_, x) => {
    if (/^[xuU]/.test(x)) return String.fromCodePoint(parseInt(x.slice(1), 16));
    if (!(x in escapes)) throw new Error(`Unsupported escape in ${label}: \\${x}`);
    return escapes[x];
  });
}
const stringPattern = '"((?:\\\\.|[^"\\\\])*)"';
export function parseCatalog(definitionText, statText, piercingText = '', beamText = '', splitText = '', acidText = '', wallText = '', poisonText = '', slowText = '', bleedText = '', shieldText = '', recoveryText = '') {
  const clean = stripComments(definitionText), statClean = stripComments(statText), statCode = stripComments(statText, true), result = [];
  const specialRegex = new RegExp('new ItemDefinition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*('+stringPattern+'),\\s*PlayerItemCategory\\.(\\w+)(?:,\\s*cardDescription:\\s*'+stringPattern+')?\\)', 'g');
  for (const m of clean.matchAll(specialRegex)) result.push({ id: decodeQuotedString(m[1]), name: decodeQuotedString(m[3]),
    description: decodeQuotedString(m[5]), descriptionAvailability: 'statically-observed', descriptionSource: 'literal',
    category: m[7], kind: 'special', line: lineAt(definitionText,m.index), source: sources.definitions });
  const specialStarts = [...clean.matchAll(/new ItemDefinition\(\s*"/g)].length;
  if (!specialStarts || result.length !== specialStarts) throw new Error(`Special catalog parse incomplete: ${result.length}/${specialStarts}`);
  const statRegex = new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*('+stringPattern+'),\\s*CharacterStatType\\.(\\w+),\\s*([^,)]+)(?:,\\s*CharacterStatModifierMode\\.(\\w+))?\\)', 'g');
  const stats = [];
  for (const m of statClean.matchAll(statRegex)) stats.push({ id: decodeQuotedString(m[1]), name: decodeQuotedString(m[3]),
    description: decodeQuotedString(m[5]), descriptionAvailability: 'statically-observed', descriptionSource: 'literal',
    stat: m[7], statType: 'CharacterStatType', amount: parseNumeric(m[8], 'stat amount'), mode: m[9] ?? 'Flat',
    enabledForRewards: null, enabledForRewardsSource: 'not-declared-in-legacy-shape', kind: 'repeatable',
    category: m[7] === 'MaxHealth' ? 'SurvivalDefense' : 'AttackStyle', line: lineAt(statText,m.index), source: sources.statItems, offset: m.index });

  // W1 definitions generate Description in C#. Only input literals are observed here:
  // reproducing the formatter in Node would create another, potentially divergent oracle.
  const generatedRegex = new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*PlayerItemStatType\\.(\\w+),\\s*([^,()]+?)(?:,\\s*CharacterStatModifierMode\\.(\\w+))?(?:,\\s*enabledForRewards\\s*:\\s*([^,()]+))?\\)', 'g');
  const constructors = [...statCode.matchAll(/public\s+Definition\s*\(\s*string\s+\w+\s*,\s*string\s+\w+\s*,\s*PlayerItemStatType\s+\w+\s*,\s*float\s+\w+\s*,([^)]*)\)/g)];
  if (constructors.length > 1) throw new Error('Ambiguous generated stat constructor defaults');
  const parameters = constructors[0]?.[1] ?? '';
  const defaultMode = parameters.match(/CharacterStatModifierMode\s+mode\s*=\s*CharacterStatModifierMode\.(\w+)\s*(?:,|$)/)?.[1];
  const defaultEnabled = parameters.match(/bool\s+enabledForRewards\s*=\s*(true|false)\s*(?:,|$)/)?.[1];
  for (const m of statClean.matchAll(generatedRegex)) {
    const mode = m[7] ?? defaultMode;
    const enabledLiteral = (m[8] ?? defaultEnabled)?.trim();
    if (!mode) throw new Error('Generated stat constructor mode default not statically observed');
    if (enabledLiteral !== 'true' && enabledLiteral !== 'false')
      throw new Error('Generated stat enabledForRewards must be a boolean literal or an observed constructor default');
    stats.push({
      id: decodeQuotedString(m[1]), name: decodeQuotedString(m[3]),
      description: null, descriptionAvailability: 'not-statically-observed', descriptionSource: 'generated-by-csharp',
      stat: m[5], statType: 'PlayerItemStatType', amount: parseNumeric(m[6], 'stat amount'), mode,
      enabledForRewards: enabledLiteral === 'true', enabledForRewardsSource: m[8] === undefined ? 'constructor-default' : 'explicit-literal',
      kind: 'repeatable', category: m[5] === 'MaxHealth' ? 'SurvivalDefense' : 'AttackStyle',
      line: lineAt(statText,m.index), source: sources.statItems, offset: m.index,
    });
  }
  const statStarts = [...statCode.matchAll(/\bnew\s+Definition\s*\(/g)].length;
  if (!statStarts || stats.length !== statStarts) throw new Error(`Stat catalog parse incomplete: ${stats.length}/${statStarts}`);
  stats.sort((a, b) => a.offset - b.offset);
  for (const stat of stats) delete stat.offset;
  result.push(...stats);
  if (/\bPiercingItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !piercingText.trim())
    throw new Error('Piercing catalog source is required by ItemDefinitions');
  if (piercingText.trim()) result.push(...parsePiercingCatalog(piercingText));
  if (/\bBeamItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !beamText.trim())
    throw new Error('Beam catalog source is required by ItemDefinitions');
  if (beamText.trim()) result.push(...parseBeamCatalog(beamText));
  if (/\bSplitItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !splitText.trim())
    throw new Error('Split catalog source is required by ItemDefinitions');
  if (splitText.trim()) result.push(...parseSplitCatalog(splitText));
  if (/\bAcidItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !acidText.trim())
    throw new Error('Acid catalog source is required by ItemDefinitions');
  if (acidText.trim()) result.push(...parseAcidCatalog(acidText));
  if (/\bWallReflectionCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !wallText.trim())
    throw new Error('Wall reflection catalog source is required by ItemDefinitions');
  if (/\bPoisonItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !poisonText.trim())
    throw new Error('Poison catalog source is required by ItemDefinitions');
  if (/\bSlowItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !slowText.trim())
    throw new Error('Slow catalog source is required by ItemDefinitions');
  if (/\bBleedItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !bleedText.trim())
    throw new Error('Bleed catalog source is required by ItemDefinitions');
  if (/\bShieldItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !shieldText.trim())
    throw new Error('Shield catalog source is required by ItemDefinitions');
  if (/\bRecoveryItemCatalog\s*\.\s*Items\b/.test(stripComments(definitionText, true)) && !recoveryText.trim())
    throw new Error('Recovery catalog source is required by ItemDefinitions');
  for (const [text, label, file, first, second] of [
    [shieldText, 'Shield', sources.shieldItems, 'capacity', 'rechargeSeconds'],
    [recoveryText, 'Recovery', sources.recoveryItems, 'healAmount', 'intervalSeconds'],
    [bleedText, 'Bleed', sources.bleedItems, 'tickCount', 'tickDamagePercent'],
    [slowText, 'Slow', sources.slowItems, 'duration', 'slowPercent'],
    [wallText, 'Wall reflection', sources.wallItems, 'maxBounces', 'beamBonusPercent'],
    [poisonText, 'Poison', sources.poisonItems, 'duration', 'tickDamagePercent']
  ]) {
    if (!text.trim()) continue;
    const clean = stripComments(text);
    const family = clean.match(/\bconst\s+string\s+FamilyId\s*=\s*"([a-z_]+)"/);
    if (!family) throw new Error('Missing ' + label + ' family ID');
    const rows = [...clean.matchAll(/new Definition\("([a-z_]+)",\s*"([^"]+)",\s*(\d+),\s*(\d+),\s*(\d+),\s*enabledForRewards:\s*(true|false)\)/g)];
    if (!rows.length || rows.length !== (stripComments(text,true).match(/\bnew\s+Definition\s*\(/g) || []).length)
      throw new Error(label + ' catalog parse incomplete');
    for (const row of rows) result.push({
      id: row[1], name: row[2], family: family[1], tier: Number(row[3]), [first]: Number(row[4]),
      [second]: Number(row[5]), enabledForRewards: row[6] === 'true', enabledForRewardsSource: 'explicit-literal',
      description: null, descriptionAvailability: 'not-statically-observed', descriptionSource: 'generated-by-csharp',
      kind: 'special', category: 'BasicProjectile', line: lineAt(text,row.index), source: file
    });
  }
  if (new Set(result.map(x=>x.id.toLowerCase())).size !== result.length) throw new Error('Duplicate item IDs');
  const familyTiers = result.filter(x=>x.family).map(x=>x.family.toLowerCase() + ':' + x.tier);
  if (new Set(familyTiers).size !== familyTiers.length) throw new Error('Duplicate item family tiers across catalogs');
  return result;
}

function parseAcidCatalog(text) {
  const clean=stripComments(text),code=stripComments(text,true);
  const family=[...clean.matchAll(new RegExp('\\bconst\\s+string\\s+FamilyId\\s*=\\s*('+stringPattern+')\\s*;','g'))];
  if(family.length!==1)throw new Error('Acid family ID must be one observed literal');
  const constructors=[...code.matchAll(/public\s+Definition\s*\(\s*string\s+\w+\s*,\s*string\s+\w+\s*,\s*int\s+\w+\s*,\s*float\s+\w+\s*,\s*int\s+\w+\s*,\s*float\s+\w+\s*,\s*float\s+\w+\s*,\s*float\s+\w+\s*,([^)]*)\)/g)];
  if(constructors.length>1)throw new Error('Ambiguous acid constructor defaults');
  const defaultEnabled=constructors[0]?.[1].match(/bool\s+enabledForRewards\s*=\s*(true|false)\s*(?:,|$)/)?.[1];
  const row=new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+)(?:,\\s*enabledForRewards\\s*:\\s*([^,()]+))?\\)','g');
  const result=[];
  for(const m of clean.matchAll(row)){
    const enabled=(m[11]??defaultEnabled)?.trim();
    if(enabled!=='true'&&enabled!=='false')throw new Error('Acid enabledForRewards must be a boolean literal or an observed constructor default');
    const tier=parseNumeric(m[5],'acid tier'),maxPuddles=parseNumeric(m[7],'acid maximum fields');
    if(!Number.isInteger(tier)||!Number.isInteger(maxPuddles))throw new Error('Non-integral acid tier or field count');
    result.push({id:decodeQuotedString(m[1]),name:decodeQuotedString(m[3]),family:decodeQuotedString(family[0][1]),tier,maxPuddles,
      radius:parseNumeric(m[6],'acid radius'),duration:parseNumeric(m[8],'acid duration'),
      tickInterval:parseNumeric(m[9],'acid tick interval'),tickDamage:parseNumeric(m[10],'acid damage'),
      enabledForRewards:enabled==='true',enabledForRewardsSource:m[11]===undefined?'constructor-default':'explicit-literal',
      description:null,descriptionAvailability:'not-statically-observed',descriptionSource:'generated-by-csharp',
      kind:'special',category:'BasicProjectile',line:lineAt(text,m.index),source:sources.acidItems});
  }
  const starts=[...code.matchAll(/\bnew\s+Definition\s*\(/g)].length;
  if(!starts||starts!==result.length)throw new Error('Acid catalog parse incomplete: '+result.length+'/'+starts);
  if(new Set(result.map(x=>x.tier)).size!==result.length)throw new Error('Duplicate acid tiers');
  return result;
}

function parsePiercingCatalog(text) {
  const clean = stripComments(text), code = stripComments(text, true);
  const family = [...clean.matchAll(new RegExp('\\bconst\\s+string\\s+FamilyId\\s*=\\s*('+stringPattern+')\\s*;', 'g'))];
  if (family.length !== 1) throw new Error('Piercing family ID must be one observed literal');
  const constructors = [...code.matchAll(/public\s+Definition\s*\(\s*string\s+\w+\s*,\s*string\s+\w+\s*,\s*int\s+\w+\s*,\s*int\s+\w+\s*,\s*float\s+\w+\s*,\s*float\s+\w+\s*,([^)]*)\)/g)];
  if (constructors.length > 1) throw new Error('Ambiguous piercing constructor defaults');
  const defaultEnabled = constructors[0]?.[1].match(/bool\s+enabledForRewards\s*=\s*(true|false)\s*(?:,|$)/)?.[1];
  const row = new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+)(?:,\\s*enabledForRewards\\s*:\\s*([^,()]+))?\\)', 'g');
  const result = [];
  for (const match of clean.matchAll(row)) {
    const enabled = (match[9] ?? defaultEnabled)?.trim();
    if (enabled !== 'true' && enabled !== 'false')
      throw new Error('Piercing enabledForRewards must be a boolean literal or an observed constructor default');
    const tier = parseNumeric(match[5], 'piercing tier'), maxTargets = parseNumeric(match[6], 'piercing maximum targets');
    if (!Number.isInteger(tier) || !Number.isInteger(maxTargets)) throw new Error('Non-integral piercing tier or maximum targets');
    result.push({ id: decodeQuotedString(match[1]), name: decodeQuotedString(match[3]),
      family: decodeQuotedString(family[0][1]), tier, maxTargets,
      subsequentDamageRatio: parseNumeric(match[7], 'piercing subsequent damage ratio'),
      conversionDamageBonus: parseNumeric(match[8], 'piercing conversion damage bonus'),
      enabledForRewards: enabled === 'true', enabledForRewardsSource: match[9] === undefined ? 'constructor-default' : 'explicit-literal',
      description: null, descriptionAvailability: 'not-statically-observed', descriptionSource: 'generated-by-csharp',
      kind: 'special', category: 'BasicProjectile', line: lineAt(text, match.index), source: sources.piercingItems });
  }
  const starts = [...code.matchAll(/\bnew\s+Definition\s*\(/g)].length;
  if (!starts || starts !== result.length) throw new Error(`Piercing catalog parse incomplete: ${result.length}/${starts}`);
  if (new Set(result.map(entry => entry.tier)).size !== result.length) throw new Error('Duplicate piercing tiers');
  return result;
}

function parseBeamCatalog(text) {
  const clean = stripComments(text), code = stripComments(text, true);
  const family = [...clean.matchAll(new RegExp('\\bconst\\s+string\\s+FamilyId\\s*=\\s*('+stringPattern+')\\s*;', 'g'))];
  if (family.length !== 1) throw new Error('Beam family ID must be one observed literal');
  const constructors = [...code.matchAll(/public\s+Definition\s*\(\s*string\s+\w+\s*,\s*string\s+\w+\s*,\s*int\s+\w+\s*,\s*float\s+\w+\s*,\s*int\s+\w+\s*,([^)]*)\)/g)];
  if (constructors.length > 1) throw new Error('Ambiguous beam constructor defaults');
  const defaultEnabled = constructors[0]?.[1].match(/bool\s+enabledForRewards\s*=\s*(true|false)\s*(?:,|$)/)?.[1];
  const row = new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*([^,()]+),\\s*([^,()]+),\\s*([^,()]+)(?:,\\s*enabledForRewards\\s*:\\s*([^,()]+))?\\)', 'g');
  const result = [];
  for (const match of clean.matchAll(row)) {
    const enabled = (match[8] ?? defaultEnabled)?.trim();
    if (enabled !== 'true' && enabled !== 'false')
      throw new Error('Beam enabledForRewards must be a boolean literal or an observed constructor default');
    const tier = parseNumeric(match[5], 'beam tier');
    const maxTargetsLiteral = match[7].trim();
    const maxTargets = maxTargetsLiteral === 'int.MaxValue' ? 2147483647 : parseNumeric(maxTargetsLiteral, 'beam maximum targets');
    if (!Number.isInteger(tier) || !Number.isInteger(maxTargets)) throw new Error('Non-integral beam tier or maximum targets');
    result.push({ id: decodeQuotedString(match[1]), name: decodeQuotedString(match[3]),
      family: decodeQuotedString(family[0][1]), tier, maxTargets, maxTargetsLiteral,
      damageMultiplier: parseNumeric(match[6], 'beam damage multiplier'),
      enabledForRewards: enabled === 'true', enabledForRewardsSource: match[8] === undefined ? 'constructor-default' : 'explicit-literal',
      description: null, descriptionAvailability: 'not-statically-observed', descriptionSource: 'generated-by-csharp',
      kind: 'special', category: 'BasicProjectile', line: lineAt(text, match.index), source: sources.beamItems });
  }
  const starts = [...code.matchAll(/\bnew\s+Definition\s*\(/g)].length;
  if (!starts || starts !== result.length) throw new Error(`Beam catalog parse incomplete: ${result.length}/${starts}`);
  if (new Set(result.map(entry=>entry.tier)).size !== result.length) throw new Error('Duplicate beam tiers');
  return result;
}

function parseSplitCatalog(text) {
  const clean = stripComments(text), code = stripComments(text, true);
  const family = [...clean.matchAll(new RegExp('\\bconst\\s+string\\s+FamilyId\\s*=\\s*('+stringPattern+')\\s*;', 'g'))];
  if (family.length !== 1) throw new Error('Split family ID must be one observed literal');
  function sharedFloat(name) {
    const matches = [...code.matchAll(new RegExp('\\bconst\\s+float\\s+'+name+'\\s*=\\s*([^;]+);', 'g'))];
    if (matches.length !== 1) throw new Error(`Split ${name} must be one observed literal`);
    return parseNumeric(matches[0][1], 'split '+name);
  }
  const sideAngleDegrees = sharedFloat('SideAngleDegrees'), childRangeRatio = sharedFloat('ChildRangeRatio');
  const constructors = [...code.matchAll(/public\s+Definition\s*\(\s*string\s+\w+\s*,\s*string\s+\w+\s*,\s*int\s+\w+\s*,\s*float\s+\w+\s*,([^)]*)\)/g)];
  if (constructors.length > 1) throw new Error('Ambiguous split constructor defaults');
  const defaultEnabled = constructors[0]?.[1].match(/bool\s+enabledForRewards\s*=\s*(true|false)\s*(?:,|$)/)?.[1];
  const row = new RegExp('new Definition\\(('+stringPattern+'),\\s*('+stringPattern+'),\\s*([^,()]+),\\s*([^,()]+)(?:,\\s*enabledForRewards\\s*:\\s*([^,()]+))?\\)', 'g');
  const result = [];
  for (const match of clean.matchAll(row)) {
    const enabled = (match[7] ?? defaultEnabled)?.trim();
    if (enabled !== 'true' && enabled !== 'false')
      throw new Error('Split enabledForRewards must be a boolean literal or an observed constructor default');
    const tier = parseNumeric(match[5], 'split tier');
    if (!Number.isInteger(tier)) throw new Error('Non-integral split tier');
    result.push({ id: decodeQuotedString(match[1]), name: decodeQuotedString(match[3]),
      family: decodeQuotedString(family[0][1]), tier,
      childDamageRatio: parseNumeric(match[6], 'split child damage ratio'), sideAngleDegrees, childRangeRatio,
      enabledForRewards: enabled === 'true', enabledForRewardsSource: match[7] === undefined ? 'constructor-default' : 'explicit-literal',
      description: null, descriptionAvailability: 'not-statically-observed', descriptionSource: 'generated-by-csharp',
      kind: 'special', category: 'BasicProjectile', line: lineAt(text, match.index), source: sources.splitItems });
  }
  const starts = [...code.matchAll(/\bnew\s+Definition\s*\(/g)].length;
  if (!starts || starts !== result.length) throw new Error(`Split catalog parse incomplete: ${result.length}/${starts}`);
  if (new Set(result.map(entry=>entry.tier)).size !== result.length) throw new Error('Duplicate split tiers');
  return result;
}

export function compareDescriptionText(text, definition) {
  if (!definition) return 'not-registered';
  if (definition.descriptionAvailability === 'not-statically-observed' || typeof definition.description !== 'string')
    return 'not-statically-observed';
  return text === definition.description ? 'literal-equal' : 'different-wording-not-a-semantic-verdict';
}

export function displayDescription(text, availability) {
  return availability === 'not-statically-observed' || text === null || text === undefined
    ? '[C# 생성 설명 — 정적 텍스트 미관측]'
    : text;
}

function descriptionMetadata(definition) {
  return {
    description: definition.description,
    descriptionAvailability: definition.descriptionAvailability ?? (typeof definition.description === 'string' ? 'statically-observed' : 'not-statically-observed'),
    descriptionSource: definition.descriptionSource ?? (typeof definition.description === 'string' ? 'literal' : 'unknown'),
  };
}

function yamlValue(body, key) {
  const start = new RegExp('^    '+key+': (.*)$','m').exec(body);
  if (!start) return null;
  let raw = start[1];
  if (raw.startsWith('"')) {
    const rest = body.slice(start.index + start[0].indexOf(raw));
    let escaped = false, end = -1;
    for (let i=1;i<rest.length;i++) { if (escaped) escaped=false; else if(rest[i]==='\\') escaped=true; else if(rest[i]==='"'){end=i;break;} }
    if(end<0)throw new Error(`Unterminated YAML ${key}`);
    raw=rest.slice(0,end+1);
    return decodeQuotedString(raw,key);
  }
  return raw.trim();
}
export function parseManagerEntries(component) {
  const entries = [...component.body.matchAll(/^  - itemId: ([^\n]+)\n([\s\S]*?)(?=^  - itemId:|^  [A-Za-z_]\w*:|$(?![\s\S]))/gm)];
  const rawCount = [...component.body.matchAll(/^  - itemId:/gm)].length;
  if(entries.length!==rawCount)throw new Error('Incomplete itemEntries parse');
  return entries.map(m=>({id:m[1].trim(),name:yamlValue(m[0],'displayName'),description:yamlValue(m[0],'description'),descriptionMode:yamlValue(m[0],'descriptionMode'),
    icon:yamlValue(m[0],'icon'),line:component.line+lineAt(component.body,m.index)-1}));
}

export function inferCatalogAfterAwake(entries, catalog, autoPopulate) {
  const byId = new Map(catalog.map(d => [d.id.toLowerCase(), d]));
  const serializedIds = new Set();
  const result = [];
  for (const entry of entries) {
    const key = entry.id.toLowerCase();
    if (serializedIds.has(key)) throw new Error('Duplicate serialized item ID: ' + entry.id);
    serializedIds.add(key);
    const definition = byId.get(key);
    if (!definition) throw new Error('Serialized item ID absent from catalog: ' + entry.id + '; inspect purge/custom-entry rules before claiming complete Awake inference');
    result.push({ id: entry.id, name: entry.name, ...descriptionMetadata(definition), descriptionMode: 'Custom', source: 'serialized-entry-normalized' });
  }
  if (autoPopulate) {
    for (const definition of catalog) if (!serializedIds.has(definition.id.toLowerCase()))
      result.push({ id: definition.id, name: definition.name, ...descriptionMetadata(definition), descriptionMode: 'Custom', source: 'template-added-at-runtime' });
  }
  return result;
}

function walk(root) {
  if(!fs.existsSync(root))throw new Error(`Missing directory ${root}`);
  const paths=[];for(const entry of fs.readdirSync(root,{withFileTypes:true})){if(entry.isSymbolicLink())continue;const p=path.join(root,entry.name);if(entry.isDirectory())paths.push(...walk(p));else paths.push(p);}return paths.sort();
}
function assertDescriptionPath(manager, readModel) {
  for (const [text,fragment] of [[manager,'entry.SetDescription(definition.LegacyDescription)'],[manager,'descriptionMode = ItemDescriptionMode.Custom;'],[readModel,'mode == ItemDescriptionMode.Custom']])
    if(!stripComments(text).includes(fragment))throw new Error(`Description path changed; inspect before auditing: ${fragment}`);
}
function mdCell(x) { return String(x ?? '').replaceAll('|','\\|').replaceAll('\n','<br>'); }

export function auditProject(root) {
  root=path.resolve(root);const sourceHashes={},texts={};
  function read(relative){const p=path.join(root,relative);const b=fs.readFileSync(p);sourceHashes[relative]=hash(b);return b.toString('utf8');}
  for(const [key,p]of Object.entries(sources))texts[key]=['piercingItems','beamItems','splitItems','acidItems','wallItems','poisonItems','slowItems','bleedItems','shieldItems','recoveryItems'].includes(key)&&!fs.existsSync(path.join(root,p))?'':read(p);
  const guid=parseGuid(read(sources.effects+'.meta'),sources.effects+'.meta'),managerGuid=parseGuid(read(sources.manager+'.meta'),sources.manager+'.meta');
  const defaults=parseNumericDefaults(texts.effects).map(f=>({...f,source:sources.effects})),catalog=parseCatalog(texts.definitions,texts.statItems,texts.piercingItems,texts.beamItems,texts.splitItems,texts.acidItems,texts.wallItems,texts.poisonItems,texts.slowItems,texts.bleedItems,texts.shieldItems,texts.recoveryItems);
  assertDescriptionPath(texts.manager,texts.readModel);
  const assets=walk(path.join(root,'Assets')).filter(f=>/\.(unity|prefab|asset)$/.test(f));
  const scripts=walk(path.join(root,'Assets/_Project/Scripts')).filter(f=>f.endsWith('.cs')).map(f=>{const raw=fs.readFileSync(f);return {file:slash(path.relative(root,f)),sha256:hash(raw),text:stripComments(raw.toString('utf8'))};});
  for(const script of scripts.filter(s=>/\/PlayerItemCombatEffects\.[^.]+\.cs$/.test(s.file))){
    if(/\[SerializeField[^\]]*\][^;]*\b(?:float|int|double)\s+\w+[^;]*;/.test(script.text)){
      for(const field of parseNumericDefaults(script.text)){if(defaults.some(f=>f.name===field.name))throw new Error("Duplicate numeric field across partials: "+field.name);defaults.push({...field,source:script.file});}
      sourceHashes[script.file]=script.sha256;
    }
  }
  const refs=new Map(defaults.map(x=>[x.name,[]]));
  for(const s of scripts){const lines=s.text.split('\n');for(let i=0;i<lines.length;i++)for(const field of defaults){if(!new RegExp('\\b'+field.name+'\\b').test(lines[i]))continue;
    if(s.file===field.source&&field.line===i+1)continue;
    const forwarding=/ItemCombatSettings\.cs$/.test(s.file),display=/Descriptions\.cs$|ItemDescription(ReadModel|Values)\.cs$/.test(s.file);
    refs.get(field.name).push({file:s.file,line:i+1,role:forwarding?'settings-contract-or-forwarder':display?'description-value':'runtime-reference',code:lines[i].trim()});
  }}
  for(const script of scripts) if([...refs.values()].some(list=>list.some(ref=>ref.file===script.file))) sourceHashes[script.file]=script.sha256;
  const components=[],managers=[],binaryAssets=[];
  for(const file of assets){const b=fs.readFileSync(file);const relative=slash(path.relative(root,file));if(b.includes(0)){binaryAssets.push(relative);continue;}const text=b.toString('utf8');
    for(const c of findComponents(text,guid)){sourceHashes[relative]=hash(b);const values=numericComponentValues(c,defaults).map(f=>({...f,references:refs.get(f.name),usage:refs.get(f.name).some(r=>r.role==='runtime-reference')?'runtime-reference-found':'no-runtime-reference-found'}));components.push({file:relative,fileId:c.fileId,line:c.line,scriptGuid:guid,values,differences:values.filter(x=>x.differs),missingDirectValues:values.filter(x=>!x.serialized).map(x=>x.name)});}
    for(const c of findComponents(text,managerGuid)){sourceHashes[relative]=hash(b);const entries=parseManagerEntries(c).map(e=>{const d=catalog.find(d=>d.id.toLowerCase()===e.id.toLowerCase());const relation=compareDescriptionText(e.description,d);return{...e,catalogDescription:d?.description??null,
      catalogDescriptionAvailability:d?.descriptionAvailability??'not-registered',catalogDescriptionSource:d?.descriptionSource??null,
      serializedTextRelation:relation,serializedTextEqualsCatalog:relation==='literal-equal'?true:relation==='different-wording-not-a-semantic-verdict'?false:null,
      descriptionAfterRebuild:d?d.description:e.description,descriptionAfterRebuildAvailability:d?.descriptionAvailability??'statically-observed',
      modeAfterRebuild:d?'Custom':e.descriptionMode,inference:'Static RebuildCatalog/SetDescription/ReadModel path; generated C# text not evaluated and not a live UI read.'};});const populate=c.body.match(/^  autoPopulateBasicProjectileItems: ([01])$/m);
      if(!populate)throw new Error('Missing/unsupported autoPopulateBasicProjectileItems in '+relative);
      const autoPopulate=populate[1]==='1';
      const inferredEntries=inferCatalogAfterAwake(entries,catalog,autoPopulate);
      managers.push({file:relative,fileId:c.fileId,line:c.line,autoPopulateBasicProjectileItems:autoPopulate,entries,
        inferredCatalogAfterAwake:inferredEntries,
        inference:'Static normal Awake/EnsureTemplateCatalogEntries/RebuildCatalog path, not a live loaded component.'});}
  }
  if(!components.length||!managers.length)throw new Error('No target serialized components found; refusing an empty successful audit');
  // Prefab instance property overrides require a Unity load to resolve; detect rather than silently ignore them.
  const prefabRefs=[];
  for(const c of components.filter(x=>x.file.endsWith('.prefab'))){const meta=c.file+'.meta';const pg=parseGuid(read(meta),meta);for(const file of assets){const t=fs.readFileSync(file,'utf8');if(!t.includes(pg))continue;const relevant=[...t.matchAll(new RegExp('target: \\{fileID: '+c.fileId+', guid: '+pg+'[^\\n]*\\}\\n\\s*propertyPath: ([^\\n]+)\\n\\s*value: ([^\\n]*)','g'))];for(const m of relevant)prefabRefs.push({file:slash(path.relative(root,file)),line:lineAt(t,m.index),prefab:c.file,componentFileId:c.fileId,property:m[1].trim(),rawValue:m[2],status:'unresolved-prefab-instance-override'});}}
  const notion=JSON.parse(texts.notion);
  if(!Array.isArray(notion.items)||notion.items.length!==160||new Set(notion.items.map(x=>x.id)).size!==160||new Set(notion.items.map(x=>x.number)).size!==160)throw new Error('Notion160 snapshot is incomplete or has duplicate IDs/numbers');
  const maintainedList=[...texts.maintained.matchAll(/^### (\d{3}) /gm)].map(m=>Number(m[1])),maintainedNumbers=new Set(maintainedList);
  if(!maintainedList.length||maintainedNumbers.size!==maintainedList.length||maintainedList.some(n=>!notion.items.some(x=>x.number===n)))throw new Error('Maintained item headings missing,duplicate,or outside source snapshot');
  const comparisons=notion.items.map(n=>{const d=catalog.find(x=>x.id===n.mainId);return{number:n.number,notionId:n.id,mainId:n.mainId,name:n.name,maintained:maintainedNumbers.has(n.number),notionEffect:n.effect,registered:!!d,catalogDescription:d?.description??null,
    catalogDescriptionAvailability:d?.descriptionAvailability??'not-registered',catalogDescriptionSource:d?.descriptionSource??null,
    textRelation:compareDescriptionText(n.effect,d)};});
  const inventoryByName=Object.fromEntries(components.map(c=>[c.file,{fields:c.values.length,differences:c.differences.length,missingDirectValues:c.missingDirectValues.length}]));
  let commit=null;try{commit=execFileSync('git',['rev-parse','HEAD'],{cwd:root,encoding:'utf8'}).trim();}catch{}
  const semanticDecisions=[
    {id:'V01',subject:'Numeric source of truth',evidence:'Code initializer / Hub / fallback differences below',decision:'Choose intended values; do not auto-copy either side.'},
    {id:'V02',subject:'Custom description normalization',evidence:`${sources.manager}:270; SetDescription sets Custom; ${sources.readModel}:14 returns raw Custom`,decision:'Choose/verify runtime values and displayed text together. Serialized old text is not the resulting card text.'},
    {id:'V03',subject:'Numeric fields versus runtime outcomes',evidence:'runtime references are lexical evidence, not executed code paths',decision:'A raw difference does not prove an active gameplay difference; follow execution and run Unity.'},
    {id:'V04',subject:'Notion source versus current catalog',evidence:'All original text and current description pairs are retained verbatim',decision:'Different wording is not automatically a numerical contradiction. Resolve known specific rules individually.'},
  ];
  const summary={catalogCount:catalog.length,specialCount:catalog.filter(x=>x.kind==='special').length,repeatableCount:catalog.filter(x=>x.kind==='repeatable').length,
    descriptionCoverage:{literalDescriptionsObserved:catalog.filter(d=>d.descriptionAvailability==='statically-observed').length,generatedDescriptionsNotObserved:catalog.filter(d=>d.descriptionAvailability==='not-statically-observed').length,runtimeTextValidated:false},
    repeatableRewardFlags:{enabled:catalog.filter(d=>d.kind==='repeatable'&&d.enabledForRewards===true).length,disabled:catalog.filter(d=>d.kind==='repeatable'&&d.enabledForRewards===false).length,notObserved:catalog.filter(d=>d.kind==='repeatable'&&d.enabledForRewards===null).length},
    piercingFamily:{tiers:catalog.filter(d=>d.source===sources.piercingItems).length,enabled:catalog.filter(d=>d.source===sources.piercingItems&&d.enabledForRewards).length,disabled:catalog.filter(d=>d.source===sources.piercingItems&&!d.enabledForRewards).length},
    beamFamily:{tiers:catalog.filter(d=>d.source===sources.beamItems).length,enabled:catalog.filter(d=>d.source===sources.beamItems&&d.enabledForRewards).length,disabled:catalog.filter(d=>d.source===sources.beamItems&&!d.enabledForRewards).length},
    splitFamily:{tiers:catalog.filter(d=>d.source===sources.splitItems).length,enabled:catalog.filter(d=>d.source===sources.splitItems&&d.enabledForRewards).length,disabled:catalog.filter(d=>d.source===sources.splitItems&&!d.enabledForRewards).length},
    numericDefaults:defaults.length,serializedComponents:components.length,managerComponents:managers.length,managerTextComparisons:managers.map(m=>({file:m.file,serializedEntries:m.entries.length,staticAfterAwake:m.inferredCatalogAfterAwake.length,literalTextDifferences:m.entries.filter(e=>e.serializedTextEqualsCatalog===false).length,literalComparisonsUnavailable:m.entries.filter(e=>e.serializedTextEqualsCatalog===null).length,inferredDescriptionsNotObserved:m.inferredCatalogAfterAwake.filter(e=>e.descriptionAvailability==='not-statically-observed').length})),filesScanned:assets.length,binaryAssets:binaryAssets.length,
    numericDifferenceCount:components.reduce((n,c)=>n+c.differences.length,0),componentComparisons:inventoryByName,
    notionItems:comparisons.length,maintainedItems:comparisons.filter(x=>x.maintained).length,maintainedRegistered:comparisons.filter(x=>x.maintained&&x.registered).length,
    maintainedNotRegistered:comparisons.filter(x=>x.maintained&&!x.registered).length,mainOnly:catalog.filter(d=>!comparisons.some(n=>n.mainId===d.id)).map(x=>x.id),
    unresolvedPrefabOverrides:prefabRefs.length};
  return {schemaVersion:2,mode:'static-read-only',commit,scriptGuids:{effects:guid,manager:managerGuid},status:prefabRefs.length||binaryAssets.length?'INCOMPLETE_COVERAGE':summary.numericDifferenceCount?'DIFFERENCES_FOUND':'NO_DIRECT_NUMERIC_DIFFERENCES',
    summary,catalog,components,managers,notionComparison:comparisons,fieldUsage:defaults.map(f=>({...f,references:refs.get(f.name),usage:refs.get(f.name).some(r=>r.role==='runtime-reference')?'runtime-reference-found':'no-runtime-reference-found'})),
    decisionExamples:['split_tissue','explosive_blood_cell','toxic_mucosa','forbidden_growth','blood_contract','recovery_factor','split_regeneration','organ_tentacle'].map(id=>({id,catalogDescription:catalog.find(d=>d.id===id)?.description,notionEffect:comparisons.find(n=>n.mainId===id)?.notionEffect,classification:'Review explicit catalog/source text alongside numeric fields; not an automatic semantic verdict'})),
    unresolvedPrefabOverrides:prefabRefs,binaryAssets,descriptionPolicy:{kind:'static-path-confirmed',manager:sources.manager,readModel:sources.readModel,
      normalizesToCatalogCustom:true,liveUiRead:false,generatedTextEvaluated:false,generatedTextVerification:'C# / Unity tests for implemented families must validate generated Description; Node does not reproduce the formatters.'},decisions:semanticDecisions,sourceHashes,
    limitations:['No Unity compile/play/load or UI execution.','Static source parser supports literal serialized float/int/double defaults and emitted Unity YAML; unsupported numeric initializers are fatal.',
      'Missing direct serialized values are C# default candidates, not a guarantee of loaded runtime state.','Prefab instance overrides are detected but not resolved; binary serialized assets mark coverage incomplete.',
      'Runtime-reference-found is lexical, not proof a branch executes. No-runtime-reference-found does not prove reflection/dynamic use is impossible.',
      'Different source/catalog descriptions are preserved but not automatically classified as semantic discrepancies.','C#-generated descriptions remain null/not-statically-observed; no text comparison or live UI coverage is claimed for them.','Dynamically created components are not serialized components and are outside the asset scan.']};
}

export function markdownReport(report) {
  let out=`# 코드·직렬화·설명 정적 대조\n\n기준 커밋: \`${report.commit}\`. 상태: **${report.status}**. Unity 실행·게임 값 수정 없이 실제 소스와 GUID로 연결된 직렬화 컴포넌트를 대조했다. 이 상태는 직접 숫자 대조 결과이며 생성 설명의 실행 검증까지 통과했다는 뜻이 아니다.\n\n`;
  out+=`카탈로그 ${report.summary.catalogCount}종(특수${report.summary.specialCount}+반복${report.summary.repeatableCount}), 숫자 기본값 ${report.summary.numericDefaults}개, 직접 직렬화 컴포넌트 ${report.summary.serializedComponents}개, 숫자 차이 ${report.summary.numericDifferenceCount}개.\n\n`;
  out+=`설명 관측 범위: 리터럴 ${report.summary.descriptionCoverage.literalDescriptionsObserved}개, C# 생성으로 정적 텍스트 미관측 ${report.summary.descriptionCoverage.generatedDescriptionsNotObserved}개. 생성 문구는 해당 계열의 C# / Unity 검사로 확인해야 하며 Node에서 포맷터를 복제하지 않는다.\n\n`;
  for(const c of report.components){out+=`## ${c.file}\n\n컴포넌트 fileID=${c.fileId}, 줄 ${c.line}. 차이 ${c.differences.length}개, 직접 저장값 없음 ${c.missingDirectValues.length}개.\n\n| 필드 | 코드 | 직렬화 | 코드 줄 | 자산 줄 | 소비 근거 |\n| --- | ---: | ---: | ---: | ---: | --- |\n`;for(const f of c.differences)out+=`| \`${f.name}\` | ${f.value} | ${f.serializedValue} | ${f.line} | ${f.serializedLine} | ${f.usage} |\n`;}
  out+='\n## 직접 실행 참조가 발견되지 않은 필드\n\n'+report.fieldUsage.filter(f=>f.usage==='no-runtime-reference-found').map(f=>' - '+f.name).join('\n')+'\n\n위 목록은 선언/설명/설정 전달 외 정적 참조를 찾지 못했다는 뜻이다. 동적·리플렉션 사용 불가능이나 실제 실행 여부를 증명하지 않는다.\n';
  out+='\n## 현재 코드 카탈로그\n\n| ID | 이름 | 종류 | 코드 설명 |\n| --- | --- | --- | --- |\n'+report.catalog.map(d=>'| `'+d.id+'` | '+mdCell(d.name)+' | '+d.kind+' | '+mdCell(displayDescription(d.description,d.descriptionAvailability))+' |').join('\n')+'\n';
  out+='\n## 설명 경로\n\nRebuildCatalog가 정의의 설명을 SetDescription으로 넣어 Custom 모드가 되고, ReadModel은 Custom 원문을 반환한다. 따라서 자산에 저장된 이전 설명과 실제 런타임 카드의 문구를 같은 값으로 간주하지 않는다. 이는 정적 호출 경로이며 실제 UI 관측은 아니다.\n\n';
  for(const m of report.managers){out+=`### ${m.file} (${m.entries.length} entries)\n\n| ID | 저장 설명 | 정규화 이후 카탈로그 설명 | 문자열 일치 |\n| --- | --- | --- | --- |\n`;for(const e of m.entries)out+=`| \`${e.id}\` | ${mdCell(e.description)} | ${mdCell(displayDescription(e.descriptionAfterRebuild,e.descriptionAfterRebuildAvailability))} | ${e.serializedTextEqualsCatalog===null?'미비교(정적 텍스트 미관측)':e.serializedTextEqualsCatalog} |\n`;}
  out+='\n## 판단이 필요한 부분\n\n';for(const d of report.decisions)out+=`- ${d.id} ${d.subject}: ${d.decision}\n`;
  out+='\n## 검증 한계\n\n'+report.limitations.map(x=>'- '+x).join('\n')+'\n';return out;
}

function main() {
  const args=process.argv.slice(2);let root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..'),out=null,reportOnly=false;
  for(let i=0;i<args.length;i++){if(args[i]==='--root')root=path.resolve(args[++i]);else if(args[i]==='--out')out=path.resolve(args[++i]);else if(args[i]==='--report-only')reportOnly=true;else if(args[i]==='--help'){console.log('node audit.mjs [--root PROJECT] [--out PREFIX] [--report-only]\nExit: 0 complete/equal; 1 differences; 2 scanner error or incomplete coverage. --report-only returns0 on complete reports with differences.');return;}else throw new Error('Unknown argument '+args[i]);}
  const report=auditProject(root);if(out){fs.mkdirSync(path.dirname(out),{recursive:true});fs.writeFileSync(out+'.json',JSON.stringify(report,null,2)+'\n');fs.writeFileSync(out+'.md',markdownReport(report));}
  console.log(JSON.stringify({status:report.status,...report.summary,outputs:out?[out+'.json',out+'.md']:[]},null,2));
  process.exitCode=report.status==='INCOMPLETE_COVERAGE'?2:report.status==='DIFFERENCES_FOUND'&&!reportOnly?1:0;
}
if(process.argv[1] && import.meta.url===pathToFileURL(path.resolve(process.argv[1])).href){try{main();}catch(error){console.error('Item baseline audit failed:',error.message);process.exitCode=2;}}
