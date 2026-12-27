// The arrows of the summon screens, drawn by us as SVG in the style of UiKit/Preview~/pictures.mjs: light gray where
// a color of the look tints them. No picture model, nothing fetched or traced. All other pictures: portal.py.
//   node pictures.mjs      draws them as PNG files beside the ones of the plain look (Resources/Looks/Plain/Pictures). Needs Playwright.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const D='#0A1118';
const svg=(w,h,body)=>`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;
const PICTURES={
  ...Object.fromEntries([['arrow_before','M66 14L26 60L66 106'],['arrow_next','M26 14L66 60L26 106']].map(([n,d])=>[n,svg(92,120,`<path d="${d}" fill="none" stroke="${D}" stroke-width="34" stroke-linejoin="round" stroke-linecap="round"/><path d="${d}" fill="none" stroke="#fff" stroke-width="20" stroke-linejoin="round" stroke-linecap="round"/>`)])),
};
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const out=path.join(path.dirname(fileURLToPath(import.meta.url)),'../Resources/Looks/Plain/Pictures');fs.mkdirSync(out,{recursive:true});
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,body] of Object.entries(PICTURES)){const [w,h]=body.match(/width="(\d+)" height="(\d+)"/).slice(1).map(Number);await page.setViewportSize({width:w,height:h});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
console.log(Object.keys(PICTURES).length+' pictures');await browser.close();
