'use strict'
const fs=require('fs'),zlib=require('zlib'),assert=require('assert')
const raw=fs.readFileSync('../../src/Content/TerrainModels.bin.gz')
const buf=zlib.gunzipSync(raw)
let cursor=0,models={}
function int(){let n=buf.readInt32LE(cursor);cursor+=4;return n}
function str(){let n=buf[cursor++];assert(n<128);cursor+=n;return buf.toString('utf8',cursor-n,cursor)}
function pack(key,v,i){
 assert(!models[key]&&v.length%12===0&&i.length%3===0);
 const n=v.length/12;
 const b=Buffer.alloc(4+v.length+i.length*4);
 b.writeInt32LE(n);v.copy(b,4)
 for(let j=0;j<v.length;j+=4)assert(Number.isFinite(v.readFloatLE(j)))
 i.forEach((id,j)=>{assert(id>=0&&id<n);b.writeInt32LE(id,4+v.length+j*4)})
 models[key]=zlib.gzipSync(b).toString('base64')
}
assert(int()===6)
const rise=int(),count=int();assert(count>=225)
const vertices=[],triangles=[]
function buffer(pool,size){
 const id=int()
 if(id===pool.length){pool.push(buf.subarray(cursor,cursor+size));cursor+=size}
 assert(pool[id]?.length===size)
 return pool[id]
}
for(let k=0;k<count;k++){
 const key=str()+'#'+int(),n=int(),v=buffer(vertices,n*12),faces=buffer(triangles,256*6*2)
 const i=Array.from({length:256*6},(_,j)=>faces.readUInt16LE(j*2))
 for(let j=0;j<i.length;j+=6)assert(i[j]===i[j+3]&&i[j+2]===i[j+4])
 pack(key,v,i)
}
const aliases=int()
for(let k=0;k<aliases;k++){
 const key=str()+'#'+int(),section=models['courseSection#'+int()]
 assert(section&&!models[key])
 models[key]=section
}
// Companion quads have no UV address. Keep the 256-cell editor grid
// separate. The hosted model viewer renders both through WorldAssembly.
const sides=int()
for(let k=0;k<sides;k++){
 const key=str()+'#'+int(),n=buf.readUInt16LE(cursor);cursor+=2
 if(/^cliffFoot#[1-9]\d*$/.test(key))assert.equal(n,1)
 else if(/^cliffEnd#-?\d+$/.test(key))assert.equal(n,key==='cliffEnd#0'?3:1)
 else assert(models[key]&&n)
 for(let q=0;q<n;q++){
  for(let j=0;j<12;j++,cursor+=4)assert(Number.isFinite(buf.readFloatLE(cursor)))
  assert(buf[cursor++]<=1)
 }
}
assert.equal(cursor,buf.length)
assert(models['terrain#0'])
// Flat ground template in SpriteTile.cs (the stencil asset is terrain#0).
pack('plane',Buffer.from(new Float32Array([0,0,0,16,0,0,16,16,0,0,16,0]).buffer),[0,1,2,0,2,3])
let d=JSON.parse(zlib.gunzipSync(Buffer.from(fs.readFileSync('packed.txt','utf8'),'base64')))
let m=d.records.find(a=>a.n==='Farm'),struct=new Set,missing=new Set
for(let [l,a] of m.layers.entries()){
 if(!/^(Back|Front|AlwaysFront|Buildings)/.test(m.names[l]))continue
 for(let index of a){
  if(!index)continue
  let f=d.frames[index],id=f.f+'#'+f.i
  if(f.kind!=='Floor'){struct.add(id);if(!models[id])missing.add(id)}
 }
}
console.log({rise,count,farm:struct.size,missing,models: Object.keys(models).length,wall:!!models['outdoorsTileSheet#492']})
assert.equal(missing.size,0)
fs.writeFileSync('terrain-shapes.txt',JSON.stringify(models))
