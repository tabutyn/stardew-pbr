using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

// Orbit starts in the current viewport with the shared scene and live
// inspector. No second capture or change of scale on the first mouse move.
internal sealed partial class OrbitMenu : IClickableMenu,IDisposable
{
    readonly record struct Pose(Orbit View,OrbitLens Lens,DisplayMode Channel,bool Elevation=false,WaterView Water=WaterView.Normal);
    Scene scene;
    OrbitLight lighting;
    readonly OrbitLantern orbitLamp=new();
    Scene lightScene;
    readonly OrbitBuffers scratch;
    Cutout[] actors;
    V3 feet;
    bool dirty,ringsVisible,fishVisible;
    readonly bool spinningVane;
    internal bool Closed {get;private set;}
    Texture2D screen;
    readonly PreviewFade comparison=new();
    readonly ViewBrightness brightness;
    readonly IMonitor log;
    readonly WorldNotes notes;
    readonly WorldNoteEditor noteEditor;
    readonly Func<V3,NoteSurface?,WorldNote?>? reviewNote;
    readonly Func<WorldNote,V3?>? reviewNotePosition;
    readonly Action<V3>? reviewApprove;
    internal DisplayMode Channel=>target.Channel;
    internal WaterView Water=>target.Water;
    internal void Select(DisplayMode mode)
    {
        target=target with {Channel=mode};
        dirty=true;
    }
    internal void RefreshControls()=>dirty=true;
    internal bool CanApproveSprite=>reviewApprove!=null && !ElevationReview && !returning;
    Task<WorldMesh> mesh;
    readonly uint[] buffer;
    V2 origin;
    readonly V2 inset;
    readonly int worldWidth,worldHeight;
    readonly Pose home;
    Pose target,current;
    Pose? submitted, beforeElevation;
    internal bool ElevationReview=>target.Elevation;
    readonly Func<ElevationEdits,ElevationEdits,ElevationEdits> saveElevation;
    Survey? visible;
    int[]? spareOwners;
    MapWindow visibleArea,submittedArea;
    float[]? spare;
    Task<Survey>? render;
    OrbitDrag? drag,press;
    bool settleClick,shiftPan;
    V2? pan;
    bool disposed,discard,returning;
    float returnTime;
    internal bool ReturningToPbr=>returning || Closed;
    double lastPulse;
    int lastGameMinute=-1;
    internal int? HudMinutes {get;private set;}
    internal bool ShowingPreview=>ElevationReview || visible!=null;

    public OrbitMenu(Scene scene,Cutout[] actors,View view,V3 focus,
        OrbitDrag start,int x,int y,Task<WorldMesh> mesh,IMonitor log,WorldNotes notes,ElevationEdits mapEdits,
        Func<ElevationEdits,ElevationEdits,ElevationEdits> saveElevation,V3? lantern=null,bool elevation=false,
        Func<V3,NoteSurface?,WorldNote?>? reviewNote=null,bool dragging=false,Func<WorldNote,V3?>? reviewNotePosition=null,
        Action<V3>? reviewApprove=null)
    {
        lighting=new OrbitLight(scene,LocalSky.Read(Game1.currentLocation),
            lantern??scene.Pick(view.LampX,view.LampY,actors).Light,actors,RenderSettings.Current.Lighting with {CursorGain=HandLantern.CursorGain});
        lightScene=this.scene=scene;this.actors=actors;this.mesh=mesh;this.log=log;this.notes=notes;
        spinningVane=Array.Exists(scene.Proxies,p=>p.Art.Design==Design.MapCarpenter);
        this.reviewNote=reviewNote;
        this.reviewNotePosition=reviewNotePosition;
        this.reviewApprove=reviewApprove;
        brightness=new(log);
        noteEditor=new(notes,log);
        ReloadNotes();
        this.saveElevation=saveElevation;
        this.mapEdits=mapEdits;
        feet=Foot();
        var v=Game1.viewport;
        worldWidth=v.Width;worldHeight=v.Height;
        var corner=new V2(v.X/4f-scene.Frame.Area.X,v.Y/4f-scene.Frame.Area.Y);
        origin=new(MathF.Floor(corner.X),MathF.Floor(corner.Y));
        inset=origin-corner;
        var lens=OrbitLens.FromGame((worldWidth+3)/4+1,(worldHeight+3)/4+1,origin,focus);
        home=current=new(new Orbit(0,scene.Frame.Reconstruction.Pitch),lens,view.Mode);
        var from=start with {Start=home.View};
        drag=dragging?from:null;
        target=current with {View=from.At(x,y)};
        buffer=new uint[lens.Width*lens.Height];
        scratch=new OrbitBuffers(buffer.Length);
        screen=new Texture2D(Game1.graphics.GraphicsDevice,lens.Width,lens.Height);
        if(elevation)ToggleElevation();
    }

