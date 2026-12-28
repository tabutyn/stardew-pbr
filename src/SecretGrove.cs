namespace StardewPBR;

internal static class SecretGrove
{
    internal const int Rise=54, Middle=2*Rise, Summit=3*Rise;
    internal const int ArtLeft=33*16,ArtTop=25*16,ArtWidth=18*16,ArtHeight=28*16;
    internal const int HighLeft=672,HighRight=704,HighTop=462,HighEnd=530;
    internal const int LowLeft=602,LowRight=642,LowTop=746,LowEnd=824;

    internal static bool Native(Func<int,int,int> stone,Func<int,int,int> floor)=>
        (stone(39,32),stone(40,32),stone(41,32),stone(44,32),stone(45,32),
            stone(36,36),stone(47,36),floor(42,29),floor(43,29))==
        (541,543,542,442,544,413,413,338,312);

    internal static bool Covers(int x,int y)=>x is >=33 and <=50 && y is >=25 and <=52;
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

        var native=survey.NativeGuides.ToHashSet();
        var fronts=survey.Fronts.Where(front=>native.Contains(front.Edge)).ToDictionary(front=>front.Edge);
        var keep=Enumerable.Range(0,survey.Edges.Length).Where(i=>{
            var edge=survey.Edges[i];
            if(!fronts.TryGetValue(edge,out var front))return true;
            int x=edge.X*ElevationEdits.Cell+ElevationEdits.Cell/2;
            return !WithinCourse(UpperFace,x,front) && !WithinCourse(MiddleFace,x,front) &&
                !WithinCourse(LowerFace,x,front);
        }).ToArray();

