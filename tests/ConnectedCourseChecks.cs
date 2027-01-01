using System.Numerics;

namespace StardewPBR;

internal static class ConnectedCourseChecks
{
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

    static void CheckShortCourses(Action<bool,string> check)
    {
        const string rock="outdoorsTileSheet",low="outdoorsTileSheet2";
        static SpriteLandscape Terraces(int y,bool stair)
        {
            var b=new TerrainSpriteMap.Builder(9,y+13,TerrainLayout.Outdoor);
            for(int row=0;row<y+13;row++)
            for(int x=0;x<9;x++)
            {
                int frame=stair && x is 3 or 4 && row-y is 0 or 1?338+row-y:175;
                b.Add(x,row,new(rock,"Back",frame,TerrainRole.Ground));
            }
            for(int x=0;x<9;x++)
            {
                void Place(int dy,int id)=>b.Add(x,y+dy,new(low,"Buildings",id,TerrainRole.Ground),1);
                if(!stair || x is <3 or >5)
                {
                    Place(1,385);Place(2,401);
                }
                else if(x!=4)
                {
                    Place(0,x==3?371:368);Place(1,x==3?387:384);Place(2,x==3?403:400);
                }
                Place(5,386);Place(6,402);
            }
            return b.Finish().Landscape!;
        }
        foreach(int start in new[]{2,4})
        {
            var stack=Terraces(start,false);
            check(stack.At(2,start-1).Z==48 && stack.At(2,start+3).Z==24 && stack.At(2,start+8).Z==0,
                $"two short courses at row {start} share an intermediate landing");
            check(Enumerable.Range(0,9).All(x=>new SpriteLandscape.Port(x,start+1,0,-1).Gap(stack)==0 &&
                new SpriteLandscape.Port(x,start+1,0,1).Gap(stack)==0 &&
                new SpriteLandscape.Port(x,start+2,0,1).Gap(stack)==0),
                $"short wall at row {start} fits the grass, next stone and lower apron");
            var flight=Terraces(start,true);
            check(flight.Flights.Length==1 && flight.Flights[0] is {X:64,Width:16,Low:24} s &&
                s.Top==start*16 && s.Bottom==s.Top+32 && s.Shelf==48 &&
                Math.Abs(flight.Socket(72,s.Top-1).D-s.Board)<.001f &&
                Math.Abs(flight.Socket(72,s.Top).A-s.Board)<.001f && flight.Socket(72,s.Bottom-1).D==24,
                $"short stairs at row {start} occupy only the opening and land on both actual benches");
        }
        foreach(var pair in new[]{(404,471),(420,487),(436,503),(452,519),(421,486),(437,502),(453,518)})
        {
            var left=SpriteTile.Get(new(low,pair.Item1));
            var right=SpriteTile.Get(new(low,pair.Item2));
            check(Enumerable.Range(0,256).All(i=>{
                var a=left.Cell(i%16,i/16);var b=right.Cell(15-i%16,i/16);
                return a.A==b.B && a.B==b.A && a.C==b.D && a.D==b.C;
            }),$"opposed low and tall transition frames {pair.Item1} and {pair.Item2} mirror all four corners");
        }
        foreach(bool snow in new[]{false,true})
        {
            var b=new TerrainSpriteMap.Builder(7,12,TerrainLayout.Outdoor);
            for(int y=0;y<12;y++)
            for(int x=0;x<7;x++)
                b.Add(x,y,new(rock,"Back",175,TerrainRole.Ground));
            for(int x=0;x<7;x++)
            {
                int y=2+Math.Min(x,3);
                b.Add(x,y,new(rock,"Front",x<3?389:x==3?390:413,TerrainRole.Crest));
                if(x<3)b.Add(x,y+1,new(rock,"AlwaysFront",317,TerrainRole.Ground),sample:(u,v)=>snow?0xffffffff:0u);
            }
            var land=b.Finish().Landscape!;
            check(Enumerable.Range(0,3).All(x=>land.At(x,x+3).Asset==null &&
                land.At(x,x+3).Z==land.At(x,x+2).Mount+56 &&
                land.At(x,x+2).Mount==land.At(x+1,x+3).Mount),
                $"backing under a continuous rear diagonal cannot add another storey (snow {snow})");
        }
    }

