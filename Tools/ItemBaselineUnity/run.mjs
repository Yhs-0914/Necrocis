import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const options = {};
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--repeatable-stats') { options['--repeatable-stats'] = true; continue; }
  if (!['--editor', '--source', '--work-dir', '--output', '--timeout-seconds', '--description-map'].includes(args[i]) || !args[i + 1])
    throw new Error('Usage: node Tools/ItemBaselineUnity/run.mjs --editor <Unity executable> [--source <root>] [--work-dir <empty path>] [--output <path>] [--timeout-seconds <seconds>] [--description-map <approved-values.json>] [--repeatable-stats]');
  options[args[i]] = args[++i];
}
if (!options['--editor']) throw new Error('--editor must name the installed executable matching ProjectVersion.txt.');
const source = fs.realpathSync(options['--source'] ?? path.resolve(toolDir, '../..'));
const stamp = new Date().toISOString().replace(/[:.]/g, '-');
const work = path.resolve(options['--work-dir'] ?? path.join(source, 'tmp', 'w0-unity-' + stamp));
const output = path.resolve(options['--output'] ?? path.join(source, 'output', 'item-baseline-w0', stamp));
const editor = fs.realpathSync(options['--editor']);
const timeout = Number(options['--timeout-seconds'] ?? 600) * 1000;
if (!Number.isFinite(timeout) || timeout < 1000) throw new Error('Invalid timeout.');
const within = (candidate, parent) => candidate === parent || candidate.startsWith(parent + path.sep);
for (const protectedPath of ['Assets', 'Packages', 'ProjectSettings']) {
  if (within(work, path.join(source, protectedPath)) || within(output, path.join(source, protectedPath)))
    throw new Error('Work/output cannot be inside production Assets, Packages, or ProjectSettings.');
}
if (work === source || output === source || within(work, output) || within(output, work))
  throw new Error('Source, isolated work, and output locations must be separate.');
if (fs.existsSync(work) && fs.readdirSync(work).length > 0) throw new Error('Work directory must be new or empty; existing data is never replaced.');
if (fs.existsSync(output) && fs.readdirSync(output).length > 0) throw new Error('Output directory must be new or empty; previous evidence is never overwritten.');
fs.mkdirSync(work, { recursive: true });
fs.mkdirSync(output, { recursive: true });
for (const name of ['Assets', 'Packages', 'ProjectSettings'])
  fs.cpSync(path.join(source, name), path.join(work, name), { recursive: true, dereference: false });
