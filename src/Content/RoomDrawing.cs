namespace StardewPBR;

// A connected drawing can be part of a larger mural, repeated on Back
// and Buildings, with a few details from a separate row on Front. A hole
// in the stamp contributes no ownership, even when its map tile is solid.
internal sealed record RoomDrawing(Design Model,int Columns,params int[] Tiles)
{
    static RoomDrawing Back(int width,int thickness,int[] stamps,params RoomFold.Point[] sections)
    {
        var drawing=new RoomDrawing(Design.RoomWall,width,stamps);
        drawing.fold=new(()=>new(drawing,thickness,sections));
        return drawing;
    }

    static RoomDrawing Crown(RoomKey origin,int width,int rows,int depth,RoomFold.Riser? riser,params (int X,int Foot)[] plan)
    {
        var stamps=Enumerable.Range(0,width*rows).Select(i=>origin.Tile+i%width+i/width*origin.Columns).ToArray();
        var drawing=new RoomDrawing(Design.RoomWall,width,stamps);
        drawing.fold=new(()=>RoomFold.Trace(drawing,origin,depth,riser,plan));
        return drawing;
    }

    static RoomDrawing Motif(Design id)
    {
        var p=Builder.Room(id)!;
        int columns=p.Width/16;
        var tiles=Enumerable.Range(0,columns*(p.Height/16)).Select(i=>p.Stamp(i%columns,i/columns)).ToArray();
        return new(id,columns,tiles){Mask=p.Motif};
    }

