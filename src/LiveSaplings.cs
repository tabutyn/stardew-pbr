using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool KeepTree(Tree __instance)=>!backgroundOnly || detached?.Saplings.Owns(__instance)!=true;
}

// Wild trees grow in place. During the first five stages their entire
// native draw fits one sprite. Keep mature crowns, attached products and
// falling trunks on the existing forest path.
internal sealed class LiveSaplings
{
    internal static IMonitor? Log;
    readonly MapWindow area;
    readonly Dictionary<Tree,Plant> plants=new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<Texture2D,Color[]> atlases=new();
    readonly Dictionary<Variant,PropShape?> variants=new();
    readonly ObjectSheets layer=new();
    internal readonly SceneArt Art=new();
    bool dirty;

    readonly record struct Variant(Texture2D Texture,SaplingFrame Frame,bool Flip,bool Fertilized,WildTreeForm Form);
    sealed class Plant
    {
        internal readonly Vector2 Tile;
        internal Variant? Last;
        internal Cutout? Sprite;
        internal Plant(Vector2 tile)=>Tile=tile;
    }

    internal LiveSaplings(GameLocation map,MapWindow area)
    {
        this.area=area;
        foreach(var (tile,feature) in map.terrainFeatures.Pairs)
            if(feature is Tree tree && Inside(tile))Add(tile,tree);
        Publish();
    }

    bool Inside(Vector2 tile)=>(uint)((int)tile.X*16-area.X+32)<area.Width+64 &&
        (uint)((int)tile.Y*16-area.Y)<area.Height+112;

    internal bool Owns(Tree tree)=>plants.ContainsKey(tree);
    internal bool SameOwnership(LiveSaplings next)=>plants.Count==next.plants.Count &&
        plants.Keys.All(next.Owns);
    internal Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    bool Add(Vector2 tile,Tree tree)
    {
        if(tree.GetType()!=typeof(Tree) || tree.growthStage.Value>=Tree.treeStage ||
            !Tree.TryGetData(tree.treeType.Value,out _))return false;
        var plant=new Plant(tile);
        if(!Read(tree,plant))return false;
        plants[tree]=plant;
        return true;
    }

    internal bool Apply(TerrainDelta e)
    {
        bool structural=false;
        foreach(var (tile,feature) in e.Removed)
            if(feature is Tree tree && Inside(tile))
            {
                if(plants.Remove(tree))dirty=true;
                else structural=true;
            }
        foreach(var (tile,feature) in e.Added)
            if(feature is Tree tree && Inside(tile) && !Add(tile,tree))structural=true;
        return structural;
    }

    internal bool Sync()
    {
        bool structural=false;
        foreach(var (tree,plant) in plants)
            structural|=!Read(tree,plant);
        if(dirty)Publish();
        return structural;
    }

    void Publish()
    {
        layer.Replace(plants.Values.Select(p=>p.Sprite).OfType<Cutout>());
        dirty=false;
    }

    bool Read(Tree tree,Plant plant)
    {
        try { return ReadFrame(tree,plant); }
        catch(Exception ex)
        {
            Log?.LogOnce($"Using map capture for unsupported sapling art. {ex.Message}",LogLevel.Trace);
            return false;
        }
    }

    bool ReadFrame(Tree tree,Plant plant)
    {
        if(tree.stump.Value || tree.falling.Value ||
            SaplingFrame.ForStage(tree.growthStage.Value) is not { } frame)return false;
        if(tree.isTemporarilyInvisible)
        {
            dirty|=plant.Sprite!=null;
            plant.Sprite=null;
            plant.Last=null;
            return true;
        }
        var tex=tree.texture.Value;
        if(tex==null || tex.IsDisposed)return false;
        var key=new Variant(tex,frame,tree.flipped.Value,tree.fertilized.Value,WildTreeGeometry.Sapling(tree.treeType.Value,frame.Height));
        if(plant.Last==key)return true;
        if(!variants.TryGetValue(key,out var shape))
        {
            if(variants.Count>=256)variants.Clear();
            variants[key]=shape=Fit(key);
        }
        if(shape==null)return false;
        int left=(int)plant.Tile.X*16-area.X;
        int top=(int)plant.Tile.Y*16+16-frame.Height-area.Y;
        plant.Sprite=shape.Place(left,top,plant.Sprite);
        plant.Last=key;
        dirty=true;
        return true;
    }

    PropShape? Fit(Variant key)
    {
        var tex=key.Texture;
        var frame=key.Frame;
        if(tex.Format!=SurfaceFormat.Color || (long)tex.Width*tex.Height>262144 ||
            frame.X+16>tex.Width || frame.Y+frame.Height>tex.Height)return null;
        if(!atlases.TryGetValue(tex,out var atlas))
        {
            if(atlases.Count>=64)atlases.Clear();
            atlas=new Color[tex.Width*tex.Height];
            tex.GetData(atlas);
            atlases.Add(tex,atlas);
            Art.Track(tex.Name);
        }
        var pixels=new uint[16*frame.Height];
        for(int y=0;y<frame.Height;y++)
        for(int x=0;x<16;x++)
        {
            var c=atlas[(frame.Y+y)*tex.Width+frame.X+x];
            if(key.Fertilized)
            {
                var tint=Color.HotPink;
                c=new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255,(int)c.A);
            }
            pixels[y*16+x]=c.PackedValue;
        }
        return PropShape.Make(Kind.Seedling,pixels,key.Flip,sapling:key.Form);
    }
}
