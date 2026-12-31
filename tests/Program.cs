using StardewPBR;
using System.Numerics;

if(args.Length==2 && args[0]=="--stair-survey")
{
    SpriteWorldChecks.SurveyStairs(args[1],Check);
    return;
}
if(args.Length==2 && args[0] is "--town-survey" or "--forest-survey" or "--farm-survey" or "--backwoods-survey" or "--mountain-survey")
{
    SpriteWorldChecks.SurveyMap(args[1],Check,args[0] switch {
        "--forest-survey"=>TerrainLayout.Forest,"--farm-survey"=>TerrainLayout.Farm,
        "--mountain-survey"=>TerrainLayout.Outdoor,"--backwoods-survey"=>TerrainLayout.Backwoods,_=>TerrainLayout.Town});
    return;
}
if(args.Contains("--composite-check") || args.Contains("--composite-bench"))
{
    CompositeChecks.Hardware(Check,args.Contains("--composite-bench"));
    return;
}

if(args.Contains("--gpu-check"))
{
    TriangleChecks.Hardware(Check);
    CompositeChecks.Hardware(Check,false);
    return;
}

if(args.Length>0 && args[0]=="--merge-approvals")
{
    if(args.Length!=3)throw new ArgumentException("Usage: --merge-approvals <source-inventory> <destination-inventory>");
    int merged=SpriteInventory.MergeApprovals(args[1],args[2]);
    Console.WriteLine($"Merged {merged} review decisions into {args[2]}.");
    return;
}

if(args.Contains("--gpu-bench"))
{
    TriangleChecks.Hardware(Check,benchmark:true);
    return;
}

if(args.Contains("--render-bench"))
{
    RenderBench.Run();
    return;
}

if(args.Contains("--survey-audit"))
{
    TerrainSurveyAudit.Run();
    return;
}

if(args.Length is 3 or 4 && args[0]=="--survey-draft")
{
    TerrainSurveyAudit.Draft(args[1],args[2],args.Length==4?args[3]:null);
    return;
}

DeveloperChecks.Run(Check);
SpriteWorldChecks.Run(Check);
ConnectedCourseChecks.Run(Check);
TriangleChecks.Run(Check);
CompositeChecks.Controls(Check);
WorldNotesChecks.Run(Check);
SpriteInventoryChecks.Run(Check);
NativeShadowChecks.Run(Check);
ShoreTileChecks.Run(Check);
UnderwaterChecks.Run(Check);
LakeBedChecks.Run(Check);
TerrainSpriteChecks.Run(Check);
CliffLibraryChecks.Run(Check);
NoteGeometryChecks.Run(Check);
ActorCoverageChecks.Run(Check);
ActorVolumeChecks.Run(Check);
CritterChecks.Run(Check);
PropChecks.Run(Check);
ResourceReviewChecks.Run(Check);
GeometryTests.Run(Check);
PlaceableChecks.Run(Check);
LandmarkChecks.Run(Check);
ShadowGapChecks.Run(Check);
MineLobbyChecks.Run(Check);
DungeonChecks.Run(Check);
BeachPierChecks.Run(Check);
SewerChecks.Run(Check);
GuildChecks.Run(Check);
FieldOfficeChecks.Run(Check);
BackwoodsChecks.Run(Check);
RailStationChecks.Run(Check);
MuseumChecks.Run(Check);
RailBluffChecks.Run(Check);
SaloonChecks.Run(Check);
ManorRoomChecks.Run(Check);
ShopRoomChecks.Run(Check);
CenterRoomChecks.Run(Check);
WizardRoomChecks.Run(Check);
AnimalRoomChecks.Run(Check);
PerimeterChecks.Run(Check);
ReviewFixtureChecks.Run(Check);
ScienceRoomChecks.Run(Check);
GlassRoomChecks.Run(Check);
TradesRoomChecks.Run(Check);
IceFestivalChecks.Run(Check);
MazeChecks.Run(Check);
SummitChecks.Run(Check);
TunnelChecks.Run(Check);
TownFormChecks.Run(Check);
TownStreetChecks.Run(Check);
TownDetailChecks.Run(Check);
TownReviewChecks.Run(Check);
TheaterChecks.Run(Check);
TownUpgradeChecks.Run(Check);
RegionalFormChecks.Run(Check);
RanchChecks.Run(Check);
IslandArchitectureChecks.Run(Check);
CalderaForgeChecks.Run(Check);
SwampChecks.Run(Check);
IslandTreehouseChecks.Run(Check);
WoodlandChecks.Run(Check);
DesertArchitectureChecks.Run(Check);
MarketChecks.Run(Check);
ResortChecks.Run(Check);
FestivalChecks.Run(Check);
PublicSceneryChecks.Run(Check);
FurnitureGeometryChecks.Run(Check);
IndoorChecks.Run(Check);
LanternMotionChecks.Run(Check);
TransportChecks.Run(Check);
RailChecks.Run(Check);
IslandBridgeChecks.Run(Check);
LiveRayChecks.Run(Check);
PlotChecks.Run(Check);
ReadbackChecks.Run(Check);
CombinedChecks.Run(Check);
ProfileChecks.Run(Check);
CliffTests.Run(Check);
IslandApronChecks.Run(Check);
GrassTurnChecks.Run(Check);
ContourChecks.Run(Check);
WorldChecks.Run(Check);
GateChecks.Run(Check);
ContinuityTests.Run(Check);
MenuReliefChecks.Run(Check);
TreeChecks.Run(Check);
OrbitColorTests.Run(Check);
ArchitecturalReliefChecks.Run(Check);
GroundReliefChecks.Run(Check);
FarmGroundChecks.Run(Check);
OrbitWalkTests.Run(Check);

