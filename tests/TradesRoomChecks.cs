namespace StardewPBR;

internal static class TradesRoomChecks
{
    internal static void Run(Action<bool,string> check)
    {
        int Smith(int x,int y)=>(x,y) switch{(8,9)=>903,(11,9)=>906,(12,13)=>965,_=>-1};
        int Fish(int x,int y)=>(x,y) switch{(4,5)=>1349,(7,7)=>1352,_=>-1};
        check(TradesRoomArt.Native(false,Smith,(x,y)=>(x,y)==(9,7)?668:-1,(_,_)=>-1) &&
            TradesRoomArt.Native(true,Fish,(x,y)=>(x,y)==(7,2)?1129:-1,(x,y)=>(x,y)==(10,3)?1250:-1) &&
            !TradesRoomArt.Native(true,Smith,(_,_)=>1129,(_,_)=>1250),
            "the forge and bait counter each match independent native room markers");
        check(TradesRoomArt.ForgeFlame(1,3,1864) && TradesRoomArt.ForgeFlame(1,3,1868) &&
            TradesRoomArt.ForgeFlame(2,3,1867) && !TradesRoomArt.ForgeFlame(1,3,1867),
            "the animated flame belongs to the same hearth through all three frames");
        var furnace=Builder.Make(Design.MapTradeForge,64,96,27);
        var columns=new byte[64*27];
        var openings=new Dictionary<int,(int Owner,ShadowGap Gap)>();
        furnace.Stamp(1,0,27,0,64,27,columns,new int[columns.Length],openings:openings);
        check(openings.TryGetValue(15*64+33,out var mouth) && mouth.Gap.Contains(12) &&
            !openings.ContainsKey(15*64+4) && columns[15*64+4]>35,
            "the furnace arch admits light into the hearth while both stone sides block it");
        var anvil=Builder.Make(Design.MapTradeAnvil,32,32,13);
        var rack=Builder.Make(Design.MapTradeRodRack,16,48,10);
        check(anvil.Column(15,6)>anvil.Column(2,6) &&
            rack.Column(8,2)>rack.Column(10,2) && rack.Column(8,2)>30,
            "the anvil has a narrow pedestal and the rod rack casts separate shafts");
        var mat=new bool[80*64];
        TradesRoomArt.KeepBackdrop(mat,80,64,32,16,false);
        check(mat[31*80+30] && !mat[32*80+30],
            "paint above the smith's floor does not fill space behind the wall in orbit");
    }
}
