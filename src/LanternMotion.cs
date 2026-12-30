using System.Numerics;

namespace StardewPBR;

// The cursor selects a destination in world space. The emitter takes
// a damped, collision-tested path to it on the game thread.
internal sealed class LanternMotion
{
    // Spacing in art pixels. Keep the ring and diamond clear at every zoom.
    internal const float DotPitch=2.5f;
    internal static int GuideDots(float distance)
        =>float.IsFinite(distance) && distance>=9 ? 1+(int)MathF.Floor(MathF.Min(distance-9,4096)/DotPitch) : 0;

    // On a cutaway the physical wall is drawn down at floor height.
    // Limit the displayed guide, including its diamond, to the natural
    // vertical lift of the lamp. Do not move the emitter into the wall.
    internal static Vector2 DisplayOffset(Vector2 offset,Reconstruction camera,bool cutaway)
    {
        float limit=Contact.StandOff/camera.ZScale;
        return cutaway && offset.LengthSquared()>limit*limit ? Vector2.Normalize(offset)*limit : offset;
    }

    internal const float Radius=2.75f;
    const float Frequency=17,Speed=400;
    Vector3 position,velocity;
    MapWindow area;
    double previous;
    bool initialized;
    Scene? captured;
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
        route=null;captured=null;stalled=nextSearch=0;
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
        if(captured!=scene || requested!=target)
        {
            if(captured!=scene){route=null;nextSearch=0;}
            captured=scene;requested=target;
            goal=FindSpace(scene,target);
        }
        target=goal;
        if(route!=null && calibration.Physical(goal-routeGoal).LengthSquared()>24*24)route=null;
        while(route?.TryPeek(out var waypoint)==true)
        {
            if(calibration.Physical(position-waypoint).LengthSquared()>.36f)
            {
                target=waypoint;
                break;
            }
            route.Pop();
            if(route.Count==0)route=null;
        }

        if(!initialized || !scene.LanternFits(position,Radius))
        {
            position=initialized?FindSpace(scene,position):goal;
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
        bool collided=false;
        for(int i=0;i<steps;i++)collided|=Slide(scene,step);
        if(collided && calibration.Physical(position-target).LengthSquared()>2)
        {
            float oldDistance=calibration.Physical(before-target).Length();
            float distance=calibration.Physical(position-target).Length();
            stalled=oldDistance-distance<4*dt?stalled+dt:0;
            if(stalled>.12 && time>=nextSearch)
            {
                route=Detour(scene,position,goal);
                routeGoal=goal;
                nextSearch=time+.35;
                stalled=0;
            }
        }
        else stalled=0;
        return position;
    }

    bool Slide(Scene scene,Vector3 step)
    {
        var scale=scene.Frame.Reconstruction;
        bool collided=false;
        for(int contact=0;contact<3;contact++)
        {
            if(scene.LanternFits(position+step,Radius))
            {
                position+=step;
                return collided;
            }

            collided=true;
            float clear=0,solid=1;
            for(int i=0;i<5;i++)
            {
                float t=(clear+solid)*.5f;
                if(scene.LanternFits(position+step*t,Radius))clear=t;
                else solid=t;
            }
            scene.LanternFits(position+step*solid,Radius,out var normal);
            position+=step*clear;
            if(normal==Vector3.Zero){velocity=Vector3.Zero;return true;}
            var tangent=WithoutNormal(scale.Physical(step)*(1-clear),normal);
            velocity=scale.Stored(WithoutNormal(scale.Physical(velocity),normal));
            if(tangent.LengthSquared()<.0001f)break;
            step=scale.Stored(tangent);
        }
        return collided;
    }

    static Vector3 WithoutNormal(Vector3 step,Vector3 normal)=>
        step-Math.Min(0,Vector3.Dot(step,normal))*normal;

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
        float limit=Distance(start)+60;
        var open=new PriorityQueue<Vector3,float>();
        var previous=new Dictionary<Vector3,Vector3>{{Vector3.Zero,Vector3.Zero}};
        var cost=new Dictionary<Vector3,float>{{Vector3.Zero,0}};
        open.Enqueue(Vector3.Zero,0);
        for(int visited=0;visited<360 && open.TryDequeue(out var cell,out _);visited++)
        {
            var at=start+cell*stride*scale;
            if(Distance(at)<=stride*1.8f && ClearSegment(scene,at,goal))
            {
                var reversed=new List<Vector3>{goal};
                for(;cell!=Vector3.Zero;cell=previous[cell])reversed.Add(start+cell*stride*scale);
                var corners=new List<Vector3>();
                var from=start;
                for(int near=reversed.Count-1;near>=0;)
                {
                    int far=0;
                    while(far<near && !ClearSegment(scene,from,reversed[far]))far++;
                    from=reversed[far];
                    corners.Add(from);
                    near=far-1;
                }
                corners.Reverse();
                return new(corners);
            }
            foreach(var dir in Axes)
            {
                var adjacent=cell+dir;
                var next=start+adjacent*stride*scale;
                // Prefer a route along or down a surface over climbing
                // above a tree or wall when either path is open.
                float nextCost=cost[cell]+stride*(dir.Z>0?1.8f:1),estimate=nextCost+Distance(next);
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
        // its neighbors. Start with the nearest air in any direction.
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
        while(target.Z<256+step && !scene.LanternFits(target,Radius))
            target.Z+=step;
        return target;
    }
}

// Hold the opening light and keep it steady while manipulating the camera.
// Pixel refers to the presented survey, in its own raster coordinates.
internal sealed class OrbitLantern
{
    readonly LanternMotion spring=new();
    (int X,int Y)? pixel;
    bool following;

    internal void Pointer(int x,int y,bool canAim)
    {
        if(!canAim)
        {
            following=false;
            spring.Reset();
        }
        else if(pixel is { } last && last!=(x,y))following=true;
        pixel=(x,y);
    }

    internal Vector3 Track(Scene scene,Survey shown,Vector3 current,double seconds)
    {
        if(!following || pixel is not { } target || shown.LightContact(target.X,target.Y) is not Contact hit)
            return current;
        return spring.Advance(scene,scene.LanternTarget(hit),seconds);
    }
}
