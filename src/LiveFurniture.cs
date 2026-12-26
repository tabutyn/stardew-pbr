using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Objects;

namespace StardewPBR;

// The game's furniture collection owns the placements. Only this
// main-thread tracker holds references to game items and GPU resources.
internal sealed class LiveFurniture
{
    readonly GameLocation location;
    readonly MapWindow area;
    readonly Dictionary<Furniture,Entry> entries=new(ReferenceEqualityComparer.Instance);
    readonly List<Furniture> removed=new();
    // Retain common rotations across removal and replacement. Limit
    // inactive variants when a player browses large furniture catalogs.
    const int CacheLimit=96;
    readonly Queue<Variant> insertionOrder=new();
    readonly Dictionary<Variant,PropShape?> models=new();
    readonly Dictionary<Texture2D,Color[]> atlases=new();
    readonly Dictionary<(Texture2D,Rectangle),Cutout> displays=new();
    readonly ObjectSheets layer=new();
    int generation;

    readonly record struct Variant(Texture2D Texture,Rectangle Source,int Depth,int Turn,bool Flip,Design Design);
    readonly record struct Pose(Vector2 Tile,Rectangle Bounds,Rectangle Source,int Rotation,bool Flip,
        string? Held,bool HeldLow,int Top,int Middle,int Bottom)
    {
        public static Pose Read(Furniture item)
        {
            var plant=item as RandomizedPlantFurniture;
            return new(item.TileLocation,item.GetBoundingBox(),Eligible(item)?item.sourceRect.Value:default,
                item.currentRotation.Value,item.flipped.Value,item.heldObject.Value?.QualifiedItemId,item.drawHeldObjectLow.Value,
                plant?.topIndex.Value??0,plant?.middleIndex.Value??0,plant?.bottomIndex.Value??0);
        }
    }

    sealed class Entry
    {
        public int Generation;
        public Pose Pose;
        public Cutout? Sheet;
        public Cutout? Display;
    }

    internal readonly SceneArt Art=new();
    internal bool SameOwnership(LiveFurniture next)=>entries.Count==next.entries.Count &&
        entries.All(p=>(p.Value.Sheet!=null)==next.Owns(p.Key));

    public LiveFurniture(GameLocation location,MapWindow area)
    {
        this.location=location;
        this.area=area;
        Sync();
    }

    public bool Owns(Furniture item)=>entries.TryGetValue(item,out var state) && state.Sheet!=null;
    public Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    // Beds, lit pieces, displays and nested items have additional drawing
    // rules. Keep them registered with the background capture for now.
    static bool Eligible(Furniture item)=>item.GetType()==typeof(Furniture) &&
        (item.heldObject.Value==null && item.furniture_type.Value is Furniture.chair or Furniture.bench or
            Furniture.armchair or Furniture.couch or Furniture.table or Furniture.longTable ||
         item.furniture_type.Value is Furniture.table or Furniture.longTable &&
            item.heldObject.Value?.GetType()==typeof(StardewValley.Object) &&
            !item.heldObject.Value.bigCraftable.Value);

    Cutout? Place(Furniture item,Pose pose)
    {
        if(!Eligible(item))return null;
        var bounds=pose.Bounds;
        var source=pose.Source;
        if(source.Width is <2 or >128 || source.Height is <2 or >128 || bounds.Height<=0)return null;
        int left=bounds.Left/4-area.X,top=bounds.Bottom/4-area.Y-source.Height;
        if(left>=area.Width || top>=area.Height || left+source.Width<=0 || top+source.Height<=0)return null;
        var texture=ItemRegistry.GetData(item.QualifiedItemId)?.GetTexture();
        if(texture==null || texture.IsDisposed || !texture.Bounds.Contains(source) ||
            texture.Format!=SurfaceFormat.Color)return null;
        var key=new Variant(texture,source,bounds.Height/4,PlacedFurniture.Turn(item),
            pose.Flip,PlacedFurniture.Model(item));
        if(!models.TryGetValue(key,out var shape))
        {
            shape=Build(key);
            if(models.Count>=CacheLimit)models.Remove(insertionOrder.Dequeue());
            insertionOrder.Enqueue(key);
            models[key]=shape;
        }
        return shape?.Place(left,top);
    }

