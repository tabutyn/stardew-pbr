using System.Numerics;

namespace StardewPBR;

internal static class TownFestivalArt
{
    internal static bool Buffet(Design model)=>model is Design.MapEggSaladBuffet or Design.MapEggPunchBuffet;
    internal static bool Model(Design model)=>Buffet(model) ||
        model is Design.MapFairTent or Design.MapFairCabinet;

    internal static bool TentTile(int x,int y,int tile)
    {
        if((uint)x>=6 || (uint)y>=5)return false;
        if(tile==113+32*y+x)return true;
        if(y<2)return false;
        if(x is >=1 and <=4 && tile==21+(y-2)*32+x)return true;
        if(x is not (2 or 3))return false;
        // Different shops and games replace only the center pair. The
        // red and white tent shell keeps its own complete native course.
        return y switch
        {
            2=>tile is >=432 and <=447,
            3=>tile is >=464 and <=479,
            4=>tile is >=492 and <=511,
            _=>false
        };
    }

    internal static bool CabinetTile(int x,int y,int tile)=>(uint)x<2 && (uint)y<3 && tile==111+32*y+x;

    internal static bool Canvas(uint ink)=>(ink&0xffffff) is
        0xcdcdf2 or 0x2b2ed3 or 0xfcfcfc or 0x383bff or 0x3324a0 or 0x371b7a or 0x9a9dff;

    internal static float CabinetSurface(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=9 and <=22 && y is >=5 and <=13 && r<95 && g<78)return -.95f;
        // Vent slots and the backs of the two display shelves sit below
        // the face. Raised fruit and the shelf lip follow their own ink.
        if(x is >=3 and <=28 && y is >=17 and <=34)
        {
            if(r<85 && g<70 && b<74)return -1.35f;
            if(r>g+27 && g>b+6)return .75f;
        }
        return 0;
    }


    internal static bool BuffetTile(Design model,int x,int y,int tile)
    {
        if((uint)x>=2 || (uint)y>=5 || !Buffet(model))return false;
        int start=model==Design.MapEggSaladBuffet?72:0;
        return tile==(y==4?128+x:start+y*32+x);
    }

    internal static bool Cloth(uint ink)=>(ink&0xffffff) is
        0xd1ebba or 0x2b653a or 0x6ba46b or 0xf1fce8;
}

internal sealed partial class Builder
{
    const int BuffetWidth=32,BuffetHeight=80;
    const float Tabletop=16;

    enum Dish { Plate, Bowl, Bottle, Cup }
    readonly record struct BuffetPiece(int Left,int Top,int Right,int Bottom,float Rise,Dish Form);
    static readonly BuffetPiece[] SaladBuffet={
        new(9,4,31,23,4.4f,Dish.Bowl),new(5,4,9,10,2.25f,Dish.Cup),
        new(4,20,11,26,1.55f,Dish.Plate),new(4,27,11,42,5.45f,Dish.Bottle),
        new(13,24,21,38,5.25f,Dish.Bottle),new(13,39,29,48,1.7f,Dish.Plate),
        new(3,43,7,49,2.25f,Dish.Cup),new(6,50,26,61,1.9f,Dish.Plate)
    };
    static readonly BuffetPiece[] PunchBuffet={
        new(4,4,18,13,1.6f,Dish.Plate),new(16,10,30,18,1.65f,Dish.Plate),
        new(4,13,18,23,2.25f,Dish.Bowl),new(16,20,27,28,2f,Dish.Bowl),
        new(4,24,15,33,1.55f,Dish.Plate),new(23,27,30,33,1.45f,Dish.Plate),
        new(9,33,31,51,4.55f,Dish.Bowl),new(3,42,7,48,2.15f,Dish.Cup),
        new(5,49,10,55,2.1f,Dish.Cup),new(12,54,23,61,1.55f,Dish.Plate),
        new(3,56,10,62,1.35f,Dish.Plate)
    };

    void PlainBuffet()
    {
        Box(.35f,31.65f,1,63.75f,14.45f,Tabletop);
        Box(.35f,31.65f,.5f,2.15f,4.7f,Tabletop);
        foreach(float x in new[]{3f,28f})
        foreach(float depth in new[]{1f,60.9f})
            Box(x-1.2f,x+1.2f,depth,depth+2.25f,0,14.45f);
    }

    internal static Structure FitTownBuffet(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<BuffetWidth && (uint)y<BuffetHeight &&
            mask[y*BuffetWidth+x]!=0;
        // The shared fifth row supplies the cloth overhang and the two
        // visible legs. The four upper rows are the horizontal table.
        builder.AppendPaintedVolume(BuffetWidth,BuffetHeight,(x,y)=>Ink(x,y) && y<64,
            (_,y,_)=>(Math.Min(Tabletop,BuffetHeight-y),14.45f),compact:true);
        builder.AppendPaintedVolume(BuffetWidth,BuffetHeight,(x,y)=>Ink(x,y) && y>=64,
            (_,y,_)=>(Math.Max(0,BuffetHeight-y-.35f),Math.Max(0,BuffetHeight-y-2.1f)),compact:true);
        foreach(float x in new[]{3f,28f})
            builder.Box(x-1.17f,x+1.17f,60.9f,63.15f,0,14.45f);

        foreach(var dish in design==Design.MapEggSaladBuffet?SaladBuffet:PunchBuffet)
            builder.BuffetDish(dish,Ink,pixel);

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var table=new Structure(faces.ToArray(),BuffetWidth,BuffetHeight,66,true,separateShadowParts:true);
        table.UsePaintedContacts();
        return table;
    }

