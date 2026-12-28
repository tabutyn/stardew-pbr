using System.Buffers.Binary;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace TerrainSurveyCheck;
public sealed class Probe : Mod
{
    string saveSlot="";
    ulong saveId;
    string assetsFile="",windowsFile="";
    readonly Queue<Job> jobs=new();
    string output="";
    int stage;
    int captured,failed;
    Season? season;
    bool verifySurface,verifyFallback,verifyCamera,allCameraWindows,applyGuides,restoredTerrain,compareMaps;
    int limit=16;
    Assembly mod=null!;
    record Job(GameLocation Location,string Key,int X,int Y,int W,int H,int FullWidth,int FullHeight,int FarmLayout);
    record Map(string Name,string Key,int Width,int Height,bool Outdoors);
    static object? Value(object subject,string name)=>
        HarmonyLib.AccessTools.Field(subject.GetType(),name)?.GetValue(subject) ??
        HarmonyLib.AccessTools.Property(subject.GetType(),name)?.GetValue(subject);
    static MethodInfo Method(object subject,string name)=>HarmonyLib.AccessTools.Method(subject.GetType(),name);
    Type T(string name)=>mod.GetType("StardewPBR."+name)!;
    static int I(object subject,string name)=>(int)Value(subject,name)!;

    public override void Entry(IModHelper helper)
    {
        if(Environment.GetEnvironmentVariable("PBR_MAP_SURVEY") is not {Length:>0} folder ||
           Environment.GetEnvironmentVariable("PBR_SURVEY_OFFLINE_GAME") is not {Length:>0} game ||
           Environment.GetEnvironmentVariable("PBR_SURVEY_OFFLINE_SAVES") is not {Length:>0} saves ||
           Environment.GetEnvironmentVariable("PBR_SURVEY_SAVE") is not {Length:>0} slot ||
           !Directory.Exists(folder) || Path.GetFileName(slot)!=slot ||
           !SamePath(Constants.GamePath,game) || !SamePath(Constants.SavesPath,saves) ||
           !ulong.TryParse(slot.Split('_').Last(),out saveId) ||
           !File.Exists(Path.Combine(saves,slot,slot)))return;
        output=Path.GetFullPath(folder);
        saveSlot=slot;
        verifySurface=Environment.GetEnvironmentVariable("PBR_SURVEY_VERIFY_SURFACE")=="1";
        verifyFallback=Environment.GetEnvironmentVariable("PBR_SURVEY_VERIFY_FALLBACK")=="1";
        var cameraWindows=Environment.GetEnvironmentVariable("PBR_SURVEY_VERIFY_CAMERA");
        verifyCamera=cameraWindows is "1" or "all";
        allCameraWindows=cameraWindows=="all";
        applyGuides=Environment.GetEnvironmentVariable("PBR_SURVEY_APPLY_GUIDES")=="1";
        restoredTerrain=Environment.GetEnvironmentVariable("PBR_SURVEY_RESTORED_MAPS")=="1";
        compareMaps=restoredTerrain && Environment.GetEnvironmentVariable("PBR_SURVEY_COMPARE_MAPS")=="1";
        assetsFile=Environment.GetEnvironmentVariable("PBR_SURVEY_EXTRA_MAPS")??"";
        windowsFile=Environment.GetEnvironmentVariable("PBR_SURVEY_WINDOWS")??"";
        if(Environment.GetEnvironmentVariable("PBR_SURVEY_SEASON") is string requested &&
           Enum.TryParse<Season>(requested,true,out var parsed) && Enum.IsDefined(typeof(Season),parsed))
            season=parsed;
        if(int.TryParse(Environment.GetEnvironmentVariable("PBR_SURVEY_WINDOW_LIMIT"),out int count))
            limit=Math.Clamp(count,1,32);
        helper.Events.GameLoop.UpdateTicked+=Step;
    }

    static bool SamePath(string a,string b)=>string.Equals(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
        OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);

    void Step(object? sender,UpdateTickedEventArgs e)
    {
        try
        {
            if(stage==0)
            {
                if(e.Ticks<70 || Game1.activeClickableMenu is not TitleMenu)return;
                stage=1;SaveGame.Load(saveSlot);Game1.exitActiveMenu();
                return;
            }
            if(stage==1 && Context.IsWorldReady)
            {
                if(Game1.uniqueIDForThisGame!=saveId)throw new InvalidDataException("Wrong offline save.");
                Game1.options.pauseWhenOutOfFocus=false;
                if(season is Season selected)Game1.season=selected;
                var info=Helper.ModRegistry.Get("BallRoller.StardewPBR")!;
                mod=Value(info,"Mod")!.GetType().Assembly;
                Catalog();
                stage=2;
            }
            if(stage!=2 || !Context.IsWorldReady)return;
            if(captured>=limit || !jobs.TryDequeue(out var job))
            {
                File.WriteAllText(Path.Combine(output,"finished.txt"),
                    $"Captured {captured-failed} windows, {jobs.Count+failed} remaining. Failed {failed}.");
                Game1.game1.Exit();
                stage=3;
                return;
            }
            captured++;
            try{Capture(job);}
            catch(Exception error)
            {
                failed++;
                var line=job.Key+" "+job.X+","+job.Y+" "+error.GetBaseException();
                File.AppendAllText(Path.Combine(output,"errors.txt"),line+Environment.NewLine);
                Monitor.Log(line,LogLevel.Warn);
            }
        }
        catch(Exception error)
        {
            File.WriteAllText(Path.Combine(output,"fatal.txt"),error.ToString());
            Monitor.Log(error.ToString(),LogLevel.Error);
            Game1.game1.Exit();
            stage=3;
        }
    }

