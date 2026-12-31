using System.Numerics;

namespace StardewPBR;

internal static class TownFestivalArt
{
    internal static bool WinterFeast(Design model)=>model is Design.MapWinterFeastRoast or Design.MapWinterFeastPudding;
    internal static bool SpiritFeast(Design model)=>model is Design.MapSpiritFeastCarved or Design.MapSpiritFeastHarvest;
    internal static bool Buffet(Design model)=>model is Design.MapEggSaladBuffet or Design.MapEggPunchBuffet ||
        WinterFeast(model) || SpiritFeast(model);
    internal static int BuffetWidth(Design model)=>SpiritFeast(model)?64:WinterFeast(model)?48:32;
    internal static int BuffetHeight(Design model)=>SpiritFeast(model)?64:80;
    internal static bool ChairTile(Design model,int y,int tile)=>(uint)y<2 &&
        (model==Design.MapFestivalChairLeft && tile==8+32*y || model==Design.MapFestivalChairRight && tile==10+32*y);
    internal static bool Gift(Design model)=>model is
        Design.MapWinterGiftBlue or Design.MapWinterGiftRed or Design.MapWinterGiftGreen or Design.MapWinterSweets;
    internal static Design GiftDesign(int tile)=>tile switch
    {
        728=>Design.MapWinterGiftBlue,
        729=>Design.MapWinterGiftRed,
        730=>Design.MapWinterGiftGreen,
        731=>Design.MapWinterSweets,
        _=>Design.None
    };
    internal static bool Model(Design model)=>Buffet(model) || Gift(model) || FairDisplayArt.Model(model) ||
        model is Design.MapFairTent or Design.MapFairCabinet or Design.MapWinterTree or Design.MapFestivalChairLeft or Design.MapFestivalChairRight;

    internal static bool DecoratedCrown(int x,int y,int tile)=>x is 1 or 2 &&
        y is 0 or 1 && tile==584+y*32+x;
    internal static bool DecoratedBough(int x,int y,int tile)
    {
        if(y==1)return x==3 && tile==889;
        return y is >=2 and <=5 && (uint)x<4 && tile==919+(y-2)*32+(x==0?0:x==3?2:1);
    }

    internal static bool TentTile(int x,int y,int tile)
    {
        if((uint)x>=6 || (uint)y>=5)return false;
        if(tile==113+32*y+x)return true;
        if(y<2)return false;
        if(x is >=1 and <=4 && tile==21+(y-2)*32+x)return true;
        if(x is not (2 or 3))return false;
        // Different shops and games replace only the center pair. The
        // red and white tent shell keeps its own complete native course.
        return y switch
        {
            2=>tile is >=432 and <=447,
            3=>tile is >=464 and <=479,
            4=>tile is >=492 and <=511,
            _=>false
        };
    }

    internal static bool CabinetTile(int x,int y,int tile)=>(uint)x<2 && (uint)y<3 && tile==111+32*y+x;

    internal static bool Canvas(uint ink)=>(ink&0xffffff) is
        0xcdcdf2 or 0x2b2ed3 or 0xfcfcfc or 0x383bff or 0x3324a0 or 0x371b7a or 0x9a9dff;

    internal static float CabinetSurface(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=9 and <=22 && y is >=5 and <=13 && r<95 && g<78)return -.95f;
        // Vent slots and the backs of the two display shelves sit below
        // the face. Raised fruit and the shelf lip follow their own ink.
        if(x is >=3 and <=28 && y is >=17 and <=34)
        {
            if(r<85 && g<70 && b<74)return -1.35f;
            if(r>g+27 && g>b+6)return .75f;
        }
        return 0;
    }


    internal static bool BuffetTile(Design model,int x,int y,int tile)
    {
        int rows=BuffetHeight(model)/16;
        if(!Buffet(model) || (uint)x>=BuffetWidth(model)/16 || (uint)y>=rows)return false;
        int start=model switch
        {
            Design.MapEggSaladBuffet=>72,Design.MapWinterFeastRoast=>761,Design.MapWinterFeastPudding=>758,
            Design.MapSpiritFeastCarved=>576,Design.MapSpiritFeastHarvest=>580,_=>0
        };
        int foot=SpiritFeast(model)?672:WinterFeast(model)?886:128;
        return tile==(y==rows-1?foot+x:start+y*32+x);
    }

    internal static bool Cloth(uint ink)=>(ink&0xffffff) is
        0xd1ebba or 0x2b653a or 0x6ba46b or 0xf1fce8 or 0x3700ff or 0x44009e or 0x001469;

    internal static bool SpiritCloth(uint ink)=>(ink&0xffffff) is 0x007bff or 0x1f57c1;
}

