"use strict";
const radians = a => a * Math.PI / 180;
const dot = (a,b) => a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
const cross = (a,b) => [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const sub = (a,b) => [a[0]-b[0],a[1]-b[1],a[2]-b[2]];
const unit = a => { const n = Math.hypot(...a)||1; return a.map(x=>x/n); };
const bound = (x,lo,hi) => Math.max(lo,Math.min(hi,x));
function basis(yaw, elevation) {
  const a=radians(yaw), b=radians(elevation);
  const eye=[Math.sin(a)*Math.cos(b),Math.cos(a)*Math.cos(b),Math.sin(b)];
  const right=[Math.cos(a),-Math.sin(a),0];
  return {eye,right,up:cross(right,eye)};
}
function decodeBuffer(encoded) {
  const s=atob(encoded);
  const bytes=new Uint8Array(s.length);
  for(let i=0;i<s.length;i++) bytes[i]=s.charCodeAt(i);
  return bytes.buffer;
}
function decodeMesh(packed) {
  const q=new Int16Array(decodeBuffer(packed.Vertices));
  const indices=packed.Wide?new Uint32Array(decodeBuffer(packed.Indices)):new Uint16Array(decodeBuffer(packed.Indices));
  const lo=[Infinity,Infinity,Infinity],hi=[-Infinity,-Infinity,-Infinity];
  for(let i=0;i<q.length;i++) {const axis=i%3;lo[axis]=Math.min(lo[axis],q[i]/32);hi[axis]=Math.max(hi[axis],q[i]/32);}
  const size=sub(hi,lo);
  const radius=Math.max(...size,1);
  const center=lo.map((x,j)=>(x+hi[j])*.5);
  const raw=Float32Array.from(q, v=>v/32);
  const points=new Float32Array(q.length);
  for(let i=0;i<q.length;i++) points[i]=(q[i]/32-center[i%3])/radius;
  const facets=new Float32Array(indices.length*6), wire=new Float32Array(indices.length*12);
  let v=0,e=0;
  const point=i=>[points[i*3],points[i*3+1],points[i*3+2]];
  const edges=new Set();
  for(let i=0;i<indices.length;i+=3) {
    const ids=[indices[i],indices[i+1],indices[i+2]];
    const [a,b,c]=ids.map(point);
    const normal=unit(cross(sub(b,a),sub(c,a)));
    for(const p of [a,b,c]) {facets.set(p,v);facets.set(normal,v+3);v+=6;}
    for(let k=0;k<3;k++) {
      const a=ids[k],b=ids[(k+1)%3];
      const key=Math.min(a,b)*packed.VertexCount+Math.max(a,b);
      if(edges.has(key))continue;
      edges.add(key);
      for(const j of [a,b]) {wire.set(point(j),e);wire.set(normal,e+3);e+=6;}
    }
  }
  return { raw,points,indices,facets,wire:wire.subarray(0,e),size,radius,center,
    bottom:(Math.min(lo[2],0)-center[2])/radius-.004,
    zMin:(lo[2]-center[2])/radius,zMax:(hi[2]-center[2])/radius,
    triangleCount:indices.length/3, vertexCount:packed.VertexCount };
}
function frame(scene,view,cw,ch) {
  const a=basis(view.yaw,view.elev);
  const aspect=cw/ch;
  const stretch=view.preset==="game"?Math.SQRT2:1;
  const corners=scene.size.map(n=>n/(scene.radius*2));
  const projected=v=>corners.reduce((sum,n,i)=>sum+Math.abs(v[i])*n,0);
  const fit=Math.min(.83/Math.max(.11,projected(a.up)*stretch),.83*aspect/Math.max(.11,projected(a.right)));
  return {...a,x:fit*view.zoom/aspect,y:fit*view.zoom*stretch};
}

// Find the frontmost point under the cursor in the current orthographic view.
// A screen-space grid keeps pointer tracking cheap on detailed meshes.
let pickCache=null;
function cursorLamp(scene,view,canvas,uv) {
  const f=frame(scene,view,canvas.width,canvas.height);
  const key=[view.yaw,view.elev,view.zoom,view.preset,canvas.width,canvas.height].join(",");
  const project=p=>[.5+dot(p,f.right)*f.x*.5,.5-dot(p,f.up)*f.y*.5,dot(p,f.eye)];
  if(!pickCache||pickCache.scene!==scene||pickCache.key!==key){
    const count=24,bins=Array.from({length:count*count},()=>[]),v=[];
    for(let i=0;i<scene.points.length;i+=3)v.push(project(Array.from(scene.points.subarray(i,i+3))));
    for(let i=0;i<scene.indices.length;i+=3){
      const t=[v[scene.indices[i]],v[scene.indices[i+1]],v[scene.indices[i+2]]];
      const loX=Math.max(0,Math.floor(Math.min(...t.map(p=>p[0]))*count));
      const hiX=Math.min(count-1,Math.floor(Math.max(...t.map(p=>p[0]))*count));
      const loY=Math.max(0,Math.floor(Math.min(...t.map(p=>p[1]))*count));
      const hiY=Math.min(count-1,Math.floor(Math.max(...t.map(p=>p[1]))*count));
      for(let y=loY;y<=hiY;y++)for(let x=loX;x<=hiX;x++)bins[y*count+x].push(i);
    }
    pickCache={scene,key,count,bins,v};
  }
  const {count,bins,v}=pickCache;
  const bin=bins[Math.min(count-1,Math.max(0,Math.floor(uv[1]*count)))*count+
    Math.min(count-1,Math.max(0,Math.floor(uv[0]*count)))];
  let depth=-Infinity,hit=null;
  for(const i of bin){
    const ids=[scene.indices[i],scene.indices[i+1],scene.indices[i+2]];
    const [a,b,c]=ids.map(j=>v[j]);
    const den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1]);
    if(Math.abs(den)<1e-12)continue;
    const u=((b[1]-c[1])*(uv[0]-c[0])+(c[0]-b[0])*(uv[1]-c[1]))/den;
    const w=((c[1]-a[1])*(uv[0]-c[0])+(a[0]-c[0])*(uv[1]-c[1]))/den,t=1-u-w;
    if(u<0||w<0||t<0)continue;
    const z=u*a[2]+w*b[2]+t*c[2];
    if(z<=depth)continue;
    depth=z;hit=[0,1,2].map(k=>u*scene.points[ids[0]*3+k]+w*scene.points[ids[1]*3+k]+t*scene.points[ids[2]*3+k]);
  }
  if(!hit){
    const x=(uv[0]*2-1)/f.x,y=(1-uv[1]*2)/f.y;
    const o=f.right.map((n,i)=>n*x+f.up[i]*y);
    const distance=Math.abs(f.eye[2])>.05?(scene.bottom-o[2])/f.eye[2]:0;
    hit=o.map((n,i)=>n+distance*f.eye[i]);
  }
  return [hit[0],hit[1],hit[2]+view.lightHeight];
}
function projectLamp(scene,view,canvas,lamp) {
  const f=frame(scene,view,canvas.width,canvas.height);
  return [.5+dot(lamp,f.right)*f.x*.5,.5-dot(lamp,f.up)*f.y*.5];
}
function lampBasis(view) {
  const lamp=view.lamp||[0,0,1], length=Math.hypot(...lamp)||1;
  return basis(Math.atan2(lamp[0],lamp[1])*180/Math.PI,
    Math.asin(bound(lamp[2]/length,-1,1))*180/Math.PI);
}
// Scene.BuildSurfaces uses neighboring luminance differences in the tangent
// plane. Encode those differences as a reusable, nearest-sampled texture.
function spriteNormals(texture,mask) {
  const {w,h,data}=texture, out=new Uint8Array(w*h*4), lum=new Float32Array(w*h);
  const bits=mask?Uint8Array.from(atob(mask),c=>c.charCodeAt(0)):null;
  const ink=i=>i>=0&&i<w*h&&(bits?!!(bits[i>>3]&(1<<(i&7))):data[i*4+3]>127);
  for(let i=0;i<w*h;i++)lum[i]=(.213*data[i*4]+.715*data[i*4+1]+.072*data[i*4+2])/255;
  for(let i=0;i<w*h;i++){
    if(!ink(i))continue;
    const x=i%w;
    const delta=j=>ink(j)?lum[j]-lum[i]:0;
    const dx=(x?delta(i-1):0)-(x+1<w?delta(i+1):0);
    const dy=delta(i-w)-delta(i+w);
    out[i*4]=bound(Math.round(128+127*dx),1,255);
    out[i*4+1]=bound(Math.round(128+127*dy),1,255);
    out[i*4+2]=255;out[i*4+3]=255;
  }
  return out;
}

