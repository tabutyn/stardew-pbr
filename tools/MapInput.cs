using StardewPBR;
using xTile.Tiles;

// Native map metadata for both offline tools. The stock scanner leaves
// overrides and paint sinks empty. The Atlas supplies them on each edit.
internal static class MapInput
{
    internal static (TerrainSpriteMap,MapTerrain.Source,bool) Read(xTile.Map map,string path,
        IReadOnlyDictionary<string,Sheet> sheets,IReadOnlyDictionary<SpriteKey,TerrainRole>? assignments=null,
        IReadOnlyDictionary<SpriteKey,SpriteTile.Piece>? models=null,Func<string,Sheet?>? seasonal=null,
        Action<int,int,string,string,int,Func<int,int,uint>>? paint=null)
    {
        string name=path[5..];
        var back=map.GetLayer("Back");
        var objects=map.GetLayer("Buildings");
        bool farm=name=="Farm" || name.StartsWith("Farm_");
        bool outdoor=map.TileSheets.Any(t=>ShoreCatalog.Family(t.ImageSource)=="outdoorsTileSheet");
        bool forest=name=="Forest" && objects!=null && objects.LayerWidth*16==ForestLines.Size &&
            objects.LayerHeight*16==ForestLines.Size && ForestLines.Matches((x,y)=>MapTerrain.Stone(objects.Tiles[x,y]));
        var layout=MapTerrain.LayoutFor(map,name=="Town",forest,outdoor);
        var sprites=MapTerrain.Decode(map,name,layout,assignments,models,Read);
        bool Has(Tile? tile,string property)=>tile!=null &&
            (tile.Properties.ContainsKey(property) || tile.TileIndexProperties.ContainsKey(property));
        bool Water(int x,int y)=>back!=null && (uint)x<back.LayerWidth && (uint)y<back.LayerHeight && Has(back.Tiles[x,y],"Water");
        bool Clear(Microsoft.Xna.Framework.Vector2 p)=>objects==null || (uint)p.X>=objects.LayerWidth ||
            (uint)p.Y>=objects.LayerHeight || objects.Tiles[(int)p.X,(int)p.Y] is not { } tile || Has(tile,"Passable");
        string site=name switch {"Island_N"=>"IslandNorth","Island_S"=>"IslandSouth","Island_W"=>"IslandWest",_=>farm?"Farm":name};
        var input=new MapTerrain.Source(map,site,site,path,Water,Clear,farm,name=="Farm_Mining",
            name=="Island_N",name=="Island_S",name=="Island_W",name.StartsWith("Mines/Volcano"));
        return (sprites,input,forest);

        (Func<int,int,uint>?,Func<int,int,uint>?) Read(TileSheet atlas,int n,int cols,string id,int x,int y,bool required)
        {
            if(!required && paint==null)return default;
            string image=Sheet.Key(atlas.ImageSource);
            int u=n%cols*16,v=n/cols*16;
            sheets.TryGetValue(image,out var reference);
            var art=seasonal?.Invoke(image)??reference;
            if(art==null || u+16>art.Width || v+16>art.Height)return default;
            uint Profile(int a,int b)=>BitConverter.ToUInt32(reference!.Bytes,4*((v+b)*reference.Width+u+a));
            uint Pixel(int a,int b)=>BitConverter.ToUInt32(art.Bytes,4*((v+b)*art.Width+u+a));
            paint?.Invoke(x,y,id,image,n,Pixel);
            return (Pixel,art!=reference && reference!=null &&
                u+16<=reference.Width && v+16<=reference.Height?Profile:null);
        }
    }
}
