using System.Numerics;

namespace StardewPBR;

internal static class FieldOfficeArt
{
    internal const int Columns=10;

    internal readonly record struct Exhibit(Design Design,int Foot);
    internal static Exhibit Restoration(string asset,int u,int v,int w,int h,float x,float y)
    {
        if(asset!="loosesprites/cursors2")return default;
        return (u,v,w,h) switch
        {
            (210,184,46,43) when At(48,68)=>new(Design.MapFieldSkeleton,130),
            (195,185,14,42) when At(16,80)=>new(Design.MapFieldSnake,136),
            (212,171,16,12) when At(41,44.2f)=>new(Design.MapFieldSpecimen,65),
            (232,169,14,15) when At(105,42)=>new(Design.MapFieldSpecimen,65),
            (194,167,16,17) when At(16,57)=>new(Design.MapFieldRestoredPlant,80),
            (224,148,32,21) when At(120,51)=>new(Design.MapFieldRestoredPlant,80),
            _=>default
        };

        bool At(float left,float top)=>Math.Abs(x-left)<.1f && Math.Abs(y-top)<.3f;
    }

    internal static bool Specimen(Design design)=>design is
        Design.MapFieldSkeleton or Design.MapFieldSnake or Design.MapFieldSpecimen or Design.MapFieldRestoredPlant;

    internal static float Support(Design design)=>design switch
    {
        Design.MapFieldSkeleton=>18, Design.MapFieldRestoredPlant=>6,
        Design.MapFieldSnake=>14, _=>0
    };

    internal static int RestoreMask(bool skeleton,bool snake,bool bat,bool frog,bool left,bool right)=>
        (skeleton?1:0)|(snake?2:0)|(bat?4:0)|(frog?8:0)|(left?16:0)|(right?32:0);

    internal static bool Sheet(string name)=>
        name.Replace((char)92,'/').Equals("Maps/Island_FieldOffice_Tilesheet",StringComparison.OrdinalIgnoreCase);

    internal static readonly RoomDrawing[] Drawings=
    {
        new(Design.MapFieldTable,3,117,118,119,63,64,65,73,74,75),
        new(Design.MapFieldDesk,2,29,-1,57,58,67,116,77,78),
        new(Design.MapFieldCabinet,1,51,61,71),
        new(Design.MapFieldPot,1,41),new(Design.MapFieldPot,1,48),
        new(Design.MapFieldFoliage,2,8,9,18,19),
        new(Design.MapFieldSurvey,2,24,25,34,35),
        new(Design.MapFieldPlaque,2,22,23,32,33),
        new(Design.MapFieldPlaque,2,26,27,36,37),
        // The mounted stamps are sampled by both the support and its
        // fittings. Register them first so individual picks go to the art.
        new(Design.MapFieldCanvas,Columns,
             0, 1, 2, 3, 4, 5, 6, 7,-1,-1,
            10,11,12,13,14,15,16,17,-1,-1,
            20,21,22,23,24,25,26,27,28,-1,
            30,31,32,33,34,35,36,37,38,39,
            -1,-1,-1,-1,-1,-1,-1,-1,-1,-1)
    };

    internal static bool Model(Design design)=>design is Design.MapFieldTable or
        Design.MapFieldDesk or Design.MapFieldCabinet or Design.MapFieldPot or
        Design.MapFieldFoliage or Design.MapFieldSurvey or Design.MapFieldPlaque or Design.MapFieldCanvas || Specimen(design);

    internal static bool Matte(int r,int g,int b)=>(r|g|b)==0;

    // The surrounding opaque black pixels are the backdrop. Replacing
    // the painted furniture in the floor uses the neighboring clear mat.
    internal static bool FloorBehind(Design design,int x,int y)=>y is >=65 and <156 &&
        x is >=15 and <145 && design is Design.MapFieldTable or Design.MapFieldDesk or
            Design.MapFieldPot or Design.MapFieldCabinet or Design.MapFieldFoliage;
    internal static bool FloorInk(uint color)=>color!=0 && (color&255)<((color>>8)&255);
    internal static bool BehindCanvas(int y)=>y<65;
    internal static int MatSample(int x,int y)=>32+(x&15)+Columns*16*(96+(y&15));

