using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class CurioFigures
{
    internal static Design Frame(int slot)=>slot switch
    {
        29=>Design.PortalFigure,51=>Design.WinterSnowFigure,56=>Design.SlimeBall,155=>Design.MechanicalFigure,
        161=>Design.PinkFigure,162=>Design.GreenFigure,175=>Design.LeverCrate,
        _=>Design.None
    };

    internal static bool Model(Design design)=>design is Design.PortalFigure or Design.SlimeBall or
        Design.MechanicalFigure or Design.PinkFigure or Design.GreenFigure or Design.LeverCrate or Design.WinterSnowFigure;
}

internal sealed partial class Builder
{
    void CurioFigure(Design shape)
    {
        switch(shape)
        {
            case Design.PortalFigure:PortalFigure();break;
            case Design.SlimeBall:SlimeBall();break;
            case Design.MechanicalFigure:MechanicalFigure();break;
            case Design.PinkFigure:PinkFigure();break;
            case Design.GreenFigure:GreenFigure();break;
            case Design.WinterSnowFigure:WinterSnowFigure();break;
            case Design.LeverCrate:
                Turn(8,5.34f,7.65f,4.62f,12,(0,.76f),(1.20f,.91f),
                    (3.8f,.98f),(10.4f,1),(13.1f,.83f),(14.7f,.64f));
                CornerBody(6.14f,9.68f,3.79f,6.79f,13.25f,15.52f,.45f,.45f,2);
                Beam(P(7.95f,5.38f,14.82f),P(8.49f,5.07f,21.1f),1.09f,1.14f);
                CornerBody(6.55f,10.56f,3.55f,6.25f,20.06f,22.05f,.49f,.49f,2);
                Box(6.15f,10.9f,.54f,1.45f,4.0f,8.8f);
                break;
        }
    }

    void PortalFigure()
    {
        // The stand and scalloped frame are metal. Only the thin red
        // membrane appears inside the opening.
        Turn(8,4.65f,7.05f,4.28f,20,(0,.71f),(.75f,.91f),(1.91f,1),(2.98f,.92f),(3.65f,.75f));
        Turn(8,4.65f,2.1f,1.85f,12,(3.10f,1),(4.70f,.81f),(7.8f,.68f),(9.30f,1));
        const int sides=24;
        for(int i=0;i<sides;i++)
        {
            var a=Rim(i,1,3.75f);var b=Rim(i+1,1,3.75f);
            var c=Rim(i+1,.67f,3.25f);var d=Rim(i,.67f,3.25f);
            var e=Rim(i,1,6.09f);var f=Rim(i+1,1,6.09f);
            var g=Rim(i+1,.67f,6.57f);var h=Rim(i,.67f,6.57f);
            float t=Tau*(i+.5f)/sides;
            var outwards=new Vector3(Cos(t),0,Sin(t));
            Quad(a,b,c,d,Vector3.UnitY);Quad(f,e,h,g,-Vector3.UnitY);
            Quad(e,f,b,a,outwards);Quad(d,c,g,h,-outwards);
        }
        foreach(int notch in new[]{0,3,6,9,12,15,21})
        {
            var start=Rim(notch,.88f,4.95f);
            var end=Rim(notch,1.09f,5.18f);
            Beam(start,end,.74f,.33f);
        }
        int membrane=faces.Count;
        for(int i=0;i<sides;i++)
        {
            var a=Rim(i,.68f,4.94f);var b=Rim(i+1,.68f,4.94f);var center=P(8,4.94f,16);
            Tri(center,a,b,Vector3.UnitY);
            Tri(center,b,a,-Vector3.UnitY);
        }
        ClearShadow(membrane);

        static Vector3 Rim(int i,float scale,float y)
        {
            float t=Tau*i/sides;
            return P(8+6.95f*scale*Cos(t),y,16+8.5f*scale*Sin(t));
        }
    }

    void SlimeBall()
    {
        Turn(7.93f,4.8f,7.63f,4.7f,20,(0,.75f),(.75f,.92f),(2.5f,1),
            (5.22f,.94f),(7.8f,.79f),(10.06f,.58f),(10.90f,.28f));
        // Detached drops in the stock art have shape without a tall
        // opaque shadow. Keep the body height independent of the drops.
        int bubbles=faces.Count;
        Turn(8.65f,4.85f,1.55f,1.22f,10,(16.20f,.45f),(17.33f,1),(19.10f,.87f),(20.35f,.38f));
        Turn(12.75f,4.28f,1.22f,.88f,8,(10.70f,.49f),(11.9f,1),(12.75f,.48f));
        ClearShadow(bubbles);
    }

    void MechanicalFigure()
    {
        // A canted crank on the right and two independent soles.
        CornerBody(2.48f,9.21f,2.35f,7.89f,0,2.4f,.78f,.68f,2);
        CornerBody(11.21f,15.55f,3.28f,8.66f,0,1.75f,.54f,.55f,2);
        Beam(P(6.39f,4.75f,1.8f),P(6.45f,5.23f,9.42f),1.29f,1.18f);
        Beam(P(13.0f,5.75f,1.05f),P(10.84f,5.70f,9.78f),.68f,1.10f);
        CornerBody(3.66f,11.41f,2.77f,7.75f,8.32f,16.34f,1.31f,1.15f,2);
        Beam(P(4.5f,4.6f,13.36f),P(1.15f,2.22f,8.82f),.86f,.71f);
        Box(.24f,2.38f,1.52f,3.76f,7.81f,9.93f);
        Beam(P(10.26f,5.35f,13.70f),P(14.34f,5.96f,12.66f),1.03f,.69f);
        Beam(P(14.34f,5.96f,12.66f),P(14.0f,6.30f,22.18f),.70f,.74f);
        Beam(P(14.0f,6.30f,22.18f),P(11.39f,5.71f,24.43f),.75f,.49f);
        Box(5.12f,9.65f,3.63f,7.13f,15.86f,20.95f);
        int head=faces.Count;
        CornerBody(1.0f,12.45f,2.75f,8.94f,19.15f,27.92f,.66f,.74f,2);
        RotatePart(head,P(6.72f,5.85f,23.5f),Matrix4x4.CreateRotationY(.074f));
    }

