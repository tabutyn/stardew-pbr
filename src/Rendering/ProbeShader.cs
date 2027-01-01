namespace StardewPBR;

internal static partial class GpuShader
{
    // Each probe is attached to the baked world surface at a native art
    // coordinate. The stored height disambiguates vertically stacked floors.
    // These coordinates are independent of the current display camera.
    internal const string Sender=@"
uniform sampler2D cursorVisibility,fireField;
uniform vec3 firePatch;
uniform vec4 cursorPatch;
uniform sampler2D fixtures, sunDepth, cursorDepth, cursorPose;
uniform vec4 sourceShape;
uniform int stage, screensOn; // live screens and signage
uniform vec3 skyFill, solarBeam, solarDir, lampOrigin, lampGrid;
uniform vec3 sourceFlags; // sun bias, cursor tap count, cursor weight
uniform mat4 sunMatrix,movingMatrix;
uniform sampler2D movingSun;
uniform vec3 movingInfo;
uniform vec4 shadowSize;
uniform vec3 fixedDX,fixedDY,movingDX,movingDY;
uniform vec4 localGrid;
uniform vec3 atlas;

"+Lookup+Cube+ShadowFilter+WindowLight.Shader+SurfaceRadiometry.Transport+SurfaceVisibility+@"
vec3 pointAt(vec2 cell,float z) {
    vec2 art=cell*4.+2.5;
    return vec3(art.x,art.y+z,z);
}
// Illuminate the sending surface, using the world shadow maps already
// rendered for direct shading. Never include last frame's bounced light.
// Luminance-weighted direction toward the incident light. Converging
// sources sharpen the lobe, opposing lights broaden it. Fill has no axis.
float energy(vec3 rgb){return dot(rgb,vec3(.2126,.7152,.0722));}
// Filter occlusion after the comparison. Reproject each subtexel
// onto the same receiving plane, so a pitched floor cannot shadow itself.
vec3 directSun(sampler2D depths,mat4 projection,vec3 point,vec3 plane,vec3 dx,vec3 dy,vec2 size,float bias,float tinted) {
    if(bias<0.)return vec3(1.);
    vec3 p=(projection*vec4(point,1.)).xyz*.5+.5;
    if(any(lessThan(p.xy,vec2(0.))) || any(greaterThanEqual(p.xy,vec2(1.))))return vec3(1.);
    vec2 q=p.xy*size-.5;
    vec2 f=fract(q);
    vec2 slope=vec2(dot(plane,dx),dot(plane,dy));
    vec3 blocked=vec3(0.);
    for(int i=0;i<4;i++){
        vec2 off=vec2(mod(float(i),2.),floor(float(i)*.5));
        vec2 weight=mix(1.-f,f,off);
        vec4 stored=SAMPLE(depths,(floor(q)+off+.5)/size);
        blocked+=weight.x*weight.y*solarLoss(stored,p.z+dot(slope,off-f),bias,tinted);
    }
    return 1.-blocked;
}
vec3 directFilter;
vec3 environment(vec3 point,vec3 normal,vec3 geometric,inout vec3 incidentAxis,out float sunCosine) {
    sunCosine=0.;
    vec3 light=skyFill;
    directFilter=vec3(0.);
    float cosine=dot(normal,solarDir);
    float side=dot(geometric,solarDir);
    if(cosine>0. && side>0. && dot(solarBeam,solarBeam)>0.) {
        float opening=throughPane(point,false);
        if(opening>0.){
            vec3 plane=geometric/max(.1,side);
            vec3 clear=directSun(sunDepth,sunMatrix,point,plane,fixedDX,fixedDY,shadowSize.xy,sourceFlags.x,0.);
            if(dot(clear,clear)>0.)
                clear=min(clear,directSun(movingSun,movingMatrix,point,plane,movingDX,movingDY,shadowSize.zw,movingInfo.x,movingInfo.z));
            directFilter=cosine*opening*clear;
            sunCosine=energy(directFilter);
            vec3 sun=directFilter*solarBeam;
            light+=sun;
            incidentAxis+=solarDir*energy(sun);
        }
    }
    vec3 units=vec3(1.,1.,atlas.z);
    vec3 delta=(lampOrigin-point)*units;
    if(sourceFlags.y>0. && dot(delta,delta)<18000.) {
        float d2=dot(delta,delta);
        float fall=1.-d2/17689.;
        if(fall>0. && d2>=.0001 && dot(normal,delta)>0.) {
            vec3 transmission=vec3(1.);
            if(stage==3){
                transmission=finiteLight(cursorDepth,cursorPose,vec4(lampGrid,sourceShape.x),
                    vec4(lampGrid,sourceShape.y),vec3(0.,1.,sourceShape.z),delta,geometric,sourceShape.w,atlas.z);
            }else if(cursorPatch.z>0.) {
                vec2 cell=floor(vec2(point.x,point.y-point.z)*.25)-cursorPatch.xy;
                if(all(greaterThanEqual(cell,vec2(0.))) && all(lessThan(cell,cursorPatch.zw)))
                    transmission=SAMPLE(cursorVisibility,(cell+.5)/cursorPatch.zw).rgb;
            }else if(lampGrid.z>0.) {
                vec3 uv=cube(-delta+normal*(.12+sqrt(d2)/lampGrid.z),0.,lampGrid,normal);
                if(uv.z>SAMPLE(cursorDepth,uv.xy).r)transmission=vec3(0.);
            }
            if(underground!=0)transmission*=emissionProfile(point-lampOrigin,5.).rgb;
            float weight=dot(normal,delta)*inversesqrt(d2)*1.82*fall*sqrt(fall)/(1.+d2/3800.);
            vec3 lit=vec3(1.,.74,.43)*transmission*(weight*sourceFlags.z);
            incidentAxis+=delta*inversesqrt(d2)*energy(lit);
            light+=lit;
        }
    }
    return light;
}
// Illuminate an arbitrary triangle contact, including hidden faces. Only
// direct sources enter this pass. Exchange adds the last completed return.
vec3 shadeSender(vec3 point,vec3 n,vec3 geometric,vec4 pigment,float metal,float rough,
                 out vec3 distant,out vec4 lobe,out float sunCosine) {
    vec3 incidentAxis=vec3(0.);

    vec2 span=nearby(point);
    distant=vec3(0.);
    vec3 incident=vec3(0.),selfLight=vec3(0.);
    for(int i=0;i<int(span.y);i++) {
        float address=span.x+3.*float(i);
        vec4 source=entry(address);
        if(source.w==0. || source.w<0. && stage!=3)continue;
        vec3 ray=(source.xyz-point)*vec3(1.,1.,atlas.z);
        float d2=dot(ray,ray);
        float fall=1.-d2/(source.w*source.w);
        if(fall<=0. || d2<.0001)continue;
        // Room contacts return diffuse exitance only. A source behind
        // this side has no contribution, including its finite shadow test.
        // Cave profiles have grazing fill and self-emission of their own.
        if(stage==3 && underground==0 && dot(n,ray)<0.)continue;
        vec4 color=entry(address+1.);
        if(color.w>=0. && color.w==floor(pigment.w))continue;
        if(source.w<0.){
            // Transient pickup lights have a reach but no persistent cube.
            incident+=color.rgb*(fall*fall*max(0.,dot(n,normalize(ray)))/(1.+d2/520.));
            continue;
        }
        vec4 slots=entry(address+2.);
        if(stage==3 && slots.w==8.)continue; // integrated over the physical panel
        float slot=slots.x;
        bool fireSurface=stage==3 && slots.w<0.;
        if(fireSurface){
            color.rgb*=finiteLight(fixtures,poses,vec4(localGrid.xyz,slot),vec4(movingGrid,slots.y),
                vec3(1.,slots.z,movingInfo.y),ray,geometric,1.,atlas.z);
        }else if(slots.w<0.){
            vec2 halfGrid=floor(.5*vec2(firePatch.x,firePatch.y/firePatch.z));
            vec2 cell=floor(vec2(point.x,point.y-point.z)*.25)-
                floor(vec2(source.x,source.y-source.z)*.25)+halfGrid;
            cell.y+=(-1.-slots.w)*(firePatch.y/firePatch.z);
            color.rgb*=SAMPLE(fireField,(cell+.5)/firePatch.xy).rgb;
        }else if(slot>=0.) {
            vec3 test=cube(-ray+geometric*.2,slot,localGrid.xyz,geometric);
            if(test.z>SAMPLE(fixtures,test.xy).r)continue;
        }
        if(!fireSurface && movingGrid.z>0. && slots.y>=0.) {
            vec3 test=cube(-ray+geometric*.2,slots.y,movingGrid,geometric);
            color.rgb*=mix(vec3(1.),movingLight(SAMPLE(poses,test.xy),test.z,movingInfo.y),slots.z);
        }
        vec4 profile=underground!=0?emissionProfile(point-source.xyz,slots.w):vec4(1.,1.,1.,0.);
        vec3 direction=emittingDirection(ray,profile.w,atlas.z);
        float nl=mineCosine(geometric,direction,d2,atlas.z,slots.w);
        vec3 intensity=color.rgb*fixtureEnergy(fall,d2)*profile.rgb;
        // Actual contacts on the lit glass can send light even if their
        // albedo is dark. Never copy a projected glow onto the wall behind.
        if(underground!=0 && floor(slots.w)==2. && d2<64.)
            selfLight+=glassLight(sourceLocal(point-source.xyz,slots.w))*color.rgb*.23;
        distant+=intensity*(floorFill()+.94*nl)*smoothstep(28.,48.,sqrt(d2));
        float facing=mineCosine(n,direction,d2,atlas.z,slots.w);
        incident+=intensity*facing;
        incidentAxis+=direction*(energy(intensity)*facing);
    }
    // Separate direct-only exitance. No previous bounce can enter this pass.
    // Apply daylight adaptation to artificial lights exactly once.
    float adapt=mix(1.,.53,localGrid.w);
    incidentAxis*=adapt;
    incident=incident*adapt+environment(point,n,geometric,incidentAxis,sunCosine);
    // Store the first angular moment of the reflected lobe. Its length
    // carries both source coherence and gloss. Bare metal has no
    // diffuse component. Dielectrics return a small neutral highlight.
    vec3 axis=reflect(-incidentAxis,n)/max(.00001,energy(incident));
    lobe=vec4(axis*(1.-rough*rough),metal);
    // A native surface sends the same reflected linear energy to every
    // camera and the volume sweep. The small transport chart stores its
    // own coefficients for the uncalibrated projection.
    if(stage==3)return selfLight+reflectance(vec4(pigment.rgb,metal))*incident;
    pigment.rgb=mix(pigment.rgb,vec3(1.),.04*(1.-metal));
    return selfLight+pigment.rgb*min(incident,vec3(3.));
}
";
    internal const string Probe=Sender+@"
uniform sampler2D terrain, paint, outgoing, finishMap, mergedDirection;
uniform sampler2D frontSamples;
uniform vec3 frontSize,dirtyMin,dirtyMax;
uniform vec3 dirtyLamps[4],dirtyGrid;
uniform int dirtyCount;
uniform vec4 gel; // static and moving oblique depth ranges and world dimensions
// Short-range transmission through colored gel. Illuminate its center
// from the same shadowed sources, limit scattering to the non-transmitted
// fraction, and project the visible solid angle onto the local floor.
// No term reads the previous indirect solution or the camera.
vec3 gelReturn(vec3 p,vec3 n) {
    vec4 group=neighborhood(p);
    vec3 sum=vec3(0.);
    for(int j=0;j<int(group.w);j++) {
        float a=group.x+3.*group.y+2.*float(j);
        vec4 body=entry(a), filterData=entry(a+1.);
        vec3 ray=(body.xyz-p)*vec3(1.,1.,atlas.z);
        float d2=dot(ray,ray),r2=body.w*body.w;
        if(d2>=16.*r2 || d2<.001 || dot(n,ray)<=0. ||
           p.z>filterData.w+1.5 || p.z<filterData.w-4.)continue;
        bool blocked=false;
        float steps=ceil(length(ray.xy));
        for(float i=1.;i<steps;i+=1.) {
            vec3 q=mix(p,body.xyz,i/steps);
            vec2 projected=q.xy+vec2(.125,-.125)*q.z;
            if((gel.x>0. && (.5-SAMPLE(terrain,projected/(atlas.xy*4.)).r)*gel.x>q.z+1.) ||
               (gel.y>0. && (.5-SAMPLE(paint,projected/gel.zw).r)*gel.y>q.z+1.)) {
                blocked=true;break;
            }
        }
        if(blocked)continue;
        vec3 distant;vec4 lobe;float sun;
        vec3 up=vec3(0.,0.,1.);
        vec3 power=shadeSender(body.xyz,up,up,vec4(1.,1.,1.,-1.),0.,1.,distant,lobe,sun)/.96;
        vec3 tint=max(filterData.rgb-vec3(.065),vec3(0.))/.68;
        vec3 rho=min(vec3(1.)-filterData.rgb,.25*tint*tint);
        float angle=min(1.,r2/d2)*dot(n,ray)*inversesqrt(d2);
        sum+=power*rho*angle*(1.-smoothstep(9.,16.,d2/r2));
    }
    return sum;
}
void direct(vec2 cell) {
    vec2 uv=(cell+.5)/atlas.xy;
    vec4 info=SAMPLE(terrain,uv);
    vec4 pigment=SAMPLE(paint,uv);
    vec4 finish=SAMPLE(finishMap,uv);
    float metal=mod(finish.w,256.)/255.;
    float rough=mod(floor(finish.w/256.),256.)/255.;
    float mask=floor(finish.w/65536.);
    if(mask<0.) {
        MULT=vec4(0.);ADD=vec4(0.);SCATTER=vec4(0.);return;
    }
    vec3 n=dot(finish.xyz,info.xyz)>.5?finish.xyz:info.xyz;
    vec3 distant;
    vec4 lobe;
    float sunCosine;
    vec3 emitted=shadeSender(pointAt(cell,info.w),n,info.xyz,pigment,metal,rough,distant,lobe,sunCosine);
    // Measured emitting fractions of the 4x4 chart footprint. They
    // contribute once, before the directional march and room return.
    // Do not multiply emission by a reflected or glossy lobe.
    vec3 self=screensOn==0 || mask<=16.?vec3(0.):
        mask<=32.?vec3(.18,.36,.63)*((mask-16.)/16.):
        vec3(.047,.604,.710)*((mask-32.)/192.);
    lobe.xyz*=energy(emitted)/max(.0001,energy(emitted+self));
    emitted+=self;
    // Alpha zero marks a missing cell. Above one, retain precisely the
    // sun that cleared both the pane mask and the landscape shadow.
    MULT=vec4(distant,1.+sunCosine);
    ADD=vec4(emitted,fract(pigment.w));
    SCATTER=lobe;
}
void main() {
    vec2 cell=floor(gl_FragCoord.xy);
    if(stage==0){direct(cell);return;}
    if(stage==3) {
        ADD=vec4(0.);SCATTER=vec4(0.);
        // Keep opposite normals in separate runs. Adjacent floor pixels
        // can now reject an entire group of back-facing shadow tests.
        float site=mod(cell.x,1024.);
        bool back=cell.x>=1024.;
        if(site+cell.y*(frontSize.x/4.)>=frontSize.z){MULT=vec4(0.);return;}
        vec2 uv=(vec2(site*4.,cell.y)+.5)/frontSize.xy;
        vec4 p=SAMPLE(frontSamples,uv);
        if(dirtyCount>=0 && p.w!=0. &&
            (any(lessThan(p.xyz,dirtyMin)) || any(greaterThan(p.xyz,dirtyMax)))) {
            if(dirtyCount>4){
                vec2 tile=floor(p.xy/dirtyGrid.z);
                if(all(greaterThanEqual(tile,vec2(0.))) && all(lessThan(tile,dirtyGrid.xy)) &&
                   SAMPLE(finishMap,(tile+.5)/dirtyGrid.xy).r<.5)discard;
            }else{
                bool hit=false;
                for(int i=0;i<dirtyCount;i++){
                    vec3 d=dirtyLamps[i];
                    vec2 delta=p.xy-d.xy;
                    if(dot(delta,delta)<=d.z*d.z){hit=true;break;}
                }
                if(!hit)discard;
            }
        }
        vec4 dye=SAMPLE(frontSamples,uv+vec2(1./frontSize.x,0.));
        vec4 face=SAMPLE(frontSamples,uv+vec2(2./frontSize.x,0.));
        // A pose token never names a self-emitting static fixture.
        float owner=p.w<3.?-1.:SAMPLE(frontSamples,uv+vec2(3./frontSize.x,0.)).y;
        if(p.w==0.){MULT=vec4(0.);return;}
        if(p.w==3.){MULT=vec4(back?vec3(0.):dye.rgb,1.);return;}
        vec3 normal=detailNormal(face);
        if(back){face.xyz=-face.xyz;normal=-normal;}
        vec3 distant;vec4 lobe;float sun;
        // Flux and visibility are evaluated at the actual contact. Each
        // depth comparison already has its own receiver bias. Raising
        // this point a second time shortens grazing shadows on low rocks.
        vec3 origin=p.xyz;
        vec3 lit=shadeSender(origin,normal,face.xyz,vec4(dye.rgb,owner),dye.w,finishRoughness(face.w),distant,lobe,sun);
        // Place self-emission on the same sample seen by both observers.
        // A separate flame's direct light is already in the emitter list.
        if(screensOn!=0 && p.w>=8.) {
            if(p.w==8.)lit+=linearPaint(dye.rgb);
            if(p.w==9.)lit+=linearPaint(dye.rgb*.57+vec3(5.,9.,14.)/255.);
            if(p.w==10.) {
                float t=clamp((255.*(min(dye.g,dye.b)-dye.r)-96.)/80.,0.,1.);
                lit+=t*linearPaint(vec3(12.,154.,181.)/255.);
            }
        }
        if(gel.z>0. && p.w>=4. && face.z>.65)
            ADD=vec4(gelReturn(p.xyz,normal),1.);
        SCATTER=vec4(directFilter,1.);
        if(gel.z<=0.)ADD=vec4(directFilter,1.);
        MULT=vec4(lit,sun);return;
    }
    if(stage==2) {
        vec4 p=SAMPLE(frontSamples,(cell+.5)/frontSize.xy);
        if(p.w==0.){MULT=vec4(0.);return;}
        // The cutaway has the same unpainted inner surface as orbit.
        // Step a fraction inside, away from the receiver's own shadow.
        vec3 n=vec3(0.,-1.,0.);
        vec3 distant;vec4 lobe;float sun;
        vec3 lit=shadeSender(p.xyz+n*.55,n,n,vec4(vec3(128./255.),-1.),0.,1.,distant,lobe,sun);
        MULT=vec4(lit*p.w,p.y);
        return;
    }
    vec2 uv=(cell+.5)/atlas.xy;
    MULT=SAMPLE(outgoing,uv);
    ADD=SAMPLE(mergedDirection,uv);
}";
    internal const string Gather=@"
uniform sampler2D terrain, spread, closeBounce, incidentDirection;
uniform int cameraReady;
uniform int indirectPercent;
uniform vec3 chart;
uniform int inspectLight;
uniform vec3 volumePack,volumeCount,volumeLow,volumeSpan;
uniform vec4 volumeRegion;
uniform int previousGrid,gridRoom,volumeTerms;
uniform vec3 sliceReuse;
// The sweep interleaves levels. A fine slice cannot have been replaced
// before all coarser levels and every earlier fine slice were visited.
vec3 fieldTap(vec2 uv,float z) {
    vec3 current=SAMPLE(sentLight,uv).rgb;
    if(previousGrid==0)return current;
    float k=sliceReuse.z>0.?volumeCount.z-1.-z:z;
    float fade=max(volumePack.z,smoothstep(0.,sliceReuse.y+k,sliceReuse.x));
    if(fade>=1.)return current;
    return mix(SAMPLE(incidentDirection,uv).rgb,current,fade);
}
// The base response includes all distance bands. SH9 stores six signed
// axis evaluations and three mixed terms of the degree-two polynomial.
// Clamp to texel centers within a face and a Z slice before filtering.
vec2 volumeUV(float x,float y,float z) {
    return (vec2(mod(z,volumePack.x),floor(z/volumePack.x))+vec2(x,y))/volumePack.xy;
}
vec3 cubeContribution(vec3 point,vec3 normal) {
    vec3 q=clamp((point-volumeLow)/volumeSpan*vec3(volumeCount.xy,volumeCount.z-1.)-vec3(.5,.5,0.),vec3(0.),volumeCount-1.);
    vec2 uv=(q.xy+.5)/volumeCount.xy;
    float z=floor(q.z),total=0.;
    vec3 energy=vec3(0.);
    for(int i=0;i<volumeTerms;i++) {
        float a=i<2?normal.x:i<4?normal.y:normal.z;
        float signedAxis=a*(mod(float(i),2.)==0.?1.:-1.);
        float w=max(0.,signedAxis);
        w*=w;
        if(volumeTerms==9)w=i<6?.5*(a*a+signedAxis):
            i==6?normal.x*normal.y:i==7?normal.y*normal.z:normal.z*normal.x;
        if(w==0.)continue;
        float x=(float(i)+uv.x)/float(volumeTerms);
        vec2 a0=volumeUV(x,uv.y,z);
        vec2 b=volumeUV(x,uv.y,min(z+1.,volumeCount.z-1.));
        energy+=w*mix(fieldTap(a0,z),fieldTap(b,min(z+1.,volumeCount.z-1.)),fract(q.z));
        if(i<6)total+=w;
    }
    return max(vec3(0.),energy/max(.001,total));
}
void gatherLight(vec3 point,vec3 face,out vec3 wide,out vec3 bounce,out float weight,out vec4 moment,out float cover) {
    moment=vec4(0.);
    wide=vec3(0.);bounce=vec3(0.);weight=0.;cover=0.;
    float coverage=0.;
    vec2 grid=(vec2(point.x,point.y-point.z)-2.5)*.25;
    vec2 base=floor(grid),f=fract(grid);
    for(int j=0;j<4;j++) {
        vec2 corner=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 cell=base+corner;
        if(any(lessThan(cell,vec2(0.))) || any(greaterThanEqual(cell,chart.xy)))continue;
        vec2 uv=(cell+.5)/chart.xy;
        vec4 sampleFace=SAMPLE(terrain,uv);
        if(dot(sampleFace.xyz,face)<.94)continue;
        float dz=sampleFace.w-point.z;
        // A vertical wall changes Z every row. Test distance to the
        // receiving plane so adjacent taps on that wall still blend.
        vec2 d=(cell-grid)*4.;
        if(abs(dot(face,vec3(d.x,d.y+dz,dz*params.x)))>1.5)continue;
        vec2 w=mix(1.-f,f,corner);
        float a=w.x*w.y;
        vec4 fieldLight=SAMPLE(spread,uv);
        wide+=a*fieldLight.rgb;
        weight+=a*min(1.,fieldLight.a);
        coverage+=a;
        vec4 incoming=cameraReady==0?SAMPLE(closeBounce,uv):vec4(0.);
        bounce+=a*incoming.rgb;
        cover+=a*incoming.a;
        if(volumeCount.x==0. || previousGrid==0)moment+=a*SAMPLE(incidentDirection,uv);
    }
    // Incompatible taps carry no estimate. A valid occluded (black)
    // sample still counts. Fade to zero when only a sliver is supported.
    cover/=max(.0001,coverage);
    bounce/=max(.25,coverage);
    moment/=max(.25,coverage);
}
// A moving, short-range return after the static radiance cascade. Read
// both the local source and merged incident field under the current pose.
// Never write moving color to a cached probe or the direct-light table.
uniform sampler2D scatterDepth;
uniform vec4 scatterView;
vec3 slimeReturn(vec3 point,vec3 plane,vec4 group,inout vec4 moment) {
    vec3 sum=vec3(0.);
    for(int j=0;j<int(group.w);j++) {
        float address=group.x+3.*group.y+2.*float(j);
        vec4 body=entry(address),filtering=entry(address+1.);
        vec3 ray=body.xyz-point;
        ray.z*=params.x;
        float d2=dot(ray,ray);
        float radius=body.w;
        // Contact colour belongs to the supporting ground. A wall top
        // can face a raised gel body but is a separate surface.
        if(d2>=16.*radius*radius || dot(plane,ray)<=0. || plane.z<.65 ||
            point.z>filtering.w+1.5 || point.z<filtering.w-4.)continue;
        vec2 anchor=(body.xy-vec2(0.,filtering.w)-2.5)*.25;
        vec2 base=floor(anchor),f=fract(anchor);
        vec3 light=vec3(0.);
        for(int k=0;k<4;k++) {
            vec2 corner=vec2(mod(float(k),2.),floor(float(k)*.5));
            vec2 c=base+corner;
            if(any(lessThan(c,vec2(0.))) || any(greaterThanEqual(c,chart.xy)))continue;
            vec2 uv=(c+.5)/chart.xy;
            vec4 face=SAMPLE(terrain,uv);
            if(abs(face.w-filtering.w)>4. || face.z<.5)continue;
            vec2 w=mix(1.-f,f,corner);
            // Unit 14 holds directional lobes once the volume is published.
            vec3 indirect=volumeCount.x>0.?cubeContribution(vec3(body.xy,filtering.w+.3),vec3(0.,0.,1.)):SAMPLE(sentLight,uv).rgb;
            light+=(indirect+(cameraReady==0?SAMPLE(closeBounce,uv).rgb:vec3(0.)))*w.x*w.y;
        }
        // A four-pixel probe can miss a thin wall. Trace in world space
        // against the same tilted depth views as ceiling and pose shadows.
        bool detailed=scatterView.z>0. || scatterView.w>0.;
        float steps=ceil(length(ray.xy)*(detailed?1.:.25));
        for(float i=1.;i<steps;i+=1.) {
            vec3 p=mix(point,body.xyz,i/steps);
            vec2 uv=(p.xy-vec2(0.,filtering.w))/(4.*chart.xy);
            if(SAMPLE(terrain,uv).w>p.z+1.5){light=vec3(0.);break;}
            if(detailed) {
                vec2 projected=p.xy+vec2(.125,-.125)*p.z;
                // Only the ceiling image is padded to whole probe cells.
                if((scatterView.w>0. && (.5-SAMPLE(sunA,projected/(chart.xy*4.)).r)*scatterView.w>p.z+1.) ||
                   (scatterView.z>0. && (.5-SAMPLE(scatterDepth,projected/scatterView.xy).r)*scatterView.z>p.z+1.)) {
                    light=vec3(0.);break;
                }
            }
        }
        vec3 tint=max(filtering.rgb-vec3(.065),vec3(0.))/.68;
        vec3 dir=ray*inversesqrt(max(.01,d2));
        float range=d2/(radius*radius);
        float transfer=(1.-smoothstep(1.,16.,range))/(1.+.45*range);
        vec3 color=light*tint*tint*(1.85*transfer*max(.0,dot(dir,plane)));
        sum+=color;
        moment+=vec4(dir,1.)*dot(color,vec3(.2126,.7152,.0722));
    }
    return sum;
}
// RGB is already integrated against the receiving plane. Correct for the
// actual pixel normal, then evaluate a rough reflection of the incoming
// direction toward this camera. Incoherent light stays broad.
vec3 receiveLight(vec3 rgb,vec4 moment,vec3 plane,vec3 n,float metal,float rough) {
    vec3 axis=moment.xyz/max(.00001,moment.w);
    float coherence=min(1.,length(axis));
    vec3 l=axis/max(.0001,coherence);
    float nl=dot(n,l);
    float diffuse=clamp(1.+(nl-dot(plane,l))/max(.3,dot(plane,l)),0.,1.75);
    float strength=coherence*(1.-rough*rough);
    float alignment=clamp(dot(reflect(-l,n),eye),0.,1.);
    float k=1.+15.*strength*strength;
    float reflected=mix(1.,(1.+.5*k)*pow(alignment,k),strength);
    float finish=mix(.04,1.,metal);
    return rgb*mix(1.,diffuse,coherence)*mix(1.,reflected,finish);
}";
}
