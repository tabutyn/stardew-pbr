using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// Index posed silhouettes and single-tile volumes in tile-high bands.
// Rays only visit actors and props that can intersect their depth range.
internal sealed class ActorRays
{
    readonly record struct Plane(Cutout Art,float Y,int Next);
    Plane[] planes=Array.Empty<Plane>();
    int count;
    readonly record struct Projection(float X,float Y,float Dx,float Dy);
    Projection[] projected=Array.Empty<Projection>();
    float[] lampDistance=Array.Empty<float>();
    int[] heads=Array.Empty<int>();
    int start,bandCount,extraBands,forwardBands;
    Vector3 sunRight,sunUp;
    const int LanternSectors=64;
    Vector2 lanternPosition;
    // Flat linked lists share a single pool for both lights. Zero is
    // empty. The projected box test also rejects hash collisions.
    readonly record struct Link(int Id,int Next);
    Link[] links=Array.Empty<Link>();
    int used;
    int[] sunCells=Array.Empty<int>(),lanternCells=Array.Empty<int>();
    bool hasSun,hasLamp;
    int Bucket(int x,int y)=>unchecked((x*73856093 ^ y*19349663)&(sunCells.Length-1));

    void Add(ref int head,int id)
    {
        if(used==links.Length)Array.Resize(ref links,used*2);
        links[used++]=new(id,head);
        head=used;
    }

    // The live composer joins its row workers before accepting the next
    // pose. Orbit snapshots are independent and never enter this path.
    internal sealed class LiveIndex
    {
        readonly ActorRays index=new();
        public ActorRays? Update(Scene scene,Cutout[] pose,Vector3 sunlight,Vector3 lantern)
        {
            if(pose.Length==0 || pose.Length==1 && !scene.HasCliffFaces)
            {
                Array.Clear(index.planes,0,index.count);
                index.count=0;
                return null;
            }
            index.Build(scene,pose,sunlight,lantern);
            return index;
        }
    }
    ActorRays() { }

    // -1 is scenery and -2 is a sign. Resource owners start below them.
    internal static int Owner(int i)=>-3-i;
    static int Band(float y)=>(int)Floor(y/16);

    public ActorRays(Scene scene,Cutout[] pose,Vector3? sunlight=null,Vector3? lantern=null)
        =>Build(scene,pose,sunlight,lantern);