static void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}

ApertureTests.Run(Check);
TerrainTests.Run(Check);
DesertCliffChecks.Run(Check);
RampChecks.Run(Check);
ElevationEditorChecks.Run(Check);
BridgeChecks.Run(Check);
SkyTests.Run(Check);
Check(MapWindow.ReviewExtent("Town",@"Maps\Town",2080,1760)==new MapWindow(0,0,2080,1760) &&
    MapWindow.Around(2080,1760,160,864).Width==1536 &&
    MapWindow.ReviewExtent("Town","Maps/Town-Christmas",2080,1760)==null &&
    MapWindow.ReviewExtent("Town","Maps/Town",2048,1760)==null &&
    MapWindow.ReviewExtent("Forest","Maps/Forest",1920,1920)==new MapWindow(0,0,1920,1920),
    "the terrain editor can open the complete native Town and Forest while play stays windowed");
var section=MapWindow.Around(5120,4096,4000,2000);
Check(section.X%16==0 && section.Y%16==0 && section.Width*section.Height<2000000,"bounded tile-aligned regional capture");
Check(!section.NeedsRefresh(5120,4096,3800,1900,400,200) && section.NeedsRefresh(5120,4096,4600,1900,400,200),"camera margin prevents repeated capture");
Check(!MapWindow.Around(640,480,0,0).NeedsRefresh(640,480,0,0,640,480),"small map needs only one section");
RiverbankChecks.Run(Check);
RiverbankChecks.RunWater(Check, WaterSurface.TryMirror, WaterSurface.Receives);

var steel = Surface.Estimate(Kind.Chest, 140, 148, 156, .3f);
var oak = Surface.Estimate(Kind.Chest, 172, 98, 42, .3f);
Check(steel.Metal > .85 && oak.Metal == 0 && steel.Rough < oak.Rough, "hardware and oak differ");
Check(Surface.Estimate(Kind.Paving, 140, 148, 156, .3f).Metal == 0, "grey stone stays matte");
Check(Surface.Estimate(Kind.Water, 47, 120, 191, .1f).Rough < oak.Rough, "water highlights");
foreach (Kind kind in Enum.GetValues<Kind>())
for (int c = 0; c <= 255; c++) {
    var m = Surface.Estimate(kind, (byte)c, (byte)c, (byte)c, c / 255f);
    if (m.Metal is not (>=0 and <=1) || m.Rough is not (>=0 and <=1)) throw new Exception(kind.ToString());
}
Check(true, "bounds over the full grey ramp");

// A small painted chest with a steel strap, away from the texture boundaries.
const int w=112,h=108,n=w*h;
var rgb=new byte[3*n];
var owner=new int[n];
for(int i=0;i<n;i++)
{
    int x=i%w,y=i/w;
    bool chest=x>=48&&x<64&&y>=34&&y<52;
    bool band=chest&&x>=54&&x<=57;
    if(chest)owner[i]=1;
    rgb[3*i]=(byte)(band?140:chest?172:125);
    rgb[3*i+1]=(byte)(band?148:chest?98:90);
    rgb[3*i+2]=(byte)(band?156:chest?42:68);
}
var frame=new Frame(w,h,rgb,owner,new[]{new Sprite(Kind.Ground,0,0,w,h),
    new Sprite(Kind.Chest,48,34,16,18)},new[]{new System.Numerics.Vector2(10,20)});
var map=new Scene(frame);
Check(map.Normal.All(v=>Math.Abs(v.Length()-1)<.0001f),"unit normals across all surfaces");
Check(map.Height[40*w+55]>map.Height[50*w+55] && map.Blockers.Max()>8,"raised chest and shadow footprint");
var engine=new Lighting(map);
var options=Options.Default with {Torches=false};
uint[] Draw(Layer layer,int x,int y,Options o)
{
    var result=new uint[n];engine.Render(result,x,y,layer,o);return result;
}
var original=Draw(Layer.Original,0,0,options);
Check(Enumerable.Range(0,n).All(i=>original[i]==(0xff000000u|rgb[3*i]|(uint)rgb[3*i+1]<<8|(uint)rgb[3*i+2]<<16)),"original RGBA bytes preserved");
var left=Draw(Layer.Lit,5,20,options);
var right=Draw(Layer.Lit,104,25,options);
Check(!left.SequenceEqual(right) && left.SequenceEqual(Draw(Layer.Lit,5,20,options)),"lantern moves without retaining trails");
Check(!left.SequenceEqual(Draw(Layer.Lit,5,20,Options.Default)),"torch cache invalidation");
Check(!Draw(Layer.Shadows,56,50,options).SequenceEqual(Draw(Layer.Shadows,56,50,options with {Shadows=false})),"height blocks light");
var noMetal=Draw(Layer.Bounce,56,39,options with {Metal=0});
var reflected=Draw(Layer.Bounce,56,39,options);
Check(!reflected.SequenceEqual(noMetal) && Enumerable.Range(0,n).Where(i=>reflected[i]!=noMetal[i]).All(i=>owner[i]==0),"strap reflects onto ground only");
Check(noMetal.SequenceEqual(Draw(Layer.Bounce,56,39,options with {Bounce=false})),"reflection off");
foreach(var layer in Enum.GetValues<Layer>())
    Check(Draw(layer,0,0,options).All(v=>v>>24==255),"opaque edges in "+layer);

