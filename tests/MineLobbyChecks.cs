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
        var facets=hatch.WorldFaces;
        check(facets.Min(f=>f.A.Z)==-24 && facets.Max(f=>f.A.Z)==2 &&
              facets.Count(f=>f.Normal.Z==0 && f.Normal.X!=0 && f.Normal.Y!=0 && f.CastsShadow)==64 &&
              facets.Where(f=>f.Normal.Z>.999f && f.A.Z>-24 && f.A.Z<1).Select(f=>f.A.Z).Distinct().Count()==6,
            "a cylindrical down shaft has an inward lining and six individual ladder rungs below the rim");
        byte[] stencil=Enumerable.Range(0,256).Select(i=>(byte)(i<16 && i%16 is not (2 or 3 or 12 or 13)?0:1)).ToArray();
        var fitted=MineShaftMouth.Fit(hatch,stencil);
        check(Enumerable.Range(0,256).All(i=>fitted.Hit(i%16,i/16,out _,out _)==(stencil[i]!=0)) &&
            fitted.Hit(11,5,out float lower,out _) && lower<0 &&
            fitted.Hit(9,9,out float rung,out _) && rung< -3 &&
            ReferenceEquals(fitted.WorldFaces,hatch.WorldFaces),
            "mine 173 follows the native transparency including the marked rail and rung below ground without sealing the cylinder");
        var dropFrame=new Frame(48,48,new byte[48*48*3],new int[48*48],
            new[]{new Sprite(Kind.Ground,0,0,48,48),new Sprite(Kind.Prop,16,16,16,16,Design:Design.MapMineHatch)},
            Array.Empty<System.Numerics.Vector2>(),Tiles:new TileInfo[9]);
        var drop=new Scene(dropFrame);
        var cut=Survey.Prepare(drop).Ground;
        check(cut.Count(q=>q.A.X is >=16 and <=32 && q.A.Y is >=16 and <=32 &&
            Math.Abs(System.Numerics.Vector3.Distance(q.D,new(24,24,0))-7.5f)<.001f)==32 &&
            !cut.Any(q=>q.A.X<24 && q.A.Y<24 && q.C.X>24 && q.C.Y>24),
            "both the orbit and shadow ground stop at the circular lip without covering the descent");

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
