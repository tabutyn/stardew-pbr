using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool KeepGrass(Grass __instance)=>!backgroundOnly || detached?.Pasture.Owns(__instance)!=true;
}

// Native grass can shrink in place when grazed. Its scatter and frame choices
// belong to the terrain feature, including the blades hidden behind trees.
// Sample the game's own draw math without submitting a second batch.
internal sealed class LiveGrass
{
    static bool available;
    static IMonitor? log;
    [ThreadStatic] static List<Blade>? recording;
    readonly MapWindow area;
    readonly ObjectSheets layer=new();
    readonly Dictionary<Grass,Patch> patches=new();
    readonly Dictionary<Variant,PropShape?> shapes=new();
    readonly Dictionary<Texture2D,Color[]> textures=new();
    readonly List<Blade> buffer=new(4);
    bool dirty;

    readonly record struct Blade(Texture2D Texture,Rectangle? Frame,Vector2 Origin,float Scale,SpriteEffects Flip,Color Tint);
    readonly record struct Variant(Texture2D Texture,Rectangle Frame,bool Flip,bool HalfX,bool HalfY);
    sealed class Patch
    {
        public int Count,Row,Type;
        public bool Tracked;
        public readonly Cutout[] Stems=new Cutout[4];
    }

    internal static void Hook(Harmony harmony,IMonitor monitor)
    {
        try
        {
            log=monitor;
            var native=AccessTools.Method(typeof(Grass),nameof(Grass.draw),new[]{typeof(SpriteBatch)});
            Harmony.ReversePatch(native,new HarmonyMethod(typeof(LiveGrass),nameof(Inspect)),
                AccessTools.Method(typeof(LiveGrass),nameof(ReadBlades)));
            harmony.Patch(native,prefix:new HarmonyMethod(typeof(Capture),"KeepGrass"));
            available=true;
        }
        catch(Exception ex)
        {
            monitor.Log($"Grass will use the map capture. {ex.Message}",LogLevel.Warn);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Inspect(Grass feature,SpriteBatch batch)=>throw new NotSupportedException();

    static IEnumerable<CodeInstruction> ReadBlades(IEnumerable<CodeInstruction> instructions)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),nameof(SpriteBatch.Draw),new[]{typeof(Texture2D),typeof(Vector2),
            typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),typeof(SpriteEffects),typeof(float)});
        var read=AccessTools.Method(typeof(LiveGrass),nameof(ReadBlade));
        int count=0;
        foreach(var op in instructions)
        {
            if(Equals(op.operand,draw))
            {
                op.opcode=OpCodes.Call;
                op.operand=read;
                count++;
            }
            yield return op;
        }
        if(count!=1)throw new NotSupportedException("Unknown grass draw.");
    }

    static void ReadBlade(SpriteBatch batch,Texture2D texture,Vector2 position,Rectangle? source,Color tint,
        float rotation,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        var viewport=Game1.viewport;
        recording!.Add(new(texture,source,position-origin*scale+new Vector2(viewport.X,viewport.Y),scale,effects,tint));
    }

    internal readonly SceneArt Art=new();
    internal bool SameOwnership(LiveGrass next)=>patches.Count==next.patches.Count &&
        patches.All(p=>p.Value.Tracked==next.Owns(p.Key));

    public LiveGrass(GameLocation location,MapWindow area)
    {
        this.area=area;
        foreach(var (tile,feature) in location.terrainFeatures.Pairs)
            if(feature is Grass tuft && Inside(tile))Add(tuft);
        Publish();
    }
    bool Inside(Vector2 tile)=>(uint)((int)tile.X*16-area.X+32)<area.Width+64 &&
        (uint)((int)tile.Y*16-area.Y+32)<area.Height+64;
    internal Cutout? Stem(Grass tuft,int i)=>patches.TryGetValue(tuft,out var patch) && patch.Tracked && i<patch.Count
        ?patch.Stems[i]:null;
    public bool Owns(Grass tuft)=>patches.TryGetValue(tuft,out var patch) && patch.Tracked;
    public Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    bool Add(Grass tuft)
    {
        var patch=patches[tuft]=new();
        patch.Tracked=Read(tuft,patch);
        dirty|=patch.Tracked;
        return patch.Tracked;
    }

    // LiveCrops and LiveTrees track these features independently.
    public bool Apply(TerrainDelta e)
    {
        bool structural=false;
        foreach(var (tile,feature) in e.Removed)
        {
            if(feature is HoeDirt or Tree)continue;
            if(feature is not Grass tuft){structural=true;continue;}
            if(!Inside(tile))continue;
            if(patches.Remove(tuft,out var patch) && patch.Tracked)dirty=true;
            else structural=true;
        }
        foreach(var (tile,feature) in e.Added)
        {
            if(feature is HoeDirt or Tree)continue;
            if(feature is not Grass tuft){structural=true;continue;}
            if(Inside(tile) && !Add(tuft))structural=true;
        }
        return structural;
    }

    public bool Sync()
    {
        bool structural=false;
        foreach(var (tuft,patch) in patches)
        {
            if(patch.Count==tuft.numberOfWeeds.Value && patch.Row==tuft.grassSourceOffset.Value &&
                patch.Type==tuft.grassType.Value)continue;
            // Once painted into the background, a fallback must stay there
            // until a new capture can remove the old art.
            if(!patch.Tracked){structural=true;continue;}
            patch.Tracked=Read(tuft,patch);
            structural|=!patch.Tracked;
            dirty=true;
        }
        if(dirty)Publish();
        return structural;
    }
    void Publish()
    {
        if(dirty)layer.Replace(Blades());
        dirty=false;
    }

    IEnumerable<Cutout> Blades()
    {
        foreach(var patch in patches.Values)
            if(patch.Tracked)
                for(int i=0;i<patch.Count;i++)yield return patch.Stems[i];
    }

    bool Read(Grass tuft,Patch patch)
    {
        patch.Count=tuft.numberOfWeeds.Value;
        patch.Row=tuft.grassSourceOffset.Value;
        patch.Type=tuft.grassType.Value;
        if(!available || tuft.GetType()!=typeof(Grass) || patch.Count<0 || patch.Count>4)return false;
        if(patch.Count==0)return true;
        buffer.Clear();
        try
        {
            recording=buffer;
            Inspect(tuft,null!);
            return Update(patch);
        }
        catch(Exception error)
        {
            log?.LogOnce($"Using captured grass for an unsupported sprite. {error.Message}",LogLevel.Warn);
            return false;
        }
        finally{recording=null;}
    }

    bool Update(Patch patch)
    {
        if(buffer.Count!=patch.Count)return false;
        for(int i=0;i<buffer.Count;i++)
        {
            var b=buffer[i];
            if(b.Frame is not {Width:15,Height:20} src || b.Tint!=Color.White || b.Scale!=4 ||
               b.Flip is not (SpriteEffects.None or SpriteEffects.FlipHorizontally) || b.Texture.IsDisposed ||
               !b.Texture.Bounds.Contains(src))return false;
            var key=new Variant(b.Texture,src,b.Flip==SpriteEffects.FlipHorizontally,
                Math.Abs(b.Origin.X%4)==2,Math.Abs(b.Origin.Y%4)==2);
            if(!shapes.TryGetValue(key,out var shape))
            {
                if(shapes.Count>=192)return false;
                shapes[key]=shape=Build(key);
            }
            if(shape==null)return false;
            int left=(int)MathF.Ceiling(b.Origin.X/4-.5f)-area.X;
            int top=(int)MathF.Ceiling(b.Origin.Y/4-.5f)-area.Y;
            patch.Stems[i]=shape.Place(left,top,patch.Stems[i]);
            patch.Stems[i].ReviewAsset=b.Texture.Name;
        }
        return true;
    }

    PropShape? Build(Variant key)
    {
        var tex=key.Texture;
        if(!textures.TryGetValue(tex,out var atlas))
        {
            if(textures.Count>=4 || tex.Format!=SurfaceFormat.Color || (long)tex.Width*tex.Height>1048576)return null;
            atlas=ShadowTextures.Pixels(tex);
            Art.Track(tex.Name);
            textures.Add(tex,atlas);
        }
        var pixels=new uint[15*20];
        for(int y=0;y<20;y++)
        for(int x=0;x<15;x++)
        {
            int sx=PropShape.CropTexel(x,7,key.HalfX,key.Flip);
            int sy=PropShape.CropTexel(y,10,key.HalfY);
            pixels[y*15+x]=atlas[(key.Frame.Top+sy)*tex.Width+key.Frame.Left+sx].PackedValue;
        }
        var form=String.Equals(tex.Name?.Replace((char)92,'/'),"terrainfeatures/grass",StringComparison.OrdinalIgnoreCase)
            ?GrassArt.Frame(tex.Width,tex.Height,key.Frame.X,key.Frame.Y):GrassForm.None;
        var shrub=form==GrassForm.None?default:new ShrubProfile(ShrubForm.Pasture,Grass:form);
        return PropShape.Make(Kind.Grass,pixels,key.Flip,shrub:shrub);
    }
}
