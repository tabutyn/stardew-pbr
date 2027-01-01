using System.Numerics;
namespace StardewPBR;

internal static class SkyTests
{
    public static void Run(Action<bool,string> check)
    {
        Sky Day(float m,float c=0)=>Sky.At(m,1140,1200,c,c);
        check(Sky.Review==Day(Sky.Minutes(900)) && Sky.Review.Rain==0 && Sky.Review.Night==0 &&
            Sky.Review.Beam.X>.35f && Sky.Review.Direction.X>0 && Sky.Review.Direction.Y>2*Sky.Review.Direction.X,
            "the reference morning sky has angled cast shadows");
        var morning=Day(400);var noon=Day(720);var late=Day(1100);
        var midnight=Day(Sky.Minutes(2400));
        check(Sky.Review.OutdoorExposure==1 && noon.OutdoorExposure==1 &&
            Day(765,1).OutdoorExposure is >0 and <1 && Sky.Interior.OutdoorExposure==0 &&
            midnight.OutdoorExposure==0 && Day(1170).OutdoorExposure==.5f &&
            Day(1169).OutdoorExposure>Day(1171).OutdoorExposure,
            "daylight gain follows cover and local dusk and leaves interiors and night alone");
        var sweep=new RenderSettings().ToggleSweep(0);
        var moving=sweep.Scrub(510,1,360);
        check(sweep.TimeAt(1)==sweep.TimeAt(1.003) && sweep.SolarTime(1.003)>sweep.SolarTime(1) &&
            moving.SolarTime(1)==sweep.SolarTime(1) && moving.SolarTime(1.05) is >460 and <510 && moving.TimeAt(2)==510,
            "the clock label can hold a minute while the sun and a retargeted slider move continuously");
        var hole=new Vector4[WindowLight.Stride];
        hole[0]=new(0,0,16,0);hole[1+8*16]=Vector4.One;
        var pane=new WindowLight(hole);
        check(pane.Coverage(new(.5f,.125f,3.5f),new(0,-.03125f,1))==1 &&
              pane.Coverage(new(.5f,.125f,3.5f),Vector3.UnitZ)==0,
            "moving window receivers retain nearly overhead light until the ray is parallel");
        float SkyFraction(float x)=>pane.Coverage(new(x,4,3.5f),new(0,-1,1));
        check(SkyFraction(-.5f)==0 && SkyFraction(0)==.5f && SkyFraction(.5f)==1 &&
              SkyFraction(.75f)==.75f && SkyFraction(1.5f)==0 && SkyFraction(16.5f)==0,
            "moving contacts integrate coverage at the cutout without aliasing into the next row");
        check(ShadowDevice.FieldBlend(0,false,0,134)==0 && ShadowDevice.FieldBlend(575,false,20,134)==.5f &&
            ShadowDevice.FieldBlend(1150,false,60,134)==1 && ShadowDevice.FieldBlend(0,true,0,134)==0 &&
            ShadowDevice.FieldBlend(550,true,32,134)==1 && ShadowDevice.FieldBlend(80,false,12,13)==1,
            "first and subsequent grid swaps start at the previous light and finish even for a fast, short sweep");
        var orb=new RenderSettings();
        float dayOrb=orb.OrbPower(noon),nightOrb=orb.OrbPower(midnight);
        check(dayOrb>orb.OrbPower(morning) && orb.OrbPower(morning)>nightOrb && nightOrb>0 &&
            dayOrb==orb.OrbPower(noon.Inside(false)) && nightOrb==orb.OrbPower(midnight.Inside(false)) &&
            dayOrb>orb.OrbPower(Day(720,1)) && orb.OrbPower(Sky.Cave(720))==orb.OrbPower(Sky.Cave(1320)),
            "orb intensity follows sunlight, cover and preview time while caves remain steady");
        check((orb with {OrbBrightnessPercent=50}).OrbPower(noon)==dayOrb*.5f &&
            (orb with {OrbEnabled=false}).OrbPower(noon)==0 && (orb with {OrbEnabled=false}).OrbPower(Sky.Cave(null))==0 &&
            (orb with {OrbBrightnessPercent=-1}).OrbPower(morning)==0,
            "orb toggle and user gain apply to daylight and underground lighting");
        check(Sky.Minutes(2510)==1510 && Sky.Minutes(1259)==779,"after-midnight times remain monotonic");
        check(morning.Direction.X>0 && late.Direction.X<0 && noon.Direction.Z>late.Direction.Z,
            "shadows reverse and lengthen after noon");
        check(Sky.Outdoor(540,1140,1200,1,1,360)==(Day(360) with {PreviewMinutes=360}) &&
            Sky.Outdoor(540,1140,1200,1,1,null)==Day(540,1),
            "preview admits clear dawn sunlight and returning to Live restores the rainy sky");
        var dawn=Day(360);
        check(dawn.Direction.Z<morning.Direction.Z && dawn.Beam.Y*dawn.Direction.Z>.115f &&
            Day(360,1).Beam.Y*Day(360,1).Direction.Z<.02f && Sky.Interior.Beam==Vector3.Zero,
            "opening daylight gives the ground a visible cast shadow while clouds and roofs suppress it");
        static float Length(Sky sky)=>new Vector2(sky.Direction.X,sky.Direction.Y).Length()/sky.Direction.Z;
        check(new[]{1020,1140,1200}.All(dusk=>{
            Sky Local(int time)=>Sky.At(time,dusk,dusk+60,0,0);
            var apex=Local((360+dusk)/2);
            return MathF.Abs(Length(Local(360))-4)<.0001f && MathF.Abs(Length(Local(dusk))-4)<.0001f &&
                Local(360).Direction.Y>0 && apex.Direction==Vector3.UnitZ &&
                apex.Inside(false) is {FrontBeam:var front,WindowBeam:var back} && front==default && back==default &&
                Local(dusk-30).Direction.Y<0 && Local(dusk).Direction==Local(dusk+30).Direction;
        }),"seasonal four-height sunrise and dusk shadows meet at a zenith parallel to both panes");
        foreach(int dusk in new[]{1020,1140,1200})
        {
            float rate=2*MathF.Atan(4)/(dusk-360);
            float previous=0;
            bool uniform=true;
            for(int m=360;m<=dusk;m++)
            {
                var sky=Sky.At(m,dusk,dusk+60,0,0);
                var d=sky.Direction;
                var room=sky.Inside(false);
                float pitch=MathF.Atan2(d.Y*MathF.Sqrt(1.16f),d.Z);
                uniform&=MathF.Abs(d.Length()-1)<1e-6f && MathF.Abs(d.X-.4f*d.Y)<1e-6f &&
                    (m==360 || MathF.Abs(previous-pitch-rate)<1e-6f) && room.Direction==d &&
                    (d.Y>0?room.FrontBeam==sky.Beam:d.Y<0?room.WindowBeam==sky.Beam:true);
                previous=pitch;
            }
            check(uniform,$"fixed bearing and equal one-minute sun angles indoors and outdoors until dusk {dusk}");
        }
        check(midnight.Ambient.X<noon.Ambient.X*.3f && midnight.Ambient.Z>midnight.Ambient.X &&
            midnight.Beam==Vector3.Zero,"night keeps a dim blue ambient term and no directional fill");
        check(Enumerable.Range(1140,60).All(m=>Day(m).Beam.X>Day(m+1).Beam.X &&
            Day(m).Ambient.Y>Day(m+1).Ambient.Y) && Day(1200).Beam==Vector3.Zero &&
            MathF.Abs(Day(1170).Beam.X-.5f*Day(1140).Beam.X)<.0001f,
            "evening beam and ambient fill fade continuously without an extra light at night");
        check(Day(765,1).Beam.Length()<noon.Beam.Length()*.15f && Day(765,1).Rain==1,
            "storm dims directional light");
        check(Vector3.Distance(Day(1169).Horizon,Day(1171).Horizon)<12,
            "horizon fades smoothly at twilight");
        check(Sky.At(1100,1010,1080,0,0).Ambient.X<late.Ambient.X,"local seasonal dusk moves the transition");
        check(dawn.Direction.Y>2*dawn.Direction.X && late.Direction.Y<2*late.Direction.X &&
            Length(Sky.Review)>.85f && Length(Sky.Review)<Length(dawn) &&
            Enumerable.Range(360,780).All(m=>Vector3.Distance(Day(m).Direction,Day(m+1).Direction)<.025f),
            "low sun stays near the camera axis and turns continuously through the afternoon");
        check(new[]{1020,1140,1200}.All(dusk=>{
            Vector2 Tip(int minute)
            {
                var d=Sky.At(minute,dusk,dusk+60,0,0).Direction;
                return -18*new Vector2(d.X,d.Y)/d.Z;
            }
            var steps=Enumerable.Range(0,6).Select(i=>Tip(700+i*10)-Tip(690+i*10)).ToArray();
            return steps.All(d=>d.Y>.28f) && steps.Max(d=>d.Length())<1.6f*steps.Min(d=>d.Length());
        }),"an 18px post shadow advances every ten minutes through solar noon in every season");
        var dial=new RenderSettings();
        var hours=new[]{720,960,1170,1320,360,540};
        check(hours.All(h=>(dial=dial.ReviewStep(0,false,false)).PreviewMinutes==h) &&
            dial.ReviewStep(0,true,false).ReviewStep(0,true,false).PreviewMinutes==1320,
            "the preview clock cycles dawn through night in both directions");
        check(dial.ReviewStep(0,false,true).PreviewMinutes==550 && dial.ReviewStep(0,true,true).PreviewMinutes==530 &&
            dial.ToggleSweep(2).ReviewStep(2,false,true) is {Sweeping:false,PreviewMinutes:370},
            "fine review time changes by ten minutes and stops an active sweep");
        var step=new RenderSettings().ReviewStep(1,false,false,795);
        double middle=1+step.Transition!.Value.Duration*.5;
        var small=dial.WithTime(540).ReviewStep(0,false,true);
        check(small.SolarTime(.011) is >540.49f and <540.51f &&
            step.SolarTime(1+step.Transition.Value.Duration*.25) is >836.24f and <836.26f &&
            Math.Abs(RoomDuration(540)-3*RoomDuration(960))<1e-6,
            "time scrubbing keeps fractional minutes and the same rate across different stop lengths");
        static double RoomDuration(int from)=>new RenderSettings().WithTime(from)
            .ReviewStep(0,false,false,indoor:true).Transition!.Value.Duration;
        var forward=step.ReviewStep(middle,false,false);
        var earlierStep=step.ReviewStep(middle,true,false);
        check(step.TimeAt(1)==795 && step.TimeAt(middle) is >=877 and <=878 && step.TimeAt(3)==960 &&
            forward.TimeAt(middle)==step.TimeAt(middle) && forward.TimeAt(4)==1170 &&
            earlierStep.TimeAt(middle)==step.TimeAt(middle) && earlierStep.TimeAt(4)==720,
            "gameplay steps from the live clock and rapidly redirects without jumping to the previous destination");
        var roomStep=step.ReviewStep(4,false,false,540,true);
        check(roomStep.TimeAt(4)==960 && roomStep.TimeAt(5.2)==1020 &&
            roomStep.ReviewStep(6,false,false,540,true).TimeAt(8)==1080 &&
            roomStep.WithTime(null).TimeAt(4.5)==null && roomStep.WithTime(960).TimeAt(4.5)==960,
            "window hours sweep through late afternoon and the Live button and slider interrupt immediately");
        check(dial.WithTime(1320).ReviewStep(8,false,false).TimeAt(8)==360 &&
            dial.WithTime(360).ReviewStep(8,true,false).TimeAt(8)==1320,
            "wrapping the night stop never sweeps backwards through noon");
        var tiles=from y in Enumerable.Range(0,6) from x in Enumerable.Range(0,8) select (X:x,Y:y);
        var pair=tiles.Concat(tiles.Select(p=>(X:p.X+9,p.Y)));
        var centers=CeilingPanel.Rooms(pair.Append((8,2)),false).Select(r=>r.Center).ToArray();
        check(centers.SequenceEqual(new[]{new Vector2(64,48),new Vector2(208,48)}) &&
              CeilingPanel.Rooms(tiles.Reverse(),true).Single().Center==centers[0],
            "one centered square per room, stable across tile order and a one-tile doorway");
        var samples=CeilingPanel.Samples(centers[0]).ToArray();
        check(samples.Length==1 && samples.All(e=>e.Point.Z==CeilingPanel.Height && !e.NightOnly && !e.ReplacedLive) &&
              new Vector2(samples[0].Point.X,samples[0].Point.Y)==centers[0] &&
              samples.Sum(e=>e.Color.X) is >.15f and <.19f,
            "each daytime ceiling panel has one centered emitter with the full power budget");
        var panel=samples[0];
        check(samples.All(s=>s.Ceiling) && panel.Gain(noon.Inside(false))==1 &&
              panel.Gain(Day(1170).Inside(false))==1.75f &&
              panel.Gain(midnight.Inside(false))==2.5f &&
              (panel with {Ceiling=false}).Gain(midnight.Inside(false))==1,
            "only the square panel ramps up through dusk, keeping room ambient at zero");
        var lateSun=Day(960);
        var dimStudy=Day(1320).Inside(false);
        check(dimStudy.Ambient==default &&
              Day(1320).Inside(false).Ambient==Sky.Interior.Ambient &&
              noon.Inside(false).Ambient==Sky.Interior.Ambient &&
              Sky.Interior.Ambient==default && noon.Inside(false).DiffuseSky==default,
            "native and study rooms have zero constant illumination and no sky through the roof");
        var interior=noon.Inside(false);
        check(interior.WindowGround.X>.2f && interior.WindowGround==noon.Beam*noon.Direction.Z &&
              morning.Inside(false).WindowGround==morning.Beam*morning.Direction.Z && interior.WindowSky==noon.DiffuseSky &&
              noon.Inside(true) is { WindowSky:var a,WindowGround:var b } && a==default && b==default &&
              dimStudy.WindowGround==default && dimStudy.WindowSky==default,
            "sunlit ground returns daylight from below through open windows until dusk");
        check(new[]{dawn,morning,noon,late}.All(s=>s.Ambient.Z<.04f &&
              s.Beam.X*s.Direction.Z>.57f && s.DiffuseSky.Z>.24f) &&
              Day(720,1).DiffuseSky.X>noon.DiffuseSky.X && midnight.DiffuseSky==default,
            "clear daylight mostly arrives in the directional beam and overcast light uses sky visibility");
        check(lateSun.Inside(false).WindowBeam.X<=lateSun.Beam.X &&
            dawn.Inside(false).FrontBeam.X<=dawn.Beam.X &&
            noon.Inside(false).PaneDarkness==0 && noon.Inside(true).PaneDarkness==1 &&
            Day(1320).Inside(false).PaneDarkness>.99f,
            "both walls transmit at most outdoor sunlight and only exposed glass follows the outdoor clock");
        check(lateSun.Inside(false).WindowBeam.X>0 && lateSun.Inside(false).Beam==default &&
            lateSun.Inside(true).WindowBeam==default && noon.Inside(false).WindowBeam==default &&
            Day(1320).Inside(false).WindowBeam==default,
            "only rear-facing daylight enters the pane channel and the closed aperture blocks it");
        check(dawn.Inside(false).FrontBeam.X>0 && dawn.Inside(false).WindowBeam==default &&
            dawn.Inside(true).FrontBeam==default && lateSun.Inside(false).FrontBeam==default &&
            Day(1320).Inside(false).FrontBeam==default &&
            Day(360,1).Inside(false).FrontBeam.X<dawn.Inside(false).FrontBeam.X,
            "farmhouse dawn faces the cutaway, honors cloud and shutters, and closes at night");
        var time=new RenderSettings().WithTime(725);
        check(time.TimeAt(0)==730 && time.WithTime(1).TimeAt(0)==360 &&
            time.WithTime(3000).TimeAt(0)==1560 && time.WithTime(null).TimeAt(0)==null &&
            RenderSettings.Clock(720)=="12:00 PM" &&
            RenderSettings.Clock(1440)=="12:00 AM" && RenderSettings.Clock(1560)=="2:00 AM",
            "preview snaps to ten minutes, supports after midnight, and returns to the live clock");
        check(RenderSettings.HudTime(360)==600 && RenderSettings.HudTime(725)==1205 &&
            RenderSettings.HudTime(1445)==2405 && RenderSettings.HudTime(1560)==2600 &&
            Enumerable.Range(0,1201).All(i=>Sky.Minutes(RenderSettings.HudTime(360+i))==360+i),
            "HUD time keeps every minute of preview through 2 AM in the native clock format");
        var auto=time.ToggleSweep(100);
        double end=100+RenderSettings.SweepSeconds;
        check(auto.Sweeping && auto.TimeAt(100)==360 && auto.TimeAt(end)==1560 &&
            auto.TimeAt(end+RenderSettings.SweepSeconds)==360 && auto.TimeAt(100+3*RenderSettings.SweepSeconds)==1560 &&
            Enumerable.Range(0,1201).All(i=>auto.TimeAt(end-i*.01)==1560-i && auto.TimeAt(end+i*.01)==1560-i),
            "Auto sweeps 6 AM to 2 AM and back at the same speed without a midnight jump");
        var stopped=auto.ToggleSweep(103.05);
        check(!stopped.Sweeping && stopped.TimeAt(400)==665 && auto.WithTime(720).TimeAt(103)==720 &&
            auto.WithTime(null).TimeAt(103)==null,
            "Stop holds the displayed time, a drag pins the sun, Live clears it");
        check(Sky.Outdoor(540,1140,1200,0,0,null)==Sky.Review &&
            Sky.Outdoor(540,1140,1200,0,0,720)==(noon with {PreviewMinutes=720}),
            "review lighting supports an explicit preview over a clear morning");
        var resumed=auto.WithTime(null);
        check(resumed.TimeAt(130)==null && step.WithTime(null).TimeAt(1.5)==null &&
            time.WithTime(null).TimeAt(1)==null && Enumerable.Range(0,120).All(t=>{
                float m=360+t*10;
                return Sky.Outdoor(m,1140,1200,0,0,resumed.TimeAt(t))==Day(m);
            }),"a new day releases pinned, transitioning and hidden Auto previews through all 120 game-clock ticks");
        var fade=new GraphicsFade();
        fade.Snap(DisplayMode.Lit,0);
        for(int i=1;i<=4;i++)fade.Advance(DisplayMode.Original,i*.04);
        float mid=fade.Strength;
        fade.Advance(DisplayMode.Lit,.16);
        float reverse=fade.Strength;
        for(int i=5;i<=9;i++)fade.Advance(DisplayMode.Lit,i*.04);
        check(MathF.Abs(mid-.5f)<.001f && mid==reverse && fade.Strength==1,
            "Q reverses halfway through the fade without jumping");
        for(int i=10;i<=18;i++)fade.Advance(DisplayMode.Original,i*.04);
        check(fade.Strength==0 && fade.Advance(DisplayMode.Original,.76)==DisplayMode.Original &&
            fade.Advance(DisplayMode.Lit,.8)==DisplayMode.Lit && fade.Strength is >0 and <1 &&
            fade.Advance(DisplayMode.SurfaceNormals,.84)==DisplayMode.SurfaceNormals && fade.Strength==1 &&
            fade.Advance(DisplayMode.Original,.88)==DisplayMode.Original && fade.Strength==0,
            "Original reaches native pixels and diagnostic channels cancel the comparison cleanly");
    }
}
