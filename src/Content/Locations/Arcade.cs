namespace StardewPBR;

internal sealed partial class Builder
{
    static RoomProfile Arcade(Design id,int first,int depth,Action<Builder> template,params int[] rest)=>
        new(id,16,16*(1+rest.Length),depth,template,Raised:true,Origin:new("deserttiles",16,first),
            Pattern:new[]{first}.Concat(rest).ToArray(),Freestanding:true);

    static bool CarpetShadow(int _,uint ink)=>ink is 0x88100000 or 0x88000000;

    static RoomProfile Glazed(Design id,int first,int depth,Action<Builder> template)=>
        Arcade(id,first,depth,template,first+16) with {FloorMark=CarpetShadow};

    // The two light states have distinct registrations. Both paintings
    // leave daylight between the lever and the body, except at the pin.
    void ReelMachine()
    {
        Box(0,14,2,12,0,10);
        Box(0,14,4,12,10,14);
        Box(1,13,4,12,14,15);
        Box(2,7,1.5f,2,2,7);
        Box(9,12,1.5f,2,2,7);
        Box(0,14,2,5,9,11);
        for(int i=2;i<=10;i+=4)Box(i,i+2,3,4,11,14);
        Box(5,9,9,12,15,16);
        Box(6,8,9,12,16,17);
        Box(14,16,6,6.5f,9,9.5f);
        Box(15,16,6,6.5f,9,15.5f);
    }

    void CoinKiosk()
    {
        Box(1,15,3,13,0,17);
        Box(2,14,3,13,17,18);
        Box(2,14,2,3,0,9);
        Box(1,15,2,3,2,11);
        Box(2,14,2,4,8,10);
        Box(2,14,3,4,10,17);
        Box(3,4,2,3,10,11);
        Box(5,6,2,3,10,11);
    }

    void CardTable()
    {
        // Two narrow rails surround the felt. Keep the three rows of
        // the beveled apron and the open space below it separately.
        Box(0,48,1,37,8,10);
        Box(0,48,1,3,10,11);
        Box(0,48,35,37,10,11);
        Box(0,2,3,35,10,11);
        Box(46,48,3,35,10,11);
        Box(2,46,3,35,10,10.875f);
        foreach(int d in new[]{1,32})
        {
            Box(0,48,d,d+4,4,8);
            Box(1,47,d,d+4,3,4);
            Box(2,46,d,d+4,2,3);
            foreach(int x in new[]{3,41})Box(x,x+4,d,d+4,0,3);
        }
        foreach(int x in new[]{0,44})Box(x,x+4,5,32,4,8);
    }

    // The screen runs through three layers. One of its front feet
    // is baked into the carpet, along with a few visible flecks of it.
    static RoomProfile GameCabinet()
    {
        RoomKey Tile(int id)=>new("deserttiles",16,id);
        return new(Design.RoomArcadeDesk,32,48,16,b=>b.ArcadeDesk(),Raised:true,Origin:Tile(300),
            Freestanding:true,Layers:new RoomLayer[]{
                new(0,0,Tile(300)),new(1,0,Tile(301)),new(0,1,Tile(316)),
                new(1,1,Tile(317)),new(0,2,Tile(332),364),new(1,2,Tile(333))
            },FloorMark:(v,c)=>CarpetShadow(v,c) || c is 0xff1f0004 or 0xff2d0008 or 0xff3f0012);
    }

    void ArcadeDesk()
    {
        foreach(int x in new[]{4,23})
        foreach(int d in new[]{0,11})Box(x,x+5,d,d+4,0,4);
        Box(2,30,1,16,0,12);
        Box(1,31,1,16,1,9);
        Box(1,31,4,16,9,12);
        Box(2,30,5,16,12,13);
        Box(3,29,7,16,13,14);
        // Screen, keyboard shelf and the two low rests.
        Box(9,23,2,5,9,14);
        Box(10,22,.5f,3,5,6);
        foreach(int x in new[]{1,24})Box(x,x+7,1,5,9,11);
        Box(5,27,9,16,14,17);
        Box(6,26,8,16,17,24);
        Box(11,21,7,9,18,22);
        foreach(int x in new[]{4,20})
        {
            Box(x,x+8,14,16,24,26);
            Box(x+1,x+7,12,16,24,27);
            Box(x+2,x+6,12,16,27,28);
        }
        Box(7,15,13,16,24,25);
        Box(17,25,13,16,24,25);
    }

    void PrizePalm()
    {
        VesselCourse[] bowl={
            new(0,9,6.375f,3.5f,3.5f,3.5f),new(1,9,7,3.5f,3.5f,4),new(3,9,7,3.5f,3.5f,4),
            new(4,9,6,3.5f,2.5f,3)
        };
        Vase(bowl,bowl.Length,16);
        Frond(16,(0,2,7,5),(1,1,8,5),(2,0,9,5),(3,0,2,5),(4,0,2,4));
        Frond(16,(0,10,14,5),(1,8,15,5),(2,8,16,5),(3,14,16,5),(4,14,16,4));
        Frond(16,(1,5,13,5),(2,2,14,5),(3,2,14,5),(4,5,13,4),(5,4,14,4),(6,3,15,3.5f),(7,6,12,3));
    }

