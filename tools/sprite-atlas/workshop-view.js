// The drawing camera never rotates. Panning and magnification can reuse
// its color and pick planes immediately, even during a render round trip.
const buffer=canv(1),peek=$('peek'),cameraButton=$('peekCamera');
const lamps=[$('keyLight'),$('fillLight')];
const clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
let ticket=0,queued,working=false,job,zoomTimer,adjust,armed,holding,lightDrag,lights;
let cachedSide,sideKey;
function resetView(){
  pose=gamePose();pan=adjust=holding=lightDrag=null;
  lights=[{x:-.8,y:.38},{x:.8,y:.38}];
  delete view.dataset.ready;
  $('loadState').textContent='';$('amountReadout').hidden=true;
  placeLamps();hidePeek()
}
function releaseView(){
  ticket++;job=null;clearTimeout(queued);clearTimeout(zoomTimer);
  depthFrame=cachedSide=sideKey=adjust=holding=lightDrag=null;
  buffer.width=view.width=peek.width=1;
  hidePeek()
}
function transform(f){
  const width=view.clientWidth,height=view.clientHeight;
  const scale=pose.zoom/f.pose.zoom*width/f.w;
  return {scale,left:width/2+pose.x-scale*(f.w/2+f.pose.x*f.w/f.width),
    top:height/2+pose.y-scale*(f.h/2+f.pose.y*f.w/f.width)}
}
function paintView(){
  const f=depthFrame;
  if(!f||!dialog.open)return;
  const {scale,left,top}=transform(f);
  const ratio=Math.min(devicePixelRatio,1200/Math.max(view.clientWidth,view.clientHeight));
  const width=Math.round(view.clientWidth*ratio),height=Math.round(view.clientHeight*ratio);
  if(view.width!==width)view.width=width;
  if(view.height!==height)view.height=height;
  const g=ctx(view);
  g.imageSmoothingEnabled=false;g.clearRect(0,0,width,height);
  g.drawImage(buffer,left*ratio,top*ratio,scale*ratio*f.w,scale*ratio*f.h)
}
function transformView(){
  paintView();delete view.dataset.ready;clearTimeout(zoomTimer);
  zoomTimer=setTimeout(finishZoom,110)
}
function finishZoom(){
  clearTimeout(zoomTimer);
  if(depthFrame&&!depthFrame.preview&&depthFrame.pose.zoom===pose.zoom&&depthFrame.pose.x===pose.x&&depthFrame.pose.y===pose.y&&depthFrame.rev===ticket){
    view.dataset.ready=String(ticket);return
  }
  request()
}
function zoomView(scale,x=view.clientWidth/2,y=view.clientHeight/2,dx=0,dy=0){
  if(holding||adjust)return;
  const zoom=clamp(pose.zoom*scale,.2,12);
  x-=view.clientWidth/2;y-=view.clientHeight/2;
  pose.x=x+dx-(x-pose.x)*zoom/pose.zoom;
  pose.y=y+dy-(y-pose.y)*zoom/pose.zoom;
  pose.zoom=zoom;transformView()
}
gestures(view,{zoom:zoomView,cancel:stopDrag,end:finishZoom,undo:undoTouch});
view.onwheel=e=>{e.preventDefault();zoomView(e.deltaY<0?1.15:1/1.15,e.offsetX,e.offsetY)};
btn('lessDepth',()=>zoomView(1/1.2));btn('moreDepth',()=>zoomView(1.2));
btn('fitDepth',()=>{pose=gamePose();paintView();finishZoom()});
new ResizeObserver(()=>{if(dialog.open){placeLamps();request()}}).observe(view);