    internal void FrameLaunchSubject(Orbit? opening,float zoom)
    {
        var lens=target.Lens;
        if(opening.HasValue)zoom*=Math.Min(1,Math.Min(lens.Width/324f,lens.Height/240f));
        target=target with {View=opening??target.View,Lens=lens with {
            Anchor=new(lens.Width*(opening.HasValue?.5f:.6f),lens.Height*.5f),Zoom=zoom},
            Channel=DisplayMode.Lit};
    }

    V3 Foot()
    {
        var bounds=Game1.player.GetBoundingBox();
        float x=bounds.Center.X/4f-scene.Frame.Area.X,y=bounds.Bottom/4f-scene.Frame.Area.Y;
        float z=TerrainView.FootSupport((int)x,(int)y);
        return new(x,y+z,z);
    }

    internal void Refresh(Scene next,Task<WorldMesh> nextMesh)
    {
        // Camera coordinates are local to the capture window. Shift the
        // pending pose when crossing a boundary, keeping the displayed
        // frame available until the replacement mesh is ready.
        var area=scene.Frame.Area;
        var other=next.Frame.Area;
        var delta=new V3(area.X-other.X,area.Y-other.Y,0);
        feet+=delta;
        target=target with {Lens=target.Lens.Follow(default,delta)};
        if(beforeElevation is Pose original)
            beforeElevation=original with {Lens=original.Lens.Follow(default,delta)};
        scene=next;mesh=nextMesh;
        lightScene=next;
        lighting=lighting.Refresh(next,delta);
        dirty=true;discard=render!=null;
    }

    internal bool OriginalPreview=>target.Channel==DisplayMode.Original && !target.Elevation && !returning;
    SoilPaint? soil,contacts;
    internal void Follow(Cutout[] shapes,bool changed,SoilPaint? ground,SoilPaint? originalInk)
    {
        dirty|=!target.Elevation && (changed || !ReferenceEquals(actors,shapes) ||
            !ReferenceEquals(soil,ground) || !ReferenceEquals(contacts,originalInk));
        contacts=originalInk;
        soil=ground;
        actors=shapes;
        var player=Foot();
        if(player==feet || returning)return;
        if(ElevationReview)
        {
            if(beforeElevation is Pose original)
                beforeElevation=original with {Lens=original.Lens.Follow(feet,player)};
            feet=player;
            return;
        }
        target=target with {Lens=target.Lens.Follow(feet,player)};
        feet=player;
        origin=new(Game1.viewport.X/4f-scene.Frame.Area.X,Game1.viewport.Y/4f-scene.Frame.Area.Y);
    }

    // Keep the sub-texel viewport translation separate from the raster.
    // UI zoom and the world's zoom may be different.
    Vector2 Scale=>4*ReviewOverlay.WorldToUI(worldWidth,worldHeight);
    V2 Pixel(int x,int y)=>new V2(x/Scale.X,y/Scale.Y)-inset;
    V3? NoteHit(int x,int y)
    {
        var p=Pixel(x,y);
        if(visible!=null)
            return visible.SurfaceAt((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y)) is V3 hit
                ?hit+new V3(visibleArea.X,visibleArea.Y,0):null;

        var local=p+origin;
        int px=(int)MathF.Floor(local.X),py=(int)MathF.Floor(local.Y);
        if((uint)px>=scene.W || (uint)py>=scene.H)return null;
        var area=scene.Frame.Area;
        return scene.Pick(px,py,actors).Point+new V3(area.X,area.Y,0);
    }

