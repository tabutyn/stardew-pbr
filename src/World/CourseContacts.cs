namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // When the bottom of a bluff is outside the map, its upper field is
    // the datum. Clamping its missing lower field to zero makes the cap
    // stand up in front of the path. Resolve from the other end instead.
    bool SeatFromCrest(int x,int start,int end,int high)
    {
        var first=At(x,start).Asset!;
        if(first.Row>0 ||
            first.Key.Family is not ("outdoorsTileSheet" or "outdoorsTileSheet2"))return false;
        float port=high*SpriteTile.Rise;
        for(int y=start;y<end;y++)
        {
            int i=y*Width+x;
            var tile=grid[i].Asset!;
            float mount=port-tile.Top;
            grid[i]=grid[i] with {Level=high-1,Seat=0,Infill=mount-(high-1)*SpriteTile.Rise};
            port=mount+tile.Bottom;
        }
        return true;
    }

    // An infill tile can be a full-width rock even though the two ends
    // of the column frame a stair. Carry the same inner rail through
    // the whole run. The atlas still selects which layer paints each
    // pixel, but the fringe cannot introduce a separate hanging slab.
    void FitFlightEnds(List<(int X,int Start,int End,int Courses)> stacks)
    {
        foreach(var (x,start,end,_) in stacks)
        {
            if(!At(x,end-1).Asset!.NarrowEnd || !At(x,end-1).Asset!.Toe)continue;
            Stair? adjoining=null;
            for(int y=start;y<end && adjoining==null;y++)adjoining=AdjacentFlight(x,y);
            // Complete flights already have fixed side meshes. Only a
            // stack with extra infill needs the missing end connectors.
            if(adjoining is not { } flight || flight.Low!=At(x,end-1).Z ||
                At(x,start).Infill<=0)continue;
            bool west=x*16<flight.X;
            if(At(x,end-1).Asset!.Key.Id!=(west?544:541))continue;
            for(int y=end-1;y>=start;y--)
            {
                int i=y*Width+x;
                var p=grid[i];
                var rock=p.Asset!;
                if(rock.Side || rock.Turn || rock.Row<0 || p.Transition!=null || stairReturns.ContainsKey(i) ||
                    y<end-1 && rock.Toe || y*16<flight.Top)break;
                grid[i]=p with {FittedFace=rock.FlightEnd(flight,y*16,p.Mount,west)};
            }
        }
    }

    // Walk from a real foot to a real crest. A repeated run may reset
    // from the second middle frame to the first, which splits the
    // elevation solver's otherwise ordered stack. Collect it by continuity
    // of the front instead. Keep complete ordinary courses instanced.
    void FitRepeatedFaces()
    {
        for(int x=0;x<Width;x++)
        for(int y=4;y<Height;y++)
        {
            if(At(x,y).Asset is not {Toe:true,Side:false} toe)continue;
            int side=toe.Key.Id switch {544=>-1,541=>1,_=>0};
            int head=y-1;
            while(head>=0 && At(x,head).Asset is {Front:true,Row:1 or 2,Side:false})head--;
            if(head<0 || y-head<=3 || At(x,head).Asset is not {Front:true,Side:false,Row:0} crest)continue;
            if(side==0 && (head!=0 || crest.Key.Id is not (467 or 468 or 446 or 470) ||
                toe.Key.Id is not (542 or 543 or 523)))continue;
            var bottom=At(x,y);
            Stair? flight=null;
            float span=0;
            bool free=true;
            for(int v=head;v<=y;v++)
            {
                var p=At(x,v);
                if(p.Transition!=null || p.FittedFace!=null || p.Infill!=0 || p.Asset!.Turn ||
                    stairReturns.ContainsKey(v*Width+x)){free=false;break;}
                flight??=AdjacentFlight(x,v);
                span+=p.Asset.Top-p.Asset.Bottom;
            }
            if(!free || span<=SpriteTile.Rise || side!=0 &&
                (flight==null || flight.Value.Low!=bottom.Z || (x*16<flight.Value.X)!=(side<0)))continue;

            // At a clipped map edge the neighbouring crest can start
            // one row later. Count four courses up from the shared toe.
            // Leave any overrun above that crest on the plateau, meeting
            // a taller clipped neighbour only along its exposed port.
            if(side==0 && y-head==4 && At(x,head+1).Asset!.Row==1 &&
                At(x,head+2).Asset!.Row==1 && At(x,head+3).Asset!.Row==2 &&
                (RepeatedNeighbour(-1) || RepeatedNeighbour(1)))
            {
                var capPiece=SpriteTile.ClippedCrest(Excess(-1),Excess(1));
                grid[head*Width+x]=new(crest,bottom.Level){Seat=bottom.Seat,FittedFace=capPiece};
                var start=At(x,head+1).Asset!;
                grid[(head+1)*Width+x]=new(start,bottom.Level){Seat=bottom.Seat,
                    FittedFace=start.Band(SpriteTile.Rise,start.Top,null,0,0,0)};
                continue;
            }
            bool RepeatedNeighbour(int dx)=>At(x+dx,y).Asset?.Toe==true &&
                At(x+dx,y).Z==bottom.Z && (At(x+dx,head+1).Asset?.Row==0 ||
                At(x+dx,head).Infill>0);
            float Excess(int dx)
            {
                var neighbour=At(x+dx,head);
                if(neighbour.Infill<=0 || neighbour.Asset?.Front!=true)return 0;
                var cell=neighbour.Cell(dx<0?15:0,0);
                return Math.Clamp((dx<0?cell.B:cell.A)+neighbour.Mount-bottom.Z-SpriteTile.Rise,0,16);
            }

            if(side!=0 && head>0 && At(x,head-1).Asset is {Kind:ReliefKind.Cap} cap &&
                cap.Key.Id==(side<0?444:441))head--;
            // Preserve the outer sockets of each course. Only repeated
            // middle art shares a span. If the sequence restarts (1,2,1),
            // the whole repeated interval shares the two original rows.
            int first=head+(At(x,head).Asset!.Kind==ReliefKind.Cap?2:1);
            int last=y-1;
            bool restart=false;
            for(int v=first+1;v<=last;v++)
                restart|=At(x,v).Asset!.Row<At(x,v-1).Asset!.Row;
            for(int v=head;v<=y;v++)
            {
                var p=At(x,v);
                var tile=p.Asset!;
                float top=tile.Top,low=tile.Bottom;
                if(v>=first && v<=last)
                {
                    int a=v,b=v;
                    while(a>first && (restart || At(x,a-1).Asset!.Row==tile.Row))a--;
                    while(b<last && (restart || At(x,b+1).Asset!.Row==tile.Row))b++;
                    float hi=At(x,a).Asset!.Top,lo=At(x,b).Asset!.Bottom;
                    float Port(int index)=>hi+(lo-hi)*(index-a)/(b-a+1);
                    top=Port(v);low=Port(v+1);
                }
                grid[v*Width+x]=new(tile,bottom.Level) {Seat=bottom.Seat,
                    FittedFace=tile.Band(top,low,flight,v*16,bottom.Z,side)};
            }
        }
    }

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
            // The open end can reach further north than the front.
            // It starts on the low field under the preceding wall and
            // climbs to the cap, then follows the horizontal landing.
            int cap=end-1;
            while(cap>0 && At(last,cap-1).Asset is {Front:true,Side:false})cap--;
            int rear=cap;
            while(rear>0 && grades.ContainsKey((rear-1)*Width+last+1))rear--;
            bool climb=rear<cap && At(last,cap).Asset?.Kind==ReliefKind.Cap &&
                At(last+1,rear-1).Asset is {Toe:true} && At(last+1,rear-1).Z==lower;
            // The last column of the taper is the end of the *lower*
            // wall. Keep the entire upper landing level across its width.
            // Use free dry soil beyond it to ease back to the lower field.
            // Stop before any shore, different field or structural sprite.
            int outer=right;
            if(climb)
            {
                int field=region[(end-1)*Width+right];
                for(int u=right+1;u<Width && u<=right+4;u++)
                {
                    bool dry=field>=0;
                    for(int y=rear;dry && y*16<grade.Crest;y++)
                    {
                        int p=y*Width+u;
                        dry=region[p]==field && grid[p].Z==lower && !grades.ContainsKey(p) &&
                            surfaces[p]?.Key is {Family:"outdoorsTileSheet",Id:<720};
                    }
                    if(!dry)break;
                    outer=u;
                }
            }
            int edge=outer==right?last+1:right+1;
            float Top(int u)
            {
                float t=Math.Clamp((outer+1-u)/(float)(outer+1-edge),0,1);
                return lower+(baseZ-lower)*(outer==right?t:t*t*(3-2*t));
            }
            for(int col=x;col<=outer;col++)
            {
                int begin=end;
                if(col>right)begin=rear;
                else if(col>last)
                {
                    // Grade out at the free side, with the same upper
                    // boundary on both sides of every tile seam.
                    while(begin>0 && grades.ContainsKey((begin-1)*Width+col))begin--;
                }

                for(int y=begin;y*16<grade.Crest;y++)
                {
                    int p=y*Width+col;
                    if(!grades.TryGetValue(p,out var old))
                    {
                        if(col<=right)break;
                        old=new(lower,lower,lower,grade.Crest,top);
                    }
                    if(old.Crest!=grade.Crest)break;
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
            for(int dx=-1;dx<=1;dx+=2)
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
        // The outside of the turn is still the continuous approach.
        // Share every vertex with the adjoining field, including the
        // uphill side. Only the sprite's actual lip owns a discontinuity.
        float high=Math.Max(a,b);
        grid[i]=grid[i] with {Asset=tile,Transition=SpriteTile.RaisedTurn(tile,apron,z,high)};
        approaches.Remove(i);
        return true;
    }
}
