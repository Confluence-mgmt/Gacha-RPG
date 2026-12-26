// The stand-in: one large figure for Home and four faces for the cards, drawn by hand as curves.
// The same in all three directions, so that the founder compares the directions and not the figures.
const mix=(a,b,t)=>{const p=h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16));const A=p(a),B=p(b);return '#'+A.map((x,i)=>Math.round(x+(B[i]-x)*t).toString(16).padStart(2,'0')).join('');};
const P=s=>new Path2D(s);
export class Pen{
  constructor(c){this.c=c;}
  // one closed shape: line, color with a soft gradient, hard shadow shapes, light shapes, a thin bright edge
  part(path,base,o={}){const c=this.c,d=typeof path==='string'?P(path):path;const line=o.line||mix(base,'#1E0A20',.70),lw=o.lw??2.4;
    c.save();c.lineJoin='round';c.lineCap='round';c.strokeStyle=line;c.lineWidth=lw*2;c.stroke(d);c.translate(1,1.2);c.stroke(d);c.restore();
    c.save();c.clip(d);const [x0,y0,x1,y1]=o.grad||[0,0,0,1];if(o.to){const g=c.createLinearGradient(x0,y0,x1,y1);g.addColorStop(0,base);g.addColorStop(1,o.to);c.fillStyle=g;}else c.fillStyle=base;c.fill(d);
    const sh=o.shade||mix(base,'#2A1440',.42);
    for(const s of o.soft||[]){const [x,y,r,col,a=.5]=s;const g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,col);g.addColorStop(1,col+'00');c.globalAlpha=a;c.fillStyle=g;c.fillRect(x-r,y-r,2*r,2*r);c.globalAlpha=1;}
    for(const s of o.sh||[]){c.fillStyle=sh;c.globalAlpha=o.sa??.85;c.fill(P(s));c.globalAlpha=1;}
    for(const s of o.sh2||[]){c.fillStyle=mix(sh,'#1A0C30',.45);c.globalAlpha=.8;c.fill(P(s));c.globalAlpha=1;}
    for(const s of o.li||[]){c.fillStyle=o.light||mix(base,'#FFFFFF',.55);c.globalAlpha=o.la??.85;c.fill(P(s));c.globalAlpha=1;}
    if(o.rim!==0){c.save();c.translate(-(o.rim??3.2),o.rimY??1.5);const inv=new Path2D();inv.rect(-3000,-3000,6000,6000);inv.addPath(d);c.fillStyle=o.rimc||mix(base,'#FFF3DC',.75);c.globalAlpha=o.ra??.8;c.fill(inv,'evenodd');c.restore();}
    for(const f of o.in||[])f(c);c.restore();return this;}
  line(s,col,w=2.4,a=1){const c=this.c;c.save();c.lineCap='round';c.lineJoin='round';c.globalAlpha=a;c.strokeStyle=col;c.lineWidth=w;c.stroke(P(s));c.restore();return this;}
  fill(s,col,a=1){const c=this.c;c.save();c.globalAlpha=a;c.fillStyle=col;c.fill(P(s));c.restore();return this;}
}
// a lock of hair: a curve that starts w wide, swells and ends in a point
export function lock([x0,y0,x1,y1,x2,y2,x3,y3],w,o={}){const n=18,L=[],R=[];const start=o.start??.55,mid=o.mid??.35;for(let i=0;i<=n;i++){const t=i/n,u=1-t;const x=u*u*u*x0+3*u*u*t*x1+3*u*t*t*x2+t*t*t*x3,y=u*u*u*y0+3*u*u*t*y1+3*u*t*t*y2+t*t*t*y3;
  let dx=3*u*u*(x1-x0)+6*u*t*(x2-x1)+3*t*t*(x3-x2),dy=3*u*u*(y1-y0)+6*u*t*(y2-y1)+3*t*t*(y3-y2);const l=Math.hypot(dx,dy)||1;dx/=l;dy/=l;
  const k=t<mid?start+(1-start)*Math.sin(t/mid*Math.PI/2):Math.pow(1-(t-mid)/(1-mid),.8);const h=w*k/2;L.push([x-dy*h,y+dx*h]);R.unshift([x+dy*h,y-dx*h]);}
  return 'M'+[...L,...R].map(p=>p.map(v=>v.toFixed(1)).join(' ')).join('L')+'Z';}
const midline=([x0,y0,x1,y1,x2,y2,x3,y3],dx=0)=>`M${x0+dx} ${y0}C${x1+dx} ${y1} ${x2+dx*.6} ${y2} ${x3} ${y3}`;
export function hair(pen,list,col,o={}){const dark=mix(col,'#1C0A26',.5),lt=o.lt||mix(col,'#FFE9D0',.6);
  for(const [b,w,k={}] of list){const s=lock(b,w,k);const len=Math.hypot(b[6]-b[0],b[7]-b[1]);
    pen.part(s,k.col||col,{to:mix(k.col||col,k.dark?'#1C0A26':lt,k.dark?.35:.18),grad:[b[0],b[1],b[6],b[7]],lw:o.lw??1.7,rim:k.dark?0:1.8,ra:.5,rimc:lt,soft:k.dark?[]:[[b[0]+(b[6]-b[0])*.2-w*.5,b[1]+(b[7]-b[1])*.25,w*1.3,mix(col,'#FFD9B0',.6),.45],[b[6],b[7],len*.6,mix(col,'#2A0C3A',.6),.55]],
      in:[c=>{c.lineCap='round';for(const [dx,a,ww] of [[-w*.22,.55,2],[w*.16,.45,1.6],[w*.30,.35,1.2]]){c.globalAlpha=a;c.strokeStyle=dark;c.lineWidth=ww;c.stroke(P(midline(b,dx)));}
        if(k.streak){const lens=(o,q,col,al)=>{const nx=-(b[7]-b[1]),ny=b[6]-b[0],l=Math.hypot(nx,ny)||1,X=nx/l*o,Y=ny/l*o;c.globalAlpha=al;c.fillStyle=col;c.beginPath();c.moveTo(b[0],b[1]);c.bezierCurveTo(b[2]+X,b[3]+Y,b[4]+X,b[5]+Y,b[6],b[7]);c.bezierCurveTo(b[4]+X*q,b[5]+Y*q,b[2]+X*q,b[3]+Y*q,b[0],b[1]);c.fill();};lens(-w*.42,.55,lt,.34);lens(-w*.16,.2,lt,.16);lens(w*.5,.25,'#3A0A2E',.26);c.globalAlpha=1;}
        if(!k.dark&&k.shine!==0){const t=k.shine??.36;const x=b[0]+(b[6]-b[0])*t+(b[2]+b[4]-b[0]-b[6])*.35*Math.sin(t*Math.PI),y=b[1]+(b[7]-b[1])*t;c.globalAlpha=.32;c.fillStyle=lt;const h=Math.min(24,len*.09);c.translate(x,y);c.rotate(Math.atan2((b[7]+b[5])/2-(b[1]+b[3])/2,(b[6]+b[4])/2-(b[0]+b[2])/2)-Math.PI/2);c.beginPath();c.moveTo(-w,-h*.2);c.lineTo(-w*.3,h*.55);c.lineTo(-w*.12,-h*.1);c.lineTo(w*.12,h*.75);c.lineTo(w*.3,0);c.lineTo(w,h*.3);c.lineTo(w,-h);c.lineTo(w*.25,-h*.7);c.lineTo(0,-h*1.2);c.lineTo(-w*.25,-h*.6);c.lineTo(-w,-h);c.fill();}
        c.globalAlpha=1;}]});}}
