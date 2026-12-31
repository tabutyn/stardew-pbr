using System.Numerics;

namespace StardewPBR;

internal static class CliffTests
{
    public static void Run(Action<bool,string> check)
    {
        check(Terrain.CliffStack(371,346,321,296) && Terrain.CliffStack(396,346,321,296) &&
              Terrain.CliffStack(443,346,321,296) && Terrain.CliffStack(443,418,393),
              "full diagonal stacks, short caps and the mixed Hill-top transition");
        check(!Terrain.CliffStack(396,346,321) && !Terrain.CliffStack(371,346,320,296) &&
              !Terrain.CliffStack(443,346,321,295),"isolated trim and mismatched cliff columns stay flat");

        var riverTurn=new CliffArt(295,320,345,542);
        check(Terrain.CliffStack(542,345,320,295) && !Terrain.CliffStack(542,345,320,294) &&
            CliffArt.Match(542,riverTurn.At)==riverTurn,
            "the mixed Riverland return recognizes the complete native stone sequence");
        check(RiverlandRims.Tile(37,4,false,true)==RiverlandRims.NorthLip &&
            RiverlandRims.Tile(37,4,false,false)==0 && RiverlandRims.Tile(37,5,false,true)==0 &&
            RiverlandRims.LipZ(64,54)==54 && RiverlandRims.LipZ(80,54)==44 &&
            Enumerable.Range(64,16).All(y=>RiverlandRims.LipZ(y,54)-RiverlandRims.LipZ(y+1,54)<1),
            "the Riverland cave return joins its upper turf and lower face without folding or owning adjacent water");
        var southeast=ElevationFiles.Seed(new("maps/island_se"),"fall");
        check(IslandSoutheastCliffs.At(192)==(176,234) && IslandSoutheastCliffs.At(336).Crest==128 &&
            IslandSoutheastCliffs.At(640).Crest==384 &&
            IslandSoutheastCliffs.CoastalStone(39,26,1793) &&
            !IslandSoutheastCliffs.CoastalStone(39,27,1697) &&
            new[]{CliffLine.Crest,CliffLine.Toe}.All(role=>
            {
                var ink=southeast.Stencils.Where(p=>p.Line==role).OrderBy(p=>p.AX).ToArray();
                return ink.Length>0 && ink[0].AX==0 && ink[^1].BX==IslandSoutheastCliffs.Width &&
                    ink.Skip(1).Zip(ink).All(pair=>pair.First.A==pair.Second.B);
            }),
            "the Island Southeast cove uses one continuous measured front with its sea opening kept separate");
        var coveArea=new MapWindow(512,288,176,192);
        int covePixels=coveArea.Width*coveArea.Height;
        var coveTiles=Enumerable.Repeat(new TileInfo(false,IslandSoutheastCliff:true),covePixels/256).ToArray();
        var cove=new Scene(new Frame(coveArea.Width,coveArea.Height,new byte[covePixels*3],new int[covePixels],
            new[]{new Sprite(Kind.Ground,0,0,coveArea.Width,coveArea.Height)},Array.Empty<Vector2>(),
            Tiles:coveTiles,Area:coveArea){Reconstruction=Reconstruction.Game}).Terrain!;
        int arch=(434-coveArea.Y)*coveArea.Width+640-coveArea.X;
        check(!cove.BlocksFloor(arch,0) && cove.BlocksFloor(arch,40) && cove.BlocksFloor(arch-26,0),
            "light clears the Island Southeast arch while the roof and adjacent rock block it");
        var coveInk=new SpriteProfiles(coveArea.Width,coveArea.Height)
        {
            IslandSoutheastRelief=new(IslandSoutheastCliffs.ReliefWidth,IslandSoutheastCliffs.ReliefHeight,
                (x,y)=>(y%11<3?0xffa18826u:0xff413a27u,false),new()),
            IslandSoutheastArch=new(IslandSoutheastCliffs.StampLeft,IslandSoutheastCliffs.StampTop,
                (x,y)=>x is <630 or >=650 || y<413)
        };
        var fittedCove=new Scene(new Frame(coveArea.Width,coveArea.Height,new byte[covePixels*3],new int[covePixels],
            new[]{new Sprite(Kind.Ground,0,0,coveArea.Width,coveArea.Height)},Array.Empty<Vector2>(),
            Tiles:coveTiles,Area:coveArea){Reconstruction=Reconstruction.Game,Profiles=coveInk}).Terrain!;
        var (roof,ceiling)=fittedCove.IslandSoutheastRoof(640,coveInk.IslandSoutheastArch);
        int cap=(372-coveArea.Y)*coveArea.Width+640-coveArea.X;
        int ray=((int)MathF.Floor(roof+ceiling)-coveArea.Y-3)*coveArea.Width+640-coveArea.X;
        check(roof==413 && fittedCove.Height(cap)==cove.Height(cap) &&
            coveInk.IslandSoutheastArch.RoofRow(626)==0 &&
            fittedCove.UnderCliffLip(ray,6) && fittedCove.BlocksFloor(ray,ceiling+1),
            "the authored cove shelf stays level and the painted arch opening sets the height of its shared rock soffit");
        foreach(string season in new[]{"spring","summer","fall","winter"})
        {
            var river=ElevationFiles.Seed(new("maps/farm_fishing"),season);
            var front=river.Stencils.Where(p=>p.AX>=0 && p.BX<=104 &&
                Math.Min(p.AY,p.BY)>=673 && Math.Max(p.AY,p.BY)<=784).ToArray();
            check(new[]{CliffLine.Crest,CliffLine.Toe}.All(role=>front.Where(p=>p.Line==role && p.AX<p.BX)
                    .OrderBy(p=>p.AX).Select(p=>p.AX).SequenceEqual(Enumerable.Range(0,104))) &&
                river.Stencils.Any(p=>p.Line==CliffLine.Single && p.AX==104 && p.AY==673) &&
                river.Stencils.Any(p=>p.Line==CliffLine.Single && p.BX==104 && p.BY==749),
                $"the Riverland west cliff has one connected crest and base with a joined end in {season}");
        }
        foreach(string season in new[]{"spring","summer","fall","winter"})
        {
            var woodland=ElevationFiles.Seed(new("maps/farm_foraging"),season);
            var ink=new TerrainGuideInk(CliffLayout.Fit(woodland,Reconstruction.Game.ZScale),
                (edge,z)=>(new(edge.X*4,edge.Y*4-(z??0)),new(edge.Next.X*4,edge.Next.Y*4-(z??0))),_=>default);
            var dots=ink.Connections.Dots;
            check(new[]{(628,642),(670,688)}.All(side=>
                    dots.Any(p=>p.X>=side.Item1 && p.X<side.Item2 && p.Y is >=55 and <=70) &&
                    dots.Any(p=>p.X>=side.Item1 && p.X<side.Item2 && p.Y is >=116 and <=132)),
                $"both Woodland path edges connect to their crests and bases in {season}");
        }

        check(WildernessPerimeter.TryRead(1240,560,out var lowerField) &&
            lowerField.A==WildernessPerimeter.Lower && lowerField.Center==WildernessPerimeter.Lower &&
            !WildernessPerimeter.TryRead(1072,736,out _),
            "the Wilderness perimeter drops outside the farm and preserves the main field");
        check(new[]{728,849,960,1056,1128,1170,1200,1264}.All(x=>
            Enumerable.Range(WildernessPerimeter.Top,WildernessPerimeter.Bottom-WildernessPerimeter.Top)
            .All(y=>!WildernessPerimeter.TryRead(x,y,out var face) || face.A-face.D<=.976f && face.B-face.C<=.976f)),
            "the Wilderness cliff fit retains a forward projection all the way around the lower field");

        var mountainBoards=new int[,]{{338,339},{339,338},{338,339},{405,405},{276,278}};
        int TrailTile(int x,int y)=>mountainBoards[y,x-9];
        int TrailFoot(int x,int y)=>y==4?(x==8?544:541):-1;
        check(MountainTrailSteps.Native(TrailTile,TrailFoot) &&
            !MountainTrailSteps.Native((x,y)=>x==10 && y==2?338:TrailTile(x,y),TrailFoot),
            "the Mountain border stair requires both painted board runs and stone feet");
        var trail=MountainTrailSteps.Stair;
        check(trail.Ramp.Shelf==60 && trail.Ramp.Z(0)==42 && trail.Ramp.Z(48)==0 &&
            trail.CoversTile(9,0) && trail.CoversTile(10,2) && !trail.CoversTile(11,0) &&
            Enumerable.Range(0,48).All(y=>y+trail.Ramp.Z(y)<y+1+trail.Ramp.Z(y+1)),
            "the Mountain border stair seats below the full cliff and retains forward run");
        MountainTrailCheeks(check);

        check(Math.Abs(IslandTreehouseArt.SeatedHeight(240)-59.4f)<.001f &&
            IslandTreehouseArt.SeatedHeight(288)==45 && IslandTreehouseArt.SeatedHeight(349)==36 &&
            IslandTreehouseArt.SeatedHeight(464)==0 &&
            Enumerable.Range(240,48).Concat(Enumerable.Range(349,115)).All(y=>
                y+IslandTreehouseArt.SeatedHeight(y)<y+1+IslandTreehouseArt.SeatedHeight(y+1)),
            "the Island East flights seat beneath their landings and retain the native toes and forward run");


        int BusWall(int x,int y)=>(x,y) switch { (11,20)=>543,(12,20)=>544,(54,19)=>445,_=>-1 };
        int BusShort(int x,int y)=>(x,y) switch { (6,15) or (57,20)=>401,(48,17)=>402,_=>-1 };
        var busWest=BusStopBluffs.At(true,40);
        var busReturn=BusStopBluffs.At(true,180);
        var busEast=BusStopBluffs.At(false,800);
        check(BusStopBluffs.Native(BusWall,BusShort) &&
            !BusStopBluffs.Native(BusWall,(_,_)=>-1) && busWest.Height(160)==0 &&
            busWest.Height(225)==48 && busWest.Height(279)==24 &&
            busReturn.Height(225)==48 && busReturn.Height(343)==0 &&
            busEast.Height(225)==24 && busEast.Height(343)==0 &&
            Enumerable.Range(150,193).All(y=>y+busReturn.Height(y)<y+1+busReturn.Height(y+1)),
            "the Bus Stop stone courses keep the road and lower path level and join a solid upper shelf");
        var foreground=new Scene(new Frame(32,96,new byte[32*96*3],new int[32*96],
            new[]{new Sprite(Kind.Ground,0,0,32,96)},Array.Empty<Vector2>(),
            Tiles:Enumerable.Repeat(new TileInfo(false,BusStopBluff:true,BusStopRim:true),12).ToArray(),
            Area:new(192,128,32,96)){Reconstruction=Reconstruction.Game}).Terrain!;
        check(BusStopBluffs.Foreground((x,y)=>(x,y) switch {(7,9)=>439,(10,9)=>413,(12,9)=>438,(12,10)=>394,_=>-1}) &&
            !BusStopBluffs.Foreground((_,_)=>-1) && !BusStopBluffs.Shelf(90,155) &&
            foreground.Height(27*32+13)==48 && foreground.Height(32*32+13)==48 &&
            foreground.Height(27*32+14)==0 && foreground.Height(21*32+13)==0,
            "Bus Stop foreground #438 joins the high pasture while the road beyond both painted edges stays low");

        check(IslandOutletShell.Covers(528,904) && IslandOutletShell.Floor(528.5f,904.5f)==Terrain.DefaultWater &&
            IslandOutletShell.Covers(500,962) && IslandOutletShell.Floor(500.5f,962.5f)==60 &&
            !IslandOutletShell.Covers(528,962) && !IslandOutletShell.Covers(496,904) &&
            IslandOutletShell.Floor(528,948)==60 && IslandOutletShell.Covers(500,971) &&
            !IslandOutletShell.Covers(500,972),
            "the Island North outlet keeps a level concealed bed and closes against the existing landing");

        check(Terrain.CliffStack(539,518,493,464) && Terrain.CliffStack(443,448,393,368) &&
              !Terrain.CliffStack(539,518,493,465) && !Terrain.CliffStack(443,448,393,369),
            "only complete west Forest transition courses restore the missing diagonal columns");

        uint[] rawColors={0xff0c2351,0xff142a60,0xff194180,0xff0c2351};
        uint[] duskColors={0xff55203a,0xff5b2745,0xff5f405e,0xff55203a};
        var palette=new Dictionary<uint,uint>();
        OrbitArt.ObserveRockColors(rawColors,duskColors,palette);
        check(palette.Count==3 && rawColors.Select(color=>palette[color]).SequenceEqual(duskColors),
            "a clean stone course transfers its captured lighting to all exposed sides");
        OrbitArt.ObserveRockColors(rawColors,new uint[]{0xff55203a,0xff5b2745,0xff5f405e,0xff458373},palette);
        check(palette.Count==3 && rawColors.Select(color=>palette[color]).SequenceEqual(duskColors),
            "foreground paint cannot replace a measured stone color");

        check(Terrain.SewerStack(1391,1366,1341,492,467) &&
              Terrain.SewerStack(1394,1369,1344,493,468) &&
              Terrain.SewerStack(1393,1368,1343,492,446) &&
              !Terrain.SewerStack(1393,1366,1343,492,446) &&
              !Terrain.SewerStack(1393,1368,1343,492,468),
            "the three authored entrance columns form one wall without lifting isolated grate tiles");
        check(CliffArt.Match(523,n=>new[]{523,493,492,465,470}[n]) is {Cap:470} &&
              CliffArt.Match(523,n=>new[]{523,493,492,465,469}[n])==null,
            "the rock return at the sewer uses the full native stack, including its separate turf cap");
        SewerGrateFit(check);
        check(Terrain.OverlaidStairCheek(562,491,445,441,439) &&
              !Terrain.OverlaidStairCheek(562,491,446,441,439) &&
              SpriteProfiles.RockTile(1369) && !SpriteProfiles.RockTile(1345),
            "the overlaid cheek joins the flight and leaves the spillway separate");

        check(Enumerable.Range(33,7).All(x=>IslandArt.TraderCliffFoot(x,71,2040+x)==542+(x&1)) &&
              IslandArt.TraderCliffFoot(33,70,2073)==0 && IslandArt.TraderCliffFoot(33,71,2074)==0 &&
              ResortArt.CoveredCliffFoot(30,20,1359)==541 && ResortArt.CoveredCliffFoot(33,21,1394)==365 &&
              ResortArt.CoveredCliffFoot(33,20,1394)==0 && ResortArt.CoveredCliffFoot(33,21,1393)==0,
            "restored island artwork keeps the exact original cliff feet only at the native overlay positions");

        GrassApproach(check);
        JoinedReturns(check);
        WaterfallArch(check);
        IslandOutletBank(check);
        IslandJungleForeground(check);
        IslandTrailWall(check);
        IslandSandGrades(check);
        IslandCavernWall(check);
        IslandShoreOpening(check);
        IslandEastGrass(check);
        IslandTentCliff(check);
        CliffLighting(check);

        const int w=160,h=192;
        var tiles=new TileInfo[w*h/256];
        void Foot(int x,int y,int id)=>tiles[y*w/16+x]=new(false,CliffFoot:id);
        Foot(1,7,371);Foot(2,6,371);Foot(3,5,396);
        Foot(5,6,539);Foot(6,7,540);Foot(7,7,442);Foot(8,6,443);
        var profiles=new SpriteProfiles(w,h);
        // Strong false edges deliberately cross the tile boundaries.
        for(int x=16;x<144;x++)
        for(int y=20+(x%5);y<145-(x%7);y++)
            profiles.Stone(x,y,(byte)(x%2==0?12:244));
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles){Profiles=profiles};
        var map=new Scene(f);
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(31,112,32));
        var pixels=new uint[w*h];
        var cache=Survey.Prepare(map);
        check(!cache.Ground.Any(q=>q.A.X==q.B.X && q.A.X==q.C.X && q.A.X==q.D.X &&
            q.A.Y==q.B.Y && q.A.Y==q.C.Y && q.A.Y==q.D.Y),
            "adjacent diagonal strips do not duplicate a shared line as a wall");
        var original=new Survey(w,h,new(0,45),false,pixels,null,lens,cache);
        original.Draw(map);
        foreach(var (start,count,slope,edge) in new[]{(16,40,-1f,128),(80,32,.5f,108),(112,32,-.5f,124)})
        {
            var cols=Enumerable.Range(start,count);
            float Edge(int x)=>edge+(x-start+.5f)*slope;
            var n=Vector3.Normalize(new Vector3(-slope,1,0));
            check(cols.All(x=>Enumerable.Range(1,59).All(k=>{
                int y=(int)MathF.Floor(Edge(x))-k;
                var hit=map.Pick(x,y);
                return Math.Abs(hit.Point.Y-Edge(x))<.001f && Vector3.Distance(hit.Normal,n)<.001f &&
                    Vector3.Distance(hit.Light,hit.Point+Contact.StandOff*n)<.001f &&
                    original.SurfaceAt(x,y) is Vector3 q && Vector3.Distance(q,hit.Point)<.002f;
            })),$"profiled diagonal {slope} keeps a continuous plane and lantern across tile seams");
            // The last world cell whose center lies on or behind the toe.
            check(cols.All(x=>map.Pick(x,(int)Edge(x)-63).Point.Z==60 &&
                map.Pick(x,(int)Edge(x)+1).Point.Z==0 &&
                map.Blockers[((int)MathF.Floor(Edge(x)-.5f))*w+x]==60),
                $"shadow wall follows the {slope} diagonal between the same two levels");
            var turned=new Survey(w,h,new(slope<0?24:-24,42),false,pixels,null,lens,cache);
            turned.Draw(map);
            check(cols.Skip(2).Take(count-4).All(x=>{
                var v=turned.Project(new(x+.5f,Edge(x),28));
                return turned.SurfaceAt((int)v.X,(int)v.Y) is Vector3 q &&
                    Math.Abs(q.Y-edge-(q.X-start)*slope)<.01f;
            }),$"angled F6 orbit never stair-steps along diagonal {slope}");
        }
        check(map.Pick(56,70).Normal==Vector3.UnitY && map.Pick(63,70).Point.Y==88,
            "short end cap becomes level after eight columns");
        var custom=(TileInfo[])tiles.Clone();
        custom[5*w/16+1]=new(false,SurfaceZ:19);
        check(new Scene(f with {Tiles=custom}).Pick(20,84).Point.Z==19,
            "authored heights interrupt automatic 45 degree reconstruction");

        // Hill-top has a 369 side strip beside a 371 diagonal. The
        // lower wall has already brought that strip to the upper level.
        var corner=new TileInfo[tiles.Length];
        corner[10*w/16+1]=new(false,CliffFoot:544);
        corner[6*w/16+1]=new(false,CliffFoot:369);
        corner[5*w/16+2]=new(false,CliffFoot:371);
        var joined=new Scene(f with {Tiles=corner,Profiles=null}).Terrain!;
        check(Enumerable.Range(16,16).All(x=>joined.Level(x,24)==60 &&
              joined.Level(x,92)==60 && !joined.IsFace(92*w+x)) &&
              joined.Level(32,24)==60 && joined.IsFace(72*w+32),
              "a raised return beside a diagonal does not add a third storey");
        corner[10*w/16+1]=default;
        var lower=new Scene(f with {Tiles=corner,Profiles=null}).Terrain!;
        check(lower.Level(24,24)==60 && lower.IsFace(92*w+24) && lower.Level(24,112)==0,
              "an unraised 369 stack still joins the diagonal at full height");

        var shoulder=new TileInfo[tiles.Length];
        void Shoulder(int x,int y,TileInfo tile)=>shoulder[y*w/16+x]=tile;
        Shoulder(1,9,new(false,CliffFoot:544));
        Shoulder(2,9,new(false,CliffFoot:544));
        Shoulder(2,4,new(false,CliffFoot:369));
        Shoulder(2,5,new(false,Side:-1));
        Shoulder(3,4,new(false,CliffFoot:543));
        Shoulder(3,5,new(false,Walkable:true));
        var terrace=new Scene(f with {Tiles=shoulder,Profiles=null}).Terrain!;
        check(terrace.Level(24,5)==60 && terrace.Level(40,5)==60 && terrace.Level(56,5)==60 &&
              !terrace.IsFace(66*w+40) && terrace.IsFace(66*w+56),
            "a side continuation and the neighbor's lower landing keep the shared upper shelf level");
        Shoulder(3,5,default);
        terrace=new Scene(f with {Tiles=shoulder,Profiles=null}).Terrain!;
        check(terrace.Level(40,5)==120 && terrace.IsFace(66*w+40),
            "an unresolved landing does not suppress an independently raised cliff course");

        var eastReturn=new TileInfo[tiles.Length];
        void ReturnFoot(int x,int row,int foot)=>eastReturn[row*w/16+x]=new(false,CliffFoot:foot);
        ReturnFoot(1,4,365);ReturnFoot(2,4,366);
        ReturnFoot(2,9,541);ReturnFoot(3,9,542);
        Scene Bend()=>new(f with {Tiles=eastReturn,Profiles=null});
        var turning=Bend();
        var grade=turning.Terrain!;
        check(grade.Level(24,8)==60 && grade.Level(40,8)==60 && grade.Level(56,8)==60 &&
              grade.Level(24,79)==0 && grade.Level(47,79)==60,
            "the east return joins two rock courses at one raised shelf");
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(40,78,0)),Survey.Prepare(turning));
        view.Draw(turning);
        check(Enumerable.Range(32,16).All(x=>Enumerable.Range(35,124).All(y=>
            view.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,turning.Pick(x,y).Point)<.005f)),
            "the side turn and overlapping wall keep the original pixel projection");
        ReturnFoot(2,9,544);
        check(Bend().Terrain!.Level(40,8)==120,
            "a different lower wall leaves the independent upper cliff intact");

        // A three-column standard bend, a rounded end and a foreground fence.
        var ridge=new MapGeometry(w*2,h);
        for(int j=0;j<4;j++)
        {
            for(int i=0;i<3;i++)ridge.Register(i==2&&j==3?396:296+j*25,i+3,4-i+j);
            ridge.Register(469+j*25,6,2+j);
            ridge.Register(294+j*25,2,5+j);
        }
        ridge.TraceCorners();
        var art=new SpriteProfiles(w*2,h);
        for(int x=46;x<111;x++)
        {
            int toe=130-Math.Min(x-46,42)+Math.Min(x-46,x%5);
            for(int y=32;y<toe;y++)art.Stone(x,y,(byte)(x%2==0?4:250));
        }
        var owner=new int[w*2*h];
        var items=new List<Kind>{Kind.Ground,Kind.Ridge,Kind.Fence};
        var solids=new Dictionary<int,Sprite>();
        for(int y=32;y<96;y++)Array.Fill(owner,1,y*w*2+96,15);
        owner[72*w*2+70]=2;
        ridge.Join(owner,items,solids,profiles:art);
        var sprites=items.Select((k,i)=>solids.GetValueOrDefault(i,new Sprite(k,0,0,0,0))).ToArray();
        var scene=new Scene(new Frame(w*2,h,new byte[6*w*h],owner,sprites,Array.Empty<Vector2>(),
            FarmCliffs:true){Profiles=art});
        int id=Array.FindIndex(sprites,s=>s.Kind==Kind.DiagonalRidge);
        var p=scene.Proxies[id];
        check(p.Mesh!=null && owner[72*w*2+70]==2 && owner[68*w*2+111]==0,
            "rounded cap trim and the foreground fence survive mesh fitting");
        check(Enumerable.Range(0,p.Art.Width).All(x=>Enumerable.Range(0,p.Art.Height).All(y=>{
            int actual=owner[(y+p.Art.Y)*w*2+x+p.Art.X];
            return actual==2 || (actual==id)==p.Mesh!.Hit(x,y,out _,out _);
        })),"standard cliff coverage and projected mesh agree down to the toe");
        check(Enumerable.Range(46,42).All(x=>{
            var hit=scene.Pick(x,153-x);
            var below=scene.Pick(x,154-x);
            return hit.Normal.Y>0 && hit.Normal.Z==0 && below.Normal.Z==0 &&
                Math.Abs(hit.Point.Y-below.Point.Y)<.001f &&
                Math.Abs(hit.Point.Z-below.Point.Z-1)<.001f && scene.Blockers[(163-x)*w*2+x]==32;
        }),"striped art leaves the diagonal cliff plumb without disconnecting its shelf shadow");
        // Game-camera picking, rotated geometry and shadow casting
        // must use the same fitted outline, including bare ground
        // through notches and opaque pebbles beyond the wall.
        const int sw=64,sh=112;
        var straightMap=new MapGeometry(sw,sh);
        var stone=new SpriteProfiles(sw,sh);
        var indices=new int[sw*sh];
        var kinds=new List<Kind>{Kind.Ground,Kind.Ridge,Kind.Fence};
        var models=new Dictionary<int,Sprite>();
        for(int j=0;j<4;j++)straightMap.Register(468+j*25,1,1+j);
        straightMap.TraceCorners();
        for(int y=16;y<77;y++)
        for(int x=16;x<32;x++)
        {
            if(x==16 && y>54 && y<65)continue;
            indices[y*sw+x]=1;
            stone.Stone(x,y,100);
        }
        indices[70*sw+20]=2;
        indices[79*sw+24]=1;
        stone.Stone(24,79,100);
        straightMap.Join(indices,kinds,models,profiles:stone);
        int wallId=indices[45*sw+24];
        var fitted=stone.CliffMesh(Proxy.Fit(models[wallId]))!;
        check(indices[79*sw+24]==0 && indices[60*sw+16]==0 &&
            indices[70*sw+20]==2 && fitted.Hit(8,30,out _,out _),
            "wall ownership keeps the side notch and loose toe flat and preserves foreground coverage");
        check(ReferenceEquals(fitted,stone.CliffMesh(Proxy.Fit(models[wallId]))),
            "the same fitted solid is shared by capture ownership and scene construction");

        TaperedTerrace(check);

        var atlas=new uint[16*32];
        Array.Fill(atlas,0xff6c6c6cu);
        atlas[16*15+2]=0xffdcdcdcu;
        atlas[16*14+3]=0xff343434u;
        var normal=Vector3.UnitX;
        var side=OrbitArt.RockSide(atlas,new Vector3(8,3.5f,16.5f),normal);
        check(side.Ink==atlas[16*15+3] && side.Normal.Y>.25f && side.Normal.Z>0 &&
            side==OrbitArt.RockSide(atlas,new Vector3(8,19.5f,48.5f),normal),
            "side wall normals follow the repeating stone texture along height and depth");
        var painted=atlas.Select(p=>p^0x00757575u).ToArray();
        var litSide=OrbitArt.RockSide(atlas,new Vector3(8,3.5f,16.5f),normal,painted);
        check(litSide.Ink==(side.Ink^0x00757575u) && litSide.Normal==side.Normal,
            "the measured palette preserves the authored stone relief normal");
        var straight=Proxy.Fit(new(Kind.Ridge,0,0,16,64));
        check(straight.Roof(8,straight.Depth)==MapGeometry.Lift,
            "four-tile straight wall meets the 32-unit diagonal shelf");
    }

    static void SewerGrateFit(Action<bool,string> check)
    {
        const int w=96,h=144,left=16,top=64;
        int[] frames={1341,1344,1343,1366,1369,1368,1391,1394,1393};
        check(SewerGrate.Matches((u,v)=>frames[v*3+u]) &&
              !SewerGrate.Matches((u,v)=>u==2 && v==1?1367:frames[v*3+u]),
            "a grate needs all nine native atlas cells, including both rock jambs");
        int CleanWall(int col,int row)=>col is >=93 and <=95 && row is >=97 and <=99
            ?frames[(row-97)*3+col-93]:(col,row) switch
            {
                (92,98)=>518,(96,98)=>493,(96,99)=>523,_=>-1
            };
        int CleanGround(int col,int row)=>(col,row) switch
        {
            (93,100)=>704,(94,100)=>705,(95,100)=>706,(94,101)=>150,_=>-1
        };
        check(SewerCliff.Restored(CleanWall,CleanGround) &&
              !SewerCliff.Restored((x,y)=>x==94 && y==100?1345:CleanWall(x,y),CleanGround) &&
              !SewerCliff.Restored(CleanWall,(x,y)=>x==94 && y==100?175:CleanGround(x,y)),
              "the restored grate needs its native cleanup floor and open sill below the iron");
        uint Ink(int tile,int x,int y)
        {
            int i=Array.IndexOf(frames,tile);
            int u=i%3*16+x,v=i/3*16+y;
            return (u,v) switch
            {
                (28,2)=>0xff100020,(22,1)=>0xff100030,(18,6)=>0xff100040,
                (20,1)=>0xff100050,(18,8)=>0xff100060,
                (24,0)=>0xff393939,(18,0)=>0xff222222,(16,1)=>0xff444444,
                _ when u<10 || u>38 || v is 0 or 47=>0xff264857,
                _ when u is 10 or 20 or 24 or 25 or 30 or 38 || v<9=>0xff100020,
                _=>0xff222222
            };
        }
        var grate=new SewerGrate(left,top,Ink);
        check(grate.Offset(24,18)==0 && grate.Offset(26,18)==-4 && !grate.Offset(9,18).HasValue &&
              !grate.Offset(24,47).HasValue,"iron, recessed openings and surrounding rock have separate ownership");
        var art=new SpriteProfiles(w,h);
        art.SewerGrates.Add(grate);
        var tiles=new TileInfo[w*h/256];
        for(int col=1;col<=3;col++)tiles[6*w/16+col]=new(false,CliffFoot:543);
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles);
        var scene=new Scene(f with {Profiles=art});
        var original=new Scene(f);
        int x=left+24,y=top+18;
        var iron=scene.Pick(x,y).Point;
        var gap=scene.Pick(x+2,y).Point;
        check(iron.Y==scene.Pick(x,y+10).Point.Y && iron.Y-gap.Y>=2 &&
              scene.Pick(left+5,y).Point==original.Pick(left+5,y).Point &&
              scene.Pick(x,113).Point==original.Pick(x,113).Point,
            "the grate stands upright over a recess without raising the aperture landing or neighboring rock");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,iron);
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(scene));
        view.Draw(scene);
        check(view.SurfaceAt(x,y) is Vector3 a && view.SurfaceAt(x+2,y) is Vector3 b &&
              Vector3.Distance(iron,a)<.002f && Vector3.Distance(gap,b)<.002f,
            "the model and original camera pick the same iron bar and recessed backing");

        var relief=new CliffReliefField(SewerCliff.Right-SewerCliff.Left,SewerCliff.Bottom-SewerCliff.Top,
            (u,v)=>((u%14 is >=3 and <10 && v%18>7?0xff86705cu:0xff453821u),false),new());
        (Scene Scene,MapWindow Area) Build(int ax,int ay,int width,int height,bool protectedLanding=false)
        {
            var window=new MapWindow(ax,ay,width,height);
            var plate=new SewerGrate(SewerCliff.GrateLeft-ax,SewerCliff.GrateTop-ay,Ink);
            var ink=new SpriteProfiles(width,height){SewerCliff=new(plate,relief)};
            ink.SewerGrates.Add(plate);
            var data=new TileInfo[width*height/256];
            if(protectedLanding)data[(1584-ay)/16*(width/16)+(1536-ax)/16]=new(false,SurfaceZ:7);
            var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:data,Area:window)
                {Profiles=ink,Reconstruction=Reconstruction.Game};
            return (new Scene(frame),window);
        }
        var wide=Build(1456,1504,128,112);
        var side=Build(1488,1568,16,32);
        var right=Build(1520,1552,48,64);
        var controlled=Build(1456,1504,128,112,true);
        static (float Height,bool Wall) At((Scene Scene,MapWindow Area) frame,int x,int y)
        {
            var p=frame.Scene;
            int i=(y-frame.Area.Y)*frame.Area.Width+x-frame.Area.X;
            return (p.Terrain!.Height(i),p.Terrain.IsFace(i));
        }
        check(new[]{side,right}.All(crop=>Enumerable.Range(crop.Area.X,crop.Area.Width)
              .All(u=>Enumerable.Range(crop.Area.Y,crop.Area.Height).All(v=>At(wide,u,v)==At(crop,u,v)))),
              "the native sewer face and iron keep identical depths when the grate center and crest leave the crop");
        check(At(wide,1500,1510)==(Reconstruction.Game.CliffRise,false) && At(wide,1488,1554).Wall &&
              At(wide,1506,1603)==(0,false) && At(controlled,1538,1588)==(7,false),
              "the sewer shoulder stays solid above its level apron and leaves authored surface heights in place");
    }
    static void CliffLighting(Action<bool,string> check)
    {
        const int width=80,height=176,toe=128;
        var tiles=new TileInfo[width*height/256];
        var profile=new SpriteProfiles(width,height);
        for(int col=0;col<width/16;col++)
            tiles[(toe/16-1)*(width/16)+col]=new(false,CliffFoot:544);
        for(int x=0;x<width;x++)
        for(int y=toe-60;y<toe;y++)
            profile.Stone(x,y,(byte)(x%2==0?36:210));
        var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:tiles){Profiles=profile};
        var scene=new Scene(frame);
        var light=new Lighting(scene);
        int row=toe-28,column=24,index=row*width+column;
        var hit=scene.Pick(column,row);
        check(scene.Terrain!.Traced(index) && hit.Normal==Vector3.UnitY &&
            scene.Blockers[(toe-1)*width+column]==60 &&
            scene.Blockers[toe*width+column]==0,
            "the traced cliff seals its last rock cell and leaves the air-side cell empty");
        int underLip=(toe-3)*width+column;
        bool BlockedAt(float z)=>scene.Blocks(underLip,z,-1) || scene.Terrain.BlocksFloor(underLip,z);
        check(BlockedAt(56) && !BlockedAt(26) && BlockedAt(.25f),
            "the lip and the stone toe cast independently across the open space between them");
        float FromWall(Vector3 ray)=>light.Visibility(hit.Owner,column,hit.Point.Y-.5f,hit.Point.Z,ray,0,hit.Normal);
        check(FromWall(new(22,1.25f,0))==1 && FromWall(new(22,-5,0))==0,
            "a grazing lantern illuminates the flat face while rock blocks the ray behind it");
        var sun=new Sunlight(scene);
        var sky=Sky.Interior with { Direction=Vector3.Normalize(new Vector3(1,.07f,.12f)) };
        check(sun.Visibility(index,sky)==1 &&
              sun.Visibility((toe+2)*width+column,sky with {Direction=Vector3.Normalize(new Vector3(0,-1,.2f))})==0,
            "the exposed wall sees directional light and the lip casts onto the lower approach");
        check(light.Visibility(-1,column,toe+1,0,new(0,-2.85f,0),0)==0 &&
              light.Visibility(-1,column,toe+1,0,new(0,2.25f,0),0)==1,
            "a nearby lantern cannot jump across a thin cliff edge");
        var detailed=Vector3.Normalize(new Vector3(.75f,1,.3f));
        check(Lighting.CliffIncidence(Vector3.UnitY,detailed,
                Vector3.Normalize(new Vector3(1,-.04f,0)))==0 &&
              Lighting.CliffIncidence(Vector3.UnitY,detailed,
                Vector3.Normalize(new Vector3(1,.34f,0)))>.5f,
            "painted relief catches front light without lighting the back of the cliff");

        var window=new LightWindow(width,height)
            {View=new(0,0,width,height,column,row),Sky=Sky.Interior};
        light.RenderLive(window);
        uint litScale=window.Scale[index],litGlow=window.Emit[index];
        var actor=new Cutout(column,130,5,28);
        for(int y=104;y<130;y++)
        for(int x=column-2;x<=column+2;x++)
            actor.Paint(x,y);
        light.ComposeLive(window,new[]{actor});
        check(window.Scale[index]!=litScale && window.Lamp[index]>0 && !actor.Covers(column,row),
            "one moving silhouette casts a shadow onto the cliff behind it");
        light.ComposeLive(window,Array.Empty<Cutout>());
        check(window.Scale[index]==litScale && window.Emit[index]==litGlow,
            "moving away restores the cliff's exact light without rebuilding the terrain");
    }

    static void IslandOutletBank(Action<bool,string> check)
    {
        var rock=new Dictionary<(int,int),int>
        {
            [(30,51)]=443,[(31,51)]=1817,[(34,51)]=1820,[(35,51)]=542,
            [(31,52)]=758,[(34,52)]=760,[(31,53)]=779,[(34,53)]=782,
            [(32,56)]=302,[(33,56)]=303
        };
        for(int x=31;x<=34;x++)
        for(int y=48;y<=50;y++)rock[(x,y)]=1742+x-31+25*(y-48);
        int Rock(int x,int y)=>rock.GetValueOrDefault((x,y),-1);
        int Ground(int x,int y)=>x is 31 or 34 && y is 52 or 56?1246:-1;
        int Board(int x,int y)=>y==53 && x is 32 or 33?937+x-32:-1;
        check(IslandOutlet.Native(Rock,Ground,Board) &&
              !IslandOutlet.Native(Rock,Ground,(_,_)=>-1) &&
              !IslandOutlet.Native((x,y)=>(x,y)==(33,56)?302:Rock(x,y),Ground,Board),
            "the outlet bank requires the native arch, dock sides, and split southern end");

        const int w=224,h=224;
        Scene View(int ox,int oy,bool fit,bool trail=false)
        {
            var tiles=new TileInfo[w*h/256];
            var owners=new int[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int u=(x+ox)/16,v=(y+oy)/16;
                bool wet=u is >=31 and <=34 && (v is >=52 and <=55 || v==56 && u is 31 or 34);
                int? height=(u,v)==(28,54)?17:null;
                tiles[y/16*(w/16)+x/16]=new(wet,SurfaceZ:height,
                    QuarryLanding:!wet && height==null,IslandOutlet:fit && IslandOutlet.Covers(u,v),
                    IslandTrailReturn:trail && IslandTrailReturn.Covers(u,v));
                if(wet)owners[y*w+x]=1;
            }
            return new(new Frame(w,h,new byte[3*w*h],owners,
                new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new MapWindow(ox,oy,w,h)){Profiles=new(w,h)});
        }
        var original=View(416,736,false);
        var shaped=View(416,736,true);
        var shifted=View(448,768,true);
        float Z(Scene s,int x,int y)=>s.Pick(x-s.Frame.Area.X,y-s.Frame.Area.Y).Point.Z;
        check(Z(original,495,864)==60 && Z(shaped,495,864)<0 &&
            Z(shaped,470,864)>Z(shaped,495,864) && Z(shaped,438,864)==60 &&
            Z(shaped,528,864)==-8 && Z(shaped,528,899)<10 && Z(shaped,528,940)==60 &&
            Z(shaped,450,866)==17 &&
            shaped.Terrain!.WaterPixels.SequenceEqual(original.Terrain!.WaterPixels),
            "both outlet banks and the southern tongue meet the stream without moving its water or custom ground");
        var land=shaped.Terrain!;
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(112,128,30));
        var orbit=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(shaped));
        orbit.Draw(shaped);
        var grades=Enumerable.Range(0,w*h).Where(land.OutletGrade).ToArray();
        var joined=View(416,736,true,true).Terrain!;
        check(grades.Any(i=>IslandTrailReturn.Covers((i%w+416)/16,(i/w+736)/16)) &&
            grades.All(i=>joined.OutletGrade(i) && joined.Corners(i)==land.Corners(i)),
            "the side of the upper cliff retains the water-side grade where both footprints meet");
        check(grades.Length>5000 && grades.All(i=>
        {
            int x=i%w,y=i/w;
            var c=land.Corners(i);
            return c.C+1>=c.B-.001f && c.D+1>=c.A-.001f &&
                orbit.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(shaped.Pick(x,y).Point,p)<.009f &&
                (x<32 || y<32 || Math.Abs(p.Z-Z(shifted,x+416,y+736))<.001f);
        }),"the outlet slopes keep their depth and game-camera projection across capture origins");
    }

    static void IslandJungleForeground(Action<bool,string> check)
    {
        var tiles=new Dictionary<(int,int),int>
        {
            [(28,57)]=19,[(29,57)]=20,[(30,57)]=21,[(31,57)]=22,
            [(30,58)]=53,[(31,58)]=54,[(31,59)]=86,[(32,59)]=85,[(32,60)]=17,
            [(34,60)]=17,[(32,61)]=194
        };
        int Tile(int x,int y)=>tiles.GetValueOrDefault((x,y),-1);
        var border=IslandJungleArt.Foreground(Tile);
        check(border is {Count:9} && !border.ContainsKey((34,60)) && !border.ContainsKey((32,61)) &&
            IslandJungleArt.Foreground((x,y)=>(x,y)==(31,58)?52:Tile(x,y))==null,
            "the foreground fit follows the connected native jungle border and leaves other palms alone");
        tiles[(54,32)]=19;tiles[(54,33)]=51;tiles[(54,34)]=83;
        tiles[(55,33)]=52;tiles[(53,33)]=50;tiles[(52,33)]=49;
        for(int y=35;y<=38;y++)tiles[(54,y)]=17;
        tiles[(54,39)]=115;tiles[(54,40)]=147;tiles[(54,41)]=17;tiles[(54,42)]=17;
        tiles[(54,43)]=17;
        var east=IslandJungleArt.Foreground(Tile)!;
        check(east.ContainsKey((54,42)) && east.ContainsKey((28,57)) &&
            !east.ContainsKey((54,43)) &&
            !IslandJungleArt.Foreground((x,y)=>(x,y)==(52,33)?-1:Tile(x,y))!.ContainsKey((54,42)),
            "the attached canopy above the tent has its own native layer signature and stops above the tent");
        tiles[(69,8)]=49;tiles[(68,9)]=49;tiles[(67,10)]=49;tiles[(67,12)]=113;tiles[(67,14)]=177;
        tiles[(69,27)]=17;tiles[(68,29)]=17;tiles[(69,57)]=115;tiles[(69,75)]=179;
        tiles[(68,56)]=115;tiles[(63,56)]=115;tiles[(68,80)]=115;
        var fringe=IslandJungleArt.Foreground(Tile)!;
        check(fringe.GetValueOrDefault((68,56))==115 && fringe.GetValueOrDefault((69,27))==17 &&
            !fringe.ContainsKey((63,56)) && !fringe.ContainsKey((68,80)) &&
            !IslandJungleArt.Foreground((x,y)=>(x,y)==(69,75)?-1:Tile(x,y))!.ContainsKey((68,56)),
            "the east jungle edge uses native brush volume and keeps the dark fill out of terrain");
        check(IslandJungleArt.Crown(19,54,32)==IslandJungleArt.Crown(83,54,34),
            "the three rows of the tent's island-atlas foliage share a crown");
        var crown=IslandJungleArt.Crown(19,28,57);
        check(crown==IslandJungleArt.Crown(54,31,58) && crown==IslandJungleArt.Crown(86,31,59) &&
            IslandJungleArt.Matte(30,30,30) && !IslandJungleArt.Matte(24,43,22),
            "the three painted rows share one crown and the neutral fill has no shape");

        const int w=32,h=32,i=16*w+16;
        var rgb=new byte[w*h*3];
        Array.Fill(rgb,(byte)30,i*3,3);
        var underlay=new uint[w*h];
        underlay[i]=0xff306820;
        var world=new WorldGeometry {Jungle=new JunglePaint[w*h]};
        world.Jungle[i]=JunglePaint.Matte;
        var frame=new Frame(w,h,rgb,new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:new TileInfo[4],Underlay:underlay){World=world};
        var scene=new Scene(frame);
        var pixels=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(16,16,0));
        var view=new Survey(w,h,new(0,45),false,pixels,null,lens,Survey.Prepare(scene));
        view.Draw(scene);
        check(pixels[i]==0xff1e1e1e && scene.Blockers[i]==0 && view.SurfaceAt(16,16) is Vector3 projected && Math.Abs(projected.Z)<.001f &&
            OrbitArt.Sample(scene,-1,null,16,16)==underlay[i],
            "the matte keeps the original camera color while the orbit uses the ground beneath it");

        var owners=new int[w*h];
        owners[i]=1;
        var low=new Sprite(Kind.Box,8,8,16,16);
        var twoProps=new Scene(frame with {Owner=owners,Sprites=new[]{frame.Sprites[0],low,low with {Level=8}}});
        view=new Survey(w,h,new(0,45),false,pixels,null,lens,Survey.Prepare(twoProps));
        world.Jungle[i]=JunglePaint.None;
        view.Draw(twoProps);
        var near=view.SurfaceAt(16,16);
        world.Jungle[i]=JunglePaint.Crown;
        view.Draw(twoProps);
        check(near is Vector3 overlap && view.SurfaceAt(16,16) is Vector3 foreground &&
            overlap.Z>foreground.Z && Vector3.Distance(foreground,twoProps.Pick(16,16).Point)<.001f,
            "the original camera follows the native foreground order through intersecting volumes");
        world.Jungle[i]=JunglePaint.None;
        world.CavernPlants=new() {2};
        view.Draw(twoProps);
        check(view.SurfaceAt(16,16) is Vector3 belowShrub &&
            Vector3.Distance(belowShrub,twoProps.Pick(16,16).Point)<.001f,
            "a rooted cliff shrub cannot obscure a neighbouring pixel painted on the rock");
    }

    static void IslandCavernWall(Action<bool,string> check)
    {
        int Back(int x,int y)=>(x,y) switch {(40,20)=>1107,(40,24)=>1212,_=>-1};
        int Wall(int x,int y)=>(x,y) switch {(38,20)=>1082,(43,20)=>1087,(38,23)=>541,(43,23)=>538,_=>-1};
        int Front(int x,int y)=>(x,y) switch {(39,19)=>1043,(42,19)=>1046,(39,20)=>1075,(42,20)=>1078,_=>-1};
        check(IslandCavern.Native(Back,Wall,Front) && !IslandCavern.Native(Back,Wall,(_,_)=>-1) &&
            IslandCavern.Stone(475) && IslandCavern.Stone(1043) && !IslandCavern.Stone(1107) &&
            !IslandCavern.Stone(301) && IslandCavern.Attached(600),
            "the native cliff, lintel, dark floor and loose plants have different roles");
        int ShrubFront(int x,int y)=>y==24 && x is 37 or 38?269+x-37:-1;
        int ShrubBase(int x,int y)=>y==25 && x is 37 or 38?301+x-37:-1;
        check(IslandCavern.ShrubTile(37,24,ShrubFront,ShrubBase) &&
            IslandCavern.ShrubTile(38,25,ShrubFront,ShrubBase) &&
            !IslandCavern.ShrubTile(38,25,ShrubFront,(_,_)=>-1) &&
            IslandCavern.Shrub(269,37,24)==IslandCavern.Shrub(302,38,25),
            "the four matched shrub tiles share one rooted silhouette without merging nearby plant paint");

        const int w=96,h=128,ox=38*16,oy=17*16;
        var world=new WorldGeometry {CavernPaint=new bool[w*h]};
        var owners=new int[w*h];
        var tiles=new TileInfo[w*h/256];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            bool portal=x>=16 && x<80;
            bool stone=y<(portal?42:98);
            tiles[y/16*(w/16)+x/16]=new(false,CliffOpening:portal && y>=32,IslandCavern:true);
            owners[i]=stone?1:0;
            world.CavernPaint[i]=stone;
        }
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Ridge,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(ox,oy,w,h)){World=world});
        var land=scene.Terrain!;
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(48,64,35)),Survey.Prepare(scene));
        view.Draw(scene);
        var wall=scene.Pick(48,40).Point;
        var door=scene.Pick(48,52).Point;
        check(wall.Z>30 && door.Z==0 && land.CavernCourse(40*w+48) && land.CutGround(52*w+48) &&
            view.SurfaceAt(48,40) is Vector3 rock && Vector3.Distance(rock,wall)<.009f &&
            view.SurfaceAt(48,52) is Vector3 floor && Vector3.Distance(floor,door)<.009f,
            "the continuous stone lintel keeps native projection and leaves the opening beneath it clear");
        check(Enumerable.Range(0,w*h).Where(land.CavernCourse).All(i=>
        {
            var c=land.Corners(i);
            return c.B<=1+c.C+.001f && c.A<=1+c.D+.001f;
        }) && IslandCavern.RockHeight(600,180)<240,
            "the photographed rock fits a single bounded surface without reversing rows");
    }

    static void IslandShoreOpening(Action<bool,string> check)
    {
        int Back(int x,int y)=>(x,y) switch {(58,15)=>68,(62,17)=>34,_=>-1};
        int Wall(int x,int y)=>(x,y) switch
        {
            (58,13)=>836,(58,14)=>900,(59,14)=>833,(62,15)=>869,(63,16)=>900,(66,16)=>835,_=>-1
        };
        check(IslandNortheast.Native(Back,Wall) && !IslandNortheast.Native(Back,(_,_)=>900) &&
            IslandNortheast.SandLip(833) && IslandNortheast.SandLip(869) && !IslandNortheast.SandLip(866) &&
            IslandNortheast.Opening(57,15) && !IslandNortheast.Opening(57,18),
            "northeast open air is bounded by the original island sand contour");
        var palm=IslandNortheast.Palm(433,57,8,0,0);
        var shift=IslandNortheast.Palm(564,60,2,0,10);
        check(palm is {X:57,Y:8,Width:4,Rows:5} && shift==(palm.Value with {Y=-2}) &&
            IslandNortheast.Palm(564,60,13,0,0)==null,
            "palm tiles share one rooted crown even when the viewport clips its top");

        const int w=64,h=64;
        var tiles=new TileInfo[16];
        Array.Fill(tiles,new(false,IslandCavern:true,IslandShore:true));
        var world=new WorldGeometry {OrbitMatte=new bool[w*h],CavernPaint=new bool[w*h]};
        var data=new byte[w*h*3];
        var owners=new int[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            world.OrbitMatte[i]=y<32;
            world.CavernPaint[i]=x<20 && y<32;
            data[i*3]=(byte)(x+100);
            if(world.CavernPaint[i])owners[i]=1;
        }
        var scene=new Scene(new Frame(w,h,data,owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Ridge,0,0,20,32)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(54*16,8*16,w,h)){World=world});
        var land=scene.Terrain!;
        var pixels=new uint[w*h];
        var view=new Survey(w,h,new(0,45),false,pixels,null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(32,32,20)),Survey.Prepare(scene),paint:true);
        view.Draw(scene);
        int sky=8*w+32;
        check(land.OrbitBackdropAt(32,8) && !land.OrbitBackdropAt(8,8) && !land.OrbitBackdropAt(32,40) &&
            view.SurfaceAt(32,8)==null && view.SurfaceAt(8,8)!=null && view.SurfaceAt(32,40)!=null &&
            pixels[sky]==OrbitArt.Rgb(scene.Frame,sky) &&
            land.CavernRoot(21,19)==land.Height(18*w+19) && land.CavernRoot(32,19)==null,
            "the open sky has no floor depth and keeps its color behind the solid cavern and sand");
    }

    static void IslandEastGrass(Action<bool,string> check)
    {
        int Back(int x,int y)=>x is 64 or 65 or 69?y==35?175:y==39?326:-1:-1;
        int Wall(int x,int y)=>x==65 && y is >=53 and <=58
            ?new[]{291,316,341,366,391,416}[y-53]:-1;
        check(IslandNortheast.GrassShelf(Back,Wall) && !IslandNortheast.GrassShelf(Back,(_,_)=>391) &&
            IslandNortheast.EastShelf(65,52) && !IslandNortheast.EastShelf(65,53) &&
            IslandNortheast.EastShelf(66,53),
            "the east shelf follows matching native grass and the stone return");

        const int w=96,h=160,ox=64*16,oy=51*16;
        var art=new SpriteProfiles(w,h);
        var tiles=new TileInfo[w*h/256];
        for(int y=0;y<h/16;y++)
        for(int x=0;x<w/16;x++)
            tiles[y*(w/16)+x]=new(false,SurfaceZ:x==0?(y<6?90:0):null,
                IslandEastShelf:IslandNortheast.EastShelf(x+ox/16,y+oy/16),
                IslandEastReturn:IslandNortheast.GrassReturn(x+ox/16,y+oy/16,y%2==0?391:416));
        for(int y=96;y<h;y++)
        for(int x=17+(y%3==1?1:0);x<32;x++)
            art.Stone(x,y,88,x>24);
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(ox,oy,w,h)){Profiles=art});
        var land=scene.Terrain!;
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(48,64,90)),Survey.Prepare(scene));
        view.Draw(scene);
        check(land.Support(15,17)==90 && land.Support(16,17)==120 &&
            land.Support(45,32)==120 && land.Support(45,64)==90 && land.Support(45,96)==60 &&
            land.Support(31,90)==0,
            "the covered return connects the grass levels and leaves explicit nearby heights alone");
        check(Enumerable.Range(32,64).All(y=>
        {
            var hit=scene.Pick(45,y).Point;
            return land.IsRamp(y*w+45) && view.SurfaceAt(45,y) is Vector3 fit &&
                Vector3.Distance(hit,fit)<.009f;
        }),"the covered east return has no projection reversals across either incline endpoint");
        int face=118*w+21;
        check(land.GradedCourse(face) && land.FaceNormal(face).X<-.9f &&
            land.Height(118*w+16)<=2 && land.Height(118*w+31)>=59 &&
            view.SurfaceAt(21,118) is Vector3 side && Vector3.Distance(side,scene.Pick(21,118).Point)<.009f,
            "the painted left face rises from the lower sand to the east terrace");

    }

    static void IslandSandGrades(Action<bool,string> check)
    {
        int Tile(int x,int y)=>y switch
        {
            28 when x is >=37 and <=43=>new[]{66,65,67,39,64,66,98}[x-37],
            32 when x==39=>99,
            32 when x==41=>96,
            _=>72
        };
        check(IslandSandCrossing.Native(Tile,(_,_)=>true) &&
            !IslandSandCrossing.Native(Tile,(x,y)=>(x,y)!=(39,29)) &&
            !IslandSandCrossing.Native((x,y)=>(x,y)==(38,28)?72:Tile(x,y),(_,_)=>true) &&
            !IslandSandCrossing.Ground(38,31,351) && !IslandSandCrossing.Ground(38,38,72),
            "only the native open sand crossing receives the grade");

        const int row=29*16;
        int[] joins={592,624,688};
        var height=IslandSandCrossing.Height;
        check(joins.All(x=>height(x,row,IslandSandCrossing.Level(x-1))==
                           height(x,row,IslandSandCrossing.Level(x))) &&
            height(560,row,180)==180 && height(656,row,60)==60 && height(720,row,120)==120 &&
            joins.All(x=>height(x,38*16,IslandSandCrossing.Level(x))==IslandSandCrossing.Level(x)),
            "the sand slopes connect across the former steps and meet the existing landings");

        float minProjectedStep=float.MaxValue;
        for(int x=560;x<=720;x++)
        for(int y=368;y<608;y++)
        {
            int west=IslandSandCrossing.Level(x-1),east=IslandSandCrossing.Level(x);
            minProjectedStep=Math.Min(minProjectedStep,1+height(x,y+1,west)-height(x,y,west));
            minProjectedStep=Math.Min(minProjectedStep,1+height(x,y+1,east)-height(x,y,east));
        }
        check(minProjectedStep>.29f,"all approach grades preserve the order of source rows");
        const int w=16,h=32;
        var tiles=new TileInfo[]{new(false,SurfaceZ:80),new(false,SurfaceZ:20,IslandSandCrossing:true)};
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(688,624,w,h)));
        var mesh=Survey.Prepare(scene);
        check(IslandSandCrossing.TurnRow(688,640) && IslandSandCrossing.TurnRow(703,640) &&
            !IslandSandCrossing.TurnRow(704,640) && !IslandSandCrossing.TurnRow(688,641) &&
            !mesh.Ground.Any(q=>q.A.Y-q.A.Z==16 && q.B.Y-q.B.Z==16 &&
                q.C.Y-q.C.Z==16 && q.D.Y-q.D.Z==16 && q.A.Z!=q.D.Z),
            "the painted return lip has no face extruded down the camera ray");
    }

    static void IslandTrailWall(Action<bool,string> check)
    {
        int Stone(int x,int y)=>x==38?y switch
        {
            >=38 and <=46=>y%2==0?419:394, 47=>444, 48=>469, 49=>494, 50=>519, 51=>544, _=>-1
        }:-1;
        int Front(int x,int y)=>(x,y)==(38,37)?438:-1;
        int Sand(int x,int y)=>x==39?72:-1;
        bool Walk(int x,int y)=>x==39;
        check(IslandTrailReturn.Native(Stone,Front,Sand,Walk) &&
            !IslandTrailReturn.Native((x,y)=>y==42?307:Stone(x,y),Front,Sand,Walk) &&
            !IslandTrailReturn.Native(Stone,Front,Sand,(x,y)=>Walk(x,y) && y!=46),
            "the side return requires the intact turf and rock sequence and adjacent walkable sand");

        const int w=64,h=304,ox=592,oy=560;
        Scene View(bool fit)
        {
            var tiles=new TileInfo[w*h/256];
            var art=new SpriteProfiles(w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int col=(ox+x)/16,row=(oy+y)/16;
                bool side=col==38;
                tiles[y/16*(w/16)+x/16]=new(false,SurfaceZ:col==37?60:null,
                    CliffFoot:side && row==51?544:0,Walkable:col==39,
                    IslandTrailReturn:fit && IslandTrailReturn.Covers(col,row));
                if(side && (ox+x)%16<15)art.Stone(x,y,99,(ox+x)%16<9);
            }
            return new(new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new(ox,oy,w,h)){Profiles=art});
        }
        var original=View(false);
        var fitted=View(true);
        int y=700-oy;
        check(original.Pick(30,y).Point.Z==60 && fitted.Pick(22,y).Point.Z==60 &&
            fitted.Pick(29,y).Point.Z is >0 and <30 && fitted.Pick(31,y).Point.Z==0 &&
            fitted.Pick(40,y).Point.Z==0 && fitted.Pick(6,y).Point.Z==60,
            "the painted side descends inside its own tile and both walkable planes keep their levels");
        var orbit=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(32,144,20)),Survey.Prepare(fitted));
        orbit.Draw(fitted);
        var land=fitted.Terrain!;
        var wall=Enumerable.Range(0,w*h).Where(i=>land.GradedCourse(i) &&
            land.Tile(i%w,i/w).IslandTrailReturn).ToArray();
        check(wall.Length>700 && wall.All(i=>
        {
            var c=land.Corners(i);
            return c.B<=1+c.C+.001f && c.A<=1+c.D+.001f &&
                orbit.SurfaceAt(i%w,i/w) is Vector3 q && Vector3.Distance(q,fitted.Pick(i%w,i/w).Point)<.009f;
        }),"the cut wall is continuous and keeps exact projection at the game angle");
    }

    static void WaterfallArch(Action<bool,string> check)
    {
        const int w=144,h=192,c=w/16,row=8,start=3;
        var tiles=new TileInfo[c*h/16];
        var course=new Dictionary<(int,int),int>();
        int Art(int x,int y)=>course.GetValueOrDefault((x,y),-1);
        for(int x=0;x<4;x++)
        for(int y=0;y<3;y++)course[(start+x,row-3+y)]=1742+y*25+x;
        course[(start-1,row)]=443;
        course[(start,row)]=1817;
        course[(start+3,row)]=1820;
        course[(start+4,row)]=542;
        var marks=Enumerable.Range(start-1,5).Select(x=>Terrain.WaterfallArch(x,row,Art)).ToArray();
        check(marks.SequenceEqual(new byte[]{1,2,3,4,5}) &&
            SpriteProfiles.RockTile(1742) && SpriteProfiles.RockTile(1820),
            "the authored waterfall opening and its five cliff columns share one course");
        course.Remove((start+2,row-2));
        check(Enumerable.Range(start-1,5).All(x=>Terrain.WaterfallArch(x,row,Art)==0),
            "a missing section of the waterfall art does not lift the adjacent ground");
        int Tile(int x,int y)=>y*c+x;
        tiles[Tile(start-2,row+1)]=new(false,CliffFoot:442);
        tiles[Tile(start+4,row)]=new(false,CliffFoot:542);
        for(int i=0;i<marks.Length;i++)
            tiles[Tile(start-1+i,row)]=new(i is 2 or 3,ArchFoot:marks[i]);
        var owners=new int[w*h];
        var paint=new SpriteProfiles(w,h);
        for(int y=80;y<140;y++)
        for(int x=32;x<112;x++)
            if((y<128 || x<64 || x>=96) && (y<126 || x<73 || x>=89))paint.Stone(x,y,120);
        for(int y=128;y<144;y++)
        for(int x=64;x<96;x++)owners[y*w+x]=1;
        var frame=new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles){Profiles=paint};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        check(Enumerable.Range(32,80).All(x=>land.Level(x,70)==60) &&
            Enumerable.Range(65,30).All(x=>land.Height(136*w+x)==Terrain.DefaultWater),
            "the cliff course supports a level upper shelf and leaves water in the opening");
        var camera=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(72,120,0)),Survey.Prepare(scene));
        camera.Draw(scene);
        check(Enumerable.Range(44,61).All(x=>Enumerable.Range(81,62).All(y=>
            camera.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.005f)),
            "the waterfall arch projects to the same cliff and water contacts in orbit and gameplay");

        const int stoneX=65,stoneY=130;
        int face=stoneY*w+stoneX,liquid=136*w+72;
        paint.Stone(stoneX,stoneY,120);
        var ink=Enumerable.Repeat(0xffde9f38u,w*h).ToArray();
        ink[face]=0xff2f6290;
        owners[face]=0;
        var coast=new ShoreTile?[tiles.Length];
        var pool=new ShoreTile(Terrain.DefaultWater,Enumerable.Repeat((float)Terrain.DefaultWater,18*18).ToArray());
        coast[Tile(4,8)]=pool;
        coast[Tile(5,8)]=pool;
        var fittedFrame=frame with {Underlay=ink,World=new(){Coast=coast}};
        var fitted=new Scene(fittedFrame);
        var mesh=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(72,120,0)),Survey.Prepare(fitted));
        mesh.Draw(fitted);
        check(fitted.Terrain!.WaterfallRock(face) && fitted.Height[face]>0 &&
            mesh.SurfaceAt(stoneX,stoneY) is Vector3 crest && Math.Abs(crest.Z-fitted.Height[face])<.005f &&
            fitted.Height[liquid]==Terrain.DefaultWater && !fitted.Terrain.WaterfallRock(liquid),
            "a fitted water tile preserves the stone courses overhead and keeps the visible opening level");
    }

    static void IslandTentCliff(Action<bool,string> check)
    {
        const int width=144,height=192,columns=width/16,left=2,toe=6,right=left+5;
        var rock=new Dictionary<(int,int),int>();
        var tent=new Dictionary<(int,int),int>();
        var front=new Dictionary<(int,int),int>();
        for(int r=0;r<4;r++)rock[(left,toe-4+r)]=441+25*r;
        foreach(var (col,id) in new[]{(1,446),(2,468),(3,467),(4,290),(5,291)})
            rock[(left+col,toe-3)]=id;
        foreach(var (col,id) in new[]{(1,1167),(2,1168),(3,1169),(4,1268),(5,1269)})
            tent[(left+col,toe-1)]=id;
        foreach(var (col,id) in new[]{(0,1198),(1,1199),(2,1200),(4,1202),(5,1203)})
            tent[(left+col,toe)]=id;
        front[(right,toe-1)]=441;front[(right,toe)]=466;
        rock[(right,toe+3)]=541;
        int Foot(int x,int y)=>Terrain.OverlaidTentFoot(x,y,
            (a,b)=>rock.GetValueOrDefault((a,b),-1),
            (a,b)=>tent.GetValueOrDefault((a,b),-1),
            (a,b)=>front.GetValueOrDefault((a,b),-1));
        int[] near=Enumerable.Range(left,6).Select(x=>Foot(x,toe)).ToArray();
        check(near.SequenceEqual(new[]{541,542,542,542,365,0}) && Foot(right,toe+3)==541,
            "the visible stone cheeks and native tent recover both cliff foot rows");
        front.Remove((right,toe));
        check(Enumerable.Range(left,6).All(x=>Foot(x,toe)==0) && Foot(right,toe+3)==0,
            "partial tent artwork cannot raise a different approach");
        front[(right,toe)]=466;
        tent[(left+3,toe)]=1201;
        check(Foot(left,toe)==0 && Foot(right,toe+3)==0,
            "a filled entrance does not match the native cliff behind the office tent");
        tent.Remove((left+3,toe));

        var tiles=new TileInfo[columns*height/16];
        for(int x=left;x<right;x++)
        {
            bool passage=x==left+3;
            tiles[toe*columns+x]=new(false,CliffFoot:Foot(x,toe),Walkable:passage,CliffOpening:passage);
        }
        tiles[(toe+3)*columns+right]=new(false,CliffFoot:Foot(right,toe+3));
        var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),Tiles:tiles);
        var scene=new Scene(frame);
        var terrain=scene.Terrain!;
        check(Enumerable.Range(left*16,96).All(x=>terrain.Level(x,35)==60) &&
              Enumerable.Range(toe*16,32).All(y=>terrain.Support((left+3)*16+8,y)==0) &&
              terrain.Support((left+3)*16+8,(toe+2)*16+8)==0,
            "the tent's raised shelf joins the eastern wall above a flat entrance approach");
        var view=new Survey(width,height,new(0,45),false,new uint[width*height],null,
            OrbitLens.FromGame(width,height,Vector2.Zero,new(right*16,90,0)),Survey.Prepare(scene));
        view.Draw(scene);
        check(Enumerable.Range(left*16,96).All(x=>Enumerable.Range(35,130).All(y=>
            view.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.005f)),
            "both tent-side cliff rows keep the painted game camera projection");
    }

    static void TaperedTerrace(Action<bool,string> check)
    {
        const int w=160,h=224,columns=w/16,west=4,top=7,foot=top+3;
        var cells=new Dictionary<(int,int),int>();
        for(int row=0;row<4;row++)
        {
            cells[(west-1,top+row)]=468+25*row;
            for(int col=0;col<=row;col++)cells[(west+col,top+row)]=470+25*row+col;
        }
        int Art(int x,int y)=>cells.GetValueOrDefault((x,y),-1);
        check(Enumerable.Range(0,4).All(i=>CliffTaper.Foot(545+i,west+i,foot,Art)==i+1),
            "the whole authored diagonal return is decoded at all four foot tiles");
        int Incomplete(int x,int y)=>(x,y)==(west+1,top+1)?-1:Art(x,y);
        int Detached(int x,int y)=>x==west-1?-1:Art(x,y);
        check(CliffTaper.Foot(545,west,foot,Incomplete)==0 &&
            CliffTaper.Foot(545,west,foot,Detached)==0,
            "a partial tile pattern or detached trim cannot raise an entire plateau");
        var tiles=new TileInfo[columns*h/16];
        for(int x=west;x<west+4;x++)
        {
            tiles[foot*columns+x]=new(false,TaperFoot:CliffTaper.Foot(545+x-west,x,foot,Art));
            tiles[5*columns+x]=new(false,CliffFoot:543);
        }
        tiles[foot*columns+west-1]=new(false,CliffFoot:543);
        tiles[5*columns+west-1]=new(false,CliffFoot:543);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles));
        var land=scene.Terrain!;
        static bool Near(float a,float b)=>Math.Abs(a-b)<.001f;
        check(Enumerable.Range(64,64).All(x=>Near(land.Height(105*w+x),CliffTaper.Rise(x-64)-.46875f) &&
            Near(land.Height(24*w+x),CliffTaper.Rise(x-64)+60-.46875f)) &&
            land.Height(105*w+63)==60 && land.Height(105*w+128)==0,
            "the complete return slopes down to level ground and carries the same grade into the upper course");
        check(scene.Pick(80,103).Normal.X>.65f && scene.Pick(80,103).Normal.Z>.65f &&
            scene.Pick(80,165).Normal==Vector3.UnitY,
            "the inclined crest leans sideways while its rock interior drops vertically");
        var pivot=OrbitLens.FromGame(w,h,Vector2.Zero,new(88,130,32));
        var headOn=new Survey(w,h,new(0,45),false,new uint[w*h],null,pivot,Survey.Prepare(scene));
        headOn.Draw(scene);
        check(Enumerable.Range(32,151).All(y=>Enumerable.Range(60,73).All(x=>
                headOn.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,scene.Pick(x,y).Point)<.003f)),
            "the graded foundation and the two cliff courses align at the original camera angle");
        foreach(var yaw in new[]{-48,48})
        {
            var rotated=new Survey(w,h,new(yaw,45),false,new uint[w*h],null,pivot);
            rotated.Draw(scene);
            var visible=Enumerable.Range(109,30).SelectMany(y=>Enumerable.Range(72,24)
                .Select(x=>rotated.SurfaceAt(x,y))).OfType<Vector3>().ToArray();
            check(visible.Length>0 && visible.All(p=>float.IsFinite(p.Z)) &&
                !Survey.Prepare(scene).Ground.Any(p=>p.Unpainted && p.RockSide),
                $"the inclined wall at yaw {yaw} uses only the painted surface");
        }
    }
    static void MountainTrailCheeks(Action<bool,string> check)
    {
        const int width=128,left=96;
        var stone=new CliffReliefField(StairCliffBank.Width,StairCliffBank.Height,
            (x,y)=>(y<76?(x%7<3?0xff5a5145u:0xff30283bu):0,false),new());
        var west=new StairCliffBank(left,true,stone);
        var east=new StairCliffBank(MountainTrailSteps.Right,false,stone);
        Terrain Build(int top,int height)
        {
            var tiles=new TileInfo[width*height/256];
            int columns=width/16;
            var site=MountainTrailSteps.Stair;
            for(int y=0;y<height/16;y++)
            for(int x=0;x<columns;x++)
                if(site.CoversTile(left/16+x,top/16+y))
                    tiles[y*columns+x]=new(false,NativeStair:site);
            var profiles=new SpriteProfiles(width,height);
            profiles.MountainTrailCliffs.Add(west);
            profiles.MountainTrailCliffs.Add(east);
            var frame=new Frame(width,height,new byte[width*height*3],new int[width*height],
                new[]{new Sprite(Kind.Ground,0,0,width,height)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new(left,top,width,height))
                {Profiles=profiles,Reconstruction=Reconstruction.Game};
            return new Scene(frame).Terrain!;
        }
        var map=Build(0,112);
        var crop=Build(16,80);
        const int tread=MountainTrailSteps.Left-left,far=MountainTrailSteps.Right-left;
        check(map.Level(tread-8,8)==60 && map.Level(far+8,8)==60 &&
            map.Corners(20*width+tread-1).B==map.Edges(20*width+tread).Top &&
            map.Corners(20*width+far).A==map.Edges(20*width+far-1).Top &&
            map.Support(tread,48)==0 && map.Level(tread-8,84)==0,
            "the Mountain stone cheeks meet the original ramp without obstructing the lower trail");
        check(map.ReturnDetail(16*width+tread-2) is { } sections &&
            crop.ReturnDetail(tread-2) is { } clipped && sections.SequenceEqual(clipped),
            "cropping the Mountain stair does not flatten the first row of its sculpted side");
    }

    static void GrassApproach(Action<bool,string> check)
    {
        const int w=192,h=240,first=5,row=9,crest=5;
        var geometry=new MapGeometry(w,h);
        const int right=first+3,center=first*16+23;
        for(int k=0;k<4;k++)
        {
            geometry.Register(294+25*k,first,row+k);
            geometry.Register(k==0?295:493+25*(k-1),first+1,row+k);
            geometry.Register(467+25*k,first+2,row+k);
            geometry.Register(k==0?291:k==3?341:316,right,row+k);
        }
        geometry.Register(439,first,crest);
        for(int x=first+1;x<=right;x++)geometry.Register(413,x,crest);
        geometry.TraceCorners();
        var owners=new int[w*h];
        var kinds=new List<Kind>{Kind.Ground};
        var sprites=new Dictionary<int,Sprite>();
        geometry.Join(owners,kinds,sprites);
        var tiles=Enumerable.Repeat(new TileInfo(false,Walkable:true),w*h/256).ToArray();
        int custom=3*w/16+first;
        tiles[custom]=new(false,SurfaceZ:4,Walkable:true);
        var rim=geometry.Approaches(tiles,sprites.Values)!;
        var world=new WorldGeometry{Rim=rim};
        var frame=new Frame(w,h,new byte[3*w*h],owners,kinds.Select((k,i)=>
            sprites.GetValueOrDefault(i,new Sprite(k,0,0,0,0))).ToArray(),Array.Empty<Vector2>(),Tiles:tiles,
            FarmCliffs:true){World=world};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        float Z(int y)=>scene.Pick(center,y).Point.Z;

        check(Enumerable.Range(20,45).All(y=>Z(y)==0) && Z(85)==32,
            "playable ground stays flat beside the elevated grass shelf");
        check(scene.Pick(first*16+8,56).Point.Z==4 &&
            scene.Pick(center,row*16+46).Form==Form.Cliff,
            "the flat ground leaves custom heights and the painted drop intact");
        var actor=new Cutout(center,92,1,8);
        actor.Paint(center,88);
        geometry.Seat(actor,rim);
        check(actor.Lift==0 && land.Support(center,92)==32 && scene.ActorHeight(actor,center,88)==35.5f,
            "the shelf provides one shared root height to moving and seated sprites");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(center,105,16));
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(scene));
        view.Draw(scene);
        check(Enumerable.Range(64,64).All(y=>view.SurfaceAt(center,y) is Vector3 p &&
                Vector3.Distance(p,scene.Pick(center,y).Point)<.004f),
            "the flat approach and raised shelf agree in the game projection");
        Array.Fill(tiles,new TileInfo(false,Walkable:false));
        check(geometry.Approaches(tiles,sprites.Values)==null,
            "an impassable painted rim remains a rock edge");
    }

    static void JoinedReturns(Action<bool,string> check)
    {
        const int w=96,h=352,cols=w/16;
        var tiles=new TileInfo[w*h/256];
        void Foot(int x,int y,int id)=>tiles[y*cols+x]=new(false,CliffFoot:id);
        // A straight wall rests just below the diagonal. The next
        // course down has a side return in the very same column.
        Foot(1,10,544);Foot(2,8,369);Foot(3,7,371);
        tiles[9*cols+2]=new(false,Side:-1);
        Foot(0,15,542);Foot(1,15,543);Foot(2,15,544);
        Foot(2,19,369);Foot(3,19,543);
        tiles[20*cols+2]=new(false,Side:-1);
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles);
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        check(land.Level(16,185)==60 && land.Level(40,185)==60 && land.Level(58,185)==60 &&
              land.Level(40,257)==0 && land.IsFace(280*w+58),
              "two attached front courses retain the shared landing without a raised side ribbon");
        var side=Enumerable.Range(64,108).SelectMany(y=>Enumerable.Range(32,16).Select(x=>y*w+x))
            .Where(land.GradedCourse).ToArray();
        check(side.Length>0 && side.All(i=> {
            var q=land.Corners(i);
            return q.D+1>=q.A-.0001f && q.C+1>=q.B-.0001f;
        }),"the upper bend connects both walls without folding its side bevel");
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(40,150,40)),Survey.Prepare(scene));
        view.Draw(scene);
        check(side.All(i=>view.SurfaceAt(i%w,i/w) is Vector3 p &&
              Vector3.Distance(p,scene.Pick(i%w,i/w).Point)<.003f),
              "the connected return follows its painted screen coordinates");
    }

}
