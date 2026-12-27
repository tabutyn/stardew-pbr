using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    readonly Dictionary<Vector2,Planter> pots=new();
    readonly Dictionary<int,PropShape?> potFrames=new();
    readonly ObjectSheets potSheets=new();
    bool potsDirty;

    sealed class Planter
    {
        public readonly IndoorPot Source;
        public PlantPose Pose;
        public Cutout? Body,Plant;
        public Planter(IndoorPot source)=>Source=source;
    }

    readonly record struct PlantPose(bool Wet,Crop? Crop,LiveCrops.Pose Draw,
        bool Fertilized,bool Bush,StardewValley.Object? Held)
    {
        public static PlantPose Read(IndoorPot pot,Vector2 tile)
        {
            var soil=pot.hoeDirt.Value;
            var crop=soil?.crop;
            return new(pot.showNextIndex.Value,crop,crop==null?default:LiveCrops.PotPose(crop,soil!,tile),
                soil?.HasFertilizer()==true,pot.bush.Value!=null,pot.heldObject.Value);
        }
        public bool Simple=>!Fertilized && !Bush && Held==null;
    }

    bool OwnsPot(Vector2 tile)=>pots.TryGetValue(tile,out var pot) && pot.Body!=null;

    bool AddPot(Vector2 tile,IndoorPot pot)
    {
        if(pot.GetType()!=typeof(IndoorPot) || pot.QualifiedItemId!="(BC)62")return false;
        var entry=new Planter(pot){Pose=PlantPose.Read(pot,tile)};
        pots[tile]=entry;
        if(!FitPot(tile,entry,entry.Pose))return false;
        potsDirty=true;
        return true;
    }

    bool RemovePot(Vector2 tile)
    {
        bool owned=pots.Remove(tile,out var pot) && pot.Body!=null;
        potsDirty|=owned;
        return owned;
    }

    bool FitPot(Vector2 tile,Planter pot,PlantPose pose)
    {
        // Keep fertilizer, tea bushes and held attachments on their native
        // draw path until all of their separate layers can be represented.
        if(!pose.Simple)return false;
        int left=(int)tile.X*16-area.X,top=(int)tile.Y*16-area.Y;
        int offset=pose.Wet?1:0;
        if(!potFrames.TryGetValue(offset,out var shape))
        {
            var data=ItemRegistry.GetData(pot.Source.QualifiedItemId);
            var texture=Game1.bigCraftableSpriteSheet;
            if(data?.GetTexture()!=texture || texture==null || Atlas(texture) is not { } atlas)return false;
            var frame=data.GetSourceRect(offset);
            if(frame.Width!=16 || frame.Height!=32 || !texture.Bounds.Contains(frame))return false;
            machineArt.Track(texture.Name);
            Span<uint> raw=stackalloc uint[16*32];
            for(int y=0;y<32;y++)
            for(int x=0;x<16;x++)
                raw[y*16+x]=atlas[(frame.Y+y)*texture.Width+frame.X+x].PackedValue;
            potFrames[offset]=shape=PlacedShape.Machine(Design.GardenPlanter,raw);
        }
        if(shape==null)return false;
        var body=shape.Place(left,top-16,pot.Body);
        var plant=pose.Crop==null?null:Crops.PlaceInPot(pose.Crop,pose.Draw,body);
        if(pose.Crop!=null && plant==null)return false;
        pot.Body=body;
        pot.Plant=plant;
        return true;
    }

    // The pot owns its attached crop. Watering, loss of a flower, replanting
    // and growth can change the two layers without an object-list event.
    bool SyncPots()
    {
        bool structural=false;
        foreach(var (tile,pot) in pots)
        {
            var pose=PlantPose.Read(pot.Source,tile);
            if(pose==pot.Pose)continue;
            pot.Pose=pose;
            if(pot.Body==null){structural=true;continue;}
            if(!FitPot(tile,pot,pose))
            {
                pot.Body=pot.Plant=null;
                structural=true;
            }
            potsDirty=true;
        }
        PublishPots();
        return structural;
    }

    void PublishPots()
    {
        if(!potsDirty)return;
        potSheets.Replace(PotLayers());
        potsDirty=false;
    }

    IEnumerable<Cutout> PotLayers()
    {
        foreach(var pot in pots.Values)
        {
            if(pot.Body is { } body)yield return body;
            if(pot.Plant is { } plant)yield return plant;
        }
    }
}
