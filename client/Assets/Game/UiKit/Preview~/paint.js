// Paints pieces on a canvas as CanvasSurface.cs and ToolkitSurface.cs do in Unity, and measures the ink of the letters.
// Light is added and multiplied as light and not as the numbers of a file, because Unity does (ProjectSettings, m_ActiveColorSpace 1). With plain numbers each half transparent dark was up to 30 of 255 too
// dark here, and a dark color on a dark plate not dark enough (T-272: compared with Unity's own pictures of the parts). So each piece is drawn alone, and WebGL lays them over each other.
let mix;
function mixer(W,H){
  if(mix&&mix.W===W&&mix.H===H)return mix;
  const c=new OffscreenCanvas(W,H),gl=c.getContext('webgl2',{antialias:false,premultipliedAlpha:false,preserveDrawingBuffer:true});if(!gl)throw new Error('no WebGL 2 in this browser');
  const program=(v,f)=>{const q=gl.createProgram();for(const [t,src] of [[gl.VERTEX_SHADER,v],[gl.FRAGMENT_SHADER,f]]){const o=gl.createShader(t);gl.shaderSource(o,'#version 300 es\nprecision highp float;'+src);gl.compileShader(o);if(!gl.getShaderParameter(o,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(o));gl.attachShader(q,o);}gl.linkProgram(q);return q;};
  const corner='vec2 k=vec2(gl_VertexID&1,gl_VertexID>>1);';
  const lay=program('uniform vec4 box;uniform vec2 size;out vec2 at;void main(){'+corner+'at=k;vec2 q=(box.xy+k*box.zw)/size*2.-1.;gl_Position=vec4(q,0,1);}','uniform sampler2D t;uniform vec4 tint;in vec2 at;out vec4 o;void main(){o=texture(t,at)*tint;}');
  const show=program('out vec2 at;void main(){'+corner+'at=vec2(k.x,1.-k.y);gl_Position=vec4(k*2.-1.,0,1);}','uniform sampler2D t;in vec2 at;out vec4 o;void main(){vec3 c=texture(t,at).rgb;o=vec4(mix(c*12.92,1.055*pow(c,vec3(1./2.4))-.055,step(.0031308,c)),1);}');
  const texture=()=>{const t=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,t);for(const k of [gl.TEXTURE_MIN_FILTER,gl.TEXTURE_MAG_FILTER])gl.texParameteri(gl.TEXTURE_2D,k,gl.NEAREST);for(const k of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,k,gl.CLAMP_TO_EDGE);return t;};
  const paper=texture(),piece=texture(),frame=gl.createFramebuffer(),where=n=>gl.getUniformLocation(lay,n);gl.bindTexture(gl.TEXTURE_2D,paper);gl.texStorage2D(gl.TEXTURE_2D,1,gl.SRGB8_ALPHA8,W,H);gl.bindFramebuffer(gl.FRAMEBUFFER,frame);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,paper,0);
  const places={box:where('box'),size:where('size'),tint:where('tint')};gl.viewport(0,0,W,H);gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);
  const light=v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4;
  mix={W,H,
    begin(){gl.bindFramebuffer(gl.FRAMEBUFFER,frame);gl.clearColor(0,0,0,1);gl.clear(gl.COLOR_BUFFER_BIT);gl.useProgram(lay);gl.enable(gl.BLEND);gl.blendFuncSeparate(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA,gl.ONE,gl.ONE_MINUS_SRC_ALPHA);gl.uniform2f(places.size,W,H);},
    lay(from,x,y,hex,alpha){const t=hex?[1,3,5].map(i=>light(parseInt(hex.slice(i,i+2),16)/255)):[1,1,1];gl.bindTexture(gl.TEXTURE_2D,piece);gl.texImage2D(gl.TEXTURE_2D,0,gl.SRGB8_ALPHA8,gl.RGBA,gl.UNSIGNED_BYTE,from);gl.uniform4f(places.box,x,y,from.width,from.height);gl.uniform4f(places.tint,...t,alpha);gl.drawArrays(gl.TRIANGLE_STRIP,0,4);},
    end(onto){gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.disable(gl.BLEND);gl.useProgram(show);gl.bindTexture(gl.TEXTURE_2D,paper);gl.drawArrays(gl.TRIANGLE_STRIP,0,4);onto.drawImage(c,0,0);}};
  return mix;}
