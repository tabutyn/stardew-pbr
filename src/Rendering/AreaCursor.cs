using System.Numerics;

namespace StardewPBR;

// A single omnidirectional emitter. Its shadow depth is rasterized once per
// caster layer. The four receiver cascades integrate transport over the source
// instead of submitting the world once per light sample.
internal sealed unsafe partial class ShadowDevice
{
    readonly Image cursorOdd=new(),cursorEven=new(),cursorFilm=new(),cursorChart=new();
    uint cursorProgram;
    readonly Dictionary<string,int> cursorUniforms=new();
    int K(string name)
    {
        if(!cursorUniforms.TryGetValue(name,out int id))cursorUniforms[name]=id=Location(cursorProgram,name);
        return id;
    }
    float cursorRadius;
    long cursorVersion,filmVersion=-1,chartVersion=-1,filmRevision;
    WeakReference<GpuFrame>? cursorFrame;
    Vector3 filmSource,chartSource;
    float filmScale,chartScale;
    bool filmCover;
    int chartX,chartY;
    // Limit full-resolution area solves on heavily decorated maps. Additional
    // fixtures keep their original cached shadow and cascade bounce.
    const int MaxFires=4;
    readonly List<int> fires=new(MaxFires);
    readonly Image fireChart=new();
    internal int FireFields=>fires.Count;
    internal int FireSolves {get;private set;}
    long fireVersion,fireSend=-1,fireFilm=-1,lastFireFrame;
    bool fireLayout;
    readonly (Vector3 Point,int Static,int Moving,float Weight)[] fireKeys=new (Vector3,int,int,float)[MaxFires];
    void SelectFires(GpuFrame data,bool depthChanged)
    {
        int previous=fires.Count;
        int count=0;
        fireLayout=false;
        if(data.Shadows && data.Settings.On(RenderFeature.SoftShadows))
        {
            for(int i=0;i<data.Fixtures.Count && count<MaxFires && (count+2)*data.Rows<=4096;i++)
            {
                var e=data.Fixtures[i];
                if(!e.Hearth || e.Reach<=0 || e.Reach>134 || landSlots[i]< -1 ||
                    landSlots[i]<0 && actorSlots[i]<0)continue;
                var key=(e.Point,landSlots[i],actorSlots[i],fades[i]);
                if(count>=previous){fires.Add(i);fireLayout=true;}
                else if(fires[count]!=i){fires[count]=i;fireLayout=true;}
                if(fireKeys[count]!=key)
                {
                    // An actual move invalidates the sender patch immediately.
                    if(fireKeys[count].Point!=e.Point)fireLayout=true;
                    fireKeys[count]=key;depthChanged=true;
                }
                count++;
            }
        }
        if(count<previous){fires.RemoveRange(count,previous-count);fireLayout=true;}
        if(fireLayout || depthChanged && count!=0)fireVersion++;
    }
    void FireSenders(GpuFrame data,bool reset)
    {
        if(!reset && fireSend==fireVersion)return;
        if(!reset && !fireLayout && fires.Count>0 && frame-lastFireFrame<6){PendingLights=true;return;}
        fireSend=fireVersion;lastFireFrame=frame;
        if(fires.Count==0)return;
        int w=71,h=2*(1+(int)MathF.Ceiling(34*data.Scale.ProjectedRadius))+1;
        Unit(9);bindTexture(Texture,geometry.Id);
        Unit(6);bindTexture(Texture,field.Id);
        for(int j=0;j<fires.Count;j++)
        {
            SolveFiniteLight(data,fireChart,w,h,true,false,j,fires.Count);
            Dirty(data.Fixtures[fires[j]],data.Scale);
        }
    }
    internal int CursorFaces {get;private set;}
    internal int CursorSolves {get;private set;}
    internal int CursorSends {get;private set;}
    static int CursorSize(GpuFrame data)=>data.Settings.CursorCascades?256:FaceSize;
    bool HasCursorField(GpuFrame data)=>data.CursorLight && data.Shadows && data.Settings.CursorCascades &&
        (lampLand.Positions.Length!=0 || lampPose.Positions.Length!=0);

