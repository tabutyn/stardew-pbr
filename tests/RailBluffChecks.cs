namespace StardewPBR;

internal static class RailBluffChecks
{
    internal static void Run(Action<bool,string> check)
    {
        // Review 243c9a25. Crop through the west course so the test cannot
        // pass by building a different branch for a whole-map capture.
        var excerpt=new Frame(32,128,new byte[32*128*3],new int[32*128],
            new[]{new Sprite(Kind.Ground,0,0,32,128)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:Enumerable.Repeat(new TileInfo(false,RailBluffBand:RailApproach.WestWall),16).ToArray(),
            Area:new(224,480,32,128))
            {TerrainSprites=new TerrainSpriteMap.Builder(70,62,TerrainLayout.Outdoor).Finish(),
             Reconstruction=Reconstruction.Game,FixedTerraces=true};
        var marked=new Scene(excerpt);
        var land=marked.Terrain!;
        int Pin(int y)=>(y-480)*32+9;
        float H(int y)=>land.Height(Pin(y));
        check(land.Published && land.IsFace(Pin(581)) &&
            Math.Abs(marked.Pick(9,101).Point.Z-H(581))<.0001f,
            "the station pin picks the published wall in a cropped capture");
        float pitch=H(522)-H(523);
        check(H(495)==60 && H(607)==0 && pitch is >0 and <=1 && Enumerable.Range(522,60).All(y=>
            Math.Abs(H(y)-H(y+1)-pitch)<.0001f && marked.SurfaceNormal[Pin(y)].Y>.99f),
            "the station face has one pitch up to both shoulders and flat adjacent landings");
        var plain=new RockSection(497,607,60,552);
        var rough=new RockSection(504,599,60,552);
        check(Enumerable.Range(521,63).All(row=>plain.Height(row)==rough.Height(row)) &&
            plain.Height(501)!=rough.Height(501) && plain.Height(604)!=rough.Height(604),
            "uneven lip and toe paint cut the shoulders without corrugating the body");
        check(Enumerable.Range(64,317).All(x=>{
            var guide=RailApproach.WestGuide(x);
            var wall=new RockSection(guide.Lip,guide.Toe,60);
            return Enumerable.Range(440,241).All(y=>wall.Height(y)-wall.Height(y+1) is >=0 and <=1.0001f);
        }),"the western station bends never reverse Y or fold a wall under the platform");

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

        int Walls(int x,int y)=>(x,y) switch
        {
            (27,35)=>542,(38,35)=>543,(52,35)=>543,(38,30)=>493,_=>-1
        };
        int Ground(int x,int y)=>(x,y) switch
        {
            (24,29)=>736,(25,29)=>737,
            (24 or 25,>=30 and <=34)=>339,_=>-1
        };
        check(RailBluff.Native(Walls,Ground) &&
            !RailBluff.Native((x,y)=>x==38 && y==30?492:Walls(x,y),Ground),
            "railroad wall requires the original long toe, stone course and two-column stair");
        check(RailBluff.Band(38,31,48,false)==RailBluff.Face &&
            RailBluff.Band(24,34,40,false)==RailBluff.Stair &&
            RailBluff.Band(38,37,-1,false)==0 && RailBluff.Band(54,31,493,false)==0,
            "mixed rock remains part of the same course while the path, track and tunnel stay separate");
        static float RockHeight(int y,int lip,int toe)=>RockSection.Between(lip,toe,WalkLevels.Rise).Height(y);
        check(RockHeight(468,468,574)==60 && RockHeight(574,468,574)==0 &&
            new[]{(468,574),(475,566),(461,575)}.All(bounds=>
                Enumerable.Range(bounds.Item1,bounds.Item2-bounds.Item1).All(y=>
                    RockHeight(y,bounds.Item1,bounds.Item2)>=RockHeight(y+1,bounds.Item1,bounds.Item2) &&
                    RockHeight(y,bounds.Item1,bounds.Item2)-RockHeight(y+1,bounds.Item1,bounds.Item2)<1)),
            "the painted railroad face joins both landings without folding through the camera");
        var terrace=RailBluff.Terrace((x,y)=>y==28 || x==24 || x==53 && y==23);
        check(terrace.Contains((24,23)) && terrace.Contains((51,28)) &&
            !terrace.Contains((53,23)) && !terrace.Contains((51,29)),
            "the rail trail datum reaches its connected shelf without raising the lower yard");
        check(RailBluff.Band(40,24,542,false,true)==RailBluff.Upper &&
            RailBluff.Band(40,26,-1,true,true)==RailBluff.Ledge &&
            RailBluff.Band(40,30,492,false,true)==RailBluff.Face &&
            RailBluff.Band(24,33,-1,false,true)==RailBluff.Stair,
            "the upper rock, middle trail, lower bluff and stair remain separate");
        check(RailBluff.UpperToe(38*16+8)==399 && RailBluff.UpperToe(50*16+8)==383 &&
            RailBluff.UpperToe(50*16+16)==367 && RailBluff.UpperToe(32*16+16)==351 &&
            !RailBluff.NativeUpper((_,_)=>542),
            "the upper toe follows both turns with continuous interpolation and validates native stone");
        check(RailBluff.HasNorthBend(432) && RailBluff.UpperToe(424)==231 &&
            RailBluff.UpperToe(444)==266 &&
            Enumerable.Range(408,47).All(x=>RailBluff.UpperToe(x+1)-RailBluff.UpperToe(x) is >=0 and <=3),
            "the north Railroad bend follows the same monotone toe from any capture origin");
        check(RailBluff.FenceTile(359) && RailBluff.FenceTile(384) && RailBluff.FenceTile(409) &&
            !RailBluff.FenceTile(377) && !RailBluff.FenceTile(411),
            "railroad rails preserve native bars and gaps without claiming grass or bluff accents");
        check(RailBluff.BoulderTile(0,0,40) && RailBluff.BoulderTile(1,1,57) &&
            !RailBluff.BoulderTile(0,0,41),
            "the summit barrier matches all four native stone tiles");
        check(RailBluff.StairHeight(473)==48 && RailBluff.StairHeight(560)==0 &&
            RailBluff.StairHeight(574)==0 &&
            RailBluff.SeatStair(224,224,320,60,Reconstruction.Game)==108 &&
            RailBluff.SeatStair(320,224,320,60,Reconstruction.Game)==60,
            "both Railroad stair heads sit below their shelves and end at the painted lower landings");

        int EastStone(int x,int y)=>(x,y) switch {
            (35,2)=>466,(46,8)=>542,(62,10)=>541,(67,14)=>922,(57,37)=>541,(66,46)=>268,
            (68,28)=>416,(68,29)=>441,(68,36)=>541,_=>-1
        };
        int EastGround(int x,int y)=>y switch {13=>x==56?228:226,20=>472,_=>338+(x+y)%2};
        check(RailApproach.Native(EastStone,EastGround) &&
            !RailApproach.Native(EastStone,(x,y)=>x==55 && y==17?337:EastGround(x,y)),
            "the Railroad east reconstruction requires the native north wall and every timber tread");

        check(RailApproach.Band(40,4)==RailApproach.NorthWall &&
            RailApproach.Band(52,17)==RailApproach.MixedStairCheek &&
            RailApproach.Band(54,17)==RailApproach.EastWalk &&
            RailApproach.Band(62,33)==RailApproach.YardWall && RailApproach.Band(62,47)==0,
            "the north wall, timber flight, and rail-yard face use distinct terrain courses");

        int WestStone(int x,int y)=>(x,y) switch {
            (10,32)=>368,(13,31)=>467,(16,31)=>468,(17,32)=>492,(23,29)=>469,(23,30)=>494,_=>-1
        };
        var west=RailBluff.Terrace((_,_)=>true,upper:true);
        check(RailApproach.NativeWest(WestStone) && !RailApproach.NativeWest((x,y)=>x==23?-1:WestStone(x,y)) &&
            west.Contains((6,23)) && west.Contains((15,18)) && !west.Contains((3,24)) && !west.Contains((15,31)),
            "the native west Railroad shelf fills behind its upper rock courses and stops above the yard");
        check(RailApproach.WestBand(15,31)==RailApproach.WestWall && RailApproach.WestBand(15,40)==0 &&
            RailApproach.WestBand(4,36)==RailApproach.WestWall && RailApproach.WestBand(3,36)==0 &&
            RailApproach.WestBand(4,43)==0 && RailApproach.WestBand(24,32)==0 &&
            RailApproach.WestBand(26,32)==RailBluff.Stair &&
            RailApproach.West(230)==(497,607) && RailApproach.West(150).Lip>497 &&
            RailApproach.West(150).Toe>607,
            "the lower Railroad wall has one continuous crest and toe from the tunnel side to the steps");

        float Step(int row)=>RailApproach.WalkHeight(880,row);
        int turn=1076;
        check(Step(224)==120 && Step(320)==60 && Math.Abs(Step(272)-90)<.001f &&
            Enumerable.Range(224,96).All(row=>Step(row)-Step(row+1) is >0 and <1) &&
            RailApproach.WalkHeight(turn,RailApproach.North(turn).Toe)==120 &&
            RailApproach.Yard(848)==(RailBluff.Lip,RailBluff.Toe) &&
            RailApproach.ReturnRise(1088,360)==0 && RailApproach.ReturnRise(1104,360)==60 &&
            RailApproach.ReturnRise(1104,590)==0,
            "the timber flight joins level landings, and the north and yard bends meet their own floors");

        int Rails(int x,int y)=>y switch {43=>x==29?462:529,44=>x==29?487:554,_=>-1};
        int South(int x,int y)=>y==58 && x!=30?413:-1;
        var beds=TrackBeds.Measure(70,62,Rails);
        var basin=RailBasin.Measure(70,62,beds,(_,_)=>-1,South)!;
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
        var broken=RailBasin.Measure(70,62,TrackBeds.Measure(70,62,(x,y)=>x==30?-1:Rails(x,y)),(_,_)=>-1,South);
        check(broken!.Join(30,43,RailApproach.YardWall,-1,-1)==RailApproach.YardWall,
            "a missing pair is not an invitation to level unrelated rock between the rails");
        CheckThroughTrack(check);
        check(basin.Join(23,36,0,-1,-1)==RailBasin.Floor && basin.Join(33,42,0,1175,-1)==RailBasin.Floor &&
            basin.Join(63,43,RailApproach.YardWall,-1,-1)==RailBasin.Track &&
            basin.Join(62,38,RailApproach.YardWall,517,-1)==RailApproach.YardWall &&
            basin.Join(63,38,RailApproach.YardWall,517,-1)==RailBasin.EastPortal &&
            basin.Join(54,34,RailApproach.YardWall,-1,262)==RailApproach.YardWall,
            "the shared low floor meets the station platform, stops at the cliff and preserves the niche wall");
        check(basin.Join(31,58,0,-1,439)==RailBasin.Rim && basin.Join(31,59,0,175,-1)==RailBluff.Ledge &&
            basin.Join(30,61,0,-1,-1)==RailBasin.Floor,
            "a rear-facing grass crown keeps the southern exit between two high shoulders");
        Terrain Yard(int left,int across)
        {
            var art=new TerrainSpriteMap.Builder(70,62,TerrainLayout.Outdoor);
            var cells=new List<TileInfo>();
            for(int y=39;y<=45;y++)
            for(int x=left;x<left+across;x++)
            {
                art.Add(x,y,new("outdoorsTileSheet","Back",y is 43 or 44?Rails(x,y):227,TerrainRole.Ground));
                var band=basin.Join(x,y,RailApproach.Band(x,y),-1,-1);
                cells.Add(new(false,RailBluffBand:band));
            }
            int pitch=across*16,count=pitch*112;
            var frame=new Frame(pitch,112,new byte[3*count],new int[count],
                new[]{new Sprite(Kind.Ground,0,0,pitch,112)},Array.Empty<System.Numerics.Vector2>(),
                Tiles:cells.ToArray(),Area:new(left*16,624,pitch,112))
                {TerrainSprites=art.Finish(),Reconstruction=Reconstruction.Game,FixedTerraces=true};
            return new Terrain(frame,frame.Tiles!);
        }
        var broad=Yard(60,10);var narrow=Yard(63,5);
        check(Enumerable.Range(0,160).All(x=>Enumerable.Range(64,32).All(y=>
            broad.Height(y*160+x)==0 && broad.Support(x,y+1)==0)),
            "both rails remain level through the eastern diagonal and its portal");
        check(Enumerable.Range(0,80*112).All(i=>narrow.Height(i)==broad.Height(i/80*160+48+i%80)),
            "a crop containing only the portal uses the same grade and rail elevation");
        check(Enumerable.Range(62*16,128).All(x=>{
            var (start,end)=RailApproach.Yard(x);
            var p=RailBasin.Portal(start,end);
            return p.Toe<=688 && p.Toe-p.Lip>60 && RockHeight(688,p.Lip,p.Toe)==0;
        }),"no track-facing return folds over the tunnel's rear jamb");

        const int width=32;
        var paint=new SpriteProfiles(width+3,176);
        for(int y=39;y<140;y++)
        for(int x=0;x<width+3;x++)paint.Stone(x,y,(byte)(80+x%4*8+y%12),grass:y<41);
        Scene NorthWall(int top,int height,bool nativeInk)
        {
            var profiles=new SpriteProfiles(width,height);
            if(nativeInk)profiles.RailroadCliffs=paint;
            var tiles=Enumerable.Repeat(new TileInfo(false,RailBluffBand:RailApproach.NorthWall),
                width*height/256).ToArray();
            var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<System.Numerics.Vector2>(),
                Tiles:tiles,Area:new(768,top,width,height)){Profiles=profiles,Reconstruction=Reconstruction.Game};
            return new Scene(frame);
        }
        var full=NorthWall(16,144,true);
        var cut=NorthWall(96,64,true);
        var nominal=NorthWall(96,64,false);
        check(cut.Terrain!.Height(8)==nominal.Terrain!.Height(8) && cut.Terrain.Height(width*40+8)!=nominal.Terrain.Height(width*40+8) &&
            Enumerable.Range(0,width*64).All(i=>
                cut.Terrain.Height(i)==full.Terrain!.Height(i+width*80) &&
                cut.SurfaceNormal[i]==full.SurfaceNormal[i+width*80] &&
                cut.Normal[i]==full.Normal[i+width*80]),
            "a clipped Railroad wall uses the same native crest, toe and rock normals as the wider view");
    }

    static void CheckThroughTrack(Action<bool,string> check)
    {
        // Translated bed with a return over the last sleeper at both
        // ends. Neither the dimensions nor the origin match a stock map.
        const int west=4,east=25,row=11;
        TerrainSpriteMap Source(bool broken=false)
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
            return source.Finish();
        }
        var map=Source();
        var broken=Source(true);
        check(map.Tracks.Return(east,row)!=null && map.Tracks.Return(west,row+1)!=null &&
            broken.Tracks.Return(east,row)==null && broken.Tracks.Contains(east,row),
            "a broken upright cancels only the elevated surface and leaves sleeper support intact");
        Terrain Window(int col,int top,int rows)
        {
            var cells=Enumerable.Range(top,rows).Select(y=>new TileInfo(false,
                RailBluffBand:map.Tracks.Contains(col,y)?RailBasin.Track:TrackBeds.Shelter)).ToArray();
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
