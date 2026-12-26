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
    HashSet<Vector2> pending=new(),processing=new();

    public ObjectChanges(GameLocation location)
    {
        this.location=location;
        location.resourceClumps.OnValueAdded+=ResourceChanged;
        location.resourceClumps.OnValueRemoved+=ResourceChanged;
        location.netObjects.OnValueAdded+=Changed;
        location.netObjects.OnValueRemoved+=Changed;
        location.overlayObjects.onValueAdded+=Changed;
        location.overlayObjects.onValueRemoved+=Changed;
    }

    void ResourceChanged(ResourceClump item)=>resourcesDirty=true;

    void Changed(Vector2 tile,ItemObject item)=>pending.Add(tile);

    internal bool Flush(LiveObjects? active,LiveObjects? staging)
    {
        if(resourcesDirty)
        {
            resourcesDirty=false;
            if(active!=null)active.Resources.MembershipChanged=true;
            if(staging!=null)staging.Resources.MembershipChanged=true;
        }
        if(pending.Count==0)return false;
        (processing,pending)=(pending,processing);
        try
        {
            bool rebuild=active?.Apply(location,processing)==true;
            // A newly captured window may have already incorporated a
            // structural edit, or may cover different tiles entirely.
            return staging?.Apply(location,processing)??rebuild;
        }
        finally { processing.Clear(); }
    }

    public void Dispose()
    {
        location.resourceClumps.OnValueAdded-=ResourceChanged;
        location.resourceClumps.OnValueRemoved-=ResourceChanged;
        location.netObjects.OnValueAdded-=Changed;
        location.netObjects.OnValueRemoved-=Changed;
        location.overlayObjects.onValueAdded-=Changed;
        location.overlayObjects.onValueRemoved-=Changed;
    }
}
