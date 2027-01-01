namespace StardewPBR;

// A single long wall has one crest and one toe. The four intervening
// frames contribute 64 vertical rows. Two complete courses, in contrast,
// retain both sets of shoulders and the ledge between them.
internal static class DoubleCourse
{
    internal const int Rows=8;
    internal static int Drop=>SpriteTile.Rise+4*16;

    // Keep the atlas ID, including the alternate vine and cracked versions.
    // 489 is also used on a diagonal, but in mid-wall it has straight ports.
    internal static SpriteKey? Infill(SpriteKey source)=>source switch
    {
        {Family:"outdoorsTileSheet",Id:372 or 373 or 398 or 447 or 448 or 489 or 492 or 493 or 517 or 518 or 525 or 550 or 602 or 797 or 823} =>
            new("rockInfill",source.Id),
        {Family:"outdoorsTileSheet2"} when SecondaryStone(source.Id) =>
            new("rockInfill2",source.Id),
        _=>null
    };
    // The next atlas column contains the soil backing of the bin and
    // the boulder. A foreground cutout exposes ordinary ground here.
    internal static bool SecondaryFoot(int id)=>id is 96 or 98;
    internal static bool SecondaryStone(int id)=>id is 0 or 1 or 2 or 6 or 7 or 16 or 17 or 22 or 23 or
        32 or 33 or 34 or 38 or 39 or >=48 and <=55 or 64 or >=66 and <=71 or 80 or 82;
    internal static bool Variant(SpriteKey key)=>key.Family is "rockInfill" or "rockInfill2";

    internal static bool Select(Span<SpriteKey> keys)
    {
        if(keys.Length!=Rows ||
            keys[0] is not {Family:"outdoorsTileSheet",Id:446 or 467 or 468} ||
            !(keys[1] is {Family:"outdoorsTileSheet",Id:447 or 492 or 493} ||
              keys[1].Family=="outdoorsTileSheet2" && Infill(keys[1])!=null) ||
            keys[6] is not {Family:"outdoorsTileSheet",Id:517 or 518} ||
            keys[7] is not {Family:"outdoorsTileSheet",Id:542 or 543} ||
            keys[7].Id!=keys[6].Id+25)return false;
        for(int i=2;i<6;i++)if(Infill(keys[i])==null)return false;
        for(int i=2;i<6;i++)keys[i]=Infill(keys[i])!.Value;
        return true;
    }
}

internal sealed partial class SpriteLandscape
{
    bool SelectDoubleCourse(int x,int start,int end)
    {
        if(end-start!=DoubleCourse.Rows)return false;
        var keys=new SpriteKey[DoubleCourse.Rows];
        for(int i=0;i<keys.Length;i++)
        {
            var asset=grid[(start+i)*Width+x].Asset!;
            var role=i==0?TerrainRole.Crest:i==keys.Length-1?TerrainRole.Base:TerrainRole.Wall;
            if(asset.Role!=role)return false;
            keys[i]=asset.Key;
        }
        if(!DoubleCourse.Select(keys))return false;
        for(int i=2;i<6;i++)grid[(start+i)*Width+x]=new(SpriteTile.Get(keys[i]),0);
        return true;
    }
}
