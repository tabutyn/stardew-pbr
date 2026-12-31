using Microsoft.Xna.Framework;
using StardewValley;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    sealed class Irrigation
    {
        internal readonly ItemObject Source;
        internal (string? Held,bool Flipped,bool Hidden,bool Alternate,bool Light) Pose;
        internal Cutout? Body;
        internal Irrigation(ItemObject source)=>Source=source;
    }

    readonly Dictionary<Vector2,Irrigation> irrigation=new();
    readonly Dictionary<(SprinklerStyle Style,bool Flip),PropShape> irrigationFrames=new();

    internal static SprinklerStyle ReadSprinkler(ItemObject obj)
    {
        if(obj.GetType()!=typeof(ItemObject) || obj.showNextIndex.Value || HasSprinklerLight(obj))return default;
        var held=obj.heldObject.Value;
        var style=IrrigationArt.Style(obj.QualifiedItemId,held?.QualifiedItemId);
        if(!style.Native || ItemRegistry.GetData(obj.QualifiedItemId) is not { } root ||
            root.GetTexture()!=Game1.objectSpriteSheet)return default;
        var source=root.GetSourceRect();
        int columns=Game1.objectSpriteSheet.Width/16;
        if(source.Width!=16 || source.Height!=16 || !IrrigationArt.BaseFrame(style,columns,source.X,source.Y))
            return default;
        if(held==null)return style;
        if(ItemRegistry.GetData(held.QualifiedItemId) is not { } mount || mount.GetTexture()!=Game1.objectSpriteSheet)
            return default;
        var attachment=mount.GetSourceRect(1);
        return attachment.Width==16 && attachment.Height==16 &&
            IrrigationArt.MountFrame(style,columns,attachment.X,attachment.Y)?style:default;
    }

    bool AddIrrigation(Vector2 tile,ItemObject source)
    {
        var fixture=new Irrigation(source);
        irrigation[tile]=fixture;
        return SetIrrigation(tile,fixture);
    }

    static bool HasSprinklerLight(ItemObject obj)=>obj.isLamp.Value || obj.SpecialVariable==999999;

    static (string? Held,bool Flipped,bool Hidden,bool Alternate,bool Light) IrrigationPose(ItemObject obj)=>
        (obj.heldObject.Value?.QualifiedItemId,obj.flipped.Value,obj.isTemporarilyInvisible,
            obj.showNextIndex.Value,HasSprinklerLight(obj));

    bool SetIrrigation(Vector2 tile,Irrigation fixture)
    {
        var obj=fixture.Source;
        fixture.Pose=IrrigationPose(obj);
        var style=ReadSprinkler(obj);
        var prior=fixture.Body;
        fixture.Body=null;
        if(!style.Native)return false;

        var key=(style,fixture.Pose.Flipped);
        if(!irrigationFrames.TryGetValue(key,out var prop))
        {
            var sprinkler=Pixels(obj.QualifiedItemId,false);
            var mount=fixture.Pose.Held is { } id?Pixels(id,false,1):Array.Empty<Color>();
            if(sprinkler==null || mount==null)return false;
            prop=IrrigationArt.Fit(style,key.Flipped,Array.ConvertAll(sprinkler,c=>c.PackedValue),
                Array.ConvertAll(mount,c=>c.PackedValue));
            if(prop==null)return false;
            irrigationFrames.Add(key,prop);
        }
        int left=(int)tile.X*16-area.X,top=(int)tile.Y*16-area.Y;
        fixture.Body=prop.Place(left,top-style.Lift,prior);
        fixture.Body.ReviewId=obj.QualifiedItemId;
        if(fixture.Pose.Hidden)pickups.Remove(tile);
        else pickups[tile]=fixture.Body;
        return true;
    }

    bool SyncIrrigation(bool reload=false)
    {
        if(reload)irrigationFrames.Clear();
        bool structural=false,changed=false;
        foreach(var (tile,fixture) in irrigation)
        {
            if(!reload && fixture.Pose==IrrigationPose(fixture.Source))continue;
            var prior=fixture.Body;
            bool owned=SetIrrigation(tile,fixture);
            if(!owned)pickups.Remove(tile);
            structural|=(prior!=null)!=owned;
            changed|=!ReferenceEquals(prior,fixture.Body) || owned;
        }
        if(changed)sheets.Replace(pickups.Values);
        return structural;
    }
}
