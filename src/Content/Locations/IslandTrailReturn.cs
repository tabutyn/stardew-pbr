namespace StardewPBR;

internal static class IslandTrailReturn
{
    internal const int Column=38,Start=38,End=52;
    const int FirstSide=419,AlternateSide=394;

    // The upper shelf ends along the sand route under the suspension
    // bridge. Verify the full side course and the front it turns into.
    internal static bool Native(Func<int,int,int> stone,Func<int,int,int> front,
        Func<int,int,int> sand,Func<int,int,bool> walkable)
    {
        if(front(Column,Start-1)!=438 ||
           (stone(Column,47),stone(Column,48),stone(Column,49),stone(Column,50),stone(Column,51))!=
           (444,469,494,519,544))return false;
        for(int y=Start;y<47;y++)
            if(stone(Column,y)!=(y%2==0?FirstSide:AlternateSide))return false;
        for(int y=Start;y<End;y++)
            if(sand(Column+1,y) is not (33 or 34 or 72 or 97 or 99 or 129 or 649 or 801) ||
                !walkable(Column+1,y))return false;
        return true;
    }

    internal static bool Covers(int x,int y)=>x==Column && y>=Start && y<End;
}

internal sealed partial class Terrain
{
    void FitIslandTrailReturn(Frame f)
    {
        int west=IslandTrailReturn.Column*16-f.Area.X;
        int east=west+16;
        int top=IslandTrailReturn.Start*16-f.Area.Y,end=IslandTrailReturn.End*16-f.Area.Y;
        if(west<0 || east>=w || end<=0 || top>=h)return;

        float Edge(int x,int y,bool right)
        {
            int i=y*w+x;
            if(HasCorners(i))return right?Corners(i).B:Corners(i).A;
            return Traced(i)?Edges(i).Top:IsFace(i)?Height(i)+.5f:Height(i);
        }
        float Vertex(int u,int y)=>Edge(west+Math.Min(u,15),y,u==16);

        int first=Math.Max(0,top),last=Math.Min(h-1,end);
        var near=new float[17];
        var far=new float[17];
        for(int u=0;u<near.Length;u++)near[u]=Vertex(u,first);
        var profile=f.Profiles;
        var grass=new List<int>();
        var opaque=new List<int>();
        (int Crest,int Toe) Outline(int y)
        {
            if(profile?.Sample(west,y) is not >0)return (0,0);
            int crest=0,toe=16;
            while(crest<16 && profile.Turf(west+crest,y))crest++;
            while(toe>crest && profile.Sample(west+toe-1,y)==0)toe--;
            return (crest,toe);
        }
        for(int y=first;y<Math.Min(last,47*16-f.Area.Y);y++)
        {
            var (crest,toe)=Outline(y);
            if(crest<4 || toe-crest<2)continue;
            grass.Add(crest);
            opaque.Add(toe);
        }
        grass.Sort();
        opaque.Sort();
        float center=grass.Count==0?9:Math.Min(13,grass[grass.Count/2]);
        float toeCenter=opaque.Count==0?15:opaque[opaque.Count/2];
        float inner=center+.75f,outer=Math.Max(inner+1,toeCenter-1);
        for(int y=first;y<last;y++)
        {
            int row=y+1;
            var (paintedCrest,paintedToe)=Outline(row);
            // Keep one even stone face. Fine changes to the painted
            // silhouette affect only its turf and toe bevels.
            float crest=paintedCrest<4?center-1:Math.Clamp(paintedCrest,center-1,center+.25f);
            float toe=paintedToe==0?toeCenter:Math.Clamp(paintedToe,outer+.5f,16);
            float Profile(int x)
            {
                if(x<=inner)return 1-.12f*Math.Clamp((x-crest)/(inner-crest),0,1);
                if(x>=outer)return .12f*Math.Clamp((toe-x)/(toe-outer),0,1);
                return .88f-.76f*(x-inner)/(outer-inner);
            }
            float low=Edge(east,row,false);
            for(int u=0;u<far.Length;u++)
            {
                float high=Vertex(u,row);
                float height=low+(high-low)*Profile(u);
                // A change in the silhouette must never reverse world Y.
                // At the bridge end, the edge turns into one plumb course
                // before it reaches the full side running along the path.
                far[u]=Math.Max(near[u]-1,height);
            }
            for(int x=west;x<east;x++)
            {
                int i=y*w+x,u=x-west;
                if(Tile(x,y) is not {IslandTrailReturn:true,Water:false,Deck:false,SurfaceZ:null,
                    Material:null,Stair:0} || IsRamp(i) || OutletGrade(i))continue;
                SetRockCourseCell(i,new BankCell(near[u],near[u+1],far[u+1],far[u]));
            }
            (near,far)=(far,near);
        }
    }
}
