using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// The native draw list is transient. Keep it with current actors so a
// collected chunk cannot persist in a landscape capture or a shadow cache.
internal sealed class PickupDrops
{
    readonly record struct Variant(DropGeometry.Art Art,float Scale,float X,float Y,bool Flip);

    readonly ConditionalWeakTable<Texture2D,Dictionary<Rectangle,DropGeometry.Art>> textures=new();
    readonly Dictionary<Variant,PropShape?> variants=new();
    readonly List<Cutout> next=new(),last=new();

    internal bool SamePose=>next.SequenceEqual(last);
    internal void Finish(List<Cutout> actors)
    {
        actors.AddRange(next);
        last.Clear();
        last.AddRange(next);
    }

    internal void Reload(SceneArt assets)
    {
        bool changed=false;
        foreach(var (texture,_) in textures)
        {
            if(!assets.Contains(texture.Name))continue;
            textures.Remove(texture);
            changed=true;
        }
        if(changed)variants.Clear();
    }

    internal void Read(GameLocation? location,MapWindow area)
    {
        next.Clear();
        if(location==null || location!=Game1.currentLocation)return;
        var view=Game1.viewport;
        foreach(var drop in location.debris)
        {
            if(drop.chunksMoveTowardPlayer || drop.isSinking.Value || drop.itemQuality is <0 or >4)continue;
            var item=drop.item;
            if(item!=null && (item.GetType()!=typeof(StardewValley.Object) ||
                ((StardewValley.Object)item).bigCraftable.Value || item.IsRecipe))continue;
            string? id=item?.QualifiedItemId??drop.itemId.Value;
            if(id==null)continue;
            if(!id.StartsWith('('))id="(O)"+id;
            if(ForageArt.Item(id)==ForageForm.None || ItemRegistry.GetData(id) is not { } data)continue;
            var texture=data.GetTexture();
            bool secondary=texture==Game1.objectSpriteSheet_2;
            if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
                texture!=Game1.objectSpriteSheet && !secondary)continue;

            bool menu=item!=null;
            int count=menu?Math.Min(1,drop.Chunks.Count):drop.Chunks.Count;
            bool resource=!menu && drop.debrisType.Value==Debris.DebrisType.RESOURCE;
            bool fish=!menu && drop.floppingFish.Value;
            float scale=resource || fish?1:.8f+.1f*drop.itemQuality;
            for(int i=0;i<count;i++)
            {
                var chunk=drop.Chunks[i];
                var position=chunk.GetVisualPosition();
                if(!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
                    position.X<view.X-640 || position.X>view.X+view.Width+640 ||
                    position.Y<view.Y-640 || position.Y>view.Y+view.Height+640)continue;
                var source=data.GetSourceRect(resource?chunk.randomOffset:0,
                    menu?((StardewValley.Object)item!).ParentSheetIndex:null);
                if(source.Width!=16 || source.Height!=16 || !texture.Bounds.Contains(source))continue;
                var form=ForageArt.Match(id,texture.Width/16,source.X,source.Y,secondary);
                if(form==ForageForm.None)continue;

                var p=DropGeometry.Project(position.X,position.Y,drop.chunkFinalYLevel,scale,menu,
                    fish && chunk.bounces%2==0,view.X,view.Y,area.X,area.Y);
                var atlas=textures.GetOrCreateValue(texture);
                if(!atlas.TryGetValue(source,out var art))
                {
                    var colors=new Color[256];
                    texture.GetData(0,source,colors,0,colors.Length);
                    art=new(Array.ConvertAll(colors,color=>color.PackedValue),form);
                    atlas[source]=art;
                }
                var key=new Variant(art,p.Scale,p.PhaseX,p.PhaseY,p.Flip);
                if(!variants.TryGetValue(key,out var model))
                {
                    model=art.Fit(key.Scale,key.X,key.Y,key.Flip);
                    if(variants.Count>=384)variants.Clear();
                    variants[key]=model;
                }
                if(model!=null)
                    next.Add(model.Place(p.Left,p.Top,next.Count<last.Count?last[next.Count]:null,p.Rise));
            }
        }
    }
}
