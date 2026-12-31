using System.Collections.Concurrent;
using static StardewPBR.Terrain;

namespace StardewPBR;

internal sealed partial class SpriteTile
{
    // Ports run west to east on horizontal edges, north to south
    // on vertical ones. Each sample is a corner, including both ends.
    // In projection, equal Z at a shared vertex also means equal Y.
    internal sealed class Port : IEquatable<Port>
    {
        readonly float[] heights=new float[17];
        internal float this[int k]=>heights[k];
        readonly int hash;
        public bool Equals(Port? other)=>other!=null && heights.AsSpan().SequenceEqual(other.heights);
        public override bool Equals(object? other)=>other is Port port && Equals(port);
        public override int GetHashCode()=>hash;

        internal Port(Func<int,float> sample)
        {
            var code=new HashCode();
            for(int i=0;i<=16;i++)
            {
                heights[i]=sample(i);
                code.Add(heights[i]);
            }
            hash=code.ToHashCode();
        }

        internal float Gap(Port other,int offset,int covered=0)
        {
            float gap=0;
            // A corner is constrained if either incident segment is exposed.
            int visible=(~covered)&0xffff;
            int corners=visible | (visible<<1);
            for(int i=0;i<=16;i++)
                if((corners&(1<<i))!=0)gap=Math.Max(gap,Math.Abs(this[i]-other[i]-offset));
            return gap;
        }
    }

    internal sealed class Sockets
    {
        internal readonly Port North,South,East,West;
        internal Sockets(SpriteTile tile)
        {
            North=new(i=>i==16?tile.Cell(15,0).B:tile.Cell(i,0).A);
            South=new(i=>i==16?tile.Cell(15,15).C:tile.Cell(i,15).D);
            West=new(i=>i==16?tile.Cell(0,15).D:tile.Cell(0,i).A);
            East=new(i=>i==16?tile.Cell(15,15).C:tile.Cell(15,i).B);
        }
    }

    internal readonly Sockets? Contacts;
    internal const int Inset=4;
    internal bool Turn=>Key.Family=="outdoorsTileSheet" && Key.Id is
        296 or 321 or 346 or 371 or 299 or 324 or 349 or 922 or
        342 or 367 or 392 or 417 or 442 or 368 or 393 or 418 or 443 or
        464 or 489 or 514 or 539 or 440 or 465 or 490 or 515 or 540;
    internal sealed class Piece
    {
        internal readonly IndexedModel Model;
        readonly Panel[] panels;
        readonly BankCell[]? strip;
        internal ReadOnlySpan<Panel> Panels=>panels;
        internal Piece(IndexedModel model,Panel[] panels,BankCell[]? strip=null)
        {
            Model=model;
            this.panels=panels;
            this.strip=strip;
        }
        internal BankCell Cell(int u,int v)=>strip!.Length==256?strip[v*16+u]:strip[v*Inset+u%Inset];
    }

    // Every turn has a fixed middle and two separate end pieces.
    // Only the end pieces plug into the matching neighbour. Reuse the
    // same geometry across maps, seasons, placements and camera crops.
    internal readonly Piece? West,East;
    static readonly ConcurrentDictionary<(SpriteKey Key,bool East,Port Target),Piece> connectors=new();
    internal Piece Connect(bool east,Port target)=>connectors.GetOrAdd((Key,east,target),
        static (key,tile)=>tile.Bridge(key.East,key.Target),this);

