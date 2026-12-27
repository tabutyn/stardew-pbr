using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class CliffRegions
{
    // A turn can be both the side of one wall and the start of another.
    // Walk the enclosed pixels instead of choosing one outgoing arm at a
    // junction. This also keeps short extra arms from losing a whole wall.
    internal List<(CliffBand Band,(int Top,int Foot)[] Span)> BackwoodsCourses(CliffNetwork network,int rise)
    {
        var high=At(0,0)!;
        var road=At(BackwoodsLines.Width-1,BackwoodsLines.Height-1)!;
        var trail=At((BackwoodsTrail.Left+BackwoodsTrail.Right)/2,BackwoodsTrail.Top-16)!;
        var result=new List<(CliffBand,(int,int)[])>();
        if(high==trail)return result;
        var contacts=new Dictionary<Run,(int Top,int Base,int Low)>();
        var crests=network.Drawing.CrestEdges.ToHashSet();
        foreach(var s in network.Drawing.Stencils)
        {
            if(s.Line==CliffLine.Single && !crests.Contains(s.Edge))continue;
            var a=s.A;
            var b=s.B;
            if(a.X>b.X)(a,b)=(b,a);
            for(int x=Math.Max(0,(int)a.X);x<b.X && x<BackwoodsLines.Width;x++)
            {
                float v=a.Y+(b.Y-a.Y)*(x+.5f-a.X)/(b.X-a.X);
                int y=FirstRow(v,b.Y>a.Y);
                var above=At(x,y-1);
                var below=At(x,y);
                if(above==null || below==null || above==below)continue;
                bool foot=s.Line==CliffLine.Toe;
                var wall=foot?above:below;
                if(wall==high || wall==trail || wall==road)continue;
                var count=contacts.GetValueOrDefault(wall);
                if(foot)
                {
                    count.Base++;
                    if(below==road && road!=trail)count.Low++;
                }
                else count.Top++;
                contacts[wall]=count;
            }
        }

        // Derive the exact coverage from the whole map, even for a small
        // camera window. A face needs both a traced crest and a base.
        foreach(var (root,votes) in contacts)
        {
            if(votes.Top<4 || votes.Base<4)continue;
            var spans=new (int Top,int Foot)[BackwoodsLines.Width];
            int left=spans.Length,right=0;
            for(int y=0;y<rows.Length;y++)
            foreach(var run in rows[y])
            {
                if(run.Root!=root)continue;
                left=Math.Min(left,run.Left);
                right=Math.Max(right,run.Right);
                for(int x=run.Left;x<run.Right;x++)
                {
                    if(spans[x].Foot==0)spans[x].Top=y;
                    spans[x].Foot=y+1;
                }
            }
            if(right<=left || root.Area>(right-left)*WalkLevels.Rise*2)continue;
            var span=spans[left..right];
            int floor=votes.Low*2>votes.Base?0:rise;
            if(Fit(span,left) is not { } band)continue;
            band.Floor=floor;
            band.SetRise(rise);
            walls[band]=root;
            result.Add((band,span));
        }
        // The west foot and both shoulders of the stairs share the
        // trail level even when a side separates their connected areas.
        foreach(var line in rows)
        foreach(var run in line)run.Root.Height=rise;
        high.Height=2*rise;
        if(road!=trail && road!=high)road.Height=0;
        return result;
    }

    static CliffBand? Fit((int Top,int Foot)[] span,int left)
    {
        // At a wavy side only part of the wall is visible. Continue the
        // adjacent full profile through the clipped columns, then cut
        // exactly at the outline. Never squeeze a full drop into a sliver.
        int a=Array.FindIndex(span,s=>s.Foot-s.Top>=WalkLevels.Rise*2/3);
        int b=Array.FindLastIndex(span,s=>s.Foot-s.Top>=WalkLevels.Rise*2/3);
        if(a<0 || b-a<3)return null;
        var top=new Vector2[span.Length+1];
        var foot=new Vector2[top.Length];
        for(int i=0;i<top.Length;i++)
        {
            var l=span[Math.Clamp(i-1,a,b)];
            var r=span[Math.Clamp(i,a,b)];
            top[i]=new(left+i,(l.Top+r.Top)*.5f);
            foot[i]=new(left+i,(l.Foot+r.Foot)*.5f);
        }
        return CliffBand.Measure(new(top,foot,new[]{foot[0],top[0]},new[]{foot[^1],top[^1]},
            new[]{top[0]},new[]{top[^1]},new(),Array.Empty<Vector2[]>()));
    }
}

