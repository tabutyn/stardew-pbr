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

    internal static Structure FitSaloonCounter(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=192,h=64;
        // Tile 949 starts the painted apron exactly 14 pixels above
        // the floor. The returns and main worktop share that level.
        const float top=14;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var rear=new float[w];
        for(int x=0;x<w;x++)
        {
            int y=0;
            while(y<h && !Ink(x,y))y++;
            rear[x]=Math.Max(1,h-y-top);
        }

        var builder=new Builder();
        int depth=builder.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
        {
            // The back edge of the open bartender area comes from the
            // first painted top pixel in each column, not a wide box.
            float back=(rear[Math.Clamp(x-1,0,w-1)]+rear[Math.Min(x,w-1)])*.5f;
            float p=h-y;
            float z=Math.Min(p,top);
            int xx=Math.Min(x,w-1),yy=Math.Min(y,h-1);
            uint color=pixel(xx,yy);
            if(y>h-top+1 && y<h-1 && (color&0xffffff) is 0x271759 or 0x1b2b68)
                z=Math.Max(0,z-.55f);
            return(z,Math.Clamp(p-back,0,Math.Max(0,z-.22f)));
        },compact:true);
        bool Hardware(int x,int y,bool tap)
        {
            if(!Ink(x,y) || (tap?x<176 || y is <16 or >=32:x is <32 or >=48 || y is <32 or >=48))
                return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return b>=r-6 && Math.Abs(r-g)<28 || g>r+60 && b<r;
        }
        foreach(bool tap in new[]{false,true})
            depth=Math.Max(depth,builder.AppendPaintedVolume(w,h,(x,y)=>Hardware(x,y,tap),(x,y,n)=>
            {
                float cap=top+(tap?1.6f:2.7f)+n*.14f;
                return(Math.Min(h-y,cap),Math.Min(h-y,top-.18f));
            },compact:true));
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitSaloonCooler(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=32,h=48;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Metal(int x,int y)=>x<16 && Ink(x,y) && (pixel(x,y)&0xffffff) is
            0x999d9d or 0x8c8484 or 0x786868 or 0xa8b9b9 or 0x4c3232 or 0xb4d1d1 or 0x594040;
        int last=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<16;x++)
            if(Metal(x,y))last=y+1;
        float toe=h-last;

        var builder=new Builder();
        int depth=builder.AppendPaintedVolume(w,h,Metal,(x,y,n)=>
        {
            float p=h-y;
            float bevel=x is <2 or >13?.75f:.3f;
            float join=y is 15 or 16?.62f:0;
            float z=Math.Max(0,p-toe-bevel-join);
            return(z,Math.Max(0,Math.Min(z-.3f,p-toe-7.2f)));
        },compact:true);
        depth=Math.Max(depth,builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Metal(x,y),(x,y,n)=>
        {
            // The companion tile's wood turns behind the door and
            // continues onto the bar. It is not part of the metal case.
            float z=Math.Min(h-y,16.5f+.15f*n);
            return(z,Math.Max(0,Math.Min(z-.25f,14)));
        },compact:true));
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitSaloonHearth(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=32,h=80;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Poker(int x,int y)=>x is >=2 and <=6 && y is >=57 and <=72 && Ink(x,y) &&
            (pixel(x,y)&0xffffff) is 0x3d3441 or 0x5e5763 or 0x463d4c;
        int last=h;
        while(last>0 && !Enumerable.Range(0,w).Any(x=>Ink(x,last-1)))last--;
        float toe=h-last;

        var builder=new Builder();
        int depth=builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Poker(x,y),(x,y,_) =>
        {
            float p=h-y;
            uint color=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            // The chimney sits against the wall above the brass surround.
            // The lower hood slopes forward into the upright brick jambs.
            float front=y<35?14.6f:y<48?14.6f-(y-35)*.87f:3.3f;
            if(y is >=28 and <=37 && x is <=7 or >=25)front=10.6f;
            if(y>=74)front=toe+.25f;
            else if((color&0xffffff) is 0x21245d or 0x1c223f)front+=.32f;

            // Read the stepped arch and the depth behind the arch. The
            // printed flame and grate stay within that same recess.
            int jamb=y<=48?11:y<=53?8:7;
            if(y is >=47 and <=72 && x>=jamb && x<=w-jamb)
                front=Math.Min(13.1f,p-.8f);
            if(y is >=3 and <=5 && (color&0xffffff)==0x1e1e1e)front+=.82f;
            if(x is >=2 and <=6 && y is >=57 and <=72)front+=.48f;
            float z=Math.Max(0,p-front);
            return(z,Math.Clamp(p-21.5f,0,z));
        },compact:true);
        depth=Math.Max(depth,builder.AppendPaintedVolume(w,h,Poker,(x,y,_) =>
        {
            float p=h-y;
            return(Math.Max(0,p-2.25f),Math.Max(0,p-3.95f));
        },compact:true));

        // The dressed face wraps the grounded masonry. Close the
        // stone jambs and rear stack without filling the open mouth.
        builder.Box(1,6.8f,3.8f,18,0,27);
        builder.Box(25.2f,31,3.8f,18,0,27);
        builder.Box(6.8f,25.2f,14,21,0,29);
        builder.Box(6.15f,25.85f,15.5f,21,26,58.5f);

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitSaloonBear(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=32,h=64;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var rim=new int[w];
        for(int x=0;x<w;x++)
        {
            rim[x]=-1;
            for(int y=46;y<=55;y++)
                if(Ink(x,y) && (pixel(x,y)&0xffffff)==0x1471d3){rim[x]=y;break;}
        }
        int RimAt(int x)
        {
            // Narrow shadow-colored runs in the rim are between the
            // actual brass-colored highlights in the native carving.
            for(int step=0;step<w;step++)
            {
                if(x-step>=0 && rim[x-step]>=0)return rim[x-step];
                if(x+step<w && rim[x+step]>=0)return rim[x+step];
            }
            return 55;
        }
        var baseRows=Enumerable.Range(0,w).Select(x=>RimAt(x)-3).ToArray();
        bool Base(int x,int y)=>Ink(x,y) && y>=baseRows[x];
        bool Carving(int x,int y)=>Ink(x,y) && !Base(x,y);
        var sections=new (float Center,float Radius)[h+1];
        for(int y=0;y<=h;y++)
        {
            int left=w,right=0;
            for(int x=0;x<w;x++)
                if(Carving(x,Math.Min(y,h-1)))
                {
                    left=Math.Min(left,x);
                    right=Math.Max(right,x+1);
                }
            sections[y]=left<right?((left+right)*.5f,(right-left)*.5f):(16,8);
        }

        var builder=new Builder();
        int depth=builder.AppendPaintedVolume(w,h,Base,(x,y,n)=>
        {
            float edge=MathF.Abs(x-16f)/15;
            float p=h-y;
            float front=1.05f+2.65f*edge*edge;
            float z=Math.Clamp(p-front,0,8.4f-.4f*edge);
            return(z,Math.Clamp(p-15.1f,0,Math.Max(0,z-.15f)));
        },compact:true);
        depth=Math.Max(depth,builder.AppendPaintedVolume(w,h,Carving,(x,y,n)=>
        {
            var (center,radius)=sections[y];
            float u=Math.Clamp((x-center)/radius,-1,1);
            float cross=MathF.Sqrt(Math.Max(0,1-u*u));
            float body=y<6?2.5f:y<19?5.1f:y<42?6.3f:4.4f;
            float p=h-y;
            float z=p-11.5f+body*cross;
            uint c=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            int red=(int)(c&255);
            // Printed snout and paws sit proud of the carved mouth,
            // forearm seams and the recess between the hind feet.
            if(x is >=10 and <=21 && y is >=8 and <=16)
                z+=red<112?-1.2f:1.05f;
            if(y is >=20 and <41 && MathF.Abs(x-center)>radius*.55f)
                z+=red<114?-.65f:.85f;
            if(y>=43 && x is >=13 and <=18 && red<115)z-=2.1f;
            z=Math.Clamp(z,Math.Min(p,7.9f),p);
            float far=Math.Clamp(p-11.5f-body*.58f*cross,Math.Min(p,7.75f),p);
            return(z,Math.Min(far,z));
        },compact:true));

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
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