var tree=new Cutout(52,55);
for(int y=0;y<32;y++)
{
    int half=y<13?2:y<24?10:6;
    for(int x=-half;x<half;x++)
        if(y!=20||x!=2)tree.Paint(52+x,54-y);
}
var mask=new float[n];
tree.Project(mask,w,h,52,20,24,120,0);
int SpanAt(int y)=>Enumerable.Range(0,w).Count(x=>mask[y*w+x]>0);
Check(SpanAt(56)<=5 && SpanAt(56)>0 && SpanAt(78)>=18,"project narrow trunk and broad crown");
Check(SpanAt(94)<SpanAt(78) && SpanAt(51)==0,"shadow tapers and points away from the lantern");
Array.Clear(mask);
tree.Project(mask,w,h,17,55,24,120,4);
Check(mask[55*w+70]>0 && mask[55*w+37]==0 && Enumerable.Range(0,h).Count(y=>SpanAt(y)>0)==1,
    "edge-on sheet collapses to one ground row");
var treeFrame=new Frame(w,h,rgb,owner.Select(x=>0).ToArray(),
    new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Tree,42,23,20,32)},Array.Empty<System.Numerics.Vector2>(),new[]{tree});
for(int y=23;y<55;y++)
for(int x=50;x<54;x++)treeFrame.Owner[y*w+x]=1;
var grove=new Scene(treeFrame);
Check(grove.Blockers.All(b=>b==0),"tree never becomes a flat canopy wall");
var grass=grove.Pick(54,34);
var leaves=grove.Pick(52,26);
var bark=grove.Pick(52,50);
Check(grass.Form==Form.Plane && grass.Normal==Vector3.UnitZ && grass.Light.Z==Contact.StandOff &&
    grass.Light.Y==grass.Point.Y,"transparent gap hits the ground and lifts lantern vertically");
Check(leaves.Form==Form.Cutout && bark.Point.Y==leaves.Point.Y && bark.Point.Y==55 &&
    leaves.Point.Z-bark.Point.Z==24 && leaves.Normal==Vector3.UnitY &&
    leaves.Light==leaves.Point+Vector3.UnitY*Contact.StandOff,"one upright plane and outward light on stump and crown");
Check(leaves.Screen==new Vector2(52.5f,26.5f) && grass.Screen==new Vector2(54.5f,34.5f),
    "projected contact stays under pointer across silhouette boundary");
var lid=map.Pick(50,37);
Check(lid.Form==Form.Arch && lid.Normal.Z>.6f && map.Pick(52,50).Normal==Vector3.UnitY &&
    map.Pick(55,37).Normal==lid.Normal,"arched lid and vertical face ignore painted stripes");
var barn=Proxy.Fit(new Sprite(Kind.Barn,7,5,64,82,87,48));
var roof=barn.Intersect(36,24);
float back=87-24-roof.Z;
Check(roof.Normal.Z>0 && roof.Normal.Y>0 && Math.Abs(roof.Normal.Length()-1)<.001f &&
    Math.Abs(barn.Roof(36,back)-roof.Z)<.15f && barn.Intersect(36,72).Normal==Vector3.UnitY,
    "roof and wall contacts agree with front gable and footprint");
var blocker=new byte[n];var ids=new int[n];
barn.Rasterize(3,w,h,blocker,ids);
Check(ids.Count(i=>i==3)==64*48 && blocker[63*w+30]>blocker[86*w+30] && blocker[38*w+30]==0,
    "shadow blockers cover the building floor and rise at the ridge");
var drum=Proxy.Fit(new Sprite(Kind.Drum,30,41,18,27));
Check(drum.Intersect(31,56).Normal.X<0 && drum.Intersect(47,56).Normal.X>0 &&
    drum.Limits(31).Near>drum.Limits(39).Near,"cylinder has rounded silhouette and opposite side normals");
foreach(var kind in Enum.GetValues<Kind>())
{
    var test=Proxy.Fit(new Sprite(kind,14,9,18,32));
    for(int y=9;y<41;y++)
    for(int x=14;x<32;x++)
    {
        var hit=test.Intersect(x+.5f,y+.5f);
        if(!(hit.Z>=0&&Math.Abs(hit.Normal.Length()-1)<.0001f))throw new Exception(kind.ToString());
    }
}
Check(true,"all proxy families have finite heights and unit normals");
var debug=new LightWindow(w,h);
foreach(var mode in new[]{DisplayMode.Geometry,DisplayMode.SurfaceNormals})
{
    debug.View=new(0,0,w,h,25,36,mode);
    engine.RenderLive(debug);
    var layer=mode==DisplayMode.Geometry?Layer.Geometry:Layer.SurfaceNormals;
    var fixture=Draw(layer,64,40,options);
    var plain=new Lighting(new Scene(frame with {Rgb=new byte[n*3]}));
    var noArt=new uint[n];
    plain.Render(noArt,17,44,layer,Options.Default);
    Check(debug.Emit.SequenceEqual(fixture) && fixture.SequenceEqual(noArt)==(mode==DisplayMode.SurfaceNormals),
        "live and inspector "+mode+" match and only geometry uses captured artwork");
}
uint[] SurveyView(Scene scene,Orbit view)
{
    var data=new uint[n];
    new Survey(w,h,view,true,data).Draw(scene);
    return data;
}
var cam=new Orbit(0,35);
var emptyScene=new Scene(treeFrame with {Trees=null});
var edgeOn=cam.Rotate(90,0);
Check(!SurveyView(grove,cam).SequenceEqual(SurveyView(emptyScene,cam)) &&
    SurveyView(grove,edgeOn).SequenceEqual(SurveyView(emptyScene,edgeOn)),
    "tree sheet rotates to zero thickness in 3D inspector");
