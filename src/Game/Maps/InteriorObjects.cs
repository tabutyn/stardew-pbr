namespace StardewPBR;

internal sealed partial class MapBuildings
{
    readonly Dictionary<RoomFixture,int> fixtureLift=new();
    internal readonly Dictionary<RoomFixture,RoomFixture> Supports=new();

    internal int FixtureLift(Design model,int left,int top,int bottom)=>
        fixtureLift.TryGetValue(new(model,left,top),out int height)?height:
        WizardBasementWall?WizardRoomArt.BasementFixtureLift(model,bottom):TransportArt.Lift(model);

    internal static void BindPaint(WorldGeometry world,int id,Design design,Cutout art)
    {
        if(Builder.Room(design)?.Shelf is { } shelf)
            world.Bookcases[id]=new(Builder.LibraryLayout(art.Width,art.Height,shelf.Depth),(x,y)=>art.Pixel(art.X-art.Width/2+x,art.Y-art.Height+y));
    }

    readonly Dictionary<(int X,int Y,RoomKey Source),RoomFold.Panel> mural=new();
    readonly HashSet<(int X,int Y,RoomKey Source)> drawingsAt=new();
    internal bool InDrawing(int x,int y,RoomKey source)=>drawingsAt.Contains((x,y,source));
    internal RoomFold.Panel? PanelAt(int x,int y,RoomKey source)=>mural.GetValueOrDefault((x,y,source));

    // A drawing must match by source index and stride. Its position
    // comes entirely from the layers and survives a move to another map.
    void RegisterDrawings(xTile.Map map,xTile.Tiles.TileSheet sheet,RoomDrawing[] drawings)
    {
        var layers=map.Layers.Where(l=>l.Id.StartsWith("Back") || l.Id.StartsWith("Buildings") ||
            TerrainSpriteMap.Foreground(l.Id)).ToArray();
        var stamps=new HashSet<(int X,int Y,int Tile)>();
        foreach(var layer in layers)
        for(int y=0;y<layer.LayerHeight;y++)
        for(int x=0;x<layer.LayerWidth;x++)
            if(layer.Tiles[x,y] is { } tile && tile.TileSheet==sheet)stamps.Add((x,y,tile.TileIndex));

        foreach(var stamp in drawings)
        foreach(var (u,v,id) in stamps)
        {
            if(id!=stamp.Tiles[stamp.Anchor])continue;
            int x=u-stamp.Anchor%stamp.Columns,y=v-stamp.Anchor/stamp.Columns;
            if(!stamp.Complete((i,j,t)=>stamps.Contains((x+i,y+j,t))))continue;
            if(stamp.Model is Design.RoomWall or Design.None)
            {
                for(int i=0;i<stamp.Tiles.Length;i++)
                {
                    int t=stamp.Tiles[i];
                    if(t<0)continue;
                    var key=new RoomKey(IndoorWall.AtlasKey(sheet.ImageSource),sheet.SheetWidth,t);
                    var at=(x+i%stamp.Columns,y+i/stamp.Columns,key);
                    drawingsAt.Add(at);
                    if(stamp.Fold?.Find(t) is { } panel)mural[at]=panel;
                }
                continue;
            }
            if(Builder.Room(stamp.Model)?.Motif is {Folded:true} &&
                !mural.ContainsKey((u,v,new(IndoorWall.AtlasKey(sheet.ImageSource),sheet.SheetWidth,id))))continue;
            var site=new Site(stamp.Model,x*16,y*16,(x+stamp.Columns)*16,(y+stamp.Rows)*16);
            RegisterPart(site,layers,sheet,stamp.Contains);
            if(stamp.Model==Design.MapFieldCanvas)
            {
                FieldOffice=true;
                canvas=site;
            }
        }
    }

    internal static bool SharesPanel(Design model)=>AnimalRoomArt.Trough(model) || Builder.Room(model)?.Motif!=null;

    Site canvas;
    internal bool CanvasFloor(Design model,int x,int y,uint ink)=>
        FieldOffice && FieldOfficeArt.FloorBehind(model,x-canvas.Left,y-canvas.Top) && !FieldOfficeArt.FloorInk(ink);

