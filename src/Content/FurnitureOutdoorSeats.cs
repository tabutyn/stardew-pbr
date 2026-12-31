namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool OutdoorSeatModel(Design design)=>design is Design.FurnitureLawnChair or Design.FurnitureModernBench;

    static Structure? FitOutdoorSeat(Design design,int turn,Structure template,byte[] mask)
    {
        bool side=(turn&1)!=0,bench=design==Design.FurnitureModernBench;
        int w=template.Width,h=template.Height,d=template.RearDepth;
        int top=bench?turn==2?9:2:turn==2?8:5;
        int foot=bench?side?47:31:turn==0?30:29;
        bool width=bench?w==(side?16:32):w is >=14 and <=16;
        if(h!=foot+1-top || !width || d!=(bench && side?32:16))return null;

        var model=new Builder();
        if(bench)
            model.ModernBench(w,h,d,mask,top,turn);
        else
            model.LawnChair(w,h,d,mask,top,turn);
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    void LawnChair(int w,int h,int d,byte[] mask,int top,int turn)
    {
        bool side=(turn&1)!=0;
        int SideX(int x)=>turn==3?w-1-x:x;
        int first=side?17:turn==2?20:18;
        int last=side?25:turn==2?25:27;
        float seat=8.75f,bottom=3.375f;
        float rear=SeatDeck(w,h,d,mask,first-top,last-top,bottom,seat,
            firstColumns:x=>!side || SideX(x)>=4);
        if(side)
        {
            FixedChairPanel(w,h,d,mask,17-top,1,7.5f,x=>SideX(x)<4,dinerCrest);
            // The upper arm in the stock side shot is six projected
            // texels behind the lower arm. Both rails stand at the same Z.
            var rails=new byte[mask.Length];
            for(int y=10;y<=18;y++)
            for(int x=0;x<w;x++)
                if(SideX(x)>=4 && (y<=14 || y>=16))rails[(y-top)*w+x]=mask[(y-top)*w+x];
            SeatDeck(w,h,d,rails,10-top,14-top,10.75f,13.125f);
            SeatDeck(w,h,d,rails,16-top,18-top,10.75f,13.125f);
            var (nearLeft,nearRight)=turn==3?(1,3):(w-3,w-1);
            var (farLeft,farRight)=turn==3?(3,6):(w-6,w-3);
            Box(nearLeft,nearRight,1,2.625f,seat-.25f,11.5f);
            Box(farLeft,farRight,6,7.5f,seat-.75f,10.875f);
            float joint=turn==3?w-5.25f:2.25f;
            Box(joint,joint+3,1.5f,4.25f,bottom,seat);
        }
        else
        {
            float panelNear=turn==2?1.25f:5.5f;
            FixedChairPanel(w,h,d,mask,(turn==2?21:17)-top,panelNear,2.75f,
                x=>x>=2 && x<w-2);
            // The deck continues under the backrest even where the
            // original view shows only the back shell or its drawn rim.
            if(turn==0)Box(2.5f,w-2.5f,2.5f,6.75f,bottom,seat);
            else
            {
                Box(3,w-3,1.75f,6,bottom,seat);
                Box(6,w-6,.25f,1.25f,3.5f,4.5f);
            }
            foreach(int edge in new[]{0,w-3})
            {
                // The rim turns up around the arm rest. Read each pad
                // on its own, leaving the full seat span open between.
                const int high=15;
                int lastPaint=turn==2?19:22;
                var band=new byte[mask.Length];
                for(int y=high;y<=lastPaint;y++)
                for(int x=edge;x<edge+3;x++)
                    band[(y-top)*w+x]=mask[(y-top)*w+x];
                float reach=SeatDeck(w,h,d,band,high-top,lastPaint-top,10.25f,11.75f);
                float post=turn==2?MathF.Max(0,reach-1.5f):.5f;
                Box(edge+1,edge+2.5f,post,post+1.25f,seat,10.5f);
            }
        }
        StoolFeet(w,h,mask,4,bottom,rear,false);
    }

    void ModernBench(int w,int h,int d,byte[] mask,int top,int turn)
    {
        const float seat=8.25f,bottom=4.875f;
        bool side=(turn&1)!=0;
        if(side)
        {
            // The cap of the far end starts at row 2. The same
            // sloping cap repeats on the near end 25 texels below it.
            const float far=27.5f,near=2.5f,panelWidth=1.75f;
            var caps=new (float X,float Z)[w+2];
            var sills=new (float X,float Z)[w+2];
            for(int x=0;x<w;x++)
            {
                int crest=0,baseRow=42-top;
                while(crest<15 && mask[crest*w+x]==0)crest++;
                while(baseRow>0 && mask[baseRow*w+x]==0)baseRow--;
                caps[x+1]=(x+.5f,h-crest-far);
                sills[x+1]=(x+.5f,h-baseRow-1-near+panelWidth);
            }
            caps[0]=(0,caps[1].Z);
            caps[^1]=(w,caps[^2].Z);
            sills[0]=(0,sills[1].Z);
            sills[^1]=(w,sills[^2].Z);
            Extrude(near-panelWidth,near,0,0,caps,underside:sills);
            Extrude(far-panelWidth,far,0,0,caps,underside:sills);
            float back=turn==3?w-2.5f:0;
            Box(back,back+2.5f,near,far-panelWidth,seat-.25f,18);
            SeatDeck(w,h,d,mask,15-top,42-top,bottom,seat);
            Box(.75f,w-.75f,10,26,bottom,seat);
            StoolFeet(w,h,mask,5,bottom,far,false);
        }
        else
        {
            float back=turn==2?1.25f:8.25f;
            FixedChairPanel(w,h,d,mask,(turn==2?24:17)-top,back,2.5f);
            float rear=SeatDeck(w,h,d,mask,(turn==2?23:17)-top,26-top,bottom,seat);
            Box(1.5f,w-1.5f,turn==2?2.5f:5.5f,turn==2?8.75f:9.5f,bottom,seat);
            foreach(int edge in new[]{0,w-3})
            {
                if(turn==0)Across(edge,edge+3,bottom,(.75f,10),(5,12),(10.5f,18));
                else Across(edge,edge+3,bottom,(.75f,18),(4,16),(9,10));
            }
            StoolFeet(w,h,mask,5,bottom,rear,false);
        }
    }
}