export const FACES=[
  {skin:'#FFE0C8',eye:'#2FA3A0',hair:'#B63A32',brow:-2,female:1,smile:1},
  {skin:'#F2C49C',eye:'#4F86D9',hair:'#33507F',brow:5,female:0,smile:0},
  {skin:'#FFEBDD',eye:'#8A5BD0',hair:'#E4DCEB',brow:-3,female:1,smile:.4},
  {skin:'#D99A6C',eye:'#D79A2B',hair:'#5B4334',brow:6,female:0,smile:-.2,beard:1},
];
// head, centre of the face at 0,0. Face is 140 wide, chin at y 92
export function head(pen,f,o={}){const c=pen.c,tr=o.turn??-7,sk=f.skin,skd=mix(sk,'#B4505A',.42),ln=mix(sk,'#4A1A28',.72);const m=f.female?1:1.06;
  if(o.back)o.back();
  // ears
  for(const s of [-1,1])pen.part(`M${s*66} 2C${s*80} -10 ${s*88} 6 ${s*80} 24C${s*76} 36 ${s*66} 36 ${s*62} 28Z`,sk,{line:ln,lw:2,sh:[`M${s*68} 8C${s*78} 6 ${s*78} 20 ${s*68} 26Z`],shade:skd,rim:0});
  const jaw=f.female?`M-70 -40C-74 0 -70 28 -58 48C-46 68 -22 88 ${tr*.4} 94C22 88 46 68 58 48C70 28 74 0 70 -40C66 -110 -66 -110 -70 -40Z`:`M-71 -40C-74 4 -71 34 -62 58C-52 76 -26 94 ${tr*.4} 97C26 94 52 76 62 58C71 34 74 4 71 -40C66 -112 -66 -112 -71 -40Z`;
  pen.part(jaw,sk,{line:ln,lw:2.4,to:mix(sk,'#F2A08A',.18),grad:[0,-60,0,100],shade:skd,sa:.55,rim:3,rimc:'#FFFFFF',ra:.5,
    sh:[`M-80 -110H80V-22C60 -34 52 -8 40 -26C28 -6 14 -30 2 -12C-14 -32 -22 -6 -38 -22C-50 -4 -62 -30 -80 -14Z`],
    soft:[[-40+tr,46,24,'#FF7E70',f.female?.42:.2],[42+tr,46,24,'#FF7E70',f.female?.42:.2],[62,70,60,'#C2606A',.35]]});
  if(f.beard){pen.part(`M-64 26C-60 52 -44 96 ${tr*.4} 112C44 96 60 52 64 26C56 48 40 58 26 50C14 44 8 48 ${tr*.4} 50C-10 48 -16 44 -28 50C-42 58 -56 48 -64 26Z`,f.hair,{lw:2,sh:[`M10 60C30 70 50 56 64 26L60 90L0 120Z`],rim:2,lw:1.8});for(let i=-4;i<=4;i++)pen.line(`M${i*11} 60Q${i*11+2} 80 ${i*7} 98`,mix(f.hair,'#1C0A16',.5),1.8,.7);pen.part(`M${tr*1.1-30} 64C${tr*1.1-16} 50 ${tr*1.1+16} 50 ${tr*1.1+30} 64C${tr*1.1+14} 60 ${tr*1.1-14} 60 ${tr*1.1-30} 64Z`,mix(f.hair,'#C9A27A',.15),{lw:1.6});}
  // nose, mouth
  pen.line(`M${tr*1.5-1} 38L${tr*1.5-5} 45L${tr*1.5+2} 47`,mix(sk,'#8A2F3A',.65),2.2);
  const mx=tr*1.1,my=f.beard?66:65,sm=f.smile;
  if(sm>.7){pen.part(`M${mx-15} ${my-4}C${mx-6} ${my-1} ${mx+7} ${my-1} ${mx+16} ${my-5}C${mx+12} ${my+11} ${mx-9} ${my+12} ${mx-15} ${my-4}Z`,'#9C2F3A',{lw:1.6,line:'#5A1724',rim:0,in:[c=>{c.fillStyle='#FF9C94';c.beginPath();c.ellipse(mx+1,my+9,9,5,0,0,7);c.fill();c.fillStyle='#fff';c.fillRect(mx-14,my-6,30,4.2);}]});}
  else pen.line(`M${mx-13} ${my-sm*3}Q${mx} ${my+sm*6+1} ${mx+14} ${my-sm*4-1}`,'#6E2430',2.8),pen.line(`M${mx-5} ${my+9}Q${mx} ${my+11} ${mx+6} ${my+9}`,mix(sk,'#8A2F3A',.5),2);
  // eyes
  for(const s of [-1,1]){const ex=s*33+tr*(s<0?.75:1.15),ey=19,w=f.female?19.5:18.5,h=f.female?21:14.5;const far=s*tr>0?.9:1;c.save();c.translate(ex,ey);c.scale(far*s,1);// outside is +x
    const eye=`M${-w} 5C${-w+2} ${-h*.72} ${-4} ${-h} ${6} ${-h*.92}C${w-3} ${-h*.72} ${w+1} ${-h*.15} ${w} ${h*.16}C${w-3} ${h*.72} ${w*.35} ${h*.86} 0 ${h*.86}C${-w*.55} ${h*.84} ${-w*.8} ${h*.55} ${-w} 5Z`;
    c.save();c.clip(P(eye));c.fillStyle='#FFFFFF';c.fillRect(-40,-40,80,80);c.fillStyle='#B9A9C9';c.globalAlpha=.7;c.fillRect(-40,-h*1.1,80,h*.62);c.globalAlpha=1;
    const ix=-1.5*s*0-1+(s*tr>0?1:-1)*1.2,ih=h*1.02,iw=f.female?12.8:10.8;const g=c.createLinearGradient(0,-ih,0,ih);g.addColorStop(0,mix(f.eye,'#0C0818',.80));g.addColorStop(.45,mix(f.eye,'#0C0818',.30));g.addColorStop(1,mix(f.eye,'#FFFFFF',.55));
    c.fillStyle=mix(f.eye,'#0C0818',.82);c.beginPath();c.ellipse(ix,0,iw+1.6,ih+1.2,0,0,7);c.fill();c.fillStyle=g;c.beginPath();c.ellipse(ix,0,iw,ih,0,0,7);c.fill();
    c.fillStyle=mix(f.eye,'#0C0818',.9);c.beginPath();c.ellipse(ix,0,iw*.42,ih*.46,0,0,7);c.fill();
    c.fillStyle=mix(f.eye,'#FFFFFF',.72);c.globalAlpha=.9;c.beginPath();c.ellipse(ix,ih*.62,iw*.62,ih*.24,0,0,7);c.fill();c.globalAlpha=1;
    c.fillStyle='#fff';c.save();c.scale(s,1);c.beginPath();c.ellipse(ix*s-4.6,-h*.34,4.4,h*.27,.25,0,7);c.fill();c.beginPath();c.ellipse(ix*s+5,h*.36,2.3,2.8,0,0,7);c.fill();c.restore();c.restore();
    // lashes
    const L='#2A0F1E';c.fillStyle=L;c.fill(P(f.female?`M${-w-1} 6C${-w} ${-h*.75} ${-6} ${-h*1.12} 6 ${-h*1.08}C${w-2} ${-h*.95} ${w+3} ${-h*.42} ${w+8} ${-h*.40}L${w+5} ${-h*.12}L${w+7} ${h*.10}C${w} ${-h*.05} ${w-2} ${-h*.62} 5 ${-h*.78}C${-6} ${-h*.82} ${-w+3} ${-h*.42} ${-w-1} 6Z`:`M${-w-2} 1C${-w+2} ${-h*.7} ${-4} ${-h*1.05} 8 ${-h}C${w-2} ${-h*.85} ${w+3} ${-h*.3} ${w+4} ${h*.05}C${w-1} ${-h*.35} ${w-6} ${-h*.62} 5 ${-h*.68}C${-6} ${-h*.70} ${-w+4} ${-h*.35} ${-w-2} 1Z`));
    pen.line(`M${-2} ${h*.92}Q${w*.55} ${h*.90} ${w-1} ${h*.42}`,L,1.8,.8);pen.line(`M${-w+3} ${-h*1.02}Q0 ${-h*1.52} ${w+1} ${-h*.92}`,ln,1.6,.7);
    const by=-h-13-(f.female?0:-1),bk=f.brow;pen.fill(`M${-w-1} ${by+bk+2}C${-6} ${by-5+bk*.3} 8 ${by-7-bk*.4} ${w+5} ${by-bk*.2+1}C10 ${by-3-bk*.3+(f.female?1:3)} ${-4} ${by+1+bk*.3+(f.female?0:3)} ${-w-1} ${by+bk+(f.female?5.5:8)}Z`,mix(f.hair,'#1C0A26',f.hair>'#C0'?.35:.45));
    c.restore();}
  if(o.front)o.front();}