Check(!SurveyView(map,edgeOn).SequenceEqual(SurveyView(emptyScene,edgeOn)) &&
    cam.Rotate(-15,-60)==new Orbit(345,15) && cam.Rotate(360,80)==new Orbit(0,85),
    "solids keep their depth edge-on and camera angles stay bounded");
var grab=new OrbitDrag(default,460,260);
Check(!grab.Moved(463,257) && grab.Moved(464,260) && grab.Moved(460,256),
    "click jitter pins the lantern and a four-pixel movement starts a drag");
var tilt=grab.At(360,300);
Check(tilt==new Orbit(32,55) && grab.At(560,220)==new Orbit(328,35),
    "drag turns horizontally and tilts vertically relative to the initial press");
var continued=new OrbitDrag(tilt,110,70);
Check(continued.At(110,70)==tilt && continued.At(210,30)==new Orbit(0,45) &&
    continued.At(4110,-900).Elevation==15 && continued.At(-3000,1100).Elevation==85 &&
    continued.At(4110,70).Yaw is >=0 and <360,
    "regrabbing continues the displayed orientation and handles multiple revolutions");
var survey=new Survey(w,h,tilt,false,new uint[n]);
survey.Draw(map);
var points=new List<(int X,int Y,Vector3 World)>();
for(int y=0;y<h;y++)
for(int x=0;x<w;x++)
    if(survey.SurfaceAt(x,y) is Vector3 p)points.Add((x,y,p));
Check(points.Any(p=>p.World.Z>6) && points.Any(p=>Math.Abs(p.World.Z)<.001f) &&
    points.All(p=>Vector2.Distance(new Vector2(p.X+.5f,p.Y+.5f),
        new Vector2(survey.Project(p.World).X,survey.Project(p.World).Y))<.001f),
    "drag pivot unprojects onto both solid and ground and reprojects to the grabbed pixel");
Check(survey.SurfaceAt(0,0)==null && survey.SurfaceAt(-1,h/2)==null && survey.SurfaceAt(w,h)==null,
    "background and outside clicks never return invalid pivots");
var recycled=new Survey(w,h,edgeOn,true,new uint[n],survey.Depth);
recycled.Draw(emptyScene);
var cleanDepth=new Survey(w,h,edgeOn,true,new uint[n]);
cleanDepth.Draw(emptyScene);
Check(recycled.Depth.SequenceEqual(cleanDepth.Depth),"reused depth storage never retains old drag hits");
var treeLight=new Lighting(grove);
var withShadows=new uint[n];var withoutShadows=new uint[n];
treeLight.Render(withShadows,52,1,Layer.Lit,options);
treeLight.Render(withoutShadows,52,1,Layer.Lit,options with {Shadows=false});
Check(Enumerable.Range(0,n).Where(i=>treeFrame.Owner[i]==1).All(i=>withShadows[i]==withoutShadows[i])
    && !withShadows.SequenceEqual(withoutShadows),"stump and crown do not self-shadow");

var window=new LightWindow(w,h){View=new View(0,0,w,h,8,23)};
engine.RenderLive(window);
var first=window.Scale.ToArray();
window.View=window.View with { LampX=92 };
engine.RenderLive(window);
Check(!first.SequenceEqual(window.Scale),"live diffuse follows the cursor");
window.View=window.View with { LampX=8 };
engine.RenderLive(window);
Check(first.SequenceEqual(window.Scale),"live light does not leave trails");
var patch=new LightWindow(25,18){View=new View(13,20,25,18,8,23)};
engine.RenderLive(patch);
Check(Enumerable.Range(0,25*18).All(i=>patch.Scale[i]==window.Scale[(i/25+20)*w+13+i%25] &&
    patch.Emit[i]==window.Emit[(i/25+20)*w+13+i%25]),"lighting stays anchored while camera scrolls");

// Front-on the asymmetric hook remains open and the stem stays narrow.
var hook=new Cutout(55,50,12,30);
for(int j=0;j<30;j++)hook.Paint(50,49-j);
for(int j=50;j<=59;j++)hook.Paint(j,20);
for(int j=20;j<=24;j++)hook.Paint(59,j);
Array.Clear(mask);
hook.Project(mask,w,h,55,14,36,120,0);
Check(mask[70*w+50]>.5f && mask[70*w+56]==0 && mask[79*w+55]>.5f &&
    mask[76*w+59]>.5f && mask[76*w+55]==0,"asymmetric upright hook retains its gap");
Array.Clear(mask);
hook.Project(mask,w,h,19,50,36,120,0);
Check(Enumerable.Range(0,h).Count(y=>SpanAt(y)>0)==1 && SpanAt(50)>28,
    "side light shears the hook instead of rotating its face");
var actorA=new Cutout(57,59,16,24);
var actorB=new Cutout(76,59,16,24);
for(int j=0;j<23;j++)for(int k=-3;k<=3;k++)
{
    actorA.Paint(57+k,58-j);
    actorB.Paint(76+k,58-j);
}
var field=new Frame(w,h,rgb,new int[n],new[]{new Sprite(Kind.Ground,0,0,w,h)},
    new[]{new System.Numerics.Vector2(57,28)});
