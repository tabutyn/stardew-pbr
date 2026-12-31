namespace StardewPBR;

internal static class TownBinArt
{
    internal static bool GroundShade(int u,int v,uint ink)=>
        u/16+32*(v/16)==78 && v%16>=10 &&
        (ink&0xffffff) is 0x0b0e13 or 0x08040d or 0x01040a;
}

internal sealed partial class Builder
{
    internal static bool TownHardwareModel(Design d,int w,int h)=>
        d==Design.MapTownLamp && w==16 && h==64 || d==Design.TownBillboard && w==64 && h==80 ||
        (d is Design.TownJoin or Design.TownSewer) && w==32 && h==32 ||
        (d is Design.TownGrave or Design.TownGraveSide) && w==16 && h==32 ||
        (d is Design.TownSideBench or Design.TownRightBench) && w==16 && h==48 ||
        d==Design.TownBench && w>=32 && h==32 ||
        d==Design.TownStump && w==16 && h==32 ||
        d==Design.TownPebble && w==16 && h==16 ||
        d==Design.TownPair && w==16 && h==32 ||
        (d is Design.TownParcel or Design.TownTire or Design.TownCap or Design.TownMarker) && w==16 && h==16 ||
        d==Design.TownMail && w==16 && h==32 || d==Design.TownSpade && w==16 && h==48;

