// Plates, frames, bars: the material of each direction. One unit is 100 px, seen straight from the front, lit from above left.
import {render} from './gl.js';
const f=x=>x.toFixed(4);
// layer(d, z, half thickness, edge, material): d is a 2D distance, negative inside
const L=(d,z,h,e,m)=>`U(ext(${d},p.z-(${f(z)}),${f(h)},${f(e)}),${m}.)`;
const rivets=(r,inset,m)=>`{vec2 c=abs(p.xy)-(hw-${f(inset)});U(ell(vec3(c,p.z-.10),vec3(${f(r)},${f(r)},${f(r*.8)})),${m}.)}`;
const NOISE=`float wob=.010*(fbm(p.xy*9.+3.)-.5);`;
// kind -> shapes, for each direction. d is the outline of the plate
const KIND={
  a:{
    desk:o=>`U(ext(box2(p.xy,hw+.2,.0),p.z,.04,.01),2.)for(int i=0;i<3;i++){float x=(float(i)-1.)*2.61;U(ext(abs(p.x-x)-.012,p.z-.035,.014,.005),18.)}{vec2 q=p.xy-vec2(0,-hw.y+.62);for(int i=0;i<4;i++){float rr=1.3+float(i)*.42+.05*mod(float(i),2.);U(ext(abs(length(q)-rr)-(i%2==0?.018:.007),p.z-.035,.012,.005),1.)}float a=atan(q.y,q.x);float k=PI/18.;float am=(mod(a+k*.5,k)-k*.5)*length(q);U(ext(max(abs(am)-.010,abs(length(q)-1.52)-.08),p.z-.035,.012,.004),1.)}U(ext(abs(p.y+hw.y-.05)-.05,p.z-.03,.05,.03),1.)`,
    dot:o=>`U(ell(p,vec3(hw.y,hw.y,.16)),7.)U(ext(abs(length(p.xy)-hw.y+.03)-.03,p.z,.06,.03),9.)`,
    tag0:o=>L('d',0,.04,.02,18)+L('d+.03',.02,.04,.01,2),
    tag1:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+(hw.y-abs(p.y))*.38);U(ext(e,p.z,.07,.04),1.)U(ext(e+.05,p.z-.05,.05,.02),2.)}`,
    tag2:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+abs(p.y)*.75);U(ext(e,p.z,.09,.05),9.)U(ext(e+.055,p.z-.06,.06,.02),2.)U(ext(abs(abs(p.x)-hw.x+.20)+abs(p.y)-.075,p.z-.11,.03,.02),9.)}`,
    panel:o=>L('abs(d+.028)-.028',0,.05,.025,1)+L('d+.050',.03,.05,.012,2)+L('abs(d+.105)-.0065',.08,.006,.003,1)+(o.rivet===0?'':rivets(.032,.125,9)),
    chip:o=>L('d',0,.04,.03,1)+L('d+.036',.02,.04,.012,2),
    button:o=>L('d',0,.09,.07,1)+L('d+.075',.05,.07,.045,2)+L('abs(d+.050)-.007',.10,.012,.004,9),
    face:o=>L('abs(d+.034)-.034',0,.07,.03,1)+L('abs(d+.018)-.011',.06,.03,.010,9)+L('d+.065',-.03,.05,.004,2),
    item:o=>L('d',0,.08,.06,o.dim?18:1)+L('d+.058',.03,.06,.03,2)+(o.dim?'':L('abs(d+.040)-.007',.085,.012,.004,9)),
    strip:o=>`{float t=p.y-hw.y;U(ext(max(d,-1.),p.z,.05,.02),18.)U(ext(abs(p.y-hw.y+.05)-.045,p.z-.03,.07,.03),1.)U(ext(abs(p.y+hw.y-.03)-.03,p.z-.03,.05,.02),1.)U(ext(abs(p.y-hw.y+.13)-.008,p.z-.05,.012,.004),1.)}`,
    base:o=>`{float c=hw.y-.55+.52*(1.-p.x*p.x/(hw.x*hw.x));float t=p.y-c;U(ext(t,p.z,.05,.03),2.)U(ext(abs(t+.05)-.05,p.z-.04,.07,.04),1.)U(ext(abs(t+.17)-.011,p.z-.05,.012,.004),1.)float k=.27;float cx=(fract(p.x/k+.5)-.5)*k;U(ell(vec3(cx,t+.05,p.z-.10),vec3(.022,.022,.020)),9.)
      for(int i=0;i<4;i++){float x=(float(i)-1.5)*2.064;U(ext(max(max(abs(p.x-x)-.014,t+.17),-hw.y+.90-p.y),p.z-.04,.02,.006),1.)}float u=p.y+hw.y-.88;U(ext(max(u,-u-.9),p.z-.03,.05,.02),18.)U(ext(abs(u)-.022,p.z-.05,.03,.02),1.)float k2=.54;float c2=(fract(p.x/k2)-.5)*k2;U(ext(max(abs(c2)+abs(u+.38)-.12,-(abs(c2)+abs(u+.38)-.085)),p.z-.07,.02,.008),1.)U(ext(abs(u+.38)-.010+step(abs(c2),.13)*.1,p.z-.07,.014,.005),1.)}`,
    medal:o=>`float r=length(p.xy)-hw.y;U(ext(abs(r+.075)-.075,p.z,.08,.06),1.)U(ext(abs(r+.085)-.022,p.z-.07,.04,.02),9.)U(ext(r+.14,p.z-.0,.05,.01),2.)U(ext(abs(r+.22)-.012,p.z-.05,.014,.006),1.)U(ext(abs(r+.27)-.005,p.z-.05,.012,.004),9.)if(hw.y>1.){float a=atan(p.y,p.x);float k=PI/20.;float am=(mod(a+k*.5,k)-k*.5)*length(p.xy);U(ext(max(abs(am)-.007,abs(r+.40)-.09),p.z-.05,.010,.004),1.)U(ext(abs(r+.52)-.006,p.z-.05,.010,.004),1.)}{float a=atan(p.y,p.x);float k=PI/8.;float am=(mod(a+k*.5,k)-k*.5)*length(p.xy);U(ell(vec3(am,r+.045,p.z-.08),vec3(.024,.024,.020)),9.)}`,
    ribbon:o=>L('d',.0,.08,.05,1)+L('d+.045',.05,.05,.02,18),
    flag:o=>L('max(d,-(p.x-hw.x+.10+abs(p.y)*.55)*-1.)',0,.05,.03,7),
    ring:o=>`float r=length(p.xy)-hw.y+.02;U(ext(abs(r+.045)-.045,p.z,.05,.04),${o.on?9:18}.)U(ell(vec3(p.xy,p.z),vec3(vec2(hw.y-.10),.05)),${o.on?13:18}.)`,
    bar:o=>L('d',0,.05,.04,1)+L('d+.045',.03,.05,.01,18),
  },
  b:{
    desk:o=>`U(ext(box2(p.xy,hw+.2,.0),p.z,.03,.01),2.){vec2 q=p.xy-vec2(0,-hw.y+1.1);float r=length(q);for(int i=0;i<4;i++)U(ext(abs(r-(1.+float(i)*1.1))-.006,p.z-.03,.006,.002),10.)float a=atan(q.y,q.x);float k=PI/8.;float am=(mod(a+k*.5,k)-k*.5)*r;U(ext(max(abs(am)-.005,1.-r),p.z-.03,.006,.002),10.)}U(ext(abs(p.y+hw.y-.10)-.008,p.z-.03,.01,.003),1.)`,
    dot:o=>`float r=length(p.xy)-hw.y+wob;U(ext(r,p.z,.05,.02),7.)U(ext(abs(r+.05)-.006,p.z-.05,.01,.003),19.)`,
    tag0:o=>L('d+wob',0,.02,.008,2),
    tag1:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+(hw.y-abs(p.y))*.38);U(ext(e+wob,p.z,.04,.01),2.)U(ext(abs(e+.045+wob*.6)-.006,p.z-.04,.01,.003),1.)}`,
    tag2:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+abs(p.y)*.75);U(ext(e+wob,p.z,.05,.01),1.)U(ext(e+.055+wob,p.z-.03,.04,.01),2.)U(ext(abs(abs(p.x)-hw.x+.20)+abs(p.y)-.075,p.z-.08,.03,.01),1.)}`,
    panel:o=>L('d+wob',0,.02,.008,2)+L('abs(d+.065+wob*.6)-.0085',.02,.006,.002,18)+L('abs(d+.095+wob*.6)-.0035',.02,.006,.002,18)+`{vec2 c=abs(p.xy)-(hw-.08);U(ext(abs(c.x)+abs(c.y)-.055,p.z-.03,.01,.003),7.)}`,
    chip:o=>L('d+wob',0,.02,.008,2)+L('abs(d+.045+wob*.6)-.006',.02,.006,.002,18),
    button:o=>L('d+wob',0,.05,.03,2)+L('abs(d+.060+wob*.6)-.009',.05,.006,.002,o.lineM||18)+L('abs(d+.090+wob*.6)-.004',.05,.006,.002,o.lineM||18),
    face:o=>L('abs(d+.032+wob*.5)-.032',0,.04,.02,1)+L('abs(d+.025)-.006',.04,.006,.002,18)+L('d+.065',-.02,.03,.004,2),
    item:o=>L('d+wob',0,.04,.02,o.dim?18:1)+L('d+.050+wob*.6',.02,.03,.006,2)+(o.dim?'':L('abs(d+.080)-.005',.05,.006,.002,18)),
    strip:o=>`U(ext(d,p.z,.03,.01),2.)U(ext(abs(p.y-hw.y+.055)-.010,p.z-.03,.01,.003),1.)U(ext(abs(p.y-hw.y+.085)-.004,p.z-.03,.01,.003),1.)U(ext(abs(p.y+hw.y-.055)-.006,p.z-.03,.01,.003),1.)`,
    base:o=>`{float c=hw.y-.55+.52*(1.-p.x*p.x/(hw.x*hw.x));float t=p.y-c+wob;U(ext(t,p.z,.03,.01),10.)U(ext(abs(t+.075)-.012,p.z-.03,.01,.003),18.)U(ext(abs(t+.115)-.005,p.z-.03,.01,.003),18.)float k=.135;float cx=(fract(p.x/k+.5)-.5)*k;U(ext(max(abs(cx)-.005,abs(t+.095)-.02),p.z-.03,.01,.002),18.)
      for(int i=0;i<4;i++){float x=(float(i)-1.5)*2.064;U(ext(max(max(abs(p.x-x)-.006,t+.17),-hw.y+.90-p.y),p.z-.03,.01,.003),18.)U(ext(abs(p.x-x)+abs(t+.19)-.05,p.z-.03,.01,.003),7.)}float u=p.y+hw.y-.86;U(ext(abs(u)-.010,p.z-.03,.01,.003),18.)U(ext(abs(u+.05)-.004,p.z-.03,.01,.003),18.)float k2=.12;float c2=(fract(p.x/k2+.5)-.5)*k2;float ten=step(abs(mod(floor(p.x/k2+.5),5.)),.5);U(ext(max(abs(c2)-.005,abs(u+.12+.05*ten)-.05-.05*ten),p.z-.03,.01,.002),18.)}`,
    medal:o=>`float r=length(p.xy)-hw.y+wob;U(ext(r,p.z,.03,.01),10.)U(ext(abs(r+.05)-.010,p.z-.03,.01,.003),18.){float a=atan(p.y,p.x);float k=PI/36.;float am=(mod(a+k*.5,k)-k*.5)*length(p.xy);U(ext(max(abs(am)-.006,abs(r+.085)-.03),p.z-.03,.01,.002),18.)}U(ext(r+.15,p.z-.0,.04,.01),2.)U(ext(abs(r+.15)-.008,p.z-.04,.01,.003),18.)for(int i=0;i<4;i++){vec2 q=rot(float(i)*PI*.5)*p.xy;U(ext(tri(q,vec2(-.07,hw.y-.12),vec2(.07,hw.y-.12),vec2(0,hw.y+.015)),p.z-.04,.02,.005),7.)}`,
    ribbon:o=>L('d+wob',0,.05,.01,7)+L('abs(d+.045+wob*.6)-.006',.05,.01,.003,19),
    flag:o=>L('d+wob',0,.05,.01,7)+L('abs(d+.04)-.005',.05,.01,.003,19),
    ring:o=>`float r=length(p.xy)-hw.y+.03;U(ext(abs(r+.03)-.03,p.z,.03,.02),${o.on?1:18}.)U(ext(r+.05,p.z,.03,.02),${o.on?13:18}.)`,
    bar:o=>L('d',0,.03,.01,18)+L('d+.030',.01,.03,.005,19),
  },
  c:{
    desk:o=>`U(ext(box2(p.xy,hw+.2,.0),p.z,.03,.01),2.){vec2 q=p.xy-vec2(0,-hw.y+.4);float a=atan(q.x,q.y);float k=PI/12.;U(ext(max(abs(mod(a+k*.5,k)-k*.5)-k*.25,-(length(q)-.8)),p.z-.02,.02,.004),14.)}`,
    dot:o=>`float r=length(p.xy)-hw.y+.0;U(ext(r,p.z,.06,.04),7.)`,
    tag0:o=>L('d',0,.04,.02,2),
    tag1:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+(hw.y-abs(p.y))*.38);U(ext(e,p.z,.06,.02),19.)U(ext(e+.045,p.z-.03,.05,.01),2.)}`,
    tag2:o=>`{float e=max(abs(p.y)-hw.y,abs(p.x)-hw.x+abs(p.y)*.75);U(ext(e,p.z,.07,.02),9.)U(ext(e+.055,p.z-.04,.05,.01),2.)}`,
    panel:o=>L('d',0,.04,.02,2)+`{float a=abs(p.x)-hw.x>abs(p.y)-hw.y?p.y:p.x;U(ext(max(abs(d+.080)-.011,.028-abs(fract(a/.13)-.5)*.13),p.z-.05,.01,.004),19.)}`,
    chip:o=>L('d',0,.04,.02,2),
    button:o=>L('d',0,.10,.06,2)+L('max(d+.055,-(p.y-hw.y*.10)+.0)',.075,.03,.01,o.lineM||19),
    face:o=>L('abs(d+.036)-.036',0,.06,.03,o.rim||9)+L('d+.060',-.02,.05,.004,2),
    item:o=>L('d',0,.07,.05,o.dim?18:19)+L('d+.060',.02,.06,.02,2),
    strip:o=>`U(ext(d,p.z,.03,.01),2.){float k=.30;float cx=(fract(p.x/k)-.5)*k;U(ext(max(length(vec2(cx,p.y-hw.y+.0))-.13,p.y-hw.y-1.),p.z-.04,.02,.01),mod(floor(p.x/k),2.)<.5?7.:19.)}`,
    base:o=>`{float c=hw.y-.55+.52*(1.-p.x*p.x/(hw.x*hw.x));float t=p.y-c;U(ext(t,p.z,.05,.03),2.)float k=.432;float cx=(fract(p.x/k)-.5)*k;float m=mod(floor(p.x/k)+20.,2.);U(ext(max(max(length(vec2(cx,min(t+.13,0.)))-.205,t+.0),-t-.32),p.z-.04,.03,.01),m<.5?7.:19.)U(ext(abs(t+.02)-.045,p.z-.07,.04,.02),9.)float u=p.y+hw.y-.80;U(ext(abs(u)-.030,p.z-.06,.03,.01),9.)float k2=.54;float c2=(fract(p.x/k2)-.5)*k2;U(ext(max(u,abs(c2)-.135),p.z-.03,.03,.005),14.)}`,
    medal:o=>`float a=atan(p.y,p.x);float r=length(p.xy)-hw.y+.02+.035*cos(a*18.);U(ext(r,p.z,.06,.03),9.)float q=length(p.xy)-hw.y+.10;U(ext(q,p.z-.04,.04,.01),19.)U(ext(q+.055,p.z-.05,.05,.01),2.)`,
    ribbon:o=>L('d',0,.06,.02,7),
    flag:o=>L('d',0,.06,.02,7),
    ring:o=>`float r=length(p.xy)-hw.y+.05;U(ext(r,p.z,.05,.03),${o.on?9:18}.)U(ext(r+.075,p.z-.03,.04,.02),${o.on?7:2}.)`,
    bar:o=>L('d',0,.04,.02,19)+L('d+.035',.01,.05,.01,18),
  },
};
/** o: {r: corner, fill: hex of the field, pal, on, dim, rivet, line} */
export function plate(look,dir,kind,w,h,o={}){const r=o.r??{a:10,b:5,c:22}[dir],pad=o.pad??(look.line?Math.ceil(look.line)+1:1);
  const glsl=`vec2 map(vec3 p){R=vec2(1e3,0.);vec2 hw=vec2(${f(w/200-pad/100)},${f(h/200-pad/100)});${NOISE}float d=box2(p.xy,hw,${f(Math.min(r,h/2-pad,w/2-pad)/100)});${KIND[dir][kind](o)}return R;}
    void surf(inout M m,int id,vec3 p,vec3 n){if(uStyle==0){float g=fbm(p.xy*3.+7.);vec2 hw=vec2(${f(w/200)},${f(h/200)});if(id==1){vec2 q=hw-abs(p.xy);float c=smoothstep(.34,.06,length(q))*smoothstep(.34,.58,g);m.a=mix(m.a,vec3(.05,.22,.19),c*${o.age??'.55'});m.m=mix(m.m,.1,c);m.r=mix(m.r,.75,c);}
      if(id==2){m.a*=.80+.40*fbm(p.xy*1.7)+.30*smoothstep(-hw.y,hw.y,p.y)+${f(o.lit||0)}*exp(-dot(p.xy-vec2(0,hw.y*.15),p.xy-vec2(0,hw.y*.15))/(hw.y*hw.y*.55));m.b=.012;}}else if(id==2&&${f(o.lit||0)}>0.){vec2 hw=vec2(${f(w/200)},${f(h/200)});float g=exp(-dot(p.xy,p.xy)/(hw.y*hw.y*.6));if(uStyle==1)m.a=mix(m.a,vec3(.97,.90,.74),g*.75);else{float a=atan(p.y+.1,p.x);m.a=mix(m.a,m.a*.6+vec3(.36,.34,.30),step(.5,fract(a/(PI/9.))));}}}`;
  const pal={...(o.fill?{night:[o.fill,dir==='a'?(o.metal??.15):0,dir==='a'?(o.metal?.36:.42):.6,o.metal?.05:0]}:{}),...(o.pal||{})};
  return render({glsl,q:{steps:60,step:1,far:6,sh:16,shmax:.6,aos:.6,eps:.0008},edge:.35},look,w,h,{cam:{ro:[0,0,4],ta:[0,0,0],ortho:1,zoom:200/h},ss:2,pal,line:o.line??look.line*.62});}