var moving=new Lighting(new Scene(field));
var active=new LightWindow(w,h){ View=new View(0,0,w,h,57,35) };
moving.RenderLive(active);
var clear=active.Scale.ToArray();
active.Actors=new[]{actorA};
moving.RenderLive(active);
var standing=active.Scale.ToArray();
Check(standing[67*w+57]!=clear[67*w+57] && standing[54*w+57]!=clear[54*w+57],
    "actor shadow starts at the feet and upright front receives its own illumination");
var head=moving.Scene.Pick(57,38,active.Actors);
Check(head.Owner<0 && head.Point.Y==59 && head.Point.Z==20.5f && head.Normal==Vector3.UnitY,
    "moving actor and static cutouts use the same outward-facing lamp");
var reviewActor=new LightWindow(w,h){View=active.View with {Mode=DisplayMode.SurfaceNormals},Actors=active.Actors};
moving.RenderLive(reviewActor);
Check(reviewActor.Emit[54*w+57]!=reviewActor.Emit[54*w+76],"live normals include animated actor mask");
reviewActor.Actors=new[]{actorB};
moving.RenderLive(reviewActor);
Check(reviewActor.Emit[54*w+57]==reviewActor.Emit[54*w+40] && reviewActor.Emit[54*w+57]!=reviewActor.Emit[54*w+76],
    "previous actor sheet clears from the inspection view");
active.Actors=new[]{actorB};
moving.RenderLive(active);
Check(active.Scale[67*w+57]==clear[67*w+57] && !active.Scale.SequenceEqual(clear),
    "moving actor updates even when lantern stays put");
active.Actors=Array.Empty<Cutout>();
moving.RenderLive(active);
Check(active.Scale.SequenceEqual(clear),"actor leaving the view restores lighting");
active.View=active.View with { LampY=96 };
moving.RenderLive(active);
var torchOnly=active.Scale[69*w+57];
active.Actors=new[]{actorA};
moving.RenderLive(active);
Check(active.Scale[69*w+57]!=torchOnly,"fixed torch casts a moving shadow away from the lantern");
var solo=new Lighting(new Scene(field with {Torches=Array.Empty<Vector2>()}));
active.View=active.View with {LampY=73};
solo.RenderLive(active);
var lower=active.Scale[57*w+57];
var shortActor=new Cutout(57,59,16,24);
shortActor.Paint(57,57);
active.Actors=new[]{shortActor};
solo.RenderLive(active);
Check(lower==active.Scale[57*w+57],"a sheet cannot project a shadow on its own feet");

// Reuse exactly the same worker result across three different poses.
var lag=new LightWindow(w,h){View=new View(0,0,w,h,57,35),Actors=new[]{actorA}};
moving.PrepareLive(lag);
moving.ComposeLive(lag,new[]{actorB});
var instant=new LightWindow(w,h){View=lag.View,Actors=new[]{actorB}};
new Lighting(new Scene(field)).RenderLive(instant);
Check(lag.Scale.SequenceEqual(instant.Scale) && lag.Emit.SequenceEqual(instant.Emit),
    "late background lighting uses the current pose for both light passes");
moving.ComposeLive(lag,Array.Empty<Cutout>());
Check(lag.Scale.SequenceEqual(clear),"leaving a pending frame clears moving shadows without another light update");
var afternoon=Sky.At(950,1140,1200,0,0);
lag.Sky=afternoon;
lag.Actors=new[]{actorA};
moving.PrepareLive(lag);
moving.ComposeLive(lag,Array.Empty<Cutout>());
var sunshine=new LightWindow(w,h){View=lag.View,Sky=afternoon};
new Lighting(new Scene(field)).RenderLive(sunshine);
Check(lag.Scale.SequenceEqual(sunshine.Scale) && lag.Emit.SequenceEqual(sunshine.Emit),
    "removal clears sunlight as well as torch and cursor shadows on a pending frame");
moving.ComposeLive(lag,new[]{actorB});
sunshine.Actors=new[]{actorB};
new Lighting(new Scene(field)).RenderLive(sunshine);
Check(lag.Scale.SequenceEqual(sunshine.Scale) && lag.Emit.SequenceEqual(sunshine.Emit),
    "a moving actor casts its new sun shadow before the worker catches up");
var crossing=new LightWindow(w,h){View=new(0,0,w,h,57,49),Sky=afternoon};
moving.RenderLive(crossing);
var groundEmitter=crossing.Source;
var unoccupied=crossing.Scale.ToArray();
crossing.Actors=new[]{actorA};
moving.RenderLive(crossing);
var freshEmitter=new LightWindow(w,h){View=crossing.View,Sky=afternoon,Actors=crossing.Actors};
new Lighting(new Scene(field)).RenderLive(freshEmitter);
Check(crossing.Source!=groundEmitter && crossing.Scale.SequenceEqual(freshEmitter.Scale)
    && crossing.Emit.SequenceEqual(freshEmitter.Emit),
    "a stationary cursor follows an arriving sprite onto a different emitting surface");
crossing.Actors=Array.Empty<Cutout>();
moving.RenderLive(crossing);
Check(crossing.Source==groundEmitter && crossing.Scale.SequenceEqual(unoccupied),
    "removing the sprite restores the exact ground lighting at the same cursor");
Check(MapGeometry.Transient("tilesheets/weapons") && MapGeometry.Transient("tilesheets/tools") &&
      MapGeometry.Transient("loosesprites/animations") && !MapGeometry.Transient("tilesheets/craftables"),
      "weapons, tools and swing effects never become map items");

