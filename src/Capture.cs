using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using V2 = System.Numerics.Vector2;

namespace StardewPBR;

// Record the quads of a map screenshot, or just actors during live drawing.
// Alpha coverage distinguishes objects sharing the same palette.
internal sealed partial class Capture
{
    internal readonly record struct Quad(Texture2D Texture, Rectangle Clip, Vector2 Origin,
        Vector2 Right, Vector2 Down, Vector2 Uv, Vector2 Span, Color Tint,NativeProp Prop=NativeProp.None,bool HeldTool=false);
    [ThreadStatic] static List<Quad>? recording;
    [ThreadStatic] static bool backgroundOnly;
    [ThreadStatic] static LiveObjects? detached;
    [ThreadStatic] static ActorPass? actorPass;
    [ThreadStatic] static MemoryStream? output;
    [ThreadStatic] static MapReadback<Color>? tiles;
    [ThreadStatic] static string? filename;
    [ThreadStatic] static MapWindow captureArea;

    // Restrict only our own in-memory capture. Regular player screenshots
    // and other mods keep their original dimensions and map settings.
    static void Crop(ref int __1,ref int __2,ref int __3,ref int __4)
    {
        if(recording==null)return;
        __1=captureArea.X*4; __2=captureArea.Y*4; __3=captureArea.Width*4; __4=captureArea.Height*4;
    }

