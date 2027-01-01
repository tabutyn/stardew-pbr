// Local model authoring. Use the catalog's source-camera grid and bake only
// the changes. The world solver never runs a brush or fits a body per site.
const sculpt=(()=>{
 const sides=['North','East','South','West'],steps=[[0,-1],[1,0],[0,1],[-1,0]];
 const point=(s,i)=>[i,16+17*i,272+i,17*i][s],corners=[0,16,288,272];
 const ends=[[0,1],[1,2],[3,2],[0,3]],opposite=d=>(d+2)%4;
 const identity=f=>f.f+'#'+f.i,slot=(id,d)=>id+'/'+d;
 const materials=['Native','Ground','Grass 1','Grass 2','Snow 1','Snow 2','Cliff'];
 const hues=['#899d96','#f0b662','#9fd568','#3caa73','#b0d8e5','#f4fbff','#e67451'];
 const blank=()=>({labels:'0'.repeat(256),levels:[0,.5,1,.35,.8],relief:Array(225).fill(0),heights:Array(225).fill(0)});
 const empty=()=>({version:1,tiles:{},edges:[],corners:[]});
 let snapshot={version:'',book:empty()},graph=null;
 const native=new Map,models=new Map,zero=Array(289).fill(0);
 async function post(path,body){
   const r=await atlasFetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
   if(!r.ok)throw Error('Save rejected. Reload to check for newer edits.');
   return r.json()
 }
 async function load(){snapshot=await post('/meshes',{})}
 function base(id,cave){
   const starter=!TILE_MODELS[id]&&starters?.[orbit.roleForId(id)];
   if(cave||starter){
     const a=new Int16Array(bytes(meshes[cave||starter]).buffer);
     return Array.from(a,v=>v/128)
   }
   if(!TILE_MODELS[id])return zero;
   if(!models.has(id))models.set(id,unzip(TILE_MODELS[id]).then(unpackModel));
   if(!native.has(id))native.set(id,models.get(id).then(([v,t])=>
     Array.from({length:289},(_,i)=>{
       const x=i%17,y=Math.floor(i/17);
       const p=Math.min(y,15)*16+Math.min(x,15);
       return v[3*t[6*p+(y===16?(x===16?2:5):x===16?1:0)]+2]
     })));
   return native.get(id)
 }
 function profile(book,id,grid){
   const z=grid.slice(),tile=book.tiles[id];
   if(tile)tile.heights.forEach((h,i)=>z[18+i%15+Math.floor(i/15)*17]+=h);
   for(let d=0;d<4;d++){
     const name=slot(id,d);
     book.edges.find(e=>e.members.includes(name))?.heights.forEach((h,i)=>z[point(d,i+1)]+=h);
     z[corners[d]]+=book.corners.find(e=>e.members.includes(name))?.height??0
   }
   return z
 }
 const visible=(f,i)=>image(getArt(f,0))?.rgba[4*i+3]>=128;
 // Cut only stair tips with two adjacent empty cells and two
 // supporting cells. Tile borders and single-pixel strokes stay intact.
 function bevel(f){
   return Array.from({length:256},(_,i)=>{
     if(i<16||i>=240||i%16===0||i%16===15||!visible(f,i))return 0;
     const n=visible(f,i-16),e=visible(f,i+1),s=visible(f,i+16),w=visible(f,i-1);
     if(n===s||w===e)return 0;
     if(s)return e?1:2;
     return w?3:4
   }).join('')
 }
 // Preserve distinct vertices for the shelf and the floor even when
 // their source coordinates coincide. Only the displacement is shared.
 function geometry(z,solid,trim,model){
   const v=model?model[0].slice():new Float32Array(289*3),t=[];
   if(model){
     for(let i=0;i<v.length;i+=3){
       const j=Math.round(v[i])+17*Math.round(v[i+1]-v[i+2]);
       v[i+1]+=z[j];v[i+2]+=z[j]
     }
   }else z.forEach((h,i)=>v.set([i%17,Math.floor(i/17)+h,h],3*i));
   for(let i=0;i<256;i++)if(solid(i)){
     const j=i+(i>>4),k=i*6,ix=model?.[1],cut=+trim?.[i];
     const p=ix?[ix[k],ix[k+1],ix[k+2],ix[k+5]]:[j,j+1,j+18,j+17];
     if(cut)t.push(p[cut%4],p[(cut+1)%4],p[(cut+2)%4]);
     else t.push(p[0],p[1],p[2],p[0],p[2],p[3])
   }
   return [v,Int32Array.from(t)]
 }
 async function wire(f,id,cave,flat,M,k){
   const mask=M.cuts?.get(k%M.N),l=Math.floor(k/M.N)+1;
   const solid=i=>mask&&layer==='terrain'?mask[i]===l:visible(f,i);
   if(flat&&!cave&&!mask&&Array.from({length:256},(_,i)=>solid(i)).every(Boolean))return unpackModel(await unzip(TILE_MODELS.plane));
   const grid=flat&&!cave?zero:await base(id,cave);
   return geometry(cave||flat?grid:profile(snapshot.book,id,TILE_MODELS[id]?zero:grid),solid,snapshot.book.tiles[id]?.bevel,
     !cave&&!flat?await models.get(id):null)
 }
 // Build equivalence classes from observed contacts, never from an atlas
 // row or a coincidental shared height. Corners have a separate graph.
 function groups(){
   const sets=new Map;
   function get(a){return sets.get(a)??new Set([a])}
   function join(a,b){
     const A=get(a),B=get(b);
     if(A===B)return;
     for(const name of B)A.add(name);
     for(const name of A)sets.set(name,A)
   }
   return {join,list:a=>[...get(a)].sort()}
 }
 function edgeGap(a,b,d){
   let gap=0;
   for(let j=0;j<17;j++)gap=Math.max(gap,Math.abs(a.z[point(d,j)]-b.z[point(opposite(d),j)]-b.dz));
   return gap
 }
 const editable=f=>f&&terrainRoles.includes(f.r)&&f.r!=='Ground'&&TILE_MODELS[identity(f)];
 async function contacts(){
   const grids=new Map,edges=groups(),nodes=groups(),fixed=new Set(),pins=new Set();
   await Promise.all([...new Set(F.filter(editable).map(identity))].map(async id=>grids.set(id,await base(id))));
   for(const M of maps){
     if(M.route==='Mine'||!M.outTiles.length)continue;
     const byCell=new Map(M.outTiles.map(a=>[a[0],a]));
     for(const [p,l,,,,,,asset] of M.outTiles){
       const f=F[M.layers[l][p]];
       if(!editable(f))continue;
       const id=identity(f),a=byCell.get(p);
       if(asset&&asset!==id)continue;

       for(let d=0;d<4;d++){
         const [dx,dy]=steps[d],q=p+dx+dy*M.w;
         if(p%M.w+dx<0||p%M.w+dx>=M.w||q<0||q>=M.w*M.h)continue;
         const b=byCell.get(q);
         // Ground uses a fixed plane. Keep its shared edge and incident
         // corners at the published elevation for every copy of this body.
         if(!b){
           const plane=M.datum[q]-a[4],z=grids.get(id);
           for(const i of [0,1])if(z[point(d,16*i)]===plane)pins.add(slot(id,ends[d][i]));
           if(Array.from({length:17},(_,i)=>z[point(d,i)]).every(h=>h===plane))fixed.add(slot(id,d));
           continue
         }
         const n=F[M.layers[b[1]][q]];
         if(!editable(n))continue;
         const key=identity(n);
         if(b[7]&&b[7]!==key)continue;
         if(edgeGap({z:grids.get(id)},{z:grids.get(key),dz:b[4]-a[4]},d)>.001)continue;
         // Don't weld unrelated surfaces whose touching pixels are holes.
         const pixel=(side,i)=>[i,15+16*i,240+i,16*i][side];
         if(!Array.from({length:16},(_,i)=>visible(f,pixel(d,i))&&visible(n,pixel(opposite(d),i))).some(Boolean))continue;
         edges.join(slot(id,d),slot(key,opposite(d)));
         for(let i=0;i<2;i++){
           if(visible(f,pixel(d,15*i))&&visible(n,pixel(opposite(d),15*i)))
             nodes.join(slot(id,ends[d][i]),slot(key,ends[opposite(d)][i]))
         }
       }
     }
   }
   return {edges,nodes,fixed,pins}
 }

 // A vertex moving by h travels along (0,h,h). A level surface uses
 // constant Z. A vertical wall has constant Y, so Z decreases by 1/row.
 // Paint is per texel. Average incident flat materials at bevels.
 function materialField(tile,grid){
   const z=grid.slice(),level=Math.max(...grid),wall=Array(17).fill(null);
   for(let y=0;y<=16;y++)for(let x=0;x<=16;x++){
     let sum=0,n=0,rock=false;
     for(let v=Math.max(0,y-1);v<=Math.min(y,15);v++)
     for(let u=Math.max(0,x-1);u<=Math.min(x,15);u++){
       const label=+tile.labels[16*v+u];
       if(label===6)rock=true;
       else if(label){sum+=tile.levels[label-1];n++}
     }
     const i=y*17+x;
     if(n)z[i]=level+sum/n;
     else if(rock)z[i]=(wall[x]??(grid[i]+y))-y;
     wall[x]=z[i]+y
   }
   return z
 }
 // Both the editor and the small preview consume the hosted Survey frame.
 // The second image plane carries the exact source texel under each hit.
 // No client-side estimate of the neighbors' shape or elevation is used.
 function viewport(view,book,settings,changed){
   let site,frame,controller,inFlight=false,queued=false,ticket=0,requestId=0;
   const motion=motionBudget();
   let moving=false,settle;
   function turnCamera(){
     moving=true;request();clearTimeout(settle);
     if(!hold)settle=setTimeout(endMotion,140)
   }
   function endMotion(){
     clearTimeout(settle);
     if(moving){moving=false;request()}
   }
   const start={yaw:24,pitch:35,zoom:1};
   const pose={...start,solo:!settings,wire:false};
   const home=()=>{Object.assign(pose,start);request()};
   function show(M,k){
     settled(view);site={M,k};frame=null;pose.z=null;
     view.dataset.ready='';ctx(view).clearRect(0,0,view.width,view.height);
     request()
   }
   function request(){
     ticket++;queued=true;
     if(!requestId)requestId=requestAnimationFrame(draw)
   }
   async function draw(){
     requestId=0;
     if(inFlight||!queued||!site||!view.isConnected||!view.clientWidth||!view.clientHeight)return;
     queued=false;inFlight=true;
     const {M,k}=site,epoch=ticket,location=site;
     const [tx,ty]=pos(k,M);
     const motionFrame=moving,started=performance.now();
     const limit=motionFrame?motion.limit:settings?1200:600;
     const scale=Math.min(devicePixelRatio,limit/Math.max(view.clientWidth,view.clientHeight));
     const w=Math.max(1,Math.round(view.clientWidth*scale)),h=Math.max(1,Math.round(view.clientHeight*scale));
     const zoom=Math.min(128,pose.zoom*Math.min(w,h)/(pose.solo?25:41));
     const requestBody={map:M.n,season,changes:orbit.choices(),width:w,height:h,x:tx*16+8,y:ty*16+8,z:pose.z,
       anchorX:w/2,anchorY:h/2,pitch:pose.pitch,yaw:pose.yaw,zoom,terrainOnly:true,solo:pose.solo,
       tileX:tx,tileY:ty,layer:lname(k,M),thumbnail:!settings,draft:settings?book():undefined};
     controller=new AbortController();
     try{
       if(motionFrame&&await metal(view,requestBody))return;
       const response=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},
         body:JSON.stringify(requestBody),signal:controller.signal});
       if(!response.ok)throw Error('Failed to render occurrence');
       const data=await response.arrayBuffer();
       if(data.byteLength!==w*h*(settings?6:4))throw Error('Reload the updated Sprite Atlas');
       if(!view.isConnected||site!==location)return;
       // Keep the camera stationary when a brush changes the center of
       // the selected sprite. A new occurrence establishes its own pivot.
       if(settings)pose.z??=Number(response.headers.get('X-Z'));
       const points=new Uint16Array(data,w*h*4);
       frame={w,h,points,rgba:new Uint8ClampedArray(data,0,w*h*4),
         actual:response.headers.get('X-Model'),bounds:[w,h,0,0]};
       for(let i=0;i<points.length;i++)if(points[i]){
         const x=i%w,y=(i/w)|0,b=frame.bounds;
         if(x<b[0])b[0]=x;if(y<b[1])b[1]=y;
         if(x>b[2])b[2]=x;if(y>b[3])b[3]=y;
       }
       view.dataset.ready=String(epoch);view.dataset.model=frame.actual;
       const role=response.headers.get('X-Role');
       if(!role&&response.headers.has('X-Pattern'))throw Error('Missing model');
       if(!role&&!settings&&view===$('model')&&$('metrics')?.textContent==='Loading sprite…')$('metrics').textContent='Ground';
       if(role&&!settings&&view===$('model')){
         const count=Number(response.headers.get('X-Triangles'));
         const fixture=response.headers.get('X-Fixture');
         if(fixture)view.dataset.fixture=fixture;
         $('metrics').textContent=(fixture?'Fixture':category(role))+' · '+fmt(count)+' triangles';
         const title=$('aside').querySelector('.tileTitle h2');
         if(title&&role!=='Object'&&!$('assignment'))title.textContent='#'+tile(k,M).i+' · '+category(role);
         if(!count)$('metrics').textContent=role==='Overlay'?'Translucent paint on the underlying surface':'Transparent sprite · no solid pixels'
       }
       if(changed)changed(frame.actual,frame.bounds[0]<=frame.bounds[2]);
       color();
       settled(view,response);
       if(motionFrame)motion.sample(performance.now()-started)
     }catch(e){
       if(e.name!=='AbortError'&&view.isConnected){settled(view);toast(e.message);console.error(e)}
     }finally{inFlight=false;if(queued)request()}
   }
   let hover=-1;
   const colors=hues.map(h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16)));
   function color(){
     if(!frame)return;
     const {w,h,rgba,points,bounds:[x0,y0,x1,y1]}=frame;
     const image=new ImageData(settings?rgba.slice():rgba,w,h),data=image.data;
     if(settings){
       const {labels,radius,enabled}=settings();
       const near=hover<0?null:Array.from({length:256},(_,i)=>Math.hypot((i%16)-(hover%16),(i>>4)-(hover>>4))<=radius+.15);
       for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){
         const i=y*w+x,code=points[i];if(!code)continue;
         const pixel=(code&511)-1,n=i*4;
         const edge=!pose.solo&&(!points[i-w]||!points[i+w]||!points[i-1]||!points[i+1]);
         const line=pose.wire&&(code&512);
         let ink=line?[23,46,50]:near?.[pixel]?[255,244,176]:edge?[255,218,116]:enabled&&colors[+labels[pixel]];
         if(!ink||(!line&&!near?.[pixel]&&!edge&&labels[pixel]==='0'))continue;
         const a=line ? .75 : near?.[pixel] ? .62 : edge ? .9 : .53;
         for(let j=0;j<3;j++)data[n+j]=data[n+j]*(1-a)+ink[j]*a
       }
     }
     present(view,image)
   }
   function pick(e){
     if(!frame)return -1;
     const b=view.getBoundingClientRect();
     const x=Math.floor((e.clientX-b.left)*frame.w/b.width),y=Math.floor((e.clientY-b.top)*frame.h/b.height);
     if(x<0||y<0||x>=frame.w||y>=frame.h)return -1;
     return (frame.points[y*frame.w+x]&511)-1
   }
   let hold;
   function rotate(e){
     hold={x:e.clientX,y:e.clientY,...pose};
     if(!e.captured)view.setPointerCapture(e.pointerId);view.style.cursor='grabbing'
   }
   view.oncontextmenu=e=>e.preventDefault();
   view.onpointerdown=rotate;
   function move(e){
     if(!hold)return false;
     pose.yaw=hold.yaw+(e.clientX-hold.x)*.4;
     pose.pitch=Math.max(5,Math.min(90,hold.pitch-(e.clientY-hold.y)*.32));
     turnCamera();return true
   }
   view.onpointermove=move;
   view.onlostpointercapture=()=>{hold=null;view.style.cursor='';endMotion()};
   view.onwheel=e=>{e.preventDefault();pose.zoom=Math.max(.3,Math.min(5,pose.zoom*wheelScale(e)));turnCamera()};
   gestures(view,{
     zoom:scale=>{pose.zoom=Math.max(.3,Math.min(5,pose.zoom*scale));turnCamera()},
     cancel:()=>{hold=null;view.style.cursor='';view.cancelPaint?.()},
     undo:()=>{if(settings)$('undoBrush').click()},end:endMotion
   });
   if(!settings)view.ondblclick=home;
   const observer=new ResizeObserver(request);observer.observe(view);
   return {request,home,pose,show,pick,rotate,move,color,hover(i){if(i!==hover){hover=i;color()}},
     close(){settled(view);observer.disconnect();clearTimeout(settle);site=null;controller?.abort();cancelAnimationFrame(requestId);frame=null}}
 }
 let thumbnail;
 function preview(view,M,k){
   thumbnail=viewport(view);
   thumbnail.show(M,k);return thumbnail
 }
 function clear(){thumbnail?.close();thumbnail=null}
 function editorTemplate(f){
   return '<div class="sc-head row"><div class="grow"><div class="eyebrow">Terrain model</div><h2>#'+f.i+' · '+esc(f.f)+'</h2></div>'+
   '<span id="saveState" role="status"></span><button id="undoBrush">Undo</button><button id="redoBrush">Redo</button><button id="resetBrush">Native</button><button id="saveBrush" class="primary">Save mesh</button><button id="exitBrush">Close</button></div>'+
   '<div class="sc-body"><aside class="sc-left"><h3>Brush</h3>'+
   '<div class="sc-tools">'+['Material','Smooth','Bulge'].map((t,i)=>'<button data-brush="'+i+'">'+t+'</button>').join('')+'</div>'+
   '<div id="palette">'+materials.map((t,i)=>'<button data-ink="'+i+'"><i style="background:'+hues[i]+'"></i>'+t+'</button>').join('')+'</div>'+
   '<label class="sc-row">Size <input type="range" id="brushSize" min="1" max="7" step="2" value="1"><output id="sizeLabel"></output></label>'+
   '<label class="sc-row" id="amountRow">Strength <input type="range" id="strength" min="1" max="10" value="4"><output id="strengthLabel"></output></label>'+
   '<small id="brushHint"></small><label class="sc-overlay"><input type="checkbox" id="paintOverlay" checked> Show labels</label>'+
   '<details open><summary>Material elevations</summary>'+materials.slice(1,6).map((s,i)=>'<label class="sc-row">'+s+'<input type="number" step=".1" min="-8" max="8" data-height="'+i+'"> px</label>').join('')+'</details>'+
   '<details><summary>Edge locks</summary>'+sides.map((s,i)=>'<label><input type="checkbox" checked data-lock="'+i+'">'+s+'</label>').join('')+
   '<label><input id="cornerLock" type="checkbox" checked> Lock corners</label><p id="junctions"></p><output id="links"></output></details></aside>'+
   '<div class="sc-view"><div class="row"><button id="frontPose">Game angle</button><button id="homePose">Reset</button><button id="wirePose">Wire</button><button id="nearPose" class="on">Landscape</button></div>'+
   '<canvas id="terrainModel" aria-label="Paint the textured 3D terrain" tabindex="0"></canvas>'+
   '<div class="sc-caption"><output id="pixelReadout"></output><span>Drag to paint · Right-drag to rotate · Scroll to zoom</span></div></div>'+
   '<aside class="sc-right"><h3>Occurrence</h3><canvas width="320" height="320" id="siteMap"></canvas>'+
   '<div class="row tight"><button id="sitePrev" aria-label="Previous occurrence">‹</button><select id="site" aria-label="Occurrence"></select><button id="siteNext" aria-label="Next occurrence">›</button></div>'+
   '<p id="siteLayer"></p><output role="status" id="fitState"></output><p>Switch locations to check the same draft in each landscape. Only the outlined sprite receives brush strokes.</p></aside></div>'
 }
 async function open(f,M,k){
   const id=identity(f),button=$('editMesh');
   if(button)button.disabled=true;
   try{
     await load();
     const g=await (graph??=contacts());
     if(button&&!button.isConnected)return;
     start(f,id,M,k,g,await base(id))
   }catch(e){toast('Could not open mesh. '+e.message);console.error(e)}
   finally{if(button)button.disabled=false}
 }
 function start(f,id,M,k,g,grid){
   const dialog=document.createElement('dialog');
   dialog.id='sculpt';dialog.innerHTML=editorTemplate(f);document.body.append(dialog);
   dialog.showModal();
   let book=structuredClone(snapshot.book),tile=book.tiles[id]??blank();
   let brush=0,ink=1,undo=[],redo=[],stroke=null,saving=false;
   const locks=[true,true,true,true],view=$('terrainModel'),overlay=$('paintOverlay');
   const state=()=>JSON.stringify({book,tile});
   const saveState=()=>{undo.push(state());if(undo.length>60)undo.shift();redo=[]};
   let saved=state();
   const dirty=()=>state()!==saved;
   const restore=data=>{
     ({book,tile}=JSON.parse(data));if(book.tiles[id])book.tiles[id]=tile;refresh()
   };
   function linked(side,corner=false){
     const name=slot(id,side),items=corner?book.corners:book.edges;
     return items.find(e=>e.members.includes(name))?.members??(corner?g.nodes:g.edges).list(name)
   }
   function setBoundary(side,values,corner=false){
     const members=linked(side,corner),list=corner?book.corners:book.edges;
     const index=list.findIndex(e=>e.members.includes(slot(id,side)));
     if(index>=0)list.splice(index,1);
     if(corner?values!==0:values.some(h=>h!==0))list.push(corner?{members,height:values}:{members,heights:values})
   }
   // A rigid neighbor without an editable contact cannot follow a brush.
   // Never turn one of these edges into an independent writable boundary.
   const shareable=(side,corner=false)=>{
     const members=linked(side,corner);
     return members.length>1&&!members.some(n=>(corner?g.pins:g.fixed).has(n))
   };
   function allowed(i){
     if(corners.includes(i)&&($('cornerLock').checked||!shareable(corners.indexOf(i),true)))return false;
     const x=i%17,y=Math.floor(i/17);
     return !(y===0&&locks[0]||x===16&&locks[1]||y===16&&locks[2]||x===0&&locks[3])
   }
   // A repeated sprite may meet itself. A lock on any incident side
   // protects its aliases. Write each contact exactly once per stroke.
   function aliases(side,corner){
     return linked(side,corner).filter(n=>n.startsWith(id+'/')).map(n=>+n.slice(-1))
   }
   function unlocked(i){
     if(!allowed(i))return false;
     const c=corners.indexOf(i);
     if(c>=0)return aliases(c,true).every(d=>allowed(corners[d]));
     const x=i%17,y=Math.floor(i/17);
     if(x&&x<16&&y&&y<16)return true;
     return aliases(!y?0:x===16?1:y===16?2:3,false).every(d=>!locks[d])
   }
   function bake(z){
     const diff=z.map((v,i)=>Math.round((v-grid[i])*4096)/4096);
     tile.heights=Array.from({length:225},(_,i)=>diff[18+i%15+17*Math.floor(i/15)]);
     tile.bevel??=bevel(f);
     book.tiles[id]=tile;
     const old=profile(book,id,grid);
     for(let d=0;d<4;d++){
       for(const corner of [false,true]){
         const group=aliases(d,corner);
         if(group[0]!==d||!unlocked(corner?corners[d]:point(d,1)))continue;
         const sample=j=>{
           const indices=group.map(s=>corner?corners[s]:point(s,j));
           const delta=i=>Math.abs(z[i]-old[i]);
           return diff[indices.reduce((a,b)=>delta(b)>delta(a)?b:a)]
         };
         setBoundary(d,corner?sample(0):Array.from({length:15},(_,i)=>sample(i+1)),corner)
       }
     }
   }
   function fromLabels(){
     const z=materialField(tile,grid),prior=profile(book,id,grid);
     for(let i=0;i<289;i++){
       const x=i%17,y=Math.floor(i/17);
       if(!unlocked(i))z[i]=prior[i];
       else if(x&&x<16&&y&&y<16)z[i]+=tile.relief[(y-1)*15+x-1];
       else if(z[i]===grid[i])z[i]=prior[i]
     }
     bake(z)
   }
   function mark(x,y,reversed){
     const radius=(+$('brushSize').value-1)/2;
     if(!brush){
       const labels=tile.labels.split('');
       for(let v=0;v<16;v++)for(let u=0;u<16;u++){
         const i=u+16*v;
         if(visible(f,i)&&Math.hypot(u-x,v-y)<=radius+.15)labels[i]=reversed?'0':String(ink)
       }
       tile.labels=labels.join('');fromLabels();return
     }
     const strength=+$('strength').value/10,z=profile(book,id,grid),old=z.slice(),field=materialField(tile,grid);
     for(let i=0;i<289;i++){
       const a=i%17,b=Math.floor(i/17);
       const distance=Math.hypot(a-x-.5,b-y-.5),falloff=Math.exp(-1.4*distance**2/(radius+1)**2);
       if(!unlocked(i)||distance>radius+1)continue;
       const ring=[];
       if(a)ring.push(i-1);
       if(a<16)ring.push(i+1);
       if(b)ring.push(i-17);
       if(b<16)ring.push(i+17);
       const target=ring.reduce((v,j)=>v+old[j],0)/ring.length;
       z[i]+=falloff*strength*(brush===1?target-old[i]:reversed?-1:1);
       z[i]=Math.max(grid[i]-96,Math.min(grid[i]+96,z[i]));
       if(a>0&&a<16&&b>0&&b<16)tile.relief[(b-1)*15+a-1]=z[i]-field[i]
     }
     bake(z)
   }
   // The occurrence, including all diagonal neighbors and underlying
   // layers, is drawn by Survey using the same selected model as the game.
   const sites=rows.filter(r=>!r.animated&&identity(F[r.i])===id);
   let idx=Math.max(0,sites.findIndex(a=>a.M===M&&a.k===k));
   const menu=$('site'),status=$('fitState');
   menu.innerHTML=sites.map((a,i)=>{prep(a.M);return option(i,a.M.n+' ('+xy(a.k,a.M)+')')}).join('');
   let editableSite=false;
   const stage=viewport(view,()=>book,()=>({enabled:overlay.checked,labels:tile.labels,radius:(+$('brushSize').value-1)/2}),
     (actual,visible)=>{
       editableSite=actual===id&&visible;
       status.textContent=editableSite?'Editing #'+f.i:actual&&actual!==id?'Course variant · read only':!visible?'No visible pixels at this angle':'No published rock at this location';
       view.classList.toggle('can-paint',editableSite);
     });
   function visit(index){
     idx=(index+sites.length)%sites.length;menu.value=idx;
     const a=sites[idx],map=a.M,[x,y]=pos(a.k,map);
     $('siteLayer').textContent=(idx+1)+' of '+sites.length+' · '+lname(a.k,map);
     const c=ctx($('siteMap'));c.fillStyle='#19352f';c.fillRect(0,0,320,320);
     for(let v=-2;v<=2;v++)for(let u=-2;u<=2;u++){
       if(x+u<0||x+u>=map.w||y+v<0||y+v>=map.h)continue;
       const p=(y+v)*map.w+x+u;
       for(const key of keys(p,map,'composite'))paintTile(c,key,(u+2)*64,(v+2)*64,map,64);
     }
     border(c,128,128,64,64,'#ffe471');
     status.textContent='Building landscape…';editableSite=false;
     view.classList.remove('can-paint');stage.hover(-1);$('pixelReadout').value='';stage.show(map,a.k)
   }
   menu.onchange=()=>visit(+menu.value);
   btn('sitePrev',()=>visit(idx-1));btn('siteNext',()=>visit(idx+1));
   visit(idx);
   let last='';
   function refresh(){
     const shared=new Set(),affected=new Set([id]);
     for(let d=0;d<4;d++){
       if(!locks[d]&&!locks[(d+3)%4]&&shareable(d,true))linked(d,true).forEach(n=>shared.add(n.split('/')[0]));
       if(!locks[d])linked(d).forEach(n=>affected.add(n.split('/')[0]));
       if(unlocked(corners[d]))linked(d,true).forEach(n=>affected.add(n.split('/')[0]))
     }
     $('cornerLock').disabled=!shared.size;
     if(!shared.size)$('cornerLock').checked=true;
     $('junctions').textContent=shared.size?'Corner edits can reach '+shared.size+' sprite IDs.':'Ground contacts stay fixed. Unlock two linked sides to edit a shared corner.';
     $('links').textContent=affected.size===1?'Editing this sprite only':affected.size+' sprites share unlocked contacts';
     $('links').title=[...affected].join(' · ');
     for(const el of dialog.querySelectorAll('[data-height]'))el.value=tile.levels[el.dataset.height];
     for(const el of dialog.querySelectorAll('[data-brush]'))el.classList.toggle('on',+el.dataset.brush===brush);
     for(const el of dialog.querySelectorAll('[data-ink]'))el.classList.toggle('on',!brush&&ink===+el.dataset.ink);
     $('sizeLabel').value=$('brushSize').value+' px';
     $('strengthLabel').value=$('strength').value/10;
     $('amountRow').hidden=!brush;
     $('brushHint').textContent=brush===1?'Drag to soften height differences.':brush===2?'Drag to raise. Hold Shift to carve.':'Paint the outlined surface. Hold Shift to erase labels.';
     $('undoBrush').disabled=!undo.length;$('redoBrush').disabled=!redo.length;
     $('saveBrush').disabled=saving||!dirty();
     $('saveState').textContent=saving?'Saving…':dirty()?'Unsaved changes':book.tiles[id]?'Saved locally':'Original mesh';
     stage.color();
     const now=state();
     if(!stroke&&last!==now){last=now;stage.request()}
   }
   function paintHit(i,shift){
     if(i<0||i===stroke.last||!visible(f,i))return;
     stroke.last=i;
     mark(i%16,i>>4,shift)
   }
   let turn=false,reverse=false;
   if(tablet){
     padZoom(view);
     const bar=$('frontPose').parentElement;
     const touch=(title,fn)=>{
       const b=document.createElement('button');b.textContent=title;
       b.onclick=()=>fn(b.classList.toggle('on'));bar.append(b)
     };
     touch('Rotate',v=>turn=v);touch('Erase / lower',v=>reverse=v);
     view.parentElement.querySelector('.sc-caption span').textContent='Drag to paint · Use Rotate to inspect';
   }
   view.onpointerdown=e=>{
     if(saving||stroke)return;
     const i=stage.pick(e);
     if(e.button!==0||e.altKey||turn||i<0||!editableSite){stage.hover(-1);stage.rotate(e);return}
     if(!e.captured)view.setPointerCapture(e.pointerId);
     stroke={x:e.clientX,y:e.clientY,prior:state()};
     paintHit(i,e.shiftKey||reverse);refresh()
   };
   view.onpointermove=e=>{
     if(stage.move(e))return;
     const i=stage.pick(e);
     stage.hover(editableSite?i:-1);
     if(i<0||!editableSite)$('pixelReadout').value='';
     else{
       const j=i+(i>>4),z=profile(book,id,grid);
       $('pixelReadout').value=i%16+', '+(i>>4)+' · '+materials[tile.labels[i]]+' · Z '+((z[j]+z[j+18])/2).toFixed(2)
     }
     if(!stroke)return;
     // Sample along the drag in screen space. Never connect unrelated
     // source pixels through a fold or an intervening foreground layer.
     const n=Math.max(1,Math.ceil(Math.hypot(e.clientX-stroke.x,e.clientY-stroke.y)));
     for(let k=1;k<=n;k++)paintHit(stage.pick({clientX:stroke.x+(e.clientX-stroke.x)*k/n,
       clientY:stroke.y+(e.clientY-stroke.y)*k/n}),e.shiftKey||reverse);
     stroke.x=e.clientX;stroke.y=e.clientY;refresh()
   };
   view.onpointerleave=()=>stage.hover(-1);
   view.cancelPaint=()=>{
     if(!stroke)return;
     const before=stroke.prior;stroke=null;stage.hover(-1);restore(before)
   };
   const finish=()=>{
     if(!stroke)return;
     if(stroke.prior!==state()){undo.push(stroke.prior);if(undo.length>60)undo.shift();redo=[]}
     stroke=null;refresh()
   };
   view.addEventListener('lostpointercapture',finish);
   view.onpointercancel=view.onpointerup=finish;
   for(const input of dialog.querySelectorAll('[data-lock]')){
     const d=+input.dataset.lock;
     input.disabled=!shareable(d);
     input.parentElement.title=input.disabled?'Fixed terrain contact':linked(d).join(' · ');
     input.onchange=e=>{locks[d]=e.target.checked;refresh()}
   }
   overlay.onchange=$('cornerLock').onchange=refresh;
   $('strength').oninput=$('brushSize').oninput=refresh;
   for(const el of dialog.querySelectorAll('[data-ink]'))el.onclick=()=>{ink=+el.dataset.ink;brush=0;refresh()};
   for(const el of dialog.querySelectorAll('[data-brush]'))el.onclick=()=>{brush=+el.dataset.brush;refresh()};
   for(const el of dialog.querySelectorAll('[data-height]'))el.onchange=()=>{
     if(el.reportValidity()&&el.value!==''){saveState();tile.levels[el.dataset.height]=+el.value;fromLabels()}
     refresh()
   };
   btn('undoBrush',()=>{if(undo.length){redo.push(state());restore(undo.pop())}});
   btn('redoBrush',()=>{if(redo.length){undo.push(state());restore(redo.pop())}});
   btn('resetBrush',()=>{
     saveState();tile=blank();delete book.tiles[id];
     for(let d=0;d<4;d++){
       if(!locks[d])setBoundary(d,Array(15).fill(0));
       if(unlocked(corners[d]))setBoundary(d,0,true)
     }
     refresh()
   });
   $('resetBrush').title='Restore the native interior and any unlocked shared contacts';
   btn('saveBrush',async()=>{
     if(saving)return;
     const affected=new Set([id]);
     const before=empty(),after=empty();
     if(JSON.stringify(book.tiles[id])!==JSON.stringify(snapshot.book.tiles[id])){
       if(snapshot.book.tiles[id])before.tiles[id]=snapshot.book.tiles[id];
       if(book.tiles[id])after.tiles[id]=book.tiles[id]
     }
     for(const key of ['edges','corners']){
       const changed=(a,b)=>a[key].filter(x=>x.members.some(m=>m.startsWith(id+'/'))&&!b[key].some(y=>JSON.stringify(y)===JSON.stringify(x)));
       before[key]=changed(snapshot.book,book);after[key]=changed(book,snapshot.book);
       for(const entry of [...before[key],...after[key]])
         entry.members.forEach(name=>affected.add(name.split('/')[0]))
     }
     if(affected.size>2&&!confirm('Save shared boundary changes across '+affected.size+' sprite IDs?'))return;
     saving=true;refresh();dialog.querySelector('.sc-body').inert=true;dialog.querySelector('.sc-head').inert=true;
     try{
       snapshot=await post('/save-meshes',{version:snapshot.version,before,book:after});
       book=structuredClone(snapshot.book);tile=book.tiles[id]??blank();
       saved=state();orbit.redraw()
     }catch(e){alert(e.message)}
     finally{saving=false;dialog.querySelector('.sc-body').inert=false;dialog.querySelector('.sc-head').inert=false;refresh()}
   });
   const leave=()=>{if(!saving&&(!dirty()||confirm('Discard unsaved brush changes?')))dialog.close()};
   btn('exitBrush',leave);dialog.oncancel=e=>{e.preventDefault();leave()};
   dialog.onclose=()=>{stage.close();dialog.remove()};
   dialog.onkeydown=e=>{
     if((e.metaKey||e.ctrlKey)&&e.key.toLowerCase()==='z'){
       e.preventDefault();$(e.shiftKey?'redoBrush':'undoBrush').click()
     }
   };
   btn('homePose',stage.home);
   btn('frontPose',()=>{Object.assign(stage.pose,{yaw:0,pitch:30,zoom:1});stage.request()});
   btn('nearPose',()=>{$('nearPose').classList.toggle('on',!(stage.pose.solo=!stage.pose.solo));stage.request()});
   btn('wirePose',()=>{$('wirePose').classList.toggle('on',stage.pose.wire=!stage.pose.wire);stage.color()});
   refresh()
 }
 return {load,open,wire,preview,clear,version:()=>snapshot.version}
})();
