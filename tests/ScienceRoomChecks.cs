namespace StardewPBR;

internal static class ScienceRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {(6,19)=>949,(18,17)=>1005,(23,18)=>975,(28,8)=>632,(20,3)=>772,_=>-1};
        int Front(int x,int y)=>(x,y)==(7,18)?918:-1;
        int Extra(int x,int y)=>(x,y)==(18,14)?1181:-1;
        check(ScienceRoomArt.Native(Wall,Front,Extra) &&
            !ScienceRoomArt.Native(Wall,Front,(_,_)=>-1),
            "the workshop requires native wood counter, lab and upstairs furniture markers");
        check(ScienceRoomArt.FlatExtra(1063) && ScienceRoomArt.FlatExtra(265) &&
            !ScienceRoomArt.FlatExtra(315) && !ScienceRoomArt.FlatExtra(1181),
            "runner, bed rug and stair paint use the floor without consuming nearby fixtures");
        var matte=new bool[128*96];
        ScienceRoomArt.KeepBackdrop(matte,128,96,32,16);
        check(matte[40] && matte[31*128+40] && !matte[32*128+40],
            "cropped room removes the layered wallpaper footprint and retains the floor past the wall");
        var room=Builder.Make(Design.MapScienceWalls,176,64,5);
        var worktop=Builder.Make(Design.MapScienceCounter,64,32,23);
        var lab=Builder.Make(Design.MapScienceLab,96,32,23);
        check(room.Column(19,3)==room.Column(160,3) && room.Column(19,3)>35 &&
            worktop.Column(31,9)==worktop.Column(40,9) && lab.Column(53,9)>lab.Column(76,9),
            "workshop walls join through one plane and laboratory equipment rises above the counter");
        var bed=Builder.Make(Design.MapScienceBed,32,64,30);
        var table=Builder.Make(Design.MapScienceTable,48,48,34);
        check(bed.Column(15,2)>bed.Column(15,16) && bed.Underside(15,16)>4 &&
            table.Underside(20,14)>9 && table.Underside(6,5)==0 && table.SeparateShadowParts,
            "upstairs bed and kitchen table retain the openings between their legs");
    }
}
