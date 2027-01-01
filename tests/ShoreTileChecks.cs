using System.Numerics;

namespace StardewPBR;

static class ShoreTileChecks
{
    static void TidalChecks(Action<bool,string> check)
    {
        var fit=new ShoreFit();
        var sand=new ShoreFit.Contact[256];
        for(int i=0;i<256;i++)if(i/16<10)sand[i]=ShoreFit.Contact.Land;
        fit.Add(0,0,new(Dry.N|Dry.W|Dry.E,-2,sand,true));
        fit.Solve();
        var shore=fit.Mesh(0,0);
        check(shore.Height(8,0)==0 && shore.Height(8,9) is >-2 and <-1.8f && shore.Height(8,10)==-2 &&
            Enumerable.Range(1,15).All(y=>shore.Height(8,y)-shore.Height(8,y-1) is >=-.4f and <=.001f),
            "the Beach Farm sand descends gradually over eight pixels and meets the flat tide line");

        const int w=80,h=96,n=w/16;
        var map=new TerrainSpriteMap.Builder(55,103);
        const string island="island_tilesheet_1";
        void Stamp(int x,int y,string layer,int id,Func<int,int,uint> cut,string family=island)=>
            map.Add(x,y,new(family,layer,id,TerrainRole.Ground),sheet:family.GetHashCode(),sample:cut);
        uint Solid(int u,int v)=>0xff2655aau;
        Stamp(50,99,"Buildings",525,(u,v)=>u>=12?Solid(u,v):0);
        Stamp(54,99,"Buildings",524,(u,v)=>u<4?Solid(u,v):0);
        Stamp(51,99,"Back",552,Solid);
        Stamp(51,102,"Buildings",616,(u,v)=>v<3 || u is 6 or 7?Solid(u,v):0);
        Stamp(52,98,"Back",980,(u,v)=>u is >=4 and <=12?Solid(u,v):0xffadd300u);
        var tiles=Enumerable.Repeat(new TileInfo(true,WaterZ:-2),n*h/16).ToArray();
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Water,0,0,w,h),
            new Sprite(Kind.Wood,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(800,1552,w,h));
        f.World.BeachTide=true;
        TidalArt.Read(f.World,map.Finish(),tiles,n,50,97,true,false,false);
        var bed=new ShoreTile(-2,Enumerable.Repeat(-2f,324).ToArray());
        f.World.Coast=Enumerable.Repeat<ShoreTile?>(bed,tiles.Length).ToArray();
        foreach(var (index,piece) in f.World.Tidal!)
            for(int i=0;i<256;i++)
                if(piece.Solid(i%16,i/16))f.Owner[(index/n*16+i/16)*w+index%n*16+i%16]=1;
        var scene=new Scene(f);
        var terrain=scene.Terrain!;
        check(terrain.Height(36*w+13)==12 && terrain.Height(46*w+66)==12 &&
            terrain.Height(36*w+22)==2 && terrain.Bed(36*w+22)==-2 && terrain.OpenWater(36*w+10),
            "both rails share one height over the detached boards with sea beneath the crossing");
        check(terrain.WetCliffRock(87*w+22) && !terrain.OpenWater(87*w+22) && terrain.OpenWater(87*w+24) &&
            scene.Pick(22,87).Point.Z>-2 && scene.Pick(24,87).Point.Z==-2,
            "the end of the pier casts only through its fascia and posts");
        check(terrain.Height(20*w+38)>terrain.Height(24*w+38) && terrain.OpenWater(20*w+32) &&
            terrain.TidalFootprints.Count>0 && scene.Water!.Bed.Patches.Any(s=>s.A.Z==-7 && s.B.Z==-7),
            "solid roots anchor the separate seabed without lifting the surrounding water");
        var tide=default(CursorRipples.Field).AtSea(scene,32);
        check(!tide.Active && tide.Tide is >.45f and <.47f && tide.AtSea(scene,64).Tide==0,
            "a complete native water scroll raises and lowers the sea without generating any cursor wakes");
        var geometry=Survey.Prepare(scene);
        Survey Draw(CursorRipples.Field phase)
        {
            var camera=new Survey(w,h,new Orbit(0,45),false,new uint[w*h],mesh:geometry,
                lens:new(w,h,Vector3.Zero,Vector2.Zero)){Rings=phase};
            camera.Draw(scene);
            return camera;
        }
        var low=Draw(default);var high=Draw(tide);
        check(low.SurfaceAt(24,87) is { } gap && Math.Abs(gap.Z+2)<.002f &&
            high.SurfaceAt(24,87) is { } raised && Math.Abs(raised.Z+2-tide.Tide)<.002f &&
            high.SurfaceAt(13,36) is { } rail && Math.Abs(rail.Z-12)<.002f,
            "the orbit tide moves through the opening between the piles without moving the rail");

