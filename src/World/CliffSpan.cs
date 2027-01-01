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
    internal static bool Alternate(SpriteKey key)=>key is {Family:Turn,Id:346 or 396};
    internal const string Shoulder="courseShoulder";
    internal const string Base="courseFoot";
    internal static SpriteKey BaseKey(SpriteKey source)=>
        new(Base,source.Id+(source.Family=="outdoorsTileSheet2"?4096:0));
    internal const string Through="throughStone",Through2="throughStone2";
    internal const string LeftEnd="leftEnd",RightEnd="rightEnd";
    internal const string UpWest="westRiser",UpEast="eastRiser";
    // Long exposed walls have a measured rise. Their whole connected
    // upper rim uses the corresponding kit, including elbows and returns.
    internal const string Rim="spanRim";
    internal static SpriteKey RimKey(int length,int id)=>new(Rim,length*4096+id);
    // Two turns separated by a single course rise need two independent
    // landing slopes. The higher edge descends while the lower one rises.
    internal const string SaddleWest="westSaddle",SaddleEast="eastSaddle";
    internal const int SaddleStride=32;
    internal static int SaddleCount(int length)=>(int)(Math.Max(SpriteTile.Rise,Rise(length)-SpriteTile.Rise)/8);
    internal static bool SaddleModel(SpriteKey key)=>key.Family is SaddleWest or SaddleEast;
    internal static SpriteKey Saddle(int direction,int length,int remaining)=>
        new(direction<0?SaddleWest:SaddleEast,length*SaddleStride+(remaining>SaddleCount(length)?0:remaining));
    internal const string West="westCorner",East="eastCorner";
    internal const int Min=5,Max=12,Stride=16;
    internal const float Pitch=16;
    internal static float Foot=>SpriteTile.Rise-3*Pitch;
    internal static float Rise(int length)=>Pitch*(length-1)+Foot;
    // A return has the original face's sculpt. Its low socket depends
    // on the remaining run, independent of the total column length.
    internal static SpriteKey EndKey(int direction,SpriteKey source,int remaining)=>
        new(direction<0?LeftEnd:RightEnd,remaining*8192+(source.Family=="outdoorsTileSheet2"?4096:0)+source.Id);
    internal static SpriteKey EndSource(SpriteKey key)=>
        new((key.Id&4096)==0?"outdoorsTileSheet":"outdoorsTileSheet2",key.Id%4096);
    internal static int Remaining(SpriteKey key)=>key.Id/8192;
    internal static int EndRow(SpriteKey key)=>Remaining(key)==1?3:SpriteTile.Profile(EndSource(key)).Row==0?0:2;
    internal static bool End(SpriteKey key)=>key.Family is LeftEnd or RightEnd;
    internal static bool Rising(SpriteKey key)=>key.Family is UpWest or UpEast;
    internal const string WestGrade="westGrade",EastGrade="eastGrade";
    internal static bool Grade(SpriteKey key)=>key.Family is WestGrade or EastGrade;
    internal static SpriteKey Approach(int dir,int length,int row)=>
        new(dir<0?WestGrade:EastGrade,Stride*length+row);
    internal static bool Corner(SpriteKey key)=>Grade(key)||key.Family is West or East || Rising(key) || SaddleModel(key);
    internal static bool Middle(SpriteKey key)=>key.Family is Through or Through2;
    internal static bool Variant(SpriteKey key)=>Corner(key)||Middle(key)||End(key)||key.Family is Base or Shoulder;
    internal static SpriteKey Side(int direction,int length,int row)=>
        new(direction<0?West:East,length*Stride+row);

    // Last two rows of the kit connect the high shelf to a neighbouring
    // straight return one half-tread higher or lower. The foot stays put.
    internal static SpriteKey Link(int side,int length,int sign)=>Side(side,length,length+(sign>0?1:2));

    internal static SpriteKey? ThroughKey(SpriteKey key)
    {
        if(key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
           SpriteTile.Profile(key) is not (ReliefKind.Face,1 or 3) && key is not {Family:"outdoorsTileSheet",Id:520})return null;
        return new(key.Family=="outdoorsTileSheet"?Through:Through2,key.Id);
    }
}

