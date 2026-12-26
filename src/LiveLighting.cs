using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace StardewPBR;

// Cache stationary geometry on entry. Only the visible light field is
// uploaded. The actual game renders movement, water, tools and effects.
internal sealed class LiveLighting
{
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly BlendState multiply=new()
    {
        ColorSourceBlend=Blend.DestinationColor, ColorDestinationBlend=Blend.SourceAlpha,
        AlphaSourceBlend=Blend.Zero,AlphaDestinationBlend=Blend.One
    };
    readonly BlendState add=new()
    {
        ColorSourceBlend=Blend.One, ColorDestinationBlend=Blend.One,
        AlphaSourceBlend=Blend.Zero,AlphaDestinationBlend=Blend.One
    };
    bool enabled=true;
    DisplayMode mode=DisplayMode.Lit;
    int delay=12;
    Farm? farm;
    int w,h;
    Task<Lighting>? build;
    Task? pending;
    LightWindow? work,ready;
    Texture2D? scale,emit;
    Texture2D? patchScale,patchEmit;
    Rectangle patchBounds;
    Vector2 patchOffset;
    View? shown;
    Capture.ActorPass actors=new();
    Cutout[]? displayedActors;
    internal DisplayMode VisibleMode=>enabled && Available() && farm==Game1.currentLocation &&
        shown?.Mode==mode ? mode : DisplayMode.Lit;

    public LiveLighting(IModHelper helper,IMonitor log)
    {
        this.helper=helper;this.log=log;
        var events=helper.Events;
        events.GameLoop.UpdateTicked+=Tick;
        events.Display.RenderingWorld+=(_,_)=>{
            SurfaceCursor.Active=false;
            actors.End();
            if(enabled && Available() && farm==Game1.currentLocation && shown!=null &&
                !Game1.eventUp && !Game1.game1.takingMapScreenshot && Game1.activeClickableMenu is not PreviewMenu)
                actors.Begin();
        };
        events.Display.RenderedWorld+=Draw;
        events.Display.Rendered+=(_,_)=>actors.End();
        events.GameLoop.ReturnedToTitle+=(_,_)=>Reset();
        events.GameLoop.DayStarted+=(_,_)=>Reset();
        events.Player.Warped+=(_,e)=>{if(e.IsLocalPlayer)Reset();};
        events.World.ObjectListChanged+=(_,e)=>Invalidate(e.Location);
        events.World.TerrainFeatureListChanged+=(_,e)=>Invalidate(e.Location);
        events.World.BuildingListChanged+=(_,e)=>Invalidate(e.Location);
        events.Input.ButtonPressed+=(_,e)=>{
            if(e.Button==SButton.F6 && enabled && Context.IsPlayerFree && Available())
            {
                helper.Input.Suppress(e.Button);
                mode=(DisplayMode)(((int)mode+1)%3);
                Game1.addHUDMessage(new HUDMessage(mode switch {
                    DisplayMode.Geometry=>"Proxy geometry · Left drag to rotate",
                    DisplayMode.SurfaceNormals=>"Surface normals · Left drag to rotate",_=>"Live lighting"
                },2));
                return;
            }
            if(e.Button!=SButton.F8 || !Context.IsPlayerFree || !Available())return;
            helper.Input.Suppress(e.Button);
            enabled=!enabled;
            mode=DisplayMode.Lit;
            Reset();
            Game1.addHUDMessage(new HUDMessage(enabled?"Mouse lantern on":"Mouse lantern off",2));
        };
    }

    static bool Available()=>Context.IsWorldReady && Game1.currentLocation is Farm &&
        !Context.IsMultiplayer && !Context.IsSplitScreen;
    void Invalidate(GameLocation location)
    {
        if(farm==location)delay=45;
    }
    void Reset()
    {
        SurfaceCursor.Active=false;
        actors.End();
        actors=new();
        displayedActors=null;
        scale?.Dispose();emit?.Dispose();
        patchScale?.Dispose();patchEmit?.Dispose();
        patchScale=patchEmit=null;patchBounds=default;
        scale=null;emit=null;farm=null;build=null;pending=null;shown=null;work=ready=null;
        delay=12;
    }
    void Fail(Exception error)
    {
        enabled=false;
        Reset();
        log.Log($"Live lighting was disabled. Press F8 to retry. {error}",LogLevel.Error);
    }
    void Tick(object? sender,UpdateTickedEventArgs e)
    {
        if(!enabled || !Available() || !Context.IsPlayerFree || Game1.eventUp || Game1.fadeToBlack)return;
        try
        {
            if(delay<=0||Game1.player.UsingTool||--delay>0)return;
            if(build is {IsCompleted:false} || pending is {IsCompleted:false}){delay=5;return;}
            farm=(Farm)Game1.currentLocation;
            var frame=Capture.Take(farm,true);
            w=frame.Width;h=frame.Height;
            pending=null;
            shown=null;
            displayedActors=null;
            ready=null;
            work=new LightWindow(0,0);
            build=Task.Run(()=>new Lighting(new Scene(frame)));
            log.Log($"Building live lighting for {w} x {h} pixels, {frame.Trees?.Length} trees and {frame.Torches.Length} torches.",LogLevel.Trace);
        }
        catch(Exception ex){Fail(ex);}
    }

