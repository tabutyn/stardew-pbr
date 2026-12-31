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
    // The diagonal reaches the side at the last column instead of
    // turning at row six like a square stair shoulder.
    internal int LowerPort=>West==16 && East==0?Left:West==0 && East==16?Right:South;
    internal int Exit(int dx)=>dx<0?West:East;

    internal static CliffBoundary? For(SpriteKey key,ReliefKind kind)
    {
        // Inside corners accept the incoming side through their north
        // edge and turn onto the same lip as an outside corner.
        if(key is {Family:"outdoorsTileSheet",Id:412})return new(East:Lip,North:Right);
        if(key is {Family:"outdoorsTileSheet",Id:415})return new(West:Lip,North:Left);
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
        if(North>=0 && Rear)return u<North?Math.Max(0,West):Math.Max(0,East);
        if(South>=0)
        {
            bool upper=South==Right?u<South:u>=South;
            return upper?Math.Max(0,Math.Max(West,East)):16;
        }
        // The outermost columns belong to the adjoining sockets.
        if(u==0)return West;
        if(u==15)return East;
        return (West*(31-2*u)+East*(2*u+1))/32;
    }
}
