using System.Numerics;

namespace StardewPBR;

internal static class SwampArt
{
    internal static bool Sheet(string name)=>
        name.Replace((char)92,'/').Equals("Maps/witchSwampTiles",StringComparison.OrdinalIgnoreCase);

    internal static bool Model(Design design)=>design is
        Design.MapSwampHut or Design.MapSwampTree or Design.MapSwampSapling or
        Design.MapWitchShrineLeft or Design.MapWitchShrineCenter or Design.MapWitchShrineRight or Design.MapWitchCauldron;

    internal static bool HutSheet(string name)=>
        name.Replace((char)92,'/').Equals("Maps/WitchHutTiles",StringComparison.OrdinalIgnoreCase);

    internal static bool ShoreTile(int index)=>index is >=0 and <32 and not (14 or 22);

    // Plant tile art includes painted blue water around the stems,
    // roots and draped leaves, even where the source alpha is opaque.
    internal static bool PlantInk(byte red,byte green,byte blue) =>
        blue<=red+8 || blue<=green+5;

    internal static bool HutTile(int x,int y,int index)=>
        (uint)x<7 && (y switch
        {
            >=0 and <=5=>index==80+x+8*y || y==3 && index==80+x,
            6=>x==3 && index==111,
            _=>false
        });

    internal static bool TreeTile(int x,int y,int index)=>
        (uint)x<2 && (uint)y<5 && index==38+x+8*y;

    internal static bool SaplingTile(int x,int y,int index)=>
        x==0 && (y==0 && index==14 || y==1 && index==22);

    internal static Vector2 OrbitPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,z=point.Z-level,d=proxy.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        if(proxy.Art.Design==Design.MapSwampHut && z>36 && normal.Y<.3f &&
           !(x is >=6 and <=17 && d>44 && z>48))
            return At(24+MathF.Abs(x+d*.5f)%64,18+MathF.Abs(d-z)%19);
        if(proxy.Art.Design==Design.MapSwampTree && (normal.Y<.10f || MathF.Abs(normal.X)>.65f))
        {
            if(z is >=12 and <=45)return At(13+MathF.Abs(d)%6,Math.Clamp(74-z,30,57));
            if(z>48)return At(9+MathF.Abs(x+d)%13,5+MathF.Abs(d-z)%17);
        }
        return uv;
    }

    internal static bool ShrineTile(Design design,int x,int y,int index)=>design switch
    {
        Design.MapWitchShrineLeft=>(uint)x<2 &&
            (y==0 && x==0 && index==74 || y is >=1 and <=3 && index==74+x+8*y),
        Design.MapWitchShrineCenter=>y switch
        {
            0=>x==1 && index==108,
            1=>(uint)x<3 && index==115+x,
            2=>x==1 && index==124,
            _=>false
        },
        Design.MapWitchShrineRight=>(uint)x<2 &&
            (y==0 && x==0 && index==72 || y is >=1 and <=3 && index==72+x+8*y),
        Design.MapWitchCauldron=>(uint)x<2 && (uint)y<2 && index==70+x+8*y,
        _=>false
    };
}

internal sealed partial class Builder
{
    void MapSwampHut()
    {
        SwampWalls(112,14,65,13,36);
        // Moss overhangs the rounded stone course. The upper crown is
        // domed, with a short flue on the rear-left shoulder.
        Turn(56,37,55,32,22,(31,.82f),(36,1),(49,.97f),(60,.82f),(69,.58f),(76,.08f));
        Box(7,16,49,57,48,64);
        Box(6,17,47,60,63,68);
        Box(48,64,0,11,0,4);
        Box(48,64,5,16,4,8);
        Box(48,64,10,19,8,12);
    }

