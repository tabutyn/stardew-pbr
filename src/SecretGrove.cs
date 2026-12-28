namespace StardewPBR;

internal static class SecretGrove
{
    internal const int Rise=54, Middle=2*Rise, Summit=3*Rise;
    internal const int ArtLeft=33*16,ArtTop=25*16,ArtWidth=40*16,ArtHeight=28*16;
    internal const int HighLeft=672,HighRight=704,HighTop=462,HighEnd=530;
    internal const int LowLeft=602,LowRight=642,LowTop=746,LowEnd=824;
    internal const int EastLeft=1040,EastRight=1072,EastTop=624,EastEnd=704;

    internal static bool Native(Func<int,int,int> stone,Func<int,int,int> floor)=>
        (stone(39,32),stone(40,32),stone(41,32),stone(44,32),stone(45,32),
            stone(36,36),stone(47,36),floor(42,29),floor(43,29))==
        (541,543,542,442,544,413,413,338,312);

    internal static bool EastSite(Func<int,int,int> rock,Func<int,int,int> floor)=>
        (rock(52,40),rock(64,43),rock(70,43),rock(51,49),rock(71,51),
         floor(65,39),floor(66,39),floor(65,43),floor(66,43))==
        (466,544,544,541,544,338,312,338,312);

    internal static bool Covers(int x,int y)=>x is >=33 and <=50 && y is >=25 and <=52;
    internal static bool CoversEast(int x,int y)=>x is >=50 and <=74 && y is >=28 and <=53;

    internal static bool ConnectedFloor(int x,int y)=>At(16*x+8,16*y+8,east:true)==Band.None;
    internal static bool Sand(int x,int y,int tile)=>x is >=33 and <=50 && y is >=25 and <=31 &&
        tile is 39 or 67 or 72 or 96 or 97 or 99;
    internal static bool EastReturn(Func<int,int,int> rock,Func<int,int,int> front)=>
        (front(47,36),rock(47,37),rock(47,38),rock(47,39),rock(47,40),rock(47,43))==
        (469,494,519,544,295,370);

    internal static ElevationEdits Guides(ElevationEdits survey)
    {
        var drawing=new TerrainLineBuilder(survey);
        Wall(UpperFace,UpperFace[0].X,HighLeft);
        Wall(UpperFace,HighRight,UpperFace[^1].X);
        Wall(MiddleFace,MiddleFace[0].X,MiddleFace[^1].X);
        Wall(LowerFace,LowerFace[0].X,LowLeft);
        Wall(LowerFace,LowRight,LowerFace[^1].X);
        Wall(EastUpper,EastUpper[0].X,EastLeft);
        Wall(EastUpper,EastRight,EastUpper[^1].X);
        Wall(EastLower,EastLower[0].X,EastLower[^1].X);

        var native=survey.NativeGuides.ToHashSet();
        var fronts=survey.Fronts.Where(front=>native.Contains(front.Edge)).ToDictionary(front=>front.Edge);
        var keep=Enumerable.Range(0,survey.Edges.Length).Where(i=>{
            var edge=survey.Edges[i];
            if(!fronts.TryGetValue(edge,out var front))return true;
            int x=edge.X*ElevationEdits.Cell+ElevationEdits.Cell/2;
            return !WithinCourse(UpperFace,x,front) && !WithinCourse(MiddleFace,x,front) &&
                !WithinCourse(LowerFace,x,front) && !WithinCourse(EastUpper,x,front) &&
                !WithinCourse(EastLower,x,front);
        }).ToArray();

        var guides=survey.Keep(survey.Pins,keep).AddSurvey(drawing.Finish(survey:true));
        return guides with {
            Stairs=guides.Stairs.Concat(new StairGuide[]{
                new(true,HighLeft,HighTop,HighRight,HighTop),new(false,HighLeft,HighEnd,HighRight,HighEnd),
                new(true,LowLeft,LowTop,LowRight,LowTop),new(false,LowLeft,LowEnd,LowRight,LowEnd),
                new(true,EastLeft,EastTop,EastRight,EastTop),new(false,EastLeft,EastEnd,EastRight,EastEnd)
            }).Distinct().ToArray()
        };

        void Wall(Knot[] course,int start,int end)
        {
            var columns=course.Select(p=>p.X).Where(x=>start<x && x<end).Prepend(start).Append(end);
            var anchors=columns.Select(x=>{
                var (lip,foot)=Contact(course,x);
                return new Knot(x,(int)MathF.Round(lip),(int)MathF.Round(foot));
            }).ToArray();
            drawing.SurveyWall(anchors.Select(p=>(p.X,p.Lip)).ToArray(),anchors.Select(p=>(p.X,p.Foot)).ToArray());
        }

        static bool WithinCourse(Knot[] course,int x,CliffFront front)
        {
            if(x<course[0].X || x>course[^1].X)return false;
            var (lip,foot)=Contact(course,x);
            return (front.CrestGuide??front.ToeGuide) is float top && top>=lip-12 &&
                (front.ToeGuide??front.CrestGuide) is float bottom && bottom<=foot+12;
        }
    }

