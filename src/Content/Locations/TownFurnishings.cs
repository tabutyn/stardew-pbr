using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // All four bases share a 14-pixel work surface. In the drawing the
    // two rows below the handles are the kickboard and its shadow.
    void Cooktop(Design design)
    {
        bool oven=design==Design.RoomRange;
        Box(0,16,2,16,0,2);
        Box(0,16,1,16,2,12);
        if(design==Design.RoomDrawers)
        {
            foreach(int z in new[]{2,7})
            {
                Box(1,15,.5f,1,z,z+4);
                Box(5,11,0,.5f,z+2,z+3);
            }
        }
        else
        {
            Box(1,15,.5f,1,2,11);
            if(oven)
            {
                Box(3,13,0,.5f,3,7);
                Box(2,14,0,.5f,9,10);
            }
            else Box(11,12,0,.5f,4,8);
        }
        if(design==Design.RoomSink)
        {
            // Basin, rim, twin taps, gooseneck and the bottom course of
            // the wall cabinet printed above the sink on this drawing.
            Box(0,2,0,16,12,14);
            Box(14,16,0,16,12,14);
            Box(2,14,0,2,12,14);
            Box(2,14,9,16,12,14);
            Box(2,14,2,9,12,12.25f);
            foreach(int x in new[]{4,10})Box(x,x+2,10,12,14,16);
            Box(7,9,10,11,14,18);
            Box(7,9,7,10,17,18);
            Box(7,9,7,8,16,17);
            Box(0,16,10,16,21,32);
            Box(0,16,9,16,20,21);
            foreach(int x in new[]{0,8})Box(x,x+8,9,10,21,36);
            foreach(int x in new[]{5,10})Box(x,x+1,8,9,26,30);
            Box(0,16,9,12,32,36);
            return;
        }
        Box(0,16,0,16,12,14);
        if(oven)
        {
            // Paired iron grates and the raised back row of knobs.
            foreach(int x in new[]{4,12})
            foreach(int d in new[]{4,9})
            {
                Turn(x,d,2.6f,2.2f,12,(14,.92f),(14.5f,1),(14.5f,.54f),(14.25f,.54f));
                Box(x-3,x+3,d-.5f,d+.5f,14.5f,15);
            }
            Box(0,16,12,14,14,16);
            foreach(int x in new[]{3,6,9,12})Box(x,x+1,11,12,14,15);
        }
        if(design==Design.RoomDrawers)
        {
            Box(2,14,3,10,14,15);
            Box(2,14,9,10,15,16);
            foreach(int x in new[]{2,13})Box(x,x+1,3,9,15,16);
            foreach(int x in new[]{6,8,10})Turn(x,7,1,1,8,(15,.7f),(16,1),(17,.64f));
        }
    }

    void EnamelFridge()
    {
        Box(1,15,2,16,0,1);
        Box(0,16,2,16,1,28);
        Box(0,16,1,2,1,13);
        Box(0,16,1,2,14,28);
        foreach(int z in new[]{9,17})Box(13,14,0,1,z,z+4);
        // The neck stands in front of a smaller, recessed upper shelf.
        Turn(6,5,1.6f,1.6f,10,(28,.9f),(29,1),(32,1),(33,.5f),(35,.5f));
        Box(0,15,14,16,28,32);
        Box(0,15,9,14,28,31);
        Box(0,15,9,12,31,36);
        Box(1,14,8,9,30,34);
    }

    void DishRack()
    {
        // The china rack has clear margins on all four sides. Its two
        // shelves are open in front, with a thin liner behind the dishes.
        Box(4,28,7,8,0,20);
        foreach(int x in new[]{4,26})Box(x,x+2,3,7,0,20);
        foreach(int z in new[]{0,10})Box(6,26,3,7,z,z+1);
        Box(4,28,3,7,18,20);
        foreach(var (x,z) in new[]{(11,1),(21,11)})
        {
            for(int i=0;i<3;i++)
                Turn(x,5,4,2,12,(z+2*i, .76f),(z+2*i+1.8f,1));
        }
        foreach(int x in new[]{8,12})Turn(x,5,1.65f,1.65f,8,(11,.9f),(15,1),(16,.65f));
        foreach(int x in new[]{18,22,25})
            Turn(x,5,1.35f,1.35f,8,(1,.8f),(4,1),(6,.55f),(7,.55f));
    }

    void CounterTins()
    {
        foreach(var (x,d,h) in new[]{(5,8,5),(10,4,6)})
        {
            Turn(x,d,3.5f,3.1f,12,(0,.78f),(1,1),(h,1),(h+.75f,.87f),(h+.75f,.5f),(h,.5f));
        }
    }

    void SupperPlate()
    {
        Turn(8,7,6.4f,5,16,(0,.62f),(1,1),(1.5f,1),(1.5f,.79f),(1,.65f));
        Turn(8,7,4.2f,2.8f,12,(1,.9f),(1.75f,1),(2.5f,.8f));
    }

    void CoffeeCup()
    {
        Turn(8,6,2.4f,2.25f,10,(0,.82f),(3.75f,1),(3.75f,.72f),(3,.72f));
        Box(10,11,5,6,1,3);
    }

    void WasteBin()
    {
        // The mouth is open. The rolled lip and the squared rear hinge
        // extend past the tapered body in this two-row metal drawing.
        Turn(8,7,7,6.5f,12,(0,.7f),(2,.8f),(11,.93f),(11,1),
            (12,1),(12,.76f),(5,.66f));
        Box(4,12,12,14,10,12);
    }

    void Tuner()
    {
        Box(2,14,2,7,0,8);
        Box(3,8,1,2,2,6);
        Box(9,13,1,2,4,6);
        foreach(int x in new[]{10,12})Box(x,x+1,1,2,2,3);
        foreach(int x in new[]{5,13})DisplayRod(P(9,4,8),P(x,4,12),.55f,.32f,6);
    }

    void TableLamp()
    {
        Turn(8,5,3,3,12,(0,1),(1,1),(2,.55f),(5,.4f));
        Turn(8,5,5,4,12,(4,1),(5,1),(9,.44f),(9,.3f),(10,.3f));
    }

    void SaplingPot()
    {
        Turn(8,5,5,4,12,(0,.63f),(4,.9f),(4,1),(5,1),(5,.77f),(4.5f,.77f));
        DisplayRod(P(8,5,4.5f),P(8,5,9),.52f,.42f);
        foreach(int x in new[]{4,12})
        {
            var start=P(8,5,8);
            var bend=P((x+8)/2,x==4?4:5,9.5f);
            DisplayRod(start,bend,.35f,1.15f);
            DisplayRod(bend,P(x,5,9.5f),1.15f,.35f);
        }
    }

    void Nightstand()
    {
        foreach(int x in new[]{1,13})
        foreach(int d in new[]{1,9})Box(x,x+2,d,d+2,0,5);
        Box(0,16,1,12,5,11);
        Box(1,15,.5f,1,6,10);
        Box(7,9,0,.5f,7,9);
        Box(0,16,0,11,11,12);
    }
}

