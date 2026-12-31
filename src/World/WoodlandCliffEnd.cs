namespace StardewPBR;

internal sealed class WoodlandCliffEnd
{
    internal const int Bottom=128;
    const int First=48;
    internal static readonly int[] Columns={39,42};
    readonly bool[] stone=new bool[(Bottom-First)*16];
    internal readonly int Left,Foot,Step;

    internal static bool Native(Func<int,int,int> rock,Func<int,int,int> floor)=>
        (rock(39,3),rock(39,4),rock(39,5),rock(39,6),rock(39,7))==(444,469,494,519,544) &&
        (rock(42,3),rock(42,4),rock(42,5),rock(42,6),rock(42,7))==(441,466,491,516,541) &&
        (floor(40,3),floor(41,3),floor(40,7),floor(41,7))==(562,563,227,227);

    internal WoodlandCliffEnd(int col,int localLeft,Func<int,int,byte> alpha)
    {
        Left=localLeft;
        Step=col==39?-1:1;
        Foot=Step<0?544:541;
        for(int y=First;y<Bottom;y++)
        for(int x=0;x<16;x++)
            stone[(y-First)*16+x]=alpha(x,y)>=128;
    }

    internal bool Opaque(int x,int row)=>row>=First && row<Bottom && stone[(row-First)*16+x];
}
