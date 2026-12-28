namespace StardewPBR;

internal static class FairDisplayArt
{
    internal static bool Display(Design model)=>model is
        Design.MapFairProduce or Design.MapFairGrange or Design.MapFairDairy or Design.MapFairFish;
    internal static bool Model(Design model)=>Display(model) || model is Design.MapFairPicnic or Design.MapFairBanner;

    internal static (Design Shape,int Width,int Height) Start(int first)=>first switch
    {
        26=>(Design.MapFairPicnic,3,3),375=>(Design.MapFairBanner,6,2),
        119=>(Design.MapFairProduce,3,4),253=>(Design.MapFairGrange,3,4),
        122=>(Design.MapFairDairy,3,4),125=>(Design.MapFairFish,3,4),
        _=>default
    };

    internal static bool Tile(int first,int x,int y,int tile)
    {
        var (_,w,h)=Start(first);
        return (uint)x<w && (uint)y<h && (tile==first+x+32*y || first==26 && y==1 && tile is 93 or 94);
    }

    internal static bool Dimensions(Sprite sprite)=>sprite is
        {Design:Design.MapFairPicnic,Width:48,Height:48} or {Design:Design.MapFairBanner,Width:96,Height:32} ||
        Display(sprite.Design) && sprite.Width==48 && sprite.Height==64;

    internal static bool Wood(uint c)=>(c&0xffffff) is 0x022056 or 0x101438 or
        0x274d87 or 0x2978ce or 0x153a61 or 0x535a7f or 0x7a8da8;
}

internal sealed partial class Builder
{
    enum FairForm { Round, Long, Tray }
    readonly record struct FairGoods(int Left,int Top,int Right,int Bottom,float Rise,FairForm Form);

    static readonly FairGoods[] ProduceGoods={
        new(2,7,20,24,3.5f,FairForm.Round),new(18,6,34,24,5.6f,FairForm.Round),
        new(30,9,46,28,4.55f,FairForm.Round),new(18,20,33,35,3.85f,FairForm.Round),
        new(5,21,25,39,3.2f,FairForm.Round),new(2,34,24,51,4.1f,FairForm.Round),
        new(22,24,47,50,4.2f,FairForm.Long)
    };
    static readonly FairGoods[] DairyGoods={
        new(5,9,16,26,3.9f,FairForm.Long),new(13,11,23,26,3.6f,FairForm.Long),
        new(20,9,29,25,4f,FairForm.Long),new(27,8,38,25,4.2f,FairForm.Long),
        new(34,7,45,25,3.8f,FairForm.Long),new(4,27,30,45,4.1f,FairForm.Round),
        new(30,27,46,50,3.8f,FairForm.Round)
    };
    static readonly FairGoods[] FishGoods={
        new(2,12,18,30,3.75f,FairForm.Long),new(17,11,33,30,3.5f,FairForm.Long),
        new(32,11,47,29,3.2f,FairForm.Long),new(2,30,18,40,1.9f,FairForm.Tray),
        new(19,30,35,40,1.9f,FairForm.Tray),new(2,40,18,51,1.85f,FairForm.Tray),
        new(19,40,35,51,1.85f,FairForm.Tray),new(35,28,46,36,1.6f,FairForm.Round),
        new(35,35,46,43,1.6f,FairForm.Round),new(35,42,46,51,1.6f,FairForm.Round)
    };

    void PlainFairDisplay()
    {
        Box(.65f,47.35f,4,48,10.65f,12.3f);
        Box(.65f,47.35f,3.45f,5.55f,4.5f,13);
        foreach(int x in new[]{3,42})
        foreach(float d in new[]{1.05f,40.2f})
            Box(x,x+3.5f,d,d+2.75f,0,11.8f);
    }

