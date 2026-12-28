// The links of the Arts Chain, drawn by us as SVG in the metal of the kit's frames. No picture model, nothing fetched or traced.
//   node pictures.mjs      draws them as PNG files (Resources/Looks/Plain/Pictures), twice as large as they stand on the glass. Needs Playwright.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const GOLD=['#FFF6C8','#FFD85A','#E08A1E','#7A3A10','#FFE9A0'],IRON=['#A79FC4','#6A6090','#453B68','#251C40','#8C82AE'],DARK='#12061F';
const metal=(id,[a,b,c,d])=>`<linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${a}"/><stop offset=".3" stop-color="${b}"/><stop offset=".68" stop-color="${c}"/><stop offset="1" stop-color="${d}"/></linearGradient>`;
const svg=(w,h,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;
// Flat: a long ring with a bevel. Lit from above as every frame of the kit; the inner edge is lit from below.
const flat=(m,shine)=>svg(128,88,`<defs>${metal('m',m)}<linearGradient id="i" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${m[3]}"/><stop offset="1" stop-color="${m[4]}"/></linearGradient></defs>
<rect x="20" y="20" width="88" height="48" rx="24" fill="none" stroke="${DARK}" stroke-width="34"/><rect x="20" y="20" width="88" height="48" rx="24" fill="none" stroke="url(#m)" stroke-width="23"/>
<rect x="29.5" y="29.5" width="69" height="29" rx="14.5" fill="none" stroke="url(#i)" stroke-width="4"/><path d="M22 27 Q29 13.500 46 13.500 H84" fill="none" stroke="#FFFFFF" stroke-opacity="${shine}" stroke-width="5" stroke-linecap="round"/>`);
// On its edge: a short bar that goes through the holes of two flat ones.
const edge=m=>svg(80,32,`<defs>${metal('m',m)}</defs><rect x="2" y="2" width="76" height="28" rx="14" fill="${DARK}"/><rect x="7" y="7" width="66" height="18" rx="9" fill="url(#m)"/>`);
// The light behind the frame: white, a color of the look tints it. Stretched to about five times as wide as high.
const glow=svg(640,160,`<defs><filter id="b" x="-10%" y="-20%" width="120%" height="140%"><feGaussianBlur stdDeviation="8"/></filter></defs><rect x="20" y="14" width="600" height="132" rx="14" fill="#FFFFFF" filter="url(#b)"/>`);
const PICTURES={chain_glow:[640,160,glow],chain_link:[128,88,flat(GOLD,.95)],chain_link_off:[128,88,flat(IRON,.28)],chain_joint:[80,32,edge(GOLD)],chain_joint_off:[80,32,edge(IRON)]};
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const out=path.join(path.dirname(fileURLToPath(import.meta.url)),'../Resources/Looks/Plain/Pictures');fs.mkdirSync(out,{recursive:true});
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,[width,height,body]] of Object.entries(PICTURES)){await page.setViewportSize({width,height});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
console.log(Object.keys(PICTURES).length+' pictures');await browser.close();
