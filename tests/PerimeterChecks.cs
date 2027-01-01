using System.Numerics;
using static StardewPBR.RoomPerimeter;

namespace StardewPBR;

internal static class PerimeterChecks
{
    internal static void Run(Action<bool,string> check)
    {
        LayeredWall(check);
        FixtureSeats(check);
        SourceBorders(check);
        FoldedPanels(check);
        PrintEquipment(check);
        ProjectionRoom(check);
        // A synthetic livestock room with a short stall return, a recessed
        // door and some wall paint obscured by a trough. The side trim is
        // only on Buildings. No room name or stock dimensions are required.
        const int cols=13,rows=12,w=cols*16,h=rows*16;
        int Front(int x,int y)=>(x,y) switch
        {
            (0,0) or (0,5)=>0,(cols-1,0)=>2,(_,0)=>1,
            (0,4) or (0,10) or (6,11)=>8,
            (1 or 2,4)=>9,(3,4) or (6,10)=>3,(1 or 2,5)=>1,(3,5)=>11,
            (8,10)=>7,(cols-1,10) or (8,11)=>10,(7,11)=>9,
            (7,10)=>-1,(_,10)=>9,(_,11)=>48,_=>-1
        };
        int Walls(int x,int y)=>(x,y) switch
        {
            (0,_)=>4,(cols-1,_)=>6,(_,1)=>16,(>4 and <10,2)=>29,(_,2)=>20,_=>-1
        };
        var plan=Read(Family.Animal,cols,rows,Front,Walls,(_,_)=>false);
        check(plan.Caps.Count>0 && plan.Caps.Values.All(c=>c.Trim.Height==32) &&
            plan.Faces[(8,2)]==new IndoorWall.Span(16,16,w-16,48) &&
            plan.Faces[(2,7)]==new IndoorWall.Span(16,96,64,128),
            "livestock walls take their common height from the complete rear face, including the stall and hidden feed row");
        check(!plan.Caps.ContainsKey((7,10)) && !plan.Caps.ContainsKey((0,11)) &&
            Read(Family.Animal,cols,rows,Front,(_,_)=>-1,(_,_)=>false).Caps.Count==0,
            "neither the doorway nor a black mask is a wall and trim alone cannot start a livestock enclosure");

        var sprites=new List<Sprite>{new(Kind.Ground,0,0,w,h)};
        var world=new WorldGeometry();
        var owner=new int[w*h];
        // The rim supplies the occluding perimeter independently of
        // wallpaper. Test the baked side pieces without a generated slab.
        foreach(var ((x,y),(tile,trim)) in plan.Caps)
        {
            int id=sprites.Count;
            world.RoomTrim[id]=trim;
            world.RoomParts[id]=new(RoomSprite.Get(new("cooptiles",4,tile)),x,y,"Front",Trim:trim);
            sprites.Add(new(Kind.Prop,x*16,y*16,16,16));
            for(int j=0;j<16;j++)Array.Fill(owner,id,(y*16+j)*w+x*16,16);
        }
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owner,sprites.ToArray(),Array.Empty<Vector2>())
            {Indoors=true,World=world,Reconstruction=Reconstruction.Game});
        bool Solid(int x,int y)=>scene.Blocks(y*w+x,31.9f,-1) && !scene.Blocks(y*w+x,32.1f,-1);
        check(Closed(scene,32) && scene.Blockers.All(z=>z is 0 or 32) &&
            Enumerable.Range(48,128).All(y=>Solid(13,y) && Solid(w-13,y)),
            "near-ceiling shadow rays cannot escape the perimeter at a corner or between neighboring sides");
        check(Solid(24,112) && Solid(63,127) && !Solid(64,127) && !Solid(32,128) &&
            !Solid(7*16+8,175) && Solid(7*16+8,191) && Solid(6*16+12,179) && Solid(8*16+3,179),
            "the stall ends at its tip and both doorway returns meet the outer sill without blocking the approach");
        check(scene.Proxies.Skip(1).All(p=>p.Mesh is {NativeContacts:true} m &&
            m.WorldFaces.Where(f=>f.Normal.Z>0).All(f=>f.Normal==Vector3.UnitZ && f.A.Z==32 && f.B.Z==32 && f.C.Z==32)) &&
            plan.Caps.Keys.All(p=>scene.Pick(p.X*16+10,p.Y*16+14).Point.Z==32),
            "the native border and all physical wall tops agree including the lower door and upper corners");
        check(Enumerable.Range(0,5).All(d=>!Solid(24,175-d) && Solid(24,176+d)) &&
            Solid(13,180) && Solid(w-13,180) && !Solid(7*16+8,180),
            "the front wall leaves the whole last floor tile usable and meets its corner returns");
        bool Sweep(int x,int y,int dx,int dy,int length)
        {
            var start=scene.Pick(x,y);
            var lamp=scene.LanternTarget(start);
            var stencil=new byte[Scene.CursorStampSize*Scene.CursorStampSize];
            var other=new byte[stencil.Length];
            scene.CursorStamp(start,null,stencil);
            if(!stencil.Contains((byte)2) || lamp.Z<=32)return false;
            for(int k=1;k<length;k++)
            {
                var next=scene.Pick(x+k*dx,y+k*dy);
                scene.CursorStamp(next,null,other);
                var goal=scene.LanternTarget(next);
                if(!stencil.SequenceEqual(other) || !scene.LanternFits(goal,LanternMotion.Radius) ||
                    goal.Z!=lamp.Z || goal.X!=lamp.X+dx || goal.Y-lamp.Y<dy*.5f || goal.Y-lamp.Y>dy)return false;
                lamp=goal;
            }
            return true;
        }
        check(Sweep(24,10,1,0,152) && Sweep(11,8,0,1,144) && Sweep(w-10,8,0,1,144),
            "wall stamp and lamp glide through differently owned rear, corner, cutaway, side and divider tiles");
        var withPile=Read(Family.Animal,cols,rows,(x,y)=>x==1 && y==9?58:Front(x,y),
            (x,y)=>x==1 && y==10?62:Walls(x,y),(_,_)=>false);
        var woodTrim=withPile.Caps[(1,10)].Trim;
        var woodWorld=new WorldGeometry();
        woodWorld.RoomTrim[2]=woodTrim;
        woodWorld.RoomParts[2]=new(RoomSprite.Get(new("cooptiles",4,withPile.Caps[(1,10)].Tile)),1,10,"Front",Trim:woodTrim);
        var planks=RoomSprite.Get(new("cooptiles",4,12));
        var edge=withPile.Thresholds[(1,11)];
        check(edge.Rows==8 && planks.End(edge)[0].C==new Vector3(16,-8,0) &&
            planks.Floor[0].C==new Vector3(16,0,0) && !withPile.Thresholds.ContainsKey((7,11)) &&
            plan.Thresholds.Count==0,"the floor follows the recessed sill without spilling past the doorway or changing other copies");
        var woodScene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new Sprite[]{new(Kind.Ground,0,0,w,h),new(Kind.Prop,16,144,16,32,Design:Design.MapAnimalWood),
                new(Kind.Prop,16,160,16,16)},Array.Empty<Vector2>())
            {Indoors=true,World=woodWorld,Reconstruction=Reconstruction.Game});
        var end=new Contact(new(25.5f,175.75f,8.25f),Vector3.UnitY,Form.Box,1);
        var light=woodScene.LanternTarget(end);
        var renderer=new Lighting(woodScene);
        check(woodScene.Blockers[184*w+25]==32 && light.Y>176 && light.Y<184 &&
            woodScene.LanternFits(light,LanternMotion.Radius) &&
            renderer.Visibility(1,25,175.25f,8.25f,light-end.Point,0)==1 &&
            renderer.Visibility(1,25,175.25f,8.25f,end.Light-end.Point,0)==0,
            "a last-row log pile has room for the cursor light and the outer wall still casts a shadow");
        var beam=Builder.Make(Design.MapAnimalBeam,16,48,Designs.Depth(Design.MapAnimalBeam,16,48,0));
        check(beam.Depth==16 && beam.Column(8,0)==32 && beam.Column(8,15)==32,
            "the livestock support beam meets the wall top without projecting above the enclosure");
        var clipped=new byte[w*(h-32)];
        var clippedOwners=new int[clipped.Length];
        for(int i=1;i<scene.Proxies.Length;i++)
        {
            var p=scene.Proxies[i];
            p.Mesh!.Stamp(i,p.Art.X,(int)p.Front-32,0,w,h-32,clipped,clippedOwners);
        }
        check(scene.Blockers.AsSpan(32*w).SequenceEqual(clipped),
            "cropping the visible rear cap preserves the physical wall and its full-height shadow");

        var timber=Read(Family.Timber,10,10,(x,y)=>y==0?x==0?9:x==9?11:2:-1,
            (x,y)=>x==0?64:x==9?68:-1,(x,y)=>y<=2 || y==3 && x>2);
        check(timber.Caps[(0,6)].Trim.Height==48 && timber.Faces[(1,3)].Bottom==64 &&
            timber.Caps[(5,0)].Trim.Rear && timber.Caps[(9,2)].Trim.Cutaway,
            "shed headers and Buildings-only sides keep a full wall even when a cabinet hides the first lower row");
        // Two headers turn into a divider. The panel has three rows of
        // contact shadow. The trim and the wall move as one assembly.
        int Divider(int x,int y)=>y switch {
            0=>x==2?11:x==3?9:10,
            >=1 and <=4=>x==2?68:x==3?64:-1,
            5=>x==2?193:x==3?194:-1,
            _=>-1
        };
        bool Paper(int x,int y)=>x is 2 or 3?y is >=6 and <=8:y is >=1 and <=3;
        var divider=Read(Family.Timber,6,10,Divider,(_,_)=>-1,Paper);
        divider.SeatTimber(3,Paper);
        check(Enumerable.Range(0,6).All(y=>new[]{2,3}.All(x=>
            divider.Caps[(x,y)].Trim is {Height:45,Cutaway:false,Timber:{Offset:45}})),
            "both returns share the cap height and depth through a recessed wall");
        // A full rear course overlaps two rails and five rows of the
        // T. Bare wallpaper behind the joint must not spawn another panel.
        int Fork(int x,int y)=>(x,y) switch {
            (2,0)=>194,(2,1 or 2)=>132,(2,3)=>19,(3,3)=>162,
            (2,4)=>193,(3,4)=>194,(5,1)=>132,_=>-1
        };
        bool Lining(int x,int y)=>x==2 && y is 1 or 2 or 5 or 6;
        var fork=Read(Family.Timber,7,9,(_,_)=>-1,Fork,Lining,true);
        fork.SeatTimber(3,Lining);
        check(fork.Caps[(2,0)].Trim.Timber is {Offset:45,Panel:false} &&
            fork.Caps[(2,1)].Trim.Cutaway && fork.Caps[(2,2)].Trim.Cutaway &&
            fork.Caps[(2,3)].Trim.Timber is {Offset:8,Start:5} &&
            fork.Caps[(2,4)].Trim.Timber is {Offset:45,Start:-37,Panel:true} &&
            !fork.Caps.ContainsKey((5,1)),
            "the T meets the rear elbow and sill with a five-row cut and leaves loose backing alone");
        var branch=RoomSprite.Get(new("towninterior",32,19)).Return(fork.Caps[(2,3)].Trim);
        check(branch.WorldFaces.Min(f=>f.A.Y)==-3 && branch.WorldFaces.Max(f=>f.A.Y)==8,
            "the clipped T model uses exactly the surviving eleven rows of the double rail");
        var bevel=Read(Family.Timber,6,8,(x,y)=>(x,y) switch {
            (3,0)=>3,(3,1)=>43,(4,1)=>36,_=>-1
        },(x,y)=>x==4 && y==0?11:-1,(_,_)=>false,true);
        bevel.SeatTimber(0,(_,_)=>false);
        check(bevel.Caps[(4,0)].Trim.Cutaway && !bevel.Caps[(4,1)].Trim.Cutaway,
            "square blocking art under an angled corner cannot publish a detached post");
        var elbow=divider.Caps[(2,5)].Trim;
        var cornerModel=RoomSprite.Get(new("towninterior",32,193)).Return(elbow);
        check(elbow.Timber is {Panel:true} &&
            cornerModel.WorldFaces.All(f=>f.A.Z is 0 or 45) &&
            cornerModel.WorldFaces.Where(f=>f.Normal==Vector3.UnitZ).Sum(f=>Vector3.Cross(f.B-f.A,f.C-f.A).Length()/2)==214,
            "the L-shaped timber corner covers exactly its painted band and leaves the black core empty");
        var custom=RoomSprite.Get(new("towninterior",32,193)).Return(elbow with {Height=99});
        check(custom.Faces.Length>0 && custom.WorldFaces.Length==0,
            "an unknown custom height preserves the source cap without inventing a wall");
        // A shared sill becomes a second header at a three-way joint.
        // A loose copy of the elbow is just a drawing, with no such seat.
        int Border(int x,int y)=>(x,y) switch {
            (1,3)=>160,(2,3)=>192,(3,3)=>196,(4,3)=>197,(5,3)=>2120,
            (1,4)=>32,(2,4) or (6,7)=>41,(1,5)=>64,_=>-1
        };
        var partition=Read(Family.Timber,8,9,Border,(_,_)=>-1,(_,_)=>false,true);
        partition.SeatTimber(3,(_,_)=>false);
        check(partition.Partitions.SetEquals(new[]{(1,3),(2,3),(3,3),(4,3),(5,3)}) &&
            !partition.Caps.ContainsKey((6,7)) && partition.Faces[(3,6)].Bottom==112 &&
            !partition.Behind.Contains((2,7)) && partition.Caps[(2,4)].Trim.Timber is {Offset:45},
            "the three-way sill carries both rooms, with the floor uncovered at the diagonal");
        var turn=RoomSprite.Get(new("towninterior",32,41)).Return(partition.Caps[(2,4)].Trim);
        check(turn.WorldFaces.Any(f=>Math.Abs(f.Normal.X)>.7f && Math.Abs(f.Normal.Y)>.7f) &&
            turn.WorldFaces.All(f=>Math.Abs(f.Normal.LengthSquared()-1)<.001f),
            "baked timber bends use a real 45 degree plane with unit normals");
        // An inset opening has two square returns over a collision row.
        // The repeated side stamp on Buildings cannot own those corners.
        var brackets=Read(Family.Timber,7,7,(x,y)=>y==0?x switch {
            1=>2123,2 or 3 or 4=>2,5=>2124,_=>-1
        }:-1,(_,y)=>y==0?68:-1,(_,_)=>false,true);
        brackets.SeatTimber(0,(_,_)=>false);
        check(new[]{1,5}.All(x=>
        {
            var (id,t)=brackets.Caps[(x,0)];
            return t.Timber is {Offset:48,Panel:false} && !brackets.Faces.ContainsKey((x,1)) &&
                RoomSprite.Get(new("towninterior",32,id)).Return(t).WorldFaces.Length>0;
        }) && brackets.Faces[(2,1)].Bottom==64,"side brackets meet the header and carry their own returns");
        var stone=Read(Family.Stone,8,10,(x,y)=>y==0?2132:x==0?2163:-1,
            (x,y)=>y==3?2160:y<3?2159:-1,(_,_)=>false);
        check(stone.Caps[(0,5)].Trim.Height==48 && stone.Faces[(4,2)].Bottom==64,
            "the Slime Hutch derives its side and rear height from the stone wall and plinth sprites");
    }

    static void LayeredWall(Action<bool,string> check)
    {
        var world=new WorldGeometry();
        var sprites=new List<Sprite>{new(Kind.Ground,0,0,16,16)};
        var wall=new IndoorWall.Span(0,0,16,16);
        // Register the upper layer first. Triangle submission order
        // should not decide which color wins on the same plane.
        foreach(var (layer,tile) in new[]{("Buildings",31),("Back",103)})
        {
            int id=sprites.Count;
            world.RoomParts[id]=new(RoomSprite.Get(new("boattunneltiles",10,tile)),0,0,layer,wall);
            world.Paint[id]=new Cutout(8,16,16,16);
            sprites.Add(new(Kind.Prop,0,0,16,16,16,1,Design.RoomWall));
        }
        const uint planks=0xff123456u,water=0xff654321u;
        world.Paint[1].Paint(1,1,planks);
        world.Paint[2].Paint(1,1,water);
        world.Paint[2].Paint(1,15,water);
        var scene=new Scene(new Frame(16,16,new byte[768],new int[256],sprites.ToArray(),Array.Empty<Vector2>())
            {Indoors=true,World=world,Reconstruction=Reconstruction.Game});
        check(OrbitArt.Sample(scene,2,null,1,1)==planks && OrbitArt.Sample(scene,1,null,1,15)==water,
            "a wall without a trim model respects the painted layers and their transparent edges");
    }

    static void SourceBorders(Action<bool,string> check)
    {
        RoomKey? Border(int x,int y)=>(x,y) switch {
            (2,1)=>new("bathhouse_tiles",15,150),
            (3 or 4,1)=>new("bathhouse_tiles",15,151),
            (5,1)=>new("bathhouse_tiles",15,152),
            (2 or 5,>=2 and <=6)=>new("bathhouse_tiles",15,x==2?165:167),
            (3,7)=>new("bathhouse_tiles",15,133),
            (3,8)=>new("bathhouse_tiles",15,148),
            _=>null
        };
        var plan=RoomBorder.Read(9,13,Border)!;
        check(plan.Faces[(4,3)]==new IndoorWall.Span(64,32,80,80) &&
            plan.Caps[(2,4)].Trim.Cutaway && !plan.Caps[(2,5)].Trim.Cutaway &&
            plan.Caps[(3,8)].Trim.Timber is {Offset:48,Start:-41,Panel:true},
            "a shifted cap, side and low sill resolve their shared course and jamb from the drawing");
        check(plan.Caps.All(p=>p.Value.Trim.Cutaway ||
            RoomSprite.Get(Border(p.Key.X,p.Key.Y)!.Value).Return(p.Value.Trim).WorldFaces.Length>0) &&
            RoomBorder.Read(9,13,(x,y)=>x==3?Border(x,y):null)==null,
            "source trim binds its own baked sockets and an isolated stamp cannot create a perimeter");
        RoomKey Dock(int tile)=>new("boattunneltiles",10,tile);
        var quay=RoomBorder.Read(7,9,(x,y)=>(x,y) switch {
            (1,1)=>Dock(0),(2 or 3,1)=>Dock(3),(4,1)=>Dock(9),
            (1,2)=>Dock(10),(1,3)=>Dock(20),(1,4)=>Dock(30),(1,5)=>Dock(40),
            _=>null
        })!;
        check(quay.Faces[(3,4)].Bottom==73 && quay.Caps[(1,3)].Trim.Cutaway &&
            quay.Caps[(1,4)].Trim.Timber is {Start:9,Offset:0} &&
            quay.Caps[(1,5)].Trim.Timber is {Start:0,Offset:0},
            "a wall ending nine pixels into the last course shares its exact seat with the first exposed rail");
        var foot=RoomSprite.Get(Dock(30)).Return(quay.Caps[(1,4)].Trim).WorldFaces;
        check(foot.Min(f=>Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z)))==Terrain.DefaultWater &&
            foot.Max(f=>Math.Max(f.A.Z,Math.Max(f.B.Z,f.C.Z)))==41,
            "waterfront boards keep their ceiling level while reaching below the deck to the water");
        RoomKey Masonry(int tile)=>new("jojaruins_tilesheet",16,tile);
        var returnRail=RoomBorder.Read(9,12,(x,y)=>(x,y) switch {
            (1,1 or 7)=>Masonry(85),(2 or 3,1) or (2,7)=>Masonry(86),(4,1)=>Masonry(88),
            (1,6) or (5,8)=>Masonry(87),(1,>=2 and <=8)=>Masonry(101),
            _=>null
        })!;
        check(returnRail.Caps[(1,1)].Trim.Timber is {Offset:48} &&
            returnRail.Caps[(1,6)].Trim.Timber is {Offset:0} &&
            returnRail.Caps[(1,7)].Trim.Timber is {Offset:0} &&
            !returnRail.Caps.ContainsKey((2,7)) && !returnRail.Caps.ContainsKey((5,8)),
            "the short shadow repeated inside a rail keeps both rail sockets without promoting loose dark tiles");
        RoomKey Jewel(int tile)=>new("deserttiles",16,tile);
        var turn=RoomBorder.Read(10,12,(x,y)=>(x,y) switch {
            (1 or 2,1)=>Jewel(329),(3,1)=>Jewel(330),(3,2 or 3)=>Jewel(346),
            (3,4)=>Jewel(360),(4 or 5,4)=>Jewel(329),(6,4)=>Jewel(362),
            (1,9)=>Jewel(360),(2,9)=>Jewel(361),
            _=>null
        })!;
        check(turn.Caps[(3,2)].Trim.Timber is {Offset:48} && turn.Caps[(3,4)].Trim.Timber is {Panel:true} &&
            turn.Faces[(3,7)].Bottom==128 && turn.Caps[(1,9)].Trim.Timber is {Offset:0,Panel:false},
            "a repeated corner ornament follows its connected rail and header or sill");
        RoomKey Rail(int tile)=>new("towninterior_2",32,tile);
        var wing=RoomBorder.Read(8,12,(x,y)=>(x,y) switch {
            (1,1)=>Rail(829),(2 or 3,1)=>Rail(826),(4,1)=>Rail(831),
            (4,2)=>Rail(892),(4,3)=>Rail(926),(5,3)=>Rail(927),
            (1,6)=>Rail(895),(1,7)=>Rail(888),(1,8)=>Rail(927),
            (6,7)=>Rail(858),(7,7)=>Rail(891),_=>null
        })!;
        check(wing.Caps[(4,2)].Trim is {Rear:true,Cutaway:false,Timber:{Offset:48}} &&
            wing.Caps[(1,7)].Trim.Timber is {Offset:8} &&
            wing.Caps[(1,8)].Trim.Timber is {Offset:48,Start:-40,Panel:true} &&
            wing.Faces[(4,5)].Bottom==112,
            "a second header carries its high rail and a return from a sill reaches back to the low rail");
        check(wing.Partitions.SetEquals(new[]{(6,7),(7,7)}) &&
            wing.Faces[(7,10)].Bottom==176 && !wing.Partitions.Contains((3,1)),
            "a freestanding partition carries the far floor to its seat without filling the exterior");
        var cap=new RoomKey("elliotthousetiles",4,1);
        RoomKey Foyer(int id)=>new("movietheater_tilesheet",16,id);
        var lobby=RoomBorder.Read(8,14,(x,y)=>(x,y) switch {
            (0,0)=>Foyer(95),(1 or 2,0)=>Foyer(90),(3,0)=>Foyer(15),
            (3,1)=>Foyer(31),(3,2)=>Foyer(187),(3,3)=>Foyer(160),
            (4,3)=>Foyer(206),(5,3)=>Foyer(207),(6,3)=>Foyer(15),
            (1,11)=>Foyer(144),(1,12)=>Foyer(128),_=>null
        })!;
        check(lobby.Caps[(3,2)].Trim.Timber is {Offset:48} &&
            lobby.Caps[(3,3)].Trim.Timber is {Offset:48,Panel:true} &&
            lobby.Faces[(4,6)].Bottom==112 && !lobby.Caps.ContainsKey((1,12)),
            "a stepped foyer uses its high connecting rail and leaves the second lining below the sill unraised");
        check(RoomBorder.TimberInk(Foyer(187),5,6,0,60,20) && !RoomBorder.TimberInk(Foyer(187),8,6,0,60,20) &&
            RoomBorder.TimberInk(Foyer(206),6,11,0,60,20) && !RoomBorder.TimberInk(Foyer(206),6,7,0,60,20),
            "the connected band carries its leaves without a column under each leaf tip");
        RoomKey Bath(int id)=>new("bathhouse_tiles",15,id);
        check(RoomBorder.Lining(Bath(165))!.Select(t=>t.Tile).SequenceEqual(new[]{88,103,118}) &&
            RoomBorder.Lining(Bath(15))!.Sum(p=>p.Rows)==40,
            "enamel wall panels and the shorter pool mosaic share a sheet without transferring vents or floor art");
        var mosaic=RoomBorder.Read(8,16,(x,y)=>(x,y) switch {
            (0,4 or 12)=>Bath(67),(7,4 or 12)=>Bath(73),(_,4 or 12)=>Bath(70),
            (1,5)=>Bath(0),(6,5)=>Bath(14),(>=2 and <=5,5)=>Bath(6),_=>null
        })!;
        check(mosaic.Caps[(2,5)].Trim is {CapDepth:8,PanelHeight:32} &&
            mosaic.Faces[(2,6)].Bottom==128 && !mosaic.Faces.ContainsKey((2,8)) &&
            RoomBorder.Lining(Bath(6))![0] is {Rows:8,Top:8},
            "a two-part cap turns the lower half of the painted tile onto the wall");
        check(mosaic.Caps[(0,4)].Trim.Timber is {Offset:40,Start:-40} &&
            mosaic.Partitions.Count==8 && mosaic.Caps[(2,4)].Trim.Timber is {Offset:40} &&
            mosaic.Caps[(2,12)].Trim.Timber is {Offset:0},
            "a connected pair of opposing lips shares a seat through the end turns without raising the outer sill");
        RoomKey Cabin(int id)=>new("island_tilesheet_1",32,id);
        var stepped=RoomBorder.Read(8,10,(x,y)=>(x,y) switch {
            (1,1)=>Cabin(1530),(2,1)=>Cabin(1531),(3,1)=>Cabin(1532),
            (1,2)=>Cabin(1562),(1,3)=>Cabin(1594),(1,4)=>Cabin(1626),
            (1,5 or 6)=>Cabin(1756),(1,7)=>Cabin(1722),_=>null
        })!;
        check(stepped.Caps[(1,3)].Trim.Timber is {Offset:32} && stepped.Caps[(1,5)].Trim.Cutaway &&
            stepped.Caps[(1,6)].Trim.Timber is {Offset:0} && stepped.Faces[(2,3)].Bottom==80 &&
            RoomBorder.Lining(Cabin(0))?.Sum(p=>p.Rows)==48,
            "an inset stair consumes the first side section, with a plain lining beside the window");
        RoomKey? Inset(int x,int y)=>x is >=1 and <=10 && y is >=1 and <=12?
            new("island_hut_tilesheet",16,2+x+16*(y+1)):null;
        var landing=RoomBorder.Read(13,15,Inset)!;
        check(landing.Faces[(3,2)].Bottom+16==landing.Faces[(2,3)].Bottom &&
            landing.Caps[(2,1)].Trim.Timber!.Value.Offset==landing.Caps[(2,2)].Trim.Timber!.Value.Offset &&
            landing.Behind.Contains((0,6)) && !landing.Behind.Contains((4,8)) &&
            !RoomBorder.Read(13,15,(x,y)=>x==1 && y==7?null:Inset(x,y))!.Behind.Contains((4,8)),
            "a shifted mural joins the recessed header, removes the outside and keeps an open fragment walkable");
        var rail=Inset(1,6)!.Value;
        check(!RoomBorder.TimberInk(rail,2,12,70,42,0) && RoomBorder.TimberInk(rail,8,12,70,42,0) &&
            !RoomBorder.TimberInk(rail,8,12,20,68,27),
            "branches sharing the wood palette stay outside the rail and foliage stays off its return");
        var shadow=RoomBorder.Read(5,6,(x,y)=>y==0 && x is 1 or 2?cap:null)!;
        var trim=shadow.Caps[(1,0)].Trim;
        check(RoomSprite.Get(cap).Return(trim).WorldFaces.Max(f=>Math.Max(f.A.Y,Math.Max(f.B.Y,f.C.Y)))==48 &&
            shadow.Faces[(1,3)].Bottom==64 && RoomBorder.Matte(cap,21,8,0) &&
            !RoomBorder.Matte(new("witchhuttiles",8,1),21,8,0),
            "the cap stops at the upright even with a one-pixel translucent shadow and colored matte");
    }

    static void ProjectionRoom(Action<bool,string> check)
    {
        var lounge=Builder.Make(Design.RoomLounge,32,80,53);
        check(lounge.Column(15,4)>24 && lounge.Column(15,46)>29 &&
            lounge.Column(15,16)>7 && lounge.Column(15,39)>7 &&
            Enumerable.Range(21,11).All(y=>Enumerable.Range(0,32).All(x=>lounge.Column(x,y)==0)),
            "the two velvet seats overlap in the painting and leave a clear aisle in the room");
        var machine=Builder.Make(Design.RoomPrizeMachine,32,64,16);
        check(machine.Column(18,5)==45 && machine.Column(5,4)==33 &&
            machine.WorldFaces.Count(f=>!f.CastsShadow)==48 &&
            machine.BlocksColumn(18,5,26,27) && !machine.BlocksColumn(14,14,21,26),
            "four light-transmitting panes enclose the prize claw below its raised gift sign");
        var parts=RoomDrawing.For("movietheaterscreen_tilesheet",20)!;
        var wing=parts.Single(p=>p.Fold!=null).Fold!;
        var curtain=wing.Find(61)!.Solid.WorldFaces;
        check(curtain.Any(f=>f.Normal.Z==0 && Math.Abs(f.Normal.X)>.7f &&
            Math.Abs(Math.Abs(f.Normal.Y)-Math.Abs(f.Normal.X))<.001f) &&
            wing.Find(66)!.Solid.WorldFaces.Any(f=>f.Normal==Vector3.UnitY) &&
            RoomBorder.Find(new("movietheaterscreen_tilesheet",20,40))?.Rise==83,
            "the diagonal wings and flat screen meet upright at the measured rail height");
        var chair=Builder.Make(Design.RoomAuditoriumSeat,16,32,16);
        check(chair.Column(7,14)>22 && chair.Column(7,6)==8 &&
            !chair.BlocksColumn(7,6,2,4) && chair.Column(0,6)>9 &&
            !chair.Hit(0,30,out _,out _) && chair.Hit(0,29,out _,out _),
            "the arched back faces the aisle and leaves an open seat between the raised arms");
        var projector=parts.Single(p=>p.Model==Design.RoomProjector);
        check(projector.Contains(0,0,174) && projector.Contains(0,0,206) &&
            projector.Contains(1,0,175) && projector.Contains(1,0,207) && !projector.Contains(0,0,175) &&
            !projector.Contains(1,0,176) && projector.Contains(1,3,267),
            "both lens overlays point to the corresponding projector tile while adjacent seats stay separate");
    }

    static void PrintEquipment(Action<bool,string> check)
    {
        var profiles=RoomDrawing.For("darkroom_tiles",7)!;
        check(profiles.Length==2 && profiles.All(d=>d.Complete((x,y,t)=>t==d.Tiles[0]+7*y+x)) &&
            profiles.All(d=>!d.Complete((x,y,t)=>x!=0 || y!=1)),
            "the two photographic fittings need all their stamps across the wall and floor");
        var lamp=Builder.Make(Design.RoomEnlarger,16,48,16);
        check(lamp.Hit(7,0,out _,out _) && !lamp.Hit(5,0,out _,out _) &&
            !lamp.Hit(7,39,out _,out _) && lamp.Hit(13,39,out _,out _) &&
            !lamp.BlocksColumn(7,6,16,19) && lamp.Column(7,0)==32,
            "the lamp post, open lens gap and space under the easel are physical");
        var trays=Builder.Make(Design.RoomPrintBaths,48,32,13);
        check(new[]{2,17,32}.All(x=>trays.Column(x,5)==12 && trays.Column(x+5,5)==11 &&
            trays.Column(x+5,0)==12 && !trays.Hit(x,7,out _,out _) && trays.Hit(x+1,7,out _,out _)),
            "all three tray rims stand above their own openings and have clipped corners");
    }

    static void FoldedPanels(Action<bool,string> check)
    {
        RoomSprite Board(int id)=>RoomSprite.Get(new("towninterior",32,id));
        var ledge=RoomFold.Ledge(Board(80),Board(112))!;
        var lip=ledge.Find(80)!.Solid;
        var front=ledge.Find(112)!.Solid;
        check(!lip.Hit(0,9,out _,out _) && lip.Hit(0,10,out float band,out _) && band==6 &&
            front.Hit(0,0,out float top,out _) && top==band &&
            front.Hit(15,15,out float foot,out _) && foot<=.5f &&
            RoomFold.Ledge(Board(81),Board(113))==null && RoomFold.Ledge(Board(80),Board(113))==null,
            "a full-width moulding continues to its toe without borrowing a corner or covering the transparent band");
        var stamp=RoomDrawing.For("towninterior",32)!.Single(t=>t.Tiles[0]==1025);
        var fold=stamp.Fold!;
        check(stamp.Complete((x,y,t)=>t==1025+x+y*32) &&
            !stamp.Complete((x,y,t)=>t==1092) && fold.Find(1090)==null && fold.Find(1091)==null,
            "a cross-layer mural needs the complete source pattern and leaves floor-only stamps horizontal");
        Vector3[] Vertices(int tile)=>fold.Find(tile)!.Solid.WorldFaces
            .SelectMany(f=>new[]{f.A,f.B,f.C}).Distinct().ToArray();
        check(Vertices(1057).Contains(new(0,16,16)) && Vertices(1057).Contains(new(0,11,16)) &&
            Vertices(1089).Contains(new(0,0,0)) && Vertices(1089).Contains(new(16,-16,0)) &&
            Vertices(1026).Contains(new(11,16,27)),
            "the end of the pitched drawing seats its lip, the vertical corner, the ridge and the floor");
        for(int i=0;i<stamp.Tiles.Length;i++)
        {
            var left=stamp.Tiles[i];
            if(i%stamp.Columns==stamp.Columns-1 || fold.Find(left)==null || fold.Find(left+1)==null)continue;
            var a=Vertices(left).Where(p=>p.X==16).Select(p=>p-16*Vector3.UnitX).ToHashSet();
            var b=Vertices(left+1).Where(p=>p.X==0);
            check(a.SetEquals(b) && a.Count>1,"folded neighbors share their front and rear cross section");
        }
        var arc=RoomDrawing.For("leotreehouse_tilesheet",7)!.Single(d=>d.Fold!=null);
        fold=arc.Fold!;
        check(fold.Find(16)==null && fold.Find(17)==null && fold.Find(18)==null &&
            Vertices(15).Contains(new(0,0,0)) && Vertices(19).Contains(new(16,0,0)) &&
            Vertices(2).Contains(new(0,16,26)) && Vertices(4).Contains(new(16,16,26)) &&
            arc.Tiles.Where(i=>fold.Find(i)!=null).SelectMany(Vertices).All(p=>p.Z>=0 && p.Z<=26.001f),
            "a curved crown holds its height and the floor runs to both ends of the curve");
        var stage=RoomDrawing.For("mermaid_house_tiles",9)!.Single(s=>s.Fold!=null);
        fold=stage.Fold!;
        check(!fold.Find(9)!.Solid.Hit(8,15,out _,out _) &&
            fold.Find(9)!.Solid.Hit(11,14,out _,out _) &&
            fold.Find(4)!.Solid.Hit(7,11,out float crest,out var flat) && flat==Vector3.UnitZ && crest==62,
            "painted bevels control the stage corner, not the extent of its opaque Back tile");
        check(fold.Find(31)!.Solid.Hit(8,12,out float upright,out var wall) && upright>16 && wall==Vector3.UnitY &&
            fold.Find(49)!.Solid.Hit(8,6,out float deck,out var floor) && deck==16 && floor==Vector3.UnitZ &&
            fold.Find(58)!.Solid.Hit(8,8,out float lamp,out var face) && lamp>0 && lamp<16 && face==Vector3.UnitY &&
            Vertices(58).Any(p=>p.Z==0) && Vertices(58).Any(p=>p.Z==16),
            "a raised stage joins the rear wall to a vertical apron and seats it on the floor");
        var hull=RoomDrawing.For("submarine_tilesheet",24)!;
        fold=hull.Single(s=>s.Tiles.Contains(5)).Fold!;
        check(fold.Find(58)==null && fold.Find(56)!.Solid.Hit(2,4,out _,out _) &&
            !fold.Find(56)!.Solid.Hit(5,4,out _,out _) && Vertices(56).All(v=>v.X<=4),
            "the whole window and partial opening stay clear through both surfaces of the frame");
        fold=hull.Single(s=>s.Tiles.Contains(124)).Fold!;
        check(fold.Find(124)!.Solid.Hit(14,8,out float rise,out var sideNormal) && sideNormal.Z>0 &&
            rise is >=33 and <=35 && Vertices(124).Any(p=>p.X==16 && p.Z==0),
            "the long offset between window bays is a painted return down to deck height");
        var hatch=hull.Single(s=>s.Model==Design.None);
        check(hatch.Complete((x,y,t)=>t==151+x+24*y) && !hatch.Complete((x,y,t)=>t!=284) &&
            hatch.Tiles.Count(t=>t>=0)==38,
            "a blocked deck surrounds the water only when all four strips are present");
        var console=Builder.Make(Design.RoomConsoleDesk,80,32,11);
        check(console.Column(30,6)==11 && console.Column(52,5)>11 && console.Column(13,5)==10 &&
            console.BlocksColumn(8,1,0,6) && !console.BlocksColumn(30,5,0,6),
            "the console has a raised keyboard and mouse on an open desk");
        fold=RoomDrawing.For("qinutroom_tilesheet",14)!.Single(s=>s.Fold!=null).Fold!;
        check(fold.Find(18)!.Solid.Hit(9,5,out _,out _) && !fold.Find(18)!.Solid.Hit(9,2,out _,out _) &&
            fold.Find(60)!.Solid.Hit(9,0,out _,out _) && fold.Find(16)!.Solid.Hit(5,6,out _,out _) &&
            fold.Find(25)!.Solid.Hit(5,6,out _,out _),
            "a narrow black frame joins the display to both wings while the outer matte stays clear");
        foreach(var profile in Builder.Rooms.Values.Where(p=>p.Motif!=null))
        {
            var shape=Builder.Make(profile.Id,profile.Width,profile.Height,profile.Depth);
            bool match=true;
            for(int y=0;y<profile.Height;y++)
            for(int x=0;x<profile.Width;x++)
            {
                int id=profile.Stamp(x/16,y/16),stride=profile.Origin!.Value.Columns;
                bool ink=id>=0 && profile.Owns(id%stride*16+x%16,id/stride*16+y%16);
                match&=ink==shape.Hit(x,y,out _,out _) && ink==profile.Motif!.Owns(x,y);
            }
            check(match,$"{profile.Id} owns exactly its painted silhouette within the shared drawing");
        }
        var edge=RoomBorder.Read(10,9,(x,y)=>(x,y) switch {
            (2,3)=>new("towninterior",32,1056),(7,3)=>new("towninterior",32,1061),
            (2,4 or 5)=>new("towninterior",32,1120),_=>null
        })!;
        check(edge.Caps[(2,3)].Trim is {Height:16,Timber:{Offset:16}} &&
            edge.Caps[(2,4)].Trim.Cutaway && edge.Caps[(2,5)].Trim is {Height:16,Timber:{Offset:0}},
            "the first exposed rail starts at the eave of the drawing with no doubled return");
    }

    static void FixtureSeats(Action<bool,string> check)
    {
        var key=new RoomKey("walls_and_floors",16,0);
        var panel=new RoomPiece(RoomSprite.Get(key),5,3,"Back",new IndoorWall.Span(80,48,96,64));
        var plan=new RoomClearance(new[]{panel});
        var model=Builder.Make(Design.RoomDrawers,16,32,16);
        var cabinet=Builder.Make(Design.RoomCupboard,16,32,16);
        var sink=Builder.Make(Design.RoomSink,16,48,16);
        var rack=Builder.Make(Design.RoomDishRack,32,32,8);
        check(!cabinet.Hit(0,5,out _,out _) && cabinet.Hit(1,5,out _,out _) &&
            cabinet.Hit(0,31,out _,out _) && cabinet.Column(8,0)==Builder.Room(Design.RoomCupboard)!.Surface &&
            model.Column(8,0)==Builder.Room(Design.RoomDrawers)!.Surface &&
            !sink.Hit(0,20,out _,out _) && sink.Hit(1,20,out _,out _) &&
            !sink.Hit(1,21,out _,out _) && sink.Hit(2,21,out _,out _),
            "cupboards align to the measured work surface, base and two steps of the sink cabinet");
        check(!rack.Hit(28,4,out _,out _) && rack.Hit(28,5,out _,out _) && rack.Hit(28,27,out _,out _) &&
            !rack.Hit(28,28,out _,out _) && rack.Hit(27,28,out _,out _),
            "the dish rack keeps its right rail with both corners cut back");
        Structure Fit(int x,int toe,MapWindow area)
        {
            var sprite=new Sprite(Kind.Prop,x-area.X,toe-32-area.Y,16,32,Design:Design.RoomDrawers);
            var proxies=new[]{new Proxy(sprite,Form.Box,toe-area.Y,16,model)};
            var frame=new Frame(area.Width,area.Height,Array.Empty<byte>(),Array.Empty<int>(),new[]{sprite},
                Array.Empty<Vector2>(),Area:area);
            frame.World.RoomFixtures.Add(new(sprite.Design,x,toe-32),0);
            plan.Fit(frame,proxies);
            return proxies[0].Mesh!;
        }
        var full=Fit(80,76,new(0,0,128,96));
        var clipped=Fit(80,76,new(80,64,16,12));
        check(full.RearDepth==12 && full.Faces==model.Faces && full.WorldFaces.SequenceEqual(clipped.WorldFaces) &&
            full.WorldFaces.All(t=>t.A.Y>=-12 && t.A.Y<=0 && Math.Abs(t.Normal.Length()-1)<.0001f) &&
            full.Column(8,0)==11 && full.Underside(8,0)==0,
            "drawers meet their wall with the same floor contact and native paint even if the header is outside the crop");
        check(Fit(80,80,new(0,0,128,96))==model && Fit(96,76,new(0,0,128,96))==model &&
            model.RearDepth==16,"a neighboring fitting and an exact fit retain the unchanged source solid");
        var flush=Fit(80,64,new(0,0,128,96));
        check(flush.ForwardDepth==16 && flush.WorldFaces.All(t=>t.A.Y>=0) && flush.Center.Z==model.Center.Z &&
            flush.FixtureUV.W==-16,"a flush drawing moves in front of the wall with the original height and texture coordinates");
        // A packed pair must slide together when the rear object
        // shares the last wallpaper cell. Recheck with only the near
        // one in the crop, keeping the full layout for clearance.
        var keg=Builder.Make(Design.RoomKeg,16,32,16);
        RoomFixture first=new(Design.RoomKeg,80,32),second=new(Design.RoomKeg,80,48);
        var bottom=RoomSprite.Get(new("towninterior",32,1367));
        var seats=new RoomClearance(new[]{panel,new RoomPiece(bottom,5,3,"Buildings",Fixture:first),
            new RoomPiece(bottom,5,4,"Buildings",Fixture:second)});
        Structure[] Stack(params RoomFixture[] items)
        {
            var sprites=items.Select(o=>new Sprite(Kind.Prop,o.Left,o.Top,16,32,Design:o.Model)).ToArray();
            var frame=new Frame(128,112,Array.Empty<byte>(),Array.Empty<int>(),sprites,Array.Empty<Vector2>());
            var proxies=sprites.Select(s=>new Proxy(s,Form.Box,s.Y+32,16,keg)).ToArray();
            for(int i=0;i<items.Length;i++)frame.World.RoomFixtures.Add(items[i],i);
            seats.Fit(frame,proxies);
            return proxies.Select(p=>p.Mesh!).ToArray();
        }
        var pair=Stack(first,second);
        check(pair.All(m=>m.FixtureUV==new Vector4(1,1,0,-16) && m.Radius==keg.Radius) &&
            pair[1].WorldFaces.SequenceEqual(Stack(second)[0].WorldFaces),
            "rigid placement uses offscreen neighbors and preserves both cask profiles in a tight row");
        var ink=new byte[32*32];
        for(int y=9;y<25;y++)Array.Fill(ink,(byte)1,y*32+7,16);
        var plate=Builder.SurveyPlaque(ink);
        check(plate.Hit(7,12,out _,out _) && !plate.Hit(6,12,out _,out _) && !plate.Hit(23,12,out _,out _) &&
            plate.WorldFaces.All(f=>f.A.Z>6 && f.A.Y>=0 && f.A.Y<=2),
            "wooden labels follow their own illustrated inset and stand proud of the canvas");
    }

    static bool Closed(Scene scene,int height)
    {
        int w=scene.W,h=scene.H;
        var seen=new bool[w*h];
        var queue=new Queue<int>();
        queue.Enqueue((h/2)*w+w/2);
        while(queue.TryDequeue(out int i))
        {
            if(seen[i] || scene.Blockers[i]>=height)continue;
            seen[i]=true;
            if(i%w==0 || i%w==w-1 || i<w || i>=w*(h-1))return false;
            queue.Enqueue(i-w);queue.Enqueue(i+w);queue.Enqueue(i-1);queue.Enqueue(i+1);
        }
        return seen.Count(x=>x)>w*h/4;
    }
}
