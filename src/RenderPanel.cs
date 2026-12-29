using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

// Leave the native page indices, page list and exit action alone. Insert
// one button by moving the exit hit box and its own art together.
internal sealed class RenderPanel
{
    const string Key="render-flags";
    internal static bool IsOpen=>Game1.activeClickableMenu is Panel ||
        Game1.activeClickableMenu is GameMenu menu && menu.GetChildMenu() is Panel;
    readonly IModHelper helper;
    readonly IMonitor log;
    ClickableComponent? exit;
    Rectangle tab;
    internal RenderPanel(IModHelper helper,IMonitor log,bool legacyFish)
    {
        this.helper=helper;this.log=log;
        // Migrate the original fish preference only until the first flag save.
        RenderSettings.Current=new(){VisibleFish=legacyFish};
        try{RenderSettings.Current=helper.Data.ReadGlobalData<RenderSettings>(Key)??RenderSettings.Current;}
        catch(Exception ex){log.Log($"Using default 3D settings. {ex.Message}",LogLevel.Warn);}
        helper.Events.Display.RenderingActiveMenu+=Position;
        helper.Events.Display.RenderedActiveMenu+=Draw;
        helper.Events.Input.ButtonPressed+=Press;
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
    void Position(object? sender,RenderingActiveMenuEventArgs args)
    {
        if(Game1.activeClickableMenu is not GameMenu game || game.tabs.Count<=GameMenu.exitTab)return;
        var button=game.tabs[GameMenu.exitTab];
        if(exit==button && button.bounds.X==tab.Right)return;
        exit=button;
        tab=button.bounds;
        int right=Math.Min(Game1.uiViewport.Width,game.upperRightCloseButton?.bounds.Left??Game1.uiViewport.Width);
        if(tab.Right+tab.Width>right)
        {
            int start=game.tabs[0].bounds.Left;
            int step=Math.Max(1,(right-start)/(GameMenu.exitTab+2));
            for(int i=0;i<GameMenu.exitTab;i++)
            {
                game.tabs[i].bounds.X=start+step*i;
                game.tabs[i].bounds.Width=step;
            }
            tab.X=start+step*GameMenu.exitTab;tab.Width=step;
            button.bounds.Width=step;
        }
        button.bounds.X=tab.Right;
    }
    bool Visible(GameMenu game)=>exit!=null && game.tabs.Count>GameMenu.exitTab &&
        game.tabs[GameMenu.exitTab]==exit && game.GetChildMenu()==null && game.currentTab!=GameMenu.mapTab;
    void Draw(object? sender,RenderedActiveMenuEventArgs args)
    {
        if(Game1.activeClickableMenu is not GameMenu game || !Visible(game))return;
        var b=args.SpriteBatch;
        bool hover=tab.Contains(Game1.getMouseX(true),Game1.getMouseY(true));
        var box=new Rectangle(tab.X+2,tab.Y+(hover?-4:0),tab.Width-4,Math.Min(tab.Height,64));
        IClickableMenu.drawTextureBox(b,box.X,box.Y,box.Width,box.Height,hover?Color.White:Color.Wheat);
        Label(b,"3D",box.Center.X,box.Center.Y,1);
        if(hover)game.drawMouse(b);
    }
    void Press(object? sender,ButtonPressedEventArgs e)
    {
        if(e.Button!=SButton.MouseLeft || Game1.activeClickableMenu is not GameMenu game || !Visible(game) ||
            !tab.Contains(new Point(Game1.getMouseX(true),Game1.getMouseY(true))) || !game.readyToClose())return;
        helper.Input.Suppress(e.Button);
        game.SetChildMenu(new Panel(Save));
        log.Log("Opened 3D lighting and aperture controls.",LogLevel.Trace);
        Game1.playSound("smallSelect");
    }
    static void Label(SpriteBatch b,string text,int x,int y,float scale)
    {
        var font=Game1.smallFont;
        b.DrawString(font,text,new Vector2(x,y),Game1.textColor,0,font.MeasureString(text)/2,scale,SpriteEffects.None,1);
    }
    sealed class Panel : IClickableMenu
    {
        static readonly (RenderFeature Feature,string Label)[] rows={
            (RenderFeature.Aperture,"Aperture camera"),
            (RenderFeature.Geometry,"3D geometry"),
            (RenderFeature.SoftShadows,"Soft shadows"),
            (RenderFeature.Fish,"Visible fish")};
        readonly Action save;
        int row;
        bool changed;
        internal Panel(Action save)
        {
            this.save=save;
            Layout();
        }
        void Layout()
        {
            width=Math.Min(620,Game1.uiViewport.Width-24);
            height=Math.Min(438,Game1.uiViewport.Height-24);
            xPositionOnScreen=(Game1.uiViewport.Width-width)/2;
            yPositionOnScreen=(Game1.uiViewport.Height-height)/2;
        }
        int Left=>xPositionOnScreen;
        int Top=>yPositionOnScreen;
        int Step=>(height-134)/rows.Length;
        int Y(int i)=>Top+72+Step*i+Step/2;
        Rectangle Row(int i)=>new(Left+24,Y(i)-Step/2,width-48,Step);
        Rectangle Done=>new(Left+width/2-72,Top+height-66,144,50);
        void Set(bool? value=null)
        {
            var s=RenderSettings.Current;
            var feature=rows[row].Feature;
            var next=s.Set(feature,value??!s.On(feature));
            if(next==s)return;
            RenderSettings.Current=next;
            changed=true;
        }
        public override void receiveLeftClick(int x,int y,bool playSound=true)
        {
            if(Done.Contains(x,y)){exitThisMenu();return;}
            for(int i=0;i<rows.Length;i++)
            {
                if(!Row(i).Contains(x,y) || !RenderSettings.Current.Available(rows[i].Feature))continue;
                row=i;
                Set();
                return;
            }
        }
        public override void receiveKeyPress(Keys key)
        {
            if(key is Keys.Up or Keys.Down)
            {
                int move=key==Keys.Up?-1:1;
                do {row=(row+move+rows.Length)%rows.Length;}
                while(!RenderSettings.Current.Available(rows[row].Feature));
            }
            else if(key is Keys.Left or Keys.Right)Set(key==Keys.Right);
            else if(key==Keys.Space)Set();
            else if(key is Keys.Enter or Keys.Escape)exitThisMenu();
            else base.receiveKeyPress(key);
        }
        protected override void cleanupBeforeExit()
        {
            if(changed)save();
            base.cleanupBeforeExit();
        }
        public override void draw(SpriteBatch b)
        {
            Layout();
            b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.45f);
            drawTextureBox(b,Left,Top,width,height,Color.White);
            Label(b,"3D",Left+width/2,Top+44,1.25f);
            var settings=RenderSettings.Current;
            var font=Game1.smallFont;
            for(int i=0;i<rows.Length;i++)
            {
                var (feature,name)=rows[i];
                var bounds=Row(i);
                int y=Y(i);
                bool active=settings.Available(feature),on=settings.On(feature);
                bool hover=bounds.Contains(Game1.getMouseX(true),Game1.getMouseY(true));
                if(active && (row==i || hover))b.Draw(Game1.staminaRect,bounds,Color.SaddleBrown*(hover?.18f:.10f));
                Color ink=active?Game1.textColor:Color.DimGray;
                string value=on?"On":"Off";
                if(!active && width>490)value="Off (requires 3D)";
                var size=font.MeasureString(value);
                b.DrawString(font,name,new Vector2(bounds.Left+12,y-font.MeasureString(name).Y/2),ink);
                b.DrawString(font,value,new Vector2(bounds.Right-size.X-66,y-size.Y/2),ink);
                var track=new Rectangle(bounds.Right-56,y-12,44,24);
                b.Draw(Game1.staminaRect,track,!active?Color.Gray:on?Color.SeaGreen:Color.SaddleBrown);
                b.Draw(Game1.staminaRect,new Rectangle(track.X+(on?23:3),y-9,18,18),active?Color.White:Color.LightGray);
            }
            drawTextureBox(b,Done.X,Done.Y,Done.Width,Done.Height,Color.White);
            Label(b,"Done",Done.Center.X,Done.Center.Y,1);
            drawMouse(b);
        }
    }
}
