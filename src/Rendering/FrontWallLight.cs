using System.Numerics;

namespace StardewPBR;

// One UV chart for the inward faces missing from the art projection. Rasterize
// the published triangles at native texels before reducing to the probe pitch.
// Rows run from top to bottom. Doorways and the glass have zero covered area.
internal sealed record FrontWallChart(int Width,int Rows,Vector4[] Samples)
{
    internal const int Pitch=4;
    internal static int Bands(Scene scene)=>(scene.WallHeight+Pitch-1)/Pitch;
    internal static FrontWallChart Read(Scene scene)
    {
        int width=(scene.W+Pitch-1)/Pitch,band=Bands(scene);
        var planes=new SortedDictionary<int,HashSet<(int X,int Z)>>();
        foreach(var (id,cap) in scene.Frame.World.RoomTrim)
        {
            if(cap.Rear || cap.Cutaway || cap.GlassTile>=0 || cap.Side!=IndoorWall.Side.Front)continue;
            var p=scene.Proxies[id];
            if(p.Mesh is not { } mesh)continue;
            var origin=WorldPrimitives.Placement(p,scene.Support(p)+p.Lift);
            foreach(var face in mesh.WorldFaces)
            {
                if(!face.CastsShadow || face.Normal.Y>-.99f)continue;
                var a=origin+face.A;var b=origin+face.B;var c=origin+face.C;
                var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                int y=(int)MathF.Round(a.Y);
                if(!planes.TryGetValue(y,out var texels))planes.Add(y,texels=new());
                for(int z=Math.Max(0,(int)lo.Z);z+.5f<hi.Z && z<scene.WallHeight;z++)
                for(int x=Math.Max(0,(int)lo.X);x+.5f<hi.X && x<scene.W;x++)
                {
                    float Side(Vector3 u,Vector3 v)=>(x+.5f-u.X)*(v.Z-u.Z)-(z+.5f-u.Z)*(v.X-u.X);
                    float ab=Side(a,b),bc=Side(b,c),ca=Side(c,a);
                    if(Math.Min(ab,Math.Min(bc,ca))>=0 || Math.Max(ab,Math.Max(bc,ca))<=0)texels.Add((x,z));
                }
            }
        }
        int rows=planes.Count*band,offset=0;
        var samples=new Vector4[width*rows];
        foreach(var (y,pixels) in planes)
        {
            foreach(var (x,z) in pixels)
                samples[offset+(band-1-z/Pitch)*width+x/Pitch]+=new Vector4(x+.5f,y,z+.5f,1);
            offset+=band*width;
        }
        for(int i=0;i<samples.Length;i++)
        {
            var sum=samples[i];
            if(sum.W>0)samples[i]=new(sum.X/sum.W,sum.Y/sum.W,sum.Z/sum.W,sum.W/16);
        }
        return new(width,rows,samples);
    }
}

internal sealed unsafe partial class ShadowDevice
{
    readonly Image wallSamples=new(),wallLight=new();
    int wallRows,wallGrid;
    internal int WallBand {get;private set;}=1;
    void StartFrontWall(Scene scene)
    {
        wallRows=0;WallBand=FrontWallChart.Bands(scene);
        if(!scene.Frame.Indoors || scene.Frame.World.RoomTrim.Count==0)return;
        var map=FrontWallChart.Read(scene);
        if(map.Rows==0)return;
        wallRows=map.Rows;
        Unit(11);
        Allocate(wallLight,map.Width,map.Rows,false);
        Allocate(wallSamples,map.Width,map.Rows,false);
        fixed(Vector4* samples=map.Samples)
            ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)gl.Get("TexSubImage2D"))
                (Texture,0,0,0,map.Width,map.Rows,RGBA,Float,samples);
    }
    void ShadeFrontWall()
    {
        if(wallRows==0 || dirtyDirect.Count==0)return;
        Unit(11);bindTexture(Texture,wallSamples.Id);
        triple(P("frontSize"),wallSamples.W,wallRows,0);
        DrawProbe(0,0,wallLight.W,wallRows,2,wallLight);
        ceilingKey=null;
    }
}
