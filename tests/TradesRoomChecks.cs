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
        Structure? Fitted(Design design,int w,int h)
        {
            var sprite=new Sprite(Kind.Prop,0,0,w,h,Design:design);
            var art=new Cutout(w/2,h,w,h);
            var paint=new byte[w*h];
            Array.Fill(paint,(byte)1);
            var site=Array.Find(TradesRoomArt.Smith,t=>t.Model==design && t.Width*16==w && t.Height*16==h);
            return Builder.FitBlacksmithFixture(sprite,new MapWindow(site.X*16,site.Y*16,w,h),
                art,Builder.Make(design,w,h,24),paint);
        }
        bool At(Structure mesh,int x,int d,float z)=>mesh.BlocksColumn(x,mesh.Depth-1-d,z,z);
        var fittedForge=Fitted(Design.MapTradeForge,64,96)!;
        check(!At(fittedForge,30,15,18) && At(fittedForge,2,18,18) && At(fittedForge,30,37,18) &&
            At(fittedForge,30,5,4) && At(fittedForge,30,37,52),
            "the native Blacksmith forge has an open mouth, attached hearth and opaque jamb, back and flue");
        var fittedAnvil=Fitted(Design.MapTradeAnvil,32,32)!;
        check(At(fittedAnvil,27,7,11) && !At(fittedAnvil,27,7,6) && At(fittedAnvil,16,6,6),
            "the anvil's tapered right horn overhangs its supporting waist");
        var bench=Builder.Make(Design.RoomDiningTable,48,48,27);
        check(Fitted(Design.MapTradeTable,48,48)==null && !At(bench,12,7,4) &&
            At(bench,12,7,9) && !At(bench,22,16,12) && At(bench,4,2,4),
            "the shared table leaves room above the planks for the separate mug and below for chairs");
        check(Fitted(Design.MapTradeCounter,80,32)==null && Fitted(Design.MapTradeTable,48,32)==null &&
            Fitted(Design.MapTradeCupboard,16,48)==null,
            "the native Fish Shop fittings retain their own dimensions and profiles");
        Structure FishFixture(Design design)
        {
            var site=Array.Find(TradesRoomArt.Fish,s=>s.Model==design);
            int w=site.Width*16,h=site.Height*16;
            var area=new MapWindow(site.X*16,site.Y*16,w,h);
            var sprite=new Sprite(Kind.Prop,0,0,w,h,Design:design);
            var paint=new byte[w*h];
            Array.Fill(paint,(byte)1);
            return Builder.FitFishShopFixture(sprite,area,new Cutout(w/2,h,w,h),paint)!;
        }
        var tank=FishFixture(Design.MapTradeTank);
        var water=tank.WorldFaces.Where(f=>!f.CastsShadow && f.Normal.Z>.95f).ToArray();
        check(!At(tank,16,4,7) && !At(tank,16,9,12) && At(tank,16,7,.5f) && At(tank,0,6,7) &&
            water.Length==2 && water.All(f=>f.A.Z==FishShopFittings.WaterLevel &&
                f.B.Z==f.A.Z && f.C.Z==f.A.Z),
            "the authored Fish Shop tank only casts from the frame and has one level water surface");
        var counter=FishFixture(Design.MapTradeCounter);
        check(At(counter,9,3,5) && At(counter,59,3,5) && At(counter,69,3,5) &&
            !At(counter,16,3,5) && !At(counter,40,3,5),
            "the bait counter bays do not cast an invisible wall through the separate fish tank");
        var worktop=FishFixture(Design.MapTradeTable);
        check(!At(worktop,25,6,3) && At(worktop,25,5,10) && At(worktop,20,3,.5f) &&
            At(worktop,39,9,19),
            "the Fish Shop table supports its tray and scoop with space between the real legs");
        var mat=new bool[80*64];
        TradesRoomArt.KeepBackdrop(mat,80,64,32,16,false);
        check(mat[31*80+30] && !mat[32*80+30],
            "paint above the smith's floor does not fill space behind the wall in orbit");
    }
}
