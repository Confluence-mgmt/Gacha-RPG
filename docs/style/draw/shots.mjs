// Both screens of each direction as tools/ui wants them (picture, bare, layout), and the clips.
const SIZES={tall:[1080,2340],small:[1080,1920],tablet:[1440,1920]};const NAME={a:'a-bell-foundry',b:'b-sky-chart',c:'c-island-festival'};
const WHY='the pick needs the normal state; T-040 builds the other four';
export async function shots({open,out,ROOT,fs,path,crypto,spawnSync,only}){const want=(k)=>!only.length||only.some(o=>k.includes(o));
  for(const d of 'abc')for(const s of ['home','battle']){const dir=path.join(out,`${NAME[d]}-${s}`);
    for(const [z,[w,h]] of Object.entries(SIZES)){if(!want(`${d}.${s}.${z}`))continue;const p=await open(`screen.html?d=${d}&s=${s}&w=${w}&h=${h}`,w,h),f=path.join(dir,z+'-normal');fs.mkdirSync(f,{recursive:true});
      const a=await p.screenshot({path:path.join(f,'picture.png')});await p.evaluate(()=>window.bare(true));const b=await p.screenshot({path:path.join(f,'bare.png')});const l=await p.evaluate(()=>window.describe());const sha=x=>crypto.createHash('sha256').update(x).digest('hex');
      l.sha256={'picture.png':sha(a),'bare.png':sha(b)};fs.writeFileSync(path.join(f,'layout.json'),JSON.stringify(l,null,1));await p.close();}
    if(fs.existsSync(dir)){fs.copyFileSync(path.join(ROOT,'client/Assets/Game/StyleLab/Resources/StyleLab',d+'.tokens.json'),path.join(dir,'tokens.json'));fs.copyFileSync(path.join(ROOT,'docs/style',`brief-${s}.md`),path.join(dir,'brief.md'));
      const ex=JSON.parse(fs.readFileSync(path.join(ROOT,'docs/style/exceptions.json')));fs.writeFileSync(path.join(dir,'captures.json'),JSON.stringify({screen:`${NAME[d]}-${s}`,tokens:'tokens.json',exceptions:[...['loading','empty','error','locked'].map(x=>({check:'missing',id:'*-'+x,reason:WHY})),...ex[s]]},null,1));}
    if(only.length?only.includes(`${d}.${s}.clip`):true){const p=await open(`screen.html?d=${d}&s=${s}`,1080,2340),c=path.join(dir,'clip');fs.mkdirSync(c,{recursive:true});for(let i=0;i<90;i++){await p.evaluate(t=>window.at(t),i*1000/30);await p.screenshot({path:path.join(c,String(i+1).padStart(3,'0')+'.png')});}await p.close();
      spawnSync('ffmpeg',['-y','-loglevel','error','-framerate','30','-i',path.join(c,'%03d.png'),'-vf','scale=720:-2','-c:v','libx264','-pix_fmt','yuv420p','-crf','19','-movflags','+faststart',path.join(out,`${NAME[d]}-${s}.mp4`)],{stdio:'inherit'});}}}

/** The six heading faces, each in both screens, side by side: two rows of six. */
export async function fonts({open,out,fs,path}){fs.mkdirSync(out,{recursive:true});const p0=await open('screen.html?d=a&s=home',10,10);const names=Object.keys(await p0.evaluate(async()=>(await fetch('fonts.json')).json())).slice(0,6);await p0.close();
  const home={'Grenze Gotisch':'a','Germania One':'a','Almendra':'b','Rakkas':'b','Galindo':'c','Skranji':'c'},cells=[];
  for(const n of names)for(const s of ['home','battle']){const p=await open(`screen.html?d=${home[n]}&s=${s}&font=${encodeURIComponent(n)}`,1080,2340);cells.push([n,s,(await p.screenshot({type:'jpeg',quality:90})).toString('base64')]);await p.close();}
  const page=await open('screen.html?d=a&s=home',2640,1950);await page.setContent(`<style>body{margin:0;background:#1c2026;color:#fff;font:600 30px sans-serif;display:grid;grid-template-columns:repeat(6,440px);grid-auto-flow:column;grid-template-rows:60px 940px 940px}b{align-self:center;text-align:center}img{width:428px;margin:0 6px;display:block}</style>`+names.map(n=>`<b>${n}</b>`+cells.filter(c=>c[0]===n).map(c=>`<img src="data:image/jpeg;base64,${c[2]}">`).join('')).join(''));
  await page.waitForTimeout(500);await page.screenshot({path:path.join(out,'six-faces.png')});await page.close();}
