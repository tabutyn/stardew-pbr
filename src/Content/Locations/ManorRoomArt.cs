namespace StardewPBR;

internal static class ManorRoomArt
{
    internal static bool Model(Design shape)=>Builder.Room(shape) is {Saloon:false,Shared:false};

    internal static bool Bedroom(Design shape)=>shape is Design.MapManorHearth;

    internal static bool BedroomTile(Design shape,int x,int y,int tile)=>
        shape==Design.MapManorHearth && (uint)x<2 &&
        (y is >=0 and <=3 ? tile==1056+x+32*y : y==4 && tile==1155+x);

    internal static bool Office(Design shape)=>shape is Design.MapManorPrize or Design.MapManorLost;

    internal static bool OfficeTile(Design shape,int x,int y,int tile)=>shape switch
    {
        Design.MapManorPrize=>x==0 && tile==(y==0?52:y==1?84:y==2?111:-1),
        Design.MapManorLost=>x==0 && tile==(y==0?110:y==1?77:y==2?109:-1),
        _=>false
    };


}

internal sealed partial class Builder
{
    void ManorFixtureTemplate(Design shape)
    {
        if(ManorRoomArt.Bedroom(shape))
        {
            switch(shape)
            {
                case Design.MapManorHearth:
                    Box(0,32,1,18,0,4);
                    Box(1,7,3,18,4,59);
                    Box(25,31,3,18,4,59);
                    Box(7,25,13,18,4,50);
                    Box(3,29,4,18,43,48);
                    Roof(8,17,49,(5,50),(12,58),(20,58),(27,51));
                    break;
            }
            return;
        }
        if(ManorRoomArt.Office(shape))
        {
            if(shape==Design.MapManorPrize)
            {
                Box(1,15,1,13,0,18);
                Turn(8,6,7.1f,3.6f,12,(18,.61f),(23,1),(29,1),(33,.61f));
                Turn(8,9,3.3f,2.2f,10,(33,.23f),(36,.45f),(41,1),(44,.52f));
            }
            else if(shape==Design.MapManorLost)
            {
                Box(1,15,1,14,0,24);
                Box(2,15,12.5f,14.8f,27,44);
            }
            return;
        }
    }

    internal static Structure? FitManorFixture(Sprite sprite,byte[] mask,Func<int,int,uint> pixel)
    {
        int w=sprite.Width,h=sprite.Height;
        if(ManorRoomArt.Office(sprite.Design))
            return FitManorOffice(sprite.Design,w,h,mask,pixel);
        if(ManorRoomArt.Bedroom(sprite.Design))
            return FitManorHearth(w,h,mask,pixel);
        return null;
    }

    static Structure? FitManorHearth(int w,int h,byte[] mask,Func<int,int,uint> pixel)
    {
        if(w!=32 || h!=80)return null;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        uint At(int x,int y)=>pixel(Math.Min(x,w-1),Math.Min(y,h-1));
        var model=new Builder();
        int depth=model.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
        {
            float p=h-y;
            uint c=At(x,y);
            int red=(int)(c&255);
            // The brick lip projects forward. The painted dark
            // firebox interior sits behind it and the hearth slab.
            bool firebox=x is >=8 and <=24 && y is >=55 and <=68 && red<118;
            bool mantel=y is >=26 and <=33 && x is >=2 and <=30;
            float front=firebox?13.7f:mantel?5.4f:y>70?.65f:9.3f;
            if(y<21 && x is >=11 and <=21 && red>=170)front-=1.05f;
            float z=Math.Max(0,p-front);
            return(z,Math.Clamp(p-19.1f,0,Math.Max(0,z-.28f)));
        },compact:true);
        var faces=new List<Facet>();
        model.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    static Structure? FitManorOffice(Design design,int w,int h,byte[] mask,Func<int,int,uint> pixel)
    {
        if((w,h)!=(16,48))return null;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        uint ColorAt(int x,int y)=>pixel(Math.Min(x,w-1),Math.Min(y,h-1));
        bool Plaque(int x,int y)=>Ink(x,y) &&
            design==Design.MapManorLost && y<16;
        var model=new Builder();
        int depth=model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Plaque(x,y),(x,y,n)=>
        {
            float p=h-y;
            uint c=ColorAt(x,y);
            int r=(int)(c&255),green=(int)(c>>8&255);
            if(design==Design.MapManorLost)
            {
                // The question shield hangs above the cabinet. The dark
                // opening of the cabinet recedes behind its timber lip.
                bool inset=x is >=3 and <=12 && y is >=19 and <=28 && r<152;
                float z=Math.Max(0,p-(inset?5.2f:1.15f));
                return(z,Math.Max(0,z-5.9f));
            }

            float curve=MathF.Sqrt(Math.Max(0,1-MathF.Pow((x-8f)/7.75f,2)));
            bool bulb=y<13,mouth=y>=39 && x is >=3 and <=13 && green<42;
            float nearDepth=bulb?6.2f-2.35f*curve:y<32?4.2f-2.8f*curve:mouth?4.8f:1.15f;
            float rise=Math.Max(0,p-nearDepth);
            return(rise,Math.Max(0,rise-(bulb?4.3f:y<32?6f:8f)));
        },compact:true);
        depth=Math.Max(depth,model.AppendPaintedVolume(w,h,Plaque,(x,y,n)=>
        {
            float p=h-y;
            return(Math.Max(0,p-15.5f-.14f*(4-n)),Math.Max(0,p-17f));
        },compact:true));
        var faces=new List<Facet>();
        model.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }
}
