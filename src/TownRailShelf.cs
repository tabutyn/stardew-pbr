using System.Numerics;

namespace StardewPBR;

internal static class TownRailShelf
{
    // Include the low field between the two native terraces. A clipped
    // view can otherwise begin on a false continuation of the lower wall.
    internal static readonly TownCliffCourses.Band Band=new(1968,2080,TownCliffCourses.EastBank.Bottom,1376,0,83);
    const int Side=2016;
    const float Shelf=TownTerraces.Terrace;

    internal static bool Native(Func<int,int,int> rock)=>
        (rock(126,72),rock(126,73),rock(126,77),rock(126,79),rock(126,83),rock(128,83),rock(129,83))==
        (441,466,391,441,541,546,547);

    static readonly Vector2[] North={new(2016,1143),new(2049,1142),new(2051,1127),new(2080,1125)};
    static readonly Vector2[] SideLip={
        new(2017,1143),new(2017,1152),new(2024,1163),new(2034,1176),
        new(2039,1188),new(2038,1196),new(2032,1205),new(2020,1210),
        new(2021,1231),new(2019,1244),new(2024,1260),new(2021,1276),new(2020,1330)};
    static readonly Vector2[] SideToe={
        new(2014,1143),new(2014,1166),new(2018,1178),new(2018,1194),
        new(2014,1210),new(2018,1245),new(2017,1278),new(2014,1315),new(2020,1328)};
    static readonly Vector2[] SouthLip={
        new(2016,1276),new(2024,1280),new(2035,1287),new(2047,1298),
        new(2060,1308),new(2073,1316),new(2080,1320)};
    static readonly Vector2[] SouthToe={
        new(2016,1324),new(2026,1333),new(2038,1340),new(2058,1340),new(2080,1342)};

    internal sealed class Surface
    {
        readonly float[] north,sideLip,sideToe,southLip,southToe;

        internal Surface(ElevationEdits? edits)
        {
            var lines=(edits?.Stencils??Array.Empty<GuideStencil>()).Where(s=>s.A!=s.B &&
                s.AX>=Side-8 && s.BX>=Side-8 && Math.Min(s.AY,s.BY)>=1120 && Math.Max(s.AY,s.BY)<=1350).ToArray();
            var crests=(edits?.CrestEdges??Array.Empty<CliffEdge>()).ToHashSet();
            north=Trace(North,Band.Left,Band.Right,false,CliffLine.Crest,6);
            sideLip=Trace(SideLip,Band.Top,Band.Bottom,true,CliffLine.Crest,6);
            sideToe=Trace(SideToe,Band.Top,Band.Bottom,true,CliffLine.Single,5);
            southLip=Trace(SouthLip,Band.Left,Band.Right,false,CliffLine.Crest,6);
            southToe=Trace(SouthToe,Band.Left,Band.Right,false,CliffLine.Toe,6);

            float[] Trace(Vector2[] native,int start,int end,bool side,CliffLine role,float reach)
            {
                var values=new float[end-start+1];
                var errors=Enumerable.Repeat(reach+.01f,values.Length).ToArray();
                for(int i=0;i<values.Length;i++)values[i]=NativeAt(native,start+i,side);
                foreach(var line in lines)
                {
                    var ink=line.Line==CliffLine.Single && crests.Contains(line.Edge)?CliffLine.Crest:line.Line;
                    if(ink!=role)continue;
                    Vector2 a=line.A,b=line.B;
                    if(side){a=new(a.Y,a.X);b=new(b.Y,b.X);}
                    if(a.X>b.X)(a,b)=(b,a);
                    if(a.X==b.X)continue;
                    int left=Math.Max(start,(int)a.X),right=Math.Min(end,(int)b.X);
                    for(int x=left;x<=right;x++)
                    {
                        float guess=NativeAt(native,x,side);
                        float at=a.Y+(b.Y-a.Y)*(x-a.X)/(b.X-a.X);
                        int i=x-start;
                        float error=MathF.Abs(guess-at);
                        if(error>=errors[i])continue;
                        errors[i]=error;
                        values[i]=at;
                    }
                }
                return values;
            }
        }

        internal float Height(int x,int y)
        {
            int col=x-Band.Left,row=y-Band.Top;
            float top=north[col];
            if(x<Side-3 || y<top)return 0;
            float foot=southToe[col],lip=southLip[col];
            if(y>=foot)return 0;
            float toe=sideToe[row],crest=Math.Max(sideLip[row],toe+1);
            float side=Math.Clamp((x-toe)/(crest-toe),0,1);
            float rise=Math.Clamp(foot-lip,4,Shelf);
            // The outside of the south face tapers toward the map edge.
            // Bring the plateau down to its painted crest near the face.
            float z=y>=lip?Math.Min(rise,foot-y):
                Shelf+(rise-Shelf)*Math.Clamp((y-lip+48)/48,0,1);
            return side*z;
        }

        static float NativeAt(Vector2[] guide,int at,bool side)
        {
            Vector2 Point(int i)=>side?new(guide[i].Y,guide[i].X):guide[i];
            for(int i=1;i<guide.Length;i++)
            {
                var a=Point(i-1);var b=Point(i);
                if(at>b.X && i<guide.Length-1)continue;
                float t=Math.Clamp((at-a.X)/(b.X-a.X),0,1);
                return a.Y+(b.Y-a.Y)*t;
            }
            return Point(0).Y;
        }
    }
}

internal sealed partial class Terrain
{
    bool townRailShelf;
    MapWindow townRailArea;

    bool TownRailSurface(int x,int y)
    {
        var span=TownRailShelf.Band;
        return townRailShelf && x+townRailArea.X>=span.Left && x+townRailArea.X<span.Right &&
            y+townRailArea.Y>=span.Top && y+townRailArea.Y<span.Bottom;
    }

    void FitTownRailShelf(Frame frame,CliffReliefField relief,int left,int right,int top,int bottom)
    {
        townRailShelf=true;
        var area=townRailArea=frame.Area;
        var span=TownRailShelf.Band;
        var surface=new TownRailShelf.Surface(frame.ElevationEdits);
        for(int col=left;col<right;col++)
        {
            // Keep the game projection ordered where a rough Base or
            // Crest crosses the face. One projected row can lose at most
            // one unit of height across each of its two world edges.
            var west=Profile(col);
            var east=Profile(col+1);
            for(int row=top;row<bottom;row++)
            {
                int x=col-area.X,y=row-area.Y,i=y*w+x,v=row-span.Top;
                if(!HilltopDry(Tile(x,y)) || Bank(i) || IsRamp(i) || CoastAt(x,y)!=null)continue;
                var cell=new BankCell(west[v],east[v],east[v+1],west[v+1]);
                bool wall=(cell.A+cell.B-cell.C-cell.D)*.5f>.36f ||
                    relief.Stone(col-span.Left,v) && Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.C-cell.D))>.75f;
                returnDetail.Remove(i);
                SetHilltopCell(x,y,cell,wall);
            }
        }

        float[] Profile(int x)
        {
            var values=new float[span.Bottom-span.Top+1];
            for(int row=span.Top;row<=span.Bottom;row++)
            {
                int i=row-span.Top;
                float z=surface.Height(x,row);
                values[i]=i==0?z:Math.Max(z,values[i-1]-1);
            }
            return values;
        }
    }
}
