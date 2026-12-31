using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class SeasonalFieldArt
{
    internal static bool Model(Design shape)=>Shell(shape).Width>0;

    internal static (int Width,int Depth) Shell(Design shape)=>shape switch {
        Design.Cane or Design.HookRight=>(16,5),
        Design.Canes or Design.RedCanes=>(16,13),
        Design.MixedCanes=>(16,16),
        Design.TallTorch=>(8,5),
        _=>default
    };
}

internal sealed partial class Builder
{
    void SeasonalField(Design shape)
    {
        switch(shape)
        {
            case Design.Cane:Cane(3.05f,1.65f,9.3f,28.25f,2.13f,6.55f,1);break;
            case Design.HookRight:Cane(13.15f,1.68f,9.7f,28.25f,2.14f,6.6f,-1);break;
            case Design.Canes:
                Cane(6.7f,9.65f,4.58f,10.28f,1.31f,2.75f,-1);
                Cane(6.7f,1.28f,4.05f,7.37f,1.2f,2.45f,-1);
                Cane(10.35f,5.5f,4.16f,7.9f,1.22f,2.55f,1);
                break;
            case Design.MixedCanes:
                Cane(5.48f,14.34f,4.29f,8.95f,1.15f,2.35f,-1);
                Cane(13.44f,11.45f,4.65f,7.25f,1.18f,2.15f,-1);
                Cane(6.57f,2.6f,4.66f,9.55f,1.2f,2.7f,-1);
                Cane(10.27f,1.22f,4.41f,7.35f,1.18f,2.45f,1);
                break;
            case Design.RedCanes:
                Cane(10.37f,11.4f,4.44f,7.3f,1.18f,2.22f,1);
                Cane(5.31f,2.65f,4.02f,9.29f,1.21f,2.6f,-1);
                Cane(13.18f,1.31f,4.58f,7.38f,1.17f,2.35f,-1);
                break;
            case Design.TallTorch:
                // Charred cup and shaft are solid. The brighter inner
                // flame still paints at depth and stays out of shadow rays.
                Turn(4,2.25f,1.55f,1.38f,14,(0,.81f),(.85f,1),(2.9f,.71f),
                    (12.4f,.71f),(13.65f,.93f),(14.55f,.83f));
                Turn(4,2.18f,3.75f,2.18f,18,(13.35f,.39f),(14.5f,.63f),(15.95f,.85f),
                    (17.5f,.90f),(18.67f,.89f),(19.25f,.85f),(19.25f,.59f),(17.85f,.48f));
                int flame=faces.Count;
                Turn(4.04f,2.08f,3.25f,1.45f,12,(17.55f,.57f),(18.65f,.87f),
                    (20.5f,1),(22.45f,.92f),(23.85f,.55f),(24.45f,.24f));
                transparentFaces??=new();
                for(int i=flame;i<faces.Count;i++)transparentFaces.Add(i);
                break;
        }
    }

    void Cane(float stem,float depth,float span,float height,float radius,float drop,int direction)
    {
        const int sides=12,turns=12;
        int end=turns+2;
        var spine=new Vector3[end+1];
        float elbow=height-span*.5f;
        float center=stem+direction*span*.5f;
        spine[0]=P(stem,depth,0);
        for(int j=0;j<=turns;j++)
        {
            float angle=PI-j*PI/turns;
            spine[j+1]=P(center+direction*span*.5f*Cos(angle),depth,elbow+span*.5f*Sin(angle));
        }
        spine[end]=P(stem+span*direction,depth,elbow-drop);

        var ring=new Vector3[spine.Length,sides];
        for(int z=0;z<spine.Length;z++)
        {
            Vector3 tangent=Vector3.Normalize(spine[Math.Min(z+1,end)]-spine[Math.Max(0,z-1)]);
            Vector3 side=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,tangent));
            for(int i=0;i<sides;i++)
            {
                float angle=i*Tau/sides;
                float r=radius*(z==end?.82f:1);
                ring[z,i]=spine[z]+r*(side*Cos(angle)+Vector3.UnitY*.74f*Sin(angle));
            }
        }
        for(int i=0;i<sides;i++)
        {
            int next=(i+1)%sides;
            for(int z=0;z<end;z++)
            {
                var a=ring[z,i];var b=ring[z,next];
                Quad(a,b,ring[z+1,next],ring[z+1,i],(a+b)*.5f-spine[z]);
            }
            Tri(spine[0],ring[0,next],ring[0,i],-Vector3.UnitZ);
            Tri(spine[end],ring[end,i],ring[end,next],-Vector3.UnitZ);
        }
    }
}
