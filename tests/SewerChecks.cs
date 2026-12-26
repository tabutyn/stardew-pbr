namespace StardewPBR;

internal static class SewerChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch{(7,20)=>86,(8,20)=>87,(3,16)=>76,(16,10)=>21,_=>-1};
        check(SewerArt.Native(Wall) && !SewerArt.Native((x,y)=>x==7?-1:Wall(x,y)) &&
            SewerArt.Sheet(@"Maps\SewerTiles") && !SewerArt.Sheet("Maps/sewer_floor"),
            "the authored sewer fixtures identify the matching native map and eight-column atlas");
        check(SewerArt.Channel(64) && SewerArt.Channel(59) && !SewerArt.Channel(34) &&
            SewerArt.WaterInk(6,188,0,255) && SewerArt.WaterInk(2,99,44,255) &&
            !SewerArt.WaterInk(68,119,137,255) && !SewerArt.WaterInk(6,188,0,0),
            "sewer liquid and masonry stay separate even on the same mixed border tile");
        check(SewerArt.Tile(Design.MapSewerGrate,1,1,46) && !SewerArt.Tile(Design.MapSewerGrate,1,1,47) &&
            SewerArt.Tile(Design.MapSewerIdol,0,1,86) && !SewerArt.Ink(Design.MapSewerGrate,88,88,0,0,0),
            "the visible grate ring and shrine occupy their own atlas blocks with open dark cutouts");

        var grate=Builder.Make(Design.MapSewerGrate,32,32,17);
        const int width=64,height=64;
        var openings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        grate.Stamp(1,16,40,0,width,height,new byte[width*height],new int[width*height],openings:openings);
        int barRow=34*width;
        check(openings.TryGetValue(barRow+32,out var center) && center.Gap.Contains(12) &&
            !openings.ContainsKey(barRow+29),
            "light passes through the gap between the grate bars while the bars cast shadows");
        var arch=Builder.Make(Design.MapSewerArch,48,64,18);
        check(arch.Underside(24,8)>35 && arch.Underside(6,8)==0,
            "the sewer arch leaves its center open below the cap and seats both piers on the floor");
    }
}
