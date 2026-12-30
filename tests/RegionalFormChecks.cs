using StardewPBR;

internal static class RegionalFormChecks
{
    static Structure Build(Design design,int w,int h)=>
        Builder.Make(design,w,h,Designs.Depth(design,w,h,0));

    internal static void Run(Action<bool,string> check)
    {
        int Exit(int x,int y)=>(x,y) switch {(0,-1)=>212,(1,-1)=>259,(2,-1)=>884,(2,-2)=>859,_=>-1};
        check(Terrain.PathLanding(226,0,0,Exit) && !Terrain.PathLanding(1246,0,0,Exit) &&
            !Terrain.PathLanding(226,0,0,(x,y)=>x==1?-1:Exit(x,y)),
            "a diagonal plank approach needs the complete flared bank and a dry floor");
        var shore=new ShoreFit();
        var ink=new ShoreFit.Contact[256];
        for(int j=0;j<256;j++)if(j%16<7)ink[j]=ShoreFit.Contact.Bank;
        shore.Add(0,0,new(Dry.W,-8,ink,Timber:Dry.S));
        shore.Solve(pond:true);
        var bend=shore.Mesh(0,0);
        check(bend.Height(3,15)>-4 && bend.Height(12,15)==-8 &&
            bend.Panels.All(panel=>panel.D.Y>=panel.A.Y && panel.C.Y>=panel.B.Y),
            "the timber socket seats its stone and leaves an open level channel at the other end");
        var crest=SpriteTile.Get(new("outdoorsTileSheet",468));
        check(crest.Cell(10,1).D<54 && crest.Cell(10,0).A==54,
            "a one-row grass lip exposes the first boulder on the right of the 468 crest");
        check(SpriteTile.ReliefDepth(447,11,7)>SpriteTile.ReliefDepth(493,11,7)+1 &&
            SpriteTile.ReliefDepth(447,4,12)>2 && SpriteTile.ReliefDepth(447,12,12)>2 &&
            SpriteTile.ReliefDepth(447,16,8)==0,
            "hanging grass and two exposed stones cast inside the 447 rock sockets");
        check(RiverFall.RockStack(446,492,517,180) && RiverFall.RockStack(468,393,418,185) &&
            RiverFall.RockStack(446,492,517,185) && RiverFall.RockStack(446,493,518,180) &&
            !RiverFall.RockStack(468,393,418,180) && !RiverFall.RockStack(446,492,518,180),
            "only matching waterfall strips own the wet-backed flanks");
        var porch=Build(Design.MapCarpenter,160,192);
        check(porch.Hit(82,188,out float sill,out _) && sill>=1 &&
            porch.Hit(104,167,out var jamb,out _) && jamb>sill+8,
            "the carpenter porch has a low step before the recessed entrance on the native canvas");
        var cart=Build(Design.MapRailCart,16,32);
        var meter=Build(Design.MapFareMeter,16,32);
        check(cart.Hit(8,6,out float rim,out _) && cart.Hit(8,10,out var bed,out _) && rim>bed &&
            cart.Hit(4,29,out var wheel,out _) && wheel<5 && !cart.Hit(8,31,out _,out _) &&
            meter.Hit(8,6,out var slot,out _) && slot>=18 && meter.Hit(8,30,out var baseZ,out _) && baseZ<3,
            "paired outdoor fixtures have a recessed cart, distinct wheels and an upright fare meter");
        var curtain=BoulderRelief.Match("Mountain","loosesprites/cursors",640,2176,64,80);
        var gate=new SpriteProfiles(64,80);
        var proxy=Proxy.Build(new[]{new Sprite(Kind.Rock,0,0,64,80)});
        var block=gate.Shape(0,0,0,64,80,curtain)!;
        for(int y=0;y<80;y++)for(int x=5;x<59;x++)block.Set(x,y,160);
        gate.Fit(proxy,false);
        check(curtain==Boulder.RailClosure && proxy[0].Mesh!.Hit(25,10,out var hi,out _) &&
            proxy[0].Mesh!.Hit(25,48,out var lo,out _) && Math.Abs(hi-lo-38)<.02f &&
            !proxy[0].Mesh!.Hit(3,48,out _,out _) &&
            BoulderRelief.Match("Farm","loosesprites/cursors",640,2176,64,80)==Boulder.None,
            "only an actually drawn Mountain closure stands vertically over the flight");
        check(MapTree.FromTile(7,50,106)==MapTree.FromTile(157,50,112) &&
            MapTree.FromTile(7,50,106) is {Width:4,Rows:7} &&
            MapTree.FromTile(168,10,2)!=MapTree.FromTile(158,10,1),
            "map-edge tree crowns keep their own roots above water and independent adjacent plantings");
        var diagonal=SpriteTile.CroppedDiagonal();
        check(Enumerable.Range(0,16).All(u=>Math.Abs(diagonal.Cell(u,15).D-
            SpriteTile.Get(new("outdoorsTileSheet",514)).Cell(u,0).A)<.01f) &&
            diagonal.Cell(0,0).A+12<diagonal.Cell(15,0).B,
            "a clipped diagonal begins on the oblique socket and meets the full lower course");
        var tower=Build(Design.MapWizardTower,64,190);
        check(tower.Hit(32,27,out _,out _) && !tower.Hit(10,40,out _,out _) &&
              tower.Faces.Any(f=>f.Normal.X>.60f && f.Normal.Y>.3f) &&
              tower.Faces.Any(f=>f.Normal.X<-.60f && f.Normal.Y>.3f),
            "the wizard roof narrows above a genuinely round tower");
        check(tower.Hit(47,56,out float tube,out _) && tube>120 &&
            tower.Hit(56,44,out float lens,out _) && lens>tube &&
            ArchitecturalRelief.Polished(Design.MapWizardTower,0xff55afff,47,56) &&
            !ArchitecturalRelief.Polished(Design.MapWizardTower,0xff55afff,28,93),
            "the two brass telescope sections project through the dormer and their metal stops at the roof");
        var cabin=Build(Design.MapLeahCabin,80,80);
        check(cabin.Hit(42,2,out _,out _) && cabin.Hit(56,78,out _,out _) &&
              cabin.Faces.Any(f=>f.Normal.X>.2f && f.Normal.Z>.2f),
            "Leah's cabin roofs the full siding and keeps its rightward slope");
        var shop=Build(Design.MapCarpenter,156,185);
        var garage=Build(Design.MapCarpenterGarage,96,96);
        check(garage.Hit(48,15,out float roof,out _) && garage.Hit(48,81,out float door,out _) &&
            roof>door+25 && garage.Faces.Any(f=>f.Normal.Z>.8f && f.Normal.Y>.1f),
            "the garage roof slopes behind the shutter on a separate, shallow foundation");
        check(shop.Hit(43,27,out _,out _) && shop.Hit(110,120,out _,out _) &&
              !shop.Hit(144,30,out _,out _),
            "the carpenter's projecting lower gable has an independent rear annex");
        var guild=Build(Design.MapAdventureGuild,112,153);
        check(guild.Hit(13,149,out _,out _) && guild.Hit(95,149,out _,out _) &&
              !guild.Hit(57,151,out _,out _),"guild posts follow the two short bases around the entry");
        check(guild.Hit(25,17,out var flue,out _) && flue>=89 &&
            guild.Hit(22,49,out var baseBrick,out _) && baseBrick>65 &&
            guild.Hit(74,77,out _,out var pitch) && pitch.Z>.4f,
            "guild flue cap, sloping chimney intersection and right roof belong to their own surfaces");
        var tent=Build(Design.MapCampTent,48,96);
        var post=Build(Design.MapTrailPost,16,32);
        var planter=Build(Design.MapPorchTable,16,48);
        check(tent.Faces.Any(f=>f.Normal.X>.6f && f.Normal.Z>.3f) &&
            tent.Faces.Any(f=>f.Normal.X<-.6f && f.Normal.Z>.3f) &&
            tent.Hit(24,77,out float opening,out _) && tent.Hit(10,77,out float flap,out _) &&
            opening+6<flap,"the camp has two pitched panels and a recessed opening between its flaps");
        check(post.Hit(7,29,out _,out _) && !post.Hit(2,29,out _,out _) &&
            planter.Hit(2,45,out _,out _) && !planter.Hit(8,45,out _,out _),
            "the trail sign and flower table have individual supports with open gaps");
        var spa=Build(Design.MapSpa,252,181);
        check(spa.Hit(126,15,out var ridge,out var top) && ridge>60 && top.Z>.7f &&
              !spa.Hit(0,6,out _,out _) && spa.Hit(222,170,out _,out _),
            "the spa has a roof above the courtyard and a separate low front wing");
    }
}