var crown=MapTree.FromTile(17,53,60);
Check(crown.HasValue && crown==MapTree.FromTile(118,54,64) && crown==MapTree.FromTile(168,54,66) &&
    crown==MapTree.FromTile(45,56,61) && MapTree.FromTile(16,52,60)==null,
    "southern crown, middle and trunk share a root without blank tile copies");
var alpha=new byte[400*112];
alpha[98*400+18*16+2]=255;
var root=crown!.Value.Make(1040,MapGeometry.Lift,alpha,400);
Check(root.Covers(54*16+2,60*16+98) && !root.Covers(54*16+1,60*16+98),
    "clipped map trees continue with real trunk coverage below the border");
var bank=new MapGeometry(w,h);
var tiles=new int[n];
var classes=new List<Kind>{Kind.Ground,Kind.Ridge};
var solids=new Dictionary<int,Sprite>();
for(int row=0;row<4;row++)for(int col=0;col<2;col++)
{
    bank.Register(467+col+25*row,col,row);
    for(int j=0;j<16;j++)Array.Fill(tiles,1,(row*16+j)*w+col*16,16);
}
for(int x=0;x<w;x++)if(x<70 || x>=88)bank.Rim(x,52);
bank.Join(tiles,classes,solids,new[]{new Cutout(47,h+23,32,70,MapGeometry.Lift)});
var cliff=solids.Values.Single(s=>s.Kind==Kind.Ridge);
Check(cliff.Width==32 && cliff.Height==64 && Proxy.Fit(cliff).Form==Form.Cliff &&
    tiles[3]==tiles[w*60+18],"four rock rows form a continuous two-column cliff");
Check(solids.Values.Any(s=>s.Kind==Kind.Ledge && s.Y+s.Height>=h+23),
    "the orbit shelf supports roots beyond the cropped map");
var bankSprites=classes.Select((k,i)=>solids.GetValueOrDefault(i,new Sprite(k,0,0,0,0))).ToArray();
var high=new Scene(field with {Owner=tiles,Sprites=bankSprites,Torches=Array.Empty<Vector2>()});
var feet=high.Pick(57,56,new[]{actorA});
Check(feet.Form==Form.Plateau && feet.Point.Z==MapGeometry.Lift && feet.Normal==Vector3.UnitZ &&
    high.Pick(57,45,new[]{actorA}).Owner<0,"near rim hides lower body but leaves head visible");
Check(high.Pick(77,62).Form==Form.Plane && high.Pick(77,62).Point.Z==0,
    "the path between the two grass banks stays open");
var lowLight=new Lighting(high);
var bankView=new LightWindow(w,h){View=new View(0,0,w,h,57,25)};
lowLight.RenderLive(bankView);
var highPixels=Enumerable.Range(0,n).Where(i=>bankSprites[tiles[i]].Kind==Kind.Ledge).ToArray();
var level=highPixels.Select(i=>(bankView.Scale[i],bankView.Emit[i])).ToArray();
lowLight.ComposeLive(bankView,new[]{actorA});
Check(highPixels.Select(i=>(bankView.Scale[i],bankView.Emit[i])).SequenceEqual(level) &&
    highPixels.All(i=>bankView.Lamp[i]==0) && bankView.Lamp[40*w+57]>0,
    "a low lantern and farmer leave the upper grass untouched");
lowLight.Render(withShadows,57,25,Layer.Shadows,options);
lowLight.Render(withoutShadows,57,25,Layer.Shadows,options with {Shadows=false});
Check(highPixels.All(i=>withShadows[i]==withoutShadows[i]),"shadow inspection ignores receivers above the lamp");

foreach(bool west in new[]{true,false})
{
    var edgeMap=new MapGeometry(w,h);
    int Side(int x)=>west?x:w-1-x;
    for(int y=0;y<h;y++)
    for(int x=12;x<22;x++)edgeMap.Side(west?394:416,Side(x),y);
    var land=new Dictionary<int,Sprite>();
    var edgeOwner=new int[n];
    var kinds=new List<Kind>{Kind.Ground};
    edgeMap.Join(edgeOwner,kinds,land);
    var edgeScene=new Scene(field with {Owner=edgeOwner,Torches=Array.Empty<Vector2>(),
        Sprites=kinds.Select((k,i)=>land.GetValueOrDefault(i,new Sprite(k,0,0,w,h))).ToArray()});
    var rimLight=new Lighting(edgeScene);
    var beam=new LightWindow(w,h){View=new View(0,0,w,h,Side(6),40)};
    rimLight.RenderLive(beam);
    Check(beam.Source.Z==MapGeometry.Lift+Contact.StandOff && edgeScene.Blockers[72*w+Side(20)]==32 &&
        edgeScene.Blockers[72*w+Side(22)]==0,"side shelf has a raised cap and vertical wall, west="+west);
    Check(beam.Lamp[50*w+Side(30)]==0 && beam.Lamp[50*w+Side(95)]>0,
        "upper lantern casts a finite cliff shadow, west="+west);
    beam.View=beam.View with {LampX=Side(20)};
    rimLight.RenderLive(beam);
    Check(beam.Lamp[50*w+Side(44)]>0,"shadow recedes when lantern reaches the rim, west="+west);
}

