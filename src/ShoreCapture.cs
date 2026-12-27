using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly record struct ShoreArt(Atlas Source,int Columns,int Id,int Outdoor);
    readonly record struct Coast(Dry Edges,int Level,ShoreArt? Art);
    readonly Dictionary<int,Coast> coast=new();

    // Take neighbours from the location, including outside the capture.
    // Never infer a new shore at the camera boundary or from moving foam.
    void ReadCoast(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location.Map.GetLayer("Back") is not { } floor)return;
        var upper=location.Map.GetLayer("Buildings");
        var art=new Dictionary<(TileSheet,int),ShoreArt?>();
        int columns=(w+15)/16,ox=region.X/16,oy=region.Y/16;
        Tile? Upper(int x,int y)=>upper!=null && (uint)x<upper.LayerWidth && (uint)y<upper.LayerHeight
            ?upper.Tiles[x,y]:null;
        bool DryAt(int x,int y)
        {
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight)return false;
            int tx=x-ox,ty=y-oy;
            if((uint)tx<columns && (uint)ty<(h+15)/16)return !tileData[ty*columns+tx].Water;
            bool Pond(Tile? t)=>t!=null && DesertPond.Tile(t.TileSheet.ImageSource,t.TileIndex);
            return !location.isWaterTile(x,y) && !(location.Name=="Desert" &&
                (Pond(floor.Tiles[x,y]) || Pond(Upper(x,y))));
        }

        ShoreArt? Sprite(Tile? placed)
        {
            if(placed==null)return null;
            var t=placed is AnimatedTile animation && animation.TileFrames.Length>0?animation.TileFrames[0]:placed;
            var sheet=t.TileSheet;
            int id=t.TileIndex;
            if(art.TryGetValue((sheet,id),out var cached))return cached;
            string family=ShoreCatalog.Family(sheet.ImageSource);
            if(sheet.SheetWidth<=0 || id<0 || !ShoreCatalog.Known(family,id))return art[(sheet,id)]=null;
            var atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
            return art[(sheet,id)]=new ShoreArt(atlas,sheet.SheetWidth,id,
                family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)?id:-1);
        }

        for(int i=0;i<tileData.Length;i++)
        {
            var t=tileData[i];
            if(!t.Water || t.Deck || t.SewerChannel || t.Molten || t.SurfaceZ!=null ||
                t.Material is not (null or Kind.Water))continue;
            int x=i%columns+ox,y=i/columns+oy;
            if((uint)x>=floor.LayerWidth || (uint)y>=floor.LayerHeight ||
                reviewBank!=null && y>=ReviewYard.WaterStart)continue;
            int level=t.WaterZ??Terrain.DefaultWater;
            if(level is >=0 or < -10)continue;
            var edges=ShoreTile.Neighbours(x,y,DryAt);
            if(edges==0)continue;
            // Uncatalogued water uses the same shared edges without
            // guessing which of its decorations represents the bank.
            var sprite=Sprite(Upper(x,y))??Sprite(floor.Tiles[x,y]);
            coast[i]=new(edges,level,sprite);
        }
    }

    // Build on the capture worker, from detached pixels only. A stationary
    // atlas frame is read once even for a shoreline hundreds of tiles long.
    void FitCoast(ElevationEdits? edits)
    {
        if(coast.Count==0)return;
        var fitted=world.Coast=new ShoreTile?[tileData.Length];
        var meshes=new Dictionary<Coast,ShoreTile>();
        var textures=new Dictionary<ShoreArt,uint[]>();
        int columns=(w+15)/16;
        foreach(var (i,cell) in coast)
        {
            int x=i%columns*16,y=i/columns*16;
            if(x+16>w || y+16>h || edits?.Surfaces?.PondBanks.Any(
                r=>r.Intersects(x+region.X,y+region.Y,16,16))==true)continue;
            if(!meshes.TryGetValue(cell,out var mesh))
            {
                uint[]? ink=null;
                if(cell.Art is { } art && !textures.TryGetValue(art,out ink) && art.Source.Art is { } pixels)
                {
                    int left=art.Id%art.Columns*16,top=art.Id/art.Columns*16;
                    if(left+16<=art.Source.Width && top+16<=art.Source.Height)
                    {
                        textures[art]=ink=new uint[256];
                        for(int v=0;v<16;v++)
                        for(int u=0;u<16;u++)ink[v*16+u]=pixels[(top+v)*art.Source.Width+left+u].PackedValue;
                    }
                }
                meshes[cell]=mesh=new(cell.Edges,cell.Level,ink,cell.Art?.Outdoor??-1);
            }
            fitted[i]=mesh;
        }
    }
}