function toggle(id,on){
  $(id).classList.toggle('on',on);$(id).setAttribute('aria-pressed',String(on))
}
function placeLamps(){
  // Keep each handle reachable even when dragged into a corner or over its partner.
  const w=view.clientWidth,h=view.clientHeight;
  const handles=lights.map(({x,y})=>{
    const top=clamp((y+1)*h/2,24,h-24);
    const left=clamp((x+1)*w/2,top<220||top>h-90?92:24,top>h-90?w-182:w-24);
    return {left,top}
  });
  const [a,b]=handles;
  if(Math.hypot(a.left-b.left,a.top-b.top)<44)
    b.top=a.top+(a.top+46<h-90?46:-46);
  handles.forEach(({left,top},i)=>{
    lamps[i].style.left=left+'px';lamps[i].style.top=top+'px'
  })
}
// A handle controls a direction on the upper hemisphere. The same
// world-space direction is used for the main frame and both side views.
lamps.forEach((button,i)=>{
  button.onpointerdown=e=>{
    if(e.button!==0||holding||lightDrag||adjust)return;
    e.preventDefault();button.setPointerCapture(e.pointerId);
    lightDrag={id:e.pointerId,x:e.clientX,y:e.clientY,before:lights[i]}
  };
  button.onpointermove=e=>{
    if(lightDrag?.id!==e.pointerId)return;
    const a=lightDrag;
    const x=clamp(a.before.x+2*(e.clientX-a.x)/view.clientWidth,-1,1);
    const y=clamp(a.before.y+2*(e.clientY-a.y)/view.clientHeight,-1,1);
    lights[i]={x,y};placeLamps();request('moving')
  };
  button.onpointerup=button.onpointercancel=button.onlostpointercapture=e=>{
    if(lightDrag?.id!==e.pointerId)return;
    if(e.type==='pointercancel')lights[i]=lightDrag.before;
    lightDrag=null;placeLamps();request()
  };
  button.onkeydown=e=>{
    const delta={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowDown:[0,1],ArrowUp:[0,-1]}[e.key];
    if(!delta)return;
    e.preventDefault();const p=lights[i];
    lights[i]={x:clamp(p.x+delta[0]*.05,-1,1),y:clamp(p.y+delta[1]*.05,-1,1)};
    placeLamps();request()
  }
});

function hidePeek(){
  peek.hidden=true;peek.classList.remove('profile');
  cameraButton.parentElement.hidden=false;
  cameraButton.parentElement.style.transform='';
  cameraButton.classList.remove('on');
  $('amountReadout').hidden=true
}
function showSide(image,small){
  if(!image)return;
  present(peek,image);peek.classList.toggle('profile',small);
  cameraButton.parentElement.hidden=small;
  peek.hidden=false
}
function beginPeek(e){
  if(holding||adjust||lightDrag||e.button!==0)return;
  e.preventDefault();
  if(!e.captured)cameraButton.setPointerCapture(e.pointerId);
  holding={id:e.pointerId,x:e.clientX,y:e.clientY,yaw:82,pitch:10};
  cameraButton.classList.add('on');
  if(cachedSide)showSide(cachedSide,false);
  request('camera')
}
function orbitPeek(e){
  if(holding?.id!==e.pointerId)return;
  const dx=e.clientX-holding.x,dy=e.clientY-holding.y;
  holding.yaw=82+dx*360/Math.max(260,view.clientWidth-78);
  holding.pitch=clamp(10-dy*92/Math.max(200,view.clientHeight-78),5,90);
  cameraButton.parentElement.style.transform='translate('+clamp(dx,-10,view.clientWidth-69)+'px,'+clamp(dy,69-view.clientHeight,10)+'px)';
  request('camera')
}
function endPeek(e){
  if(!holding||e&&e.pointerId!==holding.id)return;
  holding=null;hidePeek();
  if(!view.dataset.ready)request()
}
cameraButton.onpointerdown=beginPeek;
cameraButton.onpointermove=orbitPeek;
cameraButton.onpointerup=cameraButton.onpointercancel=cameraButton.onlostpointercapture=endPeek;
cameraButton.onkeydown=e=>{
  if(e.key===' '||e.key==='Enter'){
    e.preventDefault();beginPeek({captured:true,pointerId:-1,button:0,clientX:0,clientY:0,preventDefault(){}})
  }
};
cameraButton.onkeyup=cameraButton.onblur=()=>{if(holding?.id===-1)endPeek()};
window.addEventListener('blur',()=>{endPeek();if(adjust)endAdjust(null,true)});

