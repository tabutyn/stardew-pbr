using System.Numerics;

namespace StardewPBR;

internal static class IslandTreehouseChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(IslandTreehouseArt.Tile(2,0,782) && IslandTreehouseArt.Tile(7,7,1011) &&
            !IslandTreehouseArt.Tile(5,3,17) && !IslandTreehouseArt.Tile(4,6,125),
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
                OrbitBackdrop:x==0);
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
        check(original.SurfaceAt(5,43)==null && output[43*w+5]==0xff5d5d5d &&
            original.SurfaceAt(24,43) is Vector3 p &&
            Vector3.Distance(p,scene.Pick(24,43).Point)<.003f,
            "the inspector keeps native background color without an invented ground hit");
    }
}
