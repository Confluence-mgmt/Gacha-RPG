// A: Bronze and Glass
const FIGSTYLE = { outline: '#1b0c17', rim: '#ffb070', sticker: 1.3, stickerColour: '#ffe9c4' };   // the pale edge lifts a red hero off warm glass
const K = T.tok, P = k => parseFloat(K[k]);
const W3 = 'http://www.w3.org/2000/svg', uri = s => `url("data:image/svg+xml,${encodeURIComponent(s)}")`;
// a cast frame with cut corners and rivets, stretched as a nine-part border
const castFrame = (fill, op = 1) => uri(`<svg xmlns="${W3}" width="60" height="60"><defs><linearGradient id="m" x2=".7" y2="1"><stop stop-color="#ffe0a0"/><stop offset=".28" stop-color="#c58443"/><stop offset=".55" stop-color="#7c4426"/><stop offset=".8" stop-color="#d1914c"/><stop offset="1" stop-color="#5a2c1e"/></linearGradient></defs>
<path d="M11 .5H49L59.5 11V49L49 59.5H11L.5 49V11Z" fill="url(#m)" stroke="#1b0c17"/><path d="M12.5 5H47.500L55 12.500V47.500L47.5 55H12.500L5 47.500V12.500Z" fill="${fill}" fill-opacity="${op}" stroke="#1b0c17" stroke-width="1.4"/><path d="M13 7H47L53 13" fill="none" stroke="#ffdf9a" stroke-opacity=".35"/>
${[[9.5, 9.5], [50.5, 9.5], [9.5, 50.5], [50.5, 50.5]].map(([x, y]) => `<circle cx="${x}" cy="${y}" r="3" fill="#ffe3a8" stroke="#1b0c17" stroke-width="1"/>`).join('')}</svg>`);
st.setProperty('--frame', castFrame('#2d1524', .95)); st.setProperty('--frame2', castFrame('#2d1524', 0).replace('fill-opacity%3D%220%22', 'fill-opacity%3D%220%22'));
// a pane of leaded glass from a few colours
function pane(w, h, cols, seed = 1, cell = 26, light = .5, vein = .42) {
  const S = 2, c = Scene.make(w * S, h * S), g = c.getContext('2d'), r = Scene.rng(seed), P = []; for (let y = -1; y <= h / cell + 1; y++) for (let x = -1; x <= w / cell + 1; x++) P.push([(x + .1 + r() * .8) * cell * S, (y + .1 + r() * .8) * cell * S, cols[Math.floor(r() * cols.length)], .86 + r() * .28]);
  const im = g.createImageData(w * S, h * S), D = im.data, H = v => [1, 3, 5].map(i => parseInt(v.slice(i, i + 2), 16)); P.forEach(p => p[2] = H(p[2]));
  for (let y = 0; y < h * S; y++) for (let x = 0; x < w * S; x++) { let a = 1e9, b = 1e9, q; for (const p of P) { const d = Math.hypot(x - p[0], y - p[1]); if (d < a) { b = a; a = d; q = p; } else if (d < b) b = d; } const i = (y * w * S + x) * 4, e = b - a, k = e < 1.5 * S ? vein : e < 2.6 * S ? Math.max(.86, vein + .08) : 1, l = q[3] * (1.12 - y / h / S * light * .45); for (let j = 0; j < 3; j++) D[i + j] = q[2][j] * l * k + (e < 1.5 * S ? [70, 30, 20][j] * .3 * (vein < .5) : 0); D[i + 3] = 255; }
  g.putImageData(im, 0, 0); return `url(${c.toDataURL()})`;
}
const EG = { fire: ['#c9302c', '#e8622e', '#8f1f3a', '#f29a3a'], water: ['#1f5fae', '#2f94cf', '#1c3f8a', '#6cc5e0'], earth: ['#6b7a34', '#a08a3a', '#4d5a2c', '#c9b25a'], light: ['#e0a83a', '#f5d27a', '#c47f2a', '#fff0bd'], dark: ['#4a2a8a', '#7a3fae', '#331a5e', '#b06ad0'] };
const eg = {}; ELS.forEach((e, i) => eg[e] = pane(120, 150, EG[e], i + 3, 24)); 
st.setProperty('--glass', pane(300, 52, ['#ffbf55', '#ffb03f', '#ffca6b', '#ffb84a'], 4, 38, .25, .84)); st.setProperty('--glass2', pane(200, 52, ['#7ed8bd', '#8fe3ca', '#74cdb2'], 6, 34, .25, .84));

