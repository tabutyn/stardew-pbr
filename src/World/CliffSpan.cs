namespace StardewPBR;

// An elongated course has one crest and one foot. The texture can repeat
// intermediate rows, even the last row of a different course. Select a
// through-stone with the original relief and two full-height edge ports.
// No instance can change a vertex of one of these profiles.
internal static class CliffSpan
{
    // The native sheet reuses a lower diagonal in straight courses and
    // a straight foot at the inside of two meeting diagonals.
    internal const string Turn="courseTurn";
    internal static bool Alternate(SpriteKey key)=>key is {Family:Turn,Id:346 or 396 or 440 or 465};
    internal const string Through="throughStone",Through2="throughStone2";
    internal const string GoEast="turnEast",GoWest="turnWest";
    internal static bool Bend(SpriteKey key)=>key.Family is GoEast or GoWest;
    internal const int MaxStep=2,CapRow=8;
    internal static SpriteKey TurnStart(int dx,int step,int row)=>
        new(dx>0?GoEast:GoWest,step*Stride+CapRow+row);
    // Rows count up from the foot. Above the last clipped row the
    // same upright body repeats at one pitch per stamp.
    internal static SpriteKey TurnBody(int dx,int step,int row)=>
        new(dx>0?GoEast:GoWest,step*Stride+Math.Min(row,step+1));
    internal const string LeftEnd="leftEnd",RightEnd="rightEnd";
    internal const string UpWest="westRiser",UpEast="eastRiser";
    internal const string West="westCorner",East="eastCorner";
    internal const int Min=5,Max=12,Stride=16;
    internal const float Pitch=16;
    internal static float Foot=>SpriteTile.Rise-3*Pitch;
    internal static float Rise(int length)=>Pitch*(length-1)+Foot;
    internal static bool End(SpriteKey key)=>key.Family is LeftEnd or RightEnd;
    internal static bool Rising(SpriteKey key)=>key.Family is UpWest or UpEast;
    internal static bool Corner(SpriteKey key)=>key.Family is West or East || Rising(key);
    internal static bool Middle(SpriteKey key)=>key.Family is Through or Through2;
    internal static bool Variant(SpriteKey key)=>Corner(key)||Middle(key)||End(key)||Bend(key);
    internal static SpriteKey Side(int direction,int length,int row)=>
        new(direction<0?West:East,length*Stride+row);

