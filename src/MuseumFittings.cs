namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitMuseumCase(Sprite sprite,byte[] paint)
    {
        if(!MuseumArt.Case(sprite.Design))return null;
        int width=sprite.Width,height=sprite.Height;
        var runs=new (int Near,int Far)[width];
        for(int x=0;x<width;x++)
        {
            int first=0,last=height-1;
            while(first<height && paint[first*width+x]==0)first++;
            while(last>first && paint[last*width+x]==0)last--;
            if(first<height)
                runs[x]=(height-last-1,height-first-MuseumArt.TableTop);
        }

        int depth=runs.Max(r=>r.Far);
        if(depth<=0)return null;
        var builder=new Builder();
        // The native front ends in the same fourteen painted rows. The
        // first texel of each column then gives the actual reach of the
        // level top, including shallow wings and the long central stem.
        for(int x=0;x<width;)
        {
            var span=runs[x];
            int right=x+1;
            while(right<width && runs[right]==span)right++;
            if(span.Far>span.Near)
                builder.Box(x,right,span.Near,span.Far,0,MuseumArt.TableTop);
            x=right;
        }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    internal static Structure? FitMuseumExhibit(Sprite sprite,byte[] paint)
    {
        if(!MuseumArt.Exhibit(sprite.Design))return null;
        int width=sprite.Width,height=sprite.Height;
        const int support=MuseumArt.TableTop;
        int rows=height-support;
        int left=width,right=0,top=rows,bottom=0;
        bool Painted(int x,int y)=>(uint)y<rows && paint[y*width+x]!=0;
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;x++)
        {
            if(!Painted(x,y))continue;
            left=Math.Min(left,x);right=Math.Max(right,x+1);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
        }
        if(left==right || right==0)return null;
        var builder=new Builder();
        bool flat=sprite.Design==Design.MapMuseumRelicFlat ||
            sprite.Design==Design.MapMuseumBone && right-left>1.75f*(bottom-top);
        if(flat)
        {
            // The diagonal contour of a scroll is its footprint on the
            // case, including the rolled ends and gaps between them.
            const float surface=support+.45f;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;)
            {
                if(!Painted(x,y)){x++;continue;}
                int end=x+1;
                while(end<right && Painted(end,y))end++;
                float near=Math.Max(0,height-y-1-surface),far=height-y-surface;
                builder.Box(x,end,near,far,support,surface);
                x=end;
            }
            return builder.SkinMeasuredFurniture(width,height,Math.Max(1,rows-top),paint);
        }

        float front=rows-bottom;
        float breadth=Math.Max(1,(right-left)*(sprite.Design switch
        {
            Design.MapMuseumEgg=>.72f,
            Design.MapMuseumBone=>.40f,
            Design.MapMuseumGem=>.57f,
            _=>.60f
        }));
        float middle=front+breadth*.5f,center=(left+right)*.5f,half=(right-left)*.5f;
        int depth=Math.Clamp((int)MathF.Ceiling(front+breadth+1),1,rows);
        bool Solid(int x,int d,int z)
        {
            int y=height-1-d-z;
            if(z<support || !Painted(x,y) || !Painted(x,y-1))return false;
            if(z==support && d<=front+1)return true;
            float across=(x+.5f-center)/half;
            float radius=breadth*.5f*MathF.Sqrt(Math.Max(.08f,1-across*across));
            return MathF.Abs(d+.5f-middle)<=radius;
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        var fit=builder.SkinMeasuredFurniture(width,height,depth,paint);
        bool extended=false;
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            if(!Painted(x,y) || fit.Comparison.Hit(x,y,out _,out _))continue;
            // Complete single-pixel outlines on the same view ray as the
            // measured body. Keep every solid above the real case top.
            float d=Math.Clamp(middle,0,Math.Min(depth-1,rows-y-1));
            float z=height-y-1-d;
            builder.Box(x,x+1,d+.05f,d+.54f,z+.02f,z+.42f);
            extended=true;
        }
        return extended?builder.SkinMeasuredFurniture(width,height,depth,paint):fit;
    }

    internal static Structure? FitLibraryFixture(Sprite sprite,Cutout art,byte[] paint)
    {
        int width=sprite.Width,height=sprite.Height;
        var design=sprite.Design;
        int depth=design switch
        {
            Design.MapMuseumBookcase=>17,
            Design.MapMuseumFireplace=>23,
            Design.MapMuseumStudyDesk=>14,
            Design.MapMuseumReadingTable=>32,
            _=>0
        };
        if(depth==0)return null;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        bool Painted(int x,int row)=>(uint)row<height && paint[row*width+x]!=0;
        uint lampInk=design==Design.MapMuseumStudyDesk?Ink(26,6):0;
        bool lamp=lampInk>>24!=0 && (lampInk>>8&255)>(lampInk&255)+5;
        int shelfRight=width;
        if(design==Design.MapMuseumBookcase)
            while(shelfRight>0 && !Painted(shelfRight-1,10))shelfRight--;

        var builder=new Builder();
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return design switch
            {
                Design.MapMuseumBookcase=>LibraryShelves(width,height,shelfRight,x,d,z,row,Ink(x,row)),
                Design.MapMuseumFireplace=>LibraryHearth(x,d,z,row),
                Design.MapMuseumStudyDesk=>LibraryDesk(lamp,x,d,z,row),
                _=>ReadingTable(x,d,z,row)
            };
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool LibraryShelves(int width,int height,int right,int x,int d,int z,int row,uint ink)
    {
        if(z<=2)return (x is >=1 and <=6 || x>=right-7 && x<right) && (d<=4 || d>=12);
        if(row<17 && z>=height-17)return true;
        if(x<5 || x>=right-3 || width==112 && x is 55 or 56 || d>=14)return true;
        bool rail=height==48?row is 25 or 26 or 34 or 35 or >=42:
            row is 25 or 26 or 32 or 33 or 41 or 42 or 50 or 51 or >=58;
        if(rail)return true;
        // Burgundy recess pixels belong to the back of each compartment
        // while the spines sit a few units behind the exposed shelf lip.
        return d>=3 && ((ink&0xffffff)!=0x341d64 || d>=11);
    }

    static bool LibraryHearth(int x,int d,int z,int row)
    {
        if(z<=4)return true;
        if(row<=29)return x is >=3 and <=28 && d>=11;
        if(z>=25)return true;
        if(x<6 || x>=26 || d>=17)return true;
        return z<=8 || z>=20 && x is <9 or >=23;
    }

    static bool LibraryDesk(bool lamp,int x,int d,int z,int row)
    {
        if(z is >=10 and <=13 && d<=12)return true;
        if(z<10)
            return (x is >=1 and <=3 or >=28 and <=31) && (d<=4 || d>=8);
        if(!lamp || x is <22 or >30 || row>13)return false;
        if(row is 8 or 9)return x is >=25 and <=27 && d is >=6 and <=8;
        float across=(x+.5f-26.5f)/4.6f,along=(d+.5f-7.5f)/3.7f;
        return across*across+along*along<=1.12f && z<=22;
    }

    static bool ReadingTable(int x,int d,int z,int row)
    {
        if(z is >=12 and <=15)return d<=29;
        if(z<12 && (x is >=3 and <=7 or >=25 and <=29) && (d<=4 || d>=25))
            return true;
        // The lower slot is a shallow front shelf. Leave a real gap
        // underneath its painted set of books and the wooden apron.
        return z is >=6 and <=9 && d<=5 && row>=35;
    }
}
