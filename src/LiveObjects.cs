using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI.Events;
using StardewValley;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

// Owned by the game thread, paired with one capture window. Workers get
// immutable arrays of cutouts, never game objects or mutable dictionaries.
internal sealed partial class LiveObjects
{
    readonly MapWindow area;
    readonly TerrainDelta terrain;
    public LiveFurniture Furniture {get;private set;}
    public LiveCrops Crops {get;private set;}
    public LiveTrees Trees {get;private set;}
    public LiveGrass Pasture {get;private set;}
    public LiveResources Resources {get;}
    readonly Dictionary<Vector2,ItemObject> placed=new();
    readonly Dictionary<Vector2,Cutout> pickups=new();
    readonly Dictionary<Vector2,Machine> machines=new();
    readonly Dictionary<(string Id,int Offset,int? Index),Color[]> art=new();
    readonly Dictionary<Texture2D,Color[]> atlases=new();
    readonly Dictionary<(string Id,Kind Kind,bool Flip),PropShape> models=new();
    public bool Owns(Vector2 tile)=>pickups.ContainsKey(tile) || chests.ContainsKey(tile) || gates.ContainsKey(tile) ||
        machines.TryGetValue(tile,out var machine) && machine.Body!=null || OwnsPot(tile);
    readonly ObjectSheets sheets=new();
    Cutout[]? signs;
    Cutout[] scenerySigns=Array.Empty<Cutout>();
    bool signsDirty;
    readonly record struct PlacardState(Item? Item,int Type,uint Color)
    {
        public static PlacardState Read(ItemObject source)
        {
            if(source is not StardewValley.Objects.Sign sign)return default;
            var item=sign.displayItem.Value;
            return new(item,sign.displayType.Value,item is StardewValley.Objects.ColoredObject colored
                ?colored.color.Value.PackedValue:0);
        }
    }

    sealed class Machine
    {
        public readonly ItemObject Source;
        public Cutout? Body;
        public Design Design;
        public int Index,Offset;
        public bool Hidden,Narrow,Initialized;
        public ProductArt? Product;
        public ProductArt? AtCapture;
        public PlacardState Placard;
        public Machine(ItemObject source)
        {
            Source=source;Product=AtCapture=Ready(source);
            Placard=PlacardState.Read(source);
        }
        public Cutout[] Layers=Array.Empty<Cutout>();
    }

    // These use the current native draw. Their presence and animation
    // come from the actor pass instead of a captured scene or a loose icon.
    static bool DrawnProp(ItemObject obj)=>obj.GetType()==typeof(StardewValley.Objects.CrabPot) ||
        obj.GetType()==typeof(ItemObject) && obj.QualifiedItemId is "(O)590" or "(O)SeedSpot";

    public static bool Loose(ItemObject obj)=>!obj.bigCraftable.Value && obj is not Fence && !DrawnProp(obj) &&
        (obj.isSpawnedObject.Value || obj.QualifiedItemId=="(O)430") && !obj.IsBreakableStone();

    readonly List<(StardewValley.Torch Fire,bool Lit)> campfires=new();
    internal static bool Campfire(ItemObject obj)=>obj is StardewValley.Torch &&
        obj.QualifiedItemId is "(BC)146" or "(BC)278";

    bool FireChanged()
    {
        bool changed=false;
        for(int i=0;i<campfires.Count;i++)
        {
            var (fire,lit)=campfires[i];
            if(lit==fire.isOn.Value)continue;
            campfires[i]=(fire,!lit);
            changed=true;
        }
        return changed;
    }

