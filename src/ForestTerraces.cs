using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class CliffRegions
{
    // Landing marks close the shelf across the stairwell. A Base redrawn
    // up to the middle of a long side Crest can stop a few pixels short.
    // Extend its free end only across that last gap, in the solve only.
    internal static IEnumerable<(Vector2,Vector2)> ForestSeams(CliffNetwork net)
    {
        var lines=net.Drawing.Stencils;
        foreach(var s in net.Drawing.Stairs)
        {
            var mark=s.Latch(lines);
            yield return (mark.A,mark.B);
        }
        foreach(var line in lines)
        {
            if(line.Line!=CliffLine.Toe || line.A==line.B)continue;
            for(int tip=0;tip<2;tip++)
            {
                var p=tip==0?line.A:line.B;
                if(!net.IsTip(p))continue;
                var direction=Vector2.Normalize(2*p-line.A-line.B);
                float best=ElevationEdits.Cell+1;
                Vector2 target=p;
                foreach(var other in lines)
                {
                    if(other.Line==CliffLine.Toe || other.A==other.B)continue;
                    var side=other.B-other.A;
                    var q=other.A+side*Math.Clamp(Vector2.Dot(p-other.A,side)/side.LengthSquared(),0,1);
                    float distance=Vector2.Distance(p,q);
                    if(distance>=best || Vector2.Dot(q-p,direction)<.7f*distance)continue;
                    best=distance;
                    target=new(Round(q.X),Round(q.Y));
                }
                if(target!=p)yield return (p,target);
            }
        }

        // The original seasonal surveys end at the last exposed stone.
        // Continue through the tree cover only while those exact native
        // ends are still free. A traced perimeter replaces the inference.
        if(net.IsTip(new(224,460)) && !lines.Any(s=>s.AX==0 && s.AY<480))
        {
            yield return (new(224,460),new(144,384));
            yield return (new(144,384),new(64,160));
            yield return (new(64,160),new(0,128));
            yield return (new(0,489),new(30,489));
        }
        if(net.IsTip(new(238,880)) && net.IsTip(new(78,704)) && !lines.Any(s=>s.AX==0 && s.AY is >540 and <880))
        {
            yield return (new(238,880),new(156,800));
            yield return (new(156,800),new(156,656));
            yield return (new(156,656),new(0,608));
            yield return (new(78,704),new(0,688));
        }
        if(net.IsTip(new(1535,960)))
        {
            yield return (new(1535,960),new(1728,800));
            yield return (new(1728,800),new(ForestLines.Size,800));
        }
        if(net.IsTip(new(1681,976)))
        {
            yield return (new(1681,976),new(1800,880));
            yield return (new(1800,880),new(ForestLines.Size,880));
        }
    }

    // The outside corners can be a few pixels wider than either
    // landing. A closed flight owns the whole strip between its sides.
    // Without a closed boundary, stay inside the two marks.
    internal IEnumerable<(int Row,int Left,int Right)> Treads(StairGuide a,StairGuide b)
    {
        int first=Math.Min(a.AY,a.BY),end=Math.Max(b.AY,b.BY);
        int width=Math.Max(a.BX-a.AX,b.BX-b.AX);
        var root=At((a.AX+a.BX+b.AX+b.BX)/4,(first+end)/2);
        bool enclosed=root!=null && root!=field && root.Area<=2*width*(end-first);
        for(int row=Math.Max(0,first);row<Math.Min(rows.Length,end);row++)
        {
            if(enclosed)
            {
                foreach(var run in rows[row])
                    if(run.Root==root)yield return (row,run.Left,run.Right);
            }
            else
            {
                float t=Math.Clamp((row+.5f-first)/(end-first),0,1);
                yield return (row,(int)Round(a.AX+t*(b.AX-a.AX)),(int)Round(a.BX+t*(b.BX-a.BX)));
            }
        }
    }

    readonly HashSet<CliffBand> crossings=new();
    internal bool SpansWater(CliffBand band)=>crossings.Contains(band);

    // Landmarks identify connected floors, never rectangular paint masks.
    // In particular the river goes THROUGH the two southern walls. Both
    // arcs can share a single perimeter with the taller walls either side.
    internal List<(CliffBand Band,(int Top,int Foot)[] Span)> ForestCourses(CliffNetwork net,int step,bool restored)
    {
        const int size=ForestLines.Size;
        var contacts=Contacts(net,size);
        var result=new List<(CliffBand,(int,int)[])>();
        var columns=new Dictionary<Run,(int Top,int Foot)[]>();
        foreach(var (root,votes) in contacts)
            if(root!=field && votes.Base>=4 && votes.Top>=4)
                columns[root]=new (int,int)[size];
        foreach(var line in rows)
        foreach(var run in line)run.Root.Height=0;
        void Level(int x,int y,int z)
        {
            if(At(x,y) is { } root && root!=field && !columns.ContainsKey(root))root.Height=z;
        }
        // Five evenly spaced floors. Level 3 is the native walking plane
        // (zero), shared by both banks, the islands and all bridge decks.
        // Only a closed contour can lift or lower a connected region.
        Level(1780,12,step);                  // ranch
        Level(24,400,step);                   // west stair
        Level(144,900,step);                  // wizard clearing
        Level(28,816,2*step);
        Level(1600,1010,step);                // cabin and the shelf above it
        Level(1872,960,2*step);
        var river=At(880,1680);
        Level(880,1680,-step);                // river between stone crossings
        Level(1536,1606,-step);               // sewer landing
        Level(0,size-1,-2*step);              // sand and sea below both drops

        for(int y=0;y<size;y++)
        foreach(var run in rows[y])
        {
            if(!columns.TryGetValue(run.Root,out var span))continue;
            for(int x=run.Left;x<run.Right;x++)
            {
                if(span[x].Foot==0)span[x].Top=y;
                span[x].Foot=y+1;
            }
        }

        // Measure across the sill, not over the arch. The actual opening
        // is still cut out by ApplyBand, with the ground at the toe level.
        var arches=net.Faces().SelectMany(f=>f.Openings).ToLookup(a=>
            At((int)a[0].X,(int)a.Min(p=>p.Y)-1));
        foreach(var (root,span) in columns)
        {
            int left=Array.FindIndex(span,s=>s.Foot!=0);
            int right=Array.FindLastIndex(span,s=>s.Foot!=0)+1;
            if(left<0 || root.Area>(right-left)*192)continue;
            var openings=arches[root].ToArray();
            foreach(var arch in openings)
            {
                int l=Math.Max(left,(int)arch.Min(p=>p.X));
                int r=Math.Min(right,(int)arch.Max(p=>p.X));
                for(int x=l;x<r;x++)span[x].Foot=(int)Max(arch[0].Y,arch[^1].Y);
            }
            // A shared stroke may have no internal side at the change
            // of level. Split only where the next landing actually starts.
            // Use the prevailing upper contact so a hook on the side
            // cannot lower a whole terrace.
            var samples=Enumerable.Range(left,right-left).Where(x=>span[x].Foot-span[x].Top>=16).ToArray();
            if(samples.Length<4)continue;
            int mid=samples[samples.Length/2];
            var (lip,toe)=span[mid];
            int high=step,low=0;
            if(left>=1500 && lip>=900 && toe<1472)
            {
                // The cabin backs onto a second terrace. Follow the
                // level above each face even at the vertical returns.
                high=Math.Max(step,samples.GroupBy(x=>(int)(At(x,span[x].Top-1)?.Height??0))
                    .MaxBy(g=>g.Count())!.Key);
                low=high-step;
            }
            else if(lip>=1400 || right<=128 && lip>=1200)
            {
                high=samples.Count(x=>At(x,span[x].Top-1)?.Height==-step)>samples.Length/2?-step:0;
                low=-2*step;
            }
            else if(right<=128 && lip is >=800 and <1100)(high,low)=(2*step,step);

            bool Landing(int x)=>high==0 && At(x,span[x].Foot)?.Height==-step;
            int start=left;
            while(start<right)
            {
                int end=start+1;
                bool ledge=Landing(start);
                while(end<right && Landing(end)==ledge)end++;
                var part=span[start..end];
                int floor=ledge?-step:low;
                // The short west spur has only 27 painted rows even at full rise.
                int minimum=right<=128 && lip is >=800 and <1100?16:Math.Min(40,(high-floor)*2/3);
                if(Fit(part,start,openings,minimum) is { } band)
                {
                    band.Floor=floor;
                    band.SetRise(high-floor);
                    band.GradeFoot=restored && start==ForestLines.SewerApronLeft && end==ForestLines.SewerApronRight;
                    // Classify only the courses touching the enclosed
                    // river gap, never every wet tile in a bounding box.
                    if(river?.Height==-step && (floor==-step || high==-step) &&
                        Enumerable.Range(start,end-start).Count(x=>
                            At(x,span[x].Foot)==river || At(x,span[x].Top-1)==river)>(end-start)/2)
                        crossings.Add(band);
                    walls[band]=root;
                    result.Add((band,part));
                }
                start=end;
            }
        }
        return result;
    }
}

