// The two soft edges of the list, drawn by us as SVG: light, so that a color of the look tints them. No picture model, nothing fetched or traced.
//   node pictures.mjs      draws them as PNG files (Resources/Looks/Plain/Pictures). Needs Playwright.
import fs from 'node:fs';import path from 'node:path';import {createRequire} from 'node:module';import {fileURLToPath} from 'node:url';import {execSync} from 'node:child_process';
const fade=(from,to)=>`<svg xmlns="http://www.w3.org/2000/svg" width="16" height="128" viewBox="0 0 16 128"><linearGradient id="g" x1="0" y1="${from}" x2="0" y2="${to}"><stop offset="0" stop-color="#fff"/><stop offset=".45" stop-color="#fff" stop-opacity=".62"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient><rect width="16" height="128" fill="url(#g)"/></svg>`;
const PICTURES={edge_top:fade(0,1),edge_foot:fade(1,0)};
const require=createRequire(import.meta.url);const pw=()=>{try{return require('playwright');}catch{return require(path.join(execSync('npm root -g').toString().trim(),'playwright'));}};
const out=path.join(path.dirname(fileURLToPath(import.meta.url)),'../../Menu/Resources/Looks/Plain/Pictures');fs.mkdirSync(out,{recursive:true});
const browser=await pw().chromium.launch(),page=await browser.newPage();
for(const [name,body] of Object.entries(PICTURES)){await page.setViewportSize({width:16,height:128});await page.setContent(`<style>*{margin:0;padding:0}svg{display:block}</style>${body}`);fs.writeFileSync(path.join(out,name+'.png'),await page.screenshot({omitBackground:true}));}
console.log(Object.keys(PICTURES).length+' pictures');await browser.close();