internal sealed partial class Terrain
{
    bool ApplyBackwoodsTerraces(Frame frame,ElevationEdits raw)
    {
        var network=new CliffNetwork(raw);
        var regions=new CliffRegions(network,BackwoodsLines.Width,BackwoodsLines.Height);
        int rise=frame.Reconstruction.Calibrated?frame.Reconstruction.CliffRise:WalkLevels.Rise;
        var courses=regions.BackwoodsCourses(network,rise);
        if(courses.Count==0)return false;
        var area=editedArea=frame.Area;
        editedGround=new bool[w*h];
        bandMask=new byte[w*h];
        editedLeft=0;
        editedRight=w;

        foreach(var (row,left,right,level) in regions.Flats(new(area.X,area.Y,w,h)))
        for(int col=left;col<right;col++)
        {
            int x=col-area.X,y=row-area.Y,i=y*w+x;
            var tile=Tile(x,y);
            if(tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.OrbitBackdrop)continue;
            if(tile.BackwoodsBand==BackwoodsTrail.Shortcut && IsRamp(i))
            {
                float Z(int v)=>BackwoodsTrail.ShortcutHeight(v)*rise/WalkLevels.Rise;
                SetIncline(i,Z(row),Z(row+1));
                continue;
            }
            int z=tile.BackwoodsBand==BackwoodsTrail.Foot && row<BackwoodsTrail.Top?0:(int)level;
            SetHilltopFlat(x,y,z);
            editedGround[i]=true;
            bandMask[i]|=Shelf;
        }
        foreach(var (band,span) in courses)ApplyBand(band,null,regions,span);
        FitSouthFlight(network.Drawing,area,rise,frame.Reconstruction);
        for(int i=0;i<editedGround.Length;i++)
        {
            if(!editedGround[i])continue;
            int point=i+(int)Floor(Height(i)+.5f)*w;
            if((uint)point<bandMask.Length)bandMask[point]|=Plan;
        }
        if(raw.Pins.Length>0)
        {
            var measured=editedGround;
            ApplyPlanEdits(frame,new(raw.Pins,Array.Empty<CliffEdge>()));
            for(int i=0;i<measured.Length;i++)editedGround[i]|=measured[i];
            editedLeft=0;
            editedRight=w;
        }
        FitDrawnRocks(courses.Select(c=>c.Band).ToList());
        return true;
    }

