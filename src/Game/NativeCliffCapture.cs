using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(NativeCliffTurn.Site Site,CliffDraw[] Stone,Atlas Palette)> nativeCliffTurns=new();

    void ReadNativeCliffTurns(MapLayer walls,MapLayer? back,Func<TileSheet,Atlas> read)
    {
        StaticTile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight && layer.Tiles[x,y] is StaticTile tile && tile.TileSheet.SheetWidth==25 &&
            ShoreCatalog.Family(tile.TileSheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)?tile:null;
        int Wall(int x,int y)=>At(walls,x,y)?.TileIndex??-1;
        int Floor(int x,int y)=>At(back,x,y)?.TileIndex??-1;
        if(locationName=="Mountain" && NativeCliffTurn.Mountain(Wall))
            Add(NativeCliffTurn.MountainWest);
        if((locationName is "Farm" or "Farm_FourCorners") &&
            NativeCliffTurn.FourCorners(Wall,Floor))
            Add(NativeCliffTurn.FourCornersSouth);

        void Add(NativeCliffTurn.Site site)
        {
            if(region.X>=site.Left+site.Width || region.X+w<=site.Left ||
                region.Y>=site.Top+site.Height || region.Y+h<=site.Top)return;
            int first=site.Left/16,top=site.Top/16,columns=site.Width/16,rows=site.Height/16;
            if(At(walls,first,top+rows-1) is not { } foot ||
                read(foot.TileSheet) is not {Width:400,Height:>=352,Art:not null} palette)return;
            var cells=new CliffDraw[columns*rows];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                var tile=At(walls,first+x,top+y);
                if(tile?.TileSheet!=foot.TileSheet || tile.TileIndex<0 || tile.TileIndex/25>=palette.Height/16)continue;
                cells[y*columns+x]=new(palette,tile.TileIndex,false);
            }
            nativeCliffTurns.Add((site,cells,palette));
        }
    }

    void FitNativeCliffArt()
    {
        foreach(var (site,stone,palette) in nativeCliffTurns)
        {
            int columns=site.Width/16;
            uint Turf(int id,int x,int y)=>new CliffDraw(palette,id,false).Ink(x,y).Ink;
            var relief=new CliffReliefField(site.Width,site.Height,
                (x,y)=>stone[y/16*columns+x/16].Ink(x%16,y%16),CliffProfile.TurfPalette(Turf));
            profiles.NativeCliffTurns.Add(new(site,relief));
        }
    }
}
