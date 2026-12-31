using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

// Local time is measured in game minutes up to 26:00.
// Direction points from the terrain to the sun.
internal readonly record struct Sky(Vector3 Direction, Vector3 Ambient, Vector3 Beam,
    Vector3 Horizon, float Rain, float Night=0)
{
    // Meter from the world clock, independent of camera framing and moving lights.
    internal float OutdoorExposure {get;init;}=0;

    internal int? PreviewMinutes {get;init;}=null;

    internal static Sky Outdoor(float now,float dusk,float dark,float cloud,float rain,int? preview)=>
        preview is int time?At(time,dusk,dark,0,0) with {PreviewMinutes=time}:At(now,dusk,dark,cloud,rain);

    // Indoor art already carries the room tint. Keep the lantern and
    // local lights without projecting weather or a sun through the roof.
    internal static Sky Interior=>new(Vector3.UnitZ,new Vector3(.84f),Vector3.Zero,Vector3.Zero,0);
    // The software path has no aperture stencil. Leave its roof opaque.
    // Only the GPU can admit this beam and only when glass was measured.
    internal Vector3 WindowBeam {get;init;}=default;
    internal Vector3 FrontBeam {get;init;}=default;
    // Sealed rock chambers have no sun aperture. Their indirect light
    // comes from lit surfaces and the occlusion-tested ceiling return.
    internal bool Underground {get;init;}=false;
    internal static Sky Cave(int? preview)=>Interior with
        {Ambient=Interior.Ambient*.20f,Underground=true,PreviewMinutes=preview};
    internal bool Shutters {get;init;}=false;
    internal bool WindowStudy {get;init;}=false;
    // Keep outdoor dusk for the panes without tinting the whole room a second time.
    internal float PaneDarkness {get;init;}=0;
    internal Sky Inside(bool study,bool closed)
    {
        float gain=Math.Clamp((-Direction.Y-.04f)*4,0,1);
        return Interior with {Direction=Direction,PreviewMinutes=PreviewMinutes,WindowStudy=study,Shutters=closed,
            // In the cutaway study let the skylight fall with dusk. Ordinary
            // rooms already have their native authored indoor exposure.
            Ambient=study?Vector3.Lerp(new(.42f),new(.14f,.17f,.23f),Night):Interior.Ambient,
            PaneDarkness=closed?1:Night,
            WindowBeam=closed?default:Beam*gain,
            FrontBeam=closed?default:Beam*Math.Clamp((Direction.Y-.04f)*4,0,1)};
    }
    internal static float Minutes(int time)=>time/100*60+time%100;

    // Fixed reference for repeatable lighting tests.
    internal static readonly Sky Review=At(Minutes(900),Minutes(1900),Minutes(2000),0,0);

    public static Sky At(float minutes,float dusk,float dark,float cloud,float rain)
    {
        // Anchor solar noon at 12 even as the seasonal sunset moves.
        // The vector points *to* the sun. Morning light comes from the
        // camera side (+Y). The sun passes behind the buildings after noon.
        const float noon=12*60;
        // Both halves meet with the same angular speed, even on short winter days.
        float am=noon-RenderSettings.Dawn,pm=Max(60,dusk-noon);
        float t;
        if(minutes<=noon)
        {
            float u=Sat((minutes-RenderSettings.Dawn)/am);
            t=.5f*(u+(2*am/(am+pm)-1)*u*u*(u-1));
        }
        else
        {
            float u=Sat((minutes-noon)/pm);
            t=.5f+.5f*(u+(2*pm/(am+pm)-1)*u*(1-u)*(1-u));
        }
        float daylight=1-Sat((minutes-dusk)/Max(1,dark-dusk));
        daylight*=daylight*(3-2*daylight);
        float arc=Sin(PI*t);
        // Sweep in depth before the apex so the shadow never stalls there.
        float afternoon=Sat((t-.35f)/.59f);
        const float side=.4f;
        float forward=1-2*afternoon*afternoon*(3-2*afternoon);
        // Keep the low sun close to the camera axis. Set the rise from the
        // horizontal length at dawn/dusk for a four-height shadow there.
        // Ease the climb so short objects still reach past their footprint.
        const float lowSquared=(1+side*side)/16;
        float climb=arc*arc*(.07f+.93f*arc*arc);
        float rise=Sqrt(lowSquared+(1.72f*1.72f-lowSquared)*climb*climb);
        var dir=Vector3.Normalize(new Vector3(side*Cos(t*PI),forward,rise));
        var warm=new Vector3(1,.62f,.31f);
        var white=new Vector3(1,.96f,.86f);
        float gold=Pow(1-Sat(arc),2);
        var sky=Vector3.Lerp(new(.15f,.19f,.265f),new(.74f,.77f,.81f),daylight);
        sky*=1-.22f*cloud;
        var sun=Vector3.Lerp(white,warm,gold);
        // Hold the long evening projection as it fades to diffuse skylight.
        // Fixed lamps and the cursor are independent of this beam.
        float visibility=(1-.9f*cloud)*daylight;
        var beam=sun*(.34f*visibility);
        if(visibility>0)
        {
            // Move some diffuse daylight into the directional light. A
            // clear horizontal surface keeps its total irradiance and a
            // blocked one loses this share through the same triangle map.
            float grazing=1-dir.Z;
            // Keep the cast shadow readable as the lower dawn sun grazes the ground.
            float lowSun=Sat((.36f-dir.Z)/.12f);
            var direct=sun*((.23f+(.76f+.08f*lowSun)*grazing*grazing)*visibility);
            sky-=direct*dir.Z;
            beam+=direct;
        }
        var horizon=Vector3.Lerp(new Vector3(17,32,72),
            Vector3.Lerp(new(92,163,230),new(226,122,65),gold),daylight);
        horizon=Vector3.Lerp(horizon,new Vector3(89,108,131)*(.38f+.62f*daylight),cloud);
        return new(dir,sky,beam,horizon,rain,1-daylight)
            {OutdoorExposure=daylight*(1-.22f*Sat(cloud))};
    }
}

