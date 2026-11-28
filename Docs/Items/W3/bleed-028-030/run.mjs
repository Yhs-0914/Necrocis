import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {execFileSync, spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const stage = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(stage, '../../../..');
const project = path.join(root, 'tmp/w1-stat-items-first');
const editor = '/Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity';
const [folder = 'final', ...options] = process.argv.slice(2);
const selected = options.filter(x => !x.startsWith('--'));
const published = options.includes('--published');
const output = path.resolve(stage, folder);
const read = file => JSON.parse(fs.readFileSync(file));
const hash = file => crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
const marker = read(path.join(project, '.w0-isolated-project.json'));
if (marker.sourceRoot !== root || marker.projectRoot !== project) throw Error('Mismatched isolated project');
fs.mkdirSync(output, {recursive: true});
const editorFolder = path.join(project, 'Assets/_Project/Editor/W0');
for (const old of ['Assets/_Project/Scripts/Gameplay/Items/Execution/PoisonItemEffects.cs',
                   'Assets/_Project/Scripts/Gameplay/Enemies/StatusEffects/EnemyStatusEffectController.Poison.cs',
                   'Assets/_Project/Editor/W0/BleedBaseline.cs']) {
  for (const suffix of ['', '.meta']) {
    if (!fs.existsSync(path.join(root, old + suffix))) fs.rmSync(path.join(project, old + suffix), {force: true});
  }
}
for (const asset of execFileSync('rg', ['--files', '--hidden', '--no-ignore', 'Assets'], {cwd:root, encoding:'utf8'}).trim().split('\n')) {
  const src = path.join(root, asset), dst = path.join(project, asset);
  if (!fs.existsSync(dst) || hash(src) !== hash(dst)) {
    fs.mkdirSync(path.dirname(dst), {recursive:true});
    fs.copyFileSync(src, dst);
  }
}
for (const script of fs.readdirSync(path.join(root, 'Tools/ItemBaselineUnity')).filter(f => f.endsWith('.cs'))) {
  fs.copyFileSync(path.join(root, 'Tools/ItemBaselineUnity', script), path.join(editorFolder, script));
}
const previous = read(path.join(stage, '../slow-025-027/final/unity-run-summary.json')).checks;
const splitVisual = read(path.join(stage,'../slow-025-027/split-visual/unity-run-summary.json')).checks[0];
const method = 'NecrocisEditor.BleedItemChecks.Run';
const tests = [{
  name: 'bleed', method, args: ['-batchmode', ...(options.includes('--graphics') ? [] : ['-nographics']),
    '-projectPath', project, '-executeMethod', method, '-bleedReport', path.join(output, 'bleed.json'),
    '-logFile', path.join(output, 'unity-bleed.log'), ...(published ? ['-bleedPublished'] : [])]
}];
for (const test of selected.includes(splitVisual.name) ? [...previous, splitVisual] : previous) {
  const args = [...test.args];
  for (let i = 0; i < args.length; ++i) {
    if (args[i] === '-projectPath') args[i + 1] = project;
    if (args[i] === '-w0Report') args[i + 1] = output;
    else if (args[i].startsWith('-') && args[i].endsWith('Report')) args[i + 1] = path.join(output, path.basename(args[i + 1]));
    if (args[i] === '-descriptionMap') args[i + 1] = path.join(stage, 'description-map.json');
    if (args[i] === '-logFile') args[i + 1] = path.join(output, 'unity-' + test.name + '.log');
  }
  tests.push({name:test.name, method:test.method, args});
}
for (const name of selected) if (!tests.some(t => t.name === name)) throw Error('Unknown suite ' + name);
const summary = {editor, project, published, checks:[]};
for (const test of tests) {
  if (selected.length && !selected.includes(test.name)) continue;
  console.log('Running ' + test.name);
  const code = await new Promise((resolve, reject) => {
    const proc = spawn(editor, test.args, {cwd:project, stdio:'inherit', timeout:600000});
    proc.once('error', reject);
    proc.once('close', resolve);
  });
  const log = fs.readFileSync(test.args[test.args.indexOf('-logFile') + 1], 'utf8');
  const compileErrors = log.match(/^.*error CS\d+.*$/gm) || [];
  const exceptions = log.match(/^\w[\w.]*Exception:.*$/gm) || [];
  summary.checks.push({...test, exitCode:code, compileErrors, exceptions});
  fs.writeFileSync(path.join(output, 'unity-run-summary.json'), JSON.stringify(summary, null, 2) + '\n');
  console.log(test.name, code, ...compileErrors, ...exceptions);
  if (compileErrors.length || exceptions.length || !(code === 0 || (code === 2 && test.name === 'hub'))) {
    process.exitCode = 1;
    break;
  }
  if (test.name === 'items') fs.copyFileSync(path.join(project, 'output/item-review/unity-checks.txt'), path.join(output, 'items-checks.txt'));
  if (test.name === 'campaign') fs.copyFileSync(path.join(project, 'Logs/CampaignBalance/checks.txt'), path.join(output, 'campaign-checks.txt'));
}
