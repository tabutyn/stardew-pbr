// Source coordinates, positive Y down. Split every stroke at crossings and
// T-junctions, then walk directed edges in angular order to find bounded faces.
// An open stroke is still a guide. It does not displace any vertex.
function stencilFaces(width,height,steps){
 const segments=[],verts=new Map(),edges=new Set(),loops=[];
 const round=v=>Math.round(v*1e5)/1e5;
 function point(x,y){
   x=round(x);y=round(y);
   const key=x+','+y;
   if(!verts.has(key))verts.set(key,{x,y,id:verts.size,next:[]});
   return verts.get(key)
 }
 function path(p,close){
   for(let i=2;i<p.length+(close?2:0);i+=2){
     const a=point(p[i-2],p[i-1]),b=point(p[i%p.length],p[i%p.length+1]);
     if(a===b)continue;
     const key=a.id<b.id?a.id+':'+b.id:b.id+':'+a.id;
     if(edges.has(key))continue;
     edges.add(key);
     segments.push({a,b,dx:b.x-a.x,dy:b.y-a.y,parts:new Set([a,b]),lo:Math.min(a.x,b.x),hi:Math.max(a.x,b.x)})
   }
 }
 path([0,0,width,0,width,height,0,height],true);
 for(const s of steps)if(s.shape!=='Pixels')path(s.points,s.shape==='Polygon');
 if(segments.length>8192)throw Error('Simplify the outlines before selecting a face.');
 const cross=(x,y,u,v)=>x*v-y*u;
 const between=t=>t>=-1e-8&&t<=1+1e-8;
 const along=(s,p)=>((p.x-s.a.x)*s.dx+(p.y-s.a.y)*s.dy)/(s.dx*s.dx+s.dy*s.dy);
 segments.sort((a,b)=>a.lo-b.lo);
 let work=0;
 for(let i=0;i<segments.length;i++){
   const a=segments[i];
   for(let j=i+1;j<segments.length&&segments[j].lo<=a.hi;j++){
     if(++work>3000000||verts.size>50000)throw Error('Too many intersections. Simplify the drawing.');
     const b=segments[j],x=b.a.x-a.a.x,y=b.a.y-a.a.y;
     const den=cross(a.dx,a.dy,b.dx,b.dy);
     if(!den){
       if(cross(x,y,a.dx,a.dy))continue;
       for(const p of [a.a,a.b])if(between(along(b,p)))b.parts.add(p);
       for(const p of [b.a,b.b])if(between(along(a,p)))a.parts.add(p);
     }else{
       const t=cross(x,y,b.dx,b.dy)/den,u=cross(x,y,a.dx,a.dy)/den;
       if(!between(t)||!between(u))continue;
       const p=point(a.a.x+t*a.dx,a.a.y+t*a.dy);
       a.parts.add(p);b.parts.add(p)
     }
   }
   const sorted=[...a.parts].sort((p,q)=>along(a,p)-along(a,q));
   for(let j=1;j<sorted.length;j++){
     const p=sorted[j-1],q=sorted[j];
     if(!p.next.includes(q)){p.next.push(q);q.next.push(p)}
   }
 }
 for(const p of verts.values()){
   const angle=q=>Math.atan2(q.y-p.y,q.x-p.x);
   p.next.sort((a,b)=>angle(a)-angle(b));p.used=new Set()
 }
 for(const start of verts.values())for(const second of start.next){
   let a=start,b=second,points=[],area=0;
   while(!a.used.has(b)){
     a.used.add(b);
     // Remove out-and-back spurs. They cannot bound a face.
     if(points.at(-1)===b)points.pop();else points.push(a);
     area+=cross(a.x,a.y,b.x,b.y);
     const n=b.next;
     [a,b]=[b,n[(n.indexOf(a)+n.length-1)%n.length]]
   }
   while(points.length>2&&points[1]===points.at(-1)){points.shift();points.pop()}
   if(area>1e-6&&points.length>=3)loops.push({points,area})
 }
 loops.sort((a,b)=>a.area-b.area);
 function inside(loop,x,y){
   let hit=false;
   for(let a=loop.points.at(-1),i=0;i<loop.points.length;i++){
     const b=loop.points[i];
     if((a.y>y)!==(b.y>y)&&x<a.x+(b.x-a.x)*(y-a.y)/(b.y-a.y))hit=!hit;
     a=b
   }
   return hit
 }
 function sample(loop){
   const [a,b]=loop.points;
   return [(a.x+b.x)/2-(b.y-a.y)*1e-6,(a.y+b.y)/2+(b.x-a.x)*1e-6]
 }
 function pick(x,y){
   const face=loops.find(l=>inside(l,x,y));
   if(!face)return null;
   const result=[...face.points];
   // An isolated inner loop is a hole. Traverse the bridge both ways
   // so even-odd fill leaves the center for its own semantic operation.
   if(loops.length>2048)throw Error("Simplify the outlines before selecting a face.");
   for(const child of loops){
     if(child===face)break;
     const p=sample(child);
     if(loops.find(l=>l.area>child.area&&inside(l,...p))!==face)continue;
     result.push(face.points[0],...child.points,child.points[0])
   }
   return result.flatMap(p=>[p.x,p.y])
 }
 return {pick,count:loops.length}
}
// Compare undirected boundary edges. Repeated bridge segments used for
// hole contours cancel, and cyclic order does not change the selected face.
function faceKey(path){
 const edges=new Set();
 for(let i=0,j=path.length-2;i<path.length;j=i,i+=2){
   const a=path[i]+','+path[i+1],b=path[j]+','+path[j+1],k=a<b?a+':'+b:b+':'+a;
   if(edges.has(k))edges.delete(k);else edges.add(k)
 }
 return [...edges].sort().join('|')
}
// Prefer the actual stroke when a face uses the same edge. Zero-length
// grooves occur in saved drawings and can still be selected as points.
function nearestLine(steps,x,y,radius){
 let found=-1,best=Infinity;
 for(const shape of ['Line','Polygon']){
   for(let i=steps.length-1;i>=0;i--){
     const s=steps[i];if(s.shape!==shape)continue;
     const p=s.points;
     for(let j=0,k=shape==='Polygon'?p.length-2:0;j<p.length;k=j,j+=2){
       const a=x-p[k],b=y-p[k+1],dx=p[j]-p[k],dy=p[j+1]-p[k+1];
       const t=Math.max(0,Math.min(1,(a*dx+b*dy)/(dx*dx+dy*dy||1)));
       const d=Math.hypot(a-dx*t,b-dy*t);
       if(d<=radius&&d<best){found=i;best=d}
     }
   }
   if(found>=0)return found
 }
 return -1
}
if(typeof module!=='undefined')module.exports={stencilFaces,faceKey,nearestLine};
