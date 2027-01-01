namespace StardewPBR;

internal sealed partial class Builder
{
    // The three-stamp shelf carries the same bottles as the start
    // of the six-stamp run, but it has a closed right end. The row
    // along the floor can come from the second town atlas.
    static RoomProfile MarketShelf(Design id,int middle)
    {
        var layers=new List<RoomLayer>();
        void Add(int x,int y,int tile,bool second=false)=>
            layers.Add(new(x,y,new(second?"towninterior_2":"towninterior",32,tile)));
        Add(0,0,954);Add(1,0,955);Add(2,0,1126);
        Add(0,1,986);Add(1,1,987);Add(2,1,1158);
        bool extra=middle!=1019;
        Add(0,2,extra?1303:1018,extra);
        Add(1,2,middle,extra);
        Add(2,2,extra?1302:1190,extra);
        return Town(id,954,3,3,15,b=>b.MarketDisplay(middle)) with
            {Freestanding=true,Layers=layers.ToArray()};
    }

    void MarketDisplay(int middle)
    {
        // A recessed back, four shelves, two full-height end boards.
        Box(1,47,14,15,0,24);
        Box(0,3,0,14,0,24);
        Box(45,48,0,14,0,24);
        foreach(int z in new[]{0,8,16,23})
            Box(3,45,0,14,z,z==0?2:z+1);

        // The red jar has a stepped neck. The green bottle has a
        // single pixel of cork above the two shoulders.
        Box(3,9,5,9,24,30);
        Box(3,5,7,9,30,31);
        Box(3,9,4,5,24,29);
        VesselCourse[] bottle={
            new(24,12.5f,2,6,2),new(25,12.5f,2.5f,6,2.5f),
            new(29,12.5f,2.5f,6,2.5f),new(31,12.5f,1.5f,6,1.5f),
            new(33,12.5f,1.5f,6,1.5f)
        };
        Vase(bottle,bottle.Length,16);
        Box(11,14,6,8,33,33.125f);
        Box(12,13,6,8,33.125f,34);
        foreach(int x in new[]{16,28})
        {
            Box(x,x+10,4,10,24,29);
            Box(x+1,x+9,4,10,29,30);
        }

        // Different packages occupy the lower two courses. Leave a
        // narrow space behind each row and between adjacent packets.
        void Pack(int x,int end,int z,int high,int near=2)=>
            Box(x,end-.25f,near,10,z,high);
        Pack(6,15,17,22); Pack(15,24,17,22); Pack(24,28,17,21);
        Pack(28,34,17,22); Pack(34,38,17,21); Pack(38,44,17,22);
        for(int x=6;x<42;x+=3)
        {
            bool wide=middle==1307 && x is >=18 and <30;
            if(wide && x%6!=0)continue;
            Pack(x,x+(wide?6:3),9,wide?12:14);
        }
        Pack(6,15,2,6);Pack(16,26,2,middle==1304?7:6);
        Pack(28,39,2,6);Pack(40,44,2,5);
    }

    void GroceryTill()
    {
        // Follow the clipped counter end on both sides of the slab.
        Box(0,44,0,16,0,12);
        Box(44,46,1,15,0,12);
        Box(46,47,2,14,0,12);
        Box(47,48,3,13,0,12);
        // Receipt, cash drawer and the hinged display.
        Box(17,26,4,11,12,13);
        Box(18,25,8,11,13,15);
        Box(28,32,6,10,12,12.25f);
    }
}
