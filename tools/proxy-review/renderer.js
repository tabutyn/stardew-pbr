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
uniform sampler2D depthMap, artMap;
uniform vec3 rawCenter;
uniform vec4 artBounds;
uniform float rawRadius;
uniform bool hasArt;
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
  let scene, shade, artBounds=null;
  let shadowKey="";
  return {
    name:"WebGL",
    load(mesh,tint) {
      scene=mesh;shade=tint;shadowKey="";artBounds=null;
      upload(buffers.surface,mesh.facets);upload(buffers.edge,mesh.wire);
      const z=scene.bottom,r=1.45;
      upload(buffers.floor,new Float32Array([-r,-r,z,0,0,1,r,-r,z,0,0,1,r,r,z,0,0,1,-r,-r,z,0,0,1,r,r,z,0,0,1,-r,r,z,0,0,1]));
    },
    texture(img,item,ref) {
      if(!item.w||!item.h)return;
      gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,artTexture);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,img);
      artBounds=ref.mode==="frame"?[(ref.width-item.w)/2,ref.height,ref.width,ref.height]:
        [0,item.h,item.w,item.h];
    },
    draw(view) {
      if(!scene)return;
      const w=canvas.width,h=canvas.height;
      const f=frame(scene,view,w,h), light=basis(view.lightDir,view.lightElev);
      const useShadow=canShadow && view.shadow && view.mode===0;
      const key=`${view.lightDir},${view.lightElev},${view.lightDistance}`;
      const lamp=light.eye.map(v=>v*view.lightDistance);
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
  let scene,tint;
  const color=rgb=>`rgb(${rgb.map(x=>bound(Math.round(x*255),0,255)).join(",")})`;
  return {
    name:"Canvas",
    load(mesh,ink){ scene=mesh;tint=ink; },
    draw(view){
      if(!scene)return;
      const w=canvas.width,h=canvas.height,f=frame(scene,view,w,h),light=basis(view.lightDir,view.lightElev).eye;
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
            const lamp=light.map(v=>v*view.lightDistance);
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
        const mid=a.map((v,i)=>(v+b[i]+c[i])/3),ray=sub(light.map(v=>v*view.lightDistance),mid);
        const d2=dot(ray,ray),fall=Math.max(0,1-d2/10.24);
        const lightness=.56+(.10+.94*Math.max(0,dot(n,unit(ray))))*2.5*fall*fall/(1+d2/.85);
        const height=bound(((a[2]+b[2]+c[2])/3-scene.zMin)/Math.max(.001,scene.zMax-scene.zMin),0,1);
        ctx.fillStyle=color(view.mode===1?Array.from(n,x=>.5+.5*x):
          view.mode===2?[.20+.71*height,.37+.46*height,.53-.11*height]:tint.map(c=>c*lightness*(view.mode===3?.55:1)+.03));
        ctx.fill();ctx.lineWidth=view.mode===3?.8:.52;ctx.strokeStyle=view.mode===3?"#bed5c4":ctx.fillStyle;ctx.stroke();
      }
    }
  };
}
