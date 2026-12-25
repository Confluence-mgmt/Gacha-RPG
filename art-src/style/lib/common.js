// Shared by the three directions: words, element shapes, effects, pictures of units. How it is dressed is up to each one.
const Q = new URLSearchParams(location.search), SCREEN = Q.get('screen') || 'battle';
const ELS = ['fire', 'water', 'earth', 'light', 'dark'];
const TIERS = [['3★', 'r3'], ['4★', 'r4'], ['5★', 'r5'], ['Awakened', 'r6'], ['Ascended', 'r7']];
const UNITS = {
  kaeda: { name: 'Kaeda Voss', el: 'fire', hp: 8420, hpMax: 9100, gauge: 300, segs: 3, skill: 1, head: [78, 42], eq: [1, .55, 1], st: ['atk'] },
  maren: { name: 'Maren Sol', el: 'water', hp: 7010, hpMax: 7300, gauge: 170, segs: 3, skill: .72, head: [67, 40], eq: [1, 1, .3], st: ['atk', 'def'] },
  bram: { name: 'Bram Aldergrave', el: 'earth', hp: 5230, hpMax: 12400, gauge: 215, segs: 3, skill: 1, head: [90, 48], eq: [.2, 1, 1], st: ['burn'] },
  oriel: { name: 'Oriel Dawnmere', el: 'light', hp: 6880, hpMax: 6900, gauge: 92, segs: 3, skill: .35, head: [64, 42], eq: [1, .8, 1], st: [] },
};
const EQ = ['sword', 'shield-chevron', 'flask'];
const MODES = [['Raid', 'crown-simple', '2 days left'], ['Arena', 'trophy', '5 tries'], ['Events', 'calendar-star', 'New']];
const SIDE = [['Missions', 'list-checks', 3], ['Mail', 'envelope-simple', 2], ['News', 'megaphone', 0], ['Friends', 'handshake', 0]];
const NAV = [['Home', 'house'], ['Units', 'users-three'], ['Summon', 'bell'], ['Bag', 'treasure-chest'], ['Shop', 'storefront']];

const ph = (n, w = 'fill', c = '') => `<svg class="i ${c}" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true">${(PH[n] || PH.star)[w]}</svg>`;
// five element shapes, told apart by outline alone: curl, wave arc, broken block, rays, smear
const rays = (n, r0, r1, w) => Array.from({ length: n }, (_, i) => { const a = i / n * 6.28319 - 1.5708, R = i % 2 ? r1 * .74 : r1, p = (r, d) => (32 + Math.cos(a + d) * r).toFixed(1) + ' ' + (32 + Math.sin(a + d) * r).toFixed(1); return `M${p(r0, -w)} L${p(R, 0)} L${p(r0, w)}Z`; }).join(' ');
const ELP = {
  fire: 'M35 2 C38 15 56 22 56 41 C56 54 45 62 32 62 C18 62 8 53 8 40 C8 29 15 24 19 15 C21 22 24 26 28 25 C34 22 35 12 35 2Z M33 55 C39 55 45 51 45 44 C45 36 36 34 34 27 C29 35 19 36 19 45 C19 49 22 52 26 51 C30 50 30 45 27 43 C33 41 38 46 33 55Z',
  water: 'M4 40 C4 19 21 5 41 8 C54 10 61 21 58 31 C54 23 45 21 39 25 C32 30 34 39 42 40 C49 41 57 38 61 33 C60 50 46 60 30 59 C14 58 4 52 4 40Z M14 40 C16 48 25 52 34 51 C26 48 21 42 21 34 C21 28 24 22 29 18 C20 21 13 30 14 40Z',
  earth: 'M7 21 L28 6 L33 24 L21 39 L4 36Z M36 5 L57 17 L60 38 L41 30Z M24 44 L37 33 L58 45 L47 60 L19 60 L8 44Z',
  light: 'M32 21 A11 11 0 1 0 32.01 21Z ' + rays(12, 15, 31, .19),
  dark: 'M2 45 C16 19 40 6 62 6 C47 15 37 26 31 39 C26 49 14 52 2 45Z M18 59 C34 53 49 36 61 22 C60 43 44 62 18 59Z M5 27 C11 16 22 10 32 8 C23 15 15 23 11 33Z',
};
const el = (n, c = '') => `<svg class="el el-${n} ${c}" viewBox="0 0 64 64" fill="currentColor" fill-rule="evenodd" aria-label="${n}"><path d="${ELP[n]}"/></svg>`;
const crystal = (c = '') => `<svg class="i cry ${c}" viewBox="0 0 64 64"><path d="M32 3 L52 22 L32 61 L12 22Z" fill="var(--cry1)"/><path d="M32 3 L40 22 L32 61 L24 22Z" fill="var(--cry2)"/><path d="M12 22 L52 22 L32 3Z" fill="var(--cry3)"/><path d="M24 22 L40 22 L32 3Z" fill="#fff" opacity=".75"/></svg>`;
const n = v => v.toLocaleString('en-US');