internal sealed partial class Terrain
{
    bool ApplyForestTerraces(Frame frame,ElevationEdits raw,bool restored=false)
    {
        var net=new CliffNetwork(raw);
        var regions=new CliffRegions(net,ForestLines.Size,ForestLines.Size,CliffRegions.ForestSeams(net));
        // A tall southern bluff spans two levels. The intermediate
        // river shelf and the short west face each span just one.
        int step=frame.Reconstruction.Calibrated?frame.Reconstruction.CliffRise:WalkLevels.Rise;
        var courses=regions.ForestCourses(net,step,restored && frame.Reconstruction.Calibrated);
        // A small independent drawing without a Forest survey still
        // uses the ordinary local stroke solver.
        if(courses.Count==0 || raw.NativeGuides.Length==0 && courses.Count==1)return false;
        var area=editedArea=frame.Area;
        editedGround=new bool[w*h];
        bandMask=new byte[w*h];
        editedLeft=0;
        editedRight=w;
        var window=new MapWindow(area.X,area.Y,w,h);
        foreach(var (row,left,right,level) in regions.Flats(window))
        for(int col=left;col<right;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(tile.Deck || tile.Material!=null || tile.SurfaceZ.HasValue || tile.OrbitBackdrop)continue;
            int z=(int)level;
            if(tile.Water || Bank(i) || CoastAt(x,y)!=null)
            {
                // Retain the local water depth and fitted shore profile
                // below each southern drop, including the open river gap.
                if(z<0 && tile.WaterZ==null)
                {
                    shoreLevels??=new short[tiles.Length];
                    shoreLevels[y/16*columns+x/16]=(short)z;
                    elevation[i]+=(short)z;
                }
                continue;
            }
            if(z==0 && elevation[i]==0 && face[i]==0)continue;
            SetHilltopFlat(x,y,z);
            editedGround[i]=true;
            bandMask[i]|=Shelf;
        }
        foreach(var (band,span) in courses)ApplyBand(band,null,regions,span,forest:true,solid:frame.Reconstruction.Calibrated);
        FitForestSteps(net.Drawing,regions,area,step,frame.Reconstruction);
        FinishTerraces(frame,raw,courses);
        FitDrainLip(step);
        return true;
    }

