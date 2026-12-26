namespace StardewPBR;

internal static class RailBluffChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Walls(int x,int y)=>(x,y) switch
        {
            (27,35)=>542,(38,35)=>543,(52,35)=>543,(38,30)=>493,_=>-1
        };
        int Ground(int x,int y)=>(x,y) switch
        {
            (24,29)=>736,(25,29)=>737,
            (24 or 25,>=30 and <=34)=>339,_=>-1
        };
        check(RailBluff.Native(Walls,Ground) &&
            !RailBluff.Native((x,y)=>x==38 && y==30?492:Walls(x,y),Ground),
            "railroad wall requires the original long toe, stone course and two-column stair");
        check(RailBluff.Band(38,31,48,false)==RailBluff.Face &&
            RailBluff.Band(24,34,40,false)==RailBluff.Stair &&
            RailBluff.Band(38,37,-1,false)==0 && RailBluff.Band(54,31,493,false)==0,
            "mixed rock remains part of the same course while the path, track and tunnel stay separate");
        check(RailBluff.Height(468,468,574)==60 && RailBluff.Height(574,468,574)==0 &&
            new[]{(468,574),(475,566),(461,575)}.All(bounds=>
                Enumerable.Range(bounds.Item1,bounds.Item2-bounds.Item1).All(y=>
                    RailBluff.Height(y,bounds.Item1,bounds.Item2)>=RailBluff.Height(y+1,bounds.Item1,bounds.Item2) &&
                    RailBluff.Height(y,bounds.Item1,bounds.Item2)-RailBluff.Height(y+1,bounds.Item1,bounds.Item2)<1)),
            "the painted railroad face joins both landings without folding through the camera");
        var terrace=RailBluff.Terrace((x,y)=>y==28 || x==24 || x==53 && y==23);
        check(terrace.Contains((24,23)) && terrace.Contains((51,28)) &&
            !terrace.Contains((53,23)) && !terrace.Contains((51,29)),
            "the rail trail datum reaches its connected shelf without raising the lower yard");
        check(RailBluff.Band(40,24,542,false,true)==RailBluff.Upper &&
            RailBluff.Band(40,26,-1,true,true)==RailBluff.Ledge &&
            RailBluff.Band(40,30,492,false,true)==RailBluff.Face &&
            RailBluff.Band(24,33,-1,false,true)==RailBluff.Stair,
            "the upper rock, middle trail, lower bluff and stair remain separate");
        check(RailBluff.UpperToe(38*16+8)==399 && RailBluff.UpperToe(50*16+8)==383 &&
            RailBluff.UpperToe(50*16+16)==367 && RailBluff.UpperToe(32*16+16)==351 &&
            !RailBluff.NativeUpper((_,_)=>542),
            "the upper toe follows both turns with continuous interpolation and validates native stone");
        check(RailBluff.FenceTile(359) && RailBluff.FenceTile(384) && RailBluff.FenceTile(409) &&
            !RailBluff.FenceTile(377) && !RailBluff.FenceTile(411),
            "railroad rails preserve native bars and gaps without claiming grass or bluff accents");
        check(RailBluff.BoulderTile(0,0,40) && RailBluff.BoulderTile(1,1,57) &&
            !RailBluff.BoulderTile(0,0,41),
            "the summit barrier matches all four native stone tiles");
        check(RailBluff.StairHeight(474)==60 && RailBluff.StairHeight(574)==0 &&
            Math.Abs(RailBluff.StairHeight(524)-30)<.001f,
            "the summit approach attaches to the upper terrace and clears the lower rail yard");
    }
}
