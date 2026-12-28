using StardewPBR;
using System.Numerics;

internal static class IslandApronChecks
{
    static void WestLanding(Action<bool,string> check)
    {
        var ground=new Dictionary<(int,int),int>{{(18,41),227},{(19,41),227}};
        var rock=new Dictionary<(int,int),int>{
            {(25,40),441},{(25,41),466},{(25,42),491},{(25,43),516},{(25,44),541},
            {(26,41),467},{(26,42),492},{(26,43),517},{(26,44),542},{(26,53),543},
            {(16,46),543},{(17,46),544},{(21,44),467},{(22,44),467},{(23,44),290}};
        var plants=new Dictionary<(int,int),int>{
            {(21,45),1307},{(22,45),1308},{(23,45),1309},{(23,46),1341}};
        for(int y=42;y<46;y++){ground[(18,y)]=338;ground[(19,y)]=312;}
        for(int y=32;y<40;y++)rock[(25,y)]=y%2==0?391:416;
        bool Match()=>IslandWestLanding.Matches((x,y)=>ground.GetValueOrDefault((x,y)),
            (x,y)=>rock.GetValueOrDefault((x,y)),(x,y)=>plants.GetValueOrDefault((x,y)));
        check(Match(),"native Island North treads, rock return and overpainted toe identify the western landing");
        plants.Remove((22,45));
        check(!Match(),"a custom-map cheek cannot opt into the stock western landing by position alone");

        const int w=224,h=416;
        Scene Capture(int ox,int oy)
        {
            var tiles=new TileInfo[w*h/256];
            var profiles=new SpriteProfiles(w,h);
            for(int i=0;i<tiles.Length;i++)
            {
                int x=i%(w/16)+ox/16,y=i/(w/16)+oy/16;
                bool tread=y>=42 && y<46 && x is 18 or 19;
                int? custom=(x,y)==(22,37)?13:tread || y>=54?60:null;
                tiles[i]=new(false,SurfaceZ:custom,Stair:tread?(x==18?338:312):0,
                    IslandWestLanding:IslandWestLanding.Covers(x,y));
            }
            for(int x=20*16;x<24*16;x++)
            for(int y=44*16-3;y<48*16;y++)
                profiles.Stone(x-ox,y-oy,(byte)(x%7*8+32),grass:y<44*16+x%4-1 || y==44*16+7);
            var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
                Area:new MapWindow(ox,oy,w,h)){Profiles=profiles};
            return new Scene(frame);
        }
        var full=Capture(224,480);
        var scrolled=Capture(240,496);
        float Z(Scene scene,int x,int y)=>scene.Pick(x-scene.Frame.Area.X,y-scene.Frame.Area.Y).Point.Z;
        check(Enumerable.Range(16,9).All(x=>Z(full,x*16+8,640)==120) &&
              Z(full,26*16+8,640)==180 && Z(full,26*16+8,790)==120 &&
              Z(full,26*16+8,865)==60 && Z(full,24*16+8,768)==120 &&
              Z(full,22*16+8,600)==13 && Z(full,18*16+8,700)==60,
              "west landing stays level, tall crest stays separate, and custom heights and treads survive");
        int[] columns={258,278,325,343,366,378,424};
        check(columns.All(x=>Enumerable.Range(656,x==424?213:112).All(y=>
                  Z(full,x,y) <= Z(full,x,y+1)+1.001f &&
                  Math.Abs(Z(full,x,y)-Z(scrolled,x,y))<.001f)),
              "both western faces remain unfolded and stable across capture origins");
        var land=full.Terrain!;
        var wall=Enumerable.Range(0,w*h).Where(i=>land.GradedCourse(i)).ToArray();
        var survey=new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(100,128,0)),Survey.Prepare(full));
        survey.Draw(full);
        check(wall.Length>6000 && wall.Any(i=>land.FaceNormal(i)==Vector3.UnitY &&
                  full.Normal[i]!=full.SurfaceNormal[i]) &&
              wall.All(i=>survey.SurfaceAt(i%w,i/w) is Vector3 p &&
                  Vector3.Distance(p,full.Pick(i%w,i/w).Point)<.009f),
              "a flat western stone wall keeps painted relief and fits every original-camera face pixel");
    }

    internal static void Run(Action<bool,string> check)
    {
        WestLanding(check);
        var rock = new Dictionary<(int,int),int>();
        for (int x = 54; x <= 59; x++)
        {
            int i = x % 2;
            rock[(x,47)] = 492 + i;
            rock[(x,48)] = 517 + i;
            rock[(x,49)] = 542 + i;
        }
        void Column(int x, int y, params int[] stack)
        {
            for (int i = 0; i < stack.Length; i++) rock[(x,y+i)] = stack[i];
        }
        Column(54,67,469,494,519,544);
        Column(64,48,291,316,341,366,441,466,491,516,541);
        int Stone(int x,int y) => rock.GetValueOrDefault((x,y),-1);
        int Sand(int x,int y) => y != 50 ? -1 : x == 59 ? 239 : 173;
        check(IslandApron.Matches(Stone,Sand),"the Island apron links the complete painted upper course and both lower toes");
        rock.Remove((64,51));
        check(!IslandApron.Matches(Stone,Sand),"a broken side turn cannot set elevations on an unrelated sand path");

        int left = IslandApron.Left, right = IslandApron.Right;
        int mid = (left + right) / 2;
        check(IslandApron.Height(left,800) == 60 && IslandApron.Height(right,800) == 60 &&
              IslandApron.Height(left,1000) == 60 && IslandApron.Height(right,1000) == 0 &&
              Math.Abs(IslandApron.Height(mid,1000)-30) < .001f &&
              IslandApron.Height(mid,IslandApron.Bottom) == 0,
              "the shared upper level fades toward both native lower landings");
        check(Enumerable.Range(left,right-left+1).All(x => Enumerable.Range(768,384).All(y =>
              IslandApron.Height(x,y)-IslandApron.Height(x,y+1) <= 1.0001f)),
              "no rounded sand slope folds under itself at the game camera");

        const int w = 192, h = 256;
        Scene View(int ox,int oy)
        {
            int columns = w / 16;
            var tiles = new TileInfo[columns * h / 16];
            for (int i = 0; i < tiles.Length; i++)
            {
                int u = i % columns + ox / 16, v = i / columns + oy / 16;
                bool marker = IslandApron.Covers(u,v);
                int? custom = (u,v) == (57,61) ? 17 : null;
                tiles[i] = new(false,SurfaceZ:custom,Walkable:true,EastApron:marker);
            }
            var owners = new int[w*h];
            var frame = new Frame(w,h,new byte[3*w*h],owners,
                new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Ridge,mid-ox,1008-oy,4,4)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new MapWindow(ox,oy,w,h));
            var terrain=new Terrain(frame,tiles);
            for(int y=1008;y<1012;y++)
            for(int x=mid;x<mid+4;x++)
                owners[(y-oy)*w+x-ox]=1;
            return new Scene(frame,terrain,null);
        }
        var full = View(864,848);
        var shifted = View(880,880);
        check(full.Pick(mid-864,1008-848).Point.Z ==
              shifted.Pick(mid-880,1008-880).Point.Z &&
              full.Pick(57*16+8-864,61*16+8-848).Point.Z == 17,
              "island grade samples keep their heights across capture origins and authored overrides");
        int painted=(1008-848)*w+mid-864;
        check(full.Terrain!.CrossGrade(painted) && full.Ground[painted] &&
            full.Height[painted]==full.Terrain.Height(painted) &&
            full.Height[painted]!=MathF.Floor(full.Height[painted]),
            "painted ridge texels on sloped sand keep their fractional ground height");
        var survey = new Survey(w,h,new(0,45),false,new uint[w*h],null,
            OrbitLens.FromGame(w,h,Vector2.Zero,new(100,128,0)),Survey.Prepare(full));
        survey.Draw(full);
        check(Enumerable.Range(72,120).All(y => Enumerable.Range(21,135).All(x =>
        {
            int i = y*w+x;
            return !full.Terrain!.CrossGrade(i) ||
                survey.SurfaceAt(x,y) is Vector3 point && Vector3.Distance(point,full.Pick(x,y).Point)<.009f;
        })), "the sloped sand and inspection mesh agree at every measured game sample");
    }
}
