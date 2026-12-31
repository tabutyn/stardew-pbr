using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// A mine light carries an emission profile separately from its shadow
// origin. Changes of fuel or color invalidate outgoing radiance without
// evicting the shadow cube for a stationary housing.
internal enum MineSource { Automatic, Bulb, Wall, Torch, Fire, Hand, Shaft, Indicator, Spark }

internal static class MineEmission
{
    internal static MineSource Profile(Emitter lamp)
    {
        if(CaveLantern.Owns(lamp.Exclude))return MineSource.Wall;
        if(lamp.Profile!=MineSource.Automatic)return lamp.Profile;
        if(lamp.Hearth)return MineSource.Fire;
        return lamp.Reach<0?MineSource.Spark:MineSource.Bulb;
    }

    // The end of the light table is a small volume atlas. The first row
    // holds extents, outgoing RGB and radiant centroid by elevation, and
    // cursor quadrature weights. The next two store eight 8x8 RGBA slices.
    // This keeps the 16 texture-unit DesktopGL path and the list stride.
    const int Row=FixtureTiles.Stride,Size=3*Row,Last=(int)MineSource.Spark;
    internal const int Rows=Last*3;
    internal static readonly Vector4[] Atlas=new Vector4[Rows*Row];
    static readonly Vector3[] hand=new Vector3[RenderSettings.PointCount];
    internal static Vector3 HandPoint(int i)=>hand[i];
    internal static int Start(MineSource type)=>((int)type-1)*Size;

    // Four radiance-weighted regions share a single authored emitter.
    // Each region gets a distinct depth origin on the SAME room triangles.
    // The other passes keep the physical lamp identity for its painted core.
    // Short pickup flashes stay transient and never enter a cached sender.
    internal static void Expand(Emitter lamp,List<Emitter> output)
    {
        var type=Profile(lamp);
        if(lamp.Reach<=0)
        {
            output.Add(lamp);
            return;
        }
        for(byte part=1;part<=4;part++)
        {
            int at=Start(type)+84+2*(part-1);
            var p=Atlas[at];var power=Atlas[at+1];
            output.Add(lamp with {Point=lamp.Point+new Vector3(p.X,p.Y,p.Z),
                Color=lamp.Color*new Vector3(power.X,power.Y,power.Z),Part=part});
        }
    }

    static MineEmission()
    {
        Bake(MineSource.Bulb,new(2.2f,2.2f,2.6f));
        Bake(MineSource.Wall,new(1.8f,1.8f,2.85f));
        Bake(MineSource.Torch,new(2.2f,2.2f,4));
        Bake(MineSource.Fire,new(5.5f,5.5f,5));
        Bake(MineSource.Hand,new(1.6f,1.6f,2.1f));
        Bake(MineSource.Shaft,new(7.5f,7.5f,1.4f));
        Bake(MineSource.Indicator,new(2.6f,1.6f,1.5f));
        Bake(MineSource.Spark,new(1.6f,1.6f,1.6f));
    }

    // Normalized coordinates in each physical volume. The texture holds
    // premultiplied emission per channel, with optical density in alpha.
    static Vector4 Texel(MineSource kind,Vector3 p)
    {
        float x=p.X,y=p.Y,z=p.Z,h=.5f+.5f*z;
        float r2=x*x+y*y;
        float radial=Sqrt(r2);
        float edge,heat;
        switch(kind)
        {
            case MineSource.Wall:
                edge=Min(1-radial,1-Abs(z));
                heat=.22f+.77f*Exp(-2.6f*r2-3*(z+.12f)*(z+.12f));
                break;
            case MineSource.Torch:
            case MineSource.Fire:
                // The core burns white, the narrow tip and outer flame amber.
                x-=.17f*Sin(7*h)*h;
                float width=kind==MineSource.Fire?.96f:.79f;
                float taper=width*(1-h*h);
                if(kind==MineSource.Fire)taper+=.23f*Sin(10*x+4*y)*h;
                edge=Min(taper-Sqrt(x*x+y*y),h*2);
                heat=.12f+.88f*Exp(-3*r2-4*(z+.32f)*(z+.32f));
                break;
            case MineSource.Shaft:
                edge=Min(1-radial,1-Abs(z));
                heat=.53f+.36f*(1-r2);
                break;
            default:
                edge=1-p.Length();
                heat=.38f+.62f*Exp(-3*p.LengthSquared());
                break;
        }
        float density=Math.Clamp(edge*5,0,1);
        Vector3 chroma=kind is MineSource.Indicator or MineSource.Shaft or MineSource.Spark
            ?Vector3.One:new(1.08f-.08f*heat,.58f+.55f*heat,.24f+1.1f*heat);
        return new(chroma*(heat*density),density);
    }

