// Paints pieces on a canvas as CanvasSurface.cs and ToolkitSurface.cs do in Unity, and measures the ink of the letters.
const tinted=new Map();
function tint(name,hex){const i=window.pics[name];if(!hex)return i;const k=name+hex;if(tinted.has(k))return tinted.get(k);
  const c=new OffscreenCanvas(i.width,i.height),g=c.getContext('2d');g.drawImage(i,0,0);g.globalCompositeOperation='multiply';g.fillStyle=hex;g.fillRect(0,0,i.width,i.height);g.globalCompositeOperation='destination-in';g.drawImage(i,0,0);tinted.set(k,c);return c;}
function nine(g,i,[x,y,w,h],[v,u]){if(!u){g.drawImage(i,x,y,w,h);return;}
  const f=Math.min(1,w/(2*u)),k=v?Math.min(1,h/(2*v)):1,X=[0,u,i.width-u,i.width],Y=[0,v,i.height-v,i.height],P=[x,x+u*f,x+w-u*f,x+w],Q=[y,y+v*k,y+h-v*k,y+h];
  for(let r=0;r<3;r++)for(let c=0;c<3;c++){const sw=X[c+1]-X[c],sh=Y[r+1]-Y[r],dw=P[c+1]-P[c],dh=Q[r+1]-Q[r];if(sw>0&&sh>0&&dw>0&&dh>0)g.drawImage(i,X[c],Y[r],sw,sh,P[c],Q[r],dw,dh);}}
window.paint=(pieces,W,H,words)=>{const c=document.querySelector('canvas');c.width=W;c.height=H;c.style.display='block';const g=c.getContext('2d');const out={};
  for(const p of pieces){const [x,y,w,h]=p.box;g.save();if(p.window){g.beginPath();g.rect(...p.window);g.clip();}
    if(p.turn){g.translate(x+w/2,y+h/2);g.rotate(p.turn*Math.PI/180);g.translate(-x-w/2,-y-h/2);}
    g.globalAlpha=p.alpha??1;if(p.dark)g.filter=`brightness(${1-p.dark})`; // as SheetCanvas.Light: so much of the painted color comes through
    if(p.kind==='Picture'){const i=tint(p.picture,p.tint);if(p.cover){const s=Math.max(w/i.width,h/i.height),sw=w/s,sh=h/s;g.drawImage(i,(i.width-sw)/2,(i.height-sh)/2,sw,sh,x,y,w,h);}else nine(g,i,p.box,p.slice);}
    else if(p.kind==='Ring'){if(p.share<=0){g.restore();continue;}g.save();g.beginPath();g.moveTo(x+w/2,y+h/2);g.arc(x+w/2,y+h/2,w,-Math.PI/2,-Math.PI/2+2*Math.PI*Math.min(1,p.share));g.closePath();g.clip();g.drawImage(tint(p.picture,p.tint),x,y,w,h);g.restore();}
    else{const e=p.role,text=p.text,col=p.color;g.font=`${e.size}px ${e.file}`;g.textBaseline='alphabetic';g.lineJoin='round';g.fontKerning='normal';
      let rows=[text];if(p.wrap){rows=[];for(const part of text.split('\n')){let r='';for(const word of part.split(' ')){const t=r?r+' '+word:word;if(r&&g.measureText(t).width>w){rows.push(r);r=word;}else r=t;}rows.push(r);}}
      const cap=g.measureText('H').actualBoundingBoxAscent,lead=e.size*1.2,top=p.wrap?y+(e.size*1.2-cap)/2:y+(h-cap)/2,lines=[];let cut=rows.length*lead>h+e.size*.4;
      if(e.slant)g.transform(1,0,-.21,1,.21*(top+cap),0);
      rows.forEach((r,n)=>{const m=g.measureText(r),pen=p.align==='left'?x:p.align==='right'?x+w-m.width:x+(w-m.width)/2,base=top+cap+n*lead;if(m.width>w+.5)cut=true;
        if(words){if(e.outline){g.strokeStyle=e.outline;g.lineWidth=2*e.width;if(e.shadow){g.strokeText(r,pen,base+e.shadow);}g.strokeText(r,pen,base);}g.fillStyle=col;g.fillText(r,pen,base);}
        lines.push([pen-m.actualBoundingBoxLeft,base-m.actualBoundingBoxAscent,m.actualBoundingBoxLeft+m.actualBoundingBoxRight,m.actualBoundingBoxAscent+m.actualBoundingBoxDescent].map(v=>Math.round(v*100)/100));});
      out[p.id]={lines,cut};}g.restore();}
  return out;};