function arm(kind){
  armed=kind;
  toggle('heightTool',kind==='rise');toggle('bevelTool',kind==='bevel');
  view.classList.toggle('adjusting',!!kind);
  $('selectTool').classList.toggle('on',!kind&&tool==='Select')
}
function beginAdjust(kind,e,icon){
  if(!face||holding||adjust||lightDrag)return;
  if(icon){e.preventDefault();if(!e.captured)e.currentTarget.setPointerCapture(e.pointerId)}
  const field=$(kind);
  adjust={id:e.pointerId,kind,icon,field,start:e.clientY,old:field.value,was:armed,
    unit:clamp((depthFrame?.scale||24)*.65,8,32)};
  arm(kind);
  if(cachedSide)showSide(cachedSide,true);
  else request('scrub');
  showAmount()
}
function showAmount(){
  const front=$('effect').value==='Front',bevel=adjust.kind==='bevel';
  $('amountReadout').textContent=(bevel?'Bevel':front?'Depth':$('effect').value==='Inset'?'Cut':'Height')+'  '+number(adjust.kind)+' px';
  $('amountReadout').hidden=false
}
function changeAdjust(e){
  const a=adjust;
  if(!a||a.id!==e.pointerId)return;
  const dy=a.start-e.clientY;
  if(!a.moved&&Math.abs(dy)<4)return;
  a.moved=true;
  // Screen art is registered to Y-Z. An offset translates the face
  // along that camera ray. For a front plane the offset changes depth.
  const inset=a.kind==='rise'&&$('effect').value==='Inset';
  const value=clamp(Math.round(((+a.old||0)+(inset?-1:1)*dy/a.unit)*4)/4,
    inset?0:+a.field.min,+a.field.max);
  if(a.field.value===String(value))return;
  a.field.value=value;fields();showAmount();request('scrub')
}
function endAdjust(e,cancelled=false){
  if(!adjust||e&&adjust.id!==e.pointerId)return;
  if(e&&!cancelled)changeAdjust(e);
  const a=adjust;adjust=null;hidePeek();
  const changed=!cancelled&&a.moved&&a.old!==a.field.value;
  if(!changed){
    a.field.value=a.old;fields();
    arm(a.icon&&!cancelled&&!a.moved?(a.was===a.kind?null:a.kind):a.was);
    if(a.moved||!view.dataset.ready||depthFrame?.preview)request();
    return
  }
  applyFace(false);
  if(!a.icon)arm(a.kind)
}
for(const [id,kind] of [['heightTool','rise'],['bevelTool','bevel']]){
  const b=$(id);
  b.onpointerdown=e=>{if(e.button===0)beginAdjust(kind,e,true)};
  b.onpointermove=changeAdjust;
  b.onpointerup=e=>endAdjust(e);
  b.onpointercancel=b.onlostpointercapture=e=>endAdjust(e,true);
  b.onclick=e=>{if(e.detail===0&&e.isTrusted)arm(armed===kind?null:kind)}
}

