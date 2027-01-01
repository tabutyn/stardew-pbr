using System.Numerics;
using static System.MathF;
using static StardewPBR.Surface;

namespace StardewPBR;

// Current presentation only. The native fruit sprite supplies the position
// and its saturated midtones supply the hue, without white shine or outlines.
internal readonly record struct FruitLight(Vector3 Position,Vector3 Color)
{
    internal const float Radius=48;
    internal static Vector3 Chroma(uint ink)
    {
        if((ink>>24)<160)return Vector3.Zero;
        var c=new Vector3(ink&255,ink>>8&255,ink>>16&255)/255;
        float chroma=Max(c.X,Max(c.Y,c.Z))-Min(c.X,Min(c.Y,c.Z));
        return c*c*(chroma*chroma);
    }
    internal static Vector3 Tint(Vector3 sum)
    {
        float peak=Max(sum.X,Max(sum.Y,sum.Z));
        return peak>.001f?sum/peak:Vector3.Zero;
    }
}

internal enum Layer { Lit, Original, Height, Normals, Metalness, Roughness, Shadows, Bounce, Geometry, SurfaceNormals, Compare, Occlusion }
// Reference render checks use the same surface channels as live inspection.
internal static class InspectorLayers
{
    internal static DisplayMode Channel(Layer layer)=>layer switch
    {
        Layer.Original=>DisplayMode.Original,
        Layer.Normals or Layer.SurfaceNormals=>DisplayMode.SurfaceNormals,
        Layer.Metalness=>DisplayMode.Metalness,
        Layer.Roughness=>DisplayMode.Roughness,
        Layer.Occlusion=>DisplayMode.Occlusion,
        _=>DisplayMode.Lit
    };

    internal static Layer Select(DisplayMode channel)=>channel switch
    {
        DisplayMode.Original=>Layer.Original,
        DisplayMode.SurfaceNormals=>Layer.SurfaceNormals,
        DisplayMode.Metalness=>Layer.Metalness,
        DisplayMode.Roughness=>Layer.Roughness,
        DisplayMode.Occlusion=>Layer.Occlusion,
        _=>Layer.Lit
    };
}

internal readonly record struct Options(bool Torches, bool Shadows, bool Normals, bool Bounce,
    float Daylight, float Radius, float Metal, float Roughness, float CursorGain=1)
{
    internal bool CursorLight=>CursorGain>0;
    public static Options Default => new(true,true,true,true,.22f,5,1,0);
}

// Static lighting and the current pose share immutable triangle depth snapshots.
internal sealed partial class Lighting
{
    readonly Scene map;
    WorldLight shadows;
    WorldLight fruitShadows;
    public Scene Scene=>map;
    readonly int w,h;
    readonly Vector3[] fixedLight, fixedBounce, direct, reflected;
    readonly float[] fixedShade, shade;
    readonly ActorCoverage coverage;
    internal ActorCoverage Coverage=>coverage;
    readonly Dictionary<int,Reflections.ActorSample> mirrors=new();
    Cutout[]? mirroredPose;
    sealed record Torch(Vector3 Source,int Left,int Top,int Right,int Bottom,float[] Diffuse,Vector3 Tint,int EmittingPost,bool Pulsing)
    {
        internal WorldLight Shadows;
    }
    // Illuminate the portal last. Only retain pixels reached by it,
    // including metallic bounce, and never accumulate rounding errors.
    readonly record struct PulsePixel(int I,Vector3 Base,Vector3 Shine,Vector3 Light,Vector3 Bounce);
    PulsePixel[] pulse=Array.Empty<PulsePixel>();
    Dictionary<int,(Vector3 Base,Vector3 Shine)>? recording;
    void Remember(int i)=>recording?.TryAdd(i,(fixedLight[i],fixedBounce[i]));
    void SetPower(float power)
    {
        foreach(var p in pulse)
        {
            fixedLight[p.I]=p.Base+p.Light*power;
            fixedBounce[p.I]=p.Shine+p.Bounce*power;
        }
    }
    Vector3[]? fixtureShade;
    readonly List<Torch> torches=new();
    // A light's Z lifts both Y and Z by the same amount. Its centre in
    // artwork stays (X,Y-TorchAltitude), with a wider projected radius in Y.
    const int LightCell=32;
    internal const int TorchReach=96,TorchAltitude=8;
    internal const float CampfireGain=2.6f;
    Vector3? FireTint(Vector2 t)=>map.Frame.World.Campfires.Contains(t)?
        new Vector3(1,.57f,.24f)*CampfireGain:null;
    internal static float TorchEnergy(float distanceSquared)
    {
        float fall=MathF.Max(0,1-distanceSquared/(TorchReach*TorchReach));
        return 1.45f*fall*fall/(1+distanceSquared/2050);
    }
    int tileStride;
    Torch[][] nearby=Array.Empty<Torch[]>();
    void IndexTorches()
    {
        if(torches.Count==0){nearby=Array.Empty<Torch[]>();return;}
        tileStride=(w+LightCell-1)/LightCell;
        int rows=(h+LightCell-1)/LightCell;
        var cells=new List<Torch>?[tileStride*rows];
        foreach(var t in torches)
        {
            int top=t.Top/LightCell,bottom=Math.Min(rows-1,(t.Bottom-1)/LightCell);
            for(int y=top;y<=bottom;y++)
            for(int x=t.Left/LightCell;x<=(t.Right-1)/LightCell;x++)
                (cells[y*tileStride+x]??=new()).Add(t);
        }
        nearby=Array.ConvertAll(cells,cell=>cell?.ToArray()??Array.Empty<Torch>());
    }
    Options? cache;
    float panelGain;
    float PanelGain(Sky? sky)=>map.Frame.World.CeilingRooms.Length==0?1:CeilingPanel.Gain(sky.GetValueOrDefault());
    readonly Reconstruction calibration;
    float[]? meshDepth;
    public Lighting(Scene scene,bool? parallel=null)
    {
        this.parallel=parallel??Environment.ProcessorCount>=4;
        map=scene; calibration=scene.Frame.Reconstruction; w=map.W; h=map.H;
        int n=w*h;
        coverage=new ActorCoverage(scene);
        fixedLight=new Vector3[n]; fixedBounce=new Vector3[n];
        direct=new Vector3[n]; reflected=new Vector3[n];
        fixedShade=new float[n]; shade=new float[n];
    }
    internal float Visibility(int owner, float x, float y, float z, Vector3 ray, float radius,
        Vector3 cliffNormal=default)=>TraceLight(owner,x,y,z,ray,radius,cliffNormal,int.MinValue);

