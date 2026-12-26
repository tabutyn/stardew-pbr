namespace StardewPBR;

internal static class MineLobbyChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(MineLobbyArt.Sheet(@"Maps\Mines\mine") && !MineLobbyArt.Sheet("Maps/Mines/mine_frost") &&
            MineLobbyArt.Tile(Design.MapMineElevator,1,1,96) && MineLobbyArt.Tile(Design.MapMineElevator,0,1,64) &&
            !MineLobbyArt.Tile(Design.MapMineElevator,0,0,48),
            "the mine lobby groups the elevator doors and call plate only on the native atlas anchors");
        check(MineLobbyArt.Tile(Design.MapMineHoist,3,1,51) && MineLobbyArt.Tile(Design.MapMineHoist,1,2,50) &&
            MineLobbyArt.Tile(Design.MapMineBoarded,1,2,163) && !MineLobbyArt.Tile(Design.MapMineHoist,3,2,239),
            "timber posts, pulley, and boarded shaft claim their own paint while leaving supplies independent");
        check(MineLobbyArt.Ink(Design.MapMineElevator,7,74,100,65,45) &&
            !MineLobbyArt.Ink(Design.MapMineElevator,2,72,100,65,45) &&
            !MineLobbyArt.Ink(Design.MapMineBoarded,34,129,100,65,45) &&
            MineLobbyArt.Ink(Design.MapMineBoarded,34,139,100,65,45),
            "mine fittings leave painted stone above and beside their true outlines");
        check(MineLobbyArt.Tile(Design.MapMineCart,1,1,224) && MineLobbyArt.Rail(226) &&
            MineLobbyArt.Rail(225) && MineLobbyArt.Rail(228) &&
            !MineLobbyArt.Rail(224) && !MineLobbyArt.Rail(218),
            "rail curves and straight sections seat at the mine floor independently of the cart");
        var hoist=Builder.Make(Design.MapMineHoist,64,64,19);
        check(hoist.Underside(14,9)>20 && hoist.Underside(6,9)==0 &&
            hoist.Column(14,9)>40 && hoist.Column(14,1)==0,
            "hoist piers reach the floor while the beams remain open underneath");
        var cart=Builder.Make(Design.MapMineCart,32,32,18);
        check(cart.Underside(16,9)>3 && cart.Column(16,9)<cart.Column(26,9) &&
            cart.Underside(8,3)<1,
            "the rail cart has an open bed, wheels at track height, and clearance under the floor");
        var hatch=Builder.Make(Design.MapMineHatch,16,16,16);
        check(hatch.Column(7,6)==0 && hatch.Column(1,6)>2 && hatch.Column(7,9) is >1 and <2,
            "the two low rungs and the rim leave the mine opening clear at floor height");

        const int width=32,height=64;
        var stone=new byte[width*height];
        for(int y=0;y<32;y++)
        for(int x=8;x<24;x++)
            stone[y*width+x]=y<5?MineLobbyArt.Void:MineLobbyArt.Rock;
        var frame=new Frame(width,height,Enumerable.Repeat((byte)35,width*height*3).ToArray(),
            new int[width*height],new[]{new Sprite(Kind.Ground,0,0,width,height)},
            Array.Empty<System.Numerics.Vector2>(),Tiles:new TileInfo[8]);
        frame.World.MineWallPaint=stone;
        var scene=new Scene(frame);
        var terrain=scene.Terrain!;
        var wall=scene.Pick(12,10);
        check(wall.Point.Z>18 && wall.Normal.Y>.9f && Math.Abs(wall.Screen.Y-10.5f)<.001f &&
            terrain.Support(12,32)==0 && scene.Pick(12,32).Point.Z==0,
            "the mine wall follows the game camera ray and meets the flat authored floor");
        check(terrain.OrbitBackdropAt(12,2) && !terrain.OrbitBackdropAt(12,10) &&
            !terrain.OrbitBackdropAt(12,32) && scene.Blocks(29*width+12,3,-1,false),
            "painted cave darkness creates no face and the real rock still stops a low ray");
    }
}