// hides where the locks begin: the hair closes over them and shines once round the head
function crown(p,col,lt,x,y,r,o={}){const c=p.c;c.save();c.clip(P(o.clip));const g=c.createRadialGradient(x,y,r*.25,x,y,r);g.addColorStop(0,col);g.addColorStop(.55,col);g.addColorStop(1,col+'00');c.fillStyle=g;c.fillRect(x-r,y-r,2*r,2*r);
  const d=mix(col,'#1C0A26',.55);c.lineCap='round';for(let i=0;i<=16;i++){const a=(i/16*2-1);c.globalAlpha=.30+.25*((i*7)%3)/2;c.strokeStyle=d;c.lineWidth=1+((i*5)%3)*.6;c.beginPath();c.moveTo(x+a*10,y-6);c.quadraticCurveTo(x+a*r*.75,y+r*.05-14,x+a*r*.98,y+r*(.72+.12*((i*3)%4)/3));c.stroke();}
  c.globalAlpha=.8;c.fillStyle=lt;c.beginPath();const n=15,R=o.band||72;for(let i=0;i<=n;i++){const a=Math.PI*(1.10-1.2*i/n*1);c.lineTo(Math.cos(a)*R-3,-28-Math.sin(a)*R*.72+(i%2?7:0));}for(let i=n;i>=0;i--){const a=Math.PI*(1.10-1.2*i/n*1);const t=Math.sin(Math.PI*i/n);c.lineTo(Math.cos(a)*(R+2)-3,-28-Math.sin(a)*(R+9*t)*.76-(i%2?6*t:0));}c.fill();c.globalAlpha=1;c.restore();}
const CAP='M-81 6C-95 -62 -68 -126 0 -132C68 -126 95 -62 81 6L60 30H-60Z';
const H0={ // swept fringe, side locks, high tail
  back:p=>{const col=FACES[0].hair;hair(p,[[[-40,-70,-90,-20,-86,60,-104,118],44,{dark:1,start:.8}],[[44,-70,92,-20,86,60,98,112],44,{dark:1,start:.8}],[[0,-60,-30,20,-20,70,-34,128],90,{dark:1,start:1}],[[0,-60,30,20,20,70,40,126],90,{dark:1,start:1}]],mix(col,'#1C0A26',.38));},
  front:p=>{const col=FACES[0].hair;p.part('M-78 6C-92 -60 -66 -122 0 -128C66 -124 94 -62 79 4C74 -20 68 -34 58 -46C20 -66 -24 -66 -56 -44C-68 -34 -74 -18 -78 6Z',col,{to:mix(col,'#FF9A6A',.25),grad:[0,-130,0,0],lw:2.6,rim:3,in:[c=>{c.strokeStyle=mix(col,'#1C0A26',.5);c.lineWidth=2;c.globalAlpha=.55;for(let i=-4;i<=4;i++){c.beginPath();c.moveTo(14,-128);c.quadraticCurveTo(i*22,-100,i*20,-30);c.stroke();}
      c.globalAlpha=.8;c.fillStyle='#FFC09A';c.beginPath();c.moveTo(-62,-76);for(let i=0;i<=12;i++){const x=-62+i*10.6;c.lineTo(x,-84-20*Math.sin(i/12*Math.PI)+(i%2?9:0));}for(let i=12;i>=0;i--){const x=-62+i*10.6;c.lineTo(x,-92-24*Math.sin(i/12*Math.PI)-(i%2?5:0));}c.fill();}]});
    hair(p,[[[-52,-74,-88,-40,-84,40,-72,104],30,{start:.7}],[[54,-74,90,-36,86,40,70,98],30,{start:.7}],[[18,-104,50,-92,72,-40,64,18],36,{start:.5}],[[18,-104,34,-70,50,-30,36,6],38,{start:.5}],[[16,-106,12,-70,14,-24,2,8],38,{start:.5}],[[16,-106,-18,-86,-20,-30,-34,6],42,{start:.5}],[[14,-106,-40,-96,-52,-44,-62,20],42,{start:.5}]],col);
    crown(p,col,'#FFB48C',16,-104,64,{clip:CAP});p.part(lock([12,-126,2,-150,-14,-160,-34,-152],7,{start:.9}),col,{lw:1.4,rim:0});}};
