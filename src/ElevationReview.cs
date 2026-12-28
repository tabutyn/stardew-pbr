using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    enum TerrainTool { Height,Cliff,Erase,Stairs }
    readonly record struct ElevationImage(Scene Scene,Terrain? Land,ElevationEdits Edits,
        uint[] Art,uint[] Gray,TerrainHeightRange Range);
    readonly record struct TerrainRequest(Scene Source,ElevationEdits Edits,int Stroke);
    readonly record struct ElevationCanvas(Vector2 Origin,float Scale)
    {
        public Vector2 At(float x,float y)=>Origin+new Vector2(x,y)*Scale;
        public Vector2 World(int x,int y)=>(new Vector2(x,y)-Origin)/Scale;
    }
    const float DefaultMapZoom=3;
    const int FarmerWidth=32,FarmerHeight=40;
    float mapZoom=DefaultMapZoom,brushHeight,strokeHeight;
    Vector2 mapCenter,panCenter;
    Vector2? panStart;
    bool mapCentered;
    ElevationEdits mapEdits=ElevationEdits.Empty;
    readonly Stack<(ElevationEdits Before,ElevationEdits After)> undoEdits=new();
    float? cliffGuideHeight;
    CliffLine cliffLine;
    ElevationEdits? strokePreview,autoPreview;
    bool autoQueued;
    HashSet<CliffEdge>? autoPreviousEdges;
    readonly List<V2> guidePoints=new();
    readonly List<(Vector2 A,Vector2 B,Color Color,bool Highlight)> visibleInk=new();
    ElevationEdits? guideDraft;
    (ElevationEdits Draft,TerrainGuideInk Ink,HashSet<CliffEdge> Edges)? guideInput;
    Vector2? previousGuide;
    Vector2? previousTerrainPointer;
    bool CliffEditing=>ElevationReview && terrainTool==TerrainTool.Cliff;
    bool StairEditing=>ElevationReview && terrainTool==TerrainTool.Stairs;
    internal bool GuideEditing=>CliffEditing || StairEditing;
    bool stairTop=true,eraseStairs;
    V2? stairStart;
    static readonly Color TopColor=new(119,255,141),BaseColor=new(255,128,85);
    HashSet<(int X,int Y)>? strokeCells;
    (int X,int Y)? previousStroke;
    TerrainTool terrainTool;
    bool editingStroke;
    bool heightChosen;
    string editStatus="";
    bool mapRebuilding;
    Scene? nativeSource;
    Terrain? editorNative;
    TerrainRequest? elevationRequested;
    Task<(Scene Scene,OrbitMesh Mesh)>? orbitTerrainWork;
    ElevationImage? orbitTerrainRequested;
    Scene? orbitTerrainScene;
    OrbitMesh? orbitTerrainGeometry;
    ElevationEdits? fittedStrokes;
    CliffLayout? fittedCliffs;
    Task<ElevationImage>? elevationWork;
    int elevationStroke;
    ElevationImage? elevationImage;
    const float EraseRadius=14,GuideOutlineWidth=3.5f;
    TerrainGuideInk? displayedInk;
    CliffLayout? inkLayout;
    Scene? inkScene;
    Terrain? inkLand;
    Vector2? previousErase;
    bool detachEdge;
    bool strokeSnap;
    Texture2D? elevationTexture,elevationGray,farmerTexture;
    bool showTerrainTools=true,showGrayElevation=true,farmerGray;
    Cutout? farmerDrawn;
    readonly uint[] farmerPixels=new uint[FarmerWidth*FarmerHeight];

    internal bool ElevationReady=>ElevationReview && elevationGray!=null && !mapRebuilding;

    internal void FocusTerrainReview(string? location)
    {
        mapCenter=FarmerArt();
        mapZoom=DefaultMapZoom;
        if(location is "northwest" or "west")
        {
            var view=Game1.uiViewport;
            bool west=location=="west";
            mapZoom=Math.Min(view.Width/240f,view.Height/(west?380f:225f));
            mapCenter=new((view.Width*.5f-36)/mapZoom,west?485:(view.Height*.5f-56)/mapZoom);
        }
        if(location is "backwoods" or "backwoods-height" or "forest" or "forest-height")FitMap();
        showGrayElevation=location is not ("backwoods" or "forest");
        terrainTool=TerrainTool.Cliff;
        if(location=="backwoods-steps")
        {
            mapZoom=Math.Min(Game1.uiViewport.Width/245f,Game1.uiViewport.Height/240f);
            mapCenter=new((BackwoodsTrail.Left+BackwoodsTrail.Right)/2f,BackwoodsLines.Height-100);
            terrainTool=TerrainTool.Stairs;
            stairTop=true;
        }
    }

    void FitMap()
    {
        var area=scene.Frame.Area;
        mapCenter=new(area.X+area.Width*.5f,area.Y+area.Height*.5f);
        mapZoom=.93f*Math.Min(Game1.uiViewport.Width/(float)area.Width,Game1.uiViewport.Height/(float)area.Height);
    }

    void ToggleElevation()
    {
        drag=null;
        pan=null;shiftPan=false;
        CancelTerrainStroke();
        autoPreview=null;autoPreviousEdges=null;autoQueued=false;
        discard=render!=null;
        if(beforeElevation is Pose original)
        {
            target=original;
            beforeElevation=null;
            dirty=true;
            return;
        }
        beforeElevation=target;
        target=target with {Elevation=true};
        if(!mapCentered)
        {
            mapCentered=true;
            mapCenter=FarmerArt();
            if(scene.Frame.TerrainReview)
            {
                FitMap();
                showGrayElevation=false;
                terrainTool=TerrainTool.Cliff;
            }
        }
        if(!heightChosen)
        {
            brushHeight=MathF.Round(feet.Z*scene.Frame.Reconstruction.ZScale/4)*4;
            heightChosen=true;
        }
    }

    ElevationCanvas Canvas()
    {
        float width=Game1.uiViewport.Width,height=Game1.uiViewport.Height;
        return new(new Vector2(width*.5f,height*.5f)-mapCenter*mapZoom,mapZoom);
    }

    Vector2 FarmerArt()=>new(feet.X+scene.Frame.Area.X,feet.Y-feet.Z+scene.Frame.Area.Y);

    ElevationEdits DesiredTerrain=>strokePreview??autoPreview??mapEdits;

    Scene TerrainView=>orbitTerrainScene is { } view && orbitTerrainRequested is ElevationImage request &&
        request.Scene==scene && mapEdits.SameGeometry(request.Edits)?view:scene;

    void UpdateOrbitTerrain()
    {
        if(orbitTerrainWork is {IsCompleted:true} finished)
        {
            if(finished.IsCompletedSuccessfully)
                (orbitTerrainScene,orbitTerrainGeometry)=finished.Result;
            else if(finished.Exception is { } error)
                log.Log($"Could not render the edited terrain. {error.GetBaseException().Message}",
                    StardewModdingAPI.LogLevel.Warn);
            orbitTerrainWork=null;
            dirty=true;
            discard=render!=null;
        }
        if(orbitTerrainWork!=null || elevationImage is not ElevationImage draft ||
            draft.Scene!=scene || draft.Land==scene.Terrain || !mapEdits.SameGeometry(draft.Edits) ||
            orbitTerrainRequested?.Land==draft.Land)return;
        orbitTerrainRequested=draft;
        orbitTerrainScene=null;
        orbitTerrainGeometry=null;
        orbitTerrainWork=Task.Run(()=>
        {
            var preview=new Scene(draft.Scene.Frame with {ElevationEdits=draft.Edits},draft.Land,draft.Scene);
            return (preview,Survey.Prepare(preview));
        });
    }

    void UpdateTerrainPreview()
    {
        var desired=DesiredTerrain;
        bool current=desired.SameGeometry(scene.Frame.ElevationEdits??ElevationEdits.Empty);
        if(elevationWork is {IsCompleted:true} finished)
        {
            if(finished.IsCompletedSuccessfully && elevationRequested is TerrainRequest request &&
               request.Source==scene && (desired.SameGeometry(request.Edits) ||
                   editingStroke && request.Stroke==elevationStroke))
            {
                var ready=finished.Result;
                int w=ready.Scene.W,h=ready.Scene.H;
                bool uploadArt=!ReferenceEquals(elevationImage?.Art,ready.Art);
                if(elevationTexture==null || elevationTexture.Width!=w || elevationTexture.Height!=h)
                {
                    elevationTexture?.Dispose();
                    elevationGray?.Dispose();
                    elevationTexture=new Texture2D(screen.GraphicsDevice,w,h);
                    elevationGray=new Texture2D(screen.GraphicsDevice,w,h);
                    uploadArt=true;
                }
                if(uploadArt)elevationTexture!.SetData(ready.Art);
                elevationGray!.SetData(ready.Gray);
                elevationImage=ready;
                dirty=true;
                discard=render!=null;
            }
            else if(finished.Exception is { } error)
            {
                editStatus="Elevation preview could not reload.";
                log.Log(error.GetBaseException().Message,StardewModdingAPI.LogLevel.Warn);
            }
            elevationWork=null;
        }
        if(elevationWork==null && (elevationRequested is not TerrainRequest last ||
            last.Source!=scene || !desired.SameGeometry(last.Edits)))
        {
            var source=scene;
            elevationRequested=new(source,desired,elevationStroke);
            if(nativeSource!=source)
            {
                nativeSource=source;
                editorNative=null;
            }
            var artCache=elevationImage is ElevationImage lastImage && lastImage.Scene==source?lastImage.Art:null;
            elevationWork=Task.Run(()=>
            {
                var preview=source.Terrain;
                if(!current && source.Frame.Tiles is { } tiles)
                {
                    var nativeEdits=ElevationEdits.Empty with {
                        Surfaces=source.Frame.ElevationEdits?.Surfaces??desired.Surfaces};
                    editorNative??=new Terrain(source.Frame with {ElevationEdits=nativeEdits,TerrainReview=true},tiles);
                    preview=editorNative.WithEdits(source.Frame with {ElevationEdits=desired});
                }
                var (art,gray,range)=TerrainOverlay.Build(source,preview,artCache);
                return new ElevationImage(source,preview,desired,art,gray,range);
            });
        }
        var shown=elevationImage?.Edits??ElevationEdits.Empty;
        mapRebuilding=elevationWork!=null || !desired.SameGeometry(shown);
        if(autoQueued && elevationImage?.Scene==scene)InitializeTerrainView();
    }

    void MoveTerrainPointer(int x,int y)
    {
        if(panStart==null && !editingStroke)return;
        if(!Game1.game1.IsActive)
        {
            CancelTerrainStroke();
            return;
        }
        if(panStart is Vector2 start)
        {
            mapCenter=panCenter-(new Vector2(x,y)-start)/mapZoom;
            return;
        }
        if(editingStroke)ExtendTerrainStroke(x,y);
    }

    void ReleaseTerrainPointer(int x,int y)
    {
        MoveTerrainPointer(x,y);
        panStart=null;
        if(editingStroke)CommitTerrainStroke();
    }

    bool InElevationCanvas(int x,int y)=>x>=0 && x<Game1.uiViewport.Width &&
        y>=0 && y<Game1.uiViewport.Height && !ToolBounds().Contains(x,y) && !CliffToolBounds().Contains(x,y);

    void BeginTerrainStroke(int x,int y)
    {
        if(!target.Elevation)return;
        if(ToolBounds().Contains(x,y)){ClickTerrainTools(x,false);return;}
        if(CliffToolBounds().Contains(x,y)){ClickTerrainTools(x,true);return;}
        if(!InElevationCanvas(x,y))return;
        var keys=Keyboard.GetState();
        if(keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift))
        {
            panStart=new(x,y);panCenter=mapCenter;
            return;
        }
        if(scene.Terrain==null || elevationImage==null)return;
        if(autoPreview!=null)return;
        editingStroke=true;
        strokeSnap=!keys.IsKeyDown(Keys.LeftAlt) && !keys.IsKeyDown(Keys.RightAlt);
        strokeHeight=brushHeight;
        elevationStroke++;
        strokeCells=new();
        previousStroke=null;
        previousTerrainPointer=null;
        ExtendTerrainStroke(x,y);
    }

    void ExtendTerrainStroke(int x,int y)
    {
        if(elevationImage is not ElevationImage image)return;
        if(ToolBounds().Contains(x,y) || CliffToolBounds().Contains(x,y))
        {
            FinishVisibleLeg();
            previousTerrainPointer=null;
            return;
        }
        var canvas=Canvas();
        var art=canvas.World(x,y);
        var from=previousTerrainPointer??art;
        previousTerrainPointer=art;
        var bounds=new TerrainStrokeBounds(Numerics(canvas.World(0,0)),
            Numerics(canvas.World(Game1.uiViewport.Width-1,Game1.uiViewport.Height-1)));
        var area=image.Scene.Frame.Area;
        var map=new TerrainStrokeBounds(new(area.X,area.Y),new(area.X+image.Scene.W-1,area.Y+image.Scene.H-1));
        if(terrainTool!=TerrainTool.Erase)bounds=bounds.Intersect(map);
        if(bounds.Clip(Numerics(from),Numerics(art),out var start,out var end))
        {
            if(!bounds.Contains(Numerics(from)))ApplyTerrainStroke(image,new(start.X,start.Y),map);
            ApplyTerrainStroke(image,new(end.X,end.Y),map);
        }
        if(!bounds.Contains(Numerics(art)))FinishVisibleLeg();

        static V2 Numerics(Vector2 point)=>new(point.X,point.Y);
    }

    void FinishVisibleLeg()
    {
        if(StairEditing)
        {
            guideDraft=strokePreview??guideDraft;
            stairStart=null;
        }
        if(terrainTool==TerrainTool.Cliff)
        {
            guideDraft=strokePreview??guideDraft;
            guidePoints.Clear();
            guideInput=null;
            previousGuide=null;
            cliffGuideHeight=null;
        }
        previousStroke=null;
        previousErase=null;
    }

    void ApplyTerrainStroke(ElevationImage image,Vector2 art,TerrainStrokeBounds map)
    {
        if(terrainTool==TerrainTool.Erase)
        {
            ExtendErase(image,art);
            return;
        }
        if(StairEditing)
        {
            var before=guideDraft??mapEdits;
            var point=new V2(art.X,art.Y);
            stairStart??=point;
            var mark=StairGuide.Across(stairTop,stairStart.Value,point,strokeSnap);
            strokePreview=mark.HasValue?before.MarkStair(mark.Value):guideDraft;
            return;
        }
        var area=image.Scene.Frame.Area;
        if(terrainTool==TerrainTool.Cliff)
        {
            if(cliffLine is CliffLine.Toe or CliffLine.Single)
                cliffGuideHeight??=At(image,art)?.Z??GuideHeightNear(art,image);
            ExtendGuide(image,art,map);
            return;
        }

        if(At(image,art) is not V3 hit)return;
        var tile=image.Scene.Terrain?.Tile((int)hit.X,
            Math.Clamp((int)MathF.Floor(hit.Y-hit.Z),0,image.Scene.H-1));
        if(terrainTool==TerrainTool.Height && (tile?.Water==true || tile?.Deck==true))
        {
            editStatus="Water and bridge levels use the map data.";
            return;
        }
        var cell=(X:(int)MathF.Floor((hit.X+area.X)/ElevationEdits.Cell),
            Y:(int)MathF.Floor((hit.Y+area.Y)/ElevationEdits.Cell));
        var cells=strokeCells!;
        if(previousStroke is { } last)
        {
            foreach(var edge in CliffEdge.Trace(last,cell))
            {
                cells.Add((edge.X,edge.Y));
                cells.Add(edge.Next);
            }
        }
        bool added=cells.Add(cell);
        if(previousStroke!=cell || added)
            strokePreview=mapEdits with {Pins=mapEdits.Pins.Where(p=>!cells.Contains((p.X,p.Y)))
                .Concat(cells.Select(p=>new HeightPin(p.X,p.Y,strokeHeight))).ToArray()};
        previousStroke=cell;
    }

    void ExtendGuide(ElevationImage image,Vector2 art,TerrainStrokeBounds map)
    {
        var from=previousGuide??art;
        var motion=art-from;
        if(!previousGuide.HasValue){previousGuide=art;return;}
        if(motion==Vector2.Zero)return;
        int count=Math.Clamp((int)MathF.Ceiling(motion.Length()/2),1,128);
        int prior=guidePoints.Count;
        for(int i=guidePoints.Count==0?0:1;i<=count;i++)
        {
            var point=Vector2.Lerp(from,art,(float)i/count);
            var pixel=new V2(MathF.Round(point.X),MathF.Round(point.Y));
            pixel=V2.Clamp(pixel,map.Min,map.Max);
            if(guidePoints.Count==0 || guidePoints[^1]!=pixel)guidePoints.Add(pixel);
        }
        previousGuide=art;

        if(prior==guidePoints.Count || guidePoints.Count<2)return;
        // Refit the complete gesture against the same pre-drag draft.
        // The previous preview is never input to the next preview.
        var draft=CrestSketch.DrawGesture(guideDraft??mapEdits,guidePoints,DrawLeg);
        strokePreview=draft.SameGeometry(mapEdits)?null:draft;

        ElevationEdits DrawLeg(ElevationEdits before,IReadOnlyList<V2> points)
        {
            if(guideInput is not { } input || !ReferenceEquals(input.Draft,before))
            {
                var layout=Layout(before);
                input=(before,GetInk(layout,image),layout.Edits.Edges.ToHashSet());
                guideInput=input;
            }
            bool Rock(int x,int y)=>Stone(image,x,y);
            if(strokeSnap)
            {
                var area=image.Scene.Frame.Area;
                points=CliffContours.FitStroke(points,Rock,cliffLine,map,
                    (x,y)=>image.Art[(y-area.Y)*image.Scene.W+x-area.X]);
            }
            if(cliffLine==CliffLine.Toe)return CrestSketch.TraceBase(before,points,cliffGuideHeight!.Value,
                image.Scene.Frame.Reconstruction.ZScale,input.Ink,(x,y)=>Stone(image,x,y),strokeSnap);
            float height=cliffLine==CliffLine.Single?cliffGuideHeight!.Value:
                strokeHeight/image.Scene.Frame.Reconstruction.ZScale;
            return CrestSketch.DrawStencil(before,points,height,input.Ink,input.Edges,cliffLine,strokeSnap?Rock:null);
        }
    }

    void ExtendErase(ElevationImage image,Vector2 art)
    {
        var from=previousErase??art;
        float lineRadius=(EraseRadius+GuideOutlineWidth*.5f)/mapZoom;
        bool Hit(StairGuide s)=>TerrainGuideInk.Touches(new(from.X,from.Y),new(art.X,art.Y),lineRadius,s.A,s.B);
        if(!previousErase.HasValue)eraseStairs=DesiredTerrain.Stairs.Any(Hit);
        if(eraseStairs)
        {
            previousErase=art;
            var before=DesiredTerrain;
            strokePreview=before with {Stairs=before.Stairs.Where(s=>!Hit(s)).ToArray()};
            return;
        }
        if(previousErase==null)
        {
            // Start on a connection dot to peel off the Edge. Keep the
            // same tool filter while refitting and for the rest of the drag.
            var graph=GetInk(Layout(DesiredTerrain),image).Connections;
            detachEdge=graph.Dots.Any(p=>graph.EdgeJoint(p) &&
                V2.DistanceSquared(p,new V2(art.X,art.Y))*mapZoom*mapZoom<=36);
        }
        previousErase=art;
        var draft=DesiredTerrain;
        // Refitting can reveal another guide under the same sweep. Test
        // the ink the editor is showing now, including after removals.
        while(true)
        {
            var ink=GetInk(Layout(draft),image);
            var erased=ink.Erase(draft,new(from.X,from.Y),new(art.X,art.Y),lineRadius,EraseRadius/mapZoom,detachEdge);
            if(erased.SameGeometry(draft))break;
            strokePreview=draft=erased;
        }
    }

    float GuideHeightNear(Vector2 art,ElevationImage image)
    {
        var layout=Layout(mapEdits);
        float best=CliffTracingDistance,level=0;
        foreach(var front in layout.Edits.Fronts)
        {
            if(front.CrestGuide is not float top)continue;
            int x=front.Edge.X*ElevationEdits.Cell;
            float dx=art.X-Math.Clamp(art.X,x,x+ElevationEdits.Cell),dy=art.Y-top;
            float distance=dx*dx+dy*dy;
            if(distance>=best)continue;
            best=distance;
            level=front.TargetHeight is float h?h/image.Scene.Frame.Reconstruction.ZScale:
                front.Edge.Y*ElevationEdits.Cell-top;
        }
        return level;
    }

    const float CliffTracingDistance=18*18;

    CliffLayout Layout(ElevationEdits raw)
    {
        // A landing drag changes heights but can reuse the cliff network.
        if(fittedStrokes==null || !raw.SameCliffs(fittedStrokes))
        {
            fittedStrokes=raw;
            fittedCliffs=CliffLayout.Fit(raw,scene.Frame.Reconstruction.ZScale);
        }
        return fittedCliffs!;
    }

    TerrainGuideInk GetInk(CliffLayout layout,ElevationImage image)
    {
        if(displayedInk!=null && inkLayout==layout && inkScene==image.Scene && inkLand==image.Land)
            return displayedInk;
        inkLayout=layout;inkScene=image.Scene;inkLand=image.Land;
        var scene=image.Scene;
        var land=image.Land??scene.Terrain;
        bool shortcut=land!=null && scene.Frame.Tiles?.Any(tile=>tile.BackwoodsBand==BackwoodsTrail.Shortcut)==true;
        return displayedInk=new TerrainGuideInk(layout,(edge,guide)=>
        {
            var next=edge.Next;
            var a=EdgePoint(image,edge,guide,edge.X,edge.Y);
            var b=EdgePoint(image,edge,guide,next.X,next.Y);
            return (new V2(a.X,a.Y),new V2(b.X,b.Y));
        },pin=>
        {
            var point=PinPoint(image,pin.X,pin.Y);
            return new V2(point.X,point.Y);
        },shortcut?OnStair:null);

        bool OnStair(V2 point)
        {
            var area=scene.Frame.Area;
            int x=(int)MathF.Floor(point.X-area.X),y=(int)MathF.Floor(point.Y-area.Y);
            return (uint)x<scene.W && (uint)y<scene.H &&
                land!.Tile(x,y).BackwoodsBand==BackwoodsTrail.Shortcut && land.IsRamp(y*scene.W+x);
        }
    }

    void CancelTerrainStroke()
    {
        editingStroke=false;
        stairStart=null;
        panStart=null;
        previousGuide=null;
        previousTerrainPointer=null;
        previousStroke=null;
        guideDraft=null;guideInput=null;guidePoints.Clear();
        strokePreview=null;
        strokeCells=null;
        cliffGuideHeight=null;
        previousErase=null;
    }

    void CommitTerrainStroke()
    {
        var updated=DesiredTerrain;
        CancelTerrainStroke();
        if(updated.SameDrawing(mapEdits))return;
        var before=mapEdits;
        if(terrainTool==TerrainTool.Cliff)
        {
            updated=CliffNetwork.CommitLinks(before,updated);
            if(cliffLine==CliffLine.Single)
                updated=updated.StepNewEdges(before,strokeSnap && elevationImage is { } image?
                    (x,y)=>Stone(image,x,y):null);
        }
        if(SaveTerrain(before,updated))
        {
            undoEdits.Push((before,updated));
        }
    }

    bool SaveTerrain(ElevationEdits before,ElevationEdits after)
    {
        try
        {
            mapEdits=saveElevation(before,after);
            mapRebuilding=!mapEdits.SameGeometry(before);
            editStatus="Saved";
            return true;
        }
        catch(Exception error)
        {
            editStatus=error is InvalidOperationException?error.Message:"Could not save this edit";
            log.Log(error.Message,StardewModdingAPI.LogLevel.Warn);
            return false;
        }
    }

    internal void QueueAutoFit()
    {
        CancelTerrainStroke();
        autoQueued=true;
        editStatus="Auto-fit scanning the visible terrain…";
    }

    void PreviewMapSurvey()
    {
        CancelTerrainStroke();
        CancelAutomaticGuides();
        var surveyed=ElevationFiles.Seed(terrainMap,terrainSeason);
        bool hasSurvey=surveyed.HasEdits;
        var draft=mapEdits.AddSurvey(surveyed);
        if(!hasSurvey && elevationImage is ElevationImage image && image.Scene.Terrain is Terrain land)
            draft=CliffTracing.SurveyCapture(mapEdits,image.Scene,land);
        int added=draft.Edges.Length-mapEdits.Edges.Length;
        if(added==0)
        {
            editStatus=hasSurvey?"No more surveyed lines for this map":"No cliff guides found in this map section";
            return;
        }
        autoPreviousEdges=Layout(mapEdits).Edits.Edges.ToHashSet();
        autoPreview=draft;
        editStatus=hasSurvey?$"{added} surveyed sections across this map · Enter apply":
            $"{added} surveyed sections in this capture · Enter apply";
    }

    void InitializeTerrainView()
    {
        autoQueued=false;
        if(elevationImage is not ElevationImage image || image.Scene.Terrain is not Terrain land)
        {
            editStatus="Auto-fit needs a terrain map";
            Game1.addHUDMessage(new HUDMessage(editStatus,2));
            return;
        }
        var canvas=Canvas();
        var first=canvas.World(0,0);
        var last=canvas.World(Game1.uiViewport.Width,Game1.uiViewport.Height);
        var area=image.Scene.Frame.Area;
        int left=Math.Max(area.X,(int)MathF.Floor(first.X)),top=Math.Max(area.Y,(int)MathF.Floor(first.Y));
        int right=Math.Min(area.X+image.Scene.W,(int)MathF.Ceiling(last.X));
        int bottom=Math.Min(area.Y+image.Scene.H,(int)MathF.Ceiling(last.Y));
        if(left>=right || top>=bottom)
        {
            editStatus="Auto-fit found no map in view. Pan to the cliff.";
            Game1.addHUDMessage(new HUDMessage(editStatus,2));
            return;
        }
        var bounds=new MapRegion(left,top,right-left,bottom-top);
        var original=Layout(mapEdits);
        autoPreviousEdges=original.Edits.Edges.ToHashSet();
        var refitted=CliffTracing.Refit(mapEdits,original,bounds,(x,y)=>Stone(image,x,y));
        var draft=CliffTracing.Initialize(refitted,bounds,(x,y)=>Stone(image,x,y),
            (x,y)=>TerrainOverlay.Pick(image.Scene,x-area.X,y-area.Y,land)?.Z,
            (x,y)=>CliffTracing.NativePlan(image.Scene,land,x,y));
        autoPreview=draft;
        int fronts=draft.Fronts.Length-mapEdits.Fronts.Length;
        int edges=draft.SingleEdges.Length-mapEdits.SingleEdges.Length;
        int adjusted=refitted.Fronts.Zip(mapEdits.Fronts).Count(pair=>pair.First!=pair.Second);
        int open=Layout(draft).OpenEnds.Count;
        editStatus=draft.SameGeometry(mapEdits)?"Auto-fit found no new guides or corrections":
            $"{fronts} new pairs · {adjusted} refit · {edges} edges · Enter apply";
        if(open>0)editStatus+=$" · {open} open tips to join";
        log.Log(editStatus,StardewModdingAPI.LogLevel.Trace);
    }

    void ApplyAutomaticGuides()
    {
        if(autoPreview is not ElevationEdits draft)return;
        autoPreview=null;autoPreviousEdges=null;
        var before=mapEdits;
        if(draft.SameGeometry(before)){editStatus="Auto-fit review closed";return;}
        if(SaveTerrain(before,draft))undoEdits.Push((before,draft));
    }

    bool CancelAutomaticGuides()
    {
        if(autoPreview==null && !autoQueued)return false;
        autoPreview=null;autoPreviousEdges=null;autoQueued=false;
        editStatus="Auto-fit preview canceled";
        return true;
    }

    bool ElevationKey(Keys key)
    {
        if(autoPreview!=null && key is not (Keys.I or Keys.Enter or Keys.V or Keys.G or Keys.Home or Keys.R))
            return false;
        switch(key)
        {
            case Keys.I:
                var modifiers=Keyboard.GetState();
                if(modifiers.IsKeyDown(Keys.LeftShift) || modifiers.IsKeyDown(Keys.RightShift))PreviewMapSurvey();
                else QueueAutoFit();
                break;
            case Keys.Enter:ApplyAutomaticGuides();break;
            case Keys.D1:terrainTool=TerrainTool.Height;break;
            case Keys.D2:terrainTool=TerrainTool.Cliff;break;
            case Keys.D3:terrainTool=TerrainTool.Erase;break;
            case Keys.D4:terrainTool=TerrainTool.Stairs;break;
            case Keys.T when StairEditing:stairTop=true;break;
            case Keys.B when StairEditing:stairTop=false;break;
            case Keys.T when CliffEditing:cliffLine=CliffLine.Crest;break;
            case Keys.E when CliffEditing:
                cliffLine=CliffLine.Single;
                editStatus="Trace a side or back edge";
                break;
            case Keys.B when CliffEditing:cliffLine=CliffLine.Toe;break;
            case Keys.OemOpenBrackets:
            case Keys.OemCloseBrackets:
                brushHeight=Math.Clamp(brushHeight+(key==Keys.OemOpenBrackets?-4:4),
                    ElevationEdits.Lowest,ElevationEdits.Highest);
                break;
            case Keys.Z:
                if(undoEdits.TryPeek(out var stroke) && SaveTerrain(stroke.After,stroke.Before))
                {
                    undoEdits.Pop();
                }
                break;
            case Keys.G:showTerrainTools=!showTerrainTools;break;
            case Keys.V:showGrayElevation=!showGrayElevation;break;
            case Keys.R:
            case Keys.Home:mapZoom=DefaultMapZoom;mapCenter=FarmerArt();panStart=null;break;
            default:return false;
        }
        CancelTerrainStroke();
        return true;
    }

    internal void SampleElevation(int x,int y)
    {
        if(!target.Elevation || !InElevationCanvas(x,y) || elevationImage is not ElevationImage image ||
            At(image,Canvas().World(x,y)) is not V3 hit)return;
        brushHeight=Math.Clamp(MathF.Round(hit.Z*image.Scene.Frame.Reconstruction.ZScale,1),
            ElevationEdits.Lowest,ElevationEdits.Highest);
        editStatus="Height sampled";
    }

    static V3? At(ElevationImage image,Vector2 art)
    {
        var area=image.Scene.Frame.Area;
        return TerrainOverlay.Pick(image.Scene,(int)MathF.Floor(art.X-area.X),(int)MathF.Floor(art.Y-area.Y),image.Land);
    }

    static bool Stone(ElevationImage image,int x,int y)
    {
        var area=image.Scene.Frame.Area;
        var pixels=image.Scene.Frame.Profiles;
        return pixels!=null && pixels.Sample(x-area.X,y-area.Y)!=0 && !pixels.Turf(x-area.X,y-area.Y);
    }

    static float PlanHeight(ElevationImage image,float x,float y)
    {
        var area=image.Scene.Frame.Area;
        return image.Land?.PlanHeight(x-area.X,y-area.Y)??0;
    }

    static Vector2 PinPoint(ElevationImage image,int x,int y)
    {
        float wx=(x+.5f)*ElevationEdits.Cell,wy=(y+.5f)*ElevationEdits.Cell;
        return new(wx,wy-PlanHeight(image,wx,wy));
    }

    static Vector2 EdgePoint(ElevationImage image,CliffEdge edge,float? guideHeight,int x,int y)
    {
        float wx=x*ElevationEdits.Cell,wy=y*ElevationEdits.Cell;
        float z=guideHeight??Math.Max(PlanHeight(image,wx,wy),
            PlanHeight(image,wx-(edge.AlongX?0:1),wy-(edge.AlongX?1:0)));
        return new(wx,wy-z);
    }

    static readonly (Keys Key,string Text)[] TerrainButtons={
        (Keys.D1,"1 Height"),(Keys.D2,"2 Cliff"),(Keys.D3,"3 Erase"),(Keys.D4,"4 Stairs"),(Keys.OemOpenBrackets,"−"),
        (Keys.OemCloseBrackets,"+"),(Keys.Z,"Z Undo"),(Keys.V,"V View"),(Keys.I,"I Auto-fit"),(Keys.G,"G Hide")
    };

    static readonly (Keys Key,string Text)[] StairButtons={
        (Keys.T,"T Stair Top"),(Keys.B,"B Stair Base")
    };
    (Keys Key,string Text)[] GuideButtons=>StairEditing?StairButtons:CliffButtons;
    static readonly (Keys Key,string Text)[] CliffButtons={
        (Keys.T,"T Crest"),(Keys.B,"B Base"),(Keys.E,"E Edge")
    };

    static string HeightLabel(float height)=>FormattableString.Invariant($"{height:0.#}");
    string ButtonLabel(int i)=>TerrainButtons[i].Key==Keys.OemCloseBrackets?HeightLabel(brushHeight)+" +":TerrainButtons[i].Text;
    int ButtonWidth(int i,bool cliff=false)=>(int)MathF.Ceiling(
        Game1.smallFont.MeasureString(cliff?GuideButtons[i].Text:ButtonLabel(i)).X)+14;

    Rectangle ToolBounds()
    {
        if(!showTerrainTools)return Rectangle.Empty;
        int width=4,height=(int)MathF.Ceiling(Game1.smallFont.LineSpacing)+6;
        for(int i=0;i<TerrainButtons.Length;i++)width+=ButtonWidth(i);
        return new(8,8,width,height);
    }

    Rectangle CliffToolBounds()
    {
        if(!showTerrainTools || !GuideEditing)return Rectangle.Empty;
        var tools=ToolBounds();
        int width=4;
        for(int i=0;i<GuideButtons.Length;i++)width+=ButtonWidth(i,true);
        return new(tools.X,tools.Bottom+3,width,tools.Height);
    }

    void ClickTerrainTools(int x,bool cliff)
    {
        var bounds=cliff?CliffToolBounds():ToolBounds();
        int left=bounds.X+2;
        var buttons=cliff?GuideButtons:TerrainButtons;
        for(int i=0;i<buttons.Length;i++)
        {
            int right=left+ButtonWidth(i,cliff);
            if(x<right){ElevationKey(buttons[i].Key);return;}
            left=right;
        }
    }

    bool TerrainEraseVisible()
    {
        var pointer=LiveLighting.TerrainPointer();
        return Game1.game1.IsActive && terrainTool==TerrainTool.Erase && elevationImage!=null &&
            panStart==null && autoPreview==null &&
            InElevationCanvas(pointer.X,pointer.Y);
    }

    void DrawElevation(SpriteBatch batch)
    {
        int height=Game1.uiViewport.Height,width=Game1.uiViewport.Width;
        var cam=Canvas();
        batch.Draw(Game1.staminaRect,new Rectangle(0,0,width,height),new Color(24,24,24));
        if(elevationTexture!=null && elevationImage is ElevationImage image)
        {
            var area=image.Scene.Frame.Area;
            var origin=cam.At(area.X,area.Y);
            batch.Draw(showGrayElevation?elevationGray!:elevationTexture,origin,null,Color.White,0,
                Vector2.Zero,cam.Scale,SpriteEffects.None,0);
            Color pinColor=showGrayElevation?Color.White:new(133,237,252);
            var displayed=DesiredTerrain;
            var layout=Layout(displayed);
            var ink=GetInk(layout,image);
            var limits=new TerrainStrokeBounds(new(area.X,area.Y),
                new(area.X+image.Scene.W,area.Y+image.Scene.H));
            visibleInk.Clear();
            foreach(var path in ink.Segments.Concat(ink.Connections.Links))
            {
                if(!limits.Clip(path.A,path.B,out var start,out var end) || start==end)continue;
                var a=cam.At(start.X,start.Y);
                var b=cam.At(end.X,end.Y);
                if(Math.Max(a.X,b.X)<-3 || Math.Min(a.X,b.X)>width+3 ||
                    Math.Max(a.Y,b.Y)<-3 || Math.Min(a.Y,b.Y)>height+3)continue;
                bool proposed=autoPreviousEdges!=null && !autoPreviousEdges.Contains(path.Part.Edge);
                Color color=GuideColor(ink.Line(path.Part));
                visibleInk.Add((a,b,color,proposed));
            }
            foreach(var path in visibleInk)
            {
                Line(batch,path.A,path.B,Color.Black,GuideOutlineWidth+(path.Highlight?2:0));
                if(path.Highlight)Line(batch,path.A,path.B,Color.White,GuideOutlineWidth);
            }
            foreach(var path in visibleInk)Line(batch,path.A,path.B,path.Color,1.75f);
            foreach(var mark in displayed.Stairs)
            {
                if(!limits.Clip(mark.A,mark.B,out var start,out var end) || start==end)continue;
                var a=cam.At(start.X,start.Y);
                var b=cam.At(end.X,end.Y);
                Line(batch,a,b,Color.Black,5);
                Line(batch,a,b,mark.Top?TopColor:BaseColor,2.5f);
                Dot(batch,a,4,Color.Black);Dot(batch,b,4,Color.Black);
                Dot(batch,a,2,Color.White);Dot(batch,b,2,Color.White);
            }
            foreach(var joint in ink.Connections.Dots)
            {
                if(!limits.Contains(joint))continue;
                var at=cam.At(joint.X,joint.Y);
                if(at.X<0 || at.X>width || at.Y<0 || at.Y>height)continue;
                Dot(batch,at,5,Color.Black);
                Dot(batch,at,3,Color.White);
            }
            if(autoPreview!=null)
            {
                foreach(var anchor in ink.CrestAnchors)
                {
                    if(!layout.OpenEnds.Contains(anchor.Vertex))continue;
                    var tip=cam.At(anchor.Point.X,anchor.Point.Y);
                    if(tip.X<0 || tip.X>width || tip.Y<0 || tip.Y>height)continue;
                    Square(batch,tip,6,Color.Black);
                    Square(batch,tip,4,new Color(255,155,75));
                }
            }
            foreach(var pin in ink.Pins)
            {
                var at=cam.At(pin.Point.X,pin.Point.Y);
                if(at.X<0 || at.X>width || at.Y<0 || at.Y>height)continue;
                Square(batch,at,8,Color.Black);
                Square(batch,at,5,pinColor);
                if(mapZoom>=4)
                    batch.DrawString(Game1.smallFont,HeightLabel(pin.Height),at+new Vector2(6,-11),pinColor);
            }
            if(terrainTool==TerrainTool.Height && strokeCells!=null)
                foreach(var (x,y) in strokeCells)
                {
                    var mark=PinPoint(image,x,y);
                    Square(batch,cam.At(mark.X,mark.Y),6,Color.White);
                }
        }
        var farmer=FarmerArt();
        DrawLiveFarmer(batch,cam.At(farmer.X,farmer.Y));
        if(TerrainEraseVisible())
        {
            var pointer=LiveLighting.TerrainPointer().ToVector2();
            const int dots=22;
            for(int i=0;i<dots;i++)
            {
                float angle=MathF.Tau*i/dots;
                var dot=pointer+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*EraseRadius;
                Square(batch,dot,3,Color.Black);
                Square(batch,dot,2,editingStroke?Color.Salmon:Color.White);
            }
        }
        DrawTerrainTools(batch);

    }

    static Color GuideColor(CliffLine line)=>line switch {
        CliffLine.Toe=>new(92,223,255),
        CliffLine.Single=>new(245,132,230),
        _=>new(255,201,94)
    };

    void DrawTerrainTools(SpriteBatch batch)
    {
        if(!showTerrainTools && autoPreview==null && !autoQueued)return;
        var bounds=ToolBounds();
        var shade=showGrayElevation?new Color(18,18,18,202):new Color(12,18,24,202);
        if(showTerrainTools)
        {
            DrawButtons(bounds,false);
            if(GuideEditing)DrawButtons(CliffToolBounds(),true);
        }
        void DrawButtons(Rectangle bar,bool cliff)
        {
            batch.Draw(Game1.staminaRect,bar,shade);
            int x=bar.X+2,count=cliff?GuideButtons.Length:TerrainButtons.Length;
            for(int i=0;i<count;i++)
            {
                int width=ButtonWidth(i,cliff);
                var selected=StairEditing?(stairTop?Keys.T:Keys.B):cliffLine switch {CliffLine.Toe=>Keys.B,CliffLine.Single=>Keys.E,
                    _=>Keys.T};
                if(cliff?GuideButtons[i].Key==selected:i==(int)terrainTool)
                    batch.Draw(Game1.staminaRect,new Rectangle(x,bar.Y+2,width,bar.Height-4),showGrayElevation?new Color(74,74,74):new Color(53,82,88));
                Color color=!cliff?Color.White:StairEditing?(GuideButtons[i].Key==Keys.T?TopColor:BaseColor):
                    GuideColor(GuideButtons[i].Key switch {
                        Keys.B=>CliffLine.Toe,Keys.E=>CliffLine.Single,_=>CliffLine.Crest
                    });
                batch.DrawString(Game1.smallFont,cliff?GuideButtons[i].Text:ButtonLabel(i),
                    new Vector2(x+7,bar.Y+2),color);
                x+=width;
            }
        }
        var mouse=Canvas().World(Game1.getMouseX(true),Game1.getMouseY(true));
        string status=mapRebuilding && autoPreview==null && !autoQueued?"Updating elevation…":editStatus;
        if(autoQueued || autoPreview!=null)
        {
            var message=Game1.smallFont.MeasureString(status);
            int bannerTop=showTerrainTools?bounds.Bottom+(GuideEditing?CliffToolBounds().Height+8:6):8;
            batch.Draw(Game1.staminaRect,new Rectangle(8,bannerTop,(int)MathF.Ceiling(message.X)+14,(int)message.Y+6),shade);
            batch.DrawString(Game1.smallFont,status,new Vector2(15,bannerTop+2),Color.LightGreen);
            return;
        }
        if(elevationImage is ElevationImage map && At(map,mouse) is V3 hit)
        {
            float z=hit.Z*map.Scene.Frame.Reconstruction.ZScale;
            status=status.Length==0?$"Z {HeightLabel(z)}":$"Z {HeightLabel(z)}  ·  {status}";
        }

        if(elevationImage is ElevationImage shown)
        {
            var area=shown.Scene.Frame.Area;
            var terrain=shown.Land;
            float? rise=terrain?.AuthoredRise(mouse.X-area.X,mouse.Y-area.Y);
            if(rise.HasValue)Append($"Wall rise {HeightLabel(rise.Value*shown.Scene.Frame.Reconstruction.ZScale)}");
            else if(CliffEditing && !mapRebuilding && DesiredTerrain.Fronts.Any(mark=>mark.TargetHeight.HasValue &&
                mark.CrestGuide is float row && Math.Abs(row-mouse.Y)<3 &&
                mouse.X>=mark.Edge.X*ElevationEdits.Cell && mouse.X<mark.Edge.Next.X*ElevationEdits.Cell))
                Append("No editable drop at this height");
        }
        if(StairEditing)Append(stairTop?"Drag across the top landing":"Drag across the bottom landing");
        if(showGrayElevation && elevationImage is ElevationImage view)
            Append($"Range {HeightLabel(view.Range.Min)} to {HeightLabel(view.Range.Max)}");
        void Append(string value)=>status=status.Length==0?value:status+"  ·  "+value;
        if(status.Length==0)return;
        var size=Game1.smallFont.MeasureString(status);
        int y=Game1.uiViewport.Height-(int)size.Y-14;
        batch.Draw(Game1.staminaRect,new Rectangle(8,y,(int)MathF.Ceiling(size.X)+14,(int)size.Y+6),shade);
        batch.DrawString(Game1.smallFont,status,new Vector2(15,y+2),Color.White);
    }

    void DrawLiveFarmer(SpriteBatch batch,Vector2 at)
    {
        Square(batch,at,12,Color.Black);
        Square(batch,at,7,Color.White);
        var farmer=Array.Find(actors,a=>a.IsFarmer);
        if(farmer==null)return;
        if(farmerDrawn!=farmer || farmerGray!=showGrayElevation)
        {
            farmerTexture??=new Texture2D(screen.GraphicsDevice,FarmerWidth,FarmerHeight);
            for(int y=0;y<FarmerHeight;y++)
            for(int x=0;x<FarmerWidth;x++)
            {
                uint pixel=farmer.Pixel(farmer.AnchorX+x-FarmerWidth/2,farmer.AnchorY+y-FarmerHeight+4);
                if(showGrayElevation)
                {
                    uint gray=((pixel&255)*77+((pixel>>8)&255)*150+((pixel>>16)&255)*29)>>8;
                    pixel=(pixel&0xff000000u)|gray*0x00010101u;
                }
                farmerPixels[y*FarmerWidth+x]=pixel;
            }
            farmerTexture.SetData(farmerPixels);
            farmerGray=showGrayElevation;
            farmerDrawn=farmer;
        }
        batch.Draw(farmerTexture!,at,null,Color.White,0,new(FarmerWidth/2,FarmerHeight-4),
            1.75f,SpriteEffects.None,0);
    }

    static void Dot(SpriteBatch batch,Vector2 point,int radius,Color color)
    {
        int x=(int)MathF.Round(point.X),y=(int)MathF.Round(point.Y);
        for(int row=-radius;row<=radius;row++)
        {
            int half=(int)MathF.Sqrt(radius*radius-row*row);
            batch.Draw(Game1.staminaRect,new Rectangle(x-half,y+row,2*half+1,1),color);
        }
    }

    static void Square(SpriteBatch batch,Vector2 point,int size,Color color)=>
        batch.Draw(Game1.staminaRect,new Rectangle((int)point.X-size/2,(int)point.Y-size/2,size,size),color);

    static void Line(SpriteBatch batch,Vector2 a,Vector2 b,Color color,float width)
    {
        var delta=b-a;
        var pixel=Game1.staminaRect;
        float length=delta.Length();
        float overlap=width*.5f;
        batch.Draw(pixel,a-delta*(overlap/length),null,color,MathF.Atan2(delta.Y,delta.X),new Vector2(0,pixel.Height*.5f),
            new Vector2((length+width)/pixel.Width,width/pixel.Height),SpriteEffects.None,0);
    }
}
