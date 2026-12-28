namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? TownHardware(Design design,int w,int h,byte[] mask)
    {
        bool lamp=design==Design.MapTownLamp && w==16 && h==64;
        bool sign=design==Design.TownBillboard && w==64 && h==80;
        if(!lamp && !sign)return null;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        if(lamp)builder.FitTownLamp(Ink);
        else builder.FitTownBillboard(Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,lamp?12:14,true,separateShadowParts:true){NativeContacts=true};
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
