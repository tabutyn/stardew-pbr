namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitScienceFixture(Sprite sprite,Frame frame,int owner,Cutout art,Structure template,byte[] paint)
    {
        int width=sprite.Width,height=sprite.Height;
        var design=sprite.Design;
        int tileX=(sprite.X+frame.Area.X)/16,tileY=(sprite.Y+frame.Area.Y)/16;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        if(design==Design.MapScienceBed && height==64 && width is 32 or 48)
            return FitBed(new(new(23,43,21,CarvedFoot:true),width,Ink),template,paint);

        int seat=design==Design.MapScienceSeat?(tileX,tileY) switch
        {
            (14,3)=>2,
            (1,19) or (1,21) or (13,4)=>1,
            _=>0
        }:0;
        int depth=(design,width,height) switch
        {
            (Design.MapScienceSeat,16,32)=>seat==0?12:15,
            (Design.MapScienceTable,48,48)=>27,
            (Design.MapScienceBench,32,48)=>25,
            (Design.MapScienceBench,64,16)=>12,
            (Design.MapScienceLab,96,32)=>15,
            (Design.MapScienceLabSide,16,96)=>76,
            (Design.MapScienceCounter,64,32)=>17,
            (Design.MapScienceShelf,32,48)=>15,
            (Design.MapScienceTall,32,64)=>8,
            (Design.MapScienceTall,48,48)=>16,
            (Design.MapScienceTall,16,48)=>13,
            _=>0
        };
        if(depth==0)return null;
        bool compoundWall=design==Design.MapScienceTall && tileX==6 ||
            design==Design.MapScienceShelf && tileX==14;
        bool floorPaint=compoundWall || design==Design.MapScienceLabSide ||
            design==Design.MapScienceBench && width==64;
        bool counter=design==Design.MapScienceCounter;
        if(floorPaint || counter)
            // Compound tiles can include flooring and the exposed seat.
            // Keep that paint on its own surface after capture.
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                int sx=sprite.X+x,sy=sprite.Y+y;
                if((uint)sx>=frame.Width || (uint)sy>=frame.Height)continue;
                int visible=frame.Owner[sy*frame.Width+sx];
                if(visible!=owner && (floorPaint && frame.Sprites[visible].Kind==Kind.Ground ||
                    counter && frame.Sprites[visible].Design==Design.MapScienceSeat))paint[y*width+x]=0;
            }

        var builder=new Builder();
        bool Painted(int x,int row)=>(uint)row<height && paint[row*width+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return design switch
            {
                Design.MapScienceSeat=>ScienceSeat(seat,x,d,z,row),
                Design.MapScienceTable=>ScienceDiningTable(x,d,z,row),
                Design.MapScienceCounter=>ScienceCounter(x,d,z,row),
                Design.MapScienceBench when width==32=>ScienceWorkbench(x,d,z,row),
                Design.MapScienceBench=>ScienceInstrumentRail(x,d,z,row),
                Design.MapScienceLab=>ScienceLab(x,d,z,row),
                Design.MapScienceLabSide=>ScienceLabSide(x,d,z,row),
                Design.MapScienceShelf when tileX==14=>ScienceHangingPlant(x,d,z,row,Ink(x,row)),
                Design.MapScienceShelf=>ScienceShelf(tileX,x,d,z,row),
                _ when compoundWall=>ScienceWallFittings(x,d,z,row),
                _=>ScienceKitchen(width,x,d,z,row)
            };
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        // The original equipment art includes one-texel tabs and leaf
        // tips. Seat each on its own instrument without widening it.
        var tips=(design,width) switch
        {
            (Design.MapScienceBench,32)=>new[]{(12,5,18),(13,5,18),(14,5,18),(15,6,18),(16,6,18)},
            (Design.MapScienceLab,96)=>new[]{(10,0,10),(11,0,10),(0,1,10)},
            (Design.MapScienceLabSide,16)=>new[]{(0,95,0)},
            _=>Array.Empty<(int,int,int)>()
        };
        foreach(var (x,row,d) in tips)
            if(Painted(x,row))
            {
                float z=height-1-row-d;
                builder.Box(x,x+1,d+.15f,d+.61f,z+.03f,z+.32f);
            }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool ScienceSeat(int pose,int x,int d,int z,int row)
    {
        if(z<=4)
            return (x is >=1 and <=6 or >=10 and <=14) && (d<=3 || d is >=7 and <=10) ||
                pose==0 && z>=2 && d<=2 && x is >=7 and <=9;

        if(pose==0)
        {
            if(z>8)return false;
            float across=(x+.5f-8.5f)/6.5f,along=(d+.5f-6.25f)/5.35f;
            return across*across+along*along<=1.15f;
        }

        if(z is >=5 and <=10 && d<=11 && x is >=1 and <=14)return true;
        // The side pose has its tall rail on the left edge of the
        // sprite, but the front pose shows the whole thin back panel.
        if(pose==1)return x<=4 && d>=8 && row<24;
        return d>=10 && row<21;
    }

    static bool ScienceDiningTable(int x,int d,int z,int row)
    {
        if(z is >=12 and <=14)return true;
        if(z<=12 && (x is >=2 and <=5 or >=42 and <=45) && (d<=3 || d>=22))
            return true;
        // The scalloped cloth hangs off front and ends. A low light
        // can still pass underneath the tabletop between its supports.
        return z>=3 && row<=46 && (d<=2 || d>=25 || x is <3 or >44);
    }

    static bool ScienceCounter(int x,int d,int z,int row)
    {
        if(z is >=13 and <=15)return d<=13;
        if(z<13)
        {
            bool pull=x%16 is >=5 and <=10 && row is 24 or 28;
            return d>=1 || pull || z==0;
        }
        if(x<16)return d>=7 && z<=23;
        if(x is >=35 and <=47)return d is >=4 and <=10 && z<=21;
        return x>=49 && row<8 && d>=13 && z<=23;
    }

    static bool ScienceWorkbench(int x,int d,int z,int row)
    {
        if(row>=31 && d<=9)
        {
            float across=(x+.5f-7.75f)/7,along=(d+.5f-5.5f)/5;
            return z is >=3 and <=8 && across*across+along*along<=1.15f ||
                z<3 && (x is >=1 and <=4 or >=11 and <=14) && (d<=3 || d>=6);
        }
        if(d<15)return false;
        if(z is >=15 and <=19)return true;
        if(z<15)return x is >=1 and <=3 or >=15 and <=17 or >=29 and <=31 ||
            x>=16 && z>=5 || row is >=18 and <=23 && d<=16;
        // The two tall cases sit at opposite sides of the blue test
        // piece. A small gauge occupies the far right of the deck.
        if(x is >=1 and <=11)return d is >=17 and <=23 && z<=31;
        if(x is >=17 and <=24)return d is >=17 and <=24 && z<=31;
        return z<=25 && d is >=17 and <=22;
    }

    static bool ScienceInstrumentRail(int x,int d,int z,int row)
    {
        if(z<=5)return true;
        if(x is >=4 and <=12 or >=22 and <=30)return z<=9 && d>=3;
        if(x is >=33 and <=45 or >=48 and <=63)
            return d is >=3 and <=10 && row<=12;
        return false;
    }

    static bool ScienceLab(int x,int d,int z,int row)
    {
        if(z<=14 && d<=13)return true;
        if(x is >=0 and <=14 or >=16 and <=29)
            return d is >=5 and <=12 && z<=23;
        if(x is >=34 and <=45)return d is >=5 and <=11 && z<=19;
        if(x is >=49 and <64)
            return d is >=4 and <=12 && (z<=18 || x is >=53 and <=59 && row<=8);
        return false;
    }

    static bool ScienceLabSide(int x,int d,int z,int row)
    {
        if(z<=15)return true;
        // Instruments sit on the long side return where their own
        // printed tiles place them, rather than raising the whole slab.
        if(x>=13 || z>21)return false;
        return row<22 || row is >=48 and <=60 or >=67 and <=77;
    }

    static bool ScienceShelf(int tile,int x,int d,int z,int row)
    {
        if(x is <3 or >=29 || z<=2 || d>=12)return true;
        if(tile==10)
        {
            if(row is >=19 and <=23 or >=45 and <=47)return true;
            if(row<=18)return d>=5 && x is >=7 and <=27;
            return d>=3;
        }
        if(row is >=16 and <=18 or >=27 and <=29 or >=36 and <=38 or >=43 and <=45)return true;
        // Books begin behind the front edge of each wood shelf.
        if(row<16)return d>=6;
        return d>=3;
    }

    static bool ScienceHangingPlant(int x,int d,int z,int row,uint ink)
    {
        if(row>=42)return z<=5 && d<=5;
        if(x is <4 or >=28 || row>=27)return d>=6;
        if(row<9)return x is >=14 and <=18 && d>=5;
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        bool foliage=x is >=8 and <=23 && row<=23 && (g>r+3 || r>2*b);
        return foliage && d is >=3 and <=6 || d>=6;
    }

    static bool ScienceWallFittings(int x,int d,int z,int row)
    {
        // This is a mounted display and notice board over wainscoting.
        // Keep both close to the wall, with a thicker lower ledge.
        if(row>=31)return d>=4;
        if(x<14 && row<=21)return d>=3;
        return d>=6;
    }

    static bool ScienceKitchen(int width,int x,int d,int z,int row)
    {
        if(width==16)return z==0 || d>=1 && (row>=12 || d>=4);
        if(x is >=16 and <32)return z<=20 && d<=13;
        if(z<=18)return d<=13;
        if(x<16 && row<=17)return d>=6;
        return x>=32 && d>=5;
    }
}