    View Current()
    {
        var area=Game1.viewport;
        var p=helper.Input.GetCursorPosition().AbsolutePixels;
        int width=Math.Min(w,area.Width/4+66),height=Math.Min(h,area.Height/4+66);
        int x=Math.Clamp(area.X/4-32,0,w-width),y=Math.Clamp(area.Y/4-32,0,h-height);
        return new(x,y,width,height,Math.Clamp((int)(p.X/4),0,w-1),Math.Clamp((int)(p.Y/4),0,h-1),mode);
    }
    void Draw(object? sender,RenderedWorldEventArgs e)
    {
        if(!enabled || !Available() || farm!=Game1.currentLocation || Game1.eventUp ||
            Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is PreviewMenu ||
            build is not {IsCompleted:true} || work==null){actors.End();return;}
        try
        {
            // Flush deferred world sprites before reading this frame's UVs.
            var batch=e.SpriteBatch;
            batch.End();
            actors.End();
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
            var shapes=actors.Collect();
            if(build.Exception!=null)throw build.Exception;
            var renderer=build.Result;
            bool fresh=false;
            if(pending is {IsCompleted:true})
            {
                if(pending.Exception!=null)throw pending.Exception;
                (ready,work)=(work,ready??new LightWindow(0,0));
                fresh=true;
                pending=null;
            }
            if(pending==null)
            {
                var v=Current();
                if(ready==null || ready.View!=v || (mode==DisplayMode.Lit &&
                    renderer.Scene.Pick(v.LampX,v.LampY,shapes).Light!=ready.Source))
                {
                    if(work.Scale.Length<v.Width*v.Height)work=new LightWindow(v.Width,v.Height);
                    work.View=v;
                    work.Actors=shapes;
                    var target=work;
                    pending=Task.Run(()=>renderer.PrepareLive(target));
                }
            }
            if(ready!=null && (fresh || !ReferenceEquals(displayedActors,shapes)))
            {
                renderer.ComposeLive(ready,shapes);
                Upload(ready);
            }
            if(shown is View last)
            {
                Composite(e.SpriteBatch,last);
                if(Game1.activeClickableMenu==null && Context.IsPlayerFree && !Game1.fadeToBlack)
                {
                    var cursor=Current();
                    SurfaceCursor.Draw(batch,build.Result.Scene,cursor.LampX,cursor.LampY,
                        new Vector2(-Game1.viewport.X,-Game1.viewport.Y),4,shapes);
                    SurfaceCursor.Active=true;
                }
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    void Upload(LightWindow result)
    {
        var v=result.View;
        if(scale==null || scale.Width!=v.Width || scale.Height!=v.Height)
        {
            scale?.Dispose();emit?.Dispose();
            var device=Game1.graphics.GraphicsDevice;
            scale=new Texture2D(device,v.Width,v.Height);
            emit=new Texture2D(device,v.Width,v.Height);
        }
        scale.SetData(result.Scale,0,v.Width*v.Height);
        emit!.SetData(result.Emit,0,v.Width*v.Height);
        patchBounds=default;
        var patch=result.Patch;
        if(v.Mode==DisplayMode.Lit && patch.Width>0)
        {
            if(patchScale==null || patchScale.Width<patch.Width || patchScale.Height<patch.Height)
            {
                int width=Math.Max(patchScale?.Width??128,patch.Width);
                int height=Math.Max(patchScale?.Height??192,patch.Height);
                patchScale?.Dispose();patchEmit?.Dispose();
                patchScale=new Texture2D(scale.GraphicsDevice,width,height);
                patchEmit=new Texture2D(scale.GraphicsDevice,width,height);
            }
            patchBounds=new Rectangle(0,0,patch.Width,patch.Height);
            patchOffset=new Vector2(patch.X*4,patch.Y*4);
            patchScale.SetData(0,patchBounds,patch.Scale,0,patch.Width*patch.Height);
            patchEmit!.SetData(0,patchBounds,patch.Emit,0,patch.Width*patch.Height);
        }
        if(shown==null)log.Log($"Live lighting ready at {v.Width} x {v.Height}.",LogLevel.Trace);
        displayedActors=result.Actors;
        shown=v;
    }
    void Composite(SpriteBatch b,View v)
    {
        var at=new Vector2(v.X*4-Game1.viewport.X,v.Y*4-Game1.viewport.Y);
        void Pass(Texture2D tex,Texture2D? patch,BlendState blend)
        {
            b.Begin(SpriteSortMode.Deferred,blend,SamplerState.PointClamp);
            try
            {
                b.Draw(tex,at,null,Color.White,0,Vector2.Zero,4,SpriteEffects.None,0);
                if(patchBounds.Width>0)b.Draw(patch!,at+patchOffset,patchBounds,Color.White);
            }
            finally { b.End(); }
        }
        b.End();
        try
        {
            if(v.Mode==DisplayMode.Lit)
            {
                Pass(scale!,patchScale,multiply);
                Pass(emit!,patchEmit,add);
            }
            else
            {
                b.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp);
                try
                {
                    b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.viewport.Width,Game1.viewport.Height),new Color(23,28,34));
                    b.Draw(emit!,at,null,Color.White,0,Vector2.Zero,4,SpriteEffects.None,0);
                }
                finally { b.End(); }
            }
        }
        finally { b.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp); }
    }
}
