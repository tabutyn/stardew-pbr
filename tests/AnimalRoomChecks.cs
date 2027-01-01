namespace StardewPBR;

internal static class AnimalRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int[] shifted={4,16,28,29,29,30,20,28,49,29,51,30};
        check(AnimalRoomArt.TroughEnd(2,shifted.Length,i=>shifted[i])==5 &&
            AnimalRoomArt.TroughEnd(7,shifted.Length,i=>shifted[i])<0,
            "feed troughs can start anywhere and cannot mix incompatible end and rail stamps");
        int[] standard={28,29,29,29,30},deluxe={28,49,50,50,51,30},broken={28,49,48,30};
        check(AnimalRoomArt.TroughEnd(0,standard.Length,i=>standard[i])==4 &&
            AnimalRoomArt.TroughEnd(0,deluxe.Length,i=>deluxe[i])==5 &&
            AnimalRoomArt.TroughEnd(0,broken.Length,i=>broken[i])<0,
            "ordinary and auto-feed troughs stop at the real endcap");
        static Structure Fixture(Design design,int width,int height)=>
            Builder.Make(design,width,height,Designs.Depth(design,width,height,0));
        var small=Fixture(Design.MapAnimalTrough,96,32);
        var large=Fixture(Design.MapAnimalTrough,160,32);
        var deluxeBody=Fixture(Design.MapAnimalAutoTrough,224,32);
        check(small.Column(48,1)==7 && small.Column(48,8)==1 &&
            deluxeBody.Column(110,1)>small.Column(48,1) && deluxeBody.SeparateShadowParts &&
            small.Column(12,0)==6 && small.Column(11,0)==0,
            "feed boards have a short rear lip and only automatic feeders have the elevated rail");
        // Big Barn. The three saved locations were measured in world X,Y,Z.
        // The rear wall projects to y=32..39 here. No feeder face may own it.
        check(!AnimalRoomArt.TroughInk(6,7*16+1) && !AnimalRoomArt.TroughInk(16+6,7*16+7) &&
            AnimalRoomArt.TroughInk(16+6,7*16+9) && AnimalRoomArt.TroughInk(16+6,8*16) &&
            !large.Hit(6,1,out _,out _) && large.Column(6,0)==0,
            "Big Barn wall boards above the bucket retain their wall normals and no phantom protrusion");
        check(large.Hit(87,19,out float z,out var n) && z<=1 && n.Z>.99f &&
            Enumerable.Range(16,128).All(x=>large.Column(x,15)<1 && large.Column(x,14)<=1),
            "Big Barn feeding bay has a horizontal plank bed and no raised front across the aisle");
        check(AnimalRoomArt.EndPiece(34)==Design.MapAnimalFeed && AnimalRoomArt.EndPiece(41)==Design.MapAnimalBale &&
            AnimalRoomArt.EndPiece(32)==Design.MapAnimalRoll && AnimalRoomArt.EndPiece(40)==Design.MapAnimalHopper,
            "the four painted feed end tiles distinguish the logs, bale, roll and bucket");
        var logs=Fixture(AnimalRoomArt.EndPiece(34),16,16);
        check(logs.Hit(10,8,out float logZ,out _) && logZ>3 && logZ<4 &&
            new[]{6,10,14}.All(x=>logs.Column(x,8)>3 && logs.Column(x-2,8)<logs.Column(x,8) &&
                logs.Column(x+1,8)<logs.Column(x,8)) && logs.Column(10,1)>0 && logs.Column(14,1)==0,
            "the three Big Barn logs have separate rounded crowns, staggered ends and shadow columns");
        static bool Ink(int tile,int x,int y)=>AnimalRoomArt.TroughInk(tile%4*16+x,tile/4*16+y);
        check(!Ink(29,5,2) && !Ink(29,5,8) && Ink(29,5,9) && Ink(33,5,0) && Ink(33,5,15),
            "Big Barn marker (149,34) stays on the wall above the planks and lower feed boards");
        check(!Ink(28,11,15) && Ink(28,12,13) && Ink(30,3,13) && !Ink(30,4,15) &&
            !Ink(49,1,4) && Ink(50,1,4) && Ink(51,8,2) && !Ink(51,15,4),
            "feed endcaps and brackets leave the exposed wall between them");
        check(deluxeBody.Column(24,1)==14 && deluxeBody.Column(32,1)==13 &&
            deluxeBody.Column(32,10)==1 && small.Column(24,1)==7,
            "only the deluxe brackets rise above the rear boards and the open feed bed");
        var basin=Builder.Make(Design.MapAnimalBasin,32,32,15);
        check(basin.Column(15,1)>basin.Column(15,8) &&
            basin.Column(2,8)>basin.Column(15,8) && basin.SeparateShadowParts,
            "basin surface sits below the rim and both sidewalls");
        var pen=Builder.Make(Design.MapAnimalPen,32,32,Builder.Shell(Design.MapAnimalPen).Depth);
        check(pen.Column(16,0)==16 && pen.Column(15,8)==0 && pen.SeparateShadowParts &&
            Enumerable.Range(0,16).All(d=>pen.Column(1,d)==pen.Column(30,d)) &&
            pen.Column(1,3)==16 && pen.Column(1,5)==14.5f && pen.Column(1,8)==12,
            "the pen rails turn at mid-run and meet both short end posts");
        int Area(Structure mesh)=>Enumerable.Range(0,mesh.Width*mesh.Height)
            .Count(i=>mesh.Hit(i%mesh.Width,i/mesh.Width,out _,out _));
        var brace=Fixture(Design.MapAnimalTools,16,32);
        var support=Fixture(Design.MapAnimalBeam,16,48);
        var wood=Fixture(Design.MapAnimalWood,16,32);
        check(Area(brace)==308 && Area(support)==570 && Area(wood)==267 &&
            !brace.Hit(8,28,out _,out _) && !brace.Hit(6,5,out _,out _) &&
            !support.Hit(2,38,out _,out _) && support.Hit(2,27,out _,out _) &&
            !wood.Hit(6,31,out _,out _),
            "the crossed poles, notched post and staggered log feet preserve their openings and omit floor shadows");
        check(Builder.Room(Design.MapAnimalTools)!.FloorMark is { } shadow &&
            !shadow(239,0xff0e335a) && shadow(252,0xff0e335a),
            "brown paint higher on the timber belongs to the wood even when its shade also occurs on the floor");
        check(new[]{3,8,13}.All(x=>wood.Hit(x,24,out var high,out var n) && high==7.25f &&
            n==System.Numerics.Vector3.UnitY && wood.Hit(x,29,out var low,out _) && Math.Abs(low-(x==8?2.25f:2.5f))<.001f) &&
            wood.Column(8,2)>9 && wood.Column(3,2)==0 && wood.SeparateShadowParts,
            "both log courses have full-size round ends and the central bark reaches row eleven");
        check(pen.Hit(16,14,out _,out var rear) && rear==System.Numerics.Vector3.UnitY &&
            pen.Hit(1,18,out _,out var side) && side==System.Numerics.Vector3.UnitZ &&
            pen.Hit(1,21,out _,out var post) && post==rear,
            "the horizontal cap meets the upright post at the painted break");
        var barrel=Builder.Make(Design.MapAnimalBarrel,16,32,13);
        check(Enumerable.Range(4,8).All(x=>barrel.Hit(x,7,out var lid,out var n) && lid==19 && n==System.Numerics.Vector3.UnitZ),
            "the livestock barrel lid is one flat disk across the planks");
        var pail=Fixture(Design.MapAnimalBucket,16,16);
        check(pail.Column(7,5)==5.75f && pail.Column(7,1)==7 &&
            Builder.Stamps[new("cooptiles",4,57)].Single().Id==Design.MapAnimalBucket &&
            Builder.Stamps[new("cooptiles",4,71)].Single().Stamp(0,1)==75 &&
            Builder.StrawShadow(0xff0e335a) && Builder.StrawShadow(0xff054778) &&
            !Builder.StrawShadow(0xff240d4b),
            "the pail exposes water below the rolled rim and both fittings leave their shadow on the planks");
    }
}
