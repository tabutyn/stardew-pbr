using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    // Mirror the state used by drawInMenu. A keg can finish a different
    // wine without changing its held item's qualified ID. Keep the parent
    // fish, frame and dye in the snapshot, never a reference to the item.
    readonly record struct ProductArt(string Asset,int? Index,uint Tint,int Overlay=-1);
    readonly Dictionary<ProductArt,Cutout> products=new();
    Cutout? bubble,compact;

    static ProductArt? Ready(ItemObject obj)
    {
        if(obj.isTemporarilyInvisible || !obj.readyForHarvest.Value || obj.heldObject.Value is not { } item)
            return null;
        if(item is not ColoredObject dyed)
            return new(item.QualifiedItemId,item.ParentSheetIndex,uint.MaxValue);
        if(dyed.ItemId=="SmokedFish" && !string.IsNullOrEmpty(dyed.preservedParentSheetIndex.Value))
            return new(dyed.preservedParentSheetIndex.Value,null,(new Color(80,30,10)*.6f).PackedValue,0);
        return new(item.QualifiedItemId,item.ParentSheetIndex,dyed.color.Value.PackedValue,
            dyed.ColorSameIndexAsParentSheetIndex?-1:1);
    }

    Cutout? ProductPanel(ProductArt key)
    {
        if(products.TryGetValue(key,out var panel))return panel;
        var image=Pixels(key.Asset,false,0,key.Index);
        if(image==null)return null;
        var overlay=key.Overlay>0?Pixels(key.Asset,false,key.Overlay,key.Index):image;
        if(overlay==null)return null;
        panel=new(0,0,16,16);
        for(int i=0;i<256;i++)
        {
            uint back=key.Overlay<0?0:image[i].PackedValue;
            uint ink=WorldGeometry.IconInk(back,overlay[i].PackedValue,key.Tint);
            if((ink>>24)>=128)panel.Paint(i%16-8,i/16-16,ink);
        }
        // A custom product may change hue continuously. Bound the number
        // of old variants held by this scene without mutating live signs.
        if(products.Count>=128)products.Clear();
        products.Add(key,panel);
        return panel;
    }
}
