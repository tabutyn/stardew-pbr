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
        try
        {
            var harmony=new Harmony(ModManifest.UniqueID);
            Capture.Hook(harmony);
            SurfaceCursor.Hook(harmony);
        }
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
    readonly record struct Request(int X,int Y,Layer Layer,Options Options,Orbit View);
    readonly int w,h;
    readonly Texture2D screen;
    readonly IMonitor log;
    readonly uint[] buffer;
    readonly Task<Lighting> renderer;
    Task? render;
    Request? submitted,displayed;
    Options options=Options.Default;
    Layer layer;
    Orbit orbit;
    System.Numerics.Vector3 focus;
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
        if(orbit.Active)return;
        var p=World(new(x,y));
        if(p.X<0||p.Y<0||p.X>=w||p.Y>=h)return;
        lamp=p.ToPoint(); pinned=!pinned;
    }
    public override void receiveKeyPress(Keys key)
    {
        if(key is Keys.Escape or Keys.F9) { exitThisMenu(false); return; }
        if(key is >=Keys.D1 and <=Keys.D8)layer=(Layer)(key-Keys.D1);
        if(key==Keys.D9)layer=Layer.Geometry;
        if(key==Keys.D0)layer=Layer.SurfaceNormals;
        if(layer is Layer.Geometry or Layer.SurfaceNormals &&
            key is Keys.Left or Keys.Right or Keys.Up or Keys.Down && renderer.IsCompletedSuccessfully)
        {
            if(!orbit.Active)focus=renderer.Result.Scene.Pick(lamp.X,lamp.Y).Point;
            orbit=orbit.Rotate(key==Keys.Left?-15:key==Keys.Right?15:0,key==Keys.Down?-10:key==Keys.Up?10:0);
        }
        if(orbit.Active && (key==Keys.R || layer is not (Layer.Geometry or Layer.SurfaceNormals)))
        {
            orbit=default;
            center=new Vector2(focus.X,focus.Y-focus.Z);
            Clamp();
        }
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
        if(!orbit.Active&&!pinned&&!pan)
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
            if(submitted is Request done && done.View.Active && displayed?.View!=done.View && done.View==orbit)
            {
                var p3=survey!.Project(focus);
                center=new Vector2(p3.X,p3.Y);
                Clamp();
            }
            screen.SetData(buffer);
            displayed=submitted;
            render=null;
        }
        var next=new Request(lamp.X,lamp.Y,layer,options,orbit);
        if(next==submitted)return;
        if(layer is Layer.Geometry or Layer.SurfaceNormals && displayed is Request old &&
            old.Layer==layer && old.View==orbit)
        {
            // The inspection texture is independent of the pointer.
            displayed=submitted=next;
            return;
        }
        submitted=next;
        var engine=renderer.Result;
        if(orbit.Active)
        {
            var camera=new Survey(w,h,orbit,layer==Layer.SurfaceNormals,buffer);
            survey=camera;
            render=Task.Run(()=>camera.Draw(engine.Scene));
        }
        else render=Task.Run(()=>engine.Render(buffer,next.X,next.Y,next.Layer,next.Options));
    }
    Survey? survey;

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
            if(!image.View.Active && image.Layer is Layer.Lit or Layer.Geometry or Layer.SurfaceNormals)
            {
                SurfaceCursor.Draw(b,renderer.Result.Scene,image.X,image.Y,pos,Scale,image.Layer!=Layer.Lit);
            }
        }
        Bar(0,31);Bar(Height-58,58);
        string state=displayed is Request view && view.View.Active?
            $"Yaw {view.View.Yaw}°   Elevation {view.View.Elevation}°":pinned?"Pinned":"Follow mouse";
        string mode=displayed==null?"Building surface maps...":$"{displayed.Value.Layer}   {zoom:0.0}x   {state}";
        Label(b,$"Stardew PBR    /    {mode}    /    1-8 Layers    9 Geometry    0 Surface normals    Esc Close",3,Color.Wheat);
        bool reviewing=displayed?.Layer is Layer.Geometry or Layer.SurfaceNormals;
        Label(b,reviewing?"Arrows Rotate / tilt     R Game view     Wheel Zoom     Right drag Pan     Home Fit":
            "Wheel Zoom     Right drag Pan     Click Pin / release     Home Fit",Height-56,Color.White);
        static string State(bool on)=>on?"on":"off";
        if(displayed is Request rotated && rotated.View.Active)
            Label(b,rotated.Layer==Layer.Geometry?"3D proxies   /   Upright silhouettes and solid footprints":
                "World normals   /   Red X     Green -Y     Blue Z",Height-30,Color.Wheat);
        else if(displayed is Request r && r.Layer is Layer.Geometry or Layer.SurfaceNormals)
        {
            var hit=renderer.Result.Scene.Pick(r.X,r.Y);
            var n=hit.Normal;
            Label(b,$"{renderer.Result.Scene.Frame.Sprites[hit.Owner].Kind}   /   {hit.Form}    Height {hit.Point.Z:0.0} px    Normal ({n.X:0.00}, {n.Y:0.00}, {n.Z:0.00})    Gold mark = light",Height-30,Color.Wheat);
        }
        else Label(b,$"T Torches {State(options.Torches)}     N Normals {State(options.Normals)}     S Shadows {State(options.Shadows)}     B Bounce {State(options.Bounce)}",Height-30,Color.Wheat);
        var mouse=World(MousePoint());
        if((!reviewing && displayed?.Layer!=Layer.Lit) || pinned || drag || orbit.Active ||
            mouse.X<0 || mouse.X>=w || mouse.Y<0 || mouse.Y>=h)
            drawMouse(b);
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        screen.Dispose();
    }
}