    // Furniture.draw places ordinary held objects relative to the bounding
    // box center. Keep that painted position and lift its shadow/contact
    // plane to the table surface instead of treating it as a floor pickup.
    Cutout? Display(Furniture item,Pose pose,Cutout table)
    {
        if(item.heldObject.Value is not { } held || table.Prop==null)return null;
        var data=ItemRegistry.GetData(held.QualifiedItemId);
        if(data==null)return null;
        var texture=data.GetTexture();
        var source=data.GetSourceRect();
        if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
            source.Width!=16 || source.Height!=16 || !texture.Bounds.Contains(source))return null;
        var key=(texture,source);
        if(!displays.TryGetValue(key,out var art))
        {
            var pixels=new Color[256];
            texture.GetData(0,source,pixels,0,pixels.Length);
            art=new Cutout(8,16,16,16);
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
                if(pixels[y*16+x].A>=128)art.Paint(x,y,pixels[y*16+x].PackedValue);
            if(displays.Count>=CacheLimit)displays.Clear();
            displays[key]=art;
        }
        var center=pose.Bounds.Center;
        var p=TabletopPlacement.At(center.X,center.Y,pose.HeldLow,area.X,area.Y,table.Prop.Top);
        return new Cutout(art,p.Left,p.Top,null){AnchorY=p.AnchorY};
    }

    PropShape? Build(Variant key)
    {
        var tex=key.Texture;
        Art.Track(tex.Name);
        var r=key.Source;
        var pixels=new uint[r.Width*r.Height];
        if((long)tex.Width*tex.Height<=2_097_152 && (atlases.ContainsKey(tex) || atlases.Count<2))
        {
            if(!atlases.TryGetValue(tex,out var sheet))
            {
                sheet=new Color[tex.Width*tex.Height];
                tex.GetData(sheet);
                atlases.Add(tex,sheet);
            }
            for(int y=0;y<r.Height;y++)
            for(int x=0;x<r.Width;x++)
                pixels[y*r.Width+x]=sheet[(r.Y+y)*tex.Width+r.X+x].PackedValue;
        }
        else
        {
            var crop=new Color[pixels.Length];
            tex.GetData(0,r,crop,0,crop.Length);
            for(int i=0;i<pixels.Length;i++)pixels[i]=crop[i].PackedValue;
        }
        return FurnitureShape.Make(key.Design,key.Depth,key.Turn,r.Width,r.Height,key.Flip,pixels);
    }

    // A collection event reports placement and removal, but rotating a
    // piece in place changes its draw and collision rectangles alone.
    // Only a change involving a background piece needs a new capture.
    public bool Sync()
    {
        bool structural=false,changed=false;
        generation++;
        int present=0;
        foreach(var item in location.furniture)
        {
            var pose=Pose.Read(item);
            // Ignore unrelated changes beyond this map section. Keep a
            // margin for tall backrests and multi-layer hanging pieces.
            var b=pose.Bounds;
            if(b.Right/4<area.X-128 || b.Left/4>area.X+area.Width+128 ||
               b.Bottom/4<area.Y-128 || b.Top/4>area.Y+area.Height+128)continue;
            if(!entries.TryGetValue(item,out var state))
                entries.Add(item,state=new());
            else
            {
                state.Generation=generation;
                if(state.Pose==pose){present++;continue;}
                if(state.Sheet==null)structural=true;
                else changed=true;
            }
            state.Pose=pose;
            state.Generation=generation;
            state.Sheet=Place(item,pose);
            state.Display=null;
            if(state.Sheet!=null && pose.Held!=null)
            {
                state.Display=Display(item,pose,state.Sheet);
                // Leave unsupported held-item drawing with the game.
                if(state.Display==null)state.Sheet=null;
            }
            if(state.Sheet==null)structural=true;
            else changed=true;
            present++;
        }
        if(present!=entries.Count)
        {
            removed.Clear();
            foreach(var (item,state) in entries)
            {
                if(state.Generation==generation)continue;
                if(state.Sheet==null)structural=true;
                else changed=true;
                removed.Add(item);
            }
            foreach(var item in removed)entries.Remove(item);
            removed.Clear();
        }
        if(changed)layer.Replace(entries.Values.SelectMany(e=>new[]{e.Sheet,e.Display}).OfType<Cutout>());
        return structural;
    }
}
