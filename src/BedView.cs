using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Survey
{
    internal WaterView WaterMode;
    LakeBed? drawingBed;
    int bedLevel;

    // Project the shared floor once for the fixed sprite camera. Store
    // transmitted albedo and its weight, never a copy of the lit frame.
    internal static uint[] NativeBottom(Scene s,LakeBed bed)
    {
        if(bed.Patches.Count==0)return Array.Empty<uint>();
        var image=new uint[s.W*s.H];
        var c=s.Frame.Reconstruction;
        var camera=new Survey(s.W,s.H,new(0,c.Pitch),false,image,
            lens:new(s.W,s.H,default,default),calibration:c){scene=s,endRow=s.H};
        camera.DrawBottom(bed);
        return image;
    }

    void DrawBottom(LakeBed bed)
    {
        drawingBed=bed;
        Array.Fill(depth,float.NegativeInfinity);
        foreach(var p in bed.Patches)
        {
            bedLevel=p.Level;
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                var n=Vector3.Normalize(Vector3.Cross(b-a,c-a));
                Triangle(Project(a),Project(b),Project(c),n,p.Level);
            }
            Face(p.A,p.B,p.C);Face(p.A,p.C,p.D);
        }
        drawingBed=null;
    }

    void BottomFragment(int x,int y,int i,float z,Vector3 normal)
    {
        var hit=Unproject(x,y,z);
        var color=drawingBed!.Color(hit,bedLevel);
        // Modest visibility through normal water. The inspection modes
        // can expose the full albedo without altering shoreline or fish.
        float drop=Max(0,bedLevel-hit.Z);
        float weight=.36f/(1+.14f*drop);
        var physical=calibration.Normal(normal);
        color*=.92f+Vector3.Dot(physical,new Vector3(-.18f,.25f,.08f));
        uint ink=Pack(Vector3.Min(color,new Vector3(255)));
        pixels[i]=(ink&0xffffffu)|((uint)Round(weight*255)<<24);
        depth[i]=z;
        if(fragmentNormal!=null)fragmentNormal[i]=normal;
    }

    internal static Vector3 Transmitted(uint ink)=>Vector3.Min(new Vector3(255),
        Rgb(ink)*new Vector3(.43f,.89f,.99f)+new Vector3(4,19,47));

    void ThroughWater()
    {
        if(up<=0 || elevationMap || channel==DisplayMode.Original || scene.Water is not { } water ||
            water.Bed.Patches.Count==0 || WaterMode==WaterView.Normal && (!paint || materialChannel))return;
        // Render only the submerged triangles with the identical camera
        // and depth test. Their nearest hit is behind the visible water.
        int count=rw*rh;
        var buffer=scratch?.Bottom??new BedBuffer(count);
        if(scratch!=null)scratch.Bottom=buffer;
        // Fish, ripples and lights can change every draw while the
        // camera and the submerged geometry stay still.
        var lens=new OrbitLens(rw,rh,pivot,anchor,scale);
        if(buffer.Source!=water.Bed || buffer.View!=view || buffer.Lens!=lens)
        {
            var layer=new Survey(w,h,view,false,buffer.Ink,buffer.Depth,lens,calibration:calibration)
                {scene=scene,endRow=rh,fragmentNormal=buffer.Normal};
            layer.DrawBottom(water.Bed);
            buffer.Source=water.Bed;
            buffer.View=view;
            buffer.Lens=lens;
        }
        bool hidden=WaterMode==WaterView.Hidden;
        Parallel.For(0,rh,lightWorkers,y=>{
            for(int x=0;x<rw;x++)
            {
                int i=y*rw+x;
                float z=buffer.Depth[i];
                if(!float.IsFinite(z) || !float.IsFinite(depth[i]) || fragmentNormal!=null && fragmentOwner![i]!=-1)continue;
                var p=WaterHit(Unproject(x,y,depth[i]));
                if(!CursorRipples.Wet(scene,p))continue;
                uint ink=buffer.Ink[i];
                var n=buffer.Normal[i];
                if(hidden)
                {
                    depth[i]=z;
                    pixels[i]=!paint?Shade(n,Unproject(x,y,z).Z):
                        materialChannel?MaterialPixel(-1,-1,-1,ink|0xff000000u,false):
                        fragmentNormal==null?Pack(OrbitArt.Tint(ink,n)):ink|0xff000000u;
                    if(fragmentNormal!=null)
                    {
                        fragmentNormal[i]=n;
                        fragmentMetal![i]=false;
                    }
                }
                else if(paint && !materialChannel)
                {
                    bool clear=WaterMode==WaterView.Transparent;
                    var rgb=clear?Vector3.Lerp(Rgb(ink),Transmitted(ink),.32f):Transmitted(ink);
                    pixels[i]=Pack(Vector3.Lerp(Rgb(pixels[i]),rgb,clear?.82f:(ink>>24)/255f));
                }
                else if(!materialChannel)pixels[i]=Pack(Vector3.Lerp(Rgb(pixels[i]),Rgb(Shade(n,p.Z)),.75f));
            }
        });
    }
}

internal sealed class BedBuffer
{
    internal LakeBed? Source;
    internal Orbit View;
    internal OrbitLens Lens;
    internal readonly float[] Depth;
    internal readonly uint[] Ink;
    internal readonly Vector3[] Normal;
    internal BedBuffer(int count)
    {
        Depth=new float[count];Ink=new uint[count];Normal=new Vector3[count];
    }
}
