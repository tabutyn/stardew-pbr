// Wheel notches and high-frequency trackpad deltas should scale by distance.
function wheelScale(e){
 const unit=e.deltaMode===1?32:e.deltaMode===2?100:1;
 const pixels=Math.max(-120,Math.min(120,e.deltaY*unit));
 return Math.exp(-pixels*Math.log(1.08)/100)
}
// Fit centers once. Keep enough of the map in reach to drag it back.
function panLimit(offset,size,span){
 const visible=Math.min(span,size)/4;
 return Math.max(visible-span,Math.min(size-visible,offset))
}
// The canvas owns its touches. A finger is a pending stroke until it moves
// or lifts. This prevents the first contact of a pinch from painting a dot.
function gestures(el,{zoom,cancel,end,undo}){
 const fingers=new Map;
 let single,pair,started,moved=false,multi=false;
 const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y);
 function metrics(){
   const [a,b]=fingers.values();
   return {x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:Math.max(1,distance(a,b))}
 }
 const consume=e=>{e.preventDefault();e.stopImmediatePropagation()};
 function handle(e){
   if(e.pointerType!=='touch')return;
   const id=e.pointerId,box=el.getBoundingClientRect(),p={x:e.clientX-box.left,y:e.clientY-box.top};
   if(e.type==='pointerdown'){
     consume(e);
     el.setPointerCapture(id);
     fingers.set(id,{...p,origin:p});
     if(fingers.size===1){
       started=performance.now();moved=multi=false;
       single={pointerId:id,pointerType:'touch',button:0,clientX:e.clientX,clientY:e.clientY,offsetX:p.x,offsetY:p.y,captured:true};
     }else{
       if(!multi&&!single)cancel?.();
       multi=true;single=null;
       if(fingers.size===2)pair=metrics();else moved=true
     }
     return
   }
   const finger=fingers.get(id);
   if(!finger)return;
   Object.assign(finger,p);
   const motion=distance(finger.origin,p);
   if(e.type==='pointermove'){
     if(multi){
       consume(e);
       if(fingers.size!==2||!pair||!moved&&motion<6)return;
       moved=true;
       const next=metrics();
       zoom(next.d/pair.d,pair.x,pair.y,next.x-pair.x,next.y-pair.y);
       pair=next
     }else if(single){
       if(motion<5){consume(e);return}
       moved=true;
       el.onpointerdown?.(single);single=null
     }
     return
   }
   fingers.delete(id);
   if(multi){
     consume(e);
     moved||=motion>7||e.type!=='pointerup';
     if(!fingers.size){
       if(!moved&&performance.now()-started<350)undo?.();
       end?.();pair=null;multi=false
     }
   }else if(single){
     if(e.type==='pointerup')el.onpointerdown?.(single);
     else consume(e);
     single=null
   }
 }
 for(const event of ['pointerdown','pointermove','pointerup','pointercancel','lostpointercapture'])
   el.addEventListener(event,handle,{capture:true,passive:false})
}

// The in-app number pad works with Pencil, touch and a hardware keyboard.
// In particular, a decimal keyboard on iPad can lack a minus key.
if(tablet){
 function keypad(field){
   const box=document.createElement('dialog');
   box.className='numberPad';
   box.innerHTML='<h2></h2><output></output><div></div><small role="status"></small><footer></footer>';
   const title=field.closest('label')?.textContent.trim()||'Value';
   box.setAttribute('aria-label',title);box.querySelector('h2').textContent=title;
   const output=box.querySelector('output'),note=box.querySelector('small');
   let text=field.value,replace=true;
   const min=+field.min,max=+field.max;
   function show(){
     output.textContent=text||field.placeholder||'0';
     output.classList.toggle('replace',replace);
     note.textContent='Range '+min+' to '+max
   }
   function key(k){
     if(k==='Cancel'){box.close();return}
     if(k==='Done'){
       const value=Number(text);
       if((!text&&!field.placeholder)||!Number.isFinite(value)||value<min||value>max){
         note.textContent='Enter a number from '+min+' to '+max;return
       }
       field.value=text?String(value):'';
       for(const type of ['input','change'])field.dispatchEvent(new Event(type,{bubbles:true}));
       box.close();return
     }
     if(k==='±'){
       if(min>=0)return;
       text=text.startsWith('-')?text.slice(1):'-'+text
     }else{
       if(replace)text='';
       if(k==='⌫')text=text.slice(0,-1);
       else if(k==='Clear')text='';
       else if(k==='.'&&!text.includes('.'))text+=(text===''||text==='-'?'0.':'.');
       else if(/^\d$/.test(k)&&text.length<10)text+=k
     }
     replace=false;show()
   }
   for(const k of [...'123456789','±','0','.','Clear','⌫','Cancel','Done']){
     const b=document.createElement('button');
     b.textContent=k;b.onclick=()=>key(k);b.disabled=k==='±'&&min>=0;
     if(k==='Done')b.className='primary';
     box.querySelector(k==='Cancel'||k==='Done'?'footer':'div').append(b)
   }
   box.onkeydown=e=>{
     const k=({Enter:'Done',Backspace:'⌫','-':'±',',':'.'})[e.key]||e.key;
     if(['Done','⌫','±','.'].includes(k)||/^\d$/.test(k)){e.preventDefault();key(k)}
   };
   box.onclose=()=>box.remove();show();document.body.append(box);box.showModal()
 }
 let contact;
 document.addEventListener('pointerdown',e=>{
   if(e.pointerType==='mouse')return;
   const field=e.target.closest('label')?.querySelector('input[type=number]');
   if(!field||field.disabled)return;
   contact={id:e.pointerId,field,x:e.clientX,y:e.clientY};
   e.preventDefault();e.target.setPointerCapture(e.pointerId)
 },true);
 document.addEventListener('pointercancel',e=>{if(contact?.id===e.pointerId)contact=null},true);
 document.addEventListener('pointerup',e=>{
   if(contact?.id!==e.pointerId)return;
   const {field,x,y}=contact;contact=null;
   e.preventDefault();
   if(field.isConnected&&Math.hypot(x-e.clientX,y-e.clientY)<10)keypad(field)
 },true)
}
