using System.Numerics;

namespace StardewPBR;

static class UnderwaterChecks
{
    public static void Run(Action<bool,string> check)
    {
        const int w=160,h=128;
        FloatingLeaves(check);
        const string schedule="test/0/dart/3/9/600 1200 1600 2200/summer/rainy";
        check(FishHabitat.Active(schedule,600,true) && !FishHabitat.Active(schedule,1200,true) &&
            FishHabitat.Active(schedule,1650,true) && !FishHabitat.Active(schedule,1750,false) &&
            !FishHabitat.Active("malformed",1700,true),"swimming follows both time intervals and local weather");

        // A transparent notch and a detached fin on atlas row two.
        var atlas=new uint[48*96];
        for(int y=8;y<16;y++)
        for(int x=5;x<20;x++)
            if(x!=9 || y>=12)atlas[(48+y)*48+24+x]=0xff578cb0;
        atlas[53*48+40]=0xff5179ee;
        var mesh=new SwimMesh(atlas,48,3);
        check(mesh.Faces.Length==2*117 && mesh.Points.Length<4*117 &&
            mesh.Faces.Count(face=>face.Ink==0xff5179ee)==2,
            "fish use the 24 by 48 atlas stride, transparent fin cuts and shared painted corners");

        var owners=new int[w*h];
        var tiles=Enumerable.Repeat(new TileInfo(true,WaterZ:-8),w*h/256).ToArray();
        for(int y=0;y<h;y++)
        for(int x=0;x<16;x++)owners[y*w+x]=1;
        var scene=new Scene(new Frame(w,h,Enumerable.Repeat((byte)104,3*w*h).ToArray(),owners,
            new[]{new Sprite(Kind.Water,0,0,w,h),new Sprite(Kind.Wood,0,0,16,h)},Array.Empty<Vector2>(),
            Tiles:tiles,Area:new(0,0,w,h)){Reconstruction=Reconstruction.Game});
        var water=scene.Water!;
        var school=FishHabitat.Populate(scene,(_,_,_)=>mesh);
        check(school.Length>0 && school.SequenceEqual(FishHabitat.Populate(scene,(_,_,_)=>mesh)) &&
            FishHabitat.Populate(scene,(_,_,_)=>null).Length==0,
            "fish use deterministic open lanes and cannot invent a species for an empty pool");
        // A lily and the opposite shore leave a very short run of
        // possible centers between the 40 and 53 search columns.
        var small=Enumerable.Range(0,w*h).Select(i=>
            i%w is >=6 and <=88 && i/w is >=34 and <=66?0:1).ToArray();
        var pond=new Scene(scene.Frame with {Owner=small});
        var compact=FishHabitat.Populate(pond,(_,_,_)=>mesh);
        check(compact.Length==1 && compact[0].Home.X is >40 and <53 &&
            Enumerable.Range(-24,49).All(dx=>pond.Water!.Clearance((int)compact[0].Home.X+dx+50*w)==16) &&
            FishHabitat.Populate(pond,(_,_,_)=>null).Length==0,
            "a small pond finds a full clear stroke between search columns only with eligible fish");
        var swimmer=new Swimmer(mesh,new(80,54),-8,-22,0);
        var posed=new Vector3[mesh.Points.Length];
        bool immersed=true;
        foreach(var depth in new[]{TidalArt.BedDrop,14,19})
        for(int t=0;t<60;t++)
        {
            var test=swimmer with {Bottom=swimmer.Water-depth};
            test.Pose(t*.25f,posed);
            immersed&=posed.All(p=>p.Z<test.Water && p.Z>test.Bottom);
        }
        check(immersed,"animated bodies stay beneath the water and above the tidal, lake and ocean beds");
        water.Fish=new[]{swimmer};
        var layer=new FishLayer();
        var view=new Vector3(0,1,1);
        var daylight=Sky.At(750,1100,1200,0,0);
        var dark=Sky.Interior;
        var left=new Vector3(48,56,18);
        var right=new Vector3(112,56,18);
        int[] Samples(bool body)=>Enumerable.Range(0,w*h).Where(i=>layer.Read(i,out var t) &&
            (body?t.Opacity>0:t.Shadow>0)).ToArray();
        bool upright=true,whole=true;
        int firstX=w,lastX=0,firstY=h,lastY=0;
        foreach(float depth in new float[]{TidalArt.BedDrop,14,19})
        {
            water.Fish=new[]{swimmer with {Bottom=swimmer.Water-depth}};
            for(int step=0;step<96;step++)
            {
                float phase=step*MathF.Tau/96;
                // Identify the fin by its pigment under neutral light. Under a
                // nearly dark sky the moving lamp can tint the entire fish.
                layer.Render(scene,null,view,phase/.48f,dark with { Ambient=new(.84f) },left,false);
                var mask=Samples(true);
                whole&=mask.Length==117;
                var fin=mask.Where(i=>layer.Read(i,out var t) && t.Paint.X>t.Paint.Y).ToArray();
                int x=(mask.Min(i=>i%w)+mask.Max(i=>i%w))/2;
                int y=(mask.Min(i=>i/w)+mask.Max(i=>i/w))/2;
                // At a stopped turn either facing is valid.
                upright&=fin.Length==1 && fin[0]/w<y &&
                    (step is 24 or 72 || (fin[0]%w>x)==(step<24 || step>72));
                firstX=Math.Min(firstX,x);lastX=Math.Max(lastX,x);
                firstY=Math.Min(firstY,y);lastY=Math.Max(lastY,y);
            }
        }
        check(whole,"each painted texel survives a complete swimming cycle at all three bed depths");
        check(upright && lastX-firstX>=25 && lastY-firstY<=3,
            "the upper fin stays above the body and reverses with a mostly horizontal pass");
        // A four-tile review channel has about three tiles of exposed
        // water once the banks have been fitted.
        var channelOwners=(int[])owners.Clone();
        for(int i=0;i<w*h;i++)
            if(i/w<30 || i/w>=78)channelOwners[i]=1;
        var channel=new Scene(scene.Frame with {Owner=channelOwners});
        var lanes=FishHabitat.Populate(channel,(_,_,_)=>mesh);
        bool fits=lanes.Length>0;
        foreach(var fish in lanes)
        {
            channel.Water!.Fish=new[]{fish};
            for(int step=0;step<40;step++)
            {
                layer.Render(channel,null,view,step*.4f,dark,left,false);
                fits&=layer.Count==117;
            }
        }
        check(fits,"swimming lanes leave space for the entire fish between the review channel banks");
        // Wood can cover a continuous bed. For this case make the upper
        // two tile rows genuinely dry so the ground slopes up to the lip.
        var slopeTiles=tiles.Select((tile,i)=>i<2*(w/16)?new TileInfo(false):tile).ToArray();
        var slope=new Scene(scene.Frame with {Owner=channelOwners,Tiles=slopeTiles});
        var shoal=swimmer with {Home=new(80,38),Phase=MathF.PI/2,Bottom=-24};
        var fit=new Vector3[posed.Length];
        bool clearBed=true,risen=false;
        for(int step=0;step<48;step++)
        {
            shoal.Pose(step*.4f,posed);
            shoal.FitPose(step*.4f,slope.Water!.Bed,fit);
            risen|=fit[0].Z>posed[0].Z+2;
            for(int k=0;k<fit.Length;k++)
            {
                var p=fit[k];
                clearBed&=p.Z<shoal.Water && slope.Water.Bed.Trace(new(p.X,p.Y,shoal.Water),
                    Vector3.UnitZ,shoal.Water,out var floor) && p.Z>floor.Z &&
                    Vector2.Distance(ArtCamera.Project(p),ArtCamera.Project(posed[k]))<.0001f;
            }
        }
        check(clearBed && risen,"turns and dives lift the whole mesh over a sloping riverbed without moving its painted fins");
        var tight=(int[])owners.Clone();
        for(int i=0;i<w*h;i++)if(i/w<46 || i/w>=87)tight[i]=1;
        var river=new Scene(scene.Frame with {Owner=tight});
        var narrow=FishHabitat.Populate(river,(_,_,_)=>mesh);
        check(narrow.Length>0 && narrow.All(f=>f.Bottom==river.Water!.Bed.Height(
            (int)f.Home.X+(int)(f.Home.Y-f.Water)*w)) &&
            narrow.All(f=>narrow.Count(g=>Vector2.Distance(f.Home,g.Home)<28)==1),
            "a narrow river between candidate rows supplies real floor levels and separated swimming lanes");
        water.Fish=new[]{swimmer};
        layer.Render(scene,null,view,0,dark,left,true);
        var body=Samples(true);var shade=Samples(false);
        // Normal inspection sees the moving body below the plane, but
        // never changes the plane we pick or the ink of the shadow alone.
        var samples=body.Select(i=>{layer.Read(i,out var t);return t;}).ToArray();
        float MeanVisibility(float phase)
        {
            var fish=swimmer with {Phase=phase};
            water.Fish=new[]{fish};
            layer.Render(scene,null,view,0,dark,left,false);
            var mask=Samples(true);
            check(mask.Length==117 && mask.All(i=>layer.Read(i,out var t) &&
                Math.Abs(t.Opacity-FishLayer.Visibility(fish.Water-t.Depth))<.00001f),
                $"swimming at phase {phase:F2} preserves the fin cuts and uses actual submersion for each texel");
            return mask.Average(i=>{layer.Read(i,out var t);return t.Opacity;});
        }
        float shallow=MeanVisibility(-MathF.PI/2),mid=MeanVisibility(0),deep=MeanVisibility(MathF.PI/2);
        check(shallow>.85f && shallow>mid+.15f && mid>deep+.15f && deep>.3f,
            "a fish becomes clearer as it rises from the bed and stays visible throughout a dive");
        water.Fish=new[]{swimmer};
        check(samples.All(t=>Math.Abs(t.Normal.Length()-1)<.0001f && t.Normal.Z>0) &&
            samples.Select(t=>t.Encoded).Distinct().Count()>40 &&
            samples.Min(t=>t.Normal.X)<-.15f && samples.Max(t=>t.Normal.X)>.15f,
            "physical fish normals follow both edges and the painted fin cut");
        float[] Sunlight(float x)
        {
            var sun=daylight with {Direction=Vector3.Normalize(new Vector3(x,0,1))};
            layer.Render(scene,null,view,0,sun,new(0,0,swimmer.Water),false);
            return body.Select(i=>{layer.Read(i,out var t);return t.Paint.X;}).ToArray();
        }
        var east=Sunlight(1);
        var west=Sunlight(-1);
        check(samples.Select((s,k)=>(s.Normal.X,Delta:east[k]-west[k])).All(p=>
                Math.Abs(p.X)<.1f || p.X*p.Delta>0) &&
            east.Zip(west).Count(p=>Math.Abs(p.First-p.Second)>2)>10,
            "reversing the sun brightens opposite sides of the swimming body without a lamp");
        layer.Render(scene,null,view,MathF.PI/.48f,dark,left,false);
        check(Samples(true).All(i=>layer.Read(i,out var t) && t.Normal.Z>0 && Math.Abs(t.Normal.Length()-1)<.0001f),
            "a mirrored swimmer keeps its normals above the bed");
        layer.Render(scene,null,view,0,dark,left,true,false);
        check(body.SequenceEqual(Samples(true)) && shade.SequenceEqual(Samples(false)) &&
            body.Where((i,k)=>layer.Read(i,out var t) && (t.Normal-samples[k].Normal).Length()>.1f &&
                Math.Abs(t.Paint.X-samples[k].Paint.X)>1).Count()>10,
            "aquarium detail changes the lit body without moving fins or the bed shadow");
        layer.Render(scene,null,view,0,dark,left,true);
        var wave=new Reflections.Sample(0,Vector3.One,default,default,default,0,0,0,1,Vector3.One);
        var gain=Vector3.One;
        var glow=Vector3.Zero;
        wave.Apply(default,0,ref gain,ref glow,layer,body[0]);
        check(layer.Read(body[0],out var pixel) && glow==pixel.Color && gain==pixel.Transmission,
            "displaced reflections preserve the fish texel directly under the receiver");
        int shadowPixel=shade.Except(body).First();
        var bedSample=wave with {Substrate=0x907495c2u,Width=w};
        Vector3 BedLight(FishLayer? fish,out Vector3 surface)
        {
            surface=Vector3.One;
            var sky=Vector3.Zero;
            return bedSample.Apply(default,0,ref surface,ref sky,fish,shadowPixel);
        }
        var shaded=BedLight(layer,out var sea);
        var clearBedInk=BedLight(null,out var openSea);
        check(sea==openSea && shaded.X>0 && shaded.X<clearBedInk.X*.95f,
            "an isolated fish shadow attenuates sediment without darkening the surface or its reflection");
        var actorReflection=MirrorRay.From(new(140,115,170),Vector3.One,.62f,16);
        var clearGain=Vector3.One;
        var clearGlow=Vector3.Zero;
        wave.Apply(actorReflection,1,ref clearGain,ref clearGlow);
        gain=Vector3.One;glow=Vector3.Zero;
        wave.Apply(actorReflection,1,ref gain,ref glow,layer,body[0]);
        check(Vector3.Distance(glow,clearGlow+pixel.Color*.38f)<.0001f &&
            Vector3.Distance(gain,clearGain*pixel.Transmission)<.0001f,
            "only the transmitted light changes under a reflection when a fish swims into view");
        glow=Vector3.Zero;
        (wave with {Mirror=body[0]}).Apply(default,0,ref gain,ref glow,layer,0);
        check(glow==Vector3.Zero,"a wave cannot copy a neighbouring fish texel into open water");
        int lip=body.First(i=>!layer.Read(i-1,out var side) || side.Opacity==0);
        layer.Read(lip,out var inside);
        var bent=layer.Through(lip-1,w,new(.25f,0));
        check((bent.Color-inside.Color*.25f).Length()<.001f &&
            bent.Transmission.X is >0 and <1,"refraction blends fractional fin coverage through the water");
        var diagonal=layer.Through(lip-2-w,w,new(1.5f,.5f));
        var taps=new[]{lip-1-w,lip-w,lip-1,lip}.Select(i=>layer.Read(i,out var tap)?tap.Color:default);
        check(Vector3.Distance(diagonal.Color,taps.Aggregate(Vector3.Zero,(a,b)=>a+b)*.25f)<.001f &&
            diagonal.Open is >=0 and <=1 && diagonal.Transmission.X is >=0 and <=1,
            "a multi-pixel diagonal wake mixes four premultiplied samples across a fin edge");
        var path=new CursorRipples();
        path.Update(scene,scene.Pick(62,61).Point,1);
        path.Update(scene,scene.Pick(98,61).Point,1.1);
        var wake=path.Update(scene,null,1.18);
        var darkness=new Vector3[w*h];
        int displaced=0;
        bool sameRay=true;
        foreach(int i in body)
        {
            var disturbed=water.Prepare(i,1.18f,null,Vector3.One,darkness,darkness,darkness,darkness,rings:wake);
            var shift=Reflections.SubmergedShift(disturbed.Bend);
            sameRay&=disturbed.Bend==water.WakeBend(i,wake) && shift.Length()<2.53f;
            var through=layer.Through(i,w,shift);
            if(shift.Length()>.25f && Vector3.Distance(through.Color,layer.Through(i,w,default).Color)>.05f)displaced++;
        }
        check(sameRay && displaced>5 && water.WakeBend(lip,default)==default && body.SequenceEqual(Samples(true)),
            "a moving wake visibly refracts the same fish in both views without moving the physical pose");
        layer.Render(scene,null,view,0,dark,right,true);
        var other=Samples(false);
        check(body.Length>30 && body.SequenceEqual(Samples(true)) && shade.Length>0 && other.Length>0 &&
            shade.Average(i=>i%w)>other.Average(i=>i%w)+10,
            "lantern moves the shadow across the floor without moving the fish");
        var settings=RenderSettings.Current;
        try
        {
            RenderSettings.Current=settings.Set(RenderFeature.Geometry,false);
            layer.Render(scene,null,view,0,dark,right,true);
            check(layer.Count==0 && water.Fish.Length==0,
                "flat geometry hides the school and its shadows even with a saved fish preference");
            RenderSettings.Current=settings.Set(RenderFeature.Fish,false);
            layer.Render(scene,null,view,0,dark,right,true);
            check(layer.Count==0 && water.Fish.Length==0,
                "hiding fish immediately clears both bodies and bed shadows");
        }
        finally { RenderSettings.Current=settings; }
        layer.Render(scene,null,view,0,dark,right,true);
        check(body.SequenceEqual(Samples(true)) && other.SequenceEqual(Samples(false)),
            "the same school and shadows return when visible fish is enabled");
        layer.Render(scene,null,view,0,dark,right,false);
        check(Samples(false).Length==0 && body.SequenceEqual(Samples(true)),
            "turning off shadows leaves the submerged art visible");
        layer.Render(scene,null,view,1,daylight,new Vector3(-300,-300,80),true);
        check(Samples(false).Length>0 && !Samples(true).SequenceEqual(body),
            "moving fish cast a solar shadow outside lantern range");
        var baseline=Samples(true);
        layer.Render(scene,null,new(1,0,1),1,daylight,left,true);
        check(Samples(true).Length>0 && !Samples(true).SequenceEqual(baseline),
            "oblique inspection reprojects the same fish through the surface");
        water.Fish=new[]{swimmer with {Home=new(18,54)}};
        layer.Render(scene,null,view,0,daylight,right,true);
        check(layer.Count>0 && Samples(true).Concat(Samples(false)).All(i=>i%w>=16 && water.Receiver(i)),
            "neither fins nor shadows paint a dry foreground plank");
        water.Fish=new[]{swimmer};
        var lights=new Lighting(scene);
        var normalColors=new uint[w*h];
        var picked=scene.Pick(body[0]%w,body[0]/w);
        lights.Render(normalColors,71,60,Layer.SurfaceNormals,Options.Default,daylight,0);
        bool SameNormals(uint[] image)=>body.Select(i=>image[i]).SequenceEqual(samples.Select(t=>t.Encoded));
        var normalWindow=new LightWindow(56,42){
            View=new(52,42,56,42,70,60,DisplayMode.SurfaceNormals),Seconds=0};
        lights.RenderLive(normalWindow);
        int Local(int i)=>(i/w-42)*56+i%w-52;
        check(SameNormals(normalColors) && body.All(i=>normalWindow.Emit[Local(i)]==normalColors[i]) &&
            normalWindow.Next(scene,normalWindow.View,.06f,false,Array.Empty<Cutout>())==LightUpdate.Full,
            "live cropped normals and preview use the same animated fish even with a stationary pointer");
        var foreground=new Cutout(80,76,26,26);
        foreach(int i in body)foreground.Paint(i%w,i/w,0xff803040);
        lights.ComposeLive(normalWindow,new[]{foreground});
        check(body.All(i=>normalWindow.Emit[Local(i)]!=normalColors[i]) &&
            scene.Pick(body[0]%w,body[0]/w)==picked && picked.Point.Z==swimmer.Water,
            "foreground actors occlude fish normals while water stays the cursor surface");
        lights.Render(normalColors,71,60,Layer.Normals,Options.Default,daylight,0);
        check(SameNormals(normalColors),"the detailed normal layer also inspects the submerged mesh");
        var lens=new OrbitLens(w,h,new(w/2,h/2,0),new(w/2,h/2));
        (uint[] Colors,float[] Depth) NormalOrbit(float yaw)
        {
            var image=new uint[w*h];
            var camera=new Survey(w,h,new(yaw,30),true,image,lens:lens,calibration:Reconstruction.Game,
                channel:DisplayMode.SurfaceNormals);
            camera.Draw(scene);
            return (image,camera.Depth);
        }
        var front=NormalOrbit(0);
        var side=NormalOrbit(39);
        check(SameNormals(front.Colors),"orbit starts with the same physical fish normals as the native view");
        foreach(var mode in new[]{DisplayMode.Metalness,DisplayMode.Roughness})
        {
            var material=new uint[w*h];
            var diagnostic=new Survey(w,h,new(0,30),false,material,lens:lens,
                calibration:Reconstruction.Game,channel:mode);
            diagnostic.Draw(scene);
            lights.Render(normalColors,71,60,InspectorLayers.Select(mode),Options.Default,daylight,0);
            uint value=(uint)ReviewLayers.MaterialColor(FishLayer.Scales,mode).X;
            check(value is >0 and <128 && body.All(i=>material[i]==normalColors[i] &&
                (material[i]&255)==value),$"{mode} shows the same polished fish scales in both cameras");
        }
        water.Fish=Array.Empty<Swimmer>();
        var open=NormalOrbit(39);
        check(!open.Colors.SequenceEqual(side.Colors) && open.Depth.SequenceEqual(side.Depth) &&
            Enumerable.Range(0,w*h).Where(i=>open.Colors[i]!=side.Colors[i]).Count()>30,
            "rotated normals reproject the school without replacing the water depth");
        lights.Render(normalColors,71,60,Layer.SurfaceNormals,Options.Default,daylight,0);
        check(!SameNormals(normalColors) && shade.Except(body).All(i=>front.Colors[i]==normalColors[i]) &&
            normalWindow.Next(scene,normalWindow.View,.001f,false,Array.Empty<Cutout>())==LightUpdate.Full,
            "the last swimmer clears and bed shadows never appear in Normal");
        water.Fish=new[]{swimmer};
        var rod=new LightWindow(w,h){View=new(0,0,w,h,71,60),Sky=daylight,Fishing=true,Line=new(75,32,32,64)};
        lights.PrepareSoftware(rod);
        check(rod.Water.Count>0 && rod.Water.All(s=>s.Surface.Mix==0 && s.Surface.Tint==Vector3.One &&
            (s.Index%w<75 || s.Index%w>=107 || s.Index/w<32 || s.Index/w>=96)),
            "fishing leaves the line and bobber clear and transmits fish away from the line");
        var pixels=new uint[w*h];
        var ctl=Options.Default;
        uint[] Shot()
        {
            lights.Render(pixels,71,60,Layer.Lit,ctl,daylight,0);
            return pixels.ToArray();
        }
        var lit=Shot();
        var lamp=scene.Pick(71,60).Light;
        uint[] OrbitShot()
        {
            var camera=new Survey(w,h,new(27,45),false,pixels,calibration:Reconstruction.Game);
            camera.Draw(scene,null,new OrbitLight(scene,daylight,lamp));
            return pixels.ToArray();
        }
        var orbit=OrbitShot();
        var idle=new LightWindow(w,h){View=new(0,0,w,h,71,60),Sky=daylight};
        lights.PrepareSoftware(idle);
        lights.ComposeLive(idle,Array.Empty<Cutout>());
        var litEmit=idle.Emit.ToArray();var litScale=idle.Scale.ToArray();
        uint[] hidden,hiddenOrbit;
        var empty=Array.Empty<Cutout>();
        var visible=lights.Receivers(idle,empty,null,null).Data.ToArray();
        try
        {
            RenderSettings.Current=settings.Set(RenderFeature.Fish,false);
            hidden=Shot();
            hiddenOrbit=OrbitShot();
            check(!lights.Receivers(idle,empty,null,null).Data.SequenceEqual(visible),
                "fish visibility updates GPU water receivers without camera motion");
        }
        finally { RenderSettings.Current=settings; }
        check(lights.Receivers(idle,empty,null,null).Data.SequenceEqual(visible),
            "visible fish restore the original GPU receiver samples");
        water.Fish=Array.Empty<Swimmer>();
        check(hidden.SequenceEqual(Shot()) && hiddenOrbit.SequenceEqual(OrbitShot()),
            "hidden fish match an empty school in the snapshot and orbit cameras");
        lights.ComposeLive(idle,Array.Empty<Cutout>());
        check(!litScale.SequenceEqual(idle.Scale) && !litEmit.SequenceEqual(idle.Emit),
            "live water changes both transmission and color and clears a departed school");
        check(!lit.SequenceEqual(Shot()) && !orbit.SequenceEqual(OrbitShot()),
            "both snapshot and rotated lit cameras include the underwater pass");
        layer.Render(scene,null,view,0,daylight,left,true);
        check(layer.Count==0,"departed fish leave no shadow or stale color");
    }

