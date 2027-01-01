// Start Wrangler with an empty local R2 directory and the disposable token below.
// Run from tools/sprite-atlas with the absolute game Content directory.
const assert=require('node:assert/strict'),fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const {spawn}=require('node:child_process');
const token='disposable_atlas_local_testing_0001',origin='http://127.0.0.1:48119';
const delay=ms=>new Promise(r=>setTimeout(r,ms));
const root=fs.mkdtempSync(path.join(os.tmpdir(),'atlas-sync-'));
const readers=[];
const auth={Authorization:'Bearer '+token};
const index=async()=>await (await fetch(origin+'/index',{headers:auth})).json();
const key=id=>'room/16/Back/jojaruins_tilesheet#'+id;
async function wait(fn){
 let state;
 for(let i=0;i<90;i++){
   try{state=await fn();if(state)return state}catch(e){if(!e.cause?.code)throw e}
   await delay(160)
 }
 throw Error('Timed out waiting for '+fn)
}
function start(port,seed={}){
 const dir=path.join(root,String(port)),host='http://127.0.0.1:'+port;
 fs.mkdirSync(dir);fs.writeFileSync(path.join(dir,'HOST_TOKEN'),token);
 fs.writeFileSync(path.join(dir,'terrain-roles.json'),JSON.stringify(seed));
 const proc=spawn(process.env.ATLAS_DOTNET||'dotnet',['maps/bin/Release/net8.0/CliffAudit.dll',process.argv[2],'--serve',String(port)],
    {env:{...process.env,PBR_SPRITE_ASSIGNMENTS:path.join(dir,'terrain-roles.json'),ATLAS_SYNC_DIR:dir,ATLAS_WORKER:origin},stdio:'inherit'});
 readers.push(proc);
 async function post(route,body={}){
   const r=await fetch(host+'/'+route,{method:'POST',headers:{Origin:host,'Content-Type':'application/json'},body:JSON.stringify(body)});
   assert.equal(r.status,200,route);return r.json()
 }
 return {post,roles:()=>post('roles'),status:()=>post('sync','status'),wake:()=>post('sync','retry'),
  set:(id,before,after)=>post('role',{sprite:key(id),before,after})}
}
(async()=>{
 assert(process.argv[2],'Supply game Content path');
 assert.equal((await fetch(origin+'/index',{headers:auth})).status,404,'Use empty local Wrangler storage');
 const a=start(48120,{[key(102)]:'Floor',[key(103)]:'Fixture',[key(118)]:'Floor'});
 await wait(async()=> (await a.status()).message==='Cloud synced');
 const first=await index();
 assert.equal(Object.keys(first).length,3);
 const b=start(48121,{[key(102)]:'Wall',[key(103)]:'Trim',[key(120)]:'Surface'});
 await wait(async()=> (await b.status()).message.startsWith('2 conflicts'));
 assert.equal((await b.roles())[key(118)],'Floor');
 await a.wake();await wait(async()=> (await a.roles())[key(120)]==='Surface');
 const next=await index();
 for(const [key,id] of Object.entries(first))assert.equal(next[key],id,'unchanged edits must reuse file revisions');
 console.log('PASS both directions while two files conflict, unchanged revisions retained');
 const stale=(await b.status()).conflict;
 await a.set(102,'Floor','Surface');
 await wait(async()=> (await index())['role/'+key(102)]!==first['role/'+key(102)]);
 await b.post('sync','local/'+stale);
 const fresh=await wait(async()=>{const state=await b.status();return state.conflict!==stale && state.conflict});
 await b.post('sync','local/'+fresh);
 const last=await wait(async()=>{const s=await b.status();return s.message.startsWith('1 conflict') && s.conflict});
 await b.post('sync','cloud/'+last);
 await wait(async()=> (await b.status()).message==='Cloud synced');
 await a.wake();await wait(async()=> (await a.roles())[key(102)]==='Wall');
 assert.deepEqual(await b.roles(),await a.roles());
 assert.equal((await a.roles())[key(103)],'Fixture');
 console.log('PASS changed-again prompt expires, kept local on one item and cloud on the other');
 await Promise.all([a.set(118,'Floor',null),b.set(120,'Surface','Trim')]);
 await wait(async()=>{const refs=await index();return !refs['role/'+key(118)]&&refs['role/'+key(120)]!==next['role/'+key(120)]});
 await Promise.all([a.wake(),b.wake()]);
 await wait(async()=> !(key(118) in await b.roles())&&(await a.roles())[key(120)]==='Trim');
 console.log('PASS concurrent deletion and unrelated update');
 const setLights=(p,map,before,after)=>p.post('save-lights',{map,before,after});
 const left=[{x:80,y:120,size:24}],right=[{x:256,y:136,size:36}];
 assert.deepEqual(await a.post('lights'),{});
 await Promise.all([setLights(a,'farmhouse',[],left),setLights(b,'farmhouse1',[],right)]);
 await wait(async()=>{const refs=await index();return refs['drawing/lights/farmhouse']&&refs['drawing/lights/farmhouse1']});
 await Promise.all([a.wake(),b.wake()]);
 await wait(async()=> (await a.post('lights')).farmhouse1 && (await b.post('lights')).farmhouse);
 assert.deepEqual(await a.post('lights'),{farmhouse:left,farmhouse1:right});
 assert((await setLights(b,'farmhouse',[],right)).conflict);
 await setLights(b,'farmhouse',left,[]);
 await wait(async()=>!(await index())['drawing/lights/farmhouse']);
 await a.wake();await wait(async()=>!(await a.post('lights')).farmhouse);
 assert.deepEqual(await a.post('lights'),{farmhouse1:right});
 console.log('PASS concurrent room layouts, stale light rejection and remote light removal');
 const empty={version:1,tiles:{},edges:[],corners:[]};
 const tile={labels:'0'.repeat(256),levels:[0,.5,1,.35,.8],relief:Array(225).fill(0),heights:Array(225).fill(0)};
 const save=(p,id)=>p.post('save-meshes',{before:empty,book:{...empty,tiles:{['outdoorsTileSheet#'+id]:tile}},version:'old'});
 await save(a,296);await save(a,518);
 assert.equal(Object.keys((await a.post('meshes')).book.tiles).length,2);
 await wait(async()=>Object.keys(await index()).filter(x=>x.startsWith('mesh/')).length===2);
 await b.wake();await wait(async()=>Object.keys((await b.post('meshes')).book.tiles).length===2);
 console.log('PASS stale independent mesh saves and cloud transfer');
})().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>{for(const p of readers)p.kill()});
