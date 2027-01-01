using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using static StardewPBR.PanelLayout;

namespace StardewPBR;

// This overlay leaves the active menu and camera alone. Mouse capture
// lasts until physical release.
internal sealed partial class DeveloperPanel
{
    readonly IModHelper helper;
    readonly IMonitor monitor;
    readonly string path;
    LiveLighting live=null!;
    DeveloperSettings prefs;
    bool open;
    PanelNavigation nav=new();
    int? thumbGrab;
    Row? drag;
    Rectangle track;
    bool panelPress,worldPress;
    internal static SButton? Consumed;
    internal static bool HoldsPointer {get;private set;}
    internal static bool OwnsClick {get;private set;}
    readonly List<Row> rows=new();
    sealed record Row(string Name,Action? Click=null,string Value="",float? Fraction=null,
        Action<float>? Slide=null,Inspection? Star=null,bool Selected=false,PanelSection? Section=null,bool Branch=false);
    const int Button=42,RailWidth=18;
    PanelLayout Layout=>Fit(Game1.uiViewport.Height,rows.Count,nav.First);
    Rectangle Bounds
    {
        get
        {
            var ui=Game1.uiViewport;
            // Rest the handle below the vanilla clock while inspecting the scene.
            int width=Math.Min(nav.Compact?158:376,ui.Width);
            int height=nav.Compact?44:Layout.Height;
            return new(Math.Max(0,ui.Width-width-12),nav.Compact?Math.Min(308,ui.Height-56):12,width,height);
        }
    }
    Point Pointer()=>LiveLighting.OrbitPointer(helper.Input.GetCursorPosition());
    bool CanUse=>Context.IsWorldReady && Game1.activeClickableMenu==null && !Game1.dialogueUp &&
        Game1.keyboardDispatcher?.Subscriber?.Selected!=true && !live.EditingNote &&
        (Context.IsPlayerFree || live.Orbiting) && !Game1.fadeToBlack && LiveLighting.WorldCamera();
    internal DeveloperPanel(IModHelper helper,IMonitor monitor,WorldNotesConfig config)
    {
        this.helper=helper;
        this.monitor=monitor;
        path=Path.Combine(Path.IsPathFullyQualified(config.NotesFile)?
            Path.GetDirectoryName(config.NotesFile)!:helper.DirectoryPath,"graphics-defaults.json");
        prefs=new();
        try
        {
            var legacy=helper.Data.ReadGlobalData<RenderSettings>("render-flags")??new(){VisibleFish=config.UnderwaterFish};
            prefs=DeveloperSettings.Read(path,new(){Defaults=new(){Rendering=legacy}});
        }
        catch(Exception ex){monitor.Log($"Cannot read shared graphics settings. {ex.Message}",LogLevel.Warn);}
        helper.Events.GameLoop.GameLaunched+=(_,_)=>prefs.Defaults.Apply(GpuComposite.Device);
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            Close();nav=new();worldPress=false;
            prefs.Defaults.Apply(GpuComposite.Device);
        };
        helper.Events.Input.ButtonPressed+=Press;
        helper.Events.Input.MouseWheelScrolled+=(_,e)=>{
            if(open && !nav.Compact && !worldPress && Bounds.Contains(Pointer()) && drag==null && thumbGrab==null && CanUse)
            {
                Scroll(-Math.Sign(e.Delta)*3);
            }
        };
        helper.Events.GameLoop.UpdateTicking+=(_,_)=>Update();
    }
    internal void Bind(LiveLighting world)
    {
        live=world;
        // Stardew can composite the UI target after SMAPI's Rendered event.
        // Paint above the clock and stamina bar on the HUD's own target.
        // HUD-free frames still need the final pass.
        bool onHud=false;
        helper.Events.Display.Rendering+=(_,_)=>onHud=false;
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Visible())return;
            Draw(e.SpriteBatch);
            onHud=true;
        };
        helper.Events.Display.Rendered+=(_,e)=>{
            if(!onHud && Visible())Draw(e.SpriteBatch);
        };
        bool Visible()=>open && CanUse && !Game1.game1.takingMapScreenshot;
    }
    void Close()
    {
        ShowImage(LightImage.Off);
        open=nav.Compact=panelPress=HoldsPointer=OwnsClick=false;
        drag=null;thumbGrab=null;rows.Clear();
    }
    void Scroll(int step)=>nav.First=PanelLayout.Fit(Game1.uiViewport.Height,rows.Count,nav.First+step).First;
    void Update()
    {
        var mouse=Mouse.GetState();
        if(open && !CanUse){Close();return;}
        // A quick drag may reach the target between the last held sample and release.
        if(Game1.game1.IsActive && (thumbGrab!=null || drag!=null))
        {
            var cursor=Pointer();
            if(thumbGrab is int grab)nav.First=Layout.FromThumb(cursor.Y-Bounds.Y-Top-2-grab);
            else Slide(cursor.X);
            if(mouse.LeftButton==ButtonState.Released){thumbGrab=null;drag=null;}
        }
        if(!Game1.game1.IsActive || mouse.LeftButton==ButtonState.Released && mouse.MiddleButton==ButtonState.Released &&
            mouse.RightButton==ButtonState.Released)
        {
            worldPress=panelPress=false;
            drag=null;
            thumbGrab=null;
        }
        if(!open)return;
        OwnsClick=panelPress;
        HoldsPointer=panelPress || !worldPress && (Bounds.Contains(Pointer()) || imageBounds.Contains(Pointer()));
    }
    void Slide(int x)
    {
        drag?.Slide?.Invoke(Math.Clamp((x-track.X)/(float)Math.Max(1,track.Width),0,1));
    }
    void Press(object? sender,ButtonPressedEventArgs e)
    {
        Consumed=null;
        if(!CanUse)return;
        bool click=e.Button is SButton.MouseLeft or SButton.MouseRight or SButton.MouseMiddle;
        var point=LiveLighting.OrbitPointer(e.Cursor);
        if(click && open && !worldPress && imageBounds.Contains(point))
        {
            Consume();
            HoldsPointer=OwnsClick=panelPress=true;
            if(e.Button==SButton.MouseLeft)PickProbe(point);
            return;
        }
        if(click && (!open || worldPress || !panelPress && !Bounds.Contains(point))){worldPress=true;return;}
        if(e.Button==SButton.X || open && e.Button==SButton.Escape)
        {
            Consume();
            if(open && (!nav.Compact || e.Button==SButton.Escape))Close();
            else {open=true;nav.Compact=false;Build();HoldsPointer=!worldPress && Bounds.Contains(point);}
            return;
        }
        if(click && open)
        {
            Consume();
            HoldsPointer=OwnsClick=panelPress=true;
            if(e.Button==SButton.MouseLeft)Click(point);
            return;
        }
        if(e.Button==SButton.R){Consume();ToggleOrb();return;}
        if(e.Button is SButton.Q or SButton.C)
        {
            Consume();
            ShowImage(LightImage.Off);
            Select(e.Button==SButton.Q?(live.ViewMode==Inspection.Original?Inspection.RGB:Inspection.Original):
                prefs.Next(live.ViewMode,GpuComposite.Active));
        }
        void Consume(){Consumed=e.Button;helper.Input.Suppress(e.Button);}
    }
    void Click(Point p)
    {
        var b=Bounds;
        var layout=Layout;
        int x=p.X-b.X,y=p.Y-b.Y;
        if(nav.Compact)nav.Compact=false;
        else if(y<46)
        {
            if(x>=b.Width-Button){Close();return;}
            if(x>=b.Width-2*Button){ShowImage(LightImage.Off);nav.Compact=true;return;}
            nav.Graphics=x>=(b.Width-2*Button)/2;
            if(!nav.Graphics)ShowImage(LightImage.Off);
        }
        else if(y<Top)
        {
            if(y<48 || y>=88 || x<8 || x>=b.Width-8)return;
            if(!nav.Graphics)
            {
                if(nav.Current!=null)nav.Back();
                else nav.Enter(x<b.Width/2?new("By place"):new("By topic",true));
            }
            else if(x<b.Width/2)Reset();
            else Save(null);
        }
        else if(y>=layout.End)
        {
            if(layout.Paged)Scroll(x<b.Width/2?-layout.Capacity:layout.Capacity);
        }
        else if(layout.Paged && x>=b.Width-RailWidth)
        {
            int pos=y-Top-2;
            thumbGrab=pos>=layout.ThumbY && pos<layout.ThumbY+layout.Thumb?pos-layout.ThumbY:layout.Thumb/2;
            nav.First=layout.FromThumb(pos-thumbGrab.Value);
            return;
        }
        else
        {
            int index=layout.First+(y-Top)/Step;
            var row=rows[index];
            if(row.Section is { } section)
            {
                nav.Toggle(section);
                if(section==PanelSection.Images && !nav.Expanded(section))ShowImage(LightImage.Off);
                Build();
                int next=rows.FindIndex(index+1,r=>r.Section!=null);
                nav.First=Layout.Reveal(index,(next<0?rows.Count:next)-1);
                return;
            }
            int edge=b.Width-(layout.Paged?RailWidth:0);
            if(row.Star is { } view && x>=edge-48)Save(view);
            else if(row.Slide!=null)
            {
                track=Track(b,index-layout.First,edge);
                if(p.Y<track.Y-10)return;
                drag=row;
                Slide(p.X);
            }
            else row.Click?.Invoke();
        }
        if(open)Build();
    }
    internal DisplayMode NextMenuView(DisplayMode surface)=>
        prefs.Next(InspectionViews.Current(surface,LightInspection.Combined),false,menu:true).Surface();
    void Select(Inspection view)
    {
        if(!view.Available(GpuComposite.Active)){Message("This view needs GPU lighting.");return;}
        if(!live.SelectView(view)){Message("Wait for 3D geometry or finish editing.");return;}
        if(!open || nav.Compact)Message(view.Label());
    }
    void Save(Inspection? view)
    {
        try
        {
            prefs=prefs.Save(path,view==null?GraphicsDefaults.Capture(RenderSettings.Current,GpuComposite.Device,prefs.Defaults):null,view);
            if(view==null)Message("Graphics defaults saved.");
        }
        catch(Exception ex){monitor.Log($"Graphics settings unchanged. {ex.Message}",LogLevel.Warn);Message("Could not save graphics settings.");}
    }
    void Reset()
    {
        ShowImage(LightImage.Off);
        prefs.Defaults.Apply(GpuComposite.Device);
        live.SelectView(Inspection.RGB);
        live.RefreshControls();
    }
    internal static void Message(string message)=>Game1.addHUDMessage(new HUDMessage(message,2));
    void Build()
    {
        rows.Clear();
        if(nav.Graphics)Graphics();
        else Scenes();
        Scroll(0);
    }
    void ActionRow(string label,Action action,string value="")=>rows.Add(new(label,action,value));
    bool Section(PanelSection id,string name,string summary="")
    {
        rows.Add(new(name,Value:summary,Section:id));
        return nav.Expanded(id);
    }
    void Travel(Action action){Close();nav.Home();action();}
    static bool IndoorLab=>Game1.currentLocation is {IsOutdoors:false} room && !LocalSky.Cave(room);
    // Use only registered, currently loaded maps. A variant from another
    // save or a temporary festival copy cannot be a navigation target.
    static GameLocation? Location(ReviewDestination site)=>site.Map is {Phase:0,Through:null} stop?
        Game1.locations.FirstOrDefault(place=>place.Name==stop.Region &&
            string.Equals(place.mapPath.Value.Replace('\\','/'),stop.Asset,StringComparison.OrdinalIgnoreCase)):null;

    void Visit(ReviewDestination site)
    {
        if(!Context.IsPlayerFree || Context.IsMultiplayer || Game1.eventUp ||
            Location(site) is not { } place || site.Map is not { } stop || !live.CloseOrbitForReview())
        {Message("Travel is unavailable here.");return;}
        for(int r=0;r<=8;r++)
        for(int y=stop.Y-r;y<=stop.Y+r;y++)
        for(int x=stop.X-r;x<=stop.X+r;x++)
        {
            if(Math.Max(Math.Abs(x-stop.X),Math.Abs(y-stop.Y))!=r || x<1 || y<1 ||
                x>=place.Map.DisplayWidth/64-1 || y>=place.Map.DisplayHeight/64-1)continue;
            var tile=new Vector2(x,y);
            if(!place.isTilePassable(tile) || place.isWaterTile(x,y) || place.IsTileOccupiedBy(tile) ||
                place.warps.Any(w=>w.X==x && w.Y==y))continue;
            Game1.warpFarmer(place.NameOrUniqueName,x,y,2);
            return;
        }
        Message("No clear landing near this location.");
    }
    void Scenes()
    {
        void Link(string label,PanelNavigation.Page destination,int count)=>
            rows.Add(new(label,()=>nav.Enter(destination),count.ToString(),Branch:true));
        if(nav.Current is not { } page)
        {
            if(Section(PanelSection.Camera,"Camera"))
            {
                ActionRow(live.Orbiting?"Return to play":"Orbit camera",live.ToggleOrbit);
                if(live.Orbiting)ActionRow("Reset camera",live.ResetCamera);
            }
            return;
        }
        var catalog=ReviewDestination.Landmarks().Where(s=>Location(s)!=null).ToArray();
        string Key(ReviewDestination site)=>page.ByTopic?site.Topic:site.Place;
        if(page.Group==null)
        {
            foreach(var set in catalog.GroupBy(Key).OrderBy(g=>g.Key))
                Link(set.Key,new(set.Key,page.ByTopic,set.Key),set.Count());
            return;
        }
        foreach(var site in catalog.Where(d=>Key(d)==page.Group))
            ActionRow(site.Title,()=>Travel(()=>Visit(site)),page.ByTopic?site.Place:site.Topic);
    }

    void Ceiling(RenderSettings s)
    {
        var lamp=s.Ceiling;
        if(!Section(PanelSection.Lab,"Ceiling light",s.IsolateCeiling?"Isolated":lamp.Shape.ToString()))return;
        void Change(CeilingLamp next)=>Set(RenderSettings.Current with {Ceiling=next});
        ActionRow("Isolate ceiling light",()=>Set(s with {IsolateCeiling=!s.IsolateCeiling}),s.IsolateCeiling?"On":"Off");
        if(!s.Fixtures && !s.IsolateCeiling)ActionRow("Fixture lights",()=>Set(s with {Fixtures=true}),"Enable");
        ActionRow("Panel layout",()=>Change(lamp with {Grid=lamp.Grid%3+1}),$"{lamp.Grid} x {lamp.Grid}");
        ActionRow("Emitter",()=>Change(lamp with {Shape=Next(lamp.Shape)}),lamp.Shape switch {
            CeilingShape.Twin=>"Two strips",_=>lamp.Shape.ToString()});
        void Slider(string name,int current,int min,int max,string unit,Func<CeilingLamp,int,CeilingLamp> apply)=>
            rows.Add(new(name,Value:current+unit,Fraction:(current-min)/(float)(max-min),
                Slide:f=>Change(apply(RenderSettings.Current.Ceiling,min+(int)MathF.Round((max-min)*f)))));
        Slider("Panel size",lamp.Size,4,CeilingLamp.MaxSize," px",(a,v)=>a with {Size=v});
        if(live.ReviewFrame?.World.CeilingRooms is {Length:>0} rooms)
        {
            var sizes=rooms.Select(r=>r.FittedSize(lamp)).ToArray();
            if(sizes.Min()<lamp.Size)
                rows.Add(new("Fitted size",Value:sizes.Min()==sizes.Max()?$"{sizes.Min()} px":$"{sizes.Min()} - {sizes.Max()} px"));
        }
        Slider("Room power",lamp.Power,0,CeilingLamp.MaxPower,"%",(a,v)=>a with {Power=v});
        ActionRow("Color",()=>Change(lamp with {Tint=Next(lamp.Tint)}),lamp.Tint.ToString());
        if(lamp.Tint==CeilingTint.Custom)
        {
            Slider("Red",lamp.Red,0,255,"",(a,v)=>a with {Red=(byte)v});
            Slider("Green",lamp.Green,0,255,"",(a,v)=>a with {Green=(byte)v});
            Slider("Blue",lamp.Blue,0,255,"",(a,v)=>a with {Blue=(byte)v});
        }
    }
    static T Next<T>(T current) where T:struct,Enum
    {
        var values=Enum.GetValues<T>();
        return values[(Array.IndexOf(values,current)+1)%values.Length];
    }
    ProbeQuality? gridEdit;
    void ProbeSettings(ShadowDevice gpu)
    {
        var active=gpu.Quality;
        if(!Section(PanelSection.Grid,"Probe grid",active.Refine?"Adaptive SH9":$"{active.Face}px  {active.Density}  {active.Levels}L"))return;
        var q=gridEdit??active;
        void Preset(string name,ProbeQuality choice,string detail)
        {
            string label=q==choice && q!=active?"Selected":choice==active?"Active":detail;
            rows.Add(new(name,()=>gridEdit=choice,label,Selected:q==choice));
        }
        Preset("Adaptive (default)",ProbeQuality.Adaptive,"Local SH9");
        Preset("Fast grid",ProbeQuality.Fast,"2px  0.25x  5L");
        Preset("Balanced",ProbeQuality.Balanced,"2px  0.5x  6L");
        Preset("Full reference",ProbeQuality.Standard,"4px  1x  7L");
        string? issue=q==active?null:q.Warning(gpu.TextureLimit,gpu.GridBudget);
        if(issue!=null)rows.Add(new(issue,Value:"Blocked"));
        else if(gpu.Resizing)rows.Add(new("Updating grid..."));
        else if(q!=active)ActionRow("Apply grid",()=>{
            gpu.RequestGrid(q);gridEdit=null;sitePick=null;ClearCube();live.RefreshControls();
        },$"{q.Steps} slices");
        else rows.Add(new(gpu.GridMessage??"Grid active",Value:$"{gpu.GridSteps} slices"));
        ActionRow("Local blocks + SH9",()=>gridEdit=q with { Refine=!q.Refine },q.Refine?"On":"Off");
        ActionRow("Base face",()=>gridEdit=q with { Face=q.Face==16?1:q.Face*2 },$"{q.Face} x {q.Face}");
        ActionRow("Probe density",()=>gridEdit=q with { Width=q.Width==256?32:q.Width*2 },q.Density);
        ActionRow("Layers",()=>gridEdit=q with { Levels=q.Levels==8?3:q.Levels+1 },q.Levels.ToString());
        rows.Add(new("Base nodes",Value:$"{q.Width} x {q.Width} x {q.Height}"));
        if(q.Valid)rows.Add(new("Last face",Value:$"{q.LastFace} x {q.LastFace}"));
        rows.Add(new("Grid with inspector",Value:$"{q.PeakBytes/1048576.0:N1} MiB"));
        rows.Add(new("New grid budget",Value:$"{gpu.GridBudget>>20:N0} MiB"));
        rows.Add(new("Active probe memory",Value:$"{gpu.VolumeBytes/1048576.0:N1} MiB"));
        rows.Add(new("Active GPU / sweep",Value:gpu.VolumeGpuMs is double t?$"{t:N0} ms":"Measuring"));
        rows.Add(new("Elapsed / sweep",Value:gpu.VolumeCycleMs is double wall?$"{wall/1000:N2} s":"Measuring"));
        rows.Add(new("Trace progress",Value:gpu.TraceStatus));
        if(active.Refine)rows.Add(new("Blocks / updates",Value:gpu.LocalStatus));
    }
    void Graphics()
    {
        var s=RenderSettings.Current;
        var gpu=GpuComposite.Device;
        if(IndoorLab && gpu!=null)Ceiling(s);
        if(gpu!=null)ProbeSettings(gpu);
        if(gpu!=null && Section(PanelSection.Projected,"Projected grids","4 levels"))
        {
            for(int level=0;level<RadianceCascades.Levels;level++)
            {
                var view=Inspection.Grid0+level;
                int spacing=4*RadianceCascades.Pitch(level);
                rows.Add(new($"Grid {level}   {spacing} px",()=>{ShowImage(LightImage.Off);Select(view);},$"{RadianceCascades.Rays(level)} rays",
                    Star:view,Selected:live.ViewMode==view));
            }
            ActionRow("Display",()=>{gpu.GridBlocked=!gpu.GridBlocked;live.RefreshControls();},
                gpu.GridBlocked?"Blocked rays":"Radiance");
            ActionRow("Probe markers",()=>{gpu.GridMarkers=!gpu.GridMarkers;live.RefreshControls();},On(gpu.GridMarkers));
            ActionRow("Return to RGB",()=>{ShowImage(LightImage.Off);Select(Inspection.RGB);});
        }

        if(gpu!=null && Section(PanelSection.Images,"Probe images",gpu.Watching.Name()))
        {
            foreach(var source in Enum.GetValues<LightImage>())
            {
                if(source==LightImage.Ceiling && Game1.currentLocation?.IsOutdoors!=false)continue;
                if(source>=LightImage.Window && !IndoorLab)continue;
                if(source>=LightImage.Texture && Game1.currentLocation?.Name!="FarmHouse")continue;
                rows.Add(new(source.Name(),()=>ShowImage(source),Selected:gpu.Watching==source));
            }
            if(gpu.Watching!=LightImage.Off)
            {
                if(gpu.Watching is not (LightImage.Texture or LightImage.Shadow) && gpu.Picture?.Sites?.Value!=SiteValue.Albedo)
                {
                    ActionRow("Image scale",NextScale,imageScale.ToString());
                    if(imageScale==ImageScale.Enhanced)ActionRow("Image gain",()=>{imageGain=imageGain==32?1:imageGain*2;uploaded=null;},imageGain+"x");
                }
                if(gpu.Watching>=LightImage.Texture)ActionRow("Ground view",()=>closeUp=!closeUp,closeUp?"House":"Full Farm");
            }
        }
        if(Section(PanelSection.Views,"Inspection views",live.ViewMode.Label()))
        {
            ActionRow("Surface source",()=>SurfaceCursor.Inspect=!SurfaceCursor.Inspect,On(SurfaceCursor.Inspect));
            foreach(var v in Enum.GetValues<Inspection>().Where(v=>!v.ProbeGrid()))
                rows.Add(new(v.Label(),()=>{ShowImage(LightImage.Off);Select(v);},!v.Available(gpu!=null)?"GPU required":"",Star:v,Selected:live.ViewMode==v));
        }
        if(Section(PanelSection.Scene,"Scene"))
        {
            foreach(var f in Enum.GetValues<RenderFeature>())
                ActionRow(f==RenderFeature.Aperture?"Aperture camera":"Visible fish",()=>Set(s.Set(f,!s.On(f))),On(s.On(f)));
            ActionRow("Orbit water",live.ChangeWater,live.WaterLabel);
        }
        int? preview=s.TimeAt(LocalSky.Seconds);
        int minutes=preview??(int)Sky.Minutes(Game1.timeOfDay);
        string clockMode=s.Sweeping?"Auto":preview.HasValue?"Preview":
            "Live";
        if(Section(PanelSection.Time,"Time of day",clockMode+" "+RenderSettings.Clock(minutes)))
        {
            rows.Add(new("Preview time",Value:RenderSettings.Clock(minutes),
                Fraction:Math.Clamp((minutes-360)/1200f,0,1),Slide:f=>Set(RenderSettings.Current.Scrub(360+(int)(1200*f),LocalSky.Seconds,LocalSky.GameMinutes))));
            ActionRow("Day and night",()=>Set(s.ToggleSweep(LocalSky.Seconds)),s.Sweeping?"Stop":"Auto");
            ActionRow("Use game clock",()=>Set(s.WithTime(null)),preview.HasValue?"":clockMode);
        }
        if(Section(PanelSection.Lighting,"Lighting"))
        {
            if(gpu!=null)
            {
                rows.Add(new("Auto brightness",Value:s.LevelingPercent==0?"Off":s.LevelingPercent+"%",Fraction:s.LevelingPercent/100f,
                    Slide:f=>Set(RenderSettings.Current with {LevelingPercent=5*(int)MathF.Round(20*f)})));
                rows.Add(new("Gain limit",Value:s.LevelLimit==0?"Off":$"{s.LevelLimit*.1f:0.0} EV",Fraction:s.LevelLimit/20f,
                    Slide:f=>Set(RenderSettings.Current with {LevelLimit=(int)MathF.Round(20*f)})));
            }
            ActionRow("Light orb (R)",ToggleOrb,On(s.OrbEnabled));
            rows.Add(new("Orb size",Value:s.OrbSizePercent+"%",Fraction:(s.OrbSizePercent-50)/150f,
                Slide:f=>Set(RenderSettings.Current with {OrbSizePercent=50+5*(int)MathF.Round(30*f)})));
            rows.Add(new("Orb brightness",Value:s.OrbBrightnessPercent+"%",Fraction:s.OrbBrightnessPercent/200f,
                Slide:f=>Set(RenderSettings.Current with {OrbBrightnessPercent=5*(int)MathF.Round(40*f)})));
            rows.Add(new("Occlusion",Value:s.Occlusion+"%",Fraction:s.Occlusion/(float)RenderSettings.MaxOcclusion,
                Slide:f=>Set(RenderSettings.Current.AdjustOcclusion((int)(f*RenderSettings.MaxOcclusion)))));
            ActionRow("Normal maps",()=>Set(s with {NormalMaps=!s.NormalMaps}),On(s.NormalMaps));
            ActionRow("Cast shadows",()=>Set(s with {CastShadows=!s.CastShadows}),On(s.CastShadows));
            ActionRow("Fixture lights",()=>Set(s with {Fixtures=!s.Fixtures}),On(s.Fixtures));
        }
        if(gpu==null)rows.Add(new("Probes & air",Value:"GPU required"));
        else if(Section(PanelSection.Probes,"Light in air",gpu.AirLabel))
        {
            ActionRow("Light in air",()=>{gpu.SetAir(Next(gpu.Air));live.RefreshControls();},gpu.AirLabel);
            ActionRow("Air light source",()=>{gpu.AirScope=Next(gpu.AirScope);live.RefreshControls();},gpu.AirScope.ToString());
        }
        if(gpu!=null && Section(PanelSection.Stats,"Performance",gpu.PendingLights?"Updating":"Settled"))
        {
            rows.Add(new("Probe submission",Value:$"{gpu.ProbeSubmitMs:0.00} ms"));
            if(gpu.ProbeGpuMs is double elapsed)rows.Add(new("Last GPU update",Value:$"{elapsed:0.00} ms"));
            rows.Add(new("Last probe settle",Value:gpu.ProbeSettleMs is long ms?$"{ms:N0} ms":"—"));
            rows.Add(new("Pending patches",Value:$"{gpu.QueuedProbes:N0}"));
            rows.Add(new("Oldest patch",Value:$"{gpu.OldestProbe} frames"));
            rows.Add(new("Cascade passes",Value:$"{gpu.RadiancePasses:N0}"));
            rows.Add(new("Ceiling solves",Value:$"{gpu.CeilingSolves:N0}"));
            rows.Add(new("Probe memory",Value:$"{gpu.ProbeBytes/1048576.0:0.0} MiB"));
            rows.Add(new("Volume + surfaces",Value:$"{gpu.VolumeBytes/1048576.0:0.0} MiB"));
            rows.Add(new("Surface samples",Value:$"{gpu.SurfaceCount:N0}"));
            rows.Add(new("Surface GPU share",Value:$"{gpu.SurfaceGpuBytes/1048576.0:0.0} MiB"));
            rows.Add(new("Surface CPU arrays",Value:$"{gpu.SurfaceCpuBytes/1048576.0:0.0} MiB"));
            rows.Add(new("Surface submission",Value:$"{gpu.SurfaceBuildMs:0.00} ms"));
            rows.Add(new("Active cube faces",Value:$"{gpu.RetainedFaces:N0}"));
            rows.Add(new("Bounce cycles",Value:$"{gpu.VolumeIterations:N0}"));
            rows.Add(new("3D grid progress",Value:gpu.TraceStatus));
            if(gpu.VolumeGpuMs is double compute)rows.Add(new("GPU per grid",Value:$"{compute:N0} ms"));
            if(gpu.VolumeCycleMs is double cycle)rows.Add(new("Grid update time",Value:$"{cycle/1000:0.00} s"));
            rows.Add(new("Fixture memory",Value:$"{gpu.FixtureBytes/1048576.0:0.0} MiB"));
            rows.Add(new("Cursor depth",Value:$"{gpu.CursorFaces} faces"));
        }
        static string On(bool value)=>value?"On":"Off";
    }
    void ToggleOrb()=>Set(RenderSettings.Current with {OrbEnabled=!RenderSettings.Current.OrbEnabled});
    void Set(RenderSettings next)
    {
        if(next==RenderSettings.Current)return;
        RenderSettings.Current=next;
        live.RefreshControls();
    }
    static Rectangle Track(Rectangle b,int i,int edge)=>new(b.X+22,b.Y+Top+i*Step+29,edge-44,4);
    static readonly Color Paper=new(247,240,217),Mint=new(124,230,196),Gold=new(255,207,110),
        Ink=new(20,28,39),Slate=new(36,49,63),Quiet=new(176,194,207),Active=new(33,81,76),Hover=new(47,65,83);
    void Draw(SpriteBatch batch)
    {
        using var overlay=new ReviewOverlay(batch);
        if(nav.Graphics && !nav.Compact)Build();
        var b=Bounds;
        Point pointer=Pointer();
        if(nav.Graphics && !nav.Compact)DrawImage(batch,b,pointer);
        void Fill(Rectangle box,Color color)=>batch.Draw(Game1.staminaRect,box,color);
        void Box(int x,int y,int width,int height,Color color)=>Fill(new(b.X+x,b.Y+y,width,height),color);
        bool Over(int x,int y,int w,int h)=>!worldPress && new Rectangle(b.X+x,b.Y+y,w,h).Contains(pointer);
        void Text(string text,int x,int y,Color color,int width,float size=.88f)
        {
            if(width<=0 || text.Length==0)return;
            var font=Game1.smallFont;
            if(font.MeasureString(text).X*size>width)
            {
                while(text.Length>0 && font.MeasureString(text+"...").X*size>width)text=text[..^1];
                text+="...";
            }
            batch.DrawString(font,text,new Vector2(b.X+x,b.Y+y),color,0,Vector2.Zero,size,SpriteEffects.None,0);
        }
        void Arrow(int x,int y,Color color,bool down=false,bool back=false)
        {
            for(int i=0;i<4;i++)
            {
                int size=14-4*i;
                if(down)Box(x-size/2,y-4+i*2,size,2,color);
                else Box(x+(back?2-i*2:i*2-4),y-size/2,2,size,color);
            }
        }
        Fill(new(b.X-4,b.Y+5,b.Width+4,b.Height),Color.Black*.42f);
        Fill(b,Ink);
        if(nav.Compact)
        {
            if(Over(0,0,b.Width,b.Height))Fill(b,Active);
            Box(0,0,4,b.Height,Mint);
            Text(nav.Graphics?"Graphics":"Scenes",16,9,Mint,b.Width-55);
            Box(b.Width-34,21,16,3,Paper);
            Box(b.Width-28,15,3,15,Paper);
        }
        else
        {
            int half=(b.Width-2*Button)/2;
            void Tab(string label,int x,bool selected)
            {
                Box(x,0,half,44,selected?Active:Over(x,0,half,44)?Slate:Ink);
                if(selected)Box(x,0,half,4,Mint);
                Text(label,x+18,10,selected?Mint:Quiet,half-20,.96f);
            }
            Tab("Scenes",0,!nav.Graphics);
            Tab("Graphics",half,nav.Graphics);
            for(int i=1;i<=2;i++)
                if(Over(b.Width-i*Button,0,Button,44))Box(b.Width-i*Button,0,Button,44,Hover);
            Box(b.Width-Button*2+13,21,16,3,Paper);
            for(int i=-3;i<=3;i++)
            {
                Box(b.Width-23+i*2,20+i*2,3,3,Paper);
                Box(b.Width-23+i*2,20-i*2,3,3,Paper);
            }
            if(!nav.Graphics && nav.Current is { } page)
            {
                Box(8,48,b.Width-16,40,Over(8,48,b.Width-16,40)?Hover:Slate);
                Arrow(25,68,Mint,back:true);
                Text("Back",40,55,Mint,68);
                Text(page.Title,110,55,Paper,b.Width-126);
            }
            else
            {
                int split=b.Width/2;
                for(int i=0;i<2;i++)
                {
                    int x=i==0?8:split+2;
                    Box(x,48,split-10,40,Over(x,48,split-10,40)?Hover:Slate);
                    if(nav.Graphics)Text(i==0?"Reset to Default":"Save as Default",x+10,56,i==0?Paper:Gold,split-22,.74f);
                    else
                    {
                        Text(i==0?"By place":"By topic",x+12,55,Paper,split-54);
                        Arrow(x+split-31,68,Mint);
                    }
                }
            }
            var layout=Layout;
            int edge=b.Width-(layout.Paged?RailWidth:0);
            for(int i=0;i<layout.Visible;i++)
            {
                var r=rows[layout.First+i];
                int y=Top+i*Step;
                bool over=Over(8,y,edge-12,Step);
                bool heading=r.Section.HasValue;
                if(heading || over || r.Selected)
                    Box(8,y,edge-16,Step-2,r.Selected?Active:over?Hover:Slate);
                int left=22;
                if(r.Section is { } section)
                {
                    Arrow(25,y+18,Mint,nav.Expanded(section));
                    left=42;
                }
                int right=edge-(r.Star!=null?52:r.Branch?44:20);
                int space=Math.Min(heading?148:138,(int)Math.Ceiling(Game1.smallFont.MeasureString(r.Value).X*.79f));
                bool enabled=heading || r.Click!=null || r.Slide!=null;
                Text(r.Name,left,y+(r.Slide==null?5:1),heading?Gold:r.Selected?Mint:enabled?Paper:Quiet,
                    right-left-(space==0?0:space+8));
                Text(r.Value,right-space,y+(r.Slide==null?6:1),enabled && r.Value=="On"?Mint:Quiet,space+1,.79f);
                if(r.Branch)Arrow(edge-25,y+18,Mint);
                if(r.Star is { } v)
                {
                    bool chosen=prefs.Favorites.Contains(v);
                    Text(chosen?"*":"+",edge-38,y+1,chosen?Gold:Quiet,30,1.22f);
                }
                if(r.Fraction is float f)
                {
                    var t=Track(b,i,edge);
                    Fill(t,Hover);
                    t.Width=(int)(t.Width*f);Fill(t,Mint);
                    Fill(new(t.Right-3,t.Y-3,7,10),Paper);
                }
            }
            if(layout.Paged)
            {
                Box(edge+4,Top+2,6,layout.Rail,Slate);
                Box(edge+3,Top+2+layout.ThumbY,8,layout.Thumb,
                    thumbGrab!=null || Over(edge,Top,RailWidth,layout.Rail)?Mint:Quiet);
                int bottom=layout.End+9;
                Box(8,layout.End,b.Width-16,2,Slate);
                var prev=layout.First>0?Mint:Quiet;
                var next=layout.First+layout.Visible<rows.Count?Mint:Quiet;
                Arrow(24,bottom+13,prev,back:true);
                Text("Prev",38,bottom,prev,78);
                Text($"{layout.First+1}-{layout.First+layout.Visible} / {rows.Count}",b.Width/2-52,bottom,Quiet,132,.8f);
                Text("Next",b.Width-84,bottom,next,60);
                Arrow(b.Width-24,bottom+13,next);
            }
        }
        if(HoldsPointer)SurfaceCursor.DrawPointer(batch,pointer.ToVector2(),3);
    }
}
