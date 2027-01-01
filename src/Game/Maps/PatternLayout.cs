using StardewPBR;
using xTile.Tiles;

namespace StardewPBR;

// Every object repeats on its own map. Reserve explicit source locations
// first so overlapping legacy drawings keep their original placements.
// A renovation which changes one member invalidates the entire match.
internal static class PatternLayout
{
    internal static void Read(WorldGeometry world,xTile.Map map,string name,MapWindow area,
        SpritePattern[] drawings,Func<string,Func<int,int,uint>?> texture)
    {
        if(drawings.Length==0)return;
        var sheets=new Dictionary<string,Func<int,int,uint>?>();
        Func<int,int,uint>? Art(string source)
        {
            if(!sheets.TryGetValue(source,out var read))sheets[source]=read=texture(source);
            return read;
        }
        var back=map.GetLayer("Back");
        var candidates=drawings.Where(d=>d.Steps.Length>0 && (d.Floor ||
            string.Equals(Terrain.MapAsset(name),d.Map,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(d=>d.Floor).ThenByDescending(d=>d.Members.Length).ThenBy(d=>d.Id,StringComparer.Ordinal);
        var repeats=new List<Action>();
        void FinishObjects()
        {
            foreach(var repeat in repeats)repeat();
            repeats.Clear();
        }
        foreach(var d in candidates)
        {
            // Claim every matching object before the general floor pass.
            if(d.Floor && repeats.Count!=0)FinishObjects();
            var first=d.Members[0];
            var layer=map.GetLayer(first.Layer);
            if(layer==null)continue;
            int left=d.Left(),top=d.Top(),width=d.Width(),height=d.Height();
            bool Match(SpritePattern.Member m,int dx,int dy)
            {
                var l=map.GetLayer(m.Layer);
                int x=m.X+dx,y=m.Y+dy;
                if(l==null || (uint)x>=l.LayerWidth || (uint)y>=l.LayerHeight ||
                    l.Tiles[x,y] is not StaticTile tile || tile.TileIndex!=m.Tile ||
                    tile.TileSheet.SheetWidth!=m.Columns)return false;
                return IndoorWall.AtlasKey(tile.TileSheet.ImageSource)==m.Sheet;
            }
            PatternStamp? stamp=null;
            void Try(int dx,int dy)
            {
                int x=left+dx,y=top+dy;
                if(x*16>=area.X+area.Width || y*16>=area.Y+area.Height ||
                    x*16+width<=area.X || y*16+height<=area.Y ||
                    !d.Members.All(m=>Match(m,dx,dy) && !world.PatternAt.ContainsKey((m.X+dx,m.Y+dy,m.Layer))))return;
                if(stamp==null)
                {
                    var ink=new uint[width*height];
                    foreach(var m in d.Members.OrderBy(m=>m.Layer.StartsWith("Back")?0:
                        m.Layer.StartsWith("Buildings")?1:m.Layer.StartsWith("Front")?2:3))
                    {
                        var source=map.GetLayer(m.Layer).Tiles[m.X+dx,m.Y+dy].TileSheet.ImageSource;
                        var read=Art(source);
                        if(read==null)return;
                        int u=m.Tile%m.Columns*16,v=m.Tile/m.Columns*16;
                        for(int b=0;b<16;b++)
                        for(int a=0;a<16;a++)
                        {
                            var color=read(u+a,v+b);
                            if(color>>24<128)continue;
                            ink[((m.Y-top)*16+b)*width+(m.X-left)*16+a]=color;
                        }
                    }
                    if(!ink.Any(c=>c!=0))return;
                    stamp=new(d,d.Compile(),ink);
                }
                var instance=new PatternPlacement(stamp,x,y);
                world.Patterns.Add(instance);
                foreach(var m in d.Members)world.PatternAt.Add((m.X+dx,m.Y+dy,m.Layer),instance);
                // Once a foreground sprite stands up, its old footprint must
                // reveal the actual Back tile instead of a second flat copy.
                if(d.Floor || back==null) return;
                foreach(var m in d.Members.DistinctBy(m=>(m.X,m.Y)))
                {
                    int col=m.X+dx,row=m.Y+dy;
                    if(col>=back.LayerWidth || row>=back.LayerHeight ||
                        world.PatternAt.ContainsKey((col,row,"Back")) ||
                        back.Tiles[col,row] is not StaticTile tile || tile.TileIndex<0 ||
                        Art(tile.TileSheet.ImageSource) is not { } read)continue;
                    int stride=tile.TileSheet.SheetWidth;
                    int u=tile.TileIndex%stride*16,v=tile.TileIndex/stride*16;
                    for(int j=0;j<16;j++)
                    for(int i=0;i<16;i++)
                    {
                        int px=col*16+i-area.X,py=row*16+j-area.Y;
                        if((uint)px>=area.Width || (uint)py>=area.Height ||
                            stamp.Ink[((row-y)*16+j)*width+(col-x)*16+i]==0)continue;
                        var color=read(u+i,v+j);
                        if(color>>24>=128)(world.PatternBacking??=new())[py*area.Width+px]=color;
                    }
                }
            }
            Try(0,0);
            void Repeat()
            {
                for(int y=0;y<layer.LayerHeight;y++)
                for(int x=0;x<layer.LayerWidth;x++)
                    if((x!=first.X || y!=first.Y) && layer.Tiles[x,y]?.TileIndex==first.Tile)
                        Try(x-first.X,y-first.Y);
            }
            if(d.Floor)Repeat();else repeats.Add(Repeat);
        }
        FinishObjects();
    }
}

internal sealed partial class MapBuildings
{
    readonly HashSet<Site> replaced=new();
    // A registered multi-tile fixture is inseparable. Release it when a
    // member is reassigned, so it cannot draw over the corrected sprite.
    internal void Release(RoomFixture fixture)
    {
        foreach(var site in cells.Values.Concat(details.Values).Concat(parts.Values.SelectMany(p=>p)))
            if(site.Site.Fixture==fixture)replaced.Add(site.Site);
    }
    internal void ClaimPatterns(WorldGeometry world)
    {
        foreach(var instance in world.Patterns)
        {
            var d=instance.Stamp.Drawing;
            if(d.Floor)continue;
            int dx=instance.X-d.Left(),dy=instance.Y-d.Top();
            foreach(var m in d.Members)
            {
                int x=m.X+dx,y=m.Y+dy;
                if(Match(m.Sheet,x,y,x*16,y*16,m.Tile%m.Columns*16,m.Tile/m.Columns*16,16,16) is { } site &&
                    !IndoorWall.Model(site.Design))replaced.Add(site);
            }
        }
    }
}
