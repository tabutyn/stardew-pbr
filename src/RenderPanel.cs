using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

internal sealed class RenderPanel
{
    const string Key="render-flags", TabName="BallRoller.StardewPBR.3D";
    const int TabId=736581;
    internal static bool IsOpen=>Game1.activeClickableMenu is GameMenu game && game.GetCurrentPage() is Page;
    readonly IModHelper helper;
    readonly IMonitor log;
    static Action? saveFlags;

    internal RenderPanel(IModHelper helper,IMonitor log,bool legacyFish,Harmony harmony)
    {
        this.helper=helper;this.log=log;
        // Migrate the original fish preference only until the first flag save.
        RenderSettings.Current=new(){VisibleFish=legacyFish};
        try{RenderSettings.Current=helper.Data.ReadGlobalData<RenderSettings>(Key)??RenderSettings.Current;}
        catch(Exception ex){log.Log($"Using default 3D settings. {ex.Message}",LogLevel.Warn);}
        try
        {
            Hook(harmony,Save);
            helper.Events.Display.RenderedActiveMenu+=DrawTab;
            helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>RenderSettings.Current=
                RenderSettings.Current with {PreviewMinutes=null,SweepStart=null,Transition=null};
        }
        catch(Exception ex){log.Log($"Could not register the 3D menu page. {ex}",LogLevel.Warn);}
    }
    static void Hook(Harmony harmony,Action save)
    {
        saveFlags=save;
        harmony.Patch(AccessTools.Method(typeof(GameMenu),nameof(GameMenu.getTabNumberFromName)),
            postfix:new HarmonyMethod(typeof(RenderPanel),nameof(TabNumber)));
        harmony.Patch(AccessTools.Method(typeof(GameMenu),nameof(GameMenu.receiveGamePadButton)),
            prefix:new HarmonyMethod(typeof(RenderPanel),nameof(Trigger)));
        // The starting-tab constructor also calls this one, before restoring
        // the last page. Install here so a return from the map can select 3D.
        harmony.Patch(AccessTools.Constructor(typeof(GameMenu),new[]{typeof(bool)}),
            postfix:new HarmonyMethod(typeof(RenderPanel),nameof(Install)));
    }
    internal void ToggleAperture()
    {
        var settings=RenderSettings.Current;
        RenderSettings.Current=settings.Set(RenderFeature.Aperture,!settings.ApertureCamera);
        Save();
    }
    void Save()
    {
        try{helper.Data.WriteGlobalData(Key,RenderSettings.Current);}
        catch(Exception ex){log.Log($"Could not save 3D settings. {ex.Message}",LogLevel.Warn);}
    }

    // Append both entries to keep the game's fixed page indices. Only the
    // visual position and navigation order place our tab immediately before Exit.
    static void Install(GameMenu __instance)
    {
        var game=__instance;
        if(game.tabs.Count<=GameMenu.exitTab || game.pages.Count!=game.tabs.Count ||
            game.tabs.Any(t=>t.name==TabName) || saveFlags==null)return;
        var exit=game.tabs[GameMenu.exitTab];
        var options=game.tabs[GameMenu.optionsTab];
        var tab=new ClickableComponent(exit.bounds,TabName,"3D")
        {
            myID=TabId,leftNeighborID=options.myID,rightNeighborID=exit.myID,
            downNeighborID=exit.downNeighborID,tryDefaultIfNoDownNeighborExists=true,fullyImmutable=true
        };
        exit.bounds.X=tab.bounds.Right;
        options.rightNeighborID=exit.leftNeighborID=TabId;
        game.tabs.Add(tab);
        game.pages.Add(new Page(game,saveFlags));
        game.GetCurrentPage()?.allClickableComponents?.Add(tab);
    }
    static void TabNumber(GameMenu __instance,string __0,ref int __result)
    {
        if(__0!=TabName)return;
        int index=__instance.tabs.FindIndex(t=>t.name==TabName);
        if(index>=0)__result=index;
    }
    static bool Trigger(GameMenu __instance,Buttons __0)
    {
        if(__0 is not (Buttons.LeftTrigger or Buttons.RightTrigger))return true;
        var game=__instance;
        bool next=__0==Buttons.RightTrigger;
        int page=game.currentTab;
        if(page!=(next?GameMenu.optionsTab:GameMenu.exitTab) && game.GetCurrentPage() is not Page)return true;
        int index=game.tabs.FindIndex(t=>t.name==TabName);
        if(index<0)return true;
        if(!GameMenu.forcePreventClose && game.readyToClose())
            game.changeTab(page!=index?index:next?GameMenu.exitTab:GameMenu.optionsTab);
        return false;
    }

