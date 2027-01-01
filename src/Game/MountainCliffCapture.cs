using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{

    readonly List<(int X,int Y,CliffDraw Draw)> mountainMinePaint=new();

    void ReadMineCliff(MapLayer walls,MapLayer? back,MapLayer? front,Func<TileSheet,Atlas> read)
    {
        Tile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
        bool Outdoor(TileSheet sheet)=>sheet.SheetWidth==25 &&
            ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase);
        int TileId(MapLayer? layer,int x,int y)=>At(layer,x,y) is StaticTile tile &&
            Outdoor(tile.TileSheet)?tile.TileIndex:-1;
        const int left=MountainMineCliff.Left,right=MountainMineCliff.Right,bottom=MountainMineCliff.Bottom;
        if(region.Y>=bottom || region.X+w<=left || region.X>=right)return;
        int Floor(int x,int y)=>TileId(back,x,y);
        int Rock(int x,int y)=>(At(walls,x,y)??At(front,x,y)??At(back,x,y)) is StaticTile tile &&
            Outdoor(tile.TileSheet)?tile.TileIndex:-1;
        if(!MountainMineCliff.Native((x,y)=>TileId(walls,x,y),Floor) || !MinePortal.NativeWall(Rock,Floor))return;
        for(int y=0;y<bottom/16;y++)
        for(int x=left/16;x<right/16;x++)
            if(At(walls,x,y) is StaticTile stone &&
                MapCliffDraw("Mountain",walls.Id,x,y,stone,read) is { } draw)
                mountainMinePaint.Add((x*16-left,y*16,draw));
    }

    void FitMineCliffArt()
    {
        if(FitSolidCourseInk(mountainMinePaint,MountainMineCliff.Right-MountainMineCliff.Left,
            MountainMineCliff.Bottom) is { } mine)
        {
            profiles.MountainMineCourse=new(mine.Relief);
            profiles.MountainMineInk=mine.Ink;
        }
    }

    static (CliffReliefField Relief,SpriteProfiles Ink)? FitSolidCourseInk(
        List<(int X,int Y,CliffDraw Draw)> paint,int width,int height)
    {
        var palette=paint.FirstOrDefault(p=>p.Draw.Sheet?.Width==400).Draw.Sheet;
        if(palette is not {Height:>=352,Art:{ } turf} || FitCliffInk(paint,width,height) is not { } ink)return null;
        int stride=width/16;
        var rock=new CliffDraw[stride*height/16];
        foreach(var (x,y,draw) in paint)rock[y/16*stride+x/16]=draw;
        uint Turf(int id,int x,int y)=>turf[(id/25*16+y)*400+id%25*16+x].PackedValue;
        var relief=new CliffReliefField(width,height,
            (x,y)=>rock[y/16*stride+x/16].Ink(x%16,y%16),CliffProfile.TurfPalette(Turf));
        return (relief,ink);
    }

}
