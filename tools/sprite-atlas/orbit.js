// Bundled inside app.js so the orbit pane uses the existing selection and
// tilesheet index. Only the local .NET process assembles and renders scenes.
const orbit=await (async()=>{
 const hosted=!!deviceBuilder||location.hostname==='127.0.0.1';
 const key=f=>f.f+'#'+f.i;
 const changes=new Map;
 let writing=false,loadVersion=0;
 function install(snapshot){
   const entries=Object.entries(snapshot);
   if(entries.length===changes.size && entries.every(([id,to])=>changes.get(id)===to))return false;
   for(const map of maps)delete map.resolved;
   changes.clear();
   for(const [id,to] of entries)changes.set(id,to);
   return true
 }
 function redraw(){
   if(tab!==0||!m)return;
   m.placementBuild=null;m.published=null;
   const k=sel?.k;
   updateItems();makeMap();if(k!=null)pick(k);
   terrain();if(pose)open(true)
 }
 // Only a role crosses the editing boundary. Geometry stays keyed to the
 // painted sprite. A previously saved body picker must never be replayed.
 async function loadRoles(initial=false){
   if(!hosted||writing)return;
   const version=++loadVersion;
   try{
     const data=await (await post('/roles',{})).json();
     if(version!==loadVersion)return;
     if(install(data)&&!initial)redraw();
     rebuild.classList.remove('failed')
   }catch(error){console.error(error);rebuild.classList.add('failed')}
 }
 const roomOptions=['Wall',...roomLabels];
 const roomKey=(f,M,l)=>'room/'+f.c+'/'+M.names[l]+'/'+f.a.toLowerCase()+'#'+f.i;
 function assigned(f,M,l,k){
   if(M.resolved?.[k])return labels.indexOf(M.resolved[k]);
   if(!changes.size||M.route==='Mine'||!M.visible.includes(l))return null;
   if(M.interior){
     if(k==null||!roomOptions.includes(labels[M.r[l][k%M.N]]))return null;
     const role=changes.get(roomKey(f,M,l));
     return role?labels.indexOf(role):null
   }
   const role=changes.get(key(f));
   return role==null?null:terrainRoles.indexOf(role)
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
   if(!pose||tab||canvas.hidden)return;
   if(m.interior||canvas.dataset.room)return;
   if(!sel||m.placementBuild!==canvas.dataset.build)return;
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
 const rebuild=icon('rebuild','Rebuild (R) · Toggle 3D (Z)','M21 10a9 9 0 1 0-2 8M21 4v6h-6',()=>open(true));
 $('zoom').append(rebuild);
 if(tablet){
   rebuild.textContent='Rebuild';
   rebuild.setAttribute('aria-label','Rebuild in 3D');
   const view=document.createElement('button');view.id='tablet3D';view.textContent='3D';
   view.onclick=toggle;$('zoom').append(view)
 }
 await loadRoles(true);
 if(hosted)await sculpt.load();
 window.addEventListener('focus',()=>loadRoles());
 const motion=motionBudget();
 let pose=null,dragging=null,busy=false,pending=false,force=false,revision=0,highRes;
 function reset(keep){
   receipt.hidden=true;
   if((tab!==0 || !keep)&&pose)close();
   else if(pose)queueMicrotask(()=>request());
   rebuild.hidden=!!tab;if(tablet)$('tablet3D').hidden=!!tab;
 }
 function close(){
   settled(canvas);
   if(tablet)$('tablet3D').textContent='3D';
   revision++;pose=null;dragging=null;pending=force=false;canvas.hidden=true;receipt.hidden=true;
   $('hud').hidden=false;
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
     const ax=S.width/2,ay=S.height/2;
     pose={x:(ax-mview.x)/mview.z,y:(ay-mview.y)/mview.z,z:null,ax,ay,zoom:mview.z,yaw:0,pitch:30,plain:false};
     $('hud').hidden=true;
   }
   if(tablet)$('tablet3D').textContent='2D';
   request(rebuildWorld)
 }
 function center(zoom){
   if(!pose||!sel)return;
   const [x,y]=pos(sel.k);
   Object.assign(pose,{x:x*16+8,y:y*16+8,z:null,ax:S.width/2,ay:S.height/2,zoom:zoom??Math.max(pose.zoom,2)});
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
   if(moving&&!dragging)highRes=setTimeout(()=>request(),140);
   pose.moving=moving;
   $('scale').textContent=Math.round(pose.zoom*100)+'%';
   if(!busy)pump()
 }
 async function post(path,data){
   const r=await atlasFetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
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
   if(map===m&&!tab&&sel&&rows[hidx]?.M===m)hit(hidx);
   if(map===m&&!tab&&$('filter').value==='No cliff placement')filtered(false)
 }
 // Only one frame in flight. Coalesce mouse motion but never skip a
 // requested rebuild. Discard images from a prior selection or world.
 async function pump(){
   busy=true;
   while(pose&&pending){
     pending=false;
     const view=pose, stamp=revision, map=m, se=season;
     const moving=view.moving,start=performance.now();
     const scale=Math.min(1,(moving?motion.limit:1400)/Math.max(S.width,S.height));
     const width=Math.max(1,Math.round(S.width*scale)),height=Math.max(1,Math.round(S.height*scale));
     const [tileX,tileY]=sel?pos(sel.k):[];
     const req={tileX,tileY,layer:sel?lname(sel.k):null,map:m.n,season,width,height,x:view.x,y:view.y,z:view.z,
       yaw:view.yaw,pitch:view.pitch,zoom:view.zoom*scale,anchorX:view.ax*scale,anchorY:view.ay*scale,
       plain:view.plain,terrainOnly:layer==='terrain',changes:Object.fromEntries(changes),rebuild:force};
     if(force||canvas.hidden){rebuild.setAttribute('aria-busy','true');canvas.setAttribute('aria-busy','true')}
     force=false;
     try{
       if(moving&&!req.rebuild&&await metal(canvas,req))continue;
       const r=await post('/render',req),rgba=new Uint8ClampedArray(await r.arrayBuffer());
       if(view!==pose||map!==m||season!==se||force||view.x!==req.x||view.y!==req.y)continue;
       if(stamp!==revision&&!view.moving)continue;
       view.z=Number(r.headers.get('X-Z'));
       // Re-anchor the same picture on the centre depth sample after
       // panning or cursor zoom. Never use the last selection as pivot.
       if(stamp===revision&&!dragging){
         const [x,y,z]=JSON.parse(r.headers.get('X-Center'));
         Object.assign(view,{x,y,z,ax:S.width/2,ay:S.height/2})
       }
       present(canvas,new ImageData(rgba,width,height));
       settled(canvas,r);
       if(moving)motion.sample(performance.now()-start);
       canvas.dataset.frame=r.headers.get('X-Frame');
       canvas.dataset.build=r.headers.get('X-Build');
       if(r.headers.has('X-Build-Ms'))canvas.title='';
       if(r.headers.has('X-Build-Ms'))rebuild.title='Built in '+r.headers.get('X-Build-Ms')+' ms · Rebuild (R) · Toggle 3D (Z)';
       canvas.dataset.room=r.headers.get('X-Room')||'';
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
   const surface=ks.find(k=>lname(k)===hit.layer);
   let k=surface??topTile(ks,m,Math.floor(hit.x)%16,Math.floor(hit.y)%16);
   if(sel?.p===p&&visible.length>1&&visible.includes(sel.k))k=visible[(visible.indexOf(sel.k)+visible.length-1)%visible.length];
   if(k==null)return;
   pick(k);
   canvas.title=hit.detail??'';
   request()
 }
 canvas.oncontextmenu=e=>e.preventDefault();
 canvas.onpointerdown=e=>{
   if(!pose||dragging)return;
   if(!e.captured)canvas.setPointerCapture(e.pointerId);
   dragging={id:e.pointerId,x:e.offsetX,y:e.offsetY,start:{...pose},pan:e.button!==0||e.shiftKey}
 };
 canvas.onpointermove=e=>{
   const d=dragging;if(!pose||!d||d.id!==e.pointerId)return;
   const dx=e.offsetX-d.x,dy=e.offsetY-d.y,s=d.start;
   if(!d.moved&&Math.hypot(dx,dy)<(e.pointerType==='pen'?7:4))return;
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
 canvas.onlostpointercapture=()=>{
   const moved=dragging?.moved;dragging=null;
   if(moved)request()
 };
 gestures(canvas,{
   cancel:()=>{dragging=null},undo:undoMap,
   zoom:(scale,x,y,dx,dy)=>{
     if(!pose)return;
     pose.ax+=dx;pose.ay+=dy;zoomAt(pose.zoom*scale,x+dx,y+dy)
   },
   end:()=>{if(pose?.moving)request()}
 });
 canvas.onwheel=e=>{e.preventDefault();if(pose&&e.deltaY)zoomAt(pose.zoom*wheelScale(e),e.offsetX,e.offsetY)};
 $('zoom').addEventListener('click',e=>{
   if(!pose)return;
   const id=e.target.closest('button')?.id;
   if(!['minus','plus','fit','fitSelection','scale'].includes(id))return;
   e.stopImmediatePropagation();
   if(id==='fitSelection'){center(selectionZoom());return}
   if(id==='fit'){
     Object.assign(pose,{x:m.w*8,y:m.h*8,z:null,ax:S.width/2,ay:S.height/2});
     zoomAt(Math.min(S.width/m.w,S.height/m.h)/16,pose.ax,pose.ay);
   }else zoomAt(id==='scale'?1:pose.zoom*(id==='plus'?1.3:1/1.3),S.width/2,S.height/2)
 },true);
 document.addEventListener('keydown',e=>{
   if(tab||e.repeat||e.isComposing||e.ctrlKey||e.altKey||e.metaKey||$('dialog').open||
      $('sculpt')?.open||$('workshop')?.open||e.target.closest?.('input,textarea,[contenteditable=true]')||$('wirepanel')?.classList.contains('enlarged'))return;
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
 function selected(go){
   showPlacement();
   if(go)center();
   else if(pose)queueMicrotask(()=>{if(pose&&!busy)request()});
 }
 function terrainSelection(M,k,f,animated){
   const heading=document.querySelector('.tileTitle h2'),l=Math.floor(k/M.N);
   $('undoRole')?.remove();
   $('flatFixture')?.parentElement.remove();
   heading.textContent='#'+f.i+' · '+labels[role(k,M)];
   if(!hosted||f.empty||animated||M.route==='Mine'||!M.visible.includes(l))return;
   const source=key(f),catalog=TILE_MODELS[source]&&terrainRoles.includes(f.r);
   if(!catalog&&(!f.assignable||M.anims.has(k)))return;
   const original=catalog?f.r:labels[role(k,M,true)];
   const options=original==='Other layer'?[original,...terrainRoles]:terrainRoles;
   roleMenu(f,source,options,original,false)
 }
 function roomSelection(M,k,f,animated){
   const heading=document.querySelector('.tileTitle h2');
   $('undoRole')?.remove();
   $('flatFixture')?.parentElement.remove();
   heading.textContent='#'+f.i+' · '+category(labels[role(k,M)]);
   const l=Math.floor(k/M.N);
   const original=labels[M.r[l][k%M.N]], options=roomOptions;
   if(!hosted||animated||!M.interior||!options.includes(original)||!M.visible.includes(l))return;
   roleMenu(f,roomKey(f,M,l),options,original,true,M.resolved?.[k])
 }
 const historyRoles=[];
 async function undoRole(){
   const last=historyRoles.at(-1);
   if(!last||last.map!==m||writing)return;
   if((changes.get(last.source)??null)!==last.after){toast('This assignment changed on another device.');return}
   writing=true;loadVersion++;
   try{
     const snapshot=await (await post('/role',{sprite:last.source,before:last.after,after:last.before})).json();
     install(snapshot);historyRoles.pop();redraw();
     toast((snapshot[last.source]??null)===last.before?'Undid role change':'The assignment changed on another device.')
   }catch{toast('Could not undo. Check the current assignment.')}
   finally{writing=false}
 }
 function roleMenu(f,source,options,original,room,resolved){
   const heading=document.querySelector('.tileTitle h2');
   const current=changes.get(source)??resolved??original;
   heading.textContent='#'+f.i+' · ';
   const select=document.createElement('select');
   select.id='assignment';select.setAttribute('aria-label',room?'Interior role':'Terrain role');
   select.title=room?'Change this sprite on this sheet and layer across interiors. Saves and rebuilds automatically.':'Change this sprite’s role across maps and seasons. Its own mesh stays attached.';
   select.innerHTML=options.filter(r=>r!=='Surface').map(r=>option(r,r)).join('');
   select.value=category(current);select.classList.toggle('changed',changes.has(source));
   heading.append(select);
   if(room&&category(current)==='Fixture'){
     const label=document.createElement('label');
     label.className='fixtureMode';
     label.innerHTML='<input type="checkbox" id="flatFixture"> Lay flat';
     const flat=label.firstChild;flat.checked=current==='Surface';
     flat.onchange=async()=>{
       const value=flat.checked?'Surface':'Fixture';
       flat.disabled=true;
       try{await assign(value)}finally{flat.checked=current==='Surface';flat.disabled=false}
     };
     heading.after(label)
   }
   function assign(value){return apply(value===original && !(resolved && !changes.has(source))?null:value)}
   async function apply(after){
     if(writing){select.value=category(current);return}
     writing=true;loadVersion++;
     let saved=false;
     select.disabled=true;
     try{
       const before=changes.get(source)??null,map=m;
       const snapshot=await (await post('/role',{sprite:source,before,after})).json();
       if(before!==after&&(snapshot[source]??null)===after){
         historyRoles.push({source,before,after,map});if(historyRoles.length>60)historyRoles.shift()
       }
       install(snapshot);saved=true;
       redraw();
       if(room&&!pose&&layer!=='terrain'&&!changes.size){
         const result=await post('/terrain',{map:m.n,season,changes:Object.fromEntries(changes),
           width:1,height:1,zoom:1,pitch:30,rebuild:true});
         toast('Rebuilt '+m.n+' · '+result.headers.get('X-Build-Ms')+' ms')
       }
       if((snapshot[source]??null)!==after)toast('The selected role changed. Check the current assignment.')
     }catch(error){
       console.error(error);
       if(saved){toast('Role saved. Press R to retry the build.');return}
       select.value=category(current);
       select.classList.add('failed');toast('Could not save the role. Try again.')
     }finally{select.disabled=false;writing=false}
   }
   if(changes.has(source))heading.after(icon('undoRole','Restore original role','M4 10h10a6 6 0 0 1 0 12h-3M10 4l-6 6 6 6',()=>apply(null)));
   select.onchange=()=>assign(select.value);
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
 let ownershipRequest=0;
 async function terrain(){
   const ticket=++ownershipRequest;
   delete $('stage').dataset.solving;
   if(tab||!hosted||layer!=='terrain'&&!(m.interior&&changes.size))return;
   const map=m;
   $('stage').dataset.solving='1';
   try{
     const data=await (await post('/terrain',{map:map.n,season,changes:Object.fromEntries(changes),
       width:1,height:1,zoom:1,pitch:30})).json();
     if(ticket!==ownershipRequest||map!==m)return;
     const {tiles,cuts,names,corrections}=data.layers;
     if(map.interior)map.resolved=corrections;
     if(layer!=='terrain'){refreshLayer();if(sel)hit(hidx);return}
     if(names.join('|')!==m.names.join('|'))throw Error('Map layers changed. Rescan the Atlas.');
     const native=bytes(tiles);
     map.cuts=new Map(Object.entries(cuts).map(([p,mask])=>[+p,bytes(mask)]));
     map.owners=Array.from(native,(id,p)=>{
       const layers=map.cuts.has(p)?[...new Set(map.cuts.get(p))].sort((a,b)=>a-b):[id];
       return layers.filter(l=>l&&map.layers[l-1]?.[p]).map(l=>(l-1)*map.N+p)
     });
     await syncPlacements(map,String(data.build));
     if(ticket!==ownershipRequest||map!==m)return;
     refreshLayer();
     if(map.interior&&sel)hit(hidx);
     if(/^#\d+$/.test(location.hash)){
       const id=+location.hash.slice(1);
       history.replaceState(null,'',location.pathname);
       filtered();
       const entry=shown.find(e=>F[e.f].i===id);
       if(entry){
         // Open an actual occurrence near the middle of the distribution.
         const key=entry.sites[Math.floor(entry.sites.length/2)];
         pick(key);centerOn(sel,3)
       }else refilter()
     }else if(!sel&&shown.length)select(shown[0],false);
     else if(sel)showPlacement()
   }catch(error){console.error(error);toast('Terrain build failed. Check the Atlas log.')}
   finally{if(ticket===ownershipRequest)delete $('stage').dataset.solving}
 }
 return {loadRoles,undoRole,choices:()=>Object.fromEntries(changes),selected,roomSelection,terrainSelection,roleForId:id=>changes.get(id),role:assigned,reset,center,ready,hosted,terrain,redraw}
})();