const arcArch = 'M4 86 V31 C6 15 18 6 32 2 C46 6 58 15 60 31 V86';
const stat = s => `<span class="row is" style="color:${{ atk: '#ffb05c', def: '#8fd8ff', burn: '#ff8a5c', brk: '#ffd98a' }[s]}">${{ atk: ph('sword') + ph('arrow-fat-up'), def: ph('shield') + ph('arrow-fat-up'), burn: ph('fire'), brk: ph('shield') + ph('arrow-fat-down') }[s]}</span>`;
const LEFT = { skill: 14, eq: 40 };   // seconds a full wait takes on these pictures
function unitCard(k) { const u = UNITS[k], ready = Math.floor(u.gauge / 100), up = ready ? 9 : 0, wait = Math.ceil((1 - u.skill) * LEFT.skill);
  return `<div style="position:relative;width:${K['overlay.card-width']};height:${K['overlay.card-height']}">
  <div class="panel abs" style="inset:14px 0 0 0"></div>
  <div class="abs" data-tap="skill ${u.name}" style="left:5px;top:${-up}px;width:64px;height:92px;${ready ? 'filter:drop-shadow(0 0 9px #ffcf4d) drop-shadow(0 0 3px #fff2c0)' : 'filter:drop-shadow(0 3px 4px rgba(0,0,0,.6))'}">
   <div class="arch abs" style="left:2px;top:3px;width:${K['overlay.portrait-width']};height:${K['overlay.portrait-height']};background:${eg[u.el]} center/cover"><div class="abs" style="left:-1px;bottom:-4px">${head(k, 'hd')}</div>${wait ? `<div class="abs" style="inset:0;background:rgba(20,8,18,.5);clip-path:inset(0 0 ${u.skill * 100}% 0)"></div>` : ''}</div>
   <svg class="abs" style="left:0;top:0" width="64" height="90"><path d="${arcArch} H4" fill="none" stroke="#1b0c17" stroke-width="7"/><path d="${arcArch} H4" fill="none" stroke="#7c4426" stroke-width="4.5"/><path d="${arcArch}" pathLength="100" stroke-dasharray="${u.skill * 100} 200" fill="none" stroke="${wait ? '#8fd8ff' : '#ffe6a8'}" stroke-width="4"/></svg>
   ${wait ? `<div class="num heading" style="left:0;right:0;bottom:10px;text-align:center">${wait}</div>` : ''}
   <div class="abs is" style="left:-4px;top:-3px;width:24px;height:24px;border-radius:50%;display:grid;place-items:center;background:#1b0c17;box-shadow:0 0 0 1.5px #d1914c;color:var(--${u.el})">${el(u.el)}</div>
  </div>
  ${ready ? `<div class="abs row num is" style="left:${77}px;top:-3px;color:#ffe08a;gap:0"><span class="small" style="margin-right:3px">READY</span>${ph('caret-double-up').repeat(ready)}</div>` : ''}
  <div class="abs" style="left:75px;right:12px;top:20px">
   <div class="row body" style="justify-content:space-between;height:15px"><span>${n(u.hp)}</span><span class="row" style="gap:1px">${u.st.map(stat).join('')}</span></div>
   <div class="bar" style="height:${K['overlay.health-height']};margin-top:2px"><i style="width:${u.hp / u.hpMax * 100}%;background:linear-gradient(#c4f59a,${u.hp / u.hpMax < .5 ? '#f0a53a,#b8651c' : '#6cc24f,#2f7f3a'})"></i></div>
   <div class="row" style="gap:2px;margin-top:3px">${[0, 1, 2].map(i => { const v = Math.max(0, Math.min(1, u.gauge / 100 - i)); return `<div class="bar" style="flex:1;height:${K['overlay.gauge-height']};transform:skewX(-14deg)"><i style="width:${v * 100}%;background:${v == 1 ? 'linear-gradient(#fff6c8,#ffc93a 45%,#e8871e);box-shadow:0 0 6px #ffb52e' : 'linear-gradient(#c99a4a,#8a5a26)'}"></i></div>`; }).join('')}</div>
   <div class="row" style="gap:3px;margin-top:5px">${u.eq.map((v, i) => { const w = Math.ceil((1 - v) * LEFT.eq); return `<div data-tap="equipment" class="${w ? 'is' : ''}" style="position:relative;flex:1;height:${K['overlay.equipment-height']};display:flex;align-items:center;justify-content:center;gap:1px;background:${w ? '#2a1320' : 'linear-gradient(#7a4350,#47232f)'};box-shadow:inset 0 1px 0 rgba(255,220,160,${w ? .15 : .4}),0 0 0 1px #1b0c17,0 0 0 2px ${w ? '#6b4030' : '#d1914c'};color:${w ? '#c79f8a' : 'var(--gold)'}">${ph(EQ[i])}${w ? `<span class="small" style="color:var(--cream)">${w}</span>` : ''}${w ? `<i style="position:absolute;left:0;bottom:0;height:2.5px;width:${v * 100}%;background:#8fd8ff"></i>` : ''}</div>`; }).join('')}</div>
  </div></div>`; }

