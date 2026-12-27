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
        bool guided=farmCourses || tileData.Any(t=>t.BackwoodsBand!=0);
        for(int i=0;i<tileData.Length;i++)
        {
            int foot=tileData[i].CliffFoot;
            if(foot==0 && !guided)continue;
            int x=region.X/16+i%cols,y=region.Y/16+i/cols;
            if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight || layer.Tiles[x,y] is not { } tile ||
                tile.TileSheet.SheetWidth!=25)continue;
            // Some transition stones, the cave jambs and the shrine
            // replace the ordinary foot. They are art, not extra rises.
            if(farmCourses && tileData[i].TaperFoot!=0)foot=tile.TileIndex;
            if(foot==0 && tile.TileIndex is 542 or 544 or 1708 or 1710 or >=1956 and <=1958)
                foot=tile.TileIndex;
            if(foot==0 || tile.TileIndex!=foot ||
                !ShoreCatalog.Family(tile.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
            int Above(int n)=>y>=n && layer.Tiles[x,y-n] is { } t && t.TileSheet==tile.TileSheet?t.TileIndex:-1;
            if(CliffArt.Match(foot,Above) is not { } art)continue;
            if(!sheets.TryGetValue(tile.TileSheet,out var sheet))
                sheets[tile.TileSheet]=sheet=read(Game1.content.Load<Texture2D>(tile.TileSheet.ImageSource));
            if(sheet is { Width:400,Height:>=352,Art:not null } && (foot/25+1)*16<=sheet.Height)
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
