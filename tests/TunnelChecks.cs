namespace StardewPBR;

internal static class TunnelChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int BusBack(int x,int y)=>(x,y) switch {(18,7)=>1054,(18,8)=>1056,(18,10)=>1053,(55,9)=>1054,_=>-1};
        check(TunnelArt.NativeBusStop(BusBack,(x,y)=>546) &&
              !TunnelArt.NativeBusStop(BusBack,(x,y)=>547) &&
              TunnelArt.BusRoad(7,1054) && !TunnelArt.BusRoad(11,1054) &&
              !TunnelArt.BusRoad(7,546),
            "the bus road is identified by native asphalt, without changing the surrounding cliffs");
        check(TunnelArt.Road(7,1680) && TunnelArt.Road(9,1082) &&
              !TunnelArt.Road(4,1705) && !TunnelArt.Road(12,1707) &&
              TunnelArt.Wall(6,1705,-1)==TunnelArt.North &&
              TunnelArt.Wall(12,-1,1681)==TunnelArt.South,
            "the tunnel keeps the roadway and cable on the floor between the two brick walls");
        check(TunnelArt.Ink(Design.MapTunnelLamp,0,0,200,200,200,255) &&
              !TunnelArt.Ink(Design.MapTunnelLamp,0,0,35,28,32,136) &&
              !TunnelArt.Ink(Design.MapTunnelPanel,2,3,50,38,23,255),
            "the lamp housing owns its metal and glass, independent of the painted bloom and bricks");

        var panel=Builder.Make(Design.MapTunnelPanel,16,32,6);
        check(panel.Hit(8,4,out float top,out _) && panel.Hit(8,11,out float bottom,out _) &&
              top>TunnelArt.Height(TunnelArt.North,84.5f) && bottom>TunnelArt.Height(TunnelArt.North,91.5f),
            "the mounted electrical panel stays in front of the same brick course through its height");

        const int width=32,height=240;
        var tiles=new TileInfo[2*(height/16)];
        for(int i=0;i<tiles.Length;i++)
        {
            int row=i/2;
            tiles[i]=new(false,false,SurfaceZ:row is >=7 and <=11?0:null,
                Section:Section.Resolve(0,row,row<7?TunnelArt.North:row>=12?TunnelArt.South:(byte)0));
        }
        var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<System.Numerics.Vector2>(),Tiles:tiles);
        var scene=new Scene(frame);
        var native=new Survey(width,height,new Orbit(0,45),false,new uint[width*height],null,
            OrbitLens.FromGame(width,height,default,default));
        native.Draw(scene);
        var mesh=Survey.Prepare(scene);
        int patch=mesh.AssetStart,id=0;
        var shadows=scene.World.Landscape.Value;
        bool match=true;
        foreach(var (asset,part,offset) in scene.Terrain!.Instances)
        {
            match&=asset.Key.Family==Section.Body && shadows[id].Model==part.Model && shadows[id++].Offset==offset;
            foreach(var p in part.Panels)
            {
                var q=mesh.Ground[patch++];
                match&=q.A==p.A+offset && q.B==p.B+offset && q.C==p.C+offset && q.D==p.D+offset;
            }
        }
        check(id>0 && match && patch==mesh.AssetEnd,
            "the orbit and shadow passes use the same indexed tunnel sections at identical offsets");
        var front=scene.Pick(12,78);
        check(front.Point.Z>25 && front.Normal.Y>.94f && scene.Pick(12,142).Point.Z==0 &&
              scene.Pick(12,209).Point.Z>20 &&
              native.SurfaceAt(12,78) is { } wall && Math.Abs(wall.Z-front.Point.Z)<.003f,
            "the tunnel's continuous brickwork rises beside the floor and matches the native camera");
    }
}
