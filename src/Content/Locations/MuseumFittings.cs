namespace StardewPBR;

internal sealed partial class Builder
{
    internal static Structure? FitMuseumCase(Sprite sprite,byte[] paint)
    {
        if(!MuseumArt.Case(sprite.Design))return null;
        int width=sprite.Width,height=sprite.Height;
        var runs=new (int Near,int Far)[width];
        for(int x=0;x<width;x++)
        {
            int first=0,last=height-1;
            while(first<height && paint[first*width+x]==0)first++;
            while(last>first && paint[last*width+x]==0)last--;
            if(first<height)
                runs[x]=(height-last-1,height-first-MuseumArt.TableTop);
        }

        int depth=runs.Max(r=>r.Far);
        if(depth<=0)return null;
        var builder=new Builder();
        // The native front ends in the same fourteen painted rows. The
        // first texel of each column then gives the actual reach of the
        // level top, including shallow wings and the long central stem.
        for(int x=0;x<width;)
        {
            var span=runs[x];
            int right=x+1;
            while(right<width && runs[right]==span)right++;
            if(span.Far>span.Near)
                builder.Box(x,right,span.Near,span.Far,0,MuseumArt.TableTop);
            x=right;
        }
        return builder.SkinMeasuredFurniture(width,height,depth,paint);
    }

    internal static Structure? FitMuseumExhibit(Sprite sprite,byte[] paint)
    {
        if(!MuseumArt.Exhibit(sprite.Design))return null;
        int width=sprite.Width,height=sprite.Height;
        const int support=MuseumArt.TableTop;
        int rows=height-support;
        int left=width,right=0,top=rows,bottom=0;
        bool Painted(int x,int y)=>(uint)y<rows && paint[y*width+x]!=0;
        for(int y=0;y<rows;y++)
        for(int x=0;x<width;x++)
        {
            if(!Painted(x,y))continue;
            left=Math.Min(left,x);right=Math.Max(right,x+1);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
        }
        if(left==right || right==0)return null;
        var builder=new Builder();
        bool flat=sprite.Design==Design.MapMuseumRelicFlat ||
            sprite.Design==Design.MapMuseumBone && right-left>1.75f*(bottom-top);
        if(flat)
        {
            // The diagonal contour of a scroll is its footprint on the
            // case, including the rolled ends and gaps between them.
            const float surface=support+.45f;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;)
            {
                if(!Painted(x,y)){x++;continue;}
                int end=x+1;
                while(end<right && Painted(end,y))end++;
                float near=Math.Max(0,height-y-1-surface),far=height-y-surface;
                builder.Box(x,end,near,far,support,surface);
                x=end;
            }
            return builder.SkinMeasuredFurniture(width,height,Math.Max(1,rows-top),paint);
        }

        float front=rows-bottom;
        float breadth=Math.Max(1,(right-left)*(sprite.Design switch
        {
            Design.MapMuseumEgg=>.72f,
            Design.MapMuseumBone=>.40f,
            Design.MapMuseumGem=>.57f,
            _=>.60f
        }));
        float middle=front+breadth*.5f,center=(left+right)*.5f,half=(right-left)*.5f;
        int depth=Math.Clamp((int)MathF.Ceiling(front+breadth+1),1,rows);
        bool Solid(int x,int d,int z)
        {
            int y=height-1-d-z;
            if(z<support || !Painted(x,y) || !Painted(x,y-1))return false;
            if(z==support && d<=front+1)return true;
            float across=(x+.5f-center)/half;
            float radius=breadth*.5f*MathF.Sqrt(Math.Max(.08f,1-across*across));
            return MathF.Abs(d+.5f-middle)<=radius;
        }
        builder.FurnitureVolume(width,height,depth,Solid,exterior:true);
        var fit=builder.SkinMeasuredFurniture(width,height,depth,paint);
        bool extended=false;
        for(int y=top;y<bottom;y++)
        for(int x=left;x<right;x++)
        {
            if(!Painted(x,y) || fit.Comparison.Hit(x,y,out _,out _))continue;
            // Complete single-pixel outlines on the same view ray as the
            // measured body. Keep every solid above the real case top.
            float d=Math.Clamp(middle,0,Math.Min(depth-1,rows-y-1));
            float z=height-y-1-d;
            builder.Box(x,x+1,d+.05f,d+.54f,z+.02f,z+.42f);
            extended=true;
        }
        return extended?builder.SkinMeasuredFurniture(width,height,depth,paint):fit;
    }
}
