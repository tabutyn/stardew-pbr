using System.Numerics;

namespace StardewPBR;

internal enum RenderFeature { Aperture, Geometry, SoftShadows, Fish }

// Publish one immutable snapshot to the game and its render workers.
// Persist preferences only. Disabling geometry temporarily masks effects that require 3D.
internal sealed record RenderSettings
{
    internal static volatile RenderSettings Current=new();
    public bool Enabled {get;init;}=true;
    public bool OrbEnabled {get;init;}=true;
    readonly int orbSize=100,orbBrightness=100;
    public int OrbSizePercent {get=>orbSize;init=>orbSize=Math.Clamp(value,50,200);}
    public int OrbBrightnessPercent {get=>orbBrightness;init=>orbBrightness=Math.Clamp(value,0,200);}
    internal float OrbScale=>OrbSizePercent*.01f;
    internal float OrbPower(Sky sky)
    {
        bool muted=!OrbEnabled || (Lab.Enabled && !StudyLamp && sky.WindowStudy);
        // Keep a pilot light after dusk. Caves have no outdoor cycle.
        float gain=LanternMotion.Gain(muted,sky.Underground);
        // Orbit compares lighting options for equality. Ignore sub-byte
        // clock drift so a stationary camera can reuse a settled frame.
        float scale=sky.Underground?1:.32f+.88f*MathF.Round(sky.OrbDaylight*256)/256;
        return gain*scale*(OrbBrightnessPercent*.01f);
    }
    readonly int leveling=85,limit=20;
    public int LevelingPercent {get=>leveling;init=>leveling=Math.Clamp(value,0,100);}
    // Tenths of a photographic stop, equally bounded in both directions.
    public int LevelLimit {get=>limit;init=>limit=Math.Clamp(value,0,20);}
    internal bool LevelView=>Enabled && LevelingPercent>0 && LevelLimit>0;
    public bool ApertureCamera {get;init;}=true;
    public bool Geometry3D {get;init;}=true;
    public bool SoftShadows {get;init;}=true;
    public bool NormalMaps {get;init;}=true;
    public bool CastShadows {get;init;}=true;
    public bool Fixtures {get;init;}=true;
    internal Options Lighting=>Options.Default with {Torches=Fixtures,Shadows=CastShadows,Normals=NormalMaps};
    public bool VisibleFish {get;init;}=true;

    // Session-only lighting preview. Never change clock, schedules or save data.
    internal const int Dawn=360,LastTime=26*60,TimeStep=10;
    internal int? PreviewMinutes {get;init;}
    internal const double SweepSeconds=12, TravelSeconds=1.15;
    internal readonly record struct Travel(int From,double Start,double Duration);
    internal Travel? Transition {get;init;}
    internal double? SweepStart {get;init;}
    internal bool Sweeping=>Geometry3D && SweepStart.HasValue;

    // Sample the same triangle wave on the game thread for the menu and
    // each renderer. Skip missed poses instead of queuing shadow passes.
    internal int? TimeAt(double seconds)
    {
        if(!Geometry3D)return null;
        if(Transition is { } motion && PreviewMinutes is int to)
        {
            double t=Math.Clamp((seconds-motion.Start)/motion.Duration,0,1);
            t=t*t*(3-2*t);
            return motion.From+(int)Math.Round((to-motion.From)*t);
        }
        if(SweepStart is not double start)return PreviewMinutes;
        double phase=Math.Max(0,seconds-start)%(2*SweepSeconds)/SweepSeconds;
        // Sample the nearest in-game minute at presentation cadence.
        return Dawn+(int)Math.Round((1-Math.Abs(1-phase))*(LastTime-Dawn));
    }
    internal RenderSettings ToggleSweep(double seconds)=>!Geometry3D?this:
        Sweeping?this with {Transition=null,SweepStart=null,PreviewMinutes=TimeAt(seconds)}:
            this with {Transition=null,SweepStart=seconds,PreviewMinutes=null};