function makeRenderer(canvas) {
  const gl=canvas.getContext("webgl2",{antialias:true,alpha:true,premultipliedAlpha:false});
  if(!gl) return canvasRenderer(canvas);
  const shadowSize=1024;
  const cameraCode=`
uniform vec3 right, up, eye;
uniform vec2 scale;
vec4 project(vec3 p) {
  return vec4(dot(p,right)*scale.x, dot(p,up)*scale.y, -dot(p,eye)*.29, 1.);
}`;
  const vs=`#version 300 es
layout(location=0) in vec3 point;
layout(location=1) in vec3 normal;
out vec3 p;
out vec3 n;
${cameraCode}
void main(){p=point;n=normal;gl_Position=project(point);}`;
  const fs=`#version 300 es
precision highp float;
in vec3 p;
in vec3 n;
out vec4 color;
uniform vec3 tint, light, shadowRight, shadowUp, lamp, eye;
uniform vec2 heightRange;
uniform sampler2D depthMap, artMap, normalMap;
uniform vec3 rawCenter;
uniform vec4 artBounds;
uniform float rawRadius;
uniform bool hasArt, hasNormal;
uniform float relief;
uniform float tile;
uniform int mode, kind;
uniform bool shadows, grid;
float illumination(vec3 at) {
  if(!shadows) return 1.;
  float w=dot(lamp-at,light);
  if(w<=.015)return 1.;
  vec2 uv=.5+.575*vec2(dot(at,shadowRight),dot(at,shadowUp))/w;
  float z=8./(8.-.015)-(8.*.015)/((8.-.015)*w);
  if(any(lessThan(uv,vec2(.015)))||any(greaterThan(uv,vec2(.985))))return 1.;
  vec2 texel=vec2(1.)/vec2(textureSize(depthMap,0));
  float sum=0.;
  for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) {
    float atZ=texture(depthMap,uv+vec2(x,y)*texel).r;
    sum+=z-.00018>atZ?.12:1.;
  }
  return sum/9.;
}
void main() {
  if(kind==2){color=vec4(.73,.88,.79,1.);return;}
  if(kind==1){
    vec2 dist=abs(fract(p.xy/tile-.5)-.5);
    vec2 aa=max(fwidth(p.xy/tile),vec2(.0001));
    float line=grid?1.-min(1.,min(dist.x/aa.x,dist.y/aa.y)):0.;
    float fade=1.-smoothstep(.42,1.18,length(p.xy));
    float shadow=1.-illumination(p);
    color=vec4(mix(vec3(.44,.55,.56),vec3(.015,.02,.017),shadow),fade*max(line*.23,shadow*.63));
    if(color.a<.01)discard;
    return;
  }
  vec3 norm=normalize(n);
  if(hasNormal && dot(norm,vec3(0.,.7071,.7071))>.12) {
    vec3 raw=p*rawRadius+rawCenter;
    vec2 uv=vec2(raw.x+artBounds.x,artBounds.y+raw.y-raw.z)/artBounds.zw;
    if(all(greaterThanEqual(uv,vec2(0.))) && all(lessThan(uv,vec2(1.)))) {
      vec4 sampleN=texture(normalMap,uv);
      if(sampleN.a>.5) {
        vec2 d=(sampleN.rg*255.-128.)/127.;
        if(norm.z>.999)norm=normalize(norm+vec3(d*relief,0.));
        else {
          vec3 tangent=cross(vec3(0.,1.,-1.),norm);
          tangent=length(tangent)>.0001?normalize(tangent):vec3(1.,0.,0.);
          norm=normalize(norm+relief*(d.x*tangent+d.y*cross(norm,tangent)));
        }
      }
    }
  }
  if(mode==1){color=vec4(.5+.5*norm,1.);return;}
  if(mode==2) {
    float h=clamp((p.z-heightRange.x)/max(.001,heightRange.y-heightRange.x),0.,1.);
    color=vec4(mix(vec3(.20,.37,.53),vec3(.91,.83,.42),h),1.);return;
  }
  // Adapted from Lighting.Illuminate in the mod. The lamp uses the
  // same squared falloff, normal dot product, warm tint and visibility.
  vec3 ray=lamp-p;
  float d2=dot(ray,ray);
  vec3 l=ray*inversesqrt(max(.0001,d2));
  float fall=max(0.,1.-d2/10.24);
  float visible=illumination(p+norm*.0015);
  float energy=2.5*visible*fall*fall/(1.+d2/.85);
  float nl=max(0.,dot(norm,l));
  float diffuse=(.10+.94*nl)*energy;
  vec3 halfDir=normalize(l+eye);
  float nh=max(0.,dot(norm,halfDir));
  float a2=.12, den=1.+(a2-1.)*nh*nh;
  float spec=min(1.,a2/(den*den)*.017*nl)*energy;
  vec3 albedo=tint;
  if(hasArt && dot(norm,vec3(0.,.7071,.7071))>.12){
    vec3 raw=p*rawRadius+rawCenter;
    vec2 uv=vec2(raw.x+artBounds.x,artBounds.y+raw.y-raw.z)/artBounds.zw;
    if(all(greaterThanEqual(uv,vec2(0.))) && all(lessThan(uv,vec2(1.)))){
      vec4 ink=texture(artMap,uv);
      if(ink.a>.5)albedo=ink.rgb;
    }
  }
  vec3 c=albedo*vec3(.74,.77,.81)*.63+vec3(1.,.57,.24)*(albedo*diffuse+spec*.12);
  color=vec4(mode==3?c*.65:c,1.);
}`;
  const depthVS=`#version 300 es
layout(location=0) in vec3 point;
uniform vec3 light, shadowRight, shadowUp, lamp;
void main() {
  float w=dot(lamp-point,light);
  float z=((8.+.015)/(8.-.015))*w-(2.*8.*.015)/(8.-.015);
  gl_Position=vec4(1.15*dot(point,shadowRight),1.15*dot(point,shadowUp),z,w);
}`;
  const depthFS=`#version 300 es
precision highp float;
void main(){}`;
  function shader(type,source) {
    const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);
    if(!gl.getShaderParameter(s,gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
    return s;
  }
  function program(vertex,fragment) {
    const p=gl.createProgram(), vert=shader(gl.VERTEX_SHADER,vertex), frag=shader(gl.FRAGMENT_SHADER,fragment);
    gl.attachShader(p,vert);gl.attachShader(p,frag);gl.linkProgram(p);
    if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(p));
    gl.deleteShader(vert);gl.deleteShader(frag);
    return {p,uniform:new Map()};
  }
  const main=program(vs,fs), depth=program(depthVS,depthFS);
  const shadowBuffer=gl.createFramebuffer(), shadowTexture=gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D,shadowTexture);
  gl.texImage2D(gl.TEXTURE_2D,0,gl.DEPTH_COMPONENT24,shadowSize,shadowSize,0,gl.DEPTH_COMPONENT,gl.UNSIGNED_INT,null);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  gl.bindFramebuffer(gl.FRAMEBUFFER,shadowBuffer);
  gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,shadowTexture,0);
  gl.drawBuffers([gl.NONE]);gl.readBuffer(gl.NONE);
  const canShadow=gl.checkFramebufferStatus(gl.FRAMEBUFFER)===gl.FRAMEBUFFER_COMPLETE;
  gl.bindFramebuffer(gl.FRAMEBUFFER,null);
  const buffers={surface:gl.createBuffer(),edge:gl.createBuffer(),floor:gl.createBuffer()};
  function bind(buffer) {
    gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
    gl.enableVertexAttribArray(0);gl.vertexAttribPointer(0,3,gl.FLOAT,false,24,0);
    gl.enableVertexAttribArray(1);gl.vertexAttribPointer(1,3,gl.FLOAT,false,24,12);
  }
  function upload(buffer,data) {gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.bufferData(gl.ARRAY_BUFFER,data,gl.STATIC_DRAW);}
  function loc(prog,name) {
    if(!prog.uniform.has(name))prog.uniform.set(name,gl.getUniformLocation(prog.p,name));
    return prog.uniform.get(name);
  }
  function camera(prog, camera, x, y) {
    gl.uniform3fv(loc(prog,"right"),camera.right);gl.uniform3fv(loc(prog,"up"),camera.up);
    gl.uniform3fv(loc(prog,"eye"),camera.eye);gl.uniform2f(loc(prog,"scale"),x,y);
  }
  const artTexture=gl.createTexture(gl.TEXTURE_2D);
  gl.bindTexture(gl.TEXTURE_2D,artTexture);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,1,1,0,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array([0,0,0,0]));
  const normalTexture=gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D,normalTexture);
  for(const param of [gl.TEXTURE_MIN_FILTER,gl.TEXTURE_MAG_FILTER])gl.texParameteri(gl.TEXTURE_2D,param,gl.NEAREST);
  for(const param of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,param,gl.CLAMP_TO_EDGE);
  gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,1,1,0,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array([128,128,255,0]));
  let scene, shade, artBounds=null, hasNormal=false, relief=.79;
  let shadowKey="";
  return {
    name:"WebGL",
    load(mesh,tint) {
      scene=mesh;shade=tint;shadowKey="";artBounds=null;hasNormal=false;
      upload(buffers.surface,mesh.facets);upload(buffers.edge,mesh.wire);
      const z=scene.bottom,r=1.45;
      upload(buffers.floor,new Float32Array([-r,-r,z,0,0,1,r,-r,z,0,0,1,r,r,z,0,0,1,-r,-r,z,0,0,1,r,r,z,0,0,1,-r,r,z,0,0,1]));
    },
    texture(img,item,ref) {
      if(!item.w||!item.h)return;
      gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,artTexture);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,img);
      const ctx=document.createElement("canvas");ctx.width=img.naturalWidth;ctx.height=img.naturalHeight;
      const ctx2=ctx.getContext("2d",{willReadFrequently:true});ctx2.drawImage(img,0,0);
      const texture={w:ctx.width,h:ctx.height,data:ctx2.getImageData(0,0,ctx.width,ctx.height).data};
      hasNormal=!!ref.mask && ["native","visible","archive","frame","family-frame"].includes(ref.mode);
      relief=item.category==="Terrain & water"?1.55:item.category==="Vegetation & resources"?.92:.79;
      if(hasNormal){
        gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,normalTexture);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,texture.w,texture.h,0,gl.RGBA,gl.UNSIGNED_BYTE,spriteNormals(texture,ref.mask));
      }
      artBounds=ref.mode==="frame"?[(ref.width-item.w)/2,ref.height,ref.width,ref.height]:
        [0,item.h,item.w,item.h];
    },
    draw(view) {
      if(!scene)return;
      const w=canvas.width,h=canvas.height;
      const f=frame(scene,view,w,h), light=lampBasis(view);
      const useShadow=canShadow && view.shadow && view.mode===0;
      const lamp=view.lamp||light.eye;
      const key=lamp.join(",");
      gl.enable(gl.DEPTH_TEST);gl.depthFunc(gl.LEQUAL);
      if(useShadow && key!==shadowKey) {
        gl.bindFramebuffer(gl.FRAMEBUFFER,shadowBuffer);gl.viewport(0,0,shadowSize,shadowSize);
        gl.clearDepth(1);gl.clear(gl.DEPTH_BUFFER_BIT);
        gl.useProgram(depth.p);
        gl.uniform3fv(loc(depth,"light"),light.eye);gl.uniform3fv(loc(depth,"lamp"),lamp);
        gl.uniform3fv(loc(depth,"shadowRight"),light.right);gl.uniform3fv(loc(depth,"shadowUp"),light.up);
        bind(buffers.surface);
        gl.enable(gl.POLYGON_OFFSET_FILL);gl.polygonOffset(1.1,1);
        gl.drawArrays(gl.TRIANGLES,0,scene.facets.length/6);
        gl.disable(gl.POLYGON_OFFSET_FILL);
        gl.bindFramebuffer(gl.FRAMEBUFFER,null);
        shadowKey=key;
      }
      gl.viewport(0,0,w,h);gl.clearColor(0,0,0,0);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
      gl.useProgram(main.p);camera(main,f,f.x,f.y);
      gl.uniform3fv(loc(main,"tint"),shade);gl.uniform3fv(loc(main,"light"),light.eye);gl.uniform3fv(loc(main,"lamp"),lamp);
      gl.uniform3fv(loc(main,"shadowRight"),light.right);gl.uniform3fv(loc(main,"shadowUp"),light.up);
      gl.uniform2f(loc(main,"heightRange"),scene.zMin,scene.zMax);
      gl.uniform1f(loc(main,"tile"),16/scene.radius);
      gl.uniform1i(loc(main,"mode"),view.mode);gl.uniform1i(loc(main,"shadows"),useShadow);
      gl.uniform1i(loc(main,"grid"),view.grid);
      gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,shadowTexture);
      gl.uniform1i(loc(main,"depthMap"),0);
      gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,artTexture);
      gl.uniform1i(loc(main,"artMap"),1);gl.uniform1i(loc(main,"hasArt"),!!artBounds&&view.paint);
      gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,normalTexture);
      gl.uniform1i(loc(main,"normalMap"),2);gl.uniform1i(loc(main,"hasNormal"),hasNormal&&view.normalDetail);
      gl.uniform1f(loc(main,"relief"),relief);
      gl.uniform3fv(loc(main,"rawCenter"),scene.center);
      gl.uniform1f(loc(main,"rawRadius"),scene.radius);
      gl.uniform4fv(loc(main,"artBounds"),artBounds||[0,1,1,1]);
      gl.enable(gl.BLEND);gl.blendFuncSeparate(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA,gl.ONE,gl.ONE_MINUS_SRC_ALPHA);
      gl.uniform1i(loc(main,"kind"),1);bind(buffers.floor);gl.drawArrays(gl.TRIANGLES,0,6);
      gl.disable(gl.BLEND);gl.uniform1i(loc(main,"kind"),0);bind(buffers.surface);
      if(view.mode===3){gl.enable(gl.POLYGON_OFFSET_FILL);gl.polygonOffset(1,1);}
      gl.drawArrays(gl.TRIANGLES,0,scene.facets.length/6);
      if(view.mode===3) {
        gl.disable(gl.POLYGON_OFFSET_FILL);
        gl.uniform1i(loc(main,"kind"),2);bind(buffers.edge);gl.drawArrays(gl.LINES,0,scene.wire.length/6);
      }
    }
  };
}