    internal static Structure TownHardware(Design design,int w,int h,byte[] mask)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        int depth;
        switch(design)
        {
            case Design.MapTownLamp: builder.FitTownLamp(Ink);depth=12;break;
            case Design.TownJoin: builder.FitJoinBoard(Ink);depth=5;break;
            case Design.TownGrave:
            case Design.TownGraveSide:
                builder.FitTownGrave(design==Design.TownGraveSide,Ink);depth=12;break;
            case Design.TownSewer: builder.FitTownSewer(Ink);depth=32;break;
            case Design.TownBench: builder.FitTownBench(w,Ink);depth=13;break;
            case Design.TownStump: depth=builder.FitTownStump(Ink);break;
            case Design.TownPebble: depth=builder.FitTownPebble(Ink);break;
            case Design.TownPair:
            case Design.TownParcel: depth=builder.FitTownCrate(h,Ink);break;
            case Design.TownTire: depth=builder.FitTownTire(Ink);break;
            case Design.TownMail: depth=builder.FitTownMail(Ink);break;
            case Design.TownCap: depth=builder.FitTownCap(Ink);break;
            case Design.TownMarker: depth=builder.FitTownMarker(Ink);break;
            case Design.TownSpade: depth=builder.FitTownSpade(Ink);break;
            case Design.TownSideBench:
            case Design.TownRightBench:
                builder.FitTownSideBench(design==Design.TownRightBench,Ink);depth=30;break;
            default: builder.FitTownBillboard(Ink);depth=14;break;
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure TownBin(byte[] mask,Func<int,int,uint> art)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var ridges=new float[w];
        for(int x=0;x<w;x++)
        {
            uint color=art(x,24);
            int light=(int)((color&255)+(color>>8&255)+(color>>16&255))/3;
            ridges[x]=Math.Clamp((light-80)/90f,0,1);
        }
        // The visible flutes follow the alternating metal and grooves
        // on the native body. The bottom is still grounded.
        builder.AppendPaintedVolume(w,h,(x,y)=>y>=15 && Ink(x,y),(x,y,_)=>
        {
            float across=(x-7.28f)/7.26f;
            float flute=(ridges[Math.Max(x-1,0)]+ridges[Math.Min(x,w-1)])*.12f;
            float round=(4.24f+flute)*MathF.Sqrt(Math.Max(0,1-across*across));
            float z=h-y-4.56f;
            return (Math.Clamp(z+round,0,12.05f),Math.Clamp(z-round,0,12.05f));
        },compact:true);

        bool snow=(art(8,11)&0xffffff)==0xfbfbf9;
        bool Lid(int x,int y)
        {
            if(y>=20 || !Ink(x,y))return false;
            if(y<=14)return true;
            uint c=art(x,y)&0xffffff;
            if(snow && y>=18)return c is 0xffaa51 or 0xb35a31;
            return y<19 && c is not
                (0x222222 or 0x131313 or 0x1d1017 or 0x0e0108 or 0x111111 or 0x020202);
        }
        builder.AppendPaintedVolume(w,h,Lid,(x,y,neighbors)=>
        {
            float drift=snow ? .25f+.13f*neighbors : 0;
            return (12.5f+drift,11.1f);
        },compact:true);
        // The dark four-pixel bar and its two supports form a handle
        // above the lid. The light center remains open underneath.
        builder.Box(5.25f,6.65f,4.25f,5.95f,12.3f,14.1f);
        builder.Box(9.35f,10.75f,4.25f,5.95f,12.3f,14.1f);
        builder.Box(6.0f,10.0f,4.25f,5.25f,13.65f,14.45f);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,14,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitTownPicnic(byte[] mask,bool snowy)
    {
        const int size=48;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<size && (uint)y<size && mask[y*size+x]!=0;
        float snow=snowy?.35f:0;
        // Native rear seat, four top boards and the low near seat. The
        // dark joints between the boards are shallow cuts in the wood.
        int rear=builder.AppendPaintedVolume(size,size,(x,y)=>y<17 && Ink(x,y),
            (x,y,_)=>(5.5f+snow,4.15f),compact:true);
        builder.AppendPaintedVolume(size,size,(x,y)=>y is >=17 and <=37 && Ink(x,y),(x,y,_)=>
        {
            float groove=!snowy && y is 21 or 26 or 31 or 36?.48f:0;
            float height=8.75f+snow-groove;
            return (height,Math.Min(height,7.05f));
        },compact:true);
        builder.AppendPaintedVolume(size,size,(x,y)=>y is 38 or 39 && Ink(x,y),
            (x,y,_)=>(Math.Min(6.25f,size-y),4.4f),compact:true);
        builder.AppendPaintedVolume(size,size,(x,y)=>y is >=40 and <=43 && Ink(x,y),(x,y,_)=>
        {
            float z=Math.Min(5.5f+snow,size-y-.35f);
            return (z,Math.Min(3.8f,z));
        },compact:true);
        builder.AppendPaintedVolume(size,size,(x,y)=>y>=44 && Ink(x,y),(x,y,_)=>
            (Math.Max(0,size-y-1.15f),0),compact:true);
        // Each narrow end frame has the width of its painted foot.
        // The middle stays free of crosswise geometry below the top.
        for(int x=0;x<size;)
        {
            if(!Ink(x,46)){x++;continue;}
            int start=x++;
            while(x<size && Ink(x,46))x++;
            builder.Box(start,x,1.75f,27.3f,2.55f,3.85f);
            builder.LeaningSupport(start,x,4.1f,8.25f,6.3f,2.05f);
            builder.LeaningSupport(start,x,24.25f,20.3f,6.3f,2.1f);
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),size,size,Math.Max(30,rear),true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitTownPlanter(byte[] mask,Func<int,int,uint> art)
    {
        const int w=64,h=48;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var toes=new int[w+1];
        for(int x=0;x<=w;x++)
        for(int y=h-1;y>=0;y--)
            if(Ink(x,y) || Ink(x-1,y)){toes[x]=y+1;break;}
        bool snowy=(art(17,12)&0xffffff)==0xfffffd;
        float soil=snowy?7.8f:7.05f;
        // The toe drops by one tile at the short end of the box. Its
        // coping is high all the way around the recessed dirt or snow.
        bool Border(int x,int y)=>x<=2 || x>=62 || y<=4 ||
            y>=toes[x]-10 && y<toes[x]-7 || x is >=46 and <=48 && y>=26;
        int depth=builder.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
        {
            float p=h-y;
            float z=y>=toes[x]-7?Math.Max(0,toes[x]-y):Border(x,y)?11.3f:soil;
            z=Math.Min(z,p);
            return (z,Math.Clamp(p-38.5f,0,z));
        },compact:true);

        bool Foliage(int x,int y)
        {
            if(!Ink(x,y) || y>=toes[x]-8)return false;
            uint c=art(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return g>=r+16 && g>=b-5 || b>g+25 && b>r+22 ||
                (c&0xffffff) is 0x5568ff or 0x1a0c57 or 0x05237f or 0x0b42ae or
                    0x0f59e4 or 0x27a3f8 or 0xffe6ff;
        }
        void Branches(int left,int right,int start,int end)
        {
            int bottom=0;
            for(int y=start;y<end;y++)
            for(int x=left;x<right;x++)
                if(Foliage(x,y))bottom=Math.Max(bottom,y+1);
            if(bottom==0)return;
            int count=0;
            float root=0;
            for(int y=Math.Max(start,bottom-2);y<bottom;y++)
            for(int x=left;x<right;x++)
                if(Foliage(x,y)){root+=x+.5f;count++;}
            depth=Math.Max(depth,builder.AppendGrowth(w,h,
                (x,y)=>x>=left && x<right && y>=start && y<end && Foliage(x,y),
                root/count,bottom,soil));
        }
        if(!snowy)
        {
            // Three separate native clumps. Their lowest actual colors
            // determine the root of each set of leaves and flowers.
            Branches(15,34,0,19);
            Branches(0,19,15,38);
            Branches(27,48,15,38);
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    int FitTownCap(Func<int,int,bool> ink)
    {
        const int size=16;
        int end=size;
        while(end>0 && !Enumerable.Range(0,size).Any(x=>ink(x,end-1)))end--;
        float toe=size-end;
        int stem=AppendPaintedVolume(size,size,(x,y)=>y>=9 && ink(x,y),(x,y,_)=>
        {
            float z=Math.Max(0,size-y-toe-.68f);
            return (z,Math.Max(0,z-2.45f));
        },compact:true);
        int cap=AppendPaintedVolume(size,size,(x,y)=>y<9 && ink(x,y),(x,y,_)=>
        {
            float across=Math.Clamp(MathF.Abs(x-8)/5.3f,0,1);
            float round=MathF.Sqrt(1-across*across);
            float z=Math.Clamp(size-y-toe-.7f-1.3f*(1-round),0,8.7f+2.1f*round);
            return (z,Math.Clamp(size-y-toe-6.6f+1.2f*(1-round),0,z));
        },compact:true);
        return Math.Max(stem,cap);
    }

    int FitTownMarker(Func<int,int,bool> ink)
    {
        const int size=16;
        return AppendPaintedVolume(size,size,ink,(x,y,_)=>
        {
            // The narrow bevel rolls across the two upper corners.
            // The whole face sits on the stone's distinct lower toe.
            float bevel=Math.Clamp((MathF.Abs(x-8)-4.35f)/2.4f,0,1);
            float z=Math.Clamp(size-y-1.45f-.75f*bevel,0,10.9f-2.1f*bevel*bevel);
            return (z,Math.Clamp(size-y-6.85f+.8f*bevel,0,z));
        },compact:true);
    }

    int FitTownSpade(Func<int,int,bool> ink)
    {
        const int w=16,h=48;
        bool Blade(int x,int y)=>y<41 && (y>=32 || y>=30 && (x<7 || x>9));
        int handle=AppendPaintedVolume(w,h,(x,y)=>y<32 && !Blade(x,y) && ink(x,y),(x,y,_)=>
        {
            float z=h-y-10.9f+.23f*(y-12);
            return (z,z-1.15f);
        },compact:true);
        int blade=AppendPaintedVolume(w,h,(x,y)=>Blade(x,y) && ink(x,y),(x,y,_)=>
        {
            float rim=Math.Clamp(MathF.Abs(x-8.15f)/4.65f,0,1);
            float z=Math.Max(.18f,h-y-6.15f-.8f*rim*rim);
            return (z,Math.Max(0,z-.85f));
        },compact:true);
        int board=AppendPaintedVolume(w,h,(x,y)=>y>=41 && ink(x,y),(x,y,_)=>
            (Math.Min(h-y,1.45f),0),compact:true);
        return Math.Max(handle,Math.Max(blade,board));
    }

    int FitTownMail(Func<int,int,bool> ink)
    {
        const int w=16,h=32;
        // The metal hood ends at row 14. Its dark mail opening sits
        // inside the bright lip, and the red flag is a separate plate.
        int hood=AppendPaintedVolume(w,h,(x,y)=>x>=3 && y<15 && ink(x,y),(x,y,_)=>
        {
            float curve=Math.Clamp(MathF.Abs(x-8.5f)/5.5f,0,1);
            float mouth=x is >=5 and <=12 && y is >=8 and <=11?2.1f:0;
            float z=Math.Min(25.4f-3.1f*curve*curve,h-y-1.15f-mouth);
            return (z,Math.Clamp(h-y-9.2f,0,z));
        },compact:true);
        int flag=AppendPaintedVolume(w,h,(x,y)=>x<3 && y<10 && ink(x,y),(x,y,_)=>
            (h-y-4.1f,h-y-4.9f),compact:true);
        int post=AppendPaintedVolume(w,h,(x,y)=>y>=15 && ink(x,y),(x,y,_)=>
        {
            float z=Math.Max(0,h-y-1.15f-.20f*MathF.Abs(x-8.5f));
            return (z,Math.Clamp(h-y-5.15f,0,z));
        },compact:true);
        return Math.Max(hood,Math.Max(flag,post));
    }

    int FitTownTire(Func<int,int,bool> ink)
    {
        const int size=16;
        // Measure the rounded tread from both edges of the native rubber.
        // The irregular hole and the baked ground shade are outside it.
        return AppendPaintedVolume(size,size,ink,(x,y,_)=>
        {
            float nearest=16;
            for(int v=y-3;v<=y+2;v++)
            for(int u=x-3;u<=x+2;u++)
            {
                if(ink(u,v))continue;
                float dx=Math.Max(0,Math.Max(u-x,x-u-1));
                float dy=Math.Max(0,Math.Max(v-y,y-v-1));
                nearest=Math.Min(nearest,dx*dx+dy*dy);
            }
            float width=Math.Min(1,MathF.Sqrt(nearest)/2.35f);
            float round=MathF.Sqrt(width*(2-width));
            float top=Math.Min(.42f+3.55f*round,size-y);
            return (top,Math.Min(.32f*(1-round),top));
        },compact:true);
    }

    internal static Structure FitTownParcelTier(byte[] mask,Func<int,int,uint> art)
    {
        const int w=16,h=48;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        // The overlapping 1937 ribbons travel across two different
        // boxes. The separate lower carton keeps its folded lid.
        foreach(var (start,end,lip) in new[]{(0,16,10.6f),(16,32,8.75f),(32,48,5.7f)})
        {
            builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && y>=start && y<end,(x,y,n)=>
            {
                uint c=art(Math.Clamp(x,0,w-1),Math.Clamp(y,start,end-1))&0xffffff;
                int row=y-start;
                bool band=x is >=6 and <=9 && c is 0xe9c4b0 or 0xf3dccc or 0xffd574;
                float z=row>=12?Math.Max(0,end-y-.55f):lip;
                float edge=n<4?.3f:0;
                z=Math.Max(0,z-edge)+(band?.16f:0);
                float rear=Math.Clamp(h-y-(h-start-lip+1.15f),0,Math.Max(0,z-.55f));
                return(z,rear);
            },compact:true);
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,44,true,separateShadowParts:true){NativeContacts=true};
    }

    internal static Structure FitTownParcelBin(byte[] mask,Func<int,int,uint> art)
    {
        const int w=16,h=32;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Interior(int x,int y)=>x is >=3 and <=12 && y is >=20 and <=26 &&
            (art(x,y)&0xffffff) is 0x814109 or 0x703000;
        // The painted upper rim and silver bar stand above the empty
        // central well. The checker marks remain on its outer lip.
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Interior(x,y),(x,y,n)=>
        {
            float z=y>=27?Math.Max(0,h-y-.52f):y is 18 or 19?8.75f:8.4f;
            if(n<4)z=Math.Max(0,z-.25f);
            return(z,Math.Max(0,z-2.1f));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Interior(x,y),(_,_,_)=>(2.8f,1.3f),compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,19,true,separateShadowParts:true){NativeContacts=true};
    }

    int FitTownCrate(int h,Func<int,int,bool> ink)
    {
        const int w=16;
        bool pair=h==32;
        int edge=h-8;
        // The single stamp begins on row 0; the twin lids begin on row 8.
        // Their brighter middle join sits below each lid's flat top.
        int first=pair?8:0;
        float lidHeight=pair?6.65f:5.7f;
        if(pair && !ink(1,first))lidHeight+=.35f;
        int lid=AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y<edge,(x,y,_)=>
        {
            float trim=x is <=1 or >=15 || y<=first+1 || y>=edge-1?.5f:0;
            float seam=pair && x==8?.65f:0;
            float top=lidHeight-trim-seam;
            float backDepth=h-first-lidHeight+.8f;
            return (top,Math.Clamp(h-y-backDepth,0,top));
        },compact:true);
        int front=AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y>=edge,(x,y,_)=>
        {
            // The middle rails and the rolled base do not share the
            // deeper panel surface. Keep the printed marks on that face.
            float baseDepth=y>=h-1?.0f:pair && x==8?.40f:.90f;
            float z=Math.Max(0,h-y-baseDepth);
            return (Math.Min(lidHeight,z),0);
        },compact:true);
        return Math.Max(lid,front);
    }

    int FitTownStump(Func<int,int,bool> ink)
    {
        const int w=16,h=32;
        var outlines=new (int Left,int Right)[h+1];
        int crown=h;
        for(int y=0;y<=h;y++)
        {
            int left=w,right=0;
            for(int x=0;x<w;x++)
                if(ink(x,y) || ink(x,y-1))
                {
                    left=Math.Min(left,x);
                    right=x+1;
                }
            outlines[y]=(left,right);
            if(right>left)crown=Math.Min(crown,y);
        }
        // At row 15 only the stem remains. Its measured sides establish
        // the center and curvature independently of flared root paint.
        var stem=outlines[15];
        float center=(stem.Right+stem.Left)*.5f;
        float radius=Math.Max(1,(stem.Right-stem.Left)*.5f);
        float cap=16.25f+Math.Clamp(8-crown,0,3)*.72f;
        return AppendPaintedVolume(w,h,ink,(x,y,_)=>
        {
            float across=MathF.Abs(x-center)/radius;
            float curve=MathF.Sqrt(Math.Max(0,1-across*across));
            float frontDepth=2.1f+(1-curve)*2.55f;
            float backDepth=7.1f+curve*3.3f;
            float below=h-y;
            float height=Math.Clamp(below-frontDepth,0,cap);
            float bottom=Math.Clamp(below-backDepth,0,height);
            if(y>=17)
            {
                // Each root fans out along its own painted outline.
                // Its tip lands on the floor at that projected position.
                var (left,right)=outlines[y];
                float span=(x<center?center-left:right-center)-radius;
                float root=Math.Clamp((across-1)*radius/Math.Max(.5f,span),0,1);
                height*=1-root;
                bottom=Math.Min(bottom,height)*(1-root);
            }
            return (height,bottom);
        },compact:true);
    }

    int FitTownPebble(Func<int,int,bool> ink)
    {
        const int size=16;
        int first=size,last=0;
        float count=0,center=0;
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
            if(ink(x,y))
            {
                first=Math.Min(first,y);
                last=Math.Max(last,y+1);
                count++;
                center+=x+.5f;
            }
        if(count==0)return 1;
        center/=count;
        float crest=first+(last-first)*.4f;
        return AppendPaintedVolume(size,size,ink,(x,y,neighbors)=>
        {
            // Broad facets meet the low silhouette of this painted chip
            // cluster. The irregular bottom perforations remain open.
            float dx=x-center,dy=y-crest;
            float z=Math.Min(size-y,Math.Max(.18f,3.2f-.10f*dx*dx-.105f*dy*dy+.12f*neighbors));
            return (z,0);
        },compact:true);
    }

    void FitTownLamp(Func<int,int,bool> ink)
    {
        const int w=16,h=64,plinth=47;
        var contour=new (int Left,int Right)[plinth];
        for(int row=0;row<plinth;row++)
        {
            int left=0,right=w;
            while(left<right && !ink(left,row))left++;
            while(right>left && !ink(right-1,row))right--;
            contour[row]=(left,right);
        }
        float Barrel(int x,int y)
        {
            var a=contour[Math.Clamp(y-1,0,plinth-1)];
            var b=contour[Math.Min(y,plinth-1)];
            if(a.Left==a.Right)a=b;
            if(b.Left==b.Right)b=a;
            float left=(a.Left+b.Left)*.5f,right=(a.Right+b.Right)*.5f;
            float radius=Math.Max(.5f,(right-left)*.5f);
            float across=(x-(left+right)*.5f)/radius;
            return Math.Min(4.1f,.8f*radius)*MathF.Sqrt(Math.Max(0,1-across*across));
        }
        // The lantern cap, narrow neck and molded shaft take their
        // widths from the current seasonal stamp. Snow and garlands
        // follow that outline without growing the stone base.
        AppendPaintedVolume(w,h,(x,y)=>y<plinth && ink(x,y),(x,y,_)=>
        {
            float axis=h-y-5.5f,round=Barrel(x,y);
            return (axis+round,axis-round);
        },compact:true);
        AppendPaintedVolume(w,h,(x,y)=>y>=plinth && ink(x,y),(x,y,_)=>
        {
            float bevel=Math.Max(0,1-Math.Min(x,w-x)*.5f);
            float shoulder=Math.Max(0,53-y)*.72f;
            float face=Math.Max(0,h-y-shoulder-.72f*bevel*Math.Clamp(h-y-1,0,1));
            return (face,Math.Max(0,h-y-11.6f));
        },compact:true);
    }

    void FitJoinBoard(Func<int,int,bool> ink)
    {
        const int size=32;
        // The lettering is flat on a recessed panel. The wooden header
        // and border occupy their own raised front edge.
        AppendPaintedVolume(size,size,(x,y)=>y<27 && ink(x,y),(x,y,_)=>
        {
            float near=x is >=6 and <=29 && y is >=13 and <=24?2.25f:1.18f;
            return (size-y-near,size-y-4.35f);
        },compact:true);
        AppendPaintedVolume(size,size,(x,y)=>y>=27 && ink(x,y),(x,y,_)=>
            (Math.Max(0,size-y-1.18f),Math.Max(0,size-y-4.35f)),compact:true);
    }

    void FitTownBillboard(Func<int,int,bool> ink)
    {
        const int w=64,h=80;
        // Narrow painted trim bounds the facing. Its back is a solid
        // panel, and the space below stays open between the two posts.
        AppendPaintedVolume(w,h,(x,y)=>y<48 && ink(x,y),(x,y,_)=>
        {
            float bevel=x is <=2 or >=62 || y is <=2 or >=47 ? .4f : 0;
            return (h-y-5.1f-bevel,h-y-7.8f);
        },compact:true);

        bool Post(int x,int y)
        {
            if(y is <48 or >=75)return false;
            int local=x%48;
            if(y<70)return local is >=5 and <10;
            return local>=(y>=72?4:5) && local<(y>=74?8:10);
        }
        AppendPaintedVolume(w,h,(x,y)=>Post(x,y) && ink(x,y),(x,y,_)=>
        {
            float near=y<70?5.6f:3.35f;
            return (Math.Max(3,h-y-near),Math.Max(3,h-y-7.85f));
        },compact:true);

        // Four original concrete courses share a low foundation. The
        // painted dark joints are shallow grooves, separate from the
        // two metal anchor plates above them.
        AppendPaintedVolume(w,h,(x,y)=>y>=66 && ink(x,y),(x,y,_)=>
        {
            int panel=x%16;
            float crown=3.1f-(panel is 0 or 15 ? .42f : 0);
            return (Math.Min(crown,h-y),0);
        },compact:true);
    }
}
