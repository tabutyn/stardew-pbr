using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

public sealed class ModEntry : Mod
{
    LiveLighting? live;
    public override void Entry(IModHelper helper)
    {
        try { Capture.Hook(new Harmony(ModManifest.UniqueID)); }
        catch(Exception e)
        {
            Monitor.Log($"Farm preview unavailable with this version of MonoGame. {e}",LogLevel.Error);
            return;
        }
        live=new LiveLighting(helper,Monitor);
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(e.Button!=SButton.F9 || !Context.IsPlayerFree)return;
            if(Game1.currentLocation is not Farm || Context.IsMultiplayer || Context.IsSplitScreen)
            {
                Game1.showRedMessage("Open the lighting preview outdoors on a single-player farm.");
                return;
            }
            helper.Input.Suppress(e.Button);
            Open();
        };
        helper.Events.Display.MenuChanged+=(_,e)=>{
            if(e.OldMenu is PreviewMenu previous)previous.Dispose();
        };
    }

    internal void Open()
    {
        try
        {
            var frame=Capture.Take((Farm)Game1.currentLocation);
            Monitor.Log($"Captured {frame.Width} x {frame.Height} farm with {frame.Torches.Length} torches.",LogLevel.Trace);
            Game1.activeClickableMenu=new PreviewMenu(frame,Monitor);
        }
        catch(Exception e)
        {
            Monitor.Log($"Could not capture this farm. {e}",LogLevel.Error);
            Game1.showRedMessage("Farm preview unavailable. See the SMAPI log.");
        }
    }
}

internal sealed class PreviewMenu : IClickableMenu, IDisposable
{
    readonly record struct Request(int X,int Y,Layer Layer,Options Options);
    readonly int w,h;
    readonly Texture2D screen;
    readonly IMonitor log;
    readonly uint[] buffer;
    readonly Task<Lighting> renderer;
    Task? render;
    Request? submitted,displayed;
    Options options=Options.Default;
    Layer layer;
    float zoom=1;
    Vector2 center;
    Point lamp,last;
    bool pinned,drag,disposed;

    internal PreviewMenu(Frame frame,IMonitor monitor)
    {
        log=monitor;
        w=frame.Width; h=frame.Height;
        center=new(w/2,h/2);
        lamp=new(w/2,h/2);
        last=MousePoint();
        screen=new Texture2D(Game1.graphics.GraphicsDevice,w,h);
        buffer=new uint[w*h];
        renderer=Task.Run(()=>new Lighting(new Scene(frame)));
    }

