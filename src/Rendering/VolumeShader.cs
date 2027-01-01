namespace StardewPBR;

internal static class VolumeShader
{
    // Six cube faces ordered east, west, south, north, up, down. XY is
    // north-up in the top views. Z is stored in map units, rays are physical.
    internal static readonly string Pass=ReceiverTag.Shader+SurfaceRadiometry.Transport+@"
uniform sampler2D livePaint,liveLight,panelIrradiance,panelDirection;
uniform vec3 liveSize,linkGrid;
// Separate histories for the base and refined grids. Masks contain
// visibility only. Coefficients, support and interpolation stay live.
vec2 masks;
uniform sampler2D solids, holes, previous, yard, part, farther;
uniform vec4 activeRect, lastRect, nodeRect, phase, retainReturn;
uniform vec3 packing, brick, siteInfo, baseShift;
uniform vec3 low, extent, positiveSkip, negativeSkip, fine, grid, parentGrid, skyRGB, groundRGB, ambientRGB;
uniform vec4 cells, faceGrid, sourceSize, farm, walls, params, sheets, band, picked;
uniform int stage;
uniform int terms,lastGather;
uniform sampler2D localHistory,localTable;
uniform vec3 blockOrigin,blockCorner,pitch,detail,directory,updated,retired;
uniform int newBlock;
uniform vec3 cameraEye,panelRGB,incidentSun;
uniform vec4 incidentDirection;
uniform sampler2D sunContact;
uniform vec4 panelInfo,transport;
uniform vec3 panelMin,panelMax,exchangeMin,exchangeMax;
uniform vec3 roomRows,panelCache,panelBoxes[16],rayLayout,jobLayout;
uniform sampler2D gelReturn,priorReturn;
uniform vec3 priorWeight;
uniform int hasGel;
// Stage 3 writes 1024 fronts followed by 1024 backs. Only its
// attachments use this layout. Published sites stay in facing pairs.
vec2 senderUV(vec2 uv) {
    float x=floor(uv.x*2048.);
    return vec2((floor(.5*x)+1024.*mod(x,2.)+.5)/2048.,uv.y);
}
vec3 secondary(vec2 uv) {
    vec3 skyAndBounce=SAMPLE(farther,uv).rgb;
    if(priorWeight.x>0.)skyAndBounce=mix(skyAndBounce,SAMPLE(priorReturn,uv).rgb,priorWeight.x);
    return hasGel!=0?skyAndBounce+transport.x*SAMPLE(gelReturn,senderUV(uv)).rgb:skyAndBounce;
}
uniform int panelActive,actorRows;
uniform vec4 cameraSize;
vec3 faceRay(float side,vec2 p) {
    if(side<.5)return vec3(1.,p.x,-p.y);
    if(side<1.5)return vec3(-1.,-p.x,-p.y);
    if(side<2.5)return vec3(-p.x,1.,-p.y);
    if(side<3.5)return vec3(p.x,-1.,-p.y);
    return side<4.5?vec3(p.x,-p.y,1.):vec3(p.x,p.y,-1.);
}
float table(float i) {
    return SAMPLE(solids,(vec2(mod(i,2048.),floor(i/2048.))+.5)/sourceSize.zw).r;
}
float occupied(vec3 cell,bool actors) {
    if(brick.z<.5)return table(cell.x+cells.x*(cell.y+cells.y*cell.z));
    vec3 b=floor(cell*.125);
    float address=b.x+brick.x*(b.y+brick.y*b.z);
    vec3 j=mod(cell,8.);
    float page;
    if(actors && actorRows>0){
        vec2 node=SAMPLE(gelReturn,(vec2(mod(address,1024.),floor(address/1024.))+.5)/vec2(1024.,float(actorRows))).xy;
        if(node.y==0.)return -8.;
        float child=dot(step(vec3(4.),j),vec3(1.,2.,4.));
        if(mod(floor(node.y/exp2(child)),2.)<.5)return -4.;
        page=node.x;
    }else page=table(address);
    if(page==0.)return -8.;
    vec2 pixel=vec2(mod(page,4.)*512.+j.x+8.*j.y+64.*j.z,floor(page*.25));
    return SAMPLE(solids,(pixel+.5)/sourceSize.zw).r;
}
vec2 siteAt(float id){return vec2(mod(id,1024.),floor(id/1024.));}
vec4 recordAt(vec2 s,float k){
    return SAMPLE(livePaint,(s*vec2(4.,1.)+vec2(.5+k,.5))/vec2(4096.,liveSize.y));
}
bool insideRect(vec2 p,vec4 r){return all(greaterThanEqual(p,r.xy)) && all(lessThan(p,r.zw));}
vec3 offsetAt(int i) {return mod(floor(float(i)/vec3(1.,2.,4.)),2.);}
// Normalized physical rays report distance. Reprojected connectors
// are parameterized from zero to one between exact endpoints.
vec4 intervalHit(vec3 start,vec3 ray,float stop,vec2 clip);
vec4 trace(vec3 start,vec3 ray,float stop) {
    return intervalHit(start,ray,stop,vec2(0.,1.e10));
}
vec4 intervalHit(vec3 start,vec3 ray,float stop,vec2 clip) {
    // Endpoint slices coincide with the floor and ceiling. Sample from
    // the room side so a downward ray can see the floor at distance zero.
    if(start.z==low.z && ray.z<0.)start.z+=.00025;
    vec3 bounds=mix(low,low+extent,step(vec3(0.),ray));
    vec3 ends=(bounds-start)/mix(ray,vec3(1.),step(abs(ray),vec3(.000001)));
    ends=mix(ends,vec3(1.e10),step(abs(ray),vec3(.000001)));
    float last=min(ends.x,min(ends.y,ends.z));
    float cut=last+1.,paneInset=0.,anchor=0.;
    // The actual transmission mask wins over the voxel edge at either wall.
    for(int i=0;i<int(params.z);i++) {
        float row=(float(i)+.5)/params.z;
        vec4 pane=SAMPLE(holes,vec2(.5/513.,row));
        if(ray.y*pane.w<=0.)continue;
        float t=(pane.y-start.y)/ray.y;
        if(t<=0. || t>=cut)continue;
        vec3 at=start+t*ray;
        vec2 uv=floor(vec2(at.x-pane.x,pane.z-at.z));
        if(any(lessThan(uv,vec2(0.))) || uv.x>=16. || uv.y>=32.)continue;
        if(SAMPLE(holes,vec2((1.5+uv.x+16.*uv.y)/513.,row)).r<=.5)continue;
        cut=t;paneInset=abs(pane.w)-1.;anchor=pane.y;
    }
    // Intersect the occupied height range before stepping bricks. The
    // cutout ceiling and the sky are analytical endpoints, outside it.
    float horiz=step(abs(ray.z),.000001);
    float dz=mix(ray.z,1.,horiz);
    vec2 slab=(low.z+siteInfo.yz-start.z)/dz;
    float entry=horiz>.5?0.:max(0.,min(slab.x,slab.y)-.001/abs(dz));
    float leave=horiz>.5?(start.z>=low.z+siteInfo.y && start.z<=low.z+siteInfo.z?last:-1.):max(slab.x,slab.y)+.001/abs(dz);
    float until=min(min(stop,cut),min(leave,last));
    entry=max(entry,clip.x);
    until=min(until,clip.y);
    vec3 at=(start+entry*ray-low)/cells.w;
    vec3 cell=min(cells.xyz-1.,floor(at)),delta=cells.w/max(abs(ray),vec3(.0000001));
    vec3 edge=entry+mix(at-cell,cell+1.-at,step(vec3(0.),ray))*delta;
    // Both clipped and whole panel segments must reach the same voxel
    // boundary. Derive crossing times from the original origin instead
    // of summing a different sequence of steps through empty bricks.
    bool panelTrace=stage<0 || stage==8;
    vec3 firstEdge=step(vec3(0.),ray)-(start-low)/cells.w;
    vec3 signedDelta=sign(ray)*delta;
    if(panelTrace)edge=mix((cell+firstEdge)*signedDelta,vec3(1.e10),step(abs(ray),vec3(.0000001)));
    float t=entry;
    float epsilon=.0005/max(.0001,max(abs(ray.x),max(abs(ray.y),abs(ray.z))));
    // A diagonal can cross each X, Y and Z plane. A fixed 1920-step
    // budget silently truncated rays on large maps.
    int steps=int(cells.x+cells.y+cells.z)+3;
    for(int i=0;i<steps;i++) {
        if(t>=until || any(lessThan(cell,vec3(0.))) || any(greaterThanEqual(cell,cells.xyz)))break;
        float material=occupied(cell,stage==-2 && clip.y<=1.);
        if(material<0.) {
            // Jump exactly to the first face of a known-empty 8^3 brick.
            // Only integer voxel crossings advance the ray. A ray starting
            // on a negative-facing boundary must enter the previous brick.
            float width=-material;
            vec3 within=mod(cell,width);
            vec3 remaining=mix(within,width-1.-within,step(vec3(0.),ray));
            vec3 exitT=edge+remaining*delta;
            t=min(exitT.x,min(exitT.y,exitT.z));
            vec3 crossed=clamp(floor((t-edge)/delta)+1.,vec3(0.),remaining);
            crossed=mix(crossed,remaining+1.,step(exitT,vec3(t)));
            cell+=sign(ray)*crossed;
            if(panelTrace)edge=mix((cell+firstEdge)*signedDelta,vec3(1.e10),step(abs(ray),vec3(.0000001)));
            else edge+=crossed*delta;
            continue;
        }
        if(material>0.) {
            vec3 hit=start+t*ray;
            if(cut<=last && abs(hit.y-anchor)<=paneInset+1.1)break;
            // Select the facing side of the closest patch in this pixel.
            // A floor and the feet above it may occupy the very same cell.
            float best=1.e30;
            vec2 found=vec2(-1.);
            for(int j=0;j<16 && material>0.;j++){
                vec2 s=siteAt(material-1.);
                vec4 rec=recordAt(s,0.);
                vec3 n=recordAt(s,2.).xyz*vec3(1.,1.,params.x);
                float d=dot(ray,n);
                float dt=dot(rec.xyz-start,n)/(abs(d)>.000001?d:1.);
                float end=min(stop,min(edge.x,min(edge.y,edge.z)));
                bool fixedOnly=stage==-1 || stage==-3;
                if((!fixedOnly || material<=roomRows.z || recordAt(s,3.).w< -1.) &&
                    (clip.y>1. || rec.w<2.5) && (rec.w!=8. || stage==5) &&
                    abs(d)>.000001 && dt>=t-epsilon && dt<best && dt<=end+epsilon &&
                    !(rec.w==4. && d>0. && dt<epsilon)) {
#ifdef PANEL_QUERY
                    // All accepted contacts are opaque to a panel. We don't
                    // need the nearest one or its material for visibility.
                    return vec4(0.,0.,-5000.,0.);
#endif
                    best=dt;
                    found=vec2(2.*s.x+(d>0.?1.:0.),s.y);
                }
                material=recordAt(s,3.).x;
            }
            if(found.x>=0.)return vec4(found,-5000.,max(.00001,best));
        }
        t=min(edge.x,min(edge.y,edge.z));
        vec3 stepAxis=step(edge,vec3(t));
        cell+=sign(ray)*stepAxis;
        if(panelTrace)edge=mix((cell+firstEdge)*signedDelta,vec3(1.e10),step(abs(ray),vec3(.0000001)));
        else edge+=stepAxis*delta;
    }
    if(cut<=last && cut<=stop) {
        if(ray.z>=-.000001)return vec4(0.,0.,-3000.,cut);
        float depth=max(cut,-start.z/ray.z);
        vec2 p=start.xy+depth*ray.xy;
        if(walls.y>0.)p.y+=(ray.y>0.?walls.y:walls.x)-anchor-farm.y;
        return vec4((p+farm.xy)*farm.zw,-2000.,depth);
    }
    if(last>stop)return vec4(0.);
    if(siteInfo.x>=0. && ends.z<=last+.001 && ray.z>0.){
        vec2 pt=floor(start.xy+last*ray.xy);
        if(insideRect(pt,activeRect)){
            vec2 q=pt-activeRect.xy;
            vec2 s=siteAt(siteInfo.x+q.x+q.y*(activeRect.z-activeRect.x));
            return vec4(2.*s.x,s.y,-5000.,max(.00001,last));
        }
    }
    if(params.y<.5 && ray.z>0.)return vec4(0.,0.,-4000.,max(.00001,last));
    return vec4(0.);
}
// The previous completed field stores irradiance facing each of the
// six cardinal directions. The surface normal selects the reflecting side.
vec2 historyUV(vec2 p,float z) {
    return (vec2(mod(z,packing.x),floor(z/packing.x))+p)/packing.xy;
}
// Store a conservative half-pitch of geometric clearance alongside
// each irradiance sample. Two close points under different lips may see
// each other horizontally, but they do not share the same hemisphere.
float rangeOfSupport() {
    vec3 p=extent*vec3(1.,1.,params.x)/vec3(fine.xy,fine.z-1.);
    return .5*max(p.x,max(p.y,p.z));
}
float clearance(vec3 pt,vec3 axis) {
    float reach=rangeOfSupport();
    vec4 contact=trace(pt,axis*vec3(1.,1.,1./params.x),reach);
    return contact.w>0. && (contact.z>=0. || contact.z< -4500.)?min(1.,contact.w/reach):1.;
}
// Gather incident light at the oriented surface. The previous complete
// generation stays fixed until all planes have finished.
// Each coefficient has a signed RGB value. The six cardinal evaluations
// encode DC, the three linear terms and the two diagonal quadratics.
// The last three slots store the xy, yz and zx terms of diffuse SH9.
vec4 fieldSample(float slot,vec3 index,float term) {
    if(slot<0.) {
        vec2 uv=(index.xy+.5)/fine.xy;
        return SAMPLE(previous,historyUV(vec2((uv.x+term)/float(terms),uv.y),index.z));
    }
    float n=detail.x;
    return SAMPLE(localHistory,(vec2(term*n+index.x,slot*n*n+index.z*n+index.y)+.5)/vec2(9.*n,detail.y*n*n));
}
vec3 keyAt(vec3 pt){return floor((pt-blockOrigin)/(pitch*8.));}
float lookup(vec3 key) {
    vec3 q=mod(key,vec3(directory.xx,directory.z));
    vec4 entry=SAMPLE(localTable,(vec2(q.x,q.y+directory.x*q.z)+.5)/directory.xy);
    return all(equal(entry.xyz,key))?entry.w-1.:-1.;
}
vec3 gatherField(vec3 pt,vec3 face,vec3 n,float slot,out float contributors) {
    contributors=-1.;
    bool refined=slot>=0.;
    vec4 rect=refined?activeRect:lastRect;
    vec2 owner=min(pt.xy,low.xy+extent.xy-vec2(.001));
    if(transport.w>.5 || (!refined && params.w<.5) || !insideRect(owner,rect))
        return ambientRGB*clamp(.5+.5*n.z,0.,1.);
    vec3 dims=refined?vec3(detail.x):fine;
    vec3 stepSize=refined?pitch:extent/vec3(fine.xy,fine.z-1.);
    vec3 first=refined?blockOrigin+(keyAt(pt)*8.-1.)*pitch:
        low+baseShift+vec3(.5,.5,0.)*stepSize;
    vec3 uvw=vec3(1.,1.,params.x);
    vec3 normal=face/uvw;
    vec3 start=pt+normal*.3;
    vec3 pos=clamp((start-first)/stepSize,vec3(0.),dims-1.);
    vec3 total=vec3(0.);
    float weight=0.,eligible=0.,passed=0.,room=-1.;
    contributors=0.;
    // A thin receiver can have all eight local corners behind its own
    // front face. Expand the tent by a cell only if every local link failed.
    // Every alternate link is also tested from the actual surface, never
    // from a displaced search point. No axis extrapolation through walls.
    float saved=refined?masks.y:masks.x;
    float visibleMask=0.;
    bool cacheable=true;
    for(int ring=0;ring<2;ring++) {
        if(ring>0) {
            if(weight>0. || any(lessThan(start,low)) || any(greaterThan(start,low+extent)))break;
            eligible=0.;
        }
        vec3 base=ring==0?floor(pos):floor(pos+.5)-1.;
        int count=ring==0?8:27;
        for(int i=0;i<count;i++){
            vec3 o=ring==0?offsetAt(i):mod(floor(float(i)/vec3(1.,3.,9.)),3.);
            vec3 ind=base+o;
            if(ring>0 && (any(lessThan(ind,vec3(0.))) || any(greaterThanEqual(ind,dims))))continue;
            vec3 w=1.-abs(ind-pos)*(ring==0?1.:.66666667);
            float k=w.x*w.y*w.z;
            if(k<=.000001)continue;
            vec3 end=first+ind*stepSize;
            if(refined && (end.z<low.z || end.z>low.z+extent.z))continue;
            vec3 ray=end-start;
            if(dot((end-pt)*uvw,face)<-.001)continue;
            if(!insideRect(end.xy,rect)){if(ring==0)cacheable=false;continue;}
            eligible+=k;
            // The final point may lie on the emitting patch itself.
            float bit=exp2(float(i));
            if(ring==0 && saved>=0.){
                if(mod(floor(saved/bit),2.)<.5)continue;
            } else if(length(ray)>.35 && trace(start,ray,.995).w>0.)continue;
            if(ring==0)visibleMask+=bit;
            vec3 color=vec3(0.);
            passed+=k;contributors+=1.;
            for(int j=0;j<3;j++){
                float a=j==0?n.x:j==1?n.y:n.z;
                if(abs(a)>.0001){
                    float side=2.*float(j)+(a<0.?1.:0.);
                    vec4 sampleLight=fieldSample(slot,ind,side);
                    color+=a*a*sampleLight.rgb;
                    // The odd part of a cosine convolution is exactly linear
                    // in the normal. Reconstruct it from the two actual
                    // hemispheres. Only the even part uses squared weights.
                    if(abs(a)<.99999){
                        float other=2.*float(j)+(a<0.?0.:1.);
                        vec3 opposite=fieldSample(slot,ind,other).rgb;
                        color+=.5*(abs(a)-a*a)*(sampleLight.rgb-opposite);
                    }
                    if(abs(a)>.8){
                        if(room<0.)room=clearance(start,faceRay(side,vec2(0.)));
                        float gap=room-sampleLight.w;
                        k*=max(.025,exp(-6.*gap*gap));
                    }
                }
            }
            if(terms==9){
                vec3 mixed=n*n.yzx;
                if(abs(mixed.x)>.00001)color+=mixed.x*fieldSample(slot,ind,6.).rgb;
                if(abs(mixed.y)>.00001)color+=mixed.y*fieldSample(slot,ind,7.).rgb;
                if(abs(mixed.z)>.00001)color+=mixed.z*fieldSample(slot,ind,8.).rgb;
            }
            weight+=k;total+=k*max(vec3(0.),color);
        }
    }
    if(cacheable){
        if(refined)masks.y=visibleMask;else masks.x=visibleMask;
    }
    // Rejected interpolation nodes are not extra occluders. The
    // default already includes visibility along every path. Only
    // deliberate exaggeration above the stock 200% adds contact contrast.
    float visible=clamp(passed/max(.000001,eligible),0.,1.);
    return total/max(.000001,weight)*pow(max(1.e-6,visible),.5*max(0.,transport.z-2.));
}

vec3 gatherSurface(vec3 pt,vec3 face,vec3 n,out float contributors) {
    float slot=-1.;
    if(terms==9)slot=lookup(keyAt(pt));
    vec3 localValue=vec3(0.);
    float w=0.;
    contributors=0.;
    // One copy of the visibility walker. Only an open seam or a failed
    // local visibility test needs a second evaluation.
    for(int pass=0;pass<2;pass++){
        float taps;
        vec3 light=gatherField(pt,face,n,slot,taps);
        if(slot<0.){
            if(w==0.)contributors=taps;
            return mix(light,localValue,w);
        }
        slot=-1.;
        if(taps<=0.)continue;
        localValue=light;contributors=taps;w=1.;
        vec3 key=keyAt(pt);
        vec3 at=(pt-blockOrigin)/pitch-key*8.;
        for(int axis=0;axis<3;axis++){
            vec3 v=faceRay(float(axis)*2.,vec2(0.));
            float f=dot(v,at);
            float d=min(f,8.-f);
            vec3 stepDir=f<4.?-v:v;
            vec3 beyond=pt+stepDir*(d+.01)*pitch;
            if(d<1. && all(greaterThanEqual(beyond,low)) && all(lessThan(beyond,low+extent))
                && lookup(key+stepDir)<0.)w*=smoothstep(0.,1.,d);
        }
        if(w>=.9999)break;
    }
    return localValue;
}
// Area preserving parameterization. Integrate directly over the emitting
// region, without losing all samples on a thin strip or ring.
vec2 panelUV(int i,float count) {
    float a=(float(i)+.5)/count;
    float b=fract((float(i)-.5*(count-1.))*.61803399+.5);
    if(panelInfo.z>2.5) {
        float radius=sqrt(mix(.41*.41,.77*.77,a));
        return .5*radius*vec2(cos(b*6.2831853),sin(b*6.2831853));
    }
    vec2 p=vec2(a,b)-.5;
    if(panelInfo.z>1.5)p.y=sign(p.y)*.06+p.y*.36;
    else if(panelInfo.z>.5)p.y*=.22;
    return p;
}
// Bound the cone from this receiver to each panel over the complete
// height interval of the moving caster. A miss preserves both cached outputs.
bool affectedPanel(vec3 site) {
    if(panelMin.x>panelMax.x)return true;
    if(site.z>panelMax.z)return false;
    vec2 t=clamp((vec2(panelMin.z,panelMax.z)-site.z)/(panelInfo.y-site.z),0.,1.);
    int begin=stage==-1?int(panelCache.z):0;
    int end=stage==-1?begin+1:int(panelInfo.x);
    for(int k=begin;k<end;k++) {
        vec4 panel=SAMPLE(part,vec2(.5,(float(k)+.5)/panelInfo.x));
        // At height u the panel covers site.xy + u*(delta +/- halfSize).
        // Both axes must overlap the swept caster at the SAME height.
        // Four linear inequalities clip the valid interval. Retain any
        // nearly parallel side rather than risk rejecting a grazing ray.
        vec2 delta=panel.xy-site.xy;
        vec4 slope=vec4(delta,-delta)-.5*panel.z;
        vec4 limit=vec4(panelMax.xy-site.xy,site.xy-panelMin.xy)+.001;
        if(any(greaterThan(min(slope*t.x,slope*t.y),limit)))continue;
        vec4 hit=limit/mix(vec4(1.),slope,step(vec4(.0001),abs(slope)));
        vec4 lo=mix(vec4(t.x),hit,step(vec4(.0001),-slope));
        vec4 hi=mix(vec4(t.y),hit,step(vec4(.0001),slope));
        float first=max(t.x,max(max(lo.x,lo.y),max(lo.z,lo.w)));
        float last=min(t.y,min(min(hi.x,hi.y),min(hi.z,hi.w)));
        if(first<=last+.00001)return true;
    }
    return false;
}
// Conservative segment / box test. The padding covers the face bias,
// voxel edges and parallel axes. Only potential hits need a live ray.
vec2 movingRange(vec3 origin,vec3 d) {
    vec2 span=vec2(1.,0.);
    vec3 inverseRay=1./mix(d,vec3(.00001),step(abs(d),vec3(.00001)));
    for(int b=0;b<int(panelCache.z);b+=2){
        vec3 a=(panelBoxes[b]-origin)*inverseRay;
        vec3 c=(panelBoxes[b+1]-origin)*inverseRay;
        vec3 lo=min(a,c),hi=max(a,c);
        float first=max(0.,max(lo.x,max(lo.y,lo.z)));
        float last=min(1.,min(hi.x,min(hi.y,hi.z)));
        if(first<=last)span=vec2(min(span.x,first),max(span.y,last));
    }
    return span;
}
vec2 job(float index) {
    return SAMPLE(panelDirection,(siteAt(index)+.5)/vec2(1024.,jobLayout.z)).xy;
}
float panelRay(vec2 p) {
    float key=job(p.y).y;
    float k=floor(key/jobLayout.y);
    float start=mod(key,jobLayout.y)*jobLayout.x;
    float slot=start+floor(p.x/panelInfo.w);
    bool fixedSite=slot<panelCache.x;
    if(slot>=liveSize.z || (!fixedSite && slot<roomRows.z))return 0.;
    vec2 s=siteAt(slot);
    vec4 site=recordAt(s,0.);
    if(site.w<=0. || site.w==3. || site.z>=panelInfo.y)return 0.;
    int j=int(mod(p.x,panelInfo.w));
    vec4 panel=SAMPLE(part,vec2(.5,(k+.5)/panelInfo.x));
    vec3 source=vec3(panel.xy+panel.z*panelUV(j,panelInfo.w),panelInfo.y);
    vec4 face=recordAt(s,2.);
    vec3 units=vec3(1.,1.,params.x);
    vec3 d=(source-site.xyz)*units;
    float side=sign(dot(face.xyz,d));
    if(dot(detailNormal(face),d)*side<=0.)return 0.;
    vec3 origin=site.xyz+.19*face.xyz*side/units;
    vec2 span=vec2(0.,1.e10);
    bool prop=slot>=roomRows.z && recordAt(s,3.).w< -1.;
    if(stage==-3 && !fixedSite && !prop)return 0.;
    if(stage!=-3 && (fixedSite || prop)) {
        vec2 ij=vec2(2.*s.x+(side<0.?1.:0.),s.y-(prop?roomRows.y:0.)+k*panelCache.y);
        vec2 mask=SAMPLE(priorReturn,(ij+.5)/vec2(liveSize.x,panelInfo.x*panelCache.y)).xy;
        if(mod(floor((j<24?mask.x:mask.y)/exp2(mod(float(j),24.))),2.)<.5)return 0.;
        span=movingRange(origin,source-origin);
        if(span.x>span.y)return 1.;
    }
    return intervalHit(origin,source-origin,.9998,span).z==0.?1.:0.;
}
vec4 panelAt(vec2 p) {
    bool baking=stage==-1;
    int bandIndex=baking?int(panelCache.z):0;
    if(baking){
        p.y-=float(bandIndex)*panelCache.y;
        if(p.y>=roomRows.x)p.y+=roomRows.y;
    }
    ADD=vec4(0.);
    vec2 s=vec2(floor(.5*p.x),p.y);
    if(s.x+s.y*1024.>=liveSize.z)return vec4(0.);
    vec4 site=recordAt(s,0.);
    if(site.w==0. || site.w==3. || site.z>=panelInfo.y)return vec4(0.);
    if(!affectedPanel(site.xyz))discard;
    float index=s.x+1024.*s.y;
    bool prop=panelCache.x>0. && index>=roomRows.z && recordAt(s,3.).w< -1.;
    if(baking && index>=roomRows.z && !prop)return vec4(0.);
    bool cached=!baking && (index<panelCache.x || prop);
    vec2 saved=vec2(0.);
    vec4 face=recordAt(s,2.);
    float side=mod(p.x,2.)>.5?-1.:1.;
    vec3 n=detailNormal(face)*side;
    vec3 units=vec3(1.,1.,params.x);
    vec3 origin=site.xyz+.19*face.xyz*side/units;
    vec3 moment=vec3(0.);
    float irradiance=0.,weight=0.;
    int endPanel=baking?bandIndex+1:int(panelInfo.x);
    for(int k=bandIndex;k<endPanel;k++) {
        vec4 panel=SAMPLE(part,vec2(.5,(float(k)+.5)/panelInfo.x));
        vec3 center=(vec3(panel.xy,panelInfo.y)-site.xyz)*units;
        if(dot(center,n)+.5*panel.z*(abs(n.x)+abs(n.y))<=0.)continue;
        float row=-1.;
        if(rayLayout.y>0.) {
            row=job(float(k)*jobLayout.y+floor(index/jobLayout.x)).x;
        }
        if(cached) {
            vec2 uv=(p+vec2(.5,.5+float(k)*panelCache.y-(prop?roomRows.y:0.)))/vec2(liveSize.x,panelInfo.x*panelCache.y);
            vec4 basis=SAMPLE(priorReturn,uv);
            saved=basis.xy;
            // A skipped job means no current caster reaches this panel.
            // Restore the baseline even on the trailing edge of a shadow.
            if((row<0. && rayLayout.y>0.) || panelCache.z==0. || basis.w==0.) {
                weight+=basis.z;
                irradiance+=basis.w;
                moment+=SAMPLE(farther,uv).xyz;
                continue;
            }
        }
        float panelWeight=0.,flux=0.;
        vec3 axis=vec3(0.);
        for(int j=0;j<int(panelInfo.w);j++) {
            vec3 source=vec3(panel.xy+panel.z*panelUV(j,panelInfo.w),panelInfo.y);
            vec3 d=(source-site.xyz)*units;
            float d2=dot(d,d);
            float dw=panel.w*max(0.,dot(n,d))*d.z/max(.01,d2*d2);
            if(dw<=0. || dot(face.xyz,d)*side<=0.)continue;
            panelWeight+=dw;
            // Each component stores 24 exact integer bits on both GL paths.
            float bitValue=exp2(mod(float(j),24.));
            float word=j<24?saved.x:saved.y;
            if(cached && mod(floor(word/bitValue),2.)<.5)continue;
            if(row>=0.){
                float slot=index;
                vec2 ij=vec2(mod(slot,jobLayout.x)*panelInfo.w+float(j),row);
                if(SAMPLE(panelIrradiance,(ij+.5)/rayLayout.yz).r<.5)continue;
            }
#ifndef PANEL_QUERY
            else if(transport.y>.5){
                vec2 span=cached?movingRange(origin,source-origin):vec2(0.,1.e10);
                if(span.x<=span.y && intervalHit(origin,source-origin,.9998,span).z!=0.)continue;
            }
#endif
            if(baking){
                if(j<24)saved.x+=bitValue;
                else saved.y+=bitValue;
            }
            axis+=dw*d*inversesqrt(d2);
            flux+=dw;
        }
        // Use identical summation order for cached and uncached panels.
        moment+=axis;
        weight+=panelWeight;
        irradiance+=flux;
    }
    if(baking) {
        ADD=vec4(moment,0.);
        return vec4(saved,weight,irradiance);
    }
    // Keep the visible lobe of the area light. A one-sided occluder
    // moves the highlight, and a fully blocked light has no highlight.
    ADD=vec4(moment/max(1.e-10,irradiance),1.);
    return vec4(panelRGB*(irradiance/panelInfo.w),irradiance/max(1.e-10,weight));
}
vec4 receiveAt(vec2 p) {
    vec2 s=vec2(floor(.5*p.x),p.y);
    if(s.x+s.y*1024.>=liveSize.z)return vec4(0.);
    vec4 info=recordAt(s,0.);
    if(info.w==0. || info.w==3.)return vec4(0.);
    vec2 revision=vec2(-1.);
    if(linkGrid.x>0.){
        vec2 tile=clamp(floor(info.xy/16.),vec2(0.),linkGrid.xy-1.);
        revision=SAMPLE(part,(tile+.5)/linkGrid.xy).xy;
    }
    if(stage>=12){
        bool changed=stage!=12;
        // The neighbor in this row may be a different pose. A surviving
        // pose still needs a return if a visibility path near it changed.
        if(changed && info.w<4. && linkGrid.x>0.)
            changed=revision.x+1024.*revision.y>float(lastGather);
        if(changed && info.w>=4. && retainReturn.z>0.){
            float xy=recordAt(s,3.).z;
            changed=!insideRect(vec2(mod(xy,cells.x),floor(xy/cells.x)),retainReturn);
        }
        if(!changed){
            if(stage==13)discard;
            vec3 p8=(info.xyz-blockOrigin)/pitch-4.;
            float radius=newBlock!=0?5.:4.;
            if(any(greaterThan(abs(p8-8.*updated),vec3(radius))) &&
                any(greaterThan(abs(p8-8.*retired),vec3(radius))))discard;
        }
    }
    vec4 face=recordAt(s,2.);
    float side=mod(p.x,2.)>.5?-1.:1.;
    masks=vec2(-1.);
    if(linkGrid.x>0. && info.w>=4.){
        if(linkGrid.z>.5){
            vec4 cache=SAMPLE(farther,(p+.5)/liveSize.xy);
            if(all(equal(cache.zw,revision)))masks=cache.xy;
        }
    }
    float contributors;
    vec3 incoming=gatherSurface(info.xyz,face.xyz*side,detailNormal(face)*side,contributors);
    ADD=vec4(masks,revision);
    return vec4(transport.x*incoming,contributors);
}
void exchange(vec2 p) {
    vec2 s=vec2(floor(.5*p.x),p.y);
    if(s.x+s.y*1024.>=liveSize.z){MULT=vec4(0.);ADD=vec4(0.);SCATTER=vec4(0.);return;}
    vec4 info=recordAt(s,0.);
    if(info.w==0.){MULT=vec4(0.);ADD=vec4(0.);SCATTER=vec4(0.);return;}
    if(exchangeMin.x<=exchangeMax.x &&
        (any(lessThan(info.xyz,exchangeMin)) || any(greaterThan(info.xyz,exchangeMax))))discard;
    vec4 pigment=recordAt(s,1.);
    vec3 direct=SAMPLE(liveLight,senderUV((p+.5)/liveSize.xy)).rgb;
    vec3 incoming=secondary((p+.5)/liveSize.xy);
    vec3 rho=reflectance(pigment);
    vec4 area=panelActive!=0?SAMPLE(part,(p+.5)/liveSize.xy):vec4(0.);
    direct+=rho*area.rgb;
    MULT=vec4(direct+incoming*rho,1.);
    ADD=vec4(direct,area.a);
}
vec3 exitance(vec3 p,vec3 start) {
    if(p.z< -4500.) {
        // The direct integration already includes visible ceiling emitters.
        // Keep them in first-hit images without counting them a second time.
        if(stage!=5 && recordAt(vec2(floor(p.x*.5),p.y),0.).w==3.)return vec3(0.);
        return SAMPLE(liveLight,(p.xy+.5)/liveSize.xy).rgb;
    }
    if(p.z< -3500.)return ambientRGB;
    if(p.z< -2500.)return skyRGB;
    if(p.z< -1500.) {
        if(farm.z<=0.)return .4*(groundRGB+skyRGB);
        if(any(lessThan(p.xy,vec2(0.))) || any(greaterThanEqual(p.xy,vec2(1.))))return vec3(0.);
        vec4 land=SAMPLE(yard,p.xy);
        return reflectance(vec4(land.rgb,0.))*(groundRGB*land.w+skyRGB);
    }
    return vec3(0.);
}
// One solid-angle weight for each square on the unit cube.
float solid(vec2 uv) {
    float a=1./(1.+dot(uv,uv));
    return a*sqrt(a);
}
vec3 axisRay(float side,vec2 uv) {
    return normalize(faceRay(side,uv))/vec3(1.,1.,params.x);
}
vec2 faceUV(vec2 pixel,float size) {
    return 2.*(mod(pixel,size)+.5)/size-1.;
}
vec4 colorAt(vec4 hit,vec3 start) {
    return hit.w>0.?vec4(exitance(hit.xyz,start),1.):vec4(0.);
}
// X and Y address cell centers. Z addresses physical endpoints, so even
// Z slices coincide exactly across levels. A page holds at most two rows.
vec3 node(vec3 index,vec3 dim) {
    return low+extent*vec3((index.xy+.5)/dim.xy,index.z/(dim.z-1.));
}
vec4 join(vec2 pixel) {
    float side=floor(pixel.x/packing.z);
    vec3 child=vec3(floor(mod(pixel,packing.z)/faceGrid.z),band.z);
    if(!insideRect(child.xy,nodeRect))return vec4(0.);
    vec3 dist=mix(grid-1.-child,child,mod(side,2.));
    vec3 skip=mix(positiveSkip,negativeSkip,mod(side,2.));
    if(side<2.?dist.x<skip.x:side<4.?dist.y<skip.y:dist.z<skip.z)return vec4(0.);
    vec3 dir=axisRay(side,faceUV(pixel,faceGrid.z));
    vec3 a=node(child,grid)+vec3(phase.xy,0.)+dir*band.x;
    if(any(lessThan(a,low)) || any(greaterThan(a,low+extent)))return vec4(0.);
    if(band.w>.5)return colorAt(trace(a,dir,1.e9),a);
    float pitch=max(max(extent.x/grid.x,extent.y/grid.y),extent.z*params.x/(grid.z-1.));
    // All parent branches share the central portion of the interval.
    // Keep at least the full lateral offset of the furthest parent for
    // reprojection. Coarse 1/2-pixel faces need all four directions.
    float prefix=faceGrid.z<3.?0.:max(0.,band.y-band.x-1.5*pitch);
    vec4 commonHit=prefix>0.?trace(a,dir,prefix):vec4(0.);
    if(commonHit.w>0.)return colorAt(commonHit,a);
    a+=dir*prefix;
    if(any(lessThan(a,low)) || any(greaterThan(a,low+extent)))return vec4(0.);
    vec3 coord=clamp(child*.5-vec3(.25,.25,0.)+vec3((phase.xy-phase.zw)*parentGrid.xy/extent.xy,0.),vec3(0.),parentGrid-1.);
    vec3 base=floor(coord),f=fract(coord);
    vec4 sum=vec4(0.);
    float total=0.;
    for(int i=0;i<8;i++) {
        if(i==4 && f.z==0.)break;
        vec3 o=offsetAt(i);
        vec3 wp=mix(1.-f,f,o);
        float w=wp.x*wp.y*wp.z;
        if(w<=.000001)continue;
        vec3 p=base+o;
        vec3 origin=node(p,parentGrid)+vec3(phase.zw,0.);
        vec2 tile=vec2(side,mod(p.z,2.))*packing.z+p.xy*(2.*faceGrid.z);
        for(int j=0;j<4;j++) {
            vec2 sub=2.*mod(pixel,faceGrid.z)+offsetAt(j).xy;
            vec2 uv=(sub+.5)/faceGrid.z-1.;
            vec3 ray=axisRay(side,uv);
            vec3 b=origin+ray*band.y;
            // Each segment ends at the parent's exact subray origin.
            // Keep visibility per branch until after compositing.
            vec3 travel=b-a;
            // Do not fold a child ray back through the originating surface
            // when the bracketing parent lies behind the near endpoint.
            if(dot(travel,dir*vec3(1.,1.,params.x*params.x))<=0.)continue;
            vec4 hit=trace(a,travel,1.);
            // At an open boundary use the parent direction, never the
            // vertical sign of the short connector to that parent.
            if(params.y<.5 && (hit.z==-4000. || (hit.w<=0. &&
               (any(lessThan(b,low)) || any(greaterThan(b,low+extent))))))
                hit=vec4(0.,0.,ray.z>0.?-4000.:0.,1.);
            vec4 path=hit.w>0.?colorAt(hit,a):SAMPLE(farther,(tile+sub+.5)/(packing.z*vec2(6.,2.)));
            float weight=w*solid(uv);
            sum+=path*weight;
            total+=weight;
        }
    }
    if(total<=.000001)return colorAt(trace(a,dir,1.e9),a);
    return sum/total;
}
// A local cube uses complete first-hit paths through the live surface
// sheet. Each block can finish while the coarse cascade is still tracing.
vec3 localPoint(vec2 cell) {
    vec3 i=vec3(cell.x,mod(cell.y,detail.x),floor(cell.y/detail.x));
    return blockCorner+(i-1.)*pitch;
}
bool validPoint(vec3 p){
    return insideRect(p.xy,activeRect) && p.z>=low.z && p.z<=low.z+extent.z;
}
vec4 localRay(vec2 pixel) {
    float page=detail.x*detail.z;
    vec2 index=floor(vec2(mod(pixel.x,page),pixel.y)/detail.z);
    vec3 a=localPoint(index);
    if(!validPoint(a))return vec4(0.);
    vec3 ray=axisRay(floor(pixel.x/page),faceUV(pixel,detail.z));
    return colorAt(trace(a,ray,1.e9),a);
}
vec4 cosine(vec2 pix) {
    bool refined=stage==11;
    vec2 dims=refined?vec2(detail.x,detail.x*detail.x):fine.xy;
    vec2 cell=mod(pix,dims);
    float term=mod(floor(pix.x/dims.x),float(terms));
    vec3 normal=faceRay(term,vec2(0.));
    vec3 pt=refined?localPoint(cell):node(vec3(cell,band.z),fine)+vec3(baseShift.xy,0.);
    if(refined && !validPoint(pt))return vec4(0.);
    float size=refined?detail.z:faceGrid.z;
    // The reusable local target has capacity for 4x4 even at lower budgets.
    vec2 shape=vec2(dims.x*6.,dims.y)*(refined?4.:size);
    vec3 sum=vec3(0.);
    float total=0.;
    for(int i=0;i<6;i++) {
        vec2 tile=vec2(float(i)*dims.x,0.)*size+cell*size;
        for(int j=0;j<int(size*size);j++) {
            vec2 sub=vec2(mod(float(j),size),floor(float(j)/size));
            vec2 uv=2.*(sub+.5)/size-1.;
            vec3 dir=normalize(faceRay(float(i),uv));
            float a=dot(normal,dir);
            float w=solid(uv);
            float kernel=1.;
            if(terms==9) {
                // Four times the degree-two expansion of max(0,cos).
                // Normalization by the discrete solid angle preserves DC.
                kernel=term<6.?(.375+2.*a+1.875*a*a):
                    3.75*(term<7.?dir.x*dir.y:term<8.?dir.y*dir.z:dir.z*dir.x);
            } else w*=max(0.,a);
            if(w>0.) {
                sum+=w*kernel*SAMPLE(farther,(tile+sub+.5)/shape).rgb;
                total+=w;
            }
        }
    }
    float support=term<6. && (refined || insideRect(cell,nodeRect))?clearance(pt,normal):1.;
    return vec4(sum/total,support);
}
// Diagnostic reduction of the merged layer on demand. The raw face
// picture below remains the full first-hit view from the chosen node.
vec4 tap(vec2 pixel) {
    vec4 v=SAMPLE(part,(pixel+vec2(0.,sheets.w)+.5)/sheets.xy);
    if(sheets.z<.5)return v;
    return v*solid(faceUV(pixel,faceGrid.z))*sheets.z;
}
// Camera depth and provider geometry select a surface, never another
// illumination model. Work in world coordinates, including the extra patch
// rows under a moving actor. Never borrow a floor contact for a silhouette.
vec4 receiverAt(vec2 p,float k) {
    vec2 stride=vec2(cameraSize.z,1.);
    return SAMPLE(part,(p*stride+vec2(.5+k,.5))/(cameraSize.xy*stride));
}
void matchCell(vec3 cell,vec4 pos,vec3 face,vec2 source,inout float score,inout vec2 address) {
    if(any(lessThan(cell,vec3(0.))) || any(greaterThanEqual(cell,cells.xyz)))return;
    float id=occupied(cell,false);
    for(int i=0;i<16 && id>0.;i++) {
        vec2 s=siteAt(id-1.);
        vec4 rec=recordAt(s,0.);
        vec4 meta=recordAt(s,3.);
        if((source.x==0. || all(equal(source,meta.yz))) &&
           (movingReceiver(pos.w))==(rec.w<=2.) && rec.w!=3. && rec.w!=6. && rec.w>0.) {
            vec3 n=recordAt(s,2.).xyz;
            vec3 d=(rec.xyz-pos.xyz)*vec3(1.,1.,params.x);
            float alignment=abs(dot(n,face));
            float error=dot(d,d)+.3*(1.-alignment);
            if(error<score && (movingReceiver(pos.w) || alignment>.45)) {
                score=error;
                address=vec2(2.*s.x+(dot(cameraEye,n)<0.?1.:0.),s.y);
            }
        }
        id=meta.x;
    }
}
// A single-lobe approximation to the GGX response. Its angular spread
// follows the solid angle of the *visible* part of the panel. This term
// is private to the eye and never injected into the diffuse feedback.
vec3 reflectedLobe(vec3 flux,vec3 moment,vec2 address,vec4 pigment) {
    float len=length(moment);
    if(len<.0001)return vec3(0.);
    vec3 l=moment/len;
    vec4 face=recordAt(vec2(floor(address.x*.5),address.y),2.);
    vec3 n=detailNormal(face)*(mod(address.x,2.)>.5?-1.:1.);
    float nl=dot(n,l),nv=dot(n,cameraEye);
    if(nl<=0. || nv<=0.)return vec3(0.);
    vec3 h=normalize(l+cameraEye);
    float nh=clamp(dot(n,h),0.,1.);
    float rough=clamp(finishRoughness(face.w),.08,1.);
    float a2=clamp(rough*rough*rough*rough+2.*(1.-len),.001,1.);
    float d=1.+(a2-1.)*nh*nh;
    float k=.5*sqrt(a2);
    float g=4.*mix(nv,1.,k)*mix(nl,1.,k);
    vec3 f0=mix(vec3(.04),linearPaint(pigment.rgb),pigment.w);
    vec3 fresnel=mix(f0,vec3(1.),pow(max(0.,1.-dot(cameraEye,h)),5.));
    return flux*fresnel*(a2/(d*d*g));
}
vec4 projectContact(vec2 p) {
    vec4 pos=receiverAt(p,0.);
    // A surface on the far outer wall is stored on the inner side of
    // the last voxel. Test the clamped cell, not a half-open XY point.
    vec3 cell=min(floor(pos.xyz-low),cells.xyz-1.);
    if(!sendingReceiver(pos.w) || any(greaterThan(pos.xyz,low+cells.xyz)) ||
        !insideRect(cell.xy,activeRect))return vec4(0.);
    vec3 face=receiverAt(p,2.).xyz;
    float score=2.;
    vec2 address=vec2(-1.);
    // A native actor pixel has an exact (pose, source texel) identity.
    // Orbit can see unpainted back faces and still uses physical contacts.
    vec2 source=vec2(0.);
    if(movingReceiver(pos.w))source=vec2(receiverAt(p,5.).w,-1.-receiverAt(p,3.).w);
    matchCell(cell,pos,face,source,score,address);
    // Points on an exact integer plane and partial silhouette texels
    // can fall in the next voxel. Check only the surrounding centers.
    if(score>.26) {
        vec3 base=floor(pos.xyz-low-.5);
        for(int i=0;i<8;i++) {
            vec3 q=base+offsetAt(i);
            if(any(notEqual(q,cell)))matchCell(q,pos,face,source,score,address);
        }
    }
    if(address.x<0.)return vec4(0.);
    // Pack the source albedo losslessly into one FP32 value. This lets
    // the live blend retain the original art and any unsurveyed overlays.
    vec4 pigment=recordAt(vec2(floor(address.x*.5),address.y),1.);
    vec3 dye=pigment.xyz;
    float code=1.+dot(floor(255.*clamp(dye,0.,1.)+.5),vec3(1.,256.,65536.));
    // A signed code marks screen and sign emission already in the site.
    float role=recordAt(vec2(floor(address.x*.5),address.y),0.).w;
    vec2 uv=(address+.5)/liveSize.xy;
    vec3 light;
    if(cameraSize.w==1.)light=SAMPLE(farther,uv).rgb;
    else if(cameraSize.w==2.)light=reflectance(pigment)*secondary(uv);
    else light=SAMPLE(liveLight,uv).rgb;
    if(cameraSize.w==0.) {
        if(panelActive!=0)light+=reflectedLobe(SAMPLE(panelIrradiance,uv).rgb,
            SAMPLE(panelDirection,uv).xyz,address,pigment);
        if(dot(incidentSun,incidentSun)>0.) {
            vec4 filtered=SAMPLE(sunContact,senderUV(uv));
            vec3 flux=incidentSun*(incidentDirection.w>.5?filtered.rgb:filtered.www);
            if(dot(flux,flux)>0.)light+=reflectedLobe(flux,incidentDirection.xyz,address,pigment);
        }
    }
    return vec4(light,role>8.?-code:code);
}
void main() {
    vec2 p=floor(gl_FragCoord.xy);
#ifdef PANEL_QUERY
    if(stage==-2 || stage==-3)MULT=vec4(panelRay(p));
    else MULT=panelAt(p);
#else
    if(stage==9 || stage>=12){
        ADD=vec4(-1.);
        vec4 light=receiveAt(p);
        MULT=light;
        if(stage>=12)ADD=light;
        return;
    }
    if(stage==10){MULT=localRay(p);return;}
    if(stage==8 || stage==-1){MULT=panelAt(p);return;}
    if(stage==7){MULT=projectContact(p);return;}
    if(stage==6){exchange(p);return;}
    if(stage==2){
        p*=2.;
        MULT=.25*(tap(p)+tap(p+vec2(1.,0.))+tap(p+vec2(0.,1.))+tap(p+vec2(1.)));return;
    }
    if(stage==3){MULT=join(p);return;}
    if(stage==4 || stage==11){MULT=cosine(p);return;}
    float side=picked.w;
    vec3 ray=axisRay(side,faceUV(p,faceGrid.z));
    vec4 hit=trace(picked.xyz,ray,1.e9);
    MULT=vec4(hit.w>0.?exitance(hit.xyz,picked.xyz):vec3(0.),hit.w);
    if(hit.z< -4500.) {
        vec4 info=recordAt(vec2(floor(hit.x*.5),hit.y),0.);
        hit.z=info.w<=3.?-4000.-1000.*info.w:info.w==6.?2000.:info.z;
    }
    ADD=hit;
#endif
}
";
}
