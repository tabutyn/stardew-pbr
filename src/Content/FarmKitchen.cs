using System.Numerics;

namespace StardewPBR;

// The farmhouse upgrade moves the same L-shaped assembly. Look for
// its actual atlas cells, including upper doors on Front and lower
// cupboards on Buildings. Coordinates are relative to the first door.
internal static class FarmKitchen
{
    internal static bool Model(Design d)=>d is Design.KitchenSide or Design.KitchenBack or Design.KitchenHutch;
    internal static int Tile(int x,int y)=>x==0
        ?y switch {0=>191,1=>203,2 or 4=>215,3=>228,5=>227,6=>239,_=>-1}
        :x>=1 && x<=5 && y>=0 && y<3?144+x+12*y:-1;
    // Cabinet and side runs can be separated by a doorway. Each has
    // its own complete source signature and can move independently.
    internal static bool Cabinets(Func<int,int,bool,int> index)=>
        Enumerable.Range(0,5).All(x=>index(x,2,false)==Tile(x+1,2) && index(x,0,true)==Tile(x+1,0));
    internal static int SideLength(Func<int,int> index,int rows)
    {
        if(rows<7 || index(0)!=191 || index(1)!=203)return 0;
        int i=2;
        while(i<rows && index(i)==215)i++;
        if(i<3 || i>=rows || index(i++)!=228)return 0;
        int start=i;
        while(i<rows && index(i)==215)i++;
        return i>start && i+1<rows && index(i)==227 && index(i+1)==239?i+2:0;
    }
    // The side cabinet reaches the same rear face as the other
    // upper cabinets. A renovation fragment can omit that face.
    internal const int CabinetRise=29;
    internal static int Depth(int height)=>Math.Max(112,height)-CabinetRise;

