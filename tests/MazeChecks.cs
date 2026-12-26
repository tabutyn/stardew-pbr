namespace StardewPBR;

internal static class MazeChecks
{
    internal static void Run(Action<bool,string> check)
    {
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
        check(MazeArt.Tile(Design.MapMazeTower,3,7,849) &&
            !MazeArt.Tile(Design.MapMazeTower,3,7,848) &&
            MazeArt.Tile(Design.MapMazeHands,1,1,561),
            "tower and hands bind only to the corresponding authored atlas cells");
        const int width=80,height=80,x=35,y=47;
        var owners=new int[width*height];
        owners[y*width+x]=2;
        var world=new WorldGeometry();
        var frame=new Frame(width,height,new byte[width*height*3],owners,new[]
        {
            new Sprite(Kind.Ground,0,0,width,height),
            new Sprite(Kind.Prop,16,16,64,64,Design:Design.MapMazeTower),
            new Sprite(Kind.Prop,18,36,48,32,Design:Design.MapMazeAcross)
        },Array.Empty<System.Numerics.Vector2>()){World=world};
        var scene=new Scene(frame);
        var lens=OrbitLens.FromGame(width,height,default,default);
        var camera=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,lens);
        camera.Draw(scene);
        var physical=camera.SurfaceAt(x,y);
        world.Maze=true;
        camera.Draw(scene);
        check(physical is { } before && camera.SurfaceAt(x,y) is { } after &&
            System.Numerics.Vector3.Distance(before,after)>.1f &&
            System.Numerics.Vector3.Distance(after,scene.Pick(x,y).Point)<.004f,
            "native hedge paint wins across overlapping rows at 45 degrees");
    }
}
