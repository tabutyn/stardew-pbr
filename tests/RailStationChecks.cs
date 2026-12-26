namespace StardewPBR;

internal static class RailStationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Roof(int x,int y)=>(x,y) switch
        {
            (33,37)=>1105,(50,37)=>1107,(33,39)=>1155,(50,39)=>1157,_=>-1
        };
        int Wall(int x,int y)=>(x,y) switch{(33,42)=>1175,(50,42)=>1178,_=>-1};
        check(RailStationArt.Native(Roof,Wall) &&
            !RailStationArt.Native((x,y)=>x==50?-1:Roof(x,y),Wall) &&
            RailStationArt.Sheet(@"Maps\winter_outdoorsTileSheet",25) &&
            !RailStationArt.Sheet("Maps/spring_outdoorsTileSheet2",25),
            "the station uses both native platform ends, the full awning and the seasonal atlas");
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