    internal static SpriteKey? ThroughKey(SpriteKey key)
    {
        if(key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2"))return null;
        bool corner=key is {Family:"outdoorsTileSheet",Id:291 or 294 or 342 or 346 or 367 or 368 or 418 or
            440 or 441 or 444 or 464 or 465 or 466 or 514 or 520};
        if(!corner && SpriteTile.Profile(key) is not (ReliefKind.Face,1 or 3))return null;
        return new(key.Family=="outdoorsTileSheet"?Through:Through2,key.Id);
    }
}

internal sealed partial class SpriteLandscape
{
    // Repeated rows stack upward from a level toe. Above an opening
    // the last wall stone has no toe. Its two jambs must then agree on
    // the entire column. Do not infer a missing stone in the doorway.
    void StackFaces(TerrainSpriteMap map)
    {
        var column=new List<Placement>(CliffSpan.Max);
        for(int end=Width;end<grid.Length;end++)
        {
            if(grid[end].Asset is not {Kind:ReliefKind.Face,Side:false} last || !CanSeat(map,end))continue;
            int x=end%Width;
            bool opening=!last.EndsCourse;
            if(opening)
            {
                int y=end/Width;
                if(y+1>=Height || At(x,y+1).Asset!=null || At(x-1,y+1).Asset?.Front!=true ||
                    At(x+1,y+1).Asset?.Front!=true || grid[end-1].Asset==null)continue;
            }
            else if(last.Top!=CliffSpan.Foot || last.Bottom!=0 || !Straight(last))continue;
            int first=opening?end:end-Width;
            float contact=opening?grid[end-1].Mount+grid[end-1].Cell(15,15).C:grid[end].Mount+last.Top;
            column.Clear();
            for(int i=first;i>=0;i-=Width)
            {
                var here=grid[i];
                if(here.Asset is not {Kind:ReliefKind.Face,Side:false} tile ||
                    tile.EndsCourse || !CanSeat(map,i))break;
                if(!Straight(tile) || tile.Top-tile.Bottom!=CliffSpan.Pitch)
                {
                    if(tile.Key is not {Family:"outdoorsTileSheet",Id:489 or 520} ||
                        CliffSpan.ThroughKey(tile.Key) is not { } through ||
                        At(x-1,i/Width).Asset?.Front!=true || At(x+1,i/Width).Asset?.Front!=true)break;
                    tile=SpriteTile.Get(through);
                }
                var p=here with {Asset=tile,Infill=contact-tile.Bottom-here.Z};
                if(opening && (grid[i-1].Asset==null || grid[i+1].Asset==null ||
                    HorizontalGap(grid[i-1],p)>0 || HorizontalGap(p,grid[i+1])>0))break;
                // A short course cannot pull an existing crest downhill.
                if(!opening && p.Mount<here.Mount && tile==here.Asset)break;
                if(i<end && VerticalGap(p,column.Count==0?grid[end]:column[^1])>0)break;
                column.Add(p);
                contact=p.Mount+tile.Top;
                if(tile.StartsCourse)break;
            }
            if(opening && (column.Count==0 || !column[^1].Asset!.StartsCourse))continue;
            for(int j=0;j<column.Count;j++)grid[first-j*Width]=column[j];
            if(!opening || column.Count+2<CliffSpan.Min)continue;
            // Grade the three connected crests only. The floor under
            // the suspended section stays at the opening's own level.
            int head=first-(column.Count-1)*Width;
            for(int j=head-1;j<=head+1;j++)
                if(grid[j].Asset!.StartsCourse && CanSeat(map,j))spans.Add(j);
        }
    }

    // A single painted side can separate two parallel front runs that
    // begin and end on different rows. Follow BOTH exterior rails. The
    // lower part of the second run sometimes uses a corner frame, even
    // though that frame is now internal to the continuous wall.
    void JoinOffsetFronts(TerrainSpriteMap map)
    {
        var bodies=new Placement[CliffSpan.Max];
        var far=new Placement[CliffSpan.Max];
        for(int start=0;start<grid.Length;start++)
        {
            if(grid[start].Asset is not {Side:true,StartsCourse:true} turn || !CanSeat(map,start))continue;
            int dx=turn.ShelfDirection,x=start%Width,y=start/Width;
            if(At(x-dx,y).Asset?.StartsCourse!=true || (uint)(x+dx)>=Width)continue;
            int step=0;
            while(step<=CliffSpan.MaxStep && At(x+dx,y+step).Asset==null)step++;
            if(step==0 || step>CliffSpan.MaxStep || At(x+dx,y+step).Asset?.StartsCourse!=true)continue;
            int end=start;
            while(end+Width<grid.Length && end-start<Width*CliffSpan.Max && !grid[end].Asset!.EndsCourse &&
                grid[end+Width].Asset is {Front:true})end+=Width;
            int length=(end-start)/Width+1;
            if(length<CliffSpan.Min || length>CliffSpan.Max || !grid[end].Asset!.EndsCourse ||
                At(x-dx,y+length-1).Asset?.EndsCourse!=true || At(x+dx,y+length+step-1).Asset?.EndsCourse!=true)continue;
            float low=grid[end-dx].Mount+grid[end-dx].Asset!.Bottom;
            float high=low+CliffSpan.Rise(length);
            bool Fits(Placement a,Placement b)=>dx>0?HorizontalGap(a,b)==0:HorizontalGap(b,a)==0;
            int r=0;
            for(;r<length;r++)
            {
                int i=start+r*Width,j=i+step*Width+dx;
                var a=grid[i-dx];var b=grid[j];
                if(a.Asset?.Front!=true || b.Asset?.Front!=true || !CanSeat(map,i) ||
                    map.HasAssignment(x-dx,y+r) || map.HasAssignment(x+dx,y+step+r))break;
                int row=length-1-r;
                var key=r<step?CliffSpan.TurnStart(dx,step,r):CliffSpan.TurnBody(dx,step,row+step);
                var p=new Placement(SpriteTile.Get(key),0){Infill=r<step?high:low+Math.Max(0,row-1)*CliffSpan.Pitch};
                if(!Fits(a,p) || r>0 && VerticalGap(bodies[r-1],p)!=0)break;
                bodies[r]=p;
                if(!Straight(b.Asset))
                {
                    if(!CanSeat(map,j) || At(x+2*dx,y+step+r).Asset?.Front!=true)break;
                    var tile=SpriteTile.Get(CliffSpan.TurnBody(dx,0,row));
                    b=new(tile,0){Infill=low+CliffSpan.Rise(row+1)-tile.Top};
                    if(!Fits(b,grid[j+dx]))break;
                }
                if(r>0 && VerticalGap(far[r-1],b)!=0 || b.Mount+b.Asset!.Top!=low+CliffSpan.Rise(row+1))break;
                far[r]=b;
                if(r>=step && !Fits(p,far[r-step]))break;
            }
            if(r!=length)continue;
            for(int k=0;k<length;k++)
            {
                int i=start+k*Width,j=i+step*Width+dx;
                grid[i]=bodies[k];grid[j]=far[k];
                spans.Add(i);spans.Add(j);
            }
        }
    }

