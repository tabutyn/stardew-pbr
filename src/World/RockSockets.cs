using static StardewPBR.Terrain;

namespace StardewPBR;

internal sealed partial class SpriteTile
{
    internal sealed partial class Piece
    {
        internal readonly IndexedModel Model;
        internal string? Labels {get;init;}
        internal string? Bevel {get;init;}
        readonly Panel[] panels;
        readonly BankCell[]? strip;
        internal ReadOnlySpan<Panel> Panels=>panels;
        internal Piece(IndexedModel model,Panel[] panels,BankCell[]? strip=null)
        {
            Model=model;
            this.panels=panels;
            this.strip=strip;
        }
        internal BankCell[] Cells=>strip??throw new InvalidOperationException("Missing cell data");
        internal BankCell Cell(int u,int v)=>Cells[v*16+u];
    }

}

internal sealed partial class SpriteLandscape
{
    internal readonly record struct Conflict(int X,int Y,bool South,float Gap,int Covered);
    internal int HiddenSteps {get;private set;}

    // A seam requires two visible surfaces. One sheet of permanent
    // foreground ink on either side can hide a segment of the join.
    readonly record struct Covers(TerrainSpriteMap Map,TerrainSprite?[] Owners)
    {
        TerrainSpriteMap.Cover At(int i)=>Map.BorderCover(i,Owners[i]);
        internal int East(int i)=>At(i).East | At(i+1).West;
        internal int South(int i)=>At(i).South | At(i+Map.Width).North;
    }
    readonly Conflict[] conflicts;
    internal ReadOnlySpan<Conflict> Conflicts=>conflicts;
    // A narrow return often sees only unclassified grass on its
    // inside. If a whole side course matches the exposed rock rail
    // and the next side already agrees, carry that height to the corner.
    // Compare the complete span before changing a single placement.
    HashSet<int> AlignReturns()
    {
        var lifted=new HashSet<int>();
        for(int i=0;i<grid.Length-Width;i++)
        {
            var toe=grid[i];
            if(toe.Asset is not {Side:true,Row:>0} tile)continue;
            int dx=tile.ShelfDirection;
            int x=i%Width;
            if((uint)(x-dx)>=Width || (uint)(x+dx)>=Width)continue;
            var next=grid[i+Width];
            // A partial side can turn earlier than the fourth row.
            // The next north socket and the opposite edge of each
            // exposed row determine its seat, even across sheets.
            int socket=dx==1?CliffBoundary.Left:CliffBoundary.Right;
            int cap=i-(tile.Row+1)*Width-dx;
            if(next.Mount!=next.Z || next.Asset?.Boundary?.North!=socket &&
                !(cap>=0 && !tile.EndsCourse && grid[cap].Asset?.Boundary?.North==socket &&
                  next.Asset is {StartsCourse:true,Side:false}))continue;
            // A narrow end column can touch the upper field on both
            // sides. Its cap sits between two matching side courses.
            // Seat the entire end column with those courses only when
            // all four horizontal sockets fit and its far side is free.
            bool freeEnd=tile.EndsCourse && next.Level==toe.Level && cap>=Width &&
                grid[cap].Asset is {Kind:ReliefKind.Cap,Boundary:{ } port} &&
                port.North==socket &&
                grid[cap-Width].Asset?.ShelfDirection==dx && grid[cap-Width].Mount==toe.Mount &&
                grid[cap].Mount==next.Z+SpriteTile.Rise && grid[i-dx+Width].Asset==null;
            if(!freeEnd && next.Level!=toe.Level+1)continue;
            int row=tile.Row;
            for(;row>=0;row--)
            {
                int j=i-(tile.Row-row)*Width;
                if(j<0)break;
                var s=grid[j];var adjacent=grid[j-dx];
                if(s.Asset?.ShelfDirection!=dx || s.Asset.Row!=row || s.Level!=toe.Level ||
                    s.Mount!=s.Z || adjacent.Asset is not {Front:true,Side:false} front ||
                    front.Row!=row || adjacent.Mount!=(freeEnd?grid[cap].Mount:next.Z) ||
                    stairSides.Contains(j) || stairReturns.ContainsKey(j) || grades.ContainsKey(j) ||
                    approaches.ContainsKey(j))break;
                if(freeEnd && ((uint)(x-2*dx)<Width && grid[j-2*dx].Asset!=null ||
                    stairSides.Contains(j-dx) || grades.ContainsKey(j-dx)))break;
                var aligned=s with {Level=next.Level};
                if(freeEnd)adjacent=adjacent with {Level=next.Level};
                // A diagonal cap can slope across half a tile. Lower
                // courses must match at all sixteen edge samples.
                float gap=dx==1?HorizontalGap(adjacent,aligned):HorizontalGap(aligned,adjacent);
                if(gap>(row==0 && !freeEnd?8:.01f))break;
            }
            if(row>=0 && !(row==0 && tile.Row>1 && i/Width==tile.Row-1))continue;
            if(freeEnd)
            {
                for(int j=cap;j<=i-dx;j+=Width)grid[j]=grid[j] with {Level=next.Level};
                continue;
            }
            for(int j=i;j>=0 && j>=i-tile.Row*Width;j-=Width)
            {
                grid[j]=grid[j] with {Level=next.Level};
                lifted.Add(j);
            }
        }
        return lifted;
    }

    Conflict[] MeasureContacts(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        var covers=new Covers(map,owners);
        var issues=new List<Conflict>();
        // Compare structural pairs before masking individual layers.
        // Sharp field drops stay separate.
        for(int i=0;i<grid.Length;i++)
        {
            var a=grid[i];
            if(a.Asset?.Front!=true)continue;
            int x=i%Width,y=i/Width;
            if(x+1<Width && grid[i+1].Asset?.Front==true)
            {
                Record(grid[i+1],false,covers.East(i));
            }
            if(y+1<Height && grid[i+Width].Asset?.Front==true)
            {
                Record(grid[i+Width],true,covers.South(i));
            }

            void Record(Placement b,bool south,int covered)
            {
                float Gap(int skip)=>south?VerticalGap(a,b,skip):HorizontalGap(a,b,skip);
                float visible=Gap(covered);
                if(visible>0)issues.Add(new(x,y,south,visible,covered));
                else if(covered!=0 && Gap(0)>0)HiddenSteps++;
            }
        }
        return issues.ToArray();
    }

    internal static float HorizontalGap(Placement a,Placement b,int covered=0)
    {
        float gap=0;
        for(int v=0;v<16;v++)
        {
            if((covered&(1<<v))!=0)continue;
            var p=a.Cell(15,v);
            var q=b.Cell(0,v);
            gap=Math.Max(gap,Math.Max(Math.Abs(p.B+a.Mount-q.A-b.Mount),Math.Abs(p.C+a.Mount-q.D-b.Mount)));
        }
        return gap;
    }
    internal static float VerticalGap(Placement a,Placement b,int covered=0)
    {
        float gap=0;
        for(int u=0;u<16;u++)
        {
            if((covered&(1<<u))!=0)continue;
            var p=a.Cell(u,15);
            var q=b.Cell(u,0);
            gap=Math.Max(gap,Math.Max(Math.Abs(p.D+a.Mount-q.A-b.Mount),Math.Abs(p.C+a.Mount-q.B-b.Mount)));
        }
        return gap;
    }
}
