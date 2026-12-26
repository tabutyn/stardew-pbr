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
        for(int i=2;i<=120;i++)point=motion.Advance(scene,behind,i/60d);
        check(point.X>43 && point.X<48 && scene.LanternFits(point,LanternMotion.Radius) &&
            !scene.LanternFits(new Vector3(47,55,8),LanternMotion.Radius),
            "a swept lantern sphere stops before its edge touches a building across the cursor path");
        var clear=new Vector3(100,76,8);
        for(int i=121;i<=300;i++)point=motion.Advance(scene,clear,i/60d);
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
        var closeToEdge=new Vector3(46.5f,55,8);
        var nearest=LanternMotion.FindSpace(room,closeToEdge);
        check(nearest.Z==closeToEdge.Z && nearest.X<closeToEdge.X &&
            room.LanternFits(nearest,LanternMotion.Radius),
            "an indoor target overlapping a wall snaps into nearby air at the same height");
    }
}
