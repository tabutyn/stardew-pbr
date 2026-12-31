namespace StardewPBR;

// Only these stock sheets have audited ground ink. Values below are stored
// premultiplied RGBA, before the game applies tint, scale, or a horizontal flip.
internal enum ShadowSheet
{
    None, Craftables, Crops, Building, Barn, Hut, Pond, Bin, Greenhouse,
    Objects, Objects2, Furniture, Fence, Grass, CavePlants, Bushes, Tree, Orchard, Cabin, Mailbox, PetBowl, Town
}

internal static class NativeShadowInk
{
    internal static ShadowSheet Sheet(string? name,int width,int height)
    {
        if(string.IsNullOrEmpty(name))return ShadowSheet.None;
        string key=name.Replace('\\','/').ToLowerInvariant();
        if(key.EndsWith(".xnb") || key.EndsWith(".png"))key=key[..^4];
        if(key.StartsWith("terrainfeatures/") && height==160 && width is 48 or 96 or 144)
        {
            string tree=key["terrainfeatures/".Length..];
            if(tree is "mystic_tree" or "mushroom_tree" or "tree_palm" or "tree_palm2" ||
                tree.Length>6 && tree.StartsWith("tree") && tree[4] is '1' or '2' or '3' or '8' &&
                tree[5]=='_' && tree[6..] is "spring" or "summer" or "fall" or "winter" or
                    "greenrain" or "greenrain_fall" or "greenrain_winter")return ShadowSheet.Tree;
        }
        return (key,width,height) switch
        {
            ("maps/spring_town" or "maps/summer_town" or "maps/fall_town" or "maps/winter_town",512,1152)=>ShadowSheet.Town,
            ("maps/springobjects",384,624)=>ShadowSheet.Objects,
            ("tilesheets/objects_2",128,320)=>ShadowSheet.Objects2,
            ("tilesheets/furniture" or "tilesheets/furniturefront",512,1488) or
            ("tilesheets/furniture_2",256,512) or
            ("tilesheets/furniture_3" or "tilesheets/wizard_furniture" or "tilesheets/junimo_furniture",208,432) or
            ("tilesheets/joja_furniture",208,336) or ("tilesheets/retro_furniture",208,265) or
            ("tilesheets/mannequin_furniture",48,32)=>ShadowSheet.Furniture,
            ("loosesprites/fence1" or "loosesprites/fence2" or "loosesprites/fence3" or
                "loosesprites/fence5",48,352)=>ShadowSheet.Fence,
            ("terrainfeatures/grass",66,240)=>ShadowSheet.Grass,
            ("terrainfeatures/uppercaveplants",144,24)=>ShadowSheet.CavePlants,
            ("tilesheets/bushes",128,352)=>ShadowSheet.Bushes,
            ("tilesheets/fruittrees",432,720)=>ShadowSheet.Orchard,
            ("buildings/beach cabin" or "buildings/trailer cabin",240,112)=>ShadowSheet.Cabin,
            ("buildings/mailbox",16,32)=>ShadowSheet.Mailbox,
            ("buildings/pet bowl" or "buildings/hay pet bowl",96,128)=>ShadowSheet.PetBowl,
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
    internal static bool MapRail(int id,uint pixel)=>
        id is >=383 and <=386 or 411 && pixel==0x59140d14u;

    internal static bool Remove(ShadowSheet sheet,int x,int y,uint pixel)
    {
        byte a=(byte)(pixel>>24);
        // The shadows of the two seats are opaque seasonal sand paint
        // on the upper layer. Preserve both posts, chain ends and base sand.
        if(sheet==ShadowSheet.Town)
            return a==255 && y is >=631 and <=634 && x is (>=127 and <142) or (>=159 and <174) &&
                TownNative.PlaygroundSand((byte)pixel,(byte)(pixel>>8),(byte)(pixel>>16),39);
        if(a is 0 or 255)return false;
        // Packed premultiplied Color values are AABBGGRR. Look up the
        // original atlas before clipping or flipping a multi-tile sprite.
        switch(sheet)
        {
            case ShadowSheet.Objects:
                return ObjectInk(y/16*24+x/16,pixel);
            case ShadowSheet.Objects2:
                return (y/16*8+x/16) is (>=40 and <=55 or 60 or >=136 and <=138 or
                    >=146 and <=149 or 156 or 157) && pixel is 0x5e000000 or 0x99000000;
            case ShadowSheet.Furniture:
                // Chairs, tables, beds and the themed collections. The
                // coloured translucent panes and tank water stay intact.
                return pixel is 0x69000000 or 0x61000000 or 0x53000000 or 0x52000000 or 0x59000000 or
                    0x78000000 or 0x47000000 or 0x4a000000 or 0x4b000000 or 0x7c000000 or 0x40000000 or
                    0x6b000000 or 0x38000000 or 0x70000000 or 0x50000000 or 0x7f000000 or 0x9a000000 or
                    0xa7000000 or 0x8a000000 or 0x33000000 or 0x4a01000a or 0xa7281f1f or 0xa7271e1e;
            case ShadowSheet.Fence:
                return pixel is 0x4a030102 or 0x4a000000 or 0x4e000000 or 0x97070205 or 0x97060204;
            case ShadowSheet.Grass:
                return y%20>=15 && pixel is 0x3e000000 or 0x3e000005 or 0x3e060606 or 0x3e050505;
            case ShadowSheet.CavePlants:
                return y>=19 && pixel is 0x3e000000 or 0x3e020000 or 0x3e080000 or
                    0x6d000000 or 0x6d050000 or 0xab000000;
            case ShadowSheet.Bushes:
                return pixel is 0x5c000000 or 0x5c0e0200 or 0x9f08000e or 0x9f0c0301 or
                    0x9f0e0007 or 0x9f0e000c or 0x9f1c0300;
            case ShadowSheet.Orchard:
                // Eighty-row growth strips. The base ink fades across
                // several alpha values at the edge of the winter frame.
                return y%80>=62 && a<=119 && (byte)pixel<=16 && (byte)(pixel>>8)<=4 && (byte)(pixel>>16)<=15;
            case ShadowSheet.Tree:
                return y>=112 && pixel is 0x57000000 or 0x97000000 or 0x90000000 or 0x69190c15 or
                    0x55070105 or 0x55070107 or 0x5500030e or 0x55070103 or 0x55070104 or 0x55070203 or
                    0x9b0d030a or 0x9b0d030c or 0x9b00061a or 0x9b0d0206 or 0x9b0d0209 or 0x9b0d0308 or
                    0x9b0c0306 or 0x9b0c030d or 0x8e0c0206 or 0xd8130309;
            case ShadowSheet.Cabin:
                return y>=66 && pixel is 0x5c000006 or 0x5c000000;
            case ShadowSheet.Mailbox:
                return y>=26 && pixel is 0x590b0012 or 0x9f130021;
            case ShadowSheet.PetBowl:
                return pixel is 0x11020003 or 0x3a07000c or 0x3a08010b;
            case ShadowSheet.Craftables:
                return CraftInk(y/32*8+x/16,y%32,pixel);
        }
        var rgba=((byte)pixel,(byte)(pixel>>8),(byte)(pixel>>16),a);
        if(sheet==ShadowSheet.Crops)
            return y<1024 && ((y&31)>=16 || y/32==17 && pixel==0x55080000) && rgba is
                (0,0,0 or 6 or 7 or 8 or 13 or 19 or 20,85) or (1,0,11,85) or (2,0,17,85) or
                (5,0,10,85) or (15,8,17,85) or (10,10,50,85) or (2,0,5,47);
        if(sheet==ShadowSheet.None || sheet==ShadowSheet.Greenhouse ||
            sheet==ShadowSheet.Barn && y>=112 || sheet==ShadowSheet.Hut && x>=192 ||
            sheet==ShadowSheet.Pond && (x>=80 || y>=80))return false;
        return rgba is (18,0,11,89) or (15,5,7,163) ||
            sheet==ShadowSheet.Hut && rgba is (19,6,9,201) ||
            sheet==ShadowSheet.Bin && rgba is (32,0,21,143) ||
            sheet==ShadowSheet.Building && y>=118 && rgba is (53,15,0,163) or (26,11,20,170);
    }

    static bool ObjectInk(int frame,uint pixel)=>pixel switch
    {
        // Rocks, weeds and the multi-tile clumps extend across frame
        // boundaries. Some footprints start at row zero of the next tile.
        0x5e000000 or 0x99000000=>frame is 2 or 4 or 6 or 8 or 10 or 12 or 14 or 25 or 32 or
            38 or 40 or 42 or 44 or 46 or 54 or 56 or 58 or 71 or >=75 and <=77 or 95 or 294 or 295 or
            >=312 and <=318 or 343 or 450 or 668 or 670 or >=672 and <=675 or 696 or 697 or
            >=735 and <=737 or >=739 and <=742 or 751 or 752 or 754 or 755 or 760 or 762 or 764 or
            765 or >=776 and <=779 or >=784 and <=786 or >=788 and <=790 or >=792 and <=794 or
            816 or 817 or 819 or >=843 and <=847 or 849 or 850,
        0x5e070707 or 0x990c0c0c=>frame is 34 or 36,
        0x5e0f0f0f or 0x99181818=>frame is 52 or 265 or 290,
        0x5e050505 or 0x99080808=>frame==48,
        0x5e0a0a0a or 0x99101010=>frame is 50 or 756 or 758 or 759 or >=780 and <=783,
        0x550d0000 or 0x88140000 or 0xae150000=>frame is 600 or 602 or 603 or >=624 and <=627 or 646 or 647,
        0x74130714=>frame is >=676 and <=679,
        0x69190c15=>frame==750,
        0x5e000c1c=>frame==818,
        0x5e000505 or 0x99000808=>frame==865,
        _=>false
    };

    static bool CraftInk(int frame,int row,uint pixel)
    {
        // Tall seasonal props cast ink higher than a single 16px tile.
        // Keep the tapper mounting strap and translucent display contents.
        if(row<16)return frame is 32 or 52 && row>=13 && pixel==0x590b0012;
        if(frame is 105 or 264)return row>=23 && pixel==0xab180a32;
        return pixel switch
        {
            0x69180900 or 0x69180b03 or 0x690d050e or 0x69010100 or
            0xa307050f or 0x590b0012 or 0x57000000 or 0x59000000 or 0x7c000000 or 0x80000000 or
            0x97000000 or 0xab180a32 or 0x46000103 or 0x8f11001e or 0x3a000000 or 0x93170c1e or
            0xab190a32 or 0xab1a0b32 or 0x530c0518 or 0xd120112b or 0x590b0000=>true,
            0x741b0a00 or 0x6a180900 or 0x711a0a00 or 0x6f1a0a00=>frame is 209 or 210,
            0x3e0a0413=>frame is >=188 and <=191,
            _=>false
        };
    }

    // Only call on a private readback. Never SetData on a game-owned texture.
    internal static int Clear(ShadowSheet sheet,int width,Span<uint> copy)
    {
        int count=0;
        if(sheet==ShadowSheet.None || sheet==ShadowSheet.Greenhouse)return count;
        int start=sheet==ShadowSheet.Town?Math.Min(copy.Length,width*631):0;
        int end=sheet==ShadowSheet.Town?Math.Min(copy.Length,width*635):copy.Length;
        for(int i=start;i<end;i++)
        {
            if(!Remove(sheet,i%width,i/width,copy[i]))continue;
            copy[i]=0;
            count++;
        }
        return count;
    }

    internal static bool Active(bool capture,bool live,DisplayMode mode,bool screenshot)=>
        capture || live && mode!=DisplayMode.Original && !screenshot;
}
