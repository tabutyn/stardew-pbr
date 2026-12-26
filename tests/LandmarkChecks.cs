namespace StardewPBR;

internal static class LandmarkChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var saloon=Builder.Make(Design.MapSaloon,112,144,64);
        check(saloon.Faces.Any(f=>f.Normal.X>.35f && f.Normal.Z>.35f) &&
              saloon.Faces.Any(f=>f.Normal.X<-.35f && f.Normal.Z>.35f) &&
              saloon.Column(52,38)>saloon.Column(18,38)+15,
            "the saloon roof has two pitched faces above a grounded facade");

        var market=Builder.Make(Design.MapMarket,192,156,79);
        check(market.Column(96,72)>market.Column(96,39)+1 &&
              market.Column(96,79-2)==0 && market.Column(7,79-2)>10,
            "the market parapet rises over its broad roof and the entrance sits between rooted posts");

        var fishing=Builder.Make(Design.MapFishShop,153,158,62);
        const int w=200,h=200;
        var heights=new byte[w*h];
        var owners=new int[w*h];
        var openings=new Dictionary<int,(int Owner,float Bottom)>();
        fishing.Stamp(1,8,180,0,w,h,heights,owners,openings);
        check(openings.Any(q=>q.Key/w>=173 && q.Value.Bottom is >4 and <15),
            "low lights can pass below the fish shop's bench seat");

        var shops=Builder.Make(Design.MapClinicShops,240,144,68);
        check(shops.Column(45,26)>shops.Column(6,26)+12 &&
              shops.Column(157,26)>shops.Column(81,26)+12,
            "the clinic and general store each have their own raised ridge");
        var hall=Builder.Make(Design.MapCommunityHall,192,160,68);
        check(hall.Column(96,42)>hall.Column(36,42)+20 &&
              hall.Column(96,42)>hall.Column(155,42)+20,
            "the community hall tower rises above both flanking wings");

        var oasis=Builder.Make(Design.MapOasis,128,176,66);
        check(oasis.Column(64,27)>oasis.Column(20,27)+20 &&
              oasis.Column(64,43)>oasis.Column(64,27),
            "the Oasis has a raised upper octagon and a lower recessed center");
    }
}
