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

    SpriteReview Priority(Section page)=>(page.Cliff?.Models??page.Coast!.Models).Min(Status);

    string? CliffHit(float x,float y)=>InTown?
        (live.ReviewFrame is { } frame?TownStreet.Target(frame,(int)MathF.Floor(x),(int)MathF.Floor(y)):null):
        nativeCliff!=null?
        nativeCliff.Hit((int)MathF.Floor(x),(int)MathF.Floor(y)):sections[section].Cliff?.ModelAt(x,y);

    bool AssemblyHit(int x,int y)=>sections[section].Coast?.TileAt(x,y)!=null || CliffHit(x,y)!=null;

    Station? YardStation(float x,float y)
    {
        if(sections[section].Cliff!=null)
        {
            if(CliffHit(x,y) is not string id)return null;
            if(InTown)return stations.FirstOrDefault(s=>s.Exhibit.Id==id);
            return stations.FirstOrDefault(s=>s.Exhibit.Id==id && s.Left==(int)(x/16) && s.FootY==(int)(y/16)*16);
        }
        if(sections[section].Coast is not { } layout)
            return y<FrontRow*16?stations.FirstOrDefault(s=>s.Covers(x)):null;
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

        foreach(var (x,y) in layout.Boards)
        {
            int plank=!layout.Board(x-1,y)?487:!layout.Board(x+1,y)?489:488;
            var wood=new StaticTile(back,Sheet("Maps/spring_beach"),BlendMode.Alpha,plank);
            wood.Properties["StardewPBR.Material"]="wood";
            wood.Properties["StardewPBR.Deck"]="true";
            wood.Properties["StardewPBR.Height"]="2";
            wood.Properties["StardewPBR.WaterZ"]=layout.WaterLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
            back.Tiles[x,y]=wood;
        }
        var (waterAsset,waterFrame)=layout.WaterBase;
        var waterSheet=Sheet(waterAsset);
        if(layout.Sandy)
        {
            for(int y=0;y<back.LayerHeight;y++)
            for(int x=0;x<back.LayerWidth;x++)
            {
                if(layout.Board(x,y) || layout.Water.ContainsKey((x,y)))continue;
                var sand=new StaticTile(back,waterSheet,BlendMode.Alpha,layout.Ground(x,y));
                sand.Properties["StardewPBR.Material"]="ground";
                back.Tiles[x,y]=sand;
            }
        }
        foreach(var ((x,y),id) in layout.Water)
        {
            wet[x,y]=true;
            var tile=new StaticTile(back,waterSheet,BlendMode.Alpha,waterFrame);
            tile.Properties["StardewPBR.Material"]="water";
            tile.Properties["Water"]="T";
            tile.Properties["StardewPBR.WaterZ"]=layout.WaterLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
            back.Tiles[x,y]=tile;
            if(id.Length==0)continue;
            var entry=entries[id];
            var source=Sheet(entry.Asset!);
            int side=layout.SandReturn(x,y);
            var layer=banks;
            if(side>=0)
            {
                // Retain the sandy side behind the transparent quay cap.
                banks.Tiles[x,y]=new StaticTile(banks,source,BlendMode.Alpha,side);
                layer=map.GetLayer("Front");
            }
            layer.Tiles[x,y]=new StaticTile(layer,source,BlendMode.Alpha,entry.Frame!.Value);
        }
    }
}
