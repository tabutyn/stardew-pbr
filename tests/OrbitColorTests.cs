using System.Numerics;

namespace StardewPBR;

internal static class OrbitColorTests
{
    static uint Pack(Vector3 c)=>0xff000000u|(uint)c.X|((uint)c.Y<<8)|((uint)c.Z<<16);
    internal static void Run(Action<bool,string> check)
    {
        PaintedBank(check);
        BuildingPaint(check);
        const int w=112,h=144,rw=79,rh=65;
        var rgb=new byte[w*h*3];
        var tiles=new TileInfo[7*9];
        foreach(var (x,y,id) in new[]{(0,6,542),(1,6,539),(2,7,540),
            (3,7,543),(4,7,442),(5,6,443),(6,6,542)})
            tiles[y*7+x]=new(false,CliffFoot:id);
        var owner=new int[w*h];
        var floor=new uint[w*h];
        for(int i=0;i<owner.Length;i++)
        {
            rgb[3*i]=(byte)(20+i%w);
            rgb[3*i+1]=(byte)(100+i/w);
            rgb[3*i+2]=32;
            floor[i]=0xff20942a;
        }
        var chest=new Sprite(Kind.Chest,39,22,16,22,44,0,Design.Chest);
        var shape=Proxy.Build(new[]{chest})[0].Mesh!;
        for(int y=0;y<22;y++)
        for(int x=0;x<16;x++)
        {
            if(!shape.Hit(x,y,out _,out _))continue;
            int i=(y+22)*w+x+39;
            owner[i]=1;
            rgb[3*i]=240;rgb[3*i+1]=26;rgb[3*i+2]=18;
        }
        var actor=new Cutout(66,49,12,24){AnchorY=52};
        for(int y=29;y<49;y++)
        for(int x=62;x<70;x++)if(x!=65)actor.Paint(x,y,0xfff0100a);
        var actors=new[]{actor};
        var f=new Frame(w,h,rgb,owner,new[]{new Sprite(Kind.Ground,0,0,w,h),chest},
            Array.Empty<Vector2>(),null,tiles,new(384,192,w,h),Underlay:floor);
        var scene=new Scene(f);
        var focus=scene.Pick(32,78).Point;
        var corner=new Vector2(401,211)-new Vector2(f.Area.X,f.Area.Y);
        var lens=OrbitLens.FromGame(rw,rh,corner,focus);
        var pixels=new uint[rw*rh];
        var mesh=Survey.Prepare(scene);
        var game=new Orbit(0,45);
        var cam=new Survey(w,h,game,false,pixels,null,lens,mesh);
        cam.Draw(scene,actors);
        int At(int x,int y)=>(y-19)*rw+x-17;
        bool Same(int x,int y)=>pixels[At(x,y)]==Pack(scene.Review(y*w+x,DisplayMode.Geometry,actors));
        check(Enumerable.Range(0,rw*rh).All(i=>{
            var p=scene.Pick(i%rw+17,i/rw+19,actors).Point;
            var v=cam.Project(p);
            return Math.Abs(v.X-i%rw-.5f)<.001f && Math.Abs(v.Y-i/rw-.5f)<.001f;
        }),"all cropped F6 sample centers survive the first 45 degree projection");
        check(Enumerable.Range(20,12).All(x=>Same(x,26) && Same(x,78)) && Same(80,78),
            "raised ground and both diagonal cliff faces retain their painted colors");
        check(Same(64,36) && Same(65,36) && (pixels[At(64,36)]>>16&255)>180 &&
            (pixels[At(65,36)]>>8&255)>100,"actor paint, the gap between spans and the ground below stay distinct");
        var boot=cam.SurfaceAt(64-17,36-19);
        check(boot!=null && Vector3.Distance(boot.Value,scene.Pick(64,36,actors).Point)<.002f,
            "hovering sprite depth uses its foot anchor and raised support once");
        check((pixels[At(47,33)]&255)>160 && OrbitArt.Sample(scene,-1,null,47,33)==floor[33*w+47],
            "a colored raised chest exposes its own ground layer when rotated");
        check(cam.Depth.All(float.IsFinite),"game-angle crop contains no unfilled raster samples");
        var hit=cam.SurfaceAt(47-17,33-19)!.Value;
        var held=lens.Recenter(hit,cam);
        var turned=new Survey(w,h,new Orbit(22,54),false,pixels,null,held,mesh);
        turned.Draw(scene,actors);
        var v=turned.Project(hit);
        check(Vector2.Distance(new(v.X,v.Y),new(30.5f,14.5f))<.001f && (pixels[14*rw+30]&255)>150,
            "regrabbing the raised chest keeps its paint and off-center pivot fixed");
        var cliff=new Survey(w,h,new Orbit(16,47),false,pixels,null,lens,mesh);
        cliff.Draw(scene,actors);
        var c=cliff.SurfaceAt(15,59);
        check(c!=null && Vector3.Distance(c.Value,focus)<.02f && Same(32,78),
            "tilted camera still samples the original cliff at its contact point");
        var lamp=new OrbitLight(scene,new Sky(Vector3.UnitZ,Vector3.Zero,Vector3.Zero,Vector3.Zero,0),
            new Vector3(32,70,14),actors);
        var raw=new uint[rw*rh];
        var original=new Survey(w,h,new Orbit(16,47),false,raw,null,lens,mesh,channel:DisplayMode.Original);
        original.Draw(scene,actors,lamp);
        var unlit=new Survey(w,h,new Orbit(16,47),false,pixels,null,lens,mesh,channel:DisplayMode.Original);
        unlit.Draw(scene,actors);
        check(pixels.SequenceEqual(raw) && cliff.Depth.SequenceEqual(original.Depth),
            "Original excludes the lamp and shadows while keeping the same rotated texture samples and depth");
        var contacts=new SoilPaint(w,h);
        contacts.Stamp(25,26,0x69180900);
        var comparison=new Survey(w,h,game,false,raw,null,lens,mesh,channel:DisplayMode.Original){OriginalInk=contacts};
        comparison.Draw(scene,actors);
        var nativeInk=raw[At(25,26)];
        var clean=new Survey(w,h,game,false,pixels,null,lens,mesh){OriginalInk=contacts};
        clean.Draw(scene,actors);
        check(nativeInk==SoilPaint.Over(0x69180900,pixels[At(25,26)]) && Same(25,26) &&
            comparison.Depth.SequenceEqual(clean.Depth),
            "Original restores contact paint to the preview floor without modifying PBR or depth");
        var flat=new Survey(w,h,game,false,pixels,null,OrbitLens.FromGame(rw,rh,corner,Vector3.Zero),mesh,false);
        flat.Draw(scene,actors);
        check(!Same(25,26) && !Same(64,36),"clay inspection omits paint without removing the actor");
        var window=new LightWindow(rw,rh){View=new(17,19,rw,rh,32,40,DisplayMode.Mesh),Actors=actors};
        new Lighting(scene).RenderLive(window);
        check(window.Emit.SequenceEqual(pixels),
            "live mesh draws the untextured triangles at the game crop with the current actor");
        var calibrated=new Scene(f with {Reconstruction=Reconstruction.Game});
        var renderer=new Lighting(calibrated);
        renderer.RenderLive(window);
        var first=window.Emit.ToArray();
        window.View=window.View with {X=23,Y=22};
        window.Actors=Array.Empty<Cutout>();
        renderer.RenderLive(window);
        var pan=OrbitLens.FromGame(rw,rh,new(23,22),Vector3.Zero);
        var expected=new Survey(w,h,new Orbit(0,30),false,pixels,lens:pan,paint:false,
            calibration:Reconstruction.Game,channel:DisplayMode.Mesh);
        expected.Draw(calibrated);
        check(!first.SequenceEqual(window.Emit) && window.Emit.SequenceEqual(pixels),
            "untextured mesh follows a panned 30 degree game camera and clears the departed actor");
        var normals=new Survey(w,h,game,true,pixels,null,lens,mesh);
        normals.Draw(scene,actors);
        check(pixels[At(64,36)]==Pack(Scene.EncodeNormal(Vector3.UnitY)) &&
              pixels[At(25,26)]==Pack(Scene.EncodeNormal(scene.Normal[26*w+25])) &&
              scene.SurfaceNormal[26*w+25]==Vector3.UnitZ,
            "normal inspection retains actor direction and shows turf detail on level ground");
        var channels=new[]{DisplayMode.Lit,DisplayMode.SurfaceNormals,DisplayMode.Metalness,DisplayMode.Roughness,DisplayMode.Occlusion};
        check(Enum.GetValues<DisplayMode>().All(value=>ReviewLayers.ToggleGraphics(value)==
            (value==DisplayMode.Original?DisplayMode.Lit:DisplayMode.Original)),
            "Q switches only between Original and remastered RGB from every view");
        check(channels.Select(ReviewLayers.NextChannel).SequenceEqual(channels.Skip(1).Append(DisplayMode.Lit)),
            "C cycles RGB, Normal, Metal, Roughness and ambient occlusion with no artwork or mesh stop");
        check(new[]{DisplayMode.Original,DisplayMode.Geometry,DisplayMode.Mesh}
            .All(value=>ReviewLayers.NextChannel(value)==DisplayMode.SurfaceNormals),
            "C starts material inspection at Normal from outside the cycle");
        check(channels.Append(DisplayMode.Original).All(value=>InspectorLayers.Channel(InspectorLayers.Select(value))==value) &&
            InspectorLayers.Channel(Layer.Normals)==DisplayMode.SurfaceNormals &&
            InspectorLayers.Channel(Layer.Geometry)==DisplayMode.Lit,
            "F9 diagnostics share the graphics toggle and material channels");
        foreach(var channel in channels.Where(ReviewLayers.IsMaterial))
        {
            var sample=new Survey(w,h,game,false,pixels,null,lens,mesh,channel:channel);
            sample.Draw(scene,actors);
            check(new[]{(25,26),(64,36),(65,36)}.All(p=>
                pixels[At(p.Item1,p.Item2)]==Pack(scene.Review(p.Item2*w+p.Item1,channel,actors))) &&
                sample.Depth.SequenceEqual(cam.Depth),
                $"{channel} matches live terrain and actor materials without changing orbit contacts");
        }
        cam.Draw(scene);
        check((pixels[At(64,36)]>>16&255)==32,"rotating without the actor cannot leave paint behind");
        var proxy=scene.Proxies[1];
        var wall=OrbitArt.Wall(proxy,new(39,proxy.Front+60-3,67),-Vector3.UnitX,60);
        var back=OrbitArt.Wall(proxy,new(45,proxy.Front+60-6,67),-Vector3.UnitY,60);
        check(wall==new Vector2(42,37) && back==new Vector2(45,37),
            "side and rear paint follow the facade at the same height on raised foundations");
        var small=new Orbit(359,40).Approach(new Orbit(1,50),.5f);
        check(small==game && game.Approach(new Orbit(.01f,45),.5f)==new Orbit(.01f,45),
            "camera easing crosses north by the short arc and settles exactly");
    }
    static void BuildingPaint(Action<bool,string> check)
    {
        const int w=144,h=176,left=16,top=20;
        var barn=new Sprite(Kind.Barn,left,top,112,107,top+107,52,Design.Barn);
        var mesh=Proxy.Build(new[]{barn})[0].Mesh!;
        var rgb=new byte[w*h*3];
        var owners=new int[w*h];
        for(int y=0;y<barn.Height;y++)
        for(int x=0;x<barn.Width;x++)
        {
            if(!mesh.Hit(x,y,out _,out _))continue;
            int i=(y+top)*w+x+left;
            owners[i]=1;
            rgb[i*3]=200;
            rgb[i*3+1]=31;
        }
        var scene=new Scene(new(w,h,rgb,owners,new[]{new Sprite(Kind.Ground,0,0,w,h),barn},
            Array.Empty<Vector2>()));
        var facade=scene.Pick(left+37,top+81);
        var roof=scene.Pick(left+68,top+28);
        check(OrbitArt.HasBuildingPaint(scene,1,facade.Point,facade.Normal,0) &&
            OrbitArt.HasBuildingPaint(scene,1,roof.Point,roof.Normal,0) &&
            !OrbitArt.HasBuildingPaint(scene,1,facade.Point,Vector3.UnitX,0) &&
            !OrbitArt.HasBuildingPaint(scene,1,facade.Point,-Vector3.UnitY,0) &&
            !OrbitArt.HasBuildingPaint(scene,1,roof.Point-new Vector3(0,8,8),roof.Normal,0),
            "building paint belongs to the visible facade and roof, clear of hidden walls and occluded faces");

        var pixels=new uint[w*h];
        var buffers=new OrbitBuffers(pixels.Length);
        var lens=new OrbitLens(w,h,new Vector3(w/2,top+97,20),new Vector2(w/2,h/2));
        var survey=new Survey(w,h,new Orbit(145,35),false,pixels,null,lens,Survey.Prepare(scene));
        survey.Reuse(buffers);
        var sky=new Sky(Vector3.UnitZ,Vector3.One,Vector3.Zero,Vector3.Zero,0);
        survey.Draw(scene,null,new OrbitLight(scene,sky,new Vector3(-1000)));
        int[] walls=Enumerable.Range(0,pixels.Length).Where(i=>buffers.Owners[i]==1 &&
            (Math.Abs(buffers.Normals[i].X)>.99f || buffers.Normals[i].Y<-.99f)).ToArray();
        check(walls.Length>0 && walls.All(i=>pixels[i]==0xff595959u),
            "the rotated building raster uses one plain gray albedo for side and rear walls");
    }