    bool CanSeat(TerrainSpriteMap map,int i)=>grid[i].Asset is {Key.Family:"outdoorsTileSheet" or "outdoorsTileSheet2"} tile &&
        tile==SpriteTile.Get(tile.Key) && !map.HasAssignment(i%Width,i/Width) &&
        !spans.Contains(i) && !stairReturns.ContainsKey(i) && !stairSides.Contains(i) &&
        map.Tracks.Return(i%Width,i/Width)==null;

    static bool Straight(SpriteTile body)
    {
        var a=body.Cell(0,0);var b=body.Cell(15,0);
        var c=body.Cell(0,15);var d=body.Cell(15,15);
        return a.A==b.B && c.D==d.C && a.A==body.Top && c.D==body.Bottom;
    }

    // Select a complete, prebuilt model only when both incoming edges
    // agree, in the same coordinates as the published wall. No fitting.
    void SelectCourseTurns(TerrainSpriteMap map)
    {
        // The short crest above a plain face and the two-part crest
        // above a diagonal use the same paint. Select both bodies as a
        // unit, preserving independent edits to either half.
        for(int i=0;i<grid.Length-Width;i++)
        {
            var cap=grid[i];var lip=grid[i+Width];
            if(cap.Asset?.Key!=new SpriteKey("outdoorsTileSheet",440) ||
                lip.Asset?.Key!=new SpriteKey("outdoorsTileSheet",465) ||
                cap.Mount!=lip.Mount || !CanSeat(map,i) || !CanSeat(map,i+Width))continue;
            var upper=cap with {Asset=SpriteTile.Get(new(CliffSpan.Turn,440))};
            var lower=lip with {Asset=SpriteTile.Get(new(CliffSpan.Turn,465))};
            int x=i%Width;
            bool Accept(int j,Placement proposed)
            {
                if(x>0 && grid[j-1].Asset!=null &&
                    HorizontalGap(grid[j-1],proposed)>HorizontalGap(grid[j-1],grid[j]))return false;
                if(x+1<Width && grid[j+1].Asset!=null &&
                    HorizontalGap(proposed,grid[j+1])>HorizontalGap(grid[j],grid[j+1]))return false;
                return true;
            }
            if(Accept(i,upper) && Accept(i+Width,lower))
                (grid[i],grid[i+Width])=(upper,lower);
        }
        for(int i=Width;i<grid.Length;i++)
        {
            var here=grid[i];
            if(i%Width==0 || here.Asset is not {Key:{Family:"outdoorsTileSheet",Id:346 or 396}} source ||
                source!=SpriteTile.Get(source.Key) || map.HasAssignment(i%Width,i/Width))continue;
            var north=grid[i-Width];var west=grid[i-1];
            if(north.Asset==null || west.Asset==null)continue;
            var candidate=SpriteTile.Get(new(CliffSpan.Turn,source.Key.Id));
            bool Fits(SpriteTile tile)
            {
                for(int j=0;j<16;j++)
                {
                    var n=north.Cell(j,15);var w=west.Cell(15,j);
                    var top=tile.Cell(j,0);var left=tile.Cell(0,j);
                    if(n.D+north.Mount!=top.A+here.Mount || n.C+north.Mount!=top.B+here.Mount ||
                       w.B+west.Mount!=left.A+here.Mount || w.C+west.Mount!=left.D+here.Mount)return false;
                }
                return true;
            }
            if(!Fits(source) && Fits(candidate))grid[i]=here with {Asset=candidate};
        }
    }

