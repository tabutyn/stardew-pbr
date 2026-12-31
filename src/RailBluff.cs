namespace StardewPBR;

internal static class RailBluff
{
    internal const int Left=27*16,Right=53*16;
    internal const int Lip=468,Toe=574;
    internal const int StairLeft=381,StairRight=419,StairTop=473,StairBottom=560;
    internal const int StairRise=48;
    internal const byte Face=1,Ledge=2,Stair=3,Upper=4;

    // Final stone tile of the tall course behind the upper trail, in
    // native map columns 4–52. These are not the toes of the yard bluff.
    static readonly (int Row,int Tile)[] UpperCourse=
    {
        (16,543),(16,544),(15,396),(15,544),(13,544),(12,396),(12,523),(12,542),
        (12,543),(12,542),(12,543),(12,542),(12,543),(12,542),(12,543),(12,542),
        (12,543),(12,399),(13,541),(13,523),(13,523),(13,539),(14,922),
        (16,541),(16,399),(17,922),(18,922),(20,541),(20,399),(22,541),(22,399),
        (23,922),(24,541),(24,523),(24,542),(24,543),(24,542),(24,543),(24,542),
        (24,543),(24,542),(24,543),(24,542),(24,543),(24,442),(23,396),
        (23,544),(21,371),(20,544)
    };
    const int UpperStart=4;

    internal static bool NativeUpper(Func<int,int,int> walls)
    {
        for(int i=0;i<UpperCourse.Length;i++)
        {
            var (row,tile)=UpperCourse[i];
            if(walls(UpperStart+i,row)!=tile)return false;
        }
        return true;
    }

    internal static int UpperRow(int column)=>UpperCourse[Math.Clamp(column-UpperStart,0,UpperCourse.Length-1)].Row;

    static readonly (int X,int Toe)[] NorthBend={
        (408,223),(416,226),(424,231),(430,249),(437,260),(444,266),(455,271)
    };

    internal static bool HasNorthBend(int x)=>x>=NorthBend[0].X && x<=NorthBend[^1].X;

    internal static int UpperToe(int worldX)
    {
        // This turn can put the top rock tiles outside a close capture.
        // Its connected toe curve is measured in the full native map.
        if(HasNorthBend(worldX))
            for(int i=1;i<NorthBend.Length;i++)
            {
                var a=NorthBend[i-1];
                var b=NorthBend[i];
                if(worldX>b.X)continue;
                return a.Toe+(b.Toe-a.Toe)*(worldX-a.X)/(b.X-a.X);
            }

        // Interpolate between tile centers to retain the rounded turns
        // of the authored courses on both sides of the trail.
        int column=(int)MathF.Floor((worldX-8)/16f);
        int offset=worldX-8-column*16;
        return (16-offset)*UpperRow(column)+offset*UpperRow(column+1)+15;
    }

    internal static bool Native(Func<int,int,int> walls,Func<int,int,int> ground)
    {
        if((walls(27,35),walls(38,35),walls(52,35),walls(38,30))!=(542,543,543,493) ||
            ground(24,29)!=736 || ground(25,29)!=737)return false;
        for(int y=30;y<=34;y++)
        for(int x=24;x<=25;x++)
            if(ground(x,y) is not (338 or 339))return false;
        return true;
    }

    // Maintain the native wall and path cutout. Artwork mixed into the
    // middle of the cliff course is still part of the same rock bank.
    internal static byte Band(int x,int y,int wall,bool terrace,bool upper=false)
    {
        if(upper && x>=UpperStart && x<UpperStart+UpperCourse.Length && y<=UpperRow(x)+1)
            return Upper;
        if(x is >=23 and <=26 && y is >=29 and <=35 &&
           wall is <=0 or 54 or 40 or 41 or 56 or 57)
            return Stair;
        if(x is >=27 and <=52 && y is >=28 and <=35)
            return Face;
        return terrace?Ledge:(byte)0;
    }

    internal static bool Reach(int x,int y,bool upper)=>x is >=4 and <=53 && y<=28 &&
        (upper?y>UpperRow(x):x>=22 && y>=22);

    internal static bool OnShelf(int tile)=>tile is 102 or 111 or 113 or 114 or 125 or 126 or
        136 or 232 or 257 or 307 or 383 or 384 or 385 or 386 or 411 or 436;

