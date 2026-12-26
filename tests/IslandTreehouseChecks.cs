using System.Numerics;

namespace StardewPBR;

internal static class IslandTreehouseChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(IslandTreehouseArt.Tile(2,0,782) && IslandTreehouseArt.Tile(7,7,1011) &&
            !IslandTreehouseArt.Tile(5,3,17) && !IslandTreehouseArt.Tile(4,6,125) &&
            IslandTreehouseArt.BackdropTile(23,12,978) && !IslandTreehouseArt.BackdropTile(23,12,977),
            "the native trunk and crown stay separate from the open doorway and stairs");
        check(IslandTreehouseArt.Step(21,11,944) && IslandTreehouseArt.Step(22,13,977) &&
            !IslandTreehouseArt.Step(23,13,977) && !IslandTreehouseArt.Step(22,14,29),
            "the short upper flight is distinct from the long boardwalk and side rails");

        const int w=64,h=80,left=320,top=160;
        var tiles=new TileInfo[w*h/256];
        for(int i=0;i<tiles.Length;i++)
        {
            int x=i%4,y=i/4;
            tiles[i]=new(false,TreehouseTread:x is 1 or 2 && y is >=1 and <=3,
                OrbitBackdrop:x is 0 or 3);
        }
        var rgb=Enumerable.Repeat((byte)93,w*h*3).ToArray();
        var scene=new Scene(new Frame(w,h,rgb,new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(left,top,w,h)));
        var land=scene.Terrain!;
        check(land.Support(22,16)==24 && land.Support(22,40)==12 &&
            land.Support(22,64)==0 && land.Support(55,40)==0,
            "the upper walkway climbs at 45 degrees and meets the lower planks flush");
        var output=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(30,44,12));
        var original=new Survey(w,h,new(0,45),false,output,null,lens,Survey.Prepare(scene));
        original.Draw(scene);
        check(original.SurfaceAt(5,43)==null && original.SurfaceAt(55,43)==null &&
            output[43*w+5]==0xff5d5d5d && output[43*w+55]==0xff5d5d5d &&
            original.SurfaceAt(24,43) is Vector3 p &&
            Vector3.Distance(p,scene.Pick(24,43).Point)<.003f,
            "the inspector keeps native background color without an invented ground hit");
        check(IslandTreehouseArt.LowerStep(21,15,221) && IslandTreehouseArt.LowerStep(22,28,254) &&
            !IslandTreehouseArt.LowerStep(22,15,221) && !IslandTreehouseArt.LowerStep(22,29,254) &&
            IslandTreehouseArt.StairWall(23,20,191) && !IslandTreehouseArt.StairWall(23,20,193),
            "the lower jungle stair identifies both tread panels and its attached side walls");
        check(IslandTreehouseArt.ConnectedHeight(176)==87 && IslandTreehouseArt.ConnectedHeight(224)==63 &&
            IslandTreehouseArt.ConnectedHeight(240)==63 && IslandTreehouseArt.ConnectedHeight(464)==0 &&
            IslandTreehouseArt.ConnectedHeight(288)==45 && IslandTreehouseArt.ConnectedHeight(349)==45 &&
            IslandTreehouseArt.ConnectedHeight(352)==42 &&
            IslandTreehouseArt.ConnectedHeight(461)==3 && IslandTreehouseArt.ConnectedHeight(458)==3,
            "the long flight has level landings and individual level treads with vertical risers");

        Scene Stair(int start,int length)
        {
            var stairTiles=new TileInfo[w*length/256];
            for(int i=0;i<stairTiles.Length;i++)
            {
                int x=i%4,y=start/16+i/4;
                bool tread=x is 1 or 2 && y is >=11 and <=28;
                bool side=x is 0 or 3 && y is >=14 and <=28;
                stairTiles[i]=new(false,TreehouseTread:tread,TreehouseLong:tread,TreehouseWall:side);
            }
            return new Scene(new Frame(w,length,new byte[w*length*3],new int[w*length],
                new[]{new Sprite(Kind.Ground,0,0,w,length)},Array.Empty<Vector2>(),Tiles:stairTiles,Area:new(left,start,w,length)));
        }

        var longView=Stair(160,320);
        var crop=Stair(192,64);
        check(Enumerable.Range(192,64).All(y=>longView.Pick(24,y-160).Point.Z==crop.Pick(24,y-192).Point.Z) &&
            longView.Terrain!.Support(24,16)==87 && longView.Terrain.Support(24,304)==0 &&
            longView.Terrain.Support(56,184)==longView.Terrain.Support(22,184),
            "camera crops keep world-space steps and attached side walls at their correct levels");
        var longLens=OrbitLens.FromGame(w,longView.H,Vector2.Zero,new(32,190,55));
        var longCamera=new Survey(w,longView.H,new(0,45),false,new uint[w*longView.H],null,longLens,Survey.Prepare(longView));
        longCamera.Draw(longView);
        check(Enumerable.Range(20,280).All(y=>longCamera.SurfaceAt(24,y) is Vector3 point &&
            Vector3.Distance(point,longView.Pick(24,y).Point)<.004f),
            "the original 45 degree camera shares the complete long stair's pick depths");
    }
}
