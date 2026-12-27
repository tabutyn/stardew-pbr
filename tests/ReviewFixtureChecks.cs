using System.Numerics;

namespace StardewPBR;

internal static class ReviewFixtureChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static Structure Shape(Design d,int width,int height)=>
            Builder.Make(d,width,height,Builder.Shell(d).Depth);
        var mill=Shape(Design.Mill,64,128);
        check(Enumerable.Range(71,4).All(y=>mill.Hit(20,y,out _,out var n) && n==Vector3.UnitZ) &&
            mill.Hit(20,76,out _,out var lower) && lower==Vector3.UnitY &&
            mill.Hit(20,68,out _,out var upper) && upper==Vector3.UnitY,
            "the marked mill course is a horizontal shelf between two flat fronts");
        var hutch=Shape(Design.Hutch,112,112);
        check(hutch.Hit(9,56,out _,out var bevel) && bevel.X<-.7f && bevel.Y>.7f &&
            hutch.Hit(56,50,out _,out var face) && face==Vector3.UnitY,
            "the Hutch turns on a diagonal course below the clean upright center plaque");
        check(hutch.Hit(56,40,out var terrace,out var roof) && terrace==46 && roof==Vector3.UnitZ &&
            hutch.Hit(36,53,out _,out var brick) && brick==Vector3.UnitY &&
            hutch.Hit(3,42,out var ornament,out _) && ornament>50,
            "Hutch roof, stone face and tall side finial follow their painted row breaks");
        check(mill.Hit(41,102,out _,out var lip) && lip.X>.3f && lip.Y>.8f &&
            mill.Hit(55,113,out var band,out _) && band>13,
            "mill chute narrows into the bin and its front band stays clear of the floor");
        var cabin=Shape(Design.StoneCabin,80,111);
        check(cabin.Hit(64,14,out _,out var flue) && flue==Vector3.UnitY &&
            cabin.Hit(65,13,out var lipZ,out var cap) && cap.Z>.89f && cap.Y>.44f &&
            lipZ<77 && cabin.Hit(65,12,out var topZ,out _) && topZ==77,
            "the stone cabin bevel keeps the cap edge on row thirteen and the wall on fourteen");
        var stable=Shape(Design.Stable,64,96);
        check(stable.Hit(15,62,out _,out var back) && back==Vector3.UnitY &&
            stable.Hit(15,72,out var hay,out var end) && hay<10 && end==Vector3.UnitY &&
            stable.Hit(58,55,out var beam,out _) && beam==40.5f,
            "the stable keeps the wall off the hay roll and brings the front posts to the eave");
        check(stable.Hit(54,88,out var braceZ,out var brace) && brace==Vector3.UnitY &&
            braceZ==7.5f && stable.Hit(54,85,out _,out var diagonal) && diagonal.X<-.7f && diagonal.Z>.7f &&
            new[]{4,60}.All(x=>stable.BlocksColumn(x,31,5,5)),
            "the diagonal brace meets the front corner and both posts cast on the first row");
        check(stable.Hit(15,72,out var rollZ,out _) && rollZ>8 &&
            stable.Hit(11,86,out var straw,out _) && straw==5,
            "hay reaches the marked end and loose straw rises over the painted deck strip");
        var coop=Shape(Design.BigCoop,96,112);
        check(coop.Hit(76,85,out _,out var post) && post==Vector3.UnitY &&
            Enumerable.Range(77,11).All(x=>coop.Hit(x,85,out var hayZ,out var bed) &&
                bed==Vector3.UnitZ && hayZ==8 && coop.BlocksColumn(x,1,14,14)),
            "the big coop timber stops at the outline and the straw shares a single pen floor");
        var house=Shape(Design.House,144,144);
        check(house.Hit(131,105,out var deck,out var deckNormal) && deck==14 && deckNormal==Vector3.UnitZ &&
            !house.BlocksColumn(131,house.RearDepth-25,15,15),
            "the narrow rear landing continues the starter deck at the same height");
        check(mill.BlocksColumn(42,31,26,26) && mill.BlocksColumn(42,25,26,26) &&
            mill.BlocksColumn(42,28,24,24) &&
            !mill.BlocksColumn(42,28,26,27) && !mill.BlocksColumn(42,28,11,17),
            "the mill has two raised rails with a sloping open channel and empty air beneath it");
        check(ArchitecturalRelief.Polished(Design.Greenhouse,0xffdb947a) &&
            !ArchitecturalRelief.Polished(Design.Greenhouse,0xff4a155b) &&
            ArchitecturalRelief.Polished(Design.GoldClock,0xff45abd8) &&
            !ArchitecturalRelief.Polished(Design.GoldClock,0xffe3c7de),
            "cool greenhouse glass and clock brass react separately from timber and enamel");
        var plank=new Cutout(8,32,16,32);
        for(int v=0;v<32;v++)for(int u=0;u<16;u++)plank.Paint(u,v,u<8?0xff685544u:0xffaa9966u);
        var fitted=new PropShape(plank,Proxy.Build(new[]{
            new Sprite(Kind.Furniture,0,0,16,32,32,12,Design.FurnitureSlatChair)})[0]);
        var moved=fitted.Place(11,17);
        var geometric=moved.LocalNormal(18,33);
        var detail=moved.ShadingNormal(18,33,default,geometric);
        check(Vector3.Distance(geometric,detail)>.02f && Math.Abs(detail.Length()-1)<.001f &&
            moved.LocalNormal(18,33)==geometric && moved.ShadingNormal(18,33,default,-Vector3.UnitY)==-Vector3.UnitY,
            "furniture relief travels with placed art without changing physical or hidden faces");
        var bars=Shape(Design.MapHutchBars,16,32);
        var bowl=Shape(Design.MapHutchBowl,16,16);
        check(bars.BlocksColumn(6,1,24,24) && !bars.BlocksColumn(9,1,24,24) &&
            bowl.Column(8,6)==1 && bowl.Column(1,6)==3 && bowl.Column(8,0)==3 && bowl.Column(8,11)==3 && bowl.Column(14,6)==3,
            "Hutch bars cast separately and four raised bowl edges surround a recessed bed");
        var tv=Shape(Design.FurnitureTubeTV,30,44);
        check(tv.Hit(15,37,out _,out var baseFace) && baseFace==Vector3.UnitY &&
            tv.Hit(15,18,out _,out var screen) && screen==Vector3.UnitY &&
            tv.Hit(15,8,out _,out var top) && top==Vector3.UnitZ,
            "the budget TV has a square drawer cabinet, flat screen and horizontal housing");
        var leaf=new byte[16*32];
        for(int row=8;row<=20;row++)foreach(int x in new[]{4,11})leaf[row*16+x]=1;
        foreach(var shape in new[]{Design.PottedFlowerSprigs,Design.PottedRosette})
        {
            var plant=Builder.FitLeafRuns(new(Kind.Prop,0,0,16,32,Design:shape),leaf)!;
            check(plant.Comparison.Hit(4,11,out _,out _) && !plant.Comparison.Hit(7,11,out _,out _) &&
                Enumerable.Range(0,plant.Depth).All(row=>!plant.BlocksColumn(7,row,14,14)) &&
                Enumerable.Range(0,plant.Depth).Any(row=>plant.BlocksColumn(4,row,14,14)),
                $"{shape} preserves gaps between single-pixel leaves in geometry and shadows");
        }
        check(MachinePaint.MetalTexel(Design.DriedSunflowers,15,6,8) &&
            !MachinePaint.MetalTexel(Design.DriedSunflowers,15,6,22),
            "the blue sunflower vessel alone receives the metallic finish");
        var camera=Shape(Design.TripodCamera,16,28);
        check(camera.Hit(6,7,out _,out var panel) && panel==Vector3.UnitY && camera.Hit(8,10,out var center,out var cn) && camera.Hit(4,10,out var edge,out _) &&
            cn==Vector3.UnitY && Math.Abs(center-edge)<.001f,
            "the tripod camera keeps a flush red face across the painted latch");
        var glass=new Cutout(8,128,16,128);
        var mask=new byte[16*128];
        for(int x=0;x<16;x++)
        for(int y=24-x;y<60;y++)
        {
            glass.Paint(x,y,y<32-x?0xff2c72ddu:0xffffae66u);
            mask[y*16+x]=1;
        }
        var corner=Builder.FitGlassRoomFrame(new(Kind.Prop,0,0,16,128,Design:Design.MapGlassLeft),glass,mask)!;
        check(Enumerable.Range(0,16).All(x=>corner.Hit(x,26-x,out var z,out var n) &&
            z==104 && n==Vector3.UnitZ),"the diagonal greenhouse corner carries a level crown");
        var water=new Cutout(16,32,32,32);
        var full=Enumerable.Repeat((byte)1,1024).ToArray();
        var trough=Builder.FitGreenhouseFixture(new(Kind.Prop,0,0,32,32,Design:Design.MapAnimalBasin),water,full)!;
        check(Enumerable.Range(15,6).All(y=>trough.Hit(16,y,out var z,out var n) && z==7.5f && n==Vector3.UnitZ)
            && trough.Hit(16,22,out _,out var front) && front==Vector3.UnitY,
            "the last blue texel is water and the lower row faces the aisle");
        const int w=96,h=112;
        var lamp=new Sprite(Kind.Prop,40,32,16,32,Design:Design.MapHutchLamp);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h),lamp},Array.Empty<Vector2>()){Indoors=true});
        var light=new OrbitLight(scene,default,new Vector3(-200,-200,52));
        var lit=light.Exposure(new Vector3(48,80,0),Vector3.UnitZ,0);
        check(lit.Z>lit.Y && lit.Y>lit.X && lit.X>0 && HutchHardware.Lamps(Design.Hutch).Count()==2,
            "the two tank emitters and the indoor sconces use the blue fixture pass");
    }
}