    internal static HashSet<(int X,int Y)> Terrace(Func<int,int,bool> touch,bool upper=false)
    {
        var raised=new HashSet<(int X,int Y)>();
        var queue=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            if(Reach(x,y,upper) && !raised.Contains((x,y)) && touch(x,y))
            {
                raised.Add((x,y));
                queue.Enqueue((x,y));
            }
        }
        Visit(24,28);
        while(queue.TryDequeue(out var p))
        {
            Visit(p.X-1,p.Y);Visit(p.X+1,p.Y);
            Visit(p.X,p.Y-1);Visit(p.X,p.Y+1);
        }
        return raised;
    }

    internal static bool FenceTile(int tile)=>tile is >=358 and <=361 or >=383 and <=386 or 409;

    internal static bool BoulderSheet(string name)=>
        Path.GetFileNameWithoutExtension(name.Replace((char)92,'/'))
            .EndsWith("_outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase);

    internal static bool BoulderTile(int x,int y,int tile)=>x is >=0 and <2 &&
        y is >=0 and <2 && tile==40+x+16*y;
    internal static float Height(int y,int lip,int toe)
    {
        const float rise=WalkLevels.Rise;
        float t=Math.Clamp((y-lip)/(float)(toe-lip),0,1);
        float rounding=Math.Clamp(2*(.94f*(toe-lip)/rise-1),0,1);
        return rise*(1-t+rounding*(t-t*t*(3-2*t)));
    }

    internal static float StairHeight(int y,Reconstruction camera=default)=>
        SeatStair(y,StairTop,StairBottom,0,camera);

    internal static float SeatStair(int y,int top,int bottom,int floor,Reconstruction camera)
    {
        float span=bottom-top;
        return floor+GroundRamp.Grade(y-top,span,StairRise,
            camera.Calibrated?GroundRamp.ApproachEase(span,StairRise,camera):0);
    }
}