    // The native projection already contains the correct facade. On
    // turning the camera, reserve the inset panels, notes and pulls for
    // the doors. Sample side material from clean boards and enamel in
    // this assembly's own capture, even when other props obscure it.
    internal static uint Paint(Cutout art,Design design,Vector3 p,Vector3 n)
    {
        p-=n*.01f;
        int x=(int)MathF.Floor(p.X),z=(int)MathF.Floor(p.Z),d=(int)MathF.Floor(-p.Y);
        int u=(int)MathF.Floor(n.X==0?p.X:-p.Y);
        uint Ink(int i,int j)=>art.Pixel(art.X-art.Width/2+i,art.Y-art.Height+j);
        if(design==Design.KitchenHutch)
        {
            if(n.Y>.9f && d<=11)return 0;
            if(n.Z>.9f && z>=28)return Ink(x,Math.Clamp((16-d)*5/8,0,4));
            if(n.X!=0 && x is 0 or 15)return Ink(u<11?1:14,2+(z&1));
            if(d>=14 && z>=14)return Ink(1,7);
            if(z is >=22 and <28 && x is >=2 and <10)return Ink(Math.Clamp(x,3,8),10);
            if(z>=15)return Ink(1,6+((z+1)&7));
            return n.Z>.9f?0:Ink(4+(u&3),38+(z&3));
        }
        if(design==Design.KitchenSide)
        {
            int cup=art.Height/2-14;
            if(d>=cup && d<cup+4 && x is >=8 and <14 && z>=13)
            {
                int row=art.Height/2;
                if(x==13)return Ink(13,row-2);
                return Ink(10,row+(n.Z>.85f && p.Z>16.5f?-5:z>=16?-3:0));
            }
            if(n.Y>.9f || n.Z>.9f && (x>=6 || z<24))return 0;
            if(n.Z>.9f)return Ink(1+Math.Clamp(x,0,3),32+(d&15));
            if(z>=15 && x<=7 && d<art.Height-51)
            {
                int door=(d-6)%12;
                return x>=7?Ink(9,13):door is 0 or 10 || z is 16 or 27
                    ?Ink(6,6):Ink(8+Math.Clamp(door,0,5),Math.Clamp(29-z+6,8,20));
            }
            return Ink(9+(u&3),32+((14-z)&15));
        }

        bool compact=design==Design.RoomCompactKitchen;
        int fridge=compact?32:64;
        if(x>=fridge)
        {
            // The bottle overlaps the shelf in the drawing, but stands
            // on the enamel top in front of it.
            if(z>=29 && x-fridge is >=4 and <=7 && d<8)
                return Ink(x,Math.Clamp(42-z,8,14));
            if(z>=29)
                return n.Y>.9f?0:Ink(fridge+1+(u&7),2+(d&1));
            if(n.Y>.9f && d<=1)return 0;
            if(n.Z>.9f && z>=28)return Ink(fridge+3,Math.Clamp(17-d/4,14,17));
            // Two enamel doors share a gasket but the notes never wrap.
            if(z<=1 || z==16 && d<2)return Ink(fridge+6,31);
            // The short run has magnets on columns 5, 7 and 9.
            return Ink(fridge+(d<2?1:d<4?2:d<16?(compact?3:5):13),20+((28-z)&1));
        }
        if(compact)
        {
            if(x<16)
            {
                if(p.Z>12.01f || n.Y>.9f || n.Z>.9f)return 0;
                return Ink(x<8?1:14,z<=4?40:35);
            }
            if(p.Z>32.01f || n.Y>.9f)return 0;
            if(z>=17)
            {
                if(n.Z>.9f)return Ink(26+(x%3),d>11?7:8);
                return Ink(17,z>=27?8:16);
            }
            if(n.Z>.9f || z>=12 && d<12)return 0;
            return Ink(17,40+z%3);
        }
        if(z>=17 && (x<16 || x>=48 && x<64) && d>=8)
        {
            int offset=x<16?0:48;
            if(n.Z>.9f && z>=28)
                return Ink(offset+Math.Clamp(x-offset,0,15),Math.Clamp((16-d)*5/8,0,4));
            if(n.Y>.9f && d<12)
                return Ink(x,Math.Clamp(37-z,5,22));
            if(n.Z<-.9f || z<=17)return Ink(offset+(u&15),22);
            return Ink(offset+1+(u&2),7+((z+1)&7));
        }
        if(x is >=38 and <48 && d>=9 && p.Z>20)
            return z>=22?Ink(x<44?40:46,n.Z>.6f?14:16):Ink(43,n.Z>.6f?21:20);
        if(x is >=32 and <48 && n.Z>.9f && z>=19)return Ink(34+(x&3),17+(d&1));
        if(x is >=32 and <48 && n.Y>.9f && d>=11 && z>=14)return Ink(34+(x&3),18);
        if(n.Y>.9f || n.Z>.9f && d<13)return 0;
        if(x is >=32 and <48)return Ink(36+(u&3),18+(z&1));
        if(z<12 || n.Y<-.9f)return Ink(2+(u&7),38+(z&3));
        return 0;
    }
}