function canvasRenderer(canvas) {
  const ctx=canvas.getContext("2d");
  if(!ctx) throw new Error("No browser graphics context is available.");
  let scene,tint,art=null,normalInk=null,artBounds=null,relief=.79;
  const color=rgb=>`rgb(${rgb.map(x=>bound(Math.round(x*255),0,255)).join(",")})`;
  return {
    name:"Canvas",
    load(mesh,ink){ scene=mesh;tint=ink;art=null;normalInk=null;artBounds=null; },
    texture(img,item,ref){
      if(!item.w||!item.h)return;
      const c=document.createElement("canvas");c.width=img.naturalWidth;c.height=img.naturalHeight;
      const context=c.getContext("2d",{willReadFrequently:true});context.drawImage(img,0,0);
      const texture={w:c.width,h:c.height,data:context.getImageData(0,0,c.width,c.height).data};
      art=texture;
      normalInk=ref.mask&&["native","visible","archive","frame","family-frame"].includes(ref.mode)?spriteNormals(texture,ref.mask):null;
      relief=item.category==="Terrain & water"?1.55:item.category==="Vegetation & resources"?.92:.79;
      artBounds=ref.mode==="frame"?[(ref.width-item.w)/2,ref.height,ref.width,ref.height]:[0,item.h,item.w,item.h];
    },
    draw(view){
      if(!scene)return;
      const w=canvas.width,h=canvas.height,f=frame(scene,view,w,h),lamp=view.lamp||[0,0,1];
      const at=p=>[w*(.5+dot(p,f.right)*f.x*.5),h*(.5-dot(p,f.up)*f.y*.5)];
      const start=p=>{ctx.beginPath();ctx.moveTo(...p);};
      const shape=(a,b,c)=>{start(a);ctx.lineTo(...b);ctx.lineTo(...c);ctx.closePath();};
      ctx.clearRect(0,0,w,h);
      if(view.grid) {
        const interval=Math.max(16/scene.radius,.04),z=scene.bottom;
        ctx.strokeStyle="rgba(179,206,201,.19)";ctx.lineWidth=1;
        for(let x=-1;x<1.001;x+=interval){
          start(at([x,-1,z]));ctx.lineTo(...at([x,1,z]));ctx.stroke();
          start(at([-1,x,z]));ctx.lineTo(...at([1,x,z]));ctx.stroke();
        }
      }
      const values=scene.facets, faces=[];
      for(let i=0;i<values.length;i+=18) {
        const a=values.subarray(i,i+3),b=values.subarray(i+6,i+9),c=values.subarray(i+12,i+15);
        const n=values.subarray(i+3,i+6);
        faces.push({a,b,c,n,z:dot(a,f.eye)+dot(b,f.eye)+dot(c,f.eye)});
      }
      if(view.shadow&&view.mode===0) {
        ctx.beginPath();
        for(const face of faces) {
          const shadow=p=>{
            const t=(scene.bottom-p[2])/(p[2]-lamp[2]||.001);
            return at([p[0]+(p[0]-lamp[0])*t,p[1]+(p[1]-lamp[1])*t,scene.bottom]);
          };
          const a=shadow(face.a),b=shadow(face.b),c=shadow(face.c);
          if((b[0]-a[0])*(c[1]-a[1])<(b[1]-a[1])*(c[0]-a[0]))[b[0],c[0],b[1],c[1]]=[c[0],b[0],c[1],b[1]];
          ctx.moveTo(...a);ctx.lineTo(...b);ctx.lineTo(...c);ctx.closePath();
        }
        ctx.fillStyle="rgba(7,10,11,.58)";ctx.fill();
      }
      faces.sort((a,b)=>a.z-b.z);
      for(const {a,b,c,n} of faces) {
        shape(at(a),at(b),at(c));
        const mid=a.map((v,i)=>(v+b[i]+c[i])/3),ray=sub(lamp,mid);
        let normal=Array.from(n),albedo=tint;
        if(artBounds&&dot(normal,[0,Math.SQRT1_2,Math.SQRT1_2])>.12){
          const raw=mid.map((v,i)=>v*scene.radius+scene.center[i]);
          const u=(raw[0]+artBounds[0])/artBounds[2],v=(artBounds[1]+raw[1]-raw[2])/artBounds[3];
          if(u>=0&&v>=0&&u<1&&v<1){
            const i=(Math.floor(v*art.h)*art.w+Math.floor(u*art.w))*4;
            if(view.paint&&art.data[i+3]>127)albedo=Array.from(art.data.slice(i,i+3),x=>x/255);
            if(view.normalDetail&&normalInk&&normalInk[i+3]>127){
              const dx=(normalInk[i]-128)/127,dy=(normalInk[i+1]-128)/127;
              if(normal[2]>.999)normal=unit([normal[0]+dx*relief,normal[1]+dy*relief,normal[2]]);
              else {
                const t=unit(cross([0,1,-1],normal)),b=cross(normal,t);
                normal=unit(normal.map((n,k)=>n+relief*(dx*t[k]+dy*b[k])));
              }
            }
          }
        }
        const d2=dot(ray,ray),fall=Math.max(0,1-d2/10.24);
        const lightness=.56+(.10+.94*Math.max(0,dot(normal,unit(ray))))*2.5*fall*fall/(1+d2/.85);
        const height=bound(((a[2]+b[2]+c[2])/3-scene.zMin)/Math.max(.001,scene.zMax-scene.zMin),0,1);
        ctx.fillStyle=color(view.mode===1?normal.map(x=>.5+.5*x):
          view.mode===2?[.20+.71*height,.37+.46*height,.53-.11*height]:albedo.map(c=>c*lightness*(view.mode===3?.55:1)+.03));
        ctx.fill();ctx.lineWidth=view.mode===3?.8:.52;ctx.strokeStyle=view.mode===3?"#bed5c4":ctx.fillStyle;ctx.stroke();
      }
    }
  };
}
