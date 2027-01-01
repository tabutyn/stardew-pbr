using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using StardewPBR;

// Convert the same installed Color mip used by live captures. Retain each
// converted sheet only for the duration of this scene's shore pass.
internal static class ShoreInput
{
    internal static void Read(MapTerrain.Source source,Frame frame,IReadOnlyDictionary<string,Sheet> sheets,
        Func<string,string>? seasonal=null,Action<int,string>? paint=null)
    {
        var tiles=frame.Tiles!;
        if(!tiles.Any(t=>t.Water || t.CalderaLava))return;
        var sprites=frame.TerrainSprites!;
        var world=frame.World;
        ShorePlan.Prepare(source,frame.Area,world,sprites,tiles);
        var cache=new Dictionary<string,ShoreAtlas>(StringComparer.OrdinalIgnoreCase);
        ShoreAtlas Atlas(string path)
        {
            string key=Sheet.Key(path);
            if(cache.TryGetValue(key,out var atlas))return atlas;
            string loaded=seasonal?.Invoke(key)??key;
            if(!sheets.TryGetValue(loaded,out var art))return cache[key]=new(0,0,key,null);
            var ink=MemoryMarshal.Cast<byte,Color>(art.Bytes.AsSpan()).ToArray();
            atlas=new(art.Width,art.Height,loaded,ink);
            if(atlas.WinterReference is { } original && sheets.TryGetValue(original,out var spring) &&
                spring.Width==art.Width && spring.Height==art.Height)
                atlas.Shore=MemoryMarshal.Cast<byte,Color>(spring.Bytes.AsSpan()).ToArray();
            return cache[key]=atlas;
        }
        var flows=new WaterfallPlan(world,frame.Area);
        flows.ReadStreamFall(source.Map.GetLayer("Front"),source.Map.GetLayer("AlwaysFront"),
            sheet=>Atlas(sheet.ImageSource));
        world.Fall?.Seat(frame.Area,sprites.Landscape,world.InlandWater);
        var shore=new ShorePlan(source,frame.Area,world,frame.Profiles!,tiles,sprites,Atlas);
        shore.Fit();
        int columns=(frame.Width+15)/16;
        var banks=new[]{source.Map.GetLayer("Buildings"),source.Map.GetLayer("Front")};
        for(int i=0;i<tiles.Length;i++)
        {
            int left=i%columns*16,top=i/columns*16;
            int width=Math.Min(16,frame.Width-left),height=Math.Min(16,frame.Height-top);
            // A timber span is independent of the river mesh. A midstream
            // board can have no fitted coast at all. Give the plank stencil
            // the same priority over the bank as the live capture.
            var coast=world.Coast?[i];
            if(coast==null && !tiles[i].TimberDeck)continue;
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                int k=(top+y)*frame.Width+left+x;
                if(tiles[i].TimberDeck && frame.Profiles!.Plank(left+x,top+y)==true)
                {
                    paint?.Invoke(k,"Buildings");
                    frame.Owner[k]=0;
                }
                else if(coast!=null)frame.Owner[k]=coast.Height(x,y)==0?0:1;
            }
            if(paint==null || coast==null)continue;

            // Preserve the native layer under a transparent lip. A wet
            // Back tile alone cannot identify the exposed ground.
            int tx=(frame.Area.X+left)/16,ty=(frame.Area.Y+top)/16;
            foreach(var layer in banks)
            {
                if(layer==null || (uint)tx>=layer.LayerWidth || (uint)ty>=layer.LayerHeight ||
                    MapTerrain.FirstFrame(layer.Tiles[tx,ty]) is not { } tile ||
                    !cache.TryGetValue(Sheet.Key(tile.TileSheet.ImageSource),out var art) ||
                    art.Art is not { } ink || tile.TileSheet.SheetWidth<=0)continue;
                int u=tile.TileIndex%tile.TileSheet.SheetWidth*16,v=tile.TileIndex/tile.TileSheet.SheetWidth*16;
                if(u<0 || v<0 || u+16>art.Width || v+16>art.Height || !shore.Paints(i,art,u,v))continue;
                for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                    if(ink[(v+y)*art.Width+u+x].A>=128)paint((top+y)*frame.Width+left+x,layer.Id);
            }
        }
    }
}
