using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Tiles;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Only this step touches xTile. Read past the camera so both ends of a
    // flight or a crest above the viewport still constrain the same level.
    readonly TerrainSpriteMap terrainSprites;

    TerrainSpriteMap ReadTerrainSprites(GameLocation location,Func<Texture2D,Atlas> read)
    {
        var map=location.Map;
        bool town=location.Name=="Town" || ReviewYard.CliffSource(location.Name)?.Region=="Town" ||
            location.Name=="Temp" && map.DisplayWidth==130*64 && map.DisplayHeight==110*64 &&
                map.Layers.Any(l=>l.Id=="Back" && l.Tiles[74,30]?.TileIndex==736 && l.Tiles[75,30]?.TileIndex==737);
        bool forest=world.ForestBluffs;
        var builder=new TerrainSpriteMap.Builder(map.DisplayWidth/64,map.DisplayHeight/64,town || forest,forest);
        string source=ReviewYard.CliffSource(location.Name)?.Source ??
            Terrain.MapAsset(location.mapPath.Value??location.Name);
        var sheets=new Dictionary<TileSheet,(int Key,string Family)>();
        var stamps=new Dictionary<(TileSheet,int),Func<int,int,uint>?>();
        var atlases=new Dictionary<TileSheet,Atlas?>();
        foreach(var layer in map.Layers)
        {
            string name=layer.Id;
            if(!name.StartsWith("Back",StringComparison.Ordinal) &&
                !name.StartsWith("Buildings",StringComparison.Ordinal) &&
                !name.StartsWith("Front",StringComparison.Ordinal) &&
                !name.StartsWith("AlwaysFront",StringComparison.Ordinal))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                var drawn=layer.Tiles[x,y];
                if(MapTerrain.FirstFrame(drawn) is not { } tile || tile.TileIndex<0)continue;
                var sheet=tile.TileSheet;
                int columns=sheet.SheetWidth,id=tile.TileIndex;
                if(columns<=0)continue;
                if(!sheets.TryGetValue(sheet,out var info))
                {
                    string family=ShoreCatalog.Family(sheet.ImageSource);
                    if(family.Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                        family=columns==25?"outdoorsTileSheet":sheet.ImageSource;
                    if(family.Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase))
                        family=columns==16?"outdoorsTileSheet2":sheet.ImageSource;
                    sheets[sheet]=info=(sheets.Count,family);
                }
                var role=TerrainSprite.Classify(source,info.Family,columns,name,x,y,id);
                if((town || forest) && SpriteTile.Get(new(info.Family,id)) is {Barrier:true} tileAsset)role=tileAsset.Role;
                if(wallpaper!=null)
                {
                    int u=id%columns*16,v=id/columns*16;
                    // Reuse the registered wall footprint, including the
                    // greenhouse rear panes on Back and its two side bays.
                    if(mapBuildings.Match(sheet.ImageSource,x,y,x*16,y*16,u,v,16,16) is { } room &&
                        IndoorWall.Model(room.Design))
                        role=TerrainSprite.Room(y,room.Top,room.Bottom);
                    else if(wallpaper.Border(sheet.ImageSource,x,y,u,v).Trim is { } trim)
                        role=trim.Side!=IndoorWall.Side.Front?TerrainRole.Wall:TerrainRole.Crest;
                    else if(wallpaper.Match(sheet.ImageSource,x,y,u,v) is { } span)
                        role=TerrainSprite.Room(y,span.Top,span.Bottom);
                }
                // Keep native floor art below rock cutouts, even when a
                // stair or floor is only a few pixels wide in this tile.
                // The static foreground also supplies its true alpha on
                // assembled maps, even when it has no terrain role.
                bool cover=(town || forest) && drawn is not AnimatedTile && TerrainSpriteMap.Foreground(name);
                Func<int,int,uint>? ink=null;
                if((cover || (town || forest) && name=="Back" || role!=TerrainRole.Ground || TidalArt.NeedsInk(source,shoreReview,info.Family,id)) &&
                    !stamps.TryGetValue((sheet,id),out ink))
                {
                    if(!atlases.TryGetValue(sheet,out var atlas))
                    {
                        // A custom display device may own the sheet without
                        // registering it as a loadable game asset.
                        try { atlas=read(Game1.content.Load<Texture2D>(sheet.ImageSource)); }
                        catch(Microsoft.Xna.Framework.Content.ContentLoadException) { atlas=null; }
                        atlases[sheet]=atlas;
                    }
                    int u=id%columns*16,v=id/columns*16;
                    if(atlas?.Art is { } art && u+16<=atlas.Width && v+16<=atlas.Height)
                        ink=(a,b)=>art[(v+b)*atlas.Width+u+a].PackedValue;
                    stamps[(sheet,id)]=ink;
                }
                builder.Add(x,y,new(info.Family,name,id,role),info.Key,drawn is AnimatedTile,ink);
            }
        }
        return builder.Finish();
    }
}