internal sealed class Sunlight
{
    readonly Scene map;
    readonly int w,h;
    readonly PropShape.Shadows resources;
    public Sunlight(Scene scene){map=scene;w=scene.W;h=scene.H;resources=new(w);}

    // A direction shared by every cutout, independent of the cursor.
    public void Project(View view, Sky sky, Cutout[] actors, float[] mask,bool includeStatic=true)
    {
        for(int y=view.Y;y<view.Y+view.Height;y++)
            Array.Clear(mask,y*w+view.X,view.Width);
        var d=map.Frame.Reconstruction.Stored(sky.Direction);
        var stamps=includeStatic?null:resources;
        stamps?.Begin(d);
        void Cast(Cutout sheet)
        {
            if(sheet.X+sheet.Width+256<view.X || sheet.X-sheet.Width>view.X+view.Width+256 ||
                sheet.Y+256<view.Y || sheet.Y>view.Y+view.Height+256)return;
            float rise=Max(.1f,d.Z);
            sheet.Project(mask,w,h,sheet.X+10000*d.X,sheet.AnchorY+10000*d.Y,
                rise*10000,20000,65,stamps,directional:true);
        }
        if(includeStatic)foreach(var sheet in map.Sheets)if(!sheet.Flame)Cast(sheet);
        foreach(var actor in actors)Cast(actor);
    }

    // The worker traces immutable terrain only. Cache in world coordinates
    // across pans. Quantize slopes rather than clock time so the end of
    // the longest ray moves by at most 160/1024 texel on each axis. Sky
    // colour, light strength, surface normals and moving sheets stay exact.
    Vector3 slope;
    byte[] exposure=Array.Empty<byte>();
    internal static Vector3 RaySlope(Vector3 d)
    {
        float steps=512/Max(.01f,Max(Abs(d.X),Abs(d.Y)));
        return new Vector3(Round(d.X*steps),Round(d.Y*steps),Round(d.Z*steps))/512;
    }

    public bool BeginLive(Sky sky)
    {
        var next=RaySlope(map.Frame.Reconstruction.Stored(sky.Direction));
        if(exposure.Length==0)exposure=new byte[w*h];
        else if(next==slope)return false;
        else Array.Clear(exposure);
        slope=next;
        return true;
    }

    // Trace disjoint rows only after a sun-angle change emptied the cache.
    // Leave cores available for the render thread and its current actors.
    static readonly ParallelOptions sunlightWorkers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-6,1,4)};
    internal void TraceWindow(View view)
    {
        Parallel.For(0,4,sunlightWorkers,lane=>{
            for(int y=view.Y+lane;y<view.Y+view.Height;y+=4)
            {
                int start=y*w+view.X;
                for(int i=start;i<start+view.Width;i++)CachedVisibility(i);
            }
        });
    }

    public float CachedVisibility(int i)
    {
        byte cell=exposure[i];
        if(cell==0)exposure[i]=cell=(byte)(1+Trace(i,slope));
        return cell-1;
    }

    // A bounded world-space ray skips open cells using the clearance map.
    public float Visibility(int i,Sky sky)=>Trace(i,map.Frame.Reconstruction.Stored(sky.Direction));
    float Trace(int i,Vector3 dir)
    {
        bool cliff=map.CliffFace(i);
        return Trace(i,dir,map.Height[i],cliff?-1:map.Frame.Owner[i],!map.Ground[i],
            cliff?map.SurfaceNormal[i]:default);
    }

    // A live sprite can stand above or behind the fixed receiver at the
    // same pixel. Trace from its own contact, including overhead canopies.
    public float ActorVisibility(int i,float height,Vector3 dir)=>Trace(i,dir,height,-1,true);

    float Trace(int i,Vector3 dir,float height,int owner,bool sheets,Vector3 cliffNormal=default)
    {
        var offset=cliffNormal*.9f;
        float z=height+offset.Z+(cliffNormal==Vector3.Zero?.8f:.12f);
        float x=i%w+.5f+offset.X,y=i/w+.5f+height+offset.Y;
        float stride=1/Max(.01f,Max(Abs(dir.X),Abs(dir.Y)));
        float dz=dir.Z*stride;
        if(map.Terrain?.BlocksDeck(x,y,z,dir*(160*stride))==true)return 0;
        for(float travel=1;travel<=160 && z<255;)
        {
            float step=travel*stride;
            int u=(int)Floor(x+dir.X*step),v=(int)Floor(y+dir.Y*step);
            if((uint)u>=w || (uint)v>=h)break;
            int j=v*w+u;
            float rayZ=z+travel*dz;
            if(rayZ>255)break;
            if(map.Blocks(j,rayZ,owner,sheets) ||
               (map.Terrain!=null && map.Terrain.BlocksFloor(j,rayZ)))return 0;
            travel+=rayZ<0?1:Max(1,map.Clearance[j]-1);
        }
        return 1;
    }
}
