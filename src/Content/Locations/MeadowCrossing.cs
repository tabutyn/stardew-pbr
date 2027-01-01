namespace StardewPBR;

internal static class MeadowCrossing
{
    internal const int CreekLeft=336,CreekTop=112,CreekRight=800,CreekBottom=416;
    internal const int CreekBridgeMiddle=834;

    internal static bool CreekBridge(int x,int y,Func<int,int,int> frame)=>
        x==25 && y==20 && (frame(x,y-1),frame(x,y),frame(x,y+1))==(809,CreekBridgeMiddle,884);

    internal static float BridgeLandingWeight(int x,int row)
    {
        static float Smooth(float t)
        {
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        float across=1-Smooth((Math.Abs(x-408)-6)/12f);
        float along=row<=304?Smooth((row-286)/15f):1-Smooth((row-354)/15f);
        return across*along;
    }

    internal static bool CreekTile(int x,int y)=>x>=CreekLeft/16 && x<CreekRight/16 &&
        y>=CreekTop/16 && y<CreekBottom/16;
    internal static bool NativeWest(Func<int,int,int> wall)=>
        (wall(12,3),wall(38,12),wall(66,2),wall(9,7))==(400,401,400,483);
}
