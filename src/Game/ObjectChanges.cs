using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.TerrainFeatures;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

// Owned by the active solo location. The game's dictionaries can change
// even after UpdateTicked. Callbacks only record keys, never load a texture
// or inspect a partially updated collection inside a game notification.
internal sealed class ObjectChanges : IDisposable
{
    readonly GameLocation location;
    bool resourcesDirty;
    HashSet<Vector2> pending=new(),processing=new(),terrain=new(),applying=new();

    public ObjectChanges(GameLocation location)
    {
        this.location=location;
        location.terrainFeatures.OnValueAdded+=PlantChanged;
        location.terrainFeatures.OnValueRemoved+=PlantChanged;
        location.resourceClumps.OnValueAdded+=ResourceChanged;
        location.resourceClumps.OnValueRemoved+=ResourceChanged;
        location.netObjects.OnValueAdded+=Changed;
        location.netObjects.OnValueRemoved+=Changed;
        location.overlayObjects.onValueAdded+=Changed;
        location.overlayObjects.onValueRemoved+=Changed;
    }

    void ResourceChanged(ResourceClump item)=>resourcesDirty=true;

    void PlantChanged(Vector2 tile,TerrainFeature feature)=>terrain.Add(tile);

    void Changed(Vector2 tile,ItemObject item)=>pending.Add(tile);

    internal bool Flush(LiveObjects? active,LiveObjects? staging)
    {
        if(resourcesDirty)
        {
            resourcesDirty=false;
            if(active!=null)active.Resources.MembershipChanged=true;
            if(staging!=null)staging.Resources.MembershipChanged=true;
        }
        if(pending.Count==0 && terrain.Count==0)return false;
        (applying,terrain)=(terrain,applying);
        (processing,pending)=(pending,processing);
        try
        {
            bool Update(LiveObjects? layer)=>layer!=null &&
                ((processing.Count!=0 && layer.Apply(location,processing)) |
                (applying.Count!=0 && layer.TerrainChanged(location,applying)));
            bool rebuild=Update(active);
            // A newly captured window may have already incorporated a
            // structural edit, or may cover different tiles entirely.
            return staging==null?rebuild:Update(staging);
        }
        finally { processing.Clear();applying.Clear(); }
    }

    public void Dispose()
    {
        location.terrainFeatures.OnValueAdded-=PlantChanged;
        location.terrainFeatures.OnValueRemoved-=PlantChanged;
        location.resourceClumps.OnValueAdded-=ResourceChanged;
        location.resourceClumps.OnValueRemoved-=ResourceChanged;
        location.netObjects.OnValueAdded-=Changed;
        location.netObjects.OnValueRemoved-=Changed;
        location.overlayObjects.onValueAdded-=Changed;
        location.overlayObjects.onValueRemoved-=Changed;
    }
}

// The same tile can be harvested, tilled and replanted in a single update.
// Keep a separate ownership history for each capture. A staged scene can
// already contain the final plant while the displayed scene still has the old one.
internal sealed class TerrainDelta
{
    readonly Dictionary<Vector2,TerrainFeature> seen=new();
    internal readonly List<(Vector2 Tile,TerrainFeature Feature)> Added=new(),Removed=new();

    internal TerrainDelta(GameLocation location)
    {
        foreach(var (tile,feature) in location.terrainFeatures.Pairs)seen[tile]=feature;
    }

    internal void Read(GameLocation location,HashSet<Vector2> tiles)
    {
        foreach(var tile in tiles)
        {
            seen.TryGetValue(tile,out var old);
            location.terrainFeatures.TryGetValue(tile,out var next);
            if(ReferenceEquals(old,next))continue;
            if(old!=null)Removed.Add((tile,old));
            if(next==null)seen.Remove(tile);
            else
            {
                seen[tile]=next;
                Added.Add((tile,next));
            }
        }
    }
    internal void Clear(){Added.Clear();Removed.Clear();}
}
