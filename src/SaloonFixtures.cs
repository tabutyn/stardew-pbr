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
            if(sprite.Design!=Design.MapSaloonPool && z==0 && row>=height-5)return true;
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
            model.Screen(4,12,bottomD,topD,lower,upper);
            if(kart)
            {
                model.Box(2.5f,4.75f,2.25f,3.75f,8,9.25f);
                model.Box(11.25f,13.5f,2.25f,3.75f,8,9.25f);
            }
            else
                model.Turn(12.5f,2.75f,.65f,.55f,10,(9.2f,.82f),(10.5f,.60f),(11f,1),(11.55f,.66f));
        }
        if(sprite.Design==Design.MapSaloonPool)
        {
            // The cue occupies its own narrow horizontal row of pixels
            // and rests on the felt. Its grip protrudes past the rail.
            model.Box(41,80,5.4f,5.85f,16,16.45f);
        }
        return model.SkinMeasuredFurniture(width,height,depth,mask);
    }

    static bool PoolBody(int x,int d,int z,int row)
    {
        // The native dark pocket mouths sit at x 7, 40 and 73 at each
        // rail. Keep the shallow pocket recess separate from the bed.
        bool pocket=(Math.Abs(x-7)<=1 || Math.Abs(x-40)<=1 || Math.Abs(x-73)<=1) &&
            d is >=1 and <=3 or >=19 and <=21;
        if(z==0 && row>=46 && (x<8 || x>=72))return true;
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
