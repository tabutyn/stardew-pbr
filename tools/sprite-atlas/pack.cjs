const fs=require('fs'),zlib=require('zlib'),crypto=require("crypto");
const {records,frames,cols,seasons,meshes,starters,version,absent}=require('./maps/study.json');
let art=[''],artIndex=new Map;
function put(a,d,s){if(!s)return 0;let hash=crypto.createHash("sha256").update(s).digest("hex");if(!d.has(hash)){d.set(hash,a.length);a.push(s)}return d.get(hash)}
const ink=a=>put(art,artIndex,a);
for(let [i,f] of frames.entries())if(f){
 f.c=cols[i];f.t=ink(f.t);if(seasons[i])f.s=seasons[i].map(ink);
}
let transparent=art.map(x=>!x||!Buffer.from(x,"base64").some((v,i)=>i%4==3&&v));
for(let f of frames)if(f)f.empty=transparent[f.t]&&(!f.s||f.s.every(id=>transparent[id]));
// The scanner still checks registered fixture membership. The authoring
// library starts empty, and never imports inferred groups or captured meshes.
for(const m of records)delete m.roomGroups;
let stats={version,absent,layouts:records.length,art:art.length-1};
console.log(stats);
let hash=art.map(a=>a?crypto.createHash('sha256').update(Buffer.from(a,'base64')).digest('hex').slice(0,16):'');
let data={records,frames,art,stats,meshes,starters,hash};
let zip=s=>zlib.gzipSync(s,{level:5}).toString('base64');
fs.writeFileSync('packed.txt',zip(JSON.stringify(data)));