const H1={ // short, thick, blown to one side
  back:p=>{hair(p,[[[-50,-60,-80,-10,-84,30,-90,60],40,{dark:1,start:.9}],[[50,-60,80,-10,84,30,86,56],40,{dark:1,start:.9}]],mix(FACES[1].hair,'#0A0A26',.4));
    hair(p,[[[-40,-60,-80,-60,-98,-50,-116,-22],52,{start:1,shine:0}],[[-20,-80,-66,-104,-92,-104,-122,-84],54,{start:1,shine:0}],[[0,-90,-34,-128,-60,-138,-100,-134],56,{start:1,shine:0}],[[20,-90,10,-134,-8,-152,-44,-164],56,{start:1,shine:0}],[[40,-80,50,-120,44,-142,18,-164],52,{start:1,shine:0}],[[50,-60,82,-92,88,-112,80,-140],48,{start:1,shine:0}],[[56,-36,92,-56,102,-74,106,-98],42,{start:1,shine:0}]],FACES[1].hair,{lt:'#A9CBF5'});},
  front:p=>{const col=FACES[1].hair,L={lt:'#A9CBF5'};p.part('M-79 0C-92 -62 -64 -122 0 -126C66 -122 92 -60 79 0C70 -26 60 -40 48 -48C14 -62 -30 -60 -56 -42C-68 -30 -74 -16 -79 0Z',col,{lw:1.8,rimc:'#A9CBF5'});
    hair(p,[[[-58,-60,-86,-24,-80,10,-84,42],28,{shine:0}],[[60,-60,86,-24,80,10,82,40],28,{shine:0}],[[40,-96,72,-66,68,-20,58,14],34,{shine:0}],[[34,-100,48,-60,42,-24,26,4],36,{shine:0}],[[26,-104,16,-60,8,-20,-10,10],40,{shine:0}],[[20,-104,-26,-80,-28,-26,-42,8],42,{shine:0}],[[12,-104,-54,-78,-56,-26,-70,16],38,{shine:0}]],col,L);crown(p,col,'#8FB8EE',26,-100,62,{clip:CAP});}};
const H2={ // long and straight, even fringe, a band with a small bell
  back:p=>hair(p,[[[-46,-70,-104,0,-92,110,-112,230],64,{dark:1,start:.8,mid:.5}],[[46,-70,104,0,92,110,110,226],64,{dark:1,start:.8,mid:.5}],[[-10,-60,-50,40,-30,120,-50,236],80,{dark:1,start:1}],[[10,-60,50,40,30,120,50,236],80,{dark:1,start:1}]],mix(FACES[2].hair,'#4A3A78',.45)),
  front:p=>{const col=FACES[2].hair,L={lt:'#FFFFFF'};p.part('M-80 10C-94 -62 -66 -122 0 -126C66 -122 94 -62 80 10C76 -14 70 -28 60 -40C20 -58 -20 -58 -60 -40C-70 -28 -76 -14 -80 10Z',col,{lw:1.8,to:'#B9A6DA',grad:[0,-120,0,10]});
    hair(p,[[[-58,-70,-96,-20,-84,80,-92,160],32,{start:.8,mid:.5}],[[60,-70,96,-20,84,80,92,158],32,{start:.8,mid:.5}],[[48,-88,66,-56,62,-24,58,8],28,{start:.8,mid:.7}],[[32,-94,44,-60,42,-24,38,6],28,{start:.8,mid:.7}],[[12,-98,18,-60,16,-24,14,4],30,{start:.8,mid:.7}],[[-10,-98,-14,-60,-12,-24,-12,4],30,{start:.8,mid:.7}],[[-32,-94,-42,-60,-40,-24,-38,6],28,{start:.8,mid:.7}],[[-50,-88,-68,-56,-64,-24,-62,8],28,{start:.8,mid:.7}]],col,L);crown(p,col,'#FFFFFF',0,-108,56,{clip:CAP});
    p.part('M-86 -48C-70 -104 70 -104 86 -48L82 -36C64 -88 -64 -88 -82 -36Z','#3C4F9E',{lw:2.4});p.part('M52 -86C62 -106 84 -98 82 -78C82 -66 90 -62 92 -54L46 -58C52 -66 48 -76 52 -86Z','#F2BE5A',{lw:2.4,sh:['M70 -100L96 -50L70 -52Z']});}};
const H3={ // swept back, grey at the side, headband
  back:p=>hair(p,[[[-46,-70,-88,-10,-84,50,-96,96],44,{dark:1,start:.9}],[[46,-70,88,-10,84,50,92,92],44,{dark:1,start:.9}]],mix(FACES[3].hair,'#1C0A16',.4)),
  front:p=>{const col=FACES[3].hair,L={lt:'#D9B48A'};hair(p,[[[-60,-50,-84,-20,-78,16,-80,42],22,{shine:0,col:'#A89A8E'}],[[62,-50,84,-20,78,16,80,42],22,{shine:0,col:'#A89A8E'}]],col,L);
    p.part('M-79 -20C-94 -82 -62 -130 0 -132C62 -130 94 -82 79 -20C70 -46 58 -56 40 -58C14 -62 -16 -62 -42 -58C-58 -56 -70 -46 -79 -20Z',col,{lw:1.8,in:[c=>{c.strokeStyle=mix(col,'#1C0A16',.55);c.lineWidth=2.4;for(let i=-5;i<=5;i++){c.globalAlpha=.6;c.beginPath();c.moveTo(i*12,-58);c.quadraticCurveTo(i*18,-100,i*10+8,-134);c.stroke();}}]});
    p.part('M-79 -30C-64 -70 64 -70 79 -30L80 -14C62 -54 -62 -54 -80 -14Z','#7E2F2A',{lw:2.4});p.part('M-14 -62H14V-40H-14Z','#C9D2D8',{lw:2.2});p.line('M34 -6L46 44','#A9584A',3.4,.85);}};
