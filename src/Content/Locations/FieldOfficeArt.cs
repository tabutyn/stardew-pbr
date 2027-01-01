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

    internal static bool Native(Func<int,int,int> wall)=>wall(4,3)==34 &&
        wall(5,3)==35 && wall(1,5)==51 && wall(4,6)==64 && wall(4,7)==74 && wall(8,7)==78;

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

    internal static bool Tile(Design model,int x,int y,int tile)=>model switch
    {
        Design.MapFieldTable=>x is >=0 and <3 && y switch
        {
            0=>tile==117+x,1=>tile==63+x,2=>tile==73+x,_=>false
        },
        Design.MapFieldDesk=>(x,y,tile) is (0,0,57) or (0,1,67) or (1,1,116) or
            (0,2,77) or (1,2,78) or (2,1,69) or (2,2,79),
        Design.MapFieldCabinet=>x==0 && y is >=0 and <3 && tile==51+10*y,
        Design.MapFieldPot=>x==0 && y==0 && tile is 41 or 48,
        Design.MapFieldFoliage=>(x,y,tile) is (0,0,8) or (1,0,9) or (0,1,18) or (1,1,19),
        Design.MapFieldSurvey=>x is >=0 and <2 && y==0 && tile==34+x,
        Design.MapFieldCanvas=>x is >=0 and <Columns && y is >=0 and <4 && tile==x+y*Columns,
        Design.MapFieldPlaque=>x is >=0 and <2 && y is >=0 and <2 && tile is 22 or 23 or 26 or 27 or 32 or 33 or 36 or 37,
        _=>false
    };

    internal static bool Ink(Design model,int u,int v,int r,int g,int b)=>model switch
    {
        Design.MapFieldTable or Design.MapFieldCabinet or Design.MapFieldPot=>r>g && g>b,
        Design.MapFieldDesk=>u<151 && (r>g&&g>b || r==g && r>b || b>r && g>38 || r>120 && g>96),
        Design.MapFieldSurvey=>(u,v) is (>=64 and <96,>=48 and <57) &&
            (r>=50 || g>=50),
        Design.MapFieldFoliage=>g>r,
        Design.MapFieldCanvas=>
            !Matte(r,g,b) && v<64 &&
            !(v>=41 && (u is >=41 and <57 or >=64 and <96 or >=103 and <119)),
        Design.MapFieldPlaque=>r>g && g>b && v is >=41 and <57 && (u is >=41 and <57 or >=103 and <119),
        _=>true
    };
}

internal sealed partial class Builder
{
    void MapFieldTable()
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
        Box(0,8,0,26,0,13);
        Box(32,36,2,19,0,12);
        Box(1,36,0,20,9,14);
        Box(1,7,16,25,13,26);
        Box(7,36,22,25,15,21);
    }

    void MapFieldCabinet()
    {
        Box(1,15,2,34,0,12);
        Box(0,16,1,35,12,15);
    }

    void MapFieldPot()
    {
        Turn(8,8,7,7,12,(0,.68f),(3,.78f),(7,1),(9,1),(10,.88f));
    }

    void MapFieldFoliage()
    {
        Turn(14,12,11,7,10,(0,.21f),(8,.40f),(15,.90f),(20,1),(26,.65f));
        Turn(8,8,6,4,8,(5,.22f),(12,.86f),(21,.70f));
        Turn(25,10,6,4,8,(6,.20f),(15,1),(21,.65f));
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
        Roof(17,19,0,(11,1),(25,8),(42,48),(76,49),(80,54),
            (84,49),(118,48),(135,8),(149,1));
    }

    // The two wood plates are inset differently in their stamps. Their
    // rear sits on the canvas, with a raised lip and four corner pins.
    internal static Structure SurveyPlaque(byte[] ink)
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
            bool pin=a is 2 or 3 or 13 or 14 && b is 2 or 3 or 13 or 14;
            float face=pin?1.75f:edge?1.5f:1;
            return(size-y+face,size-y);
        },compact:true);
        var facets=new List<Facet>();
        builder.AppendTown(facets,true);
        return new(facets.ToArray(),size,size,depth,true,forwardDepth:2){NativeContacts=true};
    }

    void MapFieldSurvey()
    {
        Box(1,31,0,6,0,5);
    }
}
