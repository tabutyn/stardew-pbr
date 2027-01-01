// Only saved edits cross the network. Both builders run on their own devices.
const reject=(status=403)=>new Response(null,{status});
const equal=(v,secret)=>typeof secret==='string'&&secret.length>=32&&typeof v==='string'&&
  /^[A-Za-z0-9_-]{32,128}$/.test(v)&&v.length===secret.length&&crypto.subtle.timingSafeEqual(new TextEncoder().encode(v),new TextEncoder().encode(secret));
// Keep R2's content tag strong on the wire, including over Brotli.
const headers={'Cache-Control':'no-store, no-transform','X-Frame-Options':'DENY','X-Content-Type-Options':'nosniff',
  'Referrer-Policy':'no-referrer','Cross-Origin-Resource-Policy':'same-origin'};


// Each changed item gets its own immutable revision. One conditional write
// publishes the changed references together, including shared joins. Staging
// in batches keeps the number of R2 operations per request bounded.
const index='v2/index.json';
const id=v=>typeof v==='string'&&/^[0-9a-f-]{36}$/.test(v);
const json=(value,extra={})=>new Response(JSON.stringify(value),{headers:{...headers,'Content-Type':'application/json',...extra}});
const file=revision=>'v2/files/'+revision+'.json';
const batch=revision=>'v2/batches/'+revision+'.json';
const entries=value=>value && typeof value==='object' && !Array.isArray(value)?Object.entries(value):[];
async function sync(request,bucket,path){
  const method=request.method;
  if(method==='GET'){
    // Freeze v1. The first upgraded client imports exactly this revision.
    if(path!=='/index'&&path!=='/state')return reject(404);
    const item=await bucket.get(path==='/index'?index:'v1/current.json');
    if(!item)return reject(404);
    if(request.headers.get('If-None-Match')===item.httpEtag)return new Response(null,{status:304,headers});
    return new Response(item.body,{headers:{...headers,ETag:item.httpEtag,'Content-Type':'application/json'}});
  }
  if(path==='/state')return reject(426);
  if(method!=='POST'||!request.headers.has('Content-Length')||Number(request.headers.get('Content-Length'))>18*1024*1024)return reject(413);
  let data;
  try{data=await request.json()}catch{return reject(400)}
  if(path==='/read'){
    if(!Array.isArray(data)||data.length>28||!data.every(id))return reject(400);
    const files=await Promise.all(data.map(async ref=>(await bucket.get(file(ref)))?.json()));
    return files.some(f=>!f)?reject(404):json(files);
  }
  const match=request.headers.get('If-Match')?.replace(/^W\//,'')??null;
  if(!match && request.headers.get('If-None-Match')!=='*')return reject(428);
  const current=await bucket.get(index);
  if((current?.httpEtag??null)!==match)return reject(412);
  const refs=current?await current.json():{};
  if(path==='/stage'){
    const changes=entries(data);
    if(!changes.length||changes.length>28)return reject(400);
    for(const [name,value] of changes){
      if(!/^(role|mesh|edge|corner|drawing|floor)\/.+/.test(name)||name.length>65536)return reject(400);
      if(value!==null){
        if(typeof value!=='string')return reject(400);
        try{if(JSON.parse(value)==null)return reject(400)}catch{return reject(400)}
      }
    }
    const patch={};
    await Promise.all(changes.map(async ([name,value])=>{
      if(value===null){patch[name]=null;return}
      const ref=crypto.randomUUID();
      await bucket.put(file(ref),JSON.stringify({name,value,previous:refs[name]??null}));
      patch[name]=ref;
    }));
    const receipt=crypto.randomUUID();
    await bucket.put(batch(receipt),JSON.stringify({match,patch}));
    return json(receipt);
  }
  if(path!=='/commit'||!Array.isArray(data)||data.length>40||!data.every(id))return reject(400);
  // Receipts only point at files successfully written by this Worker.
  const edits=await Promise.all(data.map(async key=>(await bucket.get(batch(key)))?.json()));
  const seen=new Set();
  for(const edit of edits){
    if(!edit||edit.match!==match)return reject(412);
    for(const [name,ref] of entries(edit.patch)){
      if(seen.has(name))return reject(400);
      seen.add(name);
      if(ref===null)delete refs[name];else refs[name]=ref;
    }
  }
  const saved=await bucket.put(index,JSON.stringify(refs),{onlyIf:match?{etagMatches:current.etag}:{etagDoesNotMatch:'*'}});
  return saved?json(refs,{ETag:saved.httpEtag}):reject(412);
}
export default {
  async fetch(request,env){
    const url=new URL(request.url);
    if(url.search||url.protocol!=='https:'&&url.hostname!=='127.0.0.1')return reject();
    const auth=request.headers.get('Authorization')?.match(/^Bearer ([A-Za-z0-9_-]+)$/)?.[1];
    if(![env.HOST_TOKEN,env.PAD_TOKEN,env.WINDOWS_TOKEN,env.LINUX_TOKEN].some(key=>equal(auth,key)))return reject();
    return sync(request,env.HISTORY,url.pathname);
  }
};
