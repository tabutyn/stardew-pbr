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
        foreach(var piece in bed.Details)
        {
            bedLevel=piece.Level;
            var a=Project(piece.A);var b=Project(piece.B);
            var c=Project(piece.C);var d=Project(piece.D);
            var normal=Vector3.Normalize(Vector3.Cross(piece.B-piece.A,piece.D-piece.A));
            Triangle(a,b,c,normal,bedLevel,spriteInk:piece.Ink);
            Triangle(a,c,d,normal,bedLevel,spriteInk:piece.Ink);
        }
        drawingBed=null;
    }

    void BottomFragment(int x,int y,int i,float z,Vector3 normal,uint pigment)
    {
        var hit=Unproject(x,y,z);
        var color=pigment==0?drawingBed!.Color(hit,bedLevel):Rgb(pigment);
        // Depth is measured at the reprojected triangle, not the surface
        // pixel directly above it. Preserve the shallow gravel in daylight.
        float weight=BedVisibility(bedLevel-hit.Z);
        var physical=calibration.Normal(normal);
        color*=.92f+Vector3.Dot(physical,new Vector3(-.18f,.25f,.08f));
        uint ink=Pack(Vector3.Min(color,new Vector3(255)));
        pixels[i]=(ink&0xffffffu)|((uint)Round(weight*255)<<24);
        depth[i]=z;
        if(fragmentNormal!=null)fragmentNormal[i]=normal;
    }

    internal static float BedVisibility(float depth)=>.89f*Exp(-.061f*Max(0,depth));

    internal static Vector3 Transmitted(uint ink)=>Vector3.Min(new Vector3(255),
        Rgb(ink)*new Vector3(.73f,.98f,1.06f)+new Vector3(3,16,34));

    void ThroughWater(FishLayer? fish)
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
                    // Only the sediment receives the shadow. The open
                    // fraction of the fish is applied over both layers later.
                    if(fish!=null)
                    {
                        int j=(int)Floor(p.X)+w*(int)Floor(p.Y-p.Z);
                        var below=fish.Through(j,w,Reflections.SubmergedShift(water.WakeBend(j,Rings)));
                        if(below.Open>.0001f)rgb*=below.Transmission.X/below.Open;
                    }
                    pixels[i]=Pack(Vector3.Lerp(Rgb(pixels[i]),rgb,clear?.88f:(ink>>24)/255f));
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
