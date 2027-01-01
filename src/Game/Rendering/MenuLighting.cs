using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using V2=System.Numerics.Vector2;

namespace StardewPBR;

internal sealed class MenuLighting : IDisposable
{
    const ColorWriteChannels Rgb=ColorWriteChannels.Red|ColorWriteChannels.Green|ColorWriteChannels.Blue;
    [ThreadStatic] static MenuLighting? recording;
    [ThreadStatic] static BatchState lastBatch;
    static MenuLighting? instance;
    static readonly BlendState multiply=new()
        {ColorSourceBlend=Blend.DestinationColor,ColorDestinationBlend=Blend.InverseSourceAlpha,ColorWriteChannels=Rgb};
    static readonly BlendState add=new()
        {ColorSourceBlend=Blend.One,ColorDestinationBlend=Blend.One,ColorWriteChannels=Rgb};

    readonly record struct Layer(Texture2D Texture,V2 At,V2 Right,V2 Down,V2 Uv,V2 Span,float Opacity,MenuClip Clip);
    readonly record struct BatchState(SpriteBatch Batch,SpriteSortMode Sort,BlendState Blend,SamplerState Sampler,
        DepthStencilState Depth,RasterizerState Raster,Effect Effect,Matrix? Transform);
    sealed record Atlas(uint[] Pixels)
    {
        // Keep only the most recent expression per live texture. Speech,
        // blinking, shake and UI scale need no new mesh for the same crop.
        PortraitMesh? frame;
        internal PortraitMesh Expression(int stride,Rectangle source)
        {
            if(frame==null || frame.X!=source.X || frame.Y!=source.Y ||
                frame.Width!=source.Width || frame.Height!=source.Height)
                frame=new(Pixels,stride,source.X,source.Y,source.Width,source.Height);
            return frame;
        }
    }
    bool portraitField;
    readonly ConditionalWeakTable<Texture2D,Atlas> atlases=new();
    readonly HashSet<Type> logged=new();
    readonly RenderTargetBinding[] binding=new RenderTargetBinding[1];
    List<Layer> current=new(),previous=new();
    readonly LiveLighting world;
    readonly Aperture aperture;
    readonly IMonitor log;
    MenuRelief? field;
    readonly List<MenuRelief.Detail> coins=new();
    readonly List<Texture2D> sparkles=new();
    readonly Color[] sparklePixels=new Color[128*128];
    Texture2D? scale,highlight;
    RenderTarget2D? copy;
    ApertureRenderer? lens;
    FocusDistance focusDistance;
    TitleShot titleShot;
    static readonly System.Reflection.FieldInfo? whiteTimer=AccessTools.Field(typeof(TitleMenu),"fadeFromWhiteTimer");
    static readonly System.Reflection.FieldInfo? whiteDuration=AccessTools.Field(typeof(TitleMenu),"fadeFromWhiteDuration");
    static readonly System.Reflection.FieldInfo? logoTimer=AccessTools.Field(typeof(TitleMenu),"logoFadeTimer");

    // Measure the actual animated atlas frames, independent of UI zoom or language.
    static MenuLayer? IntroLayer(Layer s,TitleMenu title)
    {
        if(s.Texture!=title.titleButtonsTexture &&
            !string.Equals(s.Texture.Name?.Replace((char)92,'/'),"Minigames/TitleButtons",StringComparison.OrdinalIgnoreCase))return null;
        var size=V2.Abs(s.Span);
        int w=(int)MathF.Round(size.X),h=(int)MathF.Round(size.Y);
        if(s.Uv.Y>=305 && (w,h) is (111,60) or (85,69))return MenuLayer.Publisher;
        if((w,h)==(26,21) && MathF.Abs(Math.Min(s.Uv.Y,s.Uv.Y+s.Span.Y)-227)<.1f)return MenuLayer.Bird;
        if((w,h)==(400,187))return MenuLayer.Title;
        return null;
    }

