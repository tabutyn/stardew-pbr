namespace StardewPBR;

internal static class AnimalRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch{(0,1)=>4,(11,1)=>6,(5,2)=>28,_=>-1};
        int Front(int x,int y)=>(x,y) switch{(0,0)=>0,(11,0)=>2,_=>-1};
        check(AnimalRoomArt.Native(12,10,Wall,Front) &&
            !AnimalRoomArt.Native(12,11,Wall,Front) &&
            !AnimalRoomArt.Native(12,10,Wall,(_,_)=>-1),
            "animal interiors require the authored room perimeter and trough start");
        int[] standard={28,29,29,29,30},deluxe={28,49,50,50,51,30},broken={28,49,48,30};
        check(AnimalRoomArt.TroughEnd(0,standard.Length,i=>standard[i])==4 &&
            AnimalRoomArt.TroughEnd(0,deluxe.Length,i=>deluxe[i])==5 &&
            AnimalRoomArt.TroughEnd(0,broken.Length,i=>broken[i])<0,
            "ordinary and auto-feed troughs stop at the real endcap");
        var small=Builder.Make(Design.MapAnimalTrough,96,32,19);
        var deluxeBody=Builder.Make(Design.MapAnimalTrough,224,32,19);
        check(small.Column(48,2)>small.Column(48,10) &&
            deluxeBody.Column(110,2)==small.Column(48,2) &&
            deluxeBody.Column(3,9)==small.Column(3,9) && deluxeBody.SeparateShadowParts,
            "long feed trough keeps the open channel and measured endcap thickness");
        var basin=Builder.Make(Design.MapAnimalBasin,32,32,15);
        check(basin.Column(15,1)>basin.Column(15,8) &&
            basin.Column(2,8)>basin.Column(15,8) && basin.SeparateShadowParts,
            "basin surface sits below the rim and both sidewalls");
        var pen=Builder.Make(Design.MapAnimalPen,32,32,7);
        check(pen.Underside(16,4)>4 && pen.Underside(4,4)==0 &&
            pen.Column(15,6)==0 && pen.SeparateShadowParts,
            "stall rail blocks light only where the boards and supporting posts are modeled");
    }
}
