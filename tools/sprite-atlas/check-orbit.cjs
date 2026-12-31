// Run against the local reviewer before opening it for interactive use.
// No browser state, atlas images or game files are written by this test.
const assert=require('node:assert/strict');
const origin='http://127.0.0.1:'+(process.argv[2]||47831);
async function post(path,data){
  const res=await fetch(origin+path,{method:'POST',headers:{Origin:origin,'Content-Type':'application/json'},body:JSON.stringify(data)});
  assert.equal(res.status,200,path);
  return res;
}
async function view(yaw,changes={},rebuild=false){
  const res=await post('/render',{map:'Farm',season:2,changes,width:480,height:320,
    x:776,y:88,z:0,anchorX:240,anchorY:160,pitch:30,yaw,zoom:3,plain:true,rebuild});
  const rgba=Buffer.from(await res.arrayBuffer());
  assert.equal(rgba.length,480*320*4);
  return {rgba,build:+res.headers.get('X-Build'),frame:+res.headers.get('X-Frame')};
}
(async()=>{
  const flat=await view(0);
  const hit=await (await post('/pick',{frame:flat.frame,x:240,y:160})).json();
  assert.equal(Math.floor(hit.x/16),48);
  assert.equal(Math.floor(hit.y/16),5);
  const original=await view(42);
  assert.equal(original.build,flat.build);
  assert(!original.rgba.equals(flat.rgba));
  const trial={'outdoorsTileSheet#542':'outdoorsTileSheet#517'};
  const edited=await view(42,trial);
  assert(edited.build>original.build);
  assert(!edited.rgba.equals(original.rgba));
  const repeated=await view(42,trial,true);
  assert(repeated.build>edited.build && repeated.rgba.equals(edited.rgba));
  const restored=await view(42);
  assert(restored.build>repeated.build && restored.rgba.equals(original.rgba));
  console.log('PASS visible pick, camera reuse, untextured model change, explicit rebuild and exact restoration');
})().catch(e=>{console.error(e);process.exitCode=1});