// ---- pictures of the stand-in figures, on one pixel grid. px = screen pixels for each picture pixel
const cache = {};
function fig(name, res, px, o = {}) { const c = Fig.render(name, { res, ...FIGSTYLE, ...o }); c.style.width = c.width * px / devicePixelRatio + 'px'; c.style.height = c.height * px / devicePixelRatio + 'px'; return c; }
function headURL(name, o = {}) {
  const k = name + JSON.stringify(o); if (cache[k]) return cache[k];
  const res = o.res || 1.15, c = Fig.render(name, { res, ...FIGSTYLE, ...o }), pad = Math.ceil(8 * res), [hx, hy] = UNITS[name].head, w = Math.round((o.w || 62) * res), h = Math.round((o.h || 74) * res), out = document.createElement('canvas');
  out.width = w; out.height = h; out.getContext('2d').drawImage(c, Math.round(pad + hx * res - w / 2), Math.round(pad + (hy - (o.up || 37)) * res), w, h, 0, 0, w, h); return cache[k] = out.toDataURL();
}
const head = (name, c = '', o) => `<img class="head ${c}" src="${headURL(name, o)}" alt="">`;
const put = (sel, node, cls) => { const p = document.querySelector(sel); if (cls) node.classList.add(...cls.split(' ')); p.append(node); return node; };

