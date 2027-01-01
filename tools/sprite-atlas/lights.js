// Shared by the hosted Atlas and the local iPad WebKit controller.
// Only the preview scales with the device. Pins stay in native map pixels.
(()=>{
 const box=$('lightEditor'),stage=$('lightStage'),canvas=$('lightMap'),pick=$('lightPick');
 const art=document.createElement('canvas'),inputs=['lightX','lightY','lightSize'].map($);
 const hint='Tap to add a light. Drag a numbered light to move it. One tile is 16 px.';
 let key,before,pins,index,undo,drag,busy=true,session=0;
 const status=s=>$('lightStatus').textContent=s;
 const snapshot=()=>({pins:pins.map(p=>({...p})),index});
 function draw(){
  if(!box.open||!art.width)return;
  const s=Math.min(stage.clientWidth/art.width,stage.clientHeight/art.height);
  if(!s)return;
  const w=art.width*s,h=art.height*s,d=Math.min(2,devicePixelRatio||1);
  canvas.width=Math.round(w*d);canvas.height=Math.round(h*d);
  canvas.style.width=w+'px';canvas.style.height=h+'px';
  const g=canvas.getContext('2d');g.scale(d,d);g.imageSmoothingEnabled=false;
  g.drawImage(art,0,0,w,h);g.fillStyle='#0a141e42';g.fillRect(0,0,w,h);
  function marker(p,i){
   const x=p.x*s,y=p.y*s,r=p.size*s,active=i===index;
   g.lineWidth=active?2:1;g.strokeStyle=active?'#fff6cb':'#ffbb43';
   g.fillStyle=active?'#ffda6244':'#ffbb4326';
   g.fillRect(x-r/2,y-r/2,r,r);g.strokeRect(x-r/2,y-r/2,r,r);
   g.beginPath();g.arc(x,y,11,0,Math.PI*2);g.fillStyle=active?'#ffe496':'#222827';g.fill();g.stroke();
   g.fillStyle=active?'#202727':'white';g.font='bold 13px system-ui';g.textAlign='center';g.textBaseline='middle';
   g.fillText(i+1,x,y);
  }
  pins.forEach((p,i)=>{if(i!==index)marker(p,i)});
  if(pins[index])marker(pins[index],index);
 }
 new ResizeObserver(draw).observe(stage);
 function refresh(){
  const pin=pins[index];
  pick.replaceChildren(...(pins.length?pins.map((p,i)=>new Option('Light '+(i+1),i)):[new Option('No lights','-1')]));
  pick.value=index;pick.disabled=$('lightDelete').disabled=busy||!pin;
  inputs.forEach((el,i)=>{el.disabled=busy||!pin;el.value=pin?[pin.x,pin.y,pin.size][i]:''});
  $('lightUndo').disabled=busy||!undo.length;
  $('lightSave').disabled=busy||!undo.length;
  draw()
 }
 async function send(path,data){
  const res=await atlasFetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
  if(!res.ok)throw Error('Could not access the light library. Check the Atlas server.');
  return res.json()
 }
 btn('roomLights',async()=>{
  const id=++session,M=m;
  key=M.n.replaceAll('\\','/').toLowerCase().replace(/^maps\//,'').replace(/\.xnb$/,'');
  busy=true;drag=null;undo=[];pins=[];index=-1;
  $('lightTitle').textContent=M.n+' · Ceiling lights';
  art.width=M.w*16;art.height=M.h*16;
  inputs[0].max=art.width-1;inputs[1].max=art.height-1;
  const g=art.getContext('2d');
  for(let i=0;i<M.N;i++)for(const k of keys(i,M,'composite'))paintTile(g,k,i%M.w*16,Math.floor(i/M.w)*16,M);
  box.showModal();refresh();status('Loading lights…');
  try{
   const data=await send('/lights',{});
   if(session!==id)return;
   before=data[key]||[];pins=before.map(p=>({...p}));index=pins.length-1;
   busy=false;status(hint);refresh()
  }catch(e){if(session===id)status(e.message)}
 });
 const point=e=>{
  const r=canvas.getBoundingClientRect();
  return {x:Math.max(0,Math.min(art.width-1,Math.round((e.clientX-r.left)*art.width/r.width))),
          y:Math.max(0,Math.min(art.height-1,Math.round((e.clientY-r.top)*art.height/r.height)))}
 };
 canvas.onpointerdown=e=>{
  if(busy||drag||e.button!==0)return;
  const p=point(e),old=snapshot();
  let best=17*art.width/canvas.clientWidth,hit=-1;
  pins.forEach((q,i)=>{const dist=Math.hypot(q.x-p.x,q.y-p.y);if(dist<=best){hit=i;best=dist}});
  if(hit<0){
   if(pins.length>=24)return status('This map has 24 lights. Remove one to add another.');
   index=pins.push({...p,size:24})-1
  }else index=hit;
  drag={old,id:e.pointerId,start:p,pin:{...pins[index]}};
  canvas.setPointerCapture(e.pointerId);status(hint);refresh()
 };
 canvas.onpointermove=e=>{
  if(drag?.id!==e.pointerId)return;
  const p=point(e),q=pins[index];
  q.x=Math.min(art.width-1,Math.max(0,drag.pin.x+p.x-drag.start.x));
  q.y=Math.min(art.height-1,Math.max(0,drag.pin.y+p.y-drag.start.y));
  inputs[0].value=q.x;inputs[1].value=q.y;draw()
 };
 canvas.onlostpointercapture=e=>{
  if(drag?.id!==e.pointerId)return;
  if(JSON.stringify(pins)!==JSON.stringify(drag.old.pins))undo.push(drag.old);
  drag=null;refresh()
 };
 pick.onchange=()=>{index=+pick.value;refresh()};
 inputs.forEach((el,i)=>el.onchange=()=>{
  if(!el.checkValidity()||!el.value){status('Use whole coordinates and an even size from 4 to 96 px.');refresh();return}
  undo.push(snapshot());pins[index][['x','y','size'][i]]=+el.value;status(hint);refresh()
 });
 btn('lightDelete',()=>{undo.push(snapshot());pins.splice(index,1);index=Math.min(index,pins.length-1);refresh()});
 btn('lightUndo',()=>{({pins,index}=undo.pop());status(hint);refresh()});
 btn('lightCancel',()=>box.close());
 box.onclose=()=>{session++;drag=null};
 btn('lightSave',async()=>{
  if(new Set(pins.map(p=>p.x+','+p.y)).size!==pins.length)return status('Move the overlapping centers apart.');
  busy=true;refresh();status('Saving lights…');
  const id=session;
  try{
   const result=await send('/save-lights',{map:key,before,after:pins});
   if(!result.saved)throw Error('This layout changed elsewhere. Reopen Lights to see the saved version.');
   if(id===session){box.close();$('hud').textContent='Ceiling lights saved'}
  }catch(e){if(id===session){busy=false;refresh();status(e.message)}}
 })
})();
