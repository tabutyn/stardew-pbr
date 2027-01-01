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
  // A tree hides these two soil squares in the composite. The opaque
  // Front grass under it has to survive in the terrain-only mesh too.
  const lawn={...req,map:'Farm_Mining',x:74,y:376,zoom:2.35};
  const {layers:meadow}=await (await post('/terrain',lawn)).json();
  for(const x of [2,5]){
    const i=23*80+x;
    assert.equal(meadow.names[Buffer.from(meadow.tiles,'base64')[i]-1],'Front');
    assert(!meadow.cuts[i]);
  }
  const grass=await post('/render',lawn);
  const height=JSON.parse(grass.headers.get('X-Center'))[2];
  assert(height>57 && height<=60,'projected turf should rise above the structural landing');
  await grass.arrayBuffer();
  console.log('PASS native grass above dirt, canopy removal and visible lawn relief');
  const mine=await (await post('/terrain',{...req,map:'Mine'})).json();
  const mineIds=Buffer.from(mine.layers.tiles,'base64');
  assert(mineIds.includes(mine.layers.names.indexOf('Buildings')+1));
  assert(Object.keys(mine.layers.cuts).length>0);
  console.log('PASS three-layer Farm ownership, ground on Buildings, center pivot and mine masks');
  const lake={...req,map:'Farm_Combat',x:766,y:490,zoom:.92,yaw:34,pitch:36,
    width:530,height:350,anchorX:265,anchorY:175,terrainOnly:true};
  const {layers:bank}=await (await post('/terrain',lake)).json();
  const bankCut=Buffer.from(bank.cuts[24*80+44],'base64');
  assert.equal(bankCut.filter(n=>n===bank.names.indexOf('Buildings')+1).length,252);
  assert.equal(bankCut.filter(n=>n===bank.names.indexOf('Back')+1).length,4);
  const pool=await post('/render',lake);
  const frame=+pool.headers.get('X-Frame');
  const water=await (await post('/pick',{frame,x:265,y:175})).json();
  const rim=await (await post('/pick',{frame,x:192,y:112})).json();
  assert(Math.abs(water.z-48)<.001);
  assert.equal(rim.layer,'Buildings');
  assert(rim.z>water.z && rim.z<56);
  const pondPixels=Buffer.from(await pool.arrayBuffer());
  let holes=0;
  for(let i=0;i<pondPixels.length;i+=4)if(pondPixels.readUInt32LE(i)===0xff221c17)holes++;
  assert(holes<=12,'raised pond separated from its bank: '+holes+' background pixels');
  console.log('PASS raised pond, exposed bed and painted bank agree in the rotated view');
  // The same board art occurs over both an identified shore and an
  // open channel. Verify the published ownership and the surface hit.
  for(const [map,cols,x,top,expected] of [
    ['Farm_Ranching',100,25,19,[251,208,214]],
    ['Mountain',135,57,26,[251,208,208,208,214]],
    ['Mountain',135,79,17,[251,236,214]],
    ['Farm_Mining',80,15,22,[215]]
  ]){
    const span={...req,map,x:16*x+8,y:16*top+8*expected.length,z:0,yaw:35,pitch:34,zoom:3};
    const {layers:boards}=await (await post('/terrain',span)).json();
    const timber=boards.names.indexOf('Buildings')+1;
    for(const [row,count] of expected.entries()){
      const stencil=Buffer.from(boards.cuts[(top+row)*cols+x],'base64');
      assert.equal(stencil.filter(cell=>cell===timber).length,count,map+' deck row '+row);
    }
    const deck=await post('/render',span);
    const hit=await (await post('/pick',{frame:+deck.headers.get('X-Frame'),x:240,y:160})).json();
    assert.equal(hit.layer,'Buildings');
    assert(Math.abs(hit.z)<.001);
  }
  console.log('PASS narrow, wide, horizontal and extended timber spans retain their own paint and elevation');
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
  assert.equal(pick.layer,selected.layer);
  assert.equal(Math.floor(pick.x/16),1);
  assert.equal(Math.floor(pick.y/16),42);
  assert(pick.z>selected.bottom&&pick.z<selected.top);
  const unchanged=await post('/render',{...rail,changes:{'outdoorsTileSheet#518':'Wall'}});
  assert(Buffer.from(await unchanged.arrayBuffer()).equals(pixels));
  assert.deepEqual(await (await post('/placements',+unchanged.headers.get('X-Build'))).json(),sites);
  const hidden=await post('/render',{...rail,layer:'Buildings',rebuild:false});
  assert(!Buffer.from(await hidden.arrayBuffer()).equals(pixels));
  const ground=await post('/render',{...rail,changes:{'outdoorsTileSheet#518':'Ground'}});
  await ground.arrayBuffer();
  const cleared=await (await post('/placements',+ground.headers.get('X-Build'))).json();
  assert(cleared.length>0 && !cleared.some(a=>a.source===518));
  const reset=await post('/render',rail);
  assert(Buffer.from(await reset.arrayBuffer()).equals(pixels));
  const checked=await (await post('/terrain',rail)).json();
  const published=checked.layers;
  const source=(x,y)=>published.names[Buffer.from(published.tiles,'base64')[70*y+x]-1];
  assert.equal(source(3,59),'Front');
  assert.equal(source(65,37),'Buildings');
  assert.equal(source(66,38),'AlwaysFront');
  const cut=(x,y,name)=>Buffer.from(published.cuts[70*y+x],'base64')
    .filter(i=>i===published.names.indexOf(name)+1).length;
  assert.equal(cut(1,57,'Front'),168);
  assert.equal(cut(1,57,'Back'),88);
  assert.equal(cut(24,34,'Buildings'),142);
  assert.equal(cut(25,35,'Buildings'),235);
  assert(!sites.some(a=>[24+34*70,25+34*70,24+35*70,25+35*70].includes(a.p)));
  const diagonal=sites.filter(a=>a.source===747);
  assert(diagonal.length>0 && diagonal.every(a=>a.top>a.bottom && a.panels>0));
  assert(!checked.findings.some(a=>['Lost turn','Open return','Buried turf','Prop as wall','Landing edge'].includes(a.issue)));
  assert(!checked.findings.some(a=>a.issue==='Folded ground' && a.y>=30));
  // In an oblique view the rails beneath the arch have their own Back
  // paint. A solid sample of the foreground hides both ties and rails.
  const tunnel=await post('/render',{map:'Railroad',x:49,y:691,z:39,zoom:3.2,yaw:52,pitch:23,
    season:1,changes:{},width:485,height:441,anchorX:242.5,anchorY:220.5,terrainOnly:true});
  const bed=Buffer.from(await tunnel.arrayBuffer()),swatches=new Set();
  for(let y=306;y<320;y++)for(let x=345;x<370;x++)swatches.add(bed.readUInt32LE((y*485+x)*4));
  assert(swatches.size>12,'the bed beneath the arch lost the sleepers and rails');
  // Both the roof and the crate below are painted on tile 1180.
  // Check independent surfaces in the rotated view. A flat composite
  // of the same source pixels passes a head-on color comparison.
  const platform={map:'Railroad',x:674,y:651,z:21,zoom:1.375,yaw:31,pitch:31,
    season:1,changes:{},width:560,height:355,anchorX:280,anchorY:177.5,terrainOnly:true};
  const station=await post('/render',platform),slab=Buffer.from(await station.arrayBuffer());
  const sampleSite=async (x,y)=>(await post('/pick',{frame:+station.headers.get('X-Frame'),x,y})).json();
  const crate=await sampleSite(353,210),boards=await sampleSite(354,226),roof=await sampleSite(326,135);
  assert(Math.abs(boards.z-3)<.01 && crate.z>boards.z+5 && crate.z<20 && roof.z>42,
    'the crate and platform roof must be independent surfaces above the boards');
  const red=(x,y)=>slab[4*(y*platform.width+x)];
  assert(red(353,210)<120 && red(354,226)>125 && red(326,135)>135,
    'the platform must show the dark crate, lit deck and a separate roof');
  console.log('PASS mixed station roof, raised crate and deck visible from the side');
  // Rotating away from the source camera exposes joints hidden at yaw 0.
  // Keep the background test inside the rock and track silhouettes. A
  // two-pixel square or a run of three is a visible break even if all
  // ground samples agree. Retain isolated raster misses in the output.
  for(const [map,x,y,z,zoom,yaw,left,top,right,bottom] of [
    ['Railroad',85,630,null,2,29,80,104,460,275],
    ['Railroad',1040,644,null,2,28,200,100,343,262],
    ['Railroad',1040,654,55,2,-29,300,180,364,250],
    ['Forest',116,1288,60,1.5,32,183,60,286,209],
    ['Forest',116,1288,60,1.5,-32,110,145,230,280],
    ['Mountain',62,125,56,2,26,184,40,288,204]
  ]){
    const image=await post('/render',{map,x,y,z,zoom,yaw,season:1,changes:{},pitch:30,
      width:480,height:320,anchorX:240,anchorY:160,terrainOnly:true});
    const rgba=Buffer.from(await image.arrayBuffer());
    assert.equal(rgba.length,480*320*4);
    const empty=(u,v)=>u<right&&v<bottom&&rgba.readUInt32LE((480*v+u)*4)===0xff221c17;
    let misses=0;
    for(let v=top;v<bottom;v++)for(let u=left;u<right;u++){
      if(!empty(u,v))continue;
      misses++;
      const rightGap=empty(u+1,v),downGap=empty(u,v+1);
      assert(!(rightGap&&empty(u+2,v) || downGap&&empty(u,v+2) ||
        rightGap&&downGap&&empty(u+1,v+1)),map+' open rock joint at '+u+','+v);
    }
    assert(misses<=5,map+' background samples '+misses);
    console.log('PASS',map,'orbit',yaw,'residual background pixels',misses);
  }
  console.log('PASS native boulder cutouts, grass, rear turn, and diagonal crests on both native layers');
  console.log('PASS Railroad #518 published body, all placements, oblique pick, hidden duplicate, role and restoration');
  console.log('PASS visible pick, camera reuse, ground role change, explicit rebuild and exact restoration');
})().catch(e=>{console.error(e);process.exitCode=1});
