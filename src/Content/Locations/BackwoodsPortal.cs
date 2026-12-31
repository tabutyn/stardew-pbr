using System.Numerics;

namespace StardewPBR;

// The road disappears to the west, under the path. Its brickwork is
// drawn on three different map layers. Keep the camera-facing strip
// registered, then turn its courses around the open end of the tunnel.
internal static class BackwoodsPortal
{
    internal const int West=356,East=384,Top=416,Foot=528,Center=488,Radius=29;
    internal const int Depth=56;
    internal static int Rear(int rise)=>Math.Min(Top,Center-Radius-rise);
    internal static bool Keystone(int x,int y,int tile)=>x==23 && y==30 && tile==1677;

    internal static float Clearance(float y,int rise)
    {
        float t=(y-Center)/Radius;
        return Math.Abs(t)>1?0:rise*(.28f+.52f*MathF.Sqrt(MathF.Max(0,1-t*t)));
    }
}

internal sealed partial class Terrain
{
    void FitPortal(Frame f)
    {
        if(f.World.PortalStone==null)return;
        int step=f.Reconstruction.CliffRise;
        int rear=BackwoodsPortal.Rear(step);
        var area=f.Area;
        for(int x=Math.Max(0,BackwoodsPortal.West-area.X);x<Math.Min(w,BackwoodsPortal.East-area.X);x++)
        for(int y=Math.Max(0,rear-area.Y);y<Math.Min(h,BackwoodsPortal.Foot-area.Y);y++)
        {
            int z=BackwoodsPortal.Foot-area.Y-y;
            // A short diagonal chamfer connects the forward-facing
            // brickwork to the side wall at its exposed shoulder.
            int u=x+area.X-BackwoodsPortal.West;
            int Z(int dx,int dy)=>Math.Clamp(z-dy-Math.Max(0,15-u-dx),0,step);
            SetRockCourseCell(y*w+x,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)));
        }
    }

    void OpenPortal(Frame f,int first,int end)
    {
        if(f.World.PortalStone==null)return;
        int rise=f.Reconstruction.CliffRise;
        for(int v=-BackwoodsPortal.Radius;v<BackwoodsPortal.Radius;v++)
        {
            int y=BackwoodsPortal.Center+v-f.Area.Y;
            if((uint)y>=h)continue;
            float bottom=BackwoodsPortal.Clearance(v+BackwoodsPortal.Center+.5f,rise);
            int edge=BackwoodsPortal.East-f.Area.X;
            for(int x=Math.Max(first,edge-BackwoodsPortal.Depth);x<Math.Min(end,edge);x++)
            {
                floor[y*w+x]=(short)rise;
                cliffGaps[y*w+x]=new(0,bottom);
            }
        }
    }
}

internal abstract partial class WorldPrimitives
{
    protected enum PortalPart { None, Brick, Road, End, Rock }
    protected PortalPart portalPart;

    protected void DrawPortal()
    {
        var area=scene.Frame.Area;
        int x=BackwoodsPortal.East-area.X,y=BackwoodsPortal.Center-area.Y;
        int rise=scene.Frame.Reconstruction.CliffRise;
        const int radius=BackwoodsPortal.Radius;
        var back=new Vector3(-BackwoodsPortal.Depth,0,0);
        Vector3 Point(float v,float z)=>new(x,y+v,z);
        void Strip(float u,float v,float left,float right)
        {
            var a=Point(u,left);var b=Point(v,right);
            Quad(a,b,Point(v,rise),Point(u,rise),Vector3.UnitX);
            var inward=Vector3.Normalize(Vector3.Cross(back,b-a));
            Quad(a,b,b+back,a+back,inward);
        }
        // Close the return from the rock wall to the first jamb. The
        // ordinary join here would also seal the mouth of the tunnel.
        portalPart=PortalPart.Rock;
        int start=BackwoodsPortal.Top-BackwoodsPortal.Center;
        Quad(Point(start,0),Point(-40,0),Point(-40,rise),Point(start,rise),Vector3.UnitX);
        portalPart=PortalPart.Brick;
        int south=BackwoodsPortal.Foot-BackwoodsPortal.Center;
        Quad(Point(-40,0),Point(-radius,0),Point(-radius,rise),Point(-40,rise),Vector3.UnitX);
        Quad(Point(radius,0),Point(south,0),Point(south,rise),Point(radius,rise),Vector3.UnitX);
        float jamb=BackwoodsPortal.Clearance(BackwoodsPortal.Center-radius,rise);
        Strip(-radius,-radius,0,jamb);
        for(int v=-radius;v<radius;v++)
            Strip(v,v+1,BackwoodsPortal.Clearance(BackwoodsPortal.Center+v,rise),
                BackwoodsPortal.Clearance(BackwoodsPortal.Center+v+1,rise));
        Strip(radius,radius,jamb,0);
        var l=Point(-radius,0);var r=Point(radius,0);
        portalPart=PortalPart.Road;
        Quad(l,r,r+back,l+back,Vector3.UnitZ);
        portalPart=PortalPart.End;
        Quad(l+back,r+back,Point(radius,rise)+back,Point(-radius,rise)+back,Vector3.UnitX);
        portalPart=PortalPart.None;
    }

}

internal sealed partial class Survey
{
    uint PortalInk(Vector3 p,Vector3 normal)
    {
        if(portalPart==PortalPart.End)return 0xff19131au;
        var area=scene.Frame.Area;
        int x=(int)MathF.Floor(p.X)+area.X,y=(int)MathF.Floor(p.Y)+area.Y;
        if(portalPart==PortalPart.Road)
        {
            // The southern edge of the road can be overpainted by bushes.
            // Carry the dark asphalt from just inside the tunnel instead.
            int u=392-area.X,v=(y is 487 or 488 && (x&15)<6?488:476)-area.Y;
            return (uint)u<w && (uint)v<h?OrbitArt.Rgb(scene.Frame,v*w+u):0xff473940u;
        }
        if(portalPart==PortalPart.Rock && scene.Frame.World.Rock is { } rock)
            return rock[(y&15)+16*((int)(64-p.Z)&31)];
        int col=(normal.X>.9f?y:x)%13;
        int row=(normal.Z>.9f?y:-(int)MathF.Floor(p.Z))&15;
        return scene.Frame.World.PortalStone![row*16+col];
    }
}
