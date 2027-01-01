namespace StardewPBR;

// Complete tile footprints in map pixels. Height includes the last corner
// so adjacent crops always evaluate exactly the same shared edge.
internal readonly record struct MeasuredCourse(MapWindow Bounds,Func<int,int,float> Height);

internal sealed partial class Terrain
{
    Dictionary<int,MeasuredCourse>? measured;

    // The support planner and the writer consume the same clipped cells.
    // A pass may yield to a ramp or a bank, but cannot claim more land.
    void PlanMeasuredCourses(Frame frame)
    {
        if(!frame.Reconstruction.Calibrated || frame.Profiles is not {MeasuredCourses.Count:>0} profiles)return;
        var area=frame.Area;
        HashSet<int>? ambiguous=null;
        foreach(var course in profiles.MeasuredCourses)
        {
            var b=course.Bounds;
            if(((b.X|b.Y|b.Width|b.Height)&15)!=0 || b.Width<=0 || b.Height<=0)
                throw new ArgumentException("Measured courses must cover whole tiles.");
            for(int y=Math.Max(b.Y,area.Y);y<Math.Min(b.Y+b.Height,area.Y+h);y+=16)
            for(int x=Math.Max(b.X,area.X);x<Math.Min(b.X+b.Width,area.X+w);x+=16)
            {
                int j=(y-area.Y)/16*columns+(x-area.X)/16;
                var tile=tiles[j];
                if(tile.Water || tile.Deck || tile.SurfaceZ!=null || tile.Material!=null || tile.NativeFlat ||
                    tile.NativeGrade!=null || tile.CliffOpening || tile.MineCeiling ||
                    frame.TerrainSprites?.HasAssignment(x/16,y/16)==true)continue;
                if(ambiguous?.Contains(j)==true)continue;
                if(!(measured??=new()).TryAdd(j,course))
                {
                    // Neither can own the overlap. Fall back to the map's
                    // own layer, regardless of profile registration order.
                    measured.Remove(j);
                    (ambiguous??=new()).Add(j);
                }
            }
        }
        if(measured is not {Count:>0}){measured=null;return;}
        reserved??=new bool[tiles.Length];
        foreach(int j in measured.Keys)reserved[j]=true;
    }

    void PlaceMeasuredCourses(MapWindow area)
    {
        if(measured==null)return;
        foreach(var (j,course) in measured)
        {
            int left=j%columns*16,top=j/columns*16;
            for(int y=top;y<Math.Min(h,top+16);y++)
            for(int x=left;x<Math.Min(w,left+16);x++)
            {
                int i=y*w+x;
                if(IsRamp(i) || Bank(i) || CoastAt(x,y)!=null)continue;
                int col=x+area.X,row=y+area.Y;
                var z=course.Height;
                var cell=new BankCell(z(col,row),z(col+1,row),z(col+1,row+1),z(col,row+1));
                bool wall=cell.Top-cell.Bottom>.62f ||
                    Math.Max(Math.Abs(cell.A-cell.B),Math.Abs(cell.D-cell.C))>1.2f;
                SurveyCell(x,y,cell,wall);
            }
        }
        measured=null;
    }
}
