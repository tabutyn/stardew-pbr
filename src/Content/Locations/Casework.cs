namespace StardewPBR;

internal sealed partial class Builder
{
    // The recessed top shelf carries a bell-shaped base and a red
    // bottle. The lower two bays have different contents and spacing.
    void PhoneHutch()
    {
        Box(0,32,0,12,0,3);
        Box(0,32,12,15,0,33);
        Box(0,32,10,12,3,33);
        foreach(int l in new[]{0,29})
        {
            Box(l,l+3,0,10,3,24);
            Box(l,l+3,6,10,24,33);
        }
        Box(0,32,0,10,24,27);
        Box(0,32,6,12,32,33);
        Box(15,17,1,10,3,24);
        Box(3,15,1,10,11,13);
        Box(17,29,1,10,9,11);
        for(int z=3;z<20;z+=10)
        {
            Turn(9,5,4.8f,3,12,(z,.74f),(z+1,1),(z+3,.92f));
            Turn(10,6,4,3,12,(z+3,.7f),(z+5,1),(z+6,.88f));
        }
        for(int x=18;x<29;x+=5)Box(x,x+4,2,8,3,9);
        Turn(22,5,4,3,12,(11,.8f),(14,1),(18,.83f),(19,.5f),(21,.4f));
        Turn(10,5,4,2,16,(27,1),(29,.8f),(30,.24f),(36,.24f),(37,.4f));
        Turn(23,6,3,2,12,(27,.8f),(28,1),(32,1),(33,.46f),(35,.46f));
    }

    // The two-drawer bureau stacks two full-width fronts. The shorter
    // desk divides one rail into left and right drawers below a clear top.
    void Casework(bool stacked)
    {
        int top=stacked?20:13,baseZ=stacked?3:4;
        foreach(int d in new[]{1,7})
        foreach(int x in stacked?new[]{2,25}:new[]{1,28})
        {
            if(stacked)
            {
                Box(x+1,x+4,d,d+2,0,1);
                Box(x,x+5,d,d+2,1,3);
            }
            else Box(x,x+3,d,d+2,0,4);
        }
        Box(1,31,0,10,baseZ,baseZ+1);
        Box(0,32,1,10,baseZ+1,top-1);
        Box(0,32,0,10,top-1,top);
        foreach(int x in new[]{0,30})Box(x,x+2,0,1,baseZ+1,top-1);
        void Drawer(int x,int right,int z)
        {
            Box(x,right,.5f,1,z,z+5);
            Box(x+1,right-1,.25f,.5f,z+1,z+4);
            int mid=(x+right)/2;
            Box(mid-1,mid+1,0,.25f,z+2,z+3);
        }
        if(stacked)
        {
            Drawer(4,28,6);
            Box(2,30,.5f,1,12,13);
            Drawer(4,28,14);
        }
        else
        {
            Box(15,17,.5f,1,5,12);
            Drawer(3,13,8);
            Drawer(19,29,8);
        }
    }

    // The centre stamp extends the narrow side table by one plank.
    void SideDesk(int depth)
    {
        foreach(int x in new[]{3,10})
        foreach(int d in new[]{0,depth-4})
        {
            Box(x+(x==3?0:1),x+(x==3?3:4),d,d+2,0,1);
            Box(x,x+4,d,d+2,1,4);
        }
        Box(3,14,0,depth,3,4);
        Box(2,15,1,depth-1,4,11);
        Box(2,15,0,depth-1,11,12);
        Box(3,14,depth-1,depth,11,12);
        Box(2,15,0,1,4,5);
        Box(2,15,0,1,10,11);
        Box(3,14,.5f,1,5,10);
        Box(4,13,.25f,.5f,6,9);
        Box(7,10,0,.25f,7,8);
    }

    void Notice()
    {
        Box(0,32,.5f,2,.5f,14);
        Box(0,32,0,2,0,2);
        Box(0,32,0,2,12,14);
        foreach(int x in new[]{0,29})Box(x,x+3,0,.5f,2,12);
        Box(4,9,.25f,.5f,7,10);
        Box(9,14,.25f,.5f,5,10);
        Box(20,27,.25f,.5f,3,10);
        Box(14,18,0,.5f,1,5);
    }

    void Ledger()
    {
        foreach(int x in new[]{2,19})
        {
            Box(x+4,x+8,1,7,0,.875f);
            Box(x,x+12,2,7,0,.875f);
            Roof(2,7,.875f,(x,3),(x+4,3),(x+6,.89f),(x+8,3),(x+12,3));
        }
        // The wall seal crosses the seam of the two ledger stamps.
        // Seat its flat back against the timber behind the desktop.
        Extrude(10,13,0,0,new (float,float)[]{(13,1.8f),(14,3),(16.5f,3),(19,3),(20,1.8f)},
            frontAt:u=>Math.Min(12.875f,10+Math.Abs(16.5f-u)));
    }

    void DeskPlant()
    {
        VesselCourse[] bowl={
            new(0,8.5f,2.75f,4,2.875f),new(1,8.5f,3.625f,4,3.75f),
            new(3.25f,8.5f,5.1f,4,3.875f),new(4,8.5f,5.05f,4,3.75f),
            new(4,8.5f,4.8f,4,3),new(3.5f,8.5f,4.8f,4,3)
        };
        Vase(bowl,bowl.Length-2,16);
        Frond(16,(2,5,9,5),(3,2,10,5),(5,1,10,5),(8,5,9,4));
        Frond(16,(2,11,14,6),(4,9,15,6),(6,8,13,4),(7,8,13,4),(8,7,10,4));
        Frond(16,(3,6,11,5),(5,0,7,3),(8,0,2,2),(9,0,1,2));
        Frond(16,(4,10,16,5),(5,10,16,5),(6,15,16,4));
        Frond(16,(5,5,12,4),(6,4,13,3.5f),(7,3,14,3),(9,3,14,2));
    }
}
