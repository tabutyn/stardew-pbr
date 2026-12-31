using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const int DisplaySize=48;

    internal static Structure TownSeasonalDisplay(Structure spring,Func<int,int,uint> pixel)
    {
        var display=new Builder();
        bool Ink(int x,int y)=>(pixel(x,y)>>24)>=128;
        // Tile 951 uses a different drawing in each seasonal sheet.
        // Match two opaque landmarks in the loaded art before choosing
        // a shape. A replaced texture need not follow the game calendar.
        switch(pixel(22,0),pixel(29,15),pixel(12,17),pixel(6,0))
        {
            case (0xff027dff,0xff3d4f00,_,_):
                display.TownWinterTree(Ink);
                break;
            case (_,0xff41bded,0xff63f3fa,_):
                display.TownHarvestDisplay();
                break;
            case (0xff213d8e,_,_,0xff263a25):
                display.TownPalms(pixel);
                break;
            default:
                display.TownSpringPots();
                display.TownSpringGrowth(pixel);
                break;
        }
        var faces=new List<Facet>();
        display.AppendTown(faces,true);
        if(faces.Count==0)return spring;
        float Depth(Facet f)=>-Math.Min(f.A.Y,Math.Min(f.B.Y,f.C.Y));
        return new(faces.ToArray(),DisplaySize,DisplaySize,
            Math.Max(1,(int)MathF.Ceiling(faces.Max(Depth))),true,separateShadowParts:true);
    }

    void TownSpringPots()
    {
        // Separate vessels at the three native toes. The rims overlap in
        // the game projection but have distinct heights and foundations.
        TurnRings(14.3f,6.53f,13.12f,6.24f,24,true,
            (0,.9f),(2.25f,.91f),(10.6f,.96f),(12.4f,1),
            (13.15f,.98f),(13.15f,.79f),(10.85f,.74f));
        TurnRings(34.8f,15.65f,8.2f,4.75f,20,true,
            (0,.67f),(2.2f,.78f),(6.55f,1),(7.5f,.98f),(7.5f,.79f),(5.7f,.71f));
        TurnRings(36.6f,5.08f,9.04f,4.74f,24,true,
            (0,.86f),(2.1f,.91f),(6.7f,1),(7.45f,.96f),(7.45f,.76f),(5.6f,.69f));
    }

    void TownSpringGrowth(Func<int,int,uint> pixel)
    {
        bool Plant(int x,int y)
        {
            uint c=pixel(x,y);
            if(c>>24<128)return false;
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            // The warm clay faces stay on the three vessels. Purple,
            // yellow and blue flowers are present alongside green leaves.
            return x is >=10 and <=16 && y is >=15 and <=21 ||
                x is >=32 and <=39 && y is >=15 and <=19 ||
                !(r>g+22 && r>b+12) || r>175 && g>150;
        }
        AppendGrowth(DisplaySize,DisplaySize,(x,y)=>x<27 && y<34 && Plant(x,y),14.15f,30,10.85f);
        AppendGrowth(DisplaySize,DisplaySize,(x,y)=>x>=27 && y<32 && Plant(x,y),34.8f,27,5.7f);
        AppendGrowth(DisplaySize,DisplaySize,(x,y)=>x>=25 && y>=32 && y<44 && Plant(x,y),36.45f,37,5.6f);
    }

    void TownPalms(Func<int,int,uint> pixel)
    {
        PalmPlanter(.05f,15.95f,1.1f,7.9f,6.25f);
        PalmPlanter(17.75f,29.9f,2.25f,8.2f,4.7f);
        PalmPlanter(32.05f,47.95f,1.1f,7.9f,6.25f);
        Palm(0,16,5,12,8.35f,36,5.2f);
        Palm(16,32,20,28,24,39,3.65f);
        Palm(32,48,36,43,39.7f,36,5.2f);

        void Palm(int left,int right,int barkLeft,int barkRight,float root,int toe,float soil)
        {
            bool Bark(int x,int y)
            {
                if(x<barkLeft || x>=barkRight || y>toe)return false;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                return (c>>24)>=128 && r>g+15 && r>b+14 && r>75;
            }
            (int Left,int Right)[] bars=new (int,int)[toe+1];
            for(int y=0;y<=toe;y++)
            {
                int l=barkLeft,r=barkRight;
                while(l<r && !Bark(l,y))l++;
                while(r>l && !Bark(r-1,y))r--;
                bars[y]=r>l?(l,r):(barkLeft,barkRight);
            }
            AppendPaintedVolume(DisplaySize,DisplaySize,Bark,(x,y,_)=>
            {
                var (l,r)=bars[Math.Min(y,toe)];
                float radius=(r-l)*.5f;
                float offset=(x-(l+r)*.5f)/radius;
                float round=MathF.Sqrt(Math.Max(0,1-offset*offset));
                float z=Math.Clamp(soil+(toe-y)*.92f,0,DisplaySize-y);
                return (Math.Min(DisplaySize-y,z+.88f*radius*round),Math.Max(0,z-.71f*radius*round));
            });
            bool CrownAndFruit(int x,int y)
            {
                if(x<left || x>=right || y>=toe || Bark(x,y))return false;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255);
                return (c>>24)>=128 && (y<33 || g>r+7);
            }
            // Fronds branch from the trunk near its top, not from the
            // planter soil. Put the painted fruit in front of that same axis.
            AppendPaintedVolume(DisplaySize,DisplaySize,CrownAndFruit,(x,y,neighbors)=>
            {
                float axis=soil+(toe-y)*.92f;
                float spread=Math.Min(1,MathF.Abs(x-root)/8f);
                float bulge=Math.Max(0,neighbors-1)*.32f;
                float z=y<14?axis-3.1f*spread+bulge:axis+1.9f+bulge;
                z=Math.Clamp(z,0,DisplaySize-y);
                return (z,Math.Max(0,z-(y<14?.66f:1.7f)-bulge));
            });
        }
    }

    void PalmPlanter(float left,float right,float front,float back,float lip)
    {
        OpenTray(TrayRing(left+1.4f,right-1.4f,front+1.25f,back-.65f,.68f,0),
            TrayRing(left,right,front,back,1.05f,lip),
            TrayRing(left+1.35f,right-1.35f,front+1.1f,back-1.15f,.6f,lip),
            TrayRing(left+2.25f,right-2.25f,front+1.45f,back-1.4f,.6f,lip-1.1f),
            TrayRing(left,right,front+.45f,back-.4f,.68f,2.45f));
    }

    void TownHarvestDisplay()
    {
        // The first bale ends behind the second one. They must not share
        // a foundation with either rounded pumpkin at the two corners.
        Roof(17.3f,29.25f,0,(5,7.4f),(5.85f,8.55f),(36.25f,8.55f),(37,7.4f));
        Roof(2.05f,14.05f,0,(16,7.65f),(16.85f,8.8f),(47.1f,8.8f),(47.95f,7.65f));
        HarvestPumpkin(8.05f,4.82f,8.03f,4.8f,10.9f,2.4f);
        HarvestPumpkin(42.05f,23.7f,5.85f,3.5f,7.35f,2.3f);
    }

    void HarvestPumpkin(float cx,float cd,float rx,float rd,float height,float stem)
    {
        var layers=new (float Height,float Radius)[]{(0,.76f),(.12f,.78f),(.34f,.985f),
            (.56f,1),(.77f,.92f),(.94f,.61f),(1,.3f)};
        const int sides=40;
        Vector3 Point(int i,int j)
        {
            var (z,r)=layers[j];
            float angle=i*MathF.Tau/sides;
            if(i%4 is 1 or 2)r*=.942f;
            return P(cx+r*rx*MathF.Cos(angle),cd+r*rd*MathF.Sin(angle),z*height);
        }
        int top=layers.Length-1;
        for(int i=0;i<sides;i++)
        {
            for(int j=0;j<top;j++)
            {
                var a=Point(i,j);var b=Point(i+1,j);
                Quad(a,b,Point(i+1,j+1),Point(i,j+1),(a+b)*.5f-P(cx,cd,a.Z));
            }
            Tri(P(cx,cd,0),Point(i,0),Point(i+1,0),-Vector3.UnitZ);
            Tri(P(cx,cd,height),Point(i,top),Point(i+1,top),Vector3.UnitZ);
        }
        TownRod(P(cx,cd,height-.4f),P(cx-.45f,cd+.15f,height+stem),1.07f,.63f);
    }

    void TownWinterTree(Func<int,int,bool> ink)
    {
        // The lowest native pair is directly above the root. Rounded
        // stepped boughs expand in depth behind the visible needles.
        Turn(22.85f,2.8f,1.15f,1.15f,16,(0,1),(10,.88f),(19,.55f));
        AppendPaintedVolume(DisplaySize,DisplaySize,ink,(x,y,neighbors)=>
        {
            float rise=DisplaySize-y;
            float u=(x-23.5f)/24f;
            float round=MathF.Sqrt(Math.Max(0,1-u*u));
            float tiers=.5f-.5f*MathF.Cos(y*MathF.Tau/13.5f);
            float tip=Math.Clamp(rise*.33f,0,1);
            float mid=rise*.68f+(tiers-.5f)*2*tip;
            float thick=(8.5f+11*round+2.5f*tiers)*tip*(.72f+.07f*neighbors);
            return (Math.Min(rise,mid+thick*.55f),Math.Max(0,mid-thick*.63f));
        });
    }
}