    static void Bake(MineSource kind,Vector3 extent)
    {
        int first=Start(kind);
        Atlas[first]=new(extent,0);
        var values=new List<(Vector3 Position,Vector3 Flux)>();
        Vector3 total=default;
        for(int i=0;i<512;i++)
        {
            var q=new Vector3(i%8,i/8%8,i/64)*.25f-new Vector3(.875f);
            Vector4 t=Texel(kind,q);
            Atlas[first+Row+i]=t;
            if(t.W==0)continue;
            Vector3 flux=new(t.X,t.Y,t.Z);
            total+=flux;
            values.Add((q*extent,flux));
        }

        // Partition a normalized texture around the vertices of a
        // tetrahedron. Share boundary voxels to preserve mirror symmetry.
        Vector3[] axes={new(1,1,1),new(1,-1,-1),new(-1,1,-1),new(-1,-1,1)};
        var positions=new Vector3[4];var powers=new Vector3[4];
        foreach(var (p,flux) in values)
        {
            Vector3 uv=p/extent;
            float best=axes.Max(a=>Vector3.Dot(uv,a));
            int matches=axes.Count(a=>Vector3.Dot(uv,a)>=best-.0001f);
            for(int k=0;k<4;k++)
            {
                if(Vector3.Dot(axes[k],uv)<best-.0001f)continue;
                positions[k]+=p*(flux.X/matches);
                powers[k]+=flux/matches;
            }
        }
        for(int k=0;k<4;k++)
        {
            Atlas[first+84+2*k]=new(positions[k]/powers[k].X,0);
            Atlas[first+85+2*k]=new(powers[k]/total,0);
        }

        // The second moment sets the apparent angular width of each
        // volume on a grazing surface. The shaft is broad and shallow,
        // the torch is narrow and tall. Preserve both in the probe pass.
        Vector3 spread=default;
        foreach(var (p,flux) in values)spread+=p*p*flux.X;
        Atlas[first+67]=new(spread/total.X,0);

        // Integrate the emitting volume through the real cap and retaining
        // ring. Store the center of the visible light for near-field normals.
        // RGB is normalized per channel, so increasing resolution or fitting
        // a larger fire cannot multiply the game's light power.
        for(int i=0;i<=64;i++)
        {
            float up=i/32f-1;
            float slope=up/Sqrt(Max(.00001f,1-up*up));
            Vector3 energy=default;
            float moment=0;
            foreach(var (p,flux) in values)
            {
                float pass=1;
                if(kind==MineSource.Wall)
                {
                    float Cross(float r)=>p.Z+slope*(Sqrt(Max(0,r*r-p.Y*p.Y))-p.X);
                    float cap=Math.Clamp((2.85f-Cross(2.25f))*2+.5f,0,1);
                    float rim=Math.Clamp((Cross(1.72f)+3.23f)*2+.5f,0,1)*
                        Math.Clamp((-2.85f-Cross(2))*2+.5f,0,1);
                    pass=cap*(1-rim);
                }
                else if(kind==MineSource.Shaft)pass=.08f+.92f*Max(0,-up);
                else if(kind is MineSource.Torch or MineSource.Fire)
                    pass=1+.24f*up*(p.Z/extent.Z+.3f);
                energy+=pass*flux;
                moment+=p.Z*flux.X*pass;
            }
            Atlas[first+1+i]=new(energy/total,moment/Max(.001f,energy.X));
        }
        if(kind==MineSource.Hand)HandSamples(first,extent,values);
    }

    // Samples at indices 0/4/8/12
    // form one balanced set for the cascade senders. Direct light
    // gets all 16. Both integrate the same textured sphere with unit power.
    static void HandSamples(int first,Vector3 extent,List<(Vector3 Position,Vector3 Flux)> values)
    {
        for(int j=0;j<4;j++)
        {
            var sum=Vector3.Zero;
            for(int i=0;i<4;i++)
            {
                int k=4*i+j;
                float a=i*PI*.5f+j*PI*.125f;
                float h=(i%2==0?1:-1)*(j%2==0?.60f:.28f);
                var direction=new Vector3(Cos(a),Sin(a),h);
                var q=Vector3.Normalize(direction);
                Vector3 flux=default,center=default;
                foreach(var (p,c) in values)
                {
                    float w=Pow(Max(0,Vector3.Dot(q,Vector3.Normalize(p/extent))),8);
                    flux+=c*w;
                    center+=p*(w*c.X);
                }
                hand[k]=center/flux.X;
                Atlas[first+68+k]=new(flux,0);
                sum+=flux;
            }
            for(int i=0;i<4;i++)Atlas[first+68+4*i+j]/=new Vector4(sum*.25f,1);
        }
    }

