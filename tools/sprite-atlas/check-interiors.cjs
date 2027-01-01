// Compare every installed room to the scanner using the actual hosted 3D view.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const origin='http://127.0.0.1:'+(process.argv[3]||47831);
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
}
check().catch(e=>{console.error(e);process.exitCode=1});
