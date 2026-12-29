// The kit in a browser, for a machine without Unity. Needs only a Chromium with Playwright, fetches nothing.
//   node preview.mjs pictures                     draws every picture of the plain look (pictures.mjs) as a PNG file
//   node preview.mjs shots <new folder> [look] [which]
//                                                 which: only screens whose name fits this expression. look: Plain, Tiny, or Largest for the largest
//                                                 words (LargeTextTests writes those). Draws what Build/pieces holds (the test PiecesForThePreview writes it) and the captures
//                                                 for tools/ui: one folder for each screen
import fs from 'node:fs';import path from 'node:path';import crypto from 'node:crypto';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const HERE=path.dirname(fileURLToPath(import.meta.url)),ASSETS=path.join(HERE,'../../..'),PLAIN=path.join(ASSETS,'Art/UiKit/Resources/Looks/Plain');
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const browser=await pw().chromium.launch();const [cmd,...arg]=process.argv.slice(2);
const sha=x=>crypto.createHash('sha256').update(x).digest('hex');
const TINY_LOOK=path.join(HERE,'../Tests/Resources/Looks/Tiny');
if(cmd==='pictures'){const {ALL,TINY}=await import('./pictures.mjs');const p=await browser.newPage();
  for(const [look,all] of [[PLAIN,ALL],[TINY_LOOK,TINY]]){const dir=path.join(look,'Pictures');fs.mkdirSync(dir,{recursive:true});
    for(const [name,svg] of Object.entries(all)){const [w,h]=svg.match(/width="(\d+)" height="(\d+)"/).slice(1).map(Number);await p.setViewportSize({width:w,height:h});await p.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${svg}`);fs.writeFileSync(path.join(dir,name+'.png'),await p.screenshot({omitBackground:true}));}
    console.log(Object.keys(all).length+' pictures');}}
if(cmd==='shots'){const out=path.resolve(arg[0]),look=arg[1]||'Plain',from=path.join(ASSETS,'../Build/pieces',look),own=look==='Tiny'?TINY_LOOK:PLAIN;
  const data=(f,t)=>`data:${t};base64,${fs.readFileSync(f).toString('base64')}`;
  // A feature may bring pictures of its own to the plain look.
  const features=fs.readdirSync(path.join(ASSETS,'Game')).map(f=>path.join(ASSETS,'Game',f,'Resources/Looks/Plain')).concat(fs.readdirSync(path.join(ASSETS,'Art')).map(f=>path.join(ASSETS,'Art',f,'Resources/Looks/Plain'))).filter(d=>fs.existsSync(d));
  const find=(...n)=>[own,PLAIN,...features].map(d=>path.join(d,...n)).find(f=>fs.existsSync(f))||(()=>{throw new Error('no '+n.join('/'));})();
  const p=await browser.newPage();p.on('pageerror',e=>{console.error(e.message);process.exitCode=1;});
  await p.setContent('<style>*{margin:0;padding:0}body{background:#000}</style><canvas></canvas>');
  await p.evaluate(async fonts=>{for(const [n,d] of fonts){const f=new FontFace(n,`url(${d})`);await f.load();document.fonts.add(f);}},fs.readdirSync(PLAIN).filter(f=>f.endsWith('.ttf')).map(f=>[f.slice(0,-4),data(path.join(PLAIN,f),'font/ttf')]));
  const names=new Set();const jobs=fs.readdirSync(from).filter(s=>new RegExp(arg[2]||'').test(s)).flatMap(s=>fs.readdirSync(path.join(from,s)).map(z=>{const d=JSON.parse(fs.readFileSync(path.join(from,s,z)));d.pieces.forEach(q=>q.picture&&names.add(q.picture));return [s,z.slice(0,-5),d];}));
  await p.evaluate(async list=>{window.pics={};for(const [n,d] of list){const i=new Image();i.src=d;await i.decode();window.pics[n]=i;}},[...names].map(n=>[n,data(find('Pictures',n+'.png'),'image/png')]));
  await p.addScriptTag({path:path.join(HERE,'paint.js')});
  for(const [screen,glass,d] of jobs){const [w,h]=d.layout.canvas;await p.setViewportSize({width:w,height:h});const dir=path.join(out,screen,glass+'-normal');fs.mkdirSync(dir,{recursive:true});
    const lines=await p.evaluate(([l,w,h])=>window.paint(l,w,h,true),[d.pieces,w,h]);const a=await p.screenshot();await p.evaluate(([l,w,h])=>window.paint(l,w,h,false),[d.pieces,w,h]);const b=await p.screenshot();
    d.layout.sha256={'picture.png':sha(a),'bare.png':sha(b)};for(const e of d.layout.elements){if(e.kind==='text'){e.lines=lines[e.id].lines;if(lines[e.id].cut)e.cut=true;}}
    fs.writeFileSync(path.join(dir,'picture.png'),a);fs.writeFileSync(path.join(dir,'bare.png'),b);fs.writeFileSync(path.join(dir,'layout.json'),JSON.stringify(d.layout,null,1));
    fs.copyFileSync(path.join(PLAIN,'look.json'),path.join(out,screen,'tokens.json'));fs.writeFileSync(path.join(out,screen,'brief.md'),'Our own check, not for a judge.\n');
    fs.writeFileSync(path.join(out,screen,'captures.json'),JSON.stringify({screen,tokens:'tokens.json',exceptions:['loading','empty','error','locked'].map(x=>({check:'missing',id:'*-'+x,reason:'a sample screen of the kit has no such state'}))},null,1));}
  console.log(jobs.length+' captures in '+out);}
await browser.close();
