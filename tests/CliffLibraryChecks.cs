using System.Numerics;

namespace StardewPBR;

internal static class CliffLibraryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        using var stream=typeof(SpriteInventory).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
        var entries=SpriteInventory.Read(stream);
        var pages=CliffAssembly.Build().ToArray();
        var idSet=pages.SelectMany(p=>p.Models).ToHashSet();
        check(pages.Select(p=>p.Key).Distinct().Count()==4 && idSet.Count>=68 &&
            idSet.SetEquals(entries.Where(kv=>kv.Value.Category==CliffAssembly.Category).Select(kv=>kv.Key)) &&
            idSet.All(id=>entries[id] is {GeometryRevision:not null,Frame:int frame,Asset:string path} &&
                id==CliffAssembly.Id(frame) && id=="cliff:"+ShoreCatalog.Family(path)+":"+frame),
            "the Cliffs inventory and all four review assemblies cover exactly the same seasonal frames");

        var art=new CliffArt(467,492,517,542);
        check(CliffArt.Match(542,art.At)==art && CliffArt.Match(542,j=>j==2?-1:art.At(j))==null &&
            CliffArt.Match(442,new CliffArt(367,392,417,442).At)==null &&
            new CliffArt(367,392,417,442,342).Known && !new CliffArt(467,492,517,543).Known,
            "cliff matching requires the correct crest, wall, base and diagonal cap on one sheet");
        var profile=new CliffProfile(art,Ink);
        check(profile.Columns.Select((s,x)=>s is { } c && c.Lip==1+x%3 && c.Toe==59+x%3).All(b=>b),
            "cliff contours keep attached grass and ignore wall weeds and isolated chips under the base");
        var stock=new SpriteProfiles(48,128);
        stock.RegisterCliff(1,5,profile);
        check(stock.Trace(17,32,96,out int lip,out int toe) && lip==34 && toe==92 &&
            !stock.Trace(1,32,96,out _,out _) && !stock.Trace(17,0,64,out _,out _),
            "Standard Farm solid proxies use the same contacts without borrowing another course");
        foreach(var page in pages)Assembly(page,check);
    }

    // Deliberately uneven grass and broken stone with one floating fleck.
    static uint Ink(int id,int u,int v)
    {
        if(id is 542 or 543 && v>=11+u%3 && v!=15)return 0;
        if(id is 467 or 468 && v<1+u%3 || id==492 && v==5)return 0xff008800;
        return 0xff406080;
    }

    static void Assembly(CliffAssembly page,Action<bool,string> check)
    {
        const int cols=CliffAssembly.Width,w=cols*16,h=20*16;
        int rise=page.Key==CliffAssembly.Hillside?WalkLevels.HilltopRise:WalkLevels.Rise;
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
                Side:id is 391 or 416?1:id is 394 or 419 or 444?-1:0);
            if(id<0 || !SpriteProfiles.RockTile(id))continue;
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
                if(Ink(id,u,v) is uint ink && ink!=0)
                    profiles.Stone(x*16+u,y*16+v,128,ink==0xff008800);
        }
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h)){
            Reconstruction=Reconstruction.Game,Profiles=profiles,TerraceRise=rise};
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
                Math.Abs(land.Height(x)-rise*flights)<.1f && land.Height((h-1)*w+x)==0),
            label+"the connected landings rise once per flight across the whole formation");
        check(land.Ramps.Sum(r=>r.Right-r.Left)==page.Steps.Count/5*16 && land.Ramps.All(ramp=>{
            int walk=ramp.Left+8;
            return ramp.High-ramp.Low==MathF.Round(f.Reconstruction.StairRise(ramp.Bottom-ramp.Top)) &&
                land.Edges(ramp.Top*w+walk).Top==ramp.High &&
                land.Edges((ramp.Bottom-1)*w+walk).Bottom==ramp.Low &&
                !land.IsRamp(ramp.Bottom*w+walk) && land.Height(ramp.Bottom*w+walk)==ramp.Low;
        }) && land.Ramps.Any(r=>r.Low==0 && r.Left==page.Entrance.X*16) &&
            land.Height(page.Entrance.Y*16*w+page.Entrance.X*16)==0,
            label+"walkable 60 degree treads meet the upper and lower landings on the painted rows");
        if(page.Tiered)
        {
            var upper=land.Ramps.Single(r=>r.Low==rise);
            var lower=land.Ramps.Single(r=>r.Low==0);
            // The painted feet still flank the last tread. Cross on
            // the first free row in front of them.
            int path=upper.Bottom+16;
            check(path<lower.Top && Enumerable.Range(upper.Left,lower.Right-upper.Left).All(x=>
                tiles[path/16*cols+x/16].Walkable && land.Height(path*w+x)==rise),
                "the two offset flights connect through a walkable middle terrace");
        }
        int matches=0,returns=0,split=0;
        for(int i=0;i<w*h;i++)
        {
            if(!land.GradedCourse(i))continue;
            if(land.CliffReturn(i%w,i/w) && MathF.Abs(land.FaceNormal(i).X)>.75f)returns++;
            var s=land.Corners(i);
            if(i%w!=0 && land.GradedCourse(i-1))
            {
                var west=land.Corners(i-1);
                if(west.B!=s.A || west.C!=s.D)split++;
                matches++;
            }
            if(i>=w && land.GradedCourse(i-w))
            {
                var north=land.Corners(i-w);
                if(north.D!=s.A || north.C!=s.B)split++;
            }
        }
        check(matches>20000 && split==0 && (returns>0)==page.Rock.ContainsValue(366),
            label+"adjacent wall, corner and base cells share vertices on both axes");
        int footRow=page.Rock.Where(pair=>pair.Key.X==0 && pair.Value==542).Max(pair=>pair.Key.Y);
        int middle=(footRow+1)*16-34;
        var wall=Enumerable.Range(2,44).Select(x=>middle*w+x).ToArray();
        check(wall.All(i=>land.GradedCourse(i) && land.FaceNormal(i)==Vector3.UnitY &&
            land.Height(i)==land.Height(wall[0])) && scene.Height.Max()>=rise-1,
            label+"varying pixel edges blend into a plumb center with a raised shadow caster");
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
