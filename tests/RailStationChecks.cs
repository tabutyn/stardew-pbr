namespace StardewPBR;

internal static class RailStationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Roof(int x,int y)=>(x,y) switch
        {
            (2,1)=>1105,(19,1)=>1107,(2,3)=>1155,(19,3)=>1157,_=>-1
        };
        int Wall(int x,int y)=>(x,y) switch{(2,6)=>1175,(19,6)=>1178,_=>-1};
        check(RailStationArt.Platform(2,1,Roof,Wall) &&
            !RailStationArt.Platform(2,1,(x,y)=>x==19?-1:Roof(x,y),Wall) &&
            !RailStationArt.Platform(1,1,Roof,Wall) &&
            RailStationArt.Sheet(@"Maps\winter_outdoorsTileSheet",25) &&
            !RailStationArt.Sheet("Maps/spring_outdoorsTileSheet2",25),
            "the station uses both native platform ends, the full awning and the seasonal atlas");
        check(RailStationArt.Crate(1180,1205) && RailStationArt.Crate(1181,1205) &&
            !RailStationArt.Crate(1181,1204) && !RailStationArt.Crate(1179,1205),
            "freestanding and sheltered crate variants require matching bodies");
        check(Enumerable.Range(0,16).Where(y=>y<8 || y>=11).All(y=>
            RailStationArt.Ink(Design.MapStationCanopy,5*16,47*16+y,0,0,0)!=RailStationArt.CrateInk(1180,y)),
            "the roof and crate share a frame with disjoint opaque pixels");
        check(RailStationArt.Tile(Design.MapStationCanopy,3,3,1179) &&
            !RailStationArt.Tile(Design.MapStationCanopy,5,3,1179) &&
            RailStationArt.Tile(Design.MapStationCanopy,17,5,1178) &&
            !RailStationArt.Tile(Design.MapStationCanopy,16,5,1178) &&
            RailStationArt.Ink(Design.MapStationBench,0,0,143,87,45) &&
            !RailStationArt.Ink(Design.MapStationBench,0,0,132,94,52),
            "platform supports, seat wood and the exposed stone planks have distinct paint");
        var platform=new Proxy(new Sprite(Kind.Prop,528,592,288,96) {Design=Design.MapStationCanopy},
            Form.Box,688,61);
        var seed=new System.Numerics.Vector2(528,592);
        check(RailStationArt.Paint(platform,new(647,680,2),new(0,-1,0),0,seed).Y>=677 &&
            RailStationArt.Paint(platform,new(647,660,46),new(0,0,-1),0,seed).Y<632,
            "exposed deck edges and the awning underside sample their own native materials");
        var deck=RailStationArt.Paint(platform,new(713,662,3),System.Numerics.Vector3.UnitZ,0,seed);
        check(deck.X==713 && deck.Y is >650 and <671,
            "the platform keeps the stone courses from the matching bay instead of repeating one edge");
        check(RailStationArt.Tile(Design.MapRailWestArch,1,4,527) &&
            RailStationArt.Tile(Design.MapRailEastArch,2,4,748) &&
            !RailStationArt.Tile(Design.MapRailWestArch,2,4,528) &&
            RailStationArt.Ink(Design.MapRailWestArch,0,0,146,108,68) &&
            !RailStationArt.Ink(Design.MapRailWestArch,0,0,89,73,9),
            "tunnel brickwork excludes the rock surround and the underlying sleepers");
        int ArchRoof(int x,int y)=>(x,y) switch {(8,1)=>427,(8,5)=>527,(16,1)=>648,(16,5)=>748,_=>-1};
        int ArchWall(int x,int y)=>(x,y) switch {(9,4)=>503,(15,4)=>722,_=>-1};
        check(RailStationArt.Arches(22,10,ArchRoof,ArchWall).SequenceEqual(new RailStationArt.Arch[]{
            new(7,1,Design.MapRailWestArch),new(14,1,Design.MapRailEastArch)}) &&
            !RailStationArt.Arches(22,10,ArchRoof,(_,_)=>-1).Any(),
            "both vault orientations move with the native wall and roof, and require both layers");
        var west=Builder.Make(Design.MapRailWestArch,64,112,60);
        var east=Builder.Make(Design.MapRailEastArch,64,112,60);
        check(west.Hit(24,65,out _,out _) && east.Hit(39,65,out _,out _) &&
            !west.Hit(44,90,out _,out _) && !east.Hit(19,90,out _,out _),
            "paired rail arches put their near jambs on opposite sides of the track");
        foreach(var arch in new[]{west,east})
        {
            check(arch.Underside(32,27)>50 && arch.Column(32,27)>58 &&
                Enumerable.Range(0,64).All(x=>Enumerable.Range(12,32).All(y=>!arch.BlocksColumn(x,y,0,30))),
                "sunlight meets the vaulted roof and the rail corridor stays clear along X");
            check(arch.BlocksColumn(arch==west?20:43,51,0,5) &&
                arch.BlocksColumn(arch==west?43:20,6,0,5),
                "the near and far brick piers reach the valley floor");
        }
        var seal=Builder.Make(Design.MapRailSeal,16,32,10);
        check(RailStationArt.Tile(Design.MapRailSeal,0,0,262) &&
            RailStationArt.Tile(Design.MapRailSeal,0,1,287) &&
            !RailStationArt.Tile(Design.MapRailSeal,0,1,460) &&
            seal.Column(8,5)>seal.Column(2,5) && seal.Hit(7,1,out _,out _),
            "the green passage seal has a raised peak and cannot claim the open passage floor");
        var roof=Builder.Make(Design.MapStationCanopy,288,96,61);
        const int w=320,h=112,left=8,front=100;
        var blocking=new byte[w*h];
        var gaps=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        roof.Stamp(5,left,front,0,w,h,blocking,new int[blocking.Length],openings:gaps);
        int open=(front-15)*w+left+80,post=(front-15)*w+left+57;
        check(blocking[open]>=40 && gaps.TryGetValue(open,out var gap) &&
              gap.Gap.Contains(12) && !gap.Gap.Contains(1) && !gap.Gap.Contains(45) &&
              !gaps.ContainsKey(post),
            "the platform receives shadows from its roof and posts while rays cross the open bays");
        var bench=Builder.Make(Design.MapStationBench,48,20,8);
        check(bench.Underside(3,4) is >=3 and <4 && bench.Underside(24,4) is >=9 and <10 &&
            bench.Column(24,4)>bench.Underside(24,4),
            "bench legs meet the raised deck and leave the middle underneath clear");
    }
}
