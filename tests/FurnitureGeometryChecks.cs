using System.Numerics;

namespace StardewPBR;

internal static class FurnitureGeometryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=48,h=44,d=24;
        var variants=Proxy.Build(new[]{
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat),
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat,Turn:1),
            new Sprite(Kind.Box,0,0,w,h,Depth:d,Design:Design.FurnitureSeat,Turn:2)
        });
        var (front,side,back)=(variants[0].Mesh!,variants[1].Mesh!,variants[2].Mesh!);
        check(front.Column(20,3)>front.Column(20,18) &&
              back.Column(20,21)>back.Column(20,3) &&
              side.Column(8,12)>side.Column(38,12),
            "turning a placed chair moves the backrest without sharing the old mesh");
        foreach(var (model,depth,height) in new[]{
            (Design.FurnitureStoneSlab,16,8),(Design.FurnitureClothTable,32,12),
            (Design.FurnitureFeastTable,32,14),(Design.FurnitureSquareTable,32,11),
            (Design.FurnitureShortTable,16,9),(Design.FurnitureLowEndTable,16,6),
            (Design.FurnitureJunimoTable,32,12),(Design.FurnitureJunimoEndTable,16,10)})
        {
            var facing=Builder.Make(model,64,depth+height-2,depth);
            var rotated=Builder.Make(model,depth,64+height-3,64,turn:1);
            check(MathF.Abs(facing.Column(32,depth/2)-height)<.001f &&
                MathF.Abs(rotated.Column(depth/2,32)-height)<.001f,
                $"the {model} support stays level through a change in painted and collision depth");
        }
        var table=Builder.Make(Design.FurnitureTable,64,40,22);
        var heights=new byte[128*96];
        var owner=new int[heights.Length];
        var openings=new Dictionary<int,(int Owner,float Bottom)>();
        table.Stamp(1,32,64,0,128,96,heights,owner,openings);
        check(openings.ContainsKey(55*128+64) && !openings.ContainsKey(45*128+39) &&
              heights[45*128+39]>0,
            "a tabletop leaves clearance underneath and its leg reaches the floor");

        const int fw=32,fh=32;
        bool Painted(int x,int y)=>y is >=3 and <=15 && x is >=2 and <=29 && (x!=6 || y!=8) ||
            y>15 && (x is >=4 and <=7 or >=24 and <=27);
        var art=new Cutout(fw/2,fh,fw,fh);
        for(int y=0;y<fh;y++)
        for(int x=0;x<fw;x++)
            if(Painted(x,y))art.Paint(x,y,0xff405179);
        var sprite=new Sprite(Kind.Furniture,0,0,fw,fh,Depth:18,Design:Design.FurnitureTable);
        var shaped=Proxy.Build(new[]{sprite});
        var frame=new Frame(fw,fh,new byte[3*fw*fh],new int[fw*fh],new[]{sprite},
            Array.Empty<System.Numerics.Vector2>());
        frame.World.Paint.Add(0,art);
        SpriteSkin.Fit(frame,shaped);
        var fitted=shaped[0].Mesh!;
        check(Enumerable.Range(0,fw*fh).All(i=>
            fitted.Hit(i%fw,i/fw,out _,out _)==Painted(i%fw,i/fw)),
            "furniture preserves painted openings through the game camera");
        var rear=fitted.BackSamples();
        check(fitted.Hit(17,8,out float near,out _) && near>rear[8*fw+17] &&
              fitted.Hit(5,31,out float foot,out _) && foot<1,
            "fitted furniture retains table depth and the support point at the floor");

        var pixels=Enumerable.Range(0,fw*fh).Select(i=>art.Pixel(i%fw,i/fw)).ToArray();
        var prop=FurnitureShape.Make(Design.FurnitureTable,18,0,fw,fh,false,pixels)!;
        var a=prop.Place(10,52);
        var b=prop.Place(52,12);
        var left=prop.At(a);
        check(ReferenceEquals(left.Mesh,prop.At(b).Mesh) && a.X+42==b.X && a.Y-40==b.Y &&
            a.Covers(15,83) && b.Covers(57,43),
            "identical tables share shape data while keeping independent world placements");
        check(left.Art.BaseY==52+fh && prop.At(b).Art.BaseY==12+fh,
            "shared furniture keeps its placement anchor in world coordinates");
        bool Matches(Cutout placed,bool flip)
        {
            for(int i=0;i<pixels.Length;i++)
            {
                int x=i%fw,y=i/fw;
                bool lit=Painted(flip?fw-1-x:x,y);
                var model=placed.Prop!.At(placed);
                if(placed.Covers(10+x,52+y)!=lit ||
                    model.Mesh!.Hit(10+x-model.Art.X,52+y-model.Art.Y,out _,out _)!=lit)return false;
            }
            return true;
        }
        check(Matches(a,false) && Matches(FurnitureShape.Make(Design.FurnitureTable,18,3,fw,fh,true,pixels)!
            .Place(10,52),true),"turning a live piece preserves mirrored holes in the original game art");
        var m=left.Mesh!;
        int raised=Enumerable.Range(0,m.Width*m.Depth).First(i=>m.Underside(i%m.Width,i/m.Width)>4);
        int u=raised%m.Width,v=raised/m.Width;
        float z=(m.Column(u,v)+m.Underside(u,v))/2;
        check(prop.Blocks(new(u+.5f,v-m.Depth+.5f,z),new(.25f,0,0)) &&
            !prop.Blocks(new(u+.5f,v-m.Depth+.5f,1),new(.25f,0,0)),
            "a horizontal light ray clears the space under a moving table");
        check(FurnitureShape.Make(Design.FurnitureSeat,16,0,8,8,false,new uint[64])==null &&
            FurnitureShape.Make(Design.FurnitureSeat,16,0,18,32,false,pixels)==null,
            "empty or incomplete furniture frames stay on the fallback path");
        NativeTables(check);
        CurvedTables(check);
        Beds(check);
        Bookcases(check);
        Dressers(check);
        Upholstery(check);
        Aquariums(check);
        Fixtures(check);
        Hearths(check);
        Windows(check);
        SlatSeats(check);
        StoolSupports(check);
        FixedChairSupports(check);
        OutdoorSeatSupports(check);
        PaddedChairSupports(check);
        OrnateChairSupports(check);
        GardenSeatSupports(check);
    }

    static void StoolSupports(Action<bool,string> check)
    {
        const uint paint=0xff512684;
        uint[] Pixels(Func<int,int,bool> ink)=>Enumerable.Range(0,16*32)
            .Select(i=>ink(i%16,i/16)?paint:0).ToArray();
        bool Wooden(int x,int y)=> y is >=15 and <=25 && x is >=1 and <=14 ||
            y is >=26 and <=31 && x is (>=2 and <=5 or >=10 and <=13);
        Structure Mesh(Design design,uint[] ink)
        {
            var shape=FurnitureShape.Make(design,16,0,16,32,false,ink)!;
            return shape.At(shape.Place(0,0)).Mesh!;
        }
        var wood=Mesh(Design.FurnitureWoodStool,Pixels(Wooden));
        int front=wood.RearDepth-2;
        check(wood.NativeContacts && wood.WorldFaces.Any(face=>face.Normal.Z>.999f && face.A.Z==9) &&
            !wood.BlocksColumn(7,front,1,2) && wood.BlocksColumn(2,front,1,2) &&
            wood.BlocksColumn(7,front,7,8),
            "wooden stool has a horizontal cushion and a low shadow opening between its feet");
        var metal=Mesh(Design.FurnitureMetalStool,
            Pixels((x,y)=>Wooden(x,y) || y is >=27 and <=29 && x is >=6 and <=9));
        check(metal.BlocksColumn(7,front,2,2.5f) && !metal.BlocksColumn(7,front,.25f,.75f),
            "the metal stool's stretcher casts above the preserved floor opening");

        bool Office(int x,int y)=>y is >=15 and <=24 && x is >=1 and <=14 ||
            y is >=25 and <=31 && x>=Math.Abs(y-28)-1 && x<=16-Math.Abs(y-28) ||
            y is >=5 and <=10 && x is >=3 and <=12 ||
            y is >=11 and <=14 && x is >=6 and <=9;
        var swivel=Mesh(Design.FurnitureOfficeChair,Pixels(Office));
        check(swivel.NativeContacts && swivel.WorldFaces.Any(face=>face.Normal.Z>.999f && face.A.Z==10) &&
            swivel.Column(8,swivel.RearDepth-8)>swivel.Column(8,swivel.RearDepth-2) &&
            swivel.BlocksColumn(8,swivel.RearDepth-4,3,5) &&
            !swivel.BlocksColumn(3,swivel.RearDepth-4,3,5),
            "swivel chair separates the curved rear pad, flat seat and central pedestal");
    }

    static void FixedChairSupports(Action<bool,string> check)
    {
        uint[] pixels=new uint[16*32];
        for(int y=3;y<32;y++)
        for(int x=1;x<16;x++)
            if(x<=3 && y<26 || y is >=15 and <=27 || y>=28 && x is (<=4 or >=13))
                pixels[y*16+x]=0xff59373f;
        var left=FurnitureShape.Make(Design.FurnitureDinerChair,16,1,16,32,false,pixels)!;
        var right=FurnitureShape.Make(Design.FurnitureDinerChair,16,3,16,32,true,pixels)!;
        var a=left.At(left.Place(20,32)).Mesh!;
        var b=right.At(right.Place(20,32)).Mesh!;
        check(a.NativeContacts && b.NativeContacts && a.Column(1,12)>a.Column(12,12)+4 &&
            b.Column(13,12)>b.Column(2,12)+4 &&
            a.Underside(7,13)>4 && !a.BlocksColumn(7,13,1,2) && a.BlocksColumn(7,13,6,8),
            "mirroring the diner chair moves the full side panel and preserves the opening below its flat seat");
    }

    static void OutdoorSeatSupports(Action<bool,string> check)
    {
        uint[] pixels=new uint[32*32];
        for(int y=2;y<32;y++)
        for(int x=0;x<32;x++)
            if(y<=26 || x is (>=1 and <=3 or >=28 and <=30))pixels[y*32+x]=0xff525b64;
        var fixture=FurnitureShape.Make(Design.FurnitureModernBench,16,0,32,32,false,pixels)!;
        var frame=fixture.At(fixture.Place(0,0)).Mesh!;
        int joint=frame.RearDepth-8;
        check(frame.NativeContacts && frame.Column(15,joint)==8.25f && frame.Column(15,joint-2)>16 &&
            !frame.BlocksColumn(15,joint,1,3) && frame.BlocksColumn(15,joint,6,8) &&
            frame.Column(1,joint)>frame.Column(15,joint),
            "modern bench ties the flat seat to its back and sloped ends with clear floor beneath");

        var white=new uint[16*32];
        for(int y=5;y<=29;y++)
        for(int x=2;x<16;x++)
            if(x is >=2 and <=5 && y<25 ||
                x is >=6 and <=13 && y is >=10 and <=14 ||
                x is >=6 and <=14 && y is >=16 and <=24 ||
                y==25 || y>=26 && x is (<=5 or >=10 and <=13))
                white[y*16+x]=0xffd7d3cb;
        var lawn=FurnitureShape.Make(Design.FurnitureLawnChair,16,1,16,32,false,white)!;
        var molded=lawn.At(lawn.Place(0,0)).Mesh!;
        check(molded.NativeContacts && molded.Hit(6,8,out _,out _) && !molded.Hit(6,10,out _,out _) &&
            molded.Hit(6,11,out _,out _) && !molded.Comparison.Hit(6,10,out _,out _) &&
            !molded.BlocksColumn(7,molded.RearDepth-3,1,2),
            "molded chair preserves the native opening between both rails and a clear underside");
    }

    static void PaddedChairSupports(Action<bool,string> check)
    {
        var front=new uint[16*32];
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
            if((y<=25 || x is >=1 and <=4 or >=11 and <=14) && !(y is 12 or 13 && x is 7 or 8))
                front[y*16+x]=0xff723721;
        var wood=FurnitureShape.Make(Design.FurnitureDesertChair,16,0,16,32,false,front)!;
        var carved=wood.At(wood.Place(0,0)).Mesh!;
        var along=new Vector3(0,-2,0);
        check(carved.NativeContacts && !carved.Comparison.Hit(7,12,out _,out _) &&
            !wood.Blocks(new(7.5f,-6.25f,12),along) && wood.Blocks(new(6.5f,-6.25f,12),along),
            "Desert chair's carved opening admits a light ray while the adjacent wood blocks it");

        var flush=FurnitureShape.Make(Design.FurniturePlushSeat,16,0,16,32,false,
            Enumerable.Repeat(0xffa95d8au,16*32).ToArray())!;
        var covered=flush.At(flush.Place(0,0)).Mesh!;
        check(covered.NativeContacts && covered.Comparison.Hit(8,31,out _,out _) &&
            covered.BlocksColumn(8,covered.RearDepth-1,.25f,.75f),
            "the opaque upholstered skirt meets the floor and retains its low shadow");
    }

    static void OrnateChairSupports(Action<bool,string> check)
    {
        var chair=new uint[16*32];
        for(int y=0;y<31;y++)
        for(int x=0;x<16;x++)
            if((y<=26 || x is >=1 and <=4 or >=11 and <=14) && !(y is >=7 and <=10 && x is >=6 and <=9))
                chair[y*16+x]=0xff573525;
        var fixture=FurnitureShape.Make(Design.FurnitureWizardChair,16,0,16,32,false,chair)!;
        var carved=fixture.At(fixture.Place(0,0)).Mesh!;
        int d=carved.RearDepth;
        var ray=new Vector3(0,-2.5f,0);
        check(carved.NativeContacts && !carved.Comparison.Hit(7,8,out _,out _) &&
            !fixture.Blocks(new(7.5f,-5.25f,16.25f),ray) && fixture.Blocks(new(5.5f,-5.25f,16.25f),ray) &&
            !carved.BlocksColumn(8,d-3,.25f,1),
            "wizard chair retains its carved opening through the real back and space beneath its deck");
    }

    static void GardenSeatSupports(Action<bool,string> check)
    {
        const int w=16,h=32;
        const uint bark=0xff283e91,leaf=0xff285e22;
        var pixels=new uint[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(y<16 && x is (0 or 4 or 8 or 12 or 15))pixels[y*w+x]=y<6?leaf:bark;
            else if(y is >=16 and <=29 && x is >=2 and <=13 || y>=30 && x is (3 or 4 or 11 or 12))
                pixels[y*w+x]=bark;
        }
        var piece=FurnitureShape.Make(Design.FurnitureStumpSeat,16,0,w,h,false,pixels)!;
        var stump=piece.At(piece.Place(10,10)).Mesh!;
        int d=stump.RearDepth;
        check(stump.NativeContacts && stump.WorldFaces.Any(face=>face.Normal.Z>.999f &&
            face.A.Z==8.5f && face.B.Z==8.5f && face.C.Z==8.5f) &&
            !stump.Comparison.Hit(6,31,out _,out _) && stump.Comparison.Hit(3,31,out _,out _) &&
            stump.BlocksColumn(8,d-4,.25f,1),
            "the stump seat has a level cut and a rooted center without filling the front root gaps");
        check(stump.Comparison.Hit(4,3,out _,out _) && !stump.Comparison.Hit(6,3,out _,out _) &&
            !piece.Blocks(new(6.5f,-.1f,24),new(0,-8,0)),
            "painted shoots make separate shadow volumes with clear air between branches");
    }

    static void Fixtures(Action<bool,string> check)
    {
        const uint frame=0xff796249, floorTint=0x78000000;
        var box=FixtureLayout.Stock("(F)1445")!.Value;
        uint PaperLamp(int x,int y)=>y>=42?floorTint:
            y>=9 && x is >=2 and <14?frame:0;
        var shade=new FixtureArt(box,PaperLamp,true);
        var mask=Enumerable.Range(0,FixtureArt.Width*shade.Height)
            .Select(i=>shade.Painted(i%FixtureArt.Width,i/FixtureArt.Width)?(byte)1:(byte)0).ToArray();
        var mesh=Builder.FitFixture(shade,mask);
        int middle=box.Depth/2;
        check(mesh.WorldFaces.Any(f=>!f.CastsShadow) && mesh.WorldFaces.Any(f=>f.CastsShadow) &&
              !mesh.BlocksColumn(8,middle,21.5f,21.5f) &&
              mesh.BlocksColumn(8,middle,23.5f,23.5f) && mesh.BlocksColumn(2,middle,21.5f,21.5f),
            "paper panels pass light while their edge uprights and crossbars cast from the same mesh");
        var bulb=shade.Sources().Single().Position;
        int bulbDepth=(int)MathF.Floor(-bulb.Y),bulbZ=(int)MathF.Floor(bulb.Z);
        check(mesh.Comparison.Hit(8,21,out _,out _) && !mesh.Comparison.Hit(8,46,out _,out _) &&
              bulb.X==8 && Math.Abs(shade.Height+bulb.Y-bulb.Z-21.5f)<.01f &&
              shade.Body(8,bulbDepth,bulbZ)==2 &&
              Enumerable.Range(0,bulbDepth).All(d=>shade.Body(8,d,bulbZ)!=1),
            "the box lamp emitter sits behind its native painted shade and floor tint is excluded");

        var branches=FixtureLayout.Stock("(F)2750")!.Value;
        var candles=new FixtureArt(branches,(x,y)=>frame,true);
        check(branches.Wall && candles.Sources().Select(p=>p.Position.X).SequenceEqual(new[]{2.5f,8.5f,13.5f}) &&
              new FixtureArt(branches,(x,y)=>frame,false).Sources().Length==0,
            "a lit three-arm wall fixture lights from each candle and the inactive fixture emits nothing");

        var tripod=FixtureLayout.Stock("(F)2331")!.Value;
        uint Feet(int x,int y)=>y switch
        {
            <23 when x is >=5 and <=10=>frame,
            >=23 and <=27 when x is >=1 and <=4 or >=7 and <=8 or >=12 and <=15=>frame,
            >27 when x is >=7 and <=8=>frame,
            _=>0
        };
        var torch=new FixtureArt(tripod,Feet,true);
        check(tripod.AlwaysLit && torch.Body(2,4,0)==1 && torch.Body(13,4,0)==1 &&
              torch.Body(5,4,0)==0 && torch.Sources().Single().Position.Z>22,
            "the torch has spread supports, open spaces between them and a light above the bowl");
    }

    static void Hearths(Action<bool,string> check)
    {
        const uint stone=0xff8e7770, mortar=0xff231b29, floorTint=0x70000000;
        var layout=HearthLayout.Stock("(F)1794")!.Value;
        uint BrickInk(int x,int y)
        {
            if(y>=78)return floorTint;
            if(y<layout.FlueEnd && (x<6 || x>=26))return 0;
            return x is >=6 and <26 && y is >=46 and <74?mortar:stone;
        }
        var art=new HearthArt(layout,BrickInk,true);
        byte[] mask=Enumerable.Range(0,HearthArt.Width*HearthArt.Height)
            .Select(i=>HearthArt.SolidInk(BrickInk(i%HearthArt.Width,i/HearthArt.Width))?(byte)1:(byte)0).ToArray();
        var shape=Builder.FitHearth(art,mask);
        check(art.Mouth(16,41) && !art.Mouth(6,41) && art.Mouth(6,64) && !art.Mouth(6,74) &&
              !shape.BlocksColumn(16,12,12.5f,12.5f) && shape.BlocksColumn(3,12,12.5f,12.5f) &&
              shape.BlocksColumn(16,1,9.5f,9.5f) && shape.BlocksColumn(16,9,2.5f,2.5f),
            "the stone arch clears its open firebox while jamb, backing and floor use the physical caster");
        check(shape.NativeContacts && shape.Comparison.Hit(16,60,out _,out _) &&
              !shape.Comparison.Hit(16,79,out _,out _) &&
              !shape.BlocksColumn(16,12,56.5f,56.5f) && shape.BlocksColumn(16,3,56.5f,56.5f),
            "the native masonry flue sits behind the mantel and soft floor paint casts no geometry");
        check(Enumerable.Range(6,30).All(y=>shape.Hit(16,y,out float z,out var n) &&
            n==Vector3.UnitY && MathF.Abs(80-y-.5f-z-7)<.001f),
            "the center chimney face runs straight down past the wider mantel wings");
        var brick=Builder.FitHearth(new HearthArt(HearthLayout.Stock("(F)1792")!.Value,BrickInk,true),mask);
        check(!brick.BlocksColumn(16,12,33,33) && !brick.BlocksColumn(16,6,33,33) &&
            brick.BlocksColumn(6,12,33,33) && brick.BlocksColumn(16,12,36.5f,36.5f) &&
            brick.WorldFaces.Any(f=>f.Normal.Z<-.1f && Math.Abs(f.Normal.X)>.1f),
            "the curved brick arch stays open through its full depth with a solid keystone");
        check(!ModelLights.Emits(Design.FurnitureTubeTV) && ModelLights.Emits(Design.FurnitureTubeTV,true) &&
            ModelLights.Lamps(Design.FurnitureTubeTV).Single().Position.Y>0,
            "only an active TV emits in front of the screen");
        var fire=art.Sources().Single().Position;
        var inactive=new HearthArt(layout,BrickInk,false);
        var activeSource=inactive.Sources(true).Single();
        var relay=new RoomSocket(layout,null,new[]{new Emitter(activeSource.Position,activeSource.Tint,
            activeSource.Reach,ReplacedLive:true)});
        var current=new List<Emitter>();
        relay.Emit("(F)1794",false,true,current);
        relay.Emit("(F)1798",true,true,current);
        relay.Emit("(F)1794",true,false,current);
        check(current.Count==1 && current[0].Point==fire && current[0].ReplacedLive &&
              activeSource==art.Sources().Single() && !art.Sources(false).Any(),
            "a lit fireplace uses its model cavity, clears on switch-off and ignores a replacement stove");
        var fixture=FixtureLayout.Stock("(F)2736")!.Value;
        var lamp=new RoomSocket(null,fixture,current.ToArray());
        current.Clear();
        lamp.Emit("(F)2736",true,false,current);
        lamp.Emit("(F)1614",false,true,current);
        lamp.Emit("(F)2736",false,true,current);
        check(current.Count==1,"a switched furniture light follows its native light source and cannot alias a window");
        check(fire.X==16 && fire.Y==-2.5f && HearthArt.Height+fire.Y-fire.Z==61.5f &&
              art.Mouth((int)fire.X,61) && !art.Body(16,2,(int)fire.Z) &&
              !new HearthArt(layout,BrickInk,false).Sources().Any() &&
              HearthLayout.Stock("(F)CustomFireplace")==null &&
              HearthArt.FlameFrame(252,1985) && HearthArt.FlameFrame(276,1985) &&
              !HearthArt.FlameFrame(253,1985) && !HearthArt.FlameFrame(252,1986),
            "the orbit flame stays in the native cavity and follows the fireplace switch");
    }

    static void Windows(Action<bool,string> check)
    {
        const uint rim=0xff816b5a,day=0xffd9f7ff,night=0xff251313;
        var layout=FixtureLayout.Stock("(F)1749")!.Value;
        uint Ink(int x,int y,bool bright)=>x is >=1 and <=15 && y is >=4 and <=27
            ?x is >=3 and <=13 && y is >=8 and <=11 or >=14 and <=18 or >=21 and <=24
                ?bright?day:night
                :rim
            :0;
        FixtureArt Window(bool sun)=>new(layout,(x,y)=>Ink(x,y,sun),false,
            (x,y)=>FixtureArt.WindowPane(Ink(x,y,true),Ink(x,y,false)));
        var opened=Window(true);
        var closed=Window(false);
        var plate=new Frame(64,96,new byte[64*96*3],new int[64*96],
            new[]{new Sprite(Kind.Furniture,24,16,16,32)},Array.Empty<Vector2>(),Area:new MapWindow(160,80,64,96)){Indoors=true};
        plate.World.Fixtures.Add(0,opened);
        check(ModelLights.Screen(plate,0,32,25,out var pane)==0 && pane==Vector3.Zero &&
            ModelLights.Screen(plate,0,32,35,out var trim)==0 && trim==Vector3.Zero,
            "neither the open window nor its trim emits light");
        var broadcast=new Frame(64,64,new byte[64*64*3],new int[64*64],
            new[]{new Sprite(Kind.Furniture,16,8,30,44,Design:Design.FurnitureTubeTV)},Array.Empty<Vector2>());
        bool off=ModelLights.Screen(broadcast,0,31,28,out _)==0;
        int blank=ShadowDevice.EmissionMask(broadcast,0,28,28);
        broadcast.World.ActiveScreens.Add(0);
        check(blank==0 && ShadowDevice.EmissionMask(broadcast,0,28,28)==32 &&
              ShadowDevice.EmissionMask(broadcast,0,16,28)==0 &&
              ShadowDevice.EmissionMask(plate,0,28,24)==0 && ShadowDevice.EmissionMask(plate,0,24,24)==0 &&
              ShadowDevice.EmissionMask(plate,0,28,16)==0,
              "cascade senders integrate only lit screen glass and exclude window panes");
        check(off && ModelLights.Screen(broadcast,0,31,28,out var litScreen)>0 &&
            litScreen.Z>litScreen.X && ModelLights.Screen(broadcast,0,17,28,out _)==0,
            "active TV glass retains cool light inside the bezel while the off state stays unlit");
        check(WindowLight.Read(plate).Count==0,"an unattached furnishing cannot cut a sunlight hole in the roof");
        plate.World.WallMounts.Add(0,new(160,96,224,144));
        var atlas=WindowLight.Read(plate);
        check(atlas.Count==1 && atlas.Atlas[0]==new Vector4(24,64,48,3) &&
            atlas.Atlas[1+9*16+8].X==1 && atlas.Atlas[1+19*16+8].X==0 &&
            WindowLight.Read(plate with {Indoors=false}).Count==0,
            "window atlas uses local mounted wall coordinates and preserves a crossbar at nonzero map origins");
        var boundary=new RoomPerimeter();
        for(int x=5;x<=12;x++)boundary.Caps[(x,10)]=(165,new(48,false,Strip:new(0,8,16,South:8)));
        var offset=new MapWindow(64,32,256,160);
        var front=WindowLight.Farmhouse(1,9,11,offset,boundary,
            (x,y)=>x is not (64 or 73) && y!=144+86);
        check(front.Count==2 && front.Atlas[0]==new Vector4(114,144,33,0) &&
            front.Atlas[WindowLight.Stride]==new Vector4(128,144,33,0) &&
            front.Atlas.Count(p=>p==Vector4.One)==256 &&
            front.Atlas[1+8*16]==default && front.Atlas[1+4]==default,
            "cottage glass follows the actual door, native crossbars and cutaway at a cropped origin");
        check(WindowLight.Farmhouse(0,9,11,offset,boundary,(_,_)=>true).Count==1 &&
            WindowLight.Farmhouse(3,9,11,offset,boundary,(_,_)=>true).Count==2 &&
            WindowLight.Farmhouse(1,9,11,offset,boundary,(_,_)=>false).Count==0 &&
            WindowLight.Farmhouse(1,9,11,offset,new(),(_,_)=>true).Count==0,
            "front glass requires the corresponding house wall and painted panes");
        var starter=WindowLight.Farmhouse(0,9,11,offset,boundary,(_,_)=>true);
        var routes=new List<WindowLight.Opening>();
        starter.AddOpenings(routes,true);
        check(starter.Atlas[0]==new Vector4(108,144,31,0) && routes.Count==12 &&
            routes.All(o=>o.Center.Y==144 && o.Center.W<0) && routes.Sum(o=>o.Center.W)==-9*13,
            "starter opening sits on the right of the entry and all transmitted area reaches the probe table once");
        routes.Clear();
        atlas.AddOpenings(routes,false);
        check(routes.All(o=>o.Center.Y==64 && o.Center.W>0 && o.Frame.X==3) &&
            routes.Sum(o=>o.Center.W)==atlas.Atlas.Count(v=>v==Vector4.One),
            "rear probe samples stay on the direct-light plane and preserve the opaque crossbar");
        routes.Clear();
        var split=WindowLight.Farmhouse(0,9,11,offset,boundary,(x,y)=>x is 75 or 77);
        split.AddOpenings(routes,true);
        check(routes.Count>0 && routes.All(o=>o.Center.X is 108.5f or 110.5f),
            "a sample spanning a mullion moves back to a transmitting pixel");
        boundary.Caps[(10,10)]=(165,new(48,false,Strip:new(0,7,16,South:8)));
        check(WindowLight.Farmhouse(0,9,11,offset,boundary,(_,_)=>true).Count==0,
            "a single sash cannot cross two wall planes");
        boundary.Caps[(11,10)]=boundary.Caps[(10,10)];
        check(WindowLight.Farmhouse(0,9,11,offset,boundary,(_,_)=>true).Atlas[0].Y==143,
            "a recessed board moves the opening to its real inside face");
        var mask=Enumerable.Range(0,16*32)
            .Select(i=>opened.Painted(i%16,i/16)?(byte)1:(byte)0).ToArray();
        var mesh=Builder.FitFixture(opened,mask);
        var afterDark=Builder.FitFixture(closed,mask);
        var glass=new AreaEmitter(new(){Shape=AreaShape.WindowMesh},new(32,68,36),Vector3.One,atlas,0)
            {Glass=mesh,Placement=new(24,67,19)};
        var fitted=glass.PaneSamples();
        check(fitted[16*9+8]!=default && fitted[16*19+8]==default &&
            fitted.Where(p=>p!=default).All(p=>p.Y>64 && p.Y<67) &&
            glass.Atlas().Where((_,i)=>i>=5*64 && i<21*64 && i%64<32 && i%2==0)
                .All(s=>fitted.Contains(new Vector3(s.X,s.Y,s.Z))),
            "every fitted emitter sample comes from the recessed glass and avoids the crossbar");
        check(!layout.Paired && opened.Pane(8,9) && opened.Pane(8,16) && opened.Pane(8,23) &&
              !opened.Pane(8,19) && opened.Ink(8,9)!=closed.Ink(8,9) &&
              mesh.WorldFaces.SequenceEqual(afterDark.WorldFaces),
            "the native day and night pairs classify all three metal panes without changing the mesh");
        const float throughPane=32-1-2-16+.5f,throughBar=32-1-2-20+.5f;
        check(mesh.Comparison.Hit(8,16,out _,out _) &&
              !mesh.BlocksColumn(8,0,throughPane,throughPane) &&
              mesh.BlocksColumn(8,0,throughBar,throughBar) &&
              mesh.BlocksColumn(2,0,throughPane,throughPane) &&
              32+IndoorWall.MountLift(new(0,0,32,48),32,0,mesh.RearDepth)-mesh.Depth==48,
            "the glass passes light and the real frame and sill seat on the room wall");
    }

    static void SlatSeats(Action<bool,string> check)
    {
        const int w=16,h=32;
        var paint=new uint[w*h];
        bool Front(int x,int y)=>y switch
        {
            0=>x is >=3 and <=12,
            1=>x is >=1 and <=14,
            <5=>true,
            <13=>x is <=2 or >=4 and <=6 or >=9 and <=11 or >=13,
            <25=>true,
            25=>x is >=1 and <=14,
            <31=>x is >=1 and <=4 or >=11 and <=14,
            _=>x is 2 or 3 or 12 or 13
        };
        bool Side(int x,int y)=>y switch
        {
            0=>x is 1 or 2,
            <14=>x<4,
            14=>x<15,
            _=>Front(x,y)
        };
        Structure Fit(int turn,bool flip,Func<int,int,bool> colored,Design design=Design.FurnitureSlatChair)
        {
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                paint[y*w+x]=colored(x,y)?0xff916236:0x69000000;
            var article=FurnitureShape.Make(design,16,turn,w,h,flip,paint)!;
            return article.At(article.Place(0,0)).Mesh!;
        }
        var chair=Fit(0,false,Front);
        var turned=Fit(1,false,Side);
        var flipped=Fit(3,true,Side);
        check(chair.WorldFaces.Any(f=>f.A.Z>=7 && Math.Abs(f.Normal.X)>.2f && Math.Abs(f.Normal.Y)>.2f && f.Normal.Z==0),
            "the oak back has round upright spindles");
        check(chair.NativeContacts && turned.NativeContacts && flipped.NativeContacts &&
            chair.Hit(8,23,out float frontSeat,out var top) && frontSeat==8 && top==System.Numerics.Vector3.UnitZ &&
            turned.Hit(8,23,out float sideSeat,out _) && flipped.Hit(7,23,out float flippedSeat,out _) &&
            sideSeat==frontSeat && flippedSeat==frontSeat,
            "turning or flipping the wooden chair leaves the seat at its measured height");
        check(chair.Comparison.Hit(4,8,out _,out _) && !chair.Comparison.Hit(3,8,out _,out _) &&
              chair.BlocksColumn(4,5,13,13) && !chair.BlocksColumn(3,5,13,13) &&
              !chair.BlocksColumn(8,12,2,2) && chair.BlocksColumn(2,15,.5f,.5f),
            "the slatted back casts individual shadows and the front feet reach through the open bay");
        check(turned.BlocksColumn(1,12,13,13) && !turned.BlocksColumn(14,12,13,13) &&
              flipped.BlocksColumn(14,12,13,13) && !flipped.BlocksColumn(1,12,13,13),
            "the mirrored side moves the actual slat cast and keeps the same seat placement");
        bool ArmSide(int x,int y)=>Side(x,y) || y is >=9 and <=11 && x is >=4 and <=13 ||
            y==12 && x is >=4 and <=12 || y==13 && x is >=10 and <=12;
        var arms=Fit(1,false,ArmSide,Design.FurnitureMahoganyChair);
        check(arms.NativeContacts && arms.Comparison.Hit(8,10,out _,out _) &&
            arms.BlocksColumn(8,6,11.5f,11.5f) && !arms.BlocksColumn(8,6,9,9) &&
            !turned.BlocksColumn(8,6,11.5f,11.5f),
            "the raised mahogany arm casts its own shadow and leaves space beneath it");

    }

    static void Beds(Action<bool,string> check)
    {
        const int width=48,height=64,depth=48;
        const uint wood=0xff273f5au,linen=0xffa1d2e1u,shadow=0xa7080501u;
        uint Paint(int x,int y)
        {
            bool front=x>=width;
            x%=width;
            bool slot=x is 5 or 6 or 7;
            if(y is >=8 and <18 && !front)return y is >=12 and <=16 && slot?0:wood;
            if(y is >=19 and <41)return !front || y>=25?linen:0;
            if(y is >=41 and <58)return y is >=45 and <50 && slot?linen:wood;
            if(y is >=58 and <=62)return x<5 || x>=43?wood:!front && y==59?shadow:0;
            return 0;
        }

        var layout=BedLayout.Stock("(F)2496")!.Value;
        var art=new BedArt(layout,width,Paint);
        var mask=new byte[width*height];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
            if(BedArt.Solid(Paint(x,y)) || BedArt.Solid(Paint(x+width,y)))mask[y*width+x]=1;
        var template=Builder.Make(Design.FurnitureBed,width,height,depth);
        var mesh=Builder.FitBed(art,template,mask);
        check(mesh.NativeContacts && mesh.WorldFaces.All(f=>float.IsFinite(f.Normal.X)) &&
              mesh.Hit(24,33,out var quilt,out var coverNormal) && quilt==layout.Mattress &&
              coverNormal==Vector3.UnitZ && mesh.Hit(24,11,out _,out var headNormal) &&
              headNormal==Vector3.UnitY && mesh.Hit(24,46,out _,out var footNormal) && footNormal==Vector3.UnitY,
            "the native bed has a flat mattress and distinct vertical end boards with finite lighting normals");

        float footZ=height-art.Foot-47.5f,headZ=height-layout.Head-14.5f;
        int footColumn=(int)(depth-art.Foot-.5f),headColumn=(int)(depth-layout.Head-.5f);
        check(!mesh.BlocksColumn(6,footColumn,footZ,footZ) && mesh.BlocksColumn(9,footColumn,footZ,footZ) &&
              !mesh.BlocksColumn(6,headColumn,headZ,headZ) && mesh.BlocksColumn(9,headColumn,headZ,headZ),
            "paint behind the two end-board slits stays behind the real slats for light and shadows");

        var netLayout=BedLayout.Stock("(F)2502")!.Value;
        uint NetInk(int x,int y)=>y<netLayout.HeadRows?x==10 && y==14?wood:0:Paint(x,y);
        var net=Builder.FitBed(new BedArt(netLayout,width,NetInk),template,mask);
        int netColumn=(int)(depth-netLayout.Head-.25f);
        float strand=height-netLayout.Head-14.5f;
        check(net.BlocksColumn(10,netColumn,strand,strand) && !net.BlocksColumn(11,netColumn,strand,strand),
            "a one-pixel Fisher bed strand casts from its first shadow column and leaves the neighboring knot open");

        var platform=Builder.FitBed(new BedArt(BedLayout.Stock("(F)2192")!.Value,width,Paint),template,mask);
        int middle=depth-16;
        check(!mesh.BlocksColumn(24,middle,2,2) &&
              mesh.BlocksColumn(24,middle,layout.Mattress-.5f,layout.Mattress-.5f) &&
              platform.BlocksColumn(24,middle,2,2) && !BedArt.Solid(shadow),
            "the native raised bed clears a low ray, while a solid plinth blocks it and contact paint casts no geometry");

        check(art.Sample(new(24,-18,layout.Mattress),Vector3.UnitZ)==linen &&
              art.Sample(new(9,-art.Foot,footZ),Vector3.UnitY)==wood &&
              art.Sample(new(24,-layout.Head-layout.HeadThickness,headZ),-Vector3.UnitY)==wood &&
              BedLayout.Stock("(F)UnknownBed")==null,
            "bed materials stay on their own surfaces and other bed frames keep the existing fallback");
    }

    static void Aquariums(Action<bool,string> check)
    {
        var layout=AquariumLayout.Stock("(F)2322")!.Value;
        const uint wood=0xff4d2e13,sand=0xff96cef5,glass=0x694c3410;
        uint Art(int x,int y)
        {
            bool front=x>=layout.Width;
            x%=layout.Width;
            if(x<2 || x>=30 || y<13 || y>=41)return wood;
            return !front && y>=29?sand:glass;
        }
        var tank=new AquariumArt(layout,Art);
        int width=tank.Width,depth=tank.Back;
        var mask=new byte[width*AquariumArt.Height];
        for(int i=0;i<mask.Length;i++)if(tank.Painted(i%width,i/width))mask[i]=1;
        var mesh=Builder.FitAquarium(tank,mask);

        check(mesh.NativeContacts && mesh.WorldFaces.Any(f=>!f.CastsShadow && f.Normal==Vector3.UnitY) &&
              mesh.WorldFaces.Any(f=>!f.CastsShadow && f.Normal==Vector3.UnitZ &&
                  f.A.Z==tank.Water && f.B.Z==tank.Water && f.C.Z==tank.Water) &&
              mesh.WorldFaces.Any(f=>f.CastsShadow && f.A.Z==tank.Floor),
            "the aquarium has distinct upright glass, level water and an opaque gravel tray");
        float water=tank.Water-1;
        check(!mesh.BlocksColumn(width/2,depth-tank.Front-1,water,water) &&
              !mesh.BlocksColumn(width/2,depth/2,water,water) &&
              mesh.BlocksColumn(0,depth-tank.Front-1,water,water) &&
              mesh.BlocksColumn(width/2,depth/2,tank.Floor-.25f,tank.Floor-.25f),
            "light crosses the aquarium pane and water while the posts and tray occlude it");

        var modern=AquariumLayout.Stock("(F)2414")!.Value;
        uint Circle(int x,int y)=>Vector2.DistanceSquared(new(x%32+.5f,y+.5f),new(16,27.5f))<100?glass:wood;
        var porthole=new AquariumArt(modern,Circle);
        check(porthole.Window(16,27) && !porthole.Window(5,17) && porthole.Rim(5,17) &&
              AquariumLayout.Stock("(F)UnmeasuredTank")==null,
            "the modern aquarium follows its painted circular opening and retains fallback for other tanks");

        // Overlapping transparent tanks use the same result when the
        // inspector divides the screen into disjoint raster strips.
        const int w=96,h=96;
        var sprites=new[]{
            new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Furniture,26,13,width,48,61,16,Design.FurnitureTank),
            new Sprite(Kind.Furniture,33,20,width,48,68,16,Design.FurnitureTank)
        };
        var owners=new int[w*h];
        var frame=new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>())
            {Reconstruction=Reconstruction.Game};
        for(int i=1;i<sprites.Length;i++)
        {
            var sprite=sprites[i];
            var art=new Cutout(sprite.X+width/2,sprite.Y+48,width,48);
            var source=i==1?tank:new AquariumArt(layout,(x,y)=>Art(x,y)==glass?0x6919344bu:Art(x,y));
            for(int y=0;y<48;y++)
            for(int x=0;x<width;x++)
            {
                if(!source.Painted(x,y))continue;
                art.Paint(sprite.X+x,sprite.Y+y,wood);
                owners[(sprite.Y+y)*w+sprite.X+x]=i;
            }
            frame.World.Aquariums.Add(i,source);
            frame.World.Paint.Add(i,art);
        }
        var scene=new Scene(frame);
        var ground=Survey.Prepare(scene);
        var a=new uint[w*h];var b=new uint[w*h];
        var lens=new OrbitLens(w,h,new(48,53,18),new(w*.5f,h*.5f),1);
        var view=new Orbit(14,20);
        var serial=new Survey(w,h,view,false,a,mesh:ground,lens:lens,calibration:frame.Reconstruction);
        var parallel=new Survey(w,h,view,false,b,mesh:ground,lens:lens,calibration:frame.Reconstruction);
        serial.DrawBands(scene,null,null,1);
        parallel.DrawBands(scene,null,null,4);
        check(a.SequenceEqual(b) && serial.Depth.SequenceEqual(parallel.Depth) &&
              serial.Depth.Count(float.IsFinite)>250,
            "overlapping aquarium panes keep the same color and depth in serial and strip rendering");
    }

    static void Upholstery(Action<bool,string> check)
    {
        const uint cloth=0xff574261,wood=0xff341e23,shadow=0x69000000;
        UpholsteryArt Art(UpholsteryLayout layout,int turn,bool open=false)
        {
            uint Native(int u,int y)
            {
                bool side=u>=layout.Width && u<layout.Width+32;
                int width=side?32:layout.Width,height=side?layout.Width:32;
                int x=u-(side?layout.Width:u>=layout.Width+32?layout.Width+32:0);
                if(y>=height)return 0;
                if(y>=height-3)return x is >=5 and <9 || x>=width-9 && x<width-5?wood:shadow;
                if(side && y<6 && x>=12 || !side && y<2 && (x<8 || x>=width-8))return 0;
                if(open && x is >=21 and <26 && y is >=6 and <10)return 0;
                return cloth;
            }
            return new UpholsteryArt(layout,turn,Native);
        }

        var layout=UpholsteryLayout.Stock("(F)416")!.Value;
        var source=Art(layout,0);
        var shape=FurnitureShape.Cushions(source,16)!;
        var proxy=shape.At(shape.Place(0,0));
        var mesh=proxy.Mesh!;
        var flipped=FurnitureShape.Cushions(Art(layout,3),32)!;
        check(mesh.NativeContacts && flipped.NativeContacts &&
              mesh.Comparison.Hit(21,21,out float seat,out var seatNormal) && seat==9 && seatNormal==Vector3.UnitZ &&
              flipped.Height(14,22)==seat && flipped.Normal(14,22)==seatNormal,
            "the couch cushion retains a level seat and the same height in the side view");
        check(mesh.WorldFaces.Any(f=>Math.Abs(f.Normal.Y)>.15f && f.Normal.Z>.15f) &&
              mesh.WorldFaces.Any(f=>f.Normal.Equals(Vector3.UnitY)) &&
              mesh.WorldFaces.Any(f=>f.Normal.Equals(Vector3.UnitX)),
            "the couch keeps planar faces and a physical bevel through the padded rim");

        var couch=shape.Place(0,0);
        var camera=Reconstruction.Game;
        Vector3 Cloth(int row)=>camera.Normal(couch.ShadingNormal(21,row,camera,couch.LocalNormal(21,row)));
        var rows=Enumerable.Range(4,12).ToArray();
        var shade=Cloth(rows[0]);
        check(shade.Y>.35f && shade.Z>.35f && rows.All(row=>Vector3.Dot(Cloth(row),shade)>.999f) &&
              rows.Any(row=>couch.LocalNormal(21,row)==Vector3.UnitY) &&
              rows.Any(row=>couch.LocalNormal(21,row)==Vector3.UnitZ),
            "the sloping backrest receives one continuous lighting direction over its physical stair steps");
        check(Cloth(21)==Vector3.UnitZ && source.CushionNormal(4,8,Vector3.UnitY)==Vector3.UnitY &&
              flipped.Upholstery!.CushionNormal(16,12,Vector3.UnitZ)==Vector3.UnitZ,
            "the fabric lighting slope leaves level seats, arms and turned cushions intact");

        var middle=-(source.Depth+source.Toe)*.5f;
        var across=new Vector3(source.Width+6,0,0);
        check(!shape.Blocks(new(-3,middle,.75f),across) && shape.Blocks(new(-3,middle,5),across) &&
              !mesh.Comparison.Hit(20,31,out _,out _),
            "the couch volume clears the light ray under its base and leaves the floor tint unowned");

        var frame=Art(UpholsteryLayout.Stock("(F)536")!.Value,0,true);
        var woodShape=FurnitureShape.Cushions(frame,16)!;
        var woodMesh=woodShape.At(woodShape.Place(0,0)).Mesh!.Comparison;
        check(!woodMesh.Hit(23,8,out _,out _) && woodMesh.Hit(19,8,out _,out _) &&
              UpholsteryLayout.Stock("(F)OtherCouch")==null,
            "a cut-out in the wooden couch remains open and unknown furniture keeps its usual fit");
    }

    static void Dressers(Action<bool,string> check)
    {
        const uint front=0xff534080,back=0xff33405a,side=0xff196182,handle=0xff467caf;
        const uint shadow=0x69000000;
        uint Stock(int u,int y)
        {
            bool quarter=u>=32 && u<48;
            int h=quarter?48:32,w=quarter?16:32;
            int x=u-(quarter?32:u>=48?48:0);
            if(y<4 || y>=h)return 0;
            if(y>=h-2 && x>=4 && x<w-4)return shadow;
            if(u<32 && y==16 && x is >=14 and <18)return handle;
            return quarter?side:u>=48?back:front;
        }
        var layout=DresserLayout.Stock("(F)704")!.Value;
        var poses=new Structure[4];
        for(int i=0;i<poses.Length;i++)
        {
            var art=new DresserArt(layout,i,Stock);
            int w=art.Width,h=art.Height;
            int Offset(int x)=>DresserLayout.Offset(i)+(i==3?w-1-x:x);
            var mask=Enumerable.Range(0,w*h).Select(k=>
                DresserArt.Solid(Stock(Offset(k%w),k/w))?(byte)1:(byte)0).ToArray();
            poses[i]=Builder.FitDresser(art,mask);
        }
        check(poses.All(mesh=>mesh.NativeContacts &&
                  mesh.Comparison.Hit(mesh.Width/2,8,out var z,out var n) && z==21 && n==Vector3.UnitZ &&
                  !mesh.Comparison.Hit(mesh.Width/2,mesh.Height-1,out _,out _)),
            "each dresser rotation retains the same planar cap height and excludes the painted floor tint");
        var face=poses[0];
        check(face.Comparison.Hit(8,16,out var inset,out var drawerNormal) && drawerNormal==Vector3.UnitY &&
              face.Comparison.Hit(15,16,out var pull,out var pullNormal) && pullNormal==Vector3.UnitY && pull>inset+1,
            "dresser pull sits on the painted span ahead of the recessed drawer face");
        check(poses.All(mesh=>!mesh.BlocksColumn(mesh.Width/2,mesh.Depth/2,1,1) &&
            mesh.BlocksColumn(mesh.Width/2,mesh.Depth/2,5,5)),
            "dresser feet preserve low clearance while the cabinet casts across its body");
        var source=new DresserArt(layout,0,Stock);
        check(source.Sample(new(16,0,15.5f),Vector3.UnitY)==handle &&
              source.Sample(new(16,-face.Depth,15.5f),-Vector3.UnitY)==back &&
              DresserLayout.Stock("(F)UnknownDresser")==null,
            "turned dressers use the painted back instead of copying their drawer fronts");
    }

    static void Bookcases(Action<bool,string> check)
    {
        const uint wood=0xff4e6082,lining=0xff241a31,book=0xff2e9c74,shadow=0x69000000;
        const int width=32,depth=16;
        Structure Fit(BookcaseLayout layout,Func<int,int,uint> paint,out BookcaseArt art)
        {
            art=new BookcaseArt(layout,paint);
            var mask=Enumerable.Range(0,layout.Width*layout.Height).Select(i=>
                BookcaseArt.Solid(paint(i%layout.Width,i/layout.Width))?(byte)1:(byte)0).ToArray();
            return Builder.FitBookcase(art,
                Builder.Make(Design.FurnitureCabinet,layout.Width,layout.Height,depth),mask);
        }

        uint Cabinet(int x,int y)
        {
            if(y==31)return shadow;
            return y is >=10 and <17 && x is >=4 and <28
                ?x is >=12 and <17 && y>=12?book:lining:wood;
        }
        var cabinet=Fit(BookcaseLayout.Stock("(F)ShortBookcase")!.Value,Cabinet,out var art);
        float inBay=32-art.Front-13.5f,ledge=32-art.Front-18.5f;
        int edge=depth-art.Front-1,behind=depth-art.Back;
        check(cabinet.NativeContacts &&
              !cabinet.BlocksColumn(15,edge,inBay,inBay) &&
              cabinet.BlocksColumn(15,edge-1,inBay-1,inBay-1) &&
              cabinet.BlocksColumn(9,behind,inBay,inBay) &&
              cabinet.BlocksColumn(15,edge,ledge,ledge),
            "the fitted bookcase casts from the shelf edge, recessed book spines and rear lining");
        check(cabinet.Comparison.Hit(12,1,out float top,out var cap) && top==24 && cap==Vector3.UnitZ &&
              cabinet.Comparison.Hit(1,18,out _,out var stile) && stile==Vector3.UnitY &&
              !cabinet.Comparison.Hit(12,31,out _,out _) && BookcaseLayout.Stock("(F)CustomBookcase")==null,
            "bookcase cap and face have different axes and the floor tint has no solid");

        uint Artist(int x,int y)=>x is >=12 and <20 && y is >=14 and <21?0:y==47?shadow:wood;
        var open=Fit(BookcaseLayout.Stock("(F)1283")!.Value,Artist,out _);
        check(!open.Comparison.Hit(15,16,out _,out _) &&
              open.Comparison.Hit(10,16,out _,out _) &&
              !open.BlocksColumn(15,14,30,30) && open.BlocksColumn(10,14,30,30),
            "a native transparent bookcase bay keeps its open sightline and casts along its wood border");

        uint GableInk(int x,int row)=>row<Math.Max(0,14-Math.Min(x,width-1-x)) || row==47?0:wood;
        var gable=Fit(BookcaseLayout.Stock("(F)1287")!.Value,GableInk,out _);
        check(gable.Comparison.Hit(4,12,out _,out var slope) && slope.X<-.6f && slope.Z>.6f &&
              gable.Comparison.Hit(27,12,out _,out var otherSlope) && otherSlope.X>.6f && otherSlope.Z>.6f &&
              !gable.Comparison.Hit(4,9,out _,out _),
            "the modern bookcase gable meets the native silhouette with two physical slopes");
    }

    static void CurvedTables(Action<bool,string> check)
    {
        const int w=32,h=32;
        int[] far={2,1,0,0,0,0};
        int[] trim={26,27,28,28,28,28};
        var pixels=new uint[w*h];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int side=Math.Min(5,Math.Min(x,w-1-x));
            bool top=y>=far[side] && y<=trim[side];
            bool leg=y>=29 && x is >=3 and <=5 or >=26 and <=28;
            pixels[y*w+x]=top || leg?0xff87614b:0x69000000;
        }
        var prop=FurnitureShape.Make(Design.FurnitureMahoganyTeaTable,32,0,w,h,false,pixels)!;
        var table=prop.At(prop.Place(0,0)).Mesh!;
        check(table.NativeContacts && table.Comparison.Hit(0,19,out float edge,out var edgeNormal) &&
            table.Comparison.Hit(16,25,out float middle,out var topNormal) &&
            edge==6 && middle==edge && edgeNormal==System.Numerics.Vector3.UnitZ && topNormal==edgeNormal &&
            table.Comparison.Hit(16,27,out _,out var frontNormal) && frontNormal==System.Numerics.Vector3.UnitY,
            "a rounded tea table retains one level top and a vertical center apron");
        check(table.Comparison.Hit(0,26,out float skirt,out _) && skirt>=3 &&
            table.Underside(0,24)==3 && !table.BlocksColumn(0,24,1,1) &&
            table.BlocksColumn(4,31,.5f,.5f) && !table.BlocksColumn(16,24,1,1),
            "the curved skirt edge stays clear of the floor while the true foot casts a ground shadow");
    }

    static void NativeTables(Action<bool,string> check)
    {
        Structure Fit(Design design,int w,int h,int d,int turn,int apron,int left,bool live)
        {
            // Representative native silhouette: a rectangular slab with
            // a 1px cut rear corner and two opaque four-texel front legs.
            bool InSprite(int x,int y)
            {
                if(y==0)return x>0 && x<w-1;
                if(y<h-apron)return true;
                int band=design==Design.FurnitureDiningTable && (h-1-y is 0 or 1 or 5 or 6 or 7)?1:0;
                return x>=left-band && x<left+4+band || x>=w-left-4-band && x<w-left+band;
            }
            var pixels=new uint[w*h];
            var art=new Cutout(w/2,h,w,h);
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                pixels[y*w+x]=InSprite(x,y)?0xff815d40u:0x69000000u;
                if(InSprite(x,y))art.Paint(x,y,pixels[y*w+x]);
            }
            if(live)
            {
                var prop=FurnitureShape.Make(design,d,turn,w,h,false,pixels)!;
                return prop.At(prop.Place(0,0)).Mesh!;
            }
            var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
                new[]{new Sprite(Kind.Furniture,0,0,w,h,Depth:d,Design:design,Turn:turn)},
                Array.Empty<System.Numerics.Vector2>());
            var proxy=Proxy.Build(frame.Sprites);
            frame.World.Paint.Add(0,art);
            SpriteSkin.Fit(frame,proxy);
            return proxy[0].Mesh!;
        }
        var coffee=Fit(Design.FurnitureCoffeeTable,32,21,16,0,4,1,true);
        var turned=Fit(Design.FurnitureCoffeeTable,16,39,32,1,4,1,true);
        var dining=Fit(Design.FurnitureDiningTable,80,44,32,0,10,3,true);
        var turnedDining=Fit(Design.FurnitureDiningTable,31,76,64,1,10,3,true);
        check(coffee.NativeContacts && turned.NativeContacts && dining.NativeContacts && turnedDining.NativeContacts &&
            coffee.Column(16,8)==8 && turned.Column(8,16)==8 &&
            dining.Column(40,16)==14 && turnedDining.Column(15,32)==14,
            "turning the measured coffee or dining table preserves the calibrated slab height");
        var tabletop=Fit(Design.FurniturePlankTable,32,39,32,0,8,2,false);
        var moved=Fit(Design.FurniturePlankTable,32,39,32,0,8,2,true);
        check(Enumerable.Range(0,27).All(y=>tabletop.Hit(13,y,out var z,out var n) && z==12 && n.Z==1) &&
              Builder.FixedTableRise(Design.FurniturePlankTable)==12,"oak stays level through the entire top and in the clipped fallback");
        check(tabletop.WorldFaces.SequenceEqual(moved.WorldFaces) && tabletop.Hit(16,26,out float surface,out var up) &&
              surface==12 && up==System.Numerics.Vector3.UnitZ &&
              tabletop.Hit(16,28,out _,out var front) && front==System.Numerics.Vector3.UnitY &&
              !tabletop.Hit(16,37,out _,out _),
            "native tabletop, apron and translucent contact shadow get separate contacts in both furniture paths");
        check(tabletop.BlocksColumn(4,31,1,1) && tabletop.BlocksColumn(4,7,1,1) &&
              !tabletop.BlocksColumn(16,31,2,2) && tabletop.BlocksColumn(16,31,9,9) &&
              !tabletop.BlocksColumn(16,19,9,9) && tabletop.BlocksColumn(16,19,11.5f,11.5f),
            "the same shadow mesh contains four feet and the apron but leaves an open bay below the top");
        var solid=dining.Comparison;
        check(!solid.Hit(0,0,out _,out _) && solid.Hit(1,0,out _,out _) &&
              solid.Hit(2,37,out _,out _) && !solid.Hit(2,35,out _,out _) &&
              solid.Hit(2,43,out _,out _) && !solid.Hit(2,41,out _,out _),
            "the rear top bevel and carved leg bands project to their own native pixels");
    }
}
