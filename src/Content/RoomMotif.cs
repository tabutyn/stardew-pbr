namespace StardewPBR;

// When an object and its support are painted on one opaque source,
// keep their ownership separate. Rows are measured at pixel centers
// in the complete drawing. The wall and floor patches supply the
// material revealed when the viewer moves off the original camera.
internal sealed record RoomMotif(int Wall,int Floor,int Start,params (int Left,int Right)[] Rows)
{
    // Some foreground overlays repeat the object on transparent
    // pixels to cover a passing actor. Both stamps share one model.
    internal (int Front,int Back,int Count)? Overlay {get;init;}
    internal bool Folded {get;init;}
    internal int Stamp(int tile)=>Overlay is { } pair && (uint)(tile-pair.Front)<pair.Count
        ?pair.Back+tile-pair.Front:tile;

    internal Func<int,int,bool>? Outline {get;init;}
    // A motif can cover a complete tile. In that case choose a clean
    // texel inside the supporting wall or floor swatch instead.
    internal Func<int,int,bool,int>? Sample {get;init;}
    internal Func<int,int,int>? Underpaint {get;init;}
    internal bool Owns(int x,int y)=>Outline?.Invoke(x,y) ??
        ((uint)(y-Start)<Rows.Length && x>=Rows[y-Start].Left && x<=Rows[y-Start].Right);

    // The fountain shares the two ends of the basin with a plant
    // and watering can. The falling water narrows to a single pixel
    // as it leaves the spout. The panels behind it remain independent.
    internal static readonly RoomMotif Spring=new(37,60,0)
    {
        Outline=(x,y)=>y switch {
            <10=>false,10=>x is >=22 and <26,11=>x is >=21 and <27,
            12=>x is >=20 and <28,<18=>x is >=19 and <29,
            <22=>x is >=21 and <27,22=>x is >=22 and <26,23=>x==24,
            <41=>x is 23 or 24,41=>x is 23 or 24 or 32,
            <48=>x is 23 or 24 or >=32 and <35,_=>x is >=13 and <35
        }
    };

    // The six rungs span the opening. Continue the exposed glass
    // and frame through each occluded band on its own source tile.
    internal static readonly RoomMotif Ladder=new(-1,-1,0)
    {
        Outline=(x,y)=>y<47 && (x is >=1 and <=3 or >=10 and <=12 ||
            x is >=4 and <=9 && y is >=4 and <=41 && (y-4)%7<3),
        Underpaint=(x,y)=>16*(y%16)+(x<=3?0:13)
    };

    // The rear wall and the floor share tiles with the piano. The
    // bench has its own feet in front of the two short case legs.
    internal static readonly RoomMotif Piano=new(3,5,0)
    {
        Outline=(x,y)=>y switch {
            <5=>false,5=>x is >=6 and <59,
            <=34=>x is >=5 and <59,
            <=37=>x is >=5 and <9 or >=55 and <59 or >=20 and <44,
            <=40=>x is >=20 and <44,41=>x is >=21 and <43,
            <=43=>x is >=23 and <27 or >=37 and <41,
            44=>x is >=24 and <26 or >=38 and <40,
            _=>false
        }
    };

    // The light and the easel share an opaque wood panel. Follow
    // the stepped shade and leave clear openings between all four feet.
    internal static readonly RoomMotif Enlarger=new(26,30,0)
    {
        Outline=(x,y)=>y switch {
            <6=>x is >=6 and <=8,6 or 17=>x is >=3 and <=11,
            <17=>x is >=2 and <=12,<=36=>true,
            <=46=>x is >=1 and <=3 or >=12 and <=14,_=>false
        }
    };
    internal static readonly RoomMotif Baths=new(-1,30,0)
    {
        Outline=(x,y)=>y switch {
            7=>x<45 && x%15 is >=3 and <=13,
            8=>x<45 && x%15 is >=2 and <=14,
            9=>x>0,_=>y>=10
        }
    };

    // The tablet is also repeated on Front above the plinth.
    internal static readonly RoomMotif Lectern=new(-1,140,0)
    {
        Overlay=(219,112,1),
        Outline=(x,y)=>y>=16 || y>=11 && x is >=3 and <13
    };
    internal static readonly RoomMotif Note=new(-1,140,0,
        (7,9),(6,10),(5,11),(4,13),(4,15),(4,15),(1,15),(0,15),
        (0,14),(0,12),(0,11),(1,10),(2,10),(3,9),(5,7));