    // Project the baked angular spectrum into both direct and cascade
    // lighting. The shadow ray always belongs to the actual depth origin.
    internal const string Shader=@"
float profileStart(float kind){return tableSize.x*(tableSize.y-(9.-kind)*3.);}
// The fractional eighths select an emitting region. Each cluster uses
// the same optical center for rendering the visible glass or flame.
vec3 sourceLocal(vec3 offset,float shape) {
    if(fract(shape)==0.)return offset;
    return offset+entry(profileStart(floor(shape))+82.+16.*fract(shape)).xyz;
}
vec4 emissionProfile(vec3 offset,float shape) {
    // Negative slots address the shared hearth field. Zero is unprofiled.
    if(shape<1.)return vec4(1.,1.,1.,0.);
    float kind=floor(shape);
    offset=sourceLocal(offset,shape);
    float up=offset.z*inversesqrt(max(.00001,dot(offset,offset)));
    float t=clamp(32.+32.*up,0.,64.);
    float k=profileStart(kind)+1.+floor(t);
    vec4 result=mix(entry(k),entry(k+1.),fract(t));
    if(fract(shape)!=0.)result.w=0.;
    return result;
}
vec3 emittingDirection(vec3 ray,float dz,float scale) {
    vec3 d=ray+vec3(0.,0.,dz*scale);
    return d*inversesqrt(max(.0001,dot(d,d)));
}
// Integrate the positive part of N.L over a finite source. A uniform
// interval with the texture's variance has half-width sqrt(3*variance).
// Outside the grazing interval every texel is on the same side.
float mineCosine(vec3 normal,vec3 dir,float d2,float scale,float kind) {
    float c=dot(normal,dir);
    if(underground==0 || kind<1. || fract(kind)>0. || d2>1600. || abs(c)>.8)return max(0.,c);
    vec3 tangent=(normal-c*dir)*vec3(1.,1.,scale);
    float variance=dot(tangent*tangent,entry(profileStart(kind)+67.).xyz);
    float r=min(.8,sqrt(3.*variance/max(.01,d2)));
    if(r<=abs(c))return max(0.,c);
    return mix((r+c)*(r+c)*.25/r,max(0.,c),smoothstep(676.,1600.,d2));
}
vec3 handFlux(float i) {
    return entry(profileStart(5.)+68.+i).rgb;
}
// Fetch an emitting voxel rather than painting its brightness on the
// background at the same screen coordinate. Z is in stored mesh units.
vec4 emissionVoxel(float base,vec3 q) {
    if(any(greaterThanEqual(abs(q),vec3(1.))))return vec4(0.);
    vec3 cell=floor(q*4.+4.);
    return entry(base+256.+dot(cell,vec3(1.,8.,64.)));
}
vec3 glassLight(vec3 local) {
    if(dot(local.xy,local.xy)>4.1 || abs(local.z)>2.86)return vec3(0.);
    // Look inside the glass skin. Keep the upper hood and the metal
    // bottom rim dark, independent of the color of the original artwork.
    vec3 uv=local*vec3(.33,.33,.33);
    return emissionVoxel(profileStart(2.),uv).rgb;
}
// Integrate only the visible part between the first surface and the eye.
// A foreground rock, character or beam clips the emitter at its true depth.
vec3 emitterView(vec3 offset,vec3 toEye,float kind) {
    float base=profileStart(kind);
    vec3 extent=entry(base).xyz;
    vec3 p=offset/extent,v=toEye/extent;
    float step2=dot(v,v);
    float mid=-dot(p,v)/step2;
    vec3 closest=p+v*mid;
    float span=2.-dot(closest,closest);
    if(span<=0.)return vec3(0.);
    float reach=sqrt(span/step2);
    float begin=max(0.,mid-reach),endAt=mid+reach;
    if(endAt<=begin)return vec3(0.);
    float ds=(endAt-begin)/10.;
    vec3 rgb=vec3(0.);
    for(int i=0;i<10;i++) {
        vec3 q=p+v*(begin+ds*(float(i)+.5));
        rgb+=emissionVoxel(base,q).rgb;
    }
    return rgb*(ds*sqrt(step2));
}
";
}