// The west corner straddles a screenshot chunk. Feed the columns in
// reverse order with foreground artwork and a transparent cap edge.
{
    const int cw=256,ch=304;
    var corner=new MapGeometry(cw,ch);
    var cornerIds=new int[cw*ch];
    var kinds=new List<Kind>{Kind.Ground,Kind.Ridge,Kind.Fence};
    var shapes=new Dictionary<int,Sprite>();
    for(int j=3;j>=0;j--)
    {
        corner.Register(469+j*25,6,j);
        for(int x=5;x>=3;x--)corner.Register(x==5 && j==3?396:296+j*25,x,5-x+j);
        corner.Register(294+j*25,2,3+j);
    }
    corner.Register(296,10,1);
    corner.Register(321,10,2);
    corner.TraceCorners();
    // The straight continuation is one pixel wider and longer than the
    // corner. Its averaged width must stop at the corner's first column.
    for(int y=112;y<ch;y++)corner.Side(394,46,y);
    Check(corner.Base(25,32)==32 && corner.Base(63,9)==32 && corner.Base(63,92)==0,
        "diagonal shelf supports trees and keeps the lower path level");
    for(int y=0;y<61;y++)Array.Fill(cornerIds,1,y*cw+96,14);
    cornerIds[20*cw+48]=2;
    corner.Join(cornerIds,kinds,shapes);
    var slant=new Scene(new Frame(cw,ch,new byte[3*cw*ch],cornerIds,
        kinds.Select((k,i)=>shapes.GetValueOrDefault(i,new Sprite(k,0,0,0,0))).ToArray(),Array.Empty<Vector2>()));
    Check(shapes.Values.Count(s=>s.Kind==Kind.DiagonalRidge)==1 && slant.Pick(165,24).Form==Form.Plane &&
        cornerIds[20*cw+48]==2 && !cornerIds.Contains(1) && slant.Pick(111,20).Form==Form.Plane,
        "one diagonal joins the cap without raising transparent trim or unrelated tiles");
    var face=slant.Pick(64,57);
    Check(slant.Blockers[98*cw+45]==32 && slant.Blockers[98*cw+46]==0 &&
        slant.Blockers[145*cw+46]==32 &&
        slant.Review(10*cw+46,DisplayMode.Geometry)==slant.Review(10*cw+45,DisplayMode.Geometry),
        "diagonal and straight wall share a clean seam without averaging their footprints together");
    Check(face.Form==Form.Cliff && face.Normal.X>.65f && face.Normal.Y>.65f && face.Normal.Z>0 &&
        face.Light.X>face.Point.X && face.Light.Y>face.Point.Y && face.Point.Z>15 && face.Point.Z<18,
        "diagonal cliff normal pushes the lantern out across both axes");
    Check(Enumerable.Range(46,42).All(x=>slant.Pick(x,121-x).Owner==face.Owner &&
        Math.Abs(slant.Pick(x,121-x).Point.Z-face.Point.Z)<.001f && slant.Pick(x,144-x).Form==Form.Plane &&
        slant.Blockers[(131-x)*cw+x]==32 && slant.Blockers[(144-x)*cw+x]==0),
        "45 degree cliff face and shadow volume stay continuous through every tile seam");
    var lamp=new LightWindow(cw,ch){View=new View(0,0,cw,ch,53,14)};
    var sunlight=new Lighting(slant);
    sunlight.RenderLive(lamp);
    Check(lamp.Lamp[79*cw+87]==0 && lamp.Lamp[108*cw+139]>0,
        "diagonal ridge casts a finite shadow from the upper shelf");
    lamp.View=lamp.View with {LampX=87,LampY=82};
    sunlight.RenderLive(lamp);
    Check(lamp.Lamp[79*cw+87]>0 && lamp.Lamp[14*cw+53]==0,
        "lower lantern lights the dirt while leaving the elevated diagonal shelf dark");
    var rotated=new Survey(cw,ch,new Orbit(45,40),false,new uint[cw*ch]);
    rotated.Draw(slant);
    var screen=rotated.Project(face.Point);
    Check(rotated.SurfaceAt((int)screen.X,(int)screen.Y) is Vector3 pos && Vector3.Distance(pos,face.Point)<3,
        "rotated inspector and live diagonal cliff agree on the rock face");
}

{
    const int cw=640,ch=192;
    var bend=new MapGeometry(cw,ch);
    bend.Register(438,6,2);
    bend.Register(394,6,3);
    bend.Register(438,7,4); // unrelated trim lacking the side below
    bend.TraceCorners();
    for(int y=0;y<32;y++)bend.Side(419,46,y);
    for(int y=48;y<96;y++)bend.Side(394,110,y);
    for(int x=32;x<=110;x++)bend.Rim(x,x==110?44:37+x%2);
    bend.Rim(116,72);
    Check(bend.Base(81,39)==32 && bend.Base(81,38)==0,"upper grass follows the opaque part of the corner tile");
    var cornerIds=new int[cw*ch];
    var kinds=new List<Kind>{Kind.Ground,Kind.Canopy};
    cornerIds[42*cw+52]=1;
    var shapes=new Dictionary<int,Sprite>();
    bend.Join(cornerIds,kinds,shapes);
    var edge=new Scene(new Frame(cw,ch,new byte[3*cw*ch],cornerIds,
        kinds.Select((k,i)=>shapes.GetValueOrDefault(i,new Sprite(k,0,0,0,0))).ToArray(),Array.Empty<Vector2>()));
    Check(edge.Pick(80,37).Point.Z==32 && edge.Pick(80,36).Point.Z==0 &&
        edge.Pick(110,43).Point.Z==0 && edge.Pick(110,44).Point.Z==32 && edge.Pick(111,45).Point.Z==0,
        "rounded west corner preserves individual grass pixels and clips dirt");
    Check(edge.Pick(116,73).Form==Form.Plane && cornerIds[42*cw+52]==1 &&
        edge.Blockers[74*cw+52]==32,"trim stays flat and trees retain their silhouettes over the corner");
    Check(Enumerable.Range(37,52).All(y=>edge.Blockers[(y+32)*cw+80]==32) &&
        edge.Blockers[68*cw+80]==0 && edge.Blockers[64*cw+45]==32,
        "west corner shadow connects both straight walls without a horizontal gap");
    var light=new LightWindow(cw,ch){View=new View(0,0,cw,ch,122,70)};
    new Lighting(edge).RenderLive(light);
    Check(light.Lamp[42*cw+90]==0 && light.Lamp[36*cw+96]>0,
        "low light on dirt cannot illuminate a stripe across the grass lip");
}

