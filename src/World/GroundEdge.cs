using System.Numerics;

namespace StardewPBR;

internal sealed partial class Terrain
{
    // The sides share their projected pixel edge. The two world edges
    // can still separate when one part is a fitted shoreline tile.
    internal (Vector3 Top,Vector3 Bottom) GroundEdge(int i,int x,int y,float side)
    {
        float TiltedRow(int j)=>j/w+.5f+Bed(j)+side*Slope(j);
        // A lighting tangent is not an edge of the fitted triangle.
        // Sample its actual knots, including a tile split by a cliff.
        int col=i%w;
        if(coast!=null && BankSurface(col,y) is {Fitted:true} bank && !Plank(i) && !Instanced(col,y))
        {
            int u=x-(col&~15),v=y&15,lift=ShoreLevel(col,y);
            float a=bank.Corner(u,v)+lift,b=bank.Corner(u,v+1)+lift;
            return (new(x,y+a,a),new(x,y+1+b,b));
        }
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
}
