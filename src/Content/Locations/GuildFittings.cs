namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitGuildFixture(Sprite sprite,Cutout art,byte[] mask)
    {
        var model=sprite.Design;
        int w=sprite.Width,h=sprite.Height;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        if(model==Design.MapGuildHearth && w==HearthArt.Width && h==HearthArt.Height)
        {
            // This map uses the same stone arch, flue and coal pile as
            // the player-placeable hearth in the furniture atlas.
            var layout=HearthLayout.Stock("(F)1794")!.Value;
            return FitHearth(new(layout,Ink,false),mask);
        }

        int depth=model switch
        {
            Design.MapGuildShelf when w==48 && h==48=>20,
            Design.MapGuildCounter when w==80 && h==32=>26,
            Design.MapGuildCabinet when w==32 && h==32=>17,
            Design.MapGuildTable when w==32 && h==32=>19,
            Design.MapGuildBarrel when w==32 && h==32=>18,
            Design.MapGuildKeg when w==16 && h==16=>12,
            Design.MapGuildStool when w==16 && h==16=>12,
            _=>0
        };
        if(depth==0)return null;

        var builder=new Builder();
        bool Painted(int x,int y)=>(uint)y<h && mask[y*w+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=h-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return model switch
            {
                Design.MapGuildShelf=>GuildBunks(x,d,z,row,Ink(x,row)),
                Design.MapGuildCabinet=>GuildDrawers(x,d,z,row),
                Design.MapGuildCounter=>GuildServiceCounter(x,d,z,row),
                Design.MapGuildBarrel=>GuildCask(x,d,z,large:true),
                Design.MapGuildKeg=>GuildCask(x,d,z,large:false) || z<=2 && row>=11,
                Design.MapGuildTable=>GuildPedestal(x,d,z),
                _=>GuildSeat(x,d,z)
            };
        }
        builder.FurnitureVolume(w,h,depth,Solid,exterior:true);
        return builder.SkinMeasuredFurniture(w,h,depth,mask);
    }

    static bool GuildBunks(int x,int d,int z,int row,uint ink)
    {
        if(x<3 || x>=45)return d>=2 || z==0 && row>=46;
        if(d>=16)return true;
        // The two red mattresses are separated by a native open span.
        // The pale left-hand pillow sits on each deck.
        if(z is >=3 and <=7 or >=26 and <=30)return true;
        bool pillow=x is >=2 and <10 && (ink&255)>135 && (ink>>8&255)>130;
        return pillow && d is >=4 and <=13 &&
            (row is >=9 and <=17 && z>=29 || row is >=31 and <=39 && z>=7);
    }

    static bool GuildDrawers(int x,int d,int z,int row)
    {
        if(z<=1)return (x is >=2 and <=7 or >=24 and <=29) && (d<=4 || d>=11);
        if(row>=28 && z<=3)return d<=4;
        if(z is >=17 and <=20 || x is <3 or >28)return d>=1;
        if(x is >=6 and <=25 && row is >=12 and <=24)
        {
            bool pull=x is >=13 and <=17 && row is 15 or 23;
            return d>=(pull?1:4);
        }
        return d>=2;
    }

    static bool GuildServiceCounter(int x,int d,int z,int row)
    {
        if(z==0 || z is 13 or 14)return true;
        if(z<13)return d>=1;
        // The left and right returns and the till step back from
        // the long front rail instead of extending a box above it.
        if(row<16 && (x<16 || x>=63))return d>=8;
        return x is >=35 and <=52 && d is >=5 and <=14;
    }

    static bool GuildCask(int x,int d,int z,bool large)
    {
        // The native large rim runs from rows 2 to 11 and the small
        // rim from rows 3 to 11. Recover a level cap from those extents.
        if(large)
        {
            if(z>18)return false;
            float width=z<4?11.5f+.5f*z:z>=16?11.6f:12.5f;
            float breadth=z<9?8.8f:z>=16?5.6f:7.3f;
            return GuildEllipse(x,d,16.5f,8.5f,width,breadth);
        }
        return z<=4 && GuildEllipse(x,d,8,5.5f,z==0?7:7.85f,z>=3?4.5f:5.3f);
    }

    static bool GuildPedestal(int x,int d,int z)
    {
        bool rim=GuildEllipse(x,d,16,8.5f,16.2f,8.6f);
        if(z is >=10 and <=13)return rim;
        // A tucked stool fits under the outer lip. The deeper apron
        // stops inside the curved edge of the tabletop.
        if(z>=5 && rim && d<16 && !GuildEllipse(x,d,16,8.5f,13,6.2f))return true;
        return z<10 && GuildEllipse(x,d,15.5f,5.25f,z<4?8.5f:5.1f,z<4?5.25f:4.5f);
    }

    static bool GuildSeat(int x,int d,int z)
    {
        if(z is >=5 and <=7)return GuildEllipse(x,d,8.5f,4.5f,6.8f,4.5f);
        return z<5 && (x is >=3 and <=6 or >=10 and <=13) && (d<=3 || d is >=5 and <=7);
    }

    static bool GuildEllipse(float x,float d,float centerX,float centerD,float radiusX,float radiusD)
    {
        float across=(x+.5f-centerX)/radiusX,along=(d+.5f-centerD)/radiusD;
        return across*across+along*along<=1;
    }
}
