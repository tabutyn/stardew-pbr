using Microsoft.Xna.Framework.Graphics;
using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;
using TileSize=xTile.Dimensions.Size;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    bool ShorePages=>sections.Count>0 && sections.All(page=>page.Coast!=null);

    List<Section> ShoreSections()
    {
        Reload();
        return Assemblies().OrderBy(page=>Priority(page)).ToList();
    }

    IEnumerable<Section> Assemblies()=>ShoreLayout.Build(entries,FrontRow)
        .Select(coast=>new Section(coast.Key,$"{ShoreCatalog.Category} · {coast.Label}",
            Array.Empty<(Exhibit,bool)>(),coast));

    SpriteReview Priority(Section page)=>page.Coast!.Models.Min(Status);

    bool ShoreHit(int x,int y)=>sections[section].Coast?.TileAt(x,y)!=null;

    Station? YardStation(float x,float y)
    {
        if(y>=FrontRow*16)return null;
        if(sections[section].Coast is not { } layout)return stations.FirstOrDefault(s=>s.Covers(x));
        if(layout.TileAt(x,y) is not { } tile)return null;
        return stations.FirstOrDefault(s=>s.Left==tile.X && s.FootY==tile.Y*16);
    }

    // Install complete water bodies as native map tiles. Open water has no
    // station and the regular review channel is absent on these pages.
    void PlaceShores(xTile.Map map,TileSheet outdoor,MapLayer back,MapLayer banks,
        ShoreLayout layout,bool[,] wet)
    {
        var sheets=new Dictionary<string,TileSheet>(StringComparer.OrdinalIgnoreCase)
            {["Maps/spring_outdoorsTileSheet"]=outdoor};
        TileSheet Sheet(string asset)
        {
            if(sheets.TryGetValue(asset,out var sheet))return sheet;
            string source=asset;
            string current=Path.GetFileNameWithoutExtension(outdoor.ImageSource.Replace((char)92,'/'));
            if(asset.StartsWith("Maps/spring_",StringComparison.Ordinal) &&
                current.EndsWith("_outdoorsTileSheet",StringComparison.OrdinalIgnoreCase))
                source="Maps/"+current[..current.IndexOf('_')]+asset["Maps/spring".Length..];
            var texture=helper.GameContent.Load<Texture2D>(source);
            sheet=new TileSheet("bank"+sheets.Count,map,source,
                new TileSize(texture.Width/16,texture.Height/16),outdoor.TileSize);
            map.AddTileSheet(sheet);
            return sheets[asset]=sheet;
        }

        foreach(var ((x,y),id) in layout.Water)
        {
            wet[x,y]=true;
            var tile=new StaticTile(back,outdoor,BlendMode.Alpha,1246);
            tile.Properties["StardewPBR.Material"]="water";
            tile.Properties["Water"]="T";
            back.Tiles[x,y]=tile;
            if(id.Length==0)continue;
            var entry=entries[id];
            banks.Tiles[x,y]=new StaticTile(banks,Sheet(entry.Asset!),BlendMode.Alpha,entry.Frame!.Value);
        }
    }
}
