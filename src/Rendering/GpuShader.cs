namespace StardewPBR;

// Legacy DesktopGL on macOS and the GL 3.2 path use the same equations.
// Cube orientation is the one in DepthField.Lamp, including the +/-Z caps.
internal static partial class GpuShader
{
    internal const string Lookup=@"uniform sampler2D lightTable, poses;
uniform vec3 tableSize,movingGrid;
uniform int underground;
// Share attenuation between the direct pass and cascade senders. Leave
// headroom at the socket while giving oblique pools a longer shoulder.
float fixtureEnergy(float fall,float d2) {
    // Underground, soften the hot spot and spread a greater fraction of
    // the light to the outer floor. Keep the socket's finite reach.
    if(underground!=0)return .53*fall*sqrt(fall)/(1.+d2/6650.);
    return 1.45*fall*fall/(1.+d2/2050.);
}
float floorFill(){return underground!=0?.18:.10;}
uniform vec4 tileGrid;
vec4 entry(float address) {
    return SAMPLE(lightTable,(vec2(mod(address,tableSize.x),floor(address/tableSize.x))+.5)/tableSize.xy);
}
"+MineEmission.Shader+@"
vec4 neighborhood(vec3 point) {
    vec2 tile=floor(point.xy/tableSize.z)-tileGrid.xy;
    if(any(lessThan(tile,vec2(0.))) || any(greaterThanEqual(tile,tileGrid.zw)))return vec4(0.);
    return entry(tile.x+tile.y*tileGrid.z);
}
vec2 nearby(vec3 point){return neighborhood(point).xy;}
";
    internal const string Cube=@"// Atlas columns contain complete 3x2 cubes. Clamp to the texel centres
// within this face, even for exactly diagonal rays on two cube faces.
vec3 cube(vec3 v,float slot,vec3 grid,vec3 plane) {
    vec3 a=abs(v);
    float d=max(a.x,max(a.y,a.z));
    const float farDepth=224.; // DepthField.Far
    if(d<=.25 || d>=farDepth)return vec3(0.0,0.0,-1.0);
    vec2 face,uv,tangent;
    if(a.x>=a.y && a.x>=a.z) {
        face=vec2(v.x<0.0?1.0:0.0,0.0);
        uv=vec2(v.x<0.0?v.y:-v.y,-v.z);
        tangent=vec2(v.x<0.0?plane.y:-plane.y,-plane.z);
    } else if(a.y>=a.z) {
        face=v.y<0.0?vec2(0.0,1.0):vec2(2.0,0.0);
        uv=vec2(v.y<0.0?-v.x:v.x,-v.z);
        tangent=vec2(v.y<0.0?-plane.x:plane.x,-plane.z);
    } else {
        face=vec2(v.z<0.0?2.0:1.0,1.0);
        uv=vec2(v.z<0.0?v.x:-v.x,-v.y);
        tangent=vec2(v.z<0.0?plane.x:-plane.x,-plane.y);
    }
    // A low torch sees many ground pixels through a single shadow texel.
    // Intersect the texel-centre ray with the geometric receiver plane.
    // Perspective depth is linear in reciprocal distance. Only compensate
    // toward the light, retaining the original guard on the opposite edge.
    vec2 projected=uv/d;
    vec2 tap=(clamp(floor((.5+.5*projected)*grid.z),0.,grid.z-1.)+.5)/grid.z;
    float invDepth=1./d;
    float facing=dot(v,plane);
    if(facing<-.0001)
        invDepth+=max(0.,dot(2.*tap-1.-projected,tangent)/facing);
    vec2 tile=vec2(mod(slot,grid.x),floor(slot/grid.x));
    vec2 st=(tile+(face+tap)/vec2(3.0,2.0))/grid.xy;
    return vec3(st,farDepth/(farDepth-.25)*(1.0-.25*invDepth)-.25*(.14+d/grid.z)/(d*d));
}
";
    internal const string ShadowFilter=@"// Filter the visibility of each tap separately. Filtering depth itself
// would interpolate across holes in the mesh.
vec3 transmitted(vec4 stored) {
    return vec3(floor(stored.b/256.),mod(stored.b,256.),stored.a)/255.;
}
vec3 movingLight(vec4 stored,float receiver,float filtered) {
    if(receiver>stored.r)return vec3(0.);
    if(filtered>0. && receiver>stored.g)return transmitted(stored);
    return vec3(1.);
}
vec3 solarLoss(vec4 depth,float receiver,float delta,float filtered) {
    vec3 loss=vec3(depth.r<1.?smoothstep(.4*delta,1.25*delta,receiver-depth.r):0.);
    if(filtered>0. && depth.g<1.)
        loss=max(loss,(1.-transmitted(depth))*smoothstep(.4*delta,1.25*delta,receiver-depth.g));
    return loss;
}
";
    internal const string Vertex=@"void main() {
        gl_Position=vec4(gl_VertexID==1?3.0:-1.0,gl_VertexID==2?3.0:-1.0,0.0,1.0);
    }";
    internal static readonly string Fragment=ReceiverTag.Shader+@"
