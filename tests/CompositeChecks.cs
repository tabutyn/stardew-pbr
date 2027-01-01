using System.Diagnostics;
using System.Numerics;
using StardewPBR;

// The consumer context stands in for MonoGame. Read back only here, to
// validate both output textures after the cross-context GPU wait.
internal static unsafe class CompositeChecks
{
    internal static void Controls(Action<bool,string> check)
    {
        ProbeChecks.Controls(check);
        var set=new RenderSettings();
        check(Enum.GetValues<RenderFeature>().All(set.On),"aperture and visible fish start on");
        var graded=set.AdjustOcclusion(313);
        check(graded.Occlusion==325 && graded.AdjustOcclusion(-1).Occlusion==0 &&
            graded.AdjustOcclusion(1000).Occlusion==600,"ambient occlusion snaps and clamps");
        var migrated=System.Text.Json.JsonSerializer.Deserialize<RenderSettings>(
            """{"Enabled":false,"Geometry3D":false,"SoftShadows":false}""");
        check(migrated==set,"old flags cannot disable the renderer, geometry or cascades");
        var saved=set.Set(RenderFeature.Fish,false).Set(RenderFeature.Aperture,false);
        var json=System.Text.Json.JsonSerializer.Serialize(saved);
        check(System.Text.Json.JsonSerializer.Deserialize<RenderSettings>(json)==saved &&
            !saved.ApertureCamera && !saved.VisibleFish && !json.Contains("Radius") && !json.Contains("Count"),
            "the scene flags persist without saving lens or light tuning");
        check(System.Text.Json.JsonSerializer.Deserialize<RenderSettings>(
            """{"CameraCount":1,"ApertureRadius":0,"LightRadius":0,"PointCount":1}""")==set,
            "legacy sliders cannot alter the fixed renderer defaults");
        var bulb=set with {OrbEnabled=false,OrbSizePercent=250,OrbBrightnessPercent=55};
        check(bulb.OrbScale==2 && (set with {OrbSizePercent=0}).OrbScale==.5f &&
            System.Text.Json.JsonSerializer.Deserialize<RenderSettings>(
                System.Text.Json.JsonSerializer.Serialize(bulb))==bulb,
            "orb preferences persist with bounded size and independent power");
    }

