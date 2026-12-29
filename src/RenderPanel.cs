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
        static readonly int Weight=rows.Length,Inspect=Weight+1;
        readonly ClickableComponent[] controls=new ClickableComponent[rows.Length+2];
        bool dragging;
        int row;
        internal Page(GameMenu menu,Action save)
        {
            this.save=save;
            var inventory=menu.pages[GameMenu.inventoryTab];
            xPositionOnScreen=menu.xPositionOnScreen;
            yPositionOnScreen=menu.yPositionOnScreen;
            width=inventory.width;
            height=inventory.height;
            int step=(height-188)/controls.Length;
            for(int i=0;i<controls.Length;i++)
            {
                var bounds=new Rectangle(xPositionOnScreen+60,yPositionOnScreen+146+i*step,width-120,step);
                string name=i==Weight?"Ambient occlusion":i==Inspect?"Show occlusion map":rows[i].Label;
                controls[i]=new ClickableComponent(bounds,name){myID=TabId+i+1};
            }
            Navigation();
        }
        void Navigation()
        {
            ClickableComponent? previous=null;
            for(int i=0;i<controls.Length;i++)
            {
                var c=controls[i];
                c.visible=i>=Weight?RenderSettings.Current.Geometry3D:RenderSettings.Current.Available(rows[i].Feature);
                if(!c.visible)continue;
                c.upNeighborID=previous?.myID??TabId;
                c.downNeighborID=-1;
                if(previous!=null)previous.downNeighborID=c.myID;
                previous=c;
            }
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
            if(row==Weight)
            {
                ChangeWeight(value.HasValue?s.AmbientOcclusionPercent+
                    (value.Value?1:-1)*RenderSettings.OcclusionStep:100);
                return;
            }
            if(row==Inspect)
            {
                RenderSettings.Current=s with {InspectOcclusion=value??!s.InspectOcclusion};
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
        Rectangle Track
        {
            get
            {
                var r=controls[Weight].bounds;
                return new Rectangle(r.Left+70,r.Center.Y+12,r.Width-92,8);
            }
        }
        void ChangeWeight(int value)
        {
            var s=RenderSettings.Current;
            var updated=s.AdjustOcclusion(value);
            if(updated==s)return;
            RenderSettings.Current=updated;
            save();
        }
        void Drag(int x)=>ChangeWeight((int)Math.Round((x-Track.Left)*(double)RenderSettings.MaxOcclusion/Track.Width));
        public override void leftClickHeld(int x,int y)
        {
            if(dragging)Drag(x);
        }
        public override void releaseLeftClick(int x,int y)
        {
            if(dragging)Drag(x);
            dragging=false;
        }
        public override void receiveLeftClick(int x,int y,bool playSound=true)
        {
            for(int i=0;i<controls.Length;i++)
            {
                if(!controls[i].visible || !controls[i].bounds.Contains(x,y))continue;
                row=i;
                dragging=i==Weight;
                if(dragging)Drag(x);
                else Set();
                return;
            }
        }
        public override void receiveKeyPress(Keys key)
        {
            if(key is Keys.Up or Keys.Down)
            {
                int move=key==Keys.Up?-1:1;
                do {row=(row+move+controls.Length)%controls.Length;}
                while(!controls[row].visible);
            }
            else if(key is Keys.Left or Keys.Right)Set(key==Keys.Right);
            else if(key is Keys.Space or Keys.Enter)Set();
            else if(key!=Keys.Escape)base.receiveKeyPress(key);
        }
        public override void draw(SpriteBatch b)
        {
            var title=Game1.dialogueFont;
            var font=Game1.smallFont;
            var ink=Game1.textColor;
            var settings=RenderSettings.Current;
            int x=controls[0].bounds.Left;
            b.DrawString(title,"3D settings",new Vector2(x+12,yPositionOnScreen+80),ink);
            var mouse=new Point(Game1.getMouseX(true),Game1.getMouseY(true));
            for(int i=0;i<controls.Length;i++)
            {
                var name=controls[i].name;
                string hint=i==Inspect?"Inspect ambient light only. White is open, black is occluded.":
                    i==Weight?"":rows[i].Hint;
                var bounds=controls[i].bounds;
                int y=bounds.Center.Y;
                bool active=controls[i].visible;
                bool on=i==Inspect?settings.ShowOcclusion:i!=Weight && settings.On(rows[i].Feature);
                bool hover=bounds.Contains(mouse);
                if(active && (row==i || hover))
                    b.Draw(Game1.staminaRect,bounds,Color.SaddleBrown*(hover?.14f:.07f));
                Color color=active?ink:Color.DimGray;
                if(i==Weight)
                {
                    string value=active?$"{settings.Occlusion}%":"Requires 3D geometry";
                    b.DrawString(font,name,new Vector2(x+70,y-33),color);
                    b.DrawString(font,value,new Vector2(bounds.Right-14-font.MeasureString(value).X,y-33),color);
                    var track=Track;
                    int fill=track.Width*settings.Occlusion/RenderSettings.MaxOcclusion;
                    b.Draw(Game1.staminaRect,track,color*.25f);
                    if(active)
                    {
                        b.Draw(Game1.staminaRect,new Rectangle(track.X,track.Y,fill,track.Height),Color.SaddleBrown);
                        int normal=track.Left+track.Width*100/RenderSettings.MaxOcclusion;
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
