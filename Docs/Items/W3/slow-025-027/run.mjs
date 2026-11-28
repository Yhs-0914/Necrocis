import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {spawn,execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';

const task=path.dirname(fileURLToPath(import.meta.url)),root=path.resolve(task,'../../../..');
const project=path.join(root,'tmp/w1-stat-items-first');
const editor='/Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity';
const output=path.join(task,process.argv[2]||'final');
const options=process.argv.slice(3),published=options.includes('--published'),only=new Set(options.filter(x=>x!=='--published' && x!=='--graphics'));
const marker=JSON.parse(fs.readFileSync(path.join(project,'.w0-isolated-project.json')));
if(path.resolve(marker.sourceRoot)!==root||path.resolve(marker.projectRoot)!==project)throw Error('Matching disposable project marker required');
fs.mkdirSync(output,{recursive:true});
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
for(const rel of execFileSync('rg',['--files','--hidden','--no-ignore','Assets'],{cwd:root,encoding:'utf8'}).trim().split('\n')){
  const src=path.join(root,rel),dst=path.join(project,rel);
  if(!fs.existsSync(dst)||sha(src)!==sha(dst)){fs.mkdirSync(path.dirname(dst),{recursive:true});fs.copyFileSync(src,dst);}
}
for(const file of fs.readdirSync(path.join(root,'Tools/ItemBaselineUnity')).filter(x=>x.endsWith('.cs')))
  fs.copyFileSync(path.join(root,'Tools/ItemBaselineUnity',file),path.join(project,'Assets/_Project/Editor/W0',file));
const previous=JSON.parse(fs.readFileSync(path.join(task,'../poison-022-024/final/unity-run-summary.json')));
const tests=[{name:'slow',method:'NecrocisEditor.SlowItemChecks.Run',args:['-batchmode',...(options.includes('--graphics')?[]:['-nographics']),'-projectPath',project,'-executeMethod','NecrocisEditor.SlowItemChecks.Run','-slowReport',path.join(output,'slow.json'),'-logFile',path.join(output,'unity-slow.log'),...(published?['-slowPublished']:[])]}];
if (only.has('split-visual')) {
  const method = 'NecrocisEditor.SplitEffectVisualChecks.Run';
  tests.push({
    name: 'split-visual',
    method,
    args: ['-batchmode', '-projectPath', project, '-executeMethod', method,
      '-visualReport', path.join(output, 'visual.json'), '-logFile', path.join(output, 'unity.log')]
  });
}
for(const row of previous.checks){
  const args=[...row.args];
  for(let i=0;i<args.length;i++){
    if(args[i]==='-projectPath')args[i+1]=project;
    else if(args[i]==='-w0Report')args[i+1]=output;
    else if(args[i]==='-logFile')args[i+1]=path.join(output,'unity-'+row.name+'.log');
    else if(args[i]==='-descriptionMap')args[i+1]=path.join(task,'../poison-022-024/description-map.json');
    else if(args[i].startsWith('-')&&args[i].endsWith('Report'))args[i+1]=path.join(output,path.basename(args[i+1]));
  }
  tests.push({name:row.name,method:row.method,args});
}
const summary={source:root,isolatedProject:project,editor,published,checks:[]};
for(const test of tests){
  if(only.size&&!only.has(test.name))continue;
  console.log('Running '+test.name);
  const result=await new Promise((resolve,reject)=>{
    let timedOut=false,stderr='';
    const child=spawn(editor,test.args,{cwd:project,stdio:['ignore','ignore','pipe']});
    child.stderr.on('data',x=>stderr+=x.toString());
    const timer=setTimeout(()=>{timedOut=true;child.kill('SIGTERM');},600000);
    child.on('error',reject);child.on('close',(exitCode,signal)=>{clearTimeout(timer);resolve({exitCode,signal,timedOut,stderr});});
  });
  const log=test.args[test.args.indexOf('-logFile')+1],text=fs.existsSync(log)?fs.readFileSync(log,'utf8'):'';
  const row={...test,...result,compileErrors:[...text.matchAll(/^.*error CS\d+.*$/gm)].map(x=>x[0]),managedExceptions:[...text.matchAll(/^\w[\w.]*Exception:.*$/gm)].map(x=>x[0]),engineErrorLines:[...text.matchAll(/^.*\bError:.*$/gm)].map(x=>x[0])};
  summary.checks.push(row);
  if(test.name==='items')fs.copyFileSync(path.join(project,'output/item-review/unity-checks.txt'),path.join(output,'items-checks.txt'));
  if(test.name==='campaign')fs.copyFileSync(path.join(project,'Logs/CampaignBalance/checks.txt'),path.join(output,'campaign-checks.txt'));
  fs.writeFileSync(path.join(output,'unity-run-summary.json'),JSON.stringify(summary,null,2)+'\n');
  console.log(JSON.stringify({name:row.name,exitCode:row.exitCode,compileErrors:row.compileErrors.length,exceptions:row.managedExceptions.length}));
  if(row.timedOut||row.compileErrors.length||row.managedExceptions.length||!(row.exitCode===0||(row.name==='hub'&&row.exitCode===2))){process.exitCode=1;break;}
}
