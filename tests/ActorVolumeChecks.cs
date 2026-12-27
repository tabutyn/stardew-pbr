using System.Numerics;

namespace StardewPBR;

internal static class ActorVolumeChecks
{
    static void HeldToolChecks(Action<bool,string> check)
    {
        const int size=96,feet=60,x=48;
        var scene=new Scene(new Frame(size,size,new byte[size*size*3],new int[size*size],
            new[]{new Sprite(Kind.Ground,0,0,size,size)},Array.Empty<Vector2>()));
        var farmer=new Cutout(x,feet,12,30){IsFarmer=true};
        for(int row=30;row<feet;row++)
        for(int u=x-6;u<x+6;u++)farmer.Paint(u,row);
        farmer.Volume=new(farmer,.18f);
        var alone=new float[size*size];
        farmer.Project(alone,size,size,x,feet,40,133,0);

        // A fully hidden impact must still reach the ground one tile
        // north of the grip. The farmer wins every overlapping camera ray.
        var tool=new Cutout(x,48,8,8){IsHeldTool=true,SupportAnchor=(x,feet),
            AnchorY=ActorVolume.ToolPlane(feet,48,0,ActorProfile.Impact)};
        for(int row=40;row<48;row++)
        for(int u=x-4;u<x+4;u++)if(row<43 || Math.Abs(u-x)<2)tool.Paint(u,row);
        tool.Volume=new(tool,.15f,ActorProfile.Impact);
        var both=new[]{farmer,tool};
        check(tool.Volume.Corner(x,40,tool.AnchorY,1)==new Vector3(x,40,0) &&
              tool.Volume.Corner(x,48,tool.AnchorY,-1).Z>6 &&
              Enumerable.Range(40,8).All(row=>scene.Pick(x,row,both).Owner==-1),
              "the rear tool reaches its target behind the farmer without stealing the farmer's visible pixels");
        var shade=alone.ToArray();
        tool.Project(shade,size,size,x,feet,40,133,0);
        check(shade[42*size+x]>.5f && alone[42*size+x]==0 &&
              Enumerable.Range(40,14).All(row=>shade[row*size+x]>.5f),
              "the rear tool head and inclined shaft add a continuous shadow outside the farmer");
        var ray=new Vector3(40,0,0);
        var casters=new ActorRays(scene,both);
        check(casters.Blocked(new(x-20,44,2),ray) && !casters.Blocked(new(x-20,44,12),ray) &&
              !new ActorRays(scene,new[]{farmer}).Blocked(new(x-20,44,2),ray),
              "the rear strike blocks a crosswise ray at the shaft and clears when the tool is put away");

        foreach(int facing in new[]{1,3})
        {
            int cx=x+(facing==1?13:-13);
            var can=new Cutout(cx,feet-4,16,12){IsHeldTool=true,SupportAnchor=(x,feet),
                AnchorY=ActorVolume.ToolPlane(feet,feet-4,facing,ActorProfile.WateringCan)};
            for(int row=feet-16;row<feet-4;row++)
            for(int u=cx-8;u<cx+8;u++)
                if(Math.Abs(u-cx)<5 || row==feet-11)can.Paint(u,row);
            can.Volume=new(can,.15f,ActorProfile.WateringCan);
            var mask=alone.ToArray();
            can.Project(mask,size,size,cx,can.AnchorY,40,133,0);
            int span=Enumerable.Range(0,size).Count(row=>mask[row*size+cx]>.5f);
            check(span>=7 && can.Volume.DepthAt(cx,feet-10)>can.Volume.DepthAt(cx-7,feet-11)+2 &&
                  new ActorRays(scene,new[]{farmer,can}).Blocked(new(cx,can.AnchorY-3,0),new(0,0,30)),
                  $"watering can {facing} casts a broad reservoir and narrow spout independently of the farmer");
        }
    }