internal sealed partial class Builder
{
    const float Tabletop=16;

    enum Dish { Plate, Bowl, Bottle, Cup, Gourd, CarvedGourd }
    readonly record struct BuffetPiece(int Left,int Top,int Right,int Bottom,float Rise,Dish Form);
    static readonly BuffetPiece[] SaladBuffet={
        new(9,4,31,23,4.4f,Dish.Bowl),new(5,4,9,10,2.25f,Dish.Cup),
        new(4,20,11,26,1.55f,Dish.Plate),new(4,27,11,42,5.45f,Dish.Bottle),
        new(13,24,21,38,5.25f,Dish.Bottle),new(13,39,29,48,1.7f,Dish.Plate),
        new(3,43,7,49,2.25f,Dish.Cup),new(6,50,26,61,1.9f,Dish.Plate)
    };
    static readonly BuffetPiece[] PunchBuffet={
        new(4,4,18,13,1.6f,Dish.Plate),new(16,10,30,18,1.65f,Dish.Plate),
        new(4,13,18,23,2.25f,Dish.Bowl),new(16,20,27,28,2f,Dish.Bowl),
        new(4,24,15,33,1.55f,Dish.Plate),new(23,27,30,33,1.45f,Dish.Plate),
        new(9,33,31,51,4.55f,Dish.Bowl),new(3,42,7,48,2.15f,Dish.Cup),
        new(5,49,10,55,2.1f,Dish.Cup),new(12,54,23,61,1.55f,Dish.Plate),
        new(3,56,10,62,1.35f,Dish.Plate)
    };

    static readonly BuffetPiece[] RoastFeast={
        new(30,47,45,61,3.25f,Dish.Bowl),new(9,22,22,34,2.6f,Dish.Bowl),
        new(4,38,31,51,3.75f,Dish.Bowl),new(28,2,35,16,5.35f,Dish.Bottle),
        new(37,2,44,16,5.35f,Dish.Bottle),new(34,37,43,42,1.05f,Dish.Plate),
        new(25,21,38,31,2.6f,Dish.Bowl),new(13,12,22,17,1.05f,Dish.Plate),
        new(7,55,16,60,1.05f,Dish.Plate)
    };
    static readonly BuffetPiece[] PuddingFeast={
        new(16,9,43,22,3.85f,Dish.Bowl),new(4,25,25,41,4.2f,Dish.Bowl),
        new(14,46,21,60,5.35f,Dish.Bottle),new(5,7,14,12,1.05f,Dish.Plate),
        new(25,39,43,52,3.25f,Dish.Bowl),new(5,18,14,23,1.05f,Dish.Plate),
        new(5,46,12,60,5.35f,Dish.Bottle),new(34,57,43,62,1.05f,Dish.Plate),
        new(30,26,43,37,2.65f,Dish.Bowl)
    };

    static readonly BuffetPiece[] CarvedFeast={
        new(7,4,20,15,2.9f,Dish.Bowl),new(28,8,39,16,1.15f,Dish.Plate),
        new(42,2,60,16,4.15f,Dish.Bowl),new(6,16,13,32,5.35f,Dish.Bottle),
        new(24,17,40,32,5.25f,Dish.CarvedGourd),new(22,29,30,45,5.35f,Dish.Bottle),
        new(49,19,60,27,1.1f,Dish.Plate),new(45,29,59,39,2.55f,Dish.Bowl),
        new(5,37,16,45,1.15f,Dish.Plate)
    };
    static readonly BuffetPiece[] HarvestFeast={
        new(5,2,21,17,3.3f,Dish.Bowl),new(27,4,40,16,2.85f,Dish.Bowl),
        new(44,3,59,14,3.35f,Dish.Bowl),new(24,16,40,32,5.45f,Dish.Gourd),
        new(43,16,55,23,1.15f,Dish.Plate),new(9,26,21,33,1.1f,Dish.Plate),
        new(5,37,16,44,1.1f,Dish.Plate),new(22,30,30,44,5.35f,Dish.Bottle),
        new(42,24,50,40,5.35f,Dish.Bottle),new(51,25,58,41,5.35f,Dish.Bottle)
    };