    static void CheckRearTurns(Action<bool,string> check)
    {
        const string rock="outdoorsTileSheet";
        foreach(int sign in new[]{1,-1})
        {
            bool west=sign==1;
            int inside=west?412:415,across=west?389:437,side=west?419:416;
            foreach(int rise in new[]{24,56,112})
            {
                var straight=SpriteTile.Across(new(rock,side),rise);
                var turn=SpriteTile.Across(new(rock,west?438:439),rise);
                var opening=SpriteTile.Across(new(rock,across),rise);
                var rim=SpriteTile.Get(opening);
                var continuation=TerrainCatalog.Returns(opening);
                check(TerrainCatalog.UpperRail(rim,west?-1:1,0,0) &&
                      TerrainCatalog.UpperRail(SpriteTile.Get(straight),0,1,west?15:0) &&
                      !TerrainCatalog.UpperRail(SpriteTile.Get(straight),0,-1,west?15:0),
                      $"landing follows the actual baked upper rail at both exposed corners of {side} at {rise}");
                check(Enumerable.Range(0,16).All(k=>rim.Cell(k,0).Top==0 && rim.Cell(k,15).Bottom==rise) &&
                    new[]{0,16}.All(x=>continuation.Any(p=>p.A.X==x && p.B.X==x && !p.Floor &&
                        p.A.Z==0 && p.C.Z==rise)) &&
                    TerrainCatalog.Returns(straight).Count(p=>p.Floor && p.A.Y==16 && p.C.Y==16+rise)==1 &&
                    SpriteTile.Get(straight).Cell(west?15:0,15).Bottom==0 &&
                    TerrainCatalog.Returns(turn).Count(p=>p.Floor && p.A.Y==15 && p.C.Y==15+rise)==1 &&
                    Enumerable.Range(0,16).All(u=>SpriteTile.Get(turn).Cell(u,15).Bottom==rise) &&
                    TerrainCatalog.Returns(turn).Any(p=>p.A.X==(west?16:0) && p.C.X==p.A.X &&
                        p.Normal.X==sign && p.C.Z==rise),
                    $"rear diagonal from {side} to {across} closes both outer risers at {rise}");
            }
            TerrainSpriteMap Build(bool follows)
            {
                var b=new TerrainSpriteMap.Builder(8,9,TerrainLayout.Outdoor);
                for(int y=0;y<9;y++)
                for(int x=0;x<8;x++)
                    b.Add(x,y,new(rock,"Back",y>3?175:227,TerrainRole.Ground),sample:(u,v)=>y>3?0xff00ff00u:0xff003366u);
                int tx=west?2:5;
                for(int y=0;y<3;y++)b.Add(tx,y,new(rock,"Buildings",side,TerrainRole.Crest));
                b.Add(tx,3,new(rock,"Buildings",follows?side:inside,TerrainRole.Crest));
                b.Add(tx+sign,3,new(rock,"Front",across,TerrainRole.Crest));
                b.Add(tx,4,new(rock,"Front",inside,TerrainRole.Crest),sample:(u,v)=>0xff005500u);
                return b.Finish();
            }
            var m=Build(false);
            int col=west?2:5;
            var land=m.Landscape!;
            check(land.At(col,4).Asset==null && m.Finish(col,4,80)?.Source.Id==inside &&
                Build(true).Landscape!.At(col,4).Asset?.Key.Id==inside,
                $"inner elbow {inside} keeps real incoming walls and cannot raise a second shelf behind a bend");
            check(m.LandingPaint(land,col,4,3,land.At(col,4).Z-56)?.Color(112)==0xff003366u &&
                m.LandingPaint(land,col,4,3,land.At(col,4).Z)?.Color(112)==0xff00ff00u,
                $"concealed ground under {inside} keeps the lower material and exposed ground keeps its own turf");
        }
    }

    static void CheckFieldEvidence(Action<bool,string> check)
    {
        const string rock="outdoorsTileSheet",inlay="island_tilesheet_1";
        SpriteLandscape Build(int w,int h,Action<TerrainSpriteMap.Builder> paint)
        {
            var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)b.Add(x,y,new(rock,"Back",175,TerrainRole.Ground));
            paint(b);
            return b.Finish().Landscape!;
        }
        static void Stack(TerrainSpriteMap.Builder b,int x,int y,params int[] frames)
        {
            foreach(int id in frames)b.Add(x,y++,new(rock,"Buildings",id,TerrainRole.Wall));
        }

        int[] fills={372,373,398,525,550,602,797,823};
        var wall=Build(fills.Length,11,b=>
        {
            for(int x=0;x<fills.Length;x++)Stack(b,x,4,468,fills[x],518,543);
        });
        check(wall.RegionCount==2 && wall.LinkCount==1 && wall.Rejected.Count==0 &&
            Enumerable.Range(0,fills.Length).All(x=>wall.At(x,5).Asset?.Key.Id==fills[x] &&
                wall.At(x,3).Level-wall.At(x,8).Level==1),
            "painted infills preserve a continuous wall without phantom landing fields");

        var terrace=Build(13,25,b=>
        {
            for(int x=0;x<8;x++)Stack(b,x,2,468,493,518,493,518,493,518,543);
            for(int x=8;x<13;x++)Stack(b,x,6,468,493,518,543);
        });
        check(terrace.Socket(15,31).D==CliffSpan.Rise(8) && terrace.Socket(192,95).D==56 &&
            terrace.Socket(15,160).A==0 && terrace.Socket(192,160).A==0 &&
            Enumerable.Range(1,12).All(x=>terrace.Socket(x*16-1,16).B==terrace.Socket(x*16,16).A),
            "one upper field grades between measured course heights without moving the common foot");

        var inserts=Build(4,12,b=>
        {
            for(int x=0;x<4;x++)
            {
                int u=x%2==0?697:1176,v=x%2==0?729:1049;
                Stack(b,x,2,468);
                b.Add(x,3,new(inlay,"Buildings",u,TerrainRole.Wall));
                b.Add(x,4,new(inlay,"Buildings",v,TerrainRole.Wall));
                Stack(b,x,5,543);
                b.Add(x,9,new(inlay,"Buildings",u,TerrainRole.Wall));
            }
        });
        check(inserts.RegionCount==2 && inserts.LinkCount==1 && Enumerable.Range(0,4).All(x=>
            inserts.At(x,3).Asset!=null && inserts.At(x,4).Asset!=null && inserts.At(x,9).Asset==null),
            "only inlays bracketed by actual cliff sockets separate fields");