    void Catalog()
    {
        var filter=(Environment.GetEnvironmentVariable("PBR_SURVEY_LOCATIONS")??"").Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keys=(Environment.GetEnvironmentVariable("PBR_SURVEY_ASSETS")??"").Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catalog=new List<Map>();
        var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var locations=Game1.locations.AsEnumerable().Select(loc=>(Location:loc,Layout:Game1.whichFarm)).ToList();
        if(Environment.GetEnvironmentVariable("PBR_SURVEY_VARIANTS")=="1")
        {
            int prior=Game1.whichFarm;
            var layouts=new[]{"Farm_Fishing","Farm_Foraging","Farm_Mining","Farm_Combat",
                "Farm_FourCorners","Farm_Island","Farm_Ranching"};
            try
            {
                for(int i=0;i<layouts.Length;i++)
                {
                    Game1.whichFarm=i+1;
                    locations.Add((new Farm("Maps/"+layouts[i],"Farm"),i+1));
                }
            }
            finally {Game1.whichFarm=prior;}
            foreach(var entry in new[]{
                ("Beach-NightMarket","BeachNightMarket"),("Mountain-BridgeFixed","Mountain"),
                ("Forest-FlowerFestival","Forest"),("Forest-FlowerFestival2","Forest"),
                ("Forest-IceFestival","Forest"),("Forest-IceFestival2","Forest"),
                ("Desert-Festival","Desert"),("Town-EggFestival","Town"),("Town-EggFestival2","Town"),
                ("Town-Fair","Town"),("Town-Fair2","Town"),("Town-Christmas","Town"),("Town-Christmas2","Town"),
                ("Town-Halloween","Town"),("Town-Halloween2","Town")})
                locations.Add((new GameLocation("Maps/"+entry.Item1,entry.Item2),prior));
        }
        if(!string.IsNullOrWhiteSpace(assetsFile))
        {
            foreach(var line in File.ReadLines(assetsFile))
            {
                if(string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))continue;
                var fields=line.Split('\t',2,StringSplitOptions.TrimEntries);
                if(fields.Length!=2 || !fields[0].StartsWith("Maps/",StringComparison.OrdinalIgnoreCase) ||
                   fields[0].Contains("..",StringComparison.Ordinal) || string.IsNullOrEmpty(fields[1]))
                    throw new InvalidDataException("An extra map needs a map asset followed by its native name.");
                locations.Add((new GameLocation(fields[0],fields[1]),Game1.whichFarm));
            }
        }
        var mineFloors=(Environment.GetEnvironmentVariable("PBR_SURVEY_MINES")??"").Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if(mineFloors.Length!=0)
        {
            locations.Clear();
            if(Environment.GetEnvironmentVariable("PBR_SURVEY_DANGEROUS_MINES")=="1")
            {
                Game1.netWorldState.Value.MinesDifficulty=1;
                Game1.netWorldState.Value.SkullCavesDifficulty=1;
            }
        }
        foreach(string number in mineFloors)
        {
            if(!int.TryParse(number,out int floor) || (floor is <1 or >999) && floor!=MineShaft.quarryMineShaft)
                throw new InvalidDataException("Select a numbered floor or the native quarry shaft.");
            locations.Add((MineShaft.GetMine($"UndergroundMine{floor}"),Game1.whichFarm));
        }

        var volcanoFloors=(Environment.GetEnvironmentVariable("PBR_SURVEY_VOLCANO_LEVELS")??"").Split(',',
            StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(volcanoFloors.Length>0)
        {
            locations.Clear();
            foreach(string number in volcanoFloors)
            {
                if(!int.TryParse(number,out int level) || level is <0 or >9)
                    throw new InvalidDataException("Volcano floor must be from 0 through 9.");
                locations.Add((VolcanoDungeon.GetLevel($"VolcanoDungeon{level}"),Game1.whichFarm));
            }
        }

        foreach(var (loc,layout) in locations.OrderBy(pair=>pair.Location.mapPath.Value,StringComparer.Ordinal))
        {
            if(string.IsNullOrEmpty(loc.mapPath.Value))continue;
            string key=loc.mapPath.Value.Replace('\\','/').ToLowerInvariant();
            if(filter.Count!=0 && !filter.Contains(loc.Name) || keys.Count!=0 && !keys.Contains(key))continue;
            try
            {
                if(loc is VolcanoDungeon)key+="/"+loc.Name.ToLowerInvariant();
                else if(loc is not MineShaft)loc.reloadMap();
                if(compareMaps && season.HasValue && loc.IsOutdoors)loc.updateSeasonalTileSheets();
                var before=compareMaps?MapData(loc):null;
                if(restoredTerrain)RestoreTerrain(loc);
                if(season.HasValue && loc.IsOutdoors)loc.updateSeasonalTileSheets();
                if(before!=null)
                    File.WriteAllText(Path.Combine(output,Uri.EscapeDataString(key)+".tiles.json"),
                        JsonSerializer.Serialize(new{before,after=MapData(loc)}));
                if(loc.Map==null || loc.Map.DisplayWidth<=0 || loc.Map.DisplayHeight<=0)continue;
                int w=loc.Map.DisplayWidth/4,h=loc.Map.DisplayHeight/4;
                catalog.Add(new(loc.Name,key,w,h,loc.IsOutdoors));
                if(!targets.Add(key))continue;
                if(!string.IsNullOrWhiteSpace(windowsFile))
                {
                    foreach(var (x,y,cropWidth,cropHeight) in CustomWindows(key,w,h))
                    {
                        var job=new Job(loc,key,x,y,cropWidth,cropHeight,w,h,layout);
                        if(!File.Exists(WindowPath(job)))jobs.Enqueue(job);
                    }
                    continue;
                }
                // Use the same window dimensions as terrain-only capture.
                // The Forest editor captures its entire map in one frame.
                var captureWindow=HarmonyLib.AccessTools.Method(T("Capture"),"Window").Invoke(null,new object[]{loc,true})!;
                int width=I(captureWindow,"Width"),height=I(captureWindow,"Height");
                var rowStarts=Windows(h,height);
                var colStarts=Windows(w,width);
                bool firstWindow=verifySurface || verifyFallback || verifyCamera && !allCameraWindows;
                foreach(int y in firstWindow?rowStarts.Take(1):rowStarts)
                foreach(int x in firstWindow?colStarts.Take(1):colStarts)
                    {
                    var job=new Job(loc,key,x,y,width,height,w,h,layout);
                    if(!File.Exists(WindowPath(job)))jobs.Enqueue(job);
                }
            }
            catch(Exception error)
            {
                File.AppendAllText(Path.Combine(output,"catalog-errors.txt"),loc.Name+" "+error.GetBaseException().Message+Environment.NewLine);
            }
        }
        File.WriteAllText(Path.Combine(output,"catalog.json"),JsonSerializer.Serialize(catalog,new JsonSerializerOptions{WriteIndented=true}));
        Monitor.Log($"Found {catalog.Count} native location maps, surveying {jobs.Count} windows.",LogLevel.Info);
    }

