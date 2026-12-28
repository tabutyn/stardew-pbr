using System.Numerics;

namespace StardewPBR;

internal static class TownDetails
{
    internal static bool Model(Design d)=>d is >=Design.TownPlanter and <=Design.TownParcelBin;
    internal static Design ReviewKey(Design d)=>d switch
    {
        Design.TownPanel or Design.TownLeft or Design.TownRight or Design.TownShort or Design.TownEnd=>Design.MapTownFence,
        Design.TownPost=>Design.TownRail,
        _=>d
    };
    internal static bool Return(Design d)=>d is Design.TownLeft or Design.TownRight or Design.TownPost;
    internal static int Rise(Design d,int h)=>Math.Min(h-2,d==Design.TownPost?19:26);
    internal static bool BridgeTile(int x,int y,int index)=>(uint)x<8 && (uint)y<2 &&
        index==972+x+(x>=3?2:0)+32*y;
    internal static bool MarketInk(int u,int v)
    {
        // Concrete flanks outside the two round columns stay at grade.
        int x=u%512,row=v-57*16;
        return row<7 || x>=16 && x<176 || row>=68 ||
            x<16 && x>=3 && x<13 || x>=179 && x<189;
    }
    internal static bool JoinBoard(int u,int v)=>v/16==60 && u/16 is 7 or 8 && v%16>=8;
}

internal sealed partial class Builder
{
    void TownPickets(int left=0,int right=16)
    {
        // Two eight-pixel slats share the rails. Leave the gaps open.
        for(int x=0;x<16;x+=8)
        {
            if(x+4<left || x+4>=right)continue;
            Roof(1,3,0,(x+1,26),(x+3,28),(x+5,28),(x+7,26));
        }
        Box(left,right,0,4,4,7);
        Box(left,right,0,4,18,21);
        if(left>0)Box(5,9,0,4,0,28);
        if(right<16)Box(8,12,0,4,0,28);
    }

