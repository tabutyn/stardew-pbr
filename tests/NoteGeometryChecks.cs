using System.Numerics;

namespace StardewPBR;

internal static class NoteGeometryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        foreach(var (world,ui) in new[]{(1707,1280),(1280,1280),(1707,1024),(1024,1280)})
        {
            var toUI=ReviewCoordinates.Ratio(ui,720,world,960);
            var toBuffer=ReviewCoordinates.Ratio(world,960,ui,720);
            var point=new Vector2(world-12.5f,941);
            var inset=new Vector2(-.75f,-.25f);
            var texture=point/4-inset;
            var marker=(texture+inset)*4*toUI;
            check(Vector2.Distance(marker*toBuffer,point)<.001f &&
                Vector2.Distance(marker/(4*toUI)-inset,texture)<.001f &&
                Vector2.Distance(new Vector2(ui,720)*toBuffer,new(world,960))<.001f,
                $"orbit fills {world} world pixels with {ui} UI pixels and a note round-trips at the lower right");
        }
        const int w=96,h=96;
        var tiles=new TileInfo[w*h/256];
        for(int y=2;y<4;y++)
        for(int x=2;x<5;x++)tiles[y*(w/16)+x]=new(true);
        var owners=new int[w*h];
        for(int y=32;y<64;y++)
        for(int x=32;x<80;x++)owners[y*w+x]=1;
        var frame=new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,0,0,w,h)},
            Array.Empty<Vector2>(),Tiles:tiles,FarmCliffs:true){Profiles=new(w,h)};
        var scene=new Scene(frame);
        var land=scene.Terrain!;
        var lip=scene.Pick(40,32);
        var foot=scene.Pick(40,39);
        var water=scene.Pick(40,40);
        check(lip.Form==Form.Bank && foot.Form==Form.Bank && lip.Point.Y==32 &&
            foot.Point.Y==32 && lip.Normal==Vector3.UnitY && foot.Normal==Vector3.UnitY &&
            lip.Point.Z==-.5f && foot.Point.Z==-7.5f,
            "natural farm banks are plumb from the grass lip to the water");
        check(water.Form==Form.Water && water.Point.Z==-8 &&
            Enumerable.Range(40,24).All(y=>land.Visible(y*w+40) && scene.Pick(40,y).Point.Z==-8) &&
            !land.Visible(32*w+40),
            "water remains a single level and vertical banks do not receive reflections");
        var mesh=Survey.Prepare(scene);
        check(mesh.Ground.Any(p=>p.A.Y==64 && p.B.Y==64 && p.N==-Vector3.UnitY &&
            Math.Min(p.A.Z,p.C.Z)==-8 && Math.Max(p.A.Z,p.C.Z)==0),
            "the opposite shore has a vertical wall too");

        const int width=12,top=2,bottom=6;
        check(ReviewRiver.Art(3,top,width,top,bottom)==new ReviewRiver.Tile(1243,183,1182) &&
            ReviewRiver.Art(4,top,width,top,bottom)==new ReviewRiver.Tile(1244,184,1183) &&
            ReviewRiver.Art(8,top,width,top,bottom)==new ReviewRiver.Tile(1245,185,1184) &&
            ReviewRiver.Art(4,bottom-1,width,top,bottom)==new ReviewRiver.Tile(1246,259) &&
            ReviewRiver.Art(3,bottom-1,width,top,bottom).Bank==258 &&
            ReviewRiver.Art(8,bottom-1,width,top,bottom).Bank==260 &&
            !ReviewRiver.Wet(4,bottom,width,top,bottom) && !ReviewRiver.Wet(2,top,width,top,bottom),
            "the review yard uses native Riverland bank faces, corners and lips around the dry review path");

        var yardTiles=Array.ConvertAll(tiles,t=>t with {
            Material=t.Water?Kind.Water:Kind.Ground,
            WaterZ=t.Water?ReviewRiver.WaterLevel:null
        });
        var yardOwners=(int[])owners.Clone();
        yardOwners[63*w+40]=0; // Captured opaque sand on the native south lip.
        var yard=new Scene(frame with {Owner=yardOwners,Tiles=yardTiles,FarmCliffs=false,ReviewChannel=true});
        var yardMesh=Survey.Prepare(yard);
        int drop=-ReviewRiver.WaterLevel,toe=32+drop;
        check(drop<8 && Enumerable.Range(32,drop).All(y=>yard.Pick(40,y).Point.Y==32 &&
            yard.Pick(40,y).Normal==Vector3.UnitY) &&
            yard.Pick(40,toe).Point.Z==ReviewRiver.WaterLevel && yard.Water!=null && yard.Water.Receiver(toe*w+40) &&
            !yard.Water.Receiver((toe-1)*w+40) && !yard.Water.Receiver(63*w+40) && yard.Pick(40,63).Point.Z==0,
            "the review channel is shallower than the ordinary river and keeps the painted lip dry");
        check(yardMesh.Ground.Any(p=>p.A.X==40 && p.A.Y==63 && p.A.Z==0 &&
            p.C.Y==63+ReviewRiver.WaterLevel && p.C.Z==ReviewRiver.WaterLevel &&
            p.N.Y<0 && p.N.Z>0),
            "the near bank slopes from its painted lip to the water beneath it");
        check(yardMesh.Ground.Any(p=>p.A.X==40 && p.A.Y==63 && p.B.Y==64 &&
            p.A.Z==ReviewRiver.WaterLevel && p.C.Z==0 && p.N==-Vector3.UnitX),
            "the painted lip's side closes vertically at the actual edge instead of stretching toward a water texel");

        var cliff=Proxy.Fit(new Sprite(Kind.Ridge,0,0,32,64));
        var profiles=new SpriteProfiles(64,96);
        var wall=profiles.CliffMesh(cliff)!;
        var front=wall.Faces.Where(f=>f.Normal.Y>.99f && Math.Abs(f.Normal.Z)<.01f).ToArray();
        check(front.Length>0 && front.All(f=>f.A.Y==f.B.Y && f.B.Y==f.C.Y) &&
            front.Any(f=>Math.Abs(f.A.Z-f.C.Z)>20),
            "unseen cliff faces remain vertical instead of falling back to an incline");

        var lintel=profiles.CliffMesh(Proxy.Fit(new Sprite(Kind.Ridge,0,0,32,64,CliffLintel:true)))!;
        check(lintel.Faces.All(f=>f.A.Z>=24 && f.B.Z>=24 && f.C.Z>=24),
            "an unobserved cave lintel leaves the passage beneath it open");

        PaintedCoast(check,frame);
        LayeredCoast(check,frame);
        NorthCrest(check);
        ConnectedReviewBasin(check);
        OrchardFruit(check);

        PetBowlChecks(check);
    }

    static void ConnectedReviewBasin(Action<bool,string> check)
    {
        const int tilesAcross=14,w=tilesAcross*16,h=128,top=32,bottom=96;
        const int fall=-ReviewRiver.WaterLevel;
        // A straight course with two different exposed spans, a second
        // course with a higher crest, and translucent wash past the toe.
        uint[] Mask(int tile)
        {
            var pixels=new uint[256];
            for(int x=0;x<16;x++)
            for(int y=0;y<16;y++)
            {
                int toe=tile==211?12:tile==184 && x<8?13:15;
                if(ReviewRiver.NorthBank(tile))
                    pixels[y*16+x]=y<toe?0xff886655u:y==toe?0xa3a3a3a3u:0;
                else if(y>=(x<6 && tile==258 || x>=10 && tile==260?4:13))
                    pixels[y*16+x]=0xff337799;
            }
            return pixels;
        }
        var basin=new ReviewRiver.Basin(w,top,bottom,Mask);
        Scene Yard(int offset,int width,bool brokenPaint)
        {
            int columns=width/16;
            var tiles=new TileInfo[columns*h/16];
            int[] owners=new int[width*h];
            byte[] rgb=new byte[owners.Length*3];
            for(int y=0;y<h;y++)
            for(int x=0;x<width;x++)
            {
                int world=offset+x;
                bool wet=ReviewRiver.Wet(world/16,y/16,tilesAcross,top/16,bottom/16);
                var art=ReviewRiver.Art(world/16,y/16,tilesAcross,top/16,bottom/16);
                int i=y*width+x;
                tiles[y/16*columns+x/16]=new TileInfo(wet,
                    WaterZ:wet?ReviewRiver.WaterLevel:null,Material:wet?Kind.Water:Kind.Ground,
                    NorthBank:ReviewRiver.NorthBank(art.Bank)?art.Bank:0);
                bool cap=ReviewRiver.NorthCap(art.Bank,world,y);
                bool sand=brokenPaint && (y>bottom-16 && (x+y)%4==0 ||
                    y<top+20 && (x-y)%7==0);
                owners[i]=wet && !cap && !sand?1:0;
                rgb[i*3]=(byte)(world+1);
                rgb[i*3+1]=(byte)(y+1);
                rgb[i*3+2]=(byte)(sand?37:123);
            }
            return new Scene(new Frame(width,h,rgb,owners,
                new[]{new Sprite(Kind.Ground,0,0,width,h),new Sprite(Kind.Water,0,0,width,h)},
                Array.Empty<Vector2>(),Tiles:tiles,Area:new(offset,0,width,h)){
                Reconstruction=Reconstruction.Game,ReviewChannel=true,World=new(){ReviewBasin=basin}});
        }
        var smooth=Yard(0,w,false);
        var noisy=Yard(0,w,true);
        var land=smooth.Terrain!;
        check(smooth.Water!.Bed.Patches.SequenceEqual(noisy.Water!.Bed.Patches) &&
            Enumerable.Range(0,w*h).Where(land.Visible).All(i=>smooth.Water.Bed.Height(i)<ReviewRiver.WaterLevel),
            "all wet corners of the channel descend below the waterline independently of foam and sand animation");
        var mesh=Survey.Prepare(smooth);
        var noisyMesh=Survey.Prepare(noisy);
        check(mesh.Ground.SequenceEqual(noisyMesh.Ground),
            "changing sand cuts and foam in the review yard cannot split the river mesh");
        var edges=new HashSet<(Vector3,Vector3)>();
        bool unique=true,forward=true;
        int diagonal=0;
        foreach(var p in basin.Panels)
        {
            forward&=Vector3.Cross(p.B-p.A,p.C-p.A).Z>0 && Vector3.Cross(p.C-p.A,p.D-p.A).Z>0;
            unique&=edges.Add((p.A,p.B)) && edges.Add((p.B,p.C)) &&
                edges.Add((p.C,p.D)) && edges.Add((p.D,p.A));
            if(p.A.Z==0 && p.C.Z==-fall && p.B.X-p.A.X>2 &&
                p.C.Y!=p.D.Y && p.A.X!=p.D.X && p.A.Y!=p.D.Y)diagonal++;
        }
        check(forward && unique && edges.All(pair=>{
            var (a,b)=pair;
            return edges.Contains((b,a)) || a.X==b.X && (a.X==48 || a.X==w-48) ||
                a.Y==b.Y && (a.Y==top || a.Y==bottom);
        }),"each inland edge has exactly two opposite uses and neither bank folds back in world space");
        check(diagonal>=6 && mesh.Ground.All(p=>p.N.Z>0) &&
            basin.Panels.All(p=>mesh.Ground.Any(q=>q.A==p.A && q.B==p.B && q.C==p.C && q.D==p.D)),
            "model preview uses the diagonal waterline and offset crest directly without side ribbons");

        var artCamera=new Survey(w,h,new Orbit(0,30),false,new uint[w*h],
            lens:new(w,h,Vector3.Zero,Vector2.Zero),mesh:mesh,calibration:Reconstruction.Game);
        artCamera.Draw(smooth);
        check(Enumerable.Range(0,w*h).All(i=>artCamera.SurfaceAt(i%w,i/w) is { } p &&
            MathF.Abs(p.Z-smooth.Pick(i%w,i/w).Point.Z)<.001f),
            "the full original camera sees a closed pool at exactly the same depth as live picking");

        var overhead=new Survey(w,h,new Orbit(0,90),false,new uint[w*h],
            lens:new(w,h,Vector3.Zero,Vector2.Zero),mesh:mesh,calibration:Reconstruction.Game,elevationMap:true);
        overhead.Draw(smooth);
        check(Enumerable.Range(0,w*h).All(i=>overhead.SurfaceAt(i%w,i/w) is { } p &&
            p.Z-land.FloorAt(i) is >=-.001f and <=1.001f),
            "world-space shadow floors follow the same triangles through both bends and the hidden slope");

        int bankX=w/2,waterY=top+22;
        check(Enumerable.Range(48,w-96).All(x=>{
            int tile=ReviewRiver.Art(x/16,top/16,tilesAcross,top/16,bottom/16).Bank;
            int cap=tile==211?2:ReviewRiver.CapRows(tile,x%16);
            return Enumerable.Range(top,cap).All(y=>smooth.Pick(x,y).Point.Z==0);
        }),"the full yellow crest stays at walking height through both turns");
        check(land.Bank((top+12)*w+68) && !land.Bank((top+13)*w+68) &&
              land.Bank((top+14)*w+75) && !land.Bank((top+15)*w+75) &&
              smooth.Pick(68,top+13).Point.Y==top+13-fall+.5f &&
              smooth.Pick(75,top+15).Point.Y==top+15-fall+.5f &&
              land.Bank((top+2)*w+100) && smooth.Water!.Receiver((top+12)*w+100),
            "two extra painted rows add two units of forward run and foam cannot extend the cliff");
        check(Enumerable.Range(0,w*h).All(i=>!smooth.Water!.Receiver(i) ||
              smooth.Height[i]==-fall && !land.Bank(i)) &&
              smooth.Water!.Receiver(waterY*w+bankX) &&
              !smooth.Water.Receiver((top+14)*w+75),
            "only the level pool receives the reflection, including the pockets between protruding toes");
        check(new[]{51,w-52}.All(x=>basin.Height(x,waterY)==0) &&
              new[]{53,w-54}.All(x=>basin.Height(x,waterY)<0 &&
                basin.Height(x,bottom-16)==basin.Height(x,bottom-17)) &&
              new[]{54,w-55}.All(x=>basin.Height(x,waterY)==-fall),
            "end banks land on the sixth pixel and meet the lower corners without a notch");

        bool RotatedShore(float yaw,int focusX)
        {
            const int size=96;
            var focus=smooth.Pick(focusX,waterY).Point;
            var lens=new OrbitLens(size,size,focus,new Vector2(size/2+.5f,size/2+.5f));
            var cleanInk=new uint[size*size];
            var noisyInk=new uint[size*size];
            var view=new Orbit(yaw,yaw==0?30:55);
            var camera=new Survey(w,h,view,false,cleanInk,lens:lens,mesh:mesh,calibration:Reconstruction.Game);
            var alternate=new Survey(w,h,view,false,noisyInk,lens:lens,mesh:noisyMesh,calibration:Reconstruction.Game);
            camera.Draw(smooth);
            alternate.Draw(noisy);
            if(!camera.Depth.SequenceEqual(alternate.Depth))return false;
            int painted=0;
            for(int i=0;i<size*size;i++)
            {
                if(camera.SurfaceAt(i%size,i/size) is not Vector3 p)continue;
                int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y-p.Z);
                if((uint)x>=w || (uint)y>=h || !land.Bank(y*w+x))continue;
                // Each source texel encodes its own coordinates. Allow
                // only the orientation-dependent tint in the unlit pass.
                var ink=OrbitArt.Tint(OrbitArt.Rgb(smooth.Frame,y*w+x),smooth.Normal[y*w+x]);
                // The unpainted near return is exactly edge-on at v=52.
                // Roundoff on that line can select the last side texel.
                if(MathF.Abs(p.Y-p.Z-(bottom-12))<.0001f && Math.Min(x,w-1-x)<56)
                {
                    var hidden=OrbitArt.Tint(OrbitArt.UnpaintedBuilding,Vector3.Normalize(new Vector3(0,-1,1)));
                    if((byte)cleanInk[i]==(byte)hidden.X && (byte)(cleanInk[i]>>8)==(byte)hidden.Y &&
                        (byte)(cleanInk[i]>>16)==(byte)hidden.Z)continue;
                }
                if((byte)cleanInk[i]!=(int)ink.X || (byte)(cleanInk[i]>>8)!=(int)ink.Y)return false;
                painted++;
            }
            return painted>30;
        }
        check(new[]{0f,.1f,35f,85f,145f,240f}.All(yaw=>new[]{62,bankX,w-62}.All(x=>RotatedShore(yaw,x))),
            "both corners and the long wall keep the original sprite coordinates from the first drag through a full orbit");

        // A moving painted sheet changes colour on the water even though
        // it never covers that part of the screen or changes its depth.
        var lamp=new Vector3(1000,1000,1000);
        var light=new OrbitLight(smooth,Sky.Interior,lamp,null,Options.Default with {Shadows=false});
        var cache=new OrbitBuffers(w*h);
        (uint[] ink,float[] z) Reflection(uint color,Orbit view,int bands,bool farmer=false)
        {
            var actor=new Cutout(bankX,top-1,12,30){IsFarmer=farmer};
            for(int x=actor.Left;x<actor.Left+actor.Width;x++)
            for(int y=actor.Y-actor.Height;y<actor.Y;y++)actor.Paint(x,y,color);
            var buffer=new uint[w*h];
            var lens=new OrbitLens(w,h,new(bankX,top+20,-fall),new(bankX,top+20+fall));
            var camera=new Survey(w,h,view,false,buffer,lens:lens,mesh:mesh,calibration:Reconstruction.Game);
            actor.ReviewId="actor:probe";
            camera.PickOwners=new int[buffer.Length];
            camera.Reuse(cache);
            camera.DrawBands(smooth,new[]{actor},light,bands);
            int body=Array.IndexOf(camera.PickOwners,ActorRays.Owner(0));
            check(body>=0 && camera.SurfaceOwner(body%w,body/w)?.Id=="actor:probe" &&
                camera.SurfaceOwner(-1,0)==null && camera.SurfaceOwner(w,h)==null,
                $"the presented orbit hit retains the foreground owner through reflections at {view}, {bands} bands");
            return(buffer,camera.Depth);
        }
        var original=new Orbit(0,30);
        var red=Reflection(0xff0000ff,original,1);
        var blue=Reflection(0xffff0000,original,4);
        var turned=Reflection(0xff0000ff,new(32,38),4);
        var serial=Reflection(0xff0000ff,new(32,38),1);
        var player=Reflection(0xff0000ff,new(32,38),4,farmer:true);
        check(player.z.SequenceEqual(turned.z) && !player.ink.SequenceEqual(turned.ink) &&
            Reflection(0xff0000ff,new(32,38),4).ink.SequenceEqual(turned.ink),
            "the orbit reflection follows farmer ownership and restores scenery diffusion on the next pose");
        int changed=0;
        bool wetOnly=true;
        for(int i=top*w;i<w*h;i++)
        {
            if(red.ink[i]==blue.ink[i])continue;
            changed++;
            wetOnly&=smooth.Water!.Receiver(i);
        }
        check(changed>=80 && wetOnly && red.z.SequenceEqual(blue.z) &&
            turned.ink.SequenceEqual(serial.ink) && turned.z.SequenceEqual(serial.z),
            "the lit review pool reflects the current pose without moving picks or painting the sloped bank");

        // A wake straddling the join between two fitted river tiles.
        // Rotating used to expose holes where the panels had diagonal edges.
        var focus=smooth.Pick(112,56).Point;
        var ripple=new CursorRipples();
        ripple.Update(smooth,focus,5);
        var wake=ripple.Update(smooth,null,5.22);
        foreach(var (yaw,pitch,paint) in new[]{(0,30,true),(40,24,true),(75,16,false)})
        {
            Survey Surface(CursorRipples.Field field)
            {
                var camera=new Survey(w,h,new(yaw,pitch),false,new uint[w*h],
                    lens:new(w,h,focus,new(w/2,h/2),4),mesh:mesh,paint:paint,
                    calibration:Reconstruction.Game,channel:paint?DisplayMode.Lit:DisplayMode.Mesh){Rings=field};
                camera.DrawBands(smooth,null,light,4);
                return camera;
            }
            var calm=Surface(default);
            var rolling=Surface(wake);
            int moved=0;
            bool closed=true;
            float low=0,high=0;
            for(int i=0;i<w*h;i++)
            {
                closed&=float.IsFinite(calm.Depth[i])==float.IsFinite(rolling.Depth[i]);
                if(!(MathF.Abs(rolling.Depth[i]-calm.Depth[i])>.01f))continue;
                if(rolling.SurfaceAt(i%w,i/w) is not Vector3 p)continue;
                moved++;
                high=Math.Max(high,p.Z-focus.Z);
                low=Math.Min(low,p.Z-focus.Z);
                closed&=MathF.Abs(rolling.WaterHit(p).Z-focus.Z)<.001f;
            }
            check(closed && moved>100 && high>.4f && low<-.2f,
                $"review river wake spans angled panels without holes or pointer drift at yaw {yaw}");
        }

        bool SharedDepth(int offset,int width,int y)
        {
            var cropped=Yard(offset,width,false);
            return Enumerable.Range(0,width).All(x=>
                cropped.Pick(x,y).Point.Z==smooth.Pick(x+offset,y).Point.Z);
        }
        check(SharedDepth(48,128,top+6) && SharedDepth(48,128,bottom-5),
            "cropping the review yard preserves the world-space shape of both river banks");
    }

    static void PetBowlChecks(Action<bool,string> check)
    {
        static Structure Pose(Design design)=>Builder.Make(design,32,32,Designs.Depth(design,32,32,32));
        var wood=Pose(Design.Bowl);
        var stone=Pose(Design.StoneBowl);
        var hay=Pose(Design.HayBowl);
        check(wood.Hit(14,18,out float marked,out var top) && marked==1.45f && top==Vector3.UnitZ &&
              hay.Hit(14,18,out float straw,out var mat) && straw==1.1f && mat==Vector3.UnitZ &&
              wood.Hit(24,2,out float rearRim,out _) && rearRim>marked+4,
            "the marked planks and hay stay low and level under the separate raised dish");
        check(stone.Hit(6,9,out _,out _) && stone.Hit(20,23,out _,out _) &&
              !stone.Hit(7,14,out _,out _) && !stone.Hit(15,23,out _,out _),
            "stone bowl support keeps separate cobbles with open native gaps");
        check(Designs.Building("pet bowl",0)==Design.Bowl &&
              Designs.Building("stone pet bowl",0)==Design.StoneBowl &&
              Designs.Building("hay pet bowl",0)==Design.HayBowl &&
              Enumerable.Range(0,4).All(season=>Enumerable.Range(0,3).All(layer=>
                  Builder.PetBowlLayer("buildings/pet bowl",layer*32+.001f,season*32+.001f,31.998f,31.998f)==layer)) &&
              Builder.PetBowlLayer("buildings/fish pond",64,0,32,32)<0 &&
              Builder.PetBowlLayer("buildings/pet bowl",64,0,16,16)<0,
            "native bowl identities recognize all three independent draw layers in every season");

        foreach(var design in new[]{Design.Bowl,Design.StoneBowl,Design.HayBowl})
        {
            var dry=Pose(design);
            var full=Pose(Builder.FilledBowl(design));
            bool paving=design==Design.StoneBowl;
            float wetZ=paving?6.35f:6;
            bool waterIsFlat=true;
            int samples=0;
            for(int x=20;x<=27;x++)
            {
                bool edge=x is 20 or 27;
                int first=(paving?2:3)+(edge?1:0),last=edge?5:6;
                for(int y=first;y<=last;y++)
                {
                    samples++;
                    waterIsFlat &= full.Hit(x,y,out float z,out var n) && z==wetZ && n==Vector3.UnitZ;
                }
            }
            check(waterIsFlat && samples==(paving?36:28) &&
                  dry.Hit(24,5,out float empty,out _) && empty<wetZ &&
                  full.WorldFaces.Count(f=>!f.CastsShadow)==10,
                $"{design} places every native blue texel on level non-casting water above the dry bowl");
            var dryCasters=dry.WorldFaces.Where(f=>f.CastsShadow);
            var fullCasters=full.WorldFaces.Where(f=>f.CastsShadow);
            check(dryCasters.SequenceEqual(fullCasters) && !full.BlocksColumn(24,8,wetZ,wetZ) &&
                  full.BlocksColumn(24,11,4,4),
                $"{design} uses the same solid walls and keeps the center open for light when full");
        }

        const uint board=0xff0b5fbe,clay=0xff30204c,blueWater=0xffe66039;
        var paint=new PetBowlPaint((x,y)=>x switch {
            <32=>board,
            <64 when x>=50 && x<=61 && y>=1 && y<=12=>clay,
            >=84 and <=91 when y>=3 && y<=6=>blueWater,
            _=>0
        });
        check(paint.Sample(Design.WetBowl,new(24,-21,6),Vector3.UnitZ)==blueWater &&
              paint.Sample(Design.WetBowl,new(24,-21,1.45f),Vector3.UnitZ)==board &&
              paint.Sample(Design.WetBowl,new(23,-23,5),-Vector3.UnitY)==clay &&
              paint.Sample(Design.Bowl,new(24,-21,6),Vector3.UnitZ)==clay,
            "orbit samples blue ink on the full bowl surface while the platform and clay remain separate");
    }

    static void PaintedCoast(Action<bool,string> check,Frame frame)
    {
        const int x=40,top=32,crease=40;
        int w=frame.Width;
        var tiles=(TileInfo[])frame.Tiles!.Clone();
        tiles[2*(w/16)+2]=new(true,NorthBank:183);
        tiles[2*(w/16)+3]=new(true,NorthBank:184);
        tiles[2*(w/16)+4]=new(true,NorthBank:185);

        var rgb=(byte[])frame.Rgb.Clone();
        int Texel(int u,int v)=>v*w+u;
        // An abrupt color change across the lip and a smaller mark on
        // the wall. Only the latter belongs in the wall's normal field.
        rgb[Texel(x,crease-1)*3+1]=240;
        rgb[Texel(x,crease+1)*3+1]=120;
        var nativeFrame=frame with {Rgb=rgb,Tiles=tiles,FarmCliffs=false};
        var native=new Scene(nativeFrame);
        var lip=native.Pick(x,top+4);
        var face=native.Pick(x,crease);
        check(lip.Form==Form.Plane && lip.Point.Z==0 && lip.Normal==Vector3.UnitZ &&
            native.Normal[Texel(x,crease-1)]==Vector3.UnitZ && face.Form==Form.Bank &&
            face.Point.Y==crease && face.Point.Z==-.5f && face.Normal==Vector3.UnitY,
            "the native coast corner stays flat through the painted cap, then turns into a plumb wall");
        check(native.Normal[Texel(x,crease)].Y>.99f && native.Normal[Texel(x,crease)].Z>0 &&
            native.Review(Texel(x,crease),DisplayMode.SurfaceNormals)==Scene.EncodeNormal(native.Normal[Texel(x,crease)]),
            "coast dirt uses its own texture gradient in the normal preview without tilting the sand");
        check(native.Water!=null && !native.Water.Receiver(Texel(x,crease-1)) &&
            !native.Water.Receiver(Texel(x,crease+7)) && native.Water.Receiver(Texel(x,crease+8)) &&
            native.Pick(x,crease+8).Point.Z==Terrain.DefaultWater,
            "only water below the fitted coast face receives reflections");
        check(Enumerable.Range(0,16).All(u=>ReviewRiver.CapRows(183,u)==ReviewRiver.CapRows(185,15-u)) &&
            native.Pick(56,top+2).Point.Z==0 && native.Pick(56,top+3).Normal==Vector3.UnitY &&
            native.Pick(32,top+15).Point.Z==0 && native.Pick(32,top+16).Normal==Vector3.UnitY,
            "both corner sprites fit mirrored caps and the entire first column joins the following water tile");
        var yardTiles=Array.ConvertAll(tiles,t=>t with {
            Material=t.Water?Kind.Water:Kind.Ground,
            WaterZ=t.Water?ReviewRiver.WaterLevel:null
        });
        var yard=new Scene(nativeFrame with {Tiles=yardTiles,ReviewChannel=true});
        var survey=Survey.Prepare(yard);
        int toe=crease-ReviewRiver.WaterLevel;
        check(yard.Pick(x,toe-1).Point.Y==crease &&
            yard.Pick(x,toe-1).Normal==Vector3.UnitY &&
            yard.Pick(x,toe).Point.Z==ReviewRiver.WaterLevel &&
            survey.Ground.Any(p=>p.A.X is >32 and <48 && p.A.X==p.B.X &&
                Math.Abs(p.N.X)>.99f && Math.Min(p.A.Z,p.C.Z)<0 && Math.Max(p.B.Z,p.D.Z)==0),
            "review yard retains its water depth and closes the corner between staggered crest columns");
    }

    static void LayeredCoast(Action<bool,string> check,Frame frame)
    {
        const int crest=35,toe=40,x=54;
        const uint stone=0xff1a5fc0,sea=0xffad7a30,foam=0xffc0b8a8;
        int w=frame.Width,h=frame.Height;
        var tiles=(TileInfo[])frame.Tiles!.Clone();
        tiles[2*(w/16)+3]=new(true,NorthBank:184);
        var owner=(int[])frame.Owner.Clone();
        var reference=new WaterSurface.Bed[w*h];
        var rgb=new byte[w*h*3];
        var backing=new uint[w*h];
        for(int y=0;y<h;y++)
        for(int u=0;u<w;u++)
        {
            int i=y*w+u;
            bool wet=owner[i]==1 && y>=toe;
            bool paintedFoam=y==toe-1 && (u&3)!=0 || y==toe-2 && (u&3)==2 ||
                y==toe-2 && u==x+2;
            uint native=wet?sea:paintedFoam?foam:stone;
            rgb[i*3]=(byte)native;rgb[i*3+1]=(byte)(native>>8);rgb[i*3+2]=(byte)(native>>16);
            backing[i]=wet?sea:stone;
            reference[i]=WaterSurface.Reference(backing[i]);
        }
        var scene=new Scene(frame with {FarmCliffs=false,Tiles=tiles,Rgb=rgb,
            Owner=owner,Underlay=backing,ShoreReference=reference});
        int wall=(toe-1)*w+x,water=toe*w+x;
        var bank=scene.Pick(x,toe-1);
        var surface=scene.Pick(x,toe);
        var land=scene.Terrain!;
        check(bank.Form==Form.Bank && bank.Normal.Y>.4f && bank.Normal.Z>0 &&
            surface.Form==Form.Water && surface.Normal==Vector3.UnitZ &&
            land.Corners((crest-1)*w+x).Bottom==land.Shore(crest*w+x).Top &&
            land.Shore(crest*w+x).Top<0 && land.Shore(wall).Bottom==Terrain.DefaultWater &&
            surface.Point.Z==Terrain.DefaultWater && Math.Abs(bank.Point.Y-bank.Point.Z-(toe-.5f))<.001f,
            "the painted bank changes its inclination while meeting the original crest and flat water");

        var layers=scene.ShoreLayers!.At(wall);
        check(layers.Rock==stone && layers.Water!=0 && layers.Composed==foam &&
            scene.ShoreLayers.At(water)==new ShorePaint.Layers(0,sea),
            "premultiplied water and dry underpaint recompose the original foam and the adjacent water exactly");
        check(scene.Water!.Source(water)==wall &&
            OrbitArt.Shore(scene,wall,Vector3.UnitY,true)==foam &&
            OrbitArt.Shore(scene,wall,Vector3.UnitY,false)==stone &&
            OrbitArt.Shore(scene,water,Vector3.UnitZ,false)!=sea,
            "rotating separates the shore paint while reflection depth still samples the entire angled face");
        var waterSurface=scene.Water!;
        var unlit=new Vector3[w*h];
        var rim=waterSurface.Prepare(wall,0,null,Vector3.One,unlit,unlit,unlit,unlit);
        var reflectedBank=waterSurface.Prepare(water,0,null,Vector3.One,unlit,unlit,unlit,unlit);
        var dryRock=new Vector3(stone&255,(stone>>8)&255,(stone>>16)&255);
        check(waterSurface.Source(water)==wall && reflectedBank.Mirror==water &&
            reflectedBank.Still==dryRock && reflectedBank.Mix>.6f,
            "the flat water reflects the depth-winning cliff's dry rock rather than its painted foam");
        var direct=new Vector3[w*h];
        direct[wall]=new(.25f,.5f,.125f);
        var litBank=waterSurface.Prepare(water,0,null,Vector3.One,direct,unlit,unlit,unlit);
        check(litBank.Still==dryRock*(Vector3.One+direct[wall]) && litBank.Mix==reflectedBank.Mix,
            "the reflected cliff carries the light on the source rock");
        int high=(toe-2)*w+x,dry=(toe-1)*w+x+2,isolated=(toe-2)*w+x+2;
        check(waterSurface.ReceivesLight(wall) && !waterSurface.Receiver(wall) &&
            waterSurface.ReceivesLight(high) && !waterSurface.ReceivesLight(dry) &&
            !waterSurface.ReceivesLight(isolated) && rim.Mirror==water && rim.Still==dryRock && rim.Mix==reflectedBank.Mix &&
            rim.Coverage is >0 and <1 &&
            rim.WaterShare.X!=rim.WaterShare.Z,
            "animated foam samples the adjacent reflection ray while retaining the dry stone's channel coverage");
        var profile=new uint[16*16];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            profile[v*16+u]=v<(u<8?9:14)?stone:v==14?foam:sea;
        var world=new WorldGeometry();
        world.ShoreToes[2*(w/16)+3]=WaterSurface.RockToes(profile);
        var authored=new Scene(scene.Frame with {World=world});
        var a=authored.Pick(54,41);
        var b=authored.Pick(57,46);
        check(a.Form==Form.Water && b.Form==Form.Water && a.Point.Z==b.Point.Z &&
            authored.Pick(54,39).Normal.Z>0 && authored.Pick(57,39).Normal.Z>0 &&
            authored.Terrain!.Shore(crest*w+54).Top<authored.Terrain.Shore(crest*w+57).Top &&
            authored.Terrain!.Shore(40*w+54).Bottom==a.Point.Z &&
            authored.Terrain.Shore(45*w+57).Bottom==b.Point.Z,
            "short and long native rock columns fit receding slopes to one water level");
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new Vector3(w/2,h/2,0));
        var view=new Survey(w,h,new(0,45),false,new uint[w*h],lens:lens);
        view.Draw(scene);
        check(view.SurfaceAt(x,toe-1) is { } projectedRock && view.SurfaceAt(x,toe) is { } projectedWater &&
            Math.Abs(projectedRock.Z-bank.Point.Z)<.005f && Math.Abs(projectedWater.Z-surface.Point.Z)<.005f,
            "both shoreline surfaces keep their own depth from the native camera");
    }

    static void NorthCrest(Action<bool,string> check)
    {
        const int w=160,h=160,top=64,toe=126,grass=69;
        var geometry=new MapGeometry(w,h);
        var profiles=new SpriteProfiles(w,h);
        // Same Buildings-layer course as the pinned wall, translated to a
        // small map. The cave and two side tiles identify the connected shelf.
        for(int y=0;y<4;y++)
        {
            for(int x=1;x<=3;x++)
                if(x!=2 || y==0)geometry.Register(1633+x-1+25*y,x,4+y);
            for(int x=4;x<=7;x++)geometry.Register(466+x-4+25*y,x,4+y);
        }
        geometry.Register(419,7,2);
        geometry.Register(444,7,3);
        for(int x=16;x<128;x++)
        for(int y=top;y<(x/16==2?top+16:toe);y++)profiles.Stone(x,y,120,y<grass);
        geometry.TraceCorners();
        var kinds=new List<Kind>{Kind.Ground};
        var sprites=new Dictionary<int,Sprite>();
        var owner=new int[w*h];
        geometry.Join(owner,kinds,sprites,profiles:profiles);
        var wall=sprites.Values.Single(s=>s.Kind==Kind.Ridge && s.X+s.Width==128);
        var mesh=profiles.CliffMesh(Proxy.Fit(wall))!;
        int column=120-wall.X;
        bool SameWorldY(int y,float toeY)
        {
            return mesh.Hit(column,y-wall.Y,out float z,out var normal) &&
                Math.Abs(y+.5f+z-toeY)<.001f && normal.Y>.99f;
        }
        check(wall.CliffRise==toe-grass &&
            Enumerable.Range(grass,toe-grass).All(y=>SameWorldY(y,toe)),
            "the marked northern wall rises vertically from the toe to the painted grass line");
        var shelf=sprites.Values.Single(s=>s.Kind==Kind.Ledge && s.X+s.Width==128 && s.Y==0);
        check(shelf.Level+MapGeometry.Lift==toe-grass && geometry.Base(120,60)==toe-grass,
            "the raised north shelf and its tree roots meet the top of the reconstructed cliff");
    }

    static void OrchardFruit(Action<bool,string> check)
    {
        const int w=64,h=96;
        var profiles=new SpriteProfiles(w,h);
        var tree=new Sprite(Kind.FruitTree,8,8,48,72);
        var stamp=profiles.Shape(1,8,8,48,72)!;
        for(int y=8;y<80;y++)
        for(int x=8;x<56;x++)stamp.Set(x,y,90);
        var fruit=new Cutout(24,43,8,8){OrchardFruit=true};
        fruit.Paint(24,40,0xff33ccff);
        var world=new WorldGeometry();
        world.Sign(2,fruit,32,78,false);
        world.ScenerySigns.Add(2);
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h),tree,new Sprite(Kind.Decor,24,40,1,1)},
            Array.Empty<Vector2>()){Profiles=profiles,World=world});
        var parent=scene.Proxies[1];
        check(parent.Mesh!=null && fruit.PlaneY-40-.5f>parent.Intersect(24.5f,40.5f).Z &&
            fruit.AnchorX==32 && fruit.AnchorY==78,
            "fruit sits ahead of the represented canopy while sharing the tree's ground support");
    }
}
