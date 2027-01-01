// Read-only replay of camera motion. Compare digests on the same machine and build inputs.
const assert=require('node:assert/strict');
const crypto=require('node:crypto');
const origin='http://127.0.0.1:'+(process.argv[2]||47831);
async function post(path,data){
  const r=await fetch(origin+path,{method:'POST',headers:{Origin:origin,'Content-Type':'application/json'},body:JSON.stringify(data)});
  assert.equal(r.status,200,path);
  return r;
}
(async()=>{
 const changes=await (await post('/roles',{})).json();
 for(const [map,tx,ty,zoom] of [['AbandonedJojaMart',2,2,1.4],['FarmHouse1',21,7,2],['Farm',3,5,4],['Farm',40,32,.36]]){
  for(const width of [560,1100]){
   const times=[],hash=crypto.createHash('sha256'),height=Math.round(width*.72),n=width===560?45:12;
   let build;
   for(let i=-5;i<n;i++){
    const start=performance.now();
    const res=await post('/render',{map,changes,season:2,width,height,x:16*tx+8,y:16*ty+8,anchorX:width/2,
      anchorY:height/2,pitch:33+i*.4,yaw:i*2,zoom:zoom*width/560,tileX:tx,tileY:ty,layer:'Back'});
    const data=Buffer.from(await res.arrayBuffer());
    const duration=performance.now()-start;
    assert.equal(data.length,width*height*4);
    build??=res.headers.get('X-Build');
    assert.equal(res.headers.get('X-Build'),build);
    if(i>=0){times.push(duration);hash.update(data).update(res.headers.get('X-Center'))}
   }
   times.sort((a,b)=>a-b);
   console.log(map,zoom,width,'ms p50',times[n>>1].toFixed(2),'p95',times[Math.floor(n*.95)].toFixed(2),hash.digest('hex').slice(0,16));
  }
 }
})().catch(e=>{console.error(e);process.exitCode=1});
