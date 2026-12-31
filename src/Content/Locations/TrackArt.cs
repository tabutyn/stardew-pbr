namespace StardewPBR;

internal static class TrackArt
{
    internal static bool FenceTile(int tile)=>tile is >=358 and <=361 or >=383 and <=386 or 409;

    internal static bool BoulderSheet(string name)=>
        Path.GetFileNameWithoutExtension(name.Replace((char)92,'/'))
            .EndsWith("_outdoorsTileSheet2",StringComparison.OrdinalIgnoreCase);

    internal static bool BoulderTile(int x,int y,int tile)=>x is >=0 and <2 &&
        y is >=0 and <2 && tile==40+x+16*y;
}

internal sealed partial class Builder
{
    void MapSummitGateRock()
    {
        Turn(18,9,11,8,9,(0,.63f),(5,.87f),(13,1),(21,.84f),(27,.45f));
        Turn(10,5,8,5,8,(0,.75f),(3,.98f),(10,1),(16,.64f),(18,.29f));
        Turn(23,5,7,5,8,(0,.70f),(6,1),(13,.86f),(16,.41f));
    }
}
