namespace StardewPBR;

internal static class RailBluffChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var excerpt=new Frame(32,128,new byte[32*128*3],new int[32*128],
            new[]{new Sprite(Kind.Ground,0,0,32,128)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:Enumerable.Repeat(new TileInfo(false,TrackSupport:0),16).ToArray(),
            Area:new(224,480,32,128))
            {Reconstruction=Reconstruction.Game,FixedTerraces=true};
        var plain=new RockSection(497,607,60,552);
        var rough=new RockSection(504,599,60,552);
        check(Enumerable.Range(523,59).All(row=>plain.Height(row)==rough.Height(row)) &&
            plain.Height(501)!=rough.Height(501) && plain.Height(604)!=rough.Height(604),
            "uneven lip and toe paint cut the shoulders without corrugating the body");
        var build=new WorldBuilder(1){Stage=SurfaceInput.Stone};
        build.Place(0,new(4,4,3,3),16,"face");
        build.Publish();
        var revision=new WorldBuilder(1){Stage=SurfaceInput.Landing};
        revision.Place(0,new(7,7,8,8),15,"grade");
        revision.Publish();
        bool locked=false;
        try {build.Forms[0]=0;} catch(InvalidOperationException){locked=true;}
        check(locked && build.Cell(0).Center==3.5f && build.Contributor(0)=="face" &&
            revision.Forms[0]==15 && revision.Levels[0]==7 && revision.Source(0)==SurfaceInput.Landing &&
            revision.Cell(0).Center==7.5f && revision.Contributor(0)=="grade",
            "a revised surface replaces geometry and attribution without modifying the visible frame");
        var crossing=new WorldBuilder(1){Stage=SurfaceInput.Shore};
        crossing.Place(0,new(0,0,-.25f,-.25f),14,"bank");
        var ramp=new WorldBuilder(1){Stage=SurfaceInput.Landing};
        ramp.Place(0,new(2,2,1.5f,1.5f),6,"stair");
        check(crossing.Contributor(0)=="bank" && crossing.Cell(0).Center==-.125f &&
            crossing.Levels[0]==-1 && ramp.Contributor(0)=="stair" && ramp.Cell(0).Center==1.75f,
            "bank, wall and stair ownership move with the fractional contact in separate revisions");
        ramp.Forms[0]=0;
        check(ramp.Contributor(0)==nameof(SurfaceInput.Landing),
            "removing a stair does not expose an older fractional patch");
        foreach(var layout in Enum.GetValues<TerrainLayout>())
        {
            var ground=excerpt with {Tiles=Enumerable.Repeat(new TileInfo(false),16).ToArray(),
                TerrainSprites=new TerrainSpriteMap.Builder(70,62,layout).Finish()};
            var resolved=new Terrain(ground,ground.Tiles!);
            check(resolved.Published && float.IsFinite(resolved.Height(0)),
                $"shared terrain publication includes {layout} input");
        }

        check(TrackArt.FenceTile(359) && TrackArt.FenceTile(384) && TrackArt.FenceTile(409) &&
            !TrackArt.FenceTile(377) && !TrackArt.FenceTile(411),
            "railroad rails preserve native bars and gaps without claiming grass or bluff accents");
        check(SurfaceArt.BoulderTile(0,0,40) && SurfaceArt.BoulderTile(1,1,57) &&
            !SurfaceArt.BoulderTile(0,0,41),
            "the summit barrier matches all four native stone tiles");
        int Rails(int x,int y)=>y switch {43=>x==29?462:529,44=>x==29?487:554,_=>-1};
        check(TrackBeds.Measure(70,62,(x,y)=>x<15?Rails(x,y):-1).Runs.Count==0 &&
            TrackBeds.Measure(70,62,(x,y)=>x==30?-1:Rails(x,y)).Runs.Count==2 &&
            TrackBeds.Sleeper(579,554) && !TrackBeds.Sleeper(579,555),
            "paired track runs survive a break without claiming the gap or short decoration");
        var shifted=TrackBeds.Measure(66,19,(x,y)=>x is >=7 and <55?Rails(x,y%7+41):-1);
        check(shifted.Runs.Count==3 && shifted.Contains(10,2) && shifted.Contains(54,17) &&
            !shifted.Contains(6,2) && !shifted.Contains(55,17) && !shifted.Contains(30,4),
            "separate rail beds follow their paired rows and actual horizontal endpoints");
        var fake=new TerrainSpriteMap.Builder(64,2,TerrainLayout.Outdoor);
        for(int y=0;y<2;y++)
        for(int x=0;x<64;x++)
            fake.Add(x,y,new(x<32?"other":"outdoorsTileSheet",x<32?"Back":"Front",Rails(x,y+43),TerrainRole.Ground));
        check(fake.Finish().Tracks.Runs.Count==0,"foreground and unrelated atlases cannot become structural rails");
        CheckThroughTrack(check);
        CheckArchCut(check);
        CheckPairedCaps(check);
    }

    static void CheckArchCut(Action<bool,string> check)
    {
        const string wall="outdoorsTileSheet";
        const uint brick=0xff446c92,rock=0xff094959;
        TerrainSpriteMap Shift(int left,int y,bool mirrored,bool backing)
        {
            var b=new TerrainSpriteMap.Builder(28,15,TerrainLayout.Outdoor);
            for(int x=2;x<25;x++)
            {
                b.Add(x,y+4,new(wall,"Back",529,TerrainRole.Ground));
                b.Add(x,y+5,new(wall,"Back",554,TerrainRole.Ground));
            }
            int stem=left+(mirrored?2:1);
            int id=mirrored?648:427;
            b.Add(stem,y,new(wall,"AlwaysFront",id,TerrainRole.Wall),
                sample:(_,_)=>rock,profile:(u,v)=>v==0?0:u<8?brick:rock);
            b.Add(stem,y+4,new(wall,"AlwaysFront",id+100,TerrainRole.Ground));
            b.Add(left+(mirrored?1:2),y+3,new(backing?wall:"town","Buildings",
                mirrored?722:503,TerrainRole.Wall));
            return b.Finish();
        }
        foreach(bool mirrored in new[]{false,true})
        {
            int x=mirrored?5:12,y=mirrored?2:5;
            var tiles=Shift(x,y,mirrored,true);
            var mask=tiles.FixtureMasks().Single();
            check(mask.Key==28*y+x+(mirrored?2:1) &&
                Enumerable.Range(0,256).All(i=>mask.Value[i]==(i>=16 && i%16<8)),
                $"shifted arch {mirrored} delegates only opaque brick to the pier using its reference palette");
            check(Shift(x,y,mirrored,false).FixtureMasks().Count==0,
                $"unrelated backing sheet cannot cut an opening from the rock at arch {mirrored}");
        }
    }

    static void CheckPairedCaps(Action<bool,string> check)
    {
        const string rock="outdoorsTileSheet";
        foreach(bool grade in new[]{false,true})
        {
            SpriteLandscape.Placement Piece(int id,int half,int z)=>new(
                SpriteTile.Get(DiagonalCourse.Pair(DiagonalCourse.Cap,new(rock,id),grade?3:half)),0){Seat=z};
            var west=Piece(342,2,grade?112:96);
            var east=Piece(368,1,96);
            check(SpriteLandscape.HorizontalGap(west,east)<.001f &&
                west.Cell(0,0).A+west.Mount==(grade?112:96) && east.Cell(15,0).B+east.Mount==96,
                $"two shallow crests meet on the same vertical joint with slope {grade}");
        }
        const string second="outdoorsTileSheet2";
        var key=new SpriteKey(second,173);
        var paired=DiagonalCourse.Pair(DiagonalCourse.Stone,key,1);
        check(SpriteTile.Get(paired).Front && DiagonalCourse.Original(paired)==key,
            "a second-sheet infill keeps its own native identity on a shallow diagonal");
    }

    static void CheckThroughTrack(Action<bool,string> check)
    {
        // Translated bed with a return over the last sleeper at both
        // ends. Neither the dimensions nor the origin match a stock map.
        const int west=4,east=25,row=11;
        TerrainSpriteMap Source(bool broken=false,bool measured=false)
        {
            var source=new TerrainSpriteMap.Builder(29,21,TerrainLayout.Outdoor);
            void Put(int x,int y,int id,string layer="Buildings")=>
                source.Add(x,y,new("outdoorsTileSheet",layer,id,TerrainRole.Ground));
            for(int x=west;x<=east;x++)
            {
                Put(x,row,529,"Back");Put(x,row+1,554,"Back");
            }
            foreach(int end in new[]{west,east})
            {
                int cap=end==west?294:291;
                Put(end,row-4,227,"Back");
                int[] offsets={0,25,25,50,25,50,75,100,125};
                for(int j=0;j<offsets.Length;j++)
                    if(!broken || j!=2)Put(end,row-3+j,cap+offsets[j]);
            }
            if(measured)
            {
                int[] wall={290,447,797,822,872,517,539};
                for(int x=east-2;x<east;x++)
                for(int j=0;j<wall.Length;j++)Put(x,row-3+j,wall[j],"AlwaysFront");
            }
            Put(west,row+6,412);
            Put(east,row+6,415);
            return source.Finish();
        }
        var map=Source();
        check(map.Tracks.Return(west,row+5)!=null && map.Tracks.Return(east,row+5)!=null &&
            map.Tracks.Return(west,row+6)==null && map.Tracks.Return(east,row+6)==null &&
            map.Landscape!.At(west,row+6).Asset?.Boundary?.East==CliffBoundary.Lip &&
            map.Landscape!.At(east,row+6).Asset?.Boundary?.West==CliffBoundary.Lip,
            "track shoulders stop before both turning sockets");
        var fitted=Source(measured:true);
        var assembly=fitted.Landscape!;
        check(fitted.Tracks.Return(east,row-4)==null && assembly.At(east,row-4).Asset==null &&
            assembly.At(east-1,row).Asset?.Key==CliffSpan.ThroughKey(new("outdoorsTileSheet",822)) &&
            assembly.At(east,row).Asset?.Key==CliffSpan.Side(1,7,3),
            "uninterrupted rock infill seats a single high return and leaves soil behind its crest");
        check(Enumerable.Range(row-3,7).All(y=>SpriteLandscape.HorizontalGap(
            assembly.At(east-1,y),assembly.At(east,y))<.001f) &&
            assembly.At(east-1,row+3).Mount==0,
            "the straight terminal on a measured wall meets both side ports without sinking exposed soil");
        var broken=Source(true);
        check(map.Tracks.Return(east,row)!=null && map.Tracks.Return(west,row+1)!=null &&
            broken.Tracks.Return(east,row)==null && broken.Tracks.Contains(east,row),
            "a broken upright cancels only the elevated surface and leaves sleeper support intact");
        Terrain Window(int col,int top,int rows)
        {
            var cells=Enumerable.Range(top,rows).Select(y=>new TileInfo(false,
                TrackSupport:map.Tracks.Contains(col,y)?TrackBeds.Track:TrackBeds.Shelter)).ToArray();
            int h=rows*16,n=h*16;
            var frame=new Frame(16,h,new byte[n*3],new int[n],new[]{new Sprite(Kind.Ground,0,0,16,h)},
                Array.Empty<System.Numerics.Vector2>(),Tiles:cells,Area:new(col*16,top*16,16,h))
                {TerrainSprites=map,Reconstruction=Reconstruction.Game};
            return new Terrain(frame,cells);
        }
        foreach(int col in new[]{west,east})
        {
            var full=Window(col,row-4,10);
            var slice=Window(col,row,2);
            check(slice.Instances.Count==4 && slice.Instances.Count(p=>p.Asset.Barrier)==2 &&
                Enumerable.Range(0,32).All(y=>{
                    int i=y*16+8;
                    return slice.Height(i)==TrackBeds.Shelf && slice.Support(8,y+1)==0 &&
                        slice.FloorAt(i)==full.FloorAt(i+64*16) && slice.UnderCliffLip(i,8) &&
                        !slice.BlocksFloor(i,8);
                }),$"the roof at column {col} and lower track survive a crop excluding the entire crest");
        }
    }
}
