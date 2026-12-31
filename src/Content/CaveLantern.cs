using System.Numerics;

namespace StardewPBR;

// An attachment of the wall sprite. All four quarters name the same socket
// even if only one layer, or one side of the join, survives in the room.
internal readonly record struct CaveLantern(LampFace Face,Vector3 Center,uint Wick)
{
    internal readonly record struct Mount(int X,int Y,float U,float V)
    {
        internal LampFace At(int left,int top)=>new(left+X,top+Y,4);
        internal bool Painted(int x,int y)=>Math.Abs(x+.5f-U)<=3 && Math.Abs(y+.5f-V)<=5;
        internal CaveLantern Place(CaveSpriteMesh mesh,LampFace face)
        {
            // Sample the supporting rail of this exact piece, including a
            // shared vertex on a tile seam. Never look up a neighbouring
            // floor texel or the actor that happens to obscure the wick.
            float u=Math.Clamp(U,0,16),v=Math.Clamp(V,0,16);
            int x=Math.Min(15,(int)u),y=Math.Min(15,(int)v);
            var c=mesh.Cell(x,y);
            float a=c.A+(u-x)*(c.B-c.A),b=c.D+(u-x)*(c.C-c.D);
            float z=a+(v-y)*(b-a);
            return new(face,ArtCamera.Surface(face.X+U-X,face.Y+V-Y,z+5),
                mesh.Stamp.Wick==0?0xffa8ecfb:mesh.Stamp.Wick);
        }
    }

    internal static Mount? Socket(CaveCourses.Stamp stamp)=>
        DungeonArt.TerrainSheet(stamp.Sheet)?Socket(stamp.Index):null;

    internal static Mount? Socket(int id)=>id switch
    {
        65=>new(16,17,16.5f,16.5f),66=>new(0,17,.5f,16.5f),
        81=>new(16,1,16.5f,.5f),82=>new(0,1,.5f,.5f),
        97=>new(8,8,8.5f,9),113=>new(8,8,7.5f,9),
        _=>null
    };

    // Reserved negative owners are distinct from terrain, proxies and
    // moving cutouts. The cube of this bulb alone omits its own fitting.
    internal int Owner=>int.MinValue+1+((Face.Y+8)<<15)+(Face.X+8);
    internal static bool Owns(int owner)=>owner>int.MinValue && owner< -1_000_000_000;
    internal const int Reach=208;
    // Same finite aperture as the direct and bounce passes. Rays projected
    // from different parts of the glass do not all meet the retaining ring.
    internal static float Energy(float d2,Vector3 toReceiver)
    {
        if(d2>=Reach*Reach)return 0;
        float slope=toReceiver.Z/Math.Max(.001f,new Vector2(toReceiver.X,toReceiver.Y).Length());
        static float Coverage(float height)
        {
            float u=Math.Clamp((height+2)*.25f,0,1);
            return u*u*(3-2*u);
        }
        float cap=Coverage(2.85f-2.25f*slope);
        float ring=Coverage(-2.85f-2*slope)-Coverage(-3.23f-1.72f*slope);
        float fall=1-d2/(Reach*Reach);
        return Math.Min(cap,1-Math.Max(0,ring))*.53f*fall*MathF.Sqrt(fall)/(1+d2/6650);
    }

    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 N,bool Glass=false);
    internal static readonly Panel[] Panels=Build().ToArray();
    internal static readonly IndexedModel Metal=Cast();
    static IndexedModel Cast()
    {
        var model=new MeshBuilder();
        foreach(var p in Panels)if(!p.Glass)model.Quad(p.A,p.B,p.C,p.D);
        return model.Finish();
    }

    static IEnumerable<Panel> Build()
    {
        // A bracket ends inside the supporting rock. The shade and ring
        // dimensions also define the aperture integrated in GpuShader.
        Vector3 a=new(-.65f,-7,3),b=new(.65f,-7,3);
        Vector3 c=new(.65f,0,3),d=new(-.65f,0,3);
        var up=Vector3.UnitZ;
        yield return new(a,b,c,d,-up);
        yield return new(a+up,b+up,c+up,d+up,up);
        yield return new(a,d,d+up,a+up,-Vector3.UnitX);
        yield return new(b,c,c+up,b+up,Vector3.UnitX);
        yield return new(d,c,c+up,d+up,Vector3.UnitY);
        yield return new(a,b,b+up,a+up,-Vector3.UnitY);
        const int segments=12;
        static Vector3 Side(int i)
        {
            float angle=i%segments*MathF.Tau/segments;
            return new(MathF.Cos(angle),MathF.Sin(angle),0);
        }
        for(int i=0;i<segments;i++)
        {
            var l=Side(i);var r=Side(i+1);var normal=Vector3.Normalize(l+r);
            var top=up*2.85f;var cap=up*3.8f;
            yield return new(l*1.8f-top,r*1.8f-top,r*1.8f+top,l*1.8f+top,normal,true);
            yield return new(top+l*2.25f,top+r*2.25f,cap+r*1.65f,cap+l*1.65f,
                Vector3.Normalize(normal+up*.63f));
            yield return new(top,top+r*2.25f,top+l*2.25f,top,-up);
            yield return new(cap,cap+l*1.65f,cap+r*1.65f,cap,up);
            var foot=-up*3.23f;
            yield return new(l*2-top,r*2-top,foot+r*2,foot+l*2,normal);
            yield return new(l*1.72f-top,foot+l*1.72f,foot+r*1.72f,r*1.72f-top,-normal);
            yield return new(l*2-top,l*1.72f-top,r*1.72f-top,r*2-top,up);
            yield return new(foot+l*2,foot+l*1.72f,foot+r*1.72f,foot+r*2,-up);
            yield return new(foot,foot+r*1.72f,foot+l*1.72f,foot,-up,true);
        }
    }

    // The native camera uses the very same panels for depth and normals.
    // Two subpixel alignments cover both the split and diagonal fixtures.
    static readonly Structure split=Projection(.5f),single=Projection(0);
    static Structure Projection(float phase)
    {
        var offset=ArtCamera.Surface(8.5f,12+phase-24,5);
        var faces=new List<Facet>();
        foreach(var p in Panels)
        {
            faces.Add(new(p.A+offset,p.B+offset,p.C+offset,p.N,!p.Glass));
            faces.Add(new(p.A+offset,p.C+offset,p.D+offset,p.N,!p.Glass));
        }
        return new(faces.ToArray(),16,24,16);
    }

    internal void Apply(Scene scene)
    {
        var uv=ArtCamera.Project(Center);
        int left=(int)Math.Floor(uv.X)-8,top=(int)Math.Floor(uv.Y)-12;
        var body=uv.Y==MathF.Floor(uv.Y)?single:split;
        for(int y=Math.Max(0,top);y<Math.Min(scene.H,top+24);y++)
        for(int x=Math.Max(0,left);x<Math.Min(scene.W,left+16);x++)
        {
            int i=y*scene.W+x;
            if(!scene.CliffFace(i) || !body.Hit(x-left,y-top,out float z,out var normal))continue;
            float height=Center.Z+z-5;
            if(height<=scene.Height[i])continue;
            scene.Height[i]=height;
            scene.SurfaceNormal[i]=scene.Normal[i]=normal;
            scene.Materials[i]=Math.Abs(z-5)<2.85f?new(0,.16f):new(.73f,.42f);
        }
    }
}
