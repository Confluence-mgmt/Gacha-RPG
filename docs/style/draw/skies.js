// The sky of each direction: heaps of cloud built from many round puffs, lit from above left, in several depths.
// uK: 0 sky top, 1 sky low, 2 cloud lit, 3 cloud middle, 4 cloud shade, 5 glow
const PUFFS = `
// returns: x light 0..1, y inside
vec3 heap0(vec2 p,float s,float seed,float rough){vec2 q=p/s;float best=-1.;vec3 r=vec3(0);float col=floor(q.x);
 for(int i=-3;i<=3;i++)for(int j=0;j<5;j++){float c=col+float(i);float h0=hash(vec2(c,seed)),h1=hash(vec2(c+31.,seed+float(j)*7.1)),h2=hash(vec2(c+77.,seed+float(j)*3.3));
  float tall=pow(noise(vec2(c*.43,seed*3.7)),1.6)*3.6+.2;float y=float(j)*.62;if(y>tall)continue;float rad=(.95-.13*float(j))*(.62+.55*h1);
  vec2 ctr=vec2(c+.5+(h2-.5)*1.1,-y+(h1-.5)*.4);vec2 d=q-ctr;d+=rough*.10*(vec2(fbm(q*3.+seed),fbm(q*3.+9.+seed))-.5);float l=length(d);if(l<rad){float z=sqrt(rad*rad-l*l);float k=z-ctr.y*.18+h0*.1;if(k>best){best=k;vec3 n=normalize(vec3(d.x,-d.y,z));r=vec3(clamp(dot(n,normalize(vec3(-.45,.80,.40)))*.62+.38,0.,1.),1.,l/rad);}}}
 if(q.y>-.80){float k=smoothstep(-.80,-.10,q.y);r=vec3(mix(r.y>.5?r.x:.8,.80,k),max(r.y,step(-.55,q.y)),.5);}return r;}
// a gap under a puff that sticks out would look like a hole in the paper: it is cloud too
vec3 heap(vec2 p,float s,float seed,float rough){vec3 r=heap0(p,s,seed,rough);if(r.y<.5&&heap0(p-vec2(0,s*.55),s,seed,rough).y>.5)r=vec3(.80,1.,.5);return r;}`;
const SOFT=`
vec2 soft(vec2 p,float s,float seed){vec2 q=p/s;q+=.30*(vec2(fbm(q*1.7+seed),fbm(q*1.7+5.+seed))-.5);vec2 wv=vec2(fbm(q*4.5+seed),fbm(q*4.5+9.+seed))-.5;q+=wv*.16;float W=0.;vec3 N=vec3(0);float in_=0.;float col=floor(q.x);
 for(int i=-2;i<=2;i++)for(int j=0;j<6;j++){float c=col+float(i);float h1=hash(vec2(c+31.,seed+float(j)*7.1)),h2=hash(vec2(c+77.,seed+float(j)*3.3));float tall=pow(noise(vec2(c*.37,seed*3.7)),1.5)*4.2+.3;float y=float(j)*.55;if(y>tall)continue;
  float rad=(1.02-.12*float(j))*(.70+.45*h1);vec2 d=q-vec2(c+.5+(h2-.5)*1.1,-y+(h1-.5)*.4);float l=length(d)/rad;float a=smoothstep(1.,.90,l);in_=max(in_,a);if(l<1.){float z=sqrt(1.-l*l);float w=exp(5.*z*rad)*z;W+=w;N+=w*vec3(d.x/rad,-d.y/rad,z);}}
 float low=smoothstep(-.15,.25,q.y);in_=max(in_,low);vec3 n=normalize(N+vec3(wv*.7,.0)*max(W,.01)+vec3(0,0,1e-3));float li=clamp(dot(n,normalize(vec3(-.50,.80,.25)))*.60+.40,0.,1.);return vec2(mix(li,.32,low*smoothstep(.0,.9,q.y)),in_);}`;
