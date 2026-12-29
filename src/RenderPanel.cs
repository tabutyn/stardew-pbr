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
    const string Key="render-settings";
    readonly IModHelper helper;
    readonly IMonitor log;
    ClickableComponent? exit;
    Rectangle tab;
    internal RenderPanel(IModHelper helper,IMonitor log)
    {
        this.helper=helper;this.log=log;
        try{RenderSettings.Current=(helper.Data.ReadGlobalData<RenderSettings>(Key)??new()).Limit();}
        catch(Exception ex){log.Log($"Using default 3D settings. {ex.Message}",LogLevel.Warn);}
        helper.Events.Display.RenderingActiveMenu+=Position;
        helper.Events.Display.RenderedActiveMenu+=Draw;
        helper.Events.Input.ButtonPressed+=Press;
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
        static readonly string[] Names={"Aperture radius","Camera count","Light ball radius","Point light count"};
        static readonly int[] Max={40,16,32,16};
        readonly Action save;
        int row,drag=-1;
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
        int Step=>(height-134)/4;
        int Y(int i)=>Top+72+Step*i+Step/2;
        Rectangle Slider(int i)=>new(Left+width/2,Y(i)-20,width/2-138,40);
        Rectangle Done=>new(Left+width/2-72,Top+height-66,144,50);
        static int Minimum(int i)=>i==1 || i==3?1:0;
        static int Value(int i)
        {
            var s=RenderSettings.Current;
            return i switch {0=>(int)MathF.Round(s.ApertureRadius*20),1=>s.CameraCount,
                2=>(int)MathF.Round(s.LightRadius*2),_=>s.PointCount};
        }
        void Set(int i,int value)
        {
            value=Math.Clamp(value,Minimum(i),Max[i]);
            if(value==Value(i))return;
            var s=RenderSettings.Current;
            RenderSettings.Current=i switch {
                0=>s with {ApertureRadius=value/20f},1=>s with {CameraCount=value},
                2=>s with {LightRadius=value/2f},_=>s with {PointCount=value}};
            changed=true;
        }
        public override void receiveLeftClick(int x,int y,bool playSound=true)
        {
            if(Done.Contains(x,y)){exitThisMenu();return;}
            for(int i=0;i<4;i++)
            {
                if(Math.Abs(y-Y(i))>Step/2 || x<Left || x>Left+width)continue;
                row=i;
                var bar=Slider(i);
                if(x>=bar.Left-6 && x<=bar.Right+6){drag=i;leftClickHeld(x,y);}
                else if(x>=bar.Left-48 && x<=bar.Right+48)Set(i,Value(i)+(x<bar.Left?-1:1));
                return;
            }
        }
        public override void leftClickHeld(int x,int y)
        {
            if(drag<0)return;
            var bar=Slider(drag);
            Set(drag,Minimum(drag)+(int)MathF.Round((x-bar.X)*(Max[drag]-Minimum(drag))/(float)Math.Max(1,bar.Width)));
        }
        public override void releaseLeftClick(int x,int y)=>drag=-1;
        public override void receiveKeyPress(Keys key)
        {
            if(key==Keys.Up)row=(row+3)%4;
            else if(key==Keys.Down)row=(row+1)%4;
            else if(key is Keys.Left or Keys.Right)Set(row,Value(row)+(key==Keys.Left?-1:1));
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
            for(int i=0;i<4;i++)
            {
                var bar=Slider(i);
                int y=Y(i),v=Value(i);
                if(row==i)b.Draw(Game1.staminaRect,new Rectangle(Left+22,y-22,width-44,44),Color.SaddleBrown*.12f);
                b.DrawString(Game1.smallFont,Names[i],new Vector2(Left+34,y-13),Game1.textColor);
                Label(b,"-",bar.Left-24,y,1.4f);Label(b,"+",bar.Right+24,y,1.2f);
                int split=bar.Width*(v-Minimum(i))/(Max[i]-Minimum(i));
                b.Draw(Game1.staminaRect,new Rectangle(bar.X,y-4,bar.Width,8),Color.SaddleBrown);
                b.Draw(Game1.staminaRect,new Rectangle(bar.X,y-4,split,8),Color.SeaGreen);
                b.Draw(Game1.staminaRect,new Rectangle(bar.X+split-6,y-13,12,26),Game1.textColor);
                string value=i switch {0=>$"{v/20f:0.00}°",2=>$"{v/2f:0.#} px",_=>v.ToString()};
                Label(b,value,Left+width-60,y,.93f);
            }
            drawTextureBox(b,Done.X,Done.Y,Done.Width,Done.Height,Color.White);
            Label(b,"Done",Done.Center.X,Done.Center.Y,1);
            drawMouse(b);
        }
    }
}
