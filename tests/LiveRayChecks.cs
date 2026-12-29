using System.Numerics;

namespace StardewPBR;

internal static class LiveRayChecks
{
    static void FilteredRays(Action<bool,string> check)
    {
        const int w=168,h=136;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var rock=PropShape.Make(Kind.Rock,PropChecks.Pixels(),false)!;
        var pixels=new uint[16*32];
        for(int y=5;y<32;y++)
        for(int x=0;x<16;x++)
            if(x==8 || (y+x)%6<2)pixels[y*16+x]=0xff679531;
        var crop=PropShape.Make(Kind.Plant,pixels,false)!;
        var pose=Enumerable.Range(0,42).Select(i=>
            i%3==0?rock.Place(20+i%7*19,21+i/7*17):crop.Place(16+i%7*19,4+i/7*17)).ToArray();
        var rnd=new Random(445);
        bool sun=true,local=true,reused=true;
        var live=new ActorRays.LiveIndex();
        int lit=0,shade=0;
        foreach(bool moving in new[]{false,true})
        {
            if(moving)
            {
                var actor=new Cutout(78,80,15,24,dx:3,dy:1);
                for(int y=56;y<80;y++)
                for(int x=71;x<86;x++)
                    if((x+y)%11!=0)actor.Paint(x,y);
                actor.Volume=new ActorVolume(actor,.3f);
                pose[23]=actor;
            }
            var direct=new ActorRays(scene,pose);
            for(int k=0;k<24;k++)
            {
                float a=MathF.Tau*k/24;
                var ray=new Vector3(140*MathF.Cos(a),140*MathF.Sin(a),k%2==0?22:106);
                var lamp=new Vector3(84,66,k%3==0?2:18)+ray*.23f;
                var filtered=new ActorRays(scene,pose,ray,lamp);
                // Vary both count and shape. A disappearing crowd must leave
                // no stale shadow when a new one enters at another height.
                var changing=pose.Take((k*5)%pose.Length).ToArray();
                var next=live.Update(scene,changing,k%5==0?Vector3.Zero:ray,lamp);
                var reference=new ActorRays(scene,changing);
                reused &= (next==null)==(changing.Length<2);
                for(int j=0;j<600;j++)
                {
                    var p=new Vector3(rnd.NextSingle()*w,rnd.NextSingle()*h,rnd.NextSingle()*26);
                    int except=ActorRays.Owner(j%pose.Length);
                    bool hit=direct.Blocked(p,ray,except);
                    if(hit)shade++;else lit++;
                    sun &= filtered.Blocked(p,ray,except,sunlight:true)==hit;
                    local &= filtered.Blocked(p,lamp-p,except,lantern:true)==direct.Blocked(p,lamp-p,except);
                    if(next!=null)
                    {
                        reused &= next.Blocked(p,lamp-p,except,lantern:true)==reference.Blocked(p,lamp-p,except);
                        reused &= next.Blocked(p,ray,except,sunlight:true)==reference.Blocked(p,ray,except);
                        reused &= next.Blocked(p,ray,except)==reference.Blocked(p,ray,except);
                    }
                }
            }
        }
        check(sun && lit>1000 && shade>1000,
            "projected sunlight bounds preserve occlusion in both planted and moving scenes");
        check(local,"the lantern distance filter matches direct intersections above and below leaf height");
        check(reused,"recycled shadow lists follow edits, removals and direction changes without old casters");
    }