    // Source-pixel anchors at the lips and feet of the three visible
    // courses. Interpolate only along the same rock shelf.
    readonly record struct Knot(int X,int Lip,int Foot);
    static readonly Knot[] UpperFace={
        new(624,449,506),new(632,460,519),new(646,462,527),new(704,462,530),
        new(722,461,525),new(734,450,510)
    };
    static readonly Knot[] MiddleFace={
        new(576,560,616),new(586,573,630),new(600,578,635),new(736,578,638),
        new(752,574,636),new(766,557,615)
    };
    static readonly Knot[] LowerFace={
        new(560,747,805),new(576,761,821),new(596,747,824),new(640,747,824),
        new(652,765,824),new(675,754,816),new(706,738,801),new(736,722,789),new(750,707,773)
    };

    // The other staircase is built into the two full-length courses
    // along the eastern clearing. Its landing begins inside the grass cap.
    static readonly Knot[] EastUpper={
        new(831,624,687),new(840,636,698),new(855,639,702),new(936,638,700),
        new(1009,638,702),new(1025,634,701),new(1040,624,704),new(1072,624,704),
        new(1082,637,701),new(1119,638,700),new(1131,623,687)
    };
    static readonly Knot[] EastLower={
        new(815,726,785),new(825,734,794),new(896,735,792),new(926,741,794),
        new(951,747,805),new(1040,749,804),new(1080,749,806),new(1097,754,808),
        new(1117,765,821),new(1134,766,820),new(1149,750,808)
    };
    static readonly Knot[] EastUpperWidth={
        new(468,848,1087),new(477,842,1099),new(493,833,1111),
        new(509,833,1129),new(556,832,1130),new(702,831,1131)
    };
    static readonly Knot[] EastLowerWidth={
        new(563,822,1130),new(579,817,1132),new(620,816,1133),
        new(641,815,1146),new(709,815,1148),new(824,815,1149)
    };

    static (float Lip,float Foot) Contact(Knot[] course,float x)
    {
        for(int i=1;i<course.Length;i++)
        {
            var a=course[i-1];var b=course[i];
            if(x>b.X && i+1<course.Length)continue;
            float t=Math.Clamp((x-a.X)/(b.X-a.X),0,1);
            return (a.Lip+(b.Lip-a.Lip)*t,a.Foot+(b.Foot-a.Foot)*t);
        }
        return (course[0].Lip,course[0].Foot);
    }

    static readonly Knot[] UpperWidth={
        new(418,629,722),new(426,628,730),new(438,627,734),new(462,625,734),
        new(500,624,735),new(530,624,735)
    };
    static readonly Knot[] MiddleWidth={
        new(462,621,734),new(474,596,750),new(490,582,763),new(509,578,766),
        new(568,578,765),new(600,577,765),new(640,576,766)
    };
    static readonly Knot[] LowerWidth={
        new(624,564,750),new(649,564,753),new(667,564,748),new(735,564,749),
        new(826,562,750)
    };

    static bool Between(Knot[] bounds,float x,float y)
    {
        var (left,right)=Contact(bounds,y);
        return x>=left && x<right;
    }

    internal enum Band { None, Upper, Middle, Lower, UpperSteps, LowerSteps, MiddleReturn, EastHigh, EastLow, EastSteps }

    internal static Band At(float x,float y,bool east=false)
    {
        if(east)
        {
            if(x>=EastLeft && x<EastRight && y>=EastTop && y<EastEnd)return Band.EastSteps;
            if(y>=EastUpperWidth[0].X && y<=Contact(EastUpper,x).Foot && Between(EastUpperWidth,x,y))
                return Band.EastHigh;
            if(y>=EastLowerWidth[0].X && y<=Contact(EastLower,x).Foot && Between(EastLowerWidth,x,y))
                return Band.EastLow;
        }
        if(x>=HighLeft && x<HighRight && y>=HighTop && y<HighEnd)return Band.UpperSteps;
        if(x>=LowLeft && x<LowRight && y>=LowTop && y<LowEnd)return Band.LowerSteps;
        if(y>=418 && y<=Contact(UpperFace,x).Foot && Between(UpperWidth,x,y))return Band.Upper;
        if(y>=462 && y<=Contact(MiddleFace,x).Foot && Between(MiddleWidth,x,y))return Band.Middle;
        if(y>=624 && y<=Contact(LowerFace,x).Foot && Between(LowerWidth,x,y))return Band.Lower;
        return Band.None;
    }

