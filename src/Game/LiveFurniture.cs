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
    readonly Dictionary<(Variant Art,Rectangle Overlay,ForageForm Pickup,uint? Tint,IndoorPlantLayout? Plant),PropShape?>
        displays=new();
    readonly ObjectSheets layer=new();
    int generation;

    readonly record struct Variant(Texture2D Texture,Rectangle Source,int Depth,int Turn,bool Flip,Design Design,UpholsteryLayout? Upholstery=null);
    readonly record struct HeldDye(int? Frame,uint Tint,int Overlay,string? Fish=null)
    {
        internal static HeldDye? Read(StardewValley.Object? item)
        {
            if(item is not ColoredObject dyed || item.GetType()!=typeof(ColoredObject))return null;
            if(item.ItemId=="SmokedFish")
            {
                var fish=TabletopPlacement.SmokedParent(dyed.preservedParentSheetIndex.Value);
                return fish==null?null:new(null,TabletopPlacement.SmokeTint,0,fish);
            }
            return new(item.ParentSheetIndex,dyed.color.Value.PackedValue,dyed.ColorSameIndexAsParentSheetIndex?-1:1);
        }
    }

    readonly record struct Pose(Vector2 Tile,Rectangle Bounds,Rectangle Source,int Rotation,bool Flip,
        string? Held,bool HeldLow,Rectangle HeldSource,bool HeldFlip,int HeldTurn,HeldDye? Dye,int Top,int Middle,int Bottom,
        IndoorCactusFrames? HeldCactus,bool ScreenLit)
    {
        public static Pose Read(Furniture item)
        {
            var plant=item as RandomizedPlantFurniture;
            var display=item.heldObject.Value as Furniture;
            return new(item.TileLocation,item.GetBoundingBox(),Eligible(item)?item.sourceRect.Value:default,
                item.currentRotation.Value,item.flipped.Value,item.heldObject.Value?.QualifiedItemId,item.drawHeldObjectLow.Value,
                display?.sourceRect.Value??default,display?.flipped.Value==true,
                display==null?0:PlacedFurniture.Turn(display),HeldDye.Read(item.heldObject.Value),
                plant?.topIndex.Value??0,plant?.middleIndex.Value??0,plant?.bottomIndex.Value??0,
                PlacedFurniture.Cactus(display),PlacedFurniture.Broadcasting(item));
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

    public LiveFurniture(GameLocation location,MapWindow area):this(location,area,true) {}
    LiveFurniture(GameLocation location,MapWindow area,bool track)
    {
        this.location=location;
        this.area=area;
        if(track)Sync();
    }

    // F9 captures foreground and background together. Resolve the same
    // parent/child poses as the moving view before handing off the frame.
    internal delegate void RecordDraw(Texture2D texture,Rectangle source,Point position,Cutout body);
    internal static void CaptureTables(GameLocation location,MapWindow area,RecordDraw capture)
    {
        var snapshot=new LiveFurniture(location,area,false);
        foreach(var item in location.furniture)
        {
            if(!item.IsTable() || !Eligible(item))continue;
            var pose=Pose.Read(item);
            if(snapshot.Place(item,pose) is not { } table)continue;
            if(pose.Held!=null && snapshot.Display(item,pose,table,capture)==null)continue;
            var draw=PlacedFurniture.Position(item,pose.Bounds,pose.Source);
            var at=new Point((int)MathF.Round(draw.X)-area.X,(int)MathF.Round(draw.Y)-area.Y);
            capture(ItemRegistry.GetData(item.QualifiedItemId)!.GetTexture(),pose.Source,at,table);
        }
    }

    internal Cutout? Body(Furniture item)=>entries.GetValueOrDefault(item)?.Sheet;
    public bool Owns(Furniture item)=>entries.TryGetValue(item,out var state) && state.Sheet!=null;
    public Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    // Ordinary objects and furniture on a table have their own painted
    // frame and use the same support regardless of the item's type.
    static bool Eligible(Furniture item)=>item.GetType()==typeof(Furniture) &&
        (item.heldObject.Value==null && (item.IsTable() || item.furniture_type.Value is Furniture.chair or
            Furniture.bench or Furniture.armchair or Furniture.couch) ||
         item.IsTable() &&
            item.heldObject.Value is { } held &&
            (held.GetType()==typeof(Furniture) || PlacedFurniture.Cactus(held as Furniture)!=null ||
             !held.bigCraftable.Value && (held.GetType()==typeof(StardewValley.Object) ||
                 HeldDye.Read(held) is { } dye && ForageArt.Item(dye.Fish??held.QualifiedItemId)!=ForageForm.None)));

    Cutout? Place(Furniture item,Pose pose)
    {
        if(!Eligible(item))return null;
        var bounds=pose.Bounds;
        var source=pose.Source;
        if(source.Width is <2 or >128 || source.Height is <2 or >128 || bounds.Height<=0)return null;
        var native=PlacedFurniture.Position(item,bounds,source);
        int left=(int)MathF.Round(native.X)-area.X,top=(int)MathF.Round(native.Y)-area.Y;
        if(left>=area.Width || top>=area.Height || left+source.Width<=0 || top+source.Height<=0)return null;
        var texture=ItemRegistry.GetData(item.QualifiedItemId)?.GetTexture();
        if(texture==null || texture.IsDisposed || !texture.Bounds.Contains(source) ||
            texture.Format!=SurfaceFormat.Color)return null;
        var key=new Variant(texture,source,bounds.Height/4,PlacedFurniture.Turn(item),
            pose.Flip,PlacedFurniture.Model(item),UpholsteryLayout.Stock(item.QualifiedItemId));
        if(!models.TryGetValue(key,out var shape))
        {
            shape=Build(key);
            if(models.Count>=CacheLimit)models.Remove(insertionOrder.Dequeue());
            insertionOrder.Enqueue(key);
            models[key]=shape;
        }
        // Terrain support belongs to the native footprint, independent
        // of the transparent margin in the current animation/rotation.
        return shape?.Place(left,top,support:PlacedFurniture.Footprint(bounds,area));
    }

    // Furniture.draw places ordinary held objects relative to the bounding
    // box center. Keep that painted position and lift its shadow/contact
    // plane to the table surface instead of treating it as a floor pickup.
    Cutout? Display(Furniture item,Pose pose,Cutout table,RecordDraw? capture=null)
    {
        if(item.heldObject.Value is not { } held || table.Prop==null)return null;
        var dye=pose.Dye;
        var artId=dye?.Fish??held.QualifiedItemId;
        var data=ItemRegistry.GetData(artId);
        if(data==null)return null;
        var texture=data.GetTexture();
        var furniture=held as Furniture;
        var source=furniture?.sourceRect.Value??data.GetSourceRect(0,dye?.Frame);
        if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
            source.Width is <2 or >64 || source.Height is <2 or >64 || !texture.Bounds.Contains(source))return null;
        bool flip=furniture?.flipped.Value==true;
        bool secondObjectSheet=texture==Game1.objectSpriteSheet_2;
        var pickup=(held.GetType()==typeof(StardewValley.Object) || dye.HasValue) &&
            (texture==Game1.objectSpriteSheet || secondObjectSheet) && source.Width==16 && source.Height==16
            ?ForageArt.Match(artId,texture.Width/16,source.X,source.Y,secondObjectSheet):ForageForm.None;
        if(dye.HasValue && pickup==ForageForm.None)return null;
        var overlay=dye is {Overlay:>=0} color?data.GetSourceRect(color.Overlay,color.Frame):default;
        if(dye is {Overlay:>=0} && (overlay.IsEmpty || overlay.Size!=source.Size || !texture.Bounds.Contains(overlay)))
            return null;
        var cactus=pose.HeldCactus;
        if(cactus.HasValue && (source.Width!=16 || source.Height!=16 ||
            !IndoorCactusFrames.Matches(texture.Name,texture.Width,texture.Height)))return null;
        var plant=cactus?.Layout()??(furniture!=null?PlacedFurniture.IndoorPlant(furniture,texture,source):null);
        var variant=new Variant(texture,source,furniture?.GetBoundingBox().Height/4??0,
            pose.HeldTurn,flip,
            furniture==null?Design.Figure:PlacedFurniture.Model(furniture));
        var key=(variant,overlay,pickup,dye?.Tint,plant);
        if(!displays.TryGetValue(key,out var display))
        {
            Art.Track(texture.Name);
            var crop=cactus.HasValue?texture.Bounds:source;
            var pixels=new Color[crop.Width*crop.Height];
            ShadowTextures.Crop(texture,crop,pixels);
            var ink=Array.ConvertAll(pixels,pixel=>pixel.PackedValue);
            if(cactus is { } composite)ink=composite.Paint(ink);
            if(dye is { } pigment)
            {
                if(overlay.IsEmpty)
                    TabletopPlacement.Tint(ink,ReadOnlySpan<uint>.Empty,pigment.Tint);
                else if(overlay==source)
                    TabletopPlacement.Tint(ink,ink,pigment.Tint);
                else
                {
                    ShadowTextures.Crop(texture,overlay,pixels);
                    TabletopPlacement.Tint(ink,Array.ConvertAll(pixels,pixel=>pixel.PackedValue),pigment.Tint);
                }
            }
            display=plant is { } layout?IndoorPlantGeometry.Placeable(layout,ink):pickup==ForageForm.None
                ?PlacedShape.Fit(furniture==null?Kind.Prop:Kind.Furniture,variant.Design,
                    variant.Depth,variant.Turn,source.Width,source.Height,flip,ink)
                :PropShape.Make(Kind.Prop,ink,flip,forage:pickup);
            if(displays.Count>=CacheLimit)displays.Clear();
            displays[key]=display;
        }
        var center=pose.Bounds.Center;
        float surface=TabletopPlacement.Surface(table,center.X/4-area.X,center.Y/4-area.Y);
        var p=TabletopPlacement.At(center.X,center.Y,pose.HeldLow,area.X,area.Y,surface,
            source.Height,furniture!=null);
        int dx=cactus.HasValue?IndoorCactusFrames.Left:0,dy=cactus.HasValue?IndoorCactusFrames.Top:0;
        if(display==null)return null;
        var body=TabletopPlacement.Seat(display,table,p,source.Height,dx,dy);
        if(capture!=null)
        {
            if(cactus is { } layers)
            {
                void Part(int index,int row,int x,int y)=>capture(texture,
                    new(index%8*16,(row+index/8)*16,16,16),new(p.Left+x,p.Top+y),body);
                Part(layers.Crown,0,-1,-24);
                Part(layers.Body,3,-1,-8);
                Part(layers.Pot,6,0,0);
            }
            else
            {
                capture(texture,source,new(p.Left,p.Top),body);
                if(!overlay.IsEmpty)capture(texture,overlay,new(p.Left,p.Top),body);
            }
        }
        return body;
    }

    PropShape? Build(Variant key)
    {
        var tex=key.Texture;
        Art.Track(tex.Name);
        var r=key.Source;
        if(key.Upholstery is { } layout && r.Width==layout.FrameWidth(key.Turn) && r.Height==layout.FrameHeight(key.Turn) &&
            key.Flip==(key.Turn==3))
        {
            var group=new Rectangle(r.X-layout.Offset(key.Turn),r.Y,layout.AtlasWidth,layout.Width);
            if(tex.Bounds.Contains(group))
            {
                var faces=new Color[group.Width*group.Height];
                ShadowTextures.Crop(tex,group,faces);
                var art=new UpholsteryArt(layout,key.Turn,(x,y)=>faces[y*group.Width+x].PackedValue);
                if(FurnitureShape.Cushions(art,key.Depth) is { } fitted)return fitted;
            }
        }

        var pixels=new uint[r.Width*r.Height];
        if((long)tex.Width*tex.Height<=2_097_152 && (atlases.ContainsKey(tex) || atlases.Count<2))
        {
            if(!atlases.TryGetValue(tex,out var sheet))
            {
                sheet=ShadowTextures.Pixels(tex);
                atlases.Add(tex,sheet);
            }
            for(int y=0;y<r.Height;y++)
            for(int x=0;x<r.Width;x++)
                pixels[y*r.Width+x]=sheet[(r.Y+y)*tex.Width+r.X+x].PackedValue;
        }
        else
        {
            var crop=new Color[pixels.Length];
            ShadowTextures.Crop(tex,r,crop);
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
            if(state.Sheet!=null)state.Sheet.ReviewId=item.QualifiedItemId;
            state.Display=null;
            if(state.Sheet!=null && pose.Held!=null)
            {
                state.Display=Display(item,pose,state.Sheet);
                if(state.Display!=null)state.Display.ReviewId=pose.Held;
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