    void Build(Scene scene,Cutout[] pose,Vector3? sunlight,Vector3? lantern)
    {
        if(count>pose.Length)Array.Clear(planes,pose.Length,count-pose.Length);
        count=pose.Length;
        if(planes.Length<count)planes=new Plane[(int)BitOperations.RoundUpToPowerOf2((uint)count)];
        extraBands=forwardBands=bandCount=used=0;
        hasSun=hasLamp=false;
        bool shaped=Array.Exists(pose,a=>a.Volume!=null || a.Gate!=null || a.Prop!=null);
        if(sunlight is { } ray && ray.LengthSquared()>0 && shaped)
        {
            var direction=Vector3.Normalize(ray);
            sunRight=Vector3.Normalize(Vector3.Cross(direction,Abs(direction.Z)>.85f?Vector3.UnitY:Vector3.UnitZ));
            sunUp=Vector3.Cross(direction,sunRight);
            hasSun=true;
            if(projected.Length<count)
            {
                projected=new Projection[planes.Length];
                sunCells=new int[planes.Length*16];
            }
            else Array.Clear(sunCells);
        }
        if(lantern is { } light && shaped)
        {
            lanternPosition=new(light.X,light.Y);
            hasLamp=true;
            if(lampDistance.Length<count)lampDistance=new float[planes.Length];
            if(lanternCells.Length==0)lanternCells=new int[LanternSectors];
            else Array.Clear(lanternCells);
        }
        if((hasSun || hasLamp) && links.Length<count)
            links=new Link[planes.Length*(hasSun?12:4)];
        int first=int.MaxValue,last=int.MinValue;
        for(int i=0;i<pose.Length;i++)
        {
            var a=pose[i];
            float y=a.AnchorY+scene.ActorSupport(a);
            if(a.Volume!=null)
            {
                y+=a.OffsetY*.25f;
                int reach=(int)Ceiling(a.Volume.Reach/16);
                extraBands=Math.Max(reach,extraBands);
                forwardBands=Math.Max(reach,forwardBands);
            }
            planes[i]=new(a,y,-1);
            if(hasSun || hasLamp)
            {
                var (min,max)=Bounds(planes[i]);
                if(hasSun)IndexSun(i,min,max);
                if(hasLamp)IndexLantern(i,min,max);
            }
            if(a.Gate is { } gate)
            {
                extraBands=Math.Max(extraBands,(int)Ceiling((a.AnchorY-gate.MinPoint.Y)/16));
                forwardBands=Math.Max(forwardBands,(int)Ceiling((gate.MaxPoint.Y-a.AnchorY)/16));
            }
            if(a.Prop is { } prop)
            {
                extraBands=Math.Max(extraBands,(prop.RearDepth+15)/16);
                forwardBands=Math.Max(forwardBands,(prop.ForwardDepth+15)/16);
            }
            int band=Band(y);
            first=Math.Min(first,band);
            last=Math.Max(last,band);
        }
        // Short poses cost less to test directly. Keep pathological outliers
        // on the same path so allocation is bounded by the actor count.
        if(pose.Length<12 || last-first>pose.Length*8)
            return;
        start=first;
        bandCount=last-first+1;
        if(heads.Length<bandCount)heads=new int[bandCount];
        Array.Fill(heads,-1,0,bandCount);
        for(int i=0;i<count;i++)
        {
            int b=Band(planes[i].Y)-start;
            planes[i]=planes[i] with {Next=heads[b]};
            heads[b]=i;
        }
    }

    static (Vector3 Min,Vector3 Max) Bounds(Plane plane)
    {
        var a=plane.Art;
        if(a.Gate is { } gate)
        {
            float z=plane.Y-a.AnchorY;
            var lift=new Vector3(0,z,z);
            return (gate.MinPoint+lift,gate.MaxPoint+lift);
        }
        float phaseX=a.Volume!=null?a.OffsetX*.25f:0;
        float phaseY=a.Volume!=null?a.OffsetY*.25f:0;
        float depth=a.Volume?.Reach??0;
        float y0=plane.Y-depth-(a.Prop?.RearDepth??0);
        float y1=plane.Y+depth+(a.Prop?.ForwardDepth??0);
        float low=plane.Y-phaseY-a.Y;
        var min=new Vector3(a.Left+phaseX,y0,low-depth);
        var max=new Vector3(a.Left+phaseX+a.Width,y1,low+Max(a.Top,a.Prop?.Top??0)+depth);
        return (min,max);
    }

    // Parallel sunlight sees one silhouette regardless of the receiver.
    // Bin its projected bounds before testing the body intersection.
    static int SunCell(float value)=>(int)Floor(value/8);
    void IndexSun(int id,Vector3 min,Vector3 max)
    {
        var center=(min+max)*.5f;
        var extent=(max-min)*.5f;
        float x=Vector3.Dot(center,sunRight),y=Vector3.Dot(center,sunUp);
        float dx=Vector3.Dot(extent,Vector3.Abs(sunRight))+.001f;
        float dy=Vector3.Dot(extent,Vector3.Abs(sunUp))+.001f;
        projected[id]=new(x,y,dx,dy);
        for(int v=SunCell(y-dy);v<=SunCell(y+dy);v++)
        for(int u=SunCell(x-dx);u<=SunCell(x+dx);u++)
            Add(ref sunCells[Bucket(u,v)],id);
    }

