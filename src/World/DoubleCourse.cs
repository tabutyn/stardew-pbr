namespace StardewPBR;

// A single long wall has one crest and one toe. The four intervening
// frames contribute one extra rise. Two complete courses, in contrast,
// retain both sets of shoulders and the ledge between them.
internal static class DoubleCourse
{
    internal const int Rows=8;

    // Keep the atlas ID, including the alternate vine and cracked versions.
    // 489 is also used on a diagonal, but in mid-wall it has straight ports.
    internal static SpriteKey? Infill(SpriteKey source)=>source switch
    {
        {Family:"outdoorsTileSheet",Id:320 or 321 or 447 or 448 or 489 or 492 or 493 or 517 or 518} =>
            new("rockInfill",source.Id),
        {Family:"outdoorsTileSheet2",Id:0 or 1 or 2 or 6 or 7 or 8 or 16 or 17 or 22 or 23 or
            32 or 33 or 34 or 38 or 39 or >=48 and <=55 or 64 or >=66 and <=71 or 80 or 82 or 96 or 98} =>
            new("rockInfill2",source.Id),
        _=>null
    };
    internal static bool Variant(SpriteKey key)=>key.Family is "rockInfill" or "rockInfill2";

    internal static bool Select(Span<SpriteKey> keys)
    {
        if(keys.Length!=Rows ||
            keys[0] is not {Family:"outdoorsTileSheet",Id:446 or 467 or 468} ||
            keys[7] is not {Family:"outdoorsTileSheet",Id:542 or 543})return false;
        // The first and last wall stones can use the vine sheet or
        // repeat a middle texture. Their outer ports still span 16.
        for(int i=1;i<7;i++)if(Infill(keys[i])==null)return false;
        for(int i=1;i<7;i++)
        {
            if(i is >=2 and <=5)keys[i]=Infill(keys[i])!.Value;
            else if(keys[i] is {Family:"outdoorsTileSheet",Id:321 or 489})
                keys[i]=CliffSpan.ThroughKey(keys[i])!.Value;
        }
        return true;
    }
}

internal sealed partial class SpriteLandscape
{
    bool SelectDoubleCourse(TerrainSpriteMap map,int x,int start,int end)
    {
        if(end-start!=DoubleCourse.Rows)return false;
        var keys=new SpriteKey[DoubleCourse.Rows];
        for(int i=0;i<keys.Length;i++)
        {
            var asset=grid[(start+i)*Width+x].Asset!;
            var role=i==0?TerrainRole.Crest:i==keys.Length-1?TerrainRole.Base:TerrainRole.Wall;
            if(asset.Role!=role || map.HasAssignment(x,start+i) || asset!=SpriteTile.Get(asset.Key))return false;
            keys[i]=asset.Key;
        }
        if(!DoubleCourse.Select(keys))return false;
        for(int i=1;i<7;i++)grid[(start+i)*Width+x]=new(SpriteTile.Get(keys[i]),0);
        return true;
    }
}
