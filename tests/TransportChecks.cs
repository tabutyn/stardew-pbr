using System.Numerics;
using StardewPBR;

internal static class TransportChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(TransportArt.Match("BusStop","loosesprites/cursors",288,1247,128,64)==Design.Bus &&
              TransportArt.Match("Desert","loosesprites/cursors",288,1247,128,64)==Design.Bus &&
              TransportArt.Match("Town","loosesprites/cursors",288,1247,128,64)==Design.None &&
              TransportArt.Match("BusStop","loosesprites/cursors",288,1247,127,64)==Design.None,
            "bus art matches its native world dimensions and stops");
        check(TransportArt.Match("IslandSouth","loosesprites/willysboat",288,0,96,208)==Design.IslandBoat &&
              TransportArt.Match("BoatTunnel","loosesprites/willysboat",4,259,156,122)==Design.TunnelBoat &&
              TransportArt.Match("IslandNorth","loosesprites/parrotplatform",48,73,48,32)==Design.None,
            "the two ferry poses are separate and the parrot shadow has no proxy");
        check(!TransportArt.SolidInk(Design.Bus,60,40,28,22,255) &&
               TransportArt.SolidInk(Design.Bus,60,66,65,55,255) &&
              !TransportArt.SolidInk(Design.IslandBoat,186,49,22,25,143) &&
               TransportArt.SolidInk(Design.IslandBoat,128,55,58,84,158),
            "painted shadow and wake never become geometry while tires and glass remain");
        check(TransportArt.Over(0xff543a37,0xff895f5a,158)==0xff885e59,
            "the premultiplied cabin window blends with the lower coat of paint");

        var bus=Builder.Transport(Design.Bus,128,64);
        check(bus.Hit(68,6,out float roof,out var up) && roof>42 && up.Z>.8f &&
              bus.Hit(68,36,out var wall,out var side) && wall<roof-15 && side.Y>.9f &&
              !bus.Hit(68,63,out _,out _) && bus.Hit(40,63,out _,out _),
            "the bus has horizontal roof paint, upright siding and separate tires at road level");
        const int w=200,h=130;
        var height=new byte[w*h];
        var owners=new int[height.Length];
        var overhangs=new Dictionary<int,(int Owner,float Bottom)>();
        bus.Stamp(5,20,64,0,w,h,height,owners,overhangs);
        check(height[54*w+88]>30 && overhangs[54*w+88].Bottom==6 &&
              height[63*w+60]>0 && overhangs.GetValueOrDefault(63*w+60).Bottom<.125f,
            "a ray can pass under the chassis while the near tire can stop it");

        var boat=Builder.Transport(Design.IslandBoat,96,208);
        check(boat.Hit(48,9,out float pole,out _) && pole>75 &&
              boat.Hit(48,173,out float deck,out var deckNormal) && Math.Abs(deck-15)<.01f && deckNormal.Z>.9f &&
              !boat.Hit(18,189,out _,out _),
            "the island ferry has a raised mast, level foredeck and tapered bow");
        var gangway=Builder.Transport(Design.EastGangway,32,16);
        gangway.Stamp(9,32,100,TransportArt.Lift(Design.EastGangway)-8,w,h,height,owners,overhangs);
        check(height[94*w+48]==6 && overhangs[94*w+48].Bottom==3.5f,
            "the boarding plank leaves a path for light beneath it above the water plane");
    }
}
