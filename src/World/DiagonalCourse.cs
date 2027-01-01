namespace StardewPBR;

// In a stepped diagonal the next column begins one row further down.
// A corner, through stone and split toe share one vertical plane in 3D.
// The two directions retain their own source art and relief.
internal static class DiagonalCourse
{
    internal const string Cap="diagonalCap",Stone="diagonalStone",Toe="diagonalToe",Sill="diagonalSill";
    const int Sheet=4096,Reverse=2*Sheet,Half=4*Sheet;
    // The pitch code is part of the baked catalog address.
    internal const int InclinePitch=4,Straight=5,HighToe=6,LowToe=7;
    // Each half spans eight rows. The leading and trailing frames meet
    // at mid-height and each pair advances by one tile.
    internal static int Pitch(SpriteKey key)=>key.Id/Half;
    internal static SpriteKey Pair(string family,SpriteKey source,int half)=>
        new(family,Part(family,source,-1).Id+half*Half);
    internal static SpriteKey Incline(string family,SpriteKey source,int direction)=>
        new(family,Part(family,source,direction).Id+InclinePitch*Half);
    internal static bool Pad(SpriteKey key)=>key.Family==Cap && Original(key) is {Family:"outdoorsTileSheet",Id:441 or 444};
    internal static bool Inclined(SpriteKey key)=>Model(key) && Pitch(key)==InclinePitch;
    internal static bool Model(SpriteKey key)=>key.Family is Cap or Stone or Toe or Sill;
    internal static SpriteKey Part(string family,SpriteKey key,int direction)=>new(family,
        key.Id+(key.Family=="outdoorsTileSheet2"?Sheet:0)+(direction<0?Reverse:0));
    internal static bool Mirrored(SpriteKey key)=>key.Id%Half>=Reverse;
    internal static SpriteKey Original(SpriteKey key)=>new(key.Id%Reverse<Sheet?"outdoorsTileSheet":"outdoorsTileSheet2",key.Id%Sheet);
    internal static int Direction(SpriteKey key)=>key.Family!="outdoorsTileSheet"?0:key.Id switch {
        747 or 440 or 299 or 470 or 496=>1,
        425 or 296 or 342 or 368=>-1,
        _=>0
    };
}

