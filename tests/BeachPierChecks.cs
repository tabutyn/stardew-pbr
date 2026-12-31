namespace StardewPBR;

internal static class BeachPierChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Native(int x,int y)=>(x,y) switch
        {
            (11,17) or (24,21)=>453,(12,23)=>488,(24,36)=>504,(25,37)=>89,_=>-1
        };
        check(BeachPierArt.Native(Native) && BeachPierArt.Native((x,y)=>y==37?88:Native(x,y)) &&
            BeachPierArt.Native((x,y)=>x==24?-1:Native(x,y)) &&
            !BeachPierArt.Native((x,y)=>y<22?-1:Native(x,y)) &&
            BeachPierArt.Sheet(@"Maps\winter_beach") && !BeachPierArt.Sheet("Maps/beach_repaint"),
            "a connected pier pair authenticates beach timber independently of distant water");
        check(BeachPierArt.BoardInk(454,105,62,10,255) &&
            !BeachPierArt.BoardInk(454,229,203,123,255) && BeachPierArt.SandInk(454,229,203,123,255) &&
            !BeachPierArt.SandInk(471,0,65,115,255) && !BeachPierArt.BoardInk(471,0,65,115,255) &&
            BeachPierArt.BoardInk(514,215,100,31,255) && !BeachPierArt.BoardInk(89,105,62,10,255),
            "the deck mask keeps timber and excludes shore sand and blue seams");
        check(BeachPierArt.Trim(521)==Design.MapPierPiling && BeachPierArt.Trim(522)==Design.MapPierFascia &&
            BeachPierArt.Trim(373)==Design.None && BeachPierArt.Accessory(Design.MapPierLamp,0,1,367),
            "lamps and raised pilings claim their own atlas ink without taking the deep water tile");
        var barrel=Builder.Make(Design.MapPierBarrel,16,32,14);
        var bollard=Builder.Make(Design.CoastBollard,16,16,9);
        var box=Builder.Make(Design.CoastCrate,16,16,6);
        var stone=Builder.Make(Design.CoastStone,16,16,10);
        check(BeachPierArt.Accessory(Design.MapPierBarrel,0,0,457) &&
            BeachPierArt.Accessory(Design.MapPierBarrel,0,1,474) &&
            !BeachPierArt.Accessory(Design.MapPierBarrel,0,0,474) &&
            barrel.Column(8,7)>=17 && barrel.Column(0,0)==0,
            "the two native barrel rows form one upright cask with rounded sides");
        check(bollard.Column(8,4)>9 && bollard.Column(2,4)==0 && box.Column(0,3)==10 &&
            stone.Column(8,5)>2 && BeachPierArt.Pebble(178,139,86) && !BeachPierArt.Pebble(248,234,156),
            "pier orbs rise above the coils, crates have tall walls and sand stays off beach stones");
        check(new[]{129,131,233,234,235,250,251,252}.All(BeachPierArt.BedRock) &&
            !BeachPierArt.BedRock(216) && !BeachPierArt.BedRock(169),
            "all six submerged sea stack stamps and the shallow stones remain below the wave plane");
        var bench=Builder.Make(Design.MapPierBench,48,32,15);
        var pile=Builder.Make(Design.MapPierPiling,16,16,14);
        check(bench.Underside(24,7)>5 && bench.Underside(4,9)==0 &&
            pile.Column(8,4)>4 && pile.Column(1,4)>4 && pile.Column(7,0)==0,
            "a bench leaves space underneath and the piling sits below the thin fascia");

        var west=Builder.Make(Design.MapPierLeft,16,16,14);
        var east=Builder.Make(Design.MapPierRight,16,16,14);
        check(west.Column(9,10)==BeachPierArt.SideRise && east.Column(6,10)==BeachPierArt.SideRise &&
            pile.WorldFaces.Any(f=>f.A.Z<=-20) && west.Column(2,10)==0,
            "the staggered board ends reach the deck and the pile continues underwater");
        check(BeachPierArt.Shop(2,5,444) && !BeachPierArt.Shop(9,9,519) &&
            !BeachPierArt.Shop(2,5,330) && BeachPierArt.Shop(1,0,358),
            "fish shop stamp keeps roof trim and excludes the bucket and open crate");
        check(BeachPierArt.DryBridge(336,260) && BeachPierArt.DryBridge(336,209) &&
            !BeachPierArt.DryBridge(336,125) && ShoreFit.SandGrade(0)==0 &&
            ShoreFit.SandGrade(4)==.5f && ShoreFit.SandGrade(8)==1,
            "the sand grades to sea level without flooding the bridge approaches");
        check(ShoreFit.SubmergedTip(865,881,125) && !ShoreFit.SubmergedTip(865,881,809) &&
            ShoreFit.BridgeBank(809,1244) && !ShoreFit.BridgeBank(809,125),
            "the mountain rock tip stays on the bed and bridge planks preserve the bank below");
        var crown=Builder.Make(Design.CoastLeaves,16,48,7);
        check(crown.Column(7,3)==42 && BeachPierArt.Leaves(64) && !BeachPierArt.Leaves(149),
            "a three-course crown has one vertical face independent of the trunk");
        var rim=Builder.Make(Design.DecorativeBowl,16,16,8);
        var parcel=Builder.Make(Design.StarterParcel,16,32,11);
        check(rim.Column(8,4)<rim.Column(1,4) && parcel.Column(8,5)>0 && parcel.Column(8,5)==parcel.Column(2,5),
            "the bowl has a recessed center and the starter parcel has a flat lid");

        const int width=48,height=32;
        var profile=new SpriteProfiles(width,height);
        for(int y=0;y<16;y++)
        for(int x=16;x<32;x++)profile.DeckSample(x,y,x!=24);
        var tile=new TileInfo(true,true,0,-8,BeachPier:true);
        var owner=new int[width*height];
        for(int y=0;y<16;y++)
        for(int x=16;x<32;x++)owner[y*width+x]=x==24?0:1;
        var frame=new Frame(width,height,new byte[width*height*3],owner,
            new[]{new Sprite(Kind.Water,0,0,width,height),new Sprite(Kind.Wood,16,0,16,16)},
            Array.Empty<System.Numerics.Vector2>(),Tiles:new[]{new TileInfo(true),tile,new TileInfo(true),
                new TileInfo(true),new TileInfo(true),new TileInfo(true)}){Profiles=profile};
        var scene=new Scene(frame);
        check(scene.Pick(21,8).Point.Z==0 && scene.Pick(24,8).Point.Z==-8 &&
            scene.Terrain!.Bed(8*width+21)==-8 && scene.Water!.Receiver(8*width+24) &&
            !scene.Water.Receiver(8*width+21),
            "deck and sea share a footprint while a real opening still reflects the sky");

        var raised=new Scene(frame with {Tiles=frame.Tiles!.Select(t=>t.BeachPier?
            t with {SurfaceZ=BeachPierArt.DeckRise}:t).ToArray()});
        check(raised.Terrain!.Support(24,9)==BeachPierArt.DeckRise &&
            raised.Pick(21,8).Point.Z==BeachPierArt.DeckRise && raised.Pick(24,8).Point.Z==-8,
            "the raised dock supports feet over cracks while only solid planks receive deck lighting");
        var store=Builder.Make(Design.MapFishShop,160,160,62);
        check(store.Column(24,50)>40 && store.Column(136,50)>40 &&
            store.Column(80,28)>90 && store.Underside(108,52)==10 &&
            store.BlocksColumn(108,52,11,11.5f) && !store.BlocksColumn(108,52,15,16),
            "the native fish shop has twin post centers, high ridge and an open underside below its counter");

        const int shopWidth=88,shopHeight=96;
        var shopArt=new Sprite(Kind.House,0,0,shopWidth,shopHeight,Design:Design.MapFishShop);
        var sprites=new[]{new Sprite(Kind.Wood,0,0,shopWidth,shopHeight),shopArt};
        var proxies=Proxy.Build(sprites);
        var shop=proxies[1].Mesh!;
        var foreground=new int[shopWidth*shopHeight];
        var painted=new Cutout(shopWidth/2,shopHeight,shopWidth,shopHeight);
        int plank=-1;
        for(int i=0;i<foreground.Length;i++)
        {
            int x=i%shopWidth,y=i/shopWidth;
            if(!shop.Hit(x,y,out _,out _))continue;
            painted.Paint(x,y);
            if(plank<0 && y>shopHeight*3/4)plank=i;
            else foreground[i]=1;
        }
        var shopFrame=new Frame(shopWidth,shopHeight,new byte[foreground.Length*3],foreground,sprites,
            Array.Empty<System.Numerics.Vector2>());
        shopFrame.World.Paint[1]=painted;
        SpriteSkin.Fit(shopFrame,proxies);
        var fitted=proxies[1].Mesh!;
        check(plank>=0 && !fitted.Hit(plank%shopWidth,plank/shopWidth,out _,out _) &&
            fitted.WorldFaces==shop.WorldFaces,
            "the fish shop leaves a visible plank on the deck and retains the full roof for rotated shadows");
    }
}
