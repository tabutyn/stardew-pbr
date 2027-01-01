// Compare every installed room to the scanner using the actual hosted 3D view.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const origin='http://127.0.0.1:'+(process.argv[3]||47831);
async function post(path,body){
  const response=await fetch(origin+path,{method:'POST',headers:{Origin:origin,'Content-Type':'application/json'},body:JSON.stringify(body)});
  assert.equal(response.status,200,path+' '+(body.map||''));
  return response;
}
async function fixtures(){
  const {records}=require('./maps/study.json');
  const {book:draft}=await (await post('/meshes',{})).json();
  let groups=0,stamps=0;
  for(const m of records)for(const g of m.roomGroups||[]){
    const id=g.model+'@'+g.x+','+g.y;
    let first;
    for(const k of g.keys){
      const layer=m.names[Math.floor(k/(m.w*m.h))],tileX=k%m.w,tileY=Math.floor(k/m.w)%m.h;
      const choice={map:m.n,season:0,changes:{},width:96,height:96,x:16*tileX+8,y:16*tileY+8,
        anchorX:48,anchorY:48,zoom:3.6,pitch:32,yaw:38,terrainOnly:true,solo:true,tileX,tileY,layer,draft};
      const response=await post('/render',choice);
      assert.equal(response.headers.get('X-Fixture'),id,m.n+' '+layer+' '+tileX+','+tileY);
      assert.ok(Number(response.headers.get('X-Triangles'))>0,id);
      const bytes=await response.arrayBuffer();
      assert.equal(bytes.byteLength,96*96*6,id);
      const pixels=Buffer.from(bytes,0,96*96*4);
      if(!first){
        assert.ok(new Uint32Array(bytes,0,96*96).some(x=>x!==0xff292019),m.n+' empty '+id);
        first=pixels;
      }else assert.ok(first.equals(pixels),m.n+' member changed assembly '+id);
      stamps++;
    }
    groups++;
  }
  assert.ok(groups>0&&stamps>groups);
  console.log('PASS '+stamps+' member selections resolve to '+groups+' connected room models');
}
// These drawings are sent only with the preview request. Never post a
// fixture to a user's drawing library, even when running on the normal port.
async function authoring(){
  const map='AbandonedJojaMart',sheet='jojaruins_tilesheet';
  const base={map,changes:{},width:96,height:96,x:40,y:40,anchorX:48,anchorY:48,
    season:0,zoom:4,pitch:32,yaw:30,layer:'Back',tileX:2,tileY:2};
  async function render(extra){
    const r=await post('/render',{...base,...extra});
    return {room:JSON.parse(r.headers.get('X-Room')),id:r.headers.get('X-Pattern'),
      triangles:+r.headers.get('X-Triangles'),pixels:Buffer.from(await r.arrayBuffer())};
  }
  const native=await render({});
  const {book:draft}=await (await post('/meshes',{})).json();
  for(const role of ['Floor','Surface']){
    const edited=await render({changes:{['room/16/Back/'+sheet+'#102']:role}});
    assert.notEqual(edited.room.Geometry,native.room.Geometry,'demote #102 to '+role);
    // A floor clears the inferred wall across this cell. A Surface
    // changes only the selected stamp. Check actual placed triangle heights.
    for(const layer of ['Back','Buildings']){
      const r=await post('/render',{...base,layer,draft,solo:true,changes:{['room/16/Back/'+sheet+'#102']:role}});
      assert.equal(r.headers.get('X-Role'),layer==='Back'?role:role==='Floor'?'Surface':'Wall');
      if(role==='Floor')assert.equal(r.headers.get('X-Surface-Z'),'0',layer);
      await r.arrayBuffer();
    }
    const both=await render({changes:{['room/16/Back/'+sheet+'#102']:role,['room/16/Buildings/'+sheet+'#17']:role}});
    assert.ok(both.room.Walls<native.room.Walls,'demoting both members must remove the wall');
  }
  const flat=Object.fromEntries([102,103,104,118,119,120,12].map(id=>['room/16/Back/'+sheet+'#'+id,'Floor']));
  const corrected=await render({changes:flat,rebuild:true});
  assert.equal(corrected.room.Walls,0,'no residual wall or generated backing under the damaged display');
  assert.equal(corrected.room.Fixtures,native.room.Fixtures);
  assert.equal(corrected.room.Trim,native.room.Trim);
  const pinned=await render({changes:{...flat,['room/16/Buildings/'+sheet+'#17']:'Wall'}});
  assert.ok(pinned.room.Walls>0,'honor explicit walls over a corrected floor');
  assert.deepEqual((await render({changes:{}})).room,native.room);
  for(const [tile,x,y,layer,original] of [[4,5,1,'Buildings','Fixture'],[85,1,1,'Back','Trim']]){
    for(const role of [original,'Floor','Wall','Trim','Fixture','Surface','Overlay','Empty']){
      const changes=role===original?{}:{['room/16/'+layer+'/'+sheet+'#'+tile]:role};
      const params={...base,changes,layer,tileX:x,tileY:y};
      const r=await post('/render',{...params,draft,solo:true});
      assert.equal(r.headers.get('X-Role'),role,'relabel '+original+' to '+role);
      if(role==='Floor')assert.equal(r.headers.get('X-Surface-Z'),'0');
      if(['Trim','Wall','Fixture'].includes(role))assert(+r.headers.get('X-Triangles')>0);
      await r.arrayBuffer();
    }
  }
  console.log('PASS trim and fixture sources can change to every room role');
  const member=(x,y,layer,tile)=>({x,y,layer,sheet,columns:16,tile});
  const front={shape:'Polygon',action:'Front',width:1,points:[1,1,15,1,15,14,1,14],amount:0,angle:90,bevel:0};
  const pattern={id:'check-group',name:'Test',map,floor:false,repeat:true,
    members:[member(2,2,'Back',102),member(2,2,'Buildings',17)],steps:[front]};
  const group=await render({pattern,solo:true});
  assert.equal(group.id,pattern.id);
  assert.ok(group.triangles>0 && group.room.Geometry!==native.room.Geometry);
  assert.ok((await render({pattern,layer:'Buildings',solo:true})).pixels.equals(group.pixels));
  assert.equal((await render({pattern,tileY:7})).id,null,'skip an incomplete repetition');
  const floor={...pattern,id:'check-floor',floor:true,members:[member(6,10,'Back',106)],
    steps:[{...front,shape:'Line',action:'Inset',points:[3.5,.5,3.5,15.5],amount:.5}]};
  const groove=await render({pattern:floor,tileX:6,tileY:10,solo:true});
  assert.equal(groove.id,floor.id);
  const tile={tileX:6,tileY:10,x:104,y:168,zoom:4,pitch:30,yaw:0,outlineUV:true};
  const flatStamp={...floor,steps:[{...front,action:'Raise',amount:0}]};
  const panel=await render({...tile,pattern:flatStamp});
  assert.equal(panel.triangles,2,'a flat textured tile is one quad');
  assert.ok(groove.triangles>2 && groove.triangles<512,'preserve groove sides and combine adjacent planes');
  const pixelCount=base.width*base.height;
  const source=(b,x,y)=>b.readUInt16LE(4*(pixelCount+y*base.width+x))/128;
  assert.equal(panel.pixels.length,pixelCount*8);
  assert(Math.abs(source(panel.pixels,48,48)-8.125)<.01);
  assert.equal(source(panel.pixels,8,48),65535/128,'a repeated neighbor is outside this selection');
  const legacy={...flatStamp,floor:false,repeat:false};
  assert.equal((await render({...tile,tileX:7,pattern:legacy})).id,legacy.id,'objects always repeat at complete matches');
  const upright={...floor,steps:[{...front,points:[4,4,12,4,12,12,4,12]}]};
  const dark=await render({...tile,pattern:upright});
  const lit=await render({...tile,pattern:upright,lights:true});
  assert(dark.pixels.subarray(pixelCount*4).equals(lit.pixels.subarray(pixelCount*4)),'lights preserve depth picks');
  assert(!dark.pixels.subarray(0,pixelCount*4).equals(lit.pixels.subarray(0,pixelCount*4)));
  const clear=await render({...tile,pattern:flatStamp,lights:true});
  for(const x of [22,74]){
    const i=4*(48*base.width+x);
    assert(lit.pixels[i]<clear.pixels[i],'both lamps cast shadows on the floor outside the face');
  }
  // Moving either handle changes shadow direction without changing picks.
  for(const field of ['keyLight','fillLight']){
    const moved=await render({...tile,pattern:upright,lights:true,[field]:{x:0,y:-.82}});
    assert(!moved.pixels.equals(lit.pixels),field+' moves independently');
    assert(moved.pixels.subarray(pixelCount*4).equals(lit.pixels.subarray(pixelCount*4)));
    assert.deepEqual(moved.room,lit.room);
  }
  const angled={...tile,solo:true,profile:true,lights:true,pitch:10,yaw:82,pattern:upright};
  const raised={...floor,steps:[{...upright.steps[0],action:'Top',amount:3,bevel:1}]};
  const side=await render(angled);
  const changed=await render({...angled,pattern:raised});
  assert(!side.pixels.equals(changed.pixels),'temporary side view reflects a face edit');
  assert.deepEqual(changed,await render({...angled,pattern:raised,rebuild:true}),'cached shape and full build agree');
  assert.deepEqual(lit,await render({...tile,pattern:upright,lights:true}),'restoring the original face restores all occurrences and joins');
  assert.deepEqual(await render({rebuild:true}),native,'discarded drawings leave the original room intact');
  console.log('PASS AbandonedJojaMart wall correction, stacked members, repeat matching and floor relief');
}
async function check(){
  const [header,...rows]=fs.readFileSync(process.argv[2],'utf8').trim().split(/\r?\n/);
  const keys=header.split('\t');
  assert(keys.includes('Geometry')&&rows.length,'Supply a WorldAudit --interiors report');
  for(const line of rows){
    const values=line.split('\t'),row=Object.fromEntries(keys.map((k,i)=>[k,values[i]]));
    const response=await fetch(origin+'/render',{method:'POST',headers:{Origin:origin,'Content-Type':'application/json'},
      body:JSON.stringify({map:row.Map,season:0,changes:{},width:320,height:240,x:96,y:96,
        anchorX:160,anchorY:120,zoom:1,pitch:26,yaw:31})});
    assert.equal(response.status,200,row.Map);
    assert.equal((await response.arrayBuffer()).byteLength,320*240*4,row.Map);
    const room=JSON.parse(response.headers.get('X-Room'));
    assert(room,row.Map+' is missing the room receipt');
    for(const k of ['Walls','Trim','Fixtures','Triangles','Patches','Geometry'])
      assert.equal(String(room[k]),row[k],row.Map+' '+k);
  }
  // Exercise the game assignment parser and force a fresh published room.
  // Request-local choices leave the user's saved role edits untouched.
  async function house(changes){
    const r=await fetch(origin+'/render',{method:'POST',headers:{Origin:origin,'Content-Type':'application/json'},
      body:JSON.stringify({map:'FarmHouse1',season:0,changes,width:32,height:32,x:304,y:96,
        anchorX:16,anchorY:16,zoom:1,pitch:30,yaw:31})});
    assert.equal(r.status,200);
    await r.arrayBuffer();
    return JSON.parse(r.headers.get('X-Room'))
  }
  const native=await house({});
  const edited=await house({'room/32/Buildings/towninterior#1':'Wall'});
  assert.ok(edited.Walls>native.Walls&&edited.Geometry!==native.Geometry,'a Surface edit must change the published room');
  assert.deepEqual(await house({}),native,'clearing a wall correction must restore the same geometry');
  console.log('PASS room role edit and restore');
  console.log('PASS '+rows.length+' Atlas rooms and fragments match WorldAudit');
  await authoring();
  if(process.argv.includes('--fixtures'))await fixtures();
}
check().catch(e=>{console.error(e);process.exitCode=1});