    float TraceLight(int owner,float x,float y,float z,Vector3 ray,float radius,Vector3 cliffNormal,int emittingPost)
    {
        bool cliff=cliffNormal!=Vector3.Zero;
        if(cliff)
        {
            // Start on the air side of the fitted wall, clear of the
            // receiver's raster cell. The ray still ends at the emitter.
            var offset=cliffNormal*.9f;
            x+=offset.X;y+=offset.Y;z+=offset.Z;
            ray-=offset;
            owner=-1;
        }
        float dist=Max(Abs(ray.X),Abs(ray.Y));
        bool deck=map.Terrain?.BlocksDeck(x+.5f,y+.5f,z,ray)==true;
        if(dist<.001f)return deck?0:1;
        if(!deck && z>=0 && z+ray.Z>=0 && (uint)(int)y<h && (uint)(int)x<w &&
            map.Clearance[(int)y*w+(int)x]>dist+radius+2 &&
            (map.Terrain==null || map.Terrain.FloorAt((int)y*w+(int)x)<=Min(z,z+ray.Z)))return 1;
        int samples=radius<.1f?1:3;
        // A ground ray used to move almost two cells per step, skipping
        // a narrow stone toe entirely. Clearance still skips empty space.
        int lit=samples;
        for(int a=0;a<samples;a++)
        {
            float d=(a==0?0:a==1?.72f:-.72f)*radius/dist;
            float dx=ray.X-ray.Y*d,dy=ray.Y+ray.X*d;
            int steps=Math.Max(2,(int)Ceiling(Max(Abs(dx),Abs(dy))*(dist<4?2:1)));
            float du=dx/steps,dv=dy/steps,dz=ray.Z/steps;
            if(a==0?deck:map.Terrain?.BlocksDeck(x+.5f,y+.5f,z,
                new Vector3(du*steps,dv*steps,ray.Z))==true){lit--;continue;}
            float stride=1/Max(Abs(du),Abs(dv));
            float u=x+.5f,v=y+.5f,t=z+(cliff || dist<4 || map.Frame.World.GreenhouseInterior ? .12f : 1);
            for(int j=1;j<steps;j++)
            {
                u+=du; v+=dv; t+=dz;
                if(u<0||u>=w||v<0||v>=h)break;
                int i=(int)v*w+(int)u;
                if(map.Blocks(i,t,owner,z>0,emittingPost) ||
                    (map.Terrain!=null ? map.Terrain.BlocksFloor(i,t) : t<0 && !map.Shore.Basin[i])){lit--;break;}
                if(t<0 || ray.Z+z<0)continue;
                int skip=(int)((map.Clearance[i]-1)*stride);
                if(skip>0){u+=du*skip;v+=dv*skip;t+=dz*skip;j+=skip;}
            }
        }
        return (float)lit/samples;
    }

    internal static float CliffIncidence(Vector3 geometry,Vector3 detail,Vector3 direction)
    {
        float facing=Sat(8*Vector3.Dot(geometry,direction));
        return Max(0,Vector3.Dot(detail,direction))*facing*facing*(3-2*facing);
    }

    float SunIncidence(int i,Vector3 direction)=>map.CliffFace(i)
        ?CliffIncidence(calibration.Normal(map.SurfaceNormal[i]),calibration.Normal(map.Normal[i]),direction)
        :Max(0,Vector3.Dot(calibration.Normal(map.Normal[i]),direction));
    void Cast(int x,int y,float z,Vector3 ray,Vector3 energy,float rough,Vector3[] target,int owner,bool occlusion)
    {
        if(ray.Z>-.12f || z<1)return;
        float t=-z/ray.Z;
        if(t>80)return;
        int cx=(int)Round(x+ray.X*t),cy=(int)Round(y+ray.Y*t);
        if((uint)cx>=w||(uint)cy>=h)return;
        if(occlusion&&Visibility(owner,x,y,z,ray*t,0)==0)return;
        float radius=1.3f+t*(.05f+.31f*rough*rough);
        int r=Math.Min(12,(int)Ceiling(radius));
        float inv=1/(radius*radius);
        for(int yy=Math.Max(0,cy-r);yy<=Math.Min(h-1,cy+r);yy++)
        for(int xx=Math.Max(0,cx-r);xx<=Math.Min(w-1,cx+r);xx++)
        {
            int b=yy*w+xx;
            if(map.Height[b]>1 || map.Frame.Sprites[map.Frame.Owner[b]].Kind is not (Kind.Ground or Kind.Paving or Kind.Water))continue;
            float fall=Max(0,1-((xx-cx)*(xx-cx)+(yy-cy)*(yy-cy))*inv);
            if(recording!=null)Remember(b);
            target[b]+=energy*(fall*fall*inv);
        }
    }
    void Illuminate(int px,int py,bool torch,Options o,Vector3[] light,Vector3[] bounce,float[] shadow,bool live=false,Vector3? source=null,Vector3? emitterTint=null,int emittingPost=int.MinValue,int sign=-1,LightMaps? maps=null,int reach=TorchReach)
    {
        var lightPosition=source??(torch?new Vector3(px+.5f,py+TorchAltitude+.5f,TorchAltitude):map.Pick(px,py).Light);
        if(torch && !source.HasValue && map.Terrain!=null){
            float baseZ=map.Terrain.Support(px,py+TorchAltitude+1);
            lightPosition+=new Vector3(0,baseZ,baseZ);
        }
        float altitude=lightPosition.Z;
        float lampX=lightPosition.X-.5f,groundY=lightPosition.Y-.5f;
        bool mounted=CaveLantern.Owns(emittingPost);
        int radius=torch?reach:133;
        var tint=emitterTint??(torch?new Vector3(1,.57f,.24f):new Vector3(1,.74f,.43f)*o.CursorGain);
        // Bound the work by the projected light sphere. Even an elevated
        // source can light the ground or a neighbouring roof.
        int midX=(int)Round(lampX);
        int top=Math.Max(0,(int)Floor(groundY-altitude-radius*calibration.ProjectedRadius));
        int bottom=Math.Min(h-1,(int)Ceiling(groundY+radius));
        Torch? patch=null;
        if(torch&&live)
        {
            int l=Math.Max(0,px-radius),r=Math.Min(w,px+radius+1);
            int t=Math.Clamp(top,0,bottom+1);
            patch=new Torch(lightPosition,l,t,r,bottom+1,new float[(r-l)*(bottom+1-t)],tint,emittingPost,recording!=null);
            torches.Add(patch);
        }
        if(o.Shadows && torch)maps=map.World.Fixture(lightPosition,emittingPost).Stationary;
        int left=Math.Max(0,midX-radius),right=Math.Min(w-1,midX+radius);
        for(int y=top;y<=bottom;y++)
        for(int x=left;x<=right;x++)
        {
            int i=y*w+x,id=map.Frame.Owner[i];
            if(sign>=0 && id==sign && ModelLights.JojaPanel(x-map.Proxies[id].Art.X,y-map.Proxies[id].Art.Y))continue;
            float z=map.Height[i];
            // The underside of a raised shelf cannot illuminate its top.
            if(z>=altitude && map.SurfaceNormal[i].Z>.999f)continue;
            var ray=new Vector3(lampX-x,groundY-y-z,altitude-z);
            var physicalRay=calibration.Physical(ray);
            float d2=physicalRay.LengthSquared(),fall=1-d2/(radius*radius);
            if(fall<=0 || d2<.0001f)continue;
            var l=physicalRay/Sqrt(d2);
            var surface=map.SurfaceNormal[i];
            var normal=calibration.Normal(o.Normals?map.Normal[i]:surface);
            bool cliff=map.CliffFace(i);
            float nl=cliff?CliffIncidence(calibration.Normal(surface),normal,l):Max(0,Vector3.Dot(normal,l));
            // Move the receiver towards open space by half a depth texel.
            // Low grazing beams otherwise pick the floor itself.
            var contact=new Vector3(x+.5f,y+.5f+z,z);
            float bias=.12f+Sqrt(d2)/(maps?.Lantern?.W??192);
            contact+=calibration.Stored(calibration.Normal(surface)*bias);
            float visible=maps?.Lamp(contact)==true?0:1;
            if(!live)shadow[i]=Max(shadow[i],(1-visible)*fall);
            var m=map.Materials[i];
            float metal=m.Metal*o.Metal, rough=Math.Clamp(m.Rough+(m.Metal>.1f?o.Roughness:0),.06f,1);
            float energy=visible*(mounted?CaveLantern.Energy(d2,-ray):torch?TorchEnergy(d2):LanternEnergy(d2,fall));
            float spec=MetalSpecular(normal,l,calibration.Eye,metal,rough,nl);
            float halo=cliff?0:Max(0,1-((x-px)*(x-px)+(y-py)*(y-py))/(torch?145f:92f));
            halo*=visible;
            if(!torch)halo*=Max(0,1-Abs(Sqrt(d2)-Contact.StandOff)/12);
            float diffuse=((cliff?0:.10f)+nl*(.94f-.45f*metal))*energy;
            float shine=128*spec*energy+halo*halo*(torch?36:live?18:44);
            if(recording!=null)Remember(i);
            if(live)
            {
                if(patch!=null && y>=patch.Top && x>=patch.Left && x<patch.Right)
                    patch.Diffuse[(y-patch.Top)*(patch.Right-patch.Left)+x-patch.Left]=diffuse;
                light[i]+=tint*diffuse;
                bounce[i]+=tint*shine;
            }
            else
            {
                var rgb=map.Frame.Rgb;
                Vector3 color=new(rgb[i*3],rgb[i*3+1],rgb[i*3+2]);
                light[i]+=tint*(color*diffuse+new Vector3(shine));
            }
            if(o.Bounce&&metal>.15f&&nl>0&&energy>.01f)
            {
                Vector3 reflectedRay=2*nl*normal-l;
                Cast(x,y+(int)z,z,calibration.Stored(reflectedRay),tint*(370*nl*energy*metal*(1-.5f*rough)),rough,bounce,id,o.Shadows);
            }
        }
    }

