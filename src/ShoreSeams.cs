using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly record struct ShoreSeam(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal);
    internal ShoreSeam[] ShoreSeams {get;private set;}=Array.Empty<ShoreSeam>();

    // The sides share their projected pixel edge. The two world edges
    // can still separate when one part is a fitted shoreline tile.
    internal (Vector3 Top,Vector3 Bottom) GroundEdge(int i,int x,int y,float side)
    {
        float TiltedRow(int j)=>j/w+.5f+Bed(j)+side*Slope(j);
        if(HasCorners(i))
        {
            var cell=Corners(i);
            float head=side<0?cell.A:cell.B,foot=side<0?cell.D:cell.C;
            return (new(x,y+head,head),new(x,y+1+foot,foot));
        }
        if(Traced(i) || IsRamp(i))
        {
            var edge=Edges(i);
            return (new(x,y+edge.Top+side*CrossSlope(i),edge.Top),
                new(x,y+1+edge.Bottom+side*CrossSlope(i+w),edge.Bottom));
        }
        if(IsFace(i))
        {
            float z0=Level(i%w,y),row=TiltedRow(i);
            return (new(x,row,z0+1),new(x,row,z0));
        }
        float z=Bed(i);
        float top=y>0 && Slope(i-w)!=0?TiltedRow(i-w):y+z;
        float bottom=y+1<h && Slope(i+w)!=0?TiltedRow(i+w):y+z+1;
        return (new(x,top,z),new(x,bottom,z));
    }

    internal (Vector3 Top,Vector3 Bottom) ShoreEdge(int i,int edgeX,int row,float side)
    {
        int col=i%w;
        if(CoastAt(col,row) is not { } shore)return GroundEdge(i,edgeX,row,side);
        var cell=shore.Sample(col%16,row%16);
        int level=ShoreLevel(col,row);
        float head=(side<0?cell.A:cell.B)+level,foot=(side<0?cell.D:cell.C)+level;
        return (new(edgeX,row+head,head),new(edgeX,row+1+foot,foot));
    }

    void FitShoreSeams(bool forest=false)
    {
        var panels=new List<ShoreSeam>();
        bool backdrop=HasOrbitBackdrop;
        for(int j=0;j<tiles.Length;j++)
        {
            bool caldera=tiles[j].CalderaLava || j%columns>0 && tiles[j-1].CalderaLava ||
                j>=columns && tiles[j-columns].CalderaLava;
            // CoastAt is constant across a tile. Only visit Forest tiles
            // with a fitted/unfitted boundary to the west or north.
            bool forestEdge=forest && coast!=null &&
                (j%columns>0 && (coast[j]!=null)!=(coast[j-1]!=null) ||
                 j>=columns && (coast[j]!=null)!=(coast[j-columns]!=null));
            if(!forestEdge && !tiles[j].MeadowCreek && !tiles[j].FourCornersPond && !caldera)continue;
            int left=j%columns*16,top=j/columns*16;
            int right=Math.Min(w,left+16),bottom=Math.Min(h,top+16);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
                Join(x,y);
        }
        ShoreSeams=panels.ToArray();

        void Join(int x,int y)
        {
            int i=y*w+x;
            if(Edited(i) || backdrop && OrbitBackdropAt(x,y))return;
            bool fit=CoastAt(x,y)!=null;
            if(x>0 && fit!=(CoastAt(x-1,y)!=null) && !Edited(i-1) &&
                (!backdrop || !OrbitBackdropAt(x-1,y)))
            {
                var (a,b)=ShoreEdge(i-1,x,y,.5f);
                var (c,d)=ShoreEdge(i,x,y,-.5f);
                if(a!=c || b!=d)panels.Add(new(a,c,d,b,a.Z+b.Z>c.Z+d.Z?Vector3.UnitX:-Vector3.UnitX));
            }
            if(y==0 || fit==(CoastAt(x,y-1)!=null) || Edited(i-w) ||
                backdrop && OrbitBackdropAt(x,y-1))return;
            var (_,a0)=ShoreEdge(i-w,x,y-1,-.5f);
            var (_,b0)=ShoreEdge(i-w,x+1,y-1,.5f);
            var (d0,_)=ShoreEdge(i,x,y,-.5f);
            var (c0,_)=ShoreEdge(i,x+1,y,.5f);
            var n=Vector3.Cross(c0-a0,d0-b0);
            if(n.LengthSquared()>0)panels.Add(new(a0,b0,c0,d0,Vector3.Normalize(n.Z<0?-n:n)));
        }
    }

    void WriteShoreSeamFloor(int first,int end)
    {
        foreach(var seam in ShoreSeams)
        {
            Stamp(seam.A,seam.B,seam.C);
            Stamp(seam.A,seam.C,seam.D);
        }

        void Stamp(Vector3 a,Vector3 b,Vector3 c)
        {
            Vector3 ab=b-a,ac=c-a;
            float det=ab.X*ac.Y-ab.Y*ac.X;
            if(MathF.Abs(det)<.0001f)return;
            int x0=Math.Max(first,(int)MathF.Floor(MathF.Min(a.X,MathF.Min(b.X,c.X))));
            int x1=Math.Min(end,(int)MathF.Ceiling(MathF.Max(a.X,MathF.Max(b.X,c.X))));
            int y0=Math.Max(0,(int)MathF.Floor(MathF.Min(a.Y,MathF.Min(b.Y,c.Y))));
            int y1=Math.Min(h,(int)MathF.Ceiling(MathF.Max(a.Y,MathF.Max(b.Y,c.Y))));
            for(int y=y0;y<y1;y++)
            for(int x=x0;x<x1;x++)
            {
                float u=x+.5f-a.X,v=y+.5f-a.Y;
                float s=(u*ac.Y-v*ac.X)/det,t=(ab.X*v-ab.Y*u)/det;
                if(s<-.0001f || t<-.0001f || s+t>1.0001f)continue;
                int i=y*w+x;
                short z=(short)MathF.Floor(a.Z+s*ab.Z+t*ac.Z);
                // Zero is also the default for an uncovered shadow
                // column. Preserve a real flat surface over the join.
                bool gap=floor[i]==0 && z<0 && (CoastAt(x,y) is { } shore
                    ?shore.Floor(x%16,y%16)!=0
                    :IsFace(i) || Height(i)!=0 || Tile(x,y) is {Water:true} or {CalderaLava:true});
                if(gap || z>floor[i])floor[i]=z;
            }
        }
    }
}
