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
        var panned=lens.Pan(new(15,25),new(42,19));
        check(panned.Anchor==lens.Anchor+new Vector2(27,-6) && panned.Pivot==lens.Pivot && panned.Zoom==lens.Zoom,
            "panning moves the current view over the screen without moving the orbit pivot or changing zoom");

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
        var proxy=Proxy.Fit(new(Kind.Glasshouse,0,0,112,160,Depth:96,Design:Design.Greenhouse));
        var shell=Builder.Make(Design.Greenhouse,112,160,96);
        var rear=shell.Faces.Where(f=>f.Normal.Y<-.99f && f.A.Y<=-95).ToArray();
        check(rear.Any(f=>f.A.X<=2 && f.A.Z<=3) &&
              rear.Any(f=>f.A.X>=108 || f.B.X>=108) &&
              rear.Any(f=>f.A.Z>=61 || f.B.Z>=61 || f.C.Z>=61),
              "greenhouse rear wall reaches both posts, foundation and roof");
        var pane=OrbitArt.Wall(proxy,new(54,161,16),-Vector3.UnitY,0);
        check(pane.X<32 || pane.X>=80,"rear glazing stays clear of the door artwork");
        var buffer=new uint[n];
        var lens2=OrbitLens.FromGame(w,w,Vector2.Zero,new Vector3(72,72,0));
        var mesh=Survey.Prepare(scene);
        var light=new OrbitLight(scene,default,new Vector3(48,48,64));
        var clean=new Survey(w,w,new Orbit(33,56),false,buffer,null,lens2,mesh);
        clean.Draw(scene,null,light);
        var orbitLamp=new OrbitLantern();
        var a=light.Source;
        orbitLamp.Pointer(48,60,true);
        check(orbitLamp.Track(scene,clean,a,0)==a,
            "opening orbit keeps the existing light until the pointer moves");
        orbitLamp.Pointer(70,70,false);
        orbitLamp.Pointer(70,70,true);
        check(orbitLamp.Track(scene,clean,a,.1)==a,"camera dragging and release preserve the old aim");
        orbitLamp.Pointer(72,72,true);
        var aimed=orbitLamp.Track(scene,clean,a,.2);
        var contact=clean.LightContact(72,72);
        check(contact.HasValue && contact.Value.Point==clean.SurfaceAt(72,72) && aimed!=a &&
              Vector3.Distance(aimed,scene.LanternTarget(contact.Value))<.01f,
            "a moved orbit lamp stands off from the surface in the actual tilted view");
        var relit=light.WithActors(Array.Empty<Cutout>(),position:aimed);
        check(relit.Source==aimed && light.Source==a,
            "aim changes only the next light packet, preserving in-flight geometry");
        orbitLamp.Pointer(-1,w,true);
        check(orbitLamp.Track(scene,clean,aimed,.3)==aimed,"the lamp holds while the pointer leaves the displayed crop");
        var scratch=new OrbitBuffers(n);
        Array.Fill(scratch.Owners,12345);Array.Fill(scratch.Normals,new Vector3(float.NaN));
        var reused=new uint[n];
        var other=new Survey(w,w,new Orbit(33,56),false,reused,null,lens2,mesh);
        other.Reuse(scratch);
        other.Draw(scene,null,light);
        check(reused.SequenceEqual(buffer) && clean.Depth.SequenceEqual(other.Depth),
            "recycling orbit lighting arrays preserves every visible colour and depth");
        CheckStrips(scene,mesh,check);
        Terrace(check);
    }

    static void CheckStrips(Scene scene,WorldMesh mesh,Action<bool,string> check)
    {
        var lamp=new Vector3(44,63,14);
        var lens=new OrbitLens(151,119,new(70,75,2),new(78.25f,60.5f),1.37f);
        var actors=new[]{new Cutout(65,78,16,32),new Cutout(74,84,16,32)};
        foreach(var a in actors)
        {
            for(int y=a.Y-32;y<a.Y;y++)
            for(int x=a.X-7;x<=a.X+7;x++)
                if((x+y)%9!=0)a.Paint(x,y,0xff8035aa);
            a.Volume=new ActorVolume(a,.28f);
        }
        var sun=new OrbitLight(scene,Sky.At(570,1080,1200,0,0),lamp,actors);
        var reference=new uint[lens.Width*lens.Height];
        var actual=new uint[reference.Length];
        foreach(var (view,normals,paint) in new[]{
            (new Orbit(0,45),false,true),(new Orbit(36,23),false,true),
            (new Orbit(88,71),true,false),(new Orbit(179,15),false,false)})
        {
            var serial=new Survey(scene.W,scene.H,view,normals,reference,null,lens,mesh,paint);
            serial.DrawBands(scene,actors,sun,1);
            bool exact=true;
            foreach(int bands in new[]{2,3,4,7})
            {
                var split=new Survey(scene.W,scene.H,view,normals,actual,null,lens,mesh,paint);
                split.DrawBands(scene,actors,sun,bands);
                exact &= actual.SequenceEqual(reference) && split.Depth.SequenceEqual(serial.Depth);
            }
            check(exact,$"uneven orbit strips preserve every shore and actor pixel and pick at yaw {view.Yaw}");
        }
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

        // The Standard Farm's interior bend has a side strip above the
        // right end of the wall. A broken strip must not raise a valley.
        var bend=new MapGeometry(w,h);
        int[] side={419,394,419,444,469,494,519,544};
        for(int y=0;y<side.Length;y++)
        {
            bend.Register(side[y],10,y);
            if(y!=2)bend.Register(side[y],14,y);
        }
        bend.TraceCorners();
        var bendOwner=new int[w*h];
        var bendKinds=new List<Kind>{Kind.Ground};
        bend.Join(bendOwner,bendKinds,new Dictionary<int,Sprite>());
        check(bend.Base(166,50)==32 && bendKinds[bendOwner[49*w+166]]==Kind.Ledge &&
            bend.Base(182,50)==0 && bend.Base(166,145)==0,
            "interior side corner carries the upper shelf without raising the adjoining valley");
        check(bend.Base(230,50)==0,"an interrupted side strip cannot raise an isolated shelf");
    }
}
