namespace StardewPBR;

internal sealed partial class Builder
{
    // The price strip occupies the last nine rows. The rolled edge
    // continues around the tray and turns down into the recessed bed.
    void SaleStand(Design design)
    {
        VesselCourse[] rim={
            new(0,16,16,11.5f,11.5f,4.25f),new(8,16,16,11.5f,11.5f,4.25f),
            new(9,16,16,11.5f,11.5f,4.25f),new(9,16,14,11.5f,9.5f,4),
            new(7,16,13.5f,11.5f,9,4)
        };
        Vase(rim,3);
        // The back row of the red display forms a stepped pyramid
        // ending in the two rectangular packs above the rim.
        if(design==Design.RoomRedSale)
        {
            foreach(var (left,d,w,h) in new (int,int,int,int)[]{
                (4,5,6,10),(10,4,6,11),(16,4,5,10),(21,6,6,11),
                (6,10,6,12),(12,9,7,13),(19,11,6,12),(9,15,5,11),
                (14,14,6,13),(20,16,4,10)})
            {
                int far=Math.Min(d+5,32-h);
                Box(left,left+w,d,far,7,h);
                Box(left+.5f,left+w-.5f,d+.5f,far-.5f,h,h+.5f);
            }
            return;
        }
        // Measured centers of the visible crowns, including the
        // irregular front row on the green and purple displays.
        (float X,float D,float R)[] fruit=design switch {
            Design.RoomGreenSale=>new (float,float,float)[]{
                (6,7,3),(12,6,3.2f),(18,6,3),(24,7,3.5f),
                (8,12,3.3f),(14,11,3.2f),(21,12,3.9f),(26,12,2.5f),
                (7,16,2.5f),(13,16,3.2f),(19,16,2.7f),(24,16,2.25f)},
            Design.RoomOrangeSale=>new (float,float,float)[]{
                (6,8,3.1f),(12,6,3),(18,7,3.5f),(24,7,3.1f),
                (9,13,4),(16,12,3.6f),(23,13,3.5f),
                (6,16,2.4f),(13,16,3.2f),(20,16,2.75f),(25,16,2.4f)},
            _=>new (float,float,float)[]{
                (6,7,3),(11,6,2.8f),(16,6,2.5f),(21,6,2.6f),(26,7,2.6f),
                (8,11,3.4f),(14,11,3.2f),(19,10,2.6f),(24,12,3.7f),
                (6,16,2.5f),(11,15,3.5f),(18,16,3.1f),(24,16,2.75f)}
        };
        foreach(var (x,d,r) in fruit)Crown(x,d,r,7,design==Design.RoomOrangeSale?1:.85f);
    }

    void Crown(float x,float d,float r,float z,float lift)
    {
        float t=r*lift;
        Turn(x,d,r,r*.85f,10,(z,.75f),(z+t*.6f,1),(z+t*1.15f,.85f),(z+t*1.48f,.38f));
    }

    // Five adjoining bins lean toward the aisle. The two outside
    // uprights end one pixel above the bottom of the source rectangle.
    void FruitRack()
    {
        foreach(float x in new[]{0,74})
        {
            Box(x,x+6,1,6,0,9);
            Box(x,x+6,18,23,0,9);
        }
        Box(0,80,1,23,4,9);
        float Lip(float d)=>10+(d-1)*7/23;
        Across(0,80,9,(1,10),(23,Lip(23)));
        Box(1,79,23,24,6,17);
        for(int i=0;i<=5;i++)
        {
            float x=Math.Clamp(16*i,1,79);
            Across(x-1,x+1,9,(1,11),(23,17));
        }
        for(int i=0;i<4;i++)
        for(int j=0;j<2;j++)
        {
            float d=4+i*5,bottom=Lip(d)-1;
            // Staggered apples, small berries and the larger green fruit.
            Crown(5+6*j+i%2,d,3.05f,bottom,.75f);
            for(int k=0;k<2;k++)
                Crown(19+3*j+6*k,d,1.85f,bottom,.8f);
            Crown(37+6*j+(i+j)%2,d,3.25f,bottom,.73f);
            // The yellow bunches are long and curved, the last tray
            // holds parallel narrow red vegetables.
            float x=53+6*j;
            Extrude(d-2,d+2,bottom,0,new[]{(x-3,bottom+1.6f),(x,bottom+3),(x+3,bottom+2)});
            x=69+6*j;
            Across(x-2,x+2,bottom,(d-2,bottom+1),(d-1,bottom+2.5f),(d+2,bottom+2));
        }
    }
}
