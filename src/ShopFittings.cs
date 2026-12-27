namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitShopFixture(Sprite sprite,Cutout art,byte[] mask)
    {
        var model=sprite.Design;
        int w=sprite.Width,h=sprite.Height;
        int depth=model switch
        {
            Design.MapShopCheckout when w==96 && h==32=>22,
            Design.MapShopShelf when w==96 && h==48=>17,
            Design.MapShopGondola when w==32 && h==112=>84,
            Design.MapShopProduce when w==32 && h==48=>24,
            Design.MapShopProduceStand when w==16 && h==80=>72,
            _=>0
        };
        if(depth==0)return null;

        var builder=new Builder();
        bool Painted(int x,int y)=>(uint)y<h && mask[y*w+x]!=0;
        uint Ink(int x,int y)=>art.Pixel(sprite.X+x,sprite.Y+y);
        bool Solid(int x,int d,int z)
        {
            int row=h-1-d-z;
            if(!Painted(x,row) || !Painted(x,row-1))return false;
            var ink=Ink(x,row);
            return model switch
            {
                Design.MapShopCheckout=>Checkout(x,d,z,row,ink),
                Design.MapShopShelf=>StockShelf(x,d,z,row,ink),
                Design.MapShopGondola=>Gondola(x,d,z,row,ink),
                Design.MapShopProduce=>ProduceCase(x,d,z,row),
                _=>ProduceBins(x,d,z,row)
            };
        }

        builder.FurnitureVolume(w,h,depth,Solid,exterior:true);
        if(model==Design.MapShopCheckout)
        {
            // The two painted cases share the same recessed glass plane.
            // Trim and interior stock remain physical light blockers.
            int panes=builder.faces.Count;
            builder.Box(30,53,3.25f,3.75f,11,21.5f);
            builder.Box(30,53,3.25f,3.75f,.5f,8.25f);
            builder.transparentFaces=new(Enumerable.Range(panes,builder.faces.Count-panes));

            // Two separated tips are visible above the checkout plant.
            // Keep them at the same depth as the other leaves.
            foreach(var (x,row) in new[]{(84,2),(94,3)})
            {
                uint ink=Ink(x,row);
                if(!Painted(x,row) || (ink>>8&255)<(ink&255))continue;
                float z=h-row-11;
                builder.Box(x,x+1,10.25f,10.65f,z+.10f,z+.30f);
            }
            // A seam in the native strap is one painted texel high.
            for(int x=66;x<78;x++)
                if(Painted(x,0) && !Painted(x,1))
                    builder.Box(x,x+1,7.25f,7.65f,24,24.3f);
        }
        return builder.SkinMeasuredFurniture(w,h,depth,mask);
    }

    static bool Checkout(int x,int d,int z,int row,uint ink)
    {
        // The middle bay is the cold case. The gaps around its cap and
        // the open right-hand display are painted separately.
        bool chiller=x is >=29 and <55;
        bool leg=x<3 || x is >=26 and <=29 or >=53 and <=56 or >=93;
        if(z==0 || z is 5 or 12 || leg)return true;
        if(d>=17)return true;
        if(chiller && row is >=7 and <=28)return d>=4 && d<=13 && Merchandise(ink);
        if(x is >=11 and <=23 && row is >=6 and <=16)return d is >=6 and <=14;
        if(x>=81 && row<=13)return d is >=8 and <=14;
        if(x is >=63 and <=78 && row<=15)
        {
            // The upgrade pack occupies the recess on the counter. Its
            // curved front gets shallower at the two painted edge columns.
            float edge=(x-71.5f)/6;
            return d>=5+2*edge*edge && d<=12;
        }
        return d>=6;
    }

    static bool StockShelf(int x,int d,int z,int row,uint ink)
    {
        // The bright native shelf edges are at rows 22, 30, 38 and 45.
        // Recover level decks and keep the painted purple backing behind
        // the individual packages rather than casting it from the front.
        if(x<3 || x>=93 || d>=14)return true;
        if(z is 0 or 1 or 8 or 16 or 24)return true;
        if(row<22)return z>=23 && d is >=4 and <=12 && Merchandise(ink);
        return d is >=4 and <=12 && Merchandise(ink);
    }

    static bool Gondola(int x,int d,int z,int row,uint ink)
    {
        // The pale center strip runs along the aisle. The product
        // decks on each side are lower and continue along the same Y axis.
        if(x is >=10 and <=21)return z==0 && row>=110 || d is >=2 and <=81 && z<=35;
        if(z is 0 or 3 or 11 or 18)return true;
        if(x is 0 or 31 || d>=79)return z<=20;
        if(row<78 && z>=18)return z<=27 && Merchandise(ink);
        return z<=20 && d>=2 && Merchandise(ink);
    }

    static bool ProduceCase(int x,int d,int z,int row)
    {
        // The bins' rear rim rises in the painted top panels. The two
        // bays share a center stile but have separate angled floors.
        bool divider=x<2 || x is 15 or 16 || x>=30;
        if(z<=1 || divider && z<=21)return true;
        if(row>=35)return d is >=1 and <=6 || d>=19;
        int floor=8+d/4;
        return z>=floor-1 && z<=floor+2 || d>=21 && z<=20;
    }

    static bool ProduceBins(int x,int d,int z,int row)
    {
        // These seven colors are crates running down the aisle, rather
        // than shelves stacked up a wall. Each native timber divider
        // spans the width at its own depth.
        if(x<2 || x>=14)return z<=14;
        if(z is 0 or 8 or 9)return true;
        bool rail=row is 3 or 4 or 13 or 14 or 25 or 26 or 35 or 36 or 46 or 47 or 56 or 57 or 67;
        return rail && z<=13 || z<=11 && d>=2;
    }

    static bool Merchandise(uint color)
    {
        int r=(int)(color&255),g=(int)(color>>8&255),b=(int)(color>>16&255);
        // Stock labels and contents differ from the pale violet boards.
        return r>b+22 || g>r+15 || g>b+7 || b>r+24 && g>r+8;
    }
}