    void StreetFurniture(Design d,int h)
    {
        switch(d)
        {
            case Design.TownPlanter:
                // The east end steps back one tile. Depth + height = 48.
                Box(0,48,4,35,0,11);
                Box(48,64,20,35,0,11);
                Box(0,48,3,5,0,13);Box(48,64,19,21,0,13);
                Box(0,64,33,35,0,13);
                Box(0,2,4,35,0,13);Box(46,48,4,20,0,13);Box(62,64,20,35,0,13);
                break;
            case Design.TownBench:
                Box(1,31,4,14,7,10);
                Box(1,31,12,14,10,17);
                foreach(int x in new[]{1,28})Box(x,x+3,3,14,0,18);
                break;
            case Design.TownSideBench:
                Box(4,15,2,22,9,12);Box(3,5,2,22,9,26);
                foreach(int y in new[]{2,18})Box(3,15,y,y+3,0,12);
                break;
            case Design.TownSewer:
                Box(1,31,0,31,0,1);break;
            case Design.TownGrave:
                Roof(1,6,0,(2,24),(5,26),(11,26),(14,24));break;
            case Design.TownGraveSide:
                Across(6,10,0,(0,20),(6,22),(10,20));break;
            case Design.TownKennel:
                Box(1,15,10,16,0,13);
                Box(1,3,0,10,0,13);Box(13,15,0,10,0,13);
                Box(0,16,0,16,13,16);break;
            case Design.TownTire:
                // A horizontal tire has an actual hole, including in shadow.
                for(int i=0;i<20;i++)
                {
                    Vector3 Rim(int j,float radius,float z)=>P(8+radius*MathF.Cos(j*MathF.PI/10),
                        6+.75f*radius*MathF.Sin(j*MathF.PI/10),z);
                    Vector3 a=Rim(i,8,0),b=Rim(i+1,8,0),c=Rim(i+1,3,0),e=Rim(i,3,0);
                    var up=Vector3.UnitZ*4;
                    Quad(a,b,b+up,a+up,a-e);Quad(c,e,e+up,c+up,e-a);
                    Quad(a+up,b+up,c+up,e+up,up);Quad(a,b,c,e,-up);
                }
                break;
            case Design.TownPickup: TownTruck(false);break;
            case Design.TownPot:
                Turn(8,6,7,5,12,(0,.65f),(8,1),(10,1));
                Turn(8,6,4,3,8,(10,.25f),(16,.8f),(21,.5f),(23,.9f));
                Turn(8,6,4,3,8,(21,.7f),(24,1),(26,.4f));break;
            case Design.TownBridge:
                // Two spans with separate feet. The middle of each arch
                // stays open below the fascia instead of sealing the river.
                Box(0,128,0,13,15,19);
                foreach(int x in new[]{0,64})
                {
                    Box(x,x+7,0,13,0,15);Box(x+57,x+64,0,13,0,15);
                    Box(x+7,x+15,0,13,8,15);Box(x+49,x+57,0,13,8,15);
                    Box(x+15,x+49,0,13,12,15);
                }
                break;
            case Design.TownStump:
                Turn(8,5,4,4,12,(0,1),(6,.65f),(21,.7f),(23,.6f));
                Box(0,16,3,8,1,4);break;
            case Design.TownBoiler:
                Box(49,79,3,17,0,26);
                Turn(64,10,15,10,16,(24,1),(28,1),(31,.81f));
                // Horizontal round flue from the shop to the boiler.
                for(int i=0;i<16;i++)
                {
                    Vector3 Tube(int j,float radius)=>P(0,8+radius*MathF.Cos(j*MathF.PI/8),
                        31+radius*MathF.Sin(j*MathF.PI/8));
                    var normal=Tube(i,1)-Tube(i,0);
                    var a=Tube(i,5);var b=Tube(i+1,5);
                    var end=Vector3.UnitX*52;
                    Quad(a,b,b+end,a+end,normal);
                    foreach(int x in new[]{0,16,32,48})
                    {
                        var offset=Vector3.UnitX*x;
                        var c=Tube(i,6)+offset;var e=Tube(i+1,6)+offset;
                        Quad(c,e,e+Vector3.UnitX*2,c+Vector3.UnitX*2,normal);
                        Quad(c,e,b+offset,a+offset,-Vector3.UnitX);
                        offset+=Vector3.UnitX*2;
                        Quad(c+Vector3.UnitX*2,e+Vector3.UnitX*2,b+offset,a+offset,Vector3.UnitX);
                    }
                }
                Box(50,54,4,12,24,34);
                break;
            case Design.TownParcel: Box(0,16,0,10,0,6);break;
            case Design.TownPair:
                Box(0,16,0,12,0,10);Box(0,16,0,12,10,20);break;
            case Design.TownParcelBin: Box(1,15,0,10,0,14);break;
            case Design.TownJoin:
                Box(2,30,1,4,5,20);
                foreach(int x in new[]{2,28})Box(x,x+2,2,4,0,7);break;
            case Design.TownBillboard:
                Box(0,48,1,5,15,59);Box(38,42,1,5,0,17);break;
            case Design.TownPebble:
                Turn(8,5,6,3,7,(0,1),(3,.8f),(5,.3f));break;
            case Design.TownBloom:
                foreach(int x in new[]{4,9,12})
                    Turn(x,4,3,3,6,(0,.25f),(4,.45f),(7,1),(9,.3f));break;
            case Design.TownTimber:
                // Open timber walls around native sand, no central fill.
                Box(0,64,0,3,0,10);Box(0,64,51,54,0,10);
                Box(0,5,3,51,0,10);Box(59,64,3,51,0,10);break;
            case Design.TownTimberPost: Turn(8,6,7,5,12,(0,1),(7,1),(8,.9f));break;
            case Design.TownTimberBox:
                Box(2,46,0,18,0,10);Box(6,42,1,17,10,15);break;
            case Design.TownRail:
                Box(4,12,0,4,0,25);
                Box(0,16,1,3,7,11);Box(0,16,1,3,16,20);break;
            case Design.TownPost:
                // The atlas shows the rails edge-on. Both rails continue
                // past each repeated post, with light between them.
                int rise=TownDetails.Rise(d,h);
                float length=h-rise;
                Box(6,10,0,14,4,7);Box(6,10,0,14,12,15);
                int count=Math.Max(1,(int)MathF.Round(length/16));
                for(int j=0;j<=count;j++)
                {
                    float center=14f*j/count,half=4*14/length;
                    Box(4,12,Math.Max(0,center-half),Math.Min(14,center+half),0,rise);
                }
                break;
            case Design.TownLeft: Box(5,9,0,14,0,TownDetails.Rise(d,h));break;
            case Design.TownRight:
                Box(8,12,0,14,0,TownDetails.Rise(d,h));
                Box(4,12,Math.Max(0,14-14f*8/Math.Max(1,h-26)),14,0,TownDetails.Rise(d,h));break;
            case Design.TownEnd: TownPickets(0,12);break;
            case Design.TownPanel: TownPickets();break;
            case Design.TownShort: TownPickets(5);break;
        }
    }

    // The mirror tips, cab, windscreen, flat hood, bed and four wheels
    // are measured separately in the 64-pixel-wide vehicle stamps.
    void TownTruck(bool delivery)
    {
        int rear=delivery?89:84;
        Box(8,56,5,rear,6,14);
        Box(7,57,6,23,12,20);
        Box(16,48,4,25,18,21);
        Across(9,55,14,(21,21),(29,30),(38,30),(44,24));
        Box(4,60,25,38,12,20);
        foreach(int x in new[]{1,54})
        {
            Box(x,x+9,21,25,20,25);
            Box(x+3,x+6,25,32,18,21);
        }
        if(delivery)
        {
            Box(7,57,32,89,15,39);
            Box(6,58,32,34,37,39);
        }
        else
        {
            Box(9,55,45,83,14,18);
            Box(8,11,45,84,15,28);Box(53,56,45,84,15,28);
            Box(10,54,81,84,15,28);
        }
        Box(10,54,1,6,5,10);
        foreach(float x in new[]{7f,57f})
        foreach(float y in new[]{21f,71f})
            Turn(x,y,5,6,12,(0,.54f),(2,.89f),(6,1),(10,.84f),(12,.47f));
    }
}
