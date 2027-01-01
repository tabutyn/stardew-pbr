// Keep the map artwork as the drawing surface. All depth and 3D previews
// come from the same compiled operations used by the installed game.
const workshop=await (async()=>{
 const dialog=$('workshop'),canvas=$('stencil'),view=$('depthView');
 let panMode=false,snap=false;
 if(tablet){
   padZoom(canvas);padZoom(view);
   const option=(name,fn)=>{
     const b=document.createElement('button');b.textContent=name;
     b.onclick=()=>fn(b.classList.toggle('on'));$('fitInk').before(b)
   };
   option('Pan',v=>panMode=v);option('45°',v=>snap=v)
 }
 let library={drawings:[]},draft,original,site,artwork,editIndex=-1,selection,active,points=[],drag;
 let undo=[],redo=[],tool='Line',pose,pan,queued=0,ticket=0,busy=false,dirty=false,saving=false;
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
 function groups(){
   return library.drawings.filter(d=>!d.floor&&d.map===m.n).map(d=>({
     src:'Authored',label:d.name,cat:'My objects',drawing:d,keys:d.members.map(a=>key(a,m))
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
     floor:isFloor,repeat:isFloor||!!saved?.repeat,name:saved?.name||(isFloor?'Floor #'+members[0].tile:'')};
   artwork=canv(b.w,b.h);
   for(const a of members)paintTile(ctx(artwork),key(a,M),16*(a.x-b.x),16*(a.y-b.y),M);
   $('drawingKind').textContent=M.n+' · '+(isFloor?'All matching floors':'Connected object')+' · '+b.w+' × '+b.h+' px';
   $('drawingName').value=draft.name;$('repeatRow').hidden=isFloor;$('repeatDrawing').checked=draft.repeat;
   $('deleteDrawing').hidden=!original;
   dirty=!original||JSON.stringify(members)!==JSON.stringify(saved.members)&&!isFloor;
   undo=[];redo=[];points=[];drag=null;editIndex=-1;selection=-1;active=null;
   $('strokeSize').value=1;$('bevel').value=0;$('hinge').checked=false;
   $('effect').value=isFloor?'Inset':'Front';$('effect').onchange();
   $('viewMesh').classList.remove('on');$('workContext').classList.remove('on');
   $('showLines').checked=true;$('showGrid').checked=true;
   dialog.showModal();pose={yaw:30,pitch:34,zoom:1};pan={x:0,y:0,z:1};
   selectTool(isFloor?'Line':'Polygon');sync()
 }
 const defaults={'Grass 1':.5,'Grass 2':1,'Snow 1':.35,'Snow 2':.8,Top:1,Front:0,Slope:0,Raise:1,Inset:.5,Bulge:1};
 const titles={Top:'Flat top',Front:'Flat front',Slope:'Angled plane',Raise:'Extrude',Inset:'Inset',Bulge:'Bulge'};
 const planes=['Front','Top','Slope'];
 choose('effect',Object.keys(defaults).map(k=>[k,titles[k]||k]),'Inset');
 function fields(){
   const action=$('effect').value;
   $('amountLabel').textContent=action==='Front'?'Depth offset (px)':action==='Inset'?'Cut depth (px)':action==='Raise'?'Extrusion (px)':'Height (px)';
   $('slopeRow').hidden=action!=='Slope';$('hingeRow').hidden=!planes.includes(action);
   $('actionHint').textContent=({
     Front:'90° face. Its base sits at the lowest point of your outline.',
     Top:'A level plane at the given height.',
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
 const tools={Line:'Line',Free:'Freehand',Polygon:'Polygon',Box:'Rectangle',Tone:'Same color',Light:'Lighter pixels'};
 const instructions={Line:'Drag a straight line. Hold Shift to snap to 45°.',Free:'Drag a freehand line. Set a narrow width for seams.',Polygon:'Click vertices. Click the start or press Enter to close. Escape cancels.',Box:'Drag opposite corners of a rectangle.',Tone:'Pick a color to select matching pixels.',Light:'Pick a color to select it and all brighter pixels.'};
 for(const [id,title] of Object.entries(tools)){
   const button=document.createElement('button');button.textContent=title;button.dataset.tool=id;
   button.onclick=()=>selectTool(id);$('tools2d').append(button)
 }
 function selectTool(id){
   tool=id;points=[];active=null;
   document.querySelectorAll('[data-tool]').forEach(b=>b.classList.toggle('on',b.dataset.tool===id));
   $('sizeRow').hidden=!['Line','Free'].includes(id);
   $('bevelRow').hidden=['Tone','Light'].includes(id);
   $('drawHint').textContent=tablet?instructions[id].split(' Hold')[0].split(' Press')[0].replace(' or press Enter','').replace(' Escape cancels.',''):instructions[id]+' Scroll to zoom. Right-drag to pan.';
   draw()
 }
 function number(id){
   const e=$(id);return Math.max(+e.min,Math.min(+e.max,Number(e.value)||0))
 }
 function settings(shape,vertices){
   return {shape,points:vertices,action:$('effect').value,width:number('strokeSize'),amount:number('rise'),
     bevel:shape==='Pixels'?0:number('bevel'),angle:number('degrees'),join:!$('hingeRow').hidden&&$('hinge').checked}
 }
 function change(fn){
   undo.push(structuredClone(draft.steps));if(undo.length>60)undo.shift();redo=[];
   fn();dirty=true;points=[];active=null;editIndex=-1;selection=draft.steps.length-1;sync()
 }
 function add(shape,path){if(path.length)change(()=>draft.steps.push(settings(shape,path.slice())))}
 function historyStep(from,to){
   if(!from.length)return;
   to.push(draft.steps);draft.steps=from.pop();dirty=true;points=[];editIndex=-1;selection=draft.steps.length-1;sync()
 }
 btn('stepUndo',()=>historyStep(undo,redo));btn('stepRedo',()=>historyStep(redo,undo));
 function selectStep(i){
   editIndex=selection=i;
   const s=draft.steps[i];
   if(s){
     selectTool(({Polygon:'Polygon',Pixels:'Tone',Line:s.points.length>4?'Free':'Line'})[s.shape]);
     $('effect').value=s.action;$('strokeSize').value=s.width;$('bevel').value=s.bevel;
     $('rise').value=s.amount;$('degrees').value=s.angle;$('hinge').checked=!!s.join;fields()
   }
   stepList();draw()
 }
 function stepList(){
   $('steps').replaceChildren(...draft.steps.map((s,i)=>{
     const b=document.createElement('button');b.classList.toggle('on',i===editIndex);
     b.textContent=(i+1)+' · '+(titles[s.action]||s.action)+' · '+s.amount+' px';
     b.title=s.shape+' · '+s.bevel+' px inward bevel';b.onclick=()=>selectStep(i);return b
   }));
   $('stepActions').hidden=editIndex<0;
   $('earlier').disabled=editIndex<=0;$('later').disabled=editIndex===draft.steps.length-1;
   $('stepHint').textContent=editIndex>=0?'Update applies the settings to this operation. Drawing adds another.':'Select a step to change its depth, angle or bevel.';
   if(editIndex<0)$('steps').scrollTop=$('steps').scrollHeight
 }
 btn('nextStep',()=>selectStep(-1));
 btn('applyStep',()=>change(()=>{const s=draft.steps[editIndex];draft.steps[editIndex]=settings(s.shape,s.points)}));
 btn('removeStep',()=>change(()=>draft.steps.splice(editIndex,1)));
 function move(delta){
   const i=editIndex,j=i+delta;
   change(()=>draft.steps.splice(j,0,...draft.steps.splice(i,1)));selectStep(j)
 }
 btn('earlier',()=>move(-1));btn('later',()=>move(1));
 function sync(){
   $('stepUndo').disabled=!undo.length;$('stepRedo').disabled=!redo.length;
   message(dirty?'Unsaved changes':draft.floor?'Applies to matching floor sprites':'Saved on this map');
   stepList();draw();request()
 }
 const grid=()=>{
   const z=pan.z*Math.min((canvas.clientWidth-30)/site.w,(canvas.clientHeight-30)/site.h);
   return {z,x:(canvas.clientWidth-z*site.w)/2+pan.x,y:(canvas.clientHeight-z*site.h)/2+pan.y}
 };
 function draw(){
   if(!dialog.open||!pan)return;
   $('polyActions').hidden=tool!=='Polygon'||!points.length;$('finishPath').disabled=points.length<6;
   const {x,y,z}=grid(),w=canvas.clientWidth,h=canvas.clientHeight,d=devicePixelRatio;
   canvas.width=w*d;canvas.height=h*d;
   const g=ctx(canvas);g.scale(d,d);g.translate(x,y);g.scale(z,z);
   g.fillStyle='#314941';g.fillRect(0,0,site.w,site.h);
   g.drawImage(artwork,0,0);
   if($('showGrid').checked&&z>5){
     g.lineWidth=.7/z;g.strokeStyle='#0e1e2544';g.beginPath();
     for(let i=0;i<=site.w;i++){g.moveTo(i,0);g.lineTo(i,site.h)}
     for(let i=0;i<=site.h;i++){g.moveTo(0,i);g.lineTo(site.w,i)}
     g.stroke()
   }
   function trace(path,type,hot,width){
     if(!path.length)return;
     const color=hot?'#ffdf70':'#8efae4';
     g.fillStyle=color+(hot?'55':'21');
     if(type==='Pixels'){for(let i=0;i<path.length;i+=2)g.fillRect(path[i],path[i+1],1,1);return}
     g.beginPath();g.moveTo(path[0],path[1]);
     for(let i=2;i<path.length;i+=2)g.lineTo(path[i],path[i+1]);
     if(type==='Polygon'){g.closePath();g.fill()}
     if(type==='Line'){g.strokeStyle=g.fillStyle;g.lineWidth=width;g.lineCap='round';g.stroke()}
     g.lineWidth=(hot?2:1)/z;g.strokeStyle=color;g.stroke();
     if(hot&&type!=='Line')for(let i=0;i<path.length;i+=2){
       g.beginPath();g.arc(path[i],path[i+1],3.5/z,0,7);g.fillStyle=color;g.fill()
     }
   }
   if($('showLines').checked)draft.steps.forEach((s,i)=>trace(s.points,s.shape,i===selection,s.width));
   if(points.length)trace(tool==='Polygon'&&active?points.concat(active):points,tool==='Box'?'Polygon':tool==='Polygon'?'Open':'Line',true,number('strokeSize'))
 }
 function locate(e){
   const {x,y,z}=grid(),line=['Line','Free','Tone','Light'].includes(tool);
   const point=(v,len)=>line?Math.min(len-.5,Math.max(.5,Math.floor(v)+.5)):Math.min(len,Math.max(0,Math.round(v)));
   return [point((e.offsetX-x)/z,site.w),point((e.offsetY-y)/z,site.h)]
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
 canvas.oncontextmenu=e=>e.preventDefault();
 canvas.onpointerdown=e=>{
   canvas.setPointerCapture(e.pointerId);
   if(e.button!==0||e.altKey||panMode){drag={pan:true,x:e.clientX-pan.x,y:e.clientY-pan.y};return}
   const p=locate(e);
   if(['Tone','Light'].includes(tool)){colorSelect(p);return}
   if(tool==='Polygon'){
     if(points.length>=6&&p[0]===points[0]&&p[1]===points[1])return finish();
     if(p[0]!==points.at(-2)||p[1]!==points.at(-1))points.push(...p);
     active=null;draw();return
   }
   points=p;drag={p};draw()
 };
 canvas.onpointermove=e=>{
   const p=locate(e);
   if(drag?.pan){pan.x=e.clientX-drag.x;pan.y=e.clientY-drag.y}
   else if(tool==='Polygon'&&points.length)active=p;
   else if(drag){
     const [a,b]=drag.p;let [u,v]=p;
     if(tool==='Line'){
       if(e.shiftKey||snap){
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
 canvas.onpointerup=e=>{
   if(!drag)return;
   canvas.onpointermove(e);
   const moving=drag.pan;drag=null;
   if(moving)return;
   if(tool==='Box'&&(points[0]===points[4]||points[1]===points[5]))return cancel();
   add(tool==='Box'?'Polygon':'Line',points)
 };
 canvas.onpointercancel=cancel;
 canvas.onwheel=e=>{
   e.preventDefault();
   const x=e.offsetX-canvas.clientWidth/2,y=e.offsetY-canvas.clientHeight/2;
   const z=Math.max(.5,Math.min(24,pan.z*(e.deltaY<0?1.2:1/1.2)));
   pan.x=x-(x-pan.x)*z/pan.z;pan.y=y-(y-pan.y)*z/pan.z;pan.z=z;draw()
 };
 btn('fitInk',()=>{pan={x:0,y:0,z:1};draw()});
 $('showGrid').onchange=$('showLines').onchange=draw;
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
   if(!draft.steps.length){
     ctx(view).clearRect(0,0,view.width,view.height);$('loadState').textContent='Draw a stencil to build the first surface.';return
   }
   if(!moving)$('loadState').textContent='Building…';
   queued=setTimeout(render,moving?0:55)
 }
 async function render(){
   if(busy||!dialog.open||!draft.steps.length)return;
   busy=true;
   const rev=ticket,solo=!$('workContext').classList.contains('on'),first=draft.members[0];
   const generation=content,motionFrame=moving,started=performance.now();
   const scale=Math.min(devicePixelRatio,(motionFrame?motion.limit:900)/Math.max(view.clientWidth,view.clientHeight));
   const w=Math.max(1,Math.round(view.clientWidth*scale)),h=Math.max(1,Math.round(view.clientHeight*scale));
   try{
     const body={map:site.M.n,season,changes:orbit.choices(),pattern:draft,solo,plain:$('viewMesh').classList.contains('on'),
       tileX:first.x,tileY:first.y,layer:first.layer,width:w,height:h,anchorX:w/2,anchorY:h/2,
       x:site.x*16+site.w/2,y:site.y*16+site.h/2,pitch:pose.pitch,yaw:pose.yaw,
       zoom:Math.min(128,pose.zoom*Math.min(w,h)/(solo?26:Math.max(site.w,site.h)+38))};
     const r=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
     if(!r.ok)throw Error('Invalid draft. Check the dimensions or simplify the last path.');
     if(decodeURIComponent(r.headers.get('X-Pattern')||'')!==draft.id)throw Error('No matching placement. Check the layers, role and ground level.');
     const buf=await r.arrayBuffer();
     if(!dialog.open||generation!==content||rev!==ticket&&!(motionFrame&&moving))return;
     present(view,new ImageData(new Uint8ClampedArray(buf),w,h));
     if(motionFrame)motion.sample(performance.now()-started);
     $('loadState').textContent=fmt(+r.headers.get('X-Triangles'))+' triangles · Drag to rotate'+(tablet?'':' · Scroll to zoom');
     view.dataset.ready=String(rev)
   }catch(e){
     if(ticket===rev){$('loadState').textContent=e.message;ctx(view).clearRect(0,0,view.width,view.height)}
   }finally{busy=false;if(rev!==ticket&&dialog.open&&draft.steps.length){clearTimeout(queued);queued=setTimeout(render,0)}}
 }
 for(const id of ['workContext','viewMesh'])btn(id,()=>{$(id).classList.toggle('on');request()});
 btn('fitDepth',()=>{pose={yaw:30,pitch:34,zoom:1};request()});
 let spin;
 view.onpointerdown=e=>{view.setPointerCapture(e.pointerId);spin={x:e.clientX,y:e.clientY,...pose}};
 view.onpointermove=e=>{
   if(!spin)return;pose.yaw=spin.yaw+(e.clientX-spin.x)*.5;pose.pitch=Math.max(5,Math.min(90,spin.pitch+(e.clientY-spin.y)*.4));moveCamera()
 };
 view.onlostpointercapture=()=>{spin=null;endMotion()};
 view.onwheel=e=>{e.preventDefault();pose.zoom=Math.max(.2,Math.min(12,pose.zoom*(e.deltaY<0?1.15:1/1.15)));moveCamera()};
 new ResizeObserver(()=>{if(dialog.open){draw();request()}}).observe(view);
 function close(){
   if(saving||((dirty||points.length)&&!confirm('Discard the unsaved drawing?')))return;
   ticket++;content++;clearTimeout(settle);dialog.close()
 }
 dialog.oncancel=e=>{e.preventDefault();if(points.length)cancel();else close()};
 dialog.onkeydown=e=>{
   if(e.target.matches('input,select'))return;
   if(e.key==='Enter'&&points.length){e.preventDefault();finish()}
   if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='z'){
     e.preventDefault();if(points.length){points.splice(-2);draw()}else $(e.shiftKey?'stepRedo':'stepUndo').click()
   }
 };
 btn('leaveWorkshop',close);
 $('drawingName').oninput=()=>{dirty=true;draft.name=$('drawingName').value.trim();message('Unsaved changes')};
 $('repeatDrawing').onchange=()=>{dirty=true;draft.repeat=$('repeatDrawing').checked;sync()};
 async function save(remove=false){
   if(saving)return;
   if(!remove&&points.length){message('Finish or cancel the outline first.',true);return}
   if(!remove&&editIndex>=0){
     const s=draft.steps[editIndex],next=settings(s.shape,s.points);
     if(Object.keys(next).some(key=>s[key]!==next[key]))$('applyStep').click()
   }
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
       edit=null;mode='Authored';resetMap(true);
       const entry=items.find(e=>e.g.drawing?.id===draft.id);if(entry)select(entry,false)
     }
     toast(ok?'Saved and rebuilt '+M.n:'Saved. Check for another drawing on this placement.')
   }catch(e){if(dialog.open)message(e.message,true);else toast('Saved. Rebuild with R to check placement.')}
   finally{saving=false;dialog.inert=false}
 }
 btn('publish',()=>save());btn('deleteDrawing',()=>save(true));
 return {open,floor,groups,reload:async()=>{library=await api('/patterns',{});available=true},version:()=>library.version}
})();
