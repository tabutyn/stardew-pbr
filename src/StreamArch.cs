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

internal sealed partial class Survey
{
    void DrawStreamArchRoof(Terrain land,MapWindow area,int left,int right,Func<int,(int Row,float Height)> read)
    {
        int first=Math.Max(left,area.X),last=Math.Min(right-1,area.X+w);
        for(int col=first;col<last;col++)
        {
            var (westRow,a)=read(col);
            var (eastRow,b)=read(col+1);
            if(a<12 || b<12 || westRow<area.Y || eastRow<area.Y ||
                westRow>=area.Y+h || eastRow>=area.Y+h)continue;
            int x=col-area.X;
            if(land.Edited((westRow-area.Y)*w+x))continue;
            var west=new Vector3(x,westRow+a-area.Y,a);
            var east=new Vector3(x+1,eastRow+b-area.Y,b);
            var recess=new Vector3(0,-StreamArch.Depth,0);
            var normal=Vector3.Normalize(new Vector3(b-a,0,-1));
            Quad(west,east,east+recess,west+recess,normal,unpainted:true,rockSide:true);
        }
    }
}
