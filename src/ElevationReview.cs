using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    enum TerrainTool { Height,Cliff,Erase,Nudge }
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
    Vector2? panStart,nudgeDragStart;
    bool mapCentered;
    TerrainGuidePoint? nudgeSelection,nudgePreview;
    TerrainGuideInk? nudgeInk;
    CliffEdge[]? nudgeEdgeSource;
    HashSet<CliffEdge> editableNudgeEdges=new();
    ElevationEdits mapEdits=ElevationEdits.Empty;
    readonly Stack<(ElevationEdits Before,ElevationEdits After)> undoEdits=new();
    HashSet<CliffEdge>? strokeEdges;
    float? cliffGuideHeight;
    CliffLine cliffLine;
    Dictionary<CliffEdge,CliffFront>? strokeFronts;
    ElevationEdits? strokePreview,autoPreview;
    bool autoQueued;
    HashSet<CliffEdge>? autoPreviousEdges;
    Dictionary<int,float>? frontGuide;
    readonly List<V2> crestPoints=new();
    readonly List<(Vector2 A,Vector2 B,Color Color)> visibleInk=new();
    TerrainGuideInk? crestInk;
    ElevationEdits? crestDraft;
    HashSet<CliffEdge>? crestExisting;
    Vector2? previousFront,previousCrest;
    Point lastNudge;
    internal bool CliffEditing=>ElevationReview && terrainTool==TerrainTool.Cliff;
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
    Vector2? previousRetarget;
    ElevationImage? elevationImage;
    const float EraseRadius=14;
    TerrainGuideInk? displayedInk,eraseInk;
    CliffLayout? inkLayout,eraseLayout;
    Scene? inkScene;
    Terrain? inkLand;
    Vector2? previousErase;
    readonly HashSet<TerrainGuidePart> erasedGuides=new();
    readonly HashSet<(int X,int Y)> erasedPins=new();
    bool strokeSnap;
    Texture2D? elevationTexture,elevationGray,farmerTexture;
    bool showTerrainTools=true,showGrayElevation=true,farmerGray;
    Cutout? farmerDrawn;
    readonly uint[] farmerPixels=new uint[FarmerWidth*FarmerHeight];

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
                var area=scene.Frame.Area;
                mapCenter=new(area.X+area.Width*.5f,area.Y+area.Height*.5f);
                mapZoom=.93f*Math.Min(Game1.uiViewport.Width/(float)area.Width,Game1.uiViewport.Height/(float)area.Height);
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
                    elevationTexture=new Texture2D(first.GraphicsDevice,w,h);
                    elevationGray=new Texture2D(first.GraphicsDevice,w,h);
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
                    editorNative??=new Terrain(source.Frame with {ElevationEdits=nativeEdits},tiles);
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
        if(panStart==null && !editingStroke && nudgeDragStart==null)return;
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
        if(!InElevationCanvas(x,y))return;
        if(nudgeDragStart is Vector2 tug)
        {
            var move=Canvas().World(x,y)-tug;
            var delta=new Point((int)MathF.Round(move.X),(int)MathF.Round(move.Y));
            if(delta!=lastNudge)
            {
                lastNudge=delta;
                strokePreview=Nudged(nudgeInk!,delta.X,delta.Y,out nudgePreview);
                editStatus=nudgePreview.HasValue?$"Point {delta.X:+#;-#;0}, {delta.Y:+#;-#;0} px":
                    delta==Point.Zero?"Drag the selected point":"Keep the point distinct from its neighbors";
            }
        }
        else if(editingStroke)ExtendTerrainStroke(x,y);
    }

    void ReleaseTerrainPointer(int x,int y)
    {
        MoveTerrainPointer(x,y);
        panStart=null;
        if(nudgeDragStart!=null || editingStroke)CommitTerrainStroke();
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
        if(terrainTool==TerrainTool.Nudge)
        {
            BeginNudge(Canvas().World(x,y));
            return;
        }
        editingStroke=true;
        strokeSnap=keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt);
        strokeHeight=brushHeight;
        elevationStroke++;
        strokeEdges=new();
        strokeFronts=new();
        strokeCells=new();
        frontGuide=new();
        previousStroke=null;
        ExtendTerrainStroke(x,y);
    }

    void ExtendTerrainStroke(int x,int y)
    {
        var art=Canvas().World(x,y);
        if(elevationImage is not ElevationImage image)return;
        if(terrainTool==TerrainTool.Erase)
        {
            ExtendErase(image,art);
            return;
        }
        var area=image.Scene.Frame.Area;
        if(art.X<area.X || art.X>=area.X+image.Scene.W || art.Y<area.Y || art.Y>=area.Y+image.Scene.H)return;
        if(terrainTool==TerrainTool.Cliff)
        {
            if(cliffLine==CliffLine.Retarget)
            {
                RetargetAt(art);
                return;
            }
            if(cliffLine==CliffLine.Crest)
            {
                ExtendCrest(image,art);
                return;
            }
            cliffGuideHeight??=At(image,art)?.Z??GuideHeightNear(art,image);
            ExtendFrontGuide(image,art,strokeSnap);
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

    void ExtendCrest(ElevationImage image,Vector2 art)
    {
        if(crestInk==null)
        {
            var layout=Layout(mapEdits);
            crestInk=GetInk(layout,image);
            crestExisting=layout.Edits.Edges.ToHashSet();
        }
        float height=strokeHeight/image.Scene.Frame.Reconstruction.ZScale;
        var from=previousCrest??art;
        var motion=art-from;
        if(previousCrest.HasValue && motion.LengthSquared()<.45f)return;
        int count=Math.Clamp((int)MathF.Ceiling(motion.Length()/2),1,128);
        for(int i=1;i<=count;i++)
        {
            var point=Vector2.Lerp(from,art,(float)i/count);
            if(strokeSnap)
            {
                var snapped=CliffContours.SnapSingle((x,y)=>Stone(image,x,y),point.X,point.Y);
                point=new(snapped.X,snapped.Y);
            }
            var pixel=new V2(MathF.Round(point.X),MathF.Round(point.Y));
            if(CrestSketch.DoublesBack(crestPoints,pixel))
            {
                // A return pass over the same line edits the earlier leg
                // of this gesture. Both legs remain a single undo step.
                crestDraft=CrestSketch.DrawStencil(crestDraft??mapEdits,crestPoints,height,crestInk,crestExisting!,CliffLine.Crest);
                var tip=crestPoints[^1];
                crestPoints.Clear();
                crestPoints.Add(tip);
                var layout=Layout(crestDraft);
                crestInk=GetInk(layout,image);
                crestExisting=layout.Edits.Edges.ToHashSet();
            }
            if(crestPoints.Count==0 || crestPoints[^1]!=pixel)crestPoints.Add(pixel);
        }
        previousCrest=art;

        var draft=CrestSketch.DrawStencil(crestDraft??mapEdits,crestPoints,height,crestInk,crestExisting!,CliffLine.Crest);
        strokePreview=draft.SameGeometry(mapEdits)?null:draft;
    }

    void ExtendErase(ElevationImage image,Vector2 art)
    {
        eraseLayout??=Layout(mapEdits);
        eraseInk??=GetInk(eraseLayout,image);
        var from=previousErase??art;
        previousErase=art;
        float radius=EraseRadius/mapZoom;
        bool changed=false;
        foreach(var path in eraseInk.Segments)
        {
            if(erasedGuides.Contains(path.Part) || !TerrainGuideInk.Touches(new(from.X,from.Y),new(art.X,art.Y),radius,path.A,path.B))continue;
            changed|=erasedGuides.Add(path.Part);
            foreach(var alias in eraseLayout.Coincident(path.Part.Edge))
                erasedGuides.Add(path.Part with {Edge=alias});
        }
        foreach(var pin in eraseInk.Pins)
            if(TerrainGuideInk.Touches(new(from.X,from.Y),new(art.X,art.Y),radius,pin.Point,pin.Point))changed|=erasedPins.Add(pin.Cell);
        if(changed)strokePreview=mapEdits.EraseInk(erasedGuides,erasedPins);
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

    void ExtendFrontGuide(ElevationImage image,Vector2 art,bool snap)
    {
        const int cell=ElevationEdits.Cell;
        Vector2 from=previousFront??art;
        if(previousFront.HasValue && Vector2.DistanceSquared(from,art)<.45f)return;
        int first=(int)MathF.Floor(Math.Min(from.X,art.X)/cell),last=(int)MathF.Floor(Math.Max(from.X,art.X)/cell);
        var rough=frontGuide!;
        for(int col=first;col<=last;col++)
        {
            float x=(col+.5f)*cell;
            float t=from.X==art.X?1:Math.Clamp((x-from.X)/(art.X-from.X),0,1);
            rough[col]=from.Y+(art.Y-from.Y)*t;
        }

        int samples=Math.Clamp((int)MathF.Ceiling(Vector2.Distance(from,art)),1,256);
        for(int i=1;i<=samples;i++)
        {
            var point=Vector2.Lerp(from,art,(float)i/samples);
            if(snap)
            {
                int x=(int)MathF.Round(point.X);
                if(CliffContours.SnapRow(y=>Stone(image,x,y),point.Y,CliffLine.Toe) is int row)point.Y=row;
            }
            var pixel=new V2(MathF.Round(point.X),MathF.Round(point.Y));
            if(crestPoints.Count==0 || crestPoints[^1]!=pixel)crestPoints.Add(pixel);
        }
        previousFront=art;
        var course=CliffTracing.Fit(rough,cliffLine,(x,y)=>Stone(image,x,y),snap,radius:CliffContours.SnapRadius);
        strokeEdges!.Clear();
        strokeFronts!.Clear();
        int? before=null;
        foreach(var sample in course)
        {
            var key=CliffEdge.StrokeVertex(sample.Column*cell,sample.Row,cliffGuideHeight!.Value,
                before.HasValue?(sample.Column,before.Value):null);
            var edge=new CliffEdge(sample.Column,key.Y,true);
            strokeEdges.Add(edge);
            strokeFronts.Add(edge,CliffFront.Trace(edge,cliffLine,sample.Row,
                sample.Fitted?(int)MathF.Round(sample.Row):null,cliffLine==CliffLine.Crest?strokeHeight:null));
            before=key.Y;
        }
        var draft=mapEdits.WithCliffStroke(strokeEdges,cliffGuideHeight!.Value,strokeFronts,
            zScale:image.Scene.Frame.Reconstruction.ZScale);
        var draftLayout=Layout(draft);
        strokePreview=CrestSketch.DrawStencil(draft,crestPoints,cliffGuideHeight.Value,GetInk(draftLayout,image),
            draftLayout.Edits.Edges.ToHashSet(),CliffLine.Toe);
    }

    void RetargetAt(Vector2 art)
    {
        if(elevationImage is not ElevationImage image)return;
        var ink=GetInk(Layout(mapEdits),image);
        var from=previousRetarget??art;
        var motion=art-from;
        int steps=Math.Clamp((int)MathF.Ceiling(motion.Length()/2),1,128);
        bool changed=false;
        for(int step=1;step<=steps;step++)
        {
            var point=Vector2.Lerp(from,art,(float)step/steps);
            if(PickGuide(ink,point,CliffLine.Crest) is TerrainGuidePart pick)
                changed|=strokeEdges!.Add(pick.Edge);
        }
        if(changed)strokePreview=mapEdits.RetargetCrests(strokeEdges!,strokeHeight);
        previousRetarget=art;
    }

    CliffLayout Layout(ElevationEdits raw)
    {
        if(!ReferenceEquals(raw,fittedStrokes))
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
        });
    }

    TerrainGuidePart? PickGuide(TerrainGuideInk ink,Vector2 point,CliffLine role)
    {
        TerrainGuidePart? best=null;
        float radius=Math.Clamp(12/mapZoom,1.25f,12);
        float distance=radius*radius;
        foreach(var path in ink.Segments)
        {
            if(path.Part.Line!=role)continue;
            float d=TerrainGuideInk.DistanceSquared(new(point.X,point.Y),path.A,path.B);
            if(d>=distance)continue;
            distance=d;
            best=path.Part;
        }
        return best;
    }

    IReadOnlySet<CliffEdge> NudgeEdges()
    {
        if(!ReferenceEquals(nudgeEdgeSource,mapEdits.Edges))
        {
            nudgeEdgeSource=mapEdits.Edges;
            editableNudgeEdges=mapEdits.Edges.ToHashSet();
        }
        return editableNudgeEdges;
    }

    TerrainGuidePoint? PickNudgePoint(TerrainGuideInk ink,Vector2 point)=>
        ink.PickPoint(new(point.X,point.Y),Math.Clamp(10/mapZoom,.65f,10),
            Math.Clamp(5/mapZoom,.35f,2),NudgeEdges());

    void BeginNudge(Vector2 at)
    {
        if(elevationImage is not ElevationImage image)return;
        var ink=GetInk(Layout(mapEdits),image);
        nudgeSelection=PickNudgePoint(ink,at);
        if(nudgeSelection==null)
        {
            editStatus="Click a point on a cliff or base";
            return;
        }

        nudgeInk=ink;
        nudgeDragStart=at;
        lastNudge=default;
        elevationStroke++;
        editStatus="Drag the point or use the arrow keys";
    }

    ElevationEdits? Nudged(TerrainGuideInk ink,int dx,int dy,out TerrainGuidePoint? moved)
    {
        moved=null;
        if(dx==0 && dy==0 || nudgeSelection is not TerrainGuidePoint selected)return null;
        var at=selected.Point+new V2(dx,dy);
        var pieces=ink.MovePoint(selected,at,NudgeEdges());
        if(pieces.Length==0)return null;
        moved=selected.At(at);
        var draft=mapEdits.WithStencil(pieces);
        if(dy==0)return draft;
        var fronts=pieces.Where(piece=>piece.Line!=CliffLine.Single).Select(piece=>piece.Edge).ToHashSet();
        return draft with {NativeGuides=draft.NativeGuides.Where(edge=>!fronts.Contains(edge)).ToArray()};
    }

    void NudgeCliff(int x,int y)
    {
        if(nudgeDragStart!=null || elevationImage is not ElevationImage image)return;
        if(nudgeSelection==null)
        {
            editStatus="Click a point on a cliff or base";
            return;
        }
        var before=mapEdits;
        var after=Nudged(GetInk(Layout(before),image),x,y,out var moved);
        if(after==null)
        {
            editStatus="Keep the point distinct from its neighbors";
            return;
        }
        if(!before.SameGeometry(after) && SaveTerrain(before,after))
        {
            undoEdits.Push((before,after));
            nudgeSelection=moved;
        }
    }

    void CancelTerrainStroke()
    {
        editingStroke=false;
        panStart=null;
        nudgeDragStart=null;nudgePreview=null;nudgeInk=null;
        previousRetarget=null;previousFront=null;previousCrest=null;
        previousStroke=null;
        frontGuide=null;
        crestInk=null;crestDraft=null;crestExisting=null;crestPoints.Clear();
        strokeEdges=null;
        strokeFronts=null;
        strokePreview=null;
        strokeCells=null;
        cliffGuideHeight=null;
        previousErase=null;
        eraseInk=null;
        eraseLayout=null;
        erasedGuides.Clear();
        erasedPins.Clear();
    }

    void CommitTerrainStroke()
    {
        var updated=DesiredTerrain;
        var moved=nudgePreview;
        CancelTerrainStroke();
        if(updated.SameGeometry(mapEdits))return;
        var before=mapEdits;
        if(SaveTerrain(before,updated))
        {
            undoEdits.Push((before,updated));
            nudgeSelection=moved;
        }
    }

    bool SaveTerrain(ElevationEdits before,ElevationEdits after)
    {
        try
        {
            mapEdits=saveElevation(before,after);
            mapRebuilding=true;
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
        nudgeSelection=null;
        autoQueued=true;
        editStatus="Auto-fit scanning the visible terrain…";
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
        int cell=ElevationEdits.Cell;
        var bounds=new MapRegion(left,top,right-left,bottom-top);
        var original=Layout(mapEdits);
        autoPreviousEdges=original.Edits.Edges.ToHashSet();
        var refitted=CliffTracing.Refit(mapEdits,original,bounds,(x,y)=>Stone(image,x,y));
        var draft=CliffTracing.Initialize(refitted,bounds,(x,y)=>Stone(image,x,y),
            (x,y)=>TerrainOverlay.Pick(image.Scene,x-area.X,y-area.Y,land)?.Z,Plan);
        autoPreview=draft;
        int fronts=draft.Fronts.Length-mapEdits.Fronts.Length;
        int edges=draft.SingleEdges.Length-mapEdits.SingleEdges.Length;
        int adjusted=refitted.Fronts.Zip(mapEdits.Fronts).Count(pair=>pair.First!=pair.Second);
        int open=Layout(draft).OpenEnds.Count;
        editStatus=draft.SameGeometry(mapEdits)?"Auto-fit found no new guides or corrections":
            $"{fronts} new pairs · {adjusted} refit · {edges} edges · Enter apply";
        if(open>0)editStatus+=$" · {open} open tips to join";
        log.Log(editStatus,StardewModdingAPI.LogLevel.Trace);

        float? Plan(int x,int y)
        {
            int px=x*cell+cell/2-area.X,py=y*cell+cell/2-area.Y;
            if((uint)px>=image.Scene.W || (uint)py>=image.Scene.H)return null;
            var tile=land.Tile(px,py);
            if(tile.Water || tile.Deck || land.OrbitBackdropAt(px,py))return null;
            return land.PlanHeight(px+.5f,py+.5f);
        }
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
            case Keys.I:QueueAutoFit();break;
            case Keys.Enter:ApplyAutomaticGuides();break;
            case Keys.D1:terrainTool=TerrainTool.Height;break;
            case Keys.D2:terrainTool=TerrainTool.Cliff;break;
            case Keys.D3:terrainTool=TerrainTool.Erase;break;
            case Keys.N:
                CancelAutomaticGuides();
                terrainTool=TerrainTool.Nudge;editStatus="Click a point on a cliff or base";break;
            case Keys.Up or Keys.Down or Keys.Left or Keys.Right when terrainTool==TerrainTool.Nudge:
                var keys=Keyboard.GetState();
                int amount=keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift)?4:1;
                NudgeCliff(key==Keys.Left?-amount:key==Keys.Right?amount:0,
                    key==Keys.Up?-amount:key==Keys.Down?amount:0);
                return true;
            case Keys.T or Keys.E when CliffEditing:cliffLine=CliffLine.Crest;break;
            case Keys.B when CliffEditing:cliffLine=CliffLine.Toe;break;
            case Keys.P when CliffEditing:
                cliffLine=CliffLine.Retarget;
                editStatus="Drag over a saved crest to set its height";
                break;
            case Keys.OemOpenBrackets:
            case Keys.OemCloseBrackets:
                brushHeight=Math.Clamp(brushHeight+(key==Keys.OemOpenBrackets?-4:4),
                    ElevationEdits.Lowest,ElevationEdits.Highest);
                break;
            case Keys.Z:
                if(undoEdits.TryPeek(out var stroke) && SaveTerrain(stroke.After,stroke.Before))
                {
                    undoEdits.Pop();
                    nudgeSelection=null;
                }
                break;
            case Keys.G:showTerrainTools=!showTerrainTools;break;
            case Keys.V:showGrayElevation=!showGrayElevation;break;
            case Keys.R:
            case Keys.Home:mapZoom=DefaultMapZoom;mapCenter=FarmerArt();panStart=null;break;
            default:return false;
        }
        CancelTerrainStroke();
        if(terrainTool!=TerrainTool.Nudge)nudgeSelection=null;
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
        (Keys.D1,"1 Height"),(Keys.D2,"2 Cliff"),(Keys.D3,"3 Erase"),(Keys.N,"N Nudge"),(Keys.OemOpenBrackets,"−"),
        (Keys.OemCloseBrackets,"+"),(Keys.Z,"Z Undo"),(Keys.V,"V View"),(Keys.I,"I Auto-fit"),(Keys.G,"G Hide")
    };

    static readonly (Keys Key,string Text)[] CliffButtons={
        (Keys.T,"T Cliff"),(Keys.B,"B Base"),(Keys.P,"P Set saved crest")
    };

    static string HeightLabel(float height)=>FormattableString.Invariant($"{height:0.#}");
    string ButtonLabel(int i)=>i==5?HeightLabel(brushHeight)+" +":TerrainButtons[i].Text;
    int ButtonWidth(int i,bool cliff=false)=>(int)MathF.Ceiling(
        Game1.smallFont.MeasureString(cliff?CliffButtons[i].Text:ButtonLabel(i)).X)+14;

    Rectangle ToolBounds()
    {
        if(!showTerrainTools)return Rectangle.Empty;
        int width=4,height=(int)MathF.Ceiling(Game1.smallFont.LineSpacing)+6;
        for(int i=0;i<TerrainButtons.Length;i++)width+=ButtonWidth(i);
        return new(8,8,width,height);
    }

    Rectangle CliffToolBounds()
    {
        if(!showTerrainTools || !CliffEditing)return Rectangle.Empty;
        var tools=ToolBounds();
        int width=4;
        for(int i=0;i<CliffButtons.Length;i++)width+=ButtonWidth(i,true);
        return new(tools.X,tools.Bottom+3,width,tools.Height);
    }

    void ClickTerrainTools(int x,bool cliff)
    {
        var bounds=cliff?CliffToolBounds():ToolBounds();
        int left=bounds.X+2;
        var buttons=cliff?CliffButtons:TerrainButtons;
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
        TerrainGuidePoint? hover=null;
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
            var mouse=LiveLighting.TerrainPointer();
            if(terrainTool==TerrainTool.Nudge && nudgeDragStart==null && autoPreview==null &&
                panStart==null && InElevationCanvas(mouse.X,mouse.Y))
                hover=PickNudgePoint(ink,cam.World(mouse.X,mouse.Y));
            visibleInk.Clear();
            foreach(var path in ink.Segments)
            {
                if(path.A==path.B)continue;
                var a=cam.At(path.A.X,path.A.Y);
                var b=cam.At(path.B.X,path.B.Y);
                if(Math.Max(a.X,b.X)<-3 || Math.Min(a.X,b.X)>width+3 ||
                    Math.Max(a.Y,b.Y)<-3 || Math.Min(a.Y,b.Y)>height+3)continue;
                bool preview=strokeEdges?.Contains(path.Part.Edge)==true &&
                    TerrainGuideInk.SameLine(cliffLine,path.Part.Line);
                bool proposed=autoPreviousEdges!=null && !autoPreviousEdges.Contains(path.Part.Edge);
                Color color=path.Part.Line==CliffLine.Toe
                    ?(showGrayElevation?new(185,185,185):new(113,218,244))
                    :(showGrayElevation?Color.White:new(255,201,94));
                color=preview?Color.White:proposed?new Color(132,239,154):color;
                visibleInk.Add((a,b,color));
            }
            foreach(var path in visibleInk)Line(batch,path.A,path.B,Color.Black,3.5f);
            foreach(var path in visibleInk)Line(batch,path.A,path.B,path.Color,1.75f);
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
        if(terrainTool==TerrainTool.Nudge && autoPreview==null)
        {
            var selected=nudgePreview??nudgeSelection;
            if(hover is TerrainGuidePoint pick && pick.Point!=selected?.Point)
                DrawHandle(pick,8,Color.White);
            if(selected is TerrainGuidePoint point)
                DrawHandle(point,10,new Color(250,134,231));
        }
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

        void DrawHandle(TerrainGuidePoint point,int size,Color color)
        {
            var at=cam.At(point.Point.X,point.Point.Y);
            if(!InElevationCanvas((int)at.X,(int)at.Y))return;
            Square(batch,at,size,Color.Black);
            Square(batch,at,size-4,color);
        }
    }

    void DrawTerrainTools(SpriteBatch batch)
    {
        if(!showTerrainTools && autoPreview==null && !autoQueued)return;
        var bounds=ToolBounds();
        var shade=showGrayElevation?new Color(18,18,18,202):new Color(12,18,24,202);
        if(showTerrainTools)
        {
            DrawButtons(bounds,false);
            if(CliffEditing)DrawButtons(CliffToolBounds(),true);
        }
        void DrawButtons(Rectangle bar,bool cliff)
        {
            batch.Draw(Game1.staminaRect,bar,shade);
            int x=bar.X+2,count=cliff?CliffButtons.Length:TerrainButtons.Length;
            for(int i=0;i<count;i++)
            {
                int width=ButtonWidth(i,cliff);
                var activeCliff=cliffLine switch {CliffLine.Toe=>Keys.B,CliffLine.Retarget=>Keys.P,_=>Keys.T};
                if(cliff?CliffButtons[i].Key==activeCliff:i==(int)terrainTool)
                    batch.Draw(Game1.staminaRect,new Rectangle(x,bar.Y+2,width,bar.Height-4),showGrayElevation?new Color(74,74,74):new Color(53,82,88));
                batch.DrawString(Game1.smallFont,cliff?CliffButtons[i].Text:ButtonLabel(i),
                    new Vector2(x+7,bar.Y+2),Color.White);
                x+=width;
            }
        }
        var mouse=Canvas().World(Game1.getMouseX(true),Game1.getMouseY(true));
        string status=mapRebuilding && editStatus=="Saved"?"Updating…":editStatus;
        if(autoQueued || autoPreview!=null)
        {
            var message=Game1.smallFont.MeasureString(status);
            int bannerTop=showTerrainTools?bounds.Bottom+(CliffEditing?CliffToolBounds().Height+8:6):8;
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
            farmerTexture??=new Texture2D(first.GraphicsDevice,FarmerWidth,FarmerHeight);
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
