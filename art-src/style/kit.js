// The style sheet, the board and the side by side picture. Same content for each direction, dressed by its own files.
const SAY = {
  a: { line: 'Heavy, warm, precious', body: 'The sky is a leaded window and the bells are cast bronze. Panels feel like metal, buttons like lit glass.',
    motion: 'Heavy things settle: quick start, slow stop, one small bounce of metal.', times: [['Button press', 90], ['Panel opens', 240], ['Screen change', 280], ['Damage number', 160], ['Swipe release', 200], ['Ready pulse', 1200]], ease: 'M0 40C6 10 14 -3 26 1S46 0 60 0' },
  b: { line: 'Bright, playful, handmade', body: 'The world is a pop-up book in daylight. Everything is cut paper with a real shadow under it.',
    motion: 'Paper flips and springs: it goes a little too far and comes back.', times: [['Button press', 70], ['Panel opens', 220], ['Screen change', 260], ['Damage number', 180], ['Swipe release', 160], ['Ready pulse', 900]], ease: 'M0 40C8 30 14 -12 28 -5S44 1 60 0' },
  c: { line: 'Clean, calm, modern', body: 'Thin air, porcelain, and sound you can see. Everything that counts is a ring, like a bell seen from below.',
    motion: 'Rings travel out from the finger and fade. Nothing bounces.', times: [['Button press', 80], ['Panel opens', 200], ['Screen change', 240], ['Damage number', 140], ['Swipe release', 180], ['Ready pulse', 1000]], ease: 'M0 40C10 6 24 0 60 0' },
}[DIR];
const NAMED = {
  a: [['ink', 'Lead'], ['panel', 'Panel'], ['raised', 'Raised'], ['bronze', 'Frame'], ['cream', 'Text'], ['gold', 'Title'], ['action', 'Main button'], ['action2', 'Second button'], ['danger', 'Danger'], ['hp', 'Health'], ['gauge', 'Gauge'], ['break', 'Break']],
  b: [['panel', 'Sheet'], ['raised', 'White sheet'], ['shade', 'Groove'], ['ink', 'Text'], ['soft', 'Soft text'], ['navy', 'Deep sheet'], ['action', 'Main button'], ['action2', 'Second button'], ['danger', 'Danger'], ['hp', 'Health'], ['gauge', 'Gauge'], ['break', 'Break']],
  c: [['panel', 'Panel'], ['raised', 'Raised'], ['shade', 'Groove'], ['ink', 'Text, button'], ['soft', 'Soft text'], ['deep', 'Deep'], ['white', 'Second button'], ['action2', 'Glow'], ['danger', 'Danger'], ['hp', 'Health'], ['gauge', 'Gauge'], ['break', 'Break']],
}[DIR];
const TYPE = { a: [54, 29, 21, 15, 13], b: [50, 35, 22, 15, 13], c: [31, 19, 15, 14, 13] }[DIR];
const FXS = { a: 'glass', b: 'paper', c: 'air' }[DIR];
const wrap = { a: h => `<div class="panel" style="padding:9px 10px 12px">${h}</div>`, b: h => `<div class="lift"><div class="cut" style="padding:17px 17px 20px;clip-path:polygon(.8% 6px,34% 0,66% 5px,99.3% 1px,100% 52%,98.8% calc(100% - 4px),61% 100%,28% calc(100% - 5px),.6% 100%,0 46%)">${h}</div></div>`, c: h => `<div class="panel" style="padding:15px 17px 18px">${h}</div>` }[DIR];
const sec = (t, h) => `<section><h2 class="d">${t}</h2>${wrap(h)}</section>`;
const rars = (z, gap) => `<div class="row rars" style="justify-content:space-between;align-items:end;gap:${gap}px">${TIERS.map(([t, c]) => `<div class="col" style="align-items:center;gap:${DIR == 'c' ? 16 : 12}px"><div style="zoom:${z}">${rarity(c)}</div><span>${t}</span></div>`).join('')}</div>`;
const fxs = w => `<div class="row" style="justify-content:space-between;gap:6px">${ELS.map(e => `<div class="col" style="align-items:center;gap:6px"><div class="sw" style="width:${w}px;height:${w * .86}px"><div style="position:absolute;left:3%;top:6%;width:94%">${FX.svg(e, FXS)}</div></div><span class="row" style="gap:3px">${DIR == 'b' ? elB(e, 19) : `<span style="color:var(--${e});font-size:14px">${el(e)}</span>`}${e[0].toUpperCase() + e.slice(1)}</span></div>`).join('')}</div>`;
const kitCSS = document.createElement('style'); kitCSS.textContent = `
.kit { padding: 26px 14px 24px; } .kit, .kit body { overflow: visible; height: auto; } html.long, .long body { height: auto; overflow: visible; }
.kit section { margin-top: 18px; } .kit h2 { font-size: ${DIR == 'c' ? 17 : 24}px; font-weight: 700; margin: 0 0 7px 4px; }
.dir-a.long body { background: radial-gradient(120% 500px at 50% 0, #6b2c3c, #1b0c17); } .dir-b.long body { background: var(--grain), #58c1c9; } .dir-c.long body { background: linear-gradient(#a9bde6, #dcd6ef 40%, #ffe6d8); }
.dir-b.long h2 { font-weight: 900; } .sw { position: relative; } .sw .fx { position: static; display: block; width: 100%; overflow: visible; } .dir-c .sw { border-radius: 50%; background: radial-gradient(circle, #1c4175, #0e2347); }
.sws { display: grid; grid-template-columns: repeat(4, 1fr); gap: 9px 8px; font-size: 12px; text-align: center; } .sws i { display: block; height: 32px; margin-bottom: 4px; }
.dir-a .sws i { box-shadow: 0 0 0 1px #1b0c17, 0 0 0 2.5px #b3753a; } .dir-b .sws i { clip-path: polygon(2% 0, 100% 6%, 97% 100%, 0 94%); } .dir-c .sws i { width: 36px; height: 36px; border-radius: 50%; margin: 0 auto 4px; box-shadow: 0 0 0 2px #fff, 0 0 0 3px #b9c3dd; }
.dir-b .sws div { filter: drop-shadow(0 1px 1.5px rgba(20,38,74,.45)); } .ics { display: grid; grid-template-columns: repeat(8, 1fr); gap: 13px 4px; justify-items: center; font-size: 19px; }`;
document.head.append(kitCSS);

