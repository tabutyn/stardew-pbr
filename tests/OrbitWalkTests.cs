using System.Numerics;
using StardewPBR;

internal static class OrbitWalkTests
{
    public static void Run(Action<bool,string> check)
    {
        var lens=new OrbitLens(400,300,new(12,45,5),new(99,130),2.5f);
        var feet=new Vector3(100,140,0);
        var end=new Vector3(112,160,16);
        var moved=lens.Follow(feet,end);
        check(moved.Pivot-end==lens.Pivot-feet && moved.Anchor==lens.Anchor && moved.Zoom==lens.Zoom,
            "walking up a landing keeps the orbit offset, pan and zoom");
        check(moved.Follow(end,feet)==lens,"walking back restores the orbit camera");

        const int w=144,n=w*w;
        var floor=new int[n];
        var tiles=new TileInfo[n/256];
        var art=new List<Kind>{Kind.Ground,Kind.Water,Kind.Tree};
        for(int y=32;y<112;y++)
        for(int x=32;x<112;x++)
        {
            tiles[(y/16)*(w/16)+x/16]=new(true);
            floor[y*w+x]=1;
        }
        for(int y=64;y<79;y++)Array.Clear(floor,y*w+64,15);
        floor[59*w+60]=2;
        Terrain.RemoveFoam(w,w,floor,art,tiles,0);
        var scene=new Scene(new Frame(w,w,new byte[3*n],floor,art.Select(k=>new Sprite(k,0,0,w,w)).ToArray(),
            Array.Empty<Vector2>(),Tiles:tiles){Profiles=new SpriteProfiles(w,w)});
        var land=scene.Terrain!;
        check(floor[71*w+70]==1 && floor[59*w+60]==2 && land.Bed(59*w+60)==-8 &&
            land.WaterPixels.All(i=>land.Bed(i)==-8 && scene.Height[i]==-8),
            "one lake datum under lily pads, coloured flecks and occluding sprites");
        var points=new[]{(31,72,1,0),(112,72,-1,0),(72,31,0,1),(72,112,0,-1)};
        foreach(var (x,y,dx,dy) in points)
        {
            int i=y*w+x;
            var hit=scene.Pick(x,y);
            var outward=new Vector3(-dx,-dy,0);
            check(land.Bank(i) && hit.Form==Form.Bank && Vector3.Dot(hit.Normal,outward)<-.35f &&
                hit.Normal.Z>.45f && hit.Normal.Z<.95f && hit.Point.Z is >-8 and <0,
                $"sloping bank faces the water at {x},{y}");
            float previous=-8;
            bool rises=true;
            for(int d=0;d<24;d++)
            {
                float z=land.Height(i-d*(dx+dy*w));
                rises &= z>=previous && z<=0;
                previous=z;
            }
            check(rises && previous==0,$"bank rises monotonically to level walking ground at {x},{y}");
        }
        bool continuous=true;
        for(int i=w;i<n-w;i++)if(land.Bank(i))
        {
            var b=land.Shore(i);
            if(land.Bank(i+1))continuous &= b.B==land.Shore(i+1).A && b.C==land.Shore(i+1).D;
            if(land.Bank(i+w))continuous &= b.D==land.Shore(i+w).A && b.C==land.Shore(i+w).B;
        }
        check(continuous,"shoreline shares vertices across corners and tile seams");
        Terrace(check);
    }

    static void Terrace(Action<bool,string> check)
    {
        // Shift the same atlas arrangement away from the map boundaries.
        const int w=256,h=240;
        var map=new MapGeometry(w,h);
        int[][] tiles={
            new[]{439,413,414,414,436,414,414},
            new[]{294,295,467,468,467,290,291},
            new[]{319,493,492,493,492,493,316},
            new[]{344,518,517,518,517,518,316},
            new[]{369,543,542,543,542,543,341}};
        for(int j=tiles.Length-1;j>=0;j--)
        for(int x=6;x>=0;x--)
            map.Register(tiles[j][x],x+4,j==0?3:6+j);
        map.TraceCorners();
        var kinds=new List<Kind>{Kind.Ground};
        var owner=new int[w*h];
        var solids=new Dictionary<int,Sprite>();
        var tree=new Cutout(128,100);
        map.Seat(tree);
        map.Join(owner,kinds,solids);
        check(tree.Lift==32 && Enumerable.Range(64,112).All(x=>map.Base(x,101)==32 &&
            kinds[owner[100*w+x]]==Kind.Ledge),"tree and fence return share one continuous upper shelf");
        check(solids.Values.Any(s=>s.Kind==Kind.Ridge && s.Width==112 && s.Height==64 && s.Level==0) &&
            Enumerable.Range(64,112).All(x=>map.Base(x,180)==0 && owner[180*w+x]==0),
            "complete rock courses include both ends and stop above the lower shore");
    }
}
