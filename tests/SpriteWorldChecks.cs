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
        var edited=frame with {ElevationEdits=new(new[]{new HeightPin(1,2,231)},new[]{new CliffEdge(3,3,true)})};
        var terrain=new Terrain(frame,frame.Tiles!);
        var alternate=new Terrain(edited,edited.Tiles!);
        check(ReferenceEquals(terrain,terrain.WithEdits(edited)) && !alternate.HasElevationEdits &&
            Enumerable.Range(0,frame.Owner.Length).All(i=>terrain.Height(i)==alternate.Height(i)),
            "saved strokes and height pins are annotations on sprite terrain");
        bool continuous=true,flat=true;
        for(int x=0;x<frame.Width;x++)
        for(int y=0;y<frame.Height;y++)
        {
            int i=y*frame.Width+x;
            if(y<48 || y>=224)flat&=terrain.Height(i)==(y<48?2*rise:0);
            if(y>0)continuous&=Math.Abs(terrain.Height(i)-terrain.Height(i-frame.Width))<=1.001f;
        }
        check(continuous && flat,"town every projected column joins both flat landings and both wall rails without gaps");
        var stair=world.Flights[0];
        float vertical=stair.Rise*Reconstruction.Game.ZScale;
        check(Math.Abs(stair.Bottom-stair.Top-stair.Rise-vertical)<.0001f &&
            stair.Profile(stair.Bottom)==0 && stair.Profile(stair.Top-32)==rise &&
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
        Returns(check);
        WholeLibrary(check);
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
            Survey.Prepare(scene).Ground.Any(p=>p.Unpainted && p.N==-Vector3.UnitY &&
                p.A.Y==p.C.Y && p.C.Z-p.A.Z==SpriteTile.Rise),
            "town rear crest drops sharply with a plumb backing and a closed foot");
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
        check(isolated.At(2,2)==default && isolated.At(2,0).Z==0 && isolated.RegionCount==1,
            "a lone decorative foot does not lift an entire column");
        var wet=Slice(map,0,0,2,2);
        var classes=new[]{new Sprite(Kind.Ground,0,0,32,32),new Sprite(Kind.Water,0,0,32,32)};
        wet=wet with {Sprites=classes,Tiles=Enumerable.Repeat(new TileInfo(Water:true),4).ToArray(),
            ShoreReference=Enumerable.Range(0,1024).Select(i=>i%32<12?WaterSurface.Bed.Land:WaterSurface.Bed.Lake).ToArray()};
        var dry=new Terrain(wet,wet.Tiles!);
        var rippled=new Terrain(wet with {Owner=Enumerable.Repeat(1,1024).ToArray(),TerrainReview=true},wet.Tiles!);
        check(dry.WaterPixels.Count==640 && dry.WaterPixels.SequenceEqual(rippled.WaterPixels) &&
            Enumerable.Range(0,1024).All(i=>dry.Height(i)==rippled.Height(i)),
            "town keeps the same exposed bed under temporary waves in play and review");
    }

    static void WholeLibrary(Action<bool,string> check)
    {
        var paints=new[]{"spring","summer","fall","winter"};
        check(paints.Select(s=>SpriteTile.Get(new(ShoreCatalog.Family("Maps/"+s+"_outdoorsTileSheet"),467)).Model)
            .Distinct().Count()==1,"Town all seasonal sheet names resolve to one structural mesh");
        int assets=0;
        bool indexed=true,monotone=true;
        foreach(var (family,limit) in new[]{(Rock,923),(Wood,791)})
        for(int id=0;id<limit;id++)
        {
            var model=SpriteTile.Get(new(family,id));
            if(!model.Barrier)continue;
            assets++;
            var coverage=new int[256];
            var mesh=model.Model;
            int index=0;
            foreach(var p in model.Panels)
            {
                foreach(var v in new[]{p.A,p.B,p.C,p.A,p.C,p.D})
                    indexed&=v==mesh.Vertices[mesh.Indices[index++]];
                for(int y=(int)MathF.Round(p.A.Y-p.A.Z);y<(int)MathF.Round(p.C.Y-p.C.Z);y++)
                for(int x=(int)p.A.X;x<(int)p.C.X;x++)
                    coverage[y*16+x]++;
                monotone&=p.D.Y>=p.A.Y-.0001f && p.C.Y>=p.B.Y-.0001f;
            }
            indexed&=index==mesh.Indices.Length && coverage.All(n=>n==1);
        }
        check(assets>80 && indexed,"every Town rock panel projects onto its complete sprite exactly once and matches the GPU indices");
        check(monotone,"no Town sprite triangle folds back along the ground plane");
        bool joined=true;
        foreach(var stack in new[]{new[]{467,492,517,542},new[]{342,367,392,417,442},
            new[]{368,393,418,443},new[]{440,465,490,515,540},new[]{464,489,514,539}})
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
        check(misses==0,$"town sprite art projection agrees with picks ({misses} mismatches in {scene.W*scene.H})");
    }

    // Developer-only replay. Input is a local xTile dump with layer, tile
    // column, row, sheet, frame, sheet width and animation flag per line.
    internal static void SurveyMap(string path,Action<bool,string> check)
    {
        var b=new TerrainSpriteMap.Builder(130,110,true);
        int count=0;
        foreach(string line in File.ReadLines(Path.Combine(path,"tiles.txt")))
        {
            var f=line.Split(' ');
            if(f[0]=="Paths")continue;
            int x=int.Parse(f[1]),y=int.Parse(f[2]),id=int.Parse(f[4]);
            string family=ShoreCatalog.Family(f[3]);
            b.Add(x,y,new(family,f[0],id,TerrainSprite.Classify("Town",family,int.Parse(f[5]),f[0],x,y,id)),animated:f[6]=="1");
            count++;
        }
        var map=b.Finish();
        var land=map.Landscape!;
        var report=land.Inventory.ToArray();
        Console.WriteLine(string.Join(" ",report.GroupBy(r=>r.Function).Select(g=>$"{g.Key}={g.Sum(r=>r.Count)}")));
        Console.WriteLine($"{land.RegionCount} fields, {land.Flights.Length} flights");
        File.WriteAllLines(Path.Combine(path,"usage.tsv"),report.Select(r=>$"{r.Sprite.Family}\t{r.Sprite.Id}\t{r.Sprite.Layer}\t{r.Sprite.Role}\t{r.Function}\t{r.Count}"));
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
        File.WriteAllBytes(Path.Combine(path,"world.raw"),heights.Select(z=>(byte)Math.Clamp(32+z,0,255)).ToArray());
        check(countPixels==heights.Length && bad==0,$"Town full projection, {bad} mismatches across {countPixels} distinct samples");
        check(overlap>0 && errors==0,$"Town {errors} height disagreements at {overlap} overlapping crop samples");
        check(heights.All(z=>z>=0 && float.IsFinite(z)),"Town dry fields have no invalid or subgrade pixels");
        check(land.At(0,0).Z==2*SpriteTile.Rise && land.At(67,0).Z==SpriteTile.Rise && land.At(88,0).Z==0 &&
            land.At(92,0).Z==SpriteTile.Rise && land.At(0,59).Z==SpriteTile.Rise &&
            land.At(129,71).Z==SpriteTile.Rise && land.At(125,98).Z==SpriteTile.Rise,
            "Town seven terrace anchors retain the river path, west entrance and raised east shelves");
        foreach(var f in land.Flights)
        {
            var pitch=Reconstruction.Game.ZScale*f.Rise;
            bool fit=Math.Abs(f.Bottom-f.Top-f.Rise-pitch)<.001f;
            for(int x=f.X;x<f.X+32;x++)
            {
                int i=f.Bottom*land.Width*16+x;
                fit&=heights[i]==f.Low;
                for(int y=f.Top;y<f.Bottom;y++)
                {
                    float z=heights[y*land.Width*16+x];
                    fit&=Math.Abs(z-(f.Profile(y)+f.Profile(y+1))*.5f)<.001f;
                }
            }
            check(fit,$"Town flight at {f.X},{f.Top} reaches its lower landing at physical 45 degrees");
        }
        check(land.Flights.Length==4,"Town pairs both stone and both timber flights");
    }
}
