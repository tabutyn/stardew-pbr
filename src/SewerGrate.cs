namespace StardewPBR;

// The round iron outlet uses the same nine painted cells in the Forest
// and the festival maps. On the wall they read as a grate above a channel.
internal sealed class SewerGrate
{
    internal const int Size=48;
    internal readonly int Left,Top;
    static readonly int[] Frames={1341,1344,1343,1366,1369,1368,1391,1394,1393};
    readonly float?[] depths=new float?[Size*Size];

    internal static bool Matches(Func<int,int,int> tile)
    {
        for(int y=0;y<3;y++)
        for(int x=0;x<3;x++)
            if(tile(x,y)!=Frames[y*3+x])return false;
        return true;
    }

    internal SewerGrate(int left,int top,Func<int,int,int,uint> ink)
    {
        Left=left;
        Top=top;
        uint Sample(int x,int y)=>ink(Frames[y/16*3+x/16],x%16,y%16);
        // The seasonal atlases recolor the iron along with the stone.
        // Pick the metal and the three dark recess colors from this stamp.
        var iron=new HashSet<uint>{Sample(28,2),Sample(22,1),Sample(18,6),Sample(20,1),Sample(18,8)};
        var gap=new HashSet<uint>{Sample(24,0),Sample(18,0),Sample(16,1)};
        if(iron.Count<4 || gap.Count<2 || iron.Overlaps(gap) ||
            iron.Any(c=>c>>24<200) || gap.Any(c=>c>>24<200))return;
        for(int y=0;y<Size;y++)
        {
            int a=0,b=Size-1;
            while(a<Size && !iron.Contains(Sample(a,y)))a++;
            while(b>=0 && !iron.Contains(Sample(b,y)))b--;
            if(a>=b)continue;
            // Outside the bezel, dark pixels are also used in the rock.
            // Only the interior of the iron silhouette owns the recession.
            for(int x=a;x<=b;x++)
            {
                uint c=Sample(x,y);
                if(iron.Contains(c))depths[y*Size+x]=0;
                else if(gap.Contains(c))depths[y*Size+x]=-4;
            }
        }
    }

    internal float? Offset(int u,int v)=>(uint)u<Size && (uint)v<Size?depths[v*Size+u]:null;
}

// The regular Forest and the two Ice Festival layouts have the same
// upper outlet, flanking rock, and sill. Project from the complete
// stamp so the scene can start in the middle of either cheek.
internal sealed class SewerCliff
{
    internal const int Left=1472,Right=1568,Top=1504,Bottom=1600;
    internal const int First=1473,Last=1564,GrateLeft=93*16,GrateTop=97*16;
    internal const int CleanMapColumns=24,CleanMapRows=12,CleanMapX=83,CleanMapY=97;
    internal readonly SewerGrate Grate;
    internal const int ApronBottom=1744,ApronInkLeft=1472,ApronInkRight=1632,ApronInkTop=1584,ApronInkBottom=1712;
    internal readonly ElevationEdits? RestoredSurvey;
    internal readonly bool Compact;
    readonly CliffReliefField relief;

    internal SewerCliff(SewerGrate grate,CliffReliefField relief,ElevationEdits? restoredSurvey=null,bool compact=false)
    {
        Grate=grate;
        this.relief=relief;
        RestoredSurvey=restoredSurvey;
        Compact=compact;
    }

    internal MapWindow ForestArea(MapWindow area)=>!Compact?area:
        area with {X=area.X+CleanMapX*16,Y=area.Y+CleanMapY*16};

    internal static bool Native(Func<int,int,int> wall)=>
        SewerGrate.Matches((x,y)=>wall(x+93,y+97)) &&
        (wall(92,95),wall(93,95),wall(94,95),wall(95,95),wall(96,95),
         wall(92,98),wall(96,98),wall(96,99),wall(94,100))==
        (296,467,468,446,470,518,493,523,1345);

    internal static bool Restored(Func<int,int,int> wall,Func<int,int,int> ground)=>
        SewerGrate.Matches((x,y)=>wall(x+93,y+97)) &&
        (wall(92,98),wall(96,98),wall(96,99),wall(94,100),wall(94,101),
         ground(93,100),ground(94,100),ground(95,100),ground(94,101))==
        (518,493,523,-1,-1,704,705,706,150);

    internal static int Crest(int col)=>Interpolate(ForestLines.SewerCrest,col);
    internal static int Toe(int col)=>Interpolate(ForestLines.SewerToe,col);
    internal static int PlateToe=>Toe(GrateLeft+24);

    internal bool StairThroughStone(int col,int row)=>
        col>=97*16 && row is >=ForestLines.SewerStairTop and <ForestLines.SewerStairBottom &&
            !relief.Painted(col-Left,row-Top);

