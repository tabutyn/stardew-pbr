namespace StardewPBR;

internal static class MazeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(new[]{"Town-EggFestival","Town-EggFestival2","Town-Fair","Town-Fair2","Town-Halloween",
            "Town-Halloween2","Town-Christmas","Town-Christmas2"}.All(map=>FestivalArt.TownLayout("Temp",true,@"Maps\"+map)) &&
            !FestivalArt.TownLayout("Temp",false,"Maps/Town-Fair") &&
            !FestivalArt.TownLayout("Temp",true,"Maps/Forest-IceFestival") &&
            !FestivalArt.TownLayout("Temp",true,"Maps/Town-FairBackup") &&
            !FestivalArt.TownLayout("Town",true,"Maps/Town-Fair"),
            "only the eight stock Town festival maps retain the ordinary native street and facade fits in Temp");
        int Solid(int x,int y)=>(x,y) switch
        {
            (1,1)=>659,(2,1)=>660,(4,1)=>597,(4,2)=>596,(4,3)=>661,_=>-1
        };
        int Front(int x,int y)=>y==0 && x is 1 or 2 or 3?564:-1;
        var spans=MazeArt.Trace(6,5,Solid,Front,(_,_)=>-1).ToArray();
        check(MazeArt.Native(true,654,849) && !MazeArt.Native(false,654,849) &&
            !MazeArt.Native(true,654,848),"Spirit's Eve requires the native tower and shop anchors");
        check(spans.SequenceEqual(new[]{
            new MazeArt.Hedge(Design.MapMazeAcross,1,0,2,2),
            new MazeArt.Hedge(Design.MapMazeAlong,4,1,1,3)
        }),"maze joins continuous hedges while leaving the unsupported secret path open");
        var across=Builder.Make(Design.MapMazeAcross,64,32,14);
        var along=Builder.Make(Design.MapMazeAlong,16,80,65);
        check(across.Column(6,8)>across.Column(6,1) &&
            across.Column(6,8)==across.Column(48,8) &&
            along.Column(7,12)==along.Column(7,48) &&
            along.Column(7,12)>along.Column(0,12),
            "maze hedge crown has continuous height and a tapered cross-section");
        check(MazeArt.Tile(Design.MapMazeWitchHut,3,7,849) &&
            !MazeArt.Tile(Design.MapMazeWitchHut,3,7,848) &&
            MazeArt.Tile(Design.MapMazeSpider,1,1,561),
            "the witch hut and spider bind only to their corresponding authored atlas cells");
        int PenSolid(int x,int y)=>(x,y) switch
        {
            (0,1)=>603,(1,1)=>668,(2,1)=>605,(0,2) or (0,3) =>602,
            (2,2) or (2,3) or (2,4)=>634,(0,4)=>635,(0,5)=>667,(1,5)=>668,(2,5)=>669,_=>-1
        };
        int PenFront(int x,int y)=>(x,y) switch
        {
            (0,0)=>571,(1,0) or (1,4)=>636,(2,0)=>573,(2,4)=>637,_=>-1
        };
        check(MazeArt.Pens(3,6,PenSolid,PenFront).SequenceEqual(new[]{
                new MazeArt.Hedge(Design.MapMazePen,0,0,3,6)}) &&
            !MazeArt.Pens(3,6,(x,y)=>y==5 && x==1?-1:PenSolid(x,y),PenFront).Any() &&
            MazeArt.Backdrop(482) && !MazeArt.Backdrop(590),
            "Spirit's Eve joins the exact pen courses and only the opaque black matte is flat paint");

        var penInk=new byte[48*96];
        for(int y=0;y<96;y++)
        for(int x=0;x<48;x++)
        {
            int row=y%64;
            bool rail=y<32 || y>=64;
            bool cross=rail && (row<5 || row>=27 || x%8 is 2 or 3 or 4);
            if(cross || y<70 && (x is >=1 and <=5 or >=42 and <=46))penInk[y*48+x]=1;
        }
        var pen=Builder.FitMazePen(48,96,penInk);
        check(pen.Hit(10,78,out _,out _) && !pen.Hit(15,78,out _,out _) &&
            pen.Hit(3,46,out float cap,out _) && cap is >27 and <30 && !pen.Hit(25,46,out _,out _) &&
            pen.BlocksColumn(10,pen.RearDepth-3,10,17) && !pen.BlocksColumn(15,pen.RearDepth-3,10,17) &&
            ReferenceEquals(pen.Faces,pen.WorldFaces),
            "the lit pen uses the same physical steel panels for contacts and shadows through the bars");

        byte[] crossInk=new byte[48*32];
        for(int y=3;y<31;y++)
        {
            Array.Fill(crossInk,(byte)1,y*48+1,20);
            Array.Fill(crossInk,(byte)1,y*48+27,20);
        }
        var lamps=new WorldGeometry();
        lamps.MazeLights.Add((22,30,23));
        var flame=lamps.FlamePositions(null).Single();
        check(flame.Z==23 && flame.Y-flame.Z==30.5f,"maze lights project onto the actual flame above the level hedge");
        var crossHedge=Builder.FitMazeHedge(Design.MapMazeAcross,48,32,crossInk);
        check(Enumerable.Range(1,19).All(x=>crossHedge.Hit(x,6,out var z,out var n) && z==18 && n.Z>.99f) &&
            ArchitecturalRelief.Classify(new Sprite(Kind.Prop,0,0,48,32,Design:Design.MapMazeAcross),false)==ArchitecturalRelief.Finish.Blades,
            "maze leaves shade a single level top across the painted crown");
        check(crossHedge.Hit(17,5,out float hedgeCap,out _) && hedgeCap>16 &&
            !crossHedge.Hit(24,15,out _,out _) &&
            !crossHedge.BlocksColumn(24,crossHedge.RearDepth-10,3,13) &&
            crossHedge.BlocksColumn(17,crossHedge.RearDepth-7,3,13) &&
            ReferenceEquals(crossHedge.WorldFaces,crossHedge.Faces),
            "the painted hedge crown casts from the same mesh and leaves the full gap through the run");
        byte[] spiderInk=new byte[32*32];
        for(int y=5;y<23;y++)Array.Fill(spiderInk,(byte)1,y*32+12,10);
        spiderInk[8*32+3]=1;
        spiderInk[16*32+1]=1;
        spiderInk[24*32+28]=1;
        var spider=Builder.FitMazeSpider(spiderInk,(_,_)=>0xff6a8f5du);
        check(spider.Hit(16,10,out float abdomen,out _) && abdomen>13 &&
            spider.Hit(1,16,out float toe,out _) && toe<2.3f &&
            spider.Hit(28,24,out _,out _) && !spider.Hit(8,16,out _,out _) &&
            ReferenceEquals(spider.WorldFaces,spider.Faces),
            "the native spider raises its abdomen and places individual hinged legs without closing the gaps");
        byte[] hutInk=new byte[64*128];
        for(int y=3;y<110;y++)
        {
            int trim=y<32?32-y:3;
            Array.Fill(hutInk,(byte)1,y*64+trim,64-2*trim);
        }
        for(int y=110;y<127;y++)
        {
            Array.Fill(hutInk,(byte)1,y*64+14,4);
            Array.Fill(hutInk,(byte)1,y*64+45,4);
        }
        var hut=Builder.FitMazeWitchHut(hutInk,(_,_)=>0xff2957c1u);
        check(hut.Hit(32,5,out float ridge,out _) && ridge>74 &&
            hut.Hit(15,119,out _,out _) && hut.Hit(46,119,out _,out _) &&
            !hut.Hit(32,120,out _,out _) && !hut.BlocksColumn(32,hut.RearDepth-12,0,8) &&
            ReferenceEquals(hut.WorldFaces,hut.Faces),
            "the witch hut roof has one high ridge and the two painted claw supports leave air underneath");
        const int width=80,height=80;
        var owners=new int[width*height];
        for(int row=36;row<68;row++)Array.Fill(owners,2,row*width+18,48);
        var world=new WorldGeometry();
        var frame=new Frame(width,height,new byte[width*height*3],owners,new[]
        {
            new Sprite(Kind.Ground,0,0,width,height),
            new Sprite(Kind.Prop,16,30,64,64,Design:Design.MapMazeWitchHut),
            new Sprite(Kind.Prop,18,36,48,32,Design:Design.MapMazeAcross)
        },Array.Empty<System.Numerics.Vector2>()){World=world};
        var scene=new Scene(frame);
        var lens=OrbitLens.FromGame(width,height,default,default);
        var camera=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,lens);
        camera.Draw(scene);
        var physical=new System.Numerics.Vector3?[width*height];
        for(int row=37;row<64;row++)
        for(int col=19;col<64;col++)physical[row*width+col]=camera.SurfaceAt(col,row);
        world.Maze=true;
        camera.Draw(scene);
        int matched=0,changed=0;
        for(int row=37;row<64;row++)
        for(int col=19;col<64;col++)
        {
            if(physical[row*width+col] is not { } before || camera.SurfaceAt(col,row) is not { } after ||
                System.Numerics.Vector3.Distance(before,after)<.1f)continue;
            changed++;
            if(System.Numerics.Vector3.Distance(after,scene.Pick(col,row).Point)<.004f)matched++;
        }
        check(changed>0 && matched==changed,
            "native hedge paint wins across overlapping rows at 45 degrees");
    }
}
