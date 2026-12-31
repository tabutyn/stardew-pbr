using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // Full-frame source rows observed at the highlighted near rim and at
    // the bottom of its dark apron. Only the leg overlaps need interpolation.
    // The far outline comes directly from the upper opaque texel in each column.
    static readonly int[] pubTop={28,30,31,33,34,35,35,36,36,37,37,38,38,38,38,38};
    static readonly int[] pubApron={33,35,36,37,38,39,39,40,40,41,41,41,41,41,41,41};
    static readonly int[] teaTop={19,20,22,23,24,24,25,25,25,25,25,25,25,25,25,25};
    static readonly int[] teaApron={25,26,27,28,28,28,28,28,28,28,28,28,28,28,28,28};
    static readonly int[] mahoganyTop={19,23,24,25,25,25,25,25,25,25,25,25,25,25,25,25};
    static readonly int[] mahoganyApron={26,27,28,28,28,28,28,28,28,28,28,28,28,28,28,28};

    static Structure? FitCurvedTable(Design design,Structure template,byte[] mask)
    {
        int w=template.Width,h=template.Height,d=template.RearDepth;
        var (frameHeight,top,seam,apron,rowOffset)=(design,w,h,d) switch
        {
            (Design.FurniturePubTable,32,38,32)=>(48,9,pubTop,pubApron,0),
            (Design.FurnitureLuxuryTable,31,37,32)=>(48,8,pubTop,pubApron,1),
            (Design.FurnitureTeaTable,32,32,32)=>(32,6,teaTop,teaApron,0),
            (Design.FurnitureMahoganyTeaTable,32,32,32)=>(32,6,mahoganyTop,mahoganyApron,0),
            _=>default
        };
        if(seam==null || apron==null)return null;

        int crop=frameHeight-h;
        float underside=frameHeight-apron[^1]-rowOffset-1;
        var runs=new (float Front,float Rear,float Skirt)[w];
        for(int x=0;x<w;x++)
        {
            int side=Math.Min(x,w-1-x);
            int edge=seam[side]+rowOffset-crop;
            int skirt=apron[side]+rowOffset-crop;
            int first=0;
            while(first<edge && mask[first*w+x]==0)first++;
            if(first>=edge || mask[edge*w+x]==0 || mask[skirt*w+x]==0)return null;
            runs[x]=(h-top-edge-1,h-top-first,h-underside-skirt-1);
            if(runs[x].Rear>d || runs[x].Front<0 || runs[x].Skirt<0)return null;
        }

        var b=new Builder();
        // Both surfaces are level. The dark outer trim can reach
        // farther forward than the upper highlight on the low tea tables.
        // Keeping its own contour preserves the painted skirt and clearance.
        b.CurvedTablePlate(runs,top,underside);

        for(int side=0;side<2;side++)
        {
            int leftBound=side==0?0:w/2,rightBound=side==0?w/2:w;
            var foot=TableRun(mask,w,h-1,leftBound,rightBound);
            var shaft=TableRun(mask,w,h-2,leftBound,rightBound);
            if(foot.Right-foot.Left is <2 or >4 || shaft.Right-shaft.Left is <3 or >5 ||
                shaft.Left>foot.Left || shaft.Right<foot.Right)return null;
            // Keep the feet beneath the observed positions and move the
            // upper shoulder back just enough to actually meet the rim.
            float cap=0,back=d;
            for(int x=shaft.Left;x<shaft.Right;x++)
            {
                cap=Math.Max(cap,runs[x].Skirt);
                back=Math.Min(back,runs[x].Rear);
            }
            float reach=shaft.Right-shaft.Left;
            float braceZ=underside-.75f;
            float z=underside+.125f;
            b.Box(foot.Left,foot.Right,0,reach,0,1);
            b.Box(shaft.Left,shaft.Right,0,reach,1,braceZ);
            b.CurvedTableSupport(shaft.Left,shaft.Right,reach,braceZ,z,cap);
            // The rear supports stand within the actual far arc.
            float rearDepth=back-reach;
            b.Box(foot.Left,foot.Right,rearDepth,back,0,1);
            b.Box(shaft.Left,shaft.Right,rearDepth,back,1,z);
        }
        return b.SkinMeasuredFurniture(w,h,d,mask);
    }

    void CurvedTablePlate((float Front,float Rear,float Skirt)[] runs,float top,float underside)
    {
        int w=runs.Length;
        for(int i=0;i<=w;i++)
        {
            float x0=i==0?0:i-.5f,x1=i==w?w:i+.5f;
            var left=runs[Math.Max(0,i-1)];
            var right=runs[Math.Min(w-1,i)];
            var a=P(x0,left.Front,top);var b=P(x1,right.Front,top);
            var c=P(x1,right.Rear,top);var d=P(x0,left.Rear,top);
            var e=P(x0,left.Skirt,underside);var f=P(x1,right.Skirt,underside);
            var g=c with {Z=underside};var h=d with {Z=underside};
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(e,h,g,f,-Vector3.UnitZ);
            Quad(a,e,f,b,Vector3.UnitY);
            Quad(d,c,g,h,-Vector3.UnitY);
            if(i==0)Quad(a,d,h,e,-Vector3.UnitX);
            if(i==w)Quad(b,f,g,c,Vector3.UnitX);
        }
    }

    void CurvedTableSupport(int left,int right,float width,float low,float high,float shift)
    {
        var a=P(left,0,low);var b=P(right,0,low);
        var c=P(right,width,low);var d=P(left,width,low);
        var e=P(left,shift,high);var f=P(right,shift,high);
        var g=P(right,shift+width,high);var h=P(left,shift+width,high);
        Quad(a,d,c,b,-Vector3.UnitZ);
        Quad(e,f,g,h,Vector3.UnitZ);
        Quad(a,b,f,e,Vector3.UnitY);
        Quad(d,h,g,c,-Vector3.UnitY);
        Quad(a,e,h,d,-Vector3.UnitX);
        Quad(b,c,g,f,Vector3.UnitX);
    }
}