    void PinkFigure()
    {
        // Dress pinches above the waist and hangs over two seated feet.
        CornerBody(3.33f,8.10f,1.8f,7.35f,0,1.63f,.71f,.76f,2);
        CornerBody(7.91f,12.86f,1.8f,7.35f,0,1.63f,.71f,.76f,2);
        Beam(P(6.51f,4.68f,1.2f),P(6.29f,4.75f,8.2f),.88f,.81f);
        Beam(P(9.39f,4.68f,1.2f),P(9.83f,4.75f,8.2f),.88f,.81f);
        Turn(8,4.75f,6.82f,3.45f,20,(7.02f,.85f),(8.70f,1),(12.0f,.96f),
            (15.28f,.64f),(17.20f,.49f),(19.51f,.65f),(20.30f,.57f));
        foreach(float side in new[]{-1f,1f})
        {
            Beam(P(8+3*side,4.89f,18.8f),P(8+4.7f*side,3.98f,14.9f),1.02f,.77f);
            Beam(P(8+4.7f*side,3.98f,14.9f),P(8+2.35f*side,2.25f,13.75f),.77f,.63f);
        }
        Turn(8.11f,5.13f,4.05f,3.37f,16,(18.4f,.68f),(20.5f,.93f),(23.3f,1),
            (25.19f,.88f),(27.02f,.55f),(29.2f,.16f));
        int heart=faces.Count;
        Turn(13.0f,6.03f,1.27f,.76f,10,(25.05f,.32f),(26.02f,.91f),(27.33f,1),(28.46f,.58f));
        Turn(14.55f,6.10f,1.11f,.74f,10,(25.70f,.24f),(26.59f,.82f),(27.60f,1),(28.45f,.65f));
        ClearShadow(heart);
    }

    void GreenFigure()
    {
        CornerBody(4.39f,9.96f,2.26f,8.52f,0,1.42f,.78f,.75f,2);
        CornerBody(10.3f,15.80f,2.77f,9.21f,0,1.54f,.68f,.83f,2);
        Beam(P(7.48f,5.32f,1.16f),P(7.80f,5.52f,12.82f),.92f,1.08f);
        Beam(P(12.83f,6.20f,1.17f),P(11.53f,5.72f,12.73f),.89f,1.19f);
        Turn(8.8f,5.35f,4.98f,2.86f,18,(11.30f,.74f),(13.30f,1),(18.90f,.96f),
            (21.0f,.64f),(22.58f,.50f));
        Beam(P(6.35f,5.1f,18.53f),P(4.18f,3.15f,10.42f),.83f,.60f);
        Beam(P(4.18f,3.15f,10.42f),P(1.01f,2.9f,8.95f),.60f,.64f);
        Beam(P(12.15f,5.66f,18.46f),P(14.00f,4.94f,14.91f),.76f,.63f);
        Beam(P(14.00f,4.94f,14.91f),P(13.27f,3.91f,10.74f),.63f,.54f);
        Turn(6.9f,5.68f,6.58f,4.29f,18,(19.80f,.55f),(21.51f,.84f),(24.04f,1),
            (26.00f,.96f),(27.45f,.73f),(28.21f,.41f));
        Beam(P(4.14f,5.95f,26.0f),P(2.95f,6.23f,29.3f),.76f,.59f);
        Beam(P(10.77f,6.41f,25.55f),P(12.25f,6.90f,28.74f),.85f,.56f);
    }

    void WinterSnowFigure()
    {
        // Three snowballs overlap along the same support axis. The
        // scarf collar wraps the neck, with a short loose end at its side.
        Turn(8.12f,5.23f,7.26f,4.75f,24,(0,.59f),(.76f,.81f),(2.88f,.98f),
            (4.45f,1),(6.15f,.85f),(8.14f,.63f),(9.30f,.34f));
        Turn(8.24f,5.41f,5.53f,3.93f,20,(6.37f,.61f),(8.16f,.86f),(10.58f,1),
            (13.32f,.91f),(15.31f,.67f),(16.01f,.50f));
        Turn(8.46f,5.49f,4.65f,3.60f,20,(13.77f,.49f),(15.42f,.81f),(17.82f,1),
            (20.35f,.94f),(22.21f,.74f),(23.48f,.43f));
        Turn(8.38f,5.38f,4.41f,3.85f,16,(13.52f,.88f),(14.27f,1),
            (15.28f,1),(15.86f,.91f));
        Beam(P(11.73f,3.53f,14.41f),P(13.58f,2.82f,9.43f),.82f,.52f);
        Beam(P(8.43f,2.32f,17.90f),P(8.66f,.82f,17.66f),.55f,.09f);
    }

    void ClearShadow(int start)
    {
        transparentFaces??=new();
        for(int i=start;i<faces.Count;i++)transparentFaces.Add(i);
    }
}
