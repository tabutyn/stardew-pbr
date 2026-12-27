using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitGlassRoomFrame(Sprite sprite,Cutout art,byte[] paint)
    {
        int width=sprite.Width,height=sprite.Height;
        int slope=sprite.Design switch
        {
            Design.MapGlassRear when width==256 && height==112=>0,
            Design.MapGlassLeft when width==16 && height==128=>1,
            Design.MapGlassRight when width==16 && height==128=>-1,
            _=>2
        };
        if(slope==2)return null;

        // The 16-texel side runs shift one projected row per column.
        // Undo that shift before tracing the rails. The resulting timber
        // stays level all the way to the rear pane at the inside corner.
        float Depth(float x)=>slope==0?0:slope>0?x:width-x;
        var sections=new byte[paint.Length];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int i=y*width+x;
            if(paint[i]==0)continue;
            uint ink=art.Pixel(sprite.X+x,sprite.Y+y);
            int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
            int level=y+(int)Depth(x+.5f);
            if((uint)level>=height || GlassRoomArt.Backdrop(r,g,b))
            {
                paint[i]=0;
                continue;
            }
            sections[level*width+x]=GlassRoomArt.Glazing(r,g,b)?(byte)2:(byte)1;
        }

        var builder=new Builder();
        var normal=Vector3.Normalize(new Vector3(slope,1,0));
        float adjust=slope==0?0:.5f;
        for(byte material=1;material<=2;material++)
        {
            int start=builder.faces.Count;
            for(int y=0;y<height;y++)
            for(int x=0;x<width;)
            {
                if(sections[y*width+x]!=material){x++;continue;}
                int right=x+1,bottom=y+1;
                while(right<width && sections[y*width+right]==material)right++;
                while(bottom<height && Same(bottom))bottom++;
                for(int row=y;row<bottom;row++)Array.Clear(sections,row*width+x,right-x);
                float low=height-bottom-adjust,high=Math.Min(GlassRoomArt.RailHeight,height-y-adjust);
                if(low>=high){x=right;continue;}
                if(material==1)
                    builder.GlassTimber(x,right,Depth(x),Depth(right),low,high,normal);
                else
                {
                    const float inset=.66f;
                    builder.Quad(P(x,Depth(x)+inset,low-inset),P(right,Depth(right)+inset,low-inset),
                        P(right,Depth(right)+inset,high-inset),P(x,Depth(x)+inset,high-inset),normal);
                }
                x=right;

                bool Same(int row)
                {
                    for(int u=x;u<right;u++)if(sections[row*width+u]!=material)return false;
                    return true;
                }
            }
            if(material==2)builder.transparentFaces=new(Enumerable.Range(start,builder.faces.Count-start));
        }
        // The orange strip turns in plan over both diagonal bays. Trace
        // each column to the first pane, excluding black backdrop. The top
        // spans those exact projected rows at one height across all bays.
        const int cap=GlassRoomArt.RailHeight;
        for(int x=0;x<width;x++)
        {
            int first=0;
            while(first<32 && paint[first*width+x]==0)first++;
            if(first>=32)continue;
            int end=first;
            while(end<32 && paint[end*width+x]!=0)
            {
                var ink=art.Pixel(sprite.X+x,sprite.Y+end);
                if(GlassRoomArt.Glazing((int)(ink&255),(int)(ink>>8&255),(int)(ink>>16&255)))break;
                end++;
            }
            // A full-height mullion still has only one rail.
            end=Math.Min(end,height-cap-(int)Depth(x+.5f)+8);
            if(end>first)builder.Box(x,x+1,height-cap-end,height-cap-first,cap-1,cap);
        }
        return builder.SkinMeasuredFurniture(width,height,slope==0?8:24,paint,forward:8);
    }

    void GlassTimber(int left,int right,float start,float finish,float low,float high,Vector3 normal)
    {
        const float thickness=.82f;
        var a=P(left,start,low);var b=P(right,finish,low);
        var c=P(right,finish,high-thickness);var d=P(left,start,high-thickness);
        var offset=-Vector3.UnitY*thickness;
        Quad(a,b,c,d,normal);
        Quad(a+offset,d+offset,c+offset,b+offset,-normal);
        Quad(d,c,c+offset,d+offset,Vector3.UnitZ);
        Quad(a,a+offset,b+offset,b,-Vector3.UnitZ);
        Quad(a,d,d+offset,a+offset,-Vector3.UnitX);
        Quad(b,b+offset,c+offset,c,Vector3.UnitX);
    }

    internal static Structure? FitGreenhouseFixture(Sprite sprite,Cutout art,byte[] paint)
    {
        int width=sprite.Width,height=sprite.Height;
        int depth=(sprite.Design,width,height) switch
        {
            // The trough's native base starts 16 units in front of the
            // rear sill. Keep the plant and its shadow on the room side.
            (Design.MapGlassPlanter,32,32)=>16,
            (Design.MapGlassShelf,32,32)=>15,
            (Design.MapGlassHose,16,16)=>12,
            (Design.MapAnimalBasin,32,32)=>15,
            (Design.MapAnimalBarrel,16,32)=>13,
            _=>0
        };
        if(depth==0)return null;
        var builder=new Builder();
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        bool Painted(int x,int y)=>(uint)y<height && paint[y*width+x]!=0;
        bool Solid(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            return sprite.Design switch
            {
                Design.MapGlassPlanter=>GreenhousePlanter(x,d,z,row,Ink(x,row)),
                Design.MapGlassShelf=>GreenhouseTools(x,d,z,row),
                Design.MapGlassHose=>GreenhouseHose(x,d,z,row),
                _=>false
            };
        }
        if(sprite.Design==Design.MapAnimalBarrel)
        {
            // Lid spans rows 3..12, with a flat ring at Z19.
            builder.Turn(8,6.75f,7.9f,6.2f,24,(0,.8f),(4,.96f),(11,1),(17,.92f),(19,.86f));
        }
        else if(sprite.Design==Design.MapAnimalBasin)
        {
            // Both livestock and glasshouse atlas frames put the blue
            // strip at rows 15..20. End the front lip exactly at row 21.
            builder.Box(2,30,2,13,0,3);
            builder.Box(1,31,2,3,3,8);
            builder.Box(1,31,10,13,3,9);
            builder.Box(1,3,3,10,3,8);
            builder.Box(29,31,3,10,3,8);
            int water=builder.faces.Count;
            const float level=7.5f;
            builder.Quad(P(3,3,level),P(29,3,level),P(29,10,level),P(3,10,level),Vector3.UnitZ);
            builder.transparentFaces=new(Enumerable.Range(water,builder.faces.Count-water));
        }
        else builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        if(sprite.Design==Design.MapGlassShelf)
        {
            builder.ClayPot(24);
            builder.DisplayRod(P(8.5f,6,6),P(8.5f,10.4f,19),1.3f,1.35f,16);
            // The top of the rake is a thin grip. Its three-texel
            // opening remains clear between the crosspieces and shaft.
            foreach(var (left,right,row) in new[]{(6,11,0),(6,7,1),(10,11,1),(6,11,2)})
                if(Painted(left,row))
                {
                    float z=height-11-row;
                    builder.Box(left,right,10.15f,10.65f,z+.02f,z+.31f);
                }
        }
        if(sprite.Design==Design.MapGlassPlanter)
            // These native leaf tips are one texel tall. The rest of
            // the crown is a fitted volume across the trough.
            foreach(var (x,row) in new[]{(14,6),(17,6),(23,6),(2,10),(30,15)})
                if(Painted(x,row))
                {
                    float z=height-12-row;
                    builder.Box(x,x+1,11.2f,11.58f,z+.01f,z+.31f);
                }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    static bool GreenhousePlanter(int x,int d,int z,int row,uint ink)
    {
        if(z<=3)return d<=15 && (x is >=1 and <=30 || row is 28 or 29);
        if(z<=8 && (row>=22 || x<2 || x>=30 || d>=14))return true;
        // Keep the layered crown over the actual trough. The low stone
        // lip remains level under either the hanging or upright art.
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        return d>=3 && (g>r+2 && g>b+3 || r==59 && g==59 && b==59) && (z<=10 || d>=5);
    }

    static bool GreenhouseTools(int x,int d,int z,int row)=>
        x<16 && row>=19 && (z<=1 && d<=2 || d is >=2 and <=8 && (z>=3 || x is 4 or 6 or 8 or 10 or 12));

    static bool GreenhouseHose(int x,int d,int z,int row)
    {
        if(row<=7 && x>=5)return d>=6 && z<=6;
        float across=(x+.5f-5.5f)/5.65f,along=(d+.5f-4.75f)/3.65f;
        float radius=across*across+along*along;
        return z<=4 && radius is >=.19f and <=1.12f || x is >=4 and <=7 && d>=5 && z<=6;
    }
}
