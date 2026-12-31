using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly List<(int Left,bool West,CliffDraw[] Rock,Atlas Palette)> mountainTrailBanks=new();

    readonly List<(int X,int Y,CliffDraw Draw)> mountainEastPaint=new(),mountainMinePaint=new();

    void ReadMountainTrailCliffs(MapLayer walls,MapLayer? back,MapLayer? front,Func<TileSheet,Atlas> read)
    {
        Tile? At(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
            (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
        bool Outdoor(TileSheet sheet)=>sheet.SheetWidth==25 &&
            ShoreCatalog.Family(sheet.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase);
        int TileId(MapLayer? layer,int x,int y)=>At(layer,x,y) is StaticTile tile &&
            Outdoor(tile.TileSheet)?tile.TileIndex:-1;
        ReadMountainMineCliff();
        if(terrainSprites.UsesAssets)return;
        if(!MountainTrailSteps.Native((x,y)=>TileId(back,x,y),(x,y)=>TileId(walls,x,y)))return;
        var stone=At(walls,8,4)!;
        if(read(stone.TileSheet) is not {Width:400,Height:>=352,Art:not null} palette)return;
        ReadMountainEastCliff();
        if(region.Y>=StairCliffBank.Height)return;
        Add(MountainTrailSteps.Left-StairCliffBank.Width,west:true);
        Add(MountainTrailSteps.Right,west:false);

        void ReadMountainEastCliff()
        {
            if(region.Y>=MountainEastCliff.Bottom || region.X+w<=MountainEastCliff.Left ||
                region.X>=MountainEastCliff.Right)return;
            int Mixed(int x,int y)=>At(walls,x,y) is StaticTile tile && tile.TileSheet.SheetWidth==16 &&
                ShoreCatalog.Family(tile.TileSheet.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)
                ?tile.TileIndex:-1;
            if(!MountainEastCliff.Native((x,y)=>TileId(walls,x,y),Mixed))return;
            ReadStone(mountainEastPaint,MountainEastCliff.Left,MountainEastCliff.Right,MountainEastCliff.Bottom);
        }

        void ReadMountainMineCliff()
        {
            if(region.Y>=MountainMineCliff.Bottom || region.X+w<=MountainMineCliff.Left ||
                region.X>=MountainMineCliff.Right)return;
            int Floor(int x,int y)=>TileId(back,x,y);
            int Rock(int x,int y)=>(At(walls,x,y)??At(front,x,y)??At(back,x,y)) is StaticTile tile &&
                Outdoor(tile.TileSheet)?tile.TileIndex:-1;
            if(!MountainMineCliff.Native((x,y)=>TileId(walls,x,y),Floor) || !MinePortal.NativeWall(Rock,Floor))return;
            ReadStone(mountainMinePaint,MountainMineCliff.Left,MountainMineCliff.Right,MountainMineCliff.Bottom);
        }

        void ReadStone(List<(int X,int Y,CliffDraw Draw)> paint,int left,int right,int bottom)
        {
            for(int y=0;y<bottom/16;y++)
            for(int x=left/16;x<right/16;x++)
                if(At(walls,x,y) is StaticTile stone &&
                    MapCliffDraw("Mountain",walls.Id,x,y,stone,read) is { } draw)
                    paint.Add((x*16-left,y*16,draw));
        }

        void Add(int left,bool west)
        {
            bool adjoining=west
                ?region.X+w>NativeCliffTurn.MountainWest.Left && region.X<left
                :mountainEastPaint.Count!=0 && region.X<MountainEastCliff.Left+10;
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
        if(FitSolidCourseInk(mountainEastPaint,MountainEastCliff.Right-MountainEastCliff.Left,
            MountainEastCliff.Bottom) is { } east)
        {
            profiles.MountainEastCourse=new(east.Relief);
            profiles.MountainEastInk=east.Ink;
        }
        if(FitSolidCourseInk(mountainMinePaint,MountainMineCliff.Right-MountainMineCliff.Left,
            MountainMineCliff.Bottom) is { } mine)
        {
            profiles.MountainMineCourse=new(mine.Relief);
            profiles.MountainMineInk=mine.Ink;
        }

        const int columns=StairCliffBank.Width/16;
        foreach(var (left,west,rock,palette) in mountainTrailBanks)
        {
            uint Turf(int id,int x,int y)=>palette.Art![(id/25*16+y)*400+id%25*16+x].PackedValue;
            var relief=new CliffReliefField(StairCliffBank.Width,StairCliffBank.Height,
                (x,y)=>rock[y/16*columns+x/16].Ink(x%16,y%16),CliffProfile.TurfPalette(Turf));
            profiles.MountainTrailCliffs.Add(new(left,west,relief));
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
