using System.Numerics;

namespace StardewPBR;

internal static class PublicScenery
{
    internal readonly record struct WoodPart(Design Design,int X,int Y,int Width,int Height,int First)
    {
        internal bool Match(int x,int y,int index)=>
            (uint)x<Width && (uint)y<Height && index==First+x+y*25;
    }

    internal static readonly WoodPart[] Ruins=
    {
        new(Design.MapWoodsShrine,8,5,2,3,1090),
        new(Design.MapWoodsColumn,7,5,1,2,1021),
        new(Design.MapWoodsColumn,13,9,1,2,1021),
        new(Design.MapWoodsColumn,6,12,1,2,1021),
        new(Design.MapWoodsBrokenColumn,5,8,1,3,997),
        new(Design.MapWoodsFallenColumn,11,6,3,1,1071)
    };

    internal static bool IsModel(Design design)=>
        design is Design.MapTownFountain or Design.MapWoodsShrine or Design.MapWoodsColumn or
            Design.MapWoodsBrokenColumn or Design.MapWoodsFallenColumn;

    // The basin's fixed stone edge is contiguous. The middle cells are
    // splash tiles drawn from a separate row of the same seasonal atlas.
    internal static bool FountainTile(int x,int y,int index)
    {
        if((uint)x>=5 || (uint)y>=6)return false;
        if(y==0)return x==2 && index==1071;
        if(y>=4)return index==1136+x+(y-4)*32;
        return (x,y) switch
        {
            (1,1)=>index is >=1037 and <=1039,
            (2,1)=>index is >=1201 and <=1206,
            (3,1)=>index is 1043 or 1070 or 1101 or 1102,
            (1 or 3,2)=>index==1072+x || index is >=1265 and <=1270,
            (2,3)=>index is 1106 or >=1265 and <=1270,
            (2,2)=>index is >=1233 and <=1238,
            _=>index==1040+x+(y-1)*32
        };
    }

    internal static Vector2 FountainWall(Proxy proxy,Vector3 point,float level)
    {
        var sprite=proxy.Art;
        float z=Math.Clamp((point.Z-level)/(sprite.Height*.25f),0,1);
        float run=MathF.Abs(point.X+point.Y-proxy.Front-level)%24;
        float along=1-MathF.Abs(1-run/12);
        return new(sprite.X+sprite.Width*(.26f+.32f*along),
            sprite.Y+sprite.Height*(.94f-.14f*z));
    }
}

internal sealed partial class Builder
{
    // Points on the outer toe and the back rim in the native 76×87
    // fountain. Measured in source-game units, with matching quarters.
    static readonly (float X,float Near,float Far)[] TownFountainOutline=
    {
        (0,16.25f,42.0f),(1.5f,13.25f,44.0f),(3.5f,11,47),
        (5.5f,9,49),(8.5f,7,52),(12.5f,5,54.25f),
        (16.5f,3,56.5f),(20.5f,1.1f,58.0f),(28.5f,.1f,60),
        (38,0,61)
    };

