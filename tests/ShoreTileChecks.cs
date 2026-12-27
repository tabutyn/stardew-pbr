using System.Numerics;

namespace StardewPBR;

static class ShoreTileChecks
{
    internal static void Run(Action<bool,string> check)
    {
        using var stream=typeof(SpriteInventoryChecks).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
        var entries=SpriteInventory.Read(stream);
        var shores=entries.Where(p=>p.Value.Category==ShoreCatalog.Category).ToArray();
        check(shores.Length>=282 && shores.All(p=>{
            var frame=p.Value;
            var patch=ShoreCatalog.Neighbourhood(frame);
            return frame.GeometryRevision!=null && patch[4]==p.Key && patch.Contains(null) &&
                patch.Count(k=>!string.IsNullOrEmpty(k))>=2 &&
                ShoreCatalog.Known(ShoreCatalog.Family(frame.Asset!),frame.Frame!.Value) &&
                patch.All(k=>string.IsNullOrEmpty(k) || entries[k].Category==ShoreCatalog.Category);
        }),"each shoreline example uses a registered center, a land boundary and valid connected frames");
        check(ShoreCatalog.Known(ShoreCatalog.Family("Maps/winter_outdoorsTileSheet"),184) &&
              !ShoreCatalog.Known("beach",184) && ShoreCatalog.Known("beach",141) &&
              ShoreCatalog.Known("outdoorsTileSheet2",1058) &&
              ShoreCatalog.Known("outdoorsTileSheet2",884) && !ShoreCatalog.Known("outdoorsTileSheet",884),
              "shoreline frames are scoped by atlas, shared across seasons and independent of map name");

        Assemblies(entries,check);

        var ink=new uint[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            ink[v*16+u]=v<(u<8?13:15)?0xff886655u:0x80808080u;
        var tile=new ShoreTile(Dry.N,-8,ink,184);
        check(Enumerable.Range(0,16).All(x=>tile.Height(x,2)==0) && tile.Height(6,3)==0 &&
            tile.Height(4,13)==-8 && tile.Height(11,13)>-8 &&
            tile.Panels.Any(p=>p.A.Z==0 && p.C.Z==-8 && p.A.X!=p.D.X && p.C.Y!=p.D.Y),
            "sprite height changes the run of the bank while its yellow cap and water stay level");

        uint[] widening=new uint[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<6+v/3;u++)widening[16*v+u]=0xff337799;
        var side=new ShoreTile(Dry.W,-8,widening);
        check(side.Height(6,11)>side.Height(6,6) && side.Height(0,11)==0 && side.Height(15,11)==-8,
            "a widening side sprite shifts its shoulder laterally between the two fixed planes");

        // Build every possible neighbourhood, including single-tile necks.
        bool closed=true;
        foreach(int level in new[]{-6,-8,-10})
        for(int bits=0;bits<256;bits++)
        {
            var m=new ShoreTile((Dry)bits,level,ink,184);
            bool Forward(Vector3 a,Vector3 b,Vector3 c)
            {
                var n=Vector3.Cross(b-a,c-a);
                return n.Z>0 && n.Z+n.Y>0;
            }
            closed&=m.Panels.All(p=>Forward(p.A,p.B,p.C) && Forward(p.A,p.C,p.D));
        }
        check(closed,"all 256 water neighbourhoods face forward in world and sprite space at three depths");

        const int n=7,w=n*16;
        bool Land(int x,int y)=>x<1 || y<1 || x>=n-1 || y>=n-1 ||
            x==1 && y==1 || x==3 && y is 2 or 3 || x==5 && y==4;
        var tiles=new TileInfo[n*n];
        var meshes=new ShoreTile?[n*n];
        var owners=new int[w*w];
        var rgb=new byte[w*w*3];
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            if(Land(x,y))continue;
            int j=y*n+x;
            tiles[j]=new TileInfo(true);
            var sides=ShoreTile.Neighbours(x,y,Land);
            if(sides!=0)meshes[j]=new ShoreTile(sides,-8,x%2==0?ink:null);
            for(int v=0;v<16;v++)
            for(int u=0;u<16;u++)
            {
                int i=(16*y+v)*w+16*x+u;
                if(meshes[j]?.Height(u,v)!=0)owners[i]=1;
                rgb[i*3]=(byte)(16*x+u+1);
                rgb[i*3+1]=(byte)(16*y+v+1);
            }
        }
        // Compare both endpoints of every shared side, including the
        // diagonal-only cells. A flat neighbour needs no interior knots.
        bool joined=true;
        for(int i=0;i<meshes.Length;i++)
        {
            if(meshes[i] is not { } m)continue;
            if(meshes[i-1] is { } left)
                for(int k=0;k<5;k++)
                {
                    var edge=left.Panels[20+k];
                    joined&=edge.B==m.Panels[k].A+Vector3.UnitX*16 &&
                            edge.C==m.Panels[k].D+Vector3.UnitX*16;
                }
            if(meshes[i-n] is { } top)
                for(int k=0;k<25;k+=5)
                {
                    var edge=top.Panels[k+4];
                    joined&=edge.D==m.Panels[k].A+Vector3.UnitY*16 &&
                            edge.C==m.Panels[k].B+Vector3.UnitY*16;
                }
        }
        check(joined,"neighbouring shoreline frames share the exact world coordinates of their boundary vertices");
        var scene=new Scene(new Frame(w,w,rgb,owners,
            new[]{new Sprite(Kind.Ground,0,0,w,w),new Sprite(Kind.Water,0,0,w,w)},
            Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,w)){
                Reconstruction=Reconstruction.Game,World=new(){Coast=meshes}});
        var mesh=Survey.Prepare(scene);
        check(mesh.Ground.All(p=>p.N.Z>0),"a winding bank with an island has no upright filler ribbons");
        foreach(int pitch in new[]{30,90})
        {
            var survey=new Survey(w,w,new Orbit(0,pitch),false,new uint[w*w],
                lens:new(w,w,Vector3.Zero,Vector2.Zero),mesh:mesh,calibration:Reconstruction.Game,elevationMap:pitch==90);
            survey.Draw(scene);
            int missed=0;
            for(int i=0;i<w*w;i++)
            {
                int x=i%w,y=i/w;
                if(survey.SurfaceAt(x,y) is not Vector3 p || (pitch==30?
                    Math.Abs(p.Z-scene.Pick(x,y).Point.Z)>.001f:
                    p.Z-scene.Terrain!.FloorAt(i) is < -.001f or >1.001f))missed++;
            }
            check(missed==0,$"connected shoreline geometry matches every {(pitch==30?"pick":"shadow floor")} ({missed} misses)");
        }
        check(scene.Terrain!.WaterPixels.All(i=>!scene.Water!.Receiver(i) ||
            scene.Height[i]==-8 && !scene.Terrain.Bank(i)),"only the shared flat water plane receives shoreline reflections");
    }

    static void Assemblies(Dictionary<string,SpriteEntry> entries,Action<bool,string> check)
    {
        const int aisle=12;
        var pages=ShoreLayout.Build(entries,aisle).ToArray();
        var ids=entries.Where(p=>p.Value.Category==ShoreCatalog.Category).Select(p=>p.Key);
        check(pages.Length==pages.Select(p=>p.Key).Distinct().Count() &&
            pages.SelectMany(p=>p.Models).OrderBy(id=>id).SequenceEqual(ids.OrderBy(id=>id)) &&
            pages.All(p=>p.Models.All(id=>p.Water.Values.Count(value=>value==id)>=2)),
            "each inventory shoreline has one home page with multiple instances of its own art");

        bool edges=true,selection=true,connected=true;
        foreach(var layout in pages)
        {
            bool Land(int x,int y)=>!layout.Water.ContainsKey((x,y));
            var unseen=layout.Water.Keys.ToHashSet();
            var widths=new List<int>();
            while(unseen.Count>0)
            {
                var start=unseen.First();
                var queue=new Queue<(int X,int Y)>();
                queue.Enqueue(start);
                unseen.Remove(start);
                int count=0,left=start.X,right=start.X;
                while(queue.TryDequeue(out var cell))
                {
                    var (x,y)=cell;
                    count++;
                    left=Math.Min(left,x);
                    right=Math.Max(right,x);
                    foreach(var next in new[]{(x-1,y),(x+1,y),(x,y-1),(x,y+1)})
                        if(unseen.Remove(next))queue.Enqueue(next);
                }
                connected&=count>=32;
                widths.Add(right-left+1);
            }
            connected&=widths.Count>=2 && (layout.Label is "Beach" or "River mouth" ||
                widths.Any(width=>width>=20) && widths.Any(width=>width<15)) &&
                layout.Water.Keys.All(t=>t.Y>=1 && t.Y<20 && t.X>=2 && t.X<layout.End) &&
                !layout.Water.ContainsKey(layout.Entrance);
            foreach(var (pos,id) in layout.Water)
            {
                var mask=ShoreTile.Neighbours(pos.X,pos.Y,Land);
                if(id.Length==0)
                {
                    edges&=(mask&(Dry.N|Dry.E|Dry.S|Dry.W))==0;
                    selection&=layout.TileAt(pos.X*16+8,pos.Y*16+8)==null;
                    continue;
                }
                var patch=ShoreCatalog.Neighbourhood(entries[id]);
                var example=ShoreTile.Neighbours(1,1,(x,y)=>patch[y*3+x]==null);
                var role=ShoreLayout.Role(example);
                int side=layout.SandReturn(pos.X,pos.Y);
                if(side>=0)
                {
                    var under=ShoreCatalog.Neighbourhood(entries["shore:beach:"+side]);
                    role|=ShoreLayout.Role(ShoreTile.Neighbours(1,1,(x,y)=>under[y*3+x]==null));
                }
                edges&=mask!=0 && ShoreLayout.Role(mask)==role;
                var tile=new ShoreTile(mask,-8,null);
                foreach(int u in new[]{0,7,15})
                foreach(int v in new[]{0,7,15})
                {
                    float z=tile.Height(u,v);
                    float worldY=pos.Y*16+v+.5f+z;
                    selection&=layout.TileAt(pos.X*16+u+.5f,worldY-z)==pos;
                }
            }
        }
        check(connected,"ponds, rivers and coastal bays have dry entrances and no isolated samples");
        check(edges,"every assembly bank including inside corners faces the same way as its native sprite");
        check(selection,"projected shoreline picks distinguish both banks, exclude open water and retain the clicked copy");
        var forest=pages.First();
        var farm=pages.Single(p=>p.Label=="Farm");
        var mountain=pages.Single(p=>p.Label=="Mountain");
        check(forest.Label=="Forest" && pages.Where(p=>p.Label!="River mouth")
            .All(p=>p.Water.Values.All(id=>id=="" || p.Models.Contains(id))) &&
            farm.Models.Contains("shore:outdoorsTileSheet:184") && mountain.Models.Contains("shore:outdoorsTileSheet:709") &&
            forest.Models.Contains("shore:outdoorsTileSheet2:537"),
            "the grass shore opens first and ordinary assemblies never substitute another palette for a missing turn");
        bool grass=true;
        foreach(var page in pages)
        for(int y=0;y<20;y++)
        for(int x=0;x<page.End;x++)
        {
            if(page.Water.ContainsKey((x,y)) || page.Board(x,y))continue;
            if(page==forest || ShoreTile.Neighbours(x,y,(u,v)=>page.Water.ContainsKey((u,v)))==0)
                grass&=page.Ground(x,y)==175;
        }
        check(grass && farm.Ground(10,1)==201 && mountain.Ground(10,1)==655,
            "seasonal grass covers dry ground right to the forest bank and meets each soil with its own one-tile border");
        var beach=pages.Single(p=>p.Label=="Beach");
        check(beach.Water.Where(c=>c.Value!="").All(c=>
            (entries[c.Value].Frame>=370)==(ShoreTile.Neighbours(c.Key.X,c.Key.Y,beach.Board)!=0)),
            "only timber receives the pier trim while the beach uses sand");
        var mouth=pages.Single(p=>p.Label=="River mouth");
        check(mouth.Water.Where(c=>c.Value=="shore:outdoorsTileSheet2:417")
            .All(c=>mouth.Water[(c.Key.X+1,c.Key.Y)]=="shore:outdoorsTileSheet2:418"),
            "the two halves of each waterfall lip meet in a narrow channel");
        check(pages.Single(p=>p.Label=="Swamp").WaterBase==("Maps/witchSwampTiles",7) &&
            pages.Single(p=>p.Label=="Marsh").WaterBase==("Maps/bugLandTiles",7) &&
            pages.Single(p=>p.Label=="Oasis").WaterBase==("Maps/DesertTiles",124),
            "opaque shore paint and the open water behind it use the same native sheet");
        foreach(var (page,first) in new[]{(farm,1024),(mountain,1028),(forest,1032)})
        {
            string Id(int n)=>"shore:outdoorsTileSheet2:"+n;
            check(page.Water.Where(c=>c.Value==Id(first+1)).All(c=>
                page.Water.GetValueOrDefault((c.Key.X-1,c.Key.Y))==Id(first) &&
                page.Water.GetValueOrDefault((c.Key.X+1,c.Key.Y))==Id(first+2)),
                $"the {page.Label} waterline keeps all three parts of the painted edge together");
        }
        var rebuilt=ShoreLayout.Build(entries.Reverse().ToDictionary(p=>p.Key,p=>p.Value with
            {ReviewedRevision=p.Value.GeometryRevision}),aisle).ToDictionary(p=>p.Key);
        check(pages.All(page=>page.Water.SequenceEqual(rebuilt[page.Key].Water)),
            "approval and inventory ordering leave each assembly and its comment coordinates in place");
    }
}
