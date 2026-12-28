// The links of the Arts Chain, drawn by us as SVG in the metal of the kit's frames. No picture model, nothing fetched or traced.
//   node pictures.mjs      draws them as PNG files (Resources/Looks/Plain/Pictures), twice as large as they stand on the glass. Needs Playwright.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const GOLD=['#FFF6C8','#FFD85A','#E08A1E','#7A3A10','#FFE9A0'],IRON=['#A79FC4','#6A6090','#453B68','#251C40','#8C82AE'],DARK='#12061F';
const metal=(id,[a,b,c,d])=>`<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset=".3" stop-color="${b}"/><stop offset=".68" stop-color="${c}"/><stop offset="1" stop-color="${d}"/></linearGradient>`;
const svg=(w,h,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;
// Flat: a long ring with a bevel. Lit from above as every frame of the kit; the inner edge is lit from below. Open: broken in the middle, its halves turned against each other.
const ring=(m,shine)=>`<rect x="20" y="20" width="88" height="56" rx="28" fill="none" stroke="${DARK}" stroke-width="36"/><rect x="20" y="20" width="88" height="56" rx="28" fill="none" stroke="url(#m)" stroke-width="25"/>
<rect x="30.5" y="30.5" width="67" height="35" rx="17.5" fill="none" stroke="url(#i)" stroke-width="4"/><path d="M20 30 Q28 13 48 13 H84" fill="none" stroke="#FFFFFF" stroke-opacity="${shine}" stroke-width="5" stroke-linecap="round"/>`;
const defs=m=>`<defs>${metal('m',m)}<linearGradient id="i" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${m[3]}"/><stop offset="1" stop-color="${m[4]}"/></linearGradient>
<clipPath id="l"><path d="M0 0H54L44 24L56 48L42 96H0Z"/></clipPath><clipPath id="r"><path d="M128 0H78L68 24L80 48L66 96H128Z"/></clipPath></defs>`;
// The crystal of the ruins in the backdrops: a cut stone, violet to ice blue, in the hole of the link.
const crystal=`<g transform="translate(64 48) scale(.74 .86) translate(-64 -48)"><path d="M64 13L89 48L64 83L39 48Z" fill="${DARK}" stroke="${DARK}" stroke-width="9" stroke-linejoin="round"/><path d="M64 15V48H41Z" fill="#E9FBFF"/><path d="M64 15V48H87Z" fill="#7FE3FF"/><path d="M41 48H64V81Z" fill="#8F6BFF"/><path d="M87 48H64V81Z" fill="#5A34D6"/><path d="M64 27L74 48L64 66L54 48Z" fill="#C9F4FF" fill-opacity=".85"/><path d="M57 30L50 41" stroke="#FFFFFF" stroke-width="4" stroke-linecap="round"/></g>`;
const flat=(m,shine,stone='')=>svg(128,96,defs(m)+ring(m,shine)+stone);
const open=m=>svg(128,96,defs(m)+`<g transform="rotate(-14 30 48) translate(0 4) scale(.94)" clip-path="url(#l)">${ring(m,.95)}</g><g transform="translate(7 2) rotate(14 98 48) scale(.94)" clip-path="url(#r)">${ring(m,.95)}</g>`);
// On its edge: a short bar that joins two flat ones.
const edge=m=>svg(64,40,`<defs>${metal('m',m)}</defs><rect x="2" y="2" width="60" height="36" rx="16" fill="${DARK}"/><rect x="7" y="8" width="50" height="24" rx="11" fill="url(#m)"/>`);
// The light behind the frame: white, a color of the look tints it. Stretched to about five times as wide as high.
const glow=svg(640,160,`<defs><filter id="b" x="-10%" y="-20%" width="120%" height="140%"><feGaussianBlur stdDeviation="8"/></filter></defs><rect x="20" y="14" width="600" height="132" rx="14" fill="#FFFFFF" filter="url(#b)"/>`);
const PICTURES={chain_glow:[640,160,glow],chain_link:[128,96,flat(GOLD,.95,crystal)],chain_link_off:[128,96,flat(IRON,.28)],chain_link_open:[128,96,open(GOLD)],chain_joint:[64,40,edge(GOLD)],chain_joint_off:[64,40,edge(IRON)]};
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const out=path.join(path.dirname(fileURLToPath(import.meta.url)),'../Resources/Looks/Plain/Pictures');fs.mkdirSync(out,{recursive:true});
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,[width,height,body]] of Object.entries(PICTURES)){await page.setViewportSize({width,height});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
console.log(Object.keys(PICTURES).length+' pictures');await browser.close();
