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
        // Kart has a level five-row blue control panel directly below
        // the monitor. Row 23 starts the vertical coin door.
        Box(0,16,0,12,0,9);
        Box(0,16,6,12,9,15);
        foreach(float edge in new[]{0,14})
            Box(edge,edge+2,3.5f,12,9,15);
        Screen(2,14,5,5.75f,9,15);
        Box(0,16,3,12,14.5f,15);
        Extrude(3,12,15,0,new[]{(1f,18.9f),(2f,20f),(14f,20f),(15f,18.9f)});
        Box(1,15,2.75f,4,18,20);
        Turn(8.5f,3,1.1f,.8f,12,(9,1),(10.5f,.87f));
        foreach(float x in new[]{3,12})
            Turn(x,2,.86f,.65f,12,(9,1),(9.65f,.86f));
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
