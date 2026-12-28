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

internal sealed partial class Terrain
{
    internal bool HasSewerGrates {get;private set;}

    void FitSewerGrates(SpriteProfiles art)
    {
        foreach(var grate in art.SewerGrates)
        {
            int first=Math.Max(0,grate.Left-1),last=Math.Min(w,grate.Left+SewerGrate.Size+1);
            int top=Math.Max(0,grate.Top-1),bottom=Math.Min(h,grate.Top+SewerGrate.Size+1);
            if(first>=last || top>=bottom)continue;
            int center=Math.Clamp(grate.Left+24,first,last-1);
            // Seat the upright plate inside the existing stone lip. Its
            // lowest painted row can project past the actual cliff foot.
            // Using that row as the mount would push the whole rim out.
            var contacts=new List<float>();
            for(int y=top;y<bottom;y++)
            {
                int i=y*w+center,v=y-grate.Top;
                if(v is >=6 and <=32 && IsFace(i) && !ProtectedSurface(center,y))
                    contacts.Add(y+.5f+Height(i));
            }
            if(contacts.Count==0)continue;
            contacts.Sort();
            float stone=MathF.Round(contacts[contacts.Count/2]);
            int outlet=grate.Top+SewerGrate.Size;
            float low=outlet<h?Level(center,outlet):stone-outlet;
            float plane=Math.Clamp(outlet+low-3,stone+1,stone+5);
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

        BankCell Original(int i)
        {
            if(HasCorners(i))return Corners(i);
            var (a,b)=Traced(i)?Edges(i):IsFace(i)?(Height(i)+.5f,Height(i)-.5f):(Height(i),Height(i));
            return new(a,a,b,b);
        }
    }
}
