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

        const int width=12,top=2,bottom=6;
        check(ReviewRiver.Art(3,top,width,top,bottom)==new ReviewRiver.Tile(1243,183,1182) &&
            ReviewRiver.Art(4,top,width,top,bottom)==new ReviewRiver.Tile(1244,184,1183) &&
            ReviewRiver.Art(8,top,width,top,bottom)==new ReviewRiver.Tile(1245,185,1184) &&
            ReviewRiver.Art(4,bottom-1,width,top,bottom)==new ReviewRiver.Tile(1246,259) &&
            ReviewRiver.NearLip(259) && !ReviewRiver.NearLip(184) &&
            !ReviewRiver.Wet(4,bottom,width,top,bottom) && !ReviewRiver.Wet(2,top,width,top,bottom),
            "the review yard uses native Riverland bank faces, corners and lips around the dry review path");

        var yardTiles=Array.ConvertAll(tiles,t=>t with {
            Material=t.Water?Kind.Water:Kind.Ground,
            WaterZ=t.Water?ReviewRiver.WaterLevel:null
        });
        var yardOwners=(int[])owners.Clone();
        yardOwners[63*w+40]=0; // Captured opaque sand on the native south lip.
        var yard=new Scene(frame with {Owner=yardOwners,Tiles=yardTiles,FarmCliffs=false,ReviewChannel=true});
        var yardMesh=Survey.Prepare(yard);
        check(Enumerable.Range(32,16).All(y=>yard.Pick(40,y).Point.Y==32 && yard.Pick(40,y).Normal==Vector3.UnitY) &&
            yard.Pick(40,48).Point.Z==ReviewRiver.WaterLevel && yard.Water.Receiver(48*w+40) &&
            !yard.Water.Receiver(47*w+40) && !yard.Water.Receiver(63*w+40) && yard.Pick(40,63).Point.Z==0,
            "the review channel drops a full tile to reflective water while the banks and painted lip stay dry");
        check(yardMesh.Ground.Any(p=>p.A.X==40 && p.A.Y==63 && p.B.Y==63 && p.N==-Vector3.UnitY) &&
            yardMesh.Ground.Any(p=>p.A.X==40 && p.A.Y==47 && p.C.Y==63 &&
                p.A.Z==ReviewRiver.WaterLevel && p.C.Z==ReviewRiver.WaterLevel && p.UnderDeck),
            "the hidden water reaches the foot of the vertical near bank in orbit");
        check(yardMesh.Ground.Any(p=>p.A.X==40 && p.A.Y==63 && p.B.Y==64 &&
            p.A.Z==ReviewRiver.WaterLevel && p.C.Z==0 && p.N==-Vector3.UnitX),
            "the painted lip's side closes vertically at the actual edge instead of stretching toward a water texel");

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

        NorthCrest(check);
        OrchardFruit(check);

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

    static void NorthCrest(Action<bool,string> check)
    {
        const int w=160,h=160,top=64,toe=126,grass=69;
        var geometry=new MapGeometry(w,h);
        var profiles=new SpriteProfiles(w,h);
        // Same Buildings-layer course as the pinned wall, translated to a
        // small map. The cave and two side tiles identify the connected shelf.
        for(int y=0;y<4;y++)
        {
            for(int x=1;x<=3;x++)
                if(x!=2 || y==0)geometry.Register(1633+x-1+25*y,x,4+y);
            for(int x=4;x<=7;x++)geometry.Register(466+x-4+25*y,x,4+y);
        }
        geometry.Register(419,7,2);
        geometry.Register(444,7,3);
        for(int x=16;x<128;x++)
        for(int y=top;y<(x/16==2?top+16:toe);y++)profiles.Stone(x,y,120,y<grass);
        geometry.TraceCorners();
        var kinds=new List<Kind>{Kind.Ground};
        var sprites=new Dictionary<int,Sprite>();
        var owner=new int[w*h];
        geometry.Join(owner,kinds,sprites,profiles:profiles);
        var wall=sprites.Values.Single(s=>s.Kind==Kind.Ridge && s.X+s.Width==128);
        var mesh=profiles.CliffMesh(Proxy.Fit(wall))!;
        int column=120-wall.X;
        bool SameWorldY(int y,float toeY)
        {
            return mesh.Hit(column,y-wall.Y,out float z,out var normal) &&
                Math.Abs(y+.5f+z-toeY)<.001f && normal.Y>.99f;
        }
        check(wall.CliffRise==toe-grass &&
            Enumerable.Range(grass,toe-grass).All(y=>SameWorldY(y,toe)),
            "the marked northern wall rises vertically from the toe to the painted grass line");
        var shelf=sprites.Values.Single(s=>s.Kind==Kind.Ledge && s.X+s.Width==128 && s.Y==0);
        check(shelf.Level+MapGeometry.Lift==toe-grass && geometry.Base(120,60)==toe-grass,
            "the raised north shelf and its tree roots meet the top of the reconstructed cliff");
    }

    static void OrchardFruit(Action<bool,string> check)
    {
        const int w=64,h=96;
        var profiles=new SpriteProfiles(w,h);
        var tree=new Sprite(Kind.FruitTree,8,8,48,72);
        var stamp=profiles.Shape(1,8,8,48,72)!;
        for(int y=8;y<80;y++)
        for(int x=8;x<56;x++)stamp.Set(x,y,90);
        var fruit=new Cutout(24,43,8,8){OrchardFruit=true};
        fruit.Paint(24,40,0xff33ccff);
        var world=new WorldGeometry();
        world.Sign(2,fruit,32,78,false);
        world.ScenerySigns.Add(2);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h),tree,new Sprite(Kind.Decor,24,40,1,1)},
            Array.Empty<Vector2>()){Profiles=profiles,World=world});
        var parent=scene.Proxies[1];
        check(parent.Mesh!=null && fruit.PlaneY-40-.5f>parent.Intersect(24.5f,40.5f).Z &&
            fruit.AnchorX==32 && fruit.AnchorY==78,
            "fruit sits ahead of the represented canopy while sharing the tree's ground support");
    }
}
