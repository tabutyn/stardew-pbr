using StardewPBR;
using System.Numerics;

internal static class IslandApronChecks
{
    internal static void Run(Action<bool,string> check)
    {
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