    // A ray toward the mouse lantern can only reach casters within its
    // azimuth. The vertical test still uses the original 3D volume.
    static int Sector(float angle)=>(int)Floor(angle*(LanternSectors/(2*PI)));
    void IndexLantern(int id,Vector3 min,Vector3 max)
    {
        var l=lanternPosition;
        var nearest=Vector2.Clamp(l,new(min.X,min.Y),new(max.X,max.Y));
        lampDistance[id]=Vector2.DistanceSquared(nearest,l);
        int begin=0,end=LanternSectors-1;
        if(l.X<min.X || l.X>max.X || l.Y<min.Y || l.Y>max.Y)
        {
            float center=Atan2((min.Y+max.Y)*.5f-l.Y,(min.X+max.X)*.5f-l.X);
            float near=0,far=0;
            void Corner(float x,float y)
            {
                float angle=IEEERemainder(Atan2(y-l.Y,x-l.X)-center,2*PI);
                near=Min(near,angle);far=Max(far,angle);
            }
            Corner(min.X,min.Y);Corner(min.X,max.Y);
            Corner(max.X,min.Y);Corner(max.X,max.Y);
            begin=Sector(center+near-.0001f);
            end=Sector(center+far+.0001f);
        }
        for(int k=begin;k<=end;k++)
            Add(ref lanternCells[k&(LanternSectors-1)],id);
    }

    static bool Hit(in Plane plane,Vector3 p,Vector3 ray)
    {
        var a=plane.Art;
        if(a.Gate is { } gate)
        {
            float z=plane.Y-a.AnchorY;
            return gate.Blocks(p-new Vector3(0,z,z),ray);
        }
        if(a.Prop is { } resource)
        {
            if(Max(p.X,p.X+ray.X)<a.Left || Min(p.X,p.X+ray.X)>=a.Left+a.Width ||
               Max(p.Y,p.Y+ray.Y)<plane.Y-resource.RearDepth ||
               Min(p.Y,p.Y+ray.Y)>plane.Y+resource.ForwardDepth)return false;
            return resource.Blocks(p-new Vector3(a.Left,plane.Y,plane.Y-a.Y),ray);
        }
        var volume=a.Volume;
        const float first=.00001f,last=.99999f;
        if(Abs(ray.Y)>.001f)
        {
            float inv=1/ray.Y,t=(plane.Y-p.Y)*inv;
            float reach=(volume?.Reach??0)*Abs(inv);
            if(t+reach<=0 || t-reach>=1)return false;
            if(t>0 && t<1 && volume?.Shifted!=true)
            {
                float x=p.X+t*ray.X,y=plane.Y-p.Z-t*ray.Z;
                if(volume!=null)
                {
                    x-=a.OffsetX*.25f;
                    y-=a.OffsetY*.25f;
                }
                if(a.Covers((int)Floor(x),(int)Floor(y)))return true;
            }
            return volume!=null && volume.Occludes(a,plane.Y,p,ray,Max(first,t-reach),Min(last,t+reach));
        }
        return volume!=null && Abs(p.Y-plane.Y)<=volume.Reach &&
            volume.Occludes(a,plane.Y,p,ray,first,last);
    }

