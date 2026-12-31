// Bundled inside app.js so the orbit pane uses the existing selection and
// tilesheet index. Only the local .NET process assembles and renders scenes.
const orbit=await (async()=>{
 const hosted=location.hostname==='127.0.0.1', storeKey=L+'-bodies';
 const key=f=>f.f+'#'+f.i;
 const models=new Map;
 for(const f of F)if(f && TILE_MODELS[key(f)] && !f.empty)models.set(key(f),f);
 const category=f=>f.kind==='WestHigh'||f.kind==='EastHigh'?7:roles.indexOf(f.r);
 const changes=new Map;
 let writing=false,loadVersion=0;
 function install(snapshot){
   const entries=Object.entries(snapshot);
   if(entries.length===changes.size && entries.every(([id,to])=>changes.get(id)===to))return false;
   changes.clear();
   for(const [id,to] of entries)changes.set(id,to);
   return true
 }
 function redraw(rebuildWorld){
   if(tab!==0||!m)return;
   m.placementBuild=null;m.published=null;
   const k=sel?.k;
   updateItems();makeMap();if(k!=null)pick(k);
   if(rebuildWorld||pose)open(true)
 }
 // Import choices made in the earlier browser-only reviewer on first use.
 // After that, every tab and the game share the same validated snapshot.
 async function loadAssignments(importOld=false){
   if(!hosted||writing)return;
   const legacy={},version=++loadVersion;
   if(importOld)try{
     for(const [from,to] of JSON.parse(localStorage.getItem(storeKey)||'[]')){
       const f=models.get(from);
       if(f && from!==to && (to==='plane'||f.f===models.get(to)?.f))legacy[from]=to;
     }
   }catch{}
   try{
     const data=await (await post('/assignments',legacy)).json();
     if(version!==loadVersion)return;
     if(install(data)&&!importOld)redraw(false);
     if(Object.keys(legacy).length&&Object.entries(legacy).every(([k,v])=>data[k]===v))
       try{localStorage.removeItem(storeKey)}catch{}
     modeButton.classList.remove('failed')
   }catch(error){console.error(error);modeButton.classList.add('failed')}
 }
 function body(f,M,k){
   if(!changes.size || M.route==='Mine' ||
      !M.visible.includes(Math.floor(k/M.N)))return;
   return changes.get(key(f))
 }
 function assigned(f,M,l){
   const id=body(f,M,l*M.N);
   return id==='plane'?0:id?category(models.get(id)):null;
 }
 function icon(id,title,path,click){
   const b=document.createElement('button');
   b.id=id;b.title=title;b.setAttribute('aria-label',title);b.onclick=click;
   b.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true"><path d="'+path+'"/></svg>';
   return b
 }
 const receipt=document.createElement('output');
 receipt.id='placement';receipt.hidden=true;
 $('zoom').before(receipt);
 function showPlacement(){
   receipt.hidden=true;
   if(!pose||!sel||tab||canvas.hidden||m.placementBuild!==canvas.dataset.build)return;
   const s=m.published?.get(sel.k),f=F[sel.f];
   if(!s&&!['Wall','Base','Crest','Side'].includes(f.r))return;
   const label='#'+f.i+' · '+layerName(lname(sel.k));
   if(s?.panels){
     const drop=Number((s.top-s.bottom).toFixed(2));
     const model=s.family===f.f?'#'+s.body:s.family+' '+s.body;
     receipt.textContent=label+'  →  '+model+' · '+s.panels+' cells · '+drop+' px drop';
     receipt.title='Published '+s.kind+' · centerline Z '+s.top+' → '+s.bottom;
   }else{
     const winner=keys(sel.p,m,'composite').map(k=>m.published?.get(k)).find(r=>r?.panels);
     receipt.textContent=label+' · '+(s?.exclusion??(winner?'Covered by '+layerName(winner.layer)+' #'+winner.source:'No published rock'));
     receipt.title='No indexed rock from this layer at this position';
   }
   receipt.hidden=false
 }
 const canvas=canv(1);canvas.id='orbit';canvas.hidden=true;
 $('zoom').before(canvas);
 const modeButton=icon('orbitMode','Orbit (Z)','M12 2 3 7v10l9 5 9-5V7L12 2Zm0 20V12L3 7m9 5 9-5',toggle);
 const rebuild=icon('rebuild','Rebuild (R)','M21 10a9 9 0 1 0-2 8M21 4v6h-6',()=>open(true));
 $('zoom').append(modeButton,rebuild);
 await loadAssignments(true);
 window.addEventListener('focus',()=>loadAssignments());
 let pose=null,dragging=null,busy=false,pending=false,force=false,revision=0,highRes;
 function reset(keep){
   receipt.hidden=true;
   if((tab!==0 || !keep)&&pose)close();
   else if(pose)queueMicrotask(()=>request());
   modeButton.hidden=rebuild.hidden=!!tab;
 }
 function close(){
   revision++;pose=null;dragging=null;pending=force=false;canvas.hidden=true;receipt.hidden=true;
   modeButton.classList.remove('on');$('hud').hidden=false;
   clearTimeout(highRes);rebuild.removeAttribute('aria-busy');
   if(m&&!tab&&terrainMap.isConnected)draw()
 }
 function toggle(){if(pose)close();else open(false)}
 function open(rebuildWorld){
   if(!hosted){
     const state=JSON.stringify({name:m.n,layer,k:sel?.k,season,mview});
     location.href='http://127.0.0.1:47831/#'+encodeURIComponent(state);return;
   }
   if(!pose){
     const [tx,ty]=sel?pos(sel.k):[0,0];
     let x=tx*16+8,y=ty*16+8;
     let ax=x*mview.z+mview.x,ay=y*mview.z+mview.y;
     if(!sel||ax<0||ay<0||ax>S.width||ay>S.height){
       ax=S.width/2;ay=S.height/2;x=(ax-mview.x)/mview.z;y=(ay-mview.y)/mview.z;
     }
     pose={x,y,z:null,ax,ay,zoom:mview.z,yaw:0,pitch:30,plain:false};
     modeButton.classList.add('on');$('hud').hidden=true;
   }
   request(rebuildWorld)
 }
 function center(){
   if(!pose||!sel)return;
   const [x,y]=pos(sel.k);
   Object.assign(pose,{x:x*16+8,y:y*16+8,z:null,ax:S.width/2,ay:S.height/2,zoom:Math.max(pose.zoom,2)});
   request()
 }
 function zoomAt(value,x,y){
   const z=Math.max(.08,Math.min(24,value));
   pose.ax=x+(pose.ax-x)*z/pose.zoom;
   pose.ay=y+(pose.ay-y)*z/pose.zoom;
   pose.zoom=z;
   request(false,true)
 }
 function request(rebuildWorld=false,moving=false){
   if(!pose||!S.width||!S.height)return;
   force||=rebuildWorld;pending=true;revision++;
   clearTimeout(highRes);
   if(moving)highRes=setTimeout(()=>request(),140);
   pose.moving=moving;
   $('scale').textContent=Math.round(pose.zoom*100)+'%';
   if(!busy)pump()
 }
 async function post(path,data){
   const r=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
   if(!r.ok)throw Error(path+' '+r.status);
   return r
 }
 async function syncPlacements(map,build){
   if(map.placementBuild===build||map.route==='Mine')return;
   const baseline=map.originalParts??=map.parts;
   const sites=await (await post('/placements',Number(build))).json();
   if(!sites||map!==m||force)return;
   map.parts=new Map;
   map.published=new Map;
   for(const site of sites){
     const {p,layer,panels}=site,l=map.names.indexOf(layer),k=l*map.N+p;
     map.published.set(k,site);
     if(panels)map.parts.set(k,baseline.get(k)??[p,l,0,0])
   }
   map.placementBuild=build;
   if(map===m&&!tab&&rows[hidx]?.M===m)hit(hidx);
   if(map===m&&!tab&&$('filter').value==='No cliff placement')filtered(false)
 }
 // Only one frame in flight. Coalesce mouse motion but never skip a
 // requested rebuild. Discard images from a prior selection or world.
 async function pump(){
   busy=true;
   while(pose&&pending){
     pending=false;
     const view=pose, stamp=revision, map=m, se=season;
     const scale=Math.min(1,(view.moving?560:1400)/Math.max(S.width,S.height));
     const width=Math.max(1,Math.round(S.width*scale)),height=Math.max(1,Math.round(S.height*scale));
     const [tileX,tileY]=sel?pos(sel.k):[];
     const req={tileX,tileY,layer:sel?lname(sel.k):null,map:m.n,season,width,height,x:view.x,y:view.y,z:view.z,
       yaw:view.yaw,pitch:view.pitch,zoom:view.zoom*scale,anchorX:view.ax*scale,anchorY:view.ay*scale,
       plain:view.plain,changes:Object.fromEntries(changes),rebuild:force};
     if(force||canvas.hidden){rebuild.setAttribute('aria-busy','true');canvas.setAttribute('aria-busy','true')}
     force=false;
     try{
       const r=await post('/render',req),rgba=new Uint8ClampedArray(await r.arrayBuffer());
       if(view!==pose||map!==m||season!==se||force||view.x!==req.x||view.y!==req.y)continue;
       if(stamp!==revision&&!view.moving)continue;
       view.z=Number(r.headers.get('X-Z'));
       canvas.width=width;canvas.height=height;
       ctx(canvas).putImageData(new ImageData(rgba,width,height),0,0);
       canvas.dataset.frame=r.headers.get('X-Frame');
       canvas.dataset.build=r.headers.get('X-Build');
       canvas.hidden=false;rebuild.classList.remove('failed');
       await syncPlacements(map,canvas.dataset.build);
       showPlacement();
     }catch(error){
       if(view===pose){console.error(error);rebuild.classList.add('failed');close()}
     }
   }
   canvas.removeAttribute('aria-busy');rebuild.removeAttribute('aria-busy');busy=false;
 }
 async function selectSurface(x,y){
   if(busy||!pose)return;
   const stamp=revision,frame=+canvas.dataset.frame;
   const hit=await (await post('/pick',{frame,x:Math.floor(x*canvas.width/S.width),y:Math.floor(y*canvas.height/S.height)})).json();
   if(!hit||stamp!==revision||hit.x<0||hit.y<0||hit.x>=m.w*16||hit.y>=m.h*16)return;
   const p=Math.floor(hit.x/16)+m.w*Math.floor(hit.y/16),ks=keys(p);
   const visible=ks.filter(k=>!tile(k).empty);
   const surface=ks.find(k=>lname(k)===hit.layer && models.has(key(tile(k))));
   let k=surface??topTile(ks,m,Math.floor(hit.x)%16,Math.floor(hit.y)%16);
   if(sel?.p===p&&visible.length>1&&visible.includes(sel.k))k=visible[(visible.indexOf(sel.k)+visible.length-1)%visible.length];
   if(k==null)return;
   pick(k);
   // A depth pick becomes the new pivot without moving the picture.
   Object.assign(pose,{...hit,ax:x,ay:y});
   mview={x:x-hit.x*pose.zoom,y:y-hit.y*pose.zoom,z:pose.zoom};draw();request()
 }
 canvas.oncontextmenu=e=>e.preventDefault();
 canvas.onpointerdown=e=>{
   if(!pose||dragging)return;
   canvas.setPointerCapture(e.pointerId);
   dragging={id:e.pointerId,x:e.offsetX,y:e.offsetY,start:{...pose},pan:e.button!==0||e.shiftKey}
 };
 canvas.onpointermove=e=>{
   const d=dragging;if(!pose||!d||d.id!==e.pointerId)return;
   const dx=e.offsetX-d.x,dy=e.offsetY-d.y,s=d.start;
   if(!d.moved&&Math.hypot(dx,dy)<4)return;
   d.moved=true;
   if(d.pan){pose.ax=s.ax+dx;pose.ay=s.ay+dy}
   else{pose.yaw=(s.yaw+.38*dx)%360;pose.pitch=Math.min(90,Math.max(8,s.pitch-.28*dy))}
   request(false,true)
 };
 canvas.onpointerup=e=>{
   const d=dragging;if(!d||d.id!==e.pointerId)return;
   dragging=null;
   if(d.moved)request();else if(!d.pan)selectSurface(e.offsetX,e.offsetY).catch(console.error)
 };
 canvas.onlostpointercapture=()=>{dragging=null};
 canvas.onwheel=e=>{e.preventDefault();if(pose)zoomAt(pose.zoom*(e.deltaY<0?1.18:1/1.18),e.offsetX,e.offsetY)};
 $('zoom').addEventListener('click',e=>{
   if(!pose)return;
   const id=e.target.closest('button')?.id;
   if(!['minus','plus','fit','scale'].includes(id))return;
   e.stopImmediatePropagation();
   if(id==='fit'){
     Object.assign(pose,{x:m.w*8,y:m.h*8,z:null,ax:S.width/2,ay:S.height/2});
     zoomAt(Math.min(S.width/m.w,S.height/m.h)/16,pose.ax,pose.ay);
   }else zoomAt(id==='scale'?1:pose.zoom*(id==='plus'?1.3:1/1.3),S.width/2,S.height/2)
 },true);
 document.addEventListener('keydown',e=>{
   if(tab||e.repeat||e.isComposing||e.ctrlKey||e.altKey||e.metaKey||$('dialog').open||
      e.target.closest?.('input,textarea,[contenteditable=true]')||$('wirepanel')?.classList.contains('enlarged'))return;
   switch(e.key.toLowerCase()){
     case 'z':toggle();break;
     case 'r':open(true);break;
     case 'm':if(!pose)return;pose.plain=!pose.plain;request();break;
     case 'escape':if(!pose)return;close();break;
     default:return;
   }
   e.preventDefault()
 });
 new ResizeObserver(()=>{if(pose)request()}).observe($('stage'));
 // Keep the painted frame fixed. Show exact candidate frames for the
 // selected role instead of guessing which wall, toe or corner to use.
 function selected(go){
   showPlacement();
   if(go)center();
   else if(pose)queueMicrotask(()=>{if(pose&&!busy)request()});
   const f=F[sel.f],source=key(f);
   if(!hosted||!models.has(source)||m.route==='Mine'||
      !m.visible.includes(Math.floor(sel.k/m.N)))return;
   const heading=document.querySelector('.tileTitle h2');
   const assigned=changes.get(source)??source, group=assigned==='plane'?0:category(models.get(assigned));
   const choices=[...models].filter(([,a])=>a.f===f.f).sort((a,b)=>a[1].i-b[1].i);
   const roleList=[...new Set([0,...choices.map(([,a])=>category(a))])].filter(i=>i>=0).sort();
   heading.textContent='#'+f.i+' · ';
   const select=document.createElement('select');
   select.id='assignment';select.setAttribute('aria-label','Terrain role');
   select.innerHTML=roleList.map(i=>option(i,roles[i])).join('');
   select.value=group;select.classList.toggle('changed',changes.has(source));
   heading.append(select);
   async function apply(id){
     if(writing)return;
     const map=m,k=sel.k,after=id===source?null:id;
     writing=true;loadVersion++;
     select.disabled=true;
     try{
       const snapshot=await (await post('/assign',{sprite:source,before:changes.get(source)??null,after})).json();
       install(snapshot);
       redraw(map===m&&k===sel?.k);
       modeButton.classList.toggle('failed',(snapshot[source]??null)!==after)
     }catch(error){
       console.error(error);
       select.value=group;
       select.classList.add('failed');
       modeButton.classList.add('failed')
     }finally{select.disabled=false;writing=false}
   }
   if(changes.has(source))heading.after(icon('undoBody','Restore original','M4 10h10a6 6 0 0 1 0 12h-3M10 4l-6 6 6 6',()=>apply(source)));
   function variants(){
     $('variants')?.remove();
     const group=+select.value;
     if(group===0)return;
     const grid=document.createElement('div');grid.id='variants';
     for(const [id,a] of choices){
       if(category(a)!==group)continue;
       const button=document.createElement('button'),tile=canv(32);
       button.dataset.model=id;button.title='#'+a.i+' · '+roles[group];button.setAttribute('aria-label',button.title);
       button.classList.toggle('on',id===assigned);
       fitImg(tile,image(getArt(a)));button.append(tile);button.onclick=()=>apply(id);
       grid.append(button)
     }
     heading.parentElement.after(grid);
   }
   select.onchange=()=>{if(select.value==='0')apply('plane');else variants()};
   select.onfocus=variants;
   select.onpointerdown=variants;
   select.onkeydown=e=>{if(e.key==='Escape'){$('variants')?.remove();select.value=group;select.blur()}};
 }
 function ready(){
   if(!hosted||!location.hash)return;
   try{
     const state=JSON.parse(decodeURIComponent(location.hash.slice(1)));
     if(!byName.has(state.name))return;
     history.replaceState(null,'',location.pathname);
     $('map').value=state.name;layer=state.layer;$('season').dataset.last=state.season;
     resetMap();mview=state.mview;if(state.k!=null)pick(state.k);
     open(false)
   }catch(error){console.error(error)}
 }
 return {selected,role:assigned,body,reset,center,ready}
})();
