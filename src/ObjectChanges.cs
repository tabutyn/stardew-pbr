using Microsoft.Xna.Framework;
using StardewValley;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

// Owned by the active solo location. The game's dictionaries can change
// even after UpdateTicked. Callbacks only record keys, never load a texture
// or inspect a partially updated collection inside a game notification.
internal sealed class ObjectChanges : IDisposable
{
    readonly GameLocation location;
    HashSet<Vector2> pending=new(),processing=new();

    public ObjectChanges(GameLocation location)
    {
        this.location=location;
        location.netObjects.OnValueAdded+=Changed;
        location.netObjects.OnValueRemoved+=Changed;
        location.overlayObjects.onValueAdded+=Changed;
        location.overlayObjects.onValueRemoved+=Changed;
    }

    void Changed(Vector2 tile,ItemObject item)=>pending.Add(tile);

    internal bool Flush(LiveObjects? active,LiveObjects? staging)
    {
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
        location.netObjects.OnValueAdded-=Changed;
        location.netObjects.OnValueRemoved-=Changed;
        location.overlayObjects.onValueAdded-=Changed;
        location.overlayObjects.onValueRemoved-=Changed;
    }
}