Object.assign(SCREENS, {
  sheet() {
    document.documentElement.classList.add('long'); const t = (s, txt, d) => `<div class="row" style="justify-content:space-between;gap:10px;margin-top:5px"><span ${d ? 'class="d"' : ''} style="font-size:${s}px;line-height:1.08;white-space:nowrap">${txt}</span><span style="font-size:12px">${s}</span></div>`;
    document.body.innerHTML = `<div class="kit"><div class="row" style="gap:12px;margin:0 4px"><span class="d" style="font-size:${DIR == 'c' ? 54 : 76}px;line-height:.9;font-weight:900">${DIR.toUpperCase()}</span><div><div class="d" style="font-size:${DIR == 'c' ? 23 : 34}px;line-height:1">${T.name}</div><div style="font-size:15px;margin-top:4px">${SAY.line}</div></div></div>
    ${sec('Colors', `<div class="sws">${NAMED.map(([k, l]) => `<div><i style="background:var(--${k.replace('_', '-')})"></i>${l}</div>`).join('')}</div>`)}
    ${sec('Elements', fxs(DIR == 'c' ? 62 : 66) + `<div style="font-size:13px;margin-top:9px">Fire curls, water arcs, earth breaks, light rays, dark smears. Each reads without its color.</div>`)}
    ${sec('Rarity frames', `<div style="padding:${{ a: '14px 5px 4px 0', b: '12px 7px 0 4px', c: '18px 14px 0 0' }[DIR]};font-size:13px">${rars({ a: .74, b: .70, c: .60 }[DIR], 2)}</div>`)}
    ${sec('Buttons', `<div class="col" style="gap:${DIR == 'c' ? 20 : 12}px;padding:${DIR == 'c' ? 6 : 0}px"><div class="btn">Main action</div><div class="row" style="gap:${DIR == 'c' ? 20 : 12}px"><div class="btn second" style="flex:1">Second</div><div class="btn danger" style="flex:1">Leave</div></div><div class="row" style="gap:${DIR == 'c' ? 20 : 12}px"><div class="btn press" style="flex:1">Pressed</div><div class="btn off" style="flex:1">${ph('lock-simple')}Rank 30</div></div></div>`)}
    ${sec('Type', t(TYPE[0], 'Kaeda Voss', 1) + t(TYPE[1], 'Continue', 1) + t(TYPE[2], 'The Fallen Bell', 1) + t(TYPE[3], 'Hits harder the longer a boss stays') + t(TYPE[4], 'Rank 24, 84 of 120 energy') + `<div style="font-size:12px;margin-top:8px">${T.fonts.display} for names, ${T.fonts.text} for reading. Never under 11.</div>`)}
    ${sec('Icons', `<div class="ics">${['house', 'users-three', 'bell', 'treasure-chest', 'storefront', 'list-checks', 'envelope-simple', 'megaphone', 'handshake', 'crown-simple', 'trophy', 'calendar-star', 'gear-six', 'lightning', 'coins', 'sword', 'shield-chevron', 'flask', 'heart', 'snowflake', 'drop', 'skull', 'lock-simple', 'timer'].map(i => ph(i, DIR == 'c' ? 'bold' : 'fill')).join('')}</div>`)}
    ${sec('Damage numbers', `<div style="position:relative;height:172px;${DIR == 'a' ? '' : DIR == 'b' ? 'background:var(--grain),#8fd7cf;margin:0 -4px;' : 'background:linear-gradient(#5f7fc0,#b9b0e0);border-radius:16px;margin:0 -4px;'}">${NUMS.super({ a: 76, b: 80, c: 96 }[DIR], { a: 32, b: 42, c: 44 }[DIR], '48,210', .8)}${NUMS.crit(216, 74, '12,640')}${NUMS.normal(20, 132, '1,186')}${NUMS.weak(86, 128, '9,204')}${NUMS.resist(222, 138, '214')}</div>`)}
    ${sec('Motion', `<div class="row" style="gap:16px;align-items:center"><svg width="74" height="62" viewBox="-5 -14 72 60" style="flex:none"><path d="M0 -10V40H64" fill="none" stroke="currentColor" opacity=".5"/><path d="M0 0H62" stroke="currentColor" stroke-dasharray="2 3" opacity=".4"/><path d="${SAY.ease}" fill="none" stroke="var(--${DIR == 'a' ? 'gauge' : 'danger'})" stroke-width="3.5" stroke-linecap="round"/></svg><span style="font-size:14px;line-height:1.25">${SAY.motion}</span></div><div class="col" style="gap:6px;margin-top:10px;font-size:13px">${SAY.times.map(([l, ms]) => `<div class="row" style="gap:8px"><span style="width:104px">${l}</span><i style="width:${ms * .132}px;height:9px;border-radius:${DIR == 'c' ? 9 : 0}px;background:var(--${DIR == 'a' ? 'gauge' : 'break'})"></i><span>${ms} ms</span></div>`).join('')}</div>`)}
    ${sec('Spacing', `<div class="row" style="gap:14px;align-items:end;font-size:12px;text-align:center">${[4, 8, 12, 16, 24].map(s => `<div class="col" style="align-items:center;gap:5px"><i style="width:${s}px;height:${s}px;background:var(--${DIR == 'a' ? 'gold' : 'danger'})"></i>${s}</div>`).join('')}<div class="col" style="align-items:center;gap:5px;margin-left:auto"><i style="width:44px;height:44px;border:2px dashed currentColor"></i>44, smallest touch</div></div>`)}
    </div>`;
  },
  board() {
    document.documentElement.classList.add('long'); const im = (s, w, x = '') => `<img src="../../docs/style/${DIR}/${s}.webp" style="display:block;width:${w}px;border-radius:${DIR == 'c' ? 20 : DIR == 'a' ? 5 : 2}px;box-shadow:0 10px 24px rgba(10,12,40,.45);${x}">`;
    document.body.innerHTML = `<div class="kit" style="padding:24px 20px 26px"><div class="row" style="gap:16px"><span class="d" style="font-size:${DIR == 'c' ? 66 : 92}px;line-height:.85;font-weight:900">${DIR.toUpperCase()}</span><div><div class="d" style="font-size:${DIR == 'c' ? 27 : 40}px;line-height:1">${T.name}</div><div style="font-size:16px;margin-top:5px;line-height:1.25">${SAY.body}</div></div></div>
    <div style="margin-top:18px">${im('battle', 500)}</div><div class="row" style="justify-content:space-between;margin-top:18px">${im('home', 241)}${im('summon', 241)}</div>
    <div style="margin-top:20px">${wrap(`<div style="padding:${DIR == 'c' ? '16px 24px 2px 4px' : '14px 10px 2px 6px'};font-size:14px">${rars({ a: .96, b: .92, c: .80 }[DIR], 4)}</div>`)}</div><div style="margin-top:16px">${wrap(`<div style="font-size:14px">${fxs(86)}</div>`)}</div></div>`;
  },
  compare() {
    document.documentElement.classList.add('long'); const D = TOKENS.directions;
    document.body.innerHTML = `<div style="background:#14151c;color:#fff;padding:22px 18px 24px;font:700 15px 'Albert Sans'"><div class="row" style="gap:18px;align-items:start">${Object.keys(D).map(d => `<div class="col" style="flex:1;gap:14px"><div class="row" style="gap:12px;height:60px"><span style="font:900 58px/1 '${D[d].fonts.display}'">${d.toUpperCase()}</span><span style="font:700 ${d == 'c' ? 21 : 29}px/1 '${D[d].fonts.display}'">${D[d].name}</span></div>${['battle', 'home', 'summon'].map(s => `<img src="../../docs/style/${d}/${s}.webp" style="display:block;width:100%;border-radius:8px">`).join('')}</div>`).join('')}</div></div>`;
  },
});
SCREENS[SCREEN]();
Promise.all([document.fonts.ready, ...[...document.images].map(i => i.decode().catch(() => { throw Error('picture missing: ' + i.src.slice(0, 90)); }))]).then(() => document.documentElement.dataset.ready = 1);
