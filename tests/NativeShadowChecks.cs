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
            !Match(19,10,Pixel(64,69,78,199)) && !Match(1,25,foot),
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
        check(NativeShadowInk.Active(true,false,DisplayMode.Original,true) &&
            NativeShadowInk.Active(false,true,DisplayMode.Lit,false) &&
            !NativeShadowInk.Active(false,true,DisplayMode.Original,false) &&
            !NativeShadowInk.Active(false,false,DisplayMode.Lit,false) &&
            !NativeShadowInk.Active(false,true,DisplayMode.Lit,true),
            "only PBR world draws and private reconstruction use filtered textures");
    }
}
