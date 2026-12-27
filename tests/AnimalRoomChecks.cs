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
        check(small.Column(48,4)>small.Column(48,10) &&
            deluxeBody.Column(110,4)==small.Column(48,4) &&
            deluxeBody.Column(13,9)==small.Column(13,9) && small.Column(13,9)>small.Column(48,10) &&
            small.Column(11,9)==0 && deluxeBody.SeparateShadowParts,
            "long feed trough keeps the open channel and measured endcap thickness");
        static bool Ink(int tile,int x,int y)=>AnimalRoomArt.TroughInk(tile%4*16+x,tile/4*16+y);
        check(!Ink(29,5,2) && !Ink(29,5,8) && Ink(29,5,9) && Ink(33,5,0) && Ink(33,5,15),
            "Big Barn marker (149,34) stays on the wall above the planks and lower feed boards");
        check(!Ink(28,11,15) && Ink(28,12,13) && Ink(30,3,13) && !Ink(30,4,15) &&
            !Ink(49,1,4) && Ink(50,1,4) && Ink(51,8,2) && !Ink(51,15,4),
            "feed endcaps and brackets leave the exposed wall between them");
        var autoFeed=Builder.Make(Design.MapAnimalTrough,224,32,19,turn:1);
        check(autoFeed.Column(24,4)==15 && deluxeBody.Column(24,4)==8 &&
            autoFeed.Column(32,4)==14 && autoFeed.Column(32,10)==4,
            "automatic feeder rail projects only over the deluxe channel");
        check(new[]{small,deluxeBody,autoFeed}.All(m=>Enumerable.Range(0,m.Width).All(x=>
            Enumerable.Range(0,4).All(y=>m.Column(x,y)==0))),
            "both feed models stay clear of the rear wall and leave a gap for light");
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
