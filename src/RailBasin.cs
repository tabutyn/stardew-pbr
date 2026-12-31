namespace StardewPBR;

// The paired sleepers set a single datum from portal to portal. Measure
// against the whole map, including the foreground beyond the current crop.
// Surveyed courses bound the yard on the north. On the south the cliff
// faces away from the camera, so only the silhouette of the high lip shows.
internal sealed class RailBasin
{
    internal const byte Floor=11,Track=12,Rim=13,WestPortal=14,EastPortal=15;
    internal const int TrackRow=43,NorthEdge=TrackRow*16;
    readonly int[] edges;
    readonly int height;
    internal const int WestMouth=3,WestToe=47*16;
    const int FirstWestCourse=4;

    RailBasin(int width,int height)
    {
        edges=new int[width];
        Array.Fill(edges,height);
        this.height=height;
    }

    internal static bool Sleeper(int top,int bottom)=>top switch
    {
        528 or 529 or 430 or 432 or 462=>bottom==top+25,
        579=>bottom==554,
        _=>false
    };

    internal static bool Crown(int tile)=>tile is 412 or 413 or 414 or 415 or 438 or 439;
    internal static bool Side(int tile)=>tile is 391 or 394 or 416 or 419;

    internal static RailBasin? Measure(int width,int height,Func<int,int,int> back,
        Func<int,int,int> wall,Func<int,int,int> front)
    {
        if(height<=TrackRow+1 || width<16)return null;
        // A single changed crossing or missing stamp should not move the
        // platform. Require a connected run of paired rails on the native sheet.
        int run=0;
        for(int x=0;x<width && run<16;x++)
            run=Sleeper(back(x,TrackRow),back(x,TrackRow+1))?run+1:0;
        if(run<16)return null;
        var basin=new RailBasin(width,height);
        for(int x=0;x<width;x++)
        for(int y=TrackRow+2;y<height;y++)
            if(Crown(front(x,y)) || Crown(wall(x,y)) || Side(wall(x,y)))
            {
                basin.edges[x]=y;
                break;
            }
        return basin;
    }

    internal byte Join(int x,int y,byte course,int wall,int front)
    {
        if((uint)x>=edges.Length || (uint)y>=height)return course;
        if(y==TrackRow || y==TrackRow+1)return x<WestMouth?WestPortal:Track;
        if(y>TrackRow+1)
        {
            if(y<edges[x])return x<WestMouth && y*16<WestToe?WestPortal:Floor;
            return Crown(front) || Crown(wall) || Side(front) || Side(wall)?Rim:RailBluff.Ledge;
        }
        if(course==RailApproach.YardWall && RailApproach.Yard((x+1)*16).Toe>=NorthEdge-4)
            return EastPortal;
        if(course!=0)return course;
        if(x<FirstWestCourse)return y>RailBluff.UpperRow(FirstWestCourse)?WestPortal:RailBluff.Upper;
        return y>=RailBluff.Toe/16+1?Floor:course;
    }

    // The west tunnel hides the turn in the hill. The far toe runs
    // behind the track while the near edge joins the first surveyed
    // wall at its measured lip and foot, even in a clipped viewport.
    internal static (int Lip,int Toe) West(int x,int lip,int foot)
    {
        const int mouth=WestMouth*16;
        int blend=Math.Clamp(x-mouth,0,16);
        int toe=Math.Min(WestToe,NorthEdge+Math.Max(0,mouth-x)*5);
        int crest=toe-WalkLevels.Rise-6;
        return (crest+(lip-crest)*blend/16,toe+(foot-toe)*blend/16);
    }

    // Stop the diagonal at the rear jamb, before it crosses the track.
    // Allow enough projected run for the entire drop without folding.
    internal static (int Lip,int Toe) Portal(int lip,int toe)
    {
        int end=Math.Min(toe,NorthEdge);
        return (Math.Min(lip,end-WalkLevels.Rise-4),end);
    }

    internal static int RimHeight(TerrainSpriteMap? map,int x,int y)
    {
        if(map==null)return WalkLevels.Rise;
        int u=x/16,v=y/16;
        int top=map.Tile(u,v,"Front");
        string layer=Crown(top) || Side(top)?"Front":"Buildings";
        int id=layer=="Front"?top:map.Tile(u,v,layer);
        // Transparent parts show the floor below the lip. The side stones
        // rise into the grass from that same floor, never a second terrace.
        if(map.Pixel(layer,x,y) is uint ink && (ink>>24)<128)return 0;
        return Side(id) || Crown(id)?WalkLevels.Rise:0;
    }
}