    public LiveObjects(GameLocation location,MapWindow window)
    {
        area=window;
        terrain=new(location);
        Background.Track(location.mapPath.Value);
        Furniture=new(location,area);
        Crops=new(location,area);
        Pasture=new(location,area);
        Trees=new(location,area);
        Resources=new(location,area,this);
        foreach(var (tile,obj) in location.objects.Pairs)
        {
            if(!Inside(tile))continue;
            placed[tile]=obj;
            TrackLight(tile,obj);
            if(Campfire(obj))campfires.Add(((StardewValley.Torch)obj,obj.isOn.Value));
            if(obj is Fence fence)TrackFence(location,tile,fence);
            else Add(tile,obj);
        }
        sheets.Replace(pickups.Values);
        PublishPots();
    }

    public void Bind(Frame frame)
    {
        if(frame.Area!=area)throw new InvalidOperationException("Mismatched object window.");
        // A machine may have been collected or refilled while the image
        // was being processed, even on the last tick before presentation.
        // Keep the original tint only if it still applies.
        foreach(var machine in machines.Values)machine.Product=Ready(machine.Source);
        scenerySigns=frame.World.ScenerySigns.Select(id=>frame.World.Signs[id]).ToArray();
        foreach(var group in frame.World.Signs.Where(pair=>!frame.World.ScenerySigns.Contains(pair.Key)).Select(pair=>pair.Value).GroupBy(s=>new Vector2(
            (area.X+s.AnchorX)/16,(area.Y+s.AnchorY)/16)))
            if(machines.TryGetValue(group.Key,out var machine) && machine.Body==null &&
                machine.Product!=null && machine.Product==machine.AtCapture)
            {
                machine.Layers=group.ToArray();
                machine.Narrow=Narrow(group.Key);
                machine.Initialized=true;
            }
        signsDirty=true;
    }

    bool Inside(Vector2 tile)=> (uint)((int)tile.X*16-area.X)<area.Width &&
        (uint)((int)tile.Y*16-area.Y)<area.Height;