    static int Interpolate((int X,int Y)[] points,int col)
    {
        if(col<=points[0].X)return points[0].Y;
        for(int i=1;i<points.Length;i++)
        {
            var a=points[i-1];
            var b=points[i];
            if(col<=b.X)return (int)MathF.Round(a.Y+(b.Y-a.Y)*(col-a.X)/(float)(b.X-a.X));
        }
        return points[^1].Y;
    }

    internal float StoneOffset(int col,int row)
    {
        int u=col-Left,v=row-Top;
        if(!relief.Stone(u,v) && !relief.Stone(u-1,v) &&
            !relief.Stone(u,v-1) && !relief.Stone(u-1,v-1))return 0;
        float frame=Math.Clamp(Math.Min(col-First,Last-col)/5f,0,1);
        float course=Math.Clamp(Math.Min(row-Crest(col),Toe(col)-row)/7f,0,1);
        return relief.Depth(u,v)*frame*course;
    }

    internal (float Front,float Blend) GrateVertex(int col,int row)
    {
        float relief=0,coverage=0;
        for(int v=-1;v<=0;v++)
        for(int u=-1;u<=0;u++)
            if(Grate.Offset(col+u-GrateLeft,row+v-GrateTop) is float z)
            {
                relief+=z;
                coverage++;
            }
        return coverage==0?default:(PlateToe+2+relief/coverage,coverage*.25f);
    }
}

internal sealed partial class Terrain
{
    internal bool HasSewerGrates {get;private set;}

    void FitSewerGrates(Frame frame,SpriteProfiles art)
    {
        SewerGrate? fitted=null;
        SewerGrate? surveyed=null;
        int surveyY=frame.Area.Y;
        if(frame.Reconstruction.Calibrated && art.SewerCliff is { } cliff)
        {
            bool useExisting=frame.World.ForestBluffs && HasElevationEdits;
            var area=cliff.ForestArea(frame.Area);
            surveyY=area.Y;
            FitSewerStone(frame with {Area=area},cliff,useExisting);
            if(!useExisting)fitted=cliff.Grate;
            else if(cliff.Compact && editedArea==area ||
                frame.ElevationEdits?.Authored().HasEdits==false)surveyed=cliff.Grate;
        }
        foreach(var grate in art.SewerGrates)
        {
            // The native stamp already puts the grate at the measured
            // toe when the Forest height survey is absent in the event.
            if(grate==fitted)continue;
            int first=Math.Max(0,grate.Left-1),last=Math.Min(w,grate.Left+SewerGrate.Size+1);
            int top=Math.Max(0,grate.Top-1),bottom=Math.Min(h,grate.Top+SewerGrate.Size+1);
            if(first>=last || top>=bottom)continue;
            float landing=-frame.Reconstruction.CliffRise;
            // The surveyed outlet ends one terrace below the main trail.
            // Seat the iron in the existing sill when that survey is in
            // use. A small crop may only contain the right-hand bars.
            var seat=grate==surveyed
                ?(landing,SewerCliff.PlateToe+landing-5-surveyY)
                :MeasureGrateSeat(grate,first,last,top,bottom);
            if(seat is not { } mount)continue;
            var (low,plane)=mount;
            int stride=last-first+1;
            var fit=new (float Height,float Blend)[stride*(bottom-top+1)];
            for(int y=top;y<=bottom;y++)
            for(int x=first;x<=last;x++)
            {
                float relief=0,outer=0,baseHeight=0;
                int count=0;
                for(int v=-1;v<=0;v++)
                for(int u=-1;u<=0;u++)
                {
                    if(grate.Offset(x+u-grate.Left,y+v-grate.Top) is float z)
                    {
                        relief+=z;
                        outer++;
                    }
                    int col=x+u,row=y+v;
                    if((uint)col>=w || (uint)row>=h)continue;
                    var t=Original(row*w+col);
                    baseHeight+=v<0?(u<0?t.C:t.D):(u<0?t.B:t.A);
                    count++;
                }
                if(outer==0)continue;
                float blend=outer*.25f;
                // A shared bevel vertex both rounds the perimeter into
                // rock and curves the inner edges of the narrow bars.
                float front=Math.Max(low,plane+relief/outer-y);
                float original=count==0?front:baseHeight/count;
                float height=original+(front-original)*blend;
                fit[(y-top)*stride+x-first]=(height,blend);
            }
            for(int y=top;y<bottom;y++)
            for(int x=first;x<last;x++)
            {
                if(ProtectedSurface(x,y) || PassageAt(y*w+x) ||
                    Tile(x,y) is not {Material:null,NativeGrade:null,CliffOpening:false})continue;
                int i=y*w+x;
                int j=(y-top)*stride+x-first;
                var a=fit[j];var b=fit[j+1];var c=fit[j+stride+1];var d=fit[j+stride];
                if(a.Blend+b.Blend+c.Blend+d.Blend==0)continue;
                var previous=Original(i);
                SetRockCourseCell(i,new(Pick(a,previous.A),Pick(b,previous.B),
                    Pick(c,previous.C),Pick(d,previous.D)));
                HasSewerGrates=true;
            }

            static float Pick((float Height,float Blend) sample,float previous)=>
                sample.Blend>0?sample.Height:previous;
        }

    }

