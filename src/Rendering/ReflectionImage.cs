using System.Numerics;

namespace StardewPBR;

// Only the image above the interface diffuses. Keep coverage premultiplied
// with both light terms so a soft silhouette also transmits the right amount
// of water. The compositor still applies sunlight visibility at the receiver.
internal readonly record struct MirrorRay(Vector4 Light,Vector3 Sun,float Spread,bool Farmer)
{
    // At full spread the two filter passes retain sqrt(.90) each.
    // Split the remaining weight equally between the two adjacent texels.
    static readonly float FarmerTap=(1-MathF.Sqrt(.90f))*.5f;

    internal float Mix=>Light.W;
    internal Vector3 Color=>new(Light.X,Light.Y,Light.Z);
    internal static MirrorRay From(Vector3 color,Vector3 sun,float mix,int clearance,bool farmer=false)
    {
        // The contact and its first neighbour stay crisp. At one tile
        // offshore the filter reaches its full two-source-pixel radius.
        float t=Math.Clamp((clearance-2)/14f,0,1);
        return new(new(color*mix,mix),sun*mix,t*t*(3-2*t),farmer);
    }

    internal MirrorRay Filter(in MirrorRay left,in MirrorRay right,in MirrorRay farLeft,in MirrorRay farRight)
    {
        // Extend the last wet sample across a clipped footprint. Never
        // reach past a missing sample into a different reflection.
        var a=left.Mix>0?left:this;
        var b=right.Mix>0?right:this;
        // Limit both sides of the silhouette. A full-strength tap from
        // neighbouring water would leave a blurry outline around the farmer.
        if(Farmer || a.Farmer || b.Farmer)
        {
            float tap=FarmerTap*Spread;
            return new(Light+tap*(a.Light+b.Light-2*Light),
                Sun+tap*(a.Sun+b.Sun-2*Sun),Spread,Farmer);
        }
        var c=left.Mix>0 && farLeft.Mix>0?farLeft:a;
        var d=right.Mix>0 && farRight.Mix>0?farRight:b;
        if(c.Farmer)c=this;
        if(d.Farmer)d=this;
        float near=.25f*Spread,far=.085f*Spread*Spread;
        return new(Light+near*(a.Light+b.Light-2*Light)+far*(c.Light+d.Light-2*Light),
            Sun+near*(a.Sun+b.Sun-2*Sun)+far*(c.Sun+d.Sun-2*Sun),Spread,Farmer);
    }
}

// One reusable strip covering the water rows in this view. Write the
// horizontal pass in place. The vertical pass can then be read in parallel.
internal sealed class ReflectionImage
{
    MirrorRay[] pixels=Array.Empty<MirrorRay>();
    int stride,offset,rows,pad,columns;

    internal void Begin(int width,int firstRow,int endRow,int margin=0)
    {
        pad=margin;columns=width;
        stride=width+2*pad;
        rows=endRow-firstRow+2*pad;
        offset=(2-firstRow+pad)*stride+pad;
        int size=(rows+4)*stride;
        // Leave headroom when the waterline scrolls by one row per frame.
        if(pixels.Length<size)pixels=new MirrorRay[Math.Max(size,pixels.Length+pixels.Length/4)];
        else Array.Clear(pixels,0,size);
    }

    int Address(int index)=>index+offset+(pad==0?0:index/columns*(2*pad));
    internal void Set(int index,MirrorRay ray)=>pixels[Address(index)]=ray;
    internal void SetBorder(int x,int y,MirrorRay ray)=>pixels[y*stride+x+offset]=ray;

    internal void BlurRows()
    {
        for(int y=2;y<rows+2;y++)
        {
            MirrorRay previous=default,before=default;
            int end=(y+1)*stride;
            for(int i=y*stride;i<end;i++)
            {
                var center=pixels[i];
                if(center.Spread>0)
                    pixels[i]=center.Filter(previous,i+1<end?pixels[i+1]:default,
                        before,i+2<end?pixels[i+2]:default);
                before=previous;
                previous=center;
            }
        }
    }

    // The mirror remains a continuous, stationary image until the last
    // lookup. A moving crest bends both the reflected light and its mask.
    // Never interpolate a silhouette with a dry shore or a previous row.
    internal MirrorRay At(int index,Vector2 shift)
    {
        int address=Address(index);
        var center=Filtered(address);
        if(shift==default)return center;
        int x=address%stride,y=address/stride;
        int dx=(int)MathF.Floor(shift.X),dy=(int)MathF.Floor(shift.Y);
        float u=shift.X-dx,v=shift.Y-dy;
        MirrorRay Read(int a,int b)
        {
            if((uint)(x+a)>=stride || (uint)(y+b-2)>=rows)return center;
            int j=address+a+b*stride;
            return pixels[j].Mix>0?Filtered(j):center;
        }
        static MirrorRay Blend(MirrorRay a,MirrorRay b,float t)=>new(
            Vector4.Lerp(a.Light,b.Light,t),Vector3.Lerp(a.Sun,b.Sun,t),a.Spread,a.Farmer);
        return Blend(Blend(Read(dx,dy),Read(dx+1,dy),u),
            Blend(Read(dx,dy+1),Read(dx+1,dy+1),u),v);
    }

    internal MirrorRay At(int index)=>Filtered(Address(index));
    MirrorRay Filtered(int i)
    {
        ref readonly var center=ref pixels[i];
        return center.Spread==0?center:center.Filter(pixels[i-stride],pixels[i+stride],
            pixels[i-2*stride],pixels[i+2*stride]);
    }
}
