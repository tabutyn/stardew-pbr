using StardewPBR;

internal static class TownStreetChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(TownStreet.QuestIndicator(654,868.23f,141.001f,465.001f,19.998f,23.998f,20,24) &&
            TownStreet.QuestIndicator(658,871.2f,175.001f,425.001f,11.998f,11.998f,12,12) &&
            !TownStreet.QuestIndicator(654,868,141,465,20,24,16,24) &&
            !TownStreet.QuestIndicator(655,868,141,465,20,24,20,24) &&
            !TownStreet.QuestIndicator(654,868,175,425,12,12,12,12),
            "only the two exact anchored native quest overlay draws stay out of Town geometry");
        check(TownStreet.Doors.Length==11 && TownStreet.Doors.All(d=>
            TownStreet.Door(d.X,d.Y,d.Frame)==d.Model && TownStreet.Door(d.X+1,d.Y,d.Frame)==Design.None &&
            TownStreet.Door(d.X,d.Y,d.Frame+1)==Design.None),
            "Town review reconstructs each native entrance without importing a warp");
        check(TownStreet.Stops.Select(s=>s.Id).Distinct().Count()==TownStreet.Stops.Length &&
            TownStreet.Doors.All(d=>TownStreet.Stops.Any(s=>s.Id=="town:"+d.Model)),
            "each native Town shell has a distinct stop and approval key");
        using var catalogStream=typeof(SpriteInventory).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
        var catalog=SpriteInventory.Read(catalogStream);
        check(TownStreet.Stops.All(stop=>catalog.TryGetValue(stop.Id,out var sprite) &&
            sprite.Category=="Pelican Town" && !string.IsNullOrEmpty(sprite.GeometryRevision)),
            "every native Town route stop has a matching packaged model and current geometry revision");
        check(TownStreet.Gable(2,-2,281) && TownStreet.Gable(4,-1,315) && TownStreet.Gable(11,-1,351) &&
            !TownStreet.Gable(5,-2,284) && !TownStreet.Gable(4,0,315) && !TownStreet.Gable(5,-1,316),
            "both inset clinic roof rows and the store cap stop at the authored edges");
        var root=new MapTree(29,49,4,7,14,24);
        check(TownStreet.Plant(29,49,782)==root && TownStreet.Plant(30,54,943)==root &&
            TownStreet.Plant(31,55,976)==root && TownStreet.Plant(32,52,881)==root,
            "crown, clipped branch and trunk across layers share one Town tree");
        check(TownStreet.Plant(29,54,942)==null && TownStreet.Plant(32,55,977)==null &&
            TownStreet.Plant(32,53,913)==null && TownStreet.Plant(33,49,786)!=root,
            "the stone path and neighboring bush stay off the street tree");
        check(TownStreet.Plant(93,71,786)==TownStreet.Plant(95,73,852) &&
            TownStreet.Plant(93,99,882)==TownStreet.Plant(94,100,915) &&
            TownStreet.Plant(93,99,882) is {Width:2,Rows:2} && TownStreet.Plant(93,71,786) is {Width:3,Rows:3},
            "both bush sizes recover the same anchor from opposite corners");
        var frame=new Frame(3,2,new byte[18],new[]{0,1,2,3,4,-1},new[]{
            new Sprite(Kind.Ground,0,0,1,1),new Sprite(Kind.House,0,0,2,2,Design:Design.MapMuseum),
            new Sprite(Kind.Canopy,1,0,2,2),new Sprite(Kind.Prop,0,1,1,1,Design:Design.MapTownLamp),
            new Sprite(Kind.Canopy,1,1,1,1)},Array.Empty<System.Numerics.Vector2>(),Area:new(544,480,3,2));
        frame.World.TownPlants=new(){{2,"town:Tree"}};
        check(TownStreet.Target(frame,545,480)=="town:MapMuseum" &&
            TownStreet.Target(frame,546,480)=="town:Tree" && TownStreet.Target(frame,544,481)=="town:MapTownLamp",
            "Town notes use frontmost painted ownership at a nonzero camera origin");
        check(TownStreet.Target(frame,544,480)==null && TownStreet.Target(frame,545,481)==null &&
            TownStreet.Target(frame,546,481)==null && TownStreet.Target(frame,543,480)==null &&
            TownStreet.Target(frame,544,482)==null,
            "a blank pixel, unrelated plant or clipped contact cannot approve a nearby Town model");
        check(TownStreet.Column(907)==(Design.MapTownLamp,4) &&
            TownStreet.Column(46)==(Design.MapTownBin,2) && TownStreet.Column(896)==(Design.MapTownFence,2) &&
            TownStreet.Column(864)==default && TownStreet.Column(971)==default,
            "a vertical side rail and lamp stem do not start a new street fixture");
        check(TownStreet.Playground(0,0,1127) && TownStreet.Playground(9,4,1264) &&
            !TownStreet.Playground(9,4,1256) && !TownStreet.Playground(10,4,1265),
            "playground separates the climbing wall and swing from neighboring tiles");
        var shops=Builder.Make(Design.MapClinicShops,239,163,68);
        check(shops.Hit(55,96,out float a,out _) && shops.Hit(55,107,out float b,out _) &&
            Math.Abs(a-b-11)<.01f && shops.Hit(55,1,out _,out _),
            "the clinic cross rides one upright facade below the attached ridge");
        // A foreground tile can be painted above a nearer back-layer
        // prop. At game pitch picking and the survey must still agree.
        const int w=32,i=16*w+16;
        var owners=new int[w*w];owners[i]=1;
        var overlap=new Frame(w,w,new byte[w*w*3],owners,new[]{
            new Sprite(Kind.Ground,0,0,w,w),new Sprite(Kind.Canopy,8,8,16,16,24),
            new Sprite(Kind.Box,8,8,16,16,Level:20)
        },Array.Empty<System.Numerics.Vector2>(),Tiles:new TileInfo[4]);
        overlap.World.TownPlants=new(){{1,"town:Bush"}};
        var scene=new Scene(overlap);
        var lens=OrbitLens.FromGame(w,w,System.Numerics.Vector2.Zero,new(16,16,0));
        var survey=new Survey(w,w,new(0,overlap.Reconstruction.Pitch),false,new uint[w*w],null,lens,Survey.Prepare(scene));
        survey.Draw(scene);
        check(survey.SurfaceAt(16,16) is { } front &&
            System.Numerics.Vector3.Distance(front,scene.Pick(16,16).Point)<.001f,
            "Town canopy at game pitch retains captured leaf ownership over a nearer prop");
        byte[] HardwareMask(int width,int height,Func<int,int,bool> painted)=>
            Enumerable.Range(0,width*height).Select(p=>painted(p%width,p/width)?(byte)1:(byte)0).ToArray();
        var lampMask=HardwareMask(16,64,(x,y)=>y>=47 || (
            y<2?x is 7 or 8:y<9?x is >=3 and <13:y<20?x is >=6 and <10:x is >=4 and <12));
        var lamp=Builder.TownHardware(Design.MapTownLamp,16,64,lampMask)!;
        check(lamp.NativeContacts && Enumerable.Range(0,lampMask.Length).All(p=>
                lamp.Hit(p%16,p/16,out _,out _)==(lampMask[p]!=0)) &&
            lamp.Hit(11,5,out _,out var curve) && curve.X>.25f &&
            lamp.Column(2,lamp.RearDepth-2)>0 && lamp.WorldFaces.All(f=>f.CastsShadow),
            "the bronze lamp keeps its pinched neck and rounded painted cap above the seated plinth");
        var boardMask=HardwareMask(64,80,(x,y)=>y>=66 || y<48 && x is >=1 and <63 ||
            y is >=48 and <66 && x%48 is >=5 and <10);
        var board=Builder.TownHardware(Design.TownBillboard,64,80,boardMask)!;
        int brace=board.RearDepth-7;
        check(Enumerable.Range(0,boardMask.Length).All(p=>
                board.Hit(p%64,p/64,out _,out _)==(boardMask[p]!=0)) &&
            board.Hit(20,71,out float slab,out var slabNormal) && slabNormal.Z>.99f &&
            board.Hit(16,71,out float seam,out _) && seam<slab &&
            board.BlocksColumn(7,brace,16,17) && !board.BlocksColumn(32,brace,16,17) &&
            board.WorldFaces.All(f=>f.CastsShadow),
            "billboard panels have scored concrete, anchored posts, and open space below the sign");
        var signMask=HardwareMask(32,32,(x,y)=>y>=8 && (y<16?
            TownDetails.JoinBoard(112+x,960+y):y<27?x>=3:y<31 && x is >=3 and <=6 or >=28 and <=31));
        var sign=Builder.TownHardware(Design.TownJoin,32,32,signMask);
        check(!TownDetails.JoinBoard(116,968) && TownDetails.JoinBoard(117,968) &&
            TownDetails.JoinBoard(142,969) && !TownDetails.JoinBoard(143,969) &&
            sign.Hit(4,17,out float frameHeight,out _) &&
            sign.Hit(12,17,out float panelHeight,out _) && frameHeight-panelHeight>.75f &&
            sign.Hit(4,29,out _,out _) && !sign.Hit(12,29,out _,out _),
            "the sign's painted header excludes the storefront and two legs leave the recessed panel unsupported underneath");
        var graveMask=HardwareMask(16,32,(x,y)=>y>=9 && y<=30 && x is >=2 and <=13 ||
            y is 7 or 8 && x is >=4 and <=11);
        var grave=Builder.TownHardware(Design.TownGrave,16,32,graveMask);
        var sideMask=HardwareMask(16,32,(x,y)=>y is >=8 and <=29 && x is >=4 and <=12 ||
            y is >=3 and <8 && x is >=7 and <=11 || x==2 && y==26);
        var sideGrave=Builder.TownHardware(Design.TownGraveSide,16,32,sideMask);
        check(grave.Hit(8,7,out float crown,out _) && crown<25 && !grave.Hit(8,5,out _,out _) &&
            sideGrave.Hit(6,20,out float stoneNear,out _) && sideGrave.Hit(10,20,out float stoneFar,out _) &&
            stoneNear-stoneFar>1.2f && sideGrave.Hit(2,26,out float tuft,out _) && tuft<1 &&
            TownMarkerArt.GroundShade(0,170,0xff0b0e13u) &&
            !TownMarkerArt.GroundShade(0,170,0xff2c2c2cu),
            "rounded stones seat on their real bevels and the side stone leaves its grass and shadow low");
        var coverMask=HardwareMask(32,32,(x,y)=>x is >=1 and <31 && y<31 &&
            (x is >=5 and <27 || y is >=4 and <=27));
        var cover=Builder.TownHardware(Design.TownSewer,32,32,coverMask);
        check(!cover.Hit(0,0,out _,out _) && cover.Hit(10,15,out float plate,out var coverNormal) && coverNormal.Z>.99f &&
            cover.Hit(16,5,out float handhold,out _) && plate-handhold>.45f && plate<2.5f,
            "the low sewer cover retains its rounded rim and recessed handholds");
        var swings=Builder.Make(Design.MapTownSwings,80,80,12);
        check(swings.Hit(3,32,out _,out _) && !swings.Hit(32,32,out _,out _) &&
            swings.Hit(32,10,out float beam,out _) && beam>62 && swings.Hit(17,40,out _,out _) &&
            swings.Column(3,6)==0 && swings.Column(32,6)==0,
            "swing frame, chains and upper bar remain pickable without casting a shadow on the sand");
    }
}