    void GlazedJar(params VesselCourse[] shape)
    {
        var rim=shape[^1];
        var inside=rim with {Width=rim.Width-.75f,Radius=rim.Radius-.75f};
        var courses=shape.Concat(new[]{inside,inside with {Z=rim.Z-1.5f}}).ToArray();
        Vase(courses,shape.Length-1,16);
    }

    void SnakePot()=>GlazedJar(
            new(0,8,4,6.4375f,3.5625f,2.4375f),
            new(0.8125f,8,5,6,3.5f,1.875f),
            new(2.4375f,8,4.4375f,6,3.5f,1.875f),
            new(4.625f,8,4.9375f,6,2.3125f,1.875f),
            new(5,8,2,6,1.5f),
            new(14,8,2,6,1.5f),
            new(15,8,4,6,2.5f),
            new(16,8,3.5f,6,2));

    void AmberPot()=>GlazedJar(
            new(0,8.5f,4.0625f,7,4.0625f,2.5f),
            new(1.9375f,8.5f,5.5f,7,4,2.125f),
            new(7.3125f,8.5f,5.625f,7.125f,4.0625f,2.375f),
            new(9,8.5f,4,7,3),
            new(11.125f,8.5f,4.625f,7.0625f,3,2.4375f),
            new(12.1875f,8.5f,4.0625f,7.0625f,4,2.5625f));

    void BluePot()=>GlazedJar(
            new(0,8.5f,4,6,3.375f,2.4375f),
            new(0.625f,8.5f,5.5f,6,3,2.1875f),
            new(2,8.5f,5,6,2.5f),
            new(3,8.5f,1.5f,6,1.5f),
            new(13,8.5f,1.5f,6,1.5f),
            new(14,8.5f,3.5f,6,3,1.9375f),
            new(15,8.5f,3.5f,6,3,1.9375f));

    void AmberJar()=>GlazedJar(
            new(0,8,4,8,4.0625f,2.25f),
            new(1.75f,8,7,7.875f,5.125f,2.6875f),
            new(3.8125f,8,6.8125f,8,4,1.625f),
            new(6,8,5,8,3,1.875f),
            new(7,8,2,8,1.5f),
            new(13,8,2,8,2),
            new(14,8,4,8,2.5f),
            new(15,8,3,8,2));

    void RoyalBody()=>GlazedJar(
            new(0,8.5f,5.3125f,6.5f,3.5f,2.125f),
            new(0.8125f,8.5f,5.3125f,6.5f,3.5f),
            new(3,8.5f,4,6,2.5f),
            new(7.125f,8.5f,4.125f,6,3,2.125f),
            new(8.75f,8.5f,3.625f,6.1875f,3.0625f,2.6875f),
            new(12.5f,8.5f,2.4375f,6.625f,1.5f,1.6875f),
            new(15.375f,8.5f,4.4375f,6.25f,3,1.625f),
            new(16.0625f,8.5f,3.5f,6.0625f,3,2.0625f));

    void RoyalPot()
    {
        RoyalBody();
        // Open handles surround the single-pixel holes on both sides.
        void Pair(int a,int b,int h)
        {
            Box(a,b,6,6.5f,h,h+.5f);
            Box(17-b,17-a,6,6.5f,h,h+.5f);
        }
        Pair(3,6,11);
        Pair(2,6,10);
        Pair(1,6,9);
        Pair(1,4,8);
        Pair(1,5,7);
        Pair(2,5,6);
        Pair(3,5,5);
    }

    void PottedCactus()
    {
        VesselCourse[] planter={
            new(0,9,6.75f,4.75f,4.75f,3.625f),
            new(2,9,7,5,4.5f,3.5f),
            new(3,9,6.75f,5,4,3.1875f)
        };
        VesselCourse[] crown={
            new(2,9,4,5,3.75f),
            new(20,9,4,5,4),
            new(22.0625f,9,3.75f,5,4,2.3125f),
            new(23,9,2.5f,5,3)
        };
        Vase(planter,planter.Length,16);
        Vase(crown,crown.Length,16);
        // A bent arm and the four projecting spines.
        Box(2,6,4,6,11,14);
        Box(1,4,4,6,12,15);
        Box(0,4,4,6,13,15);
        Box(1,3,4,6,15,16);
        foreach(int h in new[]{18,20})Box(4,6,5,5.5f,h-1,h-.5f);
        foreach(int h in new[]{13,19})Box(12,14,5,5.5f,h-1,h-.5f);
    }

    void CardStool()
    {
        VesselCourse[] cushion={
            new(0,9,5.25f,2.25f,2.25f,4),new(1,9,5.25f,2.875f,2.875f,4),
            new(2,9,7,3.5f,3.375f,3.25f),new(4,9,7,4.125f,4.125f),new(5,9,6,4,4)
        };
        Vase(cushion,cushion.Length,24);
    }
}
