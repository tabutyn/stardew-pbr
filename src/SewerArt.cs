using System.Numerics;

namespace StardewPBR;

internal static class SewerArt
{
    internal const int Columns=8;
    internal static bool Sheet(string name)=>name.Replace((char)92,'/').Equals("maps/sewertiles",StringComparison.OrdinalIgnoreCase);
    internal static bool Native(Func<int,int,int> walls)=>walls(7,20)==86 && walls(8,20)==87 &&
        walls(3,16)==76 && walls(16,10)==21;
    internal static bool Channel(int index)=>index is >=56 and <=59 or 64 or 69 or 70;
    internal static bool WaterInk(int red,int green,int blue,int alpha)=>
        alpha>=128 && red<=6 && green>=65 && blue<=55;
    internal static bool Masonry(int tile)=>tile is >=8 and <=12 or >=16 and <=20 or >=24 and <=31 or
        35 or 36 or 43 or 44 or 48 or 49 or >=51 and <=55 or >=60 and <=62 or 65 or 66 or
        67 or 68 or 71 or 80 or 82 or 83 or 85;
    internal static bool Model(Design design)=>design is Design.MapSewerGrate or Design.MapSewerIdol or Design.MapSewerArch or
        Design.MapSewerLadder or Design.MapSewerSconce or Design.MapSewerCap;

    internal static bool Tile(Design design,int x,int y,int tile)=>design switch
    {
        Design.MapSewerGrate=>(uint)x<2 && (uint)y<2 && tile==37+x+8*y,
        Design.MapSewerIdol=>(uint)x<2 && (uint)y<2 && tile==78+x+8*y,
        Design.MapSewerArch=>(uint)x<3 && (y==0 && tile==75+x || y==1 && x!=1 && tile==83+x ||
            y==2 && x!=1 && tile==72+x || y==3 && x!=1 && tile==80+x),
        Design.MapSewerLadder=>x==0 && (uint)y<3 && tile==5+8*y,
        Design.MapSewerSconce=>x==0 && y==0 && tile is 3 or 72 or 74,
        Design.MapSewerCap=>x==0 && (y,tile) is (0,14) or (1,22),
        _=>false
    };

    internal static bool Ink(Design design,int u,int v,int r,int g,int b)
    {
        if((r|g|b)==0)return false;
        return design switch
        {
            Design.MapSewerLadder=>r>=150 || u%16 is (2 or 3 or 12 or 13) && r>=68,
            Design.MapSewerSconce=>u%16 is >=3 and <=12 && v%16 is >=3 and <=13 && r>=91,
            Design.MapSewerCap=>u%16 is >=1 and <=14 && v%16>1 && (r<68 || g-b>20),
            _=>true
        };
    }
}

internal sealed partial class Builder
{
    void MapSewerGrate()
    {
        const float center=16,outer=14,inner=10.6f;
        for(int i=0;i<24;i++)
        {
            Vector3 Rim(int n,float r,float d)
            {
                float a=n*MathF.Tau/24;
                return P(center+r*MathF.Cos(a),d,center+r*MathF.Sin(a));
            }
            var a=Rim(i,outer,4);var b=Rim(i+1,outer,4);
            var c=Rim(i+1,inner,4);var d=Rim(i,inner,4);
            var inset=new Vector3(0,-3,0);
            Quad(a,b,c,d,Vector3.UnitY);
            Quad(d+inset,c+inset,b+inset,a+inset,-Vector3.UnitY);
            Quad(a,a+inset,b+inset,b,a+b-P(center,4,center)*2);
            Quad(d,c,c+inset,d+inset,P(center,4,center)*2-d-c);
        }
        foreach(float x in new[]{9.4f,13.3f,18.7f,22.6f})
        {
            float height=MathF.Sqrt(inner*inner-(x-center)*(x-center));
            Box(x-.75f,x+.75f,4.8f,6.4f,center-height,center+height);
        }
    }

    void MapSewerIdol()
    {
        Turn(16,8,14,8,20,(0,.92f),(2,1),(7,1),(9,.87f));
        Turn(16,9,11,6.5f,18,(8,.85f),(10,1),(16,.86f),(22,.6f));
        Turn(16,8,6,5.5f,16,(20,.7f),(23,1),(29,.83f),(31,.32f));
        Box(5,10,1,8,7,11);
        Box(22,27,1,8,7,11);
    }

    void MapSewerArch()
    {
        Box(1,11,6,17,0,45);
        Box(37,47,6,17,0,45);
        for(int i=0;i<12;i++)
        {
            Vector3 Rim(int n,float rx,float rz,float d)
            {
                float a=n*MathF.PI/12;
                return P(24+rx*MathF.Cos(a),d,44+rz*MathF.Sin(a));
            }
            var a=Rim(i,22,18,7);var b=Rim(i+1,22,18,7);
            var c=Rim(i+1,13,12,7);var d=Rim(i,13,12,7);
            var inset=new Vector3(0,-8,0);
            Quad(a,b,c,d,Vector3.UnitY);
            Quad(d+inset,c+inset,b+inset,a+inset,-Vector3.UnitY);
            Quad(a,a+inset,b+inset,b,Vector3.UnitZ);
            Quad(d,c,c+inset,d+inset,-Vector3.UnitZ);
        }
        Box(0,11,3,15,15,23);
        Box(37,48,3,15,15,23);
    }

    void MapSewerLadder()
    {
        Box(2,4,4,7,0,44);
        Box(12,14,4,7,0,44);
        for(int z=4;z<44;z+=7)Box(4,12,3,6,z,z+1.5f);
    }

    void MapSewerSconce()
    {
        Box(6,10,6,9,2,13);
        Turn(8,5,4,3.7f,14,(4,.48f),(6,1),(11,.8f),(13,.38f));
    }

    void MapSewerCap()=>Turn(8,6,5,4.5f,14,(0,.75f),(3,.85f),(7,1),(11,.73f),(22,.62f),(25,1),(27,.62f));
}
