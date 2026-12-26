function rasterTriangles(points,indices,w,h,project,shade) {
  const depth=new Float32Array(w*h);depth.fill(-Infinity);
  const pixels=new Uint8ClampedArray(w*h*4), normals=new Float32Array(w*h*3);
  const verts=Array.from({length:points.length/3},(_,i)=>project([points[i*3],points[i*3+1],points[i*3+2]]));
  for(let k=0;k<indices.length;k+=3){
    const a=verts[indices[k]],b=verts[indices[k+1]],c=verts[indices[k+2]];
    const den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1]);
    if(Math.abs(den)<1e-8)continue;
    const minX=Math.max(0,Math.floor(Math.min(a[0],b[0],c[0]))),maxX=Math.min(w-1,Math.ceil(Math.max(a[0],b[0],c[0])));
    const minY=Math.max(0,Math.floor(Math.min(a[1],b[1],c[1]))),maxY=Math.min(h-1,Math.ceil(Math.max(a[1],b[1],c[1])));
    if(minX>maxX||minY>maxY)continue;
    const at=i=>[points[i*3],points[i*3+1],points[i*3+2]];
    const p=at(indices[k]),q=at(indices[k+1]),r=at(indices[k+2]);
    const n=unit(cross(sub(q,p),sub(r,p))), col=shade(n);
    for(let y=minY;y<=maxY;y++)for(let x=minX;x<=maxX;x++){
      const xx=x+.5,yy=y+.5;
      const u=((b[1]-c[1])*(xx-c[0])+(c[0]-b[0])*(yy-c[1]))/den;
      const v=((c[1]-a[1])*(xx-c[0])+(a[0]-c[0])*(yy-c[1]))/den,t=1-u-v;
      if(u<-.00001||v<-.00001||t<-.00001)continue;
      const z=u*a[2]+v*b[2]+t*c[2],i=y*w+x;
      if(z<depth[i]-1e-6)continue;
      depth[i]=z;const ink=shade.pixel?shade.pixel(col,a,b,c,u,v,t):col;
      pixels.set([ink[0],ink[1],ink[2],255],i*4);normals.set(n,i*3);
    }
  }
  return {depth,pixels,normals};
}
function drawMini(canvas,scene,angle,tint,texture=null,item=null) {
  const w=canvas.width,h=canvas.height, ctx=canvas.getContext("2d");
  const [yaw,elev]=({game:[0,45],front:[0,0],side:[90,0],back:[145,32]})[angle];
  const f=frame(scene,{yaw,elev,zoom:1,preset:angle==="game"?"game":"orbit"},w,h);
  const light=basis(view.lightDir,view.lightElev).eye;
  const project=p=>{
    const raw=p.map((v,i)=>scene.raw[i]+(v-scene.points[i])*scene.radius);
    return [w*(.5+dot(p,f.right)*f.x*.5),h*(.5-dot(p,f.up)*f.y*.5),dot(p,f.eye),
      texture&&item?.w?(raw[0]+(texture.frame?(texture.w-item.w)/2:0))/(texture.frame?texture.w:item.w):0,
      texture&&item?.h?((texture.frame?texture.h:item.h)+raw[1]-raw[2])/(texture.frame?texture.h:item.h):0];
  };
  const shade=n=>{
    const gain=.43+.56*Math.max(0,dot(n,light))+.08*Math.max(0,n[2]);
    return tint.map(v=>bound(Math.round(255*(v*gain+.025)),0,255));
  };
  if(angle==="game"&&texture&&item?.w&&item?.h)shade.pixel=(base,a,b,c,u,v,t)=>{
    const x=Math.floor((u*a[3]+v*b[3]+t*c[3])*texture.w);
    const y=Math.floor((u*a[4]+v*b[4]+t*c[4])*texture.h);
    if(x<0||y<0||x>=texture.w||y>=texture.h)return base;
    const i=(y*texture.w+x)*4,d=texture.data;
    if(d[i+3]<80)return base;
    const gain=bound((base[0]+base[1]+base[2])/540,.48,1.22);
    return [d[i],d[i+1],d[i+2]].map(v=>bound(Math.round(v*gain),0,255));
  };
  const result=rasterTriangles(scene.points,scene.indices,w,h,project,shade);
  ctx.putImageData(new ImageData(result.pixels,w,h),0,0);
}
function drawEdges(item,scene,img) {
  const canvas=by("edges"),ref=item.reference, w=bound(ref.width||img.naturalWidth,2,512),h=bound(ref.height||img.naturalHeight,2,512);
  canvas.width=w;canvas.height=h;
  const ctx=canvas.getContext("2d",{willReadFrequently:true});
  ctx.drawImage(img,0,0,w,h);
  const source=ctx.getImageData(0,0,w,h), rgba=source.data;
  let bits=null;
  if(ref.mask){const raw=atob(ref.mask);bits=Uint8Array.from(raw,c=>c.charCodeAt(0));}
  const native=i=>bits?!!(bits[i>>3]&(1<<(i&7))):rgba[4*i+3]>24;
  const raw=scene.raw;
  let project;
  if(ref.mode==="frame"&&item.w>0&&item.h>0){
    project=p=>[p[0]+(w-item.w)/2,h+p[1]-p[2],p[1]+p[2]];
  } else if(item.w>0&&item.h>0){
    project=p=>[p[0]/item.w*w,(item.h+p[1]-p[2])/item.h*h,p[1]+p[2]];
  } else {
    let l=Infinity,r=-Infinity,t=Infinity,b=-Infinity;
    for(let i=0;i<raw.length;i+=3){l=Math.min(l,raw[i]);r=Math.max(r,raw[i]);const y=raw[i+1]-raw[i+2];t=Math.min(t,y);b=Math.max(b,y);}
    const scale=Math.min(w*.94/Math.max(1,r-l),h*.94/Math.max(1,b-t));
    project=p=>[w/2+(p[0]-(l+r)/2)*scale,h/2+(p[1]-p[2]-(t+b)/2)*scale,p[1]+p[2]];
  }
  const mesh=rasterTriangles(raw,scene.indices,w,h,project,()=>[255,255,255]);
  const m=i=>Number.isFinite(mesh.depth[i]);
  const comparable=!!bits&&["native","visible","archive","frame","family-frame"].includes(ref.mode);
  const measured=comparable&&!["frame","family-frame"].includes(ref.mode)&&item.w===ref.width&&item.h===ref.height;
  let hit=0,miss=0,spill=0;
  const out=ctx.createImageData(w,h),dst=out.data;
  const lum=i=>.25*rgba[4*i]+.55*rgba[4*i+1]+.2*rgba[4*i+2];
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
    const i=y*w+x,n=native(i),g=m(i),neighbors=[];
    if(x>0)neighbors.push(i-1);if(x+1<w)neighbors.push(i+1);if(y>0)neighbors.push(i-w);if(y+1<h)neighbors.push(i+w);
    if(n&&g)hit++;else if(n)miss++;else if(g)spill++;
    const ne=comparable&&(n&&((x===0||x===w-1||y===0||y===h-1)||neighbors.some(j=>!native(j))));
    const ge=g&&((x===0||x===w-1||y===0||y===h-1)||neighbors.some(j=>!m(j)||
      (mesh.normals[3*i]*mesh.normals[3*j]+mesh.normals[3*i+1]*mesh.normals[3*j+1]+mesh.normals[3*i+2]*mesh.normals[3*j+2]<.88)));
    const artEdge=comparable&&n&&neighbors.some(j=>Math.abs(lum(i)-lum(j))>32);
    let color=[Math.round(lum(i)*.38+13),Math.round(lum(i)*.42+18),Math.round(lum(i)*.44+22),255];
    if(measured&&g&&!n)color=[125,48,88,255];
    else if(measured&&n&&g)color=[46,78,78,255];
    if(artEdge)color=[65,111,109,255];
    if(ne)color=[101,217,208,255];
    if(ge)color=measured&&!n?[255,114,173,255]:[255,196,109,255];
    dst.set(color,i*4);
  }
  ctx.putImageData(out,0,0);
  by("coverage").textContent=measured?
    "Projected pixels · "+hit.toLocaleString()+" overlap · "+miss.toLocaleString()+" game only · "+spill.toLocaleString()+" mesh only":
    ref.mode==="family-frame"?"Native furniture example · scaled mesh comparison for this family.":
    ref.mode==="frame"?"Native frame · mesh aligned at the base for visual inspection.":
    "Illustrative projection · no verified object silhouette for this reference.";
  canvas.dataset.ready=item.id;
}
let reviewTicket=0;
function updateReference(item) {
  const ref=item.reference,art=by("art"),ticket=++reviewTicket;
  const modes={native:"Native capture",visible:"Visible pixels",archive:"Archived capture",scene:"Scene capture",atlas:"Game texture",frame:"Native frame","family-frame":"Native family sample",representative:"Related example"};
  by("ref-badge").textContent=ref.fullImage?"Full native sprite":(modes[ref.mode]||ref.mode);
  by("reference-note").textContent=(ref.fullLocation||ref.location)+(ref.mode==="representative"?" · representative reference":"");
  by("coverage").textContent="Preparing comparison…";
  by("scene-toggle").hidden=!ref.photo;
  let sceneMode=false;
  by("scene-toggle").textContent="Show scene";
  const show=()=>{
    const img=new Image();
    img.onload=()=>{
      if(ticket!==reviewTicket)return;
      drawEdges(item,loaded,img);
      if(ref.mask&&["native","visible","archive","frame","family-frame"].includes(ref.mode)){
        const w=img.naturalWidth,h=img.naturalHeight,cnv=document.createElement("canvas");
        cnv.width=w;cnv.height=h;const ctx=cnv.getContext("2d",{willReadFrequently:true});ctx.drawImage(img,0,0);
        const texture={w,h,frame:ref.mode==="frame",data:ctx.getImageData(0,0,w,h).data};
        renderer.texture?.(img,item,ref);
        redraw();
        for(const c of document.querySelectorAll("[data-angle]"))drawMini(c,loaded,c.dataset.angle,rgb(families[item.category]),texture,item);
      }
    };
    img.onerror=()=>{if(ticket===reviewTicket)by("coverage").textContent="Reference image could not be displayed.";};
    img.src=ref.image;
  };
  art.alt=item.name+" full game sprite or labeled reference";art.src=ref.fullImage||ref.image;
  by("scene-toggle").onclick=()=>{
    sceneMode=!sceneMode;art.src=sceneMode?ref.photo:(ref.fullImage||ref.image);
    by("scene-toggle").textContent=sceneMode?"Show sprite":"Show scene";
  };
  show();
  const scene=loaded,tint=rgb(families[item.category]);
  for(const c of document.querySelectorAll("[data-angle]"))drawMini(c,scene,c.dataset.angle,tint);
}