    static Point MousePoint()=>new(Game1.getMouseX(),Game1.getMouseY());
    static bool Panning()=>Mouse.GetState().RightButton==ButtonState.Pressed;
    static int Width=>Game1.uiViewport.Width;
    static int Height=>Game1.uiViewport.Height;
    float Scale=>Math.Min((Width-16f)/w,(Height-92f)/h)*zoom;
    Vector2 Mid=>new(Width/2f,(Height-24)/2f);
    Vector2 World(Point mouse)=>center+(mouse.ToVector2()-Mid)/Scale;
    void Clamp()
    {
        var extent=new Vector2(w,h);
        var half=Vector2.Min(extent,new Vector2(Width-16,Height-92)/Scale)/2;
        center=Vector2.Clamp(center,half,extent-half);
    }
    public override void receiveScrollWheelAction(int direction)
    {
        var p=MousePoint(); var anchor=World(p);
        zoom=Math.Clamp(zoom*MathF.Pow(1.3f,Math.Sign(direction)),1,32);
        center+=anchor-World(p);
        Clamp();
    }
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var p=World(new(x,y));
        if(p.X<0||p.Y<0||p.X>=w||p.Y>=h)return;
        lamp=p.ToPoint(); pinned=!pinned;
    }
    public override void receiveKeyPress(Keys key)
    {
        if(key is Keys.Escape or Keys.F9) { exitThisMenu(false); return; }
        if(key is >=Keys.D1 and <=Keys.D8)layer=(Layer)(key-Keys.D1);
        if(key==Keys.Home){zoom=1;Clamp();}
        if(key==Keys.T)options=options with {Torches=!options.Torches};
        if(key==Keys.N)options=options with {Normals=!options.Normals};
        if(key==Keys.S)options=options with {Shadows=!options.Shadows};
        if(key==Keys.B)options=options with {Bounce=!options.Bounce};
        if(key==Keys.OemPlus)receiveScrollWheelAction(1);
        if(key==Keys.OemMinus)receiveScrollWheelAction(-1);
    }

    public override void update(GameTime time)
    {
        if(disposed)return;
        var p=MousePoint();
        bool pan=Panning();
        if(pan&&drag){center+=(last.ToVector2()-p.ToVector2())/Scale;Clamp();}
        if(!pinned&&!pan&&(p!=last||submitted==null))
        {
            var a=World(p);
            if(a.X>=0&&a.Y>=0&&a.X<w&&a.Y<h)lamp=a.ToPoint();
        }
        last=p;drag=pan;
        // Only one in-flight request. The next one always picks up the
        // latest cursor position, even if several input ticks passed.
        if(!renderer.IsCompleted || render is {IsCompleted:false})return;
        if((renderer.Exception??render?.Exception) is Exception error)
        {
            log.Log($"Preview rendering failed. {error}",LogLevel.Error);
            exitThisMenu(false);
            return;
        }
        if(render!=null)
        {
            screen.SetData(buffer);
            displayed=submitted;
            render=null;
        }
        var next=new Request(lamp.X,lamp.Y,layer,options);
        if(next==submitted)return;
        submitted=next;
        var engine=renderer.Result;
        render=Task.Run(()=>engine.Render(buffer,next.X,next.Y,next.Layer,next.Options));
    }

    static void Label(SpriteBatch b,string text,int y,Color color)
    {
        var font=Game1.smallFont;
        float width=font.MeasureString(text).X;
        float scale=Math.Min(1,(Width-20)/width);
        b.DrawString(font,text,new Vector2((Width-width*scale)/2,y),color,0,Vector2.Zero,scale,SpriteEffects.None,1);
    }
    public override void draw(SpriteBatch b)
    {
        if(disposed)return;
        Color bg=new(15,20,32);
        void Bar(int start,int height)=>b.Draw(Game1.staminaRect,new Rectangle(0,start,Width,height),bg);
        Bar(0,Height);
        if(displayed is Request image)
        {
            Clamp();
            var pos=Mid-center*Scale;
            b.Draw(screen,pos,null,Color.White,0,Vector2.Zero,Scale,SpriteEffects.None,0);
            if(image.Layer==Layer.Lit)
            {
                var spot=pos+new Vector2(image.X+.5f,image.Y+.5f)*Scale;
                b.Draw(Game1.staminaRect,new Rectangle((int)spot.X-4,(int)spot.Y-5,8,10),new Color(82,45,29));
                b.Draw(Game1.staminaRect,new Rectangle((int)spot.X-2,(int)spot.Y-3,4,6),new Color(255,248,183));
            }
        }
        Bar(0,31);Bar(Height-58,58);
        string mode=displayed==null?"Building surface maps...":$"{displayed.Value.Layer}   {zoom:0.0}x   {(pinned?"Pinned":"Follow mouse")}";
        Label(b,$"Stardew PBR    /    {mode}    /    1-8 Layers    Esc Close",3,Color.Wheat);
        Label(b,"Wheel Zoom     Right drag Pan     Click Pin / release     Home Fit",Height-56,Color.White);
        static string State(bool on)=>on?"on":"off";
        Label(b,$"T Torches {State(options.Torches)}     N Normals {State(options.Normals)}     S Shadows {State(options.Shadows)}     B Bounce {State(options.Bounce)}",Height-30,Color.Wheat);
        drawMouse(b);
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        screen.Dispose();
    }
}
