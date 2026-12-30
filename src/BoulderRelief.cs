namespace StardewPBR;

internal enum Boulder
{
    None, MinePile, Glittering, RailClosure, Meteorite, FarmHeap, RoundClump, ClusterClump,
    TallCrystal, LowCrystal, CrystalGroup,
    OreDiamond, OreRuby, OreJade, OreAmethyst, OreTopaz, OreEmerald, OreAquamarine, OreMussel,
    OreRidge, OreSpur, OreRounded, OreGemShell, OreMystic, OreIcePoint, OreLow, OreIceSplit,
    OreGeode, OreFrozenGeode, OreMagmaGeode, OreRadioactive, OreIron, OreDebris, OreBroken,
    OreCoalBand, OreCoalAngled, OreCopper, OreGold, OreIridium, OreFossilGray, OreFossilRust, OreClay,
    OreOmniGeode, OreCinderSplit, OreCinderPoint, OreCoalSharp, OreCoalRound, OreCoalBlock,
    OreCopperTall, OreIronBlue, OreEggTall, OreEggLow, OreVolcanoGold
}

internal static class BoulderRelief
{
    internal static Boulder Match(string location,string asset,int u,int v,int w,int h) =>
        (location,asset,u,v,w,h) switch
        {
            ("Mountain","loosesprites/cursors",640,2176,64,80)=>Boulder.RailClosure,
            ("Mountain","loosesprites/cursors",646,1218,48,80)=>Boulder.MinePile,
            ("Mountain","loosesprites/cursors",439,1385,39,48)=>Boulder.Glittering,
            _=>Boulder.None
        };

    readonly record struct Lobe(float X,float Y,float Width,float Height,float Depth)
    {
        internal float At(float x,float y)
        {
            float u=(x-X)/Width,v=(y-Y)/Height;
            return Depth*MathF.Sqrt(Math.Max(0,1-u*u-v*v));
        }
    }

    // Centre and radius of each visible volume, in native source pixels.
    // Keep the darkest paint between rocks at its true depth.
    static readonly Lobe[] Pile =
    {
        new(12,23,12,15,9), new(25,23,11,12,9), new(37,37,10,15,10),
        new(14,46,14,14,14), new(27,27,8,8,9),
        new(35,59,13,15,14), new(8,62,8,12,10), new(21,69,7,9,8)
    };
    static readonly Lobe[] Purple =
    {
        new(19,18,14,17,13), new(9,29,9,11,9),
        new(28,30,10,12,11), new(14,39,10,7,8)
    };

    internal static float At(Boulder boulder,float x,float y)
    {
        if(boulder is Boulder.None or Boulder.RailClosure)return 0;
        float depth=0;
        foreach(var lobe in boulder==Boulder.MinePile?Pile:Purple)
            depth=Math.Max(depth,lobe.At(x,y));
        return depth;
    }
}
