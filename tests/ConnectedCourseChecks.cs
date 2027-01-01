using System.Numerics;

namespace StardewPBR;

internal static class ConnectedCourseChecks
{
    static void CheckPatterns(Action<bool,string> check)
    {
        var labels=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(AtlasDefaults.Published.Value)!;
        SpriteAssignments.Bind(labels);
        check(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(labels).Length<=65536,
            "published Atlas defaults contain only valid, size-limited role assignments");
        var sprite=new SpritePattern.Member(3,2,"Back","floor",16,106);
        SpritePattern Draw(params SpritePattern.Step[] steps)=>new("test","Draft","Room",true,true,new[]{sprite},steps);
        float[] outline={2,2,12,2,12,12,2,12};
        var top=new SpritePattern.Step("Polygon","Top",outline,1,2,0,0);
        var bevel=Draw(top with {Bevel=2}).Compile();
        check(bevel.Point(1,7,0).Z==0 && bevel.Point(2,7,0).Z==0 && bevel.Point(3,7,0).Z==1 &&
            bevel.Point(4,7,0).Z==2 && bevel.Point(12,7,0).Z==0,"inward bevel leaves adjacent material untouched");
        var dome=Draw(top with {Action="Bulge"}).Compile();
        check(dome.Point(2,7,0).Z==0 && dome.Point(4,7,0).Z>0 && dome.Point(7,7,0).Z==2,
            "bulge uses distance inside the polygon");
        var cut=Draw(top,new SpritePattern.Step("Line","Inset",new[]{6.5f,.5f,6.5f,15.5f},1,.25f,0,0)).Compile();
        check(cut.Point(6,8,0).Z==1.75f && cut.Point(5,8,1).Z==2 && cut.Point(7,8,0).Z==2,
            "single pixel seam keeps a sharp boundary on both sides");
        var seam=Draw(top,new SpritePattern.Step("Line","Inset",new[]{6f,2f,6f,12f},1,.5f,0,0)).Compile();
        check(seam.Point(5,8,1).Z==1.5f && seam.Point(6,8,0).Z==1.5f &&
            seam.Point(5,8,0).Z==2 && seam.Point(6,8,1).Z==2,"a narrow seam follows the shared edge");
        var wall=top with {Action="Front",Points=new float[]{2,12,12,12,12,16,2,16},Amount=0,Join=true};
        var grid=Draw(top with {Amount=4},wall).Compile();
        check(grid.Point(2,11,3)==grid.Point(2,12,0) && grid.Point(2,12,0).Y==grid.Point(2,15,3).Y &&
            grid.Point(2,15,3).Z==0,"a joined vertical front meets its flat top and lands at zero");
        var slope=Draw(wall with {Action="Slope",Angle=45,Join=false}).Compile();
        var delta=slope.Point(4,15,3)-slope.Point(4,12,0);
        check(Math.Abs(delta.Y+delta.Z)<.001f && delta.Y>0,"inclined plane follows the requested physical angle");
        var blades=Draw(top with {Action="Grass 2",Amount=1},
            top with {Action="Raise",Shape="Pixels",Points=new float[]{3,4,3,4,5,6}}).Compile();
        check(blades.Point(3,4,0)==new Vector3(3,7,3) && blades.Point(5,6,0).Z==3 && blades.Point(4,4,0).Z==1,
            "selected pixels lift once above the labeled base while preserving the original projection");
        bool Reject(SpritePattern d)
        {
            try{d.Compile();return false;}catch(InvalidDataException){return true;}
        }
        check(Reject(Draw(top with {Points=new float[]{3,4,10,5,17,16}})) &&
            Reject(Draw(top) with {Floor=false,Members=new[]{sprite,sprite}}) &&
            Reject(Draw(top with {Angle=float.NaN})),"reject malformed operations and duplicate layer members");
        var group=Draw(top) with {Floor=false,Members=new[]{sprite,sprite with {Layer="Buildings"},sprite with {Y=3}}};
        check(Draw().Compile().Z.Length==0 && Draw(top with {Amount=0}).Compile().Point(8,8,0)==new Vector3(8,8,0),
            "a plain surface has no displacement lattice");
        check(grid.Z.Length==17*17,"sculpting samples a single stamp at pixel corners");
        var panel=top with {Points=new float[]{0,0,16,0,16,16,0,16}};
        var joined=(Draw(panel) with {Floor=false,Members=new[]{sprite,sprite with {X=4}}}).Compile();
        check(joined.Z.Length==33*17 && joined.Point(15,8,1)==joined.Point(16,8,0) && joined.Point(16,8,0).Z==2,
            "two stamps share one complete column of control vertices");
        var guide=new SpritePattern.Step("Line","Raise",new float[]{3,1,4,14},1,0,0,0);
        check(Draw(panel,guide).Compile().Z.SequenceEqual(Draw(panel).Compile().Z),"unfinished outlines leave relief alone");

        PatternPlacement Place(int x,int y,float depth)
        {
            var d=Draw(panel with {Amount=depth});
            return new(new PatternStamp(d,d.Compile(),Enumerable.Repeat(0xffffffffu,256).ToArray()),x,y);
        }
        var west=Place(0,0,2);var east=Place(1,0,0);var corner=Place(1,1,3);
        var borders=new PatternBorders();
        borders.Include(west,0);borders.Include(east,0);borders.Include(corner,0);
        check(borders.Resolve(east,0,new(0,8,0))==new Vector3(0,10,2) &&
            borders.Resolve(west,0,new(16,18,2))==new Vector3(16,19,3) &&
            borders.Resolve(east,0,new(0,16,0))==new Vector3(0,19,3),
            "separately placed floor stamps meet along their edge and at a common corner");
        check(borders.Resolve(east,5,new(0,8,0)).Z==0 && borders.Occupied(east,0,-1,8) &&
            !borders.Occupied(east,5,-1,8),"floor edge sharing respects storeys");
        var hole=Place(0,0,4);
        Array.Clear(hole.Stamp.Ink);
        borders.Include(hole,0);
        check(borders.Resolve(east,0,new(0,8,0)).Z==2,"transparent stamps contribute no edge constraints");
        check(group.Compile() is {Width:16,Height:32},"overlapping layers use a common stencil origin");
    }

