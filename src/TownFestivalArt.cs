using System.Numerics;

namespace StardewPBR;

internal static class TownFestivalArt
{
    internal static bool Buffet(Design model)=>model is Design.MapEggSaladBuffet or Design.MapEggPunchBuffet;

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