internal sealed partial class SpriteLandscape
{
    readonly record struct ColumnRun(int Start,int Height,int? Landing,int Direction,bool Cap,int Half,bool Elbow);
    void ConnectDiagonals(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        // A lintel can interrupt part of a course. Only a complete column
        // from the same connected rim can set the elevation above it.
        var runs=new Dictionary<int,ColumnRun>();
        for(int start=0;start<grid.Length;start++)
        {
            if(owners[start] is not { } cap || grid[start].Asset==null)continue;
            int direction=DiagonalCourse.Direction(new(cap.Family,cap.Id));
            if(direction==0)continue;
            bool elbow=false;
            if(start>=Width && grid[start-Width].Asset is { } above)
            {
                if(!above.Side || !above.StartsCourse || above.ShelfDirection!=direction ||
                    map.HasAssignment(start%Width,start/Width-1) ||
                    start>=2*Width && grid[start-2*Width].Asset!=null)continue;
                elbow=true;
            }
            bool AtHead(int dx,int id)=>(uint)(start%Width+dx)<Width &&
                owners[start+dx] is {Family:"outdoorsTileSheet"} neighbour && neighbour.Id==id;
            int half=cap.Id==368 && AtHead(-1,342)?1:cap.Id==342 && AtHead(1,368)?2:0;
            if(cap.Id==368 && half==0)continue;
            int rows=0;
            int? landing=null;
            for(int j=start;j<grid.Length && (half!=0 || rows<CliffSpan.Max);j+=Width)
            {
                if(owners[j] is not { } s || map.Assigned(s) || stairReturns.ContainsKey(j) ||
                    map.Tracks.Return(j%Width,j/Width)!=null || s.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
                    grid[j].Asset is not {Front:true,Side:false} piece ||
                    SpriteTile.Profile(new(s.Family,s.Id)).Kind is not (ReliefKind.Face or ReliefKind.Cap) ||
                    rows>0 && s.Family=="outdoorsTileSheet" && s.Id is 425 or 747)break;
                rows++;
                if(!piece.EndsCourse || At(j%Width,j/Width+1).Asset is {EndsCourse:true,Side:false} &&
                    (half!=0 || At(j%Width,j/Width+2).Asset==null))continue;
                if(rows>=CliffSpan.Min-(half==1?1:0) && At(j%Width,j/Width+1).Asset==null)
                    landing=At(j%Width,j/Width+1).Z;
                else rows=0;
                break;
            }
            if(rows>0)runs.Add(start,new(start,rows,landing,direction,cap.Id is 425 or 747,half,elbow));
        }
        var next=new Dictionary<int,ColumnRun>();
        var children=new HashSet<int>();
        foreach(var a in runs.Values)
        {
            if((uint)(a.Start%Width+a.Direction)>=Width)continue;
            int adjacent=a.Start+a.Direction+(a.Half==1?0:Width);
            if(!runs.TryGetValue(adjacent,out var b) &&
                !(runs.TryGetValue(adjacent+Width,out b) && b.Elbow))continue;
            if(a.Landing!=null && b.Landing!=null && a.Landing!=b.Landing)continue;
            if(a.Direction!=b.Direction || (a.Half==1)!=(b.Half==2))continue;
            next[a.Start]=b;
            children.Add(b.Start);
        }
        foreach(var head in runs.Values)
        {
            if(children.Contains(head.Start))continue;
            int dir=head.Direction;
            var chain=new List<ColumnRun>{head};
            while(next.TryGetValue(chain[^1].Start,out var part))chain.Add(part);
            if(chain.Count==2 && SeatHalfPair(map,owners,head,chain[1]))continue;
            if(chain.Count<2 || !chain.Any(c=>c.Cap))continue;
            var measured=chain.Where(c=>c.Landing!=null).ToArray();
            if(measured.Length==0 || measured.Length==1 && chain.Count(c=>c.Cap)<3)continue;
            var calibrated=measured.Where(c=>c.Half==0).ToArray();
            if(calibrated.Length==0)continue;
            int rows=calibrated.Min(c=>c.Height);
            int foot=measured[0].Landing!.Value;
            if(measured.Any(c=>c.Height<rows || c.Height>rows+1 || c.Landing!=foot))continue;

            // A previously seated straight course owns its shared
            // vertical edge. At an intersecting corner it contributes
            // the crest datum but keeps the full-height through stones.
            bool Seated(ColumnRun c)=>spans.Contains(c.Start+(c.Height-1)*Width);
            // Two shallow caps can connect sheets whose complete foot
            // measurements differ by one row. The grassy shelf inclines
            // over both caps, while the rock below keeps its vertical plane.
            int transition=-1;
            for(int j=0;j<chain.Count-1;j++)
            {
                if(chain[j].Half!=1 || chain[j+1].Half!=2 ||
                    chain[j].Height!=rows || chain[j+1].Height!=rows+1)continue;
                if(!chain.Take(j).Any(c=>c.Landing!=null && c.Height==rows) ||
                    !chain.Skip(j+2).Any(c=>c.Cap && c.Landing!=null && c.Height==rows+1) ||
                    chain.Skip(j+1).Any(c=>c.Landing!=null && c.Height!=rows+1))continue;
                transition=j;
            }
            var anchors=measured.Where(Seated).Select(c=>grid[c.Start].Mount+
                grid[c.Start].Asset!.Maximum).Distinct().ToArray();
            if(anchors.Length>1)continue;
            int rise=(rows-1)*16;
            if(anchors.Length==1)
            {
                int anchored=(int)MathF.Round(anchors[0]-foot);
                if(measured.All(Seated))rise=anchored;
                else if(Math.Abs(rise+(transition>=0?16:0)-anchored)>CliffSpan.Foot)continue;
            }
            for(int j=0;j<chain.Count;j++)
            {
                var column=chain[j];
                if(Seated(column))continue;
                bool uplift=transition>=0 && j>transition;
                bool grade=transition>=0 && (j==transition || j==transition+1);
                int stop=rows+(uplift?1:0);
                for(int v=0;v<column.Height;v++)
                {
                    if(v>=stop && column.Landing==null)break;
                    int i=column.Start+v*Width;
                    var s=owners[i]!.Value;
                    string family=v==0?DiagonalCourse.Cap:v==stop-1?DiagonalCourse.Toe:
                        v==stop?DiagonalCourse.Sill:DiagonalCourse.Stone;
                    var key=new SpriteKey(s.Family,s.Id);
                    int half=grade?(v==0?3:0):v==stop?0:column.Half;
                    var part=SpriteTile.Get(half==0?DiagonalCourse.Part(family,key,dir):
                        DiagonalCourse.Pair(family,key,half));
                    int mount=foot+Math.Max(0,rise+(uplift?16:0)-v*16);
                    grid[i]=new(part,0){Seat=mount,Connected=true};
                    grades.Remove(i);approaches.Remove(i);spans.Add(i);
                }
            }
        }

        // The last diagonal column can turn onto a shorter, parallel
        // shelf. Its inside socket descends one full pixel per row. Only
        // use a graded return when every stone and both end sockets fit.
        foreach(int first in spans.OrderBy(i=>i).ToArray())
        {
            if(grid[first].Asset?.Key.Family!=DiagonalCourse.Cap)continue;
            int dx=DiagonalCourse.Mirrored(grid[first].Asset!.Key)?-1:1;
            int x=first%Width+dx,start=first/Width+1;
            if((uint)x>=Width || At(x,start).Asset is not {Side:true,StartsCourse:true} turn ||
                turn.ShelfDirection!=dx || At(x,start-1).Asset!=null)continue;
            var kind=dx<0?ReliefKind.WestHigh:ReliefKind.EastHigh;
            int length=0;
            for(int y=start;y<Height && length<=CliffSpan.Max;y++)
            {
                var stamp=At(x,y).Asset;
                if(stamp==null || spans.Contains(y*Width+x) || map.HasAssignment(x,y) ||
                    stairReturns.ContainsKey(y*Width+x) || map.Tracks.Contains(x,y) ||
                    (length<4?stamp.ShelfDirection!=dx || stamp.Row!=length:
                    stamp.Kind!=kind || stamp.Boundary is not {Rear:false}))break;
                length++;
            }
            if(length is <CliffSpan.Min or >CliffSpan.Max)continue;
            var baseStone=At(x,start+length);
            if(baseStone.Asset is not {Kind:ReliefKind.Cap} || grid[first].Mount-baseStone.Mount!=16*length)continue;
            Placement Part(int j)=>baseStone with {Asset=SpriteTile.Get(CliffSpan.Approach(dx,length,j)),Connected=true};
            if(VerticalGap(Part(length-1),baseStone)!=0)continue;
            bool fit=true;
            for(int j=0;j<length && fit;j++)
            {
                var other=At(x-dx,start+j);
                fit=other.Asset!=null && DiagonalCourse.Model(other.Asset.Key) &&
                    (dx<0?HorizontalGap(Part(j),other):HorizontalGap(other,Part(j)))==0;
            }
            if(!fit)continue;
            for(int j=0;j<length;j++)
            {
                int i=(start+j)*Width+x;
                grid[i]=Part(j);
                grades.Remove(i);approaches.Remove(i);spans.Add(i);
            }
        }

        // A single high corner above a sloping head is the upper
        // landing of that head. A second side frame, an open edge
        // or an authored socket invalidates that interpretation.
        for(int i=Width;i<grid.Length-Width;i++)
        {
            var p=grid[i];
            if(p.Asset is not {Side:true,StartsCourse:true} corner || grid[i-Width].Asset!=null ||
                spans.Contains(i) || map.HasAssignment(i%Width,i/Width) ||
                grid[i+Width].Asset is not {StartsCourse:true,Side:false} head ||
                owners[i+Width] is not { } cap || DiagonalCourse.Direction(new(cap.Family,cap.Id))!=corner.ShelfDirection ||
                map.HasAssignment(i%Width,i/Width+1))continue;
            int dx=corner.ShelfDirection;
            if(At(i%Width-dx,i/Width).Asset is not {Front:true} ||
                At(i%Width+dx,i/Width).Asset!=null)continue;
            float z=grid[i+Width].Mount+head.Maximum;
            if(z<=p.Mount+corner.Maximum)continue;
            grid[i]=p with {Infill=z-p.Z-corner.Maximum};
            spans.Add(i);
        }
    }
}
