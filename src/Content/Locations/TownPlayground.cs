namespace StardewPBR;

internal sealed partial class Builder
{
    const int PlaygroundSize=80;

    internal static Structure FitTownPlayground(Design design,byte[] mask,Func<int,int,uint> art)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<PlaygroundSize && (uint)y<PlaygroundSize &&
            mask[y*PlaygroundSize+x]!=0;
        if(design==Design.MapTownSlide)builder.FitSlide(Ink,art);
        else builder.FitSwings(Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),PlaygroundSize,PlaygroundSize,20,true,forwardDepth:2,separateShadowParts:true)
            {NativeContacts=true};
    }

    internal static float SlideLip(float x)
    {
        // Cubic end sections meet the straight run with matching slope.
        const float slope=(47-1.6f)/43;
        if(x<=27)return 47;
        if(x<33)return 47-slope*(x-27)*(x-27)/12;
        if(x<69)return 47-slope*(x-30);
        if(x<77)return 1.6f+slope*(77-x)*(77-x)/16;
        return 1.6f;
    }

    void FitSlide(Func<int,int,bool> ink,Func<int,int,uint> art)
    {
        const int h=PlaygroundSize;
        // Native ochre and gold mark the chute in the three temperate
        // seasons. In snow, the same contour is painted blue and white.
        bool winter=(art(15,24)&0xffffff)==0xfbfbf9;
        bool Chute(int x,int y)
        {
            if(x<(winter?31:24) || y<Math.Max(22,x-12) || y>=Math.Min(77,x+7) || !ink(x,y))return false;
            return (art(x,y)&0xffffff) is 0x1594ff or 0xabffff or 0x1bd9ff or 0x0b429a or
                0x1385f7 or 0xacf3fa or 0x1bccf9 or 0x083291 or
                0xffaa51 or 0xfbfbf9 or 0xb35a31 or 0x4263ff or 0x003088 or 0xffd574;
        }

        var edges=new (int Top,int Bottom)[h];
        for(int x=0;x<h;x++)
        {
            int top=h,bottom=0;
            for(int y=22;y<77;y++)
                if(Chute(x,y)){top=Math.Min(top,y);bottom=y+1;}
            edges[x]=(top,bottom);
        }
        (float Top,float Bottom) CrossSection(int x)
        {
            var left=edges[Math.Max(0,x-1)];
            var right=edges[Math.Min(h-1,x)];
            if(left.Bottom<=left.Top)left=right;
            if(right.Bottom<=right.Top)right=left;
            return ((left.Top+right.Top)*.5f,(left.Bottom+right.Bottom)*.5f);
        }
        // The narrow painted throat is partly hidden by the deck. Its
        // lower edge cannot determine the height of the whole chute.
        // Ease the centreline out of the 47px landing and level it onto
        // the sand. Fit one continuous circular trough between the rails.
        AppendPaintedVolume(h,h,Chute,(x,y,_)=>
        {
            var (top,bottom)=CrossSection(x);
            float span=Math.Max(1,bottom-top);
            float rim=SlideLip(x);
            float radius=Math.Min(.32f*span,Math.Max(0,rim-.55f));
            // The last four rows are the outside of the near sidewall.
            // Project a vertical fascia from the rim. Wrapping the inner
            // curve around it made the first support bend up the chute.
            float wall=Math.Min(4,Math.Min(rim-.55f,span*.28f));
            float edge=bottom-wall;
            float across=Math.Clamp(2*(y-top)/Math.Max(.5f,edge-top)-1,-1,1);
            float z=y>=edge?rim-(y-edge):rim-radius*MathF.Sqrt(Math.Max(0,1-across*across));
            return (z,Math.Max(0,z-1.15f));
        },compact:true);

        // Behind the climbing face the landing is horizontal. Its
        // railing stands on the far edge and leaves its native gaps.
        bool PlatformInk(int x,int y)=>x<32 && ink(x,y) && !Chute(x,y);
        AppendPaintedVolume(h,h,(x,y)=>PlatformInk(x,y) && y is >=17 and <33,(x,y,_)=>
            (47,45.5f),compact:true);
        AppendPaintedVolume(h,h,(x,y)=>PlatformInk(x,y) && y<17,(x,y,_)=>
        {
            float depth=h-y-16.4f;
            return (depth,depth-1.75f);
        },compact:true);

        bool Climb(int x,int y)=>PlatformInk(x,y) && y>=33;
        bool Grip(int x,int y)
        {
            if(!Climb(x,y) || x is <2 or >=30)return false;
            uint c=art(x,y);
            int red=(int)(c&255),green=(int)(c>>8&255),blue=(int)(c>>16&255);
            return red>green+18 || green>blue+16 || red>59 && blue>green+24;
        }
        AppendPaintedVolume(h,h,Climb,(x,y,_)=>
            (Math.Max(0,h-y-.4f),Math.Max(0,h-y-4.2f)),compact:true);
        // The separate raised holds follow the exact colored islands.
        AppendPaintedVolume(h,h,Grip,(x,y,neighbors)=>
            (h-y+.4f+.23f*neighbors,h-y-.55f),compact:true);

        // The exposed legs beneath the chute drop to their own painted
        // feet. The leg silhouettes stay separate from the chute strip.
        AppendPaintedVolume(h,h,(x,y)=>x>=32 && ink(x,y) && !Chute(x,y),(x,y,_)=>
            (Math.Max(0,h-y-4),Math.Max(0,h-y-7)),compact:true);
    }

    void FitSwings(Func<int,int,bool> ink)
    {
        const int h=PlaygroundSize;
        bool Frame(int x,int y)=>y<=8 || x<6 || x>=75;
        AppendPaintedVolume(h,h,(x,y)=>ink(x,y) && Frame(x,y),(x,y,_)=>
            (Math.Max(0,h-y-5.1f),Math.Max(0,h-y-8.75f)),compact:true);
        // Four separate chains attach just behind the front of the
        // crossbar. The lower painted curve belongs to the flexible seat.
        AppendPaintedVolume(h,h,(x,y)=>ink(x,y) && !Frame(x,y) && y<55,(x,y,_)=>
            (h-y-6.7f,h-y-7.9f),compact:true);
        var seatFoot=new int[h];
        for(int x=6;x<75;x++)
        for(int y=55;y<61;y++)
            if(ink(x,y))seatFoot[x]=y+1;
        AppendPaintedVolume(h,h,(x,y)=>ink(x,y) && !Frame(x,y) && y is >=55 and <61,(x,y,_)=>
        {
            int toe=Math.Max(seatFoot[Math.Max(0,x-1)],seatFoot[Math.Min(h-1,x)]);
            if(toe==0)toe=y+1;
            // The middle of the seat hangs lower than either end.
            // Its top remains horizontal front to back at any X.
            float z=h-toe-4.2f;
            return (Math.Max(0,z+1.05f),Math.Max(0,z));
        },compact:true);
        // The winter seat art has short hanging icicles.
        AppendPaintedVolume(h,h,(x,y)=>ink(x,y) && !Frame(x,y) && y>=61,(x,y,_)=>
            (Math.Max(0,h-y-5.35f),Math.Max(0,h-y-6.35f)),compact:true);
    }
}