    // The open channel from the round grate projects past the second
    // cliff. Its 14-pixel trough ends three rows into the outlet tile.
    // The lower beach can occupy the same world column in the side view.
    // Stamp the upper contact last when building the signed shadow field.
    void FitDrainLip(int step,bool shadow=false)
    {
        for(int j=0;j<tiles.Length;j++)
        {
            if(!tiles[j].DrainLip)continue;
            int left=j%columns*16,top=j/columns*16;
            int end=Math.Min(h,top+(editedArea.Y+top==103*16?3:16));
            for(int y=top;y<end;y++)
            for(int x=left+1;x<Math.Min(w,left+15);x++)
            {
                int i=y*w+x;
                if(shadow)
                {
                    if(y>=step)floor[i-step*w]=(short)-step;
                    continue;
                }
                SetHilltopFlat(x,y,-step);
                editedGround![i]=true;
                bandMask![i]=(byte)((bandMask[i]&Plan)|Shelf);
                if(y>=step)bandMask[i-step*w]|=Plan;
            }
        }
    }

    void FitForestSteps(ElevationEdits drawing,CliffRegions regions,MapWindow area,int step,Reconstruction calibration)
    {
        foreach(var top in drawing.Stairs.Where(s=>s.Top))
        {
            int center=(top.AX+top.BX)/2;
            var bottom=drawing.Stairs.Where(s=>!s.Top && s.AX<center && s.BX>center &&
                s.AY>top.AY+8 && s.AY<=top.AY+128).OrderBy(s=>s.AY).FirstOrDefault();
            if(bottom==default)continue;
            var a=top.Latch(drawing.Stencils);
            var b=bottom.Latch(drawing.Stencils);
            int low=center>ForestLines.Size/2?-step:0;
            float Row(StairGuide bar,int col)=>bar.AY+(bar.BY-bar.AY)*Math.Clamp((col+.5f-bar.AX)/(bar.BX-bar.AX),0,1);
            if(a.BX<=a.AX || b.BX<=b.AX || Math.Min(b.AY,b.BY)<=Math.Max(a.AY,a.BY))continue;
            float shelf=low+step;
            float board=low+step*(calibration.Calibrated?.8f:1);
            if(calibration.Calibrated)FitForestStairApproach(a,area,new StairLanding(shelf,board,40));
            foreach(var (row,left,right) in regions.Treads(a,b))
            {
                if((uint)(row-area.Y)>=h)continue;
                for(int col=Math.Max(area.X,left);col<Math.Min(area.X+w,right);col++)
                {
                    int i=(row-area.Y)*w+col-area.X;
                    if(IsFace(i) || ProtectedSurface(col-area.X,row-area.Y))continue;
                    editedGround![i]=true;
                    bandMask![i]|=Shelf;
                    float start=Row(a,col),end=Row(b,col);
                    float Z(int v)=>low+GroundRamp.Grade(v-start,end-start,board-low,
                        calibration.Calibrated?GroundRamp.ApproachEase(end-start,board-low,calibration):0);
                    SetIncline(i,Z(row),Z(row+1));
                }
            }
        }
    }