        var shoulder=Build(5,15,b=>
        {
            for(int x=0;x<5;x++)Stack(b,x,3,291,316,341,366,441,445,491,516,541);
        });
        check(shoulder.At(2,2).Level-shoulder.At(2,12).Level==1 && shoulder.LinkCount==1,
            "a side shelf stepping into a front wall drops one course despite spanning nine rows");

        // No track, map identity or local coordinates. A free upper
        // field turns the corner with the measured wall in both directions.
        foreach(bool mirror in new[]{false,true})
        foreach(int count in new[]{5,7,9})
        {
            int outer=mirror?8:0,back=count+6;
            var ridge=Build(9,back+3,b=>
            {
                var profile=new int[count];
                profile[0]=mirror?291:294;
                for(int j=1;j<count-1;j++)profile[j]=j%2==1?profile[0]+25:profile[0]+50;
                profile[^2]=profile[0]+50;
                profile[^1]=profile[0]+75;
                Stack(b,outer,2,profile);
                for(int j=0;j<count;j++)profile[j]=j==0?468:j==count-1?543:j%2==1?493:518;
                Stack(b,mirror?7:1,2,profile);
                for(int row=count+2;row<back;row++)Stack(b,outer,row,mirror?416:419);
                for(int col=0;col<9;col++)Stack(b,col,back,col==outer?(mirror?415:412):413);
            });
            float rise=CliffSpan.Rise(count);
            check(Enumerable.Range(2,back-1).All(y=>ridge.Socket(outer*16+8,y*16+8).A==rise) &&
                Enumerable.Range(0,9).All(x=>ridge.Socket(x*16+8,back*16+14).D==rise &&
                    ridge.Socket(x*16+8,(back+1)*16).A==rise) &&
                ridge.Socket(4*16,(back-1)*16).A==0,
                $"a {count}-frame {(mirror?"east":"west")} arm carries a level return across the turn");
        }
        foreach(int dx in new[]{-1,1})
        {
            int first=dx<0?2:6,t=dx<0?294:291;
            var corner=Build(10,18,b=>
            {
                for(int k=0;k<4;k++)
                    Stack(b,first-dx*k,5-k,dx<0?425:747,493,518,493,518,493,518,493,575,600);
                int rim=dx<0?394:391;
                Stack(b,first+dx,6,t,t+25,t+50,t+75,rim,rim,rim,rim,rim,dx<0?444:441);
            });
            bool ok=true;
            for(int k=0;k<9;k++)
            {
                var section=corner.At(first+dx,6+k);
                var face=corner.At(first,6+k);
                ok&=section.Asset?.Key==CliffSpan.Approach(dx,9,k) &&
                    SpriteLandscape.VerticalGap(section,corner.At(first+dx,7+k))==0 &&
                    (dx<0?SpriteLandscape.HorizontalGap(section,face):SpriteLandscape.HorizontalGap(face,section))==0;
            }
            check(ok,$"a mirrored double foot carries one continuous diagonal onto the shorter side shelf ({dx})");

            var extra=Build(10,16,b=>
            {
                // Repeat the terminal on the high side. A straight
                // continuation on the other side of it owns both edges.
                int side=dx<0?394:391;
                Stack(b,first+dx,2,t,t+25,t+50,t+50,t+25,t+50,t+75,t+75,side,t+75,side,side,side,side);
                for(int x=first;x>=0 && x<10;x-=dx)
                    Stack(b,x,2,468,493,518,493,518,493,543);
            });
            var last=extra.At(first+dx,8);
            check(last.Asset?.Key==CliffSpan.Side(dx,7,6) &&
                Enumerable.Range(8,4).All(y=>SpriteLandscape.VerticalGap(
                    extra.At(first+dx,y),extra.At(first+dx,y+1))==0),
                $"surplus side toes beside a complete wall match both sockets ({dx})");
            foreach(int count in new[]{7,8})
            {
                var turn=new SpriteLandscape.Placement(SpriteTile.Get(CliffSpan.Side(dx,count,count-1)),0);
                var link=new SpriteLandscape.Placement(SpriteTile.Get(CliffSpan.Link(dx,count,count==7?1:-1)),0);
                var rim=new SpriteLandscape.Placement(SpriteTile.Get(new(SpriteTile.TallRim,dx<0?394:391)),0);
                check(SpriteLandscape.VerticalGap(turn,link)==0 && SpriteLandscape.VerticalGap(link,rim)==0 &&
                    link.Asset!.Minimum==0,$"a {count}-frame turn meets the two-level return without lifting the toe ({dx})");
            }
        }
        var bend=Build(9,48,b=>
        {
            for(int x=0;x<4;x++)Stack(b,x,2,468,493,518,493,518,493,518,543);
            for(int y=9;y<48;y++)Stack(b,4,y,391);
        });
        check(bend.At(4,11).Asset?.Key==new SpriteKey(SpriteTile.TallRim,391) &&
            bend.At(5,11).Level-bend.At(3,11).Level==2 &&
            bend.LandingPorts().Any() && bend.LandingPorts().All(pair=>
                pair.High.Gap(bend)==0 && pair.Low.Gap(bend)==0),
            "a tall side return meets both floors even when the nominal side link expects one rise");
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
        var shoulderEdit=new float[225];
        shoulderEdit[7*15+14]=.25f; // X 15, Y 8. Two heights at one projected vertex.
        var edited=(TerrainSculpt.Empty with { Tiles=new(){{family+"#419",tile with {Heights=shoulderEdit}}} }).Compile()[side];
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
            var cut=masked.At(1).Mesh.Select(pixel=>pixel!=137);
            check(cut.Model.Vertices==v && cut.Panels.Length==254 && cut.Model.Indices.Length==254*6-3 &&
                cut.Panels[0].Pixel==1 && cut.Labels?[136]=='2' && cut.Bevel?[1]=='1',
                "a second cut keeps the sculpted vertex buffer, single bevel triangle and material labels");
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
        check(SpriteAssignments.Bind(new Dictionary<string,string>{{"outdoorsTileSheet#518","Wall"}}).Count==0,
            "saving the existing wall role leaves the native course constraints active");
        var graph=new FieldConstraints(3);
        check(graph.Link(0,1,1) && graph.Link(1,2,1) && !graph.Link(0,2,1) && graph.Link(0,2,2),
            "a weaker contradictory link cannot move an anchored pair of landings");
        CheckBoundaryShelf(check);
        CheckRecessedShelf(check);
        CheckCatalog(check);
        CheckSurfaceOwners(check);
        CheckWaterLayers(check);
        CheckAssignments(check);
        CheckFieldEvidence(check);
        CheckShortCourses(check);
        CheckRearTurns(check);
        CheckDiagonal(check);
        CheckSculpt(check);
        CheckSharedCorrections(check);
        CheckInfill(check);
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

