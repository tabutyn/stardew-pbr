using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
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
            builder.MapAnimalFixture(Design.MapAnimalBarrel);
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
