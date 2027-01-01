using StardewPBR;
using System.Diagnostics;

if(args.Length==2 && args[0]=="--stair-survey")
{
    SpriteWorldChecks.SurveyStairs(args[1],Check);
    return;
}
if(args.Length==2 && args[0] is "--town-survey" or "--forest-survey" or "--farm-survey" or "--backwoods-survey" or "--mountain-survey")
{
    SpriteWorldChecks.SurveyMap(args[1],Check,args[0][2..^"-survey".Length]);
    return;
}
if(args.Contains("--composite-check") || args.Contains("--composite-bench"))
{
    CompositeChecks.Hardware(Check,args.Contains("--composite-bench"));
    return;
}

if(args.Length>0 && args[0]=="--transport-study")
{
    CompositeChecks.Hardware(Check,false,args[1..]);
    return;
}

if(args.Contains("--panel-check"))
{
    CompositeChecks.Hardware(Check,false,panelsOnly:true);
    return;
}

if(args.Contains("--gpu-check") || args.Contains("--frame-check"))
{
    var failures=new List<string>();
    void Audit(bool ok,string label)
    {
        if(ok){Check(true,label);return;}
        failures.Add(label);
        Console.WriteLine("FAIL "+label);
    }
    TriangleChecks.Hardware(Audit);
    CompositeChecks.Hardware(Audit,false,timings:args.Contains("--timings"),framesOnly:args.Contains("--frame-check") && !args.Contains("--gpu-check"));
    if(failures.Count>0)throw new Exception(string.Join(Environment.NewLine,failures));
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

static void Check(bool ok,string label)
{
    if(!ok)throw new Exception(label);
    Console.WriteLine("PASS "+label);
}

// Keep named calls so a missing test is a compile error. The same
// delegates are used for a focused run and the full release gate.
Action<Action<bool,string>>[] suites=
{
    ArchitectureChecks.Run,
    DeveloperChecks.Run,
    SpriteWorldChecks.Run,
    ConnectedCourseChecks.Run,
    TriangleChecks.Run,
    CompositeChecks.Controls,
    WorldNotesChecks.Run,
    SpriteInventoryChecks.Run,
    NativeShadowChecks.Run,
    ShoreTileChecks.Run,
    UnderwaterChecks.Run,
    LakeBedChecks.Run,
    TerrainSpriteChecks.Run,
    CliffLibraryChecks.Run,
    NoteGeometryChecks.Run,
    ActorCoverageChecks.Run,
    ActorVolumeChecks.Run,
    CritterChecks.Run,
    PropChecks.Run,
    ResourceReviewChecks.Run,
    GeometryTests.Run,
    PlaceableChecks.Run,
    LandmarkChecks.Run,
    ShadowGapChecks.Run,
    MineLobbyChecks.Run,
    DungeonChecks.Run,
    BeachPierChecks.Run,
    SewerChecks.Run,
    GuildChecks.Run,
    FieldOfficeChecks.Run,
    BackwoodsChecks.Run,
    RailStationChecks.Run,
    MuseumChecks.Run,
    RailBluffChecks.Run,
    SaloonChecks.Run,
    ManorRoomChecks.Run,
    ShopRoomChecks.Run,
    CenterRoomChecks.Run,
    WizardRoomChecks.Run,
    AnimalRoomChecks.Run,
    PerimeterChecks.Run,
    ReviewFixtureChecks.Run,
    ScienceRoomChecks.Run,
    GlassRoomChecks.Run,
    TradesRoomChecks.Run,
    IceFestivalChecks.Run,
    MazeChecks.Run,
    SummitChecks.Run,
    TunnelChecks.Run,
    TownFormChecks.Run,
    TownStreetChecks.Run,
    TownDetailChecks.Run,
    TownReviewChecks.Run,
    TheaterChecks.Run,
    TownUpgradeChecks.Run,
    RegionalFormChecks.Run,
    RanchChecks.Run,
    IslandArchitectureChecks.Run,
    CalderaForgeChecks.Run,
    SwampChecks.Run,
    IslandTreehouseChecks.Run,
    WoodlandChecks.Run,
    DesertArchitectureChecks.Run,
    MarketChecks.Run,
    ResortChecks.Run,
    FestivalChecks.Run,
    PublicSceneryChecks.Run,
    FurnitureGeometryChecks.Run,
    IndoorChecks.Run,
    LanternMotionChecks.Run,
    TransportChecks.Run,
    RailChecks.Run,
    IslandBridgeChecks.Run,
    LiveRayChecks.Run,
    PlotChecks.Run,
    ReadbackChecks.Run,
    CombinedChecks.Run,
    ProfileChecks.Run,
    CliffTests.Run,
    IslandApronChecks.Run,
    GrassTurnChecks.Run,
    ContourChecks.Run,
    WorldChecks.Run,
    GateChecks.Run,
    ContinuityTests.Run,
    MenuReliefChecks.Run,
    TreeChecks.Run,
    OrbitColorTests.Run,
    ArchitecturalReliefChecks.Run,
    GroundReliefChecks.Run,
    FarmGroundChecks.Run,
    ObjectAssetChecks.Run,
    OrbitWalkTests.Run,
    ApertureTests.Run,
    TerrainTests.Run,
    DesertCliffChecks.Run,
    RampChecks.Run,
    BridgeChecks.Run,
    SkyTests.Run,
    RiverbankChecks.Run,
    GameplayChecks.Run
};
string SuiteName(Delegate run)=>run.Method.DeclaringType!.Name;
if(args is ["--list"])
{
    foreach(var run in suites)Console.WriteLine(SuiteName(run));
    return;
}
bool verbose=args.Contains("--verbose");
var options=args.Where(a=>a!="--verbose").ToArray();
if(options.Length>0)
{
    if(options is not ["--suite",var selected])
        throw new ArgumentException("Usage: [--list | --suite <name>] [--verbose]");
    suites=suites.Where(run=>SuiteName(run).Equals(selected,StringComparison.OrdinalIgnoreCase)).ToArray();
    if(suites.Length==0)throw new ArgumentException($"Unknown suite '{selected}'. Use --list.");
}

var total=Stopwatch.StartNew();
int count=0;
foreach(var run in suites)
{
    int start=count;
    string name=SuiteName(run);
    var clock=Stopwatch.StartNew();
    try
    {
        run((ok,label)=>{
            if(!ok)throw new Exception(label);
            count++;
            if(verbose)Console.WriteLine("PASS "+label);
        });
    }
    catch(Exception error)
    {
        Console.Error.WriteLine($"FAIL {name} after {count-start} checks. {error}");
        Environment.ExitCode=1;
        return;
    }
    Console.WriteLine($"{name,-36} {count-start,5} checks   {clock.ElapsedMilliseconds,6} ms");
}
Console.WriteLine($"PASS {count} checks in {suites.Length} suites ({total.Elapsed.TotalSeconds:F2} s)");
