using System.Numerics;

namespace StardewPBR;

internal static class IslandOutletShell
{
    internal const int North=892,Shoulder=912,Landing=948,Join=956,South=972,Step=4;
    internal const int Left=IslandOutlet.Left,Right=IslandOutlet.Right;
    const int InsideLeft=Left+16,InsideRight=Right-16;
    const float Upper=WalkLevels.Rise,Water=Terrain.DefaultWater;

    internal static bool Covers(int x,int y)=>
        x>=Left && x<Right && y>=North && y<South &&
        (y<Shoulder?x>=InsideLeft && x<InsideRight:
         y<Join || x<InsideLeft || x>=InsideRight);

    internal static float Vertex(float x,float y)
    {
        float across=Math.Clamp((16-Math.Min(x-Left,Right-x))/16,0,1);
        float side=across*Math.Clamp((y-North)/(Shoulder-North),0,1);
        const int toe=928;
        float south=Math.Clamp((y-toe)/(Landing-toe),0,1);
        float steep=Math.Max(side,south);
        return Water+(Upper-Water)*steep;
    }

    // Evaluate the same two triangles used by the orbit ground patch.
    internal static float Floor(float x,float y)
    {
        float a=MathF.Floor(x/Step)*Step,b=MathF.Floor(y/Step)*Step;
        float u=(x-a)/Step,v=(y-b)/Step;
        float rear=Vertex(a,b),front=Vertex(a+Step,b+Step);
        if(u>=v)return rear*(1-u)+Vertex(a+Step,b)*(u-v)+front*v;
        return rear*(1-v)+Vertex(a,b+Step)*(v-u)+front*u;
    }
}

internal sealed partial class Terrain
{
    internal bool HasIslandOutletShell=>tiles.Any(tile=>tile.IslandOutletShell);

    void WriteIslandOutletShell(MapWindow area,int first,int end)
    {
        if(!HasIslandOutletShell)return;
        int left=Math.Max(first,IslandOutletShell.Left-area.X),right=Math.Min(end,IslandOutletShell.Right-area.X);
        int top=Math.Max(0,IslandOutletShell.North-area.Y),bottom=Math.Min(h,IslandOutletShell.South-area.Y);
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            int col=x+area.X,row=y+area.Y;
            if(!IslandOutletShell.Covers(col,row))continue;
            float z=IslandOutletShell.Floor(col+.5f,row+.5f);
            int projected=(int)MathF.Floor(y+.5f-z);
            if((uint)projected>=(uint)h || Edited(projected*w+x))continue;
            int i=y*w+x;
            floor[i]=floor[i]==0?(short)MathF.Floor(z):Math.Max(floor[i],(short)MathF.Floor(z));
        }
    }
}

internal sealed partial class WorldAssembly
{
    void DrawIslandOutletShell(Terrain land,MapWindow area)
    {
        if(!land.HasIslandOutletShell)return;
        const int size=IslandOutletShell.Step;
        int left=Math.Max(area.X,IslandOutletShell.Left),right=Math.Min(area.X+w,IslandOutletShell.Right);
        int top=Math.Max(area.Y,IslandOutletShell.North),bottom=Math.Min(area.Y+h,IslandOutletShell.South);
        for(int y=top;y<bottom;y+=size)
        for(int x=left;x<right;x+=size)
        {
            if(!IslandOutletShell.Covers(x,y))continue;
            int end=Math.Min(right,x+size),front=Math.Min(bottom,y+size);
            var a=Point(x,y);var b=Point(end,y);var c=Point(end,front);var d=Point(x,front);
            float mid=(a.Z+b.Z+c.Z+d.Z)*.25f;
            int projected=(int)MathF.Floor(y-area.Y+size*.5f-mid);
            if((uint)projected>=(uint)h || land.Edited(projected*w+x-area.X))continue;
            var n=Vector3.Normalize(Vector3.Cross(b-a,d-a));
            bool water=a.Z==Terrain.DefaultWater && b.Z==a.Z && c.Z==a.Z && d.Z==a.Z;
            bool cap=a.Z==WalkLevels.Rise && b.Z==a.Z && c.Z==a.Z && d.Z==a.Z;
            Quad(a,b,c,d,n,underDeck:water,unpainted:true,rockSide:!water && !cap,paintHiddenGround:cap);
        }

        JoinBank(IslandOutletShell.Left,Vector3.UnitX);
        JoinBank(IslandOutletShell.Right,-Vector3.UnitX);
        DrawWestFoot();

        void DrawWestFoot()
        {
            // The overhanging arch leaves the lower sand behind the
            // west cheek out of sight at the native camera angle.
            int x0=Math.Max(area.X,IslandOutletShell.Left-40);
            int x1=Math.Min(area.X+w,IslandOutletShell.Left);
            int y0=Math.Max(area.Y,816),y1=Math.Min(area.Y+h,IslandOutletShell.Shoulder);
            if(x0>=x1 || y0>=y1)return;
            for(int y=y0;y<y1;y+=size)
            for(int x=x0;x<x1;x+=size)
            {
                if(land.Edited((y-area.Y)*w+x-area.X))continue;
                int r=Math.Min(x+size,x1),b=Math.Min(y+size,y1);
                Quad(new(x-area.X,y-area.Y,0),new(r-area.X,y-area.Y,0),
                    new(r-area.X,b-area.Y,0),new(x-area.X,b-area.Y,0),
                    Vector3.UnitZ,unpainted:true,paintHiddenGround:true);
            }
        }

        // The native side bank ends above the channel. Carry the stone
        // down to the lower bed, without spanning the stream entrance.
        void JoinBank(int edge,Vector3 normal)
        {
            int x=edge-area.X;
            if((uint)x>=w)return;
            int start=Math.Max(area.Y,IslandOutletShell.North-4);
            int end=Math.Min(area.Y+h,IslandOutletShell.Shoulder);
            for(int y=start;y<end;y+=size)
            {
                int next=Math.Min(end,y+size);
                var a=new Vector3(x,y-area.Y,WalkLevels.Rise);
                var b=new Vector3(x,next-area.Y,WalkLevels.Rise);
                if((uint)(y-area.Y-WalkLevels.Rise)>=h || land.Edited((y-area.Y-WalkLevels.Rise)*w+x))continue;
                Quad(a with {Z=Terrain.DefaultWater},b with {Z=Terrain.DefaultWater},
                    b,a,normal,unpainted:true,rockSide:true);
            }
        }

        Vector3 Point(int x,int y)=>new(x-area.X,y-area.Y,IslandOutletShell.Vertex(x,y));
    }
}
