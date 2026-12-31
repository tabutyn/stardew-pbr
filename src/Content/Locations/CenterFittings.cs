using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitCenterFixture(Sprite sprite,CenterRoomArt.Layout layout,Cutout art,byte[] paint)
    {
        int width=sprite.Width,height=sprite.Height;
        var design=sprite.Design;
        if(design==Design.MapCenterTank && width==96 && height==48)
            return CenterAquarium(layout,paint);
        int depth=(design,width,height) switch
        {
            (Design.MapCenterHearth,64,80)=>22,
            (Design.MapCenterBoiler,32,64)=>20,
            (Design.MapCenterVault,64,80)=>18,
            (Design.MapCenterNotice,64,48)=>9,
            (Design.MapCenterPipe,32,64)=>24,
            (Design.MapCenterFloorPipe,16,96)=>88,
            (Design.MapCenterFloorPipe,32,80)=>76,
            (Design.MapCenterCrate,16,32) or (Design.MapCenterPallet,32,32)=>16,
            _=>0
        };
        if(depth==0)return null;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        bool Painted(int x,int row)=>(uint)row<height && paint[row*width+x]!=0;
        if(design is Design.MapCenterPipe or Design.MapCenterFloorPipe)
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                if(CenterRoomArt.PipeBackdrop(Ink(x,y)))paint[y*width+x]=0;
        var builder=new Builder();
        int[] boxes=new int[width/16];
        if(CenterRoomArt.Box(design))
        {
            for(int half=0;half<boxes.Length;half++)
            {
                int start=half*16;
                // Open upper slats, separate electronics cabinets, and
                // closed stamped crates share the same warehouse tiles.
                boxes[half]=Painted(start+2,12) && !Painted(start+5,12) ||
                    Painted(start+3,12) && !Painted(start+5,12)?1:
                    Painted(start+8,3)?2:0;
            }
        }
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return design switch
            {
                Design.MapCenterHearth=>CenterHearth(x,d,z,row),
                Design.MapCenterBoiler=>CenterBoiler(x,d,z,row),
                Design.MapCenterVault=>CenterVault(layout,x,d,z,row,Ink(x,row)),
                Design.MapCenterNotice=>CenterNotice(x,d,z,row),
                Design.MapCenterPipe=>CenterSupplyPipe(x,d,z,row),
                Design.MapCenterFloorPipe=>CenterFloorPipe(width,x,d,z,row),
                _=>CenterCrate(boxes[x/16],x%16,d,z,row)
            };
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        var tips=design switch
        {
            Design.MapCenterBoiler=>new[]{(24,8,16),(5,18,14),(24,18,14),(25,18,14),(26,18,14)},
            Design.MapCenterPipe=>new[]{(18,29,14),(19,29,14),(1,58,2)},
            Design.MapCenterFloorPipe when width==16=>new[]{(12,64,24)},
            _=>Array.Empty<(int,int,int)>()
        };
        foreach(var (x,row,d) in tips)
            if(Painted(x,row))
            {
                float z=height-row-1-d;
                builder.Box(x,x+1,d+.15f,d+.62f,z+.02f,z+.31f);
            }
        if(CenterRoomArt.Box(design))
            // The short crossbar ends are separate one-texel tabs on
            // the front of the slatted warehouse rack.
            for(int half=0;half<boxes.Length;half++)
                if(boxes[half]==1)
                    foreach(int tip in new[]{2,15})
                    {
                        int x=half*16+tip;
                        if(Painted(x,25))builder.Box(x,x+1,2.12f,2.60f,4.04f,4.36f);
                    }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool CenterHearth(int x,int d,int z,int row)
    {
        if(z<=4)return true;
        if(x is <7 or >=57)return z<=37 || d>=6;
        if(d>=17)return true;
        if(row<=35)return d>=7;
        if(z>=23)return true;
        // Dark openings between plinth, jambs and flue remain open in
        // plan. The lowest rail projects over the shallow coal bed.
        return z<=8 || z>=16 && (x is <13 or >=51 || row<60) || row is 69 or 70 && d<=2;
    }

    static bool CenterBoiler(int x,int d,int z,int row)
    {
        if(z<=3 && (x is <6 or >=26 || d<=4))return true;
        if(row<20)
        {
            // The exhaust bends toward the right of the cylindrical
            // tank at the same height as its native open end.
            int center=row<=8?19:15;
            float across=(x+.5f-center)/8.5f,along=(d+.5f-13.5f)/5.7f;
            return across*across+along*along<=1.12f;
        }
        if(z>31)return false;
        float dx=(x+.5f-16)/15.8f,dy=(d+.5f-9.5f)/9.35f;
        bool frontDoor=x is >=7 and <=25 && d<=3 && row is >=29 and <=50;
        return frontDoor || dx*dx+dy*dy<=1.13f;
    }

    static bool CenterVault(CenterRoomArt.Layout layout,int x,int d,int z,int row,uint ink)
    {
        if(layout!=CenterRoomArt.Layout.Ruins)
            return d>=1 || row is >=47 and <=73 && x is >=7 and <=58;
        if(row==79)return d==0 && z==0;
        if(row<39 || x is <6 or >60 || d>=14 || z<=3)return d>=1;
        // The ruined door has fallen forward. Its dark recess remains at
        // the back, with one sloped panel approaching the player on the right.
        int near=Math.Max(0,8-x/8);
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        bool panel=b>=g && g>=r && r>=37;
        return panel && d>=near && d<=near+2;
    }

    static bool CenterNotice(int x,int d,int z,int row)
    {
        if(row>=43)return true;
        if(row>=30)return d>=5;
        // The surrounding wallpaper is flush with the rear wall. Only
        // the notice board and its frame stand proud of that plane.
        return d>=6 || x is >=6 and <=49 && row>=2 && d>=3;
    }

    static bool CenterCrate(int style,int x,int d,int z,int row)
    {
        if(style==2)
        {
            if(row>=26)return d<=9;
            return d>=3 || row is 5 or 11 or 18 or 24;
        }
        if(style==1)
        {
            if(row<18)
                return d is >=5 and <=9;
            if(row>=31)return (x is >=3 and <=5 or >=12 and <=14) && d<=4;
            return z<=8 || x is <5 or >=12 || d>=7;
        }
        if(z<=2)return d<=11;
        // The diagonal X is printed on the level lid, not two raised beams.
        return z<=13 && d<=14;
    }

    static bool CenterFloorPipe(int width,int x,int d,int z,int row)
    {
        // The long metal run lies along the room's depth at one height.
        // Its two transverse branches turn across X at the painted seams.
        if(row>=(width==16?87:68))
            return z<=11 && (x is >=1 and <=14 || width==32 && row>=74);
        float across=(x+.5f-7.5f)/4,up=(z+.5f-7.5f)/3.8f;
        if(across*across+up*up<=1.1f)return true;
        if(width==16)
            return z is >=5 and <=13 && (row<=20 || x>=8 && row is >=25 and <=32 ||
                x<=8 && row is >=40 and <=45 || x>=10 && row is >=49 and <=61 ||
                x is >=2 and <=13 && row is >=32 and <=37 or >=62 and <=64 or >=76 and <=77);
        if(x is >=2 and <=13 && z is >=5 and <=12 && row is >=17 and <=22 or >=61 and <=62)return true;
        if(x<8)return false;
        float upper=(d+.5f-42)/4.9f,lower=(d+.5f-22.5f)/4.9f;
        return Math.Min(upper*upper,lower*lower)+up*up<=1.2f;

    }

    static bool CenterSupplyPipe(int x,int d,int z,int row)
    {
        float across=(x+.5f-12)/3.5f,along=(d+.5f-10)/4.4f;
        if(across*across+along*along<=1.1f)return true;
        if(row<=18)return d is >=11 and <=22 && z>=25;
        if(row>=42 && x<15)return d<=12 && z<=14;
        return x>=14 && d is >=8 and <=18 && z is >=11 and <=37;
    }

    static Structure CenterAquarium(CenterRoomArt.Layout layout,byte[] paint)
    {
        const int width=96,height=48,depth=17;
        const float front=1.5f,back=15.5f,bottom=4.25f,rim=32.5f;
        bool ruins=layout==CenterRoomArt.Layout.Ruins;
        float water=ruins?20.5f:27.5f;
        var builder=new Builder();
        bool Painted(int x,int row)=>(uint)row<height && paint[row*width+x]!=0;
        bool Frame(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(z>33 || !Painted(x,row) || !Painted(x,row-1))return false;
            if(z<=4 || x<8 || x>=82)return true;
            if(row<=2 || d<=2 && row is 18 or 19)return true;
            // The little thermometer is fixed high in the right pane.
            return x is >=70 and <=76 && row<=12 && d>=12;
        }
        builder.FurnitureVolume(width,height,depth,Frame,exterior:true);
        int glass=builder.faces.Count;
        Vector3 a=P(8,front,bottom),b=P(82,front,bottom),c=P(82,back,bottom),d=P(8,back,bottom);
        var rise=Vector3.UnitZ*(rim-bottom);
        builder.Quad(b,c,c+rise,b+rise,Vector3.UnitX);
        builder.Quad(d,a,a+rise,d+rise,-Vector3.UnitX);
        if(ruins)
        {
            // Broken panes retain only the glass still visible in the
            // ruined artwork. The water remains a horizontal layer.
            Pane(front,16,44,Vector3.UnitY);
            Pane(back,0,16,-Vector3.UnitY);
            for(float near=front;near<back;near++)
            {
                int row=(int)MathF.Floor(height-water-near-.5f);
                float far=Math.Min(back,near+1);
                for(int x=8;x<82;)
                {
                    if(!Painted(x,row)){x++;continue;}
                    int right=x+1;
                    while(right<82 && Painted(right,row))right++;
                    builder.Quad(P(x,near,water),P(right,near,water),P(right,far,water),P(x,far,water),Vector3.UnitZ);
                    x=right;
                }
            }
        }
        else
        {
            builder.Quad(a,b,b+rise,a+rise,Vector3.UnitY);
            builder.Quad(c,d,d+rise,c+rise,-Vector3.UnitY);
            var level=Vector3.UnitZ*(water-bottom);
            builder.Quad(a+level,b+level,c+level,d+level,Vector3.UnitZ);
        }
        builder.transparentFaces=new(Enumerable.Range(glass,builder.faces.Count-glass));
        return builder.SkinMeasuredFurniture(width,height,depth,paint,compareGlass:ruins);

        void Pane(float position,int begin,int end,Vector3 normal)
        {
            for(int y=begin;y<end;y++)
            for(int x=8;x<82;)
            {
                if(!Painted(x,y)){x++;continue;}
                int right=x+1;
                while(right<82 && Painted(right,y))right++;
                float high=height-position-y,low=high-1;
                builder.Quad(P(x,position,low),P(right,position,low),
                    P(right,position,high),P(x,position,high),normal);
                x=right;
            }
        }
    }
}
