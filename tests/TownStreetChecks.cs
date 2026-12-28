using StardewPBR;

internal static class TownStreetChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(TownStreet.Doors.Length==11 && TownStreet.Doors.All(d=>
            TownStreet.Door(d.X,d.Y,d.Frame)==d.Model && TownStreet.Door(d.X+1,d.Y,d.Frame)==Design.None &&
            TownStreet.Door(d.X,d.Y,d.Frame+1)==Design.None),
            "Town review reconstructs each native entrance without importing a warp");
        check(TownStreet.Stops.Select(s=>s.Id).Distinct().Count()==TownStreet.Stops.Length &&
            TownStreet.Doors.All(d=>TownStreet.Stops.Any(s=>s.Id=="town:"+d.Model)),
            "each native Town shell has a distinct stop and approval key");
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
        var swings=Builder.Make(Design.MapTownSwings,80,80,12);
        check(swings.Hit(3,32,out _,out _) && !swings.Hit(32,32,out _,out _) &&
            swings.Hit(32,10,out float beam,out _) && beam>62 && swings.Hit(17,40,out _,out _) &&
            swings.Column(3,6)==0 && swings.Column(32,6)==0,
            "swing frame, chains and upper bar remain pickable without casting a shadow on the sand");
    }
}
