using System.Numerics;

namespace StardewPBR;

internal static class TownUpgradeArt
{
    internal static bool Sheet(string name)=>name.Replace((char)92,'/')
        .EndsWith("_town",StringComparison.OrdinalIgnoreCase);

    internal static bool Model(Design design)=>design is Design.MapPamHouse or Design.MapPamPlanter or Design.MapPamChair or
        Design.MapRuinedMarket or Design.MapMarketBin or Design.MapMarketClosedSign or Design.MapMarketVan or
        Design.MapDogHouse or Design.MapDogPen or Design.MapDogBowl;

    internal static bool ClosedShell(Design design)=>design is Design.MapPamHouse or Design.MapRuinedMarket or
        Design.MapDogHouse or Design.MapDogPen or Design.MapMarketVan;

    internal static bool Tile(Design design,int x,int y,int index)
    {
        if(x<0 || y<0)return false;
        return design switch
        {
            Design.MapPamHouse=>x<8 && y<9 && index==1336+x+y*32,
            Design.MapPamPlanter=>x==0 && (y==0 && index==1142 || y==1 && index==1174),
            Design.MapPamChair=>x==0 && (y==0 && index==1141 || y==1 && index==1173),
            Design.MapRuinedMarket=>MarketTile(x,y,index),
            Design.MapMarketBin=>x==0 && (y==0 && index==1938 || y==1 && index==1970),
            Design.MapMarketClosedSign=>x<2 && y==0 && index==1979+x,
            Design.MapMarketVan=>x<4 && y<8 && index==1740+x+32*y,
            Design.MapDogHouse=>x<3 && y<3 && index==2004+x+y*32,
            Design.MapDogPen=>PenTile(x,y,index),
            Design.MapDogBowl=>x==0 && y==0 && index is 2007 or 2009,
            _=>false
        };
    }

    static bool MarketTile(int x,int y,int index)
    {
        if(x>=12 || y>=10)return false;
        return y switch
        {
            7 when x is 5 or 6=>index==1995+x || index==1684+x+32*y,
            8 when x is 0 or 11=>index==1920+x,
            8 when x is 5 or 6=>index==2027+x || index==1684+x+32*y,
            9=>x==0 && index==1952 || x==11 && index==1983,
            _=>index==1684+x+32*y
        };
    }

    static bool PenTile(int x,int y,int index)
    {
        if(x>=5)return false;
        int end=x==0?0:x==4?2:1;
        return y switch
        {
            0=>index==800+end,
            1=>index==832+end,
            2 or 3=>x is 0 or 4 && index==864+end,
            4=>index==896+end,
            5=>index==928+end,
            _=>false
        };
    }

    internal static Vector2 OrbitPaint(Proxy p,Vector3 point,Vector3 normal,float level,Vector2 uv)
    {
        float x=point.X-p.Art.X,z=point.Z-level,d=p.Front+level-point.Y;
        Vector2 At(float u,float v)=>new(p.Art.X+u,p.Art.Y+v);
        return p.Art.Design switch
        {
            Design.MapPamHouse when normal.Y<-.10f && z>=43=>
                At(x<60?32+MathF.Abs(x+d)%14:80+MathF.Abs(x-d)%14,34+MathF.Abs(z-d)%19),
            Design.MapPamHouse when normal.Y<.15f && z<45=>
                At(33+MathF.Abs(x+d)%4,z<5?139:100+MathF.Abs(43-z)%14),
            Design.MapMarketVan when normal.Y<.22f && normal.Z<.55f && d>33 && z>17=>
                At(16+MathF.Abs(x+d)%28,z>35?18:27+MathF.Abs(z)%17),
            Design.MapRuinedMarket when normal.Z>.88f && z is >=50 and <=58=>
                At(50+MathF.Abs(x)%24,42+MathF.Abs(d)%16),
            Design.MapDogHouse when normal.Y<-.10f && z>18=>
                At(5+MathF.Abs(x+d)%9,10+MathF.Abs(d)%18),
            _=>uv
        };
    }
}

