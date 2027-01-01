using System.Numerics;

namespace StardewPBR;

internal static class BridgeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Span(int x,int y)=>y==0?x switch {0=>779,1=>780,2=>781,3=>782,_=>-1}:-1;
        int Path(int x,int y)=>x==0?y switch {0=>809,1=>834,2=>859,3=>884,_=>-1}:-1;
        check(Terrain.TimberShoulder(0,-1,Span)==Dry.S && Terrain.TimberShoulder(3,1,Span)==Dry.N &&
            Terrain.TimberShoulder(1,0,Path)==Dry.W && Terrain.TimberShoulder(-1,3,Path)==Dry.E,
            "wet shoulder meshes join the dry end grain on all four plank orientations");
        check(Terrain.TimberShoulder(2,-1,Span)==0 && Terrain.TimberShoulder(1,1,Path)==0 &&
            Terrain.TimberShoulder(3,1,(x,y)=>x==3 && y==0?782:-1)==0,
            "neither open channels nor isolated end tiles can raise a wet shoulder");
        check(Terrain.OnSpur(1322,470) && Terrain.OnSpur(1518,526) && !Terrain.OnSpur(1322,449) &&
            !Terrain.OnSpur(1518,524),"the high spur begins at its rear lip without raising the lake approach");
        const int w=96,h=96;
        var tiles=Enumerable.Repeat(new TileInfo(true),w*h/256).ToArray();
        var owners=new int[w*h];
        var profile=new SpriteProfiles(w,h);
        for(int y=32;y<64;y++)
        for(int x=32;x<64;x++)
        {
            tiles[y/16*6+x/16]=new(true,true,TimberDeck:true);
            profile.DeckSample(x,y,x!=48);
            if(x!=48)owners[y*w+x]=1;
        }
        owners[44*w+36]=2; // foliage hiding a board
        var frame=new Frame(w,h,new byte[w*h*3],owners,new[]{
            new Sprite(Kind.Water,0,0,w,h),new Sprite(Kind.Wood,32,32,32,32),
            new Sprite(Kind.Grass,36,44,1,1)},Array.Empty<Vector2>(),Tiles:tiles){Profiles=profile};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        int plank=45*w+47;
        check(!scene.Water!.Receiver(plank) && scene.Water.SurfaceAt(plank,-8) &&
            !scene.Water.SurfaceAt(plank,0) && !scene.Water.SurfaceAt(plank,-7),
            "orbit can see under a plank while the original camera sees the solid deck");
        check(CursorRipples.Wet(scene,new(47.5f,37.5f,-8)) &&
            !CursorRipples.Wet(scene,new(47.5f,45.5f,0)),
            "a ripple under a board stays at river height");
        frame.Rgb[(45*w+15)*3+2]=217;
        frame.Rgb[(45*w+47)*3]=180;
        check(OrbitArt.River(scene,47,45,-8)==0xffd90000u &&
              OrbitArt.River(scene,47,45,12)!=0xffd90000u,
              "rotating below a board reveals the adjacent river at its own level");
        check(ShoreFit.BridgeBank(809,1244) && !ShoreFit.BridgeBank(834,1269) &&
            !ShoreFit.BridgeBank(859,1269) && !ShoreFit.BridgeBank(860,1269),
            "transverse and repeating boards pass over submerged stone without cutting its outline");
        int Boards(int x,int y)=>x==1?y switch {0=>809,4=>884,>0 and <4=>834,_=>-1}:-1;
        check(Enumerable.Range(1,3).All(y=>Terrain.TimberSpan(1,y,5,Boards)) &&
            !Terrain.TimberSpan(1,1,4,Boards) && !Terrain.TimberSpan(1,1,5,(_,_)=>834),
            "a vertical bridge can have multiple middle boards but still needs both ends");
        check(Enumerable.Range(32,32).All(x=>scene.FootSupport(x,45)==0) &&
            scene.FootSupport(27,45)==-8,"a foot spans plank gaps without lifting the water beyond the deck");
        check(land.Planks.Count()==31*32 && land.Plank(44*w+36) && !land.Plank(44*w+48),
              "bridge uses board coverage behind a foreground object and keeps the open slot");
        check(scene.Pick(47,45).Point.Z==0 && scene.Pick(48,45).Point.Z==-8 &&
              land.FloorAt(45*w+47)==-8 && land.Bed(45*w+47)==-8,
              "plank, water and submerged shadow floor have independent heights");
        check(land.BlocksDeck(47.5f,43,-8,new(0,0,25)) &&
             !land.BlocksDeck(48.5f,43,-8,new(0,0,25)) &&
              land.BlocksDeck(49.5f,43,12,new(0,0,-25)),
              "steep rays hit either side of a thin board and pass through a one-pixel slot");
        check(!land.BlocksDeck(10,43,-4,new(70,0,1)) &&
              !land.BlocksDeck(10,43,2,new(70,0,1)) &&
               land.BlocksDeck(10,43,-.5f,new(70,0,0)),
              "horizontal rays pass above and below the deck but strike its edge");
        var sky=Sky.At(765,1140,1200,0,0);
        var sun=new Sunlight(scene);
        // From row 70 (world Y=62) a sunbeam crosses the board at Y=55.
        float Sun(int x,Vector3 dir)=>sun.Visibility(70*w+x,sky with {Direction=Vector3.Normalize(dir)});
        check(Sun(47,new(0,-1,1))==0 && Sun(48,new(0,-1,1))==1 &&
              Sun(47,new(0,-1,.08f))==1,"sunlight falls through the gap and travels beneath the bridge");
        float Under(Vector3 dir,int x=47)
        {
            sun.BeginLive(sky with {Direction=Vector3.Normalize(dir)});
            return sun.CachedVisibility(70*w+x);
        }
        check(Under(new(0,-1,1))==0 && Under(new(0,-1,1),48)==1 &&
              Under(new(0,-1,.08f))==1 && Under(new(0,-1,1))==0,
              "cached terrain rays distinguish adjacent bridge gaps and reset as the sun moves");
        check(Enumerable.Range(360,1200).All(t=>{
            var dir=Sky.At(t,1140,1200,0,0).Direction;
            var span=Math.Max(Math.Abs(dir.X),Math.Abs(dir.Y));
            if(span<.01f)return Sunlight.RaySlope(dir)==dir;
            var slope=dir/span;
            var delta=Vector3.Abs(Sunlight.RaySlope(dir)-slope)*160;
            return Math.Max(Math.Max(delta.X,delta.Y),delta.Z)<.157f;
        }),"the maximum shadow-ray endpoint error stays below a sixth of a texel all day");
        var lit=new Lighting(scene);
        float Ray(int x,Vector3 delta)=>lit.Visibility(0,x,62,-8,delta,0);
        check(Ray(47,new(0,-22,22))==0 && Ray(48,new(0,-22,22))==1 &&
              Ray(47,new(0,-40,3))==1 && Ray(47,new(0,0,21))==0,
              "lantern shadows resolve a board, a slot, an underpass and a vertical ray");
        var cache=Survey.Prepare(scene);
        var vertices=cache.Ground.SelectMany(p=>new[]{p.A,p.B,p.C,p.D});
        check(vertices.All(p=>p.Z is 0 or -1 or -8) && cache.Ground.Any(p=>p.N==-Vector3.UnitZ) &&
              cache.Ground.All(p=>p.A.Z==-8?p.C.Z==-8:p.C.Z>=-1),
              "orbit closes the underside one pixel below the boards without walls down to water");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(48,48,0));
        var orbit=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,cache);
        orbit.Draw(scene);
        check(orbit.SurfaceAt(47,45)?.Z==0 && Math.Abs(orbit.SurfaceAt(48,45)!.Value.Z+8)<.001f,
              "orbit sees water through the bridge at the original art angle");
        var raised=tiles.Select(t=>t.Deck?t with {SurfaceZ=12}:t).ToArray();
        var high=new Terrain(frame,raised);
        check(high.BlocksDeck(47,55,4,new(0,0,18)) && !high.BlocksDeck(47,43,-8,new(0,0,16)) &&
              high.FloorAt(43*w+47)==-8,"a raised deck moves its shadow slab and leaves the river fixed");
    }
}