    internal void UpdatePointer(int x,int y)
    {
        var cursor=Pixel(x,y);
        orbitLamp.Pointer((int)MathF.Floor(cursor.X),(int)MathF.Floor(cursor.Y),
            !disposed && !returning && !Editing && Context.IsPlayerFree && Game1.game1.IsActive &&
            !ElevationReview && current==target && target.Channel==DisplayMode.Lit && HandLantern.CursorGain>0 &&
            drag==null && pan==null && press==null && !shiftPan &&
            Mouse.GetState().MiddleButton!=ButtonState.Pressed);
        if(ElevationReview && !disposed && !returning)
        {
            if(Mouse.GetState().LeftButton==ButtonState.Pressed)MoveTerrainPointer(x,y);
            else ReleaseTerrainPointer(x,y);
            return;
        }
        if(disposed || returning || Editing || !Context.IsPlayerFree || !Game1.game1.IsActive)
        {
            press=null;drag=null;shiftPan=false;
            return;
        }
        if(shiftPan)
        {
            MovePan(x,y);
            if(Mouse.GetState().LeftButton!=ButtonState.Pressed){shiftPan=false;pan=null;}
            return;
        }
        if(Mouse.GetState().LeftButton!=ButtonState.Pressed)
        {
            if(press is OrbitDrag pending && !pending.Moved(x,y) && !settleClick)
            {
                settleClick=true;
                return;
            }
            ReleasePointer(x,y);
            return;
        }
        if(drag is OrbitDrag d)target=target with {View=d.At(x,y)};
        else StartDrag(x,y);
    }

    bool StartDrag(int x,int y)
    {
        if(press is not OrbitDrag pending || !pending.Moved(x,y))return false;
        press=null;
        Pivot(pending.X,pending.Y);
        drag=pending with {Start=current.View};
        target=target with {View=drag.Value.At(x,y)};
        return true;
    }

    void ReleasePointer(int x,int y)
    {
        if(drag!=null || StartDrag(x,y))
        {
            releaseLeftClick(x,y);
            return;
        }
        if(press==null)return;
        press=null;
        if(NoteHit(x,y) is not V3 floor)return;
        var hit=ArtCamera.Project(floor);
        OrbitToolInput.Click(new((int)MathF.Floor(hit.X*4),(int)MathF.Floor(hit.Y*4)));
    }

