namespace StardewPBR;

internal static class ManorRoomArt
{
    internal static bool Model(Design shape)=>shape is Design.MapManorDining or
        Design.MapManorSeatLeft or Design.MapManorSeatRight or Design.MapManorSeatNorth or
        Design.MapManorSeatSouth || Office(shape) || Bedroom(shape);

    internal static bool Bedroom(Design shape)=>shape is Design.MapManorHearth or Design.MapManorBed or Design.MapManorSettee;

    internal static bool BedroomTile(Design shape,int x,int y,int tile)=>(uint)x<2 && shape switch
    {
        Design.MapManorHearth=>y is >=0 and <=3 ? tile==1056+x+32*y : y==4 && tile==1155+x,
        Design.MapManorBed=>y switch
        {
            0=>tile==324+x,
            1=>tile==356+x || tile==358+x,
            2=>tile==390+x,
            3=>tile==320+x,
            _=>false
        },
        Design.MapManorSettee=>(uint)y<3 && tile==554+x+32*y,
        _=>false
    };
    internal static bool Office(Design shape)=>shape is Design.MapManorPrize or Design.MapManorLost or
        Design.MapManorLedger or Design.MapManorNotice;

    internal static bool OfficeTile(Design shape,int x,int y,int tile)=>shape switch
    {
        Design.MapManorPrize=>x==0 && tile==(y==0?52:y==1?84:y==2?111:-1),
        Design.MapManorLost=>x==0 && tile==(y==0?110:y==1?77:y==2?109:-1),
        Design.MapManorLedger=>(uint)x<2 && (y==0 && (tile==482+x || tile==(x==0?414:759)) ||
            y==1 && tile==514+x),
        Design.MapManorNotice=>y==0 && (uint)x<2 && tile==720+x,
        _=>false
    };

    internal static bool Native(Func<int,int,int> floor,Func<int,int,int> top)=>
        top(10,5)==472 && top(12,5)==474 &&
        floor(10,6)==504 && floor(12,7)==506 &&
        floor(10,8)==536 && floor(12,8)==538;

    internal static bool TableTile(int x,int y,int tile)=>(uint)x<3 && y switch
    {
        0=>tile==472+x,
        1=>tile==504+x || tile==(x==2?332:365+x),
        2=>tile==504+x || tile==(x==2?364:333+x),
        3=>tile==536+x,
        _=>false
    };

