using System.Numerics;

namespace StardewPBR;

// The cursor selects a destination in world space. The emitter takes
// a damped, collision-tested path to it on the game thread.
internal sealed class LanternMotion
{
    internal const float Radius=2.75f;
    const float Frequency=17,Speed=400;
    Vector3 position,velocity;
    MapWindow area;
    double previous;
    bool initialized;

    internal void Reset()
    {
        initialized=false;
        velocity=default;
    }

    internal Vector3 Advance(Scene scene,Vector3 target,double time)
    {
        var calibration=scene.Frame.Reconstruction;
        var window=scene.Frame.Area;
        if(initialized && window!=area)
            position+=new Vector3(area.X-window.X,area.Y-window.Y,0);
        area=window;
        float dt=(float)Math.Clamp(time-previous,0,.05);
        previous=time;
        if(!initialized || !scene.LanternFits(position,Radius))
        {
            initialized=true;
            velocity=default;
            position=FindSpace(scene,target);
            return position;
        }
        if(dt==0)return position;
        var difference=position-target;
        if(calibration.Physical(difference).LengthSquared()<.0025f && calibration.Physical(velocity).LengthSquared()<.01f &&
            scene.LanternFits(target,Radius))
        {
            velocity=Vector3.Zero;
            return position=target;
        }
        var damped=velocity+Frequency*difference;
        float decay=MathF.Exp(-Frequency*dt);
        var offset=(difference+damped*dt)*decay-difference;
        velocity=(velocity-Frequency*damped*dt)*decay;
        float length=calibration.Physical(offset).Length();
        if(length>Speed*dt)offset*=Speed*dt/length;
        int steps=Math.Max(1,(int)MathF.Ceiling(MathF.Min(length,Speed*dt)/(Radius*.45f)));
        Vector3 step=offset/steps;
        for(int i=0;i<steps;i++)
        {
            if(TryMove(scene,step))continue;
            // Keep the tangential motion when the sphere meets a wall.
            if(!TryMove(scene,new Vector3(step.X,0,0)))velocity.X=0;
            if(!TryMove(scene,new Vector3(0,step.Y,0)))velocity.Y=0;
            if(!TryMove(scene,new Vector3(0,0,step.Z)))velocity.Z=0;
        }
        return position;
    }

    bool TryMove(Scene scene,Vector3 step)
    {
        if(!scene.LanternFits(position+step,Radius))return false;
        position+=step;
        return true;
    }

    internal static Vector3 FindSpace(Scene scene,Vector3 target)
    {
        target.X=Math.Clamp(target.X,0,scene.W-.001f);
        target.Y=Math.Clamp(target.Y,0,scene.H-.001f);
        float step=Radius/scene.Frame.Reconstruction.ZScale;
        while(target.Z<256+step && !scene.LanternFits(target,Radius))
            target.Z+=step;
        return target;
    }
}
