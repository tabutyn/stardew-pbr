using System.Numerics;

namespace StardewPBR;

internal static class ActorVolumeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int w=96,h=96,left=39,front=58,width=18,height=25;
        var model=new Cutout(left+width/2,front,width,height);
        bool Opaque(int x,int y)=>y<15 ? x is >=1 and <=16 && !(x==9 && y==4):
            x is >=3 and <=6 or >=11 and <=14;
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
            if(Opaque(x,y))model.Paint(left+x,front-height+y,0xff8ca6c2);
        model.Volume=new ActorVolume(model,.28f);
        var volume=model.Volume;
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        Cutout[] actors={model};
        var hit=scene.Pick(left+9,43,actors);
        check(hit.Owner==-1 && hit.Point.Y>front+2 && hit.Normal.Length()>.999f &&
              scene.Pick(left+8,front-3,actors).Owner==0,
            "moving silhouettes give the torso depth while keeping the gap between the feet");
        var right=scene.Pick(left+15,43,actors);
        var leftEdge=scene.Pick(left+2,43,actors);
        check(right.Normal.X>.3f && leftEdge.Normal.X<-.3f &&
              volume.DepthAt(left+4,57)<.3f,
            "side lighting follows the body curvature while the planted foot stays near the ground");
        var ray=new Vector3(width+10,0,0);
        var rayStart=new Vector3(left-4,front+1,front+1-43.5f);
        var rays=new ActorRays(scene,actors);
        check(rays.Blocked(rayStart,ray) && !rays.Blocked(rayStart,ray,except:ActorRays.Owner(0)),
            "an edge-on body casts a shadow and excludes its own surface from the test");
        var legGap=new Vector3(left+9.5f,front-5,front-5-(front-3.5f));
        check(!rays.Blocked(legGap,new Vector3(0,10,10)) &&
              rays.Blocked(legGap with { X=left+4.5f },new Vector3(0,10,10)),
            "angled light passes between the legs and stops at an opaque leg");
        var sunDirection=new Vector3(42,65,70);
        var sunIndex=new ActorRays(scene,actors,sunDirection);
        check(Enumerable.Range(0,w*h).All(i=>
        {
            var point=new Vector3(i%w+.5f,i/w+.5f,0);
            return sunIndex.Blocked(point,sunDirection,sunlight:true)==rays.Blocked(point,sunDirection);
        }),"directional shadow bins preserve actor blockers on the sampled scene");
        var lantern=new Vector3(32,33,24);
        var lanternIndex=new ActorRays(scene,actors,lantern:lantern);
        check(Enumerable.Range(0,w*h).All(i=>
        {
            var point=new Vector3(i%w+.5f,i/w+.5f,0);
            var toLight=lantern-point;
            return lanternIndex.Blocked(point,toLight,lantern:true)==rays.Blocked(point,toLight);
        }),"lantern azimuth bins keep the same exact body intersections");
        var planarShade=new float[w*h];
        var bodyShade=new float[w*h];
        model.Volume=null;
        model.Project(planarShade,w,h,left-13,front,23,133,0);
        model.Volume=volume;
        model.Project(bodyShade,w,h,left-13,front,23,133,0);
        check(bodyShade.Zip(planarShade).Any(p=>p.First>0 && p.Second==0) &&
              bodyShade.Zip(planarShade).All(p=>p.First>=p.Second),
            "live ground shadow includes the front and rear body surfaces");
        var coverage=new ActorCoverage(scene);
        var viewport=new View(30,30,40,40,44,61);
        coverage.Build(viewport,actors);
        check(Enumerable.Range(0,1600).All(i=>
        {
            int x=30+i%40,y=30+i/40;
            var target=scene.Pick(x,y,actors);
            return target.Owner==coverage.Owners[i] &&
                (target.Owner>=0 || Math.Abs(target.Point.Z-coverage.Heights[i])<.001f);
        }),"live actor raster and scene picking keep the same front surface");

        var pixels=new uint[w*h];
        var ground=new uint[w*h];
        var lens=OrbitLens.FromGame(w,h,Vector2.Zero,new(left+width*.5f,front,12));
        var artCamera=new Survey(w,h,new Orbit(0,45),false,pixels,null,lens);
        artCamera.Draw(scene,actors);
        check(Enumerable.Range(0,width*height).All(k=>
        {
            int x=left+k%width,y=front-height+k/width;
            return artCamera.SurfaceAt(x,y) is Vector3 p &&
                Vector3.Distance(p,scene.Pick(x,y,actors).Point)<.003f;
        }),"the full art-camera footprint agrees with live picking");
        check(Enumerable.Range(0,width*height).Any(k=>
            volume.Step(left+k%width,front-height+k/width)==2),
            "thick torso interiors share facets while the original pixel boundaries stay exact");
        var side=new Orbit(90,45);
        new Survey(w,h,side,false,ground,null,lens).Draw(scene);
        new Survey(w,h,side,false,pixels,null,lens).Draw(scene,actors);
        check(pixels.Where((ink,i)=>ink!=ground[i]).Count()>40,
            "painted body and legs remain visible after a quarter turn");
        coverage.Build(viewport,Array.Empty<Cutout>());
        check(coverage.Owners.Take(1600).All(owner=>owner==0),
            "the moving volume disappears with its retired pose");
        FlyingPose(check,scene,viewport);
    }

    static void FlyingPose(Action<bool,string> check,Scene scene,View viewport)
    {
        const int x=47,foot=62;
        Cutout Flight(int lift)
        {
            var pose=new Cutout(x,foot-lift,18,14){AnchorY=foot};
            for(int y=0;y<14;y++)
            for(int u=-9;u<9;u++)
                if(Math.Abs(u)<=(y is >=4 and <=7?7:3))
                    pose.Paint(x+u,pose.Y-1-y,0xff509cde);
            pose.Volume=new ActorVolume(pose,.18f);
            return pose;
        }
        var landed=Flight(0);
        var flying=Flight(16);
        var low=scene.Pick(x,landed.Y-6,new[]{landed});
        var high=scene.Pick(x,flying.Y-6,new[]{flying});
        check(high.Owner==-1 && low.Owner==-1 && Math.Abs(high.Point.Y-low.Point.Y)<2 &&
            high.Point.Z-low.Point.Z>15 && high.Point.Z-low.Point.Z<18 &&
            high.Point.Y-high.Point.Z==flying.Y-5.5f,
            "a flying pose retains its ground anchor and exact painted projection");
        var rays=new ActorRays(scene,new[]{flying});
        var direction=new Vector3(32,0,0);
        check(rays.Blocked(new Vector3(x-16,foot,22),direction) &&
            !rays.Blocked(new Vector3(x-16,foot,4),direction),
            "flight casts a lifted shadow with open space below the bird");
        var coverage=new ActorCoverage(scene);
        coverage.Build(viewport,new[]{landed});
        int old=(landed.Y-6-viewport.Y)*viewport.Width+x-viewport.X;
        int now=(flying.Y-6-viewport.Y)*viewport.Width+x-viewport.X;
        bool grounded=coverage.Owners[old]<0 && coverage.Owners[now]>=0;
        coverage.Build(viewport,new[]{flying});
        check(grounded && coverage.Owners[old]>=0 && coverage.Owners[now]<0,
            "takeoff replaces the old flight pose immediately in live coverage");
    }
}