    internal static readonly RoomMotif ConsoleDesk=new(34,62,0)
    {
        Folded=true,
        Sample=(x,y,floor)=>16*(floor?Math.Min(15,y-16):7+y%3)+x%16,
        Outline=(x,y)=>y switch {
            10=>x is >=26 and <47,
            >=11 and <24=>x is >=6 and <67,
            >=24=>x is >=8 and <12 or >=61 and <65,
            _=>false
        }
    };

    // The two velvet backs overlap in the drawing. The notch by
    // the near arm and the carpet in the corners stay on the floor.
    internal static readonly RoomMotif Lounge=new(-1,74,0)
    {
        Outline=(x,y)=>{
            (int l,int r)=y switch {
                0=>(0,0),1=>(13,23),2=>(12,24),<5=>(11,25),<7=>(10,26),
                7=>(9,26),<10=>(9,27),<13=>(8,27),<18=>(8,28),
                <25=>(25-y,y<22?28:29),<31=>(0,29),<35=>(1,29),
                <39=>(1,63-y),<41=>(2,y-15),<43=>(y-38,y-15),43=>(5,27),
                44=>(7,28),<47=>(9,28),47=>(9,29),<50=>(8,29),<52=>(8,30),
                <55=>(7,30),55=>(2,30),56=>(1,31),<61=>(0,31),<70=>(0,32),
                <76=>((y-68)/2,102-y),<79=>(y-72,102-y),_=>(8,22)
            };
            return x>=l && x<r && (x!=6 || y!=55);
        }
    };

    // The halo around the gift sign belongs to the wall. The
    // machine starts with the arched sign and ends at the coin case.
    internal static readonly RoomMotif PrizeMachine=new(225,58,0)
    {
        Outline=(x,y)=>y switch {
            <8=>false,8=>x is >=13 and <24,9=>x is >=12 and <25,
            <14=>x is >=11 and <26,14=>x is >=6 and <31,_=>x>=5
        }
    };

    // The trailing lead bends out by a pixel as it reaches the floor.
    // Keep the dithered shadows below the feet on the carpet.
    internal static readonly RoomMotif Projector=new(-1,-1,0)
    {
        Overlay=(174,206,2),
        // Continue the adjacent carpet. The shadow between the
        // front legs remains stationary as the camera moves.
        Underpaint=(x,y)=>16*(y%16)+(y>=44?x<16?10:3:x<16?1:15),
        Outline=(x,y)=>y switch {
            <13=>false,<16=>x is >=13 and <=18,
            <19=>x>=28-y && x<=y+3,
            <44=>x is >=2 and <=29,
            <54=>x is >=3 and <=6 or >=25 and <=28 or 22,
            <62=>x==22,_=>x==23
        }
    };
    internal static readonly RoomMotif Reel=new(-1,-1,8,
        (7,14),(6,15),(5,15),(5,15),(5,15),(5,15),(5,15),(5,15),(5,15),(5,14),(5,13),
        (5,7),(5,7),(4,7),(1,6),(1,5),(1,4))
    {
        Underpaint=(x,y)=>y>=17?8:16*Math.Min(y,13)
    };

    internal static readonly RoomMotif Perch=new(-1,30,6,
        (5,15),(5,15),(5,15),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),
        (9,11),(7,12),(7,13),(6,14),(6,14),(6,14),(6,14),(6,14),(7,13),(8,12)){Overlay=(49,29,1)};
    internal static readonly RoomMotif Tall=new(10,17,10,
        (6,11),(5,12),(4,13),(3,14),(3,14),(2,15),
        (2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),
        (2,15),(2,15),(2,14),(2,14),(3,14),(3,13),(4,12)){Folded=true};
    internal static readonly RoomMotif Low=new(10,18,1,
        (2,10),(2,10),(1,11),(1,11),(1,11),(1,11),
        (0,11),(0,11),(0,11),(0,11),(0,11),(1,10),(2,9)){Folded=true};

    internal static readonly RoomMotif Reed=new(104,119,10,
        (6,11),(5,12),(4,13),(4,13),(3,14),(3,14),
        (2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),(2,15),
        (3,14),(3,14),(3,14),(4,13),(5,12));
    internal static readonly RoomMotif Ochre=new(-1,119,0,
        (5,10),(4,11),(3,12),(3,12),(3,12),(2,13),
        (2,14),(2,14),(2,14),(2,14),(2,14),(3,13),(4,12),(5,11));
}