internal sealed partial class Terrain
{
    void FitRailBluff(Frame frame)
    {
        var area=frame.Area;
        var edge=new (int Lip,int Toe)[w+1];
        var upper=new (int Lip,int Toe)[w+1];
        var north=tiles.Any(tile=>tile.RailBluffBand is RailApproach.NorthWall or RailApproach.EastReturn)?new (int Lip,int Toe)[w+1]:null;
        var yard=tiles.Any(tile=>tile.RailBluffBand is RailApproach.YardWall or RailBasin.EastPortal)?new (int Lip,int Toe)[w+1]:null;
        var west=tiles.Any(tile=>tile.RailBluffBand is RailApproach.WestWall or RailBasin.WestPortal)?new (int Lip,int Toe)[w+1]:null;
        for(int x=0;x<=w;x++)
        {
            int col=x+area.X;
            edge[x]=NativeCourse(x,(RailBluff.Lip,RailBluff.Toe),col is >=RailBluff.Left and <=RailBluff.Right);
            int toe=RailBluff.UpperToe(col);
            upper[x]=NativeCourse(x,(toe-104,toe),!RailBluff.HasNorthBend(col));
            if(north!=null)north[x]=NativeCourse(x,RailApproach.North(col));
            if(yard!=null)yard[x]=NativeCourse(x,RailApproach.Yard(col));
            if(west!=null)west[x]=NativeCourse(x,RailApproach.West(col));
        }

        (int Lip,int Toe) NativeCourse(int x,(int Lip,int Toe) measured,bool trace=true)
        {
            var (lip,toe)=measured;
            if(trace && frame.Profiles?.RailroadCliffs?.Trace(x+1,lip,toe,out int crest,out int foot)==true)
            {
                lip=Math.Clamp(crest,lip-7,lip+7);
                toe=Math.Clamp(foot,toe-8,toe+1);
            }
            return (lip-area.Y,toe-area.Y);
        }

        var westBowl=new StairLanding(WalkLevels.Rise,RailBluff.StairRise,34);
        var eastBowl=new StairLanding(2*WalkLevels.Rise,WalkLevels.Rise+RailBluff.StairRise,40);

        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            byte band=Tile(x,y).RailBluffBand;
            if(band==0)continue;
            int i=y*w+x,worldRow=y+area.Y,worldColumn=x+area.X;
            if(band is RailBasin.Floor or RailBasin.Track or RailBasin.Rim)
            {
                SetHilltopFlat(x,y,band==RailBasin.Rim?
                    RailBasin.RimHeight(frame.TerrainSprites,worldColumn,worldRow):0);
                continue;
            }
            if(band is RailBasin.WestPortal or RailBasin.EastPortal)
            {
                float PortalZ(int px,int row)
                {
                    var limits=band==RailBasin.WestPortal?west![px]:yard![px];
                    int lip=limits.Lip+area.Y,toe=limits.Toe+area.Y;
                    var bounds=band==RailBasin.WestPortal
                        ?RailBasin.West(px+area.X,lip,toe):RailBasin.Portal(lip,toe);
                    return RailBluff.Height(row+area.Y,bounds.Lip,bounds.Toe);
                }
                SetRockCourseCell(i,new BankCell(PortalZ(x,y),PortalZ(x+1,y),PortalZ(x+1,y+1),PortalZ(x,y+1)));
                continue;
            }
            bool tread=worldColumn is >=RailBluff.StairLeft and <RailBluff.StairRight;
            bool eastTread=worldColumn is >=RailApproach.StairBoardLeft and <RailApproach.StairRight &&
                worldRow<RailApproach.StairBottom && worldRow>=RailApproach.StairTop-50 &&
                band==RailApproach.EastWalk;
            bool westApproach=tread && worldRow is >=RailBluff.StairTop-44 and <RailBluff.StairTop &&
                band is RailBluff.Ledge or RailBluff.Stair or RailApproach.WestWall;
            if(eastTread || westApproach)
            {
                int top=eastTread?RailApproach.StairTop:RailBluff.StairTop;
                if(worldRow>=top)
                {
                    float Z(int row)=>RailBluff.SeatStair(row,top,RailApproach.StairBottom,
                        WalkLevels.Rise,frame.Reconstruction);
                    ClearHilltopJoin(i);
                    traced.Remove(i);
                    SetIncline(i,Z(worldRow),Z(worldRow+1));
                }
                else
                {
                    var landing=eastTread?eastBowl:westBowl;
                    SetHilltopCell(x,y,landing.Strip(worldRow-top),false);
                }
            }
            else if(band==RailApproach.EastWalk ||
                band==RailApproach.MixedStairCheek && worldColumn>=RailApproach.StairLeft)
            {
                float a=RailApproach.WalkHeight(worldColumn,worldRow);
                float b=RailApproach.WalkHeight(worldColumn,worldRow+1);
                SetRockCourseCell(i,new BankCell(a,a,b,b));
                if(a!=b)SetIncline(i,a,b);
            }
            else if(band is RailBluff.Face or RailBluff.Upper or RailApproach.MixedStairCheek or
                RailApproach.NorthWall or RailApproach.YardWall or RailApproach.EastReturn ||
                band==RailApproach.WestWall && !tread ||
                band==RailBluff.Stair && worldColumn>=RailBluff.StairRight)
            {
                var course=band switch {
                    RailBluff.Upper or RailApproach.MixedStairCheek=>upper,
                    RailApproach.NorthWall or RailApproach.EastReturn=>north!,
                    RailApproach.YardWall=>yard!,
                    RailApproach.WestWall=>west!,
                    _=>edge
                };
                float Z(int px,int row)
                {
                    float foundation=band switch {
                        RailBluff.Upper or RailApproach.MixedStairCheek=>WalkLevels.Rise,
                        RailApproach.NorthWall or RailApproach.EastReturn=>RailApproach.WalkHeight(px+area.X,row+area.Y),
                        _=>0
                    };
                    float rise=RailBluff.Height(row,course[px].Lip,course[px].Toe);
                    if(band==RailApproach.EastReturn)
                        rise=Math.Max(rise,RailApproach.ReturnRise(px+area.X,row+area.Y));
                    return foundation+rise;
                }
                SetRockCourseCell(i,new BankCell(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1)));
            }
            else if(tread && band is (RailBluff.Stair or RailApproach.WestWall))
            {
                face[i]=0;
                crossGrades.Remove(i);
                traced.Remove(i);
                crossSlope.Remove(i);
                if(worldRow is >=RailBluff.StairTop and <RailBluff.StairBottom)
                    SetIncline(i,RailBluff.StairHeight(worldRow,frame.Reconstruction),
                        RailBluff.StairHeight(worldRow+1,frame.Reconstruction));
                else
                    elevation[i]=(short)(worldRow<RailBluff.StairTop?WalkLevels.Rise:0);
            }
            else if(band==RailBluff.Ledge)
            {
                SetRockCourseCell(i,new BankCell(WalkLevels.Rise,WalkLevels.Rise,WalkLevels.Rise,WalkLevels.Rise));
            }
        }
    }
}

internal sealed partial class Builder
{
    void MapSummitGateRock()
    {
        Turn(18,9,11,8,9,(0,.63f),(5,.87f),(13,1),(21,.84f),(27,.45f));
        Turn(10,5,8,5,8,(0,.75f),(3,.98f),(10,1),(16,.64f),(18,.29f));
        Turn(23,5,7,5,8,(0,.70f),(6,1),(13,.86f),(16,.41f));
    }
}
