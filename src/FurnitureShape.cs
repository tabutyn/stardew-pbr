namespace StardewPBR;

// The game supplies the current frame and flip for each rotation. Fit
// once per variant, then translate the same shape for each instance.
internal static class FurnitureShape
{
    internal static PropShape? Make(Design design,int depth,int turn,int width,int height,bool flip,
        ReadOnlySpan<uint> pixels)
    {
        if(width is <2 or >128 || height is <2 or >128 || pixels.Length!=width*height ||
            depth<=0 || !Builder.FurnitureModel(design))return null;
        int l=width,r=0,t=height,b=0;
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int u=flip?width-1-x:x;
            if(pixels[y*width+u]>>24<128)continue;
            l=Math.Min(l,x);r=Math.Max(r,x+1);
            t=Math.Min(t,y);b=Math.Max(b,y+1);
        }
        if(r-l<2 || b-t<2)return null;
        int w=r-l,h=b-t;
        var sprite=new Sprite(Kind.Furniture,l,t,w,h,height,depth,design,Turn:turn);
        var proxy=Proxy.Build(new[]{sprite})[0];
        if(proxy.Mesh is not { } template)return null;
        var art=new Cutout(l+w/2,b,w,h);
        var mask=new byte[w*h];
        for(int y=t;y<b;y++)
        for(int x=l;x<r;x++)
        {
            uint pixel=pixels[y*width+(flip?width-1-x:x)];
            if(pixel>>24<128)continue;
            mask[(y-t)*w+x-l]=1;
            art.Paint(x,y,pixel|0xff000000u);
        }
        return new(art,proxy with {Mesh=SpriteSkin.Shape(template,mask,false)});
    }
}