fs.writeFileSync(path.join(work, '.w0-isolated-project.json'), JSON.stringify({ sourceRoot: source, projectRoot: work }, null, 2));
const destination = path.join(work, 'Assets/_Project/Editor/W0');
fs.mkdirSync(destination, { recursive: true });
fs.copyFileSync(path.join(toolDir, 'ItemBaselineW0Checks.cs'), path.join(destination, 'ItemBaselineW0Checks.cs'));
const descriptionMap = options['--description-map'] ? fs.realpathSync(options['--description-map']) : null;
if (descriptionMap) fs.copyFileSync(path.join(toolDir, 'DescriptionValueChecks.cs'), path.join(destination, 'DescriptionValueChecks.cs'));
if (options['--repeatable-stats']) fs.copyFileSync(path.join(toolDir, 'RepeatableStatItemChecks.cs'), path.join(destination, 'RepeatableStatItemChecks.cs'));
const sourceLock = fs.readFileSync(path.join(source, 'Packages/packages-lock.json'));
const hash = value => crypto.createHash('sha256').update(value).digest('hex');
const summary = {
  source, isolatedProject: work, output, editor,
  sourceProjectVersion: fs.readFileSync(path.join(source, 'ProjectSettings/ProjectVersion.txt'), 'utf8'),
  sourcePackageLockSha256: hash(sourceLock), descriptionMap, checks: [],
  scope: 'Existing tests and a headless MainMenu-to-Hub probe in a disposable copy. No balance settings synchronized. Not visual QA.'
};
const tests = [
  ['campaign', 'NecrocisEditor.ItemBaselineW0Checks.RunCampaignChecks', 'Logs/CampaignBalance/checks.txt'],
  ['items', 'NecrocisEditor.ItemBaselineW0Checks.RunExistingItemChecks', 'output/item-review/unity-checks.txt'],
  ['hub', 'NecrocisEditor.ItemBaselineW0Checks.Run', null]
];
if (descriptionMap) tests.push(['description', 'NecrocisEditor.DescriptionValueChecks.Run', null]);
if (options['--repeatable-stats']) tests.push(['repeatable-stats', 'NecrocisEditor.RepeatableStatItemChecks.Run', null]);
for (const [name, method, resultFile] of tests) {
  const log = path.join(output, 'unity-' + name + '.log');
  const argv = ['-batchmode', '-nographics', '-projectPath', work, '-executeMethod', method, '-w0Report', output, '-logFile', log];
  if (name === 'description') argv.push('-descriptionMap', descriptionMap, '-descriptionReport', path.join(output, 'description-checks.json'));
  if (name === 'repeatable-stats') argv.push('-w1Report', path.join(output, 'repeatable-stat-checks.json'));
  console.log('Running ' + name + ' in isolated project.');
  const execution = await new Promise((resolve, reject) => {
    const child = spawn(editor, argv, { cwd: work, stdio: ['ignore', 'ignore', 'pipe'] });
    let timedOut = false, killTimer, stderr = '';
    child.stderr.on('data', chunk => { stderr += chunk.toString(); });
    const timer = setTimeout(() => {
      timedOut = true;
      child.kill('SIGTERM');
      killTimer = setTimeout(() => child.kill('SIGKILL'), 2000);
    }, timeout);
    child.on('error', error => { clearTimeout(timer); reject(error); });
    child.on('close', (code, signal) => {
      clearTimeout(timer); clearTimeout(killTimer);
      resolve({ exitCode: code, signal, timedOut, stderr });
    });
  });
  const text = fs.existsSync(log) ? fs.readFileSync(log, 'utf8') : '';
  const compileErrors = [...text.matchAll(/^.*error CS\d+.*$/gm)].map(m => m[0]);
  const managedExceptions = [...text.matchAll(/^\w[\w.]*Exception:.*$/gm)].map(m => m[0]);
  const engineErrorLines = [...text.matchAll(/^.*\bError:.*$/gm)].map(m => m[0]);
  let recordedResult = null;
  if (resultFile && fs.existsSync(path.join(work, resultFile))) {
    recordedResult = name + '-checks.txt';
    fs.copyFileSync(path.join(work, resultFile), path.join(output, recordedResult));
  } else if (name === 'hub' && fs.existsSync(path.join(output, 'hub-runtime.json'))) recordedResult = 'hub-runtime.json';
  else if (name === 'description' && fs.existsSync(path.join(output, 'description-checks.json'))) recordedResult = 'description-checks.json';
  else if (name === 'repeatable-stats' && fs.existsSync(path.join(output, 'repeatable-stat-checks.json'))) recordedResult = 'repeatable-stat-checks.json';
  summary.checks.push({ name, method, argv, ...execution, log, recordedResult, compileErrors, managedExceptions, engineErrorLines });
  fs.writeFileSync(path.join(output, 'unity-run-summary.json'), JSON.stringify(summary, null, 2) + '\n');
  if (execution.timedOut || compileErrors.length || !recordedResult) break;
}
const resolvedLock = fs.readFileSync(path.join(work, 'Packages/packages-lock.json'));
summary.resolvedPackageLockSha256 = hash(resolvedLock);
summary.packageLockChangedDuringImport = summary.sourcePackageLockSha256 !== summary.resolvedPackageLockSha256;
fs.copyFileSync(path.join(work, 'Packages/packages-lock.json'), path.join(output, 'resolved-packages-lock.json'));
summary.status = summary.checks.length === tests.length && summary.checks.every(row => row.exitCode === 0 && !row.timedOut && row.recordedResult && row.managedExceptions.length === 0 && row.compileErrors.length === 0 && row.engineErrorLines.length === 0)
  ? 'PASS' : 'REVIEW_REQUIRED';
fs.writeFileSync(path.join(output, 'unity-run-summary.json'), JSON.stringify(summary, null, 2) + '\n');
console.log(JSON.stringify({ status: summary.status, output, results: summary.checks.map(x => ({ name: x.name, exitCode: x.exitCode, result: x.recordedResult, exceptions: x.managedExceptions.length })) }, null, 2));
process.exitCode = summary.status === 'PASS' ? 0 : 1;
