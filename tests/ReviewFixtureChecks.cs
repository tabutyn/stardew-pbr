using System.Numerics;

namespace StardewPBR;

internal static class ReviewFixtureChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static Structure Shape(Design d,int width,int height)=>
            Builder.Make(d,width,height,Builder.Shell(d).Depth);
        // Counts are the opaque areas measured from the unscaled
        // game frames. Check actual solids before SpriteSkin can fill gaps.
        foreach(var (d,width,height,area) in new[]{
            (Design.SodaCabinet,16,31,494),(Design.MineCrate,16,19,300),(Design.MineCrate,16,23,346),
            (Design.SandCrate,16,19,300),(Design.MineBarrel,16,27,392),(Design.SandBarrel,16,27,392),
            (Design.PreservesJar,16,26,350),(Design.StumpFireBowl,14,24,308),(Design.BarrelFireBowl,16,25,342),
            (Design.GoldFireBowl,14,24,258),(Design.SlimePress,16,31,386),(Design.Cask,16,28,408),
            (Design.StorageBarrel,15,30,342),(Design.LeverCrate,15,26,294),(Design.BoxedCactus,16,32,288),
            (Design.JunimoCabinet,16,32,500),(Design.PrairieCabinet,16,32,496),
            (Design.AlienScarecrow,14,29,254),(Design.SnowScarecrow,16,31,276)})
        {
            var solid=Shape(d,width,height);
            check(Enumerable.Range(0,width*height).Count(i=>solid.Hit(i%width,i/width,out _,out _))==area,
                $"the {width} by {height} {d} solid projects the measured area before fitting");
        }
        var ice=Shape(Design.IceCrate,16,19);
        var sand=Shape(Design.SandCrate,16,19);
        var moss=Shape(Design.MineCrate,16,23);
        check(ice.Hit(6,10,out var iceZ,out var iceN) && iceN==Vector3.UnitZ && iceZ==8 &&
            ice.Hit(6,11,out _,out var lipN) && lipN==Vector3.UnitY &&
            ice.Hit(6,12,out _,out var frontN) && frontN==Vector3.UnitY &&
            sand.Column(9,10)==8 && sand.Hit(9,10,out _,out var sandN) && sandN==Vector3.UnitZ &&
            Enumerable.Range(0,11).All(row=>moss.Hit(7,12+row,out _,out var n) && n==Vector3.UnitY),
            "the ice and sand lids cover their last painted rows and the mossy box has one flat front");
        var recycle=Shape(Design.RecyclingMachine,14,24);
        check(recycle.Hit(6,3,out _,out var recycleTop) && recycleTop==Vector3.UnitZ &&
            recycle.Hit(6,12,out _,out var recycleFront) && recycleFront==Vector3.UnitY &&
            recycle.WorldFaces.Any(f=>f.Normal.Y>.4f && f.Normal.Z>.6f) &&
            recycle.WorldFaces.Any(f=>f.Normal.Y>.4f && f.Normal.Z<-.6f),
            "recycler rolls into both edges while keeping the top and door planar");
        var station=Shape(Design.Workbench,16,27);
        check(station.Hit(7,8,out var shelf,out var shelfN) && shelf==11.25f && shelfN==Vector3.UnitZ &&
            station.Hit(7,6,out _,out var backN) && backN==Vector3.UnitY &&
            station.Column(10,7)>station.Column(6,7)+1,
            "the workbench stands its tool board behind a shelf and raises the hammer above the worktop");
        var chipper=Shape(Design.WoodChipper,16,31);
        check(chipper.Column(8,5)<16 && chipper.Column(1,5)>19 && chipper.Column(14,5)>19 &&
            chipper.WorldFaces.Any(f=>f.Normal.X>.6f && f.Normal.Z>.3f) &&
            chipper.WorldFaces.Any(f=>f.Normal.X<-.6f && f.Normal.Z>.3f),
            "the wide chute slopes inward toward an uncapped throat on both sides");
        var phone=Shape(Design.Telephone,16,27);
        var crystal=Shape(Design.Crystalarium,16,26);
        var jukebox=Shape(Design.MiniJukebox,16,32);
        check(phone.Column(7,3)>18 && phone.Column(7,5)<17 && phone.Hit(7,17,out _,out var facade) && facade==Vector3.UnitY &&
            phone.Hit(1,13,out _,out var phoneTable) && phoneTable==Vector3.UnitZ &&
            crystal.Column(0,4)>14 && crystal.Column(3,5)>crystal.Column(8,5)+1 &&
            jukebox.Column(7,5)>jukebox.Column(0,5)+2 && jukebox.Column(7,9)>12,
            "the receiver sits above a flat cabinet, the crystal lid clears its case and the jukebox selector projects");
        var shed=Shape(Design.BigShed,112,127);
        check(shed.Hit(7,76,out _,out var west) && west.Z>.6f && west.X<-.6f &&
            shed.Hit(103,74,out _,out var east) && east.Z>.6f && east.X>.6f,
            "both marked Big Shed corners sit on the roof pitch above the wall");
        var tub=Shape(Design.SandBarrel,16,27);
        check(tub.Hit(8,11,out float lid,out var flat) && flat==Vector3.UnitZ && lid==15 &&
            tub.Hit(8,12,out _,out var stave) && stave.Y>.95f,
            "the sand lid reaches the last painted row and turns down at the front");
        var king=Shape(Design.PrairieCabinet,16,32);
        check(Enumerable.Range(16,5).All(y=>king.Hit(7,y,out float z,out var n) && z==11 && n==Vector3.UnitZ)
            && king.Radius.Y*2<=9 && king.BlocksColumn(7,12,10,10) && !king.BlocksColumn(7,12,14,14),
            "the arcade shelf is level and projects in front of the thin monitor case");
        var barrel=Shape(Design.BarrelFireBowl,16,25);
        var stump=Shape(Design.StumpFireBowl,14,24);
        check(barrel.BlocksColumn(0,7,7,7) && !barrel.BlocksColumn(0,7,3,3) &&
            !barrel.BlocksColumn(0,7,11,11) && stump.Column(0,0)==0 &&
            stump.Column(0,7)>stump.Column(7,7)+1,
            "a projecting barrel hoop and round stump opening replace square plinths");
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
        check(mill.Hit(41,102,out _,out var lip) && lip.X<-.7f && lip.Y>.7f &&
            mill.Hit(55,113,out var band,out _) && band>13,
            "mill chute projects toward the camera and its front band stays clear of the floor");
        var smallCoop=Shape(Design.Coop,96,109);
        check(smallCoop.Hit(81,65,out var rim,out _) && rim==13 &&
            smallCoop.Hit(82,63,out var bucket,out var pailTop) && bucket==11 && pailTop==Vector3.UnitZ &&
            smallCoop.Column(76,13)>12 && smallCoop.Column(82,13)==11 &&
            smallCoop.Hit(3,72,out _,out var eave) && eave.Z>.6f,
            "the small coop has a seated pail with a raised rim, a flat interior and a low left eave");
        check(Enumerable.Range(10,28).All(x=>mill.Hit(x,59,out _,out var n) && Math.Abs(n.X)<.001f) &&
            Enumerable.Range(38,36).All(x=>hutch.Hit(x,64,out var z,out var n) && n==Vector3.UnitY && Math.Abs(z-45.5f)<.001f),
            "the mill boards share one face and the hutch emblem is flush with the flanking stone");
        check(new[]{4,107}.All(x=>shed.Hit(x,80,out _,out var n) && n.Y>.65f),
            "both pairs of ochre shed corner pixels are fascia below the red roof");
        var cabin=Shape(Design.StoneCabin,80,111);
        check(cabin.Hit(64,14,out _,out var flue) && flue==Vector3.UnitY &&
            cabin.Hit(65,13,out var lipZ,out var cap) && cap.Z>.89f && cap.Y>.44f &&
            lipZ<77 && cabin.Hit(65,12,out var topZ,out _) && topZ==77,
            "the stone cabin bevel keeps the cap edge on row thirteen and the wall on fourteen");
        var stable=Shape(Design.Stable,64,96);
        check(new[]{1,8,56,62}.All(x=>stable.Hit(x,78,out var z,out var n) && n==Vector3.UnitY && z==17.5f),
            "the stable bindings project in front of the deck on both sides of each post");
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
        check(Enumerable.Range(49,80).All(y=>house.Hit(138,y,out float level,out var n) &&
            level==14 && n==Vector3.UnitZ) && house.Hit(131,53,out var rearBoard,out _) &&
            rearBoard==14 && house.Hit(138,130,out _,out var fascia) &&
            fascia==Vector3.UnitY,"the outside run of porch boards stays flush all the way back");
        check(house.WorldFaces.Where(f=>f.Normal==Vector3.UnitY && f.A.Z>38 &&
            f.A.X>=4 && f.A.X<=45 && f.A.Z<40).Select(f=>f.A).Distinct().Count()>=9 &&
            house.Hit(34,86,out float woodZ,out var endGrain) && woodZ>37 && endGrain==Vector3.UnitY &&
            house.Hit(127,99,out float returnZ,out _) && returnZ==26,
            "staggered log ends and the short rail return cover the marked starter house pixels");
        check(house.Hit(131,105,out var rail,out var railNormal) && rail==26 && railNormal==Vector3.UnitZ &&
            house.BlocksColumn(131,house.RearDepth-17,15,25) && !house.BlocksColumn(131,house.RearDepth-25,15,15),
            "the starter rail continues over the marked landing and stops at the painted rear edge");
        check(Enumerable.Range(1,5).All(i=>
            mill.BlocksColumn(42+i,24+i,23,23) && !mill.BlocksColumn(42+i,24+i,24,25) &&
            !mill.BlocksColumn(42+i,24+i,12,20) && mill.BlocksColumn(40+i,26+i,24,24) &&
            mill.BlocksColumn(44+i,22+i,24,24)) &&
            !mill.BlocksColumn(49,31,23,24),
            "both rails and open bed leave the bevel along +X,+Y with air underneath and a short outlet");
        check(house.Hit(130,125,out var endZ,out var board) && board==Vector3.UnitY && endZ>14 &&
            house.Hit(130,111,out var landing,out _) && MathF.Abs(landing-26)<.001f,
            "the starter porch has a vertical rail end meeting its level top");
        check(new[]{3,108}.All(x=>hutch.Hit(x,32,out float z,out var n) && z>50 && z<57 && n==Vector3.UnitY) &&
            new[]{12,99}.All(x=>hutch.Hit(x,50,out float cap,out var low) && cap==50 && low==Vector3.UnitZ &&
                hutch.Hit(x,47,out float terraceZ,out _) && terraceZ==46) &&
            hutch.Column(15,60)==50 && hutch.Column(16,60)==57 && hutch.Column(96,60)==50 && hutch.Column(95,60)==57,
            "the low crown follows both returns, steps up vertically at the merlons and clears the roof");
        check(stable.Hit(31,40,out var wallZ,out var wall) && wallZ<30 && wall==Vector3.UnitY &&
            Shape(Design.BigShed,112,127).Hit(87,6,out float chimney,out var flueFront) &&
            flueFront==Vector3.UnitY && chimney>87,
            "the stable eave clears the back wall and the large shed chimney turns down under its rim");
        var small=Shape(Design.Coop,96,109);
        check(Enumerable.Range(61,3).All(x=>small.Hit(x,80,out float z,out var n) && z==5 && n==Vector3.UnitZ),
            "small coop straw lies beneath the last three overhanging roof columns");
        check(ArchitecturalRelief.Polished(Design.Greenhouse,0xffdb947a) &&
            !ArchitecturalRelief.Polished(Design.Greenhouse,0xff4a155b) &&
            ArchitecturalRelief.Polished(Design.GoldClock,0xff45abd8) &&
            !ArchitecturalRelief.Polished(Design.GoldClock,0xffe3c7de),
            "cool greenhouse glass and clock brass react separately from timber and enamel");
        check(ArchitecturalRelief.Polished(Design.MapGlassRear,0xffffe39e) &&
            !ArchitecturalRelief.Polished(Design.MapGlassLeft,0xff534ded) &&
            !ArchitecturalRelief.Polished(Design.MapGlassEdging,0xffffe39e) &&
            MachinePaint.MetalTexel(Design.StardewTrophy,16,9,9) &&
            MachinePaint.MetalTexel(Design.FortuneCat,15,5,15),
            "window glazing and polished awards respond to the lamp separately from the frame and soil bed");
        var dial=new byte[48*80*3];
        Array.Fill(dial,(byte)245);
        Array.Fill(dial,(byte)35,3*(47*48+23),3);
        var clock=new Frame(48,80,dial,new int[48*80],
            new[]{new Sprite(Kind.Prop,0,0,48,80,Design:Design.GoldClock)},Array.Empty<Vector2>());
        var relief=ArchitecturalRelief.Normal(clock,new float[48*80],23,47,Vector3.UnitY,
            ArchitecturalRelief.Finish.Building);
        check(relief.X>.1f && relief.Z<-.1f && relief.Y>.85f && ArchitecturalRelief.Classify(
            new Sprite(Kind.Silo,0,0,48,128,Design:Design.Silo),false)==ArchitecturalRelief.Finish.Building,
            "one-pixel clock strokes survive centered lighting and the silo uses painted normals");
        var siding=clock with {Sprites=new[]{new Sprite(Kind.Windmill,0,0,48,80,Design:Design.Mill)}};
        check(ArchitecturalRelief.Normal(siding,new float[48*80],23,47,Vector3.UnitY,
            ArchitecturalRelief.Finish.Building).X>.1f && MachinePaint.Matte(Design.Mill),
            "mill board seams perturb the normal without turning the paint into metal");
        check(ArchitecturalRelief.Classify(new Sprite(Kind.Prop,0,0,16,32,Craftable:true),false)==
            ArchitecturalRelief.Finish.Building && ArchitecturalRelief.Classify(new Sprite(Kind.Prop,0,0,16,32),false)==
            ArchitecturalRelief.Finish.None,"craftable sheet relief also covers frames without a custom design");
        foreach(var design in new[]{Design.IceCrate,Design.Dehydrator})
        {
            var ink=Enumerable.Range(0,512).Select(i=>i%16<8?0xff685544u:0xffaa9966u).ToArray();
            var machine=PlacedShape.Machine(design,ink)!;
            check(ArchitecturalRelief.Classify(new Sprite(Kind.Box,0,0,16,32,Design:design),false)==
                ArchitecturalRelief.Finish.Building && machine.HasRelief &&
                machine.Detail(7,16,Vector3.UnitY,Reconstruction.Game).X<-.02f,
                $"{design} has sprite relief on both stationary and live surfaces");
        }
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
            tv.Hit(15,6,out float vent,out var top) && top==Vector3.UnitZ && vent==33 &&
            tv.Hit(15,8,out _,out var grille) && grille==Vector3.UnitY &&
            tv.Hit(15,10,out float housing,out _) && housing==31,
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
        leaf[31*16+10]=1;
        var vine=Builder.FitLeafRuns(new(Kind.Prop,0,0,16,32,Design:Design.PottedVine),leaf)!;
        check(vine.Hit(10,31,out var tipZ,out _) && tipZ>0 && !vine.Hit(9,31,out _,out _),
            "the last dangling leaf reaches the floor without filling its neighboring gap");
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
        check(lit.Z>lit.Y && lit.Y>lit.X && lit.X>0 && ModelLights.Lamps(Design.Hutch).Count()==2,
            "the two tank emitters and the indoor sconces use the blue fixture pass");
        CheckSources(check);
        CheckYardFixtures(check);
        var endBoard=Builder.BedEnd(Enumerable.Repeat((byte)1,256).ToArray());
        check(endBoard.Hit(8,12,out var bedZ,out var bedTop) && bedZ==3 && bedTop==Vector3.UnitZ &&
            endBoard.Hit(8,13,out _,out var bedFront) && bedFront==Vector3.UnitY &&
            endBoard.Column(8,15)==3 && endBoard.ForwardDepth==0,
            "the exposed bed rail turns down within its own tile and leaves the next soil row open");
        check(MachinePaint.MetalTexel(Design.GoldLewis,16,7,13) &&
            MachinePaint.MetalTexel(Design.GoldFireBowl,14,7,10) &&
            !MachinePaint.MetalTexel(Design.SodaCabinet,16,6,11) &&
            MachinePaint.MetalTexel(Design.SodaCabinet,16,12,11) &&
            Enumerable.Range(0,496).Count(i=>MachinePaint.MetalTexel(Design.SodaCabinet,16,i%16,i/16+1))==28 &&
            MachinePaint.MetalTexel(Design.Workbench,16,10,13) && !MachinePaint.MetalTexel(Design.Workbench,16,7,13) &&
            MachinePaint.MetalTexel(Design.MiniObelisk,16,8,25) && !MachinePaint.MetalTexel(Design.MiniObelisk,16,8,14) &&
            MachinePaint.Matte(Design.Textile) && MachinePaint.Matte(Design.OilMaker),
            "only the soda grip, hammer head and obelisk orb reflect alongside solid gold");
        var kart=Shape(Design.JunimoCabinet,16,32);
        check(Enumerable.Range(18,5).All(row=>kart.Hit(6,row,out float z,out var n) &&
            z==9 && n==Vector3.UnitZ) && kart.Hit(6,23,out _,out var door) && door==Vector3.UnitY,
            "the kart controls sit on a horizontal shelf ending above the coin door");
        var cactus=Shape(Design.BoxedCactus,16,32);
        check(Enumerable.Range(6,4).All(x=>cactus.Hit(x,10,out _,out _)) &&
            Enumerable.Range(12,10).All(row=>cactus.Hit(7,row,out var z,out _) && z>6),
            "the four-pixel crown and stalk belong to the cactus above its square planter");
    }

    static void CheckYardFixtures(Action<bool,string> check)
    {
        static Structure Body(Design d,int w,int h,int turn=0)=>
            Builder.Make(d,w,h,Builder.Shell(d).Depth,turn:turn);
        static int Area(Structure m)=>Enumerable.Range(0,m.Width*m.Height)
            .Count(i=>m.Hit(i%m.Width,i/m.Width,out _,out _));
        var blue=Body(Design.MineCrate,16,20);
        check(Area(blue)==316 && blue.Hit(6,11,out var h,out var top) && h==8 && top==Vector3.UnitZ &&
            blue.Hit(6,12,out _,out var face) && face==Vector3.UnitY,
            "all three blue lid boards stay above the vertical rails");
        foreach(var (d,w,height,widths) in new[]{
            (Design.UprightTimber,12,20,new[]{8,10,12}),
            (Design.CavernBarrel,16,25,new[]{8,12,14,16})})
        {
            var m=Body(d,w,height);
            check(widths.Select((width,y)=>Enumerable.Range(0,w).Count(x=>m.Hit(x,y,out _,out _))==width).All(v=>v) &&
                Area(m)==(w==12?228:358),$"{d} covers the measured shoulder and foot before alpha fitting");
        }
        var upright=Body(Design.CavernBarrel,16,25);
        var cut=Body(Design.SawnLog,16,18);
        check(upright.Hit(8,12,out _,out var stave) && stave.Y>.95f && upright.Hit(8,0,out var rimZ,out var lid) && lid==Vector3.UnitZ && Math.Abs(rimZ-14)<.01f &&
            cut.Hit(8,6,out var grain,out var grainNormal) && grain==4 && grainNormal==Vector3.UnitZ &&
            cut.Hit(8,15,out _,out var bark) && bark.Y>.95f,
            "the barrel stands above a shorter lid and the log exposes its cut grain upwards");
        check(Enumerable.Range(4,8).All(x=>Math.Abs(upright.Column(x,5)-14)<.01f),
            "the barrel lid is level with the hoop across the center");
        foreach(var item in new[]{upright,Body(Design.GraveMarker,14,28)})
        {
            var ink=Enumerable.Range(0,item.Width*item.Height).Select(i=>(byte)(item.Hit(i%item.Width,i/item.Width,out _,out _)?1:0)).ToArray();
            ink[7*item.Width+2]=0;
            var fitted=SpriteSkin.FitReviewSolid(item.Width==16?Design.CavernBarrel:Design.GraveMarker,item,ink)!;
            var physical=new Structure(fitted.WorldFaces,item.Width,item.Height,fitted.RearDepth);
            check(ink.Select((v,i)=>physical.Hit(i%item.Width,i/item.Width,out _,out _)==(v!=0)).All(x=>x) &&
                (item.Width!=16 || physical.Hit(8,4,out var z,out var n) && z==14 && n.Z>.999f),
                $"the {item.Width}px barrel or tablet follows the painted cut in the rotated solid and retains its flat face");
        }
        var panel=Body(Design.TextSign,14,21);
        check(Enumerable.Range(4,9).All(y=>panel.Hit(7,y,out var z,out var n) && Math.Abs(20.5f-y-z-.64f)<.01f && n.Y>.99f),
            "the text sign face is one uninterrupted plane");
        var basket=Body(Design.CrabPot,16,15);
        check(Enumerable.Range(2,3).All(x=>Math.Abs(basket.Column(x,5)-basket.Column(2,5))<.01f),
            "a broad level ring surrounds the open crab pot entrance");
        var hay=Body(Design.HayBale,16,22);
        var tips=hay.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C}).Where(p=>p.Z>14).Distinct().ToArray();
        check(tips.Length==9 && tips.Select(p=>p.X).Distinct().Count()==3 && tips.Select(p=>p.Y).Distinct().Count()==3,
            "nine pointed straw bundles sit in three rows and three columns");
        var kettle=Body(Design.CookoutFire,16,16);
        check(Designs.Craft(278,"Campfire")==Design.CookoutFire && Designs.Craft(146,"Campfire")==Design.Campfire &&
            kettle.Column(8,8)>9 && kettle.ColumnGap(8,8).Exists && Body(Design.Campfire,16,17).Column(8,6)<6 && Lighting.CampfireGain>2.5f,
            "the cooking fire has a raised kettle and bail while the plain fire keeps the open logs");
        var board=Body(Design.DarkSign,16,30);
        check(hay.Column(3,6)>=13 && hay.Hit(3,0,out _,out _) && hay.Hit(8,21,out _,out _) &&
            board.Hit(7,0,out _,out _) && board.Hit(8,25,out _,out _) && !board.Hit(8,28,out _,out _),
            "the straw reaches its tied base and the dark sign covers its crest and rail above open feet");
        var stone=Body(Design.GraveMarker,14,28);
        check(stone.Hit(7,14,out var groove,out var front) && stone.Hit(8,14,out var slab,out _) &&
            Math.Abs(slab-groove)<.01f && front.Y>.99f && stone.Column(7,4)>stone.Column(1,4)+1 &&
            !stone.BlocksColumn(1,4,5,7) && stone.BlocksColumn(7,4,5,7),
            "grave tablet has one uninterrupted face, a round arch and sloping lower edges");
        var armor=Body(Design.ArmorDisplay,13,32);
        check(Enumerable.Range(0,13).All(x=>armor.Hit(x,17,out _,out _)) &&
            armor.Hit(6,0,out _,out _) && armor.Hit(12,23,out _,out _) &&
            armor.Hit(6,31,out _,out _),"armor spans the plume, both gauntlets and the center stand");
        var jukebox=Body(Design.MiniJukebox,16,32);
        check(Enumerable.Range(6,24).All(y=>jukebox.Hit(7,y,out _,out var n) && n==Vector3.UnitY),
            "the selector, dial and grille share the jukebox face");
        var phone=Body(Design.Telephone,16,26);
        check(phone.Hit(7,6,out _,out var keys) && keys.Z>.7f && keys.Y>.2f &&
            phone.Hit(7,15,out _,out var drawer) && drawer==Vector3.UnitY && !phone.Hit(7,24,out _,out _),
            "the phone slopes forward above a vertical drawer and an open footwell");
        var mill=Body(Design.Mill,64,128);
        check(new[]{11,34}.All(x=>Enumerable.Range(110,12).All(y=>mill.Hit(x,y,out float z,out var n) && n.Y>.99f &&
            MathF.Abs(128-y-.5f-z-3.75f)<.01f)) && mill.Hit(34,122,out _,out var cap) && cap==Vector3.UnitZ,"the mill boards meet the foot without a false lower trim");
        var sign=Body(Design.StoneSign,16,30);
        check(Enumerable.Range(1,14).All(x=>sign.Hit(x,10,out var z,out var n) &&
            n==Vector3.UnitY && Math.Abs(z-19)<.001f),"no part of the stone post projects through the inscription");
        var chest=Body(Design.JunimoChest,16,32);
        var open=Body(Design.JunimoChest,16,32,2);
        check(chest.Column(7,6)>chest.Column(5,6) && chest.Column(2,6)>chest.Column(5,6) &&
            !open.BlocksColumn(8,6,13,14) && chest.BlocksColumn(8,6,13,14),
            "the Junimo crown has three raised straps and hinges clear of its mouth");
        var leaves=new byte[16*32];
        leaves[12*16+4]=leaves[12*16+7]=1;
        var shoots=Builder.FitLeafRuns(new Sprite(Kind.Box,0,0,16,32,Design:Design.PottedSapling),leaves);
        check(shoots!=null && shoots.Hit(4,12,out _,out _) && shoots.Hit(7,12,out _,out _) &&
            !shoots.Hit(5,12,out _,out _) && !shoots.Hit(6,12,out _,out _),
            "the sapling keeps the two columns of air between painted shoots");
        var hopper=Body(Design.Deconstructor,16,31);
        check(Enumerable.Range(5,10).All(z=>hopper.BlocksColumn(8,5,z+.5f,z+.5f)) &&
            hopper.Column(8,5)<hopper.Column(1,5) && !hopper.BlocksColumn(8,5,17,19),
            "the deconstructor throat joins the drive case below its hollow rim");
        var tap=Body(Design.HeavyTapper,15,24);
        check(tap.Hit(7,7,out _,out _) && !tap.Hit(4,7,out _,out _) && tap.Hit(0,14,out _,out _),
            "the tapper stem clears the air under the handle and the low lugs project either side");
        check(ArchitecturalRelief.Classify(new(Kind.Box,0,0,16,24,Design:Design.SewingStation),false)==
            ArchitecturalRelief.Finish.Building,"the sewing head and apron receive the two-scale sprite normal pass");
        check(MachinePaint.MetalTexel(Design.ArmorDisplay,13,7,17) &&
            !MachinePaint.MetalTexel(Design.ArmorDisplay,13,7,31) &&
            MachinePaint.MetalTexel(Design.HeartEffigy,16,10,16) &&
            MachinePaint.MetalTexel(Design.MiniShippingBin,16,7,18) &&
            !MachinePaint.MetalTexel(Design.MiniShippingBin,16,7,17) &&
            !MachinePaint.MetalTexel(Design.MiniShippingBin,16,4,18),
            "metal follows the plate armor, statue and bin grip, leaving the handle opening and plume matte");
        var binPixels=Enumerable.Repeat(0xff685042u,512).ToArray();
        foreach(int turn in Enumerable.Range(0,4))
        {
            int row=new[]{13,12,10,6}[turn];
            binPixels[row*16+7]=0xffaabbafu;
            var bin=NativeStorage.Fit(Design.MiniShippingBin,turn,binPixels)!;
            var hinge=NativeStorage.BinHinge;
            Vector3 Rotate(Vector3 p)=>hinge+Vector3.Transform(p-hinge,
                Matrix4x4.CreateRotationX(NativeStorage.BinAngle(turn)));
            var surface=bin.MachineTexture!;
            surface.Sample(Rotate(new(7.5f,-5.6f,13)),Vector3.UnitZ,out bool grip);
            surface.Sample(Rotate(new(7.5f,-5.6f,11.15f)),Vector3.UnitZ,out bool wood);
            check(grip && !wood && bin.MetalAt(7,32-row) && !bin.MetalAt(7,16),
                $"mini bin frame {turn} keeps the metal on the hinged grip and off the lid");
        }
        var crown=new byte[16*32];
        crown[16+10]=crown[16*12+1]=crown[16*12+14]=1;
        var leaf=Builder.FitLeafRuns(new Sprite(Kind.Box,0,0,16,32,Design:Design.PottedBroadleaf),crown);
        check(leaf!=null && leaf.Hit(10,1,out _,out _) && leaf.Hit(1,12,out _,out _) &&
            leaf.Hit(14,12,out _,out _) && !leaf.Hit(8,12,out _,out _),
            "the broadleaf stencil retains outlying leaves and unpainted gaps");
        check(leaf!.WorldFaces.Any(f=>f.A.Z>14 && f.Normal.X>.2f && f.Normal.Y>.2f) &&
            leaf.WorldFaces.Any(f=>f.A.Z>14 && f.A.Y<-7) && leaf.WorldFaces.Any(f=>f.A.Z>14 && f.A.Y>-3),
            "the fitted broadleaf plant has tilted leaves in front of and behind the stem");
        var glow=ModelLights.Lamps(Design.PortalFigure).Single();
        check(ModelLights.Emits(Design.PortalFigure) && glow.Position==new Vector3(8,-2.5f,16) &&
            glow.Tint.X>glow.Tint.Y*8,"both renderers receive a red light ahead of the portal membrane");
    }

    static void CheckSources(Action<bool,string> check)
    {
        const int width=96,height=120;
        const int target=101*width+48;
        var portal=new Scene(new Frame(width,height,Enumerable.Repeat((byte)100,3*width*height).ToArray(),
            new int[width*height],new[]{new Sprite(Kind.Ground,0,0,width,height),
            new Sprite(Kind.Box,40,35,16,29,Design:Design.PortalFigure)},Array.Empty<Vector2>()){Indoors=true});
        var red=new Lighting(portal);
        var window=new LightWindow(width,height){View=new View(0,0,width,height,1,1)};
        float Sample(float seconds)
        {
            window.Seconds=seconds;
            red.PrepareLive(window);
            return window.Factor[target].X;
        }
        float peak=Sample(0),dim=Sample(.5f);
        var camera=new OrbitLight(portal,default,new Vector3(-200));
        var floor=new Vector3(48.5f,101.5f,0);
        check(peak>dim && Sample(1)==peak && camera.Exposure(floor,Vector3.UnitZ,0).X>
            camera.WithActors(Array.Empty<Cutout>(),.5f).Exposure(floor,Vector3.UnitZ,0).X &&
            window.Next(portal,window.View,1.06f,false,Array.Empty<Cutout>())==LightUpdate.Full,
            "a stationary portal pulses on the same cycle in live and orbit and returns to peak without drift");
        (float Lit,float Preview) Fire(bool campfire)
        {
            var source=new Vector2(48,65);
            var world=new WorldGeometry();
            if(campfire)world.Campfires.Add(source);
            var room=new Scene(portal.Frame with {World=world,Torches=new[]{source},Sprites=new[]{portal.Frame.Sprites[0]}});
            var lit=new LightWindow(width,height){View=window.View};
            new Lighting(room).PrepareLive(lit);
            var orbit=new OrbitLight(room,default,new Vector3(-200));
            return (lit.Factor[target].X,orbit.Exposure(floor,Vector3.UnitZ,0).X);
        }
        var fire=Fire(true);var torch=Fire(false);
        check(fire.Lit>torch.Lit && fire.Preview>torch.Preview,
            "a lit campfire throws more light than a torch onto the same floor in live and preview modes");
        foreach(var d in new[]{Design.PrairieCabinet,Design.JunimoCabinet,Design.CursedCabinet,
            Design.TimberLantern,Design.IronLantern})
        {
            bool post=d is Design.TimberLantern or Design.IronLantern;
            var lamp=post?new Sprite(Kind.Post,43,33,10,31,Design:d):new Sprite(Kind.Box,40,32,16,32,Design:d);
            // Keep the mouse lamp fixed. Probe the same floor texel, then
            // place a solid cabinet between it and the emitter.
            bool Matches(bool blocked)
            {
                var sprites=new List<Sprite>{new(Kind.Ground,0,0,width,height),lamp};
                if(blocked)sprites.Add(new(Kind.Box,40,53,16,31,Design:Design.SodaCabinet));
                var scene=new Scene(new Frame(width,height,Enumerable.Repeat((byte)100,3*width*height).ToArray(),
                    new int[width*height],sprites.ToArray(),Array.Empty<Vector2>()){Indoors=true});
                var survey=new OrbitLight(scene,default,new Vector3(-200,-200,52));
                var exposure=survey.Exposure(new Vector3(48.5f,101.5f,0),Vector3.UnitZ,0);
                if(post && !blocked)
                {
                    // Sweep across a receiving strip in subpixel increments.
                    // The cap and posts must still stop a different light.
                    for(int i=-128;i<=128;i++)
                        if(survey.Exposure(new Vector3(48.5f+i*.125f,76.25f,0),Vector3.UnitZ,0).X<=0)return false;
                    if(!survey.Blocked(new Vector3(48.5f,80,8),new Vector3(0,-40,0),0))return false;
                }
                var lighting=new Lighting(scene);
                var pixels=new uint[width*height];
                var options=Options.Default with {Bounce=false};
                lighting.Render(pixels,1,1,Layer.Lit,options);
                uint on=pixels[target];
                lighting.Render(pixels,1,1,Layer.Lit,options with {Torches=false});
                return (on==pixels[target])==blocked && (exposure==Vector3.Zero)==blocked;
            }
            check(Matches(false) && Matches(true),$"{d} illuminates the floor and respects an intervening solid in both views");
        }
    }
}
