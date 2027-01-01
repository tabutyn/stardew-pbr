namespace StardewPBR;

internal sealed partial class Builder
{
    void UprightPiano()
    {
        // Slender closed back, end cheeks and a projecting lid.
        Box(5,59,13,16,0,26);
        Box(5,59,10,16,25,26);
        Box(6,59,10,16,26,27);
        Box(5,59,12,13,6,25);
        foreach(int x in new[]{5,55})
        {
            Box(x,x+4,10,13,0,7);
            Box(x,x+4,9,13,7,12);
        }
        // Key bed, raised accidentals and the open book on its rest.
        Box(5,59,9,13,8,10);
        Box(6,58,9,13,10,10.375f);
        for(int x=7;x<58;x+=12)
            foreach(int k in new[]{0,2,4,7,9})
                if(x+k<58)Box(x+k,x+k+1,10.75f,12,10.375f,11);
        Box(23,41,10,12,13,14);
        foreach(int x in new[]{24,32})Across(x,x+8,14,(10,14.5f),(11,18),(12,18));

        // Leave the space below the seat and between both pairs of
        // legs open. The cushion is rounded at its front and back.
        foreach(int x in new[]{23,37})
        foreach(int d in new[]{3,6})
        {
            Box(x+1,x+3,d,d+2,0,1);
            Box(x,x+4,d,d+2,1,5);
        }
        Box(21,43,3,9,3,5);
        Box(20,44,4,8,3,5);
    }

    // The narrow stand ends with a drawer. The wider desk has open
    // knees and a pair of curved brackets beneath the front rail.
    void Stationery(int w,bool book)
    {
        bool small=w==16;
        int top=small?13:12,baseZ=small?10:11;
        Box(0,w,0,small?15:16,baseZ,top);
        if(small)
        {
            Box(1,15,15,16,10,13);
            Box(1,15,0,15,9,10);
            Box(0,1,1,15,9,10);
            Box(15,16,1,15,9,10);
            Box(5,11,13,15,1,5);
            Box(2,14,8,13,5,9);
            Box(3,13,7,8,6,8);
        }
        else
        {
            Box(1,31,0,16,10,11);
            if(!book)Box(1,15,16,17,11,12);
            if(book)
            {
                Roof(4,12,12,(5,12.5f),(9,13.5f),(12,12.5f),(14,13),(16,12.5f));
                Box(16,22,6,10,12,12.25f);
            }
        }
        foreach(int x in new[]{1,w-5})
        foreach(int d in new[]{0,12})
        {
            Box(x,x+4,d,d+4,0,10);
            if(small)
            {
                Box(x==1?1:w-7,x==1?7:w-1,d,d+2,7,9);
                Box(x==1?1:w-6,x==1?6:w-1,d,d+2,6,7);
                continue;
            }
            int bracket=x==1?1:w-8;
            Box(bracket,bracket+7,d,d+3,8,10);
            Box(x==1?1:w-7,x==1?7:w-1,d,d+3,7,8);
        }
    }

    void OakSeat()
    {
        // Cushion with a clipped leading edge and a tall side-facing back.
        Box(3,15,7,11,6,8);
        Box(4,15,11,12,6,8);
        Box(2,15,6,7,7,8);
        Box(3,6,6,7,6,7);
        Box(9,15,6,7,6,7);
        Box(11,16,8,12,8,17);
        Roof(8,12,17,(11,20),(12.875f,20),(16,16.875f));
        foreach(int d in new[]{5,9})
        {
            Box(d==5?1:2,5,d,d+2,0,2);
            Box(2,5,d,d+2,2,4);
            Box(d==5?2:3,6,d,d+2,4,6);
            Box(12,d==5?16:15,d,d+2,0,2);
            Box(12,15,d,d+2,2,3);
            Box(9,15,d,d+2,3,6);
        }
        Box(9,15,7,9,3,6);
    }

    void BoundBook()
    {
        Box(2,14,1,2,0,1);
        Box(1,13,2,11,0,1);
        Box(1,3,2,10,1,3);
        Box(3,13,2,11,1,3);
        Box(2,14,1,11,3,3.25f);
        Box(3,13,11,12,3,3.25f);
    }

