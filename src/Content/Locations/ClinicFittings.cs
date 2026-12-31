namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitClinicFixture(Sprite sprite,Cutout art,byte[] mask)
    {
        var model=sprite.Design;
        int w=sprite.Width,h=sprite.Height;
        int depth=model switch
        {
            Design.MapClinicBed when w==32 && h==48=>32,
            Design.MapClinicCurtain when w is 32 or 64 && h==48=>16,
            Design.MapClinicCurtainSide when w==16 && h==64=>39,
            Design.MapClinicLab when w==32 && h==32=>21,
            Design.MapClinicCabinet when w==16 && h==48=>14,
            Design.MapClinicSeat when w==16 && h==32=>14,
            Design.MapClinicDesk when w==128 && h==32=>22,
            _=>0
        };
        if(depth==0)return null;

        var builder=new Builder();
        bool Painted(int x,int y)=>(uint)y<h && mask[y*w+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=h-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            uint ink=art.Pixel(sprite.X+x,sprite.Y+row);
            return model switch
            {
                Design.MapClinicBed=>WardBed(x,d,z,row,ink),
                Design.MapClinicCurtain=>WardCurtain(x,d,z,row,ink),
                Design.MapClinicCurtainSide=>SideCurtain(x,d,z,row,ink),
                Design.MapClinicLab=>ExamTable(x,d,z,row,ink),
                Design.MapClinicSeat=>WardChair(x,d,z,row),
                Design.MapClinicDesk=>WardDesk(x,d,z,row),
                _=>MedicineCabinet(x,d,z,row)
            };
        }

        builder.FurnitureVolume(w,h,depth,Solid,exterior:true);
        if(model==Design.MapClinicLab)
        {
            // Single leaf tips sit at the same depth as the native pot.
            for(int x=0;x<15;x++)
            for(int row=0;row<7;row++)
            {
                if(!Painted(x,row) || Painted(x,row-1) || Painted(x,row+1) ||
                    !Fabric(art.Pixel(sprite.X+x,sprite.Y+row)))continue;
                LeafTip(x,row);
            }
        }
        if(model==Design.MapClinicDesk)
            foreach(var (x,row) in new[]{(10,0),(11,0),(0,1)})
                if(Painted(x,row))LeafTip(x,row);
        return builder.SkinMeasuredFurniture(w,h,depth,mask);

        void LeafTip(int x,int row)
        {
            float z=h-1-row-8;
            builder.Box(x,x+1,8.25f,8.65f,z+.10f,z+.30f);
        }
    }

    static bool WardBed(int x,int d,int z,int row,uint ink)
    {
        bool leg=x<5 || x>=27;
        if(leg && (d<=5 || d>=25) && z<8)return true;
        if(d>=25 && z>=4)return true;
        if(d<=3 && row>=34 && z<=13)return true;
        if(x<2 || x>29)return d is >=3 and <=28 && z is >=7 and <=13;
        if(d is <3 or >27 || x is <2 or >29)return false;
        if(z is >=7 and <=12)return true;
        // The pale pillow sits up from the level mattress at the head.
        return d>=18 && z is 13 or 14 && row is >=7 and <=13 &&
            (ink&255)>180 && (ink>>8&255)>175 && (ink>>16&255)>170;
    }

    static bool Fabric(uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        return g>r+25 && g>b+6;
    }

    static bool WardCurtain(int x,int d,int z,int row,uint ink)
    {
        // The teal folds hang from one rod and stop above the metal feet.
        // Keep the folds on a narrow band as the two screens turn.
        if(Fabric(ink))return d>=8+(x%8>=3?1:0) && d<=11 && z>=4;
        if(row>=36)return z<=7 && d<=11;
        return d is >=8 and <=12;
    }

    static bool SideCurtain(int x,int d,int z,int row,uint ink)
    {
        // The adjoining screen runs back along the ward, with a stand
        // at either end of the same narrow footprint.
        if(Fabric(ink))return x>=5 && d>=3 && z is >=7 and <=28;
        if(row>=53)return z<=8 && d<=10;
        return x>=3 && z<=34;
    }

    static bool ExamTable(int x,int d,int z,int row,uint ink)
    {
        if((x<7 || x>=25) && (d<=5 || d>=15) && z<15)return true;
        if(z is >=14 and <=17)return d>=1;
        if(row<=21 && z>=9 && d>=1)return true;
        if(row>=13)return z>=9 && d>=2;
        // Keep apparatus that is distinct from the pale work surface
        // seated on the deck and inside the table's actual depth.
        return z>=16 && d is >=5 and <=16 && ((ink&255)<155 || (ink>>8&255)<135);
    }

    static bool WardChair(int x,int d,int z,int row)
    {
        if(row<13)return d is >=9 and <=13;
        if(row<20)return z<=14 && d>=4;
        if(z>=4 && z<=10)return d>=1 && d<=11;
        return (x<=4 || x>=11) && (d<4 || d>=9);
    }

    static bool WardDesk(int x,int d,int z,int row)
    {
        // The counter's right extension ends below the original top
        // course. The native plant and the terminal sit on that top.
        if(z==0 || z is 12 or 13)return true;
        if(z<12)return d>=1;
        if(x<20 && row<14)return d is >=5 and <=14;
        if(x is >=79 and <=95 && row<14)return d is >=5 and <=11;
        return x<112 && d>=10 && z<=16;
    }

    static bool MedicineCabinet(int x,int d,int z,int row)
    {
        if(row>=44 && z==0)return true;
        if(x<2 || x>=14 || row is <5 or >=41 || row is >=16 and <=19 or >=32 and <=34)return d>=1;
        return d>=3;
    }
}
