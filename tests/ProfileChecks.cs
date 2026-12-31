using System.Numerics;

namespace StardewPBR;

internal static class ProfileChecks
{
    static void MountainBoulders(Action<bool,string> check)
    {
        const string sheet="loosesprites/cursors";
        check(BoulderRelief.Match("Mountain",sheet,646,1218,48,80)==Boulder.MinePile &&
            BoulderRelief.Match("Mountain",sheet,439,1385,39,48)==Boulder.Glittering &&
            BoulderRelief.Match("Mountain",sheet,646,1218,16,16)==Boulder.None &&
            BoulderRelief.Match("Forest",sheet,439,1385,39,48)==Boulder.None,
            "mine rocks require the native location and exact atlas footprint");
        check(BoulderRelief.At(Boulder.MinePile,14,46)>BoulderRelief.At(Boulder.MinePile,26,46) &&
            BoulderRelief.At(Boulder.Glittering,29,30)>BoulderRelief.At(Boulder.Glittering,38,46),
            "the mine pile and glittering rock have distinct round shoulders");
        var profiles=new SpriteProfiles(100,128);
        var art=new Sprite(Kind.Rock,17,18,44,74);
        var stamp=profiles.Shape(0,15,16,48,80,Boulder.MinePile)!;
        bool Painted(int x,int y)=> x>=Math.Abs(y-30)/6 && x<43-Math.Abs(y-42)/8 &&
            !(x is >=21 and <=24 && y is >=41 and <=43);
        for(int y=0;y<art.Height;y++)
        for(int x=0;x<art.Width;x++)
            if(Painted(x,y))stamp.Set(x+art.X,y+art.Y,112);
        var proxies=Proxy.Build(new[]{art});
        profiles.Fit(proxies,false);
        var mesh=proxies[0].Mesh!;
        check(proxies[0].Form==Form.Stone && Enumerable.Range(0,art.Width*art.Height).All(i=>
            mesh.Hit(i%art.Width,i/art.Width,out _,out _)==Painted(i%art.Width,i/art.Width)),
            "boulder volumes retain the complete 45 degree outline and its holes");
        check(mesh.Hit(23,73,out float foot,out _) && foot<=1 &&
            mesh.Faces.Any(f=>f.Normal.Y<-.25f) && mesh.Faces.Any(f=>f.Normal.X>.65f) &&
            Enumerable.Range(0,mesh.Depth).Count(y=>mesh.Column(20,y)>0)>12,
            "boulders sit at their painted foot and cast shadows from a deep volume");
        var blockage=new SpriteProfiles(39,48);
        var block=blockage.Shape(0,0,0,39,48,Boulder.Glittering)!;
        for(int y=0;y<48;y++)
        for(int x=0;x<39;x++)block.Set(x,y,112);
        var inlet=Proxy.Build(new[]{new Sprite(Kind.Rock,0,0,39,48)});
        blockage.Fit(inlet,false);
        var plug=inlet[0].Mesh!;
        check(plug.Hit(19,11,out float crown,out _) && crown+Terrain.DefaultWater>=33 &&
            plug.Hit(19,47,out float bed,out _) && bed<=1 &&
            plug.ForwardDepth==-Terrain.DefaultWater,
            "a blocked stream seats its boulder on the submerged bed and into the arch above it");
    }

    static void MountainPortal(Action<bool,string> check)
    {
        const string sheet="maps/spring_outdoorstilesheet";
        check(MinePortal.Tile("Mountain",sheet,53,3,128,304) &&
            MinePortal.Tile("Mountain",sheet,55,5,160,336) &&
            !MinePortal.Tile("Mountain",sheet,52,3,128,304) &&
            !MinePortal.Tile("Forest",sheet,53,3,128,304),
            "the mine portal needs the matching native outdoor tile and position");
        check(MinePortal.Ink(13,30,68,21,40) && MinePortal.Ink(24,3,188,104,15) &&
            !MinePortal.Ink(24,29,188,104,15) && !MinePortal.Ink(28,33,24,16,2),
            "lit timber is distinct from darkness and dirt within the mine passage");
        var mesh=Builder.Make(Design.MapMinePortal,48,43,7);
        check(mesh.Hit(13,39,out var foot,out _) && foot<4 && mesh.Hit(33,36,out _,out _) &&
            mesh.Hit(24,3,out _,out _) && !mesh.Hit(24,23,out _,out _) &&
            !mesh.Hit(24,40,out _,out _) && !mesh.Hit(3,40,out _,out _),
            "the mine has two rooted posts and a supported lintel above a real opening");
        var art=new Cutout(24,43,48,43);
        bool Timber(int x,int y)=>(y is >=2 and <=5 && x is >=2 and <=45) ||
            (y is >=6 and <=41 && x is 12 or 13 or 33 or 34);
        for(int y=0;y<43;y++)
        for(int x=0;x<48;x++)
            if(Timber(x,y))art.Paint(x,y,0xff463013);
        var sprite=new Sprite(Kind.House,0,0,48,43,Design:Design.MapMinePortal);
        var frame=new Frame(48,43,new byte[48*43*3],new int[48*43],new[]{sprite},Array.Empty<Vector2>());
        frame.World.Paint[0]=art;
        var proxies=Proxy.Build(frame.Sprites);
        var original=proxies[0].Mesh!;
        SpriteSkin.Fit(frame,proxies);
        var shaped=proxies[0].Mesh!;
        check(Enumerable.Range(0,48*43).All(i=>shaped.Hit(i%48,i/48,out _,out _)==Timber(i%48,i/48)) &&
              shaped.WorldFaces.SequenceEqual(original.WorldFaces),
            "the exterior portal stencil preserves the native opening while retaining its physical posts and lintel");
        var height=new byte[64*64];var owner=new int[height.Length];
        var raised=new Dictionary<int,(int Owner,float Bottom)>();
        mesh.Stamp(1,8,52,0,64,64,height,owner,raised);
        int inside=50*64+8+23;
        check(height[inside]>35 && raised[inside].Bottom>=29 && !raised.ContainsKey(50*64+8+13),
            "the mine mouth admits low light beneath the lintel while the posts remain solid");
    }

    static void CaveLintel(Action<bool,string> check)
    {
        const int w=80,h=112;
        var map=new MapGeometry(w,h);
        var art=new SpriteProfiles(w,h);
        var owner=new int[w*h];
        var kinds=new List<Kind>{Kind.Ground,Kind.Ridge};
        var models=new Dictionary<int,Sprite>();
        for(int row=0;row<4;row++)
        for(int col=0;col<3;col++)
        {
            if(col==1 && row>0)continue;
            map.Register(1633+col+row*25,col+1,row+1);
        }
        for(int y=16;y<80;y++)
        for(int x=16;x<64;x++)
        {
            if(x>=32 && x<48 && y>=32)continue;
            owner[y*w+x]=1;
            art.Stone(x,y,100,y<20);
        }
        map.TraceCorners();
        map.Join(owner,kinds,models,profiles:art);
        var lintel=models.Values.Single(s=>s.CliffLintel);
        var mesh=art.CliffMesh(Proxy.Fit(lintel))!;
        check(lintel.X==32 && lintel.Y==16 && lintel.Height==16 &&
            Enumerable.Range(0,256).All(i=>mesh.Hit(i%16,i/16,out _,out _)),
            "the cave lintel retains its painted face");
        check(mesh.Column(8,8)==32 && mesh.Underside(8,8)>0 &&
            mesh.Underside(8,8)<32 &&
            Enumerable.Range(32,48).All(y=>owner[y*w+40]==0),
            "the cave opening stays clear below the raised lintel");
    }

    static void NativeCaveLintel(Action<bool,string> check)
    {
        const int w=80,h=112,top=16;
        var map=new MapGeometry(w,h);
        var art=new SpriteProfiles(w,h);
        var owner=new int[w*h];
        var kinds=new List<Kind>{Kind.Ground,Kind.Ridge};
        var models=new Dictionary<int,Sprite>();
        for(int row=0;row<4;row++)
        for(int col=0;col<3;col++)
        {
            // In the stock map the middle of the second course is on
            // AlwaysFront. Registration sees that atlas tile as well.
            if(col==1 && row>1)continue;
            map.Register(1633+col+row*25,col+1,row+1);
        }
        int Bottom(int x)=>top+18+Math.Abs(x-39)/2;
        for(int y=top;y<80;y++)
        for(int x=16;x<64;x++)
        {
            if(x>=32 && x<48 && y>=Bottom(x))continue;
            owner[y*w+x]=1;
            art.Stone(x,y,100,y<top+4);
        }
        map.TraceCorners();
        map.Join(owner,kinds,models,profiles:art);
        var lintel=models.Values.Single(s=>s.CliffLintel);
        var mesh=art.CliffMesh(Proxy.Fit(lintel))!;
        check(lintel.Height==32 && Enumerable.Range(0,512).All(i=>
            mesh.Hit(i%16,i/16,out _,out _)==(top+i/16<Bottom(32+i%16))),
            "the native two-tile cave lintel retains its painted lower outline");
        check(Enumerable.Range(0,16).All(x=>mesh.Column(x,8)==32 && mesh.Underside(x,8)>=10 &&
              Enumerable.Range(Bottom(x+32),h-Bottom(x+32)).All(y=>owner[y*w+x+32]==0)),
            "the deeper painted lintel leaves a clear cave passage below it");
    }

