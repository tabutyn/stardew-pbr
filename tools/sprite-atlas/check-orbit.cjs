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
  const req={map:'Farm',season:0,changes:{},width:480,height:320,zoom:6,pitch:30,
    x:56,y:88,anchorX:240,anchorY:160,yaw:0,terrainOnly:true};
  const {layers}=await (await post('/terrain',req)).json();
  const crest=Buffer.from(layers.cuts[6*80+1],'base64');
  for(const [name,count] of [['Front',141],['Back',115]])
    assert.equal(crest.filter(x=>x===layers.names.indexOf(name)+1).length,count,"Farm (1,6) "+name);
  const mask=Buffer.from(layers.cuts[22*80+2],'base64');
  for(const [name,count] of [['Buildings',81],['Front',168],['Back',7]]){
    const id=layers.names.indexOf(name)+1;
    assert.equal(mask.filter(x=>x===id).length,count,name);
  }
  assert.equal(layers.names[Buffer.from(layers.tiles,'base64')[5*80+2]-1],'Buildings');
  const front=await post('/render',req);
  const pivot=JSON.parse(front.headers.get('X-Center'));
  assert(pivot.every(Number.isFinite));
  assert(Math.abs(pivot[0]-56)<.001 && Math.abs(pivot[1]-88)<.001);
  await front.arrayBuffer();
  // Use the real renderer for editing. An unsaved preview must never
  // overwrite the frame the map is still using for clicks.
  const draft={version:1,tiles:{},edges:[],corners:[]};
  for(const solo of [true,false]){
    const r=await post('/render',{...req,x:24,y:104,draft,tileX:1,tileY:6,layer:'Front',solo});
    assert.equal(r.headers.get('X-Model'),'outdoorsTileSheet#438');
    const picks=new Uint16Array(await r.arrayBuffer(),4*req.width*req.height);
    const cells=new Set();
    for(const hit of picks)if(hit)cells.add((hit&511)-1);
    assert.equal(cells.size,141);
    for(const k of cells)assert.equal(layers.names[crest[k]-1],'Front');
  }
  console.log('PASS #438 Front picks and Back coverage at Farm (1,6) in both editor views');
  async function brush(options){
    const r=await post('/render',{...req,draft,tileX:3,tileY:5,layer:'Buildings',...options});
    assert.equal(r.headers.get('X-Model'),'outdoorsTileSheet#296');
    const bytes=await r.arrayBuffer(),n=req.width*req.height;
    assert.equal(bytes.byteLength,6*n);
    const picks=new Uint16Array(bytes,4*n),rgba=new Uint32Array(bytes,0,n);
    const cells=new Set(),paint=new Set();
    for(let i=0;i<n;i++)if(picks[i]){
      const cell=(picks[i]&511)-1;
      assert(cell>=0&&cell<256);
      cells.add(cell);
      paint.add(rgba[i]);
    }
    assert(paint.size>3);
    return {cells,rgba,picks};
  }
  const solo=await brush({solo:true}),placed=await brush({});
  const thumb=await post('/render',{...req,tileX:3,tileY:5,layer:'Buildings',solo:true,thumbnail:true});
  assert.equal(thumb.headers.get('X-Model'),'outdoorsTileSheet#296');
  assert.equal(thumb.headers.get('X-Build-Ms'),null,'thumbnail rebuilt the map');
  assert.deepEqual(new Uint32Array(await thumb.arrayBuffer()),solo.rgba);
  assert.equal(solo.cells.size,256);
  assert.equal(placed.cells.size,256);
  assert.deepEqual(placed.picks,solo.picks);
  assert.notDeepEqual(placed.rgba,solo.rgba);
  const tilt={yaw:-28,pitch:35,zoom:8};
  const base=await brush(tilt);
  const heights=Array(225).fill(0);heights[112]=1.5;
  draft.tiles['outdoorsTileSheet#296']={labels:'0'.repeat(256),levels:[0,.5,1,.35,.8],relief:Array(225).fill(0),heights};
  const paint=await brush(tilt);
  assert.notDeepEqual(paint.picks,base.picks);
  delete draft.tiles['outdoorsTileSheet#296'];
  assert.deepEqual((await brush(tilt)).picks,base.picks);
  const oldPick=await (await post('/pick',{frame:+front.headers.get('X-Frame'),x:240,y:160})).json();
  assert.equal(Math.floor(oldPick.x/16),3);
  assert.equal(Math.floor(oldPick.y/16),5);
  console.log('PASS #296 textured picks, placement, draft, undo and separate map camera');
  // Test a level instanced ground sprite and a second occurrence of
  // the same tile under structural terrain. Nothing gets saved.
  const grass={id:'check-grass',map:'Farm',name:'Grass',floor:true,repeat:true,
    members:[{x:3,y:4,layer:'Back',sheet:'spring_outdoorstilesheet',columns:25,tile:175}],
    steps:[{shape:'Polygon',action:'Grass 2',points:[1,1,12,1,12,13,1,13],width:1,amount:1,bevel:0,angle:0}]};
  for(const [tileX,tileY,level] of [[3,4,true],[48,2,false]]){
    const result=await post('/render',{...req,pattern:grass,layer:'Back',tileX,tileY,solo:true});
    assert.equal(result.headers.get('X-Pattern'),level?grass.id:null);
    if(level){
      assert(+result.headers.get('X-Triangles')<100,'grass and flat runs share textured faces');
      const frame=+result.headers.get('X-Frame');
      const pick=async x=>await (await post('/pick-face',{frame,x,y:160})).json();
      const center=await pick(240),edge=await pick(271);
      assert(center&&edge&&Math.abs(center.z-edge.z-1)<.01,'the grass face rises above the unedited edge');
      const flatMark={shape:'Pixels',action:'Raise',amount:0,angle:0,bevel:0,width:1,
        points:[Math.floor(center.x)-tileX*16,Math.floor(center.y)-tileY*16]};
      const marked=await post('/render',{...req,layer:'Back',tileX,tileY,solo:true,outlineUV:true,
        pattern:{...grass,steps:[...grass.steps,flatMark]}});
      const data=Buffer.from(await marked.arrayBuffer());
      assert.equal(data.length,req.width*req.height*8);
      const index=4*(req.width*req.height+160*req.width+240);
      assert(Math.abs(data.readUInt16LE(index)/128-flatMark.points[0]-(center.x%1))<.01);
      assert(Math.abs(data.readUInt16LE(index+2)/128-flatMark.points[1]-(center.y%1))<.01);
      const again=await (await post('/pick-face',{frame:+marked.headers.get('X-Frame'),x:240,y:160})).json();
      assert.equal(again.z,center.z,'a flat pixel annotation preserves existing relief');
    }
    await result.arrayBuffer();
  }
  console.log('PASS Farm ground accepts relief and preserves structural terrain');
  const mine=await (await post('/terrain',{...req,map:'Mine'})).json();
  const mineIds=Buffer.from(mine.layers.tiles,'base64');
  assert(mineIds.includes(mine.layers.names.indexOf('Buildings')+1));
  assert(Object.keys(mine.layers.cuts).length>0);
  console.log('PASS three-layer Farm ownership, ground on Buildings, center pivot and mine masks');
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
  assert.equal(selected.top-selected.bottom,16);
  assert.equal(selected.panels,256);
  const occurrences=sites.filter(a=>a.source===518);
  assert.equal(occurrences.length,202);
  assert(occurrences.every(a=>a.panels>0 && a.top>a.bottom));
  const pick=await (await post('/pick',{frame:+wall.headers.get('X-Frame'),x:280,y:240})).json();
  assert.match(pick.detail,/AlwaysFront #518/);
  assert.match(pick.detail,/Published Sprite.*floor/);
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
  // A role supplied with a render request exercises the shared builder
  // without writing anything to the user's library.
  const fresh=await post('/render',{...rail,tileX:3,tileY:43,changes:{'outdoorsTileSheet#526':'Crest'}});
  await fresh.arrayBuffer();
  const extra=await (await post('/placements',+fresh.headers.get('X-Build'))).json();
  const promoted=extra.find(a=>a.p===43*70+3&&a.layer==='AlwaysFront');
  assert.equal(promoted.body,526);
  assert.equal(promoted.top-promoted.bottom,16);
  assert.equal(promoted.panels,256);
  assert(Buffer.from(await (await post('/render',rail)).arrayBuffer()).equals(pixels));
  console.log('PASS Other layer promoted to its own Crest body and restored');
  const peak={...rail,map:'Mountain',x:102*16+8,y:6*16+8,yaw:0,pitch:30,zoom:3,
    tileX:102,tileY:6,layer:'Buildings'};
  const ridge=await post('/render',peak);
  await ridge.arrayBuffer();
  const mountain=await (await post('/pick',{frame:+ridge.headers.get('X-Frame'),x:280,y:240})).json();
  assert(mountain && Number.isFinite(mountain.z));
  assert.match(mountain.detail,/Published .*floor .*support/);
  // The lower shore sits one course down. The body must retain its own
  // sloping depth after that placement, including in the Atlas picker.
  const lower=await post('/render',{...peak,x:1376.5,y:592.5,tileX:86,tileY:37,
    layer:'Back',terrainOnly:true,rebuild:false,zoom:8});
  await lower.arrayBuffer();
  const bank=await (await post('/pick',{frame:+lower.headers.get('X-Frame'),x:280,y:240})).json();
  assert.match(bank.detail,/Published Shore .*bank offset -54 px/);
  assert(bank.z>-62 && bank.z<-61,'lower bank lost its local slope or applied the offset twice');
  console.log('PASS Mountain support, translated shoreline and visible picks');
  console.log('PASS visible pick, camera reuse, ground role change, explicit rebuild and exact restoration');
})().catch(e=>{console.error(e);process.exitCode=1});
