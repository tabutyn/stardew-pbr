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
    Scene? room;
    Stack<Vector3>? route;
    Vector3 requested,goal,routeGoal;
    double stalled,nextSearch;
    static readonly Vector3[] Axes={
        Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ
    };

    internal void Reset()
    {
        initialized=false;
        velocity=default;
        route=null;room=null;stalled=nextSearch=0;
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
        bool indoors=scene.Frame.Indoors;
        if(indoors)
        {
            if(room!=scene || requested!=target)
            {
                if(room!=scene){route=null;nextSearch=0;}
                room=scene;requested=target;
                goal=FindSpace(scene,target);
            }
            target=goal;
            if(route!=null && calibration.Physical(target-routeGoal).LengthSquared()>9)route=null;
            if(route?.TryPeek(out var waypoint)==true)
            {
                if(calibration.Physical(position-waypoint).LengthSquared()<.12f)
                {
                    velocity=default;
                    route.Pop();
                }
                if(route.TryPeek(out waypoint))target=waypoint;
                else route=null;
            }
        }

        if(!initialized || !scene.LanternFits(position,Radius))
        {
            position=FindSpace(scene,initialized && indoors?position:target);
            initialized=true;
            route=null;stalled=0;
            velocity=default;
            return position;
        }
        if(dt==0)return position;
        var before=position;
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
        if(indoors && route==null && calibration.Physical(position-goal).LengthSquared()>2)
        {
            stalled=calibration.Physical(position-before).LengthSquared()<.06f?stalled+dt:0;
            if(stalled>.12 && time>=nextSearch)
            {
                route=Detour(scene,position,goal);
                routeGoal=goal;
                nextSearch=time+.35;
                if(route!=null)velocity=default;
            }
        }
        else stalled=0;
        return position;
    }

    bool TryMove(Scene scene,Vector3 step)
    {
        if(!scene.LanternFits(position+step,Radius))return false;
        position+=step;
        return true;
    }

    static bool ClearSegment(Scene scene,Vector3 start,Vector3 end)
    {
        float length=scene.Frame.Reconstruction.Physical(end-start).Length();
        int count=Math.Max(1,(int)MathF.Ceiling(length/(Radius*.45f)));
        for(int i=1;i<=count;i++)
            if(!scene.LanternFits(Vector3.Lerp(start,end,(float)i/count),Radius))return false;
        return true;
    }

    // Look for a short way around a shelf only after the spring and wall slide stall.
    static Stack<Vector3>? Detour(Scene scene,Vector3 start,Vector3 goal)
    {
        const float stride=Radius*2;
        var scale=new Vector3(1,1,1/scene.Frame.Reconstruction.ZScale);
        float Distance(Vector3 p)=>((goal-p)/scale).Length();
        float limit=Distance(start)+42;
        var open=new PriorityQueue<Vector3,float>();
        var previous=new Dictionary<Vector3,Vector3>{{Vector3.Zero,Vector3.Zero}};
        var cost=new Dictionary<Vector3,float>{{Vector3.Zero,0}};
        open.Enqueue(Vector3.Zero,0);
        for(int visited=0;visited<240 && open.TryDequeue(out var cell,out _);visited++)
        {
            var at=start+cell*stride*scale;
            if(Distance(at)<=stride*1.8f && ClearSegment(scene,at,goal))
            {
                var path=new Stack<Vector3>();
                path.Push(goal);
                for(;cell!=Vector3.Zero;cell=previous[cell])path.Push(start+cell*stride*scale);
                return path;
            }
            foreach(var dir in Axes)
            {
                var adjacent=cell+dir;
                var next=start+adjacent*stride*scale;
                float nextCost=cost[cell]+stride,estimate=nextCost+Distance(next);
                if(estimate>limit || cost.TryGetValue(adjacent,out var old) && nextCost>=old ||
                    !ClearSegment(scene,at,next))continue;
                cost[adjacent]=nextCost;
                previous[adjacent]=cell;
                open.Enqueue(adjacent,estimate);
            }
        }
        return null;
    }

    internal static Vector3 FindSpace(Scene scene,Vector3 target)
    {
        target.X=Math.Clamp(target.X,0,scene.W-.001f);
        target.Y=Math.Clamp(target.Y,0,scene.H-.001f);
        if(scene.LanternFits(target,Radius))return target;
        float step=Radius/scene.Frame.Reconstruction.ZScale;

        // A lower face or corner can put the desired center partly inside
        // its neighbors. Try nearby air on all sides of the original point.
        if(scene.Frame.Indoors)
        {
            var unit=new Vector3(Radius,Radius,step);
            for(int distance=1;distance<=4;distance++)
            {
                Vector3? nearest=null;
                float best=float.PositiveInfinity;
                for(int z=-distance;z<=distance;z++)
                for(int y=-distance;y<=distance;y++)
                for(int x=-distance;x<=distance;x++)
                {
                    if(Math.Max(Math.Max(Math.Abs(x),Math.Abs(y)),Math.Abs(z))!=distance)continue;
                    int length=x*x+y*y+z*z;
                    if(length>=best)continue;
                    var trial=target+unit*new Vector3(x,y,z);
                    if(!scene.LanternFits(trial,Radius))continue;
                    nearest=trial;best=length;
                }
                if(nearest is Vector3 space)return space;
            }
        }
        while(target.Z<256+step && !scene.LanternFits(target,Radius))
            target.Z+=step;
        return target;
    }
}
