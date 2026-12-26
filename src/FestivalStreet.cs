using System.Numerics;

namespace StardewPBR;

internal static class FestivalStreetArt
{
    internal static bool Model(Design design)=>design is Design.MapFestivalArena or Design.MapFestivalAidTent or
        Design.MapFestivalWagon or Design.MapFestivalPig or Design.MapFestivalCotSide or Design.MapFestivalCotFront;

    internal static bool Tile(Design design,int x,int y,int index)=>(x>=0 && y>=0) && (design switch
    {
        Design.MapFestivalArena=>x<7 && y<=6 && index==1+x+32*y &&
            (y!=0 || x is >=2 and <=4) && (y!=6 || x==0),
        Design.MapFestivalAidTent=>x<5 && y<5 && index==18+x+32*y && (y>=2 || x is >=1 and <=3),
        Design.MapFestivalWagon=>x<6 && y<5 && index==666+x+32*y,
        Design.MapFestivalPig=>x<2 && y<3 && index==728+x+32*y,
        Design.MapFestivalCotSide=>x<3 && y<3 && index==(y==2?27:87+32*y)+x,
        Design.MapFestivalCotFront=>x<2 && y<4 && index==24+x+32*y+(y>=2?6:0),
        _=>false
    });

    internal static Vector2 OrbitPaint(Proxy proxy,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-proxy.Art.X,z=point.Z-level,d=proxy.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(proxy.Art.X+u,proxy.Art.Y+v);
        return proxy.Art.Design switch
        {
            Design.MapFestivalArena when normal.Y<.24f && z>43=>At(27+MathF.Abs(x)%20,26+MathF.Abs(d)%16),
            Design.MapFestivalAidTent when normal.Y<.1f=>At(21+MathF.Abs(x)%14,36+MathF.Abs(d-z)%18),
            Design.MapFestivalWagon when (MathF.Abs(normal.X)>.52f || normal.Y<-.2f) && z>17=>
                At(32+MathF.Abs(d)%19,z>37?14:45+MathF.Abs(z)%8),
            _=>uv
        };
    }
}

internal sealed partial class Builder
{
    void MapFestivalArena()
    {
        Box(6,105,3,13,0,5);
        Box(5,12,4,13,2,61);
        Box(100,107,4,13,2,61);
        Box(7,105,46,55,3,55);
        Box(10,102,14,24,4,26);
        Box(8,104,12,25,25,29);
        // The cloth wings droop before rising to the raised centre.
        Eaves(0,57,3,(0,57),(13,57),(28,50),(44,56),(57,66),
            (70,55),(85,50),(101,57),(112,57));
        Box(47,67,1,6,42,55);
    }

    void MapFestivalAidTent()
    {
        Turn(40,20,37,19,18,(0,.88f),(4,1),(16,1),(33,.73f),
            (48,.43f),(60,.21f),(65,.09f));
        Box(28,52,1,7,0,25);
        Box(26,54,0,8,23,27);
    }

    void MapFestivalWagon()
    {
        Box(6,90,7,32,11,38);
        Box(2,94,4,33,34,40);
        Across(0,96,37,(0,38),(4,47),(10,51),(24,51),(31,47),(34,38));
        foreach(int x in new[]{19,76})
        {
            Wheel(x,0,5,8.5f);
            Wheel(x,29,34,8.5f);
        }
    }

    void MapFestivalPig()
    {
        foreach(float x in new[]{7f,23f})
        foreach(float depth in new[]{3f,9f})
            Box(x-2,x+2,depth,depth+2,0,7);
        Turn(17,7,11,6,14,(4,.7f),(7,1),(13,1),(17,.62f));
        Turn(6,6,5,4,12,(5,.7f),(8,1),(13,.88f),(16,.42f));
        Box(15,17,6,8,12,31);
        Turn(16,7,15,7,16,(29,1),(33,.84f),(37,.55f),(38,.13f));
    }

    void MapFestivalCot(bool side)
    {
        float width=side?48:32,depth=side?19:44;
        foreach(float x in new[]{3,width-4})
        foreach(float y in new[]{4,depth-3})
            Box(x-1.6f,x+1.6f,y-2,y+2,0,12);
        Box(2,width-2,3,depth,9,13);
        Box(1,width-1,2,depth,13,17);
        if(side)Box(2,13,3,depth-1,17,21);
        else Box(2,width-2,depth-13,depth-1,17,22);
    }
}
