// Every small thing on the two screens, as formulas. All ours. One family: same light, same camera, same materials.
const I = (glsl, o={}) => ({ glsl:`vec2 map(vec3 p){R=vec2(1e3,0.);${glsl}return R;}` + (o.surf||''), ...o });
// frequent words
const swordAt = (len,id='3.') => `{float w=.13*(1.-smoothstep(${(len-.35).toFixed(2)},${len.toFixed(2)},q.y));float d=max(abs(q.x)*.9+abs(q.z)*1.9-w,-(q.y));d=max(d,q.y-${len.toFixed(2)});U(d*.45,${id})U(box(q-vec3(0,.0,0),vec3(.30,.055,.08),.03),1.)U(cap(q,vec3(0,-.05,0),vec3(0,-.36,0),.05),5.)U(sph(q-vec3(0,-.42,0),.09),9.)}`;
export const PIECES = {
  // --- tabs of the island -----------------------------------------------------------------------------------------
  guild: I(`p.xz=rot(-.55)*p.xz;p.y+=.1;U(box(p-vec3(0,-.62,0),vec3(.86,.10,.62),.03),11.)U(box(p-vec3(0,-.22,0),vec3(.62,.34,.42),.02),10.)
    {vec3 q=p-vec3(0,.16,0);float d=max(abs(q.z)*.72+q.y*.70-.42,abs(q.x)-.76);d=max(d,-q.y-.04);U(d*.9,17.)}
    for(int i=-1;i<=1;i++)U(box(p-vec3(float(i)*.58,-.2,.43),vec3(.05,.36,.04),.01),4.)U(box(p-vec3(0,.08,.43),vec3(.62,.04,.04),.01),4.)
    U(ext(max(box2(p.xy-vec2(0,-.36),vec2(.15,.20),.12),-1.),p.z-.44,.03,.01),4.)U(ext(box2(p.xy-vec2(-.33,-.18),vec2(.10,.12),.03),p.z-.43,.02,.01),25.)U(ext(box2(p.xy-vec2(.33,-.18),vec2(.10,.12),.03),p.z-.43,.02,.01),25.)
    U(cap(p,vec3(0,.6,0),vec3(0,1.02,0),.025),4.)U(box(p-vec3(.2,.88+.03*sin(p.x*9.),0),vec3(.2,.13,.015),.01),7.)`),
  equip: I(`{vec3 q=p-vec3(.10,-.02,-.12);q.xy=rot(.0)*q.xy;float s=max(length(q.xy*vec2(1.,.86)-vec2(0,.12))-.66,abs(q.x)+q.y*.0-.62);s=max(s,-(q.y*.8+abs(q.x)*.62+.62)*.9*-1.*-1.);
    float d2=max(abs(q.x)-.58,max(q.y-.62,-(q.y+.86)+abs(q.x)*.9));d2=max(d2,length(q.xy-vec2(0,.35))-1.12);float z=q.z+dot(q.xy,q.xy)*.22;U(ext(d2,z,.06,.03),1.)U(ext(d2+.10,z-.05,.05,.02),14.)U(ext(abs(q.x)-.05,z-.09,.035,.01)+max(d2+.10,0.),1.)U(sph(q-vec3(0,.05,.03),.17),9.)}
    {vec3 q=p-vec3(-.46,-.46,.34);q.xy=rot(.72)*q.xy;${swordAt(1.30)}}`),
  home: I(`p.y+=.02;U(box(p-vec3(0,-.80,0),vec3(.66,.09,.50),.03),11.)for(int i=0;i<4;i++){float a=float(i);vec3 c=vec3(mod(a,2.)*2.-1.,0,floor(a/2.)*2.-1.);U(box(p-vec3(c.x*.48,-.22,c.z*.34),vec3(.075,.52,.075),.02),4.)}
    {vec3 q=p-vec3(0,.34,0);float d=max(max(abs(q.x)*.66,abs(q.z)*.86)+q.y*.72-.47,-q.y);d=max(d,q.y-.62);U(d*.8,17.)U(box(q-vec3(0,.0,0),vec3(.70,.05,.54),.02),1.)U(sph(q-vec3(0,.68,0),.075),9.)}
    U(cap(p,vec3(0,.3,0),vec3(0,.12,0),.05),18.)U(bell(p-vec3(0,-.20,0),.42),1.)U(tor(p-vec3(0,-.46,0),.375,.035),9.)U(sph(p-vec3(0,-.56,0),.085),18.)`),
  units: I(`// three fighters shoulder to shoulder: hooded, helmeted, bare headed
    for(int i=0;i<3;i++){vec3 q=p-(i==0?vec3(0,-.10,.42):i==1?vec3(-.50,.10,-.25):vec3(.50,.10,-.25));float k=i==0?1.:.86;q/=k;
     U(k*smax(ell(q-vec3(0,-.86,0),vec3(.60,.62,.36)),-q.y-.86,.03),i==0?14.:i==1?7.:8.)U(k*tor((q-vec3(0,-.36,0))*vec3(1,1,1.2),.24,.075),i==0?9.:3.)
     U(k*ell(q-vec3(0,.10,0),vec3(.32,.36,.33)),i==0?3.:12.)
     if(i==0){U(k*max(max(ell(q-vec3(0,.10,.02),vec3(.36,.40,.36)),-ell(q-vec3(0,.10,.02),vec3(.33,.37,.34))),-1.),3.)U(k*max(box(q-vec3(0,.10,.30),vec3(.25,.035,.10),.02),-1.),18.)U(k*max(box(q-vec3(0,-.10,.32),vec3(.018,.14,.06),.01),-1.),18.)U(k*max(abs(length(q.yz-vec2(.12,0))-.47)-.05,max(abs(q.x)-.045,-q.y+.12)),7.)}
     if(i==1){U(k*max(ell(q-vec3(0,.16,-.05),vec3(.42,.48,.42)),-(ell(q-vec3(0,.06,.32),vec3(.27,.31,.30)))),7.)}
     if(i==2){U(k*max(ell(q-vec3(0,.18,-.05),vec3(.38,.38,.38)),-(ell(q-vec3(0,.0,.34),vec3(.29,.33,.30)))),4.)}
     if(i>0){float sx=abs(q.x);U(k*ell(vec3(sx,q.yz)-vec3(.11,.08,.30),vec3(.035,.06,.03)),18.)}}`),
  summon: I(`{vec3 q=p-vec3(0,.12,0);q.xz=rot(.4)*q.xz;float a=atan(q.z,q.x);float k=PI/3.;float am=mod(a+k*.5,k)-k*.5;float r=length(q.xz)*cos(am);float d=max(r*.93+abs(q.y+.05)*.36-.44,r-.36);U(max(d,abs(q.y)-1.0)*.8,6.)}
    for(int i=0;i<4;i++){float a=float(i)*1.7+.5;vec3 c=vec3(cos(a)*.52,-.36-.05*float(i),sin(a)*.40);vec3 q=p-c;q.xy=rot(-cos(a)*.42)*q.xy;float r=max(abs(q.x)*.87+abs(q.z)*.5,abs(q.z));U(max(r-.15,r+abs(q.y)*.40-.21)*.8,i==1?15.:6.)}
    U(cyl(p-vec3(0,-.76,0),.72,.10,.04),11.)U(tor(p-vec3(0,-.66,0),.70,.055),1.)U(cyl(p-vec3(0,-.92,0),.84,.07,.03),1.)`),
  // --- top bar and the right side -----------------------------------------------------------------------------------
  energy: I(`p.xy=rot(-.12)*p.xy;{float d=min(tri(p.xy,vec2(.30,.95),vec2(-.58,-.12),vec2(.10,-.05)),tri(p.xy,vec2(-.26,-.95),vec2(.58,.18),vec2(-.10,.08)));U(ext(d-.05,p.z,.15,.10),9.)U(ext(d+.055,p.z-.12,.09,.05),21.)}`),
  gem: I(`{vec3 q=p;q.xz=rot(.35)*q.xz;float a=atan(q.z,q.x);float k=PI/4.;float am=mod(a+k*.5,k)-k*.5;float r=length(q.xz)*cos(am);float d=max(max(r*.62+q.y*.78-.60,r-.74),max(q.y-.46,r*.80-q.y*.55-.52));U(d,6.)}`,{cam:{ro:[0,2.6,6.4],ta:[0,-.1,0],zoom:6.9}}),
  mail: I(`p.xz=rot(-.28)*p.xz;p.xy=rot(.08)*p.xy;U(box(p,vec3(.88,.60,.10),.05),10.)U(ext(abs(tri(p.xy,vec2(-.86,.58),vec2(.86,.58),vec2(0,-.16)))-.028,p.z-.11,.02,.01),4.)U(ext(max(tri(p.xy,vec2(-.82,.56),vec2(.82,.56),vec2(0,-.10)),-1.),p.z-.09,.025,.02),16.)
    U(cylz(p-vec3(0,-.10,.13),.24,.06,.04),7.)U(ext(star5(p.xy-vec2(0,-.10),.14,.45),p.z-.20,.02,.01),9.)`),
  missions: I(`p.xz=rot(-.25)*p.xz;U(box(p-vec3(0,0,-.05),vec3(.62,.84,.07),.05),4.)U(box(p-vec3(0,-.03,.03),vec3(.52,.70,.03),.02),10.)U(box(p-vec3(0,.80,.05),vec3(.26,.11,.08),.04),1.)U(torz(p-vec3(0,.94,.03),.09,.03),1.)
    for(int i=0;i<3;i++){float y=.40-float(i)*.42;U(box(p-vec3(.14,y,.075),vec3(.26,.045,.012),.01),18.)U(box(p-vec3(-.32,y,.075),vec3(.11,.11,.02),.02),i<2?8.:3.)
     if(i<2){float d=min(seg2(p.xy-vec2(-.32,y),vec2(-.07,.02),vec2(-.02,-.06)),seg2(p.xy-vec2(-.32,y),vec2(-.02,-.06),vec2(.13,.13)))-.028;U(ext(d,p.z-.10,.025,.01),19.)}}`),
  news: I(`p.xz=rot(.45)*p.xz;p.xy=rot(.22)*p.xy;{vec3 q=p-vec3(.0,.05,0);float x=clamp((q.x+.5)/1.1,0.,1.);float r=.20+.50*x*x;float d=max(abs(length(q.yz)-r)-.045,abs(q.x-.05)-.55);U(d*.7,7.)U(torx(q-vec3(.60,0,0),.70,.055),9.)U(cylx(q-vec3(-.58,0,0),.23,.12,.04),1.)U(sph(q-vec3(.42,0,0),.16),9.)U(cap(q,vec3(-.42,-.2,0),vec3(-.52,-.72,0),.075),4.)}`),
  menu: I(`for(int i=-1;i<=1;i++){float y=float(i)*.48;U(cap(p,vec3(-.62,y,0),vec3(.62,y,0),.15),1.)U(sph(p-vec3(-.62+.62*float(i+1),y,.10),.20),9.)}`),
  // --- ways in ------------------------------------------------------------------------------------------------------
  raid: I(`// a horned skull under crossed blades: a boss that several hunt
    {vec3 q=p-vec3(-.62,-.62,-.32);q.xy=rot(.78)*q.xy;${swordAt(1.30)}}{vec3 q=p-vec3(.62,-.62,-.32);q.xy=rot(-.78)*q.xy;${swordAt(1.30)}}
    {vec3 q=p-vec3(0,.0,.08);float d=ell(q-vec3(0,.12,0),vec3(.42,.40,.42));d=smin(d,box(q-vec3(0,-.26,.12),vec3(.22,.20,.20),.08),.18);float sx=abs(q.x);
     d=smax(d,-ell(vec3(sx,q.yz)-vec3(.17,.05,.38),vec3(.125,.105,.18)),.04);d=smax(d,-ell(q-vec3(0,-.12,.40),vec3(.05,.08,.12)),.03);d=max(d,-(box(vec3(mod(q.x+.055,.11)-.055,q.y+.42,q.z-.3),vec3(.012,.09,.2),.0)));U(d*.8,16.)
     U(sph(vec3(sx,q.yz)-vec3(.17,.05,.27),.055),21.)
     vec3 h=vec3(sx,q.yz)-vec3(.34,.30,0);U(cone(h,vec3(0),vec3(.34,.12,.02),.13,.10),18.)U(cone(h,vec3(.34,.12,.02),vec3(.46,.52,.06),.10,.012),18.)U(torx(h.xyz-vec3(.05,.02,0),.115,.03),9.)}`,{line:3,cam:{ro:[0,1.1,7],ta:[0,.02,0],zoom:4.6}}),
  arena: I(`// a cup with laurels
    {float y=p.y;float t=clamp((y+.10)/.80,0.,1.);float r=.16+.36*pow(t,.55);float o=length(p.xz)-r;U(max(max(o,-(o+.06)*step(.25,t)),max(-.10-y,y-.70))*.75,9.)U(tor(p-vec3(0,.70,0),.50,.045),9.)U(cyl(p-vec3(0,-.24,0),.075,.18,.02),9.)U(sph(p-vec3(0,-.20,0),.12),7.)U(cyl(p-vec3(0,-.46,0),.30,.06,.03),9.)U(cyl(p-vec3(0,-.62,0),.40,.11,.03),4.)U(box(p-vec3(0,-.62,.39),vec3(.17,.06,.03),.01),1.)
     vec3 h=vec3(abs(p.x),p.yz)-vec3(.52,.36,0);U(max(torz(h,.21,.05),-h.x-.04),9.)}
    U(ext(star5(p.xy-vec2(0,.34),.20,.45),p.z-.49,.05,.02),7.)
    for(int i=0;i<5;i++){float a=-1.15+float(i)*.42;vec3 q=vec3(abs(p.x),p.yz)-vec3(cos(a)*.86,sin(a)*.80+.06,-.12);q.xy=rot(a+.75)*q.xy;U(ell(q,vec3(.075,.17,.035)),8.)}`),
  chest: I(`p.xz=rot(-.45)*p.xz;U(box(p-vec3(0,-.32,0),vec3(.78,.36,.50),.05),4.)U(max(cylx(p-vec3(0,.04,0),.50,.78,.05),-p.y+.04),4.)for(int i=-1;i<=1;i++){float x=float(i)*.62;if(i!=0){U(box(p-vec3(x,-.32,0),vec3(.09,.38,.53),.02),1.)U(max(cylx(p-vec3(x,.04,0),.535,.09,.02),-p.y+.04),1.)}}U(box(p-vec3(0,.02,0),vec3(.81,.055,.53),.02),1.)U(box(p-vec3(0,-.04,.54),vec3(.15,.19,.05),.04),9.)U(cylz(p-vec3(0,-.03,.60),.05,.03,.01),18.)`),
  coin: I(`p.xz=rot(-.35)*p.xz;U(cylz(p,.84,.11,.05),9.)U(torz(p-vec3(0,0,.10),.68,.045),9.)U(bell((p-vec3(0,-.02,.10))*vec3(1,1,1.9),.50)*.6,1.)`),
  // --- the elements: five colors AND five outlines -------------------------------------------------------------------
  fire: I(`{vec2 q=p.xy-vec2(0,-.12);float d=length(q)-.60;d=smin(d,tri(q,vec2(-.52,.2),vec2(.42,.3),vec2(.16,1.08))-.03,.10);d=smin(d,tri(q,vec2(-.60,.0),vec2(-.1,.3),vec2(-.52,.72))-.02,.08);U(ext(d,p.z,.14,.12),7.)float e=smin(length(q-vec2(.02,-.16))-.28,tri(q,vec2(-.22,-.1),vec2(.25,-.05),vec2(.06,.44)),.1);U(ext(e,p.z-.13,.07,.06),25.)}`),
  water: I(`{vec2 q=p.xy-vec2(0,-.18);float d=smin(length(q)-.62,tri(q,vec2(-.50,.30),vec2(.50,.30),vec2(0,1.12))-.02,.18);U(ext(d,p.z,.14,.12),14.)float e=max(abs(length(q-vec2(.02,.03))-.36)-.075,q.x*.7+q.y+.05);U(ext(e,p.z-.14,.05,.04),6.)}`),
  earth: I(`{vec2 q=p.xy;float a=atan(q.y,q.x)+.52;float k=PI/3.;float am=mod(a+k*.5,k)-k*.5;float d=length(q)*cos(am)-.74;U(ext(d,p.z,.14,.10),8.)vec2 l=rot(.75)*(q-vec2(.0,.02));float e=max(length(l-vec2(.30,0))-.52,length(l+vec2(.30,0))-.52);e=max(e,-(abs(l.x)-.03));U(ext(e,p.z-.14,.05,.03),22.)}`),
  light: I(`{vec2 q=p.xy;float a=atan(q.x,q.y);float k=PI/4.;float am=mod(a+k*.5,k)-k*.5;vec2 s=length(q)*vec2(sin(abs(am)),cos(am));float d=tri(s*vec2(1.),vec2(-.30,.46),vec2(.30,.46),vec2(0,.98));d=min(d,length(q)-.50);U(ext(d-.02,p.z,.12,.08),9.)U(ext(length(q)-.36,p.z-.11,.08,.07),25.)}`),
  dark: I(`{vec2 q=rot(-.35)*p.xy;float d=max(length(q)-.82,-(length(q-vec2(.38,.12))-.62));U(ext(d,p.z,.14,.10),15.)vec2 s=q-vec2(.34,.12);float e=abs(s.x)+abs(s.y)-.26;U(ext(max(e,-(length(abs(s)-.24)-.18)),p.z,.10,.06),25.)}`),
  // --- twelve items: each a thing you could pick up --------------------------------------------------------------------
  blade: I(`p.xy=rot(.80)*p.xy;p.y+=.72;{vec3 q=p*.92;${swordAt(1.62)}}`),
  bow: I(`p.xy=rot(-.5)*p.xy;{vec2 q=p.xy-vec2(-.55,0);float a=abs(atan(q.y,q.x));U(max(abs(length(vec2(length(q)-.98,p.z)))-.085+a*.045,a-1.05),4.)U(cap(p,vec3(-.08,.84,0),vec3(-.08,-.84,0),.014),19.)U(cap(p,vec3(-.55,0,.05),vec3(.62,0,.05),.028),4.)U(cone(p,vec3(.56,0,.05),vec3(.86,0,.05),.12,.0),3.)U(cap(p,vec3(.43,-.13,0),vec3(.43,.13,0),.105),5.)U(box(p-vec3(-.44,0,.05),vec3(.13,.09,.01),.0),7.)}`),
  staff: I(`p.xy=rot(.62)*p.xy;U(cap(p,vec3(0,-1.05,0),vec3(0,.38,0),.055),4.)U(max(torz(p-vec3(0,.62,0),.30,.065),p.y-.80),1.)U(oct(p-vec3(0,.62,0),.24),15.)U(sph(p-vec3(0,.33,0),.10),9.)U(cyl(p-vec3(0,-.2,0),.08,.12,.02),1.)U(tor(p-vec3(0,-1.0,0),.06,.04),9.)`),
  book: I(`p.xz=rot(-.55)*p.xz;p.xy=rot(.12)*p.xy;U(box(p-vec3(0,0,0),vec3(.58,.78,.17),.03),14.)U(box(p-vec3(.05,0,0),vec3(.56,.72,.125),.01),10.)U(torz(p-vec3(-.02,0,.18),.25,.04),9.)U(ext(star5(p.xy-vec2(-.02,0),.18,.45),p.z-.18,.03,.01),25.)for(int i=0;i<4;i++){vec2 c=vec2(i<2?-.48:.48,(i%2)==0?.68:-.68);U(box(p-vec3(c,0),vec3(.12,.12,.19),.02),9.)}`),
  shield: I(`p.xz=rot(-.3)*p.xz;{float z=p.z+dot(p.xy,p.xy)*.25;float d=max(length(p.xy-vec2(-.42,.28))-1.12,length(p.xy-vec2(.42,.28))-1.12);d=max(d,p.y-.66+.10*cos(p.x*5.));U(ext(d,z,.07,.03),3.)U(ext(d+.11,z-.06,.05,.02),14.)U(ext(max(min(abs(p.x)-.08,abs(p.y-.12)-.08),d+.11),z-.10,.04,.02),9.)U(sph(p-vec3(0,.12,.06),.17),7.)}`),
  cloak: I(`{vec3 q=p;float w=.30+.44*smoothstep(.6,-.8,q.y);float f=.06*sin(atan(q.x,q.z+.3)*9.)*smoothstep(.5,-.6,q.y);float d=max(ell(vec3(q.x,0,q.z),vec3(w+f,1.,.34+f)),max(q.y-.62,-q.y-.84+.05*sin(q.x*9.)));d=max(d,-(ell(vec3(q.x,0,q.z-.12),vec3(w-.10,1.,.30))));U(d*.5,8.)U(tor((q-vec3(0,.60,0))*vec3(1,1,1.1),.30,.115),16.)U(sph(q-vec3(0,.48,.36),.10),9.)}`),
  potion: I(`p.xy=rot(-.16)*p.xy;U(sph(p-vec3(0,-.26,0),.60),7.)U(cyl(p-vec3(0,.40,0),.17,.26,.04),19.)U(tor(p-vec3(0,.62,0),.19,.05),9.)U(cyl(p-vec3(0,.78,0),.14,.13,.04),4.)U(tor(p-vec3(0,.24,0),.20,.04),9.)U(ell(p-vec3(-.22,-.05,.50),vec3(.09,.16,.05)),19.)U(sph(p-vec3(.18,-.40,.50),.07),25.)U(sph(p-vec3(.0,-.18,.56),.045),25.)`),
  horn: I(`{vec2 q=p.xy-vec2(.05,.30);float a=atan(-q.y,-q.x);float s=clamp((a+.5)/3.4,0.,1.);float r=mix(.05,.30,s*s);float d=length(vec2(length(q)-.64,p.z))-r;d=max(d,max(-a-.5,a-2.9));U(d*.75,16.)for(int i=0;i<3;i++){float b=.5+float(i)*.95;vec2 c=vec2(-cos(b),-sin(b))*.64;vec3 w=vec3(p.xy-vec2(.05,.30)-c,p.z);w.xy=rot(-b)*w.xy;float rr=mix(.05,.30,pow((b+.5)/3.4,2.))+.02;U(length(vec2(length(w.xz)-rr,w.y))-.045,9.)}}`),
  lantern: I(`U(cyl(p-vec3(0,-.72,0),.46,.08,.03),1.)U(cyl(p-vec3(0,-.16,0),.33,.46,.10),25.)for(int i=0;i<6;i++){float a=float(i)*1.047+.3;U(cap(p,vec3(cos(a)*.38,-.68,sin(a)*.38),vec3(cos(a)*.38,.34,sin(a)*.38),.045),1.)}{vec3 q=p-vec3(0,.34,0);U(max(length(q.xz)*.62+q.y*.78-.30,-q.y)*.9,17.)U(tor(q,.45,.045),1.)}U(torz(p-vec3(0,.84,0),.14,.04),9.)`),
  drum: I(`p.yz=rot(.35)*p.yz;p.xy=rot(.2)*p.xy;U(cyl(p,.62,.40,.05),7.)U(tor(p-vec3(0,.40,0),.63,.07),1.)U(tor(p+vec3(0,.40,0),.63,.07),1.)U(cyl(p-vec3(0,.41,0),.58,.03,.01),10.)for(int i=0;i<9;i++){float a=float(i)*.698;float b=a+.349;U(cap(p,vec3(cos(a),.60,sin(a))*vec3(.645,.6,.645),vec3(cos(b),-.60,sin(b))*vec3(.645,.6,.645),.018),19.)}U(cap(p,vec3(-.5,.62,.4),vec3(.42,.98,-.1),.045),4.)U(sph(p-vec3(-.5,.62,.4),.12),19.)`),
  boots: I(`for(int i=0;i<2;i++){vec3 q=p-(i==0?vec3(-.30,-.02,.22):vec3(.34,.10,-.22));q.xz=rot(-.7)*q.xz;U(cyl(q-vec3(0,.25,0),.24-.03*sin(q.y*4.),.44,.05),5.)U(smin(ell(q-vec3(.22,-.42,0),vec3(.42,.19,.21)),cyl(q-vec3(0,-.25,0),.22,.25,.05),.12),5.)U(tor(q-vec3(0,.64,0),.24,.06),1.)U(box(q-vec3(.16,-.62,0),vec3(.42,.05,.20),.03),18.)U(tor(q-vec3(0,-.10,0),.235,.035),9.)vec3 w=q-vec3(-.22,.10,.16);w.xy=rot(.5)*w.xy;U(ell(w-vec3(-.12,.10,0),vec3(.10,.30,.04)),19.)}`),
  ring: I(`p.xz=rot(-.5)*p.xz;U(torz(p-vec3(0,-.22,0),.56,.095),9.)U(cyl(p-vec3(0,.38,0),.20,.10,.04),9.)U(oct((p-vec3(0,.62,0))*vec3(1,.95,1),.40),7.)U(sph(p-vec3(-.25,.34,0),.09),6.)U(sph(p-vec3(.25,.34,0),.09),6.)`),
  // --- small signs under the faces, and controls: flat plates with one raised mark -----------------------------------------
  st_atk: I(`U(box(p,vec3(.92,.92,.12),.16),7.){vec3 q=(p-vec3(.34,-.36,.20))*1.25;q.xy=rot(-.78)*q.xy;${swordAt(1.22,'19.').replace('*.45','*.36')}}`),
  st_def: I(`U(box(p,vec3(.92,.92,.12),.16),14.){float d=max(length(p.xy-vec2(-.30,.18))-.86,length(p.xy-vec2(.30,.18))-.86);d=max(d,p.y-.50);U(ext(d,p.z-.14,.10,.05),19.)U(ext(d+.17,p.z-.24,.05,.02),14.)}`),
  st_heal: I(`U(box(p,vec3(.92,.92,.12),.16),8.){vec2 q=vec2(abs(p.x),p.y+.52);float d=min(box2(p.xy,vec2(.20,.60),.05),box2(p.xy,vec2(.60,.20),.05));U(ext(d,p.z-.16,.10,.05),19.)}`),
  st_speed: I(`U(box(p,vec3(.92,.92,.12),.16),9.)for(int i=0;i<2;i++){vec2 q=p.xy-vec2(-.05+float(i)*.40,0);float d=min(seg2(q,vec2(-.30,.45),vec2(.05,0.)),seg2(q,vec2(-.30,-.45),vec2(.05,0.)))-.12;U(ext(d,p.z-.16,.10,.05),18.)}`),
  st_burn: I(`U(box(p,vec3(.92,.92,.12),.16),18.){vec2 q=p.xy-vec2(0,-.12);float d=smin(length(q)-.42,tri(q,vec2(-.36,.15),vec2(.32,.2),vec2(.12,.80)),.10);U(ext(d,p.z-.16,.10,.06),21.)}`),
  pause: I(`U(box(p-vec3(-.34,0,0),vec3(.20,.62,.14),.07),1.)U(box(p-vec3(.34,0,0),vec3(.20,.62,.14),.07),1.)`),
  auto: I(`{vec2 q=p.xy;float a=atan(q.y,q.x);float d=abs(length(q)-.62)-.14;float g=sin(a*2.+.3)-.86;d=max(d,g*.4);U(ext(d,p.z,.14,.06),1.)for(int i=0;i<2;i++){float s=i==0?1.:-1.;vec2 w=q*s-vec2(.62,.02);U(ext(tri(w,vec2(-.32,.0),vec2(.32,.0),vec2(.05,.42)),p.z,.14,.05),9.)}}`),
  target_self: I(`U(cylz(p,.92,.10,.05),18.)U(sph(p-vec3(0,.34,.1),.25),9.)U(max(ell(p-vec3(0,-.55,.1),vec3(.48,.62,.20)),-p.y-.52),9.)`),
  target_all: I(`U(cylz(p,.92,.10,.05),18.)for(int i=0;i<4;i++){vec2 q=rot(float(i)*PI*.5)*p.xy;U(ext(min(tri(q,vec2(-.27,.36),vec2(.27,.36),vec2(0,.76)),box2(q-vec2(0,.2),vec2(.09,.24),.01)),p.z-.10,.08,.03),9.)}`),
  target_foe: I(`U(cylz(p,.92,.10,.05),18.)U(torz(p-vec3(0,0,.10),.46,.085),7.)U(sph(p-vec3(0,0,.08),.17),7.)for(int i=0;i<4;i++){vec2 q=rot(float(i)*PI*.5)*p.xy;U(ext(box2(q-vec2(0,.60),vec2(.07,.17),.01),p.z-.10,.07,.02),7.)}`),
  star: I(`U(ext(star5(p.xy,.86,.48)-.03,p.z,.16,.13),9.)`),
  orb: I(`U(sph(p,.74),13.)U(torz(p,.80,.10),1.)`),
  // --- the Play bell. Its waist is a wide calm field for the word -------------------------------------------------------------
  bell: { ss:2, cam:{ro:[0,-.35,9],ta:[0,.02,0],zoom:8.05}, q:{steps:150,sh:30}, line:4, glsl:`vec2 map(vec3 p){R=vec2(1e3,0.);
     vec3 b=p-vec3(0,-.12,0);float r=length(b.xz);U(bell(b,1.),1.)
     U(tor(b-vec3(0,-.76,0),.93,.055),9.)U(tor(b-vec3(0,-.57,0),.742,.026),9.)U(tor(b-vec3(0,.30,0),.565,.024),9.)U(tor(b-vec3(0,.42,0),.545,.017),9.)
     {float t=clamp((b.y+.8)/1.6,0.,1.);U(max((r-bellR(t)-.012),abs(b.y+.13)-.40)*.6,13.)}
     // crown and yoke
     for(int i=0;i<3;i++){vec3 q=b-vec3(float(i-1)*.17,.86,0);U(tor(q.yzx,.13,.045),1.)}
     U(box(p-vec3(0,.93,0),vec3(.40,.075,.13),.03),4.)U(box(p-vec3(-.27,.93,0),vec3(.05,.095,.15),.02),1.)U(box(p-vec3(.27,.93,0),vec3(.05,.095,.15),.02),1.)
     U(sph(b-vec3(0,-.90,0),.13),18.)U(cap(b,vec3(0,-.3,0),vec3(0,-.85,0),.04),18.)
     // eight studs round the shoulder
     {float a=atan(b.z,b.x);float k=PI/6.;float am=mod(a+k*.5,k)-k*.5;vec3 q=vec3(r*cos(am)-.555,b.y-.36,r*sin(am));U(sph(q,.036)*.8,9.)}
     return R;}
   void surf(inout M m,int id,vec3 p,vec3 n){float g=fbm3(p*5.);if(uStyle==0){if(id==1||id==9){float v=smoothstep(.50,.72,g+.16*smoothstep(-.4,-.9,n.y)+(id==1?.0:-.10));m.a=mix(m.a,vec3(.10,.40,.34),v*.75);m.m=mix(m.m,.1,v);m.r=mix(m.r,.75,v);}
     if(id==13){float y=p.y+.25;float e=smoothstep(.30,.0,abs(y));m.a=mix(vec3(.62,.085,.015),vec3(1.,.27,.055),e*.75+.25*g);m.e=mix(vec3(.20,.018,.0),vec3(.42,.085,.01),e)*(.7+.6*g);}
     if(id==1&&n.y<-.0&&length(p.xz)<.86&&p.y<-.55)m.e=vec3(.9,.28,.05)*.6;}}` },
};
