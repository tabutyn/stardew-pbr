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
    readonly record struct ElevationImage(Scene Scene,Survey Survey,uint[] Art,uint[] Tint);
    readonly record struct ElevationCanvas(Vector2 Origin,float Scale)
    {
        public Vector2 At(float x,float y)=>Origin+new Vector2(x,y)*Scale;
        public Vector2 World(int x,int y)=>(new Vector2(x,y)-Origin)/Scale;
    }
    const float DefaultMapZoom=3;
    const int FarmerWidth=32,FarmerHeight=40;
    float mapZoom=DefaultMapZoom,brushHeight;
    ElevationEdits mapEdits=ElevationEdits.Empty;
    readonly Stack<(ElevationEdits Before,ElevationEdits After)> undoEdits=new();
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
    Texture2D? elevationTexture,elevationTint,farmerTexture;
    bool showTerrainTools=true,showElevationTint=true;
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
            feet.Y-feet.Z+scene.Frame.Area.Y)*mapZoom,mapZoom);
    }

    void UpdateElevation(int x,int y,ButtonState button)
    {
        if(elevationWork is {IsCompleted:true} finished)
        {
            if(finished.IsCompletedSuccessfully && finished.Result.Scene==scene)
            {
                var ready=finished.Result;
                int w=ready.Scene.W,h=ready.Scene.H;
                if(elevationTexture==null || elevationTexture.Width!=w || elevationTexture.Height!=h)
                {
                    elevationTexture?.Dispose();
                    elevationTint?.Dispose();
                    elevationTexture=new Texture2D(first.GraphicsDevice,w,h);
                    elevationTint=new Texture2D(first.GraphicsDevice,w,h);
                }
                elevationTexture.SetData(ready.Art);
                elevationTint!.SetData(ready.Tint);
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
                var (art,tint)=TerrainOverlay.Build(source);
                var ground=await prepared.ConfigureAwait(false);
                int w=source.W,h=source.H+256;
                var pixels=new uint[w*h];
                var lens=new OrbitLens(w,h,V3.Zero,V2.Zero,1);
                var camera=new Survey(source.W,source.H,new(0,90),false,pixels,
                    lens:lens,mesh:ground,paint:false,calibration:source.Frame.Reconstruction,elevationMap:true);
                camera.Draw(source);
                return new ElevationImage(source,camera,art,tint);
            });
        }
        if(!editingStroke)return;
        if(!Game1.game1.IsActive){CancelTerrainStroke();return;}
        if(InElevationCanvas(x,y))ExtendTerrainStroke(x,y);
        if(button==ButtonState.Released)CommitTerrainStroke();
    }

    bool InElevationCanvas(int x,int y)=>x>=0 && x<Game1.uiViewport.Width &&
        y>=0 && y<Game1.uiViewport.Height && !ToolBounds().Contains(x,y);

    void BeginTerrainStroke(int x,int y)
    {
        if(!target.Elevation)return;
        if(ToolBounds().Contains(x,y)){ClickTerrainTools(x);return;}
        if(scene.Terrain==null || elevationImage==null || !InElevationCanvas(x,y))return;
        editingStroke=true;
        strokeEdges=new();
        strokeCells=new();
        previousStroke=null;
        ExtendTerrainStroke(x,y);
    }

    void ExtendTerrainStroke(int x,int y)
    {
        if(elevationImage is not ElevationImage image || At(image,Canvas().World(x,y)) is not V3 hit)return;
        var area=image.Scene.Frame.Area;
        float worldX=hit.X+area.X,worldY=hit.Y+area.Y;
        int newX=terrainTool==TerrainTool.Cliff?(int)MathF.Round(worldX/ElevationEdits.Cell):
            (int)MathF.Floor(worldX/ElevationEdits.Cell);
        int newY=terrainTool==TerrainTool.Cliff?(int)MathF.Round(worldY/ElevationEdits.Cell):
            (int)MathF.Floor(worldY/ElevationEdits.Cell);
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
        var after=new ElevationEdits(pins,edges);
        if(SaveTerrain(before,after))undoEdits.Push((before,after));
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
            case Keys.OemOpenBrackets:
            case Keys.OemCloseBrackets:
                brushHeight=Math.Clamp(brushHeight+(key==Keys.OemOpenBrackets?-4:4),
                    ElevationEdits.Lowest,ElevationEdits.Highest);
                break;
            case Keys.Z:
                if(undoEdits.TryPeek(out var stroke) && SaveTerrain(stroke.After,stroke.Before))undoEdits.Pop();
                break;
            case Keys.G:showTerrainTools=!showTerrainTools;break;
            case Keys.V:showElevationTint=!showElevationTint;break;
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

    static V3? At(ElevationImage image,Vector2 art)
    {
        var area=image.Scene.Frame.Area;
        return TerrainOverlay.Pick(image.Scene,(int)MathF.Floor(art.X-area.X),(int)MathF.Floor(art.Y-area.Y));
    }

    static float PlanHeight(ElevationImage image,float x,float y)
    {
        var area=image.Scene.Frame.Area;
        return image.Survey.SurfaceAt((int)MathF.Floor(x-area.X),(int)MathF.Floor(y-area.Y))?.Z??0;
    }

    static readonly (Keys Key,string Text)[] TerrainButtons={
        (Keys.D1,"1 Height"),(Keys.D2,"2 Cliff"),(Keys.D3,"3 Erase"),(Keys.OemOpenBrackets,"−"),
        (Keys.OemCloseBrackets,"+"),(Keys.Z,"Z Undo"),(Keys.V,"V Tint"),(Keys.G,"G Hide")
    };

    static string HeightLabel(float height)=>FormattableString.Invariant($"{height:0.#}");
    string ButtonLabel(int i)=>i==4?HeightLabel(brushHeight)+" +":TerrainButtons[i].Text;
    int ButtonWidth(int i)=>(int)MathF.Ceiling(Game1.smallFont.MeasureString(ButtonLabel(i)).X)+14;

    Rectangle ToolBounds()
    {
        if(!showTerrainTools)return Rectangle.Empty;
        int width=4,height=(int)MathF.Ceiling(Game1.smallFont.LineSpacing)+6;
        for(int i=0;i<TerrainButtons.Length;i++)width+=ButtonWidth(i);
        return new(8,8,width,height);
    }

    void ClickTerrainTools(int x)
    {
        int left=ToolBounds().X+2;
        for(int i=0;i<TerrainButtons.Length;i++)
        {
            int right=left+ButtonWidth(i);
            if(x<right){ElevationKey(TerrainButtons[i].Key);return;}
            left=right;
        }
    }

    void DrawElevation(SpriteBatch batch)
    {
        int height=Game1.uiViewport.Height,width=Game1.uiViewport.Width;
        var cam=Canvas();
        batch.Draw(Game1.staminaRect,new Rectangle(0,0,width,height),new Color(23,28,34));
        if(elevationTexture!=null && elevationImage is ElevationImage image)
        {
            var area=image.Scene.Frame.Area;
            var origin=cam.At(area.X,area.Y);
            batch.Draw(elevationTexture,origin,null,Color.White,0,Vector2.Zero,cam.Scale,SpriteEffects.None,0);
            if(showElevationTint)
                batch.Draw(elevationTint!,origin,null,Color.White*.30f,0,Vector2.Zero,cam.Scale,SpriteEffects.None,0);

            Color line=new(255,201,94),pin=new(133,237,252);
            foreach(var edge in mapEdits.Edges)DrawEdge(edge,line);
            if(strokeEdges!=null)foreach(var edge in strokeEdges)DrawEdge(edge,Color.White);
            foreach(var p in mapEdits.Pins)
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
                    Square(batch,Mark(x,y),6,terrainTool==TerrainTool.Erase?Color.Salmon:Color.White);
        }
        DrawLiveFarmer(batch,new(width*.5f,height*.5f));
        DrawTerrainTools(batch);

        Vector2 Mark(int x,int y)
        {
            float wx=(x+.5f)*ElevationEdits.Cell,wy=(y+.5f)*ElevationEdits.Cell;
            return cam.At(wx,wy-PlanHeight(elevationImage!.Value,wx,wy));
        }
        void DrawEdge(CliffEdge edge,Color color)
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
        var shade=new Color(12,18,24,202);
        batch.Draw(Game1.staminaRect,bounds,shade);
        int x=bounds.X+2;
        for(int i=0;i<TerrainButtons.Length;i++)
        {
            int width=ButtonWidth(i);
            if(i==(int)terrainTool)
                batch.Draw(Game1.staminaRect,new Rectangle(x,bounds.Y+2,width,bounds.Height-4),new Color(53,82,88));
            batch.DrawString(Game1.smallFont,ButtonLabel(i),new Vector2(x+7,bounds.Y+2),Color.White);
            x+=width;
        }
        var mouse=Canvas().World(Game1.getMouseX(),Game1.getMouseY());
        string status=mapRebuilding && editStatus=="Saved"?"Updating…":editStatus;
        if(elevationImage is ElevationImage map && At(map,mouse) is V3 hit)
        {
            float z=hit.Z*map.Scene.Frame.Reconstruction.ZScale;
            status=status.Length==0?$"Z {HeightLabel(z)}":$"Z {HeightLabel(z)}  ·  {status}";
        }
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