    static void CheckPromotion(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet",name="outdoorsTileSheet#526";
        var key=new SpriteKey(sheet,526);
        var assigned=SpriteAssignments.Bind(new Dictionary<string,string>{{name,"Crest"}});
        var original=SpriteTile.Get(key);
        var crest=SpriteTile.Get(key,assigned[key]);
        check(!original.Barrier && crest.StartsCourse && crest.Key==key && crest.Top-crest.Bottom==16 &&
            crest.Bottom==SpriteTile.Get(key,TerrainRole.Wall).Top &&
            SpriteTile.Get(key,TerrainRole.Base).Bottom==0,"a new structural assignment has a straight course profile and keeps its identity");
        var levels=new float[225];
        levels[7*15+7]=2;
        var book=TerrainSculpt.Empty with {Tiles=new(){{name,new(new string('6',256),new float[5],new float[225],levels)}}};
        var models=book.Compile();
        var map=new TerrainSpriteMap.Builder(3,1,TerrainLayout.Legacy,assigned,models);
        for(int x=0;x<3;x++)map.Add(x,0,new(sheet,"Front",key.Id,TerrainRole.Ground),
            sample:(u,_)=>u<4?0:0xff123456);
        var land=map.Finish().Landscape!;
        var edited=land.At(0,0).Asset!;
        check(edited.StartsCourse && edited==land.At(2,0).Asset && edited.Body.Labels?[0]=='6' &&
            edited.Cell(8,8).A==crest.Cell(8,8).A+2 && edited.Top==crest.Top &&
            land.Source(0,0) is { } ink && !ink.Solid(0) && ink.Solid(4),
            "promoted stamps share their edited body, material and original alpha stencil");
        var restored=new TerrainSpriteMap.Builder(1,1,TerrainLayout.Outdoor,models:models);
        restored.Add(0,0,new(sheet,"Front",key.Id,TerrainRole.Ground));
        check(restored.Finish().AssetFor(key)==original && !SpriteTile.CanAssign(new(sheet,289)) &&
            !SpriteTile.CanAssign(new("custom/"+sheet,key.Id)) && !SpriteTile.CanAssign(TerrainCatalog.FloorGrid),
            "undo leaves dormant edits off stock paint and protects treads, custom strides and internal geometry");
    }

    static void CheckAssignments(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet";
        var key=new SpriteKey(sheet,542);
        var native=SpriteTile.Get(key);
        var choices=new Dictionary<SpriteKey,TerrainRole>();
        TerrainSpriteMap Build()
        {
            var builder=new TerrainSpriteMap.Builder(2,4,TerrainLayout.Outdoor,choices);
            for(int x=0;x<2;x++)
            for(int y=0;y<4;y++)
            {
                builder.Add(x,y,new(sheet,"Back",175,TerrainRole.Ground));
                int id=new[]{467,492,542,543}[y];
                builder.Add(x,y,new(sheet,"Buildings",id,TerrainRole.Base),sample:(u,v)=>0xff112233);
            }
            return builder.Finish();
        }
        var original=Build();
        choices[key]=TerrainRole.Wall;
        var edited=Build();
        choices.Clear();
        check(Enumerable.Range(0,2).All(x=>edited.Landscape!.At(x,2).Asset is {Role:TerrainRole.Wall} a &&
            a.Key==key && a.Model==native.Model && !a.EndsCourse &&
            edited.Landscape.Source(x,2) is { } layer && layer.Source.Id==542 &&
            layer.Source.Role==TerrainRole.Wall && layer.Tile==a && layer.Color(0)==0xff112233),
            "a role edit keeps the native vertices, indices, identity and paint at every placement");
        choices[key]=TerrainRole.Ground;
        var floor=Build();
        choices.Clear();
        check(floor.AssetFor(key).Key==key && floor.AssetFor(key).Model.Indices.Length==6 &&
            floor.Landscape!.At(0,2).Asset==null && floor.ModelId(0,2,"Buildings")==-1,
            "ground removes the cliff constraint while retaining the source identity");
        // Two consecutive bases are a single landing. Reclassifying the
        // first one as Wall must join the run without replacing that body.
        choices[key]=TerrainRole.Crest;
        var crest=Build().AssetFor(key);
        choices.Clear();
        check(crest.StartsCourse && !crest.EndsCourse && crest.Model==native.Model &&
            edited.AssetFor(key).Role==TerrainRole.Wall && !edited.AssetFor(key).StartsCourse,
            "role changes affect the course contacts independently of mesh identity");
        check(original.Landscape!.At(0,2).Asset==SpriteTile.Get(key) &&
            Build().Landscape!.At(0,2)==original.Landscape.At(0,2),
            "restoring the original sprite assignment reproduces the original placement");
    }

