namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool StoolModel(Design design)=>design is >=Design.FurnitureOfficeChair and <=Design.FurnitureWizardStool;

    static Structure? FitStool(Design design,int turn,Structure template,byte[] mask)
    {
        int w=template.Width,h=template.Height,d=template.RearDepth;
        if(w is <13 or >16 || h is <15 or >27 || d<9)return null;
        var model=new Builder();
        if(design is Design.FurnitureOfficeChair or Design.FurnitureOfficeStool)
        {
            if(w!=16 || h!=(design==Design.FurnitureOfficeStool?17:turn==2?23:27))return null;
            // All four frames put the visible seat above the chrome edge
            // at original row 24. The pedestal stays fixed when turning.
            int seatRow=h-17;
            bool LastPadColumn(int x)=>turn switch
            {
                1=>x is >=4 and <=13, 2=>false, 3=>x is >=2 and <=11,
                _=>x is >=3 and <=12
            };
            model.StoolPad(w,h,d,mask,seatRow,h-8,7.25f,10,lastColumns:LastPadColumn);
            model.OfficePedestal(w,h,d,mask,LastPadColumn);
            if(design==Design.FurnitureOfficeChair)
                model.OfficeChairBack(w,h,d,mask,turn);
        }
        else
        {
            // Native rows where upholstery ends and the support appears.
            // Foreshortening is a change in plan depth, not a tilted seat.
            var (last,lower,top,feet)=design switch
            {
                Design.FurnitureWoodStool or Design.FurnitureMetalStool=>(9,6f,9f,6),
                Design.FurnitureJojaStool=>(10,4.75f,8f,4),
                Design.FurnitureRetroStool=>(9,4.75f,8f,3),
                Design.FurnitureWizardStool=>(10,4.75f,8f,4),
                _=>(10,4f,7f,3)
            };
            bool vine=design==Design.FurnitureJunimoStool;
            float rear=model.StoolPad(w,h,d,mask,0,last,lower,top,inset:vine?2:0);
            model.StoolFeet(w,h,mask,feet,lower,rear,vine);
            if(vine)model.StoolVines(w,h,mask,last+1);
            else model.StoolApron(design,w,h,lower);
            if(design==Design.FurnitureMetalStool)
            {
                // The blue cushion's frame has a stretcher across rows 27–29.
                // The green cushion's native frame is open here.
                model.Box(4,10,1.125f,2.25f,1.25f,3.25f);
            }
        }
        return model.SkinMeasuredFurniture(w,h,d,mask);
    }

    float StoolPad(int w,int h,int d,byte[] mask,int firstRow,int lastRow,float bottom,float top,
        Func<int,bool>? firstColumns=null,Func<int,bool>? lastColumns=null,int inset=0)
    {
        var profile=new List<(float X,float Z)>();
        var underside=new List<(float X,float Z)>();
        var near=new List<float>();
        var far=new List<float>();
        for(int x=inset;x<w-inset;x++)
        {
            int first=firstRow+(firstColumns?.Invoke(x)==false?1:0);
            int last=lastRow-(lastColumns?.Invoke(x)==false?1:0);
            while(first<=last && mask[first*w+x]==0)first++;
            if(first>last)continue;
            while(mask[last*w+x]==0)last--;
            int rows=last-first+1;
            float rise=top-(rows<5?.5f:0);
            float floor=Math.Max(bottom,rise-Math.Max(.5f,.7f*rows));
            float front=Math.Clamp(h-last-1-floor,0,d-1);
            float rear=Math.Clamp(h-first-rise,front+.25f,d);
            profile.Add((x+.5f,rise));
            underside.Add((x+.5f,floor));
            near.Add(front);
            far.Add(rear);
        }
        if(profile.Count<2)return d;
        profile.Insert(0,(profile[0].X-.5f,profile[0].Z-.25f));
        profile.Add((profile[^1].X+.5f,profile[^1].Z-.25f));
        underside.Insert(0,(profile[0].X,underside[0].Z+.125f));
        underside.Add((profile[^1].X,underside[^1].Z+.125f));
        near.Insert(0,near[0]);
        near.Add(near[^1]);
        far.Insert(0,far[0]);
        far.Add(far[^1]);
        int Index(float x)=>profile.FindIndex(v=>v.X==x);
        Extrude(0,d,bottom,0,profile.ToArray(),frontAt:x=>near[Index(x)],backAt:x=>far[Index(x)],underside:underside.ToArray());
        return far.Max();
    }

    void StoolFeet(int w,int h,byte[] mask,int clearance,float underside,float rear,bool vine)
    {
        for(int half=0;half<2;half++)
        {
            int from=half==0?0:w/2,to=half==0?w/2:w;
            if(vine){from++;to--;}
            (int Left,int Right) last=default;
            for(int z=0;z<clearance;z++)
            {
                int row=h-1-z;
                int left=from,right=to;
                while(left<right && mask[row*w+left]==0)left++;
                while(right>left && mask[row*w+right-1]==0)right--;
                if(right-left is >=2 and <=5)last=(left,right);
                if(last==default)continue;
                float footDepth=Math.Min(2.75f,last.Right-last.Left);
                float top=z==clearance-1?Math.Max(z+1,underside):z+1;
                if(top>underside+.75f)top=underside+.75f;
                if(top<=z)break;
                if(vine)
                {
                    // The outer wooden toe turns inward above the painted
                    // notch at original row 11. Keep the support behind it.
                    int outer=half==0?last.Left:last.Right-1;
                    float exposedDepth=Math.Min(footDepth,3.25f-top);
                    if(exposedDepth>0)Box(outer,outer+1,0,exposedDepth,z,top);
                    Box(last.Left+(half==0?1:0),last.Right-(half==1?1:0),0,footDepth,z,top);
                }
                else Box(last.Left,last.Right,0,footDepth,z,top);
                Box(last.Left,last.Right,rear-footDepth,rear,z,top);
            }
        }
    }

    void StoolVines(int w,int h,byte[] mask,int belowSeat)
    {
        // Side curls and the dangling middle tendril are separate from
        // the four wooden feet. Preserve the clear pixels between curls.
        for(int x=0;x<w;x++)
        {
            bool side=x<2 || x>=w-2;
            if(!side && (x<6 || x>9))continue;
            for(int row=side?0:belowSeat;row<h;)
            {
                while(row<h && mask[row*w+x]==0)row++;
                int first=row;
                while(row<h && mask[row*w+x]!=0)row++;
                if(first==row)break;
                float bottom=Math.Max(.375f,h-row-2.75f);
                float rise=Math.Min(1.5f,(row-first)*.4f);
                float front=h-row-bottom;
                float rear=front+row-first-rise;
                Roof(front,rear,bottom,(x,bottom+rise),(x+1,bottom+rise));
            }
        }
    }

    void StoolApron(Design design,int w,int h,float underside)
    {
        int lastRow=design switch
        {
            Design.FurnitureWoodStool=>11,
            Design.FurnitureMetalStool=>10,
            Design.FurnitureRetroStool=>11,
            _=>11
        };
        float low=h-lastRow-1-.25f;
        if(low<underside)
            Box(w/2f-3.125f,w/2f+3.125f,.25f,2.25f,low,underside+.125f);
    }

    void OfficePedestal(int w,int h,int d,byte[] mask,Func<int,bool> lastPadColumn)
    {
        // The chrome highlights are painted onto one continuous shallow
        // base. Its lower texel runs constrain the heel and rim.
        StoolPad(w,h,d,mask,h-8,h-1,0,1.625f,firstColumns:x=>!lastPadColumn(x));
        Turn(8,3.75f,1.55f,1.45f,10,(1.35f,1),(4,1),(7.4f,.78f));
    }

    void OfficeChairBack(int w,int h,int d,byte[] mask,int turn)
    {
        bool side=(turn&1)!=0;
        float front=turn==2?1.625f:5.75f;
        int bottom=side?8:turn==2?6:5;
        var crest=new List<(float X,float Z)>();
        var sill=new List<(float X,float Z)>();
        var back=new List<float>();
        for(int x=0;x<w;x++)
        {
            int first=0,last=bottom;
            while(first<=last && mask[first*w+x]==0)first++;
            if(first>last)continue;
            while(mask[last*w+x]==0)last--;
            float rear=Math.Min(d,front+Math.Min(2.75f,.6f*(last-first+1)));
            crest.Add((x+.5f,h-first-rear));
            sill.Add((x+.5f,h-last-1-front));
            back.Add(rear);
        }
        if(crest.Count<2)return;
        crest.Insert(0,(crest[0].X-.5f,crest[0].Z-.25f));
        crest.Add((crest[^1].X+.5f,crest[^1].Z-.25f));
        sill.Insert(0,(crest[0].X,sill[0].Z+.125f));
        sill.Add((crest[^1].X,sill[^1].Z+.125f));
        back.Insert(0,back[0]);
        back.Add(back[^1]);
        Extrude(front,d,0,0,crest.ToArray(),backAt:x=>back[crest.FindIndex(v=>v.X==x)],underside:sill.ToArray());
        float center=side?(turn==3?13:3):8;
        float stemFront=side?front+1.5f:front+.5f;
        float baseZ=side?9:9.5f;
        float stemTop=side?14:turn==2?15:16;
        Box(center-2,center+2,stemFront,stemFront+1.5f,baseZ,stemTop);
    }
}
