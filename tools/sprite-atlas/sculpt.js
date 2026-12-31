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
 const native=new Map,zero=Array(289).fill(0);
 async function post(path,body){
   const r=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
   if(!r.ok)throw Error('Save rejected. Reload to check for newer edits.');
   return r.json()
 }
 async function load(){snapshot=await post('/meshes',{})}
 function base(id,cave){
   if(cave){
     const a=new Int16Array(bytes(meshes[cave]).buffer);
     return Array.from(a,v=>v/128)
   }
   if(!TILE_MODELS[id])return zero;
   if(!native.has(id))native.set(id,unzip(TILE_MODELS[id]).then(unpackModel).then(([v,t])=>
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
 function triangles(j,cut){
   const p=[j,j+1,j+18,j+17];
   if(!cut)return [[j,j+1,j+18],[j,j+18,j+17]];
   return [[p[cut%4],p[(cut+1)%4],p[(cut+2)%4]]]
 }
 function geometry(z,solid,trim){
   const v=new Float32Array(289*3),t=[];
   z.forEach((h,i)=>v.set([i%17,Math.floor(i/17)+h,h],3*i));
   for(let i=0;i<256;i++)if(solid(i)){
     const j=i+(i>>4);
     for(const tri of triangles(j,+trim?.[i]))t.push(...tri)
   }
   return [v,Int32Array.from(t)]
 }
 async function wire(f,id,cave,flat,M,k){
   const mask=M.cuts?.get(k%M.N),l=Math.floor(k/M.N)+1;
   const solid=i=>mask&&layer==='terrain'?mask[i]===l:visible(f,i);
   if(flat&&!cave&&!mask&&Array.from({length:256},(_,i)=>solid(i)).every(Boolean))return unpackModel(await unzip(TILE_MODELS.plane));
   const grid=flat&&!cave?zero:await base(id,cave);
   return geometry(cave||flat?grid:profile(snapshot.book,id,grid),solid,snapshot.book.tiles[id]?.bevel)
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
   const grids=new Map,adj=new Map,edges=groups(),nodes=groups();
   await Promise.all([...new Set(F.filter(editable).map(identity))].map(async id=>grids.set(id,await base(id))));
   for(const M of maps){
     if(M.route==='Mine'||!M.outTiles.length)continue;
     const byCell=new Map(M.outTiles.map(a=>[a[0],a])),back=M.names.indexOf('Back');
     for(const [p,l,,,,,,asset] of M.outTiles){
       const f=F[M.layers[l][p]];
       if(!editable(f))continue;
       const id=identity(f),a=byCell.get(p);
       if(asset&&asset!==id)continue;
       if(!adj.has(id))adj.set(id,sides.map(()=>new Map));
       for(let d=0;d<4;d++){
         const [dx,dy]=steps[d],q=p+dx+dy*M.w;
         if(p%M.w+dx<0||p%M.w+dx>=M.w||q<0||q>=M.w*M.h)continue;
         const b=byCell.get(q),other=b?b[1]:M.floorLayer[q]??back,n=F[M.layers[other]?.[q]];
         if(!n||n.empty)continue;
         const key=identity(n),dz=(b?b[4]:M.datum[q])-a[4],body=b?.[7]||key;
         const variants=adj.get(id)[d],label=key+' '+body+' '+dz;
         if(variants.has(label))continue;
         const z=b?grids.get(body)??await base(body):zero;
         const next={f:n,id:body,z,dz,site:M.n+' ('+q%M.w+', '+Math.floor(q/M.w)+')'};
         variants.set(label,next);
         if(!b||body!==key||!editable(n)||!(edgeGap({z:grids.get(id)},next,d)<=.001))continue;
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
   return {adj,edges,nodes}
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
 function editorTemplate(f){
   return '<div class="sc-head row"><div class="grow"><div class="eyebrow">Terrain model</div><h2>#'+f.i+' · '+esc(f.f)+'</h2></div>'+
   '<span id="saveState" role="status"></span><button id="undoBrush">Undo</button><button id="redoBrush">Redo</button><button id="resetBrush">Native</button><button id="saveBrush" class="primary">Save mesh</button><button id="exitBrush">Close</button></div>'+
   '<div class="sc-body"><div class="sc-left"><div class="row spread"><h3>Paint sprite</h3><label><input type="checkbox" id="paintOverlay" checked> Labels</label></div>'+
   '<canvas id="paint" width="512" height="512" aria-label="Paint sprite material or height"></canvas>'+
   '<div class="row spread"><output id="pixelReadout">16 × 16 pixels</output><span>17 × 17 vertices</span></div>'+
   '<div class="sc-tools">'+['Material','Smooth','Bulge'].map((t,i)=>'<button data-brush="'+i+'">'+t+'</button>').join('')+'</div>'+
   '<div id="palette">'+materials.map((t,i)=>'<button data-ink="'+i+'"><i style="background:'+hues[i]+'"></i>'+t+'</button>').join('')+'</div>'+
   '<label class="sc-row">Size <input type="range" id="brushSize" min="1" max="7" step="2" value="1"><output id="sizeLabel"></output></label>'+
   '<label class="sc-row" id="amountRow">Strength <input type="range" id="strength" min="1" max="10" value="4"><output id="strengthLabel"></output></label>'+
   '<small id="brushHint"></small><details><summary>Material elevations</summary>'+materials.slice(1,6).map((s,i)=>'<label class="sc-row">'+s+'<input type="number" step=".1" min="-8" max="8" data-height="'+i+'"> px</label>').join('')+'</details></div>'+
   '<div class="sc-view"><div class="row"><button id="frontPose">Game angle</button><button id="turnPose">Orbit</button><button id="wirePose">Wire</button><button id="nearPose" class="on">Neighbors</button></div>'+
   '<canvas id="terrainModel" aria-label="Textured mesh and four adjacent tiles"></canvas>'+
   '<div class="sc-caption">Drag to rotate · Scroll to zoom · Double-click to reset</div></div>'+
   '<div class="sc-right"><h3>Shared boundaries</h3><p>Choose a neighbor seen on a native map. Unlock a side to edit its shared vertices.</p>'+
   sides.map((s,i)=>'<div class="sc-contact"><div class="row spread"><strong>'+s+'</strong><label><input type="checkbox" checked data-lock="'+i+'"> Locked</label></div>'+
    '<select aria-label="'+s+' neighbor" data-side="'+i+'"></select><output id="gap'+i+'"></output></div>').join('')+
    '<label><input id="cornerLock" type="checkbox" checked> Lock corners</label><p id="junctions"></p><output id="links"></output></div></div>'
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
   const locks=[true,true,true,true],neighbors=[null,null,null,null],options=g.adj.get(id)??sides.map(()=>new Map);
   const paint=$('paint'),view=$('terrainModel'),picture=image(getArt(f)),overlay=$('paintOverlay');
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
   function allowed(i){
     if(corners.includes(i)&&$('cornerLock').checked)return false;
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
   const choices=options.map(a=>[...a.values()]);
   const updateNeighbors=()=>{
     const z=profile(book,id,grid);
     for(let d=0;d<4;d++){
       const option=choices[d][+dialog.querySelector('[data-side="'+d+'"]').value];
       neighbors[d]=option?{...option,z:profile(book,option.id,option.z),trim:book.tiles[option.id]?.bevel}:null;
       const gap=option?edgeGap({z},neighbors[d],d):null;
       const out=$('gap'+d),members=linked(d);
       out.className=gap>.01?'miss':'';
       out.textContent=(gap==null?'Open':gap<.01?'Matched':gap.toFixed(2)+' px gap')+' · '+(members.length>1?members.length+' linked sides':'Independent');
       out.title=members.join(' · ');out.dataset.gap=gap??''
     }
     const shared=new Set(),affected=new Set([id]);
     for(let d=0;d<4;d++){
       if(!locks[d]&&!locks[(d+3)%4])linked(d,true).forEach(n=>shared.add(n.split('/')[0]))
     }
     $('cornerLock').disabled=!shared.size;
     if(!shared.size)$('cornerLock').checked=true;
     $('junctions').textContent=shared.size?'Corner edits can reach '+shared.size+' sprite IDs through shared endpoints.':'Unlock two adjacent sides to inspect their common corner.';
     $('junctions').title=[...shared].join(' · ');
     for(let d=0;d<4;d++){
       if(!locks[d])linked(d).forEach(n=>affected.add(n.split('/')[0]));
       if(unlocked(corners[d]))linked(d,true).forEach(n=>affected.add(n.split('/')[0]))
     }
     $('links').textContent=affected.size===1?'Editing this sprite only':affected.size+' sprites share unlocked contacts';
     $('links').title=[...affected].join(' · ');
     return z
   };
   const [tx,ty]=pos(k,M);
   for(let d=0;d<4;d++){
     const [dx,dy]=steps[d],q=(ty+dy)*M.w+tx+dx;
     const a=M.outTiles.find(t=>t[0]===q),frame=F[M.layers[a?.[1]??M.floorLayer[q]??M.names.indexOf('Back')]?.[q]];
     const menu=dialog.querySelector('[data-side="'+d+'"]');
     const list=choices[d];
     const here=M.outTiles.find(t=>t[0]===k%M.N);
     const offset=(a?a[4]:M.datum[q])-(here?.[4]??0);
     const match=tx+dx<0||tx+dx>=M.w?-1:list.findIndex(n=>frame&&identity(n.f)===identity(frame)&&
       n.dz===offset&&n.id===(a?.[7]||identity(frame)));
     const place=M.n+' ('+(tx+dx)+', '+(ty+dy)+')';
     menu.innerHTML=list.map((n,i)=>option(i,'#'+n.f.i+'  ·  '+(i===match?place:n.site))).join('')+option(-1,'None');
     menu.value=match;
     menu.onchange=refresh;
     dialog.querySelector('[data-lock="'+d+'"]').onchange=e=>{locks[d]=e.target.checked;refresh()}
   }
   const pose={yaw:-.55,pitch:.65,zoom:1,wire:false,near:true};
   let drawing=0,held=null;
   function render(){
     if(drawing)return;
     drawing=requestAnimationFrame(()=>{
       drawing=0;if(!dialog.open)return;
       const z=updateNeighbors();
       textured(view,pose,{f,z,trim:book.tiles[id]?.bevel},neighbors)
     })
   }
   function refresh(){
     const c=ctx(paint);c.clearRect(0,0,512,512);c.drawImage(picture,0,0,512,512);
     for(let i=0;i<256;i++){
       const x=(i%16)*32,y=(i>>4)*32;
       if(overlay.checked&&+tile.labels[i]){c.fillStyle=hues[+tile.labels[i]]+'a8';c.fillRect(x,y,32,32)}
       if(!visible(f,i))c.clearRect(x,y,32,32);
       c.strokeStyle='#0b241e40';c.lineWidth=1;c.strokeRect(x+.5,y+.5,32,32)
     }
     for(let d=0;d<4;d++){
       const p=point(d,0),q=point(d,16);
       c.strokeStyle=locks[d]?'#ffd47d':'#99fbe5';c.lineWidth=6;c.beginPath();c.moveTo(p%17*32,Math.floor(p/17)*32);c.lineTo(q%17*32,Math.floor(q/17)*32);c.stroke()
     }
     for(const el of dialog.querySelectorAll('[data-height]'))el.value=tile.levels[el.dataset.height];
     for(const el of dialog.querySelectorAll('[data-brush]'))el.classList.toggle('on',+el.dataset.brush===brush);
     for(const el of dialog.querySelectorAll('[data-ink]'))el.classList.toggle('on',!brush&&ink===+el.dataset.ink);
     $('sizeLabel').value=$('brushSize').value+' px';
     $('strengthLabel').value=$('strength').value/10;
     $('amountRow').hidden=!brush;
     $('brushHint').textContent=brush===1?'Drag to soften height differences.':brush===2?'Drag to raise. Hold Shift to carve.':'Paint the left grid. Hold Shift to erase labels.';
     $('undoBrush').disabled=!undo.length;$('redoBrush').disabled=!redo.length;
     $('saveBrush').disabled=saving||!dirty();
     $('saveState').textContent=saving?'Saving…':dirty()?'Unsaved changes':book.tiles[id]?'Saved locally':'Original mesh';
     render()
   }
   paint.onpointerdown=e=>{
     if(e.button!==0||saving)return;
     paint.setPointerCapture(e.pointerId);saveState();stroke={};paint.onpointermove(e)
   };
   paint.onpointermove=e=>{
     const x=Math.floor(16*e.offsetX/paint.clientWidth),y=Math.floor(16*e.offsetY/paint.clientHeight),i=16*y+x;
     if(x<0||y<0||x>=16||y>=16)return;
     const j=i+y,z=profile(book,id,grid);
     $('pixelReadout').value=x+', '+y+' · '+(visible(f,i)?materials[tile.labels[i]]+' · Z '+((z[j]+z[j+18])/2).toFixed(2):'Transparent');
     if(!stroke||stroke.i===i||!visible(f,i))return;
     const n=stroke.i==null?1:Math.max(Math.abs(x-stroke.x),Math.abs(y-stroke.y));
     for(let k=1;k<=n;k++){
       const u=Math.round(x+(1-k/n)*((stroke.x??x)-x)),v=Math.round(y+(1-k/n)*((stroke.y??y)-y));
       if(visible(f,v*16+u))mark(u,v,e.shiftKey)
     }
     stroke={i,x,y};refresh()
   };
   paint.onlostpointercapture=paint.onpointercancel=paint.onpointerup=()=>{stroke=null};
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
     for(const key of ['edges','corners']){
       const changed=(a,b)=>a[key].filter(x=>!b[key].some(y=>JSON.stringify(y)===JSON.stringify(x)));
       for(const entry of [...changed(book,snapshot.book),...changed(snapshot.book,book)])
         entry.members.forEach(name=>affected.add(name.split('/')[0]))
     }
     if(affected.size>2&&!confirm('Save shared boundary changes across '+affected.size+' sprite IDs?'))return;
     saving=true;refresh();dialog.querySelector('.sc-body').inert=true;dialog.querySelector('.sc-head').inert=true;
     try{
       snapshot=await post('/save-meshes',{version:snapshot.version,book});
       saved=state();orbit.redraw()
     }catch(e){alert(e.message)}
     finally{saving=false;dialog.querySelector('.sc-body').inert=false;dialog.querySelector('.sc-head').inert=false;refresh()}
   });
   const leave=()=>{if(!saving&&(!dirty()||confirm('Discard unsaved brush changes?')))dialog.close()};
   btn('exitBrush',leave);dialog.oncancel=e=>{e.preventDefault();leave()};
   dialog.onclose=()=>{observer.disconnect();dialog.remove()};
   dialog.onkeydown=e=>{
     if((e.metaKey||e.ctrlKey)&&e.key.toLowerCase()==='z'){
       e.preventDefault();$(e.shiftKey?'redoBrush':'undoBrush').click()
     }
   };
   function turn(){Object.assign(pose,{yaw:-.55,pitch:.65,zoom:1});render()}
   btn('frontPose',()=>{Object.assign(pose,{yaw:0,pitch:Math.PI/6,zoom:1});render()});
   btn('turnPose',turn);
   for(const key of ['near','wire'])btn(key+'Pose',()=>{$(key+'Pose').classList.toggle('on',pose[key]=!pose[key]);render()});
   view.ondblclick=turn;
   view.onpointerdown=e=>{view.setPointerCapture(e.pointerId);held={x:e.clientX,y:e.clientY,...pose}};
   view.onpointermove=e=>{
     if(!held)return;
     pose.yaw=held.yaw+(e.clientX-held.x)*.01;
     pose.pitch=Math.min(1.57,Math.max(-1.4,held.pitch+(e.clientY-held.y)*.009));render()
   };
   view.onlostpointercapture=()=>{held=null};
   view.onwheel=e=>{e.preventDefault();pose.zoom=Math.max(.25,Math.min(6,pose.zoom*(e.deltaY<0?1.14:.877)));render()};
   const observer=new ResizeObserver(render);observer.observe(view);
   refresh()
 }

 // Inspect the exact indexed cells, using the same projection and height
 // scale as Reconstruction.Game. One texel is flat-coloured on both faces.
 function textured(canvas,pose,center,neighbors){
   const w=canvas.width=Math.round(canvas.clientWidth*devicePixelRatio),h=canvas.height=Math.round(canvas.clientHeight*devicePixelRatio);
   const c=ctx(canvas),ca=Math.cos(pose.yaw),sa=Math.sin(pose.yaw),up=Math.sin(pose.pitch),forward=Math.cos(pose.pitch);
   const stretch=1+(Math.max(0,ca)*Math.min(1,forward/.8660254))**2;
   const scale=pose.zoom*Math.min(w,h)/(pose.near?59:26),origin=center.z[144];
   const faces=[];
   function add({f,z,dz=0,trim},dx,dy){
     const tex=image(getArt(f)).rgba;
     const pts=z.map((v,i)=>{
       const x=i%17-8+16*dx,e=v+dz-origin,y=Math.floor(i/17)-8+16*dy+e;
       const a=x*ca-y*sa,b=y*ca+x*sa,t=e/Math.sqrt(3);
       return [w/2+a*scale,h/2+stretch*(b*up-t*forward)*scale,b*forward+t*up]
     });
     for(let i=0;i<256;i++){
       if(!visible(f,i))continue;
       const j=i+(i>>4);
       for(const [a,b,d] of triangles(j,+trim?.[i])){
         const slope=Math.abs(z[b]-z[a])+Math.abs(z[d]-z[b]);
         const tone=((dx||dy) ? .73 : 1)*(1-.16*Math.min(1,slope));
         const color='rgb('+[0,1,2].map(n=>Math.round(tex[4*i+n]*tone)).join(',')+')';
         faces.push({a:pts[a],b:pts[b],d:pts[d],depth:pts[a][2]+pts[b][2]+pts[d][2],color})
       }
     }
   }
   add(center,0,0);
   if(pose.near)neighbors.forEach((tile,i)=>{if(tile)add(tile,...steps[i])});
   faces.sort((a,b)=>a.depth-b.depth);
   c.lineJoin='round';c.lineWidth=pose.wire?Math.max(.8,devicePixelRatio*.7):1;
   for(const {a,b,d,color} of faces){
     c.fillStyle=color;c.strokeStyle=pose.wire?'#143b3b99':color;
     c.beginPath();c.moveTo(a[0],a[1]);c.lineTo(b[0],b[1]);c.lineTo(d[0],d[1]);c.closePath();c.fill();c.stroke()
   }
 }
 return {load,open,wire,version:()=>snapshot.version}
})();
