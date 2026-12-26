namespace StardewPBR;

internal static class ShopRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int ShopWall(int x,int y)=>(x,y) switch
        {
            (4,18)=>1012,(10,19)=>1018,(15,22)=>1023,(10,29)=>2022,_=>-1
        };
        int ShopFront(int x,int y)=>(x,y) switch{(3,17)=>979,(14,23)=>1862,_=>-1};
        int ClinicWall(int x,int y)=>(x,y) switch
        {
            (14,3)=>1035,(21,5)=>1100,(18,13)=>1099,(3,16)=>1005,(19,10)=>1198,_=>-1
        };
        check(ShopRoomArt.StoreNative(ShopWall,ShopFront) &&
            !ShopRoomArt.StoreNative(ShopWall,(_,_)=>979) &&
            ShopRoomArt.ClinicNative(ClinicWall,(x,y)=>x==19 && y==8?1134:-1),
            "shop and clinic fixtures require independent authored counter, shelf and ward anchors");
        check(ShopRoomArt.Tile(Design.MapShopGondola,1959,false) &&
            !ShopRoomArt.Tile(Design.MapShopGondola,2120,false) &&
            !ShopRoomArt.Tile(Design.MapClinicCabinet,743,false) &&
            ShopRoomArt.Tile(Design.MapClinicCabinet,743,true),
            "shelves and medical storage do not capture floor, trim or unrelated atlas art");
        var shelf=Builder.Make(Design.MapShopGondola,32,112,86);
        check(shelf.Column(16,41)>shelf.Column(5,41) && shelf.Column(5,41)>11 &&
            shelf.Column(26,41)==shelf.Column(5,41) && shelf.SeparateShadowParts,
            "long display shelves have a central spine and open browsing bays on both sides");
        var curtain=Builder.Make(Design.MapClinicCurtain,64,48,20);
        var edge=Builder.Make(Design.MapClinicCurtainSide,16,64,39);
        check(curtain.Column(31,9)>20 && curtain.Underside(31,9)>3 && curtain.Column(31,2)==0 &&
            edge.Column(6,16)>20 && edge.Column(10,16)==0,
            "privacy curtains stand across the room and along ward beds with open floor below the fabric");
        var bed=Builder.Make(Design.MapClinicBed,32,48,32);
        check(bed.Column(15,3)>bed.Column(15,17) && bed.Underside(15,17)>4 && bed.Underside(3,28)==0,
            "raised patient bed fits its headboard, mattress and separate legs");
        var room=Builder.Make(Design.MapClinicRear,144,64,6);
        check(room.Column(20,3)==room.Column(125,3) && room.Column(20,3)>32,
            "clinic rear face runs continuously behind the ward");
    }
}