export const STYLES=[H0,H1,H2,H3];
/** a face for a card, centre and scale given */
export function bust(cx,i,x,y,s){const p=new Pen(cx),f=FACES[i],h=STYLES[i];cx.save();cx.translate(x,y);cx.scale(s,s);const coat=['#F2E8D5','#2F6FA8','#5B4A9E','#4E7A4A'][i],trim=['#B8433A','#C9D6DE','#F2BE5A','#8A5A3A'][i];
  head(p,f,{turn:-7,back:()=>{h.back(p);
    p.part('M-30 60L-34 130H34L30 60Z',f.skin,{lw:2.4,line:mix(f.skin,'#4A1A28',.72),shade:mix(f.skin,'#B4505A',.5),sh:['M-40 70C-10 110 20 106 40 74V104C10 118 -20 118 -40 104Z']});
    p.part('M-34 112C-80 124 -130 134 -156 176L-170 300H170L156 176C130 134 80 124 34 112L0 168Z',coat,{to:mix(coat,'#1C0A26',.3),grad:[0,110,0,300],sh:['M34 112L0 168L60 300H170V176Z']});
    p.part('M-46 100C-60 130 -30 160 0 176C30 160 60 130 46 100C30 128 -30 128 -46 100Z',trim,{sh:['M0 176C30 160 60 130 46 100L20 130Z']});
    if(i===1||i===3)for(const s of [-1,1])p.part(`M${s*76} 128C${s*120} 112 ${s*172} 136 ${s*178} 200C${s*140} 180 ${s*100} 180 ${s*70} 190Z`,i===1?'#C9D6DE':'#8A5A3A',{sh:[`M${s*76} 170L${s*178} 160V210H${s*70}Z`]});},front:()=>h.front(p)});cx.restore();}

// a limb: a smooth line through points, each with its own width
export function tube(pts,o={}){const n=10,L=[],R=[];const g=i=>pts[Math.max(0,Math.min(pts.length-1,i))];const at=(i,t,k)=>{const a=g(i-1)[k],b=g(i)[k],c=g(i+1)[k],d=g(i+2)[k];return .5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t*t*t);};
  const S=[];for(let i=0;i<pts.length-1;i++)for(let j=0;j<n;j++)S.push([at(i,j/n,0),at(i,j/n,1),at(i,j/n,2),]);S.push(pts[pts.length-1]);
  S.forEach((p,i)=>{const a=S[Math.max(0,i-1)],b=S[Math.min(S.length-1,i+1)];let dx=b[0]-a[0],dy=b[1]-a[1];const l=Math.hypot(dx,dy)||1;dx/=l;dy/=l;L.push([p[0]-dy*p[2]/2,p[1]+dx*p[2]/2]);R.unshift([p[0]+dy*p[2]/2,p[1]-dx*p[2]/2]);});
  return 'M'+[...L,...R].map(p=>p.map(v=>v.toFixed(1)).join(' ')).join('L')+'Z';}
