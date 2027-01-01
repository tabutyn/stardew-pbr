namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitBlacksmithFixture(Sprite sprite,MapWindow area,Cutout art,Structure template,byte[] paint)
    {
        var model=sprite.Design;
        int width=sprite.Width,height=sprite.Height;
        if(!TradesRoomArt.MatchesSite(TradesRoomArt.Smith,sprite,area))return null;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        if((model,width,height)==(Design.MapTradeBed,32,64))
            return FitBed(new(new(23,43,21,CarvedFoot:true),width,Ink),template,paint);

        // Only the native Blacksmith sites have these dimensions. The
        // bait-shop variants retain their independent stock profiles.
        int depth=(model,width,height) switch
        {
            (Design.MapTradeForge,64,96)=>42,
            (Design.MapTradeAnvil,32,32)=>13,
            (Design.MapTradeCounter,48,48)=>32,
            _=>0
        };
        if(depth==0)return null;

        var builder=new Builder();
        bool Painted(int x,int row)=>(uint)row<height && paint[row*width+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return model switch
            {
                Design.MapTradeForge=>SmithForge(x,d,z),
                Design.MapTradeAnvil=>SmithAnvil(x,d,z),
                Design.MapTradeCounter=>SmithCounter(x,d,z,row),
                _=>false
            };
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool SmithForge(int x,int d,int z)
    {
        // Rows 80–95 are the low projecting hearth. The glowing paint at
        // rows 48–79 includes both the floor and the recessed back wall.
        if(x is >=16 and <48 && z<=7)return true;
        if(d<16)return false;
        if(z>=42 && x is >=22 and <42 && d>=30)return true;
        if(z>=38 && x is >=18 and <46 && d>=24)return true;
        if(z is >=32 and <=48 || d>=34 && z<=38)return true;
        if(x is <6 or >=58)return z<=32;
        // The interior masonry returns meet the back wall on both sides.
        int fromJamb=Math.Min(x-6,57-x);
        return fromJamb<10 && (z<=11 || z<=32 && d>=19+fromJamb);
    }

    static bool SmithAnvil(int x,int d,int z)
    {
        // The dark waist is much narrower than the level polished face.
        if(z<=3)return x is >=6 and <25 && d is >=3 and <=9;
        if(z<=8 && x is >=9 and <=22 && d is >=4 and <=8)return true;
        if(z is <8 or >14)return false;
        if(x<7)return d is >=3 and <=8;
        if(x<24)return d is >=1 and <=12;
        // The right-hand horn tapers horizontally as well as in height.
        int inset=(x-24)/2;
        return z>=8+inset && z<=14-inset && d>=2+inset && d<=12-inset;
    }

    static bool SmithCounter(int x,int d,int z,int row)
    {
        bool returnTop=x>=32 && d<=22;
        if(z is >=17 and <=19 && (d<=10 || returnTop))return true;
        if(z<17 && (d<=10 || returnTop))return true;
        // A separate chair back appears above the left end of the bench.
        if(x is >=1 and <15 && d is >=26 and <=31)
            return x is <4 or >=12 || z is >=6 and <=19;
        if(x is >=5 and <16 && d is >=1 and <=8 && row is >=20 and <=29)
            return z is >=19 and <=23;
        return x is >=37 and <=46 && d is >=13 and <=20 && z is >=19 and <=23 && row>=18;
    }
}