        var guides=survey.Keep(survey.Pins,keep).AddSurvey(drawing.Finish(survey:true));
        return guides with {
            Stairs=guides.Stairs.Concat(new StairGuide[]{
                new(true,HighLeft,HighTop,HighRight,HighTop),new(false,HighLeft,HighEnd,HighRight,HighEnd),
                new(true,LowLeft,LowTop,LowRight,LowTop),new(false,LowLeft,LowEnd,LowRight,LowEnd)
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

    internal enum Band { None, Upper, Middle, Lower, UpperSteps, LowerSteps, MiddleReturn }

    internal static Band At(float x,float y)
    {
        if(x>=HighLeft && x<HighRight && y>=HighTop && y<HighEnd)return Band.UpperSteps;
        if(x>=LowLeft && x<LowRight && y>=LowTop && y<LowEnd)return Band.LowerSteps;
        if(y>=418 && y<=Contact(UpperFace,x).Foot && Between(UpperWidth,x,y))return Band.Upper;
        if(y>=462 && y<=Contact(MiddleFace,x).Foot && Between(MiddleWidth,x,y))return Band.Middle;
        if(y>=624 && y<=Contact(LowerFace,x).Foot && Between(LowerWidth,x,y))return Band.Lower;
        return Band.None;
    }

    static bool OnEastReturn(float x,float y)=>x is >=47*16 and <48*16 && y is >=36*16 and <40*16;

    internal static Band FittedBand(int x,int y,CliffReliefField? relief,bool eastReturn=false)
    {
        var band=At(x+.5f,y+.5f);
        if(band!=Band.None || relief?.Painted(x-ArtLeft,y-ArtTop)!=true)return band;
        // A 16px atlas edge can extend beyond the measured contour.
        // Attach visible pixels to the closest continuous stone course
        // so a clipped view cannot assign them to another terrace.
        return NearbyBand(x,y,eastReturn);
    }

    internal static Band NearbyBand(int x,int y,bool eastReturn=false)
    {
        for(int step=1;step<=2;step++)
        {
            var fromWest=At(x+.5f-step,y+.5f);
            if(fromWest is Band.Upper or Band.Middle or Band.Lower)return fromWest;
            var fromEast=At(x+.5f+step,y+.5f);
            if(fromEast is Band.Upper or Band.Middle or Band.Lower)return fromEast;
            var fromNorth=At(x+.5f,y+.5f-step);
            if(fromNorth is Band.Upper or Band.Middle or Band.Lower)return fromNorth;
            var fromSouth=At(x+.5f,y+.5f+step);
            if(fromSouth is Band.Upper or Band.Middle or Band.Lower)return fromSouth;
        }
        return eastReturn && OnEastReturn(x+.5f,y+.5f)?Band.MiddleReturn:Band.None;
    }

    static int Floor(Band band)=>band switch {Band.Upper=>Middle,Band.Middle or Band.MiddleReturn=>Rise,_=>0};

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
        bool Fits(float u,float v)=>band==Band.MiddleReturn?OnEastReturn(u,v):At(u,v)==band;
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

        float Height(SecretGrove.Band band,int col,int row,bool approach=false)
        {
            if(band==SecretGrove.Band.UpperSteps || band==SecretGrove.Band.LowerSteps)
            {
                bool high=band==SecretGrove.Band.UpperSteps;
                int start=high?SecretGrove.HighTop:SecretGrove.LowTop;
                int end=high?SecretGrove.HighEnd:SecretGrove.LowEnd;
                float floor=high?SecretGrove.Middle:0;
                float board=(high?upper:lower).Board-floor;
                return floor+GroundRamp.Grade(row-start,end-start,board,
                    GroundRamp.ApproachEase(end-start,board,frame.Reconstruction));
            }
            if(approach && band==SecretGrove.Band.Upper)
                return upper.Height(col-(SecretGrove.HighLeft+SecretGrove.HighRight)*.5f,row-SecretGrove.HighTop);
            if(approach && band==SecretGrove.Band.Lower)
                return lower.Height(col-(SecretGrove.LowLeft+SecretGrove.LowRight)*.5f,row-SecretGrove.LowTop);
            return SecretGrove.SculptedHeight(band,col,row,relief);
        }

        for(int row=Math.Max(0,400-area.Y);row<Math.Min(h,846-area.Y);row++)
        for(int x=Math.Max(0,528-area.X);x<Math.Min(w,816-area.X);x++)
        {
            int i=row*w+x,worldX=x+area.X,worldY=row+area.Y;
            var tile=Tile(x,row);
            if(!tile.GroveTerrace || !HilltopDry(tile) || Bank(i) || CoastAt(x,row)!=null)continue;
            var band=SecretGrove.FittedBand(worldX,worldY,relief,eastReturn);
            if(band==SecretGrove.Band.None)
            {
                if(tile.GroveSand || SecretGrove.SouthLanding(worldX+.5f,worldY+.5f))
                    SetHilltopFlat(x,row,0);
                else if(relief!=null && SecretGrove.NearbyBand(worldX,worldY,eastReturn) is not SecretGrove.Band.None and var neighbor)
                {
                    // A transparent pixel beside the rock belongs to
                    // the landing exposed behind its painted outline.
                    SetHilltopFlat(x,row,SecretGrove.Fringe(neighbor,worldX,worldY));
                }
                continue;
            }
            if(band is SecretGrove.Band.UpperSteps or SecretGrove.Band.LowerSteps)
            {
                ClearHilltopJoin(i);
                SetIncline(i,Height(band,worldX,worldY),Height(band,worldX,worldY+1));
                continue;
            }
            bool approach=band==SecretGrove.Band.Upper && worldY>=first && worldY<SecretGrove.HighTop &&
                worldX is >=SecretGrove.HighLeft and <SecretGrove.HighRight ||
                band==SecretGrove.Band.Lower && worldY>=SecretGrove.LowTop-43 && worldY<SecretGrove.LowTop &&
                worldX is >=SecretGrove.LowLeft and <SecretGrove.LowRight;
            float Z(int dx,int dy)=>Height(band,worldX+dx,worldY+dy,approach);
            var cell=new BankCell(Z(0,0),Z(1,0),Z(1,1),Z(0,1));
            float Plane(int dy)=>(SecretGrove.RockHeight(band,worldX,worldY+dy)+
                SecretGrove.RockHeight(band,worldX+1,worldY+dy))*.5f;
            bool wall=!approach && Plane(0)-Plane(1)>.35f;
            SetHilltopCell(x,row,cell,wall);
        }
    }
}