    // One bounded patch of the world chart, independent of film visibility.
    // Every sending surface within reach fits, including rooms behind walls.
    void CursorSenders(GpuFrame data,bool reset)
    {
        if(!HasCursorField(data)){chartVersion=-1;return;}
        if(!reset && chartVersion==cursorVersion && data.Source==chartSource && data.Scale.ZScale==chartScale)return;
        var art=ArtCamera.Project(data.Source)/4;
        int rx=35,ry=1+(int)MathF.Ceiling(34*data.Scale.ProjectedRadius);
        chartX=(int)MathF.Floor(art.X)-rx;
        chartY=(int)MathF.Floor(art.Y)-ry;
        chartSource=data.Source;chartScale=data.Scale.ZScale;chartVersion=cursorVersion;
        Unit(9);bindTexture(Texture,geometry.Id);
        Unit(6);bindTexture(Texture,field.Id);
        SolveFiniteLight(data,cursorChart,2*rx+1,2*ry+1,true,false);
        CursorSends++;
    }
    void ResolveFiniteLights(GpuFrame data)
    {
        bool active=HasCursorField(data);
        number(U("cursorField"),active?1:0);
        int layers=fires.Count+(active?1:0);
        number(U("lightLayers"),Math.Max(1,layers));
        number(U("areaLayers"),layers);
        if(layers==0){filmVersion=fireFilm=-1;return;}
        bool cover=data.Settings.Occlusion!=0;
        bool changes=filmScale!=data.Scale.ZScale || filmCover!=cover || cursorFilm.W!=data.Width ||
           cursorFilm.H!=data.Rows*layers || cursorFrame==null || !cursorFrame.TryGetTarget(out var previous) ||
           previous!=data || filmRevision!=data.Revision && data.SurfaceChanged || (filmVersion>=0)!=active;
        if(active && (changes || filmVersion!=cursorVersion || filmSource!=data.Source))
        {
            SolveFiniteLight(data,cursorFilm,data.Width,data.Rows,false,cover,-1,layers);
            CursorSolves++;
        }
        if(fires.Count>0 && (changes || fireFilm!=fireVersion))
        {
            for(int j=0;j<fires.Count;j++)
            {
                SolveFiniteLight(data,cursorFilm,data.Width,data.Rows,false,cover,j,layers);
                FireSolves++;
            }
        }
        fireFilm=fireVersion;
        filmVersion=active?cursorVersion:-1;
        if(changes)
        {
            if(cursorFrame==null)cursorFrame=new(data);
            else cursorFrame.SetTarget(data);
            filmScale=data.Scale.ZScale;filmCover=cover;
        }
        filmSource=data.Source;filmRevision=data.Revision;
        // Reuse AO alpha and the geometric normals already in the receiver
        // texture. No additional sampler needed on sixteen-unit GL devices.
        Unit(6);bindTexture(Texture,cursorFilm.Id);
    }
    void SolveFiniteLight(GpuFrame data,Image result,int w,int h,bool chart,bool cover,int fire=-1,int layers=1)
    {
        if(cursorProgram==0)
        {
            string header=gl.Legacy?"#define RESULT gl_FragColor\n#define SAMPLE texture2D\n":
                "out vec4 result;\n#define RESULT result\n#define SAMPLE texture\n";
            cursorProgram=Link(GpuShader.Vertex,header+GpuShader.Cube+CursorIntervals);
            use(cursorProgram);
            number(K("film"),0);
            number(K("cover"),6);number(K("terrain"),9);number(K("farther"),12);
        }
        use(cursorProgram);
        if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
        Unit(12);
        Allocate(result,w,h*layers,false);
        bool flame=fire>=0;
        int slice=flame?fire+(layers-fires.Count):0;
        var key=flame?fireKeys[fire]:(Point:data.Source,Static:0,Moving:0,Weight:1f);
        var source=key.Point;
        number(K("fixedDepth"),flame?5:3);number(K("posedDepth"),flame?8:4);
        four(K("land"),flame?columns:1,flame?rows:1,flame?side:CursorSize(data),key.Static);
        four(K("pose"),flame?movingColumns:1,flame?movingRows:1,flame?movingSide:CursorSize(data),key.Moving);
        triple(K("region"),slice*h,flame?1:0,key.Weight);
        // Premerge pairs before storing them. Pitch doubles at each level,
        // so even the most angular level occupies just two film widths.
        int width=2*((Math.Max(w,data.Width)+7)&~7),height=(Math.Max(h,data.Rows)+1)/2;
        if(cursorOdd.W<width || cursorOdd.H<height)
        {
            width=Math.Max(width,cursorOdd.W);
            height=Math.Max(height,cursorOdd.H);
            Allocate(cursorOdd,width,height,false);
            Allocate(cursorEven,width,(height+1)/2,false);
        }
        four(K("light"),source.X,source.Y,source.Z,data.Scale.ZScale);
        four(K("size"),w,h,chart?1:0,cover?1:0);
        var at=ArtCamera.Project(source)/4;
        four(K("world"),flame?MathF.Floor(at.X)-w/2:chartX,flame?MathF.Floor(at.Y)-h/2:chartY,geometry.W,geometry.H);
        triple(K("shadow"),flame?side:CursorSize(data),(flame?fixturePose:lampPose).Tinted?1:0,flame?1:data.Settings.OrbScale);
        Image input=field;
        for(int i=3;i>=0;i--)
        {
            int pitch=1<<i,across=(w+pitch-1)/pitch;
            Image output=i==0?result:i==2?cursorEven:cursorOdd;
            four(K("level"),pitch,across,(w+2*pitch-1)/(2*pitch),i);
            triple(K("parentSize"),input.W,input.H,chart?4:1);
            bindTexture(Texture,input.Id);
            DrawProbe(0,i==0?slice*h:0,i==0?w:across*2*pitch,(h+pitch-1)/pitch,-1,output);
            input=output;
        }
        use(composite);
    }

