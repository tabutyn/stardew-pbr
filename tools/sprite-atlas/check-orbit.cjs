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
  const trial={'outdoorsTileSheet#542':'Ground'};
  const edited=await view(42,trial);
  assert(edited.build>original.build);
  assert(!edited.rgba.equals(original.rgba));
  const repeated=await view(42,trial,true);
  assert(repeated.build>edited.build && repeated.rgba.equals(edited.rgba));
  const restored=await view(42);
  assert(restored.build>repeated.build && restored.rgba.equals(original.rgba));
  const rail={map:'Railroad',season:1,changes:{},width:560,height:480,x:24,y:680,
    anchorX:280,anchorY:240,pitch:24,yaw:24,zoom:7.53,plain:false,rebuild:true,
    tileX:1,tileY:42,layer:'AlwaysFront'};
  const wall=await post('/render',rail);
  const pixels=Buffer.from(await wall.arrayBuffer());
  const sites=await (await post('/placements',+wall.headers.get('X-Build'))).json();
  const selected=sites.find(a=>a.p===42*70+1&&a.layer==='AlwaysFront');
  assert.equal(selected.source,518);
  assert.equal(selected.body,518);
  assert.equal(selected.top-selected.bottom,15.5);
  assert.equal(selected.panels,256);
  const occurrences=sites.filter(a=>a.source===518);
  assert.equal(occurrences.length,202);
  assert(occurrences.every(a=>a.panels>0 && a.top>a.bottom));
  const pick=await (await post('/pick',{frame:+wall.headers.get('X-Frame'),x:280,y:240})).json();
  assert.equal(pick.layer,selected.layer);
  assert.equal(Math.floor(pick.x/16),1);
  assert.equal(Math.floor(pick.y/16),42);
  assert(pick.z>selected.bottom&&pick.z<selected.top);
  const hidden=await post('/render',{...rail,layer:'Buildings',rebuild:false});
  assert(!Buffer.from(await hidden.arrayBuffer()).equals(pixels));
  const ground=await post('/render',{...rail,changes:{'outdoorsTileSheet#518':'Ground'}});
  await ground.arrayBuffer();
  const cleared=await (await post('/placements',+ground.headers.get('X-Build'))).json();
  assert(cleared.length>0 && !cleared.some(a=>a.source===518));
  const reset=await post('/render',rail);
  assert(Buffer.from(await reset.arrayBuffer()).equals(pixels));
  console.log('PASS Railroad #518 published body, all placements, oblique pick, hidden duplicate, role and restoration');
  console.log('PASS visible pick, camera reuse, ground role change, explicit rebuild and exact restoration');
})().catch(e=>{console.error(e);process.exitCode=1});