    IEnumerable<(int X,int Y,int W,int H)> CustomWindows(string key,int width,int height)
    {
        var origins=new HashSet<(int X,int Y)>();
        foreach(string line in File.ReadLines(windowsFile))
        {
            if(string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))continue;
            string[] parts=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=5)throw new InvalidDataException("A survey window needs a map asset, X, Y, width and height.");
            if(!parts[0].Equals(key,StringComparison.OrdinalIgnoreCase))continue;
            var values=parts.Skip(1).Select(s=>int.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            int x=values[0],y=values[1],w=values[2],h=values[3];
            if(values.Any(v=>v<0 || v%16!=0) || w<16 || h<16 || w>width || h>height ||
                x>width-w || y>height-h || !origins.Add((x,y)))
                throw new InvalidDataException($"Invalid or repeated aligned survey window for {key} at ({x},{y}).");
            yield return (x,y,w,h);
        }
    }

    static IEnumerable<int> Windows(int size,int width)
    {
        for(int start=0;;start+=width-256)
        {
            int x=Math.Min(start,size-width);
            yield return x;
            if(x+width>=size)yield break;
        }
    }

    object MapData(GameLocation location)
    {
        var map=location.Map;
        var layers=map.Layers.Where(layer=>layer.Id!="Paths").Select(layer=>new {
            layer.Id,layer.LayerWidth,layer.LayerHeight,
            tiles=Enumerable.Range(0,layer.LayerWidth*layer.LayerHeight).Select(i=>
            {
                var cell=layer.Tiles[i%layer.LayerWidth,i/layer.LayerWidth];
                if(cell is xTile.Tiles.AnimatedTile animation && animation.TileFrames.Length>0)
                    cell=animation.TileFrames[0];
                return cell==null?null:new{cell.TileIndex,cell.TileSheet.ImageSource};
            }).ToArray()}).ToArray();
        var read=HarmonyLib.AccessTools.Method(T("MapTerrain"),"Read");
        var terrain=read.Invoke(null,new object?[]{location,map.DisplayWidth/4,map.DisplayHeight/4,0,0,null,false,false});
        return new{layers,terrain};
    }

    // Exercise the native map overlays without advancing the copied save.
    static void RestoreTerrain(GameLocation location)
    {
        switch(location)
        {
            case Forest forest:forest.removeSewerTrash();break;
            case Mountain mountain:Method(mountain,"restoreBridge").Invoke(mountain,null);break;
            case IslandNorth north:north.ApplyIslandTraderHut();break;
            case IslandSouth south:south.ApplyResortRestore();break;
            case {Name:"Backwoods"}:
                const string flag="communityUpgradeShortcuts";
                var mail=Game1.MasterPlayer.mailReceived;
                bool needed=!mail.Contains(flag);
                if(needed)mail.Add(flag);
                try {location.MakeMapModifications(true);}
                finally {if(needed)mail.Remove(flag);}
                break;
        }
    }

    string WindowPath(Job job)=>Path.Combine(output,$"{Uri.EscapeDataString(job.Key)}.{job.X}.{job.Y}.bin");

    void VerifySurface(Job job,object frame,object native)
    {
        bool fromCapture=job.Location is MineShaft or VolcanoDungeon;
        var key=fromCapture?HarmonyLib.AccessTools.Method(T("LiveLighting"),"TerrainMap").Invoke(null,new object[]{job.Location,"probe"})!:
            Activator.CreateInstance(T("TerrainMapKey"),job.Key)!;
        string? contourSeason=season?.ToString().ToLowerInvariant();
        var seed=HarmonyLib.AccessTools.Method(T("ElevationFiles"),"Seed").Invoke(null,new[]{key,contourSeason})!;
        if(fromCapture)
            seed=HarmonyLib.AccessTools.Method(T("CliffTracing"),"SurveyCapture")
                .Invoke(null,new[]{seed,native,Value(native,"Terrain")})!;
        float Datum(object front)=>Value(front,"TargetHeight") is float saved?saved:
            I(Value(front,"Edge")!,"Y")*4-(float)Value(front,"CrestGuide")!;
        var sourceHeights=(float[])Value(native,"Height")!;
        float scale=(float)Value(Value(frame,"Reconstruction")!,"ZScale")!;

        object Build(object edits)
        {
            var copy=frame.GetType().GetMethod("<Clone>$")!.Invoke(frame,null)!;
            HarmonyLib.AccessTools.Property(copy.GetType(),"ElevationEdits").SetValue(copy,edits);
            return Activator.CreateInstance(T("Scene"),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                null,new[]{copy},null)!;
        }

        bool initial=sourceHeights.SequenceEqual((float[])Value(Build(seed),"Height")!);
        if(!initial)throw new InvalidDataException("An untouched survey changed native elevations.");

        var fronts=((Array)Value(seed,"Fronts")!).Cast<object>()
            .Where(mark=>Value(mark,"CrestGuide") is float top && Value(mark,"ToeGuide") is float bottom &&
                bottom-top>=12 && Datum(mark) is >=6 and <=128 &&
                top>job.Y && bottom<=job.Y+job.H-4 &&
                I(Value(mark,"Edge")!,"X")*4>=job.X+16 && I(Value(mark,"Edge")!,"X")*4<=job.X+job.W-36)
            .ToArray();

        int count=0,changed=0,wallCount=0,pinned=0,verifiedX=0;
        float target=0,verifiedRow=0;
        int focusX=job.X+job.W/2;
        int? focusY=null;
        string[]? focus=Environment.GetEnvironmentVariable("PBR_SURVEY_CREST_NEAR")?.Split(',');
        if(focus is {Length:2} && int.TryParse(focus[0],out int requestedX) && int.TryParse(focus[1],out int requestedY))
        {
            focusX=requestedX;
            focusY=requestedY;
        }
        float Distance(object mark)=>Math.Abs(I(Value(mark,"Edge")!,"X")*4-focusX)+
            (focusY is int row?Math.Abs((float)Value(mark,"CrestGuide")!-row):0);
        var setType=typeof(HashSet<>).MakeGenericType(T("CliffEdge"));
        foreach(var start in fronts.OrderBy(Distance).Take(12))
        {
            int first=I(Value(start,"Edge")!,"X");
            float crest=(float)Value(start,"CrestGuide")!,toe=(float)Value(start,"ToeGuide")!;
            var course=fronts.Where(mark=>I(Value(mark,"Edge")!,"X")>=first && I(Value(mark,"Edge")!,"X")<first+5 &&
                Math.Abs((float)Value(mark,"CrestGuide")!-crest)<=8 &&
                Math.Abs((float)Value(mark,"ToeGuide")!-toe)<=8).ToArray();
            if(course.Length<3)continue;
            var selected=Activator.CreateInstance(setType)!;
            var add=setType.GetMethod("Add")!;
            foreach(var mark in course)add.Invoke(selected,new[]{Value(mark,"Edge")});
            var edges=course.Select(mark=>Value(mark,"Edge")!).ToHashSet();
            target=Datum(start)+8;
            var retargeted=Method(seed,"RetargetCrests").Invoke(seed,new[]{selected,target})!;
            var preview=Build(retargeted);
            var land=Value(preview,"Terrain")!;
            var walls=((System.Collections.IEnumerable)Value(land,"AuthoredWalls")!).Cast<object>().ToArray();
            var art=((Array)Value(seed,"Stencils")!).Cast<object>()
                .Where(piece=>edges.Contains(Value(piece,"Edge")!) && Convert.ToInt32(Value(piece,"Line"))==0)
                .Select(piece=>(AX:I(piece,"AX"),AY:I(piece,"AY"),BX:I(piece,"BX"),BY:I(piece,"BY"))).ToArray();
            bool Anchor(V3 point)
            {
                if(MathF.Abs(point.Z*scale-target)>.02f)return false;
                float x=point.X+job.X,y=point.Y-point.Z+job.Y;
                foreach(var (ax,ay,bx,by) in art)
                {
                    if(ax==bx || x<Math.Min(ax,bx) || x>Math.Max(ax,bx))continue;
                    float row=ay+(by-ay)*(x-ax)/(bx-ax);
                    if(MathF.Abs(row-y)<.025f)return true;
                }
                if(!fromCapture || art.Length!=0)return false;
                return course.Any(mark=>
                {
                    int left=I(Value(mark,"Edge")!,"X")*4;
                    float row=(float)Value(mark,"CrestGuide")!+Convert.ToSingle(Value(mark,"CrestNudge"));
                    return x>=left && x<=left+4 && MathF.Abs(y-row)<=1.5f;
                });
            }
            pinned=walls.Count(wall=>Anchor((V3)Value(wall,"A")!) || Anchor((V3)Value(wall,"B")!));
            if(pinned==0)continue;

            var files=Activator.CreateInstance(T("ElevationFiles"),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                null,new object?[]{Path.Combine(output,"terrain-proof"),null,false},null)!;
            var baseline=fromCapture?HarmonyLib.AccessTools.Field(T("ElevationEdits"),"Empty").GetValue(null)!:seed;
            if(fromCapture)
            {
                var saved=Method(files,"Update").Invoke(files,new[]{key,"probe",job.Location.Name,baseline,seed,contourSeason})!;
                var savedPreview=Method(files,"Read").Invoke(files,new[]{key,"probe",job.Location.Name,contourSeason})!;
                if(!(bool)Method(saved,"SameGeometry").Invoke(saved,new[]{savedPreview})! ||
                    !sourceHeights.SequenceEqual((float[])Value(Build(savedPreview),"Height")!))
                    throw new InvalidDataException("Importing a generated layout changed its native height.");
                seed=savedPreview;
            }
            var written=Method(files,"Update").Invoke(files,new[]{key,"probe",job.Location.Name,seed,retargeted,contourSeason})!;
            var reopened=Method(files,"Read").Invoke(files,new[]{key,"probe",job.Location.Name,contourSeason})!;
            if(!(bool)Method(written,"SameGeometry").Invoke(written,new[]{reopened})!)
                throw new InvalidDataException("The stored crest changed when it was read back.");
            var a=(float[])Value(preview,"Height")!;
            var b=(float[])Value(Build(reopened),"Height")!;
            if(!a.SequenceEqual(b))throw new InvalidDataException("The saved crest rebuilt a different height field.");
            changed=a.Zip(sourceHeights).Count(pair=>MathF.Abs(pair.First-pair.Second)>.01f);
            if(changed==0)throw new InvalidDataException("A retargeted crest produced no elevation change.");
            count=course.Length;
            wallCount=walls.Length;
            verifiedX=first*4;
            verifiedRow=crest;
            break;
        }
        if(pinned==0)throw new InvalidDataException("No painted crest held its source row at the selected height.");
        var result=new {Map=job.Key,job.X,job.Y,initial,crestX=verifiedX,crestRow=verifiedRow,
            selected=count,target,wallCount,pinned,changed,rebuildMatches=true};
        File.WriteAllText(WindowPath(job)+".surface.json",JsonSerializer.Serialize(result));
    }

    void VerifyFallback(Job job,object scene,object land)
    {
        var empty=HarmonyLib.AccessTools.Field(T("ElevationEdits"),"Empty").GetValue(null)!;
        var scan=HarmonyLib.AccessTools.Method(T("CliffTracing"),"SurveyCapture");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var guide=scan.Invoke(null,new[]{empty,scene,land})!;
        double elapsed=clock.Elapsed.TotalMilliseconds;
        var merged=scan.Invoke(null,new[]{guide,scene,land})!;
        var edges=(Array)Value(guide,"Edges")!;
        var fronts=((Array)Value(guide,"Fronts")!).Cast<object>().ToArray();
        var sides=(Array)Value(guide,"SingleEdges")!;
        var blank=Method(guide,"Authored").Invoke(guide,null)!;
        if(edges.Length!=((Array)Value(guide,"NativeGuides")!).Length ||
           (bool)Value(blank,"HasEdits")! ||
           !(bool)Method(guide,"SameGeometry").Invoke(guide,new[]{merged})!)
            throw new InvalidDataException("A fallback scan produced an active or unstable terrain edit.");
        var result=new {Map=job.Key,Location=job.Location.Name,job.X,job.Y,edges=edges.Length,sides=sides.Length,
            milliseconds=Math.Round(elapsed,2),crests=fronts.Count(front=>Value(front,"CrestGuide")!=null),
            bases=fronts.Count(front=>Value(front,"ToeGuide")!=null),
            sheets=job.Location.Map.TileSheets.Select(sheet=>new{sheet.ImageSource,sheet.SheetWidth,sheet.SheetHeight})};
        File.WriteAllText(WindowPath(job)+".fallback.json",JsonSerializer.Serialize(result));
        if(Environment.GetEnvironmentVariable("PBR_SURVEY_EXPORT_GUIDES")=="1")
            File.WriteAllText(WindowPath(job)+".guides.json",JsonSerializer.Serialize(
                new {Fronts=Value(guide,"Fronts"),Stencils=Value(guide,"Stencils")}));
    }

    void VerifyCamera(Job job,object frame,object scene,object land)
    {
        int width=I(scene,"W"),height=I(scene,"H");
        var calibration=Value(frame,"Reconstruction")!;
        float pitch=(float)Value(calibration,"Pitch")!;
        var lens=HarmonyLib.AccessTools.Method(T("OrbitLens"),"FromGame")
            .Invoke(null,new object[]{width,height,V2.Zero,V3.Zero});
        var pixels=new uint[width*height];
        var display=Enum.Parse(T("DisplayMode"),"Lit");
        var mesh=HarmonyLib.AccessTools.Method(T("Survey"),"Prepare").Invoke(null,new[]{scene});

        object Render(float yaw,float angle,object? camera,string label,uint[] target,bool paint)
        {
            var orbit=Activator.CreateInstance(T("Orbit"),yaw,angle);
            var survey=Activator.CreateInstance(T("Survey"),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                null,new[]{width,height,orbit,false,target,null,camera,mesh,paint,calibration,false,display},null)!;
            Method(survey,"Draw").Invoke(survey,new[]{scene,null,null});
            var bytes=new byte[target.Length*sizeof(uint)];
            Buffer.BlockCopy(target,0,bytes,0,bytes.Length);
            File.WriteAllBytes(WindowPath(job)+$".{label}.rgba",bytes);
            return survey;
        }

        var atGame=Render(0,pitch,lens,"0",pixels,true);
        Render(36,55,null,"36",pixels,true);
        if(allCameraWindows)Render(324,55,null,"324",pixels,true);
        var pick=Method(atGame,"SurfaceAt").CreateDelegate<Func<int,int,V3?>>(atGame);
        var matte=Method(land,"OrbitBackdropAt").CreateDelegate<Func<int,int,bool>>(land);
        var face=Method(scene,"CliffFace").CreateDelegate<Func<int,bool>>(scene);
        var water=Method(land,"Visible").CreateDelegate<Func<int,bool>>(land);
        var ground=(bool[])Value(scene,"Ground")!;
        var heights=(float[])Value(scene,"Height")!;
        var jungle=Value(Value(frame,"World")!,"Jungle") as Array;
        // The terrain backdrop can sit behind a real AlwaysFront crown.
        // Its own visible depth must match the modeled canopy.
        var crownMask=jungle?.Cast<object>().Select(p=>p.ToString()=="Crown").ToArray();
        var expected=new int[5];var matched=new int[5];
        var wallMisses=new Dictionary<(int X,int Y),int>();
        var mismatches=new List<(int X,int Y,int Kind,float Expected,float? Picked)>();
        for(int y=1;y<height;y+=2)
        for(int x=1;x<width;x+=2)
        {
            int i=y*width+x;
            int kind=crownMask?[i]==true?4:matte(x,y)?0:face(i)?1:water(i)?2:ground[i]?3:-1;
            if(kind<0)continue;
            expected[kind]++;
            var hit=pick(x,y);
            if(kind==0?hit==null:hit is V3 point && MathF.Abs(point.Z-heights[i])<.05f)matched[kind]++;
            else
            {
                if(kind==1)
                {
                    var tile=((x+job.X)/16,(y+job.Y)/16);
                    wallMisses[tile]=wallMisses.GetValueOrDefault(tile)+1;
                }
                if(allCameraWindows)mismatches.Add((job.X+x,job.Y+y,kind,heights[i],hit?.Z));
            }
        }
        var result=new {Map=job.Key,job.X,job.Y,Width=width,Height=height,
            matte=matched[0],matteExpected=expected[0],wall=matched[1],wallExpected=expected[1],
            water=matched[2],waterExpected=expected[2],ground=matched[3],groundExpected=expected[3],
            crown=matched[4],crownExpected=expected[4],
            wallMisses=wallMisses.OrderByDescending(p=>p.Value)
                .Select(p=>new {p.Key.X,p.Key.Y,Count=p.Value})};
        File.WriteAllText(WindowPath(job)+".camera.json",JsonSerializer.Serialize(result));
        if(allCameraWindows)
        {
            var rgb=(byte[])Value(frame,"Rgb")!;
            var sourceOwner=(int[])Value(frame,"Owner")!;
            var terrainFaces=(byte[])Value(land,"face")!;
            var sourceTiles=(Array)Value(land,"tiles")!;
            var level=Method(land,"Level").CreateDelegate<Func<int,int,int>>(land);
            int columns=(width+15)/16;
            File.WriteAllText(WindowPath(job)+".camera-errors.json",JsonSerializer.Serialize(
                mismatches.Select(p=>{
                    int x=p.X-job.X,y=p.Y-job.Y,i=y*width+x,ink=i*3;
                    object tile=sourceTiles.GetValue(y/16*columns+x/16)!;
                    return new {p.X,p.Y,p.Kind,p.Expected,p.Picked,
                        SourceRgb=rgb[ink]<<16 | rgb[ink+1]<<8 | rgb[ink+2],
                        SourceOwner=sourceOwner[i],Jungle=jungle?.GetValue(i)?.ToString(),
                        Face=terrainFaces[i],Level=level(x,y),NativeWalk=Value(tile,"NativeWalk")};
                })));
            if(Value(frame,"ElevationEdits") is { } edits)
                File.WriteAllText(WindowPath(job)+".camera-guides.json",JsonSerializer.Serialize(
                    new {Stencils=Value(edits,"Stencils"),Stairs=Value(edits,"Stairs")}));
            if(Environment.GetEnvironmentVariable("PBR_SURVEY_GROUND_MESH")=="1" &&
                mesh!=null && Value(mesh,"Ground") is System.Collections.IEnumerable patches)
            {
                float[] Point(object patch,string name)
                {
                    var p=(V3)Value(patch,name)!;
                    return new[]{p.X+job.X,p.Y+job.Y,p.Z};
                }
                var panels=patches.Cast<object>().Select(p=>new[]{
                    Point(p,"A"),Point(p,"B"),Point(p,"C"),Point(p,"D")});
                File.WriteAllText(WindowPath(job)+".ground-mesh.json",JsonSerializer.Serialize(panels));
                if(Value(scene,"Proxies") is Array proxies)
                {
                    var outside=proxies.Cast<object>().Select(p=>{
                        var art=Value(p,"Art")!;
                        return new {X=I(art,"X")+job.X,Y=I(art,"Y")+job.Y,W=I(art,"Width"),H=I(art,"Height"),
                            Design=Value(art,"Design")?.ToString(),Form=Value(p,"Form")?.ToString()};
                    });
                    File.WriteAllText(WindowPath(job)+".proxies.json",JsonSerializer.Serialize(outside));
                }
            }
            if(Value(land,"Ramps") is System.Collections.IEnumerable ramps)
            {
                var flights=ramps.Cast<object>().Select(ramp=>new {
                    Left=I(ramp,"Left")+job.X,Right=I(ramp,"Right")+job.X,
                    Top=I(ramp,"Top")+job.Y,Bottom=I(ramp,"Bottom")+job.Y,
                    Shelf=I(ramp,"Shelf"),Low=I(ramp,"Low"),Board=Value(ramp,"High"),
                    LeftFoot=I(ramp,"LeftFoot") is >0 and int left?left+job.Y:0,
                    RightFoot=I(ramp,"RightFoot") is >0 and int right?right+job.Y:0
                }).ToArray();
                File.WriteAllText(WindowPath(job)+".stairs.json",JsonSerializer.Serialize(flights));
            }
        }

        var settings=Environment.GetEnvironmentVariable("PBR_SURVEY_CLOSEUPS");
        if(string.IsNullOrWhiteSpace(settings))return;
        int stop=0;
        foreach(string line in File.ReadLines(settings))
        {
            if(string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))continue;
            string[] parts=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length!=4)throw new InvalidDataException("A close-up needs a map asset, X, projected Y and height.");
            if(!parts[0].Equals(job.Key,StringComparison.OrdinalIgnoreCase))continue;
            var values=parts.Skip(1).Select(s=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            float x=values[0]-job.X,y=values[1]-job.Y,z=values[2];
            if(x<0 || y<0 || x>=width || y>=height)continue;
            const int viewWidth=640,viewHeight=480;
            var focus=new V3(x,y+z,z);
            var close=Activator.CreateInstance(T("OrbitLens"),viewWidth,viewHeight,focus,
                new V2(viewWidth*.5f,viewHeight*.5f),4f);
            var image=new uint[viewWidth*viewHeight];
            stop++;
            foreach(float angle in new[]{36f,90f,164f})
            {
                Render(angle,35,close,$"detail-{stop}-{angle:0}",image,true);
                Render(angle,35,close,$"shape-{stop}-{angle:0}",image,false);
            }
        }
    }

    void VerifyCaveMouths(Job job,object frame,object scene,object land)
    {
        var profiles=Value(frame,"Profiles")!;
        var mouths=((System.Collections.IEnumerable)Value(profiles,"CliffMouths")!).Cast<object>();
        var tunnels=(IEnumerable<(int X,int Back,int Front,float Floor,float Ceiling,short Shelf)>)
            Value(land,"caveTunnels")!;
        int w=I(scene,"W"),h=I(scene,"H");
        var course=Method(land,"CaveCourse").CreateDelegate<Func<int,bool>>(land);
        var floor=Method(land,"BlocksFloor").CreateDelegate<Func<int,float,bool>>(land);
        var inside=Method(land,"UnderCliffLip").CreateDelegate<Func<int,float,bool>>(land);
        var blocks=Method(scene,"Blocks").CreateDelegate<Func<int,float,int,bool,int,bool>>(scene);
        var summary=mouths.Select(mouth=>{
            int left=I(mouth,"Left"),bottom=I(mouth,"Bottom");
            int fitted=0,slots=0,low=0,roof=0,blockedAtLow=0;
            for(int y=Math.Max(0,bottom-64);y<Math.Min(h,bottom);y++)
            for(int x=Math.Max(0,left);x<Math.Min(w,left+48);x++)
                if(course(y*w+x))fitted++;
            foreach(var span in tunnels.Where(s=>s.X>=left && s.X<left+48))
            for(int y=Math.Max(0,span.Back+1);y<=span.Front && y<h;y++)
            {
                int i=y*w+span.X;
                float probe=(span.Floor+span.Ceiling)*.5f;
                slots++;
                if(inside(i,probe) && !floor(i,probe))low++;
                if(floor(i,span.Ceiling+.01f))roof++;
                if(blocks(i,probe,-1,true,int.MinValue))blockedAtLow++;
            }
            return new {X=left+job.X,Y=bottom+job.Y,mouth=fitted,slots,clearFloor=low,solidRoof=roof,blockedAtLow};
        }).ToArray();
        File.WriteAllText(WindowPath(job)+".cave.json",JsonSerializer.Serialize(summary));
    }

    void Capture(Job job)
    {
        var loc=job.Location;
        GameLocation old=Game1.currentLocation;
        var previous=Game1.viewport;
        int farmLayout=Game1.whichFarm;
        object? frame=null;
        try
        {
            Game1.currentLocation=loc;
            Game1.whichFarm=job.FarmLayout;
            if(loc is VolcanoDungeon)loc.resetForPlayerEntry();
            Game1.viewport.X=4*(job.X+job.W/2)-Game1.viewport.Width/2;
            Game1.viewport.Y=4*(job.Y+job.H/2)-Game1.viewport.Height/2;
            loc.Map.LoadTileSheets(Game1.mapDisplayDevice);
            var warn=(Action<string>)(msg=>Monitor.Log(msg,LogLevel.Warn));
            object record;
            if(string.IsNullOrWhiteSpace(windowsFile))
                record=HarmonyLib.AccessTools.Method(T("Capture"),"RecordMap")
                    .Invoke(null,new object?[]{loc,false,warn,true})!;
            else
            {
                var areaOverride=Activator.CreateInstance(T("MapWindow"),job.X,job.Y,job.W,job.H)!;
                record=HarmonyLib.AccessTools.Method(T("Capture"),"RecordWindow")
                    .Invoke(null,new object?[]{loc,areaOverride,false,warn,true})!;
            }
            object? guides=null;
            if(applyGuides)
            {
                var key=Activator.CreateInstance(T("TerrainMapKey"),job.Key)!;
                string? requestedSeason=(season??Game1.season).ToString().ToLowerInvariant();
                guides=HarmonyLib.AccessTools.Method(T("ElevationFiles"),"Seed").Invoke(null,new[]{key,requestedSeason});
            }
            frame=Method(record,"Finish").Invoke(record,new[]{guides})!;
        }
        finally
        {
            Game1.whichFarm=farmLayout;
            Game1.currentLocation=old;
            Game1.viewport=previous;
        }
        var scene=Activator.CreateInstance(T("Scene"),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
            null,new[]{frame},null)!;
        var area=Value(frame!,"Area")!;
        int w=I(scene,"W"),h=I(scene,"H"),ox=I(area,"X"),oy=I(area,"Y");
        if((w,h,ox,oy)!=(job.W,job.H,job.X,job.Y))throw new InvalidDataException($"Unexpected window: {ox},{oy} {w}x{h}.");
        if(verifySurface)VerifySurface(job,frame!,scene);
        var land=Value(scene,"Terrain")!;
        if(verifyFallback)VerifyFallback(job,scene,land);
        if(verifyCamera)VerifyCamera(job,frame!,scene,land);
        if(Environment.GetEnvironmentVariable("PBR_SURVEY_CAVE_MOUTHS")=="1")
            VerifyCaveMouths(job,frame!,scene,land);
        var art=(uint[])Value(frame!,"Underlay")!;
        var z=(float[])Value(scene,"Height")!;
        var normals=(V3[])Value(scene,"SurfaceNormal")!;
        var ground=(bool[])Value(scene,"Ground")!;
        var cliff=Method(scene,"CliffFace").CreateDelegate<Func<int,bool>>(scene);
        var native=Method(land,"IsFace").CreateDelegate<Func<int,bool>>(land);
        var grade=Method(land,"IsRamp").CreateDelegate<Func<int,bool>>(land);
        var bank=Method(land,"Bank").CreateDelegate<Func<int,bool>>(land);
        var water=Method(land,"Visible").CreateDelegate<Func<int,bool>>(land);
        var plank=Method(land,"Plank").CreateDelegate<Func<int,bool>>(land);
        var matte=Method(land,"OrbitBackdropAt").CreateDelegate<Func<int,int,bool>>(land);
        var depth=Method(land,"Height").CreateDelegate<Func<int,float>>(land);
        var floor=Method(land,"PlanHeight").CreateDelegate<Func<float,float,float>>(land);
        var pixels=Value(frame!,"Profiles")!;
        var rock=Method(pixels,"Sample").CreateDelegate<Func<int,int,byte>>(pixels);
        float zScale=(float)Value(Value(frame!,"Reconstruction")!,"ZScale")!;
        var buildings=loc.Map.GetLayer("Buildings");
        int vineColumns=(w+15)/16;
        var authoredVines=new bool[vineColumns*((h+15)/16)];
        for(int y=0;y<(h+15)/16;y++)
        for(int x=0;x<vineColumns;x++)
        {
            int tx=ox/16+x,ty=oy/16+y;
            if(buildings==null || (uint)tx>=buildings.LayerWidth || (uint)ty>=buildings.LayerHeight ||
                buildings.Tiles[tx,ty] is not {TileIndex:697 or 729,TileSheet:{SheetWidth:32} sheet})continue;
            authoredVines[y*vineColumns+x]=Path.GetFileNameWithoutExtension(sheet.ImageSource.Replace('\\','/'))
                .Equals("island_tilesheet_1",StringComparison.OrdinalIgnoreCase);
        }
        string path=WindowPath(job),partial=path+".partial";
        using var outputFile=new BinaryWriter(File.Create(partial));
        outputFile.Write(w);outputFile.Write(h);outputFile.Write(ox);outputFile.Write(oy);
        outputFile.Write(job.FullWidth);outputFile.Write(job.FullHeight);outputFile.Write(zScale);
        const int stride=12;
        var row=new byte[w*stride];
        for(int y=0;y<h;y++)
        {
            for(int x=0;x<w;x++)
            {
                int i=y*w+x;
                var record=row.AsSpan(x*stride,stride);
                bool wall=cliff(i),face=native(i);
                bool voidPixel=art[i]==0 || matte(x,y);
                var n=normals[i];
                BinaryPrimitives.WriteSingleLittleEndian(record,wall || ground[i]?z[i]:depth(i));
                record[4]=(byte)((ground[i]?1:0)|(wall || face?2:0)|(grade(i)?4:0)|
                    (bank(i)?8:0)|(water(i)?16:0)|(voidPixel?32:0)|(plank(i)?64:0)|
                    (authoredVines[y/16*vineColumns+x/16]?128:0));
                record[5]=rock(x,y);
                record[6]=unchecked((byte)Math.Clamp((int)MathF.Round(n.X*100),-100,100));
                record[7]=unchecked((byte)Math.Clamp((int)MathF.Round(n.Y*100),-100,100));
                BinaryPrimitives.WriteUInt32LittleEndian(record[8..],art[i]);
            }
            outputFile.Write(row);
        }
        for(int y=2;y<h;y+=4)
        for(int x=2;x<w;x+=4)
            outputFile.Write(floor(x+.5f,y+.5f));
        outputFile.Dispose();
        File.Move(partial,path,true);
        Monitor.Log($"{job.Key} {ox},{oy} {w} by {h}. {w*h:N0} source samples.",LogLevel.Info);
    }
}
