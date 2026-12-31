namespace StardewPBR;

// Volumetric lighting shared by the live compositor and the orbit camera.
internal enum AirMode { Off, Soft, Strong, Only, Shafts }
internal enum AirSource { All, Sun, Cursor, Fixtures, Indirect }

internal sealed unsafe partial class ShadowDevice
{
    internal AirMode Air;
    internal AirSource AirScope;
    internal string AirLabel=>Air switch
    {
        AirMode.Off=>"Off",AirMode.Soft=>"Soft",AirMode.Strong=>"Strong",AirMode.Shafts=>"Shafts 25%",_=>"Air only"
    };
    internal void SetAir(AirMode mode)
    {
        Air=mode;
        Inspect=LightInspection.Combined;
        RepaintLighting();
    }
}

internal static partial class GpuShader
{
    // March the physical segment from the nearest visible surface toward
    // the eye. Shadow-map coordinates are affine in that distance. A
    // column ends at its last caster in XY only. Behind it, even samples
    // with depth above one may be in shadow.
    internal const string Scattering=@"
uniform int airMode, airScope, airInside;
float airVisibility(sampler2D depthMap,vec3 projected,float biasValue) {
    if(biasValue<0. || any(lessThan(projected.xy,vec2(0.))) ||
       any(greaterThanEqual(projected.xy,vec2(1.))))return 1.;
    float z=SAMPLE(depthMap,projected.xy).r;
    return z<1.?1.-smoothstep(.05*biasValue,.4*biasValue,projected.z-z):1.;
}
float airDepth(vec3 startA,vec3 startB,vec3 slopeA,vec3 slopeB,float d) {
    if(occlude==0)return 1.;
    return airVisibility(sunA,startA+slopeA*d,bias.x)*airVisibility(sunB,startB+slopeB*d,bias.y);
}
// Clip in physical ray distance, including rays parallel to a pane edge.
bool airSlab(float p,float v,float width,inout float first,inout float last) {
    if(abs(v)<.000001)return p>=0. && p<width;
    float a=-p/v,b=(width-p)/v;
    first=max(first,min(a,b));
    last=min(last,max(a,b));
    return last>first;
}
// A narrow sash can be thinner than a single uniform step. Walk the
// crossed texels in pane space and weight each by the actual lit length.
// Return a sentinel for overlapping openings on different walls so the
// caller can integrate their union without adding the same distance twice.
float paneAir(vec3 p,vec3 axis,float reach,vec3 a,vec3 b,vec3 da,vec3 db) {
    vec2 ray=vec2(axis.x,-axis.z)+axis.y*vec2(wallSlope.x,-wallSlope.z);
    vec2 rate=1./max(abs(ray),vec2(.0000001));
    vec2 dir=sign(ray);
    float total=0.,wall=0.;
    bool crossed=false;
    for(int i=0;i<panes;i++) {
        float row=(float(i)+.5)/float(panes);
        vec4 origin=SAMPLE(paneMap,vec2(.5/513.,row));
        float dy=p.y-origin.y;
        float first=0.,last=reach;
        float inside=dy*paneSide(),speed=axis.y*paneSide();
        if(abs(speed)<.000001) {
            if(inside<=origin.w+.01)continue;
        } else {
            float entry=(origin.w+.01-inside)/speed;
            if(speed<0.)last=min(last,entry);else first=max(first,entry);
        }
        vec3 hit=p+dy*wallSlope;
        vec2 uv=vec2(hit.x-origin.x,origin.z-hit.z);
        if(first>=last || !airSlab(uv.x,ray.x,16.,first,last) ||
           !airSlab(uv.y,ray.y,32.,first,last))continue;
        if(crossed && wall!=origin.y)return -1.;
        crossed=true;
        wall=origin.y;
        vec2 start=clamp(uv+first*ray,vec2(0.),vec2(16.,32.));
        vec2 cell=clamp(floor(start),vec2(0.),vec2(15.,31.));
        vec2 edge=cell+max(dir,vec2(0.));
        vec2 next=first+abs(edge-start)*rate;
        if(abs(ray.x)<.000001)next.x=last;
        if(abs(ray.y)<.000001)next.y=last;
        // At most 16 + 32 grid crossings and 24 shadow intervals.
        float d=first,limit=reach/24.;
        for(int stepIndex=0;stepIndex<73;stepIndex++) {
            float end=min(last,min(d+limit,min(next.x,next.y)));
            float index=cell.x+16.*cell.y;
            if(end>d && SAMPLE(paneMap,vec2((1.5+index)/513.,row)).r>.5)
                total+=(end-d)*airDepth(a,b,da,db,.5*(d+end));
            if(end>=last)break;
            if(next.x<=end){cell.x+=dir.x;next.x+=rate.x;}
            if(next.y<=end){cell.y+=dir.y;next.y+=rate.y;}
            d=end;
        }
    }
    return clamp(total/reach,0.,1.);
}
// Only needed when the projections of two different windows overlap.
// Test their union at each sample to avoid counting the same light twice.
float sunVisibility(vec3 point,vec3 axis,vec3 startA,vec3 startB,vec3 slopeA,vec3 slopeB,float d) {
    if(throughPane(point+axis*d,false)==0.)return 0.;
    return airDepth(startA,startB,slopeA,slopeB,d);
}
float overlappingPanes(vec3 point,vec3 axis,float reach,vec3 startA,vec3 startB,vec3 slopeA,vec3 slopeB) {
    float stepSize=reach/24.;
    float previous=sunVisibility(point,axis,startA,startB,slopeA,slopeB,0.);
    float amount=0.;
    for(int i=1;i<=24;i++) {
        float d=float(i)*stepSize;
        float lit=sunVisibility(point,axis,startA,startB,slopeA,slopeB,d);
        float segment=.5*(previous+lit);
        if(abs(lit-previous)>.18) {
            float middle=sunVisibility(point,axis,startA,startB,slopeA,slopeB,d-.5*stepSize);
            float offset=abs(previous-middle)>abs(lit-middle)?.75:.25;
            float quarter=sunVisibility(point,axis,startA,startB,slopeA,slopeB,d-offset*stepSize);
            segment=.25*segment+.5*middle+.25*quarter;
        }
        amount+=segment;
        previous=lit;
    }
    return amount/24.;
}

// Fetch four consecutive positions before comparing them. The nearest
// depth at each one is independent, even across a single leaf or post.
// Reject samples outside the atlas in XY, just like airVisibility.
vec4 airBand(sampler2D atlas,vec3 start,vec3 slope,vec4 d,float biasValue) {
    if(biasValue<0.)return vec4(1.);
    vec4 x=start.x+slope.x*d;
    vec4 y=start.y+slope.y*d;
    vec4 z=vec4(SAMPLE(atlas,vec2(x.x,y.x)).r,
                SAMPLE(atlas,vec2(x.y,y.y)).r,
                SAMPLE(atlas,vec2(x.z,y.z)).r,
                SAMPLE(atlas,vec2(x.w,y.w)).r);
    vec4 occupied=step(vec4(0.),min(x,y))*(1.-step(vec4(1.),max(z,max(x,y))));
    return 1.-occupied*smoothstep(.05*biasValue,.4*biasValue,start.z+slope.z*d-z);
}
vec4 airDistance(vec4 fraction,float reach,float falloff,float mass) {
    if(reach*falloff<.001)return fraction*reach;
    return -log(1.-fraction*mass)/falloff;
}
// Equal optical depths along the ray. An exponential atmosphere packs
// more samples near the ground. At a silhouette, split the whole group
// to catch neighboring slits as well. No screen-space jitter or history.
float sunColumn(vec3 a,vec3 b,vec3 da,vec3 db,float reach,float falloff) {
    if(occlude==0)return 1.;
    const int groups=10;
    const float stepMass=1./float(4*groups);
    float mass=1.-exp(-reach*falloff);
    // Near the horizon a whole slit can fit between two endpoints.
    // Fade in the same midpoint samples as the camera drops, keeping
    // the first samples fixed during a drag.
    float grazing=1.-smoothstep(.36,.49,eye.z);
    float total=0.,prior=airDepth(a,b,da,db,0.);
    for(int i=0;i<groups;i++) {
        vec4 fraction=(vec4(1.,2.,3.,4.)+4.*float(i))*stepMass;
        vec4 d=airDistance(fraction,reach,falloff,mass);
        vec4 lit=airBand(sunA,a,da,d,bias.x)*airBand(sunB,b,db,d,bias.y);
        vec4 before=vec4(prior,lit.xyz);
        prior=lit.w;
        vec4 value=.5*(before+lit);
        float refine=any(greaterThan(abs(lit-before),vec4(.015)))?1.:grazing;
        if(refine>0.) {
            d=airDistance(fraction-.5*stepMass,reach,falloff,mass);
            vec4 middle=airBand(sunA,a,da,d,bias.x)*airBand(sunB,b,db,d,bias.y);
            value=mix(value,middle,.5*refine);
        }
        total+=dot(value,vec4(1.));
    }
    return total*stepMass;
}
// Directional contrast across the beam, in physical pixels. Spread
// neighbouring taps across the width of a tile instead of reproducing
// a second hard silhouette at a fixed distance. No screen-space history.
float shaftContrast(vec3 a,vec3 b,vec3 da,vec3 db,float reach,float falloff,float lit) {
    if(occlude==0 || lit<=.001)return 0.;
    // Compare the same altitude. At sunset one side of the full 3D
    // perpendicular would sample below even a completely flat field.
    vec3 across=vec3(cross(eye,sunDir).xy,0.);
    across=dot(across,across)<.0001?vec3(1.,0.,0.):normalize(across);
    vec3 sideA=(sunlightA*vec4(across,0.)).xyz*.5;
    vec3 sideB=(sunlightB*vec4(across,0.)).xyz*.5;
    float mass=1.-exp(-reach*falloff);
    vec2 sides=vec2(0.);
    for(int i=0;i<16;i++){
        float f=(float(i)+.5)/16.;
        float d=reach*falloff<.001?f*reach:-log(1.-f*mass)/falloff;
        float width=2.+16.*fract(f*7.);
        sides.x+=airDepth(a+sideA*width,b+sideB*width,da,db,d);
        sides.y+=airDepth(a-sideA*width,b-sideB*width,da,db,d);
    }
    // Reward openings bounded on both sides, less so an isolated
    // edge. Uninterrupted sky and fully shaded ground contribute zero.
    vec2 contrast=max(vec2(0.),lit-sides/16.-.03);
    float opening=.3*min(contrast.x,contrast.y)+.35*(contrast.x+contrast.y);
    return opening*mix(4.4,2.6,smoothstep(.2,.8,sunDir.z));
}
vec4 sunAir(vec3 point,vec3 axis,float reach,float extinction,bool room,float falloff) {
    if(dot(beam,beam)<=.000001)return vec4(0.,0.,0.,1.);
    vec3 startA=(sunlightA*vec4(point,1.)).xyz*.5+.5;
    vec3 startB=(sunlightB*vec4(point,1.)).xyz*.5+.5;
    vec3 slopeA=(sunlightA*vec4(axis,0.)).xyz*.5;
    vec3 slopeB=(sunlightB*vec4(axis,0.)).xyz*.5;
    float phase=.58+1.05*smoothstep(-.45,.85,-dot(eye,sunDir));
    float litFraction;
    if(panes>0) {
        litFraction=paneAir(point,axis,reach,startA,startB,slopeA,slopeB);
        if(litFraction<0.)litFraction=overlappingPanes(point,axis,reach,startA,startB,slopeA,slopeB);
    } else litFraction=sunColumn(startA,startB,slopeA,slopeB,reach,falloff);
    if(airMode==4 && !room)
        litFraction=shaftContrast(startA,startB,slopeA,slopeB,reach,falloff,litFraction);
    // The game camera sees sunrise with the sun behind the viewer. Give
    // those beams the same headroom as sunset, tapering off as the sun
    // climbs. Shafts already isolate openings. In Strong, concentrate
    // the lift on rays crossing a shadow rather than clear outdoor air.
    if(airMode!=1) {
        // Glass already concentrates the light. Ease off indoors by a
        // 30 degree sun elevation to preserve detail in the window bars.
        float lowSun=room?.5*(1.-smoothstep(.28,.5,sunDir.z)):1.-smoothstep(.35,.81,sunDir.z);
        float morning=smoothstep(.1,.75,sunDir.y)*lowSun;
        float cut=(airMode==4 || room)?1.:1.-smoothstep(.55,1.,litFraction);
        phase+=morning*cut*max(0.,1.58-phase);
    }
    float scatter=phase*extinction*litFraction;
    // Surface lighting compensates for the projected area at grazing
    // angles. A column of air has no ground cosine. Bound its radiance so
    // the long, low beams do not turn into a veil at dawn and dusk.
    float scale=room?1.:max(1.,max(beam.x,max(beam.y,beam.z)));
    vec3 sunlit=beam*(scatter/scale);
    // Sashes already isolate the indoor beams. Keep the scene's own
    // contrast between them, with no global attenuation in either case.
    if(airMode==4)return vec4(sunlit,1.);
    // The world buffer holds display colours. Give direct light some
    // headroom on the existing sprite as in-scattering gets brighter.
    float peak=max(sunlit.r,max(sunlit.g,sunlit.b));
    float loss=room?.22*litFraction*extinction:max(.8*extinction,peak);
    return vec4(sunlit,1.-min(loss,.5));
}

// Clip the viewing ray to a compact scattering region around the lamp.
// Visibility comes from the very same static and moving triangle cubes
// as the surface pass. The point in the air has no receiver normal.
vec3 pointAir(vec3 fromLight,float radius,float reach,vec4 slots,bool cursor,float falloff,float tap) {
    float middle=-dot(fromLight,eye);
    float r2=radius*radius;
    float chord=r2-dot(fromLight,fromLight)+middle*middle;
    if(chord<=0.)return vec3(0.);
    float extent=sqrt(chord);
    float lo=max(0.,middle-extent),hi=min(reach,middle+extent);
    if(hi<=lo)return vec3(0.);
    // Keep the larger cursor volume finely sampled as it crosses an edge.
    int steps=cursor?12:8;
    float stepSize=(hi-lo)/float(steps);
    vec3 total=vec3(0.);
    float mass=exp(-falloff*(lo+.5*stepSize));
    float ratio=exp(-falloff*stepSize);
    for(int j=0;j<steps;j++) {
        float weight=mass;
        mass*=ratio;
        float d=lo+(float(j)+.5)*stepSize;
        vec3 p=fromLight+d*eye;
        vec3 trans=vec3(1.);
        if(occlude!=0) {
            if(cursor) {
                vec3 uv=cube(p,tap,vec3(count>1?4.:1.,bias.z,params.w),vec3(0.));
                if(uv.z>SAMPLE(areaA,uv.xy).r)continue;
                trans=movingLight(SAMPLE(areaB,uv.xy),uv.z,filters.y);
            } else {
                if(slots.x>=0.) {
                    vec3 uv=cube(p,slots.x,localGrid.xyz,vec3(0.));
                    if(uv.z>SAMPLE(fixtures,uv.xy).r)continue;
                }
                if(slots.y>=0.) {
                    vec3 uv=cube(p,slots.y,movingGrid,vec3(0.));
                    trans=mix(vec3(1.),movingLight(SAMPLE(poses,uv.xy),uv.z,filters.z),slots.z);
                }
            }
        }
        if(underground!=0 && (!cursor || count==1))
            trans*=emissionProfile(vec3(p.xy,p.z/params.x),cursor?5.:slots.w).rgb;
        float distance2=dot(p,p);
        float fall=max(0.,1.-distance2/r2);
        total+=weight*trans*fall*fall/(1.+distance2/210.);
    }
    return total*stepSize;
}
vec4 lightInAir(vec3 point,vec3 units,float above,vec3 incident,vec4 moment) {
    vec3 axis=eye/units;
    bool room=airInside!=0;
    float height=max(0.,room?point.z:above);
    // Physical distance. The room has a ceiling at Z=48 stored units.
    // Outdoors the mist thins above the local ground, even on a hill.
    float reach=room?(48.-height)/max(.001,axis.z):(48.-height*units.z)/max(.001,eye.z);
    reach=min(room?64.:72.,reach);
    if(reach<=.001)return vec4(0.,0.,0.,1.);
    // Physical height above the local terrain sets the density at
    // the surface. Integrate the same exponential along the view ray.
    // Interior air stays uniform for the fitted window traversal.
    float depth=room?0.:max(0.,eye.z)/28.;
    float lengthInAir=depth*reach<.001?reach:(1.-exp(-depth*reach))/depth;
    float density=room?1.:exp(-height*units.z/28.);
    float strength=room?(airMode==1?.044:.19):(airMode==1?.064:.30);
    float extinction=1.-exp(-strength*lengthInAir*density/48.);
    vec4 sky=vec4(0.,0.,0.,1.);
    if(airScope<=1)sky=sunAir(point,axis,reach,extinction,room,depth);
    vec3 local=vec3(0.);
    if(count>0 && (airScope==0 || airScope==2)) {
        // One center for the live cursor. Only the mine comparison uses four taps.
        int taps=underground!=0 && count>1?4:1;
        vec3 cursor=vec3(0.);
        for(int i=0;i<taps;i++) {
            int k=4*i;
            vec3 flux=taps>1?handFlux(float(k)):vec3(1.);
            cursor+=flux*pointAir((point-lights[k])*units,48.,reach,vec4(0.),true,depth,float(k));
        }
        local+=vec3(1.,.74,.43)*(center.w*cursor/float(taps));
    }
    if(fixedCount>0 && (airScope==0 || airScope==3)) {
        // Each fixture list is conservative at the ray midpoint. Limit
        // the radius by the remaining margin to avoid tile-boundary seams.
        // Extra reach for the sun must not narrow the fixture volumes.
        float localReach=room?reach:min(reach,48.);
        vec2 cells=nearby(point+.5*localReach*axis);
        for(int j=0;j<int(cells.y);j++) {
            float address=cells.x+3.*float(j);
            vec4 source=entry(address);
            float radius=min(34.,source.w-.5*localReach);
            if(radius<=.5)continue;
            vec3 offset=(point-source.xyz)*units;
            vec3 nearest=offset+eye*clamp(-dot(offset,eye),0.,localReach);
            if(dot(nearest,nearest)>=radius*radius)continue;
            vec4 slots=entry(address+2.);
            if(slots.x< -1.)continue;
            local+=entry(address+1.).rgb*pointAir(offset,radius,localReach,slots,false,depth,0.);
        }
    }
    // A surface probe estimates the local incoming field, not a full
    // volume. Confine it to the first few physical units of the eye ray.
    // The first angular moment supplies a weak forward phase response.
    if(airScope==0 || airScope==4){
        float thickness=(1.-exp(-reach*(depth+.10)))/(depth+.10);
        float phase=1.-.35*clamp(dot(moment.xyz,eye)/max(.0001,moment.w),-1.,1.);
        local+=incident*(phase*thickness);
    }
    local*=extinction/max(.01,lengthInAir);
    if(airMode==4)local*=.25; // Keep point sources subordinate to the sun.
    sky.rgb+=local/(1.+2.*max(local.x,max(local.y,local.z)));
    // Scale the finished beams after the local highlight limit. Leave
    // transmittance, surface lighting and shadow contrast untouched.
    if(airMode==4)sky.rgb*=.25;
    return sky;
}
";
}
