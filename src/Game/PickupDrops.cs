using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// The native draw list is transient. Keep it with current actors so a
// collected chunk cannot persist in a landscape capture or a shadow cache.
internal sealed class PickupDrops
{
    readonly record struct Source(Rectangle Frame,ForageForm Item,ChipForm Chip,uint Tint,Rectangle? Overlay=null);
    readonly record struct Variant(DropGeometry.Art Art,float Scale,float X,float Y,bool Flip);

    readonly ConditionalWeakTable<Texture2D,Dictionary<Source,DropGeometry.Art>> textures=new();
    readonly Dictionary<Variant,PropShape?> variants=new();
    readonly List<Cutout> next=new(),last=new();

    internal (StardewValley.Object Item,Vector2 Position)? Carried,Intake;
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

    // Only remove an oval for a drop we can actually fit. Keep menu icons,
    // unsupported atlases and ordinary debris chips on their native paths.
    internal static bool Resolve(Debris drop,out Texture2D texture,out Rectangle source,out ForageForm form)
    {
        texture=null!;source=default;form=default;
        if(drop.isSinking.Value || drop.itemQuality is <0 or >4 || drop.Chunks.Count==0)return false;
        return Resolve(drop.item,drop.itemId.Value,out texture,out source,out form);
    }

    static bool Resolve(Item? item,string? fallback,out Texture2D texture,out Rectangle source,out ForageForm form)
    {
        texture=null!;source=default;form=default;
        if(item!=null && (item.GetType()!=typeof(StardewValley.Object) &&
            item.GetType()!=typeof(StardewValley.Objects.ColoredObject) ||
            ((StardewValley.Object)item).bigCraftable.Value || item.IsRecipe))return false;
        string? id=item?.QualifiedItemId??fallback;
        if(id==null)return false;
        if(!id.StartsWith('('))id="(O)"+id;
        if(!DropGeometry.Collectible(id) || ItemRegistry.GetData(id) is not { } data)return false;
        texture=data.GetTexture();
        bool secondary=texture==Game1.objectSpriteSheet_2;
        if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color ||
            texture!=Game1.objectSpriteSheet && !secondary)return false;
        source=data.GetSourceRect(0,item?.ParentSheetIndex);
        if(source.Width!=16 || source.Height!=16 || !texture.Bounds.Contains(source))return false;
        form=ForageArt.Match(id,texture.Width/16,source.X,source.Y,secondary);
        return DropGeometry.Collectible(form);
    }

    internal void Read(GameLocation? location,MapWindow area)
    {
        next.Clear();
        if(Carried is { } held)ReadCarried(held.Item,held.Position,area);
        if(Intake is { } taking && Intake!=Carried)ReadCarried(taking.Item,taking.Position,area);
        if(location==null || location!=Game1.currentLocation)return;
        var view=Game1.viewport;
        foreach(var drop in location.debris)
        {
            if(drop.item==null && drop.itemId.Value==null)
            {
                if(!drop.chunksMoveTowardPlayer && !drop.isSinking.Value &&
                    drop.debrisType.Value==Debris.DebrisType.CHUNKS)ReadChips(drop,area);
                continue;
            }
            if(!Resolve(drop,out var texture,out var frame,out var form))continue;

            if(SourceFor(drop.item,texture,frame,form) is not { } art)continue;
            bool menu=drop.item!=null;
            int count=menu?Math.Min(1,drop.Chunks.Count):drop.Chunks.Count;
            bool resource=!menu && drop.debrisType.Value==Debris.DebrisType.RESOURCE;
            bool fish=!menu && drop.floppingFish.Value;
            float scale=resource || fish?1:.8f+.1f*drop.itemQuality;
            for(int i=0;i<count;i++)
            {
                var chunk=drop.Chunks[i];
                var position=chunk.GetVisualPosition();
                if(!NearView(position))continue;
                var source=resource && chunk.randomOffset!=0
                    ?ItemRegistry.GetDataOrErrorItem(drop.itemId.Value).GetSourceRect(chunk.randomOffset):frame;
                if(source.Width!=16 || source.Height!=16 || !texture.Bounds.Contains(source))continue;
                var p=DropGeometry.Project(position.X,position.Y,drop.chunkFinalYLevel,scale,menu,
                    fish && chunk.bounces%2==0,view.X,view.Y,area.X,area.Y);
                // The landing Y stops tracking a chunk once a magnet
                // pulls it across the map. Follow its current support.
                if(drop.chunksMoveTowardPlayer)p=p with {Rise=0};
                Add(texture,art with {Frame=source},p);
            }
        }
    }

    static Source? SourceFor(Item? item,Texture2D texture,Rectangle frame,ForageForm form)
    {
        var dye=item as StardewValley.Objects.ColoredObject;
        Rectangle? overlay=null;
        if(dye!=null && !dye.ColorSameIndexAsParentSheetIndex)
        {
            var layer=ItemRegistry.GetDataOrErrorItem(dye.QualifiedItemId).GetSourceRect(1,dye.ParentSheetIndex);
            if(layer.Width!=16 || layer.Height!=16 || !texture.Bounds.Contains(layer))return null;
            overlay=layer;
        }
        return new(frame,form,ChipForm.None,dye?.color.Value.PackedValue??uint.MaxValue,overlay);
    }

    void ReadCarried(StardewValley.Object item,Vector2 position,MapWindow area)
    {
        if(!NearView(position) || !Resolve(item,null,out var texture,out var frame,out var form) ||
            SourceFor(item,texture,frame,form) is not { } art)return;
        var view=Game1.viewport;
        var pose=DropGeometry.Project(position.X,position.Y,0,1,false,false,view.X,view.Y,area.X,area.Y);
        var foot=Game1.player.mount?.GetBoundingBox()??Game1.player.GetBoundingBox();
        Add(texture,art,pose,(foot.Center.X/4-area.X,foot.Bottom/4-area.Y));
    }

    void ReadChips(Debris drop,MapWindow area)
    {
        var texture=Game1.debrisSpriteSheet;
        const int size=16;
        if(texture==null || texture.IsDisposed || texture.Format!=SurfaceFormat.Color || texture.Width!=2*size)return;
        var view=Game1.viewport;
        float scale=drop.scale.Value;
        // The stock chunk frames use whole, half and quarter scales.
        // Leave custom interpolated scales to the native draw.
        if(!float.IsFinite(scale) || scale is <.25f or >2 ||
            Math.Abs(scale*20-MathF.Round(scale*20))>.0001f)return;
        foreach(var chunk in drop.Chunks)
        {
            int index=drop.chunkType.Value+chunk.randomOffset;
            var chip=ResourceChip.Frame(index);
            if(chip==ChipForm.None)continue;
            var position=chunk.position.Value;
            if(!NearView(position))continue;
            var source=new Rectangle(index%2*size,index/2*size,size,size);
            if(!texture.Bounds.Contains(source))continue;
            var p=DropGeometry.Project(position.X,position.Y,drop.chunkFinalYLevel,scale,false,false,
                view.X,view.Y,area.X,area.Y);
            Add(texture,new(source,ForageForm.None,chip,drop.chunksColor.Value.PackedValue),p);
        }
    }

    static bool NearView(Vector2 position)
    {
        var view=Game1.viewport;
        return float.IsFinite(position.X) && float.IsFinite(position.Y) &&
            position.X>=view.X-640 && position.X<=view.X+view.Width+640 &&
            position.Y>=view.Y-640 && position.Y<=view.Y+view.Height+640;
    }

    void Add(Texture2D texture,Source source,DropGeometry.Projection pose,(int X,int Y)? foot=null)
    {
        var atlas=textures.GetOrCreateValue(texture);
        if(!atlas.TryGetValue(source,out var art))
        {
            var colors=new Color[256];
            ShadowTextures.Crop(texture,source.Frame,colors);
            var ink=Array.ConvertAll(colors,color=>color.PackedValue);
            if(source.Overlay is { } layer)
            {
                ShadowTextures.Crop(texture,layer,colors);
                TabletopPlacement.Tint(ink,Array.ConvertAll(colors,c=>c.PackedValue),source.Tint);
            }
            else if(source.Tint!=uint.MaxValue)TabletopPlacement.Tint(ink,ReadOnlySpan<uint>.Empty,source.Tint);
            art=new(ink,source.Item,source.Chip);
            if(atlas.Count>=192)atlas.Clear();
            atlas[source]=art;
        }
        var key=new Variant(art,pose.Scale,pose.PhaseX,pose.PhaseY,pose.Flip);
        if(!variants.TryGetValue(key,out var model))
        {
            model=art.Fit(key.Scale,key.X,key.Y,key.Flip);
            if(variants.Count>=384)variants.Clear();
            variants[key]=model;
        }
        if(model==null)return;
        var previous=next.Count<last.Count?last[next.Count]:null;
        next.Add(foot.HasValue?model.Carry(pose.Left,pose.Top,foot.Value,previous):source.Chip==ChipForm.None
            ?model.PlacePickup(pose.Left,pose.Top,pose.Rise,previous)
            :model.Place(pose.Left,pose.Top,previous,pose.Rise));
    }
}
