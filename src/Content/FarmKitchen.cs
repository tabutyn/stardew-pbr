namespace StardewPBR;

// The farmhouse upgrade moves the same L-shaped assembly. Look for
// its actual atlas cells, including upper doors on Front and lower
// cupboards on Buildings. Coordinates are relative to the first door.
internal static class FarmKitchen
{
    internal static bool Model(Design d)=>d is Design.KitchenSide or Design.KitchenBack;
    internal static int Tile(int x,int y)=>x==0
        ?y switch {0=>191,1=>203,2 or 4=>215,3=>228,5=>227,6=>239,_=>-1}
        :x>=1 && x<=5 && y>=0 && y<3?144+x+12*y:-1;
    internal static bool Recognized(Func<int,int,bool,int> index)=>
        index(0,0,false)==191 && index(0,1,false)==203 &&
        Enumerable.Range(1,5).All(x=>index(x,2,false)==Tile(x,2) && index(x,0,true)==Tile(x,0));
}

internal sealed partial class Builder
{
    void KitchenCase(Design model)
    {
        if(model==Design.KitchenSide)
        {
            // The upright corner is flush with the two rear cupboards.
            // South of it the inset counter occupies just the right ten
            // columns, with a continuous high rail against the west wall.
            Box(0,16,64,76,0,36);
            Box(0,6,4,64,0,31);
            Box(6,15,6,64,0,11);
            Box(6,16,5,64,11,13);
            Box(0,16,0,5,0,10);
            Box(0,16,4,6,10,16);
            Box(8,13,42,46,13,17);
            Box(7,14,11,19,13,15);
            return;
        }
        // 32..111 on the first upgrade. Worktop starts 13 rows
        // above the floor. The open span separates the wall cabinets.
        Box(0,64,1,15,0,12);
        Box(0,64,0,16,12,13);
        foreach(int x in new[]{0,48})
        {
            Box(x,x+16,5,15,21,33);
            Box(x,x+16,4,16,20,21);
            Box(x,x+16,4,16,32,33);
            foreach(int k in new[]{1,8})Box(x+k,x+k+7,4,5,21,31);
        }
        Box(16,32,11,16,13,17);
        Box(18,23,10,14,17,19);
        // Oven back, hob, sink lip and tap, refrigerator and top cubby.
        Box(32,48,11,16,13,20);
        Box(33,47,0,1,2,11);
        foreach(int x in new[]{34,41})Box(x,x+5,3,8,13,14);
        Box(50,62,1,3,13,15);
        Box(55,57,9,11,13,16);
        Box(64,79,0,15,0,28);
        Box(64,79,6,15,28,32);
        Box(74,76,0,1,15,21);
    }
}
