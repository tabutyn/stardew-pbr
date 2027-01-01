namespace StardewPBR;

// When an object and its support are painted on one opaque source,
// keep their ownership separate. Rows are measured at pixel centers
// in the complete drawing. The wall and floor patches supply the
// material revealed when the viewer moves off the original camera.
internal sealed record RoomMotif(int Wall,int Floor,int Start,params (int Left,int Right)[] Rows)
{
    // Some foreground overlays repeat the object on transparent
    // pixels to cover a passing actor. Both stamps share one model.
    internal (int Front,int Back)? Overlay {get;init;}
    internal bool Folded {get;init;}
    internal int Stamp(int tile)=>Overlay is { } pair && pair.Front==tile?pair.Back:tile;

    internal Func<int,int,bool>? Outline {get;init;}
    internal Func<int,int,int>? Underpaint {get;init;}
    internal bool Owns(int x,int y)=>Outline?.Invoke(x,y) ??
        ((uint)(y-Start)<Rows.Length && x>=Rows[y-Start].Left && x<=Rows[y-Start].Right);

    // The six rungs span the opening. Continue the exposed glass
    // and frame through each occluded band on its own source tile.
    internal static readonly RoomMotif Ladder=new(-1,-1,0)
    {
        Outline=(x,y)=>y<47 && (x is >=1 and <=3 or >=10 and <=12 ||
            x is >=4 and <=9 && y is >=4 and <=41 && (y-4)%7<3),
        Underpaint=(x,y)=>16*(y%16)+(x<=3?0:13)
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

    internal static readonly RoomMotif Perch=new(-1,30,6,
        (5,15),(5,15),(5,15),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),(9,11),
        (9,11),(7,12),(7,13),(6,14),(6,14),(6,14),(6,14),(6,14),(7,13),(8,12)){Overlay=(49,29)};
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