    static bool OnEastReturn(float x,float y)=>x is >=47*16 and <48*16 && y is >=36*16 and <40*16;

    internal static Band FittedBand(int x,int y,CliffReliefField? relief,bool eastReturn=false,bool east=false)
    {
        var band=At(x+.5f,y+.5f,east);
        if(band!=Band.None || relief?.Painted(x-ArtLeft,y-ArtTop)!=true)return band;
        // A 16px atlas edge can extend beyond the measured contour.
        // Attach visible pixels to the closest continuous stone course
        // so a clipped view cannot assign them to another terrace.
        return NearbyBand(x,y,eastReturn,east);
    }

    internal static Band NearbyBand(int x,int y,bool eastReturn=false,bool east=false)
    {
        for(int step=1;step<=2;step++)
        {
            var fromWest=At(x+.5f-step,y+.5f,east);
            if(Rock(fromWest))return fromWest;
            var fromEast=At(x+.5f+step,y+.5f,east);
            if(Rock(fromEast))return fromEast;
            var fromNorth=At(x+.5f,y+.5f-step,east);
            if(Rock(fromNorth))return fromNorth;
            var fromSouth=At(x+.5f,y+.5f+step,east);
            if(Rock(fromSouth))return fromSouth;
        }
        return eastReturn && OnEastReturn(x+.5f,y+.5f)?Band.MiddleReturn:Band.None;
    }

    static bool Rock(Band band)=>band is Band.Upper or Band.Middle or Band.Lower or Band.EastHigh or Band.EastLow;
    static int Floor(Band band)=>band switch
    {
        Band.Upper=>Middle,
        Band.Middle or Band.MiddleReturn or Band.EastHigh=>Rise,
        _=>0
    };

    internal static int Fringe(Band band,int x,int y)
    {
        int low=Floor(band);
        return RockHeight(band,x+.5f,y+.5f)>=low+Rise?low+Rise:low;
    }

    internal static float RockHeight(Band band,float x,float row)
    {
        // The 544 above the 295/370 return sits on the middle lawn.
        // Its base stays there when the next cliff leaves the crop.
        if(band==Band.MiddleReturn)return Math.Clamp(40*16-4+Rise-row,Rise,Middle);
        var (course,floor)=band switch {
            Band.Upper=>(UpperFace,Middle),
            Band.Middle=>(MiddleFace,Rise),
            Band.EastHigh=>(EastUpper,Rise),
            Band.EastLow=>(EastLower,0),
            _=>(LowerFace,0)
        };
        var (lip,foot)=Contact(course,x);
        float top=floor+Rise;
        var plane=new CliffPlane((lip+top+foot+floor)*.5f,floor,top);
        return plane.Height(row);
    }

    internal static float SculptedHeight(Band band,int x,int row,CliffReliefField? relief)
    {
        float z=RockHeight(band,x,row);
        if(relief==null)return z;
        int low=Floor(band);
        float edge=Math.Clamp(Math.Min(z-low,low+Rise-z)/6f,0,1);
        bool Fits(float u,float v)=>band==Band.MiddleReturn?OnEastReturn(u,v):
            At(u,v,band is Band.EastHigh or Band.EastLow)==band;
        if(edge==0 || !Fits(x-.5f,row-.5f) || !Fits(x+.5f,row-.5f) ||
            !Fits(x-.5f,row+.5f) || !Fits(x+.5f,row+.5f))return z;
        return Math.Clamp(z+relief.Depth(x-ArtLeft,row-ArtTop)*edge,low,low+Rise);
    }

    internal static bool SouthLanding(float x,float y)=>
        x>=LowerWidth[0].Lip && x<LowerFace[^1].X && y<846 &&
        y>Contact(LowerFace,x).Foot && !(x>=LowLeft && x<LowRight && y<LowEnd);

    internal static float Board(float upper)=>upper-Rise*.2f;
}

