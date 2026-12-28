using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(int Left,bool West,CliffDraw[] Rock,Atlas Palette)> mountainTrailBanks=new();

    void ReadMountainTrailCliffs(MapLayer walls,MapLayer? back,Func<TileSheet,Atlas> read)
    {
        Tile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
        bool Outdoor(TileSheet sheet)=>sheet.SheetWidth==25 &&
            ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase);
        int TileId(MapLayer? layer,int x,int y)=>At(layer,x,y) is StaticTile tile &&
            Outdoor(tile.TileSheet)?tile.TileIndex:-1;
        if(region.Y>=StairCliffBank.Height ||
            !MountainTrailSteps.Native((x,y)=>TileId(back,x,y),(x,y)=>TileId(walls,x,y)))return;
        var stone=At(walls,8,4)!;
        if(read(stone.TileSheet) is not {Width:400,Height:>=352,Art:not null} palette)return;
        Add(MountainTrailSteps.Left-StairCliffBank.Width,west:true);
        Add(MountainTrailSteps.Right,west:false);

        void Add(int left,bool west)
        {
            bool adjoining=west && region.X+w>NativeCliffTurn.MountainWest.Left && region.X<left;
            if(!adjoining && (region.X>=left+StairCliffBank.Width || region.X+w<=left))return;
            const int columns=StairCliffBank.Width/16,rows=StairCliffBank.Height/16;
            var art=new CliffDraw[rows*columns];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                if(At(walls,left/16+x,y) is not StaticTile tile)continue;
                var native=tile.TileSheet;
                bool middle=Outdoor(native) || native.SheetWidth==16 &&
                    ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase);
                if(!middle || read(native) is not {Art:not null} sheet || sheet.Width!=native.SheetWidth*16 ||
                    tile.TileIndex<0 || tile.TileIndex/native.SheetWidth>=sheet.Height/16)continue;
                art[y*columns+x]=new(sheet,tile.TileIndex,false);
            }
            mountainTrailBanks.Add((left,west,art,palette));
        }
    }

    void FitMountainTrailCliffArt()
    {
        const int columns=StairCliffBank.Width/16;
        foreach(var (left,west,rock,palette) in mountainTrailBanks)
        {
            uint Turf(int id,int x,int y)=>palette.Art![(id/25*16+y)*400+id%25*16+x].PackedValue;
            var relief=new CliffReliefField(StairCliffBank.Width,StairCliffBank.Height,
                (x,y)=>rock[y/16*columns+x/16].Ink(x%16,y%16),CliffProfile.TurfPalette(Turf));
            profiles.MountainTrailCliffs.Add(new(left,west,relief));
        }
    }
}
