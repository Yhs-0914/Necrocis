import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const task = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(task, '../../../..');
const project = path.join(root, 'tmp/w1-stat-items-first');
const editor = '/Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity';
const output = path.join(task, process.argv[2] || 'final');
const only = new Set(process.argv.slice(3));
if (!fs.existsSync(path.join(project, '.w0-isolated-project.json'))) throw Error('Marked isolate required');
fs.mkdirSync(output, {recursive:true});
const sha = p => crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const baseline = JSON.parse(fs.readFileSync(path.join(task, 'before-source-manifest.json')));
const game = baseline.files.map(x=>x.file).concat([
  'Assets/_Project/Scripts/Gameplay/Player/Combat/PlayerAttack.SustainedBeam.cs',
  'Assets/_Project/Scripts/Gameplay/Player/Combat/PlayerAttack.SustainedBeam.cs.meta']);
for (const rel of game) {
  const src=path.join(root,rel), dst=path.join(project,rel);
  if (rel.startsWith('Assets/') && (!fs.existsSync(dst)||sha(src)!==sha(dst))) {fs.mkdirSync(path.dirname(dst),{recursive:true});fs.copyFileSync(src,dst);}
}
for (const file of fs.readdirSync(path.join(root,'Tools/ItemBaselineUnity')).filter(x=>x.endsWith('.cs')))
  fs.copyFileSync(path.join(root,'Tools/ItemBaselineUnity',file),path.join(project,'Assets/_Project/Editor/W0',file));
const old=JSON.parse(fs.readFileSync(path.join(task,'../split-effects-2026-11-16/final/unity-run-summary.json')));
const tests=[{name:'sustained',method:'NecrocisEditor.SustainedBeamChecks.Run',args:[
  '-batchmode','-nographics','-projectPath',project,'-executeMethod','NecrocisEditor.SustainedBeamChecks.Run',
  '-sustainedReport',path.join(output,'sustained.json'),'-logFile',path.join(output,'unity-sustained.log')
]}];
for (const name of ['beam-combat','beam-tiers','piercing-combat','split-combat','split-tiers','split-pool','piercing-tiers','items','repeatable','reflection','health','hub','description','campaign']) {
  const previous=old.checks.find(x=>x.name===name);
  const args=previous.args.map(x=>x.replace(path.join(task,'../split-effects-2026-11-16/final'),output).replace('/split-effects-2026-11-16/final', '/sustained-beam-2026-11-17/'+path.basename(output)).replace('/split-effects-2026-11-16/description-map.json','/sustained-beam-2026-11-17/description-map.json'));
  tests.push({name,method:previous.method,args});
}
const summary={source:root,isolatedProject:project,editor,checks:[]};
for (const test of tests) {
  if(only.size&&!only.has(test.name))continue;
  const log=test.args[test.args.indexOf('-logFile')+1];
  console.log('Running '+test.name);
  const execution=await new Promise((resolve,reject)=>{
    const child=spawn(editor,test.args,{cwd:project,stdio:['ignore','ignore','pipe']});let timedOut=false,stderr='';
    child.stderr.on('data',x=>stderr+=x.toString());
    const timer=setTimeout(()=>{timedOut=true;child.kill('SIGTERM');},600000);
    child.on('error',reject);child.on('close',(exitCode,signal)=>{clearTimeout(timer);resolve({exitCode,signal,timedOut,stderr});});
  });
  const text=fs.existsSync(log)?fs.readFileSync(log,'utf8'):'';
  const row={...test,...execution,compileErrors:[...text.matchAll(/^.*error CS\d+.*$/gm)].map(x=>x[0]),managedExceptions:[...text.matchAll(/^\w[\w.]*Exception:.*$/gm)].map(x=>x[0]),engineErrorLines:[...text.matchAll(/^.*\bError:.*$/gm)].map(x=>x[0])};
  summary.checks.push(row);
  if(test.name==='items'&&fs.existsSync(path.join(project,'output/item-review/unity-checks.txt')))fs.copyFileSync(path.join(project,'output/item-review/unity-checks.txt'),path.join(output,'items-checks.txt'));
  if(test.name==='campaign'&&fs.existsSync(path.join(project,'Logs/CampaignBalance/checks.txt')))fs.copyFileSync(path.join(project,'Logs/CampaignBalance/checks.txt'),path.join(output,'campaign-checks.txt'));
  fs.writeFileSync(path.join(output,'unity-run-summary.json'),JSON.stringify(summary,null,2)+'\n');
  console.log(JSON.stringify({name:test.name,exitCode:row.exitCode,compileErrors:row.compileErrors.length,exceptions:row.managedExceptions.length}));
  if(row.timedOut||row.compileErrors.length||row.managedExceptions.length||!(row.exitCode===0||(test.name==='hub'&&row.exitCode===2))){process.exitCode=1;break;}
}
