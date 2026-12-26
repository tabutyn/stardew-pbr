namespace StardewPBR;

internal static class WestGorgeSlope
{
    internal const int Left=82*16, Right=87*16, Start=28*16, Crest=33*16, Toe=37*16;

    // This grassy tongue joins the plain path at its back and meets a
    // painted rock face at the front. Leave the path alongside it low.
    internal static float Height(int x,int y,int crest=Crest)
    {
        float across=Math.Clamp(Math.Min(x-Left,Right-x)/24f,0,1);
        float delay=16*(1-across);
        float t=Math.Clamp((y-Start-delay)/(crest-Start-delay),0,1);
        return WalkLevels.Rise*t*t*(3-2*t);
    }
}

internal sealed partial class Terrain
{
    readonly Dictionary<int,bool> westGorgeSurfaces=new();
    internal bool WestGorgeSurface(int i)=>westGorgeSurfaces.ContainsKey(i);
    internal bool WestGorgeFace(int i)=>westGorgeSurfaces.GetValueOrDefault(i);

    void FitWestGorgeSlope(Frame f)
    {
        var area=f.Area;
        var art=f.Profiles;
        int first=Math.Max(0,WestGorgeSlope.Left-area.X),last=Math.Min(w,WestGorgeSlope.Right-area.X);
        int top=Math.Max(0,WestGorgeSlope.Start-area.Y),bottom=Math.Min(h,WestGorgeSlope.Toe-area.Y);
        const int rise=WalkLevels.Rise;
        RockCourse Edge(int x)
        {
            int crest=WestGorgeSlope.Crest-area.Y;
            int toe=WestGorgeSlope.Toe-area.Y;
            int lip=art?.Lip(x,crest-4,crest+9,crest)??crest;
            lip=Math.Clamp(lip,crest-4,toe-rise);
            // Let the painted lip taper into one plumb front. The
            // pixel-scale cuts belong at the top, not down the wall.
            return new(lip,toe,toe,rise,0);
        }

        float Z(RockCourse rock,int x,int y)=>y>=rock.Lip?rock.Z(y):
            WestGorgeSlope.Height(x+area.X,y+area.Y,rock.Lip+area.Y);
        for(int x=first;x<last;x++)
        {
            var west=Edge(x);
            var east=Edge(x+1);
            for(int y=top;y<bottom;y++)
            {
                var tile=Tile(x,y);
                if(tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.Material!=null || tile.Stair!=0)continue;
                int i=y*w+x;
                if(IsRamp(i))continue;

                var cell=new BankCell(Z(west,x,y),Z(east,x+1,y),
                    Z(east,x+1,y+1),Z(west,x,y+1));
                traced.Remove(i);
                gradedCourses.Remove(i);
                crossGrades.Remove(i);
                elevation[i]=(short)MathF.Floor(cell.Center);
                bool rockFace=y>=Math.Min(west.Lip,east.Lip);
                westGorgeSurfaces.Add(i,rockFace);
                if(rockFace)
                {
                    gradedCourses[i]=cell;
                    face[i]=16;
                }
                else
                {
                    crossGrades[i]=cell;
                    face[i]=15;
                }
            }
        }
    }
}