    void TownFairTent()
    {
        // The cloth opens onto an inset counter and the two real feet.
        Eaves(2,32,1.4f,(2,8),(17,40),(46,51),(50,51),(80,40),(94,8));
        Box(8,12,3,10,0,18);
        Box(84,88,3,10,0,18);
        Box(31,64,4,17,0,16);
    }

    void TownFairCabinet()
    {
        Box(3,7,3.2f,10.2f,0,9);
        Box(25,29,3.2f,10.2f,0,9);
        Box(.6f,31.4f,2,14.3f,5.7f,10);
        Box(2,30,4.6f,14.3f,10,30.4f);
        Box(1,3.35f,2.3f,14,10,31.1f);
        Box(28.65f,31,2.3f,14,10,31.1f);
        Box(2.8f,29.2f,1.9f,8.6f,13.3f,14.6f);
        Box(2.8f,29.2f,1.9f,8.6f,21.2f,22.55f);
        Box(.35f,31.65f,1.4f,14.5f,29.4f,32.6f);
    }

    internal static Structure FitTownFairTent(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=96,h=80;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        bool Portal(int x,int y)=>x is >=30 and <68 && y is >=38 and <80 && !TownFestivalArt.Canvas(pixel(x,y));
        float Curtain(int x,int y)
        {
            // The apex is at x48. Follow the four native folds outward
            // to the stakes. Near and far cloth skins leave air between.
            float radius=(x-48)/46.5f;
            float centered=MathF.Sqrt(Math.Max(0,1-radius*radius));
            float front=2.3f+(1-centered)*5.3f;
            // Preserve the taper with a shared roof pitch, so long
            // strips on a single fold can be submitted together.
            float d=front+Math.Max(0,25.85f-y*(25.85f/39));
            return Math.Clamp(h-y-d,0,h-y);
        }
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && !Portal(x,y),(x,y,_)=>
        {
            float z=Curtain(x,y);
            return(z,Math.Max(0,z-1.1f));
        },compact:true);
        bool FarCanvas(int x,int y)=>Ink(x,y) && !Portal(x,y) && TownFestivalArt.Canvas(pixel(x,y));
        builder.AppendPaintedVolume(w,h,FarCanvas,(x,y,_)=>
        {
            float lateral=Math.Clamp((x-48)/47f,-1,1);
            float width=MathF.Sqrt(1-lateral*lateral);
            float separation=Math.Min(width*20,Math.Clamp(y*.61f,1.3f,20));
            float rear=Math.Max(0,Curtain(x,y)-separation);
            return(rear,Math.Max(0,rear-.8f));
        },compact:true);
        // The original painted vendor and packing are behind the canvas
        // opening. The wood counter moves forward at the lower ledge.
        builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Portal(x,y),(x,y,_)=>
        {
            float d=y<60?11.9f:3.3f;
            float z=Math.Max(0,h-y-d);
            return(z,Math.Max(0,z-(y<60?1.65f:3.5f)));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var tent=new Structure(faces.ToArray(),w,h,42,true,separateShadowParts:true);
        tent.UsePaintedContacts();
        return tent;
    }

    void BuffetDish(BuffetPiece dish,Func<int,int,bool> ink,Func<int,int,uint> pixel)
    {
        var rowBounds=new (int Left,int Right)[dish.Bottom-dish.Top];
        for(int y=dish.Top;y<dish.Bottom;y++)
        {
            int left=dish.Right,right=dish.Left;
            for(int x=dish.Left;x<dish.Right;x++)
            {
                if(!ink(x,y) || TownFestivalArt.Cloth(pixel(x,y)))continue;
                left=Math.Min(left,x);right=Math.Max(right,x+1);
            }
            rowBounds[y-dish.Top]=(left,right);
        }
        bool Part(int x,int y)
        {
            if(y<dish.Top || y>=dish.Bottom || !ink(x,y))return false;
            var (left,right)=rowBounds[y-dish.Top];
            return x>=left && x<right;
        }

        // Each serving piece uses its measured painted outline. Leave its
        // green cloth shadow on the tabletop and follow the bottle neck,
        // bowl rim, or shallow platter rather than extending the whole top.
        float cx=(dish.Left+dish.Right)*.5f,cy=(dish.Top+dish.Bottom)*.5f;
        float width=(dish.Right-dish.Left)*.5f,height=(dish.Bottom-dish.Top)*.5f;
        AppendPaintedVolume(BuffetWidth,BuffetHeight,Part,(x,y,neighbors)=>
        {
            float u=(x-cx)/width,v=(y-cy)/height;
            float radius=MathF.Sqrt(u*u+v*v);
            float relief=dish.Form switch
            {
                Dish.Bottle=>Math.Clamp((dish.Bottom-y)*.82f+MathF.Sqrt(Math.Max(0,1-u*u))*.6f,.35f,dish.Rise*1.6f),
                Dish.Bowl=>dish.Rise*(.38f+.62f*Math.Clamp(1-MathF.Abs(radius-.76f)*2.4f,0,1)),
                Dish.Cup=>dish.Rise*(.53f+.47f*neighbors*.25f),
                _=>dish.Rise*(.60f+.40f*Math.Max(0,1-radius))
            };
            float front=Tabletop+relief;
            float rear=Tabletop+Math.Max(.18f,relief-(dish.Form==Dish.Bottle?2.35f:.85f));
            return(front,rear);
        },compact:true);
    }
}
