using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;
using Size=xTile.Dimensions.Size;

namespace StardewPBR;

// Shared by the developer yard and the offline audit. Preserve the coordinate
// system so the terrain solver can still identify map-specific formations.
// Never modify a cached game map or import warps, actions, NPC paths or events.
internal sealed class ReviewCliffMap
{
    internal readonly xTile.Map Map=new();
    internal readonly bool[,] Water;
    internal readonly Dictionary<(int X,int Y),string[]> Stations=new();
    readonly Dictionary<(int,int),string?[]> overlaps=new();

    internal string? Hit(int x,int y)
    {
        if(x<0 || y<0)return null;
        var key=(x/16,y/16);
        if(overlaps.TryGetValue(key,out var pixels))return pixels[x%16+y%16*16];
        return Stations.GetValueOrDefault(key)?[0];
    }

    internal (int X,int Y)? Landing(int x,int y,Func<int,int,bool> passable)
    {
        var floor=Map.GetLayer("Back")!;
        bool CanStand(int col,int row)=>!Water[col,row] && floor.Tiles[col,row]!=null && passable(col,row);
        if((uint)x<floor.LayerWidth && (uint)y<floor.LayerHeight && CanStand(x,y))return (x,y);
        (int X,int Y)? closest=null;
        int distance=int.MaxValue;
        for(int row=0;row<floor.LayerHeight;row++)
        for(int col=0;col<floor.LayerWidth;col++)
        {
            int dx=col-x,dy=row-y,d=dx*dx+dy*dy;
            if(d>=distance || !CanStand(col,row))continue;
            closest=(col,row);
            distance=d;
        }
        return closest;
    }

    internal static string Sheet(string source,string season)
    {
        string path=Terrain.MapAsset(source);
        // Ginger Island always uses the summer outdoor art. Only change
        // the season on maps authored with a spring tilesheet family.
        return "Maps/"+(path.StartsWith("spring_",StringComparison.OrdinalIgnoreCase)
            ?season+path[6..]:path);
    }

    internal static bool VineWall(xTile.Layers.Layer layer,int x,int y)
    {
        if(y<3 || (uint)y>=layer.LayerHeight || (uint)x>=layer.LayerWidth ||
            layer.Tiles[x,y] is not {TileIndex:542 or 543} foot || foot.TileSheet.SheetWidth!=25 ||
            !ShoreCatalog.Family(foot.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase) ||
            layer.Tiles[x,y-3] is not { } cap || cap.TileSheet!=foot.TileSheet ||
            layer.Tiles[x,y-2] is not { } upper || layer.Tiles[x,y-1] is not { } lower ||
            upper.TileSheet!=lower.TileSheet || upper.TileSheet.SheetWidth!=32 ||
            !IslandArt.IsSheet(upper.TileSheet.ImageSource))return false;
        return CliffArt.VineCourse(cap.TileIndex,upper.TileIndex,lower.TileIndex,foot.TileIndex);
    }

