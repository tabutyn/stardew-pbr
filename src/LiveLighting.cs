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
    GameLocation? farm;
    MapWindow area;
    Task? retiring;
    GameLocation? failed;
    public bool Inspecting=>enabled && mode!=DisplayMode.Lit;
    int w,h;
    bool repaired;
    bool lastFishing;
    Cutout[] cursorActors=Array.Empty<Cutout>();
    Task<Lighting>? build;
    Task<OrbitMesh>? orbitMesh;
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

    // Called after the world pass. Geometry is immutable after the build,
    // and cursorActors belongs to this draw, not the previous light upload.
    internal Scene? FocusScene(out Cutout[] shapes)
    {
        shapes = cursorActors;
        return enabled && actors.HasFarmer && farm == Game1.currentLocation && mode == DisplayMode.Lit &&
            shown is { Mode: DisplayMode.Lit } && build is { IsCompletedSuccessfully: true }
            ? build.Result.Scene : null;
    }

    internal void BeginOrbit(OrbitDrag drag,Point hit,DisplayMode from,int x,int y)
    {
        if(from!=VisibleMode || from==DisplayMode.Lit || shown is not View view ||
            build is not {IsCompletedSuccessfully:true} || emit is not {IsDisposed:false})return;
        try
        {
            var scene=build.Result.Scene;
            var shapes=displayedActors??Array.Empty<Cutout>();
            var picked=scene.Pick(hit.X-area.X,hit.Y-area.Y,shapes);
            Game1.activeClickableMenu=new OrbitMenu(scene,shapes,emit,view,picked.Point,drag,x,y,
                orbitMesh??=Task.Run(()=>Survey.Prepare(scene)),log);
        }
        catch(Exception error){log.Log($"Could not open the orbit view. {error}",LogLevel.Error);}
    }

    public LiveLighting(IModHelper helper,IMonitor log)
    {
        this.helper=helper;this.log=log;
        var events=helper.Events;
        events.GameLoop.UpdateTicked+=Tick;
        events.Display.RenderingWorld+=(_,_)=>{
            SurfaceCursor.Active=false;
            actors.End();
            if(enabled && Available() && farm==Game1.currentLocation && build is {IsCompletedSuccessfully:true} &&
                !Game1.eventUp && !Game1.game1.takingMapScreenshot && Game1.activeClickableMenu is not (PreviewMenu or OrbitMenu))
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
                    DisplayMode.Geometry=>"Color geometry · Left drag to orbit",DisplayMode.SurfaceNormals=>"Surface normals · Left drag to rotate",_=>"Live lighting"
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

    static bool Available()=>Context.IsWorldReady && Game1.currentLocation?.IsOutdoors==true &&
        !Context.IsMultiplayer && !Context.IsSplitScreen;
    void Invalidate(GameLocation location)
    {
        if(farm==location)delay=45;
    }
    void Reset()
    {
        SurfaceCursor.Active=false;
        if(pending is {IsCompleted:false})retiring=pending;
        else if(build is {IsCompleted:false})retiring=build;
        failed=null;orbitMesh=null;
        actors.End();
        actors=new();
        displayedActors=null;
        cursorActors=Array.Empty<Cutout>();
        scale?.Dispose();emit?.Dispose();
        patchScale?.Dispose();patchEmit?.Dispose();
        patchScale=patchEmit=null;patchBounds=default;
        scale=null;emit=null;farm=null;build=null;pending=null;shown=null;work=ready=null;
        delay=12;
    }
    void Fail(Exception error)
    {
        Reset();
        failed=Game1.currentLocation;
        log.Log($"Lighting skipped this location. Change locations or toggle F8 to retry. {error}",LogLevel.Error);
    }
    int worldState;
    void Tick(object? sender,UpdateTickedEventArgs e)
    {
        if(!enabled || !Available() || !Context.IsPlayerFree || Game1.eventUp || Game1.fadeToBlack)return;
        try
        {
            if(failed==Game1.currentLocation || retiring is {IsCompleted:false})return;
            retiring=null;
            if(farm!=null && delay<=0)
            {
                var v=Game1.viewport;
                if((e.IsMultipleOf(12) && Capture.State(farm)!=worldState) ||
                    (farm is StardewValley.Locations.Beach beach && beach.bridgeFixed.Value!=repaired) || area.NeedsRefresh(farm.Map.DisplayWidth/4,farm.Map.DisplayHeight/4,
                    v.X/4,v.Y/4,v.Width/4,v.Height/4))delay=1;
            }
            if(delay<=0||Game1.player.UsingTool||--delay>0)return;
            if(build is {IsCompleted:false} || pending is {IsCompleted:false}){delay=5;return;}
            farm=Game1.currentLocation;
            repaired=farm is StardewValley.Locations.Beach sand && sand.bridgeFixed.Value;
            worldState=Capture.State(farm);
            var frame=Capture.Take(farm,true,m=>log.Log(m,LogLevel.Warn));
            w=frame.Width;h=frame.Height;
            area=frame.Area;
            actors=new Capture.ActorPass{Area=area};
            pending=null;
            shown=null;
            displayedActors=null;
            ready=null;
            work=new LightWindow(0,0);
            orbitMesh=null;
            build=Task.Run(()=>new Lighting(new Scene(frame)));
            log.Log($"Building live lighting for {w} x {h} pixels, {frame.Trees?.Length} trees and {frame.Torches.Length} torches.",LogLevel.Trace);
        }
        catch(Exception ex){Fail(ex);}
    }

    View Current()
    {
        var view=Game1.viewport;
        var p=helper.Input.GetCursorPosition().AbsolutePixels;
        int width=Math.Min(w,view.Width/4+66),height=Math.Min(h,view.Height/4+66);
        int x=Math.Clamp(view.X/4-area.X-32,0,w-width),y=Math.Clamp(view.Y/4-area.Y-32,0,h-height);
        return new(x,y,width,height,Math.Clamp((int)(p.X/4)-area.X,0,w-1),Math.Clamp((int)(p.Y/4)-area.Y,0,h-1),mode);
    }
    void Draw(object? sender,RenderedWorldEventArgs e)
    {
        if(!enabled || !Available() || farm!=Game1.currentLocation || Game1.eventUp ||
            Game1.game1.takingMapScreenshot || Game1.activeClickableMenu is PreviewMenu or OrbitMenu ||
            build is not {IsCompleted:true} || work==null){actors.End();return;}
        try
        {
            // Flush deferred world sprites before reading this frame's UVs.
            var batch=e.SpriteBatch;
            batch.End();
            actors.End();
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
            var shapes=actors.Collect();
            cursorActors=shapes;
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
                float seconds=(float)Game1.currentGameTime.TotalGameTime.TotalSeconds;
                bool fishing=Game1.player.UsingTool && Game1.player.CurrentTool is StardewValley.Tools.FishingRod;
                if(fishing!=lastFishing || ready==null || ready.View!=v || (mode==DisplayMode.Lit &&
                    (seconds-ready.Seconds>=(renderer.Scene.Water!=null?1f/20:.25f) || renderer.Scene.Pick(v.LampX,v.LampY,shapes).Light!=ready.Source)))
                {
                    if(work.Scale.Length<v.Width*v.Height)work=new LightWindow(v.Width,v.Height);
                    work.View=v;
                    work.Seconds=seconds;
                    work.Sky=LocalSky.Read(Game1.currentLocation);
                    work.Fishing=lastFishing=fishing;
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

            }
        }
        catch(Exception ex){Fail(ex);}
    }
    [EventPriority(EventPriority.Low)]
    internal void DrawCursor(object? sender,RenderedWorldEventArgs e)
    {
        if(!enabled || !Available() || farm!=Game1.currentLocation || Game1.eventUp ||
            Game1.game1.takingMapScreenshot || Game1.activeClickableMenu!=null || !Context.IsPlayerFree ||
            Game1.fadeToBlack || shown is not View last || build is not {IsCompletedSuccessfully:true})return;
        var cursor=Current();
        SurfaceCursor.Draw(e.SpriteBatch,build.Result.Scene,cursor.LampX,cursor.LampY,
            new Vector2(area.X*4-Game1.viewport.X,area.Y*4-Game1.viewport.Y),4,cursorActors);
        SurfaceCursor.Active=true;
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
        if(v.Mode!=DisplayMode.Lit && orbitMesh==null && build is {IsCompletedSuccessfully:true})
        {
            var scene=build.Result.Scene;
            orbitMesh=Task.Run(()=>Survey.Prepare(scene));
        }
        displayedActors=result.Actors;
        shown=v;
    }
    void Composite(SpriteBatch b,View v)
    {
        var at=new Vector2((area.X+v.X)*4-Game1.viewport.X,(area.Y+v.Y)*4-Game1.viewport.Y);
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
