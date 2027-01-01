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
        check(Enumerable.Range(521,63).All(row=>plain.Height(row)==rough.Height(row)) &&
            plain.Height(501)!=rough.Height(501) && plain.Height(604)!=rough.Height(604),
            "uneven lip and toe paint cut the shoulders without corrugating the body");
        var build=new WorldBuilder(1){Rule=SurfaceRule.Stone};
        build.Place(0,new(4,4,3,3),16,"face");
        build.Publish();
        var revision=new WorldBuilder(1){Rule=SurfaceRule.Walk};
        revision.Place(0,new(7,7,8,8),15,"grade");
        revision.Publish();
        bool locked=false;
        try {build.Forms[0]=0;} catch(InvalidOperationException){locked=true;}
        check(locked && build.Cell(0).Center==3.5f && build.Contributor(0)=="face" &&
            revision.Forms[0]==15 && revision.Levels[0]==7 && revision.Source(0)==SurfaceInput.Landing &&
            revision.Cell(0).Center==7.5f && revision.Contributor(0)=="grade",
            "a revised surface replaces geometry and attribution without modifying the visible frame");
        var crossing=new WorldBuilder(1){Rule=SurfaceRule.Shore};
        crossing.Place(0,new(0,0,-.25f,-.25f),14,"bank");
        var ramp=new WorldBuilder(1){Rule=SurfaceRule.Walk};
        ramp.Place(0,new(2,2,1.5f,1.5f),6,"stair");
        check(crossing.Contributor(0)=="bank" && crossing.Cell(0).Center==-.125f &&
            crossing.Levels[0]==-1 && ramp.Contributor(0)=="stair" && ramp.Cell(0).Center==1.75f,
            "bank, wall and stair ownership move with the fractional contact in separate revisions");
        ramp.Forms[0]=0;
        check(ramp.Contributor(0)==nameof(SurfaceInput.Landing),
            "removing a stair does not expose an older fractional patch");
        var layers=new TileInfo(false,TrackSupport:TrackBeds.Shelter,CliffOpening:true,NativeWalk:16);
        check(Terrain.Supports(layers)==(Terrain.SupportKind.Track|Terrain.SupportKind.Opening|Terrain.SupportKind.Grade),
            "passage, grade and track evidence coexist without deciding color ownership");
        int rejected=0;
        var mixed=new WorldBuilder(64){Rule=SurfaceRule.Course,
            Trace=(_,_,_,accepted)=>{if(!accepted)rejected++;}};
        mixed.ProtectColumns(new[]{1,0},32);
        mixed.Levels[3]=40;
        mixed.Levels[19]=40;
        mixed.Levels[35]=7;
        check(mixed.Levels[35]==7,"the exact dependency boundary in a partially native column keeps its support");
        check(mixed.Levels[3]==0 && mixed.Levels[19]==40 && rejected==1,
            "a planned sprite column rejects provisional rock without losing neighboring support");
        mixed.Rule=SurfaceRule.Sprite;
        mixed.Place(3,new(4,4,3,3),16,"rigid");
        mixed.Rule=SurfaceRule.Landmark;
        mixed.Forms[3]=0;
        mixed.Clear(3);
        check(!mixed.Place(3,new(5,5,4,4),16,"late") && mixed.Cell(3).Center==3.5f &&
            mixed.Contributor(3)=="rigid" && rejected==4,
            "late grades, clears and direct grid writes cannot sever a rigid surface from its owner");
        CheckTerrainOwnership(check);
        // A course at an arbitrary map offset must participate in planning
        // even if no other tile needs a provisional surface.
        var measuredFrame=excerpt with {TerrainSprites=new TerrainSpriteMap.Builder(70,62,TerrainLayout.Outdoor).Finish()};
        var band=new MeasuredCourse(new(224,480,32,16),(x,y)=>496-y);
        Terrain Measured(params MeasuredCourse[] courses)
        {
            var ink=new SpriteProfiles(32,128);
            ink.MeasuredCourses.AddRange(courses);
            return new Terrain(measuredFrame with {Profiles=ink},measuredFrame.Tiles!);
        }
        var shelf=Measured(band);
        check(shelf.Height(0)==15.5f && shelf.Height(15*32+31)==.5f &&
            shelf.SourceAt(0)==SurfaceInput.Landmark && shelf.SourceAt(16*32)==SurfaceInput.Sprite,
            "a measured course owns its exact strip above an independent sprite landing");
        var neighbor=new MeasuredCourse(new(240,480,16,16),(_,_)=>37);
        var overlap=Measured(band,neighbor);
        check(overlap.Height(0)==15.5f && overlap.SourceAt(31)==SurfaceInput.Sprite &&
            overlap.Height(31)==Measured(neighbor,band).Height(31) && overlap.Height(31)==Measured().Height(31),
            "ambiguous measured overlaps yield to the native sprite in either order");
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
        check(TrackArt.BoulderTile(0,0,40) && TrackArt.BoulderTile(1,1,57) &&
            !TrackArt.BoulderTile(0,0,41),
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
    }

    static void CheckTerrainOwnership(Action<bool,string> check)
    {
        // Reversing two independent inputs must keep the same geometry,
        // source and contributor, even away from the rigid column guard.
        foreach(bool slopeFirst in new[]{false,true})
        {
            var b=new WorldBuilder(1);
            void Slope()
            {
                b.Rule=SurfaceRule.Landmark;
                b.Place(0,new(8,7,6,7),15,"slope");
            }
            void Bed()
            {
                b.Rule=SurfaceRule.Shore;
                b.Place(0,new(-2,-2,-3,-3),14,"bed");
            }
            if(slopeFirst){Slope();Bed();}
            else {Bed();Slope();b.Clear(0);b.Levels[0]=30;b.Forms[0]=0;}
            b.Publish();
            check(b.Source(0)==SurfaceInput.Shore && b.Forms[0]==14 && b.Levels[0]==-3 &&
                b.Cell(0).Center==-2.5f && b.Contributor(0)=="bed",
                $"the bank keeps all four corners and attribution with slope {(slopeFirst?"first":"last")}");
        }

        var commits=new int[4];
        var owner=new SurfaceRule[4];
        var wall=new WorldBuilder(4){Rule=SurfaceRule.Course,Commit=(i,r)=>{commits[i]++;owner[i]=r;}};
        wall.ProtectColumns(new[]{0},1);
        wall.Estimate(0,0,3,7,1);
        check(wall.Levels[0]==10 && wall.Levels[3]==7 && wall.Forms[2]==1,
            "a buried course can supply a support height before publication");
        wall.Rule=SurfaceRule.Walk;
        wall.Levels[1]=(short)(wall.Levels[2]+1);
        wall.Forms[1]=0;
        wall.Rule=SurfaceRule.Sprite;
        wall.Place(2,new(4,4,3,3),16,"panel");
        wall.Publish();
        check(commits.All(n=>n==1) && owner.SequenceEqual(new[]{SurfaceRule.Estimate,SurfaceRule.Walk,
                SurfaceRule.Sprite,SurfaceRule.Estimate}) && wall.Levels[1]==9 && wall.Forms[1]==0 &&
                wall.Cell(2).Center==3.5f && wall.Levels[0]==10 && wall.Levels[3]==7,
            "a landing and a panel split an estimated wall with one published owner per position");

        var shore=new WorldBuilder(1){Rule=SurfaceRule.Shore};
        shore.Place(0,new(-2,-2,-3,-3),14,"shoreline");
        shore.Rule=SurfaceRule.Sprite;
        shore.MountBed(0,-54);
        bool twice=false;
        try {shore.MountBed(0,-54);} catch(InvalidOperationException){twice=true;}
        shore.Publish();
        check(twice && shore.Mounted(0) && shore.Source(0)==SurfaceInput.Shore && shore.Levels[0]==-57 &&
            shore.Cell(0).Center==-2.5f && shore.Contributor(0)=="shoreline",
            "a sprite places the local bank once and retains the bank profile after publication");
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
