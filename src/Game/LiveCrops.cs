using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace StardewPBR;

// HoeDirt persists through harvesting and replanting. The crop occupying
// it may change in place (regrowth, death, harvest tint) or be replaced
// without a terrain list event. Track those slots on the game thread.
internal sealed partial class LiveCrops
{
    readonly MapWindow area;
    readonly Dictionary<Vector2,Slot> slots=new();
    readonly ObjectSheets layer=new();
    readonly Dictionary<Variant,PropShape?> variants=new();
    readonly Queue<Variant> order=new();
    readonly Dictionary<Texture2D,Color[]> atlases=new();
    const int Limit=128;

    sealed class Slot
    {
        public readonly HoeDirt Soil;
        public Crop? Crop;
        public Pose Last;
        public Cutout? Sheet;
        public bool Dynamic;
        public Slot(HoeDirt soil)
        {
            Soil=soil;
            Dynamic=soilAvailable && soil.GetType()==typeof(HoeDirt);
        }
    }

    internal readonly record struct Pose(Rectangle Frame,Rectangle ColorFrame,Vector2 Position,
        Color Tint,bool Flip,bool Raised,bool Wet,string? Asset,int Phase,int Regrowth,bool Dead,bool Forage,int Sway)
    {
        public static Pose Read(Crop crop,HoeDirt soil)=>
            new(crop.sourceRect,crop.coloredSourceRect,crop.drawPosition,crop.tintColor.Value,
                crop.flip.Value,crop.raisedSeeds.Value,soil.state.Value==1 && crop.currentPhase.Value==0,
                crop.overrideTexturePath.Value,crop.currentPhase.Value,
                crop.fullyGrown.Value?crop.dayOfCurrentPhase.Value:-1,crop.dead.Value,crop.forageCrop.Value,FieldGrowth.Sway(soil.getShakeRotation()));
    }
    readonly record struct Variant(Texture2D Atlas,Rectangle Frame,Rectangle Overlay,
        Color Base,Color Tint,bool Flip,bool Raised,bool HalfX,bool HalfY,SpriteProfiles.CropForm Profile,int Sway);

    internal readonly SceneArt Art=new();
    internal bool SameOwnership(LiveCrops next)
    {
        if(slots.Count!=next.slots.Count)return false;
        foreach(var (tile,slot) in slots)
        {
            if(!next.slots.TryGetValue(tile,out var other) ||
                (slot.Sheet!=null)!=(other.Sheet!=null) || slot.Dynamic!=other.Dynamic)return false;
        }
        return true;
    }

    public LiveCrops(GameLocation location,MapWindow area)
    {
        this.area=area;
        foreach(var (tile,feature) in location.terrainFeatures.Pairs)
            if(feature is HoeDirt dirt && Inside(tile))slots[tile]=new(dirt);
        Sync();
    }
    bool Inside(Vector2 tile)=>(uint)((int)tile.X*16-area.X+32)<area.Width+64 &&
        (uint)((int)tile.Y*16-area.Y+32)<area.Height+80;

    public bool Owns(Vector2 tile,Crop crop)=>slots.TryGetValue(tile,out var entry) &&
        ReferenceEquals(entry.Crop,crop) && entry.Sheet!=null;

    public Cutout[] Include(Cutout[] actors,View view)=>layer.Include(actors,view);

    public bool Apply(TerrainDelta e)
    {
        bool changed=false,structural=false;
        foreach(var (tile,feature) in e.Removed)
        {
            if(feature is not HoeDirt || !Inside(tile))continue;
            if(!slots.TryGetValue(tile,out var slot) || !ReferenceEquals(slot.Soil,feature))continue;
            structural|=!slot.Dynamic || slot.Crop!=null && slot.Sheet==null;
            slots.Remove(tile);
            Paint(tile,null);
            changed|=slot.Sheet!=null;
        }
        foreach(var (tile,feature) in e.Added)
        {
            if(feature is not HoeDirt dirt || !Inside(tile))continue;
            var slot=slots[tile]=new(dirt);
            structural|=!slot.Dynamic;
        }
        if(changed)Publish();
        return structural;
    }