    static void CheckInfill(Action<bool,string> check)
    {
        const string art="outdoorsTileSheet";
        const int w=14,h=13;
        foreach(int col in new[]{2,7})
        {
            int top=col-2;
            TerrainSpriteMap.Builder Fill()
            {
                var b=new TerrainSpriteMap.Builder(w,h,TerrainLayout.Outdoor);
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)b.Add(x,y,new(art,"Back",175,TerrainRole.Ground));
                return b;
            }
            void Column(TerrainSpriteMap.Builder b,int dx,int[] ids,bool opening=false)
            {
                for(int j=0;j<ids.Length;j++)
                {
                    int id=ids[j];
                    var layer=opening && j==ids.Length-1?"Front":"Buildings";
                    b.Add(col+dx,top+j,new(art,layer,id,SpriteTile.NativeRole(new(art,id))));
                }
            }

            var builder=Fill();
            Column(builder,0,new[]{468,492,493,518,543});
            var single=builder.Finish().Landscape!;
            check(single.At(col,top).Mount+single.At(col,top).Asset!.Top==single.At(col,top+4).Mount+CliffSpan.Rise(5) &&
                Enumerable.Range(top,4).All(y=>SpriteLandscape.VerticalGap(single.At(col,y),single.At(col,y+1))==0),
                $"single complete wall at {col} seats both copies of the middle stone");
            builder=Fill();
            Column(builder,0,new[]{468,492,493,518,543});
            Column(builder,1,new[]{470,492,493,517,542});
            Column(builder,2,new[]{-1,468,492,518,543});
            var step=builder.Finish().Landscape!;
            check(step.At(col+1,top).Asset?.Key.Family==CliffSpan.Shoulder &&
                Enumerable.Range(top,5).All(y=>SpriteLandscape.HorizontalGap(step.At(col,y),step.At(col+1,y))==0) &&
                Enumerable.Range(top+1,4).All(y=>SpriteLandscape.HorizontalGap(step.At(col+1,y),step.At(col+2,y))==0) &&
                SpriteLandscape.VerticalGap(step.At(col+1,top),step.At(col+1,top+1))==0,
                $"a descending shoulder at {col} seats on one plane with the shorter wall");
            builder=Fill();
            Column(builder,0,new[]{467,492,517,542,371});
            var overlap=builder.Finish().Landscape!;
            check(!overlap.Spans(col,top),"a second foot alone cannot stretch an isolated course at "+col);

            builder=Fill();
            Column(builder,0,new[]{446,492,493,518,1658,1683,1708});
            Column(builder,1,new[]{468,372,493,372,1659},true);
            Column(builder,2,new[]{290,492,447,518,1660,1685,1710});
            var door=builder.Finish().Landscape!;
            check(Enumerable.Range(top,5).All(y=>SpriteLandscape.HorizontalGap(door.At(col,y),door.At(col+1,y))==0 &&
                    SpriteLandscape.HorizontalGap(door.At(col+1,y),door.At(col+2,y))==0) &&
                door.At(col+1,top+5).Asset==null && door.At(col+1,top+6).Asset==null,
                $"the lintel at {col} bears on both piers without closing the opening");
        }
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

    // A scene can contain other real rims outside a stair. Match every
    // side against a placed catalog quad, down to its normal and winding.
    internal static bool CatalogSides(Scene scene)
    {
        var actual=Survey.Prepare(scene).Ground.Where(q=>q.Unpainted && q.RockSide)
            .Select(q=>(q.A,q.B,q.C,q.D,q.N)).ToHashSet();
        var expected=scene.Terrain!.Returns.SelectMany(r=>r.Faces.Where(f=>!f.Floor)
            .Select(f=>(f.A+r.Offset,f.B+r.Offset,f.C+r.Offset,f.D+r.Offset,f.Normal)));
        return actual.SetEquals(expected);
    }

