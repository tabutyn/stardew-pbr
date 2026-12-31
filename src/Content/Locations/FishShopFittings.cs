using System.Numerics;

namespace StardewPBR;

internal static class FishShopFittings
{
    internal const int TankWidth=32,TankRows=32,TankDepth=12;
    internal const float WaterLevel=16.5f;

    internal static uint Glaze(Cutout art,Sprite sprite,Vector3 local,Vector3 normal)
    {
        int x=Math.Clamp((int)local.X,2,29);
        int row=Math.Clamp((int)MathF.Floor(TankRows+local.Y-local.Z),5,29);
        // Keep the illustrated detail on the front, and sample clear
        // water from the same atlas for the unseen rear and side panes.
        uint ink=normal.Y>.6f || normal.Z>.6f?art.Pixel(sprite.X+x,sprite.Y+row):0;
        if(ink>>24==0)ink=art.Pixel(sprite.X+12,sprite.Y+25);
        uint alpha=normal.Z>.6f?137u:96u;
        uint Channel(int shift)=>((ink>>shift&255)*alpha+127)/255;
        return alpha<<24 | Channel(16)<<16 | Channel(8)<<8 | Channel(0);
    }

    internal static bool PlantInk(uint ink)=>(ink&0xffffff) is
        0x0d3a06 or 0x1c5c00 or 0x278b37 or 0x29bc77 or 0x240d4b or 0x341d64 or 0x15257f;

    internal static bool AdjacentPlantInk(uint ink)=>(ink&0xffffff) is
        0x1a4d24 or 0x21642d or 0x33c469 or 0x259127 or 0x14361b;
}

internal sealed partial class Builder
{
    internal static Structure? FitFishShopFixture(Sprite sprite,MapWindow area,Cutout art,byte[] paint)
    {
        var model=sprite.Design;
        int width=sprite.Width,height=sprite.Height;
        if(!TradesRoomArt.MatchesSite(TradesRoomArt.Fish,sprite,area))return null;
        if(model==Design.MapTradeTank)return FishShopTank(paint);
        int depth=model switch
        {
            Design.MapTradeCounter=>17,
            Design.MapTradeTable=>18,
            Design.MapTradeRodRack=>10,
            Design.MapTradeCupboard=>10,
            Design.MapTradeLeftRack or Design.MapTradeRightRack=>12,
            _=>0
        };
        if(depth==0)return null;

        if(model==Design.MapTradeCupboard)
            // Below the trim, the native dark vine overlaps a separate
            // lighter plant. Only the dark foliage and its stem belong here.
            for(int y=18;y<height;y++)
            for(int x=0;x<width;x++)
            {
                uint ink=art.Pixel(sprite.X+x,sprite.Y+y);
                bool wrongPlant=y>=24?!FishShopFittings.PlantInk(ink):FishShopFittings.AdjacentPlantInk(ink);
                if(wrongPlant)paint[y*width+x]=0;
            }

        var builder=new Builder();
        bool Painted(int x,int y)=>(uint)y<height && paint[y*width+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return model switch
            {
                Design.MapTradeCounter=>FishCounter(x,d,z,row),
                Design.MapTradeTable=>FishWorktop(x,d,z,row),
                Design.MapTradeRodRack=>FishTerminal(x,d,z,row),
                Design.MapTradeCupboard=>FishWallFixture(x,d,z,row),
                _=>FishDisplay(x,d,z,row)
            };
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        if(model==Design.MapTradeCounter)
            // Three one-texel tips of the potted plant project clear of
            // the next row. A full depth cell would fill these gaps.
            foreach(var (x,row) in new[]{(10,0),(11,0),(0,1)})
                if(Painted(x,row))
                {
                    float z=height-11-row;
                    builder.Box(x,x+1,10.2f,10.55f,z+.02f,z+.35f);
                }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool FishCounter(int x,int d,int z,int row)
    {
        // The tank occupies the 32-pixel opening. The left and right
        // counters are independent; the till sits on the right counter.
        if(x is >=16 and <48)return false;
        if(z<=15 && d<=13)return true;
        if(x<16)return d>=8 && z<=26;
        if(x>=64)return d>=11 && z<=24;
        return x is >=50 and <=63 && d is >=5 and <=12 && row is >=3 and <=13;
    }

    static bool FishWorktop(int x,int d,int z,int row)
    {
        if(x<16)return row<=15 && d>=10 && z<=24;
        if(z is >=9 and <=12)return d<=14;
        if(z<9)
            return (x is >=18 and <=21 or >=43 and <=46 ||
                z>=4 && x is 22 or 41 or 42) && (d<=3 || d>=11);
        if(x is >=17 and <=31 && row<=14)return d is >=5 and <=15;
        // The pale scoop rises from the orange tray at the right.
        return x>=31 && d is >=7 and <=16 && (z<=17 || x is >=37 and <=41 && row<=7);
    }

    static bool FishTerminal(int x,int d,int z,int row)
    {
        // The native sprite is a floor cabinet with a small glass globe,
        // even though its map landmark retains the historic rack identifier.
        if(row>=18)return d<=8;
        if(row>=16)return d>=3;
        float across=(x+.5f-7.5f)/4.5f,along=(d+.5f-5.5f)/3.9f;
        return across*across+along*along<=1;
    }

    static bool FishWallFixture(int x,int d,int z,int row)
    {
        if(row<24)return d>=5 && (x<=4 || d<=8);
        // Trailing leaves are layered towards the room. The narrow red
        // support remains at the rear and has no extra floor block.
        if(x<=4 && row<=30)return d>=5;
        return row>=27?d<=5:d is >=3 and <=7;
    }

    static bool FishDisplay(int x,int d,int z,int row)
    {
        if(x is <2 or >=14 || z<=4)return true;
        if(row is 6 or 7 or 16 or 17 or 22 or 23)return true;
        if(row>=24)return d<=5 || d>=10;
        // Step the merchandise back behind each of its two painted rims.
        return d>=5;
    }

    static Structure FishShopTank(byte[] paint)
    {
        const int width=FishShopFittings.TankWidth,height=FishShopFittings.TankRows,depth=FishShopFittings.TankDepth;
        const float level=FishShopFittings.WaterLevel,front=.5f,back=10.5f;
        var builder=new Builder();
        bool Painted(int x,int y)=>(uint)y<height && paint[y*width+x]!=0;
        bool Frame(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return z<=1 || x<2 || x>=30 || d<=1 && row is 16 or 17;
        }
        builder.FurnitureVolume(width,height,depth,Frame,exterior:true);
        int glazing=builder.faces.Count;
        const float floor=.85f;
        var a=P(2,front,floor);var b=P(30,front,floor);
        var c=P(30,back,floor);var d=P(2,back,floor);
        var rise=Vector3.UnitZ*(level-floor);
        builder.Quad(a,b,b+rise,a+rise,Vector3.UnitY);
        builder.Quad(b,c,c+rise,b+rise,Vector3.UnitX);
        builder.Quad(c,d,d+rise,c+rise,-Vector3.UnitY);
        builder.Quad(d,a,a+rise,d+rise,-Vector3.UnitX);
        builder.Quad(a+rise,b+rise,c+rise,d+rise,Vector3.UnitZ);
        builder.transparentFaces=new(Enumerable.Range(glazing,builder.faces.Count-glazing));
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }
}
