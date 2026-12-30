using System.Numerics;

namespace StardewPBR;

// The cursor selects a destination in world space. The emitter takes
// a damped, collision-tested path to it on the game thread.
internal sealed class LanternMotion
{
    internal const float PointerGain=.5f;
    internal const float CavePointerGain=.8f;
    internal static float Gain(bool held,bool muted,bool underground=false)=>
        muted?0:held?1:underground?CavePointerGain:PointerGain;
    internal const string ItemId="BallRoller.StardewPBR_HandLantern";
    internal const string QualifiedId="(O)"+ItemId;
    internal static bool Equipped(string? heldItem)=>heldItem==QualifiedId;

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
    const float Frequency=23,Speed=400;
    Vector3 position,velocity;
    MapWindow area;
    double previous;
    bool initialized;
    Scene? captured;
    Stack<Vector3>? route;
    Vector3 requested,goal,routeGoal;
    double nextSearch;
    static readonly Vector3[] Axes={
        Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ
    };

    internal void Reset()
    {
        initialized=false;
        velocity=default;
        route=null;captured=null;nextSearch=0;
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
        if(route!=null && calibration.Physical(goal-routeGoal).LengthSquared()>12*12)route=null;
        if(route!=null)
        {
            // Rejoin the direct approach as soon as the corner clears.
            if(ClearSegment(scene,position,goal))route=null;
            else
            {
                while(route.TryPeek(out var p) && calibration.Physical(position-p).LengthSquared()<.0025f)route.Pop();
                if(route.Count>1)target=route.Peek();
                else route=null;
            }
        }

        if(!initialized || !scene.LanternFits(position,Radius))
        {
            position=initialized?FindSpace(scene,position):goal;
            initialized=true;
            route=null;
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
        Vector3 offset;
        if(route!=null)
        {
            // A corner is a turn, not a stopping point. Follow each tested
            // segment at the usual speed and keep the sweep at every step.
            offset=-difference;
            velocity=Vector3.Zero;
        }
        else
        {
            var damped=velocity+Frequency*difference;
            float decay=MathF.Exp(-Frequency*dt);
            offset=(difference+damped*dt)*decay-difference;
            velocity=(velocity-Frequency*damped*dt)*decay;
        }
        float length=calibration.Physical(offset).Length();
        if(length>Speed*dt)offset*=Speed*dt/length;
        int steps=Math.Max(1,(int)MathF.Ceiling(MathF.Min(length,Speed*dt)/(Radius*.45f)));
        Vector3 step=offset/steps;
        bool collided=false,roof=false;
        var turn=before;
        for(int i=0;i<steps;i++)
        {
            collided|=Slide(scene,step,ref roof);
            if(i==steps/2)turn=position;
        }
        // At low frame rates the sweep can go around a corner while the
        // straight line between displayed positions cuts through it.
        if(collided && steps>6 && !ClearSegment(scene,before,position,Radius*.5f))
        {
            position=turn;
            velocity=Vector3.Zero;
        }
        if(collided && calibration.Physical(position-target).LengthSquared()>2)
        {
            float oldDistance=calibration.Physical(before-target).Length();
            float distance=calibration.Physical(position-target).Length();
            if((roof || oldDistance-distance<.5f*Math.Min(length,Speed*dt)) && time>=nextSearch)
            {
                route=Detour(scene,position,goal);
                routeGoal=goal;
                nextSearch=time+(route==null ? .35 : .05);
            }
        }
        return position;
    }

    bool Slide(Scene scene,Vector3 step,ref bool roof)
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
            // Do not slide deeper beneath a roof while trying to climb it.
            if(step.Z>0 && normal.Z<-.35f)roof=true;
            var tangent=WithoutNormal(scale.Physical(step)*(1-clear),normal);
            velocity=scale.Stored(WithoutNormal(scale.Physical(velocity),normal));
            if(tangent.LengthSquared()<.0001f)break;
            step=scale.Stored(tangent);
        }
        return collided;
    }

    static Vector3 WithoutNormal(Vector3 step,Vector3 normal)=>
        step-Math.Min(0,Vector3.Dot(step,normal))*normal;

    static bool ClearSegment(Scene scene,Vector3 start,Vector3 end,float clearance=Radius)
    {
        if(start.X==end.X && start.Y==end.Y)
            return scene.LanternColumn(start,end.Z,clearance);
        var delta=end-start;
        float length=scene.Frame.Reconstruction.Physical(delta).Length();
        int count=Math.Max(1,(int)MathF.Ceiling(length/(Radius*.45f)));
        // Preserve constant axes exactly on a path tangent to a wall.
        // A weighted sum of the endpoints can round into that wall.
        for(int i=1;i<count;i++)
            if(!scene.LanternFits(start+delta*((float)i/count),clearance))return false;
        return scene.LanternFits(end,clearance);
    }

    // Look for a short way around a shelf only after the spring and wall slide stall.
    static Stack<Vector3>? Detour(Scene scene,Vector3 start,Vector3 goal)
    {
        const float stride=Radius*2;
        var scale=new Vector3(1,1,1/scene.Frame.Reconstruction.ZScale);
        // A wide obstruction can exhaust the local search before it
        // reaches either end. Test a few parallel lanes, sides first.
        var side=Math.Abs(goal.X-start.X)>Math.Abs(goal.Y-start.Y)?Vector3.UnitY:Vector3.UnitX;
        bool Lane(Vector3 a,Vector3 b)=>ClearSegment(scene,start,a) && ClearSegment(scene,goal,b) &&
            ClearSegment(scene,a,b);
        for(int i=1;i<=4;i++)
        {
            var shift=side*(i*stride);
            if(Lane(start+shift,goal+shift))return new(new[]{goal,goal+shift,start+shift});
            if(Lane(start-shift,goal-shift))return new(new[]{goal,goal-shift,start-shift});
        }
        // A lamp under an eave may have to back out before rising.
        // Check each vertical interval once. At a blocked endpoint,
        // approach that endpoint from a nearby open column instead.
        float rise=stride*scale.Z;
        var up=start;
        var down=goal;
        List<Vector3>? departure=null,arrival=null;
        for(float z=Math.Max(start.Z,goal.Z)+rise;z<256+2*rise;z+=rise)
        {
            if(!Ascend(ref up,ref departure,start,z) || !Ascend(ref down,ref arrival,goal,z))break;
            if(!ClearSegment(scene,up,down))continue;
            var path=new Stack<Vector3>();
            path.Push(goal);
            if(arrival!=null)foreach(var p in arrival)path.Push(p);
            path.Push(down);
            path.Push(up);
            if(departure!=null)
                for(int i=departure.Count-1;i>=0;i--)path.Push(departure[i]);
            return path;
        }
        return null;

        bool Ascend(ref Vector3 from,ref List<Vector3>? edge,Vector3 original,float z)
        {
            var raised=new Vector3(from.X,from.Y,z);
            if(ClearSegment(scene,from,raised))
            {
                from=raised;
                return true;
            }
            if(edge!=null)return false;
            edge=Exit(scene,original,z,scale);
            if(edge==null)return false;
            from=new(edge[^1].X,edge[^1].Y,z);
            return true;
        }
    }

    static List<Vector3>? Exit(Scene scene,Vector3 start,float elevation,Vector3 scale)
    {
        float high=256+Radius*scale.Z;
        bool Open(Vector3 p)=>ClearSegment(scene,p,new(p.X,p.Y,high));
        int blocked=0;
        for(int k=1;k<=16 && blocked!=255;k++)
        for(int dir=0;dir<8;dir++)
        {
            if((blocked & (1<<dir))!=0)continue;
            var axis=dir<4?Axes[dir]:.7071f*(Axes[(dir-4)/2]+Axes[2+dir%2]);
            var p=start+axis*(2*k*Radius);
            if(!ClearSegment(scene,p-axis*(2*Radius),p))blocked|=1<<dir;
            else if(Open(p) && ClearSegment(scene,start,p))return new(){p};
        }
        var open=new Queue<Vector3>();
        var prev=new Dictionary<Vector3,Vector3>();
        var step=Radius*scale;
        prev[Vector3.Zero]=Vector3.Zero;
        open.Enqueue(Vector3.Zero);
        for(int n=0;n<450 && open.TryDequeue(out var cell);n++)
        {
            var at=start+cell*step;
            if(at.Z<=elevation && Open(at))
            {
                var path=new List<Vector3>();
                while(cell!=Vector3.Zero)
                {
                    path.Add(start+cell*step);
                    cell=prev[cell];
                }
                path.Reverse();
                return path;
            }
            for(int x=-1;x<=1;x++)
            for(int y=-1;y<=1;y++)
            for(int z=-1;z<=1;z++)
            {
                var next=cell+new Vector3(x,y,z);
                if(prev.ContainsKey(next))continue;
                var p=start+next*step;
                if(!scene.LanternFits(p,Radius)){prev.Add(next,next);continue;}
                if(!ClearSegment(scene,at,p))continue;
                prev.Add(next,cell);
                open.Enqueue(next);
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