// ---- effects. Each element moves in its own way: fire curls, water arcs, earth breaks, light rays, dark smears
const FX = (() => {
  const rnd = s => Scene.rng(s), f = v => v.toFixed(1);
  // a stroke that swells and thins: pts along the middle, w(t) half width
  const taper = (pt, w, k = 1, N = 40) => { const L = [], R = []; for (let i = 0; i <= N; i++) { const t = i / N, [x, y] = pt(t), [a, b] = pt(Math.min(1, t + .01)), [c, d] = pt(Math.max(0, t - .01)); const l = Math.hypot(a - c, b - d) || 1, nx = -(b - d) / l, ny = (a - c) / l, q = w(t) * k; L.push([x + nx * q, y + ny * q]); R.push([x - nx * q, y - ny * q]); } return 'M' + [...L, ...R.reverse()].map(p => f(p[0]) + ' ' + f(p[1])).join('L') + 'Z'; };
  const shapes = {
    // a sweeping cut, with licks of flame that leave it and curl over at the tip
    fire(k) { const o = [], C = [112, 96], arc = t => { const a = 2.55 + t * 3.75; return [C[0] + Math.cos(a) * 82 * (1 - .10 * t), C[1] + Math.sin(a) * 60]; };
      o.push(taper(arc, t => 17 * Math.pow(Math.sin(Math.PI * Math.pow(t, .62)), .9), k));
      [[.16, .62], [.31, .85], [.46, 1.1], [.61, 1.0], [.75, .78], [.87, .5]].forEach(([p, s]) => { const [x, y] = arc(p), a0 = 2.55 + p * 3.75 + .25; let X = x, Y = y, A = a0; const pts = [[X, Y]];
        for (let i = 0; i < 40; i++) { A += (.012 + Math.pow(i / 40, 2.2) * .42); X += Math.cos(A) * 2.0 * s; Y += Math.sin(A) * 2.0 * s; pts.push([X, Y]); }
        o.push(taper(t => { const q = t * 40, i = Math.min(39, Math.floor(q)), u = q - i; return [pts[i][0] + (pts[i + 1][0] - pts[i][0]) * u, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * u]; }, t => 13 * s * Math.pow(1 - t, .75) * (.75 + .25 * Math.sin(Math.min(1, t * 3) * 1.57)), k * (.4 + .6 * k))); });
      if (k > .9) [[222, 50, 4], [44, 22, 3.5], [170, 6, 3], [232, 92, 3], [14, 60, 3]].forEach(([x, y, r]) => o.push(`M${x} ${y - r * 2}Q${x + r * 1.6} ${y} ${x} ${y + r}Q${x - r * 1.2} ${y} ${x} ${y - r * 2}Z`)); return o; },
    water(k) { const o = []; [[62, 0], [46, .35], [30, .7], [78, -.25]].forEach(([r, p], i) => { const pt = t => { const a = Math.PI * (1.12 + p * .25) + t * Math.PI * 1.12; return [118 + Math.cos(a) * r * 1.32, 112 + Math.sin(a) * r * 1.02]; }; o.push(taper(pt, t => (i == 3 ? 4.5 : 10) * Math.sin(Math.PI * Math.pow(t, .7)), k)); });
      [[212, 96, 6], [222, 76, 4], [200, 118, 4.5], [30, 118, 5], [20, 100, 3], [150, 22, 4]].forEach(([x, y, r]) => o.push(`M${x} ${y - r * 1.7 * k}C${x + r * k} ${y - r * .2} ${x + r * k} ${y + r * k} ${x} ${y + r * k}C${x - r * k} ${y + r * k} ${x - r * k} ${y - r * .2} ${x} ${y - r * 1.7 * k}Z`)); return o; },
    earth(k) { const o = []; [[120, 88, 40, 72, 0], [84, 104, 27, 50, -.34], [158, 102, 28, 54, .32], [54, 122, 19, 32, -.62], [188, 120, 19, 34, .60], [32, 136, 11, 18, -.9], [212, 136, 11, 18, .9]].forEach(([x, y, w, h, a], i) => { const P = [[-.5, .5], [-.62, -.12], [-.18, -.52], [.22, -.40], [.56, .02], [.46, .5]], K = .35 + .65 * k; o.push('M' + P.map(([u, v]) => { const X = u * w * K, Y = v * h * K; return f(x + X * Math.cos(a) - Y * Math.sin(a)) + ' ' + f(y + X * Math.sin(a) + Y * Math.cos(a)); }).join('L') + 'Z'); });
      if (k > .9) [[70, 58, 8], [172, 50, 9], [140, 34, 6], [98, 36, 5], [204, 88, 6], [38, 90, 6]].forEach(([x, y, r], i) => o.push(`M${x - r} ${y}L${x - r * .2} ${y - r}L${x + r} ${y - r * .3}L${x + r * .5} ${y + r}Z`)); return o; },
    light(k) { const o = [], c = [120, 92]; for (let i = 0; i < 16; i++) { const a = i / 16 * 6.28319 + .1, R = (i % 2 ? 54 : i % 4 ? 82 : 112) * (.55 + .45 * k), w = (i % 2 ? .10 : .15) * (.4 + .6 * k), p = (r, d) => f(c[0] + Math.cos(a + d) * r * 1.08) + ' ' + f(c[1] + Math.sin(a + d) * r * .82); o.push(`M${p(10, -.2)}L${p(R * .55, -w)}L${p(R, 0)}L${p(R * .55, w)}L${p(10, .2)}Z`); } o.push(`M${c[0] - 24 * k} ${c[1]}a${24 * k} ${24 * k} 0 1 0 ${48 * k} 0a${24 * k} ${24 * k} 0 1 0 ${-48 * k} 0Z`); return o; },
    dark(k) { const o = [], r = rnd(4); [[0, 1, 13], [-26, .82, 9], [24, .86, 10], [-46, .5, 5], [44, .55, 6], [12, .95, 4]].forEach(([d, s, w], i) => { const pt = t => [22 + (1 - s) * 90 + t * 196 * s, 140 - t * 104 * s + d * .75 + Math.sin(t * 3.14) * -20]; o.push(taper(pt, t => w * Math.pow(Math.sin(Math.PI * Math.pow(t, .55)), .9) * (1 + .22 * Math.sin(t * 38 + i * 2)), k, 70)); });
      [[208, 60, 5], [40, 84, 4], [190, 120, 5], [66, 146, 4]].forEach(([x, y, q]) => o.push(`M${x - q * 2} ${y + q}Q${x} ${y - q} ${x + q * 2} ${y - q * 1.2}Q${x + q * .5} ${y + q} ${x - q * 2} ${y + q}Z`)); return o; },
  };
  const COL = { fire: ['#d6262f', '#ff8a2a', '#fff1a8'], water: ['#1c5fc4', '#35b6e6', '#e4fbff'], earth: ['#6a4426', '#b58a3c', '#e6d98a'], light: ['#e79a1c', '#ffd85c', '#fffdf0'], dark: ['#38176a', '#8a3fd0', '#f3b8ff'] };
  let uid = 0;
  function svg(e, style, cls = '') {
    const c = COL[e], id = 'fx' + uid++, L = [1, .62, .26].map(k => shapes[e](k)); let body = '';
    if (style == 'glass') body = L.map((ps, i) => ps.map(d => `<path d="${d}" fill="${c[i]}" ${i < 2 ? 'stroke="#1e0d18" stroke-width="' + (i ? 1.6 : 3) + '" stroke-linejoin="round"' : ''}/>`).join('')).join('') + `<g filter="url(#${id})" opacity=".55" style="mix-blend-mode:screen">${L[1].map(d => `<path d="${d}" fill="${c[1]}"/>`).join('')}</g>`;
    if (style == 'paper') body = L.map((ps, i) => ps.map(d => `<path d="${d}" fill="${c[i]}" filter="url(#${id}s)"/>`).join('')).join('');
    if (style == 'air') body = `<g filter="url(#${id})" opacity=".95">${L[0].map(d => `<path d="${d}" fill="${c[1]}"/>`).join('')}</g>` + L[0].map(d => `<path d="${d}" fill="${c[0]}" fill-opacity=".50" stroke="${c[1]}" stroke-width="1.1"/>`).join('') + `<g filter="url(#${id}b)">${L[1].map(d => `<path d="${d}" fill="${c[1]}" fill-opacity=".9"/>`).join('')}</g>` + L[2].map(d => `<path d="${d}" fill="#fff"/>`).join('');
    return `<svg class="fx ${cls}" viewBox="0 0 240 176"><defs><filter id="${id}" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="9"/></filter><filter id="${id}b"><feGaussianBlur stdDeviation="1.4"/></filter><filter id="${id}s" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx=".8" dy="2" stdDeviation="1.3" flood-color="#14264a" flood-opacity=".5"/></filter></defs>${body}</svg>`;
  }
  return { svg, taper, COL };
})();

// the odds are the ones of the plan, section 9.1
const ODDS = [['Ascended', '1.6%'], ['5★', '5.4%'], ['4★', '93%']];
const standin = `<div class="standin">Stand-in figure. The real hero comes later.</div>`;