    internal static void Run(Action<bool,string> check)
    {
        CaveLintel(check);
        NativeCaveLintel(check);
        CropShapes(check);
        OrchardShape(check);
        NativeOrchardVolumes(check);
        GroundedRoots(check);
        ForestCrown(check);
        NativeWildTreeProfiles(check);
        SeasonalWoodlandProfiles(check);
        DormantWoodlandProfiles(check);
        ResourceShapes(check);
        HollowLogProfile(check);
        NativeStumpProfile(check);
        NativeFieldStone(check);
        NativeOreProfiles(check);
        NativeGroundTufts(check);
        NativeGrassProfiles(check);
        MountainBoulders(check);
        MountainPortal(check);
        const int w=64,h=128;
        var tiles=new TileInfo[w*h/256];
        tiles[6*4+1]=new(false,CliffFoot:542);
        var art=new SpriteProfiles(w,h);
        int Top(int x)=>48+x%5;
        int End(int x)=>104+x%7;
        for(int x=16;x<32;x++)
        for(int y=Top(x);y<End(x);y++)art.Stone(x,y,(byte)(x%2==0?60:160));
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Twig,4,72,11,11),
            new Sprite(Kind.Bush,34,72,11,11),new Sprite(Kind.Brush,48,72,11,11)};
        var owner=new int[w*h];
        bool Painted(int x,int y,bool twig)=>twig?Math.Abs(x-y)<2 || x+y==10:
            (x-5)*(x-5)+(y-5)*(y-5)<=25 && (x!=6 || y!=4);
        for(int k=1;k<=3;k++)
        {
            var s=sprites[k];
            var stamp=art.Shape(k,s.X,s.Y,11,11)!;
            for(int y=0;y<11;y++)
            for(int x=0;x<11;x++)
                if(Painted(x,y,k==1)){
                    stamp.Set(s.X+x,s.Y+y,145);
                    if(x!=3)owner[(y+s.Y)*w+x+s.X]=k;
                }
        }
        var frame=new Frame(w,h,new byte[3*w*h],owner,sprites,Array.Empty<Vector2>(),Tiles:tiles){Profiles=art};
        var scene=new Scene(frame);
        var t=scene.Terrain!;
        var cols=Enumerable.Range(16,16);
        check(cols.All(x=>!t.IsFace((Top(x)-1)*w+x) && t.Traced(Top(x)*w+x)
            && t.Traced((End(x)-1)*w+x) && !t.IsFace(End(x)*w+x)),
            "cliff lip and toe follow independent opaque sprite edges at every column");
        check(cols.All(x=>t.Height(42*w+x)==60 && t.Height(114*w+x)==0),
            "jagged contour leaves levels unchanged on both sides");
        check(cols.All(x=>Enumerable.Range(Top(x),End(x)-Top(x)).All(y=>{
            int i=y*w+x;
            var e=t.Edges(i);
            var pt=scene.Pick(x,y);
            return e.Top>e.Bottom && (y+1==End(x)||e.Bottom==t.Edges(i+w).Top) &&
                Math.Abs(pt.Screen.Y-y-.5f)<.001f && Math.Abs(pt.Normal.Length()-1)<.001f;
        })),"vertical profiles share vertices, unit normals and the art projection");
        check(cols.All(x=>scene.Pick(x,Top(x)).Point.Y==Top(x)+60 &&
            scene.Pick(x,Top(x)+1).Point.Y==Top(x)+60 && scene.Pick(x,Top(x)).Normal==Vector3.UnitY),
            "every painted rim pixel starts with a vertical drop");
        check(cols.All(x=>scene.Pick(x,78).Point.Y==108 && scene.Pick(x,78).Normal==Vector3.UnitY),
            "rim detail fades into a smooth vertical face below the shoulder");
        var alternate=new SpriteProfiles(w,h);
        foreach(int x in cols)
        for(int y=Top(x);y<End(x);y++)alternate.Stone(x,y,(byte)(x==19?245:30));
        var changed=new Scene(frame with {Profiles=alternate});
        int mark=78*w+18;
        check(changed.Pick(18,78)==scene.Pick(18,78) && changed.Normal[mark].X<-.3f &&
              changed.Review(mark,DisplayMode.SurfaceNormals)==Scene.EncodeNormal(changed.Normal[mark]),
              "a painted seam changes the normal map but never displaces the contact");
        check(cols.All(x=>Enumerable.Range(Top(x),End(x)-Top(x)).All(y=>
              scene.Height[y*w+x]==changed.Height[y*w+x] && float.IsFinite(changed.Normal[y*w+x].X))),
              "changing stone brightness cannot emboss the wall geometry");
        check(cols.All(x=>scene.Blockers[(Top(x)+59)*w+x]==60),"cliff blockers track each column at the rim");
        var front=new SpriteProfiles(w,h);
        for(int x=16;x<32;x++)
        for(int y=44;y<108-(x-16);y++)front.Stone(x,y,100,y<48+x%6);
        var shaped=new Scene(frame with {Profiles=front}).Terrain!;
        check(cols.All(x=>shaped.Traced((48+x%6)*w+x) && !shaped.IsFace((47+x%6)*w+x)),
            "the turf lip is independent of the opaque tile boundary");
        check(cols.All(x=>shaped.Traced((107-(x-16))*w+x) && !shaped.IsFace((108-(x-16))*w+x)),
            "front notches cut back to the last stone even beyond half a tile");
        var underLight=new uint[w*h];
        var normalView=new Survey(w,h,new Orbit(23,36),true,underLight,null,
            OrbitLens.FromGame(w,h,Vector2.Zero,changed.Pick(18,78).Point));
        normalView.Draw(changed);
        var encoded=Scene.EncodeNormal(changed.Normal[mark]);
        check((underLight[mark]&255)==(uint)encoded.X && ((underLight[mark]>>8)&255)==(uint)encoded.Y,
            "the rotated normals inspector samples the same stone normal as the lit scene");
        var custom=(TileInfo[])tiles.Clone();
        custom[4*4+1]=new(false,SurfaceZ:17);
        var authored=new Scene(frame with {Tiles=custom});
        check(authored.Height[68*w+17]==17 && !authored.Terrain!.Traced(68*w+17),
            "sprite profiling preserves a custom height override");
        for(int k=1;k<=3;k++)
        {
            var proxy=scene.Proxies[k];
            var m=proxy.Mesh!;
            check(proxy.Solid && !scene.Sheets.Any() && m!=null,$"{proxy.Art.Kind} has a solid proxy");
            check(Enumerable.Range(0,121).All(i=>m!.Hit(i%11,i/11,out _,out _)==Painted(i%11,i/11,k==1)),
                $"{proxy.Art.Kind} preserves forks, holes and pixels behind an occluder");
            check(m!.Faces.All(f=>Math.Abs(f.Normal.Length()-1)<.001f) &&
                m.Faces.Any(f=>f.Normal.Y+f.Normal.Z<-.1f) && m.Faces.Any(f=>f.Normal.Y+f.Normal.Z>.1f),
                $"{proxy.Art.Kind} has finite outward faces on both sides");
            check(Enumerable.Range(0,w*h).Count(i=>scene.BlockerOwner[i]==k)>10,
                $"{proxy.Art.Kind} casts a shadow from a footprint with depth");
        }
        check(scene.Pick(9,77).Point.Z<scene.Pick(39,77).Point.Z,
            "fallen branches hug the floor below the bush canopy");
        var cache=Survey.Prepare(scene);
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,changed.Pick(18,78).Point);
        var pixels=new uint[w*h];
        var survey=new Survey(w,h,new Orbit(0,45),false,pixels,null,lens,cache);
        survey.Draw(scene);
        check(cols.All(x=>Enumerable.Range(Top(x),End(x)-Top(x)).All(y=>
            survey.SurfaceAt(x,y) is Vector3 point &&
            Vector3.Distance(point,scene.Pick(x,y).Point)<.002f)),
            "inspector and cursor agree through the full painted rock profile");
        check(Enumerable.Range(0,w*h).Where(i=>owner[i]>0).All(i=>
            survey.SurfaceAt(i%w,i/w) is Vector3 point &&
            Vector3.Distance(point,scene.Pick(i%w,i/w).Point)<.002f),
            "orbit and cursor share the twig and bush contact depths");
        var calibrated=new Survey(w,h,new Orbit(0,30),false,pixels,null,lens,cache,
            calibration:Reconstruction.Game);
        calibrated.Draw(scene);
        check(Enumerable.Range(0,w*h).Where(i=>owner[i]>0).All(i=>
            calibrated.SurfaceAt(i%w,i/w) is Vector3 point &&
            Vector3.Distance(point,scene.Pick(i%w,i/w).Point)<.002f),
            "the calibrated camera keeps visible sloped branch and leaf faces");
        var twig=scene.Proxies[1].Mesh!;
        var brush=scene.Proxies[3].Mesh!;
        check(twig.Center.Z+twig.Radius.Z<3.55f && brush.Center.Z+brush.Radius.Z<5.55f &&
              twig.WorldFaces.Any(f=>f.A.Z==0 && f.A.Y<-.5f) &&
              brush.WorldFaces.Any(f=>f.A.Z==0 && f.A.Y<-.5f),
            "low debris retains grounded branch contact and a rooted rosette centre");
        check(SpriteProfiles.CrystalDebris("(O)319") && SpriteProfiles.CrystalDebris("(O)321") &&
              !SpriteProfiles.CrystalDebris("(O)318") && !SpriteProfiles.CrystalDebris("(O)322"),
            "the three native crystal debris IDs stay separate from leafy variants");
        foreach(var angle in new[]{new Orbit(-28,76),new Orbit(29,22),new Orbit(147,39)})
        {
            var refPixels=new uint[w*h];
            var direct=new Survey(w,h,angle,false,refPixels,null,lens);
            direct.Draw(scene);
            var rotated=new Survey(w,h,angle,false,pixels,null,lens,cache);
            rotated.Draw(scene);
            // Cached flats merge coplanar triangles, changing only the
            // final rounding of their barycentric depth interpolation.
            check(pixels.SequenceEqual(refPixels) && rotated.Depth.Zip(direct.Depth)
                .All(q=>q.First==q.Second || MathF.Abs(q.First-q.Second)<.001f),
                $"cached profile batches preserve coverage at yaw {angle.Yaw}");
        }
        var moss=new SpriteProfiles(w,h);
        foreach(int x in cols)
        for(int y=42;y<End(x);y++)
            moss.Stone(x,y,100,y<Top(x) || y is 55 or 56 && x is >=18 and <=23);
        var clean=new Scene(frame with {Profiles=moss});
        check(cols.All(x=>clean.Terrain!.IsFace(Top(x)*w+x) &&
            !clean.Terrain.IsFace((Top(x)-1)*w+x) && clean.Terrain.IsFace(56*w+x)),
            "a clump of weeds below the turf cannot extend the upper landing");
        check(cols.All(x=>Enumerable.Range(64,31).All(y=>
            clean.Pick(x,y).Point.Y==108 && clean.Pick(x,y).Normal==Vector3.UnitY)),
            "a jagged rim and recessed toe share one plane through the whole cliff interior");
        moss.Stone(22,76,240);
        var facet=moss.RockNormal(22,78,Vector3.UnitY);
        check(facet.Z<-.15f && Math.Abs(facet.Length()-1)<.001f &&
            moss.RockNormal(21,77,Vector3.UnitY).X<0,
            "rock normals resolve broad forms and diagonal pixel detail on the same plane");

        var ends=new SpriteProfiles(w,h);
        int L(int y)=>y is >=18 and <27?4:1;
        int R(int y)=>y is >=27 and <34?12:15;
        bool OnWall(int x,int y)=>x>=L(y) && x<R(y) && y<63-x%7;
        for(int y=0;y<64;y++)
        for(int x=0;x<16;x++)
            if(OnWall(x,y))ends.Stone(16+x,48+y,120,y<3+x%4);
        var block=new[]{Proxy.Fit(new Sprite(Kind.Ridge,16,48,16,64))};
        ends.Fit(block,true);
        var wall=block[0].Mesh!;
        check(Enumerable.Range(0,64*16).All(i=>
            wall.Hit(i%16,i/16,out _,out _)==OnWall(i%16,i/16)),
            "both sides of a standard cliff stencil the open notches and the chipped foot");
        check(Enumerable.Range(4,8).All(x=>wall.Hit(x,36,out float z,out var n) &&
            wall.Hit(x,37,out float below,out var m) && Math.Abs(z-below-1)<.001f &&
            n==Vector3.UnitY && m==Vector3.UnitY),
            "the standard cliff stays vertical beneath each painted edge");
        var stampHeight=new byte[16*32];
        wall.Stamp(1,0,32,0,16,32,stampHeight,new int[stampHeight.Length]);
        check(Enumerable.Range(0,32).All(y=>stampHeight[y*16]==0 && stampHeight[y*16+15]==0),
            "empty left and right silhouettes cast no phantom shadow");

        var cliff=Proxy.Fit(new Sprite(Kind.Ridge,16,48,16,64));
        var solids=new[]{cliff};
        art.Fit(solids,true);
        check(solids[0].Mesh is { } rock && rock.Faces.Select(f=>f.A.X).Distinct().Count()==17 &&
            rock.Faces.Where(f=>f.A.Z==0).Select(f=>f.A.Y).Distinct().Count()>4,
            "standard farm solid samples more than one toe per tile");
    }

    private static void CropShapes(Action<bool,string> check)
    {
        var profiles=new SpriteProfiles(64,64);
        check(SpriteProfiles.CropShape("474",true)==SpriteProfiles.CropForm.Curd &&
              SpriteProfiles.CropShape("481",true)==SpriteProfiles.CropForm.Upright &&
              SpriteProfiles.CropShape("487",true)==SpriteProfiles.CropForm.Upright &&
              SpriteProfiles.CropShape("490",true)==SpriteProfiles.CropForm.Pumpkin &&
              SpriteProfiles.CropShape("PowdermelonSeeds",true)==SpriteProfiles.CropForm.Powdermelon &&
              SpriteProfiles.CropShape("302",true)==SpriteProfiles.CropForm.HopFrame &&
              SpriteProfiles.CropShape("SummerSquashSeeds",true)==SpriteProfiles.CropForm.Squash &&
              SpriteProfiles.CropShape("490",false)==SpriteProfiles.CropForm.Ordinary,
            "crop profiles distinguish grounded fruit, low leaves, stems and climbing frames at maturity");
        var plants=Proxy.Build(new[]{
            new Sprite(Kind.Plant,12,16,14,22),
            new Sprite(Kind.Trellis,32,16,14,22),
            new Sprite(Kind.Plant,12,49,4,3),
            new Sprite(Kind.Grass,32,44,14,14)
        });
        bool Leaf(int x,int y)=>y<10 && x>=2 && x<=11 &&
            (x!=4 || y!=6) || y>=10 && (x==5 || x==6 || x==9);
        for(int i=0;i<plants.Length;i++)
        {
            var art=plants[i].Art;
            var stamp=profiles.Shape(i,art.X,art.Y,art.Width,art.Height)!;
            for(int y=0;y<art.Height;y++)
                for(int x=0;x<art.Width;x++)
                    if(i==2 || Leaf(x,y))stamp.Set(art.X+x,art.Y+y,128);
        }
        profiles.Fit(plants,false);
        var crop=plants[0].Mesh!;
        var trellis=plants[1].Mesh!;
        check(Enumerable.Range(0,14*22).All(i=>
            crop.Hit(i%14,i/14,out _,out _)==Leaf(i%14,i/14) &&
            trellis.Hit(i%14,i/14,out _,out _)==Leaf(i%14,i/14)),
            "crop and trellis proxies preserve open gaps in the original projection");
        check(crop.Hit(7,5,out float leaf,out _) && trellis.Hit(7,5,out float climbing,out _) &&
            climbing>leaf && climbing<17,
            "the trellis is shallower and more upright than a broad leaf canopy");
        check(plants[2].Mesh!.Hit(2,1,out float shoot,out _) && shoot>0 &&
            plants[2].Mesh!.Faces.Any(f=>f.Normal.Z>.1f),"small sprouts have a lit top surface");
        var forms=new SpriteProfiles(32,32);
        var variants=new[]{SpriteProfiles.CropForm.LowHead,SpriteProfiles.CropForm.Upright,SpriteProfiles.CropForm.Deep};
        var formsMeshes=Proxy.Build(variants.Select(_=>new Sprite(Kind.Plant,0,0,14,22)).ToArray());
        for(int v=0;v<variants.Length;v++)
        {
            var stamp=forms.Shape(v,0,0,14,22,crop:variants[v])!;
            for(int y=0;y<22;y++)
            for(int x=0;x<14;x++)
                if(Leaf(x,y))stamp.Set(x,y,160);
        }
        forms.Fit(formsMeshes,false);
        var low=formsMeshes[0].Mesh!;var upright=formsMeshes[1].Mesh!;var deep=formsMeshes[2].Mesh!;
        check(low.Hit(7,5,out var head,out _) && upright.Hit(7,5,out var stalk,out _) &&
              head+5<stalk && deep.Faces.Min(f=>f.A.Y)<crop.Faces.Min(f=>f.A.Y)-2 &&
              formsMeshes.All(p=>Enumerable.Range(0,14*22).All(i=>p.Mesh!.Hit(i%14,i/14,out _,out _)==Leaf(i%14,i/14))),
            "low heads, vertical stems and deeper foliage volume keep the same painted stencil");

        // Asymmetric arms must not recenter the stem on the trimmed art.
        var cactus=new uint[16*32];
        for(int y=3;y<27;y++)
        for(int x=0;x<16;x++)
            if(x>=5 && x<=11 && (y>5 || Math.Abs(x-8)<=y-3) ||
                x<=2 && y is >=11 and <18 || x<6 && y is >=15 and <18 ||
                x==13 && y==6)cactus[y*16+x]=0xff45833c;
        var cactusForm=SpriteProfiles.CropShape("802",true);
        check(cactusForm==SpriteProfiles.CropForm.Cactus &&
              SpriteProfiles.CropShape("802",false)==SpriteProfiles.CropForm.Ordinary,
            "only a mature cactus gets the round stem");
        foreach(bool flip in new[]{false,true})
        {
            var plant=PropShape.Make(Kind.Plant,cactus,flip,cactusForm)!;
            var a=plant.Place(0,0);
            var body=plant.At(a).Mesh!;
            int center=(flip?7:8)-a.Left,edge=center+(flip?-3:3);
            int middle=body.RearDepth-4;
            check(body.NativeContacts && body.SeparateShadowParts &&
                body.Underside(center,middle)<.1f && body.Column(center,middle)>17 &&
                body.Column(center,middle)>body.Column(edge,middle)+1 &&
                body.BlocksColumn(center,middle-3,8,9) && body.BlocksColumn(center,middle+3,8,9) &&
                !body.BlocksColumn(edge,middle-3,8,9) && !body.BlocksColumn(edge,middle+3,8,9),
                $"cactus has a grounded cylinder with a curved shoulder and dome, mirrored {flip}");
            check(body.Hit(center,10,out float near,out _) && body.Hit(edge,10,out float side,out _) &&
                near>side+1 && body.Hit(center,15,out float lower,out _) && MathF.Abs(near-lower-5)<.01f,
                $"cactus sides stay vertical and curve around the trunk, mirrored {flip}");
            check(Enumerable.Range(0,512).All(i=>
                body.Hit(i%16-a.Left,i/16-a.Y+a.Height,out _,out _)==
                (cactus[i/16*16+(flip?15-i%16:i%16)]!=0)),
                $"cactus preserves the top detail and the gap inside its arm, mirrored {flip}");
            bool Across(int x,float z)=>plant.Blocks(new Vector3(x+.5f,-10,z),new Vector3(0,14,0));
            int arm=(flip?14:1)-a.Left;
            check(!Across(arm,2) && Across(arm,9) && Across(center,2),
                $"cactus shadows clear the space under the raised arm, mirrored {flip}");
            foreach(int sway in new[]{-24,24})
            {
                var tilted=PropShape.CropPose(false,cactus,flip,cactusForm,sway)!;
                var art=tilted.Place(-FieldGrowth.Pad,-FieldGrowth.Pad);
                var mesh=tilted.At(art).Mesh!;
                int shoulder=center+a.Left-art.Left+Math.Sign(sway)*4;
                check(mesh.Hit(shoulder,13-art.Y+art.Height,out float tip,out _) && tip>art.Y-14 &&
                    mesh.Hit(center+a.Left-art.Left,24-art.Y+art.Height,out float baseZ,out _) && baseZ>1,
                    $"cactus stem follows sway {sway} around the fixed root, mirrored {flip}");
            }
        }

        var fruitArt=new uint[16*32];
        for(int y=4;y<31;y++)
        for(int x=1;x<15;x++)
            if(y<20 && x is >=7 and <=9 || (x-8)*(x-8)+(y-25)*(y-25)<=36)
                fruitArt[y*16+x]=0xff3967a5;
        var fruit=PropShape.Make(Kind.Plant,fruitArt,false,SpriteProfiles.CropForm.GroundFruit)!;
        var solid=fruit.At(fruit.Place(0,0)).Mesh!;
        check(solid.NativeContacts && solid.ForwardDepth>0 &&
              solid.WorldFaces.Any(f=>f.A.Z==0 && f.Normal.Z<-.8f) &&
              solid.WorldFaces.Any(f=>f.A.Y>.5f && f.Normal.Y>.5f),
            "a ground fruit has a seated round body with depth in front of its separate leaves");
        foreach(string seed in new[]{"301","474","479","490","BroccoliSeeds","PowdermelonSeeds","SummerSquashSeeds"})
        {
            var profile=SpriteProfiles.CropShape(seed,true);
            var part=PropShape.CropPose(seed=="301",fruitArt,false,profile,0)!;
            var cropArt=part.Place(0,0);
            var m=part.At(cropArt).Mesh!;
            var physical=new Structure(m.WorldFaces,m.Width,m.Height,m.RearDepth,true,m.ForwardDepth);
            check(FieldGrowth.Sculpted(profile) && m.NativeContacts &&
                Enumerable.Range(0,512).All(i=>physical.Hit(i%16-cropArt.Left,i/16-cropArt.Y+cropArt.Height,out _,out _)==(fruitArt[i]!=0)),
                $"mature {seed} keeps the exact cutout through the physical surface");
        }
        foreach(string seed in new[]{"483","831"})
        {
            var blade=new uint[512];
            for(int y=0;y<30;y++)for(int x=7;x<=8;x++)blade[y*16+x]=0xff296c33;
            var form=SpriteProfiles.CropShape(seed,true);
            var still=PropShape.CropPose(false,blade,false,form,0)!;
            var left=PropShape.CropPose(false,blade,false,form,FieldGrowth.Sway(-.375f))!;
            var right=PropShape.CropPose(false,blade,true,form,FieldGrowth.Sway(.375f))!;
            var a=left.Place(-FieldGrowth.Pad,-FieldGrowth.Pad);
            var b=right.Place(-FieldGrowth.Pad,-FieldGrowth.Pad);
            check(a.Left<0 && b.Left+b.Width>16 && a.Covers(8,24) && b.Covers(8,24) &&
                  a.Width>still.Place(0,0).Width && a.Width==b.Width && left.Top>20,
                $"walking through {seed} moves the caster beyond the tile without moving its root");
        }
        var grass=plants[3].Mesh!;
        check(Enumerable.Range(0,14*14).All(i=>grass.Hit(i%14,i/14,out _,out _)==Leaf(i%14,i/14)) &&
            grass.Faces.Any(f=>f.Normal.Y>.2f) && grass.Faces.Any(f=>f.Normal.Y<-.2f),
            "grass blades keep their gaps and remain visible from either side");
        check(grass.Faces.Max(f=>-Math.Min(f.A.Y,Math.Min(f.B.Y,f.C.Y)))<8 &&
            grass.Faces.All(f=>f.A.Z>=0 && f.A.Y<=0), "grass volume stays close to its roots");
        var shadow=new byte[64*64];
        var owners=new int[shadow.Length];
        var openings=new Dictionary<int,(int Owner,float Bottom)>();
        crop.Stamp(1,12,38,0,64,64,shadow,owners,openings);
        check(openings.Count>0 && openings.All(p=>p.Value.Bottom>0 && p.Value.Bottom<shadow[p.Key]) &&
            Enumerable.Range(38*64,64).All(i=>shadow[i]==0),
            "crop shadows leave clear space under the raised leaves and stay behind the roots");
    }

    private static void OrchardShape(Action<bool,string> check)
    {
        check(TreeRelief.Orchard(240,80,48,64)==TreeRelief.OrchardPiece.Crown &&
              TreeRelief.Orchard(384,128,48,32)==TreeRelief.OrchardPiece.Trunk &&
              TreeRelief.Orchard(240,144,48,16)==TreeRelief.OrchardPiece.Litter &&
              TreeRelief.Orchard(144,80,48,64)==TreeRelief.OrchardPiece.Other,
            "native orchard layers distinguish the root and canopy from the painted litter");
        const int width=40,height=62;
        var profiles=new SpriteProfiles(80,80);
        var sprites=Proxy.Build(new[]{new Sprite(Kind.FruitTree,5,6,width,height)});
        var stamp=profiles.Shape(0,5,6,width,height)!;
        bool Paint(int x,int y)=>(x-19)*(x-19)+(y-19)*(y-19)<361 && !(x==13 && y==17) ||
            x>=18 && x<=21 && y>=29;
        for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                if(Paint(x,y))stamp.Set(5+x,6+y,170);
        profiles.Fit(sprites,false);
        var mesh=sprites[0].Mesh!;
        bool Covers(int i)=>mesh.Hit(i%width,i/width,out _,out _);
        check(Enumerable.Range(0,width*height).All(i=>Covers(i)==Paint(i%width,i/width)),
            "the orchard volume follows the crown outline, branch gaps and narrow roots");
        var points=mesh.Faces.SelectMany(f=>new[]{f.A,f.B,f.C}).ToArray();
        check(points.Where(p=>p.Z>30).Min(p=>p.Y)<-11.5f &&
            points.Where(p=>p.Z>30).Max(p=>p.Y)>10 &&
            points.Where(p=>p.Z<6).All(p=>Math.Abs(p.Y)<6),
            "the crown spreads on both sides of a slender trunk");
        var top=new byte[80*80];
        var owner=new int[top.Length];
        var gaps=new Dictionary<int,(int Owner,float Bottom)>();
        mesh.Stamp(1,5,68,0,80,80,top,owner,gaps);
        check(gaps.Keys.Any(i=>i/80>68 && top[i]>28 && gaps[i].Bottom>13) &&
            top[67*80+25]>0,
            "the canopy casts at height without putting an invisible wall around the trunk");
    }

    static void NativeOrchardVolumes(Action<bool,string> check)
    {
        var cherry=OrchardGeometry.Match(432,720,192,0,false);
        var mango=OrchardGeometry.Match(432,720,336,640,true);
        var banana=OrchardGeometry.Match(432,720,240,560,false);
        check(cherry.Species==OrchardSpecies.Cherry && mango is {Species:OrchardSpecies.Mango,Dormant:true,Mirror:true} &&
              banana.Species==OrchardSpecies.Banana && !OrchardGeometry.Match(432,720,192,480,false).Authored &&
              !OrchardGeometry.Match(400,720,192,0,false).Authored,
            "orchards select the known species, season and orientation only on the native sheet");
        bool Ink(int x,int y)=>y is >=2 and <=44 && Math.Abs(x-24)<20 && (x!=14 || y!=18) ||
            y>=45 && x is >=19 and <29;
        var mask=new byte[48*80];
        for(int y=0;y<80;y++)
        for(int x=0;x<48;x++)
            if(Ink(x,y))mask[y*48+x]=158;
        var crown=OrchardGeometry.Build(cherry,48,80,0,0,mask);
        var branch=OrchardGeometry.Build(mango,48,80,0,0,mask);
        var leaves=OrchardGeometry.Build(banana,48,80,0,0,mask);
        var stalk=OrchardGeometry.Build(banana with {Dormant=true},48,80,0,0,mask);
        check(crown.NativeContacts && branch.NativeContacts && branch.SeparateShadowParts &&
              branch.WorldFaces.SequenceEqual(branch.Faces) &&
              Enumerable.Range(0,mask.Length).All(i=>branch.Hit(i%48,i/48,out _,out _)==Ink(i%48,i/48)),
            "winter orchard silhouettes keep their open branches in the contact and shadow mesh");
        check(leaves.WorldFaces.Max(f=>f.A.Z)>stalk.WorldFaces.Max(f=>f.A.Z)+15 &&
              leaves.WorldFaces.Any(f=>f.A.Z==0) &&
              Enumerable.Range(0,leaves.Depth).Any(y=>leaves.Underside(10,y)>30),
            "the banana routes light below its wide leaves and keeps its dormant stalk rooted");

        const int w=96,h=128;
        var photo=new Cutout(10,100){ProxyOwner=1,Orchard=cherry};
        var owner=new int[w*h];
        for(int y=0;y<80;y++)
        for(int x=0;x<48;x++)
        {
            if(!Ink(x,y))continue;
            int u=x-14,v=y+20;
            photo.Paint(u,v,0xff1a6935);
            if(u>=0)owner[v*w+u]=1;
        }
        var art=new Sprite(Kind.FruitTree,-14,20,48,80);
        var profiles=new SpriteProfiles(w,h);
        var captured=profiles.CaptureTree(1,ref art,photo,owner);
        var world=new WorldGeometry();
        world.Paint[1]=photo;
        var panel=new Cutout(12,65,4,4){OrchardFruit=true};
        panel.Paint(12,63,0xff5600d9);
        world.Sign(2,panel,photo.X,photo.Y,false);
        world.ScenerySigns.Add(2);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],owner,
            new[]{new Sprite(Kind.Ground,0,0,w,h),art,new Sprite(Kind.Decor,0,0,0,0)},Array.Empty<Vector2>(),new[]{photo})
            {Profiles=profiles,World=world});
        var fruit=scene.Signs.First(s=>s.OrchardFruit);
        var leaf=scene.Pick(12,63);
        check(captured && scene.Proxies[1].Mesh?.NativeContacts==true && leaf.Owner==1 &&
              fruit.AnchorY==photo.Y && fruit.PlaneY>=MathF.Ceiling(leaf.Point.Y),
            "a clipped orchard crown keeps its planted anchor and supports its own fruit");
    }

    static void GroundedRoots(Action<bool,string> check)
    {
        const int w=30,h=48;
        var mask=new byte[48*96];
        for(int x=12;x<30;x++)for(int y=24;y<96-(x<16?6:x>25?2:0);y++)mask[y*48+x]=1;
        var foot=RootFoot.Trace(48,96,mask,16);
        check(foot is {X:21,Y:-3} && foot.Edge(13)==90 && foot.Edge(28)==94,
            "stem centre follows the asymmetric footprint on both ground axes");
        foreach(bool mirror in new[]{false,true})
        {
            var mesh=WildTreeGeometry.Build(new(WildTreeForm.Oak,mirror),48,96,0,0,mask);
            var vertices=mesh.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C}).ToHashSet();
            check(mesh.Hit(13,89,out var z,out _) && z<.7f && mesh.Hit(28,93,out z,out _) && z<.7f &&
                vertices.Contains(new Vector3(13,-6,0)) && vertices.Contains(new Vector3(28,-2,0)) &&
                mesh.WorldFaces.SequenceEqual(mesh.Faces),
                $"oak {(mirror?"mirrored":"normal")} drawn contacts and shadow geometry reach both root tips");
        }
        foreach(string species in new[]{"7","9"})
        {
            var young=WildTreeGeometry.Sapling(species,32);
            var seed=PropShape.Make(Kind.Seedling,Enumerable.Repeat(0xff335577u,512).ToArray(),true,sapling:young)!;
            var m=seed.At(seed.Place(0,0)).Mesh!;
            check(young!=default && WildTreeGeometry.Sapling(species,16)==default && m.NativeContacts &&
                m.WorldFaces.Any(f=>f.A.Z>=15) && m.WorldFaces.Any(f=>f.A.Z==0),
                $"young tree {species} has a separate rooted stem and raised crown");
        }
        var toe=new Vector3(57,-15,7);
        var roots=new Structure(new[]{new Facet(toe,toe+Vector3.UnitX,toe+Vector3.UnitY,Vector3.UnitZ)},
            96,112,32);
        var draped=RootFoot.Drape(roots,(x,y)=>x==57?2:3);
        check(Math.Abs(draped.Faces[0].A.Z-2.18f)<.001f && Math.Abs(draped.Faces[0].B.Z-3.18f)<.001f &&
            ArtCamera.Project(toe)==ArtCamera.Project(draped.Faces[0].A) && roots.Faces[0].A==toe,
            "neighbouring rear toes follow the visible lawn along their own rays without moving the atlas template");
        var solidRoot=new byte[48*96];
        for(int y=10;y<96;y++)for(int x=0;x<48;x++)
            if(y<67 || x>=16 && x<32 && (y>=82 || x>=20 && x<28))solidRoot[y*48+x]=1;
        var traced=WildTreeGeometry.Build(new(WildTreeForm.Maple),48,96,0,0,solidRoot);
        check(new[]{17,30}.All(x=>new[]{83,95}.All(y=>traced.Hit(x,y,out var z,out _) && z<.8f)) &&
              traced.Hit(24,83,out var bole,out _) && bole>6,
            "four toes meet the soil even when solid bark connects the rear tips to the front ones");
        foreach(var kind in new[]{Kind.Tree,Kind.FruitTree,Kind.Stump,Kind.Canopy})
        {
            var stamps=new SpriteProfiles(w,h);
            var proxy=Proxy.Build(new[]{new Sprite(kind,0,0,w,h)});
            var stamp=stamps.Shape(0,0,0,w,h)!;
            bool Ink(int x,int y)=>(x is >=11 and <=18 && y>=10) ||
                (x is >=6 and <=10 && y is >=35 and <=41) ||
                (x is >=19 and <=23 && y is >=33 and <=44);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                if(Ink(x,y))stamp.Set(x,y,160);
            stamps.Fit(proxy,false);
            var mesh=proxy[0].Mesh!;
            var points=mesh.Faces.SelectMany(f=>new[]{f.A,f.B,f.C});
            check(points.Any(p=>p.X==7 && p.Y==-6 && p.Z==0) &&
                  points.Any(p=>p.X==22 && p.Y==-3 && p.Z==0) &&
                  Enumerable.Range(0,w*h).All(i=>mesh.Hit(i%w,i/w,out _,out _)==Ink(i%w,i/w)),
                $"{kind} roots meet the floor at both painted tip rows without filling the surrounding gaps");
        }
    }

    private static void ForestCrown(Action<bool,string> check)
    {
        const int w=96,h=96,size=40;
        var profiles=new SpriteProfiles(w,h);
        var art=new Sprite(Kind.Canopy,16,16,size,60,Level:12);
        var tree=new Cutout(36,76,size,60,lift:12){ProxyOwner=1};
        var owner=new int[w*h];
        bool Painted(int x,int y)=>(x-19)*(x-19)+(y-19)*(y-19)<361 &&
            (x!=15 || y!=16) || (x is >=18 and <=21 && y>=29);
        int Index(int x,int y)=>(y+art.Y)*w+x+art.X;
        int ink=0;
        for(int y=0;y<art.Height;y++)
        for(int x=0;x<art.Width;x++)
            if(Painted(x,y))
            {
                ink++;
                tree.Paint(art.X+x,art.Y+y,0xff42762a);
                // A building in front covers several opaque canopy samples.
                if(x<26 || y>=28)owner[Index(x,y)]=1;
            }
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),art};
        var frame=new Frame(w,h,new byte[w*h*3],owner,sprites,Array.Empty<Vector2>(),new[]{tree})
            {Profiles=profiles};
        owner[Index(15,16)]=1;
        check(!profiles.CaptureTree(1,ref art,tree,owner) && new Scene(frame).Sheets.Contains(tree),
            "a missing visible canopy pixel retains the original textured sheet");
        owner[Index(15,16)]=0;
        check(profiles.CaptureTree(1,ref art,tree,owner),
            "a complete tree can be measured even when nearby art hides its crown");
        var scene=new Scene(frame);
        var proxy=scene.Proxies[1];
        var mesh=proxy.Mesh!;
        check(proxy.Solid && !scene.Sheets.Contains(tree),
            "fitted tree volume replaces the old sheet in the inspector and shadow scene");
        check(Enumerable.Range(0,art.Width*art.Height).All(i=>
            mesh.Hit(i%art.Width,i/art.Width,out _,out _)==Painted(i%art.Width,i/art.Width)),
            "coarse interior faces preserve ground and holes in the 45-degree projection");
        check(mesh.Faces.Length<ink*3 && mesh.Faces.Any(f=>Math.Abs(f.A.X-f.B.X)>=4),
            "the dense crown uses coarse interior faces and retains detailed margins");
        check(Math.Abs(scene.Pick(art.X+19,75).Point.Z-12.5f)<.6f &&
              scene.BlockerOwner[(76+12-1)*w+35]==1,
            "the trunk sits on its raised root and casts a shadow from the same contact");
        var top=new byte[w*h];
        var blockers=new int[w*h];
        var under=new Dictionary<int,(int Owner,float Bottom)>();
        mesh.Stamp(1,16,76,12,w,h,top,blockers,under);
        check(under.Any(q=>q.Key/w>90 && q.Value.Bottom>40),
            "the cast canopy records clearance underneath its forward lobes");
        var clipped=art with { Height=24 };
        var gap=new SpriteProfiles(w,h);
        check(gap.CaptureTree(1,ref clipped,tree,owner) && clipped.Y+clipped.Height==tree.Y,
            "cropping the visible tree must retain its full world root anchor");
        var edge=new Cutout(36,112,size,96){ProxyOwner=1};
        for(int y=16;y<112;y++)
        for(int x=35;x<=36;x++)edge.Paint(x,y,0xff525341);
        var edgeOwner=new int[w*h];
        edgeOwner[95*w+35]=1;
        var outside=new Sprite(Kind.Canopy,35,16,2,80);
        var over=new SpriteProfiles(w,h);
        check(over.CaptureTree(1,ref outside,edge,edgeOwner) && outside.Height==96 &&
            new Scene(frame with {Sprites=new[]{sprites[0],outside}, Owner=edgeOwner, Profiles=over})
                .Pick(35,95).Point.Z>16,
            "the last captured tree row uses the true root beyond the viewport");

        var complete=new Cutout(0,112,20,120){ProxyOwner=1,CompleteArt=true};
        for(int y=-8;y<112;y++)
        for(int x=-2;x<=1;x++)complete.Paint(x,y,0xff525341);
        var corner=new Sprite(Kind.Canopy,-10,-8,20,120);
        var cornerOwner=new int[w*h];
        cornerOwner[95*w]=1;
        var native=new SpriteProfiles(w,h);
        check(native.CaptureTree(1,ref corner,complete,cornerOwner) &&
            new Scene(frame with {Sprites=new[]{sprites[0],corner}, Owner=cornerOwner, Profiles=native})
                .Proxies[1].Mesh is { } completeMesh &&
            completeMesh.Hit(8,0,out _,out _) && completeMesh.Hit(10,119,out _,out _) &&
            !completeMesh.Hit(7,0,out _,out _),
            "a complete native canopy retains the same fitted mask beyond the top and side of the capture");
    }

    static void NativeWildTreeProfiles(Action<bool,string> check)
    {
        const int w=96,h=128,root=112;
        var mushroom=WildTreeGeometry.Match("terrainfeatures/mushroom_tree",144,160,96,0,48,96,false);
        var mystic=WildTreeGeometry.Match("terrainfeatures/mystic_tree",48,160,0,0,48,96,true);
        var palm=WildTreeGeometry.Match("terrainfeatures/tree_palm2",96,160,0,0,48,96,false);
        var fruit=palm with { Fruit=true };
        check(mushroom.Form==WildTreeForm.Mushroom && MapGeometry.TreeTexture("TerrainFeatures/Mystic_Tree") &&
              mystic is { Form:WildTreeForm.Mystic, Mirror:true } &&
              WildTreeGeometry.Match("terrainfeatures/tree_palm2",96,160,48,0,48,96,false)==fruit &&
              !WildTreeGeometry.Match("terrainfeatures/tree_palm2",96,160,0,96,16,32,false).Authored &&
              !WildTreeGeometry.Match("mods/tree_palm2",96,160,0,0,48,96,false).Authored,
            "only complete native wild tree crowns select a species mesh, including mirrored mystic and fruit palms");

        var stamps=new SpriteProfiles(w,h);
        var art=new Sprite(Kind.Tree,28,36,40,60);
        var tree=new Cutout(48,root){ProxyOwner=1,WildTree=mushroom};
        var owner=new int[w*h];
        bool Painted(int x,int y)=>y is >=36 and <68 && x is >=28 and <68 && x+y!=93 ||
            y is >=68 and <root && x is >=43 and <=52;
        for(int y=36;y<root;y++)
        for(int x=28;x<68;x++)
            if(Painted(x,y))
            {
                tree.Paint(x,y,0xff3158c9);
                // Foreground covers the trunk below the visible bounds.
                if(y<96)owner[y*w+x]=1;
            }
        bool captured=stamps.CaptureTree(1,ref art,tree,owner);
        var proxies=Proxy.Build(new[]{new Sprite(Kind.Ground,0,0,w,h),art});
        stamps.Fit(proxies,false);
        var cap=proxies[1].Mesh;
        check(captured && cap is { NativeContacts:true } && art.Y+art.Height==root &&
              Enumerable.Range(0,art.Width*art.Height).All(i=>
                cap.Hit(i%art.Width,i/art.Width,out _,out _)==Painted(art.X+i%art.Width,art.Y+i/art.Width)),
            "the cropped mushroom keeps its raised dome, rooted trunk and exact game-view silhouette");
        check(cap!=null && Enumerable.Range(0,cap.Depth).Any(y=>
                cap.Column(6,y)>53 && cap.Underside(6,y)>44) &&
              Enumerable.Range(0,cap.Depth).Any(y=>
                cap.Column(20,y)>55 && cap.Underside(20,y)<.1f),
            "light passes under the mushroom cap while the same ray height hits its grounded trunk");

        var mask=Enumerable.Repeat((byte)1,48*96).ToArray();
        var barren=WildTreeGeometry.Build(palm,48,96,0,0,mask);
        var coconuts=WildTreeGeometry.Build(fruit,48,96,0,0,mask);
        check(coconuts.WorldFaces.Length>barren.WorldFaces.Length &&
              coconuts.WorldFaces.Take(barren.WorldFaces.Length).SequenceEqual(barren.WorldFaces),
            "the native coconut frame adds separate fruit without shifting the rooting or fronds");
    }

    static void SeasonalWoodlandProfiles(Action<bool,string> check)
    {
        WildTreeProfile Match(string name,int width=144,int x=0)=>
            WildTreeGeometry.Match("terrainfeatures/"+name,width,160,x,0,48,96,false);
        var oak=Match("tree1_spring");
        var pine=Match("tree3_spring");
        var smallRain=Match("tree1_greenrain");
        var broadRain=Match("tree2_greenrain");
        check(oak.Form==WildTreeForm.Oak && Match("tree1_fall",x:96)==oak &&
              Match("tree2_summer").Form==WildTreeForm.Maple &&
              Match("tree8_spring",48).Form==WildTreeForm.Mahogany &&
              pine.Form==WildTreeForm.Pine && Match("tree3_winter",48)==pine &&
              Match("tree1_winter",48).Form==WildTreeForm.BareOak && !Match("tree1_summer",x:48).Authored,
            "native leafed, mossy and snowy woodland frames use calibrated crown forms");
        var mask=Enumerable.Repeat((byte)1,48*96).ToArray();
        Structure Build(WildTreeProfile profile)=>WildTreeGeometry.Build(profile,48,96,0,0,mask);
        var needles=Build(pine);
        var leaves=Build(oak);
        check(needles.NativeContacts && leaves.NativeContacts &&
              needles.WorldFaces.Count(f=>f.Normal.Z<-.1f && f.A.Z>=30)>60 &&
              !needles.WorldFaces.SequenceEqual(leaves.WorldFaces) &&
              Enumerable.Range(0,needles.Depth).Any(y=>needles.Underside(5,y)>30 &&
                  needles.Column(5,y)>needles.Underside(5,y)),
            "pine boughs descend in separate tiers and shade above open space alongside the trunk");
        var shorter=Build(smallRain);
        var fuller=Build(broadRain);
        check(smallRain.Form==WildTreeForm.RainOak && broadRain.Form==WildTreeForm.RainMaple &&
              fuller.WorldFaces.Length>shorter.WorldFaces.Length &&
              Enumerable.Range(0,fuller.Depth).Any(y=>fuller.Column(24,y)>55 && fuller.Underside(24,y)==0),
            "green rain maples add their low leaf curtain around the same rooted crown axis");

        var painted=new Cutout(24,96,48,96){WildTree=oak};
        const uint bark=0xff344872u;
        for(int y=12;y<96;y++)
        for(int x=4;x<44;x++)
            painted.Paint(x,y,y>65?bark:0xff1d1314u+(uint)(y<<8));
        var color=MachinePaint.From(painted,Design.None,new MachinePaint.LeafWrap(48,24,16,0,0));
        uint behind=color.Sample(new(24,-19,80),Vector3.UnitZ,out _);
        uint ahead=color.Sample(new(24,11,80),Vector3.UnitZ,out _);
        check(behind!=ahead && color.Sample(new(24,0,8),Vector3.UnitY,out _)==bark,
            "the crown top samples distinct native leaf rows and the trunk keeps its own bark");
    }

    static void DormantWoodlandProfiles(Action<bool,string> check)
    {
        WildTreeProfile Match(string name,int width=48,int x=0,bool mirror=false)=>
            WildTreeGeometry.Match("terrainfeatures/"+name,width,160,x,0,48,96,mirror);
        var oak=Match("tree1_winter");
        var rain=Match("tree1_greenrain_fall",144,96,true);
        var fern=Match("tree3_greenrain_winter");
        check(oak.Form==WildTreeForm.BareOak && rain is {Form:WildTreeForm.BareRainOak,Mirror:true} &&
              Match("tree2_greenrain_winter").Form==WildTreeForm.BareRainMaple &&
              Match("tree8_winter").Form==WildTreeForm.BareMahogany &&
              fern.Form==WildTreeForm.Fiddlehead && Match("tree3_greenrain_fall")==fern,
            "leafless hardwoods and the curled fern use only their native seasonal poses");
        var mask=new byte[48*96];
        for(int y=0;y<96;y++)
        for(int x=0;x<48;x++)
            if(x is >=22 and <=26 && y>=12 ||
                y is >=18 and <=68 && Math.Abs(x-24)==(68-y)/4)
                mask[y*48+x]=1;
        var branches=WildTreeGeometry.Build(oak,48,96,0,0,mask);
        check(branches.NativeContacts && branches.SeparateShadowParts &&
              branches.WorldFaces.SequenceEqual(branches.Faces) &&
              Enumerable.Range(0,mask.Length).All(i=>branches.Hit(i%48,i/48,out _,out _)==(mask[i]!=0)),
            "open winter forks use the same cut edges for camera contacts and the shadow mesh");

        var curled=WildTreeGeometry.Build(fern,48,96,0,0,mask);
        var curledFaces=curled.WorldFaces;
        check(curled.NativeContacts && !curledFaces.SequenceEqual(curled.Faces) &&
              curledFaces.Any(f=>f.A.Z==0 && Math.Abs(f.A.X-24)<5) &&
              curledFaces.Where(f=>f.A.Z>65).Select(f=>f.Normal.X).Min()<-.8f &&
              curledFaces.Where(f=>f.A.Z>65).Select(f=>f.Normal.X).Max()>.8f &&
              curledFaces.Where(f=>f.A.Z<47).Select(f=>f.A.X).Min()<15,
            "the fern has a rooted stem, separated side curls and a round coiled head");
    }

    static void HollowLogProfile(Action<bool,string> check)
    {
        var ink=new uint[32*32];
        for(int y=2;y<31;y++)
        for(int x=1;x<31;x++)
            if(Math.Abs(x+y-33)<10 && (x!=26 || y!=14))ink[y*32+x]=0xff3967a5;
        var body=PropShape.Resource(Kind.FallenLog,32,32,ink,wood:FieldWoodForm.HollowLog)!;
        var log=body.Place(20,32);
        var shell=body.At(log).Mesh!;
        check(log.Covers(37,48) && !log.Covers(46,46) &&
              shell.NativeContacts && shell.WorldFaces.Length<shell.Faces.Length &&
              shell.WorldFaces.Any(f=>f.A.Z==0 && f.A.Y<-.5f),
            "the log keeps its painted gaps and uses a separate grounded trunk for shadows");

        // Crop origin is (1,2). The physical cut face has an open
        // entrance along the trunk axis and solid wood at its back.
        var start=new Vector3(7.7f,1.75f,7.55f);
        var intoMouth=new Vector3(4.8f,-6f,-.63f);
        check(!body.Blocks(start,intoMouth) && body.Blocks(start,intoMouth*3) &&
              body.Blocks(start+Vector3.UnitZ*6.85f,intoMouth),
            "a ray enters the hollow log until it meets the back, while the rim blocks higher light");
    }

    static void NativeStumpProfile(Action<bool,string> check)
    {
        var ink=Enumerable.Repeat(0xff3967a5u,32*32).ToArray();
        var body=PropShape.Resource(Kind.Stump,32,32,ink,wood:FieldWood.Match(Kind.Stump,true,32,32))!;
        var stump=body.At(body.Place(0,0)).Mesh!;
        bool Flat(int x)=>stump.Hit(x,8,out float z,out var n) && z==14.5f && n==Vector3.UnitZ;
        check(Flat(8) && Flat(15) && Flat(22),
            "the visible cut of the stump is one horizontal plane");
        var roots=stump.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C}).Where(p=>p.Z==0).ToArray();
        check(roots.Any(p=>p.X<2.4f && p.Y>-3) && roots.Any(p=>p.X>29 && p.Y>-4) &&
              roots.Any(p=>p.X is >14 and <18 && p.Y>-.3f) &&
              FieldWood.Match(Kind.Stump,false,32,32)==FieldWoodForm.None,
            "the stock stump roots land independently while custom stump art keeps the fallback");
    }

    static void NativeFieldStone(Action<bool,string> check)
    {
        var ink=Enumerable.Repeat(0xffc19a34u,16*16).ToArray();
        var crystal=PropShape.Make(Kind.Rock,ink,false,boulder:FieldStone.Match(319,16))!;
        var prism=crystal.At(crystal.Place(0,0)).Mesh!;
        check(prism.NativeContacts && prism.WorldFaces.Any(f=>MathF.Abs(f.Normal.Z)<.001f) &&
              prism.WorldFaces.Any(f=>f.Normal.Z>.35f && f.Normal.X>.15f),
            "the crystal has flat vertical sides and a bevel above the column");

        var stone=PropShape.Make(Kind.Rock,ink,false,boulder:FieldStone.Match(320,16))!;
        var flipped=PropShape.Make(Kind.Rock,ink,true,boulder:FieldStone.Match(320,16))!;
        var a=stone.At(stone.Place(0,0)).Mesh!;
        var b=flipped.At(flipped.Place(0,0)).Mesh!;
        check(a.Depth==b.Depth && Enumerable.Range(0,a.Width*a.Depth).All(i=>
              MathF.Abs(a.Column(i%a.Width,i/a.Width)-b.Column(a.Width-1-i%a.Width,i/a.Width))<.01f),
            "mirroring a crystal grouping also mirrors its cast footprint");

        check(FieldStone.Match(752,32)==FieldStone.Match(756,32) &&
              FieldStone.Match(754,32)==FieldStone.Match(758,32) &&
              FieldStone.Match(752,32)!=FieldStone.Match(754,32) &&
              FieldStone.Match(622,16)==Boulder.None,
            "stock rock clumps share a shape only with their corresponding palette variant");
    }

    static void NativeOreProfiles(Action<bool,string> check)
    {
        var topaz=OreGeometry.Match(false,24,10*16,0);
        var egg=OreGeometry.Match(true,8,2*16,16);
        check(topaz==Boulder.OreTopaz && egg==Boulder.OreEggTall &&
              OreGeometry.Match(true,24,10*16,0)==Boulder.None && OreGeometry.Match(false,24,10*16+1,0)==Boulder.None,
            "native mineral geometry uses the correct sheet and aligned source slot");

        var ink=Enumerable.Repeat(0xff8ab755u,256).ToArray();
        ink[14*16+2]=0x99000000;
        var rock=PropShape.Make(Kind.Rock,ink,false,boulder:topaz)!;
        var stone=rock.Place(0,0);
        var mirrored=PropShape.Make(Kind.Rock,ink,true,boulder:topaz)!;
        var flipped=mirrored.Place(0,0);
        check(!stone.Covers(2,14) && !flipped.Covers(13,14) && stone.Covers(3,14) && flipped.Covers(12,14),
            "mineral meshes keep the opaque ore while leaving translucent floor stamps flat");
        var a=rock.At(stone).Mesh!;
        var b=mirrored.At(flipped).Mesh!;
        check(a.Depth==b.Depth && a.Width==b.Width && Enumerable.Range(0,a.Width*a.Depth).All(i=>
              MathF.Abs(a.Column(i%a.Width,i/a.Width)-b.Column(a.Width-1-i%a.Width,i/a.Width))<.01f),
            "flipping a fitted mineral reverses its mineral clusters and shadow columns");
    }

    static void NativeGroundTufts(Action<bool,string> check)
    {
        var fern=GroundTuft.Match(true,8,0,96);
        var sandstone=GroundTuft.Match(false,24,19*16,13*16);
        check(fern==TuftForm.RainFern && sandstone==TuftForm.None &&
              GroundTuft.Match(false,24,20*16,18*16)==TuftForm.Dried,
            "green rain fern and dry weed use their native art without claiming the mine crystal");

        var ink=Enumerable.Repeat(0xfd298623u,256).ToArray();
        ink[16*14+1]=0x99000000;
        var shape=PropShape.Make(Kind.Brush,ink,false,shrub:new(ShrubForm.GroundTuft,Tuft:fern))!;
        var leaf=shape.Place(0,0);
        var mesh=shape.At(leaf).Mesh!;
        check(!leaf.Covers(1,14) && leaf.Covers(12,14) && mesh.NativeContacts &&
              mesh.WorldFaces.Any(f=>f.A.Z==0) && mesh.WorldFaces.Any(f=>f.Normal.Z<-.4f && f.A.Z>1),
            "native weed paint retains solid green, a grounded root and a curved leaf underside");
    }

    static void NativeGrassProfiles(Action<bool,string> check)
    {
        var dense=GrassArt.Frame(66,240,0,0);
        var fork=GrassArt.Frame(66,240,30,180);
        var web=GrassArt.Frame(66,240,15,140);
        check(dense==GrassForm.Dense && fork==GrassForm.Fork && web==GrassForm.Web && GrassArt.Frame(64,240,15,140)==GrassForm.None,
            "grass blades and cave silk require the stock atlas and their native source bands");

        var ink=Enumerable.Repeat(0xff469733u,15*20).ToArray();
        ink[9*15+3]=0x330b0b0b;
        var meadow=PropShape.Make(Kind.Grass,ink,false,shrub:new(ShrubForm.Pasture,Grass:dense))!;
        var pasture=meadow.Place(0,0);
        var silk=PropShape.Make(Kind.Grass,ink,false,shrub:new(ShrubForm.Pasture,Grass:web))!;
        var cobweb=silk.Place(0,0);
        check(!pasture.Covers(3,9) && cobweb.Covers(3,9) && meadow.Top>10 && silk.Top<.85f,
            "grass discards light ground paint while translucent silk stays close to the cave floor");
        check(meadow.At(pasture).Mesh!.WorldFaces.Any(f=>f.A.Z==0) && meadow.NativeContacts && silk.NativeContacts,
            "pasture blades have grounded sections and both native forms retain their game-angle stencil");
        for(int y=0;y<20;y++)ink[y*15+6]=0xff76cd76;
        foreach(bool flip in new[]{false,true})
        {
            var blades=PropShape.Make(Kind.Grass,ink,flip,shrub:new(ShrubForm.Pasture,Grass:dense))!;
            var patch=blades.Place(11,25);
            int x=11+(flip?9:5),y=35;
            var face=patch.LocalNormal(x,y);
            var detail=patch.ShadingNormal(x,y,Reconstruction.Game,face);
            check(Vector3.Distance(detail,face)>.05f && (flip?detail.X>face.X:detail.X<face.X) &&
                patch.LocalNormal(x,y)==face && patch.ShadingNormal(x,y,Reconstruction.Game,-face)==-face &&
                patch.ShadingNormal(11+(flip?11:3),34,Reconstruction.Game,face)==face,
                $"moving grass follows its painted highlights and skips cutouts and rear faces, mirrored {flip}");
        }
    }

    private static void ResourceShapes(Action<bool,string> check)
    {
        const int width=64,height=80;
        var profiles=new SpriteProfiles(width,height);
        var proxies=Proxy.Build(new[]{
            new Sprite(Kind.Rock,12,10,16,15),
            new Sprite(Kind.Stump,12,37,30,29),
            new Sprite(Kind.FallenLog,31,37,30,29),
            new Sprite(Kind.GiantCrop,2,6,48,64)
        });
        bool Outline(int x,int y,int w,int h)=>x>=Math.Max(0,4-y/2) &&
            x<w-Math.Max(0,6-y/2) && !(y>h-3 && x>w-5);
        for(int index=0;index<proxies.Length;index++)
        {
            var sprite=proxies[index].Art;
            var stamp=profiles.Shape(index,sprite.X,sprite.Y,sprite.Width,sprite.Height)!;
            for(int y=0;y<sprite.Height;y++)
                for(int x=0;x<sprite.Width;x++)
                    if(Outline(x,y,sprite.Width,sprite.Height))stamp.Set(sprite.X+x,sprite.Y+y,128);
        }
        profiles.Fit(proxies,false);
        check(proxies.All(p=>p.Mesh is { } mesh &&
            Enumerable.Range(0,mesh.Width*mesh.Height).All(i=>mesh.Hit(i%mesh.Width,i/mesh.Width,out _,out _)==
                Outline(i%mesh.Width,i/mesh.Width,mesh.Width,mesh.Height))),
            "stone, stump and log volumes preserve chips and gaps in the captured sprite");

        var stump=proxies[1].Mesh!;
        var log=proxies[2].Mesh!;
        var rock=proxies[0].Mesh!;
        check(stump.Hit(15,2,out float upright,out _) && log.Hit(15,2,out float fallen,out _) &&
            upright>fallen+6 && rock.Faces.Any(f=>f.Normal.Z>.1f) && rock.Faces.Any(f=>f.Normal.Z>.1f && f.Normal.Y<-.1f),
            "rooted stump, fallen wood and stone have distinct lit surfaces");
        var giant=proxies[3].Mesh!;
        check(giant.Faces.Max(f=>f.A.Z)>35 && giant.Faces.Min(f=>f.A.Y)<-35 &&
            giant.Faces.Any(f=>f.Normal.Z>.5f),
            "a giant crop has a broad shoulder and its own deep ground footprint");
        var heights=new byte[width*height];
        var owners=new int[heights.Length];
        rock.Stamp(1,12,25,0,width,height,heights,owners);
        check(Enumerable.Range(12,16).Any(x=>heights[24*width+x]>0) &&
            Enumerable.Range(12,16).All(x=>heights[25*width+x]==0),
            "stone blockers reach their own base and stop at the next row");

        // A cropped sprite may leave transparent rows at the anchor and
        // holes in the middle. Moving it must not move the prior pose.
        var source=new uint[48*64];
        for(int y=3;y<62;y++)
        for(int x=1;x<47;x++)
            if(Outline(x,y,48,64) && !(x==17 && y==16))source[y*48+x]=0xff80b226;
        var crop=PropShape.Resource(Kind.GiantCrop,48,64,source)!;
        var first=crop.Place(104,120);
        var moved=crop.Place(152,168);
        check(Enumerable.Range(0,source.Length).All(i=>first.Pixel(104+i%48,120+i/48)==source[i] &&
            moved.Pixel(152+i%48,168+i/48)==source[i]) && first.Prop==moved.Prop &&
            !ReferenceEquals(first,moved) && moved.Y==first.Y+48,
            "replacing a giant crop shares immutable art and leaves the prior draw intact");
        check(crop.At(first).Mesh!.Hit(17-1,16-3,out _,out _)==false &&
            first.LocalHeight(125,132)>0 && first.LocalNormal(125,132).LengthSquared()>.9f,
            "the live resource mesh follows the full, unoccluded silhouette with its gaps and normals");
        check(PropShape.Resource(Kind.GiantCrop,48,65,source)==null &&
            PropShape.Resource(Kind.Stump,32,32,new uint[1024])==null &&
            PropShape.Resource(Kind.Stump,32,32,source)==null &&
            PropShape.Resource(Kind.Machine,48,64,source)==null,
            "invalid resource frames cannot suppress a captured object");
        var tiles=Enumerable.Repeat(0xff804422u,32*32).ToArray();
        check(PropShape.Resource(Kind.Stump,32,32,tiles)!.Height(16,4)>
            PropShape.Resource(Kind.FallenLog,32,32,tiles)!.Height(16,4)+5 &&
            PropShape.Resource(Kind.Rock,32,32,tiles)!.Form==Form.Stone,
            "live stumps, fallen wood and boulders use the same distinct profiles as scenery");

        const int canvas=320;
        var cache=new PropShape.Shadows(canvas);
        var expected=new float[canvas*canvas];var cached=new float[expected.Length];
        bool agreement=true;
        foreach(var sx in new[]{-1.46f,-.29f,0,1.46f})
        foreach(var sy in new[]{-.63f,0,.63f})
        {
            cache.Begin(new(sx,sy,1));
            foreach(int left in new[]{118,135})
            {
                crop.Project(expected,canvas,canvas,left,124,sx,sy,.042f);
                agreement&=cache.TryCast(crop,cached,canvas,left,124,sx,sy,.042f) &&
                    expected.AsSpan().SequenceEqual(cached);
            }
            Array.Clear(cached);Array.Clear(expected);
        }
        check(agreement,"large crop shadows reuse the exact direct projection in both directions, including soft edges");
        check(!cache.TryCast(crop,cached,canvas,0,0,-1,0,.04f),
            "partial resource shadows at a capture boundary retain direct clipping");
        var local=new PropShape.Shadows(canvas,local:true);
        for(int i=0;i<147;i++)
        {
            // Fill and wrap the local light cache. Revisit directions
            // after eviction and while the exact stamp is still present.
            float dx=(i%103-50)*.013f,dy=i%103*.003f;
            crop.Project(expected,canvas,canvas,90,101,dx,dy,.012f);
            agreement&=local.TryCast(crop,cached,canvas,90,101,dx,dy,.012f) &&
                expected.AsSpan().SequenceEqual(cached);
            Array.Clear(cached);Array.Clear(expected);
        }
        check(agreement,"bounded local resource shadow reuse matches moving lights across evictions");
    }
}
