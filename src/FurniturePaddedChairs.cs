using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool PaddedChairModel(Design design)=>design is >=Design.FurnitureCountryChair and <=Design.FurnitureJojaChair;

    readonly record struct SeatRows(int Front,int Side,int Back)
    {
        internal int At(int turn)=>turn==0?Front:turn==2?Back:Side;
    }

    readonly record struct PaddedChair(
        SeatRows Cushion,SeatRows Apron,int Floor,float Seat,float Underside,bool FullBase=false);

    // Source rows, before trimming each frame to its opaque bounds. These
    // bands track the top of the painted seat and bottom of the apron.
    static PaddedChair PaddedChairFrame(Design design)=>design switch
    {
        Design.FurnitureCountryChair=>new(new(15,15,20),new(25,26,24),30,9,3.875f),
        Design.FurnitureBreakfastChair=>new(new(16,14,21),new(25,25,24),31,9.5f,5.75f),
        Design.FurnitureDiningChair=>new(new(16,14,21),new(25,25,24),31,9.5f,5.75f),
        Design.FurniturePlushSeat=>new(new(17,16,21),new(25,25,25),31,9,5.75f,true),
        Design.FurnitureWinterChair=>new(new(17,16,21),new(26,26,25),31,9.5f,4.75f),
        Design.FurnitureGroovyChair=>new(new(17,16,21),new(26,26,26),31,9.5f,4.75f),
        Design.FurnitureRetroChair=>new(new(17,13,22),new(26,26,25),30,9,3.75f),
        Design.FurnitureJojaChair=>new(new(17,14,22),new(25,25,24),31,9.25f,5.75f),
        _=>new(new(16,14,20),new(25,25,24),31,9.25f,5.75f)
    };

    // Castle-ended wooden profiles carry a shallow saddle, while the
    // molded plush forms have a center crown. Flat fronts keep flat crests.
    static readonly (float Depth,float Drop)[] squareSeatCrest={(0,2),(.18f,1),(.25f,0),(.75f,0),(.82f,1),(1,2)};
    static readonly (float Depth,float Drop)[] shallowSeatCrest={(0,1),(.1f,0),(.9f,0),(1,1)};
    static readonly (float Depth,float Drop)[] saddleSeatCrest={(0,1),(.13f,0),(.35f,1.5f),(.65f,1.5f),(.87f,0),(1,1)};
    static readonly (float Depth,float Drop)[] plushSeatCrest={(0,2.5f),(.2f,1),(.35f,0),(.65f,0),(.8f,1),(1,2.5f)};

    static Structure? FitPaddedChair(Design design,int turn,Structure template,byte[] mask)
    {
        int w=template.Width,h=template.Height,d=template.RearDepth;
        if(w is <14 or >16 || h is <23 or >32 || d!=16)return null;
        var spec=PaddedChairFrame(design);
        int trim=spec.Floor+1-h;
        int first=spec.Cushion.At(turn)-trim,last=spec.Apron.At(turn)-trim;
        if(trim<0 || first<4 || last>=h-2)return null;
        bool side=(turn&1)!=0;
        int SideX(int x)=>turn==3?w-1-x:x;
        int uprights=side?PaddedUpright(w,first,turn,mask):0;
        var model=new Builder();
        float rear=model.SeatDeck(w,h,d,mask,first,last,spec.Underside,spec.Seat,
            firstColumns:x=>!side || SideX(x)>=uprights);
        if(spec.FullBase)
        {
            model.SeatDeck(w,h,d,mask,last+1,h-1,0,spec.Underside+.25f,fixedBase:true);
            // The dark floor-length upholstery has solid depth behind
            // its painted edge. It cannot leave a light gap under the seat.
            model.Box(1,w-1,.125f,Math.Max(3,rear-.375f),0,spec.Underside+.25f);
        }
        else
        {
            float footRear=turn==2?7.625f:Math.Max(rear,4);
            if(design is Design.FurnitureCountryChair or Design.FurnitureRetroChair or
                Design.FurnitureDesertChair or Design.FurnitureGroovyChair)
                model.TracedChairFeet(w,h,mask,last+1,footRear,spec.Underside);
            else model.StoolFeet(w,h,mask,h-last-1,spec.Underside,footRear,false);
        }

        if(side)
        {
            var crown=design switch
            {
                Design.FurnitureCountryChair or Design.FurnitureRetroChair or Design.FurnitureGroovyChair=>saddleSeatCrest,
                Design.FurniturePlushSeat=>plushSeatCrest,
                Design.FurnitureWinterChair=>shallowSeatCrest,
                _=>squareSeatCrest
            };
            int end=Math.Min(first+4,last-4);
            if(design is Design.FurnitureCountryChair or Design.FurnitureRetroChair)
            {
                int notch=5-trim;
                bool SolidPost(int x)=>SideX(x)<uprights && mask[notch*w+x]!=0;
                model.FixedChairPanel(w,h,d,mask,end,.75f,8.5f,SolidPost,crown);
                for(int x=0;x<w;x++)
                {
                    if(SideX(x)>=uprights || SolidPost(x))continue;
                    int column=x;
                    model.FixedChairPanel(w,h,d,mask,end,.75f,8.5f,u=>u==column,crown,notch+1);
                    model.FixedChairPanel(w,h,d,mask,notch-1,7,2.25f,u=>u==column);
                }
            }
            else model.FixedChairPanel(w,h,d,mask,end,.75f,8.5f,x=>SideX(x)<uprights,crown);
            float edge=turn==3?w-uprights-1.25f:uprights-1.25f;
            model.Box(edge,edge+2.5f,2.75f,Math.Clamp(rear,3.5f,7),spec.Underside,spec.Seat);
        }
        else
        {
            bool back=turn==2;
            float panelFront=back?1.25f:MathF.Max(2.75f,h-first-spec.Seat);
            if(design==Design.FurnitureDesertChair && !back)
                model.CutChairBack(w,h,mask,first,panelFront);
            else model.FixedChairPanel(w,h,d,mask,back?last-1:first,panelFront,2.5f);
            float from=back?2.75f:MathF.Max(.5f,rear-1.25f);
            float to=back?7.625f:MathF.Max(panelFront+.375f,from+.25f);
            model.Box(2,w-2,from,to,spec.Underside,spec.Seat);
            if(back && design==Design.FurnitureRetroChair)
                model.Box(1,w-1,.375f,.875f,5,5.75f);
        }
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    void TracedChairFeet(int w,int h,byte[] mask,int firstRow,float rear,float underside)
    {
        for(int x=0;x<w;x++)
        {
            bool toe=false;
            for(int y=firstRow;y<h;)
            {
                while(y<h && mask[y*w+x]==0)y++;
                int first=y;
                while(y<h && mask[y*w+x]!=0)y++;
                if(first==y)break;
                float high=h-first,low=h-y,tip=Math.Min(2,high-.25f);
                Toe(x,0,tip,low,high);
                toe|=y>=h-1;
            }
            if(!toe)continue;

            // A rear foot occupies the same material as its front mate.
            // Its visible length ends at the underside and at the first
            // open row of the original frame, whichever is lower.
            float start=rear-1.5f;
            int row=Math.Min(h-1,(int)MathF.Floor(h-start));
            int end=row;
            while(end>=0 && mask[end*w+x]!=0)end--;
            float top=Math.Min(underside,h-end-1-rear);
            if(top>.25f)Box(x,x+1,start,rear,0,top);
        }

        void Toe(int x,float front,float back,float bottom,float top)
        {
            var a=P(x,front,top);var b=P(x+1,front,top);
            var c=P(x+1,back,top-back);var d=P(x,back,top-back);
            var e=P(x,front,bottom);var f=P(x+1,front,bottom);
            var g=P(x+1,back,Math.Max(0,bottom-back));var h0=P(x,back,g.Z);
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(e,h0,g,f,-Vector3.UnitZ);
            Quad(e,f,b,a,Vector3.UnitY);
            Quad(h0,d,c,g,-Vector3.UnitY);
            Quad(e,a,d,h0,-Vector3.UnitX);
            Quad(f,g,c,b,Vector3.UnitX);
        }
    }

    void CutChairBack(int w,int h,byte[] mask,int last,float front)
    {
        // The two carved openings really are transparent in the native
        // Desert chair. Taper the rails through the thin painted edge so
        // the openings remain visible and can pass light from either face.
        for(int x=0;x<w;x++)
        for(int y=0;y<=last;)
        {
            while(y<=last && mask[y*w+x]==0)y++;
            int first=y;
            while(y<=last && mask[y*w+x]!=0)y++;
            if(y==first)break;
            float thickness=Math.Min(1.25f,(y-first)*.625f);
            float high=h-first-front;
            float low=h-y-front;
            Extrude(front,front+thickness,low,0,new[]{((float)x,high),(x+1f,high)},
                rearRise:_=>-thickness);
        }
    }

    static int PaddedUpright(int w,int first,int turn,byte[] mask)
    {
        int fit=0;
        for(int row=0;row<first-2;row++)
        for(int x=0;x<w/2;x++)
            if(mask[row*w+(turn==3?w-1-x:x)]!=0)fit=Math.Max(fit,x+1);
        return Math.Clamp(fit,3,w/2-1);
    }
}