    static void LiveReceivers(Action<bool,string> check)
    {
        const int w=224,h=128,x=34,y=38;
        var view=new View(0,0,w,h,206,55);
        var beam=new Sky(Vector3.Normalize(new Vector3(0,1,.25f)),new(.35f),new(.45f),Vector3.Zero,0);
        var dark=beam with {Beam=Vector3.Zero};
        Scene Room(bool torch=false)=>new(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},torch?new[]{new Vector2(x,72)}:Array.Empty<Vector2>()));
        Cutout Panel(int bottom)
        {
            var body=new Cutout(x,bottom,5,24);
            for(int vy=bottom-24;vy<bottom;vy++)
            for(int vx=x-2;vx<=x+2;vx++)body.Paint(vx,vy);
            return body;
        }
        var walker=Panel(40);
        var rail=new Cutout(x,46,7,8);
        for(int u=x-3;u<=x+3;u++)
        for(int v=38;v<46;v++)rail.Paint(u,v);
        var wall=new Scene(Room().Frame with {Railings=new[]{rail}});
        LightWindow Render(Lighting engine,Sky sky,View location,params Cutout[] pose)
        {
            var v=new LightWindow(w,h){View=location,Sky=sky,Actors=pose};
            engine.RenderLive(v);
            return v;
        }
        int boots=y*w+x,head=(y-12)*w+x;
        var sun=new Lighting(wall,false);
        var masked=Render(sun,beam,view,walker);
        var ambient=Render(sun,dark,view,walker);
        check(masked.Scale[boots]==ambient.Scale[boots] && masked.Scale[head]!=ambient.Scale[head],
            "a low wall blocks sunlight on a live body below its top while the head stays in sunlight");
        var raised=Render(sun,beam,view,Panel(52));
        var reversed=Render(sun,beam with {Direction=Vector3.Normalize(new Vector3(0,.1f,1))},view,walker);
        check(raised.Scale[boots]!=ambient.Scale[boots] && reversed.Scale[boots]!=ambient.Scale[boots],
            "a change of receiver height or sunlight direction invalidates cached shadow contacts");
        var light=new Lighting(Room(),false);
        var screen=Panel(54);
        var open=Render(light,beam,view,walker);
        var covered=Render(light,beam,view,walker,screen);
        var next=Render(light,beam,view,walker);
        check(covered.Scale[head]==ambient.Scale[head] && open.Scale[head]!=ambient.Scale[head] &&
            open.Scale.AsSpan().SequenceEqual(next.Scale),
            "removing a front caster restores the actor's daylight without a scene replacement");
        var close=view with {LampX=x,LampY=60};
        var lamp=Render(light,dark,close,walker);
        var shade=Render(light,dark,close,walker,Panel(54));
        check(lamp.Scale[head]!=ambient.Scale[head] && shade.Scale[head]==ambient.Scale[head],
            "a moving caster between lantern and live receiver occludes the lantern");
        var hearth=new Lighting(Room(true),false);
        check(Render(hearth,dark,view,walker).Scale[head]!=ambient.Scale[head] &&
            Render(hearth,dark,view,walker,Panel(54)).Scale[head]==ambient.Scale[head],
            "a moving caster occludes torchlight on another live sprite");
        LightWindow Terrace(int level)
        {
            var tiles=Enumerable.Repeat(new TileInfo(false,SurfaceZ:level),w*h/256).ToArray();
            var raisedScene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
                new[]{new Sprite(Kind.Ground,0,0,w,h)},new[]{new Vector2(x,16)},Tiles:tiles));
            return Render(new Lighting(raisedScene,false),dark,view,walker);
        }
        var plateau=Terrace(60);
        check(plateau.Scale[head]!=ambient.Scale[head] && plateau.Scale[head]==Terrace(0).Scale[head],
            "elevating a torch and a live receiver together preserves their relative exposure");
    }

    internal static void Run(Action<bool,string> check)
    {
        LiveReceivers(check);
        Bands(check);
        FilteredRays(check);
        const int w=112,h=96;
        var frame=new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},new[]{new Vector2(27,32),new Vector2(73,46)});
        var scene=new Scene(frame);
        // Two barriers separate the fixed and moving lights. The lower
        // one blocks rays starting at a rock but clears a farmer's head.
        Array.Clear(scene.Clearance);
        for(int y=5;y<84;y++)
        {
            scene.Blockers[y*w+38]=22;
            scene.Blockers[y*w+67]=7;
        }
        var rock=PropShape.Make(Kind.Rock,PropChecks.Pixels(),false)!.Place(48,32);
        var actor=new Cutout(56,56,12,32,dx:-1,dy:2);
        for(int x=50;x<62;x++)
        for(int y=29;y<56;y++)actor.Paint(x,y);
        var poses=new[]{new[]{rock},new[]{actor},new[]{rock,actor},new[]{actor,rock},Array.Empty<Cutout>()};
        var day=Sky.At(502,1100,1200,0,0);
        LightWindow Window(int i)=>new(88,80)
        {
            View=new View(i%3*8,i%2*8,88,80,i%2==0?21:82,40),
            Sky=i%4==0?Sky.Interior:day,
            Actors=poses[i%poses.Length]
        };
        var hot=new Lighting(scene);
        bool match=true;
        for(int k=0;k<12;k++)
        {
            var a=Window(k);
            hot.RenderLive(a);
            var cold=Window(k);
            new Lighting(scene).RenderLive(cold);
            match &= a.Scale.SequenceEqual(cold.Scale) && a.Emit.SequenceEqual(cold.Emit);
        }
        check(match,"switching lamps, clip windows and overlapping heights matches fresh lights at both torches");

        var shown=Window(1);
        hot.PrepareLive(shown);
        var worker=Task.Run(()=>{
            for(int i=2;i<12;i++)hot.PrepareLive(Window(i));
        });
        bool exact=true;
        foreach(var pose in poses)
        {
            hot.ComposeLive(shown,pose);
            var other=Window(1);
            other.Actors=pose;
            new Lighting(scene).RenderLive(other);
            exact &= shown.Scale.SequenceEqual(other.Scale) && shown.Emit.SequenceEqual(other.Emit);
            var a=shown.Patch;var b=other.Patch;
            int length=a.Width*a.Height;
            exact &= a.Width==b.Width && a.Height==b.Height &&
                a.Scale.AsSpan(0,length).SequenceEqual(b.Scale.AsSpan(0,length)) &&
                a.Emit.AsSpan(0,length).SequenceEqual(b.Emit.AsSpan(0,length));
        }
        worker.GetAwaiter().GetResult();
        check(exact,"background pans cannot overwrite a displayed pose, its subpixel patch or its cached terrain");
    }

    static void Ripples(Scene scene,Action<bool,string> check)
    {
        var renderer=new Lighting(scene);
        var actor=new Cutout(88,70,12,32);
        for(int y=41;y<69;y++)
        for(int x=84;x<92;x++)actor.Paint(x,y,0xff308cf7);
        var still=Array.Empty<Cutout>();
        var near=new[]{actor};
        var view=new View(17,10,214,168,88,59);
        var sky=Sky.At(572,1100,1200,.9f,1);
        LightWindow Window(float t)=>new(view.Width,view.Height){View=view,Seconds=t,Sky=sky};
        var shown=Window(10);
        renderer.RenderLive(shown);
        var spare=new LightWindow(0,0);
        check(shown.Water.Count>0 && shown.Next(scene,view,10.04f,false,still)==LightUpdate.None &&
            shown.Next(scene,view,10.06f,false,still)==LightUpdate.Ripples &&
            shown.Next(scene,view,10.25f,false,still)==LightUpdate.Full,
            "a visible pond animates independently between sky samples");
        check(shown.Next(scene,view,10.06f,false,near)==LightUpdate.Full &&
            shown.Next(scene,view,10.06f,true,still)==LightUpdate.Full &&
            shown.Next(scene,view with {X=18},10.06f,false,still)==LightUpdate.Full &&
            shown.Next(scene,view with {LampX=87},10.06f,false,still)==LightUpdate.Full,
            "passing beneath the cursor, casting a line, moving or aiming supersedes the ripple pass");
        bool stable=true,exact=true,changed=false;
        for(int k=1;k<=4;k++)
        {
            float seconds=10+.06f*k;
            var pose=k%2==0?near:still;
            var samples=shown.Water.ToArray();
            var worker=Task.Run(()=>renderer.PrepareRipples(shown,spare,seconds));
            renderer.ComposeLive(shown,pose);
            worker.GetAwaiter().GetResult();
            stable&=samples.SequenceEqual(shown.Water);
            shown.PresentRipples(spare);
            changed|=!samples.SequenceEqual(shown.Water);
            renderer.ComposeLive(shown,pose);
            var full=Window(seconds);
            var fresh=new Lighting(scene);
            fresh.PrepareLive(full);
            fresh.ComposeLive(full,pose);
            exact&=shown.Water.SequenceEqual(full.Water) && shown.Scale.SequenceEqual(full.Scale) &&
                shown.Emit.SequenceEqual(full.Emit) && shown.Seconds==10 && shown.WaveSeconds==seconds &&
                shown.Next(scene,view,seconds,false,still)==LightUpdate.None;
        }
        check(stable && changed,"the displayed reflection is immutable while its next wave is computed");
        check(exact,"successive water-only frames with moving sprites match a complete render byte for byte");
        var dry=Window(12);
        dry.View=view with {Width=111};
        renderer.PrepareLive(dry);
        var fishing=Window(12);
        fishing.Fishing=true;
        renderer.PrepareLive(fishing);
        check(dry.Water.Count==0 && dry.Next(scene,dry.View,12.08f,false,still)==LightUpdate.None &&
            fishing.Water.Count==0 && fishing.Next(scene,view,12.08f,true,still)==LightUpdate.None,
            "offscreen water and fishing do not trigger extra lighting builds");
    }

    static void Bands(Action<bool,string> check)
    {
        const int w=256,h=192;
        var tiles=new TileInfo[w*h/256];
        var owners=new int[w*h];
        for(int y=80;y<160;y++)
        for(int x=128;x<208;x++)
        {
            owners[y*w+x]=1;
            tiles[y/16*(w/16)+x/16]=new(true);
        }
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],owners,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,128,80,80,80)},
            new[]{new Vector2(62,70),new Vector2(144,104)},Tiles:tiles));
        var serialSun=new Sunlight(scene);
        var rowSun=new Sunlight(scene);
        bool aligned=true;
        foreach(int minutes in new[]{383,509,814,1103,1246,1364})
        {
            var sky=Sky.At(minutes,1100,1200,.65f,0);
            var view=new View(minutes%23,minutes%13,224,166,53,68);
            serialSun.BeginLive(sky);
            rowSun.BeginLive(sky);
            rowSun.TraceWindow(view);
            aligned&=!rowSun.BeginLive(sky);
            for(int i=0;i<w*h;i++)aligned&=rowSun.CachedVisibility(i)==serialSun.CachedVisibility(i);
        }
        check(aligned,"interleaved sun rays and newly exposed edges agree with serial traces from dawn through night");
        Ripples(scene,check);
        var single=new Lighting(scene,parallel:false);
        var divided=new Lighting(scene,parallel:true);
        var rock=PropShape.Make(Kind.Rock,PropChecks.Pixels(),false)!;
        var twig=PropShape.Make(Kind.Twig,PropChecks.Pixels(),true)!;
        var grass=PropShape.Make(Kind.Grass,Enumerable.Range(0,300).Select(i=>i%5==3?0u:0xff12bc11u).ToArray(),true)!;
        bool color=true,patch=true,wet=false,fields=true;
        bool lens=true;
        var accelerated=new ApertureMap(712,472);
        var reference=new ApertureMap(712,472);
        for(int n=0;n<10;n++)
        {
            var player=new Cutout(132,94+n,16,24,dx:-1,dy:2){IsFarmer=true};
            for(int y=player.Y-24;y<player.Y;y++)
            for(int x=126;x<=138;x++)player.Paint(x,y,0xffc69092);
            var actors=Enumerable.Range(0,n%3==1?2:70).Select(i=>
                ((i+n)%2==0?rock:twig).Place(i%10*20+13,i/10*23+5))
                .Concat(Enumerable.Range(0,n%3==2?144:0).Select(i=>grass.Place(i%12*16-2,i/12*16-3)))
                .Append(player).ToArray();
            LightWindow Window()=>new(221,161){
                View=new View(n*2,2*n+3,221,161,56+n*4,86),
                Sky=n%4==0?Sky.Interior:Sky.At(491+n*7,1100,1200,0,0),
                Actors=actors,Seconds=n*.5f,Fishing=n%4==1
            };
            var a=Window();var b=Window();
            single.RenderLive(a);
            divided.PrepareLive(b);
            var focus=FocusView.AtCursor(scene,actors,b.View.X*4+3,b.View.Y*4+1,323,250);
            bool ran=false;
            divided.ComposeLive(b,actors,()=>{
                accelerated.Update(scene,actors,focus,divided.Coverage);
                ran=true;
            });
            lens&=ran==(actors.Length>=32);
            if(!ran)accelerated.Update(scene,actors,focus,divided.Coverage);
            reference.Update(scene,actors,focus);
            lens&=reference.Count==accelerated.Count && reference.Range==accelerated.Range &&
                accelerated.Vertices.AsSpan(0,accelerated.Count).SequenceEqual(reference.Vertices.AsSpan(0,reference.Count));
            fields&=a.Factor.AsSpan().SequenceEqual(b.Factor) && a.Glow.AsSpan().SequenceEqual(b.Glow)
                && a.Exposure.AsSpan().SequenceEqual(b.Exposure) && a.Lamp.AsSpan().SequenceEqual(b.Lamp)
                && a.Water.SequenceEqual(b.Water);
            wet|=a.Water.Count!=0;
            color&=a.Scale.SequenceEqual(b.Scale) && a.Emit.SequenceEqual(b.Emit);
            int count=a.Patch.Width*a.Patch.Height;
            patch&=count>0 && b.Patch.Width*b.Patch.Height==count &&
                a.Patch.Scale.AsSpan(0,count).SequenceEqual(b.Patch.Scale.AsSpan(0,count)) &&
                a.Patch.Emit.AsSpan(0,count).SequenceEqual(b.Patch.Emit.AsSpan(0,count));
        }
        check(lens,"lens preparation on the lighting bands matches the current pose through cuts and pans");
        check(fields,"visibility bands preserve raw torch, bounced, lantern, water and daylight fields");
        check(wet && color,"parallel lighting matches serial after panning across water and changing actor density");
        check(patch,"subpixel farmer lighting matches serial across moving row boundaries");
    }
}