internal sealed partial class Builder
{
    void MapPamHouse()
    {
        // On the native 128 by 144 stamp the ridge starts at row 11,
        // the two eaves run 48 pixels back, and the siding ends at 142.
        Gable(1,49,0,2,3,51,2,(0,29),(53,82),(73,82),(128,28));
        // The painted mouth is 14 pixels across at x99–112 with a
        // recessed dark interior. The stone shaft seats into the slope.
        Turn(106,41,7,5,16,(43,.78f),(68,.82f),(69,1),(73,1),
            (73,.62f),(69,.60f),(68,0));
        Box(46,64,0,2,0,2.5f);
    }

    void MapPamPlanter()
    {
        Box(1,15,2,11,0,12);
        Turn(8,7,6,4,12,(11,.55f),(15,.92f),(19,1),(24,.72f),(27,.15f));
    }

    void MapPamChair()
    {
        foreach(float x in new[]{2f,12f})
        foreach(float d in new[]{2f,10f})
            Box(x,x+2,d,d+2,0,10);
        Box(1,15,1,12,9,12);
        Box(2,14,10,13,10,23);
    }

    void MapRuinedMarket()
    {
        Box(10,80,17,75,0,6);
        Box(112,182,17,75,0,6);
        Box(80,112,28,75,0,6);
        Box(14,80,17,75,6,53);
        Box(112,178,17,75,6,53);
        Box(80,112,28,75,6,53);
        Box(80,112,17,28,32,53);
        Box(2,190,5,79,53,56);
        Box(2,15,0,18,0,54);
        Box(177,190,0,18,0,54);
        Eaves(2,12,3,(2,59),(20,61),(35,57),(45,61),(142,61),
            (153,54),(164,61),(188,61));
        Eaves(73,79,4,(2,60),(23,60),(32,54),(42,61),(77,61),
            (83,57),(97,61),(132,61),(138,56),(157,61),(190,61));
        Box(2,8,12,73,56,61);
        Box(183,190,12,73,56,61);
        // Broken coping and the vent rise only a few pixels over the deck.
        Roof(41,53,56,(17,59),(34,63),(45,63),(49,58));
        Turn(83,45,11,9,9,(56,.84f),(60,1),(64,.74f));
        Turn(100,51,4,5,9,(56,1),(60,.63f));
    }

    void MapMarketVan()=>TownTruck(true);

    void MapMarketBin()
    {
        Box(0,16,3,12,0,16);
        Box(0,16,2,13,15,19);
    }

    internal static Structure FitDogShelter(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        bool kennel=design==Design.MapDogHouse;
        int w=kennel?48:80,h=kennel?48:96;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        if(kennel)builder.FitKennel(Ink,pixel);
        else builder.FitDogPen(Ink);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var mesh=new Structure(faces.ToArray(),w,h,kennel?30:72,true,separateShadowParts:true);
        mesh.UsePaintedContacts();
        return mesh;
    }

    void FitDogPen(Func<int,int,bool> ink)
    {
        const int w=80,h=96;
        // The native posts are eight pixels apart. The side caps run from
        // the rear picket tops to the front tops and wrap the two corners.
        bool Side(int x,int y)=>(x is >=5 and <=9 or >=71 and <76) && y<66;
        AppendPaintedVolume(w,h,(x,y)=>Side(x,y) && ink(x,y),(x,y,_)=>
        {
            float crown=30.25f-(x is 5 or 8 or 72 or 75?.65f:0);
            return (Math.Min(h-y,crown),Math.Min(h-y,crown-2.5f));
        },compact:true);
        // The two side courses are edge-on in the game. Turn the same
        // eight-pixel picket pitch through 90 degrees between the corners.
        // Keep the lower supports under the narrow strip already painted.
        foreach(var (left,right) in new[]{(5.9f,8.4f),(72.2f,75.2f)})
        {
            Box(left,right,1.4f,64.5f,5.8f,8.1f);
            Box(left,right,1.4f,64.5f,20.3f,22.6f);
            for(float center=4.5f;center<63;center+=8)
            {
                float start=center-3.1f,end=center+3.1f;
                Box(left,right,start,end,0,26.7f);
                var a=P(left,start,26.7f);
                var b=P(right,start,26.7f);
                var c=P(right,end,26.7f);
                var d=P(left,end,26.7f);
                var crestLeft=P(left,center,28.5f);
                var crestRight=P(right,center,28.5f);
                Quad(a,b,crestRight,crestLeft,Vector3.UnitZ);
                Quad(crestLeft,crestRight,c,d,Vector3.UnitZ);
                Tri(a,crestLeft,d,-Vector3.UnitX);
                Tri(b,c,crestRight,Vector3.UnitX);
            }
        }
        // Both courses have transverse rails at the painted crosspieces.
        // The slot between each pair of boards stays clear between rails.
        for(int course=0;course<2;course++)
        {
            int row=course*64;
            float depth=course==0?64.4f:.65f;
            AppendPaintedVolume(w,h,(x,y)=>y>=row && y<row+32 && ink(x,y),(x,y,_)=>
            {
                int v=y-row;
                bool rail=v is >=5 and <=10 or >=23 and <=27;
                float front=Math.Max(0,h-y-depth+(rail?.55f:0));
                return(front,Math.Max(0,front-(rail?2.2f:1.6f)));
            },compact:true);
        }
    }

