using System.Numerics;
namespace StardewPBR;

internal static class TerrainTests
{
    static void CliffChecks(Action<bool,string> check)
    {
        const int w=112,h=144;
        var tiles=new TileInfo[7*9];
        // Hill-top north bridge. Each list is ordered left to right.
        foreach(var (col,row,foot) in new[]{(0,6,542),(1,6,539),(2,7,540),
            (3,7,543),(4,7,442),(5,6,443),(6,6,542)})
            tiles[7*row+col]=new(false,CliffFoot:foot);
        var owners=new int[w*h];
        for(int y=120;y<134;y++)owners[y*w+14]=owners[y*w+16]=1;
        owners[90*w+69]=2;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,new[]{
            new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Grass,14,120,3,14),
            new Sprite(Kind.Grass,69,90,1,12)},Array.Empty<Vector2>(),null,tiles));
        check(Terrain.CliffStack(539,514,489) && Terrain.CliffStack(540,515,490) &&
              Terrain.CliffStack(442,417,392) && Terrain.CliffStack(443,418,393),
              "both pairs of Hill-top diagonal rock stacks are recognized");
        check(!Terrain.CliffStack(442,417,393) && !Terrain.CliffStack(384,359,334) &&
              Terrain.CliffStack(542,448,492) && Terrain.CliffStack(543,518,447),
              "reject mixed columns and fences while allowing rock variants");
        foreach(var (start,sign,baseY) in new[]{(16,1,108),(64,-1,124)})
        {
            var normal=Vector3.Normalize(new Vector3(-sign*.5f,1,0));
            var hits=Enumerable.Range(start,32).Select(x=>scene.Pick(x,78)).ToArray();
            check(hits.Select((hit,u)=>hit.Point.Y==baseY+(u+.5f)*sign*.5f &&
                 hit.Screen.Y==78.5f && hit.Normal==normal && hit.Form==Form.Fence).All(v=>v),
                 $"continuous diagonal {sign} across tile seam with geometric normals");
            check(hits.All(p=>Vector3.Distance(p.Light,p.Point+normal*Contact.StandOff)<.0001f &&
                 scene.Blockers[((int)MathF.Round(p.Point.Y)-1)*w+(int)p.Point.X]==60),
                 $"lantern and shadow wall follow the same diagonal {sign}");
            check(Enumerable.Range(start,32).All(x=>scene.Pick(x,42).Point.Z==60 &&
                 scene.Pick(x,138).Point.Z==0),"constant upper and lower terraces "+sign);
        }
        var blade=scene.Pick(14,120);
        check(blade.Form==Form.Cutout && blade.Point.Y==134 && blade.Point.Z==13.5f &&
              blade.Normal==Vector3.UnitY && scene.Pick(15,120).Form==Form.Plane,
              "grass rises from its base while the gap stays on the ground");
        check(scene.Sheets.Length==2 && scene.Sheets[0].Rows().Count()==28 &&
              scene.Sheets[0].Covers(16,125) && !scene.Sheets[0].Covers(15,125),
              "inspectable grass retains two distinct blades");
        var shade=new float[w*h];
        scene.Sheets[0].Project(shade,w,h,15,90,40,90,0);
        check(shade.Any(v=>v>0),"upright grass casts a directional shadow");
        check(scene.Pick(69,90).Form==Form.Cutout && scene.Terrain!.IsFace(90*w+69),
              "a foreground tuft leaves the underlying bank intact");
        foreach(int yaw in new[]{-18,18})
        {
            var survey=new Survey(w,h,new Orbit(yaw,40),true,new uint[w*h]);
            survey.Draw(scene);
            foreach(var (x,sign,edge) in new[]{(32,1,116),(80,-1,116)})
            {
                var mid=survey.Project(new Vector3(x,edge,30));
                var p=survey.SurfaceAt((int)mid.X,(int)mid.Y);
                check(p is Vector3 v && Math.Abs(v.Y-edge-(v.X-x)*sign*.5f)<.01f &&
                    Math.Abs(v.Z-30)<5,$"orbit hit follows cliff {sign} at yaw {yaw}");
            }
        }
    }
    static void ShoreCorner(Action<bool,string> check)
    {
        const int w=96,h=112,columns=w/16;
        var tiles=new TileInfo[w*h/256];
        var owners=new int[w*h];
        for(int row=0;row<3;row++)
        for(int col=1;col<5;col++)tiles[row*columns+col]=new(true);
        tiles[3*columns+2]=new(false,SurfaceZ:7);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(tiles[y/16*columns+x/16].Water)owners[y*w+x]=1;
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)};
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,
            Array.Empty<Vector2>(),Tiles:tiles){Profiles=new SpriteProfiles(w,h)});
        var land=scene.Terrain!;
        var corner=land.Shore(48*w+31);
        check(corner.A==-8 && corner.B==-8 && land.Height(47*w+31)==-8 &&
              scene.Pick(33,55).Point.Z==7,
              "the bank and water share their full edge next to an authored landing");
        check(Enumerable.Range(0,w*h).Where(land.Bank).All(i=>{
            var q=land.Shore(i);
            return 1+q.D-q.A>0 && 1+q.C-q.B>0;
        }),"every bank face progresses forward along the world shore");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(31,44,0));
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(scene));
        survey.Draw(scene);
        check(Enumerable.Range(0,w*h).Where(land.Bank).All(i=>
              survey.SurfaceAt(i%w,i/w) is Vector3 hit && Vector3.Distance(hit,scene.Pick(i%w,i/w).Point)<.003f),
              "the bank and raised landing retain their original camera coverage");
    }

    static void DesertWater(Action<bool,string> check)
    {
        check(DesertPond.Tile("Maps/DesertTiles",124) &&
            DesertPond.Tile(@"maps\DesertTiles",172) &&
            DesertPond.Tile("Maps/DesertTiles_Extended",25) &&
            !DesertPond.Tile("Maps/DesertTiles",120) &&
            !DesertPond.Tile("Maps/DesertTiles_Extended",16) &&
            !DesertPond.Tile("Maps/Beach",124),
            "desert wet tiles and shoreline overlays are distinct from ledges and other sheets");
        check(DesertPond.Draw("Maps/DesertTiles",192.001f,112.001f) &&
            DesertPond.Draw("Maps/DesertTiles_Extended",16,128) &&
            !DesertPond.Draw("Maps/DesertTiles",-64,112) &&
            !DesertPond.Draw("Maps/DesertTiles",192.1f,112),
            "desert pond draws recognise native atlas tiles with the game's UV inset");
    }

    static void MountainMine(Action<bool,string> check)
    {
        var rock=new Dictionary<(int,int),int>{
            {(53,2),468},{(54,2),467},{(55,2),446},{(52,5),543},{(56,5),543},
            {(69,5),469},{(69,6),494},{(69,7),519},{(69,8),544},
            {(71,0),467},{(71,1),447},{(71,2),517},{(71,3),542},{(70,4),113},{(71,4),114}};
        for(int y=3;y<=5;y++)
        for(int x=53;x<=55;x++)rock[(x,y)]=483+25*(y-3)+x-53;
        for(int y=0;y<=3;y++)
        {
            rock[(69,y)]=294+25*y;
            rock[(70,y)]=295+25*y;
        }
        int Rock(int x,int y)=>rock.GetValueOrDefault((x,y),-1);
        int Ground(int x,int y)=>(x,y)==(54,3)?217:-1;
        check(MinePortal.NativeWall(Rock,Ground) && MinePortal.NativeReturn(Rock),
            "the mine timber threshold and the paired side return match the authored Mountain atlas");
        rock[(55,4)]=507;
        check(MinePortal.NativeWall(Rock,Ground) &&
              MinePortal.Tile("Mountain","maps/spring_outdoorstilesheet",55,4,7*16,20*16),
            "the live mine lamp variant keeps the same rock course as the static atlas");
        check(!MinePortal.NativeWall(Rock,(_,_)=>-1) &&
              !MinePortal.NativeReturn((x,y)=>(x,y)==(69,8)?543:Rock(x,y)),
            "a missing threshold or mismatched lower toe leaves custom mountain terrain alone");

        const int w=352,h=160,origin=51*16;
        Scene Make(bool repaired)
        {
            var tiles=new TileInfo[w*h/256];
            int c=w/16;
            for(int i=0;i<tiles.Length;i++)
            {
                int x=i%c+origin/16,y=i/c;
                int foot=(x,y) switch {
                    (52 or 56,5)=>543,(69,8)=>544,(71,3)=>542,
                    (69,3)=>repaired?0:369,(70,3)=>370,_=>0};
                if(repaired && MinePortal.WallFoot(x,y))foot=543;
                bool opening=repaired && MinePortal.Opening(x,y);
                tiles[i]=new(false,CliffFoot:foot,CliffOpening:opening,MineCeiling:opening);
            }
            return new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new MapWindow(origin,0,w,h)));
        }
        var fixedScene=Make(true);
        var old=Make(false);
        int X(int col)=>col*16+8-origin;
        check(fixedScene.Pick(X(54),24).Point.Z==60 && old.Pick(X(54),24).Point.Z==0 &&
              fixedScene.Pick(X(53),68).Normal==Vector3.UnitY &&
              fixedScene.Pick(X(55),68).Normal==Vector3.UnitY,
            "native rock joins above the doorway and around both jambs");
        check(Enumerable.Range(48,48).All(y=>fixedScene.Pick(X(54),y).Point.Z==0) &&
              fixedScene.Terrain!.Support(X(54),48)==0 &&
              fixedScene.Blocks(91*w+X(53),12,int.MinValue) &&
              !fixedScene.Blocks(91*w+X(54),12,int.MinValue) &&
              fixedScene.Blocks(91*w+X(54),55,int.MinValue),
            "the central mine passage remains walkable at grade and transmits low light");
        check(fixedScene.Pick(X(69),8).Point.Z==60 &&
              old.Pick(X(69),8).Point.Z>fixedScene.Pick(X(69),8).Point.Z &&
              fixedScene.Pick(X(70),8).Point.Z==fixedScene.Pick(X(71),8).Point.Z &&
              fixedScene.Pick(X(70),80).Point.Z==0 && fixedScene.Pick(X(69),95).Point.Z>30,
            "one upper course meets the retaining wall without lifting the road or shortening the angled bluff");
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(w/2,h/2,0)),Survey.Prepare(fixedScene));
        survey.Draw(fixedScene);
        check(Enumerable.Range(0,112).All(y=>Enumerable.Range(X(52)-6,75).All(x=>
            survey.SurfaceAt(x,y) is Vector3 p &&
            Vector3.Distance(p,fixedScene.Pick(x,y).Point)<.009f)),
            "the mine roof, jambs and passage agree with every original-camera terrain sample");
    }

    static void MeadowBridge(Action<bool,string> check)
    {
        const int size=32;
        var tiles=new TileInfo[4];
        tiles[3]=new(Water:true,Deck:true,MeadowCreek:true,MeadowBridge:true);
        var shape=new SpriteProfiles(size,size);
        var owner=new int[size*size];
        for(int y=16;y<size;y++)
        for(int x=16;x<size;x++)
        {
            bool board=x is >=20 and <28;
            shape.DeckSample(x,y,board);
            owner[y*size+x]=board?2:1;
        }
        var floor=new float[18*18];
        Array.Fill(floor,(float)Terrain.DefaultWater);
        var frame=new Frame(size,size,new byte[size*size*3],owner,
            new[]{new Sprite(Kind.Ground,0,0,size,size),new Sprite(Kind.Water,16,16,16,16),
                new Sprite(Kind.Wood,20,16,8,16)},Array.Empty<Vector2>(),Tiles:tiles)
        {
            Profiles=shape,
            World=new WorldGeometry{Coast=new ShoreTile?[]{null,null,null,new(Terrain.DefaultWater,floor)}}
        };
        var terrain=new Terrain(frame,tiles);
        int deck=24+26*size,water=18+26*size;
        check(terrain.Plank(deck) && terrain.Height(deck)==0 && !terrain.Visible(deck) &&
            terrain.Bed(deck)==Terrain.DefaultWater && terrain.Visible(water) &&
            terrain.Height(water)==Terrain.DefaultWater,
            "a creek plank stays level and covers the visible lake even when it shares a fitted bank tile");
    }

    internal static void Run(Action<bool,string> check)
    {
        MountainMine(check);
        MeadowBridge(check);
        DesertWater(check);
        ShoreCorner(check);
        check(Terrain.ParseHeight("12")==12 && Terrain.ParseHeight("-64")==-64 && Terrain.ParseHeight("96")==96,
            "supported custom map height range");
        check(new string?[]{null,"","-65","97","12.5","water","NaN","999999999999"}.All(v=>Terrain.ParseHeight(v)==null),
            "missing, malformed and out-of-range heights use automatic detection");
        bool Sand(string name="Maps/Beach",float x=32,float u=48,float du=16)=>
            Terrain.MatchesBack(name,"beach.png",25,53,x,16,u,32,du,Math.Abs(du));
        check(Sand() && Sand(@"maps\BEACH.xnb",du:-16),"aligned Back art accepts normalized and flipped textures");
        check(!Sand("custom/foreground"),"unrelated sheet with the same atlas number stays upright");
        check(!Sand(x:36) && !Sand(u:52),"off-grid position and UV cannot impersonate a floor");
        check(!Sand(du:8),"scaled sprite cannot impersonate a floor tile");
        check(Terrain.MatchesBack("Maps/custom/sand","custom/sand",32,67,32,16,48,32,16,16),
            "custom tilesheet width controls source indexing");
        check(Terrain.MatchesBack("maps/spring_beach","Maps/spring_beach",17,42,304,256,
            128.00099f,32.001f,15.998005f,15.997996f),"actual in-game sand UV inset resolves to beach tile 42");
        check(!Sand(u:48.02f) && !Sand(du:15.98f),"larger UV or scale changes remain distinct from atlas inset");
        CliffChecks(check);
        const int w=96,h=96;
        var tiles=new TileInfo[36];
        var rgb=new byte[w*h*3];
        var owners=new int[w*h];
        for(int i=0;i<w*h;i++)
        {
            int x=i%w,y=i/w;
            bool river=y>=48, deck=river && x>=64 && x<80;
            tiles[y/16*6+x/16]=new(river,deck);
            owners[i]=river?(deck && x!=72?2:1):0;
            rgb[i*3]=river?(byte)20:(byte)190;rgb[i*3+1]=80;rgb[i*3+2]=river?(byte)210:(byte)22;
        }
        var f=new Frame(w,h,rgb,owners,new[]{new Sprite(Kind.Ground,0,0,w,48),
            new Sprite(Kind.Water,0,48,w,48),new Sprite(Kind.Wood,64,48,16,48)},Array.Empty<Vector2>(),null,tiles);
        var s=new Scene(f);
        var edge=s.Pick(40,40);var foot=s.Pick(40,47);var water=s.Pick(40,48);
        check(s.Pick(40,39).Point.Z==0 && edge.Point.Y==foot.Point.Y && foot.Point.Z==-7.5f &&
              water.Point.Z==-8 && edge.Normal==Vector3.UnitY && water.Normal==Vector3.UnitZ,
              "continuous eight-pixel face above the river");
        check(s.Pick(40,39).Light.Z==Contact.StandOff && edge.Light.Y==edge.Point.Y+Contact.StandOff && water.Light.Z==Contact.StandOff-8,
              "lantern follows ground, face and water normals");
        var r=s.Water!;
        check(r.Source(48*w+40)==47*w+40 && r.Source(55*w+40)==40*w+40,"reflected face joins the waterline");
        check(s.Terrain!.Tile(66,60).Water && !r.Receiver(60*w+66) && r.Receiver(60*w+72),
              "river footprint continues under the deck and through a one-pixel gap");
        // A vertical edge reflected across the same bank. Sample the
        // transition near the bank, half a tile out, and in open water.
        var image=new ReflectionImage();
        image.Begin(w,48,h);
        for(int y=48;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            if(!r.Receiver(i))continue;
            bool reflectedObject=x<40 || x>=80;
            image.Set(i,MirrorRay.From(reflectedObject?Vector3.UnitX:Vector3.UnitY,reflectedObject?Vector3.UnitZ:default,
                reflectedObject?.6f:.2f,r.Clearance(i)));
        }
        image.BlurRows();
        var sharp=image.At(49*w+39);
        var middle=image.At(55*w+39);
        var soft=image.At(68*w+39);
        check(sharp.Color.X==.6f && sharp.Color.Y==0 && sharp.Color.X>middle.Color.X &&
            middle.Color.X>soft.Color.X && soft.Color.Y>.05f && soft.Sun.Z==soft.Color.X &&
            Math.Abs(soft.Mix-soft.Color.X-soft.Color.Y)<.0001f,
            "shore contact stays sharp as reflected albedo, sunlight and coverage diffuse together offshore");
        check(image.At(70*w+72).Color==.2f*Vector3.UnitY && image.At(70*w+71).Mix==0 &&
            image.At(70*w).Color==.6f*Vector3.UnitX,
            "reflection diffusion stops at dry planks and never wraps between rows");
        // A single bright farmer texel in open water. Both axes must
        // share the ten percent budget, including the outline.
        image.Begin(9,0,9);
        for(int i=0;i<81;i++)
            image.Set(i,MirrorRay.From(i==40?Vector3.UnitX:Vector3.Zero,default,.6f,16,i==40));
        image.BlurRows();
        check(Math.Abs(image.At(40).Color.X-.9f*.6f)<.00001f &&
            Math.Abs(image.At(40).Mix-.6f)<.00001f && image.At(39).Color.X is >0 and <.016f &&
            image.At(38).Color.X==0 && image.At(22).Color.X==0,
            "farmer reflections retain ninety percent detail after both passes without a broad halo");
        var l=new Lighting(s);
        LightWindow Sample(int mx,int my,float seconds=0,Cutout[]? actors=null,int x=0)
        {
            var t=new LightWindow(w-x,h){View=new(x,0,w-x,h,mx,my),Seconds=seconds,Actors=actors??Array.Empty<Cutout>()};
            l.RenderLive(t);return t;
        }
        var a=Sample(40,22);var b=Sample(40,72);
        check(a.Scale[48*w+40]!=b.Scale[48*w+40] && a.Scale[44*w+40]!=b.Scale[44*w+40],
            "lantern crossing the lip changes both shade and face light");
        var c=Sample(40,72,2);var crop=Sample(40,72,2,null,14);
        check(c.Emit.Where((v,i)=>i/w>48).Where((v,i)=>v!=b.Emit[i+49*w]).Any(),"water ripples without input");
        check(c.Emit[62*w+65]==b.Emit[62*w+65],"animation stays off bridge planks");
        check(crop.Emit.Select((v,i)=>v==c.Emit[i/(w-14)*w+i%(w-14)+14]).All(v=>v),"water stays fixed to map while panning");
        var pose=new Cutout(48,40,16,20);
        for(int x=43;x<52;x++)for(int y=25;y<40;y++)pose.Paint(x,y,0xff0000ff);
        var d=Sample(40,72,2,new[]{pose});
        var bare=Sample(40,72,2);
        check(d.Emit[64*w+42]!=bare.Emit[64*w+42] && d.Emit[64*w+40]==bare.Emit[64*w+40],
            "the moving reflection softens into adjacent water within its two-pixel footprint");
        check(d.Emit[62*w+48]!=bare.Emit[62*w+48] && bare.Emit.SequenceEqual(c.Emit),"moving reflection clears immediately when actor leaves");
        l.ComposeLive(d,Array.Empty<Cutout>());
        check(d.Emit.SequenceEqual(bare.Emit) && d.Scale.SequenceEqual(bare.Scale),
            "removing a prop clears its reflection without waiting for new water lighting");
        l.ComposeLive(d,new[]{pose});
        check(d.Emit[62*w+48]!=bare.Emit[62*w+48],"restoring a prop reflects it on the same frame");
        Cutout Mark(int anchor,int y,uint ink)
        {
            var art=new Cutout(40,anchor,4,24);
            art.Paint(40,y,ink);
            return art;
        }
        var hidden=Mark(34,32,0xffdd00ff);
        var mirrors=new Dictionary<int,Reflections.ActorSample>();
        r.UpdateActors(new[]{hidden},mirrors);
        check(!mirrors.ContainsKey(51*w+40) && r.Source(51*w+40)==44*w+40,
            "the bank reflection occludes the farther object along the same mirrored ray");
        var near=Mark(39,31,0xff66cc88);
        var far=Mark(32,17,0xff1166cc);
        int target=62*w+40;
        r.UpdateActors(new[]{near,far},mirrors);
        var winner=mirrors[target];
        r.UpdateActors(new[]{far,near},mirrors);
        check(winner==new Reflections.ActorSample(31,0xff66cc88) && mirrors[target]==winner,
            "both moving orderings pick the nearer reflected surface");
        // Curved front and rear facets project farther than a single row.
        // Preserve literal cuts between limbs while filling the solid torso.
        var figure=new Cutout(40,39,16,24){IsFarmer=true};
        for(int py=16;py<39;py++)
        for(int px=34;px<46;px++)
            if(py<33 || px<39 || px>40)figure.Paint(px,py,0xff123456);
        figure.Volume=ActorVolume.FromSprite(figure,.32f,ActorProfile.Default);
        r.UpdateActors(new[]{figure},mirrors);
        check(mirrors.Count>0 && mirrors.All(entry=>entry.Value.Farmer &&
            new Reflections.Sample{Mirror=entry.Key}.Resolve(mirrors,16).Farmer),
            "the winning farmer pose selects the fine reflection filter in the game camera");
        bool solid=true;
        for(int px=34;px<46;px++)
        {
            var rows=mirrors.Keys.Where(i=>i%w==px).Select(i=>i/w).ToArray();
            if(rows.Length<16 || rows.Max()-rows.Min()+1!=rows.Length)solid=false;
        }
        check(solid && mirrors.Keys.All(i=>r.Receiver(i) && i%w>=34 && i%w<46),
            "the reflected rounded figure has no missing interior rows or spill onto the bank");
        check(!mirrors.ContainsKey(57*w+40) && mirrors.ContainsKey(57*w+36) && mirrors.ContainsKey(57*w+44),
            "the opening between reflected boots stays transparent");
        var stroke=new CursorRipples();
        stroke.Update(s,s.Pick(31,61).Point,0);
        var disturbance=stroke.Update(s,s.Pick(42,64).Point,.07);
        var live=new LightWindow(w,h){View=new(0,0,w,h,40,72),Rings=disturbance};
        l.PrepareSoftware(live);
        var farmer=new[]{figure};
        var movingImage=l.Receivers(live,farmer,null,null).Data.ToArray();
        // Leave the exact same crest, surface shading and highlights.
        // Only the sampling position of the reflected figure changes.
        for(int i=0;i<live.Water.Count;i++)
        {
            var sample=live.Water[i];
            live.Water[i]=(sample.Index,sample.Surface with {Bend=default});
        }
        var steadyImage=l.Receivers(live,farmer,null,null).Data;
        var warped=Enumerable.Range(0,w*h).Where(i=>movingImage[i].Glow!=steadyImage[i].Glow).ToArray();
        check(warped.Length>4 && warped.All(r.Receiver) && warped.Any(mirrors.ContainsKey),
            "an active cursor wake displaces the reflected farmer on wet pixels independently of glints");
        r.UpdateActors(Array.Empty<Cutout>(),mirrors);
        check(mirrors.Count==0,"a departed volume leaves no reflected spans");
        var wave=Reflections.Waves(83,97,1.112f);
        check(Math.Abs(wave.Normal.Length()-1)<.001f && wave!=Reflections.Waves(83,97,2),
            "directional waves keep moving with unit normals");
        check(Reflections.Waves(83,97,1.112f)==wave,"water is deterministic at the same world point");
        var clear=Sky.At(765,1140,1200,0,0);
        var unlit=clear with {Beam=Vector3.Zero};
        var wet=clear with {Rain=1};
        var empty=new Vector3[w*h];
        (Vector3,Vector3) OpenWater(int i,Sky sky)
        {
            Vector3 factor=Vector3.One,emission=Vector3.Zero;
            var sample=r.Prepare(i,1.125f,sky,sky.Ambient,empty,empty,empty,empty);
            sample.Apply(sample.Resolve(null,r.Clearance(i)),1,ref factor,ref emission);
            return (factor,emission);
        }
        bool noSpots=true,noRings=true;
        for(int y=64;y<94;y++)
        for(int x=4;x<60;x++)
        {
            int i=y*w+x;
            var baseline=OpenWater(i,clear);
            noSpots &= baseline==OpenWater(i,unlit);
            noRings &= baseline==OpenWater(i,wet);
        }
        check(noSpots,"open water has no repeated circular sun highlights");
        check(noRings,"rain adds no ring pattern when sky lighting is held constant");
        var blue=new Cutout(48,40,16,20);
        for(int x=43;x<52;x++)for(int y=25;y<40;y++)blue.Paint(x,y,0xffff0000);
        var changed=Sample(40,72,2,new[]{blue});
        check(changed.Emit[62*w+48]!=d.Emit[62*w+48],"a tint change alone recolors the reflection");
        var flying=new Cutout(48,32,16,20){AnchorY=40};
        flying.Paint(48,31,0xffff0000);
        check(s.Pick(48,31,new[]{flying}).Point.Z==8.5f,"flight changes altitude while retaining the ground point");
        var pixels=new uint[w*h];
        var storm=Sky.At(820,1140,1200,1,1);
        var crowd=Enumerable.Range(0,64).Select(k=>{
            var body=new Cutout(k+12,52+k%6,6,10);
            for(int j=0;j<10;j++)body.Paint(k+12,body.Y-1-j,0xff22ddff);
            return body;
        }).ToArray();
        var frame=new LightWindow(w,h){View=new(0,0,w,h,45,42),Sky=storm,Seconds=1.125f,Actors=crowd};
        l.RenderLive(frame);
        uint[] probe=(uint[])frame.Emit.Clone();
        frame.Actors=Array.Empty<Cutout>();l.RenderLive(frame);
        check(!frame.Emit.SequenceEqual(probe),"a crowd changes the storm-lit scene");
        frame.Actors=crowd;l.RenderLive(frame);
        check(frame.Emit.SequenceEqual(probe),"returning the same crowd restores its exact water and shadow pixels");
        frame.Fishing=true;frame.Actors=Array.Empty<Cutout>();l.RenderLive(frame);
        probe=(uint[])frame.Emit.Clone();frame.Seconds+=.75f;l.RenderLive(frame);
        check(frame.Emit.SequenceEqual(probe),"rod use suspends ripples and reflections to protect the line");
        var orbit=new Survey(w,h,new Orbit(0,45),false,pixels);
        orbit.Draw(s);
        var projected=orbit.Project(water.Point+new Vector3(0,12,0));
        check(orbit.SurfaceAt((int)projected.X,(int)projected.Y) is Vector3 hit && Math.Abs(hit.Z+8)<.001f,
            "orbit sees the river below ground");
        var deckTiles=(TileInfo[])tiles.Clone();
        deckTiles[4*6+4]=new(true,true,12);
        var raised=new Scene(f with {Tiles=deckTiles});
        check(raised.Pick(68,65).Point.Z==12 && raised.Pick(72,65).Point.Z==-8,
            "local deck height leaves the adjacent water plane alone");
        var noon=Sky.At(765,1140,1200,0,0);
        l.Render(pixels,40,24,Layer.Lit,Options.Default,noon);
        var second=new uint[w*h];
        l.Render(second,40,24,Layer.Lit,Options.Default,noon,2);
        check(!pixels.SequenceEqual(second) && pixels[62*w+65]==second[62*w+65],
            "inspector water responds to wave phase but the deck remains still");
        l.Render(pixels,40,24,Layer.Shadows,Options.Default);
        check((pixels[48*w+40]&255)<(pixels[75*w+40]&255),"bank casts a shadow on near water");
    }
}