    internal static void Hardware(Action<bool,string> check,bool bench,string[]? study=null,bool timings=false,bool panelsOnly=false,bool framesOnly=false)
    {
        using var host=new ShadowContext(legacy:OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("PBR_TEST_CORE")!="1");
        host.Begin();
        try
        {
            const int w=320,h=180;
            uint Texture()
            {
                uint id;
                ((delegate* unmanaged<int,uint*,void>)host.Get("GenTextures"))(1,&id);
                ((delegate* unmanaged<uint,uint,void>)host.Get("BindTexture"))(3553,id);
                ((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)host.Get("TexImage2D"))
                    (3553,0,0x8058,w,h,0,0x1908,0x1401,null);
                return id;
            }
            uint[] Read(uint id)
            {
                var colors=new uint[w*h];
                ((delegate* unmanaged<uint,uint,void>)host.Get("BindTexture"))(3553,id);
                fixed(uint* p=colors)((delegate* unmanaged<uint,int,uint,uint,void*,void>)host.Get("GetTexImage"))(3553,0,0x1908,0x1401,p);
                return colors;
            }
            var dest=new Targets(Texture(),Texture(),Texture(),Texture());
            using var gpu=new ShadowDevice(new ShadowContext(share:true));
            gpu.InitializeComposite();
            Console.WriteLine($"Shared compositor on {gpu.Renderer}");
            if(panelsOnly || study==null && !bench)
            {
                // 320 x 180 x 96 bytes crosses the 4 MiB staging boundary
                // inside a dirty band. Compare both render targets to a
                // cold upload using the same receiver values.
                var batch=new GpuFrame{Width=w,Height=h,Rows=h,Eye=Vector3.UnitZ,
                    Ambient=new(.15f),Source=new(220,140,20),Data=new Receiver[w*h]};
                Array.Fill(batch.Data,Receiver.Background(new(17,18,19)));
                gpu.Composite(batch,dest);
                var emptyColor=Read(dest.Color);
                batch.Edit(false);
                for(int i=0;i<w*h;i++)
                    batch.Store(i,new(new(i%w+.5f,i/w+.5f,0,1),new(Vector3.UnitZ,0),
                        new(Vector3.UnitZ,1),new(Vector3.One,-1),default,default));
                gpu.Composite(batch,dest);
                var color=Read(dest.Color);
                var emission=Read(dest.Emit);
                batch.Edit(true);
                gpu.Composite(batch,dest);
                check(!color.SequenceEqual(emptyColor) && color.SequenceEqual(Read(dest.Color)) &&
                    emission.SequenceEqual(Read(dest.Emit)),"multi-batch receiver upload matches both cold targets");
            }
            if(panelsOnly)
            {
                PanelChecks.Run(gpu,dest.Color,check);
                return;
            }
            if(study!=null)
            {
                if(study.Length>=2 && study[1]=="energy")SurfaceLightChecks.Run(gpu,dest.Color,Read,check);
                else TransportStudy.Run(gpu,dest.Color,host,Read,study);
                return;
            }
            // One neutral patch stays fixed while the rest of the screen
            // changes. The whole frame must meter together, including edges.
            {
                var image=new uint[w*h];
                var settings=new RenderSettings {LevelingPercent=100,LevelLimit=7};
                void Paint(uint rgb)
                {
                    Array.Fill(image,rgb);
                    image[0]=image[^1]=0xab505050;
                    image[w*h/2]=0xab282828;
                    ((delegate* unmanaged<uint,uint,void>)host.Get("BindTexture"))(3553,dest.Color);
                    ((delegate* unmanaged<uint,uint,int,void>)host.Get("TexParameteri"))(3553,0x2801,0x2600);
                    fixed(uint* p=image)((delegate* unmanaged<uint,int,int,int,int,int,uint,uint,void*,void>)host.Get("TexSubImage2D"))
                        (3553,0,0,0,w,h,0x1908,0x1401,p);
                }
                double time=0;
                uint[] Meter(int frames)
                {
                    for(int j=0;j<frames;j++)gpu.LevelView(dest.Color,dest.Emit,w,h,settings,time+=.1);
                    return Read(dest.Emit);
                }
                Paint(0xff090909);
                var start=Meter(1);
                var lifted=Meter(30);
                check((start[0]&255)>80 && (start[0]&255)<(lifted[0]&255) && (lifted[0]&255) is >=106 and <=110 &&
                    lifted[0]==lifted[^1] && (lifted[0]>>24)==0xab && (lifted[w*h/2]&255)<80 &&
                    Read(dest.Color).SequenceEqual(image),"bounded view gain eases up uniformly while preserving alpha, contrast and original RGB");
                Paint(0xffdedede);
                var changing=Meter(1);
                var dimmed=Meter(30);
                check((changing[0]&255)>80 && (dimmed[0]&255) is >=48 and <=51 &&
                    (dimmed[1]&255)>(lifted[1]&255),"bright surroundings ease exposure down while bright rooms stay brighter than dark rooms");
                settings=settings with {LevelLimit=0};
                check(Meter(1).SequenceEqual(image),"zero gain limit is an exact bypass");
                settings=new RenderSettings();
                Paint(0xff101010);
                var low=Meter(45);
                Paint(0xff404040);
                var dayMeter=Meter(45);
                check((low[1]&255)>32 && (low[1]&255)<(dayMeter[1]&255) &&
                      (dayMeter[1]&255)<2*(low[1]&255),
                    $"default eye adaptation narrows the gap between dim and daylit rooms ({low[1]&255}, {dayMeter[1]&255})");
            }
            var menu=new MenuRelief(w*4,h*4);
            menu.Cells[0]=new(Vector3.UnitZ,new Material(.75f,.36f),1,false);
            var ui=new GpuFrame();
            ui.Interface(menu,new(2,2),300,1);
            gpu.Composite(ui,dest);
            check((Read(dest.Emit)[0]&255)>0 && Read(dest.Color)[1]==0xffffffff,"GPU menu pass shades material and preserves empty pixels");
            {
                var face=new MenuRelief(w,h,true);
                var pixels=new uint[64*64];
                for(int y=4;y<60;y++)for(int x=10;x<54;x++)
                    pixels[64*y+x]=x<32?0xff8290a0:0xffb8bada;
                var meshFace=new PortraitMesh(pixels,64,0,0,64,64);
                face.Stamp(new(pixels,64,64,new(96,26),new(128,0),new(0,128),default,new(64,64),1,MenuLayer.Icon),meshFace);
                const int test=90*w+118;
                uint[] RenderFace(int x)
                {
                    ui.Interface(face,new(x,90),175,1);
                    gpu.Composite(ui,dest);
                    return Read(dest.Color);
                }
                var l=RenderFace(56);
                var r=RenderFace(180);
                var expected=MenuRelief.Light(face.Cells[test],new(-62.5f,-.5f),175);
                check(l[0]==0xffffffff && (l[test]&255)>(r[test]&255)+15 &&
                    Math.Abs((l[test]&255)-expected.Scale*255)<=1,
                    $"portrait GPU relief follows pointer and agrees with mesh lighting ({l[test]&255}/{r[test]&255}, expected {expected.Scale*255:F1})");
            }
            var panel=new MeshBuilder();
            panel.Quad(new(0,0,0),new(12,0,0),new(12,0,22),new(0,0,22));
            var mesh=panel.Finish();
            var frame=new GpuFrame{Width=w,Height=h,Rows=h,Data=new Receiver[w*h],Eye=Vector3.UnitZ,
                Source=new(160,50,24),Ambient=new(.15f),Landscape=new[]{new ModelInstance(mesh,new(154,70,0))}};
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                frame.Data[y*w+x]=new(new(x+.5f,y+.5f,0,1),new(Vector3.UnitZ,0),new(Vector3.UnitZ,1),new(Vector3.One,-1),default,default);
            frame.Data[0]=frame.Data[0] with {Glow=new Vector4(0,0,0,Receiver.BedInk(new(40,100,180)))};
            frame.Data[1]=frame.Data[1] with {Position=new(1.5f,70.5f,70,3),Glow=new(0,0,0,60)};
            frame.Settings=new();
            gpu.Composite(frame,dest);
            var soft=Read(dest.Color);
            var glow=Read(dest.Emit);
            check(gpu.CursorFaces==6 && gpu.CursorSolves>0,"one static six-face cursor capture feeds all four live levels");
            check(soft[90*w+160]!=soft[90*w+135] && (soft[90*w+160]>>24)>200,"a blocker darkens the center receiver");
            int solved=gpu.CursorSolves;
            frame.CursorGain=LanternMotion.PointerGain;
            int fullDepth=gpu.DepthPasses;
            gpu.Composite(frame,dest);
            var dimPointer=Read(dest.Color);
            var dimEmit=Read(dest.Emit);
            check(gpu.DepthPasses==fullDepth && solved==gpu.CursorSolves,"switching cursor power reuses the same triangle shadow maps");
            frame.CursorGain=0;
            gpu.Composite(frame,dest);
            var stowed=Read(dest.Color);
            // The red residue and highlight channels are linear here.
            int poolIndex=50*w+160;
            bool HalfPower(int a,int b,int off)=>a>b && b>off && Math.Abs((b-off)*2-(a-off))<=4;
            int R(uint[] pixels)=>(int)(pixels[poolIndex]&255);
            check(HalfPower(R(soft),R(dimPointer),R(stowed)) && HalfPower(R(glow),R(dimEmit),R(Read(dest.Emit))) &&
                  dimPointer[90*w+160]==stowed[90*w+160],
                $"cursor light keeps the dark core with half diffuse and highlight ({R(soft)}, {R(dimPointer)}, {R(glow)}, {R(dimEmit)})");
            int quiet=gpu.DepthPasses;
            frame.Source+=new Vector3(30,10,0);
            gpu.Composite(frame,dest);
            check(stowed[90*w+160]==stowed[90*w+135] && stowed.SequenceEqual(Read(dest.Color)) &&
                (Read(dest.Emit)[50*w+160]&0xffffff)==0 && quiet==gpu.DepthPasses,
                "a muted pointer casts no shadow, emits no light and spends no extra cube passes on motion");
            frame.Source-=new Vector3(30,10,0);
            frame.CursorGain=1;
            gpu.Composite(frame,dest);
            check(Read(dest.Color).SequenceEqual(soft) && Read(dest.Emit).SequenceEqual(glow),
                "reequipping restores the same GPU pool and penumbra");
            check(Math.Abs((int)(glow[0]&255)-6)<=1 && Math.Abs((int)(glow[0]>>8&255)-15)<=1 &&
                Math.Abs((int)(glow[0]>>16&255)-27)<=1,
                "packed underwater red, green and blue channels receive the same diffuse light in the GPU compositor");
            check((glow[1]&0xffffff)==0,"a raised actor's support elevation cannot emit red lakebed light");
            check((soft[90*w+160]>>24)>200 && Enumerable.Range(140,17).Any(x=>
                (soft[90*w+x]>>24)>5 && (soft[90*w+x]>>24)<205),
                "partly occluded cursor cascade produces a penumbra beside the dark core");
            check((glow[50*w+160]&255)>0 && (glow[0]>>24)==255,"second GPU output carries highlights and coverage");
            gpu.Inspect=LightInspection.CursorShadow;
            gpu.Composite(frame,dest);
            var visibility=Read(dest.Emit);
            check((visibility[90*w+160]&255)==0 && (visibility[90*w+132]&255)==255 &&
                Enumerable.Range(140,17).Any(x=>(visibility[90*w+x]&255) is >0 and <255),
                "cursor visibility isolates clear, opaque and partial sectors in the same pool");
            var oldPanel=frame.Landscape;
            frame.Landscape=Array.Empty<ModelInstance>();frame.Moving=oldPanel;
            gpu.Composite(frame,dest);
            check(Read(dest.Emit).SequenceEqual(visibility),"identical static and posed meshes cast the same cursor shadow");
            frame.Moving=new[]{oldPanel[0] with {Offset=new(186,70,0)}};
            gpu.Composite(frame,dest);
            check((Read(dest.Emit)[90*w+160]&255)==255,"moving a caster clears the old cursor umbra immediately");
            frame.Landscape=oldPanel;frame.Moving=Array.Empty<ModelInstance>();
            gpu.Inspect=LightInspection.Combined;
            gpu.Composite(frame,dest);
            check(Read(dest.Color).SequenceEqual(soft),"restoring static geometry restores cursor shadows");
            // The Forest's southern bank is two courses below datum.
            // Translate the complete light, blocker and receiver together.
            var shift=new Vector3(0,-108,-108);
            var lowBank=new GpuFrame{Width=w,Height=h,Rows=h,Eye=frame.Eye,Ambient=frame.Ambient,
                Data=frame.Data.Select(r=>r with {Position=r.Position+new Vector4(shift,0)}).ToArray(),
                Landscape=new[]{new ModelInstance(mesh,new Vector3(154,70,0)+shift)},Source=frame.Source+shift};
            gpu.Composite(lowBank,dest);
            var lowPixels=Read(dest.Color);
            check(Enumerable.Range(35,65).All(y=>lowPixels[y*w+160]==soft[y*w+160]),
                "cursor lighting and shadow contacts survive a two-course drop on the Forest bank");
            gpu.Composite(frame,dest);
            int before=gpu.DepthPasses;
            long transferred=gpu.TransferBytes;
            frame.Edit(false);
            gpu.Composite(frame,dest);
            check(gpu.DepthPasses==before && Read(dest.Color).SequenceEqual(soft),"steady lights reuse all resident depth textures");
            check(gpu.TransferBytes==transferred,"a stationary surface needs no repeat upload");
            frame.Edit(false);
            frame.Store(0,Receiver.Background(new(17,68,219)));
            gpu.Composite(frame,dest);
            check(gpu.TransferBytes-transferred==16*sizeof(Receiver),"one changed cell sends only its column in one band");
            frame.Sky=new(Vector3.Normalize(new Vector3(0,-1,.4f)),default,new(.5f),default,0);
            gpu.Composite(frame,dest);
            var day=Read(dest.Color);
            check(gpu.DepthPasses==before+1 && day[90*w+160]==soft[90*w+160] && day[90*w+135]!=soft[90*w+135],
                "sun changes refresh only the populated sun layer and respect the wall");
            frame.Landscape=Array.Empty<ModelInstance>();
            gpu.Composite(frame,dest);
            check((Read(dest.Color)[90*w+160]>>24)<150,"clearing a caster removes its shadow");
            frame.Preview=true;
            frame.Data[0]=Receiver.Background(new(17,68,219));
            gpu.Composite(frame,new(dest.Color));
            check(Read(dest.Color)[0]==0xffdb4411,"preview writes a single shared RGB target");
            GpuComposite.Start(Console.WriteLine);
            try
            {
                var actual=GpuComposite.Device??throw new Exception("Missing game compositor");
                var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)110,w*h*3).ToArray(),new int[w*h],
                    new[]{new Sprite(Kind.Ground,0,0,w,h)},new[]{new Vector2(80,70)}) {Reconstruction=Reconstruction.Game});
                var engine=new Lighting(scene);
                var poses=new[]{new Cutout(150,90,12,18,dx:1,dy:2)};
                for(int y=74;y<90;y++)for(int x=146;x<154;x++)poses[0].Paint(x,y,0xff787878);
                // The cold reference has no local bounce history. Use the steady
                // grid for byte comparisons against that reference.
                // ProbeChecks exercises the progressive local feedback separately.
                actual.RequestGrid(ProbeQuality.Balanced);
                var live=new LightWindow(w,h){View=new(0,0,w,h,128,72),Sky=Sky.Interior,Actors=poses,
                    RequestedLantern=new Vector3(138,80,25)};
                engine.PrepareLive(live);
                var packet=engine.Receivers(live,poses,null,null);
                actual.Composite(packet,dest);
                var pixels=Read(dest.Color);
                check(live.Deferred && packet.Fixtures.Count==1 && live.Fixed==LightMaps.Empty &&
                    pixels[80*w+150]==0 && Read(dest.PatchEmit)[0]>>24==255,
                    "live receivers, fixtures and the fractional actor patch bypass CPU depth");
                // The emitter at (138,80,25) projects to row 55. Its
                // diameter comes from the same radius as lamp collisions.
                var orb=Read(dest.Emit);
                int OrbRed(int x,int y)=>(int)(orb[y*w+x]&255);
                check(OrbRed(137,55)>220 && OrbRed(135,55)>95 && OrbRed(134,55)<100 &&
                      Math.Abs(OrbRed(138,52)-OrbRed(135,55))<=2 && OrbRed(138,51)<100,
                    $"the live orb follows the suspended lamp and projected radius ({OrbRed(137,55)}, {OrbRed(135,55)}, {OrbRed(134,55)}, {OrbRed(138,52)}, {OrbRed(138,51)})");
                packet.Settings=packet.Settings with {OrbSizePercent=200};
                actual.Composite(packet,dest);
                var large=Read(dest.Emit);
                packet.CursorGain=.15f;
                actual.Composite(packet,dest);
                var dim=Read(dest.Emit);
                packet.CursorGain=0;
                actual.Composite(packet,dest);
                var off=Read(dest.Emit);
                check((large[55*w+134]&255)>140 && (dim[55*w+137]&255)<100 && (off[55*w+137]&255)<(dim[55*w+137]&255),
                    "the same stationary orb resizes, dims and switches off immediately");
                packet.CursorGain=1;
                packet.Settings=RenderSettings.Current;
                actual.Composite(packet,dest);
                long uploaded=actual.TransferBytes;
                live.RequestedLantern+=Vector3.UnitX;
                check(live.Next(scene,live.View with {LampX=129},.01f,false,poses,live.RequestedLantern)==LightUpdate.None,
                    "a cursor-only move bypasses background preparation");
                engine.PrepareLive(live);
                actual.Composite(engine.Receivers(live,poses,null,null),dest);
                check(uploaded==actual.TransferBytes,"moving the cursor reuses the entire static receiver texture");
                actual.Composite(engine.Receivers(live,Array.Empty<Cutout>(),null,null),dest);
                check(Read(dest.Color)[80*w+150]!=0,"removing the farmer restores the underlying light field");
                // Compare the same pose and revision before the two cameras
                // apply color. A tilted camera alone cannot check registration.
                var registered=new Survey(w,h,new(0,Reconstruction.Game.Pitch),false,new uint[w*h],
                    lens:new(w,h,Vector3.Zero,Vector2.Zero),calibration:Reconstruction.Game);
                packet=engine.Receivers(live,poses,null,null);
                registered.Draw(scene,poses,new OrbitLight(scene,Sky.Interior,packet.Source,poses));
                var camera=registered.Deferred!;
                check(camera.World==packet.World && camera.Landscape==packet.Landscape &&
                    camera.Moving.SequenceEqual(packet.Moving) && camera.Moving.Length==1 &&
                    camera.Supports[0]==packet.Supports[0],"both cameras submit identical casters, offsets and support");
                int contacts=0,materialErrors=0,actorContacts=0;
                for(int y=2;y<h-2;y++)
                for(int x=2;x<w-2;x++)
                {
                    int index=y*w+x;
                    var a=packet.Data[index];var b=camera.Data[index];
                    if(a.Position.W>=3 && b.Position.W>=3){actorContacts++;continue;}
                    if(a.Position.W!=1 || b.Position.W!=1)continue;
                    if(Vector4.Distance(a.Position,b.Position)<.001f)contacts++;
                    if(a.Face.W!=b.Face.W || a.Normal.W!=b.Normal.W)materialErrors++;
                }
                check(contacts>w*h*.90 && actorContacts>65,
                    $"reference-camera ground depth and moving ownership ({contacts} ground, {actorContacts} actor)");
                check(materialErrors==0,$"registered ground finish differences: {materialErrors}");
                // The camera can pan or reverse in either axis, with a separate
                // moving patch. Compare retained CPU and GPU data to a
                // fresh packet, including live fields rather than previews.
                // Also replay the series with adaptive GI enabled on both
                // devices. Only receiver uploads differ, never the GI history.
                foreach(bool refine in new[]{false,true})
                {
                    if(refine)
                    {
                        actual.RequestGrid(ProbeQuality.Adaptive);
                        gpu.RequestGrid(ProbeQuality.Adaptive);
                    }
                    int sw=w+24,sh=h+19;
                    var scrollScene=new Scene(new Frame(sw,sh,Enumerable.Repeat((byte)161,sw*sh*3).ToArray(),new int[sw*sh],
                        new[]{new Sprite(Kind.Ground,0,0,sw,sh)},Array.Empty<Vector2>()){Reconstruction=Reconstruction.Game});
                    var scroll=new Lighting(scrollScene);
                    var view=new LightWindow(w,h){Sky=Sky.Interior,Actors=poses,RequestedLantern=new Vector3(131,80,25)};
                    long fullBytes=0,sent=0;
                    bool same=true;
                    foreach(var (dx,dy) in new[]{(0,0),(1,0),(1,9),(15,8),(2,1),(0,0)})
                    {
                        view.View=new(dx,dy,w,h,129,71);
                        var scrollActors=dy is 9 or 1?Array.Empty<Cutout>():poses;
                        view.Actors=scrollActors;
                        scroll.PrepareLive(view);
                        var next=scroll.Receivers(view,scrollActors,null,null);
                        var start=actual.TransferBytes;
                        actual.Composite(next,dest);
                        var blended=Read(dest.Color);var addedLight=Read(dest.Emit);
                        if(dx+dy>0){sent+=actual.TransferBytes-start;fullBytes+=(long)w*next.Rows*sizeof(Receiver);}
                        var cold=new Lighting(scrollScene);
                        var other=new LightWindow(w,h){View=view.View,Sky=view.Sky,Actors=scrollActors,RequestedLantern=view.RequestedLantern};
                        cold.PrepareLive(other);
                        var rebuilt=cold.Receivers(other,scrollActors,null,null);
                        // The retained cache wraps in storage. Compare every logical pixel.
                        for(int i=0;i<w*h;i++)same&=next.Data[next.Address(i)]==rebuilt.Data[i];
                        // Force a new upload on the reference device only.
                        gpu.Composite(rebuilt,dest);
                        same&=Read(dest.Color).SequenceEqual(blended) && Read(dest.Emit).SequenceEqual(addedLight);
                    }
                    check(same && sent<fullBytes/3,$"two-axis camera scroll matches a cold rebuild with a moving actor ({sent} vs {fullBytes} bytes, adaptive {refine})");
                    if(refine)
                    {
                        actual.RequestGrid(ProbeQuality.Balanced);
                        gpu.RequestGrid(ProbeQuality.Standard);
                    }
                }
                // A live tracker may reuse its array while replacing one tree.
                var original=poses[0];
                var stationary=packet.Landscape;
                poses[0]=new Cutout(182,90,12,18,dx:1,dy:2);
                for(int y=74;y<90;y++)for(int x=178;x<186;x++)poses[0].Paint(x,y,0xff787878);
                packet=engine.Receivers(live,poses,null,null);
                check(packet.PoseChanged && packet.Landscape==stationary && packet.Moving.Length==1 &&
                    packet.Moving[0]==scene.World.Panel(poses[0]) && packet.Data[80*w+150].Position.W==1 &&
                    packet.Data[80*w+182].Position.W>=3,"replacing a pose in place restores the old receiver and updates its caster");
                packet=engine.Receivers(live,poses.ToArray(),null,null);
                check(!packet.PoseChanged && packet.Landscape==stationary,"an equivalent ordered pose snapshot keeps the landscape and casters");
                poses[0]=original;
                registered.Draw(scene,Array.Empty<Cutout>(),new OrbitLight(scene,Sky.Interior,packet.Source));
                packet=engine.Receivers(live,Array.Empty<Cutout>(),null,null);
                check(registered.Deferred!.Moving.Length==0 && packet.Moving.Length==0 &&
                    registered.Deferred.Data[80*w+150].Position.W==1 && packet.Data[80*w+150].Position.W==1 &&
                    registered.Deferred.Landscape==camera.Landscape,"both cameras uncover the same ground after removal");
                var survey=new Survey(w,h,new Orbit(23,40),false,new uint[w*h],mesh:Survey.Prepare(scene),
                    calibration:Reconstruction.Game);
                survey.Draw(scene,poses,new OrbitLight(scene,Sky.Interior,packet.Source,poses));
                check(survey.Deferred!=null && survey.Deferred.Landscape==packet.Landscape &&
                    survey.Deferred.Moving[0].Model==scene.World.Panel(poses[0]).Model,"preview submits the same land and actor meshes");
                actual.Composite(survey.Deferred!,new(dest.Color));
                check(Read(dest.Color).Distinct().Count()>10,"free camera renders lit RGB through the shared shader");
                actual.Composite(engine.Snapshot(125,55,Sky.Interior,0,Options.Default),new(dest.Color));
                check(Read(dest.Color).Distinct().Count()>10,"the reference camera shares the compositor");
                var inspection=new GpuFrame{Width=w,Height=h,Rows=h,Data=frame.Data.ToArray(),Eye=Vector3.UnitZ,
                    Source=frame.Source,Ambient=frame.Ambient,Landscape=frame.Landscape,
                    Sky=new Sky(Vector3.Normalize(new(0,-1,1)),Vector3.One,Vector3.One,default,0)};
                inspection.Data[3]=inspection.Data[3] with {Position=new(3,0,0,1.5f),Glow=new(99,100,250,0),
                    Tint=new(Vector3.One,Receiver.MirrorInk(new(23,60,221)))};
                actual.Inspect=LightInspection.Reflections;
                actual.Composite(inspection,dest);
                var reflection=Read(dest.Emit);
                check((reflection[3]&0xffffff)==0xdd3c17 && (reflection[0]&0xffffff)==0,
                    "reflections exclude foreground fish, glow and bed ink in the live blend");
                actual.Inspect=LightInspection.Height;
                actual.Composite(inspection,dest);
                var height=Read(dest.Emit);
                check((height[1]&255)>(height[0]&255),"height inspection reads the actual raised actor surface");
                actual.Inspect=LightInspection.Shadows;
                actual.Composite(inspection,dest);
                var shadow=Read(dest.Emit);
                check(shadow.Any(c=>(c&255)<64) && shadow.Any(c=>(c&255)>190),
                    "live shadow inspection separates a blocker from free sun receivers");
                actual.Inspect=LightInspection.Combined;
                var aoChannel=ReviewLayers.NextWorldChannel(DisplayMode.Roughness);
                static bool Grey(uint c)=>(c&0xffffff)==(c&255)*0x10101;
                live.View=live.View with {Mode=aoChannel};
                engine.PrepareLive(live);
                packet=engine.Receivers(live,poses,null,null);
                // Production samples patchBounds only. Outside that viewport
                // the reusable texture can contain arbitrary previous pixels.
                var priorPatch=Read(dest.PatchEmit);
                actual.Composite(packet,dest);
                var aoPatch=Read(dest.PatchEmit);
                var bounds=packet.Patch!;
                bool greyPatch=bounds is {Width:>0,Height:>0} && bounds.Width<=w && bounds.Height<=h;
                bool untouched=true;
                for(int i=0;i<aoPatch.Length;i++)
                {
                    if(i%w<bounds.Width && i/w<bounds.Height)greyPatch&=Grey(aoPatch[i]);
                    else untouched&=aoPatch[i]==priorPatch[i];
                }
                check(aoChannel==DisplayMode.Occlusion && packet.InspectOcclusion &&
                    Read(dest.Emit).All(Grey) && greyPatch,
                    "C after Roughness shows the grayscale occlusion map including the live farmer patch");
                check(untouched,"the occlusion pass preserves every pixel outside the fractional patch");
                var inspect=new Survey(w,h,new Orbit(23,40),false,new uint[w*h],mesh:Survey.Prepare(scene),
                    calibration:Reconstruction.Game,channel:aoChannel);
                inspect.Draw(scene,poses,new OrbitLight(scene,Sky.Interior,packet.Source,poses));
                actual.Composite(inspect.Deferred!,new(dest.Color));
                check(inspect.Deferred!.InspectOcclusion && Read(dest.Color).All(Grey) &&
                    engine.Snapshot(125,55,Sky.Interior,0,Options.Default,aoChannel).InspectOcclusion,
                    "orbit and F9 inspect the shared visibility map");
                live.View=live.View with {Mode=ReviewLayers.NextWorldChannel(aoChannel)};
                engine.PrepareLive(live);
                check(live.View.Mode==DisplayMode.Lit && !engine.Receivers(live,poses,null,null).InspectOcclusion,
                    "leaving occlusion restores RGB without changing the saved 3D settings");
                // Keep the camera, receiver and distant lantern fixed. Only
                // the moving mesh and the game's time of day may change.
                var ground=new GpuFrame();
                uint[] Daylight(float minute,Cutout[] items,bool wall=false,bool torch=false)
                {
                    var sky=Sky.At(minute,1140,1200,0,0);
                    ground.Begin(scene,items,w,h,new(-300,0,24),sky,sky.Ambient,Vector3.UnitZ,true);
                    var n=wall?Vector3.UnitY:Vector3.UnitZ;
                    if(torch)ground.Fixtures.Add(new(new(160.5f,90.5f,18),new(1,.68f,.25f),90));
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                        ground.Data[y*w+x]=new(new(x+.5f,wall?90:y+.5f,wall?90-y:0,1),new(n,0),new(n,1),
                            new(160,160,160,-1),default,default);
                    actual.Composite(ground,new(dest.Color));
                    return Read(dest.Color);
                }
                var none=Array.Empty<Cutout>();
                const int sample=90*w+160;
                uint front=Daylight(540,none,wall:true)[sample]&255;
                uint rear=Daylight(960,none,wall:true)[sample]&255;
                uint overhead=Daylight(750,none,wall:true)[sample]&255;
                check(front>rear+15 && front>overhead+15,
                    "morning sun lights fronts before the overhead and afternoon sun leave them shaded");
                uint twilight=Daylight(1170,none)[sample]&255;
                uint dark=Daylight(1200,none)[sample]&255;
                var torch=Daylight(1200,none,torch:true);
                check(dark<32 && twilight>dark+20 && (torch[sample]&255)>dark+60 && (torch[0]&255)==dark,
                    "twilight gives way to a dark yard with a distinct local torch pool");
                var bare=Daylight(360,none);
                check(bare.Distinct().Count()==1,"low sun keeps a flat GPU receiver free of self-shadow speckles");
                var wood=new DropGeometry.Art(PropChecks.Pixels(),ForageForm.Wood).Fit(1,0,0,false)!;
                var item=new[]{wood.PlacePickup(152,72)};
                int ShadowSide(uint[] rgb)
                {
                    int balance=0;
                    for(int i=0;i<rgb.Length;i++)
                        if((rgb[i]&255)+15<(rgb[0]&255))balance+=Math.Sign(i%w-160);
                    return balance;
                }
                check(ShadowSide(Daylight(360,item))<0 && ShadowSide(Daylight(1080,item))>0 &&
                    Daylight(360,none).SequenceEqual(bare),
                    "GPU pickup shadow follows the sun and clears on collection without a lamp");
                {
                    var baseFrame=new Frame(w,h,Enumerable.Repeat((byte)110,w*h*3).ToArray(),new int[w*h],
                        new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()) {Reconstruction=Reconstruction.Game};
                    var surface=new Scene(baseFrame);
                    var pipe=new Lighting(surface);
                    var win=new LightWindow(w,h){View=new(0,0,w,h,144,123),Sky=Sky.Review,
                        RequestedLantern=new Vector3(144,123,21)};
                    pipe.PrepareLive(win);
                    (uint[] Sc,uint[] Em,Receiver[] R) DrawTrial(Lighting render,LightWindow win0,Cutout[] group)
                    {
                        var pkt=render.Receivers(win0,group,null,null);
                        for(int i=0;i<w*h;i++)
                            if(pkt.Mismatch(i,render.Coverage.Owners[i]))throw new InvalidOperationException($"Stale receiver at {i}");
                        actual.Composite(pkt,dest);
                        return (Read(dest.Color),Read(dest.Emit),pkt.Data.Take(w*h).ToArray());
                    }
                    var dry=DrawTrial(pipe,win,none);
                    int Different((uint[] Sc,uint[] Em,Receiver[] R) a,(uint[] Sc,uint[] Em,Receiver[] R) b)=>
                        Enumerable.Range(0,w*h).Count(i=>a.Sc[i]!=b.Sc[i] || a.Em[i]!=b.Em[i]);
                    var one=wood.PlacePickup(133,112);
                    var blocker=wood.PlacePickup(138,113);
                    var batch=new[]{one,blocker};
                    var nudgedBody=wood.Pose(one,DrawPose.From(new(134,112),default,Vector2.One,0));
                    var turned=wood.Pose(one,DrawPose.From(new(148,121),new(8,8),new(1.25f,.93f),.28f));
                    var publication=new PoseFrame();
                    var edits=new Dictionary<Cutout,Cutout>{{one,nudgedBody}};
                    var a=publication.Publish(batch,edits);
                    var b=publication.Publish(batch,edits);
                    edits[one]=turned;
                    var moved=publication.Publish(batch,edits);
                    check(ReferenceEquals(a,b) && a!=moved && a[0]==nudgedBody && moved[0]==turned &&
                        moved[1]==blocker && one!=nudgedBody && one.Left==nudgedBody.Left-1 &&
                        nudgedBody.SupportAnchor==one.SupportAnchor && turned.SupportAnchor==one.SupportAnchor,
                        "native translations and rotation publish independent poses with the original support");
                    var hidden=publication.Publish(batch,edits,new(){one});
                    check(hidden.Length==1 && hidden[0]==blocker && publication.Publish(batch,edits)[0]==turned,
                        "temporarily invisible items vacate their old receiver and reappear in the current pose");
                    var start=DrawTrial(pipe,win,batch);
                    var hitTrial=DrawTrial(pipe,win,a);
                    var after=DrawTrial(pipe,win,moved);
                    var empty=DrawTrial(pipe,win,none);
                    var direct=DrawTrial(pipe,win,moved);
                    check(Different(start,hitTrial)>0 && Different(hitTrial,after)>0 && Different(after,direct)==0 &&
                        after.R.SequenceEqual(direct.R) && Different(empty,dry)==0 && empty.R.SequenceEqual(dry.R),
                        "GPU overlapping hit and turn match a clean draw and restore both lighting outputs on removal");
                    var crowded=Enumerable.Range(0,144).Select(i=>wood.PlacePickup(10+i%16*17,16+i/16*15)).ToArray();
                    var all=DrawTrial(pipe,win,crowded);
                    var cleared=DrawTrial(pipe,win,none);
                    check(Different(all,dry)>0 && Different(cleared,dry)==0 && cleared.R.SequenceEqual(dry.R),
                        $"all 144 moving casters clear in one frame, including occlusion and receiver data ({Different(all,dry)} hit, {Different(cleared,dry)} stale, receivers {cleared.R.SequenceEqual(dry.R)})");
                }
                // Compare the same moving mesh on raised turf and level sand.
                // Ignore its own pixels and isolate direct sun from lamps and AO.
                var turf=new byte[(w+1)*(h+1)];
                Array.Fill(turf,(byte)(GroundTiers.StepHeight*GroundTiers.Units),0,(w+1)*90);
                // A black absorber cannot carry a reflected shadow. Test both
                // elevations using the same diffuse material.
                var yard=new Scene(new Frame(w,h,Enumerable.Repeat((byte)144,w*h*3).ToArray(),new int[w*h],
                    new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>(),
                    Tiles:new TileInfo[((w+15)/16)*((h+15)/16)])
                    {Reconstruction=Reconstruction.Game,TurfHeights=turf});
                var yardLight=new Lighting(yard);
                var walkers=new[]{46,136}.Select(y=>{
                    var actor=new Cutout(140,y,16,28){IsFarmer=true};
                    for(int j=y-27;j<y;j++)for(int x=134;x<146;x++)actor.Paint(x,j);
                    actor.Volume=ActorVolume.FromSprite(actor,.32f,ActorProfile.Default);
                    return actor;
                }).ToArray();
                var clear=new LightWindow(w,h){View=new(0,0,w,h,0,0),Sky=Sky.At(480,1140,1200,0,0),Actors=walkers,
                    RequestedLantern=new(-300,0,24)};
                yardLight.PrepareLive(clear);
                uint[] SunPass(Cutout[] actors)
                {
                    var field=yardLight.Receivers(clear,actors,null,null);
                    field.Settings=new(){AmbientOcclusionPercent=0};
                    actual.Composite(field,dest);
                    return Read(dest.Color);
                }
                var covered=SunPass(walkers);
                var uncovered=SunPass(none);
                int Footprint(int row)
                {
                    static int Green(uint pixel)=>(int)(pixel>>8&255)+255-(int)(pixel>>24);
                    int count=0;
                    for(int y=row;y<row+50;y++)for(int x=90;x<134;x++)
                        if(Green(uncovered[y*w+x])-Green(covered[y*w+x])>35)count++;
                    return count;
                }
                int grassPixels=Footprint(0),sandPixels=Footprint(90);
                check(yard.ActorSupport(walkers[0])==GroundTiers.StepHeight && yard.ActorSupport(walkers[1])==0 &&
                    grassPixels>40 && sandPixels>40 && Math.Abs(grassPixels-sandPixels)<25,
                    $"morning sun casts off-sprite shadows across raised grass ({grassPixels}) and sand ({sandPixels})");
                var walking=new Cutout(140,136,16,28,dx:2,dy:-1){IsFarmer=true};
                for(int y=109;y<136;y++)for(int x=134;x<146;x++)walking.Paint(x,y);
                walking.Volume=ActorVolume.FromSprite(walking,.18f,ActorProfile.Default);
                var shifted=yardLight.Receivers(clear,new[]{walking},null,null);
                int chest=120*w+140;
                var hit=shifted.Data[chest].Position;
                float z=walking.LocalHeight(140,120);
                check(hit.W==4 && MathF.Abs(hit.X-141)<.001f && MathF.Abs(hit.Y-z-120.25f)<.001f &&
                    MathF.Abs(hit.Z-z)<.001f,"walking farmer receivers follow both subpixel mesh offsets");

                // A tool or a pickup is drawn after the player. Give the
                // background a bright additive term that must never land
                // on the moving outline, even at a half-texel step.
                bool alignedInk=true;
                foreach(int dy in new[]{-1,0,1,2})
                foreach(int dx in new[]{-1,0,1,2})
                {
                    var wearer=new Cutout(141,137,16,28,dx:dx,dy:dy){IsFarmer=true};
                    for(int y=111;y<137;y++)for(int x=135;x<147;x++)
                        if(x!=135 || y%3!=0)wearer.Paint(x,y);
                    wearer.Volume=ActorVolume.FromSprite(wearer,.18f,ActorProfile.Default);
                    var tool=new Cutout(167,133,4,8,dx:1){IsHeldTool=true};
                    tool.Paint(167,130);
                    var packetBody=yardLight.Receivers(clear,new[]{wearer,tool,item[0]},null,null);
                    packetBody.Settings=new(){AmbientOcclusionPercent=0};
                    packetBody.Source=new(140,130,25);
                    actual.Composite(packetBody,dest);
                    var fix=packetBody.Patch;
                    if(fix==null){alignedInk&=(dx|dy)==0;continue;}
                    var addition=Read(dest.PatchEmit);
                    alignedInk&=fix.Owner==-1;
                    int litFloor=0;
                    for(int y=0;y<fix.Height;y++)
                    for(int x=0;x<fix.Width;x++)
                    {
                        bool painted=wearer.Covers(fix.X+((x-dx)>>2),fix.Y+((y-dy)>>2));
                        if((addition[y*w+x]&0xffffff)==0)continue;
                        if(painted)alignedInk=false;
                        else litFloor++;
                    }
                    alignedInk&=litFloor>0;
                }
                check(alignedInk,"all sixteen walking phases keep bright ground light off the farmer with a tool and a pickup");

                // At 06:20 the light reaches the front of the whole shaft.
                // A horizontal stump cap used to cut a dark stripe through it.
                var leaves=new uint[48*96];
                for(int row=6;row<82;row++)for(int col=3;col<45;col++)
                    if(row<55 || col>=21 && col<=27)leaves[row*48+col]=0xff317542;
                var bark=new uint[16*32];
                for(int row=12;row<32;row++)for(int col=3;col<13;col++)bark[row*16+col]=0xff734322;
                var maple=new TreeMotion(new(WildTreeForm.Maple),leaves,bark);
                uint[] Morning(Cutout[] plants,int indirect=100)
                {
                    var light=yardLight.Receivers(clear,plants,null,null);
                    light.Settings=new(){AmbientOcclusionPercent=0,IndirectPercent=indirect};
                    light.Sky=Sky.At(380,1140,1200,0,0);
                    light.Ambient=light.Sky.Ambient;
                    light.Source=new(-300,0,24);
                    actual.Composite(light,dest);
                    return Read(dest.Color);
                }
                var daylight=Morning(none);
                var grown=Morning(new[]{maple.Pose(140,136,0)});
                var strip=Enumerable.Range(119,10).Select(y=>Red(grown[y*w+141])).ToArray();
                check(strip.Min()>180 && strip.Max()-strip.Min()<20 &&
                    Enumerable.Range(0,40*w).Count(i=>Red(daylight[i])-Red(grown[i])>10)>20,
                    "low morning sun lights continuous bark across the maple joint while its shadow falls on the field");

                var directMaple=Morning(new[]{maple.Pose(140,136,0)},0);
                var underCrown=Enumerable.Range(0,40*w).Where(i=>Red(directMaple[i])<9 && Red(daylight[i])>80).ToArray();
                int returned=underCrown.Count(i=>Red(grown[i])>Red(directMaple[i])+10 && Red(grown[i])<Red(daylight[i])*.8);
                check(underCrown.Length>20 && returned>underCrown.Length*.8,
                    $"tree shade is near black without transport, skylight restores detail under the crown ({returned}/{underCrown.Length}, red {directMaple.Take(40*w).Min(v=>Red(v))} to {daylight.Take(40*w).Max(v=>Red(v))})");

                // Sweep across the grazing angles where one shadow texel
                // used to black out individual pixels for a single frame.
                var sweep=yardLight.Receivers(clear,walkers,null,null);
                sweep.Settings=new(){AmbientOcclusionPercent=0};
                var cells=Enumerable.Range(0,w*h).Where(i=>sweep.Data[i].Position.W==3).ToArray();
                var history=new Queue<uint[]>();
                static int Red(uint c)=>(int)(c&255)+255-(int)(c>>24);
                int spikes=0;
                for(int m=600;m<=975;m+=5)
                {
                    sweep.Sky=Sky.At(m,1140,1200,0,0);
                    sweep.Ambient=sweep.Sky.Ambient;
                    actual.Composite(sweep,dest);
                    var now=Read(dest.Color);
                    if(history.Count==2)
                    {
                        var first=history.Dequeue();
                        var previous=history.Peek();
                        foreach(int i in cells)
                            if(Math.Abs(Red(now[i])-Red(first[i]))<10 &&
                                Math.Abs(Red(previous[i])-Red(now[i]))>25)spikes++;
                    }
                    history.Enqueue(now);
                }
                check(cells.Length>500 && spikes<12,$"moving daylight keeps a stationary farmer stable ({spikes} isolated flashes)");
                var wallMesh=new MeshBuilder();
                wallMesh.Quad(new(0,175,0),new(300,175,0),new(300,175,150),new(0,175,150));
                sweep.Sky=Sky.Review;
                sweep.Ambient=Sky.Review.Ambient;
                actual.Composite(sweep,dest);
                int exposed=Red(Read(dest.Color)[chest]);
                var saved=sweep.Landscape;
                sweep.Landscape=new[]{new ModelInstance(wallMesh.Finish(),Vector3.Zero)};
                actual.Composite(sweep,dest);
                check(exposed>Red(Read(dest.Color)[chest])+35,
                    "a continuous wall still shades the farmer through the filtered visibility test");
                sweep.Landscape=saved;
                // Static and moving layers both cast a continuous penumbra
                // onto a ground receiver. The center remains in full shade.
                var panelField=new GpuFrame{Width=w,Height=h,Rows=h,Data=new Receiver[w*h],Eye=Vector3.UnitZ,
                    Source=new(-300,50,24),Ambient=new(.15f),Scale=Reconstruction.Game,
                    Settings=new(){AmbientOcclusionPercent=0},Preview=true,
                    Sky=new Sky(Vector3.Normalize(new(0,-1,.5f)),default,new(.95f),default,0)};
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                    panelField.Data[y*w+x]=new(new(x+.5f,y+.5f,0,1),new(Vector3.UnitZ,0),new(Vector3.UnitZ,1),
                        new(200,200,200,-1),default,default);
                panelField.Landscape=new[]{new ModelInstance(mesh,new(154,70,0))};
                actual.Composite(panelField,new(dest.Color));
                var penumbra=Read(dest.Color);
                panelField.Moving=panelField.Landscape;
                panelField.Landscape=Array.Empty<ModelInstance>();
                actual.Composite(panelField,new(dest.Color));
                var edge=penumbra.Skip(w*80+149).Take(22).Select(Red).ToArray();
                check(penumbra.SequenceEqual(Read(dest.Color)) && edge[0]>edge[11]+40 &&
                    edge.Skip(1).Take(9).Any(v=>v>edge[11]+4 && v<edge[0]-4),
                    "static and moving casters give the same filtered edge and solid core on terrain");
                // Put the sand on the actual surface so the live multiply and
                // reference camera sample exactly the same material.
                const int mid=90*w+160;
                var sand=new Vector4(245,177,42,-1);
                var pathSurface=new Scene(scene.Frame with {
                    Rgb=Enumerable.Range(0,3*w*h).Select(i=>(byte)sand[i%3]).ToArray()});
                ground.Begin(pathSurface,none,w,h,new(160.5f,90.5f,31),Sky.Review,Sky.Review.Ambient,Vector3.UnitZ,true);
                for(int i=0;i<w*h;i++)ground.Data[i]=ground.Data[i] with {Tint=sand};
                actual.Composite(ground,new(dest.Color));
                var pathLight=Read(dest.Color);
                // The top-down camera sees the luminous body at mid. Read
                // the actual sand immediately beyond its collision radius.
                int sandPixel=mid+(int)MathF.Ceiling(LanternMotion.Radius)+1;
                check((pathLight[sandPixel]&255)<255 && ((pathLight[sandPixel]>>8)&255)>((pathLight[0]>>8)&255)+4,
                    "a daylight lantern warms a bright path without clipping red");
                ground.Preview=false;
                ground.Edit(true);
                for(int i=0;i<w*h;i++)ground.Data[i]=ground.Data[i] with {Tint=new(Vector3.One,-1)};
                actual.Composite(ground,dest);
                var scale=Read(dest.Color);var add=Read(dest.Emit);
                bool Matches(int i)
                {
                    for(int c=0;c<3;c++)
                    {
                        int shift=c*8;
                        float factor=((scale[i]>>shift&255)+255-(scale[i]>>24))/255f;
                        float result=MathF.Min(255,sand[c]*factor+(add[i]>>shift&255));
                        if(MathF.Abs(result-(pathLight[i]>>shift&255))>2)return false;
                    }
                    return true;
                }
                check(Enumerable.Range(0,w*h).All(Matches),"daylight matches across live blend and RGB preview");
                var behind=ground.Data[mid];
                ground.Edit(false);
                ground.Store(mid,behind with {Position=new(160.5f,90.5f,48,1)});
                actual.Composite(ground,dest);
                check((pathLight[mid]&255)==255 && (Read(dest.Emit)[mid]&255)<100,
                    "the nearest receiver hides the cursor sphere when the lamp is behind it");
                ground.Edit(false);
                ground.Store(mid,behind);
                var open=Daylight(540,none)[mid];
                ground.Edit(false);
                var adjacent=ground.Data[mid+2];
                ground.Store(mid+2,adjacent with {Position=adjacent.Position+new Vector4(0,5,5,0)});
                actual.Composite(ground,new(dest.Color));
                uint shade=Read(dest.Color)[mid];
                ground.Edit(false);
                ground.Store(mid+2,adjacent with {Position=adjacent.Position+new Vector4(0,40,40,0)});
                actual.Composite(ground,new(dest.Color));
                // A visibility edit is not an addition to world geometry. Otherwise
                // the camera would paint a shadow invisible to the probes.
                check(shade==open && Read(dest.Color)[mid]==open,
                    "moving only a neighboring camera sample cannot change shared world lighting");
                ground.Edit(false);
                ground.Store(mid+2,adjacent);
                var offset=ground.Data[mid+4];
                ground.Store(mid+4,offset with {Position=offset.Position+new Vector4(0,4,4,0)});
                uint Contact(int weight,bool inspect=false)
                {
                    ground.Settings=new(){AmbientOcclusionPercent=weight};
                    ground.InspectOcclusion=inspect;
                    actual.Composite(ground,new(dest.Color));
                    return Read(dest.Color)[mid];
                }
                var unshaded=Contact(0);
                ground.Edit(false);
                var normalAO=Contact(100);
                int maps=actual.AmbientPasses;
                ground.Edit(false);
                var strongAO=Contact(600);
                check(unshaded==open && normalAO==unshaded && strongAO==unshaded,
                    "screen-space visibility is not applied twice to the native surface");
                ground.Edit(false);
                uint normalVisibility=Contact(100,true);
                ground.Edit(false);
                uint strongVisibility=Contact(600,true);
                check((strongVisibility&255)<(normalVisibility&255) && (normalVisibility&255)<255,
                    "the diagnostic occlusion weight still resolves the middle distance contact");
                ground.Edit(false);
                var clearMap=Contact(0,true);
                ground.Edit(false);
                ground.Store(mid,ground.Data[mid] with {Glow=new(6,8,12,0)});
                var mapRGB=Contact(600,true);
                check(actual.AmbientPasses==maps,
                    "occlusion weight, map inspection and changes to reflected light reuse unweighted visibility");
                check(clearMap==0xffffffff && (mapRGB&255)<255 && (mapRGB&0xffffff)==(mapRGB&255)*0x10101,
                    "map inspection displays only visibility in greyscale");
                ground.Preview=false;
                ground.Edit(false);
                actual.Composite(ground,dest);
                check(Read(dest.Color)[mid]==0xff000000 && Read(dest.Emit)[mid]==mapRGB,
                    "the live occlusion map replaces native sprite color and matches preview");
                ground.Preview=true;
                ground.Edit(false);
                ground.Store(mid+4,offset);
                check(Contact(600,true)==clearMap && actual.AmbientPasses==maps+1,
                    "moving a receiver refreshes the occlusion map and clears old contact shading");
                ground.Edit(false);
                var side=ground.Data[mid+1];
                ground.Store(mid+1,side with {Face=new(-1,0,0,side.Face.W)});
                check(Contact(600,true)==clearMap && (Read(dest.Color)[mid+1]&255)<230,
                    "filtering keeps the perpendicular wall's occlusion off the open floor");
                ground.Edit(false);
                ground.Store(mid+1,side);
                ground.Store(mid+4,offset with {Position=offset.Position+new Vector4(0,4,4,0)});
                ground.Ambient=Vector3.Zero;
                ground.Sky=ground.Sky with {DiffuseSky=default};
                ground.Source=new(160.5f,90.5f,31);
                var directOnly=Contact(0);
                ground.Edit(false);
                check((directOnly&255)>16 && Contact(600)==directOnly,
                    "direct sun and lamp light survive even exaggerated ambient occlusion");
                if(bench || timings)
                {
                    Cutout[] Crowd(int offset)=>Enumerable.Range(0,96).Select(i=>{
                        int left=i%16*18+8+offset,bottom=28+i/16*24;
                        var crop=new Cutout(left,bottom,10,16);
                        for(int y=bottom-15;y<bottom;y++)
                        for(int x=left-4;x<left+4;x++)if(x==left || (x+y)%3!=0)crop.Paint(x,y);
                        return crop;
                    }).ToArray();
                    var one=Crowd(0);var two=Crowd(1);
                    var wait=(delegate* unmanaged<void>)host.Get("Finish");
                    var times=new double[30];
                    live.Sky=Sky.At(570,1080,1200,0,0);
                    engine.PrepareLive(live);
                    long bytes=0,allocation=0;
                    for(int i=-5;i<times.Length;i++)
                    {
                        long start=Stopwatch.GetTimestamp(),beforeBytes=actual.TransferBytes,old=GC.GetAllocatedBytesForCurrentThread();
                        actual.Composite(engine.Receivers(live,i%2==0?one:two,null,null),dest);
                        wait();
                        if(i<0)continue;
                        times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        bytes+=actual.TransferBytes-beforeBytes;allocation+=GC.GetAllocatedBytesForCurrentThread()-old;
                    }
                    Array.Sort(times);
                    Console.WriteLine($"96 moving cutouts, cursor cascades, sun and torch, synchronized median {times[14]:F2} ms p95 {times[28]:F2} ms, caller {allocation/30} B, upload {bytes/30} B");
                }
            }
            finally{GpuComposite.Stop();}
            if(framesOnly)return;
            ProbeChecks.Hardware(gpu,dest,Read,check,bench,host,timings);
            if(!bench)
            {
                SurfaceLightChecks.Run(gpu,dest.Color,Read,check);
                foreach(var mode in new[]{"sky-ao","sky-across-shift-ao","sky-roof2-ao","sky-roof48-ao","sky-tilt-ao","sky-across-shift-wide-ao"})
                    SkyStudy.Run(gpu,dest.Color,host,new[]{"",mode,"4x64x5"},check);
                return;
            }
            frame.Preview=false;
            var relief=new MeshBuilder();
            for(int y=0;y<22;y++)for(int x=0;x<12;x++)
                relief.Quad(new(x,0,y),new(x+1,0,y),new(x+1,0,y+1),new(x,0,y+1));
            foreach(var sample in new[]{mesh,relief.Finish()})
            {
                frame.Landscape=Enumerable.Range(0,150).Select(i=>new ModelInstance(sample,new(i%15*16,i/15*16,0))).ToArray();
                var finish=(delegate* unmanaged<void>)host.Get("Finish");
                {
                    frame.Settings=new();
                    foreach(bool motion in new[]{false,true})
                    {
                        var ms=new double[30];
                        long bytes=0,start=gpu.TransferBytes;
                        for(int i=-5;i<ms.Length;i++)
                        {
                            frame.Edit(false);
                            if(motion)frame.Source=new(100+i,50,24);
                            long t=Stopwatch.GetTimestamp(),alloc=GC.GetAllocatedBytesForCurrentThread();
                            gpu.Composite(frame,dest);
                            finish();
                            if(i<0)continue;
                            ms[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                            bytes+=GC.GetAllocatedBytesForCurrentThread()-alloc;
                        }
                        Array.Sort(ms);
                        Console.WriteLine($"{sample.Indices.Length/3*150} triangles, Cascades ({gpu.CursorFaces} faces), moving {motion}, synchronized median {ms[14]:F2} ms p95 {ms[28]:F2} ms, caller {bytes/30} B, upload {(gpu.TransferBytes-start)/35} B");
                    }
                }
            }
        }
        finally{host.End();}
    }
}
