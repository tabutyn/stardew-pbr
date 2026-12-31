using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool KeepTree(Tree __instance)=>!backgroundOnly || detached?.Trees.Owns(__instance)!=true;
}

// Detach planted trees before capturing the terrain. This leaves the
// correct static owners, normals and shadow receivers behind every pose.
internal sealed class LiveTrees
{
    internal static IMonitor? Log;
    readonly MapWindow area;
    readonly Dictionary<Tree,Plant> plants=new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<Texture2D,Color[]> atlases=new();
    readonly Dictionary<Variant,PropShape?> variants=new();
    readonly Dictionary<(Texture2D,bool,int),TreeMotion> models=new();
    readonly ObjectSheets layer=new();
    internal readonly SceneArt Art=new();
    bool dirty;

    readonly record struct Variant(Texture2D Texture,SaplingFrame Frame,bool Flip,bool Fertilized,WildTreeForm Form);
    sealed class Plant
    {
        internal readonly Vector2 Tile;
        internal Variant? Last;
        internal Cutout? Sprite,Root;
        internal TreeMotion? Model;
        internal float Angle;
        internal Plant(Vector2 tile)=>Tile=tile;
    }

    internal LiveTrees(GameLocation map,MapWindow area)
    {
        this.area=area;
        foreach(var (tile,feature) in map.terrainFeatures.Pairs)
            if(feature is Tree tree && Inside(tile))Add(tile,tree);
        Publish();
    }

    bool Inside(Vector2 tile)=>(uint)((int)tile.X*16-area.X+112)<area.Width+224 &&
        (uint)((int)tile.Y*16-area.Y+16)<area.Height+128;

    internal bool Owns(Tree tree)=>plants.ContainsKey(tree);
    internal bool SameOwnership(LiveTrees next)=>plants.Count==next.plants.Count &&
        plants.Keys.All(next.Owns);
    internal Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    bool Add(Vector2 tile,Tree tree)
    {
        if(tree.GetType()!=typeof(Tree) ||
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
        IEnumerable<Cutout> Parts()
        {
            foreach(var p in plants.Values)
            {
                if(p.Sprite!=null)yield return p.Sprite;
                if(p.Root!=null)yield return p.Root;
            }
        }
        layer.Replace(Parts());
        dirty=false;
    }

    bool Read(Tree tree,Plant plant)
    {
        try { return ReadFrame(tree,plant); }
        catch(Exception ex)
        {
            Log?.LogOnce($"Using map capture for unsupported tree art. {ex.Message}",LogLevel.Trace);
            return false;
        }
    }

    bool ReadFrame(Tree tree,Plant plant)
    {
        if(tree.isTemporarilyInvisible || tree.destroy.Value || tree.health.Value<=-99 && !tree.falling.Value)
        {
            dirty|=plant.Sprite!=null || plant.Root!=null;
            plant.Sprite=plant.Root=null;
            plant.Last=null;
            plant.Model=null;
            return true;
        }
        var tex=tree.texture.Value;
        if(tex==null || tex.IsDisposed)return false;
        if(tree.growthStage.Value>=Tree.treeStage)return Mature(tree,plant,tex);
        if(SaplingFrame.ForStage(tree.growthStage.Value) is not { } frame)return false;
        if(plant.Model!=null){plant.Root=null;plant.Model=null;dirty=true;}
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
        plant.Sprite.ReviewId=$"tree:{tree.treeType.Value}:{tree.growthStage.Value}";
        plant.Sprite.ReviewAsset=tex.Name;
        plant.Last=key;
        dirty=true;
        return true;
    }

    internal Cutout? Root(Tree tree)=>plants.GetValueOrDefault(tree)?.Root;
    internal Cutout? Bark(Tree tree)=>plants.TryGetValue(tree,out var plant)?plant.Sprite:null;

    bool Mature(Tree tree,Plant plant,Texture2D tex)
    {
        if(tex.Format!=SurfaceFormat.Color || tex.Width is not (48 or 96 or 144) || tex.Height!=160)return false;
        int start=tex.Width==144 && tree.hasMoss.Value?96:
            tex.Width==96 && tree.hasSeed.Value?48:0;
        var key=(tex,tree.flipped.Value,start);
        if(!models.TryGetValue(key,out var model))
        {
            var name=tex.Name?.Replace((char)92,'/').ToLowerInvariant()??"";
            var form=WildTreeGeometry.Match(name,tex.Width,tex.Height,start,0,48,96,tree.flipped.Value);
            if(!form.Authored)return false;
            var atlas=Atlas(tex);
            uint[] Pixels(int left,int top,int w,int h)
            {
                var pixels=new uint[w*h];
                for(int v=0;v<h;v++)
                for(int u=0;u<w;u++)pixels[v*w+u]=atlas[(top+v)*tex.Width+left+u].PackedValue;
                return pixels;
            }
            var wood=Pixels(start+32,96,16,32);
            if(start!=0 && !wood.Any(c=>(c>>24)>=128))wood=Pixels(32,96,16,32);
            models[key]=model=new TreeMotion(form,Pixels(start,0,48,96),wood);
        }
        bool crown=!tree.stump.Value || tree.falling.Value;
        float angle=crown?tree.shakeRotation:0;
        bool cut=tree.stump.Value || tree.falling.Value;
        var baseArt=model.Base(angle,cut,tree.health.Value<=-99);
        if(plant.Model==model && (plant.Sprite!=null)==crown && plant.Root?.Prop==baseArt &&
            plant.Angle==angle)return true;
        int x=(int)plant.Tile.X*16+8-area.X,y=(int)plant.Tile.Y*16+16-area.Y;
        plant.Sprite=crown?model.Pose(x,y,angle,plant.Sprite,cut):null;
        plant.Root=baseArt?.Place(x-8,y-32,plant.Root);
        var id=$"tree:{tree.treeType.Value}:{Tree.treeStage}";
        if(plant.Root!=null){plant.Root.ReviewId=id;plant.Root.ReviewAsset=tex.Name;}
        if(plant.Sprite!=null){plant.Sprite.ReviewId=id;plant.Sprite.ReviewAsset=tex.Name;}
        plant.Angle=angle;
        plant.Model=model;
        plant.Last=null;
        dirty=true;
        return true;
    }

    Color[] Atlas(Texture2D tex)
    {
        if(!atlases.TryGetValue(tex,out var atlas))
        {
            if(atlases.Count>=64)atlases.Clear();
            atlas=ShadowTextures.Pixels(tex);
            atlases.Add(tex,atlas);
            Art.Track(tex.Name);
        }
        return atlas;
    }

    PropShape? Fit(Variant key)
    {
        var tex=key.Texture;
        var frame=key.Frame;
        if(tex.Format!=SurfaceFormat.Color || (long)tex.Width*tex.Height>262144 ||
            frame.X+16>tex.Width || frame.Y+frame.Height>tex.Height)return null;
        var atlas=Atlas(tex);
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