const NUMS = { // told apart by size, shape and word, never by color alone
  normal: (x, y, v) => `<div class="num heading" style="left:${x}px;top:${y}px">${v}</div>`,
  crit: (x, y, v) => `<div class="num title" style="left:${x}px;top:${y}px;color:#ffcf5a;transform:rotate(-4deg)"><span class="small" style="display:block;color:#ffe9b8">CRITICAL</span>${v}</div>`,
  super: (x, y, v) => `<div class="abs" style="left:${x}px;top:${y}px;z-index:3"><svg class="abs" style="left:-34px;top:-25px" width="190" height="104" viewBox="0 0 250 132" preserveAspectRatio="none"><path d="M8 72 L44 58 L30 30 L74 44 L86 6 L116 38 L152 2 L160 40 L212 16 L196 52 L246 60 L200 80 L226 116 L168 98 L146 130 L118 100 L78 126 L74 94 L22 110 L46 82Z" fill="#c74a1a" stroke="#1b0c17" stroke-width="5"/><path d="M34 71 L60 60 L52 42 L84 52 L94 24 L118 48 L144 22 L152 50 L190 36 L180 58 L216 62 L182 76 L198 100 L160 90 L142 114 L118 92 L86 110 L82 86 L46 96 L62 78Z" fill="#ff8a2a" stroke="#ffe3a0" stroke-width="1.5"/></svg><div class="num number" style="color:#fff6d8;transform:rotate(-5deg)"><span class="small" style="display:block;margin-left:8px;color:#ffe9b8">SUPER CRITICAL</span>${v}</div></div>`,
  weak: (x, y, v) => `<div class="num heading row" style="left:${x}px;top:${y}px;color:#ffb27a;gap:4px">${v}<span class="small row is" style="gap:1px;color:#ffe0c0">WEAK${ph('caret-double-up')}</span></div>`,
  resist: (x, y, v) => `<div class="num body row" style="left:${x}px;top:${y}px;color:#cfd6ea;gap:3px"><span class="small row is">${ph('shield-chevron')}RESIST</span>${v}</div>`,
};
const place = (x, y, more = '') => `position:absolute;left:${x}px;top:${y}px;${more}`;
const wallet = () => `<span class="row" style="gap:4px"><span style="color:#8fe06b">${ph('lightning')}</span>84 / 120</span><span class="row" style="gap:4px"><span style="color:#ffcf4d">${ph('coins')}</span>182,400</span>${gems()}`;
const gems = () => `<span class="row" data-tap="buy gems" style="gap:5px">${crystal()}1,240<span class="is" style="display:grid;place-items:center;width:20px;height:20px;background:linear-gradient(#ffd98a,#e0913a);color:#1b0c17;box-shadow:0 0 0 1px #1b0c17">${ph('plus', 'bold')}</span></span>`;
// the page you are on stands up out of the bar in lit glass. Summon is one of five, not louder than the rest
const navA = a => `<div class="tabs">${NAV.map(([t, i], k) => `<div class="tab ${k == a ? 'on' : ''}" ${`data-tap="tab ${t}"`} style="left:${6 + k * 77}px">${k == a ? `<svg class="abs" style="left:0;top:0;z-index:-1" width="70" height="84"><defs><clipPath id="nv"><path d="M3 81V26C6 13 18 6 35 2C52 6 64 13 67 26V81Z"/></clipPath></defs><foreignObject width="70" height="84" clip-path="url(#nv)"><div style="width:70px;height:84px;background:var(--glass) 30% 0/300px 100px"></div></foreignObject><path d="M3 81V26C6 13 18 6 35 2C52 6 64 13 67 26V81Z" fill="none" stroke="#1b0c17" stroke-width="5"/><path d="M3 81V26C6 13 18 6 35 2C52 6 64 13 67 26V81Z" fill="none" stroke="#e8b060" stroke-width="2.5"/></svg>` : ''}<span class="${k == a ? 'il' : ''}">${ph(i)}</span><span>${t}</span></div>`).join('')}</div>`;

