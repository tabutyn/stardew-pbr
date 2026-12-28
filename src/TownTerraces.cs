namespace StardewPBR;

internal static class TownTerraces
{
    internal const int Terrace=54;
    internal const int EastStairLeft=1696,EastStairRight=1728,EastStairTop=569,EastStairBottom=640;
    internal static readonly GroundRamp[] StoneFlights={
        new(320,352,684,756,Terrace,0,0,0),new(768,800,700,772,Terrace,0,0,0)
    };

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var pen=new TerrainLineBuilder(survey);
        Wall(Southwest,0,320);
        Wall(Southwest,352,768);
        Wall(Southwest,800,1067);
        Wall(River,1068,1184);
        Wall(River,1216,1339);

        var native=survey.NativeGuides.ToHashSet();
        var fronts=survey.Fronts.Where(p=>native.Contains(p.Edge)).ToDictionary(p=>p.Edge);
        var keep=Enumerable.Range(0,survey.Edges.Length).Where(i=>{
            var edge=survey.Edges[i];
            int x=edge.X*ElevationEdits.Cell+ElevationEdits.Cell/2;
            if(x>1339 || !fronts.TryGetValue(edge,out var front))return true;
            var (lip,toe)=Course(x);
            return (front.CrestGuide??front.ToeGuide)<lip-12 || (front.ToeGuide??front.CrestGuide)>toe+12;
        }).ToArray();

        var guides=survey.Keep(survey.Pins,keep).AddSurvey(pen.Finish(survey:true));
        return guides with {
            Stairs=guides.Stairs.Concat(new StairGuide[]{
                new(true,1184,489,1216,489),new(false,1184,560,1216,560),
                new(true,EastStairLeft,EastStairTop,EastStairRight,EastStairTop),
                new(false,EastStairLeft,EastStairBottom,EastStairRight,EastStairBottom)
            }).Concat(StoneFlights.SelectMany(ramp=>new StairGuide[]{
                new(true,ramp.Left,ramp.Top,ramp.Right,ramp.Top),
                new(false,ramp.Left,ramp.Bottom,ramp.Right,ramp.Bottom)
            })).Distinct().ToArray()
        };

        void Wall(Front[] curve,int left,int right)
        {
            var anchors=curve.Select(p=>p.X).Where(x=>x>left && x<right).Prepend(left).Append(right);
            var sections=anchors.Select(x=>{
                var (lip,toe)=Course(x);
                return new Front(x,(int)MathF.Round(lip),(int)MathF.Round(toe));
            }).ToArray();
            pen.SurveyWall(sections.Select(p=>(p.X,p.Crest)).ToArray(),sections.Select(p=>(p.X,p.Base)).ToArray());
        }
    }

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> rock)=>
        (floor(74,31),floor(75,31),floor(74,32),floor(75,32))==(339,338,338,339) &&
        (rock(73,31),rock(76,31),rock(73,35),rock(76,35),rock(47,47))==(444,441,544,541,544);

    // This is the right cheek of the current shelf. Its vertical run
    // continues to a lower corner in the same column, often off camera.
    internal static bool JoinedReturn(Func<int,int,int> rock,int x,int y)
    {
        if(rock(x,y)!=369 || rock(x+1,y) is not (370 or 543 or 544))return false;
        int row=y+1;
        if(rock(x,row)==369)row++;
        if(rock(x,row) is not (394 or 419))return false;
        while(row<y+16 && rock(x,row) is 394 or 419)row++;
        return rock(x,row)==444 && rock(x,row+1)==469 && rock(x,row+2)==494 &&
            rock(x,row+3)==519 && rock(x,row+4)==544;
    }

    internal static bool WestSite(Func<int,int,int> rock)=>
        (rock(4,14),rock(4,15),rock(4,26),rock(4,27),rock(6,28),rock(10,34),rock(10,38))==
        (369,394,419,412,394,419,419);

    // The same upper turf continues around the 369 corner and along
    // the paired 394/419 strips. The last strip ends on the plaza.
    internal static float WestHeight(float col,float row)
    {
        float edge=Interpolate(West,row);
        float shelf=Math.Clamp((624-row)/(624-432),0,1);
        float bevel=Math.Clamp((edge+1-col)/6,0,1);
        return Terrace*(1+shelf*shelf*(3-2*shelf)*bevel);
    }

    internal static bool NativeStoneFlights(Func<int,int,int> floor,Func<int,int,int> rock)=>
        (floor(20,43),floor(21,44),floor(48,44),floor(49,45))==(932,963,932,964) &&
        (rock(19,48),rock(22,47),rock(47,47),rock(50,48))==(544,541,544,441);

    static readonly (int X,int Row)[] North={
        (0,225),(78,225),(144,204),(174,149),(268,148),(328,135),(404,146),
        (480,162),(572,158),(704,148),(760,153),(896,145),(944,142),(1008,91),(1056,77),(1070,0)
    };

    readonly record struct Front(int X,int Crest,int Base);
    static readonly Front[] Southwest={
        new(0,784,845),new(146,783,844),new(182,776,828),new(224,751,812),
        new(272,733,787),new(318,703,769),new(354,707,767),new(496,706,769),
        new(589,726,781),new(706,710,768),new(758,707,771),new(796,778,846),
        new(876,786,849),new(912,774,835),new(960,791,848),new(1067,788,849)
    };
    static readonly Front[] River={
        new(1068,565,623),new(1104,566,620),new(1132,549,603),new(1160,526,579),
        new(1184,502,561),new(1216,519,572),new(1256,502,557),new(1296,483,536),
        new(1339,468,522),new(1360,451,509),new(1390,440,494)
    };
    static readonly (int Y,int X)[] East={
        (0,1393),(100,1388),(166,1375),(240,1368),(293,1354),(338,1344),
        (462,1340),(518,1340),(545,1184),(566,1068),(850,1068)
    };
    static readonly (int Y,int X)[] West={
        (0,78),(430,78),(438,79),(439,108),(445,110),(479,110),(486,139),
        (502,141),(534,173),(544,174),(622,174),(646,142),(688,80),(735,0)
    };

    internal static (float Crest,float Base) Course(float x)
    {
        var bounds=x<1068?Southwest:River;
        for(int i=1;i<bounds.Length;i++)
        {
            var a=bounds[i-1];
            var b=bounds[i];
            if(x>b.X && i+1<bounds.Length)continue;
            float t=Math.Clamp((x-a.X)/(b.X-a.X),0,1);
            return (a.Crest+(b.Crest-a.Crest)*t,a.Base+(b.Base-a.Base)*t);
        }
        return (bounds[0].Crest,bounds[0].Base);
    }

    internal static bool Interior(float x,float y)=>x>=Interpolate(West,y) && x<Interpolate(East,y) &&
        y>=Interpolate(North,x);

    static float Interpolate((int Along,int Cut)[] knots,float t)
    {
        for(int i=1;i<knots.Length;i++)
        {
            var a=knots[i-1];
            var b=knots[i];
            if(t>b.Along && i+1<knots.Length)continue;
            float f=Math.Clamp((t-a.Along)/(b.Along-a.Along),0,1);
            return a.Cut+(b.Cut-a.Cut)*f;
        }
        return knots[0].Cut;
    }
}

