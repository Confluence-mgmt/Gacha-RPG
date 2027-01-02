// Pictures of the film that ChestTests.ChestFilm writes (CHEST_FILM=1), by the painter of the kit's preview. Needs Playwright, fetches nothing.
//   node film.mjs <tall-common|...> <new folder> [which pictures: 0,6,12 or "every 6"] [scale]
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const HERE=path.dirname(fileURLToPath(import.meta.url)),ASSETS=path.join(HERE,'../../..'),PLAIN=path.join(ASSETS,'Art/UiKit/Resources/Looks/Plain');
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const [film,out,which='every 6',scale='.3']=process.argv.slice(2),from=path.join(ASSETS,'../Build/film',film.includes('/')?'':'chests',film); // feed/victory/tall: a film of another feature
const all=fs.readdirSync(from).sort(),step=which.match(/every (\d+)/);const files=step?all.filter((_,i)=>i%+step[1]===0):which.split(',').map(n=>all[+n]).filter(Boolean);
const dirs=[PLAIN,...['Game','Art'].flatMap(f=>fs.readdirSync(path.join(ASSETS,f)).map(d=>path.join(ASSETS,f,d,'Resources/Looks/Plain')))].filter(d=>fs.existsSync(d));
const find=n=>dirs.map(d=>path.join(d,'Pictures',n+'.png')).find(f=>fs.existsSync(f))||(()=>{throw new Error('no '+n);})();
const data=(f,t)=>`data:${t};base64,${fs.readFileSync(f).toString('base64')}`;
const jobs=files.map(f=>[f.slice(0,-5),JSON.parse(fs.readFileSync(path.join(from,f)))]),names=new Set(jobs.flatMap(([,d])=>d.pieces.map(p=>p.picture).filter(Boolean)));
const browser=await pw().chromium.launch(),[w,h]=jobs[0][1].layout.canvas,k=+scale,page=await browser.newPage();
await page.setContent('<style>*{margin:0;padding:0}</style><canvas></canvas>');
await page.evaluate(async fonts=>{for(const [n,d] of fonts){const f=new FontFace(n,`url(${d})`);await f.load();document.fonts.add(f);}},fs.readdirSync(PLAIN).filter(f=>f.endsWith('.ttf')).map(f=>[f.slice(0,-4),data(path.join(PLAIN,f),'font/ttf')]));
await page.evaluate(async list=>{window.pics={};for(const [n,d] of list){const i=new Image();i.src=d;await i.decode();window.pics[n]=i;}},[...names].map(n=>[n,data(find(n),'image/png')]));
await page.addScriptTag({path:path.join(ASSETS,'Game/UiKit/Preview~/paint.js')});fs.mkdirSync(out,{recursive:true});
for(const [n,d] of jobs){const url=await page.evaluate(([l,w,h,k])=>{window.paint(l,w,h,true);const c=document.createElement('canvas');c.width=w*k;c.height=h*k;const g=c.getContext('2d');g.imageSmoothingQuality='high';g.drawImage(document.querySelector('canvas'),0,0,w*k,h*k);return c.toDataURL('image/jpeg',.92);},[d.pieces,w,h,k]);fs.writeFileSync(path.join(out,`${n}-${String(Math.round(d.now??+n*1000/30)).padStart(4,'0')}ms.jpg`),Buffer.from(url.split(',')[1],'base64'));}
console.log(jobs.length+' pictures');await browser.close();
