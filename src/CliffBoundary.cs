namespace StardewPBR;

// Boundary ports are in the native 16 by 16 frame. A west/east port
// gives a row, a north/south port gives a column. A missing port stops
// the trace. A corner is square even if the grass alpha has a fringe.
internal readonly record struct CliffBoundary(int West=-1,int East=-1,int North=-1,int South=-1)
{
    // Both side variants share the two-texel shoulder of 416/419.
    // This leaves the exposed treads intact without cutting a notch
    // every time the fringe of 391/394 changes opacity.
    internal const int Lip=6,Left=2,Right=14;
    internal bool Rear=>West>=0 || East>=0;
    internal bool Turn=>Rear && South>=0;
    internal int Exit(int dx)=>dx<0?West:East;

    internal static CliffBoundary? For(SpriteKey key,ReliefKind kind)
    {
        if(kind==ReliefKind.WestHigh)return new(North:Right,South:Right);
        if(kind==ReliefKind.EastHigh)return new(North:Left,South:Left);
        if(key.Family=="outdoorsTileSheet")
        {
            switch(key.Id)
            {
                case 444:return new(North:Right);
                case 441:return new(North:Left);
                case 438:return new(West:Lip,South:Right);
                case 439:return new(East:Lip,South:Left);
                case 390:return new(West:0,East:Lip);
                case 389:case 317:return new(West:0,East:16);
                case 437:return new(West:16,East:0);
            }
        }
        return kind==ReliefKind.SouthHigh?new(West:Lip,East:Lip):null;
    }

    // First upper cell, or 16 where the stair opening continues through
    // the tile. Side rails and corners share the same break column.
    internal int FirstUpper(int u)
    {
        if(North>=0 && Rear)return u<North?(West<0?16:West):(East<0?16:East);
        if(South>=0)
        {
            bool upper=South==Right?u<South:u>=South;
            return upper?Math.Max(0,Math.Max(West,East)):16;
        }
        return (West*(31-2*u)+East*(2*u+1))/32;
    }
}
