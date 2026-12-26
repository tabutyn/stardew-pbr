using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    enum TerrainTool { Height,Cliff,Erase }
    readonly record struct ElevationImage(Scene Scene,Survey Survey,uint[] Pixels,int Width,int Height);
    readonly record struct ElevationCanvas(Vector2 Origin,float Scale)
    {
        public Vector2 At(float x,float y)=>Origin+new Vector2(x,y)*Scale;
        public Vector2 World(int x,int y)=>(new Vector2(x,y)-Origin)/Scale;
    }
    const float DefaultMapZoom=3;
    const int MapFooter=88,FarmerWidth=32,FarmerHeight=40;
    float mapZoom=DefaultMapZoom,brushHeight;
    ElevationEdits mapEdits=ElevationEdits.Empty;
    readonly Stack<ElevationEdits> undoEdits=new();
    HashSet<CliffEdge>? strokeEdges;
    HashSet<(int X,int Y)>? strokeCells;
    (int X,int Y)? previousStroke;
    TerrainTool terrainTool;
    bool editingStroke;
    bool heightChosen;
    string editStatus="";
    bool mapRebuilding;
    Scene? elevationRequested;
    Task<ElevationImage>? elevationWork;
    ElevationImage? elevationImage;
    Texture2D? elevationTexture,farmerTexture;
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
        if(!heightChosen)
        {
            brushHeight=MathF.Round(feet.Z*scene.Frame.Reconstruction.ZScale/4)*4;
            heightChosen=true;
        }
    }

    ElevationCanvas Canvas()
    {
        float width=Game1.uiViewport.Width,height=Game1.uiViewport.Height;
        return new(new Vector2(width*.5f,height*.5f)-new Vector2(feet.X+scene.Frame.Area.X,
            feet.Y+scene.Frame.Area.Y)*mapZoom,mapZoom);
    }

    void UpdateElevation(int x,int y,ButtonState button)
    {
        if(elevationWork is {IsCompleted:true} finished)
        {
            if(finished.IsCompletedSuccessfully && finished.Result.Scene==scene)
            {
                var ready=finished.Result;
                if(elevationTexture==null || elevationTexture.Width!=ready.Width || elevationTexture.Height!=ready.Height)
                {
                    elevationTexture?.Dispose();
                    elevationTexture=new Texture2D(first.GraphicsDevice,ready.Width,ready.Height);
                }
                elevationTexture.SetData(ready.Pixels);
                elevationImage=ready;
                var shownEdits=ready.Scene.Frame.ElevationEdits??ElevationEdits.Empty;
                mapRebuilding=!shownEdits.Pins.SequenceEqual(mapEdits.Pins) ||
                    !shownEdits.Edges.SequenceEqual(mapEdits.Edges);
            }
            else if(finished.Exception is { } error)
            {
                editStatus="Elevation preview could not reload.";
                log.Log(error.GetBaseException().Message,StardewModdingAPI.LogLevel.Warn);
            }
            elevationWork=null;
        }
        if(elevationWork==null && elevationRequested!=scene)
        {
            var source=elevationRequested=scene;
            var prepared=mesh;
            elevationWork=Task.Run(async()=>
            {
                var ground=await prepared.ConfigureAwait(false);
                int w=source.W,h=source.H+256;
                var pixels=new uint[w*h];
                var lens=new OrbitLens(w,h,V3.Zero,V2.Zero,1);
                var camera=new Survey(source.W,source.H,new(0,90),false,pixels,
                    lens:lens,mesh:ground,paint:false,calibration:source.Frame.Reconstruction,elevationMap:true);
                camera.Draw(source);
                return new ElevationImage(source,camera,pixels,w,h);
            });
        }
        if(!editingStroke)return;
        if(!Game1.game1.IsActive){CancelTerrainStroke();return;}
        if(InElevationCanvas(x,y))ExtendTerrainStroke(x,y);
        if(button==ButtonState.Released)CommitTerrainStroke();
    }

    bool InElevationCanvas(int x,int y)=>x>=0 && x<Game1.uiViewport.Width &&
        y>=0 && y<Game1.uiViewport.Height-MapFooter;

    void BeginTerrainStroke(int x,int y)
    {
        if(!target.Elevation || scene.Terrain==null || elevationImage==null || !InElevationCanvas(x,y))return;
        editingStroke=true;
        strokeEdges=new();
        strokeCells=new();
        previousStroke=null;
        ExtendTerrainStroke(x,y);
    }

    void ExtendTerrainStroke(int x,int y)
    {
        var world=Canvas().World(x,y);
        if(elevationImage is not ElevationImage image || At(image,world) is not V3 hit)return;
        int newX=terrainTool==TerrainTool.Cliff?(int)MathF.Round(world.X/ElevationEdits.Cell):
            (int)MathF.Floor(world.X/ElevationEdits.Cell);
        int newY=terrainTool==TerrainTool.Cliff?(int)MathF.Round(world.Y/ElevationEdits.Cell):
            (int)MathF.Floor(world.Y/ElevationEdits.Cell);
        var cursor=(X:newX,Y:newY);
        if(terrainTool==TerrainTool.Cliff)
        {
            if(previousStroke is { } prior)
                foreach(var edge in CliffEdge.Trace(prior,cursor))strokeEdges!.Add(edge);
        }
        else
        {
            var tile=image.Scene.Terrain?.Tile((int)hit.X,
                Math.Clamp((int)MathF.Floor(hit.Y-hit.Z),0,image.Scene.H-1));
            if(terrainTool==TerrainTool.Height && (tile?.Water==true || tile?.Deck==true))
            {
                editStatus="Water and bridge levels use the map data.";
                return;
            }
            var cells=strokeCells!;
            if(previousStroke is { } prior)
            {
                foreach(var edge in CliffEdge.Trace(prior,cursor))
                {
                    cells.Add((edge.X,edge.Y));
                    cells.Add(edge.Next);
                }
            }
            cells.Add(cursor);
        }
        previousStroke=cursor;
    }

    void CancelTerrainStroke()
    {
        editingStroke=false;
        previousStroke=null;
        strokeEdges=null;
        strokeCells=null;
    }

    void CommitTerrainStroke()
    {
        var pins=mapEdits.Pins;
        var edges=mapEdits.Edges;
        switch(terrainTool)
        {
            case TerrainTool.Cliff:
                edges=edges.Concat(strokeEdges!).Distinct().ToArray();
                break;
            case TerrainTool.Height:
                var cells=strokeCells!;
                pins=pins.Where(p=>!cells.Contains((p.X,p.Y)))
                    .Concat(cells.Select(p=>new HeightPin(p.X,p.Y,brushHeight))).ToArray();
                break;
            case TerrainTool.Erase:
                bool Hit(int x,int y)=>strokeCells!.Any(p=>Math.Abs(p.X-x)<=1 && Math.Abs(p.Y-y)<=1);
                pins=pins.Where(p=>!Hit(p.X,p.Y)).ToArray();
                edges=edges.Where(e=>!Hit(e.X,e.Y) && !Hit(e.Next.X,e.Next.Y)).ToArray();
                break;
        }
        CancelTerrainStroke();
        if(pins.SequenceEqual(mapEdits.Pins) && edges.SequenceEqual(mapEdits.Edges))return;
        var before=mapEdits;
        if(SaveTerrain(new(pins,edges)))undoEdits.Push(before);
    }

    bool SaveTerrain(ElevationEdits edits)
    {
        try
        {
            saveElevation(edits);
            mapEdits=edits;
            mapRebuilding=true;
            editStatus="Saved";
            return true;
        }
        catch(Exception error)
        {
            editStatus="Could not save this edit";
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
            case Keys.OemOpenBrackets:
            case Keys.OemCloseBrackets:
                brushHeight=Math.Clamp(brushHeight+(key==Keys.OemOpenBrackets?-4:4),
                    ElevationEdits.Lowest,ElevationEdits.Highest);
                break;
            case Keys.Z:
                if(undoEdits.TryPeek(out var original) && SaveTerrain(original))undoEdits.Pop();
                break;
            case Keys.R:
            case Keys.Home:mapZoom=DefaultMapZoom;break;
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

    static V3? At(ElevationImage image,Vector2 world)
    {
        var area=image.Scene.Frame.Area;
        var point=image.Survey.SurfaceAt((int)MathF.Floor(world.X-area.X),(int)MathF.Floor(world.Y-area.Y));
        return point is V3 hit && hit.X>=0 && hit.X<image.Scene.W?point:null;
    }

    void DrawElevation(SpriteBatch batch)
    {
        int height=Game1.uiViewport.Height,width=Game1.uiViewport.Width;
        var cam=Canvas();
        batch.Draw(Game1.staminaRect,new Rectangle(0,0,width,height),new Color(23,28,34));
        if(elevationTexture!=null && elevationImage is ElevationImage image)
        {
            var area=image.Scene.Frame.Area;
            batch.Draw(elevationTexture,cam.At(area.X,area.Y),null,Color.White,0,Vector2.Zero,cam.Scale,SpriteEffects.None,0);
            DrawElevationGrid(batch,cam,width,height-MapFooter,area);
        }

        Color line=new(255,201,94),pin=new(133,237,252);
        foreach(var edge in mapEdits.Edges)DrawEdge(edge,line);
        if(strokeEdges!=null)foreach(var edge in strokeEdges)DrawEdge(edge,Color.White);
        foreach(var p in mapEdits.Pins)
        {
            var pos=cam.At((p.X+.5f)*ElevationEdits.Cell,(p.Y+.5f)*ElevationEdits.Cell);
            if(pos.X<0 || pos.X>width || pos.Y<0 || pos.Y>height-MapFooter)continue;
            Square(batch,pos,8,Color.Black);
            Square(batch,pos,5,pin);
            if(mapZoom>=4)
                batch.DrawString(Game1.smallFont,$"{p.Height:0.#}",pos+new Vector2(6,-11),pin);
        }
        if(strokeCells!=null)
            foreach(var (x,y) in strokeCells)
                Square(batch,cam.At((x+.5f)*ElevationEdits.Cell,(y+.5f)*ElevationEdits.Cell),6,
                    terrainTool==TerrainTool.Erase?Color.Salmon:Color.White);

        DrawLiveFarmer(batch,new(width*.5f,height*.5f));
        batch.Draw(Game1.staminaRect,new Rectangle(0,height-MapFooter,width,MapFooter),new Color(18,26,35));
        batch.DrawString(Game1.smallFont,
            $"[1] Height   [2] Cliff   [3] Erase     {terrainTool}   {brushHeight:0.#} px     [ ] Adjust     Z Undo",
            new Vector2(14,height-82),Color.White);
        batch.DrawString(Game1.smallFont,"Drag to edit  ·  Right-click sample  ·  Wheel zoom  ·  Home reset  ·  H orbit",
            new Vector2(14,height-56),Color.Wheat);
        var mouse=cam.World(Game1.getMouseX(),Game1.getMouseY());
        string info=elevationImage is ElevationImage visibleMap && At(visibleMap,mouse) is V3 hit
            ?FormattableString.Invariant($"X {mouse.X:0}   Y {mouse.Y:0}   Elevation {hit.Z*visibleMap.Scene.Frame.Reconstruction.ZScale:0.0}   ")
            :"";
        batch.DrawString(Game1.smallFont,info+(mapRebuilding && editStatus=="Saved"?"Rebuilding terrain…":editStatus),
            new Vector2(14,height-28),Color.LightGray);

        void DrawEdge(CliffEdge edge,Color color)
        {
            var a=cam.At(edge.X*ElevationEdits.Cell,edge.Y*ElevationEdits.Cell);
            if(a.X<-36 || a.X>width+36 || a.Y<-36 || a.Y>height-MapFooter+36)return;
            var next=edge.Next;
            Line(batch,a,cam.At(next.X*ElevationEdits.Cell,next.Y*ElevationEdits.Cell),color,2);
        }
    }

    static void DrawElevationGrid(SpriteBatch batch,ElevationCanvas cam,int width,int height,MapWindow area)
    {
        var world=cam.World(0,0);
        var end=cam.World(width,height);
        var color=new Color(16,25,32,75);
        int x=(int)MathF.Ceiling(Math.Max(world.X,area.X)/16)*16;
        for(;x<Math.Min(end.X,area.X+area.Width);x+=16)
            Line(batch,cam.At(x,Math.Max(world.Y,area.Y)),cam.At(x,Math.Min(end.Y,area.Y+area.Height)),color,1);
        int y=(int)MathF.Ceiling(Math.Max(world.Y,area.Y)/16)*16;
        for(;y<Math.Min(end.Y,area.Y+area.Height);y+=16)
            Line(batch,cam.At(Math.Max(world.X,area.X),y),cam.At(Math.Min(end.X,area.X+area.Width),y),color,1);
    }

    void DrawLiveFarmer(SpriteBatch batch,Vector2 at)
    {
        Square(batch,at,12,Color.Black);
        Square(batch,at,7,Color.White);
        var farmer=Array.Find(actors,a=>a.IsFarmer);
        if(farmer==null)return;
        if(farmerDrawn!=farmer)
        {
            farmerTexture??=new Texture2D(first.GraphicsDevice,FarmerWidth,FarmerHeight);
            for(int y=0;y<FarmerHeight;y++)
            for(int x=0;x<FarmerWidth;x++)
                farmerPixels[y*FarmerWidth+x]=farmer.Pixel(farmer.AnchorX+x-FarmerWidth/2,
                    farmer.AnchorY+y-FarmerHeight+4);
            farmerTexture.SetData(farmerPixels);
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