    static void CheckDiagonal(Action<bool,string> check)
    {
        SpriteTile Stone(int id)=>SpriteTile.Get(new("outdoorsTileSheet",id));
        var top=Stone(296);var next=Stone(321);var bottom=Stone(346);
        bool level=true,vertical=true,joined=true;
        for(int i=0;i<16;i++)
        {
            var n=top.Cell(i,0);var w=top.Cell(0,i);
            level&=n.A==SpriteTile.Rise && n.B==n.A && w.A==n.A && w.D==n.A;
            var s=top.Cell(i,15);var e=top.Cell(15,i);
            // Along a 45 degree diagonal the projected wall has X + Y
            // constant, with world Y equal to source row plus elevation.
            vertical&=s.D+i==SpriteTile.Rise && s.C+i+1==SpriteTile.Rise &&
                e.B+i==SpriteTile.Rise && e.C+i+1==SpriteTile.Rise;
            bool Fit(SpriteTile a,SpriteTile b)
            {
                var v=a.Cell(i,15);var h=a.Cell(15,i);
                var y=b.Cell(i,0);var x=b.Cell(0,i);
                return v.D==y.A && v.C==y.B && h.B==x.A && h.C==x.D;
            }
            joined&=Fit(top,next)&&Fit(next,bottom);
        }
        check(level,"the diagonal crest shares all north and west samples with level ground");
        check(vertical,"the diagonal falls vertically from a 45 degree rim");
        check(joined,"the two wall rows share both diagonal edges including the four-way corner");
    }