internal sealed partial class SpriteLandscape
{
    // Select a complete, prebuilt model only when both incoming edges
    // agree, in the same coordinates as the published wall. No fitting.
    void SelectCourseTurns(TerrainSpriteMap map)
    {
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

    void ConnectSpans(TerrainSpriteMap map,TerrainSprite?[] owners,List<CrestRun> crests,int[] region)
    {
        static bool Shoulder(SpriteTile tile)
        {
            if(tile.Row!=0 || DiagonalCourse.Direction(tile.Key)==0)return false;
            var left=tile.Cell(0,0);var right=tile.Cell(15,0);
            return left.A!=right.B && Math.Min(left.A,right.B)==tile.Minimum &&
                tile.Cell(0,15).D==tile.Minimum && tile.Cell(15,15).C==tile.Minimum;
        }
        var runs=new Dictionary<(int Start,int End),List<int>>();
        var compact=new List<(int X,int Y,SpriteTile Tile,float Mount)>();
        for(int x=0;x<Width;x++)
        for(int y=0;y<Height;y++)
        {
            if(At(x,y).Asset is not {Kind:ReliefKind.Face,StartsCourse:true,Row:0} head ||
                !head.Side && !Straight(head) && !Shoulder(head) && DiagonalCourse.Direction(head.Key)==0)continue;
            int end=y+1;
            while(end<Height && At(x,end).Asset is {Kind:ReliefKind.Face,Row:>0,StartsCourse:false} body &&
                  body.ShelfDirection==head.ShelfDirection && !DoubleCourse.Variant(body.Key))
            {
                end++;
                if(head.Side && body.EndsCourse)break;
            }
            if(end-y is 3 or 4 && !head.Side && At(x,end-1).Asset is {EndsCourse:true,Side:false} foot)
            {
                Compact(x,y,end,head,foot);
                continue;
            }
            if(!head.Side && !Straight(head) && !Shoulder(head))continue;
            if(end-y is <CliffSpan.Min or >CliffSpan.Max || At(x,end-1).Asset is not {EndsCourse:true})continue;
            bool valid=true;
            for(int j=y;j<end;j++)
            {
                var tile=At(x,j).Asset!;
                if(owners[j*Width+x] is not { } owner || map.Assigned(owner) ||
                    tile.Key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
                    !head.Side && j>y && j<end-1 &&
                    (!Straight(tile) && !Embedded(tile,j) || tile.Row==3 && j!=end-2))
                {valid=false;break;}
            }
            // A tapered texture inside an uninterrupted row of stone
            // is infill. Keep the taper at the exposed end of a course.
            bool Embedded(SpriteTile tile,int j)=>tile.Row==2 && CliffSpan.ThroughKey(tile.Key)!=null &&
                At(x-1,j).Asset is {Front:true} && At(x+1,j).Asset is {Front:true};
            if(!valid)continue;
            if(!runs.TryGetValue((y,end),out var list))runs[(y,end)]=list=new();
            list.Add(x);
        }
        // Decide from the original sockets before changing any neighbours.
        foreach(var (x,y,tile,mount) in compact)Set(x,y,tile,mount);
        foreach(var ((start,end),columns) in runs)
        for(int i=0;i<columns.Count;)
        {
            int first=columns[i++],last=first;
            while(i<columns.Count && columns[i]==last+1)last=columns[i++];
            // One complete column can establish a run between larger
            // formations. Two feet without a matching run can instead
            // mark a second landing underneath the first.
            if(first==last && At(first,end-2).Asset!.EndsCourse)continue;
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
                    if(opening)Set(x,y,SpriteTile.Get(CliffSpan.EndKey(outside,tile.Key,end-y)),low);
                    else if(y==start && Shoulder(tile))
                        Set(x,y,SpriteTile.Get(new(CliffSpan.Shoulder,tile.Key.Id)),low+CliffSpan.Rise(length-1));
                    else if(side!=0)Set(x,y,SpriteTile.Get(CliffSpan.Side(side,length,y-start)),low);
                    else
                    {
                        if(y>start && y<end-1 && CliffSpan.ThroughKey(tile.Key) is {} through)
                            tile=SpriteTile.Get(through);
                        // A tapered foot at the end of an otherwise
                        // straight wall needs a straight socket. Moving
                        // the taper by its average height buries Back
                        // pixels and breaks both side contacts.
                        if(y==end-1 && (!Straight(tile) || tile.Top!=CliffSpan.Foot || tile.Bottom!=0))
                            tile=SpriteTile.Get(CliffSpan.BaseKey(tile.Key));
                        float top=CliffSpan.Rise(end-y);
                        Set(x,y,tile,low+top-tile.Top);
                    }
                }
                if(side!=0)
                {
                    var kind=side<0?ReliefKind.WestHigh:ReliefKind.EastHigh;
                    int stop=end;
                    while(stop<Height && At(x,stop).Asset is {Boundary:{Rear:false}} piece &&
                        piece.Kind==kind && map.Tracks.Return(x,stop)!=null && !map.HasAssignment(x,stop))stop++;
                    for(int y=end;y<stop;y++)
                        Set(x,y,SpriteTile.Get(CliffSpan.Side(side,length,length)),low);
                }
            }
        }