    static void CheckWaterLayers(Action<bool,string> check)
    {
        const int w=80,h=96,col=2,row=1;
        const string art="outdoorsTileSheet";
        var b=new TerrainSpriteMap.Builder(w/16,h/16,TerrainLayout.Outdoor);
        var tiles=Enumerable.Repeat(new TileInfo(true),w*h/256).ToArray();
        for(int y=0;y<h/16;y++)
        for(int x=0;x<w/16;x++)
            b.Add(x,y,new(art,"Back",1246,TerrainRole.Ground),sample:(_,_)=>0xff224466u);
        b.Add(col,row,new(art,"Front",441,TerrainRole.Crest),sample:(u,v)=>u+v<15?0xff539217:0u);
        var map=b.Finish();
        int cell=row*w/16+col;
        var sea=new ShoreTile?[tiles.Length];
        sea[cell]=new(-8,Enumerable.Repeat(-8f,18*18).ToArray());
        var f=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles)
            {TerrainSprites=map,World=new(){Coast=sea},Reconstruction=Reconstruction.Game};
        var land=new Terrain(f,tiles);
        check(map.RockOverBed(col,row) && !map.RockOverBed(col-1,row) && sea[cell]!=null &&
            land.PublishedRocks().Single().Draw is { } cap && cap.Part.Panels.Length==120,
            "a wet lower layer preserves every opaque triangle of the raised cap and the input bed");
        check(Enumerable.Range(0,256).All(i=>{
            int x=col*16+i%16,y=row*16+i/16,j=y*w+x;
            return i%16+i/16<15?land.Instanced(x,y) && !land.OpenWater(j):
                land.OpenWater(j) && land.Height(j)==-8 && !land.Instanced(x,y);
        }),"transparent cap pixels expose the water plane and share no triangle with the stone");

        var sloping=(ShoreTile?[])sea.Clone();
        var knots=Enumerable.Range(0,324).Select(i=>-(i%18)*(i%18)/40f).ToArray();
        var slope=sloping[cell]=new ShoreTile(-8,knots);
        var mixed=new Terrain(f with {World=new(){Coast=sloping}},tiles);
        var (left,top,published)=mixed.CutBanks.Single();
        var visible=published.Exposed((u,v)=>mixed.BankInk(left+u,top+v)).ToArray();
        float area=visible.Sum(p=>(p.C.X-p.A.X)*(p.C.Y-p.C.Z-p.A.Y+p.A.Z));
        int edge=(top+12)*w+left+7;
        check(slope==published && Math.Abs(area-136)<.001f &&
            mixed.GroundEdge(edge,left+7,top+12,-.5f).Bottom.Z==.5f*(knots[13*18+7]+knots[14*18+8]) &&
            visible.All(p=>p.A.Z>=-8 && p.A.Z<=0 && p.C.Y>=p.B.Y && p.D.Y>=p.A.Y),
            "rock coverage clips the real bank panels and preserves shared vertices at the cut");

