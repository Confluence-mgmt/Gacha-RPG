// Draws every picture and measures every text on it.   node art-src/style/render.js [a|b|c|all] [screen...]
// The pictures go to docs/style/<direction>/, the measured contrast to docs/style/contrast.json, the hashes into asset.json.
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const HERE = __dirname, ROOT = path.resolve(HERE, '../..'), OUT = path.join(ROOT, 'docs/style');
const T = JSON.parse(fs.readFileSync(path.join(HERE, 'tokens.json')));
const SIZE = { battle: [844, 390], home: [390, 844], summon: [390, 844], sheet: [390, 1000], board: [540, 1000], compare: [900, 1000] };
const LIMIT = 380 * 1024, args = process.argv.slice(2), dirs = !args[0] || args[0] == 'all' ? Object.keys(T.directions) : [args[0]], only = args.slice(1);
const sha = b => crypto.createHash('sha256').update(b).digest('hex');
const json = (f, d) => { try { return JSON.parse(fs.readFileSync(f)); } catch { return d; } };

// contrast of each text against the pixels really behind it: hide the text, look, take the weakest tenth
const measure = async (page, full) => {
  const texts = await page.evaluate(() => {
    const out = [], w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (w.nextNode()) { const t = w.currentNode, e = t.parentElement; if (!t.data.trim() || /SCRIPT|STYLE/.test(e.tagName)) continue; const s = getComputedStyle(e), r = document.createRange(); r.selectNodeContents(t);
      for (const b of r.getClientRects()) { if (b.width < 2) continue; const stroke = parseFloat(s.webkitTextStrokeWidth) >= 3 ? s.webkitTextStrokeColor : null; out.push({ text: t.data.trim().slice(0, 40), size: parseFloat(s.fontSize), color: s.color, stroke, x: b.x + scrollX, y: b.y + scrollY, w: b.width, h: b.height, sw: document.documentElement.scrollWidth }); } }
    return out; });
  await page.addStyleTag({ content: '*{color:transparent!important;-webkit-text-stroke-color:transparent!important} .i,.el{visibility:hidden}' }).then(h => global.tag = h);
  const shot = (await page.screenshot({ fullPage: full })).toString('base64');
  await global.tag.evaluate(e => e.remove());
  return page.evaluate(async ([texts, shot]) => {
    const im = new Image(); im.src = 'data:image/png;base64,' + shot; await im.decode(); const c = document.createElement('canvas'); c.width = im.width; c.height = im.height; const g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(im, 0, 0);
    const k = devicePixelRatio, lum = p => { const [r, g, b] = p.map(v => { v /= 255; return v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; }); return .2126 * r + .7152 * g + .0722 * b; }, cr = (a, b) => { const x = lum(a), y = lum(b); return (Math.max(x, y) + .05) / (Math.min(x, y) + .05); }, rgb = s => s.match(/[\d.]+/g).slice(0, 3).map(Number);
    return texts.map(t => { const fg = rgb(t.color); if (t.stroke) return { ...t, ratio: cr(fg, rgb(t.stroke)) };
      const x = Math.max(0, Math.floor(t.x * k)), y = Math.max(0, Math.floor((t.y + t.h * .2) * k)), w = Math.max(1, Math.min(c.width - x, Math.ceil(t.w * k))), h = Math.max(1, Math.min(c.height - y, Math.ceil(t.h * .6 * k))), d = g.getImageData(x, y, w, h).data, all = [];
      for (let i = 0; i < d.length; i += 4) all.push(cr(fg, [d[i], d[i + 1], d[i + 2]])); all.sort((a, b) => a - b); return { ...t, ratio: all[Math.floor(all.length * .1)] }; });
  }, [texts, shot]);
};

(async () => {
  fs.writeFileSync(path.join(HERE, 'tokens.js'), '// made by render.js from tokens.json\nconst TOKENS = ' + JSON.stringify(T) + ';\n');
  const browser = await chromium.launch({ args: ['--allow-file-access-from-files'] });
  const record = json(path.join(OUT, 'contrast.json'), { about: 'Made by art-src/style/render.js. For each picture: how many texts, and the weakest contrast.', pictures: {} });
  const draw = async (dir, screen) => {
    const [w, h] = SIZE[screen], long = !['battle', 'home', 'summon'].includes(screen), ctx = await browser.newContext({ viewport: { width: w, height: h }, deviceScaleFactor: screen == 'compare' ? 1.6 : 2 }), page = await ctx.newPage();
    page.on('pageerror', e => { console.log('ERROR', dir, screen, e.message); process.exitCode = 1; });
    await page.goto(`file://${HERE}/index.html?dir=${dir}&screen=${screen}`); await page.waitForFunction(() => document.documentElement.dataset.ready); await page.waitForTimeout(250);
    const small = await measure(page, long), png = (await page.screenshot({ fullPage: long })).toString('base64');
    let buf; for (const q of [.94, .9, .86, .8, .74, .66, .58, .5]) { buf = Buffer.from(await page.evaluate(async ([png, q]) => { const im = new Image(); im.src = 'data:image/png;base64,' + png; await im.decode(); const c = document.createElement('canvas'); c.width = im.width; c.height = im.height; c.getContext('2d').drawImage(im, 0, 0); return c.toDataURL('image/webp', q).split(',')[1]; }, [png, q]), 'base64'); if (buf.length < LIMIT) break; }
    const rel = screen == 'compare' ? 'docs/style/compare.webp' : `docs/style/${dir}/${screen}.webp`; fs.writeFileSync(path.join(ROOT, rel), buf);
    small.sort((a, b) => a.ratio - b.ratio); const tiny = small.filter(t => t.size < 11).map(t => t.text), cut = small.filter(t => t.x < -1 || t.x + t.w > w + 1).map(t => t.text);
    record.pictures[rel] = { sha256: sha(buf), texts: small.length, lowest: Math.floor((small[0]?.ratio || 0) * 100) / 100, lowest_text: small[0]?.text || '' };
    console.log(rel, Math.round(buf.length / 1024) + ' KB', small.length + ' texts', 'lowest', small.filter(t => t.ratio < 4.5).map(t => `${t.text}=${t.ratio.toFixed(2)}`).join(' | ') || small[0]?.ratio.toFixed(2), tiny.length ? 'SMALL TEXT ' + tiny : '', cut.length ? 'OFF THE SIDE ' + cut : '');
    await ctx.close();
  };
  for (const d of dirs) if (T.directions[d]) for (const s of only.length ? only : T.screens) await draw(d, s);
  if (args[0] == 'compare' || !args[0] || args[0] == 'all') await draw('a', 'compare');
  await browser.close();
  record.pictures = Object.fromEntries(Object.entries(record.pictures).sort()); fs.writeFileSync(path.join(OUT, 'contrast.json'), JSON.stringify(record, null, 1) + '\n');
  for (const f of ['asset.json', ...Object.keys(T.directions).map(d => d + '/asset.json')]) { const p = path.join(OUT, f), a = json(p); if (!a) continue; a.files = Object.fromEntries(fs.readdirSync(path.dirname(p)).filter(x => /\.(webp|png|jpg)$/.test(x)).sort().map(x => [x, sha(fs.readFileSync(path.join(path.dirname(p), x)))])); fs.writeFileSync(p, JSON.stringify(a, null, 2) + '\n'); }
})();