    void FitSouthFlight(ElevationEdits drawing,MapWindow area,int rise,Reconstruction calibration)
    {
        const int west=BackwoodsTrail.Left,east=BackwoodsTrail.Right;
        const int center=(west+east)/2;
        StairGuide Landing(bool upper,int y)
        {
            var native=new StairGuide(upper,west,y,east,y);
            return drawing.Stairs.Where(s=>s.Top==upper && s.AX<center && s.BX>center &&
                Abs(s.AY-y)<=32 && Abs(s.BY-y)<=32 && s.AX>=west-24 && s.BX<=east+24)
                .LastOrDefault(native).Latch(drawing.Stencils);
        }
        var top=Landing(true,BackwoodsTrail.Top);
        var foot=Landing(false,BackwoodsTrail.Bottom);
        if(Math.Min(foot.AY,foot.BY)-Math.Max(top.AY,top.BY)<=WalkLevels.Rise)
        {
            top=new(true,west,BackwoodsTrail.Top,east,BackwoodsTrail.Top);
            foot=new(false,west,BackwoodsTrail.Bottom,east,BackwoodsTrail.Bottom);
        }
        // Keep the landing on the labelled plank. The shallow hollow
        // meets the full trail to either side and at the painted rim.
        float Row(StairGuide s,float x)=>s.AY+(s.BY-s.AY)*Math.Clamp((x-s.AX)/(s.BX-s.AX),0,1);
        float board=calibration.Calibrated?.8f*rise:rise;
        float mid=(top.AX+top.BX)*.5f;
        // The drawn cheeks on this flight already include part of
        // each shoulder. Stop the bowl within the remaining grass.
        var bowl=new StairBowl(rise,board,Math.Min(52,mid-top.AX+20));
        float Z(int x,int y)=>bowl.Height(x-mid,y-Row(top,x));
        if(calibration.Calibrated)
        {
            for(int col=Math.Max(area.X,top.AX-20);col<Math.Min(area.X+w,top.BX+20);col++)
            for(int row=Math.Max(area.Y,(int)Floor(Row(top,col))-64);row<Math.Min(area.Y+h,Row(top,col+.5f));row++)
            {
                int x=col-area.X,y=row-area.Y,i=y*w+x;
                if(!Edited(i) || IsFace(i) || Height(i)!=rise || ProtectedSurface(x,y))continue;
                SetHilltopCell(x,y,new(Z(col,row),Z(col+1,row),Z(col+1,row+1),Z(col,row+1)),false);
            }
        }
        int first=Math.Min(top.AY,top.BY);
        var sides=new (int Left,int Right)[BackwoodsLines.Height-first];
        for(int j=0;j<sides.Length;j++)
        {
            float t=Math.Clamp((j+first+.5f-top.AY)/(foot.AY-top.AY),0,1);
            sides[j]=((int)Round(top.AX+t*(foot.AX-top.AX)),(int)Round(top.BX+t*(foot.BX-top.BX)));
        }
        // Track the actual side at each source row, including the path
        // below the bottom mark. Ignore crossbars and adjacent walls.
        var distance=Enumerable.Repeat((Left:16f,Right:16f),sides.Length).ToArray();
        foreach(var line in drawing.Stencils)
        {
            if(line.Line==CliffLine.Toe)continue;
            var a=line.A;
            var b=line.B;
            if(a.Y>b.Y)(a,b)=(b,a);
            for(int row=Math.Max(first,(int)a.Y);row<b.Y && row<BackwoodsLines.Height;row++)
            {
                int j=row-first;
                float u=a.X+(row+.5f-a.Y)*(b.X-a.X)/(b.Y-a.Y);
                float t=Math.Clamp((row+.5f-top.AY)/(foot.AY-top.AY),0,1);
                if(t<.5f?top.Free:foot.Free)continue;
                float target=u<center?top.AX+t*(foot.AX-top.AX):top.BX+t*(foot.BX-top.BX);
                float d=Abs(u-target);
                int cut=(int)Ceiling(u-.5f);
                if(u<center && d<distance[j].Left)
                {
                    distance[j].Left=d;
                    sides[j].Left=cut;
                }
                if(u>=center && d<distance[j].Right)
                {
                    distance[j].Right=d;
                    sides[j].Right=cut;
                }
            }
        }
        for(int j=0;j<sides.Length;j++)
        {
            int y=first+j-area.Y;
            if((uint)y>=h)continue;
            for(int col=Math.Max(area.X,sides[j].Left);col<Math.Min(area.X+w,sides[j].Right);col++)
            {
                int x=col-area.X,i=y*w+x;
                if(!Edited(i))continue;
                float start=Row(top,col+.5f),end=Row(foot,col+.5f);
                float ease=calibration.Calibrated?GroundRamp.ApproachEase(end-start,board,calibration):0;
                float Step(int v)=>GroundRamp.Grade(v-start,end-start,board,ease);
                int row=j+first;
                if(row+1<=start)continue;
                if(row>=end)SetHilltopFlat(x,y,0);
                else if(calibration.Calibrated && row<start+TreadBlend)
                    SetBowlTread(i,row-start,Step(row),Step(row+1),
                        bowl.Height(col-mid,0)-board,bowl.Height(col+1-mid,0)-board);
                else SetIncline(i,Step(row),Step(row+1));
            }
        }
    }
}
