namespace StardewPBR;

// A stone jamb painted over the island's ocean tiles. The adjoining dry
// course determines the foreground surface. Alpha leaves sea between
// the outer sill, rock base and loose stones.
internal sealed class WetCliff
{
    internal const int Width=32,Length=64;
    static readonly int[] rock={466,491,516,541,467,315,340,365};
    static readonly int[] landing={290,315,340,365};
    readonly bool[] stone=new bool[Width*Length];
    readonly CliffProfile[] profiles;
    internal readonly int Left,Top;

    internal static bool Matches(Func<int,int,int> tile,Func<int,int,bool> sea)
    {
        for(int row=0;row<4;row++)
            if(tile(0,row)!=rock[row] || tile(1,row)!=rock[4+row] || tile(2,row)!=landing[row])return false;
        return sea(0,0) && sea(0,1) && sea(0,3) && sea(1,0) && sea(1,1) && sea(1,2) &&
            sea(-1,0) && sea(-1,1) && sea(-1,3) && !sea(2,0) && !sea(2,3);
    }

    internal WetCliff(int left,int top,Func<int,int,int,uint> ink)
    {
        Left=left;
        Top=top;
        var turf=CliffProfile.TurfPalette(ink);
        profiles=new[]{new CliffProfile(new(466,491,516,541),ink,turf),
            new CliffProfile(new(467,315,340,365),ink,turf)};
        for(int y=0;y<Length;y++)
        for(int x=0;x<Width;x++)
            stone[y*Width+x]=ink(rock[x/16*4+y/16],x%16,y%16)>>24>=200;
    }

    internal bool Contains(int x,int y)=>(uint)(x-Left)<Width && (uint)(y-Top)<Length;
    internal bool RockAt(int x,int y)=>Contains(x,y) && stone[(y-Top)*Width+x-Left];
    internal float Relief(int x,int y)
    {
        int u=Math.Clamp(x-Left,0,Width-1);
        return profiles[u/16].Relief(u%16,y-Top);
    }
}

internal sealed partial class Terrain
{
    readonly HashSet<int> wetCliffRock=new();
    internal bool HasWetCliff=>wetCliffRock.Count!=0;
    internal IEnumerable<int> WetCliffFaces=>wetCliffRock.Where(i=>!Edited(i));
    internal bool WetCliffRock(int i)=>wetCliffRock.Contains(i) && !Edited(i);

    void FitWetCliffs(SpriteProfiles art)
    {
        foreach(var cliff in art.WetCliffs)
        {
            int right=cliff.Left+WetCliff.Width;
            int first=Math.Max(0,cliff.Left),top=Math.Max(0,cliff.Top);
            int bottom=Math.Min(h,cliff.Top+WetCliff.Length);
            int contact=Math.Clamp(cliff.Top+28,0,h-1);
            if(right>=w || first>=right || top>=bottom || !IsFace(contact*w+right))continue;
            var edge=new float[bottom-top+1];
            for(int y=top;y<=bottom;y++)
            {
                float Boundary(int row,bool end)
                {
                    int i=row*w+right;
                    if(HasCorners(i))return end?Corners(i).D:Corners(i).A;
                    if(Traced(i))return end?Edges(i).Bottom:Edges(i).Top;
                    return Height(i)+(IsFace(i)?end?-.5f:.5f:0);
                }
                float a=y>0?Boundary(y-1,true):Boundary(y,false);
                float b=y<h?Boundary(y,false):a;
                edge[y-top]=(a+b)*.5f;
            }

            float Z(int x,int y)
            {
                float turn=(right-x)/(float)WetCliff.Width;
                float z=edge[y-top];
                float detail=cliff.Relief(x,y)*Math.Min(1,(right-x)*.25f);
                return Math.Max(-.5f,z+detail-turn*turn*1.5f*Math.Clamp(z/5,0,1));
            }
            for(int y=top;y<bottom;y++)
            for(int x=first;x<right;x++)
            {
                int i=y*w+x;
                if(!cliff.RockAt(x,y) || Edited(i) ||
                    Tile(x,y) is not {Deck:false,SurfaceZ:null,Material:null,NativeGrade:null})continue;
                float a=Z(x,y),b=Z(x+1,y),c=Z(x+1,y+1),d=Z(x,y+1);
                ClearHilltopJoin(i);
                traced.Remove(i);
                gradedCourses[i]=new(a,b,c,d);
                face[i]=16;
                elevation[i]=(short)MathF.Floor(gradedCourses[i].Center);
                distance[i]=0;
                wetCliffRock.Add(i);
            }
        }
    }

    void WriteWetCliffFloor(int first,int end)
    {
        foreach(int i in WetCliffFaces)
        {
            int x=i%w,y=i/w;
            if(x<first || x>=end)continue;
            float height=Height(i);
            int row=(int)MathF.Floor(y+.5f+height);
            if((uint)row<h)floor[row*w+x]=Math.Max(floor[row*w+x],(short)MathF.Floor(height));
        }
    }
}
