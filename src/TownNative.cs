using System.Numerics;

namespace StardewPBR;

// Fit secondary parts from the native, unoccluded atlas layer. Coordinates
// are in that layer, never in the lit screenshot or the current viewport.
internal static class TownNative
{
    internal static bool Sand(int r,int g,int b,int y,int tileRow)=>
        tileRow==39 && y>=5 && (r<<16|g<<8|b) is 0xc27840 or 0xe79428 or 0xfcaf70;

    internal static bool Fitted(Design d)=>d is Design.MapTownSlide or Design.TownPlantedBox or
        Design.TownFlowerCluster or Design.TownPots or Design.TownLeaves or Design.TownPicnicPot or
        Design.TownBridge or Design.MapCommunityHall or Design.TownPot or Design.TownBloom;

    internal static Structure Attach(Structure shape,Design d,Func<int,int,uint> pixel)
    {
        int w=shape.Width,h=shape.Height;
        bool bridge=d==Design.TownBridge && w==128 && h==32;
        var faces=bridge?new List<Facet>():new List<Facet>(shape.WorldFaces);
        var added=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && (pixel(x,y)>>24)>=128;

        if(bridge)
        {
            // Read both contours of the assembled native course, including
            // the missing two atlas columns between 974 and 977. The rise
            // under the span is measured from the last painted pixel.
            int[] foot=new int[w],cap=new int[w];
            for(int x=0;x<w;x++)
            {
                int bottom=h,top=0;
                while(bottom>0 && !Ink(x,bottom-1))bottom--;
                while(top<bottom && !Ink(x,top))top++;
                foot[x]=h-bottom;cap[x]=h-top;
            }
            added.ArchStones(foot,cap);
        }
        else
        {
            // Merge contiguous pixels along a row. A transparent gap
            // divides the actual geometry and the shadow-casting surface.
            float Depth(int x,int y)
            {
                if(!Ink(x,y))return -1;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                bool green=g>r+8 && g>b-18;
                switch(d)
                {
                    case Design.MapTownSlide:
                        // The climbing holds are the warm, purple and
                        // green islands on the blue vertical panel.
                        return x is >=2 and <30 && y is >=34 and <79 &&
                            (r>g+15 || g>b+14 || r>70 && b>g+24)?1:-1;
                    case Design.TownPlantedBox:
                        return y<25 && (green || r>g && g>b*1.5f)?4:-1;
                    case Design.TownLeaves:
                        return y<14 ?Math.Min(8,15-y):-1;
                    case Design.TownFlowerCluster:
                        return y<16?Math.Min(12,24-y):-1;
                    case Design.TownBloom:
                        return y<15?Math.Min(6,15-y):-1;
                    case Design.TownPot:
                        return y<16 || green?Math.Min(6,h-1-y):-1;
                    case Design.TownPicnicPot:
                        return y<15 && green?6:-1;
                    case Design.TownPots:
                        if(y<22 || green || b>r+15 && b>g ||
                            x>=32 && y is >=30 and <=35 && r>g && g>100)
                            return x<27?6:y<26?16:4;
                        return -1;
                    case Design.MapCommunityHall:
                        // Only the inset maroon panes, leaving the mullions,
                        // vertical posts, climbing ivy and lintel intact.
                        return h==160 && y is >=103 and <=130 &&
                            (x is >=32 and <49 or >=148 and <166) &&
                            r<92 && g<32 && b<42 && r>g+15 ?18:-1;
                }
                return -1;
            }
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                float depth=Depth(x,y);
                if(depth<0){x++;continue;}
                int l=x++;
                while(x<w && Depth(x,y)==depth)x++;
                float back=Math.Min(shape.RearDepth,depth+(d==Design.MapTownSlide?2:1.5f));
                added.PaintedStrip(l,x,depth,back,h-y);
            }
        }
        added.AppendTown(faces,d!=Design.MapTownSlide);
        return faces.Count==0?shape:new Structure(faces.ToArray(),w,h,shape.RearDepth,true,separateShadowParts:true);
    }
}

internal sealed partial class Builder
{
    internal void PaintedStrip(int left,int right,float near,float far,int row)
    {
        if(far<=near || row<=near)return;
        Box(left,right,near,far,MathF.Max(0,row-1-near),row-near);
    }

    internal void ArchStones(int[] foot,int[] cap)
    {
        // Connect the inside outline to a recessed underside. The light
        // cap is level, with cutbacks at the two angled bridge returns.
        for(int i=0;i<foot.Length;i++)
        {
            if(foot[i]>=cap[i] || cap[i]<2)continue;
            float x=i,r=i+1,edge=Math.Min(i,foot.Length-1-i);
            // The two end returns lose up to 12 rows of rear depth.
            // The bottom outline must stay at h-foot, even on the mitre.
            float back=Math.Clamp(cap[i]-16,1,12);
            float top=Math.Min(16,cap[i]-back);
            float left=i==0?foot[i]:(foot[i]+foot[i-1])*.5f;
            float right=i+1==foot.Length?foot[i]:(foot[i]+foot[i+1])*.5f;
            left=Math.Clamp(left,0,top);right=Math.Clamp(right,0,top);
            var a=P(x,0,left);var b=P(r,0,right);
            var c=P(r,back,right);var e=P(x,back,left);
            var u=P(x,0,top);var v=P(r,0,top);
            var s=P(r,back,top);var t=P(x,back,top);
            Quad(a,b,c,e,-Vector3.UnitZ);Quad(u,v,s,t,Vector3.UnitZ);
            Quad(a,b,v,u,Vector3.UnitY);Quad(e,c,s,t,-Vector3.UnitY);
            if(i==0 || cap[i-1]<cap[i])Quad(a,e,t,u,-Vector3.UnitX);
            if(i+1==foot.Length || cap[i+1]<cap[i])Quad(b,c,s,v,Vector3.UnitX);
            float lip=Math.Min(4,Math.Min(edge,back-1));
            if(lip>0)Box(x,r,0,back-lip,top,top+lip);
        }
    }

    internal void AppendTown(List<Facet> target,bool casts)
    {
        foreach(var (a,b,c,outside) in faces)
        {
            var cross=Vector3.Cross(b-a,c-a);
            if(cross.LengthSquared()<1e-8f)continue;
            var n=Vector3.Normalize(cross);
            target.Add(new(a,b,c,Vector3.Dot(n,outside)<0?-n:n,casts));
        }
    }
}
