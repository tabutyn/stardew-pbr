using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal enum Form { Plane, Cutout, Box, Gable, Cylinder, Arch, Stone, Fence, Cliff, Plateau, Water, Bank, Branch, Shrub }
internal enum DisplayMode { Lit, Geometry, SurfaceNormals, Metalness, Roughness, Mesh, Original, Occlusion }

internal static class ReviewLayers
{
    // Q always compares to the full-color remaster, even after inspection.
    internal static DisplayMode ToggleGraphics(DisplayMode mode)=>
        mode==DisplayMode.Original?DisplayMode.Lit:DisplayMode.Original;

    // Original and mesh are outside the material cycle. C enters at Normal.
    internal static DisplayMode NextChannel(DisplayMode mode)=>mode switch
    {
        DisplayMode.SurfaceNormals=>DisplayMode.Metalness,
        DisplayMode.Metalness=>DisplayMode.Roughness,
        DisplayMode.Roughness=>DisplayMode.Occlusion,
        DisplayMode.Occlusion=>DisplayMode.Lit,
        _=>DisplayMode.SurfaceNormals
    };

    // The visibility map belongs to the world compositor. Native menu
    // artwork and the software fallback have no such map to inspect.
    internal static DisplayMode NextWorldChannel(DisplayMode mode)=>
        mode==DisplayMode.Roughness && !GpuComposite.Active?DisplayMode.Lit:NextChannel(mode);

    internal static string Label(DisplayMode mode)=>mode switch
    {
        DisplayMode.Original=>"Original",
        DisplayMode.SurfaceNormals=>"Normal",
        DisplayMode.Metalness=>"Metal",
        DisplayMode.Roughness=>"Roughness",
        DisplayMode.Occlusion=>"Ambient occlusion",
        DisplayMode.Mesh=>"Untextured mesh",
        _=>"RGB"
    };

    internal static bool IsMaterial(DisplayMode mode)=>mode is DisplayMode.Metalness or DisplayMode.Roughness;
    internal static Vector3 MaterialColor(Material value,DisplayMode mode)=>
        new(255*Surface.Sat(mode==DisplayMode.Metalness?value.Metal:value.Rough));
}

// World units are source pixels. Orthographic projection is (X, Y-Z).
// The geometric normal drives picking. Texture detail only affects shading.
internal readonly record struct Contact(Vector3 Point,Vector3 Normal,Form Form,int Owner)
{
    public const float StandOff=18;
    internal Reconstruction Calibration { get; init; }=default;
    public Vector3 Light=>Point+Calibration.Stored(Calibration.Normal(Normal)*StandOff);
    public Vector2 Screen=>new(Point.X,Point.Y-Point.Z);
}

