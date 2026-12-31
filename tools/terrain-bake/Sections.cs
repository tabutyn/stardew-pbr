using StardewPBR;
using static StardewPBR.DesertCliff;
using static StardewPBR.Terrain;
using static StardewPBR.Section;

// Art boundaries for compound pieces live only in the authoring tool.
// Divide a continuous asset into indexable, reusable 16x16 sections.
// A rear stencil omits pixels before the silhouette without stretching it.
static class Sections
{
    internal static IEnumerable<(SpriteKey Address,BankCell[] Cells)> Bake()
    {
        foreach(var (name,width,height) in new (string,int,int)[]{
            (Tall,1,7),(Low,1,3),(Straight,1,4),(Approach,1,4),
            (Ridge,47,24),(Lagoon,43,15),(Butte,10,12)})
        for(int j=0;j<height;j++)
        for(int i=0;i<width;i++)
        {
            var cells=new BankCell[256];
            for(int k=0;k<256;k++)
            {
                int x=i*16+k%16,y=j*16+k/16;
                if(name==Butte && y+512+.5f<MesaRear(x+MesaLeft+.5f))continue;
                float Z(int u,int v)=>name switch {
                    Tall=>TunnelArt.Height(TunnelArt.North,v),
                    Low=>TunnelArt.Height(TunnelArt.South,TunnelArt.SouthTop+v),
                    Straight=>Math.Clamp(FossilRise-v,0,FossilRise),
                    Approach=>FossilApproach(ApproachStart+v),
                    Ridge=>Math.Clamp(NorthToe(x<WestLipX && u==WestLipX?x:u)-v,0,FossilRise),
                    Lagoon=>SouthHeight(SouthToe(64+u),SouthApproach+v),
                    Butte=>MesaHeight(MesaLeft+u,512+v),
                    _=>throw new InvalidDataException(name)
                };
                cells[k]=new(Z(x,y),Z(x+1,y),Z(x+1,y+1),Z(x,y+1));
            }
            if(cells.Any(c=>c.Center>0))yield return (At(name,i,j),cells);
        }
    }

    internal static float FossilApproach(float worldY)
    {
        float t=Math.Clamp((worldY-ApproachStart)/(FossilTop*16-ApproachStart),0,1);
        return FossilRise*t*t*(3-2*t);
    }

    // The flat courses share a toe. Two S-shaped painted runs join
    // the groups without a full-tile wall down every diagonal seam.
    static readonly (int X,int Y)[] northToe={
        (160,108),(285,108),(304,124),(333,124),(365,108),(376,108),(392,92),
        (413,92),(442,76),(651,76),(677,92),(701,104),(715,108),(736,124)
    };

    // The lagoon cuts back into the southern plateau. Its two side
    // returns turn steeply into a shorter inner wall behind the water.
    static readonly (int X,int Y)[] southToe={
        (64,956),(248,956),(264,949),(285,940),(343,940),(366,928),(384,924),(445,924),
        (455,916),(466,844),(558,844),(582,860),(610,876),(623,876),(639,952),(654,956),(752,956)
    };

    // The west shelf runs along the outside of the map then turns
    // into the diagonal above the cavern. The left strip has its own
    // toe and a real side face at the edge of the upper sand.
    static readonly (int X,int Y)[] westToe={
        (32,142),(44,140),(58,133),(75,125),(90,117),(109,108),(160,108)
    };
    internal const int WestLipX=32;
    internal static float NorthToe(float x)=>x<WestLipX?380:x<160?Toe(x,westToe):Toe(x,northToe);
    internal static float SouthToe(float x)=>Toe(x,southToe);

    static float Toe(float x,(int X,int Y)[] path)
    {
        for(int i=1;i<path.Length;i++)
        {
            var (right,end)=path[i];
            if(x>right)continue;
            var (left,start)=path[i-1];
            return start+(end-start)*Math.Clamp((x-left)/(right-left),0,1);
        }
        return path[^1].Y;
    }

    internal const int SouthApproach=45*16,SouthCrest=49*16;
    internal static float SouthHeight(float toe,float row)
    {
        if(row>=SouthCrest)return Math.Clamp(toe-row,0,FossilRise);
        float t=Math.Clamp((row-SouthApproach)/(SouthCrest-SouthApproach),0,1);
        return FossilRise*t*t*(3-2*t);
    }

    internal const int MesaLeft=30*16,MesaRight=40*16;
    static readonly (int X,int Y)[] mesaRear={
        (480,554),(494,532),(508,518),(531,516),(590,516),(611,520),(627,531),(640,562)
    };
    static readonly (int X,int Y)[] mesaToe={
        (480,667),(492,682),(507,684),(560,684),(593,681),(610,673),(626,668),(640,661)
    };

    internal static float MesaRear(float x)=>Toe(x,mesaRear);

    internal static float MesaHeight(float x,float row)
    {
        float edge=Math.Clamp(Math.Min(x-MesaLeft,MesaRight-x)/10,0,1);
        float high=FossilRise*edge*(2-edge);
        return Math.Clamp(Toe(x,mesaToe)-row,0,high);
    }
}