        // A passage stops above the path and has no foot of its own.
        // If both piers share the same bearings, seat the crown and
        // lintel on those rails. Leave the walkable opening independent.
        foreach(int left in spans.Where(i=>grid[i].Asset!.StartsCourse && i%Width+2<Width).ToArray())
        {
            int start=left+1,end=start;
            if(spans.Contains(start) || !spans.Contains(start+1) || grid[start].Asset is not {StartsCourse:true})continue;
            while(end<grid.Length && grid[end].Asset is {Front:true,Side:false,EndsCourse:false} body &&
                (end==start || !body.StartsCourse) && Straight(body) &&
                owners[end] is { } owner && !map.Assigned(owner) && !stairReturns.ContainsKey(end) &&
                Aligned(end))end+=Width;
            if(end==start || end>=grid.Length || grid[end].Asset!=null || !Aligned(end) ||
                owners[end-Width] is not {Layer:"Front" or "AlwaysFront"})continue;
            for(int j=start;j<end;j+=Width)
            {
                var pier=grid[j-1];var piece=grid[j].Asset!;
                Set(j%Width,j/Width,piece,pier.Mount+pier.Asset!.Top-piece.Top);
            }
        }
        bool Aligned(int j)
        {
            var a=grid[j-1];var b=grid[j+1];
            return spans.Contains(j-1) && spans.Contains(j+1) && a.Asset is {Front:true} west &&
                b.Asset is {Front:true} east && a.Mount+west.Top==b.Mount+east.Top &&
                a.Mount+west.Bottom==b.Mount+east.Bottom;
        }

        // A gap in an upper course can leave a short run of repeated
        // middles next to a complete column. Propagate only through
        // matching feet. Never carry a seat across an opening or stair.
        var queue=new Queue<int>(spans.Where(i=>grid[i].Asset is {EndsCourse:true,Side:false} && !CliffSpan.End(grid[i].Asset!.Key)).OrderBy(i=>i));
        while(queue.TryDequeue(out int foot))
        foreach(int dx in new[]{-1,1})
        {
            int x=foot%Width+dx,y=foot/Width,i=foot+dx;
            if((uint)x>=Width || spans.Contains(i) || grid[i].Asset is not {EndsCourse:true,Side:false} toe ||
                !Straight(toe) || toe.Top!=CliffSpan.Foot || toe.Bottom!=0)continue;
            int first=y;
            while(first>0 && spans.Contains((first-1)*Width+x-dx) &&
                At(x,first-1).Asset is {Kind:ReliefKind.Face,Role:TerrainRole.Wall,Row:1 or 2,Side:false} b &&
                !DoubleCourse.Variant(b.Key) && Straight(b) && !stairReturns.ContainsKey((first-1)*Width+x))first--;
            if(y-first<2 || At(x,first-1).Asset!=null || At(x,y+1).Asset!=null)continue;
            float mount=grid[foot].Mount;
            Set(x,y,toe,mount);
            for(int j=first;j<y;j++)
            {
                var body=At(x,j).Asset!;
                if(CliffSpan.ThroughKey(body.Key) is { } through)body=SpriteTile.Get(through);
                Set(x,j,body,mount+CliffSpan.Rise(y+1-j)-body.Top);
            }
            queue.Enqueue(i);
        }

