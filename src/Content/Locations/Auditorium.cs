namespace StardewPBR;

internal sealed partial class Builder
{
    // The lighted console and keyboard share the wall painting.
    // Four short posts leave an open bay behind the two front feet.
    void ConsoleDesk()
    {
        foreach(int x in new[]{8,61})
        {
            Box(x,x+4,0,3,0,8);
            Box(x,x+4,7,10,0,8);
        }
        Box(6,67,0,11,8,10);
        Box(26,47,3,11,10,11);
        for(int i=0;i<5;i++)
        for(int j=0;j<2;j++)
            Box(27+4*i,30+4*i,4+3*j,6+3*j,11,11.5f);
        Across(51,56,10,(2,10.25f),(3,11),(5,11.5f),(7,11),(8,10.25f));
    }

    // Facing lounge chairs share a stamp. The farther seat is turned
    // toward the aisle. Its arms run diagonally from the tufted back
    // to the edge of the cushion. The nearer seat has its back to us.
    void Lounge()
    {
        Roof(48,53,6,(8,15.5f),(9.5f,20),(11.5f,24),(13.5f,26),
            (22.5f,26),(24.5f,24),(25.5f,22),(26.5f,19),(28,11.5f));
        Roof(47.5f,49,10,(9,16),(12,22),(23,22),(27,15));
        for(int x=0;x<2;x++)
        for(int z=0;z<2;z++)Box(13+8*x,14+8*x,47.375f,48,13+3*z,14+3*z);
        Extrude(33,50,0,0,new[]{(1f,8f),(1.5f,8),(2.5f,9),(5.5f,9),(6.5f,9),
            (7.5f,9),(8.5f,9),(12,9),(18.5f,9),(24,8),(29,7)},
            frontAt:x=>x switch {<2=>41,<5.5f=>41.5f-x,<7=>36,<9=>35,<12=>34,_=>33+Math.Max(0,x-16.5f)},
            backAt:x=>50-Math.Max(0,9-x));
        Extrude(34,48,7,0,new[]{(2f,9f),(4,10),(7,10.5f),(17,10.5f),(22,10),(25,9)},
            frontAt:x=>34+Math.Max(0,7-x)+Math.Max(0,x-17),
            backAt:x=>48-Math.Max(0,10-x));
        Extrude(36,47,5,0,new[]{(0f,15.5f),(1,15.5f),(3,15.5f),(5,15.5f),(9,15.5f),(11,14)},
            frontAt:x=>x<1?39f:36+Math.Max(0,x-4),
            backAt:x=>39.125f+Math.Min(8,x),
            underside:new[]{(0f,13f),(1,10),(3,5),(5,5),(9,5),(11,5)});
        Extrude(37,49,3,0,new[]{(16f,14f),(18,16),(21,16),(26,16),(28,14),(29,13)},
            frontAt:x=>Math.Min(44.625f,37+Math.Max(0,x-21)),backAt:x=>Math.Min(44.875f,41+x-16));

        Extrude(0,20,0,0,new[]{(0f,7f),(3.5f,8),(6.5f,8),(7.5f,8),(8.5f,8),(21.5f,8),
            (22.5f,8),(23.5f,8),(27,8),(30.5f,7),(31.5f,6),(32,6)},
            frontAt:x=>x<3.5f?11-2*x:x<7?7.5f-x:x<8?1:x==22.5f?1:Math.Max(0,x-22.5f),
            backAt:x=>Math.Min(x>31?13:x>30?17:20,13.875f+Math.Max(0,x-5)));
        Roof(7,16,7,(6,7.5f),(8,9),(11,10),(23,10),(26,9));
        Roof(3,8,6,(7,18),(8.5f,24),(13,30.5f),(16,33),(23,33),
            (25.5f,31),(26.5f,30),(27.5f,28),(28.5f,25),(29.5f,22),(30.5f,16),(31,13));
        Extrude(1,10,4,0,new[]{(7f,16f),(10,25),(13,28),(16,29),(23,29),(26,25),(29,19),(30.5f,14),(31.5f,9),(32,8)},
            frontAt:x=>1+Math.Max(0,x-23)*.875f+Math.Max(0,12-x)*.375f);
        Roof(6,12,5,(0,10.5f),(2.5f,13),(5.5f,13),(8,10));
        Roof(10,18,5,(24,11),(26,13),(28,13),(30,10));
    }

    void PrizeMachine()
    {
        Box(5,32,0,16,0,16);
        Box(5,32,1,16,31,33);
        Box(6,31,1,16,33,34);
        foreach(float x in new[]{5,31})
        foreach(float d in new[]{1,15})Box(x,x+1,d,d+1,16,31);
        Box(5,32,0,1,15,17);
        Box(7,16,0,.5f,3,12);
        Box(19,29,0,.5f,2,10);
        Box(19,23,0,.75f,12,14);
        Box(26,28,0,.75f,12,15);
        // Recessed claw carriage and prize bed behind the panes.
        Box(6,31,10,12,29,31);
        Box(17,20,10,12,25,29);
        Box(15,22,10,12,24,25);
        foreach(int x in new[]{15,21})Box(x,x+1,10,12,22,24);
        for(int i=0;i<6;i++)
            Turn(8+i*4,5+i%2*5,2,3,8,(16,1),(18,.9f),(19,.4f));
        Extrude(9,11,34,0,new[]{(11f,42.65f),(13,45),(24,45),(26,42.65f)});
        int start=faces.Count;
        Box(6,31,1,1.375f,16,31);
        Box(6,31,14.625f,15,16,31);
        foreach(float x in new[]{5.375f,31.25f})Box(x,x+.375f,2,15,16,31);
        transparentFaces=new(Enumerable.Range(start,faces.Count-start));
    }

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
