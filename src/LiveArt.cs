using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

// Invalidation can arrive inside another draw or asset callback. Resolve it
// once the game has propagated the changed assets, before the next draw.
// Workers may finish with the old immutable cutouts while we prepare new ones.
internal sealed partial class LiveObjects
{
    internal readonly SceneArt Background=new();
    readonly SceneArt itemArt=new(),machineArt=new(),gateArt=new();

    sealed class Sheet
    {
        public readonly string Asset;
        public readonly Func<Texture2D?> Current;
        public readonly SheetCoverage Coverage;
        public Color[] Art;
        public Sheet(Texture2D tex,Color[] art,Func<Texture2D?> current)
        {
            Asset=tex.Name;
            Current=current;
            Coverage=new(tex.Width,tex.Height);
            Art=art;
        }
    }
    readonly List<Sheet> sharedSheets=new();

    internal SheetCoverage? TraceSheet(Texture2D texture,Color[] pixels)
    {
        if(!atlases.ContainsKey(texture) || string.IsNullOrEmpty(texture.Name))return null;
        Func<Texture2D?>? read=texture==Game1.objectSpriteSheet?static ()=>Game1.objectSpriteSheet:
            texture==Game1.objectSpriteSheet_2?static ()=>Game1.objectSpriteSheet_2:
            texture==Game1.bigCraftableSpriteSheet?static ()=>Game1.bigCraftableSpriteSheet:null;
        if(read==null)return null;
        var sheet=new Sheet(texture,pixels,read);
        sharedSheets.Add(sheet);
        return sheet.Coverage;
    }

    internal bool Reload(GameLocation location,SceneArt batch)
    {
        screens.Clear();
        bool structural=Background.AffectedBy(batch);
        if(leafPixels.Keys.Any(t=>batch.Contains(t.Name)))
        {
            leafModels.Clear();
            leafPixels.Clear();
            structural=true;
        }
        bool items=itemArt.AffectedBy(batch) || batch.Contains("Data/Objects");
        bool processors=machineArt.AffectedBy(batch) || batch.Contains("Data/BigCraftables");
        foreach(var texture in atlases.Keys.Where(t=>batch.Contains(t.Name)).ToArray())
            atlases.Remove(texture);
        foreach(var sheet in sharedSheets)
        {
            if(!batch.Contains(sheet.Asset))continue;
            if(sheet.Current() is not { } texture || Atlas(texture) is not { } pixels ||
                !sheet.Coverage.Matches(sheet.Art,pixels,texture.Width,texture.Height))
                structural=true;
            else sheet.Art=pixels;
        }

        bool changed=false;
        if(items)
        {
            // A changed product may share a sheet with thousands of
            // stones or forage objects. Compare one frame per distinct ID
            // before discarding any live shapes from that sheet.
            var previous=new Dictionary<string,Color[]>();
            foreach(var ((id,offset,index),image) in art)
                if(offset==0 && index==null && id!="#bubble")previous[id]=image;
            art.Clear();
            products.Clear();
            bubble=compact=null;
            var dirty=new HashSet<string>();
            foreach(var (id,image) in previous)
                if(Pixels(id,false) is not { } fresh || !fresh.AsSpan().SequenceEqual(image))dirty.Add(id);
            foreach(var key in models.Keys.Where(k=>dirty.Contains(k.Id)).ToArray())models.Remove(key);
            foreach(var tile in pickups.Keys.ToArray())
            {
                if(machines.ContainsKey(tile) || chests.ContainsKey(tile) || irrigation.ContainsKey(tile) ||
                    !dirty.Contains(placed[tile].QualifiedItemId))continue;
                if(!Add(tile,placed[tile]))
                {
                    pickups.Remove(tile);
                    structural=true;
                }
                changed=true;
            }
            structural|=SyncIrrigation(reload:true);
            foreach(var machine in machines.Values)
            {
                // Even if the item ID stayed the same, discard the old
                // captured tint and re-read art at the next presentation.
                machine.AtCapture=null;
                machine.Initialized=false;
            }
        }
        if(processors)
        {
            structural|=pots.Count!=0;
            machineFrames.Clear();
            petterPixels=null;Array.Clear(petterFrames);pettersDirty=true;
            structural|=SyncChests(ref changed,reload:true);
            foreach(var (tile,machine) in machines)
            {
                if(machine.Body==null)continue;
                if(!SetBody(tile,machine,machine.Design==Design.AutoPetter?1:MachinePose.Offset(machine.Source)))
                {
                    machine.Body=null;
                    pickups.Remove(tile);
                    structural=true;
                }
                changed=true;
            }
        }
        if(changed)sheets.Replace(pickups.Values);
        if(gateArt.AffectedBy(batch))
        {
            postArt.Clear();
            foreach(var gate in gates.Values)
            {
                Array.Clear(gate.Shapes);
                gate.Draw=null;
            }
        }
        if(Crops.Art.AffectedBy(batch))
        {
            structural|=pots.Count!=0;
            var crops=new LiveCrops(location,area);
            structural|=!Crops.SameOwnership(crops);
            Crops=crops;
        }
        if(Resources.Art.AffectedBy(batch))structural|=Resources.Sync(reload:true);
        if(Trees.Art.AffectedBy(batch) || batch.Contains("Data/WildTrees"))
        {
            var trees=new LiveTrees(location,area);
            structural|=!Trees.SameOwnership(trees);
            Trees=trees;
        }
        if(Pasture.Art.AffectedBy(batch))
        {
            var pasture=new LiveGrass(location,area);
            structural|=!Pasture.SameOwnership(pasture);
            Pasture=pasture;
        }
        if(Furniture.Art.AffectedBy(batch))
        {
            var furniture=new LiveFurniture(location,area);
            structural|=!Furniture.SameOwnership(furniture);
            Furniture=furniture;
        }
        return structural;
    }
}
