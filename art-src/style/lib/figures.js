// Stand-in figures, drawn by code: simple shapes puffed up into a clay-like body, lit from the upper left in three
// steps, dark coloured outline, on a real pixel grid. They show size, outline and light. They are NOT the characters.
const Fig = (() => {
  const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
  const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
  const ramp = (h, cool = [38, 20, 74], warm = [255, 240, 196]) => {
    const c = hex(h);
    return [mix(mix(c, [0, 0, 0], .45), cool, .42), mix(mix(c, [0, 0, 0], .22), cool, .24), c, mix(c, warm, .32), mix(c, warm, .66)];
  };
  const E = (x, y, rx, ry = rx, r = 0) => {           // ellipse as a path
    const p = new Path2D(); p.ellipse(x, y, rx, ry, r * Math.PI / 180, 0, 7); return p;
  };
  const P = s => new Path2D(s);
  // part: [path, colour, puff, options]. puff = how round the shape swells, in units
  const defs = {
    // Fire attacker: long split coat, ribbon of hair, a great blade broken out of a bell's rim
    kaeda: { w: 150, h: 134, eyes: [[79, 45], [91, 45]], eye: '#5a1420', parts: [
      [P('M52 90 L16 40 L1 36 Q6 10 34 0 L39 14 L68 80 Z'), '#cf9544', 7],
      [P('M52 90 L16 40 L1 36 Q3 26 8 19 L22 32 L57 87 Z'), '#fff0c4', 3],
      [P('M20 27 L30 18 L56 70 L52 74 Z'), '#8a5a33', 2],
      [P('M46 88 L68 74 L71 79 L49 94 Z'), '#ffd36b', 3],
      [P('M56 84 L64 80 L72 98 L66 101 Z'), '#4a2b35', 3],
      [P('M66 36 Q40 26 24 40 Q14 50 4 46 Q14 62 30 58 Q22 70 12 72 Q32 80 46 66 Q58 60 68 52 Z'), '#c92f2b', 8],
      [P('M58 78 Q40 96 28 122 L44 116 L52 124 L70 100 L72 82 Z'), '#8c1f2d', 7],
      [P('M62 98 L58 122 L54 129 L74 129 L74 100 Z'), '#3a2a3d', 6],
      [P('M78 98 L84 121 L83 129 L104 129 Q104 122 95 120 L92 96 Z'), '#4b3550', 6],
      [P('M59 70 Q74 62 92 70 L96 100 Q78 108 60 101 Z'), '#b32a30', 9],
      [P('M74 70 L80 70 L86 103 L76 105 Z'), '#f2d9a0', 2],
      [P('M59 90 L95 88 L96 95 L60 97 Z'), '#4a2b35', 3],
      [E(78, 92, 4), '#ffd36b', 3],
      [E(78, 46, 21, 20), '#f3b98f', 15, { soft: 1 }],
      [P('M56 50 Q50 22 76 18 Q102 16 102 40 L98 47 Q94 34 86 34 Q88 40 84 45 Q76 36 72 34 Q70 48 64 54 L60 64 Z'), '#e2402f', 9],
      [P('M74 19 Q72 4 90 2 Q84 10 92 18 Z'), '#ff7a3c', 5],
      [P('M56 66 Q76 76 98 64 L100 72 Q78 84 56 76 Z'), '#ffb545', 6],
      [P('M60 70 Q52 74 50 84 L56 94 L68 88 L70 76 Z'), '#c92f2b', 7],
      [E(57, 90, 7), '#7a4a3b', 6],
      [P('M90 72 Q102 74 106 86 L100 92 L88 84 Z'), '#c92f2b', 6],
      [E(105, 89, 6.5), '#7a4a3b', 5],
    ] },
    // Water supporter: floats, robe ends in a wave, tuning-fork staff
    maren: { w: 126, h: 140, eyes: [[68, 43], [80, 43]], eye: '#123a63', parts: [
      [P('M98 14 L102 14 L101 128 L97 128 Z'), '#c9b27a', 3],
      [P('M86 2 L92 2 L92 26 Q92 34 99.5 34 Q107 34 107 26 L107 2 L113 2 L113 28 Q112 42 99.5 42 Q87 42 86 28 Z'), '#ffe6a6', 4],
      [P('M48 40 Q24 52 26 84 Q22 96 10 98 Q24 110 38 98 Q48 84 52 62 Z'), '#2b6fc2', 8],
      [P('M50 84 Q36 112 16 118 Q30 126 46 122 Q40 132 28 136 Q62 140 80 122 Q92 108 86 84 Z'), '#1f7fb8', 10],
      [P('M62 86 Q58 108 44 118 Q66 120 74 104 Q80 94 76 84 Z'), '#8fe3ee', 5],
      [P('M50 68 Q66 60 84 68 L88 92 Q68 100 48 92 Z'), '#2a59a8', 9],
      [P('M62 66 L74 66 L70 92 L64 92 Z'), '#dff8ff', 3],
      [E(67, 44, 21, 20), '#a9d8e2', 15, { soft: 1 }],
      [P('M44 52 Q38 20 66 16 Q92 16 92 40 L89 45 Q84 32 70 32 Q58 34 56 48 L50 72 Q44 66 44 52 Z'), '#58b7e6', 9],
      [P('M56 20 Q48 4 32 6 Q42 12 46 26 Z'), '#8fe3ee', 5],
      [P('M74 17 Q78 2 94 4 Q86 10 86 22 Z'), '#8fe3ee', 5],
      [E(68, 71, 5), '#ffe6a6', 4],
      [P('M80 70 Q94 70 101 78 L98 88 Q86 88 78 82 Z'), '#2b6fc2', 6],
      [E(99.5, 82, 6), '#a9d8e2', 5],
      [P('M52 70 Q40 76 40 90 L52 96 L60 82 Z'), '#2b6fc2', 6],
      [E(47, 94, 5.5), '#a9d8e2', 5],
    ] },
    // Earth breaker: broad, horned, swings a bell on a pole
    bram: { w: 168, h: 144, eyes: [[92, 50], [105, 50]], eye: '#2c1c10', parts: [
      [P('M26 26 L33 20 L84 92 L77 97 Z'), '#7a4d2c', 4],
      [P('M2 42 Q-2 34 6 28 L12 16 Q22 -2 42 10 L54 18 Q62 22 60 32 L26 60 Q12 58 2 42 Z'), '#8b9a5a', 12],
      [P('M4 42 L56 20 L61 32 L26 60 Q10 58 4 42 Z'), '#d7b65a', 5],
      [P('M60 100 L50 128 L46 138 L74 138 L80 108 Z'), '#4f3a2c', 8],
      [P('M96 106 L104 128 L102 138 L132 138 Q132 128 122 126 L116 100 Z'), '#5d4433', 8],
      [P('M56 74 Q86 56 122 74 L126 112 Q90 124 54 112 Z'), '#7b8a43', 13],
      [P('M72 76 L108 76 L104 114 L76 114 Z'), '#c49a5e', 7],
      [P('M54 100 L126 100 L126 109 L54 109 Z'), '#4f3a2c', 4],
      [E(90, 104, 6), '#ffd36b', 5],
      [P('M62 40 Q44 38 40 18 Q50 30 68 28 Z'), '#efe0bd', 6],
      [P('M114 38 Q132 34 134 14 Q124 26 108 26 Z'), '#efe0bd', 6],
      [E(90, 54, 24, 22), '#b57f4e', 16, { soft: 1 }],
      [P('M66 62 Q58 30 90 26 Q120 28 116 58 Q112 42 100 42 L94 48 L88 41 L82 48 L76 43 Q70 50 66 62 Z'), '#6b4426', 9],
      [P('M74 64 Q92 74 112 63 Q112 86 94 90 Q74 86 74 64 Z'), '#8a5a33', 8],
      [E(96, 65, 5, 3.5), '#3a2418', 3],
      [P('M60 74 Q42 78 46 98 L64 104 L76 90 Z'), '#b57f4e', 9],
      [E(68, 101, 9), '#5d4433', 7],
      [P('M52 72 Q60 62 74 70 L70 86 L50 88 Z'), '#aab26a', 7],
      [P('M116 74 Q134 82 132 100 L120 104 L108 88 Z'), '#b57f4e', 9],
      [E(127, 105, 9), '#5d4433', 7],
      [P('M106 72 Q122 64 130 78 L126 90 L108 86 Z'), '#aab26a', 7],
    ] },
    // Light healer: veil, wide sleeves, a ring of small bells behind the shoulders
    oriel: { w: 130, h: 138, eyes: [[65, 45], [77, 45]], eye: '#6b4a12', parts: [
      [E(62, 50, 44, 44), '#f4cf6a', 4, { hole: E(62, 50, 38, 38) }],
      [E(20, 34, 7, 8), '#ffe9a8', 6], [E(34, 13, 7, 8), '#ffe9a8', 6], [E(62, 5.5, 7, 6), '#ffe9a8', 6],
      [E(90, 13, 7, 8), '#ffe9a8', 6], [E(104, 34, 7, 8), '#ffe9a8', 6],
      [P('M44 80 Q34 110 26 130 Q44 137 62 134 Q84 137 100 130 Q90 108 82 80 Z'), '#f1ead9', 12],
      [P('M56 82 L70 82 L76 134 L52 134 Z'), '#e2a93c', 5],
      [P('M44 68 Q62 60 82 68 L86 92 Q62 100 42 92 Z'), '#fff6e2', 9],
      [P('M40 44 Q32 78 40 98 Q50 86 50 62 Z'), '#e8d5ff', 6],
      [P('M86 44 Q94 78 88 98 Q78 86 78 62 Z'), '#e8d5ff', 6],
      [E(64, 46, 21, 20), '#e8b288', 15, { soft: 1 }],
      [P('M42 56 Q36 18 64 18 Q92 18 87 54 Q82 36 66 34 Q50 36 46 60 Z'), '#fbe7b2', 9],
      [P('M40 40 Q46 12 64 14 Q82 12 90 40 Q78 26 64 27 Q50 26 40 40 Z'), '#ffffff', 6],
      [E(64, 22, 5), '#ffb545', 4],
      [P('M44 70 Q26 82 22 104 L46 104 L56 82 Z'), '#fff6e2', 8],
      [P('M22 101 L46 101 L46 107 L21 107 Z'), '#e2a93c', 3],
      [E(37, 109, 5), '#e8b288', 4],
      [P('M82 70 Q100 74 112 88 L100 104 L78 88 Z'), '#fff6e2', 8],
      [P('M112 86 L117 90 L104 107 L99 102 Z'), '#e2a93c', 3],
      [E(113, 101, 5.5), '#e8b288', 4],
      [P('M112 98 Q108 108 104 114 L124 114 Q120 108 117 98 Z'), '#f4cf6a', 6],
    ] },
    // The boss: a fallen bell that got up. Cracked shell, stone fists, one burning clapper inside
    boss: { w: 250, h: 232, parts: [
      [P('M34 150 Q14 160 10 190 L4 214 Q24 232 52 220 L58 190 Q60 170 62 160 Z'), '#54506e', 18],
      [P('M70 188 L62 218 Q80 230 108 224 L112 186 Z'), '#46425e', 14],
      [P('M150 186 L150 222 Q176 230 200 220 L190 184 Z'), '#46425e', 14],
      [P('M112 20 Q108 0 128 0 Q148 0 144 20 L136 20 Q138 8 128 8 Q118 8 120 20 Z'), '#8d7a55', 6],
      [P('M128 14 Q176 18 184 66 Q188 116 206 150 Q218 170 216 186 Q170 204 126 203 Q80 204 38 186 Q38 168 50 150 Q68 116 72 66 Q80 18 128 14 Z'), '#7c6c92', 46],
      [P('M38 176 Q80 194 126 193 Q172 194 217 176 L218 191 Q170 209 126 208 Q80 209 36 191 Z'), '#a08a5e', 9],
      [P('M72 70 Q126 84 184 68 L186 80 Q126 97 71 83 Z'), '#a08a5e', 7],
      [P('M60 128 Q126 146 196 126 L200 135 Q126 156 56 138 Z'), '#8d7a55', 6],
      [P('M82 24 Q56 14 52 -4 Q38 28 74 48 Z'), '#c9bda0', 10],
      [P('M174 24 Q200 14 206 -4 Q218 28 182 48 Z'), '#c9bda0', 10],
      [P('M100 94 Q122 84 130 100 L124 118 Q106 122 98 110 Z'), '#1a0f2a', 0, { flat: 1 }],
      [P('M70 98 Q84 90 90 102 L88 116 Q76 121 69 113 Z'), '#1a0f2a', 0, { flat: 1 }],
      [E(116, 105, 6, 7), '#ff4fa0', 0, { glow: '#ffd0f0' }],
      [E(80, 106, 5, 6), '#ff4fa0', 0, { glow: '#ffd0f0' }],
      [P('M150 60 L138 88 L152 104 L136 134 L156 160 L146 204 L170 203 L172 158 L154 136 L168 102 L152 86 Z'), '#1a0f2a', 0, { flat: 1 }],
      [P('M151 70 L143 88 L157 104 L142 134 L161 160 L155 200 L163 200 L167 159 L149 135 L163 103 L148 87 Z'), '#ff4fa0', 0, { glow: '#ffd0f0' }],
      [P('M198 118 Q230 118 240 150 L250 196 Q244 226 214 224 Q190 218 196 190 Q200 164 184 146 Z'), '#645f82', 20],
      [P('M196 186 Q218 172 246 188 L250 206 Q240 230 212 226 Q190 216 196 186 Z'), '#7c769a', 15],
      [P('M26 118 Q0 124 -2 158 L2 188 Q18 200 36 188 Q34 160 54 144 Z'), '#645f82', 18],
      [P('M-2 176 Q16 160 40 176 L44 200 Q32 220 8 212 Q-8 200 -2 176 Z'), '#7c769a', 14],
    ] },
  };

  function render(name, o = {}) {
    const d = defs[name], res = o.res || 1, pad = Math.ceil(8 * res);
    const W = Math.ceil(d.w * res) + pad * 2, H = Math.ceil(d.h * res) + pad * 2;
    const tmp = new OffscreenCanvas(W, H), t = tmp.getContext('2d', { willReadFrequently: true });
    const col = new Float32Array(W * H * 3), solid = new Uint8Array(W * H);
    const outline = hex(o.outline || '#1c1024');
    const lx = -.52, ly = -.62, lz = .59;
    for (const [path, colour, puffU, opt = {}] of d.parts) {
      t.setTransform(1, 0, 0, 1, 0, 0); t.clearRect(0, 0, W, H);
      t.setTransform(res, 0, 0, res, pad, pad); t.fillStyle = '#000'; t.fill(path);
      if (opt.hole) { t.globalCompositeOperation = 'destination-out'; t.fill(opt.hole); t.globalCompositeOperation = 'source-over'; }
      const a = t.getImageData(0, 0, W, H).data, m = new Uint8Array(W * H);
      for (let i = 0; i < W * H; i++) m[i] = a[i * 4 + 3] > 127 ? 1 : 0;
      const dist = edt(m, W, H), puff = Math.max(1, puffU * res), rmp = ramp(o.clay ? grey(colour, o.clay) : colour);
      let h = new Float32Array(W * H);
      for (let i = 0; i < W * H; i++) if (m[i]) { const k = Math.min(1, dist[i] / puff); h[i] = puff * Math.sqrt(1 - (1 - k) * (1 - k)); }
      h = blur(h, m, W, H, Math.max(1, Math.round(res * 1.3)));
      for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
        const i = y * W + x; if (!m[i]) continue;
        let c;
        if (opt.glow) c = dist[i] > 2 * res ? hex(opt.glow) : hex(colour);
        else if (opt.flat) c = hex(colour);
        else {
          let nx = (h[i - 1] - h[i + 1]) / 2, ny = (h[i - W] - h[i + W]) / 2; const n = Math.hypot(nx, ny, 1);
          let l = (nx * lx + ny * ly + lz) / n; l -= (y / H - .5) * .22;                 // a little darker towards the feet
          l += ((x + y) & 1 ? .018 : -.018);                                              // one-pixel dither at the steps
          const s = opt.soft ? (dist[i] < 3 * res && nx + ny > .5 ? 1 : l > .9 ? 3 : 2) : l > .93 ? 4 : l > .73 ? 3 : l > .40 ? 2 : l > .08 ? 1 : 0;
          c = rmp[s];
          if (dist[i] <= Math.max(1, res * .85)) c = mix(rmp[0], outline, .45);          // line between parts
          else if (s <= 1 && dist[i] < 2.6 * res && nx > .35) c = mix(rmp[2], hex(o.rim || '#9fd4ff'), .55); // light from behind
        }
        col.set(c, i * 3); solid[i] = 1;
      }
    }
    if (d.eyes && !o.noeyes) {
      const e = hex(d.eye);
      for (const [ex, ey] of d.eyes) for (let y = 0; y < 10 * res; y++) for (let x = 0; x < 5 * res; x++) {
        const i = (Math.round(pad + ey * res) + y) * W + Math.round(pad + ex * res) + x;
        const top = y < 1.6 * res, shine = y >= 1.6 * res && y < 4 * res && x < 2 * res, low = y > 6 * res;
        col.set(shine ? [255, 255, 255] : top ? mix(e, [0, 0, 0], .5) : low ? mix(e, [255, 255, 255], .16) : e, i * 3);
      }
    }
    // dark coloured outline round the whole, and a pale sticker edge if asked for
    const out = new OffscreenCanvas(W, H), g = out.getContext('2d'), im = g.createImageData(W, H);
    const inv = solid.map(v => v ? 0 : 1), far = edt(inv, W, H), line = Math.max(1, res * 1.15), sticker = (o.sticker || 0) * res;
    const st = hex(o.stickerColour || '#fff8e8');
    for (let i = 0; i < W * H; i++) {
      let c = null;
      if (solid[i]) c = [col[i * 3], col[i * 3 + 1], col[i * 3 + 2]];
      else if (far[i] <= line) c = outline; else if (sticker && far[i] <= line + sticker) c = st;
      if (!c) continue;
      if (o.grade && solid[i]) c = mix(c, c.map((v, k) => v * hex(o.grade)[k] / 255), o.gradeAmount ?? .5);
      im.data.set([c[0], c[1], c[2], 255], i * 4);
    }
    g.putImageData(im, 0, 0);
    const cv = document.createElement('canvas'); cv.width = W; cv.height = H; const c = cv.getContext('2d');
    if (o.flip) { c.translate(W, 0); c.scale(-1, 1); } c.drawImage(out, 0, 0);
    cv.className = 'fig'; cv.dataset.fig = name; return cv;
  }
  const grey = (h, k) => { const c = hex(h), l = c[0] * .3 + c[1] * .59 + c[2] * .11; return '#' + mix(c, [l, l, l], k).map(v => Math.round(v).toString(16).padStart(2, '0')).join(''); };
  // exact distance to the edge, one dimension at a time (Felzenszwalb and Huttenlocher, 2012)
  function edt(m, W, H) {
    const INF = 1e9, f = new Float64Array(W * H); for (let i = 0; i < W * H; i++) f[i] = m[i] ? INF : 0;
    const run = (n, get, set) => {
      const v = new Int32Array(n), z = new Float64Array(n + 1), q = new Float64Array(n); let k = 0; z[0] = -INF; z[1] = INF;
      for (let i = 0; i < n; i++) q[i] = get(i);
      for (let i = 1; i < n; i++) { let s; do { const r = v[k]; s = (q[i] + i * i - q[r] - r * r) / (2 * i - 2 * r); } while (s <= z[k] && --k > -1); k++; v[k] = i; z[k] = s; z[k + 1] = INF; }
      k = 0; for (let i = 0; i < n; i++) { while (z[k + 1] < i) k++; set(i, (i - v[k]) ** 2 + q[v[k]]); }
    };
    for (let x = 0; x < W; x++) run(H, y => f[y * W + x], (y, v) => f[y * W + x] = v);
    for (let y = 0; y < H; y++) run(W, x => f[y * W + x], (x, v) => f[y * W + x] = v);
    return f.map(Math.sqrt);
  }
  function blur(h, m, W, H, r) {
    let a = h;
    for (let pass = 0; pass < 2; pass++) {
      const b = new Float32Array(W * H);
      for (let y = r; y < H - r; y++) for (let x = r; x < W - r; x++) { const i = y * W + x; if (!m[i]) continue; let s = 0, n = 0;
        for (let k = -r; k <= r; k++) { if (m[i + k]) { s += a[i + k]; n++; } if (m[i + k * W]) { s += a[i + k * W]; n++; } } b[i] = s / n; }
      a = b;
    }
    return a;
  }
  return { render, defs };
})();
