namespace StardewPBR;

// In a stepped diagonal the next column begins one row further down.
// A corner, through stone and split toe share one vertical plane in 3D.
// The two directions retain their own source art and relief.
internal static class DiagonalCourse
{
    internal const string Cap="diagonalCap",Stone="diagonalStone",Toe="diagonalToe",Sill="diagonalSill";
    const int Sheet=4096,Reverse=2*Sheet;
    internal static bool Model(SpriteKey key)=>key.Family is Cap or Stone or Toe or Sill;
    internal static SpriteKey Part(string family,SpriteKey key,int direction)=>new(family,
        key.Id+(key.Family=="outdoorsTileSheet2"?Sheet:0)+(direction<0?Reverse:0));
    internal static bool Mirrored(SpriteKey key)=>key.Id>=Reverse;
    internal static SpriteKey Original(SpriteKey key)=>new(key.Id%Reverse<Sheet?"outdoorsTileSheet":"outdoorsTileSheet2",key.Id%Sheet);
    internal static int Direction(SpriteKey key)=>key.Family!="outdoorsTileSheet"?0:key.Id switch {
        747 or 440 or 299 or 470 or 496=>1,
        425 or 296 or 342=>-1,
        _=>0
    };
}

internal sealed partial class SpriteLandscape
{
    readonly record struct ColumnRun(int Start,int Height,int? Landing,int Direction,bool Cap);
    void ConnectDiagonals(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        // A lintel can interrupt part of a course. Only a complete column
        // from the same connected rim can set the elevation above it.
        var runs=new Dictionary<int,ColumnRun>();
        for(int start=0;start<grid.Length;start++)
        {
            if(owners[start] is not { } cap || grid[start].Asset==null ||
                start>=Width && grid[start-Width].Asset!=null)continue;
            int direction=DiagonalCourse.Direction(new(cap.Family,cap.Id));
            if(direction==0)continue;
            int rows=0;
            int? landing=null;
            for(int j=start;j<grid.Length && rows<CliffSpan.Max;j+=Width)
            {
                if(owners[j] is not { } s || map.Assigned(s) || stairReturns.ContainsKey(j) ||
                    map.Tracks.Return(j%Width,j/Width)!=null || s.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
                    grid[j].Asset is not {Front:true,Side:false} piece ||
                    SpriteTile.Profile(new(s.Family,s.Id)).Kind is not (ReliefKind.Face or ReliefKind.Cap) ||
                    rows>0 && s.Family=="outdoorsTileSheet" && s.Id is 425 or 747)break;
                rows++;
                if(!piece.EndsCourse)continue;
                if(rows>=CliffSpan.Min && At(j%Width,j/Width+1).Asset==null)
                    landing=At(j%Width,j/Width+1).Z;
                else rows=0;
                break;
            }
            if(rows>0)runs.Add(start,new(start,rows,landing,direction,cap.Id is 425 or 747));
        }
        foreach(var head in runs.Values)
        {
            int dir=head.Direction,stride=Width+dir;
            int x=head.Start%Width;
            if((uint)(x-dir)<Width && runs.TryGetValue(head.Start-stride,out var prev) && prev.Direction==dir)continue;
            var chain=new List<ColumnRun>();
            while((uint)(x+chain.Count*dir)<Width && runs.TryGetValue(head.Start+chain.Count*stride,out var part)
                && part.Direction==dir)chain.Add(part);
            if(chain.Count<2 || !chain.Any(c=>c.Cap))continue;
            var measured=chain.Where(c=>c.Landing!=null).ToArray();
            if(measured.Length==0 || measured.Length==1 && chain.Count(c=>c.Cap)<3)continue;
            int rows=measured.Min(c=>c.Height),foot=measured[0].Landing!.Value;
            if(measured.Any(c=>c.Height>rows+1 || c.Landing!=foot))continue;

            // A previously seated straight course owns its shared
            // vertical edge. At an intersecting corner it contributes
            // the crest datum but keeps the full-height through stones.
            int rise=(rows-1)*16;
            bool Seated(ColumnRun c)=>spans.Contains(c.Start+(c.Height-1)*Width);
            var anchors=measured.Where(Seated).Select(c=>grid[c.Start].Mount+
                grid[c.Start].Asset!.Maximum).Distinct().ToArray();
            if(anchors.Length>1)continue;
            if(anchors.Length==1)
            {
                if(measured.Any(c=>!Seated(c)))continue;
                rise=(int)MathF.Round(anchors[0]-foot);
            }
            foreach(var column in chain.Where(c=>!Seated(c)))
            for(int v=0;v<column.Height;v++)
            {
                if(v>=rows && column.Landing==null)break;
                int i=column.Start+v*Width;
                var s=owners[i]!.Value;
                string family=v==0?DiagonalCourse.Cap:v==rows-1?DiagonalCourse.Toe:
                    v==rows?DiagonalCourse.Sill:DiagonalCourse.Stone;
                var part=SpriteTile.Get(DiagonalCourse.Part(family,new(s.Family,s.Id),dir));
                int mount=foot+Math.Max(0,rise-v*16);
                grid[i]=new(part,0){Seat=mount,Connected=true};
                grades.Remove(i);approaches.Remove(i);spans.Add(i);
            }
        }
    }
}