    void Pivot(int x,int y)
    {
        if(visible==null)return;
        var p=Pixel(x,y);
        if(visible.SurfaceAt((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y)) is not V3 hit)return;
        // A queued pose belongs to the previous pivot. If the player
        // regrabs mid-turn, do not present it after the new pick.
        discard=render!=null;
        var lens=current.Lens.Recenter(hit,visible);
        current=current with {Lens=lens};
        target=target with {Lens=lens,View=current.View};
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(Editing){NoteClick(x,y);return;}
        if(returning || drag!=null)return;
        if(ElevationReview){BeginTerrainStroke(x,y);return;}
        var keys=Keyboard.GetState();
        if(keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift))
        {
            press=null;shiftPan=true;pan=Pixel(x,y);
            return;
        }
        settleClick=false;
        press=new(current.View,x,y);
    }
    public override void releaseLeftClick(int x,int y)
    {
        if(shiftPan){MovePan(x,y);shiftPan=false;pan=null;return;}
        if(drag is OrbitDrag d)target=target with {View=d.At(x,y)};
        drag=null;
    }

    void MovePan(int x,int y)
    {
        var point=Pixel(x,y);
        if(pan is V2 last)target=target with {Lens=target.Lens.Pan(last,point)};
        pan=point;
    }

    public override void receiveScrollWheelAction(int direction)
    {
        if(Editing){NoteWheel(direction);return;}
        if(returning)return;
        if(ElevationReview)
        {
            var pointer=LiveLighting.TerrainPointer();
            var point=Canvas().World(pointer.X,pointer.Y);
            mapZoom=Math.Clamp(mapZoom*MathF.Pow(1.2f,Math.Sign(direction)),.55f,16);
            mapCenter+=point-Canvas().World(pointer.X,pointer.Y);
            return;
        }
        float zoom=Math.Clamp(target.Lens.Zoom*MathF.Pow(1.2f,Math.Sign(direction)),.25f,8);
        if(drag==null)Pivot(Game1.getMouseX(true),Game1.getMouseY(true));
        target=target with {Lens=target.Lens with {Zoom=zoom}};
    }
    internal bool CanTravel=>!Editing && !editingStroke;

    internal static WaterView NextWater(WaterView mode)
    {
        var next=mode switch
        {
            WaterView.Normal=>WaterView.Transparent,
            WaterView.Transparent=>WaterView.Hidden,
            _=>WaterView.Normal
        };
        Game1.addHUDMessage(new HUDMessage($"Water {next.ToString().ToLowerInvariant()}",2));
        return next;
    }

    public override void receiveKeyPress(Keys key)
    {
        if(Editing){NoteKey(key);return;}
        if(key==Keys.Escape)
        {
            if(returning || visible==null){Closed=true;return;}
            returning=true;
            target=home with {Channel=DisplayMode.Lit};
            key=Keys.R;
        }
        else if(returning)return;
        if(key==Keys.H)
        {
            ToggleElevation();
            return;
        }
        if(target.Elevation){ElevationKey(key);return;}
        if(key==Keys.Z)
        {
            EditNoteAt(Game1.getMouseX(true),Game1.getMouseY(true));
            return;
        }
        if(key==Keys.P && reviewApprove!=null)
        {
            if(NoteHit(Game1.getMouseX(true),Game1.getMouseY(true)) is V3 hit)reviewApprove(hit);
            return;
        }
        if(key==Keys.U)
        {
            target=target with {Water=NextWater(target.Water)};
            return;
        }
        if(key is Keys.R or Keys.Home)
        {
            drag=null;pan=null;shiftPan=false;
            var lens=OrbitLens.FromGame(home.Lens.Width,home.Lens.Height,origin,current.Lens.Pivot);
            target=target with {View=home.View,Lens=lens};
        }
        if(key is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        {
            drag=null;
            target=target with {View=target.View.Rotate(key==Keys.Left?-15:key==Keys.Right?15:0,
                key==Keys.Down?-10:key==Keys.Up?10:0)};
        }
    }

    public override void update(GameTime time)
    {
        if(disposed)return;
        noteEditor.Update();
        int x=Game1.getMouseX(true),y=Game1.getMouseY(true);
        var mouse=Mouse.GetState();
        if(returning)
        {
            returnTime+=(float)time.ElapsedGameTime.TotalSeconds;
            if(returnTime>.32f || current==target){Closed=true;return;}
        }
        else if(ElevationReview)
        {
            if(!Game1.game1.IsActive)CancelTerrainStroke();
            UpdateTerrainPreview();
            return;
        }
        else if(!Game1.game1.IsActive){drag=null;pan=null;shiftPan=false;}
        else if(!shiftPan)
        {
            if(!DeveloperPanel.HoldsPointer && !Editing && drag==null && mouse.MiddleButton==ButtonState.Pressed)MovePan(x,y);
            else pan=null;
        }

        // Present colour and depth together. One worker consumes only the
        // latest request. No graphics-device calls leave the game thread.
        if(elevationRequested.HasValue && !returning)
        {
            UpdateTerrainPreview();
            UpdateOrbitTerrain();
        }
        var source=returning?scene:TerrainView;
        var prepared=source==scene?mesh:null;
        if(prepared is {IsCompleted:false} || render is {IsCompleted:false})return;
        if(prepared?.Exception is { } error)
        {
            log.Log($"Orbit terrain failed. {error}",LogLevel.Error);
            Closed=true;return;
        }
        if(render!=null)
        {
            if(render.Exception!=null)
            {
                log.Log($"Orbit render failed. {render.Exception}",LogLevel.Error);
                Closed=true;return;
            }
            if(discard)
            {
                spare=render.Result.Depth;
                spareOwners=render.Result.PickOwners;
                discard=false;
            }
            else
            {
                var result=submitted!.Value;
                comparison.Present(ref screen,current.Channel,result.Channel,
                    visible!=null && current.View==result.View && current.Lens==result.Lens &&
                    visibleArea==submittedArea && !current.Elevation && !result.Elevation);
                if(!GameComposite.Draw(log,render.Result.Deferred,screen))
                {
                    screen.SetData(buffer);
                    if(render.Result.Deferred!=null)dirty=true;
                }
                spare=visible?.Depth;
                spareOwners=visible?.PickOwners;
                visible=render.Result;
                HudMinutes=!result.Elevation && result.Channel==DisplayMode.Lit?lighting.PreviewMinutes:null;
                visibleArea=submittedArea;
                current=submitted!.Value;
            }
            render=null;
        }
        CursorRipples.Field rings=default;
        if(target.Channel is DisplayMode.Lit or DisplayMode.Mesh && source.Water is { } water && !returning)
        {
            V3? hit=!DeveloperPanel.HoldsPointer && Game1.game1.IsActive && !Editing && drag==null && pan==null && visible!=null
                ?NoteHit(x,y)-new V3(source.Frame.Area.X,source.Frame.Area.Y,0):null;
            if(hit.HasValue && visible!=null && visibleArea==source.Frame.Area)hit=visible.WaterHit(hit.Value);
            rings=water.Cursor.Update(source,hit,time.TotalGameTime.TotalSeconds,new(mouse.X,mouse.Y))
                .AtSea(source,Game1.currentLocation.waterPosition).WithImpact(source,time.TotalGameTime.TotalSeconds);
        }
        // One last frame clears a fading ring when the camera is idle.
        dirty|=rings.Active || ringsVisible;
        if(visible?.Deferred is {LiveSources:true} packet && (packet.Presented!=source.LiveEmitters || GpuComposite.Device?.PendingLights==true))dirty=true;
        double seconds=time.TotalGameTime.TotalSeconds;
        bool swimming=source.Water is {Fish.Length:>0} && target.Channel is (DisplayMode.Lit or DisplayMode.SurfaceNormals or DisplayMode.Metalness or DisplayMode.Roughness);
        dirty|=swimming!=fishVisible;
        fishVisible=swimming;
        if((swimming || spinningVane && source==scene || source.Frame.World.Fall!=null || lighting.Pulsing && target.Channel==DisplayMode.Lit || source.Frame.World.BeachTide &&
            target.Channel is DisplayMode.Lit or DisplayMode.Mesh) && seconds-lastPulse>=.05)
        {
            lastPulse=seconds;
            dirty=true;
        }
        Sky? daylight=null;
        // A null preview stays null throughout a live day. Sample the
        // advancing clock too, without redrawing an idle, paused orbit.
        var preview=LocalSky.PreviewTime;
        int minute=(int)LocalSky.GameMinutes;
        if(!target.Elevation && target.Channel==DisplayMode.Lit &&
            (lighting.PreviewMinutes!=preview || preview==null && minute!=lastGameMinute))
        {
            lastGameMinute=minute;
            daylight=LocalSky.Read(Game1.currentLocation);
            dirty=true;
        }
        ringsVisible=rings.Active;
        var options=RenderSettings.Current.Lighting with {CursorGain=HandLantern.CursorGain};
        dirty|=lighting.Settings!=options;
        V3? nextLamp=null;
        if(!DeveloperPanel.HoldsPointer && visible!=null && current==target && !returning && !Editing &&
            current.Channel==DisplayMode.Lit && visibleArea==source.Frame.Area && source==lightScene &&
            options.CursorLight)
        {
            nextLamp=orbitLamp.Track(source,visible,lighting.Source,seconds);
            dirty|=nextLamp!=lighting.Source;
        }
        if(!dirty && current==target && visible!=null)return;
        dirty=false;
        var next=target with {View=current.View.Approach(target.View,.56f),
            Lens=current.Lens.Approach(target.Lens,.56f)};
        submitted=next;
        submittedArea=source.Frame.Area;
        var camera=new Survey(source.W,source.H,next.View,next.Channel==DisplayMode.SurfaceNormals,buffer,spare,next.Lens,
            prepared?.Result??orbitTerrainGeometry,next.Channel!=DisplayMode.Mesh,source.Frame.Reconstruction,channel:next.Channel){Soil=soil,OriginalInk=contacts,AnimationTime=seconds,
                Rings=next.Water==WaterView.Hidden?default:rings,WaterMode=next.Water};
        spare=null;
        camera.Reuse(scratch);
        camera.PickOwners=spareOwners??new int[buffer.Length];
        spareOwners=null;
        var snapshot=actors;
        if(lighting.Settings!=options)
        {
            lightScene=source;
            lighting=new OrbitLight(source,LocalSky.Read(Game1.currentLocation),lighting.Source,snapshot,options);
        }
        else if(lightScene!=source)
        {
            lighting=lighting.Refresh(source,default);
            lightScene=source;
        }
        lighting=lighting.WithActors(snapshot,(float)seconds,daylight,nextLamp);
        var light=lighting;
        render=Task.Run(()=>{camera.Draw(source,snapshot,light);return camera;});
    }
    public override void draw(SpriteBatch b)
    {
        if(disposed)return;
        if(ElevationReview)
        {
            using var overlay=new ReviewOverlay(b);
            DrawElevation(b);
            if(!TerrainEraseVisible())
            {
                // A tool or placeable held in the world has no preview on the map canvas.
                var cursor=LiveLighting.TerrainPointer().ToVector2();
                var x=new Vector2(7,0);
                var y=new Vector2(0,7);
                Line(b,cursor-x,cursor+x,Color.Black,4);
                Line(b,cursor-y,cursor+y,Color.Black,4);
                Line(b,cursor-x,cursor+x,Color.White,2);
                Line(b,cursor-y,cursor+y,Color.White,2);
            }
            return;
        }
        DrawScene(b);
        DrawHud(b);
    }

    internal void DrawScene(SpriteBatch b)
    {
        if(disposed || visible==null || screen.IsDisposed)return;
        using var overlay=new ReviewOverlay(b);
        var presented=current.Channel==DisplayMode.Lit?brightness.Apply(screen):screen;
        comparison.Draw(b,presented,new Vector2(inset.X,inset.Y)*Scale,Scale);
    }

    internal void DrawHud(SpriteBatch b)
    {
        if(disposed || visible==null || screen.IsDisposed)return;
        using(new ReviewOverlay(b))
        {
            DrawNotes(b);
            if(Editing || DeveloperPanel.HoldsPointer)return;
            if(!OriginalPreview && HandLantern.CursorGain<1)
            {
                var mouse=new Vector2(Game1.getMouseX(true),Game1.getMouseY(true));
                var p=Pixel((int)mouse.X,(int)mouse.Y);
                if(SurfaceCursor.DrawOrbit(b,visible,(int)MathF.Floor(p.X),(int)MathF.Floor(p.Y),mouse,Scale.X))return;
            }
        }
        // The game's software mouse already uses the current render space.
        drawMouse(b);
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        EndNote();
        elevationTexture?.Dispose();
        elevationGray?.Dispose();
        farmerTexture?.Dispose();
        brightness.Dispose();
        comparison.Dispose();
        screen.Dispose(); // first is borrowed from LiveLighting
    }
}
