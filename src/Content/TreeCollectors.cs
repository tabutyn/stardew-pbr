using System.Runtime.CompilerServices;

namespace StardewPBR;

internal static class TreeCollectors
{
    static readonly ConditionalWeakTable<Structure,float[]> rearSamples=new();
    internal static bool IsTapper(Design design)=>design is Design.FarmTapper or Design.HeavyTapper;

    // Align the upper back of the collector to the bark on the same
    // projected ray. Moving up and toward the camera by the same amount
    // keeps its original outline and lifts its bucket off the soil.
    internal static int Lift(Proxy tapper,Proxy? trunk,Cutout bark,float ground,float treeGround)
    {
        if(tapper.Mesh is not { } vessel)return 0;
        int x=tapper.Art.Width/2;
        int first=Math.Max(1,tapper.Art.Height/5);
        int end=Math.Min(tapper.Art.Height/2,first+6);
        var back=rearSamples.GetValue(vessel,static mesh=>mesh.BackSamples());
        for(int y=first;y<end;y++)
        {
            float rear=back[y*tapper.Art.Width+x];
            int sx=tapper.Art.X+x,sy=tapper.Art.Y+y;
            if(!float.IsFinite(rear) || !bark.Covers(sx,sy))continue;
            float z=trunk is { Mesh:{ } wood } tree &&
                wood.Hit(sx-tree.Art.X,sy-tree.Art.Y,out float surface,out _)
                ?surface:bark.LocalHeight(sx,sy);
            return Math.Clamp((int)MathF.Round(treeGround+z-ground-rear+.35f),0,14);
        }
        return 0;
    }
}

internal sealed partial class Builder
{
    internal static bool MushroomLog(Design shape)=>shape is Design.MushroomLog or Design.RipeMushroomLog;

    void MushroomLogGeometry(Design shape)
    {
        // A low log section has a flat cut surface above outward roots.
        // The mushroom caps sit on separate stems around its edges.
        Turn(8,6.1f,7.12f,5.55f,20,(0,.75f),(1.5f,.90f),(3.5f,1),
            (7.0f,.84f),(10.15f,.92f),(11.45f,.83f),(11.45f,.67f));
        Box(1.3f,5.5f,.6f,6.35f,0,3.1f);
        Box(10.7f,14.85f,1.4f,6.45f,0,3.35f);
        Box(4.65f,9.2f,7.0f,11.55f,0,3.7f);
        Box(9.1f,14.35f,7.1f,10.85f,0,2.65f);
        if(shape!=Design.RipeMushroomLog)return;

        Cap(4.35f,7.1f,9.1f,15.2f,3.1f,2.55f);
        Cap(11.2f,6.25f,9.35f,17.55f,3.05f,2.45f);
        Cap(11.9f,2.7f,5.05f,9.3f,2.85f,2.45f);
        Cap(3.3f,2.6f,4.1f,6.75f,1.75f,1.64f);
        Cap(9.7f,1.9f,3.2f,6.0f,1.55f,1.55f);

        void Cap(float x,float run,float root,float top,float width,float depth)
        {
            Turn(x,run,.66f,.61f,10,(root,1),(top-.3f,.75f));
            Turn(x,run,width,depth,18,(top-1f,.57f),(top-.48f,.91f),
                (top+.08f,1),(top+.75f,.81f),(top+1.3f,.55f));
        }
    }
}
