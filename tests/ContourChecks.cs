using System.Numerics;

namespace StardewPBR;

internal static class ContourChecks
{
    public static void Run(Action<bool,string> check)
    {
        const int w=96,h=160;
        var cells=new TileInfo[w*h/256];
        for(int row=2;row<=6;row++)cells[row*6]=new(false,Walkable:true);
        cells[6*6+1]=new(false,CliffFoot:541);
        cells[6*6+2]=new(false,CliffFoot:539);
        cells[7*6+3]=new(false,CliffFoot:540);
        var art=new SpriteProfiles(w,h);
        // A rounded cap with a low projecting stone beside the path.
        for(int y=32;y<112;y++)
        for(int x=y<69?22:y<90?18:20;x<32;x++)
            art.Stone(x,y,90,y<50);
        art.Stone(16,48,150);
        int Lip(int x)=>48+(x-32)/2+x%4;
        int Toe(int x)=>108+(x-32)/2-x%5;
        var cols=Enumerable.Range(32,32);
        foreach(int x in cols)
        for(int y=Lip(x);y<Toe(x);y++)art.Stone(x,y,150);
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:cells){Profiles=art};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        check(land.CutGround(48*w+16) && land.Height(48*w+16)==0 &&
            land.Height(68*w+19)==0 && land.Height(90*w+19)==0,
            "open side follows the painted margin and ignores a detached pebble");
        check(scene.Pick(19,70).Point==new Vector3(19.5f,90,19.5f) &&
            scene.Pick(19,89).Point.Z==.5f,"a lower outcrop sits on the path independently of the crest");
        check(cols.All(x=>land.Height((Lip(x)-1)*w+x)==60 && land.Height(Toe(x)*w+x)==0 &&
            land.Height(Lip(x)*w+x)==59.5f && land.IsFace((Toe(x)-1)*w+x)),
            "a diagonal follows both pixel contours instead of a rectangular cap");
        check(cols.All(x=>Math.Abs(scene.Pick(x,79).Point.Y-(108+(x-32+.5f)/2))<.001f &&
            Vector3.Distance(scene.Pick(x,79).Normal,Vector3.Normalize(new Vector3(-.5f,1,0)))<.001f),
            "cutting the two ends preserves a continuous slant halfway up the rock");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(40,100,30));
        var mesh=Survey.Prepare(scene);
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,mesh);
        camera.Draw(scene);
        check(Enumerable.Range(16,48).All(x=>Enumerable.Range(32,96).All(y=>
            camera.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.005f)),
            "oblique bands and recessed end caps register exactly with cursor hits");
        foreach(int pitch in new[]{16,84})
        {
            var side=new Survey(w,h,new(12,pitch),false,new uint[w*h],null,lens,mesh);
            side.Draw(scene);
            check(!mesh.Ground.Any(p=>p.Unpainted && p.RockSide) &&
                Enumerable.Range(18,44).Any(x=>side.SurfaceAt(x,70)!=null),
                $"the exposed course is visible without a synthetic end cap at {pitch} degrees");
        }
        // A chipped toe on a long side return must not shift the centre
        // of the face or leave a vertical groove all the way to the rim.
        var sideArt=new SpriteProfiles(w,h);
        for(int y=32;y<112;y++)
        for(int x=y<57?22:18;x<32;x++)
            if(y<108-x%5)sideArt.Stone(x,y,90,y<50);
        var clipped=new Scene(frame with {Profiles=sideArt});
        check(Enumerable.Range(18,4).All(x=>clipped.Terrain!.CutGround(56*w+x) &&
            clipped.Pick(x,82).Point.Y==108 && clipped.Pick(x,82).Normal==Vector3.UnitY &&
            clipped.Terrain.CutGround((108-x%5)*w+x)),
            "a long side return keeps the exact toe and bends back to the common face");
        var hints=(TileInfo[])cells.Clone();
        hints[4*6+1]=new(false,SurfaceZ:12);
        check(new Scene(frame with {Tiles=hints}).Terrain!.Level(18,68)==12,
            "a height override stops automatic side trimming");
    }
}