    // The same model-local sources light the live image and the survey.
    // Keep their altitude and tint through visibility and moving shadows.
    void IlluminateFixtures(Options options,bool moving)
    {
        pulse=Array.Empty<PulsePixel>();
        foreach(var fire in map.Frame.World.FlamePositions(map.Terrain))
        {
            if(moving)fixtureShade??=new Vector3[w*h];
            Illuminate((int)fire.X,(int)(fire.Y-fire.Z),true,options,fixedLight,fixedBounce,fixedShade,moving,fire);
        }
        foreach(var lamp in map.FixedLights)
        {
            if(moving)fixtureShade??=new Vector3[w*h];
            var p=ArtCamera.Project(lamp.Point);
            Illuminate((int)p.X,(int)p.Y,true,options,fixedLight,fixedBounce,fixedShade,moving,
                lamp.Point,lamp.Ceiling?lamp.Color*panelGain:lamp.Color,lamp.Exclude,reach:(int)lamp.Reach);
        }
        bool portals=false;
        for(int id=0;id<map.Proxies.Length;id++)
        {
            var d=map.Proxies[id].Art.Design;
            if(d==Design.PortalFigure)portals=true;
            else if(ModelLights.Emits(d,d==Design.FurnitureTubeTV && map.Frame.World.ActiveScreens.Contains(id)))Fixture(id);
        }
        if(!portals)return;
        recording=new();
        try
        {
            for(int id=0;id<map.Proxies.Length;id++)
                if(map.Proxies[id].Art.Design==Design.PortalFigure)Fixture(id);
            pulse=recording.Select(entry=>new PulsePixel(entry.Key,entry.Value.Base,entry.Value.Shine,
                fixedLight[entry.Key]-entry.Value.Base,fixedBounce[entry.Key]-entry.Value.Shine)).ToArray();
        }
        finally {recording=null;}

        void Fixture(int id)
        {
            var proxy=map.Proxies[id];
            if(proxy.Mesh==null)return;
            float z=map.Support(proxy)+proxy.Lift;
            foreach(var lamp in ModelLights.Lamps(proxy.Art.Design))
            {
                if(lamp.NightOnly && options.Daylight>=1)continue;
                var pos=new Vector3(proxy.Art.X,proxy.Front+z,z)+lamp.Position;
                var pixel=ArtCamera.Project(pos);
                int x=(int)MathF.Floor(pixel.X),y=(int)MathF.Floor(pixel.Y);
                if(x<=-TorchReach || x>=w+TorchReach ||
                    pixel.Y>=h+TorchReach*calibration.ProjectedRadius || pos.Y<=-TorchReach)continue;
                if(moving)fixtureShade??=new Vector3[w*h];
                Illuminate(x,y,true,options,fixedLight,fixedBounce,fixedShade,moving,pos,lamp.Tint*(lamp.NightOnly?1-options.Daylight:1),
                    ModelLights.GlowingPost(proxy.Art.Design)?id:int.MinValue,proxy.Art.Design==Design.MapMarket?id:-1);
            }
        }
    }