    public bool Sync()
    {
        bool structural=false,changed=false;
        foreach(var entry in slots.Values)
        {
            var crop=entry.Soil.crop;
            var pose=crop==null?default:Pose.Read(crop,entry.Soil);
            if(ReferenceEquals(crop,entry.Crop) && pose==entry.Last)continue;
            if(entry.Crop!=null && entry.Sheet==null)structural=true;
            var next=crop==null?null:Place(crop,pose);
            if(crop!=null && next==null)structural=true;
            if(entry.Sheet!=null || next!=null)changed=true;
            entry.Crop=crop;
            entry.Last=pose;
            entry.Sheet=next;
        }
        if(changed)Publish();
        return structural;
    }
    void Publish()=>layer.Replace(slots.Values.Select(v=>v.Sheet).OfType<Cutout>());

    internal static Pose PotPose(Crop crop,HoeDirt soil,Vector2 tile)=>
        Pose.Read(crop,soil) with {Position=tile*64+new Vector2(32,8),Wet=soil.isWatered() && crop.currentPhase.Value==0};

    internal Cutout? PlaceInPot(Crop crop,Pose pose,Cutout pot)=>Place(crop,pose,pot);

    Cutout? Place(Crop crop,Pose pose,Cutout? pot=null)
    {
        // Ginger, error items and subclasses can have their own draw
        // paths. Leave them in the recorded world with their native art.
        if(crop.GetType()!=typeof(Crop) || pose.Forage || crop.IsErrorCrop() ||
            pose.Frame is not {Width:16,Height:32})return null;
        var tex=crop.DrawnCropTexture;
        if(tex==null || tex.IsDisposed || tex.Format!=SurfaceFormat.Color || !tex.Bounds.Contains(pose.Frame))return null;
        bool tinted=pose.Tint.A>=128 && pose.Tint!=Color.White && pose.Phase==crop.phaseDays.Count-1 && !pose.Dead;
        if(tinted && (pose.ColorFrame is not {Width:16,Height:32} || !tex.Bounds.Contains(pose.ColorFrame)))return null;
        bool tintWetSeed=pose.Wet && (pot!=null?!pose.Raised:crop.shouldDrawDarkWhenWatered());
        var key=new Variant(tex,pose.Frame,tinted?pose.ColorFrame:default,
            tintWetSeed?new Color(180,100,200):Color.White,
            tinted?pose.Tint:Color.White,pose.Flip,pose.Raised,
            pose.Position.X%4==2,pose.Position.Y%4==2,
            SpriteProfiles.CropShape(crop.netSeedIndex.Value,!pose.Dead && pose.Phase==crop.phaseDays.Count-1),pose.Sway);
        if(!variants.TryGetValue(key,out var shape))
        {
            shape=Build(key);
            if(variants.Count>=Limit)variants.Remove(order.Dequeue());
            variants[key]=shape;
            order.Enqueue(key);
        }
        // Native origin (8,24), including the sub-tile seed offset.
        int x=(int)MathF.Ceiling(pose.Position.X/4-.5f)-8-area.X;
        int y=(int)MathF.Ceiling(pose.Position.Y/4-.5f)-24-area.Y;
        if(shape==null)return null;
        if(key.Sway!=0){x-=FieldGrowth.Pad;y-=FieldGrowth.Pad;}
        var body=pot==null?shape.Place(x,y):PlacedShape.OnPotSoil(shape,pot,x,y);
        if(body!=null)
        {
            body.ReviewId="crop:"+crop.netSeedIndex.Value;
            body.ReviewAsset=tex.Name;
        }
        return body;
    }

    PropShape? Build(Variant key)
    {
        var tex=key.Atlas;
        if(!atlases.TryGetValue(tex,out var atlas))
        {
            if(atlases.Count>=4 || (long)tex.Width*tex.Height>1_048_576)return null;
            atlas=ShadowTextures.Pixels(tex);
            Art.Track(tex.Name);
            atlases.Add(tex,atlas);
        }
        var pixels=new uint[16*32];
        void Paint(Rectangle frame,Color tint)
        {
            for(int y=0;y<32;y++)
            for(int x=0;x<16;x++)
            {
                int u=PropShape.CropTexel(x,8,key.HalfX,key.Flip);
                int v=PropShape.CropTexel(y,16,key.HalfY);
                var c=atlas[(frame.Top+v)*tex.Width+frame.Left+u];
                if(c.A<128)continue;
                pixels[y*16+x]=new Color(c.R*tint.R/255,c.G*tint.G/255,c.B*tint.B/255).PackedValue;
            }
        }
        Paint(key.Frame,key.Base);
        if(key.Overlay.Width>0)Paint(key.Overlay,key.Tint);
        return PropShape.CropPose(key.Raised,pixels,key.Flip,key.Profile,key.Sway);
    }
}