    internal ReviewCliffMap(CliffVisit visit,xTile.Map original,string season,Func<string,int,int,byte> alpha)
    {
        var floor=original.GetLayer("Back")??throw new InvalidDataException(visit.Asset+" lacks a floor.");
        int width=floor.LayerWidth,height=floor.LayerHeight;
        Water=new bool[width,height];
        if(!visit.Underground)Map.Properties["Outdoors"]="T";
        Map.Properties["NoFishing"]="T";
        var sheets=new Dictionary<TileSheet,TileSheet>();
        var families=new Dictionary<TileSheet,string>();
        var candidates=new HashSet<(int,int)>();
        var names=new Dictionary<(TileSheet,int),string>();
        foreach(var source in original.TileSheets)
        {
            if(Terrain.MapAsset(source.ImageSource).Equals("paths",StringComparison.OrdinalIgnoreCase))continue;
            var asset=Sheet(source.ImageSource,season);
            var sheet=new TileSheet(source.Id,Map,asset,source.SheetSize,source.TileSize);
            sheets[source]=sheet;
            families[sheet]=ShoreCatalog.Family(asset);
            Map.AddTileSheet(sheet);
        }
        bool aboveCut=false;
        foreach(var old in original.Layers)
        {
            if(!visualLayers.Any(n=>old.Id.StartsWith(n,StringComparison.Ordinal)))continue;
            var layer=new MapLayer(old.Id,Map,new Size(width,height),new Size(64,64));
            Map.AddLayer(layer);
            // Keep the layer objects required by the game even when the
            // dedicated cutaway stops before an opaque foreground.
            if(aboveCut)continue;
            aboveCut=old.Id==visit.Through;
            StaticTile Copy(StaticTile cell)=>new(layer,sheets[cell.TileSheet],cell.BlendMode,cell.TileIndex);
            for(int y=0;y<Math.Min(height,old.LayerHeight);y++)
            for(int x=0;x<Math.Min(width,old.LayerWidth);x++)
            {
                if(old.Tiles[x,y] is not { } tile || !sheets.ContainsKey(tile.TileSheet))continue;
                // Freeze only the paired cliff stamps. Otherwise a note
                // can switch to a different model between hit and save.
                if(tile is AnimatedTile wave && wave.TileFrames.Length==2 &&
                    wave.TileFrames.All(t=>CliffVisit.Target(visit.Source,families[sheets[t.TileSheet]],old.Id,x,y,t.TileIndex)))
                    tile=wave.TileFrames[visit.Phase];
                var clone=layer.Tiles[x,y]=tile is AnimatedTile animated?
                    new AnimatedTile(layer,animated.TileFrames.Select(Copy).ToArray(),animated.FrameInterval):
                    Copy((StaticTile)tile);
                // The door identity is a visual anchor for building assemblies.
                // A private metadata key cannot execute a warp or open a shop.
                if(old.Id=="Buildings" && (tile.Properties.TryGetValue("Action",out var command) ||
                    tile.TileIndexProperties.TryGetValue("Action",out command)))
                    clone.Properties[ArtAnchor]=command;
                foreach(string key in properties)
                    if(tile.Properties.TryGetValue(key,out var value) || tile.TileIndexProperties.TryGetValue(key,out value))
                        clone.Properties[key]=value;
                if(old.Id=="Back" && clone.Properties.ContainsKey("Water"))Water[x,y]=true;
                if(IsTarget(layer.Id,clone,x,y))candidates.Add((x,y));
            }
        }
        if(visit.Through!=null && !aboveCut)
            throw new InvalidDataException(visit.Asset+" lacks layer "+visit.Through);
        bool IsTarget(string layer,Tile t,int x,int y)=>
            t is StaticTile && CliffVisit.Target(visit.Source,families[t.TileSheet],layer,x,y,t.TileIndex);

        // A single column can contain a cap on Front and another wall on
        // Buildings. Route each exposed pixel to its own source frame.
        var pixels=new string?[256];
        foreach(var (x,y) in candidates)
        {
            Array.Clear(pixels);
            foreach(var layer in Map.Layers)
            {
                if(layer.Tiles[x,y] is not { } t)continue;
                string? model=null;
                if(IsTarget(layer.Id,t,x,y))
                {
                    var key=(t.TileSheet,t.TileIndex);
                    if(!names.TryGetValue(key,out model))
                        names[key]=model=CliffVisit.Id(families[t.TileSheet],t.TileIndex);
                }
                for(int i=0;i<256;i++)
                    if(alpha(t.TileSheet.ImageSource,t.TileIndex,i)>=128)pixels[i]=model;
            }
            var models=pixels.OfType<string>().Distinct().ToArray();
            if(models.Length==0)continue;
            Stations[(x,y)]=models;
            if(models.Length>1 || Array.IndexOf(pixels,null)>=0)overlaps[(x,y)]=(string?[])pixels.Clone();
        }
    }

    internal const string ArtAnchor="StardewPBR.ArtAnchor";
    internal static string Anchor(Tile tile)=>tile.Properties.TryGetValue(ArtAnchor,out var value) ||
        tile.Properties.TryGetValue("Action",out value) || tile.TileIndexProperties.TryGetValue("Action",out value)
        ?value?.ToString()??"":"";

    static readonly string[] visualLayers={"Back","Buildings","Front","AlwaysFront"};
    static readonly string[] properties={"Water","Passable","Type","NPCBarrier","NoFurniture","NoSpawn"};
}