    static void FloatingLeaves(Action<bool,string> check)
    {
        const int w=112,h=112;
        var ink=new uint[256];
        for(int v=4;v<12;v++)
        for(int u=3;u<13;u++)ink[v*16+u]=u==7?0x8dffffff:0xff357920;
        var world=new WorldGeometry{InlandWater=Terrain.FarmWater};
        world.PadArt.Add((48,48,ink));
        var tiles=Enumerable.Repeat(new TileInfo(true),w*h/256).ToArray();
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,
            Area:new(0,0,w,h)){World=world,Reconstruction=Reconstruction.Game});
        var pond=scene.Water!;
        int leaf=56*w+54,gap=leaf+1;
        check(LilyPad.Sprite(1294) && LilyPad.Sprite(1321) && !LilyPad.Sprite(1297) &&
            pond.Pads.Single().Faces.Length==144 && !pond.Receiver(leaf) && !pond.ReceivesLight(leaf) &&
            pond.Receiver(gap) && pond.Bed.Height(leaf)==pond.Bed.Height(gap) && pond.Bed.Height(leaf)<-4 &&
            pond.Levels.Length==1 && pond.Levels[0]==-4,
            "native lily pad and flower frames float on the raised Farm water with a continuous bed under the cutout");
        var ice=new LilyPad(48,48,-4,ink,true);
        check(ice.Faces.Length==144 && ice.Points.All(p=>p.Z==-3) &&
            ice.Points.Zip(pond.Pads.Single().Points).All(pair=>pair.First.Y-pair.First.Z==pair.Second.Y-pair.Second.Z),
            "floating winter snow has its own shadow plane and keeps the leaves' cutout independent from the bottom");
        var caster=Survey.Prepare(scene).Ground.Where(q=>!q.Liquid && q.A.Z==-4 && q.N==Vector3.UnitZ);
        check(caster.Count()==72 && caster.All(q=>pond.PadAt((int)q.A.X+(int)(q.A.Y-q.A.Z)*w)),
            "only opaque leaf triangles enter the world shadow mesh, leaving the animated wash open");
        var layer=new FishLayer();
        var sun=Sky.Review with {Direction=Vector3.UnitZ};
        var off=new Vector3(-500,0,20);
        var eye=new Vector3(0,1,1);
        layer.Render(scene,null,eye,0,sun,off,true);
        var shade=Enumerable.Range(0,w*h).Where(i=>layer.Read(i,out var t) && t.Shadow>0).ToArray();
        check(pond.Fish.Length==0 && shade.Length==72 && shade.All(i=>i/w>60 && i%w!=55 && pond.Receiver(i)),
            "a floating pad casts a cutout sun shadow on the sediment even in a pond without fish");
        layer.Render(scene,null,eye,0,Sky.Interior,new(73,51,23),true);
        check(layer.Count>0 && !shade.All(i=>layer.Read(i,out _)),
            "a nearby lantern moves the pad shadow independently of its surface ink");
        layer.Render(scene,null,eye,0,sun,off,false);
        check(layer.Count==0,"turning shadows off also clears stationary leaf shadows");
    }
}
