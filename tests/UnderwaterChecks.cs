using System.Numerics;

namespace StardewPBR;

static class UnderwaterChecks
{
    public static void Run(Action<bool,string> check)
    {
        const int w=160,h=128;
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
        var school=FishHabitat.Populate(scene,false,(_,_,_)=>mesh);
        check(school.Length>0 && school.SequenceEqual(FishHabitat.Populate(scene,false,(_,_,_)=>mesh)) &&
            FishHabitat.Populate(scene,true,(_,_,_)=>null).Length==0,
            "fish use deterministic open lanes and cannot invent a species for an empty pool");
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
                layer.Render(scene,null,view,phase/.48f,dark,left,false);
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
        var lanes=FishHabitat.Populate(channel,false,(_,_,_)=>mesh);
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
        water.Fish=new[]{swimmer};
        layer.Render(scene,null,view,0,dark,left,true);
        var body=Samples(true);var shade=Samples(false);
        var wave=new Reflections.Sample(0,Vector3.One,default,default,default,0,0,0,1,Vector3.One);
        var gain=Vector3.One;
        var glow=Vector3.Zero;
        wave.Apply(null,0,ref gain,ref glow,layer,body[0]);
        check(layer.Read(body[0],out var pixel) && glow==pixel.Color && gain==pixel.Transmission,
            "displaced reflections preserve the fish texel directly under the receiver");
        glow=Vector3.Zero;
        (wave with {Mirror=body[0]}).Apply(null,0,ref gain,ref glow,layer,0);
        check(glow==Vector3.Zero,"a wave cannot copy a neighbouring fish texel into open water");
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
}