    void SwampWalls(float width,float front,float back,float radius,float height)
    {
        // The middle of the facade is straight. Only the masonry ends
        // turn around to the sides and back.
        var ring=new List<Vector3>();
        var center=P(width/2,(front+back)/2,0);
        for(int quadrant=0;quadrant<4;quadrant++)
        {
            float x=quadrant is 0 or 3?width-radius:radius;
            float d=quadrant<2?front+radius:back-radius;
            for(int step=0;step<=3;step++)
            {
                float angle=-(quadrant*3+step)*MathF.PI/6;
                var point=new Vector3(x+radius*MathF.Cos(angle),-d-radius*MathF.Sin(angle),0);
                ring.Add(point);
            }
        }
        var up=new Vector3(0,0,height);
        for(int i=0;i<ring.Count;i++)
        {
            var a=ring[i];var b=ring[(i+1)%ring.Count];
            Quad(a,b,b+up,a+up,(a+b)*.5f-center);
            Tri(center+up,a+up,b+up,Vector3.UnitZ);
            Tri(center,b,a,-Vector3.UnitZ);
        }
    }

    void MapSwampTree(bool young)
    {
        float x=young?8:16,d=young?5:12;
        if(young)
        {
            Turn(x,d,2.3f,2f,10,(0,.9f),(6,1),(17,.8f),(22,.57f));
            Turn(x,d,7.5f,4.5f,14,(18,.66f),(21,1),(25,.89f),(28,.32f));
            SwampRoots(x,d,3,4);
            return;
        }
        Turn(x,d,6,5.5f,12,(0,1),(12,.91f),(21,.70f),(43,.61f),(58,.75f),(65,.6f));
        Turn(x,d,14,11,18,(49,.54f),(53,.91f),(62,1),(70,.87f),(74,.36f));
        SwampRoots(x,d,6,13);
    }

    void MapWitchShrine(bool center,bool right)
    {
        float x=center?24:right?17:14;
        float height=center?38:46;
        Turn(x,9,center?12:13,8.5f,12,(0,.88f),(2,1),(5,1),(6,.83f));
        Box(x-6,x+6,7,17,5,height);
        Box(x-7,x+7,6,18,height-4,height);
        if(center)
        {
            Box(6,42,8,13,20,25);
            Box(3,11,7,14,23,28);
            Box(37,45,7,14,23,28);
        }
        else
        {
            float outer=right?28:5;
            Turn(outer,11,4,4,10,(28,.6f),(35,1),(40,.8f),(43,.4f));
        }
    }

    void MapWitchCauldron()
    {
        const int sides=18;
        (float Z,float Radius)[] rings={(0,.51f),(4,.82f),(11,1),(19,.93f),
            (21,.97f),(21,.76f),(15,.71f),(8,.42f)};
        Vector3 Rim(int i,int j)
        {
            float angle=i*MathF.Tau/sides;
            return P(16+15*rings[j].Radius*MathF.Cos(angle),
                9.5f+9*rings[j].Radius*MathF.Sin(angle),rings[j].Z);
        }
        for(int i=0;i<sides;i++)
        {
            for(int j=1;j<rings.Length;j++)
            {
                var a=Rim(i,j-1);var b=Rim(i+1,j-1);var c=Rim(i+1,j);var d=Rim(i,j);
                var n=j==5?Vector3.UnitZ:(a+b)*.5f-P(16,9.5f,a.Z);
                Quad(a,b,c,d,j>5?-n:n);
            }
            Tri(P(16,9.5f,0),Rim(i+1,0),Rim(i,0),-Vector3.UnitZ);
            int last=rings.Length-1;
            Tri(P(16,9.5f,rings[last].Z),Rim(i,last),Rim(i+1,last),Vector3.UnitZ);
        }
    }

    void SwampRoots(float x,float d,int count,float reach)
    {
        var center=P(x,d,0);
        for(int i=0;i<count;i++)
        {
            float angle=i*MathF.Tau/count+.18f;
            var along=new Vector3(MathF.Cos(angle),.74f*MathF.Sin(angle),0);
            var side=new Vector3(-along.Y,along.X,0)*reach*.17f;
            var toe=center+along*reach;
            var inner=center+along*(reach*.21f);
            var rise=new Vector3(0,0,reach*.72f);
            var a=inner-side;var b=inner+side;
            var c=toe+side*.37f;var e=toe-side*.37f;
            Quad(a+rise,b+rise,c,e,Vector3.UnitZ);
            Tri(a,e,a+rise,-side);
            Tri(b,b+rise,c,side);
            Quad(a,e,c,b,-Vector3.UnitZ);
        }
    }
}
