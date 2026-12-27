using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitSaloonFixture(Sprite sprite,Cutout art,byte[] mask)
    {
        int width=sprite.Width,height=sprite.Height;
        int depth=sprite.Design switch
        {
            Design.MapSaloonArcade when width==16 && height==32=>14,
            Design.MapSaloonJukebox or Design.MapSaloonVendor when width==32 && height==48=>18,
            Design.MapSaloonPool when width==80 && height==48=>24,
            _=>0
        };
        if(depth==0)return null;

        var model=new Builder();
        bool arcade=sprite.Design==Design.MapSaloonArcade;
        var color=art.Pixel(sprite.X+8,sprite.Y+26);
        bool kart=arcade && (color>>16&255)>(color&255)+20;
        int screenTop=kart?11:9,screenBottom=kart?18:16;
        float bottomZ=kart?10.5f:12.5f,topZ=bottomZ+4.25f;
        const float bottomD=3.5f,topD=6.25f;
        bool Painted(int x,int y)=>(uint)y<height && mask[y*width+x]!=0;

        bool Occupied(int x,int d,int z)
        {
            int row=height-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            float y=d+.5f,level=z+.5f;
            if(arcade)
            {
                // Both cases have a level control shelf and a rearward
                // screen rake. The blue cabinet places both two rows lower.
                if(level>=bottomZ && level<=topZ)
                {
                    float front=bottomD+(topD-bottomD)*(level-bottomZ)/(topZ-bottomZ);
                    return y>=front+(x is >=4 and <12?.5f:-.8f);
                }
                float shelf=bottomZ-2;
                if(Math.Abs(level-shelf)<1)return y>=.5f;
                return level>topZ?y>=4:y>=1.5f;
            }
            if(sprite.Design==Design.MapSaloonVendor)
            {
                bool slot=x is >=11 and <=20 && row is >=42 and <=45;
                return y>=(slot?5:row<=4?1:2);
            }
            if(sprite.Design==Design.MapSaloonJukebox)
            {
                // The painted curved shoulders and matching end panels
                // stay on one shell, with the grille recessed between them.
                float across=(x-17.5f)/13;
                float front=1+2.8f*across*across;
                if(x is >=12 and <25 && row is >=16 and <24)front+=1.5f;
                return y>=front;
            }
            return PoolBody(x,d,z,row);
        }

        model.FurnitureVolume(width,height,depth,Occupied,exterior:true);
        if(arcade)
        {
            // Reconstruct the actual monitor as one sloped surface. Its
            // projected endpoints follow the visible inset rows.
            float upper=height-screenTop-topD;
            float lower=height-screenBottom-bottomD;
            model.Quad(P(4,bottomD,lower),P(12,bottomD,lower),
                P(12,topD,upper),P(4,topD,upper),Vector3.UnitY);
        }
        return model.SkinMeasuredFurniture(width,height,depth,mask);
    }

    static bool PoolBody(int x,int d,int z,int row)
    {
        // The native dark pocket mouths sit at x 7, 40 and 73 at each
        // rail. Keep the shallow pocket recess separate from the bed.
        bool pocket=(Math.Abs(x-7)<=1 || Math.Abs(x-40)<=1 || Math.Abs(x-73)<=1) && (d<=2 || d>=19);
        bool rail=x<7 || x>=73 || d<=2 || d>=20;
        if(pocket && z>=13)return false;
        if(z>=14 && z<(rail?18:16))return true;
        if(z>=10 && z<14 && (x<5 || x>=75 || d<3 || d>=21))return true;
        // Native open space below the curved apron runs between the
        // two pairs of feet. Its middle can overhang the felt supports.
        if(d<2 && row is >=34 and <44)return true;
        return d is >=1 and <=5 or >=17 and <=22 && (x<8 || x>=72) && z<14;
    }
}