    TitleShot Shot(TitleMenu title,int height)
    {
        bool logo=false,birds=false,menu=false;
        foreach(var s in current)
        {
            var kind=IntroLayer(s,title);
            if(kind==MenuLayer.Publisher)logo=true;
            if(kind==MenuLayer.Bird)birds=true;
            if(kind==MenuLayer.Title && s.At.Y+s.Down.Y>height*.18f && s.At.Y<height)menu=true;
        }
        if(!birds && !logo && !menu)return default;
        // Stardew draws the flight behind an opaque white quad even
        // during the publisher sequence. Respect the native skip timers.
        int white=whiteTimer?.GetValue(title) as int? ?? 0;
        int duration=whiteDuration?.GetValue(title) as int? ?? 2000;
        return TitleShot.Frame(logo || (logoTimer?.GetValue(title) as int? ?? 0)>0,white,duration,birds,menu);
    }
    Color[] scaleColors=Array.Empty<Color>(),highlightColors=Array.Empty<Color>();
    DisplayMode requested,mode,lastMode;
    GraphicsFade comparison;
    V2 lastPointer;
    int lastVersion=-1;
    readonly GpuFrame gpuMenu=new();
    IClickableMenu? capturedMenu;
    bool disabled;
    bool lensFailed;

    internal MenuLighting(IModHelper helper,IMonitor log,Harmony harmony,LiveLighting world,Aperture aperture,DeveloperPanel panel)
    {
        this.world=world;
        this.aperture=aperture;
        this.log=log;
        instance=this;
        harmony.Patch(AccessTools.Method(typeof(SpriteBatch),"Begin",new[]{
            typeof(SpriteSortMode),typeof(BlendState),typeof(SamplerState),typeof(DepthStencilState),
            typeof(RasterizerState),typeof(Effect),typeof(Matrix?)}),
            postfix:new HarmonyMethod(typeof(MenuLighting),nameof(Batch)));
        var game=typeof(Context).Assembly.GetType("StardewModdingAPI.Framework.SGame");
        var buffer=game==null?null:AccessTools.DeclaredMethod(game,"ShouldDrawOnBuffer");
        harmony.Patch(buffer??AccessTools.Method(typeof(Game1),"ShouldDrawOnBuffer"),
            postfix:new HarmonyMethod(typeof(MenuLighting),nameof(UseScreenBuffer)));
        helper.Events.Display.RenderingActiveMenu+=Begin;
        helper.Events.Display.RenderedActiveMenu+=End;
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>Dispose();
        helper.Events.Display.MenuChanged+=(_,e)=>{
            comparison=default;requested=mode=DisplayMode.Lit;lastVersion=-1;focusDistance=default;titleShot=default;
            if(e.NewMenu==null)DisposeTargets();
        };
        helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(disabled || !Active || e.Button is not (SButton.Q or SButton.C) ||
                Game1.keyboardDispatcher?.Subscriber?.Selected==true)return;
            helper.Input.Suppress(e.Button);
            requested=e.Button==SButton.Q?ReviewLayers.ToggleGraphics(requested):
                panel.NextMenuView(requested);
        };
    }

    internal static bool Active=>!Context.IsSplitScreen && !Game1.game1.takingMapScreenshot &&
        Game1.activeClickableMenu is not (null or OrbitMenu);

    static void UseScreenBuffer(Game1 __instance,ref bool __result)
    {
        // At native zoom the game can bypass its sampleable screen target.
        // Use the same native buffer path it uses for zoomed views so the
        // title menu and first world frame can both feed the lens.
        if(!__result && instance is { } pass &&
            !__instance.takingMapScreenshot && __instance.screen is {IsDisposed:false} &&
            (Active && !pass.disabled || pass.aperture.Enabled && LiveLighting.Available()))
            __result=true;
    }

    static void Batch(SpriteBatch __instance,SpriteSortMode __0,BlendState __1,SamplerState __2,
        DepthStencilState __3,RasterizerState __4,Effect __5,Matrix? __6)=>
        lastBatch=new(__instance,__0,__1,__2,__3,__4,__5,__6);

    [EventPriority(EventPriority.Low)]
    void Begin(object? sender,RenderingActiveMenuEventArgs args)
    {
        recording=null;
        capturedMenu=null;
        if(disabled || !Active)return;
        mode=comparison.Advance(requested,Game1.currentGameTime.TotalGameTime.TotalSeconds);
        if(mode==DisplayMode.Original)return;
        capturedMenu=Game1.activeClickableMenu;
        current.Clear();
        recording=this;
    }

    // Capture only the menu's own native artwork. SpriteBatch still owns
    // the actual draw order, clipping, translations and animations.
    internal static void Record(Texture2D texture,int first,int end,VertexPositionColorTexture[] vertices)
    {
        if(recording is not { } target || texture is RenderTarget2D ||
            texture.Width==1 && texture.Height==1 || texture.Format!=SurfaceFormat.Color)return;
        var size=new V2(texture.Width,texture.Height);
        var device=texture.GraphicsDevice;
        var viewport=device.Viewport;
        var transform=lastBatch.Transform??Matrix.Identity;
        var scissor=device.ScissorRectangle;
        var clip=device.RasterizerState.ScissorTestEnable?
            new MenuClip(scissor.Left,scissor.Top,scissor.Right,scissor.Bottom):default;
        for(int i=first;i+3<end;i+=4)
        {
            var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];
            if(a.Color.A<30)continue;
            V2 Point(Vector3 position)
            {
                var p=Vector2.Transform(new Vector2(position.X,position.Y),transform);
                return new(p.X+viewport.X,p.Y+viewport.Y);
            }
            var at=Point(a.Position);
            var right=Point(b.Position)-at;
            var down=Point(c.Position)-at;
            if(!float.IsFinite(at.X) || !float.IsFinite(at.Y) ||
                !float.IsFinite(right.LengthSquared()+down.LengthSquared()))continue;
            var uv=new V2(a.TextureCoordinate.X,a.TextureCoordinate.Y)*size;
            var span=new V2(b.TextureCoordinate.X-a.TextureCoordinate.X,
                c.TextureCoordinate.Y-a.TextureCoordinate.Y)*size;
            target.current.Add(new(texture,at,right,down,uv,span,a.Color.A/255f,clip));
        }
    }

    // Follow the exact texture Stardew selects in DialogueBox.drawPortrait,
    // including a dialogue-specific override. Never guess a face from size.
    int Portrait(out Rectangle source,out Rectangle bounds)
    {
        source=bounds=default;
        if(capturedMenu is not DialogueBox {characterDialogue:{ } line})return -1;
        var texture=line.overridePortrait??line.speaker?.Portrait;
        if(texture==null)return -1;
        for(int i=current.Count-1;i>=0;i--)
        {
            var s=current[i];
            if(s.Texture!=texture)continue;
            var a=V2.Min(s.Uv,s.Uv+s.Span);
            source=new((int)MathF.Round(a.X),(int)MathF.Round(a.Y),
                (int)MathF.Round(Math.Abs(s.Span.X)),(int)MathF.Round(Math.Abs(s.Span.Y)));
            if(source.Width is <2 or >512 || source.Height is <2 or >512 ||
                !texture.Bounds.Contains(source))continue;
            var lo=s.At+V2.Min(s.Right,V2.Zero)+V2.Min(s.Down,V2.Zero);
            var hi=s.At+V2.Max(s.Right,V2.Zero)+V2.Max(s.Down,V2.Zero);
            int x=(int)MathF.Floor(lo.X),y=(int)MathF.Floor(lo.Y);
            bounds=new(x,y,(int)MathF.Ceiling(hi.X)-x,(int)MathF.Ceiling(hi.Y)-y);
            if(bounds.Width is >0 and <=1024 && bounds.Height is >0 and <=1024)return i;
        }
        return -1;
    }

    [EventPriority(EventPriority.High)]
    void End(object? sender,RenderedActiveMenuEventArgs args)
    {
        if(recording!=this)return;
        var batch=args.SpriteBatch;
        var prior=lastBatch;
        var device=batch.GraphicsDevice;
        var viewport=device.Viewport;
        var scissor=device.ScissorRectangle;
        int targets=device.RenderTargetCount;
        if(targets==1)device.GetRenderTargets(binding);
        var target=targets==1?binding[0].RenderTarget as RenderTarget2D:null;
        bool stopped=false;
        try
        {
            batch.End();
            stopped=true;
            recording=null;
            if(current.Count==0 || capturedMenu!=Game1.activeClickableMenu)return;
            int width=target?.Width??viewport.Width,height=target?.Height??viewport.Height;
            if(width<16 || height<16)return;
            var pointer=new V2(Game1.getMouseX(true)*width/(float)Math.Max(1,Game1.uiViewport.Width),
                Game1.getMouseY(true)*height/(float)Math.Max(1,Game1.uiViewport.Height));
            current.RemoveAll(sprite=>Cursor(sprite,pointer));
            int face=Portrait(out var source,out var dest);
            // A portrait is small enough for one lighting sample per screen
            // pixel. Leave the rest of the dialogue, including text, native.
            if(face<0)dest=new Rectangle(0,0,width,height);
            else
            {
                pointer-=new V2(dest.X,dest.Y);
                // Text types in one glyph at a time. Only overlapping
                // draws after the face can change its visible samples.
                current.RemoveRange(0,face);
                face=0;
                current.RemoveAll(s=>{
                    var lo=s.At+V2.Min(s.Right,V2.Zero)+V2.Min(s.Down,V2.Zero);
                    var hi=s.At+V2.Max(s.Right,V2.Zero)+V2.Max(s.Down,V2.Zero);
                    return hi.X<=dest.X || hi.Y<=dest.Y || lo.X>=dest.Right || lo.Y>=dest.Bottom;
                });
            }
            bool resized=field==null || scale==null || portraitField!=(face>=0) ||
                width!=(int)lastSize.X || height!=(int)lastSize.Y ||
                face>=0 && (dest.Width!=field.Width || dest.Height!=field.Height);
            if(resized)
            {
                DisposeTargets();
                portraitField=face>=0;
                field=new(dest.Width,dest.Height,nativePixels:portraitField);
                lastSize=new(width,height);
                scale=new(device,field.Width,field.Height);
                highlight=new(device,field.Width,field.Height);
                scaleColors=new Color[field.Cells.Length];
                highlightColors=new Color[scaleColors.Length];
            }
            var relief=field!;
            var shot=capturedMenu is TitleMenu opening?Shot(opening,height):default;
            bool changed=titleShot!=shot;
            titleShot=shot;
            if(resized || changed || !current.SequenceEqual(previous))
            {
                relief.Clear();
                coins.Clear();
                var title=capturedMenu as TitleMenu;
                var gold=face<0 && Context.IsWorldReady?ItemRegistry.GetData("(O)GoldCoin"):null;
                var goldAtlas=gold?.GetTexture();
                var goldFrame=gold?.GetSourceRect();
                for(int i=0;i<current.Count;i++)
                {
                    var sprite=current[i];
                    if(face>=0)
                    {
                        var clip=sprite.Clip;
                        if(clip!=default)clip=new(clip.Left-dest.X,clip.Top-dest.Y,clip.Right-dest.X,clip.Bottom-dest.Y);
                        var atlas=atlases.GetValue(sprite.Texture,Read);
                        relief.Stamp(new(atlas.Pixels,sprite.Texture.Width,sprite.Texture.Height,
                            sprite.At-new V2(dest.X,dest.Y),sprite.Right,sprite.Down,sprite.Uv,sprite.Span,
                            sprite.Opacity,i==face?MenuLayer.Icon:MenuLayer.Ink,clip),
                            i==face?atlas.Expression(sprite.Texture.Width,source):null);
                        continue;
                    }
                    var layer=Kind(sprite,title,width,height);
                    if(!shot.Allows(layer))continue;
                    var pixels=atlases.GetValue(sprite.Texture,Read).Pixels;
                    var art=sprite.Texture==title?.titleButtonsTexture?MenuArt.TitleButtons:
                        GoldCoin(sprite,goldAtlas,goldFrame)?MenuArt.Gold:MenuArt.None;
                    var draw=new MenuSprite(pixels,sprite.Texture.Width,sprite.Texture.Height,sprite.At,sprite.Right,
                        sprite.Down,sprite.Uv,sprite.Span,sprite.Opacity,layer,sprite.Clip,art);
                    // Later text, panels and tooltips also occlude a coin.
                    foreach(var coin in coins)coin.Over(draw);
                    if(art==MenuArt.Gold && MenuRelief.CurrencyPatch(draw,width,height) is { } patch)
                    {
                        coins.Add(patch);
                        patch.Over(draw);
                        draw=draw with {Layer=MenuLayer.Ink};
                    }
                    relief.Stamp(draw);
                }
            }
            (previous,current)=(current,previous);
            if(!relief.HasSurface)return;
            if(lastVersion!=relief.Version || mode!=lastMode || pointer!=lastPointer ||
                GpuComposite.Active && mode==DisplayMode.Lit && gpuMenu.Settings!=RenderSettings.Current)
                Shade(relief,pointer);
            lastVersion=relief.Version;lastMode=mode;lastPointer=pointer;

            if(shot.UseLens && target!=null && !lensFailed && aperture.Enabled && mode==DisplayMode.Lit && target.Bounds==viewport.Bounds)
            {
                var screen=target;
                if(target.RenderTargetUsage!=RenderTargetUsage.PreserveContents)
                {
                    copy??=new(device,width,height,false,SurfaceFormat.Color,DepthFormat.None,0,
                        RenderTargetUsage.PreserveContents);
                    device.SetRenderTarget(copy);
                    Draw(target,BlendState.Opaque);
                    screen=copy;
                }
                Paint();
                try
                {
                    if(lens==null || !lens.Matches(screen)){lens?.Dispose();lens=new(device,width,height);}
                    float focus=focusDistance.Approach(shot.Focus??relief.Focus(pointer.X,pointer.Y),
                        Game1.currentGameTime.TotalGameTime.TotalSeconds);
                    lens.ApplyMenu(screen,relief,focus,comparison.Strength);
                }
                catch(Exception error)
                {
                    lensFailed=true;
                    lens?.Dispose();
                    lens=null;
                    log.Log($"Menu aperture skipped. The menu light remains active. {error.Message}",LogLevel.Warn);
                }
                if(screen!=target)
                {
                    device.SetRenderTarget(target);
                    Draw(screen,BlendState.Opaque);
                }
            }
            else Paint();
            if(logged.Add(capturedMenu!.GetType()))
                log.Log($"Menu lighting ready for {capturedMenu.GetType().Name} ({previous.Count} sprites, lens target {target!=null}).",LogLevel.Trace);

            void Paint()
            {
                if(mode==DisplayMode.Lit)
                {
                    Draw(scale!,multiply,comparison.Strength);
                    Draw(highlight!,add,comparison.Strength);
                }
                else Draw(highlight!,BlendState.AlphaBlend);
                if(coins.Count>0)DrawCurrency(device,batch,pointer,comparison.Strength);
            }
            void Draw(Texture2D texture,BlendState blend,float weight=1)
            {
                batch.Begin(SpriteSortMode.Deferred,blend,SamplerState.PointClamp);
                try {batch.Draw(texture,dest,Color.White*weight);}
                finally {batch.End();}
            }
        }
        catch(Exception error)
        {
            disabled=true;
            log.Log($"Menu lighting skipped. {error}",LogLevel.Warn);
        }
        finally
        {
            recording=null;
            if(target!=null && device.RenderTargetCount==1)
            {
                device.GetRenderTargets(binding);
                if(binding[0].RenderTarget!=target)device.SetRenderTarget(target);
            }
            device.Viewport=viewport;
            device.ScissorRectangle=scissor;
            if(stopped)
            {
                if(prior.Batch==batch)
                    batch.Begin(prior.Sort,prior.Blend,prior.Sampler,prior.Depth,prior.Raster,prior.Effect,prior.Transform);
                else batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);
            }
        }
    }

    V2 lastSize;
    static Atlas Read(Texture2D texture)
    {
        var data=new uint[texture.Width*texture.Height];
        texture.GetData(data);
        return new(data);
    }

    static bool Cursor(Layer sprite,V2 pointer)=>sprite.Texture==Game1.mouseCursors &&
        sprite.Right.LengthSquared()<=8100 && sprite.Down.LengthSquared()<=8100 &&
        V2.DistanceSquared(pointer,sprite.At)<144 && !CurrencySprite(sprite);

    static bool CurrencySprite(Layer sprite)=>
        sprite.Texture==Game1.mouseCursors && MenuRelief.CurrencyFrame(
            (int)MathF.Round(Math.Min(sprite.Uv.X,sprite.Uv.X+sprite.Span.X)),
            (int)MathF.Round(Math.Min(sprite.Uv.Y,sprite.Uv.Y+sprite.Span.Y)),
            (int)MathF.Round(Math.Abs(sprite.Span.X)),(int)MathF.Round(Math.Abs(sprite.Span.Y)));

    static bool GoldCoin(Layer sprite,Texture2D? itemAtlas,Rectangle? itemFrame)=>
        CurrencySprite(sprite) || sprite.Texture==itemAtlas && itemFrame is Rectangle frame && SourceFrame(sprite,frame);

    static bool SourceFrame(Layer sprite,Rectangle frame)
    {
        var corner=V2.Min(sprite.Uv,sprite.Uv+sprite.Span);
        return V2.DistanceSquared(corner,new(frame.X,frame.Y))<.01f &&
            V2.DistanceSquared(V2.Abs(sprite.Span),new(frame.Width,frame.Height))<.01f;
    }

    static MenuLayer Kind(Layer sprite,TitleMenu? title,int width,int height)
    {
        if(title!=null && IntroLayer(sprite,title) is { } intro)return intro;
        var texture=sprite.Texture;
        var name=texture.Name??"";
        float w=sprite.Right.Length(),h=sprite.Down.Length();
        if(texture==Game1.smallFont?.Texture || texture==Game1.dialogueFont?.Texture ||
            name.Contains("font",StringComparison.OrdinalIgnoreCase))
            return MenuLayer.Ink;
        if(texture==title?.cloudsTexture && MenuRelief.TitleCloudFrame(sprite.Uv.Y,sprite.Span.Y))
            return MenuLayer.Cloud;
        if(w>=width*.75f && h>=height*.35f)return MenuLayer.Backdrop;
        if(name.Contains("title",StringComparison.OrdinalIgnoreCase) && sprite.Span.X>=128 &&
            (sprite.At.Y<height*.52f && sprite.At.X<width*.05f || w>=width*.68f))
            return MenuLayer.Scenery;
        return w<=100 && h<=100?MenuLayer.Icon:MenuLayer.Panel;
    }

    void Shade(MenuRelief relief,V2 pointer)
    {
        float radius=portraitField?Math.Max(relief.Width,relief.Height)*1.35f:Math.Clamp(lastSize.X*.44f,264,880);
        if(mode==DisplayMode.Lit && GpuComposite.Active)
        {
            gpuMenu.Interface(relief,pointer,radius,titleShot.Stage==TitleStage.None?1:titleShot.Visibility);
            if(GameComposite.Draw(log,gpuMenu,scale!,highlight))return;
        }
        for(int y=0,i=0;y<relief.Height;y++)
        for(int x=0;x<relief.Width;x++,i++)
        {
            var sample=relief.Cells[i];
            float visibility=titleShot.Stage==TitleStage.None?1:titleShot.Visibility;
            if(mode==DisplayMode.Lit)
            {
                var offset=pointer-new V2(x+.5f,y+.5f)*relief.Step;
                var (brightness,shine)=MenuRelief.Light(sample,offset,radius);
                brightness=1+(brightness-1)*visibility;
                shine*=visibility;
                scaleColors[i]=new Color(brightness,brightness,brightness);
                highlightColors[i]=new Color(shine,shine*.78f,shine*.52f);
            }
            else if(sample.Ink || sample.Normal==System.Numerics.Vector3.Zero)
                highlightColors[i]=Color.Transparent;
            else
            {
                float value=mode==DisplayMode.Metalness?sample.Material.Metal:sample.Material.Rough;
                highlightColors[i]=mode==DisplayMode.SurfaceNormals
                    ?new Color(.5f+.5f*sample.Normal.X,.5f-.5f*sample.Normal.Y,.5f+.5f*sample.Normal.Z)
                    :new Color(value,value,value);
                highlightColors[i]*=visibility;
            }
        }
        if(mode==DisplayMode.Lit)scale!.SetData(scaleColors);
        highlight!.SetData(highlightColors);
    }

    void DrawCurrency(GraphicsDevice device,SpriteBatch batch,V2 pointer,float strength)
    {
        bool lit=mode==DisplayMode.Lit;
        float radius=Math.Clamp(lastSize.X*.44f,264,880);
        batch.Begin(SpriteSortMode.Deferred,lit?add:BlendState.AlphaBlend,SamplerState.PointClamp);
        try
        {
            for(int k=0;k<coins.Count;k++)
            {
                var coin=coins[k];
                var image=coin.Image;
                if(k>=sparkles.Count)sparkles.Add(new Texture2D(device,128,128));
                for(int i=0;i<image.Cells.Length;i++)
                {
                    var sample=image.Cells[i];
                    if(!sample.Coin || sample.Ink){sparklePixels[i]=Color.Transparent;continue;}
                    if(lit)
                    {
                        var delta=pointer-new V2(coin.X+i%image.Width+.5f,coin.Y+i/image.Width+.5f);
                        float s=MenuRelief.Light(sample,delta,radius).Shine*strength;
                        sparklePixels[i]=new Color(s,s*.78f,s*.52f);
                    }
                    else
                    {
                        float v=mode==DisplayMode.Metalness?sample.Material.Metal:sample.Material.Rough;
                        sparklePixels[i]=mode==DisplayMode.SurfaceNormals
                            ?new Color(.5f+.5f*sample.Normal.X,.5f-.5f*sample.Normal.Y,.5f+.5f*sample.Normal.Z)
                            :new Color(v,v,v);
                    }
                }
                var rect=new Rectangle(0,0,image.Width,image.Height);
                sparkles[k].SetData(0,rect,sparklePixels,0,image.Cells.Length);
                batch.Draw(sparkles[k],new Vector2(coin.X,coin.Y),rect,Color.White);
            }
        }
        finally {batch.End();}
    }

    void DisposeTargets()
    {
        foreach(var t in sparkles)t.Dispose();
        sparkles.Clear();coins.Clear();
        scale?.Dispose();highlight?.Dispose();copy?.Dispose();lens?.Dispose();
        scale=highlight=null;copy=null;lens=null;lastVersion=-1;
    }

    public void Dispose()
    {
        if(recording==this)recording=null;
        DisposeTargets();
        field=null;
        previous.Clear();
        current.Clear();
        lastSize=default;
    }
}
