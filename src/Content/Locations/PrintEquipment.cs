namespace StardewPBR;

internal sealed partial class Builder
{
    // The three developing trays pitch at fifteen pixels. Their rims
    // pass the rear lip of the counter by two rows in the source.
    void PrintBaths()
    {
        Box(0,48,0,12,0,1);
        Box(0,48,1,12,1,9);
        Box(0,1,0,12,9,10);
        Box(1,48,0,13,9,10);
        Box(43,46,0,1,2,8);
        for(int x=2;x<45;x+=15)
        {
            Box(x,x+13,4,12,10,11);
            Box(x+1,x+12,12,13,10,12);
            Box(x,x+1,4,12,11,12);
            Box(x+12,x+13,4,12,11,12);
            Box(x+1,x+12,4,5,11,12);
        }
    }

    void Enlarger()
    {
        foreach(int x in new[]{1,12})
        foreach(int d in new[]{1,12})Box(x,x+3,d,d+3,0,11);
        Box(0,16,0,16,11,14);
        Box(6,9,13,16,14,32);
        // Lamp housing, stepped lip, lens collar and projecting lens.
        Box(2,13,7,15,24,26);
        Box(3,12,7,15,26,27);
        Box(3,12,7,15,23,24);
        Box(5,10,8,13,22,23);
        Box(6,9,9,12,21,22);
        // The easel sits on top of the table below the lens.
        Box(3,12,3,12,14,14.5f);
        Box(3,4,3,12,14.5f,15);
        Box(11,12,3,12,14.5f,15);
    }
}
