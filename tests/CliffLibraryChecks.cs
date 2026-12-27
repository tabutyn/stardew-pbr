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
        check(pages.Select(p=>p.Key).Distinct().Count()==4 && idSet.Count>=70 &&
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
        check(profile.Relief(7,28)>2f && profile.Relief(2,28)<-.2f &&
            profile.Relief(7,1)>0 && profile.Relief(7,2)==0 && profile.Relief(7,60)==0,
            "painted boulders project beyond dark joints and raised blades stop at the lip");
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
        foreach(var page in pages)Assembly(page,check);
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
                Side:id is 391 or 416?1:id is 394 or 419 or 444?-1:0);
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
                Math.Abs(land.Height(x)-rise*flights)<.1f && land.Height((h-1)*w+x)==0),
            label+"the connected landings rise once per flight across the whole formation");
        check(land.Ramps.Sum(r=>r.Right-r.Left)==page.Steps.Count/6*16 && land.Ramps.All(ramp=>{
            int walk=ramp.Left+8;
            float lifted=ramp.High-ramp.Low;
            float angle=MathF.Atan2(lifted*f.Reconstruction.ZScale,ramp.Bottom-ramp.Top-lifted)*180/MathF.PI;
            return Math.Abs(angle-45)<2 && lifted==rise-3 && land.Height((ramp.Top-1)*w+walk)==ramp.High &&
                land.Edges(ramp.Top*w+walk).Top==ramp.High &&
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
        if(page.Rock.ContainsValue(366))
        {
            int edge=194*w+140;
            check(land.Height(edge)>18 && land.FaceNormal(edge).Y>.8f &&
                scene.Blockers[209*w+140]>15 && scene.Blockers[209*w+144]==0,
                "Recessed trail keeps the front of the corner rock and its shadow ends at the turn");
            check(land.Height(28*w+266) is >51 and <53 && Math.Abs(land.Height(31*w+241)-rise)<.1f &&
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
                tiles[path/16*cols+x/16].Walkable && land.Height(path*w+x)==rise),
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
        if(page.Key==CliffAssembly.Hillside)
        {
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
