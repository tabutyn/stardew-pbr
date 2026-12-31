using System.Numerics;
using StardewPBR;

internal static class CombinedChecks
{
    public static void Run(Action<bool,string> check)
    {
        check(MapGeometry.ScreenFill(1,1,512,512) && MapGeometry.ScreenFill(-.998f,1,144,144)
            && !MapGeometry.ScreenFill(16,16,16,16) && !MapGeometry.ScreenFill(1,1,1,1),
            "weather fills cannot replace the map or bury the farmer");
        check(new[]{"spring","summer","fall","winter"}.All(season=>MapGeometry.PaintOnly($"maps/{season}_shadows")) &&
            MapGeometry.PaintOnly("loosesprites/cloudy_ocean_bg") &&
            !MapGeometry.PaintOnly("maps/spring_town") && !MapGeometry.PaintOnly("maps/island_tilesheet_1"),
            "seasonal shadow atlases and the distant backdrop do not generate solid geometry");
        const int w=256,h=192,n=w*h;
        var sheet=new Cutout(24,80,28,48);
        var terrain=new MapGeometry(w,h);
        var owner=new int[n];
        for(int y=32;y<80;y++)
        for(int x=20;x<28;x++)
        {
            sheet.Paint(x,y);
            owner[y*w+x]=1;
        }
        // A wall rendered after the tree establishes its final foundation.
        for(int y=12;y<108;y++)terrain.Side(419,44,y);
        terrain.Seat(sheet);
        var art=new List<Kind>{Kind.Ground,Kind.Canopy,Kind.Water};
        var shapes=new Dictionary<int,Sprite>{
            [0]=new(Kind.Ground,0,0,w,h),[1]=new(Kind.Canopy,20,32,8,48,sheet.Y+sheet.Lift),
            [2]=new(Kind.Water,112,96,96,64)};
        terrain.Join(owner,art,shapes,new[]{sheet});
        var tiles=new TileInfo[n/256];
        for(int y=96;y<160;y++)
        for(int x=112;x<208;x++)
        {
            tiles[y/16*(w/16)+x/16]=new(true);
            owner[y*w+x]=2;
        }
        var sprites=Enumerable.Range(0,art.Count).Select(i=>shapes[i]).ToArray();
        var foam=(int[])owner.Clone();
        for(int x=112;x<208;x++)
        {
            tiles[5*w/16+x/16]=new(true,Deck:x<128);
            foam[83*w+x]=2;
        }
        foam[125*w+170]=0;
        foam[125*w+171]=1;
        Terrain.RemoveFoam(w,h,foam,art,tiles,0);
        check(foam[125*w+170]==2 && foam[125*w+171]==1,
            "a brown fleck on open water cannot raise an island or erase foreground art");
        check(foam[83*w+150]==0 && foam[83*w+115]==2 && foam[96*w+150]==2,
            "pond foam does not create a duplicate wall or close a gap in a bridge");
        for(int x=112;x<208;x+=16)tiles[5*w/16+x/16]=default;
        var scene=new Scene(new Frame(w,h,new byte[n*3],owner,sprites,Array.Empty<Vector2>(),
            new[]{sheet},tiles,PlumbBanks:true){DetachedCliffs=true});
        check(sheet.Lift==32 && scene.Pick(24,79).Point.Z==32.5f && scene.Pick(24,80).Point.Z==32 &&
            scene.Pick(24,32).Point.Y==112,"late cliff edge seats the entire trunk on top of the shelf");
        check(scene.Pick(24,84).Point.Z==32 && scene.Pick(64,84).Point.Z==0 &&
            scene.Pick(144,116).Point.Z==-8 && scene.Pick(144,95).Point.Z==-7.5f &&
            scene.Water!.Receiver(116*w+144) && scene.Shore.Spans.Count==0,
            "raised farm edges, ordinary floor and a single recessed lake coexist");
        foreach(int angle in new[]{30,145,241})
        {
            var survey=new Survey(w,h,new Orbit(angle,62),false,new uint[n]);
            survey.Draw(scene);
            bool Hit(Vector3 point)
            {
                var at=survey.Project(point);
                var measured=survey.SurfaceAt((int)at.X,(int)at.Y);
                // For an upright sheet the quantized screen pixel can span
                // several rows in Z. Verify the actual plane and silhouette.
                if(point.Z>0)return measured is Vector3 q && Math.Abs(q.Y-112)<.01f &&
                    q.Z>=32 && q.Z<80 && sheet.Covers((int)q.X,(int)(q.Y-q.Z));
                return measured is Vector3 p && Vector3.Distance(p,point)<3;
            }
            check(Hit(new(24,112,56)) && Hit(new(160,112,-8)) && Hit(new(84,91,0)),
                "orbit sees tree above cliff, solid floor and water at "+angle+" degrees");
        }
        // Several neighboring art rows make a single narrow shelf.
        // Each row has its own silhouette, without a wall facing the
        // player at the boundary of every row group.
        var silhouette=new MapGeometry(w,h);
        var cliffOwner=new int[n];
        var cliffKinds=new List<Kind>{Kind.Ground};
        var cliffSprites=new Dictionary<int,Sprite>{{0,sprites[0]}};
        for(int y=17;y<100;y++)
            silhouette.Side(419,y<50?40:y<54?38:39,y);
        silhouette.Join(cliffOwner,cliffKinds,cliffSprites);
        var cliffScene=new Scene(new Frame(w,h,new byte[n*3],cliffOwner,
            Enumerable.Range(0,cliffKinds.Count).Select(i=>cliffSprites[i]).ToArray(),
            Array.Empty<Vector2>(),PlumbBanks:true){DetachedCliffs=true});
        var center=OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(40,70,0));
        var gameView=new Survey(w,h,new Orbit(0,45),false,new uint[n],null,center);
        gameView.Draw(cliffScene);
        check(Enumerable.Range(17,108).All(y=>Enumerable.Range(37,7).All(x=>
            gameView.SurfaceAt(x,y) is Vector3 pos && Vector3.Distance(pos,cliffScene.Pick(x,y).Point)<.001f)),
            "contiguous side shelves match the exact grass outline and produce no phantom front faces");
        foreach(float yaw in new[]{-64f,64f})
        {
            var orbit=new Survey(w,h,new Orbit(yaw,46),false,new uint[n],null,center);
            orbit.Draw(cliffScene);
            var screen=orbit.Project(new Vector3(24,72+32,32));
            check(orbit.SurfaceAt((int)screen.X,(int)screen.Y) is Vector3 hit && MathF.Abs(hit.Z-32)<.001f,
                $"the raised shelf remains continuous at yaw {yaw}");
        }
        // Both mesh pieces reach the same horizontal plane. The lower
        // rectangle id must not lose the overlapping grass pigment.
        var paintOwners=new int[n];
        int painted=44*w+30;
        paintOwners[painted]=2;
        var pigments=new byte[3*n];
        pigments[painted*3+1]=143;
        var painting=new Scene(new Frame(w,h,pigments,paintOwners,
            new[]{sprites[0],new Sprite(Kind.Ledge,10,30,35,20),new Sprite(Kind.Ledge,15,35,30,20)},
            Array.Empty<Vector2>(),PlumbBanks:true){DetachedCliffs=true});
        check(OrbitArt.Sample(painting,1,null,30,44)==OrbitArt.Rgb(painting.Frame,painted),
            "overlapping pieces of one level shelf share the original grass colour");
        var pool=new TileInfo[n/256];
        var bankOwner=new int[n];
        var bankArt=new[]{sprites[0],new Sprite(Kind.Ridge,64,32,48,64),sprites[2]};
        for(int y=5;y<9;y++)
        for(int x=4;x<7;x++)
        {
            pool[y*(w/16)+x]=new(true);
            for(int row=16*y;row<16*(y+1);row++)Array.Fill(bankOwner,2,row*w+16*x,16);
        }
        var rockArt=new SpriteProfiles(w,h);
        for(int y=32;y<91;y++)
        for(int x=64;x<112;x++)
        {
            bankOwner[y*w+x]=1;
            rockArt.Stone(x,y,96);
        }
        var bank=new Scene(new Frame(w,h,new byte[n*3],bankOwner,bankArt,Array.Empty<Vector2>(),
            Tiles:pool,PlumbBanks:true){DetachedCliffs=true,Profiles=rockArt});
        var courses=bank.Proxies[1];
        var bankCamera=new Survey(w,h,new Orbit(0,45),false,new uint[n],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(88,85,9)));
        bankCamera.Draw(bank);
        check(bank.Terrain!.Support(88,96)<0 && bank.Support(courses)==0 &&
            bank.Pick(88,87).Point.Z==courses.Intersect(88.5f,87.5f).Z &&
            bankCamera.SurfaceAt(88,87) is Vector3 at && Vector3.Distance(at,bank.Pick(88,87).Point)<.01f,
            "a bank at the foot of an authored cliff cannot lower its foundation or cut holes into the art");
        var building=new Sprite(Kind.Shed,16,8,64,66,74,30,Design.Shed);
        var surfaces=Enumerable.Repeat(new TileInfo(false,SurfaceZ:12),n/256).ToArray();
        var roof=new int[n];
        roof[23*w+39]=1;
        var lifted=new Scene(new Frame(w,h,new byte[n*3],roof,new[]{sprites[0],building},
            Array.Empty<Vector2>(),Tiles:surfaces));
        var proxy=lifted.Proxies[1];
        check(lifted.Pick(39,23).Point.Z==proxy.Intersect(39.5f,23.5f).Z+12 &&
            lifted.Blockers[80*w+40]>12 && lifted.Blockers[46*w+40]==0,
            "raised building moves its roof and shadow footprint exactly once");
    }
}
