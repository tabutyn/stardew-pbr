namespace StardewPBR;

internal static class NativeShadowChecks
{
    internal static void Run(Action<bool,string> check)
    {
        static uint Pixel(int r,int g,int b,int a)=>(uint)(r|g<<8|b<<16|a<<24);
        static bool Match(int index,int row,uint ink)=>NativeShadowInk.Remove(ShadowSheet.Craftables,
            index%8*16+5,index/8*32+row,ink);
        var foot=Pixel(0,9,24,105);
        var barn=Pixel(18,0,11,89);
        check(NativeShadowInk.MapRail(385,0x59140d14u) && !NativeShadowInk.MapRail(385,0xff140d14u) &&
            !NativeShadowInk.MapRail(360,0x59140d14u),"only the translucent map fence footprint yields to cast shadows");
        foreach(var (season,color) in new[]{("spring",0xff4078c2u),("summer",0xff4078c2u),("fall",0xff3e69bau),("winter",0xffcbb392u)})
        {
            var sheet=NativeShadowInk.Sheet($"Maps/{season}_town",512,1152);
            var rgba=new uint[512*640];
            int mark=634*512+133;
            rgba[mark]=rgba[mark+32]=rgba[mark+64]=color;
            rgba[mark+1]=0xff554f4e;
            check(NativeShadowInk.Clear(sheet,512,rgba)==2 && rgba[mark]==0 && rgba[mark+32]==0 &&
                rgba[mark+64]==color && rgba[mark+1]==0xff554f4e,
                $"{season} removes the two baked swing marks without repainting the frame or adjacent tiles");
        }
        var machine=NativeShadowInk.Sheet(@"TileSheets\Craftables",128,1472);
        check(machine==ShadowSheet.Craftables &&
            NativeShadowInk.Sheet("tilesheets/Crops.xnb",256,1024)==ShadowSheet.Crops &&
            NativeShadowInk.Sheet("Buildings/Barn",112,128)==ShadowSheet.Barn &&
            NativeShadowInk.Sheet("Buildings/Barn_PaintMask",112,128)==ShadowSheet.None &&
            NativeShadowInk.Sheet("Other/Crops",256,1024)==ShadowSheet.None &&
            NativeShadowInk.Sheet("TileSheets/Crops",128,1024)==ShadowSheet.None,
            "native shadow filters recognize the audited sheets and leave paint masks and custom sheets alone");
        var source=new uint[128*64];
        int at=128*56+64;
        source[at]=foot;source[at+1]=Pixel(0,9,24,255);source[at+2]=Pixel(64,69,78,199);
        source[at-16*128]=foot;
        var copy=source.ToArray();
        check(NativeShadowInk.Clear(machine,128,copy)==1 && copy[at]==0 &&
            source[at]==foot && copy[at+1]==source[at+1] && copy[at+2]==source[at+2] &&
            copy[at-16*128]==foot && NativeShadowInk.Clear(machine,128,copy)==0,
            "cleaning a private Keg frame clears all four channels once and leaves the source and body intact");
        check(Match(13,27,foot) && Match(14,27,foot) && Match(297,28,Pixel(0,0,0,128)) &&
            !Match(19,10,Pixel(64,69,78,199)) && Match(1,25,foot) && !Match(1,8,foot),
            "idle and working machine shadows include above-threshold contact ink and preserve glass and other items");
        check(new[]{105,264}.All(frame=>Match(frame,27,Pixel(50,10,24,171)) &&
            !Match(frame,8,Pixel(50,10,24,171))),"tap shadows stop below the native mounting straps");
        check(NativeShadowInk.Remove(ShadowSheet.Crops,83,24,Pixel(0,0,13,85)) &&
            NativeShadowInk.Remove(ShadowSheet.Crops,8,59,Pixel(2,0,5,47)) &&
            !NativeShadowInk.Remove(ShadowSheet.Crops,7,22,Pixel(81,40,19,163)) &&
            !NativeShadowInk.Remove(ShadowSheet.Crops,7,11,Pixel(0,0,8,85)),
            "crop silhouettes lose fixed ground ink but retain seed pigment and trellis detail");
        check(NativeShadowInk.Remove(ShadowSheet.Barn,2,111,barn) &&
            !NativeShadowInk.Remove(ShadowSheet.Barn,72,126,barn) &&
            !NativeShadowInk.Remove(ShadowSheet.Greenhouse,43,165,Pixel(106,153,172,172)) &&
            !NativeShadowInk.Remove(ShadowSheet.Pond,93,40,Pixel(30,24,22,128)),
            "building shadows exclude the barn animation strip, greenhouse glass and pond water");
        var objects=NativeShadowInk.Sheet(@"Maps\springobjects",384,624);
        var island=NativeShadowInk.Sheet("TileSheets/Objects_2",128,320);
        check(objects==ShadowSheet.Objects && island==ShadowSheet.Objects2 &&
            NativeShadowInk.Remove(objects,32,14,0x5e000000) &&
            NativeShadowInk.Remove(objects,6*16,12*16+9,0x99000000) &&
            NativeShadowInk.Remove(island,0,80,0x5e000000) &&
            !NativeShadowInk.Remove(objects,0,80,0x5e000000) &&
            !NativeShadowInk.Remove(objects,3,32*16+7,0x55000000),
            "stones, twigs and island rocks lose both footprint shades without erasing translucent item art");
        check(Match(0,27,foot) && Match(130,31,barn) && Match(232,29,0xd120112b) &&
            Match(304,30,0x93170c1e) && !Match(105,8,0xab180a32) && !Match(320,26,0xc20e2c62),
            "field fixtures and layered chests lose base ink while straps and display glass remain");
        check(NativeShadowInk.Remove(NativeShadowInk.Sheet("TileSheets/furniture",512,1488),2,23,0x61000000) &&
            NativeShadowInk.Remove(NativeShadowInk.Sheet("TileSheets/joja_furniture",208,336),2,23,0x6b000000) &&
            !NativeShadowInk.Remove(ShadowSheet.Furniture,85,1180,0x69553d13) &&
            NativeShadowInk.Sheet("Other/furniture",512,1488)==ShadowSheet.None &&
            NativeShadowInk.Sheet("TileSheets/furniture",512,1504)==ShadowSheet.None,
            "native furniture footprints exclude aquarium water, changed sheet sizes and other packs");
        check(NativeShadowInk.Remove(NativeShadowInk.Sheet("LooseSprites/Fence1",48,352),4,28,0x4a030102) &&
            NativeShadowInk.Remove(NativeShadowInk.Sheet("Buildings/Mailbox",16,32),8,30,0x590b0012) &&
            !NativeShadowInk.Remove(ShadowSheet.Mailbox,8,12,0x590b0012) &&
            NativeShadowInk.Remove(NativeShadowInk.Sheet("Buildings/Hay Pet Bowl",96,128),2,30,0x3a07000c),
            "fence, mailbox and pet bowl base colors are scoped to the original artwork");
        var tree=NativeShadowInk.Sheet("TerrainFeatures/tree1_spring",144,160);
        check(NativeShadowInk.Remove(tree,15,119,0x9b0d030a) && !NativeShadowInk.Remove(tree,15,32,0x9b0d030a) &&
            NativeShadowInk.Remove(ShadowSheet.Orchard,28,157,0x45080109) &&
            !NativeShadowInk.Remove(ShadowSheet.Orchard,28,115,0x45080109) &&
            NativeShadowInk.Remove(ShadowSheet.Grass,8,19,0x3e000000) &&
            !NativeShadowInk.Remove(ShadowSheet.Grass,8,7,0x3e000000) &&
            NativeShadowInk.Remove(ShadowSheet.Bushes,18,317,0x9f0e000c) &&
            NativeShadowInk.Remove(NativeShadowInk.Sheet("TerrainFeatures/upperCavePlants",144,24),10,19,0x3e080000) &&
            !NativeShadowInk.Remove(ShadowSheet.CavePlants,10,5,0x3e080000),
            "grass, shrubs and tree bases use shadow-free art without stripping translucent crowns");
        check(NativeShadowInk.Active(true,false,DisplayMode.Original,true) &&
            NativeShadowInk.Active(false,true,DisplayMode.Lit,false) &&
            !NativeShadowInk.Active(false,true,DisplayMode.Original,false) &&
            !NativeShadowInk.Active(false,false,DisplayMode.Lit,false) &&
            !NativeShadowInk.Active(false,true,DisplayMode.Lit,true),
            "only PBR world draws and private reconstruction use filtered textures");
    }
}