    static readonly int[] reviewStops={360,540,720,960,1170,1320};
    static readonly int[] windowStops={360,540,720,960,1020,1080,1170,1320};
    internal RenderSettings ReviewStep(double seconds,bool earlier,bool fine,int live=540,bool indoor=false)
    {
        if(!Geometry3D)return this;
        // A second tap advances the destination even if the previous animation
        // is still in flight. Always start at the currently visible time.
        int from=TimeAt(seconds)??live;
        int now=PreviewMinutes??from;
        var stops=indoor?windowStops:reviewStops;
        int next=fine?now+(earlier?-TimeStep:TimeStep):
            earlier?stops.LastOrDefault(t=>t<now,stops[^1]):stops.FirstOrDefault(t=>t>now,stops[0]);
        var result=WithTime(next);
        int to=result.PreviewMinutes!.Value;
        // The clock stops at 2 AM. Wrapping overnight must never rewind
        // through a full sunny day or briefly relight a dark room.
        if(from==to || (earlier?to>now:to<now))return result;
        return result with {Transition=new(from,seconds,fine?.22:TravelSeconds)};
    }
    internal RenderSettings WithTime(int? minutes)
    {
        // A new day clears even a preview hidden by disabling 3D.
        if(!Geometry3D && minutes.HasValue)return this;
        int? time=minutes is int m?(Math.Clamp(m,Dawn,LastTime)+TimeStep/2)/TimeStep*TimeStep:null;
        return SweepStart==null && Transition==null && PreviewMinutes==time?this:this with {PreviewMinutes=time,SweepStart=null,Transition=null};
    }
    // Stardew keeps hours 24 through 26 for the late-night dial and AM label.
    internal static int HudTime(int minutes)=>minutes/60*100+minutes%60;
    internal static string Clock(int minutes)
    {
        int hour=minutes/60%24;
        return $"{(hour+11)%12+1}:{minutes%60:00} {(hour<12?"AM":"PM")}";
    }

    // A display gain for the single bounce. Never feed this into a light
    // or cache, or persist a diagnostic exaggeration in the save.
    internal AreaLight Lab {get;init;}=new();
    internal bool StudyLamp {get;init;}=true;
    internal bool StudyCeiling {get;init;}=true;
    internal const int MaxIndirect=1200,IndirectStep=25;
    readonly int indirect=100;
    internal int IndirectPercent {get=>indirect;init=>indirect=Math.Clamp(value,0,MaxIndirect);}
    internal string IndirectLabel=>$"{IndirectPercent/100f:0.##}x";
    internal RenderSettings AdjustIndirect(int value)
    {
        value=Math.Clamp(value,0,MaxIndirect);
        value=(value+IndirectStep/2)/IndirectStep*IndirectStep;
        return !Geometry3D || IndirectPercent==value?this:this with {IndirectPercent=value};
    }

    internal const int MaxOcclusion=600,OcclusionStep=25;
    readonly int occlusion=200;
    public int AmbientOcclusionPercent
    {
        get=>occlusion;
        init=>occlusion=Math.Clamp(value,0,MaxOcclusion);
    }
    internal int Occlusion=>Geometry3D?AmbientOcclusionPercent:0;

    internal RenderSettings AdjustOcclusion(int value)
    {
        value=Math.Clamp(value,0,MaxOcclusion);
        value=(value+OcclusionStep/2)/OcclusionStep*OcclusionStep;
        return !Geometry3D || AmbientOcclusionPercent==value?this:this with {AmbientOcclusionPercent=value};
    }

    internal bool Available(RenderFeature feature)=>Geometry3D ||
        feature is not (RenderFeature.SoftShadows or RenderFeature.Fish);
    internal bool On(RenderFeature feature)=>feature switch {
        RenderFeature.Aperture=>ApertureCamera,
        RenderFeature.Geometry=>Geometry3D,
        RenderFeature.SoftShadows=>Geometry3D && SoftShadows,
        RenderFeature.Fish=>Geometry3D && VisibleFish,
        _=>throw new ArgumentOutOfRangeException(nameof(feature))};

    internal RenderSettings Set(RenderFeature feature,bool value)
    {
        if(!Available(feature) || On(feature)==value)return this;
        return feature switch {
            RenderFeature.Aperture=>this with {ApertureCamera=value},
            RenderFeature.Geometry=>this with {Geometry3D=value},
            RenderFeature.SoftShadows=>this with {SoftShadows=value},
            RenderFeature.Fish=>this with {VisibleFish=value},
            _=>throw new ArgumentOutOfRangeException(nameof(feature))};
    }

    internal const int PointCount=16;
    // The old ring is available only as a session A/B comparison.
    internal bool CompareRing {get;init;}
    internal bool CursorCascades=>On(RenderFeature.SoftShadows) && !CompareRing;
    internal int Samples=>CompareRing && On(RenderFeature.SoftShadows)?PointCount:1;
    static readonly Vector3[] ring=Enumerable.Range(0,PointCount).Select(i=>{
        float angle=MathF.Tau*i/PointCount;
        return new Vector3(MathF.Cos(angle),MathF.Sin(angle),0);
    }).ToArray();
    internal Vector3 Point(Vector3 center,int i)=>Samples==1?center:center+OrbScale*ring[i];
}
