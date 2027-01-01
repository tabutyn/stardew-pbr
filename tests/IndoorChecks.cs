using System.Numerics;

namespace StardewPBR;

internal static class IndoorChecks
{
    static void FarmhouseWindow(Action<bool,string> check)
    {
        const int w=192,h=192,x=53,y=33;
        var span=new IndoorWall.Span(16,16,176,64);
        var window=new Sprite(Kind.Furniture,49,20,15,24,Design:Design.FurniturePanel);
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Ground,0,0,0,0),window,
            new Sprite(Kind.Prop,48,0,16,16)};
        var owners=new int[w*h];
        for(int row=16;row<64;row++)
        for(int col=16;col<176;col++)owners[row*w+col]=1;
        var paint=new Cutout(56,44,15,24);
        for(int row=20;row<44;row++)
        for(int col=49;col<64;col++)
        {
            paint.Paint(col,row);
            owners[row*w+col]=2;
        }
        for(int row=0;row<16;row++)
        for(int col=48;col<64;col++)owners[row*w+col]=3;
        var world=new WorldGeometry();
        // Keep the fixture and trim owners, add the three source rows
        // independently so the mounting check crosses real tile seams.
        var panels=sprites.ToList();
        for(int ty=1;ty<=3;ty++)
        for(int tx=1;tx<=10;tx++)
        {
            int id=panels.Count;
            world.RoomParts[id]=new(RoomSprite.Get(new("walls_and_floors",16,16)),tx,ty,"Back",span);
            panels.Add(new(Kind.Prop,tx*16,ty*16,16,16,Design:Design.RoomWall,Level:16*(3-ty)));
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                int n=(ty*16+j)*w+tx*16+i;
                if(owners[n]==1)owners[n]=id;
            }
        }
        sprites=panels.ToArray();
        world.RoomTrim[3]=new(48,true);
        world.RoomParts[3]=new(RoomSprite.Get(new("towninterior",32,10)),3,0,"Front",Trim:world.RoomTrim[3]);
        world.WallMounts[2]=span;
        world.Paint[2]=paint;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>()){
            Indoors=true,World=world,Reconstruction=Reconstruction.Game
        });
        var contact=scene.Pick(x,y);
        check(contact.Owner==2 && contact.Point.Y>span.Bottom && contact.Normal.Y>.9f &&
            MathF.Abs(contact.Screen.Y-y-.5f)<.001f,
            "the Metal Window's painted position is unchanged and its surface faces the room in front of the wallpaper");
        bool visible=true;
        for(int row=(int)MathF.Ceiling(contact.Point.Y);row<span.Bottom+24;row++)
            visible &= !scene.Blocks(row*w+x,contact.Point.Z,2);
        check(visible,"the rear wall leaves a direct room-side light path to the farmhouse window");

        var rim=scene.Pick(x,8);
        var target=scene.LanternTarget(rim);
        check(rim.Normal==Vector3.UnitZ && rim.Light.Z>48 && target==rim.Light &&
            target.Y==rim.Point.Y && scene.LanternFits(target,LanternMotion.Radius),
            "aiming at the rear wall cap keeps the lantern above the hit on the continuous wall top");
    }

    static void OpenWalls(Action<bool,string> check)
    {
        const int w=160,h=160;
        var sprites=new[]{
            new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Ground,0,0,0,0),
            new Sprite(Kind.Furniture,48,16,16,32,Design:Design.FurniturePanel),
            new Sprite(Kind.Prop,48,0,16,16),
            new Sprite(Kind.Prop,48,112,16,16)
        };
        var world=new WorldGeometry();
        world.RoomTrim[3]=new(48,true);
        world.RoomTrim[4]=new(48,false,Strip:new(0,8,16,South:8));
        world.RoomParts[3]=new(RoomSprite.Get(new("towninterior",32,10)),3,0,"Front",Trim:world.RoomTrim[3]);
        world.RoomParts[4]=new(RoomSprite.Get(new("towninterior",32,163)),3,7,"Front",Trim:world.RoomTrim[4]);
        var courses=sprites.ToList();
        for(int y=1;y<=3;y++)
        {
            var row=new RoomPiece(RoomSprite.Get(new("walls_and_floors",16,16)),3,y,"Back",new(16,16,144,64));
            world.RoomParts[courses.Count]=row;
            courses.Add(new(Kind.Prop,48,16*y,16,16,Design:Design.RoomWall,Level:row.Level));
        }
        sprites=courses.ToArray();
        world.WallMounts[2]=new(16,16,144,64);
        var paint=new Cutout(56,48,16,32);
        world.Paint[2]=paint;
        bool Glass(int x,int y)=>x>=2 && x<14 && y>=4 && y<26 && y!=16;
        world.Fixtures[2]=new(FixtureLayout.Stock("(F)1614")!.Value,(_,_)=>0xffffffff,false,Glass);
        var front=new Vector4[WindowLight.Stride];
        front[0]=new(48,128,48,0);
        var owners=new int[w*h];
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
        {
            paint.Paint(x+48,y+16,0xffffffff);
            owners[(y+16)*w+x+48]=2;
            if(Glass(x,y))front[1+y*16+x]=Vector4.One;
        }
        world.FrontGlass=new(front);
        world.RoomLinings=new Dictionary<(string,int),uint[]>{
            [("towninterior",48)]=Enumerable.Repeat(0xff336699u,16*48).ToArray()};
        var room=new Scene(new Frame(w,h,new byte[w*h*3],owners,sprites,Array.Empty<Vector2>())
            {Indoors=true,World=world});
        var back=new MeshBuilder();
        back.Quad(new(48,128,0),new(64,128,0),new(64,128,16),new(48,128,16));
        var model=new[]{new ModelInstance(back.Finish(),default,4)};
        var probes=new ProbeSolids(ProbeLattice.Create(room,model),model,room,new(0,0,w,h));
        check(Enumerable.Range(0,probes.FixedCount).Count(i=>probes.PaintData[4*i+3].Y==4 &&
            probes.PaintData[4*i+1]==new Vector4(.6f,.4f,.2f,0))==256,
            "the hidden wall returns its own room lining to every probe even with a black camera image");
        check(room.FrontOpen && room.RearOpen,"the transmission mask opens the structural wall, trim and furniture together");
        check(new[]{3,4}.All(id=>room.Proxies[id].Mesh!.WorldFaces.Count(f=>f.CastsShadow && f.Normal.Z>.99f)==2),
            "window cuts retain the rear and front trim tops above the pane and crossbar");
        check(room.WallHeight==48 && room.CeilingHeight==72 && room.PanelHeight==66,
            "the wall caps, isolated lamp and ceiling have separate elevations");
        var tall=new Scene(room.Frame with {World=new WorldGeometry {WallRise=64,CeilingRooms=new[]{new CeilingRoom(new(80,80),new(160,160))}}});
        check(tall.CeilingHeight==88 && tall.FixedLights.Where(l=>l.Ceiling).All(l=>l.Point.Z==82) &&
            ProbeLattice.Create(tall,tall.World.Landscape.Value).Span.Z==88,
            "a higher course outside the crop raises the panel and probe ceiling together");
        var chart=FrontWallChart.Read(room);
        check(chart.Rows==12 && chart.Width==40 && chart.Samples.Sum(s=>s.W)*16==16*48-12*21 &&
            chart.Samples.Where(s=>s.W>0).All(s=>s.Y==128) && chart.Samples.Any(s=>s.W is >0 and <1),
            "the cutaway bounce chart preserves every solid texel, including the narrow window bar");
        foreach(bool south in new[]{false,true})
        {
            var casters=room.World.Landscape.Value.Where(m=>south?m.Owner==4:m.Owner is 2 or 3 or >=5).ToArray();
            var dir=south?Vector3.UnitY:-Vector3.UnitY;
            var shadow=DepthField.Sun(default,casters,dir);
            shadow.Software(casters);
            bool match=true;
            for(int v=0;v<32;v++)
            for(int u=0;u<16;u++)
                match&=shadow.Blocks(new(48.5f+u,96,47.5f-v))!=Glass(u,v);
            check(match,$"bare triangles transmit both panes and block the crossbar without a discard shader, south={south}");
        }

        var center=new Vector2(120,48);
        var light=new CeilingLamp {Power=125,Tint=CeilingTint.Custom,Red=93,Green=213,Blue=27};
        var layouts=Enum.GetValues<CeilingShape>().Select(shape=>CeilingPanel.Samples(center,light with {Shape=shape}).ToArray()).ToArray();
        check(layouts.All(set=>set.Length==1 && set.All(e=>e.Ceiling && e.Point.Z==room.PanelHeight) &&
                  Vector3.Distance(set.Aggregate(Vector3.Zero,(sum,e)=>sum+e.Color),light.Color*1.25f)<1e-5f) &&
              layouts.All(set=>new Vector2(set[0].Point.X,set[0].Point.Y)==center) &&
              Enum.GetValues<CeilingShape>().Select(s=>new MountedPanel(center,24,1).Mask(s).Sum()).Distinct().Count()==layouts.Length &&
              !CeilingPanel.Samples(center,light with {Power=0}).Any(),
              "four distinct ceiling footprints conserve RGB power and power zero removes every source");
        var library=new RoomLightStore(Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json"));
        try
        {
            check(!library.Refresh() && !library.Place("Maps/FarmHouse1",default).Any() &&
                !room.FixedLights.Any(p=>p.Ceiling),"room detection never inserts a ceiling fixture");
            File.WriteAllText(library.FilePath,"{\"farmhouse1\":[{\"x\":120,\"y\":80,\"size\":36}]}");
            var applied=library.Refresh();
            var source=library.Place("Maps\\FarmHouse1.xnb",new(16,32)).Single();
            var authored=source.Place(light with {Grid=3,Size=96}).Single();
            check(applied && !library.Refresh(true) && library.Place("FarmHouse",default).Length==0 &&
                authored==new MountedPanel(new(104,48),36,1),
                "a saved center follows the map origin and upgrade, independent of an old automatic grid");
            File.WriteAllText(library.FilePath,"{\"farmhouse1\":[{\"size\":-4}]}");
            bool rejected=false;
            try{library.Refresh(true);}catch(InvalidDataException){rejected=true;}
            check(rejected && library.Place("farmhouse1",new(16,32)).Single()==source,
                "a malformed light edit preserves the last usable layout");
            File.Delete(library.FilePath);
            check(library.Refresh() && library.Layouts.Count==0,"removing a light library clears active fixtures");
        }
        finally{File.Delete(library.FilePath);}

        var floorTiles=(from y in Enumerable.Range(0,10) from x in Enumerable.Range(0,12)
                        where y>=4 || x<3 select (X:x,Y:y)).ToHashSet();
        var mount=CeilingPanel.Rooms(floorTiles,true).Single();
        foreach(int n in new[]{1,2,3})
        {
            var setting=light with {Grid=n,Size=96};
            var panels=mount.Place(setting).ToArray();
            var sockets=panels.SelectMany(p=>CeilingPanel.Samples(p,setting,CeilingPanel.Height)).ToArray();
            check(panels.Length==n*n && panels.Select(p=>p.Center.X).Distinct().Count()==n &&
                panels.Select(p=>p.Center.Y).Distinct().Count()==n && sockets.Length==n*n &&
                sockets.All(s=>floorTiles.Contains(((int)s.Point.X/16,(int)s.Point.Y/16))) &&
                Vector3.Distance(sockets.Aggregate(Vector3.Zero,(sum,e)=>sum+e.Color),light.Color*1.25f)<1e-5f &&
                panels.All(a=>panels.All(b=>a==b || Vector2.Distance(a.Center,b.Center)>=a.Size+3)),
                $"{n} by {n} isolated panels stay separated, avoid the missing corner and share one room budget");
        }
        var bedroom=new CeilingRoom(new(96,120),new(160,144));
        var array=bedroom.Place(new CeilingLamp {Grid=3,Size=96}).ToArray();
        check(array.All(p=>p.Center.Y-p.Size*.5f>=CeilingPanel.Height && p.Center.Y+p.Size*.5f<=176) &&
              array.Max(p=>p.Center.Y)-array.Min(p=>p.Center.Y)>70,
              "a large three-by-three ceiling array clears wall trim while spanning the starter room");
        var reference=new MountedPanel(new(64,64),24,1);
        float total=reference.Density(light,1)*24*24;
        check(reference.Density(light,1)*.16f is >.929f and <.931f && Enum.GetValues<CeilingShape>().All(shape=>
            new[]{4,17,24,96}.All(d=>{
                var small=reference with {Size=d,Share=1f/9};
                return Math.Abs(9*small.Density(light with {Shape=shape},1)*small.Mask(shape).Sum()-total)<.01f;
            })), "emitter surface radiance is referenced to direct irradiance and integrates to the same power for thin or split panels");
        var block=new MeshBuilder();
        block.Quad(new(0,16,0),new(32,16,0),new(32,16,16),new(0,16,16));
        var land=new OutsideGround(8,8,new(0,0,1f/32,1f/32),Enumerable.Repeat(Vector4.One,64).ToArray())
            {Casters=new[]{new ModelInstance(block.Finish(),default)},Scenery=Enumerable.Repeat(Vector4.One,64).ToArray()};
        var morning=Sky.Interior with {WindowGround=Vector3.One,Direction=Vector3.Normalize(new(0,1,1))};
        var east=land.Illuminate(morning,default,true);
        var west=land.Illuminate(morning with {Direction=Vector3.Normalize(new(0,-1,1))},default,true);
        check(east.Texels[19].W==0 && east.Texels[43].W==1 && west.Texels[19].W==1 && west.Texels[43].W==0 &&
            land.Illuminate(morning,default,false).Texels[19].W==1,
            "the roof shades the yard on the side opposite the sun and releases it when shadows are disabled");
        var sky=morning with {WindowSky=new(.2f,.3f,.4f)};
        check(LightImages.YardPixel(east,19,sky,LightImage.Texture)==new Vector4(1,1,1,0) &&
            LightImages.YardPixel(east,19,sky,LightImage.Shadow)==default &&
            LightImages.YardPixel(east,19,sky,LightImage.Yard)==new Vector4(.96f*sky.WindowSky,0) &&
            LightImages.YardPixel(east,43,sky,LightImage.Yard)==new Vector4(.96f*(sky.WindowSky+sky.WindowGround),1),
            "the ground inspector distinguishes map pigment, roof visibility, and sky in shade");
        var sample=new Vector4(.3f,.18f,.11f,.6f);
        check(Vector4.Distance(SurfaceRadiometry.SrgbArt(SurfaceRadiometry.LinearArt(sample)),sample)<1e-6f &&
            SurfaceRadiometry.SrgbArt(new Vector4(.5f,.5f,.5f,1)).X is >.735f and <.736f,
            "seasonal yard mip averages linear energy through translucent borders before sRGB encoding");
        check(east.View(new(14,10,19),Vector3.UnitY,sky,14) is { } shaded &&
            east.View(new(14,22,19),Vector3.UnitY,sky,14) is { } sunny &&
            Vector3.Distance(shaded,255*SurfaceRadiometry.Camera(.96f*sky.WindowSky,0))<.001f &&
            Vector3.Distance(sunny,255*SurfaceRadiometry.Camera(.96f*(sky.WindowSky+sky.WindowGround),0))<.001f,
            "the view through the rear window applies the same yard illumination and camera response in sun and shade");
    }

    static void FurnitureSupport(Action<bool,string> check)
    {
        const int size=96;
        // Put the front of a low table on a raised tile. Its display sits
        // across the boundary in screen space, where an independent floor
        // query would put the bottle back at ground level.
        var tiles=new TileInfo[36];
        tiles[3*6+3]=new(false,SurfaceZ:24,Walkable:true);
        var tableShape=FurnitureShape.Make(Design.FurnitureModernTeaTable,32,0,32,32,false,
            Enumerable.Repeat(0xff584787u,32*32).ToArray())!;
        var table=tableShape.Place(32,32,support:(48,64));
        float rise=TabletopPlacement.Surface(table,48,48);
        var seat=TabletopPlacement.At(192,192,false,0,0,rise);
        var bottle=PropShape.Make(Kind.Prop,Enumerable.Repeat(0xff584787u,256).ToArray(),false,
            forage:ForageArt.Item("(O)348"))!;
        var display=TabletopPlacement.Seat(bottle,table,seat,16);
        var ground=bottle.Place(seat.Left,seat.Top);
        var floor=new Sprite(Kind.Ground,0,0,size,size);
        var frame=new Frame(size,size,new byte[size*size*3],new int[size*size],new[]{floor},
            Array.Empty<Vector2>(),Tiles:tiles);
        var live=new Scene(frame);
        check(MathF.Abs(rise-5)<.001f && display.SupportAnchor==table.SupportAnchor &&
            live.ActorSupport(display)==24 && live.ActorSupport(ground)==0 &&
            display.Left==ground.Left && display.Y==ground.Y,
            "the table owns the elevation of its display across a terrain boundary");

        var world=new WorldGeometry();
        var owners=new int[size*size];
        var sprites=new[]{floor,TabletopPlacement.Frozen(table).Art,TabletopPlacement.Frozen(display).Art};
        foreach(var (id,body) in new[]{(1,table),(2,display)})
        {
            world.Paint[id]=body;
            foreach(var (left,right,z) in body.Rows())
                Array.Fill(owners,id,(body.Y-1-z)*size+left,right-left);
        }
        var frozen=new Scene(frame with {Owner=owners,Sprites=sprites,World=world});
        var item=frozen.Proxies[2];
        check(ReferenceEquals(item.Mesh,bottle.At(display).Mesh) &&
            ReferenceEquals(frozen.Proxies[1].Mesh,tableShape.At(table).Mesh) &&
            frozen.Support(item)==29 && frozen.Support(frozen.Proxies[1])==24,
            "a frozen room reuses the live solids and their common support for shadow rays");
        int sample=Array.IndexOf(owners,2),x=sample%size,y=sample/size;
        var picked=frozen.Pick(x,y);
        check(picked.Owner==2 && MathF.Abs(picked.Point.Z-display.LocalHeight(x,y)-24)<.001f &&
            MathF.Abs(picked.Screen.Y-y-.5f)<.001f,
            "the displayed item has identical F9 and live contacts at its native screen position");
    }

    static void Cutaway(Action<bool,string> check)
    {
        const int w=192,h=192;
        const uint pink=0xffff00ff,wood=0xff995522;
        var room=new IndoorWall.Span(16,16,176,64);
        var sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Prop,64,144,16,16),
            new Sprite(Kind.Prop,48,160,16,16),new Sprite(Kind.Furniture,100,20,0,0),
            new Sprite(Kind.Prop,0,96,16,16)};
        var world=new WorldGeometry {OrbitMatte=new bool[w*h]};
        world.RoomTrim[1]=IndoorWall.ForTile(163,144,room);
        world.RoomTrim[2]=IndoorWall.ForTile(165,160,room);
        world.RoomTrim[4]=IndoorWall.ForTile(64,96,room);
        foreach(var (id,tile) in new[]{(1,163),(2,165),(4,64)})
            world.RoomParts[id]=new(RoomSprite.Get(new("towninterior",32,tile)),
                sprites[id].X/16,sprites[id].Y/16,"Front",Trim:world.RoomTrim[id]);
        var owners=new int[w*h];
        void Fill(int id)
        {
            var s=sprites[id];
            var paint=new Cutout(s.X+s.Width/2,s.Y+s.Height,s.Width,s.Height);
            for(int y=s.Y;y<s.Y+s.Height;y++)
            for(int x=s.X;x<s.X+s.Width;x++)
            {
                owners[y*w+x]=id;
                paint.Paint(x,y,wood);
            }
            world.Paint[id]=paint;
        }
        Fill(1);Fill(2);Fill(4);
        const int ghost=22*w+102,follow=120*w+102;
        owners[ghost]=owners[follow]=3;
        world.OrbitMatte![ghost]=true;
        var rgb=new byte[w*h*3];
        rgb[ghost*3]=rgb[ghost*3+2]=rgb[follow*3]=rgb[follow*3+2]=255;
        var underlay=new uint[w*h];
        underlay[follow]=wood;
        var scene=new Scene(new Frame(w,h,rgb,owners,sprites,Array.Empty<Vector2>(),
            Tiles:new TileInfo[(w/16)*(h/16)],Underlay:underlay){World=world,Indoors=true,Reconstruction=Reconstruction.Game});
        check(!scene.Proxies[1].Mesh!.Hit(6,7,out _,out _),"the transparent top half of the threshold stays open");
        var hit=scene.Pick(70,152);
        var target=scene.LanternTarget(hit);
        var sill=scene.Pick(56,168);
        check(sill.Point.Z==hit.Point.Z && hit.Point.Z==48 && scene.Blocks(174*w+56,20,-1) &&
            !scene.Blocks(157*w+56,0,-1) && scene.FootSupport(56,157)==0,
            "the outer sill below the doorway has the same wall height and leaves the doorway floor open");
        check(scene.Blocks(102*w+1,20,-1) && !scene.Blocks(102*w+8,20,-1),
            "the side cap has a continuous thin wall on the outside edge");
        var floor=new Vector3(70,153,0);
        var lighting=new Lighting(scene);
        check(target.Y==hit.Screen.Y && target.Z>48 && scene.LanternFits(target,LanternMotion.Radius) &&
            lighting.Visibility(0,floor.X,floor.Y,floor.Z,target-floor,0)==1 &&
            !scene.Blocks(153*w+70,0,-1) && scene.FootSupport(70,153)==0,
            "the lantern stays in free air at the front cap and reaches the low floor under the cutaway");
        var pixels=new uint[w*h];
        var camera=new Survey(w,h,new Orbit(0,30),false,pixels,
            lens:new OrbitLens(w,h,Vector3.Zero,Vector2.Zero),paint:true,calibration:Reconstruction.Game);
        camera.Draw(scene);
        check(!float.IsFinite(camera.Depth[ghost]) && pixels[ghost]!=pink &&
            OrbitArt.Sample(scene,-1,null,follow%w,follow/w)==wood,
            "the viewer does not copy a flattened furniture stencil onto the backdrop or floor");
    }

    static void StoneMantel(Action<bool,string> check)
    {
        var mesh=Builder.Make(Design.StoneFireplace,32,78,16);
        float shelf=mesh.Column(16,15);
        check(shelf is >38 and <46 && mesh.Column(16,1)>60 &&
            mesh.Column(1,1)<mesh.Column(16,1) &&
            mesh.WorldFaces.Any(f=>f.Normal.Z<-.99f && f.A.Z>36 && f.A.Z<shelf && f.A.Y==0),
            "the stone fireplace has an overhanging mantel and a narrower chimney");
        var room=new Scene(new Frame(96,96,new byte[96*96*3],new int[96*96],
            new[]{new Sprite(Kind.Ground,0,0,96,96),
                  new Sprite(Kind.Furniture,30,0,32,78,BaseY:78,Depth:16,Design:Design.StoneFireplace)},
            Array.Empty<Vector2>()));
        check(!room.Blocks(75*96+46,20,-1) && room.Blocks(64*96+46,20,-1) &&
            room.Blocks(74*96+32,20,-1),"light enters the open hearth up to its rear stonework and side pillars");
    }

    internal static void Run(Action<bool,string> check)
    {
        var layout=new IndoorWall.Stamp[12,10];
        for(int x=1;x<=10;x++)
        for(int y=1;y<=7;y++)
            layout[x,y]=y<=3?IndoorWall.Stamp.Block:IndoorWall.Stamp.Floor;
        layout[5,3]=IndoorWall.Stamp.Opening;
        layout[10,3]=IndoorWall.Stamp.Trim;
        layout[2,5]=IndoorWall.Stamp.Block;
        var roomSpans=IndoorWall.Join(IndoorWall.RearCourses(layout));
        check(roomSpans.Count==8 && roomSpans[("rear",1,1)]==new IndoorWall.Span(16,16,80,64) &&
            roomSpans[("rear",6,1)]==new IndoorWall.Span(96,16,160,64),
            "indoor rear courses follow the floor and stop at the doorway and return trim");
        var isolated=new IndoorWall.Stamp[8,8];
        for(int x=1;x<=6;x++)
        for(int y=1;y<=6;y++)isolated[x,y]=y==3?IndoorWall.Stamp.Block:IndoorWall.Stamp.Floor;
        check(!IndoorWall.RearCourses(isolated).Any() &&
            IndoorWall.RearCourses(isolated,muralRows:4).Count(c=>c.Top==1 && c.Bottom==4)==6,
            "a one-row obstacle needs a confirmed continuous wall painting behind it");
        for(int x=1;x<=6;x++)isolated[x,2]=IndoorWall.Stamp.Block;
        for(int x=1;x<=6;x++)isolated[x,0]=IndoorWall.Stamp.Floor;
        check(!IndoorWall.RearCourses(isolated).Any(),"a free-standing obstacle with floor behind it stays separate from the shell");
        var spans=IndoorWall.Join(new[]{
            new IndoorWall.Column("back",2,1,5),new IndoorWall.Column("back",3,1,5),
            new IndoorWall.Column("back",5,1,5),new IndoorWall.Column("side",4,1,5),
            new IndoorWall.Column("back",6,2,5)
        });
        check(spans[("back",2,1)]==spans[("back",3,1)] &&
            spans[("back",2,1)]==new IndoorWall.Span(32,16,64,80) &&
            spans[("back",5,1)]!=spans[("back",3,1)] &&
            spans[("side",4,1)]!=spans[("back",5,1)] &&
            spans[("back",6,2)].Top==32,
            "wall columns join only across continuous native regions");
        var longWall=IndoorWall.Join(Enumerable.Range(0,35).Select(x=>new IndoorWall.Column("back",x,0,3)));
        check(longWall[("back",0,0)].Right==256 && longWall[("back",16,0)].Left==256 &&
            longWall[("back",34,0)].Right==560,"long walls remain bounded in shared spans");
        var source=RoomSprite.Get(new("walls_and_floors",16,32));
        var wall=source.Upright;
        check(wall.Hit(10,10,out float z,out var n) && MathF.Abs(z-2.5f)<.01f &&
            n==Vector3.UnitY && !wall.Hit(10,13,out _,out _) && source.Inset==3,
            "the wallpaper skirt stops above its three translucent rows");
        check(ReferenceEquals(source,RoomSprite.Get(source.Key)) &&
            !ReferenceEquals(wall,RoomSprite.Get(new("walls_and_floors",16,33)).Upright),
            "instances reuse one source mesh and different artwork keeps distinct geometry");
        check(new[]{204,206}.All(id=>RoomSprite.Get(new("farmhouse_tiles",12,id)) is {Inset:3} a &&
            a.Upright.Hit(5,12,out _,out _) && !a.Upright.Hit(5,13,out _,out _)),
            "painted divider feet leave their floor shadows on the floor");
        check(!IndoorWall.Unpainted(Vector3.UnitY) && IndoorWall.Unpainted(-Vector3.UnitY) &&
            IndoorWall.Unpainted(Vector3.UnitX) && IndoorWall.Unpainted(Vector3.UnitZ),
            "only the room-facing panel has direct source paint");
        var trim=RoomSprite.Get(new("towninterior",32,165)).Return(new(48,false));
        check(trim.Hit(7,12,out float cap,out var capNormal) && cap==48 && capNormal==Vector3.UnitZ &&
            trim.WorldFaces.Where(f=>f.Normal.Z>0).All(f=>f.A.Y<=0 && f.B.Y<=0 && f.C.Y<=0) &&
            trim.Column(7,5)==0 && trim.Column(7,11)==0 && trim.Column(7,12)==48 &&
            trim.WorldFaces.Any(f=>f.Normal.X!=0 && f.A.Z==0),
            "the visible border is horizontal while its narrow physical wall leaves the inner floor open");
        var rear=RoomSprite.Get(new("towninterior",32,10)).Return(new(48,true));
        check(rear.Column(7,60)==48 && rear.Column(7,59)==0 && rear.Column(7,20)==0,
            "the rear cap meets the wallpaper plane while side and front caps sit above their footprints");
        var mount=spans[("back",2,1)];
        const int inkBottom=39;
        int lift=IndoorWall.MountLift(mount,inkBottom,0,1);
        var decoration=Proxy.Build(new[]{new Sprite(Kind.Furniture,32,15,32,24,
            BaseY:48,Design:Design.FurniturePanel,Level:lift)})[0];
        float backOfFrame=decoration.Mesh!.WorldFaces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)));
        check(decoration.Front+lift+backOfFrame==mount.Bottom,
            "the cropped decoration seats flush against the wallpaper");
        check(new[]{1,3,4,6,7}.All(depth=>IndoorWall.MountLift(mount,inkBottom,16,depth)+
            inkBottom-depth+16==mount.Bottom),
            "a cropped room seats flat art and deep sconces on the same authored wall plane");
        FurnitureSupport(check);
        FarmhouseWindow(check);
        OpenWalls(check);
        Cutaway(check);
        StoneMantel(check);

        var high=TabletopPlacement.At(400,320,false,16,8,12);
        var low=TabletopPlacement.At(400,320,true,16,8,12);
        check(high==new TabletopPlacement.Placement(76,51,79) &&
            low==new TabletopPlacement.Placement(76,64,92),
            "table items use the native high and low draw offsets");
        var art=new Cutout(8,16,16,16);
        art.Paint(8,15);
        var raised=new Cutout(art,high.Left,high.Top,null){AnchorY=high.AnchorY};
        var floor=new Cutout(art,high.Left,high.Top,null);
        check(raised.LocalHeight(high.Left+8,high.Top+15)-
            floor.LocalHeight(high.Left+8,high.Top+15)==12,
            "a tabletop item casts from its raised contact plane");
        var vase=TabletopPlacement.At(400,320,false,16,8,12,24,true);
        check(vase==new TabletopPlacement.Placement(76,44,80),
            "furniture placed on a table uses the native furniture offset and sits on the tabletop");

        var bottleInk=Enumerable.Repeat(0xff584787u,256).ToArray();
        var bottle=PropShape.Make(Kind.Prop,bottleInk,false,forage:ForageArt.Item("(O)348"))!;
        var tabletopBottle=bottle.Place(high.Left,high.Top,rise:high.AnchorY-high.Top-16);
        var floorBottle=bottle.Place(high.Left,high.Top);
        check(tabletopBottle.Covers(high.Left+6,high.Top+10) && tabletopBottle.AnchorY==high.AnchorY &&
              MathF.Abs(tabletopBottle.LocalHeight(high.Left+6,high.Top+10)-floorBottle.LocalHeight(high.Left+6,high.Top+10)-12)<.001f &&
              bottle.At(tabletopBottle).Mesh!.WorldFaces.SequenceEqual(bottle.At(floorBottle).Mesh!.WorldFaces),
            "a fitted bottle retains its art and physical shape when placed at tabletop height");

        const int width=232,height=192;
        var house=new Sprite(Kind.House,32,12,144,112,Design:Design.House);
        var scene=new Scene(new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height),house},Array.Empty<Vector2>()));
        var porch=Enumerable.Range(90,34).FirstOrDefault(foot=>scene.FootSupport(104,foot)>0);
        var farmer=new Cutout(104,porch,12,20){IsFarmer=true};
        check(porch>0 && scene.FootSupport(104,porch)>0 && scene.FootSupport(104,140)==0 &&
            scene.ActorSupport(farmer)==scene.FootSupport(104,porch) &&
            scene.ActorSupport(new Cutout(104,porch,12,20))==0,
            "the farmer and camera share porch height on the exposed landing");
    }
}