internal sealed partial class Terrain
{
    void FitTownTerraces(Frame frame)
    {
        if(!tiles.Any(tile=>tile.TownTerrace))return;
        var area=frame.Area;
        for(int y=Math.Max(0,-area.Y);y<Math.Min(h,850-area.Y);y++)
        for(int x=Math.Max(0,-area.X);x<Math.Min(w,1394-area.X);x++)
        {
            int col=x+area.X,row=y+area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(!tile.TownTerrace || !HilltopDry(tile) || Bank(i) || IsRamp(i) ||
                CoastAt(x,y)!=null)continue;
            if(frame.Profiles?.TownWestReturn==true && col<176 && row<736)
            {
                float Side(int u,int v)=>TownTerraces.WestHeight(col+u,row+v);
                var side=new BankCell(Side(0,0),Side(1,0),Side(1,1),Side(0,1));
                returnDetail.Remove(i);
                SetTownCell(x,y,side,Math.Abs(side.A-side.B)>1 || Math.Abs(side.D-side.C)>1);
                continue;
            }
            if(!TownTerraces.Interior(col+.5f,row+.5f))continue;
            var (lip,toe)=TownTerraces.Course(col+.5f);
            // A diagonal bend can put the first stone below the fitted
            // lip. Turf between the two still belongs to the upper floor.
            bool bare=frame.Profiles?.Sample(x,y)==0;
            if(row+.5f<lip || bare && !IsFace(i) && row+.5f<(lip+toe)*.5f)
            {
                if(!IsFace(i) || bare)
                {
                    rockCaps.Remove(i);
                    SetHilltopFlat(x,y,TownTerraces.Terrace);
                }
                continue;
            }
            if(row+.5f>=toe || frame.Profiles?.Sample(x,y) is not >0)continue;

            float Z(int u,int v)
            {
                var (top,baseRow)=TownTerraces.Course(col+(u==0?.001f:.999f));
                return new CliffPlane((top+TownTerraces.Terrace+baseRow)*.5f,0,TownTerraces.Terrace).Height(row+v);
            }
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            SetTownCell(x,y,cell,cell.Top-cell.Bottom>.15f);
        }
    }

    void FitTownStoneSteps(Frame frame)
    {
        if(!tiles.Any(tile=>tile.TownStoneStairs))return;
        var area=frame.Area;
        foreach(var stairs in TownTerraces.StoneFlights)
        {
            var ramp=stairs with {
                Left=stairs.Left-area.X,Right=stairs.Right-area.X,Top=stairs.Top-area.Y,Bottom=stairs.Bottom-area.Y,
                High=stairs.Shelf*.8f,Ease=GroundRamp.ApproachEase(stairs.Bottom-stairs.Top,stairs.Shelf*.8f,frame.Reconstruction)
            };
            var bowl=new StairBowl(ramp.Shelf,ramp.High,31);
            int left=Math.Max(0,ramp.Left),right=Math.Min(w,ramp.Right);
            int top=Math.Max(0,ramp.Top-43),bottom=Math.Min(h,ramp.Bottom+32);
            if(left>=right || top>=bottom)continue;
            float center=(ramp.Left+ramp.Right)*.5f;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                var tile=Tile(x,y);
                if(!tile.TownStoneStairs || !HilltopDry(tile) || Bank(y*w+x) || CoastAt(x,y)!=null)continue;
                int i=y*w+x;
                if(y<ramp.Top)
                {
                    float Z(int u,int v)=>bowl.Height(x+u-center,y+v-ramp.Top);
                    SetTownCell(x,y,new(Z(0,0),Z(1,0),Z(1,1),Z(0,1)),false);
                }
                else if(y<ramp.Bottom)
                {
                    ClearHilltopJoin(i);
                    traced.Remove(i);
                    SetIncline(i,ramp.Z(y),ramp.Z(y+1));
                }
                else SetHilltopFlat(x,y,ramp.Low);
            }
            if(ramp.Left>=0 && ramp.Right<=w && ramp.Top>=0 && ramp.Bottom<h)Ramps.Add(ramp);
        }
    }
}
