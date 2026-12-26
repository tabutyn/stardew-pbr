namespace StardewPBR;

internal static class BeachPierChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Native(int x,int y)=>(x,y) switch
        {
            (11,17) or (24,21)=>453,(12,23)=>488,(24,36)=>504,(25,37)=>89,_=>-1
        };
        check(BeachPierArt.Native(Native) && !BeachPierArt.Native((x,y)=>y==37?88:Native(x,y)) &&
            BeachPierArt.Sheet(@"Maps\winter_beach") && !BeachPierArt.Sheet("Maps/beach_repaint"),
            "the two pier approaches and open water identify the beach layout");
        check(BeachPierArt.BoardInk(454,105,62,10,255) &&
            !BeachPierArt.BoardInk(454,229,203,123,255) && BeachPierArt.SandInk(454,229,203,123,255) &&
            !BeachPierArt.SandInk(471,0,65,115,255) && !BeachPierArt.BoardInk(471,0,65,115,255) &&
            BeachPierArt.BoardInk(514,215,100,31,255) && !BeachPierArt.BoardInk(89,105,62,10,255),
            "the deck mask keeps timber and excludes shore sand and blue seams");
        check(BeachPierArt.Trim(521)==Design.MapPierPiling && BeachPierArt.Trim(522)==Design.MapPierFascia &&
            BeachPierArt.Trim(373)==Design.None && BeachPierArt.Accessory(Design.MapPierLamp,0,1,367),
            "lamps and raised pilings claim their own atlas ink without taking the deep water tile");
        var bench=Builder.Make(Design.MapPierBench,48,32,15);
        var pile=Builder.Make(Design.MapPierPiling,16,16,14);
        check(bench.Underside(24,7)>5 && bench.Underside(4,9)==0 &&
            pile.Column(8,4)>4 && pile.Column(1,4)>4 && pile.Column(7,0)==0,
            "a bench leaves space underneath and the piling sits below the thin fascia");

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