    // A fitting can be split between Buildings, Front and an upper
    // foreground layer. Its atlas drawing, including every row and column,
    // must survive the map edit. Back alone is never evidence for a prop.
    internal void RegisterFurnishings(xTile.Map map,RoomPerimeter? plan)
    {
        var layers=map.Layers.Where(l=>l.Id.StartsWith("Buildings") ||
            TerrainSpriteMap.Foreground(l.Id)).ToArray();
        // Only an explicitly registered furniture member may replace
        // a Back stamp. Its underlay identifies the floor it reveals.
        var back=map.Layers.Where(l=>l.Id=="Back").ToArray();
        var candidates=new Dictionary<Site,(xTile.Tiles.TileSheet Sheet,Builder.RoomProfile Profile)>();
        foreach(var sheet in map.TileSheets)
        {
            int stride=sheet.SheetWidth;
            string atlas=IndoorWall.AtlasKey(sheet.ImageSource);
            if(RoomDrawing.For(atlas,stride) is { } drawings)RegisterDrawings(map,sheet,drawings);
            if(!Builder.Stamps.Any(g=>g.Key.Columns==stride && g.Key.Sheet==atlas))continue;
            xTile.Tiles.TileSheet? Source(RoomKey key)=>
                key.Sheet==atlas && key.Columns==stride?sheet:map.TileSheets.FirstOrDefault(other=>
                    key.Columns==other.SheetWidth && IndoorWall.AtlasKey(other.ImageSource)==key.Sheet);
            bool Has(int x,int y,int id,xTile.Tiles.TileSheet owner,bool background=false)
            {
                foreach(var layer in background?back:layers)
                    if((uint)x<layer.LayerWidth && (uint)y<layer.LayerHeight &&
                        layer.Tiles[x,y] is { } t && t.TileSheet==owner && t.TileIndex==id)return true;
                return false;
            }
            foreach(var layer in layers)
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(layer.Tiles[x,y] is not { } t || t.TileSheet!=sheet)continue;
                bool Available(Builder.RoomProfile profile)
                {
                    foreach(var (u,v,key,underlay) in profile.Parts())
                    {
                        int id=key.Tile;
                        if(Source(key) is not { } owner || !Has(x+u,y+v,id,owner,underlay!=null) ||
                            Match(owner.ImageSource,x+u,y+v,(x+u)*16,(y+v)*16,
                            (id%key.Columns)*16,(id/key.Columns)*16,16,16)!=null)return false;
                    }
                    return true;
                }
                foreach(var source in Builder.Stamps[new(atlas,stride,t.TileIndex)])
                {
                    // A single bank terminates against a wall. Never
                    // reinterpret a damaged freestanding rack as a half.
                    if(source.Id==Design.RoomSingleAisle && (plan==null ||
                        !plan.Caps.ContainsKey((x+1,y)) || Has(x+1,y,1863,sheet)))continue;
                    bool Member(int u,int v,int tile)=>Has(x+u,y+v,tile,sheet);
                    var profile=source.Id switch {
                        Design.RoomGymBank or Design.RoomPoolBank when Member(0,source.Height/16-1,209)=>
                            source with {Pattern=source.Pattern![..^2].Concat(new[]{209,194}).ToArray()},
                        Design.RoomOakBookcase=>Builder.Shelving(source,Member),
                        Design.RoomShortAisle or Design.RoomLongAisle or Design.RoomLowAisle or Design.RoomSingleAisle=>Builder.Stocked(source,Member),
                        _=>source
                    };
                    if(profile==null || profile.Motif!=null || !Available(profile))continue;
                    candidates.TryAdd(new(profile.Id,x*16,y*16,x*16+profile.Width,y*16+profile.Height),(sheet,profile));
                    break;
                }
            }
        }

        // Supports and their small overlays may come from different
        // sheets. Resolve complete objects first and give every native
        // stamp at most one owner, preferring the larger assembly.
        var surfaces=new Dictionary<(int X,int Y),(RoomFixture Site,int Height)>();
        var claimed=new HashSet<(int X,int Y,RoomKey Source)>();
        foreach(var (site,(sheet,profile)) in candidates.OrderBy(c=>c.Value.Profile.Tabletop)
            .ThenByDescending(c=>c.Value.Profile.Width*c.Value.Profile.Height).ThenBy(c=>c.Key.Design))
        {
            int lift=profile.Lift;
            // The back of a hanging fitting must touch a complete
            // wall course across its width. Lift along the game camera
            // so each source pixel stays registered to its original ray.
            if(profile.Mounted)
            {
                if(plan==null || !plan.Faces.TryGetValue((site.Left/16,site.Top/16),out var bearing))continue;
                if(Enumerable.Range(0,profile.Width/16).Any(i=>
                    !plan.Faces.TryGetValue((site.Left/16+i,site.Top/16),out var span) ||
                    span.Bottom!=bearing.Bottom))continue;
                lift=bearing.Bottom+profile.Depth-site.Bottom;
                if(lift<0)continue;
            }
            var parent=surfaces.GetValueOrDefault((site.Left,site.Top));
            if(profile.Tabletop)
            {
                if(parent.Height<=0 || Enumerable.Range(0,profile.Width/16).Any(i=>
                    surfaces.GetValueOrDefault((site.Left+16*i,site.Top))!=parent))continue;
                lift=parent.Height;
            }
            IEnumerable<(int,int,RoomKey)> Stamps()
            {
                foreach(var (x,y,key,_) in profile.Parts())
                    yield return (site.Left+x*16,site.Top+y*16,key);
            }
            if(Stamps().Any(claimed.Contains))continue;
            claimed.UnionWith(Stamps());
            if(profile.Tabletop)Supports[site.Fixture]=parent.Site;
            if(profile.Surface>0)
                for(int row=profile.SurfaceRow;row<profile.SurfaceRow+profile.SurfaceRows;row++)
                for(int x=site.Left;x<site.Right;x+=16)
                    surfaces[(x,site.Top+row*16)]=(site.Fixture,profile.Surface+lift);
            fixtureLift[site.Fixture]=lift;
            if(profile.Layers==null)
                RegisterPart(site,layers,sheet,(u,v,id)=>id==profile.Stamp(u,v) || profile.Overlay?.Invoke(u,v,id)==true);
            else
                foreach(var group in profile.Layers.GroupBy(m=>(m.Source.Sheet,m.Source.Columns,Background:m.Underlay!=null)).OrderByDescending(g=>g.Key.Background))
                {
                    var owner=(group.Key.Sheet,group.Key.Columns)==(profile.Origin!.Value.Sheet,sheet.SheetWidth)?sheet:
                        map.TileSheets.First(s=>(group.Key.Sheet,group.Key.Columns)==(IndoorWall.AtlasKey(s.ImageSource),s.SheetWidth));
                    RegisterPart(site,group.Key.Background?back:layers,owner,(u,v,id)=>
                        group.Any(m=>m.X==u && m.Y==v && m.Source.Tile==id) ||
                        !group.Key.Background && owner==sheet && profile.Overlay?.Invoke(u,v,id)==true);
                }
        }
    }
}