    (float Low,float Front)? MeasureGrateSeat(SewerGrate grate,int first,int last,int top,int bottom)
    {
        int center=Math.Clamp(grate.Left+24,first,last-1);
        // The last row of painted iron can extend below the rock. Find
        // the cliff plane from the solid wall behind the upper bars.
        var contacts=new List<float>();
        for(int y=top;y<bottom;y++)
        {
            int i=y*w+center,v=y-grate.Top;
            if(v is >=6 and <=32 && IsFace(i) && !ProtectedSurface(center,y))
                contacts.Add(y+.5f+Height(i));
        }
        if(contacts.Count==0)return null;
        contacts.Sort();
        float stone=MathF.Round(contacts[contacts.Count/2]);
        int outlet=grate.Top+SewerGrate.Size;
        float low=outlet<h?Level(center,outlet):stone-outlet;
        return (low,Math.Clamp(outlet+low-3,stone+1,stone+5));
    }

    void FitSewerStone(Frame frame,SewerCliff cliff,bool useExisting)
    {
        var area=frame.Area;
        int first=Math.Max(area.X,SewerCliff.First),last=Math.Min(area.X+w,SewerCliff.Last);
        int top=Math.Max(area.Y,SewerCliff.Top),bottom=Math.Min(area.Y+h,SewerCliff.Bottom);
        float high=frame.Reconstruction.CliffRise;
        const int stairSpan=ForestLines.SewerStairBottom-ForestLines.SewerStairTop;
        float board=high*.8f,feather=GroundRamp.ApproachEase(stairSpan,board,frame.Reconstruction);
        float Stair(int row)=>GroundRamp.Grade(row-ForestLines.SewerStairTop,stairSpan,board,feather);
        float Height(int col,int row)
        {
            int lip=SewerCliff.Crest(col),toe=SewerCliff.Toe(col);
            var rock=new Rock(lip,toe,high,0,Math.Min(toe-3,lip+high));
            float stone=Math.Clamp(rock.Z(row)+cliff.StoneOffset(col,row),0,high);
            var (front,blend)=cliff.GrateVertex(col,row);
            return stone+(Math.Clamp(front-row,0,high)-stone)*blend;
        }

        for(int row=top;row<bottom;row++)
        for(int col=first;col<last;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            bool preserve=useExisting || Edited(i);
            if(ProtectedSurface(x,y,preserve) || PassageAt(i) ||
                Tile(x,y) is not {Material:null,NativeGrade:null,CliffOpening:false})continue;
            if(cliff.StairThroughStone(col,row))
            {
                if(!preserve)
                {
                    ClearHilltopJoin(i);
                    returnDetail.Remove(i);
                    SetIncline(i,Stair(row),Stair(row+1));
                    paintedReturns.Add(i);
                }
                continue;
            }
            BankCell cell;
            if(preserve)
            {
                // A surveyed terrace has its own world heights. Taper the
                // rock relief into that existing surface and leave its
                // landing, stairs, and ironwork to their original owners.
                if(!IsFace(i))continue;
                var old=Original(i);
                cell=new(old.A+cliff.StoneOffset(col,row),old.B+cliff.StoneOffset(col+1,row),
                    old.C+cliff.StoneOffset(col+1,row+1),old.D+cliff.StoneOffset(col,row+1));
                if(cell==old)continue;
            }
            else
            {
                cell=new(Height(col,row),Height(col+1,row),Height(col+1,row+1),Height(col,row+1));
            }
            // The reconstructed cheek owns this whole pixel. Retire
            // the narrower facets from the provisional stair fit.
            returnDetail.Remove(i);
            SetHilltopCell(x,y,cell,true);
            if(!preserve)paintedReturns.Add(i);
            HasSewerGrates=true;
        }
    }

    BankCell Original(int i)
    {
        if(HasCorners(i))return Corners(i);
        var (a,b)=Traced(i)?Edges(i):IsFace(i)?(Height(i)+.5f,Height(i)-.5f):(Height(i),Height(i));
        return new(a,a,b,b);
    }
}