    // Rigid wall columns sharing both ends have one lower datum. The order
    // of native middle frames is decorative, not a series of new landings.
    readonly HashSet<int> spans=new();
    internal bool Spans(int x,int y)=>(uint)x<Width && (uint)y<Height && spans.Contains(y*Width+x);

    void ConnectSpans(TerrainSpriteMap map,TerrainSprite?[] owners)
    {
        var runs=new Dictionary<(int Start,int End),List<int>>();
        for(int x=0;x<Width;x++)
        for(int y=0;y<Height;y++)
        {
            if(At(x,y).Asset is not {Kind:ReliefKind.Face,StartsCourse:true,Row:0} head ||
                !head.Side && !Straight(head))continue;
            int end=y+1;
            while(end<Height && At(x,end).Asset is {Kind:ReliefKind.Face,Row:>0,StartsCourse:false} body &&
                  body.ShelfDirection==head.ShelfDirection && !DoubleCourse.Variant(body.Key))end++;
            if(end-y is <CliffSpan.Min or >CliffSpan.Max || At(x,end-1).Asset is not {EndsCourse:true})continue;
            bool valid=true;
            for(int j=y;j<end;j++)
            {
                var tile=At(x,j).Asset!;
                if(owners[j*Width+x] is not { } owner || map.Assigned(owner) || tile!=SpriteTile.Get(tile.Key) ||
                    !head.Side && j<end-1 && (!Straight(tile) && !Embedded(tile,j) || tile.Row==3 && j!=end-2))
                {valid=false;break;}
            }
            // A tapered texture inside an uninterrupted row of stone
            // is infill. Keep the taper at the exposed end of a course.
            bool Embedded(SpriteTile tile,int j)=>tile.Key is {Family:"outdoorsTileSheet",Id:520} &&
                At(x-1,j).Asset is {Front:true} && At(x+1,j).Asset is {Front:true};
            if(!valid)continue;
            if(!runs.TryGetValue((y,end),out var list))runs[(y,end)]=list=new();
            list.Add(x);
        }
        foreach(var ((start,end),columns) in runs)
        for(int i=0;i<columns.Count;)
        {
            int first=columns[i++],last=first;
            while(i<columns.Count && columns[i]==last+1)last=columns[i++];
            if(last==first)continue;
            int length=end-start;
            var anchors=new List<int>();
            bool bed=false;
            for(int x=first;x<=last;x++)
            {
                bed|=map.Tracks.Return(x,start)!=null;
                if(At(x,start).Asset!.Side)continue;
                anchors.Add(At(x,end-1).Z);
            }
            if(anchors.Count==0)continue;
            anchors.Sort();
            int low=bed?0:anchors[anchors.Count/2];
            for(int x=first;x<=last;x++)
            {
                int side=At(x,start).Asset!.ShelfDirection;
                if(side!=0 && (side<0?x!=first:x!=last))continue;
                // At the exposed end of an elevated run, the outer port
                // returns to the lower bed. A continuing face never turns.
                int outside=x==last?1:-1;
                bool opening=side==0 && (x==first || x==last) &&
                    map.Tracks.Runs.Any(r=>r.Row>=start && r.Row+1<end && r.Contains(x+outside,r.Row)) &&
                    Enumerable.Range(start,length).All(y=>At(x+outside,y).Asset==null);
                for(int y=start;y<end;y++)
                {
                    var tile=At(x,y).Asset!;
                    if(opening)Set(x,y,SpriteTile.Get(new(outside<0?CliffSpan.LeftEnd:CliffSpan.RightEnd,
                        length*CliffSpan.Stride+y-start)),low);
                    else if(side!=0)Set(x,y,SpriteTile.Get(CliffSpan.Side(side,length,y-start)),low);
                    else
                    {
                        if(y>start && y<end-1 && CliffSpan.ThroughKey(tile.Key) is {} through)
                            tile=SpriteTile.Get(through);
                        float top=CliffSpan.Rise(end-y);
                        Set(x,y,tile,low+top-tile.Top);
                    }
                }
                if(side!=0)
                {
                    var kind=side<0?ReliefKind.WestHigh:ReliefKind.EastHigh;
                    for(int y=end;y<Height && At(x,y).Asset?.Kind==kind && map.Tracks.Return(x,y)!=null;y++)
                        Set(x,y,SpriteTile.Get(CliffSpan.Side(side,length,length)),low);
                }
            }
        }

        // Follow a confirmed run by its toe, even where the crest stops
        // on a different row. Staggered toes turn the face in plan.
        // The two outside rails and all vertical ports have to match
        // before the new column can become a support for its neighbour.
        var queue=new Queue<(int Foot,bool Tall)>();
        for(int i=Width;i<grid.Length;i++)
        {
            if(grid[i].Asset is not {EndsCourse:true,Side:false} t || CliffSpan.End(t.Key))continue;
            bool tall=i>=2*Width && grid[i-2*Width].Asset is { } m && DoubleCourse.Variant(m.Key);
            if(spans.Contains(i) || tall)queue.Enqueue((i,tall));
        }
        var proposed=new Placement[CliffSpan.Max];
        while(queue.TryDequeue(out var seed))
        foreach(int dx in new[]{-1,1})
        {
            int x=seed.Foot%Width+dx;
            if((uint)x>=Width)continue;
            int i=seed.Foot+dx,step=0;
            if(!seed.Tall)
                while(step<CliffSpan.MaxStep && i+Width<grid.Length &&
                    grid[i].Asset is {Front:true,Side:false} body && grid[i+Width].Asset is {Front:true} below &&
                    (!body.EndsCourse || below.EndsCourse))
                {i+=Width;step++;}
            if(!CanSeat(map,i) || grid[i].Asset is not {EndsCourse:true,Side:false} toe ||
                At(x,i/Width+1).Asset!=null)continue;
            bool flatToe=Straight(toe) && toe.Top==CliffSpan.Foot && toe.Bottom==0;
            int first=i;
            while(first>=Width && (i-first)/Width+1<CliffSpan.Max && CanSeat(map,first-Width) &&
                grid[first-Width].Asset is {Front:true} piece &&
                (!piece.EndsCourse || first==i) && (!piece.Side || piece.Row==0))first-=Width;
            int count=(i-first)/Width+1;
            if(count<3 || At(x,first/Width-1).Asset!=null ||
                seed.Tall && count>DoubleCourse.Rows)continue;
            bool cropped=!grid[first].Asset!.StartsCourse;
            if(cropped && (step!=0 || !flatToe || seed.Tall) || !cropped && count<CliffSpan.Min)continue;
            float low=grid[seed.Foot].Mount;
            if(!cropped && grid[i].Mount!=low)continue;
            int row=0;
            for(;row<count;row++)
            {
                int j=i-row*Width;
                var tile=grid[j].Asset!;
                float z=low;
                if(step!=0 || row==0 && !flatToe)
                {
                    tile=SpriteTile.Get(CliffSpan.TurnBody(dx,step,row));
                    z+=Math.Max(0,row-step-1)*CliffSpan.Pitch;
                }
                else if(row>0)
                {
                    if(seed.Tall && row is >=2 and <=5)
                    {
                        if(DoubleCourse.Infill(tile.Key) is not { } middle)break;
                        tile=SpriteTile.Get(middle);
                    }
                    else if(!Straight(tile) || tile.Top-tile.Bottom!=CliffSpan.Pitch)
                    {
                        if(CliffSpan.ThroughKey(tile.Key) is not { } body)break;
                        tile=SpriteTile.Get(body);
                    }
                    var lower=proposed[row-1];
                    z=lower.Mount+lower.Asset!.Top-tile.Bottom;
                }
                var p=new Placement(tile,0){Infill=z};
                if(row>0 && VerticalGap(p,proposed[row-1])>0)break;
                if(row>=step)
                {
                    var side=grid[j-dx];
                    if(side.Asset==null || (dx>0?HorizontalGap(side,p):HorizontalGap(p,side))>0)break;
                }
                proposed[row]=p;
            }
            if(row!=count)continue;
            for(int r=0;r<count;r++)Set(x,i/Width-r,proposed[r].Asset!,proposed[r].Mount);
            queue.Enqueue((i,seed.Tall));
        }
        // Between two identical turns the outside edge stays high.
        // Join the exposed foot of the first to the next crest. Require a
        // continuous return (cap, upright pieces, toe) on one side only.
        foreach(int top in spans.OrderBy(i=>i).ToArray())
        {
            var key=grid[top].Asset!.Key;
            if(key.Family is not (CliffSpan.West or CliffSpan.East) || key.Id%CliffSpan.Stride!=0)continue;
            int length=key.Id/CliffSpan.Stride,step=key.Family==CliffSpan.West?1:-1;
            int j=top-Width;
            while(j>=0 && !spans.Contains(j) && grid[j].Asset is {Front:true} &&
                !stairReturns.ContainsKey(j) && owners[j] is { } native && !map.Assigned(native))j-=Width;
            if(j<0 || (top-j)/Width<=length || !spans.Contains(j) ||
                grid[j].Asset!.Key!=new SpriteKey(key.Family,key.Id+length-1) ||
                grid[j].Mount!=grid[top].Mount || grid[j+Width].Asset?.Kind!=ReliefKind.Cap ||
                grid[top-Width].Asset is not {EndsCourse:true} ||
                (uint)(top%Width+step)>=Width ||
                Enumerable.Range(j/Width+1,(top-j)/Width-1).Any(y=>At(top%Width+step,y).Asset!=null))continue;
            for(int i=j+Width;i<top;i+=Width)
            {
                int row=(top-i)/Width-1;
                var body=row>=length?new SpriteKey(key.Family,key.Id+length):
                    new SpriteKey(step>0?CliffSpan.UpWest:CliffSpan.UpEast,key.Id+row);
                Set(i%Width,i/Width,SpriteTile.Get(body),grid[top].Mount);
            }
        }
        // A lone turn at a track end also has a rigid profile. Select it
        // here so that alpha, rendering and diagnostics see one placement.
        foreach(var ((x,y),key) in map.Tracks.Returns)
        {
            int i=y*Width+x;
            if(!spans.Contains(i) && owners[i] is { } s && !map.Assigned(s) &&
                grid[i].Asset?.Barrier==true)grid[i]=new(SpriteTile.Get(key),0);
        }
        StackFaces(map);
        JoinOffsetFronts(map);
        GradeSpanLandings(map);

        void Set(int x,int y,SpriteTile asset,float mount)
        {
            int i=y*Width+x;
            int level=(int)MathF.Floor(mount/SpriteTile.Rise);
            grid[i]=new(asset,level){Infill=mount-level*SpriteTile.Rise};
            spans.Add(i);
            grades.Remove(i);approaches.Remove(i);
        }
    }
}