internal readonly record struct Proxy(Sprite Art,Form Form,float Front,float Depth,Structure? Mesh=null,int Lift=0)
{
    public bool Descending=>Art.Kind==Kind.DescendingRidge;
    public float Crest(float x)=>MapGeometry.Lift*Math.Clamp((Art.X+Width-x)/Width,0,1);
    public bool Diagonal=>Art.Kind==Kind.DiagonalRidge;
    // The visible rock spans 44 rows: 32 of rise and 12 of ground run.
    public const float FaceRun=12;

    public static Proxy Fit(Sprite s)
    {
        var form=s.Kind switch {
            Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Leaf => Form.Plane,
            Kind.Barn or Kind.House or Kind.Stable or Kind.Windmill or Kind.Shed or Kind.Glasshouse => Form.Gable,
            Kind.Silo or Kind.Drum or Kind.Post => Form.Cylinder,
            Kind.Chest => Form.Arch,
            Kind.Rock => Form.Stone,
            Kind.Machine or Kind.Box => Form.Box,
            Kind.Ridge or Kind.DiagonalRidge or Kind.DescendingRidge=>Form.Cliff, Kind.Ledge=>Form.Plateau,
            Kind.Fence=>Form.Fence,
            _=>Form.Cutout
        };
        float front=s.BaseY>0?s.BaseY:s.Y+s.Height;
        if(form==Form.Plateau)return new(s,form,front+MapGeometry.Lift,s.Height);
        if(s.Kind==Kind.DescendingRidge)return new(s,form,front,s.Height);
        if(s.Kind==Kind.DiagonalRidge)return new(s,form,front,s.Height-MapGeometry.Lift);
        float depth=form switch {
            // Four-cell standard rock stacks meet the same grass shelf
            // as the diagonal run. A proportional rise leaves a 7px step.
            Form.Cliff when s.Height==64=>s.Height-MapGeometry.Lift,
            Form.Cliff=>s.Height*.39f,
            Form.Gable=>s.Depth>0?s.Depth:s.Height*.50f,
            Form.Arch=>s.Height*.49f,
            Form.Box=>Min(s.Width,s.Height*.41f),
            Form.Cylinder=>Min(s.Width,s.Height*.54f),
            Form.Stone=>s.Height*.64f,
            Form.Fence=>Min(4,s.Height*.22f),
            _=>0
        };
        return new(s,form,front,Min(depth,Max(1,(front-s.Y)*.8f)));
    }
    public bool Solid=>Depth>0;

    public static Proxy[] Build(Sprite[] sprites, Func<int,int,int>? level=null)
    {
        var cache=new Dictionary<(Design,int,int,int,Sections,int),Structure>();
        var proxies=Array.ConvertAll(sprites,Fit);
        for(int i=0;i<sprites.Length;i++)
        {
            var s=sprites[i];
            if(s.Design==Design.None || s.Width is <2 or >512 || s.Height is <2 or >512)continue;
            int depth=Designs.Depth(s.Design,s.Width,s.Height,s.Depth);
            var key=(s.Design,s.Width,s.Height,depth,s.Sections,s.Turn);
            if(!cache.TryGetValue(key,out var mesh))
                cache[key]=mesh=Builder.Make(s.Design,s.Width,s.Height,depth,s.Sections,s.Turn);
            int front=s.Y+s.Height;
            int lift=level?.Invoke(s.X+s.Width/2,(int)proxies[i].Front-1)??0;
            proxies[i]=proxies[i] with { Mesh=mesh,Depth=s.Kind==Kind.Transport?mesh.Depth:depth,Front=front,Lift=lift,
                Form=proxies[i].Form==Form.Cutout?Form.Box:proxies[i].Form };
        }
        return proxies;
    }
    public float Width=>Art.Width;
    public float Span=>Max(1,Front-Art.Y);
    public float U(float x)=>Math.Clamp((x-Art.X)*2/Max(1,Width)-1,-1,1);

    // Each horizontal column is a closed solid from z=0 to Roof(). This
    // same cross-section supplies camera intersections and shadow blockers.
    public (float Near,float Far) Limits(float x)
    {
        // Each column retreats one pixel per pixel of X until the short
        // level end cap. Keep the back edge flush with the upper shelf.
        if(Descending)return (0,Depth-Crest(x));
        if(Diagonal)return (Math.Clamp(x-Art.X,0,Art.Depth),Depth);
        if(Form==Form.Cliff)return (Depth*.09f*(1+Sin(x*.13f)+.32f*Cos(x*.33f)+.33f),Depth);
        if(Form!=Form.Cylinder && Form!=Form.Stone)return (0,Depth);
        float u=U(x),half=Depth*.5f;
        float reach=half*Sqrt(Max(0,1-u*u));
        return (half-reach,half+reach);
    }
    public float Roof(float x,float d)
    {
        if(Descending)return Min(Crest(x),Max(0,d)*MapGeometry.Lift/FaceRun);
        if(Diagonal)return MapGeometry.Lift*Math.Clamp((d-Limits(x).Near)/FaceRun,0,1);
        float h=Span,t=d/Depth,u=U(x);
        switch(Form)
        {
            case Form.Cliff:
                float foot=Limits(x).Near;
                float f=Math.Clamp((d-foot)/(Depth-foot),0,1);
                // A broken stone toe, steep rock face and rounded lip leading
                // to a level cap. Keep d+z monotonic for the picking ray.
                float shoulder=.50f+.07f*Sin(.14f*x)+.04f*Cos(x*.27f);
                float wall=f<shoulder?.08f+.80f*f/shoulder:
                    .88f+.12f*Min(1,(f-shoulder)/.25f);
                return (h-Depth)*wall;
            case Form.Gable:
                // Ridge runs along the building's X axis, midway between
                // eaves. Front slope projects from the eave to the sprite top.
                float peak=h-Depth*.5f;
                // Keep the far eave below the ridge in the game's projection.
                float eave=Min(h-Depth,Min(peak*.78f,h*.42f));
                return peak-(peak-eave)*Abs(2*t-1);
            case Form.Arch:
                float side=2*t-1;
                return h-Depth+Depth*.23f*(1-side*side);
            case Form.Cylinder:
                float radial=Sqrt(u*u+(2*t-1)*(2*t-1));
                return h-Depth+(Art.Kind==Kind.Silo?.55f:.18f)*Depth*Max(0,1-radial);
            case Form.Stone:
                return h-Depth+Depth*.52f*Max(0,1-u*u-(2*t-1)*(2*t-1));
            default:return Max(.5f,h-Depth);
        }
    }
    public Vector3 RoofNormal(float x,float d)
    {
        const float delta=.125f;
        float dx=Roof(x+delta,d)-Roof(x-delta,d);
        float dd=Roof(x,d+delta)-Roof(x,d-delta);
        return Vector3.Normalize(new(-dx,dd,delta*2));
    }
    public (float Z,Vector3 Normal) Intersect(float x,float y)
    {
        if(Mesh!=null && Mesh.Hit((int)Floor(x-Art.X),(int)Floor(y-Art.Y),out var meshHeight,out var meshNormal))
            return (meshHeight,meshNormal);
        if(Form==Form.Plane)return (0,Vector3.UnitZ);
        if(Form==Form.Plateau)return (MapGeometry.Lift,Vector3.UnitZ);
        float above=Max(0,Front-y);
        if(Form==Form.Cutout)return (above,Vector3.UnitY);
        var (a,b)=Limits(x);
        if(Descending)
        {
            float face=above*MapGeometry.Lift/(MapGeometry.Lift+FaceRun);
            float crest=Crest(x);
            return face<crest?(face,Vector3.Normalize(new Vector3(0,1,FaceRun/MapGeometry.Lift))):
                (crest,Vector3.Normalize(new Vector3((float)MapGeometry.Lift/Width,0,1)));
        }
        if(Diagonal)
        {
            float z=MapGeometry.Lift*Math.Clamp((above-a)/(MapGeometry.Lift+FaceRun),0,1);
            if(z>=MapGeometry.Lift)return (z,Vector3.UnitZ);
            return (z,Vector3.Normalize(new Vector3(x-Art.X<Art.Depth?1:0,1,FaceRun/MapGeometry.Lift)));
        }
        if(above<=a+Roof(x,a))
        {
            float u=U(x);
            var normal=Form is Form.Cylinder or Form.Stone ?
                Vector3.Normalize(new Vector3(u*Depth/Max(1,Width),Sqrt(Max(.0001f,1-u*u)),0)):Vector3.UnitY;
            return (Max(0,above-a),normal);
        }
        // The nearest hit is the frontmost roof intersection. In profile
        // a gable or dome can hide its rear half.
        if(Form==Form.Gable)b=Depth*.5f;
        if(Form==Form.Cylinder && Art.Kind==Kind.Silo)b=Depth*.5f;
        if(Form==Form.Stone)b=Min(b,Depth*.74f);
        for(int j=0;j<9;j++)
        {
            float mid=(a+b)*.5f;
            if(mid+Roof(x,mid)<above)a=mid;
            else b=mid;
        }
        return (Max(0,above-b),RoofNormal(x,b));
    }

    public void Rasterize(int id,int w,int h,byte[] heights,int[] owners,float support=0,
        Dictionary<int,(int Owner,float Bottom)>? overhangs=null,
        Dictionary<int,(int Owner,ShadowGap Gap)>? openings=null,Terrain? terrain=null)
    {
        if(!Solid || Art.Width<=0 || Art.Height<=0)return;
        var edited=Form is Form.Cliff or Form.Plateau && terrain?.HasElevationEdits==true?terrain:null;
        if(Mesh!=null)
        {
            Mesh.Stamp(id,Art.X,(int)Front,Lift+support,w,h,heights,owners,overhangs,openings,edited);
            return;
        }
        for(int x=Math.Max(0,Art.X);x<Math.Min(w,Art.X+Art.Width);x++)
        {
            var (a,b)=Limits(x+.5f);
            int start=Math.Max(0,(int)Floor(Front+support-b));
            int end=Math.Min(h-1,(int)Ceiling(Front+support-a)-1);
            for(int y=start;y<=end;y++)
            {
                if(edited?.ReplacesBlocker(x,y)==true)continue;
                int i=y*w+x;
                float z=support+Roof(x+.5f,Math.Clamp(Front+support-y-.5f,a,b));
                if(z<=0)continue;
                Structure.StampColumn(i,id,z,float.NegativeInfinity,default,heights,owners,overhangs,openings);
            }
        }
    }
}