uniform int cursorField,lightLayers,areaLayers;
uniform sampler2D sentLight, receivers, sunA, sunB, areaA, areaB, fixtures, visibilityMap;
uniform mat4 sunlightA, sunlightB;
uniform vec3 stepXA, stepYA, stepXB, stepYB;
uniform vec3 bias, eye, ambient, beam, sunDir, dims, patchOffset, skyRadiance;
uniform vec3 filters;
uniform vec4 center; // cursor position and linear light gain
uniform vec3 orb; // physical radius, luminous core radius, image stretch or zero
uniform vec4 rect, params, localGrid, sunSize;
uniform vec4 probeGrid;
"+Lookup+Gather+WindowLight.Shader+SurfaceRadiometry.DisplayShader+@"
uniform int count, fixedCount, reflectorCount, preview, crop, occlude, aoPercent, inspectAO, windowRoom;
uniform vec4 ceilingSource; // count, elevation, reserved, footprint
uniform vec3 panelColor;
uniform vec4 panelCenters[32]; // center, fitted width, radiance per color unit
vec4 field(vec2 p, float channel) {
    return SAMPLE(receivers,(p*vec2(6.0,1.0)+vec2(channel+.5,.5))/dims.xy);
}
"+ShadowFilter+@"
vec3 sunShade(sampler2D tex,mat4 matrix,vec3 point,float delta,vec2 size,vec3 plane,vec3 dx,vec3 dy,float filtered) {
    if(delta<0.)return vec3(0.);
    vec3 q=(matrix*vec4(point,1.)).xyz*.5+.5;
    if(any(lessThan(q.xy,vec2(0.))) || any(greaterThanEqual(q.xy,vec2(1.))))return vec3(0.);
    vec2 pixel=q.xy*size-.5;
    vec2 uv=floor(pixel)+.5;
    float wx[6],wy[6];
    vec2 total=vec2(0.);
    for(int i=0;i<6;i++) {
        vec2 d=(vec2(float(i)-2.)-fract(pixel))/3.;
        vec2 w=1.-d*d;
        w=w*w*w;
        total+=w;wx[i]=w.x;wy[i]=w.y;
    }
    // Evaluate the receiver at each texel centre. At grazing angles,
    // even adjacent samples on the same floor differ substantially in depth.
    vec2 slope=vec2(dot(plane,dx),dot(plane,dy));
    vec3 shade=vec3(0.);
    for(int y=0;y<6;y++)for(int x=0;x<6;x++) {
        vec2 tap=uv+vec2(float(x)-2.,float(y)-2.);
        vec4 depth=SAMPLE(tex,tap/size);
        float receiver=q.z+dot(slope,tap-q.xy*size);
        shade+=wx[x]*wy[y]*solarLoss(depth,receiver,delta,filtered);
    }
    return shade/(total.x*total.y);
}
"+Cube+Scattering+@"
float specular(vec3 n,vec3 l,float metal,float rough,float cosine) {
    vec3 h=l+eye;
    float nh=max(0.0,dot(n,h)*inversesqrt(max(.001,dot(h,h))));
    float alpha=clamp(rough,.06,1.0);
    float a=alpha*alpha*alpha*alpha+.006;
    float den=1.0+(a-1.0)*nh*nh;
    return min(5.0,a/(den*den)*(.017+.69*metal)*cosine);
}
// Short-range ambient occlusion from visible mesh receivers. The face normal
// keeps painted normals on a level floor from casting shadows on that floor.
float contact(vec2 q,vec3 point,vec3 face,vec3 units) {
    if(q.x<0. || q.y<0. || q.x*6.>=dims.x || q.y>=dims.z)return 0.;
    vec4 hit=field(q,0.);
    vec3 d=(hit.xyz-point)*units;
    float d2=dot(d,d)+.01;
    float cosine=clamp((dot(d,face)-.45)*inversesqrt(d2),0.,1.);
    return hit.w<=0.?0.:cosine*(1.-smoothstep(4.,324.,d2));
}
// Keep the strongest horizon along a direction so a wall visible in
// several rings does not count as several independent occluders.
float horizon(vec2 p,vec2 stepDir,vec3 point,vec3 face,vec3 units) {
    float nearHit=contact(p+stepDir,point,face,units);
    float midHit=contact(p+stepDir*2.,point,face,units);
    float farHit=contact(p+stepDir*4.,point,face,units);
    return max(nearHit,max(.83*midHit,.55*farHit));
}
float ambientCover(vec2 p,vec3 point,vec3 face,vec3 units) {
    // Behind the moving farmer the extra buffer rows use patch-relative Y.
    if(p.y>=dims.z)p.y-=dims.z-rect.y;
    float cover=.125*(horizon(p,vec2(-2.,0.),point,face,units)+horizon(p,vec2(2.,0.),point,face,units)+
        horizon(p,vec2(0.,-2.),point,face,units)+horizon(p,vec2(0.,2.),point,face,units)+
        horizon(p,vec2(-1.,-1.),point,face,units)+horizon(p,vec2(1.,-1.),point,face,units)+
        horizon(p,vec2(-1.,1.),point,face,units)+horizon(p,vec2(1.,1.),point,face,units));
    return cover;
}
// The map stores unweighted cover and the geometric face. Use the lightmap
// lab's 3x3 tent filter and normal threshold. Here a receiver's plane and
// surface type separate neighboring objects in place of baked UV charts.
vec4 coverAt(vec2 p) {
    return SAMPLE(visibilityMap,(p+.5)/vec2(dims.x/6.,dims.y*float(lightLayers)));
}
float ambientVisibility(vec2 p,vec4 position,vec3 face,vec3 units) {
    if(occlude==0 || aoPercent==0)return 1.;
    float sum=4.*coverAt(p).w,weights=4.;
    if(p.y>=dims.z)p.y-=dims.z-rect.y;
    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++) {
        if(x==0 && y==0)continue;
        vec2 q=p+vec2(float(x),float(y));
        if(q.x<0. || q.x*6.>=dims.x || q.y<0. || q.y>=dims.z)continue;
        vec4 tap=coverAt(q);
        if(dot(areaLayers!=0?field(q,2.).xyz:tap.xyz,face)<.9)continue;
        vec4 other=field(q,0.);
        vec3 d=(other.xyz-position.xyz)*units;
        if(other.w!=position.w || dot(d,d)>12. || abs(dot(d,face))>.65)continue;
        float weight=x==0 || y==0?2.:1.;
        sum+=weight*tap.w;
        weights+=weight;
    }
    return exp2(-.018*float(aoPercent)*sum/weights);
}
void main() {
    vec2 p=floor(gl_FragCoord.xy);
    if(preview==3) {
        vec4 samplePoint=field(p,0.);
        vec3 plane=field(p,2.).xyz;
        float cover=samplePoint.w>0.?ambientCover(p,samplePoint.xyz,plane,vec3(1.,1.,params.x)):0.;
        MULT=vec4(plane,cover);
        return;
    }
    if(preview==2) {
        vec2 uv=p*vec2(2.0,1.0)+vec2(.5);
        vec4 norm=SAMPLE(receivers,uv/dims.xy);
        vec4 material=SAMPLE(receivers,(uv+vec2(1.0,0.0))/dims.xy);
        float gain=1.0, shine=0.0;
        if(dot(norm.xyz,norm.xyz)>0.0) {

            vec2 offset=(center.xyz.xy-gl_FragCoord.xy*material.z)/center.z;
            float fall=max(0.0,1.0-dot(offset,offset));
            bool portrait=material.w>0.;
            float height=portrait?max(.18,.34-(material.w-1.)/center.z):.96;
            vec3 l=normalize(vec3(offset,height));
            float nl=max(0.0,dot(norm.xyz,l));
            float spec=specular(norm.xyz,l,norm.w,material.x,nl);
            float reflection=material.y>.5?min(.82,spec*.24):
                norm.w>.9?min(.47,spec*.14):min(.20,spec*.068);
            gain=min(1.0,.86+fall*nl*.16);
            if(material.x!=1.0)shine+=fall*(nl*.027+reflection);
            if(portrait) {
                float key=max(0.,dot(norm.xyz,vec3(-.48,-.60,.64)));
                gain=min(1.,.59+.34*key+.26*fall*nl);
                shine=.026*key+fall*(.04*nl+min(.12,.42*spec));
            }
        }
        MULT=vec4(vec3(mix(1.0,gain,dims.z)),1.0);
        ADD=vec4(vec3(1.0,.78,.52)*shine*dims.z,1.0);
        return;
    }
    if(crop==1) {
        vec2 shifted=rect.xy+floor((p-patchOffset.xy)*.25);
        p=rect.xy+floor(p*.25);
        if(all(greaterThanEqual(shifted,rect.xy)) && all(lessThan(shifted,rect.zw)) &&
           field(shifted,0.0).w==rxPatch)p=shifted;
        else if(field(p,0.0).w==rxPatch)p.y+=dims.z-rect.y;
    } else if(all(greaterThanEqual(p,rect.xy)) && all(lessThan(p,rect.zw))) {
        MULT=vec4(0.0);ADD=vec4(0.0);return;
    }
    vec4 pos=field(p,0.0), ink=field(p,3.0), glow=field(p,4.0);
    if(pos.w==rxEmpty) {
        // No receiver in the cutaway outside a room.
        MULT=vec4(inspectAO!=0 || inspectLight>=4 || (inspectLight==0 && airMode==3)?vec3(0.):glow.rgb/255.0,1.0);
        ADD=vec4(0.0);
        return;
    }
    vec4 normal=field(p,1.0),face=field(p,2.0);
    vec3 n=normal.xyz;
    bool actor=movingReceiver(pos.w), cliff=pos.w==rxCliff;
    vec3 units=vec3(1.0,1.0,params.x);
    vec3 point=pos.xyz;
    if(probeGrid.z>0.) {
        // The chart samples native artwork at (2,2) + spacing * index.
        // Preserve that origin at every pitch, even after orbit rotation.
        vec2 art=vec2(point.x,point.y-point.z);
        vec3 result=vec3(0.);
        if(!actor && all(greaterThanEqual(art,vec2(0.))) && all(lessThan(art,chart.xy*4.))) {
            vec2 probe=clamp(floor((art-2.5)/probeGrid.z+.5),vec2(0.),probeGrid.xy-1.);
            vec4 hit=SAMPLE(sentLight,(probe+.5)/probeGrid.xy);
            // Fixed display exposure reveals weak returns without feeding
            // the review slider or the diagnostic colors into the solver.
            vec3 light=32.*hit.rgb;
            result=probeGrid.w>=2.?vec3(hit.a-1.):light/(1.+max(light.r,max(light.g,light.b)));
            if(hit.a<.5)result=vec3(.13,.04,.18);
            else if(mod(probeGrid.w,2.)>.5 && all(equal(floor(art),probe*probeGrid.z+2.)))
                result=vec3(.65,1.,1.);
        }
        MULT=preview!=0?vec4(result,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(result,1.);
        return;
    }
    float day=localGrid.w;
    float visibility=ambientVisibility(p,pos,face.xyz,units);
    if(inspectAO!=0) {
        // Replace the native RGB using the existing multiply and additive targets.
        MULT=preview!=0?vec4(vec3(visibility),1.):vec4(0.,0.,0.,1.);
        ADD=vec4(vec3(visibility),1.);
        return;
    }
    vec4 contact=cameraReady!=0?SAMPLE(closeBounce,(p+.5)/vec2(dims.x/6.,dims.y)):vec4(0.);
    if(contact.a!=0. && inspectLight>=1 && inspectLight<=3) {
        // Direct, reflected and outgoing are all stored in linear units.
        // Apply exactly the camera transform, with no artistic overlays.
        vec3 result=displayRGB(contact.rgb);
        MULT=preview!=0?vec4(result,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(result,1.);
        return;
    }
    vec3 factor=ambient*visibility,shine=glow.xyz;
    if(day>0.) {
        float tilt=clamp(.5+.5*n.z,0.,1.);
        vec3 fill=mix(vec3(1.13,.82,.67),vec3(.805,.928,1.12),tilt);
        factor*=mix(vec3(1.),fill*.69,day);
    }
    vec3 sunlightMask=vec3(0.);
    float incidence=dot(n,sunDir);
    if((contact.a==0. || inspectLight!=0) && dot(beam,beam)>0.0 && (incidence>0. || !actor)) {
        vec3 light=vec3(1.);
        if(occlude!=0) {
            // Small moving parts use their normal offset. On stationary
            // surfaces project the receiving plane through adjacent taps.
            vec3 samplePoint=actor?point+.40*face.xyz/units:point;
            vec3 plane=actor?vec3(0.):face.xyz/max(.1,dot(face.xyz,sunDir));
            vec3 land=sunShade(sunA,sunlightA,samplePoint,bias.x,sunSize.xy,plane,stepXA,stepYA,0.);
            vec3 moving=sunShade(sunB,sunlightB,samplePoint,bias.y,sunSize.zw,plane,stepXB,stepYB,filters.x);
            light=1.-max(land,moving);
        }
        float facing=cliff?smoothstep(0.0,.125,dot(face.xyz,sunDir)):1.0;
        light*=throughPane(point,false);
        sunlightMask=light;
        factor+=light*beam*mix(vec3(1.),vec3(.935,.91,.86),day)*(max(0.0,incidence)*facing);
        shine+=light*field(p,5.0).xyz;
    }
    // Reuse the receiver and both real shadow atlases in the same draw.
    if(inspectLight>=4 && inspectLight<=6) {
        vec3 result=vec3(sunlightMask);
        if(inspectLight==5)result=vec3(clamp(.16+point.z*params.x/128.,0.,1.));
        if(inspectLight==6) {
            vec3 reflection=mod(floor(max(0.,-ink.w-1.)/vec3(1.,256.,65536.)),256.);
            result=(field(p,5.).rgb*sunlightMask+(pos.w==rxWater?reflection:vec3(0.)))/255.;
        }
        MULT=preview!=0?vec4(result,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(result,1.);
        return;
    }
    vec3 cursorPass=vec3(0.);
    vec3 delta=(center.xyz-point)*units;
    vec3 diffuse=vec3(0.0),extra=vec3(0.0);
    if(count>0 && dot(delta,delta)<params.z*params.z && (actor || face.z<.999 || point.z<center.z)) {
        vec3 ray=delta;
        float d2=dot(ray,ray);
        float fall=1.0-d2/17689.0;
        if(fall>0.0 && d2>=.0001) {
            float d=sqrt(d2);
            vec3 l=ray/d;
            float nl=max(0.0,dot(n,l));
            if(cliff)nl*=smoothstep(0.0,.125,dot(face.xyz,l));
            vec3 passLight=vec3(1.);
            if(cursorField!=0)passLight=coverAt(p).rgb;
            else if(occlude!=0) {
                vec3 uv=cube(-ray+face.xyz*(.12+d/params.w),0.,vec3(1.,bias.z,params.w),face.xyz);
                passLight=uv.z>SAMPLE(areaA,uv.xy).r?vec3(0.):movingLight(SAMPLE(areaB,uv.xy),uv.z,filters.y);
            }
            if(inspectLight==7)cursorPass+=passLight;
            float energy=1.82*fall*sqrt(fall)/(1.0+d2/3800.0);
            float dull=actor?.14+.92*nl:(cliff?0.0:.10)+nl*(.94-.45*normal.w);
            float shineAmount=actor && normal.w==0.0?0.0:128.0*specular(n,l,normal.w,face.w,nl)*energy;
            if(!actor && !cliff) {
                vec2 screen=vec2(ray.x,ray.y-ray.z/params.x);
                float halo=max(0.0,1.0-dot(screen,screen)/92.0)*max(0.0,1.0-abs(d-18.0)/12.0);
                shineAmount+=18.0*halo*halo;
            }
            vec3 tint=passLight*vec3(1.0,.74,.43)*(center.w);
            if(underground!=0)tint*=emissionProfile(point-center.xyz,5.).rgb;
            diffuse+=tint*dull*energy;
            extra+=tint*shineAmount;
        }
    }
    if(inspectLight==7){
        MULT=preview!=0?vec4(cursorPass,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(cursorPass,1.);
        return;
    }
    // Retain headroom over bright outdoor albedo after the clock-adjusted gain.
    diffuse*=mix(1.,.49,day);
    extra*=mix(1.,.58,day*smoothstep(.12,.57,face.w));
    vec3 cursorDiffuse=diffuse,cursorSpec=extra;
    vec3 spill=vec3(0.),bounce=vec3(0.);
    // The coarse distant direct term contains only stationary depth.
    // A light with posed casters (including breakable rocks) must be
    // resolved here, even on a flat floor far from the light.
    vec4 group=fixedCount+reflectorCount>0?neighborhood(point):vec4(0.);
    float baked=0.;
    vec4 moment=vec4(0.);
    vec3 indirectAir=vec3(0.);
    if(chart.z>0. && (contact.a==0. || airMode!=0)) {
        // Moving silhouettes can project over distant surfaces. Keep their
        // own world XY and use their physical support for the chart lookup.
        vec3 samplePoint=actor?vec3(point.xy,glow.w):point;
        vec3 plane=actor?vec3(0.,0.,1.):face.xyz;
        float cover;
        gatherLight(samplePoint,plane,spill,bounce,baked,moment,cover);
        if(actor)bounce*=1./(1.+max(0.,point.z-glow.w)*params.x*.035);
        // Diffuse light from the open sky travels through the same angular
        // intervals as surface bounce. Occluded directions contribute only
        // the reflected colors already gathered above. The upper hemisphere
        // exposes half as much of a vertical face as an upward one.
        // The rays march along the horizon. A distant fence can hide
        // that band without hiding the zenith. Use local mesh visibility
        // for the upper cap, also attenuating it at close contacts.
        float skyView=mix(1.-cover,visibility,.35)*visibility;
        vec3 skyLight=skyRadiance*skyView*clamp(.5+.5*face.z,0.,1.);
        bounce+=skyLight;
        moment+=vec4(0.,0.,.5,1.)*dot(skyLight,vec3(.2126,.7152,.0722));
        // Enclosed rooms start with their direct illumination. The chart
        // sees across cutaway walls and overestimates their indirect term.
        // Fade in just the measured return, leaving the sun and lamps live.
        if(gridRoom!=0){bounce=vec3(0.);moment=vec4(0.);}
        // Match the surface gather on the exposed side. Never apply the
        // directional correction of the floor behind a body to its shirt.
        if(volumeCount.x>0. && all(greaterThanEqual(point.xy,volumeRegion.xy)) &&
           all(lessThan(point.xy,volumeRegion.zw))){
            vec3 outside=point+face.xyz*.3/units;
            float fieldWeight=previousGrid!=0?1.:volumePack.z;
            bounce=mix(bounce,cubeContribution(outside,face.xyz),fieldWeight);
            moment*=1.-fieldWeight;
        }
        // Translucent contact scatter is local and follows the moving body
        // even while the next set of neighboring probes is being solved.
        if(group.w>0. && !actor && indirectPercent!=0 && (inspectLight==0 || inspectLight==2))
            bounce+=slimeReturn(point,plane,group,moment);
        // Scatter incident energy in the boundary layer before the
        // receiving surface applies its own material response.
        indirectAir=bounce;
        bounce=receiveLight(bounce,moment,plane,n,clamp(normal.w,0.,1.),clamp(face.w,0.,1.));
        // Exact direct shading on steep, metallic or disoccluded faces.
        // A removed light may still be in the previous probe image until
        // its patch is traced again. Never reuse it on a now-empty tile.
        if(group.y==0. || group.z>0. || actor || ink.w>=0. || face.z<.98 || normal.w>.05 || dot(n,face.xyz)<.97) {
            spill=vec3(0.);baked=0.;
        }
    }
    float exposure=mix(1.,.53,day);
    diffuse+=spill*exposure;
    float blockedPower=0.;
    vec3 emission=vec3(0.);
    if(underground!=0 && count>0 && inspectLight==0)
        emission+=vec3(98.,72.,37.)*center.w*emitterView(point-center.xyz,eye/units,5.);
    vec2 span=group.xy;
    for(int j=0;j<int(span.y);j++) {
        float address=span.x+float(j)*3.;
        vec4 source=entry(address),color=entry(address+1.);
        vec3 ray=(source.xyz-point)*units;
        float d2=dot(ray,ray),fall=1.0-d2/(source.w*source.w);
        if(fall<=0.0 || d2<.0001 || (ink.w>=0.0 && ink.w==color.w))continue;
        vec4 slots=entry(address+2.);
        if(contact.a!=0. && slots.w==8.)continue;
        vec4 profile=vec4(1.,1.,1.,0.);
        if(underground!=0 && slots.w>=1.) {
            vec3 local=point-source.xyz;
            profile=emissionProfile(local,slots.w);
            if(inspectLight==0 && fract(slots.w)<=.125) {
                float kind=floor(slots.w);
                // Only the first sample draws the volume. Recover the total
                // source flux before applying the actual texture to the core.
                vec3 rgb=color.rgb;
                if(fract(slots.w)>0.)rgb/=entry(profileStart(kind)+85.).rgb;
                vec3 fuel=rgb/max(.001,max(rgb.r,max(rgb.g,rgb.b)));
                vec3 origin=sourceLocal(local,slots.w);
                if(kind==2. && !actor && d2<64. && contact.a==0.)
                    emission+=glassLight(origin)*fuel*min(1.,rgb.r)*172.;
                if((kind==3. || kind==4.) && d2<6400.)
                    emission+=emitterView(origin,eye/units,kind)*fuel*min(1.,rgb.r)*166.;
                if((kind==1. || kind==7.) && !actor && d2<36.) {
                    float base=profileStart(kind);
                    vec3 q=origin/entry(base).xyz;
                    emission+=emissionVoxel(base,q).rgb*fuel*min(1.,rgb.r)*116.;
                }
            }
            color.rgb*=profile.rgb;
        }
        float fraction=source.w>0.?baked*smoothstep(28.,48.,sqrt(d2)):0.;
        if(fraction>=.9999)continue;
        vec3 l=emittingDirection(ray,profile.w,units.z);
        float nl=mineCosine(n,l,d2,units.z,slots.w);
        if(cliff)nl*=smoothstep(0.0,.125,dot(face.xyz,l));
        if(slots.w<0.){
            float slice=float(cursorField)-1.-slots.w;
            color.rgb*=coverAt(p+vec2(0.,slice*dims.y)).rgb;
        }else if(occlude!=0) {
            float offset=mix(.2,.12+sqrt(d2)/localGrid.z,day);
            if(slots.x< -1.)continue;
            if(slots.x>=0.) {
                vec3 uv=cube(-ray+face.xyz*offset,slots.x,localGrid.xyz,face.xyz);
                float visible=step(uv.z,SAMPLE(fixtures,uv.xy).r);
                if(underground!=0 && slots.w>=1. && slots.w<3. && cliff && d2<1024.) {
                    // Filter the near-field rock shadow on the receiving
                    // plane. Reproject each tap so it cannot cross atlas
                    // slots at the seams between cube faces.
                    vec3 tx=normalize(cross(face.xyz,abs(face.z)<.9?vec3(0,0,1):vec3(1,0,0)));
                    vec3 ty=cross(face.xyz,tx);
                    float sum=visible*2.;
                    for(int k=0;k<8;k++){
                        float a=.78539816*float(k);
                        vec3 dp=(tx*cos(a)+ty*sin(a))*min(1.25,.13*sqrt(d2));
                        vec3 tap=cube(-ray+face.xyz*offset+dp,slots.x,localGrid.xyz,face.xyz);
                        sum+=step(tap.z,SAMPLE(fixtures,tap.xy).r);
                    }
                    visible=mix(.1*sum,visible,smoothstep(625.,1024.,d2));
                }
                if(visible==0.)continue;
                color.rgb*=visible;
            }
            if(slots.y>=0.) {
                vec3 uv=cube(-ray+face.xyz*offset,slots.y,movingGrid,face.xyz);
                vec3 pass=mix(vec3(1.),movingLight(SAMPLE(poses,uv.xy),uv.z,filters.z),slots.z);
                // Tone compression can nearly erase the loss of one lamp
                // under several others. Track blocked direct energy from
                // actual shadow taps on the open floor, before compression.
                if(underground!=0 && !actor && !cliff && source.w>0.)
                    blockedPower+=dot(color.rgb*(1.-pass),vec3(.25,.65,.10))*
                        fixtureEnergy(fall,d2)*(floorFill()+.94*nl);
                color.rgb*=pass;
            }
        }
        if(source.w<0.0) {
            vec3 pulse=color.rgb*fall*fall*(.28+nl)/(1.0+d2/520.0);
            factor+=pulse;shine+=pulse*44.0;
        } else {
            float energy=(1.-fraction)*fixtureEnergy(fall,d2);
            diffuse+=color.rgb*energy*mix(1.,.53,day)*(actor?.14+.92*nl:(cliff?0.0:floorFill())+nl*(.94-.45*normal.w));
            if(!actor)extra+=color.rgb*128.0*specular(n,l,normal.w,face.w,nl)*energy;
        }
    }
    // The test gain affects the receiver only. The playing view uses 100%.
    // Enclosed stone returns more of the fixtures' light. Only raise
    // measured indirect illumination, preserving dark unlit passages.
    bounce*=float(indirectPercent)*(underground!=0?.013:.01);
    if(inspectLight==3) {
        // Raw static source cells, before interval tracing and temporal
        // blending. Keep probe resolution and show missing coverage as black.
        vec2 cell=floor(vec2(point.x,point.y-point.z)*.25);
        vec3 outgoing=vec3(0.);
        if(!actor && chart.z>0. && all(greaterThanEqual(cell,vec2(0.))) && all(lessThan(cell,chart.xy)))
            outgoing=SAMPLE(sentLight,(cell+.5)/chart.xy).rgb;
        MULT=preview!=0?vec4(outgoing,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(outgoing,1.);
        return;
    }
    if(inspectLight==8){
        vec3 dir=moment.w>.00001?.5+.5*moment.xyz/moment.w:vec3(0.);
        MULT=preview!=0?vec4(dir,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(dir,1.);
        return;
    }
    if(inspectLight==2) {
        MULT=preview!=0?vec4(bounce,1.):vec4(0.,0.,0.,1.);
        ADD=vec4(bounce,1.);
        return;
    }
    if(contact.a!=0. && inspectLight==0) {
        // Diffuse and emission are already material-weighted. Only
        // view-dependent reflections and overlay effects remain.
        vec3 art=mod(floor((abs(contact.a)-1.)/vec3(1.,256.,65536.)),256.);
        vec3 result=255.*displayRGB(contact.rgb+max(vec3(0.),extra+(contact.a<0.?vec3(0.):glow.xyz)+emission)/255.);
        // Factor the final colour into the live multiply and additive
        // targets without suppressing any native foreground detail.
        factor=preview!=0?vec3(0.):min(vec3(1.),result/max(vec3(1.),art));
        shine=max(vec3(0.),result-factor*art);
    } else {
    // Only unattached legacy receivers still need the shared blend targets.
    // Compress only overlapping fixture light. Preserve the hue, the
    // cursor, ambient exposure and highlight contrast of isolated lamps.
    vec3 localLight=diffuse-cursorDiffuse;
    vec3 localSpec=extra-cursorSpec;
    vec3 sum=localLight+localSpec/255.;
    float peakLight=max(sum.x,max(sum.y,sum.z));
    float surplus=max(peakLight-.8,0.);
    // Two cave lanterns frequently overlap. Leave that pool enough
    // headroom to light dark stone. The albedo-aware rolloff below
    // still protects ice, glass and other very bright materials.
    float shoulder=underground!=0?1.28:.68;
    float gainLight=1.-surplus*surplus/((shoulder+surplus)*max(peakLight,.001));
    // Restore contrast on the local direct term only. Keep the ceiling
    // return, indirect color, cursor and ambient intact in the penumbra.
    gainLight*=1.-.68*blockedPower/(.19+blockedPower);
    diffuse=cursorDiffuse+localLight*gainLight;
    extra=cursorSpec+localSpec*gainLight;
    if(inspectLight==0) {
        // The inspection view stays linear. In the live image, keep a
        // bright local lamp from bleaching already amplified colour.
        float peak=max(bounce.r,max(bounce.g,bounce.b));
        float excess=max(0.,peak-.48);
        factor+=bounce*(1.-excess*excess/((.55+excess)*max(.01,peak)));
    }
    factor+=diffuse;
    if(day>0.) {
        // Soft shoulder on illumination of a white receiver. Scale all channels
        // together before packing the live blend or multiplying preview art.
        vec3 white=factor+extra/255.;
        float peak=max(white.r,max(white.g,white.b));
        float d=max(peak-.925,0.);
        float headroom=.055+.13*(1.-clamp(face.w,0.,1.));
        float response=1.-day*d*d/((headroom+d)*max(peak,.01));
        factor*=response;
        extra*=response;
    }
    // Metering happens after the live blend. Roll off bright stone and
    // ice here, while the light still has its full range, so multiple
    // lamps cannot erase their texture before the meter sees the room.
    if(underground!=0 && !actor && pos.w!=rxWater && inspectLight==0) {
        vec3 art=preview!=0?ink.rgb:mod(floor(max(0.,-glow.w)/vec3(1.,256.,65536.)),256.);
        vec3 lit=(factor*art+extra)/255.;
        float peak=max(lit.r,max(lit.g,lit.b));
        float d=max(peak-.65,0.);
        float response=1.-d*d/((.30+d)*max(peak,.01));
        factor*=response;
        extra*=response;
    }
    // Premultiplied lake bed albedo belongs under the same diffuse
    // lighting as this receiver. Keep reflections and glints above it.
    if(!actor && glow.w>0.) {
        vec3 bed=mod(floor(glow.w/vec3(1.,256.,65536.)),256.);
        shine+=factor*bed;
    }
    if(inspectLight==0)shine+=emission;
    factor*=ink.rgb;
    shine+=extra+diffuse*(actor?0.0:params.y*24.0);
    // Meter bright window receivers including the glass itself before the
    // live blend clips them. Orbit has already multiplied in the art.
    if(windowRoom!=0 && !actor && pos.w!=rxWater && inspectLight==0) {
        vec3 art=preview!=0?vec3(1.):mod(floor(max(0.,-glow.w)/vec3(1.,256.,65536.)),256.);
        vec3 lit=(factor*art+shine)/255.;
        float peak=max(lit.r,max(lit.g,lit.b));
        float d=max(peak-.69,0.);
        float response=1.-d*d/((.24+d)*max(peak,.01));
        factor*=response;
        shine*=response;
    }
    }
    float through=roofTransmission(pos.w);
    if(through>0. && inspectLight==0) {
        // Stardew already blended the two layers. Transmit the daylight
        // at the ground behind the roof instead of projecting opaque roof
        // highlights, normals and shadows onto that entire native blend.
        vec3 base=point-vec3(0.,1.,1.)*field(p,5.).w;
        vec3 sun=beam*max(0.,sunDir.z);
        if(occlude!=0 && dot(sun,sun)>0.) {
            vec3 plane=vec3(0.,0.,1./max(.1,sunDir.z));
            vec3 land=sunShade(sunA,sunlightA,base,bias.x,sunSize.xy,plane,stepXA,stepYA,0.);
            vec3 moving=sunShade(sunB,sunlightB,base,bias.y,sunSize.zw,plane,stepXB,stepYB,filters.x);
            sun*=1.-max(land,moving);
        }
        factor=mix(factor,displayRGB(ambient+skyRadiance+sun),through);
        shine*=1.-through;
    }
    // The exterior has already been shaded in Farm coordinates. It is a
    // view through the glass, never a light on the room's sender chart.
    if(pos.w==rxWindow && inspectLight==0) {
        factor=vec3(0.);
        shine=glow.rgb;
    }
    if(airMode!=0 && inspectLight==0) {
        float above=actor?max(point.z-glow.w,0.):field(p,5.).w;
        vec4 air=lightInAir(point,units,above,indirectAir*float(indirectPercent)*.01,moment);
        if(airMode==3) {
            vec3 only=air.rgb*2.5;
            MULT=preview!=0?vec4(only,1.):vec4(0.,0.,0.,1.);
            ADD=vec4(only,1.);
            return;
        }
        factor*=air.a;
        shine=shine*air.a+255.*air.rgb;
    }
    // Trace toward the eye from the nearest visible receiver. Both
    // cameras use physical units here. The lamp can pass behind a chair
    // or skim a wall without painting its silhouette onto the foreground.
    if(center.w>0. && orb.z>0. && inspectLight==0 && count>0) {
        float along=dot(delta,eye);
        vec3 perpendicular=delta-eye*along;
        float r2=dot(perpendicular,perpendicular);
        float chord2=orb.x*orb.x-r2;
        if(chord2>0.) {
            float halfChord=sqrt(chord2);
            float visible=clamp(along+halfChord,0.,2.*halfChord);
            // Compensate for the camera stretching native artwork in Y.
            // Keep the physical chord for occlusion and a round image.
            float v2=perpendicular.z*perpendicular.z/max(.0001,1.-eye.z*eye.z);
            float radius=sqrt(r2+(orb.z*orb.z-1.)*v2);
            float opacity=smoothstep(0.,1.65,visible)*(1.-smoothstep(orb.x-.4,orb.x,radius));
            float core=1.-smoothstep(orb.y*.65,orb.x,radius);
            vec3 body=mix(vec3(242.,100.,19.),vec3(255.,242.,172.),core);
            factor*=1.-opacity;
            shine=mix(shine,body*min(1.6,2.*center.w),opacity);
        }
    }
    // The ceiling is normally a cutaway. Show its physical footprint
    // only during isolation, using the same orthographic ray as the orb.
    if(ceilingSource.x>0. && eye.z>.001 && point.z<ceilingSource.y && inspectLight==0) {
        vec2 contact=point.xy+eye.xy*((ceilingSource.y-point.z)*params.x/eye.z);
        for(int i=0;i<int(ceilingSource.x);i++) {
            vec2 q=abs(contact-panelCenters[i].xy)*2./panelCenters[i].z;
            float d=max(q.x,q.y);
            if(ceilingSource.w==1.)d=max(q.x,q.y/.22);
            if(ceilingSource.w==2.)d=max(q.x,abs(q.y-.30)/.18);
            if(ceilingSource.w==3.)d=abs(length(q)-.59)/.18;
            if(d<=1.) {
                factor=vec3(0.);
                vec3 radiance=panelColor*panelCenters[i].w;
                shine=255.*displayRGB(radiance);
                break;
            }
        }
    }
    if(preview!=0) {
        MULT=vec4((factor+shine)/255.0,1.0);ADD=vec4(0.0);return;
    }
    float gain=clamp(min(factor.x,min(factor.y,factor.z)),0.0,1.0);
    vec3 residue=factor-gain;
    if(!actor && windowRoom==0)shine+=80.0*max(vec3(0.0),residue-1.0);
    MULT=vec4(residue,1.0-gain);
    ADD=vec4(shine/255.0,1.0);
}";
}
