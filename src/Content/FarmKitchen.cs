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
    internal static int Depth(int height)=>Math.Max(76,height-36);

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

        if(x>=64)
        {
            // The bottle overlaps the shelf in the drawing, but stands
            // on the enamel top in front of it.
            if(z>=29 && x is >=68 and <=71 && d<8)
                return Ink(x,Math.Clamp(42-z,8,14));
            if(z>=29)
                return n.Y>.9f?0:Ink(65+(u&7),2+(d&1));
            if(n.Y>.9f && d<=1)return 0;
            if(n.Z>.9f && z>=28)return Ink(72+(x&3),13+Math.Clamp((d-1)/3,0,4));
            // Two enamel doors share a gasket but the notes never wrap.
            if(z<=1 || z==16 && d<2)return Ink(70,31);
            return Ink(d<2?65:d<4?66:d<16?69:77,20+((28-z)&1));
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
        if(x is >=38 and <48 && d>=10 && z>=20)
            return Ink(x,Math.Clamp(40-z,13,21));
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
            Box(0,6,joint,depth,13,29);
            Box(0,16,joint+7,depth,13,29);
            // Above the mounting block the cornice stops at the top row
            // of its source, so a recessed wall cannot rescale the whole run.
            Box(0,16,joint+8,Math.Min(depth,Math.Max(joint+9,height-32)),29,32);
            Box(6,16,joint+6,joint+7,15,30);
            Box(8,9,joint+5,joint+6,21,25);
            Box(6,15,6,joint,0,11);
            Box(6,16,5,joint+7,11,13);
            Box(0,16,0,5,0,10);
            Box(0,16,4,6,10,16);
            // Both stock lengths insert equal planks around the cup.
            int cup=Math.Max(42,height/2-14);
            Box(8,13,cup,cup+4,13,17);
            Box(13,14,cup+1,cup+3,14,16);
            Box(7,14,11,19,13,14);
            Box(7,14,11,12,14,15);
            Box(7,14,18,19,14,15);
            Box(7,8,12,18,14,15);
            Box(13,14,12,18,14,15);
            return;
        }

        // Plinth, two framed doors, a drawer stack, oven and sink base.
        Box(0,64,1,depth,0,2);
        Box(0,64,1,depth,2,12);
        foreach(int x in new[]{0,48})Box(x+1,x+15,0,1,2,11);
        foreach(int z in new[]{2,7})Box(17,31,0,1,z,z+4);
        Box(33,47,0,1,2,11);
        // Leave the opening in the worktop for the bowl, with a recessed
        // bottom, rolled rim, taps and a spout extending over the basin.
        Box(0,50,0,depth,12,13);
        Box(62,64,0,depth,12,13);
        Box(50,62,0,2,12,13);
        Box(50,62,9,depth,12,13);
        Box(50,62,1,2,13,14);
        Box(50,62,9,10,13,14);
        foreach(int x in new[]{49,61})Box(x,x+1,2,9,13,14);
        foreach(int x in new[]{53,58})Box(x,x+1,10,11,13,15);
        Box(55,57,10,11,13,17);
        Box(55,57,7,10,16,17);
        Box(55,57,7,8,15,16);

        // The back strip reaches the baseboard. Only the hidden mounts
        // grow with a recessed seat. The door sizes stay in source pixels.
        foreach(int x in new[]{0,48})
        {
            Box(x,x+16,11,depth,18,29);
            Box(x,x+16,10,16,29,32);
            Box(x,x+16,9,depth,17,19);
            foreach(int k in new[]{1,8})
            {
                Box(x+k,x+k+7,9,11,19,31);
                int knob=x+(k==1?5:10);
                Box(knob,knob+1,8,9,25,29);
            }
        }
        Box(16,32,13,depth,13,17);
        Box(18,23,10,14,13,19);
        Box(32,48,12,depth,13,20);
        // Pot, rim and the two different leaf clusters above the hob.
        Box(40,47,12,15,20,23);
        Box(40,47,11,16,23,24);
        Box(40,42,12,14,24,26);
        Box(38,41,12,14,25,27);
        Box(44,46,12,14,24,26);
        Box(45,47,12,14,26,27);
        foreach(int x in new[]{34,41})Box(x,x+5,3,8,13,14);

        // Rounded appliance outline and the small open cubby above it.
        Box(65,78,1,15,0,2);
        Box(64,79,1,depth,2,29);
        Box(64,79,0,1,2,16);
        Box(64,79,0,1,17,29);
        Box(74,76,0,1,16,17);
        Box(64,79,9,16,29,31);
        Box(64,79,11,14,31,33);
        foreach(int x in new[]{64,77})Box(x,x+2,9,11,31,36);
        Box(64,79,9,11,36,37);
        Box(67,76,9,11,31,33);
        Box(68,71,4,7,29,34);
        Box(68,70,5,7,34,35);
    }
}
