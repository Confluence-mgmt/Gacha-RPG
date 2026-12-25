// What a finished page is measured with. render.js puts this into every page it draws, checks/measure_cases.html proves it.
const Measure = (() => {
  const rgba = s => { const v = (s.match(/[\d.]+/g) || [0, 0, 0, 0]).map(Number); return [v[0], v[1], v[2], v[3] ?? 1]; };
  const lum = p => { const [r, g, b] = p.map(v => { v /= 255; return v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; }); return .2126 * r + .7152 * g + .0722 * b; };
  const contrast = (a, b) => { const x = lum(a), y = lum(b); return (Math.max(x, y) + .05) / (Math.min(x, y) + .05); };
  const over = (fg, a, bg) => bg.map((v, i) => v + (fg[i] - v) * a);
  const parents = e => { const o = []; for (; e; e = e.parentElement) o.push(e); return o; };
  const paints = e => { const s = getComputedStyle(e); return s.visibility != 'hidden' && (/^(IMG|CANVAS|VIDEO)$/.test(e.tagName) || (e instanceof SVGElement && e.tagName != 'svg') || s.backgroundImage != 'none' || rgba(s.backgroundColor)[3] > 0); };

  // every piece of text: its color, how much of it is left after its own alpha and the opacity of all parents, and
  // flags for what sums cannot answer: a filter or a blend on a parent, or something lying on top
  function texts() {
    const free = document.head.appendChild(document.createElement('style')); free.textContent = '*{pointer-events:auto!important}';
    const out = [], w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (w.nextNode()) {
      const t = w.currentNode, e = t.parentElement; if (!t.data.trim() || /SCRIPT|STYLE/.test(e.tagName)) continue;
      const s = getComputedStyle(e), up = parents(e), r = document.createRange(); r.selectNodeContents(t); if (s.visibility == 'hidden') continue;
      const color = rgba(s.color), flags = []; let zoom = 1;
      const alpha = up.reduce((a, p) => a * parseFloat(getComputedStyle(p).opacity), color[3]);
      for (const p of up) { const q = getComputedStyle(p), f = q.filter.replace(/drop-shadow\((?:[^()]|\([^()]*\))*\)/g, '').replace('none', '').trim(); if (f) flags.push('filter: ' + f); if (q.mixBlendMode != 'normal') flags.push('blend: ' + q.mixBlendMode); zoom *= parseFloat(q.zoom) || 1; }
      const line = parseFloat(s.webkitTextStrokeWidth) >= 3 && rgba(s.webkitTextStrokeColor)[3] == 1 ? rgba(s.webkitTextStrokeColor).slice(0, 3) : null;
      for (const b of r.getClientRects()) {
        if (b.width < 2) continue; const own = [...flags];
        for (const [u, v] of [[.08, .5], [.3, .35], [.5, .5], [.7, .65], [.92, .5]]) for (const top of document.elementsFromPoint(b.x + b.width * u, b.y + b.height * v)) { if (top === e || top.contains(e)) break; if (paints(top)) { own.push('covered by ' + (top.className?.baseVal ?? top.className ?? '') + ' ' + top.tagName); break; } }
        out.push({ text: t.data.trim().slice(0, 40), size: parseFloat(s.fontSize) * zoom, color: color.slice(0, 3), alpha, line, flags: [...new Set(own)], x: b.x + scrollX, y: b.y + scrollY, w: b.width, h: b.height });
      }
    }
    free.remove(); return out;
  }
  // back(t): the pixels behind the text. seen(t): the same pixels with the text on them, or null
  // The answer is the worse of the sum (weakest tenth of the pixels) and what is really there on the picture
  function ratio(t, back, seen) {
    const bg = back(t), sums = (t.line ? [t.line] : bg).map((b, i) => contrast(over(t.color, t.alpha, b), t.line ? over(t.line, t.alpha, bg[i % bg.length]) : b)).sort((a, b) => a - b);
    let r = sums[Math.floor(sums.length * .1)]; const now = seen && seen(t);
    if (now && !t.line) { const c = now.map((p, i) => contrast(p, bg[i])).sort((a, b) => b - a); r = Math.min(r, c[Math.floor(c.length * .02)]); }
    if (now && t.line) { const l = now.map(lum).sort((a, b) => a - b), k = Math.floor(l.length * .02); r = Math.min(r, (l[l.length - 1 - k] + .05) / (l[k] + .05)); }
    return t.flags.length ? 0 : r;
  }
  // tap areas. data-tap names what can be pressed. grow() lays an invisible area of the smallest allowed size over it
  const MIN = 44, EXCEPT = ['equipment'];   // equipment: named exception, T-021 has to try it on a phone
  function grow() {
    for (const e of document.querySelectorAll('[data-tap]')) { const b = e.getBoundingClientRect(), exempt = EXCEPT.includes(e.dataset.tap), w = exempt ? b.width : Math.max(MIN, b.width), h = Math.max(MIN, b.height), d = document.createElement('i'), [dx, dy] = (e.dataset.shift || '0 0').split(' ').map(Number);
      d.className = 'hit'; d.dataset.hit = e.dataset.tap; d.style.cssText = `position:absolute;z-index:99;width:${w}px;height:${h}px;left:${b.x + scrollX + b.width / 2 - w / 2 + dx}px;top:${b.y + scrollY + b.height / 2 - h / 2 + dy}px`; document.body.append(d); }
  }
  function taps(all = document) {
    const list = [...all.querySelectorAll('[data-hit]')].map(e => ({ name: e.dataset.hit, b: e.getBoundingClientRect() })), bad = [];
    const need = all.querySelectorAll('[data-tap]').length; if (need != list.length) bad.push(`${need} things to press, ${list.length} tap areas`);
    list.forEach(({ name, b }, i) => { if (!EXCEPT.includes(name) && (b.width < MIN - .01 || b.height < MIN - .01)) bad.push(`${name} is ${b.width.toFixed(0)} x ${b.height.toFixed(0)}`);
      if (b.left < -.5 || b.top < -.5 || b.right > innerWidth + .5) bad.push(`${name} leaves the screen`);
      list.slice(i + 1).forEach(o => { const x = Math.min(b.right, o.b.right) - Math.max(b.left, o.b.left), y = Math.min(b.bottom, o.b.bottom) - Math.max(b.top, o.b.top); if (x > 1 && y > 1) bad.push(`${name} and ${o.name} share ${x.toFixed(0)} x ${y.toFixed(0)}`); }); });
    const sizes = list.filter(l => !EXCEPT.includes(l.name)).map(l => Math.min(l.b.width, l.b.height));
    return { count: list.length, smallest: sizes.length ? Math.round(Math.min(...sizes) * 10) / 10 : 0, exceptions: [...new Set(list.filter(l => EXCEPT.includes(l.name)).map(l => `${l.name} ${Math.floor(Math.min(l.b.width, l.b.height))}`))], bad };
  }
  // frames of a sheet, with everything that sticks out of them, must not touch
  function touching(sel) { const box = [...document.querySelectorAll(sel)].map(e => [...e.querySelectorAll('path, circle, div')].filter(x => !x.closest('defs')).map(x => x.getBoundingClientRect()).filter(b => b.width).reduce((a, b) => ({ l: Math.min(a.l, b.left), t: Math.min(a.t, b.top), r: Math.max(a.r, b.right), b: Math.max(a.b, b.bottom) }), { l: 1e9, t: 1e9, r: -1e9, b: -1e9 }));
    const bad = []; box.forEach((a, i) => box.slice(i + 1).forEach((b, j) => { if (Math.min(a.r, b.r) - Math.max(a.l, b.l) > 0 && Math.min(a.b, b.b) - Math.max(a.t, b.t) > 0) bad.push(`frames ${i + 1} and ${i + j + 2} touch`); })); return bad; }
  return { texts, ratio, contrast, grow, taps, touching, MIN };
})();
