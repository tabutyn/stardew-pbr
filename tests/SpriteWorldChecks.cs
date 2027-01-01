using System.Numerics;
using StardewPBR;

internal static class SpriteWorldChecks
{
    const string Rock="outdoorsTileSheet",Wood="outdoorsTileSheet2";

    static Frame Slice(TerrainSpriteMap map,int tx,int ty,int width,int height)
    {
        int w=width*16,h=height*16;
        return new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[width*height],Area:new(tx*16,ty*16,w,h))
            {TerrainSprites=map,Reconstruction=Reconstruction.Game};
    }

    internal static void Run(Action<bool,string> check)
    {
        check(PlacementRules.Prefer(Design.TownCart,Design.MapFareMeter) &&
            !PlacementRules.Prefer(Design.MapFareMeter,Design.TownCart) &&
            PlacementRules.Prefer(Design.TownCart,Design.MapTrailBox),
            "a complete assembly takes priority over a fallback pair in either discovery order");
        check(OutdoorPair.Match(100,129)==Design.TownStump && OutdoorPair.Match(933,958)==Design.TownCart &&
            OutdoorPair.Match(243,268)==Design.MapTrailBox && OutdoorPair.Match(1032,1057)==Design.MapFareMeter &&
            OutdoorPair.Match(124,129)==null && OutdoorPair.Match(243,269)==null,
            "stump, cart and box assemblies require the correct upper and lower frames everywhere");
        foreach(var layout in Enum.GetValues<TerrainLayout>())
        {
            var builder=new TerrainSpriteMap.Builder(5,5,layout);
            for(int y=0;y<5;y++)for(int x=0;x<5;x++)
                builder.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            var f=Slice(builder.Finish(),0,0,5,5);
            f.Tiles![12]=new(false,SurfaceZ:12,SiteSurface:true);
            var land=new Terrain(f,f.Tiles);
            check(land.Height(40*80+40)==12 && land.Support(40,41)==12 && land.Height(40*80+24)==0,
                $"{layout} explicit map elevation survives the final projection without lifting its neighbor");
            var banks=new Terrain(f with {PlumbBanks=true},f.Tiles);
            check(Enumerable.Range(0,80*80).All(i=>land.Height(i)==banks.Height(i) &&
                land.SourceAt(i)==banks.SourceAt(i)), $"{layout} changing shore style leaves dry terrain intact");
            if(layout==TerrainLayout.Outdoor)
                check(land.DrySteps().Count(step=>step.Step==12)==4,
                    "the final join audit includes all four boundaries of an authored height override");
        }
        var farm=new TerrainSpriteMap.Builder(6,5,TerrainLayout.Outdoor);
        for(int x=0;x<6;x++)farm.Add(x,2,new(Rock,"Front",413,TerrainRole.Crest));
        var occluded=new Scene(Slice(farm.Finish(),0,0,6,5));
        check(occluded.Terrain!.Height(44*96+48)==SpriteTile.Rise && occluded.Terrain.Support(48,45)==0 &&
            occluded.Terrain.Support(48,54)==SpriteTile.Rise,"foreground grass hides the lower path without lifting the farmer");

        var forest=new TerrainSpriteMap.Builder(4,4,TerrainLayout.Forest);
        var lawn=Slice(forest.Finish(),0,0,4,4);
        lawn.World.ForestBluffs=true;
        for(int j=8;j<16;j++)lawn.Tiles![j]=new(true);
        Array.Fill(lawn.Owner,1,2048,2048);
        lawn=lawn with {Profiles=new SpriteProfiles(64,64),Sprites=new[]{lawn.Sprites[0],new Sprite(Kind.Water,0,32,64,32)}};
        var bank=new Scene(lawn);
        check(bank.Terrain!.Height(31*64+24)==0 && bank.Terrain.Height(38*64+24)==-8,
            "Forest water never seeds a second slope across dry grass");
        check(SpriteTile.Get(new(Rock,412)).Kind==ReliefKind.WestHigh &&
            SpriteTile.Get(new(Rock,415)).Kind==ReliefKind.EastHigh &&
            new CliffBoundary(East:6,North:14).FirstUpper(14)==6,
            "opposed returns retain the handedness of their own sprite");
        OpenShelf(check);
        PublishedFields(check);
        LandingEdges(check);
        StackedSockets(check);
        ConnectedColumns(check);
        foreach(int west in new[]{437,439})
        {
            var corner=new TerrainSpriteMap.Builder(6,6,true);
            for(int y=0;y<6;y++)
            for(int x=0;x<6;x++)
            {
                corner.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                int id=x==3 && y<2?416:x==3 && y==2?415:x==2 && y==2?west:x==2 && y>2?391:0;
                if(id!=0)corner.Add(x,y,new(Rock,"Buildings",id,TerrainRole.Wall));
            }
            var cornerMap=corner.Finish();
            var placement=cornerMap.Landscape!.At(3,2);
            var cornerScene=new Scene(Slice(cornerMap,1,1,4,4));
            var cornerCrop=new Scene(Slice(cornerMap,3,2,2,2));
            check(placement.Asset==SpriteTile.Get(new(Rock,415)) &&
                Enumerable.Range(0,16).All(y=>cornerScene.Height[(16+y)*64+33]==cornerCrop.Height[y*32+1]) &&
                cornerScene.Terrain!.Instances.Any(p=>p.Part==placement.Asset.Body),
                $"415 retains its complete body beside {west} across capture windows");
        }
        TerrainSpriteMap Make(uint ink)
        {
            var b=new TerrainSpriteMap.Builder(12,16,true);
            for(int x=0;x<12;x++)
            {
                for(int y=0;y<16;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                foreach(int y in new[]{3,10})
                {
                    if(y==10 && x is 4 or 5)continue;
                    for(int i=0;i<4;i++)
                        b.Add(x,y+i,new(Rock,i==0?"Front":"Buildings",467+25*i,TerrainRole.Ground),sample:(_,_)=>ink);
                }
            }
            for(int x=4;x<=5;x++)
            {
                b.Add(x,9,new(Wood,"Back",736+x-4,TerrainRole.Ground),1);
                for(int j=10;j<13;j++)b.Add(x,j,new(Rock,"Back",338,TerrainRole.Ground));
                b.Add(x,13,new(Wood,"Back",752+x-4,TerrainRole.Ground),1);
            }
            return b.Finish();
        }
        int rise=SpriteTile.Rise;
        var map=Make(0xffaa6677);
        var world=map.Landscape!;
        check(world.RegionCount==3 && world.At(0,0).Z==rise*2 && world.At(7,8).Z==rise && world.At(4,15).Z==0,
            "town assembly counts courses from layered sprite connections");
        var asset=world.At(0,3).Asset!;
        check(asset==world.At(8,10).Asset && asset!=SpriteTile.Get(new(Wood,467)) &&
            asset.Model==Make(0xff998877).Landscape!.At(6,10).Asset!.Model,
            "town cliff buffers survive season, layer, level and position changes with distinct atlas identities");
        var frame=Slice(map,0,0,12,16);
        var terrain=new Terrain(frame,frame.Tiles!);
        bool continuous=true,flat=true;
        for(int x=0;x<frame.Width;x++)
        for(int y=0;y<frame.Height;y++)
        {
            int i=y*frame.Width+x;
            if(y<48 || y>=224)flat&=terrain.Height(i)==(y<48?2*rise:0);
            if(y>0)
            {
                // A convex stone can turn under its face. Check the two
                // actual rails at each tile seam independently below.
                bool stone=world.At(x/16,y/16).Asset?.Sculpted==true ||
                    world.At(x/16,(y-1)/16).Asset?.Sculpted==true;
                float drop=terrain.Height(i-frame.Width)-terrain.Height(i);
                continuous&=stone?drop>=0 && drop<2:Math.Abs(drop)<=1.001f;
            }
        }
        check(continuous && flat,"town every projected column joins both flat landings and both wall rails without gaps");
        var stair=world.Flights[0];
        float vertical=stair.Rise*Reconstruction.Game.ZScale;
        check(Math.Abs(stair.Bottom-stair.Top-stair.Rise-vertical)<.0001f &&
            stair.Profile(stair.Bottom)==0 && stair.Profile(stair.Top-stair.Reach)==rise &&
            terrain.IsRamp(stair.Top*frame.Width+68),
            "town timber flight has physical 45 degree pitch, flat lower landing and eased upper approach");
        var window=Slice(map,2,4,7,10);
        var crop=new Terrain(window,window.Tiles!);
        check(Enumerable.Range(0,window.Owner.Length).All(i=>crop.Height(i)==terrain.Height(
            (i/window.Width+64)*frame.Width+i%window.Width+32)),"town moving a crop across both flights preserves every height");
        var scene=new Scene(frame);
        var assets=scene.World.Landscape.Value;
        check(assets.Count(m=>ReferenceEquals(m.Model,asset.Model))==22,
            "town renderer instances the same GPU rock instead of rebaking each column");
        check(terrain.Instances.Count(p=>p.Asset.Kind==ReliefKind.Flight)==8 &&
            assets.Where(m=>ReferenceEquals(m.Model,SpriteTile.Get(new(Rock,338)).Model)).Count()==6,
            "repeated timber tread frames use a shared inclined asset");
        check(terrain.Instances.Any(p=>p.Asset.Kind==ReliefKind.Floor) &&
            assets.Any(m=>ReferenceEquals(m.Model,SpriteTile.Get(new(Rock,175)).Model)),
            "dry Back tiles retain a reusable floor mesh");
        Projection(scene,check);
        IndependentLayers(check);
        CrestOwnership(check);
        StairCorners(check);
        RecessedCourse(check);
        TerraceBridge(check);
        RepeatedStones(check);
        TimberVault(check);
        TieredBank(check);
        ExtendedStairs(check);
        int total=StairVisit.Stops.Length;
        check(StairVisit.Next(-1,false)==0 && StairVisit.Next(-1,true)==total-1 &&
            Enumerable.Range(0,total).All(j=>StairVisit.Next(StairVisit.Next(j,false),true)==j),
            "stair review cycles through every stop in both directions");
        StoneLanding(check);
        foreach(var key in new[]{new SpriteKey(Rock,338),new("town",932),new("town",963),new("town",998),new(Wood,790)})
        {
            var tile=SpriteTile.Get(key);
            var rows=Enumerable.Range(key.Id==790?12:0,tile.TreadEnd-(key.Id==790?12:0)).Select(v=>tile.Cell(5,v)).ToArray();
            float slope=Reconstruction.Game.StairRise(1);
            check(rows.Any(c=>c.A==c.D) && rows.Any(c=>c.A-c.D>slope) &&
                rows.Any(c=>Math.Abs(c.A-c.D-slope)<.001f) &&
                rows.All(c=>c.A>=c.D && c.A-c.D<1 && c.A==c.B && c.D==c.C) &&
                Math.Abs(rows[0].A-rows[^1].D-rows.Length*slope)<.001f &&
                tile.Panels.ToArray().Any(p=>p.A.Z==p.D.Z && p.A.Z>0 && p.Normal.Z>.999f),
                $"stair {key.Id} has horizontal mesh treads, exposed 45 degree ground and upright risers without folds");
        }
        // Directional shadow envelope in the mesh used by the GPU.
        // Shared sockets remain level, the projecting turf is inside them.
        foreach(int id in new[]{446,467,468})
        {
            var model=SpriteTile.Get(new(Rock,id)).Model;
            float End(int x)=>model.Vertices.Where(v=>v.X==x).Max(v=>v.Y+v.Z);
            float middle=model.Vertices.Where(v=>v.X>0 && v.X<16).Max(v=>v.Y+v.Z);
            check(End(0)==End(16) && middle>End(0)+1 && model.Max.Z==rise,
                $"rock {id} casts a shaped crest with flat sockets from its indexed vertices");
        }
        check(Enumerable.Range(0,16).All(v=>SpriteTile.Get(new(Rock,494)).Cell(15,v)==default &&
            SpriteTile.Get(new(Rock,491)).Cell(0,v)==default),
            "exposed rock ends meet the floor with a whole outer texel on both sides");
        RigidTerraces(check);
        Returns(check);
        WholeLibrary(check);
        TrailBend(check);
        RockJoins(check);
    }

    // A free-standing rim does not split this field. Its stamps must
    // nevertheless survive intact, even behind another foreground layer.
    static void CrestOwnership(Action<bool,string> check)
    {
        foreach(bool mirror in new[]{false,true})
        {
            int x=mirror?4:2,y=mirror?3:1,dx=mirror?1:-1;
            int turn=mirror?439:438,side=mirror?391:394,inside=mirror?415:412;
            var b=new TerrainSpriteMap.Builder(8,9,TerrainLayout.Outdoor);
            for(int j=0;j<9;j++)
            for(int i=0;i<8;i++)
                b.Add(i,j,new(Rock,"Back",175,TerrainRole.Ground),sample:(_,_)=>0xff336699);
            b.Add(x+dx,y,new(Rock,"Buildings",414,TerrainRole.Crest));
            b.Add(x,y,new(Rock,"Front",turn,TerrainRole.Crest),
                sample:(u,v)=>{
                    int column=mirror?15-u:u;
                    bool solid=v>=6 && column<14 && !(column==13 && v==6) ||
                        column==14 && v==12 || u==8 && v==4;
                    return solid?0xffaabbcc:0u;
                });
            b.Add(x,y,new(Rock,"AlwaysFront",20,TerrainRole.Ground),sample:(_,_)=>0xffffffff);
            b.Add(x,y+1,new(Rock,"Buildings",side,TerrainRole.Crest));
            b.Add(x,y+2,new(Rock,"Front",side+25,TerrainRole.Crest));
            b.Add(x,y+3,new(Rock,"Buildings",inside,TerrainRole.Crest));
            b.Add(x-dx,y+3,new(Rock,"Front",413,TerrainRole.Crest));
            var map=b.Finish();
            var land=map.Landscape!;
            var corner=land.At(x,y);
            check(land.RegionCount==1 && corner.Asset?.Key.Id==turn && land.Source(x,y)?.Source.Layer=="Front" &&
                land.Layers(x,y) is {Parts.Length:2} cut && cut.Parts[0].Mesh.Panels.Length==141 &&
                cut.At(0).Layer.Source.Id==175 && cut.At(72).Layer.Source.Id==turn,
                $"the original Front #{turn} owns its mask above one continuous field");
            float Edge(int a,int b,int row)=>SpriteLandscape.HorizontalGap(land.At(Math.Min(a,b),row),land.At(Math.Max(a,b),row));
            check(Edge(x,x+dx,y)==0 && Edge(x,x-dx,y+3)==0 &&
                Enumerable.Range(y,3).All(row=>SpriteLandscape.VerticalGap(land.At(x,row),land.At(x,row+1))==0),
                $"both turns of #{turn} share every socket with the complete return");
            var slice=Slice(map,x,y,1,1);
            var terrain=new Terrain(slice,slice.Tiles!);
            int road=11*16+(mirror?1:14);
            check(terrain.Height(road)==corner.Mount && terrain.Height(road+16)>corner.Mount,
                $"transparent approach stays below the first painted side of crest #{turn}");
            check(terrain.PublishedRocks().Single().Draw is { } draw && draw.Asset==corner.Asset &&
                draw.Part.Model.Vertices==corner.Asset.Model.Vertices && draw.Offset.Z==corner.Mount &&
                draw.Part.Model.Indices.Length==141*6 &&
                Enumerable.Range(0,256).All(k=>terrain.Height(k)==land.Socket(16*x+k%16,16*y+k/16).Center),
                $"a one-cell crop retains the original indexed crest #{turn}, seat and exposed ground");
        }
    }

    static void VerifyLanding(SpriteLandscape land,SpriteLandscape.Stair run,Action<bool,string> check)
    {
        float board=run.Low+run.Rise;
        int v=run.Top-1;
        bool level=true;
        for(int x=run.X;x<run.X+run.Width;x++)
        {
            var tiles=land.Approach(x/16,v/16)!;
            var c=tiles[(v%16)*16+x%16];
            level&=Math.Abs(c.D-board)<.0001f && Math.Abs(c.C-board)<.0001f &&
                Math.Abs(c.A-run.Ground(x,v+c.A))<.0001f && Math.Abs(c.B-run.Ground(x+1,v+c.B))<.0001f &&
                Math.Abs(c.A-board)<.04f && Math.Abs(c.B-board)<.04f &&
                run.Profile(v+2)<=board && run.Profile(v+4)<board-.5f;
        }
        check(level,"the entire stair head shares a level lip with the approach and breaks sharply onto the first tread");

        int turns=0;
        bool square=true;
        foreach(int x in new[]{run.X/16-1,(run.X+run.Width)/16})
        for(int y=run.Top/16;y>0;y--)
        {
            if(land.At(x,y).Asset?.Boundary is not { Turn:true } edge ||
                land.Layers(x,y) is not { } tile)continue;
            turns++;
            bool left=x*16<run.X;
            int high=run.Low+SpriteTile.Rise;
            for(int p=0;p<256;p++)
            {
                int u=p%16,row=p/16;
                ref readonly var piece=ref tile.At(p);
                var c=piece.Mesh.Cell(u,row);
                bool shelf=row>=6 && (left?u<14:u>=2);
                square&=(edge.FirstUpper(u)<=row)==shelf;
                if(shelf)
                    square&=c.A+piece.Z==high && c.B==c.A && c.C==c.A && c.D==c.A;
                else if(piece.Layer.Tile.Barrier)
                    square&=piece.Layer.Solid(p) && c==piece.Layer.Tile.Cell(u,row);
                else
                {
                    var lower=run.Surface(x*16+u,y*16+row,piece.Z);
                    square&=c==lower;
                }
            }
            break;
        }
        check(square && turns==2,"both corners turn through 90 degrees with a flat shelf and a separate approach regardless of the paint mask");
    }

    // The lower rail rises towards the corner but retains a rock face
    // all the way to the turn. Only the end of the side is flush.
    static void CheckClosedLip(Scene scene,int left,int right,int row,float z,Action<bool,string> check,int south=10)
    {
        var t=scene.Terrain!;
        int width=scene.W;
        bool west=t.Support(left,row)>t.Support(right-1,row);
        int inner=west?right-1:left,outer=west?left:right-1;
        bool fits=t.Support(inner,row)<t.Support(outer,row) && t.Support(outer,row)<z-1;
        float last=t.Support(inner,row);
        for(int k=0;k<right-left;k++)
        {
            int x=inner+(west?-k:k);
            float foot=t.Support(x,row);
            fits&=foot>=last-.001f && foot<=z+.001f;
            if(foot<z-.001f)fits&=t.StairShoulderBack(row*width+x);
            for(int y=row;y<row+south;y++)fits&=t.Height(y*width+x)==z;
            last=foot;
        }
        check(fits && !t.StairShoulderBack(row*width+left-1) && !t.StairShoulderBack(row*width+right),
            $"stair dip keeps a visible drop to the far turn across {right-left} columns");
        CheckStairWall(scene,inner,row,(int)z,check);
        CheckStairWall(scene,(inner+outer)/2,row,(int)z,check);
        CheckStairWall(scene,outer,row,(int)z,check);
        check(ConnectedCourseChecks.CatalogSides(scene),
            "the shoulder does not extrude a hidden wall from screen edges");
    }

    static Survey Overhead(Scene scene,uint[] image)
    {
        int w=scene.W,h=scene.H;
        var lens=new OrbitLens(w,h,new(w/2,h/2,0),new(w/2,h/2));
        var top=new Survey(w,h,new(0,90),false,image,null,lens,Survey.Prepare(scene),
            calibration:scene.Frame.Reconstruction,channel:DisplayMode.Original);
        top.Draw(scene);
        return top;
    }

    static bool MatchesFloor(Terrain terrain,int i,float z)
    {
        int stored=terrain.FloorAt(i);
        return z>=stored-.0001f && z<stored+1.0001f;
    }

    // Check the triangles from above. Neither the projected row nor the
    // center column specifies how high the ground is behind a corner.
    static void CheckHiddenSlope(Scene scene,int reference,int left,int right,int row,int high,
        Action<bool,string> check,uint? backing=null)
    {
        var terrain=scene.Terrain!;
        int wall=row+high,width=scene.W;
        var image=new uint[width*scene.H];
        var top=Overhead(scene,image);
        var area=scene.Frame.Area;
        var run=terrain.Landscape!.Flights.ToArray().Single(s=>s.X<=reference+area.X && s.X+s.Width>=reference+area.X);
        bool same=true,paint=true;
        int count=0;
        for(int x=left;x<right;x++)
        {
            same&=Math.Abs((top.SurfaceAt(x,wall)?.Z??0)-high)<.001f;
            int first=(int)MathF.Ceiling(row+terrain.Support(x,row)-.5f);
            for(int y=first;y<wall;y++)
            {
                float expected=run.Ground(x+area.X+.5f,y+area.Y+.5f);
                float z=top.SurfaceAt(x,y)?.Z??float.NaN;
                same&=Math.Abs(z-expected)<.035f && MatchesFloor(terrain,y*width+x,z);
                if(backing.HasValue)paint&=image[y*width+x]==backing;
                count++;
            }
        }
        check(same && count>0,$"the hidden slope matches the continuous ground, floor and sharp rear cut across {count} samples");
        if(backing.HasValue)check(paint,"concealed stair ground keeps the Back paint beneath the upper grass");
    }

    // Independent world-space regression at the west Town stairs. Use
    // measured cliff ports and the rigid 41-row flight. This catches a
    // uniform strip, a changed radius, a tile edge and a missing floor
    // even when the game camera and a recropped view agree perfectly.
    static void WestLanding(TerrainSpriteMap map,Action<bool,string> check)
    {
        var scene=new Scene(Slice(map,13,35,15,16));
        var top=Overhead(scene,new uint[scene.W*scene.H]);
        var area=scene.Frame.Area;
        float Height(int x,int y)=>top.SurfaceAt(x-area.X,y-area.Y)?.Z??float.NaN;
        double board=41/(1+1/Math.Sqrt(3));
        double center=684+board;
        double radius2=62*62+Math.Pow(center-700,2);
        double tail=Math.Exp(-2.5);
        int samples=0,wrongFloor=0,missing=0;
        double error=0;
        float jump=0,bend=0;
        // The second diagonal ends at (272,726). East of the 438
        // corner, the hidden strip ends at the actual wall at Y=700.
        static int End(int x)=>x switch {
            <272=>694+x-240,
            <288=>726+((x-272)*2+1)*6/32,
            <318=>732,
            <354=>710,
            _=>700
        };
        for(int x=240;x<420;x++)
        for(int y=640;y<End(x);y++)
        {
            double px=x+.5,py=y+.5;
            double t=Math.Pow(Math.Max(0,(318-px)/78),2)+Math.Pow(py-center,2)/radius2;
            double weight=t>=1?0:(Math.Exp(-2.5*t)-tail*(1+2.5*(1-t)))/(1-3.5*tail);
            double expected=54+(board-54)*weight;
            if(px>354)
            {
                // The turn is 44 across from the tread, with 10 still
                // to run south and 18 to blend into the eastern grass.
                double q=Math.Pow((py-700)/(Math.Sqrt(radius2)+700-center),2);
                double depth=q>=1?0:5*(Math.Exp(-2.5*q)-tail*(1+2.5*(1-q)))/(1-3.5*tail);
                double a=(px-354)/44,b=Math.Min(1,(px-398)/18);
                expected=px<398
                    ? expected+(54-depth-expected)*a*a*(3-2*a)-depth*44/31*a*a*(1-a)
                    : 54-depth*(1-b)*(1-b)*(1+2*b-b*18/31);
            }
            float z=Height(x,y);
            if(!float.IsFinite(z)){missing++;continue;}
            error=Math.Max(error,Math.Abs(z-expected));
            if(!MatchesFloor(scene.Terrain!,(y-area.Y)*scene.W+x-area.X,z))wrongFloor++;
            samples++;
            if(x>=242 && y<End(x-1) && y<End(x-2))CheckNeighbours(Height(x-1,y),Height(x-2,y));
            if(y>=642)CheckNeighbours(Height(x,y-1),Height(x,y-2));
            void CheckNeighbours(float near,float far)
            {
                jump=Math.Max(jump,Math.Abs(z-near));
                bend=Math.Max(bend,Math.Abs(z-2*near+far));
            }
        }
        check(samples==12880 && missing==0 && wrongFloor==0 && error<.03,
            $"Town continuous ground over {samples} samples, {missing} gaps, {wrongFloor} floor errors, max height error {error:F4}");
        check(jump<1 && bend<.1f,
            $"Town smooth away from cliff edges, largest step {jump:F4}, largest slope change {bend:F4}");
        check(Math.Abs(Height(335,646)-54)<.001f && Height(335,653)<53.9f && Height(245,698)>53.8f &&
            Height(255,698)<53 && Height(376,699) is >37 and <40 &&
            Height(397,699) is >48 and <50 && Height(398,695) is >48 and <50 &&
            Height(354,699)<29 && Height(354,700)>53.99f,
            "Town north and west slope starts, hidden ground, visible outer corner and sharp inner turn");

        bool tip=Height(397,700)==54 && Height(398,700) is >48 and <50;
        for(int x=398;x<418;x++)
        for(int y=700;y<=710;y++)
        {
            float z=Height(x,y);
            tip&=z>=Height(x,y-1)-.05f && z<=54.001f && z-Height(x,y-1)<1 &&
                Math.Abs(z-Height(x+1,y))<1 && MatchesFloor(scene.Terrain!,(y-area.Y)*scene.W+x-area.X,z);
            if(x>=416 || y==710)tip&=Math.Abs(z-54)<.001f;
        }
        check(tip,$"Town outer side eases from {Height(398,700):F2} to {Height(398,710):F2} without a second ledge");

        // A tread and a cap can meet along a projection ray. From above
        // the join is concealed, while oblique views see its entire side.
        var mesh=Survey.Prepare(scene);
        var lens=new OrbitLens(128,88,new(323-area.X,692-area.Y,36),new(64,44),1.5f);
        foreach(int yaw in new[]{35,45,60,75,135,165,205,225})
        {
            var orbit=new Survey(scene.W,scene.H,new(yaw,43),false,new uint[128*88],null,lens,mesh,
                calibration:scene.Frame.Reconstruction,channel:DisplayMode.Lit);
            orbit.Draw(scene);
            int holes=0;
            for(int y=0;y<88;y++)
            for(int x=0;x<128;x++)
                if(orbit.SurfaceAt(x,y)==null)holes++;
            check(holes==0,$"Town landing and tread sides at yaw {yaw} have {holes} gaps");
        }
    }

    // A full extra row before the boards, repeated middle stones,
    // and a change of sheet midway down the east side.
    static void TimberVault(Action<bool,string> check)
    {
        const string island="island_tilesheet_1";
        foreach(int offset in new[]{0,4})
        {
            int cols=14+offset,rows=14+offset;
            var b=new TerrainSpriteMap.Builder(cols,rows,TerrainLayout.Outdoor);
            int[] west={438,444,469,494,519,544},east={439,416,441,466,491,1338,1370};
            for(int i=0;i<rows;i++)
            for(int j=0;j<cols;j++)
            {
                int x=j-offset,y=i-offset;
                bool tread=x is 4 or 5 && y is >=5 and <9;
                bool entrance=x is 7 or 8 && y is 9 or 10;
                int floor=entrance?1339+(x-7)+(y-9)*32:tread?x==4?338:312:175;
                b.Add(j,i,new(entrance?island:Rock,"Back",floor,TerrainRole.Ground),sample:(_,_)=>0xff654321);
                int stone=x switch {
                    3 when y is >=4 and <10=>west[y-4],
                    6 when y is >=4 and <11=>east[y-4],
                    >=7 and <=9 when y==7=>2017+x-7,
                    >=7 and <=9 when y==8=>1307+x-7,
                    9 when y is 9 or 10=>1341+(y-9)*32,
                    <3 when y is >=6 and <10=>467+25*(y-6),
                    >9 when y is >=7 and <11=>467+25*(y-7),
                    _=>-1
                };
                if(stone<0)continue;
                b.Add(j,i,new(stone>=1300?island:Rock,x is 7 or 8?"AlwaysFront":"Buildings",stone,TerrainRole.Wall),
                    sample:(u,v)=>stone==1307 && u>11 && v>=13?0u:0xff987654);
            }
            var map=b.Finish();
            var f=Slice(map,offset,offset,14,14);
            f.Tiles![14+11]=new(false,SurfaceZ:13);
            var scene=new Scene(f);
            var land=scene.Terrain!;
            var steps=land.Landscape!.Flights.ToArray().Single();
            var shift=16*offset;
            check(steps.X==64+shift && steps.Top==80+shift && steps.Bottom==144+shift &&
                land.Support(40,96)==SpriteTile.Rise && land.Support(11*16+4,24)==13,
                "a translated timber terrace and a custom ground datum keep independent support");
            check(Enumerable.Range(80,64).All(y=>land.Height(y*f.Width+72)==land.Height(y*f.Width+88) &&
                    Math.Abs(land.Height(y*f.Width+72)-steps.Surface(72+shift,y+shift).Center)<.001f) &&
                land.Support(72,144)==steps.Low,"both painted treads and the landing share one physical stair");
            check(land.Support(120,162)==steps.Low && land.Support(136,162)==steps.Low &&
                land.Height(134*f.Width+119)>steps.Low+24 && land.Height(136*f.Width+137)>steps.Low+24 &&
                land.Height(150*f.Width+104)>steps.Low && land.Height(150*f.Width+152)>steps.Low,
                "the recessed floor remains open under the two lintels and between the stone jambs");
            var crop=Slice(map,offset+2,offset+6,9,6);
            var cut=new Terrain(crop,crop.Tiles!);
            check(Enumerable.Range(0,crop.Owner.Length).All(i=>Math.Abs(cut.Height(i)-
                land.Height((i/crop.Width+96)*f.Width+i%crop.Width+32))<.001f),
                "cropping away the stair head preserves the tread, arch and stone profile");
            var survey=new Survey(f.Width,f.Height,new(0,45),false,new uint[f.Width*f.Height],null,
                OrbitLens.FromGame(f.Width,f.Height,Vector2.Zero,new(80,128,0)),Survey.Prepare(scene));
            survey.Draw(scene);
            check(Enumerable.Range(80,64).All(y=>Enumerable.Range(64,32).All(x=>
                survey.SurfaceAt(x,y) is Vector3 hit && Vector3.Distance(hit,scene.Pick(x,y).Point)<.008f)),
                "every projected timber step agrees with the game camera and picking");
        }
        var left=TerrainCatalog.Returns(new(island,1307));
        var right=TerrainCatalog.Returns(new(island,1308));
        check(left.Any(f=>f.Normal==Vector3.UnitX) && right.Any(f=>f.Normal==-Vector3.UnitX) &&
            left.Concat(right).Count(f=>f.Normal==-Vector3.UnitZ)==2 && left.Concat(right).All(f=>f.Normal.Y==0),
            "the rock arch has two inward jambs and a ceiling without a curtain across the opening");
    }

    // Three terraces, with a bare timber opening through ordinary wall
    // middles and a wet boundary interrupted by two pairs of tall plants.
    static void TieredBank(Action<bool,string> check)
    {
        const int w=21,h=26;
        var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            bool wet=y<3;
            bool stair=x is 10 or 11 && y is >=7 and <11 or >=13 and <17 or >=19 and <23;
            b.Add(x,y,new TerrainSprite(Rock,"Back",wet?197:stair?x==10?338:312:175,TerrainRole.Ground)
                {Water=wet},sample:(_,_)=>wet?0xff003366:0xff00ff00);
        }
        void RockAt(int x,int y,int id)=>b.Add(x,y,new(Rock,"Buildings",id,TerrainRole.Wall));
        RockAt(10,2,413);
        for(int level=0;level<3;level++)
        {
            int left=7-2*level,right=13+2*level,head=7+6*level;
            int rear=level==0?3:head-6;
            RockAt(left,rear,437);
            RockAt(right,rear,389);
            for(int y=rear+1;y<head-1;y++)
            {
                RockAt(left,y,416);
                RockAt(right,y,419);
            }
            if(level>0)
            {
                RockAt(left+1,head-6,413);
                RockAt(right-1,head-6,413);
            }
            RockAt(left,head-1,441);
            RockAt(right,head-1,444);
            for(int x=left;x<=right;x++)
            for(int row=0;row<4;row++)
                if(x!=10 && x!=11)
                    RockAt(x,head+row,x==12 && row==3?442:(x==left?466:x==right?469:467)+25*row);
        }
        var map=b.Finish();
        var land=map.Landscape!;
        int rise=SpriteTile.Rise;
        check(land.Flights.ToArray().Select(s=>s.Low).SequenceEqual(new[]{2*rise,rise,0}) &&
            land.At(10,2).Asset?.Maximum==3*rise && land.At(10,2).Mount==0,
            "a submerged path around a grass terrace cannot erase a flight or shorten its rear stone");
        check(land.RearBanks.Select(p=>p.X).SequenceEqual(new[]{8,9,11,12}) &&
            land.RearBanks.All(p=>p.Z==0 && SpriteTile.Get(p.Model).Maximum==3*rise) &&
            map.LandingPaint(land,8,4,3,.00001f)?.Color(0)==0xff003366,
            "interrupted rear sockets share the submerged bed and preserve the low-side material");
        check(new[]{10,12}.All(x=>land.Corners.Any(p=>p.X==x*16 && p.Y==7*16+3*rise &&
            p.Z==3*rise && p.Side==(x==10?1:-1))),
            "both cut stair cheeks seat at the upper edge even with a tapered foot");
    }

    static void TerraceBridge(Action<bool,string> check)
    {
        // A short shelf rejoins the low field beyond a cove. Use a
        // different run length and both directions, with no location.
        foreach(int dir in new[]{1,-1})
        {
            int X(int n)=>dir>0?3+n:10-n;
            const int count=5,y=2;
            var b=new TerrainSpriteMap.Builder(15,16,TerrainLayout.Outdoor);
            for(int i=0;i<15;i++)
            for(int j=0;j<16;j++)b.Add(i,j,new(Rock,"Back",175,TerrainRole.Ground));
            void Wall(int n,int row,params int[] ids)
            {
                foreach(int id in ids)b.Add(X(n),row++,new(Rock,"Buildings",id,TerrainRole.Ground));
            }
            for(int i=0;i<count;i++)
            {
                Wall(i,y,467,490,542);
                if(i>=2)Wall(i,y+5,467,492,518,492,518,542);
            }
            Wall(count,y,468,493,518);
            Wall(count,y+4,444,469,494,519,544);
            var land=b.Finish().Landscape!;
            check(Enumerable.Range(0,count).All(i=>
                land.At(X(i),y).Asset is { } top && DiagonalCourse.Inclined(top.Key) &&
                DiagonalCourse.Inclined(land.At(X(i),y+2).Asset!.Key) &&
                land.At(X(i),y+2).Mount==i*16 &&
                SpriteLandscape.VerticalGap(land.At(X(i),y),land.At(X(i),y+1))==0 &&
                SpriteLandscape.VerticalGap(land.At(X(i),y+1),land.At(X(i),y+2))==0),
                $"short shelf follows the measured lower courses with rigid vertical faces in direction {dir}");
        }
        foreach(int row in new[]{4,11})
        foreach(bool crossed in new[]{false,true})
        {
            int x=crossed?2:4,y=crossed?2:3;
            int[][] columns={new[]{342,367,392,492,493,518,492,493,518,489,448,2,543},
                new[]{368,393,418,34,492,0,447,493,71,518,70,518,540}};
            var b=new TerrainSpriteMap.Builder(10,19,TerrainLayout.Outdoor);
            for(int i=0;i<10;i++)
            for(int j=0;j<19;j++)
            {
                int id=j==y+row && (i==x-1 || i==x+2)?812:175;
                if(i>=x && i<x+2 && j>=y && j<y+13)id=columns[i-x][j-y];
                b.Add(i,j,new(id<100?Wood:Rock,"Back",id,TerrainRole.Ground));
                if(crossed && j==y+row && (i==x || i==x+1))
                    b.Add(i,j,new(Rock,"Buildings",780+i-x,TerrainRole.Ground),
                        sample:(_,v)=>v==7?0u:0xff774311u);
            }
            var map=b.Finish();
            var land=map.Landscape!;
            check(Enumerable.Range(0,12).All(j=>Enumerable.Range(x,2).All(i=>
                SpriteLandscape.VerticalGap(land.At(i,y+j),land.At(i,y+j+1))==0)) &&
                land.At(x,y).Mount==184 && land.At(x+1,y+12).Mount==0,
                $"native half-pitch columns reach the actual thirteenth frame with crossing {crossed} on row {row}");
            check(Enumerable.Range(0,13).All(j=>
                SpriteLandscape.HorizontalGap(land.At(x,y+j),land.At(x+1,y+j))<.001f),
                $"paired supports share both side ports, crossing {crossed} on row {row}");
            var f=Slice(map,x-1,y+row-1,4,3);
            var terrain=new Terrain(f,f.Tiles!);
            var planks=terrain.Instances.Where(p=>p.Source?.Source.Id is 780 or 781).ToArray();
            check(planks.Length==(crossed?2:0) && (!crossed ||
                land.Layers(x,y+row) is {} split && split.At(0).Layer.Source.Id==780 &&
                split.At(7*16).Layer.Source.Id==columns[0][row] &&
                split.Parts.Any(p=>p.Layer.Source.Id==columns[0][row] && p.Mesh.Panels.Length==256) &&
                Enumerable.Range(0,31).All(u=>{
                    var a=land.Socket(x*16+u,(y+row)*16);
                    var b=land.Socket(x*16+u+1,(y+row)*16);
                    return a.B==b.A && a.B-a.A==b.B-b.A;
                })),
                $"native deck has its own contacts and the complete rock behind it with crossing {crossed} on row {row}");
        }
    }

    static void RecessedCourse(Action<bool,string> check)
    {
        check(SpriteTile.NativeRole(new(Rock,1370))==TerrainRole.Ground &&
            SpriteTile.NativeRole(new(Rock,1396))==TerrainRole.Wall &&
            new[]{96,98}.All(id=>SpriteTile.NativeRole(new(Wood,id))==TerrainRole.Base),
            "a spill overlay leaves the underlying rock intact and both open secondary feet end their courses");
        foreach(int offset in new[]{0,3})
        {
            int x=offset+2,y=offset+3,size=11+offset;
            var b=new TerrainSpriteMap.Builder(size,size,TerrainLayout.Outdoor);
            for(int i=0;i<size;i++)
            for(int j=0;j<size;j++)b.Add(i,j,new(Rock,"Back",175,TerrainRole.Ground));
            int[][] columns={new[]{299,64,80,96},new[]{467,1396,1397},new[]{468,82,98},
                new[]{296,321,518,542},new[]{467,70,1,523}};
            for(int i=0;i<columns.Length;i++)
            for(int j=0;j<columns[i].Length;j++)
            {
                int id=columns[i][j];
                b.Add(x+i,y+4-columns[i].Length+j,new(id<100?Wood:Rock,"Buildings",id,TerrainRole.Ground));
            }
            var map=b.Finish();
            var land=map.Landscape!;
            check(Enumerable.Range(0,columns.Length).All(i=>
                Enumerable.Range(y+4-columns[i].Length,columns[i].Length-1).All(row=>
                    SpriteLandscape.VerticalGap(land.At(x+i,row),land.At(x+i,row+1))==0)),
                $"a recessed course and repeated middle frames meet their actual sockets at offset {offset}");
            check(land.At(x,y).Asset?.Key.Family==CliffSpan.Shoulder &&
                land.At(x+3,y).Asset?.Key.Family==CliffSpan.Shoulder &&
                Enumerable.Range(1,2).All(i=>land.At(x+i,y+1).Mount+land.At(x+i,y+1).Asset!.Top==
                    land.At(x+i,y+3).Mount+40),
                $"both shoulders descend to the same three-frame recess at offset {offset}");
        }
    }

    static void RepeatedStones(Action<bool,string> check)
    {
        foreach(int offset in new[]{0,3})
        {
            int cols=9+offset,rows=15+offset,left=3+offset,first=5+offset;
            var b=new TerrainSpriteMap.Builder(cols,rows,TerrainLayout.Outdoor);
            int[] west={438,444,469,494,519,494,519,519,544};
            int[] east={439,441,466,491,54,54,54,516,541};
            for(int x=0;x<cols;x++)
            for(int y=0;y<rows;y++)
            {
                int k=y-first+3;
                int path=x>=left-1 && x<=left+2 && k>=3 && k<8?338:175;
                b.Add(x,y,new(Rock,"Back",path,TerrainRole.Ground),sample:(_,_)=>0xff987654);
                if(k<0 || k>=west.Length || x!=left-1 && x!=left+2)continue;
                bool outside=x==left-1;
                int id=outside?west[k]:east[k];
                b.Add(x,y,new(id==54?Wood:Rock,"Buildings",id,TerrainRole.Ground),
                    sample:(u,v)=>(outside?u>10:u<5)?0u:0xff786755);
            }
            var map=b.Finish();
            var world=map.Landscape!;
            var run=world.Flights[0];
            int high=run.Low+104;
            foreach(int x in new[]{left-1,left+2})
            {
                int y=first-3;
                bool seated=world.ReturnAt(x,y)==run && world.ReturnAt(x,y+1)==run;
                float z=high;
                for(int row=y+1;row<=first+5;row++)
                {
                    var p=world.At(x,row);
                    seated&=p.Asset!=null && p.Mount+p.Asset.Top==z;
                    z=p.Mount+p.Asset!.Bottom;
                }
                check(seated && z==run.Low,$"stair cheek at {x},{y} seats each middle on the next stone up to the high turn");
            }
            var scene=new Scene(Slice(map,left-1,first-3,4,9));
            check(ConnectedCourseChecks.CatalogSides(scene) && world.Ends.Any(p=>p.X==left+2 &&
                p.Y==first+1 && p.Stone.Side==-1 && p.Stone.X==(left+2)*16+1),
                $"offset {offset} keeps the second-sheet return in the shared terrain mesh");
        }
    }

    static void CheckStairWall(Scene scene,int x,int y,int z,Action<bool,string> check)
    {
        var mesh=Survey.Prepare(scene);
        check(scene.Terrain!.StairShoulderBack(y*scene.W+x) &&
            !mesh.Ground.Any(p=>p.A.X==x && p.A.Y==y+z && p.N==-Vector3.UnitY && p.RockSide),
            "a rear stair contact retains its support without inventing a backing");
    }

    static void StoneLanding(Action<bool,string> check)
    {
        // A raised street tests translation of both halves of the foot
        // mesh. The left shoulder exposes the paving under a second layer.
        const int w=9,h=18,tx=3,top=4*16+12,toe=7*16+5;
        var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Town);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            bool opening=x==tx || x==tx+1;
            bool stone=x>=tx-1 && x<=tx+1;
            int id=stone?y switch {
                4=>790,5=>932,6=>963+(x&1),7=>998+((x+1)&1),8=>736+((x+1)&1),_=>175
            }:175;
            string family=id==790?Wood:id==175?Rock:"town";
            b.Add(x,y,new(family,"Back",id,TerrainRole.Ground),sample:(_,_)=>0xff778899);
            if(y>=12 && y<16 || !opening && y>=4 && y<8)
                b.Add(x,y,new(Rock,"Buildings",467+25*(y%4),TerrainRole.Wall),
                    sample:(u,_)=>u<13?0xff663322:0u);
        }
        var map=b.Finish();
        var world=map.Landscape!;
        var s=world.Flights.ToArray().Single();
        var scene=new Scene(Slice(map,0,0,w,h));
        var t=scene.Terrain!;
        check(s.Top==top && s.Bottom==toe && s.Low==SpriteTile.Rise &&
            Math.Abs(s.Rise-Reconstruction.Game.StairRise(41))<.001f,
            "Town stone stair uses exactly 41 sloped rows above a raised street");
        bool seated=true;
        for(int x=tx*16-3;x<(tx+2)*16;x++)
        for(int y=toe-5;y<toe+31;y++)
        {
            int i=y*scene.W+x;
            float z=(s.Profile(y)+s.Profile(y+1))*.5f;
            seated&=t.IsRamp(i)==(y<toe) && Math.Abs(t.Height(i)-z)<.001f &&
                Math.Abs(t.Support(x,y)-s.Profile(y))<.001f;
        }
        check(seated && world.DescribePixel(48,toe-1).Contains("Stairs") &&
            world.DescribePixel(48,toe)=="Floor" && world.DescribePixel(47,toe).StartsWith("Floor"),
            "treads, exposed shoulders, foot support and inspector switch together at the first cobble");
        foreach(int id in new[]{998,999})
        {
            var tile=SpriteTile.Get(new("town",id));
            var instance=scene.World.Landscape.Value.Single(m=>m.Model==tile.Model);
            var vertices=instance.Model.Vertices;
            check(instance.Offset.Z==s.Low && vertices.Any(v=>v.Y==5 && v.Z==0) &&
                vertices.Any(v=>v.Y==16 && v.Z==0) &&
                vertices.All(v=>Math.Abs(v.Z-(s.Profile(toe-5+(int)MathF.Round(v.Y-v.Z))-s.Low))<.001f) &&
                SpriteTile.Get(new("town",id-262)).Kind==ReliefKind.Floor,
                $"Town {id} GPU triangles land at row five and the next paver is flat");
        }
    }

    static void ExtendedStairs(Action<bool,string> check)
    {
        // Both rear corners turn south. The left one continues along
        // two more tiles. On the right the second port points away.
        const int w=12,h=16,head=7;
        TerrainSpriteMap Make(int rows,bool missing=false,bool gap=false)
        {
            var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Town);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int r=y-head;
                bool tread=x is 5 or 6 && r>=0 && r<rows;
                bool end=tread && (r==0 || r==rows-1);
                int id=!tread?175:r==0?736+x-5:r==rows-1?752+x-5:missing && r==1 && x==6 || gap && r==2?175:338;
                b.Add(x,y,new(end?Wood:Rock,"Back",id,TerrainRole.Ground),end?1:0,sample:(_,_)=>0xff456789);
                int stone=(x,y) switch {
                    (2 or 7,4)=>439,(4 or 9,4)=>438,(3 or 8,4)=>413,
                    (4,>4)=>394,(7,>4)=>391,
                    (2,5 or 6)=>391,(9,5)=>394,(9,6)=>391,_=>-1
                };
                if(stone>0)b.Add(x,y,new(Rock,"Front",stone,TerrainRole.Wall));
            }
            return b.Finish();
        }

        var spaced=Make(5,gap:true);
        var separated=spaced.Landscape!.Flights.ToArray().Single();
        int start=(head+2)*16;
        var t=new Scene(Slice(spaced,0,0,w,h)).Terrain!;
        check(Enumerable.Range(start,16).All(row=>
                Math.Abs(separated.Profile(row)-separated.Profile(row+1)-Reconstruction.Game.StairRise(1))<.001f &&
                Math.Abs(t.Height(row*w*16+80)-(separated.Profile(row)+separated.Profile(row+1))*.5f)<.001f) &&
            separated.Profile(start-14)==separated.Profile(start-13) &&
            separated.Profile(start+18)==separated.Profile(start+19),
            "separate timber steps leave an uninterrupted 45 degree strip of bare dirt");
        var map=Make(4);
        var world=map.Landscape!;
        var run=world.Flights.ToArray().Single();
        check(run.Top==121 && run.Bottom==176 && run.West.SouthRun==42 && run.East.SouthRun==26 &&
            world.ReturnAt(2,6)==run && world.ReturnAt(9,6)==null &&
            Make(6).Landscape!.Flights is [{Width:32,Top:121,Bottom:208}] &&
            Make(4,true).Landscape!.Flights.Length==0,
            "paired caps measure narrow flights of different lengths and stop at mismatched treads and side ports");
        var scene=new Scene(Slice(map,0,0,w,h));
        var terrain=scene.Terrain!;
        bool continuous=true,monotone=true;
        foreach(var side in new[]{run.West,run.East})
        {
            bool left=side==run.West;
            int x=left?run.X-side.Span:run.X+run.Width+side.Span;
            int inner=left?run.X:run.X+run.Width;
            for(int row=run.Top-run.Reach;row<=side.Lip;row++)
            {
                float last=run.Approach(inner,row);
                for(int j=1;j<=side.Span+side.Outside;j++)
                {
                    float next=run.Approach(inner+(left?-j:j),row);
                    monotone&=next>=last-.0001f;
                    last=next;
                }
            }
            float z=run.Ground(x,side.Lip+run.Shelf);
            continuous&=z<run.Shelf-1;
            for(int k=1;k<=side.SouthRun;k++)
            {
                float next=run.Ground(x,side.Lip+run.Shelf+k);
                continuous&=next>=z && next-z<1;
                z=next;
            }
            continuous&=z==run.Shelf;
            for(int row=side.Lip;row<side.Lip+side.SouthRun;row++)
            {
                int inside=row*scene.W+(left?x:x-1),outside=row*scene.W+(left?x-1:x);
                float v=terrain.Height(outside);
                var seat=world.At(x/16,row/16);
                if(seat.Asset?.Boundary is {Rear:false})
                {
                    float Surface(int index)=>seat.Mount+seat.Cell(index%scene.W%16,row%16).Center;
                    continuous&=Math.Abs(terrain.Height(inside)-Surface(inside))<.001f &&
                        Math.Abs(v-Surface(outside))<.001f;
                    continue;
                }
                // At the corner the outer strip belongs to the rock,
                // while the approach continues independently behind it.
                int column=outside%scene.W;
                continuous&=terrain.Height(inside)==run.Shelf && v<=run.Shelf &&
                    v==seat.Mount+seat.Cell(column%16,row%16).Center &&
                    Math.Abs(terrain.Support(column,row+1)-run.Surface(column,row).Bottom)<.001f;
            }
        }
        check(monotone,"unequal wall lengths cannot put a second low spot between a stair and either corner");
        check(continuous && ProjectionErrors(scene)==0,
            "the floor follows both multi-tile sides to their last connected port while grass above stays level");
    }

    static void OpenShelf(Action<bool,string> check)
    {
        check(TerrainSpriteMap.HasCourses(1,4,(_,y)=>new SpriteKey(Rock,467+25*y)) &&
            !TerrainSpriteMap.HasCourses(1,4,(_,y)=>y==3?new SpriteKey(Rock,542):null),
            "automatic outdoor assembly requires a real rock course and foot");
        const int w=24,h=17;
        var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(x is >=6 and <=17 && y is >=8 and <=11)
                b.Add(x,y,new(Rock,"Buildings",467+25*(y-8),TerrainRole.Wall));
            if(x==5 && y==6)b.Add(x,y,new(Rock,"Buildings",439,TerrainRole.Wall));
        }
        var map=b.Finish();
        var scene=new Scene(Slice(map,0,0,w,h));
        // Along the centre, beyond the grade wrapping around the ends,
        // the lower path stays at its original datum all the way out.
        float Floor(int row)=>scene.Terrain!.Height(row*w*16+11*16+8);
        check(Floor(0)==0 && Floor(126)==SpriteTile.Rise &&
            Enumerable.Range(192,h*16-192).All(y=>Floor(y)==0) &&
            Enumerable.Range(0,126).All(y=>Floor(y)<=Floor(y+1)) &&
            !scene.Terrain!.DrySteps().Any(),
            "a field connected around a bluff rolls up to the crest, including buried turns, without a false column");
    }

    static void StairCorners(Action<bool,string> check)
    {
        const int width=10,height=14;
        var b=new TerrainSpriteMap.Builder(width,height,TerrainLayout.Outdoor);
        for(int x=0;x<width;x++)
        for(int y=0;y<height;y++)
        {
            bool stair=x is >=3 and <=5 && y is >=4 and <=9;
            int id=stair?y switch {
                4=>new[]{736,769,737}[x-3],
                9=>new[]{752,768,753}[x-3],
                _=>338+x%2
            }:175;
            b.Add(x,y,new(stair && y is 4 or 9?Wood:Rock,"Back",id,TerrainRole.Ground),sample:(_,_)=>0xff234516);
            if(x is not (2 or 6) || y<3)continue;
            bool left=x==2;
            int side=y==3?(left?438:439):(left?394:391);
            b.Add(x,y,new(Rock,"Front",side,TerrainRole.Wall),
                sample:(u,v)=>(left?u:15-u)<12 && v>=5?0xff384f61:0u);
        }
        var map=b.Finish();
        var land=map.Landscape!;
        var frame=Slice(map,0,0,width,height);
        var scene=new Scene(frame);
        var run=land.Flights.ToArray().Single();
        check(run.X==48 && run.Width==48 && run.Top==73 && run.Bottom==160 &&
            land.UnmetGrades==0 && land.At(4,1).Z==run.Low+SpriteTile.Rise,
            "three-column timber flight takes its full width and height from the matching caps and foot");
        bool fits=true;
        foreach(int x in new[]{2,6})
        {
            int inner=x==2?15:0;
            for(int y=3*16;y<run.Bottom;y++)
            {
                int i=y*frame.Width+16*x;
                float z=(run.Profile(y)+run.Profile(y+1))*.5f;
                fits&=Math.Abs(scene.Terrain!.Height(i+inner)-z)<.001f;
                for(int u=0;u<16;u++)
                {
                    var part=land.Layers(x,y/16)?.At(y%16*16+u);
                    if(part is { } p && p.Layer.Tile.Barrier)
                    {
                        float original=p.Layer.Tile.Cell(u,y%16).Center+p.Z+land.At(x,y/16).Infill;
                        fits&=Math.Abs(scene.Terrain.Height(i+u)-original)<.001f;
                    }
                    else fits&=scene.Terrain.Height(i+u)>=Math.Min(run.Low+SpriteTile.Rise,z)-.001f;
                }
            }
            var turn=land.Layers(x,3);
            fits&=turn!=null && turn.At(8*16+8).Layer.Source.Id==(x==2?438:439) &&
                turn.At(8*16+inner).Stair && !turn.At(8*16+8).Stair;
        }
        check(fits && ProjectionErrors(scene)==0,
            "both return masks keep their upper corners and expose the adjacent tread without a low-ground slot");

        VerifyLanding(land,run,check);
        check(run.Board<run.Shelf && run.Reach==9 && land.Approach(2,2)==null && land.Approach(6,2)==null &&
            land.Approach(2,4)==null && land.Approach(6,4)==null && new[]{2,6}.All(x=>
                Enumerable.Range(0,256).All(p=>{
                    var part=land.Layers(x,3)!.At(p);
                    var c=part.Mesh.Cell(p%16,p/16);
                    if(p/16<CliffBoundary.Lip && part.Layer.Tile.Barrier)
                        return c==part.Layer.Tile.Cell(p%16,p/16) &&
                            Math.Abs(scene.Terrain!.Support(x*16+p%16,49+p/16)-
                                run.Surface(x*16+p%16,48+p/16).Bottom)<.001f;
                    return c.A+part.Z==run.Shelf && c.B==c.A && c.C==c.A && c.D==c.A &&
                        part.Layer.MaterialKind(false)==Kind.Ground;
                })),
            "a proud timber head keeps the approach under both painted rims and flat turf on top");

        var shortFlight=new TerrainSpriteMap.Builder(width,height,TerrainLayout.Outdoor);
        for(int x=0;x<width;x++)
        for(int y=0;y<height;y++)
        {
            bool stair=x is >=3 and <=5 && y is >=4 and <=8;
            int id=stair?y switch {4=>new[]{736,769,737}[x-3],8=>new[]{752,768,753}[x-3],_=>338}:175;
            shortFlight.Add(x,y,new(stair && y is 4 or 8?Wood:Rock,"Back",id,TerrainRole.Ground),
                sample:(_,_)=>0xff224477);
            if(y==3 && x is 1 or 7)shortFlight.Add(x,y,new(Rock,"Front",414,TerrainRole.Crest));
            if(y>=3 && x is 2 or 6)shortFlight.Add(x,y,new(Rock,"Front",
                y==3?(x==2?438:439):(x==2?394:391),TerrainRole.Wall));
        }
        var smaller=new Scene(Slice(shortFlight.Finish(),0,0,width,height));
        CheckStairWall(smaller,40,54,SpriteTile.Rise,check);
        CheckStairWall(smaller,104,54,SpriteTile.Rise,check);
        Projection(smaller,check);

        shortFlight.Add(0,3,new(Rock,"Front",439,TerrainRole.Crest));
        shortFlight.Add(8,3,new(Rock,"Front",438,TerrainRole.Crest));
        var closed=shortFlight.Finish();
        check(closed.BackFloor(3,4)==null && closed.BackFloor(6,3)?.Source.Id==175,
            "a hidden return can reuse turf without continuing a stair onto the slope");
        var paired=new Scene(Slice(closed,0,0,width,height));
        CheckClosedLip(paired,2,46,54,SpriteTile.Rise,check);
        CheckClosedLip(paired,98,142,54,SpriteTile.Rise,check);
        CheckHiddenSlope(paired,64,2,46,54,SpriteTile.Rise,check,0xff224477);
        CheckHiddenSlope(paired,64,98,142,54,SpriteTile.Rise,check,0xff224477);
        Projection(paired,check);

        var shortcut=new TerrainSpriteMap.Builder(width,height,TerrainLayout.Outdoor);
        for(int x=0;x<width;x++)
        for(int r=0;r<5;r++)
        {
            if(x is 3 or 4)
                shortcut.Add(x,r+3,new(Rock,"Back",r==0?288+x-3:x==4?339:r==4?338:337,TerrainRole.Ground));
            else if(x is 2 or 5)
                shortcut.Add(x,r+3,new(Rock,"Buildings",(x==2?444:441)+25*r,TerrainRole.Wall));
            else if(r>0)
                shortcut.Add(x,r+3,new(Rock,"Buildings",467+25*(r-1),TerrainRole.Wall));
        }
        var restored=shortcut.Finish().Landscape!;
        check(restored.Flights is [{Width:32,Top:56,Bottom:128}] && restored.UnmetGrades==0,
            "paired stone cheeks recognize the narrow restored trail independently of the wide entrance");
    }

    static void IndependentLayers(Action<bool,string> check)
    {
        const uint ridge=0xff173f93,wall=0xff1d7731,tread=0xffbd6644;
        // Two repeated timber flights. Their right borders use the same
        // two rock layers over matching Back treads. No Town coordinates.
        const int width=18,height=14;
        var b=new TerrainSpriteMap.Builder(width,height,true);
        for(int x=0;x<width;x++)
        {
            int u=x%9;
            for(int y=0;y<height;y++)
            {
                if(u is 3 or 4 && y is 4 or 8)
                    b.Add(x,y,new(Wood,"Back",(y==4?736:752)+u-3,TerrainRole.Ground),1,sample:(_,_)=>tread);
                else if(u>=3 && u<=5 && y is >=5 and <=7)
                    b.Add(x,y,new(Rock,"Back",338,TerrainRole.Ground),sample:(_,_)=>tread);
                else b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground),sample:(_,_)=>0xff327041);
            }
            if(u is 3 or 4)continue;
            for(int r=0;r<4;r++)
            {
                if(u==5 && r==1)
                {
                    b.Add(x,6,new(Rock,"Buildings",492,TerrainRole.Wall),sample:(a,_)=>a<4?0u:wall);
                    b.Add(x,6,new(Rock,"Front",491,TerrainRole.Wall),sample:(a,_)=>a<7?0u:a==7?0x7f000000:ridge);
                }
                else b.Add(x,5+r,new(Rock,"Buildings",468+25*r,TerrainRole.Ground));
            }
        }
        var map=b.Finish();
        var land=map.Landscape!;
        var cut=land.Layers(5,6)!;
        var again=land.Layers(14,6)!;
        check(land.Flights.Length==2 && cut.Parts.Length==3 &&
            cut.At(0).Layer.Source.Layer=="Back" && cut.At(7).Layer.Source.Layer=="Buildings" &&
            cut.At(8).Layer.Source.Layer=="Front" && cut.At(0).Stair,
            "layered terrain resolves a three-deep stack by opacity and flight membership");
        var frame=Slice(map,0,0,width,height);
        var scene=new Scene(frame);
        var terrain=scene.Terrain!;
        var models=scene.World.Landscape.Value;
        check(cut.Parts.All(part=>models.Any(m=>m.Model==part.Mesh.Model) &&
            again.Parts.Any(s=>s.Layer.Source==part.Layer.Source && s.Mesh==part.Mesh)) &&
            cut.Parts.Select(s=>s.Mesh).Distinct().Count()==3,
            "each terrain surface reaches the GPU with a separate cached cut shared across placements");
        bool match=true,partition=true;
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            int x=5*16+u,y=6*16+v,i=y*scene.W+x;
            var owner=cut.At(v*16+u);
            uint expected=u<4?tread:u<8?wall:ridge;
            int hits=0;
            foreach(var part in cut.Parts)
            foreach(var panel in part.Mesh.Panels)
                if(panel.A.X<=u && panel.B.X>u && panel.A.Y-panel.A.Z<=v+.01f && panel.D.Y-panel.D.Z>v+.01f)
                {
                    hits++;
                    partition&=owner.Layer.Source==part.Layer.Source;
                }
            partition&=hits==1;
            match&=terrain.LayerAt(x,y,out var layer) && layer.Color(v*16+u)==expected &&
                terrain.IsRamp(i)==(u<4) && scene.Materials[i]==Scene.ReviewMaterial(u<4?Kind.Wood:Kind.Rock,expected) &&
                (u>=4 || Math.Abs(terrain.Height(i)-terrain.Height(y*scene.W+4*16))<.001f);
        }
        check(partition,"terrain cut triangles leave no gaps or double-covered samples on the source grid");
        check(match,"stair and wall fragments use their own heights, original frame and material");
        check(land.DescribePixel(81,103).Contains("Back #338") &&
            land.DescribePixel(85,103).Contains("Buildings #492") &&
            land.DescribePixel(90,103).Contains("Front #491"),
            "the terrain inspector follows the exposed surface within a tile");
        // Blank composite art makes any accidental sampling of the flattened
        // game image visible. Use an off-axis lens and the center of each cut.
        var ground=Survey.Prepare(scene);
        uint Sample(int x)
        {
            const int y=103,size=33;
            float z=terrain.Height(y*scene.W+x);
            var image=new uint[size*size];
            var lens=new OrbitLens(size,size,new(x+.5f,y+.5f+z,z),new Vector2(size*.5f),3);
            var survey=new Survey(scene.W,scene.H,new(3,scene.Frame.Reconstruction.Pitch),false,
                image,null,lens,ground,calibration:scene.Frame.Reconstruction,channel:DisplayMode.Original);
            survey.Draw(scene);
            return image[size*size/2];
        }
        var colors=new[]{Sample(81),Sample(85),Sample(90)};
        check(colors.SequenceEqual(new[]{tread,wall,ridge}),
            $"orbit samples each terrain layer's own paint ({string.Join(",",colors.Select(c=>c.ToString("X8")))})");
        var crop=Slice(map,4,4,3,6);
        var partial=new Scene(crop);
        check(Enumerable.Range(0,crop.Owner.Length).All(i=>Math.Abs(partial.Height[i]-
            scene.Height[(i/crop.Width+64)*frame.Width+i%crop.Width+64])<.001f),
            "reframing a layered staircase preserves the height of every exposed layer");
        Projection(scene,check);
    }

    static void RigidTerraces(Action<bool,string> check)
    {
        // A path goes around the end of the upper wall. One side of
        // the lower flight borders that path, the other the middle field.
        // Mirror the entire layout to exercise both orientations.
        foreach(bool mirror in new[]{false,true})
        {
            const int w=20,h=31;
            int X(int x)=>mirror?w-1-x:x;
            int rise=SpriteTile.Rise;
            var b=new TerrainSpriteMap.Builder(w,h,true);
            for(int x=0;x<w;x++)
            {
                for(int y=0;y<h;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                void Course(int y)
                {
                    for(int row=0;row<4;row++)
                        b.Add(X(x),y+row,new(Rock,"Buildings",467+25*row,TerrainRole.Ground));
                }
                if(x>=5)Course(3);
                if(x<4 || x>=8)Course(24);
            }
            for(int y=3;y<=27;y++)
            {
                b.Add(X(4),y,new(Rock,"Buildings",mirror?391:394,TerrainRole.Ground));
                if(y>=23)b.Add(X(7),y,new(Rock,"Buildings",mirror?394:391,TerrainRole.Ground));
            }
            for(int j=0;j<2;j++)
            {
                int x=Math.Min(X(5),X(6))+j;
                b.Add(x,23,new(Wood,"Back",736+j,TerrainRole.Ground),1);
                for(int k=24;k<=26;k++)b.Add(x,k,new(Rock,"Back",338,TerrainRole.Ground));
                b.Add(x,27,new(Wood,"Back",752+j,TerrainRole.Ground),1);
            }
            var map=b.Finish();
            var land=map.Landscape!;
            string side=mirror?"east":"west";
            check(land.Flights.Length==1 && land.RegionCount==3 && land.UnmetGrades==0 &&
                Enumerable.Range(0,4).All(r=>{
                    var a=land.At(X(3),24+r);
                    var b=land.At(X(8),24+r);
                    var c=land.At(X(8),3+r);
                    return a.Z==0 && b.Z==0 && c.Z==rise && a.Asset==b.Asset && b.Asset==c.Asset &&
                        a.Mount==b.Mount && c.Mount-a.Mount==rise;
                }),$"{side} return leaves three matching courses rigid on two levels");
            check(Enumerable.Range(23,5).All(y=>new[]{4,7}.All(x=>{
                var p=land.At(X(x),y);
                return land.StairSide(X(x),y) && p.Z==0 && p.Asset!=null;
            })),$"{side} return fixes the entire left and right stair borders to the same datum");
            var frame=Slice(map,0,0,w,h);
            var scene=new Scene(frame);
            var terrain=scene.Terrain!;
            float H(int x,int v)=>terrain.Height(v*frame.Width+16*X(x)+8);
            bool smooth=true;
            for(int v=3*16;v<23*16;v++)
            {
                float z=H(3,v);
                smooth&=z<=H(3,v-1) && H(3,v-1)-z<1 && H(0,v)==z;
                if(v>=7*16)smooth&=H(12,v)==rise;
            }
            check(smooth && H(3,2*16)==2*rise && H(3,22*16)==rise && H(3,12*16)>rise && H(3,12*16)<2*rise,
                $"{side} flexible soil changes height while the middle field stays flat");
            var edge=land.At(X(4),12).Asset!;
            check(terrain.Instances.Any(i=>i.Part==edge.Body) &&
                scene.World.Landscape.Value.Any(i=>i.Model==edge.Model),
                $"{side} fixed return is shared by the scene and GPU");
            Projection(scene,check);
        }
    }

    static void Returns(Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(8,9,true);
        for(int y=0;y<9;y++)
        for(int x=0;x<8;x++)
        {
            b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(y==3)b.Add(x,y,new(Rock,"Front",413,TerrainRole.Ground));
        }
        var map=b.Finish();
        var frame=Slice(map,0,0,8,9);
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        int edge=54*frame.Width+12;
        check(land.Height(edge-frame.Width)==0 && land.Height(edge)==SpriteTile.Rise &&
            ConnectedCourseChecks.CatalogSides(scene) &&
            Survey.Prepare(scene).Ground.Count(p=>p.RockSide && p.N==-Vector3.UnitY &&
                p.A.Y==54+SpriteTile.Rise && p.A.Z==0 && p.C.Z==SpriteTile.Rise)==frame.Width,
            "a sharp rear crest uses its exact vertical catalog return with the original opening");
        Projection(scene,check);
        var repeat=new TerrainSpriteMap.Builder(10,10,true);
        for(int x=0;x<10;x++)
        {
            for(int y=0;y<4;y++)repeat.Add(x,3+y,new(Rock,"Buildings",467+25*y,TerrainRole.Ground));
            repeat.Add(x,7,new(Rock,"Buildings",542,TerrainRole.Base));
        }
        check(repeat.Finish().Landscape!.At(0,0).Z==SpriteTile.Rise,
            "an extra toe cannot create a second level");
        var single=new TerrainSpriteMap.Builder(5,5,true);
        single.Add(2,2,new(Rock,"Front",542,TerrainRole.Base));
        var isolated=single.Finish().Landscape!;
        check(isolated.At(2,2).Asset?.Key.Id==542 && isolated.At(2,0).Z==0 && isolated.RegionCount==1,
            "an isolated base keeps its own mesh without lifting the whole field");
        var wet=Slice(map,0,0,2,2);
        var classes=new[]{new Sprite(Kind.Ground,0,0,32,32),new Sprite(Kind.Water,0,0,32,32)};
        wet=wet with {Sprites=classes,Tiles=Enumerable.Repeat(new TileInfo(Water:true),4).ToArray(),
            ShoreReference=Enumerable.Range(0,1024).Select(i=>i%32<12?WaterSurface.Bed.Land:WaterSurface.Bed.Lake).ToArray()};
        var dry=new Terrain(wet,wet.Tiles!);
        var rippled=new Terrain(wet with {Owner=Enumerable.Repeat(1,1024).ToArray()},wet.Tiles!);
        check(dry.WaterPixels.Count==640 && dry.WaterPixels.SequenceEqual(rippled.WaterPixels) &&
            Enumerable.Range(0,1024).All(i=>dry.Height(i)==rippled.Height(i)),
            "town keeps the same exposed bed under temporary waves in play and review");
        var pond=wet with {PlumbBanks=true,Owner=Enumerable.Repeat(1,1024).ToArray(),
            TerrainSprites=new TerrainSpriteMap.Builder(2,2,TerrainLayout.Outdoor).Finish()};
        var surface=new Terrain(pond,pond.Tiles!);
        check(surface.WaterPixels.Count==1024 && Enumerable.Range(0,1024).All(i=>surface.Height(i)==-8),
            "Farm layered terrain uses the captured pond mask even under animated foreground art");
    }

    static void ConnectedColumns(Action<bool,string> check)
    {
        // Move the same stack away from the map origin and give it neither
        // a site identity nor track data. The shared wall still wins over
        // inferred elevation while an explicit height retains precedence.
        const int x=5,y=4;
        var b=new TerrainSpriteMap.Builder(12,15,TerrainLayout.Outdoor);
        int[][] faces={new[]{294,319,319,344,319,344,369},
            new[]{295,320,518,447,518,518,543},new[]{450,448,500,448,518,575,544}};
        for(int row=0;row<15;row++)
        for(int col=0;col<12;col++)
        {
            b.Add(col,row,new(Rock,"Back",175,TerrainRole.Ground));
            if(col<x-1 || col>x+1 || row<y || row>=y+7)continue;
            int id=faces[col-x+1][row-y];
            b.Add(col,row,new(Rock,"Buildings",id,TerrainRole.Wall));
            if(col==x)b.Add(col,row,new(Rock,"AlwaysFront",id,TerrainRole.Wall));
        }
        var source=b.Finish();
        var land=source.Landscape!;
        var frame=Slice(source,x-1,y,3,7) with {FixedTerraces=true};
        Array.Fill(frame.Tiles!,new TileInfo(false,SiteSurface:true,NativeWalk:0));
        var result=new Terrain(frame,frame.Tiles!);
        var rocks=result.PublishedRocks().ToArray();
        check(rocks.Length==21 && rocks.All(r=>r.Draw!=null) && land.Spans(x,y+2),
            "a translated stack uses its real meshes despite the inferred site floor");
        var body=rocks.Single(r=>r.X==x && r.Y==y+2);
        check(body.Layer.Source.Layer=="AlwaysFront" && body.Draw is {} draw &&
            draw.Asset==SpriteTile.Get(new(Rock,518)) && draw.Part==draw.Asset.Body &&
            draw.Asset.Top-draw.Asset.Bottom==16f && draw.Part.Panels.Length==256,
            "the foremost duplicate owns the original relief and full wall rise");
        bool joined=true;
        for(int v=y*16;v<(y+7)*16;v++)
        for(int u=x*16;u<=(x+1)*16;u+=16)
        {
            var a=land.Socket(u-1,v);var c=land.Socket(u,v);
            joined&=a.B==c.A && a.C==c.D;
        }
        check(joined,"straight columns and turned shoulders meet on both sides of the wall");
        for(int j=y;j<=y+7;j++)
        for(int u=x*16;u<(x+1)*16;u++)
        {
            var a=land.Socket(u,j*16-1);var c=land.Socket(u,j*16);
            joined&=a.D==c.A && a.C==c.B;
        }
        check(joined,"ground meets both the crest and foot without adjusting the placed stone");
        var one=Slice(source,x,y+2,1,1) with {FixedTerraces=true};
        one.Tiles![0]=new(false,SurfaceZ:12,SiteSurface:true);
        var overridden=new Terrain(one,one.Tiles);
        check(overridden.PublishedRocks().Single() is {Draw:null,Exclusion:"explicit height"},
            "a named exclusion is distinguishable from a published rock");
    }

    static void LandingEdges(Action<bool,string> check)
    {
        // A solid fleck in the low rail sits over a rising walkway.
        // Both stair directions must retain that colour on the shared step.
        const int w=11,h=12;
        var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            bool walk=x is >=4 and <=6 && y is >=4 and <=8;
            int id=walk?y switch {4=>new[]{736,769,737}[x-4],8=>new[]{752,768,753}[x-4],_=>338}:175;
            b.Add(x,y,new(walk && y is 4 or 8?Wood:Rock,"Back",id,TerrainRole.Ground),sample:(_,_)=>0xff224477);
            if(y<3 || x is not (3 or 7))continue;
            bool left=x==3;
            int wall=y==3?(left?438:439):(left?394:391);
            uint Ink(int u,int v)=>(left?u:15-u)<15 || v is 3 or 4 or 15?0xff314159:0u;
            b.Add(x,y,new(Rock,"Buildings",wall,TerrainRole.Wall),sample:Ink);
            if(!left && y==4)b.Add(x,y,new(Rock,"Front",wall,TerrainRole.Wall),sample:Ink);
        }
        var map=b.Finish();
        var f=Slice(map,0,0,w,h);
        var t=new Terrain(f,f.Tiles!);
        var land=t.Landscape!;
        foreach(int sign in new[]{1,-1})
        {
            int x=sign==1?3:7,edge=sign==1?15:0;
            bool matches=true,ink=true;
            for(int row=4;row<=8;row++)
            {
                var port=new SpriteLandscape.Port(x,row,sign,0);
                matches&=port.Gap(land)<.001f;
                for(int k=0;k<16;k++)
                {
                    var (u,v)=port.Vertex(k);
                    int i=v*f.Width+u;
                    var a=t.GroundEdge(i-1,u,v,.5f);
                    var c=t.GroundEdge(i,u,v,-.5f);
                    matches&=a==c;
                    ink&=t.LayerAt(x*16+edge,v,out var paint) &&
                        paint.Color(16*k+edge)==(k is 3 or 4 or 15?0xff314159:0xff224477);
                }
            }
            check(matches && ink,$"stair side {sign} keeps its painted fringe and joins the raised tread in assembly and publication");
        }
        CheckSockets(land,"painted stair",check);

        // Mirror the native bank corner and translate its contact. A
        // smooth distance field alone would undercut the level foot.
        int[] wallRows={468,493,518,543};
        foreach(int sign in new[]{1,-1})
        {
            var builder=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
            int col=sign==1?3:6,toe=sign==1?6:7,wet=col+sign;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                builder.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                if(y>=toe-4 && y<toe)
                    builder.Add(x,y,new(Rock,"Buildings",wallRows[y-toe+4],TerrainRole.Wall));
            }
            var frame=Slice(builder.Finish(),0,0,w,h);
            frame=frame with {Profiles=new SpriteProfiles(frame.Width,frame.Height),
                Sprites=new[]{frame.Sprites[0],new Sprite(Kind.Water,wet*16,(toe-1)*16,16,48)}};
            for(int y=toe-1;y<=toe+1;y++)
            {
                frame.Tiles![y*w+wet]=new(true,NorthBank:y!=toe-1?0:sign==1?183:185);
                for(int v=0;v<16;v++)Array.Fill(frame.Owner,1,(y*16+v)*frame.Width+wet*16,16);
            }
            var terrain=new Terrain(frame,frame.Tiles!);
            int top=toe*16,edge=col*16+(sign==1?16:0);
            bool seated=true,joined=true;
            for(int x=col*16;x<(col+1)*16;x++)
            {
                int i=top*frame.Width+x;
                foreach(float side in new[]{-.5f,.5f})
                    seated&=terrain.GroundEdge(i-frame.Width,x,top-1,side).Bottom.Z==0 &&
                        terrain.GroundEdge(i,x,top,side).Top.Z==0;
                for(int v=0;v<8;v++)
                {
                    int j=i+v*frame.Width;
                    var c=terrain.GroundEdge(j,x,top+v,.5f);
                    joined&=!terrain.OpenWater(j) && c.Bottom.Y>=c.Top.Y-.001f &&
                        c.Bottom==terrain.GroundEdge(j+frame.Width,x,top+v+1,.5f).Top;
                }
            }
            for(int v=0;v<8;v++)
            {
                int j=(top+v)*frame.Width+edge;
                var a=terrain.GroundEdge(j-1,edge,top+v,.5f);
                joined&=a==terrain.GroundEdge(j,edge,top+v,-.5f) && a.Top.Z==-v && a.Bottom.Z==-v-1;
            }
            check(seated && joined && terrain.Height((top+8)*frame.Width+wet*16+8)==Terrain.DefaultWater,
                $"native shore {sign} carries the dry toe through the full bank without folds or moving the lake");
        }
    }

    static void PublishedFields(Action<bool,string> check)
    {
        // The return is shared by a double course and a single-course
        // side. Test both landings after the mixed terrain pass runs.
        const int w=9,h=16;
        var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
        int[] front={468,493,518,493,518,493,518,543};
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(x<4 && y>=2 && y<10)b.Add(x,y,new(Rock,"Buildings",front[y-2],TerrainRole.Wall));
            if(x==4 && y>=9)b.Add(x,y,new(Rock,"Buildings",391,TerrainRole.Wall));
        }
        var map=b.Finish();
        var land=map.Landscape!;
        var site=new TileInfo(false,SiteSurface:true);
        var data=Enumerable.Repeat(site,w*h).ToArray();
        for(int y=10;y<h;y++)
        {
            data[y*w+3]=site with {NativeWalk=60};
            data[y*w+5]=site with {SurfaceZ=0,EstimatedHeight=true};
        }
        Terrain Window(int x,int y,int dx,int dy)
        {
            var f=Slice(map,x,y,dx,dy) with {Tiles=TerrainPlan.Crop(data,w,x,y,dx,dy),FixedTerraces=true};
            return new Terrain(f,f.Tiles!);
        }
        var whole=Window(0,0,w,h);
        int top=land.At(5,11).Z,bottom=land.At(3,11).Z;
        check(top-bottom==2*SpriteTile.Rise && whole.Instanced(64,176) &&
            whole.Support(80,180)==top && whole.Support(63,180)==bottom &&
            whole.Height(179*w*16+80)==top && whole.SourceAt(179*w*16+80)==SurfaceInput.Sprite,
            "published return, floor and actor support keep both solved fields over inferred levels");
        var cropped=Window(5,11,4,1);
        check(Enumerable.Range(0,64).All(x=>cropped.Height(x+8*64)==top &&
            cropped.Support(x,9)==top && cropped.Support(x,9)==whole.Support(x+80,185)),
            "the entire landing keeps its owner with the rock outside the capture");
        data[11*w+5]=site with {SurfaceZ=12};
        check(Window(5,11,1,1).Support(8,9)==12,
            "a supplied height still overrides a connected ground field");

        var wet=Slice(map,4,11,1,1) with
        {
            Tiles=new[]{site with {Water=true}},
            ShoreReference=Enumerable.Range(0,256).Select(i=>i%16<8?
                WaterSurface.Bed.Lake:WaterSurface.Bed.Land).ToArray()
        };
        var shore=new Terrain(wet,wet.Tiles!);
        check(shore.WaterPixels.Count==128 && shore.OpenWater(128) && !shore.Instanced(0,8) &&
            shore.Instanced(15,8) && shore.Height(143)==land.Socket(79,184).Center,
            "one wet tile retains water and exposes the original dry rock panels");

        // A short isolated crest spills a slope into the field behind it.
        // Pin one floor tile on that slope at the low field datum.
        var island=new TerrainSpriteMap.Builder(12,20,TerrainLayout.Outdoor);
        int[] row={468,493,518,543};
        for(int y=0;y<20;y++)
        for(int x=0;x<12;x++)
        {
            island.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(y>=15 && y<19 || y>=8 && y<12 && x>=3 && x<8)
                island.Add(x,y,new(Rock,"Buildings",row[y>=15?y-15:y-8],TerrainRole.Wall));
        }
        var shelf=island.Finish();
        var before=shelf.Landscape!;
        int bed=before.At(5,4).Z;
        var tiles=Enumerable.Repeat(site,240).ToArray();
        tiles[4*12+5]=site with {SurfaceZ=bed};
        var f=Slice(shelf,0,0,12,20) with {Tiles=tiles};
        var full=new Terrain(f,tiles);
        var crop=Slice(shelf,6,4,1,1) with {Tiles=TerrainPlan.Crop(tiles,12,6,4,1,1)};
        var near=new Terrain(crop,crop.Tiles!);
        check(before.Socket(96,79).A>bed && full.Landscape!.Socket(96,79).A==bed &&
            full.Height(79*192+96)==near.Height(240) && near.Landscape!.Socket(96,79).A==bed,
            "fixed ground anchors adjoining grade corners even when cropped out");
        check(ReferenceEquals(before,shelf.Landscape) && before.Socket(96,79).A>bed &&
            full.Landscape!.At(5,8)==before.At(5,8),
            "adding a grade constraint changes neither cached geometry nor the rigid placement");
    }

    static void StackedSockets(Action<bool,string> check)
    {
        SpriteTile Tile(int id)=>SpriteTile.Get(new(Rock,id));
        check(Tile(440).Model==Tile(440).Body.Model && Tile(465).Model!=Tile(440).Model,
            "the crest and shoulder have distinct reusable meshes");
        foreach(int side in new[]{-1,1})
        {
            var upper=Tile(side<0?444:441);
            var lower=Tile(side<0?469:466);
            var rail=Tile(side<0?419:416);
            check(Enumerable.Range(0,16).All(u=>rail.Cell(u,15).D==upper.Cell(u,0).A &&
                rail.Cell(u,15).C==upper.Cell(u,0).B),
                $"rail {rail.Key.Id} and cap {upper.Key.Id} share every source vertex at the turn");
            check(upper.Cell(side<0?11:4,5).Center>SpriteTile.Rise*.94f &&
                (side<0?upper.Cell(15,5).B:upper.Cell(0,5).A)==0,
                $"cap {upper.Key.Id} carries the painted upper corner down to the outside edge");
            check(Enumerable.Range(0,16).All(u=>upper.Cell(u,15).D==lower.Cell(u,0).A &&
                upper.Cell(u,15).C==lower.Cell(u,0).B),
                $"the open cap {upper.Key.Id} follows the cut of the full stone below");
        }
        var grid=new TerrainSpriteMap.Builder(8,10,true,true);
        for(int y=0;y<10;y++)
        for(int x=0;x<8;x++)
        {
            grid.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            if(y<5)grid.Add(x,y,new(Rock,"Buildings",new[]{468,492,492,517,543}[y],TerrainRole.Wall));
        }
        var land=grid.Finish().Landscape!;
        check(land.At(3,1).Asset==land.At(3,2).Asset &&
            land.At(3,1).Cell(8,15)==land.At(3,2).Cell(8,15) &&
            Enumerable.Range(1,4).All(y=>land.Socket(56,y*16-1).D==land.Socket(56,y*16).A),
            "a repeated middle row uses the same rigid mesh twice with connected vertical sockets");
    }

    static void TrailBend(Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(4,10,true,true);
        // The marked Forest bend and the Town turn share a rock but
        // have different art directly above and below it.
        int[][] columns={new[]{440,324,514,539},new[]{299,324,349,922}};
        for(int x=0;x<4;x++)
        {
            for(int y=0;y<10;y++)b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
            for(int y=0;y<4;y++)b.Add(x,2+y,new(Rock,"Buildings",columns[x%2][y],TerrainRole.Wall));
        }
        var map=b.Finish();
        var frame=Slice(map,0,0,4,10);
        var scene=new Scene(frame);
        var asset=SpriteTile.Get(new(Rock,324));
        var pieces=scene.World.Landscape.Value.Where(m=>ReferenceEquals(m.Model,asset.Model)).ToArray();
        check(pieces.Length==4 && pieces.Select(p=>p.Offset.X).Distinct().Count()==4 &&
            pieces.All(p=>p.Offset.Y==48+p.Offset.Z) && asset.Panels.Length>2,
            "Forest and Town turns instance one sculpted 324 mesh with translation alone");
        bool same=true,core=true;
        foreach(var p in pieces)
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
        {
            int x=(int)p.Offset.X+u,y=48+v;
            var placed=map.Landscape!.At(x/16,3);
            var sample=scene.Terrain!.Height(y*frame.Width+x);
            same&=sample==p.Offset.Z+placed.Cell(u,v).Center;
            core&=sample==p.Offset.Z+asset.Cell(u,v).Center;
        }
        check(same && core,"rock 324 keeps the same complete mesh including both ends under either cap");
        Projection(scene,check);

        bool shelf=true;
        for(int j=0;j<4;j++)
        {
            var left=SpriteTile.Get(new(Rock,294+25*j));
            var right=SpriteTile.Get(new(Rock,291+25*j));
            var east=SpriteTile.Get(new(Rock,469+25*j));
            var west=SpriteTile.Get(new(Rock,(j==0?445:466+25*j)));
            for(int v=0;v<16;v++)
            {
                for(int u=0;u<15;u++)
                    shelf&=left.Cell(u,v).Center==SpriteTile.Rise && right.Cell(u+1,v).Center==SpriteTile.Rise;
                if(j>=2)shelf&=left.Cell(15,v).Center<SpriteTile.Rise && right.Cell(0,v).Center<SpriteTile.Rise;
                shelf&=left.Cell(15,v).B==east.Cell(0,v).A && left.Cell(15,v).C==east.Cell(0,v).D &&
                    right.Cell(0,v).A==west.Cell(15,v).B && right.Cell(0,v).D==west.Cell(15,v).C;
            }
        }
        check(shelf,"both turf returns keep fifteen flat texels and meet the exposed rock exactly");

        // The toe at the end of a return can touch the next cap
        // directly. This must not add a storey to the grass beside it.
        var turns=new TerrainSpriteMap.Builder(6,13,true);
        for(int x=0;x<6;x++)
        for(int j=0;j<4;j++)
        {
            if(x<=2)turns.Add(x,2+j,new(Rock,"Buildings",x==2?291+25*j:467+25*j,TerrainRole.Wall));
            if(x>=2)turns.Add(x,7+j,new(Rock,"Buildings",467+25*j,TerrainRole.Wall));
        }
        turns.Add(2,6,new(Rock,"Buildings",441,TerrainRole.Crest));
        var join=turns.Finish().Landscape!;
        check(Enumerable.Range(2,4).All(y=>join.At(2,y).Z+SpriteTile.Rise==join.At(3,y).Z),
            "a second cap under a return cannot raise a strip of turf above its neighboring field");

        var river=new TerrainSpriteMap.Builder(4,12,TerrainLayout.Outdoor);
        for(int x=0;x<4;x++)river.Add(x,10,new(Rock,"Back",1246,TerrainRole.Ground));
        for(int x=0;x<4;x++)
        for(int j=0;j<4;j++)river.Add(x,6+j,new(Rock,"Buildings",467+25*j,TerrainRole.Wall));
        var wet=Slice(river.Finish(),0,10,4,2);
        wet=wet with {Sprites=new[]{new Sprite(Kind.Water,0,0,64,32)},
            Tiles=Enumerable.Repeat(new TileInfo(Water:true),8).ToArray(),
            ShoreReference=Enumerable.Repeat(WaterSurface.Bed.Lake,2048).ToArray()};
        var water=new Terrain(wet,wet.Tiles!);
        check(water.WaterPixels.Count==2048 && water.WaterPixels.All(i=>
            water.Height(i)==Terrain.DefaultWater-SpriteTile.Rise && water.WaterLevel(i%64,i/64)==water.Height(i)),
            "the lower Forest basin keeps the entire water plane at its local depth");

        var upland=new TerrainSpriteMap.Builder(6,14,TerrainLayout.Outdoor);
        for(int x=0;x<6;x++)
        {
            for(int y=0;y<14;y++)upland.Add(x,y,new(Rock,"Back",y is 2 or 3?1246:175,TerrainRole.Ground));
            for(int j=0;j<4;j++)upland.Add(x,4+j,new(Rock,"Buildings",467+25*j,TerrainRole.Wall));
        }
        var plain=upland.Finish();
        var crop=Slice(plain,1,2,4,2) with {Sprites=wet.Sprites,Tiles=wet.Tiles,ShoreReference=wet.ShoreReference};
        var raised=new Terrain(crop,crop.Tiles!);
        int pool=Terrain.DefaultWater+SpriteTile.Rise;
        check(raised.WaterPixels.Count==2048 && raised.WaterPixels.All(i=>
            raised.Height(i)==pool && raised.WaterLevel(i%64,i/64)==pool &&
            raised.ShoreDatum(new(i%64+.5f,i/64+.5f+pool,pool))==SpriteTile.Rise),
            "a clipped upland pond, its bank normals and reflected bed share the surrounding field elevation");
        var fixedPool=crop with {Tiles=Enumerable.Repeat(new TileInfo(true,WaterZ:-3),8).ToArray()};
        var fixedBed=new Terrain(fixedPool,fixedPool.Tiles!);
        check(fixedBed.WaterPixels.Count==2048 && fixedBed.WaterPixels.All(i=>
            fixedBed.WaterLevel(i%64,i/64)==-3 && fixedBed.Height(i)==-3),
            "an explicit water height is absolute on a raised field");

    }

    static void RockJoins(Action<bool,string> check)
    {
        // The exact neighbouring frames of the two native occurrences.
        TerrainSpriteMap Build(bool forest,Func<int,int,uint>? foliage=null,bool animated=false,string layer="Front")
        {
            var b=new TerrainSpriteMap.Builder(3,9,true);
            int[][] layout=forest?
                new[]{new[]{445,491,516,541},new[]{440,324,514,539},new[]{0,464,489,514,541}}:
                new[]{new[]{493,518,543},new[]{299,324,349,922},new[]{0,446,492,517,541}};
            for(int x=0;x<3;x++)
            for(int y=0;y<9;y++)
            {
                b.Add(x,y,new(Rock,"Back",175,TerrainRole.Ground));
                if(y>=2 && y-2<layout[x].Length && layout[x][y-2]!=0)
                    b.Add(x,y,new(Rock,"Buildings",layout[x][y-2],TerrainRole.Wall));
                if(x==0 && y==3 && foliage!=null)
                    b.Add(x,y,new("town",layer,880,TerrainRole.Ground),sheet:1,animated:animated,sample:foliage);
            }
            return b.Finish();
        }
        var town=Build(false);
        var forest=Build(true);
        var t=town.Landscape!.At(1,3);
        var f=forest.Landscape!.At(1,3);
        check(t.Asset==f.Asset && t.Asset!.Key==new SpriteKey(Rock,324) && t.Mount==f.Mount,
            "the diagonal uses the same reusable stone and height across both layouts");
        foreach(var map in new[]{town,forest,Build(false,(_,_)=>0xffffffff),
            Build(false,(x,y)=>x==15 && y==7?0u:0xffffffff),Build(false,(_,_)=>0xfeffffff),
            Build(false,(_,_)=>0xffffffff,true),Build(false,(_,_)=>0xffffffff,layer:"Buildings2")})
        {
            var scene=new Scene(Slice(map,0,0,3,9));
            var center=map.Landscape!.At(1,3);
            check(center.Asset==t.Asset && scene.Terrain!.Instances.Any(p=>p.Part==t.Asset!.Body) &&
                scene.World.Landscape.Value.Any(p=>p.Model==t.Asset!.Model),
                "foreground coverage never substitutes a different end on the diagonal");
            Projection(scene,check);
        }
        var bad=new TerrainSpriteMap.Builder(2,3,true);
        bad.Add(0,1,new(Rock,"Buildings",324,TerrainRole.Wall));
        bad.Add(1,1,new(Rock,"Buildings",542,TerrainRole.Base));
        var broken=bad.Finish().Landscape!;
        check(broken.Conflicts.ToArray().Any(c=>c.X==0 && c.Y==1 && !c.South && c.Gap>16) &&
            broken.At(0,1).Asset==t.Asset,"a mismatched rock and foot are flagged with both meshes intact");
        bad.Add(1,1,new("town","AlwaysFront",1,TerrainRole.Ground),1,sample:(x,y)=>y==14?0u:0xffffffff);
        var exposed=bad.Finish().Landscape!;
        var one=exposed.Conflicts.ToArray().Single(c=>c.X==0 && c.Y==1 && !c.South);
        var p=exposed.At(0,1);
        var q=exposed.At(1,1);
        check(one.Covered==0xbfff && one.Gap==Math.Max(Math.Abs(p.Cell(15,14).B+p.Z-q.Cell(0,14).A-q.Z),
            Math.Abs(p.Cell(15,14).C+p.Z-q.Cell(0,14).D-q.Z)),
            "both ends of the only exposed pixel determine the reported gap");
        bad.Add(0,1,new("town","Front",2,TerrainRole.Ground),1,sample:(_,y)=>y==14?0xffffffff:0u);
        check(bad.Finish().Landscape!.Conflicts.Length==0,"two static foreground layers can cover complementary parts of a joint");
        var shoulder=new TerrainSpriteMap.Builder(2,1,true);
        shoulder.Add(0,0,new(Rock,"Buildings",371,TerrainRole.Base));
        shoulder.Add(1,0,new(Rock,"Buildings",349,TerrainRole.Wall));
        var bare=shoulder.Finish().Landscape!;
        shoulder.Add(0,0,new("town","Front",10,TerrainRole.Ground),1,sample:(_,y)=>y<8?0xffffffff:0u);
        var partlyHidden=shoulder.Finish().Landscape!;
        check(bare.Conflicts.Length==1 && bare.Conflicts[0].Gap==16 &&
            partlyHidden.At(0,0).Asset==bare.At(0,0).Asset &&
            partlyHidden.Conflicts.ToArray().All(c=>c.Covered==255),
            "foreground coverage only affects which gaps are exposed");
        var stack=new TerrainSpriteMap.Builder(1,2,true);
        stack.Add(0,0,new(Rock,"Front",542,TerrainRole.Wall),sample:(_,_)=>0xffffffff);
        stack.Add(0,1,new(Rock,"Buildings",324,TerrainRole.Wall));
        check(stack.Finish().Landscape!.Conflicts.ToArray().Any(c=>c.South),"a structural Front tile cannot hide its own mismatched foot");
        stack.Add(0,1,new("town","Front",1,TerrainRole.Ground),1,sample:(_,y)=>y==0?0xffffffff:0u);
        check(stack.Finish().Landscape!.HiddenSteps==1,"a fully painted north edge exempts only its horizontal border");
    }

    static void WholeLibrary(Action<bool,string> check)
    {
        var paints=new[]{"spring","summer","fall","winter"};
        check(paints.Select(s=>SpriteTile.Get(new(ShoreCatalog.Family("Maps/"+s+"_outdoorsTileSheet"),467)).Model)
            .Distinct().Count()==1,"Town all seasonal sheet names resolve to one structural mesh");
        int assets=0;
        bool indexed=true,monotone=true;
        foreach(var (family,limit) in new[]{(Rock,1636),(Wood,791)})
        for(int id=0;id<limit;id++)
        {
            var model=SpriteTile.Get(new(family,id));
            if(!model.Barrier)continue;
            assets++;
            var coverage=new int[256];
            {
                var part=model.Body;
                var mesh=part.Model;
                int index=0;
                foreach(var p in part.Panels)
                {
                    foreach(var v in new[]{p.A,p.B,p.C,p.A,p.C,p.D})
                        indexed&=v==mesh.Vertices[mesh.Indices[index++]];
                    for(int y=(int)MathF.Round(p.A.Y-p.A.Z);y<(int)MathF.Round(p.C.Y-p.C.Z);y++)
                    for(int x=(int)p.A.X;x<(int)p.C.X;x++)
                        coverage[y*16+x]++;
                    bool Advancing(Vector3 a,Vector3 b)
                    {
                        float rows=(b.Y-b.Z)-(a.Y-a.Z);
                        if(rows<=0)return false;
                        if(p.RockSide)return p.B.X>p.A.X && p.C.X>p.D.X && p.Normal.Y+p.Normal.Z>0;
                        if(!model.Sculpted)return b.Y>=a.Y-.0001f;
                        // No reversal in height and no back-facing stone,
                        // even on the underside of a projecting boulder.
                        float drop=a.Z-b.Z;
                        return drop>=0 && drop<2*rows && p.Normal.Y>=0;
                    }
                    monotone&=Advancing(p.A,p.D) && Advancing(p.B,p.C);
                }
                indexed&=index==mesh.Indices.Length;
            }
            indexed&=coverage.All(n=>n==1);
        }
        check(assets>80 && indexed,"every Town rock panel projects onto its complete sprite exactly once and matches the GPU indices");
        check(monotone,"shelves advance in plan and convex rock faces descend without folding across the camera");
        check(new[]{342,367,392,417,442,368,393,418,443}.All(id=>{
            var tile=SpriteTile.Get(new(Rock,id));
            return tile.Sculpted && tile.Body!.Panels.ToArray().Select(p=>p.Normal).Distinct().Count()>5;
        }),"diagonal courses use sculpted sprite surfaces, including the returns");
        check(new[]{391,394,416,419}.All(id=>{
            var tile=SpriteTile.Get(new(Rock,id));
            int cut=id is 394 or 419?15:1;
            return tile.Panels.ToArray().All(p=>!p.RockSide) && Enumerable.Range(0,16).All(v=>{
                var l=tile.Cell(cut-1,v);
                var r=tile.Cell(cut,v);
                return l.A==l.B && r.A==r.B && Math.Abs(l.B-r.A)==SpriteTile.Rise;
            });
        }),"narrow returns split at the source column without a face joining floor and shelf");
        check(TerrainCatalog.Registered().All(key=>TerrainCatalog.Body(key).Panels.ToArray().All(p=>
            Math.Abs(p.B.Z-p.A.Z)<=8 && Math.Abs(p.C.Z-p.D.Z)<=8)),
            "no baked texel stretches across more than half a tile of side relief");
        var end=SpriteTile.Get(new(Rock,494));
        var lower=SpriteTile.Get(new(Rock,519));
        check(end.Cell(5,6).A-end.Cell(0,6).A>2.5f && lower.Cell(9,6).A-lower.Cell(0,6).A>3 &&
            end.Cell(5,4).Normal.Z>.25f && end.Cell(5,8).Normal.Z<-.2f &&
            end==SpriteTile.Get(new(ShoreCatalog.Family("Maps/winter_outdoorsTileSheet"),494)),
            "Farm rock 494 and its foot project from the fixed sockets with a rounded crown and underside in every season");
        bool mirrored=true;
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
            foreach(int id in new[]{494,519})
            {
                var a=SpriteTile.Get(new(Rock,id)).Cell(x,y);
                var b=SpriteTile.Get(new(Rock,id-3)).Cell(15-x,y);
                mirrored&=a.A==b.B && a.B==b.A && a.C==b.D && a.D==b.C;
            }
        check(mirrored,"the two ends of a rock wall have mirrored geometry, including the stair cut");
        bool joined=true;
        foreach(var stack in new[]{new[]{467,492,517,542},new[]{342,367,392,417,442},
            new[]{368,393,418,443},new[]{440,465,490,515,540},new[]{464,489,514,539},
            new[]{440,324,514,539},new[]{299,324,349,922}})
        for(int x=0;x<16;x++)
        {
            float last=SpriteTile.Rise;
            foreach(int id in stack)
            for(int y=0;y<16;y++)
            {
                var cell=SpriteTile.Get(new(Rock,id)).Cell(x,y);
                joined&=MathF.Abs(cell.Top-last)<.0001f;
                last=cell.Bottom;
            }
            joined&=last==0;
        }
        check(joined,"straight and diagonal Town rocks share sockets from level crest to level base");
    }

    static int ProjectionErrors(Scene scene)
    {
        int w=scene.Frame.Width,h=scene.Frame.Height;
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(w/2,h/2,0));
        var survey=new Survey(w,h,new(0,scene.Frame.Reconstruction.Pitch),false,new uint[w*h],null,lens,Survey.Prepare(scene),calibration:scene.Frame.Reconstruction);
        survey.Draw(scene);
        int misses=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
            if(survey.SurfaceAt(x,y) is not { } hit || Vector3.Distance(hit,scene.Pick(x,y).Point)>.002f)misses++;
        return misses;
    }

    static void Projection(Scene scene,Action<bool,string> check)
    {
        int misses=ProjectionErrors(scene);
        check(misses==0,$"sprite art projection agrees with picks ({misses} mismatches in {scene.W*scene.H})");
    }

    // Developer-only replay. Input is a local xTile dump with layer, tile
    // column, row, sheet, frame, sheet width and animation flag per line.
    static void CheckStairVisits(TerrainSpriteMap map,string name,Action<bool,string> check)
    {
        var land=map.Landscape!;
        var sites=StairVisit.Stops.Where(s=>s.Map==name).ToArray();
        var flights=land.Flights.ToArray();
        check(sites.Length==flights.Length && flights.All(f=>sites.Count(s=>s.Flight(land)==f)==1),
            $"{name} each stair review stop resolves to a different complete flight");
        foreach(var site in sites)
        {
            var run=site.Flight(land)!.Value;
            int mid=run.X+run.Width/2;
            // Leave room for the lower landing to project behind the
            // step in reverse views, including flights below sea level.
            int left=Math.Clamp(mid/16-8,0,land.Width-16),north=Math.Clamp(run.Top/16-8,0,land.Height-23);
            var scene=new Scene(Slice(map,left,north,16,23));
            var t=scene.Terrain!;
            int head=run.Top-north*16;
            bool joined=true;
            for(int x=run.X-left*16;x<run.X+run.Width-left*16;x++)
            {
                int i=head*scene.W+x;
                joined&=Math.Abs(t.Edges(i).Top-run.Board)<.001f &&
                    Math.Abs(t.Corners(i-scene.W).Bottom-run.Board)<.001f &&
                    t.Edges(i+(run.Bottom-run.Top-1)*scene.W).Bottom==run.Low &&
                    t.Height(i+(run.Bottom-run.Top)*scene.W)==run.Low;
            }
            check(joined,$"{site.Name} whole top and foot meet their landings");
            var mesh=Survey.Prepare(scene);
            check(ConnectedCourseChecks.CatalogSides(scene),
                $"{site.Name} adds no projected shoulder geometry");
            var lens=new OrbitLens(112,80,new(mid-left*16,head+run.Board,run.Board),new(56,40),1.65f);
            int gaps=0;
            foreach(int yaw in new[]{35,75,135,205,275,325})
            {
                var orbit=new Survey(scene.W,scene.H,new(yaw,43),false,new uint[112*80],null,lens,mesh,
                    calibration:scene.Frame.Reconstruction,channel:DisplayMode.Lit);
                orbit.Draw(scene);
                for(int y=0;y<80;y++)
                for(int x=0;x<112;x++)if(orbit.SurfaceAt(x,y)==null)gaps++;
            }
            check(gaps==0,$"{site.Name} lit stair landing has {gaps} gaps in six directions");
        }
    }

    // A native survey contains only the layer, map position, sheet name,
    // frame ID, sheet width and animation flag for each occupied cell.
    // Reassemble every layout that uses the outdoor rock library.
    internal static void SurveyStairs(string path,Action<bool,string> check)
    {
        int maps=0,flights=0,joins=0;
        foreach(var file in Directory.EnumerateFiles(path,"*.txt").OrderBy(p=>p,StringComparer.Ordinal))
        {
            var info=Path.GetFileNameWithoutExtension(file).Split('@');
            string name=info[0];
            int width=int.Parse(info[1]),height=int.Parse(info[2]);
            var layout=name.Split('-')[0] switch {
                "Town"=>TerrainLayout.Town,"Forest" when width==120=>TerrainLayout.Forest,
                _=>TerrainLayout.Outdoor};
            var b=new TerrainSpriteMap.Builder(width,height,layout);
            var walls=new Dictionary<(int,int),SpriteKey>();
            var sheets=new Dictionary<string,int>();
            foreach(string line in File.ReadLines(file))
            {
                var f=line.Split(' ');
                int x=int.Parse(f[1]),y=int.Parse(f[2]),id=int.Parse(f[4]);
                string family=ShoreCatalog.Family(f[3]);
                sheets.TryAdd(f[3],sheets.Count);
                b.Add(x,y,new(family,f[0],id,TerrainSprite.Classify(name,family,int.Parse(f[5]),f[0],x,y,id)),
                    sheets[f[3]],animated:f[6]=="1");
                if(f[0]=="Buildings" && family is Rock or Wood)walls[(x,y)]=new(family,id);
            }
            if(!TerrainSpriteMap.HasCourses(width,height,(x,y)=>walls.TryGetValue((x,y),out var s)?s:null))continue;
            var land=b.Finish().Landscape!;
            maps++;
            foreach(var flight in land.Flights)
            {
                flights++;
                foreach(int x in new[]{flight.X/16-1,(flight.X+flight.Width)/16})
                {
                    if((uint)x>=width)continue;
                    for(int y=Math.Max(1,flight.Top/16-2);y<=Math.Min(height-1,flight.Bottom/16+2);y++)
                    {
                        var a=land.At(x,y-1);var btm=land.At(x,y);
                        if(a.Asset is not {Front:true,EndsCourse:false} || btm.Asset?.Front!=true)continue;
                        float gap=SpriteLandscape.VerticalGap(a,btm);
                        check(gap<.001f,$"{name} stair at {flight.X/16},{flight.Top/16} rocks {a.Asset.Key.Id}/{btm.Asset.Key.Id} join at {x},{y} (gap {gap})");
                        joins++;
                    }
                }
            }
        }
        check(joins>0,$"{maps} maps {flights} flights {joins} vertical joins");
    }

    static void CheckSockets(SpriteLandscape land,string name,Action<bool,string> check)
    {
        int sprites=0;
        bool rigid=true;
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            var a=land.At(x,y);
            if(a.Asset==null)continue;
            sprites++;
            var split=land.Layers(x,y);
            for(int j=0;j<256;j++)
            {
                int u=j%16,v=j/16;
                var part=split?.At(j);
                if(part is { } p && p.Layer.Tile.Barrier)
                    rigid&=p.Mesh.Cell(u,v)==p.Layer.Tile.Cell(u,v);
                else if(split==null)rigid&=a.Cell(u,v)==a.Asset.Cell(u,v);
            }
        }
        check(rigid && sprites>0,$"{name} keeps {sprites} rigid sprites, {land.Conflicts.Length} exposed contacts for asset review");
    }

    internal static void SurveyMap(string path,Action<bool,string> check,string site)
    {
        string name=char.ToUpperInvariant(site[0])+site[1..];
        bool forest=name=="Forest";
        var layout=name switch {"Forest"=>TerrainLayout.Forest,"Town"=>TerrainLayout.Town,_=>TerrainLayout.Outdoor};
        var (width,height)=name switch {
            "Mountain"=>(135,41),"Farm"=>(80,65),"Backwoods"=>(50,40),
            "Forest"=>(120,120),_=>(130,110)};
        var b=new TerrainSpriteMap.Builder(width,height,layout);
        int count=0;
        var sheets=new Dictionary<string,int>();
        var masks=new Dictionary<(string,int),byte[]>();
        string file=Path.Combine(path,"masks.tsv");
        if(File.Exists(file))
            foreach(var row in File.ReadLines(file))
            {
                var columns=row.Split(' ');
                masks[(columns[0],int.Parse(columns[1]))]=Convert.FromHexString(columns[2]);
            }
        foreach(string line in File.ReadLines(Path.Combine(path,"tiles.txt")))
        {
            var f=line.Split(' ');
            if(f[0]=="Paths")continue;
            int x=int.Parse(f[1]),y=int.Parse(f[2]),id=int.Parse(f[4]);
            string family=ShoreCatalog.Family(f[3]);
            sheets.TryAdd(f[3],sheets.Count);
            masks.TryGetValue((f[3],id),out var mask);
            b.Add(x,y,new(family,f[0],id,TerrainSprite.Classify(name,family,int.Parse(f[5]),f[0],x,y,id)),
                sheets[f[3]],animated:f[6]=="1",sample:mask==null?null:(u,v)=>(uint)mask[v*16+u]<<24);
            count++;
        }
        var map=b.Finish();
        var land=map.Landscape!;
        if(name!="Mountain")CheckStairVisits(map,name,check);
        var report=land.Inventory.ToArray();
        Console.WriteLine(string.Join(" ",report.GroupBy(r=>r.Function).Select(g=>$"{g.Key}={g.Sum(r=>r.Count)}")));
        Console.WriteLine($"{land.RegionCount} fields, {land.Flights.Length} flights, {land.SplitTiles} layered tiles");
        File.WriteAllLines(Path.Combine(path,"usage.tsv"),report.Select(r=>$"{r.Sprite.Family}\t{r.Sprite.Id}\t{r.Sprite.Layer}\t{r.Sprite.Role}\t{r.Function}\t{r.Count}"));
        File.WriteAllLines(Path.Combine(path,"seats.tsv"),Enumerable.Range(0,land.Width*land.Height).Select(i=> {
            int x=i%land.Width,y=i/land.Width;
            var p=land.At(x,y);
            return $"{x}\t{y}\t{p.Asset?.Key.Family}\t{p.Asset?.Key.Id}\t{p.Z}";
        }));
        check(report.All(r=>r.Function!="unassigned") && report.Sum(r=>r.Count)==count,"all terrain layers accounted for");
        int countPixels=0,bad=0,overlap=0,errors=0;
        const int size=22;
        var heights=new float[land.Width*land.Height*256];
        var touched=new bool[heights.Length];
        for(int ty=0;ty<land.Height;ty+=size)
        for(int tx=0;tx<land.Width;tx+=size)
        {
            int x0=Math.Max(0,tx-1),y0=Math.Max(0,ty-1);
            var frame=Slice(map,x0,y0,Math.Min(land.Width,tx+size)-x0,Math.Min(land.Height,ty+size)-y0);
            var scene=new Scene(frame);
            bad+=ProjectionErrors(scene);
            int w=frame.Width;
            for(int i=0;i<frame.Owner.Length;i++)
            {
                int dest=(y0*16+i/w)*land.Width*16+x0*16+i%w;
                float z=scene.Terrain!.Height(i);
                if(touched[dest])
                {
                    overlap++;
                    if(heights[dest]!=z)errors++;
                }
                else countPixels++;
                heights[dest]=z;
                touched[dest]=true;
            }
        }
        File.WriteAllBytes(Path.Combine(path,"world.raw"),heights.Select(z=>(byte)Math.Clamp((forest?123:32)+z,0,255)).ToArray());
        check(countPixels==heights.Length && bad==0,$"{name} full projection, {bad} mismatches across {countPixels} distinct samples");
        check(overlap>0 && errors==0,$"{name} {errors} height disagreements at {overlap} overlapping crop samples");
        int rise=SpriteTile.Rise;
        foreach(var f in land.Flights)
        {
            var pitch=Reconstruction.Game.ZScale*f.Rise;
            bool fit=Math.Abs(f.Bottom-f.Top-f.Rise-pitch)<.001f;
            for(int x=f.X;x<f.X+f.Width;x++)
            {
                int i=f.Bottom*land.Width*16+x;
                fit&=heights[i]==f.Low;
                for(int y=f.Top;y<f.Bottom;y++)
                {
                    float z=heights[y*land.Width*16+x];
                    fit&=Math.Abs(z-(f.Profile(y)+f.Profile(y+1))*.5f)<.001f;
                }
            }
            check(fit,$"{name} flight at {f.X},{f.Top} reaches its lower landing at physical 45 degrees");
        }
        // An open shoulder must not acquire a wall on the boundary
        // between ordinary tiles. Compare both ends of each shared edge.
        var flights=land.Flights.ToArray();
        int joins=0,cracks=0;
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            if(land.Approach(x,y) is not { } cells)continue;
            foreach(var (dx,dy) in new[]{(-1,0),(1,0),(0,-1),(0,1)})
            {
                int nx=x+dx,ny=y+dy;
                if((uint)nx>=width || (uint)ny>=height)continue;
                var other=land.At(nx,ny);
                if(other.Asset!=null || other.Z!=land.At(x,y).Z ||
                    land.Grade(nx,ny,out _) || flights.Any(f=>nx*16>=f.X && nx*16<f.X+f.Width &&
                        ny*16<f.Bottom && ny*16+16>f.Top && dy==1))continue;
                var neighbour=land.Approach(nx,ny);
                for(int v=0;v<16;v++)
                {
                    int index=dy==0?v*16+(dx<0?0:15):(dy<0?0:240)+v;
                    int next=index-15*dx-240*dy;
                    if(index>=cells.Length || neighbour!=null && next>=neighbour.Length)continue;
                    var a=cells[index];
                    var adjacent=neighbour?[next]??new Terrain.BankCell(other.Z,other.Z,other.Z,other.Z);
                    bool match=dx<0?a.A==adjacent.B && a.D==adjacent.C:dx>0?a.B==adjacent.A && a.C==adjacent.D:
                        dy<0?a.A==adjacent.D && a.B==adjacent.C:a.D==adjacent.A && a.C==adjacent.B;
                    joins++;
                    if(!match)cracks++;
                }
            }
        }
        if(joins>0 || flights.Length>0)
            check(joins>0 && cracks==0,$"{name} open landing seams, {cracks} cracks across {joins} shared ground edges");
        if(name=="Mountain")
        {
            var yard=new Scene(Slice(map,0,0,36,31)).Terrain!;
            float H(int x,int y)=>heights[y*16*width*16+x*16+8];
            check(flights.Length==2 && flights.Any(s=>s.X==48 && s.Width==48) &&
                flights.Any(s=>s.X==144 && s.Top==0),"both Mountain timber flights reach their fields");
            foreach(int x in new[]{5,6,8,11,12,13,14,15,17})
            {
                check(Enumerable.Range(0,4).All(y=>
                {
                    var upper=land.At(x,y);var below=land.At(x,y+1);
                    return upper.Cell(8,0).A+upper.Mount>below.Cell(8,0).A+below.Mount &&
                        SpriteLandscape.VerticalGap(upper,below)<.001f;
                }),
                    $"the clipped cliff at {x} stacks every repeated middle stone on the next socket");
            }
            // The exposed boulder stands 15 px proud at its centre.
            // Both corners and the foot, not its mid-face, meet the field.
            var crown=land.At(21,0);
            check(crown.Cell(0,0).A+crown.Mount==2*rise &&
                crown.Cell(15,0).B+crown.Mount==2*rise &&
                Enumerable.Range(0,16).All(v=>
                    Math.Abs(crown.Cell(8,v).A+crown.Mount-(2*rise+15*(16-v)/16f))<.001f) &&
                Enumerable.Range(0,16).All(u=>crown.Cell(u,15).D+crown.Mount==2*rise) &&
                Enumerable.Range(0,5).All(y=>
                    SpriteLandscape.HorizontalGap(land.At(20,y),land.At(21,y))<.001f) &&
                Enumerable.Range(0,4).All(y=>
                    SpriteLandscape.VerticalGap(land.At(21,y),land.At(21,y+1))<.001f),
                "a cropped double middle row meets the neighbouring high field without a notch");
            var timber=flights.Single(s=>s.X==144 && s.Top==0);
            foreach(int x in new[]{8,11})
            {
                bool continuous=true;
                for(int y=0;y<5;y++)
                {
                    var p=land.At(x,y);
                    for(int v=0;v<16;v++)
                    {
                        var c=p.Cell(x==8?15:0,v);
                        continuous&=Math.Abs((x==8?c.B:c.A)+p.Mount-timber.Profile(y*16+v))<.001f &&
                            Math.Abs((x==8?c.C:c.D)+p.Mount-timber.Profile(y*16+v+1))<.001f;
                    }
                }
                check(continuous,$"the entire inner edge at {x} meets the steps and the floor through every infill stone");
            }
            float Mid(int x,int y)=>heights[(y*16+8)*width*16+x*16+8];
            check(Enumerable.Range(18,39).All(x=>Enumerable.Range(35,6).All(y=>Mid(x,y)<=.001f)) &&
                Mid(20,37)<0 && Mid(32,37)<0 && Mid(53,40)<0 && Mid(23,40)<-rise,
                "open ends descend from the upper field, even when the map cuts off a second wall");
            check(Enumerable.Range(0,16).All(u=>land.Grade(38,17,out var slope) && slope.Z(u,280)==rise) &&
                H(42,17)==0,"the upper field continues across the lower taper and returns to level before the bank");
            check(land.At(24,11).Asset?.Key.Id==439,
                "the graded path exposes the original grass corner at the turn");
            check(Enumerable.Range(33,4).All(x=>land.At(x,19).Z==rise) &&
                land.At(35,16).Z==rise && land.At(36,16).Z==rise,
                "a taper below a second ledge does not pull the uphill toe down");
            check(SpriteLandscape.HorizontalGap(land.At(33,16),land.At(34,16))<.001f,
                "the diagonal shoulder meets the next front against a raised field");
            check(land.Approach(31,14)!.All(c=>c.A==2*rise && c.C==2*rise) &&
                land.At(36,14).Cell(8,14).A+land.At(36,14).Mount==2*rise,
                "the staggered bluff holds the high field level across the rear shoulder");
            check(land.At(36,14).Asset!=null && land.Grade(37,10,out var behind) &&
                behind.Z(0,160)==0 && land.Grade(37,14,out var capGrade) && capGrade.Z(0,240)==rise,
                "the lower rail of the vertical return rises from the preceding toe to the next cap");
            check(Enumerable.Range(5,16).All(x=>H(x,10)==rise && H(x,25)==0) &&
                H(22,19)==rise && H(28,14)==2*rise && H(29,22)==rise,
                "the carpenter yard, building foundation, elevated bluff and foot follow their fields");
            var gaps=yard.DrySteps().ToArray();
            check(gaps.Length==0,$"Mountain dry floor steps near the shop: {string.Join(", ",gaps.Take(10))}");
            check(Enumerable.Range(0,16).All(row=>Math.Abs(
                land.At(24,13).Cell(15,row).B+land.At(24,13).Z-land.Approach(25,13)![row*16].A)<.001f),
                "a raised side meets its graded neighbours without counting the upper datum twice");
            return;
        }
        if(name=="Farm")
        {
            check(land.At(73,63).Asset==null && land.Source(73,63)?.Source.Id==587 &&
                land.Surface(73,63)?.Key.Id==587 && land.Grade(73,63,out var ground) &&
                ground.Left==land.At(72,63).Z && ground.Right==land.At(74,63).Z,
                "the covered return keeps its own ground and connects both levels without duplicating rock 419");
            bool clear=land.At(34,6).Asset==null && land.At(34,6).Z==0;
            for(int y=0;y<128;y++)
            for(int x=40*16;x<42*16;x++)clear&=heights[y*width*16+x]==0;
            check(clear && land.UnmetGrades==0 && land.At(8,5).Asset?.Key.Id==1907 &&
                land.At(34,4).Asset?.Key.Id==1634 && land.At(34,5).Asset?.Key.Id==1659,
                "Farm seats shrine and cave stone above a clear threshold and flat north path");
            if(masks.Count>0)
            {
                var lintel=land.Layers(34,5)!;
                check(lintel.Parts.Any(p=>p.Layer.Source.Id==1659) && lintel.Parts.Any(p=>!p.Layer.Tile.Barrier),
                    "Farm cave lintel exposes the actual underlying ground layer");
            }
            return;
        }
        if(name=="Backwoods")
        {
            check(land.UnmetGrades==0 && land.At(1,1).Z==2*rise && land.At(27,13).Z==rise &&
                land.At(14,30).Z==rise && land.At(14,37).Z==-28 && land.At(45,30).Z==0 && land.At(30,36).Z==rise,
                "Backwoods keeps high woods, middle trail and low road separated at the tunnel");
            check(land.Flights.ToArray().Any(s=>s.X==13*16 && s.Width==48 && s.Low==-28 && s.Shelf==rise) &&
                land.At(12,29).Asset?.Key.Id==438 && land.At(16,29).Asset?.Key.Id==439 && land.At(17,29).Z==rise,
                "Backwoods entrance follows both corners of the wide stair opening");
            var entrance=flights.Single(s=>s.X==13*16);
            check(new[]{12,16}.All(x=>Enumerable.Range(0,256).All(p=>{
                int u=p%16,v=p/16;
                var part=land.Layers(x,29)!.At(p);
                bool upper=v>=6 && (x==12?u<14:u>=2);
                float z=heights[(29*16+v)*width*16+x*16+u];
                return part.Layer.MaterialKind(false)==Kind.Ground &&
                    (upper?z==rise:Math.Abs(z-entrance.Surface(x*16+u,29*16+v).Center)<.001f);
            })),"Backwoods corners 438 and 439 have flat turf up to the turn and a continuous lower path");
            return;
        }
        if(forest)
        {
            check(land.Source(0,75)?.Source.Id==203 && land.Surface(0,75)?.Key.Id==203 &&
                land.At(0,75).Z==land.At(0,76).Z && land.At(0,75).Z==0,
                "Forest keeps its own ground tile at the west edge without copying its neighbor");
            check(land.At(101,95).Z==0 && land.At(92,99).Z==land.At(92,100).Z &&
                land.At(7,88).Asset!=null,"Forest stacked returns retain their original assets");
            if(land.Layers(47,103)!=null && land.Layers(100,100)!=null)
                check(land.Layers(47,103)!.At(14*16+10).Z==-2*rise &&
                    land.Layers(100,100)!.At(7*16+7).Z==-rise &&
                    land.At(3,28).Z==rise,"Forest toe layers retain the ledge under the trees and at the sewer");
            check(land.Flights.Length==2 && land.At(74,2).Asset==SpriteTile.Get(new(Rock,324)),
                "Forest pairs the west and sewer stairs and locates the marked 324");
            check(land.ReturnAt(4,28)?.X==80 && land.ReturnAt(7,28)?.X==80 &&
                land.At(4,28).Asset?.Key.Id==438 && land.At(7,28).Asset?.Key.Id==439 &&
                land.Approach(4,27)!=null && land.Approach(7,27)!=null,
                "Forest west stair follows the raised caps to both corners and eases into the open field");
            check(land.At(111,0).Z==rise && land.At(1,25).Z==rise && land.At(9,56).Z==rise &&
                land.At(1,51).Z==2*rise && land.At(100,63).Z==rise && land.At(117,60).Z==2*rise &&
                land.At(55,105).Z==-rise && land.At(96,100).Z==-rise && land.At(0,119).Z==-2*rise &&
                land.At(42,70).Z==0 && heights.All(z=>float.IsFinite(z)),
                "Forest five levels include both high headlands, level island and the two low shelves");
        }
        else
        {
            check(heights.All(z=>z>=0 && float.IsFinite(z)),"Town dry fields have no invalid or subgrade pixels");
            check(land.At(0,0).Z==2*rise && land.At(67,0).Z==rise && land.At(88,0).Z==0 &&
                land.At(92,0).Z==rise && land.At(0,59).Z==rise &&
                land.At(129,71).Z==rise && land.At(125,98).Z==rise,
                "Town seven terrace anchors retain the river path, west entrance and raised east shelves");
            check(land.Flights.Length==4,"Town pairs both stone and both timber flights");
            foreach(var (edge,first,toe) in new[]{(104,0,2),(107,6,9)})
                check(Enumerable.Range(first,toe-first+1).All(y=>
                    land.At(edge,y).Z==rise && land.At(edge-1,y).Z==rise &&
                    (y==toe || SpriteLandscape.VerticalGap(land.At(edge,y),land.At(edge,y+1))<.001f)),
                    $"Town northeast return at {edge} meets the raised course through the toe");
            foreach(var (x,toe) in new[]{(320,725),(768,741)})
            {
                var s=land.Flights.ToArray().Single(r=>r.X==x);
                int street=0;
                for(int y=toe;y<toe+31;y++)
                for(int u=x;u<x+32;u++)
                    if(heights[y*width*16+u]==s.Low)street++;
                check(s.Bottom==toe && s.Top==toe-41 && street==992,
                    $"Town {x} last riser meets the first cobble with {street}/992 flat street samples");
            }
            if(masks.Count>0)
            {
                foreach(var (col,row) in new[]{(83,29),(86,7),(101,20)})
                {
                    int floorCount=0,stoneCount=0;
                    bool correct=true;
                    var end=land.Layers(col,row)!;
                    for(int p=0;p<256;p++)
                    {
                        var part=end.At(p);
                        float z=heights[(row*16+p/16)*width*16+col*16+p%16];
                        if(part.Layer.Source.Layer=="Back")
                        {
                            floorCount++;
                            correct&=part.Layer.Source.Id==537 && z==part.Z;
                        }
                        else if(z>part.Z)stoneCount++;
                    }
                    check(correct && floorCount>0 && stoneCount>0,
                        $"Town end {col},{row} leaves {floorCount} exposed floor pixels below {stoneCount} raised rock pixels");
                }
                bool intact=land.At(19,42).Asset?.Key.Id==438 && land.At(22,40).Asset?.Key.Id==439;
                foreach(int side in new[]{19,22})
                for(int y=(side==19?42:40)*16;y<44*16;y++)
                for(int x=side*16;x<(side+1)*16;x++)
                {
                    int row=y*width*16;
                    intact&=heights[row+x]+.001f>=Math.Min(rise,heights[row+20*16]);
                }
                check(intact,"Town west stair side walls follow offset turns without exposing the lower landing");
                WestLanding(map,check);
                var step=land.Flights.ToArray().Single(s=>s.X==320);
                VerifyLanding(land,step,check);
                // Note 438 at projected (313,679), the shared edge with
                // 414, and the right-angle turn into the first side tile.
                var local=new Scene(Slice(map,16,36,11,16));
                CheckStairWall(local,313-256,678-576,rise,check);
                CheckStairWall(local,303-256,678-576,rise,check);
                // The far 438 next to the marked grass at (396,653)
                // completes the east lip. The next flight has a matched
                // pair on each side, with unequal widths.
                CheckClosedLip(local,354-256,398-256,646-576,rise,check);
                CheckHiddenSlope(local,340-256,354-256,398-256,646-576,rise,check);
                var other=new Scene(Slice(map,44,36,11,16));
                CheckClosedLip(other,738-704,766-704,646-576,rise,check);
                CheckClosedLip(other,802-704,846-704,646-576,rise,check,south:26);
                CheckHiddenSlope(other,784-704,738-704,766-704,646-576,rise,check);
                CheckHiddenSlope(other,784-704,802-704,846-704,646-576,rise,check);
                // The rising outside of a closed turn crosses the hidden
                // floor. Looking north from either side used to expose a
                // triangle with no surface between the path and the wall.
                var mesh=Survey.Prepare(local);
                foreach(int yaw in new[]{135,225,140})
                {
                    var lens=yaw==140?new OrbitLens(128,88,new(397-256,700-576,54),new(64,44),3.5f):
                        new OrbitLens(128,88,new(368-256,695-576,43),new(64,44),2.7f);
                    var view=new Survey(local.W,local.H,new(yaw,yaw==140?36:43),false,new uint[128*88],
                        null,lens,mesh,calibration:local.Frame.Reconstruction);
                    view.Draw(local);
                    int gaps=0;
                    for(int y=0;y<88;y++)
                    for(int x=0;x<128;x++)if(view.SurfaceAt(x,y)==null)gaps++;
                    check(gaps==0,$"Town stair approach at yaw {yaw} has {gaps} gaps at the far turn");
                }
                bool hard=true;
                for(int x=288;x<318;x++)
                {
                    hard&=heights[677*width*16+x]<rise;
                    for(int y=678;y<688;y++)hard&=heights[y*width*16+x]==rise;
                }
                for(int y=678;y<704;y++)
                    hard&=heights[y*width*16+317]==rise && heights[y*width*16+318]<rise;
                check(hard,"Town 438 runs level west to 414 and south beside the path with a single sharp corner");
                check(step.West.Tiles==5 && step.East is { Tiles:3,Lip:646,Apron:true } &&
                    Math.Abs(step.Radius-MathF.Sqrt(62*62+MathF.Pow(700-step.Top-step.Board,2)))<.001f &&
                    heights[660*width*16+304]>heights[660*width*16+320] &&
                    heights[660*width*16+304]<rise && heights[660*width*16+320]>step.Board &&
                    heights[660*width*16+268]<rise && heights[660*width*16+385]==rise,
                    "Town west dip follows the diagonals and the east cliff through its final turn");
                var westStair=land.Layers(19,46)!;
                int exposed=0,wrong=0;
                for(int p=0;p<256;p++)
                {
                    var part=westStair.At(p);
                    if(part.Layer.Source.Id!=737)continue;
                    int row=(46*16+p/16)*land.Width*16;
                    exposed++;
                    if(part.Stair || heights[row+19*16+p%16]!=step.Low || heights[row+20*16]!=step.Low)wrong++;
                }
                check(exposed>=56 && wrong==0,$"Town 737 shares the flat street at {exposed} exposed samples, {wrong} wrong heights");
            }
        }
        int locked=0,flexed=0;
        bool anchored=true;
        foreach(var stair in land.Flights)
            foreach(int x in new[]{stair.X/16-1,(stair.X+stair.Width)/16})
            {
                int countSide=0;
                for(int y=stair.Top/16-1;y<=stair.Bottom/16+1;y++)
                {
                    var p=land.At(x,y);
                    if(!land.StairSide(x,y))continue;
                    anchored&=p.Asset!=null && p.Z==stair.Low;
                    countSide++;
                }
                anchored&=countSide>=5;
                locked+=countSide;
            }
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
            if(land.Approach(x,y)!=null || land.Grade(x,y,out _))flexed++;
        check(anchored && land.UnmetGrades==0,
            $"{name} locks {locked} tiles on both sides of every staircase, {flexed} graded ground tiles, {land.UnmetGrades} unresolved grade constraints");
        if(!forest)
        {
            check(Enumerable.Range(0,4).All(r=>{
                var a=land.At(3,49+r);
                var b=land.At(23,44+r);
                var c=land.At(12,5+r);
                return a.Z==0 && b.Z==0 && c.Z==rise && a.Asset==b.Asset && b.Asset==c.Asset;
            }),"Town west entrance, east stair wall and rear cliff share the same four rigid rocks and one rise");
            float Z(int x,int v)=>heights[v*land.Width*16+16*x+8];
            var westFlight=land.Flights.ToArray().Single(f=>f.X==320);
            float EastGround(int v)=>v>=646?rise:(westFlight.Approach(392,v)+westFlight.Approach(393,v+1))*.5f;
            check(Z(0,14*16)==2*rise && Z(0,43*16)==rise &&
                Enumerable.Range(15*16,28*16).All(v=>Z(0,v)<=Z(0,v-1) &&
                    Z(0,v-1)-Z(0,v)<1 && Z(0,v)==Z(3,v) && Z(26,v)==rise &&
                    Math.Abs(Z(24,v)-EastGround(v))<.001f),
                "Town west return descends continuously to the west entrance while the central terrace stays level");
        }
        if(masks.Count>0)
        {
            int exposed=0,wrong=0;
            foreach(var flight in land.Flights)
            {
                for(int v=flight.Top;v<flight.Bottom;v++)
                foreach(int x in new[]{flight.X/16-1,(flight.X+flight.Width)/16})
                {
                    var tile=land.Layers(x,v/16);
                    if(tile==null)continue;
                    for(int u=0;u<16;u++)
                    {
                        var part=tile.At(v%16*16+u);
                        if(part.Layer.Tile.Kind!=ReliefKind.Flight)continue;
                        exposed++;
                        int row=v*land.Width*16;
                        if(!part.Stair || Math.Abs(heights[row+x*16+u]-heights[row+flight.X])>.001f)wrong++;
                    }
                }
            }
            check(exposed>0 && wrong==0,$"{name} {exposed} exposed flank tread pixels, {wrong} height disagreements");
        }
        int returns=0,steps=0;
        for(int y=0;y<land.Height;y++)
        for(int x=0;x<land.Width;x++)
        {
            var p=land.At(x,y);
            if(p.Asset is not {Side:true} side)continue;
            int field=x+side.ShelfDirection;
            if((uint)field>=land.Width || land.At(field,y).Asset!=null)continue;
            returns++;
            int edge=16*x+(side.ShelfDirection==1?15:0);
            for(int row=y*16;row<y*16+16;row++)
            {
                int i=row*land.Width*16+edge;
                if(heights[i]!=heights[i+side.ShelfDirection])steps++;
            }
        }
        check(returns>0 && steps==0,$"{name} {steps} turf height discontinuities at {returns} side contacts");
        CheckSockets(land,name,check);
        File.WriteAllLines(Path.Combine(path,"joints.tsv"),land.Conflicts.ToArray().Select(c=>{
            var a=land.At(c.X,c.Y);
            var b=land.At(c.X+(c.South?0:1),c.Y+(c.South?1:0));
            return $"{c.X}\t{c.Y}\t{(c.South?"S":"E")}\t{a.Asset!.Key.Family}\t{a.Asset.Key.Id}\t{a.Z}\t{b.Asset!.Key.Family}\t{b.Asset.Key.Id}\t{b.Z}\t{c.Gap}";
        }));
        int mx=forest?74:59,my=forest?2:49;
        var bend=land.At(mx,my);
        float Gap(int x)
        {
            var a=land.At(x,my);
            var b=land.At(x+1,my);
            float gap=0;
            int covered=map.BorderCover(my*land.Width+x,land.Source(x,my)?.Source).East |
                map.BorderCover(my*land.Width+x+1,land.Source(x+1,my)?.Source).West;
            for(int v=0;v<16;v++)
            {
                if((covered&(1<<v))!=0)continue;
                var p=a.Cell(15,v);
                var q=b.Cell(0,v);
                gap=Math.Max(gap,Math.Max(Math.Abs(p.B+a.Z-q.A-b.Z),Math.Abs(p.C+a.Z-q.D-b.Z)));
            }
            return gap;
        }
        float west=Gap(mx-1),east=Gap(mx);
        check(bend.Asset!.Key==new SpriteKey(Rock,324) && west==0 && east==0 &&
            !land.Conflicts.ToArray().Any(c=>c.X==mx && c.Y==my || c.South && c.X==mx && c.Y==my-1),
            $"{name} 324 maximum border steps west {west}, east {east} across exposed segments on both sides");
    }
}