    internal static uint CanvasPaint(Cutout art,Vector3 p)
    {
        int x=Math.Clamp((int)p.X,12,147);
        int row=Math.Clamp(64-(int)MathF.Ceiling(p.Z),0,63);
        // Reuse the color at the same height on an uninterrupted
        // strip. Never reflect the lights or chart onto the lower cloth.
        uint Pixel(int col,int y)=>art.Pixel(art.Left+col,art.Y-art.Height+y);
        uint direct=Pixel(x,row);
        if(direct!=0)return direct;
        uint tint=Pixel(x<80?60:99,Math.Clamp(row,19,56));
        return tint!=0?tint:Pixel(61,38);
    }

    internal static bool Ink(Design model,int u,int v,int r,int g,int b)=>model switch
    {
        Design.MapFieldTable or Design.MapFieldCabinet or Design.MapFieldPot=>r>g && g>b,
        Design.MapFieldDesk=>r>g && g>b || r==g && r>b || b>r && g>38 ||
            (u is >=115 and <124 && v<86 || u>=144 && v<48 || u is >=123 and <127 && v>=112) && r>b && b>g,
        Design.MapFieldSurvey=>(u,v) is (>=64 and <96,>=41 and <58) && !Matte(r,g,b),
        Design.MapFieldFoliage=>g>r,
        Design.MapFieldCanvas=>
            !Matte(r,g,b) && v<64 &&
            !(v is >=41 and <58 && (u is >=41 and <57 or >=64 and <96 or >=103 and <119)),
        Design.MapFieldPlaque=>r>g && g>b && v is >=41 and <57 && (u is >=41 and <57 or >=103 and <119),
        _=>true
    };
}

internal sealed partial class Builder
{
    void MapFieldTable()
    {
        // The two bands of carving belong to the front apron. The
        // four legs touch the underside of the slab on both sides.
        Box(0,48,0,19,16,18);
        Box(0,48,0,2,14,16);
        Box(1,47,0,2,7,14);
        Box(0,48,0,1,8,11);
        foreach(int left in new[]{0,43})
        {
            Box(left,left+5,0,2,0,4);
            Box(left+1,left+4,0,4,0,16);
            Box(left,left+5,2,4,0,2);
            Box(left,left+5,15,19,0,16);
        }
        Box(1,10,0,3,6,7);
        Box(39,47,0,3,6,7);
        Box(0,8,0,.5f,5,5.75f);
        Box(41,48,0,.5f,5,5.75f);
        Box(0,6,0,1,4,5);
        Box(42,48,0,1,4,5);
    }

    void MapTradeTable()
    {
        Box(1,47,1,23,16,18);
        Box(2,46,2,5,12,16);
        Box(3,7,1,5,0,12);
        Box(41,45,1,5,0,12);
        Box(3,7,19,22,0,16);
        Box(41,45,19,22,0,16);
    }

    void MapFieldDesk()
    {
        // Open counter with a low front, narrow return and a high
        // plinth. The desk lamp is split between Front and Buildings.
        Box(0,32,0,11,0,10);
        Box(0,32,0,12,10,12);
        Box(0,9,12,25,0,12);
        Box(0,16,19,25,12,18);
        Box(0,15,16,25,14,18);
        Box(15,16,16,25,16,18);
        Box(16,32,24,26,13,15);
        Roof(20,25,18,(0,21),(2,22),(3,23),(13,23),(14,22),(16,21));
        // A ridge along the folded red shade.
        Roof(21,24,21,(3,26),(5,26),(6,28),(9,28),(10,26),(12,26));
        Turn(13,8,2,2,8,(12,.78f),(13,1),(14,1),(15,.79f));
    }

    void MapFieldCabinet()
    {
        Box(0,16,0,33,0,12);
        Box(0,16,0,33,12,15);
    }

    void MapFieldPot()
    {
        VesselCourse[] body={
            new(0,8,3.5f,5.2f,4),new(1,8,5.625f,5,4.75f,2.5f),
            new(3.125f,8,6.375f,5,4.5f),new(4,8,6.9f,5,4),
            new(4,8,7.75f,5,4),new(6,8,8,5,4),new(6,8,7,5,4),
            new(6,8,6,5,3),new(5,8,6,5,3),new(1,8,3,5,2)};
        Vase(body,7,24);
    }