    // The upper tread joins the low point of the approach. The dip
    // opens out behind the cheek walls and stops at the opening on both
    // sides, leaving the crown of the surrounding cliff at shelf height.
    void FitForestStairApproach(StairGuide top,MapWindow area,StairLanding bowl)
    {
        const int cheekDepth=24;
        float mid=(top.AX+top.BX)*.5f;
        float Row(float col)=>top.AY+(top.BY-top.AY)*Math.Clamp((col-top.AX)/(top.BX-top.AX),0,1);
        float Z(int col,int row)=>bowl.Open(row-Row(col),col,top.AX,top.BX,bowl.Radius-(top.BX-top.AX)*.5f);
        int left=Math.Max(area.X,(int)Floor(mid-bowl.Radius));
        int right=Math.Min(area.X+w,(int)Ceiling(mid+bowl.Radius));
        int first=Math.Max(area.Y,Math.Min(top.AY,top.BY)-(int)Ceiling(bowl.Radius+bowl.Shelf-bowl.Board));
        int end=Math.Min(area.Y+h,Math.Max(top.AY,top.BY));
        for(int row=first;row<end;row++)
        for(int col=left;col<right;col++)
        {
            float lip=Row(col+.5f);
            if(row+.5f>=lip)continue;
            bool shoulder=col<top.AX || col>=top.BX;
            int rear=(int)Ceiling(lip-cheekDepth);
            if(shoulder && row>=rear)continue;
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            if(IsFace(i) || Height(i)!=bowl.Shelf || ProtectedSurface(x,y))continue;
            var cell=new BankCell(Z(col,row),Z(col+1,row),Z(col+1,row+1),Z(col,row+1));
            if(cell.A==bowl.Shelf && cell.B==bowl.Shelf && cell.C==bowl.Shelf && cell.D==bowl.Shelf)continue;
            SetHilltopCell(x,y,cell,false);
            editedGround![i]=true;
            bandMask![i]|=Shelf;
            if(shoulder && row+1==rear && y+1<h && Height(i+w)==bowl.Shelf && !IsFace(i+w))
                stairShoulderBacks[i+w]=(int)bowl.Shelf;
        }
    }
}