    // GameMenu paints the frame, the selected page, tooltips and cursor.
    // Its icon switch only knows stock names. Use the blank portrait tab.
    static void DrawTab(object? sender,RenderedActiveMenuEventArgs args)
    {
        if(Game1.activeClickableMenu is not GameMenu game || game.invisible || game.GetChildMenu()!=null ||
            game.tabs.Find(t=>t.name==TabName) is not { } tab)return;
        var b=args.SpriteBatch;
        var bounds=tab.bounds;
        if(game.GetCurrentPage() is Page)bounds.Y+=8;
        b.Draw(Game1.mouseCursors,bounds,new Rectangle(16,368,16,16),Color.White);
        var font=Game1.smallFont;
        b.DrawString(font,"3D",bounds.Center.ToVector2(),Game1.textColor,0,font.MeasureString("3D")/2,1,SpriteEffects.None,1);
        if(tab.containsPoint(Game1.getMouseX(true),Game1.getMouseY(true)))game.drawMouse(b);
    }

    sealed class Page : IClickableMenu
    {
        static readonly (RenderFeature Feature,string Label,string Hint)[] rows={
            (RenderFeature.Aperture,"Aperture camera","Keep the cursor in focus and soften distant details."),
            (RenderFeature.Geometry,"3D geometry","Turn off to focus on the original 2D scene as a flat surface."),
            (RenderFeature.SoftShadows,"Soft shadows","Soften the edges of shadows cast by the cursor light."),
            (RenderFeature.Fish,"Visible fish","Show swimming fish and their shadows under the water.")};
        readonly Action save;
        static readonly int Time=rows.Length,Gain=Time+1,Weight=Time+2;
        readonly ClickableComponent[] controls=new ClickableComponent[rows.Length+3];
        readonly int step,capacity;
        bool dragging,scrolling;
        int row,first,grab;
        int Limit=>controls.Length-capacity;
        Rectangle Rail=>new(xPositionOnScreen+width-68,yPositionOnScreen+146,24,capacity*step);
        Rectangle Thumb
        {
            get
            {
                var r=Rail;
                int h=r.Height*capacity/controls.Length;
                return new(r.X+3,r.Y+first*(r.Height-h)/Math.Max(1,Limit),r.Width-6,h);
            }
        }
        static int GameMinutes=>ReviewWeather.Active(Game1.currentLocation)?(int)Sky.Minutes(Sky.ReviewTime):
            Math.Clamp((int)Sky.Minutes(Game1.timeOfDay),RenderSettings.Dawn,RenderSettings.LastTime);
        static bool Enabled(int index)=>index>=Time?RenderSettings.Current.Geometry3D:
            RenderSettings.Current.Available(rows[index].Feature);
        internal Page(GameMenu menu,Action save)
        {
            this.save=save;
            var inventory=menu.pages[GameMenu.inventoryTab];
            xPositionOnScreen=menu.xPositionOnScreen;
            yPositionOnScreen=menu.yPositionOnScreen;
            width=inventory.width;
            height=inventory.height;
            capacity=Math.Clamp((height-188)/86,1,controls.Length);
            step=(height-188)/capacity;
            for(int i=0;i<controls.Length;i++)
            {
                string name=i==Time?"Time of day":i==Gain?"Indirect light":i==Weight?"Ambient occlusion":rows[i].Label;
                controls[i]=new ClickableComponent(Rectangle.Empty,name){myID=TabId+i+1};
            }
            Navigation();
        }
        void Navigation()
        {
            ClickableComponent? previous=null;
            for(int i=0;i<controls.Length;i++)
            {
                var c=controls[i];
                bool shown=i>=first && i<first+capacity;
                c.bounds=shown?new Rectangle(xPositionOnScreen+60,Rail.Top+(i-first)*step,width-144,step):Rectangle.Empty;
                c.visible=shown && Enabled(i);
                if(!c.visible)continue;
                c.upNeighborID=previous?.myID??TabId;
                c.downNeighborID=-1;
                if(previous!=null)previous.downNeighborID=c.myID;
                previous=c;
            }
        }
        void Scroll(int top)
        {
            first=Math.Clamp(top,0,Limit);
            row=Math.Clamp(row,first,first+capacity-1);
            Navigation();
        }
        public override void receiveScrollWheelAction(int direction)
        {
            if(!dragging && !scrolling)Scroll(first-Math.Sign(direction));
        }
        public override void populateClickableComponentList()=>allClickableComponents=new(controls);
        public override void snapToDefaultClickableComponent()
        {
            currentlySnappedComponent=controls[row];
            snapCursorToCurrentSnappedComponent();
        }
        void Set(bool? value=null)
        {
            var s=RenderSettings.Current;
            if(!controls[row].visible)return;
            if(row==Time)
            {
                double seconds=LocalSky.Seconds;
                int now=s.TimeAt(seconds)??GameMinutes;
                const int step=RenderSettings.TimeStep;
                RenderSettings.Current=value.HasValue?
                    s.WithTime((value.Value?now/step+1:(now-1)/step)*step):s.ToggleSweep(seconds);
                return;
            }
            if(row==Gain)
            {
                RenderSettings.Current=s.AdjustIndirect(value.HasValue?s.IndirectPercent+
                    (value.Value?1:-1)*RenderSettings.IndirectStep:100);
                return;
            }
            if(row==Weight)
            {
                ChangeWeight(value.HasValue?s.AmbientOcclusionPercent+
                    (value.Value?1:-1)*RenderSettings.OcclusionStep:100);
                return;
            }
            var feature=rows[row].Feature;
            var next=s.Set(feature,value??!s.On(feature));
            if(next==s)return;
            RenderSettings.Current=next;
            Navigation();
            // A native tab switch does not close its previous page.
            save();
        }
        static Rectangle Track(Rectangle r)=>new(r.Left+70,r.Center.Y+12,r.Width-92,8);
        static Rectangle Auto(Rectangle r)=>new(r.Left+248,r.Center.Y-35,94,36);
        static Rectangle Live(Rectangle r)=>new(r.Left+350,r.Center.Y-35,86,36);
        void ChangeWeight(int value)
        {
            var s=RenderSettings.Current;
            var updated=s.AdjustOcclusion(value);
            if(updated==s)return;
            RenderSettings.Current=updated;
            save();
        }
        void Drag(int x,int y)
        {
            if(scrolling)
            {
                Scroll((int)Math.Round((y-grab-Rail.Top)*(double)Limit/(Rail.Height-Thumb.Height)));
                return;
            }
            if(!dragging)return;
            var track=Track(controls[row].bounds);
            double t=Math.Clamp((x-track.Left)/(double)track.Width,0,1);
            if(row==Time)
                RenderSettings.Current=RenderSettings.Current.WithTime(RenderSettings.Dawn+
                    (int)Math.Round(t*(RenderSettings.LastTime-RenderSettings.Dawn)));
            else if(row==Gain)RenderSettings.Current=RenderSettings.Current.AdjustIndirect(
                (int)Math.Round(t*RenderSettings.MaxIndirect));
            else ChangeWeight((int)Math.Round(t*RenderSettings.MaxOcclusion));
        }
        public override void leftClickHeld(int x,int y)=>Drag(x,y);
        public override void releaseLeftClick(int x,int y)
        {
            Drag(x,y);
            dragging=scrolling=false;
        }
        public override void receiveLeftClick(int x,int y,bool playSound=true)
        {
            dragging=scrolling=false;
            if(Limit>0 && Rail.Contains(x,y))
            {
                if(Thumb.Contains(x,y)){scrolling=true;grab=y-Thumb.Top;}
                else Scroll(first+(y<Thumb.Top?-1:1));
                return;
            }
            for(int i=first;i<first+capacity;i++)
            {
                var bounds=controls[i].bounds;
                if(!controls[i].visible || !bounds.Contains(x,y))continue;
                row=i;
                if(i==Time && Auto(bounds).Contains(x,y)){Set();return;}
                if(i==Time && Live(bounds).Contains(x,y))
                {
                    RenderSettings.Current=RenderSettings.Current.WithTime(null);
                    return;
                }
                dragging=i>=Time;
                if(dragging)Drag(x,y);
                else Set();
                return;
            }
        }
        public override void receiveKeyPress(Keys key)
        {
            dragging=scrolling=false;
            if(key is Keys.PageUp or Keys.PageDown)Scroll(first+(key==Keys.PageUp?-capacity:capacity));
            else if(key is Keys.Up or Keys.Down)
            {
                int move=key==Keys.Up?-1:1;
                do {row=(row+move+controls.Length)%controls.Length;}
                while(!Enabled(row));
                Scroll(Math.Clamp(first,row-capacity+1,row));
            }
            else if(key is Keys.Left or Keys.Right)Set(key==Keys.Right);
            else if(key==Keys.Home && row==Time)RenderSettings.Current=RenderSettings.Current.WithTime(null);
            else if(key is Keys.Space or Keys.Enter)Set();
            else if(key!=Keys.Escape)base.receiveKeyPress(key);
        }
        public override void draw(SpriteBatch b)
        {
            var title=Game1.dialogueFont;
            var font=Game1.smallFont;
            var ink=Game1.textColor;
            var settings=RenderSettings.Current;
            int x=controls[first].bounds.Left;
            b.DrawString(title,"3D settings",new Vector2(x+12,yPositionOnScreen+80),ink);
            var mouse=new Point(Game1.getMouseX(true),Game1.getMouseY(true));
            if(Limit>0)
            {
                b.Draw(Game1.staminaRect,Rail,ink*.18f);
                b.Draw(Game1.staminaRect,Thumb,scrolling || Rail.Contains(mouse)?Color.SaddleBrown:ink*.68f);
            }
            for(int i=first;i<first+capacity;i++)
            {
                var name=controls[i].name;
                string hint=i>=Time?"":rows[i].Hint;
                var bounds=controls[i].bounds;
                int y=bounds.Center.Y;
                bool active=controls[i].visible;
                bool on=i<Time && settings.On(rows[i].Feature);
                bool hover=bounds.Contains(mouse);
                if(active && (row==i || hover))
                    b.Draw(Game1.staminaRect,bounds,Color.SaddleBrown*(hover?.14f:.07f));
                Color color=active?ink:Color.DimGray;
                if(i>=Time)
                {
                    bool time=i==Time;
                    int amount=i==Gain?settings.IndirectPercent:settings.Occlusion;
                    int maximum=i==Gain?RenderSettings.MaxIndirect:RenderSettings.MaxOcclusion;
                    int minute=time?settings.TimeAt(LocalSky.Seconds)??GameMinutes:0;
                    string value=!active?"Requires 3D geometry":time?RenderSettings.Clock(minute):i==Gain?settings.IndirectLabel:$"{amount}%";
                    if(time && active)
                    {
                        void Button(Rectangle area,string label,bool selected)
                        {
                            b.Draw(Game1.staminaRect,area,ink*(selected?.9f:area.Contains(mouse)?.32f:.14f));
                            b.DrawString(font,label,area.Center.ToVector2(),selected?Color.Wheat:ink,
                                0,font.MeasureString(label)/2,.88f,SpriteEffects.None,1);
                        }
                        Button(Auto(bounds),settings.Sweeping?"Stop":"Auto",settings.Sweeping);
                        Button(Live(bounds),"Live",!settings.Sweeping && !settings.PreviewMinutes.HasValue);
                    }
                    b.DrawString(font,name,new Vector2(x+70,y-33),color);
                    b.DrawString(font,value,new Vector2(bounds.Right-14-font.MeasureString(value).X,y-33),color);
                    var track=Track(bounds);
                    int fill=time?track.Width*(minute-RenderSettings.Dawn)/(RenderSettings.LastTime-RenderSettings.Dawn):
                        track.Width*amount/maximum;
                    b.Draw(Game1.staminaRect,track,color*.25f);
                    if(active)
                    {
                        b.Draw(Game1.staminaRect,new Rectangle(track.X,track.Y,fill,track.Height),Color.SaddleBrown);
                        int normal=track.Left+(time?track.Width*(720-RenderSettings.Dawn)/(RenderSettings.LastTime-RenderSettings.Dawn):
                            track.Width*100/maximum);
                        b.Draw(Game1.staminaRect,new Rectangle(normal-1,track.Y-4,2,16),color);
                        b.Draw(Game1.staminaRect,new Rectangle(track.X+fill-7,track.Y-7,14,22),color);
                    }
                    continue;
                }
                var box=on?OptionsCheckbox.sourceRectChecked:OptionsCheckbox.sourceRectUnchecked;
                b.Draw(Game1.mouseCursors,new Rectangle(x+14,y-18,36,36),box,Color.White*(active?1f:.33f));
                b.DrawString(font,name,new Vector2(x+70,y-33),color);
                string help=active?hint:"Requires 3D geometry";
                float scale=Math.Min(.88f,(bounds.Width-86)/font.MeasureString(help).X);
                b.DrawString(font,help,new Vector2(x+70,y+5),color*.82f,0,Vector2.Zero,scale,SpriteEffects.None,1);
            }
        }
    }
}