    void TownFountain()
    {
        // Follow both painted contours. The lower front wall extends
        // to the actual toe, including the two short straight sides.
        const int width=76;
        const int count=2*(width+1);
        (float X,float Depth) RimPoint(int i)
        {
            i%=count;
            bool far=i>width;
            int x=far?count-1-i:i;
            float folded=Math.Min(x,width-x);
            var a=TownFountainOutline[0];
            for(int k=1;k<TownFountainOutline.Length;k++)
            {
                var b=TownFountainOutline[k];
                if(folded<=b.X)
                {
                    float t=(folded-a.X)/(b.X-a.X);
                    float start=far?a.Far:a.Near,end=far?b.Far:b.Near;
                    return(x,start+t*(end-start));
                }
                a=b;
            }
            return(x,far?61:0);
        }
        Vector3 Ring(int i,float radius,float z)
        {
            var (x,d)=RimPoint(i);
            return P(38+radius*(x-38),30.5f+radius*(d-30.5f),z);
        }
        const float coping=17.4f,water=13.2f;
        var up=Vector3.UnitZ;
        for(int i=0;i<count;i++)
        {
            var a=Ring(i,1,0);var b=Ring(i+1,1,0);
            var c=Ring(i+1,1,3.75f);var d=Ring(i,1,3.75f);
            var e=Ring(i+1,1,coping);var f=Ring(i,1,coping);
            var g=Ring(i+1,.89f,coping);var h=Ring(i,.89f,coping);
            var j=Ring(i+1,.89f,water);var k=Ring(i,.89f,water);
            var radial=(c+d)*.5f-P(38,30.5f,3.75f);
            Quad(a,b,c,d,radial);Quad(d,c,e,f,radial);
            Quad(f,e,g,h,up);Quad(h,g,j,k,-radial);
            Tri(P(38,30.5f,water),k,j,up);
            Tri(P(38,30.5f,0),b,a,-up);
        }
        Turn(38,30,7.5f,7,24,(water,1),(17,1),(20,.74f),(24,.55f),(27,.84f),(29,.72f),
            (34,.42f),(39,.6f),(42,.45f),(45,.77f),(49,.62f),(52,.37f),(54,.42f),(55.7f,.18f));
        for(int axis=0;axis<4;axis++)
        {
            float dx=MathF.Cos(axis*MathF.PI/2),dy=MathF.Sin(axis*MathF.PI/2);
            var source=P(38+dx*4,30+dy*4,45);
            TownRod(source,source+new Vector3(dx*3,-dy*3,0),1.9f,1.2f);
            Vector3 Jet(float t)=>source+new Vector3(13*dx*t,-13*dy*t,21*t*(1-t)-(45-water)*t*t);
            int firstJet=faces.Count;
            for(int i=0;i<12;i++)TownRod(Jet(i/12f),Jet((i+1)/12f),.48f,.48f);
            // Water jets are visible in orbit, while the stone pillar
            // and metal nozzles provide the opaque casting surfaces.
            transparentFaces??=new();
            for(int i=firstJet;i<faces.Count;i++)transparentFaces.Add(i);
        }
    }

    void WoodsRuins(Design design)
    {
        if(design==Design.MapWoodsShrine)
        {
            Box(2,30,1,17,0,5);
            Box(5,27,3,16,5,12);
            Turn(16,10,10,7,16,(9,1),(15,.95f),(21,.8f),(28,.58f),(31,.33f));
            Turn(16,10,6,5,14,(27,.56f),(31,1),(36,.9f),(39,.50f));
            Box(11,21,2,7,16,23);
            return;
        }
        if(design==Design.MapWoodsFallenColumn)
        {
            const int sides=16;
            Vector3 End(int i,bool right)
            {
                float angle=i*MathF.Tau/sides;
                float x=right?47-(i%3)*.7f:1+(i%3)*.5f;
                return P(x,7+6*MathF.Cos(angle),5.5f+5.4f*MathF.Sin(angle));
            }
            for(int i=0;i<sides;i++)
            {
                var a=End(i,false);var b=End(i+1,false);
                var c=End(i+1,true);var d=End(i,true);
                Quad(a,b,c,d,(a+b)*.5f-P(0,7,5.5f));
                Tri(P(1,7,5.5f),a,b,-Vector3.UnitX);
                Tri(P(47,7,5.5f),d,c,Vector3.UnitX);
            }
            return;
        }
        bool broken=design==Design.MapWoodsBrokenColumn;
        Turn(8,6,7.5f,5.5f,12,(0,.76f),(2,1),(5,1),(7,.68f));
        Turn(8,6,5.5f,4.4f,12,(5,.81f),(8,1),(broken?31:21,.83f),
            (broken?34:23,1),(broken?36:25,.8f));
    }
}
