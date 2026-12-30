using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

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
    bool open,graphics,byTopic;
    string? group,subgroup;
    int first;
    Row? drag;
    Rectangle track;
    bool panelPress,worldPress;
    internal static SButton? Consumed;
    internal static bool HoldsPointer {get;private set;}
    internal static bool OwnsClick {get;private set;}
    readonly List<Row> rows=new();
    sealed record Row(string Name,Action? Click=null,string Value="",float? Fraction=null,
        Action<float>? Slide=null,Inspection? Star=null,bool Selected=false,bool Heading=false);
    static Rectangle Bounds=>new(Math.Max(0,Game1.uiViewport.Width-388),12,
        Math.Min(376,Game1.uiViewport.Width),Math.Max(156,Game1.uiViewport.Height-24));
    const int Top=98,Step=40;
    static int Capacity=>Math.Max(1,(Bounds.Height-Top-50)/Step);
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
            Close();first=0;group=subgroup=null;worldPress=false;
            prefs.Defaults.Apply(GpuComposite.Device);
        };
        helper.Events.Input.ButtonPressed+=Press;
        helper.Events.Input.MouseWheelScrolled+=(_,e)=>{
            if(open && !worldPress && Bounds.Contains(Pointer()) && drag==null && CanUse)
                Scroll(-Math.Sign(e.Delta)*3);
        };
        helper.Events.GameLoop.UpdateTicking+=(_,_)=>Update();
    }
    internal void Bind(LiveLighting world,ReviewYard review)
    {
        live=world;yard=review;
        // Stardew can composite the UI target after SMAPI's Rendered event.
        // Paint above the clock and stamina bar on the HUD's own target.
        // The orbit inspector and HUD-free frames still need the final pass.
        bool onHud=false;
        helper.Events.Display.Rendering+=(_,_)=>onHud=false;
        helper.Events.Display.RenderedHud+=(_,e)=>{
            if(!Visible())return;
            Draw(e.SpriteBatch);
            onHud=true;
        };
        helper.Events.Display.Rendered+=(_,e)=>{
            if((!onHud || live.Orbiting) && Visible())Draw(e.SpriteBatch);
        };
        bool Visible()=>open && CanUse && !Game1.game1.takingMapScreenshot;
    }
    void Close()
    {
        open=panelPress=HoldsPointer=OwnsClick=false;
        drag=null;rows.Clear();
    }
    void Scroll(int step)=>first=Math.Clamp(first+step,0,Math.Max(0,rows.Count-Capacity));
    void Update()
    {
        var mouse=Mouse.GetState();
        if(!Game1.game1.IsActive || mouse.LeftButton==ButtonState.Released && mouse.MiddleButton==ButtonState.Released &&
            mouse.RightButton==ButtonState.Released)
        {
            worldPress=panelPress=false;
            drag=null;
        }
        if(!open)return;
        if(!CanUse){Close();return;}
        var point=Pointer();
        OwnsClick=panelPress;
        HoldsPointer=panelPress || !worldPress && Bounds.Contains(point);
        if(drag!=null && mouse.LeftButton==ButtonState.Pressed)Slide(point.X);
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
            if(open)Close();
            else {open=true;HoldsPointer=!worldPress && Bounds.Contains(point);Build();}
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
                prefs.Next(live.ViewMode,GpuComposite.Active));
        }
        void Consume(){Consumed=e.Button;helper.Input.Suppress(e.Button);}
    }
    void Click(Point p)
    {
        var b=Bounds;
        int x=p.X-b.X,y=p.Y-b.Y;
        if(y<46)
        {
            if(x>b.Width-48){Close();return;}
            graphics=x>(b.Width-48)/2;
            first=0;
        }
        else if(y<Top)
        {
            if(!graphics)
            {
                if(subgroup!=null)subgroup=null;
                else if(group!=null)group=null;
                else byTopic=x>b.Width/2;
                first=0;
            }
            else if(x<b.Width/2)Reset();
            else Save(null);
        }
        else if(y>=Top+Step*Capacity)Scroll(x<b.Width/2?-Capacity:Capacity);
        else if(first+(y-Top)/Step is int index && index<rows.Count)
        {
            var row=rows[index];
            if(row.Star is { } view && x>b.Width-58)Save(view);
            else if(row.Slide!=null)
            {
                drag=row;
                track=Track(b,index-first);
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
        if(!open)Message(view.Label());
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
        if(graphics)Graphics();
        else Scenes();
        Scroll(0);
    }
    void ActionRow(string label,Action action,string value="")=>rows.Add(new(label,action,value));
    void Title(string text)=>rows.Add(new(text,Heading:true));
    void Travel(Action action){Close();group=subgroup=null;first=0;action();}
    void Scenes()
    {
        if(group==null)
        {
            if(yard.CanReturn)ActionRow("Return to starting spot",()=>Travel(yard.ReturnHome));
            if(yard.ActiveRoom)ActionRow("Back to aisle",()=>Travel(yard.BackToAisle));
            ActionRow("Next review",()=>Travel(yard.NextReview));
            if(yard.HasRoute)
            {
                ActionRow("Previous stop",()=>Travel(()=>yard.StepReview(-1)),"[");
                ActionRow("Next stop",()=>Travel(()=>yard.StepReview(1)),"]");
            }
            var nearby=yard.NearbyExhibits().ToArray();
            if(nearby.Length!=0)ActionRow("Exhibits in this aisle",()=>{group="Here";first=0;},nearby.Length.ToString());
            if(yard.Active)ActionRow("Room with open notes",()=>Travel(yard.RoomFeedback));
            ActionRow(live.Orbiting?"Return to play":"Orbit camera",live.ToggleOrbit);
            ActionRow(live.TerrainEditorOpen?"Close elevation editor":"Edit terrain here",()=>Travel(live.ToggleEditor));
            if(live.Orbiting && !live.TerrainEditorOpen)ActionRow("Reset camera",live.ResetCamera);
            yard.StudyControls(ActionRow);
        }
        var catalog=yard.Destinations;
        string Key(ReviewDestination site)=>byTopic?site.Topic:site.Place;
        if(group==null)
        {
            Title(byTopic?"Topics":"Places");
            foreach(var set in catalog.GroupBy(Key).OrderByDescending(g=>g.Key=="Developer yard").ThenBy(g=>g.Key))
            {
                var name=set.Key;
                ActionRow(name,()=>{group=name;first=0;},set.Count().ToString());
            }
        }
        else
        {
            if(!byTopic && group=="Developer yard" && subgroup==null)
            {
                foreach(var topic in catalog.Where(site=>site.Place==group).GroupBy(site=>site.Topic).OrderBy(g=>g.Key))
                {
                    var name=topic.Key;
                    ActionRow(name,()=>{subgroup=name;first=0;},topic.Count().ToString());
                }
                var unplaced=yard.UnplacedNotes().ToArray();
                if(unplaced.Length>0)
                {
                    Title("Old pins without a model");
                    foreach(var item in unplaced)
                        ActionRow(item.Text,()=>Message($"{item.Map} ({item.X:0}, {item.Y:0})  {item.Text}"),"Locate");
                }
                return;
            }
            var route=group=="Here"?yard.NearbyExhibits().ToArray():
                catalog.Where(d=>Key(d)==group && (subgroup==null || d.Topic==subgroup)).ToArray();
            foreach(var site in route)
                ActionRow(site.Title,()=>Travel(()=>yard.Navigate(route,site)),byTopic?site.Place:site.Topic);
        }
    }
    void Graphics()
    {
        var s=RenderSettings.Current;
        var gpu=GpuComposite.Device;
        ActionRow("Live rendering",()=>Set(s with {Enabled=!s.Enabled}),On(s.Enabled));
        if(!s.Enabled)return;
        Title("Inspection   /   Star views for C");
        foreach(var v in Enum.GetValues<Inspection>())
            rows.Add(new(v.Label(),()=>Select(v),!v.Available(gpu!=null)?"GPU required":"",Star:v,Selected:live.ViewMode==v));
        Title("Scene");
        foreach(var f in Enum.GetValues<RenderFeature>())
        {
            string name=f switch {RenderFeature.Geometry=>"3D geometry",RenderFeature.Aperture=>"Aperture camera",
                RenderFeature.Fish=>"Visible fish",_=>"Soft shadows"};
            rows.Add(new(name,s.Available(f)?()=>Set(s.Set(f,!s.On(f))):null,s.On(f)?"On":"Off",Selected:s.On(f)));
        }
        if(!s.Geometry3D)return;
        ActionRow("Orbit water",live.ChangeWater,live.WaterLabel);
        Title("Lighting");
        int minutes=s.TimeAt(LocalSky.Seconds)??(int)Sky.Minutes(Game1.timeOfDay);
        rows.Add(new("Time of day",Value:RenderSettings.Clock(minutes),
            Fraction:Math.Clamp((minutes-360)/1200f,0,1),Slide:f=>Set(RenderSettings.Current.WithTime(360+(int)(1200*f)))));
        ActionRow("Day and night",()=>Set(s.ToggleSweep(LocalSky.Seconds)),s.Sweeping?"Stop":"Auto");
        ActionRow("Use game clock",()=>Set(s.WithTime(null)));
        rows.Add(new("Occlusion",Value:s.Occlusion+"%",Fraction:s.Occlusion/(float)RenderSettings.MaxOcclusion,
            Slide:f=>Set(RenderSettings.Current.AdjustOcclusion((int)(f*RenderSettings.MaxOcclusion)))));
        rows.Add(new("Indirect",Value:s.IndirectLabel,Fraction:s.IndirectPercent/(float)RenderSettings.MaxIndirect,
            Slide:f=>Set(RenderSettings.Current.AdjustIndirect((int)(f*RenderSettings.MaxIndirect)))));
        ActionRow("Normal maps",()=>Set(s with {NormalMaps=!s.NormalMaps}),On(s.NormalMaps));
        ActionRow("Cast shadows",()=>Set(s with {CastShadows=!s.CastShadows}),On(s.CastShadows));
        ActionRow("Fixture lights",()=>Set(s with {Fixtures=!s.Fixtures}),On(s.Fixtures));
        if(gpu!=null)
        {
            ActionRow("Light probes",()=>{gpu.Grids=Next(gpu.Grids);live.RefreshControls();},gpu.Grids.ToString());
            ActionRow("Light in air",()=>{gpu.SetAir(Next(gpu.Air));live.RefreshControls();},gpu.AirLabel);
            ActionRow("Air light source",()=>{gpu.AirScope=Next(gpu.AirScope);live.RefreshControls();},gpu.AirScope.ToString());
            ActionRow("Export probe atlas",()=>Message(live.RequestAtlas(Array.Empty<string>())));
            if(gpu.Grids==ProbeMode.Volume)ActionRow("Export live probes",()=>Message(live.RequestAtlas(new[]{"live"})));
        }
        else Title("GPU lighting unavailable");
        static T Next<T>(T current) where T:struct,Enum
        {
            var values=Enum.GetValues<T>();
            return values[(Array.IndexOf(values,current)+1)%values.Length];
        }
        static string On(bool value)=>value?"On":"Off";
        void Set(RenderSettings next){if(next!=RenderSettings.Current){RenderSettings.Current=next;live.RefreshControls();}}
    }
    static Rectangle Track(Rectangle b,int i)=>new(b.X+18,b.Y+Top+i*Step+31,b.Width-36,4);
    static readonly Color Paper=new(247,240,217),Mint=new(124,230,196),Gold=new(255,207,110),
        Ink=new(20,28,39),Slate=new(36,49,63),Quiet=new(168,183,196),Active=new(33,81,76);
    void Draw(SpriteBatch batch)
    {
        using var overlay=new ReviewOverlay(batch);
        // Scene navigation is stable during a visit. Only the small graphics list has live values.
        if(graphics)Build();
        var b=Bounds;
        Point pointer=Pointer();
        void Fill(Rectangle box,Color color)=>batch.Draw(Game1.staminaRect,box,color);
        void Text(string text,int x,int y,Color color,int width,float size=.9f)
        {
            if(width<12)return;
            var font=Game1.smallFont;
            if(font.MeasureString(text).X*size>width)
            {
                while(text.Length>0 && font.MeasureString(text+"...").X*size>width)text=text[..^1];
                text+="...";
            }
            batch.DrawString(font,text,new Vector2(b.X+x,b.Y+y),color,0,Vector2.Zero,size,SpriteEffects.None,0);
        }
        Fill(new(b.X-4,b.Y+5,b.Width+4,b.Height),Color.Black*.42f);
        Fill(b,Ink);
        int half=(b.Width-48)/2;
        Fill(new(b.X+(graphics?half:0),b.Y,half,4),Mint);
        Text("Scenes",18,12,graphics?Quiet:Mint,half-18,1);
        Text("Graphics",half+14,12,graphics?Mint:Quiet,half-14,1);
        Text("X",b.Width-31,12,Paper,28);
        Fill(new(b.X+8,b.Y+48,b.Width-16,40),Slate);
        if(!graphics && group!=null)Text("<  "+(subgroup??group),18,56,Mint,b.Width-36);
        else
        {
            Text(graphics?"Reset to Default":"By place",17,56,graphics?Paper:!byTopic?Mint:Quiet,b.Width/2-17,graphics?.74f:.9f);
            Text(graphics?"Save as Default":"By topic",b.Width/2+9,56,graphics?Gold:byTopic?Mint:Quiet,b.Width/2-16,graphics?.74f:.9f);
        }
        for(int i=0;i<Capacity && first+i<rows.Count;i++)
        {
            var r=rows[first+i];
            int y=Top+i*Step;
            var hit=new Rectangle(b.X+8,b.Y+y,b.Width-16,Step-2);
            if(!r.Heading && (hit.Contains(pointer) || r.Selected))Fill(hit,r.Selected?Active:Slate);
            bool star=r.Star!=null;
            int space=r.Value.Length==0?0:Math.Min(138,(int)Game1.smallFont.MeasureString(r.Value).X+8);
            int right=b.Width-(star?59:15);
            Text(r.Name,18,y+5,r.Heading?Gold:r.Selected?Mint:r.Click==null && r.Slide==null?Quiet:Paper,right-space-20);
            Text(r.Value,right-space,y+5,Quiet,space,.82f);
            if(r.Star is { } v)
            {
                bool chosen=prefs.Favorites.Contains(v);
                Text(chosen?"*":"+",b.Width-40,y+2,chosen?Gold:Quiet,30,1.25f);
            }
            if(r.Fraction is float f)
            {
                var t=Track(b,i);
                Fill(t,Slate);
                t.Width=(int)(t.Width*f);Fill(t,Mint);
                Fill(new(t.Right-3,t.Y-3,7,10),Paper);
            }
        }
        int bottom=b.Height-38;
        Text("< Prev",15,bottom,first>0?Mint:Quiet,90);
        Text($"{first+1}-{Math.Min(first+Capacity,rows.Count)} / {rows.Count}",b.Width/2-54,bottom,Quiet,135,.8f);
        Text("Next >",b.Width-82,bottom,first+Capacity<rows.Count?Mint:Quiet,78);
        if(HoldsPointer)SurfaceCursor.DrawPointer(batch,pointer.ToVector2(),3);
    }
}
