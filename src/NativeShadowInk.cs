namespace StardewPBR;

// Only these stock sheets have audited ground ink. Values below are stored
// premultiplied RGBA, before the game applies tint, scale, or a horizontal flip.
internal enum ShadowSheet { None, Craftables, Crops, Building, Barn, Hut, Pond, Bin, Greenhouse }

internal static class NativeShadowInk
{
    internal static ShadowSheet Sheet(string? name,int width,int height)
    {
        if(string.IsNullOrEmpty(name))return ShadowSheet.None;
        string key=name.Replace('\\','/').ToLowerInvariant();
        if(key.EndsWith(".xnb") || key.EndsWith(".png"))key=key[..^4];
        return (key,width,height) switch
        {
            ("tilesheets/craftables",128,>=1216)=>ShadowSheet.Craftables,
            ("tilesheets/crops",256,>=832)=>ShadowSheet.Crops,
            ("buildings/barn" or "buildings/big barn" or "buildings/deluxe barn",112,128)=>ShadowSheet.Barn,
            ("buildings/junimo hut",256,64)=>ShadowSheet.Hut,
            ("buildings/fish pond",160,176)=>ShadowSheet.Pond,
            ("buildings/shipping bin",32,32)=>ShadowSheet.Bin,
            ("buildings/greenhouse",240,320)=>ShadowSheet.Greenhouse,
            ("buildings/coop" or "buildings/big coop" or "buildings/deluxe coop",96,128) or
            ("buildings/earth obelisk" or "buildings/water obelisk" or "buildings/island obelisk" or
                "buildings/desert obelisk" or "buildings/silo",48,128) or
            ("buildings/shed" or "buildings/big shed",112,128) or
            ("buildings/well" or "buildings/gold clock",48,80) or
            ("buildings/houses",272,432) or ("buildings/mill",224,128) or
            ("buildings/slime hutch",112,112) or
            ("buildings/log cabin" or "buildings/stone cabin" or "buildings/plank cabin" or
                "buildings/neighbor cabin",240,112)=>ShadowSheet.Building,
            _=>ShadowSheet.None
        };
    }

    // A building can contain an animation strip with the very same dark
    // ink as its footprint. Do not erase door frames, glass, water or trim.
    internal static bool Remove(ShadowSheet sheet,int x,int y,uint pixel)
    {
        byte a=(byte)(pixel>>24);
        if(a is 0 or 255)return false;
        var rgba=((byte)pixel,(byte)(pixel>>8),(byte)(pixel>>16),a);
        if(sheet==ShadowSheet.Crops)
            return y<1024 && (y&31)>=16 && rgba is
                (0,0,0 or 6 or 7 or 8 or 13 or 19 or 20,85) or (1,0,11,85) or (2,0,17,85) or
                (5,0,10,85) or (15,8,17,85) or (10,10,50,85) or (2,0,5,47);
        if(sheet==ShadowSheet.Craftables)
        {
            int row=y&31,frame=y/32*8+x/16;
            if(row<16)return false;
            // Include working frames, not the whole shared sheet. The
            // tapper strap above the barrel uses the same color as its foot.
            if(frame is 105 or 264)return row>=23 && rgba is (50,10,24,171);
            if(frame is not (>=9 and <=21 or 24 or 25 or 62 or 63 or 90 or 96 or 97 or 104 or
                114 or 115 or 117 or 127 or 128 or >=154 and <=158 or 160 or 163 or 165 or 166 or
                182 or 183 or 208 or 211 or 212 or 231 or 239 or 246 or 247 or 265 or
                272 or 273 or 275 or 280 or >=283 and <=286 or >=288 and <=294 or >=296 and <=298))
                return false;
            return rgba is (0,9,24,105) or (3,11,24,105) or (14,5,13,105) or (0,1,1,105) or
                (15,5,7,163) or (18,0,11,89) or (0,0,0,87 or 89 or 124 or 128 or 151) or
                (50,10,24,171) or (3,1,0,70);
        }
        if(sheet==ShadowSheet.None || sheet==ShadowSheet.Greenhouse ||
            sheet==ShadowSheet.Barn && y>=112 || sheet==ShadowSheet.Hut && x>=192 ||
            sheet==ShadowSheet.Pond && (x>=80 || y>=80))return false;
        return rgba is (18,0,11,89) or (15,5,7,163) ||
            sheet==ShadowSheet.Hut && rgba is (19,6,9,201) ||
            sheet==ShadowSheet.Bin && rgba is (32,0,21,143) ||
            sheet==ShadowSheet.Building && y>=118 && rgba is (53,15,0,163) or (26,11,20,170);
    }

    // Only call on a private readback. Never SetData on a game-owned texture.
    internal static int Clear(ShadowSheet sheet,int width,Span<uint> copy)
    {
        int count=0;
        if(sheet==ShadowSheet.None || sheet==ShadowSheet.Greenhouse)return count;
        for(int i=0;i<copy.Length;i++)
        {
            if(copy[i]>>24 is 0 or 255 || !Remove(sheet,i%width,i/width,copy[i]))continue;
            copy[i]=0;
            count++;
        }
        return count;
    }

    internal static bool Active(bool capture,bool live,DisplayMode mode,bool screenshot)=>
        capture || live && mode!=DisplayMode.Original && !screenshot;
}
