using xTile.Tiles;
using MapLayer=xTile.Layers.Layer;

namespace StardewPBR;

// A native animated course is a single rigid placement. Identify it
// from the layer sequence before the game draw or offline raster pass.
internal sealed class WaterfallPlan
{
    readonly Dictionary<(int X,int Y),HashSet<int>> flowPaint=new();
    readonly WorldGeometry world;
    readonly MapWindow region;
    int w=>region.Width;
    int h=>region.Height;

    internal WaterfallPlan(WorldGeometry world,MapWindow region)
    {
        this.world=world;
        this.region=region;
    }

    internal static Tile? FlowTile(MapLayer? layer,int x,int y)=>layer!=null && (uint)x<layer.LayerWidth &&
        (uint)y<layer.LayerHeight?layer.Tiles[x,y]:null;
    static bool FlowAsset(Tile tile)=>tile.TileSheet.SheetWidth==36 && FlowSheet(tile.TileSheet.ImageSource);

    // Recognize the curtain from its two animated columns and the splash
    // below them. No map name or absolute placement is part of the stamp.
    internal void ReadStreamFall(MapLayer? front,MapLayer? always,Func<TileSheet,ShoreAtlas> read)
    {
        if((front??always) is not { } bounds)return;
        // The splash can live on Front with the inlet on AlwaysFront.
        // Follow the animated frames across layers, ignoring still spray.
        int Frame(int x,int y)
        {
            int At(MapLayer? layer)=>FlowTile(layer,x,y) is AnimatedTile a && FlowAsset(a) &&
                a.TileFrames.Length==RiverFall.FrameCount && a.FrameInterval==RiverFall.Interval
                ?a.TileFrames[0].TileIndex:-1;
            int top=At(always);
            return top>=0?top:At(front);
        }
        for(int y=Math.Max(0,region.Y/16-6-ShorePlan.Margin);y<Math.Min(bounds.LayerHeight,(region.Y+h+15)/16+ShorePlan.Margin);y++)
        for(int x=1;x<bounds.LayerWidth;x++)
        {
            if(Frame(x,y) is not (145 or 409))continue;
            int columns=RiverFall.WidthAt(Frame,x,y);
            if(columns!=0)ReadFall(x-1,y,RiverFall.Cascade(columns),columns*7-8,front,always,read);
        }
        if(front==null)return;
        var course=RiverFall.Stream;
        for(int y=Math.Max(1,region.Y/16-3-ShorePlan.Margin);y<Math.Min(front.LayerHeight,(region.Y+h+15)/16+1+ShorePlan.Margin);y++)
        for(int x=Math.Max(1,region.X/16-2-ShorePlan.Margin);x<Math.Min(front.LayerWidth,(region.X+w+15)/16+1+ShorePlan.Margin);x++)
        {
            // Phases can differ between neighbouring drops. Match all
            // columns at a common frame instead of assuming phase zero.
            if(FlowTile(front,x,y) is not AnimatedTile first || !FlowAsset(first) ||
                first.TileFrames.Length!=course.Frames)continue;
            int phase=Array.FindIndex(first.TileFrames,t=>t.TileIndex==1);
            if(phase<0)continue;
            bool Match(int col,int row,int id)=>FlowTile(front,x+col,y+row) is AnimatedTile a &&
                a.TileFrames.Length==course.Frames && FlowAsset(a) && a.TileFrames[phase].TileIndex==id;
            if(!Match(0,0,1) || !Match(1,0,2) || !Match(0,1,37) || !Match(1,1,38) ||
                !Match(-1,2,72) || !Match(2,3,111))continue;
            ReadFall(x-1,y-1,course,12,front,always,read);
        }
    }

    // Copy both layers in native draw order. Keep the fallback paint
    // intact when a custom sheet or sequence does not match the course.
    bool ReadFall(int tx,int ty,RiverFall.Course course,int expected,MapLayer? front,MapLayer? always,
        Func<TileSheet,ShoreAtlas> read)
    {
        // A feeder outside the crop still sets boundary conditions for
        // the neighbouring shore. Read the same margin as the shore fit.
        int reach=ShorePlan.Margin*16;
        if(region.X>=tx*16+course.Width+reach || region.X+w+reach<=tx*16 ||
            region.Y>=ty*16+course.Height+reach || region.Y+h+reach<=ty*16)return false;
        var frames=Enumerable.Range(0,course.Frames)
            .Select(_=>new uint[course.Width*course.Height]).ToArray();
        var keys=new Dictionary<(int,int),HashSet<int>>();
        int animatedCount=0;
        bool valid=true;
        foreach(var layer in new[]{front,always})
        for(int row=0;row<course.Height/16;row++)
        for(int col=0;col<course.Width/16;col++)
        {
            var tile=FlowTile(layer,tx+col,ty+row);
            if(tile==null || !FlowAsset(tile))continue;
            if(read(tile.TileSheet) is not {Width:576,Art:{ } ink} atlas){valid=false;continue;}
            var sequence=tile as AnimatedTile;
            if(sequence!=null)
            {
                if(sequence.FrameInterval!=course.Interval || sequence.TileFrames.Length!=frames.Length)
                    {valid=false;continue;}
                animatedCount++;
            }
            for(int k=0;k<frames.Length;k++)
            {
                int id=sequence?.TileFrames[k].TileIndex??tile.TileIndex;
                if(!keys.TryGetValue((tx+col,ty+row),out var ids))keys[(tx+col,ty+row)]=ids=new();
                ids.Add(id);
                int left=id%36*16,top=id/36*16;
                if(id<0 || top+16>atlas.Height){valid=false;continue;}
                for(int v=0;v<16;v++)
                for(int u=0;u<16;u++)
                {
                    int at=(row*16+v)*course.Width+col*16+u;
                    var color=ink[(v+top)*576+left+u].PackedValue;
                    frames[k][at]=ShorePaint.Over(color,frames[k][at]);
                }
            }
        }
        if(!valid || animatedCount!=expected)return false;
        foreach(var pair in keys)flowPaint[pair.Key]=pair.Value;
        world.Fall=new(region,frames,tx*16,ty*16,course){Next=world.Fall};
        return true;
    }

    static bool FlowSheet(string name)=>ShoreCatalog.Family(name).Equals("Waterfalls",StringComparison.OrdinalIgnoreCase);

    internal bool FlowPaint(string asset,int x,int y,int u,int v)=>flowPaint.Count!=0 && FlowSheet(asset) &&
        flowPaint.TryGetValue((x,y),out var frames) && frames.Contains(v/16*36+u/16);

}