    static float BuffetLeg(int width,bool right)=>width switch
    {
        64=>right?58.5f:4.5f,
        48=>right?43:4.5f,
        _=>right?28:3
    };
    static float BuffetFarLeg(int width)=>width switch {64=>43.8f,48=>55.6f,_=>60.9f};
    void PlainBuffet(int width)
    {
        Box(.35f,width-.35f,1,width==64?50.8f:63.75f,14.45f,Tabletop);
        Box(.35f,width-.35f,.5f,2.15f,4.7f,Tabletop);
        foreach(bool right in new[]{false,true})
        foreach(float depth in new[]{1f,BuffetFarLeg(width)})
        {
            float x=BuffetLeg(width,right);
            Box(x-1.2f,x+1.2f,depth,depth+2.25f,0,14.45f);
        }
    }

    internal static Structure FitTownBuffet(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        var builder=new Builder();
        int width=TownFestivalArt.BuffetWidth(design),height=TownFestivalArt.BuffetHeight(design);
        int edge=height-16;
        bool Ink(int x,int y)=>(uint)x<width && (uint)y<height &&
            mask[y*width+x]!=0;
        // The last native course supplies the cloth overhang and the two
        // visible feet. The upper courses are the horizontal tabletop.
        builder.AppendPaintedVolume(width,height,(x,y)=>Ink(x,y) && y<edge,
            (_,y,_)=>(Math.Min(Tabletop,height-y),14.45f),compact:true);
        builder.AppendPaintedVolume(width,height,(x,y)=>Ink(x,y) && y>=edge,
            (_,y,_)=>(Math.Max(0,height-y-.35f),Math.Max(0,height-y-2.1f)),compact:true);
        float farLeg=BuffetFarLeg(width);
        foreach(bool right in new[]{false,true})
        {
            float x=BuffetLeg(width,right);
            builder.Box(x-1.17f,x+1.17f,farLeg,farLeg+2.25f,0,14.45f);
        }

        var dishes=design switch
        {
            Design.MapEggSaladBuffet=>SaladBuffet,Design.MapWinterFeastRoast=>RoastFeast,
            Design.MapWinterFeastPudding=>PuddingFeast,Design.MapSpiritFeastCarved=>CarvedFeast,
            Design.MapSpiritFeastHarvest=>HarvestFeast,_=>PunchBuffet
        };
        foreach(var dish in dishes)builder.BuffetDish(width,height,dish,Ink,pixel);

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var table=new Structure(faces.ToArray(),width,height,width==64?52:66,true,separateShadowParts:true);
        table.UsePaintedContacts();
        return table;
    }

    void PlainFestivalChair(bool right)
    {
        float x=right?10.5f:5.5f;
        Box(x-1.1f,x+1.1f,9.3f,11.4f,4.3f,16);
        Box(right?2.55f:4.2f,right?11.8f:13.6f,2.55f,10.15f,6.8f,8.55f);
        foreach(int side in new[]{-1,1})
        {
            float leg=side<0?(right?2.2f:4f):(right?11.6f:13.7f);
            TownRod(P(leg,2.25f,7.4f),P(leg+.58f*side,.8f,.18f),1.12f,.65f);
            TownRod(P(leg,10.2f,7.4f),P(leg+.42f*side,10.6f,.18f),1.02f,.62f);
        }
    }

