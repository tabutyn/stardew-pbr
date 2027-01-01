'use strict';
const $=s=>document.getElementById(s),esc=s=>String(s??'').replace(/[<>&"']/g,x=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;',"'":'&#39;'}[x])),fmt=s=>s.toLocaleString('en-US');
const option=(v,t)=>'<option value="'+esc(v)+'">'+esc(t)+'</option>',choose=(id,opts,def)=>{$(id).innerHTML=opts.map(o=>Array.isArray(o)?option(...o):option(o,o)).join('');if(def!=null)$(id).value=def};
const bytes=s=>{let t=atob(s),b=new Uint8Array(t.length);for(let i=0;i<t.length;i++)b[i]=t.charCodeAt(i);return b},unzip=async s=>new Response(new Blob([bytes(s)]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer();
const canv=(w,h=w)=>Object.assign(document.createElement('canvas'),{width:w,height:h}),ctx=c=>{let g=c.getContext('2d');g.imageSmoothingEnabled=false;return g};
const tag=(t,c)=>'<span class="tag"><i class="dot" style="background:'+c+'"></i>'+esc(t)+'</span>';
const btn=(id,fn)=>$(id).onclick=fn,clicks=(selector,fn)=>document.querySelectorAll(selector).forEach(el=>el.onclick=()=>fn(el));
let timer;function toast(t){$('toast').textContent=t;$('toast').hidden=false;clearTimeout(timer);timer=setTimeout(()=>$('toast').hidden=true,3400)}
function file(n,data){let a=document.createElement('a');a.href=URL.createObjectURL(new Blob([data]));a.download=n;a.click();setTimeout(()=>URL.revokeObjectURL(a.href),10000)}
function modal(title,body){$('dialogTitle').textContent=title;$('dialogBody').innerHTML=body;if(!$('dialog').open)$('dialog').showModal()}
btn('close',()=>$('dialog').close());
(async()=>{
let {records:maps,frames:F,art,stats,meshes,hash}=JSON.parse(new TextDecoder().decode(await unzip(DATA)));
const byName=new Map(maps.map(m=>[m.n,m])),colors=['#aebcb9','#2be0f4','#bd75fa','#ffd354','#ffac69','#8ba6cc','#96de86'],terrainRoles=['Ground','Base','Wall','Crest'];
const layerLabels=['Stairs','Other layer','Logic'],roomLabels=['Floor','Trim','Fixture','Surface','Overlay','Empty'],labels=[...terrainRoles,...layerLabels,...roomLabels];
colors.push('#c99448','#92694c','#248a7c','#85a1c7','#7e92b5','#cdd2d0');
const sources={'Authored':'#79eac3','Native':'#41cda6','Registered':'#fbd478','Snapshot':'#6be4ce','Candidate':'#dfadfc','My group':'#ff8870'};
const L='sprite-atlas-v1',caches=new Map,pixels=new Map;
let notes=[];try{notes=JSON.parse(localStorage.getItem(L)||'[]')}catch{}
let tab=0,m,sel,items=[],shown=[],season=2,layer='composite',mode='scene',numeric=false,tinted=false,edit=null,rows=[],back,S=$('scene'),terrainMap=$('terrainMap'),graphics=canv(1),mview={x:0,y:0,z:1},currentMesh,rotation={az:-.49,el:.52,z:1},loadNo=0;
const getArt=(f,se=season)=>f.s?.[se]||f.t,sourceName=(f,se=season)=>f.s?.[se]?f.a.replace(/^(spring|summer|fall|winter)_/i,['spring','summer','fall','winter'][se]+'_'):f.a;
function image(id,w=16,h=16){
 if(!id)return null;let key=id+':'+w;if(pixels.has(key))return pixels.get(key);
 let c=canv(w,h),a=bytes(art[id]);if(a.length!==4*w*h)return null;
 c.rgba=a;ctx(c).putImageData(new ImageData(new Uint8ClampedArray(a.buffer),w,h),0,0);
 if(pixels.size>4600)pixels.clear();pixels.set(key,c);return c;
}
function fitImg(c,img){let g=ctx(c);g.clearRect(0,0,c.width,c.height);if(!img)return;let z=Math.min(c.width/img.width,c.height/img.height);g.drawImage(img,(c.width-z*img.width)/2,(c.height-z*img.height)/2,img.width*z,img.height*z)}
function tile(k,M=m){return F[M.layers[Math.floor(k/M.N)]?.[k%M.N]]}
const pos=(p,M=m)=>[(p%M.N)%M.w,Math.floor((p%M.N)/M.w)], xy=(p,M=m)=>pos(p,M).join(', '),lname=(k,M=m)=>M.names[Math.floor(k/M.N)];
function prep(M){
 if(M.N)return;
 M.N=M.w*M.h;M.r=M.roles.map(bytes);M.parts=new Map(M.outTiles.map(a=>[a[1]*M.N+a[0],a]));M.anims=new Map(M.anim.map(([l,p,...fs])=>[l*M.N+p,fs]));
 if(M.roomRoles)for(const [role,cells] of Object.entries(M.roomRoles)){
   const index=labels.indexOf(role);
   for(const k of cells)M.r[Math.floor(k/M.N)][k%M.N]=index;
 }
 M.all=M.names.map((v,l)=>l);M.background=M.all.filter(l=>/^Back\d*$/.test(M.names[l]));M.visible=M.all.filter(l=>/^(Back|Front|AlwaysFront|Buildings)/.test(M.names[l]));
}
const deviceBuilder=window.webkit?.messageHandlers?.atlas;
let binaryFrames=true;
async function atlasFetch(path,request){
 if(!deviceBuilder)return fetch(path,request);
 if(path==='/render'&&binaryFrames){
   const {headers,frame}=JSON.parse(await deviceBuilder.postMessage('/frame\n'+request.body));
   try{
     const result=await fetch(frame,{signal:request.signal});
     if(!result.ok)throw Error('Expired frame');
     const data=await result.arrayBuffer();
     return {ok:true,headers:new Headers(headers),arrayBuffer:async()=>data}
   }catch(error){
     if(request.signal?.aborted)throw error;
     // Older WebKit may block cross-scheme reads from a file URL.
     binaryFrames=false;console.warn('Using compatible frame delivery',error)
   }
 }
 const {headers,data,error}=JSON.parse(await deviceBuilder.postMessage(path+'\n'+request.body));
 if(error)throw Error(error);
 return new Response(bytes(data),{headers})
}
// During camera motion adapt only sample density. A settled frame always
// uses the full viewport and the same published geometry, pose and picking.
function motionBudget(){
 const sizes=[256,320,400,480,560];
 let index=deviceBuilder?2:4,fast=0;
 return {get limit(){return sizes[index]},sample(elapsed){
   if(elapsed>35){index=Math.max(0,index-1);fast=0}
   else if(elapsed<15){if(++fast===6){index=Math.min(sizes.length-1,index+1);fast=0}}
   else fast=0
 }}
}
function present(canvas,image){
 if(canvas.width!==image.width)canvas.width=image.width;
 if(canvas.height!==image.height)canvas.height=image.height;
 ctx(canvas).putImageData(image,0,0)
}
const tablet=!!deviceBuilder||matchMedia('(pointer: coarse)').matches;
document.body.classList.toggle('tablet',tablet);
// Pencil taps do not always produce WebKit's compatibility mouse click.
// Handle taps directly. Leave drags to scrolling and canvas brush handlers.
if(tablet){
 let pen=null,suppress=null;
 function optionsFor(select){
   const box=document.createElement('dialog');
   box.className='penChoices';
   box.setAttribute('aria-label',select.getAttribute('aria-label')||'Choose an option');
   const close=document.createElement('button');close.textContent='Close';close.onclick=()=>box.close();
   box.append(close);
   let active;
   for(const option of select.options){
     if(option.hidden)continue;
     const b=document.createElement('button');
     b.textContent=option.label;b.disabled=option.disabled||option.parentElement.disabled;
     if(option.selected){active=b;b.className='on'}
     b.onclick=()=>{
       box.close();
       if(select.isConnected&&select.selectedIndex!==option.index){
         select.selectedIndex=option.index;
         select.dispatchEvent(new Event('change',{bubbles:true}))
       }
     };
     box.append(b)
   }
   box.onclose=()=>box.remove();
   box.onclick=e=>{if(e.target===box)box.close()};
   document.body.append(box);box.showModal();
   active?.scrollIntoView({block:'center'})
 }
 document.addEventListener('pointerdown',e=>{
   suppress=null;
   if(e.pointerType!=='pen'||e.button!==0)return;
   const b=e.target.closest('button,select,input[type=checkbox],label,#context');
   if(!b||b.disabled||b.tagName==='LABEL'&&!b.querySelector('input[type=checkbox]'))return;
   pen={b,id:e.pointerId,x:e.clientX,y:e.clientY};
   e.preventDefault()
 },true);
 document.addEventListener('pointercancel',e=>{if(e.pointerId===pen?.id)pen=null},true);
 document.addEventListener('pointerup',e=>{
   if(pen?.id!==e.pointerId)return;
   const {b,x,y}=pen;pen=null;
   e.preventDefault();suppress=performance.now();
   if(!b.isConnected||Math.hypot(x-e.clientX,y-e.clientY)>10)return;
   if(b.tagName==='SELECT')optionsFor(b);
   else if(b.id==='context')b.dispatchEvent(new MouseEvent('click',{clientX:x,clientY:y,bubbles:true}));
   else b.click()
 },true);
 document.addEventListener('click',e=>{
   if(e.isTrusted&&suppress!=null&&performance.now()-suppress<550){
     suppress=null;e.preventDefault();e.stopImmediatePropagation()
   }
 },true)
}
function padZoom(canvas){
 if(!tablet)return;
 const strip=document.createElement('div');strip.className='padZoom';
 for(const sign of [-1,1]){
   const b=document.createElement('button');b.textContent=sign<0?'−':'+';
   b.setAttribute('aria-label',sign<0?'Zoom out':'Zoom in');
   b.onclick=()=>{
     const r=canvas.getBoundingClientRect();
     canvas.dispatchEvent(new WheelEvent('wheel',{clientX:r.left+r.width/2,clientY:r.top+r.height/2,deltaY:-sign*100,cancelable:true}))
   };
   strip.append(b)
 }
 canvas.after(strip)
}
/*SCULPT*/
/*ORBIT*/
/*WORKSHOP*/
function role(k,M=m){
 let l=Math.floor(k/M.N);let r=M.r[l][k%M.N],f=tile(k,M);
 const assigned=orbit.role(f,M,l,k);
 if(M.roomRoles&&r)return assigned??r;
 if(assigned!=null)return assigned;
 if(f.kind==='Flight'||f.r==='Stairs')return 4;
 if(r)return r;
 if(M.parts.has(k))return 2;
 if(M.names[l].startsWith('Back'))return 0;
 return M.visible.includes(l)?5:6;
}
function layerName(n){return n.replace(/^Back(?=\d*$)/,'Background').replace(/^AlwaysFront/,'Always Front').replace(/(\D)(\d+)$/,'$1 $2')}
function layerValue(k,M=m){return lname(k,M).startsWith('Back')?'back':String(Math.floor(k/M.N))}
function layerOptions(M=m){return [['composite','Merged'],...(orbit.hosted?[['terrain','Terrain']]:[]),['back','Background'],...M.visible.filter(l=>!M.background.includes(l)).map(l=>[l,layerName(M.names[l])])]}
function keys(p,M=m,s=layer){
 if(s==='terrain')return M.owners?.[p]??[];
 let ls=s==='composite'?M.visible:s==='all'?M.all:s==='back'?M.background:[Number(s)];
 let a=[];for(let l of ls){if(M.layers[l]?.[p]){let k=l*M.N+p;a.push(k)}}return a
}
const label=(k,M=m)=>lname(k,M)+' #'+tile(k,M).i+' · '+xy(k,M);
const thumb=(id,size=40)=>'<canvas id="'+id+'" width="'+size+'" height="'+size+'" class="tile"></canvas>';
function paintTile(g,k,x,y,M=m,z=16,se=season){
 let f=tile(k,M);if(f)g.drawImage(image(getArt(f,se)),x,y,z,z)
}
function topTile(ks,M=m,u,v){
 for(let j=ks.length-1;j>=0;j--){
  const f=tile(ks[j],M);
  // A translucent shadow on Front must not take a wallpaper or floor pick.
  if(M.interior&&ks.length>1&&labels[role(ks[j],M)]==='Overlay')continue;
  if(!f.empty&&(u==null||image(getArt(f))?.rgba[4*(v*16+u)+3]>=(M.interior?128:1)))return ks[j]
 }
 return u==null?ks.at(-1):topTile(ks,M)
}
function makeMap(){
 back=canv(m.w*16,m.h*16);let g=ctx(back);
 for(let p=0;p<m.N;p++){
 let ks=keys(p,m,tab===1?(edit?$('editLayer').value:'composite'):layer),x=p%m.w*16,y=Math.floor(p/m.w)*16;
 if(!tab&&layer==='terrain'&&m.cuts?.has(p)){
   const mask=m.cuts.get(p);
   for(let i=0;i<256;i++){
     if(!mask[i])continue;
     const k=(mask[i]-1)*m.N+p,f=tile(k);
     if(!f)continue;
     const a=i%16,b=i>>4;
     g.drawImage(image(getArt(f)),a,b,1,1,x+a,y+b,1,1);
     if(tinted){g.fillStyle=colors[role(k)]+'78';g.fillRect(x+a,y+b,1,1)}
   }
   continue
 }
 for(let k of ks)paintTile(g,k,x,y);
 if(ks.length&&tinted&&tab===0){g.fillStyle=colors[role(topTile(ks))]+'78';g.fillRect(x,y,16,16)}
 }
 if(!tab)mountMap(back);
 if(tab===1&&!edit&&(mode!=='Authored'||items.length)){
   if(['Native','Snapshot','all'].includes(mode)){
    for(let e of items.filter(e=>e.g.a).sort((a,b)=>a.g.a.root[1]-b.g.a.root[1])){
    let a=e.g.a,im=image(a.art,a.w,a.h);if(im)g.drawImage(im,a.x,a.y);
    }
   }
   g.fillStyle='#06191380';g.fillRect(0,0,back.width,back.height);
   for(let e of shown)outline(g,e,1,0,0,sources[e.g.src],false);
 }
 draw();
}
function outline(g,e,z,sx,sy,c,active){
 if(!e?.pts)return;
 let d=16*z;
 g.fillStyle=c+(active?'55':'25');g.strokeStyle=c;g.lineWidth=active?2:1;g.beginPath();
 for(let p of e.pts){
   let x=p%m.w,y=Math.floor(p/m.w),u=x*d+sx,v=y*d+sy;
   g.fillRect(u,v,d,d);
   if(!e.pts.has(p-m.w)){g.moveTo(u,v);g.lineTo(u+d,v)}
   if(!e.pts.has(p+m.w)){g.moveTo(u,v+d);g.lineTo(u+d,v+d)}
   if(!x||!e.pts.has(p-1)){g.moveTo(u,v);g.lineTo(u,v+d)}
   if(x===m.w-1||!e.pts.has(p+1)){g.moveTo(u+d,v);g.lineTo(u+d,v+d)}
 }
 g.stroke();
}
function fit(center=false){
 let z=Math.min(S.width/(16*m.w),S.height/(16*m.h));mview={x:(S.width-m.w*16*z)/2,y:(S.height-m.h*16*z)/2,z};
 if(center&&sel)centerOn(sel,tab===0?2:1.35);else draw()
}
function selectionZoom(){
 // Show a single tile in context. A connected object fits its full bounds.
 return sel?.pts?12:Math.min(12,Math.min(S.width,S.height)/64)
}
function centerOn(e,z=mview.z,exact=false){
 let [x,y]=pos(e.p);let u=x*16+8,v=y*16+8;
 if(e.pts){let [a,b,c,d]=e.box;u=(a+c)*8;v=(b+d)*8;z=Math.min(z,S.width/(16*(c-a+3)),S.height/(16*(d-b+3)))}
 mview={z,x:S.width/2-u*z,y:S.height/2-v*z,margin:exact};clamp();draw()
}
function clamp(){
 let {z}=mview;for(let [a,k,size] of [['x',S.width,m.w],['y',S.height,m.h]]){
 let span=size*16*z;
 if(mview.margin){mview[a]=Math.round(Math.max(k/2-span,Math.min(k/2,mview[a])));continue}
 mview[a]=Math.round(span<k?(k-span)/2:Math.min(0,Math.max(k-span,mview[a])))
 }}
function zoom(f,x=S.width/2,y=S.height/2){
 let v=mview,z=Math.min(12,Math.max(.12,v.z*f));v.x=x-(x-v.x)*z/v.z;v.y=y-(y-v.y)*z/v.z;v.z=z;clamp();draw()
}
function border(g,x,y,w,h,c){g.lineWidth=4;g.strokeStyle='#102521';g.strokeRect(x,y,w,h);g.lineWidth=2;g.strokeStyle=c;g.strokeRect(x,y,w,h)}
let mapBuild=0,mapURL='';
function mountMap(c){
 let stamp=++mapBuild,el=$('land');el.setAttribute('width',c.width);el.setAttribute('height',c.height);
 requestAnimationFrame(()=>{
   if(stamp!==mapBuild||tab)return;
   c.toBlob(blob=>{
    if(stamp!==mapBuild||tab||!blob)return;
    let url=URL.createObjectURL(blob);el.setAttribute('href',url);
    if(mapURL)URL.revokeObjectURL(mapURL);mapURL=url;
   },'image/png')
 })
}
function paintMap(){
 const {x:sx,y:sy,z}=mview,d=16*z;
 $('scale').textContent=Math.round(z*100)+'%';
 $('world').setAttribute('transform','translate('+sx+' '+sy+') scale('+z+')');
 let hi='';
 if(sel){let [x,y]=pos(sel.p);let q=' x="'+(sx+x*d)+'" y="'+(sy+y*d)+'" width="'+d+'" height="'+d+'" fill="none" ';
 hi='<rect '+q+'stroke="#16342b" stroke-width="4"/><rect '+q+'stroke="#fffadd" stroke-width="2"/>'}
 $('selection').innerHTML=hi;
 let nums='';
 if(numeric&&d>=26){
   for(let y=Math.max(0,Math.floor(-sy/d));y<Math.min(m.h,(S.height-sy)/d);y++)
   for(let x=Math.max(0,Math.floor(-sx/d));x<Math.min(m.w,(S.width-sx)/d);x++){
    let k=topTile(keys(x+y*m.w));if(k==null)continue;
    let s=String(tile(k).i),w=Math.min(d-2,8*s.length+6);
    nums+='<g transform="translate('+(sx+(x+.5)*d)+' '+(sy+(y+.5)*d)+')"><rect x="'+(-w/2)+'" y="-9" width="'+w+'" height="18" rx="3" fill="#0e2821e6"/><text style="font-size:'+Math.min(13,Math.floor((w-3)/(s.length*.62)))+'px">'+s+'</text></g>'
   }
 }
 $('labels').innerHTML=nums;
}
function draw(){
 if(!m||!S.width)return;

 if(!back)return;
 if(!tab){paintMap();return}
 let g=ctx(graphics),{x:sx,y:sy,z}=mview,d=16*z;
 g.clearRect(0,0,S.width,S.height);g.drawImage(back,sx,sy,back.width*z,back.height*z);
 $('scale').textContent=Math.round(z*100)+'%';
 if(edit){
  let r=Math.max(0,Math.floor(-sy/d)),l=Math.max(0,Math.floor(-sx/d));
  for(let y=r;y<Math.min(m.h,(S.height-sy)/d);y++)for(let x=l;x<Math.min(m.w,(S.width-sx)/d);x++){
   let u=sx+x*d,v=sy+y*d;
   g.strokeStyle='#f0ffff55';g.lineWidth=1;g.strokeRect(u,v,d,d);
  }
 }
 if(edit){for(let k of edit){let [x,y]=pos(k);border(g,sx+x*d,sy+y*d,d,d,'#ffcd76')}}
 else if(tab===1&&sel){outline(g,sel,z,sx,sy,'#ffeb88',true)}
}
const stageP=e=>{let x=Math.floor((e.offsetX-mview.x)/mview.z/16),y=Math.floor((e.offsetY-mview.y)/mview.z/16);return x>=0&&y>=0&&x<m.w&&y<m.h?y*m.w+x:-1};
let drag;
S.onpointerdown=e=>{if(drag)return;S.setPointerCapture(e.pointerId);drag={id:e.pointerId,x:e.offsetX,y:e.offsetY,v:{...mview},rot:{...rotation}}};
S.onpointermove=e=>{
 if(drag){if(e.pointerId!==drag.id)return;let dx=e.offsetX-drag.x,dy=e.offsetY-drag.y;
  if(Math.hypot(dx,dy)>(e.pointerType==='pen'?7:4))drag.moved=true;
  if(drag.moved){mview.x=drag.v.x+dx;mview.y=drag.v.y+dy;clamp();draw()}return
 }

 let p=stageP(e);$('hud').textContent=p<0?'':xy(p)+'  '+keys(p,m,tab===0?layer:'composite').map(k=>'#'+tile(k).i).join('  /  ')
};
S.onpointerleave=()=>{$('hud').textContent=''};
S.onpointercancel=S.onlostpointercapture=e=>{if(e.pointerId===drag?.id)drag=null};
S.onpointerup=e=>{if(e.pointerId!==drag?.id)return;let moved=drag.moved;drag=null;if(moved)return;let p=stageP(e);if(p<0)return;
 if(edit){let k=topTile(keys(p,m,$('editLayer').value),m,Math.floor((e.offsetX-mview.x)/mview.z)%16,Math.floor((e.offsetY-mview.y)/mview.z)%16);if(k==null||tile(k).empty||m.anims.has(k)){toast('Pick a static sprite on this layer.');return}edit.has(k)?edit.delete(k):edit.add(k);editState();draw();return}
 if(tab===0){let ks=keys(p),u=Math.floor((e.offsetX-mview.x)/mview.z)%16,v=Math.floor((e.offsetY-mview.y)/mview.z)%16,k=topTile(ks,m,u,v);
 if(layer==='terrain'&&m.cuts?.has(p)){
   const l=m.cuts.get(p)[16*v+u];if(!l)return;k=(l-1)*m.N+p
 }
 let visible=ks.filter(t=>!tile(t).empty);
 if(sel?.p===p&&visible.includes(sel.k)&&visible.length>1)k=visible[(visible.indexOf(sel.k)+visible.length-1)%visible.length];if(k!=null)pick(k);else toast('No tile here on this layer.')}
 else{let hit=shown.filter(a=>a.pts.has(p));if(hit.length)select(hit[(hit.indexOf(sel)+1)%hit.length],false);else toast('No group here in this source. Try another source or group tiles.')}
};
S.onwheel=e=>{e.preventDefault();let f=e.deltaY<0?1.2:1/1.2;zoom(f,e.offsetX,e.offsetY)};
btn('minus',()=>zoom(1/1.3));btn('plus',()=>zoom(1.3));btn('fit',()=>fit());btn('scale',()=>zoom(1/mview.z));
btn('fitSelection',()=>{if(sel)centerOn(sel,selectionZoom(),true)});
btn('numbers',()=>{numeric=!numeric;$('numbers').classList.toggle('on',numeric);if(numeric&&mview.z<2.6&&sel)centerOn(sel,2.6);draw()});
btn('colors',()=>{tinted=!tinted;$('colors').classList.toggle('on',tinted);makeMap()});
function artFor(e){
 if(tab===0)return image(getArt(F[e.f]));
 if(tab===1){
 if(e.g.a){let a=e.g.a;return sourceFrame(a)||image(a.art,a.w,a.h)}
 if(e.thumb)return e.thumb;
 let [x,y,r,b]=e.box,a=canv((r-x)*16,(b-y)*16),g=ctx(a);
 for(let k of e.g.keys){let [u,v]=pos(k);paintTile(g,k,(u-x)*16,(v-y)*16)}return e.thumb=a
 }
 return image(e.a.art,e.a.w,e.a.h)
}
function list(){
 let box=$('items'),start=Math.max(0,Math.floor(box.scrollTop/58)-2),end=Math.min(shown.length,start+Math.ceil(box.clientHeight/58)+5);
 box.querySelectorAll('button,.none').forEach(a=>a.remove());if(!shown.length){box.insertAdjacentHTML('beforeend','<div class="none">No matches</div>');return}
 for(let i=start;i<end;i++){
 let e=shown[i],b=document.createElement('button');b.style.top=58*i+'px';if(sel===e)b.className='active';
 b.title=tab?e.t+' · '+e.sub:e.t;
 if(!tab&&m.interior)b.title=F[e.f].a+' · '+layerName(lname(e.k));
 if(!tab)b.innerHTML='<canvas width="40" height="40" class="tile"></canvas><span class="idtxt grow">#'+F[e.f].i+'</span><span class="rolename"><i class="dot" style="background:'+colors[labels.indexOf(e.cat)]+'"></i>'+esc(e.cat)+'</span>';
 else b.innerHTML='<canvas width="40" height="40" class="tile"></canvas><span class="grow cut">'+esc(e.t)+'<small class="cut">'+esc(e.sub)+'</small></span><span class="sub">'+esc(audit(e)?.length??e.count)+'</span>';
 fitImg(b.firstChild,(tab===1&&sourceFrame(e.g.a))||artFor(e));b.onclick=()=>chooseEntry(e,true);box.appendChild(b)
 }}
$('items').onscroll=list;
function structural(k,M=m){
 const l=Math.floor(k/M.N),f=tile(k,M),r=f?orbit.role(f,M,l):null;
 return r==null?M.r[l][k%M.N]:r>0&&r<4
}
function overlaps(k,M=m){
 let p=k%M.N;return M.all.filter(l=>structural(l*M.N+p,M)).map(l=>l*M.N+p)
}
function changed(k,M=m){let a=M.parts.get(k);return !!(a?.[2]&&a[3]&&a[2]!==a[3])}
function audit(e){
 let f=$('filter').value;
 if(tab||!e?.sites||!['Stacked cliff layers','Different cliff IDs','No cliff placement','Placed heights differ'].includes(f))return;
 return e.sites.filter(k=>{
 if(f==='Placed heights differ')return changed(k);
 if(!structural(k))return false;
 let group=overlaps(k);if(f==='No cliff placement')return !group.some(t=>m.parts.has(t));if(f==='Stacked cliff layers')return group.length>1;
 return new Set(group.map(x=>tile(x).a+'#'+tile(x).i)).size>1
 })
}
function filtered(reset=true){
 let q=tab?$('query').value.trim().toLowerCase():'',f=$('filter').value;
 shown=items.filter(e=>(!q|| ((e.t+' '+e.sub+' '+e.search).toLowerCase().includes(q)))&&(f==='All'||e.cat===f||audit(e)?.length||f==='Multiple tiles'&&e.pts?.size>1));
 $('spacer').style.height=(58*shown.length)+'px';if(reset)$('items').scrollTop=0;

 list()
}
function refilter(){filtered();
 if(tab===1&&!edit)makeMap();
 if(!shown.length){select(null,false);return}
 if(!shown.includes(sel)||audit(shown[0]))chooseEntry(shown[0],true);else draw()
}
function chooseEntry(e,go){let list=audit(e);if(list?.length){e.k=list[0];e.p=e.k%m.N}select(e,go)}
$('query').oninput=refilter;$('filter').onchange=refilter;
function reveal(){
 let i=shown.indexOf(sel),b=$('items');if(i>=0&&(i*58<b.scrollTop||(i+1)*58>b.scrollTop+b.clientHeight))b.scrollTop=Math.max(0,i*58-b.clientHeight*.33);list()
}
function groupEntry(g,i){
 let pts=new Set(g.a?.tiles||g.keys.map(k=>k%m.N));if(!pts.size)return null;
 let left=m.w,right=0,top=m.h,bot=0;
 for(let k of pts){let [x,y]=pos(k);left=Math.min(x,left);top=Math.min(y,top);right=Math.max(right,x+1);bot=Math.max(bot,y+1)}
 return {g,p:[...pts][0],pts,box:[left,top,right,bot],t:g.label==='Cottage'?'Farmhouse':g.label.replace(/([a-z])([A-Z])/g,'$1 $2'),sub:g.a?.whole?g.cat+' · '+g.a.whole.tx+', '+g.a.whole.ty:g.src+' · '+left+', '+top,count:pts.size+' t',cat:g.cat,search:g.cat+' '+g.keys.map(k=>tile(k)?.i).join(' '),i}
}
function updateItems(){
 items=[];
 if(tab===0){
 let lookup=new Map;
 for(let p=0;p<m.N;p++)for(let k of keys(p)){
 let f=tile(k),r=role(k),id=m.layers[Math.floor(k/m.N)][p],key=id+'|'+r+(m.interior?'|'+lname(k):'');
 if(!lookup.has(key))lookup.set(key,{f:id,k,p,sites:[],t:'#'+f.i+'  ·  '+labels[r],cat:labels[r],sub:'',search:''});
 lookup.get(key).sites.push(k);
 }
 items=[...lookup.values()].sort((a,b)=>F[a.f].i-F[b.f].i);items.forEach(x=>x.count=x.sites.length);
 let cats=new Set(items.map(e=>e.cat));
 const options=(name,entries)=>{
   const visible=entries.filter(x=>cats.has(x));
   return visible.length?'<optgroup label="'+name+'">'+visible.map(x=>option(x,x)).join('')+'</optgroup>':''
 };
 $('filter').innerHTML=option('All','All tiles')+(m.interior?options('Room sprites',['Wall',...roomLabels]):options('Terrain roles',terrainRoles))+options('Other content',layerLabels);
 if(!m.interior&&terrainRoles.slice(1).some(x=>cats.has(x))){
   const checks=['Stacked cliff layers','Different cliff IDs','No cliff placement','Placed heights differ'];
   $('filter').insertAdjacentHTML('beforeend','<optgroup label="Checks">'+checks.map(x=>option(x,x)).join('')+'</optgroup>');
 }
 }else if(tab===1){
 let user=notes.filter(n=>n.type==='group'&&n.map===m.n&&n.tiles?.length).map(n=>({label:n.note||'My group',src:'My group',cat:'My group',keys:n.tiles.map(t=>m.names.indexOf(t.layer)*m.N+t.y*m.w+t.x).filter(k=>k>=0&&tile(k))}));
 items=workshop.groups().concat(user,m.groups).map(groupEntry).filter(x=>x&&(mode==='all'||x.g.src===mode)).sort((a,b)=>b.pts.size-a.pts.size);
 choose('filter',[['All','All object types'],'Multiple tiles',...(m.interior?['Fixtures']:[]),'Buildings','Vegetation','Fences','Other','Unassigned','My objects','My group'])
 }
 $('query').value='';filtered()
}
// Layer controls change visibility only. A tile key includes the original
// layer as well as the cell. Rebind to that exact occurrence in a new list,
// or keep the inspector and map marker when this layer cannot show it.
function refreshLayer(){
 const k=sel?.k,query=$('query').value,filter=$('filter').value;
 updateItems();
 if([...$('filter').options].some(o=>o.value===filter))$('filter').value=filter;
 $('query').value=query;filtered(false);
 if(k!=null){
   const entry=items.find(e=>e.sites.includes(k));
   if(entry){entry.k=k;entry.p=k%m.N;sel=entry}
   reveal()
 }
 makeMap();draw()
}
function resetMap(keep=false){
 orbit.reset(keep);
 edit=null;$('newGroup').disabled=$('origin').disabled=false;drag=null;sel=null;currentMesh=null;loadNo++;$('editBar').hidden=true;
 $('hud').textContent='';m=byName.get($('map').value);prep(m);
 $('layerControls').hidden=!!tab;$('query').hidden=!tab;
 S.replaceChildren(tab===0?terrainMap:graphics);
 $('originbar').hidden=!tab;$('newGroup').hidden=tab!==1;
 let natives=m.groups.some(g=>g.a?.whole);
 if(tab===1&&mode==='Native'&&!natives)mode='all';
 $('season').disabled=tab===1&&['Native','Snapshot','all'].includes(mode)&&!!m.live;
 if($('season').disabled)season=['Spring','Summer','Fall','Winter'].indexOf(m.live);
 else season=+($('season').dataset.last||'2');$('season').value=season;
 if(tab===0){
 choose('layer',layerOptions(),layer);
 if(!$('layer').value)layer=$('layer').value='back';
 }else if(tab===1)choose('origin',[['Authored','My objects'],...(natives?[['Native','Complete']]:[]),['all','All sources'],['Snapshot','Captures'],['Registered','Registered'],['Candidate','Atlas candidates'],['My group','My groups']],mode);
 $('query').placeholder='Search type or tile';
 updateItems();
 let e=items[0];
 if(!tab){
  let center=(keep&&mview.z)?[Math.floor((S.width/2-mview.x)/(mview.z*16)),Math.floor((S.height/2-mview.y)/(mview.z*16))]:[Math.floor(m.w/2),Math.floor(m.h/2)];
  let k=sel?.k,dist=Infinity;
  if(!keep&&m.n==='Farm')center=layer==='composite'?[48,3]:[40,9];
  for(let a of items)for(let site of a.sites){
   let [x,y]=pos(site),d=(x-center[0])**2+(y-center[1])**2+(F[a.f].empty?1e7:0)+(layer==='composite'&&site!==topTile(keys(site%m.N))?0.1:0);
   if(d<dist){dist=d;e=a;k=site}
  }
  if(e){e.k=k;e.p=k%m.N}
 }
 if(tab===1)e=items.find(x=>x.cat==='Buildings'&&x.g.a?.name==='Cottage')||items.find(x=>x.g.src==='Registered'&&x.pts.size>1)||e;
 sel=e;
 {makeMap();if(!keep){fit();if(tab===0&&m.n==='Farm'&&e)centerOn(e,Math.max(1.25,S.width/(16*37)));if(tab===0&&numeric&&e)centerOn(e,2.8);if(tab===1&&mode!=='Authored'&&e)centerOn(e,1.4)}}
 select(e,false);
 orbit.terrain();
}
function select(e,go){
 if(edit)return;
 sel=e;$('fitSelection').disabled=!e;currentMesh=null;loadNo++;
 if(e&&go)centerOn(e,Math.max(mview.z,tab?1.65:numeric?2.75:1.8));else draw();
 if(!e){
   $('aside').innerHTML=!tab?'':mode==='Authored'&&!items.length?
    '<section class="stack"><h2>No objects yet</h2><p>Choose New object, then pick sprites from one or more layers.</p><small>Registered objects remain available under Source.</small></section>':
    '<section><h2>No matches</h2><p class="sub">Try another filter or source.</p></section>';
   return
 }
 reveal();$('aside').scrollTop=0;
 if(tab===0){inspect();orbit.selected(go)}if(tab===1)groupInfo();
}
function pick(k){
 let e=items.find(t=>t.sites?.includes(k));if(!e)return;
 e.k=k;e.p=k%m.N;
 if(!shown.includes(e)||(audit(e)&&!audit(e).includes(k))){$('filter').value='All';$('query').value='';filtered()}
 select(e,false)
}
function jump(M,k){
 if(m!==M||!keys(k%M.N,M,layer).includes(k)){
 $('map').value=M.n;if(layer!=='composite')layer=layerValue(k,M);resetMap()
 }
 pick(k);centerOn(sel,Math.max(mview.z,numeric?2.6:1.7));orbit.center()
}
$('map').onchange=()=>{if(!tab&&!['composite','terrain'].includes(layer)){let next=byName.get($('map').value);let target=layer==='back'?-1:next.names.indexOf(m.names[+layer]);layer=target<0?'back':String(target)}resetMap()};
$('layer').onchange=()=>{
 layer=$('layer').value;
 orbit.reset(true);refreshLayer();orbit.terrain()
};
$('season').onchange=()=>{let old=sel?.k;$('season').dataset.last=$('season').value;resetMap(true);if(!tab&&old!=null)pick(old)};
$('origin').onchange=()=>{mode=$('origin').value;resetMap()};
clicks('[data-tab]',el=>{tab=+el.dataset.tab;mode=tab===1?'Authored':'scene';if(!tab&&!['composite','terrain','back'].includes(layer)&&!m.visible.includes(+layer))layer='back';document.querySelectorAll('[data-tab]').forEach(x=>x.classList.toggle('active',x===el));resetMap()});
function section(title,body){return '<section><div class="eyebrow sectiontitle">'+esc(title)+'</div>'+body+'</section>'}
function heading(t,sub,more){return '<section><div class="row">'+thumb('hero',64)+'<div class="grow"><h2>'+esc(t)+'</h2><small>'+esc(sub)+'</small>'+more+'</div></div></section>'}
function family(f){return f.a.replace(/^(spring|summer|fall|winter)_/i,'')}
let hits=[],hidx=0,hitId='';
function locations(){
 const f=F[sel.f],id=f.i,key=family(f)+'#'+id,match=i=>i&&F[i].i===id&&family(F[i])===family(f);
 if(key!==hitId){
 hits=[];hitId=key;
 for(let M of maps){
  let n=M.w*M.h;
  for(let [l,a] of M.layers.entries()){
   if(!/^(Back|Front|AlwaysFront|Buildings)/.test(M.names[l]))continue;
   for(let p=0;p<n;p++)if(match(a[p]))hits.push({M,k:l*n+p,i:a[p]})
  }
  for(let [l,p,start,...rest] of M.anim)if(/^(Back|Front|AlwaysFront|Buildings)/.test(M.names[l]))for(let i of new Set(rest))if(i!==start&&match(i))hits.push({M,k:l*n+p,i,animated:true})
 }
 }
 let local=[],other=[];
 for(let h of hits)(h.M===m?local:other).push(h);
 rows=local.concat(other);
 hidx=Math.max(0,rows.findIndex(x=>x.M===m&&x.k===sel.k&&x.i===sel.f));
}
function inspect(){
 locations();
 let f=F[sel.f],k=sel.k,r=role(k);
 $('aside').innerHTML='<section class="row tileTitle">'+thumb('hero',64)+'<div class="grow"><h2>#'+f.i+' · '+esc(labels[r])+'</h2>'+
 '</div></section>'+
 '<section class="stack preview"><canvas id="context" width="352" height="352" aria-label="Selected tile and its neighbors"></canvas><div class="row tight"><button id="prev" aria-label="Previous location">‹</button><select id="place" aria-label="Location" class="grow"></select><button id="next" aria-label="Next location">›</button></div><div id="other" class="row" hidden><button id="jump" class="mini grow">Open here ↗</button></div></section>'+
 '<section id="wirepanel" class="wirepanel"></section>';
 fitImg($('hero'),artFor(sel));
 btn('prev',()=>hit(hidx-1));btn('next',()=>hit(hidx+1));$('place').onchange=()=>hit(+$('place').value);
 $('prev').disabled=$('next').disabled=rows.length===1;
 btn('jump',()=>{let x=rows[hidx];jump(x.M,x.k);if(x.animated)toast('Animated location. The map shows its first frame.')});
 $('context').onclick=e=>{let a=rows[hidx],M=a.M,[x,y]=pos(a.k,M),u=x-5+Math.floor(e.offsetX*11/e.target.clientWidth),v=y-5+Math.floor(e.offsetY*11/e.target.clientHeight);if(u<0||v<0||u>=M.w||v>=M.h)return;
 let p=v*M.w+u,other=Math.floor(a.k/M.N)*M.N+p,k=p===a.k%M.N?a.k:layer==='composite'?topTile(keys(p,M,'composite'),M):tile(other,M)?other:topTile(keys(p,M,'composite'),M);if(k!=null)jump(M,k)};
 hit(hidx);
}
function hit(i){
 hidx=(i+rows.length)%rows.length;let a=rows[hidx];if(!a)return;
 let {M,k}=a;prep(M);let f=F[a.i];$('other').hidden=(M===m&&k===sel.k&&!a.animated);
 let start=Math.floor(hidx/250)*250;
 if($('place').dataset.page!=start||!$('place').options.length){
  $('place').dataset.page=start;$('place').innerHTML=(start?option(start-1,'← Earlier locations'):'')+rows.slice(start,start+250).map((h,j)=>{prep(h.M);return option(j+start,h.M.n+' ('+xy(h.k,h.M)+')'+(overlaps(h.k,h.M).length>1?' · '+layerName(lname(h.k,h.M)):'')+(h.animated?' · animated':''))}).join('')+(start+250<rows.length?option(start+250,'More locations →'):'')
 }
 $('place').value=hidx;
 let [x,y]=pos(k,M),g=ctx($('context'));g.fillStyle='#1b302b';g.fillRect(0,0,352,352);
 for(let u=-5;u<=5;u++)for(let v=-5;v<=5;v++){
   let xx=x+u,yy=y+v;if(xx<0||yy<0||xx>=M.w||yy>=M.h)continue;
   let p=yy*M.w+xx,X=(u+5)*32,Y=(v+5)*32;
   for(let t of keys(p,M,'composite'))paintTile(g,t,X,Y,M,32);
   if(!u&&!v){if(!f.empty){g.fillStyle='#0b1f1a';g.fillRect(X,Y,32,32);g.drawImage(image(getArt(f)),X,Y,32,32)}}
   else{g.fillStyle='#12271d38';g.fillRect(X,Y,32,32)}
 }
 border(g,160,160,32,32,'#ffe471');
 if(M.interior)orbit.roomSelection(M,k,f,a.animated);
 showTerrain(f,M,k);
}
const layerColor={Buildings:'#ffbd55',Front:'#56dccc',Front2:'#66cbfa',AlwaysFront:'#b999ff',AlwaysFront2:'#ff8bb9'};
function sourceFrame(a){
 const f=a?.whole;
 if(f)return image(f.art,f.w,f.h);
}
function alignedCapture(a){
 const f=a.whole,c=canv(f.w,f.h);
 ctx(c).drawImage(image(a.art,a.w,a.h),a.x-f.x,a.y-f.y);return c
}
function partView(a,layer){
 let f=a.whole,c=canv(f.w*4,f.h*4),g=ctx(c);
 g.globalAlpha=.16;g.drawImage(sourceFrame(a),0,0,c.width,c.height);g.globalAlpha=1;
 for(let part of f.parts){
  if(layer&&layer!==part.Layer)continue;
  let x=part.X*16-f.x,y=part.Y*16-f.y;
  g.drawImage(sourceFrame(a),x,y,16,16,x*4,y*4,64,64);
  g.strokeStyle=layerColor[part.Layer]||'#91dcef';g.lineWidth=3;
  g.strokeRect(x*4+1.5,y*4+1.5,61,61)
 }
 return c
}
function logNeighbors(g){
 if(!g.a?.whole?.key.startsWith('log:')||!g.a.whole.offset)return [];
 let f=g.a.whole,bits=+f.key.split(':')[2],neighbors=[];
 for(let [bit,other,dx,dy] of [[1,2,-1,0],[2,1,1,0],[4,8,0,-1],[8,4,0,1]]){
  if(!(bit&bits))continue;
  let near=m.groups.find(x=>x.a?.whole?.key.startsWith('log:')&&x.a.whole.tx===f.tx+dx&&x.a.whole.ty===f.ty+dy&&(+x.a.whole.key.split(':')[2]&other));
  if(near?.a.whole.offset)neighbors.push(near.a)
 }
 return neighbors
}
function openObject(M,g){
 $('map').value=M.n;document.querySelector('[data-tab="1"]').click();
 const source=g.fixture?'Registered':'Native';
 if(mode!==source){mode=source;resetMap()}
 let entry=items.find(e=>e.g===g);
 if(entry)select(entry,true)
}
function groupInfo(){
 let {g,pts}=sel,a=g.a,b=sel.box,f=a?.whole,neighbors=logNeighbors(g);
 const native=!!f,layers=[...new Set(f?.parts.map(p=>p.Layer)||[])];
 let desc=g.drawing?'This drawing uses '+g.drawing.steps.length+' operations. '+(g.drawing.repeat?'Every complete match on this map uses it.':'It applies only here.'):g.fixture?'These layers form one placed object in the room. Select a member to inspect its source sprite.':g.src==='Snapshot'?'Visible pixels in this capture. Map tiles underneath may belong to other objects.':g.src==='Registered'?'These tiles match the object registration.':'These tiles '+(g.src==='My group'?'are a saved grouping proposal.':'are a proposed group based on map and atlas adjacency.');
 let objectTitle=native?g.cat+' · '+f.tx+', '+f.ty:g.src+' · '+g.cat;
 let layerTags=layers.map((l,i)=>'<button data-paint="'+i+'"><i style="background:'+(layerColor[l]||'#91dcef')+'"></i>'+esc(l)+' <b>'+f.parts.filter(t=>t.Layer===l).length+'</b></button>').join('');
 $('aside').innerHTML=heading(sel.t,objectTitle,native?'<small>'+esc(m.live)+' · '+f.w+' × '+f.h+' px</small>':'<small>'+pts.size+(a?' visible tiles · ':' tiles · ')+b[0]+', '+b[1]+'</small>')+
 section(native?'Object artwork':g.src==='Snapshot'?'Visible pixels':'Group artwork',(native?'<div class="artflip"><button id="sourceBtn" class="on">Complete</button><button id="visibleBtn">Visible</button>'+(layers.length?'<button id="partBtn">Layers</button>':'')+'</div>':'')+'<canvas id="cut" width="640" height="360" class="checker" style="width:100%;border-radius:7px"></canvas><small id="artdesc" style="margin-top:6px">'+esc(desc)+'</small>'+(layers.length?'<div class="partTags">'+layerTags+'</div>':''))+
 (g.fixture||g.drawing?.steps.length?'<section id="wirepanel" class="wirepanel"></section>':a?.shape?'<section id="wirepanel" class="wirepanel"><div class="row wirehead"><span class="eyebrow grow">3D wireframe</span>'+(f?.caster?'<button id="casterMesh">Shadow mesh</button>':'')+(neighbors.length?'<button id="joinMesh" aria-pressed="false">Show joins</button>':'')+'<button id="expandMesh">Expand</button></div><div id="meshbox"><canvas id="model" tabindex="0" aria-label="Rotatable mesh" title="Drag to rotate · Scroll to zoom · Double click to reset"></canvas></div><div class="row spread wirefoot"><span id="metrics"></span><button id="obj" class="mini">Save OBJ ↓</button></div></section>':'')+
 (native&&!layers.length?section('Game placement','<small>'+esc(a.asset||f.key)+'<br>Building tile '+f.tx+', '+f.ty+'</small>'):
 section((native?'Layer members':a?'Overlapping tiles':'Group members')+' · '+g.keys.length,'<div class="layers" id="members"></div>'+(!native?'<div class="row" style="margin-top:8px"><button id="amend">Edit tile group</button></div>':'')));
 fitImg($('hero'),artFor(sel));fitImg($('cut'),artFor(sel));
 if(g.fixture||g.drawing?.steps.length)showTerrain(tile(g.keys[0]),m,g.keys[0]);
 else sculpt.clear();
 if(native){
  function view(id,layer){
   for(let name of ['sourceBtn','visibleBtn','partBtn'])$(name)?.classList.toggle('on',id===name);
   document.querySelectorAll('[data-paint]').forEach(el=>el.classList.toggle('on',id==='partBtn'&&layers[+el.dataset.paint]===layer));
   const im=id==='sourceBtn'?sourceFrame(a):id==='visibleBtn'?alignedCapture(a):partView(a,layer);
   fitImg($('cut'),im);
   let restored=g.cat==='Fences'&&f.parts.every(p=>[383,384,385,434].includes(p.Tile));
   $('artdesc').textContent=id==='partBtn'?(layer||'Mapped tiles')+' highlighted. Faint areas complete the source sprite.':
       id==='visibleBtn'?fmt(f.visible)+' pixels visible in this view. The mesh stays intact.':
       restored?'The lower log continues under foliage. Its matching upper rail is restored.':
       g.cat==='Fences'?(neighbors.length+' connected '+(neighbors.length===1?'post':'posts')+' · '+fmt(f.count)+' painted pixels'):
       fmt(f.count)+' painted pixels · '+fmt(f.visible)+' visible in this view'
  }
  btn('sourceBtn',()=>view('sourceBtn'));btn('visibleBtn',()=>view('visibleBtn'));
  if(layers.length)btn('partBtn',()=>view('partBtn'));
  clicks('[data-paint]',b=>view('partBtn',layers[+b.dataset.paint]));view('sourceBtn')
 }
 if($('members'))$('members').innerHTML=g.keys.map(k=>'<button class="layerrow" data-member="'+k+'"><canvas width="16" height="16"></canvas><span class="grow cut">'+esc(lname(k))+' #'+tile(k).i+'</span><small>'+xy(k)+'</small></button>').join('')||'<small>No matching foreground tiles.</small>';
 document.querySelectorAll('[data-member]').forEach(b=>{let k=+b.dataset.member;paintTile(ctx(b.firstChild),k,0,0);b.onclick=()=>{layer=String(Math.floor(k/m.N));document.querySelector('[data-tab="0"]').click();jump(m,k)}});
 if($('amend'))btn('amend',()=>startGroup(g.keys,g.drawing));
 if(g.drawing){
  $('aside').firstElementChild.insertAdjacentHTML('beforeend','<button class="primary" id="editDrawing" style="margin-top:10px;width:100%">Edit model</button>');
  btn('editDrawing',()=>workshop.open(m,g.keys,g.drawing))
 }
 if(a?.shape){
  btn('obj',saveObj);loadShape(a);
  btn('expandMesh',()=>{let big=$('wirepanel').classList.toggle('enlarged');$('expandMesh').textContent=big?'Close':'Expand';renderModel()});
  if(f?.caster)btn('casterMesh',()=>{
   let el=$('casterMesh'),caster=el.textContent==='Shadow mesh';
   el.textContent=caster?'Full mesh':'Shadow mesh';loadNo++;loadShape(caster?{...a,shape:f.caster}:a)
  });
  if(neighbors.length)btn('joinMesh',()=>{
   let on=$('joinMesh').getAttribute('aria-pressed')!=='true';
   $('joinMesh').setAttribute('aria-pressed',String(on));$('joinMesh').textContent=on?'One post':'Show joins';
   loadNo++;loadShape(a,on?neighbors:[])
  })
 }
}
function unpackModel(buf){
 const n=new DataView(buf).getInt32(0,true);
 return [new Float32Array(buf,4,3*n),new Int32Array(buf,4+n*12)]
}
async function loadShape(a,neighbors=[]){
 let token=loadNo;$('obj').disabled=true;
 let buf=await unzip(SHAPES[a.shape]);if(token!==loadNo)return;
 let [v,i]=unpackModel(buf);
 if(neighbors.length){
  // Use only published triangles, translated by the exact world offsets.
  let vv=Array.from(v),ii=Array.from(i);
  for(let q of neighbors){
   let [p,t]=unpackModel(await unzip(SHAPES[q.shape]));if(token!==loadNo)return;
   let j0=vv.length/3;
   for(let j=0;j<p.length;j++)vv.push(p[j]+q.whole.offset[j%3]-a.whole.offset[j%3]);
   for(let j of t)ii.push(j+j0)
  }
  v=Float32Array.from(vv);i=Int32Array.from(ii)
 }
 bindMesh(v,i);$('metrics').textContent=fmt(v.length/3)+' vertices · '+fmt(i.length/3)+' triangles';$('obj').disabled=false;
}

function showTerrain(f,M,k){
 const pane=$('wirepanel');
 const placed=M.published?.get(k);
 const id=placed?.panels?placed.family+'#'+placed.body:f.f+'#'+f.i;
 const room=orbit.hosted&&M.interior&&M.visible.includes(Math.floor(k/M.N));
 let owner=!room&&!sel?.g?.drawing&&M.groups.find(g=>g.a?.whole&&g.keys.includes(k));
 // Flat ground is a template. Cache the decoded geometry per sprite,
 // separately from the same ID's unmodified cliff body.
 const flat=orbit.role(f,M,Math.floor(k/M.N))===0||
    (!TILE_MODELS[id]&&role(k,M)===0&&f.kind==='Floor'&&!f.empty);
 const cave=M.route==='Mine'&&M.parts.get(k)?.[3];
 const shape=TILE_MODELS[flat?'plane':id];
 let key=flat?'ground:'+id:shape?id:'';
 if(cave)key='cave:'+cave;
 if(room)key='room:'+id+':'+role(k,M);
 if(owner)key='object:'+M.n+':'+k;
 const relief=orbit.hosted&&tab===0&&!f.empty&&!M.anims.has(k)&&M.route!=='Mine'&&
   (room?labels[role(k,M)]==='Floor':lname(k,M)==='Back'&&role(k,M)===0);
 if(relief&&!key)key='floor:'+id;
 if(tab===1&&sel?.g?.drawing)key='drawing:'+sel.g.drawing.id;
 const canEdit=!room&&orbit.hosted&&!owner&&!flat&&id===f.f+'#'+f.i&&TILE_MODELS[id]&&terrainRoles.includes(f.r)&&f.r!=='Ground'&&!f.empty&&M.route!=='Mine';
 if(!owner&&key)key+=':'+sculpt.version()+':'+workshop.version()+':'+getArt(f)+':'+(M.placementBuild??'')+':'+k+':'+M.n;
 if(pane.dataset.key===key)return;
 sculpt.clear();
 const token=++loadNo;
 pane.dataset.key=key;currentMesh=null;
 if(M.interior&&!orbit.hosted){
  pane.classList.remove('enlarged');
  pane.innerHTML='<div class="eyebrow sectiontitle">3D model</div><div class="zero">Open the hosted Sprite Atlas to see this room sprite in 3D.</div>';return
 }
 if(!key){
  pane.classList.remove('enlarged');
  pane.innerHTML='<div class="eyebrow sectiontitle">3D wireframe</div><div class="zero">'+(M.route==='Mine'?'This layer is paint or a prop. Select Terrain to inspect the underlying surface.':'This layer has no independent terrain surface.')+'</div>';return
 }
 const textured=orbit.hosted&&!owner;
 pane.innerHTML='<div class="row wirehead"><span class="eyebrow grow">'+(textured?'3D model':'3D wireframe')+'</span><button id="homeMesh">Reset</button>'+
 (relief?'<button id="editFloor" class="primary">Model floor</button>':'')+
 (canEdit?'<button id="editMesh" class="primary">Edit</button>':'<button id="expandMesh">Expand</button>')+'</div>'+
 '<div id="meshbox"><canvas id="model" aria-label="Rotatable 3D wireframe" tabindex="0" title="Drag to rotate · Scroll to zoom · Double-click to reset"></canvas></div>'+
 '<div class="row spread wirefoot"><span id="metrics"></span><span>Drag to rotate · Scroll to zoom</span></div>';
 const studio=textured?sculpt.preview($('model'),M,k):null;
 if(studio){$('model').setAttribute('aria-label',room?'Textured room sprite':'Textured terrain model');$('model').dataset.textured='true'}
 btn('homeMesh',studio?studio.home:homeView);
 if(relief)btn('editFloor',()=>workshop.floor(M,k));
 if(canEdit)btn('editMesh',()=>sculpt.open(f,M,k));
 else btn('expandMesh',()=>{let big=pane.classList.toggle('enlarged');$('expandMesh').textContent=big?'Close':'Expand';if(!studio)renderModel()});
 if(owner){
  pane.querySelector('.wirefoot').lastElementChild.outerHTML='<button id="wholeLink">Open '+esc(owner.label)+' ↗</button>';
  btn('wholeLink',()=>openObject(M,owner))
 }
 if(room||tab===1&&sel?.g?.drawing||relief){
   $('metrics').textContent='Loading sprite…';
   const group=M.groups.find(g=>g.fixture&&g.keys.includes(k));
   if(group&&tab===0){
     const link=pane.querySelector('.wirefoot').lastElementChild;
     link.outerHTML='<button id="wholeLink">Open '+esc(group.label)+' ↗</button>';
     btn('wholeLink',()=>openObject(M,group))
   }
   return
 }
 const data=owner?unzip(SHAPES[owner.a.shape]).then(unpackModel):sculpt.wire(f,id,cave,flat,M,k);
 data.then(([v,i])=>{
 if(token!==loadNo||!pane.isConnected)return;
 if(!studio)bindMesh(v,i);
 $('metrics').textContent=(cave?'Cave · ':flat?'Ground · ':'')+fmt(i.length/3)+' triangles'
 }).catch(e=>{if(token===loadNo)$('metrics').textContent='Mesh unavailable';console.error(e)})
}
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&$('wirepanel')?.classList.contains('enlarged'))$('expandMesh').click()});
function homeView(){
 rotation={az:-.48,el:!tab&&currentMesh?.i.length===6 ? .72 : .47,z:1,home:true};renderModel()
}
function bindMesh(v,i){
 let lo=[Infinity,Infinity,Infinity],hi=lo.map(x=>-x);for(let j=0;j<v.length;j++){let a=j%3;lo[a]=Math.min(lo[a],v[j]);hi[a]=Math.max(hi[a],v[j])}
 currentMesh={v,i,mid:lo.map((x,j)=>(x+hi[j])/2),span:Math.max(1,...hi.map((x,j)=>x-lo[j]))};
 let c=$('model');if(c){
 let d;c.onpointerdown=e=>{d=[e.clientX,e.clientY,rotation.az,rotation.el];c.setPointerCapture(e.pointerId)};
 c.onpointerup=c.onpointercancel=c.onlostpointercapture=()=>d=null;
 c.onpointermove=e=>{if(d){rotation.az=d[2]+(e.clientX-d[0])*.012;rotation.el=d[3]+(e.clientY-d[1])*.012;renderModel()}};
 c.onwheel=e=>{e.preventDefault();rotation.z=Math.max(.25,Math.min(12,rotation.z*(e.deltaY<0?1.16:1/1.16)));renderModel()};
 c.ondblclick=homeView;
 c.onkeydown=e=>{if(!['ArrowLeft','ArrowRight','ArrowUp','ArrowDown','+','=','-','0'].includes(e.key))return;e.preventDefault();
 if(e.key==='0'){homeView();return}
 rotation.az+=(e.key==='ArrowRight'?1:e.key==='ArrowLeft'?-1:0)*.13;
 rotation.el+=(e.key==='ArrowDown'?1:e.key==='ArrowUp'?-1:0)*.13;
 rotation.z=Math.max(.25,Math.min(12,rotation.z*(['+','='].includes(e.key)?1.16:e.key==='-'?1/1.16:1)));renderModel()}
 }
 homeView()
}
function renderModel(){
 let c=$('model');if(!c||c.dataset.textured)return;
 if(c!==graphics){let w=Math.round(c.clientWidth*2),h=Math.round(c.clientHeight*2);if(!w||!h)return;if(c.width!==w)c.width=w;if(c.height!==h)c.height=h}
 let g=ctx(c),w=c.width,h=c.height;g.clearRect(0,0,w,h);
 if(!currentMesh)return;
 let {v,i,mid,span}=currentMesh,{az,el,z}=rotation,ca=Math.cos(az),sa=Math.sin(az),ce=Math.cos(el),se=Math.sin(el);
 const points=new Float32Array(v.length/3*2);
 const depth=tab||$('wholeLink')?null:new Float32Array(v.length/3);
 let minU=Infinity,maxU=-Infinity,minV=Infinity,maxV=-Infinity;
 for(let j=0,k=0;j<v.length;j+=3){
 let x=v[j]-mid[0],y=v[j+1]-mid[1],a=v[j+2]-mid[2],along=x*sa+y*ca;
 let u=x*ca-y*sa,t=along*se-a*ce;
 if(depth){depth[j/3]=along*ce+a*se;minU=Math.min(minU,u);maxU=Math.max(maxU,u);minV=Math.min(minV,t);maxV=Math.max(maxV,t)}
 points[k++]=u;points[k++]=t
 }
 // Keep a constant world scale through a rotation, refitting on resize and reset.
 if(depth&&(!currentMesh.fit||rotation.home||currentMesh.fit.w!==w||currentMesh.fit.h!==h)){
  currentMesh.fit={w,h,scale:.84*Math.min(w/Math.max(1,maxU-minU),h/Math.max(1,maxV-minV))};rotation.home=false
 }
 let scale=!depth?Math.min(w,h)*.74*z/span:currentMesh.fit.scale*z;
 let dx=!depth?0:(minU+maxU)*.5,dy=!depth?0:(minV+maxV)*.5;
 for(let p=0;p<points.length;p+=2){points[p]=w/2+(points[p]-dx)*scale;points[p+1]=h/2+(points[p+1]-dy)*scale}
 g.lineJoin='round';
 if(depth){
  // Sort only the 512 original terrain triangles. No remeshing or inferred heights.
  const tris=[];
  for(let j=0;j<i.length;j+=3){
    let a=i[j],b=i[j+1],d=i[j+2];tris.push([2*a,2*b,2*d,depth[a]+depth[b]+depth[d]])
  }
  tris.sort((a,b)=>a[3]-b[3]);
  g.lineWidth=i.length===6?3:Math.min(2.6,Math.max(1.4,w/540));
  for(let [a,b,d] of tris){
   let area=Math.abs((points[b]-points[a])*(points[d+1]-points[a+1])-(points[d]-points[a])*(points[b+1]-points[a+1]))/scale/scale;
   let light=Math.min(1,area/1.25);
   g.fillStyle='hsl(165 34% '+(16+12*light)+'%)';
   g.strokeStyle='hsl(158 59% '+(55+24*light)+'%)';
   g.beginPath();g.moveTo(points[a],points[a+1]);g.lineTo(points[b],points[b+1]);g.lineTo(points[d],points[d+1]);g.closePath();g.fill();g.stroke()
  }
  return
 }
 g.lineWidth=1.25;g.strokeStyle='#93e3cbbe';
 for(let j=0;j<i.length;j+=3){if(j%3000==0)g.beginPath();
 let a=2*i[j],b=2*i[j+1],d=2*i[j+2];
 g.moveTo(points[a],points[a+1]);g.lineTo(points[b],points[b+1]);g.lineTo(points[d],points[d+1]);g.closePath();
 if(j%3000==2997||j===i.length-3)g.stroke()
 }
}
function saveObj(){if(!currentMesh)return;let {v,i}=currentMesh,t=['# Sprite Atlas · local inspection'];for(let j=0;j<v.length;j+=3)t.push('v '+v[j]+' '+v[j+1]+' '+v[j+2]);for(let j=0;j<i.length;j+=3)t.push('f '+(i[j]+1)+' '+(i[j+1]+1)+' '+(i[j+2]+1));file('mesh-'+(sel.a||sel.g.a).shape+'.obj',t.join('\n'))}
let editingDrawing;
function editState(){
 $('editCount').textContent=edit.size+' sprites';
 $('saveGroup').disabled=!edit.size;
 const body=$('membersLive');body.replaceChildren();
 for(const k of edit){
   const b=document.createElement('button'),c=canv(24);
   paintTile(ctx(c),k,0,0,m,24);b.append(c,label(k)+' ×');
   b.onclick=()=>{edit.delete(k);editState();draw()};body.append(b)
 }
}
function startGroup(ks,drawing){
 if(tab!==1)return;
 if(!orbit.hosted){toast('Open the hosted Atlas to create a model.');return}
 editingDrawing=drawing;edit=new Set(ks);
 $('editBar').hidden=false;$('newGroup').disabled=true;$('origin').disabled=true;
 $('aside').innerHTML=section('Selected sprites','<p>Pick a layer, then click each sprite to include it. Switch layers to add more at the same cell.</p><small>Click a member below to remove it.</small><div id="membersLive"></div>');
 choose('editLayer',[['composite','Top visible'],...m.visible.map(i=>[i,layerName(m.names[i])])]);
 editState();$('editLayer').onchange=makeMap;makeMap()
}
btn('newGroup',()=>startGroup([]));
btn('cancelGroup',()=>{edit=null;resetMap(true)});
btn('saveGroup',()=>workshop.open(m,[...edit],editingDrawing));
choose('map',maps.map(x=>x.n),'Farm');
function resize(){S.width=graphics.width=Math.max(1,S.clientWidth);S.height=graphics.height=Math.max(1,S.clientHeight);clamp();draw();list();renderModel()}
S.width=graphics.width=S.clientWidth;S.height=graphics.height=S.clientHeight;resetMap();$('loading').hidden=true;
new ResizeObserver(resize).observe($('stage'));window.addEventListener('resize',()=>{renderModel()});
const deepLink=location.hash||(deviceBuilder?"#map=AbandonedJojaMart":"")||((location.protocol==='file:'&&m.groups.some(g=>g.a?.whole))?'#house':'');
if(deepLink.startsWith('#map=')&&byName.has(decodeURIComponent(deepLink.slice(5)))){
 $('map').value=decodeURIComponent(deepLink.slice(5));resetMap()
}else if(['#house','#tree','#fence'].includes(deepLink)){
 let target=m.groups.find(g=>g.a?.whole&&(deepLink==='#house'?g.label==='Cottage':deepLink==='#tree'?g.cat==='Vegetation'&&g.keys.length>10&&g.a.whole.parts.some(p=>p.Layer==='Front')&&g.a.whole.parts.some(p=>p.Layer==='Buildings'):g.cat==='Fences'&&g.a.whole.tx===7&&g.a.whole.ty===62));
 if(target)openObject(m,target)
}else if(orbit.hosted&&/^#[0-9]+$/.test(location.hash)){
  $('season').dataset.last='0';layer='terrain';resetMap(true)
}else if(location.hash!=='#terrain')orbit.ready();
let syncPending=false;
window.refreshAtlas=async()=>{
 if(edit||document.querySelector('dialog[open]')){syncPending=true;return}
 syncPending=false;
 await Promise.all([orbit.loadRoles(true),sculpt.load(),workshop.reload()]);
 if(tab)resetMap(true);else orbit.redraw()
};
document.addEventListener('close',()=>{if(syncPending)setTimeout(window.refreshAtlas,0)},true);
// The desktop agent owns the token. Only poll its local status, and leave
// open drafts untouched until the editor is closed.
if(orbit.hosted&&!deviceBuilder){
 const button=$('cloudState');
 let last,conflict=false,busy=false;
 async function check(action='status'){
   if(busy)return;
   busy=true;
   try{
     const response=await fetch('/sync',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(action)});
     if(!response.ok)throw Error('Atlas status unavailable');
     const state=await response.json();
     conflict=state.conflict;
     button.hidden=false;
     button.textContent=state.message;
     button.classList.toggle('ready',state.message==='Cloud synced');
     button.classList.toggle('conflict',conflict);
     button.title=conflict?state.message+' · Click to resolve':state.paired?'Check for shared edits now':'This computer has local edits and Git defaults only';
     if((last!==state.generation || syncPending) && !edit && !document.querySelector('dialog[open]')){
       await window.refreshAtlas();last=state.generation
     }
   }catch{
     button.hidden=false;button.textContent='Reviewer disconnected';
     button.classList.remove('ready')
   }finally{busy=false}
 }
 button.onclick=()=>{
   if(!conflict){check('retry');return}
   const conflictId=conflict;
   modal('Resolve this edit','<p>'+esc(button.textContent)+'</p><p>Choose the version for this item only. Other edits sync independently.</p><div class="row"><button id="keepLocal">Keep this computer</button><button id="keepCloud">Keep Cloudflare</button></div>');
   for(const [id,side] of [['keepLocal','local'],['keepCloud','cloud']])btn(id,()=>{$('dialog').close();check(side+'/'+conflictId)})
 };
 check();
 setInterval(()=>{if(!document.hidden)check()},2500);
 document.addEventListener('visibilitychange',()=>{if(!document.hidden)check()})
}
window.atlasReady=true;
})().catch(e=>{$('status').textContent='Could not open the index. '+e.message;console.error(e);throw e});
