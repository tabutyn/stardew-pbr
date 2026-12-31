using System.Numerics;

namespace StardewPBR;

internal static class IceFestivalArt
{
    internal const string Merchant="Shop Festival_FestivalOfIce_TravelingMerchant";

    internal static bool Native(bool shop,int archTop,int standBase)=>
        shop && archTop==877 && standBase==1006;

    internal static bool Model(Design design)=>design is Design.MapIceDome or Design.MapIceMerchant or
        Design.MapIceMermaid or Design.MapIceWizard or Design.MapIceCastle or Design.MapIceSnowman or Design.MapIceSnowPile or
        Design.MapIceStand;

    internal static bool Tile(Design model,int x,int y,int index)=>model switch
    {
        Design.MapIceDome=>index==704+x+32*y,
        Design.MapIceMerchant=>y==0?index==877+x:
            y<4?index==909+x+32*(y-1):x<3 && index==1005+x,
        Design.MapIceStand=>y==0?x>=1 && index==979+x:index==1011+x,
        Design.MapIceMermaid=>index==708+x+32*y,
        Design.MapIceWizard=>index==710+x+32*y,
        Design.MapIceCastle=>index==712+x+32*y,
        Design.MapIceSnowman=>y==0?index is 804 or 805 or 807:index is 836 or 837 or 839,
        Design.MapIceSnowPile=>index==806+32*y,
        _=>false
    };

    internal static bool FishingSurface(int index)=>index is 905 or 906 or 937 or 938;

    internal static Vector2 OrbitPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 projected)
    {
        if(proxy.Art.Design is not (Design.MapIceDome or Design.MapIceMerchant) || normal.Y>.18f)
            return projected;
        float x=point.X-proxy.Art.X,d=proxy.Front+level-point.Y,z=point.Z-level;
        float u=16+Math.Clamp((x-32)*.37f+(d-27)*.24f,-13,30);
        float v=12+Math.Clamp((42-z)*.62f,0,24);
        return new(proxy.Art.X+u,proxy.Art.Y+v);
    }
}

internal sealed partial class Builder
{
    void MapIceDome(bool merchant)
    {
        // Build a double-walled dome in measured courses. Leave out the
        // front wedge only where the entrance or serving hatch is open.
        const int sectors=24;
        (float Z,float Radius)[] rings={(0,1),(6,1),(17,.94f),(25,.87f),(33,.73f),(42,.47f),(46,.14f),(47,0)};
        bool Open(int sector,int ring)=>(sector is >=16 and <=19) &&
            (merchant?ring is 2 or 3:ring<=3);
        Vector3 At(int sector,int ring,bool inner)
        {
            float a=sector*MathF.Tau/sectors;
            var (z,radius)=rings[ring];
            float scale=inner?.87f:1;
            return P(32+31*radius*scale*MathF.Cos(a),
                27+26*radius*scale*MathF.Sin(a),inner?Math.Max(0,z-3):z);
        }
        for(int j=0;j<rings.Length-1;j++)
        for(int i=0;i<sectors;i++)
        {
            if(Open(i,j))continue;
            int next=(i+1)%sectors,previous=(i+sectors-1)%sectors,k=j+1;
            var a=At(i,j,false);var b=At(next,j,false);var c=At(next,k,false);var d=At(i,k,false);
            var aa=At(i,j,true);var bb=At(next,j,true);var cc=At(next,k,true);var dd=At(i,k,true);
            var n=Vector3.Normalize((a+b+c+d)*.25f-P(32,27,0));
            Quad(a,b,c,d,n);
            Quad(aa,dd,cc,bb,-n);
            if(j==0 || Open(i,j-1))Quad(a,aa,bb,b,-Vector3.UnitZ);
            if(Open(i,k))Quad(d,c,cc,dd,Vector3.UnitZ);
            if(Open(previous,j))Quad(a,d,dd,aa,-Vector3.UnitX);
            if(Open(next,j))Quad(b,bb,cc,c,Vector3.UnitX);
        }
        if(merchant)Box(19,45,0,8,14,18);
    }

    void MapIceSculpture(Design design)
    {
        Turn(16,10,15,9.4f,16,(0,.83f),(3,1),(8,.92f));
        if(design==Design.MapIceMermaid)
        {
            Turn(13,11,10,6.7f,12,(7,.88f),(12,1),(16,.78f),(22,.42f));
            Turn(19,11,7,6,12,(14,.68f),(20,1),(26,.65f),(31,.44f));
            Turn(22,11,5.3f,4.8f,12,(29,.75f),(32,1),(39,.78f),(42,.40f));
        }
        else if(design==Design.MapIceWizard)
        {
            Turn(16,10,11,7.5f,16,(7,.72f),(13,.96f),(23,1),(30,.64f));
            Turn(16,10,9.5f,7,16,(27,.55f),(31,.98f),(34,1),(44,.08f));
        }
        else
        {
            Box(5,27,3,17,7,21);
            Box(5,13,4,16,14,37);
            Box(13,20,8,18,19,42);
            Box(21,29,3,13,12,31);
            foreach(int x in new[]{5,9,13,17,22,27})
                Box(x,x+2,5,9,19,x is 13 or 17?44:33);
        }
    }

    void MapIceStand()
    {
        Box(2,7,3,12,0,17);Box(25,30,3,12,0,17);
        Box(2,30,1,13,14,19);
        Box(7,22,5,12,17,27);
    }

    void MapIceSnowman(bool pile)
    {
        Turn(8,6,6.8f,5.1f,12,(0,.55f),(2,.90f),(8,1),(12,.55f));
        Turn(8,6,4.2f,3.7f,12,(10,.62f),(13,1),(18,.84f),(21,.3f));
        if(!pile)Turn(8,6,4.6f,3.8f,12,(20,.66f),(21,1),(24,.78f),(27,.65f));
    }
}
