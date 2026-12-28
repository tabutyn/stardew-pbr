namespace StardewPBR;

internal static class SecretGrove
{
    internal const int Rise=54, Middle=2*Rise, Summit=3*Rise;
    internal const int HighLeft=672,HighRight=704,HighTop=462,HighEnd=530;
    internal const int LowLeft=602,LowRight=642,LowTop=746,LowEnd=824;

    internal static bool Native(Func<int,int,int> stone,Func<int,int,int> floor)=>
        (stone(39,32),stone(40,32),stone(41,32),stone(44,32),stone(45,32),
            stone(36,36),stone(47,36),floor(42,29),floor(43,29))==
        (541,543,542,442,544,413,413,338,312);

    internal static bool Covers(int x,int y)=>x is >=33 and <=50 && y is >=25 and <=52;
    internal static bool Sand(int x,int y,int tile)=>x is >=33 and <=50 && y is >=25 and <=31 &&
        tile is 39 or 67 or 72 or 96 or 97 or 99;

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

    internal enum Band { None, Upper, Middle, Lower, UpperSteps, LowerSteps }

    internal static Band At(float x,float y)
    {
        if(x>=HighLeft && x<HighRight && y>=HighTop && y<HighEnd)return Band.UpperSteps;
        if(x>=LowLeft && x<LowRight && y>=LowTop && y<LowEnd)return Band.LowerSteps;
        if(y>=418 && y<=Contact(UpperFace,x).Foot && Between(UpperWidth,x,y))return Band.Upper;
        if(y>=462 && y<=Contact(MiddleFace,x).Foot && Between(MiddleWidth,x,y))return Band.Middle;
        if(y>=624 && y<=Contact(LowerFace,x).Foot && Between(LowerWidth,x,y))return Band.Lower;
        return Band.None;
    }

    internal static float RockHeight(Band band,float x,float row)
    {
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
            return SecretGrove.RockHeight(band,col,row);
        }

        for(int row=Math.Max(0,400-area.Y);row<Math.Min(h,846-area.Y);row++)
        for(int x=Math.Max(0,528-area.X);x<Math.Min(w,816-area.X);x++)
        {
            int i=row*w+x,worldX=x+area.X,worldY=row+area.Y;
            var tile=Tile(x,row);
            if(!tile.GroveTerrace || !HilltopDry(tile) || Bank(i) || CoastAt(x,row)!=null)continue;
            var band=SecretGrove.At(worldX+.5f,worldY+.5f);
            if(band==SecretGrove.Band.None)
            {
                if(tile.GroveSand || SecretGrove.SouthLanding(worldX+.5f,worldY+.5f))
                    SetHilltopFlat(x,row,0);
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
            bool wall=!approach && cell.Top-cell.Bottom>.35f;
            SetHilltopCell(x,row,cell,wall);
        }
    }
}
