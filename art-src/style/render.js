// Draws every picture and measures every text on it.   node art-src/style/render.js [a|b|c|all] [screen...]
// The pictures go to docs/style/<direction>/, the measured contrast to docs/style/contrast.json, the hashes into asset.json.
const { chromium } = require('playwright'), fs = require('fs'), path = require('path'), crypto = require('crypto');
const HERE = __dirname, ROOT = path.resolve(HERE, '../..'), OUT = path.join(ROOT, 'docs/style');
const T = JSON.parse(fs.readFileSync(path.join(HERE, 'tokens.json')));
const SIZE = { battle: [844, 390], home: [390, 844], summon: [390, 844], sheet: [390, 1000], board: [540, 1000], compare: [900, 1000] };
const LIMIT = 380 * 1024, args = process.argv.slice(2), dirs = !args[0] || args[0] == 'all' ? Object.keys(T.directions) : [args[0]], only = args.slice(1);
const sha = b => crypto.createHash('sha256').update(b).digest('hex');
const json = (f, d) => { try { return JSON.parse(fs.readFileSync(f)); } catch { return d; } };

// one source for each picture: everything shared, plus the files of its own direction. checks/style_checks.py counts the same way
const SOURCES = /\.(js|css|html|json|ttf)$/, own = f => (f.match(/^([a-z])\.(css|js|tokens\.json)$/) || [])[1];
const walk = d => fs.readdirSync(path.join(HERE, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(path.posix.join(d, e.name)) : [path.posix.join(d, e.name)]);
const sourceHash = dir => { const h = crypto.createHash('sha256'); for (const f of walk('').filter(f => SOURCES.test(f) && !f.startsWith('checks/') && f != 'tokens.js' && (!own(f) || dir == 'all' || own(f) == dir)).sort()) h.update(f + ':' + sha(fs.readFileSync(path.join(HERE, f))) + '\n'); return h.digest('hex'); };

// W3C token file to { 'button.height': '52px', ... }, names in {braces} followed
const flatten = file => { const raw = JSON.parse(fs.readFileSync(path.join(HERE, file))), out = {};
  const val = (v, t) => typeof v == 'string' && /^\{.+\}$/.test(v) ? val(...find(v.slice(1, -1))) : t == 'color' ? v.hex : t == 'dimension' || t == 'duration' ? v.value + v.unit : t == 'fontFamily' ? [v].flat()[0] : v;
  const find = p => { let n = raw, t; for (const k of p.split('.')) { n = n[k]; t = n.$type || t; } return [n.$value, t]; };
  const go = (n, p, t) => { t = n.$type || t; if ('$value' in n) out[p] = val(n.$value, t); else for (const k in n) if (k[0] != '$') go(n[k], p ? p + '.' + k : k, t); }; go(raw, ''); return out; };

// Text and tap areas as they are on the finished page. Two looks: with the text, and with the text gone
const measure = async page => {
  const list = await page.evaluate(() => Measure.texts()), full = { fullPage: true }, seen = (await page.screenshot(full)).toString('base64');
  const hide = await page.addStyleTag({ content: '*{color:transparent!important;-webkit-text-stroke-color:transparent!important;transition:none!important} .i,.el{visibility:hidden}' });
  const back = (await page.screenshot(full)).toString('base64'); await hide.evaluate(e => e.remove());
  await page.evaluate(async shots => { const [a, b] = await Promise.all(shots.map(async s => { const im = new Image(); im.src = 'data:image/png;base64,' + s; await im.decode(); const c = document.createElement('canvas'); c.width = im.width; c.height = im.height; const g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(im, 0, 0); return g; }));
    const px = g => t => { const k = devicePixelRatio, x = Math.max(0, Math.floor(t.x * k)), y = Math.max(0, Math.floor((t.y + t.h * .2) * k)), w = Math.max(1, Math.min(g.canvas.width - x, Math.ceil(t.w * k))), h = Math.max(1, Math.min(g.canvas.height - y, Math.ceil(t.h * .6 * k))), d = g.getImageData(x, y, w, h).data, o = []; for (let i = 0; i < d.length; i += 4) o.push([d[i], d[i + 1], d[i + 2]]); return o; };
    window.looks = [px(b), px(a)]; }, [seen, back]);
  return list;
};
const MEASURE = path.join(HERE, 'lib/measure.js');

(async () => {
  for (const d of Object.values(T.directions)) if (d.tokens) { d.tok = flatten(d.tokens); d.colors = {}; for (const k in d.tok) if (k.startsWith('color.')) d.colors[k.slice(6)] = d.tok[k]; d.fonts = { display: d.tok['font.display'], text: d.tok['font.text'] }; }
  fs.writeFileSync(path.join(HERE, 'tokens.js'), '// made by render.js from tokens.json\nconst TOKENS = ' + JSON.stringify(T) + ';\n');
  const browser = await chromium.launch({ args: ['--allow-file-access-from-files'] });
  // the measurement first proves itself, on real pixels
  { const page = await (await browser.newContext({ viewport: { width: 500, height: 1400 }, deviceScaleFactor: 2 })).newPage(); await page.goto(`file://${HERE}/checks/measure_cases.html`); await measure(page); const said = await page.evaluate(() => prove(...looks)); console.log(said); await page.close(); if (!said.startsWith('measure: ok')) { await browser.close(); process.exit(1); } }
  const record = json(path.join(OUT, 'contrast.json'), { pictures: {} }); record.about = 'Made by art-src/style/render.js. For each picture: its texts, the weakest contrast, its tap areas in points, and the hash of what it was drawn from.';
  const broken = [];
  const draw = async (dir, screen) => {
    const [w, h] = SIZE[screen], long = !['battle', 'home', 'summon'].includes(screen), ctx = await browser.newContext({ viewport: { width: w, height: h }, deviceScaleFactor: screen == 'compare' ? 1.6 : 2 }), page = await ctx.newPage();
    page.on('pageerror', e => { console.log('ERROR', dir, screen, e.message); process.exitCode = 1; });
    await page.goto(`file://${HERE}/index.html?dir=${dir}&screen=${screen}`); await page.waitForFunction(() => document.documentElement.dataset.ready); await page.waitForTimeout(250);
    if (long) await page.setViewportSize({ width: w, height: await page.evaluate(() => document.documentElement.scrollHeight) });
    await page.addScriptTag({ path: MEASURE });
    const list = await measure(page), small = await page.evaluate(l => l.map(t => ({ ...t, ratio: Measure.ratio(t, ...looks) })), list);
    const png = (await page.screenshot({ fullPage: long })).toString('base64'), taps = long ? null : await page.evaluate(() => (Measure.grow(), Measure.taps()));
    const tok = screen != 'compare' && T.directions[dir].tok, sizes = tok && Object.entries(tok).filter(([k]) => k.startsWith('type.')).map(([, v]) => parseFloat(v));
    let buf; for (const q of [.94, .9, .86, .8, .74, .66, .58, .5]) { buf = Buffer.from(await page.evaluate(async ([png, q]) => { const im = new Image(); im.src = 'data:image/png;base64,' + png; await im.decode(); const c = document.createElement('canvas'); c.width = im.width; c.height = im.height; c.getContext('2d').drawImage(im, 0, 0); return c.toDataURL('image/webp', q).split(',')[1]; }, [png, q]), 'base64'); if (buf.length < LIMIT) break; }
    const rel = screen == 'compare' ? 'docs/style/compare.webp' : `docs/style/${dir}/${screen}.webp`; fs.writeFileSync(path.join(ROOT, rel), buf);
    small.sort((a, b) => a.ratio - b.ratio); const say = (what, l) => { if (l.length) broken.push(`${rel}: ${what}: ${[...new Set(l)].join(' | ')}`); };
    say('under 4.5 to 1', small.filter(t => t.ratio < 4.5).map(t => `${t.text} ${t.ratio.toFixed(2)} ${t.flags}`)); say('text under 11', small.filter(t => t.size < 10.99).map(t => t.text)); say('off the side', small.filter(t => t.x < -1 || t.x + t.w > w + 1).map(t => t.text));
    if (sizes) say('size that is not in the tokens', small.filter(t => !sizes.some(s => Math.abs(s - t.size) < .01)).map(t => `${t.text} ${t.size}`));
    if (taps) say('tap areas', [...taps.bad, ...(taps.count ? [] : ['none'])]); if (tok && long) say('rarity frames', await page.evaluate(() => Measure.touching('.rar')));
    record.pictures[rel] = { sha256: sha(buf), drawn_from: sourceHash(screen == 'compare' ? 'all' : dir), texts: small.length, lowest: Math.floor((small[0]?.ratio || 0) * 100) / 100, lowest_text: small[0]?.text || '', ...(taps && { taps: { count: taps.count, smallest: taps.smallest, exceptions: taps.exceptions } }) };
    console.log(rel, Math.round(buf.length / 1024) + ' KB', small.length + ' texts', 'lowest', record.pictures[rel].lowest, taps ? `${taps.count} tap areas, smallest ${taps.smallest}, ${taps.exceptions}` : '');
    await ctx.close();
  };
  for (const d of dirs) if (T.directions[d]) for (const s of only.length ? only : T.screens) await draw(d, s);
  if (args[0] == 'compare' || !args[0] || args[0] == 'all') await draw('a', 'compare');
  await browser.close();
  record.pictures = Object.fromEntries(Object.entries(record.pictures).sort()); fs.writeFileSync(path.join(OUT, 'contrast.json'), JSON.stringify(record, null, 1) + '\n');
  for (const f of ['asset.json', ...Object.keys(T.directions).map(d => d + '/asset.json')]) { const p = path.join(OUT, f), a = json(p); if (!a) continue; a.files = Object.fromEntries(fs.readdirSync(path.dirname(p)).filter(x => /\.(webp|png|jpg)$/.test(x)).sort().map(x => [x, sha(fs.readFileSync(path.join(path.dirname(p), x)))])); fs.writeFileSync(p, JSON.stringify(a, null, 2) + '\n'); }
  if (broken.length) { console.log('NOT GOOD YET\n  ' + broken.join('\n  ')); process.exitCode = 1; }
})();
