using System.Numerics;

namespace StardewPBR;

internal static class LanternMotionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const int width=128,height=96;
        var frame=new Frame(width,height,new byte[3*width*height],new int[width*height],
            new[]{new Sprite(Kind.Ground,0,0,width,height),new Sprite(Kind.Box,48,26,24,38)},
            Array.Empty<Vector2>());
        var scene=new Scene(frame);
        var motion=new LanternMotion();
        var start=new Vector3(20,55,8);
        var behind=new Vector3(100,55,8);
        motion.Advance(scene,start,0);
        var first=motion.Advance(scene,behind,1/60d);
        check(first.X>start.X && first.X<behind.X-30,
            "the emitter eases toward a new cursor target instead of jumping there");
        Vector3 point=first;
        bool untouched=true,approached=false;
        float highest=point.Z;
        for(int i=2;i<=150;i++)
        {
            point=motion.Advance(scene,behind,i/60d);
            untouched &= scene.LanternFits(point,LanternMotion.Radius);
            approached |= point.X is >43 and <48 && point.Y is >48 and <61;
            highest=Math.Max(highest,point.Z);
        }
        check(untouched && approached && Vector3.Distance(point,behind)<.06f && highest<12 &&
            !scene.LanternFits(new Vector3(47,55,8),LanternMotion.Radius,out var wallNormal) && wallNormal.X<-.999f,
            $"a swept lantern sphere goes around the building at ground level without crossing its walls ({point}; peak {highest})");
        var clear=new Vector3(100,76,8);
        for(int i=151;i<=300;i++)point=motion.Advance(scene,clear,i/60d);
        check(Vector3.Distance(point,clear)<.06f,"the lantern slides along the building and catches up through open air");
        var shifted=new Scene(frame with {Area=new MapWindow(16,0,width,height)});
        point=motion.Advance(shifted,clear-Vector3.UnitX*16,300/60d);
        check(Vector3.Distance(point,clear-Vector3.UnitX*16)<.06f,
            "changing capture origin preserves the lantern in world space");
        var window=new LightWindow(width,height)
            {View=new(0,0,width,height,15,12),RequestedLantern=point};
        var lighting=new Lighting(shifted);
        lighting.PrepareLive(window);
        check(window.Source==point && window.Next(shifted,window.View,0,false,Array.Empty<Cutout>(),point)==LightUpdate.None,
            "the worker lights from the solved emitter and keeps a stationary field cached");
        var canopy=new Cutout(88,35,16,24);
        for(int y=13;y<=20;y++)
        for(int x=81;x<95;x++)
            canopy.Paint(x,y);
        for(int y=21;y<35;y++)canopy.Paint(88,y);
        var grove=new Scene(frame with {Trees=new[]{canopy}});
        check(!grove.LanternFits(new Vector3(84.5f,36,18),LanternMotion.Radius) &&
            grove.LanternFits(new Vector3(84.5f,36,6),LanternMotion.Radius),
            "the sphere touches the tree canopy and can pass below the branches");

        var room=new Scene(frame with {Trees=new[]{canopy},Indoors=true});
        motion.Reset();
        var under=new Vector3(84.5f,36,6);
        var above=new Vector3(84.5f,36,30);
        point=motion.Advance(room,under,0);
        bool clearRoute=point==under;
        bool leftShaft=false;
        for(int i=1;i<=180;i++)
        {
            point=motion.Advance(room,above,i/60d);
            clearRoute &= room.LanternFits(point,LanternMotion.Radius);
            leftShaft |= Vector2.Distance(new(point.X,point.Y),new(under.X,under.Y))>LanternMotion.Radius;
        }
        check(clearRoute && leftShaft && Vector3.Distance(point,above)<.06f,
            $"the indoor lantern takes a clear path around an overhang and reaches its target ({point})");
        motion.Reset();
        motion.Advance(room,above,0);
        bool descendedClear=true;
        for(int i=1;i<=150;i++)
        {
            var moving=under+Vector3.UnitX*MathF.Sin(i*.23f)*Math.Max(0,3-i/15f);
            point=motion.Advance(room,moving,i/60d);
            descendedClear &= room.LanternFits(point,LanternMotion.Radius);
        }
        check(descendedClear && Vector3.Distance(point,under)<.06f,
            $"the lantern descends from above an overhang while the cursor keeps moving ({point})");

        var outdoor=new Scene(frame with {Reconstruction=Reconstruction.Game,
            Tiles=Enumerable.Range(0,width/16*(height/16)).Select(i=>
                new TileInfo(false,SurfaceZ:i/8<3?36:0)).ToArray()});
        motion.Reset();
        var summit=new Vector3(30,36,54);
        var baseOfShelf=new Vector3(30,90,12);
        point=motion.Advance(outdoor,summit,0);
        bool terraceClear=true;
        float largestStep=0;
        for(int i=1;i<=120;i++)
        {
            var last=point;
            point=motion.Advance(outdoor,baseOfShelf,i/60d);
            terraceClear &= outdoor.LanternFits(point,LanternMotion.Radius);
            largestStep=Math.Max(largestStep,Reconstruction.Game.Physical(point-last).Length());
        }
        check(terraceClear && largestStep<6.68f && Vector3.Distance(point,baseOfShelf)<.06f,
            $"the calibrated lantern slides off the upper shelf and follows lower terrain without a jump ({point})");

        // The pond's face and basin share an owner yet have different
        // world depths. Sample the marked rear water edge and open water.
        const int left=24,top=8;
        var pond=new Sprite(Kind.Prop,left,top,80,80,top+80,71,Design.Pond);
        var owner=new int[width*height];
        var mesh=Proxy.Build(new[]{pond})[0].Mesh!;
        for(int y=0;y<80;y++)
        for(int x=0;x<80;x++)
            if(mesh.Hit(x,y,out _,out _))owner[(top+y)*width+left+x]=1;
        var pool=new Scene(frame with {Owner=owner,Sprites=new[]{frame.Sprites[0],pond}});
        const int size=Scene.CursorStampSize,half=size/2;
        var stamp=new byte[size*size];
        var edge=pool.Pick(left+48,top+12);
        pool.CursorStamp(edge,null,stamp);
        bool At(int x,int y,byte ink)=>stamp[(y+half)*size+x+half]==ink;
        check(edge.Normal==Vector3.UnitZ && At(-3,-1,2) && At(3,-1,2) &&
            At(-3,1,2) && At(3,1,2) && At(3,-3,1) && At(4,-2,0) && At(0,0,0),
            "the rear pond water keeps a complete outlined cursor where the rim clips the projected ring");
        var clearWater=pool.Pick(left+40,top+44);
        pool.CursorStamp(clearWater,null,stamp);
        check(At(-3,-1,2) && At(4,-2,1) && pool.LanternFits(
            LanternMotion.FindSpace(pool,pool.LanternTarget(edge)),LanternMotion.Radius),
            "the open surface keeps its projected ring and the rim lantern still finds clear space");

        var closeToEdge=new Vector3(46.5f,55,8);
        var nearest=LanternMotion.FindSpace(room,closeToEdge);
        check(nearest.Z==closeToEdge.Z && nearest.X<closeToEdge.X &&
            room.LanternFits(nearest,LanternMotion.Radius),
            "an indoor target overlapping a wall snaps into nearby air at the same height");
    }
}
