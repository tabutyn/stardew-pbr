using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly record struct GroveDraw(Atlas? Sheet,int Frame,bool Vine)
    {
        internal (uint Ink,bool Vine) Ink(int x,int y)
        {
            if(Sheet?.Art is not { } ink)return default;
            int cols=Sheet.Width/16,u=Frame%cols*16+x,v=Frame/cols*16+y;
            return (ink[v*Sheet.Width+u].PackedValue,Vine);
        }
    }

    (GroveDraw[] Rock,GroveDraw[] Front,Atlas Palette)? groveDraws;
    readonly List<(int Foot,GroveDraw[] Layers)> vineDraws=new();

    void ReadVineRelief(MapLayer rock,int x,int y,int foot,Func<TileSheet,Atlas> read)
    {
        var layers=new GroveDraw[4];
        for(int row=0;row<layers.Length;row++)
        {
            var tile=rock.Tiles[x,y-3+row]!;
            var sheet=read(tile.TileSheet);
            int id=tile.TileIndex;
            if(sheet.Art==null || sheet.Width!=tile.TileSheet.SheetWidth*16 ||
                id<0 || id/tile.TileSheet.SheetWidth>=sheet.Height/16)
            {
                profiles.VineWall(foot);
                return;
            }
            layers[row]=new(sheet,id,row is 1 or 2);
        }
        vineDraws.Add((foot,layers));
    }

    void ReadGroveCliffs(MapLayer rock,MapLayer? front,Func<TileSheet,Atlas> read)
    {
        if(!tileData.Any(tile=>tile.GroveTerrace) ||
            (uint)36>=rock.LayerWidth || (uint)39>=rock.LayerHeight ||
            rock.Tiles[36,39] is not { } toe)return;
        var palette=read(toe.TileSheet);
        if(palette is not {Width:400,Height:>=336,Art:not null})return;
        const int width=SecretGrove.ArtWidth/16,height=SecretGrove.ArtHeight/16;
        var backs=new GroveDraw[width*height];
        var caps=new GroveDraw[width*height];
        GroveDraw Art(MapLayer? layer,int x,int y)
        {
            if(layer==null || (uint)x>=layer.LayerWidth || (uint)y>=layer.LayerHeight ||
                layer.Tiles[x,y] is not StaticTile tile)return default;
            var native=tile.TileSheet;
            int id=tile.TileIndex;
            bool vine=layer==rock && native.SheetWidth==32 && IslandArt.IsSheet(native.ImageSource) &&
                (id is 697 or 729) && ReviewCliffMap.VineWall(rock,x,y+(id==697?2:1));
            bool coveredCap=layer==rock && id==413 && front!=null &&
                (uint)x<front.LayerWidth && (uint)y<front.LayerHeight &&
                front.Tiles[x,y] is StaticTile {TileIndex:466 or 469} paint && paint.TileSheet==native;
            if(!vine && (native.SheetWidth!=25 || !SpriteProfiles.RockTile(id) && !coveredCap ||
                !ShoreCatalog.Family(native.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)))
                return default;
            var sheet=read(native);
            return sheet.Art!=null && sheet.Width==native.SheetWidth*16 &&
                id>=0 && id/native.SheetWidth<sheet.Height/16?new(sheet,id,vine):default;
        }
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x,col=SecretGrove.ArtLeft/16+x,row=SecretGrove.ArtTop/16+y;
            backs[i]=Art(rock,col,row);
            caps[i]=Art(front,col,row);
        }
        groveDraws=(backs,caps,palette);
        int Rock(int x,int y)=>backs[(y-SecretGrove.ArtTop/16)*width+x-SecretGrove.ArtLeft/16].Frame;
        int Front(int x,int y)=>caps[(y-SecretGrove.ArtTop/16)*width+x-SecretGrove.ArtLeft/16].Frame;
        profiles.GroveEastReturn=SecretGrove.EastReturn(Rock,Front);
    }

    void FitGroveCliffs()
    {
        foreach(var (foot,layers) in vineDraws)
        {
            uint TurfInk(int id,int x,int y)=>new GroveDraw(layers[0].Sheet,id,false).Ink(x,y).Ink;
            profiles.VineWall(foot,new(16,64,(x,y)=>layers[y/16].Ink(x,y%16),CliffProfile.TurfPalette(TurfInk)));
        }
        if(groveDraws is not { } stamp)return;
        uint Turf(int id,int x,int y)=>stamp.Palette.Art![(id/25*16+y)*400+id%25*16+x].PackedValue;
        (uint Ink,bool Vine) Pixel(int x,int y)
        {
            int tile=y/16*(SecretGrove.ArtWidth/16)+x/16;
            var cap=stamp.Front[tile].Ink(x%16,y%16);
            return cap.Ink>>24>=200?cap:stamp.Rock[tile].Ink(x%16,y%16);
        }
        profiles.GroveCliffRelief=new(SecretGrove.ArtWidth,SecretGrove.ArtHeight,Pixel,CliffProfile.TurfPalette(Turf));
    }
}
