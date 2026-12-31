using StardewPBR;
using System.Numerics;
using xTile.Tiles;

// Rebuild the dry outdoor terrain, including the location-specific tile flags,
// seasonal survey and fitted rock/turf passes. No game process or texture export.
internal static class FinalSurface
{
    internal static int Failures {get; private set;}

    internal static object Measure(string name,string season,xTile.Map map,TerrainSpriteMap built,
        SortedDictionary<string,Sheet> sheets,bool returns=false)
    {
        var landscape=built.Landscape;
        int w=built.Width,h=built.Height,width=w*16,height=h*16;
        var back=map.GetLayer("Back");
        var walls=map.GetLayer("Buildings");
        string asset=name[5..];
        bool farm=asset=="Farm" || asset.StartsWith("Farm_");
        static bool Has(Tile? tile,string key)=>tile!=null &&
            (tile.Properties.ContainsKey(key) || tile.TileIndexProperties.ContainsKey(key));
        bool Water(int x,int y)=>(uint)x<w && (uint)y<h && Has(back.Tiles[x,y],"Water");
        string site=farm?"Farm":asset switch
        {
            "Island_N" or "Island_N_Trader"=>"IslandNorth",
            "Island_S" or "Island_Resort"=>"IslandSouth",
            "Island_E"=>"IslandEast","Island_W"=>"IslandWest",
            "Island_SE"=>"IslandSouthEast","Island_Secret"=>"IslandSecret",
            _=>asset
        };
        var source=new MapTerrain.Source(map,site,site,name,Water,p=>
        {
            int x=(int)p.X,y=(int)p.Y;
            return (uint)x<w && (uint)y<h && (walls.Tiles[x,y] is not { } t || Has(t,"Passable"));
        },IsFarm:farm,Hilltop:asset=="Farm_Mining",IslandNorth:site=="IslandNorth",
            IslandSouth:site=="IslandSouth",IslandWest:site=="IslandWest");
        var tiles=MapTerrain.ReadSprites(source,width,height,0,0,null,out bool fixedLevels,false,built);
        var profiles=new SpriteProfiles(width,height);
        var survey=GroundSurvey.Read(map,site,new(0,0,width,height),width,height);
        var spring=sheets["Maps/spring_outdoorsTileSheet"];
        var atlas=sheets.GetValueOrDefault($"Maps/{season}_outdoorsTileSheet",spring);
        static uint Ink(Sheet? sheet,int id,int x,int y)
        {
            if(sheet==null || id<0)return 0;
            int cols=sheet.Width/16,u=id%cols*16+x,v=id/cols*16+y;
            return v>=sheet.Height?0:BitConverter.ToUInt32(sheet.Bytes,4*(v*sheet.Width+u));
        }
        var island=sheets.GetValueOrDefault("Maps/spring_island_tilesheet_1");
        var secondary=sheets.GetValueOrDefault("Maps/spring_outdoorsTileSheet2");
        var town=sheets.GetValueOrDefault("Maps/spring_town");
        var sand=sheets.GetValueOrDefault("Maps/island_tilesheet_1");
        uint Paint(int id,int x,int y)=>id switch
        {
            >=GroundTiers.StreetTurf=>Ink(town,id-GroundTiers.StreetTurf,x,y),
            >=GroundTiers.SecondaryTurf=>Ink(secondary,id-GroundTiers.SecondaryTurf,x,y),
            >=GroundTiers.IslandTurf=>Ink(island,id-GroundTiers.IslandTurf,x,y),
            _=>Ink(spring,id,x,y)
        };
        uint Spring(int id,int x,int y)=>Ink(spring,id,x,y);
        uint Current(int id,int x,int y)=>Ink(atlas,id,x,y);
        var palette=CliffProfile.TurfPalette(Current);
        int ShortWall(int x,int y)=>built.Tile(x,y,"Buildings","outdoorsTileSheet2");
        if(asset=="BusStop" && w==65 && h==30 && BusStopNorthCliff.Native(built.Wall,ShortWall))
        {
            const int left=BusStopNorthCliff.Left,span=BusStopNorthCliff.Right-left;
            var shortAtlas=sheets.GetValueOrDefault($"Maps/{season}_outdoorsTileSheet2")??secondary;
            (uint,bool) Stone(int u,int v)
            {
                int x=(u+left)/16,y=v/16;
                int id=built.Wall(x,y);
                bool main=id>=0;
                if(!main)id=ShortWall(x,y);
                if(id<0 || !CliffVisit.Target(asset,main?"outdoorsTileSheet":"outdoorsTileSheet2",
                    "Buildings",x,y,id))return default;
                return (Ink(main?atlas:shortAtlas,id,u&15,v&15),false);
            }
            profiles.BusStopNorthCourse=new(new CliffReliefField(span,BusStopNorthCliff.Bottom,Stone,palette));
        }
        var cache=new Dictionary<CliffArt,CliffProfile>();
        for(int i=0;i<tiles.Length;i++)
        {
            if(built.UsesAssets && (!built.Mixed || !Terrain.SiteOwned(tiles[i])) || built.Outdoor(i%w,i/w) is not { } stack)continue;
            if(CliffArt.Match(built.Wall(i%w,i/w),stack.Above,stack.FrontCrest,northEdge:i/w==2) is not { } art)continue;
            if(!cache.TryGetValue(art,out var profile))
                cache[art]=profile=new(art,Current,palette,Spring);
            tiles[i]=tiles[i] with {Cliff=profile};
        }
        var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(0,0,width,height),FarmCliffs:asset=="Farm"){
            TerrainSprites=built,Profiles=profiles,TurfHeights=survey?.Fit(width,height,Paint,(x,y)=>Ink(sand,134,x,y)),
            ElevationEdits=ElevationFiles.Seed(TerrainMapKey.From(name,asset),season),
            TerraceRise=asset=="Farm_Mining"?WalkLevels.HilltopRise:WalkLevels.Rise,
            FixedTerraces=fixedLevels,NativeFarmCourses=asset=="Farm",Reconstruction=Reconstruction.Game};
        frame.World.ForestBluffs=built.Layout==TerrainLayout.Forest;
        var terrain=new Terrain(frame,tiles);
        if(returns)
        {
            var report=ReturnJoins.Measure(name,season,built,terrain,out bool passed);
            if(!passed)Failures++;
            return report;
        }
        var bare=frame.TurfHeights==null?terrain:new Terrain(frame with {TurfHeights=null},tiles);
        bool bus=name=="Maps/BusStop";
        float Height(int x,int y)=>terrain.GroundEdge(y*width+x,x,y,-.5f).Top.Z;
        bool seats=!bus || (BusStopBluffs.Connected(landscape) &&
            Height(40,279) is >=24 and <=28 && Height(198,259) is >=54 and <=58 && Height(206,155)==0);
        var dry=terrain.DrySteps().ToArray();
        // Retain the complete list, including authored side walls and
        // the backs of overlapping ledges. Check each other field join.
        bool RetainingEdge(int x,int y,bool south)
        {
            for(int u=0;u<16;u++)
            {
                int a=x*16+(south?u:16),b=y*16+(south?16:u);
                if(south?terrain.StairShoulderBack(b*width+a):
                    terrain.Tile(a,b) is {BusStopBluff:true,Side:1})return true;
            }
            return false;
        }
        int retaining=dry.Count(e=>RetainingEdge(e.X,e.Y,e.South));
        int turfBreaks=0,capJoints=0;
        string? firstBreak=null;
        int samples=0,pairs=0,steps=0,westSteps=0;
        var candidates=new Dictionary<(int,int),int>();
        for(int ty=0;ty<h;ty++)
        for(int tx=0;tx<w;tx++)
        {
            for(int y=ty*16;y<ty*16+16;y++)
            for(int x=tx*16;x<tx*16+16;x++)
            {
                int i=y*width+x;
                if(terrain.Tile(x,y).Water || terrain.Bank(i))continue;
                var west=terrain.GroundEdge(i,x,y,-.5f);
                var east=terrain.GroundEdge(i,x+1,y,.5f);
                if(!float.IsFinite(west.Top.Z+west.Bottom.Z+east.Top.Z+east.Bottom.Z))
                    throw new InvalidDataException($"{name} {season} invalid surface at {x},{y}");
                samples++;
                void Edge(int dx,int dy)
                {
                    int a=x+dx,b=y+dy,k=i+dx+dy*width;
                    if(a>=width || b>=height || terrain.Tile(a,b).Water || terrain.Bank(k))return;
                    var next=terrain.GroundEdge(k,a,b,-.5f);
                    float gap=dy==0?Math.Max(Math.Abs(east.Top.Z-next.Top.Z),Math.Abs(east.Bottom.Z-next.Bottom.Z)):
                        Math.Max(Math.Abs(west.Bottom.Z-next.Top.Z),
                            Math.Abs(east.Bottom.Z-terrain.GroundEdge(k,a+1,b,.5f).Top.Z));
                    pairs++;
                    // Real cliffs and openings also have drops. Report them separately
                    // from the measured, uninterrupted dry patch at the west return.
                    if(bus && gap>.01f && ((x>=176 && a<204 && y>=224 && b<272) ||
                        (x==159 && dx==1 && y>=256 && y<336)))westSteps++;
                    if(gap<=.01f)return;
                    var before=bare.GroundEdge(i,x+dx,y,dx==1?.5f:-.5f);
                    var after=bare.GroundEdge(k,a,b,-.5f);
                    float prior=dy==0?Math.Max(Math.Abs(before.Top.Z-after.Top.Z),Math.Abs(before.Bottom.Z-after.Bottom.Z)):
                        Math.Max(Math.Abs(before.Bottom.Z-after.Top.Z),
                            Math.Abs(bare.GroundEdge(i,x+1,y,.5f).Bottom.Z-bare.GroundEdge(k,a+1,b,.5f).Top.Z));
                    if(prior<=.01f)
                    {
                        // The grass can end above the stone at a cut. Only
                        // accept the renderer's explicit closure, bounded by
                        // the two turf tiers, never an arbitrary wall.
                        if(gap<=2*GroundTiers.StepHeight+.01f && terrain.CapJoint(i,k) &&
                            (terrain.IsFace(i) || terrain.IsFace(k)))
                        {
                            capJoints++;
                            return;
                        }
                        firstBreak??=$"{x},{y} to {a},{b} gap {gap}";
                        turfBreaks++;
                    }
                    if(gap<=4)return;
                    steps++;
                    candidates[(tx,ty)]=candidates.GetValueOrDefault((tx,ty))+1;
                }
                Edge(1,0);Edge(0,1);
            }
        }
        if(westSteps>0 || !seats || turfBreaks>0 || bus && dry.Length!=retaining)Failures++;
        return new{name,season,samples,pairs,steps,westSteps,seats,turfBreaks,capJoints,firstBreak,
            layered=landscape!=null,rockSteps=landscape?.Conflicts.Length??0,
            drySteps=dry.Length,retaining,dryEdges=dry.Select(e=>$"{e.X},{e.Y} {(e.South?"S":"E")} {e.Step}"),
            largest=candidates.OrderByDescending(k=>k.Value).Take(5).Select(t=>$"{t.Key.Item1},{t.Key.Item2}={t.Value}")};
    }
}
