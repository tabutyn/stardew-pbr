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
    void FitBridgeApproach(MapWindow area)
    {
        for(int j=0;j<tiles.Length;j++)
        {
            if(!tiles[j].PairedApproach)continue;
            bool level=tiles[j].LakeGorge;
            int left=j%columns*16,top=j/columns*16;
            var edge=tiles[j].WestGorgeLanding?null:Landscape?.At((left+area.X)/16,(top+area.Y)/16).Asset;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(IsRamp(i) || Bank(i) || CoastAt(x,y)!=null)continue;
                if(level)
                {
                    if(top+area.Y<WestGorgeSlope.Start && tiles[j].Material==null)
                        SetHilltopCell(x,y,new(0,0,0,0),false);
                    continue;
                }
                if(edge is {Side:true} or {Kind:ReliefKind.Cap})
                {
                    // Use the same rigid return on the upper socket of
                    // the deck, including the turn at the end of a face.
                    var c=edge.Cell(x-left,y-top);
                    int offset=WalkLevels.Rise-SpriteTile.Rise;
                    SetHilltopCell(x,y,new(c.A+offset,c.B+offset,c.C+offset,c.D+offset),true);
                    continue;
                }
                int col=x+area.X,row=y+area.Y;
                float Z(int u,int v)=>QuarryLanding.Approach(col+u,row+v);
                SetHilltopCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
            }
        }
    }

    readonly Dictionary<int,bool> westGorgeSurfaces=new();
    internal bool WestGorgeSurface(int i)=>westGorgeSurfaces.ContainsKey(i);
    internal bool WestGorgeFace(int i)=>westGorgeSurfaces.GetValueOrDefault(i);

    // The long grass tongue beside the west landing is one continuous
    // shelf. Its curved front finishes lower on the map than the short
    // wall to the west, but the two walls share the same upper level.
    readonly record struct Spur(int X,int Start,int Shelf,int Lip);
    static readonly Spur[] SpurContacts={
        new(1392,446,518,600),new(1408,450,530,607),new(1430,459,535,606),
        new(1450,473,539,598),new(1474,491,544,587),new(1504,515,552,574),new(1518,526,553,569)
    };

    internal static bool NativeGorgeSpur(Func<int,int,int> wall,Func<int,int,int> floor)=>
        wall(87,38)==467 && wall(90,37)==342 && wall(92,36)==342 &&
        wall(94,34)==419 && floor(88,35)==375;

    internal static ElevationEdits GorgeSpurGuides(ElevationEdits survey)
    {
        const int mapBottom=655,rise=WalkLevels.Rise;
        var bounds=SpurContacts.Select(p=>(p.X,p.Lip)).ToArray();
        var baseLine=new List<(int X,int Y)>();
        for(int i=1;i<bounds.Length;i++)
        {
            var a=bounds[i-1];var b=bounds[i];
            if(b.Lip+rise>mapBottom)continue;
            if(baseLine.Count==0 && a.Lip+rise>mapBottom)
            {
                int x=(int)MathF.Ceiling(a.X+(b.X-a.X)*(mapBottom-rise-a.Lip)/(float)(b.Lip-a.Lip));
                if(x<b.X)baseLine.Add((x,mapBottom));
            }
            baseLine.Add((b.X,b.Lip+rise));
        }
        var pen=new TerrainLineBuilder(survey);
        pen.SurveyWall(bounds,baseLine.ToArray());

        var fronts=survey.Fronts.ToDictionary(p=>p.Edge);
        var native=survey.NativeGuides.ToHashSet();
        var keep=Enumerable.Range(0,survey.Edges.Length).Where(i=>{
            var edge=survey.Edges[i];
            return !native.Contains(edge) || !fronts.TryGetValue(edge,out var front) ||
                edge.X*ElevationEdits.Cell<bounds[0].X || edge.X*ElevationEdits.Cell>=bounds[^1].X ||
                (front.CrestGuide??front.ToeGuide) is not (>=550 and <=623);
        }).ToArray();
        return survey.Keep(survey.Pins,keep).AddSurvey(pen.Finish(survey:true));
    }

    internal static float GorgeSpurHeight(int col,int row)
    {
        const float rise=WalkLevels.Rise;
        for(int i=1;i<SpurContacts.Length;i++)
        {
            var a=SpurContacts[i-1];
            var b=SpurContacts[i];
            if(col>b.X && i+1<SpurContacts.Length)continue;
            float t=Math.Clamp((col-a.X)/(float)(b.X-a.X),0,1);
            float start=a.Start+(b.Start-a.Start)*t,head=a.Shelf+(b.Shelf-a.Shelf)*t;
            float lip=a.Lip+(b.Lip-a.Lip)*t;
            return row>=lip?new CliffPlane(lip+rise,0,rise).Height(row):
                rise*Smooth((row-start)/(head-start));
        }
        return 0;
    }

    // The rear rim is a discontinuity. Keep the land between the
    // rear and front lips level. Sample the side once per cell to avoid
    // a reversed triangle where the crest goes behind the road.
    internal static bool OnSpur(int x,int y)
    {
        if(x<WestGorgeSlope.Left || x>SpurContacts[^1].X)return false;
        if(x==SpurContacts[^1].X)return y>=SpurContacts[^1].Start;
        if(x<SpurContacts[0].X)
            return y>=464-18*(x-WestGorgeSlope.Left)/(float)(SpurContacts[0].X-WestGorgeSlope.Left);
        for(int i=1;i<SpurContacts.Length;i++)
        {
            var a=SpurContacts[i-1];var b=SpurContacts[i];
            if(x<=b.X)return y+.5f>=a.Start+(b.Start-a.Start)*(x-a.X+.5f)/(float)(b.X-a.X);
        }
        return false;
    }

    void FitGorgeSpur(MapWindow area)
    {
        if(!tiles.Any(tile=>tile.GorgeSpur))return;
        for(int y=Math.Max(0,446-area.Y);y<Math.Min(h,656-area.Y);y++)
        for(int x=Math.Max(0,SpurContacts[0].X-area.X);x<Math.Min(w,SpurContacts[^1].X+1-area.X);x++)
        {
            int i=y*w+x;
            if(!Tile(x,y).GorgeSpur || !HilltopDry(Tile(x,y)) || CoastAt(x,y)!=null ||
                Bank(i) || IsRamp(i))continue;
            int col=x+area.X,row=y+area.Y;
            bool level=Tile(x,y).LakeGorge;
            bool high=level && OnSpur(col,row);
            float Z(int u,int v)=>level && row<553?(high?WalkLevels.Rise:0):GorgeSpurHeight(col+u,row+v);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            bool wall=cell.Top-cell.Bottom>.25f;
            SetHilltopCell(x,y,cell,wall);
            if(wall)westGorgeSurfaces[i]=true;
        }
    }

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

                var cell=tile.LakeGorge && y<Math.Min(west.Lip,east.Lip)
                    ?(OnSpur(x+area.X,y+area.Y)?new BankCell(rise,rise,rise,rise):default)
                    :new BankCell(Z(west,x,y),Z(east,x+1,y),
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