const C={coat:'#F4EBDA',coatS:'#A99CB8',navy:'#2A3358',navyS:'#171A38',red:'#C23B34',redS:'#6E1B38',brass:'#E8AE52',brassS:'#8A4C2C',boot:'#5A3630',bootS:'#2C1626',skin:'#FFE0C8',glove:'#3B2A38'};
const brass=(p,s,o={})=>p.part(s,C.brass,{to:'#B9702F',grad:o.g||[0,0,0,1400],shade:C.brassS,light:'#FFF0C0',rimc:'#FFF2C8',lw:2,...o});
/** the whole figure on 1000 x 1400. t: 0..1 of one breath, split so that parts can move on their own */
export function hero(cx,t=0,parts={}){const p=new Pen(cx);const w=Math.sin(t*6.2831853),w2=Math.sin(t*6.2831853-.9),w3=Math.sin(t*6.2831853-1.7);const up=-3*w;
  const at=(x,y,f,r=0)=>{cx.save();cx.translate(x,y);cx.rotate(r);f();cx.restore();};const body=f=>{cx.save();cx.translate(0,up);f();cx.restore();};
  // tail of hair, blown to the right
  body(()=>{const col=FACES[0].hair;const T=(x,y,k)=>[x+0*k,y+(k*14)*w2+(k*14)*w3];const L=(a,b,c,w,o={})=>[[516,132,...T(...a,.4),...T(...b,.7),...T(...c,1)],w,{start:.42,mid:.5,...o}];
    hair(p,[L([690,90],[800,190],[930,196],70,{dark:1}),L([660,190],[760,330],[850,392],74,{dark:1}),L([600,220],[650,330],[664,440],50,{dark:1}),
      L([640,40],[770,60],[838,18],40,{shine:0,streak:1}),L([670,60],[800,130],[934,92],58,{shine:0,streak:1}),L([660,110],[790,190],[890,250],46,{shine:0,streak:1}),L([660,100],[780,230],[936,300],62,{shine:0,streak:1}),L([640,150],[740,300],[830,330],44,{shine:0,streak:1}),L([636,150],[720,310],[790,440],58,{shine:0,streak:1}),L([600,180],[660,310],[716,392],40,{shine:0,streak:1}),L([590,190],[640,320],[704,470],40,{shine:0,streak:1})],col,{lw:1.5});
    // scarf, two long ends behind
    p.part(`M520 330C640 330 700 ${400+8*w2} 800 ${380+18*w2}C860 ${368+18*w2} 900 ${400+26*w3} 960 ${372+30*w3}L972 ${440+30*w3}C910 ${470+26*w3} 860 ${440+20*w2} 800 ${456+18*w2}C700 ${480+8*w2} 620 420 520 390Z`,C.red,{shade:C.redS,sh:[`M520 392C640 400 700 ${450+8*w2} 800 ${424+18*w2}C860 ${408+18*w2} 900 ${440+26*w3} 980 ${408+30*w3}V500H520Z`],in:[c=>{c.strokeStyle='#F2C46A';c.lineWidth=5;c.stroke(P(`M944 ${360+30*w3}L956 ${452+30*w3}`));c.lineWidth=2.5;c.stroke(P(`M930 ${360+30*w3}L942 ${456+30*w3}`));}]});
    p.part(`M530 340C620 380 650 ${470+6*w2} 730 ${520+14*w2}C780 ${548+16*w2} 800 ${600+22*w3} 850 ${622+26*w3}L812 ${676+26*w3}C760 ${650+20*w3} 730 ${610+16*w2} 690 ${584+14*w2}C620 ${536+6*w2} 580 440 520 392Z`,mix(C.red,'#2A0C3A',.18),{shade:C.redS,sh:[`M520 392C600 430 640 ${520+6*w2} 710 ${560+14*w2}C760 ${590+16*w2} 780 ${630+22*w3} 830 ${660+26*w3}L800 ${700+26*w3}L560 560Z`],in:[c=>{c.strokeStyle='#F2C46A';c.lineWidth=5;c.stroke(P(`M836 ${606+26*w3}L798 ${664+26*w3}`));}]});});
  // coat tails behind the legs
  p.part(`M420 590C380 720 330 830 250 ${930+10*w2}C330 ${960+6*w2} 400 ${940+8*w2} 440 ${900}C470 ${960} 520 ${980+6*w2} 570 ${930}C640 ${985+8*w2} 730 ${990+12*w2} 800 ${940+16*w3}C720 850 640 720 600 590Z`,C.navy,{shade:C.navyS,to:'#1A1F42',grad:[0,600,0,980],sh:[`M470 600C450 760 430 860 440 900C470 960 500 975 520 960C510 850 505 720 510 600Z`,`M560 600C590 760 620 880 590 960C650 990 680 990 700 985C660 860 620 720 600 590Z`],li:[`M330 860C350 840 380 780 400 700C396 800 372 880 340 930Z`],light:'#4F5C96',la:.6});
  // legs
  const boot=(k,kx,ky,ax,ay,fx,fy,s)=>{p.part(tube([[k[0],k[1],96],[(k[0]+kx)/2,(k[1]+ky)/2,88],[kx,ky-6,70]]),'#33395E',{shade:C.navyS,to:'#262B50',grad:[0,640,0,900],rimc:'#7F8CC4',sh:[tube([[k[0]+30,k[1],60],[(k[0]+kx)/2+28,(k[1]+ky)/2,52],[kx+22,ky-6,46]])],li:[tube([[k[0]-24,k[1]+40,9],[(k[0]+kx)/2-24,(k[1]+ky)/2,11],[kx-18,ky-30,5]])],light:'#7F8CC4',la:.55});
    p.part(`M${ax-30} ${ay+10}C${ax-36} ${ay+44} ${fx-46+s*8} ${fy-16} ${fx-46+s*22} ${fy+20}L${fx+44+s*22} ${fy+22}C${fx+46+s*30} ${fy-16} ${ax+38} ${ay+46} ${ax+31} ${ay+10}Z`,C.boot,{shade:C.bootS,sh:[`M${fx-10} ${fy-60}C${fx+2} ${fy-20} ${fx+4} ${fy+10} ${fx-4} ${fy+30}H${fx+80}V${fy-70}Z`]});brass(p,`M${fx-44+s*21} ${fy+2}C${fx-20+s*24} ${fy-34} ${fx+20+s*24} ${fy-34} ${fx+42+s*23} ${fy+4}L${fx+44+s*22} ${fy+16}H${fx-46+s*22}Z`,{g:[0,fy-30,0,fy+20],sh:[`M${fx+6+s*22} ${fy-40}V${fy+20}H${fx+90}V${fy-40}Z`]});p.part(`M${fx-50+s*22} ${fy+12}L${fx-48+s*22} ${fy+30}H${fx+48+s*22}L${fx+49+s*22} ${fy+12}C${fx+20+s*22} ${fy+20} ${fx-20+s*22} ${fy+20} ${fx-50+s*22} ${fy+12}Z`,'#241522',{lw:1.8,rim:0});
    p.part(tube([[kx,ky-30,84],[kx+(ax-kx)*.25-3*s,ky+(ay-ky)*.28,86],[kx+(ax-kx)*.7,ky+(ay-ky)*.72,64],[ax,ay+26,62]]),C.boot,{shade:C.bootS,to:'#43262A',grad:[0,ky,0,ay],rimc:'#D9A08A',sh:[tube([[kx+28,ky-30,44],[kx+(ax-kx)*.25+26,ky+(ay-ky)*.28,46],[kx+(ax-kx)*.7+20,ky+(ay-ky)*.72,36],[ax+20,ay+30,34]])]});
    brass(p,`M${kx-42} ${ky-52}C${kx-20} ${ky-72} ${kx+20} ${ky-72} ${kx+42} ${ky-52}L${kx+36} ${ky-6}C${kx+20} ${ky+26} ${kx+8} ${ky+44} ${kx} ${ky+58}C${kx-8} ${ky+44} ${kx-22} ${ky+26} ${kx-36} ${ky-6}Z`,{g:[0,ky-70,0,ky+60],sh:[`M${kx+6} ${ky-80}L${kx+4} ${ky+60}H${kx+60}V${ky-80}Z`],li:[`M${kx-30} ${ky-46}L${kx-18} ${ky-54}L${kx-14} ${ky-4}L${kx-24} ${ky-10}Z`]});p.line(`M${kx-34} ${ky-38}C${kx-14} ${ky-50} ${kx+14} ${ky-50} ${kx+34} ${ky-38}`,'#8A4C2C',2.4);
    brass(p,`M${ax-36} ${ay+6}C${ax-12} ${ay+18} ${ax+12} ${ay+18} ${ax+36} ${ay+6}L${ax+37} ${ay+26}C${ax+12} ${ay+40} ${ax-12} ${ay+40} ${ax-37} ${ay+26}Z`,{g:[0,ay,0,ay+40],sh:[`M${ax+8} ${ay}V${ay+44}H${ax+44}V${ay}Z`]});for(let i=0;i<3;i++)p.line(`M${kx+(ax-kx)*(.42+.16*i)-26} ${ky+(ay-ky)*(.42+.16*i)}Q${kx+(ax-kx)*(.42+.16*i)} ${ky+(ay-ky)*(.42+.16*i)+12} ${kx+(ax-kx)*(.42+.16*i)+26} ${ky+(ay-ky)*(.42+.16*i)}`,'#E8C08A',3.4,.8);};
  boot([556,660],588,900,622,1186,634,1268,1);boot([452,660],440,905,428,1200,420,1290,-1);
  // the great mallet: a bell for a head, standing on the ground
  at(236,1010,()=>{p.part(tube([[34,-420,24],[14,-100,24],[4,80,26]]),'#6B4128',{shade:'#37191F',to:'#4A2A22',grad:[0,-400,0,60],sh:[tube([[41,-420,11],[21,-100,11],[11,80,12]])]});for(let i=0;i<4;i++)p.part(tube([[31-i*1.5,-352+i*24,30],[29.5-i*1.5,-340+i*24,31]]),C.red,{shade:C.redS,lw:1.8});
    brass(p,'M20 -430C20 -452 54 -452 54 -430C62 -424 62 -408 52 -402H24C12 -408 12 -424 20 -430Z',{g:[0,-450,0,-400],sh:['M40 -460V-400H66V-460Z']});brass(p,'M-8 -96L36 -96L38 -70L-10 -70Z',{sh:['M18 -100V-60H44V-100Z']});
    const g=cx.createLinearGradient(-150,0,160,0);[[0,'#5E3320'],[.12,'#B0692E'],[.27,'#FFE6A4'],[.36,'#E8AE52'],[.62,'#A8612B'],[.82,'#5A2C22'],[.94,'#8A5A4A'],[1,'#4A2320']].forEach(([a,c])=>g.addColorStop(a,c));
    const bell='M-14 -66C-70 -60 -92 -20 -96 40C-100 130 -112 196 -152 246C-158 262 -152 274 -138 278C-50 300 60 300 148 278C162 274 168 262 162 246C122 196 110 130 106 40C102 -20 84 -60 24 -66Z';p.part(bell,'#C98A3E',{line:'#3A1A1E',lw:3,rim:0,in:[c=>{c.fillStyle=g;c.fill(P(bell));c.fillStyle='rgba(60,150,130,.34)';for(const [x,y,a,b] of [[-70,-10,24,50],[88,120,26,60],[-110,214,40,20],[70,-20,20,26]]){for(let i=0;i<9;i++){const u=x+Math.sin(i*2.4+x)*a*.8,v=y+Math.cos(i*3.1+y)*b*.8,r=(6+((i*7)%5)*4);const q=c.createRadialGradient(u,v,0,u,v,r);q.addColorStop(0,'rgba(70,165,145,.55)');q.addColorStop(1,'rgba(70,165,145,0)');c.fillStyle=q;c.fillRect(u-r,v-r,2*r,2*r);}}
      for(const [y,h,r] of [[-14,10,94],[4,5,97],[150,6,113],[166,12,117],[232,8,146]]){c.strokeStyle='#4A2320';c.lineWidth=h;c.beginPath();c.ellipse(5,y-16,r,20,0,.05,Math.PI-.05);c.stroke();c.strokeStyle='#FFE3A0';c.lineWidth=h*.42;c.beginPath();c.ellipse(5,y-18,r,20,0,.35,Math.PI-.35);c.stroke();}
      c.strokeStyle='#5A2C22';c.lineWidth=5;c.lineJoin='round';for(const [dx,s] of [[-46,1],[52,.92]]){c.save();c.translate(5+dx,84);c.scale(s,1);c.beginPath();c.arc(0,0,26,0,7);c.stroke();c.beginPath();c.moveTo(0,-15);c.lineTo(13,10);c.lineTo(-13,10);c.closePath();c.stroke();c.restore();}
      c.fillStyle='rgba(255,246,214,.75)';c.beginPath();c.moveTo(-66,-20);c.quadraticCurveTo(-72,60,-88,140);c.lineTo(-74,140);c.quadraticCurveTo(-56,60,-50,-24);c.fill();}]});},.045);
  body(()=>{ // trunk
    p.part('M474 300C474 330 470 344 452 352L500 400L548 350C530 344 526 330 526 300Z',C.skin,{line:'#7A3A40',lw:2,shade:'#D98F86',sh:['M470 306C490 330 520 326 530 300V332C510 350 486 348 468 334Z']});
    // coat body
    p.part('M436 348C410 354 398 376 402 410C412 470 428 520 432 572L426 640C470 664 540 662 590 636L578 566C590 510 602 460 604 404C606 372 592 352 566 346L522 372L500 410L478 372Z',C.coat,{shade:C.coatS,sa:.7,to:'#E3D3C0',grad:[0,350,0,650],
      sh:['M500 410C520 470 520 560 512 670H600V340L566 346Z M0 0Z','M404 430C420 470 470 486 498 472C480 500 430 500 414 480Z'],sh2:['M560 480C580 470 596 450 606 420V640H560C572 590 574 530 560 480Z'],li:['M420 380C430 366 446 366 452 372C440 400 430 420 420 430C412 412 412 394 420 380Z']});
    p.part('M478 372L500 410L522 372L514 362L500 376L486 362Z',C.navy,{lw:1.6,rim:0});p.part('M500 410L470 500L486 575H514L530 500Z',C.navy,{shade:C.navyS,sh:['M500 410L514 575H540V480Z'],lw:2});for(let i=0;i<3;i++)for(const s of [-1,1]){cx.save();cx.translate(500+s*(34-i*1),452+i*42);brass(p,'M-7 0A7 7 0 1 0 7 0A7 7 0 1 0 -7 0Z',{g:[0,-7,0,7],lw:1.6});cx.restore();}
    p.line('M452 360C446 420 452 520 456 574','#B9A79C',2,.8);p.line('M552 358C560 420 552 520 546 574','#8F7F92',2,.8);
    // skirt of the coat, open in the middle
    p.part(`M430 576C410 640 380 740 330 ${820+8*w2}C370 ${850+6*w2} 420 ${846+4*w2} 462 ${812}C482 740 492 660 496 590Z`,C.coat,{shade:C.coatS,sa:.7,sh:[`M496 590C490 680 470 760 440 ${830}C410 ${850} 400 ${846} 396 ${842}C440 760 450 680 456 590Z`],sh2:[`M430 590C424 650 410 700 392 740C416 700 440 650 446 590Z`]});
    p.part(`M504 590C512 680 540 770 590 ${836}C650 ${872+8*w2} 710 ${866+10*w2} 744 ${836+14*w3}C680 760 620 660 582 572Z`,C.coat,{shade:C.coatS,sa:.7,sh:[`M560 580C590 680 640 780 690 ${862+10*w2}C640 ${866+8*w2} 610 ${850} 590 ${836}C560 780 540 700 530 590Z`],sh2:[`M582 580C610 660 650 730 700 790C650 750 600 680 566 590Z`]});
    p.line(`M340 ${808+8*w2}C378 ${834+6*w2} 420 ${830+4*w2} 456 ${798}`,C.red,7);p.line(`M600 ${828}C650 ${856+8*w2} 700 ${852+10*w2} 734 ${824+14*w3}`,C.red,7);
    // belt
    p.part('M424 566C470 588 540 586 586 560L590 594C540 620 470 622 420 602Z',C.boot,{shade:C.bootS,sh:['M520 580L590 556V600L520 620Z']});brass(p,'M478 576H524V612H478Z',{g:[0,576,0,612],in:[c=>{c.fillStyle=C.bootS;c.fillRect(490,586,22,16);}]});
    at(560,606,()=>{brass(p,'M-6 0C-22 4 -20 30 -28 44H28C20 30 22 4 6 0Z',{g:[0,0,0,44],sh:['M4 0V50H34V0Z'],li:['M-14 14L-9 12L-13 38L-20 38Z']});p.part('M-5 44A5 6 0 1 0 5 44Z','#3A1A1E',{lw:1,rim:0});},.10*w2);
    // arm on the hip (right in the picture)
    p.part(tube([[575,384,66],[634,434,62],[684,494,56]]),C.coat,{shade:C.coatS,sa:.7,sh:[tube([[560,412,40],[618,462,38],[668,520,34]])]});
    p.part(tube([[690,488,54],[648,536,50],[604,578,38]]),C.navy,{shade:C.navyS,rimc:'#8E9BD0',sh:[tube([[704,506,26],[662,556,26],[610,596,20]])]});brass(p,tube([[700,476,62],[684,496,66],[668,514,60]]),{g:[660,470,710,520],sh:['M690 470L730 520L680 540L670 500Z'],li:[tube([[684,470,8],[668,492,9],[654,508,6]])]});brass(p,tube([[630,554,48],[616,566,46]]),{g:[600,540,640,580]});
    p.part('M614 562C598 560 580 566 566 578C558 590 562 604 574 610C592 616 614 606 626 588Z',C.glove,{sh:['M620 590L570 612H630Z']});p.line('M572 584L600 580M570 596L600 592','#160A18',2);
    // shoulder cape, short
    p.part('M560 340C600 344 626 372 630 420C606 408 580 408 556 420C560 392 560 366 552 350Z',C.navy,{shade:C.navyS,rimc:'#8E9BD0',sh:['M590 340C600 370 596 400 586 420H640V360Z']});p.line('M556 414C580 402 606 402 628 413',C.brass,5);
    // arm on the mallet (left in the picture)
    p.part(tube([[430,386,68],[388,448,62],[350,506,54]]),C.coat,{shade:C.coatS,sa:.7,sh:[tube([[448,404,40],[406,466,36],[366,524,30]])]});
    p.part(tube([[346,502,52],[318,556,46],[296,602,34]]),C.navy,{shade:C.navyS,rimc:'#8E9BD0',sh:[tube([[360,512,24],[332,566,22],[306,610,18]])]});brass(p,tube([[360,486,60],[346,508,64],[334,530,58]]),{g:[320,480,370,520],sh:['M366 480L390 520L350 560L346 520Z'],li:[tube([[342,480,8],[328,502,9],[318,522,6]])]});brass(p,tube([[312,570,44],[304,586,42]]),{g:[280,560,320,600]});
    p.part('M438 342C398 346 374 376 372 424C396 412 422 412 446 422C440 392 440 366 448 350Z',C.navy,{shade:C.navyS,rimc:'#8E9BD0',sh:['M432 350C420 380 424 402 430 424H450V350Z']});p.line('M374 417C398 405 422 406 444 416',C.brass,5);
    // scarf round the neck
    p.part('M446 330C440 360 462 392 504 394C548 392 566 358 556 326C536 344 470 348 446 330Z',C.red,{shade:C.redS,sh:['M504 394C548 392 566 358 556 326C552 350 520 372 480 372C486 384 494 392 504 394Z'],li:['M456 348C464 366 480 376 496 378C478 380 462 368 456 348Z'],light:'#F2806A'});p.line('M462 352C490 366 530 362 550 344',C.redS,2.4,.8);
    // head
    at(500,232+1.2*w,()=>{cx.scale(1.02,1.02);head(p,FACES[0],{turn:-7,back:()=>H0.back(p),front:()=>{H0.front(p);p.part(tube([[34,-118,20],[52,-104,24],[62,-86,18]]),C.navy,{lw:1.8});at(56,-104,()=>brass(p,'M-4 -16C-16 -12 -14 8 -20 16H20C14 8 16 -12 4 -16Z',{g:[0,-16,0,16],sh:['M4 -18V20H24V-18Z']}),.5);}});},-.045+.012*w2);});
  // hand on the grip, over everything
  body(()=>{p.part('M282 588C262 590 250 604 254 622C260 636 286 642 306 634C318 626 318 606 310 596Z',C.glove,{sh:['M256 622C270 634 300 630 314 612L310 640H258Z']});p.line('M262 606L286 612M260 618L284 624','#160A18',2);});}