    internal static Structure SurveyLeaves(byte[] ink)
    {
        // The long outer leaves curl forward from the common crown.
        // Follow the actual gaps between tips on the source drawing.
        var b=new Builder();
        int depth=b.AppendPaintedVolume(32,32,(x,y)=>ink[32*y+x]!=0,(x,y,_)=>
        {
            float rise=26-y,reach=Math.Abs(x-15);
            float offset=rise/24*(x<15?-3:2)+Math.Min(rise,6)*reach/25;
            float z=rise+offset;
            return(z,Math.Max(0,z-.9f));
        },compact:true);
        var leaves=new List<Facet>();
        b.AppendTown(leaves,true);
        return new(leaves.ToArray(),32,32,depth,true){NativeContacts=true};
    }

    void MapFieldFoliage()
    {
        // Nominal leaf directions before the painted gaps are available.
        Eaves(6,7,1,(4,6),(13,1),(22,1),(32,4));
        Eaves(7,8,1,(5,16),(14,6),(21,11),(30,13));
        Roof(8,9,0,(11,18),(14,21),(15,11),(22,17),(24,10));
    }

    void MapFieldSkeleton()
    {
        Box(5,38,7,11,38,42);
        Roof(8,15,27,(9,39),(16,42),(27,43),(34,42),(39,39));
        Turn(38,12,7,6,10,(35,.66f),(39,1),(42,.87f),(43,.48f));
        Roof(12,16,26,(0,44),(4,40),(12,39));
        Box(7,11,2,6,17,37);
        Box(11,15,17,20,17,34);
        Box(31,35,1,5,17,37);
        Box(35,39,16,20,17,32);
    }

    void MapFieldSnake()
    {
        Box(1,13,4,32,14,15.5f);
        Turn(7,8,5,4,10,(14.5f,.80f),(16.5f,.85f),(18.5f,.47f));
    }

    void MapFieldSpecimen()
    {
        Box(1,15,1,4,6,16);
        Box(5,11,0,4,7,13);
    }

    void MapFieldRestoredPlant()
    {
        Turn(16,4,13,4,12,(6,.17f),(9,.49f),(12,.81f),(15,1),(18,.47f));
    }

    void MapFieldCanvas()
    {
        // A continuous cross section from the two guy ropes to the
        // ridge. The plane beneath the nails is the mount for all three
        // drawings. Empty paint behind a plaque is still solid canvas.
        Roof(16,18,0,(12,10),(29,17),(32,22),(40,49),(42,51),(72,51),
            (80,59),(88,51),(118,51),(120,49),(128,22),(131,17),(148,10));
    }

    // The two wood plates are inset differently in their stamps. Their
    // rear sits on the canvas, with a raised lip and four corner pins.
    internal static Structure SurveyPlaque(byte[] ink,bool chart=false)
    {
        const int size=32;
        bool Ink(int x,int y)=>ink[y*size+x]!=0;
        var builder=new Builder();
        int left=Enumerable.Range(0,size).First(x=>Enumerable.Range(0,size).Any(y=>Ink(x,y)));
        int top=Array.FindIndex(ink,b=>b!=0)/size;
        int depth=builder.AppendPaintedVolume(size,size,Ink,(x,y,n)=>
        {
            int a=x-left,b=y-top;
            bool edge=a<=1 || a>=15 || b<=1 || b>=15;
            bool pin=!chart && a is 2 or 3 or 13 or 14 && b is 2 or 3 or 13 or 14;
            float face=chart?(a is >9 and <26 && b is >1 and <16?1.25f:1):
                pin?1.75f:edge?1.5f:1;
            return(size-y+face,size-y);
        },compact:true);
        var facets=new List<Facet>();
        builder.AppendTown(facets,true);
        return new(facets.ToArray(),size,size,depth,true,forwardDepth:2){NativeContacts=true};
    }

    void MapFieldSurvey()
    {
        Box(0,32,0,1,6,23);
    }
}
