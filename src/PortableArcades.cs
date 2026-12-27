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
        if(design!=Design.JunimoCabinet)
        {
            KingCabinet(design==Design.CursedCabinet);
            return;
        }
        const float rear=13.3f;
        const float trim=1.87f;
        const float screenTop=19.5f;
        const float shelfTop=10.9f;

        CornerBody(.35f,15.65f,.32f,rear,0,8.45f,1.0f,.95f,3,.97f);
        Box(1.07f,14.93f,7.3f,rear-.1f,7.8f,18.05f);
        Box(2.4f,13.6f,.08f,.82f,2.2f,7.3f);
        Box(6.2f,10.1f,.07f,.85f,5.52f,6.82f);
        foreach(float edge in new[]{.65f,15.35f-trim})
            Across(edge,edge+trim,7.7f,(.55f,10f),(1.16f,shelfTop),(3.42f,screenTop-1.4f),
                (5.52f,screenTop),(8.25f,screenTop-.82f),(rear-.4f,18.24f));

        Across(.85f,15.15f,8.15f,(.12f,9.38f),(1.38f,10.25f),(4.4f,shelfTop));
        Screen(2.7f,13.3f,3.65f,6.17f,11.85f,screenTop);
        Box(2.05f,13.95f,1.82f,4.23f,shelfTop-.63f,shelfTop+.61f);
        Box(1.72f,14.28f,4.55f,7.57f,screenTop-.14f,screenTop+1.05f);

        Across(.8f,15.2f,18.3f,(3.9f,24.8f),(6.7f,24.2f),(11.5f,20.1f),(rear,18.6f));
        Box(1.8f,14.2f,3.15f,4.48f,21.35f,23.8f);
        Turn(10.75f,1.72f,1.52f,1.05f,12,(10f,.86f),(10.6f,1),(11.32f,.84f));
        Box(4.6f,8.15f,1.82f,3.3f,10.25f,11.36f);
    }

    void KingCabinet(bool cursed)
    {
        // Native row 21 is the front edge, 16 the back of the deck.
        // The screen rises from the rear of this flat control shelf.
        Box(0,16,0,9,0,10);
        Box(0,16,5.8f,9,10,20);
        Box(0,16,0,5,9.2f,11);
        foreach(float edge in new[]{0,14})
            Box(edge,edge+2,3,9,11,20);
        Screen(2,14,5,5.75f,11,19.25f);
        Box(0,16,2.5f,9,19,20);
        Roof(3,9,20,(0,20),(1,20.25f),(3,22),(5,22),(6,23),
            (10,23),(11,22),(13,22),(15,20.25f),(16,20));
        Turn(8,5,cursed?2.5f:2.16f,1.4f,16,(22.4f,1),(25.3f,.86f));
        Turn(12.5f,1.7f,.75f,.67f,12,(11,.52f),(12.6f,.52f),(12.8f,1),(13.7f,.8f));
        foreach(float x in new[]{3.4f,5.1f})
            Turn(x,2.1f,.57f,.54f,12,(11,1),(11.5f,.85f));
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