    Piece Bridge(bool east,Port target)
    {
        int start=east?16-Inset:0,inside=east?start:Inset;
        float Z(int u,int v)
        {
            float inner=v==16?Cell(inside,15).D:Cell(inside,v).A;
            float weight=Math.Abs(u-inside)/(float)Inset;
            return inner*(1-weight)+target[v]*weight;
        }
        var strip=new BankCell[16*Inset];
        for(int v=0;v<16;v++)
        for(int u=start;u<start+Inset;u++)
            strip[v*Inset+u-start]=new(Z(u,v),Z(u+1,v),Z(u+1,v+1),Z(u,v+1));
        return Bake(strip,start,Inset,start,start+Inset);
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
    internal int Connections {get;private set;}

    // Horizontal turns may finish against the flat terrace for one
    // frame before touching a stone. Never match across a storey,
    // a stair, a graded landing, a rear edge or the back of a return.
    static readonly SpriteTile.Port plateau=new(_=>SpriteTile.Rise);
    static readonly SpriteTile.Port field=new(_=>0);
    // A narrow return often sees only unclassified grass on its
    // inside. If a whole side course matches the exposed rock rail
    // and the next side already agrees, carry that height to the corner.
    // Compare the complete span before changing a single placement.
    HashSet<int> AlignReturns(List<(int Index,SpriteTile Tile,TerrainSprite? Source)> buried)
    {
        var returns=buried.ToDictionary(p=>p.Index,p=>p.Tile);
        var lifted=new HashSet<int>();
        for(int i=0;i<grid.Length-Width;i++)
        {
            var toe=grid[i];
            if(toe.Asset is not {Side:true,Toe:true} tile)continue;
            int dx=tile.ShelfDirection;
            int x=i%Width;
            if((uint)(x-dx)>=Width || (uint)(x+dx)>=Width)continue;
            var next=grid[i+Width];
            if(returns.GetValueOrDefault(i+Width)?.Kind!=(dx==1?ReliefKind.EastHigh:ReliefKind.WestHigh) ||
                next.Level!=toe.Level+1 || next.Transition!=null)continue;
            int row=3;
            for(;row>=0;row--)
            {
                int j=i-(3-row)*Width;
                if(j<0)break;
                var s=grid[j];var adjacent=grid[j-dx];
                if(s.Asset?.ShelfDirection!=dx || s.Asset.Row!=row || s.Level!=toe.Level ||
                    s.Mount!=s.Z || adjacent.Asset is not {Front:true,Side:false} front ||
                    front.Row!=row || front.Key.Family!=tile.Key.Family || adjacent.Mount!=next.Z ||
                    stairSides.Contains(j) || stairReturns.ContainsKey(j) || grades.ContainsKey(j) ||
                    approaches.ContainsKey(j) || s.Transition!=null || s.FittedFace!=null)break;
                var aligned=s with {Level=next.Level};
                // A diagonal cap can slope across half a tile. Lower
                // courses must match at all sixteen edge samples.
                float gap=dx==1?HorizontalGap(adjacent,aligned):HorizontalGap(aligned,adjacent);
                if(gap>(row==0?8:.01f))break;
            }
            if(row>=0 && !(row==0 && i/Width==2))continue;
            for(int j=i;j>=0 && j>=i-3*Width;j-=Width)
            {
                grid[j]=grid[j] with {Level=next.Level};
                lifted.Add(j);
            }
        }
        return lifted;
    }

    void FitContacts(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        var covers=new Covers(map,owners);
        for(int x=0;x+1<Width;x++)
        {
            for(int y=0;y<Height;y++)
            {
                int i=y*Width+x;
                ref var a=ref grid[i];
                ref var b=ref grid[i+1];
                if(a.Asset?.Turn!=true && b.Asset?.Turn!=true)continue;
                int covered=covers.East(i);
                if(covered==0xffff)continue;
                if(a.Asset?.Contacts is { } left && b.Asset?.Contacts is { } right)
                {
                    if(a.Z!=b.Z || a.Asset.ShelfDirection==1 || b.Asset.ShelfDirection==-1)continue;
                    float gap=left.East.Gap(right.West,0,covered);
                    if(gap==0 || gap>16)continue;
                    if(a.Asset.Turn && !stairSides.Contains(i))a=a with {East=a.Asset.Connect(true,right.West)};
                    else if(b.Asset.Turn && !stairSides.Contains(i+1))b=b with {West=b.Asset.Connect(false,left.East)};
                }
                else if(a.Asset?.Turn==true && b.Asset==null && !stairSides.Contains(i))
                    a=a with {East=End(a,i+1,true,covered)};
                else if(b.Asset?.Turn==true && a.Asset==null && !stairSides.Contains(i+1))
                    b=b with {West=End(b,i,false,covered)};
            }

            // A connector may span a course of several tiles. Reject a
            // run if a corner would tear a previously joined course.
            Validate(x,true,covers);
            Validate(x+1,false,covers);
        }

    }

    Conflict[] MeasureContacts(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        var covers=new Covers(map,owners);
        var issues=new List<Conflict>();
        // Report incompatible rock pairs before the survey can cover
        // them with a closure. Sharp field drops stay separate.
        for(int i=0;i<grid.Length;i++)
        {
            var a=grid[i];
            if(a.Asset?.Contacts==null)continue;
            if(a.West!=null)Connections++;
            if(a.East!=null)Connections++;
            int x=i%Width,y=i/Width;
            if(x+1<Width && grid[i+1].Asset?.Contacts!=null)
            {
                Record(grid[i+1],false,covers.East(i));
            }
            if(y+1<Height && grid[i+Width].Asset?.Contacts!=null)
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

    SpriteTile.Piece? End(Placement turn,int other,bool east,int covered)
    {
        var tile=turn.Asset!;
        if(grades.ContainsKey(other) || surfaces[other]?.Kind!=ReliefKind.Floor)return null;
        var port=east?tile.Contacts!.East:tile.Contacts!.West;
        // A turning rock can meet the first row of a raised field
        // before meeting the next front. Its socket is the final shared
        // edge of the field, not the original flood-fill level.
        var target=tile.Row<=0 && approaches.TryGetValue(other,out var apron) && apron.Length==256
            ?new SpriteTile.Port(v=>{
                var c=apron[Math.Min(v,15)*16+(east?0:15)];
                return (east?v==16?c.D:c.A:v==16?c.C:c.B)-turn.Mount;
            })
            :(grid[other].Z-turn.Z) switch
        {
            0 when tile.Toe=>field,
            int z when z==SpriteTile.Rise && tile.Row<=0=>plateau,
            _=>null
        };
        return target!=null && port.Gap(target,0,covered) is >0 and <=8?
            tile.Connect(east,target):null;
    }

    void Validate(int x,bool east,Covers covers)
    {
        bool Attached(Placement p)=>(east?p.East:p.West)!=null;
        int left=east?16-SpriteTile.Inset:0;
        for(int row=0;row<Height;)
        {
            if(!Attached(At(x,row))){row++;continue;}
            int start=row;
            while(row<Height && Attached(At(x,row)))row++;
            bool valid=true;
            for(int y=Math.Max(1,start);y<=Math.Min(row,Height-1);y++)
            {
                var a=At(x,y-1);
                var b=At(x,y);
                if(a.Asset?.Contacts==null || b.Asset?.Contacts==null)continue;
                int covered=covers.South((y-1)*Width+x);
                for(int u=left;u<left+SpriteTile.Inset && valid;u++)
                {
                    if((covered&(1<<u))!=0)continue;
                    var p=a.Cell(u,15);
                    var q=b.Cell(u,0);
                    var before=a.Asset.Cell(u,15);
                    var after=b.Asset.Cell(u,0);
                    float dz=a.Mount-b.Mount;
                    valid=Math.Abs(p.D-q.A+dz)<=Math.Abs(before.D-after.A+dz) &&
                          Math.Abs(p.C-q.B+dz)<=Math.Abs(before.C-after.B+dz);
                }
                if(!valid)break;
            }
            if(valid)continue;
            for(int y=start;y<row;y++)
            {
                ref var p=ref grid[y*Width+x];
                p=east?p with {East=null}:p with {West=null};
            }
        }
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
