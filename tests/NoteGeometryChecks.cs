using System.Numerics;

namespace StardewPBR;

internal static class NoteGeometryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=96,h=96;
        var tiles=new TileInfo[w*h/256];
        for(int y=2;y<4;y++)
        for(int x=2;x<5;x++)tiles[y*(w/16)+x]=new(true);
        var owners=new int[w*h];
        for(int y=32;y<64;y++)
        for(int x=32;x<80;x++)owners[y*w+x]=1;
        var frame=new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,FarmCliffs:true){Profiles=new(w,h)};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        var lip=scene.Pick(40,32);
        var foot=scene.Pick(40,39);
        var water=scene.Pick(40,40);
        check(lip.Form==Form.Bank && foot.Form==Form.Bank && lip.Point.Y==32 &&
            foot.Point.Y==32 && lip.Normal==Vector3.UnitY && foot.Normal==Vector3.UnitY &&
            lip.Point.Z==-.5f && foot.Point.Z==-7.5f,
            "natural farm banks are plumb from the grass lip to the water");
        check(water.Form==Form.Water && water.Point.Z==-8 &&
            Enumerable.Range(40,24).All(y=>land.Visible(y*w+40) && scene.Pick(40,y).Point.Z==-8) &&
            !land.Visible(32*w+40),
            "water remains a single level and vertical banks do not receive reflections");
        var mesh=Survey.Prepare(scene);
        check(mesh.Ground.Any(p=>p.A.Y==64 && p.B.Y==64 && p.N==-Vector3.UnitY &&
            Math.Min(p.A.Z,p.C.Z)==-8 && Math.Max(p.A.Z,p.C.Z)==0),
            "the opposite shore has a vertical wall too");

        var cliff=Proxy.Fit(new Sprite(Kind.Ridge,0,0,32,64));
        var profiles=new SpriteProfiles(64,96);
        var wall=profiles.CliffMesh(cliff)!;
        var front=wall.Faces.Where(f=>f.Normal.Y>.99f && Math.Abs(f.Normal.Z)<.01f).ToArray();
        check(front.Length>0 && front.All(f=>f.A.Y==f.B.Y && f.B.Y==f.C.Y) &&
            front.Any(f=>Math.Abs(f.A.Z-f.C.Z)>20),
            "unseen cliff faces remain vertical instead of falling back to an incline");

        var lintel=profiles.CliffMesh(Proxy.Fit(new Sprite(Kind.Ridge,0,0,32,64,CliffLintel:true)))!;
        check(lintel.Faces.All(f=>f.A.Z>=24 && f.B.Z>=24 && f.C.Z>=24),
            "an unobserved cave lintel leaves the passage beneath it open");

        var bowl=Builder.Make(Design.Bowl,32,32,Designs.Depth(Design.Bowl,32,32,32));
        var rim=bowl.Faces.Where(f=>f.Normal.Z>.9f).ToArray();
        check(Designs.Building("pet bowl",0)==Design.Bowl && rim.Length>0 &&
            bowl.Hit(5,25,out float platform,out _) &&
            bowl.Hit(24,6,out float dish,out _) && dish>platform,
            "the pet bowl sits on the back-right of its timber platform");
        check(bowl.Faces.Any(f=>Math.Abs(f.Normal.Z)<.99f &&
            Vector3.Dot(f.Normal,new Vector3(24,-12,0)-((f.A+f.B+f.C)/3))>0),
            "the inset dish has inward-facing walls");
    }
}
