using System.Numerics;
using StardewPBR;

internal static class GeometryTests
{
    static void OverlappingShadows(Action<bool,string> check)
    {
        foreach(bool reversed in new[]{false,true})
        {
            var top=new byte[1];
            var owner=new int[1];
            var air=new Dictionary<int,(int Owner,float Bottom)>();
            var slots=new Dictionary<int,(int Owner,ShadowGap Gap)>();
            void Stamp(int id,float low,float high,ShadowGap gap=default)=>
                Structure.StampColumn(0,id,high,low,gap,top,owner,air,slots);
            if(reversed){Stamp(2,28,40);Stamp(1,20,35);}
            else {Stamp(1,20,35);Stamp(2,28,40);}
            check(top[0]==40 && air[0]==(2,20) && !slots.ContainsKey(0),
                "overlapping raised crowns leave the air below both crowns clear");
            Stamp(3,float.NegativeInfinity,12);
            check(!air.ContainsKey(0) && slots[0].Owner==2 && slots[0].Gap==new ShadowGap(12,20),
                "a low rock still casts its shadow below an overlapping canopy with an open gap above");
            Stamp(4,14,17);
            check(slots[0].Gap.Count==2 && slots[0].Gap.Contains(13) && slots[0].Gap.Contains(19) &&
                !slots[0].Gap.Contains(15),"disjoint foliage and scenery retain each remaining opening");
        }
    }