        var islandArt=new TerrainSpriteMap.Builder(4,4);
        for(int y=0;y<3;y++)for(int x=0;x<3;x++)
            islandArt.Add(x,y,new("island_tilesheet_2","Buildings",x+32*y,TerrainRole.Wall),sample:Solid);
        var cove=new WorldGeometry();
        TidalArt.Read(cove,islandArt.Finish(),new TileInfo[16],4,0,0,false,true,false);
        check(cove.Tidal?.Count==9 && cove.Tidal[5].Cell(7,7).Center>1 &&
            cove.Tidal[5].Cell(15,6).B==cove.Tidal[6].Cell(0,6).A &&
            cove.Tidal.Values.All(p=>Enumerable.Range(0,256).All(i=>{
                var c=p.Cell(i%16,i/16);return c.C-c.B>=-1 && c.D-c.A>=-1;})),
            "one island boulder spans nine source tiles without cracks or folded faces");
        var turn=new TerrainSpriteMap.Builder(2,5);
        for(int col=0;col<2;col++)
        {
            turn.Add(col,4-col,new("outdoorsTileSheet2","Back2",657,TerrainRole.Base),sample:Solid);
            turn.Add(col,2,new("outdoorsTileSheet2","Buildings",546,TerrainRole.Wall),sample:Solid);
        }
        var joined=new WorldGeometry();
        TidalArt.Read(joined,turn.Finish(),new TileInfo[2],2,0,2,true,false,false);
        check(joined.Tidal?.Count==2 && Enumerable.Range(0,16).All(row=>
            joined.Tidal[0].Cell(15,row).B==joined.Tidal[1].Cell(0,row).A &&
            joined.Tidal[0].Cell(15,row).C==joined.Tidal[1].Cell(0,row).D) &&
            joined.Tidal[0].Cell(1,2).Center>joined.Tidal[1].Cell(14,2).Center,
            "wet cliff bends agree at the seam when both toe markers lie outside the camera");
        var coastMap=new TerrainSpriteMap.Builder(1,13);
        coastMap.Add(0,12,new("outdoorsTileSheet2","Back2",658,TerrainRole.Base),sample:Solid);
        for(int row=0;row<10;row++)coastMap.Add(0,row,new("outdoorsTileSheet","Back",175,TerrainRole.Ground));
        var atlas=coastMap.Finish();
        Terrain Approach(int start)
        {
            var soil=new TileInfo[10-start];
            int height=soil.Length*16;
            var frame=new Frame(16,height,new byte[48*height],new int[16*height],
                new[]{new Sprite(Kind.Ground,0,0,16,height)},Array.Empty<Vector2>(),Tiles:soil,
                Area:new(0,start*16,16,height)){TerrainSprites=atlas};
            TidalArt.Read(frame.World,atlas,soil,1,0,start,true,false,false);
            return new Terrain(frame,soil);
        }
        var full=Approach(0);var cropped=Approach(5);
        check(full.Height(143*16+6)>59 && full.Height(16*16+6)==0 &&
            Enumerable.Range(81,63).All(y=>full.Height(y*16+6)==cropped.Height((y-80)*16+6) &&
                Math.Abs(full.Height(y*16+6)-full.Height((y-1)*16+6))<1),
            "the dry approach meets the raised cap and keeps its grade when the toe is outside the view");
        var trim=new TerrainSpriteMap.Builder(1,1);
        trim.Add(0,0,new("beach","Buildings",285,TerrainRole.Ground),sample:(x,y)=>x>=14?Solid(x,y):0);
        var quay=new WorldGeometry();
        TidalArt.Read(quay,trim.Finish(),new[]{new TileInfo(true,WaterZ:-1,Material:Kind.Water)},1,0,0,false,false,true);
        check(quay.Tidal?[0] is {Elevated:true,Surface:2} cap && !cap.Solid(8,10) && cap.Solid(15,10),
            "the quay timber rises on the opaque side of the review sprite only");
    }

    internal static void Run(Action<bool,string> check)
    {
        TidalChecks(check);
        foreach(int dx in new[]{-1,1})
        {
            var junction=new ShoreFit();
            var open=new ShoreFit.Contact[256];
            junction.Add(0,0,new(0,-8,open));
            junction.Add(dx,0,new(Dry.S,-8,open));
            check(junction.BankTips(0,0)==0,"one unsupported bank cannot raise a water corner");
            junction.Add(0,1,new(dx<0?Dry.W:Dry.E,-8,open));
            junction.Solve();
            var corner=junction.Mesh(0,0,junction.BankTips(0,0));
            int u=dx<0?0:16;
            check(corner.Corner(u,16)==0 && junction.Mesh(dx,0).Corner(16-u,16)==0 &&
                  junction.Mesh(0,1).Corner(u,0)==0 &&
                  Enumerable.Range(0,256).All(i=>corner.Height(i%16,i/16)==-8),
                $"open water shares the dry diagonal tip on side {dx} without raising a water sample");
        }
        var entries=SpriteCatalog.Packaged();
        var shores=entries.Where(p=>p.Value.Category==ShoreCatalog.Category).ToArray();
        check(shores.Length>=282 && shores.All(p=>{
            var frame=p.Value;
            var patch=ShoreCatalog.Neighbourhood(frame);
            return frame.GeometryRevision!=null && patch[4]==p.Key && (patch.Contains(null) ||
                ShoreCatalog.Family(frame.Asset!) is "witchSwampTiles" or "bugLandTiles") &&
                patch.Count(k=>!string.IsNullOrEmpty(k))>=2 &&
                ShoreCatalog.Known(ShoreCatalog.Family(frame.Asset!),frame.Frame!.Value) &&
                patch.All(k=>string.IsNullOrEmpty(k) || entries[k].Category==ShoreCatalog.Category);
        }),"each shoreline example uses a registered center, a land boundary and valid connected frames");
        check(ShoreCatalog.Known(ShoreCatalog.Family("Maps/winter_outdoorsTileSheet"),184) &&
              !ShoreCatalog.Known("beach",184) && ShoreCatalog.Known("beach",141) &&
              ShoreCatalog.Known("outdoorsTileSheet2",1058) &&
              ShoreCatalog.Known("outdoorsTileSheet2",884) && !ShoreCatalog.Known("outdoorsTileSheet",884),
              "shoreline frames are scoped by atlas, shared across seasons and independent of map name");

        check(!ShoreCatalog.Known("island_tilesheet_1",275) && !ShoreCatalog.Known("island_tilesheet_1",276) &&
              ShoreCatalog.Known("island_tilesheet_1",485),
              "palm trunks on the island sheet leave bank ownership to the shoreline below them");
        Assemblies(entries,check);
        Contacts(check);
        TwoRowPond(check);
        SweptWater(check);

        var ink=new uint[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            ink[v*16+u]=v<(u<8?13:15)?0xff886655u:0x80808080u;
        var tile=new ShoreTile(Dry.N,-8,ink,184);
        check(Enumerable.Range(0,16).All(x=>tile.Height(x,2)==0) && tile.Height(6,3)==0 &&
            tile.Height(4,13)==-8 && tile.Height(11,13)>-8 &&
            tile.Panels.Any(p=>p.A.Z==0 && p.C.Z==-8 && p.A.X!=p.D.X && p.C.Y!=p.D.Y),
            "sprite height changes the run of the bank while its yellow cap and water stay level");

        uint[] widening=new uint[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<6+v/3;u++)widening[16*v+u]=0xff337799;
        var side=new ShoreTile(Dry.W,-8,widening);
        check(side.Height(6,11)>side.Height(6,6) && side.Height(0,11)==0 && side.Height(15,11)==-8,
            "a widening side sprite shifts its shoulder laterally between the two fixed planes");

        // Build every possible neighbourhood, including single-tile necks.
        bool closed=true;
        foreach(int level in new[]{-6,-8,-10})
        for(int bits=0;bits<256;bits++)
        {
            var m=new ShoreTile((Dry)bits,level,ink,184);
            bool Forward(Vector3 a,Vector3 b,Vector3 c)
            {
                var n=Vector3.Cross(b-a,c-a);
                return n.Z>0 && n.Z+n.Y>0;
            }
            closed&=m.Panels.All(p=>Forward(p.A,p.B,p.C) && Forward(p.A,p.C,p.D));
        }
        check(closed,"all 256 water neighbourhoods face forward in world and sprite space at three depths");

        const int n=7,w=n*16;
        bool Land(int x,int y)=>x<1 || y<1 || x>=n-1 || y>=n-1 ||
            x==1 && y==1 || x==3 && y is 2 or 3 || x==5 && y==4;
        var tiles=new TileInfo[n*n];
        var meshes=new ShoreTile?[n*n];
        var owners=new int[w*w];
        var rgb=new byte[w*w*3];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            if(Land(x,y))continue;
            int j=y*n+x;
            tiles[j]=new TileInfo(true);
            var sides=ShoreTile.Neighbours(x,y,Land);
            if(sides!=0)meshes[j]=new ShoreTile(sides,-8,x%2==0?ink:null);
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                int i=(16*y+v)*w+16*x+u;
                if(meshes[j]?.Height(u,v)!=0)owners[i]=1;
                rgb[i*3]=(byte)(16*x+u+1);
                rgb[i*3+1]=(byte)(16*y+v+1);
            }
        }
        // Compare both endpoints of every shared side, including the
        // diagonal-only cells. A flat neighbour needs no interior knots.
        bool joined=true;
        for(int i=0;i<meshes.Length;i++)
        {
            if(meshes[i] is not { } m)continue;
            if(meshes[i-1] is { } left)
                for(int k=0;k<5;k++)
                {
                    var edge=left.Panels[20+k];
                    joined&=edge.B==m.Panels[k].A+Vector3.UnitX*16 &&
                            edge.C==m.Panels[k].D+Vector3.UnitX*16;
                }
            if(meshes[i-n] is { } top)
                for(int k=0;k<25;k+=5)
                {
                    var edge=top.Panels[k+4];
                    joined&=edge.D==m.Panels[k].A+Vector3.UnitY*16 &&
                            edge.C==m.Panels[k].B+Vector3.UnitY*16;
                }
        }
        check(joined,"neighbouring shoreline frames share the exact world coordinates of their boundary vertices");
        var scene=new Scene(new Frame(w,w,rgb,owners,
            new[]{new Sprite(Kind.Ground,0,0,w,w),new Sprite(Kind.Water,0,0,w,w)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,w)){
                Reconstruction=Reconstruction.Game,World=new(){Coast=meshes}});
        var mesh=Survey.Prepare(scene);
        check(mesh.Ground.All(p=>p.N.Z>0),"a winding bank with an island has no upright filler ribbons");
        foreach(int pitch in new[]{30,90})
        {
            var survey=new Survey(w,w,new Orbit(0,pitch),false,new uint[w*w],
                lens:new(w,w,Vector3.Zero,Vector2.Zero),mesh:mesh,calibration:Reconstruction.Game);
            survey.Draw(scene);
            int missed=0;
            for(int i=0;i<w*w;i++)
            {
                int x=i%w,y=i/w;
                if(survey.SurfaceAt(x,y) is not Vector3 p || (pitch==30?
                    Math.Abs(p.Z-scene.Pick(x,y).Point.Z)>.001f:
                    p.Z-scene.Terrain!.FloorAt(i) is < -.001f or >1.001f))missed++;
            }
            check(missed==0,$"connected shoreline geometry matches every {(pitch==30?"pick":"shadow floor")} ({missed} misses)");
        }
        check(scene.Terrain!.WaterPixels.All(i=>!scene.Water!.Receiver(i) ||
            scene.Height[i]==-8 && !scene.Terrain.Bank(i)),"only the shared flat water plane receives shoreline reflections");
    }

    static void Contacts(Action<bool,string> check)
    {
        const string extra="outdoorstilesheet2";
        var palette=ShoreFit.GroundPalette((x,y)=>y<160?0xff25c770u:0xff22abebu);
        check(ShoreFit.Classify(extra,0xa393856e)==ShoreFit.Contact.Water &&
            ShoreFit.Classify(extra,0xff25c770,palette)==ShoreFit.Contact.Land &&
            ShoreFit.Classify("outdoorstilesheet",0xff22abeb,palette)==ShoreFit.Contact.Land &&
            ShoreFit.Classify(extra,0xff496735)==ShoreFit.Contact.Land &&
            ShoreFit.Classify(extra,0xff301685)==ShoreFit.Contact.Bank,
            "translucent outdoor wash, sunlit grass, dark grass and stone have separate shoreline roles");
        check(ShoreFit.Classify("buglandtiles",0xff77aa00)==ShoreFit.Contact.Water &&
            ShoreFit.Classify("buglandtiles",0xff83404f)!=ShoreFit.Contact.Water &&
            ShoreFit.Classify("witchswamptiles",0xff8e5a31)==ShoreFit.Contact.Water &&
            ShoreFit.Classify("beach",0xfff2ea80)==ShoreFit.Contact.Water &&
            ShoreFit.Classify("beach",0xff7bcbe5)==ShoreFit.Contact.Land &&
            ShoreFit.Classify("deserttiles",0xffd48332)==ShoreFit.Contact.Water,
            "opaque pools, purple marsh rock, sand and breaking surf are scoped by their source sheet");

        // Make a diagonal grass shoulder, a one-pixel notch, a vertical
        // join over a tile boundary and a dry return behind the water.
        const int n=4,w=16*n;
        foreach(int level in new[]{-1,-8})
        {
            var fit=new ShoreFit();
            var tiles=new TileInfo[n*n];
            var meshes=new ShoreTile?[n*n];
            var contacts=new ShoreFit.Contact[w*w];
            Array.Fill(contacts,ShoreFit.Contact.Land);
            for(int y=1;y<=2;y++)
            for(int x=1;x<=2;x++)
            {
                var stamp=new ShoreFit.Contact[256];
                tiles[n*y+x]=new(true,WaterZ:level,Material:Kind.Water);
                for(int j=0;j<256;j++)
                {
                    int u=x*16+j%16,v=y*16+j/16;
                    int toe=u==31?32:u==32?24:30+(u%3);
                    int side=18+(v%5);
                    var role=v<toe+level || v>=44 || u<side || u>=46 ?ShoreFit.Contact.Land:
                        v<toe || u<side+2 && level<-1?ShoreFit.Contact.Bank:ShoreFit.Contact.Water;
                    stamp[j]=contacts[v*w+u]=role;
                }
                var mask=ShoreTile.Neighbours(x,y,(a,b)=>a is <1 or >2 || b is <1 or >2);
                fit.Add(x,y,new(mask,level,stamp));
            }
            fit.Solve(true);
            foreach(var (x,y) in fit.Cells)meshes[y*n+x]=fit.Mesh(x,y);
            var owner=new int[w*w];
            for(int i=0;i<owner.Length;i++)
            {
                int x=i%w,y=i/w;
                if(meshes[y/16*n+x/16] is { } m && m.Height(x%16,y%16)!=0)owner[i]=1;
            }
            var scene=new Scene(new Frame(w,w,new byte[w*w*3],owner,
                new[]{new Sprite(Kind.Ground,0,0,w,w),new Sprite(Kind.Water,0,0,w,w)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,w)){
                    Reconstruction=Reconstruction.Game,World=new(){Coast=meshes}});
            var shape=Survey.Prepare(scene);
            Ripples(scene,shape,check);
            var front=new Survey(w,w,new Orbit(0,30),false,new uint[w*w],mesh:shape,
                lens:new(w,w,Vector3.Zero,Vector2.Zero),calibration:Reconstruction.Game);
            var top=new Survey(w,w,new Orbit(0,90),false,new uint[w*w],mesh:shape,
                lens:new(w,w,Vector3.Zero,Vector2.Zero),calibration:Reconstruction.Game);
            front.Draw(scene);
            top.Draw(scene);
            bool water=true,land=true,casting=true,projection=true;
            for(int i=0;i<owner.Length;i++)
            {
                int x=i%w,y=i/w;
                float z=scene.Pick(x,y).Point.Z;
                bool wet=contacts[i]==ShoreFit.Contact.Water;
                water&=scene.Water!.Receiver(i)==wet && (!wet || z==level);
                if(contacts[i]==ShoreFit.Contact.Land)
                {
                    // The only exception to a flat lip is a forward
                    // drop with less artwork than its physical height.
                    int distance=1;
                    while(distance< -level && (y+distance>=w || contacts[i+distance*w]!=ShoreFit.Contact.Water))distance++;
                    land&=z==Math.Min(0,level+distance);
                }
                projection&=front.SurfaceAt(x,y) is { } p && Math.Abs(p.Z-z)<.001f;
                casting&=top.SurfaceAt(x,y) is { } q && q.Z-scene.Terrain!.FloorAt(i) is >=-.001f and <=1.001f;
            }
            check(water && land,$"all dry contacts and only painted water match the fitted planes at {level}");
            check(projection && casting,$"picking, the orbit mesh and the highest shadow lip agree across shoreline joins at {level}");
            check(meshes.OfType<ShoreTile>().All(m=>m.Panels.All(p=>
                Vector3.Cross(p.B-p.A,p.C-p.A).Z>=0 && Vector3.Cross(p.C-p.A,p.D-p.A).Z>=0)),
                $"narrow bends at {level} stay connected without backward triangles");
        }
    }

    static void TwoRowPond(Action<bool,string> check)
    {
        check(ShoreFit.PondRock("outdoorstilesheet",1269) && ShoreFit.PondRock("outdoorstilesheet2",852) &&
            !ShoreFit.PondRock("outdoorstilesheet",852) && !ShoreFit.PondRock("outdoorstilesheet",1246),
            "the lower pond rock comes from its own outdoor atlas and ignores the blue pool floor");
        check(new[]{837,838,853,868,869}.All(id=>ShoreFit.PondRock("outdoorstilesheet2",id)) &&
            !ShoreFit.PondRock("outdoorstilesheet2",870) && !ShoreFit.PondRock("town",869),
            "both diagonal ends of the Town river rock stay on the bed, scoped to the outdoor sheet");
        var lip=Enumerable.Range(0,256).Select(i=>i<8*16?ShoreFit.Contact.Land:
            i<14*16?ShoreFit.Contact.Bank:ShoreFit.Contact.Water).ToArray();
        const uint rock=0xff443388,water=0xffcc8855;
        var upper=ShoreFit.Pond(lip,i=>i>=14*16?rock:water);
        var lower=ShoreFit.Pond(null,i=>i<8*16?rock:water);
        check(lip[^1]==ShoreFit.Contact.Water && upper[^1]==ShoreFit.Contact.Bank &&
            lower[0]==ShoreFit.Contact.Bank && lower[^1]==ShoreFit.Contact.Water,
            "the opaque lower course continues behind transparent foam without altering the shared tile mask");
        var fit=new ShoreFit();
        for(int x=0;x<3;x++)
        {
            fit.Add(x,1,new(Dry.N,-8,upper));
            fit.Add(x,2,new(0,-8,lower));
        }
        fit.Solve();
        const int w=48,h=64;
        var coast=new ShoreTile?[12];
        foreach(var (x,y) in fit.Cells)coast[y*3+x]=fit.Mesh(x,y);
        var frame=new Frame(w,h,new byte[3*w*h],Enumerable.Range(0,w*h).Select(i=>i/w>=24?1:0).ToArray(),
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:Enumerable.Range(0,12).Select(i=>new TileInfo(i>=3)).ToArray(),PlumbBanks:true)
            {World=new(){Coast=coast}};
        var scene=new Scene(frame);
        check(Enumerable.Range(0,h).All(y=>Math.Abs(scene.Height[y*w+23]-Math.Clamp((23f-y)*8/17,-8,0))<.15f),
            "the pond drops once across a tile seam then stays level even with a legacy pond grade");
    }

    static void SweptWater(Action<bool,string> check)
    {
        const int w=144,h=80;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:Enumerable.Repeat(new TileInfo(true),w*h/256).ToArray()){Reconstruction=Reconstruction.Game});
        var path=scene.Water!.Cursor;
        for(int j=0;j<24;j++)
        {
            if(j==13)path.Update(scene,null,j*.03-.01);
            path.Update(scene,scene.Pick(12+5*j,36+(int)(MathF.Sin(j*.27f)*18)).Point,j*.03);
        }
        int changed=0;
        bool exact=true;
        foreach(var now in new[]{.72,.96,1.36})
        {
            var field=path.Update(scene,null,now);
            var full=field with {Nearby=null};
            exact&=field.Nearby!=null;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                var point=scene.Pick(x,y).Point;
                float wave=field.Wave(scene,point);
                if(wave!=0)changed++;
                exact&=wave==full.Wave(scene,point);
            }
        }
        check(exact && changed>500,"tile lookup matches the full wake across turns, separate strokes and fading ends");

        // The return stroke is closer, but the outbound front is already
        // passing through it. Check the same crest before and after crossing.
        var loop=new CursorRipples();
        Vector3 At(int x,int y)=>scene.Pick(x,y).Point;
        loop.Update(scene,At(58,35),4);
        loop.Update(scene,At(86,35),4.08);
        loop.Update(scene,At(86,39),4.16);
        loop.Update(scene,At(58,39),4.24);
        var crossing=loop.Update(scene,null,4.26);
        var later=loop.Update(scene,null,4.37);
        check(crossing.Wave(scene,At(72,40))>.85f && later.Wave(scene,At(72,42))>.8f,
            "an outgoing wave passes through the nearer return wake of the same stroke");
        var energy=new Vector3[w*h];
        var pool=scene.Water!;
        bool stable=true;
        for(int y=20;y<=60;y++)
        for(int x=30;x<=114;x++)
        {
            int i=x+w*y;
            var surface=pool.Prepare(i,3.1f,null,Vector3.One,energy,energy,energy,energy,rings:crossing);
            stable&=surface.Mirror==i && Math.Abs(surface.Bend.X)+Math.Abs(surface.Bend.Y)<.36f &&
                Math.Abs(surface.Tint.X/pool.Tint(i).X-1)<.055f && Math.Abs(surface.Normal.Length()-1)<.001f;
        }
        check(stable,"moving water keeps reflected rows continuous, the slope bounded and tint changes below 5.5 percent");
    }

    static void Ripples(Scene scene,WorldMesh mesh,Action<bool,string> check)
    {
        int w=scene.W,h=scene.H;
        foreach(var (x,y,z) in new[]{(627f,987f,-62f),(723f,843f,-8f)})
        {
            bool contained=true;
            for(int j=2;j<64;j++)
            {
                var endA=new Vector3(x-1,y,z);
                var endB=new Vector3(x+j-1,y,z);
                var endC=new Vector3(x,y-1,z);
                var endD=new Vector3(x,y+j-1,z);
                var cut=new Vector3(x,y,z);
                contained&=Survey.WaterCut(endA,endB,true,x)==cut && Survey.WaterCut(endB,endA,true,x)==cut &&
                    Survey.WaterCut(endC,endD,false,y)==cut && Survey.WaterCut(endD,endC,false,y)==cut;
                var sliver=Survey.WaterCut(endC with { X=MathF.BitDecrement(x) },endD,false,y);
                contained&=sliver.X>=MathF.BitDecrement(x) && sliver.X<=x && sliver.Y==y;
            }
            check(contained,$"ripple clipping at {x},{y} never reopens endA perpendicular grid cut");
        }
        var water=scene.Water!;
        var trail=water.Cursor;
        var hit=scene.Pick(34,37).Point;
        var dry=scene.Pick(12,37).Point;
        check(!trail.Update(scene,dry,0).Active && !trail.Update(scene,hit+Vector3.UnitZ,0).Active,
            "ground and raised picks above a wet tile cannot start a ripple");
        var start=trail.Update(scene,hit,1);
        var wake=trail.Update(scene,null,1.22);
        var crest=hit+5*Vector3.UnitX;
        check(start.Wave(scene,hit+Vector3.UnitX)>.95f && start.Wave(scene,crest)==0 &&
            wake.Wave(scene,crest)>.7f && wake.Wave(scene,hit+3*Vector3.UnitX)<0 &&
            wake.Wave(scene,dry)==0 && wake.Wave(scene,crest+Vector3.UnitZ)==0,
            $"a crest and trailing trough spread across the picked water plane at {hit.Z}");
        var cell=new Vector3(39,37+hit.Z,hit.Z);
        var sample=wake.Surface(scene,cell);
        check(sample.Rise>.95f*CursorRipples.Amplitude && sample.Rise-wake.At(scene,cell+new Vector3(.5f,.5f,0))>.035f,
            "a passing crest resolves between grid corners instead of following the diagonal");
        var moved=trail.Update(scene,hit+6*Vector3.UnitX,1.24);
        var hover=trail.Update(scene,hit+6*Vector3.UnitX,1.92);
        check(moved.Drops?.Length==2 && ReferenceEquals(moved.Drops,hover.Drops) &&
            !trail.Update(scene,hit+6*Vector3.UnitX,3.1).Active &&
            !trail.Update(scene,hit+6*Vector3.UnitX,6).Active &&
            wake.Wave(scene,crest)>.7f,"the last wake fades under a stationary cursor without restarting");
        var mouse=new CursorRipples();
        var pointer=new Vector2(80,50);
        check(!mouse.Update(scene,hit,1,pointer).Active &&
            !mouse.Update(scene,hit+Vector3.UnitX,2,pointer).Active &&
            mouse.Update(scene,hit+2*Vector3.UnitX,2.1,pointer+Vector2.UnitX).Active &&
            !mouse.Update(scene,hit+3*Vector3.UnitX,4,pointer+Vector2.UnitX).Active,
            "camera movement beneath a stationary mouse cannot start a wake in either view");

        var left=scene.Pick(30,31).Point;
        var right=scene.Pick(34,31).Point;
        trail.Update(scene,left,4);
        var blocked=trail.Update(scene,null,4.16);
        check(water.Receiver(31*w+30) && !water.Receiver(31*w+31) && water.Receiver(31*w+34) &&
            blocked.Wave(scene,right)==0 && blocked.Wave(scene,left+4*Vector3.UnitY)>.7f,
            "a single dry pixel breaks the path between two receivers at the same water level");

        var stroke=new CursorRipples();
        Vector3 a=scene.Pick(25,37).Point,b=scene.Pick(43,37).Point;
        stroke.Update(scene,a,5);
        var fast=stroke.Update(scene,b,5.1);
        bool continuous=true;
        var subdivided=new CursorRipples();
        CursorRipples.Field fine=default;
        for(int j=0;j<=10;j++)
            fine=subdivided.Update(scene,Vector3.Lerp(a,b,j/10f),5+j*.01);
        for(int j=0;j<=72;j++)
        {
            float t=j/72f;
            var q=Vector3.Lerp(a,b,t);
            var crestPoint=q+Vector3.UnitY*(1+(1-t)*.1f*21/1.15f);
            continuous&=fast.Wave(scene,crestPoint)>.9f && fast.Wave(scene,q)<=0 &&
                MathF.Abs(fine.Wave(scene,crestPoint)-fast.Wave(scene,crestPoint))<.001f;
        }
        check(continuous,"one fast push has a continuous travelling crest and matches ten smaller cursor steps");
        var turn=stroke.Update(scene,b+Vector3.UnitY*4,5.16);
        check(turn.Wave(scene,b+new Vector3(-1,2,0))>.45f &&
            fast.Wave(scene,Vector3.Lerp(a,b,.5f)+2*Vector3.UnitY)>.8f,
            "the wake follows a turn without overwriting the previous lighting snapshot");
        var gap=new CursorRipples();
        gap.Update(scene,left,6);
        var skipped=gap.Update(scene,right,6.05);
        var miss=scene.Pick(32,31).Point+Vector3.UnitY;
        var isolated=new CursorRipples().Update(scene,right,6.05);
        check(skipped.Wave(scene,miss)==isolated.Wave(scene,miss) && skipped.Drops![1].Delta==Vector3.Zero,
            "a jump across a one-pixel sandbar starts a separate pulse");
        gap.Update(scene,a,7.5);
        gap.Update(scene,null,7.52);
        check(gap.Update(scene,b,7.55).Wave(scene,(a+b)*.5f+Vector3.UnitY)==0,
            "losing the pointer breaks a stroke even between two water picks");
        for(int j=0;j<200;j++)gap.Update(scene,j%2==0?a:b,8+j*.004);
        check(gap.Update(scene,b,8.8).Drops!.Length<=48 && !gap.Update(scene,null,10.5).Active,
            "high-rate cursor input keeps a bounded history and the last push fades completely");

        var shore=new Vector3(33,31+hit.Z,hit.Z);
        var lap=new CursorRipples().Update(scene,shore+Vector3.UnitX,11);
        check(lap.Lift(scene,shore)>.3f*CursorRipples.Amplitude && lap.Lift(scene,shore-Vector3.UnitX)==0 &&
            wake.At(scene,new Vector3(40,37+hit.Z,hit.Z))>.75f*CursorRipples.Amplitude,
            "a raised crest reaches the first fully wet vertex while the adjacent land seam stays fixed");
        int coast=31*w+32;
        var energy=new Vector3[w*h];
        var runUp=new CursorRipples().Update(scene,scene.Pick(33,31).Point,12);
        var foam=water.Prepare(coast,0,null,Vector3.One,energy,energy,energy,energy,rings:runUp);
        check(water.Receiver(coast) && foam.Crest>3 && runUp.Wave(scene,scene.Pick(31,31).Point)==0,
            "the last wet texel glints at the bank and the adjacent dry notch stays dry");
        var lamp=new Lighting(scene);
        var shown=new LightWindow(w,h){View=new(0,0,w,h,3,2),Seconds=1.22f};
        var spare=new LightWindow(w,h);
        lamp.PrepareLive(shown);
        lamp.PrepareRipples(shown,spare,shown.Seconds,wake);
        var changed=shown.Water.Zip(spare.Water).Where(pair=>pair.First!=pair.Second).ToArray();
        shown.Rings=wake;
        lamp.PrepareLive(shown);
        check(changed.Length>5 && changed.All(pair=>water.Receiver(pair.First.Index)) &&
            shown.Water.SequenceEqual(spare.Water),"water-only refresh and full lighting produce identical masked cursor ripples");

        var light=new OrbitLight(scene,default,new Vector3(-100));
        uint[] Render(DisplayMode channel,CursorRipples.Field field,int yaw=0)
        {
            var pixels=new uint[w*h];
            var survey=new Survey(w,h,new Orbit(yaw,30),false,pixels,mesh:mesh,channel:channel,
                lens:new(w,h,hit,new(hit.X,hit.Y-hit.Z)),calibration:Reconstruction.Game){Rings=field};
            survey.Draw(scene,null,light);
            return pixels;
        }
        var geometry=new Survey(w,h,new Orbit(0,30),false,new uint[w*h],mesh:mesh,
            lens:new(w,h,hit,new(hit.X,hit.Y-hit.Z)),calibration:Reconstruction.Game){Rings=wake};
        geometry.Draw(scene,null,light);
        var lifted=Enumerable.Range(0,w*h).Where(water.Receiver)
            .Select(i=>geometry.SurfaceAt(i%w,i/w)!.Value).ToArray();
        check(lifted.Any(p=>p.Z>hit.Z+.55f) && lifted.Any(p=>p.Z<hit.Z-.35f) &&
            lifted.Where(p=>MathF.Abs(p.Z-hit.Z)>.01f).All(p=>MathF.Abs(geometry.WaterHit(p).Z-hit.Z)<.001f),
            "real wave crests and troughs change survey depth without losing the cursor receiver");
        var still=Render(DisplayMode.Lit,default);
        var disturbed=Render(DisplayMode.Lit,wake);
        var changes=Enumerable.Range(0,w*h).Where(i=>still[i]!=disturbed[i]).ToArray();
        check(!Render(DisplayMode.Lit,wake,57).SequenceEqual(Render(DisplayMode.Lit,default,57)) &&
            Render(DisplayMode.SurfaceNormals,wake,57).SequenceEqual(Render(DisplayMode.SurfaceNormals,default,57)),
            "the wake follows a rotated camera without changing the normals view");
        check(changes.Length>5 && changes.All(water.Receiver) &&
            Render(DisplayMode.Original,wake).SequenceEqual(Render(DisplayMode.Original,default)),
            "model preview ripples only shade visible water while Original stays byte-identical");
    }

    static void Assemblies(Dictionary<string,SpriteEntry> entries,Action<bool,string> check)
    {
        const int aisle=12;
        var pages=ShoreLayout.Build(entries,aisle).ToArray();
        var ids=entries.Where(p=>p.Value.Category==ShoreCatalog.Category).Select(p=>p.Key);
        check(pages.Length==pages.Select(p=>p.Key).Distinct().Count() &&
            pages.SelectMany(p=>p.Models).OrderBy(id=>id).SequenceEqual(ids.OrderBy(id=>id)) &&
            pages.All(p=>p.Models.All(id=>p.Water.Values.Count(value=>value==id)>=2)),
            "each inventory shoreline has one home page with multiple instances of its own art");

        bool edges=true,selection=true,connected=true;
        foreach(var layout in pages)
        {
            var unseen=layout.Water.Keys.ToHashSet();
            var widths=new List<int>();
            while(unseen.Count>0)
            {
                var start=unseen.First();
                var queue=new Queue<(int X,int Y)>();
                queue.Enqueue(start);
                unseen.Remove(start);
                int count=0,left=start.X,right=start.X;
                while(queue.TryDequeue(out var cell))
                {
                    var (x,y)=cell;
                    count++;
                    left=Math.Min(left,x);
                    right=Math.Max(right,x);
                    foreach(var next in new[]{(x-1,y),(x+1,y),(x,y-1),(x,y+1)})
                        if(unseen.Remove(next))queue.Enqueue(next);
                }
                connected&=count>=32;
                widths.Add(right-left+1);
            }
            connected&=widths.Count>=2 && (layout.Label is "Beach" or "River mouth" ||
                widths.Any(width=>width>=20) && widths.Any(width=>width<15)) &&
                layout.Water.Keys.All(t=>t.Y>=1 && t.Y<20 && t.X>=2 && t.X<layout.End) &&
                !layout.Water.ContainsKey(layout.Entrance);
            foreach(var (pos,id) in layout.Water)
            {
                var mask=layout.Edges(pos.X,pos.Y);
                if(id.Length==0)
                {
                    edges&=(mask&(Dry.N|Dry.E|Dry.S|Dry.W))==0;
                    selection&=layout.TileAt(pos.X*16+8,pos.Y*16+8)==null;
                    continue;
                }
                var patch=ShoreCatalog.Neighbourhood(entries[id]);
                var example=ShoreTile.Neighbours(1,1,(x,y)=>patch[y*3+x]==null);
                var role=ShoreLayout.Role(example);
                int side=layout.SandReturn(pos.X,pos.Y);
                if(side>=0)
                {
                    var under=ShoreCatalog.Neighbourhood(entries["shore:beach:"+side]);
                    role|=ShoreLayout.Role(ShoreTile.Neighbours(1,1,(x,y)=>under[y*3+x]==null));
                }
                edges&=ShoreLayout.Role(mask)==role && (mask!=0 || layout.Label is "Swamp" or "Marsh");
                var tile=new ShoreTile(mask,-8,null);
                foreach(int u in new[]{0,7,15})
                foreach(int v in new[]{0,7,15})
                {
                    float z=tile.Height(u,v);
                    float worldY=pos.Y*16+v+.5f+z;
                    selection&=layout.TileAt(pos.X*16+u+.5f,worldY-z)==pos;
                }
            }
        }
        check(connected,"ponds, rivers and coastal bays have dry entrances and no isolated samples");
        check(edges,"every assembly bank including inside corners faces the same way as its native sprite");
        check(selection,"projected shoreline picks distinguish both banks, exclude open water and retain the clicked copy");
        var forest=pages.First();
        var farm=pages.Single(p=>p.Label=="Farm");
        var mountain=pages.Single(p=>p.Label=="Mountain");
        check(forest.Label=="Forest" && pages.Where(p=>p.Label!="River mouth")
            .All(p=>p.Water.Values.All(id=>id=="" || p.Models.Contains(id))) &&
            farm.Models.Contains("shore:outdoorsTileSheet:184") && mountain.Models.Contains("shore:outdoorsTileSheet:709") &&
            forest.Models.Contains("shore:outdoorsTileSheet2:537"),
            "the grass shore opens first and ordinary assemblies never substitute another palette for a missing turn");
        string ForestTile(int x,int y)=>forest.Water.GetValueOrDefault((x,y),"");
        const string river="shore:outdoorsTileSheet2:";
        check(ForestTile(15,6)==river+"984" && ForestTile(15,5)==river+"968" &&
            ForestTile(16,6)==river+"1067" && ForestTile(14,5)==river+"616" &&
            forest.Water.Where(c=>c.Value==river+"984").All(c=>
                ForestTile(c.Key.X,c.Key.Y-1)==river+"968" && ForestTile(c.Key.X+1,c.Key.Y)==river+"1067"),
            "the marked northeast bend and every wide Forest return have both companion frames in Original");
        check(ForestTile(78,9)==river+"893" && ForestTile(79,8)==river+"586" &&
            forest.Water.Where(c=>c.Value==river+"893").All(c=>
                ForestTile(c.Key.X,c.Key.Y+1)==river+"970" && ForestTile(c.Key.X,c.Key.Y+2)==river+"986" &&
                ForestTile(c.Key.X,c.Key.Y+3)==river+"586" && !forest.Water.ContainsKey((c.Key.X+1,c.Key.Y))),
            "each grassy shoulder stays attached to land and narrows back into a stone foot");
        foreach(var page in pages.Where(p=>p.Label is "Forest" or "Farm" or "Mountain" or "Highland" or "Oasis"))
        {
            int Width(int x,int y,int side)=>!page.Water.TryGetValue((x,y),out var id)?16:
                id==""?0:entries[id].ShoreWidths![side];
            int worst=0;
            foreach(var (x,y) in page.Water.Keys)
            {
                int side=0;
                foreach(var (dx,dy) in new[]{(0,-1),(1,0),(0,1),(-1,0)})
                {
                    worst=Math.Max(worst,Math.Abs(Width(x,y,side)-Width(x+dx,y+dy,side^2)));
                    side++;
                }
            }
            check(worst<=5,$"{page.Label} adjacent painted banks have no wide-to-open jumps (largest difference {worst}/16)");
        }
        foreach(var page in pages.Where(p=>p.Label is "Swamp" or "Marsh"))
        {
            var reeds=page.Water.Where(p=>p.Value!="" && entries[p.Value].Frame==14);
            check(reeds.Count()==2 && reeds.All(p=>page.Edges(p.Key.X,p.Key.Y)==0 &&
                page.Edges(p.Key.X,p.Key.Y+1)==0 && entries[page.Water[(p.Key.X,p.Key.Y+1)]].Frame==22),
                $"{page.Label} reed tops stay with their bases in open water");
        }
        bool grass=true;
        foreach(var page in pages)
        for(int y=0;y<20;y++)
        for(int x=0;x<page.End;x++)
        {
            if(page.Sandy || page.Water.ContainsKey((x,y)) || page.Board(x,y))continue;
            if(page==forest || ShoreTile.Neighbours(x,y,(u,v)=>page.Water.ContainsKey((u,v)))==0)
                grass&=page.Ground(x,y)==175;
        }
        check(grass && farm.Ground(10,1)==201 && mountain.Ground(10,1)==655,
            "seasonal grass covers dry ground right to the forest bank and meets each soil with its own one-tile border");
        var beach=pages.Single(p=>p.Label=="Beach");
        check(beach.Sandy && beach.Ground(0,0)==24 && beach.Ground(25,16)==24 &&
            beach.WaterBase.Sheet=="Maps/spring_beach" && beach.WaterLevel==-1 &&
            pages.Single(p=>p.Label=="Island").Ground(0,0)==39 &&
            pages.Single(p=>p.Label=="Island").WaterLevel==TidalArt.BeachWater && forest.WaterLevel==Terrain.DefaultWater &&
            pages.Single(p=>p.Label=="Farm").WaterLevel==Terrain.FarmWater,
            "the review beach continues seasonal sand to its border with a single shallow water level");
        check(beach.Water.Where(c=>c.Value!="").All(c=>
            (entries[c.Value].Frame>=370)==(ShoreTile.Neighbours(c.Key.X,c.Key.Y,beach.Board)!=0)),
            "only timber receives the pier trim while the beach uses sand");
        var mouth=pages.Single(p=>p.Label=="River mouth");
        check(mouth.Water.Where(c=>c.Value=="shore:outdoorsTileSheet2:417")
            .All(c=>mouth.Water[(c.Key.X+1,c.Key.Y)]==river+"418" &&
                mouth.Water[(c.Key.X,c.Key.Y-1)]==river+"602" && mouth.Water[(c.Key.X+1,c.Key.Y-1)]==river+"600" &&
                mouth.Water[(c.Key.X,c.Key.Y+1)]==river+"617" && mouth.Water[(c.Key.X+1,c.Key.Y+1)]==river+"617"),
            "the paired spillway has a narrow channel upstream and a continuous bank downstream");
        check(pages.Single(p=>p.Label=="Swamp").WaterBase==("Maps/witchSwampTiles",7) &&
            pages.Single(p=>p.Label=="Marsh").WaterBase==("Maps/bugLandTiles",7) &&
            pages.Single(p=>p.Label=="Oasis").WaterBase==("Maps/DesertTiles",124),
            "opaque shore paint and the open water behind it use the same native sheet");
        foreach(var (page,first) in new[]{(farm,1024),(mountain,1028),(forest,1032)})
        {
            string Id(int n)=>"shore:outdoorsTileSheet2:"+n;
            check(page.Water.Where(c=>c.Value==Id(first+1)).All(c=>
                page.Water.GetValueOrDefault((c.Key.X-1,c.Key.Y))==Id(first) &&
                page.Water.GetValueOrDefault((c.Key.X+1,c.Key.Y))==Id(first+2)),
                $"the {page.Label} waterline keeps all three parts of the painted edge together");
        }
        var rebuilt=ShoreLayout.Build(entries.Reverse().ToDictionary(p=>p.Key,p=>p.Value with
            {ReviewedRevision=p.Value.GeometryRevision}),aisle).ToDictionary(p=>p.Key);
        check(pages.All(page=>page.Water.SequenceEqual(rebuilt[page.Key].Water)),
            "approval and inventory ordering leave each assembly and its comment coordinates in place");
    }
}