function nine(g,i,[x,y,w,h],[v,u]){if(!u){g.drawImage(i,x,y,w,h);return;}
  const f=Math.min(1,w/(2*u)),k=v?Math.min(1,h/(2*v)):1,X=[0,u,i.width-u,i.width],Y=[0,v,i.height-v,i.height],P=[x,x+u*f,x+w-u*f,x+w],Q=[y,y+v*k,y+h-v*k,y+h];
  for(let r=0;r<3;r++)for(let c=0;c<3;c++){const sw=X[c+1]-X[c],sh=Y[r+1]-Y[r],dw=P[c+1]-P[c],dh=Q[r+1]-Q[r];if(sw>0&&sh>0&&dw>0&&dh>0)g.drawImage(i,X[c],Y[r],sw,sh,P[c],Q[r],dw,dh);}}
window.paint=(pieces,W,H,words)=>{const c=document.querySelector('canvas');c.width=W;c.height=H;c.style.display='block';const m=mixer(W,H),all=c.getContext('2d'),out={};m.begin();
  for(const p of pieces){const [x,y,w,h]=p.box;
    // So much of the glass does it touch: letters reach out of their box, and so does what is turned.
    const word=p.kind!=='Picture'&&p.kind!=='Ring',more=p.turn?Math.abs(w-h)/2+Math.min(w,h)*.5+2:word?Math.max(40,p.text.length*p.role.size*.6-w)+20:1,[a0,b0,a1,b1]=[x-more,y-(word?60:more),x+w+more,y+h+(word?60:more)];
    const X0=Math.max(0,Math.floor(a0)),Y0=Math.max(0,Math.floor(b0)),X1=Math.min(W,Math.ceil(a1)),Y1=Math.min(H,Math.ceil(b1)),seen=X1>X0&&Y1>Y0;if(!seen&&!word)continue;
    const alone=new OffscreenCanvas(Math.max(1,X1-X0),Math.max(1,Y1-Y0)),g=alone.getContext('2d');g.translate(-X0,-Y0);g.save();if(p.window){g.beginPath();g.rect(...p.window);g.clip();}
    if(p.turn){g.translate(x+w/2,y+h/2);g.rotate(p.turn*Math.PI/180);g.translate(-x-w/2,-y-h/2);}
    if(p.dark)g.filter=`brightness(${1-p.dark})`; // as SheetCanvas.Light: so much of the painted color comes through
    if(p.kind==='Picture'){const i=window.pics[p.picture];if(p.cover){const s=Math.max(w/i.width,h/i.height),sw=w/s,sh=h/s;g.drawImage(i,(i.width-sw)/2,(i.height-sh)/2,sw,sh,x,y,w,h);}else nine(g,i,p.box,p.slice);}
    else if(p.kind==='Ring'){if(p.share<=0)continue;g.save();g.beginPath();g.moveTo(x+w/2,y+h/2);g.arc(x+w/2,y+h/2,w,-Math.PI/2,-Math.PI/2+2*Math.PI*Math.min(1,p.share));g.closePath();g.clip();g.drawImage(window.pics[p.picture],x,y,w,h);g.restore();}
    else{const e=p.role,text=p.text,col=p.color;g.font=`${e.size}px ${e.file}`;g.textBaseline='alphabetic';g.lineJoin='round';g.fontKerning='normal';
      let rows=[text];if(p.wrap){rows=[];for(const part of text.split('\n')){let r='';for(const word of part.split(' ')){const t=r?r+' '+word:word;if(r&&g.measureText(t).width>w){rows.push(r);r=word;}else r=t;}rows.push(r);}}
      const cap=g.measureText('H').actualBoundingBoxAscent,lead=e.size*1.2,top=p.wrap?y+(e.size*1.2-cap)/2:y+(h-cap)/2,lines=[];let cut=rows.length*lead>h+e.size*.4;
      if(e.slant)g.transform(1,0,-.21,1,.21*(top+cap),0);
      rows.forEach((r,n)=>{const m=g.measureText(r),pen=p.align==='left'?x:p.align==='right'?x+w-m.width:x+(w-m.width)/2,base=top+cap+n*lead;if(m.width>w+.5)cut=true;
        if(words){if(e.outline){g.strokeStyle=e.outline;g.lineWidth=2*e.width;if(e.shadow){g.strokeText(r,pen,base+e.shadow);}g.strokeText(r,pen,base);}if(e.fall&&!p.own){const f=g.createLinearGradient(0,base-cap,0,base);f.addColorStop(0,col);f.addColorStop(.35,col);f.addColorStop(1,e.fall);g.fillStyle=f;}else g.fillStyle=col;g.fillText(r,pen,base);}
        lines.push([pen-m.actualBoundingBoxLeft,base-m.actualBoundingBoxAscent,m.actualBoundingBoxLeft+m.actualBoundingBoxRight,m.actualBoundingBoxAscent+m.actualBoundingBoxDescent].map(v=>Math.round(v*100)/100));});
      out[p.id]={lines,cut};}g.restore();if(seen)m.lay(alone,X0,Y0,word?'':p.tint,p.alpha??1);}
  m.end(all);return out;};
