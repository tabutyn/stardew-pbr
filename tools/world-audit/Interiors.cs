using StardewPBR;

internal static class Interiors
{
    internal const string Header="Map\tStatus\tWalls\tTrim\tFixtures\tTriangles\tHeight\tGameRaised\tOrbitRaised\tDrawnLayers\tPatches\tGeometry\tStamps\tSourceIDs\tEmpty\tOverlays\tExposedFloorPixels\tWallFeet\tWallSeams";

    internal static void Audit(string name,xTile.Map map,Frame source,Dictionary<string,Sheet> sheets,bool fit)
    {
        var layers=new byte[source.Width*source.Height];
        var frame=InteriorFrame.Build(map,name,source,sheets.GetValueOrDefault,layers);
        var scene=new Scene(frame);
        var world=Survey.Prepare(scene);
        int w=scene.W,h=scene.H;
        var (walls,trim,fixtures,triangles,patches,height,geometry)=InteriorFrame.Measure(scene,world);
        for(int i=0;i<frame.Owner.Length;i++)
            if((uint)frame.Owner[i]>=scene.Proxies.Length || frame.Owner[i]>1 && layers[i]==0)
                throw new InvalidDataException($"Unassigned surface at {i%w},{i/w}");
        int View(Orbit view)
        {
            int width=Math.Min(w,768),depth=Math.Min(h,640);
            float scale=Math.Min(width/(float)w,depth/(float)h);
            var lens=new OrbitLens(width,depth,new(w*.5f,h*.5f,0),new(width*.5f,depth*.5f),scale);
            var camera=new Survey(w,h,view,false,new uint[width*depth],lens:lens,mesh:world,calibration:Reconstruction.Game);
            camera.Draw(scene);
            int raised=0;
            for(int y=0;y<depth;y++)
            for(int x=0;x<width;x++)
            {
                if(camera.SurfaceAt(x,y) is not { } point)continue;
                if(!float.IsFinite(point.LengthSquared()))throw new InvalidDataException("Non-finite depth hit");
                if(point.Z>2)raised++;
            }
            if(camera.DisplayedScene!=scene || Survey.Prepare(scene)!=world)
                throw new InvalidDataException("The camera replaced the published room");
            return raised;
        }
        int game=View(new(0,Reconstruction.Game.Pitch)),orbit=View(new(31,26));
        bool fragment=name.StartsWith("FarmHouse_",StringComparison.Ordinal) || name is "spouseRooms" or "RefurbishedSaloonRoom";
        string status=fragment?"fragment":frame.World.MineWallPaint!=null?"chamber":walls+trim==0?"fixtures":"room";
        FixtureChecks.Inspect(name,scene,fit);
        RoomChecks.CheckPanels(scene,fragment);
        var (stamps,ids,empty,overlays,floorPixels,feet,seams)=RoomChecks.Check(map,scene,world,sheets,layers);
        Console.WriteLine($"{name}\t{status}\t{walls}\t{trim}\t{fixtures}\t{triangles}\t{height:F1}\t{game}\t{orbit}\t{layers.Where(i=>i!=0).Distinct().Count()}\t{patches}\t{geometry}\t{stamps}\t{ids}\t{empty}\t{overlays}\t{floorPixels}\t{feet}\t{seams}");
        if(game==0 || orbit==0 || height<=2 || patches==0 || (triangles==0 && status!="chamber"))
            throw new InvalidDataException("Missing room geometry or no visible height in one camera");
        if(name is "FarmHouse1" or "FarmHouse2" or "FarmHouse1_marriage" or "FarmHouse2_marriage" &&
            (!frame.Sprites.Any(s=>s.Design==Design.KitchenSide) || !frame.Sprites.Any(s=>s.Design==Design.KitchenBack)))
            throw new InvalidDataException("An upgraded kitchen lost its side counter or rear cabinets");
        if(name=="FarmHouse")
        {
            int Owner(int x,int y)=>frame.Owner[(16*y+8)*w+x*16+8];
            var wall=frame.Sprites[Owner(5,1)];
            if(floorPixels!=480 || feet!=10 || seams!=47 || walls!=30 || trim!=44 || height!=45 || wall.Design!=Design.RoomWall ||
                wall.Width!=16 || wall.Height!=16 || Owner(5,1)==Owner(5,3) || Owner(5,5)!=0)
                throw new InvalidDataException("The FarmHouse lost its sprite-owned wall, trim or open floor");
            if(frame.World.OrbitMatte is not { } matte || !matte[6*16*w] || !matte[6*16*w+w-1] ||
                matte[6*16*w+5*16] || matte[11*16*w+3*16])
                throw new InvalidDataException("Unexpected FarmHouse side, floor or threshold coverage");
        }
    }
}