    internal static Structure FitFairDisplayFurniture(Design design,byte[] mask,Func<int,int,uint> art)
    {
        var builder=new Builder();
        var (w,h,depth)=design switch
        {
            Design.MapFairBanner=>(96,32,7),
            Design.MapFairPicnic=>(48,48,36),
            _=>(48,64,51)
        };
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        switch(design)
        {
            case Design.MapFairBanner:
                builder.AppendPaintedVolume(w,h,Ink,(x,y,n)=>
                {
                    // The lavender stitching stays flush. Only the dark
                    // bound ends and narrow lower hem curl outwards.
                    float hem=y>=28?.42f:0;
                    uint color=art(Math.Min(x,w-1),Math.Min(y,h-1))&0xffffff;
                    float edge=color==0x550049?.3f:0;
                    float z=Math.Max(0,h-y-.69f+hem+edge-.12f*(4-n));
                    return(z,Math.Max(0,z-.85f));
                },compact:true);
                break;
            case Design.MapFairPicnic:
                builder.FairPicnic(Ink,art);
                break;
            default:
                builder.FairDisplay(design,Ink,art);
                break;
        }
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new Structure(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    void FairPicnic(Func<int,int,bool> ink,Func<int,int,uint> art)
    {
        const int w=48,h=48;
        AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y<12,(_,_,_)=>(4.8f,3.4f),compact:true);
        AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y is >=12 and <=36,(_,y,_)=>
        {
            float z=y is 17 or 23 or 29?.45f:0;
            return(Math.Min(9.8f-z,h-y),Math.Min(8.45f,h-y));
        },compact:true);
        AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y>=37,(x,y,_)=>
        {
            float z=y<=44 && x is >=5 and <=42?Math.Min(5.6f,h-y):Math.Max(.16f,h-y-.6f);
            return(z,Math.Max(0,z-1.78f));
        },compact:true);
        foreach(int x in new[]{6,37})Box(x,x+3.5f,22,23.8f,0,8.45f);

        // Food stamped onto the tabletop is foreground art. The plate's
        // outline and the smaller cup stay separate from the timber grain.
        bool Serving(int x,int y)=>ink(x,y) && y is >=18 and <=29 &&
            !FairDisplayArt.Wood(art(x,y));
        AppendPaintedVolume(w,h,Serving,(x,y,n)=>
        {
            uint c=art(Math.Min(x,w-1),Math.Min(y,h-1))&0xffffff;
            float rise=c is 0xd1ebba or 0xddffff?.52f:0;
            float z=Math.Min(h-y,10.15f+.29f*n+rise);
            return(z,Math.Max(9.4f,z-1.06f));
        },compact:true);
    }

    void FairDisplay(Design design,Func<int,int,bool> ink,Func<int,int,uint> art)
    {
        const int w=48,h=64;
        static float Floor(int y)=>11.25f+Math.Clamp((34-y)*.0375f,-.65f,.95f);
        AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y<=51,(x,y,n)=>
        {
            // The top lip surrounds the shallow wood floor. Its own
            // corners and lettering remain flush with the timber face.
            bool rim=x is <=2 or >=46 || y<=13 || y>=50;
            float z=Floor(y)+(rim?1.85f:0)-.12f*(4-n);
            return(Math.Min(h-y,z),Math.Max(0,Math.Min(h-y-.52f,Floor(y)-1.4f)));
        },compact:true);
        AppendPaintedVolume(w,h,(x,y)=>ink(x,y) && y>=52,(x,y,_)=>
        {
            float z=Math.Max(.22f,h-y-1.2f);
            return(z,Math.Max(0,z-2.6f));
        },compact:true);
        foreach(int x in new[]{3,42})Box(x,x+3.55f,39.5f,42,0,10.7f);

        var goods=design switch
        {
            Design.MapFairProduce=>ProduceGoods,Design.MapFairDairy=>DairyGoods,
            Design.MapFairFish=>FishGoods,_=>Array.Empty<FairGoods>()
        };
        foreach(var item in goods)
        {
            bool Painted(int x,int y)=>x>=item.Left && x<item.Right && y>=item.Top && y<item.Bottom &&
                ink(x,y) && !FairDisplayArt.Wood(art(x,y));
            var rows=new (int Left,int Right)[item.Bottom-item.Top];
            for(int y=item.Top;y<item.Bottom;y++)
            {
                int left=item.Right,right=item.Left;
                for(int x=item.Left;x<item.Right;x++)
                    if(Painted(x,y)){left=Math.Min(left,x);right=Math.Max(right,x+1);}
                rows[y-item.Top]=(left,right);
            }
            AppendPaintedVolume(w,h,Painted,(x,y,n)=>
            {
                var (left,right)=rows[Math.Clamp(y-item.Top,0,rows.Length-1)];
                float span=Math.Max(1,right-left);
                float u=Math.Clamp((2*x-left-right)/span,-1,1);
                float v=Math.Clamp((2f*y-item.Top-item.Bottom)/(item.Bottom-item.Top),-1,1);
                float relief=item.Form switch
                {
                    FairForm.Round=>.25f+.75f*MathF.Sqrt(Math.Max(0,1-u*u-.72f*v*v)),
                    FairForm.Long=>.28f+.72f*MathF.Sqrt(Math.Max(0,1-u*u))*(1-.27f*MathF.Abs(v)),
                    _=>.68f+.08f*n
                };
                float z=Math.Min(h-y,Floor(y)+item.Rise*relief);
                return(z,Math.Max(0,Math.Min(z-.24f,Floor(y))));
            },compact:true);
        }
    }
}