    void FitKennel(Func<int,int,bool> ink,Func<int,int,uint> pixel)
    {
        const int size=48;
        bool Ball(int x,int y)=>x>=41 && y is >=36 and <=42;
        bool Vent(int x,int y)
        {
            if(x is <33 or >38 || y is <2 or >16 || !ink(x,y))return false;
            uint c=pixel(x,y);
            return (c&255)>(c>>8&255)+4;
        }
        float Slopes(int x)=>MathF.Max(16,31-MathF.Max(20-x,x-26)*.77f);
        bool Roof(int x,int y)
        {
            if(x is <4 or >41 || y>=32 || !ink(x,y) || Vent(x,y))return false;
            if(y<17)return true;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return g>r && g>b || r<20 && g<24 && b<27 && y<30 ||
                b>160 && b>g+10 && g>r+10 || (c&0xffffff)==0xfbfbf9;
        }
        AppendPaintedVolume(size,size,Roof,(x,y,_)=>
        {
            float top=MathF.Min(size-y,Slopes(x));
            return (top,top-1.85f);
        },compact:true);
        AppendPaintedVolume(size,size,Vent,(x,y,_)=>
        {
            float top=Math.Max(0,size-y-14.5f);
            return(top,Math.Max(0,top-2.6f));
        },compact:true);
        AppendPaintedVolume(size,size,(x,y)=>ink(x,y) && Ball(x,y),(x,y,_)=>
        {
            float a=(x-44.5f)/3.75f,b=(y-39.5f)/4;
            float top=.45f+MathF.Sqrt(Math.Max(0,1-a*a-b*b))*3.2f;
            return(top,Math.Max(0,top-2.1f));
        },compact:true);
        // The dark timber under the scalloped hanging trim is the back
        // of the chamber. Lead the floor out to the front toe instead of
        // putting a solid wall across the kennel opening.
        AppendPaintedVolume(size,size,(x,y)=>ink(x,y) && !Ball(x,y) && !Vent(x,y) && !Roof(x,y),
            (x,y,_)=>
        {
            bool chamber=x is >=10 and <=35 && y is >=31 and <=45;
            float depth=chamber?Math.Min(12.3f,Math.Max(.55f,(45-y)*.91f)):.75f;
            float top=Math.Max(0,size-y-depth);
            return(top,Math.Max(0,top-(chamber?3.55f:1.65f)));
        },compact:true);
    }

    void MapDogHouse()
    {
        Box(2,10,2,28,0,20);
        Box(38,46,2,28,0,20);
        Box(10,38,25,28,0,27);
        Eaves(0,30,2,(0,18),(16,33),(27,33),(48,18));
    }

    void MapDogPen()
    {
        foreach(float x in new[]{0f,76f})
        {
            Box(x,x+3,0,72,10,12);
            Box(x,x+3,0,72,21,23);
            for(int d=0;d<=69;d+=7)Box(x,x+3,d,Math.Min(d+3,72),0,27);
        }
        foreach(float d in new[]{0f,69f})
        {
            Box(0,80,d,d+3,10,12);
            Box(0,80,d,d+3,21,23);
            for(int x=1;x<80;x+=6)Box(x,Math.Min(x+3,80),d,d+3,0,27);
        }
    }

    void MapDogBowl()
    {
        Turn(8,5,7,4.5f,14,(0,.78f),(1,1),(4,.83f),(4,.67f),(2,.62f));
    }
}
