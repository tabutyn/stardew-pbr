using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool WoodSeatModel(Design design)=>design is Design.FurnitureSlatChair or Design.FurnitureSlatBench or
        Design.FurnitureMahoganyChair or Design.FurnitureMahoganyBench;

    // Measured across the native front of the two models. A side shot
    // hides one slat behind another, so reuse the front spacing in plan.
    static readonly (int Left,int Right)[] chairSlats={(0,3),(4,7),(9,12),(13,16)};
    static readonly (int Left,int Right)[] benchSlats={(0,3),(4,7),(9,12),(14,17),(19,22),(24,27),(28,31)};

    static Structure? FitWoodSeat(Design design,int turn,Structure template,byte[] mask)
    {
        const int seat=8,crest=20;
        bool bench=design is Design.FurnitureSlatBench or Design.FurnitureMahoganyBench;
        bool armed=design is Design.FurnitureMahoganyChair or Design.FurnitureMahoganyBench;
        bool carved=design==Design.FurnitureMahoganyBench;
        bool side=(turn&1)!=0;
        int w=template.Width,h=template.Height,d=template.RearDepth;
        if(d!=(bench && side?32:16) || !SeatFrame(bench,turn,w,h))return null;

        var left=new List<(int Left,int Right)>();
        var right=new List<(int Left,int Right)>();
        for(int i=0;i<seat;i++)
        {
            int y=h-1-i;
            var a=TableRun(mask,w,y,0,w/2);
            var b=TableRun(mask,w,y,w/2,w);
            if(a.Right-a.Left is <2 or >4 || b.Right-b.Left is <2 or >4)break;
            left.Add(a);
            right.Add(b);
        }
        int foot=left.Count;
        if(foot is <5 or >7)return null;
        var sill=TableRun(mask,w,h-foot-1,0,w);
        if(sill.Right-sill.Left<w-4)return null;

        var bld=new Builder();
        // The seat stays at the same height in every frame. Each span in
        // depth comes from where the top first appears through the back.
        int seatRear=turn==2?13:side?h-seat-14:11;
        float lip=foot==seat-1?foot+.625f:foot+1;
        if(side)
        {
            bool mirrored=turn==3;
            float[] x=mirrored?new[]{0,1.125f,(float)w}:new[]{0,w-1.125f,w};
            bld.Extrude(0,seatRear,lip,0,x.Select(a=>(a,(float)seat)).ToArray(),
                backAt:a=>a==(mirrored?0:w)?seatRear-1.125f:seatRear);
        }
        else bld.Box(0,w,0,seatRear,lip,seat);
        bld.Box(sill.Left,sill.Right,0,seatRear,foot,lip);
        bld.TableLeg(left.ToArray(),seatRear);
        bld.TableLeg(right.ToArray(),seatRear);

        // Keep the same vertical spindle axes through the crest and
        // the seat, including when the adjacent rods overlap in profile.
        void Upright(float l,float r,float front,float rear)
        {
            if(design==Design.FurnitureSlatChair)
                bld.Turn((l+r)/2,(front+rear)/2,(r-l)/2,(rear-front)/2,16,(seat-1,1),(17,1));
            else bld.Box(l,r,front,rear,seat-1,17);
        }
        int railRear=h-crest;
        if(side)
        {
            bool mirrored=turn==3;
            float edge=mirrored?w-4:0;
            bld.Roof(0,railRear,17,(edge,19),(edge+1.125f,crest),(edge+2.875f,crest),(edge+4,19));
            var physicalSlats=bench?benchSlats:chairSlats;
            float spacing=(float)railRear/(bench?31:16);
            if(carved)bld.Box(edge+.5f,edge+3.5f,0,railRear,seat-1,17);
            else foreach(var (l,r) in physicalSlats)
                Upright(edge+.5f,edge+3.5f,l*spacing,r*spacing);
            if(armed)
            {
                // Raised arm bars cover source columns 4–13. The last
                // dark row steps inward at the front, above its own post.
                bld.WoodSeatSideArm(w,mirrored,h-21);
                bld.WoodSeatSideArm(w,mirrored,2);
            }
        }
        else
        {
            // A two-pixel-deep crest with separately modelled uprights.
            // Read the open row just below the rail to find the slats.
            var spans=new List<(int Left,int Right)>();
            const int gapRow=5;
            for(int x=0;x<w;)
            {
                while(x<w && mask[gapRow*w+x]==0)x++;
                int start=x;
                while(x<w && mask[gapRow*w+x]!=0)x++;
                if(x>start)spans.Add((start,x));
            }
            int expected=carved?1:bench?7:4;
            if(spans.Count!=expected)return null;

            float railFront=railRear-2;
            var crown=new (float X,float Z)[w+2];
            for(int x=0;x<w;x++)
            {
                int y=0;
                while(y<gapRow && mask[y*w+x]==0)y++;
                crown[x+1]=(x+.5f,Math.Max(17.125f,crest-y));
            }
            crown[0]=(0,crown[1].Z);
            crown[^1]=(w,crown[^2].Z);
            bld.Roof(railFront,railRear,17,crown);
            foreach(var (l,r) in spans)Upright(l,r,railFront,railRear);
            if(armed)
            {
                if(!bench && turn==0)
                    bld.Box(0,w,railFront,railRear-1,8.25f,9.25f);
                foreach(int arm in new[]{0,w-3})
                {
                    bld.Box(arm,arm+3,1,seatRear-1,10,12);
                    bld.Box(arm,arm+3,1,4,seat-1,10);
                }
            }
        }
        return bld.SkinMeasuredFurniture(w,h,d,mask);
    }

    void WoodSeatSideArm(int width,bool mirrored,int far)
    {
        void Arm(int left,int right,int bottom,int top)
        {
            int l=mirrored?width-right:left,r=mirrored?width-left:right;
            Box(l,r,far-2,far,bottom,top);
        }
        Arm(4,14,11,12);
        Arm(4,13,10,11);
        Arm(10,13,8,10);
    }

    static bool SeatFrame(bool bench,int turn,int w,int h)
    {
        if(!bench)return w==16 && (turn==2?h is 27 or 28:h==32);
        if((turn&1)!=0)return w==16 && h==47;
        return (w==31 || w==32) && (turn==2?h==27:h==32);
    }
}