// Keep decals on the cabinet doors. Other planes draw their
// material from clean patches in the same source drawing.
internal static class RoomFinish
{
    internal static uint Sample(Cutout art,Design design,Vector3 point,Vector3 normal)
    {
        point-=normal*.01f;
        int x=(int)point.X,d=(int)-point.Y,z=(int)point.Z;
        bool front=normal.Y>.95f,top=normal.Z>.95f;
        uint Ink(int i,int j)=>art.Pixel(art.X-art.Width/2+i,art.Y-art.Height+j);
        switch(design)
        {
            case Design.RoomDishRack:
                if(front && d<7)return 0;
                if(top && z>=19)return Ink(Math.Clamp(x,5,26),5+((d-3)/2));
                if(x is <6 or >=26 || z is 0 or 10 or >=18)return Ink(d>5?5:6,7);
                if(d>=7)return Ink(7,9);
                if(z>10 && x>16 || z<=10 && x<15)
                    return Ink(9,21+(z&1));
                return 0;
            case Design.RoomFridge:
                if(z>=28 && d<8 && x is >=4 and <=7)return Ink(x,Math.Clamp(42-z,9,13));
                if(front && (d<2 || z>=28))return 0;
                if(z>=28)return Ink(d>13?2:4,4);
                if(top && z>=27)return d<3?Ink(3,15):d>11?Ink(12,13):Ink(9,15);
                if(d<3 && z==13 || z<1)return Ink(9,30);
                return Ink(d<3?1:d<5?3:d>=14?10:7,20);
            case Design.RoomSink:
                if(z>=20)
                {
                    if(front && d<=9)return 0;
                    return Ink(d>13?1:3,7);
                }
                if(z>=14 && x is >1 and <14)return Ink(top?4:6,23);
                if(top && x is >1 and <14 && d>=10)return Ink(1,23);
                if(z>12 && !front && !top && x is >1 and <14)return Ink(8,22);
                goto case Design.RoomCupboard;
            case Design.RoomCupboard:
            case Design.RoomDrawers:
                if(front || top && d<12 || z>14)return 0;
                if(top && z>=13 && design!=Design.RoomSink)return Ink(x%6==0?6:3,d==12 && design==Design.RoomCupboard?11:6);
                return Ink(4,art.Height-(z>=11?13:9));
            case Design.RoomNightstand:
                if(front || top)return 0;
                return Ink(d<2?0:4,z>=10?18:22);
            case Design.RoomRange:
                if(front || top && d<=12)return 0;
                return Ink(d>13?3:2,20);
            case Design.RoomWasteBin:
                if(z>=11)return top?Ink(8,22):Ink(1,22);
                if(top || (x-8)*(x-8)+(d-7)*(d-7)<25 && z>=5)return Ink(8,17);
                return Ink(z<2?3:5,24);
            case Design.RoomRadio:
                if(z>=8)return Ink(8,2);
                return front?0:Ink(4,top?5:11);
            case Design.RoomSprout:
                if(z>4)return Ink(8,3);
                return Ink(7,top?6:z>3?8:10);
            case Design.RoomLamp:
                if(z>=4)return Ink(7,z>8?3:5);
                return Ink(7,11);
            default:
                return 0;
        }
    }
}
