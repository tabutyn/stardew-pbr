using System.Numerics;
using StardewPBR;

internal static class FarmGroundChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=96,h=64;
        uint Ink(int id,int u,int v)=>id switch
        {
            175=>0xff00b830,329 or 380 or 351=>0xff106620,
            777 when u<6+v/3=>0xff00b830,777=>0xff106620,_=>0xff4466bb
        };
        byte[] Field(int left,int width)
        {
            int stride=width/16+2;
            var ids=Enumerable.Range(0,stride*(h/16+2)).Select(i=>(i%stride-1+left) switch
                {<2=>587,2=>175,3=>777,_=>351}).ToArray();
            return GroundTiers.Fit(width,h,ids,Ink)!;
        }
        uint Blocks(bool town,int id,int x,int y)=>!town?0xff5c7a92:x==7?0xff434a64:0xff628aa2;
        var road=GroundTiers.Pave(32,16,null,new(){(5,736,true),(6,737,true)},Blocks);
        var roadCrop=GroundTiers.Pave(16,16,null,new(){(3,736,true),(4,737,true)},Blocks);
        check(road[33*6+3]==24 && road[33*6+7]<24 && road[33*6+16]==24 &&
            Enumerable.Range(0,17).All(y=>road[33*y+16]==roadCrop[17*y]),
            "Town stones have raised faces and low grout with continuous crop-edge vertices");
        check(GroundTiers.StoneTile(674,true) && !GroundTiers.StoneTile(839,false) &&
            GroundTiers.StoneHeight(true,674,0xff547384)>GroundTiers.StoneHeight(false,812,0xff5c7a92) &&
            GroundTiers.StoneHeight(true,674,0xff18a344)==0,
            "stone curb sits above the paving and leaves adjacent grass and roofing alone");
        check(GroundTiers.StoneHeight(false,134,0xff639bcc)>GroundTiers.StoneHeight(false,134,0xff8cdcff) &&
            GroundTiers.StoneHeight(false,838,0xff88b7cb)>GroundTiers.StoneHeight(false,838,0xff5c7a92) &&
            GroundTiers.StoneHeight(false,589,0xff24afef)>0 &&
            GroundRelief.Classify("Maps/spring_outdoorsTileSheet",206,"Dirt")==GroundRelief.Finish.Packed,
            "raised beach pebbles, dressed outdoor blocks and packed soil keep separate relief curves");
        var islandIDs=Enumerable.Repeat(175,9).ToArray();
        islandIDs[4]=GroundTiers.IslandTurf+608;
        var islandField=GroundTiers.Fit(16,16,islandIDs,(id,u,v)=>Ink(id>=GroundTiers.IslandTurf?175:id,u,v))!;
        check(islandField.All(p=>p==32),"matching island grass continues the mainland tier across both sheet boundaries");
        check(MapTree.FromTile(232,1,1)!.Value.Make(48,0,null,400).Accent==GroundAccent.Pebble &&
            MapTree.FromTile(257,1,1)!.Value.Make(48,0,null,400).Accent==GroundAccent.Flower &&
            MapTree.FromTile(307,1,1)!.Value.Make(48,0,null,400).Accent==GroundAccent.Flower &&
            MapTree.FromTile(114,1,1)!.Value.Make(48,0,null,400).Accent==GroundAccent.Bush &&
            MapTree.Island(870,0,0,false)==MapTree.Island(904,2,1,false) &&
            MapTree.Island(1478,2,4,true)==MapTree.Island(1479,3,4,true),
            "native blossoms, stones and shrubs use their own profiles and beach litter joins across cells");
        var field=Field(0,w);
        var tiles=new TileInfo[w*h/256];
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles)
            {Reconstruction=Reconstruction.Game,TurfHeights=field};
        var lawn=new TerrainSpriteMap.Builder(w/16,h/16,TerrainLayout.Outdoor);
        for(int ty=0;ty<h/16;ty++)
        for(int tx=0;tx<w/16;tx++)
            lawn.Add(tx,ty,new("outdoorsTileSheet","Back",tx<2?587:tx==2?175:351,TerrainRole.Ground));
        var assembled=new Scene(frame with {TerrainSprites=lawn.Finish()});
        var floor=assembled.Terrain!;
        check(assembled.Height[20*w+12]==0 && assembled.Height[20*w+38]==2 &&
            assembled.Height[20*w+80]==4 && assembled.FootSupport(80,20)==4,
            "assembled native ground retains both grass tiers and supports actors");
        var raised=floor.Instances.Where(a=>a.Offset.X==80 && a.Offset.Z==a.Offset.Y-16).ToArray();
        check(raised.Length==1 && raised[0].Part.Cell(0,4).A+raised[0].Offset.Z==4 &&
            floor.Instances.Any(a=>a.Offset.X==80 && a.Offset.Y==32 && ReferenceEquals(a.Part,raised[0].Part)),
            "repeated raised lawn reuses the physical mesh at the picked height");
        var scene=new Scene(frame);
        var terrain=scene.Terrain!;
        var offset=new Scene(frame with {Area=new(160,80,w,h)});
        check(GroundSprite.At(offset,240.5f,100.5f+scene.Height[20*w+80],scene.Height[20*w+80]) &&
            !GroundSprite.At(offset,240.5f,130.5f,30) && !GroundSprite.At(offset,140,101,1),
            "ground notes respect the displayed window and reject an actor in front of the grass");
        int i=20*w;
        check(scene.Height[i+12]==0 && scene.Height[i+38]==2 && scene.Height[i+80]==4 &&
            terrain.FloorAt(i+80)==4 && scene.FootSupport(80,20)==4 &&
            new Terrain(frame,frame.Tiles!).Height(i+80)==4,
            "dirt, light grass and dark grass seat feet and shadow floors once at zero, two and four pixels");
        check(Enumerable.Range(28,8).All(x=>terrain.Height(i+x+1)>=terrain.Height(i+x) &&
            terrain.Height(i+x+1)-terrain.Height(i+x)<=.5f) && terrain.Height(i+31) is >0 and <1 &&
            scene.SurfaceNormal[i+31].X<0 && !terrain.IsFace(i+31) &&
            terrain.Height(17*w+56)>terrain.Height(30*w+56),
            "the turf bevel follows a curved painted boundary and keeps its upward ground normals");
        var crop=Field(2,32);
        check(Enumerable.Range(0,crop.Length).All(j=>crop[j]==field[j/33*(w+1)+32+j%33]),
            "the cropped grass halo matches every vertex on both sides of the capture");
        var water=(TileInfo[])tiles.Clone();
        water[10]=new(true);
        var wet=new Terrain(frame with {Tiles=water},water);
        var original=new Terrain(frame with {Tiles=water,TurfHeights=null},water);
        check(wet.Height(i+74)==original.Height(i+74) && wet.Height(i+83)>0 &&
            Enumerable.Range(0,h-1).All(y=>wet.Height(y*w+74)-wet.Height((y+1)*w+74)<=.5f ||
                y is 15 or 31),
            "a protected water tile is unchanged and the grass rolls onto its dry rim");
        var indoor=new Terrain(frame with {Indoors=true},tiles);
        check(indoor.Height(i+80)==0 && GroundTiers.Fit(w,h,
            Enumerable.Repeat(587,48).ToArray(),Ink)==null,
            "interiors and a dirt-only map do not acquire turf");

        var overlay=GroundTiers.Fit(w,h,Enumerable.Repeat(351,48).ToArray(),Ink,new(){(18,175)});
        check(overlay![24*(w+1)+24]==32 && overlay[24*(w+1)+8]==64 &&
            GroundTiers.GrassOverlay(326) && !GroundTiers.GrassOverlay(129),
            "an upper ground layer can lighten turf while painted roots remain separate");

        var cut=new TerrainLineBuilder();
        cut.Wall(new (int,int)[]{(8,8),(60,8)},new (int,int)[]{(8,56),(60,56)});
        cut.Edge((8,8),(8,56));
        cut.Edge((60,8),(60,56));
        var clean=cut.Finish();
        var arm=clean.Stencils.First(s=>s.Line==CliffLine.Single && s.AX==8 && s.AY==30);
        var doubled=clean with {Stencils=clean.Stencils.Append(arm with {BY=33}).ToArray()};
        var network=new CliffNetwork(doubled);
        check(network.Faces().Count()==1 && network.Drawing.Stencils.Length==doubled.Stencils.Length,
            "a short duplicated side chord cannot split an entire wall or rewrite the draft");

        // Provide the native layers even for a small capture. A region's
        // coordinates by themselves must never create a wall.
        TerrainSpriteMap Native(int rows,Func<int,int,int> stone)
        {
            var map=new TerrainSpriteMap.Builder(w/16,rows,TerrainLayout.Farm);
            for(int y=0;y<rows;y++)
            for(int x=0;x<w/16;x++)
            {
                map.Add(x,y,new("outdoorsTileSheet","Back",175,TerrainRole.Ground),sample:(_,_)=>0xff229911);
                int id=stone(x,y);
                if(id>0)map.Add(x,y,new("outdoorsTileSheet",id==414?"Front":"Buildings",id,TerrainRole.Wall),
                    sample:(u,v)=>id is 446 or 447 or 448 && v is >=5 and <10 && u is >4 and <12?0xff228819:0xff445577);
            }
            return map.Finish();
        }
        var farm=new Frame(w,h,frame.Rgb,frame.Owner,frame.Sprites,Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(0,0,w,h),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,NativeFarmCourses=true,Profiles=new SpriteProfiles(w,h),
             TerrainSprites=Native(h/16,(_,y)=>y==2?414:0)};
        var rear=new Scene(farm);
        check(rear.Terrain!.StairShoulderBack(38*w+8) && rear.Height[46*w+8]>=50 &&
            rear.FootSupport(8,47)==0 && rear.Terrain.FloorAt(46*w+8)==0 && rear.FootSupport(8,52)>=50,
            "the south Farm lip hides low feet while its own turf stays high");
        check(!Survey.Prepare(rear).Ground.Any(p=>p.Unpainted && p.RockSide),
            "a Front lip is not a new rear wall");
        var side=farm with {TerrainSprites=Native(h/16,(x,_)=>x==2?419:0)};
        var ledge=new Terrain(side,tiles);
        check(ledge.Height(39*w+42)>50 && ledge.Height(39*w+46) is >10 and <50 &&
            ledge.Height(39*w+48)==0,"the dark band of the Farm side rock descends beside the level grass");

        uint Stone(int id,int u,int v)=>0xff445577;
        uint Tuft(int id,int u,int v)=>id is 446 or 447 or 448 && v is >=5 and <10 && u is >4 and <12?
            0xff228819:Stone(id,u,v);
        var sprigs=new CliffProfile(new(446,447,448,542),Stone,spring:Tuft);
        var bare=new CliffProfile(new(467,492,517,542),Stone);
        check(new[]{7,23,39}.All(row=>sprigs.Blade(8,row) && !sprigs.Blade(2,row) &&
            sprigs.Relief(8,row)==bare.Relief(8,row)) && sprigs.Columns[8]==bare.Columns[8],
            "446, 447 and 448 keep the underlying stone profile intact");
        var wallTiles=new TileInfo[w*160/256];
        for(int j=1;j<=3;j++)wallTiles[7*6+j]=new(false,CliffFoot:542,Cliff:sprigs);
        var planted=new Scene(new Frame(w,160,new byte[w*160*3],new int[w*160],
            new[]{new Sprite(Kind.Ground,0,0,w,160)},Array.Empty<Vector2>(),Tiles:wallTiles,
            Area:new(0,0,w,160),FarmCliffs:true){Profiles=new SpriteProfiles(w,160),
            Reconstruction=Reconstruction.Game,NativeFarmCourses=true,
            TerrainSprites=Native(10,(_,y)=>y is >=4 and <=7?new[]{446,447,448,542}[y-4]:0),
            TurfHeights=Enumerable.Repeat((byte)32,(w+1)*161).ToArray()});
        var land=planted.Terrain!;
        var preview=new Survey(w,160,new(0,Reconstruction.Game.Pitch),false,new uint[w*160],null,
            OrbitLens.FromGame(w,160,Vector2.Zero,new(40,120,32)),Survey.Prepare(planted),calibration:Reconstruction.Game);
        preview.Draw(planted);
        check(new[]{7,23,39}.All(row=>{
            int y=64+row,k=y*w+40;
            var expected=SpriteTile.Get(new("outdoorsTileSheet",446+row/16));
            float z=expected.Cell(8,row%16).Center;
            return land.Instances.Any(i=>i.Part==expected.Body) && land.Height(k)==z &&
                planted.Height[k]==z && preview.SurfaceAt(40,y) is { } p && Math.Abs(p.Z-z)<.01f;
        }),"the three planted cliff tiles share their baked relief with game picks and orbit");
        check(land.Height(62*w+40) is >54 and <=56 && land.Height(71*w+40)<54,
            "the upper lawn bevels to the cut without lifting the stone beneath");
        var variant=FarmSideMesh.Trace(false,(u,v)=>u<(v<8?10:12)?0xff229911u:0xff2244bbu);
        var sideRun=new FarmSideMesh(0,0,false,56,0,variant.Concat(variant).ToList());
        check(variant.Distinct().Count()==2 && sideRun.Panels.All(p=>float.IsFinite(p.Normal.Z)) &&
            sideRun.Panels.Where(p=>p.Normal.Z<.99f).All(p=>p.A.Y==p.B.Y && p.C.Y==p.D.Y) &&
            sideRun.Height(3,3)<0 && sideRun.Height(3,12)==0 && sideRun.Height(7,12)==-56,
            "a variable edge falls at fixed world Y and meets the second tile on the same contour");
        check(sideRun.Panels.All(p=>new[]{p.A,p.B,p.C,p.D}.All(v=>v.Y-v.Z<=sideRun.Length)),
            "the end of the side sprite does not project a wall into the next tile");
        var flowers=Builder.Make(Design.MapFarmFlowers,16,16,9);
        check(flowers.WorldFaces.Length>120 && new[]{(10,2),(4,8),(13,10)}.All(p=>
            flowers.Hit(p.Item1,p.Item2,out _,out _)),
            "the three flower heads project onto the back and both side blooms");
        var shrine=new TileInfo[w*160/256];
        for(int part=0;part<3;part++)
        {
            var profile=new CliffProfile(new(part==1?468:467,1906+part,1931+part,1956+part),Stone);
            shrine[7*6+1+part]=new(false,CliffFoot:1956+part,Cliff:profile);
        }
        var altar=new Terrain(new Frame(w,160,new byte[w*160*3],new int[w*160],
            new[]{new Sprite(Kind.Ground,0,0,w,160)},Array.Empty<Vector2>(),Tiles:shrine,
            Area:new(0,0,w,160),FarmCliffs:true){Profiles=new SpriteProfiles(w,160),
            Reconstruction=Reconstruction.Game,NativeFarmCourses=true,
            TerrainSprites=Native(10,(x,y)=>x is >=1 and <=3 && y is >=4 and <=7?
                y==4?467:1906+(y-5)*25+x-1:0)},shrine);
        check(altar.Height(112*w+36)==11 && altar.Height(115*w+40)==11 &&
            altar.Height(123*w+40)<6 && altar.Height(101*w+40)>19,
            "the shrine has a continuous projecting ledge, upright tablet and grounded front across the tile seams");

        static float Altar(int x,int y)=>SpriteTile.Get(new("outdoorsTileSheet",
            1906+x/16+y/16*25)).Cell(x%16,y%16).A;
        check(Altar(22,27)>14 && Altar(24,18)>Altar(24,27) && Altar(10,11)>Altar(15,11)+2 &&
            Altar(5,26)>Altar(10,26)+2 && Altar(31,35)==11 && Altar(32,35)==11 && Altar(24,47)==0,
            "the shared nine-tile shrine carries its carved face, candle cups and plinth into the Farm");
        var box=Builder.Make(Design.MapTrailBox,16,32,11);
        check(box.Hit(8,14,out float lid,out var up) && up.Z>.99f && Math.Abs(lid-7)<.01f &&
            box.Hit(8,22,out float lip,out _) && Math.Abs(lip-lid)<.01f &&
            box.Hit(8,25,out _,out var face) && Math.Abs(face.Z)<.01f &&
            !box.Hit(8,30,out _,out _),"the trail box has one level lid and leaves its painted shadow on the ground");

        var stump=Builder.Make(Design.MapFarmStump,16,32,14);
        check(stump.WorldFaces.Length>100 && stump.Hit(9,11,out _,out var n) && n.Z>.9f &&
            stump.Hit(8,25,out _,out _),"a single round sawn stump includes the cut top and roots across both tiles");
    }
}
