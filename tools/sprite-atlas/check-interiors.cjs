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
  if(process.argv.includes('--fixtures'))await fixtures();
}
check().catch(e=>{console.error(e);process.exitCode=1});
