namespace StardewPBR;

internal sealed partial class SpriteLandscape
{
    // The mountain trail has a cut reaching the south map boundary.
    // Lower its own floor, never the distant road through the tunnel.
    // The extra headroom is one farmer in the original projection.
    void FitTrailEntrance()
    {
        const int drop=28;
        for(int j=0;j<flights.Length;j++)
        {
            var run=flights[j];
            int left=run.X/16,right=left+run.Width/16,foot=run.Bottom/16;
            if(run.Width!=48 || run.Bottom%16!=0 || foot>=Height ||
                At(left-1,run.Top/16-2).Asset?.Key.Id!=438 ||
                At(right,run.Top/16-2).Asset?.Key.Id!=439)continue;
            bool open=true;
            for(int y=foot;y<Height;y++)
            {
                open&=At(left-1,y).Asset?.Kind==ReliefKind.WestHigh &&
                    At(right,y).Asset?.Kind==ReliefKind.EastHigh;
                for(int x=left;x<right;x++)open&=At(x,y).Asset==null && At(x,y).Z==run.Low;
            }
            if(!open)continue;
            int rear=run.Top/16-1;
            while(rear>=0 && Enumerable.Range(left,right-left).All(x=>At(x,rear).Asset==null))rear--;
            flights[j]=run with {Low=run.Low-drop,EntranceDrop=drop,
                Radius=Math.Max(run.Radius,run.Top-(rear+1)*16-drop)};
            for(int y=foot;y<Height;y++)
            {
                for(int x=left;x<right;x++)
                {
                    int i=y*Width+x;
                    grid[i]=grid[i] with {Seat=grid[i].Seat-drop};
                }
                // Extend the same two rails down the dry exit.
                stairReturns[y*Width+left-1]=j;
                stairReturns[y*Width+right]=j;
            }
        }
    }

    // Read both adjoining fields, even on a two-storey side. A side
    // with a fixed one-storey rise otherwise leaves a long false ledge.
    void SeatForestReturns()
    {
        int rise=SpriteTile.Rise;
        var spans=new Dictionary<(SpriteTile,int),SpriteTile.Piece>();
        for(int i=0;i<grid.Length;i++)
        {
            int x=i%Width,y=i/Width;
            if(grid[i].Asset is not { } tile || stairSides.Contains(i))continue;
            if(tile.Kind is ReliefKind.EastHigh or ReliefKind.WestHigh)
            {
                int dx=tile.Kind==ReliefKind.EastHigh?1:-1;
                if(x==0 || x==Width-1 || grid[i+dx].Asset!=null || grid[i-dx].Asset!=null)continue;
                int span=grid[i+dx].Z-grid[i-dx].Z;
                if(span<=rise)continue;
                if(!spans.TryGetValue((tile,span),out var part))
                    spans.Add((tile,span),part=SpriteTile.Transition(tile,new(0,0,span,span)));
                grid[i]=new(tile,grid[i-dx].Level){Transition=part};
            }
            // A covered rear turn is attached to the next visible cap
            // when the upper course continues underneath the turn.
            if(tile.Boundary is {Turn:true} turn && At(x,y+1).Asset is
                {Kind:ReliefKind.Cap,Boundary:{ } port} && port.North==turn.South &&
                grid[i].Z>grid[i+Width].Z+rise)
                grid[i]=new(tile,grid[i+Width].Level);
            // A long stack which starts with a turf return must keep the
            // top of the next cheek at that turf's height. Follow the
            // adjoining ordinary wall to its own base before stepping down.
            if(!tile.Side || At(x,y+1).Asset?.Kind!=ReliefKind.Cap)continue;
            int field=x+tile.ShelfDirection;
            if((uint)field>=Width || At(field,y).Asset!=null)continue;
            int level=At(field,y).Level-1;
            // Seat the whole upper course. Repeated infill further
            // down the bluff belongs to the second course.
            for(int v=y+1;v<Height && v<y+6 && At(x,v).Asset is {Front:true} face;v++)
            {
                int k=v*Width+x;
                if(stairSides.Contains(k) || grid[k].Level>=level)break;
                grid[k]=new(face,level);
                if(face.Toe)break;
            }
        }
    }
}
