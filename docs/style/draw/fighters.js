// The small fighters of the battle field: the same stand-ins as on the cards, three heads tall, looking left at the enemy.
// uP.x who, uP.y breath 0..1, uP.z strike 0..1
export const CEL = { style:3, line:2.2, ink:'#1E1230', paper:'#FFF4DC', pal:{
  bronze:['#E8AE52'], night:['#2A3358'], steel:['#C9D6DE'], wood:['#7A4A30'], leather:['#6A3E34'], crystal:['#6FD0F0'], red:['#C8382F'], green:['#4E8A52'], gold:['#F2BE5A'], paper:['#FFF4DC'], stone:['#9AA4B0'], skin:['#FFDCC2'], molten:['#F27A45'], blue:['#2F6FA8'], purple:['#6A54B0'], bone:['#F4EBDA'], roof:['#3C4F9E'], dark:['#2A1A2C'], white:['#FFFFFF'], teal:['#2FA3A0'], ember:['#FF9A3D'], leaf:['#5C8F4A'], hair:['#B63A32'], cloth:['#F4EBDA'], glow:['#FFE8A8',0,.5,0,'#FFE08A',.8] } };
export const WHO = [ {hair:['#B63A32'],cloth:['#F4EBDA'],night:['#2A3358'],teal:['#2FA3A0']}, {hair:['#33507F'],cloth:['#2F6FA8'],night:['#C9D6DE'],teal:['#4F86D9'],skin:['#F2C49C']}, {hair:['#E4DCEB'],cloth:['#5B4A9E'],night:['#5B4A9E'],teal:['#8A5BD0'],skin:['#FFEBDD']}, {hair:['#5B4334'],cloth:['#4E7A4A'],night:['#8A5A3A'],teal:['#D79A2B'],skin:['#D99A6C']} ];
export const FIGHTER = { ss:3, cam:{ro:[0,.75,9],ta:[0,.02,0],zoom:7.9}, q:{steps:150,step:.72,sh:20,shmax:2,eps:.003}, edge:1, glsl:`
  vec3 turn(vec3 p){p.xz=rot(.70)*p.xz;return p;}
  vec2 map(vec3 w){R=vec2(1e3,0.);float who=uP.x;float br=sin(uP.y*6.2831853);float st=uP.z;
   w.x-=-.10;vec3 p=turn(w);p.y+=-.012*br*step(-.45,p.y);p.yz=rot(-.10+.35*st)*p.yz;
   bool A=who<.5,B=who>.5&&who<1.5,C=who>1.5&&who<2.5,D=who>2.5;float sx=abs(p.x);float big=D?1.22:1.;
   // legs, one forward
   for(int i=0;i<2;i++){float s=i==0?1.:-1.;vec3 h=vec3(s*.13*big,-.36,0),k=vec3(s*.17*big,-.62,s*.10+.06),f=vec3(s*.18*big,-.88,s*.16-.02);U(cap(p,h,k,.105*big),18.)U(cone(p,k,f,.105*big,.10*big),5.)U(ell(p-f-vec3(0,-.04,.07),vec3(.11*big,.09,.18)),5.)U(sph(p-k-vec3(0,.0,.05),.085*big),1.)}
   // body
   {vec3 b=p-vec3(0,-.16,0);U(smin(ell(b-vec3(0,.10,0),vec3(.25*big,.24,.19*big)),ell(b-vec3(0,-.14,0),vec3(.20*big,.18,.17*big)),.1),24.)U(tor((b-vec3(0,-.14,0))*vec3(1,1,1.15),.195*big,.045),5.)U(box(b-vec3(0,-.14,.20*big),vec3(.055,.05,.03),.01),9.)
    float r=length(p.xz*vec2(1.,1.1));float sk=max(abs(r-(.20*big+.34*clamp(-.26-p.y,0.,1.)*(C?1.25:1.)+.012*sin(atan(p.x,p.z)*8.)))-.022,max(p.y+.28,-p.y-(C?.86:.66)));if(!C)sk=max(sk,-(p.z*.9-abs(p.x)*1.3+.02));U(sk*.6,B||D?2.:24.)}
   if(A){U(tor((p-vec3(0,.10,0)),.20,.085),7.)vec3 q=p-vec3(-.02,.08,-.16);float z=-q.z;float wv=.06*sin(z*7.-uP.y*6.28);U(max(box(vec3(q.x+.10,q.y+.0-wv-z*.10,q.z+.42),vec3(.10,.028,.44),.02),-1.)*.7,7.)U(box(vec3(q.x-.10,q.y+.10+wv+z*.12,q.z+.34),vec3(.09,.026,.36),.02)*.7,7.)}
   if(B||D){for(int i=0;i<2;i++){float s=i==0?1.:-1.;U(max(ell(p-vec3(s*.31*big,.05,0),vec3(.17*big,.15,.18*big)),-p.y-.05),B?3.:1.)}}
   if(C){U(tor((p-vec3(0,.09,0))*vec3(1,1,1.1),.19,.06),9.)}
   if(D){U(tor((p-vec3(0,.10,0))*vec3(1,1,1.1),.23,.09),4.)}
   // arms and what they hold
   vec3 sl=vec3(-.27*big,.0,.02),sr=vec3(.27*big,.0,.02);
   if(A){vec3 hl=vec3(-.18,-.12,.34),hr=vec3(.14,-.24,.28);hl=mix(hl,vec3(-.15,.20,.42),st);U(cap(p,sl,hl,.075),24.)U(cap(p,sr,hr,.075),24.)U(sph(p-hl,.09),18.)U(sph(p-hr,.09),18.)
     vec3 a=hr+vec3(.10,-.10,-.10),b=mix(vec3(.42,.72,-.62),vec3(-.2,.9,.5),st);U(cap(p,a,b,.032),4.)vec3 d=normalize(b-a);vec3 q=p-b;vec3 u=normalize(cross(d,vec3(0,0,1)));vec3 v=cross(u,d);vec3 l=vec3(dot(q,u),dot(q,v),dot(q,d));vec3 m=vec3(l.z,l.x,l.y);m.xy=rot(-.0)*m.xy;U(bell(vec3(m.x,m.y+.02,m.z),.40),1.)U(tor(m-vec3(0,-.29,0),.365,.035),9.)U(tor(m-vec3(0,.13,0),.225,.02),9.)}
   if(B){vec3 hl=vec3(-.30,-.10,.34),hr=vec3(.36,-.10,.22);U(cap(p,sl,hl,.075),24.)U(cap(p,sr,hr,.075),24.)U(sph(p-hr,.09),18.)
     {vec3 q=p-hl-vec3(-.02,.0,.09);float d=max(max(abs(q.x)-.25,q.y-.26),-(q.y+.40)+abs(q.x)*.9);U(ext(d,q.z+q.x*q.x*.6,.045,.02),3.)U(ext(d+.06,q.z+q.x*q.x*.6-.035,.03,.01),14.)U(sph(q-vec3(0,.0,.04),.08),9.)}
     {vec3 q=p-hr;q.xy=rot(-.25)*q.xy;q.yz=rot(-.75-.9*st)*q.yz;float wd=.075*(1.-smoothstep(.75,1.02,q.y));U(max(max(abs(q.z)*.9+abs(q.x)*2.-wd,-q.y),q.y-1.02)*.45,19.)U(box(q-vec3(0,.03,0),vec3(.045,.035,.17),.01),9.)U(cap(q,vec3(0,.0,0),vec3(0,-.17,0),.032),5.)U(sph(q-vec3(0,-.20,0),.05),9.)}}
   if(C){vec3 hl=vec3(-.20,.02,.42),hr=vec3(.32,-.06,.28);U(cone(p,sl,hl,.07,.11),24.)U(cone(p,sr,hr,.07,.11),24.)U(sph(p-hl,.065),12.)U(sph(p-hr,.065),12.)
     {vec3 q=p-hr;q.yz=rot(-.12)*q.yz;U(cap(q,vec3(0,-.72,0),vec3(0,.62,0),.028),4.)U(max(torz(q.zyx-vec3(0,.80,0),.17,.035),q.y-.92),9.)U(oct(q-vec3(0,.80+.02*br,0),.14),6.)U(sph(q-vec3(0,.61,0),.055),9.)}
     U(sph(p-hl-vec3(0,.20+.03*br,.05),.085),25.)}
   if(D){vec3 hl=vec3(-.34,-.18,.30),hr=vec3(.36,-.16,.24);U(cap(p,sl,hl,.10),24.)U(cap(p,sr,hr,.10),24.)for(int i=0;i<2;i++){vec3 h=i==0?hl:hr;h.z+=i==0?.55*st:0.;U(box(p-h-vec3(0,-.02,.06),vec3(.15,.15,.18),.05),3.)U(tor((p-h-vec3(0,.0,-.12)).xzy,.125,.035),1.)for(int k=0;k<3;k++)U(sph(p-h-vec3(-.09+.09*float(k),.02,.25),.045),1.)}}
   // head
   vec3 h=p-vec3(0,.50,.03);U(smin(ell(h,vec3(.375,.36,.35)),ell(h-vec3(0,-.19,.07),vec3(.22,.18,.22)),.12),12.)
   if(D)U(ell(h-vec3(0,-.27,.17),vec3(.24,.20,.20)),23.)
   float cap_=max(ell(h-vec3(0,.05,-.03),vec3(.435,.42,.42)),-(ell(h-vec3(0,-.16,.36),vec3(.40,D?.40:.33,.36))));U(cap_,23.)
   {float a=atan(h.x,h.z);for(int i=0;i<5;i++){float f=float(i)-2.;if(D)break;vec3 r=vec3(sin(f*.42)*.36,.24,cos(f*.42)*.36-.0);vec3 t=vec3(sin(f*.42+.12)*.40,C?.02:-.02-.05*sin(f*2.+who),cos(f*.42+.12)*.40);U(cone(h,r,t,.115,C?.055:.012),23.)}
    for(int i=0;i<2;i++){float s=i==0?1.:-1.;U(cone(h,vec3(s*.38,.10,.06),vec3(s*.40,C?-.55:-.30,.10),.10,.02),23.)}}
   if(A){for(int i=0;i<5;i++){float f=float(i)-2.;vec3 e=vec3(f*.13,.12+f*.13+.05*sin(uP.y*6.28+f),-1.02+abs(f)*.12);U(smin(cap(h,vec3(0,.30,-.32),mix(vec3(0,.30,-.32),e,.55)+vec3(0,.10,0),.10),cone(h,mix(vec3(0,.30,-.32),e,.55)+vec3(0,.10,0),e,.10,.01),.05),23.)}U(tor((h-vec3(0,.29,-.33)).xzy,.09,.04),1.)}
   if(B){for(int i=0;i<7;i++){float f=float(i);float a=f*.9;vec3 r=vec3(sin(a)*.22,.26,-.10+cos(a)*.16);vec3 t=r*vec3(1.6,1.6,1.4)+vec3(0,.14,-.22);U(cone(h,r,t,.15,.01),23.)}}
   if(C){U(max(ell(h-vec3(0,-.28,-.22),vec3(.36,.66,.24)),h.y-.1),23.)U(max(tor((h-vec3(0,.20,0)).xyz,.405,.045),-1.),16.)}
   if(D){U(tor(h-vec3(0,.10,-.01),.42,.055),7.)U(cone(h,vec3(0,.10,-.42),vec3(.05,-.12,-.80),.07,.02),7.)}
   return R;}
  void surf(inout M m,int id,vec3 w,vec3 n){if(id!=12)return;vec3 p=turn(w+vec3(.10,0,0));p.y+=-.012*sin(uP.y*6.2831853);p.yz=rot(-.10+.35*uP.z)*p.yz;vec3 h=p-vec3(0,.50,.03);if(h.z<.05||h.y<-.40)return;
   for(int i=0;i<2;i++){float s=i==0?1.:-1.;vec2 e=vec2((h.x-s*.150)*s,h.y+.035);bool man=uP.x>.5&&uP.x<1.5||uP.x>2.5;float ry=man?.082:.115;float d=length(e/vec2(.078,ry));
    if(d<1.){m.a=vec3(.95);vec2 q=e/vec2(.058,ry*.92);if(length(q)<1.){m.a=mix(vec3(.02,.01,.03),M(vec3(0),0.,0.,vec3(0),0.).a,0.);M t=pal(20);m.a=mix(t.a*.25,t.a*1.3,smoothstep(.4,-.8,q.y));if(length(q-vec2(0,.05))<.45)m.a=vec3(.02,.01,.03);if(length(q-vec2(-.3*s,.42))<.32)m.a=vec3(1);}}
    if(abs(length(e/vec2(.088,ry*1.10))-1.)<.16&&e.y>.02)m.a=vec3(.03,.01,.03);
    float by=e.y-ry-.045-(man?-.25:.12)*e.x*-1.*1.;if(abs(by)<.016&&abs(e.x)<.075)m.a=vec3(.06,.02,.03);}
   if(length((h.xy-vec2(0,-.215))/vec2(.045,.016))<1.)m.a=vec3(.35,.06,.07);
   float ck=min(length((h.xy-vec2(.23,-.14))/vec2(.06,.035)),length((h.xy-vec2(-.23,-.14))/vec2(.06,.035)));m.a=mix(m.a,vec3(1.,.42,.36),.45*smoothstep(1.,.3,ck));}` };
