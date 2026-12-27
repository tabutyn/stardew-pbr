using System.Numerics;

namespace StardewPBR;

// The carryable circuit-board cabinets use their own stock source
// rectangles. The Saloon's wider built-in arcade uses map tiles.
internal static class PortableArcades
{
    internal static Design Frame(int index)=>index switch {
        141 or 142=>Design.PrairieCabinet,
        159=>Design.JunimoCabinet,
        219 or 220=>Design.CursedCabinet,
        _=>Design.None
    };

    internal static bool Model(Design design)=>design is Design.PrairieCabinet or Design.JunimoCabinet or Design.CursedCabinet;
}

internal sealed partial class Builder
{
    void PortableArcade(Design design)
    {
        bool racing=design==Design.JunimoCabinet;
        bool cursed=design==Design.CursedCabinet;
        float rear=racing?13.3f:13.9f;
        float trim=cursed?1.58f:1.87f;
        float screenTop=racing?19.5f:20.1f;
        float shelfTop=racing?10.9f:11.65f;

        CornerBody(.35f,15.65f,.32f,rear,0,8.45f,1.0f,.95f,3,.97f);
        Box(1.07f,14.93f,7.3f,rear-.1f,7.8f,18.05f);
        Box(2.4f,13.6f,.08f,.82f,2.2f,7.3f);
        Box(6.2f,10.1f,.07f,.85f,5.52f,6.82f);
        foreach(float edge in new[]{.65f,15.35f-trim})
            Across(edge,edge+trim,7.7f,(.55f,10f),(1.16f,shelfTop),(3.42f,screenTop-1.4f),
                (5.52f,screenTop),(8.25f,screenTop-.82f),(rear-.4f,18.24f));

        Across(.85f,15.15f,8.15f,(.12f,9.38f),(1.38f,10.25f),(4.4f,shelfTop));
        Screen(2.7f,13.3f,3.65f,6.17f,racing?11.85f:12.4f,screenTop);
        Box(2.05f,13.95f,1.82f,4.23f,shelfTop-.63f,shelfTop+.61f);
        Box(1.72f,14.28f,4.55f,7.57f,screenTop-.14f,screenTop+1.05f);

        if(racing)
        {
            Across(.8f,15.2f,18.3f,(3.9f,24.8f),(6.7f,24.2f),(11.5f,20.1f),(rear,18.6f));
            Box(1.8f,14.2f,3.15f,4.48f,21.35f,23.8f);
            Turn(10.75f,1.72f,1.52f,1.05f,12,(10f,.86f),(10.6f,1),(11.32f,.84f));
            Box(4.6f,8.15f,1.82f,3.3f,10.25f,11.36f);
        }
        else
        {
            Across(1.05f,14.95f,18.26f,(4.15f,24.8f),(6.15f,24.0f),(9.85f,22.05f),(rear,18.6f));
            Roof(3.42f,6.12f,21.15f,(.72f,22.05f),(3.25f,24.18f),(7.8f,25.36f),
                (12.65f,24.18f),(15.28f,22.05f));
            Turn(8.05f,4.95f,cursed?2.5f:2.18f,cursed?1.88f:1.61f,16,
                (24.1f,.80f),(25.25f,1),(26.15f,.88f),(26.74f,.58f));
            Turn(12.64f,1.38f,.87f,.77f,12,(10,.9f),(11.07f,1),(11.21f,.59f),
                (12.2f,.51f),(12.5f,.93f),(13.33f,1),(13.83f,.67f));
            foreach(float x in new[]{3.3f,5.1f})
                Turn(x,1.63f,.62f,.54f,12,(10.03f,.91f),(10.58f,1),(10.93f,.75f));
        }
    }

    void Screen(float left,float right,float foot,float top,float lower,float upper)
    {
        var a=P(left,foot,lower);
        var b=P(right,foot,lower);
        var c=P(right,top,upper);
        var d=P(left,top,upper);
        Quad(a,b,c,d,Vector3.UnitY);
        Vector3 behind=new(0,-.85f,0);
        Quad(a,d,d+behind,a+behind,-Vector3.UnitX);
        Quad(b,b+behind,c+behind,c,Vector3.UnitX);
        Quad(d,c,c+behind,d+behind,Vector3.UnitZ);
        Quad(a,a+behind,b+behind,b,-Vector3.UnitZ);
        Quad(a+behind,d+behind,c+behind,b+behind,-Vector3.UnitY);
    }
}
