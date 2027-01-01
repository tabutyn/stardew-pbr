using static StardewPBR.IndoorWall;

namespace StardewPBR;

// A trim stamp names the connections in its drawing. It has no room,
// coordinate or layer. Keep its own baked contour even when another
// sheet has a header or elbow with the same connections.
internal static class RoomBorder
{
    internal enum Joint
    {
        Header, Partition, Shoulder, Left, Right, BendLeft, BendRight, Turn,
        RailLeft, RailRight, OffsetLeft, OffsetRight, Sill, EndLeft, EndRight, ExitLeft, ExitRight, Jamb, Return, Tip, Straight, Infill
    }
    internal readonly record struct Part(Joint Joint,int South=8,int Shadow=0,int Rise=Height,int CapDepth=16,bool Opposing=false,bool Reused=false);
    // A mural includes trim directly in the background. Its blocked
    // copies on Buildings only repeat selected parts of the contour.
    internal static bool Embedded(RoomKey key)=>key is {Sheet:"island_hut_tilesheet",Columns:16} or {Sheet:"jojaruins_tilesheet",Columns:16} ||
        key is {Sheet:"island_tilesheet_1",Columns:32} && Find(key)!=null;

    // Swatches run from ceiling to floor. Both widths are measured
    // on the source sheet, independent of the size of the room.
    internal readonly record struct Swatch(int Tile,int Left,int Width,int Rows=16,int Top=0);
    static readonly Swatch[] Planks={new(68,0,10),new(84,0,10),new(104,0,10)};
    static readonly Swatch[] Cabin={new(1563,0,7),new(1595,0,7),new(1627,0,7)};
    static readonly Swatch[] Pier={new(16,0,16),new(26,0,16),new(33,0,16,9)};
    static readonly Swatch[] Brocade={new(331,0,16),new(347,0,16),new(363,0,16)};
    static readonly Swatch[] Enamel={new(88,0,16),new(103,0,16),new(118,0,16)};
    static readonly Swatch[] Mosaic={new(6,0,16,8,8),new(21,0,16),new(36,0,16)};
    static readonly Swatch[] Masonry={new(103,1,14),new(119,1,14),new(119,1,14)};
    static readonly Swatch[] Plaster={new(0,0,6),new(16,0,5),new(38,4,7)};
    static readonly Swatch[] Panels={new(12,1,12),new(15,13,2),new(26,1,14)};
    internal static Swatch[]? Lining(RoomKey key)=>(key.Sheet,key.Columns) switch {
        ("island_hut_tilesheet",16)=>Planks,
        ("island_tilesheet_1",32)=>Cabin,
        ("darkroom_tiles",7)=>Panels,
        ("deserttiles",16)=>Brocade,
        ("bathhouse_tiles",15)=>Find(key)?.Rise==Height?Enamel:Mosaic,
        ("movietheater_tilesheet",16)=>Plaster,
        ("jojaruins_tilesheet",16)=>Masonry,
        _=>Draft(key)>0?Pier:null
    };

    // Waterfront boards continue below the walking surface. Their
    // visible top and panel seat use the same projection as dry timber.
    internal static int Draft(RoomKey key)=>key.Dock?-Terrain.DefaultWater:0;

