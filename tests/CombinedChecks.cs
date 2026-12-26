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
            new[]{sheet},tiles,FarmCliffs:true));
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
