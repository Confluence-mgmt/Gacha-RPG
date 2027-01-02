// The pictures of the cards of the fight. Drawn by us as SVG, and the faces cut out of our own portraits. No picture model, nothing fetched.
//   node cards.mjs      writes them as PNG files (Resources/Looks/Plain/Pictures), twice as large as they stand on the glass, and their names, sizes and safe areas into ../pictures.json. Needs Playwright.
// They are stand-ins: clear and in the right place. Whoever draws them anew only replaces the files, and does not run this again.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const here=path.dirname(fileURLToPath(import.meta.url)),art=path.join(here,'../../../Art'),list=path.join(here,'../pictures.json'),out=path.join(here,'../Resources/Looks/Plain/Pictures');
const book=JSON.parse(fs.readFileSync(list,'utf8')),data=f=>'data:image/png;base64,'+fs.readFileSync(path.join(art,f)).toString('base64');
const DARK='#12061F',svg=(w,h,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;
const PICTURES={};const add=(name,w,h,body,safe,what)=>{PICTURES[name]={w,h,body:svg(w,h,body),safe,what};};

// Faces. One rule for all, from one point for each: right over the hair, the eyes just over the middle, and never closer than two fifths of the portrait. CardTests.FacesFillTheCard knows the same rule.
const FACE=[476,322];
const face=(name,file,at,what)=>{const top=at.hair-.01,high=Math.max(.4,(at.eyes[1]-top)*2.04),wide=high*FACE[0]/FACE[1],x=Math.min(1-wide,Math.max(0,at.eyes[0]-wide/2)),s=FACE[1]/high;
  add(name,...FACE,`<image href="${data(file)}" x="${-x*s}" y="${-top*s}" width="${s}" height="${s}"/>`,[90,10,300,215],what);return [x,top,wide,high].map(v=>Math.round(v*1e5)/1e5);};
for(const [hero,at] of Object.entries(book.heroes))at.cut=face('card_'+hero,`Heroes/Resources/Looks/Plain/Pictures/face_${hero}.png`,at,'the face of '+hero+' on the card, from the hair to the chin; signs may stand over its two lower corners');
face('card_nobody','Heroes/Resources/Looks/Plain/Pictures/face_nobody.png',{hair:.27,eyes:[.5,.53]},'the shadow of who is not painted yet');

// The frame. From the edge to the inside, as if light fell on a round rod: rim, body, light, body, rim.
const METALS={metal:['#2B3042','#76809A','#F2F6FF','#A3ADC4','#3A4056'],gold:['#5A2E08','#E08A1E','#FFF6C4','#FFC23C','#7A3E0A'],ember:['#5A0610','#E0281A','#FFE08A','#FF6A24','#7A0A14'],crystal:['#2A2A8C','#5AB4FF','#FFFFFF','#A8E4FF','#6A3CD0']};
const W=516,H=536,T=26,C=26; // the card, how thick its frame is, how much of a corner is cut
const round=(d,inset)=>{const a=inset,b=C+inset*.4;return `M${a+b} ${a}H${W-a-b}L${W-a} ${a+b}V${H-a-b}L${W-a-b} ${H-a}H${a+b}L${a} ${H-a-b}V${a+b}Z`;};
const rod=(m,x=0,y=0)=>{const s=(w,c,o=1)=>`<path d="${round(0,T/2)}" fill="none" stroke="${c}" stroke-opacity="${o}" stroke-width="${w}"/>`;return `<g transform="translate(${x} ${y})">${s(T,DARK)}${s(T-5,m[0])}${s(T-9,m[1])}${s(T-15,m[3])}${s(4,m[2])}</g>`;};
const diamond=(x,y,r,m)=>`<g transform="translate(${x} ${y})"><path d="M0 ${-r}L${r} 0L0 ${r}L${-r} 0Z" fill="${m[1]}" stroke="${DARK}" stroke-width="4" stroke-linejoin="round"/><path d="M0 ${-r+5}L${r-5} 0L0 0Z" fill="${m[2]}"/><path d="M0 ${-r+5}L${-r+5} 0L0 0Z" fill="${m[3]}"/><path d="M0 ${r-5}L${r-5} 0L0 0Z" fill="${m[0]}"/><circle r="${r*.32}" fill="${m[2]}" stroke="${m[0]}" stroke-width="2"/></g>`;
const at4=(n,f)=>[[n,n,0],[W-n,n,90],[W-n,H-n,180],[n,H-n,270]].map(f).join('');
const IRON=['#0E0820','#241A44','#4A3F70','#1C1438','#0A0518'];
add('gauge_empty',W,H,rod(IRON)+[.25,.5,.75].map(q=>`<path d="M4 ${H*q}H${T-4}M${W-T+4} ${H*q}H${W-4}" stroke="#6A5E92" stroke-width="3"/>`).join('')+at4(14,([x,y])=>diamond(x,y,16,IRON)),[0,0,W,H],'the empty Arts gauge: the frame of the card. Only its rim, 26 wide, is seen; the middle is empty');
const G=12,FW=W+2*G,FH=H+2*G,frame=(name,m,more,what)=>add(name,FW,FH,`${more.under??''}${rod(m,G,G)}<g transform="translate(${G} ${G})">${more.over}</g>`,[G,G,W,H],what);
frame('gauge_metal',METALS.metal,{over:at4(14,([x,y])=>diamond(x,y,24,METALS.metal))},'the first half of the gauge is full: plain metal all round. Its middle is empty');
const leaf=(x,y,turn,m,s=1)=>`<g transform="translate(${x} ${y}) rotate(${turn}) scale(${s})"><path d="M-30 0Q-14 -4 0 -22Q14 -4 30 0Q14 6 0 6Q-14 6 -30 0Z" fill="${m[3]}" stroke="${DARK}" stroke-width="4" stroke-linejoin="round"/><path d="M0 -16L6 -2H-6Z" fill="${m[2]}"/></g>`;
frame('gauge_1',METALS.gold,{over:[.3,.5,.7].map(q=>leaf(13,H*q,-90,METALS.gold)+leaf(W-13,H*q,90,METALS.gold)).join('')+[.35,.65].map(q=>leaf(W*q,H-13,180,METALS.gold)).join('')+at4(21,([x,y])=>diamond(x,y,32,METALS.gold))},'Arts can be paid: gold, with leaves and a gem at each corner');
const thorn=(x,y,turn,s,m)=>`<g transform="translate(${x} ${y}) rotate(${turn}) scale(${s})"><path d="M-24 8L-15 -14L-9 -4L0 -34L9 -4L15 -14L24 8Z" fill="${m[1]}" stroke="${DARK}" stroke-width="4" stroke-linejoin="round"/><path d="M-9 6L0 -22L9 6Z" fill="${m[2]}"/></g>`;
frame('gauge_2',METALS.ember,{over:[.16,.3,.44,.58,.72,.86].map(q=>thorn(15,H*q,-90,.72,METALS.ember)+thorn(W-15,H*q,90,.72,METALS.ember)).join('')+[.2,.4,.6,.8].map(q=>thorn(W*q,H-15,180,.72,METALS.ember)).join('')+at4(24,([x,y,r])=>thorn(x,y,r-45,1,METALS.ember))+at4(26,([x,y])=>diamond(x,y,24,METALS.ember))},'the second level of the Arts can be paid: red embers, with flames on all sides');
const shard=(x,y,turn,l,w,m)=>`<g transform="translate(${x} ${y}) rotate(${turn})"><path d="M${-w} 10L${-w*.8} ${-l*.6}L0 ${-l}L${w*.8} ${-l*.6}L${w} 10Z" fill="${m[1]}" stroke="${DARK}" stroke-width="4" stroke-linejoin="round"/><path d="M${-w*.8+3} ${-l*.58}L0 ${-l+6}V8H${-w+4}Z" fill="${m[2]}"/><path d="M${w*.8-3} ${-l*.58}L${w*.35} ${-l*.5}V8H${w-4}Z" fill="${m[4]}"/></g>`;
frame('gauge_3',METALS.crystal,{over:[.42,.62].map(q=>shard(25,H*q,-78,34,10,METALS.crystal)+shard(W-25,H*q,78,34,10,METALS.crystal)).join('')+at4(22,([x,y,r])=>[[-88,40,11],[-2,40,11],[-68,58,13],[-22,58,13],[-45,60,16]].map(([a,l,w])=>shard(x+4*Math.sign(W/2-x),y+4*Math.sign(H/2-y),r+a,l*.62,w,METALS.crystal)).join(''))},'the third level of the Arts can be paid: crystal, with a crown of shards at each corner');
// The word breaks out over the top on a plate of its own form.
const plate=(name,m,[a,b],outline,more,what)=>add(name,508,120,`<defs>${`<linearGradient id="p" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset="1" stop-color="${b}"/></linearGradient>`}</defs>${[[24,DARK],[17,m[0]],[13,m[1]],[7,m[3]],[3,m[2]]].map(([w,c])=>`<path d="${outline}" fill="${w===24?DARK:'none'}" stroke="${c}" stroke-width="${w}" stroke-linejoin="round"/>`).join('')}<path d="${outline}" fill="url(#p)"/>${more}`,[60,20,388,80],what);
plate('gauge_word_1',METALS.gold,['#B8301E','#5A0C14'],'M40 20H468L488 60L468 100H40L20 60Z',diamond(20,60,18,METALS.gold)+diamond(488,60,18,METALS.gold),'behind the word Arts: a red plate in gold');
plate('gauge_word_2',METALS.ember,['#FF7A1E','#8A1010'],'M44 20H464L482 40L470 60L494 84L454 100H54L14 84L38 60L26 40Z',thorn(120,20,0,.62,METALS.ember)+thorn(388,20,0,.62,METALS.ember)+thorn(254,16,0,.5,METALS.ember),'behind the word of the second level: a plate of embers with pointed ends');
plate('gauge_word_3',METALS.crystal,['#6A4CE8','#1C1068'],'M64 20H444L492 60L444 100H64L16 60Z',[[-1,30],[1,478]].map(([s,x])=>shard(x,74,s*62,32,9,METALS.crystal)+shard(x+s*-6,52,s*28,44,11,METALS.crystal)).join(''),'behind the word of the third level: a violet plate between crystals');
for(const [name,m] of Object.entries(METALS)){
  const stops=[[0,DARK],[.1,DARK],[.11,m[0]],[.2,m[1]],[.36,m[3]],[.46,m[2]],[.56,m[2]],[.68,m[3]],[.82,m[1]],[.89,m[0]],[.9,DARK],[1,DARK]].map(([o,c])=>`<stop offset="${o}" stop-color="${c}"/>`).join('');
  add(`gauge_${name}_up`,T,64,`<defs><linearGradient id="r">${stops}</linearGradient></defs><rect width="${T}" height="64" fill="url(#r)"/>`,[0,0,T,64],'what grows up the sides of the card, stretched lengthwise');
  add(`gauge_${name}_across`,64,T,`<defs><linearGradient id="r" x2="0" y2="1">${stops}</linearGradient></defs><rect width="64" height="${T}" fill="url(#r)"/>`,[0,0,64,T],'what grows along the foot and the top of the card, stretched lengthwise');
  add(`gauge_${name}_stud`,56,56,diamond(28,28,25,m),[2,2,52,52],'over a corner that the growing frame has passed');
}
add('gauge_glow',604,624,`<defs><filter id="b" x="-10%" y="-10%" width="120%" height="120%"><feGaussianBlur stdDeviation="11"/></filter></defs><rect x="34" y="34" width="536" height="556" rx="26" fill="none" stroke="#FFFFFF" stroke-width="30" filter="url(#b)"/>`,[0,0,604,624],'the light behind a full frame: white, the game colors it. Its middle is empty');
add('gauge_tip',68,68,diamond(34,34,30,['#C9A84A','#FFF3B0','#FFFFFF','#FFFFFF']),[4,4,60,60],'the end of the frame that grows: the eye has to find at once how far it is');
add('gauge_light',68,68,`<defs><radialGradient id="g"><stop offset="0" stop-color="#FFFFFF"/><stop offset=".3" stop-color="#FFFFFF" stop-opacity=".9"/><stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/></radialGradient></defs><circle cx="34" cy="34" r="33" fill="url(#g)"/>`,[14,14,40,40],'what runs up the frame at the second level: white, the game colors it');
add('gauge_star',88,88,`<defs><radialGradient id="g"><stop offset="0" stop-color="#FFFFFF" stop-opacity=".9"/><stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/></radialGradient></defs><circle cx="44" cy="44" r="24" fill="url(#g)"/><path d="M44 2Q47 41 86 44Q47 47 44 86Q41 47 2 44Q41 41 44 2Z" fill="#FFFFFF"/>`,[20,20,48,48],'what twinkles on the frame at the third level: white, the game colors it');

// The items are painted since T-261: art-src/items/into_app.py writes item_*.png. Their rows in pictures.json stay as they are.

const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,p] of Object.entries(PICTURES)){await page.setViewportSize({width:p.w,height:p.h});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${p.body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
await browser.close();
// The list, one row for each picture. Those of pictures.mjs stay as they are written there.
book.pictures=[...book.pictures.filter(p=>!PICTURES[p.name]),...Object.entries(PICTURES).map(([name,p])=>({name,size:[p.w,p.h],safe:p.safe,what:p.what}))].sort((a,b)=>a.name<b.name?-1:1);
const row=o=>JSON.stringify(o).replace(/":/g,'": ').replace(/,(?=["\d{[-])/g,', ');
fs.writeFileSync(list,`{\n "about": ${JSON.stringify(book.about)},\n "heroes": {\n${Object.entries(book.heroes).map(([h,v])=>`  "${h}": ${row(v)}`).join(',\n')}\n },\n "pictures": [\n${book.pictures.map(p=>'  '+row(p)).join(',\n')}\n ]\n}\n`);
console.log(Object.keys(PICTURES).length+' pictures');