    // A walking animal can cross a torch beam without moving the lantern.
    // Subtract only the occluded torch's own direct contribution. Overlapping
    // actors share a coverage mask instead of subtracting the light twice.
    void MovingShadows(View region,float power)
    {
        for(int y=region.Y;y<region.Y+region.Height;y++)
        {
            Array.Clear(fixedShade,y*w+region.X,region.Width);
            if(fixtureShade!=null)Array.Clear(fixtureShade,y*w+region.X,region.Width);
        }
        foreach(var t in torches)
        {
            int left=Math.Max(t.Left,region.X),right=Math.Min(t.Right,region.X+region.Width);
            int top=Math.Max(t.Top,region.Y),bottom=Math.Min(t.Bottom,region.Y+region.Height);
            if(left>=right||top>=bottom)continue;
            t.Shadows=map.World.Fixture(t.Source,t.EmittingPost,shadows.Moving);
            if(t.Shadows.Moving.Lantern==null)continue;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int i=y*w+x;
                float z=map.Height[i];
                if(t.Shadows.Moving.Lamp(new(x+.5f,y+.5f+z,z)))
                {
                    float amount=t.Diffuse[(y-t.Top)*(t.Right-t.Left)+x-t.Left];
                    fixedShade[i]+=amount;
                    if(fixtureShade!=null)fixtureShade[i]+=amount*(t.Pulsing?power:1)*t.Tint;
                }
            }
        }
    }

    // The worker prepares the stationary scene and a single light position.
    // Neither the old actor mask nor the previous pose enters those pixels.
    bool live;
    OrbitLight? sources;
    public void PrepareLive(LightWindow window)
    {
        window.Deferred=GpuComposite.Active;
        if(window.Deferred && window.View.Mode is DisplayMode.Lit or DisplayMode.Occlusion)
        {
            var view=window.View;
            window.Source=window.ResolveSource(map);
            window.Sources=sources??=new OrbitLight(map,default,default);
            window.PortalInView=sources.Pulsing;
            window.PortalPower=sources.Pulsing?ModelLights.PortalPower(window.Seconds):1;
            window.Ambient=window.Sky is Sky sun?sun.Ambient:
                Vector3.Lerp(new(.105f,.18f,.39f),Vector3.One,Options.Default.Daylight);
            window.WaveSeconds=window.Seconds;
            window.Water.Clear();
            if(map.Water!=null && !window.Fishing)
            for(int y=0;y<view.Height;y++)
            for(int x=0;x<view.Width;x++)
            {
                int i=(y+view.Y)*w+view.X+x;
                if(map.Water.ReceivesLight(i))
                    window.Water.Add((y*view.Width+x,map.Water.Prepare(i,window.Seconds,window.Sky,window.Ambient,
                        direct,fixedLight,reflected,fixedBounce,rings:window.Rings)));
            }
            if(window.Fishing)PrepareFishing(window);
            else MirrorBorder(window,view,window);
            _=map.World.Landscape.Value;
            return;
        }
        PrepareSoftware(window);
    }
    internal void PrepareSoftware(LightWindow window)
    {
        window.Deferred=false;
        var region=window.View;
        window.WaveSeconds=window.Seconds;
        window.Source=window.ResolveSource(map);
        if(region.Mode==DisplayMode.Mesh)_=Survey.Prepare(map);
        window.InspectingFish=region.Mode is (DisplayMode.SurfaceNormals or DisplayMode.Metalness or DisplayMode.Roughness) && map.Water is {Fish.Length:>0};
        if(region.Mode!=DisplayMode.Lit)return;
        var o=Options.Default;
        float gain=PanelGain(window.Sky);
        if(!live || panelGain!=gain)
        {
            panelGain=gain;
            live=true;
            previous=null; // Repaint even a stationary lamp after clearing its light buffers.
            torches.Clear();
            Array.Clear(direct);Array.Clear(reflected);
            Array.Clear(fixedLight);Array.Clear(fixedBounce);
            foreach(var t in map.Frame.Torches)
                Illuminate((int)t.X,(int)t.Y-TorchAltitude,true,o,fixedLight,fixedBounce,fixedShade,true,emitterTint:FireTint(t));
            IlluminateFixtures(o,true);
            IndexTorches();
        }
        window.PortalInView=pulse.Length!=0 && torches.Any(t=>t.Pulsing &&
            t.Right>region.X && t.Left<region.X+region.Width && t.Bottom>region.Y && t.Top<region.Y+region.Height);
        window.PortalPower=pulse.Length!=0?ModelLights.PortalPower(window.Seconds):1;
        if(pulse.Length!=0)SetPower(window.PortalPower);
        int x=region.LampX,y=region.LampY;
        if(window.RequestedLantern.HasValue)
        {
            var screen=ArtCamera.Project(window.Source);
            x=Math.Clamp((int)Floor(screen.X),0,w-1);
            y=Math.Clamp((int)Floor(screen.Y),0,h-1);
        }
        // A stationary cursor may switch between a passing sprite and
        // the surface behind it. Only reuse the exact same 3D emitter.
        window.Fixed=map.World.Fixed(window.Sky.GetValueOrDefault(),window.Lantern);
        var lamp=(x,y,window.Source,region.CursorGain);
        if(!region.CursorLight)ClearLamp();
        else if(previous==null || lamp!=lastLamp)
        {
            PrepareLamp(x,y,window.Source,o with {CursorGain=region.CursorGain},window.Fixed);
            lastLamp=lamp;
        }
        PrepareSurfaces(window,region,o);
        if(window.Fishing)PrepareFishing(window);
        else MirrorBorder(window,region,window);
    }

    // Leave native water, the cast and the bobber alone. Once the bobber
    // settles, transmit only the underwater layer outside the line's bounds.
    void PrepareFishing(LightWindow window)
    {
        if(window.Line is not MapWindow line || map.Water is not {Fish.Length:>0} water)return;
        var v=window.View;
        for(int y=v.Y;y<v.Y+v.Height;y++)
        for(int x=v.X;x<v.X+v.Width;x++)
        {
            if((uint)(x-line.X)<line.Width && (uint)(y-line.Y)<line.Height)continue;
            int i=y*w+x;
            if(water.Clearance(i)>0)
                window.Water.Add(((y-v.Y)*v.Width+x-v.X,new Reflections.Sample(i,Vector3.One,default,default,
                    default,0,0,0,0,Vector3.One)));
        }
    }

    // Only the single background worker writes the static lamp fields.
    // Between sky or viewpoint changes, sample waves at the already known
    // receiver indices. The presenter can still read and shade the old list.
    public void PrepareRipples(LightWindow shown,LightWindow spare,float seconds,CursorRipples.Field rings=default)
    {
        var view=shown.View;
        spare.Water.Clear();
        spare.WaveSeconds=seconds;
        spare.Rings=rings;
        if(shown.Fishing)
        {
            spare.Water.AddRange(shown.Water);
            return;
        }
        MirrorBorder(spare,view,shown);
        foreach(var sample in shown.Water)
        {
            int j=sample.Index;
            int i=(view.Y+j/view.Width)*w+view.X+j%view.Width;
            spare.Water.Add((j,map.Water!.Prepare(i,seconds,shown.Sky,shown.Ambient,
                direct,fixedLight,reflected,fixedBounce,rings:rings)));
        }
    }

    // Blur needs two neighbours and a wake can move the lookup another
    // three pixels. Sample this rim on the worker together with the view,
    // keeping it outside the visible receiver list and actor coverage.
    const int MirrorMargin=5;
    void MirrorBorder(LightWindow target,View view,LightWindow lighting)
    {
        target.Border.Clear();
        if(map.Water is not { } water || lighting.Water.Count==0)return;
        int first=lighting.Water[0].Index/view.Width,last=lighting.Water[^1].Index/view.Width;
        int left=Math.Max(-MirrorMargin,-view.X),right=Math.Min(view.Width+MirrorMargin,w-view.X);
        for(int y=Math.Max(first-MirrorMargin,-view.Y);y<=Math.Min(last+MirrorMargin,map.H-view.Y-1);y++)
        {
            if((uint)y>=view.Height)Read(left,right);
            else {Read(left,0);Read(view.Width,right);}

            void Read(int from,int to)
            {
                for(int x=from;x<to;x++)
                {
                    int i=(y+view.Y)*w+x+view.X;
                    if(water.Receiver(i))target.Border.Add(water.Prepare(i,target.WaveSeconds,lighting.Sky,
                        lighting.Ambient,direct,fixedLight,reflected,fixedBounce,rings:target.Rings));
                }
            }
        }
    }

    (int X,int Y,Vector3 Origin,float Gain) lastLamp;
    void ClearLamp()
    {
        if(previous is { } prior)
        {
            for(int row=prior.Top;row<prior.Bottom;row++)
            {
                Array.Clear(direct,row*w+prior.Left,prior.Width);
                Array.Clear(reflected,row*w+prior.Left,prior.Width);
            }
            previous=null;
        }
    }

    void PrepareLamp(int x,int y,Vector3 source,Options o,LightMaps fixedMaps)
    {
        ClearLamp();
        int left=Math.Max(0,x-242);
        int sourceRow=(int)Ceiling(source.Y);
        int upper=calibration.Calibrated?(int)Floor(source.Y-source.Z-133*calibration.ProjectedRadius)-2:sourceRow-230;
        previous=(left,Math.Min(w,x+243)-left,Math.Max(0,Math.Min(y-216,upper)),Math.Min(h,sourceRow+232));
        Illuminate(x,y,false,o,direct,reflected,shade,true,source,maps:fixedMaps);
    }

    void PrepareSurfaces(LightWindow window,View region,Options o)
    {
        Vector3 ambient=Vector3.Lerp(new(.105f,.18f,.39f),Vector3.One,o.Daylight);
        Vector3 sky=new Vector3(4,8,26)*(1-o.Daylight);
        if(window.Sky is Sky day)
        {
            ambient=day.Ambient;
            sky=day.Horizon*.022f+new Vector3(10,13,17)*day.Night;

        }
        window.Ambient=ambient;
        window.Water.Clear();
        int j=0;
        for(int row=region.Y;row<region.Y+region.Height;row++)
        for(int col=region.X;col<region.X+region.Width;col++,j++)
        {
            int i=row*w+col;
            var factor=ambient+fixedLight[i]+direct[i];
            var glow=sky+fixedBounce[i]+reflected[i];
            float exposure=1;
            if(window.Sky is Sky daylight)
            {
                glow+=(direct[i]+fixedLight[i])*daylight.Night*24;
                if(daylight.Beam!=Vector3.Zero)
                {
                    float z=map.Height[i];
                    exposure=window.Fixed.Visibility(new(col+.5f,row+.5f+z,z),
                        calibration.Normal(map.SurfaceNormal[i]),daylight.Direction);
                    factor+=daylight.Beam*(SunIncidence(i,daylight.Direction)*exposure);
                }
            }
            if(!window.Fishing && map.Water?.ReceivesLight(i)==true)
                window.Water.Add((j,map.Water.Prepare(i,window.Seconds,window.Sky,ambient,direct,fixedLight,reflected,fixedBounce,rings:window.Rings)));
            else Encode(factor,glow,false,out window.BaseScale[j],out window.BaseEmit[j]);
            window.Exposure[j]=exposure;
            window.Factor[j]=factor;
            window.Glow[j]=glow;
            window.Lamp[j]=direct[i].X;
            window.LampSpecular[j]=reflected[i].X;
        }
    }

    public void RenderLive(LightWindow window)
    {
        PrepareSoftware(window);
        ComposeLive(window,window.Actors);
    }

    // Current poses are resolved on the render thread, independently
    // of the immutable scene the worker used for the static light maps.
    public void ComposeLive(LightWindow window,Cutout[] current,Action? lens=null,FruitLight? fruit=null)
    {
        var region=window.View;
        window.Actors=current;
        window.Fruit=fruit;
        if(region.Mode==DisplayMode.Mesh)
        {
            // Use the same triangles as orbit, without entering the inspector.
            // Composite applies the remaining viewport offset and game zoom.
            var origin=new Vector2(region.X,region.Y);
            // Keep the depth origin fixed when the game pans across a face.
            var crop=OrbitLens.FromGame(region.Width,region.Height,origin,Vector3.Zero);
            int size=region.Width*region.Height;
            if(meshDepth?.Length!=size)meshDepth=new float[size];
            var camera=new Survey(w,h,new Orbit(0,calibration.Pitch),false,window.Emit,meshDepth,
                crop,Survey.Prepare(map),paint:false,calibration:calibration,channel:DisplayMode.Mesh)
                { Rings=window.Rings,AnimationTime=window.Seconds };
            camera.Draw(map,current);
            return;
        }
        if(region.Mode!=DisplayMode.Lit)
        {
            coverage.Build(region,current);
            int k=0;
            for(int row=region.Y;row<region.Y+region.Height;row++)
            for(int col=region.X;col<region.X+region.Width;col++)
            {
                int i=row*w+col;
                int owner=coverage.Owners[k];
                window.Emit[k++]=Pack(owner<0?Scene.ReviewActor(current[-1-owner],col,row,region.Mode,calibration):
                    map.Review(i,region.Mode),255);
            }
            if(region.Mode is DisplayMode.SurfaceNormals or DisplayMode.Metalness or DisplayMode.Roughness)
                submerged.OverlayInspection(map,region,window.WaveSeconds,window.Emit,coverage.Owners);
            // Indicators are overlays. They cast no shadows and never
            // displace the surface underneath the machine's output.
            foreach(var panel in map.Signs)
            foreach(var (l,r,z) in panel.Rows())
            {
                int y=panel.Y-z-1;
                if((uint)(y-region.Y)>=region.Height)continue;
                for(int x=Math.Max(l,region.X);x<Math.Min(r,region.X+region.Width);x++)
                {
                    var ink=panel.Pixel(x,y);
                    var color=region.Mode switch {
                        DisplayMode.SurfaceNormals=>Scene.EncodeNormal(Vector3.UnitY),
                        DisplayMode.Metalness or DisplayMode.Roughness=>
                            ReviewLayers.MaterialColor(Scene.ReviewMaterial(Kind.Decor,ink),region.Mode),
                        _=>OrbitArt.Tint(ink,Vector3.UnitY)
                    };
                    window.Emit[(y-region.Y)*region.Width+x-region.X]=Pack(color,255);
                }
            }
            return;
        }
        shadows=new(window.Fixed,map.World.Moving(window.Sky.GetValueOrDefault(),window.Lantern,current));
        window.Patch.Begin(region,current);
        fruitShadows=fruit is { } pickup?map.World.Fixture(pickup.Position,int.MinValue,shadows.Moving):default;
        bool crowded=parallel && current.Length>=32 && region.Width*region.Height>=32768;
        void PrepareActors(){coverage.Build(region,current);PrepareMirrors(window,current);}
        void PrepareFixtures()=>MovingShadows(region,window.PortalPower);
        if(crowded && torches.Count>0)Parallel.Invoke(workers,PrepareFixtures,PrepareActors);
        else {PrepareFixtures();PrepareActors();}
        if(crowded)
            ComposeBands(window,current,lens);
        else ComposeRows(window,current,region.Y,region.Y+region.Height);
        window.Patch.Resolve(window);
    }

    readonly FishLayer submerged=new();
    readonly ReflectionImage reflections=new();
    void PrepareMirrors(LightWindow window,Cutout[] current,bool shadowsEnabled=true,bool detail=true)
    {
        if(window.Water.Count==0)return;
        submerged.Render(map,window.View,new(0,1,1),window.WaveSeconds,window.Sky??Sky.Interior,window.Lantern,shadowsEnabled,detail,window.View.CursorGain);
        if(window.Fishing)return;
        if(!PoseSnapshot.Same(mirroredPose,current))
        {
            map.Water!.UpdateActors(current,mirrors);
            PoseSnapshot.Store(ref mirroredPose,current);
        }
        int width=window.View.Width;
        var surfaces=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(window.Water);
        reflections.Begin(width,surfaces[0].Index/width,surfaces[^1].Index/width+1,window.Border.Count>0?MirrorMargin:0);
        foreach(ref readonly var surface in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(window.Border))
            reflections.SetBorder(surface.Mirror%w-window.View.X,surface.Mirror/w-window.View.Y,
                surface.Resolve(mirrors,map.Water!.Clearance(surface.Mirror)));
        foreach(ref readonly var sample in surfaces)
        {
            ref readonly var surface=ref sample.Surface;
            if(surface.Mirror>=0)
                reflections.Set(sample.Index,surface.Resolve(mirrors,map.Water!.Clearance(surface.Mirror)));
        }
        reflections.BlurRows();
    }

    // The dry part of the painted foam and the native fishing line stay
    // outside the filter, including when a different view used it last.
    MirrorRay ReflectionAt(int index,in Reflections.Sample surface,bool fishing)
        =>fishing || surface.Mirror<0?surface.Resolve(null,0):reflections.At(index,Reflections.ReflectionShift(surface.Bend));

    const int BandRows=8;
    // Split each row group in two on crowded maps when enough cores
    // are available. The cache lanes stay disjoint in both modes.
    static readonly int crowdLanes=Environment.ProcessorCount>=8?8:4;
    static readonly ParallelOptions crowdWorkers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-2,1,crowdLanes)};
    readonly bool parallel;
    static readonly ParallelOptions lensWorkers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-2,1,crowdLanes+1)};
    static readonly ParallelOptions workers=new(){MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount-2,1,4)};

    // Freeze coverage, reflections, light sources and all shadow masks before
    // distributing interleaved rows. Each job writes disjoint pixels (including
    // PixelPatch.Remember). All work joins before color upload.
    void ComposeBands(LightWindow window,Cutout[] current,Action? lens)
    {
        var view=window.View;
        int end=view.Y+view.Height;
        // Lens geometry consumes depth alone. Its CPU work can run
        // alongside the color bands and joins before the upload.
        int lanes=current.Length>=128?crowdLanes:4;
        Parallel.For(0,lens==null?lanes:lanes+1,lens==null?crowdWorkers:lensWorkers,lane=>{
            if(lane==lanes){lens!();return;}
            for(int top=view.Y/BandRows*BandRows+lane*BandRows;top<end;top+=lanes*BandRows)
                ComposeRows(window,current,Math.Max(top,view.Y),Math.Min(top+BandRows,end));
        });
    }

    void ComposeRows(LightWindow window,Cutout[] current,int top,int end)
    {
        var o=Options.Default;
        var region=window.View;
        var source=window.Source;
        var sky=window.Sky.GetValueOrDefault();
        bool casts=sky.Beam!=Vector3.Zero;
        var tint=new Vector3(1,.74f,.43f);
        var torchTint=new Vector3(1,.57f,.24f);
        Vector3 ambient=window.Ambient;
        int j=(top-region.Y)*region.Width;
        var water=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(window.Water);
        int sample=0,hi=water.Length;
        while(sample<hi)
        {
            int mid=(sample+hi)/2;
            if(water[mid].Index<j)sample=mid+1;
            else hi=mid;
        }
        var pickup=window.Fruit.GetValueOrDefault();
        float reach=FruitLight.Radius;
        var center=ArtCamera.Project(pickup.Position);
        float vertical=reach*calibration.ProjectedRadius;
        int nextWater=sample<water.Length?water[sample].Index:int.MaxValue;
        for(int row=top;row<end;row++)
        for(int col=region.X;col<region.X+region.Width;col++,j++)
        {
            int i=row*w+col;
            int owner=coverage.Owners[j];
            bool receiver=j==nextWater;
            float exposure=window.Exposure[j];
            bool lampBlocked=false;
            if((owner==0 || owner==window.Patch.Owner) && current.Length!=0)
            {
                float z=map.Height[i];
                var point=new Vector3(col+.5f,row+.5f+z,z);
                if(casts && exposure>0)
                    exposure=Min(exposure,shadows.Moving.Visibility(point,calibration.Normal(map.SurfaceNormal[i]),sky.Direction));
                lampBlocked=(window.Lamp[j]>0 || window.LampSpecular[j]>0) && shadows.Moving.Lamp(point);
            }
            bool nearFruit=window.Fruit.HasValue && Abs(col+.5f-center.X)<reach && Abs(row+.5f-center.Y)<vertical;
            float through=receiver?0:coverage.Through(i);
            if(through==0 && !nearFruit && owner==0 && !receiver && !lampBlocked && exposure==window.Exposure[j] && fixedShade[i]==0)
            {
                // Restore the exact stationary texel, even if a silhouette
                // or moving shadow occupied it on the previous draw.
                window.Scale[j]=window.BaseScale[j];
                window.Emit[j]=window.BaseEmit[j];
                continue;
            }
            Vector3 factor,glow;
            // The sub-texel repair needs the lit background at the farmer.
            // Other visible sprites fully overwrite both light passes.
            if(owner==0 || owner==window.Patch.Owner)
            {
                factor=window.Factor[j];
                glow=window.Glow[j];
                if(exposure<window.Exposure[j])
                    factor-=sky.Beam*(SunIncidence(i,sky.Direction)*(window.Exposure[j]-exposure));
                if(lampBlocked)
                {
                    factor-=tint*window.Lamp[j];
                    glow-=tint*(window.LampSpecular[j]+window.Lamp[j]*sky.Night*24);
                }
                if(receiver)
                {
                    ref readonly var surface=ref water[sample].Surface;
                    var illumination=factor;
                    var bed=surface.Apply(ReflectionAt(j,surface,window.Fishing),exposure,ref factor,ref glow,submerged,i);
                    glow+=bed*illumination;
                }
                if(fixedShade[i]>0)
                {
                    factor-=fixtureShade==null?torchTint*fixedShade[i]:fixtureShade[i];
                    factor=Vector3.Max(receiver?Vector3.Zero:ambient,factor);
                }
                if(through>0)
                {
                    float ground=coverage.CameraHeight(i);
                    var behind=new Vector3(col+.5f,row+.5f+ground,ground);
                    float lit=casts?shadows.Visibility(behind,Vector3.UnitZ,sky.Direction,calibration,body:false):1;
                    var light=ambient+sky.DiffuseSky+sky.Beam*(lit*Max(0,sky.Direction.Z));
                    factor=Vector3.Lerp(factor,light,through);
                    glow*=1-through;
                }
            }
            else factor=glow=default;
            if(receiver)
            {
                sample++;
                nextWater=sample<water.Length?water[sample].Index:int.MaxValue;
            }
            if(owner<0)
            {
                float z=coverage.Heights[j];
                var shape=current[-1-owner];
                var point=new Vector3(col+.5f,row+.5f+z,z)+shape.BodyOffset;
                if(owner==window.Patch.Owner)
                {
                    Encode(factor,glow,false,out uint baseScale,out uint baseEmit);
                    window.Patch.Remember(col-region.X,row-region.Y,baseScale,baseEmit);
                }
                // Never apply reflected floor highlights or an old shadow to clothing.
                var ray=source-point;
                var physicalRay=calibration.Physical(ray);
                float d2=physicalRay.LengthSquared();
                var face=shape.LocalNormal(col,row);
                var normal=calibration.Normal(o.Normals?shape.ShadingNormal(col,row,calibration,face):face);
                bool handle=shape.Prop?.MetalAt(col-shape.Left,shape.Y-row)==true;
                factor=ambient;
                // Painted clothing and outlines use multiplication only.
                // A fitted metal handle also responds to the lantern.
                glow=Vector3.Zero;
                if(region.CursorLight && d2<133*133)
                {
                    float fall=1-d2/(133*133);
                    float nl=Max(0,Vector3.Dot(normal,physicalRay)/Sqrt(Max(.001f,d2)));
                    float energy=region.CursorGain*LanternEnergy(d2,fall);
                    float light=(.14f+.92f*nl)*energy;
                    if(light>0 && !shadows.Lamp(point))
                    {
                        factor+=tint*light;
                        if(handle && nl>0)
                        {
                            float spec=MetalSpecular(normal,physicalRay/Sqrt(Max(.001f,d2)),calibration.Eye,
                                .86f*o.Metal,.24f+o.Roughness,nl);
                            glow=tint*(128*spec*energy);
                        }
                    }
                }
                if(casts)
                {
                    float nl=Vector3.Dot(normal,sky.Direction);
                    if(nl>0)factor+=sky.Beam*(nl*shadows.Visibility(point,calibration.Normal(face),sky.Direction,calibration,body:true));
                }
                if(nearby.Length!=0)
                foreach(var t in nearby[row/LightCell*tileStride+col/LightCell])
                {
                    if(col<t.Left || col>=t.Right || row<t.Top || row>=t.Bottom)continue;
                    var tr=t.Source-point;
                    var physicalTorch=calibration.Physical(tr);
                    float d=physicalTorch.LengthSquared();
                    bool socket=CaveLantern.Owns(t.EmittingPost);
                    if(!socket && d>=TorchReach*TorchReach)continue;
                    float facing=Max(0,Vector3.Dot(normal,physicalTorch)/Sqrt(Max(.001f,d)));
                    float power=(.14f+.92f*facing)*(socket?CaveLantern.Energy(d,-tr):TorchEnergy(d));
                    if(power>0 && !t.Shadows.Lamp(point))
                        factor+=t.Tint*((t.Pulsing?window.PortalPower:1)*power);
                }
            }
            if(nearFruit)
            {
                float z=owner<0?coverage.Heights[j]:map.Height[i];
                var actor=owner<0?current[-1-owner]:null;
                var point=new Vector3(col+.5f,row+.5f+z,z)+(actor?.BodyOffset??default);
                var ray=pickup.Position-point;
                var physical=calibration.Physical(ray);
                float d2=physical.LengthSquared(),fall=1-d2/(reach*reach);
                if(fall>0)
                {
                    var face=actor?.LocalNormal(col,row)??map.Normal[i];
                    var normal=calibration.Normal(o.Normals && actor!=null?actor.ShadingNormal(col,row,calibration,face):face);
                    float nl=Max(0,Vector3.Dot(normal,physical)/Sqrt(Max(.01f,d2)));
                    if(!fruitShadows.Lamp(point))
                    {
                        var pulse=pickup.Color*(fall*fall*(.28f+nl)/(1+d2/520));
                        factor+=pulse;
                        glow+=pulse*44;
                    }
                }
            }
            Encode(factor,glow,owner<0,out window.Scale[j],out window.Emit[j]);
        }
    }
    // Lower the hot spot and flatten the shoulder within the same bounded
    // shadow footprint. Static receivers and moving bodies use one curve.
    internal static float LanternEnergy(float d2,float fall)=>1.82f*fall*Sqrt(Max(0,fall))/(1+d2/3800);

    internal static float MetalSpecular(Vector3 normal,Vector3 light,Vector3 eye,float metal,float rough,float incidence)
    {
        var half=light+eye;
        float nh=Max(0,Vector3.Dot(normal,half)/Sqrt(Max(.001f,half.LengthSquared())));
        rough=Math.Clamp(rough,.06f,1);
        float alpha=rough*rough, a2=alpha*alpha+.006f;
        float den=1+(a2-1)*nh*nh;
        return Min(5,a2/(den*den)*(.017f+.69f*metal)*incidence);
    }

    internal static void Encode(Vector3 factor,Vector3 glow,bool actorPixel,out uint scale,out uint emit)
    {
        // Store the complement of the common gain. With inverse source
        // alpha and tint t, the gain is (1-t) + t*(common + extra).
        // Complement after packing to retain the full-strength quantization.
        float common=Min(1,Min(factor.X,Min(factor.Y,factor.Z)));
        var extra=factor-new Vector3(common);
        var bloom=actorPixel?Vector3.Zero:Vector3.Max(Vector3.Zero,extra-Vector3.One)*80;
        scale=Pack(extra*255,common*255)^0xff000000u;
        emit=Pack(glow+bloom,255);
    }
    (int Left,int Width,int Top,int Bottom)? previous;
    static uint Pack(Vector3 v,float a)=>
        (uint)Min(255,v.X)|((uint)Min(255,v.Y)<<8)|((uint)Min(255,v.Z)<<16)|((uint)a<<24);

    public void Render(uint[] pixels, int px,int py,Layer layer,Options o,Sky? outdoor=null,float seconds=0)
    {
        if(live){cache=null;live=false;previous=null;mirroredPose=null;mirrors.Clear();}
        if(pixels.Length!=w*h)throw new ArgumentException("Unexpected output dimensions.");
        if(layer==Layer.Compare){ArtCamera.Compare(map,pixels);return;}
        if(layer==Layer.Height){TerrainOverlay.DrawHeight(map,pixels,visibleSurfaces:true);return;}
        bool lit=layer is Layer.Lit or Layer.Shadows or Layer.Bounce;
        var fixedMaps=lit && o.Shadows?map.World.Fixed(outdoor.GetValueOrDefault(),map.Pick(px,py).Light):null;
        if(lit){
            float gain=PanelGain(outdoor);
            if(cache!=o || panelGain!=gain){
                panelGain=gain;
                Array.Clear(fixedLight);Array.Clear(fixedBounce);Array.Clear(fixedShade);
                if(o.Torches)foreach(var t in map.Frame.Torches)
                    Illuminate((int)t.X,(int)t.Y-TorchAltitude,true,o,fixedLight,fixedBounce,fixedShade,emitterTint:FireTint(t));
                pulse=Array.Empty<PulsePixel>();
                if(o.Torches)IlluminateFixtures(o,false);
                cache=o;
            }
            if(pulse.Length!=0)SetPower(ModelLights.PortalPower(seconds));
            Array.Clear(direct);Array.Clear(reflected);Array.Clear(shade);
            Illuminate(px,py,false,o,direct,reflected,shade,maps:fixedMaps);
            submerged.Render(map,null,new(0,1,1),seconds,outdoor??Sky.Interior,map.Pick(px,py).Light,o.Shadows,o.Normals,o.CursorGain);
        }
        var rgb=map.Frame.Rgb;
        Vector3 ambient=Vector3.Lerp(new(.105f,.18f,.39f),Vector3.One,o.Daylight);
        Vector3 sky=new Vector3(4,8,26)*(1-o.Daylight);
        if(layer==Layer.Lit && outdoor is Sky skyLight)
        {
            ambient=skyLight.Ambient;
            sky=skyLight.Horizon*.022f;
        }
        Reflections.Sample Surface(int index)=>map.Water!.Prepare(index,seconds,outdoor,ambient,
            direct,fixedLight,reflected,fixedBounce,snapshot:true);
        if(layer==Layer.Lit && map.Water is { } water && map.Terrain!.WaterPixels is {Count:>0} pool)
        {
            reflections.Begin(w,pool[0]/w,pool[^1]/w+1);
            foreach(int index in pool)
                if(water.Receiver(index))
                    reflections.Set(index,Surface(index).Resolve(null,water.Clearance(index)));
            reflections.BlurRows();
        }
        for(int i=0;i<pixels.Length;i++){
            Vector3 baseColor=new(rgb[i*3],rgb[i*3+1],rgb[i*3+2]);
            var m=map.Materials[i];
            Vector3 color=layer switch {
                Layer.Original => baseColor,
                Layer.Normals => Scene.EncodeNormal(calibration.Normal(map.Normal[i])),
                Layer.Geometry=>map.Review(i,DisplayMode.Geometry),
                Layer.SurfaceNormals=>map.Review(i,DisplayMode.SurfaceNormals),
                Layer.Metalness => new(255*m.Metal*o.Metal),
                Layer.Roughness => new(255*Sat(m.Rough+(m.Metal>.1f?o.Roughness:0))),
                Layer.Shadows => Vector3.Lerp(new(231,205,165),new(28,26,55),Max(fixedShade[i],shade[i])),
                Layer.Bounce => baseColor*.095f+(fixedBounce[i]+reflected[i])*2,
                _ => baseColor*ambient+sky+direct[i]+fixedLight[i]+(reflected[i]+fixedBounce[i])*(baseColor/240+new Vector3(.4f))
            };
            if(layer==Layer.Lit && map.Terrain!=null)
            {
                float exposure=1;
                if(outdoor is Sky day)
                {
                    float z=map.Height[i];
                    exposure=fixedMaps?.Visibility(new(i%w+.5f,i/w+.5f+z,z),
                        calibration.Normal(map.SurfaceNormal[i]),day.Direction)??1;
                    color+=baseColor*day.Beam*(SunIncidence(i,day.Direction)*exposure);
                }
                if(map.Water?.ReceivesLight(i)==true)
                {
                    var added=Vector3.Zero;
                    var surface=Surface(i);
                    var illumination=color/Vector3.Max(baseColor,new Vector3(24));
                    var bed=surface.Apply(ReflectionAt(i,surface,false),exposure,ref color,ref added,submerged,i);
                    color+=added+illumination*bed;
                }
            }
            pixels[i]=0xff000000u | (uint)Min(255,color.X) | ((uint)Min(255,color.Y)<<8) | ((uint)Min(255,color.Z)<<16);
        }
        if(layer is Layer.SurfaceNormals or Layer.Normals or Layer.Metalness or Layer.Roughness)
            submerged.OverlayInspection(map,new(0,0,w,h,px,py,InspectorLayers.Channel(layer)),seconds,pixels);
    }
}