    void MiniPalm()
    {
        // Flared planter and two thin shoots with forking tips.
        VesselCourse[] lip={
            new(0,8,5,2.5f,1.5f,7),new(.875f,8,6.625f,2.625f,1.375f,3),
            new(1.5f,8,7,2.625f,1.5f,3),new(2,8,5.625f,3,2,4),
            new(2,8,5,3,1.75f),new(1,8,5,3,1.75f)
        };
        Vase(lip,lip.Length-2,16);
        Frond(16,(0,0,3,7),(1,0,4,7),(2,0,7,7),(3,1,8,6),(4,4,8,6));
        Frond(16,(0,7,9,6),(1,6,9,6),(2,5,9,6),(3,4,8,6),(4,5,8,5));
        Frond(16,(0,12,15,6),(1,11,15,6),(2,10,15,6),(3,10,14,5),(4,9,13,5));
        Frond(16,(4,6,11,5),(5,6,11,5),(6,7,11,4),(7,8,11,4),(9,8,11,4),(11,8,10,3));
        Frond(16,(5,2,8,6),(6,1,5,5),(7,0,4,4),(8,0,3,4));
        Frond(16,(8,6,7,3),(11,6,7,3));
    }

    void WritingBasket()
    {
        // Two loops leave a sliver of light between the handles and the weave.
        VesselCourse[] weave={
            new(0,8,4,3,2,6),new(.75f,8,5,3,2,6),new(4,8,5,4,2.5f,2),
            new(4,8,4,4,2.5f),new(3,8,4,4,2.5f)
        };
        Vase(weave,weave.Length-2,16);
        foreach(bool left in new[]{true,false})
        {
            void Loop(int a,int b,float low,float high)=>
                Box(left?a:16-b,left?b:16-a,2,3,low,high);
            Loop(0,2,2,4);
            Loop(1,4,1,2);
            Loop(1,4,4,5);
        }
        Frond(16,(0,3,11,6),(1,1,14,6),(2,0,15,5),(3,0,11,5),(4,0,1,5));
        Frond(16,(0,12,15,5),(1,10,14,5),(2,9,16,5),(4,12,16,5),(5,13,16,5),(6,13,16,5),(7,14.25f,16,4));
        Frond(16,(2,6,14,4),(4,3,14,4),(5,2,14,4),(6,2,11.875f,4),(7,2,13,4),(9,4,12,3));
    }

    void TerraceFern()
    {
        VesselCourse[] pot={
            new(0,8,3,4,3,4),new(1,8,4.125f,4,3.125f,4),new(2,8,5,4,3.5f,4),
            new(5,8,5,4,3.5f),new(5,8,4,4,2.5f),new(4,8,4,4,2.5f)
        };
        Vase(pot,pot.Length-2,16);
        Frond(16,(0,4,7,6),(1,3,8,6),(3,1,9,5),(4,0,9,5),(7,0,3,3),(8,0,.875f,3));
        Frond(16,(1,9,14,7),(2,8,15,6),(3,7,16,6),(6,7,16,5),(7,15.5f,16,5));
        Frond(16,(2,5,11,6),(7,2,14,4),(9,2,14,3),(10,3,14,3),(11,3,14,2));
    }

    void InkFlowers()
    {
        VesselCourse[] pot={
            new(0,7.5f,3.625f,2.25f,2.25f,6),new(.875f,7.5f,4.5f,2.25f,2.25f,6),new(2,7.75f,3.75f,3,3,3),
            new(3.5f,8,3.75f,4,3),new(4.5f,8,3.875f,3,3),
            new(6,8,4.375f,3.5f,3.375f),new(6,8,4,3.5f,3),new(5,8,4,3.5f,3)
        };
        Vase(pot,pot.Length-2,16);
        Frond(16,(2,1,3,5),(3,1,5,5),(4,1,7,4),(5,2,8,4),(6,3,8,4),(8,7,9,4));
        Frond(16,(0,6,10,5),(1,5,11,5),(2,5,11,5),(3,6,10,4),(7,7,10,4));
        Frond(16,(4,6,12,5),(5,6,13,5),(7,3,13,4),(9,3,13,2));
    }
}