internal sealed partial class Builder
{
    void KitchenCase(Design model,int depth,int height)
    {
        if(model==Design.KitchenHutch)
        {
            // The china rack extends the drawers with two open shelves.
            Box(0,16,1,depth,0,12);
            foreach(int z in new[]{2,7})Box(1,15,0,1,z,z+4);
            Box(0,16,0,depth,12,13);
            Box(0,16,14,depth,13,29);
            Box(0,16,9,16,29,32);
            foreach(int x in new[]{0,14})Box(x,x+2,9,14,13,29);
            foreach(int z in new[]{13,21})Box(2,14,9,14,z,z+1);
            foreach(int z in new[]{22,24,26})Box(2,10,9,13,z,z+1.75f);
            Box(11,14,10,13,22,26);
            Box(3,7,10,13,14,20);
            Box(8,13,10,13,14,18);
            return;
        }
        if(model==Design.KitchenSide)
        {
            // The side drawing consists of a corner case, repeating
            // planks, a metal cup, a red tray and a cloth-fronted end.
            int joint=depth-16;
            Box(0,16,joint,depth,0,13);
            Box(0,6,4,joint,0,29);
            for(int d=6;d+8<joint;d+=12)
            {
                Box(6,7,d,Math.Min(joint,d+11),16,28);
                Box(7,8,d+2,d+3,20,23);
            }
            Box(0,6,4,joint,29,31);
            Box(0,6,joint,depth,13,FarmKitchen.CabinetRise);
            Box(6,16,joint+7,depth,13,FarmKitchen.CabinetRise);
            // Above the mounting block the cornice stops at the top row
            // of its source, so a recessed wall cannot rescale the whole run.
            Box(0,16,joint+8,Math.Min(depth,Math.Max(joint+9,height-32)),FarmKitchen.CabinetRise,32);
            Box(6,16,joint+6,joint+7,15,30);
            Box(8,9,joint+5,joint+6,21,25);
            Box(6,15,6,joint,0,11);
            Box(6,16,5,joint+7,11,13);
            Box(0,16,1,5,0,10);
            Box(0,16,4,6,10,16);
            // Both stock lengths insert equal planks around the cup.
            int cup=Math.Max(42,height/2-14);
            Turn(10.5f,cup+2,2.5f,2,12,(13,.85f),(17,1),(17,.75f),(14,.7f));
            Box(12.75f,14,cup+1,cup+2,14,14.5f);
            Box(12.75f,14,cup+1,cup+2,15.5f,16);
            Box(13.5f,14,cup+1,cup+2,14.5f,15.5f);
            Box(7,14,11,19,13,14);
            Box(7,14,11,12,14,15);
            Box(7,14,18,19,14,15);
            Box(7,8,12,18,14,15);
            Box(13,14,12,18,14,15);
            return;
        }

        // Plinth, two framed doors, a drawer stack, oven and sink base.
        Box(0,64,1,depth,0,2);
        Box(32,48,0,1,0,2);
        Box(0,64,1,depth,2,12);
        foreach(int x in new[]{0,48})Box(x+1,x+15,0,1,2,11);
        foreach(int z in new[]{2,7})Box(17,31,0,1,z,z+4);
        Box(33,47,0,1,2,11);
        // Leave the opening in the worktop for the bowl, with a recessed
        // bottom, rolled rim, taps and a spout extending over the basin.
        Box(0,50,0,depth,12,13);
        KitchenSink(48,depth);

        // The back strip reaches the baseboard. Only the hidden mounts
        // grow with a recessed seat. The door sizes stay in source pixels.
        foreach(int x in new[]{0,48})
        {
            Box(x,x+16,11,depth,19,FarmKitchen.CabinetRise);
            Box(x,x+16,11,16,FarmKitchen.CabinetRise,32);
            Box(x,x+16,10,11,31,32);
            Box(x,x+16,9,depth,17,19);
            foreach(int k in new[]{1,8})
            {
                Box(x+k,x+k+7,9,11,19,31);
                int knob=x+(k==1?5:10);
                Box(knob,knob+1,8,9,25,29);
            }
        }
        // Behind the chopping board the back rail and enamel control
        // panel share the source line at row 15. The rear mounts can
        // fill a deeper wall seat without moving that line upwards.
        Box(16,48,14,16,13,17);
        if(depth>16 && depth<20)Box(16,48,16,depth,13,33-depth);
        Box(18,23,10,14,13,19);
        Box(19,22,11,14,19,20);
        Box(32,48,10,14,13,19);
        Box(32,48,10,13,19,20);
        // The two leaf tips and the dent between them are visible
        // above the rim. Both short stems grow out of the same pot.
        Box(40,47,10,12,20,21);
        Box(40,47,9,11,21,22);
        Box(40,43,10,11,22,23);
        Box(44,46,10,11,22,23);
        Box(38,43,10,11,23,23.25f);
        Box(39,42,10,11,23.25f,24);
        Box(44,48,10,11,23,23.25f);
        Box(45,47,10,11,23.25f,24);
        foreach(int x in new[]{34,41})Box(x,x+5,3,8,13,14);

        Refrigerator(64,depth);
    }