    static void PaintedBank(Action<bool,string> check)
    {
        const int w=96,h=112;
        var rgb=new byte[w*h*3];
        var owner=new int[w*h];
        var tiles=new TileInfo[w*h/256];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            bool water=x>=64;
            if(water)
            {
                owner[i]=1;
                tiles[(y/16)*(w/16)+x/16]=new(true);
            }
            rgb[3*i]=35;
            rgb[3*i+1]=water?(byte)85:(byte)180;
            rgb[3*i+2]=water?(byte)150:(byte)40;
        }
        var world=new WorldGeometry{Rock=Enumerable.Repeat(0xff0101efu,16*32).ToArray()};
        var scene=new Scene(new(w,h,rgb,owner,new[]{new Sprite(Kind.Ground,0,0,w,h),
            new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles)
            {World=world,Profiles=new SpriteProfiles(w,h)});
        var land=scene.Terrain!;
        var pixels=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(64,54,-4));
        var survey=new Survey(w,h,new(0,45),false,pixels,null,lens,Survey.Prepare(scene));
        survey.Draw(scene);
        var samples=Enumerable.Range(64,6).SelectMany(y=>Enumerable.Range(48,16)
            .Select(x=>y*w+x)).Where(i=>land.Bank(i) && scene.SurfaceNormal[i].Z<.99f).ToArray();
        check(samples.Length>0 && samples.All(i=>pixels[i]==Pack(scene.Review(i,DisplayMode.Geometry))),
            "a painted side of an island retains its ground color in the game camera");
    }

}
