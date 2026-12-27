using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(int Cell,Atlas Sheet,CliffArt Art)> cliffArt=new();

    // Resolve IDs on the game thread, even when the crown is just outside
    // the capture. Refuse a mixed-sheet column or a different atlas grid.
    void ReadCliffs(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Buildings") is not { } layer)return;
        var sheets=new Dictionary<xTile.Tiles.TileSheet,Atlas>();
        int cols=(w+15)/16;
        for(int i=0;i<tileData.Length;i++)
        {
            int foot=tileData[i].CliffFoot;
            if(foot==0)continue;
            int x=region.X/16+i%cols,y=region.Y/16+i/cols;
            if((uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight || layer.Tiles[x,y] is not { } tile ||
                tile.TileIndex!=foot || tile.TileSheet.SheetWidth!=25 ||
                !ShoreCatalog.Family(tile.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))continue;
            int Above(int n)=>y>=n && layer.Tiles[x,y-n] is { } t && t.TileSheet==tile.TileSheet?t.TileIndex:-1;
            if(CliffArt.Match(foot,Above) is not { } art)continue;
            if(!sheets.TryGetValue(tile.TileSheet,out var sheet))
                sheets[tile.TileSheet]=sheet=read(Game1.content.Load<Texture2D>(tile.TileSheet.ImageSource));
            if(sheet is { Width:400,Height:>=352,Art:not null })cliffArt.Add((i,sheet,art));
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
            else tileData[cell]=tileData[cell] with {Cliff=profile};
        }
    }
}
