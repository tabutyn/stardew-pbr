namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // When the bottom of a bluff is outside the map, its upper field is
    // the datum. Clamping its missing lower field to zero makes the cap
    // stand up in front of the path. Resolve from the other end instead.
    bool SeatFromCrest(int x,int start,int end,int high)
    {
        var first=At(x,start).Asset!;
        if(!first.StartsCourse ||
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

    // The map can end half way up a course. Several copies of the same
    // intermediate rock then occur *above* the last complete socket pair.
    // Assemble upwards from the foot. Keep fractional offsets (one copy
    // of the middle rock rises 15.25 units), including on a stair cheek.
    void StackInfill(List<(int X,int Start,int End,int Courses)> stacks)
    {
        foreach(var (x,start,end,_) in stacks)
        {
            var first=At(x,start).Asset!;
            if(first.Role!=TerrainRole.Wall || !At(x,end-1).Asset!.EndsCourse)continue;
            int bottom=end-1;
            while(bottom>start)
            {
                bottom--;
                int i=bottom*Width+x;
                var upper=grid[i];var lower=grid[i+Width];
                var a=upper.Asset!;var b=lower.Asset!;
                if(a.Role!=TerrainRole.Wall || b.Side || a.Row>b.Row ||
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
                At(west,end-1).Asset is not {EndsCourse:true,Side:false})continue;
            int level=At(west,end).Level;
            if(level!=At(x,end-1).Level+1 || level!=At(west,end-1).Level)continue;
            int top=end*16,baseZ=level*SpriteTile.Rise;
            int right=x;
            while(right+1<Width && grades.TryGetValue(end*Width+right+1,out var g) &&
                g.Crest==grade.Crest && g.Start==g.Crest)right++;
            int last=x;
            while(last<right && At(last+1,end-1).Asset is {EndsCourse:true,Side:false})last++;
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
                At(last+1,rear-1).Asset is {EndsCourse:true} && At(last+1,rear-1).Z==lower;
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
}
