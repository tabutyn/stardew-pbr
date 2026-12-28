using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(int Cell,Atlas Sheet,CliffArt Art)> cliffArt=new();

    bool farmCourses;

    // Resolve IDs on the game thread, even when the crown is just outside
    // the capture. Refuse a mixed-sheet column or a different atlas grid.
    void ReadCliffs(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Buildings") is not { } layer)return;
        // Identify the stock layout on the whole map. A small capture
        // of upper grass may not contain any of its supporting walls.
        farmCourses=Standard && layer.LayerWidth*16==StandardFarmLines.Width &&
            layer.LayerHeight*16==StandardFarmLines.Height &&
            StandardFarmLines.Native((x,y)=>layer.Tiles[x,y] is { } t && t.TileSheet.SheetWidth==25 &&
                ShoreCatalog.Family(t.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)
                    ?t.TileIndex:-1);
        var sheets=new Dictionary<xTile.Tiles.TileSheet,Atlas>();
        int cols=(w+15)/16;
        bool guided=farmCourses || world.ForestBluffs || tileData.Any(t=>t.BackwoodsBand!=0);
        var front=location.Map.GetLayer("Front");
        for(int i=0;i<tileData.Length;i++)
        {
            int foot=tileData[i].CliffFoot;
            if(foot==0 && !guided)continue;
            int x=region.X/16+i%cols,y=region.Y/16+i/cols;
            if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight)continue;
            // Look past an overlay only if the whole same-atlas course
            // matches. Resolve these against the map, even across crops.
            bool hasFront=front!=null && x<front.LayerWidth && y<front.LayerHeight;
            var tile=layer.Tiles[x,y];
            CliffArt? Course(bool overlay)
            {
                if(tile==null || tile.TileSheet.SheetWidth!=25 || !guided && tile.TileIndex!=foot)return null;
                int id=tile.TileIndex;
                if(id is not (365 or 370 or 371 or 396 or 442 or 443 or >=539 and <=548 or
                    1708 or 1710 or >=1956 and <=1958))return null;
                if(!ShoreCatalog.Family(tile.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))return null;
                int Above(int n)
                {
                    if(y<n)return -1;
                    if(overlay && front!.Tiles[x,y-n] is { } f && f.TileSheet==tile.TileSheet)return f.TileIndex;
                    return layer.Tiles[x,y-n] is { } t && t.TileSheet==tile.TileSheet?t.TileIndex:-1;
                }
                int frontCrest=hasFront && y>=3 &&
                    front!.Tiles[x,y-3] is xTile.Tiles.StaticTile crown && crown.TileSheet==tile.TileSheet
                        ?crown.TileIndex:-1;
                return CliffArt.Match(id,Above,frontCrest) ??
                    (world.ForestBluffs && y>=96?CliffArt.DoubleCourse(id,Above):null);
            }
            var match=Course(false);
            if(!match.HasValue && guided && hasFront && front!.Tiles[x,y] is { } overlay)
            {
                tile=overlay;
                match=Course(true);
            }
            if(match is not { } art || tile==null)continue;
            if(!sheets.TryGetValue(tile.TileSheet,out var sheet))
                sheets[tile.TileSheet]=sheet=read(Game1.content.Load<Texture2D>(tile.TileSheet.ImageSource));
            int last=Math.Max(Math.Max(art.Crest,art.Cap),Math.Max(Math.Max(art.Foot,art.Lower),art.Upper));
            if(sheet is { Width:400,Height:>=352,Art:not null } && (last/25+1)*16<=sheet.Height)
                cliffArt.Add((i,sheet,art));
        }
    }

    void FitCliffs()
    {
        if(cliffArt.Count==0)return;
        int cols=(w+15)/16;
        var cache=new Dictionary<(Atlas,CliffArt),CliffProfile>();
        var palettes=new Dictionary<Atlas,HashSet<uint>>();
        foreach(var (cell,sheet,art) in cliffArt)
        {
            if(!cache.TryGetValue((sheet,art),out var profile))
            {
                uint Ink(int tile,int u,int v)=>sheet.Art![(tile/25*16+v)*sheet.Width+tile%25*16+u].PackedValue;
                if(!palettes.TryGetValue(sheet,out var palette))palettes[sheet]=palette=CliffProfile.TurfPalette(Ink);
                cache[(sheet,art)]=profile=new(art,Ink,palette);
            }
            if(Standard)profiles.RegisterCliff(cell%cols,cell/cols,profile);
            tileData[cell]=tileData[cell] with {Cliff=profile};
        }
    }
}