    public bool Blocked(Vector3 p,Vector3 ray,int except=-1,bool sunlight=false,bool lantern=false)
    {
        if(sunlight && hasSun)
        {
            float u=Vector3.Dot(p,sunRight),v=Vector3.Dot(p,sunUp);
            for(int j=sunCells[Bucket(SunCell(u),SunCell(v))];j!=0;j=links[j-1].Next)
            {
                int i=links[j-1].Id;
                ref readonly var box=ref projected[i];
                if(Abs(box.X-u)>box.Dx || Abs(box.Y-v)>box.Dy || Owner(i)==except)continue;
                if(Hit(planes[i],p,ray))return true;
            }
            return false;
        }
        if(lantern && hasLamp)
        {
            float angle=Atan2(p.Y-lanternPosition.Y,p.X-lanternPosition.X);
            int head=lanternCells[Sector(angle)&(LanternSectors-1)];
            float distance=ray.X*ray.X+ray.Y*ray.Y+.01f;
            for(int j=head;j!=0;j=links[j-1].Next)
            {
                int i=links[j-1].Id;
                if(lampDistance[i]<=distance && Owner(i)!=except && Hit(planes[i],p,ray))return true;
            }
            return false;
        }
        if(extraBands==0 && forwardBands==0 && Abs(ray.Y)<=.001f)return false;
        if(bandCount==0)
        {
            for(int i=0;i<count;i++)
                if(Owner(i)!=except && Hit(planes[i],p,ray))return true;
            return false;
        }
        int from=Band(p.Y)-start,to=Band(p.Y+ray.Y)-start;
        int lo=Math.Max(0,Math.Min(from,to)-forwardBands), hi=Math.Min(bandCount-1,Math.Max(from,to)+extraBands);
        for(int b=lo;b<=hi;b++)
        for(int i=heads[b];i>=0;i=planes[i].Next)
            if(Owner(i)!=except && Hit(planes[i],p,ray))return true;
        return false;
    }
}

// The inspector can see a different surface on every ray after a turn.
// Light the winning fragments in world space, never with the exposure
// of the frontmost sprite at the same art-camera coordinates.
internal sealed class OrbitLight
{
    readonly Scene scene;
    readonly Sky sky;
    internal FishLayer? Underwater(Vector3 eye)
    {
        if(scene.Water is not { } water || water.Fish.Length==0 && water.Pads.Length==0)return null;
        var layer=new FishLayer();
        layer.Render(scene,null,scene.Frame.Reconstruction.Stored(eye),water.SwimTime,sky,options.CursorLight?lamp:null,options.Shadows,options.Normals,options.CursorGain);
        return layer;
    }
    readonly Vector3 lamp;
    readonly Dictionary<(int,int),List<(Vector3 Position,float Energy)>> near;
    readonly Dictionary<(int,int),List<(Emitter Light,bool Pulse)>> nearbyFixtures;
    internal bool Pulsing {get;private set;}
    readonly float power=1;
    readonly System.Collections.Concurrent.ConcurrentDictionary<(Vector3,int),WorldLight> local=new();
    WorldLight Fixture((Vector3 Position,int Post) key)=>
        scene.World.Fixture(key.Position,key.Post,shadows.Value.Moving);
    readonly Cutout[] moving;
    readonly List<(Emitter Light,bool Pulse)> emitters=new();
    internal void Emitters(GpuFrame target,float pulse,View? view=null)
    {
        if(target.Isolated)return;
        target.LiveSources=options.Torches;
        target.Window=view;
        target.CapturedCount=0;
        if(options.Torches)target.CaptureCeiling();
        foreach(var (light,animated) in emitters)
        {
            // A cached fixture index can outlive a ceiling edit.
            if(light.Ceiling)continue;
            target.CapturedCount++;
            if(light.ReplacedLive)target.ReplaceableCount++;
            float gain=animated?pulse:light.Gain(target.Sky);
            target.CaptureFixture(gain==1?light:light with {Color=light.Color*gain});
        }
    }
    internal void Begin(GpuFrame target,int width,int height,Vector3 eye,Cutout[]? visible=null)
    {
        // Actor ownership and support indices belong to the poses rasterized
        // this frame, even if the lighting setup predates the last pose.
        target.Begin(scene,visible??moving,width,height,lamp,sky,sky.Ambient,eye,true,shadows:options.Shadows,cursorGain:options.CursorGain);
        Emitters(target,power);
    }
    internal Options Settings=>options;
    internal Vector3 Painted(Vector3 p,Vector3 n,int owner)=>scene.Frame.Reconstruction.Normal(Detail(p,n,owner));
    readonly Options options;
    readonly Lazy<WorldLight> shadows;
    WorldLight Prepare()=>scene.World.Lights(sky,options.CursorLight?lamp:null,moving);