    internal static void Run(Action<bool,string> check)
    {
        HeldToolChecks(check);
        var cow=new Cutout(36,48,20,20){AnchorY=53};
        cow.SeatHooves(0);
        for(int y=30;y<48;y++)
        for(int x=26;x<46;x++)
            if(y<40 || x is >=27 and <=30 || x is >=40 and <=43 && y<46)cow.Paint(x,y);
        cow.Volume=new(cow,.28f,ActorProfile.Cattle);
        check(cow.SupportAnchor==(36,53) && cow.AnchorY==48 &&
            cow.Volume.Corner(29,48,48,1).Z==0 && cow.Volume.Corner(41,46,48,1).Z==0 &&
            cow.LocalHeight(41,45)<1,"both cow hooves rest on the ground independently of the collision box");
        foreach(int source in new[]{6,86})
        {
            var mask=new float[96*96];
            cow.Project(mask,96,96,36,source,18,120,0);
            check(mask[(source<48?48:47)*96+28]>.8f && mask[(source<48?46:45)*96+41]>.8f &&
                mask[47*96+35]==0,$"a light at Y {source} keeps the cow's two foot shadows attached with open space between");
        }
        cow.AnchorY=53;
        cow.SeatHooves(4);
        check(cow.AnchorY==52,"a jumping cow keeps the real elevation of the jump");
        var near=SerpentArt.At(2560,1200,384,160);
        var trailing=SerpentArt.At(2600,1296,384,160);
        check(near.Center==new Vector2(272,152) && near.Foot==new Vector2(272,164) &&
            trailing.Center==new Vector2(282,176) && trailing.Foot==new Vector2(282,188) &&
            !near.Matches(trailing.Center) && trailing.Matches(trailing.Center+new Vector2(.25f,0)),
            "a turning serpent link follows its own native ground anchor instead of the head");
        check(SerpentArt.Part(96.001f,.001f,31.998f,31.998f) &&
            SerpentArt.Accessory("Characters/Monsters/Royal Serpent",96.001f,.001f) &&
            SerpentArt.Part(.001f,32.001f,31.998f,31.998f) &&
            !SerpentArt.Accessory("Characters/Monsters/Royal Serpent",96.001f,32.001f) &&
            !SerpentArt.Accessory("Characters/Monsters/Serpent",96.001f,.001f) &&
            !SerpentArt.Part(31.9f,0,32,32),
            "only the native royal highlight merges into the corresponding body link");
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
        CreatureProfiles(check,scene);
    }

    static void CreatureProfiles(Action<bool,string> check,Scene scene)
    {
        const int center=47,foot=63;
        var pose=new Cutout(center,foot,24,20);
        for(int y=43;y<foot;y++)
        for(int x=center-12;x<center+12;x++)
            if(x!=center || y<56)pose.Paint(x,y,0xff46856d);

        var common=new ActorVolume(pose,.18f);
        var rounded=new ActorVolume(pose,.18f,ActorProfile.Rounded);
        var armored=new ActorVolume(pose,.18f,ActorProfile.Armored);
        var winged=new ActorVolume(pose,.18f,ActorProfile.Winged);
        check(rounded.DepthAt(center,47)>armored.DepthAt(center,47)+.6f &&
              armored.DepthAt(center,47)>common.DepthAt(center,47)+.6f &&
              rounded.DepthAt(center-6,62)<.3f,
            "round bodies and armored shells thicken through the torso and taper at the foot");
        check(winged.DepthAt(center,50)>winged.DepthAt(center+8,50)*2 &&
              winged.DepthAt(center+8,50)<common.DepthAt(center+8,50),
            "a wing stays thin beyond its body even on an opaque animation frame");

        var level=new Vector3(center-20,foot+5,foot+5-50.5f);
        var light=new Vector3(40,0,0);
        pose.Volume=common;
        bool shallow=new ActorRays(scene,new[]{pose}).Blocked(level,light);
        pose.Volume=rounded;
        var deep=new ActorRays(scene,new[]{pose});
        check(!shallow && deep.Blocked(level,light) &&
              !deep.Blocked(level with { Y=foot+12,Z=foot+12-50.5f },light),
            "rounded bodies widen oblique shadows within their fitted depth");

        var lens=OrbitLens.FromGame(scene.W,scene.H,Vector2.Zero,new(center,foot,12));
        var survey=new Survey(scene.W,scene.H,new Orbit(0,45),false,new uint[scene.W*scene.H],null,lens);
        foreach(var volume in new[]{rounded,armored,winged,new ActorVolume(pose,.18f,ActorProfile.Serpent)})
        {
            pose.Volume=volume;
            survey.Draw(scene,new[]{pose});
            check(Enumerable.Range(0,480).All(i=>
            {
                int x=center-12+i%24,y=43+i/24;
                var live=scene.Pick(x,y,new[]{pose});
                return (live.Owner<0)==pose.Covers(x,y) && survey.SurfaceAt(x,y) is Vector3 projected &&
                    Vector3.Distance(projected,live.Point)<.004f;
            }),"a creature profile preserves painted pixels and openings in the 45 degree view");
        }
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