    static void CheckSculpt(Action<bool,string> check)
    {
        const string family="outdoorsTileSheet",top=family+"#296",bottom=family+"#321";
        var key=new SpriteKey(family,296);
        var below=new SpriteKey(family,321);
        var delta=new float[225];
        delta[112]=1.5f;
        var labels=new string('0',256).ToCharArray();
        labels[136]='2';
        var edge=new float[15];
        edge[7]=.375f;
        var tile=new TerrainSculpt.Interior(new string(labels),new float[5],new float[225],delta,
            "01"+new string('0',254));
        var book=new TerrainSculpt(1,new(){{top,tile}},
            new[]{new TerrainSculpt.Border(new[]{top+"/2",bottom+"/0"},edge)},
            new[]{new TerrainSculpt.Junction(new[]{top+"/2",bottom+"/1"},.625f)});
        var side=new SpriteKey(family,419);
        var cut=new float[225];
        cut[7*15+14]=.25f; // X 15, Y 8. Two heights at one projected vertex.
        var edited=(TerrainSculpt.Empty with { Tiles=new(){{family+"#419",tile with {Heights=cut}}} }).Compile()[side];
        check(edited.Model.Indices.SequenceEqual(TerrainCatalog.Body(side).Model.Indices) &&
            edited.Cell(14,8).B==SpriteTile.Rise+.25f && edited.Cell(15,8).A==.25f,
            "a sculpt on the cut moves both endpoints without joining the shelf to the floor");
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".meshes.json");
        var store=new SculptStore(path);
        try
        {
            File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(book,TerrainSculpt.Json));
            check(store.Refresh() && !store.Refresh() && store.Models.Count==2,
                "a single authored sprite reloads its shared neighbor exactly once");
            var v=store.Models[key].Model.Vertices;
            float Shift(SpriteKey id,int n)
            {
                // Catalog index buffers may reorder vertices. Compare by source corner.
                int x=n%17,y=n/17;
                var model=TerrainCatalog.Body(id).Model;
                int panel=Math.Min(y,15)*16+Math.Min(x,15);
                int corner=y==16?(x==16?2:5):(x==16?1:0);
                int vertex=model.Indices[6*panel+corner];
                return store.Models[id].Model.Vertices[vertex].Z-model.Vertices[vertex].Z;
            }
            var original=TerrainCatalog.Body(key).Model;
            check(v.Length==original.Vertices.Length && Enumerable.Range(0,v.Length).All(i=>
                v[i].X==original.Vertices[i].X &&
                Math.Abs(v[i].Y-v[i].Z-(original.Vertices[i].Y-original.Vertices[i].Z))<.0001f)
                && Shift(key,144)==1.5f && Shift(below,144)==0,"sculpt preserves every projected vertex and isolates the interior");
            check(Shift(key,280)==.375f && Shift(below,8)==.375f && Shift(key,288)==.625f && Shift(below,16)==.625f,
                "opposite edges and incident corners read one displacement each");
            var builder=new TerrainSpriteMap.Builder(1,2,TerrainLayout.Outdoor,models:store.Models);
            builder.Add(0,0,new(family,"Buildings",296,TerrainRole.Crest),sample:(x,y)=>x+y==0?0u:0xff112233u);
            builder.Add(0,1,new(family,"Buildings",321,TerrainRole.Wall),sample:(x,y)=>0xff112233);
            var landscape=builder.Finish().Landscape!;
            var masked=landscape.Layers(0,0)!;
            check(!masked.Covered(0) && masked.Covered(1) && masked.Parts.Length==1 &&
                masked.At(1).Mesh.Model.Vertices==v && masked.At(1).Mesh.Model.Indices.Length==255*6-3 &&
                masked.At(136).Layer.Finish(136,false)==Kind.Grass &&
                landscape.At(0,1).Asset?.Body==store.Models[below],
                "rigid placement keeps authored materials and bevels with no wall behind an alpha hole");
            var previous=store.Models;
            var bad=book with {Corners=book.Corners.Concat(book.Corners).ToArray()};
            File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(bad,TerrainSculpt.Json));
            bool refused=false;
            try{store.Refresh(true);}catch(InvalidDataException){refused=true;}
            check(refused && previous==store.Models,"reject duplicate corner writers without replacing valid shapes");
            File.Delete(path);
            check(store.Refresh() && store.Models.Count==0,"removing a sculpt library restores native bodies");
        }
        finally{File.Delete(path);}
    }

    static void CheckSharedCorrections(Action<bool,string> check)
    {
        var file=Path.Combine(Path.GetTempPath(),"pbr-assign-"+Guid.NewGuid().ToString("N")+".json");
        var reader=new SpriteAssignments(file);
        var key=new SpriteKey("outdoorsTileSheet",542);
        var wall=SpriteTile.Get(key,TerrainRole.Wall);
        TerrainSpriteMap Map(TerrainLayout layout,string season,int column,uint ink)
        {
            var builder=new TerrainSpriteMap.Builder(5,1,layout,reader.Roles);
            string sheet=TerrainSprite.SheetFamily($"Maps/{season}_outdoorsTileSheet",25);
            builder.Add(column,0,new(sheet,"Buildings",542,TerrainRole.Base),sample:(_,_)=>ink);
            return builder.Finish();
        }
        try
        {
            check(TerrainSprite.SheetFamily(@"Maps\summer_OUTDOORSTILESHEET.xnb",25)==key.Family &&
                TerrainSprite.SheetFamily("Maps/fall_town",32)=="town" &&
                TerrainSprite.SheetFamily("outdoorsTileSheet",16)!=key.Family,
                "sprites use matching sheet layout across path conventions and skins");
            check(!reader.Refresh() && reader.Roles.Count==0,"no reviewer file keeps stock terrain");
            var old=Map(TerrainLayout.Outdoor,"spring",0,0xff334455);
            File.WriteAllText(file,"{\"outdoorsTileSheet#542\":\"Wall\",\"outdoorsTileSheet#517\":\"Ground\"}");
            check(reader.Refresh() && !reader.Refresh() && reader.Roles[key]==TerrainRole.Wall &&
                reader.Roles[new("outdoorsTileSheet",517)]==TerrainRole.Ground,"only roles persist in a stable snapshot");
            var forest=Map(TerrainLayout.Forest,"fall",3,0xff226611);
            var partial=Map(TerrainLayout.Legacy,"winter",4,0xffeeffff);
            check(forest.Landscape?.At(3,0).Asset==wall && partial.Landscape?.At(4,0).Asset==wall &&
                partial.Landscape.Source(4,0)?.Color(0)==0xffeeffff && forest.Landscape.Source(3,0)?.Color(0)==0xff226611,
                "sprite corrections follow seasonal art across layouts including isolated stamps");
            check(forest.Tile(3,0,"Buildings")==542 && forest.ModelId(3,0,"Buildings")==542,
                "pattern matching sees the corrected role while paint still uses the source ID");
            check(old.AssetFor(key)==SpriteTile.Get(key) &&
                forest.AssetFor(new("outdoorsTileSheet2",542))==SpriteTile.Get(new("outdoorsTileSheet2",542)),
                "unrelated atlases and in-flight captures stay independent");
            var other=new TerrainSpriteMap.Builder(1,1,TerrainLayout.Legacy,reader.Roles);
            other.Add(0,0,new("town","Back",542,TerrainRole.Ground));
            check(!other.Finish().UsesAssets,"unrelated legacy maps keep their layout");
            var panel=new RoomKey("farmhouse_tiles",12,204);
            var assignment=panel.Assignment("Buildings");
            File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new Dictionary<string,string>{
                ["outdoorsTileSheet#542"]="Wall",[assignment]="Wall"
            }));
            check(reader.Refresh() && reader.Roles.Count==1 && reader.Choices[assignment]=="Wall" &&
                !reader.Choices.ContainsKey(panel.Assignment("Front")) &&
                !reader.Choices.ContainsKey(new RoomKey("towninterior",32,204).Assignment("Buildings")),
                "interior role edits are independent of outdoor roles and other sheets and layers");
            foreach(var invalid in new[]{"outdoorsTileSheet#517","town#998","Edge","plane","3","1","Wall, Crest","Stairs",""})
            {
                bool refused=false;
                File.WriteAllText(file,"{\"outdoorsTileSheet#542\":\""+invalid+"\"}");
                try{reader.Refresh();}catch(InvalidDataException){refused=true;}
                check(refused && reader.Roles[key]==TerrainRole.Wall,
                    "a body replacement or invalid role cannot replace the last valid snapshot ("+invalid+")");
            }
            File.WriteAllText(file,"{}");
            check(reader.Refresh() && reader.Roles.Count==0 && forest.AssetFor(key)==wall &&
                Map(TerrainLayout.Forest,"summer",1,0xff116611).AssetFor(key)==SpriteTile.Get(key),
                "undo restores stock terrain on the next capture without mutating the current scene");
        }
        finally{File.Delete(file);}
    }

    internal static void Run(Action<bool,string> check)
    {
        CheckRockRuns(check);
        CheckBoundaryShelf(check);
        CheckCatalog(check);
        CheckAssignments(check);
        CheckPromotion(check);
        CheckPatterns(check);
        CheckDiagonal(check);
        CheckSculpt(check);
        CheckSharedCorrections(check);
        CheckLongField(check);
        const int width=18,height=24;
        const string rock="outdoorsTileSheet";
        // Repeat a two-storey course outside Forest at an offset. The
        // complete map determines the contact, even on a clipped camera.
        var b=new TerrainSpriteMap.Builder(width,height,TerrainLayout.Outdoor);
        int[] ids={465,490,515,540,468,493,518,543};
        int Head(int x)=>5+Math.Clamp(x-6,0,5);
        for(int x=0;x<width;x++)
        {
            for(int y=0;y<height;y++)b.Add(x,y,new(rock,"Back",175,TerrainRole.Ground));
            for(int row=0;row<ids.Length;row++)
                b.Add(x,Head(x)+row,new(rock,"Buildings",ids[row],TerrainRole.Wall));
        }
        var map=b.Finish();
        var land=map.Landscape!;
        int samples=0;
        bool shared=true,physical=true;
        for(int x=0;x<width;x++)
        for(int y=Head(x);y<Head(x)+8;y++)
        {
            var a=land.At(x,y);
            shared&=a.Asset==SpriteTile.Get(new(rock,ids[y-Head(x)])) &&
                a.Mount==land.At(0,Head(0)+y-Head(x)).Mount;
            for(int u=0;u<16;u++)
            for(int v=0;v<16;v++)
            {
                var c=a.Cell(u,v);
                physical&=c==a.Asset!.Cell(u,v) && float.IsFinite(c.Center);
                samples++;
            }
        }
        check(shared && physical && samples==width*8*256,
            $"offset double course retains its authored local geometry across {samples} cells");
        check(land.Conflicts.Length>0,"incompatible contacts remain measurable after assembly");
        Scene Crop(int x,int y,int cols,int rows)
        {
            int w=cols*16,h=rows*16;
            return new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],new[]{new Sprite(Kind.Ground,0,0,w,h)},
                Array.Empty<Vector2>(),Tiles:new TileInfo[cols*rows],Area:new(x*16,y*16,w,h))
                {TerrainSprites=map,Reconstruction=Reconstruction.Game});
        }
        var scene=Crop(0,0,width,height);
        var crop=Crop(5,6,8,11);
        bool stable=true;
        for(int y=0;y<crop.H;y++)
        for(int x=0;x<crop.W;x++)
            stable&=scene.Pick(x+80,y+96).Point.Z==crop.Pick(x,y).Point.Z;
        check(stable,"clipped crests, middles and toes keep identical depths after panning");
        var mesh=Survey.Prepare(scene);
        var target=scene.Pick(136,160).Point;
        var lens=new OrbitLens(72,60,target,new(36,30),1.5f);
        var snapshot=mesh.Ground.ToArray();
        foreach(int yaw in new[]{0,48,-48,85,-85})
        {
            var camera=new Survey(scene.W,scene.H,new(yaw,yaw==0?30:42),false,new uint[72*60],null,
                lens,mesh,calibration:Reconstruction.Game,channel:DisplayMode.Mesh);
            camera.Draw(scene);
            int lost=0;
            for(int y=0;y<60;y++)
            for(int x=0;x<72;x++)
                if(camera.SurfaceAt(x,y) is not { } q || !float.IsFinite(q.Z))lost++;
            // A deliberately incompatible fixture must stay complete from
            // the native camera without generating hidden closure panels.
            check((yaw==0?lost==0:lost<72*60/2) && mesh.Ground.SequenceEqual(snapshot) &&
                !mesh.Ground.Any(q=>q.Unpainted && q.RockSide),
                $"the camera at {yaw} degrees sees only supplied meshes ({lost} open samples)");
        }

        var sprite=new TerrainSprite(rock,"Buildings",441,TerrainRole.Crest);
        var seasonal=new TerrainSpriteMap.Builder(1,1,TerrainLayout.Outdoor);
        seasonal.Add(0,0,sprite,sample:(x,y)=>x<8?0xff223344u:0u,profile:(x,y)=>x<8?0u:0xff8899aau);
        var part=seasonal.Finish().TerrainStack(0,0,sprite with {Role=SpriteTile.Get(new(rock,441)).Role}).Single();
        check(!part.Solid(0) && part.Solid(15) && part.Color(0)==0xff223344 && part.Color(15)==0,
            "seasonal alpha cannot move a structural contact or substitute reference colors");

        var lipMask=new uint[256];
        lipMask[8*16+2]=0xff112233;
        var turn=new SpriteLayer(new(rock,"Front",439,TerrainRole.Wall),SpriteTile.Get(new(rock,439)),null,lipMask);
        var rear=turn.Tile.Boundary!.Value;
        var open=new SpriteLandscape.Stair(32,96,137,0);
        var closed=open with {West=new SpriteLandscape.Shoulder(3,54)};
        check(turn.Lip(rear,open,2)==8 && turn.Lip(rear,open,1)==16 && turn.Lip(rear,closed,2)==6 &&
            (turn with {Source=turn.Source with {Layer="Buildings"}}).Lip(rear,open,2)==6,
            "the front fringe exposes its path while a paired corner and solid wall retain their square sockets");
        int Fall(int x,int y)=>y is >=0 and <7 && x is >=0 and <=5?
            145+36*y+(x==0?0:x==5?3:x%2+1):-1;
        check(RiverFall.WidthAt(Fall,0,0)==8 &&
            RiverFall.WidthAt((x,y)=>x==5 && y==3?-1:Fall(x,y),0,0)==0,
            "a wide waterfall requires both complete flanks around repeated center columns");
        var frames=new[]{Enumerable.Repeat(0xffabcdefu,64*112).ToArray()};
        var tail=new RiverFall(default,frames,80,80,RiverFall.Cascade(4));
        var head=new RiverFall(default,frames,0,0,RiverFall.Cascade(4)){Next=tail};
        head.Seat(default,null,Terrain.DefaultWater);
        check(head.Curtain(8,32)==null && head.Curtain(96,112)==tail && head.Covers(96,112) &&
            head.Sample(96,112,0,out var ink,out var point,out var normal) && ink==0xffabcdefu &&
            point.Y-point.Z==112.5f && Math.Abs(normal.Z)<.001f &&
            tail.Point(16,26).Y==tail.Point(16,80).Y && tail.Point(16,80).Z==Terrain.DefaultWater,
            "separate drops have vertical water, a level impact and registered animated picks");
        int Board(int x,int y)=>x==3?y switch {4=>809,5=>910,6=>859,7=>885,_=>-1}:-1;
        check(Terrain.PathLanding(175,3,3,Board) && !Terrain.PathLanding(175,3,3,(x,y)=>y==6?-1:Board(x,y)) &&
            !Terrain.PathLanding(175,1,3,Board),"mixed plank landings need a continuous span and a matching toe");
        check(ShoreFit.OpenBed(rock,25,1246,false) && ShoreFit.OpenBed(rock,25,1322,false) &&
            !ShoreFit.OpenBed(rock,25,1322,true) && !ShoreFit.OpenBed("other",25,1246,false),
            "submerged art does not raise islands or erase a real bank overlay");
    }

    static void CheckRockRuns(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet";
        SpriteLandscape Layout(int[][] columns,bool reverse=false,Dictionary<SpriteKey,TerrainRole>? edits=null)
        {
            var b=new TerrainSpriteMap.Builder(columns.Length,14,TerrainLayout.Outdoor,edits);
            for(int x=0;x<columns.Length;x++)
            {
                for(int y=0;y<14;y++)b.Add(x,y,new(sheet,"Back",175,TerrainRole.Ground));
                var run=columns[reverse?columns.Length-x-1:x];
                for(int j=0;j<run.Length;j++)
                {
                    int id=run[j];
                    if(id!=0)b.Add(x,j+2,new(id<0?"outdoorsTileSheet2":sheet,"Buildings",
                        Math.Abs(id),TerrainRole.Ground));
                }
            }
            return b.Finish().Landscape!;
        }
        bool Joined(SpriteLandscape s,int x,int y,int count)=>Enumerable.Range(y,count).All(j=>
            SpriteLandscape.HorizontalGap(s.At(x,j),s.At(x+1,j))==0 &&
            (j==y || SpriteLandscape.VerticalGap(s.At(x+1,j-1),s.At(x+1,j))==0));
        int[] plain={468,493,518,447,518,543};
        int[] painted={467,372,373,398,517,542};
        int[] side={0,291,441,602,797,823,541};
        foreach(bool reverse in new[]{false,true})
        {
            var run=Layout(new[]{plain,painted,side},reverse);
            int x=reverse?0:2;
            check(Joined(run,reverse?1:0,2,6) && Joined(run,reverse?0:1,3,5) &&
                CliffSpan.Bend(run.At(x,4).Asset!.Key) &&
                run.At(x,8).Mount+run.At(x,8).Asset!.Bottom==run.At(1,7).Mount,
                $"offset toe keeps both straight walls joined, mirrored={reverse}");
            var face=run.At(x,5).Asset!;
            var a=face.Cell(0,0);var b=face.Cell(15,0);
            check(Math.Abs(a.A-b.B)==16 && a.D==a.A-1 && b.C==b.B-1,
                $"the bend runs sideways with vertical outside rails, mirrored={reverse}");
        }
        int[] jamb={468,493,492,447,1658,1683,1708};
        int[] lintel={468,372,493,372,1659};
        var arch=Layout(new[]{jamb,jamb,lintel,new[]{290,492,447,518,1660,1685,1710}});
        check(Joined(arch,1,2,5) && Joined(arch,2,2,5) && arch.At(2,7).Asset==null &&
            arch.At(2,8).Asset==null && arch.Socket(40,16*7).A<arch.Socket(40,16*7-1).D,
            "two matching pillars carry the existing stones above a clear doorway");
        var turn=Layout(new[]{plain,painted,new[]{0,367,392,500,517,602,519,544}});
        check(CliffSpan.Bend(turn.At(2,4).Asset!.Key) && Joined(turn,1,3,5),
            "a two-row stagger selects the wider rigid turn and keeps its shared edge");
        int[] near={468,493,492,447,372,518,517,543};
        int[] elbow={291,441,466,491,516,491,516,541};
        int[] far={0,0,468,492,493,518,493,491,516,541};
        int[] farSupport={0,0,468,493,492,447,372,518,517,543};
        var offset=Layout(new[]{near,elbow,far,farSupport});
        check(CliffSpan.Bend(offset.At(1,2).Asset!.Key) && Joined(offset,0,2,8) &&
            Joined(offset,1,4,6) && Joined(offset,2,4,8),
            "two offset fronts meet the same rigid turn at both rails, including the repeated corner");
        int[] tall={467,492,518,448,492,493,517,542};
        int[] covered={468,489,492,-70,-67,-51,-1,543};
        var pair=Layout(new[]{tall,covered});
        check(Joined(pair,0,2,8) && pair.Socket(20,32).A-pair.Socket(20,159).D==2*SpriteTile.Rise,
            "alternate vine and crack frames use the same full double-height ports");
        var start=Layout(new[]{new[]{464,489,514,539},new[]{440,465,490,515,540}});
        check(CliffSpan.Alternate(start.At(1,2).Asset!.Key) && Joined(start,0,2,2),
            "paired diagonal lips meet the adjacent crest and wall at both ends of every pixel");
        var free=Layout(new[]{new[]{440,324,349,922}});
        check(!CliffSpan.Alternate(free.At(0,2).Asset!.Key),"a short lip keeps its own baked profile");
        var edited=Layout(new[]{plain,painted,side},edits:new(){[new(sheet,602)]=TerrainRole.Ground});
        check(edited.At(2,5).Asset==null && !edited.Spans(2,4),
            "an assigned ground tile interrupts a turn without receiving an inferred body");
    }

    static void CheckLongField(Action<bool,string> check)
    {
        // Two connected fields, separated by a double-height wall. A
        // single short column should never cut a trench behind its crest.
        const int width=7,top=16;
        const string family="outdoorsTileSheet";
        var builder=new TerrainSpriteMap.Builder(width,32,TerrainLayout.Forest);
        int[] tall={467,492,517,542,467,492,517,542};
        for(int x=0;x<width;x++)
        {
            for(int y=0;y<32;y++)builder.Add(x,y,new(family,"Back",175,TerrainRole.Ground));
            for(int j=0;j<(x==3?6:8);j++)
                builder.Add(x,top+j,new(family,"Buildings",tall[j],TerrainRole.Wall));
        }
        var world=builder.Finish().Landscape!;
        float plateau=world.Socket(0,0).A;
        check(plateau-world.Socket(0,31*16).A==2*SpriteTile.Rise &&
            Enumerable.Range(0,top*16).All(y=>Enumerable.Range(0,width).All(x=>
                world.Socket(x*16+8,y).Center==plateau)),
            "a rigid column cannot grade a stripe through a continuous high field");
    }

    static void CheckCatalog(Action<bool,string> check)
    {
        bool complete=true;
        var vertices=new HashSet<Vector3[]>();
        var indices=new HashSet<int[]>();
        foreach(var key in TerrainCatalog.Registered())
        {
            var tile=SpriteTile.Get(key);
            var body=TerrainCatalog.Body(key);
            complete&=tile.Key==key && vertices.Add(body.Model.Vertices) && indices.Add(body.Model.Indices);
            complete&=body==tile.Body && body.Panels.Length==256 && body.Model.Indices.Length==1536;
            for(int j=0;j<256;j++)
            {
                var p=body.Panels[j];
                complete&=float.IsFinite(p.Normal.LengthSquared()) &&
                    p.A.X==j%16 && p.C.X==j%16+1 &&
                    Math.Abs(p.A.Y-p.A.Z-j/16)<.001f && Math.Abs(p.C.Y-p.C.Z-j/16-1)<.001f;
            }
        }
        check(complete,"each registered ID owns a separate indexed model with complete pixel coverage");
        var soil=SpriteTile.Get(new("outdoorsTileSheet",175));
        check(soil.Model!=SpriteTile.Get(new("outdoorsTileSheet",537)).Model &&
            soil.Model==SpriteTile.Get(soil.Key).Model,"level soil has per-ID models and reuses repeated instances");
        const string outdoors="outdoorsTileSheet";
        var crests=new[]{291,316,341,366,294,319,344,369,391,394,416,419,412,415,317,413,414,438,439,441,444,467};
        check(crests.All(id=>SpriteTile.Get(new(outdoors,id)).Role==TerrainRole.Crest &&
            TerrainSprite.Classify("Farm",outdoors,25,"Buildings",2,9,id)==TerrainRole.Crest),
            "straight, wrapping, back and corner crests have a single role in capture and placement");
        check(SpriteTile.Get(new(outdoors,369)).EndsCourse && !SpriteTile.Get(new(outdoors,369)).StartsCourse &&
            SpriteTile.Get(new(outdoors,294)).StartsCourse && SpriteTile.Get(new(outdoors,369)).Model!=SpriteTile.Get(new(outdoors,294)).Model,
            "a vertical crest retains both end contacts and each stamp's own geometry");

        var returns=new TerrainSpriteMap.Builder(2,4,TerrainLayout.Outdoor);
        for(int y=0;y<4;y++)
        for(int x=0;x<2;x++)
            returns.Add(x,y,new(outdoors,"Buildings",(x==0?291:294)+25*y,TerrainRole.Ground));
        var bend=returns.Finish();
        check(bend.Stamps().All(stamp=>stamp.Sprite.Role==TerrainRole.Crest) &&
            bend.OutdoorFoot(0,3)==366 && bend.OutdoorFoot(1,3)==369 &&
            bend.OutdoorFoot(1,2)==0,"both descending crests reach the floor without requiring a Base label");

        var source=new TerrainSpriteMap.Builder(1,1,TerrainLayout.Outdoor);
        const string family="outdoorsTileSheet";
        source.Add(0,0,new(family,"Back",537,TerrainRole.Ground),sample:(_,_)=>0xff123456u);
        source.Add(0,0,new(family,"Buildings",416,TerrainRole.Wall),
            sample:(u,v)=>u==0 || u==1 && v>=13?0x59000000u:0xff789abcu);
        var split=source.Finish().Landscape!.Layers(0,0)!;
        var ground=split.At(0);
        var wall=split.At(2);
        check(split.Parts.Length==2 && ground.Layer.Source.Id==537 && wall.Layer.Source.Id==416 &&
            ground.Mesh.Model.Vertices==TerrainCatalog.Body(TerrainCatalog.FloorGrid).Model.Vertices &&
            wall.Mesh.Model.Vertices==wall.Layer.Tile.Model.Vertices &&
            ground.Mesh.Model.Indices.Length==19*6 && wall.Mesh.Model.Indices.Length==237*6,
            "a translucent margin exposes soil triangles and leaves the source cliff vertices intact");
        var margin=new Terrain.TileInstance(wall.Layer.Tile,wall.Mesh,Vector3.Zero);
        var left=margin.Flank!;
        var edge=SpriteTile.Get(new(family,419));
        var right=new Terrain.TileInstance(edge,edge.Body,Vector3.Zero).Flank!;
        check(left==TerrainCatalog.Body(new(TerrainCatalog.Flank,-SpriteTile.Rise)) && right==TerrainCatalog.Body(new(TerrainCatalog.Flank,SpriteTile.Rise)) &&
            left.Panels[0].Normal==-Vector3.UnitX && right.Panels[0].Normal==Vector3.UnitX &&
            left.Model.Min==new Vector3(1,SpriteTile.Rise,0) && right.Model.Max==new Vector3(15,SpriteTile.Rise+16,SpriteTile.Rise) &&
            left.Model.Max-left.Model.Min==right.Model.Max-right.Model.Min &&
            left.Model.Max-left.Model.Min==new Vector3(0,16,SpriteTile.Rise),
            "both stone shelves have a rigid vertical flank with zero projected width and a full tile of depth");
        check(TerrainCatalog.Flanks().All(key=>{
            var model=TerrainCatalog.Body(key);
            var p=model.Panels[0];
            int h=Math.Abs(key.Id);
            return p.A.Z==h && p.B.Z==h && p.C.Z==0 && p.D.Z==0 &&
                p.A.Y==p.D.Y && p.B.Y==p.C.Y && Math.Abs(p.A.Y-p.B.Y)==16 &&
                Vector3.Normalize(Vector3.Cross(p.B-p.A,p.C-p.A))==p.Normal;
        }),"every normal and extended shelf has a plumb side with outward winding");
        check(new Terrain.TileInstance(ground.Layer.Tile,ground.Mesh,Vector3.Zero).Flank==null &&
            new Terrain.TileInstance(edge,wall.Mesh,Vector3.Zero).Flank==null,
            "backing soil and replacement geometry cannot acquire a shelf side");
        var shelf=new TerrainSpriteMap.Builder(4,4,TerrainLayout.Outdoor);
        for(int j=0;j<4;j++)
        {
            for(int x=0;x<4;x++)shelf.Add(x,j,new(family,"Back",175,TerrainRole.Ground));
            shelf.Add(2,j,new(family,"Buildings",j%2==0?391:416,TerrainRole.Crest),
                sample:(u,v)=>u<2?0u:0xff67890au);
        }
        var room=new Scene(new Frame(64,64,new byte[64*64*3],new int[64*64],
            new[]{new Sprite(Kind.Ground,0,0,64,64)},Array.Empty<Vector2>(),Tiles:new TileInfo[16])
            {TerrainSprites=shelf.Finish(),Reconstruction=Reconstruction.Game});
        var assembled=room.World.Ground.Value;
        check(assembled.Flanks.Count==4 && assembled.Flanks.All(instance=>
            instance.Model==left.Model && room.World.Landscape.Value.Contains(instance) &&
            assembled.Ground.Any(p=>p.RockSide && p.A==instance.Offset+left.Panels[0].A &&
                p.C==instance.Offset+left.Panels[0].C)),
            "all four shelf placements publish the same side geometry to orbit and the shadow renderer");
    }

    static void CheckBoundaryShelf(Action<bool,string> check)
    {
        const string rock="outdoorsTileSheet";
        SpriteLandscape Shelf(bool east,bool broken)
        {
            var b=new TerrainSpriteMap.Builder(20,16,TerrainLayout.Outdoor);
            for(int x=0;x<20;x++)
            for(int y=0;y<16;y++)b.Add(x,y,new(rock,"Back",175,TerrainRole.Ground));
            void Column(int x,int top,params int[] ids)
            {
                for(int j=0;j<ids.Length;j++)
                    if(ids[j]>0)b.Add(east?x:19-x,top+j,new(rock,"Buildings",ids[j],TerrainRole.Wall));
            }
            if(east)Column(6,0,416,broken?0:391,416,441,466,491,516,541);
            else Column(6,0,419,broken?0:394,419,444,469,494,519,544);
            for(int x=7;x<11;x++)Column(x,4,468,493,518,543);
            return b.Finish().Landscape!;
        }

        foreach(bool east in new[]{true,false})
        {
            var shelf=Shelf(east,false);
            int X(int tile)=>(east?tile:19-tile)*16+8;
            bool flat=true;
            for(int y=0;y<3*16;y++)
            {
                flat&=shelf.Socket(X(5),y).Center==0;
                for(int t=6;t<=10;t++)flat&=shelf.Socket(X(t),y).Center==SpriteTile.Rise;
            }
            float taper=shelf.Socket(X(13),7).Center;
            check(flat && taper>0 && taper<SpriteTile.Rise && Shelf(east,true).Socket(X(7),7).Center<SpriteTile.Rise,
                $"continuous {(east?"east":"west")} return holds the shelf above the path, preserving open slopes");
        }
    }
}