    internal int? PreviewMinutes=>sky.PreviewMinutes;
    internal Vector3 Source=>lamp;
    OrbitLight(OrbitLight source,Cutout[] actors,float power,Sky sun,Vector3 position)
    {
        Pulsing=source.Pulsing;this.power=power;
        scene=source.scene;sky=sun;lamp=position;
        emitters=source.emitters;near=source.near;nearbyFixtures=source.nearbyFixtures;options=source.options;moving=actors;
        shadows=new(Prepare);
    }
    public OrbitLight Refresh(Scene next,Vector3 offset)=>new(next,sky,lamp+offset,null,options);
    public OrbitLight WithActors(Cutout[] actors,float seconds=0,Sky? daylight=null,Vector3? position=null)
    {
        float level=Pulsing?ModelLights.PortalPower(seconds):1;
        var sun=daylight??sky;
        var point=position??lamp;
        bool same=PoseSnapshot.Same(moving,actors);
        return same && level==power && sun==sky && point==lamp?
            this:new(this,same?moving:PoseSnapshot.Freeze(actors),level,sun,point);
    }

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors=null)
        :this(scene,sky,lamp,actors,Options.Default) { }

    public OrbitLight(Scene scene,Sky sky,Vector3 lamp,Cutout[]? actors,Options options)
    {
        this.options=options;
        this.scene=scene;this.sky=sky;this.lamp=lamp;moving=actors==null?Array.Empty<Cutout>():PoseSnapshot.Freeze(actors);
        shadows=new(Prepare);
        near=new();
        nearbyFixtures=new();
        if(!options.Torches)return;
        foreach(var t in scene.Frame.Torches)
        {
            Add(Emitter.Fire(scene,t,scene.Frame.World.Campfires.Contains(t)));
        }
        foreach(var point in scene.Frame.World.FlamePositions(scene.Terrain))
            Add(new(point,new(1,.57f,.24f),Lighting.TorchReach) {Profile=MineSource.Torch});
        void Add(Emitter source)
        {
            int reach=Lighting.TorchReach;
            var point=source.Point;
            float energy=source.Color.X;
            emitters.Add((source,false));
            for(int y=(int)Floor((point.Y-reach)/64);y<=(int)Floor((point.Y+reach)/64);y++)
            for(int x=(int)Floor((point.X-reach)/64);x<=(int)Floor((point.X+reach)/64);x++)
            {
                if(!near.TryGetValue((x,y),out var list))near[(x,y)]=list=new();
                list.Add((point,energy));
            }
        }
        IndexFixtures();
    }

    void IndexFixtures()
    {
        foreach(var lamp in scene.FixedLights)
            AddFixture(lamp,false);
        foreach(var (id,fixture) in scene.Frame.World.Fixtures)Index(id,fixture.Sources());
        foreach(var (id,hearth) in scene.Frame.World.Hearths)if(hearth.Lit)Index(id,hearth.Sources());

        for(int id=0;id<scene.Proxies.Length;id++)
        {
            var d=scene.Proxies[id].Art.Design;
            Pulsing|=d==Design.PortalFigure;
            if(ModelLights.Emits(d,d==Design.FurnitureTubeTV && scene.Frame.World.ActiveScreens.Contains(id)))Index(id,ModelLights.Lamps(d),true);
        }

        void Index(int id,IEnumerable<FixtureEmitter> sources,bool housing=false)
        {
            var proxy=scene.Proxies[id];
            if(proxy.Mesh==null || !housing && !proxy.Mesh.NativeContacts)return;
            float support=scene.Support(proxy)+proxy.Lift;
            Vector3 origin=new(proxy.Art.X,proxy.Front+support,support);
            // Captured states also serve static previews. In live frames
            // replace these exact sockets with the current native switch.
            bool switched=!housing && scene.Frame.Sprites[id].FurnitureFoot!=null;
            foreach(var source in sources)
            {
                var light=source with {Position=source.Position+origin};
                AddFixture(new(light.Position,light.Tint,light.Reach,ModelLights.GlowingPost(proxy.Art.Design)?id:int.MinValue,
                    proxy.Art.Design==Design.MapMarket?id:-1,switched || proxy.Art.Design is Design.FurnitureTubeTV or Design.MapMarket,light.NightOnly),proxy.Art.Design==Design.PortalFigure);
            }
        }

        void AddFixture(Emitter source,bool pulse)
        {
            var point=source.Point;
            float reach=source.Reach;
            emitters.Add((source,pulse));
            for(int y=(int)Floor((point.Y-reach)/64);y<=(int)Floor((point.Y+reach)/64);y++)
            for(int x=(int)Floor((point.X-reach)/64);x<=(int)Floor((point.X+reach)/64);x++)
            {
                if(!nearbyFixtures.TryGetValue((x,y),out var cell))nearbyFixtures[(x,y)]=cell=new();
                cell.Add((source,pulse));
            }
        }
    }

    internal bool Blocked(Vector3 p,Vector3 ray,int id,bool sunlight=false,bool lantern=false)=>
        Obstructed(p,ray,id,sunlight,lantern,int.MinValue);

    bool Obstructed(Vector3 p,Vector3 ray,int id,bool sunlight,bool lantern,int emittingPost)
    {
        if(sunlight)return shadows.Value.Sun(p);
        if(lantern)return shadows.Value.Lamp(p);
        if(moving.Length>0 && new ActorRays(scene,moving).Blocked(p,ray,id))return true;
        return LandscapeBlocks(scene,p,ray,id,emittingPost);
    }

    // A conservative broad phase also used to rank the moving shadow
    // candidates. The actual GPU occlusion test always uses mesh depth.
    internal static bool LandscapeBlocks(Scene scene,Vector3 p,Vector3 ray,int id,int emittingPost)
    {
        var terrain=scene.Terrain;
        if(terrain?.BlocksDeck(p.X,p.Y,p.Z,ray)==true)return true;
        float dist=Max(Abs(ray.X),Abs(ray.Y));
        if(dist<1)return false;
        var d=ray/dist;
        for(float t=.8f;t<dist-.35f;)
        {
            var q=p+t*d;
            int x=(int)Floor(q.X),y=(int)Floor(q.Y);
            if((uint)x>=scene.W || (uint)y>=scene.H || q.Z>256)break;
            int i=y*scene.W+x;
            if(scene.Blocks(i,q.Z,id,emittingPost:emittingPost) || (terrain!=null && terrain.BlocksFloor(i,q.Z)))return true;
            t+=q.Z<0?1:Max(1,scene.Clearance[i]-1);
        }
        return false;
    }

    float Point(Vector3 p,Vector3 n,int owner,Vector3 light,float range,bool torch=false,int emittingPost=int.MinValue)
    {
        var ray=light-p;
        var physical=scene.Frame.Reconstruction.Physical(ray);
        float dd=physical.LengthSquared(),fall=1-dd/(range*range);
        if(fall<=0 || dd<.01f)return 0;
        float cosine=Vector3.Dot(n,physical)/Sqrt(dd);
        if(cosine<=0)return 0;
        if(options.Shadows)
        {
            var maps=options.CursorLight && light==lamp?shadows.Value:local.GetOrAdd((light,emittingPost),Fixture);
            if(maps.Lamp(p))return 0;
        }
        // Orbit applies direct exposure to the whole color, while the
        // live pass splits it across diffuse and additive channels.
        if(CaveLantern.Owns(emittingPost))return cosine*CaveLantern.Energy(dd,-ray);
        return cosine*(torch?.46f*Lighting.TorchEnergy(dd):.85f*fall*Sqrt(fall)/(1+dd/(range*15)));
    }

    Vector3 Detail(Vector3 point,Vector3 normal,int owner)
    {
        if(!options.Normals)return normal;
        int index=ActorRays.Owner(0)-owner;
        if((uint)index>=moving.Length)return scene.PaintedNormal(point,normal,owner);
        var actor=moving[index];
        if(actor.Prop?.HasRelief!=true)return normal;
        int x=(int)Floor(point.X),y=(int)Floor(point.Y-point.Z);
        if(!actor.Covers(x,y) || Abs(point.Z-scene.SheetSupport(actor)-actor.LocalHeight(x,y))>1)return normal;
        return actor.ShadingNormal(x,y,scene.Frame.Reconstruction,normal);
    }

    internal Vector3 HandleGlint(Vector3 point,Vector3 normal,Vector3 eye,int owner)
    {
        if(!options.CursorLight)return Vector3.Zero;
        var calibration=scene.Frame.Reconstruction;
        var contact=point+calibration.Stored(calibration.Normal(normal)*.7f);
        normal=calibration.Normal(Detail(point,normal,owner));
        var ray=calibration.Physical(lamp-contact);
        float distance=ray.LengthSquared();
        if(distance<.01f || distance>=125*125)return Vector3.Zero;
        float power=options.CursorGain*Point(contact,normal,owner,lamp,125);
        if(power<=0)return Vector3.Zero;
        bool glazing=(uint)owner<scene.Frame.Sprites.Length && ArchitecturalRelief.HasGlazing(scene.Frame.Sprites[owner].Design);
        var material=(glazing?Material.Glass:Material.Handle).Adjust(options);
        float shine=Lighting.MetalSpecular(normal,ray/Sqrt(distance),eye,material.Metal,material.Rough,1)*power*105;
        return new Vector3(1,.77f,.58f)*shine;
    }

    internal Vector3 Horizon=>sky.Horizon;

    internal Vector3 Exposure(Vector3 point,Vector3 n,int owner)
    {
        var calibration=scene.Frame.Reconstruction;
        // Offset visibility rays along the actual mesh, then use the same
        // painted normal as gameplay for the light's angle of incidence.
        var geometric=calibration.Normal(n);
        var p=point+calibration.Stored(geometric*.7f);
        var detail=Detail(point,n,owner);
        n=detail==n?geometric:calibration.Normal(detail);
        var ambient=sky.Ambient*(.70f+.10f*Max(0,n.Z));
        var direction=sky.Direction;
        float incidence=Vector3.Dot(direction,n);
        if(incidence>0 && sky.Beam!=Vector3.Zero)
        {
            float sun=!options.Shadows?1:shadows.Value.Visibility(point,geometric,direction,calibration,
                owner<=ActorRays.Owner(0));
            ambient+=sky.Beam*(1.35f*incidence*sun);
        }
        float direct=options.CursorLight?options.CursorGain*Point(p,n,owner,lamp,125)*1.25f:0;
        var cell=((int)Floor(p.X/64),(int)Floor(p.Y/64));
        if(near.TryGetValue(cell,out var lights))
            foreach(var light in lights)direct+=light.Energy*Point(p,n,owner,light.Position,Lighting.TorchReach,torch:true);
        var exposure=ambient+new Vector3(1,.60f,.29f)*direct;
        if(nearbyFixtures.TryGetValue(cell,out var forms))
            foreach(var (light,pulse) in forms)
            {
                int sign=light.Sign;
                if(sign>=0 && sign==owner && ModelLights.JojaPanel(p.X-scene.Proxies[sign].Art.X,
                    p.Y-p.Z-scene.Proxies[sign].Art.Y))continue;
                exposure+=light.Color*(pulse?power:light.Gain(sky))*Point(p,n,owner,light.Point,light.Reach,true,light.Exclude);
            }
        return exposure;
    }
}
