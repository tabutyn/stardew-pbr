using static StardewPBR.IndoorWall;

namespace StardewPBR;

// A trim stamp names the connections in its drawing. It has no room,
// coordinate or layer. Keep its own baked contour even when another
// sheet has a header or elbow with the same connections.
internal static class RoomBorder
{
    internal enum Joint
    {
        Header, Shoulder, Left, Right, BendLeft, BendRight, Turn,
        RailLeft, RailRight, Sill, EndLeft, EndRight, ExitLeft, ExitRight, Jamb
    }
    internal readonly record struct Part(Joint Joint,int South=8,int Shadow=0);
    internal static Part? Find(RoomKey key)=>(key.Sheet,key.Columns) switch {
        ("elliotthousetiles",4)=>key.Tile switch {
            0=>new(Joint.Left),1=>new(Joint.Header,Shadow:1),2=>new(Joint.Right),
            4=>new(Joint.RailLeft),6=>new(Joint.RailRight),
            8=>new(Joint.EndLeft),9=>new(Joint.Sill),10=>new(Joint.EndRight),
            36=>new(Joint.ExitLeft),37=>new(Joint.ExitRight),_=>null
        },
        ("witchhuttiles",8)=>key.Tile switch {
            1 or 3=>new(Joint.Shoulder),2=>new(Joint.Header),
            8=>new(Joint.BendLeft),9 or 11=>new(Joint.Turn),12=>new(Joint.BendRight),
            16=>new(Joint.RailLeft),20=>new(Joint.RailRight),
            24=>new(Joint.EndLeft),18 or 25 or 26 or 27=>new(Joint.Sill),28=>new(Joint.EndRight),
            33=>new(Joint.ExitLeft),34=>new(Joint.ExitRight),_=>null
        },
        ("bathhouse_tiles",15)=>key.Tile switch {
            150=>new(Joint.Left),151=>new(Joint.Header),152=>new(Joint.Right),
            165=>new(Joint.RailLeft,7),167=>new(Joint.RailRight,7),
            180=>new(Joint.EndLeft,7),181=>new(Joint.Sill,7),182=>new(Joint.EndRight,7),
            133=>new(Joint.ExitLeft,7),134=>new(Joint.ExitRight,7),
            148 or 149=>new(Joint.Jamb,7),_=>null
        },
        _=>null
    };

    internal const int Height=48;
    internal static bool Matte(RoomKey key,int r,int g,int b)=>
        Math.Max(r,Math.Max(g,b))<=12 || key.Sheet=="elliotthousetiles" && (r,g,b)==(21,8,0);

    // An elbow returning to the next room continues a rail up to
    // the rear plane. A near sill only moves by its painted width.
    static Board Socket(Part part,bool rail,bool low)=>part.Joint switch {
        Joint.Header=>new(Height+part.Shadow,0,true),
        Joint.Left or Joint.Right or Joint.Shoulder or Joint.BendLeft or Joint.BendRight or Joint.Turn=>new(Height,0,false),
        Joint.Jamb=>new(Height,low?part.South-Height:rail?-Height:0,true),
        Joint.RailLeft or Joint.RailRight=>new(low?part.South:0,0,false),
        Joint.EndLeft or Joint.EndRight=>new(part.South,rail && !low?-part.South:0,false),
        _=>new(part.South,0,false)
    };
    internal static IEnumerable<Board> Sockets(Part part)=>
        new[]{Socket(part,false,false),Socket(part,true,false),Socket(part,true,true)}.Distinct();

    internal static RoomPerimeter? Read(int width,int height,Func<int,int,RoomKey?> tile)
    {
        var stamps=new Dictionary<(int,int),(RoomKey Key,Part Part)>();
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
            if(tile(x,y) is { } key && Find(key) is { } part)stamps[(x,y)]=(key,part);
        Joint? At(int x,int y)=>stamps.TryGetValue((x,y),out var s)?s.Part.Joint:null;
        if(!stamps.Keys.Any(p=>At(p.Item1,p.Item2)==Joint.Header &&
            At(p.Item1+1,p.Item2)==Joint.Header))return null;
        var plan=new RoomPerimeter();
        foreach(var ((x,y),(key,part)) in stamps)
        {
            int last=y-1;
            while(At(x,last) is Joint.RailLeft or Joint.RailRight)last--;
            bool rail=last<y-1;
            bool low=At(x,last) is Joint.ExitLeft or Joint.ExitRight;
            var board=Socket(part,rail,low);
            bool rear=board.Offset>=Height;
            bool hidden=part.Joint is Joint.RailLeft or Joint.RailRight &&
                At(x,last) is Joint.Left or Joint.Right or Joint.BendLeft or Joint.BendRight &&
                (y-last)*16<=Height;
            var side=part.Joint switch {
                Joint.Left or Joint.BendLeft or Joint.RailLeft or Joint.EndLeft=>Side.Left,
                Joint.Right or Joint.BendRight or Joint.RailRight or Joint.EndRight=>Side.Right,
                _=>Side.Front
            };
            plan.Caps[(x,y)]=(key.Tile,new(Height,rear,hidden,side,
                Strip:new(0,0,16,board.Panel),Timber:hidden?null:board));
            if(rear)
                for(int row=0;row<=(part.Joint==Joint.Turn?Height/16-1:Height/16);row++)plan.Behind.Add((x,y+row));
            if(!board.Panel && part.Joint!=Joint.Shoulder)continue;
            int top=(y+1)*16;
            for(int row=1;row<=Height/16 && y+row<height;row++)
                plan.Faces[(x,y+row)]=new(x*16,top,x*16+16,top+Height);
        }
        return plan;
    }
}
