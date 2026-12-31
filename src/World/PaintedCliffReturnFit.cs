namespace StardewPBR;

internal sealed partial class Terrain
{
    readonly HashSet<int> paintedReturns=new();
    readonly HashSet<int> paintedReturnColumns=new();
    internal bool HasPaintedReturns=>paintedReturns.Count!=0;
    internal bool PaintedReturnCell(int i)=>paintedReturns.Contains(i) && !Edited(i);
    internal bool CoversPaintedReturn(int x,int y,float delta)
    {
        if(!paintedReturnColumns.Contains(x))return false;
        int first=Math.Max(0,(int)MathF.Floor(y+Math.Min(0,delta)));
        int last=Math.Min(h-1,(int)MathF.Ceiling(y+Math.Max(0,delta)));
        for(int row=first;row<=last;row++)
            if(PaintedReturnCell(row*w+x))return true;
        return false;
    }

    // Both faces meet at the same edge. The grass side remains at its
    // landing, while the painted stone joins the adjoining front face.
    void FitPaintedCliffReturns(SpriteProfiles art,MapWindow area)
    {
        foreach(var profile in art.PaintedCliffReturns)
        {
            int left=profile.X,right=left+PaintedCliffReturn.Width,foot=profile.Bottom;
            int start=Math.Max(0,foot-PaintedCliffReturn.Length+(profile.Covered?16:0));
            int end=Math.Max(foot,profile.JoinBottom);
            if(left<1 || right>=w || end>=h || foot<=start)continue;
            int turf=profile.GrassEast?right:left-1;
            int rock=profile.GrassEast?left-1:right;
            int middle=foot-28;
            if(middle<0 || !IsFace(middle*w+rock) || IsFace(middle*w+turf))continue;
            int landing=Math.Min(h-1,end+(profile.Covered?16:0));
            int high=Level(turf,middle),low=Level(rock,landing);
            if(Level(turf,foot)!=high || !DryReturn(turf,middle) || !DryReturn(rock,landing))continue;
            if(profile.Covered)
            {
                // When the base is covered by the next shelf, the
                // continuation must already be at the grassy datum.
                if(landing==foot || high-low<terraceRise-3 || high-low>2*terraceRise+3 ||
                    Enumerable.Range(left,right-left).Any(x=>Level(x,foot)!=high))continue;
            }
            else if(Math.Abs(high-low-terraceRise)>3)continue;

            // A covered side can begin beside the last tile of a turf
            // strip at the map edge. Its other two rows give the true
            // level, as long as the edge is dry and carries no step.
            if(profile.Covered && profile.AtNorthEdge && start==0 && Level(turf,0)==low)
            {
                int first=turf-turf%16,last=first+16;
                if(last<=w && Enumerable.Range(first,16).All(x=>Level(x,16)==high && DryReturn(x,16)) &&
                    Enumerable.Range(0,16).All(y=>Enumerable.Range(first,16).All(x=>Level(x,y)==low &&
                        DryReturn(x,y) && !IsFace(y*w+x) && !HasCorners(y*w+x) &&
                        Tile(x,y) is {CliffFoot:0,Stair:0,NativeWalk:null})))
                {
                    for(int y=0;y<16;y++)
                    for(int x=first;x<last;x++)
                        elevation[y*w+x]=(short)high;
                }
            }

            float FaceEdge(int x,int y,bool rightEdge)
            {
                float End(int j,bool bottom)
                {
                    if(HasCorners(j))
                    {
                        var c=Corners(j);
                        return rightEdge?(bottom?c.C:c.B):(bottom?c.D:c.A);
                    }
                    if(Traced(j))return bottom?Edges(j).Bottom:Edges(j).Top;
                    return Height(j)+(IsFace(j)?bottom?-.5f:.5f:0);
                }
                int i=y*w+x;
                return y==0?End(i,false):(End(i-w,true)+End(i,false))*.5f;
            }

            int side=profile.GrassEast?1:-1;
            while(!profile.Covered && end+16<h && end-foot<48 && Tile(left,end).Side==side &&
                DryReturn(rock,end+8) && Level(rock,end+8)==low &&
                DryReturn(turf,end+8) && Level(turf,end+8)==high)end+=16;
            var front=new float[end-start+1];
            front[^1]=Math.Min(high,FaceEdge(rock,end,profile.GrassEast));
            for(int y=end-1;y>=start;y--)
                front[y-start]=Math.Min(high,Math.Min(FaceEdge(rock,y,profile.GrassEast),front[y-start+1]+1));

            float Edge(int x,int y)
            {
                float stone=front[y-start];
                // Hold the grass flat. The steep narrow bevel belongs
                // to the rock between the turf lip and the front face.
                int u=profile.GrassEast?right-x:x-left;
                if(u<=profile.GrassWidth)return high;
                float t=Smooth((u-profile.GrassWidth)/(PaintedCliffReturn.Width-profile.GrassWidth));
                return high+(stone-high)*t;
            }

            // Preserve existing stairs, authored ground, and detailed
            // lower corners. An unfit row keeps its original terrain.
            for(int y=start;y<end;y++)
            {
                if(!DryReturn(turf,y) || Math.Abs(Level(turf,y)-high)>1)continue;
                if(Enumerable.Range(left,right-left).Any(x=>!DryReturn(x,y) || ReturnDetail(y*w+x)!=null))continue;
                returnTiles.Add(y/16*columns+left/16);
                for(int x=left;x<right;x++)
                {
                    // The local terrace contour includes its painted
                    // edge, even when this side's foot leaves the crop.
                    int col=x+area.X,row=y+area.Y;
                    var tile=Tile(x,y);
                    if(tile.GroveTerrace && (SecretGrove.At(col+.5f,row+.5f,tile.GroveEastShelf)!=SecretGrove.Band.None ||
                        art.GroveCliffRelief!=null &&
                            SecretGrove.NearbyBand(col,row,art.GroveEastReturn,tile.GroveEastShelf)!=SecretGrove.Band.None))
                        continue;
                    var cell=new BankCell(Edge(x,y),Edge(x+1,y),Edge(x+1,y+1),Edge(x,y+1));
                    int i=y*w+x;
                    SetRockCourseCell(i,cell);
                    paintedReturns.Add(i);
                    paintedReturnColumns.Add(x);
                }
            }
        }

        bool DryReturn(int x,int y)
        {
            var tile=Tile(x,y);
            return HilltopDry(tile) && !IsRamp(y*w+x) && !tile.Molten && !tile.CliffOpening && tile.NativeGrade==null;
        }
    }
}
