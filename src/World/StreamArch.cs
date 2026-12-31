using System.Numerics;

namespace StardewPBR;

// The same outdoor atlas stamp spans the Mountain stream and the cove
// on southeast Ginger Island. Each site supplies its own face heights.
internal sealed class StreamArch
{
    internal const int Width=64,Height=64,Depth=12;
    readonly int left;
    readonly int[] roof=new int[Width];

    internal static bool Matches(Func<int,int,int> rock,int left,int top)
    {
        if(rock(left,top+3)!=1817 || rock(left+3,top+3)!=1820)return false;
        for(int y=0;y<3;y++)
        for(int x=0;x<4;x++)
            if(rock(left+x,top+y)!=1742+25*y+x)return false;
        return true;
    }

    internal StreamArch(int left,int top,Func<int,int,bool> stone)
    {
        this.left=left;
        for(int x=0;x<Width;x++)
        {
            int col=left+x;
            if(!stone(col,top))continue;
            int row=top+1;
            while(row<top+Height && stone(col,row))row++;
            if(row<top+Height)roof[x]=row;
        }
    }

    internal int RoofRow(int x)=>(uint)(x-left)<Width?roof[x-left]:0;
}

internal sealed partial class WorldAssembly
{
    void DrawStreamArchRoof(Terrain land,MapWindow area,int left,int right,Func<int,(int Row,float Height)> read)
    {
        int first=Math.Max(left,area.X),last=Math.Min(right,area.X+w);
        var recess=new Vector3(0,-StreamArch.Depth,0);
        Vector3? previous=null;
        for(int col=first;col<last;col++)
        {
            var (opening,height)=read(col);
            int x=col-area.X,y=opening-area.Y-1,i=y*w+x;
            if(height<=0 || (uint)y>=h || land.Edited(i)){previous=null;continue;}
            // Follow both bottom vertices of the last stone in this
            // column. Joining the centres of adjacent columns leaves
            // daylight at every step in the silhouette.
            var west=land.GroundEdge(i,x,y,-.5f).Bottom;
            var east=land.GroundEdge(i,x+1,y,.5f).Bottom;
            if(previous is { } p && Math.Abs(p.Z-west.Z)>.0001f)
                Quad(p,west,west+recess,p+recess,p.Z<west.Z?Vector3.UnitX:-Vector3.UnitX,
                    unpainted:true,rockSide:true);
            var normal=Vector3.Normalize(new Vector3(east.Z-west.Z,0,-1));
            Quad(west,east,east+recess,west+recess,normal,unpainted:true,rockSide:true);
            previous=east;
        }
    }
}
