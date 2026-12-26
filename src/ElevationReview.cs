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
    Vector2? panStart,nudgePoint;
    bool mapCentered,selectingNudge;
    readonly HashSet<CliffEdge> nudgeSelection=new();
    CliffLine? nudgeLine;
    ElevationEdits mapEdits=ElevationEdits.Empty;
    readonly Stack<(ElevationEdits Before,ElevationEdits After)> undoEdits=new();
    HashSet<CliffEdge>? strokeEdges;
    float? cliffGuideHeight;
    CliffLine cliffLine;
    Dictionary<CliffEdge,CliffFront>? strokeFronts;
    ElevationEdits? strokePreview;
    float previousCliffRow;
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
    readonly Dictionary<(int X,int Y,CliffLine Role),int?> contourCache=new();
    Texture2D? elevationTexture,elevationGray,farmerTexture;
    bool showTerrainTools=true,showGrayElevation=true,farmerGray;
    Cutout? farmerDrawn;
    readonly uint[] farmerPixels=new uint[FarmerWidth*FarmerHeight];

    void ToggleElevation()
    {
        drag=null;
        pan=null;
        CancelTerrainStroke();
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

    ElevationEdits DesiredTerrain=>strokePreview??mapEdits;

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
                contourCache.Clear();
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
    }

    void MoveTerrainPointer(int x,int y)
    {
        if(panStart==null && !selectingNudge && !editingStroke)return;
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
        if(selectingNudge)ExtendNudge(Canvas().World(x,y));
        else if(editingStroke)ExtendTerrainStroke(x,y);
    }

    void ReleaseTerrainPointer(int x,int y)
    {
        MoveTerrainPointer(x,y);
        panStart=null;selectingNudge=false;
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
        if(terrainTool==TerrainTool.Nudge)
        {
            nudgeSelection.Clear();nudgeLine=null;nudgePoint=null;
            selectingNudge=true;
            ExtendNudge(Canvas().World(x,y));
            return;
        }
        editingStroke=true;
        strokeHeight=brushHeight;
        elevationStroke++;
        strokeEdges=new();
        strokeFronts=new();
        strokeCells=new();
        previousStroke=null;
        ExtendTerrainStroke(x,y);
    }

    void ExtendTerrainStroke(int x,int y)
    {
        var art=Canvas().World(x,y);
        if(elevationImage is not ElevationImage image)return;
        var area=image.Scene.Frame.Area;
        if(art.X<area.X || art.X>=area.X+image.Scene.W || art.Y<area.Y || art.Y>=area.Y+image.Scene.H)return;
        if(terrainTool==TerrainTool.Cliff)
        {
            if(cliffLine==CliffLine.Retarget)
            {
                RetargetAt(art);
                return;
            }
            if(!cliffGuideHeight.HasValue)
            {
                if(At(image,art) is not V3 start)return;
                cliffGuideHeight=cliffLine==CliffLine.Crest
                    ?strokeHeight/image.Scene.Frame.Reconstruction.ZScale:start.Y+area.Y-art.Y;
            }
            var keys=Keyboard.GetState();
            bool snap=!keys.IsKeyDown(Keys.LeftAlt) && !keys.IsKeyDown(Keys.RightAlt);
            if(cliffLine==CliffLine.Single && snap)
            {
                var clean=CliffContours.SnapSingle((u,v)=>Stone(image,u,v),art.X,art.Y);
                art=new(clean.X,clean.Y);
            }
            var cursor=CliffEdge.StrokeVertex(art.X,art.Y,cliffGuideHeight.Value,previousStroke);
            if(previousStroke is { } prior)
                foreach(var edge in CliffEdge.Trace(prior,cursor))
                {
                    strokeEdges!.Add(edge);
                    if(cliffLine==CliffLine.Single || !edge.AlongX)continue;
                    float sourceX=(edge.X+.5f)*ElevationEdits.Cell;
                    float t=cursor.X==prior.X?.5f:Math.Clamp(
                        (edge.X+.5f-prior.X)/(cursor.X-prior.X),0,1);
                    float row=previousCliffRow+(art.Y-previousCliffRow)*t;
                    var edgeRow=snap?SnapFrontRow(image,(int)sourceX,row,cliffLine):null;
                    strokeFronts![edge]=CliffFront.Trace(edge,cliffLine,row,edgeRow,
                        cliffLine==CliffLine.Crest?strokeHeight:null);
                }
            if(previousStroke!=cursor && strokeEdges is {Count:>0})
                strokePreview=mapEdits.WithCliffStroke(strokeEdges,cliffGuideHeight.Value,
                    cliffLine==CliffLine.Single?null:strokeFronts,cliffLine==CliffLine.Single,
                    image.Scene.Frame.Reconstruction.ZScale);
            previousCliffRow=art.Y;
            previousStroke=cursor;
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
            strokePreview=terrainTool==TerrainTool.Height
                ?mapEdits with {Pins=mapEdits.Pins.Where(p=>!cells.Contains((p.X,p.Y)))
                    .Concat(cells.Select(p=>new HeightPin(p.X,p.Y,strokeHeight))).ToArray()}
                :mapEdits.Erase((cx,cy)=>cells.Any(p=>Math.Abs(p.X-cx)<=1 && Math.Abs(p.Y-cy)<=1));
        previousStroke=cell;
    }

    void RetargetAt(Vector2 art)
    {
        if(elevationImage is not ElevationImage image)return;
        var layout=Layout(mapEdits);
        var start=previousRetarget??art;
        int steps=Math.Clamp((int)MathF.Ceiling(Vector2.Distance(start,art)/2),1,128);
        bool changed=false;
        for(int step=0;step<=steps;step++)
        {
            var sample=Vector2.Lerp(start,art,step/(float)steps);
            CliffFront? picked=null;
            float radius=CliffContours.SnapRadius;
            foreach(var front in layout.Edits.Fronts)
            {
                int left=front.Edge.X*ElevationEdits.Cell;
                float x=Math.Clamp(sample.X,left,left+ElevationEdits.Cell);
                if(GuideRow(image,front,CliffLine.Crest,(int)MathF.Round(x)) is not float row)continue;
                float dx=sample.X-x;
                float dy=sample.Y-row,distance=MathF.Sqrt(dx*dx+dy*dy);
                if(distance>=radius)continue;
                radius=distance;
                picked=front;
            }
            if(picked is CliffFront mark)changed|=strokeEdges!.Add(layout.Source(mark.Edge));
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

    float? GuideRow(ElevationImage image,CliffFront front,CliffLine role,int x)
    {
        if(role==CliffLine.Crest && front.TargetHeight.HasValue)return front.CrestGuide;
        int? snap=front.Snapped(role) && front.Anchor(role) is float row?SnapFrontRow(image,x,row,role):null;
        return front.GuidedRow(role,snap);
    }

    void ExtendNudge(Vector2 to)
    {
        if(elevationImage is not ElevationImage image)return;
        var layout=Layout(mapEdits);
        var from=nudgePoint??to;
        int steps=Math.Clamp((int)MathF.Ceiling(Vector2.Distance(from,to)/2),1,128);
        for(int step=1;step<=steps;step++)
        {
            var point=Vector2.Lerp(from,to,(float)step/steps);
            CliffEdge? best=null;
            CliffLine side=default;
            float distance=CliffContours.SnapRadius*CliffContours.SnapRadius+4;
            foreach(var front in layout.Edits.Fronts)
            {
                int start=front.Edge.X*ElevationEdits.Cell;
                int x=Math.Clamp((int)MathF.Round(point.X),start,start+ElevationEdits.Cell);
                float dx=point.X-x;
                if(dx*dx>distance)continue;
                if(nudgeLine is null or CliffLine.Crest)Test(CliffLine.Crest);
                if(nudgeLine is null or CliffLine.Toe)Test(CliffLine.Toe);
                void Test(CliffLine role)
                {
                    if(GuideRow(image,front,role,x) is not float row)return;
                    float dy=point.Y-row,d=dx*dx+dy*dy;
                    if(d>=distance)return;
                    distance=d;side=role;best=front.Edge;
                }
            }
            if(best is not CliffEdge picked)continue;
            nudgeSelection.Add(layout.Source(picked));
            nudgeLine=side;
        }
        nudgePoint=to;
        editStatus=nudgeSelection.Count>0?"↑ or ↓ to nudge":"Select a crest or base";
    }

    void NudgeCliff(int step)
    {
        if(nudgeLine is not CliffLine line || nudgeSelection.Count==0)
        {
            editStatus="Select a crest or base";
            return;
        }
        var before=mapEdits;
        var after=before.Nudge(nudgeSelection,line,step);
        if(!before.Fronts.SequenceEqual(after.Fronts) && SaveTerrain(before,after))undoEdits.Push((before,after));
    }

    void CancelTerrainStroke()
    {
        editingStroke=false;
        panStart=null;
        selectingNudge=false;
        previousRetarget=null;
        previousStroke=null;
        strokeEdges=null;
        strokeFronts=null;
        strokePreview=null;
        strokeCells=null;
        cliffGuideHeight=null;
    }

    void CommitTerrainStroke()
    {
        var updated=DesiredTerrain;
        CancelTerrainStroke();
        if(updated.SameGeometry(mapEdits))return;
        var before=mapEdits;
        if(SaveTerrain(before,updated))undoEdits.Push((before,updated));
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

    bool ElevationKey(Keys key)
    {
        switch(key)
        {
            case Keys.D1:terrainTool=TerrainTool.Height;break;
            case Keys.D2:terrainTool=TerrainTool.Cliff;break;
            case Keys.D3:terrainTool=TerrainTool.Erase;break;
            case Keys.N:terrainTool=TerrainTool.Nudge;editStatus="Select a crest or base";break;
            case Keys.Up or Keys.Down when terrainTool==TerrainTool.Nudge:
                var keys=Keyboard.GetState();
                int amount=keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift)?4:1;
                NudgeCliff(key==Keys.Up?-amount:amount);
                break;
            case Keys.T when CliffEditing:cliffLine=CliffLine.Crest;break;
            case Keys.B when CliffEditing:cliffLine=CliffLine.Toe;break;
            case Keys.E when CliffEditing:cliffLine=CliffLine.Single;break;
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
                if(undoEdits.TryPeek(out var stroke) && SaveTerrain(stroke.After,stroke.Before))undoEdits.Pop();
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

    int? SnapFrontRow(ElevationImage image,int x,float y,CliffLine role)
    {
        var key=(X:x,Y:(int)MathF.Round(y),Role:role);
        if(contourCache.TryGetValue(key,out var row))return row;
        return contourCache[key]=CliffContours.SnapRow(sample=>Stone(image,x,sample),key.Y,role);
    }

    static float PlanHeight(ElevationImage image,float x,float y)
    {
        var area=image.Scene.Frame.Area;
        return image.Land?.PlanHeight(x-area.X,y-area.Y)??0;
    }

    static readonly (Keys Key,string Text)[] TerrainButtons={
        (Keys.D1,"1 Height"),(Keys.D2,"2 Cliff"),(Keys.D3,"3 Erase"),(Keys.N,"N Nudge"),(Keys.OemOpenBrackets,"−"),
        (Keys.OemCloseBrackets,"+"),(Keys.Z,"Z Undo"),(Keys.V,"V View"),(Keys.G,"G Hide")
    };

    static readonly (Keys Key,string Text)[] CliffButtons={
        (Keys.T,"T Crest"),(Keys.B,"B Base"),(Keys.E,"E Side/back"),(Keys.P,"P Set saved crest")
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
            Color line=showGrayElevation?Color.White:new(255,201,94);
            Color pin=showGrayElevation?Color.White:new(133,237,252);
            var displayed=Layout(DesiredTerrain).Edits;
            var native=displayed.NativeGuides.ToHashSet();
            var fronts=displayed.Fronts.Select(mark=>mark.Edge).ToHashSet();

            foreach(var front in displayed.Fronts)
                DrawFront(front,strokeEdges?.Contains(fittedCliffs!.Source(front.Edge))==true,image);
            for(int i=0;i<displayed.Edges.Length;i++)
                if(!fronts.Contains(displayed.Edges[i]))
                {
                    var edge=displayed.Edges[i];
                    var edgeColor=!showGrayElevation && native.Contains(edge)?new Color(150,235,212):line;
                    DrawEdge(edge,strokeEdges?.Contains(edge)==true?Color.White:edgeColor,displayed.GuideHeight(i));
                }
            foreach(var p in displayed.Pins)
            {
                var pos=Mark(p.X,p.Y);
                if(pos.X<0 || pos.X>width || pos.Y<0 || pos.Y>height)continue;
                Square(batch,pos,8,Color.Black);
                Square(batch,pos,5,pin);
                if(mapZoom>=4)
                    batch.DrawString(Game1.smallFont,HeightLabel(p.Height),pos+new Vector2(6,-11),pin);
            }
            if(strokeCells!=null)
                foreach(var (x,y) in strokeCells)
                    Square(batch,Mark(x,y),6,terrainTool==TerrainTool.Erase && !showGrayElevation?Color.Salmon:Color.White);
        }
        var farmer=FarmerArt();
        DrawLiveFarmer(batch,cam.At(farmer.X,farmer.Y));
        DrawTerrainTools(batch);

        Vector2 Mark(int x,int y)
        {
            float wx=(x+.5f)*ElevationEdits.Cell,wy=(y+.5f)*ElevationEdits.Cell;
            return cam.At(wx,wy-PlanHeight(elevationImage!.Value,wx,wy));
        }
        void DrawFront(CliffFront front,bool preview,ElevationImage image)
        {
            int start=front.Edge.X*ElevationEdits.Cell;
            if((front.CrestGuide??front.ToeGuide) is not float top)return;
            float bottom=front.ToeGuide??top;
            var a=cam.At(start,top);
            var b=cam.At(start+ElevationEdits.Cell,bottom);
            float slack=CliffContours.SnapRadius*cam.Scale+2;
            if(b.X<0 || a.X>width || a.Y>height+slack || b.Y<-slack)return;

            Span<float> crest=stackalloc float[ElevationEdits.Cell+1];
            Span<float> toe=stackalloc float[ElevationEdits.Cell+1];
            for(int i=0;i<crest.Length;i++)
            {
                int x=start+i;
                var adjacent=i is 0 or ElevationEdits.Cell?fittedCliffs!.NextGuide(front.Edge,i!=0):null;
                crest[i]=CourseRow(CliffLine.Crest,x,adjacent);
                toe[i]=CourseRow(CliffLine.Toe,x,adjacent);
            }
            bool selected=terrainTool==TerrainTool.Nudge && nudgeSelection.Contains(fittedCliffs!.Source(front.Edge));
            if(front.CrestGuide.HasValue)
                DrawCourse(crest,LineColor(CliffLine.Crest,showGrayElevation?Color.White:new Color(255,201,94)));
            if(front.ToeGuide.HasValue)
                DrawCourse(toe,LineColor(CliffLine.Toe,showGrayElevation?new Color(185,185,185):new Color(113,218,244)));

            Color LineColor(CliffLine role,Color color)=>selected && nudgeLine==role?new Color(250,134,231):
                preview && cliffLine==role?Color.White:color;

            float CourseRow(CliffLine role,int x,CliffFront? adjacent)
            {
                float here=GuideRow(image,front,role,x)??0;
                return adjacent is CliffFront next && GuideRow(image,next,role,x) is float there?(here+there)*.5f:here;
            }

            void DrawCourse(ReadOnlySpan<float> rows,Color color)
            {
                var point=cam.At(start,rows[0]);
                for(int i=1;i<rows.Length;i++)
                {
                    var next=cam.At(start+i,rows[i]);
                    var corner=new Vector2(next.X,point.Y);
                    Line(batch,point,corner,Color.Black,3.5f);
                    Line(batch,point,corner,color,1.75f);
                    if(corner.Y!=next.Y)
                    {
                        Line(batch,corner,next,Color.Black,3.5f);
                        Line(batch,corner,next,color,1.75f);
                    }
                    point=next;
                }
            }
        }

        void DrawEdge(CliffEdge edge,Color color,float? guideHeight)
        {
            var next=edge.Next;
            var a=Lip(edge.X,edge.Y);
            var b=Lip(next.X,next.Y);
            if(Math.Max(a.X,b.X)<0 || Math.Min(a.X,b.X)>width ||
                Math.Max(a.Y,b.Y)<0 || Math.Min(a.Y,b.Y)>height)return;
            Line(batch,a,b,Color.Black,4);
            Line(batch,a,b,color,2);
            Vector2 Lip(int x,int y)
            {
                float wx=x*ElevationEdits.Cell,wy=y*ElevationEdits.Cell;
                if(guideHeight is float fixedZ)return cam.At(wx,wy-fixedZ);
                var map=elevationImage!.Value;
                float z=Math.Max(PlanHeight(map,wx,wy),
                    PlanHeight(map,wx-(edge.AlongX?0:1),wy-(edge.AlongX?1:0)));
                return cam.At(wx,wy-z);
            }
        }
    }

    void DrawTerrainTools(SpriteBatch batch)
    {
        if(!showTerrainTools)return;
        var bounds=ToolBounds();
        var shade=showGrayElevation?new Color(18,18,18,202):new Color(12,18,24,202);
        DrawButtons(bounds,false);
        if(CliffEditing)DrawButtons(CliffToolBounds(),true);
        void DrawButtons(Rectangle bar,bool cliff)
        {
            batch.Draw(Game1.staminaRect,bar,shade);
            int x=bar.X+2,count=cliff?CliffButtons.Length:TerrainButtons.Length;
            for(int i=0;i<count;i++)
            {
                int width=ButtonWidth(i,cliff);
                if(i==(cliff?(int)cliffLine:(int)terrainTool))
                    batch.Draw(Game1.staminaRect,new Rectangle(x,bar.Y+2,width,bar.Height-4),showGrayElevation?new Color(74,74,74):new Color(53,82,88));
                batch.DrawString(Game1.smallFont,cliff?CliffButtons[i].Text:ButtonLabel(i),
                    new Vector2(x+7,bar.Y+2),Color.White);
                x+=width;
            }
        }
        var mouse=Canvas().World(Game1.getMouseX(true),Game1.getMouseY(true));
        string status=mapRebuilding && editStatus=="Saved"?"Updating…":editStatus;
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
        batch.Draw(pixel,a,null,color,MathF.Atan2(delta.Y,delta.X),new Vector2(0,pixel.Height*.5f),
            new Vector2(delta.Length()/pixel.Width,width/pixel.Height),SpriteEffects.None,0);
    }
}
