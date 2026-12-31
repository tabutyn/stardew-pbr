using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool FixedChairModel(Design design)=>design is Design.FurnitureDinerChair or Design.FurnitureMetalChair;

    // Frontal native crest rows measured from the outer shoulder toward
    // the level center. In a side pose their spacing is along world Y.
    static readonly (float Depth,float Drop)[] dinerCrest={(0,2),(.18f,.75f),(.32f,0),(.68f,0),(.82f,.75f),(1,2)};
    static readonly (float Depth,float Drop)[] metalCrest={(0,5),(.17f,3),(.33f,1),(.44f,0),(.56f,0),(.67f,1),(.83f,3),(1,5)};

    static Structure? FitFixedChair(Design design,int turn,Structure template,byte[] mask)
    {
        bool metal=design==Design.FurnitureMetalChair;
        bool side=(turn&1)!=0;
        int w=template.Width,h=template.Height,d=template.RearDepth;
        int expected=metal?(side?24:26):turn==0?30:side?29:25;
        if(w is <14 or >16 || h!=expected || d!=16)return null;
        int trim=32-h;
        var model=new Builder();
        float cushion=metal?8.5f:10;
        float underside=metal?(side?5.25f:5.75f):4.125f;
        int first=metal?(side?18:19):(side?15:16);
        int last=metal?(side?25:24):turn==2?24:27;
        // The two reflected side frames have their back post on opposite
        // edges. Read those columns separately from the upholstered seat.
        int sideSeat=metal?5:4;
        int SideX(int x)=>turn==3?w-1-x:x;
        bool InSeat(int x)=>!side || SideX(x)>=sideSeat-1;
        float rear=model.SeatDeck(w,h,d,mask,first-trim,last-trim,underside,cushion,
            firstColumns:InSeat,lastColumns:x=>InSeat(x) || !metal && SideX(x)==2);

        // The native diner stripes are opaque on both sides. They carry
        // material detail over a thin, crowned panel with separate legs.
        int backLast=trim+(metal?(side?13:14):side?17:turn==2?15:14);
        float backFront=side?.75f:turn==2?1.375f:MathF.Max(2.5f,32-backLast-1-cushion);
        float thickness=side?(metal?7.75f:8.5f):metal?2:2.75f;
        if(side)
        {
            int edge=metal?5:4;
            model.FixedChairPanel(w,h,d,mask,backLast-trim,backFront,thickness,
                x=>SideX(x)<edge,metal?metalCrest:dinerCrest);
        }
        else model.FixedChairPanel(w,h,d,mask,backLast-trim,backFront,thickness);

        (int Left,int Right) Span(int row,int half)
        {
            int from=half==0?0:w/2,to=half==0?w/2:w;
            while(from<to && mask[(row-trim)*w+from]==0)from++;
            while(to>from && mask[(row-trim)*w+to-1]==0)to--;
            return (from,to);
        }
        int topFoot=metal?25:turn==2?25:28;
        for(int half=0;half<2;half++)
        {
            var foot=Span(31,half);
            if(foot.Right-foot.Left is <2 or >5)continue;
            for(int row=31;row>=topFoot;row--)
            {
                var span=Span(row,half);
                if(span.Right-span.Left is <2 or >6)span=foot;
                float z=31-row;
                float tip=1.875f;
                float high=row==topFoot?MathF.Max(z+1,underside+.125f):z+1;
                if(side && !metal)
                {
                    for(int x=span.Left;x<span.Right;x++)
                    {
                        // The short outside chrome toes taper inward
                        // below the seat. Their side frame exposes the gap.
                        int firstFoot=topFoot;
                        while(firstFoot<31 && mask[(firstFoot-trim)*w+x]==0)firstFoot++;
                        float limit=Math.Min(tip,32-firstFoot-high-.125f);
                        if(limit>0)model.Box(x,x+1,0,limit,z,high);
                        float heel=SideX(x)==1?tip*.5f:tip;
                        model.Box(x,x+1,rear-heel,rear,z,high);
                    }
                }
                else
                {
                    model.Box(span.Left,span.Right,0,tip,z,high);
                    model.Box(span.Left,span.Right,rear-tip,rear,z,high);
                }
            }
        }
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    void FixedChairPanel(int w,int h,int d,byte[] mask,int lastRow,float front,float thickness,Func<int,bool>? column=null,
        (float Depth,float Drop)[]? crown=null,int firstRow=0)
    {
        var tops=new List<(float X,float Z)>();
        var bottoms=new List<(float X,float Z)>();
        var far=new List<float>();
        for(int x=0;x<w;x++)
        {
            if(column?.Invoke(x)==false)continue;
            int first=firstRow,last=lastRow;
            while(first<=last && mask[first*w+x]==0)first++;
            if(first>last)continue;
            while(mask[last*w+x]==0)last--;
            float rear=Math.Min(d,front+Math.Min(thickness,.6f*(last-first+1)));
            tops.Add((x+.5f,h-first-rear));
            bottoms.Add((x+.5f,h-last-1-front));
            far.Add(rear);
        }
        if(tops.Count==0)return;
        tops.Insert(0,(tops[0].X-.5f,tops[0].Z-.25f));
        tops.Add((tops[^1].X+.5f,tops[^1].Z-.25f));
        bottoms.Insert(0,(tops[0].X,bottoms[0].Z+.125f));
        bottoms.Add((tops[^1].X,bottoms[^1].Z+.125f));
        far.Insert(0,far[0]);
        far.Add(far[^1]);
        if(crown==null)
            Extrude(front,d,0,0,tops.ToArray(),backAt:x=>far[tops.FindIndex(v=>v.X==x)],underside:bottoms.ToArray());
        else ChairPanelCrown(front,tops,bottoms,far,crown);
    }

    void ChairPanelCrown(float front,List<(float X,float Z)> tops,List<(float X,float Z)> bottoms,
        List<float> backs,(float Depth,float Drop)[] profile)
    {
        var high=new Vector3[tops.Count,profile.Length];
        var low=new Vector3[tops.Count,profile.Length];
        for(int x=0;x<tops.Count;x++)
        {
            float span=backs[x]-front;
            float amplitude=Math.Min(1,(tops[x].Z-bottoms[x].Z)/profile.Max(row=>row.Drop));
            float peak=profile.Max(row=>front+span*row.Depth-amplitude*row.Drop);
            float height=tops[x].Z+backs[x]-peak;
            for(int i=0;i<profile.Length;i++)
            {
                float depth=front+span*profile[i].Depth;
                high[x,i]=P(tops[x].X,depth,height-amplitude*profile[i].Drop);
                low[x,i]=P(tops[x].X,depth,bottoms[x].Z);
            }
        }
        for(int x=1;x<tops.Count;x++)
        for(int i=1;i<profile.Length;i++)
        {
            var a=high[x-1,i-1];var b=high[x,i-1];var c=high[x,i];var d=high[x-1,i];
            var e=low[x-1,i-1];var f=low[x,i-1];var g=low[x,i];var h=low[x-1,i];
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(e,h,g,f,-Vector3.UnitZ);
            if(i==1)Quad(e,f,b,a,Vector3.UnitY);
            if(i==profile.Length-1)Quad(h,d,c,g,-Vector3.UnitY);
            if(x==1)Quad(e,a,d,h,-Vector3.UnitX);
            if(x==tops.Count-1)Quad(f,g,c,b,Vector3.UnitX);
        }
    }
}
