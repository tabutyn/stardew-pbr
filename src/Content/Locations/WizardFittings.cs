using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitWizardFixture(Sprite sprite,Cutout art,byte[] paint)
    {
        int w=sprite.Width,h=sprite.Height;
        if(WizardRoomArt.Trim(sprite.Design) && w==16 && h>=32)
            return FitWizardTrim(sprite.Design,h,paint);
        if(sprite.Design==Design.MapWizardRoomBasementWall)
            return FitWizardBasementWall(w,h,paint);
        if(sprite.Design==Design.MapWizardRoomLadder && w==16 && h==48 &&
            sprite.Level==WizardRoomArt.BasementLadderLift)
            return FitWizardLadder(w,h,paint);
        if(sprite.Design==Design.MapWizardRoomBasementFront)
        {
            const int frontDepth=4;
            var front=new Builder();
            front.Box(0,w,0,frontDepth,0,h-WizardRoomArt.BasementFrontTop-frontDepth);
            return front.SkinMeasuredFurniture(w,h,frontDepth,paint);
        }
        int depth=(sprite.Design,w,h) switch
        {
            (Design.MapWizardRoomCauldron,48,48)=>28,
            (Design.MapWizardRoomHearth,32,80)=>19,
            (Design.MapWizardRoomShelf,32,32) or (Design.MapWizardRoomShelf,32,48) or
                (Design.MapWizardRoomShelf,80,64)=>14,
            (Design.MapWizardRoomRack,16,96)=>88,
            (Design.MapWizardRoomTable,48,48)=>32,
            (Design.MapWizardRoomChair,16,32)=>16,
            (Design.MapWizardRoomStool,16,16)=>12,
            (Design.MapWizardRoomPedestal,16,32)=>12,
            (Design.MapWizardRoomBottles,32,16)=>13,
            (Design.MapWizardRoomLogs,16,16)=>13,
            (Design.MapWizardRoomBarrel,16,32)=>14,
            (Design.MapWizardRoomPlanks,32,16)=>15,
            (Design.MapWizardRoomLadder,16,48)=>6,
            (Design.MapWizardRoomLamp,16,16)=>8,
            (Design.MapWizardRoomShrine,48,48)=>22,
            (Design.MapWizardRoomPlanter,32,32)=>18,
            (Design.MapWizardRoomFern,16,16)=>11,
            _=>0
        };
        if(depth==0)return null;
        var b=new Builder();
        if(sprite.Design==Design.MapWizardRoomCauldron)
        {
            b.WizardCauldron();
            return b.SkinMeasuredFurniture(w,h,depth,paint);
        }
        if(sprite.Design==Design.MapWizardRoomBarrel)
        {
            b.WizardBarrel();
            return b.SkinMeasuredFurniture(w,h,depth,paint);
        }
        bool Painted(int x,int row)=>(uint)row<h && paint[row*w+x]!=0;
        uint Pixel(int x,int row)=>art.Pixel(sprite.X+x,sprite.Y+row);
        bool DisplayInk(int x,int y)
        {
            uint ink=Pixel(x,y);
            int r=(byte)ink,g=(byte)(ink>>8),blue=(byte)(ink>>16);
            return g>r+14 || blue>r+15 || r>g+35 && blue>g*.8f;
        }
        bool largeShelf=sprite.Design==Design.MapWizardRoomShelf &&
            (h>32 || Enumerable.Range(0,w*10).Any(i=>Painted(i%w,i/w) && DisplayInk(i%w,i/w)));
        float shelfTop=h-(largeShelf?16:7)-2.75f;
        bool Solid(int x,int y,int z)
        {
            int row=h-1-y-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return sprite.Design switch
            {
                Design.MapWizardRoomShelf=>WizardShelf(w,h,depth,shelfTop,x,y,z,row,DisplayInk(x,row)),
                Design.MapWizardRoomBottles=>z<=3 || y>=5 && y<=9,
                Design.MapWizardRoomRack=>z<=9 || z<=15 && DisplayInk(x,row),
                Design.MapWizardRoomHearth=>WizardHearth(x,y,z,row),
                Design.MapWizardRoomTable=>WizardTable(x,y,z,row,DisplayInk(x,row)),
                Design.MapWizardRoomChair=>WizardChair(x,y,z,row),
                Design.MapWizardRoomStool=>z>=4 && z<=8 || z<4 && (x<7 || x>=10) && (y<3 || y>=7 && y<10),
                Design.MapWizardRoomPedestal=>row<15?y>=6 && y<=10:Math.Abs(x-7.5f)<=5.75f && y>=2 && y<=7,
                Design.MapWizardRoomLogs=>z<=3 || y>=3 && y<=10,
                Design.MapWizardRoomPlanks=>z<=3 || row<=8 && z<=7,
                Design.MapWizardRoomLadder=>y is >=2 and <=4 || z<2 && y<2,
                Design.MapWizardRoomLamp=>y is >=1 and <=4,
                Design.MapWizardRoomShrine=>WizardShrine(x,y,z,row),
                Design.MapWizardRoomPlanter=>z<=7 || y>=3 && y<=13 && (x<12 || x>=18),
                Design.MapWizardRoomFern=>z<=6 && y<=8,
                _=>false
            };
        }
        b.FurnitureVolume(w,h,depth,Solid,exterior:true);
        // Isolated painted tips can be thinner than a voxel. Attach
        // them at the depth of each horn or leaf rather than fill its gap.
        var tips=sprite.Design switch
        {
            Design.MapWizardRoomShrine=>new[]{(14,2,13f),(34,2,13f),(15,6,13f),(33,6,13f),
                (8,9,13f),(40,9,13f),(11,12,13f),(37,12,13f)},
            Design.MapWizardRoomPlanter=>new[]{(30,16,6.25f)},
            Design.MapWizardRoomFern=>new[]{(14,7,2.5f),(2,11,1.25f)},
            _=>Array.Empty<(int,int,float)>()
        };
        foreach(var (x,row,d) in tips)
            if(Painted(x,row))
            {
                float z=h-row-1-d;
                b.Box(x,x+1,d+.125f,d+.625f,z+.025f,z+.4f);
            }
        return b.SkinMeasuredFurniture(w,h,depth,paint);
    }

    static Structure FitWizardLadder(int width,int height,byte[] paint)
    {
        const int back=WizardRoomArt.BasementLadderLift,front=back-1;
        var builder=new Builder();
        var columns=new ulong[width];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
            if(paint[y*width+x]!=0)columns[x]|=1ul<<y;
        for(int left=0;left<width;)
        {
            int right=left+1;
            while(right<width && columns[right]==columns[left])right++;
            bool Painted(int row)=>(columns[left] & (1ul<<row))!=0;
            for(int y=0;y<height;)
            {
                if(!Painted(y)){y++;continue;}
                int first=y++;
                while(y<height && Painted(y))y++;
                // The boards sit on the wall at the back edge. The bottom
                // bevel reaches the floor and preserves the native toe.
                float top=height-first-back;
                var a=P(left,front,height-y-front);
                var b=P(right,front,height-y-front);
                var c=P(right,back,height-y-back);
                var d=P(left,back,height-y-back);
                var e=P(left,front,top);
                var f=P(right,front,top);
                var g=P(right,back,top);
                var h=P(left,back,top);
                builder.Quad(a,b,f,e,Vector3.UnitY);
                builder.Quad(d,h,g,c,-Vector3.UnitY);
                builder.Quad(a,d,c,b,new Vector3(0,1,-1));
                builder.Quad(e,f,g,h,Vector3.UnitZ);
                builder.Quad(a,e,h,d,-Vector3.UnitX);
                builder.Quad(b,c,g,f,Vector3.UnitX);
            }
            left=right;
        }
        return builder.SkinMeasuredFurniture(width,height,back,paint);
    }

    static Structure FitWizardBasementWall(int width,int height,byte[] paint)
    {
        const int thickness=3;
        var builder=new Builder();
        var tops=new int[width];
        for(int x=0;x<width;x++)
        {
            int first=0;
            while(first<height && paint[first*width+x]==0)first++;
            tops[x]=height-first-thickness;
        }
        // Cap breaks are read from the painted plank wall. Adjacent
        // columns share a wall plane and a single plumb foundation.
        for(int left=0;left<width;)
        {
            int top=tops[left],right=left+1;
            while(right<width && tops[right]==top)right++;
            if(top>0)builder.Box(left,right,0,thickness,0,top);
            left=right;
        }
        return builder.SkinMeasuredFurniture(width,height,thickness,paint);
    }

    static Structure FitWizardTrim(Design design,int height,byte[] paint)
    {
        const int wallHeight=12;
        int depth=height-wallHeight;
        var builder=new Builder();
        var (start,end)=WizardRoomArt.TrimEdges(design);
        // The repeated along-wall tiles paint a horizontal cap above a
        // plumb room-facing side, including the basement's wider edge.
        builder.Box(start,end,0,depth,0,wallHeight);
        return builder.SkinMeasuredFurniture(16,height,depth,paint);
    }

    static bool WizardShelf(int w,int h,int depth,float shelfTop,int x,int d,int z,int row,bool display)
    {
        if(d>=depth-2)return true;
        if(row>=h-12 && row<=h-4 && d<5)return true;
        if(z<=3)return x<8 || x>=w-8;
        if(z>shelfTop+1)return display && d>=4 && d<10;
        if(z>=shelfTop-1)return d>=1 && d<depth;
        if(x<3 || x>=w-3 || d>=depth-3)return true;
        return d>=3 && (row%8 is 0 or 1 || display || d>=7);
    }

    static bool WizardHearth(int x,int d,int z,int row)
    {
        if(row<28)return x is >=6 and <=25 && d is >=7 and <=15;
        if(row<47)return d>=3 && d<=17;
        if(x is <6 or >=26 || d>=15 || z<=4)return true;
        int edge=Math.Min(x-5,26-x);
        return z>=20+Math.Min(4,edge) || z<9 && d>=6 && row is >=61 and <=71;
    }

    static bool WizardTable(int x,int d,int z,int row,bool display)
    {
        if(z is >=9 and <=11 || z>=6 && z<9 && d<=4 && row is >=37 and <=40)return true;
        if(z<9)return (x<7 || x>=41) && (d<=3 || d>=22 && d<=25);
        return z<=17 && (display || x>=39 && row is >=23 and <=32);
    }

    static bool WizardChair(int x,int d,int z,int row)
    {
        if(z<4)return (x<5 || x>=11) && (d<3 || d>=7 && d<10);
        if(z<=9)return d<11;
        return row<18 && d>=6 && d<=10;
    }

    static bool WizardShrine(int x,int d,int z,int row)
    {
        // The pewter bowl stands in front of the empty recess. The two
        // creatures curl around it, and the horns occupy the back rim.
        if(row>=34 && x is >=16 and <32)return d<=7 && z<=11;
        if(x is >=16 and <32 && row is >=20 and <35)return d>=15;
        if(row<13)return d>=10 && d<=17;
        return d>=4 && d<=18 || z<=4;
    }

    readonly record struct VesselCourse(float Z,float X,float Width,float Depth,float Radius,float Power=2);

    void WizardCauldron()
    {
        // Rings were fitted to the native clay and rim boundaries. The
        // lower shoulder flares toward the footprint, while the mouth is
        // nearly elliptical with a separate horizontal liquid surface.
        VesselCourse[] courses={
            new(0,23.5f,13,13,10.125f,2.35f),new(1,23.9375f,14.625f,12.5f,10.375f,3.125f),
            new(2.5f,24,18.875f,13.125f,12.125f,3.125f),new(4.0625f,24,20.8125f,13.8125f,13.375f,2.9375f),
            new(6.0625f,24,20.7f,13.5625f,12.3125f,2.9f),new(8,24.125f,20.5625f,13.4375f,11.125f,2.625f),
            new(10,24,20.125f,13.375f,10.9375f,2.375f),new(12.25f,23.5f,19.1875f,13.5f,10.5f,1.85f),
            new(15,23.5f,18.625f,13.5f,10.375f,1.9125f),new(16.375f,23.875f,18.75f,13.5f,10.375f),
            new(17.375f,24,18.625f,13.5f,10.25f,1.975f),
            new(18.375f,24.1875f,18.5625f,14.75f,9.8125f,2.1f),new(19.25f,23.375f,18.3125f,13.5f,10.125f,2.1f),
            new(19.25f,23.375f,17.25f,13.5f,9.125f),new(17.25f,23.375f,16.625f,13.5f,8.5f),
            new(12.25f,23.375f,14,13.5f,6.75f)
        };
        Vase(courses,13);
        var liquid=new VesselCourse(17,23.375f,16.5f,13.5f,6.75f);
        for(int i=0;i<VesselSegments;i++)
        {
            (transparentFaces??=new()).Add(faces.Count);
            Tri(P(liquid.X,liquid.Depth,liquid.Z),VesselVertex(liquid,i),VesselVertex(liquid,i+1),Vector3.UnitZ);
        }
    }

    void WizardBarrel()
    {
        VesselCourse[] courses={
            new(0,8,4.5f,6.125f,5.25f),new(0,8.25f,6.875f,6.125f,5,2.625f),
            new(1.875f,8,8.025f,6.125f,5.75f,2.625f),new(8.25f,8,7.8f,6.25f,5.75f),
            new(16.25f,8,7.8f,6.25f,6),new(19.25f,8,6.2f,6.25f,3.75f,1.85f),
            new(21.25f,8,4.375f,6.25f,1.75f,1.85f),new(21.25f,8,3.75f,6.25f,1.375f),
            new(19.75f,8,3.5f,6.25f,1.25f)
        };
        Vase(courses,7);
    }

    const int VesselSegments=48;

    static Vector3 VesselVertex(VesselCourse a,int step)
    {
        float theta=step*(2*MathF.PI/VesselSegments);
        float c=MathF.Cos(theta),s=MathF.Sin(theta);
        float u=MathF.CopySign(MathF.Pow(MathF.Abs(c),2/a.Power),c);
        float v=MathF.CopySign(MathF.Pow(MathF.Abs(s),2/a.Power),s);
        return P(a.X+u*a.Width,a.Depth+v*a.Radius,a.Z);
    }

    void Vase(VesselCourse[] courses,int inner)
    {
        var first=courses[0];var last=courses[^1];
        for(int i=0;i<VesselSegments;i++)
        {
            Tri(P(first.X,first.Depth,first.Z),VesselVertex(first,i),VesselVertex(first,i+1),-Vector3.UnitZ);
            for(int k=1;k<courses.Length;k++)
            {
                var low=courses[k-1];var high=courses[k];
                var a=VesselVertex(low,i);var b=VesselVertex(low,i+1);
                var c=VesselVertex(high,i+1);var e=VesselVertex(high,i);
                var radial=(a+b+c+e)*.25f-P(high.X,high.Depth,(a.Z+c.Z)*.5f);
                bool flat=low.Z==high.Z;
                Quad(a,b,c,e,flat?(k<inner?-Vector3.UnitZ:Vector3.UnitZ):k>inner?-radial:radial);
            }
            Tri(P(last.X,last.Depth,last.Z),VesselVertex(last,i),VesselVertex(last,i+1),Vector3.UnitZ);
        }
    }
}