const SCREENS = {
  battle() {
    document.body.innerHTML = `<canvas class="bg"></canvas><div id="field"></div>
    <div class="abs slim row body" style="left:52px;top:12px;padding:5px 10px;gap:10px;color:var(--gold)">Wave 3 of 3<span class="row is" style="gap:3px;color:var(--cream)">${ph('timer')}1:24</span></div>
    <div class="abs" style="left:236px;top:9px;width:${K['overlay.boss-width']}">
     <div class="row" style="justify-content:space-between;align-items:end;padding:0 6px 2px"><span class="d num heading" style="position:static">The Fallen Bell</span><span class="row edge" style="gap:4px">${stat('brk')}${stat('burn')}</span></div>
     <div class="panel" style="height:${K['overlay.boss-bar-height']};position:relative"><div class="abs" style="inset:-1px;background:#5f1a2c"><i style="display:block;height:100%;width:63%;background:linear-gradient(#ff9a7a,#d8323a 45%,#8f1730);box-shadow:2px 0 0 #ffe3a0"></i></div><span class="num small" style="right:6px;top:1px;-webkit-text-stroke-width:4px">12 bars left</span></div>
     <div class="row" style="gap:8px;margin-top:3px;padding:0 7px"><span class="num small" style="position:static;-webkit-text-stroke-width:4px;color:#c4ecff">BREAK</span><div class="bar" style="flex:1;height:${K['overlay.break-height']}"><i style="width:28%;background:linear-gradient(#e0f8ff,#4db8f0)"></i></div>
      <div class="row" style="gap:3px">${[1, 1, 1, 0, 0].map(v => `<svg width="17" height="19" viewBox="0 0 20 22" style="filter:drop-shadow(0 0 ${v ? '4px #ff4fa0' : '0 #000'})"><path d="M10 1 C5 2 5 8 4 13 L1 18 H19 L16 13 C15 8 15 2 10 1Z" fill="${v ? '#ff5aa8' : '#2d1524'}" stroke="${v ? '#ffe0ee' : '#c98a45'}" stroke-width="1.7"/><circle cx="10" cy="20" r="1.8" fill="${v ? '#ffe0ee' : '#c98a45'}"/></svg>`).join('')}</div></div>
    </div>
    <div class="abs row" style="right:50px;top:10px;gap:10px">${[['repeat', 1, 'auto'], ['fast-forward', 1, 'speed'], ['pause', 0, 'pause']].map(([i, on, t]) => `<div class="med" data-tap="${t}" style="${on ? 'color:#1b0c17;background:radial-gradient(circle at 35% 28%,#ffe9b0,#f0a53a 75%)' : ''}">${ph(i)}</div>`).join('')}</div>
    <div class="abs" style="left:58px;top:56px"><div class="num heading" style="position:static;color:#ffcf5a">3 chain</div><div class="num small" style="position:static;-webkit-text-stroke-width:4px;margin-top:2px">+20% damage</div></div>
    ${NUMS.super(692, 84, '48,210')}${NUMS.weak(686, 204, '9,204')}${NUMS.normal(566, 246, '1,186')}${NUMS.crit(442, 226, '12,640')}${NUMS.resist(276, 150, '214')}
    <div class="abs row" style="left:${K['overlay.side']};right:${K['overlay.side']};bottom:9px;justify-content:space-between">${['kaeda', 'maren', 'bram', 'oriel'].map(unitCard).join('')}</div>
    <div class="standin" style="left:290px;top:88px">Stand-in figures</div>`;
    paint(); const F = '#field', u = (k, x, y, o = {}) => { const c = put(F, fig(k, .8, 2, o), 'unit'); shadow(x, y, o.sw || 70); c.style.left = x + 'px'; c.style.top = y + 8 + 'px'; c.style.zIndex = Math.round(y); };
    u('boss', 600, 284, { sw: 230 }); u('maren', 172, 241, { sw: 46 }); u('oriel', 96, 277); u('bram', 262, 280, { sw: 96 }); u('kaeda', 398, 272);
    document.querySelector(F).insertAdjacentHTML('beforeend', `<div style="${place(404, 122, 'z-index:400;width:240px;transform:rotate(46deg)')}">${FX.svg('fire', 'glass')}</div>`);
  },
  home() {
    const side = ([t, i, c]) => `<div class="col" data-tap="${t}" style="align-items:center;gap:6px"><div class="med">${ph(i)}${c ? `<span class="dot">${c}</span>` : ''}</div><span class="lab small">${t}</span></div>`;
    document.body.innerHTML = `<canvas class="bg"></canvas><div class="abs" style="inset:auto 0 0 0;height:330px;background:linear-gradient(rgba(27,12,23,0),rgba(27,12,23,.86) 45%)"></div><div id="field"></div>
    <div class="abs row" style="left:12px;right:16px;top:50px;gap:9px"><div data-tap="profile" style="position:relative;width:54px;height:60px"><div class="abs" style="inset:0;clip-path:polygon(50% 0,100% 22%,100% 78%,50% 100%,0 78%,0 22%);background:linear-gradient(135deg,#ffe0a0,#7c4426 60%,#d1914c)"></div><div class="abs" style="inset:3px;clip-path:polygon(50% 0,100% 22%,100% 78%,50% 100%,0 78%,0 22%);background:${eg.fire} center/cover">${head('kaeda', '', { w: 50, h: 58, up: 28, res: 1 })}</div></div>
     <div class="col lab" style="gap:4px;flex:1"><span class="heading" style="line-height:1">Apprentice</span><span class="row small" style="gap:6px">Rank 24<i class="bar" style="width:52px;height:6px"><i style="width:62%;background:var(--gold)"></i></i></span></div>
     <div class="med" data-tap="settings">${ph('gear-six')}</div></div>
    <div class="abs row slim" style="left:12px;right:12px;top:118px;height:36px;justify-content:space-around">${wallet()}</div>
    <div class="abs col" style="left:18px;top:180px;gap:16px">${[SIDE[0], SIDE[3]].map(side).join('')}</div>
    <div class="abs panel col" style="right:12px;top:172px;width:72px;padding:6px 0 4px;gap:12px;align-items:center">${[SIDE[1], SIDE[2]].map(side).join('')}</div>
    <div class="abs" style="left:14px;right:14px;top:560px"><div class="btn large" data-tap="continue" style="justify-content:space-between"><span class="col" style="align-items:start;gap:2px"><span class="title" style="line-height:1">Continue</span><span class="body">Chapter 1, The First Bell, 1-6</span></span><span class="il">${ph('play')}</span></div></div>
    <div class="abs row" style="left:14px;right:14px;top:645px;gap:8px;align-items:stretch;height:84px"><div class="panel row" data-tap="raid" style="flex:2.1;gap:8px;overflow:hidden"><div style="width:62px;align-self:stretch;margin:-1px 0 -1px -1px;background:${eg.dark} center/cover;position:relative;overflow:hidden"><div id="mini" class="abs" style="left:50%;top:2px;transform:translateX(-50%)"></div></div><div class="col" style="gap:4px"><span class="body">Raid <span class="small soft">2 days left</span></span><span class="d heading" style="color:var(--gold);line-height:.98">The Fallen<br>Bell</span></div></div>
     ${MODES.slice(1).map(([t, i, s], k) => `<div class="panel col" data-tap="${t}" style="flex:1;align-items:center;justify-content:center;gap:2px"><span style="color:var(--gold)">${ph(i)}</span><span class="body">${t}</span><span class="small soft">${s}</span></div>`).join('')}</div>
    ${navA(0)}${standin}`;
    paint(); hero('kaeda', 196, 540, 2.1, 2); document.querySelector('#mini').append(fig('boss', .32, 2));
    Object.assign(document.querySelector('.standin').style, { left: '196px', top: '538px', transform: 'translateX(-50%)' });
  },
  summon() {
    document.body.innerHTML = `<canvas class="bg"></canvas><div class="abs" style="inset:auto 0 0 0;height:420px;background:linear-gradient(rgba(27,12,23,0),rgba(27,12,23,.93) 42%)"></div><div id="field"></div>
    <div class="abs row slim" style="left:12px;right:12px;top:50px;height:40px;justify-content:space-between;padding:0 6px"><span class="row" data-tap="back" style="gap:4px"><span style="transform:scaleX(-1)">${ph('caret-right')}</span><span class="d heading">Summon</span></span>${gems()}</div>
    <div class="abs row small" style="left:14px;right:14px;top:104px;justify-content:space-between"><div class="slim row is" style="padding:4px 9px;gap:4px">${ph('timer')}9 days left</div><div class="slim row is" data-tap="odds" style="padding:4px 9px;gap:4px">${ph('info')}Odds</div></div>
    <div class="abs col" style="left:16px;right:16px;top:474px;align-items:center"><div class="row num body" style="position:static;gap:7px;color:var(--gold)"><span style="color:var(--fire)">${el('fire')}</span>Ascended</div><div class="d num hero" style="position:static;line-height:1;font-weight:700;-webkit-text-stroke-width:7px">Kaeda Voss</div><div class="lab" style="margin-top:3px">Hits harder the longer a boss stays broken</div></div>
    <div class="abs panel" style="left:14px;right:14px;top:574px;padding:3px 10px 5px"><div class="row" style="justify-content:space-between"><span>Ascended for sure in <span class="heading" style="color:var(--gold)">28</span> pulls</span><span class="soft">42 / 70</span></div><div class="bar" style="height:9px;margin-top:4px"><i style="width:60%;background:linear-gradient(#fff6c8,#ffc93a 45%,#e8871e);box-shadow:0 0 8px #ffb52e"></i></div><div class="row small soft" style="justify-content:space-between;margin-top:7px">${ODDS.map(o => `<span>${o[0]} <span style="color:var(--cream)">${o[1]}</span></span>`).join('')}</div></div>
    <div class="abs row" style="left:14px;right:14px;top:662px;gap:8px"><div class="btn second" data-tap="1 pull" style="flex:1;height:66px;flex-direction:column;gap:0;padding:0">1 pull<span class="row body" style="gap:3px">${crystal()}5</span></div><div class="btn" data-tap="10 pulls" style="flex:1.8;height:66px;flex-direction:column;gap:0;padding:0">10 + 1 pulls<span class="row body" style="gap:3px">${crystal()}50, one 5★ or better</span></div></div>
    ${navA(2)}${standin}`;
    paint(); document.querySelector('#field').insertAdjacentHTML('afterbegin', `<div style="position:absolute;left:-10px;top:150px;width:420px">${FX.svg('fire', 'glass')}</div>`); hero('kaeda', 200, 470, 2.4, 2);
    Object.assign(document.querySelector('.standin').style, { left: '50%', top: '142px', transform: 'translateX(-50%)' });
  },
};
const paint = () => { const c = document.querySelector('canvas.bg'), w = innerWidth * 2, h = innerHeight * 2, s = Scene[T.world](w, h, SCREEN); c.width = w; c.height = h; c.getContext('2d').drawImage(s, 0, 0); };
const shadow = (x, y, w, c = 'rgba(16,6,16,.6)') => document.querySelector('#field').insertAdjacentHTML('beforeend', `<div style="position:absolute;left:${x - w / 2}px;top:${y - w * .1}px;width:${w}px;height:${w * .2}px;border-radius:50%;background:${c};filter:blur(3px)"></div>`);
const hero = (k, x, y, res, px) => { shadow(x, y - 4, res * 100); const c = put('#field', fig(k, res, px, { sticker: .7 }), 'unit'); c.style.left = x + 'px'; c.style.top = y + 8 * res + 'px'; return c; };