var lakeCells=new int[n];
for(int y=30;y<83;y++)Array.Fill(lakeCells,1,w*y+16,80);
var pond=new Scene(field with {Owner=lakeCells,Sprites=new[]{new Sprite(Kind.Ground,0,0,w,h),
    new Sprite(Kind.Water,16,30,80,53)},Torches=Array.Empty<Vector2>()});
var surface=pond.Pick(56,50);
Check(surface.Form==Form.Water && surface.Point.Z==-8 && surface.Light.Z==Contact.StandOff-8 && surface.Point.Y==42.5f,
    "pond is a half tile below its bank");
Check(pond.Pick(56,22).Form==Form.Bank && pond.Pick(56,22).Normal==Vector3.UnitY &&
    pond.Pick(56,29).Point.Y==pond.Pick(56,22).Point.Y && pond.Pick(56,21).Point.Z==0,
    "exposed shoreline descends vertically and meets the water");
Check(pond.Shore.Walls.Count==2*(80+61) && pond.Shore.Spans.Count==61,
    "the basin is closed on all sides including the hidden near edge");
var lakePixels=new uint[n];
foreach(float angle in new[]{0,90,180,270})
{
    var turn=new Survey(w,h,new Orbit(angle,60),false,lakePixels);
    turn.Draw(pond);
    var point=turn.Project(surface.Point);
    Check(turn.SurfaceAt((int)point.X,(int)point.Y) is Vector3 p && Math.Abs(p.Z+8)<.001f,
        "rotating the camera still picks recessed water at "+angle);
}
var waterLight=new Lighting(pond);
var lakeWindow=new LightWindow(w,h){View=new View(0,0,w,h,56,50)};
waterLight.RenderLive(lakeWindow);
Check(lakeWindow.Lamp[50*w+65]>0,"negative water depth does not shadow the pond itself");
var woodNormals=grove.Normal;
Check(woodNormals[49*w+50].X<-.25f && woodNormals[49*w+53].X>.25f &&
    woodNormals[49*w+50].Y>0 && woodNormals[49*w+53].Y>0,"trunk sides round away from the center");
Check(grove.Review(49*w+50,DisplayMode.SurfaceNormals)==Scene.EncodeNormal(woodNormals[49*w+50]) &&
    grove.Pick(50,49).Normal==Vector3.UnitY,"tree inspector shows relief while the contact plane stays steady");
var barkLight=new LightWindow(w,h){View=new View(0,0,w,h,57,72),Actors=new[]{actorA}};
solo.RenderLive(barkLight);
Check((barkLight.Emit[55*w+55]&0xffffff)==0,"no additive glow reaches the farmer outline");
Check(new float[]{0,.25f,.5f,.75f,1}.Select(PixelPatch.Offset).SequenceEqual(new[]{0,1,2,-1,0}),
    "actor phase follows each screen pixel across a texel boundary");
var aligned=new LightWindow(w,h){View=barkLight.View};
for(int phase=-1;phase<=2;phase++)
{
    var icon=new Cutout(55,57,1,1,dx:phase,dy:phase);
    icon.Paint(55,56);
    aligned.Actors=new[]{icon};
    solo.RenderLive(aligned);
    var fix=aligned.Patch;
    if(phase==0)
    {
        Check(fix.Width==0,"aligned pose discards a previously active pixel patch");
        continue;
    }
    int pixelX=(55-fix.X)*4+phase,pixelY=(56-fix.Y)*4+phase;
    Check(Enumerable.Range(0,fix.Width*fix.Height).All(i=>{
        bool on=(uint)(i%fix.Width-pixelX)<4 && (uint)(i/fix.Width-pixelY)<4;
        return ((fix.Emit[i]&0xffffff)==0)==on;
    }),"only the exact 4x4 silhouette loses additive light at offset "+phase);
}
var leafOwner=new int[n];var leafRgb=new byte[n*3];
for(int y=25;y<61;y++)for(int x=30;x<72;x++)
{
    int i=y*w+x;
    leafOwner[i]=1;
    Array.Fill(leafRgb,(byte)((x-48)*(x-48)+(y-43)*(y-43)<25?210:48),i*3,3);
}
var leafTest=new Scene(new Frame(w,h,leafRgb,leafOwner,new[]{new Sprite(Kind.Ground,0,0,w,h),
    new Sprite(Kind.Canopy,30,25,42,36)},Array.Empty<Vector2>()));
Check(leafTest.Normal[43*w+43].X<0 && leafTest.Normal[43*w+53].X>0 &&
    leafTest.Normal[38*w+48].Z>0 && leafTest.Normal[48*w+48].Z<0 &&
    leafTest.Normal.All(v=>Math.Abs(v.Length()-1)<.001f),"painted leaf clusters have their own rounded normals");
Check(leafTest.Normal[44*w+29]==Vector3.UnitZ,"tree relief never spreads into the ground");
