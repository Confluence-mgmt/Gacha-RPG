// Places, the boss and the floating islands. Same formulas in every direction, finished in its own way.
const COLS = `
float slab(vec2 q,out float e){vec2 g=q;float row=floor(g.y);g.x+=.5*mod(row,2.);vec2 c=fract(g)-.5;e=min(.5-abs(c.x),.5-abs(c.y));return hash(floor(g)+7.);}
`;
export const PLACES = {
  // the deck of the bell tower: round floor with inlaid rings, two pillars, an arch, the great bell above, sky behind
  deck: { q:{steps:170,step:.85,far:40,eps:.002,sh:40,shmax:8,aos:3}, edge:1.6, cam:{ro:[0,1.75,9.6],ta:[0,1.17,0],zoom:2.5}, glsl: COLS+`vec2 map(vec3 p){R=vec2(1e3,0.);
    float r=length(p.xz);{float a=atan(p.z,p.x);float d=cyl(p-vec3(0,-.5,0),4.7,.5,.04);d+=.010*smoothstep(.022,.0,abs(fract(a*24./6.2831853)-.5)*r*.26)*step(1.9,r)+.010*smoothstep(.02,.0,abs(r-3.1));U(d*.9,11.)}
    U(cyl(p-vec3(0,.05,0),1.72,.09,.03),11.)U(tor(p-vec3(0,.135,0),1.62,.03),1.)U(tor(p-vec3(0,.012,0),3.9,.045),1.)U(tor(p-vec3(0,.012,0),2.25,.03),1.)
    {float a=atan(p.z,p.x);float k=6.2831853/12.;float am=mod(a,k)-k*.5;vec2 c=vec2(r*cos(am),r*sin(am));U(ext(max(abs(c.y)*2.2+abs(c.x-3.05)*.62-.36,-1.),p.y-.005,.018,.006),1.)}
    vec3 q=vec3(abs(p.x),p.yz);
    for(int i=0;i<2;i++){vec3 c=q-(i==0?vec3(1.83,0,-2.2):vec3(2.62,0,-4.6));float a=atan(c.z,c.x);float fl=.022*cos(a*12.);U((cyl(c-vec3(0,2.9,0),.30-.010*c.y,3.,.02)+fl)*.8,11.)U(box(c-vec3(0,.16,0),vec3(.46,.17,.46),.04),11.)U(tor(c-vec3(0,.42,0),.34,.075),1.)U(tor(c-vec3(0,4.35,0),.31,.06),1.)U(box(c-vec3(0,4.66,0),vec3(.46,.20,.46),.05),11.)U(tor(c-vec3(0,2.1,0),.32,.045),1.)}
    // arch
    {vec2 a=p.xy-vec2(0,4.7);float d=abs(length(a)-1.86)-.30;d=max(d,-a.y-.1);U(ext(d,p.z+2.2,.44,.04),11.)U(ext(max(abs(length(a)-1.60)-.045,-a.y-.1),p.z+1.74,.07,.03),1.)float an=atan(a.y,a.x);float k=PI/13.;float am=(mod(an,k)-k*.5)*length(a);U(ext(max(max(abs(length(a)-1.86)-.26,-(abs(am)-.012)),-a.y),p.z+1.77,.03,.012),11.)}
    // rail between the pillars at the far edge
    {float d=abs(length(p.xz)-4.35);vec2 w=vec2(d,p.y-.62);if(p.z<-1.4){U(length(w)-.07,1.)U(length(vec2(d,p.y-.12))-.06,1.)float a=atan(p.z,p.x);float k=6.2831853/60.;float am=(mod(a,k)-k*.5)*r;U(max(length(vec2(am,d))-.035,abs(p.y-.35)-.30),18.)}}
    // the great bell and its beam
    U(box(p-vec3(0,6.05,-2.2),vec3(1.9,.15,.2),.03),4.)U(bell(p-vec3(0,5.0,-2.2),.86),1.)U(tor(p-vec3(0,4.37,-2.2),.79,.045),9.)U(tor(p-vec3(0,4.57,-2.2),.63,.024),9.)U(tor(p-vec3(0,5.28,-2.2),.475,.022),9.)U(sph(p-vec3(0,4.22,-2.2),.12),18.)
    // smaller bells, left and right, and a brazier on each side
    {vec3 b=q-vec3(1.22,4.95,-2.2);U(cap(b,vec3(0,1.0,0),vec3(0,.35,0),.02),18.)U(bell(b,.27),1.)U(tor(b-vec3(0,-.20,0),.247,.018),9.)}
    {vec3 b=q-vec3(1.95,0,.2);U(cyl(b-vec3(0,.5,0),.05,.5,.01),18.)U(cyl(b-vec3(0,.06,0),.26,.05,.02),1.)U(max(sph(b-vec3(0,1.28,0),.34),b.y-1.28)*.9,1.)U(tor(b-vec3(0,1.28,0),.34,.04),9.)U(ell(b-vec3(0,1.30,0),vec3(.29,.10,.29)),21.)}
    if(uStyle==2){float x=p.x;for(int i=0;i<2;i++){float z=i==0?-1.6:1.9;float w=i==0?1.7:2.6;float y=(i==0?3.9:4.55)+.42*(x*x/(w*w))-.42;U(length(vec2(p.y-y,p.z-z))-.018,19.)float k=.44;float c=floor(x/k);float lx=x-(c+.5)*k;float yy=y;float d=max(max(abs(lx)*1.7+(yy-p.y)*.9-.36,p.y-yy),abs(p.z-z)-.012);float m=mod(c+20.,4.);if(abs(x)<w)U(d*.5,m<.5?7.:m<1.5?9.:m<2.5?20.:19.)}}
    return R;}
   void surf(inout M m,int id,vec3 p,vec3 n){float g=fbm3(p*3.);if(id==11){m.a*=.55+.75*g;float h=0.;if(n.y>.8&&length(p.xz)<4.7){float e;float a=atan(p.z,p.x);float s=slab(vec2(a*24./6.2831853,length(p.xz)*1.6),e);m.a*=.78+.44*s;}if(uStyle==0)m.a=mix(m.a,m.a*vec3(1.5,.85,.55),.5*smoothstep(2.6,.4,length(vec3(abs(p.x)-1.95,p.y-1.4,p.z-.2))));}
     if(uStyle==0&&(id==1||id==9)){float v=smoothstep(.45,.70,g+.12*smoothstep(-.2,-.9,n.y));m.a=mix(m.a,vec3(.09,.36,.31),v*.85);m.m=mix(m.m,.05,v);m.r=mix(m.r,.8,v);}}` },

  // the ground of the fight: a calm yard of worn slabs, broken bells far behind. Quieter than any figure on it
  yard: { q:{steps:200,step:.8,far:60,eps:.003,sh:36,shmax:8,aos:4}, edge:3, cam:{ro:[0,5.4,15.5],ta:[0,2.75,0],zoom:2.55}, glsl: COLS+`
    float hill(vec2 q){return .16*fbm(q*.55)+.9*smoothstep(-4.5,-10.,q.y)*fbm(q*.35+4.);}
    vec2 map(vec3 p){R=vec2(1e3,0.);
    float ed=length(vec2(max(abs(p.x)-9.,0.),max(-p.z-10.,0.)));float h=hill(p.xz);U((p.y-h+ed*ed*.8)*.7,11.)
    // stones along the back edge and at the sides
    for(int i=0;i<7;i++){float f=float(i);vec3 c=vec3(-7.6+f*2.55+sin(f*4.1)*.6,.18,-7.4-1.4*sin(f*2.3));vec3 q=p-c;q.y-=hill(c.xz)*.8;q.xz=rot(f)*q.xz;q.xy=rot(.2*sin(f*3.))*q.xy;float s=.55+.5*hash(vec2(f,3.));float d=box(q,vec3(s,.9*s+.5*hash(vec2(f,9.)),s*.8),.12);d=max(d,dot(q,normalize(vec3(.6,.7,.35)))-s*.95);d=max(d,dot(q,normalize(vec3(-.7,.5,.3)))-s*.9);U(d*.9,11.)}
    // a fallen bell, half in the ground, and a leaning one
    {vec3 q=p-vec3(4.6,1.05,-6.2);q.xy=rot(.62)*q.xy;q.yz=rot(-.25)*q.yz;U(bell(q,1.65),1.)U(tor(q-vec3(0,-1.22,0),1.52,.09),1.)U(tor(q-vec3(0,.5,0),.93,.05),1.)}
    {vec3 q=p-vec3(-5.4,1.4,-8.);q.xy=rot(-.35)*q.xy;U(bell(q,2.1),1.)U(tor(q-vec3(0,-1.58,0),1.95,.10),1.)}
    // broken posts of the old bell frame
    for(int i=0;i<3;i++){float f=float(i);vec3 q=p-vec3(-1.6+f*2.2,1.7+.5*sin(f*7.),-8.6);q.xy=rot(.12*sin(f*5.))*q.xy;U(box(q,vec3(.22,2.3-.5*f,.22),.03),4.)if(i==1)U(box(q-vec3(.4,1.3,0),vec3(2.2,.20,.16),.03),4.)}
    return R;}
   void surf(inout M m,int id,vec3 p,vec3 n){float g=fbm3(p*1.6);if(id==11){m.a*=.62+.7*g;if(n.y>.7){vec2 q=p.xz*vec2(.52,.62)+.10*vec2(noise(p.xz*2.),noise(p.zx*2.));float e;float s=slab(q,e);float k=smoothstep(.0,.035,e);m.a*=mix(.55,.86+.26*s,k);float bald=smoothstep(.42,.62,fbm(p.xz*.35+9.));m.a=mix(m.a,m.a*vec3(.80,.95,.70),bald*.5);}}
     if(id==1&&uStyle==0){float v=smoothstep(.35,.62,g);m.a=mix(m.a*.75,vec3(.08,.27,.24),v*.9);m.m=mix(.8,.05,v);m.r=mix(.45,.85,v);}}` },

  // a floating island with a small house and a tower on it. uP.x: which one
  island: { q:{steps:140,step:.7,far:20,eps:.002,sh:26,shmax:4,aos:2}, cam:{ro:[0,2.1,8],ta:[0,-.25,0],zoom:6.2}, line:2, glsl:`vec2 map(vec3 p){R=vec2(1e3,0.);float s=uP.x;
    vec2 w=p.xz*vec2(.80,1.25);float r=length(w);float an=atan(w.y,w.x);float ed=.92+.10*sin(an*3.+s)+.05*sin(an*7.+s*2.);
    float top=p.y-.10-.06*fbm(p.xz*4.+s);float un=-p.y-.02-1.05*pow(max(1.-r/ed,0.),.75)*(.75+.55*fbm(vec2(an*2.5+s,r*2.)))+.0;U(max(max(top,un),r-ed)*.55,11.)U(max(max(top-.04,-p.y+.03),r-ed-.02)*.6,22.)
    if(s<1.5){vec3 q=p-vec3(.10,.45,0);U(box(q,vec3(.17,.36,.17),.01),10.)U(max(max(abs(q.x),abs(q.z))*.8+(q.y-.36)*.55-.19,-(q.y-.34))*.8,17.)U(box(q-vec3(-.36,-.18,.05),vec3(.20,.14,.16),.01),10.)U(max(max(abs(q.z-.05)*.75+(q.y+.04)*.7-.15,abs(q.x+.36)-.24),-q.y-.06)*.8,17.)U(ext(box2(q.xy-vec2(0,.12),vec2(.05,.09),.04),q.z-.17,.02,.0),25.)}
    else{vec3 q=p-vec3(-.05,.55,0);for(int i=0;i<2;i++)U(box(q-vec3(i==0?-.26:.26,-.05,0),vec3(.05,.45,.06),.01),4.)U(box(q-vec3(0,.38,0),vec3(.38,.05,.08),.01),4.)U(bell(q-vec3(0,.12,0),.24),1.)}
    for(int i=0;i<5;i++){float f=float(i)*2.3+s;vec3 c=vec3(cos(f)*.72,.26,sin(f)*.34);U((sph(p-c-vec3(0,.10,0),.13)+.03*sin(p.x*40.)*sin(p.y*40.)*sin(p.z*40.)),22.)U(cap(p,c-vec3(0,.2,0),c,.02),4.)}
    return R;}void surf(inout M m,int id,vec3 p,vec3 n){float g=fbm3(p*6.);if(id==11){m.a*=.5+.9*g;m.a*=mix(.75,1.15,smoothstep(-.8,.1,p.y));}if(id==22)m.a*=.65+.7*g;}` },

  // the giant of the old foundry: rock, a furnace for a chest, a cracked bell for a helmet
  giant: { q:{steps:190,step:.72,far:24,eps:.0022,sh:40,shmax:5,aos:2.4}, cam:{ro:[1.2,1.5,12],ta:[-.06,.02,0],zoom:6.0}, line:4, edge:1.4, glsl:`
    float rock(vec3 p,vec3 s,float k){vec3 q=p/s;float d=length(q)-1.;for(int i=0;i<9;i++){float f=float(i)+k*13.7;vec3 n=normalize(vec3(sin(f*2.1),cos(f*1.3)*.9,sin(f*3.7+1.)));d=max(d,dot(q,n)-.80-.08*sin(f*5.));}return d*min(s.x,min(s.y,s.z));}
    vec2 map(vec3 p){R=vec2(1e3,0.);
    p.y+=.02*sin(uT*6.2831853);vec3 o=p;
    // trunk, leaning toward the party (right)
    vec3 b=p-vec3(-.25,.05,0);b.xy=rot(.16)*b.xy;b.xz=rot(-.50)*b.xz;
    float fur=ext(max(box2(b.xy-vec2(.0,-.10),vec2(.33,.36),.30),-(b.y+.42)),b.z-.66,.42,.03);
    float t=rock(b-vec3(0,.12,0),vec3(1.02,.90,.80),1.7);t=smax(t,-fur,.03);U(t,11.)U(rock(b-vec3(0,-.72,0),vec3(.66,.42,.56),2.),11.)
    // furnace: ring, bars, fire
    {vec2 q=b.xy-vec2(0,-.10);float f=box2(q,vec2(.33,.36),.30);U(ext(abs(f-.03)-.055,b.z-.70,.09,.03),1.)for(int i=-1;i<=1;i++)U(max(cyl(b-vec3(float(i)*.17,-.1,.74),.028,.40,.01),f),18.)U(max(ell(b-vec3(0,-.14,.32),vec3(.40,.40,.22)),-10.),21.)}
    // shoulders and arms. near arm forward, on its knuckles
    U(rock(b-vec3(1.02,.66,.20),vec3(.60,.52,.56),3.),11.)U(rock(b-vec3(-.98,.70,-.05),vec3(.64,.56,.58),4.),11.)
    {vec3 a=b-vec3(1.34,.0,.40);a.xy=rot(.10)*a.xy;U(rock(a,vec3(.30,.44,.32),5.),11.)U(tor(a-vec3(.0,-.36,0),.29,.075),1.)U(rock(a-vec3(.05,-.72,.03),vec3(.42,.46,.42),6.),11.)U(rock(a-vec3(.10,-1.12,.10),vec3(.44,.26,.42),7.),11.)}
    {vec3 a=b-vec3(-1.40,.06,.15);a.xy=rot(-.18)*a.xy;U(rock(a,vec3(.30,.44,.32),8.),11.)U(tor(a-vec3(.0,-.36,0),.29,.075),1.)U(rock(a-vec3(-.02,-.74,.03),vec3(.44,.46,.42),9.),11.)U(rock(a-vec3(.02,-1.14,.12),vec3(.46,.26,.42),10.),11.)}
    // legs
    {U(rock(o-vec3(.16,-1.10,.28),vec3(.40,.34,.42),11.),11.)U(rock(o-vec3(-.72,-1.10,.05),vec3(.42,.34,.42),12.),11.)U(rock(o-vec3(.24,-1.34,.40),vec3(.46,.17,.50),13.),11.)U(rock(o-vec3(-.76,-1.34,.15),vec3(.48,.17,.50),14.),11.)}
    // head under a cracked bell
    {vec3 h=(b-vec3(.14,.86,.56))/.80;U(rock(h-vec3(0,-.06,.03),vec3(.36,.36,.36),15.)*.8,18.)float sx=abs(h.x);vec3 e=vec3(sx,h.yz)-vec3(.140,-.12,.35);e.xy=rot(-.42)*e.xy;U(box(e,vec3(.115,.050,.08),.012)*.8,21.)
     vec3 l=h-vec3(-.02,.50,-.06);l.xy=rot(.12)*l.xy;l.yz=rot(-.16)*l.yz;l.y-=.02;float bl=bell(l,.56);float cr=abs(l.x-.18+.06*sin(l.y*19.)+.03*sin(l.y*47.))-.030*smoothstep(.35,-.5,l.y);bl=max(bl,-max(cr,-l.z));U(bl*.8,1.)U(.8*max(tor(l-vec3(0,-.42,0),.52,.045),-max(cr-.02,-l.z)),9.)U(.8*tor((l-vec3(0,.49,0)).yzx,.10,.035),1.)}
    // two chimneys on the back
    {vec3 c=b-vec3(-.46,1.12,-.42);c.xy=rot(.22)*c.xy;U(max(cyl(c,.15,.46,.02),-cyl(c-vec3(0,.3,0),.10,.4,.0)),18.)U(tor(c-vec3(0,.42,0),.16,.035),1.)U(tor(c-vec3(0,.05,0),.16,.03),1.)}
    {vec3 c=b-vec3(-.90,1.10,-.35);c.xy=rot(.34)*c.xy;U(max(cyl(c,.12,.34,.02),-cyl(c-vec3(0,.3,0),.08,.3,.0)),18.)U(tor(c-vec3(0,.30,0),.13,.03),1.)}
    return R;}
   void surf(inout M m,int id,vec3 p,vec3 n){float g=fbm3(p*4.);if(id==11){if(uStyle==0){m.a=vec3(.115,.092,.088)*(.45+1.1*g);m.r=.62;}else{m.a=uStyle==1?vec3(.40,.31,.30):vec3(.42,.17,.30);m.a*=.8+.4*g;}
      float v=abs(noise3(p*3.1+2.)-.5)+abs(noise3(p*6.3)-.5)*.5;float c=smoothstep(.075,.015,v)*smoothstep(1.7,-.3,p.y+.5*noise3(p*2.));m.a=mix(m.a,vec3(1.,.35,.06),c);m.e+=vec3(2.6,.62,.08)*c*(uStyle==0?1.:.45);
      float d=length(p-vec3(.15,-.05,.75));if(uStyle==0)m.e+=m.a*vec3(1.5,.45,.10)*1.8*smoothstep(1.0,.25,d);}
     if(id==21){float w=noise3(p*7.+vec3(0,-uT*3.,0));m.e*=.55+.9*w;if(uStyle!=0){m.a=mix(vec3(.95,.30,.05),vec3(1.,.80,.25),w);m.e=m.a*.5;}}
     if(uStyle==0&&(id==1||id==9)){float v=smoothstep(.42,.66,g);m.a=mix(m.a,vec3(.09,.34,.30),v*.8);m.m=mix(m.m,.05,v);m.r=mix(m.r,.8,v);}}` },
};
