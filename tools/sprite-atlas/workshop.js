// Paint through the shared camera's depth-tested source coordinates.
const workshop=await (async()=>{
 const dialog=$('workshop'),view=$('depthView');
 const gamePose=()=>({yaw:0,pitch:30,zoom:1,x:0,y:0});
 let face=null,depthFrame=null,membershipDirty=false,initialName;
 // A flat annotation with no explicit height is a zero-displacement
 // step. Old clients keep the same heights when reading these drawings.
 const neutral=s=>s.action==='Raise'&&s.amount===0;
 const guide=s=>s.shape==='Line'&&neutral(s);
 const effectFor=s=>neutral(s)&&s.shape!=='Line'?'Top':s.action;
 const outline=(shape,points)=>({shape,points,action:'Raise',width:1,amount:0,bevel:0,angle:0,join:false});
 let library={drawings:[]},draft,original,site,artwork,editIndex=-1,active,points=[],drag;
 let undo=[],redo=[],tool='Select',pose,queued=0,ticket=0,busy=false,dirty=false,saving=false;
 const api=async(path,body)=>{
   const r=await atlasFetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
   if(!r.ok)throw Error(path==='/save-patterns'?'Save refused. Check the source or reload after another edit.':'Could not read the drawing library.');
   return r.json()
 };
 let available=orbit.hosted;
 if(available)try{library=await api('/patterns',{})}catch(e){available=false;toast(e.message)}
 const stamp=(k,M)=>{const f=tile(k,M),[x,y]=pos(k,M);return {x,y,layer:lname(k,M),sheet:f.a.toLowerCase(),columns:f.c,tile:f.i}};
 const key=(a,M)=>M.names.indexOf(a.layer)*M.N+a.y*M.w+a.x;
 const same=(a,b)=>a.layer===b.layer&&a.sheet===b.sheet&&a.columns===b.columns&&a.tile===b.tile;
 const order=m=>m.layer.startsWith('Back')?0:m.layer.startsWith('Buildings')?1:m.layer.startsWith('Front')?2:3;
 function groups(m){
   return library.drawings.filter(d=>!d.floor&&d.map===m.n).map(d=>({
     label:d.name,drawing:d,keys:d.members.map(a=>key(a,m))
   })).filter(g=>g.keys.every((k,i)=>k>=0&&tile(k)&&same(stamp(k,m),g.drawing.members[i])))
 }
 function bounds(members){
   const xx=members.map(v=>v.x),yy=members.map(v=>v.y);
   const x=Math.min(...xx),y=Math.min(...yy);
   return {x,y,w:16*(Math.max(...xx)-x+1),h:16*(Math.max(...yy)-y+1)}
 }
 function message(text,warn=false){$('notice').textContent=text;$('notice').classList.toggle('warn',warn)}
 function floor(M,k){
   const a=stamp(k,M);
   const saved=library.drawings.find(d=>d.floor&&same(a,d.members[0]));
   open(M,[k],saved,true)
 }
 function open(M,keys,saved,isFloor=false){
   if(saving)return;
   if(!orbit.hosted){toast('Open the hosted Atlas to save models.');return}
   if(!available){toast('Reload the Atlas to reconnect to the drawing library.');return}
   if(!keys.length||keys.some(k=>!tile(k,M)||M.anims.has(k))){toast('Pick static sprites on the map.');return}
   const members=keys.map(k=>stamp(k,M)).sort((a,b)=>order(a)-order(b));
   const b=bounds(members);
   if(!isFloor){
     // Reopening a translated copy edits the same map-wide template.
     if(!saved){
       const existing=library.drawings.find(d=>{
         if(d.floor||d.map!==M.n||d.members.length!==members.length)return false;
         const old=bounds(d.members);
         return d.members.every(a=>members.some(v=>same(a,v)&&a.x-old.x===v.x-b.x&&a.y-old.y===v.y-b.y))
       });
       if(existing)saved={...existing,members}
     }
     const used=library.drawings.find(d=>!d.floor&&d.id!==saved?.id&&d.map===M.n&&
       d.members.some(a=>members.some(v=>v.x===a.x&&v.y===a.y&&v.layer===a.layer)));
     if(used){toast('A selected sprite is part of '+used.name+'. Edit that object or remove the sprite.');return}
   }
   if(keys.length>256||b.w>512||b.h>512){toast('Select up to 256 sprites within 32 × 32 tiles.');return}
   const steps=structuredClone(saved?.steps||[]);
   if(saved){
     const old=bounds(saved.members),dx=isFloor?0:(old.x-b.x)*16,dy=isFloor?0:(old.y-b.y)*16;
     for(const s of steps){
       s.points=s.points.map((p,i)=>p+(i%2?dy:dx));
       if(s.points.some((p,i)=>p<0||p>(i%2?b.h:b.w)-(s.shape==='Pixels'?1:0))){
         toast('A stencil extends past the new bounds. Edit it before shrinking this group.');return
       }
     }
   }
   original=saved;site={M,...b};draft={id:saved?.id||crypto.randomUUID(),map:M.n,members,steps,
     floor:isFloor,repeat:true,name:saved?.name||(isFloor?'Floor #'+members[0].tile:'')};
   artwork=canv(b.w,b.h);
   for(const a of members)paintTile(ctx(artwork),key(a,M),16*(a.x-b.x),16*(a.y-b.y),M);
   depthFrame=null;
   $('drawingName').value=draft.name;
   $('deleteDrawing').hidden=!original;
   initialName=draft.name;
   membershipDirty=!isFloor&&(!original||JSON.stringify(members)!==JSON.stringify(saved.members));
   undo=[];redo=[];points=[];drag=null;editIndex=-1;active=null;
   $('strokeSize').value=1;$('bevel').value=0;$('hinge').checked=false;
   $('effect').value='Top';$('effect').onchange();
   for(const id of ['workContext','workLights','viewMesh'])toggle(id,id!=='viewMesh');
   dialog.showModal();pose=gamePose();
   selectTool('Select');sync()
 }
 const defaults={'Grass 1':.5,'Grass 2':1,'Snow 1':.35,'Snow 2':.8,Top:'',Front:0,Slope:0,Raise:1,Inset:.5,Bulge:1};
 const titles={Top:'Horizontal',Front:'Vertical',Slope:'Angled plane',Raise:'Extrude',Inset:'Inset',Bulge:'Bulge'};
 const planes=['Front','Top','Slope'];
 choose('effect',Object.keys(defaults).map(k=>[k,titles[k]||k]),'Inset');
 function fields(){
   const action=$('effect').value;
   toggle('horizontal',action==='Top'&&$('rise').value!=='');toggle('vertical',action==='Front');
   $('rise').placeholder=action==='Top'&&!$('hinge').checked?'Keep':'';
   $('amountLabel').textContent=action==='Front'?'Depth offset (px)':action==='Inset'?'Cut depth (px)':action==='Raise'?'Extrusion (px)':'Height (px)';
   $('slopeRow').hidden=action!=='Slope';$('hingeRow').hidden=!planes.includes(action);
   $('actionHint').textContent=({
     Front:'90° face. Its base sits at the lowest point of your outline.',
     Top:'Leave height blank to keep each pixel at its current height. Enter a height to level it.',
     Slope:'0° is level. 90° is vertical.',
     Raise:'Add to the existing surface. Pick a light color to lift individual blades.',
     Bulge:'Round the surface inside a closed outline.',
     Inset:'Carve a groove. The bevel stays inside your line.'
   })[action]||'Set a level, then extrude details over it.';
   if(planes.includes(action)&&$('hinge').checked){
     $('amountLabel').textContent='Join offset (px)';
     $('actionHint').textContent='Meet the previous surface at your first point. Use zero offset for an exact join.'
   }
 }
 $('effect').onchange=()=>{
   const effect=$('effect').value;
   $('rise').value=planes.includes(effect)&&$('hinge').checked?0:defaults[effect];fields()
 };
 $('hinge').onchange=$('effect').onchange;
 const tools={Line:'Line',Free:'Freehand',Polygon:'Polygon',Box:'Rectangle',Groove:'Groove',Pixels:'Pixels',Tone:'Same color',Light:'Lighter pixels'};
 const instructions={Select:'Select an outline or the area it encloses. Drag to orbit.',Pixels:'Paint pixels. Blank height keeps their elevation.',Line:'Draw between pixel corners. Join strokes to enclose a face.',Free:'Trace the boundary. Continue from any endpoint.',Groove:'Drag along a pixel edge to cut a seam.',Polygon:'Tap corners. Tap the first corner to close.',Box:'Drag between opposite corners.',Tone:'Pick a color to select matching pixels.',Light:'Pick a color to select it and brighter pixels.'};
 function menu(open){
   $('shapes').hidden=!open;$('addShape').setAttribute('aria-expanded',open);
   $('addShape').classList.toggle('on',open)
 }
 btn('addShape',()=>menu($('shapes').hidden));
 btn('activeShape',()=>menu($('shapes').hidden));
 btn('selectTool',()=>selectTool('Select'));
 dialog.addEventListener('pointerdown',e=>{if(!e.target.closest('.creation'))menu(false)});
 for(const [id,title] of Object.entries(tools)){
   const button=document.createElement('button');button.textContent=title;button.dataset.tool=id;
   button.onclick=()=>selectTool(id);$('shapes').append(button)
 }
 function selectTool(id){
   menu(false);tool=id;points=[];active=null;face=null;editIndex=-1;
   const select=id==='Select';
   view.classList.toggle('selecting',select);
   $('activeShape').hidden=select;$('activeShape').textContent=tools[id]||'';
   $('activeShape').classList.add('on');
   if(!select){
     $('hinge').checked=false;$('bevel').value=0;$('degrees').value=45;
     $('effect').value=id==='Groove'?'Inset':'Top';$('effect').onchange()
   }
   document.querySelectorAll('#workshop [data-tool]').forEach(b=>b.classList.toggle('on',b.dataset.tool===id));
   $('sizeRow').hidden=id!=='Groove';
   $('bevelRow').hidden=['Pixels','Tone','Light'].includes(id);
   $('drawHint').textContent=instructions[id];
   if(draft){stepList();showStatus()}
   draw()
 }
 function number(id){
   const e=$(id);return Math.max(+e.min,Math.min(+e.max,Number(e.value)||0))
 }
 function settings(shape,vertices){
   if(shape!=='Line'&&$('effect').value==='Top'&&!$('hinge').checked&&$('rise').value==='')return outline(shape,vertices);
   return {shape,points:vertices,action:$('effect').value,width:number('strokeSize'),amount:number('rise'),
     bevel:shape==='Pixels'?0:number('bevel'),angle:number('degrees'),join:!$('hingeRow').hidden&&$('hinge').checked}
 }
 function change(fn){
   undo.push(structuredClone(draft.steps));if(undo.length>60)undo.shift();redo=[];
   fn();face=null;dirty=true;points=[];active=null;editIndex=-1;sync()
 }
 function add(shape,path){
   if(!path.length)return;
   const boundary=shape!=='Pixels'&&tool!=='Groove';
   const s=boundary?outline(shape,path.slice()):settings(shape,path.slice());
   change(()=>draft.steps.push(s));
   if(boundary&&shape==='Polygon')chooseFace(s.points);
   if(shape==='Pixels')selectStep(draft.steps.length-1,tool);
 }
 function chooseFace(path){
   // The first segment, winding and hinge chosen by the artist survive
   // selecting the same boundary from another side or after a reload.
   const key=faceKey(path);
   const index=draft.steps.findLastIndex(s=>s.shape==='Polygon'&&!guide(s)&&faceKey(s.points)===key);
   selectStep(index);
   face=index<0?path:draft.steps[index].points;
   if(index<0){
     $('hinge').checked=false;
     $('effect').value='Top';$('effect').onchange()
   }
   stepList();draw()
 }
 function selectAt(u,v){
   const i=nearestLine(draft.steps,u,v,Math.min(.4,9/depthFrame.scale));
   if(i>=0){selectStep(i);return}
   if(u<0||v<0||u>=site.w||v>=site.h)return;
   const pixels=draft.steps.findLastIndex(s=>s.shape==='Pixels'&&
     s.points.some((x,i)=>!(i%2)&&x===Math.floor(u)&&s.points[i+1]===Math.floor(v)));
   if(pixels>=0){selectStep(pixels);return}
   try{
     const regions=stencilFaces(site.w,site.h,draft.steps),path=regions.pick(u,v);
     if(!path)return;
     chooseFace(path);
     if(editIndex<0)$('drawHint').textContent='Choose a direction or apply a surface operation.';
   }catch(error){message(error.message,true)}
 }
 function applyFace(stack){
   if(!face)return;
   const path=face,i=editIndex,s=settings('Polygon',path);
   change(()=>{
     if(stack||i<0)draft.steps.push(s);
     else draft.steps[i]=s
   });
   chooseFace(path)
 }
 // Assigning a plane is explicit. Blank pixel annotations keep relief.
 function orient(action){
   if(!face && draft.steps[editIndex]?.shape!=='Pixels')return;
   const keep=$('effect').value===action&&$('rise').value!=='';
   $('effect').value=action;
   if(!keep)$('rise').value=0;
   fields();
   if(face)applyFace(false);else $('applyStep').click()
 }
 btn('horizontal',()=>orient('Top'));btn('vertical',()=>orient('Front'));
 btn('applyFace',()=>applyFace(false));btn('stackFace',()=>applyFace(true));
 function historyStep(from,to){
   if(!from.length)return;
   to.push(draft.steps);draft.steps=from.pop();face=null;dirty=true;points=[];editIndex=-1;sync()
 }
 btn('stepUndo',()=>historyStep(undo,redo));btn('stepRedo',()=>historyStep(redo,undo));
 function selectStep(i,mode='Select'){
   selectTool(mode);editIndex=i;
   const s=draft.steps[i];
   if(s){
     if(s.shape==='Polygon'&&!guide(s))face=s.points;
     $('sizeRow').hidden=s.shape!=='Line';
     $('bevelRow').hidden=s.shape==='Pixels';
     $('effect').value=effectFor(s);$('strokeSize').value=s.width;$('bevel').value=s.bevel;
     $('rise').value=neutral(s)&&!guide(s)?'':s.amount;$('degrees').value=s.angle;$('hinge').checked=!!s.join;fields()
   }
   stepList();draw()
 }
 function stepList(){
   $('faceActions').hidden=!face;
   $('faceTitle').textContent=face?'Selected face':tool==='Select'?'Selection':tools[tool];
   $('applyFace').textContent=editIndex<0?'Apply to face':'Update face';
   $('stackFace').hidden=editIndex<0;
   const selected=draft.steps[editIndex];
   $('removeStep').hidden=!selected;
   if(selected){
     const kind=selected.shape==='Line'?'line':selected.shape==='Pixels'?'pixels':'face';
     $('removeStep').textContent='Delete '+kind;
     $('faceTitle').textContent=kind+' '+(editIndex+1);
     $('drawHint').textContent=guide(selected)?'Boundary stroke':'';
   }
   $('orientation').hidden=!face&&selected?.shape!=='Pixels';
   $('properties').hidden=!!selected?guide(selected):!face&&tool!=='Groove';
   if(face||selected)$('properties').parentElement.scrollTop=0;
   $('applyStep').hidden=!selected||!!face||guide(selected);
   if(selected)$('applyStep').textContent=selected.shape==='Pixels'?'Update pixels':'Update line';
   $('steps').replaceChildren(...draft.steps.map((s,i)=>{
     const b=document.createElement('button');b.classList.toggle('on',i===editIndex);
     const kind=s.shape==='Pixels'?'Pixels':s.shape==='Line'?'Line':'Face';
     const effect=neutral(s)?'Flat · keep height':(titles[s.action]||s.action)+' · '+s.amount+' px';
     b.textContent=(i+1)+' · '+(guide(s)?'Boundary':kind+' · '+effect);
     b.title=s.shape+' · '+s.bevel+' px inward bevel';b.onclick=()=>selectStep(i);return b
   }));
   $('stepActions').hidden=editIndex<0;
   $('earlier').disabled=editIndex<=0;$('later').disabled=editIndex===draft.steps.length-1;
   const steps=$('steps'),current=steps.children[editIndex];
   if(!current)steps.scrollTop=steps.scrollHeight;
   else if(current.offsetTop-steps.offsetTop<steps.scrollTop||current.offsetTop-steps.offsetTop+current.offsetHeight>steps.scrollTop+steps.clientHeight)
     steps.scrollTop=current.offsetTop-steps.offsetTop
 }
 btn('nextStep',()=>selectStep(-1));
 btn('applyStep',()=>{
   const i=editIndex,s=draft.steps[i];
   change(()=>draft.steps[i]=settings(s.shape,s.points));selectStep(i)
 });
 btn('removeStep',()=>{
   if(editIndex<0)return;
   change(()=>draft.steps.splice(editIndex,1));selectStep(-1)
 });
 function move(delta){
   const i=editIndex,j=i+delta;
   change(()=>draft.steps.splice(j,0,...draft.steps.splice(i,1)));selectStep(j)
 }
 btn('earlier',()=>move(-1));btn('later',()=>move(1));
 function pendingStep(){
   const s=draft.steps[editIndex];
   if(!s||guide(s))return false;
   const next=settings(s.shape,s.points);
   return Object.keys(next).some(k=>s[k]!==next[k])
 }
 function showStatus(){
   message(pendingStep()?'Update pending':dirty?'Not saved':original?'Saved':'')
 }
 for(const id of ['rise','degrees','bevel','strokeSize','effect','hinge']){
   $(id).addEventListener('change',()=>{fields();if(face&&editIndex<0)message('Apply pending');else showStatus()})
 }
 function sync(){
   $('stepUndo').disabled=!undo.length;$('stepRedo').disabled=!redo.length;
   dirty=membershipDirty||draft.name!==initialName||JSON.stringify(draft.steps)!==JSON.stringify(original?.steps||[]);
   showStatus();
   $('drawHint').textContent=instructions[tool];
   stepList();draw();
   // Boundary strokes do not displace geometry. Keep the current pick
   // buffer usable while the artist adds successive strokes.
   const geometry=JSON.stringify(draft.steps.filter(s=>!neutral(s)));
   if(!depthFrame||depthFrame.rev!==ticket||depthFrame.geometry!==geometry)request()
 }
 let painting=0;
 function draw(){
   if(!dialog.open)return;
   $('polyActions').hidden=tool!=='Polygon'||!points.length;$('finishPath').disabled=points.length<6;
   if(!painting)painting=requestAnimationFrame(()=>{painting=0;colorDepth()})
 }
 function overlay(g,z,live){
   function trace(path,type,hot,width){
     if(!path.length)return;
     const color=hot?'#ffe071':type==='Line'?'#79ffeb':'#88ddff';
     g.fillStyle=color+(hot?'55':'28');
     if(type==='Pixels'){
       g.lineWidth=1.1/z;g.strokeStyle=color;
       for(let i=0;i<path.length;i+=2){
         g.fillRect(path[i],path[i+1],1,1);g.strokeRect(path[i],path[i+1],1,1)
       }
       return
     }
     g.beginPath();g.moveTo(path[0],path[1]);g.lineJoin=g.lineCap='round';
     for(let i=2;i<path.length;i+=2)g.lineTo(path[i],path[i+1]);
     if(type==='Polygon'){g.closePath();g.fill('evenodd')}
     if(type==='Line'&&width){g.strokeStyle=g.fillStyle;g.lineWidth=width;g.stroke()}
     g.strokeStyle='#0b2932c4';g.lineWidth=(hot?4:3)/z;g.stroke();
     g.lineWidth=(hot?2.5:1.5)/z;g.strokeStyle=color;g.stroke();
     if(hot||type==='Line')for(let i=0;i<path.length;i+=type==='Line'?Math.max(2,path.length-2):2){
       g.beginPath();g.arc(path[i],path[i+1],3.2/z,0,7);g.fillStyle=color;g.fill()
     }
   }
   {
     const saved=s=>trace(s.points,s.shape,false,guide(s)?0:s.width);
     for(const s of draft.steps)if(s.shape!=='Line')saved(s);
     for(const s of draft.steps)if(s.shape==='Line')saved(s);
     const item=draft.steps[editIndex];
     if(item&&!face)trace(item.points,item.shape,true,guide(item)?0:item.width)
   }
   if(face)trace(face,'Polygon',true,1);
   if(live&&points.length)trace(tool==='Polygon'&&active?points.concat(active):points,
     tool==='Pixels'?'Pixels':tool==='Box'?'Polygon':tool==='Polygon'?'Open':'Line',true,tool==='Groove'?number('strokeSize'):0)
 }
 // Use the builder's visible source samples. The drawing moves with the
 // surface, including folded and occluded faces. Reuse it between picks.
 const mask=canv(1);
 function colorDepth(){
   const f=depthFrame;
   if(!dialog.open||!f||f.rev!==ticket)return;
   const {w,h,rgba,uv}=f;
   const z=Math.min(64,Math.max(1,Math.floor(1536/Math.max(site.w,site.h))));
   mask.width=site.w*z;mask.height=site.h*z;
   const g=ctx(mask);g.scale(z,z);
   const scale=Math.max(1,Math.min(z,f.scale));
   g.strokeStyle='#fff4b9';g.lineWidth=2.5/scale;g.strokeRect(0,0,site.w,site.h);
   overlay(g,scale,true);
   const ink=g.getImageData(0,0,mask.width,mask.height).data;
   const data=rgba.slice();
   for(let i=0;i<w*h;i++){
     if(uv[2*i]===65535)continue;
     const x=uv[2*i]*z>>7,y=uv[2*i+1]*z>>7;
     const j=4*(x+y*mask.width),a=ink[j+3]/255;
     if(a)for(let c=0;c<3;c++)data[4*i+c]=data[4*i+c]*(1-a)+ink[j+c]*a
   }
   present(view,new ImageData(data,w,h))
 }
 function source(e){
   const f=depthFrame;
   if(!f||f.rev!==ticket)return null;
   const x=Math.floor(e.offsetX*f.w/view.clientWidth),y=Math.floor(e.offsetY*f.h/view.clientHeight);
   const hit=(u,v)=>{
     if(u<0||v<0||u>=f.w||v>=f.h)return null;
     const i=2*(u+f.w*v);
     return f.uv[i]===65535?null:[f.uv[i]/128,f.uv[i+1]/128]
   };
   const p=hit(x,y);
   if(p||['Pixels','Tone','Light'].includes(tool))return p;
   // The far boundary is half-open. Accept a small endpoint miss.
   const pad=Math.min(8,Math.ceil(f.scale*.45*f.w/view.clientWidth));
   for(let d=1;d<=pad;d++)for(const [i,j] of [[d,0],[-d,0],[0,d],[0,-d],[d,d],[d,-d],[-d,d],[-d,-d]]){
     const q=hit(x+i,y+j);
     if(q&&Math.min(q[0],q[1],site.w-q[0],site.h-q[1])<.5)return q
   }
   return null
 }
 function locate([u,v]){
   // Only pixel brushes address cells. All new strokes snap to edges.
   return ['Pixels','Tone','Light'].includes(tool)?[Math.floor(u),Math.floor(v)]:[Math.round(u),Math.round(v)]
 }
 function paintPixels([x,y]){
   const u=Math.floor(x),v=Math.floor(y);
   const [a,b]=drag.last||[u,v];
   drag.last=[u,v];
   const n=Math.max(1,Math.abs(u-a),Math.abs(v-b));
   for(let i=1;i<=n;i++){
     const px=Math.round(a+(u-a)*i/n),py=Math.round(b+(v-b)*i/n);
     const id=px+py*site.w;
     if(drag.pixels.has(id)||points.length>=131072)continue;
     drag.pixels.add(id);
     if(drag.ink[id*4+3]>=128)points.push(px,py)
   }
 }
 function colorSelect([x,y]){
   const a=ctx(artwork).getImageData(0,0,site.w,site.h).data,i=4*(Math.floor(x)+site.w*Math.floor(y));
   if(a[i+3]<128){message('Choose an opaque pixel.',true);return}
   const bright=k=>a[k]*.2126+a[k+1]*.7152+a[k+2]*.0722;
   const picked=[];
   for(let j=0;j<a.length;j+=4)
     if(a[j+3]>=128&&(tool==='Light'?bright(j)>=bright(i):a[j]===a[i]&&a[j+1]===a[i+1]&&a[j+2]===a[i+2]))
       picked.push((j/4)%site.w,Math.floor(j/4/site.w));
   if(picked.length>131072){message('Select fewer pixels.',true);return}
   add('Pixels',picked)
 }
 function finish(){if(tool==='Polygon'&&points.length>=6)add('Polygon',points)}
 function cancel(){points=[];active=null;drag=null;draw()}
 btn('finishPath',finish);btn('dropPath',cancel);
 view.oncontextmenu=e=>e.preventDefault();
 let spin;
 view.onpointerdown=e=>{
   if(!e.captured)view.setPointerCapture(e.pointerId);
   if(e.button!==0||e.altKey||tool==='Select'){
     spin={x:e.clientX,y:e.clientY,select:tool==='Select'&&e.button===0&&!e.altKey,...pose};return
   }
   const sample=source(e);
   if(!sample)return;
   const p=locate(sample);
   if(tool==='Pixels'){
     points=[];drag={pixels:new Set(),ink:ctx(artwork).getImageData(0,0,site.w,site.h).data};paintPixels(p);draw();return
   }
   if(['Tone','Light'].includes(tool)){colorSelect(p);return}
   if(tool==='Polygon'){
     if(points.length>=6&&p[0]===points[0]&&p[1]===points[1])return finish();
     if(p[0]!==points.at(-2)||p[1]!==points.at(-1))points.push(...p);
     active=null;draw();return
   }
   points=p;drag={p};draw()
 };
 view.onpointermove=e=>{
   if(spin){
     if(!spin.moved&&Math.hypot(e.clientX-spin.x,e.clientY-spin.y)<5)return;
     spin.moved=true;pose.yaw=spin.yaw+(e.clientX-spin.x)*.5;pose.pitch=Math.max(5,Math.min(90,spin.pitch+(e.clientY-spin.y)*.4));moveCamera();return
   }
   if(!drag&&!points.length)return;
   const sample=source(e);
   if(!sample)return;
   const p=locate(sample);
   if(drag?.pixels)paintPixels(p);
   else if(tool==='Polygon'&&points.length)active=p;
   else if(drag){
     const [a,b]=drag.p;let [u,v]=p;
     if(tool==='Line'||tool==='Groove'){
       if(e.shiftKey){
         const dx=u-a,dy=v-b,ax=Math.abs(dx),ay=Math.abs(dy);
         if(ax>2*ay)v=b;else if(ay>2*ax)u=a;
         else{u=a+Math.sign(dx)*Math.min(ax,ay);v=b+Math.sign(dy)*Math.min(ax,ay)}
       }
       points=[a,b,u,v]
     }else if(tool==='Box')points=[a,b,u,b,u,v,a,v];
     else if(u!==points.at(-2)||v!==points.at(-1))points.push(u,v)
   }else return;
   draw()
 };
 view.onpointerup=e=>{
   if(spin){
     const select=spin.select&&!spin.moved;
     spin=null;endMotion();
     if(select){
       const p=source(e);
       if(p)selectAt(...p);else selectTool('Select')
     }
     return
   }
   if(!drag)return;
   view.onpointermove(e);
   drag=null;
   if(tool==='Pixels'){
     if(points.length)add('Pixels',points);else cancel();
     return
   }
   if(tool==='Box'&&(points[0]===points[4]||points[1]===points[5]))return cancel();
   if(points.every((v,i)=>v===points[i%2]))return cancel();
   add(tool==='Box'?'Polygon':'Line',points)
 };
 function stopDrag(){
   if(drag)cancel();
   spin=null;endMotion()
 }
 view.onpointercancel=view.onlostpointercapture=stopDrag;
 function undoTouch(){
   if(points.length){points.splice(-2);active=null;draw()}
   else $('stepUndo').click()
 }
 const motion=motionBudget();
 let moving=false,settle,content=0;
 function moveCamera(){
   moving=true;clearTimeout(settle);schedule();
   if(!spin)settle=setTimeout(endMotion,140)
 }
 function endMotion(){
   clearTimeout(settle);
   if(moving){moving=false;schedule()}
 }
 function request(){
   content++;moving=false;clearTimeout(settle);schedule()
 }
 function schedule(){
   ticket++;clearTimeout(queued);delete view.dataset.ready;
   if(!dialog.open)return;

   if(!moving)$('loadState').textContent='Building…';
   queued=setTimeout(render,moving?0:55)
 }
 async function render(){
   if(busy||!dialog.open)return;
   busy=true;
   const rev=ticket,solo=!$('workContext').classList.contains('on'),first=draft.members[0];
   const generation=content,motionFrame=moving,started=performance.now();
   const scale=Math.min(devicePixelRatio,(motionFrame?motion.limit:1200)/Math.max(view.clientWidth,view.clientHeight));
   const w=Math.max(1,Math.round(view.clientWidth*scale)),h=Math.max(1,Math.round(view.clientHeight*scale));
   try{
     const steps=draft.steps.filter(s=>!neutral(s));
     const pattern={...draft,name:draft.name||'Untitled',steps:steps.length?steps:[outline('Line',[0,0,site.w,0])]};
     const body={map:site.M.n,season,changes:orbit.choices(),pattern,solo,outlineUV:!motionFrame,lights:$('workLights').classList.contains('on'),plain:$('viewMesh').classList.contains('on'),
       tileX:first.x,tileY:first.y,layer:first.layer,width:w,height:h,anchorX:w/2+pose.x*scale,anchorY:h/2+pose.y*scale,
       x:site.x*16+site.w/2,y:site.y*16+site.h/2,pitch:pose.pitch,yaw:pose.yaw,
       zoom:Math.min(128,pose.zoom*(solo?Math.min(w,h)/24:Math.min(w/(site.w+8),h/(site.h+8))))};
     if(motionFrame&&view.dataset.generation===String(generation)&&await metal(view,body))return;
     const r=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
     if(!r.ok)throw Error('Invalid draft. Check the dimensions or simplify the last path.');
     if(decodeURIComponent(r.headers.get('X-Pattern')||'')!==draft.id)throw Error('No matching placement. Check the layers, role and ground level.');
     const buf=await r.arrayBuffer();
     if(!dialog.open||generation!==content||rev!==ticket&&!(motionFrame&&moving))return;
     const rgba=new Uint8ClampedArray(buf,0,w*h*4);
     if(motionFrame){present(view,new ImageData(rgba,w,h))}
     else{
       if(buf.byteLength!==w*h*8)throw Error('Update the local Atlas builder to enable 3D drawing.');
       const uv=new Uint16Array(buf,w*h*4);
       depthFrame={rev,w,h,rgba,uv,geometry:JSON.stringify(steps),scale:Number(r.headers.get('X-Scale'))/scale};
       colorDepth()
     }
     view.dataset.frame=r.headers.get('X-Frame');
     settled(view,r);view.dataset.generation=String(generation);
     if(motionFrame)motion.sample(performance.now()-started);
     $('loadState').textContent='';
     if(!motionFrame)view.dataset.ready=String(rev)
   }catch(e){
     if(ticket===rev){settled(view);$('loadState').textContent=e.message;ctx(view).clearRect(0,0,view.width,view.height)}
   }finally{busy=false;if(rev!==ticket&&dialog.open){clearTimeout(queued);queued=setTimeout(render,0)}}
 }
 function toggle(id,on){
   $(id).classList.toggle('on',on);$(id).setAttribute('aria-pressed',String(on))
 }
 for(const id of ['workContext','viewMesh','workLights'])btn(id,()=>{
   toggle(id,!$(id).classList.contains('on'));
   if(id==='workContext')Object.assign(pose,{zoom:1,x:0,y:0});
   request()
 });
 btn('fitDepth',()=>{pose=gamePose();request()});
 function zoomView(scale,x=view.clientWidth/2,y=view.clientHeight/2,dx=0,dy=0){
   const zoom=Math.max(.2,Math.min(12,pose.zoom*scale));
   x-=view.clientWidth/2;y-=view.clientHeight/2;
   pose.x=x+dx-(x-pose.x)*zoom/pose.zoom;
   pose.y=y+dy-(y-pose.y)*zoom/pose.zoom;
   pose.zoom=zoom;moveCamera()
 }
 gestures(view,{zoom:zoomView,cancel:stopDrag,end:endMotion,undo:undoTouch});
 view.onwheel=e=>{e.preventDefault();zoomView(e.deltaY<0?1.15:1/1.15,e.offsetX,e.offsetY)};
 btn('lessDepth',()=>zoomView(1/1.2));btn('moreDepth',()=>zoomView(1.2));
 new ResizeObserver(()=>{if(dialog.open){draw();request()}}).observe(view);
 function close(){
   if(saving||((dirty||points.length||pendingStep())&&!confirm('Discard the unsaved drawing?')))return;
   ticket++;content++;clearTimeout(settle);dialog.close()
 }
 dialog.onclose=()=>{depthFrame=null;settled(view)};
 dialog.oncancel=e=>{e.preventDefault();if(points.length)cancel();else close()};
 dialog.onkeydown=e=>{
   if(e.key==='Escape'&&!$('shapes').hidden){e.preventDefault();menu(false);return}
   if(e.target.matches('input,select'))return;
   if(['Delete','Backspace'].includes(e.key)&&editIndex>=0){e.preventDefault();$('removeStep').click();return}
   if(e.key==='Enter'&&points.length){e.preventDefault();finish()}
   if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='z'){
     e.preventDefault();if(points.length){points.splice(-2);draw()}else $(e.shiftKey?'stepRedo':'stepUndo').click()
   }
 };
 btn('leaveWorkshop',close);
 $('drawingName').oninput=()=>{dirty=true;draft.name=$('drawingName').value.trim();message('Not saved')};
 async function save(remove=false){
   if(saving)return;
   if(!remove&&points.length){message('Finish or cancel the outline first.',true);return}
   if(!remove&&face&&editIndex<0){message('Apply this face or deselect it before saving.',true);return}
   if(!remove&&pendingStep())$(face?'applyFace':'applyStep').click();
   if(!remove&&!draft.name){$('drawingName').focus();message('Name your object first.',true);return}
   if(remove&&!confirm('Remove this drawing and restore native placement?'))return;
   const before=library.drawings.filter(d=>d.id===draft.id);

   const drawings=remove?[]:[draft];
   const {M}=site,first=draft.members[0],k=key(first,M);
   const data={map:M.n,changes:orbit.choices(),season,width:1,height:1,pitch:35,zoom:1,
     tileX:first.x,tileY:first.y,layer:first.layer,x:first.x*16+8,y:first.y*16+8};
   saving=true;dialog.inert=true;message('Checking placement…');
   try{
     if(!remove&&draft.steps.length){
       const r=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({...data,pattern:draft})});
       if(!r.ok||decodeURIComponent(r.headers.get('X-Pattern')||'')!==draft.id)throw Error('Cannot build this placement. Check the role or overlapping members.')
     }
     library=await api('/save-patterns',{version:library.version,before,drawings});
     dirty=false;ticket++;content++;clearTimeout(settle);dialog.close();
     const r=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({...data,rebuild:true})});
     const ok=r.ok&&(remove||!draft.steps.length||decodeURIComponent(r.headers.get('X-Pattern')||'')===draft.id);
     if(draft.floor){orbit.redraw();if(M!==m)jump(M,k)}
     else{
       edit=null;resetMap(true);
       const entry=items.find(e=>e.g.drawing?.id===draft.id);if(entry)select(entry,false)
     }
     toast(ok?'Saved and rebuilt '+M.n:'Saved. Check for another drawing on this placement.')
   }catch(e){if(dialog.open)message(e.message,true);else toast('Saved. Rebuild with R to check placement.')}
   finally{saving=false;dialog.inert=false}
 }
 btn('publish',()=>save());btn('deleteDrawing',()=>save(true));
 return {open,floor,groups,reload:async()=>{library=await api('/patterns',{});available=true},version:()=>library.version}
})();