    // MonoGame can read the entire texture even for a subrectangle.
    // Share the stock item atlas with the background capture and extract
    // later additions from it on the CPU. Keep custom art bounded.
    internal Color[]? Atlas(Texture2D texture)
    {
        if((texture!=Game1.objectSpriteSheet && texture!=Game1.objectSpriteSheet_2 && texture!=Game1.bigCraftableSpriteSheet) ||
            texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
            (long)texture.Width*texture.Height>4_194_304)return null;
        if(atlases.TryGetValue(texture,out var data))return data;
        data=ShadowTextures.Pixels(texture);
        atlases.Add(texture,data);
        return data;
    }
    Color[]? Pixels(string id,bool bubble,int offset=0,int? index=null)
    {
        int w=bubble?20:16,h=bubble?24:16;
        if(!art.TryGetValue((id,offset,index),out var pixels))
        {
            Texture2D texture;
            Rectangle rect;
            if(bubble){texture=Game1.mouseCursors;rect=new(141,465,20,24);}
            else
            {
                var data=ItemRegistry.GetData(id);
                if(data==null)return null;
                texture=data.GetTexture();rect=data.GetSourceRect(offset,index);
            }
            if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color || !texture.Bounds.Contains(rect) ||
                rect.Width!=w || rect.Height!=h)return null;
            pixels=new Color[w*h];
            if(Atlas(texture) is { } source)
            {
                for(int j=0;j<h;j++)
                    Array.Copy(source,(rect.Y+j)*texture.Width+rect.X,pixels,j*w,w);
            }
            else ShadowTextures.Crop(texture,rect,pixels);
            itemArt.Track(texture.Name);
            art[(id,offset,index)]=pixels;
        }
        return pixels;
    }
    Cutout? Picture(string id,int x,int bottom,bool bubble=false)
    {
        var pixels=Pixels(id,bubble);
        if(pixels==null)return null;
        int w=bubble?20:16,h=bubble?24:16;
        var layer=new Cutout(x,bottom,w,h){ReviewId=id};
        for(int j=0;j<h;j++)
        for(int i=0;i<w;i++)
        {
            var pixel=pixels[j*w+i];
            if(pixel.A>=128)layer.Paint(x-w/2+i,bottom-h+j,pixel.PackedValue);
        }
        return layer;
    }

    bool AddFieldBlock(Vector2 tile,ItemObject obj,int left,int top)
    {
        var id=obj.QualifiedItemId;
        if(obj.GetType()!=typeof(ItemObject) || obj.showNextIndex.Value ||
            ItemRegistry.GetData(id) is not { } data || data.GetTexture()!=Game1.objectSpriteSheet)return false;
        var rect=data.GetSourceRect();
        var design=FieldBlockArt.Match(id,Game1.objectSpriteSheet.Width/16,rect.X,rect.Y);
        if(design==Design.None || rect.Width!=16 || rect.Height!=16)return false;
        var key=(id,Kind.Prop,obj.flipped.Value);
        if(!models.TryGetValue(key,out var shape))
        {
            var pixels=Pixels(id,false);
            if(pixels==null)return false;
            var body=PlacedShape.Fit(Kind.Prop,design,0,0,16,16,key.Item3,Array.ConvertAll(pixels,c=>c.PackedValue));
            if(body==null)return false;
            models.Add(key,shape=body);
        }
        pickups[tile]=shape.Place(left,top);
        pickups[tile].ReviewId=id;
        return true;
    }

    bool Add(Vector2 tile,ItemObject obj)
    {
        if(obj is Fence)return false;
        if(DrawnProp(obj))return true;
        if(obj is StardewValley.Objects.IndoorPot pot)return AddPot(tile,pot);
        if(obj is StardewValley.Objects.Chest chest && AddChest(tile,chest))return true;
        if(obj.bigCraftable.Value)return AddMachine(tile,obj);
        int left=(int)tile.X*16-area.X,top=(int)tile.Y*16-area.Y;
        string id=obj.QualifiedItemId;
        if(id is "(O)599" or "(O)621" or "(O)645")return AddIrrigation(tile,obj);
        if(id is "(O)463" or "(O)464" && AddFieldBlock(tile,obj,left,top))return true;
        Kind? kind=obj.IsBreakableStone()?Kind.Rock:obj.IsTwig()?Kind.Twig:obj.IsWeeds()?Kind.Brush:null;
        ForageForm forage=ForageForm.None;
        var dye=DropGeometry.Collectible(id)?obj as StardewValley.Objects.ColoredObject:null;
        bool native=obj.GetType()==typeof(ItemObject) || dye?.GetType()==typeof(StardewValley.Objects.ColoredObject);
        if((kind==Kind.Twig || kind==null && Loose(obj)) && native &&
            !obj.showNextIndex.Value && ForageArt.Item(id)!=ForageForm.None && ItemRegistry.GetData(id) is { } nativeItem)
        {
            var source=nativeItem.GetSourceRect();
            var texture=nativeItem.GetTexture();
            bool secondary=texture==Game1.objectSpriteSheet_2;
            if((texture==Game1.objectSpriteSheet || secondary) && source.Width==16 && source.Height==16)
                forage=ForageArt.Match(id,texture.Width/16,source.X,source.Y,secondary);
            if(forage!=ForageForm.None)kind??=Kind.Prop;
        }
        var mineral=kind==Kind.Brush?FieldStone.Crystal(id):Boulder.None;
        if(mineral!=Boulder.None)
        {
            if(ItemRegistry.GetData(id)?.GetTexture()==Game1.objectSpriteSheet)kind=Kind.Rock;
            else mineral=Boulder.None;
        }
        Cutout? sheet;
        if(kind is Kind resource)
        {
            // Use the game's current texture and orientation. Leave custom
            // draw overrides and unsupported sprite sizes on the capture path.
            if(!native || obj.showNextIndex.Value)return false;
            bool drop=resource==Kind.Prop && DropGeometry.LooseStack(forage);
            var key=(id,resource,obj.flipped.Value);
            // Dyed roe and flowers can have different colors at the same ID.
            if(dye!=null || !models.TryGetValue(key,out var shape))
            {
                var pixels=Pixels(id,false);
                if(pixels==null)return false;
                ShrubProfile shrub=default;
                if(resource is Kind.Rock or Kind.Brush && mineral==Boulder.None && ItemRegistry.GetData(id) is { } data)
                {
                    var texture=data.GetTexture();
                    bool secondary=texture==Game1.objectSpriteSheet_2;
                    if(texture==Game1.objectSpriteSheet || secondary)
                    {
                        var rect=data.GetSourceRect();
                        if(resource==Kind.Rock)mineral=OreGeometry.Match(secondary,texture.Width/16,rect.X,rect.Y);
                        else
                        {
                            var tuft=GroundTuft.Match(secondary,texture.Width/16,rect.X,rect.Y);
                            if(tuft!=TuftForm.None)shrub=new(ShrubForm.GroundTuft,Tuft:tuft);
                        }
                    }
                }
                var ink=Array.ConvertAll(pixels,c=>c.PackedValue);
                if(dye!=null)
                {
                    var overlay=dye.ColorSameIndexAsParentSheetIndex?Array.Empty<uint>():
                        Pixels(id,false,1) is { } layer?Array.ConvertAll(layer,c=>c.PackedValue):null;
                    if(overlay==null)return false;
                    TabletopPlacement.Tint(ink,overlay,dye.color.Value.PackedValue);
                }
                var model=drop?new DropGeometry.Art(ink,forage).Fit(1,0,0,key.Item3):
                    PropShape.Make(resource,ink,key.Item3,boulder:mineral,shrub:shrub,forage:forage);
                if(model==null)return false;
                shape=model;
                if(dye==null)models.Add(key,model);
            }
            // The location does not choose a model. Field forage stays
            // planted. A loose stack uses the same pose as a resting drop.
            sheet=drop?shape.PlacePickup(left,top):shape.Place(left,top);
        }
        else
        {
            // Any standard one-frame item can move. Its artwork does not
            // need a hand-authored review entry to own a live silhouette.
            if(obj.GetType()==typeof(ItemObject) && !obj.isLamp.Value && !obj.showNextIndex.Value &&
                ItemRegistry.GetData(id)?.GetTexture() is { } tex &&
                (tex==Game1.objectSpriteSheet || tex==Game1.objectSpriteSheet_2) &&
                Pixels(id,false) is { } frame)
            {
                var key=(id,Kind.Prop,obj.flipped.Value);
                if(!models.TryGetValue(key,out var fitted))
                {
                    fitted=PropShape.Fit(Kind.Prop,16,16,Array.ConvertAll(frame,c=>c.PackedValue),key.Item3);
                    if(fitted!=null)models.Add(key,fitted);
                }
                if(fitted!=null)
                {
                    pickups[tile]=fitted.Place(left,top);
                    pickups[tile].ReviewId=id;
                    return true;
                }
            }
            if(!Loose(obj))return false;
            sheet=Picture(id,left+8,top+16);
            if(sheet==null)return false;
        }
        sheet.ReviewId=id;
        pickups[tile]=sheet;
        return true;
    }

    // Read the composite collection after the game has released any
    // iteration lock and applied overlay precedence. An add/remove pair
    // may cancel out or replace an item without leaving a vacant tile.
    public bool Apply(GameLocation location,HashSet<Vector2> pending)
    {
        bool structural=false,changed=false;
        foreach(var tile in pending)
        {
            if(!Inside(tile))
            {
                // A post just beyond the capture boundary can still join the end rail.
                if(Inside(tile-Vector2.UnitX) || Inside(tile+Vector2.UnitX) ||
                    Inside(tile-Vector2.UnitY) || Inside(tile+Vector2.UnitY))MarkFence(tile);
                continue;
            }
            placed.TryGetValue(tile,out var before);
            location.objects.TryGetValue(tile,out var after);
            if(ReferenceEquals(before,after))continue;
            TrackLight(tile,after);
            if(before is Fence || after is Fence)MarkFence(tile);
            if(before!=null)placed.Remove(tile);
            if(before is Fence)
            {
                fences.Remove(tile);
                if(gates.Remove(tile))gatesDirty=true;
                else structural=true;
            }
            else if(before!=null)
            {
                bool live=DrawnProp(before) || pickups.Remove(tile);
                if(irrigation.Remove(tile,out var sprinkler))live|=sprinkler.Body!=null;
                live|=chests.Remove(tile);
                live|=RemovePot(tile);
                if(machines.Remove(tile,out var machine))
                {
                    pettersDirty|=petters.Remove(tile);
                    live|=machine.Body!=null;
                    signsDirty|=machine.Layers.Length>0;
                }
                if(live)changed=true;
                else structural=true;
            }
            if(after==null)continue;
            placed[tile]=after;
            if(after is Fence post)structural|=!TrackFence(location,tile,post);
            else if(Add(tile,after))changed=true;
            else structural=true;
        }
        if(changed)sheets.Replace(pickups.Values);
        return structural;
    }

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Cutout,Cutout> narrowCards=new(),wideCards=new();
    void MakeSign(Vector2 tile,Machine machine)
    {
        machine.Layers=Array.Empty<Cutout>();
        if(machine.Product is not { } product || ProductPanel(product) is not { } item)return;
        int cx=(int)tile.X*16+8-area.X,top=(int)tile.Y*16-area.Y;
        bubble??=Picture("#bubble",0,0,true);
        if(bubble==null)return;
        var back=machine.Narrow?(compact??=WorldGeometry.NarrowBackdrop(bubble)):bubble;
        var card=(machine.Narrow?narrowCards:wideCards).GetValue(item,p=>WorldGeometry.ProductCard(back,p));
        machine.Layers=new[]{card.PlaceIcon(cx,top-5,top+13)};
    }

    void PublishSigns()
    {
        // The worker may still be reading the previous sign list. Publish
        // one flat snapshot without allocating an iterator per machine.
        int count=scenerySigns.Length;
        foreach(var machine in machines.Values)count+=machine.Layers.Length;
        var next=count==0?Array.Empty<Cutout>():new Cutout[count];
        scenerySigns.CopyTo(next,0);
        int at=scenerySigns.Length;
        foreach(var machine in machines.Values)
        {
            if(machine.Layers.Length==0)continue;
            machine.Layers.CopyTo(next,at);
            at+=machine.Layers.Length;
        }
        signs=next;
        signsDirty=false;
    }

    // Always refresh every layer, even when one needs a new background.
    public bool SyncWorld(GameLocation location)=>FireChanged() | Crops.Sync() | Pasture.Sync() | Resources.Sync() | Trees.Sync() |
        SyncFences(location) | SyncPots() | SyncIrrigation();

    public bool TerrainChanged(GameLocation location,HashSet<Vector2> tiles)
    {
        terrain.Read(location,tiles);
        try { return Crops.Apply(terrain) | Pasture.Apply(terrain) | Trees.Apply(terrain); }
        finally { terrain.Clear(); }
    }

    public Cutout[] Compose(Scene scene,Cutout[] actors,View view,out bool indicatorsChanged)
    {
        indicatorsChanged=signs!=null;
        if(signs!=null){scene.Signs=signs;signs=null;}
        var placements=potSheets.Include(petterSheets.Include(sheets.Include(actors,view),view),view);
        var props=Furniture.Include(Resources.Include(placements,view),view);
        var pose=Trees.Include(Pasture.Include(Crops.Include(props,view),view),view);
        return ResolveDraws(gates.Count>0 || gatesDirty?WithGates(pose,view):pose,view);
    }
}