    // The nine-stamp run has a red stove on feet, a single
    // hanging cupboard and two plants. It shares the enamel
    // appliance and inset bowl with the longer kitchen.
    void CompactKitchen()
    {
        Refrigerator(32,19);
        Box(31,32,10,13,31,33);
        Box(16,32,1,19,0,12);
        Box(17,31,1,2,3,10);
        Box(16,18,0,19,12,13);
        KitchenSink(16,19);
        Box(16,32,11,19,17,25);
        Box(16,32,11,12,25,32);
        Box(16,32,9,11,17,19);
        Box(16,32,8,11,31,32);
        foreach(int x in new[]{16,24})
        {
            Box(x,x+8,9,11,19,31);
            int knob=x==16?21:26;
            Box(knob,knob+1,8,9,24,27);
        }
        Box(19,26,8,10,32,34);
        Box(21,24,8,9,34,36);
        Frond(48,(0,18,21,11),(1,17,22,10),(2,17,23,9),(3,20,23,9),(5,21,23,9));
        Frond(48,(0,24,26,10),(1,23,27,10),(2,22,27,9),(3,22,25,9),(5,22,24,9));
        Frond(48,(2,17,19,10),(3,17,18,10));
        Frond(48,(2,25,27,10),(3,26,27,10));

        foreach(int x in new[]{0,13})
        {
            Box(x,x+3,1,2,0,3);
            Box(x,x+3,11,14,0,4);
        }
        Box(1,15,1,2,3,4);
        Box(1,15,1,15,4,7);
        Box(5,11,0,1,3,5);
        Box(0,16,0,15,7,12);
        foreach(int x in new[]{4,12})
            Turn(x,4,3,2,12,(12,1),(12.5f,.93f));
        Box(4,11,9,12,12,17);
        Box(5,10,9,11,16,18);
        Frond(48,(9,1,5,10),(12,4,8,11),(15,6,9,11),(19,6,9,10));
        Frond(48,(9,10,14,12),(10,9,14,12),(12,7,12,11),(15,6,9,10));
        Frond(48,(13,2,8,10),(14,1,7,9),(15,0,6,8),(16,0,5,7),(17,0,3,6),(18,0,3,6),(19,1,2,5));
        Frond(48,(13,7,13,11),(14,8,14,10),(15,9,15,9),(16,10,15,8),(17,13,15,8),(18,14,15,8));
        Frond(48,(14,5,10,9),(16,4,11,8),(17,4,11,8),(18,4,10,9),(19,5,10,10));
    }

    void KitchenSink(int x,int depth)
    {
        Box(x+14,x+16,0,depth,12,13);
        Box(x+2,x+14,0,2,12,13);
        Box(x+2,x+14,9,depth,12,13);
        Box(x+2,x+14,1,2,13,14);
        Box(x+2,x+14,9,10,13,14);
        foreach(int u in new[]{1,13})Box(x+u,x+u+1,2,9,13,14);
        foreach(int u in new[]{5,10})Box(x+u,x+u+1,10,11,13,15);
        Box(x+7,x+9,10,11,13,17);
        Box(x+7,x+9,7,10,16,17);
        Box(x+7,x+9,7,8,15,16);
    }

    void Refrigerator(int x,int depth)
    {
        // The fridge feet step in twice before meeting the plinth.
        // Its right enamel return starts below the narrower cubby.
        Box(x+4,x+12,0,1,0,1);
        Box(x+2,x+14,1,15,0,1);
        Box(x+1,x+15,1,15,1,2);
        Box(x,x+14,1,depth,2,28);
        Box(x+14,x+15,1,Math.Min(depth,18),2,28);
        Box(x,x+15,1,Math.Min(depth,17),28,29);
        Box(x+15,x+16,1,15,2,19);
        Box(x+15,x+16,1,5,19,29);
        Box(x,x+16,0,1,3,16);
        Box(x,x+16,0,1,17,29);
        Box(x+10,x+12,0,1,16,17);
        Box(x,x+15,9,16,29,30);
        Box(x,x+14,9,16,30,31);
        Box(x+14,x+15,9,15,30,31);
        Box(x,x+15,11,13,31,33);
        foreach(int u in new[]{0,13})Box(x+u,x+u+2,9,11,31,35);
        Box(x+14,x+15,9,11,35,35.25f);
        Box(x,x+14,9,11,35,36);
        Box(x+3,x+12,9,11,31,33);
        Box(x+4,x+7,4,7,29,34);
        Box(x+4,x+6,5,7,34,35);
    }
}
