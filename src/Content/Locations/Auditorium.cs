namespace StardewPBR;

internal sealed partial class Builder
{
    // The film gate faces the screen. The reel drive and lamp
    // stand clear of the wooden table. The lead hangs off the front.
    void Projector()
    {
        foreach(int x in new[]{3,25})
        foreach(int d in new[]{10,27})Box(x,x+4,d,d+4,0,10);
        Box(2,30,10,32,10,13);
        Box(10,22,14,26,13,15);
        Roof(15,26,15,(10,20),(11,20.75f),(12,22),(20,22),(21,20.75f),(22,20));
        DisplayRod(P(16,26,17),P(16,30,17),2,2.25f);
        DisplayRod(P(16,30,17),P(16,31,17),3,3);
        Box(13,19,30,31,18,20);
        DisplayRod(P(12,19,16),P(7,19,16),1,1);
        DisplayRod(P(6,19,17),P(8,19,17),4,4);
        Box(22,23,9,10,0,13);
        Box(22,23,1.875f,9,0,.7f);
        Box(22.75f,24,0,2,0,.25f);
    }

    void FilmReel()
    {
        VesselCourse[] reel={
            new(0,10.75f,5.25f,16.5f,3.5f,2.5f),new(1,10.75f,5.25f,16.5f,3.5f),
            new(1,10.25f,4.375f,16.5f,3),new(3,10.25f,4.375f,16.5f,3),
            new(3,10.5f,5.5f,16.5f,3.5f),new(4,10.65625f,5.34375f,16.5f,3.5f,3.25f),
            new(4,10.75f,1,16.5f,1),new(3.5f,10.75f,1,16.5f,1)
        };
        Vase(reel,reel.Length-2,16);
        Box(5,8,11,16,0,.25f);
        Box(4,8,10,11,0,.25f);
        Box(1,7,9,10,0,.25f);
        Box(1,6,8,9,0,.25f);
        Box(1,5,7,8,0,.25f);
    }

    // We see the back, including the paired studs, at the game angle.
    // Upholstery faces away from the viewer. The shallow arch belongs
    // to the seat back and stays above the padded arms.
    void AuditoriumSeat()
    {
        (float X,float Z)[] crown={
            (0,17),(1,19),(2,20.5f),(3,21.5f),(5,22.5f),(8,23.25f),
            (11,22.5f),(13,21.5f),(14,20.5f),(15,19),(16,17)
        };
        float Edge(float x)=>Math.Max(.25f,2.25f-Math.Min(x,16-x));
        Extrude(0,4,0,0,crown,frontAt:Edge);
        foreach(int x in new[]{4,11})Box(x,x+1,0,.25f,12,13);
        foreach(int x in new[]{0,14})
        {
            Box(x,x+2,4,12,0,1);
            Box(x,x+2,5,7,1,10);
            Box(x,x+2,10,12,1,9);
            Across(x,x+2,9,(4,11),(10,11),(12,10),(13,9));
        }
        Box(2,14,4,14,5,6);
        Across(2,14,6,(4,7),(7,8),(13,8),(15,7),(16,6));
    }
}
