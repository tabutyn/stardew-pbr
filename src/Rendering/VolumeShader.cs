namespace StardewPBR;

internal static class VolumeShader
{
    // Six cube faces ordered east, west, south, north, up, down. XY is
    // north-up in the top views. Z is stored in map units, rays are physical.
    internal const string Pass=@"
uniform sampler2D solids, meta, holes, previous, hits, sent, pigment, finish, inward, yard, part, farther, slots, surface, upper;
uniform vec3 low, extent, limits, fine, grid, parentGrid, skyRGB, groundRGB, ambientRGB;
uniform vec4 cells, faceGrid, lookupGrid, sourceSize, wallSize, farm, walls, params, sheets, band, picked;
uniform int stage;
vec3 faceRay(float side,vec2 p) {
    if(side<.5)return vec3(1.,p.x,-p.y);
    if(side<1.5)return vec3(-1.,-p.x,-p.y);
    if(side<2.5)return vec3(-p.x,1.,-p.y);
    if(side<3.5)return vec3(p.x,-1.,-p.y);
    return side<4.5?vec3(p.x,-p.y,1.):vec3(p.x,p.y,-1.);
}
float occupied(vec3 cell) {
    float index=cell.x+cells.x*(cell.y+cells.y*cell.z);
    return SAMPLE(solids,(vec2(mod(index,2048.),floor(index/2048.))+.5)/sourceSize.zw).r;
}

vec3 offsetAt(int i) {return mod(floor(float(i)/vec3(1.,2.,4.)),2.);}
float rangeAxis(float side) {return side<2.?limits.x:side<4.?limits.y:limits.z;}
// Return zero only for a clear interval. W is the distance in units of
// the dominant axis for the inspector. Connectors use t in [0,1].
vec4 trace(vec3 start,vec3 ray,float axis,float stop) {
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
    vec3 at=(start-low)/cells.w;
    vec3 cell=floor(at),delta=cells.w/max(abs(ray),vec3(.0000001));
    vec3 edge=mix(at-cell,cell+1.-at,step(vec3(0.),ray))*delta;
    float t=0.;
    // Ordered grid traversal. A black wall still ends the ray. Cache the
    // contact, not its color. The dominant-axis distance selects its interval.
    for(int i=0;i<1920;i++) {
        if(t>=stop || t>=last || t>=cut || any(lessThan(cell,vec3(0.))) || any(greaterThanEqual(cell,cells.xyz)))break;
        if(occupied(cell)>0.) {
            vec3 hit=start+t*ray;
            if(cut<=last && abs(hit.y-anchor)<=paneInset+cells.w*1.1)break;
            // Store the cell center. Looking up a point exactly on the
            // face could pick the neighbouring cell after half conversion.
            return vec4(low+(cell+.5)*cells.w,max(.00001,t/axis));
        }
        t=min(edge.x,min(edge.y,edge.z));
        vec3 stepAxis=step(edge,vec3(t));
        cell+=sign(ray)*stepAxis;
        edge+=stepAxis*delta;
    }
    if(cut<=last && cut<=stop) {
        if(ray.z>=-.000001)return vec4(0.,0.,-3000.,cut/axis);
        float depth=max(cut,-start.z/ray.z);
        vec2 p=start.xy+depth*ray.xy;
        if(walls.y>0.)p.y+=(ray.y>0.?walls.y:walls.x)-anchor-farm.y;
        return vec4((p+farm.xy)*farm.zw,-2000.,depth/axis);
    }
    if(last>stop)return vec4(0.);
    if(params.y>.5 && ends.z<=last+.001 && ray.z>0.)
        return vec4(start.xy+last*ray.xy,2000.,last/axis);
    if(params.y<.5 && ray.z>0.)return vec4(0.,0.,-4000.,last/axis);
    return vec4(0.);
}
// The previous completed field stores irradiance facing each of the
// six cardinal directions. The surface normal selects the reflecting side.
vec3 history(vec3 pt,vec3 n) {
    if(params.w<.5)return vec3(0.);
    vec3 loc=clamp((pt-low)/extent*fine-.5,vec3(0.),fine-1.);
    vec2 uv=(loc.xy+.5)/fine.xy;
    vec3 m=abs(n);
    float side=m.z>=max(m.x,m.y)?(n.z>=0.?4.:5.):m.x>m.y?(n.x>0.?0.:1.):(n.y>0.?2.:3.);
    uv.x=(uv.x+side)/6.;
    float a=floor(loc.z);
    return mix(SAMPLE(previous,vec2(uv.x,(a+uv.y)/fine.z)).rgb,
        SAMPLE(previous,vec2(uv.x,(min(fine.z-1.,a+1.)+uv.y)/fine.z)).rgb,fract(loc.z));
}
vec3 exitance(vec3 p,vec3 start) {
    if(p.z< -3500.)return ambientRGB;
    if(p.z< -2500.)return skyRGB;
    if(p.z< -1500.) {
        if(farm.z<=0.)return .4*(groundRGB+skyRGB);
        if(any(lessThan(p.xy,vec2(0.))) || any(greaterThanEqual(p.xy,vec2(1.))))return vec3(0.);
        vec4 land=SAMPLE(yard,p.xy);
        return mix(land.rgb,vec3(1.),.04)*(groundRGB*land.w+skyRGB);
    }
    // Re-use the directional window integration for the hidden ceiling.
    if(p.z>1500.) {
        vec3 along=vec3(p.xy,low.z+extent.z);
        vec2 uv=(floor(p.xy/16.)+.5)/ceil(sourceSize.xy*.25);
        return min(vec3(2.),.12*SAMPLE(upper,uv).rgb)+.46*history(along,vec3(0.,0.,-1.));
    }
    float tag=floor(occupied(floor((p-low)/cells.w))*255.+.5);
    float shift=max(0.,tag-5.);
    vec2 uv=(floor(vec2(p.x,p.y-p.z+shift)*.25)+.5)/sourceSize.xy;

    if(tag<5. && wallSize.y>0. && p.z>=0. && p.z<wallSize.z*4.) {
        for(float row=0.;row<wallSize.y;row+=wallSize.z) {
            vec4 face=SAMPLE(inward,(vec2(floor(p.x*.25),row+wallSize.z-1.-floor(p.z*.25))+.5)/wallSize.xy);
            if(face.w>0. && abs(face.w-p.y)<=cells.w+.25)return face.rgb+.25*history(p,vec3(0.,-1.,0.));
        }
    }
    if(tag==4. || (tag>0. && tag<=2. && abs(SAMPLE(surface,uv).z)>.8)) {
        // Side returns have no front-facing artwork. Match orbit's neutral
        // unpainted material and sample the incident side of the surface.
        // A vertical contact projected over the floor must neither borrow
        // that floor's pigment nor reflect the opposite side of the wall.
        vec3 normal=tag==1.?vec3(sign(start.x-p.x),0.,0.):vec3(0.,sign(start.y-p.y),0.);
        return .26*history(p+normal*max(cells.w,length(extent.xy/fine.xy)*.7),normal);
    }
    if(any(lessThan(uv,vec2(0.))) || any(greaterThanEqual(uv,vec2(1.))))return vec3(0.);
    vec4 f=SAMPLE(surface,uv);
    if(abs(f.w-p.z)>max(5.,cells.w*1.75))return vec3(0.);
    float metal=mod(SAMPLE(finish,uv).w,256.)/255.;
    vec3 rho=clamp(SAMPLE(pigment,uv).rgb,0.,1.)*(1.-metal);
    return SAMPLE(sent,uv).rgb+.52*rho*history(p,f.xyz);
}
// One solid-angle weight for each square on the unit cube.
float solid(vec2 uv) {
    float a=1./(1.+dot(uv,uv));
    return a*sqrt(a);
}
vec3 axisRay(float side,vec2 uv) {
    return faceRay(side,uv)/vec3(1.,1.,params.x);
}
vec4 page(vec2 pixel) {
    return SAMPLE(meta,(floor(pixel/faceGrid.z)+.5)/faceGrid.xy);
}
vec2 faceUV(vec2 pixel,float size) {
    return 2.*(mod(pixel,size)+.5)/size-1.;
}
// One texel represents one ray at the start of this interval. A parent's
// own local rays may have hit something *before* this interval. Never use
// that first hit as the visibility of a connector from another origin.
vec4 farHit(vec2 pixel) {
    vec4 entry=page(pixel);
    if(entry.w<0.)return vec4(0.);
    vec3 ray=axisRay(entry.w,faceUV(pixel,faceGrid.z));
    vec3 a=entry.xyz+ray*(band.x*rangeAxis(entry.w));
    if(any(lessThan(a,low)) || any(greaterThanEqual(a,low+extent)))return vec4(0.);
    return trace(a,ray,1.,1.e9);
}
vec4 colorAt(vec4 hit,vec3 start) {
    return hit.w>0.?vec4(exitance(hit.xyz,start),1.):vec4(0.);
}
// Parent slots and ray images use nearest filtering at exact texel
// centers. Four samples remain inside a single face, even at its edge.
vec4 join(vec2 pixel) {
    vec4 entry=page(pixel);
    if(entry.w<0.)return vec4(0.);
    float side=entry.w,axis=rangeAxis(side);
    vec3 a=entry.xyz+axisRay(side,faceUV(pixel,faceGrid.z))*(band.x*axis);
    if(any(lessThan(a,low)) || any(greaterThanEqual(a,low+extent)))return vec4(0.);
    vec3 child=floor((entry.xyz-low)/extent*grid);
    vec3 coord=clamp((child+.5)*parentGrid/grid-.5,vec3(0.),parentGrid-1.);
    vec3 base=floor(coord),f=fract(coord);
    vec4 sum=vec4(0.);
    float total=0.;
    for(int i=0;i<8;i++) {
        vec3 o=offsetAt(i);
        vec3 wp=mix(1.-f,f,o);
        float w=wp.x*wp.y*wp.z;
        if(w<=.000001)continue;
        vec3 p=base+o;
        vec3 origin=low+extent*((p+.5)/parentGrid);
        vec2 slot=SAMPLE(slots,(vec2(p.x*6.+side,p.y+parentGrid.y*p.z)+.5)/lookupGrid.xy).xy;
        for(int j=0;j<4;j++) {
            vec2 sub=2.*mod(pixel,faceGrid.z)+offsetAt(j).xy;
            vec2 uv=(sub+.5)/faceGrid.z-1.;
            vec3 b=origin+axisRay(side,uv)*(band.y*axis);
            // Each connector ends at exactly this parent's interval start.
            // A pane ray resolves to the yard. A solid, even black, is opaque.
            vec4 hit=trace(a,b-a,1.,1.);
            vec4 path=vec4(0.);
            if(hit.w>0.)path=colorAt(hit,a);
            else if(slot.x>=0.)path=SAMPLE(farther,(slot*(2.*faceGrid.z)+sub+.5)/sheets.xy);
            float weight=w*solid(uv);
            sum+=path*weight;
            total+=weight;
        }
    }
    return sum/max(total,.000001);
}
// Integrate only after the last directional merge. Generate the six
// cosine lobes once per fine node. No interpolation across face borders.
vec4 cosine(vec2 pix) {
    vec3 normal=faceRay(floor(pix.x/fine.x),vec2(0.));
    vec3 sum=vec3(0.);
    float total=0.;
    for(int i=0;i<6;i++) {
        vec2 slot=SAMPLE(slots,(vec2(mod(pix.x,fine.x)*6.+float(i),pix.y)+.5)/lookupGrid.xy).xy;
        for(int j=0;j<16;j++) {
            vec2 sub=vec2(mod(float(j),4.),floor(float(j)*.25));
            vec2 uv=(sub+.5)*.5-1.;
            float w=solid(uv)*dot(normal,normalize(faceRay(float(i),uv)));
            if(w>0.) {
                sum+=w*SAMPLE(farther,(slot*4.+sub+.5)/sheets.xy).rgb;
                total+=w;
            }
        }
    }
    return vec4(sum/total,1.);
}
// Diagnostic reduction of the merged layer on demand. The raw face
// picture below remains the full first-hit view from the chosen node.
vec4 tap(vec2 pixel) {
    vec4 v=SAMPLE(part,(pixel+.5)/sheets.xy);
    if(sheets.z<.5)return v;
    return v*solid(faceUV(pixel,faceGrid.z))*1.9098593;
}
void main() {
    vec2 p=floor(gl_FragCoord.xy);
    if(stage==0){MULT=farHit(p);return;}
    if(stage==1){MULT=colorAt(SAMPLE(hits,(p+.5)/(faceGrid.xy*faceGrid.z)),page(p).xyz);return;}
    if(stage==2){
        p*=2.;
        MULT=.25*(tap(p)+tap(p+vec2(1.,0.))+tap(p+vec2(0.,1.))+tap(p+vec2(1.)));return;
    }
    if(stage==3){MULT=join(p);return;}
    if(stage==4){MULT=cosine(p);return;}
    float side=picked.w;
    vec3 ray=axisRay(side,faceUV(p,faceGrid.z));
    vec4 hit=trace(picked.xyz,ray,rangeAxis(side),1.e9);
    MULT=vec4(hit.w>0.?exitance(hit.xyz,picked.xyz):vec3(0.),hit.w);
    ADD=hit;
}
";
}