    static void Gorge(Action<bool,string> check)
    {
        int Back(int x,int y)=>x is 95 or 96?1648:
            x is 94 or 97?-1:1725+25*(y-24)+x-89;
        int Buildings(int x,int y)=>x is 95 or 96?1648:
            x is 94 or 97 || y is 25 or 28?1725+25*(y-24)+x-89:-1;
        int Front(int x,int y)=>x is 95 or 96?-1:
            y==24?1725+x-89:y==27?(x is 94 or 97?1850:1875)+x-89:-1;
        check(GorgeBridge.Broken(Back,Buildings,Front) &&
            !GorgeBridge.Broken(Back,(x,y)=>x==95 && y==26?1781:Buildings(x,y),Front) &&
            !GorgeBridge.Broken(Back,Buildings,(x,y)=>x==105 && y==24?-1:Front(x,y)),
            "both original broken bridge parts and their open center are required");
        check(GorgeBridge.BedTile(92,26,1778,-1) && GorgeBridge.BedTile(95,26,1648,1648) &&
            !GorgeBridge.BedTile(103,30,1648,1648) && !GorgeBridge.BedTile(100,25,1648,541) &&
            !GorgeBridge.BedTile(89,26,1775,-1),
            "the gorge floor excludes the retaining walls and land beyond the broken span");

        const int w=320,h=128;
        var area=new MapWindow(88*16,24*16,w,h);
        var spans=Array.ConvertAll(GorgeBridge.Spans,span=>span.Local(area));
        var tiles=new TileInfo[w/16*(h/16)];
        for(int y=0;y<6;y++)
        for(int x=3;x<16;x++)
            tiles[y*w/16+x]=new(false,SurfaceZ:0,GorgeBed:true);
        tiles[2*w/16+18]=tiles[3*w/16+18]=new(false,SurfaceZ:60);
        var land=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area)
            {World=new WorldGeometry{GorgeSpans=spans}}).Terrain!;
        check(land.Support(80,48)==0 && land.Support(180,48)==60 &&
            land.Support(120,48)==GorgeBridge.Bed && land.Height(48*w+180)==GorgeBridge.Bed &&
            land.GorgeFoundation(16,96)==-8 && land.GorgeFoundation(144,96)==52,
            "broken decks use their own landings while the opening and lower rock keep their own heights");
        var paired=(TileInfo[])tiles.Clone();
        paired[2*w/16]=paired[3*w/16]=new(false,SurfaceZ:60,WestGorgeLanding:true,PairedApproach:true);
        var linked=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:paired,Area:area)
            {World=new WorldGeometry{GorgeSpans=spans}}).Terrain!;
        check(linked.Support(80,48)==60 && linked.Support(180,48)==60 &&
            linked.GorgeFoundation(16,96)==52 && linked.GorgeFoundation(144,96)==52 &&
            linked.Support(120,48)==GorgeBridge.Bed &&
            spans.All(s=>s.NativeLanding==60),"the measured pair keeps the two suspended spans level across an open gorge");
        check(QuarryLanding.Approach(88*16,22*16)==WalkLevels.Rise,
            "the full high bank continues behind the upstream return");
        check(Enumerable.Range(0,h-1).All(y=>land.Height((y+1)*w+120)-land.Height(y*w+120)>-1) &&
            land.Height(120)>-.1f && land.Height(96*w+120)==0,
            "the gorge bed rises to the adjoining rock without folding its projected rows");

        check(spans.All(span=>
        {
            Structure body=Builder.Make(span.Model,span.Width,GorgeSpan.Height,72);
            return body.Hit(16,44,out float height,out Vector3 normal) && height==GorgeBridge.BoardTop &&
                normal==Vector3.UnitZ && body.Underside(16,body.Depth-40)==4 &&
                body.Column(16,body.Depth-40)==GorgeBridge.BoardTop;
        }),"separate bridge boards have a flat walking plane and light clearance below");
    }

    static void Quarry(Action<bool,string> check)
    {
        var ground=new HashSet<(int,int)> {(106,26),(106,25),(107,25),(108,25),(108,24),
            (109,24),(105,26),(104,26),(89,26),(110,27)};
        var path=QuarryLanding.Measure((x,y)=>ground.Contains((x,y)));
        check(path.Count==6 && path.Contains((109,24)) && !path.Contains((105,26)) &&
            !path.Contains((89,26)) && !path.Contains((110,27)),
            "quarry footing follows the native approach without connecting bridge planks or isolated ground");
        var sand=new HashSet<(int,int)> {(109,23),(109,22),(109,20)};
        var scenery=QuarryLanding.Measure((x,y)=>ground.Contains((x,y)),(x,y)=>sand.Contains((x,y)));
        check(QuarryLanding.SupportsScenery(110,23,537,1673) &&
            !QuarryLanding.SupportsScenery(110,23,537,544) && scenery.Contains((109,22)) &&
            !scenery.Contains((109,20)),
            "nearby quarry props share the sand floor while confirmed rock courses keep their faces");

        const int w=192,h=352;
        var area=new MapWindow(100*16,0,w,h);
        var tiles=new TileInfo[w/16*(h/16)];
        for(int y=0;y<h/16;y++)
        for(int x=9;x<w/16;x++)
            tiles[y*w/16+x]=new(false,SurfaceZ:60,Walkable:true,QuarryLanding:true);
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area));
        var land=scene.Terrain!;
        check(land.Support(152,200)==60 && land.Height(130*w+105)==180 &&
            land.Height(206*w+68)+206.5f==348,
            "the quarry wall rises from one walkable floor to one continuous upper shelf");
        var wall=Enumerable.Range(0,w*h).Where(land.QuarryWall).ToArray();
        check(wall.Length>1000 && wall.All(i=>
        {
            var cell=land.Corners(i);
            return cell.C+1>=cell.B-.0001f && cell.D+1>=cell.A-.0001f;
        }),"the cut quarry face preserves the original projected row order at every corner");
    }

    static void QuarryEastReturn(Action<bool,string> check)
    {
        var rock=new Dictionary<(int,int),int>
        {
            [(103,0)]=416,[(103,1)]=391,[(103,4)]=416,[(102,5)]=437,[(102,6)]=391,
            [(101,9)]=441,[(100,10)]=439,[(100,19)]=441
        };
        for(int y=11;y<=18;y++)rock[(100,y)]=y%2==0?416:391;
        int Rock(int x,int y)=>rock.GetValueOrDefault((x,y),-1);
        int Front(int x,int y)=>(x,y) switch {(101,7)=>391,(101,8)=>416,_=>-1};
        int Floor(int x,int y)=>(x,y) switch {(100,7) or (101,7)=>1672,(102,7)=>175,(99,11)=>1573,_=>-1};
        check(QuarryLanding.NativeSide(Rock,Front,Floor) &&
              !QuarryLanding.NativeSide(Rock,(_,_)=>-1,Floor) &&
              !QuarryLanding.NativeSide((x,y)=>(x,y)==(100,14)?391:Rock(x,y),Front,Floor),
            "the east quarry return requires the complete stone course and the painted bends");

        const int w=192,h=352;
        Scene View(int ox,int oy,bool fitted)
        {
            var tiles=new TileInfo[w/16*(h/16)];
            for(int i=0;i<tiles.Length;i++)
            {
                int x=ox/16+i%(w/16),y=oy/16+i/(w/16);
                tiles[i]=x>=109?new(false,SurfaceZ:60,Walkable:true,QuarryLanding:true):
                    new(false,QuarryEastSide:fitted && x>=100 && y<20);
            }
            return new(new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new MapWindow(ox,oy,w,h)));
        }
        const int x0=100*16;
        var control=View(x0,0,false);
        var fitted=View(x0,0,true);
        var shifted=View(x0+16,32,true);
        var land=fitted.Terrain!;
        check(control.Terrain!.Height(40*w+32)==60 && land.Height(40*w+32)==0 &&
            land.Height(40*w+56)==60 && land.Height(40*w+72)==180 &&
            land.Height(216*w)==0 && land.Height(216*w+12)==60 && land.Height(302*w+152)==60,
            "the lower ledge and the tall bluff remain distinct above the level gorge and quarry approach");
        var hit=fitted.Pick(52,40);
        int shadowRow=(int)hit.Point.Y;
        check(hit.Normal.X<-.95f && fitted.Blockers[shadowRow*w+52]>0 &&
            fitted.Blockers[40*w+32]==0,
            "the real side bevel blocks light while the neighboring gorge stays open");

        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(54,128,60));
        var orbit=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(fitted));
        orbit.Draw(fitted);
        check(Enumerable.Range(0,288*w).Where(land.QuarryWall).All(i=>
        {
            int x=i%w,y=i/w;
            var cell=land.Corners(i);
            return cell.C+1>=cell.B-.0001f && cell.D+1>=cell.A-.0001f &&
                orbit.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,fitted.Pick(x,y).Point)<.009f &&
                (y<32 || x<16 || Math.Abs(p.Z-shifted.Pick(x-16,y-32).Point.Z)<.001f);
        }),"the east quarry side preserves its projection and depth through a shifted capture");
    }

    static void WestGorge(Action<bool,string> check)
    {
        var ground=new HashSet<(int,int)> {(88,26),(87,26),(86,26),(86,27),(86,28),
            (89,26),(90,26),(98,26),(106,26)};
        var path=QuarryLanding.MeasureWest((x,y)=>ground.Contains((x,y)));
        check(path.Count==5 && path.Contains((86,28)) && !path.Contains((89,26)) &&
            !path.Contains((106,26)),
            "the west bridge approach follows only dry terrain before the planks");

        const int w=128,h=192;
        var area=new MapWindow(81*16,26*16,w,h);
        var tiles=new TileInfo[w/16*(h/16)];
        var owners=new int[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            bool wet=x<16;
            tiles[y/16*w/16+x/16]=wet?new(true):new(false,Walkable:true,WestGorgeLanding:true);
            if(wet)owners[y*w+x]=1;
        }
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,new[]{
            new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,16,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:area){Profiles=new SpriteProfiles(w,h)});
        var land=scene.Terrain!;
        float Support(int x,int y)=>land.Support(x-area.X,y-area.Y);
        check(Support(88*16+8,27*16+8)==0 && (Support(85*16+8,30*16+8) is >29.5f and <30.5f) &&
            Support(85*16+8,33*16)==WalkLevels.Rise,
            "the road stays level and the south headland rises to its native cliff lip");
        check(land.Bank(10*w+16) && land.Height(10*w+16) is >-8 and <0,
            "the west landing retains its gently sloped lake bank");
        check(Enumerable.Range(WestGorgeSlope.Left,WestGorgeSlope.Right-WestGorgeSlope.Left)
            .All(x=>Enumerable.Range(WestGorgeSlope.Start,WestGorgeSlope.Crest-WestGorgeSlope.Start)
                .All(y=>WestGorgeSlope.Height(x,y+1)-WestGorgeSlope.Height(x,y)<1.5f)),
            "the incline stays gradual at both sides of the headland");
        var front=Enumerable.Range(0,w*h).Where(land.WestGorgeFace).ToArray();
        check(front.Length>1000 && front.All(i=>
        {
            var cell=land.Corners(i);
            return cell.C+1>=cell.B-.0001f && cell.D+1>=cell.A-.0001f;
        }),"the new headland face meets the incline without folding in the game projection");
        check(Enumerable.Range(1400,105).All(x=>Terrain.GorgeSpurHeight(x,558)==WalkLevels.Rise) &&
            Terrain.GorgeSpurHeight(1450,628)==30 && Terrain.GorgeSpurHeight(1504,640)==0,
            "the contiguous southern Mountain shelf stays level above the fitted rock and returns to the gorge floor");
    }

    static void EastQuarryShoulder(Action<bool,string> check)
    {
        var rock=new Dictionary<(int,int),int>{{(90,8),294},{(90,9),319},{(90,10),344},{(90,11),369},
            {(91,9),493},{(91,10),518},{(91,11),543},{(92,11),544},
            {(89,18),294},{(89,20),319},{(89,21),344},{(89,22),369},
            {(90,18),469},{(90,19),494},{(90,20),519},{(90,21),544}};
        int Rock(int x,int y)=>rock.GetValueOrDefault((x,y),-1);
        bool Wet(int x,int y)=>x==86 && y is 7 or 8;
        check(QuarryShoulder.Matches(Rock,Wet) && !QuarryShoulder.Matches(Rock,(_,_)=>false) &&
              !QuarryShoulder.Matches((x,y)=>(x,y)==(90,21)?543:Rock(x,y),Wet),
            "the Mountain shoulder requires the stream and both native quarry returns");

        const int w=128,h=384;
        Scene Make(int ox,int oy,bool customHeight=false)
        {
            var tiles=new TileInfo[w*h/256];
            var owners=new int[w*h];
            var art=new SpriteProfiles(w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                int mx=(x+ox)/16,my=(y+oy)/16;
                bool wet=mx==86 && my<19;
                int? authored=customHeight && (mx,my)==(88,10)?13:null;
                int cliffFoot=(mx,my)==(89,22)?369:(mx,my)==(90,21)?544:0;
                tiles[y/16*(w/16)+x/16]=new(wet,SurfaceZ:authored,CliffFoot:cliffFoot,
                    QuarryShoulder:QuarryShoulder.Covers(mx,my));
                if(wet)owners[y*w+x]=1;
                if(mx==89 && my>=20 && my<=22)art.Stone(x,y,80);
            }
            return new Scene(new Frame(w,h,new byte[3*w*h],owners,new[]{
                new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),
                Tiles:tiles,Area:new MapWindow(ox,oy,w,h)){Profiles=art});
        }
        var a=Make(85*16,0);
        var b=Make(86*16,64);
        float Z(Scene scene,int x,int y)=>scene.Pick(x-scene.Frame.Area.X,y-scene.Frame.Area.Y).Point.Z;
        var custom=Make(85*16,0,customHeight:true);
        check(Z(a,86*16+8,180)==-8 && Z(custom,88*16+8,166)==13 &&
              Z(a,87*16+8,192) is >-8 and <0 && Z(a,88*16+8,192)>0 &&
              Z(a,89*16+8,192)>Z(a,88*16+8,192) && Z(a,90*16+8,192)==60,
            "the bank climbs continuously from the flat shore to the native quarry crest and honors authored heights");
        check(Enumerable.Range(87*16,32).All(x=>Z(a,x,321)==0 && Z(a,x,351)==0) &&
              Z(a,89*16+10,335)>10 && Z(a,89*16+10,367)==0,
            "the woodland incline meets the flat road before the narrower stone toe ends");
        var land=a.Terrain!;
        var grade=Enumerable.Range(0,w*h).Where(i=>land.CrossGrade(i) || land.GradedCourse(i)).ToArray();
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(64,192,0));
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(a));
        survey.Draw(a);
        check(grade.Length>4000 && grade.All(i=>
        {
            int x=i%w,y=i/w;
            var c=land.Corners(i);
            return c.C+1>=c.B-.0001f && c.D+1>=c.A-.0001f &&
                survey.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,a.Pick(x,y).Point)<.009f &&
                (y<64 || Math.Abs(p.Z-Z(b,x+85*16,y))<.001f);
        }),"the fitted incline and stone toe retain the same unfolded surface in the game camera and scrolled view");
    }

    static void UpperQuarryJoin(Action<bool,string> check)
    {
        var stone=new Dictionary<(int,int),int>
        {
            [(92,3)]=294,[(92,4)]=319,[(92,5)]=344,[(92,6)]=369,[(92,7)]=444,
            [(91,10)]=518,[(91,11)]=543,[(92,10)]=519,[(92,11)]=544
        };
        int Stone(int x,int y)=>stone.GetValueOrDefault((x,y),-1);
        int Floor(int x,int y)=>y==7 && x is 92 or 93?1597+x-92:-1;
        check(QuarryShoulder.UpperJoin(Stone,Floor) &&
            !QuarryShoulder.UpperJoin(Stone,(_,_)=>1597) &&
            !QuarryShoulder.UpperJoin((x,y)=>(x,y)==(92,7)?419:Stone(x,y),Floor),
            "the quarry foot and neighboring shelf must be the native rock and gorge courses");

        const int w=64,h=224;
        int worldX=92*16+8;
        Scene View(int originX,int originY,bool join)
        {
            var tiles=new TileInfo[w*h/256];
            for(int i=0;i<tiles.Length;i++)
            {
                int x=originX/16+i%(w/16),y=originY/16+i/(w/16);
                int foot=(x,y) switch {(92,6)=>369,(92,11)=>544,_=>0};
                tiles[i]=new(false,CliffFoot:foot,QuarryUpperToe:join && (x,y)==(92,7));
            }
            return new(new Frame(w,h,new byte[3*w*h],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new MapWindow(originX,originY,w,h)));
        }
        var control=View(90*16,0,false);
        var fitted=View(90*16,0,true);
        var shifted=View(91*16,32,true);
        Vector3 Contact(Scene s,int row)=>s.Pick(worldX-s.Frame.Area.X,row-s.Frame.Area.Y).Point;
        check(Contact(control,32).Z==120 && Contact(fitted,32).Z==60 &&
            Contact(fitted,109).Z==0 && Contact(fitted,120).Z is >20 and <40 &&
            Contact(fitted,128).Z>59 && Contact(fitted,188).Z==0,
            "the quarry separates the two rock courses and joins their slopes without lifting the canyon floor");

        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(40,120,30));
        var orbit=new Survey(w,h,new(0,45),false,new uint[w*h],null,lens,Survey.Prepare(fitted));
        orbit.Draw(fitted);
        const int sx=40;
        check(Enumerable.Range(108,82).All(row=>
        {
            var hit=Contact(fitted,row);
            return row+.5f+hit.Z<=row+1.5f+Contact(fitted,row+1).Z+.001f &&
                Math.Abs(hit.Z-Contact(shifted,row).Z)<.001f &&
                orbit.SurfaceAt(sx,row) is Vector3 q && Vector3.Distance(hit,q)<.009f;
        }),"the upper quarry joint preserves its grade across capture origins and the game-angle inspector");
    }

    static void ForestFarmCliff(Action<bool,string> check)
    {
        var bands=new (int Col,int First,int[] Stones)[]{
            (73,0,new[]{441,445,491,516,541}),(74,2,new[]{324,514,539}),
            (75,3,new[]{489,514,541}),(76,4,new[]{490,515,540}),(77,4,new[]{489,448,539}),
            (78,5,new[]{490,515,540}),(79,5,new[]{315,340,365}),(80,6,new[]{391,416,441})};
        var atlas=new Dictionary<(int,int),int>{{(80,12),541}};
        foreach(var (x,top,stones) in bands)
        for(int k=0;k<stones.Length;k++)atlas[(x,top+k)]=stones[k];
        int Rock(int x,int y)=>atlas.GetValueOrDefault((x,y),-1);
        int[] trail={5,5,6,7,7,8,8};
        bool Walk(int x,int y)=>(x,y)==(72,4) || x>=73 && x<80 && y==trail[x-73];
        check(ForestFarmRim.Matches(Rock,Walk) && !ForestFarmRim.Matches(Rock,(_,_)=>true) &&
              !ForestFarmRim.Matches((x,y)=>(x,y)==(77,5)?514:Rock(x,y),Walk),
            "the Forest farm trail is matched from the interleaved native rock course and its grounded path");

        const int w=176,h=176;
        Scene View(int ox,int oy,bool custom=false)
        {
            var tiles=new TileInfo[w*h/256];
            var art=new SpriteProfiles(w,h);
            for(int i=0;i<tiles.Length;i++)
            {
                int x=i%(w/16)+ox/16,y=i/(w/16)+oy/16;
                int? authored=custom && (x,y)==(75,2)?17:null;
                tiles[i]=new(false,SurfaceZ:authored,ForestFarmRim:ForestFarmRim.Covers(x,y));
            }
            for(int x=Math.Max(ForestFarmRim.Left,ox);x<Math.Min(ForestFarmRim.Right,ox+w);x++)
            {
                int toe=(int)ForestFarmRim.Toe(x);
                for(int y=toe-62;y<toe;y++)
                    art.Stone(x-ox,y-oy,(byte)(35+y%8*22),grass:y<toe-60);
            }
            return new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new MapWindow(ox,oy,w,h)){Profiles=art});
        }
        var a=View(71*16,0);
        var b=View(72*16,16);
        var c=View(71*16,0,custom:true);
        float Z(Scene scene,int x,int y)=>scene.Pick(x-scene.Frame.Area.X,y-scene.Frame.Area.Y).Point.Z;
        check(Enumerable.Range(73,7).All(x=>Z(a,x*16+8,8)==60 &&
                  Enumerable.Range(0,16).All(u=>Z(a,x*16+u,trail[x-73]*16)==0)) &&
              Z(a,72*16+8,45)==0 && Z(c,75*16+8,41)==17,
            "the entire Forest cliff reaches a shared high shelf while the trail and authored override keep their height");
        var land=a.Terrain!;
        var samples=Enumerable.Range(0,w*h).Where(land.GradedCourse).ToArray();
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(88,88,0)),Survey.Prepare(a));
        survey.Draw(a);
        check(samples.Length>6000 && samples.All(i=>
        {
            var cell=land.Corners(i);
            int x=i%w,y=i/w;
            return cell.C+1>=cell.B-.0001f && cell.D+1>=cell.A-.0001f &&
                survey.SurfaceAt(x,y) is Vector3 p && Vector3.Distance(p,a.Pick(x,y).Point)<.009f &&
                (y<16 || Math.Abs(p.Z-Z(b,x+71*16,y))<.001f);
        }),"the connected Forest face has no folded corners and fits the game camera after scrolling");
    }

    static void TownStairs(Action<bool,string> check)
    {
        const int w=112,h=160;
        var area=new MapWindow(288,640,w,h);
        var tiles=Enumerable.Repeat(new TileInfo(false,TownTerrace:true,TownStoneStairs:true),w*h/256).ToArray();
        var terrain=new Terrain(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:area)
            {Reconstruction=Reconstruction.Game},tiles);
        var ramp=terrain.Ramps.Single();
        int Index(int x,int y)=>(y-area.Y)*w+x-area.X;
        check(ramp.Top+area.Y==684 && ramp.Bottom+area.Y==756 &&
            terrain.Height(Index(315,679))==54 && terrain.Height(Index(357,679))==54 &&
            terrain.Corners(Index(336,683)).Bottom==ramp.High &&
            terrain.Edges(Index(336,684)).Top==ramp.High &&
            terrain.Edges(Index(336,755)).Bottom==0 && terrain.Height(Index(336,756))==0,
            "the Town stone stair joins its lowered head to a level field and the lower paving");
    }

    public static void Run(Action<bool,string> check)
    {
        Architecture(check);
        TownStairs(check);
        Gorge(check);
        OverlappingShadows(check);
        Quarry(check);
        QuarryEastReturn(check);
        WestGorge(check);
        EastQuarryShoulder(check);
        UpperQuarryJoin(check);
        ForestFarmCliff(check);
        bool valid=true, bounded=true, registered=true, solid=true;
        var eye=Vector3.Normalize(new Vector3(0,1,1));
        var down=Vector3.Normalize(new Vector3(0,1,-1));
        check(FarmKitchen.Cabinets((x,y,high)=>high==(y<2)?FarmKitchen.Tile(x+1,y):-1) &&
            !FarmKitchen.Cabinets((x,y,high)=>x==3?-1:FarmKitchen.Tile(x+1,y)),
            "cabinet rows pair Front cupboards with Buildings across an independent run");
        int[] expanded={191,203,215,215,228,215,215,227,239};
        check(FarmKitchen.SideLength(y=>FarmKitchen.Tile(0,y),7)==7 &&
            FarmKitchen.SideLength(y=>expanded[y],9)==9 && FarmKitchen.SideLength(y=>expanded[y],8)==0 &&
            Designs.Depth(Design.KitchenSide,16,144,0)==115,"side counters require both ends and extend only along the repeated worktop");
        var sideRun=Builder.Make(Design.KitchenSide,16,112,Designs.Depth(Design.KitchenSide,16,112,0));
        var backRun=Builder.Make(Design.KitchenBack,80,48,16);
        check(sideRun.Hit(10,38,out var topZ,out var topFace) && topZ>=12 && topFace.Z>.9f &&
            backRun.Hit(4,11,out _,out _) && !backRun.Hit(22,4,out _,out _) &&
            backRun.Hit(70,23,out _,out _),"continuous side counter at farm note, suspended cupboards and open wall above chopping board");
        var seated=Builder.Make(Design.KitchenBack,80,48,19);
        var extended=Builder.Make(Design.KitchenSide,16,144,115);
        var china=Builder.Make(Design.KitchenHutch,16,48,19);
        check(Designs.Depth(Design.KitchenBack,80,48,19)==19 &&
            Designs.Depth(Design.KitchenBack,80,48,35)==16 &&
            seated.Column(5,0)>25 && seated.Column(25,0)<20 && china.Column(5,0)>25 &&
            extended.Column(5,0)>25 && extended.Column(8,54)==17 && extended.Column(10,54)==14 &&
            extended.Column(12,54)==17 && extended.Column(10,70)==13,
            "the mounted cabinet backs meet a recessed wall and the long worktop keeps its cup on the middle plank");
        check(seated.Column(54,12)<seated.Column(50,17) && seated.Column(56,11)>seated.Column(54,12) &&
            seated.Column(69,13)>seated.Column(75,13),
            "the sink is recessed, its spout clears the bowl and a bottle stands on the fridge");
        var fragment=Builder.Make(Design.KitchenSide,16,144,Designs.Depth(Design.KitchenSide,16,144,0));
        check(fragment.WorldFaces.SequenceEqual(extended.WorldFaces) && fragment.Hit(12,0,out _,out _) &&
            fragment.Hit(0,142,out _,out _) && !fragment.Hit(0,143,out _,out _) &&
            !sideRun.Hit(3,111,out _,out _),
            "renovation fragments keep the full corner cabinet and leave the last painted gap below the cloth");
        check(seated.Hit(39,13,out _,out _) && !seated.Hit(43,14,out _,out _) && seated.Hit(46,13,out _,out _) &&
            seated.Hit(34,47,out _,out _) && !seated.Hit(64,45,out _,out _) &&
            seated.Hit(68,47,out _,out _) && !seated.Hit(76,47,out _,out _) && seated.Hit(79,14,out _,out _),
            "both halves of the plant, oven plinth and stepped enamel foot follow the drawing");
        var cabinetArt=new Cutout(40,48,80,48);
        for(int row=0;row<48;row++)
        for(int col=0;col<80;col++)cabinetArt.Paint(col,row,0xff000000u+(uint)(row*80+col));
        var shortArt=new Cutout(24,48,48,48);
        for(int row=0;row<48;row++)
        for(int col=0;col<48;col++)shortArt.Paint(col,row,0xff000000u+(uint)(row*48+col));
        uint Enamel(Vector3 at,Vector3 normal)=>FarmKitchen.Paint(shortArt,Design.RoomCompactKitchen,at,normal);
        check(Enamel(new(47,-7,10),Vector3.UnitX)==shortArt.Pixel(35,20) &&
            Enamel(new(32,-7,10),-Vector3.UnitX)==shortArt.Pixel(35,20) &&
            Enamel(new(37,0,22),Vector3.UnitY)==0,
            "the narrower kitchen reserves the three coloured magnets for the refrigerator front");
        uint Side(Vector3 at,Vector3 normal)=>FarmKitchen.Paint(cabinetArt,Design.KitchenBack,at,normal);
        check(Side(new(79,-7,10),Vector3.UnitX)==Side(new(64,-7,10),-Vector3.UnitX) &&
            Side(new(79,-7,10),Vector3.UnitX)==cabinetArt.Pixel(69,20) &&
            Side(new(69,0,23),Vector3.UnitY)==0 &&
            Side(new(4,-12,32),Vector3.UnitZ)==cabinetArt.Pixel(4,2),
            "cabinet tops and enamel returns sample their own materials without duplicating the front decals");
        foreach(var design in Enum.GetValues<Design>().Where(d=>d!=Design.None))
        {
            (int w,int h)=TransportArt.IsModel(design)?TransportArt.Size(design):
                design<Design.Chest?(96,112):(16,30);
            if(IndoorWall.Model(design) && design!=Design.RoomWall)
            {
                bool rejected=false;
                try{Builder.Make(design,w,h,4);}
                catch(InvalidOperationException){rejected=true;}
                valid&=rejected;
                continue;
            }
            if(design==Design.RoomWall)(w,h)=(16,16);
            var model=design==Design.RoomWall?RoomSprite.Get(new("walls_and_floors",16,16)).Upright:
                Builder.Make(design,w,h,Designs.Depth(design,w,h,0));
            bool Inside(Vector3 p)=>p.X>=-.001f && p.X<=w+.001f && p.Y<=model.ForwardDepth+.001f &&
                p.Y>=-model.RearDepth-.001f && p.Z>=(design==Design.MapMineHatch?MineShaftMouth.Bottom:
                    design is Design.MapPierLeft or Design.MapPierRight or Design.MapPierPiling or Design.CoastStack?-22:0)-.001f &&
                p.Z-p.Y<=h+.001f;
            foreach(var f in model.Faces)
            {
                valid&=MathF.Abs(f.Normal.Length()-1)<.0001f &&
                    MathF.Abs(Vector3.Dot(f.Normal,f.B-f.A))<.001f;
                bounded&=Inside(f.A)&&Inside(f.B)&&Inside(f.C);
            }
            int pixels=0;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)if(model.Hit(x,y,out float z,out var normal))
            {
                pixels++;
                var p=ArtCamera.Surface(x+.5f,y+.5f-h,z);
                var physical=new Vector2(p.X,MathF.Sqrt(2)*Vector3.Dot(p,down));
                registered&=Vector2.Distance(physical,new Vector2(x+.5f,y+.5f-h))<.0001f &&
                    Vector2.Distance(physical,ArtCamera.Project(p+eye*12))<.0001f &&
                    float.IsFinite(normal.Z) && z>=(design==Design.MapMineHatch?MineShaftMouth.Bottom:0);
            }
            var blockers=new byte[w*h];
            model.Stamp(1,0,h,0,w,h,blockers,new int[w*h]);
            bool playground=design is Design.MapTownSlide or Design.MapTownSwings;
            solid&=design==Design.RoomWall?
                pixels==256 && blockers.Count(b=>b==16)==16 && model.WorldFaces.All(f=>f.Normal==Vector3.UnitY && f.CastsShadow):
                pixels>0 && blockers.Any(b=>b>0)==!playground && model.Faces.Any(f=>f.Normal.Y<0);
        }
        check(valid,"all designs have finite unit normals perpendicular to their facets");
        check(bounded,"all fitted vertices stay inside the footprint and art projection");
        check(registered,"45-degree orthographic rays coincide with art pixels after aspect conversion");
        check(solid,"upright source faces cast shadows and solid designs retain front, rear and blocking volumes");

        var barn=Builder.Make(Design.Barn,112,107,64);
        bool joined=true;
        foreach(var d in new[]{Design.House,Design.Cottage,Design.Manor,Design.Cabin,Design.Lodge,
            Design.Barn,Design.LargeBarn,Design.DeluxeBarn,Design.Coop,Design.BigCoop,Design.DeluxeCoop,
            Design.Shed,Design.BigShed})
        {
            int frameHeight=d switch {Design.Barn=>107,Design.LargeBarn=>104,Design.DeluxeBarn=>112,_=>150};
            var triangles=Builder.Make(d,100,frameHeight,50).Faces;
            // The two internal knots of a flat ridge must be supported
            // separately. A single triangular wall would leave open corners.
            foreach(var a in triangles.Where(f=>f.Normal.Z<-.1f)
                .SelectMany(f=>new[]{f.A,f.B,f.C}).Where(p=>p.Z>90 && p.Z<100))
                joined&=triangles.Any(f=>f.Normal.Z>.1f &&
                    new[]{f.A,f.B,f.C}.Any(b=>Math.Abs(a.X-b.X)<.001f && Math.Abs(a.Z-b.Z)<.001f));
        }
        check(joined,"gable walls follow the underside of every ridge and flat crown");
        check(barn.Faces.Where(f=>f.Normal.X>.01f && f.Normal.Z>.01f)
            .Select(f=>MathF.Round(f.Normal.Z,2)).Distinct().Count()>=2 &&
            barn.Faces.Any(f=>f.Normal.X<-.1f && f.Normal.Z>.1f),"gambrel has both pitches and opposite-facing slopes");
        var chest=Builder.Make(Design.Chest,16,22,10);
        check(chest.Faces.Count(f=>f.Normal.Y>.05f && f.Normal.Z>.05f)>=6,
            "rounded chest lid has continuous inclined sections");
        check(Builder.Make(Design.Solar,16,26,6).Faces.Any(f=>f.Normal.Z>.1f && f.Normal.Y>.1f),
            "solar panel has an inclined face");
        check(Designs.Building("houses",144)!=Designs.Building("houses",288) &&
            Designs.Building("houses")!=Designs.Building("houses",144) &&
            Designs.Building("big barn")!=Designs.Building("barn"),"building upgrades select distinct architecture");
        var boundBarn=new BuildingModels.Instance(5,Kind.Barn,Design.Barn,new(-16,5,112,112),117,64);
        var boundDoor=new MapWindow(0,85,16,32);
        var boundNearby=boundBarn with { Owner=6,Bounds=new(-48,0,160,128) };
        var boundGroup=new List<BuildingModels.Instance>{boundNearby,boundNearby with { Owner=7 },boundBarn};
        check(BuildingModels.Resolve(boundGroup,boundBarn.Bounds)==boundBarn && BuildingModels.Resolve(boundGroup,boundDoor)==null,
            "a captured body wins even after two candidates and an ambiguous panel gets no invented native ID");
        boundGroup.Reverse();
        check(BuildingModels.Resolve(boundGroup,boundBarn.Bounds)==boundBarn &&
            BuildingModels.Resolve(new(){boundBarn},boundDoor)==boundBarn && BuildingModels.Resolve(boundGroup,new(200,8,16,16))==null,
            "a cropped building and its panel retain the native model and foot regardless of draw order");
        var shell=new BuildingModels.Footprint(12,8,7,4,"Barn");
        var windowArea=new MapWindow(208,96,192,192);
        check(BuildingModels.Attachment(new[]{shell},windowArea,-16,-16,96,96,true)==shell &&
            BuildingModels.Attachment(new[]{shell},windowArea,16,64,32,96,false)==shell &&
            BuildingModels.Attachment(new[]{shell},windowArea,16,64,32,96,true)==null &&
            BuildingModels.Attachment(new[]{shell,shell with {X=11}},windowArea,16,64,32,96,false)==null,
            "unclipped painted art and a separate door find one root, unrelated or ambiguous parts stay independent");
        check(Designs.FootprintMatches(63.5f,112,112,.125f,60,7,4) &&
            !Designs.FootprintMatches(63.5f,64,96,.125f,60,7,4) &&
            !Designs.FootprintMatches(63.5f,112,112,1.3f,60,7,4),
            "unnamed painted artwork must agree with its actual building footprint");
        check(Designs.Craft(12)==Design.Keg && Designs.Craft(130)==Design.Chest &&
            Designs.Craft(299,"Keg")==Design.Keg && Designs.Craft(10,null,true)==Design.Chest &&
            Designs.Small("Sprinkler")==Design.Sprinkler && Designs.Small("Weeds")==Design.None,
            "atlas, object and chest selection keep small objects distinct");
        var crate=Builder.Make(Designs.Craft(119,"Crate"),16,21,10);
        var barrel=Builder.Make(Designs.Craft(118,"Barrel"),16,27,12);
        var upright=Builder.Make(Designs.Craft(35,"Basic Log"),16,21,9);
        var sawn=Builder.Make(Designs.Craft(46,"Log Section"),16,18,14);
        check(Designs.Craft(121,"Crate")==Design.IceCrate && Designs.Craft(125,"Crate")==Design.SandCrate &&
              Designs.Craft(262,"Barrel")==Design.CavernBarrel && Designs.Craft(78)==Design.StoneHeap &&
              MinePropArt.Solid(253) && !MinePropArt.Solid(171),
            "native mine props keep their painted slime and separate translucent floor marks");
        check(crate.Column(8,5)<crate.Column(1,5) && crate.Column(8,5)>9 &&
              barrel.Column(7,5)<barrel.Column(14,5) && barrel.Column(7,5)>10,
            "crate lids and barrel caps sit below their actual surrounding rims");
        check(upright.WorldFaces.Max(f=>f.A.Z)>sawn.WorldFaces.Max(f=>f.A.Z)+2 &&
              sawn.WorldFaces.Any(f=>f.Normal==Vector3.UnitZ && f.A.Z==4) &&
              sawn.WorldFaces.Any(f=>f.A.Z==0),
            "the upright timber sits on its foot and the short log has an upward end grain face");
        const int drum=463,flute=464;
        var stoneBlock=Builder.Make(Designs.Small("Drum Block"),16,15,9);
        var timberBlock=Builder.Make(Designs.Small("Flute Block"),16,15,9);
        check(FieldBlockArt.Match("(O)463",24,drum%24*16,drum/24*16)==Design.DrumBlock &&
              FieldBlockArt.Match("(O)464",24,flute%24*16,flute/24*16)==Design.FluteBlock &&
              FieldBlockArt.Match("(O)463",24,flute%24*16,flute/24*16)==Design.None &&
              FieldBlockArt.Match("(O)463",8,drum%24*16,drum/24*16)==Design.None,
            "each native block requires its own registered atlas frame");
        check(stoneBlock.Column(8,4)<stoneBlock.Column(12,4) &&
              timberBlock.Column(8,4)<timberBlock.Column(14,4) &&
              stoneBlock.BlocksColumn(8,4,1,1) && timberBlock.BlocksColumn(8,4,1,1),
            "the drum head and flute block panels sit below their rims on solid grounded cases");
        var candy=Builder.Make(Designs.Craft(40),16,31,5);
        var group=Builder.Make(Designs.Craft(42),16,25,16);
        var tallTorch=Builder.Make(Designs.Craft(72),8,26,5);
        check(Enumerable.Range(0,candy.Depth).Any(y=>candy.Column(3,y)>23 &&
            candy.Underside(11,y)>12 && candy.Column(11,y)>candy.Underside(11,y)) &&
            Enumerable.Range(0,group.Depth).Any(y=>group.Column(5,y)>5 && group.Underside(5,y)<.05f) &&
            Enumerable.Range(10,group.Depth-10).Any(y=>group.Column(5,y)>2 && group.Underside(5,y)<.05f) &&
            Enumerable.Range(5,4).Any(y=>group.Column(5,y)==0),
            "rounded candy hooks leave clearance below their ends and separate rear and front feet");
        check(tallTorch.WorldFaces.Any(f=>!f.CastsShadow && f.A.Z>21) &&
            tallTorch.WorldFaces.Any(f=>f.CastsShadow && f.A.Z==0) &&
            Enumerable.Range(0,tallTorch.Depth).Max(y=>tallTorch.Column(4,y))<20,
            "the tall torch casts from its shaft and cup while light clears its flame");
        var prairie=Designs.Craft(141);
        var racer=Designs.Craft(159);
        var cursed=Designs.Craft(219);
        check(prairie==Design.PrairieCabinet && Designs.Craft(142)==prairie &&
              racer==Design.JunimoCabinet && cursed==Design.CursedCabinet && Designs.Craft(220)==cursed &&
              !PortableArcades.Model(Design.MapSaloonArcade),
            "portable arcade pairs retain the same geometry when their signs light");
        var cabinetInk=Enumerable.Repeat(0xff5a6c86u,16*32).ToArray();
        var cabinet=PlacedShape.Machine(prairie,cabinetInk)!;
        var racerBody=Builder.Make(racer,16,32,14);
        var prairieBody=Builder.Make(prairie,16,32,14);
        check(cabinet.NativeContacts && !cabinet.Blocks(new(8,0,17),new(0,-3,0)) &&
              cabinet.Blocks(new(8,0,17),new(0,-12,0)) &&
              prairieBody.Center.Z>racerBody.Center.Z &&
              prairieBody.WorldFaces.Any(f=>f.A.X>12 && f.A.Y> -2 && f.A.Z>13),
            "the arcade bezel recesses the screen behind the raised control deck");
        var panelPaint=new Cutout(8,32,16,32);
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
            panelPaint.Paint(x,y,0xff301729u+(uint)(y<<8));
        var sidePaint=MachinePaint.From(panelPaint,prairie);
        uint nearSide=sidePaint.Sample(new(14,-1,8),Vector3.UnitX,out _);
        uint farSide=sidePaint.Sample(new(14,-11,8),Vector3.UnitX,out _);
        check(nearSide==farSide && nearSide!=sidePaint.Sample(new(14,-1,12),Vector3.UnitX,out _),
            "native paint bands stay level along the arcade cabinet sides");
        var pond=Builder.Make(Design.Pond,80,80,66);
        var basin=new byte[80*80];
        pond.Stamp(2,0,80,0,80,80,basin,new int[basin.Length]);
        check(pond.Hit(40,40,out float pool,out var poolNormal) && poolNormal.Z>.999f &&
            pool>0 && pool<Builder.PondWaterZ+.01f && basin[40*80+40]==0 && basin[40*80+3]>0,
            "fish pond water is flat and pickable without filling its shadow field");

        var measure=new Sections.Measure();
        for(int y=0;y<24;y++)
        for(int x=y<12?1:4;x<(y<12?15:12);x++)measure.Observe(x-8,y-6);
        var profile=measure.Finish(-8,-6,16,24);
        var stem=new Sprite(Kind.Prop,4,6,16,24,30,0,Design.Figure,profile);
        var props=Proxy.Build(new[]{stem,stem with{X=25},stem with{Sections=default}});
        check(profile.L(0)==4 && profile.L(7)==1 && profile.R(7)==15 &&
            props[0].Mesh!.Hit(2,8,out _,out _) && !props[0].Mesh!.Hit(2,21,out _,out _),
            "measured shoulders are wider than the base at a clipped origin");
        check(ReferenceEquals(props[0].Mesh,props[1].Mesh) && !ReferenceEquals(props[0].Mesh,props[2].Mesh),
            "a scene shares identical solids without conflating different profiles");
        check(new Sections.Measure().Finish(0,0,16,24)==default && measure.Finish(0,0,500,24)==default,
            "empty or oversized measurements use the parametric fallback");

        const int width=96,height=96,n=width*height;
        var sprite=new Sprite(Kind.Shed,16,8,64,66,74,30,Design.Shed);
        var proxy=Proxy.Build(new[]{sprite})[0];
        var owner=new int[n];
        for(int y=0;y<66;y++)
        for(int x=0;x<64;x++)
            if(proxy.Mesh!.Hit(x,y,out _,out _))owner[(y+8)*width+x+16]=1;
        var frame=new Frame(width,height,Enumerable.Repeat((byte)90,n*3).ToArray(),owner,
            new[]{new Sprite(Kind.Ground,0,0,width,height),sprite},Array.Empty<Vector2>());
        var scene=new Scene(frame);
        var contact=scene.Pick(39,23);
        var direct=proxy.Intersect(39.5f,23.5f);
        check(contact.Owner==1 && contact.Point.Z==direct.Z && contact.Normal==direct.Normal &&
            contact.Screen==new Vector2(39.5f,23.5f),"contact, lighting and inspector share the same roof");
        var side=new uint[n];
        var camera=new Survey(width,height,new Orbit(90,45),false,side);
        camera.Draw(scene);
        check(Enumerable.Range(0,n).Any(i=>camera.SurfaceAt(i%width,i/width)?.Z>20),
            "edge-on inspector retains the building volume");
        var lifted=Proxy.Build(new[]{sprite with{X=-10,Y=-8,BaseY=58}},(_,_)=>12)[0];
        var field=new byte[n];var ids=new int[n];
        lifted.Rasterize(1,width,height,field,ids);
        check(ids[66*width+16]==1 && field[66*width+16]>12 && field[36*width+16]==0 &&
            lifted.Intersect(13.5f,7.5f)==direct,"cropped raised foundation moves shadow columns with the roof");
        int miss=8*width+16,excess=60*width+35,hidden=60*width+36;
        var changed=(int[])owner.Clone();
        changed[miss]=1;changed[excess]=0;changed[hidden]=2;
        var diff=new Scene(frame with{Owner=changed,Sprites=frame.Sprites.Append(new Sprite(Kind.Farmer,36,60,1,1)).ToArray()});
        var renderer=new Lighting(diff);
        var colors=new uint[n];
        renderer.Render(colors,0,0,Layer.Compare,default);
        check(colors[miss]==0xff18bdff && colors[excess]==0xff8552fc &&
            colors[hidden]==0xff5a5a5a && colors.Contains(0xfffff038u),
            "comparison marks missed art and exposed excess, respecting foreground owners");
        renderer.Render(colors,0,0,Layer.Original,default);
        check(colors.All(v=>v==0xff5a5a5a),"switching to Original restores exact source colors");
    }

    static void Architecture(Action<bool,string> check)
    {
        static Structure Fit(Design design,int w,int h,int footprint)=>
            Builder.Make(design,w,h,Designs.Depth(design,w,h,footprint));
        // A painted window, plank or X brace shares the wall's depth.
        static bool Flat(Structure mesh,int y,int left,int right,float setback)
        {
            for(int x=left;x<right;x++)
                if(!mesh.Hit(x,y,out float z,out var n) || n.Y<.999f ||
                    MathF.Abs(mesh.Height-y-.5f-z-setback)>.001f)return false;
            return true;
        }
        var shed=Fit(Design.Shed,112,125,48);
        check(Flat(shed,103,11,101,1) && Flat(shed,111,11,101,1) &&
            !shed.Hit(0,90,out _,out _),"shed siding stays flush below the upturned eave corners");
        check(!shed.BlocksColumn(105,46,1,2) && shed.BlocksColumn(105,46,32,45) &&
            shed.BlocksColumn(98,46,1,2) && shed.BlocksColumn(105,40,1,2),
            "shed rays clear the beveled toe beneath the overhanging eave");
        var barn=Fit(Design.Barn,112,112,64);
        var bigBarn=Fit(Design.LargeBarn,112,112,64);
        var deluxeBarn=Fit(Design.DeluxeBarn,112,112,64);
        check(barn.Depth==52 && Fit(Design.Barn,112,112,30).Depth==30 &&
            Flat(barn,72,34,64,1) && Flat(barn,100,3,46,1) &&
            !barn.Hit(60,100,out _,out _),
            "barn front follows the painted fascia and leaves the animal entrance open");
        var nativeBarn=Fit(Design.Barn,112,107,52);
        check(nativeBarn.Hit(70,23,out float backRoof,out var backPitch) &&
            nativeBarn.Hit(70,50,out float frontRoof,out var frontPitch) &&
            Math.Abs(backRoof-frontRoof)<.001f && Math.Abs(backPitch.Y)<.001f &&
            Vector3.Distance(backPitch,frontPitch)<.001f && frontPitch.X>.25f,
            "the Barn retains its crosswise roof pitch at a level height from back to front");
        check(Flat(nativeBarn,69,5,6,0) && Flat(nativeBarn,71,5,6,1) &&
            Flat(nativeBarn,63,11,12,0) && Flat(nativeBarn,65,11,12,1) &&
            Flat(nativeBarn,59,40,60,0) && Flat(nativeBarn,64,40,60,1),
            "the two measured barn fascia bands separate the roof and red siding");
        check(Flat(bigBarn,100,20,62,1) && !bigBarn.Hit(80,100,out _,out _) &&
            Flat(deluxeBarn,100,20,62,1) && !deluxeBarn.Hit(80,100,out _,out _),
            "upgraded barn doors use the native tile and do not cast a solid wall");
        var nativeBigBarn=Fit(Design.LargeBarn,112,104,64);
        check(Flat(nativeBigBarn,53,40,72,0) && Flat(nativeBigBarn,68,6,7,1) &&
            Flat(deluxeBarn,53,40,72,0) && deluxeBarn.Hit(56,42,out _,out var deluxeRoof) && deluxeRoof.Z>.5f,
            "upgraded barn fascia meets the painted center stripe and leaves the red siding below the sloping trim");
        check(nativeBigBarn.Hit(5,61,out _,out var leftShingles) && leftShingles.Z>.5f &&
            Flat(nativeBigBarn,66,5,6,0),
            "the Big Barn left shingles meet the straight front fascia at their native art rows");
        check(nativeBigBarn.Faces.Any(f=>f.Normal.Y<-.9f &&
            new[]{f.A,f.B,f.C}.Any(p=>p.X==38 && MathF.Abs(p.Z-48.875f)<.001f)),
            "the measured rear barn wall reaches the underside of the raised shingle course");

        static bool Upright(Structure mesh,int x,int y)=>mesh.Hit(x,y,out _,out var normal) && normal.Y>.95f;
        var bigShed=Fit(Design.BigShed,112,128,48);
        check(bigShed.Hit(3,105,out _,out var shedLeft) && bigShed.Hit(108,105,out _,out var shedRight) &&
            shedLeft.X<-.5f && shedRight.X>.5f && Upright(bigShed,27,64),
            "big shed front joins mirrored 45-degree corners below the roof");
        check(bigShed.Column(86,14)>bigShed.Column(86,12),
            "big shed flue has a recessed mouth behind its front lip");

        var cabin=Fit(Designs.Building("stone cabin"),80,112,48);
        check(Upright(cabin,23,94) && cabin.Hit(64,105,out float cabinDeck,out var deckNormal) &&
            cabinDeck==4 && deckNormal.Z==1 && Upright(cabin,73,89) && Upright(cabin,63,20),
            "stone cabin separates its shallow deck, mailbox and chimney front");
        check(Upright(Fit(Design.Coop,96,112,48),18,68) &&
            Upright(Fit(Design.BigCoop,96,112,48),23,63),
            "coop fronts stay upright at the two marked patches of siding");

        check(deluxeBarn.Faces.Where(f=>f.A.Z>=69 && MathF.Abs(f.Normal.Z)<.01f)
                .Select(f=>f.Normal).Distinct().Count()>=8,
            "deluxe barn vent has a round side wall");
        check(bigShed.Column(1,47)==0 && bigShed.Column(110,9)==0 &&
            bigShed.Column(20,45)>0 && bigShed.Column(90,9)>0,
            "the big shed shadow respects the clipped roof corners");
        var deluxeCoop=Fit(Design.DeluxeCoop,96,111,48);
        check(Flat(deluxeCoop,103,9,25,0) && Flat(deluxeCoop,103,41,87,0) &&
            !deluxeCoop.Hit(32,105,out _,out _),
            "Deluxe Coop boards and painted posts share one front on both sides of the animal opening");
        check(deluxeCoop.Hit(2,103,out float leftEnd,out var leftCurve) &&
            deluxeCoop.Hit(93,103,out float rightEnd,out var rightCurve) &&
            MathF.Abs(leftEnd-rightEnd)<.001f && leftEnd is >3 and <4 &&
            leftCurve.X<-.6f && rightCurve.X>.6f &&
            !deluxeCoop.BlocksColumn(2,47,4,4) && deluxeCoop.BlocksColumn(2,43,4,4),
            "Deluxe Coop side boards start behind both curved corners");
        check(deluxeCoop.ForwardDepth==3 && deluxeCoop.RearDepth==48 &&
            !deluxeCoop.BlocksColumn(48,49,59,59) && deluxeCoop.BlocksColumn(48,49,62,62) &&
            deluxeCoop.Hit(48,51,out var overhang,out var soffit) && overhang>62 && soffit.Y>.99f,
            "the Deluxe Coop roof projects three pixels past the facade with clear air underneath");

        foreach(var design in new[]{Design.EarthObelisk,Design.DesertObelisk,Design.WaterObelisk,Design.IslandObelisk})
        {
            var obelisk=Fit(design,44,128,32);
            check(obelisk.Hit(0,109,out _,out var leftShaft) && leftShaft.X<-.9f &&
                obelisk.Hit(43,91,out _,out var rightShaft) && rightShaft.X>.85f &&
                obelisk.Hit(21,127,out _,out _) && !obelisk.Hit(0,118,out _,out _) &&
                !obelisk.Hit(43,118,out _,out _),
                $"{design} follows the two native shaft sides and excludes the painted ground shadow");
            check(obelisk.Hit(21,16,out float bowlCenter,out var bowlNormal) && bowlCenter==92.25f &&
                bowlNormal==Vector3.UnitZ &&
                obelisk.Hit(21,3,out float lip,out var lipNormal) && lip==96 && lipNormal==Vector3.UnitZ &&
                obelisk.Hit(21,6,out float insideWall,out var insideNormal) &&
                insideWall>bowlCenter && insideWall<lip && insideNormal.Y>.8f,
                $"{design} has a flat recessed spiral, separate inner wall and full-height rim");
            int coverage=0;
            for(int y=0;y<128;y++)
            for(int x=0;x<44;x++)
                if(obelisk.Hit(x,y,out _,out _))coverage++;
            check(coverage==5409,$"{design} matches the opaque native silhouette count before skinning");
        }
        var shaft=Fit(Design.IslandObelisk,44,128,32);
        var shaftNormals=Enumerable.Range(2,40).Select(x=>{
            shaft.Hit(x,66,out _,out var n);
            return n;
        }).ToArray();
        check(shaftNormals.Distinct().Count()>32 &&
              shaftNormals.Zip(shaftNormals.Skip(1)).All(pair=>Vector3.Dot(pair.First,pair.Second)>.945f),
            "the measured obelisk shaft turns smoothly between neighboring native columns");
        check(Designs.Building("water obelisk",0)==Design.WaterObelisk &&
              Designs.Building("island obelisk",0)==Design.IslandObelisk &&
              Builder.ObeliskFrame("buildings/island obelisk",.001f,.001f,47.998f,127.998f) &&
              !Builder.ObeliskFrame("buildings/island obelisk",.001f,.001f,48,64),
            "water and island obelisks keep distinct identities and recognize only the native full frame");

        const int obeliskMapWidth=100,obeliskMapHeight=176,obeliskFront=144,obeliskLeft=20;
        var obeliskArt=new Sprite(Kind.Prop,obeliskLeft,16,44,128,obeliskFront,32,Design.WaterObelisk);
        var obeliskOwner=new int[obeliskMapWidth*obeliskMapHeight];
        var obeliskRgb=new byte[3*obeliskOwner.Length];
        for(int y=0;y<128;y++)
        for(int x=0;x<44;x++)
            if(shaft.Hit(x,y,out _,out _))
            {
                int i=(y+obeliskArt.Y)*obeliskMapWidth+x+obeliskLeft;
                obeliskOwner[i]=1;
                obeliskRgb[3*i+(x<9?0:x>34?2:1)]=200;
            }
        var obeliskScene=new Scene(new Frame(obeliskMapWidth,obeliskMapHeight,obeliskRgb,obeliskOwner,
            new[]{new Sprite(Kind.Ground,0,0,obeliskMapWidth,obeliskMapHeight),obeliskArt},Array.Empty<Vector2>()));
        var spiral=new Vector3(obeliskLeft+22,obeliskFront-17.65f,93);
        var obeliskSky=new Sky(Vector3.Normalize(new Vector3(0,1,1)),Vector3.One,Vector3.One,Vector3.Zero,0);
        var obeliskLight=new OrbitLight(obeliskScene,obeliskSky,spiral+new Vector3(0,23,12));
        check(obeliskLight.Blocked(spiral,new Vector3(0,23,1),-1) &&
              !obeliskLight.Blocked(spiral,new Vector3(0,23,12),-1),
            "the actual obelisk lip casts over the lowered spiral under low light and clears higher rays");
        var backPaint=OrbitArt.ObeliskBack(obeliskScene,1,new Vector3(obeliskLeft+22,obeliskFront-30,48),-Vector3.UnitY,0);
        check(backPaint==0xff640064u &&
              OrbitArt.ObeliskBack(obeliskScene,1,spiral,Vector3.UnitZ,0)==0,
            "the rear shaft continues the side colors without repeating the central mural or the crown");

        var nativePond=Fit(Design.Pond,80,80,80);
        var crownPond=Builder.Make(Design.Pond,80,80,71);
        check(Enumerable.Range(75,5).All(y=>Flat(crownPond,y,5,56,0)) &&
            Enumerable.Range(69,6).All(y=>crownPond.Hit(24,y,out float z,out var n) && n==Vector3.UnitZ && z==5) &&
            crownPond.Hit(22,71,out _,out var stoneCrown) && stoneCrown==Vector3.UnitZ,
            "pond front stones have one vertical face up to their shared level cap without a raised bevel");
        check(crownPond.Hit(48,12,out float wetRear,out var wetTop) &&
            wetRear==Builder.PondWaterZ && wetTop==Vector3.UnitZ &&
            crownPond.Hit(48,11,out float rearStone,out _) && rearStone>wetRear,
            "the marked rear Fish Pond sprite texels land on the level water beneath the stone rim");
        check(crownPond.Hit(68,73,out float lowStave,out var staveNormal) &&
            lowStave>6.5f && staveNormal.X<-.1f && crownPond.ForwardDepth==1,
            "the native low bucket staves stay on the rounded bucket ahead of the stone");
        check(nativePond.Hit(71,59,out float bucketRim,out var bucketTop) && bucketRim>13 && bucketTop.Z>.9f &&
            nativePond.Hit(14,41,out float nearStone,out _) && nearStone>7 &&
            nativePond.Hit(42,50,out float water,out var waterTop) && water==Builder.PondWaterZ && waterTop==Vector3.UnitZ,
            "the marked pond bucket and side stone meet the native art without raising the central water plane");

        var doorSprite=new Sprite(Kind.Barn,0,0,112,104,Design:Design.LargeBarn);
        var doorPaint=new byte[112*104];
        check(!SpriteSkin.ClosedDoor(doorSprite,doorPaint),"an empty draw keeps the native animal opening clear");
        for(int y=82;y<104;y++)Array.Fill(doorPaint,(byte)1,y*112+64,32);
        var closed=Builder.Make(Design.LargeBarn,112,104,48,closedDoor:true);
        check(SpriteSkin.ClosedDoor(doorSprite,doorPaint) && closed.Hit(80,95,out _,out var shut) && shut.Y>.99f &&
            !nativeBigBarn.Hit(80,95,out _,out _),
            "the captured closed Barn panel restores a caster only when the native draw covers its opening");

        var farmhouse=Fit(Design.House,144,144,80);
        check(Enumerable.Range(0,12).All(d=>farmhouse.Column(82,farmhouse.RearDepth-1-d)==(d<2?6:14)) &&
            farmhouse.Hit(22,63,out _,out var leanTo) && leanTo.Y>.18f && Upright(farmhouse,110,12),
            "two farmhouse steps rise to the landing and the lean-to follows a shallow pitch");
        check(Enumerable.Range(0,134).Where(x=>x is <129 or >132).All(x=>farmhouse.Hit(x,120,out float z,out var n) && z==14 && n==Vector3.UnitZ) &&
            Enumerable.Range(128,14).All(y=>Upright(farmhouse,52,y) && Upright(farmhouse,119,y)),
            "the farmhouse deck is level from the woodpile across both marked boards");
        var mail=Fit(Design.Mailbox,12,32,0);
        check(mail.Hit(5,22,out _,out _) && !mail.Hit(1,22,out _,out _) &&
              mail.Hit(11,4,out _,out _) && !mail.Hit(11,10,out _,out _) &&
              mail.BlocksColumn(4,5,3,3) && !mail.BlocksColumn(1,5,3,3),
            "farmhouse mailbox retains a side flag, narrower post and air under the box");

        var ruin=Fit(Designs.Building("greenhouse",0),112,126,96);
        var glass=Fit(Designs.Building("greenhouse",160),112,160,96);
        check(!ruin.Hit(55,15,out _,out _) && ruin.Hit(55,55,out float slab,out _) &&
            MathF.Abs(slab-4)<.001f && glass.Hit(55,15,out float roof,out _) && roof>60,
            "repairing the greenhouse replaces the open slab with glazing");
        check(Enumerable.Range(5,27).All(x=>new[]{x,111-x}.All(u=>
              glass.Hit(u,121-x,out _,out var aboveTrim) && aboveTrim.Z>.6f &&
              Enumerable.Range(122-x,6).All(row=>Flat(glass,row,u,u+1,0)))),
            "the two greenhouse eaves start on the six painted trim rows with glazing above");
        var mask=new byte[112*96];
        ruin.Stamp(1,0,96,0,112,96,mask,new int[mask.Length]);
        check(mask[48*112+55]==4 && mask[10*112+1]>30,
            "the ruined greenhouse casts low shadows between tall posts");

        var coop=Fit(Design.Coop,96,109,48);
        check(coop.Hit(5,98,out var turnZ,out var turnNormal) &&
            coop.Hit(8,98,out var roundedZ,out var roundedNormal) &&
            coop.Hit(13,98,out var facingZ,out var facingNormal) &&
            turnZ<roundedZ && roundedZ<facingZ && turnNormal.X<-.3f &&
            roundedNormal.Y>.6f && facingNormal==Vector3.UnitY,
            "the standard coop's left timber turns smoothly into a continuous flat front");
        check(coop.Hit(68,71,out float pen,out var n) && n.Z>.99f && MathF.Abs(pen-5)<.001f &&
            !coop.Hit(78,28,out _,out _),"the open chicken pen exposes straw instead of a second roof");
        var big=Fit(Design.BigCoop,96,111,48);
        check(big.Hit(9,16,out _,out _) && !big.Hit(7,16,out _,out _) &&
            !big.Hit(11,16,out _,out _),"the weather vane above the coop has a narrow stem");
        var well=Fit(Design.Well,48,75,48);
        check(well.Hit(1,8,out _,out var left) && well.Hit(46,8,out _,out var right) &&
            left.Y>.5f && Vector3.Distance(left,right)<.001f,"the well has a transverse pitched roof");
        // The right-hand art runs back along the wall. Check the shadow
        // columns as well as the projection, which hides the height error.
        var piles=new byte[barn.Depth*112];
        barn.Stamp(1,0,barn.Depth,0,112,barn.Depth,piles,new int[piles.Length]);
        check(Enumerable.Range(96,16).All(x=>
            Enumerable.Range(0,barn.Depth).All(y=>piles[y*112+x]<=12) &&
            piles[5*112+x]==12 && piles[44*112+x]==10),
            "both barn stacks are low from the rear edge to the front");
        check(barn.Hit(110,55,out float rear,out var top) && top.Z>.99f &&
            MathF.Abs(rear-12)<.001f && barn.Hit(110,90,out float near,out top) &&
            top.Z>.99f && MathF.Abs(near-10)<.001f,
            "picking the painted X and front stack lands on two horizontal tops");

        var vertices=well.Faces.SelectMany(f=>new[]{f.A,f.B,f.C}).ToArray();
        var peak=vertices.Max(p=>p.Z);
        var rim=vertices.Where(p=>p.Z<peak*.45f && p.X>6 && p.X<42).ToArray();
        float middle=(rim.Min(p=>p.Y)+rim.Max(p=>p.Y))*.5f;
        check(vertices.Where(p=>p.Z==peak).All(p=>MathF.Abs(p.Y-middle)<.001f) &&
            MathF.Abs(peak-middle-75)<.001f,"well ridge centered over stone ring at the original screen height");
        var canopy=vertices.Where(p=>p.Z>peak*.7f).ToArray();
        check(MathF.Abs(canopy.Min(p=>p.Y)+canopy.Max(p=>p.Y)-2*middle)<.001f &&
            canopy.Any(p=>p.Y<middle-10) && canopy.Any(p=>p.Y>middle+10),
            "well eaves have equal front and back overhang");
        check(Enumerable.Range(47,5).All(row=>well.Hit(24,row,out var water,out var normal) &&
                MathF.Abs(water-12.3f)<.001f && normal==Vector3.UnitZ) &&
              well.WorldFaces.Count(f=>!f.CastsShadow)==8,
            "the five blue pail rows pick the same non-casting horizontal water inside the wooden rim");
        check(!well.Hit(0,0,out _,out _) && !well.Hit(47,0,out _,out _) &&
              !well.Hit(24,74,out _,out _) && Builder.WellFootShadow(0xa307050fu),
            "the well ridge ends and baked falloff keep their true transparent edges");
        var wellArt=Proxy.Build(new[]{new Sprite(Kind.Prop,48,42,48,75,Design:Design.Well)})[0];
        var backShingle=new Vector3(72,95,53);
        check(OrbitArt.WellRoofPaint(wellArt,backShingle,new(0,-.707f,.707f),0,ArtCamera.Project(backShingle))==
                ArtCamera.Project(new(72,111,53)),
            "the unseen well slope borrows the matching shingle row from the front pitch");


        var clock=Fit(Design.GoldClock,48,80,32);
        check(clock.Hit(4,61,out var leftWing,out var leftGold) && clock.Hit(40,54,out var rightWing,out var rightGold) &&
              leftWing==7.5f && rightWing==leftWing && leftGold==Vector3.UnitZ && rightGold==Vector3.UnitZ,
            "both marked Gold Clock wings sit on a single horizontal plinth");
        check(Enumerable.Range(60,10).All(y=>Flat(clock,y,11,36,2)) &&
              clock.Hit(10,69,out var cornerZ,out var curve) && cornerZ>7.5f && curve.X<0 && curve.Y>.8f,
            "the Gold Clock scrollwork meets its curved case at the painted lower edge");
        check(clock.Hit(24,39,out var faceHeight,out var dialNormal) &&
              faceHeight==39 && dialNormal==Vector3.UnitY &&
              clock.Hit(24,46,out var lowerDial,out var lowerDialNormal) &&
              lowerDial==32 && lowerDialNormal==dialNormal &&
              clock.Hit(21,26,out var trimHeight,out var trimNormal) &&
              80-26.5f-trimHeight<1.5f && trimNormal.Y>.7f && trimNormal.Z<-.2f,
            "the Gold Clock's marked gold trim stands forward of the planar recessed dial");
        check(clock.BlocksColumn(24,26,3,3) && clock.BlocksColumn(24,26,12,12) && clock.BlocksColumn(24,26,23,23) &&
              clock.BlocksColumn(9,26,36,36) && clock.BlocksColumn(24,26,34,34) &&
              clock.BlocksColumn(18,29,20,22) && !clock.BlocksColumn(18,31,20,22),
            "the clock panel continues behind the bezel without the old recessed shelf");
        var clockProxy=Proxy.Build(new[]{new Sprite(Kind.Prop,12,16,48,80,96,32,Design.GoldClock)})[0];
        var plainGold=OrbitArt.GoldClockPaint(clockProxy,new Vector3(36,70,30),-Vector3.UnitY,0,new(36,40));
        check(plainGold.X>=27 && plainGold.X<44 && plainGold.Y>=19 && plainGold.Y<32 &&
              Builder.ClockToeShadow(79,128) && !Builder.ClockToeShadow(79,255),
            "only the front of the Gold Clock samples the dial and the translucent toe stays on the ground");

        check(Builder.ClockHandFrame(369.001f,399.001f,4.998f,8.998f) &&
              Builder.ClockHandFrame(363.001f,395.001f,4.998f,12.998f) &&
              Builder.ClockHandFrame(375.001f,404.001f,3.998f,3.998f) &&
              !Builder.ClockHandFrame(375,404,4,5) &&
              Builder.ClockDialContains(new(122,74),new(135,90),110,128) &&
              !Builder.ClockDialContains(new(118,74),new(135,90),110,128),
            "the three native clock hand quads are dial paint only inside their own clock");

        var hut=Fit(Design.Hut,48,64,32);
        var winterHut=Builder.Make(Design.Hut,48,64,32,closedDoor:true);
        check(hut.Hit(24,3,out float topBurl,out _) && topBurl>41 &&
              hut.Hit(46,34,out var leafTip,out _) && leafTip is >16 and <25 &&
              hut.Hit(24,49,out var hutLintel,out var lintelNormal) && hutLintel is >12 and <15 &&
              lintelNormal==Vector3.UnitY,
            "the Junimo Hut's knot, draped leaf and straight lintel meet their native bands");
        check(!hut.Hit(24,57,out _,out _) && winterHut.Hit(24,57,out _,out var gateNormal) &&
              gateNormal==Vector3.UnitY && hut.Hit(12,60,out _,out _),
            "the Junimo Hut exposes the arched opening until winter paints its panel");

        const int hutMap=112,hutFront=96,hutLeft=24;
        var hutSprite=new Sprite(Kind.Prop,hutLeft,hutFront-64,48,64,hutFront,32,Design.Hut);
        OrbitLight HutLight(Structure pose)
        {
            var owner=new int[hutMap*hutMap];
            for(int v=0;v<hutSprite.Height;v++)
            for(int x=0;x<hutSprite.Width;x++)
                if(pose.Hit(x,v,out _,out _))
                    owner[(hutSprite.Y+v)*hutMap+hutLeft+x]=1;
            var frame=new Frame(hutMap,hutMap,new byte[3*owner.Length],owner,
                new[]{new Sprite(Kind.Ground,0,0,hutMap,hutMap),hutSprite},Array.Empty<Vector2>());
            var scene=new Scene(frame);
            var sky=new Sky(-Vector3.UnitY,Vector3.One,Vector3.One,Vector3.Zero,0);
            return new OrbitLight(scene,sky,new Vector3(hutLeft+24,hutFront-8,5.25f));
        }
        var openHutLight=HutLight(hut);
        var closedHutLight=HutLight(winterHut);
        bool HutShadow(OrbitLight lighting,float u,float z,float distance)=>
            lighting.Blocked(new Vector3(hutLeft+u,hutFront+5,z),new Vector3(0,-distance,0),-1);
        check(!HutShadow(openHutLight,24.25f,5.25f,13) && HutShadow(closedHutLight,24.25f,5.25f,13) &&
              HutShadow(openHutLight,24.25f,5.25f,36) && HutShadow(openHutLight,24.25f,14.7f,13) &&
              HutShadow(openHutLight,16.25f,5.25f,13),
            "the native Junimo Hut door, lintel, jamb and rear wall block the corresponding light rays");
        check(Enumerable.Range(0,4).All(i=>Builder.HutFrame("buildings/junimo hut",
                  i*48+.001f,.001f,47.998f,63.998f)) &&
              !Builder.HutFrame("buildings/junimo hut",192,0,48,64) &&
              !Builder.HutFrame("buildings/junimo hut",0,0,16,16) &&
              !Builder.HutFloorInk(35,253) && Builder.HutFloorInk(52,201) &&
              !Builder.HutFloorInk(52,255),
            "only the four full hut frames own the stencil, with portal shadow kept on the ground");
        check(Enumerable.Range(0,Builder.HutCount).Select(i=>Builder.HutReviewU(i,false)).SequenceEqual(new[]{0,48,96}) &&
              Enumerable.Range(0,Builder.HutCount).Select(i=>Builder.HutReviewU(i,true)).SequenceEqual(new[]{0,48,144}) &&
              !Builder.HutFrame("buildings/junimo hut",0,0,256,64),
            "hut selection uses three individual frames from the seasonal sheet");
        const int yardWidth=224;
        var huts=Enumerable.Range(0,Builder.HutCount).Select(i=>hutSprite with {X=hutLeft+i*Builder.HutStride}).ToArray();
        var pixels=new int[yardWidth*hutMap];
        for(int i=0;i<huts.Length;i++)
        for(int v=0;v<64;v++)
        for(int u=0;u<48;u++)
            if(hut.Hit(u,v,out _,out _))pixels[(huts[i].Y+v)*yardWidth+huts[i].X+u]=i+1;
        var yardFrame=new Frame(yardWidth,hutMap,new byte[3*pixels.Length],pixels,
            new[]{new Sprite(Kind.Ground,0,0,yardWidth,hutMap)}.Concat(huts).ToArray(),Array.Empty<Vector2>());
        var yardScene=new Scene(yardFrame);
        var yardLight=new OrbitLight(yardScene,new Sky(-Vector3.UnitY,Vector3.One,Vector3.One,Vector3.Zero,0),Vector3.Zero);
        check(Enumerable.Range(0,3).All(i=>yardScene.Proxies[i+1].Mesh is {Width:48,Height:64,Depth:32} &&
              yardScene.Pick(huts[i].X+24,hutFront-32).Owner==i+1 &&
              HutShadow(yardLight,i*64+16.25f,5.25f,13) && !HutShadow(yardLight,i*64+24.25f,5.25f,13)) &&
              !HutShadow(yardLight,56,8,36) && !HutShadow(yardLight,120,8,36),
            "three hut owners have separate jambs, entrances and clear ground between shadow volumes");
        var hutProxy=Proxy.Build(new[]{hutSprite})[0];
        var bark=OrbitArt.HutPaint(hutProxy,new Vector3(hutLeft+22,hutFront-28,8),-Vector3.UnitY,0,Vector2.Zero);
        var hiddenLeaf=OrbitArt.HutPaint(hutProxy,new Vector3(hutLeft+23,hutFront-25,28),
            Vector3.Normalize(new Vector3(0,-1,1)),0,Vector2.Zero);
        check(bark.X-hutLeft is >=5 and <15 && bark.Y-hutSprite.Y is >=44 and <=58 &&
              hiddenLeaf.Y-hutSprite.Y is >=15 and <=35,
            "hidden hut faces sample native bark and leaves outside the entrance and woody knot");

        var shipping=Fit(Design.ShippingBin,32,32,16);
        check(shipping.Hit(16,16,out float binRim,out var rimNormal) && binRim==14 && rimNormal==Vector3.UnitZ &&
              shipping.BlocksColumn(16,14,10,10) && !shipping.BlocksColumn(16,8,10,10) &&
              shipping.BlocksColumn(16,8,2,2),
            "shipping bin picks the marked rim and casts from its walls and recessed floor");
        var closedLid=ShippingLid.Mesh(0);
        var raisedLid=ShippingLid.Mesh(12);
        var hinge=new Vector3(1,-ShippingLid.HingeDepth,ShippingLid.HingeHeight);
        bool AtHinge(Structure mesh)=>mesh.WorldFaces.Any(face=>
            face.A==hinge || face.B==hinge || face.C==hinge);
        check(Enumerable.Range(0,13).All(phase=>
                ShippingLid.Phase(134.001f+30*phase,226.001f,29.998f,24.998f)==phase &&
                AtHinge(ShippingLid.Mesh(phase))) &&
              ShippingLid.Phase(524,226,30,25)<0 && ShippingLid.Phase(134,225,30,25)<0 &&
              ShippingLid.Phase(134,226,32,25)<0,
            "only the thirteen native shipping lid quads turn about the same crosswise hinge");
        check(closedLid.BlocksColumn(7,8,13.6f,13.6f) &&
              !raisedLid.BlocksColumn(7,8,13.6f,13.6f) &&
              raisedLid.Center.Z+raisedLid.Radius.Z>25 && closedLid.Center.Z+closedLid.Radius.Z<18,
            "the open shipping lid raises the casting edge and clears the mouth");

        var hutch=Fit(Design.Hutch,112,112,64);
        check(hutch.Hit(49,67,out _,out var lintel) && lintel==Vector3.UnitY &&
              hutch.Hit(10,57,out _,out var hutchCorner) && hutchCorner.X<-.7f && hutchCorner.Y>.7f &&
              hutchCorner.Z==0 && hutch.BlocksColumn(55,58,46,46),
            "the upright hutch trim supports the plaque and joins a 45-degree corner course");
        check(hutch.Hit(56,1,out var crownTop,out var crownNormal) && crownTop==63 && crownNormal==Vector3.UnitZ &&
              new[]{19,36,75,91}.All(x=>hutch.Column(x,60)==57 && hutch.Column(x,16)==57) &&
              new[]{28,84}.All(x=>hutch.Column(x,60)==50 && hutch.Column(x,16)==50),
            "hutch crown and individual front and rear merlons stand above open gaps");
        check(new[]{3,108}.All(x=>new[]{17,31,45}.All(d=>hutch.Column(x,63-d)==57) &&
              new[]{20,23,26,38}.All(d=>hutch.Column(x,63-d)==50)) &&
              Enumerable.Range(53,20).All(y=>Flat(hutch,y,33,41,2)),
            "both side runs have three equal pegs and the front stones extend vertically to the cap");
        check(hutch.BlocksColumn(25,36,55,55) && !hutch.BlocksColumn(25,36,59,59) &&
              hutch.BlocksColumn(22,36,59,59) && hutch.BlocksColumn(55,27,46,46) &&
              !hutch.BlocksColumn(57,27,46,46),
            "hutch flue and rooftop grate keep their hollow centers and solid walls");
        check(hutch.Hit(8,70,out var leftPipe,out var pipeNormal) && hutch.Hit(103,70,out var rightPipe,out _) &&
              MathF.Abs(leftPipe-rightPipe)<.001f && leftPipe>34 && pipeNormal.Y>.5f &&
              hutch.Hit(7,82,out var tankTop,out _) && tankTop<29,
            "the measured pipe turns connect to two fixed mirrored tank volumes");
        var hutchProxy=Proxy.Build(new[]{new Sprite(Kind.Prop,12,16,112,112,128,64,Design.Hutch)})[0];
        var stoneUv=OrbitArt.HutchPaint(hutchProxy,new Vector3(124,98,14),Vector3.UnitX,0,new(124,84));
        var nearCrown=OrbitArt.HutchPaint(hutchProxy,new Vector3(68,110,46),-Vector3.UnitY,0,new(68,82));
        var farCrown=OrbitArt.HutchPaint(hutchProxy,new Vector3(68,66,46),-Vector3.UnitY,0,new(68,82));
        check(stoneUv.X>=28 && stoneUv.X<53 && stoneUv.Y>=110 && stoneUv.Y<126 &&
              nearCrown==new Vector2(68,66) && farCrown==new Vector2(68,20) &&
              Builder.HutchToeShadow(110,128) && !Builder.HutchToeShadow(110,255),
            "hutch side and both crowns sample separate stone courses and the translucent toe cannot cast");

        var stable=Fit(Design.Stable,64,96,32);
        check(stable.Hit(30,93,out var stableDeck,out var stableDeckNormal) && stableDeck==2 &&
              stableDeckNormal==Vector3.UnitZ && stable.Hit(12,24,out _,out var roofNear) &&
              stable.Hit(48,14,out _,out var roofFar) && Vector3.Dot(roofNear,roofFar)>.999f &&
              roofNear.X<-.2f && roofNear.Y==0,
            "stable floor stays low and level while the complete roof rises only along X");
        check(stable.Hit(53,65,out var stableWater,out var waterNormal) && stableWater==10 &&
              waterNormal==Vector3.UnitZ && stable.WorldFaces.Count(f=>!f.CastsShadow)==20 &&
              stable.Hit(32,53,out var wallDepth,out var wallNormal) &&
              wallDepth==14.5f && wallNormal==Vector3.UnitY,
            "stable pail water is horizontal and the backdrop is a planar wall behind it");
        const int sw=100,sh=128,stableFront=112;
        var stableScene=new Scene(new Frame(sw,sh,new byte[3*sw*sh],new int[sw*sh],
            new[]{new Sprite(Kind.Ground,0,0,sw,sh),
                new Sprite(Kind.Stable,12,stableFront-96,64,96,stableFront,32,Design.Stable)},Array.Empty<Vector2>()));
        var stableSky=new Sky(Vector3.Normalize(new Vector3(0,-1,1)),Vector3.One,Vector3.One,Vector3.Zero,0);
        var stableLight=new OrbitLight(stableScene,stableSky,new Vector3(-500));
        bool StableShadow(float x,float z)=>stableLight.Blocked(new Vector3(x+12,99,z),new Vector3(0,-24,0),-1);
        var stableSun=new Sunlight(stableScene);
        bool StableSunShadow(float x,float z)
        {
            float h=z-.8f;
            int i=(int)(99-h)*sw+(int)x+12;
            return stableSun.ActorVisibility(i,h,-Vector3.UnitY)==0;
        }
        check(new[]{41.5f,47.5f}.All(x=>new[]{24f,27.5f,31f}.All(z=>
                StableShadow(x,z)==(z==27.5f) && StableSunShadow(x,z)==(z==27.5f))) &&
              StableShadow(44.5f,24) && StableShadow(44.5f,31),
            "orbit and live rays pass through all four rear panes and stop at their two rails");
        check(stableLight.Blocked(new Vector3(11,109,25),new Vector3(65,0,0),-1) &&
              !stableLight.Blocked(new Vector3(11,94,25),new Vector3(65,0,0),-1) &&
              !stableLight.Blocked(new Vector3(11,106,25),new Vector3(65,0,0),-1),
            "the stable posts reach the front edge and the side stays open behind them");

        var mill=Fit(Design.Mill,64,128,32);
        check(mill.Hit(24,0,out _,out var crown) && crown.Z>.95f &&
              mill.Hit(13,94,out _,out var frontWall) && frontWall==Vector3.UnitY &&
              mill.Hit(5,94,out _,out var cornerWall) && cornerWall.X<-.5f,
            "mill crown is level and the painted wall break divides the flat front from the bevel");
        check(mill.BlocksColumn(13,27,14,14) && !mill.BlocksColumn(24,27,14,14) &&
              mill.BlocksColumn(24,23,14,14),
            "mill access is recessed behind the front wall and closed by its back panel");
        check(mill.WorldFaces.Any(f=>f.A.X>=17 && f.A.X<=31 && f.A.Z is >7 and <9.5f &&
            f.Normal.Z>.15f && f.Normal.Y>.15f),"a rounded inside corner joins the mill sill to its back panel");
        check(mill.BlocksColumn(56,22,1,1) && !mill.BlocksColumn(56,22,8,8) &&
              mill.BlocksColumn(56,15,8,8),
            "mill flour bin has a physical floor and an open top inside the rim");
        check(mill.BlocksColumn(24,25,105,105) && !mill.BlocksColumn(20,25,105,105) &&
              Builder.MillFootShadow(126,89) && !Builder.MillFootShadow(126,255),
            "mill axle meets the native sail at the center and the translucent ground ink cannot cast");
        var millProxy=Proxy.Build(new[]{new Sprite(Kind.Windmill,12,16,64,128,144,32,Design.Mill)})[0];
        var rearWall=OrbitArt.MillPaint(millProxy,new Vector3(36,118,20),-Vector3.UnitY,0,new(36,98));
        check(rearWall.X>=21 && rearWall.X<27 && rearWall.Y==120,
            "mill rear wall borrows plain timber beside the opening");

        const int width=100,height=170,front=144;
        var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height),
                new Sprite(Kind.Windmill,12,16,64,128,front,32,Design.Mill)},Array.Empty<Vector2>());
        var farm=new Scene(frame);
        var row=Enumerable.Range(22,28).ToArray();
        check(row.All(x=>farm.Blockers[(front-2)*width+x] is 2 or 3 &&
            farm.BlockerOwner[(front-2)*width+x]==1 && farm.Blockers[(front-1)*width+x]==0),
            "mill stone footing spans the flat front and ends at the visible ground line");
        var sun=new Sky(Vector3.Normalize(new Vector3(0,-1,1)),Vector3.One,Vector3.One,Vector3.Zero,0);
        var orbit=new OrbitLight(farm,sun,new Vector3(-500));
        var sky=new Sunlight(farm);
        check(row.All(x=>orbit.Blocked(new Vector3(x+.5f,front-.5f,.7f),sun.Direction*160,-1) &&
            sky.Visibility((front-1)*width+x,sun)==0),
            "both lighting paths cast a connected mill shadow on the first exposed ground row");

        var manor=Fit(Design.Manor,145,144,80);
        check(manor.Hit(142,55,out _,out _) && !manor.Hit(144,90,out _,out _) &&
            Flat(manor,94,25,129,24),"the wide farmhouse has a full right eave over a recessed wall");

        var house=Proxy.Build(new[]{new Sprite(Kind.House,30,16,144,144,160,80,Design.House)})[0];
        check(house.Mesh!.Hit(131,58,out _,out _) && !house.Mesh.Hit(131,84,out _,out _) &&
            house.Mesh.Hit(131,109,out _,out _),"the open slot between the starter house and rail stays clear");
        var uv=OrbitArt.Wall(house,new Vector3(147,126,92),Vector3.UnitX,8,34);
        check(uv.X>=133 && uv.X<147 && uv.Y==42,
            "a raised chimney side takes its paint from the chimney face");

        const int w=80,h=160;
        check(Builder.MillSail(64.001f,.001f,31.998f,31.998f) &&
            !Builder.MillSail(0,0,64,128) && !Builder.MillSail(64,96,32,32),
            "only the current native sail frame enters the live mill shadow layer");
        int plane=Builder.MillPlane(33);
        var owner=new int[w*h];
        owner[33*w+32]=1;
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],owner,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Prop,16,17,32,32,plane)},Array.Empty<Vector2>()));
        var hub=scene.Pick(32,33);
        check(scene.Sheets.Single().AnchorY==138 && hub.Point.Y==138 &&
            scene.Blocks(plane*w+32,hub.Point.Z,-1) && !scene.Blocks(49*w+32,hub.Point.Z,-1),
            "mill sails rotate, pick and block at the hub plane even with transparent margins");
    }
}
