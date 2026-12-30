using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Enums;
using StardewModdingAPI.Events;
using StardewValley;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

// Observe the game's own world target. No desktop capture and no continuous
// readbacks. A direct-to-backbuffer frame must be read before presentation.
internal sealed partial class ReviewYard
{
    readonly RenderTargetBinding[] noteTarget=new RenderTargetBinding[1];
    RenderTarget2D? lastWorld;
    GameLocation? lastPlace;

    [EventPriority(EventPriority.Low)]
    internal void ObserveWorld(object? sender,RenderedWorldEventArgs e)
    {
        if(Game1.game1.takingMapScreenshot)return;
        var device=e.SpriteBatch.GraphicsDevice;
        lastWorld=null;
        if(editor.AwaitingFrame && lastPlace!=Game1.currentLocation)editor.MissedFrame();
        lastPlace=Game1.currentLocation;
        if(live.Orbiting)return;
        if(device.RenderTargetCount==1)
        {
            device.GetRenderTargets(noteTarget);
            lastWorld=noteTarget[0].RenderTarget as RenderTarget2D;
            noteTarget[0]=default;
        }
        if(!editor.AwaitingFrame)return;
        // Never read unrelated UI, another viewport or a different room.
        if(Game1.activeClickableMenu!=null || Context.IsSplitScreen || device.RenderTargetCount>1)
        {
            editor.MissedFrame();
            return;
        }
        e.SpriteBatch.End();
        try {editor.ReadFrame(lastWorld,device);}
        finally {e.SpriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);}
    }

    internal WorldNote? CreateOrbitNote(V3 hit,NoteSurface? owner)
    {
        var note=CreateNote(hit);
        if(note!=null && owner!=null)Identify(note,owner);
        return note;
    }

    void EditWorld(WorldNote draft,ICursorPosition cursor)
    {
        var pixel=(cursor.AbsolutePixels/4f).ToPoint();
        var v=Game1.viewport;
        var surface=live.ReviewOwner(pixel);
        if(surface!=null)Identify(draft,surface);
        editor.Open(draft,false,live.ReviewScene);
        var mouse=cursor.ScreenPixels;
        editor.Observe(surface,"Game",live.ReviewChannel,mouse.X/v.Width,mouse.Y/v.Height,
            zoom:Game1.options.zoomLevel);
        if(lastWorld is {IsDisposed:false,RenderTargetUsage:RenderTargetUsage.PreserveContents} &&
           lastPlace==Game1.currentLocation && !Context.IsSplitScreen)
            editor.ReadFrame(lastWorld);
    }

    // A review station still owns its model-relative coordinates. In the
    // live world, an actor in front of a landmark must win over that landmark.
    void Identify(WorldNote note,NoteSurface surface)
    {
        if(Active && note.ModelId!=null)return;
        if(surface.Owner<0 && surface.Kind!="Terrain")
        {
            note.ModelId=null;note.ModelRevision=null;note.ModelName=null;
        }
        if(note.ModelId!=null)return;
        string key=surface.Id;
        if(surface.Design!=null && entries.ContainsKey("town:"+surface.Design))
            key="town:"+surface.Design;
        if(!entries.TryGetValue(key,out var entry))return;
        note.ModelId=key;
        note.ModelName=entry.Name;
        note.ModelRevision=entry.GeometryRevision;
    }
}

internal sealed partial class WorldNoteEditor
{
    internal static string? Build;
    NotePicture? picture;
    Vector2 aim;
    internal bool AwaitingFrame {get;private set;}

    internal void Observe(NoteSurface? surface,string camera,string channel,float x,float y,
        float? yaw=null,float? elevation=null,float? zoom=null)
    {
        if(editing==null)return;
        if(surface==null)
        {
            var tile=editing.GroundSprite??=ReadTile(editing);
            surface=new(tile==null?$"surface:{editing.Map}:{(int)editing.X}:{(int)(editing.Y-editing.Z)}":
                $"tile:{ShoreCatalog.Family(tile.Sheet)}:{tile.Layer}:{tile.Number}",
                "Terrain","Unidentified",-1,(int)editing.X,(int)(editing.Y-editing.Z),1,1);
        }
        editing.Attach(surface,camera,channel,Build,yaw,elevation,zoom);
        aim=new(x,y);
        AwaitingFrame=true;
    }

    internal void ReadFrame(Texture2D? target,GraphicsDevice? back=null,Texture2D? underneath=null,byte amount=255)
    {
        if(!AwaitingFrame || editing==null)return;
        try
        {
            int width=target?.Width??back!.PresentationParameters.BackBufferWidth;
            int height=target?.Height??back!.PresentationParameters.BackBufferHeight;
            if(target!=null && target.Format!=SurfaceFormat.Color)
                throw new InvalidOperationException($"Unsupported note target {target.Format}");
            var pixels=new uint[checked(width*height)];
            if(target!=null)target.GetData(pixels);
            else back!.GetBackBufferData(pixels);
            if(underneath!=null && amount<255)
            {
                var prior=new uint[pixels.Length];
                underneath.GetData(prior);
                NotePicture.Crossfade(pixels,prior,amount);
            }
            picture=NotePicture.Mark(width,height,aim.X*width,aim.Y*height,pixels);
            AwaitingFrame=false;
        }
        catch(Exception e)
        {
            log.Log($"Could not capture note image. {e.Message}",LogLevel.Warn);
            MissedFrame();
        }
    }

    internal void MissedFrame()
    {
        AwaitingFrame=false;
        noteError="Image unavailable. You can still save the note and target.";
    }
}
