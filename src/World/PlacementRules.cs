namespace StardewPBR;

// A general atlas pairing is a fallback for maps without a more specific
// assembly. Layer masks and inserts are resolved before this comparison.
internal static class PlacementRules
{
    static bool Generic(Design d)=>d is Design.MapRailCart or Design.MapFareMeter or Design.MapTrailBox;
    internal static bool Prefer(Design candidate,Design current)=>Generic(current) && !Generic(candidate);
}
