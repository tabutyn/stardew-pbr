using StardewPBR;
using xTile.Tiles;

internal static class NativeLayers
{
    internal static Dictionary<(int X,int Y),string[]> Exposed(CliffVisit visit,xTile.Map map,
        string season,Func<string,int,int,byte> alpha,ISet<string> candidates)
    {
        var columns=new Dictionary<(int,int),string?[]>();
        foreach(var layer in map.Layers)
        {
            if(!new[]{"Back","Buildings","Front","AlwaysFront"}.Any(s=>layer.Id.StartsWith(s,StringComparison.Ordinal)))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(layer.Tiles[x,y] is not { } t)continue;
                bool Target(Tile tile)=>CliffAtlas.Target(visit.Source,ShoreCatalog.Family(tile.TileSheet.ImageSource),layer.Id,x,y,tile.TileIndex);
                if(t is AnimatedTile wave && wave.TileFrames.Length==2 && wave.TileFrames.All(Target))t=wave.TileFrames[visit.Phase];
                string? model=null;
                if(t is StaticTile && Target(t))
                {
                    model=CliffAtlas.Id(ShoreCatalog.Family(t.TileSheet.ImageSource),t.TileIndex);
                    candidates.Add(model);
                }
                if(!columns.TryGetValue((x,y),out var pixels))
                {
                    if(model==null)continue;
                    columns.Add((x,y),pixels=new string?[256]);
                }
                string path=Terrain.MapAsset(t.TileSheet.ImageSource);
                string sheet="Maps/"+(path.StartsWith("spring_",StringComparison.OrdinalIgnoreCase)?season+path[6..]:path);
                for(int i=0;i<256;i++)if(alpha(sheet,t.TileIndex,i)>=128)pixels[i]=model;
            }
            if(layer.Id==visit.Through)break;
        }
        return columns.Where(p=>p.Value.Any(id=>id!=null))
            .ToDictionary(p=>p.Key,p=>p.Value.OfType<string>().Distinct().ToArray());
    }
}
