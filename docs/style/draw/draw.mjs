// Makes the pictures. Needs only the browser that is already on the machine: no packages to fetch, no picture model.
//   node docs/style/draw/draw.mjs bake [a|b|c|shared] [name...]   the single pictures, into client/Assets/Art/StyleLab
//   node docs/style/draw/draw.mjs shots <folder>                  both screens in all sizes with layout.json for tools/ui, and the clips
//   node docs/style/draw/draw.mjs fonts <folder>                  the six heading faces in both screens, on one sheet
import fs from 'node:fs';import path from 'node:path';import http from 'node:http';import crypto from 'node:crypto';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {spawnSync,execSync} from 'node:child_process';
const ROOT=path.join(path.dirname(fileURLToPath(import.meta.url)),'../../..');const require=createRequire(import.meta.url);
const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const TYPE={'.js':'text/javascript','.html':'text/html','.json':'application/json','.png':'image/png','.jpg':'image/jpeg','.ttf':'font/ttf'};
const server=http.createServer((q,s)=>{const f=path.join(ROOT,path.normalize(decodeURIComponent(q.url.split('?')[0])));fs.readFile(f,(e,d)=>{s.writeHead(e?404:200,{'content-type':TYPE[path.extname(f)]||'application/octet-stream','cache-control':'no-store'});s.end(d);});});
await new Promise(r=>server.listen(0,'127.0.0.1',r));const URL_=`http://127.0.0.1:${server.address().port}/docs/style/draw/`;
const browser=await pw().chromium.launch({args:['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']});
const open=async(u,w=400,h=400)=>{const p=await browser.newPage({viewport:{width:w,height:h}});p.setDefaultTimeout(1200000);p.on('pageerror',e=>{console.error('ERROR',e.message);process.exitCode=1;});p.on('console',m=>{if(!/GL Driver/.test(m.text()))console.log(m.text());});await p.goto(URL_+u);await p.waitForFunction(()=>window.ready===true);return p;};
const [cmd,...arg]=process.argv.slice(2);
if(cmd==='bake'){const p=await open('bake.html'),names=await p.evaluate(()=>window.names);for(const d of arg[0]?[arg[0]]:Object.keys(names))for(const n of names[d]){if(arg.length>1&&!arg.slice(1).some(a=>n.startsWith(a)))continue;
  const dir=path.join(ROOT,'client/Assets/Art/StyleLab/Resources/StyleLabArt',d==='shared'?'Shared':d.toUpperCase());fs.mkdirSync(dir,{recursive:true});const t=Date.now();const url=await p.evaluate(([d,n])=>window.make(d,n),[d,n]).catch(e=>{console.error(d,n,e.message.slice(0,600));process.exitCode=1;});if(url)fs.writeFileSync(path.join(dir,n),Buffer.from(url.split(',')[1],'base64'));if(Date.now()-t>4000)console.log(d,n,Date.now()-t,'ms');}}
if(cmd==='shots'){const out=path.resolve(arg[0]);const {shots}=await import('./shots.mjs');await shots({open,out,ROOT,fs,path,crypto,spawnSync,only:arg.slice(1)});}
if(cmd==='fonts'){const {fonts}=await import('./shots.mjs');await fonts({open,out:path.resolve(arg[0]),fs,path});}
await browser.close();server.close();