export const SKY = {
  a: SOFT+`vec4 paint(vec2 p){float H=uFull.y;float y=p.y/H;vec3 c=mix(uK[0],uK[1],smoothstep(0.,.62,y));
    vec2 g=(p-vec2(uFull.x*.5,H*(uP.x+.02)))/vec2(uFull.x*.80,H*.20);c=mix(c,uK[5],.80*exp(-dot(g,g)*1.4));
    float str=fbm(vec2(p.x/uFull.x*2.2,p.y/H*26.)+3.);c=mix(c,uK[2],.28*smoothstep(.52,.75,str)*smoothstep(.02,.25,y)*exp(-dot(g,g)*.6));
    vec2 sc=floor(p/27.);float st=hash(sc);vec2 sp=fract(p/27.)-.5-.7*(vec2(hash(sc+3.),hash(sc+9.))-.5);c+=step(.93,st)*smoothstep(.055,.0,length(sp))*.8*smoothstep(.42,.05,y);
    for(int i=0;i<6;i++){float f=float(i);float base=H*(uP.x+uP.y*f);float s=uFull.x*(.045+.030*f);vec2 r=soft(p-vec2(f*91.,base),s,3.+f*11.);float hz=1.-f/5.;
     vec3 k=mix(uK[4],uK[3],smoothstep(.12,.55,r.x));k=mix(k,uK[2],smoothstep(.58,.92,r.x));k=mix(k,mix(uK[1],uK[5],.35),.22+hz*.5);k=mix(k,uK[4]*.8,smoothstep(.4,3.5,(p.y-base)/s)*.7);c=mix(c,k,r.y);}
    c*=.965+.07*fbm(p*.02);return vec4(c,1);}`,
  b: PUFFS+`float ln(float d,float w){return smoothstep(w,w-1.2,abs(d));}
   vec4 paint(vec2 p){float H=uFull.y;float y=p.y/H;float gr=fbm(p*.30),wa=fbm(p*.0055+2.);vec3 c=mix(uK[0],uK[1],smoothstep(.0,.70,y+(wa-.5)*.35));c=mix(c,uK[5],smoothstep(.42,.70,wa)*.55);
    // chart: great circles and wind lines from one rose
    vec2 o=p-vec2(uFull.x*.5,H*uP.z);float r=length(o);float a=atan(o.y,o.x);float ink=0.;ink=max(ink,.55*ln(r-uFull.x*.40,1.8));ink=max(ink,.55*ln(r-uFull.x*.415,1.6));ink=max(ink,.40*ln(r-uFull.x*.62,1.6));ink=max(ink,.32*ln(r-uFull.x*.86,1.6));
    float k=PI/16.;float am=(mod(a+k*.5,k)-k*.5)*r;ink=max(ink,.26*ln(am,1.5)*step(uFull.x*.415,r));float k2=PI/90.;float a2=(mod(a+k2*.5,k2)-k2*.5)*r;ink=max(ink,.6*ln(a2,1.8)*step(uFull.x*.40,r)*step(r,uFull.x*.415));
    c=mix(c,uK[4],ink*.55);
    for(int i=0;i<5;i++){float f=float(i);float base=H*(uP.x+uP.y*f);float s=uFull.x*(.055+.026*f);vec2 w=p-vec2(0,base)+2.*vec2(noise(p*.03),noise(p*.03+7.));vec3 h=heap(w,s,5.+f*13.,.35);float e=0.;for(int j=0;j<4;j++){vec2 d=vec2(j==0?2.2:j==1?-2.2:0.,j==2?2.2:j==3?-2.2:0.);vec3 t=heap(w+d,s,5.+f*13.,.35);e=max(e,max(step(.5,abs(t.y-h.y)),.20*step(.12,abs(t.x-h.x))));}
     vec3 q=mix(uK[3],uK[2],smoothstep(.25,.62,h.x+(wa-.5)*.2));float ht=smoothstep(.42,.12,h.x)*step(.5,h.y)*smoothstep(2.6,.3,(p.y-base)/s);float hp=abs(fract((p.x*.3+p.y)/8.)-.5)*2.;q=mix(q,uK[4],.30*ht*smoothstep(.55,.80,hp));q=mix(q,uK[1],smoothstep(.5,3.5,(p.y-base)/s)*.5);
     c=mix(c,q,h.y);c=mix(c,uK[4],e*(.30+.12*f)*smoothstep(3.,.0,(p.y-base)/s));}
    c*=.955+.09*gr;return vec4(c,1);}`,
  c: PUFFS+`vec4 paint(vec2 p){float H=uFull.y;vec2 o=p-vec2(uFull.x*.5,H*uP.z);float r=length(o),a=atan(o.y,o.x);float k=PI/14.;float st=step(.5,fract(a/(2.*k)+.25));
    vec3 c=mix(uK[0],uK[1],st);vec2 hd=mat2(.8,.6,-.6,.8)*p/13.;float dt=length(fract(hd)-.5);c=mix(c,uK[1],step(dt,.60*smoothstep(uFull.x*.95,uFull.x*.35,r)));float sun=uFull.x*.36;c=mix(c,uK[2],step(r,sun+16.));c=mix(c,uK[5],step(r,sun));
    for(int i=0;i<4;i++){float f=float(i);float base=H*(uP.x+uP.y*f);float s=uFull.x*(.075+.036*f);vec2 w=p-vec2(0,base);vec3 h=heap(w,s,8.+f*17.,0.);float e=0.,sil=0.;for(int j=0;j<8;j++){float an=float(j)*.7854;vec3 t=heap(w+vec2(cos(an),sin(an))*4.5,s,8.+f*17.,0.);sil=max(sil,step(.5,abs(t.y-h.y)));e=max(e,step(.30,abs(t.x-h.x)));}
     vec3 q=mix(uK[3],uK[2],step(.46,h.x));float dd=smoothstep(.80,.40,h.x);q=mix(q,uK[3],step(dt,.62*dd)*step(.46,h.x));q=mix(q,uK[1],step(1.1,(p.y-base)/s)*step(dt,.7*smoothstep(1.,3.,(p.y-base)/s)));c=mix(c,q,h.y);c=mix(c,uK[4],max(sil,0.));}
    return vec4(c,1);}`,
};
