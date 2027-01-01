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
assert(int()===3)
const rise=int(),count=int();assert(count>=225)
for(let k=0;k<count;k++){
 let key=str()+'#'+int(),n=int(),v=buf.subarray(cursor,cursor+n*12)
 cursor+=n*12
 let i=Array.from({length:key.startsWith("stoneFlank#")?6:256*6},()=>{let j=buf.readUInt16LE(cursor);cursor+=2;return j})
 for(let j=0;j<i.length;j+=6)assert(i[j]===i[j+3]&&i[j+2]===i[j+4])
 pack(key,v,i)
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
