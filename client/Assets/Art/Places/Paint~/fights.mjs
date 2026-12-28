// Three real fights and their cards as pictures, for a machine without Unity:
//   FIGHT_PICTURES=1 dotnet test client/Dotnet/Tests --filter Name~PicturesOfRealFights     writes client/Build/places
//   node fights.mjs <new folder>                                                             lays the overlay over the field, with UiKit/Preview~/paint.js
import fs from 'node:fs';import path from 'node:path';import zlib from 'node:zlib';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const HERE=path.dirname(fileURLToPath(import.meta.url)),ASSETS=path.join(HERE,'../../..'),PLAIN=path.join(ASSETS,'Art/UiKit/Resources/Looks/Plain'),FROM=path.join(ASSETS,'../Build/places'),OUT=path.resolve(process.argv[2]);
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const data=(f,t)=>`data:${t};base64,${fs.readFileSync(f).toString('base64')}`;
const crc=b=>{const a=Buffer.alloc(4);a.writeUInt32BE(zlib.crc32(b));return a;},chunk=(t,d)=>{const b=Buffer.concat([Buffer.from(t),d]),l=Buffer.alloc(4);l.writeUInt32BE(d.length);return Buffer.concat([l,b,crc(b)]);};
function png(file){const b=fs.readFileSync(file),[,w,h]=b.subarray(0,40).toString('latin1').match(/^P6\n(\d+) (\d+)\n255\n/).map(Number),from=b.length-w*h*3,rows=Buffer.alloc(h*(w*3+1));
  for(let y=0;y<h;y++)b.copy(rows,y*(w*3+1)+1,from+y*w*3,from+(y+1)*w*3);const head=Buffer.alloc(13);head.writeUInt32BE(w,0);head.writeUInt32BE(h,4);head[8]=8;head[9]=2;
  return 'data:image/png;base64,'+Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',head),chunk('IDAT',zlib.deflateSync(rows,{level:1})),chunk('IEND',Buffer.alloc(0))]).toString('base64');}
const all=fs.readdirSync(FROM).filter(f=>f.endsWith('.json')).map(f=>[f.slice(0,-5),JSON.parse(fs.readFileSync(path.join(FROM,f)))]);
const browser=await pw().chromium.launch(),p=await browser.newPage();p.on('pageerror',e=>{console.error(e.message);process.exitCode=1;});
await p.setContent('<style>*{margin:0;padding:0}body{background:#000}</style><canvas></canvas>');
await p.evaluate(async fonts=>{for(const [n,d] of fonts){const f=new FontFace(n,`url(${d})`);await f.load();document.fonts.add(f);}window.pics={};window.take=async(n,d)=>{const i=new Image();i.src=d;await i.decode();window.pics[n]=i;};},fs.readdirSync(PLAIN).filter(f=>f.endsWith('.ttf')).map(f=>[f.slice(0,-4),data(path.join(PLAIN,f),'font/ttf')]));
// A feature may bring pictures of its own to the plain look, as in UiKit/Preview~/preview.mjs.
const LOOKS=[PLAIN,...fs.readdirSync(path.join(ASSETS,'Game')).map(f=>path.join(ASSETS,'Game',f,'Resources/Looks/Plain')).concat(path.join(ASSETS,'Art/Heroes/Resources/Looks/Plain')).filter(d=>fs.existsSync(d))],find=n=>LOOKS.map(d=>path.join(d,'Pictures',n+'.png')).find(f=>fs.existsSync(f));
for(const n of new Set(all.flatMap(([,d])=>d.pieces.map(q=>q.picture).filter(Boolean))))await p.evaluate(([n,d])=>window.take(n,d),[n,data(find(n),'image/png')]);
await p.addScriptTag({path:path.join(ASSETS,'Game/UiKit/Preview~/paint.js')});fs.mkdirSync(OUT,{recursive:true});
for(const [name,d] of all){const [w,h]=d.canvas;await p.setViewportSize({width:w,height:h});const field=path.join(FROM,name+'.ppm');
  if(fs.existsSync(field)){await p.evaluate(d=>window.take('field',d),png(field));const s=await p.evaluate(()=>[window.pics.field.width,window.pics.field.height]);
    // The strip under the field is that of BattleStage: Below.
    await p.evaluate(()=>{const c=new OffscreenCanvas(4,4),g=c.getContext('2d');g.fillStyle='rgb(18,23,36)';g.fillRect(0,0,4,4);window.pics.below=c;});
    d.pieces.unshift({id:'Field',kind:'Picture',box:[0,0,...s],picture:'field',tint:'',slice:[0,0]},{id:'Below',kind:'Picture',box:[0,s[1],w,h-s[1]],picture:'below',tint:'',slice:[0,0]});}
  await p.evaluate(([l,w,h])=>window.paint(l,w,h,true),[d.pieces,w,h]);fs.writeFileSync(path.join(OUT,name+'.png'),await p.screenshot());}
console.log(all.length+' pictures in '+OUT);await browser.close();