        // Between two identical turns preserve the outside landing at each end.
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
                grid[j+Width].Asset?.Kind!=ReliefKind.Cap ||
                grid[top-Width].Asset is not {EndsCourse:true} ||
                (uint)(top%Width+step)>=Width ||
                Enumerable.Range(j/Width+1,(top-j)/Width-1).Any(y=>At(top%Width+step,y).Asset!=null))continue;
            float offset=grid[j].Mount-grid[top].Mount;
            if(offset!=0 && (offset!=SpriteTile.Rise || (top-j)/Width-1<CliffSpan.SaddleCount(length)))continue;
            for(int i=j+Width;i<top;i+=Width)
            {
                int row=(top-i)/Width-1;
                var body=offset!=0?CliffSpan.Saddle(-step,length,row+1):
                    row>=length?new SpriteKey(key.Family,key.Id+length):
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
                grid[i].Asset?.Barrier==true)Set(x,y,SpriteTile.Get(key),0);
        }
        LevelConnectedRims(crests,region,map);
        // A repeated terminal between two aligned side profiles is a
        // continuation, not another descent. Require both full-width
        // sockets and the same lower field. The native frame supplies
        // the colour even where the through shape supplies the body.
        for(int i=Width;i<grid.Length-Width;i++)
        {
            if(grid[i].Asset is not {EndsCourse:true,Side:true} toe || spans.Contains(i) ||
                stairReturns.ContainsKey(i) || map.HasAssignment(i%Width,i/Width))continue;
            int side=toe.ShelfDirection;
            var above=grid[i-Width];var below=grid[i+Width];
            var kind=side<0?ReliefKind.WestHigh:ReliefKind.EastHigh;
            if(above.Asset?.Kind!=kind || below.Asset?.Kind!=kind ||
                above.Mount!=below.Mount || above.Asset.Minimum!=0 || below.Asset.Minimum!=0 ||
                above.Asset.Boundary is not {Rear:false} || below.Asset.Boundary is not {Rear:false} ||
                map.HasAssignment(i%Width,i/Width-1) || map.HasAssignment(i%Width,i/Width+1))continue;
            var next=below.Asset;
            float delta=next.Maximum-above.Asset.Maximum;
            if(MathF.Abs(delta)==CliffSpan.Foot && above.Asset.Key.Family is CliffSpan.West or CliffSpan.East)
                next=SpriteTile.Get(CliffSpan.Link(side,above.Asset.Key.Id/CliffSpan.Stride,Math.Sign(delta)));
            else if(delta!=0)continue;
            var placement=below with {Asset=next};
            if(VerticalGap(above,placement)==0 && VerticalGap(placement,below)==0)
                Set(i%Width,i/Width,next,below.Mount);
        }
        MountPrecedingCourses();

        // A cutout can recess the crest by one tile while the foot stays
        // continuous. Repeated middle artwork still consumes one full pitch
        // per frame. A free-standing short face lacks that evidence.
        void Compact(int x,int start,int end,SpriteTile head,SpriteTile foot)
        {
            bool shortFace=end-start==3;
            int dir=DiagonalCourse.Direction(head.Key);
            bool turn=!shortFace && dir!=0 && At(x+dir,start).Asset==null &&
                At(x+dir,start+1).Asset is {StartsCourse:true,Side:false} next &&
                (Straight(next) && At(x+dir,end-1).Asset is {EndsCourse:true} ||
                 DiagonalCourse.Direction(next.Key)==dir && At(x+dir,end).Asset is {EndsCourse:true});
            if(!turn && (!Straight(head) || head.Top-head.Bottom!=CliffSpan.Pitch))return;
            bool plain=Straight(foot) && foot.Top==CliffSpan.Foot;
            if(foot.Bottom!=0 || !plain && !turn && !shortFace)return;
            bool broken=false;
            for(int y=start;y<end;y++)
            {
                var tile=At(x,y).Asset!;
                if(tile.Key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2") ||
                    map.HasAssignment(x,y) || stairReturns.ContainsKey(y*Width+x) ||
                    y>start && y<end-1 && (tile.Role!=TerrainRole.Wall ||
                        !Straight(tile) && CliffSpan.ThroughKey(tile.Key)==null))return;
                if(y>start && VerticalGap(At(x,y-1),At(x,y))!=0)broken=true;
            }
            if(!broken || shortFace && !Recess(-1) && !Recess(1))return;
            int z=At(x,end-1).Z;
            for(int y=start;y<end;y++)
            {
                var tile=At(x,y).Asset!;
                if(y==end-1 && !plain)tile=SpriteTile.Get(CliffSpan.BaseKey(tile.Key));
                else if(y==start && turn)tile=SpriteTile.Get(new(CliffSpan.Shoulder,tile.Key.Id));
                else if(y>start && y<end-1 && !Straight(tile) && CliffSpan.ThroughKey(tile.Key) is {} key)
                    tile=SpriteTile.Get(key);
                float high=turn && y==start?tile.Maximum:tile.Top;
                compact.Add((x,y,tile,z+CliffSpan.Rise(end-y)-high));
            }

            bool Recess(int step)
            {
                for(int u=x+step;(uint)u<Width;u+=step)
                {
                    if(At(u,end-1).Asset is not {EndsCourse:true})return false;
                    if(At(u,start-1).Asset is {StartsCourse:true} cap)
                        return At(u,start).Asset is {Role:TerrainRole.Wall} &&
                            DiagonalCourse.Direction(cap.Key)==-step && !map.HasAssignment(u,start-1);
                    if(At(u,start).Asset is not {StartsCourse:true})return false;
                }
                return false;
            }
        }

        static bool Straight(SpriteTile body)
        {
            var a=body.Cell(0,0);var b=body.Cell(15,0);
            var c=body.Cell(0,15);var d=body.Cell(15,15);
            return a.A==b.B && c.D==d.C && a.A==body.Top && c.D==body.Bottom;
        }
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