    internal static Part? Find(RoomKey key)=>(key.Sheet,key.Columns) switch {
        ("jojaruins_tilesheet",16)=>key.Tile switch {
            85=>new(Joint.Left,Reused:true),86=>new(Joint.Header),88=>new(Joint.Right,Reused:true),
            101=>new(Joint.RailLeft),89=>new(Joint.RailRight),87=>new(Joint.Infill),
            _=>null
        },
        ("towninterior",32)=>key.Tile switch {
            1856=>new(Joint.Left),1857=>new(Joint.Header),1858=>new(Joint.Right),
            1859=>new(Joint.ExitLeft,0),1860=>new(Joint.ExitRight,0),
            1888=>new(Joint.RailLeft,0),1890=>new(Joint.RailRight,0),
            1920=>new(Joint.EndLeft,0),1921=>new(Joint.Sill,0),1922=>new(Joint.EndRight,0),
            1056=>new(Joint.Left,Rise:16),1061=>new(Joint.Right,Rise:16),
            1120=>new(Joint.RailLeft,Rise:16),1125=>new(Joint.RailRight,Rise:16),
            1152=>new(Joint.EndLeft,0,Rise:16),1157=>new(Joint.EndRight,0,Rise:16),
            1088 or 1093 or 1123=>new(Joint.Sill,0,Rise:16),
            1185=>new(Joint.ExitLeft,0,Rise:16),1187=>new(Joint.ExitRight,0,Rise:16),
            _=>null
        },
        ("towninterior_2",32)=>key.Tile switch {
            119=>new(Joint.Left),120=>new(Joint.Header),121=>new(Joint.Right),
            147 or 183=>new(Joint.EndLeft,10),148 or 149=>new(Joint.Sill,10),
            150 or 185=>new(Joint.EndRight,10),
            151=>new(Joint.RailLeft,10),153=>new(Joint.RailRight,10),
            180 or 181=>new(Joint.Shoulder),184=>new(Joint.Straight,10),
            211=>new(Joint.BendLeft),212 or 213=>new(Joint.Turn),214=>new(Joint.BendRight),
            215=>new(Joint.ExitLeft,10),216=>new(Joint.ExitRight,10),
            247 or 248=>new(Joint.Return,10),
            825 or 827=>new(Joint.Shoulder),826 or 830=>new(Joint.Header),
            858 or 890 or 891=>new(Joint.Partition),
            829=>new(Joint.Left),831=>new(Joint.Right),
            856=>new(Joint.BendLeft),857 or 859=>new(Joint.Turn),860=>new(Joint.BendRight),
            888=>new(Joint.RailLeft),892=>new(Joint.RailRight),
            894=>new(Joint.ExitLeft),895=>new(Joint.ExitRight),
            924=>new(Joint.EndLeft),925 or 988 or 989=>new(Joint.Sill),990=>new(Joint.EndRight),
            926 or 927=>new(Joint.Return),954=>new(Joint.Tip),_=>null
        },
        ("boattunneltiles",10)=>key.Tile switch {
            0=>new(Joint.Left,Rise:41),9=>new(Joint.Right,Rise:41),
            >=1 and <=8=>new(Joint.Header,Rise:41),
            10 or 20 or 30 or 40 or 50 or 60 or 70 or 80 or 90 or 100=>new(Joint.RailLeft,0,Rise:41),
            19 or 29 or 39 or 49 or 59 or 69 or 79 or 89 or 99 or 109=>new(Joint.RailRight,0,Rise:41),
            110 or 122=>new(Joint.EndLeft,0,Rise:41),119 or 124=>new(Joint.EndRight,0,Rise:41),
            98 or 108 or 112 or >=114 and <=118 or 123=>new(Joint.Sill,0,Rise:41),
            _=>null
        },
        ("movietheaterscreen_tilesheet",20)=>key.Tile switch {
            40=>new(Joint.Left,Rise:83),53=>new(Joint.Right,Rise:83),
            >=60 and <=280 when key.Tile%20==0=>new(Joint.RailLeft,0,Rise:83),
            >=73 and <=293 when key.Tile%20==13=>new(Joint.RailRight,0,Rise:83),
            300=>new(Joint.EndLeft,0,Rise:83),302=>new(Joint.EndRight,0,Rise:83),_=>null
        },
        ("darkroom_tiles",7)=>key.Tile switch {
            0=>new(Joint.Left),1=>new(Joint.Header),6=>new(Joint.Right),
            35=>new(Joint.RailLeft,0),48=>new(Joint.RailRight,0),
            49=>new(Joint.EndLeft,0),50 or 54=>new(Joint.Sill,0),55=>new(Joint.EndRight,0),
            51=>new(Joint.ExitLeft,0),53=>new(Joint.ExitRight,0),_=>null
        },
        ("deserttiles",16)=>key.Tile switch {
            328=>new(Joint.Left),329=>new(Joint.Header),330=>new(Joint.Right),
            344=>new(Joint.RailLeft,0),346=>new(Joint.RailRight,0),
            360=>new(Joint.EndLeft,0),361=>new(Joint.Sill,0),362=>new(Joint.EndRight,0),
            _=>null
        },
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
        ("island_tilesheet_1",32)=>key.Tile switch {
            1530=>new(Joint.Left),>=1531 and <=1534=>new(Joint.Header),1535=>new(Joint.Right),
            1562 or 1626 or 1756=>new(Joint.RailLeft,0),1594=>new(Joint.OffsetLeft),
            1567 or 1599 or 1631 or 1663 or 1695=>new(Joint.RailRight,0),
            1722=>new(Joint.EndLeft,0),1727=>new(Joint.EndRight,0),
            >=1787 and <=1790=>new(Joint.Sill,0),_=>null
        },
        ("island_hut_tilesheet",16)=>key.Tile switch {
            36 or 51=>new(Joint.Left),39 or 60=>new(Joint.Right),
            37 or 38 or 52 or >=55 and <=59=>new(Joint.Header),
            67 or 83 or 99 or 115 or 131 or 147 or 163 or 179=>new(Joint.RailLeft,0),
            76 or 92 or 108 or 124 or 140 or 156 or 172 or 188=>new(Joint.RailRight,0),
            195=>new(Joint.EndLeft,0),204=>new(Joint.EndRight,0),
            >=211 and <=220 or >=256 and <=263=>new(Joint.Sill,0),
            _=>null
        },
        ("movietheater_tilesheet",16)=>key.Tile switch {
            95=>new(Joint.Left),15=>new(Joint.Right),
            90 or 100 or 101 or 102 or 103 or 206 or 207 or 224=>new(Joint.Header),
            128=>new(Joint.Straight,0),
            111 or 127 or 143 or 244=>new(Joint.RailLeft,0),
            31 or 47 or 63 or 187=>new(Joint.RailRight,0),
            160 or 176=>new(Joint.Return,0),
            159=>new(Joint.EndLeft,0),79=>new(Joint.EndRight,0),
            106 or 144=>new(Joint.Sill,0),
            116=>new(Joint.ExitLeft,0),117=>new(Joint.ExitRight,0),
            _=>null
        },
        ("bathhouse_tiles",15)=>key.Tile switch {
            0=>new(Joint.Left,Rise:40),14=>new(Joint.Right,Rise:40),
            1 or 2 or >=6 and <=11 or 13 or 98 or 99 or >=121 and <=123=>new(Joint.Header,Rise:40,CapDepth:8),
            15 or 30 or 45=>new(Joint.RailLeft,0,Rise:40),29 or 44 or 59=>new(Joint.RailRight,0,Rise:40),
            67=>new(Joint.EndLeft,0,Rise:40,Opposing:true),73=>new(Joint.EndRight,0,Rise:40,Opposing:true),
            >=68 and <=72=>new(Joint.Sill,0,Rise:40,Opposing:true),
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
        key is {Sheet:"masterycavetilesheet",Columns:15} && (r<25 || r<g+8 || (r,g,b)==(35,24,17)) ||
        Math.Max(r,Math.Max(g,b))<=12 || key.Sheet=="elliotthousetiles" && (r,g,b)==(21,8,0) ||
        key.Sheet=="darkroom_tiles" && (r,g,b)==(40,1,0);

    // The foliage painted over the boards shares their bark colors.
    // Intersect the palette with the band between the board's joints,
    // or every small branch will become a post all the way to the floor.
    internal static bool TimberInk(RoomKey key,int x,int y,int r,int g,int b)
    {
        if(Find(key) is { } part && y>=part.CapDepth)return false;
        // Complete the five-pixel rails beneath overlapping leaves.
        // The narrow black outline below a lintel touches its panel.
        if(key is {Sheet:"movietheater_tilesheet",Columns:16})
            return key.Tile switch {
                187=>x is >=1 and <=5,244=>x is >=10 and <=14,
                90 or 100 or 101 or 102 or 103 or 128 or 206 or 207 or 224=>y>=10,
                160=>x>=1 && (x<=5 || y>=10),
                176=>x<=14 && (x>=10 || y>=10),
                _=>!Matte(key,r,g,b)
            };
        if(key.Sheet=="jojaruins_tilesheet")
            return key.Tile switch {
                85=>x>=8 || y>=8,88=>x<8 || y>=8,
                101 or 87=>x>=8,89=>x<8,_=>y>=8
            };
        if(!Embedded(key))return !Matte(key,r,g,b);
        if(key.Sheet=="island_tilesheet_1")
            return key.Tile switch {
                1594=>x>=9 || y>=11 && !Matte(key,r,g,b),
                1626=>x<7,
                _=>!Matte(key,r,g,b)
            };
        if((r,g,b) is not ((25,12,0) or (40,23,0) or (60,31,0) or (70,42,0) or (89,52,0)))return false;
        return key.Tile switch {
            36=>x>=6,39=>x<10,
            51=>x>=6 && (y>=6 || x<15),60=>x<10 && (y>=6 || x>0),
            52=>x>=6 || y>=6,55=>x<10 || y>=6,
            >=56 and <=59=>y>=6,
            195=>x>=6,204=>x<10,
            211=>y<5 && x>=10,220=>y<5 && x<10,
            >=256 and <=263=>y>=11,
            _=>Find(key)?.Joint switch {
                Joint.RailLeft=>x>=6,Joint.RailRight=>x<10,_=>true
            }
        };
    }

    // An elbow returning to the next room continues a rail up to
    // the rear plane. A near sill only moves by its painted width.
    static Board Socket(Part part,bool rail,bool low)=>part.Joint switch {
        Joint.Infill=>new(0,0,false),
        Joint.Header or Joint.Partition=>new(part.Rise+part.Shadow,0,true),
        Joint.Left or Joint.Right or Joint.Shoulder or Joint.BendLeft or Joint.BendRight or Joint.Turn=>new(part.Rise,0,false),
        Joint.Return=>new(Height,low?part.South-Height:0,true),
        Joint.Tip=>new(Height,0,false),
        Joint.Jamb=>new(Height,low?part.South-Height:rail?-Height:0,true),
        Joint.RailLeft or Joint.RailRight=>new(low?part.South:0,0,false),
        Joint.EndLeft or Joint.EndRight=>new(part.South,rail && !low?-part.South:0,false),
        _=>new(part.South,0,false)
    };
    internal static IEnumerable<Board> Sockets(Part part)
    {
        if(part.Joint is Joint.OffsetLeft or Joint.OffsetRight)
            return Enumerable.Range(0,part.Rise/16+1).Select(i=>new Board(i*16,0,false));
        if(part.Opposing)
            return new[]{Socket(part,false,false),new Board(part.Rise,part.Joint==Joint.Sill?0:-part.Rise,false)};
        if(part.Rise==Height)
            return Options(part).Concat(part.Joint==Joint.Straight?Options(new(Joint.Header)):Array.Empty<Board>())
                .Concat(part.Joint is Joint.RailLeft or Joint.RailRight or Joint.Return
                    ?Options(part with {South=part.South+RoomLanding.Rise}):Array.Empty<Board>()).Distinct();
        var socket=Socket(part,false,false);
        return part.Joint is Joint.RailLeft or Joint.RailRight && part.Rise%16!=0
            ?new[]{socket,socket with {Start=part.Rise%16}}:new[]{socket};
    }

    static IEnumerable<Board> Options(Part part)=>
        new[]{Socket(part,false,false),Socket(part,true,false),Socket(part,true,true)}
            .Concat(part.Reused?new Board[]{new(0,0,false)}:Array.Empty<Board>())
            .Concat(part.Joint is Joint.EndLeft or Joint.EndRight
                ?new Board[]{new(part.Rise,0,true)}:Array.Empty<Board>())
            .Concat(part.Joint is Joint.RailLeft or Joint.RailRight or Joint.ExitLeft or Joint.ExitRight
                ?new Board[]{new(Height,0,false)}:Array.Empty<Board>()).Distinct();

    internal static RoomPerimeter? Read(int width,int height,Func<int,int,RoomKey?> tile,RoomLanding? landing=null)
    {
        var stamps=new Dictionary<(int,int),(RoomKey Key,Part Part)>();
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
            if(tile(x,y) is { } key && Find(key) is { } part)stamps[(x,y)]=(key,part);
        Joint? At(int x,int y)=>stamps.TryGetValue((x,y),out var s)?s.Part.Joint:null;
        // Some drawings reuse a corner and one strip to shade the
        // inside of a straight rail. A continuous rail takes precedence
        // when the strip does not connect to another header or elbow.
        foreach(var ((x,y),(key,part)) in stamps.ToArray())
        {
            if(!part.Reused)continue;
            int dx=part.Joint==Joint.Left?1:-1;
            var side=dx==1?Joint.RailLeft:Joint.RailRight;
            if(At(x,y+1)!=side || At(x+dx,y)!=Joint.Header || At(x+2*dx,y)!=null)continue;
            if(At(x,y-1)!=side && !(At(x,y-1)==Joint.Infill && At(x,y-2)==side))continue;
            stamps.Remove((x+dx,y));
            stamps[(x,y)]=(key,part with {Joint=side});
        }
        // A dark field is only structural where both ends of a
        // broken rail agree on the direction through it.
        foreach(var ((x,y),(key,part)) in stamps.ToArray())
        {
            if(part.Joint!=Joint.Infill)continue;
            if(At(x,y-1) is { } side && side is Joint.RailLeft or Joint.RailRight && At(x,y+1)==side)
                stamps[(x,y)]=(key,part with {Joint=side});
            else stamps.Remove((x,y));
        }
        // An end block between a descending rail and a second row of
        // headers is a high return. The same ornament also ends low sills.
        foreach(var p in stamps.Keys.ToArray())
        {
            var (x,y)=p;
            if(At(x,y) is not (Joint.EndLeft or Joint.EndRight) ||
                At(x,y-1) is not (Joint.RailLeft or Joint.RailRight) ||
                At(x-1,y)!=Joint.Header && At(x+1,y)!=Joint.Header)continue;
            var s=stamps[p];
            stamps[p]=(s.Key,s.Part with {Joint=Joint.Return});
        }
        // The same straight stone is painted above a wall and at the
        // front sill. Read the joint at each end of the entire run.
        foreach(var (x,y) in stamps.Keys.ToArray())
        {
            if(At(x,y)!=Joint.Straight)continue;
            int left=x,right=x;
            while(At(left-1,y)==Joint.Straight)left--;
            while(At(right+1,y)==Joint.Straight)right++;
            bool rear=At(left-1,y) is Joint.Shoulder or Joint.Return or Joint.Header ||
                At(right+1,y) is Joint.Shoulder or Joint.Return or Joint.Header;
            for(int i=left;i<=right;i++)
            {
                var stamp=stamps[(i,y)];
                // Dark lining behind a sill shares the straight lintel
                // sprite. Only an exposed row continues the perimeter.
                if(!rear && At(i,y-1) is Joint.Sill or Joint.EndLeft or Joint.EndRight)
                    stamps.Remove((i,y));
                else stamps[(i,y)]=(stamp.Key,stamp.Part with {Joint=rear?Joint.Header:Joint.Sill});
            }
        }
        bool Header(int x,int y)=>At(x,y) is Joint.Header or Joint.Partition;
        // A pitched rear has no straight header. Its two eaves
        // start the side rails at their shared height instead.
        bool gable=stamps.Any(s=>s.Value.Part is {Joint:Joint.Left,Rise:not Height} &&
            stamps.Any(t=>t.Value.Part.Joint==Joint.Right && t.Value.Part.Rise==s.Value.Part.Rise &&
                t.Key.Item1>s.Key.Item1 && t.Key.Item2==s.Key.Item2));
        if(!gable && !stamps.Keys.Any(p=>Header(p.Item1,p.Item2) && Header(p.Item1+1,p.Item2)))return null;
        // The front of one room and the rear of the next can be
        // opposite lips on the same partition. Move the whole connected
        // run with its header, including the turns beyond its ends.
        bool Low(int x,int y)=>stamps.TryGetValue((x,y),out var tile) && tile.Part.Opposing;
        bool Shared(int x,int y)
        {
            if(!Low(x,y))return false;
            while(Low(x-1,y))x--;
            for(;Low(x,y);x++)
                if(Header(x,y+1) && stamps[(x,y+1)].Part.Rise==stamps[(x,y)].Part.Rise)return true;
            return false;
        }
        var plan=new RoomPerimeter();
        foreach(var ((x,y),(key,part)) in stamps)
        {
            if(!gable && part.Rise!=Height)continue;
            int rise=part.Rise;
            int last=y-1;
            while(At(x,last) is Joint.RailLeft or Joint.RailRight or Joint.OffsetLeft or Joint.OffsetRight)last--;
            bool rail=last<y-1;
            bool low=At(x,last) is Joint.ExitLeft or Joint.ExitRight;
            // A return to a second header holds the entire intervening
            // rail at ceiling height. A rail from a low sill instead
            // continues to the back of the elevated elbow.
            int end=y;
            while(At(x,end) is Joint.RailLeft or Joint.RailRight)end++;
            bool raised=!low && At(x,end) is Joint.Return or Joint.Tip;
            bool tip=part.Joint is Joint.ExitLeft or Joint.ExitRight &&
                (At(x-1,y)==Joint.Tip || At(x+1,y)==Joint.Tip);
            bool highStart=low && (At(x-1,last)==Joint.Tip || At(x+1,last)==Joint.Tip);
            // The stair cheek starts under the elevated lip. Its lower
            // end and the adjoining header still sit on the lower floor.
            bool step=low && landing?.Raised(x,last)==true && !landing.Raised(x,y);
            var fitting=step?part with {South=part.South+RoomLanding.Rise}:part;
            var board=tip || raised && end>y?new Board(Height,0,false):Socket(fitting,rail,low && !highStart);
            // A side that steps out inside the projected height of a
            // back wall still needs that turn in plan. Seat each turn
            // at the first free rail section after the preceding one.
            bool connected=At(x,last) is Joint.Left or Joint.Right or Joint.BendLeft or Joint.BendRight;
            int reach=connected?rise:0;
            for(int at=last+1;at<y && (at-last-1)*16<reach;at++)
                if(At(x,at) is Joint.OffsetLeft or Joint.OffsetRight)reach+=16;
            bool turn=part.Joint is Joint.OffsetLeft or Joint.OffsetRight;
            if(turn)board=new(Math.Max(0,reach-(y-last-1)*16),0,false);
            bool shared=Shared(x,y);
            if(shared)board=new(rise,part.Joint==Joint.Sill?0:-rise,false);
            bool rear=!turn && !shared && board.Offset>=rise;
            bool along=!rear && connected && part.Joint is Joint.RailLeft or Joint.RailRight;
            bool hidden=along && (y-last)*16<=reach;
            // Only the part beyond the wall plane survives if the
            // seat passes through a tile, e.g. a painted waterline.
            if(along && !hidden && (y-last-1)*16<reach)board=board with {Start=reach%16};
            var side=part.Joint switch {
                Joint.Left or Joint.BendLeft or Joint.RailLeft or Joint.OffsetLeft or Joint.EndLeft=>Side.Left,
                Joint.Right or Joint.BendRight or Joint.RailRight or Joint.OffsetRight or Joint.EndRight=>Side.Right,
                _=>Side.Front
            };
            plan.Caps[(x,y)]=(key.Tile,new(rise,rear,hidden,side,
                Strip:new(0,0,16,board.Panel),Timber:hidden?null:board,CapDepth:part.CapDepth));
            // A freestanding divider and the inside of a short U-turn
            // have floor on both sides. Continue the revealed course as
            // far as the wall seat, leaving cap and panel art untouched.
            if(part.Joint==Joint.Partition || tip || shared)plan.Partitions.Add((x,y));
            if(rear)
                for(int row=0;row<=(part.Joint==Joint.Turn?rise/16-1:rise/16);row++)plan.Behind.Add((x,y+row));
            if(!board.Panel && part.Joint!=Joint.Shoulder)continue;
            int top=(y+1)*16;
            int panel=plan.Caps[(x,y)].Trim.PanelHeight;
            for(int row=1;row<=(panel+15)/16 && y+row<height;row++)
                plan.Faces[(x,y+row)]=new(x*16,top,x*16+16,top+panel);
        }
        if(stamps.Values.Any(s=>Embedded(s.Key)))plan.MaskOutside(width,height);
        return plan;
    }
}