internal sealed partial class Terrain
{
    void FitSecretGrove(Frame frame)
    {
        if(!tiles.Any(t=>t.GroveTerrace))return;
        var area=frame.Area;
        var relief=frame.Profiles?.GroveCliffRelief;
        bool eastReturn=frame.Profiles?.GroveEastReturn==true;
        const int first=SecretGrove.HighTop-38;
        var upper=new StairBowl(SecretGrove.Summit,SecretGrove.Board(SecretGrove.Summit),26);
        var lower=new StairBowl(SecretGrove.Rise,SecretGrove.Board(SecretGrove.Rise),33);
        var eastBowl=new StairBowl(SecretGrove.Middle,SecretGrove.Board(SecretGrove.Middle),29);

        float Height(SecretGrove.Band band,int col,int row,bool approach=false)
        {
            if(band is SecretGrove.Band.UpperSteps or SecretGrove.Band.LowerSteps or SecretGrove.Band.EastSteps)
            {
                var (start,end,floor,bowl)=band switch
                {
                    SecretGrove.Band.UpperSteps=>(SecretGrove.HighTop,SecretGrove.HighEnd,SecretGrove.Middle,upper),
                    SecretGrove.Band.EastSteps=>(SecretGrove.EastTop,SecretGrove.EastEnd,SecretGrove.Rise,eastBowl),
                    _=>(SecretGrove.LowTop,SecretGrove.LowEnd,0,lower)
                };
                float board=bowl.Board-floor;
                return floor+GroundRamp.Grade(row-start,end-start,board,
                    GroundRamp.ApproachEase(end-start,board,frame.Reconstruction));
            }
            if(approach && band==SecretGrove.Band.Upper)
                return upper.Height(col-(SecretGrove.HighLeft+SecretGrove.HighRight)*.5f,row-SecretGrove.HighTop);
            if(approach && band==SecretGrove.Band.Lower)
                return lower.Height(col-(SecretGrove.LowLeft+SecretGrove.LowRight)*.5f,row-SecretGrove.LowTop);
            if(approach && band==SecretGrove.Band.EastHigh)
                return eastBowl.Height(col-(SecretGrove.EastLeft+SecretGrove.EastRight)*.5f,row-SecretGrove.EastTop);
            return SecretGrove.SculptedHeight(band,col,row,relief);
        }

        for(int row=Math.Max(0,SecretGrove.ArtTop-area.Y);row<Math.Min(h,864-area.Y);row++)
        for(int x=Math.Max(0,SecretGrove.ArtLeft-area.X);x<Math.Min(w,75*16-area.X);x++)
        {
            int i=row*w+x,worldX=x+area.X,worldY=row+area.Y;
            var tile=Tile(x,row);
            if(!tile.GroveTerrace || !HilltopDry(tile) || Bank(i) || CoastAt(x,row)!=null)continue;
            var band=SecretGrove.FittedBand(worldX,worldY,relief,eastReturn,tile.GroveEastShelf);
            if(band==SecretGrove.Band.None)
            {
                if(tile.GroveSand || tile.GroveEastShelf || SecretGrove.SouthLanding(worldX+.5f,worldY+.5f))
                    SetHilltopFlat(x,row,0);
                else if(relief!=null && SecretGrove.NearbyBand(worldX,worldY,eastReturn,tile.GroveEastShelf)
                    is not SecretGrove.Band.None and var neighbor)
                {
                    // A transparent pixel beside the rock belongs to
                    // the landing exposed behind its painted outline.
                    SetHilltopFlat(x,row,SecretGrove.Fringe(neighbor,worldX,worldY));
                }
                continue;
            }
            if(band is SecretGrove.Band.UpperSteps or SecretGrove.Band.LowerSteps or SecretGrove.Band.EastSteps)
            {
                ClearHilltopJoin(i);
                SetIncline(i,Height(band,worldX,worldY),Height(band,worldX,worldY+1));
                continue;
            }
            bool approach=band==SecretGrove.Band.Upper && worldY>=first && worldY<SecretGrove.HighTop &&
                worldX is >=SecretGrove.HighLeft and <SecretGrove.HighRight ||
                band==SecretGrove.Band.Lower && worldY>=SecretGrove.LowTop-43 && worldY<SecretGrove.LowTop &&
                worldX is >=SecretGrove.LowLeft and <SecretGrove.LowRight ||
                band==SecretGrove.Band.EastHigh && worldY>=SecretGrove.EastTop-43 && worldY<SecretGrove.EastTop &&
                worldX is >=SecretGrove.EastLeft and <SecretGrove.EastRight;
            float Z(int dx,int dy)=>Height(band,worldX+dx,worldY+dy,approach);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            float Plane(int dy)=>(SecretGrove.RockHeight(band,worldX,worldY+dy)+
                SecretGrove.RockHeight(band,worldX+1,worldY+dy))*.5f;
            bool wall=!approach && Plane(0)-Plane(1)>.35f;
            SetHilltopCell(x,row,cell,wall);
        }
    }
}