    internal static Structure FitFestivalChair(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y<16,(_,y,n)=>
        {
            float z=Math.Min(h-y,22.2f-y+.2f*n);
            return(z,Math.Max(0,z-1.6f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y is >=16 and <=25,(x,y,_)=>
        {
            uint c=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            bool cushion=g>r+16 && g>=b;
            float z=Math.Min(h-y,cushion?8.7f:y>=22?7.55f:8.05f);
            return(z,Math.Max(0,z-1.6f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>=26,(_,y,_)=>
        {
            float z=Math.Max(.14f,h-y-.52f);
            return(z,Math.Max(0,z-1.45f));
        },compact:true);
        bool right=design==Design.MapFestivalChairRight;
        // The far feet remain tucked beneath the native seat present
        // on rows 17–24, on the corresponding side of each version.
        foreach(float x in right?new[]{3.5f,10.3f}:new[]{5.25f,12.8f})
            builder.Box(x-1.06f,x+1.06f,7.05f,7.65f,0,7.2f);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,15,true,separateShadowParts:true){NativeContacts=true};
    }

    void TownFairTent()
    {
        // The cloth opens onto an inset counter and the two real feet.
        Eaves(2,32,1.4f,(2,8),(17,40),(46,51),(50,51),(80,40),(94,8));
        Box(8,12,3,10,0,18);
        Box(84,88,3,10,0,18);
        Box(31,64,4,17,0,16);
    }

    void TownFairCabinet()
    {
        Box(3,7,3.2f,10.2f,0,9);
        Box(25,29,3.2f,10.2f,0,9);
        Box(.6f,31.4f,2,14.3f,5.7f,10);
        Box(2,30,4.6f,14.3f,10,30.4f);
        Box(1,3.35f,2.3f,14,10,31.1f);
        Box(28.65f,31,2.3f,14,10,31.1f);
        Box(2.8f,29.2f,1.9f,8.6f,13.3f,14.6f);
        Box(2.8f,29.2f,1.9f,8.6f,21.2f,22.55f);
        Box(.35f,31.65f,1.4f,14.5f,29.4f,32.6f);
    }

    internal static Structure FitTownFairTent(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=96,h=80;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Portal(int x,int y)=>x is >=30 and <68 && y is >=38 and <80 && !TownFestivalArt.Canvas(pixel(x,y));
        float Curtain(int x,int y)
        {
            // The apex is at x48. Follow the four native folds outward
            // to the stakes. Near and far cloth skins leave air between.
            float radius=(x-48)/46.5f;
            float centered=MathF.Sqrt(Math.Max(0,1-radius*radius));
            float front=2.3f+(1-centered)*5.3f;
            // Preserve the taper with a shared roof pitch, so long
            // strips on a single fold can be submitted together.
            float d=front+Math.Max(0,25.85f-y*(25.85f/39));
            return Math.Clamp(h-y-d,0,h-y);
        }
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Portal(x,y),(x,y,_)=>
        {
            float z=Curtain(x,y);
            return(z,Math.Max(0,z-1.1f));
        },compact:true);
        bool FarCanvas(int x,int y)=>Ink(x,y) && !Portal(x,y) && TownFestivalArt.Canvas(pixel(x,y));
        builder.AppendPaintedVolume(w,h,FarCanvas,(x,y,_)=>
        {
            float lateral=Math.Clamp((x-48)/47f,-1,1);
            float width=MathF.Sqrt(1-lateral*lateral);
            float separation=Math.Min(width*20,Math.Clamp(y*.61f,1.3f,20));
            float rear=Math.Max(0,Curtain(x,y)-separation);
            return(rear,Math.Max(0,rear-.8f));
        },compact:true);
        // The original painted vendor and packing are behind the canvas
        // opening. The wood counter moves forward at the lower ledge.
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Portal(x,y),(x,y,_)=>
        {
            float d=y<60?11.9f:3.3f;
            float z=Math.Max(0,h-y-d);
            return(z,Math.Max(0,z-(y<60?1.65f:3.5f)));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var tent=new Structure(faces.ToArray(),w,h,42,true,separateShadowParts:true);
        tent.UsePaintedContacts();
        return tent;
    }

    void WinterTree()
    {
        Box(30.65f,33.4f,12.25f,15.1f,0,48);
        Turn(32,14,30,12,12,(7,.97f),(24,1),(25,.65f),(49,.68f),(50,.33f),(71,.35f),(81,.025f));
    }

    internal static Structure FitWinterTree(byte[] mask,Func<int,int,uint> pixel,int w=64,int h=96)
    {
        float scale=w/64f, axisDepth=14*scale;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        // All four bough courses use their own painted tips. The rear
        // canopy curls back around the trunk rather than following the
        // width of the lowest branches up to the star.
        var rows=new (float Center,float Radius)[h];
        float root=w/2f;
        for(int y=0;y<h;y++)
        {
            int left=w,right=0;
            for(int x=0;x<w;x++)
                if(Ink(x,y)){left=Math.Min(left,x);right=Math.Max(right,x+1);}
            rows[y]=left<right?((left+right-1)*.5f,Math.Max(1,(right-left-1)*.5f)):(w/2f,1);
            if(w==48 && y>=h-6 && left<right)root=(left+right)*.5f;
        }
        float Bough(int x,int y,float sign)
        {
            var (center,radius)=rows[y];
            float u=Math.Clamp((x-center)/radius,-1,1);
            float taper=Math.Min(12*scale,radius*.37f);
            float depth=axisDepth+sign*MathF.Sqrt(Math.Max(0,1-u*u))*taper;
            // Sway with each actual tier and retain the low needle tips.
            return Math.Min(h-y,MathF.Max(.26f,h-y-depth+.8f));
        }
        builder.Box(root-1.35f*scale,root+1.4f*scale,12.25f*scale,15.1f*scale,0,47*(h/96f));
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>=9,(x,y,_)=>
        {
            float near=Bough(x,y,-1),far=Bough(x,y,1);
            // The near and rear arcs enclose the same needles. Keep a
            // continuous crown and taper back to the individual low tips.
            float crown=Math.Clamp((h-y-4)/12f,0,1);
            float rear=near+(far-near)*crown;
            return(near,Math.Max(0,rear-1.25f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y<9,(x,y,_)=>
        {
            float z=h-y-13.1f*scale;
            return(z,Math.Max(0,z-2.45f));
        },compact:true);
        // The native gold, red and violet paint marks individual ornaments.
        // White needle sparkles stay flush with the foliage.
        bool Ornament(int x,int y)
        {
            if(!Ink(x,y) || y<10)return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return r>168 && (g is >=38 and <222 && b<91 || r>g+39 && b>g+21) ||
                b>145 && r>54 && g+20<b;
        }
        builder.AppendPaintedVolume(w,h,Ornament,(x,y,adjacent)=>
        {
            float z=Bough(x,y,-1);
            float raised=Math.Min(h-y,z+.25f+adjacent*.29f);
            return(raised,Math.Max(0,z-.2f));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var tree=new Structure(faces.ToArray(),w,h,(int)(36*scale),true,separateShadowParts:true);
        tree.UsePaintedContacts();
        return tree;
    }

    void WinterGift(Design design)
    {
        if(design==Design.MapWinterSweets)
        {
            Turn(5,1.55f,3.18f,1.4f,8,(0,.73f),(6,1),(8.1f,.8f),(9.45f,.46f));
            Turn(11,3.25f,3.18f,1.4f,8,(0,.73f),(6.2f,1),(8.35f,.8f),(9.7f,.46f));
            return;
        }
        Box(1.45f,14.3f,.65f,6.8f,0,8.1f);
        Box(5.45f,10.55f,2.25f,5.45f,8.1f,10.1f);
    }

    internal static Structure FitWinterGift(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=16,h=16;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        if(design==Design.MapWinterSweets)
        {
            (float X,float Depth,float Radius) Parcel(int x,int y)=>
                x<=7 || x==8 && y>=9?(5.1f,1.4f,3.8f):(11.15f,3.1f,3.7f);
            builder.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
            {
                var (center,depth,radius)=Parcel(x,y);
                float u=Math.Clamp((x-center)/radius,-1,1);
                float z=Math.Clamp(h-y-depth+MathF.Sqrt(1-u*u),.15f,h-y);
                return(z,Math.Max(0,z-2.8f));
            },compact:true);
        }
        else
        {
            // Front corners, lid line and ribbon sit at their painted
            // coordinates. The three wrapped boxes share no colored art.
            bool Ribbon(int x,int y)
            {
                if(!Ink(x,y) || y>=8 || x<2 || x>13)return false;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                return r>170 && g>110 && b<130 || design==Design.MapWinterGiftRed && b>178 && g>110;
            }
            builder.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
            {
                float top=design==Design.MapWinterGiftBlue?8.3f:design==Design.MapWinterGiftRed?8.85f:8.15f;
                float z=Math.Clamp(h-y-.85f,.2f,top);
                return(z,Math.Max(0,z-3.3f));
            },compact:true);
            builder.AppendPaintedVolume(w,h,Ribbon,(_,y,_)=>
            {
                float z=Math.Min(h-y-.3f,9.15f)+(y<3?.6f:0);
                return(z,Math.Max(0,z-1.15f));
            },compact:true);
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var gift=new Structure(faces.ToArray(),w,h,11,true,separateShadowParts:true);
        gift.UsePaintedContacts();
        return gift;
    }

    void BuffetDish(int width,int height,BuffetPiece dish,Func<int,int,bool> ink,Func<int,int,uint> pixel)
    {
        var rowBounds=new (int Left,int Right)[dish.Bottom-dish.Top];
        for(int y=dish.Top;y<dish.Bottom;y++)
        {
            int left=dish.Right,right=dish.Left;
            for(int x=dish.Left;x<dish.Right;x++)
            {
                if(!ink(x,y))continue;
                uint color=pixel(x,y);
                if(height==64?TownFestivalArt.SpiritCloth(color):TownFestivalArt.Cloth(color))continue;
                left=Math.Min(left,x);right=Math.Max(right,x+1);
            }
            rowBounds[y-dish.Top]=(left,right);
        }
        bool Part(int x,int y)
        {
            if(y<dish.Top || y>=dish.Bottom || !ink(x,y))return false;
            var (left,right)=rowBounds[y-dish.Top];
            return x>=left && x<right;
        }

        // Each serving piece uses its measured painted outline. Leave its
        // green cloth shadow on the tabletop and follow the bottle neck,
        // bowl rim, or shallow platter rather than extending the whole top.
        float cx=(dish.Left+dish.Right)*.5f,cy=(dish.Top+dish.Bottom)*.5f;
        float radiusX=(dish.Right-dish.Left)*.5f,radiusY=(dish.Bottom-dish.Top)*.5f;
        AppendPaintedVolume(width,height,Part,(x,y,neighbors)=>
        {
            float u=(x-cx)/radiusX,v=(y-cy)/radiusY;
            float radius=MathF.Sqrt(u*u+v*v);
            float relief=dish.Form switch
            {
                Dish.Bottle=>Math.Clamp((dish.Bottom-y)*.82f+MathF.Sqrt(Math.Max(0,1-u*u))*.6f,.35f,dish.Rise*1.6f),
                Dish.Bowl=>dish.Rise*(.38f+.62f*Math.Clamp(1-MathF.Abs(radius-.76f)*2.4f,0,1)),
                Dish.Cup=>dish.Rise*(.53f+.47f*neighbors*.25f),
                Dish.Gourd or Dish.CarvedGourd=>dish.Rise*(.25f+.75f*MathF.Sqrt(Math.Max(0,1-radius*radius))),
                _=>dish.Rise*(.60f+.40f*Math.Max(0,1-radius))
            };
            if(dish.Form is Dish.Gourd or Dish.CarvedGourd)
            {
                uint paint=pixel(Math.Min(width-1,x),Math.Min(height-1,y));
                int r=(int)(paint&255),g=(int)(paint>>8&255),b=(int)(paint>>16&255);
                if(dish.Form==Dish.CarvedGourd && b>g+12 && r<120 && y>=20)
                    relief=Math.Max(.65f,relief-2.1f);
                if(g>r+12 && y<22)relief+=.55f;
            }
            float front=Tabletop+relief;
            float rear=Tabletop+Math.Max(.18f,relief-(dish.Form is Dish.Gourd or Dish.CarvedGourd or Dish.Bottle?2.35f:.85f));
            return(front,rear);
        },compact:true);
    }
}
