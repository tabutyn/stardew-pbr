using System.Numerics;

namespace StardewPBR;

internal enum AreaMethod { Sampled,Cascades,Reference,Center }
internal enum AreaShape { Rectangle,WindowMesh,Point,Ring,Disk,Twin,Hearth }
internal enum AreaTint { Warm,Neutral,Cool,Custom }

// Session-only configuration. The room selects the emitter. Both
// cameras submit receivers through the same GpuFrame transport.
internal sealed record AreaLight
{
    internal bool Enabled {get;init;}
    internal AreaShape Shape {get;init;}
    internal AreaMethod Method {get;init;}
    internal AreaTint Tint {get;init;}
    internal Vector3 Custom {get;init;}=new(1,.32f,.09f);
    internal int Width {get;init;}=16;
    internal int Height {get;init;}=32;
    internal int Offset {get;init;}
    internal int Power {get;init;}=100;
    internal Vector3 Color=>Tint switch {
        AreaTint.Neutral=>Vector3.One,AreaTint.Cool=>new(.48f,.72f,1),
        AreaTint.Custom=>Custom,_=>new(1,.67f,.36f)};
}

internal readonly record struct AreaEmitter(AreaLight Lamp,Vector3 Origin,Vector3 Color,WindowLight Windows,int Pane)
{
    internal Structure? Glass {get;init;}=null;
    internal Vector3 Placement {get;init;}=default;
    internal const int Samples=256;
    internal const int Batch=16;
    internal const int Levels=4;
    internal const int AtlasRows=Levels+Samples/Batch+1;
    internal static int Rays(int level)=>4<<level;
    internal static int Pitch(int level)=>1<<level;
    internal static int Start(int level)=>level==0?0:End(level-1);
    internal static int End(int level)=>level==Levels-1?4096:12*Pitch(level)-4;

    internal static AreaEmitter Read(GpuFrame data)
    {
        var lamp=data.Settings.Lab;
        if(lamp.Shape==AreaShape.Hearth)
        {
            // The live fixture already integrates the native animated flame.
            // Do not send a second point source from the same socket.
            var flame=data.Fixtures.FirstOrDefault(f=>f.Hearth);
            return new(lamp,flame.Point,flame.Color*lamp.Color,WindowLight.Empty,0);
        }
        if(lamp.Shape==AreaShape.WindowMesh)lamp=lamp with {Width=16,Height=32,Offset=0};
        var windows=data.World?.Windows??WindowLight.Empty;
        var area=data.World?.Frame.Area??default;
        var center=new Vector3(88-area.X,66-area.Y,24);
        int pane=0;
        if(windows.Count>0)
        {
            float best=float.PositiveInfinity;
            for(int i=0;i<windows.Count;i++)
            {
                var p=windows.Atlas[i*WindowLight.Stride];
                float distance=Math.Abs(p.X+8-center.X);
                if(distance>=best)continue;
                best=distance;
                pane=i;
                center.Y=p.Y+p.W+1;
                center.Z=p.Z-16+p.W+1;
            }
            center.X=windows.Atlas[pane*WindowLight.Stride].X+8;
        }
        center.X+=lamp.Offset;
        if(lamp.Shape!=AreaShape.Point)center.Z=Math.Max(center.Z,lamp.Height*.5f+1);
        bool dark=data.Sky.Shutters || (windows.Count==0 && lamp.Shape==AreaShape.WindowMesh);
        var source=new AreaEmitter(lamp,center,dark?default:lamp.Color,windows,pane);
        if(lamp.Shape==AreaShape.WindowMesh && windows.Count>0 && data.World is { } scene)
        {
            var mount=windows.Atlas[pane*WindowLight.Stride];
            foreach(var (id,art) in scene.Frame.World.Fixtures)
            {
                var body=scene.Proxies[id];
                if(art.Layout.Kind!=FixtureKind.Window || body.Art.X!=mount.X ||
                    body.Art.Y!=mount.Y-mount.Z || body.Mesh==null)continue;
                return source with {Glass=body.Mesh,Placement=WorldPrimitives.Placement(body,scene.Support(body)+body.Lift)};
            }
        }
        return source;
    }

    // Rasterize the room-facing triangles of the glass, including the real
    // recess. A mask alone would light the wood between separated panes.
    internal Vector3[] PaneSamples()
    {
        var cells=new Vector3[512];
        if(Glass==null)return cells;
        foreach(var face in Glass.WorldFaces)
        {
            if(face.CastsShadow || face.Normal.Y<.99f)continue;
            var a=face.A+Placement;
            var b=face.B+Placement;
            var c=face.C+Placement;
            var u=ArtCamera.Project(b-a);var v=ArtCamera.Project(c-a);
            float det=Cross(u,v);
            if(Math.Abs(det)<.00001f)continue;
            for(int i=0;i<cells.Length;i++)
            {
                if(Windows.Atlas[Pane*WindowLight.Stride+1+i].X<=0)continue;
                var d=new Vector2(i%16-7.5f,i/16-15.5f)+ArtCamera.Project(Origin-a);
                float s=Cross(d,v)/det,t=Cross(u,d)/det;
                if(s<-.001f || t<-.001f || s+t>1.001f)continue;
                cells[i]=a+s*(b-a)+t*(c-a)+Vector3.UnitY*.03f;
            }
        }
        return cells;
        static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
    }

    // Each source is a normalized distribution. Consecutive pairs in a
    // finer row subdivide one parent stratum. The 16 reference batches
    // visit every 16x16 cell once, with coverage across the light each draw.
    internal Vector4[] Atlas()
    {
        var samples=new Vector4[(AtlasRows+8)*Batch*4]; // position + power, 32 bins across
        var mask=new List<Vector3>();
        if(Lamp.Shape==AreaShape.WindowMesh && Windows.Count>0)
        {
            var cells=PaneSamples();
            for(int i=0;i<512;i++)
            {
                var uv=Grid(i,9);
                int index=(int)(uv.X*16)+16*(int)(uv.Y*32);
                if(cells[index]==default)continue;
                mask.Add(cells[index]);
                samples[AtlasRows*64+index]=new(cells[index].Y,0,0,0);
            }
        }
        for(int row=0;row<AtlasRows;row++)
        {
            int count=row<Levels?Rays(row):row==Levels?1:Batch;
            for(int j=0;j<count;j++)
            {
                bool reference=row>Levels;
                int k=reference?j*Batch+((row-Levels-1+5*j)%Batch):j;
                int size=reference?Samples:count;
                var uv=Grid(k,BitOperations.Log2((uint)size));
                float s=(k+.5f)/size;
                Vector3 color=Vector3.One;
                Vector2 q=uv-new Vector2(.5f);
                switch(Lamp.Shape)
                {
                    case AreaShape.Point:q=default;break;
                    case AreaShape.Ring:
                        float angle=MathF.Tau*s;
                        q=new Vector2(MathF.Cos(angle),MathF.Sin(angle))*.5f;
                        break;
                    case AreaShape.Disk:
                        // Concentric square-to-disk mapping retains adjacent strata.
                        if(q!=Vector2.Zero)
                        {
                            bool x=MathF.Abs(q.X)>MathF.Abs(q.Y);
                            float r=x?q.X:q.Y;
                            float theta=MathF.PI*.25f*(x?q.Y/r:2-q.X/r);
                            q=new Vector2(MathF.Cos(theta),MathF.Sin(theta))*r;
                        }
                        break;
                    case AreaShape.WindowMesh:
                        if(mask.Count==0)color=default;
                        break;
                    case AreaShape.Twin:
                        if(size>1)
                        {
                            bool right=q.X>0;
                            q.X=q.X*2+(right?.5f:-.5f);
                            color*=right?new Vector3(.18f,.55f,1):new Vector3(1,.22f,.08f);
                        }
                        else color=new(.59f,.385f,.54f);
                        break;
                }
                if(count==1)q=default;
                // Keep the integral untinted. A flickering flame changes radiance,
                // not visibility, so the reference can still converge.

                var position=Origin+new Vector3(q.X*Lamp.Width,0,-q.Y*Lamp.Height);
                if(mask.Count>0 && count>1)position=mask[(int)(s*mask.Count)];
                int a=row*64+j*2;
                samples[a]=new(position,1);
                samples[a+1]=new(color*(Lamp.Power*.01f),0);
            }
        }
        return samples;
    }
    static Vector2 Grid(int i,int bits)
    {
        float x=.5f,y=.5f;
        for(int b=0;b<bits;b++,i>>=1)
            if(((bits-b)&1)==1)y=(y+(i&1))*.5f;
            else x=(x+(i&1))*.5f;
        return new(x,y);
    }
}
