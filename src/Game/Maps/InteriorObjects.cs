namespace StardewPBR;

internal sealed partial class MapBuildings
{
    readonly Dictionary<RoomFixture,int> fixtureLift=new();

    internal int FixtureLift(Design model,int left,int top,int bottom)=>
        fixtureLift.TryGetValue(new(model,left,top),out int height)?height:
        WizardBasementWall?WizardRoomArt.BasementFixtureLift(model,bottom):TransportArt.Lift(model);

    // A fitting can be split between Buildings, Front and an upper
    // foreground layer. Its atlas drawing, including every row and column,
    // must survive the map edit. Back alone is never evidence for a prop.
    internal void RegisterFurnishings(xTile.Map map)
    {
        var layers=map.Layers.Where(l=>l.Id.StartsWith("Buildings") ||
            TerrainSpriteMap.Foreground(l.Id)).ToArray();
        foreach(var sheet in map.TileSheets)
        {
            if(sheet.SheetWidth!=32 || !IndoorWall.TrimSheet(sheet.ImageSource))continue;
            bool Has(int x,int y,int id)
            {
                foreach(var layer in layers)
                    if((uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
                        layer.Tiles[x,y] is { } t && t.TileSheet==sheet && t.TileIndex==id)return true;
                return false;
            }
            var furniture=new List<Site>();
            foreach(var layer in layers)
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(layer.Tiles[x,y] is not { } t || t.TileSheet!=sheet ||
                    !Builder.TownStamps.TryGetValue(t.TileIndex,out var profile))continue;
                bool Available()
                {
                    for(int v=0;v<profile.Height/16;v++)
                    for(int u=0;u<profile.Width/16;u++)
                    {
                        int id=profile.Stamp(u,v);
                        if(!Has(x+u,y+v,id) || Match(sheet.ImageSource,x+u,y+v,(x+u)*16,(y+v)*16,
                            (id%32)*16,(id/32)*16,16,16)!=null)return false;
                    }
                    return true;
                }
                if(Available())
                    furniture.Add(new(profile.Id,x*16,y*16,x*16+profile.Width,y*16+profile.Height));
            }

            // Resolve the support before attaching a small overlay. The
            // same cup may sit on a drawer, counter or table at a different
            // height. An isolated cup stamp must never create a flying prop.
            var surfaces=new Dictionary<(int X,int Y),int>();
            foreach(var site in furniture.Distinct().OrderBy(s=>Builder.Room(s.Design)!.Tabletop))
            {
                var profile=Builder.Room(site.Design)!;
                int lift=profile.Lift;
                if(profile.Tabletop && !surfaces.TryGetValue((site.Left,site.Top),out lift))continue;
                if(profile.Surface>0)
                    for(int x=site.Left;x<site.Right;x+=16)
                        surfaces[(x,site.Top)]=profile.Surface+lift;
                fixtureLift[site.Fixture]=lift;
                RegisterPart(site,layers,sheet,(u,v,id)=>id==profile.Stamp(u,v));
            }
        }
    }
}
