// The links of the Arts Chain, drawn by us as SVG in the metal of the kit's frames, with crystals cut out of our own backdrop. No picture model, nothing fetched.
//   node pictures.mjs      draws them as PNG files (Resources/Looks/Plain/Pictures), twice as large as they stand on the glass. Needs Playwright.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const GOLD=['#FFFBE0','#FFE169','#F5A52A','#A85A14','#FFE9A0'],IRON=['#6E648F','#4A4070','#352B58','#1F1738','#5F5584'],GRAY=['#D9D5E6','#A29CB8','#726B8C','#433C5C','#BDB7D0'],DARK='#12061F';
const metal=(id,[a,b,c,d])=>`<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset=".3" stop-color="${b}"/><stop offset=".68" stop-color="${c}"/><stop offset="1" stop-color="${d}"/></linearGradient>`;
const svg=(w,h,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;
// Flat: a long ring with a bevel. Lit from above as every frame of the kit; the inner edge is lit from below.
const ring=(m,shine)=>`<rect x="20" y="20" width="88" height="56" rx="28" fill="none" stroke="${DARK}" stroke-width="36"/><rect x="20" y="20" width="88" height="56" rx="28" fill="none" stroke="url(#m)" stroke-width="25"/>
<rect x="30.5" y="30.5" width="67" height="35" rx="17.5" fill="none" stroke="url(#i)" stroke-width="4"/><path d="M20 30 Q28 13 48 13 H84" fill="none" stroke="#FFFFFF" stroke-opacity="${shine}" stroke-width="5" stroke-linecap="round"/>`;
const defs=m=>`<defs>${metal('m',m)}<linearGradient id="i" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${m[3]}"/><stop offset="1" stop-color="${m[4]}"/></linearGradient>
<clipPath id="l"><path d="M0 0H66L56 14L66 28L58 48L68 66L56 80L62 96H0Z"/></clipPath><clipPath id="r"><path d="M128 0H70L60 14L70 28L62 48L72 66L60 80L66 96H128Z"/></clipPath></defs>`;
// The crystals are our own painted ones, cut out of the backdrop of the ruins (place_field) along their edges. Each: its outline in the backdrop, and the middle of its foot.
const FIELD='data:image/png;base64,'+fs.readFileSync(path.join(path.dirname(fileURLToPath(import.meta.url)),'../../../Art/UiKit/Resources/Looks/Plain/Pictures/place_field.png')).toString('base64');
const TALL={at:[[108.600,254],[131.100,292.100],[130,334],[116,363],[92,356],[83,341],[83,289.300]],foot:[106,360]},SLIM={at:[[73.300,563.700],[77.200,577.500],[77.500,586.700],[73.300,611.700],[66,630],[48.500,625],[48.500,608],[54.200,578]],foot:[58,628]};
let cuts=0;
const stone=({at,foot},x,y,size,turn=0,rim=5,mirror=1)=>{const id='s'+ ++cuts,p=at.map(q=>q.join(' ')).join('L');return `<g transform="translate(${x} ${y}) rotate(${turn}) scale(${size*mirror} ${size}) translate(${-foot[0]} ${-foot[1]})"><clipPath id="${id}"><path d="M${p}Z"/></clipPath><path d="M${p}Z" fill="${DARK}" stroke="${DARK}" stroke-width="${rim/size*2}" stroke-linejoin="round"/><g clip-path="url(#${id})"><image href="${FIELD}" width="1080" height="1474" preserveAspectRatio="none"/></g></g>`;};
const shine=`<radialGradient id="h"><stop offset="0" stop-color="#FFFFFF" stop-opacity=".95"/><stop offset=".5" stop-color="#FFF6CF" stop-opacity=".7"/><stop offset="1" stop-color="#FFF6CF" stop-opacity="0"/></radialGradient><ellipse cx="64" cy="48" rx="46" ry="40" fill="url(#h)"/>`;
// It is stuck through the link, aslant, and larger where nothing more is to come.
const crystal=stone(TALL,45,79,.68,42,3.500),fullest=shine+stone(TALL,40,84,.86,42,3.500);
const flat=(m,shine,stone='')=>svg(128,96,defs(m)+ring(m,shine)+stone);
// What is left at the end, in gray. The middle link snapped in two, each half with the joint it hung on; the others tilted to the side on which they hang.
const TORN='M0 -10H74L62 12L76 26L60 40L74 56L58 74L70 106H0Z';
const torn=(m,isLeft)=>{const it=`<clipPath id="t"><path d="${TORN}"/></clipPath><rect x="0" y="36" width="30" height="24" rx="10" fill="${DARK}"/><rect x="0" y="41" width="26" height="14" rx="7" fill="url(#m)"/><g transform="translate(14 5) rotate(-7 20 48) scale(.92)"><g clip-path="url(#t)">${ring(m,.8)}</g></g>`;return svg(96,96,defs(m)+(isLeft?it:`<g transform="translate(96 0) scale(-1 1)">${it}</g>`));};
const hangs=(m,turn)=>svg(128,96,defs(m)+`<g transform="rotate(${turn} 64 48) translate(6 5) scale(.9)">${ring(m,.8)}</g>`);
// A small group of crystals on one foot. The right one is the left one in a mirror.
const cluster=`<clipPath id="foot"><path d="M0 0H112V186H0Z"/></clipPath><g clip-path="url(#foot)">${stone(SLIM,78,204,1.350,16,5,-1)}${stone(SLIM,34,204,1.550,-13)}${stone(TALL,56,206,1.450,1)}</g><path d="M6 190V164L17 175H95L106 164V190Z" fill="${DARK}" stroke="${DARK}" stroke-width="4" stroke-linejoin="round"/><path d="M10 187V172L18 179H94L102 172V187Z" fill="url(#m)"/><circle cx="56" cy="183" r="4.500" fill="#E8452F" stroke="${DARK}" stroke-width="2"/>`;
const crystals=left=>svg(112,192,defs(GOLD)+(left?cluster:`<g transform="translate(112 0) scale(-1 1)">${cluster}</g>`));
// On its edge: a short bar that joins two flat ones.
const edge=m=>svg(64,40,`<defs>${metal('m',m)}</defs><rect x="2" y="2" width="60" height="36" rx="16" fill="${DARK}"/><rect x="7" y="8" width="50" height="24" rx="11" fill="url(#m)"/>`);
// Embers on the plate at the largest bonus: the glow of the cracks in the floor of the arena, from below.
let seed=7;const any=()=>(seed=seed*16807%2147483647)/2147483647;
const embers=svg(720,112,`<defs><linearGradient id="e" x1="0" y1="1" x2="0" y2="0"><stop offset="0" stop-color="#FF7A1E" stop-opacity=".95"/><stop offset=".1" stop-color="#C22A12" stop-opacity=".95"/><stop offset=".42" stop-color="#5E0E1C" stop-opacity=".95"/><stop offset="1" stop-color="#260A30" stop-opacity=".9"/></linearGradient></defs><rect width="720" height="112" fill="url(#e)"/>`+Array.from({length:34},()=>{const x=20+any()*680,y=16+any()*88,r=1.2+any()*2.4;return `<circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${(r*2.2).toFixed(1)}" fill="#FF8A2A" fill-opacity=".3"/><circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${r.toFixed(1)}" fill="#FFE27A"/>`;}).join(''));
// The light behind the frame: white, a color of the look tints it. Stretched to about five times as wide as high.
const glow=svg(640,160,`<defs><filter id="b" x="-10%" y="-20%" width="120%" height="140%"><feGaussianBlur stdDeviation="8"/></filter></defs><rect x="20" y="14" width="600" height="132" rx="14" fill="#FFFFFF" filter="url(#b)"/>`);
const PICTURES={chain_embers:[720,112,embers],chain_glow:[640,160,glow],chain_link:[128,96,flat(GOLD,.95,crystal)],chain_link_off:[128,96,flat(IRON,.28)],chain_link_most:[128,96,flat(GOLD,.95,fullest)],chain_half_left:[96,96,torn(GRAY,true)],chain_half_right:[96,96,torn(GRAY,false)],chain_gray_left:[128,96,hangs(GRAY,9)],chain_gray_right:[128,96,hangs(GRAY,-9)],chain_crystal_left:[112,192,crystals(true)],chain_crystal_right:[112,192,crystals(false)],chain_joint:[64,40,edge(GOLD)],chain_joint_off:[64,40,edge(IRON)]};
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const out=path.join(path.dirname(fileURLToPath(import.meta.url)),'../Resources/Looks/Plain/Pictures');fs.mkdirSync(out,{recursive:true});
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,[width,height,body]] of Object.entries(PICTURES)){await page.setViewportSize({width,height});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
console.log(Object.keys(PICTURES).length+' pictures');await browser.close();
