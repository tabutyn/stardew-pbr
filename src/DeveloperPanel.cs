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
internal sealed class DeveloperPanel
{
    readonly IModHelper helper;
    readonly IMonitor monitor;
    readonly string path;
    LiveLighting live=null!;
    ReviewYard yard=null!;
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
    internal void Bind(LiveLighting world,ReviewYard review)
    {
        live=world;yard=review;
        // Stardew can composite the UI target after SMAPI's Rendered event.
        // Paint above the clock and stamina bar on the HUD's own target.
        // The terrain canvas and HUD-free frames still need the final pass.
        bool onHud=false;
        helper.Events.Display.Rendering+=(_,_)=>onHud=false;
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Visible())return;
            Draw(e.SpriteBatch);
            onHud=true;
        };
        helper.Events.Display.Rendered+=(_,e)=>{
            if((!onHud || live.TerrainEditorOpen) && Visible())Draw(e.SpriteBatch);
        };
        bool Visible()=>open && CanUse && !Game1.game1.takingMapScreenshot;
    }
    void Close()
    {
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
        HoldsPointer=panelPress || !worldPress && Bounds.Contains(Pointer());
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
        if(live.TerrainEditorOpen || !live.GeometryEnabled)return;
        if(e.Button is SButton.Q or SButton.C)
        {
            Consume();
            Select(e.Button==SButton.Q?(live.ViewMode==Inspection.Original?Inspection.RGB:Inspection.Original):
                prefs.Next(live.ViewMode,GpuComposite.Active,lab:yard.InStudy && RenderSettings.Current.Lab.Enabled));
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
            if(x>=b.Width-2*Button){nav.Compact=true;return;}
            nav.Graphics=x>=(b.Width-2*Button)/2;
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
    void Scenes()
    {
        void Link(string label,PanelNavigation.Page destination,int count)=>
            rows.Add(new(label,()=>nav.Enter(destination),count.ToString(),Branch:true));
        const string yardName="Developer yard";
        var catalog=yard.Destinations;
        if(nav.Current is not { } page)
        {
            if(yard.CanReturn)ActionRow("Return to starting spot",()=>Travel(yard.ReturnHome));
            if(yard.ActiveRoom)ActionRow("Back to aisle",()=>Travel(yard.BackToAisle));
            Link(yardName,new(yardName,Group:yardName),catalog.Count(s=>s.Place==yardName));
            bool study=false;
            yard.StudyControls((label,action,value)=>{
                if(!study){Section(PanelSection.Study,"Window study");study=true;}
                if(nav.Expanded(PanelSection.Study))ActionRow(label,action,value);
            });
            if(Section(PanelSection.Review,"Review"))
            {
                ActionRow("Next review",()=>Travel(yard.NextReview));
                if(yard.HasRoute)
                {
                    ActionRow("Previous stop",()=>Travel(()=>yard.StepReview(-1)),"[");
                    ActionRow("Next stop",()=>Travel(()=>yard.StepReview(1)),"]");
                }
                int nearby=yard.NearbyExhibits().Count();
                if(nearby>0)Link("Exhibits in this aisle",new("This aisle",Group:"Here"),nearby);
                if(yard.Active)ActionRow("Room with open notes",()=>Travel(yard.RoomFeedback));
            }
            if(Section(PanelSection.Camera,"Camera & terrain"))
            {
                ActionRow(live.Orbiting?"Return to play":"Orbit camera",live.ToggleOrbit);
                ActionRow(live.TerrainEditorOpen?"Close elevation editor":"Edit terrain here",()=>Travel(live.ToggleEditor));
                if(live.Orbiting && !live.TerrainEditorOpen)ActionRow("Reset camera",live.ResetCamera);
            }
            return;
        }
        string Key(ReviewDestination site)=>page.ByTopic?site.Topic:site.Place;
        if(page.Group==null)
        {
            foreach(var set in catalog.GroupBy(Key).OrderByDescending(g=>g.Key==yardName).ThenBy(g=>g.Key))
                Link(set.Key,new(set.Key,page.ByTopic,set.Key),set.Count());
            return;
        }
        if(!page.ByTopic && page.Group==yardName && page.Subgroup==null)
        {
            foreach(var topic in catalog.Where(site=>site.Place==yardName).GroupBy(site=>site.Topic).OrderBy(g=>g.Key))
                Link(topic.Key,new(topic.Key,Group:yardName,Subgroup:topic.Key),topic.Count());
            foreach(var item in yard.UnplacedNotes())
                ActionRow(item.Text,()=>Message($"{item.Map} ({item.X:0}, {item.Y:0})  {item.Text}"),"Old pin");
            return;
        }
        var route=page.Group=="Here"?yard.NearbyExhibits().ToArray():
            catalog.Where(d=>Key(d)==page.Group && (page.Subgroup==null || d.Topic==page.Subgroup)).ToArray();
        foreach(var site in route)
            ActionRow(site.Title,()=>Travel(()=>yard.Navigate(route,site)),page.ByTopic?site.Place:site.Topic);
    }
    void LightingLab(RenderSettings settings,ShadowDevice gpu)
    {
        var lamp=settings.Lab;
        if(!Section(PanelSection.Lab,"Lighting lab",lamp.Enabled?lamp.Method.ToString():"Off"))return;
        void Change(AreaLight next)
        {
            var s=RenderSettings.Current;
            if(next==s.Lab)return;
            RenderSettings.Current=s with {Lab=next};
            if(!next.Enabled && live.ViewMode.StudyOnly())live.SelectView(Inspection.RGB);
            live.RefreshControls();
        }
        ActionRow("Isolate emitter",()=>Change(lamp with {Enabled=!lamp.Enabled}),lamp.Enabled?"On":"Off");
        if(!lamp.Enabled)return;
        ActionRow("Integrator",()=>Change(lamp with {Method=(AreaMethod)(((int)lamp.Method+1)%4)}),
            lamp.Method switch {AreaMethod.Center=>"Center point",AreaMethod.Sampled=>"16 samples",
                AreaMethod.Reference=>"256 samples",_=>"Cascades"});
        ActionRow("Emitter",()=>{
            var shape=(AreaShape)(((int)lamp.Shape+1)%7);
            Change(shape==AreaShape.Hearth?lamp with {Shape=shape,Width=12,Height=8}:lamp with {Shape=shape});
        },
            lamp.Shape switch {AreaShape.WindowMesh=>"Window mesh",AreaShape.Twin=>"Two panels",
                AreaShape.Hearth=>"Live fireplace",_=>lamp.Shape.ToString()});
        void Slider(string name,int current,int min,int max,string unit,Func<AreaLight,int,AreaLight> apply)=>
            rows.Add(new(name,Value:current+unit,Fraction:(current-min)/(float)(max-min),
                Slide:f=>Change(apply(RenderSettings.Current.Lab,min+(int)MathF.Round((max-min)*f)))));
        if(lamp.Shape==AreaShape.WindowMesh)rows.Add(new("Glass pixels",Value:gpu.AreaPanes.ToString()));
        else if(lamp.Shape!=AreaShape.Point)
        {
            Slider("Width",lamp.Width,1,64," px",(a,v)=>a with {Width=v});
            Slider("Height",lamp.Height,1,64," px",(a,v)=>a with {Height=v});
        }
        if(lamp.Shape is not (AreaShape.Hearth or AreaShape.WindowMesh))
            Slider("Slide along wall",lamp.Offset,-48,48," px",(a,v)=>a with {Offset=v});
        if(lamp.Shape==AreaShape.Hearth)
        {
            if(!settings.Fixtures)ActionRow("Fixture lights",()=>Set(settings with {Fixtures=true}),"Enable");
            else if(yard.StudyFire)rows.Add(new("Fireplace",Value:"Burning"));
            else if(live.Orbiting)rows.Add(new("Fireplace",Value:"Exit orbit first"));
            else ActionRow("Fireplace",yard.UseStudyFire,yard.HasStudyFire?"Light fire":"Use Fireside");
        }
        Slider("Total power",lamp.Power,0,250,"%",(a,v)=>a with {Power=v});
        ActionRow("Color",()=>Change(lamp with {Tint=(AreaTint)(((int)lamp.Tint+1)%4)}),lamp.Tint.ToString());
        if(lamp.Tint==AreaTint.Custom)
        {
            Slider("Red",(int)MathF.Round(255*lamp.Custom.X),0,255,"",(a,v)=>a with {Custom=new(v/255f,a.Custom.Y,a.Custom.Z)});
            Slider("Green",(int)MathF.Round(255*lamp.Custom.Y),0,255,"",(a,v)=>a with {Custom=new(a.Custom.X,v/255f,a.Custom.Z)});
            Slider("Blue",(int)MathF.Round(255*lamp.Custom.Z),0,255,"",(a,v)=>a with {Custom=new(a.Custom.X,a.Custom.Y,v/255f)});
        }
        rows.Add(new("Indirect",Value:settings.IndirectLabel,Fraction:Math.Min(1,settings.IndirectPercent/600f),
            Slide:f=>{RenderSettings.Current=RenderSettings.Current.AdjustIndirect((int)(600*f));live.RefreshControls();}));
        if(!settings.CastShadows)rows.Add(new("Cast shadows",Value:"Off in Lighting"));
        if(lamp.Method==AreaMethod.Reference || live.ViewMode==Inspection.Error)
            rows.Add(new("Reference",Value:$"{gpu.ReferenceCount} / 256"));
        if(lamp.Method==AreaMethod.Reference && live.ViewMode==Inspection.Error)
            rows.Add(new("Compared to",Value:"16 samples"));
        rows.Add(new("GPU · last solve",Value:gpu.AreaGpuMs>0?$"{gpu.AreaGpuMs:0.00} ms":"Unavailable"));
        rows.Add(new("Settle time",Value:gpu.PendingLights?"Updating":$"{gpu.LightSettledMs} ms"));
        rows.Add(new("Area memory",Value:$"{gpu.AreaBytes/1048576.0:0.0} MiB"));
        rows.Add(new("Probe memory",Value:$"{gpu.ProbeBytes/1048576.0:0.0} MiB"));
        rows.Add(new("Source probes",Value:gpu.AreaProbes.ToString("N0")));
        rows.Add(new("Triangles",Value:gpu.AreaTriangles.ToString("N0")));
    }
    void Graphics()
    {
        var s=RenderSettings.Current;
        var gpu=GpuComposite.Device;
        ActionRow("Live rendering",()=>Set(s with {Enabled=!s.Enabled}),On(s.Enabled));
        if(!s.Enabled)return;
        if(yard.InStudy && s.Geometry3D && gpu!=null)LightingLab(s,gpu);
        if(Section(PanelSection.Views,"Inspection views",live.ViewMode.Label()))
        {
            if(s.Geometry3D)ActionRow("Surface source",()=>SurfaceCursor.Inspect=!SurfaceCursor.Inspect,On(SurfaceCursor.Inspect));
            foreach(var v in Enum.GetValues<Inspection>())
                if(!v.StudyOnly() || (yard.InStudy && s.Geometry3D && s.Lab.Enabled))
                    rows.Add(new(v.Label(),()=>Select(v),!v.Available(gpu!=null)?"GPU required":"",Star:v,Selected:live.ViewMode==v));
        }
        if(Section(PanelSection.Scene,"Scene",s.Geometry3D?"3D":"2D"))
        {
            foreach(var f in Enum.GetValues<RenderFeature>())
            {
                string name=f switch {RenderFeature.Geometry=>"3D geometry",RenderFeature.Aperture=>"Aperture camera",
                    RenderFeature.Fish=>"Visible fish",_=>"Soft shadows"};
                rows.Add(new(name,s.Available(f)?()=>Set(s.Set(f,!s.On(f))):null,On(s.On(f))));
            }
            if(s.Geometry3D && gpu!=null)
                ActionRow("Dynamic lighting audit",()=>live.InspectMotion=!live.InspectMotion,On(live.InspectMotion));
            if(s.Geometry3D)ActionRow("Orbit water",live.ChangeWater,live.WaterLabel);
        }
        if(!s.Geometry3D)return;
        int? preview=s.TimeAt(LocalSky.Seconds);
        int minutes=preview??(int)Sky.Minutes(Game1.timeOfDay);
        string clockMode=s.Sweeping?"Auto":preview.HasValue?"Preview":
            ReviewWeather.Active(Game1.currentLocation) || live.TerrainEditorOpen?"Paused":"Live";
        if(Section(PanelSection.Time,"Time of day",clockMode+" "+RenderSettings.Clock(minutes)))
        {
            rows.Add(new("Preview time",Value:RenderSettings.Clock(minutes),
                Fraction:Math.Clamp((minutes-360)/1200f,0,1),Slide:f=>Set(RenderSettings.Current.WithTime(360+(int)(1200*f)))));
            ActionRow("Day and night",()=>Set(s.ToggleSweep(LocalSky.Seconds)),s.Sweeping?"Stop":"Auto");
            ActionRow("Use game clock",()=>Set(s.WithTime(null)),preview.HasValue?"":clockMode);
        }
        if(Section(PanelSection.Lighting,"Lighting","Indirect "+s.IndirectLabel))
        {
            if(gpu!=null)
            {
                rows.Add(new("Auto brightness",Value:s.LevelingPercent==0?"Off":s.LevelingPercent+"%",Fraction:s.LevelingPercent/100f,
                    Slide:f=>Set(RenderSettings.Current with {LevelingPercent=5*(int)MathF.Round(20*f)})));
                rows.Add(new("Gain limit",Value:s.LevelLimit==0?"Off":$"{s.LevelLimit*.1f:0.0} EV",Fraction:s.LevelLimit/20f,
                    Slide:f=>Set(RenderSettings.Current with {LevelLimit=(int)MathF.Round(20*f)})));
            }
            rows.Add(new("Occlusion",Value:s.Occlusion+"%",Fraction:s.Occlusion/(float)RenderSettings.MaxOcclusion,
                Slide:f=>Set(RenderSettings.Current.AdjustOcclusion((int)(f*RenderSettings.MaxOcclusion)))));
            rows.Add(new("Indirect",Value:s.IndirectLabel,Fraction:s.IndirectPercent/(float)RenderSettings.MaxIndirect,
                Slide:f=>Set(RenderSettings.Current.AdjustIndirect((int)(f*RenderSettings.MaxIndirect)))));
            ActionRow("Normal maps",()=>Set(s with {NormalMaps=!s.NormalMaps}),On(s.NormalMaps));
            ActionRow("Cast shadows",()=>Set(s with {CastShadows=!s.CastShadows}),On(s.CastShadows));
            if(gpu!=null && s.On(RenderFeature.SoftShadows) && s.CastShadows && !(yard.InStudy && s.Lab.Enabled))
            {
                ActionRow("Cursor shadows",()=>Set(s with {CompareRing=!s.CompareRing}),s.CompareRing?"16-point ring":"Cascades");
                if(!s.CompareRing)rows.Add(new("Cursor depth",Value:$"{gpu.CursorFaces} faces"));
            }
            ActionRow("Fixture lights",()=>Set(s with {Fixtures=!s.Fixtures}),On(s.Fixtures));
        }
        if(gpu==null)rows.Add(new("Probes & air",Value:"GPU required"));
        else if(Section(PanelSection.Probes,"Probes & air","Cascades"))
        {
            ActionRow("Light in air",()=>{gpu.SetAir(Next(gpu.Air));live.RefreshControls();},gpu.AirLabel);
            ActionRow("Air light source",()=>{gpu.AirScope=Next(gpu.AirScope);live.RefreshControls();},gpu.AirScope.ToString());
        }
        static T Next<T>(T current) where T:struct,Enum
        {
            var values=Enum.GetValues<T>();
            return values[(Array.IndexOf(values,current)+1)%values.Length];
        }
        static string On(bool value)=>value?"On":"Off";
    }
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
