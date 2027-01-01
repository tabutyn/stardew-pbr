namespace StardewPBR;

// Resolve atlas families, layer overlays and the one-tile border once.
// Both native capture and the offline final-surface scan use these IDs.
internal sealed class GroundSurvey
{
    internal int[] Frames=Array.Empty<int>();
    internal readonly List<(int Cell,int Tile)> Overlays=new();
    internal readonly List<int> SandStones=new();
    internal readonly HashSet<int> CappedPaving=new();
    internal readonly List<(int Cell,int Tile,bool Town)> Paving=new();

    internal static GroundSurvey? Read(xTile.Map map,MapWindow region,int w,int h)
    {
        if(map.GetLayer("Back") is not { } back)return null;
        var data=new GroundSurvey();
        int columns=(w+15)/16+2,rows=(h+15)/16+2;
        var ids=new int[columns*rows];
        Array.Fill(ids,-1);
        var outdoor=map.TileSheets.Where(t=>t.SheetWidth==25 &&
            ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        var secondary=map.TileSheets.Where(t=>t.SheetWidth==16 &&
            ShoreCatalog.Family(t.ImageSource).Equals("outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        var town=map.TileSheets.Where(t=>t.SheetWidth==32 && TownUpgradeArt.Sheet(t.ImageSource)).ToHashSet();
        var islands=map.TileSheets.Where(t=>t.SheetWidth==32 &&
            t.ImageSource.EndsWith("_island_tilesheet_1",StringComparison.OrdinalIgnoreCase)).ToHashSet();
        if(outdoor.Count==0 && secondary.Count==0 && town.Count==0 && islands.Count==0 &&
            !map.TileSheets.Any(s=>IslandArt.IsSheet(s.ImageSource)))return null;
        data.Frames=ids;
        var layers=map.Layers.Where(layer=>SurfaceArt.Overlay(layer.Id)).ToArray();
        for(int j=0;j<ids.Length;j++)
        {
            int x=Math.Clamp(region.X/16+j%columns-1,0,back.LayerWidth-1);
            int y=Math.Clamp(region.Y/16+j/columns-1,0,back.LayerHeight-1);
            // Animated flower patches have a stable floor even when their
            // blossom ink changes. Use the authored first frame on every layer.
            var frame=MapTerrain.FirstFrame(back.Tiles[x,y]);
            if(frame is { } tile && outdoor.Contains(tile.TileSheet))
            {
                ids[j]=tile.TileIndex;
                if(GroundTiers.StoneTile(tile.TileIndex,false))data.Paving.Add((j,tile.TileIndex,false));
                // The three paving tiles under the dressed stone return
                // share the second grass tier. Other street 838s stay low.
                if(tile.TileIndex==838 && y>0 && layers.Any(l=>l!=null && x<l.LayerWidth && y<=l.LayerHeight &&
                    l.Tiles[x,y-1] is { } cap && town.Contains(cap.TileSheet) && cap.TileIndex is 972 or 980 or 981))
                    data.CappedPaving.Add(j);
            }
            else if(frame is { } extra && secondary.Contains(extra.TileSheet))
            {
                ids[j]=GroundTiers.SecondaryTurf+extra.TileIndex;
            }
            else if(frame is { } grass && islands.Contains(grass.TileSheet) &&
                grass.TileIndex is >=608 and <=671)
            {
                ids[j]=GroundTiers.IslandTurf+grass.TileIndex;
            }
            else if(back.Tiles[x,y] is { TileIndex:134 } sand && IslandArt.IsSheet(sand.TileSheet.ImageSource))
            {
                data.SandStones.Add(j);
            }
            else if(frame is { } road && town.Contains(road.TileSheet) &&
                GroundTiers.StoneTile(road.TileIndex,true))
            {
                ids[j]=GroundTiers.StreetTurf+road.TileIndex;
                data.Paving.Add((j,road.TileIndex,true));
            }
            foreach(var layer in layers)
                if(layer!=null && x<layer.LayerWidth && y<layer.LayerHeight &&
                    MapTerrain.FirstFrame(layer.Tiles[x,y]) is { } t && outdoor.Contains(t.TileSheet) &&
                    GroundTiers.GrassOverlay(t.TileIndex))
                    data.Overlays.Add((j,t.TileIndex));
        }
        return data.SandStones.Count==0 && data.Paving.Count==0 && data.Overlays.Count==0 &&
            !ids.Any(id=>id>=0)?null:data;
    }

    // The game, the final-surface sweep and the Atlas use the same
    // spring samples for relief. Seasonal display paint is independent.
    internal byte[]? Fit(int w,int h,Func<int,int,int,uint> spring,
        Func<int,int,int,uint> secondary,Func<int,int,int,uint> island,
        Func<int,int,int,uint> street,Func<int,int,uint>? sand)
    {
        uint Ink(int id,int x,int y)=>id switch
        {
            >=GroundTiers.StreetTurf=>street(id-GroundTiers.StreetTurf,x,y),
            >=GroundTiers.SecondaryTurf=>secondary(id-GroundTiers.SecondaryTurf,x,y),
            >=GroundTiers.IslandTurf=>island(id-GroundTiers.IslandTurf,x,y),
            _=>spring(id,x,y)
        };
        var field=GroundTiers.Fit(w,h,Frames,Ink,Overlays);
        if(SandStones.Count>0 && sand!=null)
            field=GroundTiers.Pave(w,h,field,SandStones.Select(j=>(j,134,false)).ToList(),(_,_,x,y)=>sand(x,y));
        return Paving.Count==0?field:GroundTiers.Pave(w,h,field,Paving,
            (town,id,x,y)=>(town?street:spring)(id,x,y),CappedPaving);
    }
}
