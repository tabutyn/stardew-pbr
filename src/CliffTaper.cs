namespace StardewPBR;

// The outdoor atlas includes a four-course wall whose crest declines
// from the adjoining full stack to the open ground on its right.
internal static class CliffTaper
{
    internal const int Span=64;

    internal static byte Foot(int tile,int x,int y,Func<int,int,int> at)
    {
        if(tile is <545 or >548 || y<3)return 0;
        int start=x-(tile-545);
        if(start<=0)return 0;
        for(int row=0;row<4;row++)
        for(int col=0;col<=row;col++)
            if(at(start+col,y-3+row)!=470+25*row+col)return 0;
        int adjacent=at(start-1,y);
        if(adjacent is not (542 or 543) ||
            !Terrain.CliffStack(adjacent,at(start-1,y-1),at(start-1,y-2)))return 0;
        return (byte)(tile-544);
    }

    internal static bool IsRock(int tile)=>tile is 470 or 495 or 496 or >=520 and <=522 or >=545 and <=548;

    internal static float Rise(int across,int height=WalkLevels.Rise)=>height*(Span-across)/(float)Span;
}

internal sealed partial class Terrain
{
    readonly record struct Course(Rock Rock,bool Shaped)
    {
        internal int Start=>Rock.Lip;
        internal int End=>Rock.Toe;
        internal float Height(int row)
        {
            if(Rock.High==Rock.Low)return Rock.Low;
            if(Shaped)return Rock.Z(row);
            float weight=Math.Clamp((End-row)/(float)Math.Max(1,End-Start),0,1);
            return Rock.Low+weight*(Rock.High-Rock.Low);
        }
    }

    // Match shared rock boundaries to pixel coverage and connect them
    // to a common plumb face. The very tip of a taper can be too short
    // to have a separate shoulder, face and toe.
    static Course CourseFromArt(SpriteProfiles? art,int x,int bottom,float low,float rise,int? taperLeft=null)
    {
        rise=Math.Clamp(rise,0,MathF.Max(0,240-low));
        int expected=bottom-(int)MathF.Round(rise);
        (int Lip,int Toe) Edge(int u)
        {
            if(art==null)return (expected,bottom);
            if(taperLeft is int start && u>=start && u<start+CliffTaper.Span)
            {
                int first=bottom-60+((u-start)/16)*16;
                int end=bottom+4;
                while(end>first && art.Sample(u,end-1)==0)end--;
                if(end<=first)return (expected,bottom);
                int lip=art.Lip(u,first,Math.Min(first+13,end),first);
                // An isolated stone below the main toe belongs to the
                // artwork on the path, not the last upright rock course.
                while(end>lip+2 && (art.Sample(u,end-2)==0 || art.Sample(u,end-3)==0))end--;
                if(end>lip+1)return (lip,end);
                return (expected,bottom);
            }
            return art.Trace(u,expected,bottom,out int top,out int toe)?(top,toe):(expected,bottom);
        }
        var (a,b)=Edge(x-1);
        var (c,d)=Edge(x);
        int topRow=(a+c+1)/2,bottomRow=(b+d+1)/2;
        var rock=new Rock(topRow,Math.Max(topRow+1,bottomRow),low+rise,low,bottom+low);
        return new(rock,rock.Shoulder<rock.Base);
    }

    Dictionary<int,BankCell> gradedCourses=new();
    internal bool GradedCourse(int i)=>face[i]==16;

    // Endpoints on adjacent columns use the same height. Carry the
    // fractional support into higher courses instead of introducing
    // a vertical seam where a full cliff meets this inclined terrace.
    void PutCourse(int x,Course left,Course right,Func<int,int,int> datum)
    {
        int first=Math.Max(0,Math.Min(left.Start,right.Start));
        bool Writable(TileInfo tile)=>tile is {Water:false,Deck:false,SurfaceZ:null,Material:null or Kind.Ridge};
        for(int y=Math.Min(h,Math.Max(left.End,right.End))-1;y>=first;y--)
        {
            if(!Writable(Tile(x,y)))continue;
            var cell=new BankCell(left.Height(y),right.Height(y),right.Height(y+1),left.Height(y+1));
            int i=y*w+x;
            gradedCourses[i]=cell;
            face[i]=16;
            elevation[i]=(short)MathF.Floor(cell.Center);
        }
        float highLeft=left.Rock.High,highRight=right.Rock.High;
        var grade=new BankCell(highLeft,highRight,highRight,highLeft);
        for(int y=first-1;y>=0;y--)
        {
            if(!Writable(Tile(x,y)))break;
            int i=y*w+x;
            // Explicit landings and reconstructed stairs have priority.
            int landing=datum(x,y);
            if(IsRamp(i) || landing>=0 && MathF.Abs(landing-grade.Center)>.51f)break;
            crossGrades[i]=grade;
            face[i]=15;
            elevation[i]=(short)MathF.Floor(grade.Center);
        }
    }

    static (float Left,float Right) FlatEdge(BankCell cell)=>(cell.A,cell.B);
}
