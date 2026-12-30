namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // The map can end half way up a course. Several copies of the same
    // intermediate rock then occur *above* the last complete socket pair.
    // Assemble upwards from the foot. Keep fractional offsets (one copy
    // of the middle rock rises 15.25 units), including on a stair cheek.
    void StackInfill(List<(int X,int Start,int End,int Courses)> stacks)
    {
        foreach(var (x,start,end,_) in stacks)
        {
            var first=At(x,start).Asset!;
            if(first.Row is not (1 or 2) || first.Side || !At(x,end-1).Asset!.Toe)continue;
            int bottom=end-1;
            while(bottom>start)
            {
                bottom--;
                int i=bottom*Width+x;
                var upper=grid[i];var lower=grid[i+Width];
                var a=upper.Asset!;var b=lower.Asset!;
                if(a.Side || b.Side || a.Row is not (1 or 2) || a.Row>b.Row ||
                    !Stackable(a) || !Stackable(b))break;
                if(a.Row!=b.Row && lower.Infill==0)continue;
                // At narrow ends the outer columns already belong to the
                // path. Match the load-bearing middle of the rock.
                float dz=lower.Mount+b.Top-upper.Z-a.Bottom;
                if(dz>0)grid[i]=upper with {Infill=dz};
            }
        }

        // The second sheet contains vine-covered versions of the same
        // stone sockets. Taper pieces already have their own graded seat.
        static bool Stackable(SpriteTile tile)=>tile.Key.Family switch {
            "outdoorsTileSheet"=>tile.Key.Id is not (495 or 496 or 520 or 521 or 522 or >=545 and <=548),
            "outdoorsTileSheet2"=>true,
            _=>false
        };
    }

    // The sloping run-out of one ledge can reach the underside of the
    // next. Its diagonal is allowed to shorten the lower cliff only.
    // Walk the connected toe until it reaches a solid, level landing,
    // then use that landing as the uphill end of the sloping field.
    void TieTaperHeads(List<(int X,int Start,int End,int Courses)> stacks,int[] region)
    {
        foreach(var (x,start,end,_) in stacks)
        {
            if(end>=Height || !RigidCourse(x,start,end) ||
                !grades.TryGetValue(end*Width+x,out var grade) || grade.Start!=grade.Crest)continue;
            int west=x-1;
            if(west<0 || grades.ContainsKey(end*Width+west) || region[end*Width+west]<0 ||
                At(west,end-1).Asset is not {Toe:true,Side:false})continue;
            int level=At(west,end).Level;
            if(level!=At(x,end-1).Level+1 || level!=At(west,end-1).Level)continue;
            int top=end*16,baseZ=level*SpriteTile.Rise;
            int right=x;
            while(right+1<Width && grades.TryGetValue(end*Width+right+1,out var g) &&
                g.Crest==grade.Crest && g.Start==g.Crest)right++;
            int last=x;
            while(last<right && At(last+1,end-1).Asset is {Toe:true,Side:false})last++;
            if(right==last || grade.Crest-top<1.5f*(baseZ-grades[end*Width+last].Right))continue;
            foreach(var wall in stacks)
            {
                if(wall.X<x || wall.X>last || wall.End!=end || !RigidCourse(wall.X,wall.Start,end))continue;
                for(int y=wall.Start;y<end;y++)
                {
                    int p=y*Width+wall.X;
                    grid[p]=grid[p] with {Level=level};
                }
            }
            float lower=grades[end*Width+right].Right;
            float Top(int u)=>lower+(baseZ-lower)*Math.Clamp((right+1-u)/(float)(right-last),0,1);
            // The open end can reach further north than the front.
            // It starts on the low field under the preceding wall and
            // climbs to the cap, then follows the horizontal landing.
            int cap=end-1;
            while(cap>0 && At(last,cap-1).Asset is {Front:true,Side:false})cap--;
            int rear=cap;
            while(rear>0 && grades.ContainsKey((rear-1)*Width+last+1))rear--;
            bool climb=rear<cap && At(last,cap).Asset?.Kind==ReliefKind.Cap &&
                At(last+1,rear-1).Asset is {Toe:true} && At(last+1,rear-1).Z==lower;
            for(int col=x;col<=right;col++)
            {
                int begin=end;
                if(col>last)
                {
                    // Grade out at the free side, with the same upper
                    // boundary on both sides of every tile seam.
                    while(begin>0 && grades.ContainsKey((begin-1)*Width+col))begin--;
                }

                for(int y=begin;y*16<grade.Crest;y++)
                {
                    int p=y*Width+col;
                    if(!grades.TryGetValue(p,out var old) || old.Crest!=grade.Crest)break;
                    grades[p]=climb && y<cap
                        ?new(Top(col),Top(col+1),lower,cap*16,rear*16)
                        :old with {Start=top,Plateau=Top(col),EastPlateau=Top(col+1)};
                }
            }
        }
    }

    // At a rising return both neighbours can move. Sample the final
    // field on one side and the ramp on the other, keeping all rigid
    // stone faces and the staircase frame outside this operation.
    void JoinGradedSides()
    {
        foreach(var (p,field) in approaches)
        {
            if(field.Length!=256)continue;
            foreach(int dx in new[]{-1,1})
            {
                int i=p+dx;
                if((uint)(p%Width+2*dx)>=Width || stairSides.Contains(i) ||
                    grid[i].Asset is not { } tile || tile.Boundary is {Turn:true} ||
                    tile.Kind!=(dx>0?ReliefKind.WestHigh:ReliefKind.EastHigh) ||
                    !grades.TryGetValue(i+dx,out var ramp))continue;
                int row=i/Width*16;
                float seat=grid[i].Mount;
                float High(int v)
                {
                    var c=field[Math.Min(15,v)*16+(dx>0?15:0)];
                    return (dx>0?v==16?c.C:c.B:v==16?c.D:c.A)-seat;
                }
                float Low(int v)=>ramp.Z(dx>0?0:16,row+v)-seat;
                if(Enumerable.Range(0,17).Any(v=>High(v)<Low(v)))continue;
                grid[i]=grid[i] with {Transition=SpriteTile.FitRails(tile,Low,High)};
            }
        }
    }

    // A corner considered flush during the field fill can become exposed
    // when the adjoining path is graded. Restore the authored right angle.
    bool CloseRaisedTurn(int i,SpriteTile tile,CliffBoundary edge)
    {
        int dx=edge.East>=0?1:-1;
        if(i+Width>=grid.Length || !approaches.TryGetValue(i,out var apron) || apron.Length!=256 ||
            grid[i+Width].Asset?.Boundary?.North!=edge.South || grid[i+Width].Transition==null ||
            grid[i].Asset!=null || grid[i].Transition!=null || grades.ContainsKey(i))return false;
        int z=grid[i].Z;
        var south=grid[i+Width];
        float a=south.Cell(0,0).A+south.Z-z,b=south.Cell(15,0).B+south.Z-z;
        if((b-a)*dx<=0)return false;
        float low=Math.Min(a,b),high=Math.Max(a,b);
        grid[i]=grid[i] with {Asset=tile,Transition=SpriteTile.Transition(tile,new(low,low,high,high))};
        approaches.Remove(i);
        return true;
    }
}