internal readonly record struct View(int X,int Y,int Width,int Height,int LampX,int LampY,DisplayMode Mode=DisplayMode.Lit,float CursorGain=1)
{
    internal bool CursorLight=>CursorGain>0;
}

internal enum LightUpdate { None, Ripples, Full }

internal sealed class LightWindow
{
    internal bool Deferred;
    internal OrbitLight? Sources;
    internal LightMaps Fixed=LightMaps.Empty;
    public View View;
    internal FruitLight? Fruit;
    internal Vector3? RequestedLantern;
    internal Vector3? Lantern=>View.CursorLight?Source:null;
    internal Vector3 ResolveSource(Scene scene)=>View.CursorLight?
        RequestedLantern??scene.Pick(View.LampX,View.LampY,Actors).Light:
        new Vector3(View.X+View.Width*.5f,View.Y+View.Height*.5f,0);
    internal CursorRipples.Field Rings;
    public float Seconds,WaveSeconds;
    internal bool PortalInView,InspectingFish;
    internal float PortalPower=1;
    public LightUpdate Next(Scene scene,View next,float seconds,bool fishing,Cutout[] actors,Vector3? lantern=null)
    {
        // The GPU cursor is a uniform. Its motion never dirties a view
        // or forces the water worker to rebuild a stationary window.
        if(!next.CursorLight || Deferred && View.Mode is DisplayMode.Lit or DisplayMode.Occlusion)
            next=next with {LampX=View.LampX,LampY=View.LampY};
        if(View!=next || Fishing!=fishing)return LightUpdate.Full;
        if(next.Mode is DisplayMode.SurfaceNormals or DisplayMode.Metalness or DisplayMode.Roughness)
        {
            bool swimming=scene.Water is {Fish.Length:>0};
            if(swimming!=InspectingFish || swimming && (seconds-Seconds>=.05f || seconds<Seconds))
                return LightUpdate.Full;
        }
        if(next.Mode!=DisplayMode.Lit)return LightUpdate.None;
        if(scene.Frame.World.Fall is { } fall && Water.Count==0 &&
            fall.Phase(seconds)!=fall.Phase(WaveSeconds))return LightUpdate.Full;
        if(seconds-Seconds>=(PortalInView ? .05f : .25f) || seconds<Seconds ||
            next.CursorLight && !Deferred && (lantern??scene.Pick(next.LampX,next.LampY,actors).Light)!=Source)return LightUpdate.Full;
        return Water.Count>0 && seconds-WaveSeconds>=(Rings.Active ? .016f : .05f)?LightUpdate.Ripples:LightUpdate.None;
    }