    const string CursorIntervals=@"
uniform sampler2D film,fixedDepth,posedDepth,terrain,farther,cover;
uniform vec4 light,size,level,world;
uniform vec3 shadow,parentSize,region;
uniform vec4 land,pose;
vec3 metric(vec3 d){return d*vec3(1.,1.,light.w);}
bool receiver(vec2 cell,out vec4 p,out vec3 n){
    if(any(greaterThanEqual(cell,size.xy)))return false;
    if(size.z>0.){
        vec2 q=world.xy+cell;
        if(any(lessThan(q,vec2(0.))) || any(greaterThanEqual(q,world.zw)))return false;
        vec4 g=SAMPLE(terrain,(q+.5)/world.zw);
        p=vec4(q*4.+2.5+vec2(0.,g.w),g.w,1.);
        n=g.xyz;
    }else{
        vec2 st=(cell+.5)/size.xy;
        p=SAMPLE(film,st-vec2(2.5/(6.*size.x),0.));
        n=SAMPLE(film,st-vec2(.5/(6.*size.x),0.)).xyz;
    }
    return p.w>0. && dot(n,n)>.1;
}
// For a blocker t of the way from source to receiver, a lateral source
// coordinate s projects into the central cube at v + s*(1/t - 1).
// Split by that parallax, increasing angular resolution as it grows.
// Perspective depth is affine in 1/t. Do not interpolate depth across gaps.
vec3 segment(vec3 v,vec3 n,vec3 s,float k,float lo,float hi){
    vec3 r=v+s*k;
    float axis=max(abs(r.x),max(abs(r.y),abs(r.z)));
    float gain=axis*(1.-.25/224.)/.25;
    // Only opaque hits overlap. Do not charge twice for tinted glass.
    float guard=.14*min(parentSize.z,1.5);
    float low=max(0.,lo-guard*(1.+lo)),high=hi+guard*(1.+hi);
    vec3 tap=cube(r,land.w,land.xyz,n);
    if(land.w>=0.){
        float parallax=(tap.z-SAMPLE(fixedDepth,tap.xy).r)*gain;
        if(parallax>low && parallax<=high)return vec3(0.);
    }
    if(pose.w<0.)return vec3(1.);
    if(region.y>0.)tap=cube(r,pose.w,pose.xyz,n);
    vec4 moving=SAMPLE(posedDepth,tap.xy);
    float d=(tap.z-moving.r)*gain;
    if(d>low && d<=high)return vec3(1.-region.z);
    float glass=(tap.z-moving.g)*gain;
    if(shadow.y>0. && glass>lo && glass<=hi)
        return mix(vec3(1.),vec3(floor(moving.b/256.),mod(moving.b,256.),moving.a)/255.,region.z);
    return vec3(1.);
}
// Each parent texel stores the mean of its two neighboring angular bins.
// Reconstruct the incoming sector only from compatible surface samples.
vec4 weights(vec2 cell,vec4 p,vec3 n){
    vec2 base=floor(cell*.5),f=fract(cell*.5);
    vec4 weights=vec4(0.);
    if(level.w>=3.)return weights;
    for(int j=0;j<4;j++){
        vec2 bit=vec2(mod(float(j),2.),floor(float(j)*.5));
        vec2 w=mix(1.-f,f,bit);
        if(w.x*w.y==0.)continue;
        vec2 xy=base+bit;
        vec4 q;vec3 face;
        if(!receiver(xy*level.x*2.,q,face) || p.w!=q.w || dot(n,face)<.96)continue;
        vec3 d=metric(q.xyz-p.xyz);
        if(abs(dot(n,d))>.7 || length(d)>level.x*parentSize.z*3.5 || length(metric(q.xyz-light.xyz))>134.)continue;
        weights[j]=w.x*w.y;
    }
    return weights;
}
vec3 incoming(vec2 cell,float bin,vec4 w){
    vec2 at=floor(cell*.5)+vec2(bin*level.z,0.)+.5;
    vec3 total=vec3(0.);
    float weight=dot(w,vec4(1.));
    if(weight==0.)return vec3(-1.);
    if(w.x>0.)total+=w.x*SAMPLE(farther,at/parentSize.xy).rgb;
    if(w.y>0.)total+=w.y*SAMPLE(farther,(at+vec2(1.,0.))/parentSize.xy).rgb;
    if(w.z>0.)total+=w.z*SAMPLE(farther,(at+vec2(0.,1.))/parentSize.xy).rgb;
    if(w.w>0.)total+=w.w*SAMPLE(farther,(at+1.)/parentSize.xy).rgb;
    return total/weight;
}
// Each subdivision splits its parent into two equal-area cells.
// The fire is an upright rectangular opening. A small luminous sphere
// presents a filled disk in the plane perpendicular to the light ray.
vec3 sourceOffset(float bin,vec3 v){
    float root=floor(bin/level.x);
    vec2 uv=vec2(mod(root,2.),floor(root*.5))-.5;
    if(level.w>=1.)uv.x+=.5*(mod(floor(bin*2./level.x),2.)-.5);
    if(level.w>=2.)uv.y+=.5*(mod(floor(bin*4./level.x),2.)-.5);
    if(level.w>=3.)uv.x+=.25*(mod(bin,2.)-.5);
    if(region.y>0.)return vec3(6.*uv.x,0.,4.*light.w*uv.y);
    // Concentric square-to-disk mapping, followed by an orthonormal
    // frame with the least variation over downward rays.
    bool x=abs(uv.x)>abs(uv.y);
    float angle=x?.785398163*uv.y/uv.x:1.570796327-.785398163*uv.x/uv.y;
    vec2 xy=vec2(cos(angle),sin(angle))*(x?uv.x:uv.y)*shadow.z;
    vec3 axis=normalize(v);
    if(axis.z>.9999)return vec3(xy,0.);
    float d=dot(axis.xy,xy);
    return vec3(xy-axis.xy*(d/(1.-axis.z)),d);
}
vec3 sector(vec2 cell,float bin,vec4 w,vec3 n,vec3 v){
    vec3 s=sourceOffset(bin,v);
    // Near to far in receiver space. Opaque transport stops immediately.
    float lo=level.w==0.?0.:level.w==1.?.4:level.w==2.?1.4:3.6;
    float hi=level.w==0.?.4:level.w==1.?1.4:level.w==2.?3.6:10000.;
    float k=level.w==0.?.13:level.w==1.?.85:level.w==2.?2.2:5.6;
    vec3 t=segment(v,n,s,k,lo,hi);
    if(level.w>=3. || dot(t,t)==0.)return t;
    vec3 farLight=incoming(cell,bin,w);
    if(farLight.r<0.){
        // A thin branch or a fold can have no valid parent. Complete the
        // remaining intervals here instead of borrowing the background.
        farLight=vec3(1.);
        if(level.w<1.)farLight*=segment(v,n,s,.85,.4,1.4);
        if(level.w<2.)farLight*=segment(v,n,s,2.2,1.4,3.6);
        farLight*=segment(v,n,s,5.6,3.6,10000.);
    }
    return t*farLight;
}
void main(){
    vec2 xy=floor(gl_FragCoord.xy);
    if(level.w==0.)xy.y-=region.x;
    float pair=floor(xy.x/level.y);
    vec2 cell=xy-vec2(pair*level.y,0.);
    vec4 p;vec3 n;
    float a=size.w>0. && level.w==0.?SAMPLE(cover,(xy+.5)/size.xy).a:0.;
    RESULT=vec4(1.,1.,1.,a);
    if(!receiver(cell*level.x,p,n))return;
    vec3 v=metric(p.xyz-light.xyz);
    float d=length(v);
    if(d>134. || d<.25)return;
    v+=n*(.12+d/shadow.x);
    vec4 w=weights(cell,p,n);
    vec3 sum=vec3(0.);
    for(int i=0;i<4;i++){
        if(i>=2 && level.w!=0.)break;
        sum+=sector(cell,pair*2.+float(i),w,n,v);
    }
    RESULT=level.w==0.?vec4(sum*.25,a):vec4(sum*.5,1.);
}";
}
