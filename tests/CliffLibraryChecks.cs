using System.Numerics;

namespace StardewPBR;

internal static class CliffLibraryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        using var stream=typeof(SpriteInventory).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
        var entries=SpriteInventory.Read(stream);
        var tour=CliffVisit.WaterMaps;
        check(tour.Count==47 && tour.Values.SelectMany(v=>v).SequenceEqual(CliffVisit.WaterStops) &&
            tour.Values.All(stops=>stops.Select(s=>(s.X,s.Y)).Distinct().Count()==stops.Length &&
                stops.All(s=>s.X>=0 && s.Y>=0 && s.Through==null && s.Phase==0)),
            "water tour visits dry stops in stable map order independently of review priorities");
        check(tour.Values.First()[0] is {Source:"Town",X:22,Y:99} &&
            tour.Values.Skip(1).First() is {Length:2} ponds && ponds[0] is {Source:"Farm",X:72,Y:27} &&
            ponds[1]==CliffVisit.Stops.Single(s=>s.Source=="Farm" && s.Label=="South pond") &&
            tour.Values.All(v=>v[0].Region.Length!=0 && v.All(s=>s.Asset==v[0].Asset)),
            "water tour begins at the Town bend and reuses the Farm pond shortcut and note coordinates");
        var pages=CliffAssembly.Build().ToArray();
        var native=CliffAssembly.Native().ToArray();
        check(CliffVisit.ForAsset("maps/ToWN") is {Source:"Town",Phase:0,Through:null} &&
            CliffVisit.ForAsset(@"Maps\Town-Christmas") is {Source:"Town-Christmas"} &&
            CliffVisit.ForAsset("Maps/Forest") is {Source:"Forest",Through:null} &&
            CliffVisit.ForAsset("Maps/FarmHouse")==null,
            "walkthrough direct entry selects the exact live layout and skips cutaway and foam variants");
        var idSet=native.SelectMany(p=>p.Models).ToHashSet();
        check(pages.Length==4 && native.Length==43 && native.Sum(p=>p.Visits.Length)==135 &&
            CliffVisit.Stops.Any(v=>v is {Source:"Farm",X:39,Y:48,Label:"South pond"}) &&
            CliffVisit.Stops.Any(v=>v is {Source:"Forest",X:74,Y:5}) &&
            CliffVisit.Target("Forest","outdoorsTileSheet","Buildings",74,2,324) &&
            idSet.Contains(CliffVisit.Id("outdoorsTileSheet",324)) &&
            native.Select(p=>p.Visit!.Source).Distinct().Count()==39 &&
            CliffVisit.Stops.Any(v=>v is {Label:"Town waterfall and banks",Source:"Town",X:90,Y:5}) &&
            CliffVisit.Stops.Any(v=>v is {Label:"Southeast sea arch",Source:"Island_SE",X:37,Y:23}) &&
            CliffVisit.Stops.Any(v=>v is {Label:"Bus Stop north shelf",Source:"BusStop",X:43,Y:6}) &&
            CliffVisit.Stops.Any(v=>v is {Source:"SkullCave",X:12,Y:5,Underground:true}) &&
            CliffVisit.Stops.Any(v=>v is {Source:"WitchWarpCave",X:4,Y:5,Underground:true}) &&
            CliffVisit.Stops.Any(v=>v is {Source:"Caldera",X:23,Y:16,Underground:true}) &&
            pages.Concat(native).Select(p=>p.Key).Distinct().Count()==47 &&
            native.All(p=>p.Models.Length>0 && p.Visits.All(v=>v.MapKey==p.Key) &&
                CliffVisit.Pages[p.Key]==p.Visit && p.Entrance==(p.Visit!.X,p.Visit.Y)),
            "native cliff pages keep stable, separate map and foam identities with walkable tour stops");
        check(idSet.Count>=640 && pages.SelectMany(p=>p.Models).All(idSet.Contains) &&
            idSet.SetEquals(entries.Where(kv=>kv.Value.Category==CliffAssembly.Category).Select(kv=>kv.Key)) &&
            idSet.All(id=>entries[id] is {GeometryRevision:not null,Frame:int frame,Asset:string path} &&
                id==CliffVisit.Id(ShoreCatalog.Family(path),frame)),
            "the native cliff tours, seasonal sheets and approval inventory agree on every frame");
        int[] missing={296,321,346,371,396,470,495,496,520,521,522,545,546,547,548,1633,1635,1658,
            1660,1683,1685,1708,1710,1906,1907,1908,1931,1932,1933,1956,1957,1958};
        check(missing.All(id=>idSet.Contains(CliffVisit.Id("outdoorsTileSheet",id))) &&
            idSet.Contains("cliff:outdoorsTileSheet2:44") && !idSet.Contains("cliff:DesertTiles:65") &&
            new[]{77,78,79,95}.All(id=>!idSet.Contains(CliffVisit.Id("mine",id))) &&
            native.Where(p=>p.Visit!.Phase==1).All(page=>page.Models.Except(
                native.Single(q=>q.Visit!.Source==page.Visit!.Source && q.Visit.Phase==0 && q.Visit.Through==null).Models).Any()),
            "native diagonal, cave, shrine, summit and alternate wave frames are selectable without mine void or sand");

        var exposed=native.Where(p=>p.Visit!.Through==null).SelectMany(p=>p.Models).ToHashSet();
        check(idSet.Except(exposed).ToHashSet().SetEquals(
                new[]{66,449,450,465,466,612,613,628}.Select(i=>CliffVisit.Id("outdoorsTileSheet2",i))
                    .Append(CliffVisit.Id("outdoorsTileSheet",897))) &&
            new[]{567,644,645}.All(i=>!idSet.Contains(CliffVisit.Id("outdoorsTileSheet2",i))),
            "only nine fully covered stones need the extra layer views and empty cells never receive approvals");

        var art=new CliffArt(467,492,517,542);
        check(CliffArt.Match(542,art.At)==art && CliffArt.Match(542,j=>j==2?-1:art.At(j))==null &&
            CliffArt.Match(442,new CliffArt(367,392,417,442).At)==null &&
            new CliffArt(367,392,417,442,342).Known && !new CliffArt(467,492,517,543).Known,
            "cliff matching requires the correct crest, wall, base and diagonal cap on one sheet");
        var mountainCourses=new[]{
            new CliffArt(493,492,517,542),new CliffArt(493,447,517,542),new CliffArt(492,493,518,543)};
        check(mountainCourses.All(course=>CliffArt.Match(course.Foot,course.At)==course) &&
            CliffArt.Match(543,new CliffArt(493,493,518,543).At)==null &&
            CliffArt.Match(542,new CliffArt(493,447,518,542).At)==null,
            "the Mountain trail's bare rock courses keep their matching lower face and foot");
        var coveredMountain=CliffArt.UnderCover(542,492,448,23);
        check(coveredMountain is {Crest:-1,Cover:23} &&
            new CliffProfile(coveredMountain.Value,Ink).Columns.Any(s=>s is {Lip:0}) &&
            CliffArt.UnderCover(542,492,517,7)!=null &&
            CliffArt.UnderCover(542,492,448,7)==null,
            "only the authored secondary-sheet cover can mask a Mountain crest without removing its rock toe");
        // A projected land plate shares a source tile with water. Its
        // opaque cap must carry a high foot and a vertical hidden return.
        const int poolWidth=64,poolHeight=144,poolToe=108;
        var poolTiles=new TileInfo[poolWidth*poolHeight/256];
        for(int row=1;row<=3;row++)
            Array.Fill(poolTiles,new TileInfo(true),row*4,4);
        poolTiles[6*4+1]=new(false,CliffFoot:542,Cliff:new CliffProfile(art,Ink));
        var capPaint=new SpriteProfiles(poolWidth,poolHeight);
        var poolOwners=new int[poolWidth*poolHeight];
        for(int y=16;y<64;y++)
        for(int x=0;x<poolWidth;x++)
        {
            int i=y*poolWidth+x;
            if(x is >=16 and <32 && y>=36)capPaint.CliffCap(i,poolToe);
            else poolOwners[i]=1;
        }
        var poolFrame=new Frame(poolWidth,poolHeight,new byte[3*poolOwners.Length],poolOwners,
            new[]{new Sprite(Kind.Ground,0,0,poolWidth,poolHeight),new Sprite(Kind.Water,0,16,poolWidth,48)},
            Array.Empty<Vector2>(),Tiles:poolTiles){Profiles=capPaint,Reconstruction=Reconstruction.Game};
        var pool=new Scene(poolFrame);
        var poolMesh=Survey.Prepare(pool);
        int capY=40;
        float capHeight=poolFrame.Reconstruction.CliffRise;
        check(pool.Terrain!.Height(capY*poolWidth+24)==capHeight && !pool.Terrain.OpenWater(capY*poolWidth+24) &&
            pool.Terrain.WaterLevel(15,capY)==Terrain.DefaultWater && pool.Terrain.OpenWater(capY*poolWidth+15) &&
            poolMesh.Ground.Any(p=>p.Unpainted && p.N==-Vector3.UnitY && p.A.Y==36+capHeight &&
                p.D.Y==p.A.Y && p.A.Z==Terrain.DefaultWater && p.D.Z==capHeight),
            "an opaque wet cliff cap has a high dry top and a plumb rear joined to the undisturbed water");

        CheckBusStopNorthCliff(check);
        CheckMountainEastCliff(check);
        CheckMountainMineCliff(check);
        CheckCaveMouth(check);
        CheckPaintedReturn(check);
        CheckCliffCrop(check);
        CheckWetCliff(check);
        CheckFlowerCliffs(check);

        check(CliffArt.VineCourse(467,697,729,542) && CliffArt.VineCourse(468,697,729,543) &&
            !CliffArt.VineCourse(468,697,729,542) && !CliffArt.VineCourse(467,729,697,542),
            "vine walls require the paint rows and the corresponding crest and base");
        check(new CliffArt(296,321,346,443).Known && new CliffArt(290,489,514,539).Known &&
            new CliffArt(368,392,417,442).Known && new CliffArt(465,490,515,540).Known &&
            !new CliffArt(296,321,417,443).Known && !new CliffArt(290,490,514,539).Known,
            "native diagonal faces accept their measured crest and foot combinations");
        int IslandRock(int above)=>above switch {2=>315,1=>340,_=>-1};
        int MountainTurn(int above)=>above switch {2=>320,1=>345,_=>-1};
        check(CliffArt.Match(365,IslandRock,northEdge:true) is {NorthEdge:true} &&
            CliffArt.Match(370,MountainTurn,northEdge:true) is {NorthEdge:true} &&
            CliffArt.Match(365,j=>j==3?467:IslandRock(j)) is {NorthEdge:false} &&
            CliffArt.Match(365,IslandRock)==null && CliffArt.Match(369,MountainTurn,northEdge:true)==null,
            "the two clipped rock ends and Island grass cap match without treating the adjacent turf strip as a front");
        int TownEdge(int above)=>above switch {2=>392,1=>417,_=>-1};
        int BusStopEdge(int above)=>above switch {2=>490,1=>515,_=>-1};
        check(CliffArt.Match(442,TownEdge,northEdge:true) is {NorthEdge:true,Known:true,Crest:-1} &&
            CliffArt.Match(540,BusStopEdge,northEdge:true) is {NorthEdge:true,Known:true,Crest:-1} &&
            CliffArt.Match(442,TownEdge)==null && CliffArt.Match(540,BusStopEdge)==null &&
            CliffArt.Match(442,j=>j==1?418:TownEdge(j),northEdge:true)==null,
            "only an exact native retaining course can continue above the north map boundary");
        var clipped=new CliffProfile(CliffArt.Match(540,BusStopEdge,northEdge:true)!.Value,Ink);
        var clippedTiles=new TileInfo[16];
        clippedTiles[2*2]=new(false,CliffFoot:540,Cliff:clipped);
        var clippedFrame=new Frame(32,128,new byte[32*128*3],new int[32*128],
            new[]{new Sprite(Kind.Ground,0,0,32,128)},Array.Empty<Vector2>(),Tiles:clippedTiles)
            {Profiles=new SpriteProfiles(32,128),Reconstruction=Reconstruction.Game};
        var northRim=new Scene(clippedFrame).Terrain!;
        check(northRim.GradedCourse(4) && northRim.Height(4)>30 &&
            northRim.Height(4)<clippedFrame.Reconstruction.CliffRise &&
            northRim.Height(52*32+4)==0 && northRim.Height(15*32+20)==0,
            "clipped relief retains the north-edge rock and does not lift either neighboring ground or the toe landing");
        int Tall(int n)=>n switch {7=>467,6=>492,1=>518,_=>-1};
        var doubleRock=CliffArt.DoubleCourse(543,Tall);
        check(doubleRock is {Tall:true,Known:true} && CliffArt.DoubleCourse(542,Tall)==null &&
            CliffArt.DoubleCourse(543,n=>n==6?-1:Tall(n))==null,
            "a double bluff accepts infill between matched cap and foot pairs only");
        var tall=new CliffProfile(doubleRock!.Value,Ink);
        const int width=64,height=208;
        var stacks=new TileInfo[width*height/256];
        for(int x=1;x<=2;x++)stacks[10*4+x]=new(false,Cliff:tall);
        var face=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
            Tiles:stacks,Area:new(448,1552,width,height))
            {ElevationEdits=ElevationFiles.Seed(new("maps/forest"),"fall"),
                World=new(){ForestBluffs=true},Reconstruction=Reconstruction.Game};
        var terrain=new Terrain(face,stacks);
        var plane=new CliffPlane(100,-108,0);
        check(terrain.FittedRockColumns==32 && plane.Lip(20).Y==plane.Foot(20).Y &&
            Enumerable.Range(80,48).All(row=>Math.Abs(terrain.Height(row*width+25)-
                terrain.Height((row+1)*width+25)-1)<.001) &&
            terrain.Height(40*width+25)==0 && terrain.Height(185*width+25)==-108,
            "double Forest rock uses one solid upright body between the two landings");
        var mesh=Survey.Prepare(new Scene(face));
        check(mesh.Ground.Any(p=>p.A.Z-p.D.Z>=40 && p.A.Y==p.D.Y && p.B.Y==p.C.Y),
            "the orbit mesh shares each uninterrupted plumb panel across its height");
        var profile=new CliffProfile(art,Ink);
        check(profile.Columns.Select((s,x)=>s is { } c && c.Lip==1+x%3 && c.Toe==59+x%3).All(b=>b),
            "cliff contours keep attached grass and ignore wall weeds and isolated chips under the base");
        check(profile.Relief(7,28)>2f && profile.Relief(2,28)<-.2f &&
            profile.Relief(7,1)>0 && profile.Relief(7,2)==0 && profile.Relief(7,60)==0,
            "painted boulders project beyond dark joints and raised blades stop at the lip");
        var vineTiles=new TileInfo[poolWidth*poolHeight/256];
        foreach(int col in new[]{1,3})vineTiles[6*4+col]=new(false,CliffFoot:542,Cliff:profile);
        var vineArt=new SpriteProfiles(poolWidth,poolHeight);
        vineArt.VineWall(6*4+2);
        var vineFrame=poolFrame with {
            Owner=new int[poolOwners.Length],Tiles=vineTiles,Profiles=vineArt
        };
        var vineLand=new Terrain(vineFrame,vineTiles);
        var bareLand=new Terrain(vineFrame with {Profiles=new SpriteProfiles(poolWidth,poolHeight)},vineTiles);
        check(Enumerable.Range(80,24).All(row=>Enumerable.Range(32,16).All(x=>vineLand.IsFace(row*poolWidth+x))) &&
            Enumerable.Range(0,poolOwners.Length).All(i=>i%poolWidth is >=32 and <48 ||
                vineLand.Height(i)==bareLand.Height(i)) &&
            vineLand.Height(40*poolWidth+40)==capHeight && vineLand.Height(118*poolWidth+40)==0,
            "the vine face joins its neighboring shelves without raising the surrounding terrain");
        var croppedVineTiles=vineTiles.Skip(6*4).ToArray();
        var croppedVineArt=new SpriteProfiles(poolWidth,48);
        croppedVineArt.VineWall(2);
        var croppedVines=new Terrain(new Frame(poolWidth,48,new byte[poolWidth*48*3],new int[poolWidth*48],
            vineFrame.Sprites,Array.Empty<Vector2>(),Tiles:croppedVineTiles,Area:new(0,96,poolWidth,48))
            {Profiles=croppedVineArt,Reconstruction=Reconstruction.Game},croppedVineTiles);
        check(croppedVines.IsFace(8*poolWidth+40) &&
            croppedVines.Height(20*poolWidth+40)==0,
            "cropping through the last vine tile keeps its visible face and lower shelf");
        var sideVineTiles=new TileInfo[2*poolHeight/16];
        sideVineTiles[13]=vineTiles[6*4+3];
        var sideVineArt=new SpriteProfiles(32,poolHeight);
        sideVineArt.VineWall(12);
        var sideVines=new Terrain(new Frame(32,poolHeight,new byte[32*poolHeight*3],new int[32*poolHeight],
            vineFrame.Sprites,Array.Empty<Vector2>(),Tiles:sideVineTiles,Area:new(32,0,32,poolHeight))
            {Profiles=sideVineArt,Reconstruction=Reconstruction.Game},sideVineTiles);
        check(sideVines.IsFace(88*32+8) && Math.Abs(sideVines.Height(88*32+8)-vineLand.Height(88*poolWidth+40))<.01f,
            "a vine face still follows its surviving neighbor when a crop clips one side");
        CheckGroveRelief(check);
        CheckTownCliffs(check);
        CheckTownMeshes(check);
        CheckNativeCliffTurns(check);
        var quarry=new CliffProfile(art,Quarry);
        check(quarry.Columns[6]?.Toe==58 && quarry.Columns[9]?.Toe==58 &&
            quarry.Chip(9,59)==0 && quarry.Chip(9,62)>1 && quarry.Chip(9,64)==0 &&
            quarry.Chip(6,62)==0 && !profile.HasChips,
            "a notched boulder stays attached sideways while translucent shadow separates loose stones");
        uint Autumn(int id,int u,int v)=>id==175?0xff205eb9:Ink(id,u,v);
        var harvest=new CliffProfile(art,(id,u,v)=>id==467 && v<4?Autumn(175,u,v):Ink(id,u,v),
            CliffProfile.TurfPalette(Autumn));
        check(harvest.Columns.All(s=>s?.Lip==4) && harvest.Relief(7,3)>0 && harvest.Relief(7,4)==0,
            "autumn turf uses the local sheet palette and ends at the painted rock");
        var stock=new SpriteProfiles(48,128);
        stock.RegisterCliff(1,5,profile);
        check(stock.Trace(17,32,96,out int lip,out int toe) && lip==34 && toe==92 &&
            !stock.Trace(1,32,96,out _,out _) && !stock.Trace(17,0,64,out _,out _),
            "Standard Farm solid proxies use the same contacts without borrowing another course");
        FarmCourses(quarry,check);
        foreach(var page in pages)Assembly(page,check);
    }

    static void CheckGroveRelief(Action<bool,string> check)
    {
        const int x=656,y=603;
        var relief=new CliffReliefField(SecretGrove.ArtWidth,SecretGrove.ArtHeight,(u,v)=>
        {
            bool bright=Math.Abs(u+SecretGrove.ArtLeft-x)<3 && Math.Abs(v+SecretGrove.ArtTop-y)<3;
            return (bright?0xff40805c:0xff203030,bright);
        },new());
        const SecretGrove.Band band=SecretGrove.Band.Middle;
        check(SecretGrove.SculptedHeight(band,x,y,relief)>SecretGrove.RockHeight(band,x,y)+1 &&
            SecretGrove.SculptedHeight(band,x,570,relief)==SecretGrove.Middle &&
            SecretGrove.SculptedHeight(band,x,640,relief)==SecretGrove.Rise,
            "native atlas paint sculpts the vine face between level Grove landings");
        check(SecretGrove.At(765.5f,582.5f)==SecretGrove.Band.None &&
            SecretGrove.FittedBand(765,582,relief)==band &&
            SecretGrove.FittedBand(765,582,null)==SecretGrove.Band.None,
            "only the painted Grove overhang can carry the terrace beyond its measured contour");
        var east=SecretGrove.FittedBand(765,623,relief,eastReturn:true);
        var transparent=new CliffReliefField(1,1,(_,_)=>default,new());
        check(east==SecretGrove.Band.MiddleReturn && SecretGrove.RockHeight(east,765.5f,623.5f)==66.5f &&
            SecretGrove.RockHeight(east,765.5f,640)==SecretGrove.Rise &&
            SecretGrove.FittedBand(765,623,transparent,eastReturn:true)==SecretGrove.Band.None &&
            SecretGrove.Fringe(SecretGrove.NearbyBand(765,623,eastReturn:true),765,623)==SecretGrove.Rise,
            "the authentic east return sits on the middle lawn even outside the lower bluff's view");
    }

    static void CheckBusStopNorthCliff(Action<bool,string> check)
    {
        int Wall(int x,int y)=>(x,y) switch
        {
            (27,0)=>539,(30,2) or (32,3)=>540,(33,1)=>441,(33,5)=>541,(44,5)=>442,
            (45,4)=>443,(49,4)=>543,_=>-1
        };
        int ShortWall(int x,int y)=>(x,y) switch {(50,0)=>402,(50,4)=>452,(55,5)=>409,(64,5)=>411,_=>-1};
        check(BusStopNorthCliff.Native(Wall,ShortWall) &&
            !BusStopNorthCliff.Native(Wall,(x,y)=>x==50?401:ShortWall(x,y)),
            "the Bus Stop north cliff joins both authenticated outdoor tile sheets");
        const int left=BusStopNorthCliff.Left,width=BusStopNorthCliff.Right-left,height=BusStopNorthCliff.Bottom;
        var relief=new CliffReliefField(width,height,(x,y)=>
            ((x+y)%13<6?0xff857640u:0xff322f28u,false),new());
        var course=new BusStopNorthCliff(relief);
        check(course.Height(left,0)==0 && course.Height(640,16)==54 && course.Height(960,46)==24 &&
            course.Height(960,0)>48 && course.Height(960,104)==0 &&
            Enumerable.Range(left,width).All(x=>Enumerable.Range(1,height).All(y=>
                course.Height(x,y-1)-course.Height(x,y)<=1.00001f)),
            "the Bus Stop east bench connects to the higher ridge while both rock courses project forward");
        Terrain Window(MapWindow area)
        {
            int pixels=area.Width*area.Height;
            var paint=new SpriteProfiles(area.Width,area.Height){BusStopNorthCourse=course};
            var frame=new Frame(area.Width,area.Height,new byte[pixels*3],new int[pixels],
                new[]{new Sprite(Kind.Ground,0,0,area.Width,area.Height)},Array.Empty<Vector2>(),
                Tiles:new TileInfo[pixels/256],Area:area){Profiles=paint,Reconstruction=Reconstruction.Game};
            return new Scene(frame).Terrain!;
        }
        var wide=Window(new(672,0,160,128));
        var crop=Window(new(704,16,96,112));
        check(Enumerable.Range(48,80).All(row=>Enumerable.Range(704,96).All(col=>
        {
            int a=row*160+col-672,b=(row-16)*96+col-704;
            return wide.IsFace(a)==crop.IsFace(b) && MathF.Abs(wide.Height(a)-crop.Height(b))<.001f &&
                (row<112 || crop.Height(b)==0);
        })), "the Bus Stop north toe stays welded across cropped bounds without lifting the road");
    }

    static void CheckMountainEastCliff(Action<bool,string> check)
    {
        var wall=new Dictionary<(int,int),int>
        {
            [(14,3)]=518,[(14,4)]=543,[(18,3)]=518,[(22,4)]=543,[(27,3)]=519,
            [(28,1)]=518,[(28,2)]=543,[(33,3)]=516,[(33,4)]=541,[(37,6)]=295,
            [(37,9)]=543,[(40,9)]=544,[(41,5)]=396
        };
        int Rock(int x,int y)=>wall.GetValueOrDefault((x,y),-1);
        int Mixed(int x,int y)=>(x,y) switch {(17,6)=>196,(19,0) or (21,1)=>7,_=>-1};
        check(MountainEastCliff.Native(Rock,Mixed) &&
            !MountainEastCliff.Native(Rock,(x,y)=>x==21?8:Mixed(x,y)),
            "the Mountain east course requires its native campsite rock and both atlas families");

        const int left=MountainEastCliff.Left,width=MountainEastCliff.Right-left;
        const int bottom=MountainEastCliff.Bottom;
        var ink=new CliffReliefField(width,bottom,(x,y)=>
            (y%7<3?0xFF776644u:0xFF332244u,false),new());
        var course=new MountainEastCliff(ink);
        check(course.Height(300,0)==60 && course.Height(620,0)==120 &&
            course.Height(620,82)==60 && course.Height(620,159)==0 &&
            course.Height(475,55)==0 && course.Height(424,55)>13 &&
            course.Join(left,30,37)==37 && course.Join(left+10,30,37)==course.Height(left+10,30),
            "both east Mountain shelves are level and both ends of the tent course join their native approaches");
        check(Enumerable.Range(left,width+1).All(x=>Enumerable.Range(1,bottom).All(y=>
            course.Height(x,y-1)-course.Height(x,y)<=1.00001f)),
            "the east Mountain stone relief retains its forward projection above both toes");

        Terrain Window(int x,int y)
        {
            const int w=96,h=96;
            var profile=new SpriteProfiles(w,h){MountainEastCourse=course};
            var tile=new TileInfo[w*h/256];
            var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tile)
                {Area=new(x,y,w,h),Profiles=profile,Reconstruction=Reconstruction.Game};
            return new Scene(frame).Terrain!;
        }
        var wide=Window(576,48);
        var crop=Window(608,96);
        check(Enumerable.Range(96,48).All(y=>Enumerable.Range(608,48).All(x=>
        {
            int a=(y-48)*96+x-576,b=(y-96)*96+x-608;
            return wide.IsFace(a)==crop.IsFace(b) && MathF.Abs(wide.Height(a)-crop.Height(b))<.001f;
        })), "the lower east Mountain shelf and its toe share depth across cropped views");
    }

    static void CheckMountainMineCliff(Action<bool,string> check)
    {
        int Wall(int x,int y)=>x is >=46 and <=49 && y is >=2 and <=4?1742+25*(y-2)+x-46:
            (x,y) switch
            {
                (42,2)=>467,(45,5) or (50,5) or (60,5) or (68,8)=>543,
                (46,5)=>1817,(49,5)=>1820,(61,5)=>539,(62,6) or (66,8)=>540,_=>-1
            };
        int Floor(int x,int y)=>(x,y) switch {(47,3)=>1818,(48,3)=>1819,(47,6) or (48,6)=>1246,_=>-1};
        check(MountainMineCliff.Native(Wall,Floor) &&
            !MountainMineCliff.Native((x,y)=>x==48 && y==4?-1:Wall(x,y),Floor),
            "the Mine stream arch requires all native stone rows and the connected water atlas");
        const int origin=704,w=128,h=144,center=64,jamb=32;
        var relief=new CliffReliefField(MountainMineCliff.Right-MountainMineCliff.Left,
            MountainMineCliff.Bottom,(x,y)=>
            {
                int col=x+MountainMineCliff.Left;
                bool opening=col is >=752 and <784 && y>=54;
                return (opening?0u:0xff7e6a59u,false);
            },new());
        var cliff=new MountainMineCliff(relief);
        var profile=new SpriteProfiles(w,h){MountainMineCourse=cliff};
        var tiles=new TileInfo[w*h/256];
        var coast=new ShoreTile?[tiles.Length];
        var flat=new ShoreTile(-8,Enumerable.Repeat(-8f,18*18).ToArray());
        for(int row=3;row<h/16;row++)
        for(int col=2;col<6;col++)
        {
            tiles[row*w/16+col]=new(true);
            coast[row*w/16+col]=flat;
        }
        var owners=new int[w*h];
        for(int row=0;row<h;row++)
        for(int x=0;x<w;x++)
            owners[row*w+x]=cliff.ArchRock(x+origin,row)?2:tiles[row/16*w/16+x/16].Water?1:0;
        var frame=new Frame(w,h,new byte[3*w*h],owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Water,32,48,64,h-48),new Sprite(Kind.Ridge,32,32,64,64)},
            Array.Empty<Vector2>(),Tiles:tiles)
            {Area=new(origin,0,w,h),Profiles=profile,Reconstruction=Reconstruction.Game};
        frame.World.Coast=coast;
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        int toe=94*w+jamb;
        float roof=scene.Pick(center,49).Point.Z,water=scene.Pick(center,67).Point.Z;
        check(roof>32 && water==-8 && land.WetCliffRock(toe) && land.HasCorners(toe) && land.Height(toe)==0,
            "the Mine arch keeps level water below its roof and has corners even for flat toe rock over water");
        var (opening,ceiling)=cliff.OpeningAt(origin+center);
        int tunnel=(int)MathF.Floor(opening+ceiling)-3;
        check(land.UnderCliffLip(tunnel*w+center,8) && !land.BlocksFloor(tunnel*w+center,8) &&
            land.BlocksFloor(tunnel*w+center,ceiling+1),
            "the Mine stream remains open to low shadow rays under its solid stone lintel");
        var mesh=Survey.Prepare(scene);
        check(mesh.Ground.Any(g=>g.A.X==jamb && g.A.Z==0 && g.B.X==jamb+1),
            "the orbit raster includes opaque toe rock above the native water mesh");
    }

    static void CheckNativeCliffTurns(Action<bool,string> check)
    {
        ElevationEdits survey=ElevationFiles.Seed(new("maps/backwoods"),"fall");
        var rock=new CliffProfile(new(469,494,519,544,444),Ink);
        Terrain Backwoods(int height)
        {
            const int width=112,left=208,top=96;
            const int footX=240-left,footY=15*16-top,columns=width/16;
            var tiles=Enumerable.Repeat(new TileInfo(false,BackwoodsBand:BackwoodsTrail.Surround),
                columns*(height/16)).ToArray();
            var profiles=new SpriteProfiles(width,height);
            if(footY<=height)
                tiles[(footY/16-1)*columns+footX/16]=new(false,CliffFoot:544,
                    BackwoodsBand:BackwoodsTrail.Surround,Cliff:rock);
            else profiles.CliffsOutsideCrop.Add((footX,footY,rock));
            var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new(left,top,width,height))
                {Profiles=profiles,ElevationEdits=survey,Reconstruction=Reconstruction.Game};
            return new Scene(frame).Terrain!;
        }
        var full=Backwoods(160);
        var clipped=Backwoods(112);
        const int sample=(184-96)*112+(244-208);
        check(full.FittedRockColumns>0 && clipped.FittedRockColumns==full.FittedRockColumns &&
            full.Corners(sample)==clipped.Corners(sample),
            "the native Backwoods upper return keeps its rock relief when the foot is below the viewport");

        var patch=new CliffReliefField(16,80,(x,_)=>x<6?(0xff504037,false):(0xffd7a648,false),new(){0xffd7a648});
        var turn=new NativeCliffTurn(NativeCliffTurn.FourCornersSouth,patch);
        check(turn.Height(576,780)>25 && turn.Height(584,780)==0 && turn.Height(591,780)==0 &&
            turn.Height(576,816)==0,
            "the Four Corners stone turns into the low turf at the painted boundary");
    }

    static void CheckTownMeshes(Action<bool,string> check)
    {
        const int width=32,top=512,left=1072,height=96;
        var site=new TownCliffCourses.Band(left,left+width,top,top+height,0,36);
        // Change the actual turf and transparent foot pixels while keeping
        // the landing levels, IDs and guides identical.
        const uint grass=0xff008800,stone=0xff406080;
        Terrain.CliffCourseMesh Build(int lip,int toe,int baseId=542)
        {
            uint Ink(int id,int x,int y)=>id switch
            {
                467=>y<lip?grass:stone,
                542=>y<toe?stone:0,
                _=>stone
            };
            return new(site,new[]{-1,-1,467,467,492,492,517,517,baseId,542,-1,-1},Ink,new(){grass});
        }
        var mesh=Build(2,15);
        var higherLip=Build(8,15);
        var shorterToe=Build(2,6);
        var unknown=Build(2,15,541);
        check(mesh.Owns(left) && !unknown.Owns(left) && unknown.Owns(left+16) &&
            !mesh.Owns(left-1) && !mesh.Owns(left+width),
            "only the matching crest, body and base frames register a Town wall");
        check(mesh.Cell(left+8,top+20).Center<higherLip.Cell(left+8,top+20).Center &&
            mesh.Cell(left+8,top+72).Center>0 && shorterToe.Cell(left+8,top+72).Center==0,
            "turf and alpha on the sprites independently set the physical crest and toe");
        bool continuous=true;
        for(int y=top;y<top+height;y++)
        for(int x=left;x<left+width;x++)
        {
            var cell=mesh.Cell(x,y);
            continuous&=cell.A-cell.D<=1.001f && cell.B-cell.C<=1.001f &&
                (x==left || mesh.Cell(x-1,y).B==cell.A && mesh.Cell(x-1,y).C==cell.D);
        }
        check(continuous,"adjacent Town sprite sections share their vertices without folding at the foot");

        Scene SceneAt(int start,int h,ElevationEdits? guides=null)
        {
            var profiles=new SpriteProfiles(width,h);
            profiles.TownMeshes.Add(mesh);
            var frame=new Frame(width,h,new byte[width*h*3],new int[width*h],
                new[]{new Sprite(Kind.Ground,0,0,width,h)},Array.Empty<Vector2>(),
                Tiles:new TileInfo[width*h/256],Area:new(left,start,width,h))
                {Profiles=profiles,Reconstruction=Reconstruction.Game,ElevationEdits=guides};
            return new Scene(frame);
        }
        var pen=new TerrainLineBuilder();
        pen.Wall(new[]{(left,top+6),(left+width,top+6)},new[]{(left,top+52),(left+width,top+52)});
        pen.Edge((left,top+6),(left,top+52));
        pen.Edge((left+width,top+6),(left+width,top+52));
        var draft=pen.Finish();
        var whole=SceneAt(top,height);
        var outlined=SceneAt(top,height,draft);
        var crop=SceneAt(top+32,32,draft);
        static bool Same(Terrain a,int i,Terrain b,int j)=>a.Height(i)==b.Height(j) &&
            a.IsFace(i)==b.IsFace(j) && a.HasCorners(i)==b.HasCorners(j) &&
            (!a.HasCorners(i) || a.Corners(i)==b.Corners(j));
        check(new CliffNetwork(draft).Faces().Any() && !outlined.Terrain!.HasElevationEdits &&
            whole.Blockers.Any(z=>z>0) && whole.Blockers.SequenceEqual(outlined.Blockers) &&
            Enumerable.Range(0,width*height).All(i=>Same(whole.Terrain!,i,outlined.Terrain,i)),
            "moving a guide across the registered face leaves its mesh and shadow blockers unchanged");
        check(Enumerable.Range(0,width*32).All(i=>Same(whole.Terrain!,i+32*width,crop.Terrain!,i))
            && crop.Terrain!.IsFace(16*width+12),
            "the stair wall keeps full depth when both end sprites are off camera");

        var west=TownApproaches.West;
        int n=(west.Right-west.Left)/16;
        var edge=Enumerable.Repeat(-1,n*(west.Bottom-west.Top)/16).ToArray();
        int capRow=58*16-west.Top;
        edge[capRow/16*n]=413;
        edge[capRow/16*n+1]=438;
        for(int row=59;row<=66;row++)edge[(row-west.Top/16)*n+1]=row%2==1?394:419;
        uint Turf(int id,int x,int y)=>id is 394 or 419?
            x<9?grass:x<15?stone:0:y>=6?grass:0;
        var entrance=new Terrain.CliffCourseMesh(west,edge,Turf,new(){grass});
        check(Enumerable.Range(0,west.Right).All(x=>entrance.Cell(x,880).Center==0) &&
            entrance.Cell(12,948).Center==TownTerraces.Terrace &&
            entrance.Cell(27,948).Center is >0 and <TownTerraces.Terrace &&
            entrance.Cell(38,948).Center==0,
            "the west road stays below the rear turf and the side turns through the painted rim");
        check(new CliffArt(295,320,448,370).Known && new CliffArt(468,320,519,544).Known &&
            new CliffArt(342,367,346,371).Known && new CliffArt(467,492,346,399).Known &&
            !new CliffArt(468,320,518,544).Known && !new CliffArt(467,492,517,399).Known,
            "the Town stair and road accept their mixed stone stacks only with the matching foot");

        var spur=TownApproaches.NorthSpur;
        int[] frames=Enumerable.Repeat(-1,60).ToArray();
        int[][] tops={new[]{491,492,315,316},new[]{516,517,340,341},new[]{541,542,365,366}};
        for(int y=0;y<3;y++)tops[y].CopyTo(frames,6*y);
        frames[3*6+3]=416;
        frames[8*6+3]=541;
        frames[8*6+4]=539;
        frames[9*6+5]=540;
        int AboveMap(int x,int y)=>frames[y*6+x-spur.Left/16];
        check(TownApproaches.SpurSite(AboveMap) &&
            !TownApproaches.SpurSite((x,y)=>(x,y)==(102,1)?-1:AboveMap(x,y)),
            "Town northeast requires the original three exposed stacks and the east turn");
        var spurMesh=new Terrain.CliffCourseMesh(spur,frames,(_,_,_)=>stone,new());
        check(Enumerable.Range(1616,48).All(x=>spurMesh.Owns(x) && spurMesh.Cell(x,0).Center>90 &&
            spurMesh.Cell(x,24).Center is >65 and <82 && spurMesh.Cell(x,49).A==TownTerraces.Terrace),
            "Town northeast rises from the upper plaza to the cut-off cliff at the map edge");
        check(Enumerable.Range(0,48).All(y=>spurMesh.Cell(1663,y).B==spurMesh.Cell(1664,y).A &&
            spurMesh.Cell(1663,y).C==spurMesh.Cell(1664,y).D) &&
            spurMesh.Cell(1663,49).B>TownTerraces.Terrace,
            "the last toe shares its outer vertices with the rising 366 return");
        var interior=new Terrain.CliffCourseMesh(spur with {Top=16,Bottom=176},frames,(_,_,_)=>stone,new());
        check(!interior.Owns(1636),
            "a camera cut inside Town cannot turn an incomplete sprite stack into a north wall");

        var rear=TownApproaches.Southeast;
        int cols=(rear.Right-rear.Left)/16;
        var tiles=Enumerable.Repeat(-1,cols*(rear.Bottom-rear.Top)/16).ToArray();
        tiles[cols+4]=439;
        tiles[cols+5]=413;
        uint Back(int id,int x,int y)=>y<6 || id==439 && x<4?0:grass;
        var corner=new Terrain.CliffCourseMesh(rear,tiles,Back,new(){grass});
        check(corner.Cell(rear.Left+66,rear.Top+30).Center==0 &&
            corner.Cell(rear.Left+71,rear.Top+30).Center==TownTerraces.Terrace &&
            corner.Cell(rear.Left+87,rear.Top+20).Center==0 &&
            corner.Cell(rear.Left+87,rear.Bottom-1).Center==TownTerraces.Terrace,
            "southeast turf rises only behind the opaque 439 turn and the adjacent 413 back lip");
        var ink=new SpriteProfiles(width,height);
        ink.TownMeshes.Add(corner);
        var map=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
            Tiles:new TileInfo[width*height/256],Area:new(rear.Left+64,rear.Top,width,height))
            {Profiles=ink,Reconstruction=Reconstruction.Game};
        var foreground=new Scene(map);
        var rock=Survey.Prepare(foreground);
        check(foreground.Terrain!.FarmBack(22*width+21) && foreground.Height[23*width+21]==TownTerraces.Terrace &&
            foreground.Terrain.FloorAt(31*width+21)==0 && foreground.FootSupport(21,30)==0 &&
            rock.Walls.Any(w=>w.Contact.A.Y==w.Contact.D.Y && w.Contact.D.Z-w.Contact.A.Z==TownTerraces.Terrace &&
                w.Count>1 && rock.Ground[w.Start].A==w.Contact.A && rock.Ground[w.Start+w.Count-1].D==w.Contact.D),
            "the Town back lip has a vertical stone panel with a separate walkable floor under the turf");
        check(Enumerable.Range(TownRiverCliff.PathLeft,TownRiverCliff.PathRight-TownRiverCliff.PathLeft)
            .All(x=>Enumerable.Range(0,TownRiverCliff.WeirBottom).All(y=>TownRiverCliff.Height(x,y)==0)),
            "the north passage remains at the lower landing all the way to the map border");
    }

    static void CheckTownCliffs(Action<bool,string> check)
    {
        var course=CliffArt.ShortCourse(542,492,448);
        check(course is { Short:true, Crest:-1, Known:true } &&
            CliffArt.ShortCourse(543,493,518) is { Short:true, Crest:-1, Known:true } &&
            CliffArt.ShortCourse(543,492,448)==null,
            "Town short courses require the original rock frames and no invented crest");

        const int width=48,left=672;
        Terrain Build(int top,int height)
        {
            var profiles=new SpriteProfiles(width,height);
            foreach(var band in new[]{TownCliffCourses.NorthUpper,TownCliffCourses.NorthLower})
            {
                int span=band.Right-band.Left;
                profiles.TownCliffs.Add((band,
                    new CliffReliefField(span,band.Bottom-band.Top,(x,y)=>
                        (x%9<=3?0xff514639:0xff384843,false),new()),
                    Enumerable.Repeat(542,span/16).ToArray()));
            }
            var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
                Tiles:new TileInfo[width*height/256],Area:new(left,top,width,height)){Profiles=profiles};
            return new Scene(frame).Terrain!;
        }
        var wide=Build(0,160);
        var cut=Build(16,128);
        const int x=12,row=25;
        check(wide.IsFace(row*width+x) && wide.Corners(row*width+x)==cut.Corners((row-16)*width+x) &&
            wide.Level(x,56)==54 && wide.Level(x,76)==54 && wide.Level(x,148)==0 &&
            wide.Corners(102*width+x).B==wide.Corners(102*width+x+1).A,
            "both Town walls remain joined and the lane stays at Z54 when the crest leaves the crop");

        var ridge=TownCliffCourses.Ridge;
        int spanWidth=ridge.Right-ridge.Left;
        var model=new CliffProfile(new CliffArt(467,492,517,542),Quarry);
        var relief=new CliffReliefField(spanWidth,ridge.Bottom,(_,_)=>default,new());
        Terrain Ridge(int start,int h,ElevationEdits? guides=null)
        {
            var art=new SpriteProfiles(width,h){TownRidge=Enumerable.Repeat(model,spanWidth/16).ToArray()};
            art.TownCliffs.Add((ridge,relief,Enumerable.Repeat(8,spanWidth/16).ToArray()));
            var cells=new TileInfo[width*h/256];
            var frame=new Frame(width,h,Array.Empty<byte>(),new int[width*h],new[]{new Sprite(Kind.Ground,0,0,width,h)},
                Array.Empty<Vector2>(),Tiles:cells,Area:new(left,start,width,h)){Profiles=art,Reconstruction=Reconstruction.Game,ElevationEdits=guides};
            return new Terrain(frame,cells);
        }
        var ridgeWide=Ridge(0,208);
        var ridgeCut=Ridge(64,64);
        check(ridgeWide.Height(24)==108 && ridgeWide.Height(147*width+24)==54 &&
            ridgeWide.Height(142*width+25)>54 && ridgeWide.Height(142*width+22)==54 &&
            Enumerable.Range(0,64*width).All(i=>ridgeWide.Height(64*width+i)==ridgeCut.Height(i)),
            "Town's northern stones sit on the plaza even when the crop contains neither landing");
        var cap=new TerrainLineBuilder();
        cap.Wall(new[]{(left,2),(left+32,2)},new[]{(left,31),(left+32,31)});
        cap.Edge((left,2),(left,31));
        cap.Edge((left+32,2),(left+32,31));
        var outline=cap.Finish();
        var covered=Ridge(0,208,outline);
        check(new CliffNetwork(outline).Faces().Any() && !covered.HasElevationEdits &&
            Enumerable.Range(0,208*width).All(i=>ridgeWide.Height(i)==covered.Height(i) && ridgeWide.IsFace(i)==covered.IsFace(i)),
            "a guide on the masked northern turn leaves the solid cap intact to the map border");
        var bend=CliffBand.Measure(new CliffNetwork.Face(
            new Vector2[]{new(75,112),new(1024,112)},new Vector2[]{new(75,183),new(1024,183)},
            new Vector2[]{new(75,112),new(75,183)},new Vector2[]{new(1024,112),new(1024,183)},
            new Vector2[]{new(75,112),new(75,2)},new Vector2[]{new(1024,112),new(1024,32),new(1042,14),new(1042,2)},
            new(),Array.Empty<Vector2[]>()));
        check(bend!=null && bend.Top(1030)==112 && bend.ReturnTouches(1030,0,80) &&
            !bend.ReturnTouches(1030,50,80) && !bend.ReturnTouches(950,0,80),
            "Town's bent return uses the enclosed shelf instead of projecting the last wall past its end");
        int Turn(int x,int y)=>x==5 && y==0?370:x!=4?-1:y switch {
            0=>369,1=>419,2=>394,3=>444,4=>469,5=>494,6=>519,7=>544,_=>-1
        };
        check(TownTerraces.JoinedReturn(Turn,4,0) &&
            !TownTerraces.JoinedReturn((x,y)=>y==5?-1:Turn(x,y),4,0),
            "a continuous side strip and the lower corner identify a single Town terrace");

        int EastRock(int x,int y)=>(x,y) switch
        {
            (104,5)=>466,(104,8)=>541,(106,9)=>540,(107,9)=>366,(107,13)=>445,(107,16)=>541,
            (111,14)=>447,(111,15)=>448,(114,16)=>542,(101,23)=>541,(101,36)=>464,(105,40)=>544,(108,40)=>541,
            (117,15)=>470,
            _ when y is >=13 and <=16 && x>=115 && x-115<=y-13=>470+25*(y-13)+x-115,
            _=>-1
        };
        check(TownCliffCourses.EastSite(EastRock) &&
            !TownCliffCourses.EastSite((x,y)=>(x,y)==(117,15)?522:EastRock(x,y)) &&
            !TownCliffCourses.EastSite((x,y)=>(x,y)==(108,40)?-1:EastRock(x,y)),
            "Town's east bank requires the native taper substitution and lower wall");

        var bank=TownCliffCourses.EastBank;
        var field=new CliffReliefField(bank.Right-bank.Left,bank.Bottom-bank.Top,(_,_)=>default,new());
        Terrain East(int x,int y,int w,int h)
        {
            var art=new SpriteProfiles(w,h);
            art.TownCliffs.Add((bank,field,Array.Empty<int>()));
            var tiles=new TileInfo[w*h/256];
            var frame=new Frame(w,h,Array.Empty<byte>(),new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(x,y,w,h)){Profiles=art,Reconstruction=Reconstruction.Game};
            return new Terrain(frame,tiles);
        }
        var east=East(1568,48,464,624);
        const int eastWidth=464;
        float H(int col,int line)=>east.Height((line-48)*eastWidth+col-1568);
        var detail=East(1824,224,128,128);
        check(H(1572,224)==0 && H(1768,288)==54 && H(1768,168)==108 && H(1776,168)==108 &&
            H(1908,184)==54 && H(1808,661)==0 && H(1808,608) is >40 and <45,
            "the connected Town hillside retains the river path, the lower pasture and the higher ridge");
        check(Enumerable.Range(TownTerraces.EastStairLeft,TownTerraces.EastStairRight-TownTerraces.EastStairLeft)
                .All(col=>east.Height((641-48)*eastWidth+col-1568)==0) && H(1768,641)>0,
            "the east stone shoulders stop clear of the lower staircase landing");
        check(Enumerable.Range(1824,128).All(col=>Enumerable.Range(224,128).All(line=>
            H(col,line)==detail.Height((line-224)*128+col-1824))) && H(1868,238)>54 && H(1868,277)==54,
            "the Town taper meets the same lower turf when its crest or upper landing is outside the camera");

        int RailRock(int x,int y)=>(x,y) switch
        {
            (126,72)=>441,(126,73)=>466,(126,77)=>391,(126,79)=>441,
            (126,83)=>541,(128,83)=>546,(129,83)=>547,_=>-1
        };
        check(TownRailShelf.Native(RailRock) &&
            !TownRailShelf.Native((x,y)=>(x,y)==(126,77)?416:RailRock(x,y)),
            "the Town rail shelf needs the native upper cheek and stone foot");
        var rail=TownRailShelf.Band;
        var railInk=new CliffReliefField(rail.Right-rail.Left,rail.Bottom-rail.Top,(_,_)=>default,new());
        Terrain Rail(int x,int y,int w,int h,ElevationEdits? guides=null)
        {
            var art=new SpriteProfiles(w,h){NativeTownTerrain=true};
            art.TownCliffs.Add((rail,railInk,Array.Empty<int>()));
            var tiles=new TileInfo[w*h/256];
            return new Terrain(new Frame(w,h,Array.Empty<byte>(),new int[w*h], new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(x,y,w,h)){
                Profiles=art,Reconstruction=Reconstruction.Game,ElevationEdits=guides},tiles);
        }
        var pen=new TerrainLineBuilder();
        pen.Rim((2054,1131),(2079,1130));
        pen.Wall(new[]{(2032,1284),(2079,1313)},new[]{(2032,1331),(2079,1338)});
        pen.Edge((2032,1284),(2032,1331));
        pen.Edge((2079,1313),(2079,1338));
        var drawing=pen.Finish();
        check(new CliffNetwork(drawing).Faces().Any(),"the rail test includes a closed outline");
        var wideRail=Rail(1984,960,96,416,drawing);
        var detailRail=Rail(2016,928,64,448,drawing);
        var referenceRail=Rail(1984,960,96,416);
        float RailHeight(int x,int y)=>wideRail.Height((y-960)*96+x-1984);
        check(RailHeight(2023,1008)==0 && RailHeight(2073,1128)==54 && RailHeight(2073,1160)==54 &&
            RailHeight(2008,1216)==0 && RailHeight(2064,1325)>0 && RailHeight(2064,1350)==0 &&
            detailRail.Height((934-928)*64+6)==0 &&
            Enumerable.Range(2016,64).All(col=>Enumerable.Range(960,416).All(y=>
                RailHeight(col,y)==detailRail.Height((y-928)*64+col-2016) &&
                RailHeight(col,y)==referenceRail.Height((y-960)*96+col-1984))),
            "the rail model keeps the same ledge and flat path under a shifted guide and a clipped view");

        Terrain Turf(bool complete)
        {
            const int w=64,h=160;
            var art=new SpriteProfiles(w,h);
            var tiles=new TileInfo[w*h/256];
            tiles[7*4+1]=new(false,CliffFoot:542,Cliff:model);
            art.RegisterCliff(1,7,model);
            if(complete)art.TownCliffs.Add((rail,railInk,Array.Empty<int>()));
            return new Terrain(new Frame(w,h,Array.Empty<byte>(),new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(1984,1216,w,h)){
                Profiles=art,Reconstruction=Reconstruction.Game,
                TurfHeights=Enumerable.Repeat((byte)32,(w+1)*(h+1)).ToArray()},tiles);
        }
        var stamp=Turf(false);
        var shelf=Turf(true);
        check(Enumerable.Range(0,160).Any(y=>stamp.CapJoint(y*64+24,y*64+25)) &&
            Enumerable.Range(0,160).All(y=>shelf.Height(y*64+24)==2 && !shelf.CapJoint(y*64+24,y*64+25)),
            "the complete Town shelf clears the old turf cap instead of lifting the field back onto the stone");

        int Weir(int x,int y)=>(x,y) switch
        {
            (87,1)=>469,(87,4)=>544,(91,3)=>516,(91,4)=>541,(92,1)=>467,(92,3)=>517,
            (97,1)=>446,(97,3)=>517,(98,4)=>543,_=>-1
        };
        int Mixed(int x,int y)=>(x,y) switch
        {
            (93,1)=>448,(93,2)=>464,(94,2)=>465,(95,3)=>482,(96,3)=>483,(96,1)=>451,_=>-1
        };
        check(TownRiverCliff.Native(Weir,Mixed,(x,y)=>(x,y) is (93,1) or (95,3)) &&
            !TownRiverCliff.Native(Weir,Mixed,(_,_)=>false),
            "the Town river model needs the native rock shoulders, mixed stone and flowing atlas");
        Terrain River(int top,int h)
        {
            const int w=160,x=1440;
            var data=new TileInfo[w*h/256];
            var owners=new int[w*h];
            for(int y=0;y<h;y+=16)
            for(int u=0;u<w;u+=16)
                data[(y/16)*(w/16)+u/16]=new(u is >=48 and <112);
            for(int y=0;y<h;y++)
            for(int u=48;u<112;u++)
                if(y+top<28 || y+top>=82)owners[y*w+u]=1;
            var profile=new SpriteProfiles(w,h){TownRiverInk=new(208,96)};
            var frame=new Frame(w,h,Array.Empty<byte>(),owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
                    new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:data,Area:new(x,top,w,h))
                {Profiles=profile,Reconstruction=Reconstruction.Game};
            return new Terrain(frame,data);
        }
        CheckFallingWater(check);
        var wholeRiver=River(0,112);
        var clippedRiver=River(32,80);
        const int riverCol=80,riverWidth=160;
        check(wholeRiver.Visible(8*riverWidth+riverCol) && wholeRiver.Height(8*riverWidth+riverCol)==46 &&
            wholeRiver.Visible(90*riverWidth+riverCol) && wholeRiver.Height(90*riverWidth+riverCol)==-8 &&
            Enumerable.Range(32,50).All(row=>wholeRiver.IsFace(row*riverWidth+riverCol) &&
                !wholeRiver.Visible(row*riverWidth+riverCol) &&
                wholeRiver.Height(row*riverWidth+riverCol)==clippedRiver.Height((row-32)*riverWidth+riverCol)),
            "separate upper and lower pools meet the same native waterfall face across camera windows");
    }

    static void CheckFallingWater(Action<bool,string> check)
    {
        const int w=RiverFall.Width,h=128,row=48,x=48;
        var area=new MapWindow(RiverFall.Left,0,w,h);
        var frames=Enumerable.Range(0,RiverFall.FrameCount).Select(_=>new uint[w*RiverFall.Height]).ToArray();
        for(int k=0;k<frames.Length;k++)frames[k][row*w+x]=0xff704010u+(uint)k;
        // A cutout changes frame, the outer shoulder never does.
        frames[0][16*w+22]=0xff404040u;
        frames[1][16*w+73]=0xff404040u;
        var fall=new RiverFall(area,frames);
        check(fall.ExposedBank(76,16) && !fall.ExposedBank(52,16) && !fall.ExposedBank(73,16) &&
            !RiverFall.SurfaceInk(0x2c282723u) && RiverFall.SurfaceInk(0xe0ae8e54u),
            "animated coverage leaves dry stone outside the spill and weak foam carries colour only");
        var course=RiverFall.Stream;
        var streamFrames=Enumerable.Range(0,course.Frames)
            .Select(k=>Enumerable.Repeat(0xff004000u+(uint)k,course.Width*course.Height).ToArray()).ToArray();
        var stream=new RiverFall(new(16,16,96,112),streamFrames,32,48,course);
        check(stream.Phase(.8)==0 && stream.Covers(79,111) && !stream.Covers(80,111) &&
            stream.Sample(79,111,7,out var spray,out var contact,out _) && spray==0xff004007u &&
            contact.Z==Terrain.DefaultWater && stream.Point(32,0).Z==SpriteTile.Rise+Terrain.DefaultWater &&
            Enumerable.Range(0,course.Height).All(y=>{
                var p=stream.Point(32,y);
                return Math.Abs(p.Y-p.Z-y-32)<.001f && p.Y<=stream.Point(32,y+1).Y;
            }),"the eight-frame stream has its own crop, spill height and continuous projected curtain");
        int Boards(int x,int y)=>(x,y) switch {(1,0)=>779,(2,0)=>780,(0,1)=>809,(0,2)=>860,_=>-1};
        check(Terrain.PathLanding(558,0,0,Boards) && Terrain.PathLanding(630,0,0,(u,v)=>u==0?Boards(u,v):-1) &&
            !Terrain.PathLanding(630,0,0,(u,v)=>u+v==1?Boards(u,v):-1) && !Terrain.PathLanding(1246,0,0,Boards),
            "end boards pin dry landings in both orientations and leave water and stray boards alone");
        int Exit(int x,int y)=>(x,y) switch {(-1,0)=>782,(-2,0)=>781,(0,-1)=>885,(0,-2)=>834,_=>-1};
        check(new[]{654,682,630,607,705}.All(back=>
            Terrain.PathLanding(back,0,-1,Boards) && Terrain.PathLanding(back,-1,0,Boards) &&
            Terrain.PathLanding(back,1,0,Exit) && Terrain.PathLanding(back,0,1,Exit)) &&
            !Terrain.PathLanding(654,2,1,Boards) && !Terrain.PathLanding(654,0,2,Exit) &&
            !Terrain.PathLanding(-1,0,0,Exit),"plank shoulders follow the span in four directions without claiming the channel");
        var world=new WorldGeometry{Fall=fall};
        var tiles=Enumerable.Range(0,w*h/256).Select(i=>new TileInfo(i/(w/16)>=5)).ToArray();
        var owners=Enumerable.Range(0,w*h).Select(i=>i/w>=80?1:0).ToArray();
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},Array.Empty<System.Numerics.Vector2>(),
            Tiles:tiles,Area:area){Reconstruction=Reconstruction.Game,World=world});
        check(fall.Phase(0)==0 && fall.Phase(.1)==1 && fall.Phase(1.61)==16 && fall.Phase(1.71)==0 &&
            fall.Point(x,48).Y==80 && fall.Point(x,88).Z==Terrain.DefaultWater &&
            Enumerable.Range(0,112).All(y=>Math.Abs(fall.Point(x,y).Y-fall.Point(x,y).Z-y)<.0001f),
            "the animated Town stencil preserves sprite rows and spills eight pixels past the toe");
        check(fall.Panels.Length>4 && fall.Panels.Skip(1).SkipLast(2).All(strip=>
            strip.C.Z<=strip.A.Z && strip.C.Y>=strip.A.Y &&
            Math.Abs(fall.Point(0,strip.Start+.5f).Z-(strip.A.Z+strip.C.Z)/2)<.0001f &&
            fall.FlowNormal(strip.Start+.5f).Y>fall.FlowNormal(strip.Start-.5f).Y),
            "the curved waterfall lip turns gradually and lighting samples the same plane as each orbit strip");
        var rings=default(CursorRipples.Field).WithImpact(scene,1.32);
        check(rings.Active && Enumerable.Range(91,24).Any(y=>Math.Abs(rings.Lift(scene,new(x,y-8,-8)))>.01f) &&
            rings.Lift(scene,new(x,94,0))==0 && !scene.Water!.Cursor.Update(scene,null,1.33).Active,
            "falling water pushes the pool without starting a mouse stroke or moving another water level");
        var light=new Lighting(scene);
        var receiver=light.Snapshot(45,50,Sky.Review,.21f,Options.Default).Data[row*w+x];
        var next=light.Snapshot(45,50,Sky.Review,.31f,Options.Default).Data[row*w+x];
        check(Math.Abs(receiver.Position.Z-31.5f)<.01f && receiver.Glow.W==(frames[2][row*w+x]&0xffffff) &&
            next.Glow.W==(frames[3][row*w+x]&0xffffff) && next.Position==receiver.Position,
            "the shared GPU inputs advance native animation independently of the solid ledge behind it");
        var lens=new OrbitLens(w,h,new(48,64,0),new(48,64),1);
        var pixels=new uint[w*h];
        var camera=new Survey(w,h,new(0,30),false,pixels,lens:lens,calibration:Reconstruction.Game,
            channel:DisplayMode.Original){AnimationTime=.21};
        camera.Draw(scene);
        check(pixels[row*w+x]==frames[2][row*w+x] && Math.Abs(camera.SurfaceAt(x,row)!.Value.Z-31.5f)<.01f &&
            Math.Abs(camera.SurfaceAt(x-1,row)!.Value.Z)<.01f && scene.Pick(x,row).Point.Z==31.5f,
            "the animated fall and its transparent neighbour pick separate surfaces");
        var hidden=new Survey(w,h,new(0,30),false,pixels,lens:lens,calibration:Reconstruction.Game)
            {WaterMode=WaterView.Hidden};
        hidden.Draw(scene);
        check(Math.Abs(hidden.SurfaceAt(x,row)!.Value.Z)<.01f && scene.Water!.Bed.Height(94*w+x)<-8,
            "hiding the waterfall exposes the backing and the submerged bed remains below the pool");
    }

    static void CheckFlowerCliffs(Action<bool,string> check)
    {
        int NorthStone(int above)=>above==2?467:above==1?490:-1;
        check(FlowerDanceCliffs.NorthCourse(52,17,542,NorthStone) is {Short:true,Known:true} &&
            FlowerDanceCliffs.NorthCourse(52,17,543,NorthStone)==null &&
            FlowerDanceCliffs.NorthCourse(52,18,542,NorthStone)==null,
            "native Flower Dance cap and foot make a short course only at the authenticated rim");

        var cove=new FlowerDanceCliffs.Cove((x,y)=>0xff5175a0,new());
        Terrain Build(int top,int height)
        {
            const int width=192,left=FlowerDanceCliffs.CoveLeft;
            var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
                Tiles:new TileInfo[width*height/256],Area:new(left,top,width,height))
                {Profiles=new SpriteProfiles(width,height){FlowerDanceCove=cove}};
            return new Scene(frame).Terrain!;
        }
        const int x=84,width=192,row=424;
        var full=Build(288,256);
        var cut=Build(400,96);
        check(full.IsFace((row-288)*width+x) && cut.IsFace((row-400)*width+x) &&
            full.Corners((row-288)*width+x)==cut.Corners((row-400)*width+x) &&
            full.Corners((row-288)*width+x).A>full.Corners((row-288)*width+x).D &&
            full.Height((500-288)*width+x)==0,
            "the cove fits a continuous face and remains seated at the same toe in clipped native views");
    }

    static void FarmCourses(CliffProfile rock,Action<bool,string> check)
    {
        const int w=64,h=160;
        int rise=Reconstruction.Game.CliffRise;
        var tiles=new TileInfo[w*h/256];
        var profiles=new SpriteProfiles(w,h);
        for(int x=1;x<=2;x++)
        {
            tiles[7*4+x]=new(false,CliffFoot:542,Cliff:rock);
            profiles.RegisterCliff(x,7,rock);
        }
        var frame=new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(144,0,w,h),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,Profiles=profiles,NativeFarmCourses=true};
        var review=frame with {TerrainOnly=true,ElevationEdits=StandardFarmLines.Initial.Value};
        var live=new Scene(frame);
        var rebuilt=new Scene(review);
        var bare=new Terrain(review with {ElevationEdits=ElevationEdits.Empty},tiles);
        var preview=bare.WithEdits(review);
        var yard=new Terrain(frame with {FarmCliffs=false,NativeFarmCourses=false},tiles);
        ElevationEdits Shift(int up,int down)
        {
            var pen=new TerrainLineBuilder();
            pen.Wall(new[]{(160,70+up),(192,70+up)},new[]{(160,124+down),(192,124+down)});
            pen.Edge((160,70+up),(160,124+down));
            pen.Edge((192,70+up),(192,124+down));
            return pen.Finish();
        }
        var tight=Shift(6,-6);
        var loose=Shift(-4,5);
        check(new CliffNetwork(tight).Faces().Any() && new CliffNetwork(loose).Faces().Any(),
            "both shifted test guides enclose a wall");
        var stock=frame with {FarmCliffs=false,NativeFarmCourses=false};
        var original=new Scene(stock);
        var shifted=new Scene(stock with {ElevationEdits=tight});
        var expanded=new Scene(stock with {ElevationEdits=loose});
        bool SameModel(Scene a,Scene b)=>a.Height.SequenceEqual(b.Height) && a.Normal.SequenceEqual(b.Normal) &&
            a.SurfaceNormal.SequenceEqual(b.SurfaceNormal) && a.Blockers.SequenceEqual(b.Blockers);
        check(SameModel(original,shifted) && SameModel(original,expanded),
            "rough Crests and Bases leave sprite geometry, material normals and shadow blockers unchanged");
        var farmIn=new Scene(review with {ElevationEdits=tight});
        var farmOut=new Scene(review with {ElevationEdits=loose});
        check(farmIn.Terrain!.FittedRockColumns==32 && farmOut.Terrain!.FittedRockColumns==32 &&
            Enumerable.Range(62,69).All(y=>Enumerable.Range(17,30).All(x=>{
                int i=y*w+x;
                return farmIn.Height[i]==farmOut.Height[i] && farmIn.SurfaceNormal[i]==farmOut.SurfaceNormal[i] &&
                    farmIn.Normal[i]==farmOut.Normal[i] && farmIn.Blockers[i]==farmOut.Blockers[i];
            })), "moving Farm guides across the turf and loose stones never clips the fitted rock or its lighting");
        var stack=Enumerable.Repeat(new TileInfo(false,Walkable:true),3*12).ToArray();
        for(int y=1;y<11;y++)
        for(int x=0;x<3;x++)
            if(y is not (5 or 6))stack[y*3+x]=y is 4 or 10?new(false,CliffFoot:542,Cliff:rock):new(false);
        var terraces=WalkLevels.Solve(stack,3,rise);
        check(terraces!=null && terraces[1]==2*rise && terraces[15]==rise && terraces[20]==rise && terraces[33]==0,
            "two registered courses share a single level walking surface between their landings");
        stack[7*3]=stack[7*3+1]=stack[7*3+2]=new(true);
        terraces=WalkLevels.Solve(stack,3,rise);
        check(terraces!=null && terraces[1]==rise && terraces[15]==0 && terraces[33]<0,
            "a wet break prevents an unrelated rock face lifting the upper terrace");
        check(Enumerable.Range(0,w*h).All(i=>live.Height[i]==rebuilt.Height[i] && live.Height[i]==preview.Height(i)) &&
            !bare.HasElevationEdits && preview.Height(20)==rise && preview.Height(130*w+20)==0 &&
            preview.AuthoredRise(24,93)==rise,
            "game, the terrain editor and live edits use the same mesh rise without changing the stored Farm drawing");
        check(Enumerable.Range(64,64).All(y=>Enumerable.Range(18,28).All(x=>
            preview.Height(y*w+x)==yard.Height(y*w+x))) &&
            preview.Height(126*w+25)>0 && preview.Height(126*w+22)==0,
            "the full rock profile wins over the drawn wall from the turf to loose stones below the Base");
        check(new[]{16,32,48}.All(x=>Enumerable.Range(70,46).All(y=>{
            var a=preview.Corners(y*w+x-1);
            var b=preview.Corners(y*w+x);
            return a.B==b.A && a.C==b.D;
        })), "Farm stone shares both edge vertices with the next stack and with missing-art infill");
        var seasonal=frame with {ElevationEdits=ElevationFiles.Seed(new("maps/farm"),"spring")};
        var loaded=new Terrain(seasonal,tiles);
        check(seasonal.ElevationEdits!.NativeGuides.Length>0 && loaded.FittedRockColumns==32 &&
            Enumerable.Range(0,w*h).All(i=>loaded.Height(i)==preview.Height(i)),
            "a bundled seasonal survey loads the same Farm rock mesh as the terrain editor");
        // Include an adjoining measured stack so this crop uses the fitted course.
        const int caveWidth=128;
        var caveTiles=new TileInfo[caveWidth*h/256];
        caveTiles[7*8+2]=new(false,CliffFoot:542,Cliff:rock);
        var cave=new Scene(new Frame(caveWidth,h,new byte[3*caveWidth*h],new int[caveWidth*h],
            new[]{new Sprite(Kind.Ground,0,0,caveWidth,h)},Array.Empty<Vector2>(),
            Tiles:caveTiles,Area:new(480,0,caveWidth,h),FarmCliffs:true)
            {Reconstruction=Reconstruction.Game,NativeFarmCourses=true,TerrainOnly=true,
             ElevationEdits=StandardFarmLines.Initial.Value,Profiles=new SpriteProfiles(caveWidth,h)});
        var survey=new Survey(caveWidth,h,new Orbit(32,26),false,new uint[280*200],
            lens:new OrbitLens(280,200,new Vector3(72,117,22),new Vector2(140,100),8),
            mesh:new WorldMesh(),calibration:Reconstruction.Game,paint:false);
        survey.Draw(cave);
        int mouth=102*caveWidth+72;
        check(survey.Depth.All(float.IsFinite) && cave.Terrain!.PassageAt(mouth) &&
            cave.Height[mouth]==0 && !cave.Blocks(mouth,12,-1),
            "the stepped Farm cave ceiling closes in profile and lets light through the entrance below");
        var custom=frame with {NativeFarmCourses=false};
        check(!new Terrain(custom,tiles).HasElevationEdits && !StandardFarmLines.Native((x,y)=>543),
            "a custom Farm does not inherit stock terrace outlines from individual rock tiles");
        check(CliffArt.Match(541,new CliffArt(16,491,516,541).At,466)==new CliffArt(466,491,516,541) &&
            CliffArt.Match(544,new CliffArt(413,494,519,544).At,469)==new CliffArt(469,494,519,544) &&
            CliffArt.Match(1957,new CliffArt(259,1907,1932,1957).At,468)==new CliffArt(468,1907,1932,1957) &&
            CliffArt.Match(1958,new CliffArt(446,1908,1933,1958).At)==new CliffArt(446,1908,1933,1958) &&
            CliffArt.Match(541,new CliffArt(16,491,516,541).At)==null &&
            CliffArt.Match(541,new CliffArt(16,491,516,541).At,469)==null,
            "layered farm and island courses use the matching painted crest without treating collision trim as stone");
        check(new CliffArt(446,492,346,544).Known && new CliffArt(467,492,518,542).Known &&
            new CliffArt(1633,1658,1683,1708).Known && new CliffArt(468,1907,1932,1957).Known &&
            new CliffArt(-1,496,521,546).Known && !new CliffArt(-1,496,520,546).Known &&
            !new CliffArt(467,1907,1932,1957).Known,
            "Farm cave jambs, shrine, taper and Backwoods repairs require matching atlas sequences");
    }

    static void CheckCliffCrop(Action<bool,string> check)
    {
        const int w=32,h=112,bottom=64;
        var profile=new CliffProfile(new CliffArt(466,491,516,541,441),Ink);
        Terrain Fit(int origin)
        {
            var tiles=new TileInfo[w*h/256];
            tiles[((bottom-origin)/16-1)*2]=new(false,CliffFoot:541,Cliff:profile);
            var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new MapWindow(0,origin,w,h))
                {Profiles=new SpriteProfiles(w,h),TerraceRise=54,Reconstruction=Reconstruction.Game};
            return new Scene(frame).Terrain!;
        }
        var throughCap=Fit(0);
        var throughRock=Fit(16);
        check(throughCap.GradedCourse(20*w+4) && throughRock.GradedCourse(4*w+4) &&
            Enumerable.Range(16,48).All(y=>Enumerable.Range(0,16).All(x=>
                throughCap.Height(y*w+x)==throughRock.Height((y-16)*w+x))),
            "cropping through a painted cap or its rock keeps the same wall depth in the overlap");
    }

    static void CheckWetCliff(Action<bool,string> check)
    {
        const int w=96,h=96,left=16,toe=64,join=left+WetCliff.Width;
        int[] first={466,491,516,541},second={467,315,340,365},last={290,315,340,365};
        int Tile(int x,int y)=>x switch {0=>first[y],1=>second[y],_=>last[y]};
        bool Wet(int x,int y)=>x<0 || x==0 && y!=2 || x==1 && y!=3;
        check(WetCliff.Matches(Tile,Wet) &&
              !WetCliff.Matches((x,y)=>x==1 && y==3?541:Tile(x,y),Wet) &&
              !WetCliff.Matches(Tile,(_,_)=>false),
            "the coastal rock fit needs both wet courses, their dry continuation and the offshore water");
        uint Paint(int tile,int u,int v)=>first.Contains(tile) && u<5?0:0xff576771;
        var art=new SpriteProfiles(w,h);
        var cliff=new WetCliff(left,0,Paint);
        art.WetCliffs.Add(cliff);
        var tiles=new TileInfo[w*h/256];
        var coast=new ShoreTile?[tiles.Length];
        var bed=new ShoreTile(-8,Enumerable.Repeat(-8f,18*18).ToArray());
        for(int row=0;row<4;row++)
        for(int col=0;col<=2;col++)
            if(Wet(col-1,row))
            {
                int i=row*w/16+col;
                tiles[i]=new(true);
                coast[i]=bed;
            }
        tiles[(toe/16-1)*w/16+3]=new(false,CliffFoot:365);
        var owners=new int[w*h];
        for(int row=0;row<toe;row++)
        for(int col=0;col<join;col++)
            owners[row*w+col]=cliff.RockAt(col,row)?2:Wet(col/16-1,row/16)?1:0;
        var frame=new Frame(w,h,new byte[3*w*h],owners,new[]{
            new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,toe),
            new Sprite(Kind.Ridge,left,0,WetCliff.Width,toe)},Array.Empty<Vector2>(),Tiles:tiles){Profiles=art};
        frame.World.Coast=coast;
        var scene=new Scene(frame);
        int x=left+8,y=26;
        var land=scene.Terrain!;
        var p=scene.Pick(x,y).Point;
        check(land.WetCliffRock(y*w+x) && land.WetCliffRock(y*w+join-1) &&
              scene.Pick(left+1,y).Point.Z==-8 && p.Z>20 && scene.Pick(join,y).Point.Z>20,
            "both opaque rock columns follow the dry wall and leave the painted gap at sea height");
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,p),Survey.Prepare(scene));
        view.Draw(scene);
        check(view.SurfaceAt(x,y) is Vector3 rock && Vector3.Distance(rock,p)<.002f &&
              view.SurfaceAt(left+1,y) is Vector3 water && Math.Abs(water.Z+8)<.002f,
            "the aligned shore mesh gives picking and orbit the same rock and sea contacts");
    }

    static void CheckPaintedReturn(Action<bool,string> check)
    {
        const int w=64,h=144,start=16,foot=96,rise=54;
        uint Ink(int id,int x,int y)=>id<300 && y<3 || x>=8?0xff22cc33u:0xff686c6du;
        var grass=new HashSet<uint>{0xff22cc33};
        check(PaintedCliffReturn.Matches(366,316,341) && PaintedCliffReturn.Matches(369,319,344) &&
            !PaintedCliffReturn.Matches(366,319,344) &&
            PaintedCliffReturn.CoveredFoot(341,291,316) && !PaintedCliffReturn.CoveredFoot(341,294,316) &&
            PaintedCliffReturn.FindGrass(366,true,Ink,grass)==8 &&
            PaintedCliffReturn.FindGrass(369,true,Ink,grass)==null,
            "the painted return determines the shelf side from the matching course and connected turf colors");

        var tiles=new TileInfo[w*h/256];
        int footRow=foot/16-1;
        tiles[footRow*4]=new(false,CliffFoot:542);
        tiles[footRow*4+1]=new(false,CliffFoot:366);
        for(int y=0;y<h/16;y++)tiles[y*4+2]=new(false,NativeWalk:rise);
        var profiles=new SpriteProfiles(w,h);
        profiles.PaintedCliffReturns.Add(new(start,foot,true,8));
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles){Profiles=profiles,TerraceRise=rise,Reconstruction=Reconstruction.Game};
        var land=new Scene(frame).Terrain!;
        int i=(foot-30)*w+start;
        check(land.PaintedReturnCell(i) && land.Corners(i).A<35 &&
            land.Height(i+9)==rise && !land.IsFace(i+9) && land.Height(i+16)==rise &&
            land.Corners(i).B==land.Corners(i+1).A &&
            land.Corners(i).D==land.Corners(i+w).A &&
            land.Height(foot*w+start-1)==0,
            "the return welds the rock vertices and seats the painted turf on the neighboring shelf");
    }

    static void CheckCaveMouth(Action<bool,string> check)
    {
        const int width=80,height=160,left=16,foot=112,center=40,top=foot-64;
        uint ArchInk(int tile,int x,int y)=>tile==1659 && y>6 && x is >=2 and <=13?0u:0xff787878;
        var mouth=new CliffMouth(left,foot,ArchInk);
        check(!mouth.Opening(CliffMouth.Width/2,20) && mouth.Opening(CliffMouth.Width/2,29) &&
            mouth.Depth(CliffMouth.Width/2,20)==0 &&
            mouth.Depth(CliffMouth.Width/2,35)==CliffMouth.Recess &&
            mouth.Depth(CliffMouth.Width/2-8,35)==0,
            "the native alpha defines the lintel, recessed center and solid jambs of the cave");

        var tiles=new TileInfo[width*height/256];
        tiles[6*5]=new(false,CliffFoot:542);
        tiles[6*5+4]=new(false,CliffFoot:543);
        var profiles=new SpriteProfiles(width,height);
        profiles.CliffMouths.Add(mouth);
        var f=new Frame(width,height,new byte[width*height*3],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:tiles)
            {Profiles=profiles,Reconstruction=Reconstruction.Game};
        var scene=new Scene(f);
        var land=scene.Terrain!;
        int rock=(top+35)*width+left+6;
        int gap=(top+35)*width+center;
        int faceBefore=rock+1;
        check(land.CaveCourse(rock) && land.CaveCourse(gap) &&
            land.Corners(rock).B==land.Corners(faceBefore).A &&
            land.Height(rock)-land.Height(gap)>10 &&
            land.Height(center)==land.Height(left-1) && land.Height(foot*width+center)==0,
            "the joined cave face reaches both shelves while recessing the painted opening");
        var columns=Enumerable.Range(foot-CliffMouth.Recess-4,CliffMouth.Recess+8).Select(y=>y*width+center).ToArray();
        check(columns.Count(i=>land.UnderCliffLip(i,6) && !land.BlocksFloor(i,6) && !scene.Blocks(i,6,-1))>=8 &&
            columns.Count(i=>land.UnderCliffLip(i,6) && land.BlocksFloor(i,40))>=8 &&
            !columns.Any(i=>land.UnderCliffLip(i-18,6)),
            "low rays enter the cave while stone above the opening and beside the jamb blocks higher rays");
    }

    // Deliberately uneven grass and broken stone with one floating fleck.
    static uint Ink(int id,int u,int v)
    {
        if(id is 542 or 543 && v>=11+u%3 && v!=15)return 0;
        if(id is 467 or 468 && v<1+u%3 || id==492 && v==5)return 0xff008800;
        if(id is 492 or 493 && v is >=9 and <=13 && u is >=5 and <=9)return 0xffbcd2f0;
        return 0xff406080;
    }

    static uint Quarry(int id,int u,int v)
    {
        if(id!=542)return Ink(id,u,v);
        if(v<10)return u==6 && v is >=5 and <=7?0u:0xff406080u;
        if(v<12)return 0xa7000000;
        return u is >=8 and <=11?0xff8090a0u:0u;
    }

    static void Assembly(CliffAssembly page,Action<bool,string> check)
    {
        const int cols=CliffAssembly.Width,w=cols*16,h=20*16;
        int rise=Reconstruction.Game.CliffRise;
        int datum=page.Key==CliffAssembly.Hillside?WalkLevels.HilltopRise:WalkLevels.Rise;
        var tiles=new TileInfo[cols*20];
        var profiles=new SpriteProfiles(w,h);
        var cache=new Dictionary<CliffArt,CliffProfile>();
        for(int y=0;y<20;y++)
        for(int x=0;x<cols;x++)
        {
            int Above(int n)=>page.Rock.GetValueOrDefault((x,y-n),-1);
            int id=Above(0),back=page.Back(x,y);
            int foot=Terrain.CliffStack(id,Above(1),Above(2),Above(3))?id:0;
            CliffProfile? profile=null;
            if(foot!=0 && CliffArt.Match(foot,Above) is { } key && !cache.TryGetValue(key,out profile))
                cache[key]=profile=new(key,Ink);
            tiles[y*cols+x]=new(false,CliffFoot:foot,Cliff:profile,Walkable:id<0,
                Stair:back is 736 or 737 or 769 or 752 or 753 or 768 or 338 or 339?back:0,
                StairCrown:id is 438 or 439,Side:id is 391 or 416?1:id is 394 or 419 or 444?-1:0);
            if(id<0 || !SpriteProfiles.RockTile(id))continue;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
                if(Ink(id,u,v) is uint ink && ink!=0)
                    profiles.Stone(x*16+u,y*16+v,128,ink==0xff008800);
        }
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h)){
            Reconstruction=Reconstruction.Game,Profiles=profiles,TerraceRise=datum};
        var scene=new Scene(f);
        var land=scene.Terrain!;
        string label=page.Label+" · ";
        check(page.Stations.All(kv=>page.ModelAt(kv.Key.X*16+8,kv.Key.Y*16+8)==kv.Value &&
                kv.Key.X>=0 && kv.Key.X<cols && kv.Key.Y>=0 && kv.Key.Y<20) &&
            page.Stations.Count>page.Models.Length*2 &&
            page.Steps.All(kv=>page.Back(kv.Key.X,kv.Key.Y)==kv.Value && !page.Rock.ContainsKey(kv.Key)) &&
            page.ModelAt(page.Entrance.X*16,page.Entrance.Y*16)==null,
            label+"repeated rock and tread placements keep independent note positions and a clear entrance");
        int flights=page.Tiered?2:1;
        check(land.Ramps.Count==flights && Enumerable.Range(0,w).All(x=>
                land.Height(x)>=rise*(flights-.1f)-.001f && land.Height(x)<=rise*flights &&
                land.Height((h-1)*w+x)==0),
            label+"the connected landings rise once per flight across the whole formation");
        check(land.Ramps.Sum(r=>r.Right-r.Left)==page.Steps.Count/6*16 && land.Ramps.All(ramp=>{
            int walk=(ramp.Left+ramp.Right)/2;
            int mid=(ramp.Top+ramp.Bottom)/2;
            float delta=ramp.Z(mid)-ramp.Z(mid+1);
            float angle=MathF.Atan2(delta*f.Reconstruction.ZScale,1-delta)*180/MathF.PI;
            return Math.Abs(angle-45)<.01f && Math.Abs(ramp.High-ramp.Low-.8f*rise)<.001f &&
                land.Edges(ramp.Top*w+walk).Top==ramp.High &&
                land.Edges(ramp.Top*w+walk).Top==land.Support(walk,ramp.Top) &&
                land.Edges((ramp.Bottom-1)*w+walk).Bottom==ramp.Low &&
                !land.IsRamp(ramp.Bottom*w+walk) && land.Height(ramp.Bottom*w+walk)==ramp.Low;
        }) && land.Ramps.Any(r=>r.Low==0 && r.Left==page.Entrance.X*16) &&
            land.Height(page.Entrance.Y*16*w+page.Entrance.X*16)==0,
            label+"near-45 degree treads meet the upper and lower landings on the painted rows");
        check(land.Ramps.All(ramp=>new[]{-1,1}.All(step=>{
            int edge=step<0?ramp.Left-1:ramp.Right;
            int y=ramp.Bottom-8;
            int first=y*w+edge;
            return land.IsRamp(first) && land.Edges(first).Top==ramp.Z(y) &&
                Enumerable.Range(1,12).All(d=>land.IsRamp(first+step*d) || land.GradedCourse(first+step*d));
        })),label+"both retaining walls meet the treads without separate vertical strips");
        check(land.Ramps.All(r=>{
            int mid=(r.Left+r.Right)/2;
            float Z(int dx,int north)=>land.Support(mid+dx,r.Top-north);
            return Math.Abs((Z(0,0)-r.Low)/rise-.8f)<.001f &&
                Z(0,0)==Z(6,0) && Z(6,0)==Z(12,0) && Z(0,10)>Z(0,0) &&
                Enumerable.Range(r.Left,r.Right-r.Left).All(x=>Math.Abs(Z(x-mid,10)-Z(0,10))<.001f) &&
                Enumerable.Range(0,Math.Min(r.Top,64)).All(d=>Z(0,d)<=Z(0,d+1)+.001f) &&
                Enumerable.Range(0,r.Right-mid+28).All(d=>Z(d,0)<=Z(d+1,0)+.001f);
        }),label+"the whole landing rises together from the 80% board and never dips again behind the rim");
        check(land.Ramps.All(r=>Enumerable.Range(r.Left,r.Right-r.Left).All(x=>{
            int first=r.Top*w+x;
            var a=land.Corners(first-w);
            if(a.D!=r.High || a.C!=r.High)return false;
            for(int y=r.Top;y<r.Bottom;y++)
            {
                int i=y*w+x;
                if(!land.IsRamp(i) || land.HasCorners(i) ||
                    land.Edges(i)!=(r.Z(y),r.Z(y+1)) || land.RampNormal(i).X!=0)return false;
            }
            return true;
        })),label+"the full width of each tread is level and the top board joins the bowl");
        if(page.Rock.ContainsValue(366))
        {
            int edge=194*w+140;
            check(land.Height(edge)>18 && land.FaceNormal(edge).Y>.8f &&
                scene.Blockers[209*w+140]>15 && scene.Blockers[209*w+144]==0,
                "Recessed trail keeps the front of the corner rock and its shadow ends at the turn");
            check(land.Height(28*w+288)<land.Height(28*w+266) && land.Height(28*w+266)==rise &&
                land.Height(31*w+241)==rise &&
                land.Height(31*w+239)==rise,
                "the ground dips behind the recessed stair and meets the level shelf at its outside corner");
        }
        if(page.Tiered)
        {
            var upper=land.Ramps.Single(r=>r.Low==rise);
            var lower=land.Ramps.Single(r=>r.Low==0);
            // The painted feet still flank the last tread. Cross on
            // the first free row in front of them.
            int path=upper.Bottom+16;
            check(path<lower.Top && Enumerable.Range(upper.Left,lower.Right-upper.Left).All(x=>
                tiles[path/16*cols+x/16].Walkable && land.Height(path*w+x)>=.9f*rise-.001f &&
                land.Height(path*w+x)<=rise && Math.Abs(land.Height(path*w+x)-land.Height(path*w+x-1))<1),
                "the two offset flights connect through a walkable middle terrace");
        }
        int matches=0,returns=0,split=0,subdivided=0;
        for(int i=0;i<w*h;i++)
        {
            if(!land.HasCorners(i))continue;
            if(land.CliffReturn(i%w,i/w) && MathF.Abs(land.FaceNormal(i).X)>.75f)returns++;
            var s=land.Corners(i);
            if(land.ReturnDetail(i) is { } parts)
            {
                if(parts[0].A!=s.A || parts[0].D!=s.D || parts[^1].B!=s.B || parts[^1].C!=s.C)split++;
                var above=i>=w?land.ReturnDetail(i-w):null;
                for(int j=0;j<parts.Length;j++)
                {
                    var cell=parts[j];
                    if(j>0 && (parts[j-1].B!=cell.A || parts[j-1].C!=cell.D))split++;
                    if(above!=null && (above[j].D!=cell.A || above[j].C!=cell.B))split++;
                    float t=j/(float)parts.Length;
                    if(above==null && Math.Abs(cell.A-(s.A+(s.B-s.A)*t))>.001f)split++;
                    if(land.ReturnDetail(i+w)==null && Math.Abs(cell.D-(s.D+(s.C-s.D)*t))>.001f)split++;
                }
                if(parts.Length>1 && Math.Abs(s.B-s.A)>4)subdivided++;
            }
            if(i%w!=0 && land.HasCorners(i-1))
            {
                var west=land.Corners(i-1);
                if(west.B!=s.A || west.C!=s.D)split++;
                matches++;
            }
            if(i>=w && land.HasCorners(i-w))
            {
                var north=land.Corners(i-w);
                if(north.D!=s.A || north.C!=s.B)split++;
            }
        }
        check(matches>20000 && split==0 && (returns>0)==page.Rock.ContainsValue(366),
            label+"adjacent wall, corner and base cells share vertices on both axes");
        if(returns>0)check(subdivided>100,
            "the narrow side of the return has intermediate vertices across the rock face");
        int footRow=page.Rock.Where(pair=>pair.Key.X==0 && pair.Value==542).Max(pair=>pair.Key.Y);
        int middle=(footRow+1)*16-34;
        var wall=Enumerable.Range(2,44).Select(x=>middle*w+x).ToArray();
        float Grade(int row)
        {
            float drop=wall.Average(i=>land.Height(i+row*w)-land.Height(i+(row+19)*w));
            return MathF.Atan2(drop*f.Reconstruction.ZScale,19-drop)*180/MathF.PI;
        }
        check(new[]{-28,-9,10}.All(offset=>MathF.Abs(Grade(offset)-80)<5),
            label+"the upper, middle and lower thirds follow one near-80 degree grade");
        check(wall.All(i=>land.GradedCourse(i) && land.Height(i-36*w)==rise) &&
            wall.Any(i=>Math.Abs(land.FaceNormal(i).X)>.2f) &&
            wall.Any(i=>land.CrossGrade(i-30*w) && land.Height(i-30*w)>rise) &&
            scene.Height.Max()>=rise-1,
            label+"stone relief and turf tips change the mesh alongside a level walking surface");
        if(page.Key==CliffAssembly.Prefix+"wide")
            check(land.Height(179*w+299)>18 && land.Height(179*w+358)>18 &&
                land.Height(179*w+304)<10 && land.Height(179*w+351)<10,
                "both lower entrance stones project into the wide flight and leave its tread clear");
        if(page.Key==CliffAssembly.Hillside)
        {
            check(land.Height(119*w+235)>48 && land.Height(115*w+276)>48 &&
                land.ReturnDetail(119*w+237)!=null && land.ReturnDetail(115*w+274)!=null,
                "both upper rocks wrap around the outline of the stair opening");
            // Tile 439, world (210.51,132.50,54) maps to the 78th row.
            check(land.Height(78*w+210)==rise && land.Height(78*w+301)==rise &&
                land.Height(78*w+220)==rise && land.Height(78*w+256)==land.Height(78*w+246) && land.Height(78*w+246)<rise &&
                land.Height(36*w+256)==rise && land.Height(12*w+256)==rise,
                "the yellow stroke on 439 marks the full-height cutoff and the north meadow stays level");
            // The marker positions on 438, 439 and 394 are on the
            // flanking headlands, even inside the Gaussian radius.
            check(Enumerable.Range(69,27).All(y=>Enumerable.Range(208,30).All(x=>
                land.Height(w*y+x)==rise && land.Height(w*y+511-x)==rise)) &&
                land.Height(64*w+213)==rise && land.Height(62*w+235)<rise &&
                land.Height(75*w+256)<rise && land.Height(93*w+256)<rise,
                "both grass shoulders stay at full height from the yellow tips down to the top tread");
            var stairs=land.Ramps.Single();
            var stairMesh=Survey.Prepare(scene);
            var spans=stairMesh.Walls.Select(w=>w.Contact).Concat(stairMesh.Ground.Where(p=>!p.RockSide)).ToArray();
            check(new[]{stairs.Left,stairs.Right}.All(edge=>spans.Any(q=>
                    q.A.X==edge && q.B.X==edge && q.C.X==edge && q.D.X==edge &&
                    Math.Abs(q.N.X)>.99f && Math.Max(q.A.Z,q.B.Z)==rise && Math.Min(q.A.Z,q.B.Z)<rise)),
                "the stair opening has a sharp drop along both retaining edges");
            int cap=stairs.Top-32;
            check(new[]{stairs.Left-2,stairs.Right+1}.All(x=>spans.Any(q=>
                    q.A.X==x && q.B.X==x+1 && q.A.Y==cap+rise && q.B.Y==q.A.Y &&
                    q.C.Y==q.A.Y && q.D.Y==q.A.Y && q.N.Y== -1 &&
                    q.D.Z==rise && q.A.Z<rise)) &&
                !spans.Any(q=>q.A.X==256 && q.N.Y== -1 &&
                    q.A.Y==cap+rise && q.D.Z==rise),
                "both back cuts are vertical and leave the center of the trail open");
            check(new[]{stairs.Left-2,stairs.Right+1}.All(x=>{
                int row=cap+rise;
                float lower=land.Corners((cap-1)*w+x).Bottom;
                return lower<rise-1 && land.FloorAt((row-1)*w+x)==MathF.Floor(lower) &&
                    land.FloorAt(row*w+x)==rise && land.BlocksFloor(row*w+x,(rise+lower)*.5f) &&
                    !land.BlocksFloor((row-1)*w+x,(rise+lower)*.5f);
            }),"shadow rays see the same sharp rear cut as the orbit mesh");

            // Shorten the fixture to the three-board Hill-top layout. Give
            // it the native origin to exercise the older eastern shoulder.
            var native=(TileInfo[])tiles.Clone();
            Array.Copy(tiles,4*cols,native,5*cols,2*cols);
            Array.Fill(native,new TileInfo(false,Walkable:true),4*cols,cols);
            var farm=new Scene(f with {Tiles=native,Area=new(48*16,15*16,w,h)});
            var t=farm.Terrain!;
            check(t.Ramps.Single() is {Top:105,Bottom:176} &&
                t.Edges(105*w+256).Top==.8f*rise && t.Corners(104*w+246).Bottom==t.Edges(105*w+246).Top &&
                t.Height(92*w+232)>t.Height(92*w+246) && t.Height(92*w+279)==rise && t.Height(92*w+232)==rise &&
                t.Height(119*w+235)>48,
                "the in-game Hill-top flight uses both fitted shoulders and its own landing height");

            var shortFlight=(TileInfo[])native.Clone();
            foreach(int x in new[]{14,17})
            {
                shortFlight[5*cols+x]=new(false,Walkable:true);
                shortFlight[6*cols+x]=new(false,StairCrown:true);
            }
            var town=new Terrain(f with {TerraceRise=WalkLevels.Rise,Tiles=shortFlight},shortFlight);
            check(Enumerable.Range(230,52).All(x=>{
                int i=105*w+x;
                float left=town.HasCorners(i-w)?town.Corners(i-w).D:town.Height(i-w);
                float right=town.HasCorners(i-w)?town.Corners(i-w).C:town.Height(i-w);
                if(town.HasCorners(i))return town.Corners(i).A==left && town.Corners(i).B==right;
                float top=town.IsRamp(i)?town.Edges(i).Top:town.Height(i);
                return left==top && right==top;
            }), "the short entrance meets the rock at each end and meets the first board across its width");

            var mesh=Survey.Prepare(scene);
            check(!mesh.Ground.Any(q=>(q.A.X==0 || q.A.X==w) &&
                q.A.X==q.B.X && q.A.X==q.C.X && q.A.X==q.D.X),
                "the two outside cuts never generate vertical end caps");
            foreach(int side in new[]{-1,1})
            {
                var lens=new OrbitLens(192,112,new Vector3(side<0?12:w-12,180,19),new Vector2(96,56),1);
                Survey View(bool review)
                {
                    f.World.CliffYard=review;
                    var view=new Survey(w,h,new Orbit(side*60,12),false,new uint[192*112],
                        lens:lens,mesh:mesh,calibration:f.Reconstruction,paint:false);
                    view.Draw(scene);
                    return view;
                }
                var bare=View(false);
                var open=View(true);
                f.World.CliffYard=false;
                int filled=0,changed=0;
                for(int i=0;i<open.Depth.Length;i++)
                {
                    if(bare.Depth[i]==open.Depth[i])continue;
                    if(!float.IsFinite(bare.Depth[i]) && open.SurfaceAt(i%192,i/192) is { } p &&
                        Math.Abs(p.Z)<.001f)filled++;
                    else changed++;
                }
                check(filled>100 && changed==0,(side<0?"west":"east")+
                    " cliff cut reveals lower ground without an end wall or any change to visible surfaces");
            }
            var chipped=(TileInfo[])tiles.Clone();
            int foot=footRow*cols;
            var stock=tiles[foot].Cliff!;
            chipped[foot]=tiles[foot] with {Cliff=new(stock.Art,Quarry)};
            var yard=new Scene(f with {Tiles=chipped});
            int stone=(footRow*16+13)*w+9;
            check(yard.Terrain!.Height(stone)>1 && yard.Terrain.Height(stone-2*w)==0 &&
                yard.Terrain.Height(stone+3*w)==0 && yard.Terrain.Height(stone+4)==0 &&
                yard.Blockers[stone+w]>0,
                "a loose base stone rises above the lower ground, casts a shadow and returns to the floor");
            var measured=new Terrain(f with {FixedTerraces=true},tiles);
            check(measured.Height(8)==datum && measured.Ramps.Count==1,
                "fixed map landings keep their datum when a regular course enters the capture");
        }
        var noSteps=tiles.Select(t=>t with {Stair=0}).ToArray();
        var other=new Terrain(f with {Tiles=noSteps},noSteps);
        check(other.Ramps.Count==0 && Enumerable.Range(1,h-2).All(y=>
                land.Height(y*w+8)==other.Height(y*w+8)),
            label+"the same stack keeps its contour when the stairs leave the capture");
        var authored=(TileInfo[])tiles.Clone();
        authored[middle/16*cols]=authored[middle/16*cols] with {SurfaceZ=19};
        check(new Terrain(f with {Tiles=authored},authored).Height(middle*w+8)==19,
            label+"a hand-authored elevation takes precedence over a stock wall");
    }
}