    internal static float Setting(uint color,int x,int y)
    {
        if(y is <16 or >=48)return 0;
        uint rgb=color&0xffffff;
        int r=(int)(rgb&255),g=(int)(rgb>>8&255),b=(int)(rgb>>16&255);
        if(x is >=16 and <32)
        {
            if(y>=32)
            {
                // The center tile carries an upright potted plant.
                if(g>r+12 && g>b+12)return 5.2f;
                return r>120 && g==b && g<60?2.4f:0;
            }
            // The central bowl has pale glaze and a toasted interior.
            return (r>=160 && g>=125 && b>110)?2.65f:0;
        }
        // The three sage tones are the flat woven placemats. Bright
        // ceramics and the blue, clay and rose cups sit above them.
        if(rgb is 0x9bb89b or 0xb6d4b7 or 0xbae8cb)return 0;
        if(b>r+35 || r>175 && b>135 && r>g+35 || r>=215 && g is >=105 and <=230 && b is <112)
            return 2.8f;
        return r>=190 && g>=160 && b>=108?.91f:0;
    }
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
                case Design.MapManorBed:
                    Box(1,31,2,33,4,11);
                    Box(2,30,4,31,11,14);
                    Box(2,30,28,33,0,23);
                    Box(1,31,0,3,2,14);
                    break;
                case Design.MapManorSettee:
                    Box(1,31,0,19,2,13);
                    Box(1,32,15,22,12,25);
                    Box(24,32,2,17,11,21);
                    Box(3,6,2,4,0,3);
                    Box(26,29,2,4,0,3);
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
            else if(shape==Design.MapManorNotice)Box(1,31,1,3,17,31);
            else
            {
                Box(0,32,1,18,4,11);
                Box(1,5,1,17,0,5);
                Box(27,31,1,17,0,5);
            }
            return;
        }
        if(shape==Design.MapManorDining)
        {
            Box(2,48,0,43,7.5f,10);
            foreach(float x in new[]{3f,43f})
            foreach(float y in new[]{.8f,37f})
                Box(x,x+3.6f,y,y+4,0,8.5f);
            return;
        }
        Box(2,14,1,10,5.2f,7.75f);
        foreach(float x in new[]{2.8f,11.8f})
        foreach(float y in new[]{1f,7.6f})
            Box(x,x+1.7f,y,y+1.9f,0,6);
        if(shape==Design.MapManorSeatLeft)Box(1,4,1.1f,10.1f,6,23);
        if(shape==Design.MapManorSeatRight)Box(12,15,1.1f,10.1f,6,23);
        if(shape==Design.MapManorSeatNorth)Box(2,14,8.1f,10.1f,7,20);
    }

    internal static Structure? FitManorFixture(Sprite sprite,byte[] mask,Func<int,int,uint> pixel)
    {
        int w=sprite.Width,h=sprite.Height;
        if(ManorRoomArt.Office(sprite.Design))
            return FitManorOffice(sprite.Design,w,h,mask,pixel);
        if(ManorRoomArt.Bedroom(sprite.Design))
            return FitManorBedroom(sprite.Design,w,h,mask,pixel);
        bool table=sprite.Design==Design.MapManorDining;
        if(table?(w,h)!=(48,64):(w,h)!=(16,sprite.Design==Design.MapManorSeatSouth?16:32))return null;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var model=new Builder();
        int depth;
        if(table)
        {
            // The Table 536 apron starts at local row 54. Its feet
            // extend to row 63, leaving air beneath the top.
            const float top=10,nearLeg=.55f,backLeg=37.8f;
            depth=model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y<=56,(x,y,_)=>
            {
                float z=Math.Min(top,h-y);
                return(z,Math.Max(0,z-2.05f));
            },compact:true);
            depth=Math.Max(depth,model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>=57,(x,y,n)=>
            {
                float z=Math.Max(0,h-y-nearLeg);
                return(z,Math.Max(0,z-1.7f-.19f*n));
            },compact:true));
            // The rear legs inherit the two painted foot widths and
            // sit under the tabletop rather than extending past it.
            model.Box(4.1f,6.1f,backLeg,backLeg+2.3f,0,8f);
            model.Box(43.4f,45.5f,backLeg,backLeg+2.3f,0,8f);
            bool Place(int x,int y)=>Ink(x,y) && ManorRoomArt.Setting(pixel(x,y),x,y)>0;
            depth=Math.Max(depth,model.AppendPaintedVolume(w,h,Place,(x,y,n)=>
            {
                float rise=0;
                for(int yy=y-1;yy<=y;yy++)
                for(int xx=x-1;xx<=x;xx++)
                    if(Place(xx,yy))rise=Math.Max(rise,ManorRoomArt.Setting(pixel(xx,yy),xx,yy));
                return(Math.Min(h-y,top+rise+.09f*n),Math.Min(h-y,top-.15f));
            },compact:true));
            depth=Math.Max(depth,41);
        }
        else
        {
            bool side=sprite.Design is Design.MapManorSeatLeft or Design.MapManorSeatRight;
            int shift=h-16;
            float seatTop=side?8.3f:7.8f;
            bool SeatFace(int x,int y)
            {
                if(!Ink(x,y) || y<shift-4 || y>shift+10)return false;
                uint c=pixel(x,y);
                return (c>>8&255)>=(c&255)+10 && (c>>8&255)>=(c>>16&255)+10;
            }
            bool Back(int x,int y)=>Ink(x,y) && !SeatFace(x,y) &&
                (side?y<shift+9 && (sprite.Design==Design.MapManorSeatLeft?x<5:x>=11):
                     shift!=0 && y<shift+1);
            depth=model.AppendPaintedVolume(w,h,Back,(x,y,n)=>
            {
                float p=h-y;
                float d=side?1.7f:8.15f;
                float z=Math.Max(0,p-d-.18f*(4-n));
                return(z,Math.Max(0,z-(side?5.4f:1.55f)));
            },compact:true);
            depth=Math.Max(depth,model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Back(x,y),(x,y,n)=>
            {
                bool cushion=SeatFace(Math.Min(x,w-1),Math.Min(y,h-1)) ||
                    SeatFace(x-1,y-1) || SeatFace(x,y-1) || SeatFace(x-1,y);
                float p=h-y;
                float z=cushion?Math.Min(p,seatTop-.35f*(4-n)):
                    Math.Min(seatTop-1.05f,Math.Max(0,p-.35f));
                return(z,Math.Max(0,z-(cushion?1.65f:1.7f)));
            },compact:true));
        }

        var faces=new List<Facet>();
        model.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    static Structure? FitManorBedroom(Design design,int w,int h,byte[] mask,Func<int,int,uint> pixel)
    {
        int expected=design==Design.MapManorHearth?80:design==Design.MapManorBed?64:48;
        if(w!=32 || h!=expected)return null;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        uint At(int x,int y)=>pixel(Math.Min(x,w-1),Math.Min(y,h-1));
        var model=new Builder();
        int depth;
        if(design==Design.MapManorHearth)
        {
            depth=model.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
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
        }
        else if(design==Design.MapManorBed)
        {
            bool Quilt(int x,int y)
            {
                if(y is <15 or >=48 || !Ink(x,y))return false;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                return r>=150 && g>=90 && b>=55;
            }
            depth=model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Quilt(x,y),(x,y,n)=>
            {
                float p=h-y;
                // The curved headboard and the lower footboard belong
                // to opposite sides of the bed, not one stacked plane.
                float near=y<35?p-27.1f:p-.68f;
                near=Math.Max(0,near);
                return(near,Math.Max(0,near-(y<35?2.8f:3.65f)));
            },compact:true);
            depth=Math.Max(depth,model.AppendPaintedVolume(w,h,Quilt,(x,y,n)=>
            {
                float p=h-y;
                float edge=MathF.Abs(x-16f)/16f;
                bool pillow=y<29 && x is >=9 and <=22;
                float cap=(pillow?16.4f:13.4f)-1.48f*edge*edge;
                float z=Math.Min(p,cap);
                return(z,Math.Max(0,z-2.3f-.24f*n));
            },compact:true));
            model.Box(2.7f,5.6f,27.5f,30.25f,0,11.1f);
            model.Box(26.4f,29.1f,27.5f,30.25f,0,11.1f);
            depth=Math.Max(depth,31);
        }
        else
        {
            depth=model.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
            {
                float p=h-y;
                bool arm=x>=24 && y<34;
                bool rear=y<15;
                float z=arm?Math.Max(0,p-3.2f-.98f*MathF.Abs(x-28)/4):
                    rear?Math.Max(0,p-13.2f):Math.Clamp(p-.6f,0,12.4f);
                float thickness=arm?4.55f:rear?3.65f:y<34?3.5f:2.1f;
                return(z,Math.Max(0,z-thickness));
            },compact:true);
        }
        var faces=new List<Facet>();
        model.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    static Structure? FitManorOffice(Design design,int w,int h,byte[] mask,Func<int,int,uint> pixel)
    {
        bool notice=design==Design.MapManorNotice,ledger=design==Design.MapManorLedger;
        if((w,h)!=(notice || ledger?(32,32):(16,48)))return null;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        uint ColorAt(int x,int y)=>pixel(Math.Min(x,w-1),Math.Min(y,h-1));
        bool Plaque(int x,int y)=>Ink(x,y) &&
            (design==Design.MapManorLost && y<16 || ledger && y<6 && x is >=13 and <=19);
        bool Book(int x,int y)=>ledger && y is >=6 and <=14 && Ink(x,y) && (pixel(x,y)&0xffffff) is
            0x044527 or 0x6fa5c9 or 0x8cc7e2 or 0x383838 or 0x99dbf4 or 0x087a45 or 0x380047 or 0x636399;
        var model=new Builder();
        int depth=model.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Plaque(x,y),(x,y,n)=>
        {
            float p=h-y;
            uint c=ColorAt(x,y);
            int r=(int)(c&255),green=(int)(c>>8&255);
            if(notice)
            {
                // The timber frame stands proud of the wall. The paper
                // lies against the inner panel in the painted recess.
                bool frame=x<=1 || x>=w-2 || y<=1 || y>=12;
                float z=Math.Max(0,p-(frame?1.1f:1.85f));
                return(z,Math.Max(0,p-2.6f));
            }
            if(ledger)
            {
                float near=y<23?Math.Min(p,10.1f):Math.Max(0,p-.35f);
                if(y is >=23 and <=27 && r<145)near=Math.Max(0,near-.6f);
                return(near,Math.Max(0,near-(y>=29?2.1f:3.35f)));
            }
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
        depth=Math.Max(depth,model.AppendPaintedVolume(w,h,Book,(x,y,n)=>
        {
            float spine=(x%16) is >=6 and <=9?.46f:.91f;
            return(Math.Min(h-y,11.55f+spine),Math.Min(h-y,10.0f));
        },compact:true));
        var faces=new List<Facet>();
        model.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }
}