    RoomMotif? Mask {get;init;}
    static readonly RoomDrawing[] Canvas=
    {
        Motif(Design.RoomParlorPalm),
        Back(4,5,new[]{1025,1026,1027,1028,1057,1058,1059,1060,1089,1090,1091,1092},
            new(0,27,48),new(16,11,32),new(27,0,32),new(37,0,32),new(48,11,32),new(64,27,48))
    };
    // The crown turns through two tight bends before its straight
    // middle. A constant section keeps its lower rim level all the way
    // round. Half-pixel stations put the edge between painted centres.
    static readonly RoomDrawing[] Hollow=
    {
        Back(5,5,new[]{1,2,3,4,5,8,9,10,11,12,15,16,17,18,19},
            new(0,17,48),new(2,11.125f,42.125f),new(4,8.5f,39.5f),new(9,3.5f,34.5f),
            new(14,1,32),new(66,1,32),new(71,3.5f,34.5f),new(76,8.5f,39.5f),
            new(78,11.125f,42.125f),new(80,17,48)),
        Motif(Design.RoomWovenJar),Motif(Design.RoomClayJar),Motif(Design.RoomPerch)
    };
    // Six pixels of capping follow the cornice. The two carpet
    // corners turn before the curtains, independently of that cap.
    static readonly RoomDrawing[] Screen=
    {
        Back(12,6,Enumerable.Range(0,12*9).Select(i=>1+i%12+i/12*20).ToArray(),
            new(0,42,131),new(32,10,99),new(35,10,96),
            new(48,9.5f,96),new(49,9.25f,96),new(58,0,96),
            new(134,0,96),new(143,9.25f,96),new(144,9.5f,96),
            new(157,10,96),new(160,10,99),new(192,42,131)),
        Motif(Design.RoomProjector),Motif(Design.RoomFilmReel)
    };
    static readonly RoomDrawing[] Relief={
        Crown(new("masterycavetilesheet",15,32),11,6,6,null,
            (0,96),(16,80),(32,80),(48,64),(128,64),(144,80),(160,80),(175,95)),
        Motif(Design.RoomStoneLectern),Motif(Design.RoomParchment)
    };
    static readonly RoomDrawing[] Monitors={
        Crown(new("qinutroom_tilesheet",14,0),14,5,4,null,
            (17,80),(32,65),(74,65),(86,53),(147,53),(159,65),(209,65),(224,80)),
        Motif(Design.RoomConsoleDesk)
    };
    static readonly RoomDrawing[] Stage={
        Crown(new("mermaid_house_tiles",9,0),9,7,4,new(96,112),(11,80),(30,61),(114,61),(133,80))
    };
    // The window header repeats one strip on the walkable layer.
    // Both copies have the same height and therefore share a panel.
    static RoomDrawing[] PressureHull()
    {
        static int[] Region(int first,int width,int rows)=>
            Enumerable.Range(0,width*rows).Select(i=>first+i%width+24*(i/width)).ToArray();
        var source=new RoomKey("submarine_tilesheet",24,5);
        var band=Region(5,18,5);
        band[3]=9;
        var window=new RoomDrawing(Design.RoomWall,18,band);
        window.fold=new(()=>RoomFold.Trace(window,source,3,null,
            (0,80),(16,80),(27,69),(261,69),(272,80),(288,80)));
        var arch=Region(48,5,8);
        for(int i=0;i<4;i++)arch[i*5]=-1;
        var cabin=new RoomDrawing(Design.RoomWall,5,arch);
        cabin.fold=new(()=>RoomFold.Trace(cabin,source,3,null,new RoomFold.Rail(78,80,68),(1,128),(16,128),(28,116),(80,116)));

        // The four edges of the open hatch are a single floor frame.
        // Leave the center free for the native water and its animation.
        var rim=Region(151,14,7);
        for(int row=1;row<6;row++)Array.Fill(rim,-1,14*row+1,12);
        return new[]{window,cabin,new RoomDrawing(Design.None,14,rim),Motif(Design.RoomSwitchboard)};
    }
    static readonly RoomDrawing[] Hull=PressureHull();
    static readonly RoomDrawing[] Damaged={Motif(Design.RoomDamagedDisplay)};
    static readonly RoomDrawing[] Lobby={Motif(Design.RoomPrizeMachine),Motif(Design.RoomLounge)};
    static readonly RoomDrawing[] Glasshouse={Motif(Design.RoomCitrus),Motif(Design.RoomTeaTree),Motif(Design.RoomWallFountain)};
    static readonly RoomDrawing[] Study={Motif(Design.RoomUprightPiano)};
    static readonly RoomDrawing[] Prints={Motif(Design.RoomPrintBaths),Motif(Design.RoomEnlarger)};
    static readonly RoomDrawing[] Wharf={Motif(Design.RoomTicketMachine)};
    static readonly RoomDrawing[] Bamboo={Motif(Design.RoomWindowLadder),Motif(Design.RoomReedJar),Motif(Design.RoomOchreJar)};
    internal static RoomDrawing[]? For(string sheet,int columns)=>(sheet,columns) switch {
        ("towninterior",32)=>Canvas,
        ("carolinegreenhousetiles",8)=>Glasshouse,
        ("elliotthousetiles",4)=>Study,
        ("jojaruins_tilesheet",16)=>Damaged,
        ("submarine_tilesheet",24)=>Hull,
        ("qinutroom_tilesheet",14)=>Monitors,
        ("masterycavetilesheet",15)=>Relief,
        ("mermaid_house_tiles",9)=>Stage,
        ("boattunneltiles",10)=>Wharf,
        ("darkroom_tiles",7)=>Prints,
        ("movietheater_tilesheet",16)=>Lobby,
        ("movietheaterscreen_tilesheet",20)=>Screen,
        ("leotreehouse_tilesheet",7)=>Hollow,
        ("island_hut_tilesheet",16)=>Bamboo,
        ("island_fieldoffice_tilesheet",FieldOfficeArt.Columns)=>FieldOfficeArt.Drawings,
        _=>null
    };

    Lazy<RoomFold>? fold;
    internal RoomFold? Fold=>fold?.Value;
    internal readonly int Anchor=Array.FindIndex(Tiles,i=>i>=0);
    internal int Rows=>Tiles.Length/Columns;
    internal bool Contains(int u,int v,int tile)=>(uint)u<Columns && (uint)v<Rows &&
        tile>=0 && Tiles[v*Columns+u]==(Mask?.Stamp(tile)??tile);

    internal bool Complete(Func<int,int,int,bool> present)
    {
        for(int i=0;i<Tiles.Length;i++)
            if(Tiles[i]>=0 && !present(i%Columns,i/Columns,Tiles[i]))return false;
        return true;
    }
}
