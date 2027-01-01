const fs=require('fs'),zlib=require('zlib'),crypto=require("crypto");
const base=(process.argv[2]||"native/farm3")+"/", read=s=>JSON.parse(fs.readFileSync(base+s+'.json','utf8'));
const {records,frames,cols,seasons,meshes,version,absent}=require('./maps/study.json');
const farm=process.argv[3]?process.argv[3]+'/':base;
const atlas=fs.existsSync(farm+'atlas/sourceAssets.json')?farm+'atlas/':farm;
const assets=new Map(fs.existsSync(atlas+'sourceAssets.json')?JSON.parse(fs.readFileSync(atlas+'sourceAssets.json')).map(o=>[o.id,o]):[]);
let art=[''],shapes=[''],artIndex=new Map,shapeIndex=new Map;
function put(a,d,s){if(!s)return 0;let hash=crypto.createHash("sha256").update(s).digest("hex");if(!d.has(hash)){d.set(hash,a.length);a.push(s)}return d.get(hash)}
const ink=a=>put(art,artIndex,a);
function shape(i,folder=base){if(!i)return 0;let b=fs.readFileSync(folder+'data/'+i+'.bin');return put(shapes,shapeIndex,b.toString("base64"))}
for(let [i,f] of frames.entries())if(f){
 f.c=cols[i];f.t=ink(f.t);if(seasons[i])f.s=seasons[i].map(ink);
}
let transparent=art.map(x=>!x||!Buffer.from(x,"base64").some((v,i)=>i%4==3&&v));
for(let f of frames)if(f)f.empty=transparent[f.t]&&(!f.s||f.s.every(id=>transparent[id]));
const name=s=>s.replaceAll('\\','/').replace(/^Maps\//i,''), family=s=>name(s).replace(/^(spring|summer|fall|winter)_/i,'').toLowerCase();
const native=fs.existsSync(base+'examples.json'),sites=fs.existsSync(base+'buildings.json')?read('buildings'):{},actors=[],library=[];
for(let i=0;i<7&&fs.existsSync(base+'scene'+i+'.json');i++){
 const dir=i===0&&assets.size?farm:base;
 const s=JSON.parse(fs.readFileSync(dir+'scene'+i+'.json')),m=records.find(r=>r.n==name(s.loc));
 if(!m)throw Error(s.loc);
 m.live=s.season;m.static=[];
 const bodies=new Map(dir!==atlas&&m.n==='Farm'?JSON.parse(fs.readFileSync(atlas+'scene0.json')).set.map(a=>[a.owner,a]):[]);
 for(let capture of s.set){
  const row=bodies.get(capture.owner)||capture;
  let {meta:e,source,art,root,proxy}=row;
  let a={name:e.Design||e.Kind,id:e.Id,x:e.X,y:e.Y,w:e.Width,h:e.Height,asset:e.Asset,kind:e.Kind,role:e.Form,map:m.n,source,root,proxy:source=='Sheet'?proxy:e.Owner,vol:row.volume,shape:shape(row.shape,row===capture?dir:atlas),art:ink(art)};
  if(m.n==='Farm'&&source==='Structure'&&assets.has(row.owner)){
   let obj=assets.get(row.owner);
   a.whole={key:obj.Key,x:obj.x,y:obj.y,w:obj.w,h:obj.h,tx:obj.TileX,ty:obj.TileY,art:ink(obj.art),parts:obj.Parts,offset:row.offset,caster:row.caster&&row.caster!==row.shape?shape(row.caster,atlas):0};
   if(obj.Key.startsWith('log:'))a.name='Log fence #'+obj.Key.split(':')[1];
   if(obj.Key.startsWith('plant:'))a.name=({'0,0':'Oak','3,0':'Maple','10,0':'Pine','6,0':'Tall tree','16,0':'Broad tree','13,0':'Large bush','13,3':'Small bush'})[obj.Key.split(':')[2]]||'Tree';
  }
  if(source=='Live')actors.push(a);else m.static.push(a);
 }
}
let examples=new Map((native?read('examples'):[]).map(x=>[x.id,x]));
for(let [id,e] of Object.entries(native?read('sprite-inventory').sprites:{})){
 if(['Cliffs','Shoreline','Pelican Town'].includes(e.category))continue;
 let x=examples.get(id);library.push({id,name:e.name,kind:e.category,asset:x?.asset||e.asset,role:x?.role||'Catalog only',w:x?.w,h:x?.h,art:ink(x?.art),shape:shape(x?.shape),source:'Catalog',revision:e.geometryRevision,uv:x?[x.u,x.v]:null});
}
let groupCounts={};
for(let m of records){
 let {w,h,names,layers}=m,roles=m.roles.map(r=>Buffer.from(r,'base64')),n=w*h,used=new Set(),groups=m.groups=[];
 const terrain=new Set(m.outTiles.map(([p,l])=>l*n+p)),at=k=>frames[layers[Math.floor(k/n)][k%n]];
 let mapClass=(l,p)=>names[l].startsWith("Back")||roles[l][p]||terrain.has(l*n+p);
 const matchable=(l,p)=>/^(Buildings|Front|AlwaysFront)/.test(names[l])&&layers[l][p]&&!frames[layers[l][p]].empty&&!mapClass(l,p);
 function add(label,src,keys,a,fixture){
  keys=[...new Set(keys)].sort((a,b)=>a-b);
  if(!keys.length&&!a)return;
  let cat=/tree|bush|canopy|flower|sprout|shrub|stump|grass|plant|orchard|vine|fern|palm/i.test(label)?'Vegetation':/house|barn|mill|cabin|coop|residence|shed|shop|silo|cottage|stable|inn|saloon|tower|store|guild|mart|lodge|ranch|hut|cafe|museum|theater|hall|clinic|home|manor|smith|school|hotel|workshop|library|resort|trailer/i.test(label)?'Buildings':src=='Candidate'?'Unassigned':'Other';
  if(a?.whole)cat=a.whole.key.startsWith('log:')?'Fences':a.whole.key.startsWith('plant:')?'Vegetation':'Buildings';
  if(fixture)cat="Fixtures";
  groups.push({label,src,keys,a,cat,fixture});groupCounts[src]=(groupCounts[src]||0)+1;
  if(src!='Snapshot'||a?.whole)keys.forEach(k=>used.add(k));
 }
 // Read complete source membership from the shared placed layout. A
 // captured building at the same coordinates is not a second object.
 for(const {model,x,y,keys} of m.roomGroups||[]){
   add(model.replace(/^Map/,'').replace(/([a-z])([A-Z])/g,'$1 $2'),'Registered',keys,null,{model,x,y});
 }
 delete m.roomGroups;
 for(let b of sites["Maps/"+m.n]||[]){
   let keys=[];
   for(let [x,y,s,id] of b.cells){
     let p=y*w+x;
     for(let l=0;l<layers.length;l++){
      let f=frames[layers[l][p]];
      if(f&&id==f.i&&family(s)==family(f.a))keys.push(l*n+p);
     }
   }
   if(m.interior&&keys.some(k=>used.has(k)))continue;
   add(b.design.replace(/^Map/,'').replace(/([a-z])([A-Z])/g,'$1 $2'),'Registered',keys);
 }
 let raw=m.static||[];
 for(let a of raw){
  if(a.source=='Sheet'&&a.proxy>=0&&raw.some(b=>b.source=='Structure'&&b.proxy==a.proxy))continue;
  let frame=a.whole||a,pixels=Buffer.from(art[frame.art],"base64"),keys=[],alpha=false;
  let xy=new Set();
  for(let y=0;y<frame.h;y++)for(let x=0;x<frame.w;x++){
    if(!pixels[4*(y*frame.w+x)+3])continue;
    alpha=true;
    let u=(frame.x+x)>>4,v=(frame.y+y)>>4;
    if(u>=0&&v>=0&&u<w&&v<h)xy.add(v*w+u);
  }
  if(!alpha)continue;
  if(a.whole){
   for(let t of frame.parts){
    let l=names.indexOf(t.Layer),p=t.Y*w+t.X;
    if(l<0||p<0||p>=n)continue;
    let f=frames[layers[l][p]];
    if(f?.i!==t.Tile||!/^outdoorsTileSheet$/i.test(f.f))continue;
    keys.push(l*n+p);xy.add(p)
   }
   frame.count=0;
   for(let i=3;i<pixels.length;i+=4)if(pixels[i])frame.count++;
   frame.visible=0;
   let shown=Buffer.from(art[a.art],'base64');
   for(let i=3;i<shown.length;i+=4)if(shown[i])frame.visible++;
   if(!a.shape)throw Error('Missing model for '+frame.key);
  }else for(let p of xy)for(let l=0;l<layers.length;l++)if(matchable(l,p))keys.push(l*n+p);
  a.tiles=[...xy];
  add(a.source=='Sheet'?'Foreground cutout':a.name,a.whole?'Native':'Snapshot',keys,a);
 }
 delete m.static;
 let todo=new Set;
 for(let l=0;l<layers.length;l++)for(let p=0;p<n;p++)if(matchable(l,p)&&!used.has(l*n+p))todo.add(l*n+p);
 // Hypotheses only. Require a shared edge in both the layout and the original atlas.
 for(let seed of todo){
   let keys=[seed];todo.delete(seed);
   for(let k of keys){
     let p=k%n,x=p%w,y=Math.floor(p/w),f=at(k);
     for(let [dx,dy] of [[0,-1],[1,0],[0,1],[-1,0]]){
       if(x+dx<0||x+dx>=w||y+dy<0||y+dy>=h)continue;
       for(let l=0;l<layers.length;l++){
         let j=l*n+p+dx+dy*w;if(!todo.has(j))continue;
         let g=at(j);if(g.a==f.a&&g.i%g.c==f.i%f.c+dx&&Math.floor(g.i/g.c)==Math.floor(f.i/f.c)+dy){keys.push(j);todo.delete(j)}
       }
     }
   }
   add((keys.length>1?'Cluster ':'Single ')+'#'+at(seed).i,'Candidate',keys);
 }
 // Terrain sample lists include actual stamp roles even when a foreground object covers a tile.
 if(m.n=='Farm')console.log('Farm',m.outTiles.length,'placements',m.anim.length,'animated',m.groups.reduce((o,g)=>(o[g.src]=(o[g.src]||0)+1,o),{}),m.groups.filter(g=>g.cat=='Buildings').length);
}
let stats={version,absent,groupCounts,live:actors.length,liveMesh:actors.filter(x=>x.shape).length,catalog:library.length,catalogMesh:library.filter(x=>x.shape).length,layouts:records.length,art:art.length-1,shapes:shapes.length-1};
console.log(stats);
let hash=art.map(a=>a?crypto.createHash('sha256').update(Buffer.from(a,'base64')).digest('hex').slice(0,16):'');
let data={records,frames,art,actors,library,stats,meshes,hash};
let zip=s=>zlib.gzipSync(s,{level:5}).toString('base64');
fs.writeFileSync('packed.txt',zip(JSON.stringify(data)));
fs.writeFileSync('shapes.txt',JSON.stringify(shapes.map(s=>s?zip(Buffer.from(s,'base64')):'')));