    public void PresentRipples(LightWindow spare)
    {
        (Water,spare.Water)=(spare.Water,Water);
        (Border,spare.Border)=(spare.Border,Border);
        WaveSeconds=spare.WaveSeconds;
        Rings=spare.Rings;
    }

    public Sky? Sky {get;set;}
    public bool Fishing {get;set;}
    internal MapWindow? Line;
    public Cutout[] Actors=Array.Empty<Cutout>();
    public readonly uint[] Scale,Emit,BaseScale,BaseEmit;
    public readonly PixelPatch Patch=new();
    public readonly Vector3[] Factor,Glow;
    public readonly float[] Lamp,LampSpecular,Exposure;
    internal List<Reflections.Sample> Border {get;private set;}=new();
    public List<(int Index,Reflections.Sample Surface)> Water {get;private set;}=new();
    public Vector3 Source,Ambient;
    public LightWindow(int width,int height)
    {
        Scale=new uint[width*height];
        Emit=new uint[Scale.Length];
        BaseScale=new uint[Scale.Length];BaseEmit=new uint[Scale.Length];
        Factor=new Vector3[Scale.Length];Glow=new Vector3[Scale.Length];Lamp=new float[Scale.Length];
        LampSpecular=new float[Scale.Length];
        Exposure=new float[Scale.Length];
    }
}