// Coalesce input while a frame is in flight. Main and inset share one
// pattern, projection implementation and source texture in the builder.
function request(mode='main'){
  if(!dialog.open)return;
  if(mode==='main'||mode==='moving'){
    ticket++;delete view.dataset.ready;
    if(!depthFrame)$('loadState').textContent='Building…'
  }
  job=mode;
  if(!working&&!queued)queued=setTimeout(render,0)
}
function currentSteps(scrub){
  const steps=draft.steps.slice();
  if(scrub&&face&&adjust?.moved){
    const step=settings('Polygon',face);
    if(editIndex<0)steps.push(step);else steps[editIndex]=step
  }
  return steps.filter(s=>!neutral(s))
}
async function imageFor(body){
  const r=await atlasFetch('/render',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
  if(!r.ok)throw Error('Invalid draft. Check the dimensions or simplify the last path.');
  if(decodeURIComponent(r.headers.get('X-Pattern')||'')!==body.pattern.id)throw Error('No matching placement. Check the layers, role and ground level.');
  const buf=await r.arrayBuffer(),size=body.width*body.height*4;
  if(buf.byteLength!==size*2)throw Error('Update the local Atlas builder to enable 3D drawing.');
  return {rgba:new Uint8ClampedArray(buf,0,size),uv:new Uint16Array(buf,size),
    frame:r.headers.get('X-Frame'),scale:Number(r.headers.get('X-Scale'))}
}
async function render(){
  queued=0;
  if(working||!job||!dialog.open)return;
  working=true;
  const mode=job,rev=ticket,model=draft,grip=adjust,camera=holding;
  job=null;
  const first=model.members[0],width=view.clientWidth,height=view.clientHeight;
  const scrub=mode==='scrub',moving=mode==='moving',orbiting=mode==='camera';
  try{
    if(!width||!height||scrub&&!grip||orbiting&&!camera)return;
    const steps=currentSteps(scrub),geometry=JSON.stringify(steps);
    const pattern={...model,name:model.name||'Untitled',steps:steps.length?steps:[outline('Line',[0,0,site.w,0])]};
    const body={map:site.M.n,season,changes:orbit.choices(),pattern,outlineUV:true,lights:true,
      keyLight:lights[0],fillLight:lights[1],tileX:first.x,tileY:first.y,layer:first.layer,
      x:site.x*16+site.w/2,y:site.y*16+site.h/2};
    const current=()=>dialog.open&&draft===model;
    const key=JSON.stringify([geometry,lights]);
    if(orbiting||scrub||mode==='warm'){
      const scale=orbiting?Math.min(1,580/Math.max(width,height)):1;
      const w=orbiting?Math.round(width*scale):322,h=orbiting?Math.round(height*scale):212;
      const image=await imageFor({...body,solo:true,profile:true,yaw:orbiting?camera.yaw:82,
        pitch:orbiting?camera.pitch:10,width:w,height:h,anchorX:w/2,anchorY:h/2,zoom:Math.min(w,h)/26});
      if(!current())return;
      const frame=new ImageData(image.rgba,w,h);
      if(orbiting){
        if(camera===holding)showSide(frame,false);
        return
      }
      if(mode==='warm'){
        if(rev===ticket){cachedSide=frame;sideKey=key}
        return
      }
      if(adjust!==grip)return;
      showSide(frame,true);
      if(!grip.moved)return
    }
    // Zoom the composited frame instantly and fetch an exact replacement
    // at a density that keeps the renderer within its 128x lens limit.
    const at={...pose},zoom=at.zoom*Math.min(width/(site.w+8),height/(site.h+8));
    const scale=Math.min(devicePixelRatio,(moving||scrub?460:1200)/Math.max(width,height),128/zoom);
    const w=Math.max(1,Math.round(width*scale)),h=Math.max(1,Math.round(height*scale));
    const image=await imageFor({...body,width:w,height:h,anchorX:w/2+at.x*scale,anchorY:h/2+at.y*scale,
      pitch:30,yaw:0,zoom:Math.min(128,zoom*scale)});
    if(!current()||scrub&&adjust!==grip||rev!==ticket&&!(moving&&lightDrag))return;
    depthFrame={...image,rev,w,h,width,preview:scrub||moving,pose:at,geometry,scale:image.scale/scale};
    colorDepth();
    view.dataset.frame=image.frame;
    $('loadState').textContent='';
    if(!moving&&!scrub&&at.zoom===pose.zoom&&at.x===pose.x&&at.y===pose.y){
      view.dataset.ready=String(rev);
      if(!job&&sideKey!==key&&!holding&&!adjust)job='warm'
    }
  }catch(e){
    if(dialog.open&&model===draft&&ticket===rev&&mode!=='warm')$('loadState').textContent=e.message
  }finally{
    working=false;
    if(job&&dialog.open)queued=setTimeout(render,0)
  }
}
