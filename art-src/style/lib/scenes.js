// The three worlds, painted by code. Same place each time: islands in the sky, and a great bell that has gone silent.
const Scene = (() => {
  const rng = s => () => { s = (s + 0x6D2B79F5) | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
  const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
  const make = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; };
  const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v)), smooth = (a, b, v) => { v = clamp((v - a) / (b - a)); return v * v * (3 - 2 * v); };
  const N = 256, perm = (() => { const r = rng(7), a = new Float32Array(N * N); for (let i = 0; i < a.length; i++) a[i] = r(); return a; })();
  const noise = (x, y) => { const xi = Math.floor(x), yi = Math.floor(y), u = x - xi, v = y - yi, a = u * u * (3 - 2 * u), b = v * v * (3 - 2 * v), g = (i, j) => perm[((yi + j) & 255) * N + ((xi + i) & 255)];
    return (g(0, 0) * (1 - a) + g(1, 0) * a) * (1 - b) + (g(0, 1) * (1 - a) + g(1, 1) * a) * b; };
  const fbm = (x, y, o = 5) => { let s = 0, a = .5, n = 0; for (let i = 0; i < o; i++) { s += a * noise(x, y); n += a; a *= .5; x = x * 2.03 + 17; y = y * 2.03 + 9; } return s / n; };

  // a bell: x centre, y top of the crown, height
  function bell(x, y, h) {
    const w = h * .46, p = new Path2D(), X = v => x + v * w, Y = v => y + v * h;
    p.moveTo(X(-.13), Y(.08)); p.bezierCurveTo(X(-.62), Y(.10), X(-.60), Y(.34), X(-.64), Y(.55)); p.bezierCurveTo(X(-.68), Y(.74), X(-.86), Y(.82), X(-1), Y(.94));
    p.quadraticCurveTo(X(-1.01), Y(.985), X(-.92), Y(.985)); p.quadraticCurveTo(X(0), Y(1.06), X(.92), Y(.985)); p.quadraticCurveTo(X(1.01), Y(.985), X(1), Y(.94));
    p.bezierCurveTo(X(.86), Y(.82), X(.68), Y(.74), X(.64), Y(.55)); p.bezierCurveTo(X(.60), Y(.34), X(.62), Y(.10), X(.13), Y(.08)); p.closePath();
    const c = new Path2D(); c.ellipse(X(0), Y(.035), w * .2, h * .062, 0, 0, 6.2832); c.closePath(); c.moveTo(X(0) + w * .1, Y(.035)); c.ellipse(X(0), Y(.035), w * .1, h * .032, 0, 0, 6.2832, true);
    const band = (v, r, t) => { const b = new Path2D(); b.moveTo(X(-r), Y(v)); b.quadraticCurveTo(X(0), Y(v + .055), X(r), Y(v)); b.lineTo(X(r * 1.01), Y(v + t)); b.quadraticCurveTo(X(0), Y(v + t + .055), X(-r * 1.01), Y(v + t)); b.closePath(); return b; };
    const crack = new Path2D(); [[.30, 1.02], [.22, .9], [.34, .8], [.16, .7], [.27, .6], [.12, .48], [.13, .47], [.33, .6], [.23, .7], [.42, .8], [.31, .9], [.42, 1.01]].forEach(([a, b], i) => crack[i ? 'lineTo' : 'moveTo'](X(a), Y(b))); crack.closePath();
    return { body: p, crown: c, bands: [band(.205, .575, .018), band(.245, .585, .012), band(.6, .655, .02), band(.645, .67, .012), band(.865, .885, .022)], crack, X, Y, w };
  }
  // an island seen from the side: flat, bumpy top, ragged underside
  function island(x, y, w, h, seed, rough = 1) {
    const r = rng(seed), top = [], under = [], n = 14;
    for (let i = 0; i <= n; i++) { const t = i / n; top.push([x + (t - .5) * w, y - Math.sin(t * Math.PI) * h * .10 - r() * h * .05 * rough]); }
    for (let i = 1; i < n; i++) { const t = 1 - i / n, d = Math.pow(Math.sin(t * Math.PI), 1.4); under.push([x + (t - .5) * w * (1 - .12 * d) + (r() - .5) * w * .03, y + h * (.12 + d * (.62 + r() * .38)) * (i % 2 ? 1 : .72)]); }
    const pts = [...top, ...under], path = new Path2D(); pts.forEach((p, i) => path[i ? 'lineTo' : 'moveTo'](...p)); path.closePath();
    const lid = new Path2D(); top.forEach((p, i) => lid[i ? 'lineTo' : 'moveTo'](...p)); [...top].reverse().forEach(([a, b], i) => lid.lineTo(a, b + h * (.10 + (i % 2) * .07 + r() * .03))); lid.closePath();
    return { path, lid, top, under, x, y, w, h };
  }
  // small towers and trees for an island top, as one outline
  function houses(x, y, w, u, seed) {
    const r = rng(seed), p = new Path2D(); let a = x - w / 2;
    while (a < x + w / 2) { const bw = u * (.7 + r() * .9), bh = u * (1 + r() * 2.6), k = r();
      p.rect(a, y - bh, bw, bh + u * .6);
      if (k < .6) { p.moveTo(a - bw * .14, y - bh); p.lineTo(a + bw / 2, y - bh - u * (.7 + r())); p.lineTo(a + bw * 1.14, y - bh); p.closePath(); }
      else { p.moveTo(a + bw, y - bh); p.arc(a + bw / 2, y - bh, bw / 2, 0, Math.PI, true); p.closePath(); }
      a += bw * (1.02 + (r() < .3 ? 1.2 : 0)); }
    return p;
  }
  const layouts = {
    battle: { light: [.54, .30], bell: [.54, -.06, .60], isl: [[.13, .30, .24, .20, 3], [.88, .24, .22, .20, 8], [.34, .13, .09, .09, 5], [.75, .10, .07, .08, 12]], floor: .56 },
    home: { light: [.5, .30], bell: [.5, .085, .36], isl: [[.10, .23, .34, .10, 3], [.93, .31, .34, .11, 8], [.80, .155, .16, .045, 5], [.17, .43, .2, .06, 12]], floor: .60 },
    summon: { light: [.5, .36], bell: [.5, .12, .42], isl: [[.07, .20, .30, .09, 3], [.95, .25, .30, .10, 8], [.10, .50, .24, .07, 21], [.93, .55, .22, .06, 5]], floor: .66 },
  };

  // ---------------------------------------------------------------- A: stained glass and cast bronze
  function glass(W, H, kind, S = 2) {
    const L = layouts[kind], under = make(W, H), g = under.getContext('2d', { willReadFrequently: true });
    const cx = L.light[0] * W, cy = L.light[1] * H, far = Math.hypot(Math.max(cx, W - cx), Math.max(cy, H - cy));
    const sky = g.createRadialGradient(cx, cy, 0, cx, cy, far);
    [[0, '#fff3c4'], [.12, '#ffd26a'], [.26, '#f79a3c'], [.42, '#d9523a'], [.60, '#8f2a56'], [.80, '#47256b'], [1, '#1e1a4a']].forEach(s => sky.addColorStop(...s));
    g.fillStyle = sky; g.fillRect(0, 0, W, H);
    const region = make(W, H), rg = region.getContext('2d', { willReadFrequently: true });
    const paint = (path, colour, id) => { g.fillStyle = colour; g.fill(path); rg.fillStyle = `rgb(${id},0,0)`; rg.fill(path); };
    L.isl.forEach(([x, y, w, h, s], i) => { const I = island(x * W, y * H, w * W, h * H, s);
      const gr = g.createLinearGradient(0, I.y, 0, I.y + I.h); gr.addColorStop(0, '#4c5f8f'); gr.addColorStop(1, '#241a4d');
      paint(houses(I.x, I.y - I.h * .07, I.w * .62, I.h * .13, s + 40), '#2d2a63', 60 + i * 20); paint(I.path, gr, 50 + i * 20); paint(I.lid, i % 2 ? '#3f9c86' : '#5bb48c', 55 + i * 20); });
    const B = bell(L.bell[0] * W, L.bell[1] * H, L.bell[2] * H), mg = g.createLinearGradient(B.X(-1), 0, B.X(1), 0);
    [[0, '#3c1c1f'], [.2, '#9a5a2a'], [.36, '#ffd98a'], [.5, '#c47d35'], [.75, '#6b3324'], [1, '#2a1420']].forEach(s => mg.addColorStop(...s));
    paint(B.crown, '#a86a30', 240); paint(B.body, mg, 200); B.bands.forEach((b, i) => paint(b, i % 2 ? '#4fb6a0' : '#ffe3a0', 210 + i * 5)); paint(B.crack, '#2a0f2e', 235);
    const U = g.getImageData(0, 0, W, H).data, R = rg.getImageData(0, 0, W, H).data;
    // sky panes: rings around the light, like a rose window. Things: small ragged panes
    const r = rng(5), radii = [0]; let q = 13 * S; while (radii[radii.length - 1] < far) { radii.push(radii[radii.length - 1] + q); q *= 1.13; }
    const cell = 21 * S, gw = Math.ceil(W / cell) + 2, seeds = new Float32Array(gw * (Math.ceil(H / cell) + 2) * 2); for (let i = 0; i < seeds.length; i++) seeds[i] = r();
    const ids = new Int32Array(W * H), centre = new Map();
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const i = y * W + x, reg = R[i * 4]; let id;
      if (!reg) { const dx = x - cx, dy = y - cy, d = Math.hypot(dx, dy) + (noise(x / 60 / S, y / 60 / S) - .5) * 9 * S; let k = 0; while (radii[k + 1] < d) k++;
        const n = Math.max(8, Math.round(10 * Math.pow(2, Math.floor(Math.log2(1 + k / 2.2))))), a = (Math.atan2(dy, dx) / 6.28318 + .5) * n + (k % 2 ? .5 : 0);
        id = k * 1000 + (Math.floor(a) % n); }
      else { let best = 1e9, gx = Math.floor(x / cell), gy = Math.floor(y / cell), bi = 0;
        for (let j = -1; j < 2; j++) for (let e = -1; e < 2; e++) { const sx = gx + e, sy = gy + j; if (sx < 0 || sy < 0 || sx >= gw) continue; const s = (sy * gw + sx) * 2; const D = (x - (sx + seeds[s]) * cell) ** 2 + (y - (sy + seeds[s + 1]) * cell) ** 2; if (D < best) { best = D; bi = sy * gw + sx; } }
        id = 1000000 * reg + bi; }
      ids[i] = id; const c = centre.get(id) || [0, 0, 0, 0]; c[0] += U[i * 4]; c[1] += U[i * 4 + 1]; c[2] += U[i * 4 + 2]; c[3]++; centre.set(id, c);
    }
    for (const c of centre.values()) { const j = .80 + r() * .42, t = (r() - .5) * 26; for (let k = 0; k < 3; k++) c[k] = c[k] / c[3] * j + (k == 0 ? t : k == 2 ? -t : 0); }
    const lead = new Uint8Array(W * H);
    for (let y = 0; y < H - 1; y++) for (let x = 0; x < W - 1; x++) { const i = y * W + x; if (ids[i] !== ids[i + 1] || ids[i] !== ids[i + W]) lead[i] = Math.abs(R[i * 4] - R[i * 4 + 4]) + Math.abs(R[i * 4] - R[(i + W) * 4]) > 0 ? 2 : 1; }
    const im = g.createImageData(W, H), O = im.data;
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const i = y * W + x, c = centre.get(ids[i]), n = fbm(x / 26 / S, y / 11 / S, 3), k = .80 + n * .42;
      for (let e = 0; e < 3; e++) O[i * 4 + e] = clamp((c[e] * .82 + U[i * 4 + e] * .18) * k, 0, 255); O[i * 4 + 3] = 255; }
    g.putImageData(im, 0, 0);
    const bloom = make(W, H), bg = bloom.getContext('2d'); bg.filter = `blur(${11 * S}px)`; bg.drawImage(under, 0, 0);
    const lines = make(W, H), lg = lines.getContext('2d'), li = lg.createImageData(W, H);
    for (let y = 2; y < H - 2; y++) for (let x = 2; x < W - 2; x++) { const v = lead[y * W + x]; if (!v) continue; const rad = v == 2 ? 1.6 * S / 2 + .6 : .55 * S; const e = Math.ceil(rad);
      for (let b = -e; b <= e; b++) for (let a = -e; a <= e; a++) if (a * a + b * b <= rad * rad) { const z = ((y + b) * W + x + a) * 4; if (z >= 0 && z < li.data.length) li.data.set([30, 13, 24, 255], z); } }
    lg.putImageData(li, 0, 0);
    g.save(); g.globalAlpha = kind == 'battle' ? .30 : .42; g.drawImage(lines, 0, 0); g.restore();   // faint: the figures carry the dark lines
    g.globalCompositeOperation = 'screen'; g.globalAlpha = .50; g.drawImage(bloom, 0, 0); g.globalAlpha = 1;
    // dusk: behind the fight the glass is darker and cooler, so that heroes and numbers stand out
    { const d = g.createRadialGradient(cx, cy, 0, cx, cy, far * .8), k = kind == 'battle' ? ['#b9a7b8', '#7d7fae', '#4b548f'] : ['#efdfd2', '#b9a3b4', '#8480ac']; [0, .4, 1].forEach((t, i) => d.addColorStop(t, k[i])); g.globalCompositeOperation = 'multiply'; g.fillStyle = d; g.fillRect(0, 0, W, H); g.globalCompositeOperation = 'source-over'; }
    // the room the window lights: dark bronze floor with the window's colours lying on it
    const fy = L.floor * H, room = make(W, H), f = room.getContext('2d');
    const fg = f.createLinearGradient(0, fy, 0, H); fg.addColorStop(0, '#5a2f33'); fg.addColorStop(.4, '#37202f'); fg.addColorStop(1, '#170d1c'); f.fillStyle = fg; f.fillRect(0, fy, W, H - fy);
    f.save(); f.beginPath(); f.rect(0, fy, W, H - fy); f.clip(); f.globalCompositeOperation = 'screen'; f.globalAlpha = kind == 'battle' ? .34 : .5; f.filter = `blur(${7 * S}px) saturate(1.1)`; f.translate(0, fy); f.scale(1, -1.05); f.drawImage(under, 0, -fy); f.restore();
    f.strokeStyle = 'rgba(20,8,18,.62)'; f.lineWidth = 1.3 * S;
    const ray = (a, dx) => { f.beginPath(); f.moveTo(cx + a * W * .06 + dx, fy); f.lineTo(cx + a * W * .30 + dx, H); f.stroke(); };
    for (let a = -14; a <= 14; a++) ray(a, 0);
    for (let k = 1, y = fy; k < 12; k++) { y += (H - fy) * .024 * k; f.beginPath(); f.moveTo(0, y); f.lineTo(W, y); f.stroke(); }
    f.strokeStyle = 'rgba(255,208,130,.20)'; f.lineWidth = .7 * S; f.save(); f.translate(0, 1.2 * S); for (let k = 1, y = fy; k < 12; k++) { y += (H - fy) * .024 * k; f.beginPath(); f.moveTo(0, y); f.lineTo(W, y); f.stroke(); } f.restore();
    // sill
    const sill = f.createLinearGradient(0, fy - 5 * S, 0, fy + 6 * S); [[0, '#ffe2a0'], [.2, '#b87434'], [.7, '#5a2f22'], [1, '#1c0d16']].forEach(s => sill.addColorStop(...s)); f.fillStyle = sill; f.fillRect(0, fy - 5 * S, W, 11 * S);
    f.fillStyle = '#2a1420'; for (let x = 6 * S; x < W; x += 13 * S) { f.beginPath(); f.arc(x, fy + .8 * S, 1.7 * S, 0, 7); f.fill(); }
    g.drawImage(room, 0, 0);
    const vg = g.createRadialGradient(cx, H * .5, Math.min(W, H) * .42, cx, H * .5, Math.max(W, H) * .72); vg.addColorStop(0, 'rgba(18,8,24,0)'); vg.addColorStop(1, 'rgba(18,8,24,.72)'); g.fillStyle = vg; g.fillRect(0, 0, W, H);
    return under;
  }

  // ---------------------------------------------------------------- B: cut paper in daylight
  function grain(g, W, H, amount = 13) {
    const im = g.getImageData(0, 0, W, H), d = im.data, r = rng(3);
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const i = (y * W + x) * 4, n = (r() - .5) * amount + (noise(x / 2.2, y / 9) - .5) * amount * .9; d[i] += n; d[i + 1] += n; d[i + 2] += n * .9; } g.putImageData(im, 0, 0);
  }
  function paper(W, H, kind, S = 2) {
    const L = layouts[kind], cv = make(W, H), g = cv.getContext('2d', { willReadFrequently: true }), cx = L.light[0] * W, cy = L.light[1] * H, r = rng(11), port = H > W;
    g.fillStyle = '#58c1c9'; g.fillRect(0, 0, W, H);
    const cut = (path, colour, lift = 3) => { g.save(); g.shadowColor = 'rgba(20,38,74,.42)'; g.shadowBlur = lift * 1.7 * S; g.shadowOffsetY = lift * .8 * S; g.shadowOffsetX = lift * .35 * S; g.fillStyle = colour; g.fill(path); g.restore();
      g.save(); g.clip(path); g.strokeStyle = 'rgba(255,255,255,.38)'; g.lineWidth = 1.6 * S; g.translate(.5 * S, .8 * S); g.stroke(path); g.restore(); };
    const R = Math.hypot(W, H), rays = new Path2D(); for (let i = 0; i < 18; i++) { const a = i / 18 * 6.283 + .08, b = a + .16; rays.moveTo(cx, cy); rays.lineTo(cx + Math.cos(a) * R, cy + Math.sin(a) * R); rays.lineTo(cx + Math.cos(b) * R, cy + Math.sin(b) * R); rays.closePath(); }
    cut(rays, '#73d0d2', 1.5);
    const disc = (rad, c, k = 34) => { const p = new Path2D(); for (let i = 0; i <= k; i++) { const a = i / k * 6.283, q = rad * (1 + (r() - .5) * .025); p[i ? 'lineTo' : 'moveTo'](cx + Math.cos(a) * q, cy + Math.sin(a) * q); } cut(p, c, 3); };
    const u = Math.min(W, H); disc(u * .56, '#a7e3d6'); disc(u * .46, '#ffe9b0'); disc(u * .37, '#ffd45e');
    const cloud = (x, y, w, c, seed) => { const q = rng(seed), p = new Path2D(), n = Math.max(4, Math.round(w / (30 * S))); p.moveTo(x - w / 2, y); let a = x - w / 2; for (let i = 0; i < n; i++) { const bw = w / n, k = .55 + Math.sin((i + .5) / n * Math.PI) * .9 + q() * .3; p.ellipse(a + bw / 2, y, bw * .62, bw * k, 0, Math.PI, 0); a += bw; } p.lineTo(x + w / 2, y); p.quadraticCurveTo(x, y + w * .06, x - w / 2, y); p.closePath(); cut(p, c, 4); };
    cloud(W * .16, H * (port ? .16 : .2), W * .42, '#d8f3ea', 2); cloud(W * .9, H * (port ? .19 : .16), W * .4, '#d8f3ea', 4);
    // bell
    const B = bell(L.bell[0] * W, L.bell[1] * H, L.bell[2] * H); cut(B.crown, '#c4502f', 3); cut(B.body, '#ef7d3b', 7);
    g.save(); g.clip(B.body); const side = new Path2D(); side.moveTo(B.X(.12), B.Y(0)); side.bezierCurveTo(B.X(.5), B.Y(.3), B.X(.2), B.Y(.6), B.X(.5), B.Y(1.1)); side.lineTo(B.X(1.4), B.Y(1.1)); side.lineTo(B.X(1.4), B.Y(0)); side.closePath(); cut(side, '#d85f33', 2);
    const zig = new Path2D(), zy = .71; zig.moveTo(B.X(-1), B.Y(zy)); for (let i = 0; i <= 16; i++) zig.lineTo(B.X(-1 + i / 8), B.Y(zy + (i % 2 ? .075 : 0) + .03 * (1 - ((i - 8) / 8) ** 2))); for (let i = 16; i >= 0; i--) zig.lineTo(B.X(-1 + i / 8), B.Y(zy + .05 + (i % 2 ? .075 : 0) + .03 * (1 - ((i - 8) / 8) ** 2))); zig.closePath(); cut(zig, '#fff1cf', 1.5);
    for (let i = 0; i < 7; i++) { const p = new Path2D(), x = B.X(-.5 + i / 6), y = B.Y(.40 + .035 * (1 - ((i - 3) / 3) ** 2)), k = B.w * .075; p.moveTo(x, y - k * 1.5); p.lineTo(x + k, y); p.lineTo(x, y + k * 1.5); p.lineTo(x - k, y); p.closePath(); cut(p, i % 2 ? '#ffd45e' : '#fff1cf', 1.5); }
    B.bands.forEach((b, i) => cut(b, ['#fff1cf', '#ffd45e', '#23456f', '#ffd45e', '#fff1cf'][i], 1.5)); cut(B.crack, '#23305c', 1); g.restore();
    // islands: grass lid on striped earth
    const land = ([x, y, w, h, s], k = 1) => { const I = island(x * W, y * H, w * W, h * H, s, .5);
      const hs = houses(I.x, I.y - I.h * .06, I.w * .5, I.h * .15, s + 40); cut(hs, '#fff1cf', 2); cut(houses(I.x + I.w * .22, I.y - I.h * .04, I.w * .18, I.h * .12, s + 9), '#ee5d4a', 2);
      cut(I.path, '#e8804f', 6); g.save(); g.clip(I.path); [['#c95a45', .30], ['#93406b', .55], ['#4f3673', .80]].forEach(([c, t], j) => { const p = new Path2D(), yy = I.y + I.h * t, q = rng(s + j); p.moveTo(I.x - I.w, yy); for (let i = 0; i <= 16; i++) p.lineTo(I.x - I.w * .6 + i / 16 * I.w * 1.2, yy + (q() - .5) * I.h * .13); p.lineTo(I.x + I.w, I.y + I.h * 2); p.lineTo(I.x - I.w, I.y + I.h * 2); p.closePath(); cut(p, c, 2); }); g.restore();
      cut(I.lid, '#3fa66b', 3); };
    L.isl.slice(kind == 'home' ? 2 : 0).reverse().forEach(a => land(a)); // on Home the near islands are buttons
    const birds = (x, y, s) => { const p = new Path2D(); p.moveTo(x - s, y - s * .5); p.quadraticCurveTo(x - s * .3, y - s * .5, x, y); p.quadraticCurveTo(x + s * .3, y - s * .5, x + s, y - s * .5); p.quadraticCurveTo(x + s * .3, y - s * .1, x, y + s * .35); p.quadraticCurveTo(x - s * .3, y - s * .1, x - s, y - s * .5); cut(p, '#fff8e8', 2); };
    [[.27, .33], [.31, .29], [.70, .36]].forEach(([a, b]) => birds(a * W, b * H * (port ? .9 : 1), 7 * S));
    // near ground, three sheets
    const fy = L.floor * H; cloud(W * .22, fy + 10 * S, W * .75, '#fff8e8', 8); cloud(W * .84, fy + 10 * S, W * .6, '#fff8e8', 9);
    [['#2f8f68', 0, 1], ['#4cb573', .13, 2], ['#83cf72', .32, 3], ['#c6e57f', .62, 4]].forEach(([c, t, s]) => { const p = new Path2D(), q = rng(s * 5), y = fy + (H - fy) * t; p.moveTo(-9, y); const n = Math.round(W / (9 * S)); for (let i = 0; i <= n; i++) { const x = i / n * W, b = Math.sin(i / n * 5 + s * 2) * 5 * S; p.lineTo(x, y + b); if (s < 4) p.lineTo(x + W / n * .45, y + b - (2 + q() * 5) * S); } p.lineTo(W + 9, H + 9); p.lineTo(-9, H + 9); p.closePath(); cut(p, c, 4); });
    const f = rng(31); for (let i = 0; i < (port ? 16 : 26); i++) { const x = f() * W, y = fy + (H - fy) * (.2 + f() * .7), s = (2 + f() * 2) * S, c = ['#fff8e8', '#ffd45e', '#ee5d4a'][i % 3], p = new Path2D(); for (let k = 0; k < 5; k++) { const a = k / 5 * 6.283; p.moveTo(x, y); p.arc(x + Math.cos(a) * s, y + Math.sin(a) * s * .7, s * .72, 0, 7); } cut(p, c, 1); }
    grain(g, W, H); return cv;
  }

  // ---------------------------------------------------------------- C: thin air, porcelain and visible sound
  function air(W, H, kind, S = 2) {
    const L = layouts[kind], cv = make(W, H), g = cv.getContext('2d', { willReadFrequently: true }), cx = L.light[0] * W, port = H > W, hz = L.floor * H, im = g.createImageData(W, H), D = im.data;
    const stops = [[0, '#0d2b4a'], [.25, '#24528a'], [.5, '#6f8fd0'], [.72, '#c3b3e4'], [.88, '#ffd2bd'], [1, '#fff0d6']].map(([t, c]) => [t, hex(c)]);
    const at = t => { t = clamp(t); let i = 0; while (i < stops.length - 2 && stops[i + 1][0] < t) i++; const [a, A] = stops[i], [b, B] = stops[i + 1], k = (t - a) / (b - a); return A.map((v, j) => v + (B[j] - v) * k); };
    const sc = 1 / ((port ? 190 : 210) * S), sun = [cx + W * (port ? .30 : .18), hz * .82];
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const i = (y * W + x) * 4, t = y / hz, c = at(t), wx = fbm(x * sc * .8 + 4, y * sc * 1.2, 3), n = fbm(x * sc + wx * 1.3, y * sc * 2.3 + wx, 5), low = smooth(.25, 1.0, t);
      const dens = smooth(.60 - low * .24, .80 - low * .16, n), n2 = fbm((x - 16 * S) * sc + wx * 1.3, (y - 14 * S) * sc * 2.3 + wx, 4), lit = clamp(.55 + (n - n2) * 2.6);
      const shade = [118 + low * 70, 132 + low * 28, 190 + low * 14], light = [255, 236 + low * 6, 226 - low * 8], glow = Math.exp(-(((x - sun[0]) / (W * .42)) ** 2 + ((y - sun[1]) / (hz * .5)) ** 2)) * .55;
      for (let k = 0; k < 3; k++) { let v = c[k] + ((shade[k] * (1 - lit) + light[k] * lit) - c[k]) * dens * .92; v += (([255, 226, 190])[k] - v) * glow; D[i + k] = v; } D[i + 3] = 255;
    }
    g.putImageData(im, 0, 0);
    const st = rng(9); for (let i = 0; i < 70; i++) { const y = st() * hz * .4; g.fillStyle = `rgba(255,255,255,${(.8 - y / hz) * st()})`; g.beginPath(); g.arc(st() * W, y, (.4 + st() * .8) * S, 0, 7); g.fill(); }
    // far islands fade into the air
    const land = ([x, y, w, h, s], j) => { const I = island(x * W, y * H, w * W, h * H, s, 1), fog = j > 1 ? .62 : .22, gr = g.createLinearGradient(0, I.y - I.h * .4, 0, I.y + I.h);
      const m = (a, b) => 'rgb(' + hex(a).map((v, k) => Math.round(v + (hex(b)[k] - v) * fog)).join() + ')'; gr.addColorStop(0, m('#3d5f94', '#9db4e0')); gr.addColorStop(.35, m('#2b4478', '#a9b4e2')); gr.addColorStop(1, m('#5c74b4', '#cfc0e8'));
      g.fillStyle = m('#34558c', '#a3b7e2'); g.fill(houses(I.x, I.y - I.h * .06, I.w * .6, I.h * .13, s + 40)); g.fillStyle = gr; g.fill(I.path);
      g.save(); g.clip(I.path); for (let k = 0; k < 16; k++) { const a = I.under[k % I.under.length]; g.fillStyle = k % 2 ? 'rgba(255,222,210,.13)' : 'rgba(10,26,66,.16)'; g.beginPath(); g.moveTo(a[0], a[1] + 9); g.lineTo(a[0] + I.w * .05, I.y); g.lineTo(a[0] - I.w * .02, I.y); g.fill(); } g.restore();
      g.fillStyle = m('#5fc7b4', '#c4e2ea'); g.fill(I.lid); g.strokeStyle = 'rgba(255,244,222,.9)'; g.lineWidth = .9 * S; g.beginPath(); I.top.forEach((p, i) => g[i ? 'lineTo' : 'moveTo'](...p)); g.stroke();
      const fl = g.createLinearGradient(0, I.y, 0, I.y + I.h * 1.5); };
    L.isl.slice().reverse().forEach((a, i) => land(a, L.isl.length - 1 - i));
    // sound you can see
    const B = bell(L.bell[0] * W, L.bell[1] * H, L.bell[2] * H), mouth = [B.X(0), B.Y(.97)];
    const rings = (front) => { g.save(); g.globalCompositeOperation = 'screen'; for (let i = 1; i < 15; i++) { const rx = B.w * (1.0 + i * .30 + i * i * .012), ry = rx * .20, a = .85 * Math.pow(1 - i / 15, 1.1); g.beginPath(); g.ellipse(mouth[0], mouth[1] + i * 1.5 * S, rx, ry, 0, front ? 0 : Math.PI, front ? Math.PI : 6.2832);
      g.strokeStyle = `rgba(${i % 3 == 0 ? '255,196,170' : i % 3 == 1 ? '190,240,255' : '222,206,255'},${a})`; g.lineWidth = (i % 3 ? .8 : 2.2) * S; g.shadowColor = '#bfeaff'; g.shadowBlur = 9 * S; g.stroke(); } g.restore(); };
    rings(false);
    const hg = g.createRadialGradient(B.X(0), B.Y(.55), 0, B.X(0), B.Y(.55), B.w * 2.4); hg.addColorStop(0, 'rgba(232,246,255,.62)'); hg.addColorStop(1, 'rgba(232,246,255,0)'); g.fillStyle = hg; g.fillRect(0, 0, W, H);
    const mg = g.createLinearGradient(B.X(-1), 0, B.X(1), 0); [[0, '#7f8fc4'], [.12, '#c7cdec'], [.30, '#ffffff'], [.44, '#f6f2ff'], [.60, '#c9c6ea'], [.76, '#8fa0d6'], [.90, '#ffd9cb'], [1, '#b9a5d8']].forEach(s => mg.addColorStop(...s));
    const inner = new Path2D(); inner.ellipse(B.X(0), B.Y(.985), B.w * .93, B.h || B.w * .10, 0, 0, 7);
    g.fillStyle = mg; g.fill(B.crown); g.fill(B.body); g.save(); g.clip(B.body);
    const bl = g.createLinearGradient(0, B.Y(0), 0, B.Y(1)); bl.addColorStop(0, 'rgba(255,255,255,.4)'); bl.addColorStop(.5, 'rgba(120,140,215,.05)'); bl.addColorStop(1, 'rgba(74,86,160,.45)'); g.fillStyle = bl; g.fillRect(B.X(-1.1), B.Y(0), B.w * 2.2, B.Y(1.1) - B.Y(0));
    for (let i = 0; i < 9; i++) { g.strokeStyle = `rgba(86,104,176,${.12 + (i % 3 == 0 ? .22 : 0)})`; g.lineWidth = .7 * S; const v = .30 + i * .032; g.beginPath(); g.moveTo(B.X(-.7), B.Y(v)); g.quadraticCurveTo(B.X(0), B.Y(v + .06), B.X(.7), B.Y(v)); g.stroke(); }
    const gold = g.createLinearGradient(B.X(-1), 0, B.X(1), 0); [[0, '#9a6a4a'], [.3, '#fff0cc'], [.55, '#e0a878'], [.8, '#a06a6c'], [1, '#ffd9b8']].forEach(s => gold.addColorStop(...s)); g.fillStyle = gold; B.bands.forEach(b => g.fill(b));
    g.fillStyle = '#27366f'; g.fill(B.crack); g.strokeStyle = 'rgba(180,240,255,.95)'; g.lineWidth = .9 * S; g.shadowColor = '#9fe8ff'; g.shadowBlur = 8 * S; g.stroke(B.crack); g.restore();
    rings(true);
    // floor: one polished plate with turned grooves
    const fy = hz, fc = [cx, fy + (H - fy) * (port ? .34 : .40)], fg = g.createLinearGradient(0, fy, 0, H); [[0, '#f4e4ea'], [.10, '#c2c6e6'], [.45, '#7288bd'], [1, '#1f3b66']].forEach(s => fg.addColorStop(...s)); 
    g.save(); const plate = new Path2D(); plate.ellipse(cx, H * (port ? 1.02 : 1.3), W * (port ? 1.15 : .86), H * (port ? 1.02 : 1.3) - fy, 0, 0, 7); g.shadowColor = 'rgba(20,40,90,.6)'; g.shadowBlur = 20 * S; g.fillStyle = fg; g.fill(plate); g.shadowBlur = 0; g.clip(plate);
    g.globalAlpha = .30; g.filter = `blur(${4 * S}px)`; g.save(); g.translate(0, fy * 2); g.scale(1, -1); g.drawImage(cv, 0, 0); g.restore(); g.filter = 'none'; g.globalAlpha = 1;
    for (let i = 1; i < 26; i++) { const rx = i * W * (port ? .075 : .04); g.beginPath(); g.ellipse(fc[0], fc[1], rx, rx * .24, 0, 0, 7); g.strokeStyle = i % 5 ? 'rgba(255,255,255,.20)' : 'rgba(255,255,255,.62)'; g.lineWidth = (i % 5 ? .6 : 1.3) * S; g.stroke(); }
    g.strokeStyle = 'rgba(255,255,255,.95)'; g.lineWidth = 2.4 * S; g.stroke(plate); g.restore();
    return cv;
  }
  return { glass, paper, air, bell, island, rng, make };
})();