// frames for each rarity: the shape grows, so they read without colour
function rarity(tier, k = 'kaeda') {
  const i = TIERS.findIndex(t => t[1] == tier), e = UNITS[k].el, M = ['mid', 'light', 'shade'].map(c => K[`frame.rarity.${tier}.${c}`]), LW = P('frame.line');
  const arch = i < 1 ? 'M8 10 H72 V106 H8Z' : 'M8 106 V40 C10 22 24 12 40 7 C56 12 70 22 72 40 V106Z';
  const fins = i > 1 ? `<path d="M40 -4 L46 8 L40 14 L34 8Z M3 100 L-4 112 L14 112Z M77 100 L84 112 L66 112Z" fill="url(#g${i}${k})" stroke="#1b0c17" stroke-width="1.5"/>` : '';
  const wings = i > 2 ? [0, 1, 2].map(j => `<path d="M6 ${46 + j * 13} L${-9 + j * 2.5} ${36 + j * 13} L${-6 + j * 2} ${52 + j * 13}Z M74 ${46 + j * 13} L${89 - j * 2.5} ${36 + j * 13} L${86 - j * 2} ${52 + j * 13}Z" fill="${['#7ed8bd', '#ff8a2a', '#c08bff'][i > 3 ? j : 0]}" stroke="#1b0c17" stroke-width="1.5"/>`).join('') : '';
  const crown = i > 3 ? Array.from({ length: 11 }, (_, j) => { const a = Math.PI * (1.02 + j / 10 * .96), R = j % 2 ? 50 : 59, p = (r, d) => (40 + Math.cos(a + d) * r).toFixed(1) + ' ' + (46 + Math.sin(a + d) * r * .98).toFixed(1); return `<path d="M${p(36, -.10)}L${p(R, 0)}L${p(36, .10)}Z" fill="${j % 2 ? '#ff8a2a' : '#ffe08a'}" stroke="#1b0c17" stroke-width="1.3"/>`; }).join('') : '';
  return `<div class="rar" style="position:relative;width:${K['frame.window-width']};height:${K['frame.window-height']};${i > 3 ? 'filter:drop-shadow(0 0 7px #ff9a2e)' : ''}"><svg class="abs" style="left:0;top:0;overflow:visible" width="80" height="112"><defs><linearGradient id="g${i}${k}" x2="1" y2="1"><stop stop-color="${M[1]}"/><stop offset=".4" stop-color="${M[0]}"/><stop offset=".6" stop-color="${M[2]}"/><stop offset="1" stop-color="${M[1]}"/></linearGradient><clipPath id="c${i}${k}"><path d="${arch}"/></clipPath></defs>${crown}${wings}<path d="${arch}" fill="none" stroke="#1b0c17" stroke-width="${LW + 3}"/><path d="${arch}" fill="none" stroke="url(#g${i}${k})" stroke-width="${LW}"/><path d="${arch}" fill="none" stroke="#1b0c17" stroke-width="2.5"/>
  <foreignObject x="8" y="7" width="64" height="100" clip-path="url(#c${i}${k})"><div style="width:64px;height:100px;background:${i ? eg[e] : 'linear-gradient(#5b5666,#2f2a3a)'} center/cover;display:flex;align-items:end;justify-content:center">${head(k, 'wide', { w: 72, h: 84, up: 34, res: 1 })}</div></foreignObject>${fins}</svg></div>`;
}