        // A front wall over a pool can expose part of the lower ledge
        // through its cutout. Check both the original placement and
        // a cropped view of the hidden bed and the lip’s foundation.
        const int width=10,height=10,bank=5;
        var coast=new TerrainSpriteMap.Builder(width,height,TerrainLayout.Outdoor);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            bool wet=y<=3 && x<=bank;
            coast.Add(x,y,new(art,"Back",wet?1246:175,TerrainRole.Ground){Water=wet},
                sample:(_,_)=>0xff225588u);
            if(y<2 && x==bank)
                coast.Add(x,y,new(art,"Buildings",416,TerrainRole.Crest),sample:(_,_)=>0xff67ee44u);
            if(y==3 && x<=bank)
                coast.Add(x,y,new(art,"Buildings",413,TerrainRole.Crest),sample:(u,v)=>v>=6?0xff568322u:0);
            if(x>=bank && y>=2 && y<=5)
                coast.Add(x,y,new(art,"Front",(x==bank?466:468)+(y-2)*25,TerrainRole.Wall),
                    sample:(u,v)=>u<2 && x==bank?0:0xff794312u);
        }
        var inlet=coast.Finish();
        var world=inlet.Landscape!;
        int datum=world.At(bank-1,3).Z,foot=world.At(bank,3).Z;
        check(foot==datum+56 && world.Socket(bank*16,3*16+13).Center==foot &&
              world.Socket(bank*16+4,3*16+13).Center>foot &&
              world.Basin(bank,3,foot)==datum,
            "a lower rim under an open face seats against both its native neighbor and the open pool");
        foreach(int start in new[]{0,bank})
        {
            int size=(width-start)*16;
            var wetTiles=Enumerable.Range(0,height*(width-start))
                .Select(i=>new TileInfo(i/(width-start)<=3 && start+i%(width-start)<=bank)).ToArray();
            var cropped=new Scene(new Frame(size,height*16,new byte[3*size*height*16],
                new int[size*height*16],new[]{new Sprite(Kind.Ground,0,0,size,height*16)},
                Array.Empty<Vector2>(),Tiles:wetTiles,Area:new(start*16,0,size,height*16))
                {TerrainSprites=inlet,Reconstruction=Reconstruction.Game});
            var mesh=Survey.Prepare(cropped).Ground;
            int x0=(bank-start)*16;
            check(cropped.Terrain!.WaterLevel(x0,48)==datum-8 &&
                  mesh.Any(p=>p.A==new Vector3(x0,40+datum,datum-8) && p.C==new Vector3(x0+16,64+datum,datum-8)) &&
                  mesh.Any(p=>p.A==new Vector3(x0,54+datum,datum) && p.C==new Vector3(x0+1,54+foot,datum)),
                $"the lower bank and level water continue behind the cut even at crop origin {start}");
        }

        var course=RiverFall.Cascade(4);
        var frames=Enumerable.Range(0,course.Frames)
            .Select(_=>Enumerable.Repeat(0xff6699bbu,course.Width*course.Height).ToArray()).ToArray();
        var drop=new RiverFall(default,frames,0,0,course);
        // A throat can be asymmetric. The union of poses determines
        // which stone is exposed, even on a translated capture.
        var cut=new uint[course.Width*course.Height];
        Array.Fill(cut,0xffabcdefu,course.Width*16+23,20);
        var spill=new RiverFall(new(16,32,128,128),new[]{cut},48,48,course);
        check(spill.Inlet(48,16)==127 && spill.Inlet(64,16)==0xf800 &&
            spill.InletSides(-8).SequenceEqual(new CliffBlock[]{
                new(55,88,56,1,16,8),new(75,88,56,-1,16,8)}) &&
            !drop.InletSides(-8).Any(),"a translated inlet seats two rigid stone ends on its real painted edges");
        var withFall=new Terrain(f with {World=new(){Fall=drop}},tiles);
        check(withFall.PublishedRocks().Single() is {Draw:null,Exclusion:"waterfall"} &&
            Enumerable.Range(0,256).All(i=>{
                int x=col*16+i%16,y=row*16+i/16,j=y*w+x;
                return withFall.SourceAt(j)==SurfaceInput.Waterfall && !withFall.Instanced(x,y) &&
                    Math.Abs(withFall.Height(j)-.5f*(drop.Point(0,y).Z+drop.Point(0,y+1).Z))<.001f;
            }),"only the placed waterfall can replace a full column and its projected support");
    }

    static void CheckSurfaceOwners(Action<bool,string> check)
    {
        bool rigid=true;
        for(int depth=1;depth<=CliffBlock.Limit;depth*=2)
        for(int height=1;height<=CliffBlock.Limit;height*=2)
        foreach(int side in new[]{-1,1})
        {
            var panel=TerrainCatalog.Returns(CliffBlock.Key(side,depth,height)).Single();
            rigid&=panel.Normal==Vector3.UnitX*side && !panel.Floor &&
                Vector3.Min(panel.A,panel.C)==new Vector3(0,-depth,-height) &&
                Vector3.Max(panel.A,panel.C)==Vector3.Zero;
        }
        check(rigid,"the full kit of stone ends is rigid, vertical and wound toward the exposed side");
        var bearing=TerrainCatalog.Returns(CliffBlock.Key(CliffBlock.Front,16,8)).Single();
        check(bearing.Normal==Vector3.UnitY && bearing.A==new Vector3(0,0,-8) &&
            bearing.C==new Vector3(16,0,0),"a transverse stone seats the open end of a longitudinal course");
        var bore=TerrainCatalog.Returns(CliffBlock.Bore);
        check(bore.Length==3 && bore.Count(p=>p.Floor && p.Normal==Vector3.UnitZ)==1 &&
            bore.Where(p=>!p.Floor).All(p=>Math.Abs(p.Normal.Y)==1 && p.A.Y is 0 or 32 &&
                p.A.Z==0 && p.C.Z==RailStationArt.Clearance),
            "the open tunnel has a floor and two longitudinal walls clear of the running space");
        var lining=TerrainCatalog.Returns(CliffBlock.Lining);
        check(lining.Length==2 && lining.SequenceEqual(bore.Where(p=>!p.Floor)) &&
            bore.Single(p=>p.Floor).C.Y==32,
            "a tunnel over a native bed retains both walls and never doubles the floor or spills past the track");
        bool aligned=true;
        foreach(int direction in new[]{-1,1})
        for(int length=CliffSpan.Min;length<=CliffSpan.Max;length++)
        {
            var aboveTurn=new SpriteLandscape.Placement(SpriteTile.Get(CliffSpan.Side(direction,length,length-1)),1);
            for(int row=CliffSpan.SaddleCount(length)+1;row>0;row--)
            {
                var belowTurn=new SpriteLandscape.Placement(SpriteTile.Get(CliffSpan.Saddle(direction,length,row)),0);
                aligned&=SpriteLandscape.VerticalGap(aboveTurn,belowTurn)<.001f;
                aboveTurn=belowTurn;
            }
            aligned&=SpriteLandscape.VerticalGap(aboveTurn,
                new SpriteLandscape.Placement(SpriteTile.Get(CliffSpan.Side(direction,length,0)),0))<.001f;
        }
        check(aligned,"all paired returns meet both rigid landings across a full course rise");

        const string rock="outdoorsTileSheet",prop="outdoorsTileSheet2";
        var b=new TerrainSpriteMap.Builder(5,4,TerrainLayout.Outdoor);
        for(int y=0;y<4;y++)
        for(int x=0;x<5;x++)
            b.Add(x,y,new(rock,"Back",227,TerrainRole.Ground),sample:(_,_)=>0xff664428u);
        for(int y=0;y<2;y++)
        for(int x=0;x<2;x++)
        {
            int id=40+16*y+x;
            b.Add(1+x,1+y,new(prop,"Buildings",id,TerrainRole.Wall),1,
                sample:(u,v)=>id==40 && u<2 && v<2?0:0xff904210u);
        }
        b.Add(0,0,new(prop,"Buildings",40,TerrainRole.Ground),1,sample:(u,v)=>0xffffffff);
        b.Add(4,2,new(rock,"Buildings",175,TerrainRole.Ground),sample:(u,v)=>u==0?0:0xff448822u);
        b.Add(4,2,new(rock,"Front",326,TerrainRole.Ground),sample:(u,v)=>u<8?0:0xff88aa44u);
        b.Add(3,1,new(rock,"Back2",254,TerrainRole.Ground),sample:(_,_)=>0xff446622u);
        b.Add(3,1,new(rock,"Buildings2",325,TerrainRole.Ground),sample:(u,_)=>u<8?0xff448822u:0);
        b.Add(3,1,new(rock,"AlwaysFront",257,TerrainRole.Ground),sample:(_,_)=>0xffddccffu);
        var map=b.Finish();
        check(map.Finish(3,1,0)?.Source.Layer=="Buildings2" &&
            map.Finish(3,1,9)?.Source.Layer=="Back2" &&
            !SurfaceArt.Turf(prop,254),"native numbered layers retain turf under props without matching unrelated sheet ids");
        check(map.Boulders.Count==1 && map.BoulderAt(2,2) && !map.BoulderAt(0,0) &&
            map.Stamps().All(a=>a.Item3.Role==TerrainRole.Ground) &&
            !SurfaceArt.Boulder(TerrainSprite.SheetFamily(prop,25),40),
            "only the intact two by two boulder in the proper sheet can replace the four ground stamps");
        const int w=80,h=64;
        var frame=map.PlaceObjects(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),Tiles:new TileInfo[20],
            Area:new(0,0,w,h)){TerrainSprites=map,Reconstruction=Reconstruction.Game});
        var scene=new Scene(frame);
        check(frame.Sprites.Length==2 && frame.Sprites[1].Kind==Kind.Rock && frame.Owner[16*w+16]==0 &&
            frame.Owner.Count(i=>i==1)==1020 && scene.Proxies[1].Mesh!=null,
            "four boulder frames are a single physical mesh with a transparent corner");
        var t=scene.Terrain!;
        check(t.LayerAt(66,37,out var lower) && lower.Source.Id==175 &&
            t.LayerAt(74,37,out var upper) && upper.Source.Id==326 && map.Finish(4,2,0)==null &&
            t.Height(37*w+66)==t.Height(37*w+74) && !t.StructuralContact(66,37),
            "Front grass holes expose Buildings grass, then Back dirt without moving the floor");
        check(!t.Surfaces(map).Any(),"published ground paint and connected stone leave no surface warnings");
        check(!SpriteTile.Get(new SpriteKey(prop,8)).Barrier && DoubleCourse.Infill(new(prop,8))==null &&
            TerrainSprite.Classify("",prop,16,"Back",0,0,8)==TerrainRole.Ground &&
            SpriteTile.Get(new SpriteKey(prop,7)).Barrier,
            "cutouts over bin backing expose the ground while the adjacent stone stays structural");
        check(TerrainSprite.Classify("",rock,25,"Buildings",3,4,747)==TerrainRole.Crest &&
            TerrainSprite.Classify("",rock,25,"AlwaysFront",0,1,747)==TerrainRole.Crest &&
            TerrainSprite.Classify("",rock,16,"Buildings",3,4,747)==TerrainRole.Ground,
            "the diagonal crest follows the source sheet on any foreground layer");
        var d=new TerrainSpriteMap.Builder(9,17,TerrainLayout.Outdoor);
        int[] course={747,465,373,373,373,492,517,922};
        for(int x=0;x<9;x++)
        for(int y=0;y<17;y++)
        {
            d.Add(x,y,new(rock,"Back",227,TerrainRole.Ground));
            int j=y-x-1;
            if(x>=2 && x<=5 && (uint)j<course.Length)
                d.Add(x,y,new(rock,"Buildings",course[j],TerrainRole.Ground));
        }
        var land=d.Finish().Landscape!;
        bool fitted=true;
        for(int x=2;x<=5;x++)
        for(int j=0;j<course.Length;j++)
        {
            int y=x+1+j;
            var a=land.At(x,y);
            fitted&=a.Asset!=null && DiagonalCourse.Model(a.Asset.Key) &&
                DiagonalCourse.Original(a.Asset.Key).Id==course[j];
            if(j>0 && x<5)fitted&=SpriteLandscape.HorizontalGap(a,land.At(x+1,y))<.001f;
            if(j>0)fitted&=SpriteLandscape.VerticalGap(land.At(x,y-1),a)<.001f;
        }
        check(fitted,"a translated diagonal meets every neighboring port without moving sculpt vertices");
        var reverse=new TerrainSpriteMap.Builder(10,17,TerrainLayout.Outdoor);
        for(int x=0;x<10;x++)
        for(int y=0;y<17;y++)
        {
            reverse.Add(x,y,new(rock,"Back",227,TerrainRole.Ground));
            int row=x+y-9;
            if(x>=2 && x<=5 && (uint)row<(x==5?3:course.Length))
                reverse.Add(x,y,new(rock,"Front",row==0?425:course[row],TerrainRole.Ground));
        }
        var opposite=reverse.Finish().Landscape!;
        var first=opposite.At(5,4);
        check(first.Asset is { } cap && DiagonalCourse.Model(cap.Key) && DiagonalCourse.Mirrored(cap.Key) &&
            SpriteLandscape.HorizontalGap(opposite.At(4,5),opposite.At(5,5))<.001f &&
            opposite.At(5,7).Asset==null && first.Cell(0,0).A==first.Cell(15,0).B,
            "opposite partial course takes the full run's height but leaves the missing lower body open");
        check(TerrainCatalog.Registered().SelectMany(TerrainCatalog.Returns).All(f=>
            float.IsFinite(f.Normal.X) && (f.Floor?f.Normal.Z==1:f.Normal.Z==0 ||
                f.Normal==-Vector3.UnitZ && f.A.Z==f.B.Z && f.C.Z==f.D.Z && f.A.Z==f.D.Z)),
            "the complete catalog uses finite vertical sides, upward floors and downward lintel soffits");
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
        var rock518=SpriteTile.Get(new(outdoors,518));
        foreach(int side in new[]{-1,1})
        {
            var end=SpriteTile.Get(CliffSpan.EndKey(side,rock518.Key,2));
            check(CliffSpan.EndSource(end.Key)==rock518.Key && Enumerable.Range(2,12).All(u=>
                end.Cell(u,0).A-end.Cell(u,15).D==16 &&
                Enumerable.Range(0,16).All(v=>end.Cell(u,v)==rock518.Cell(u,v))),
                $"the {side} end keeps the original #518 sculpt between vertical sockets");
        }
        var crests=new[]{291,316,341,366,294,319,344,369,391,394,416,419,412,415,413,414,438,439,441,444,467};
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

        check(bend.Stamps().Count()==8 && bend.Stamps().All(stamp=>{
            var tile=SpriteTile.Get(new(stamp.Sprite.Family,stamp.Sprite.Id));
            if(TerrainCatalog.Returns(tile.Key) is not [{Floor:false} face])return false;
            int side=tile.ShelfDirection;
            float x=side>0?1:15,rise=SpriteTile.Rise;
            return face.Normal==-side*Vector3.UnitX && new[]{face.A,face.B,face.C,face.D}.ToHashSet()
                .SetEquals(new Vector3[]{new(x,rise,0),new(x,rise+16,0),new(x,rise,rise),new(x,rise+16,rise)});
        }),"both shelf turns have continuous outward rock from the crest to the low landing on every row");

        foreach(int id in new[]{366,369,441,444})
        {
            var turn=new TerrainSpriteMap.Builder(1,1,TerrainLayout.Outdoor);
            int edge=id is 366 or 441?0:15,inside=edge==0?1:14;
            turn.Add(0,0,new(outdoors,"Back",175,TerrainRole.Ground),sample:(_,_)=>0xff223344u);
            turn.Add(0,0,new(outdoors,"Buildings",id,TerrainRole.Crest),
                sample:(u,_)=>Math.Abs(u-edge)<3?0u:0xff557711u);
            var placed=turn.Finish().Landscape!;
            var back=placed.Layers(0,0)!.At(inside);
            check(back.Layer.Source.Id==175 && placed.Socket(inside,9).Top==placed.At(0,0).Z+SpriteTile.Rise &&
                placed.Socket(edge,9).Top==placed.At(0,0).Z,
                $"#{id} exposed dirt bears on the actual upper shelf up to the low outside column");
        }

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

    static void CheckRecessedShelf(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet";
        foreach(int rows in new[]{2,4})
        foreach(bool west in new[]{false,true})
        {
            int dx=west?-1:1,x=west?11:6,y=rows+2;
            var b=new TerrainSpriteMap.Builder(18,18,TerrainLayout.Outdoor);
            for(int i=0;i<18;i++)
            for(int j=0;j<18;j++)b.Add(i,j,new(sheet,"Back",175,TerrainRole.Ground));
            void Put(int u,int v,int id)=>b.Add(u,v,new(sheet,"Buildings",id,TerrainRole.Wall));
            for(int r=0;r<4;r++)
            {
                Put(x-dx,y+r,(west?295:290)+25*r);
                if(r<rows)Put(x,y+r,(west?294:291)+25*r);
            }
            Put(x,y+rows,west?444:441);
            var s=b.Finish().Landscape!;
            string corner=$"{rows}-row {(west?"west":"east")} shelf";
            check(Enumerable.Range(0,rows).All(k=>{
                var side=s.At(x,y+k);var face=s.At(x-dx,y+k);
                return (west?SpriteLandscape.HorizontalGap(side,face):SpriteLandscape.HorizontalGap(face,side))==0;
            }),corner+" takes its seat from every matching side socket");
            check(new SpriteLandscape.Port(x,y,0,-1).Gap(s)==0 &&
                new SpriteLandscape.Port(x-dx,y,0,-1).Gap(s)==0,
                corner+" keeps the grass seated along the entire crest");
        }
    }
}
