// Only saved edits cross the network. Both builders run on their own devices.
const reject=(status=403)=>new Response(null,{status});
const equal=(v,secret)=>typeof secret==='string'&&secret.length>=32&&typeof v==='string'&&
  /^[A-Za-z0-9_-]{32,128}$/.test(v)&&v.length===secret.length&&crypto.subtle.timingSafeEqual(new TextEncoder().encode(v),new TextEncoder().encode(secret));
// Keep R2's content tag strong on the wire, including over Brotli.
const headers={'Cache-Control':'no-store, no-transform','X-Frame-Options':'DENY','X-Content-Type-Options':'nosniff',
  'Referrer-Policy':'no-referrer','Cross-Origin-Resource-Policy':'same-origin'};

async function snapshot(request,bucket){
  const key='v1/current.json';
  if(request.method==='GET'){
    const item=await bucket.get(key);
    if(item && request.headers.get('If-None-Match')===item.httpEtag)
      return new Response(null,{status:304,headers:{...headers,ETag:item.httpEtag}});
    return item?new Response(item.body,{headers:{...headers,ETag:item.httpEtag,'Content-Type':'application/json'}}):reject(404);
  }
  if(request.method!=='PUT'||!request.headers.has('Content-Length')||Number(request.headers.get('Content-Length'))>18*1024*1024)return reject(413);
  const text=await request.text();
  let state;
  try{state=JSON.parse(text)}catch{return reject(400)}
  if(state?.schema!==1||!state.roles||!state.meshes?.tiles||!Array.isArray(state.patterns))return reject(400);
  const prior=await bucket.get(key);
  // Early clients may still hold Cloudflare's compressed W/ variant.
  // Compare the underlying R2 object tag and still enforce the atomic write.
  const match=request.headers.get('If-Match')?.replace(/^W\//,'');
  if(prior?match!==prior.httpEtag:request.headers.get('If-None-Match')!=='*')return reject(412);
  if(prior)await bucket.put('v1/history/'+prior.version+'.json',prior.body);
  const saved=await bucket.put(key,text,{onlyIf:prior?{etagMatches:prior.etag}:{etagDoesNotMatch:'*'}});
  return saved?new Response(null,{status:204,headers:{...headers,ETag:saved.httpEtag}}):reject(412);
}
export default {
  async fetch(request,env){
    const url=new URL(request.url);
    if(url.search || url.pathname!=='/state' || url.protocol!=='https:'&&url.hostname!=='127.0.0.1')return reject();
    const auth=request.headers.get('Authorization')?.match(/^Bearer ([A-Za-z0-9_-]+)$/)?.[1];
    if(!equal(auth,env.HOST_TOKEN)&&!equal(auth,env.PAD_TOKEN))return reject();
    return snapshot(request,env.HISTORY);
  }
};