    public static void Hook(Harmony harmony)
    {
        HookIslandActors(harmony);
        HookCalderaActors(harmony);
        HookCrabPots(harmony);
        // Suppress moving drops before SpriteBatch enqueues them. Filtering
        // later leaves their colour in the static RGB and reflection maps.
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Object),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepPlaced)),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteGroundMarkers)));
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Object),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float),typeof(float)}),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteGroundMarkers)));
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Objects.ColoredObject),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepPlaced)),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteGroundMarkers)));
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Objects.IndoorPot),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepPlaced)));
        var contact=new HarmonyMethod(typeof(Capture),nameof(RouteContacts));
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Objects.Furniture),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepFurniture)),transpiler:contact);
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Object),"DrawShadow",
            new[]{typeof(SpriteBatch),typeof(Vector2),typeof(Color),typeof(float)}),transpiler:contact);
        foreach(var (owner,method) in new[]{(typeof(StardewValley.Object),"drawAsProp"),
            (typeof(StardewValley.Locations.LibraryMuseum),"draw"),(typeof(StardewValley.Buildings.FishPond),"draw")})
            harmony.Patch(AccessTools.Method(owner,method,new[]{typeof(SpriteBatch)}),transpiler:contact);
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Crop),"draw",
            new[]{typeof(SpriteBatch),typeof(Vector2),typeof(Color),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepCrop)));
        harmony.Patch(AccessTools.Method(typeof(Fence),"draw",
            new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepPlaced)),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(GateDraw)));
        foreach(var itemType in new[]{typeof(StardewValley.Object),typeof(StardewValley.Objects.ColoredObject)})
            harmony.Patch(AccessTools.DeclaredMethod(itemType,"drawWhenHeld",new[]{typeof(SpriteBatch),typeof(Vector2),typeof(Farmer)}),
                postfix:new HarmonyMethod(typeof(Capture),nameof(ObserveCarried)));
        harmony.Patch(AccessTools.Method(typeof(GameLocation),"drawDebris",new[]{typeof(SpriteBatch)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepDebris)),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RoutePickupShadows)));
        harmony.Patch(AccessTools.Method(typeof(TemporaryAnimatedSprite),"draw",
            new[]{typeof(SpriteBatch),typeof(bool),typeof(int),typeof(int),typeof(float)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(ObserveIntake)));
        harmony.Patch(AccessTools.Method(typeof(Farmer),"showItemIntake",new[]{typeof(Farmer)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(BeforeIntake)),
            postfix:new HarmonyMethod(typeof(Capture),nameof(AfterIntake)));
        harmony.Patch(AccessTools.Method(typeof(Game1),"GetScreenshotRegion"),
            postfix:new HarmonyMethod(typeof(Capture),nameof(Crop)));
        var type=typeof(SpriteBatch).Assembly.GetType("Microsoft.Xna.Framework.Graphics.SpriteBatcher",true);
        harmony.Patch(AccessTools.Method(type,"FlushVertexArray"),
            prefix:new HarmonyMethod(typeof(Capture),nameof(Record)),
            postfix:new HarmonyMethod(typeof(Capture),nameof(RestoreBinding)));
        harmony.Patch(AccessTools.Method(typeof(BuildingPainter),"Apply"),
            postfix:new HarmonyMethod(typeof(ShadowTextures),nameof(ShadowTextures.Painted)));
        harmony.Patch(AccessTools.Method(typeof(Farmer),"DrawShadow",new[]{typeof(SpriteBatch)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepShadow)));
        foreach(var building in new[]{typeof(StardewValley.Buildings.Building),typeof(StardewValley.Buildings.GreenhouseBuilding)})
        {
            // Greenhouse.drawBackground calls its own override even when DrawShadow is false.
            var shadow=AccessTools.DeclaredMethod(building,"drawShadow",new[]{typeof(SpriteBatch),typeof(int),typeof(int)});
            if(shadow is { IsStatic:false })
                harmony.Patch(shadow,prefix:new HarmonyMethod(typeof(Capture),nameof(KeepBuildingShadow)));
        }
        foreach(var actorType in new[]{typeof(Farmer),typeof(FarmAnimal)})
            harmony.Patch(AccessTools.Method(actorType,"draw",new[]{typeof(SpriteBatch)}),
                prefix:new HarmonyMethod(typeof(Capture),nameof(KeepActor)));
        var train=AccessTools.Method(typeof(StardewValley.BellsAndWhistles.Train),"draw",
            new[]{typeof(SpriteBatch),typeof(GameLocation)});
        if(train!=null)harmony.Patch(train,prefix:new HarmonyMethod(typeof(Capture),nameof(KeepActor)));
        HookHeldTools(harmony);
        harmony.Patch(AccessTools.Method(typeof(StardewValley.TerrainFeatures.Bush),"draw",new[]{typeof(SpriteBatch)}),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteBushShadows)));
        harmony.Patch(AccessTools.Method(typeof(StardewValley.TerrainFeatures.Tree),"draw",new[]{typeof(SpriteBatch)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepTree)),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteTreeShadows)));
        harmony.Patch(AccessTools.Method(typeof(Game1),"drawWeather",new[]{typeof(GameTime),typeof(RenderTarget2D)}),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteWeather)));
        harmony.Patch(AccessTools.Method(typeof(WeatherDebris),"draw",new[]{typeof(SpriteBatch)}),
            prefix:new HarmonyMethod(typeof(Capture),nameof(KeepTransient)));
        harmony.Patch(AccessTools.Method(typeof(Game1),"takeMapScreenshot",
            new[]{typeof(GameLocation),typeof(float),typeof(string),typeof(Action)}),
            transpiler:new HarmonyMethod(typeof(Capture),nameof(RouteScreenshot)));
    }

    // Limit the hook to Tree.draw. Both leafy and bare trees use the
    // cursor atlas, which also contains unrelated world art and UI.
    static IEnumerable<CodeInstruction> RouteTreeShadows(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(TreeLayer));

    static IEnumerable<CodeInstruction> RouteBushShadows(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(BushLayer));

    static void BushLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,
        Color tint,float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        // Both stock Bush.draw shadow branches use this depth. The
        // foliage atlas itself belongs to the raised volume.
        if(depth==.000001f && FilterShadows &&
            texture!=StardewValley.TerrainFeatures.Bush.texture.Value)return;
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    // The weather pass also opens/closes its batch and dispatches mod
    // hooks. Exclude just its rain and snow quads during our private draw.
    static IEnumerable<CodeInstruction> RouteWeather(IEnumerable<CodeInstruction> instructions)=>
        RouteLayers(instructions,nameof(WeatherLayer));

    static void WeatherLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,
        Color tint,float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        if(recording==null && !ReviewWeather.ClearPreview)
            batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    static IEnumerable<CodeInstruction> RouteLayers(IEnumerable<CodeInstruction> instructions,string method)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),"Draw",new[]{typeof(Texture2D),typeof(Vector2),
            typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),typeof(SpriteEffects),typeof(float)});
        var route=AccessTools.Method(typeof(Capture),method);
        foreach(var op in instructions)
        {
            if(op.opcode==OpCodes.Callvirt && Equals(op.operand,draw))
            {
                op.opcode=OpCodes.Call;
                op.operand=route;
            }
            yield return op;
        }
    }

    static void TreeLayer(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,
        Color tint,float angle,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        // Tree.draw uses a separate 8x8 quad for each falling leaf.
        if(recording!=null && source is {Width:8,Height:8,X:16 or 24,Y:>=112})return;
        if(FilterShadows &&
           (texture==Game1.mouseCursors && source==new Rectangle(663,1011,41,30) ||
            texture==Game1.mouseCursors_1_6 && source==new Rectangle(469,298,42,31)))return;
        batch.Draw(texture,position,source,tint,angle,origin,scale,effects,depth);
    }

    // 1.6.15 writes the encoded image straight to a newly opened stream.
    // Divert only our own request into memory. Preserve the normal screenshot
    // path and fail closed if the game's call site changes.
    static IEnumerable<CodeInstruction> RouteScreenshot(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
    {
        var code=instructions.ToList();
        var ctor=typeof(FileStream).GetConstructor(new[]{typeof(string),typeof(FileMode)});
        int i=code.FindIndex(c=>c.opcode==OpCodes.Newobj && Equals(c.operand,ctor));
        if(i<0 || i+1>=code.Count || code[i+1].operand is not MethodInfo target ||
            target.Name!="SaveTo" || target.GetParameters().Length!=1 ||
            target.GetParameters()[0].ParameterType!=typeof(Stream))
            throw new NotSupportedException("Unsupported map screenshot implementation.");
        code[i].opcode=OpCodes.Call;
        code[i].operand=AccessTools.Method(typeof(Capture),nameof(OpenStream));
        RouteTiles(code,i,generator);
        return code;
    }

    // Tap the managed colour array Stardew reads from each render target.
    // If this game build's method layout changes, keep the PNG stream
    // above. All code paths still run the game's graphics cleanup.
    static void RouteTiles(List<CodeInstruction> code,int stream,ILGenerator generator)
    {
        static bool Local(CodeInstruction c)=>c.opcode==OpCodes.Ldloc || c.opcode==OpCodes.Ldloc_S ||
            c.opcode==OpCodes.Ldloc_0 || c.opcode==OpCodes.Ldloc_1 || c.opcode==OpCodes.Ldloc_2 || c.opcode==OpCodes.Ldloc_3;
        static CodeInstruction Copy(CodeInstruction c)=>new(c.opcode,c.operand);
        int read=code.FindIndex(c=>c.operand is MethodInfo m && m.Name=="GetData" &&
            m.DeclaringType==typeof(Texture2D) && m.IsGenericMethod && m.GetGenericArguments()[0]==typeof(Color)
            && m.GetParameters().Length==1);
        int save=stream-7;
        if(read<1 || read+2>=save || stream+3>=code.Count ||
            !Local(code[read-1]) || !Local(code[read+1]) ||
            !Equals(code[read+2].operand,typeof(Rectangle).GetField(nameof(Rectangle.Width))) ||
            !Local(code[save]) || !Local(code[stream-2]) || !Local(code[stream+2]) ||
            code[save].opcode!=code[stream+2].opcode || !Equals(code[save].operand,code[stream+2].operand) ||
            code[save+1].operand is not MethodInfo {Name:"Snapshot",DeclaringType.FullName:"SkiaSharp.SKSurface"} ||
            code[stream-3].operand is not MethodInfo {Name:"Encode",DeclaringType.FullName:"SkiaSharp.SKImage"} ||
            code[stream+1].operand is not MethodInfo {Name:"SaveTo",DeclaringType.FullName:"SkiaSharp.SKData"} ||
            code[stream+3].operand is not MethodInfo {Name:"Dispose"} ||
            code[save].labels.Count!=0 || code[save].blocks.Count!=0)return;
        var cleanup=generator.DefineLabel();
        code[stream+2].labels.Add(cleanup);
        code.InsertRange(save,new[]{
            Copy(code[stream-2]),
            new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Capture),nameof(HaveTiles))),
            new CodeInstruction(OpCodes.Brtrue,cleanup)
        });
        code.InsertRange(read+1,new[]{
            new CodeInstruction(OpCodes.Ldarg_3),
            Copy(code[read-1]),Copy(code[read+1]),
            new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Capture),nameof(CopyTile)))
        });
    }

    static void CopyTile(string name,Color[] data,Rectangle bounds)
    {
        if(output==null || name+".png"!=filename)return;
        tiles??=new MapReadback<Color>(captureArea.Width,captureArea.Height);
        // The screenshot writer always emits opaque pixels, including
        // transparent padding outside an interior. Keep that convention
        // without altering the buffer owned by the game's drawing code.
        tiles.Copy(bounds.X,bounds.Y,bounds.Width,bounds.Height,data);
        if(tiles.Complete)
        {
            var pixels=tiles.Pixels;
            for(int i=0;i<pixels.Length;i++)pixels[i].A=255;
        }
    }

    static bool HaveTiles(string path)=>output!=null && tiles?.Complete==true &&
        Path.GetFileName(path)==filename;

    static Stream OpenStream(string path,FileMode mode) =>
        output!=null && Path.GetFileName(path)==filename ? output : new FileStream(path,mode);

    // Only suppress the vanilla farmer oval during our own capture and
    // world pass. F8 off, other locations, and normal screenshots keep it.
    static bool FilterShadows=>NativeShadowInk.Active(recording!=null,actorPass!=null,
        actorPass?.Mode??DisplayMode.Original,Game1.game1?.takingMapScreenshot==true);
    static bool KeepShadow()=>!FilterShadows || recording==null && actorPass?.HasFarmer!=true;
    // The native contact shadow is baked into the sprites drawn before
    // lighting. Suppress it where a completed building has a PBR caster.
    static bool KeepBuildingShadow(StardewValley.Buildings.Building __instance) =>
        !FilterShadows ||
        __instance.daysOfConstructionLeft.Value>0 ||
        !Designs.HasBuildingProxy(__instance.buildingType.Value);

    // The normal game still draws every object. Only our background
    // capture omits the entries already represented in the live layer.
    static bool KeepPlaced(int __1,int __2)=>
        !backgroundOnly || detached?.Owns(new Vector2(__1,__2))!=true;
    static bool KeepFurniture(StardewValley.Objects.Furniture __instance)=>
        !backgroundOnly || detached?.Furniture.Owns(__instance)!=true;
    static bool KeepCrop(StardewValley.Crop __instance,Vector2 __1)=>
        !backgroundOnly || detached?.Crops.Owns(__1,__instance)!=true;
    static bool KeepActor()=>!backgroundOnly;
    static bool KeepTransient()=>recording==null;
    static void ObserveCarried(StardewValley.Object __instance,Vector2 __1,Farmer __2)
    {
        if(recording!=null || actorPass==null || __2!=Game1.player)return;
        // ColoredObject can call the base draw. Keep one pose for the
        // composed item and never treat a toolbar or inventory icon as held.
        actorPass.Carried(__instance,__1+new Vector2(Game1.viewport.X,Game1.viewport.Y));
    }
    static bool KeepDebris(GameLocation __instance)
    {
        if(recording!=null)return false;
        actorPass?.ObserveDrops(__instance);
        return true;
    }

    static bool IsFarmer(string name)=>name.StartsWith("@FarmerRenderer",StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Characters/Farmer/",StringComparison.OrdinalIgnoreCase)
        || name.StartsWith(@"Characters\Farmer\",StringComparison.OrdinalIgnoreCase);
    static bool IsAnimal(string name)=>name.Equals("TileSheets/critters",StringComparison.OrdinalIgnoreCase)
        || name.Equals(@"TileSheets\critters",StringComparison.OrdinalIgnoreCase)
        || CritterArt.ParrotAtlas(name)
        || name.StartsWith("Animals/",StringComparison.OrdinalIgnoreCase)
        || name.StartsWith(@"Animals\",StringComparison.OrdinalIgnoreCase)
        || (!IsFarmer(name) && (name.StartsWith("Characters/",StringComparison.OrdinalIgnoreCase)
                              || name.StartsWith(@"Characters\",StringComparison.OrdinalIgnoreCase)));
    static bool MillAtlas(string name)=>name.Equals("Buildings/Mill",StringComparison.OrdinalIgnoreCase) ||
        name.Equals(@"Buildings\Mill",StringComparison.OrdinalIgnoreCase);

    static void RestoreBinding(Texture2D? __state)
    {
        if(__state!=null)__state.GraphicsDevice.Textures[0]=__state;
    }

    static void Record(int __0,int __1,ref Texture __3,VertexPositionColorTexture[] ____vertexArray,out Texture2D? __state)
    {
        __state=null;
        if(__3 is Texture2D menuTexture)
            MenuLighting.Record(menuTexture,__0,__1,____vertexArray);
        if((recording==null&&actorPass==null) || __3 is not Texture2D tex || tex is RenderTarget2D)return;
        // MonoGame has already bound slot zero for ordinary batches.
        // Effect passes bind the texture argument again. Change both for
        // this flush only, retaining tex as the registry/coverage key.
        if(__1>__0 && FilterShadows && ShadowTextures.Filtered(tex) is { } clean)
        {
            __state=tex;
            __3=clean;
            tex.GraphicsDevice.Textures[0]=clean;
        }
        // Weather and fades draw solid tint quads across screenshot chunks.
        // These have no world depth and must never replace the surface below.
        if(recording!=null && (tex==Game1.rainTexture || tex==Game1.fadeToBlackRect ||
            tex==Game1.staminaRect || (tex.Width==1 && tex.Height==1)))return;
        var list=recording;
        bool railway=false,mill=false,shipping=false;
        if(list==null)
        {
            actorPass!.Objects?.ObserveEmitters(tex,____vertexArray,__0,__1);
            actorPass.Contacts?.Observe(tex,____vertexArray,__0,__1,actorPass.Area);
            var name=tex.Name??"";
            railway=actorPass.TrackTrain && TrainCapture.Atlas(name);
            mill=MillAtlas(name);
            shipping=ShippingLidAtlas(name);
            if(!railway && !mill && !shipping && !IsFarmer(name) && !IsAnimal(name) && !actorPass.HasIslandActor(tex))return;
            list=actorPass.Quads;
        }
        var v=Game1.viewport;
        var offset=recording==null?actorPass!.Area:captureArea;
        var clip=recording==null?default:new Rectangle(v.X/4-offset.X,v.Y/4-offset.Y,v.Width/4,v.Height/4);
        var size=new Vector2(tex.Width,tex.Height);
        bool townCursors=recording!=null && tex==Game1.mouseCursors && Game1.currentLocation?.Name=="Town";
        for(int i=__0;i+3<__1;i+=4)
        {
            var a=____vertexArray[i]; var b=____vertexArray[i+1]; var d=____vertexArray[i+2];
            if(a.Color.A<70 || !float.IsFinite(a.Position.X) || !float.IsFinite(a.Position.Y))continue;
            var r=b.Position-a.Position; var s=d.Position-a.Position;
            // Several animal batches include every animal on the map.
            // Preserve a shadow-length margin beyond the visible viewport.
            if(recording==null && (a.Position.X < -640 || a.Position.Y < -640 ||
                a.Position.X>v.Width+640 || a.Position.Y>v.Height+640))continue;
            Vector2 uv=a.TextureCoordinate*size;
            Vector2 span=new Vector2(b.TextureCoordinate.X-a.TextureCoordinate.X,d.TextureCoordinate.Y-a.TextureCoordinate.Y)*size;
            if(railway && !TrainCapture.Source(uv,span) ||
                mill && !Builder.MillSail(uv.X,uv.Y,span.X,span.Y) ||
                shipping && (ShippingLid.Phase(uv.X,uv.Y,span.X,span.Y)<0 ||
                    Math.Abs(r.X/4-ShippingLid.FrameWidth)>.02f || Math.Abs(s.Y/4-ShippingLid.FrameHeight)>.02f))continue;
            var worldPosition=new Vector2(v.X+a.Position.X,v.Y+a.Position.Y)/4;
            // The native bobbing quest prompt is drawn into the game
            // image but the bulletin board owns the world surface here.
            if(townCursors && TownStreet.QuestIndicator(worldPosition.X,worldPosition.Y,uv.X,uv.Y,
                span.X,span.Y,r.X/4,s.Y/4))continue;
            list.Add(new(tex,clip,worldPosition-new Vector2(offset.X,offset.Y),
                new Vector2(r.X,r.Y)/4,new Vector2(s.X,s.Y)/4,uv,span,a.Color));
        }
    }

    // Record the batches the game already chose for this animation frame,
    // including flipped UVs, body layers, hats and animation offsets.
    internal sealed partial class ActorPass
    {
        internal readonly List<Quad> Quads=new();
        readonly List<Quad> last=new();
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Texture2D,Color[]> cache=new();
        Cutout[] result=Array.Empty<Cutout>();
        readonly TrainCapture railway=new();
        readonly PickupDrops drops=new();
        GameLocation? dropLocation;
        internal void Carried(StardewValley.Object item,Vector2 position)=>drops.Carried=(item,position);
        internal void IntakeItem(StardewValley.Object item,Vector2 position)=>drops.Intake=(item,position);
        internal void ObserveDrops(GameLocation location)
        {
            if(location==Game1.currentLocation)dropLocation=location;
        }
        internal bool TrackTrain {get;private set;}
        internal bool HasFarmer {get;private set;}
        internal MapWindow Area;
        internal LiveObjects? Objects;
        internal void Reload(SceneArt batch)
        {
            Contacts=null;
            drops.Reload(batch);
            // Asset edits can replace pixels in the same Texture2D. In that
            // case identical draw commands still need a fresh silhouette.
            foreach(var (texture,_) in cache)
            {
                if(!batch.Contains(texture.Name))continue;
                cache.Remove(texture);
                nativeProps.Remove(texture);
                if(ShippingLidAtlas(texture.Name??""))shippingLids.Clear();
                last.Clear();
                lastFoot=int.MinValue;
            }
        }
        internal DisplayMode Mode {get;private set;}
        internal OriginalContacts? Contacts {get;private set;}
        internal void Begin(LiveObjects? objects,DisplayMode mode,bool originalPreview)
        {
            if(originalPreview)(Contacts??=new()).Begin();
            else Contacts=null;
            Mode=originalPreview?DisplayMode.Original:mode;
            Objects=objects;
            objects?.BeginDraws();
            dropLocation=null;
            drops.Carried=drops.Intake=null;
            Fruit=null;
            Quads.Clear();
            islandAnchors.Clear();
            calderaAnchors.Clear();
            TrackTrain=Game1.currentLocation is StardewValley.Locations.Railroad rail && rail.train.Value!=null;
            actorPass=this;
        }
        internal void End()
        {
            if(actorPass==this)actorPass=null;
            Objects=null;
        }
        static Color[] Alpha(Texture2D tex)
        {
            if(tex.Format!=SurfaceFormat.Color || (long)tex.Width*tex.Height>16777216)return Array.Empty<Color>();
            return ShadowTextures.Pixels(tex);
        }

        // Trim transparent padding to the actual feet. Single-player farmer
        // layers share one sheet. Each animal body has its own ground line.
        readonly List<(int X,int Y,uint Color)> points=new();
        readonly List<Cutout> sheets=new();
        void AddPixels(Quad q,int phaseX=0,int phaseY=0)
        {
            var tex=q.Texture;
            if(tex.IsDisposed)return;
            Color[] mask=cache.GetValue(tex,Alpha);
            if(mask.Length==0)return;
            // Sample texel centers even when the quad is exactly half a
            // texel off-grid. Sampling an edge picks the adjacent column
            // on mirrored layers. PixelPatch restores the precise position.
            var a=q.Origin-new Vector2(phaseX,phaseY)/4; var r=q.Right;var d=q.Down;
            float det=r.X*d.Y-r.Y*d.X;
            if(Math.Abs(det)<.001f)return;
            var lo=a+Vector2.Min(Vector2.Zero,r)+Vector2.Min(Vector2.Zero,d);
            var hi=a+Vector2.Max(Vector2.Zero,r)+Vector2.Max(Vector2.Zero,d);
            if(hi.X-lo.X>128||hi.Y-lo.Y>128)return;
            for(int y=(int)MathF.Floor(lo.Y);y<hi.Y;y++)
            for(int x=(int)MathF.Floor(lo.X);x<hi.X;x++)
            {
                float dx=x+.5f-a.X,dy=y+.5f-a.Y;
                float u=(dx*d.Y-dy*d.X)/det,v=(dy*r.X-dx*r.Y)/det;
                if(u<0||u>=1||v<0||v>=1)continue;
                int px=(int)(q.Uv.X+u*q.Span.X),py=(int)(q.Uv.Y+v*q.Span.Y);
                if((uint)px<tex.Width && (uint)py<tex.Height && mask[py*tex.Width+px].A>=128)
                {
                    var c=mask[py*tex.Width+px];var t=q.Tint;
                    points.Add((x,y,new Color(c.R*t.R/255,c.G*t.G/255,c.B*t.B/255).PackedValue));
                }
            }
        }
        // Texture identity and proximity distinguish two actors sharing a
        // sprite sheet. The position stays on the ground as a sprite jumps.
        readonly record struct Anchor(Texture2D Texture,int X,int Y,int DrawY,bool Swimming=false,
            ActorProfile Profile=ActorProfile.Default,bool Slime=false);
        readonly List<Anchor> anchors=new(), priorAnchors=new();
        readonly record struct SerpentPart(Texture2D Texture,SerpentArt.Pose Pose);
        readonly List<SerpentPart> serpentAnchors=new(),priorSerpentAnchors=new();
        readonly List<(Texture2D? Texture,CritterArt.Pose Pose)> critterPoses=new(),priorCritters=new();
        void ReadAnchors()
        {
            anchors.Clear();
            serpentAnchors.Clear();
            critterPoses.Clear();
            var location=Game1.currentLocation;
            void Add(Character c)
            {
                if(c.Sprite?.Texture is not Texture2D texture)return;
                var bounds=c.GetBoundingBox();
                int y=bounds.Bottom/4-Area.Y;
                if(c is StardewValley.Monsters.Serpent serpent && SerpentArt.Stock(texture.Name))
                {
                    serpentAnchors.Add(new(texture,SerpentArt.At(c.Position.X,c.Position.Y,Area.X,Area.Y)));
                    foreach(var segment in serpent.segments)
                        serpentAnchors.Add(new(texture,SerpentArt.At(segment.X,segment.Y,Area.X,Area.Y)));
                }
                var profile=c switch
                {
                    FarmAnimal animal when animal.type.Value.EndsWith("Cow",StringComparison.OrdinalIgnoreCase) => ActorProfile.Cattle,
                    StardewValley.Monsters.GreenSlime or StardewValley.Monsters.BigSlime or
                        StardewValley.Monsters.DustSpirit => ActorProfile.Rounded,
                    StardewValley.Monsters.RockCrab or StardewValley.Monsters.RockGolem => ActorProfile.Armored,
                    StardewValley.Monsters.Bat or StardewValley.Monsters.Bug or StardewValley.Monsters.Fly => ActorProfile.Winged,
                    _ => ActorProfile.Default
                };
                anchors.Add(new(texture,bounds.Center.X/4-Area.X,y,y+c.yJumpOffset/4,Profile:profile,
                    Slime:c is StardewValley.Monsters.GreenSlime or StardewValley.Monsters.BigSlime));
            }
            // The actors of a scripted scene may be temporary copies
            // absent from the ordinary location character collection.
            if(Game1.CurrentEvent?.actors is { } actors)
                foreach(var actor in actors)Add(actor);
            foreach(var npc in location.characters)Add(npc);
            foreach(var animal in location.animals.Values)Add(animal);
            anchors.AddRange(calderaAnchors);
            if(Game1.player.mount is { } mount)Add(mount);
            if(location.critters!=null)
                foreach(var c in location.critters)
                {
                    if(c is StardewValley.BellsAndWhistles.OverheadParrot parrot)
                    {
                        var frame=parrot.sourceRect;
                        var offset=new Vector2(Area.X,Area.Y);
                        var draw=parrot.GetDrawPosition()/4-offset;
                        var shadow=parrot.GetShadowPosition()/4-offset;
                        if(float.IsFinite(draw.X+draw.Y+shadow.X+shadow.Y))
                            critterPoses.Add((null,CritterArt.Parrot(new(frame.X,frame.Y,frame.Width,frame.Height),
                                new(draw.X,draw.Y),new(shadow.X,shadow.Y))));
                        continue;
                    }
                    if(c.sprite?.Texture is not Texture2D tex || calderaAnchors.Count>0 &&
                        c is StardewValley.BellsAndWhistles.CalderaMonkey)continue;
                    int x=(int)c.position.X/4-Area.X,y=(int)c.position.Y/4-Area.Y+8;
                    anchors.Add(new(tex,x,y,y+(int)(c.yOffset+c.yJumpOffset)/4));
                    var body=c switch
                    {
                        StardewValley.BellsAndWhistles.Butterfly=>CritterArt.Body.Butterfly,
                        StardewValley.BellsAndWhistles.Squirrel=>CritterArt.Body.Squirrel,
                        StardewValley.BellsAndWhistles.Frog=>CritterArt.Body.Frog,
                        StardewValley.BellsAndWhistles.CrabCritter=>CritterArt.Body.Crab,
                        StardewValley.BellsAndWhistles.Rabbit or StardewValley.BellsAndWhistles.Opossum=>CritterArt.Body.Mammal,
                        StardewValley.BellsAndWhistles.Birdie or StardewValley.BellsAndWhistles.Crow or
                        StardewValley.BellsAndWhistles.Seagull or StardewValley.BellsAndWhistles.Owl=>CritterArt.Body.Bird,
                        _=>(CritterArt.Body?)null
                    };
                    if(body is not { } type || !float.IsFinite(c.position.X+c.position.Y+c.yOffset+c.yJumpOffset))continue;
                    var rect=c.sprite.SourceRect;
                    var position=c.position/4-new Vector2(Area.X,Area.Y);
                    var frameRect=new CritterArt.Frame(rect.X,rect.Y,rect.Width,rect.Height);
                    var local=new System.Numerics.Vector2(position.X,position.Y);
                    float drawOffset=(c.yOffset+c.yJumpOffset)/4;
                    critterPoses.Add((tex,CritterArt.At(type,frameRect,local,drawOffset)));
                    if(type==CritterArt.Body.Squirrel && c.flip)
                        critterPoses.Add((tex,CritterArt.At(CritterArt.Body.SquirrelClimb,frameRect,local,drawOffset)));
                }
        }

        CritterArt.Pose? FindCritter(Quad q)
        {
            if(critterPoses.Count==0 || !CritterArt.AtlasFrame(new(q.Uv.X,q.Uv.Y),new(q.Span.X,q.Span.Y),out var art))
                return null;
            var center=q.Origin+(q.Right+q.Down)*.5f;
            float best=float.PositiveInfinity;
            CritterArt.Pose? found=null;
            foreach(var (texture,pose) in critterPoses)
            {
                if(texture==null?!CritterArt.ParrotAtlas(q.Texture.Name):texture!=q.Texture)continue;
                float score=CritterArt.Match(pose,art,new(center.X,center.Y));
                if(score>=best)continue;
                best=score;
                found=pose;
            }
            return found;
        }

        void FinishSheet(Texture2D? body=null,int phaseX=0,int phaseY=0,IslandPose? island=null,
            SerpentArt.Pose? serpent=null,CritterArt.Pose? critter=null,Vector2? millHub=null,bool heldTool=false,bool impact=false,Color? bodyTint=null)
        {
            if(points.Count==0)return;
            int l=int.MaxValue,t=int.MaxValue,r=int.MinValue,b=int.MinValue;
            foreach(var p in points)
            {
                l=Math.Min(l,p.X);r=Math.Max(r,p.X);
                t=Math.Min(t,p.Y);b=Math.Max(b,p.Y);
            }
            if(r-l<128 && b-t<128)
            {
                var bounds=body==null?(Game1.player.mount?.GetBoundingBox()??Game1.player.GetBoundingBox()):default;
                var root=(X:bounds.Center.X/4-Area.X,Y:bounds.Bottom/4-Area.Y);
                var sheet=new Cutout(l+(r-l+1)/2,b+1,r-l+1,b-t+1,dx:phaseX,dy:phaseY)
                    {SupportAnchor=heldTool?root:null,ReviewAsset=body?.Name};
                bool swimming=false;
                var profile=ActorProfile.Default;
                // Reuse the standing anchor across the walk cycle, even
                // when the last opaque texel rises with the boot.
                if(millHub is { } hub)
                {
                    sheet.AnchorX=(int)MathF.Round(hub.X);
                    sheet.AnchorY=Builder.MillPlane(hub.Y);
                }
                else if(serpent is SerpentArt.Pose flight)
                {
                    sheet.AnchorX=(int)MathF.Round(flight.Foot.X);
                    sheet.AnchorY=Math.Max(sheet.Y,(int)MathF.Round(flight.Foot.Y));
                    profile=ActorProfile.Serpent;
                }
                else if(island is IslandPose pose)
                {
                    sheet.AnchorX=pose.X;
                    sheet.AnchorY=pose.ClipAtFoot?Math.Max(pose.Y,sheet.Y):pose.Y;
                }
                else if(critter is { } wildlife)
                {
                    sheet.AnchorX=wildlife.FootX;
                    sheet.AnchorY=Math.Max(wildlife.FootY,sheet.Y);
                    profile=wildlife.Profile;
                }
                else if(body==null)
                {
                    sheet.IsFarmer=!heldTool;
                    sheet.IsHeldTool=heldTool;
                    sheet.AnchorX=root.X;
                    if(heldTool)
                    {
                        profile=impact?ActorProfile.Impact:lastTool.Can?ActorProfile.WateringCan:ActorProfile.Default;
                        sheet.AnchorY=ActorVolume.ToolPlane(root.Y,sheet.Y,lastTool.Facing,profile);
                    }
                    else if(Math.Abs(root.Y-sheet.Y)<=64)sheet.AnchorY=Math.Max(root.Y,sheet.Y);
                }
                else
                {
                    int best=25*25;
                    foreach(var a in anchors)
                    {
                        if(a.Texture!=body)continue;
                        int dx=sheet.X-a.X,dy=sheet.Y-a.DrawY;
                        if(Math.Abs(dx)>24 || Math.Abs(dy)>24 || dx*dx+dy*dy>=best)continue;
                        best=dx*dx+dy*dy;
                        sheet.AnchorX=a.X;
                        sheet.AnchorY=a.Y;
                        if(a.Profile==ActorProfile.Cattle)sheet.SeatHooves(a.Y-a.DrawY);
                        swimming=a.Swimming;
                        profile=a.Profile;
                        sheet.ShadowTransmission=a.Slime && bodyTint is { } tint
                            ?SlimeLight.Transmission(tint.R,tint.G,tint.B):default;
                    }
                }
                foreach(var p in points)sheet.Paint(p.X,p.Y,p.Color);
                string name=body?.Name??"";
                float thickness=heldTool?.15f:swimming?.32f:name.StartsWith("Animals",StringComparison.OrdinalIgnoreCase)?.28f:.18f;
                if(!millHub.HasValue)sheet.Volume=ActorVolume.FromSprite(sheet,thickness,profile);
                sheets.Add(sheet);
            }
            points.Clear();
        }
        const float UvInset=.01f;
        readonly List<int> slimeBodies=new();
        readonly Dictionary<int,(int Face,int Antenna)> slimeParts=new();
        readonly HashSet<int> attachedSlimeParts=new();

        // SpriteBatch can interleave two slimes or another actor at the
        // same depth. Pair only stock atlas layers with a nearby body of
        // the same size. Unmatched or custom draws keep their own cutout.
        void ReadSlimeParts()
        {
            slimeBodies.Clear();
            slimeParts.Clear();
            attachedSlimeParts.Clear();
            for(int i=0;i<Quads.Count;i++)
            {
                var part=Quads[i];
                if(part.Texture.Name?.Replace((char)92,'/').Equals("Characters/Monsters/Green Slime",
                    StringComparison.OrdinalIgnoreCase)!=true)continue;
                if(part.Uv.Y is >=0 and <UvInset)
                {
                    slimeBodies.Add(i);
                    continue;
                }

                bool face=part.Uv.Y is >=120 and <120+UvInset;
                bool antenna=part.Uv.Y is >=168 and <168+UvInset or >=192 and <192+UvInset;
                if(!face && !antenna)continue;
                int best=-1;
                float distance=33;
                for(int j=slimeBodies.Count-1;j>=0;j--)
                {
                    int id=slimeBodies[j];
                    var body=Quads[id];
                    var delta=body.Origin-part.Origin;
                    if(body.Texture!=part.Texture || body.Right!=part.Right || body.Down!=part.Down ||
                        (antenna && body.Tint!=part.Tint) || Math.Abs(delta.X)>4 || Math.Abs(delta.Y)>4 ||
                        delta.LengthSquared()>=distance ||
                        slimeParts.TryGetValue(id,out var existing) && (face?existing.Face:existing.Antenna)>=0)continue;
                    best=id;
                    distance=delta.LengthSquared();
                }
                if(best<0)continue;
                var layers=slimeParts.TryGetValue(best,out var prior)?prior:(Face:-1,Antenna:-1);
                slimeParts[best]=face?(i,layers.Antenna):(layers.Face,i);
                attachedSlimeParts.Add(i);
            }
        }

        readonly Dictionary<int,SerpentArt.Pose> serpentParts=new();
        readonly List<int> looseSerpentEffects=new();
        readonly HashSet<int> attachedSerpentEffects=new();
        readonly Dictionary<int,int> serpentEffects=new();

        void ReadSerpentParts()
        {
            serpentParts.Clear();looseSerpentEffects.Clear();
            attachedSerpentEffects.Clear();serpentEffects.Clear();
            if(serpentAnchors.Count==0)return;

            for(int i=0;i<Quads.Count;i++)
            {
                var q=Quads[i];
                var uv=Vector2.Min(q.Uv,q.Uv+q.Span);
                if(!SerpentArt.Stock(q.Texture.Name) ||
                    !SerpentArt.Part(uv.X,uv.Y,q.Span.X,q.Span.Y))continue;
                if(SerpentArt.Accessory(q.Texture.Name,uv.X,uv.Y))
                {
                    looseSerpentEffects.Add(i);
                    continue;
                }
                var center=q.Origin+(q.Right+q.Down)*.5f;
                var point=new V2(center.X,center.Y);
                foreach(var anchor in serpentAnchors)
                {
                    if(anchor.Texture!=q.Texture || !anchor.Pose.Matches(point))continue;
                    serpentParts.Add(i,anchor.Pose);
                    break;
                }
            }

            // A Royal Serpent paints a small highlight over its base
            // sprite. It may arrive between either neighboring link's
            // draw calls, so use the same native position, not call order.
            foreach(int id in looseSerpentEffects)
            {
                var q=Quads[id];
                var center=q.Origin+(q.Right+q.Down)*.5f;
                var point=new V2(center.X,center.Y);
                foreach(var (part,pose) in serpentParts)
                {
                    if(Quads[part].Texture!=q.Texture || !pose.Matches(point))continue;
                    attachedSerpentEffects.Add(id);
                    serpentEffects[part]=id;
                    break;
                }
            }
        }

        int lastFoot;
        internal Cutout[] Collect()
        {
            ReadAnchors();
            // The native draw has finished and the world batch has
            // flushed. No atlas reads run inside the game's draw hook.
            drops.Read(dropLocation,Area);
            int foot=(Game1.player.mount?.GetBoundingBox()??Game1.player.GetBoundingBox()).Bottom;
            var tool=ReadTool();
            if(tool==lastTool && Quads.SequenceEqual(last) && foot==lastFoot && anchors.SequenceEqual(priorAnchors) &&
                islandAnchors.SequenceEqual(previousIslandAnchors) &&
                serpentAnchors.SequenceEqual(priorSerpentAnchors) &&
                critterPoses.SequenceEqual(priorCritters) && drops.SamePose)return result;
            lastFoot=foot;lastTool=tool;
            priorAnchors.Clear();priorAnchors.AddRange(anchors);
            priorSerpentAnchors.Clear();priorSerpentAnchors.AddRange(serpentAnchors);
            priorCritters.Clear();priorCritters.AddRange(critterPoses);
            last.Clear();last.AddRange(Quads);
            previousIslandAnchors.Clear();previousIslandAnchors.AddRange(islandAnchors);
            sheets.Clear();points.Clear();
            ReadSlimeParts();
            ReadSerpentParts();
            for(int i=0;i<Quads.Count;i++)
            {
                var q=Quads[i];
                if(q.HeldTool)continue;
                if(q.Prop!=NativeProp.None){ReadNativeProp(q);continue;}
                if(ReadShippingLid(q))continue;
                if(MillAtlas(q.Texture.Name??""))
                {
                    AddPixels(q);
                    FinishSheet(q.Texture,millHub:q.Origin+(q.Right+q.Down)*.5f);
                    continue;
                }
                if(!IsAnimal(q.Texture.Name??"") || attachedSlimeParts.Contains(i) || attachedSerpentEffects.Contains(i))continue;
                var wildlife=FindCritter(q);
                if(wildlife==null && CritterArt.ParrotAtlas(q.Texture.Name))continue;
                AddPixels(q);
                if(slimeParts.TryGetValue(i,out var parts))
                {
                    int first=Math.Min(parts.Face,parts.Antenna),last=Math.Max(parts.Face,parts.Antenna);
                    if(first>=0)AddPixels(Quads[first]);
                    AddPixels(Quads[last]);
                }
                if(serpentEffects.TryGetValue(i,out int highlight))AddPixels(Quads[highlight]);
                FinishSheet(q.Texture,serpent:serpentParts.TryGetValue(i,out var pose)?pose:null,critter:wildlife,bodyTint:q.Tint);
            }
            CollectIslandActors();
            int dx=0,dy=0;
            foreach(var q in Quads)
            {
                if(q.HeldTool || !IsFarmer(q.Texture.Name??""))continue;
                if(points.Count==0)
                {
                    dx=PixelPatch.Offset(q.Origin.X);
                    dy=PixelPatch.Offset(q.Origin.Y);
                }
                AddPixels(q,dx,dy);
            }
            HasFarmer=points.Count>0;
            FinishSheet(null,dx,dy);
            CollectHeldTool();
            if(TrackTrain)railway.Collect(Quads,t=>cache.GetValue(t,Alpha),sheets);
            drops.Finish(sheets);
            // The worker may still be sampling the last pose for the cursor.
            result=sheets.ToArray();
            return result;
        }
    }

    internal static MapWindow Window(GameLocation location,bool terrainOnly=false)
    {
        // The editor pans independently of the farmer. Include the southern
        // cliffs even when entering through the north warp. Play stays windowed.
        if(terrainOnly && MapWindow.ReviewExtent(location.Name,location.mapPath.Value,
            location.Map.DisplayWidth/4,location.Map.DisplayHeight/4) is { } whole)return whole;
        var view=Game1.viewport;
        return MapWindow.Around(location.Map.DisplayWidth/4,location.Map.DisplayHeight/4,
            (view.X+view.Width/2)/4,(view.Y+view.Height/2)/4);
    }

    internal static Capture TakeLive(GameLocation location,LiveObjects objects,Action<string> warn,bool terrainOnly=false)
    {
        detached=objects;
        try { return RecordMap(location,true,warn,terrainOnly); }
        finally { detached=null; }
    }

    public static Frame Take(GameLocation farm,bool live=false,Action<string>? warn=null,ElevationEdits? edits=null)=>
        RecordMap(farm,live,warn).Finish(edits);

    static Capture RecordMap(GameLocation farm,bool live,Action<string>? warn,bool terrainOnly=false)=>
        RecordWindow(farm,Window(farm,terrainOnly),live,warn,terrainOnly);

    internal static Capture RecordWindow(GameLocation farm,MapWindow area,bool live,Action<string>? warn,bool terrainOnly)
    {
        captureArea=area;
        var file="StardewPBR-"+Guid.NewGuid().ToString("N");
        var quads=new List<Quad>();
        using var reader=new MemoryStream();
        try
        {
            recording=quads; output=reader; filename=file+".png";backgroundOnly=live;
            try { Game1.game1.takeMapScreenshot(.25f,file,null); }
            finally { recording=null; output=null; filename=null; backgroundOnly=false; }
            if(quads.Count==0)throw new InvalidOperationException("Map capture unavailable.");
            Color[] pixels;
            if(tiles is {Complete:true} copied && reader.Length==0)
                pixels=copied.Pixels;
            else
            {
                reader.Position=0;
                using var tex=Texture2D.FromStream(Game1.graphics.GraphicsDevice,reader);
                if(tex.Width!=captureArea.Width || tex.Height!=captureArea.Height)
                    throw new InvalidOperationException("Unexpected map capture size.");
                pixels=new Color[tex.Width*tex.Height];
                tex.GetData(pixels);
            }
            return new Capture(farm,captureArea,pixels,live,quads,warn,terrainOnly);
        }
        finally { tiles=null;quads.Clear(); }
    }

    // The game thread ends here. An atlas in a recorded draw is just a
    // managed pixel buffer. No texture, location, farmer or live collection
    // is retained by the job that reconstructs the map.
    internal sealed class Atlas
    {
        internal readonly int Width,Height;
        internal readonly string Name;
        internal readonly Color[]? Art;
        internal readonly bool Cursors,IslandBed;
        internal Color[]? Shore;
        internal SheetCoverage? Coverage;
        internal Atlas(Texture2D texture,Color[]? art)
        {
            Width=texture.Width;Height=texture.Height;
            Name=(texture.Name??"").Replace((char)92,'/').ToLowerInvariant();
            Art=art;
            Cursors=texture==Game1.mouseCursors;
            IslandBed=IslandArt.IsSheet(Name);
        }
    }
    readonly record struct Draw(Atlas Texture,Rectangle Clip,Vector2 Origin,Vector2 Right,
        Vector2 Down,Vector2 Uv,Vector2 Span,Color Tint);
    readonly record struct Building(int X,int Y,int Width,int Height,string Type);
    readonly record struct Floor(string Sheet,int Columns,int Tile);
    sealed record Item(string Name,string QualifiedItemId,bool Chest,bool Fence,bool Big,Atlas? Loose,SprinklerStyle Sprinkler=default);
    readonly Dictionary<(int,int),Item> items=new();
    readonly Dictionary<(int,int),(string? Sheet,bool Raised,SpriteProfiles.CropForm Profile)> crops=new();
    readonly Floor[] floors;
    readonly Building[] buildings;
    readonly Rectangle[] ponds;
    readonly V2[] lights;
    readonly TileInfo[] tileData;
    readonly bool railBluff,backwoods;
    readonly string locationName;
    readonly bool reviewChannel,shoreReview;
    readonly (int Width,Atlas Source)? reviewBank;
    readonly bool islandFarmLayout,outdoorsMap,Standard,dungeonWalls,fixedCave,compactCave,bugLair,caveBackfill,masteryCave,volcano,Hilltop,fixedTerraces;
    readonly int caveColumns;
    readonly MapWindow region;
    readonly FinishSwatch? swatch;
    readonly List<Draw> draws;
    internal MapWindow Area=>region;
    readonly int w,h;
    readonly Color[] pixels;
    readonly int[] owner;
    readonly List<Kind> kinds=new(){Kind.Ground};
    readonly Dictionary<int,SpriteOrigin> reviewSources=new();
    readonly uint[] underlay;
    HashSet<int>? fenceShade;
    readonly WaterSurface.Bed[]? bed;
    readonly Dictionary<(Kind,int,int),int> parts=new();
    readonly Dictionary<int,(int Base,int Depth)> anchors=new();
    readonly Dictionary<int,Design> designs=new();
    readonly Dictionary<int,int> turns=new();
    readonly Dictionary<int,Sections.Measure> measures=new();
    readonly Dictionary<int,Rectangle> silhouettes=new();
    readonly Dictionary<(int,int),Cutout> trees=new(),railings=new();
    readonly Dictionary<MapTree,Cutout> forest=new();
    readonly Dictionary<(int X,int Y),int>? jungle;
    readonly Dictionary<uint,uint> rockPalette=new();
    readonly Dictionary<Atlas,byte[]> treeAlpha=new();
    readonly MapGeometry terrain;
    readonly Dictionary<(Design Design,int X,int Y),int> restorations=new();
    readonly MapBuildings mapBuildings;
    readonly Color[]? stationReference;
    readonly Dictionary<(int X,int Y),(Atlas Texture,Rectangle Source,Design Design)> museumExhibits=new();
    readonly PlacedFurniture furniture;
    readonly IndoorWallpaper? wallpaper;
    readonly Dictionary<IndoorWall.Span,int> roomWalls=new();
    readonly Dictionary<(int X,int Y),int> roomTrimOwners=new();
    readonly Dictionary<int,(int X,int Y)> furnitureFeet=new();
    readonly Dictionary<Cutout,int> tableOwners=new();
    readonly SpriteProfiles profiles;
    readonly SuspensionSpan[] spans;
    readonly bool live,terrainOnly;
    int minePortal=-1;
    readonly bool[]? actors;
    Capture(GameLocation farm,MapWindow area,Color[] pixels,bool live,List<Quad> quads,Action<string>? warn,bool terrainOnly)
    {
        region=area;
        w=area.Width;h=area.Height;
        locationName=farm.Name;
        world.CliffYard=ReviewYard.IsCliffMap(locationName);
        world.ForestBluffs=MapTerrain.ForestBluffs(farm);
        reviewChannel=ReviewYard.IsReviewMap(locationName) && !world.CliffYard;
        shoreReview=ReviewYard.IsShoreMap(locationName);
        var visit=ReviewYard.CliffSource(locationName);
        if(visit!=null)
        {
            locationName=visit.Region;
            world.CliffYard=false; // Only the short demonstration strips need floor extensions.
        }
        string cliffPath=visit?.Asset??farm.mapPath.Value;
        islandFarmLayout=farm is Farm && Game1.whichFarm==6 || visit?.Source=="Farm_Island";
        Standard=farm is Farm && Game1.whichFarm==0 || visit?.Source=="Farm";
        if(Standard || farm is Farm && Game1.whichFarm==1 || visit?.Source=="Farm_Fishing")
            world.InlandWater=Terrain.FarmWater;
        // Preserve native Hill-top joins when fitting calibrated courses.
        Hilltop=farm is Farm && Game1.whichFarm==3 || ReviewYard.IsHillside(locationName) || visit?.Source=="Farm_Mining";
        outdoorsMap=farm.IsOutdoors;
        masteryCave=MasteryCaveArt.Native(farm.mapPath.Value) && farm.Map.TileSheets.Any(
            s=>s.SheetWidth==MasteryCaveArt.Width/16 && MasteryCaveArt.Sheet(s.ImageSource));
        compactCave=DungeonArt.CompactCave(cliffPath);
        bugLair=DungeonArt.Lair(cliffPath);
        volcano=(farm is StardewValley.Locations.VolcanoDungeon || visit?.Source=="Mines/VolcanoTemplate") && farm.Map.TileSheets.Any(
            s=>s.SheetWidth==VolcanoArt.Columns && VolcanoArt.Sheet(s.ImageSource));
        fixedCave=compactCave || bugLair || DungeonArt.FixedCave(cliffPath);
        caveBackfill=fixedCave && farm.Name=="IslandFarmCave" && region.X==0 && region.Y==0 &&
            w*4==farm.Map.DisplayWidth && h*4==farm.Map.DisplayHeight;
        caveColumns=compactCave?DungeonArt.CompactColumns:bugLair?DungeonArt.LairColumns:DungeonArt.Columns;
        dungeonWalls=(farm is StardewValley.Locations.MineShaft || visit?.Dungeon==true || fixedCave || volcano) && farm.Map.TileSheets.Any(
            s=>s.SheetWidth==caveColumns && DungeonSheet(s.ImageSource));
        this.pixels=pixels;
        owner=new int[w*h];underlay=new uint[w*h];
        this.live=live;
        this.terrainOnly=terrainOnly;

        var masks=new Dictionary<Texture2D,Atlas>();
        swatch=ReviewYard.Swatch(farm,area,Pixels);
        Atlas Pixels(Texture2D tex)
        {
            // Direct atlas readers can sample outside a recorded quad.
            var atlas=ReadAtlas(tex);
            if(atlas.Coverage!=null)detached?.Background.Track(tex.Name);
            return atlas;
        }
        Atlas ReadAtlas(Texture2D tex)
        {
            if(!masks.TryGetValue(tex,out var atlas))
            {
                Color[]? art=detached?.Atlas(tex)??ShadowTextures.Art(tex);
                if(art==null && tex.Format==SurfaceFormat.Color && (long)tex.Width*tex.Height<=16777216)
                {
                    art=new Color[tex.Width*tex.Height];
                    tex.GetData(art);
                }
                masks.Add(tex,atlas=new(tex,art));
                if(detached!=null)
                {
                    if(art!=null)atlas.Coverage=detached.TraceSheet(tex,art);
                    if(atlas.Coverage==null)detached.Background.Track(tex.Name);
                }
            }
            return atlas;
        }

        terrain=new(w,h);
        mapBuildings=new(farm);
        if(!farm.IsOutdoors)
        {
            wallpaper=new(farm,mapBuildings.GlassRoom);
            if(farm is StardewValley.Locations.FarmHouse house && locationName=="FarmHouse" &&
               IndoorWall.AtlasKey(farm.mapPath.Value) is "farmhouse" or "farmhouse1" or "farmhouse2" &&
               wallpaper.Perimeter is { } boundary &&
               Pixels(Game1.content.Load<Texture2D>("Buildings/houses")) is {Width:272,Height:432,Art:{ } facade})
            {
                var door=house.getEntryLocation();
                world.FrontGlass=WindowLight.Farmhouse(house.upgradeLevel,door.X,door.Y,
                    new(region.X,region.Y,w,h),boundary,(x,y)=>{
                        var ink=facade[y*272+x];
                        return ink.A>127 && ink.B>ink.R;
                    });
            }
            if(wallpaper.HasWalls || farm is StardewValley.Locations.DecoratableLocation)
            {
                world.OrbitMatte=new bool[w*h];
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                    world.OrbitMatte[y*w+x]=wallpaper.IsVoid((x+region.X)/16,(y+region.Y)/16);
            }
        }
        if(mapBuildings.RailStation)
            stationReference=Pixels(Game1.content.Load<Texture2D>("Maps/spring_outdoorsTileSheet")).Art;
        if(farm is StardewValley.Locations.IslandNorth && farm.Map.GetLayer("AlwaysFront") is { } front)
        {
            jungle=IslandJungleArt.Foreground((x,y)=>
                (uint)x<front.LayerWidth && (uint)y<front.LayerHeight &&
                front.Tiles[x,y] is {TileSheet:{SheetWidth:32} sheet} tile && IslandArt.IsSheet(sheet.ImageSource)
                    ?tile.TileIndex:-1);
            if(jungle!=null)world.Jungle=new JunglePaint[w*h];
        }
        if(mapBuildings.MineLobby || dungeonWalls || masteryCave)world.MineWallPaint=new byte[w*h];
        if(mapBuildings.Museum && farm is StardewValley.Locations.LibraryMuseum museum)
            foreach(var (tile,item) in museum.museumPieces.Pairs)
            {
                int x=(int)tile.X,y=(int)tile.Y;
                if(!MuseumArt.Slot(x,y))continue;
                var data=ItemRegistry.GetDataOrErrorItem("(O)"+item);
                var kind=(data.RawData as StardewValley.GameData.Objects.ObjectData)?.Type;
                museumExhibits[(x,y)]=(Pixels(data.GetTexture()),data.GetSourceRect(),
                    MuseumArt.Family(kind,data.InternalName));
            }
        world.CenterLayout=mapBuildings.Center;
        world.CenterWarehouse=mapBuildings.Center==CenterRoomArt.Layout.Warehouse;
        world.Maze=mapBuildings.Maze;
        foreach(var (x,y,height) in mapBuildings.MazeLights)
            if(!terrainOnly && (uint)(x-region.X)<w && (uint)(y+height-region.Y)<h)
                world.MazeLights.Add((x-region.X,y-region.Y,height));
        if(mapBuildings.Guild || mapBuildings.FieldOffice || mapBuildings.Museum || mapBuildings.Saloon || mapBuildings.ShopRoom || mapBuildings.CenterRoom || mapBuildings.AnimalRoom || mapBuildings.TradeRoom || mapBuildings.GlassRoom || mapBuildings.ScienceRoom || mapBuildings.WizardRoom)
        {
            if(world.OrbitMatte==null || wallpaper?.HasWalls!=true)
            {
                world.OrbitMatte=new bool[w*h];
                Array.Fill(world.OrbitMatte,true);
            }
        }
        if(mapBuildings.Summit)
        {
            world.SummitPaint=new byte[w*h];
            ReadSummitCollar(farm,Pixels);
        }
        if(mapBuildings.Gorge)
        {
            world.GorgeSpans=Array.ConvertAll(GorgeBridge.Spans,span=>span.Local(region));
            var bridgeAtlas=Pixels(Game1.content.Load<Texture2D>("Maps/spring_outdoorsTileSheet"));
            if(bridgeAtlas.Art is { } art)mapBuildings.ReadGorgeInk(art,bridgeAtlas.Width);
        }
        furniture=new(farm,region,Pixels,wallpaper,detached?.Furniture);
        profiles=new(w,h);
        if(dungeonWalls && fixedCave)ReadCaveEntry(farm,cliffPath,Pixels);
        if(mapBuildings.MineLobby || dungeonWalls && !bugLair && !compactCave)
            ReadCaveCourses(farm,Pixels);
        spans=farm is StardewValley.Locations.IslandNorth island
            ?island.suspensionBridges.Select(b=>b.bridgeBounds).Where(b=>b.Width==384 && b.Height==64)
                .Select(b=>new SuspensionSpan(b.X/4-region.X,b.Y/4-region.Y,b.Width/4,b.Height/4)).ToArray()
            :Array.Empty<SuspensionSpan>();
        if(live)actors=new bool[w*h];
        if(!terrainOnly)ReadObjects(farm,ReadAtlas);
        if(Standard)terrain.ReadTiles(farm,region);
        terrainSprites=ReadTerrainSprites(farm,Pixels);
        tileData=MapTerrain.ReadSprites(farm,w,h,region.X/16,region.Y/16,warn,out fixedTerraces,mapBuildings.Gorge,terrainSprites);
        TidalArt.Read(world,terrainSprites,tileData,(w+15)/16,region.X/16,region.Y/16,
            islandFarmLayout,locationName=="IslandSouthEast",shoreReview);
        world.BeachTide=(islandFarmLayout || shoreReview || locationName=="Beach") && tileData.Any(t=>t.WaterZ==TidalArt.BeachWater);
        if(tileData.Any(t=>t.Water))bed=new WaterSurface.Bed[w*h];
        if(reviewChannel)reviewBank=ReadReviewBank(farm,Pixels);
        else if(tileData.Any(t=>t.NorthBank!=0))ReadShoreToes(farm,Pixels);
        ReadGroundTiers(farm,Pixels);
        ReadCliffs(farm,Pixels);
        if(bed!=null || tileData.Any(t=>t.CalderaLava))ReadCoast(farm,Pixels);
        backwoods=locationName=="Backwoods" && tileData.Any(t=>t.BackwoodsBand!=0);
        railBluff=locationName=="Railroad" && tileData.Any(t=>t.RailBluffBand!=0);
        lights=terrainOnly?Array.Empty<V2>():farm.objects.Pairs.Where(p=>p.Value.QualifiedItemId=="(O)93" ||
                LiveObjects.Campfire(p.Value) && p.Value.isOn.Value)
            .Select(p=>{
                bool fire=LiveObjects.Campfire(p.Value);
                // Keep the flame in front of the kettle and above the logs.
                var light=new V2(16*p.Key.X+8-region.X,16*p.Key.Y+(fire?15:12)-region.Y);
                if(fire)world.Campfires.Add(light);
                return light;
            })
            .Where(p=>p.X>=0&&p.Y>=0&&p.X<w&&p.Y<h).ToArray();
        buildings=terrainOnly?Array.Empty<Building>():farm.buildings.Select(b=>new Building(b.tileX.Value,b.tileY.Value,
            b.tilesWide.Value,b.tilesHigh.Value,b.buildingType.Value??"")).ToArray();
        ponds=buildings.Where(b=>b.Type=="Fish Pond" && b.Width==5 && b.Height==5)
            .Select(b=>new Rectangle(b.X*16-region.X,b.Y*16-region.Y,80,80)).ToArray();

        floors=new Floor[tileData.Length];
        if(farm.Map.GetLayer("Back") is { } back)
        {
            int width=(w+15)/16;
            for(int i=0;i<floors.Length;i++)
            {
                int x=region.X/16+i%width,y=region.Y/16+i/width;
                if((uint)x<back.LayerWidth && (uint)y<back.LayerHeight && back.Tiles[x,y] is { } cell)
                    floors[i]=new(cell.TileSheet.ImageSource,cell.TileSheet.SheetWidth,cell.TileIndex);
            }
        }
        var mapSheets=terrainOnly?farm.Map.TileSheets.Select(sheet=>Terrain.MapAsset(sheet.ImageSource))
            .ToHashSet(StringComparer.OrdinalIgnoreCase):null;
        draws=new(quads.Count);
        foreach(var q in quads)
        {
            if(q.Texture.IsDisposed)continue;
            if(mapSheets!=null && !mapSheets.Contains(Terrain.MapAsset(q.Texture.Name??"")))continue;
            var atlas=ReadAtlas(q.Texture);
            atlas.Coverage?.Include(q.Uv.X,q.Uv.Y,q.Span.X,q.Span.Y);
            draws.Add(new(atlas,q.Clip,q.Origin,q.Right,q.Down,q.Uv,q.Span,q.Tint));
        }
        // Blue snow and blue water can share a palette. Read the matching
        // snow-free tile solely for material, keeping the winter color,
        // transparency, draw order and explicit map properties intact.
        if(masks.Values.Any(t=>t.Name.StartsWith("maps/winter_",StringComparison.Ordinal)) &&
            tileData.Any(t=>t.Water))
        {
            foreach(var atlas in masks.Values.ToArray())
            {
                string? path=atlas.Name switch {
                    "maps/winter_outdoorstilesheet"=>"Maps/spring_outdoorsTileSheet",
                    "maps/winter_outdoorstilesheet2"=>"Maps/spring_outdoorsTileSheet2",
                    "maps/winter_beach"=>"Maps/spring_beach",
                    "maps/winter_town"=>"Maps/spring_town",
                    _=>null
                };
                if(path==null)continue;
                try
                {
                    var spring=Game1.content.Load<Texture2D>(path);
                    if(spring.Width!=atlas.Width || spring.Height!=atlas.Height || spring.IsDisposed)continue;
                    if(Pixels(spring).Art is not { } ink)continue;
                    atlas.Shore=ink;
                    bed??=new WaterSurface.Bed[w*h];
                }
                catch(Microsoft.Xna.Framework.Content.ContentLoadException)
                {
                    warn?.Invoke($"Missing seasonal shoreline reference {path}. Using visible map art.");
                }
            }
        }
    }

    void ReadShoreToes(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Buildings") is not { } layer)return;
        const int size=ReviewRiver.ArtSize;
        int width=(w+size-1)/size;
        var profiles=new Dictionary<(xTile.Tiles.TileSheet,int),byte[]>();
        Span<uint> ink=stackalloc uint[size*size];
        for(int i=0;i<tileData.Length;i++)
        {
            int id=tileData[i].NorthBank;
            if(id==0)continue;
            int x=region.X/size+i%width,y=region.Y/size+i/width;
            if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight || layer.Tiles[x,y] is not { } placed)continue;
            var tile=placed is xTile.Tiles.AnimatedTile animated && animated.TileFrames.Length>0
                ?animated.TileFrames[0]:placed;
            var sheet=tile.TileSheet;
            if(id!=tile.TileIndex || sheet.SheetWidth<=0)continue;
            if(!profiles.TryGetValue((sheet,id),out var toes))
            {
                var atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
                int left=id%sheet.SheetWidth*size,top=id/sheet.SheetWidth*size;
                if(atlas.Art is not { } pixels || left+size>atlas.Width || top+size>atlas.Height)continue;
                for(int row=0;row<size;row++)
                for(int col=0;col<size;col++)
                    ink[row*size+col]=pixels[(top+row)*atlas.Width+left+col].PackedValue;
                profiles[(sheet,id)]=toes=WaterSurface.RockToes(ink);
            }
            world.ShoreToes[i]=toes;
        }
    }

    // Read each native stone once before light, props or a cropped view can change it.
    void ReadCaveCourses(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Buildings") is not { } walls)return;
        var stamps=new Dictionary<(string,int),CaveCourses.Stamp>();
        var front=location.Map.GetLayer("Front");
        var courses=new CaveCourses(walls.LayerWidth,walls.LayerHeight,(x,y)=>{
            // At an overhang the cap is drawn over the player on Front
            // even though the lower three stones are on Buildings.
            var placed=walls.Tiles[x,y];
            if(placed==null && front!=null && x<front.LayerWidth && y<front.LayerHeight &&
                front.Tiles[x,y] is { TileIndex:69 or 70 or 93 or 94 } lip)placed=lip;
            return placed==null?null:Read(placed);
        },volcano);
        // Keep a second layer's exposed pixels addressable. The final
        // paint mask chooses between meshes, independent of draw order.
        foreach(string name in new[]{"Buildings","Front","AlwaysFront","Back"})
        {
            if(location.Map.GetLayer(name) is not { } layer)continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
                if(layer.Tiles[x,y] is { } tile && CaveCourses.Profile(tile.TileIndex,volcano)!=null &&
                    Read(tile) is { } part && part.Tone is { } tone && Array.Exists(tone,t=>t!=0))
                    courses.Place(x,y,part,volcano);
        }
        courses.JoinFragments();
        world.CaveCourses=courses;
        world.CaveSprite=new ushort[w*h];

        CaveCourses.Stamp? Read(xTile.Tiles.Tile placed)
        {
            var tile=placed is xTile.Tiles.AnimatedTile animated && animated.TileFrames.Length>0
                ?animated.TileFrames[0]:placed;
            int id=tile.TileIndex;
            string sheet=tile.TileSheet.ImageSource;
            if(tile.TileSheet.SheetWidth!=16 || id<0 || !(volcano?VolcanoArt.Sheet(sheet):DungeonArt.TerrainSheet(sheet)))return null;
            if(stamps.TryGetValue((sheet,id),out var stamp))return stamp;
            if(read(Game1.content.Load<Texture2D>(sheet)) is not {Art:{ } ink,Width:256} atlas ||
                id/16*16+16>atlas.Height)return null;
            return stamps[(sheet,id)]=CaveCourses.Sample(sheet,id,i=>{
                var c=ink[i];
                return (c.R,c.G,c.B,c.A);
            },volcano);
        }
    }

    // The two compact entry rooms fit within a small native map. Read
    // their stone and floor paint in map coordinates so the wall foot
    // stays fixed when adjoining rows scroll outside the capture.
    void ReadCaveEntry(GameLocation location,string path,Func<Texture2D,Atlas> read)
    {
        bool skull=DungeonArt.SkullEntry(path);
        if(!skull && !DungeonArt.WitchEntry(path))return;
        var map=location.Map;
        var walls=map.GetLayer("Buildings");
        if(walls==null || !DungeonArt.EntryRoom(skull,walls.LayerWidth,walls.LayerHeight,
            (x,y)=>walls.Tiles[x,y]?.TileIndex??-1))return;
        var sheet=walls.Tiles[skull?6:1,skull?0:1].TileSheet;
        if(read(Game1.content.Load<Texture2D>(sheet.ImageSource)) is not {Art:{ } ink,Width:256} atlas ||
            !DungeonArt.TerrainSheet(atlas.Name))return;

        int width=walls.LayerWidth*16,height=walls.LayerHeight*16;
        var paint=new byte[width*height];
        var tones=new byte[paint.Length];
        Array.Fill(paint,MineLobbyArt.Void);
        var darkness=DungeonArt.Backdrop(atlas.Name);
        foreach(string name in new[]{"Back","Buildings","Front","AlwaysFront"})
        {
            if(map.GetLayer(name) is not { } layer)continue;
            bool floor=name=="Back";
            for(int y=0;y<Math.Min(walls.LayerHeight,layer.LayerHeight);y++)
            for(int x=0;x<Math.Min(walls.LayerWidth,layer.LayerWidth);x++)
            {
                if(layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet || tile.TileIndex<0)continue;
                int id=tile.TileIndex,u=id%16*16,v=id/16*16;
                if(v+16>atlas.Height || !floor && DungeonArt.Surface(id)!=Kind.Ridge &&
                    !(skull && DungeonArt.EntryWall(id)))continue;
                for(int row=0;row<16;row++)
                for(int col=0;col<16;col++)
                {
                    var art=ink[(v+row)*atlas.Width+u+col];
                    if(art.A<128)continue;
                    int at=(y*16+row)*width+x*16+col;
                    paint[at]=DungeonArt.Matte(darkness,art.R,art.G,art.B)?MineLobbyArt.Void:
                        floor?MineLobbyArt.Floor:MineLobbyArt.Rock;
                    tones[at]=(byte)Math.Max(1,(art.R+2*art.G+art.B)/4);
                }
            }
        }
        DungeonArt.CutDetachedStone(paint,width,height);
        var stone=new SpriteProfiles(width,height);
        for(int i=0;i<paint.Length;i++)
            if(paint[i]==MineLobbyArt.Rock)stone.Stone(i%width,i/width,tones[i]);
        profiles.CaveEntryInk=stone;
        world.EntryRoom=(width,height,paint,skull);
    }

    // The rim's slope depends on flat terrain up to one tile away.
    // Snapshot the actual map paint outside the viewport for that search.
    void ReadSummitCollar(GameLocation location,Func<Texture2D,Atlas> read)
    {
        int padding=SummitArt.RimSearch;
        var map=location.Map;
        var sheet=map.TileSheets.FirstOrDefault(s=>s.SheetWidth==SummitArt.Columns && SummitArt.Sheet(s.ImageSource));
        if(sheet==null || read(Game1.content.Load<Texture2D>(sheet.ImageSource)) is not {Art:{ } ink,Width:256} atlas)return;
        var visible=new Rectangle(region.X,region.Y,w,h);
        var area=visible;
        area.Inflate(padding,padding);
        var paint=new byte[area.Width*area.Height];
        foreach(string name in new[]{"Back","Buildings","Buildings2","Front","AlwaysFront"})
        {
            if(map.GetLayer(name) is not { } layer)continue;
            for(int y=Math.Max(0,area.Top/16);y<Math.Min(layer.LayerHeight,(area.Bottom+15)/16);y++)
            for(int x=Math.Max(0,area.Left/16);x<Math.Min(layer.LayerWidth,(area.Right+15)/16);x++)
            {
                int left=x*16,top=y*16;
                if(visible.Contains(left,top) && visible.Contains(left+15,top+15))continue;
                if(layer.Tiles[x,y] is not { } tile || tile.TileSheet!=sheet || tile.TileIndex<0)continue;
                int id=tile.TileIndex,u=id%SummitArt.Columns*16,v=id/SummitArt.Columns*16;
                if(v+16>atlas.Height)continue;
                var prop=mapBuildings.Match(atlas.Name,x,y,left-region.X,top-region.Y,u,v,16,16)?.Design??Design.None;
                for(int row=Math.Max(area.Top,top);row<Math.Min(area.Bottom,top+16);row++)
                for(int col=Math.Max(area.Left,left);col<Math.Min(area.Right,left+16);col++)
                {
                    var art=ink[(v+row-top)*atlas.Width+u+col-left];
                    byte surface=SummitArt.TerrainInk(id,prop,art.R,art.G,art.B,art.A);
                    if(surface!=SummitArt.Sky)paint[(row-area.Top)*area.Width+col-area.Left]=surface;
                }
            }
        }
        world.SummitCollar=paint;
    }

    static (int Width,Atlas Source)? ReadReviewBank(GameLocation location,Func<Texture2D,Atlas> read)
    {
        const int size=ReviewRiver.ArtSize;
        var layer=location.Map.GetLayer("Buildings");
        if(layer==null || layer.LayerHeight<ReviewYard.WalkRow || layer.LayerWidth<2*ReviewRiver.Left+3 ||
            layer.Tiles[ReviewRiver.Left,ReviewYard.WalkRow-1] is not { } shore)return null;
        var sheet=shore.TileSheet;
        var atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
        if(atlas.Art==null || sheet.SheetWidth!=ReviewRiver.AtlasColumns ||
            atlas.Width<size*sheet.SheetWidth || atlas.Height<(260/sheet.SheetWidth+1)*size)return null;
        return(layer.LayerWidth*size,atlas);
    }

    // Fit the map-wide contours on the capture worker using only the
    // immutable atlas. The render thread only needs to identify it.
    static ReviewRiver.Basin FitReviewBank(int width,Atlas atlas)
    {
        const int size=ReviewRiver.ArtSize;
        var pixels=atlas.Art!;
        var masks=new Dictionary<int,uint[]>();
        uint[] Mask(int tile)
        {
            if(masks.TryGetValue(tile,out var ink))return ink;
            int left=tile%ReviewRiver.AtlasColumns*size,top=tile/ReviewRiver.AtlasColumns*size;
            ink=new uint[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
                ink[y*size+x]=pixels[(top+y)*atlas.Width+left+x].PackedValue;
            return masks[tile]=ink;
        }
        return new(width,ReviewYard.WaterStart*size,ReviewYard.WalkRow*size,Mask);
    }

    void ReadRockPaint(uint[] rock,int tile,int x,int y)
    {
        if(x<0 || y<0 || x+16>w || y+16>h)return;
        Span<uint> rendered=stackalloc uint[256];
        for(int v=0;v<16;v++)
        for(int u=0;u<16;u++)
            rendered[v*16+u]=pixels[(y+v)*w+x+u].PackedValue | 0xff000000u;
        OrbitArt.ObserveRockColors(rock.AsSpan((tile==492?0:256),256),rendered,rockPalette);
        if(rock.All(rockPalette.ContainsKey))world.RockPaint=Array.ConvertAll(rock,ink=>rockPalette[ink]);
    }

    // The tall sprite and its separate 16-pixel stump share a tile anchor.
    // Collect anchors first since the stump can be drawn before the crown.
    static (int x,int y) Root(Draw q) =>
        ((int)MathF.Round((q.Origin.X+q.Right.X*.5f-8)/16),
         (int)MathF.Round((q.Origin.Y+q.Down.Y)/16)-1);

    void FindFeatures(Draw q)
    {
        // A diagonal can cross screenshot chunks. Resolve the complete run
        // before trees on the upper shelf ask for their root elevation.
        if(outdoorsMap && q.Right.X==16 && q.Down.Y==16 &&
            q.Texture.Name?.EndsWith("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)==true)
        {
            var uv=Vector2.Min(q.Uv,q.Uv+q.Span);
            int tile=(int)MathF.Round(uv.X/16)+25*(int)MathF.Round(uv.Y/16);
            int x=(int)MathF.Round(q.Origin.X/16),y=(int)MathF.Round(q.Origin.Y/16);
            if(Standard)terrain.Register(tile,x,y);
            else terrain.RegisterFence(tile,x,y);
            return;
        }
    }

    bool DungeonSheet(string name)=>compactCave?DungeonArt.CompactSheet(name):
        bugLair?DungeonArt.LairSheet(name):volcano?VolcanoArt.Sheet(name):DungeonArt.TerrainSheet(name);

    Kind? Classify(string name,int u,int v,float height,int x,int y,Item? item)
    {
        if(MapGeometry.Transient(name) || MapGeometry.PaintOnly(name))return null;
        if(mapBuildings.Sewer && name=="loosesprites/steamanimation")return null;
        if(mapBuildings.Sewer && SewerArt.Sheet(name))
        {
            int tile=u/16+SewerArt.Columns*(v/16);
            if(SewerArt.Masonry(tile))return Kind.Ridge;
            if(SewerArt.Channel(tile) || tile==0)return Kind.Ground;
        }
        if(masteryCave && MasteryCaveArt.Sheet(name) && v<MasteryCaveArt.Height)return Kind.Ground;
        if(dungeonWalls && DungeonSheet(name))
        {
            int index=u/16+caveColumns*(v/16);
            var surface=volcano?(VolcanoArt.Wall(index)?Kind.Ridge:Kind.Ground):
                compactCave?DungeonArt.CompactSurface(index):
                bugLair?DungeonArt.LairSurface(index):
                world.EntryRoom is { Skull:true } && DungeonArt.EntryWall(index)?Kind.Ridge:DungeonArt.Surface(index);
            if(!fixedCave || surface!=Kind.Ground)return surface;
        }
        if(mapBuildings.Tunnel && TunnelArt.Sheet(name))
        {
            int index=u/16+TunnelArt.Columns*(v/16);
            if(index is 1681 or 1705 or 1706)return Kind.Ridge;
        }
        if(mapBuildings.MineLobby && MineLobbyArt.Sheet(name))
        {
            int cover=u/16+16*(v/16);
            if(MineLobbyArt.Rail(cover))return Kind.Paving;
            if(MineLobbyArt.WallTile(cover))return Kind.Ridge;
        }
        if(locationName=="WitchSwamp" && SwampArt.Sheet(name) && SwampArt.ShoreTile(u/16+8*(v/16)))
            return Kind.Ground;
        if(name.StartsWith("maps/") && name.Contains("outdoor"))
        {
            int tile=u/16+25*(v/16);
            if(!name.EndsWith("outdoorstilesheet"))return Kind.Ground;
            if(tile is >=358 and <=361 or >=383 and <=386)return Kind.Fence;
            if(Standard && MapGeometry.IsCliff(tile))return Kind.Ridge;
            if(MapTree.FromTile(tile,x,y)!=null)return Kind.Canopy;
            return tile is 838 or 839 or >=1964 ? Kind.Paving : Kind.Ground;
        }
        if(name.StartsWith("loosesprites/cursors"))
            return v switch {1011 or 1779=>null, >=2064=>Kind.Water, 394=>Kind.Ground,
                // Windblown leaves cross trees and water. They are not the
                // underlying material and leave holes if baked into a sheet.
                1216=>null,1965=>Kind.Torch,_=>Kind.Decor};
        if(MapGeometry.TreeTexture(name))return height>=40?Kind.Tree:Kind.Seedling;
        if(name.StartsWith("characters/farmer") || name.StartsWith("@farmerrenderer"))return Kind.Farmer;
        if(name.StartsWith("animals/") || name=="tilesheets/critters" || CritterArt.ParrotAtlas(name))return Kind.Animal;
        if(name.StartsWith("loosesprites/fence"))return Kind.Fence;
        if(name.StartsWith("characters/"))return Kind.Animal;
        if(name.StartsWith("buildings/"))
        {
            if(name.Contains("barn"))return Kind.Barn;
            if(name.Contains("coop")||name.Contains("shed"))return Kind.Shed;
            if(name.Contains("cabin")||name.Contains("houses"))return Kind.House;
            return name[10..] switch {
                "greenhouse"=>u==112?null:Kind.Glasshouse,"silo"=>Kind.Silo,"stable"=>Kind.Stable,
                "mill"=>height<=32?Kind.Prop:Kind.Windmill,"mailbox"=>Kind.Mailbox,_=>Kind.Prop
            };
        }
        return name switch {
            "loosesprites/shadow"=>null, "terrainfeatures/flooring"=>Kind.Paving,
            "terrainfeatures/hoedirt"=>Kind.Ground,"terrainfeatures/grass"=>Kind.Grass,
            "tilesheets/fruittrees"=>Kind.FruitTree, "tilesheets/crops"=>Kind.Plant,"tilesheets/bushes" or "terrainfeatures/bushes"=>Kind.Bush,
            "tilesheets/craftables"=>item?.Chest==true || v is 512 or 672 or 704 or 725 or 1216
                ? Kind.Chest : item?.Name switch {
                    "Oil Maker" or "Furnace" or "Keg" or "Cask" or "Mayonnaise Machine" or "Charcoal Kiln"=>Kind.Drum,
                    "Lightning Rod" or "Lamp Post" or "Iron Lamp-post" or "Wood Lamp-post"=>Kind.Post,
                    "Cheese Press" or "Recycling Machine" or "Seed Maker" or "Dehydrator" or "Bee House" or "Loom"=>Kind.Machine,
                    _ when item?.Name.Contains("Cane")==true => Kind.Prop,
                    _=>height>16?Kind.Box:Kind.Prop
                },
            "maps/springobjects" when item?.QualifiedItemId is "(O)294" or "(O)295" =>Kind.Twig,
            "maps/springobjects" when SpriteProfiles.CrystalDebris(item?.QualifiedItemId)=>Kind.Rock,
            "maps/springobjects"=>item?.Name switch {
                "Twig" or "Stick"=>Kind.Twig,
                "Stone" or "Stone Owl"=>Kind.Rock, "Weeds"=>Kind.Brush, "Torch"=>Kind.Torch,
                _=>v is >=53 and <=56 && u>=330 ? Kind.Torch : Kind.Prop
            },
            _=>Kind.Decor
        };
    }

    static bool SameCropTexture(string name,string? customTexture) =>
        name=="tilesheets/crops" || (!string.IsNullOrEmpty(customTexture) &&
            string.Equals(name,customTexture.Replace((char)92,'/'),StringComparison.OrdinalIgnoreCase));

    bool Foam(int i,byte alpha)=>alpha<255 && underlay[i]!=0 &&
        WaterSurface.Foam(alpha,kinds[owner[i]],tileData[i/w/16*((w+15)/16)+i%w/16]);

    // Integer-aligned 16px floor draws cover a single atlas tile. With
    // MonoGame's tiny UV inset, each pixel centre still samples the same
    // texel. Keep transformed, flipped and mixed geometry on the full path.
    bool PaintFloor(in Draw q,int id,int left,int top,int right,int bottom)
    {
        if(q.Texture.Art is not { } art || q.Right!=new Vector2(16,0) || q.Down!=new Vector2(0,16) ||
            q.Origin.X!=(int)q.Origin.X || q.Origin.Y!=(int)q.Origin.Y ||
            MathF.Abs(q.Span.X-16)>.004f || MathF.Abs(q.Span.Y-16)>.004f)return false;
        int u=(int)MathF.Round(q.Uv.X),v=(int)MathF.Round(q.Uv.Y);
        int stride=q.Texture.Width;
        if(MathF.Abs(q.Uv.X-u)>.004f || MathF.Abs(q.Uv.Y-v)>.004f ||
            u<0 || u>stride-16 || v<0 || v>q.Texture.Height-16)return false;
        u+=left-(int)q.Origin.X;
        v+=top-(int)q.Origin.Y;
        var tint=q.Tint;
        for(int y=top;y<bottom;y++,v++)
        {
            int src=v*stride+u,dst=y*w+left;
            for(int x=left;x<right;x++,src++,dst++)
            {
                var c=art[src];
                if(c.A<128 || Foam(dst,c.A))continue;
                underlay[dst]=tint==Color.White?c.PackedValue|0xff000000u:
                    new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255).PackedValue;
                if(bed!=null)bed[dst]=WaterSurface.Reference(
                    (q.Texture.Shore?[src]??c).PackedValue,q.Texture.IslandBed);
                if(actors!=null)actors[dst]=false;
                owner[dst]=id;
                if(world.Jungle is { } junglePaint)junglePaint[dst]=JunglePaint.None;
            }
        }
        return true;
    }

    Rectangle? PondLayer(string name,Vector2 face,Vector2 offset,Vector2 end)
    {
        bool core=name=="buildings/fish pond" && MathF.Abs(face.X)<.01f &&
            (MathF.Abs(face.Y)<.01f || MathF.Abs(face.Y-80)<.01f);
        bool waves=name.StartsWith("loosesprites/cursors",StringComparison.Ordinal) && face.Y>=2063.99f &&
            end.X-offset.X<=16.01f && end.Y-offset.Y<=16.01f;
        if(!core && !waves)return null;
        foreach(var pond in ponds)
        {
            if(core && MathF.Abs(offset.X-pond.X)<.01f && MathF.Abs(offset.Y-pond.Y)<.01f &&
                MathF.Abs(end.X-pond.Right)<.01f && MathF.Abs(end.Y-pond.Bottom)<.01f)return pond;
            if(waves && offset.X>=pond.X-.01f && end.X<=pond.Right+.01f &&
                offset.Y>=pond.Y-.01f && end.Y<=pond.Bottom+.01f)return pond;
        }
        return null;
    }

    bool ClockHand(in Draw q,Vector2 lo,Vector2 hi)
    {
        if(!q.Texture.Cursors || !Builder.ClockHandFrame(q.Uv.X,q.Uv.Y,q.Span.X,q.Span.Y))return false;
        foreach(var b in buildings)
        {
            if(b.Type!="Gold Clock")continue;
            float x=b.X*16-region.X,bottom=(b.Y+b.Height)*16-region.Y;
            if(Builder.ClockDialContains(new V2(lo.X,lo.Y),new V2(hi.X,hi.Y),x,bottom))return true;
        }
        return false;
    }

    void Paint(Draw q)
    {
        var tex=q.Texture;
        var a=q.Origin; var r=q.Right; var s=q.Down;
        float det=r.X*s.Y-r.Y*s.X;
        if(Math.Abs(det)<.001f)return;
        var lo=a+Vector2.Min(Vector2.Zero,r)+Vector2.Min(Vector2.Zero,s);
        var hi=a+Vector2.Max(Vector2.Zero,r)+Vector2.Max(Vector2.Zero,s);
        if(MapGeometry.ScreenFill(q.Span.X,q.Span.Y,hi.X-lo.X,hi.Y-lo.Y))return;
        int left=Math.Max(0,Math.Max(q.Clip.Left,(int)MathF.Floor(lo.X)));
        int top=Math.Max(0,Math.Max(q.Clip.Top,(int)MathF.Floor(lo.Y)));
        int right=Math.Min(w,Math.Min(q.Clip.Right,(int)MathF.Ceiling(hi.X)));
        int bottom=Math.Min(h,Math.Min(q.Clip.Bottom,(int)MathF.Ceiling(hi.Y)));
        if(left>=right||top>=bottom)return;
        // The original captured colors already include the hands.
        // Keep the case's ownership so they share its vertical dial.
        if(ClockHand(q,lo,hi))return;
        if(PaintPlacard(q,lo,hi,left,top,right,bottom))return;
        var xy=Vector2.Min(q.Uv,q.Uv+q.Span);
        // Associate the exact native draw at its original place in the
        // draw order. A foreground chair can still hide part of the item.
        if(!live && furniture.TableDraw(tex,lo,xy,q.Span) is { } body)
        {
            if(!tableOwners.TryGetValue(body,out int tableId))
            {
                tableOwners[body]=tableId=kinds.Count;
                kinds.Add(body.Prop!.Kind);
                world.Paint[tableId]=body;
            }
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
                if(body.Covers(x,y))owner[y*w+x]=tableId;
            return;
        }
        bool checkoutPack=false;
        if(mapBuildings.ShopRoom && locationName=="SeedShop" && tex.Cursors)
        {
            int x=(int)MathF.Round(lo.X)+region.X,y=(int)MathF.Round(lo.Y)+region.Y;
            int u=(int)MathF.Round(xy.X),v=(int)MathF.Round(xy.Y);
            checkoutPack=r==new Vector2(12,0) && s==new Vector2(0,14) && ShopRoomArt.CheckoutPack(x,y,u,v);
            if(r==new Vector2(28,0) && s==new Vector2(0,5) && ShopRoomArt.CheckoutLabel(x,y,u,v))return;
        }
        // The native effects supply captured color without replacing
        // the depth of the furniture or room. The same daylight sprite
        // is used by placed windows and by authored maps.
        if(tex.Cursors && (r==new Vector2(12,0) && s==new Vector2(0,11) && furniture.HearthFlame(lo,xy) ||
            r==new Vector2(41,0) && s==new Vector2(0,67) &&
            Math.Abs(q.Span.X-41)<.01f && Math.Abs(q.Span.Y-67)<.01f &&
            Vector2.DistanceSquared(xy,new(21,1695))<.0001f))return;
        var orchardPiece=tex.Name=="tilesheets/fruittrees"?TreeRelief.Orchard(
            (int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
            (int)MathF.Round(Math.Abs(q.Span.X)),(int)MathF.Round(Math.Abs(q.Span.Y))):TreeRelief.OrchardPiece.Other;
        // The native litter and contact shadow are already in captured RGB.
        if(orchardPiece==TreeRelief.OrchardPiece.Litter)return;
        if(jungle!=null && PaintJungle(q,left,top,right,bottom))return;
        SuspensionSpan? bridgeSpan=null;
        if(tex.Name=="loosesprites/suspensionbridge" && r.Y==0 && s.X==0)
            foreach(var span in spans)
                if(span.Matches(tex.Name,lo.X,lo.Y,hi.X-lo.X,hi.Y-lo.Y,MathF.Round(xy.X),MathF.Round(xy.Y)))
                {bridgeSpan=span;break;}
        var transport=bridgeSpan.HasValue?Design.IslandSuspension:r.Y==0 && s.X==0 && tex.Art!=null
            ?TransportArt.Match(locationName,tex.Name,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
                (int)MathF.Round(hi.X-lo.X),(int)MathF.Round(hi.Y-lo.Y))
            :Design.None;
        var boulder=r.Y==0 && s.X==0 && tex.Art!=null
            ?BoulderRelief.Match(locationName,tex.Name,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
                (int)MathF.Round(hi.X-lo.X),(int)MathF.Round(hi.Y-lo.Y))
            :Boulder.None;
        var officeExhibit=mapBuildings.FieldOffice && tex.Art!=null && r.Y==0 && s.X==0
            ?FieldOfficeArt.Restoration(tex.Name,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
                (int)MathF.Round(hi.X-lo.X),(int)MathF.Round(hi.Y-lo.Y),lo.X+region.X,lo.Y+region.Y):default;
        (Design Design,int Foot) exhibit=(officeExhibit.Design,officeExhibit.Foot);
        if(mapBuildings.Museum && tex.Art!=null && r.Y==0 && s.X==0)
        {
            float x=lo.X+region.X,y=lo.Y+region.Y;
            int col=(int)MathF.Round(x/16),row=(int)MathF.Round(y/16);
            if(Math.Abs(x-col*16)<.01f && Math.Abs(y-row*16)<.01f &&
                museumExhibits.TryGetValue((col,row),out var display) &&
                tex==display.Texture && q.Span.X>0 && q.Span.Y>0 &&
                Math.Abs(xy.X-display.Source.X)<.01f && Math.Abs(xy.Y-display.Source.Y)<.01f &&
                r.X==display.Source.Width && s.Y==display.Source.Height)
                exhibit=(display.Design,(int)MathF.Round(hi.Y)+region.Y+MuseumArt.TableTop);
        }
        int tx=(int)MathF.Round(lo.X/16),ty=(int)MathF.Round(hi.Y/16)-1;
        var cellTile=new Vector2(tx+region.X/16,ty+region.Y/16);
        bool calderaCrownTile=tex.Art!=null && tex.Width==144 && CalderaArt.Sheet(tex.Name) &&
            r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            calderaCrown.TryGetValue(((int)cellTile.X,(int)cellTile.Y),out int crownFrame) &&
            (int)MathF.Round(xy.X)==crownFrame%9*16 && (int)MathF.Round(xy.Y)==crownFrame/9*16;
        bool portalTile=tex.Art!=null && r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            MinePortal.Tile(locationName,tex.Name,(int)cellTile.X,(int)cellTile.Y,
                (int)MathF.Round(xy.X),(int)MathF.Round(xy.Y));
        items.TryGetValue((tx,ty),out var item);
        int anchor=0,depth=0;
        int placed=-1;
        int sign=ScenerySign(q,lo,hi);
        if(sign<0)sign=Sign(q,lo,hi);
        if(sign<0 && objects.TryGetValue((tx,ty),out var objectId) &&
            ((tex.Name.StartsWith("loosesprites/fence") && item?.Fence==true) ||
             (item?.Big==true && tex.Name=="tilesheets/craftables") ||
             (resourceTextures.TryGetValue(objectId,out var resourceTex) && resourceTex==tex)))
            placed=objectId;
        // Gate rails can use an offset 24px quad spanning two tiles.
        if(placed<0 && tex.Name.StartsWith("loosesprites/fence"))
        {
            float best=25;
            foreach(var cell in world.Fences.Values)
            {
                float dist=Math.Abs(cell.X-(lo.X+hi.X)*.5f)+Math.Abs(cell.Y-(hi.Y-7));
                if(dist<best){best=dist;placed=cell.Owner;}
            }
        }
        var kind=Classify(tex.Name,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),hi.Y-lo.Y,tx,ty,item);
        if(r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && (uint)tx<(w+15)/16 && (uint)ty<(h+15)/16 &&
            ((shoreReview || world.Tidal?.ContainsKey(ty*((w+15)/16)+tx)==true) &&
                tex.Name.StartsWith("maps/") && tex.Name!="maps/springobjects" ||
             coast.TryGetValue(ty*((w+15)/16)+tx,out var edge) &&
             (ShoreDraw(edge.Art) || ShoreDraw(edge.Cap))))
            kind=Kind.Ground;
        // Keep the native backing clean below a separately animated
        // fall. Only unmatched animation layouts need the baked paint.
        if(r==new Vector2(16,0) && s==new Vector2(0,16) &&
            MathF.Abs(q.Span.X-16)<.01f && MathF.Abs(q.Span.Y-16)<.01f && tex.Art is { } flow &&
            FlowPaint(tex.Name,(int)cellTile.X,(int)cellTile.Y,(int)xy.X,(int)xy.Y))
        {
            if(world.Fall!=null)return;
            int u0=(int)xy.X-(int)lo.X,v0=(int)xy.Y-(int)lo.Y;
            var tint=q.Tint;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                var c=flow[(y+v0)*tex.Width+x+u0];
                if(c.A==0)continue;
                int i=y*w+x;
                var paint=tint==Color.White?c:new Color(c.R*tint.R/255,c.G*tint.G/255,
                    c.B*tint.B/255,c.A*tint.A/255);
                underlay[i]=ShorePaint.Over(paint.PackedValue,underlay[i]);
            }
            return;
        }
        bool vineWall=r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && VineWallPaint(tx,ty,tex,xy.X,xy.Y);
        if(vineWall || calderaCrownTile)kind=Kind.Ground;
        bool ShoreDraw(ShoreArt? stamp)=>stamp is { } bank && bank.Source==tex &&
            (int)xy.X==bank.Id%bank.Columns*16 && (int)xy.Y==bank.Id/bank.Columns*16;
        if(locationName=="Desert" && r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            DesertPond.Draw(tex.Name,xy.X,xy.Y))kind=Kind.Ground;
        // Match the crop at this tile as well as its art. That keeps custom
        // crop sheets and trellises distinct from decorations on the map.
        SpriteProfiles.CropForm cropForm=default;
        if(hi.X-lo.X<=32 && hi.Y-lo.Y<=48 &&
            crops.TryGetValue((tx,ty),out var crop) && SameCropTexture(tex.Name,crop.Sheet))
        {
            kind=crop.Raised?Kind.Trellis:Kind.Plant;
            cropForm=crop.Profile;
        }
        if(resourceClumps.TryGetValue((tx,ty),out var clump) &&
            Math.Abs(hi.X-lo.X-clump.Width)<.01f && Math.Abs(hi.Y-lo.Y-clump.Height)<.01f)
        {
            int u=(int)MathF.Round(xy.X),v=(int)MathF.Round(xy.Y);
            bool matches=clump.Asset!=null
                ?tex.Name==clump.Asset && u==clump.Source.X && v==clump.Source.Y
                :tex.Name=="maps/springobjects" && u/16+tex.Width/16*(v/16)==clump.Tile;
            if(matches)kind=clump.Kind;
        }
        if(sign>=0)kind=Kind.Decor;
        if(!kind.HasValue || mapBuildings.Summit && item==null && placed<0 && SummitArt.Overlay(tex.Name))return;
        var pondLayer=PondLayer(tex.Name,xy,lo,hi);
        var k=pondLayer.HasValue?Kind.Prop:sign>=0?Kind.Decor:placed>=0?kinds[placed]:
            transport!=Design.None?Kind.Transport:boulder!=Boulder.None?Kind.Rock:exhibit.Design!=Design.None?Kind.Prop:kind.Value;
        var furnishing=sign<0 && placed<0?furniture.Match(tex,lo,xy,q.Span):null;
        if(furnishing is { } placedFurniture)
            k=placedFurniture.Design==Design.None?Kind.Paving:Kind.Furniture;
        bool transient=live && (sign>=0 && !world.ScenerySigns.Contains(sign) || placed<0 && item?.Loose==tex);
        // Beach and custom tilesheets can use different texture names.
        // A matching Back tile is a floor, not an upright 16px decoration.
        bool mineFloor=false;
        bool proceduralMine=dungeonWalls && !fixedCave;
        if((k==Kind.Decor || (fixedCave || dungeonWalls || mapBuildings.MineLobby) && k==Kind.Ridge ||
            proceduralMine && k is Kind.Ground or Kind.Paving) &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && r.Y==0 && s.X==0)
        {
            int width=(w+15)/16;
            if((uint)tx<width && (uint)ty<(h+15)/16 &&
                floors[ty*width+tx] is {Columns:>0} floor &&
                Terrain.MatchesBack(tex.Name,floor.Sheet,floor.Columns,floor.Tile,
                    lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y))
            {
                k=Kind.Ground;
                mineFloor=proceduralMine;
            }
        }
        // The broken and repaired sand abutments are walkable paint.
        if(k==Kind.Decor && locationName=="Beach" && (uint)tx<(w+15)/16 && (uint)ty<(h+15)/16 &&
            floors[ty*((w+15)/16)+tx] is {Columns:17} beach && BeachPierArt.Sheet(tex.Name) &&
            BeachPierArt.DryBridge(beach.Tile,(int)xy.X/16+17*((int)xy.Y/16)) &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && r.Y==0 && s.X==0)
            k=Kind.Ground;
        if(k==Kind.Decor && mapBuildings.FestivalGround(tex.Name,(int)cellTile.X,(int)cellTile.Y,
            lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y))
            k=Kind.Ground;
        if(k==Kind.Decor && mapBuildings.WaterPaint(tex.Name,(int)cellTile.X,(int)cellTile.Y,
            lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y))return;
        var landmark=(k is (Kind.Decor or Kind.Ground or Kind.Paving or Kind.Canopy or Kind.Fence) ||
            (Standard || mapBuildings.Sewer || mapBuildings.Tunnel || dungeonWalls) && k==Kind.Ridge) &&
            tex.Art!=null && sign<0 && placed<0 && !transient &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && r.Y==0 && s.X==0
            ?mapBuildings.Match(tex.Name,(int)cellTile.X,(int)cellTile.Y,
                lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y):null;
        if(checkoutPack)landmark=new(Design.MapShopCheckout,48,272,144,304);
        // The little grass clumps above Town's stairs can be the entire
        // Back tile. Hiding their model in review must retain the turf.
        if(terrainOnly && landmark is { Design:Design.TownTuft or Design.TownBloom or Design.TownSeed } &&
            (uint)tx<(w+15)/16 && (uint)ty<(h+15)/16 &&
            floors[ty*((w+15)/16)+tx] is {Columns:>0} turf &&
            Terrain.MatchesBack(tex.Name,turf.Sheet,turf.Columns,turf.Tile,
                lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y))
        {
            k=Kind.Ground;
            landmark=null;
        }
        if(landmark is {Design:Design.MapWizardRoomRune})
        {
            // The drawn ritual outline lies on the board floor.
            k=Kind.Ground;
            landmark=null;
        }
        if(landmark is { } siteModel)
            k=siteModel.Design switch
            {
                Design.MapWreck or Design.MapGorgeWest or Design.MapGorgeEast or Design.MapLimousine or Design.MapMarketVan=>Kind.Transport,
                Design.MapTheaterSign or Design.MapTrafficCone=>Kind.Prop,
                Design.MapMineCart=>Kind.Transport,
                _ when MineLobbyArt.Model(siteModel.Design) || DungeonArt.Model(siteModel.Design)=>Kind.Prop,
                Design.MapSummitGateRock or Design.MapFarmStatue or Design.MapFarmStump or Design.MapFarmFlowers or Design.MapTrailBox or
                Design.MapCampTent or Design.MapTrailPost or Design.MapPorchTable or Design.MapRailCart or Design.MapFareMeter=>Kind.Prop,
                _ when BeachPierArt.Model(siteModel.Design)=>Kind.Prop,
                _ when SewerArt.Model(siteModel.Design) || TunnelArt.Model(siteModel.Design) || SummitArt.Model(siteModel.Design) || GuildArt.Model(siteModel.Design) || FieldOfficeArt.Model(siteModel.Design) || RailStationArt.Model(siteModel.Design) || MuseumArt.Model(siteModel.Design) || ShopRoomArt.Model(siteModel.Design) || SaloonArt.Model(siteModel.Design) || AnimalRoomArt.Model(siteModel.Design) || TradesRoomArt.Model(siteModel.Design) || (GlassRoomArt.Model(siteModel.Design) || HutchHardware.Model(siteModel.Design)) || ScienceRoomArt.Model(siteModel.Design) || CenterRoomArt.Model(siteModel.Design) || WizardRoomArt.Model(siteModel.Design)=>Kind.Prop,
                Design.KitchenSide or Design.KitchenBack=>Kind.Prop,
                Design.MapCalderaForge=>Kind.Machine,
                Design.MarketFloatLantern=>Kind.Prop,
                _ when MarketArt.IsBoat(siteModel.Design)=>Kind.Transport,
                Design.TownPebble=>Kind.Rock,
                _ when PublicScenery.IsModel(siteModel.Design) || TownStreet.Fixture(siteModel.Design)=>Kind.Prop,
                Design.MapSwampTree or Design.MapSwampSapling or Design.MapWitchCauldron or
                Design.MapWitchShrineLeft or Design.MapWitchShrineCenter or Design.MapWitchShrineRight=>Kind.Prop,
                _ when IceFestivalArt.Model(siteModel.Design) || FlowerFestivalArt.Model(siteModel.Design) || TownFestivalArt.Model(siteModel.Design)=>Kind.Prop,
                _ when MazeArt.Model(siteModel.Design) || ManorRoomArt.Model(siteModel.Design)=>Kind.Prop,
                Design.MapFestivalWagon=>Kind.Transport,
                Design.MapFestivalPig or Design.MapFestivalCotSide or Design.MapFestivalCotFront=>Kind.Prop,
                Design.MapPamPlanter or Design.MapPamChair or Design.MapMarketBin or
                Design.MapMarketClosedSign or Design.MapDogBowl=>Kind.Prop,
                Design.MapRaccoonStump=>Kind.Prop,
                Design.MapWizardTower or Design.MapRanchSilo=>Kind.Silo,
                Design.MapSpa=>Kind.Glasshouse,
                Design.MapRanchWing or Design.MapRanchStable=>Kind.Barn,
                Design.MapDesertPillar=>Kind.Post,
                Design.MapDesertRibHigh or Design.MapDesertRibLow or Design.MapDesertSkull=>Kind.Rock,
                _=>DesertArt.IsModel(siteModel.Design)?Kind.Prop:Kind.House
            };
        if(landmark==null && locationName=="Caldera" && r.X==16 && s.Y is >0 and <=16 && r.Y==0 && s.X==0 &&
            CalderaArt.MoltenTile(tex.Name,(int)MathF.Floor(xy.X/16),(int)MathF.Floor(xy.Y/16)))
            k=Kind.Ground;
        bool gorgeDeck=landmark is { } deckSite && GorgeBridge.Model(deckSite.Design);
        bool guildMatteTile=mapBuildings.Guild && GuildArt.Sheet(tex.Name) && xy.X<1 && xy.Y<1;
        bool museumMatteTile=mapBuildings.Museum && MuseumArt.Interior(tex.Name);
        bool shopTile=mapBuildings.ShopRoom && (GuildArt.Sheet(tex.Name) || ShopRoomArt.Secondary(tex.Name));
        bool wizardTile=mapBuildings.WizardRoom && (GuildArt.Sheet(tex.Name) || ShopRoomArt.Secondary(tex.Name));
        bool centerTile=mapBuildings.CenterRoom && GuildArt.Sheet(tex.Name);
        bool fieldMatteTile=mapBuildings.FieldOffice && FieldOfficeArt.Sheet(tex.Name);
        bool glassRoomTile=mapBuildings.GlassRoom && GuildArt.Sheet(tex.Name);
        bool tradeRoomTile=mapBuildings.TradeRoom && (GuildArt.Sheet(tex.Name) || ShopRoomArt.Secondary(tex.Name));
        bool animalRoomTile=mapBuildings.AnimalRoom && AnimalRoomArt.Sheet(tex.Name);
        if(animalRoomTile && landmark==null &&
            (int)MathF.Round(xy.X/16)+AnimalRoomArt.Columns*(int)MathF.Round(xy.Y/16) is 46 or 47)
            k=Kind.Ground;
        bool scienceExtra=mapBuildings.ScienceRoom && ShopRoomArt.Secondary(tex.Name);
        bool scienceTile=scienceExtra || mapBuildings.ScienceRoom && GuildArt.Sheet(tex.Name);
        if(scienceExtra && landmark==null &&
            ScienceRoomArt.FlatExtra((int)MathF.Round(xy.X/16)+32*(int)MathF.Round(xy.Y/16)))k=Kind.Ground;
        bool saloonTile=mapBuildings.Saloon && (SaloonArt.Primary(tex.Name) || SaloonArt.Secondary(tex.Name));
        var guildSide=landmark is { } rimSite && GuildArt.Side(rimSite.Design)?rimSite.Design:Design.None;
        bool summitTile=mapBuildings.Summit && SummitArt.Sheet(tex.Name) && r.X==16 && s.Y==16 && r.Y==0 && s.X==0;
        var summitProp=landmark is { } summitSite && SummitArt.Model(summitSite.Design)?summitSite.Design:Design.None;
        Cutout? shape=null;
        int tile=(int)MathF.Round(xy.X/16)+25*(int)MathF.Round(xy.Y/16);
        int tile16=(int)MathF.Round(xy.X/16)+16*(int)MathF.Round(xy.Y/16);
        int tileColumns=(w+15)/16;
        if(volcano && k==Kind.Water && (uint)tx<tileColumns && (uint)ty<(h+15)/16 &&
            tileData[ty*tileColumns+tx].Molten)return;
        bool islandTile=tex.Art!=null && tex.Width==32*16 && IslandArt.IsSheet(tex.Name) &&
            r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && (uint)tx<tileColumns && (uint)ty<(h+15)/16;
        var cavernTile=islandTile?tileData[ty*tileColumns+tx]:default;
        int cavernIndex=(int)MathF.Round(xy.X/16)+32*(int)MathF.Round(xy.Y/16);
        var cavernShrub=cavernTile.IslandCavernShrub?IslandCavern.Shrub(cavernIndex,tx,ty):null;
        var shorePalm=cavernTile.IslandShore?IslandNortheast.Palm(cavernIndex,tx,ty,region.X/16,region.Y/16):null;
        bool southeast=locationName=="IslandSouthEast";
        bool islandFarm=islandFarmLayout && tex.Width==512 && tex.Name.EndsWith("_island_tilesheet_1",StringComparison.Ordinal);
        var orchardGroup=r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && tex.Art!=null && landmark==null &&
            (islandFarm || southeast && islandTile)?MapTree.Island(cavernIndex,tx,ty,southeast):null;
        // The repeated trunks on Back are the fill behind the paired
        // foreground trees. Only the registered pair owns a raised trunk.
        if(orchardGroup is { Row:5 } orchardBorder && ((orchardBorder.X+region.X/16)&1)==0)
        {
            orchardGroup=null;
            k=Kind.Ground;
        }
        if(orchardGroup is { Row:13 })shorePalm=orchardGroup;
        bool shoreLip=cavernTile.IslandShore && IslandNortheast.SandLip(cavernIndex);
        if(shoreLip)k=Kind.Ground;
        bool cavernStone=cavernTile.IslandCavern && IslandCavern.Stone(cavernIndex);
        bool cavernVine=cavernTile.IslandCavern && !shorePalm.HasValue && IslandCavern.Attached(cavernIndex);
        if(cavernShrub.HasValue || shorePalm.HasValue || orchardGroup.HasValue)k=Kind.Canopy;
        if(cavernStone)
        {
            k=Kind.Ridge;
            world.CavernPaint??=new bool[w*h];
        }
        bool pier=tex.Art!=null && (uint)tx<tileColumns && (uint)ty<(h+15)/16 &&
            tileData[ty*tileColumns+tx].BeachPier && floors[ty*tileColumns+tx] is {Columns:BeachPierArt.Columns} deckFloor &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && r.Y==0 && s.X==0 &&
            Terrain.MatchesBack(tex.Name,deckFloor.Sheet,deckFloor.Columns,deckFloor.Tile,lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y);
        bool desertTileDraw=locationName=="Desert" && landmark==null && tex.Art!=null &&
            r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && (uint)tx<tileColumns && (uint)ty<(h+15)/16;
        bool desertAtlas=desertTileDraw && DesertCliff.Sheet(tex.Name);
        var desertTile=desertTileDraw?tileData[ty*tileColumns+tx]:default;
        bool sewerWater=mapBuildings.Sewer && tex.Art!=null && (uint)tx<tileColumns && (uint)ty<(h+15)/16 &&
            tileData[ty*tileColumns+tx].SewerChannel && floors[ty*tileColumns+tx] is {Columns:SewerArt.Columns} floorSewer &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && r.Y==0 && s.X==0 &&
            Terrain.MatchesBack(tex.Name,floorSewer.Sheet,floorSewer.Columns,floorSewer.Tile,lo.X,lo.Y,xy.X,xy.Y,q.Span.X,q.Span.Y);
        bool desertFace=desertAtlas && (desertTile.DesertToe!=0 && DesertCliff.Course(tile16) ||
            desertTile.DesertNorth && (DesertCliff.NorthRock(tile16) ||
                tx+region.X/16<10 && DesertCliff.WestRock(tile16)) ||
            desertTile.DesertSouth && DesertCliff.SouthRock(tile16) ||
            desertTile.DesertMesa && DesertCliff.MesaRock(tile16));
        if(desertTile.DesertMesa && tex.Name=="maps/deserttiles_extended" &&
            DesertCliff.MesaCarving(tx+region.X/16,ty+region.Y/16,
                (int)MathF.Round(xy.X/16)+3*(int)MathF.Round(xy.Y/16)))k=Kind.Ground;
        if(desertTile.DesertRim &&
            DesertCliff.FossilRim(tx+region.X/16,ty+region.Y/16,tile16))k=Kind.Ground;
        if(desertFace)
        {
            if(world.Rock==null && tex.Art is { } stoneArt && tex.Width==256 && tex.Height>=160)
            {
                world.Rock=new uint[16*32];
                for(int row=0;row<32;row++)
                for(int col=0;col<16;col++)
                    world.Rock[row*16+col]=stoneArt[(8*16+row)*tex.Width+8*16+col].PackedValue | 0xff000000u;
            }
            k=Kind.Ground;
        }
        if(locationName=="IslandEast" && landmark==null && tex.Art!=null && r.X==16 && s.Y==16 &&
            r.Y==0 && s.X==0 && IslandArt.IsSheet(tex.Name) &&
            (uint)tx<tileColumns && (uint)ty<(h+15)/16)
        {
            var step=tileData[ty*tileColumns+tx];
            int mapX=tx+region.X/16,mapY=ty+region.Y/16;
            int index=(int)MathF.Round(xy.X/16)+32*(int)MathF.Round(xy.Y/16);
            if(step.TreehouseTread && (IslandTreehouseArt.LowerStep(mapX,mapY,index) ||
                IslandTreehouseArt.Step(mapX,mapY,index) || index==125+mapX-21))
                k=Kind.Wood;
            else if(step.TreehouseWall && IslandTreehouseArt.StairWall(mapX,mapY,index))
            {
                if(world.Rock==null && tex.Width==512 && tex.Height>=96)
                {
                    world.Rock=new uint[16*32];
                    // The two complete brick courses omit the two clear
                    // edge pixels from the exposed retaining material.
                    for(int row=0;row<32;row++)
                    for(int col=0;col<16;col++)
                        world.Rock[row*16+col]=tex.Art[(64+row)*tex.Width+450+col*14/16].PackedValue;
                }
                k=Kind.Ground;
            }
        }
        bool outdoorSheet=tex.Name.StartsWith("maps/") && tex.Name.EndsWith("outdoorstilesheet");
        bool outdoors=Standard && outdoorSheet;
        bool outdoorTile=outdoorSheet && tex.Width==400 && r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            (uint)tx<tileColumns && (uint)ty<(h+15)/16;
        if(backwoods && outdoorTile && tex.Art!=null &&
            BackwoodsPortal.Keystone((int)cellTile.X,(int)cellTile.Y,tile))
        {
            world.PortalStone=new uint[256];
            for(int j=0;j<256;j++)
                world.PortalStone[j]=tex.Art[(66*16+j/16)*400+2*16+j%16].PackedValue;
        }
        var sideTile=outdoorTile?tileData[ty*tileColumns+tx]:default;
        bool trailStone=sideTile.IslandTrailReturn && tile is 394 or 419 or 444 ||
            sideTile.IslandEastReturn && IslandNortheast.GrassReturn((int)cellTile.X,(int)cellTile.Y,tile);
        var mountainTree=r.X==16 && s.Y==16 && r.Y==0 && s.X==0
            ?MountainCanopy(tex,(int)cellTile.X,(int)cellTile.Y,xy.X,xy.Y):null;
        var townTree=r.X==16 && s.Y==16 && r.Y==0 && s.X==0
            ?TownCanopy(tex,(int)cellTile.X,(int)cellTile.Y,xy.X,xy.Y):null;
        if(mountainTree.HasValue || townTree.HasValue)k=Kind.Canopy;
        // A matched landmark (including a complete timber enclosure)
        // owns its stamps. Never emit a second set of posts for it.
        var farmFence=landmark==null && outdoorsMap && outdoorTile?terrain.FarmFence(tile,tx,ty):null;
        if(terrainOnly && (farmFence.HasValue || k is not (Kind.Ground or Kind.Paving or Kind.Water or Kind.Ridge or Kind.Wood) ||
            outdoors && (tile is 411 or 835 or 860 or 885 || tile==436 && terrain.FenceReturn(tile,tx,ty).HasValue)))return;
        if(farmFence is { } farmRail)
        {
            k=Kind.Fence;
            int cx=tx*16+8,cy=farmRail.Row*16+24;
            if(!world.Fences.TryGetValue((cx,cy),out var cell))
            {
                placed=kinds.Count;
                kinds.Add(k);
                uint ink=tex.Art is { } railInk?railInk[(14*16+12)*tex.Width+9*16+3].PackedValue:0xff31527au;
                world.Fence(new(placed,cx,cy,farmRail.Links,false,false,ink,NativeWood:true,MapWood:true,
                    MapFrame:terrain.PostFrame(tx,farmRail.Row),
                    FloorY:FenceCell.FloorRow(terrainSprites,tx+region.X/16,farmRail.Row+region.Y/16,region.Y)));
            }
            else placed=cell.Owner;
        }
        else if(!terrainOnly && backwoods && outdoorSheet && terrain.FenceReturn(tile,tx,ty) is { } turn)
        {
            k=Kind.Fence;
            int cx=tx*16+8,cy=turn.Start*16+30;
            if(!world.Fences.TryGetValue((cx,cy),out var cell))
            {
                placed=kinds.Count;kinds.Add(k);
                if(world.RailPaint==null && tex.Art!=null && tex.Width==400 && tex.Height>=256)
                {
                    world.RailPaint=new uint[16*32];
                    for(int v=0;v<32;v++)
                    for(int u=0;u<16;u++)
                        world.RailPaint[v*16+u]=tex.Art[(14*16+v)*tex.Width+8*16+u].PackedValue;
                }
                uint ink=world.RailPaint?[16*10+3]??0xff36497au;
                world.Fence(new(placed,cx,cy,Links.None,false,false,ink,(turn.End-turn.Start-1)*16));
            }
            else placed=cell.Owner;
        }
        else if(!terrainOnly && outdoorSheet && (railBluff || backwoods))
        {
            int? pair=terrain.FenceFoot(tile,tx,ty);
            if(pair.HasValue || (railBluff || backwoods) && RailBluff.FenceTile(tile))
            {
                // A complete rail shares a foot across both painted rows.
                // At a cut end the one visible row still retains its holes.
                k=Kind.Railing;
                ty=pair??ty;
                if(!railings.TryGetValue((tx,ty),out shape))
                    railings.Add((tx,ty),shape=new Cutout(tx*16+8,(ty+1)*16,16,pair.HasValue?32:16));
                anchor=shape.Y;
            }
        }
        // The sides of a shelf have no frontal projection. Use a complete
        // stone course from this location's own seasonal outdoor sheet.
        if(outdoorsMap && outdoorSheet && world.Rock==null && tex.Art!=null && tex.Width==400 && tex.Height>=22*16)
        {
            world.Rock=new uint[16*32];
            for(int row=0;row<32;row++)
            for(int col=0;col<16;col++)
                world.Rock[row*16+col]=tex.Art[(19*16+row)*tex.Width+17*16+col].PackedValue | 0xff000000u;
        }
        if(outdoorSheet && world.Rock is { } stoneAtlas && world.RockPaint==null && tile is 492 or 517 &&
            r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && lo.X==(int)lo.X && lo.Y==(int)lo.Y)
            ReadRockPaint(stoneAtlas,tile,(int)lo.X,(int)lo.Y);
        bool rim=outdoors && tile is 412 or 413 or 414 or 415 or 438 or 439;
        bool side=outdoors && MapGeometry.SideTile(tile);
        bool grassEdge=tex.Art!=null && !Standard && outdoorSheet && GrassTurn.Mark(tile)!=0 && r.X==16 && s.Y==16 &&
            r.Y==0 && s.X==0;
        if(k==Kind.Canopy && (mountainTree??townTree?.Tree??cavernShrub??shorePalm??orchardGroup??MapTree.FromTile(tile,tx,ty)) is MapTree group)
        {
            if(!forest.TryGetValue(group,out shape))
            {
                if(mountainTree.HasValue && mountainCanopy is { } canopy)shape=canopy.Paint;
                else if(townTree is { } town)shape=town.Paint;
                else
                {
                    if(!treeAlpha.TryGetValue(tex,out var alpha) && tex.Art!=null)
                        treeAlpha[tex]=alpha=Array.ConvertAll(tex.Art,c=>c.A);
                    var art=tex.Art;
                    shape=group.Make(h,0,alpha,tex.Width,art!=null?i=>art[i].PackedValue:null);
                    if(shape.Accent==GroundAccent.Flower && tile is 257 or 307 &&
                        Terrain.MapAsset(tex.Name).Equals("winter_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                        shape.Accent=GroundAccent.Snow;
                }
                forest.Add(group,shape);
                if(shorePalm.HasValue)
                {
                    shape.CliffRoot=true;
                    shape.AnchorX=shape.Left+(group.Column==21?shape.Width-2:1);
                }
            }
            tx=shape.X;ty=shape.Y;
            anchor=shape.Y;
        }
        if(k is Kind.Seedling or Kind.Tree && trees.TryGetValue(Root(q),out shape))
        {
            k=Kind.Tree;
            (tx,ty)=Root(q);
            anchor=shape.Y;
            if(r==new Vector2(WildTreeGeometry.Width,0) && s==new Vector2(0,WildTreeGeometry.Height) &&
                q.Origin==new Vector2(shape.X-WildTreeGeometry.Width/2,shape.Y-WildTreeGeometry.Height))
                shape.WildTree=WildTreeGeometry.Match(tex.Name,tex.Width,tex.Height,(int)xy.X,(int)xy.Y,
                    (int)Math.Abs(q.Span.X),(int)Math.Abs(q.Span.Y),q.Span.X<0);
        }
        if(k==Kind.FruitTree && orchardPiece is TreeRelief.OrchardPiece.Crown or TreeRelief.OrchardPiece.Trunk)
        {
            var (rootX,rootY)=Root(q);
            // FruitTree draws the crown one tile above the separately
            // drawn trunk. The two planes share the planted tile.
            var root=(rootX,rootY+(orchardPiece==TreeRelief.OrchardPiece.Crown?1:0));
            if(orchardTrees.TryGetValue(root,out var orchard))
            {
                shape=orchard;
                (tx,ty)=root;
                anchor=orchard.Y;
                if(orchardPiece==TreeRelief.OrchardPiece.Crown &&
                    r==new Vector2(OrchardGeometry.Width,0) && s==new Vector2(0,64) &&
                    q.Origin==new Vector2(orchard.X-OrchardGeometry.Width/2,orchard.Y-OrchardGeometry.Height))
                    orchard.Orchard=OrchardGeometry.Match(tex.Width,tex.Height,(int)xy.X,(int)xy.Y,q.Span.X<0);
            }
        }

        bool fittedTree=k is Kind.Tree or Kind.Canopy && shape?.WildTree.Authored==true;
        SprinklerStyle sprinkler=default;
        Design model=transport;
        bool stencil=false,machineStencil=false;
        bool basket=tex.Name=="maps/springobjects" && tex.Art!=null && r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            CrabBasket.Frame(tex.Width/16,new(xy.X,xy.Y),new(q.Span.X,q.Span.Y)) &&
            crabPots.Any(p=>CrabBasket.Position(new(p.X,p.Y),new(lo.X,lo.Y)));
        if(basket)
        {
            model=Design.CrabPot;
            k=Kind.Prop;
            stencil=machineStencil=true;
        }
        else if(furnishing is { } piece)model=piece.Design;
        else if(tex.Name=="tilesheets/craftables")
        {
            int index=(int)MathF.Round(xy.Y)/32*(tex.Width/16)+(int)MathF.Round(xy.X)/16;
            model=Designs.Craft(index,item?.Name,item?.Chest==true,item?.QualifiedItemId);
            bool wholeFrame=Math.Abs(q.Span.X-16)<.02f && Math.Abs(q.Span.Y-32)<.02f;
            machineStencil=wholeFrame && tex.Art!=null && Builder.AuthoredCraftablePaint(model);
            stencil=machineStencil || wholeFrame && Designs.StencilCraft(index);
        }
        else if(tex.Name=="maps/springobjects" && item!=null && k is Kind.Torch or Kind.Prop)
        {
            model=Designs.Small(item.Name);
            if(model==Design.CrabPot)model=Design.None; // Only the native placed basket can use this fit.
            bool wholeFrame=Math.Abs(Math.Abs(q.Span.X)-16)<.02f && Math.Abs(q.Span.Y-16)<.02f;
            if(FieldBlockArt.Model(model))
                model=wholeFrame?FieldBlockArt.Match(item.QualifiedItemId,tex.Width/16,(int)xy.X,(int)xy.Y):Design.None;
            if(wholeFrame && item.Sprinkler.Native)
            {
                int columns=tex.Width/16,x=(int)xy.X,y=(int)xy.Y;
                if(IrrigationArt.BaseFrame(item.Sprinkler,columns,x,y) || IrrigationArt.MountFrame(item.Sprinkler,columns,x,y))
                {
                    sprinkler=item.Sprinkler;
                    model=sprinkler.Model;
                }
            }
            machineStencil=tex.Art!=null && wholeFrame && (FieldBlockArt.Model(model) || sprinkler.Native);
            stencil=machineStencil;
        }
        else if(k==Kind.Decor && item?.Big==true && hi.X-lo.X<=17 && hi.Y-lo.Y>=16)
            model=Designs.Craft(-1,item.Name,item.Chest,item.QualifiedItemId);
        if(k==Kind.Fence && tex.Name.StartsWith("loosesprites/fence"))
            model=Design.Fence;
        // A painted building may arrive as an unnamed texture. Require
        // both footprint and placement before assigning architecture.
        bool painted=k==Kind.Decor && tex.Name.Length==0 && hi.X-lo.X>=32 && hi.Y-lo.Y>=32;
        // Combine layered farmer clothing, lids, and building attachments.
        if(pondLayer is { } basin)
        {
            model=Design.Pond;
            tx=basin.Left;
            ty=basin.Top;
            anchor=basin.Bottom;
            depth=basin.Height;
        }
        else if(k is Kind.Farmer or Kind.Ground or Kind.Paving or Kind.Water)tx=ty=0;
        else if(painted || tex.Name.StartsWith("buildings/"))
        {
            // Door panels use the same texture as the building. The mill
            // rotor and the farmhouse mailbox have independent draw calls.
            if(!painted && tex.Name!="buildings/fish pond" && (k!=Kind.Prop || tex.Name!="buildings/mill"))
                model=Designs.Building(tex.Name[10..],(int)MathF.Round(xy.Y));
            float center=(lo.X+hi.X)/32+region.X/16;
            float nearest=3.01f;
            foreach(var b in buildings)
            {
                int end=b.Y+b.Height-region.Y/16;
                float diff=Math.Abs(end-hi.Y/16);
                if(center<b.X || center>b.X+b.Width || diff>=nearest)continue;
                if(painted)
                {
                    if(!Designs.FootprintMatches(center,hi.X-lo.X,hi.Y-lo.Y,diff,
                        b.X,b.Width,b.Height))continue;
                    model=Designs.Building(b.Type.ToLowerInvariant(),(int)MathF.Round(xy.Y));
                }
                tx=b.X;ty=end;nearest=diff;
                anchor=end*16;depth=b.Height*16;
            }
            if(painted && model==Design.None){tx=(int)lo.X;ty=(int)lo.Y;}
        }
        else if(k is not (Kind.Chest or Kind.Machine or Kind.Tree or Kind.Canopy or Kind.Railing)){tx=(int)lo.X;ty=(int)lo.Y;}
        bool torchFlame=false;
        if(k==Kind.Torch && (tex.Cursors || tex.Name=="maps/springobjects") && hi.X-lo.X<=8)
            foreach(var light in lights)
            {
                if(lo.X<light.X-4 || hi.X>light.X+5 || lo.Y<light.Y-15 || hi.Y>light.Y-3)continue;
                // The native flame uses a separate animated quad. Its
                // artwork is already in the right screen row; root its
                // depth at the cup so it stays above it when rotated.
                tx=(int)light.X;ty=anchor=(int)light.Y;
                model=Design.None;
                placed=-1;
                torchFlame=true;
                break;
            }
        if(furnishing is {Design:not Design.None} fit)
        {
            tx=fit.Draw.X;
            ty=fit.Draw.Y;
            anchor=fit.Draw.Bottom;
            depth=fit.Depth;
        }
        if(landmark is { } site)
        {
            model=site.Design;
            tx=site.Left-region.X;
            ty=site.Top-region.Y;
            anchor=site.Bottom-region.Y;
        }
        if(exhibit.Design!=Design.None)
        {
            model=exhibit.Design;
            anchor=exhibit.Foot-region.Y;
        }
        if(bridgeSpan is { } seat){tx=seat.Left;ty=seat.ArtTop;anchor=seat.Bottom;}
        // Wallpaper is drawn in 16px tiles. Join the native wall columns
        // before assigning ownership so the tiles share a single wall plane.
        IndoorWall.Span? wallSpan=wallpaper!=null && landmark==null && sign<0 && placed<0 &&
            furnishing==null && r==new Vector2(16,0) && s==new Vector2(0,16) &&
            MathF.Abs(lo.X+region.X-cellTile.X*16)<.01f &&
            MathF.Abs(lo.Y+region.Y-cellTile.Y*16)<.01f
            ?wallpaper.Match(tex.Name,(int)cellTile.X,(int)cellTile.Y,xy.X,xy.Y):null;
        // Animal feed tiles contain both upright wall paint and boards.
        // Route each part to its own plane, including the mixed corners.
        int feedWall=-1;
        if(AnimalRoomArt.Trough(model) &&
            wallpaper?.Match(tex.Name,(int)cellTile.X,(int)cellTile.Y,xy.X,xy.Y) is { } rear)
            feedWall=RoomPanel(rear);
        var border=wallSpan==null && wallpaper!=null && landmark==null && furnishing==null &&
            sign<0 && placed<0 && r==new Vector2(16,0) && s==new Vector2(0,16) &&
            MathF.Abs(lo.X+region.X-cellTile.X*16)<.01f && MathF.Abs(lo.Y+region.Y-cellTile.Y*16)<.01f
            ?wallpaper.Border(tex.Name,(int)cellTile.X,(int)cellTile.Y,xy.X,xy.Y):default;
        if(border.Underlay)
        {
            k=border.Trim.HasValue?Kind.Prop:Kind.Ground;
            model=Design.None;
            tx=(int)MathF.Round(lo.X);ty=(int)MathF.Round(lo.Y);
        }
        if(wallSpan is { } wall)
        {
            k=Kind.Prop;model=Design.RoomWall;
            tx=wall.Left-region.X;ty=wall.Top-region.Y;anchor=wall.Bottom-region.Y;
            depth=1;
        }
        int id=sign>=0?sign:placed;
        if(border.Trim is { } cap)
        {
            id=RoomCap(tx,ty,cap);
            shape=world.Paint[id];
        }
        else if(wallSpan is { } wallKey)id=RoomPanel(wallKey);
        else if(exhibit.Design!=Design.None || FarmKitchen.Model(model) || TownStreet.Fixture(model) || AnimalRoomArt.Model(model) || TradesRoomArt.Model(model) || (GlassRoomArt.Model(model) || HutchHardware.Model(model)) || ScienceRoomArt.Model(model) || WizardRoomArt.Model(model) || MazeArt.Model(model))
        {
            if(!restorations.TryGetValue((model,tx,ty),out id))
            {
                restorations.Add((model,tx,ty),id=kinds.Count);
                kinds.Add(k);
            }
        }
        else if(id<0 && !parts.TryGetValue((k,tx,ty),out id))
        {
            parts.Add((k,tx,ty),id=kinds.Count);kinds.Add(k);
        }
        // Keep the first native draw for each assembled prop. Ground is
        // shared across cells and uses the map's actual layer at the pin.
        if(id>0 && k is not (Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Ridge) && tex.Name.Length>0)
            reviewSources.TryAdd(id,new(tex.Name,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
                (int)MathF.Round(Math.Abs(q.Span.X)),(int)MathF.Round(Math.Abs(q.Span.Y))));
        if(model is Design.MapTradeTank or Design.MapCenterTank || GlassRoomArt.Frame(model))
            world.FixtureGlazing.Add(id);
        if(pondLayer is { } pondBounds)
        {
            if(!world.Paint.TryGetValue(id,out shape))
                world.Paint[id]=shape=new Cutout(pondBounds.Center.X,pondBounds.Bottom,80,80);
            silhouettes[id]=pondBounds;
        }
        if(stencil)
        {
            world.StencilOwners.Add(id);
            if(!world.Paint.TryGetValue(id,out shape))
            {
                var bounds=sprinkler.Native?new Rectangle(tx*16,ty*16-sprinkler.Lift,16,sprinkler.PaintHeight):
                    new Rectangle((int)MathF.Round(lo.X),(int)MathF.Round(lo.Y),16,
                        model==Design.CrabPot || FieldBlockArt.Model(model)?16:32);
                world.Paint[id]=shape=new Cutout(bounds.Center.X,bounds.Bottom,bounds.Width,bounds.Height);
                if(PlanterArt.Model(model) || DisplayArt.Sloth(model) || NativeUtilityFixtures.Model(model) || CurioFigures.Model(model) || model==Design.Bonfire || basket)silhouettes[id]=bounds;
            }
        }
        if(shape!=null && k is Kind.Tree or Kind.Canopy or Kind.FruitTree or Kind.Railing)shape.ProxyOwner=id;
        if((mountainTree.HasValue || townTree.HasValue) && shape!=null)
            silhouettes[id]=new(shape.Left,shape.Y-shape.Height,shape.Width,shape.Height);
        if(wallSpan.HasValue)shape=world.Paint[id];
        if(cavernShrub.HasValue || shorePalm.HasValue)(world.CavernPlants??=new()).Add(id);
        if(townTree is { } planting)
            (world.TownPlants??=new())[id]=planting.Tree.Width switch
                {4=>"town:Tree",3=>"town:Shrub",_=>"town:Bush"};
        if(furnishing is {Design:not Design.None} decorated)
        {
            turns[id]=decorated.Turn;
            furnitureFeet[id]=decorated.Foot;
            if(decorated.ScreenLit)world.ActiveScreens.Add(id);
            if(decorated.IndoorPlant is { } plant)
            {
                world.IndoorPlants.TryAdd(id,plant);
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Bed is { } layout && tex.Art is { } bedInk && !world.Beds.ContainsKey(id))
            {
                var source=decorated.Source;
                world.Beds.Add(id,new BedArt(layout,source.Width,
                    (x,y)=>bedInk[(source.Y+y)*tex.Width+source.X+x].PackedValue));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Bookcase is { } shelves && tex.Art is { } shelfInk && !world.Bookcases.ContainsKey(id))
            {
                var source=decorated.Source;
                world.Bookcases.Add(id,new BookcaseArt(shelves,
                    (x,y)=>shelfInk[(source.Y+y)*tex.Width+source.X+x].PackedValue));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Dresser is { } dresser && tex.Art is { } dresserInk && !world.Dressers.ContainsKey(id))
            {
                var source=decorated.Source;
                int start=(source.Y*tex.Width)+source.X-DresserLayout.Offset(decorated.Turn);
                world.Dressers.Add(id,new DresserArt(dresser,decorated.Turn,
                    (x,y)=>dresserInk[start+y*tex.Width+x].PackedValue));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Upholstery is { } cushions && tex.Art is { } cushionInk && !world.Upholstered.ContainsKey(id))
            {
                var source=decorated.Source;
                int start=source.Y*tex.Width+source.X-cushions.Offset(decorated.Turn);
                world.Upholstered.Add(id,new UpholsteryArt(cushions,decorated.Turn,
                    (x,y)=>cushionInk[start+y*tex.Width+x].PackedValue));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Aquarium is { } aquarium && tex.Art is { } glassInk && !world.Aquariums.ContainsKey(id))
            {
                var source=decorated.Source;
                world.Aquariums.Add(id,new AquariumArt(aquarium,
                    (x,y)=>glassInk[(source.Y+y)*tex.Width+source.X+x].PackedValue));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Fixture is { } fixture && tex.Art is { } fixtureInk && !world.Fixtures.ContainsKey(id))
            {
                var source=decorated.Source;
                int sampleX=(int)MathF.Round(xy.X);
                if(fixture.Paired && sampleX>=source.Right && sampleX<source.Right+source.Width &&
                    source.Right+source.Width<=tex.Width)
                    source.Offset(source.Width,0);
                Func<int,int,bool>? pane=null;
                if(decorated.WindowPair is { } window)
                    pane=(x,y)=>
                    {
                        int i=(window.Y+y)*tex.Width+window.X+x;
                        return FixtureArt.WindowPane(fixtureInk[i].PackedValue,fixtureInk[i+window.Width].PackedValue);
                    };
                world.Fixtures.Add(id,new FixtureArt(fixture,
                    (x,y)=>fixtureInk[(source.Y+y)*tex.Width+source.X+x].PackedValue,decorated.FixtureLit,pane));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Hearth is { } hearth && tex.Art is { } hearthInk && !world.Hearths.ContainsKey(id))
            {
                var source=decorated.Source;
                world.Hearths.Add(id,new HearthArt(hearth,
                    (x,y)=>hearthInk[(source.Y+y)*tex.Width+source.X+x].PackedValue,decorated.HearthLit));
                silhouettes[id]=decorated.Draw;
            }
            if(decorated.Mount is { } mount)world.WallMounts[id]=mount;
            if(!world.Paint.TryGetValue(id,out shape))
            {
                var draw=decorated.Draw;
                world.Paint[id]=shape=new Cutout(draw.Center.X,draw.Bottom,draw.Width,draw.Height);
            }
        }
        Color[]? stationInk=landmark is { } structure && RailStationArt.Model(structure.Design) &&
            tex.Width==400 && stationReference?.Length==tex.Art?.Length?stationReference:null;
        if(landmark is { } building && !world.Paint.TryGetValue(id,out shape))
        {
            if(MuseumArt.Wall(building.Design) || checkoutPack)
            {
                var bounds=new Rectangle(building.Left-region.X,building.Top-region.Y,
                    building.Right-building.Left,building.Bottom-building.Top);
                world.Paint[id]=shape=new Cutout(bounds.Center.X,bounds.Bottom,bounds.Width,bounds.Height);
                silhouettes[id]=bounds;
            }
            else
            {
                var paintedSite=mapBuildings.Paint(building,region,tex.Art!,tex.Width,stationInk);
                world.Paint[id]=shape=paintedSite.Art;
                silhouettes[id]=paintedSite.Bounds;
                if(mapBuildings.TownFenceTiles(building) is { } stamps)world.TownFenceStamps[id]=stamps;
            }
        }
        if(transport!=Design.None || boulder!=Boulder.None || exhibit.Design!=Design.None)
        {
            int l=bridgeSpan?.Left??(int)MathF.Round(lo.X),t=bridgeSpan?.ArtTop??(int)MathF.Round(lo.Y);
            int spanX=bridgeSpan?.Width??(int)MathF.Round(hi.X-lo.X),spanY=bridgeSpan?.ArtHeight??(int)MathF.Round(hi.Y-lo.Y);
            if(exhibit.Design!=Design.None)spanY=anchor-t;
            if(!world.Paint.TryGetValue(id,out shape))
            {
                world.Paint[id]=shape=new Cutout(l+spanX/2,t+spanY,spanX,spanY);
                if(transport!=Design.None || exhibit.Design!=Design.None || boulder==Boulder.RailClosure)silhouettes[id]=new Rectangle(l,t,spanX,spanY);
            }
        }
        if(tex.Name=="tilesheets/craftables")craftableOwners.Add(id);
        bool millBody=MillAtlas(tex.Name);
        bool rotor=millBody && Builder.MillSail(xy.X,xy.Y,q.Span.X,q.Span.Y);
        if(rotor)anchor=Builder.MillPlane((lo.Y+hi.Y)*.5f);
        bool binBody=model==Design.ShippingBin && Math.Abs(r.X-32)<.02f && Math.Abs(s.Y-32)<.02f;
        bool hutBody=model==Design.Hut && Builder.HutFrame(tex.Name,xy.X,xy.Y,q.Span.X,q.Span.Y) &&
            r==new Vector2(Builder.HutWidth,0) && s==new Vector2(0,Builder.HutHeight);
        int petBowl=Builder.PetBowlModel(model) && tex.Width==96 && tex.Height==128 &&
            r==new Vector2(32,0) && s==new Vector2(0,32)?
            Builder.PetBowlLayer(tex.Name,xy.X,xy.Y,q.Span.X,q.Span.Y):-1;
        bool obeliskBody=Builder.FarmObeliskModel(model) &&
            Builder.ObeliskFrame(tex.Name,xy.X,xy.Y,q.Span.X,q.Span.Y) &&
            r==new Vector2(48,0) && s==new Vector2(0,Builder.ObeliskHeight);
        if((model==Design.Mill || binBody || hutBody || obeliskBody || petBowl>=0) && tex.Art!=null && !world.Paint.TryGetValue(id,out shape))
        {
            int l=(int)MathF.Round(lo.X),t=(int)MathF.Round(lo.Y);
            int width=(int)MathF.Round(hi.X-lo.X),height=(int)MathF.Round(hi.Y-lo.Y);
            world.Paint[id]=shape=new Cutout(l+width/2,t+height,width,height);
            // The lid is measured against the full box canvas, including
            // the one-pixel margin on both sides of the wooden boards.
            if(binBody || hutBody || petBowl>=0)silhouettes[id]=new Rectangle(l,t,width,height);
            if(obeliskBody)silhouettes[id]=new Rectangle(l+2,t,Builder.ObeliskWidth,height);
        }
        if(petBowl==0 && tex.Art is { } bowlSource && !world.PetBowls.ContainsKey(id))
        {
            int row=(int)MathF.Round(xy.Y);
            world.PetBowls.Add(id,new PetBowlPaint((x,y)=>bowlSource[(row+y)*tex.Width+x].PackedValue));
        }
        if(anchor>0)anchors[id]=(anchor,depth);
        if(torchFlame)world.TorchFlames.Add(id);
        if(transient || placed>=0 && k==Kind.Fence)model=Design.None;
        if(petBowl==2)designs[id]=Builder.FilledBowl(model);
        else if(model!=Design.None && sign<0)designs.TryAdd(id,model);
        Sections.Measure? measure=null;
        if(Sections.Useful(model) && hi.X-lo.X<=32 && hi.Y-lo.Y<=48 &&
            !measures.TryGetValue(id,out measure))measures[id]=measure=new();
        bool dungeonTile=dungeonWalls && DungeonSheet(tex.Name) && tex.Width==caveColumns*16 &&
            (!fixedCave || k is Kind.Ground or Kind.Paving or Kind.Ridge);
        var caveBackdrop=dungeonTile?DungeonArt.Backdrop(tex.Name):DungeonBackdrop.Mine;
        bool masteryTile=masteryCave && tex.Width==MasteryCaveArt.Width && MasteryCaveArt.Sheet(tex.Name) &&
            xy.Y<MasteryCaveArt.Height;
        bool mineWall=k==Kind.Ridge && (dungeonTile || mapBuildings.MineLobby && MineLobbyArt.Sheet(tex.Name));
        bool sewerStone=k==Kind.Ridge && mapBuildings.Sewer && SewerArt.Sheet(tex.Name);
        if(mineWall && world.Rock==null && tex.Art is { } mineAtlas && tex.Width==256 && tex.Height>=112)
        {
            world.Rock=new uint[16*32];
            int stoneX=(volcano?5:9)*16,stoneY=(volcano?9:5)*16;
            for(int row=0;row<32;row++)
            for(int col=0;col<16;col++)
            {
                var mineral=mineAtlas[(stoneY+row)*tex.Width+stoneX+col];
                var light=q.Tint;
                world.Rock[row*16+col]=new Color(mineral.R*light.R/255,mineral.G*light.G/255,
                    mineral.B*light.B/255).PackedValue;
            }
        }
        bool meadowStone=tex.Art!=null && tex.Width==16*16 && tex.Name.EndsWith("outdoorstilesheet2") &&
            r.X==16 && s.Y==16 && r.Y==0 && s.X==0 && (uint)tx<tileColumns && (uint)ty<(h+15)/16 &&
            tileData[ty*tileColumns+tx].MeadowCliff && MeadowlandCliffs.Rock(tile16);
        // Read the rock normal detail from the native stamp even when
        // this frame has no entry in the older multi-tile cliff fitter.
        bool spriteRock=terrainSprites.UsesAssets && r.X==16 && s.Y==16 && r.Y==0 && s.X==0 &&
            (tex.Width==400 && tex.Name.EndsWith("outdoorstilesheet") && SpriteTile.Get(new("outdoorsTileSheet",tile)).Front ||
             tex.Width==256 && tex.Name.EndsWith("outdoorstilesheet2") && SpriteTile.Get(new("outdoorsTileSheet2",tile16)).Front);
        bool rock=spriteRock || vineWall || portalTile || trailStone || cavernStone || meadowStone || tex.Name.EndsWith("outdoorstilesheet") && Math.Abs(r.X)==16 &&
            Math.Abs(s.Y)==16 && SpriteProfiles.RockTile(tile);
        bool bridge=tex.Art!=null && tex.Name.EndsWith("outdoorstilesheet") &&
            Math.Abs(r.X)==16 && Math.Abs(s.Y)==16 && Terrain.BridgeTile(tile);
        var wood=FieldWood.Match(k,tex.Name=="maps/springobjects" && q.Span.X==32 && q.Span.Y==32,32,32);
        bool fittedWood=wood!=FieldWoodForm.None;
        bool groundFruit=cropForm is SpriteProfiles.CropForm.GroundFruit or SpriteProfiles.CropForm.Cactus || FieldGrowth.Sculpted(cropForm);
        var shrub=k==Kind.Bush && tex.Art!=null && tex.Width==128 &&
            tex.Name is ("tilesheets/bushes" or "terrainfeatures/bushes") && r.Y==0 && s.X==0 &&
            Math.Abs(r.X-Math.Abs(q.Span.X))<.02f && Math.Abs(s.Y-q.Span.Y)<.02f
            ?ShrubGeometry.Frame((int)MathF.Round(xy.X),(int)MathF.Round(xy.Y),
                (int)MathF.Round(r.X),(int)MathF.Round(s.Y)):default;
        var grass=k==Kind.Grass && tex.Name=="terrainfeatures/grass" && r.Y==0 && s.X==0 &&
            MathF.Abs(r.X-15)<.02f && MathF.Abs(s.Y-20)<.02f &&
            MathF.Abs(MathF.Abs(q.Span.X)-15)<.02f && MathF.Abs(s.Y-q.Span.Y)<.02f
            ?GrassArt.Frame(tex.Width,tex.Height,(int)MathF.Round(xy.X),(int)MathF.Round(xy.Y)):GrassForm.None;
        bool fittedGrass=grass!=GrassForm.None;
        if(fittedGrass)shrub=new(ShrubForm.Pasture,Grass:grass);
        bool fittedShrub=shrub.Authored;
        if(boulder==Boulder.None && k==Kind.Rock && tex.Name=="maps/springobjects" &&
            MathF.Abs(q.Span.X)==q.Span.Y && MathF.Abs(xy.X%16)<.01f && MathF.Abs(xy.Y%16)<.01f)
        {
            int index=(int)xy.X/16+(int)xy.Y/16*(tex.Width/16);
            boulder=FieldStone.Match(index,(int)MathF.Round(q.Span.Y));
        }
        var stamp=tex.Art!=null && (k is Kind.Bush or Kind.Twig or Kind.Brush or Kind.Plant or Kind.Trellis
            or Kind.Grass or Kind.Rock or Kind.Stump or Kind.FallenLog or Kind.GiantCrop || k==Kind.FruitTree && shape==null ||
            k==Kind.Prop && placed>=0 && resourceTextures.ContainsKey(placed))
            ?profiles.Shape(id,fittedGrass?(int)MathF.Ceiling(lo.X-.5f):(int)MathF.Floor(lo.X),
                fittedGrass?(int)MathF.Ceiling(lo.Y-.5f):(int)MathF.Floor(lo.Y),
                fittedGrass?15:(int)MathF.Ceiling(hi.X)-(int)MathF.Floor(lo.X),
                fittedGrass?20:(int)MathF.Ceiling(hi.Y)-(int)MathF.Floor(lo.Y),
                boulder,cropForm,wood,mirrored:q.Span.X<0,shrub:shrub)
            :null;
        if((k==Kind.FruitTree || fittedWood || groundFruit || fittedShrub) && stamp!=null && !world.Paint.TryGetValue(id,out shape))
        {
            shape=new Cutout(stamp.Left+stamp.W/2,stamp.Top+stamp.H,stamp.W,stamp.H);
            world.Paint.Add(id,shape);
        }
        bool preserve=torchFlame || rotor && !live || stamp!=null || model!=Design.None || (!live && k is Kind.Farmer or Kind.Animal) || k is Kind.Grass or Kind.Tree or Kind.Canopy or Kind.FruitTree or Kind.Railing or Kind.Barn or Kind.House or Kind.Stable or Kind.Glasshouse or Kind.Silo
            or Kind.Shed or Kind.Windmill or Kind.Chest or Kind.Box or Kind.Drum or Kind.Machine or Kind.Post;
        if(k is Kind.Ground or Kind.Paving && !preserve && !transient && !portalTile &&
            !rock && !desertFace && !bridge && !pier && !shoreLip && !sewerWater && !fieldMatteTile && !museumMatteTile && !saloonTile && !shopTile && !centerTile && !animalRoomTile && !tradeRoomTile && !glassRoomTile && !scienceTile && !wizardTile && !summitTile && !dungeonTile && !masteryTile && !rim && !side && !grassEdge && shape==null && measure==null &&
            PaintFloor(q,id,left,top,right,bottom))return;
        int lx=right,rx=left,uy=bottom,by=top;
        // A viewport can clip the top or flank of a large building. Fit
        // the complete quad in local coordinates, writing only visible
        // samples. This keeps its ridge fixed when the window moves.
        bool full=transport!=Design.None || boulder!=Boulder.None || fittedWood || groundFruit || fittedShrub || fittedTree || k==Kind.FruitTree && shape!=null || model!=Design.None && hi.X-lo.X<=512 && hi.Y-lo.Y<=512 &&
            (lo.X<0 || lo.Y<0 || hi.X>w || hi.Y>h);
        int x0=full?(int)MathF.Floor(lo.X):left,x1=full?(int)MathF.Ceiling(hi.X):right;
        bool mineProp=MinePropArt.Model(model);
        int y0=full?(int)MathF.Floor(lo.Y):top,y1=full?(int)MathF.Ceiling(hi.Y):bottom;
        for(int y=y0;y<y1;y++)
        for(int x=x0;x<x1;x++)
        {
            float dx=x+.5f-a.X,dy=y+.5f-a.Y;
            float u=(dx*s.Y-dy*s.X)/det,v=(dy*r.X-dx*r.Y)/det;
            if(u<0||v<0||u>=1||v>=1)continue;
            int px=(int)(q.Uv.X+u*q.Span.X),py=(int)(q.Uv.Y+v*q.Span.Y);
            if((uint)px>=tex.Width || (uint)py>=tex.Height)continue;
            var sample=tex.Art?[px+py*tex.Width];
            bool transparent=sample is Color rawInk && (landmark is { } built?
                !MapBuildings.SolidInk(built,y+region.Y,rawInk):
                CapsuleArt.Model(model)?!CapsuleArt.Solid(rawInk.PackedValue):
                mineProp?!MinePropArt.Solid(rawInk.A):
                farmFence.HasValue?rawInk.A!=255:
                Builder.OpaqueCraftable(model)?rawInk.A!=255:
                stamp is {Shrub.NativeGround:true}?!stamp.Shrub.Solid(rawInk.PackedValue):
                !ForageArt.Solid(stamp?.Forage??ForageForm.None,rawInk.A));
            if(bridgeSpan is { } plank && (y<plank.ArtTop || y>=plank.Bottom))continue;
            if(furnishing?.Bed!=null && sample is Color bedPixel && !BedArt.Solid(bedPixel.PackedValue))continue;
            if(furnishing?.Bookcase!=null && sample is Color shelfPixel && !BookcaseArt.Solid(shelfPixel.PackedValue))continue;
            if(furnishing?.Dresser!=null && sample is Color dresserPixel && !DresserArt.Solid(dresserPixel.PackedValue))continue;
            if(furnishing?.Hearth!=null && sample is Color hearthPixel && !HearthArt.SolidInk(hearthPixel.PackedValue))continue;
            if(furnishing?.Fixture!=null && sample is Color fixturePixel && !FixtureArt.Opaque(fixturePixel.PackedValue))continue;
            if(furnishing?.Upholstery!=null && sample is Color cushionPixel && !UpholsteryArt.Solid(cushionPixel.PackedValue))continue;
            if(transport!=Design.None && sample is Color color &&
                !TransportArt.SolidInk(transport,py-(int)MathF.Round(xy.Y),color.R,color.G,color.B,color.A))
                continue;
            if(bridge)profiles.DeckSample(x,y,!transparent);
            if(pier && sample is Color board)
            {
                var ink=tex.Shore?[px+py*tex.Width]??board;
                int index=px/16+BeachPierArt.Columns*(py/16);
                profiles.DeckSample(x,y,!transparent && BeachPierArt.BoardInk(index,ink.R,ink.G,ink.B,ink.A),
                    !transparent && BeachPierArt.SandInk(index,ink.R,ink.G,ink.B,ink.A));
            }
            if(sewerWater && sample is Color wet && SewerArt.WaterInk(wet.R,wet.G,wet.B,wet.A))
                profiles.SewerWet(x,y);
            bool tankGlass=furnishing?.Aquarium!=null && sample is Color glass && glass.A>0 &&
                world.Aquariums.TryGetValue(id,out var aquariumArt) &&
                aquariumArt.Window(x-furnishing.Value.Draw.X,y-furnishing.Value.Draw.Y);
            if(model is Design.MapCenterPipe or Design.MapCenterFloorPipe &&
                sample is Color pipePaint && CenterRoomArt.PipeBackdrop(pipePaint.PackedValue))continue;
            // The outdoor fence has a translucent footprint on its
            // bottom frame. It is already shaded by the individual rails
            // and round posts, so recover the dry paint beneath it.
            if(farmFence.HasValue && sample is Color shade && NativeShadowInk.MapRail(tile,shade.PackedValue))
                (fenceShade??=new()).Add(y*w+x);
            if(transparent && !tankGlass || stamp!=null && OreGeometry.Model(stamp.Boulder) && sample is Color resourceInk &&
                !OreGeometry.Solid(resourceInk.PackedValue))continue;
            bool greenhouseMatte=GlassRoomArt.Frame(model) && sample is Color dark &&
                GlassRoomArt.Backdrop(dark.R,dark.G,dark.B);
            if(model==Design.MapWizardRoomBasementFront && (py&15)<WizardRoomArt.BasementFrontTop)
                continue;
            if(guildSide!=Design.None && GuildArt.SideMatte(guildSide,px&15) ||
                WizardRoomArt.Trim(model) && sample is Color borderInk &&
                !WizardRoomArt.TrimInk(model,px&15,borderInk.R,borderInk.G,borderInk.B) ||
                guildMatteTile && sample is Color trim && GuildArt.Matte(trim.R,trim.G,trim.B) ||
                fieldMatteTile && sample is Color blank && FieldOfficeArt.Matte(blank.R,blank.G,blank.B) ||
                museumMatteTile && sample is Color empty && MuseumArt.Matte(empty.R,empty.G,empty.B) ||
                (saloonTile || shopTile || centerTile || animalRoomTile || tradeRoomTile || glassRoomTile || scienceTile || wizardTile) && sample is Color voidInk && GuildArt.Matte(voidInk.R,voidInk.G,voidInk.B) ||
                greenhouseMatte)
            {
                if(x>=left && x<right && y>=top && y<bottom)
                {
                    int index=y*w+x;
                    world.OrbitMatte![index]=true;
                    if(greenhouseMatte && sample is Color matteInk)shape?.Paint(x,y,matteInk.PackedValue);
                    owner[index]=0;
                    if(actors!=null)actors[index]=false;
                }
                continue;
            }
            if(world.SummitPaint is { } summit)
            {
                bool inside=x>=left && x<right && y>=top && y<bottom;
                int index=y*w+x;
                if(!summitTile && (!inside || summit[index]==SummitArt.Sky))continue;
                if(inside && summitTile && sample is Color edgeInk)
                {
                    int tileIndex=px/16+SummitArt.Columns*(py/16);
                    byte terrainInk=SummitArt.TerrainInk(tileIndex,summitProp,edgeInk.R,edgeInk.G,edgeInk.B,edgeInk.A);
                    if(terrainInk!=SummitArt.Sky)
                    {
                        summit[index]=terrainInk;
                        if(summitProp!=Design.None)
                        {
                            var tint=q.Tint;
                            underlay[index]=new Color(edgeInk.R*tint.R/255,edgeInk.G*tint.G/255,edgeInk.B*tint.B/255).PackedValue;
                            owner[index]=0;
                            if(actors!=null)actors[index]=false;
                            continue;
                        }
                    }
                }
            }
            bool caveStone=false;
            if(landmark is { } mapSite && sample is Color siteInk && !MapBuildings.Owns(mapSite,px,py,stationInk?[px+py*tex.Width]??siteInk))
            {
                if(feedWall>=0 && x>=left && x<right && y>=top && y<bottom)
                {
                    int index=y*w+x;
                    owner[index]=feedWall;
                    if(world.OrbitMatte!=null)world.OrbitMatte[index]=true;
                    if(actors!=null)actors[index]=false;
                    var tint=q.Tint;
                    world.Paint[feedWall].Paint(x,y,new Color(siteInk.R*tint.R/255,
                        siteInk.G*tint.G/255,siteInk.B*tint.B/255).PackedValue);
                    continue;
                }
                if(!(MineLobbyArt.MixedWall(mapSite.Design) || DungeonArt.Model(mapSite.Design)))continue;
                caveStone=true;
            }
            if(portalTile && x>=left && x<right && y>=top && y<bottom &&
                sample is Color beam && PaintMinePortal(x,y,beam,q.Tint))continue;
            if(grassEdge)profiles.GrassEdge(x,y);
            bool desertStone=desertFace && sample is Color stone && DesertCliff.Stone(stone.R,stone.G,stone.B);
            bool mineVoid=(dungeonTile || mineWall || caveStone) && sample is Color caveInk &&
                (volcano?VolcanoArt.Matte(px/16+VolcanoArt.Columns*(py/16),caveInk.R,caveInk.G,caveInk.B):
                    compactCave?DungeonArt.CompactMatte(caveInk.R,caveInk.G,caveInk.B):
                    DungeonArt.Matte(caveBackdrop,caveInk.R,caveInk.G,caveInk.B));
            byte masterySurface=masteryTile && sample is Color wallInk?
                MasteryCaveArt.Surface(x+region.X,y+region.Y,wallInk.R,wallInk.G):(byte)0;
            if((rock || desertStone || sewerStone || (mineWall || caveStone) && !mineVoid ||
                masterySurface==MineLobbyArt.Rock || stamp!=null) && tex.Art!=null)
            {
                var source=tex.Art[px+py*tex.Width];
                byte tone=(byte)Math.Max(1,(source.R+2*source.G+source.B)/4);
                if(rock || desertStone || sewerStone || mineWall || caveStone || masterySurface==MineLobbyArt.Rock)
                    profiles.Stone(x,y,tone,(rock || desertStone) &&
                        source.G>source.R+(trailStone?8:45) && source.G>source.B+8);
                stamp?.Set(x,y,tone);
            }
            if(StandingSign.Model(model) && sample is Color signToe && StandingSign.FootPaint(py%32,signToe.PackedValue))continue;
            if(NativeStorage.Model(model) && sample is Color caseInk && !NativeStorage.SolidColor(caseInk.PackedValue) &&
                shape?.Covers(x,y)!=true)continue;
            if(preserve){lx=Math.Min(lx,x);rx=Math.Max(rx,x+1);uy=Math.Min(uy,y);by=Math.Max(by,y+1);}
            // The translucent toe belongs to the ground. Retain the
            // full placement box so the opaque stones keep their anchor.
            if(model==Design.Well && sample is Color wellInk && Builder.WellFootShadow(wellInk.PackedValue))continue;
            if(model==Design.Mill && sample is Color millInk && Builder.MillFootShadow(py,millInk.A))continue;
            if(model==Design.Hutch && sample is Color hutchInk && Builder.HutchToeShadow(py,hutchInk.A))continue;
            if(model==Design.GoldClock && sample is Color clockInk && Builder.ClockToeShadow(py,clockInk.A))continue;
            if(binBody && sample is Color binInk && binInk.A<255)continue;
            if(hutBody && sample is Color hutInk && Builder.HutFloorInk(py,hutInk.A))continue;
            if(obeliskBody && sample is Color obeliskInk && obeliskInk.A<255)continue;
            if(petBowl>=0 && sample is Color bowlInk && bowlInk.A<255)continue;
            measure?.Observe(x,y);
            if((transport!=Design.None || boulder!=Boulder.None || machineStencil || (fittedWood || groundFruit || fittedShrub || fittedTree || k==Kind.FruitTree) && shape!=null) && sample is Color paint)
            {
                var tint=q.Tint;
                uint ink=new Color(paint.R*tint.R/255,paint.G*tint.G/255,paint.B*tint.B/255).PackedValue;
                shape!.Paint(x,y,transport!=Design.None?TransportArt.Over(ink,shape.Pixel(x,y),paint.A):ink);
            }
            if(full && (x<left || x>=right || y<top || y>=bottom))continue;
            int i=y*w+x;
            if(cavernStone)world.CavernPaint![i]=true;
            if(cavernVine && world.CavernPaint?[i]==true && sample is Color leafInk)
            {
                var tint=q.Tint;
                underlay[i]=new Color(leafInk.R*tint.R/255,leafInk.G*tint.G/255,leafInk.B*tint.B/255).PackedValue;
                if(actors!=null)actors[i]=false;
                continue;
            }
            if(masterySurface!=0)world.MineWallPaint![i]=masterySurface;
            if((dungeonTile || mineWall || caveStone) && world.MineWallPaint is { } mine)
            {
                // A ladder rung or elevator panel covers the chamber rock.
                // Its silhouette cannot seed small floor islands inside a wall.
                bool mounted=landmark is { } fixture && DungeonArt.Model(fixture.Design) && !caveStone;
                byte material=mounted?MineLobbyArt.Rock:mineVoid?MineLobbyArt.Void:
                    mineWall || caveStone?MineLobbyArt.Rock:MineLobbyArt.Floor;
                if(mounted && world.Rock is { } backing)
                    underlay[i]=backing[(x&15)+16*(y&31)];
                if(!proceduralMine || mineFloor || material!=MineLobbyArt.Floor || mine[i]!=MineLobbyArt.Rock)
                {
                    mine[i]=material;
                    if(world.CaveSprite is { } ids && !mounted)
                        ids[i]=material==MineLobbyArt.Rock?(ushort)(1+px/16+16*(py/16)):(ushort)0;
                }
                if(caveStone && sample is Color baseInk)
                {
                    var light=q.Tint;
                    underlay[i]=new Color(baseInk.R*light.R/255,baseInk.G*light.G/255,baseInk.B*light.B/255).PackedValue;
                    owner[i]=0;
                    if(actors!=null)actors[i]=false;
                    continue;
                }
            }
            bool timber=gorgeDeck && mapBuildings.GorgeWood(tile,px&15,py&15);
            if((landmark is { } resort && sample is Color furnitureInk &&
                ResortArt.PaintOnly(resort.Design,furnitureInk.R,furnitureInk.G,furnitureInk.B) ||
                landmark is {Design:Design.MapRanchStable} stable &&
                RanchArt.BayFloor(x+region.X-stable.Left,stable.Bottom-y-region.Y) ||
                (landmark is {Design:Design.MapIslandTent} && shape?.Covers(x,y)==false || gorgeDeck && !timber)) &&
                sample is Color dirt)
            {
                var tint=q.Tint;
                underlay[i]=new Color(dirt.R*tint.R/255,dirt.G*tint.G/255,dirt.B*tint.B/255).PackedValue;
                owner[i]=0;
                if(actors!=null)actors[i]=false;
                continue;
            }
            if(sign>=0 && tex.Art!=null)
            {
                var original=tex.Art[py*tex.Width+px];
                var tint=q.Tint;
                int channel=Math.Max(1,(int)tint.A);
                world.Signs[id].Paint(x,y,new Color(Math.Min(255,original.R*tint.R/channel),
                    Math.Min(255,original.G*tint.G/channel),Math.Min(255,original.B*tint.B/channel)).PackedValue);
            }
            if(rim)terrain.Rim(x,y);
            if(side)terrain.Side(tile,x,y);
            if(k is Kind.Ground or Kind.Paving && sample is Color coat && Foam(i,coat.A))continue;
            if(k==Kind.Water && !WaterSurface.Wave(bed?[i]??default,underlay[i]))continue;
            // Keep the lower layer where a tree, building or actor covers
            // it. Otherwise the foreground would also be painted on the floor.
            if(tex.Art!=null && (shape!=null ||
                k is Kind.Ground or Kind.Paving or Kind.Wood or Kind.Water or Kind.Ridge or Kind.Leaf))
            {
                var c=tex.Art[px+py*tex.Width];var t=q.Tint;
                uint rgba=new Color(c.R*t.R/255,c.G*t.G/255,c.B*t.B/255).PackedValue;
                if((pondLayer.HasValue || tankGlass) && shape!=null)
                {
                    // Read the complete native composite under translucent
                    // water and aquarium glass.
                    var pondColor=pixels[i];
                    shape.Paint(x,y,new Color(pondColor.R,pondColor.G,pondColor.B).PackedValue);
                }
                else if(shape!=null && transport==Design.None && boulder==Boulder.None && !machineStencil && k!=Kind.FruitTree)
                    shape.Paint(x,y,rgba);
                else if(shape==null)
                {
                    underlay[i]=rgba;
                    if(bed!=null && k!=Kind.Water)bed[i]=WaterSurface.Reference(
                        (tex.Shore?[px+py*tex.Width]??c).PackedValue,tex.IslandBed);
                }
            }
            else shape?.Paint(x,y);
            // Live actors will move. Do not stamp their silhouettes into
            // the stationary light field or leave a cutout in the floor.
            if(actors!=null)
            {
                actors[i]=rotor || transient || k is Kind.Animal or Kind.Farmer;
                if(actors[i])continue;
            }
            owner[i]=mineVoid?0:id;
            if(world.Jungle is { } junglePaint)junglePaint[i]=JunglePaint.None;
            if(shoreLip)world.OrbitMatte![i]=false;
            else if(world.OrbitMatte is { } wallMatte &&
                (wallSpan.HasValue || wallpaper?.IsVoid((x+region.X)/16,(y+region.Y)/16)==true))wallMatte[i]=true;
            else if(locationName!="IslandNorth" && wallpaper?.HasWalls!=true && world.OrbitMatte is { } matte)
                matte[i]=mapBuildings.FieldOffice && FieldOfficeArt.BehindCanvas(y+region.Y) || MuseumArt.Wall(model) || model==Design.MapSaloonWall || ShopRoomArt.Rear(model) || model==Design.MapCenterRear || model==Design.MapTradeWall || GlassRoomArt.Frame(model) || model==Design.MapScienceWalls;
            if(fieldMatteTile && FieldOfficeArt.FloorBehind(model,x+region.X,y+region.Y) &&
                !FieldOfficeArt.FloorInk(underlay[i]) && tex.Width==FieldOfficeArt.Columns*16 &&
                tex.Art is { } mat)
            {
                int matSample=FieldOfficeArt.MatSample(x+region.X,y+region.Y);
                if((uint)matSample<mat.Length)
                {
                    var c=mat[matSample];var t=q.Tint;
                    underlay[i]=new Color(c.R*t.R/255,c.G*t.G/255,c.B*t.B/255).PackedValue;
                }
            }
        }
        if(preserve && !obeliskBody && rx>lx && by>uy)
        {
            var bounds=new Rectangle(lx,uy,rx-lx,by-uy);
            silhouettes[id]=silhouettes.TryGetValue(id,out var prior)?Rectangle.Union(prior,bounds):bounds;
        }
    }

    bool PaintJungle(in Draw q,int left,int top,int right,int bottom)
    {
        var tex=q.Texture;
        if(tex.Width!=32*16 || !IslandArt.IsSheet(tex.Name) || tex.Art is not { } art ||
            q.Right!=new Vector2(16,0) || q.Down!=new Vector2(0,16) ||
            q.Origin.X!=(int)q.Origin.X || q.Origin.Y!=(int)q.Origin.Y ||
            MathF.Abs(q.Span.X-16)>.004f || MathF.Abs(q.Span.Y-16)>.004f)return false;
        int u=(int)MathF.Round(q.Uv.X),v=(int)MathF.Round(q.Uv.Y);
        if(MathF.Abs(q.Uv.X-u)>.004f || MathF.Abs(q.Uv.Y-v)>.004f || u<0 || u>tex.Width-16 ||
            v<0 || v>tex.Height-16 || u%16!=0 || v%16!=0)return false;
        int wx=(int)q.Origin.X+region.X,wy=(int)q.Origin.Y+region.Y;
        if(wx%16!=0 || wy%16!=0 || !jungle!.TryGetValue((wx/16,wy/16),out int tile) ||
            tile!=u/16+32*(v/16))return false;

        Cutout? crown=null;
        int id=-1;
        if(tile!=17)
        {
            var group=IslandJungleArt.Crown(tile,wx/16,wy/16);
            group=group with {X=group.X-region.X/16,Y=group.Y-region.Y/16};
            if(!forest.TryGetValue(group,out crown))
                forest.Add(group,crown=group.Make(h,0,null,tex.Width));
            var key=(Kind.Canopy,crown.X,crown.Y);
            if(!parts.TryGetValue(key,out id))
            {
                parts.Add(key,id=kinds.Count);
                kinds.Add(Kind.Canopy);
            }
            crown.ProxyOwner=id;
        }
        int x0=right,y0=bottom,x1=left,y1=top;
        var layer=world.Jungle!;
        var tint=q.Tint;
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            var raw=art[(v+y-(int)q.Origin.Y)*tex.Width+u+x-(int)q.Origin.X];
            if(raw.A<128)continue;
            int i=y*w+x;
            if(actors!=null)actors[i]=false;
            if(tile==17 || IslandJungleArt.Matte(raw.R,raw.G,raw.B))
            {
                layer[i]=JunglePaint.Matte;
                continue;
            }
            var color=new Color(raw.R*tint.R/255,raw.G*tint.G/255,raw.B*tint.B/255);
            crown!.Paint(x,y,color.PackedValue);
            owner[i]=id;
            layer[i]=JunglePaint.Crown;
            x0=Math.Min(x0,x);x1=Math.Max(x1,x+1);y0=Math.Min(y0,y);y1=Math.Max(y1,y+1);
        }
        if(x0<x1 && y0<y1)
        {
            var bounds=new Rectangle(x0,y0,x1-x0,y1-y0);
            silhouettes[id]=silhouettes.TryGetValue(id,out var prior)?Rectangle.Union(prior,bounds):bounds;
        }
        return true;
    }

    bool PaintMinePortal(int x,int y,Color beam,Color tint)
    {
        int left=MinePortal.Left-region.X,top=MinePortal.Top-region.Y;
        if(!MinePortal.Ink(x-left,y-top,beam.R,beam.G,beam.B))return false;
        if(minePortal<0)
        {
            minePortal=kinds.Count;
            kinds.Add(Kind.House);
            designs[minePortal]=Design.MapMinePortal;
            silhouettes[minePortal]=new(left,top,MinePortal.Width,MinePortal.Height);
            world.Paint[minePortal]=new Cutout(left+MinePortal.Width/2,top+MinePortal.Height,
                MinePortal.Width,MinePortal.Height);
        }
        world.Paint[minePortal].Paint(x,y,new Color(beam.R*tint.R/255,beam.G*tint.G/255,beam.B*tint.B/255).PackedValue);
        if((uint)x<w && (uint)y<h)
        {
            int i=y*w+x;
            owner[i]=minePortal;
            if(actors!=null)actors[i]=false;
        }
        return true;
    }

    void SplitWizardTableFern()
    {
        int left=144-region.X,top=320-region.Y;
        if(!restorations.TryGetValue((Design.MapWizardRoomTable,left,top),out int table) ||
            !world.Paint.TryGetValue(table,out var old))return;
        var furniture=new Cutout(left+24,top+48,48,48);
        var leaves=new Cutout(left+40,top+48,16,16);
        int fern=kinds.Count;
        for(int y=Math.Max(0,top);y<Math.Min(h,top+48);y++)
        for(int x=Math.Max(0,left);x<Math.Min(w,left+48);x++)
        {
            uint ink=old.Pixel(x,y);
            if(ink==0)continue;
            if(x>=left+32 && y>=top+37 && WizardRoomArt.Fern(ink))
            {
                leaves.Paint(x,y,ink);
                if(owner[y*w+x]==table)owner[y*w+x]=fern;
            }
            else furniture.Paint(x,y,ink);
        }
        if(leaves.Top==0)return;
        kinds.Add(Kind.Prop);
        designs[fern]=Design.MapWizardRoomFern;
        silhouettes[fern]=new Rectangle(left+32,top+32,16,16);
        anchors[fern]=(top+48,10);
        world.Paint[table]=furniture;
        world.Paint[fern]=leaves;
    }

    int RoomCap(int x,int y,IndoorWall.Trim cap)
    {
        if(roomTrimOwners.TryGetValue((x,y),out int id))return id;
        roomTrimOwners.Add((x,y),id=kinds.Count);
        kinds.Add(Kind.Prop);
        world.RoomTrim[id]=cap;
        silhouettes[id]=new Rectangle(x,y,16,16);
        world.Paint[id]=new Cutout(x+8,y+16,16,16);
        return id;
    }

    int RoomPanel(IndoorWall.Span wall)
    {
        if(roomWalls.TryGetValue(wall,out int id))return id;
        roomWalls.Add(wall,id=kinds.Count);
        kinds.Add(Kind.Prop);
        designs[id]=Design.RoomWall;
        var bounds=silhouettes[id]=new Rectangle(wall.Left-region.X,wall.Top-region.Y,
            wall.Right-wall.Left,wall.Bottom-wall.Top);
        world.Paint[id]=new Cutout(bounds.Center.X,bounds.Bottom,bounds.Width,bounds.Height);
        return id;
    }

    // A cap may be cropped off the top of the capture even when its
    // physical wall is in frame. Give the map geometry owners first.
    // A later tile draw supplies the material to that same owner.
    void RegisterPerimeter(RoomPerimeter room)
    {
        foreach(var ((x,y),(_,cap)) in room.Caps)
        {
            int left=x*16-region.X,top=y*16-region.Y;
            if(left>=w || left+16<=0 || top>=h || top+16+(cap.Rear?cap.Height:0)<=0)continue;
            RoomCap(left,top,cap);
        }
        foreach(var wall in room.Faces.Values)
            if(wall.Right>region.X && wall.Left<region.X+w && wall.Bottom>region.Y && wall.Top<region.Y+h)
                RoomPanel(wall);
    }

    internal Frame Finish(ElevationEdits? edits=null)
    {
        if(world.Fall is {Wide:true} drops)drops.Seat(region,terrainSprites.Landscape,world.InlandWater);
        FitCliffs();
        FitCoast(edits);
        if(reviewBank is { } bank)world.ReviewBasin=FitReviewBank(bank.Width,bank.Source);
        if(tileData.Any(t=>t.IslandShore))
        {
            world.OrbitMatte=new bool[w*h];
            int columns=(w+15)/16;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                world.OrbitMatte[y*w+x]=tileData[y/16*columns+x/16].IslandShore;
        }
        foreach(var q in draws){FindFeatures(q);if(!terrainOnly)LocateBubble(q);}
        if(!terrainSprites.UsesAssets)terrain.TraceCorners();
        if(wallpaper?.Perimeter is { } room)RegisterPerimeter(room);
        foreach(var q in draws)Paint(q);
        draws.Clear();
        // The recruitment board occupies the bottom half of two
        // facade tiles and the row below. Leave the upper wall intact.
        foreach(var (key,board) in restorations)
        {
            if(key.Design!=Design.TownJoin || !world.Paint.TryGetValue(board,out var signPaint))continue;
            for(int y=Math.Max(0,key.Y+8);y<Math.Min(h,key.Y+16);y++)
            for(int x=Math.Max(0,key.X);x<Math.Min(w,key.X+32);x++)
                if(signPaint.Covers(x,y))owner[y*w+x]=board;
        }
        if(mapBuildings.WizardRoom)SplitWizardTableFern();
        if(mapBuildings.ScienceRoom &&
            restorations.TryGetValue((Design.MapScienceCounter,96-region.X,288-region.Y),out int counter) &&
            restorations.TryGetValue((Design.MapScienceSeat,144-region.X,272-region.Y),out int seat) &&
            world.Paint.TryGetValue(counter,out var counterPaint) && world.Paint.TryGetValue(seat,out var seatPaint))
            ScienceRoomArt.SeatCounterPaint(owner,w,h,counter,counterPaint,seat,seatPaint);
        world.GreenhouseInterior=mapBuildings.GlassRoom;
        if(mapBuildings.Museum && world.OrbitMatte is { } museumBackdrop)
            MuseumArt.KeepBackdrop(museumBackdrop,w,h,region.X,region.Y);
        if((mapBuildings.Saloon || mapBuildings.ShopRoom || mapBuildings.CenterRoom || mapBuildings.AnimalRoom || mapBuildings.TradeRoom || mapBuildings.GlassRoom || mapBuildings.ScienceRoom || mapBuildings.WizardRoom) && world.OrbitMatte is { } roomBackdrop)
        {
            if(mapBuildings.Saloon)SaloonArt.KeepBackdrop(roomBackdrop,w,h,region.X,region.Y);
            if(mapBuildings.CenterRoom)CenterRoomArt.KeepBackdrop(roomBackdrop,w,h,region.X,region.Y);
            if(mapBuildings.ScienceRoom)ScienceRoomArt.KeepBackdrop(roomBackdrop,w,h,region.X,region.Y);
            if(mapBuildings.GlassRoom)GlassRoomArt.KeepBackdrop(roomBackdrop,w,h,region.X,region.Y);
            if(mapBuildings.TradeRoom)TradesRoomArt.KeepBackdrop(roomBackdrop,w,h,region.X,region.Y,mapBuildings.FishInterior);
            int columns=(w+15)/16;
            // A black cutaway or an absent Back tile cannot provide a
            // floor just because lighting or trim was drawn over it.
            for(int i=0;i<roomBackdrop.Length;i++)
            {
                var ground=floors[i/w/16*columns+i%w/16];
                bool black=(pixels[i].PackedValue&0xffffffu)==0;
                bool voidTile=mapBuildings.Saloon?SaloonArt.MissingFloor(ground.Columns,ground.Tile,ground.Sheet):
                    ground.Columns==0 || ground.Tile==0 && GuildArt.Sheet(ground.Sheet) ||
                    mapBuildings.AnimalRoom && AnimalRoomArt.Sheet(ground.Sheet) && AnimalRoomArt.Cutaway(ground.Tile);
                if(mapBuildings.ScienceRoom && voidTile ||
                    mapBuildings.WizardBasementWall && WizardRoomArt.BehindBasementWall(i%w+region.X,i/w+region.Y) ||
                    (underlay[i]&0xffffffu)==0 && (black || voidTile))
                    roomBackdrop[i]=true;
                if(black && roomBackdrop[i] && kinds[owner[i]]==Kind.Decor && !designs.ContainsKey(owner[i]))
                    owner[i]=0;
            }
        }
        var rgb=new byte[w*h*3];
        foreach(var ((x,y),id) in outputs)
            if((outputs.ContainsKey((x-1,y)) || outputs.ContainsKey((x+1,y))) &&
                icons.TryGetValue((id,0),out int backdrop))world.FitBackdrop(backdrop);
        var merged=new Dictionary<int,Sprite>();
        var tiles=tileData;
        terrain.SetCorrections(terrainSprites.UsesAssets?null:edits?.Surfaces,region);
        if(!terrainSprites.UsesAssets)
        {
            foreach(var tree in forest.Values)terrain.Seat(tree);
            terrain.Join(owner,kinds,merged,forest.Values,profiles,world.ShelfApproaches);
            world.Rim=Standard?terrain.Approaches(tiles,merged.Values):null;
        }
        // On assembled maps a root uses the same floor as the player.
        // Adding the old painted shelf estimate would lift it twice.
        void SeatRoot(Cutout panel)
        {
            if(!terrainSprites.UsesAssets)terrain.Seat(panel,world.Rim);
            else {panel.TerrainRoot=true;panel.Lift=0;}
        }
        // The last wall tiles can arrive after a tree's first crown tile.
        // Set both the drawn surface and its orbit sheet from the final rim.
        foreach(var tree in forest.Values)
        {
            SeatRoot(tree);
            if(parts.TryGetValue((Kind.Canopy,tree.X,tree.Y),out var id))
                anchors[id]=(tree.Y+tree.Lift,0);
        }
        foreach(var (root,tree) in trees)
        {
            SeatRoot(tree);
            if(parts.TryGetValue((Kind.Tree,root.Item1,root.Item2),out var id))
                anchors[id]=(tree.Y+tree.Lift,0);
        }
        foreach(var (root,rail) in railings)
        {
            SeatRoot(rail);
            anchors[parts[(Kind.Railing,root.Item1,root.Item2)]]=(rail.Y+rail.Lift,0);
        }
        var materials=new Dictionary<Kind,int>();
        foreach(var kind in new[]{Kind.Water,Kind.Paving,Kind.Ground,Kind.Wood,Kind.Ridge})
        {materials[kind]=kinds.Count;kinds.Add(kind);}
        int water=materials[Kind.Water];
        bool hasCliffCaps=profiles.CliffCaps.Count>0;
        bool hasWetCliffs=profiles.WetCliffs.Count>0;
        for(int i=0;i<owner.Length;i++)
        {
            var c=pixels[i]; int x=i%w,y=i/w;
            if(terrainOnly || underlay[i]!=0 && (world.Fall?.Covers(x,y)==true ||
                kinds[owner[i]]==Kind.Ground && fenceShade?.Contains(i)==true))c=new Color{PackedValue=underlay[i]};
            else if(live && actors![i])
            {
                // Restore masonry behind the moving sails from the body
                // layer. The lower ground layer must stay clear in orbit.
                uint background=kinds[owner[i]]==Kind.Windmill &&
                    world.Paint.TryGetValue(owner[i],out var mill)?mill.Pixel(x,y):0;
                if(background==0)background=underlay[i];
                c=background!=0?new Color{PackedValue=background}:new Color(140,120,100);
            }
            rgb[3*i]=c.R; rgb[3*i+1]=c.G; rgb[3*i+2]=c.B;
            int cell=(y/16)*((w+15)/16)+x/16;
            var tile=tiles[cell];
            if(kinds[owner[i]] is Kind.Ground or Kind.Water or Kind.Paving or Kind.Ridge)
            {
                bool falling=world.Fall?.Curtain(x,y)!=null || profiles.TownRiverInk!=null && TownRiverCliff.Falling(x+region.X,y+region.Y,world.Fall!=null);
                bool arch=profiles.MountainMineCourse?.ArchRock(x+region.X,y+region.Y)==true;
                if(world.MineWallPaint?[i]==MineLobbyArt.Rock)owner[i]=materials[Kind.Ridge];
                else if(world.Tidal!=null && world.Tidal.TryGetValue(cell,out var tidal))
                    owner[i]=tidal.Solid(x,y)?materials[tidal.Material]:water;
                else if(falling || arch || profiles.RiverlandLipAt(i) || profiles.IslandSoutheastStoneAt(i) ||
                    hasWetCliffs && profiles.WetCliffs.Any(face=>face.RockAt(x,y)))
                    owner[i]=materials[Kind.Ridge];
                else if(hasCliffCaps && profiles.CliffCapToe(i)>=0)
                    owner[i]=kinds[owner[i]]==Kind.Ridge?materials[Kind.Ridge]:materials[Kind.Ground];
                else if(tile.CalderaLava)owner[i]=materials[Kind.Ground];
                else if(tile.MeadowBridge && profiles.Plank(x,y)==true)owner[i]=materials[Kind.Wood];
                else if(tile.TimberDeck && profiles.Plank(x,y)==true)owner[i]=materials[Kind.Wood];
                else if(world.Coast?[cell] is { } piece)
                    owner[i]=piece.Height(x%16,y%16)==0?materials[Kind.Ground]:water;
                else if(tile.Water && world.ReviewBasin is { } basin && y+region.Y>=basin.North && y+region.Y<basin.South)
                {
                    int u=x+region.X,v=y+region.Y;
                    owner[i]=basin.Height(u,v)==0?materials[Kind.Ground]:water;
                }
                else if(tile.NorthBank!=0)
                    owner[i]=ReviewRiver.NorthCap(tile.NorthBank,x,y)?materials[Kind.Ground]:water;
                else if(tile.Material is Kind material)owner[i]=materials[material];
                else if(tile.Deck)
                {
                    bool board=profiles.Plank(x,y)??(kinds[owner[i]]!=Kind.Water);
                    bool dryLip=tile.BeachPier && profiles.PierSand(x,y);
                    Kind deckMaterial=tile.TownStoneDeck?Kind.Paving:Kind.Wood;
                    owner[i]=board?materials[deckMaterial]:dryLip?materials[Kind.Ground]:water;
                }
                else if(tile.SewerChannel)
                {
                    if(profiles.SewerWetAt(x,y) && kinds[owner[i]]!=Kind.Ridge)owner[i]=water;
                    else if(kinds[owner[i]]==Kind.Water)owner[i]=materials[Kind.Ground];
                }
                else if(forestWater?[cell]==true || tile.Water && WaterSurface.Still(bed?[i]??default,underlay[i]))
                    owner[i]=water;
                else if(!tile.Water && kinds[owner[i]]==Kind.Water)owner[i]=materials[Kind.Ground];
            }
        }
        ClearBedInk(rgb,water);
        if(Standard)Terrain.RemoveFoam(w,h,owner,kinds,tiles,materials[Kind.Ground],world.Coast);
        if(masteryCave && w==MasteryCaveArt.Width && h==MasteryCaveArt.Height &&
            region.X==0 && region.Y==0 && world.MineWallPaint is { } chamber)
            DungeonArt.CutDetachedStone(chamber,w,h);
        if(world.EntryRoom is { } entry && world.MineWallPaint is { } entryPaint)
        {
            int left=Math.Max(0,-region.X),right=Math.Min(w,entry.Width-region.X);
            if(right>left)
                for(int y=Math.Max(0,-region.Y);y<Math.Min(h,entry.Height-region.Y);y++)
                    Array.Copy(entry.Paint,(y+region.Y)*entry.Width+left+region.X,entryPaint,y*w+left,right-left);
        }
        if(dungeonWalls && !fixedCave && !volcano && world.MineWallPaint is { } dungeon)
            DungeonArt.Outside(dungeon,w,h);
        if(caveBackfill && world.MineWallPaint is { } cave)
            DungeonArt.CutDetachedBorderFloor(cave,w,h,i=>kinds[owner[i]]==Kind.Water);
        if(!terrainSprites.UsesAssets && edits?.Surfaces is { } corrections)
            foreach(var recess in corrections.Backdrops)
            {
                int id=kinds.Count;
                bool painted=false;
                var box=recess.Source;
                for(int y=Math.Max(0,box.Y-region.Y);y<Math.Min(h,box.Y+box.Height-region.Y);y++)
                for(int x=Math.Max(0,box.X-region.X);x<Math.Min(w,box.X+box.Width-region.X);x++)
                {
                    int i=y*w+x;
                    var ink=pixels[i];
                    if(kinds[owner[i]]!=Kind.Ground || ink.R>=51 || ink.G>=24 || ink.B>=50)continue;
                    owner[i]=id;
                    painted=true;
                }
                if(painted)
                {
                    kinds.Add(Kind.Decor);
                    anchors[id]=(recess.Foot-region.Y,0);
                    silhouettes[id]=new Rectangle(box.X-region.X,box.Y-region.Y,box.Width,box.Height);
                }
            }
        var sprites=WorldGeometry.Bounds(w,h,owner,kinds);
        // Retain the back of a roof or trunk even when another sprite
        // overlaps it in the rendered map.
        foreach(var (id,b) in silhouettes)
        {
            var a=anchors.GetValueOrDefault(id);
            var model=designs.GetValueOrDefault(id);
            sprites[id]=new(kinds[id],b.X,b.Y,b.Width,b.Height,Math.Max(a.Base,b.Bottom),a.Depth,
                model,measures.GetValueOrDefault(id)?.Finish(b.X,b.Y,b.Width,b.Height)??default,
                Level:mapBuildings.WizardBasementWall
                    ?WizardRoomArt.BasementFixtureLift(model,b.Bottom+region.Y):TransportArt.Lift(model),
                Turn:turns.GetValueOrDefault(id));
        }
        foreach(var (id,s) in merged)sprites[id]=s;
        foreach(int id in craftableOwners)sprites[id]=sprites[id] with {Craftable=true};
        foreach(var (body,id) in tableOwners)sprites[id]=TabletopPlacement.Frozen(body).Art;
        foreach(var (id,foot) in furnitureFeet)sprites[id]=sprites[id] with {FurnitureFoot=foot};
        foreach(var tree in trees.Values.Concat(forest.Values).Concat(orchardTrees.Values))
        {
            int id=tree.ProxyOwner;
            if((uint)id>=sprites.Length)continue;
            if(profiles.CaptureTree(id,ref sprites[id],tree,owner))
                world.Paint[id]=tree;
        }
        return new(w,h,rgb,owner,sprites,lights,trees.Values.Where(t=>t.Top!=0).Concat(forest.Values).Concat(orchardTrees.Values.Where(t=>t.Top!=0)).ToArray(),
            tiles,region,Standard,underlay){ReviewSources=reviewSources,Swatch=swatch,Reconstruction=Reconstruction.Game,Indoors=!outdoorsMap,ReviewChannel=reviewChannel,ShoreReference=bed,TerrainOnly=terrainOnly,FixedTerraces=fixedTerraces,NativeFarmCourses=farmCourses,TurfHeights=FitGroundTiers(),
            TerraceRise=Hilltop?WalkLevels.HilltopRise:WalkLevels.Rise,Profiles=profiles,TerrainSprites=terrainSprites,World=world,ElevationEdits=edits,Railings=railings.Values.ToArray(),Suspensions=spans};
    }
}