/** finish of a figure: one warm light from above left, cool dark toward the ground, a thin light edge all round so it stands off any ground */
export function finish(src,o={}){const W=src.width,H=src.height,mk=()=>{const c=document.createElement('canvas');c.width=W;c.height=H;return c;};const c=mk(),x=c.getContext('2d');x.drawImage(src,0,0);
  let g=x.createLinearGradient(W*.1,H*.2,W*.35,H);g.addColorStop(0,'#FFFFFF');g.addColorStop(1,o.ground||'#8F86B8');x.globalCompositeOperation='multiply';x.fillStyle=g;x.fillRect(0,0,W,H);
  g=x.createRadialGradient(W*.36,H*.12,0,W*.36,H*.12,H*.6);g.addColorStop(0,'rgba(255,226,170,.55)');g.addColorStop(1,'rgba(255,226,170,0)');x.globalCompositeOperation='soft-light';x.fillStyle=g;x.fillRect(0,0,W,H);
  x.globalCompositeOperation='destination-in';x.drawImage(src,0,0);
  if(o.edge){const e=mk(),y=e.getContext('2d'),r=o.edge;for(let i=0;i<24;i++){const a=i/24*6.2832;y.drawImage(src,Math.cos(a)*r,Math.sin(a)*r);}y.globalCompositeOperation='source-in';y.fillStyle=o.edgeColor||'#FFF4DC';y.fillRect(0,0,W,H);x.globalCompositeOperation='destination-over';x.drawImage(e,0,0);}
  return c;}
