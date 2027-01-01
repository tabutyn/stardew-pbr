// Exercise touch arbitration without a browser, a server or a library.
const assert=require('node:assert/strict');
const vm=require('node:vm');
const fs=require('node:fs');
const path=require('node:path');
let now=0;
const {gestures}=vm.runInNewContext(fs.readFileSync(path.join(__dirname,'touch.js'),'utf8')+'\n({gestures})',
    {tablet:false,performance:{now:()=>now}});

const listeners={},events=[];
const panel={
    getBoundingClientRect:()=>({left:20,top:30}),
    setPointerCapture(){},
    addEventListener:(key,fn)=>{listeners[key]=fn},
    onpointerdown:e=>events.push(['stroke',e.offsetX]),
    onpointerup:()=>events.push(['lift'])
};
gestures(panel,{
    zoom:(scale,x,y,dx,dy)=>events.push(['zoom',scale,x,y,dx,dy]),
    undo:()=>events.push(['undo']),
    cancel:()=>events.push(['cancel'])
});
function send(type,id,x,kind='touch'){
    let stopped=false;
    const e={type,pointerId:id,pointerType:kind,clientX:x+20,clientY:35,offsetX:x,offsetY:5,
        preventDefault(){},stopImmediatePropagation(){stopped=true}};
    listeners[type](e);
    if(!stopped)panel['on'+type]?.(e)
}
function expect(...expected){assert.deepEqual(events.splice(0),expected)}
function pair(){
    send('pointerdown',1,10);send('pointerdown',2,50)
}
function lift(){
    send('pointerup',1,10);send('pointerup',2,50)
}
pair();lift();expect(['undo']);
pair();now+=500;lift();expect();
pair();send('pointermove',2,90);send('pointerup',2,90);send('pointerup',1,10);
expect(['zoom',2,30,5,20,0]);
pair();send('pointercancel',1,10);send('pointerup',2,50);expect();
send('pointerdown',1,10);send('pointermove',1,20);send('pointerdown',2,50);lift();
expect(['stroke',10],['cancel']);
send('pointerdown',1,10);send('pointerup',1,10);
expect(['stroke',10],['lift']);
send('pointerdown',1,15,'pen');expect(['stroke',15]);
send('pointerup',1,15,'pen');expect(['lift']);
console.log('PASS two-finger undo, long press, pinch, cancelled stroke and Pencil input');
