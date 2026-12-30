using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// The Town weir paints two animated layers over a continuous rock course.
// Keep those texels on a separate folded surface. Y-Z stays equal to the
// native sprite row along the feeder, over the lip and into the spray.
internal sealed class RiverFall
{
    internal const int Left=TownRiverCliff.FallLeft-16,Width=96,Height=112;
    internal const int FrameCount=17,Interval=100;
    const int Upper=TownRiverCliff.UpperWater,Lower=Terrain.DefaultWater;
    const int Lip=TownRiverCliff.FallLip,Toe=72,DropY=Toe+8,Contact=DropY-Lower;
    internal const int Pool=80;
    internal readonly int X,Y;
    readonly uint[][] frames;
    readonly bool[] covered=new bool[Width*Height];
    internal readonly record struct Panel(Vector3 A,Vector3 B,Vector3 C,Vector3 Normal,int Start,int End);
    internal readonly Panel[] Panels;

    internal RiverFall(MapWindow area,uint[][] frames)
    {
        X=Left-area.X;Y=-area.Y;
        this.frames=frames;
        foreach(var frame in frames)
            for(int i=0;i<covered.Length;i++)covered[i]|=frame[i]>>24!=0;
        Panels=new[]{Strip(0,Lip),Strip(Lip,38),Strip(38,Contact),Strip(Contact,Height)};
        Panel Strip(int start,int end)
        {
            var a=Point(0,start);
            var b=Point(Width,start);
            var c=Point(0,end);
            return new(a,b,c,Vector3.Normalize(Vector3.Cross(b-a,c-a)),start,end);
        }
    }

    internal bool Covers(int x,int y)=>(uint)(x-X)<Width && (uint)(y-Y)<Height && covered[(y-Y)*Width+x-X];
    internal int Phase(double seconds)=>(int)(Math.Max(0,seconds)*1000/Interval)%frames.Length;
    internal uint Pixel(int u,int row,int phase)=>frames[phase][row*Width+u];

    internal Vector3 Point(float u,float row)
    {
        float z=row<=Lip?Upper:row<38?Upper+(DropY-38-Upper)*(row-Lip)/(38-Lip):Max(Lower,DropY-row);
        return new(X+u,Y+row+z,z);
    }

    internal bool Sample(int x,int y,int phase,out uint ink,out Vector3 point,out Vector3 normal)
    {
        ink=0;point=normal=default;
        int row=y-Y,u=x-X;
        if((uint)u>=Width || (uint)row>=Height || (ink=Pixel(u,row,phase))>>24==0)return false;
        point=Point(u+.5f,row+.5f);
        normal=Panels[row<Lip?0:row<38?1:row<Contact?2:3].Normal;
        return true;
    }

    // One continuous line of pressure, clipped to the current scene.
    // The emitter never becomes the previous point in a cursor stroke.
    internal bool Impact(Scene scene,out Vector3 west,out Vector3 east)
    {
        int y=Y+Contact+3,l=Math.Max(1,X+21),r=Math.Min(scene.W-2,X+Width-21);
        west=new(l,y+Lower,Lower);east=new(r,y+Lower,Lower);
        return l<r && CursorRipples.Wet(scene,west) && CursorRipples.Wet(scene,east);
    }
}

internal sealed partial class Survey
{
    internal double AnimationTime {get;init;}

    // Project each planar span once. Its two triangles have the same
    // affine UV transform in an orthographic view. Test the animated
    // stencil before writing depth, so the stone and water remain visible
    // through openings and a nearer actor always wins.
    void DrawFall()
    {
        if(scene.Frame.World.Fall is not { } fall || WaterMode==WaterView.Hidden || elevationMap)return;
        int phase=fall.Phase(AnimationTime);
        foreach(var panel in fall.Panels)
        {
            var a=Project(panel.A);
            var b=Project(panel.B)-a;
            var c=Project(panel.C)-a;
            float det=b.X*c.Y-b.Y*c.X;
            if(Abs(det)<.0001f)continue;
            int left=Math.Max(0,(int)Floor(a.X+Min(b.X,0)+Min(c.X,0)));
            int right=Math.Min(rw,(int)Ceiling(a.X+Max(b.X,0)+Max(c.X,0)));
            int top=Math.Max(0,(int)Floor(a.Y+Min(b.Y,0)+Min(c.Y,0)));
            int bottom=Math.Min(rh,(int)Ceiling(a.Y+Max(b.Y,0)+Max(c.Y,0)));
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float u=(dx*c.Y-dy*c.X)/det,v=(dy*b.X-dx*b.Y)/det;
                if(u<0 || u>=1 || v<0 || v>=1)continue;
                int row=panel.Start+(int)(v*(panel.End-panel.Start));
                uint ink=fall.Pixel((int)(u*RiverFall.Width),row,phase);
                if(ink>>24==0)continue;
                float z=a.Z+u*b.Z+v*c.Z;
                int i=y*rw+x;
                bool foam=panel.Normal.Z==1;
                if(z+(foam?.05f:0)<depth[i])continue;
                if(WaterMode==WaterView.Transparent && channel!=DisplayMode.Original)
                    ink=(ink>>1)&0x7f7f7f7fu;
                if(normals)pixels[i]=Pack(Scene.EncodeNormal(calibration.Normal(panel.Normal)));
                else if(materialChannel)pixels[i]=Pack(ReviewLayers.MaterialColor(new(0,.18f),channel));
                else if(channel==DisplayMode.Mesh)pixels[i]=Pack(OrbitArt.Tint(0xffcf9970u,panel.Normal));
                else pixels[i]=ShorePaint.Over(ink,pixels[i]);
                if(foam || ink>>24<32)continue;
                depth[i]=z;
                if(fragmentNormal==null)continue;
                fragmentOwner![i]=-1;
                fragmentNormal[i]=panel.Normal;
                fragmentMetal![i]=false;
            }
        }
    }
}
