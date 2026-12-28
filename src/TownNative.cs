using System.Numerics;

namespace StardewPBR;

// Fit secondary parts from the native, unoccluded atlas layer. Coordinates
// are in that layer, never in the lit screenshot or the current viewport.
internal static class TownNative
{
    internal static bool PlaygroundSand(int r,int g,int b,int tileRow)=>
        tileRow==39 && (r<<16|g<<8|b) is
            0xc27840 or 0xe79428 or 0xfcaf70 or 0xba693e or 0xdf8526 or 0xf5a16f or
            0x92b3cb or 0xaad5d3 or 0xade3ff;

    // The four native 232 frames share a stone with a different edge
    // treatment in each season. Only winter snow belongs to the whole cap.
    internal static bool PebbleStone(int r,int g,int b)=>
        r>=g && r-g<=32 || b>=245 && b>=g && g>=r;

    internal static bool RiderSand(int row,int r,int g,int b)=>
        row/16==34 && row%16>=11 &&
        (r>g+24 && g>b+8 || g>r+24 && b>=g-4);

    internal static bool TimberShade(int y,int r,int g,int b)=>
        y>=3 && (r<<16|g<<8|b) is 0xb67a29 or 0x835532 or 0xa45500 or
            0x914419 or 0x70301c or 0xc16024 or 0x6ebcfb or 0x4667a7;

    internal static bool PotShade(Design d,int row,int r,int g,int b)=>
        row>=10 && ((r<<16|g<<8|b)==0x130e0b ||
            d==Design.TownPicnicPot && (r<<16|g<<8|b)==0x1f1b0f);

    internal static bool TireShade(uint ink)=>
        (ink&0xffffff) is 0x0b0e13 or 0x08040d or 0x01040a;

    internal static bool MarkerGround(int row,uint ink)=>row>=9 &&
        (ink&0xffffff) is 0x064118 or 0x0f9359 or 0x12b971 or 0x0b0e13 or 0x090c11 or
            0x464a9e or 0x416bd0 or 0x2ca3f7 or 0x08040d or 0x07030b or 0x01040a or 0x010408;

    internal static bool FitFacade(Sprite sprite)=>sprite switch
    {
        {Design:Design.MapCommunityHall,Width:192,Height:160}=>true,
        {Design:Design.MapMuseum,Width:144,Height:128}=>true,
        {Design:Design.MapBlacksmith,Width:80,Height:127}=>true,
        {Design:Design.MapSamHouse,Width:128,Height:164}=>true,
        {Design:Design.MapAlexHouse,Width:142,Height:159}=>true,
        {Design:Design.MapSaloon,Width:112,Height:144}=>true,
        {Design:Design.MapPamHouse,Width:128,Height:144}=>true,
        {Design:Design.MapMayorHouse,Width:144,Height:223}=>true,
        {Design:Design.MapHaleyHouse,Width:127 or 128,Height:159}=>true,
        {Design:Design.MapClinicShops,Width:239,Height:163}=>true,
        _=>false
    };

    internal static float FacadeOffset(Design design,int x,int y,uint ink)=>design switch
    {
        Design.MapMuseum=>MuseumFacadeOffset(x,y,ink),
        Design.MapBlacksmith=>BlacksmithInset(x,y,ink),
        Design.MapSamHouse=>SamHouseInset(x,y,ink),
        Design.MapAlexHouse=>AlexHouseOffset(x,y,ink),
        Design.MapSaloon=>SaloonFacadeOffset(x,y,ink),
        Design.MapPamHouse=>PamFacadeOffset(x,y,ink),
        Design.MapMayorHouse=>ManorTrim(x,y,ink),
        Design.MapHaleyHouse=>HaleyTrim(x,y,ink),
        Design.MapClinicShops=>ClinicTrim(x,y,ink),
        _=>0
    };

    internal static bool ClinicPane(int x,int y,uint ink)
    {
        if(y is <101 or >108 || x is not (>=138 and <=142 or >=146 and <=151 or
            >=155 and <=159 or >=163 and <=168 or >=172 and <=177))return false;
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        return (ink>>24)>=128 && b>95 && b>=g && (g>=r+12 || r>=209 && g>=238);
    }

    internal static float ClinicTrim(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(ClinicPane(x,y,ink))return -.55f;
        // The white medical plaque stands away from the blue wall. Its
        // bright cross and four corners belong to the same mount.
        int corner=y is 91 or 109?2:0;
        if(y is >=91 and <=109 && x>=46+corner && x<=65-corner &&
            (r>190 && g>205 || g>r+48 && b>r+35))return 1.15f;
        if(x is >=123 and <=157 && y is >=115 and <=132 && r>g+27 && g>b+10)return .85f;
        if(x is >=210 and <=224 && y is >=112 and <=132 &&
            (g>r+13 || r>g+24 && b>g+12 || (ink&0xffffff)==0x11022d))return 1.35f;
        bool panes=(x is >=17 and <=33 && y is >=113 and <=136) ||
            (x is >=48 and <=59 && y is >=37 and <=58) ||
            (x is >=159 and <=192 && y is >=132 and <=162) ||
            (x is >=126 and <=139 && y is >=68 and <=79);
        return panes && g>r+16 && b>r+35?-.86f:0;
    }

    internal static float ManorTrim(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=63 and <=81 && y is >=69 and <=89)
        {
            // The dark circular sash and recessed center sit within the
            // original painted rim. The light mullion stays forward.
            if((ink&0xffffff)==0x010320)return -1.1f;
            if((ink&0xffffff) is 0xaab7cc or 0xc1ecff)return .55f;
        }
        bool panes=x is >=111 and <=132 && y is >=143 and <=160 ||
            x is >=30 and <=66 && y is >=158 and <=181;
        return panes && g>r+20 && b>r+44?-.94f:0;
    }

    internal static float HaleyTrim(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        bool glass=x is >=77 and <=93 && y is >=72 and <=89 ||
            x is >=74 and <=97 && y is >=100 and <=130 ||
            x is >=15 and <=34 && y is >=109 and <=142;
        if(glass && g>r+18 && b>r+34)return -.94f;
        if(x is >=65 and <=111 && y is >=144 and <=151 && (ink&0xffffff)==0x030347)return -.85f;
        return 0;
    }

    internal static float PamFacadeOffset(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        bool porthole=x is >=51 and <=74 && y is >=65 and <=89;
        bool windows=x is >=81 and <=106 && y is >=106 and <=128;
        if((porthole || windows) && g>r+16 && b>r+40)return -.9f;
        if(porthole && b>g+16 && r>g+20)return .8f;
        if(x is >=47 and <=61 && y is >=112 and <=141 && g>r+15 && b<g)return -.85f;
        bool basket=x is >=19 and <=31 && y is >=96 and <=113;
        bool pot=x is >=83 and <=94 && y is >=88 and <=102;
        if((basket || pot) && (g>r+8 && g>b || g>50 && b>r && b>g ||
            (ink&0xffffff) is 0x2d2a58 or 0x1f2437 or 0x0d1354))
            return 1.7f;
        return 0;
    }

    internal static float SaloonFacadeOffset(int x,int y,uint ink)
    {
        // The signs have short diagonal corners. Carry the painted
        // lettering on the boards as part of each continuous surface.
        int upperCorner=y is 81 or 111?3:y is 82 or 110?1:0;
        int lowerCorner=y is 117 or 135?2:0;
        if(y is >=81 and <=111 && x>=44+upperCorner && x<80-upperCorner)return 1.02f;
        if(y is >=117 and <=135 && x>=48+lowerCorner && x<75-lowerCorner)return .80f;
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=58 and <=65 && y is >=76 and <=80 && r>95 && g>85)return 1.25f;
        return x is >=17 and <=32 && y is >=97 and <=112 && g>r+18 && b>g+9?-.87f:0;
    }

    internal static float AlexHouseOffset(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=51 and <=61 && y is >=65 and <=79 && r>g+20 && g>b+8)return 1.30f;
        if(x is >=76 and <=87 && y is >=120 and <=140 && r>g+19)return 1.65f;
        if(x is >=49 and <=63 && y is >=129 and <=157)return -1.25f;
        bool panes=x is >=47 and <=67 && y is >=85 and <=108 ||
            (x is >=14 and <=34 or >=97 and <=115) && y is >=126 and <=151;
        return panes && g>r+21 && b>g+8?-.9f:0;
    }

    internal static float SamHouseInset(int x,int y,uint ink)
    {
        if(x is >=49 and <=63 && y is >=133 and <=160)return -1.65f;
        bool panes=x is >=47 and <=64 && y is >=87 and <=98 ||
            (x is >=20 and <=34 or >=86 and <=102) && y is >=124 and <=146;
        if(!panes)return 0;
        // The aqua panes lie behind the brown mullions and lower sills.
        // Match the glass palette only within each authored opening.
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        return (ink>>24)>=128 && (g>r+18 && b>g+8 || (ink&0xffffff)==0xbdc9c1)?-1.15f:0;
    }

    internal static float BlacksmithInset(int x,int y,uint ink)
    {
        if(x is >=48 and <=62 && y is >=96 and <=123)return -.85f;
        bool window=x is >=30 and <=49 && y is >=61 and <=81;
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        return window && r<75 && g<75 && b<75?-1.7f:0;
    }

    internal static float MuseumFacadeOffset(int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(x is >=30 and <=48 && y is >=79 and <=88 && r>188 && g>154 && b>102)
            return .85f; // The two bright pages project from their timber plaque.
        if((x is >=14 and <=23 && y is >=75 and <=86 ||
            x is >=15 and <=22 && y is >=97 and <=112) && g>r+22 && b>g+10)
            return -.62f;
        if(x is >=31 and <=48 && y is >=98 and <=125)return -1.35f;
        if(x is >=111 and <=125 && y is >=96 and <=109 &&
            (g>r+18 && b>32 && b>r+7 || (ink&0xffffff) is 0x0f59e4 or 0x27a3f8))
            return 1.15f;
        return 0;
    }

    internal static float FurnishingOffset(Design design,int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(design==Design.TownChair)
        {
            // The gray pixels in the slat channels are set behind
            // the white bowed back and the seat's leading edge.
            if(x is >=5 and <=9 && (x&1)==1 && y is >=10 and <=16 && r<90)return -1.4f;
            if(x is >=5 and <=9 && (x&1)==1 && y is >=20 and <=24 && r<90)return -.75f;
            return 0;
        }
        if(design!=Design.TownDesk)return 0;
        // The paving blocks' dark cores remain below their upper rims,
        // including where the winter boards overhang them.
        if(x is >=33 and <47 && y is >=43 and <=55 && r<=112 && g<=r+6 && b<=r+9)
            return -.75f;
        // Native cyan and white cap on the winter tabletop and blocks.
        return y is >=16 and <=55 && b>=236 && g>=158 && b>=r && r>=65?1.35f:0;
    }

    internal static bool FitWorkshop(Sprite sprite)=>sprite is
        {Design:Design.TownBarrel or Design.TownCart or Design.TownChest,Width:16,Height:32} or
        {Design:Design.TownTimberBox,Width:48,Height:32};

    internal static float WorkshopDepth(Design design,int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(design==Design.TownBarrel)
        {
            if(y<=12 && b>=220 && g>=160 && b>=r && (r>=190 || g>r+30))return 1.0f;
            if(y is (>=12 and <=15 or >=23 and <=27) && r<86 && g<77)
                return r<=37 && b<=52?-.38f:.42f;
            return 0;
        }
        bool dark=r<112 && g<76 && b<66;
        return design switch
        {
            Design.TownCart when x is >=4 and <=11 && y is >=8 and <=20 && dark=>-.71f,
            Design.TownChest when x is >=3 and <=12 && y is >=8 and <=18 && dark=>-.62f,
            Design.TownTimberBox when x is >=8 and <=39 && y is >=8 and <=21 && dark=>-.80f,
            _=>0
        };
    }

    internal static bool FitHardware(Sprite sprite)=>sprite is
        {Design:Design.TownBoiler,Width:80 or 96,Height:48} or
        {Design:Design.TownPickup,Width:64,Height:112} or
        {Design:Design.MapMarketVan,Width:64,Height:128};

    internal static float HardwareInset(Design design,int width,int x,int y,uint ink)
    {
        int r=(int)(ink&255),g=(int)(ink>>8&255),b=(int)(ink>>16&255);
        if(design==Design.TownBoiler)
        {
            x-=width-32;
            // Leave the riveted 158 ducts on their existing circular
            // collars. Depth here belongs only to the case and louvers.
            if(x is >=10 and <=21 && y is >=23 and <=34 && (ink&0xffffff)==0x1a202c)return -1.5f;
            if(x is >=15 and <=27 && y is >=4 and <=12 && r<102 && g<94 && b<78)return -.95f;
            if(x is >=3 and <=29 && y>=35 && g>r+18 && g>b+3)return .55f;
            return 0;
        }
        bool van=design==Design.MapMarketVan;
        int glass=van?73:57;
        if(y>=glass-3 && y<=glass+14 && x is >=9 and <=55 && g>r+23 && b>=g-12)return -1.4f;
        if(y>=glass+38 && y<=glass+46 && x is (>=8 and <=21 or >=43 and <=55) &&
            g>r+24 && b>r+35)return .75f;
        if(y>=glass+44 && y<=glass+49 && x is >=22 and <=42 && r<108 && g<123 && b<128)return -.65f;
        if(!van && x is >=12 and <=52 && y is >=20 and <=42 &&
            (ink&0xffffff) is 0x223872 or 0x4160ad)return -.52f;
        return 0;
    }

    internal static bool GroundPlant(Design d)=>d is Design.TownBloom or Design.TownLeaves or Design.TownFlowerCluster or Design.TownSeed;

    internal static bool Fitted(Design d)=>d is Design.MapTownSlide or Design.TownTrough or Design.TownPlantedBox or
        Design.TownPots or Design.TownPicnicPot or
        Design.TownBridge or Design.MapCommunityHall or Design.TownPot or
        Design.TownRight or Design.TownCoping or Design.MapSaloon or
        Design.TownBird or Design.TownRound or Design.TownDesk or Design.TownTimber or Design.TownTimberPost or
        Design.MapClinicShops;

    internal static Structure Attach(Structure shape,Design d,Func<int,int,uint> pixel)
    {
        int w=shape.Width,h=shape.Height;
        if(d==Design.TownPots && w==48 && h==48)return Builder.TownSeasonalDisplay(shape,pixel);
        bool bridge=d==Design.TownBridge && w==128 && h==32;
        bool curb=d==Design.TownCoping && w==48 && h==16;
        bool rider=d==Design.TownBird && w==32 && h==32;
        bool litter=d==Design.TownRound && w==16 && h==16;
        bool post=d==Design.TownTimberPost && w==16 && h==16;
        var faces=bridge || curb || rider || litter || post
            ?new List<Facet>():new List<Facet>(shape.WorldFaces);
        var added=new Builder();
        int rear=shape.RearDepth;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && (pixel(x,y)>>24)>=128;

        if(post)
        {
            // The two log stamps start a pixel apart. Read the center
            // from their solid wood at mid-height after removing sand.
            int left=0,right=w;
            while(left<w && !Ink(left,6))left++;
            while(right>left && !Ink(right-1,6))right--;
            if(right-left!=13)return shape;
            added.TimberPost((left+right)*.5f);
        }
        else if(d==Design.MapClinicShops && w==239 && h==163)
        {
            added.ClinicBalconyPlant(pixel);
        }
        else if(rider)
        {
            added.TownRider(Ink,pixel);
        }
        else if(litter)
        {
            added.TownDebris(Ink,pixel);
        }
        else if(curb)
        {
            var outline=new (int Start,int End)[w];
            for(int x=0;x<w;x++)
            {
                int first=0,last=h;
                while(first<h && !Ink(x,first))first++;
                while(last>first && !Ink(x,last-1))last--;
                outline[x]=(first,last);
            }
            added.TownCurb(outline);
        }
        else if(d==Design.TownRight && w==16)
        {
            // A long thin side strip and a front cap can share the same
            // sprite. The cap only exists where its left-hand ink shows.
            var front=new (int Start,int End)[8];
            for(int x=0;x<front.Length;x++)
            {
                int first=0,last=h;
                while(first<h && !Ink(x,first))first++;
                while(last>first && !Ink(x,last-1))last--;
                front[x]=(first,last);
            }
            added.SideFenceCap(front,h,shape.RearDepth);
        }
        else if(bridge)
        {
            // Read both contours of the assembled native course, including
            // the missing two atlas columns between 974 and 977. The rise
            // under the span is measured from the last painted pixel.
            int[] foot=new int[w],cap=new int[w];
            for(int x=0;x<w;x++)
            {
                int bottom=h,top=0;
                while(bottom>0 && !Ink(x,bottom-1))bottom--;
                while(top<bottom && !Ink(x,top))top++;
                foot[x]=h-bottom;cap[x]=h-top;
            }
            added.ArchStones(foot,cap);
        }
        else
        {
            if(d==Design.TownTimber && w==64 && h==64)
            {
                // Spring, summer and fall paint two rooted tufts here.
                // The winter tile uses the same wood without any blades.
                foreach(var (left,right) in new[]{(10,24),(34,46)})
                {
                    bool Sprig(int x,int y)
                    {
                        if(x<left || x>=right || y is <16 or >24 || !Ink(x,y))return false;
                        uint c=pixel(x,y);
                        return (c&0xffffff) is
                            0x443b36 or 0x3a5d0e or 0x308532 or
                            0x224e4c or 0x347a50 or 0x02d08f or
                            0x1c3070 or 0x3c59c4 or 0x2ca3f7 or 0x464a9e or 0x337de0;
                    }
                    int toe=25;
                    while(toe>16 && !Enumerable.Range(left,right-left).Any(x=>Sprig(x,toe-1)))toe--;
                    if(toe==16)continue;
                    float root=(float)Enumerable.Range(left,right-left).Where(x=>Sprig(x,toe-1))
                        .Average(x=>x+.5);
                    rear=Math.Max(rear,added.AppendGrowth(w,h,Sprig,root,toe,0));
                }
            }
            if(d==Design.MapCommunityHall && w==192 && h==160)
            {
                // The two wings have shorter bases at their edges.
                // Seat each solid section at the last opaque row of
                // the native siding, without filling across the stair.
                int ToeDepth(int x)
                {
                    if(x is >=68 and <124)return -1;
                    for(int y=h-1;y>=h-9;y--)
                        if(Ink(x,y))return h-y-1;
                    return -1;
                }
                for(int x=3;x<w-2;)
                {
                    int front=ToeDepth(x);
                    if(front<0){x++;continue;}
                    int left=x++;
                    while(x<w-2 && ToeDepth(x)==front)x++;
                    added.TownHallPlinth(left,x,front);
                }
                added.TownHallClock(pixel);
            }
            // The fully snow-covered right board has no potted plant.
            bool displayPlant=false;
            if(d==Design.TownDesk && w==64 && h==64)
            {
                for(int y=24;y<38 && !displayPlant;y++)
                for(int x=48;x<62 && !displayPlant;x++)
                {
                    uint c=pixel(x,y);
                    int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                    displayPlant=(c>>24)>=128 && g>r+18 && g>b+18;
                }
                if(displayPlant)added.DisplayPlant();
            }
            if(d==Design.TownPot && w==16 && h==32)
            {
                bool Leaves(int x,int y)=>Ink(x,y) && y<28 &&
                    (y<17 || (pixel(x,y)&0xffffff) is not
                        (0x1f2437 or 0x1f2767 or 0x11358a or 0x0e58ad or 0x1f2657 or 0x152f6e));
                rear=Math.Max(rear,added.AppendGrowth(w,h,Leaves,7.75f,22,5.55f));
            }
            if(d==Design.TownPlantedBox && w==16 && h==32)
            {
                if(SnowAbove(22))added.BluePotSnow(Ink(0,16) && Ink(15,16));
                else
                {
                    bool Growth(int x,int y)
                    {
                        if(y>=24 || !Ink(x,y))return false;
                        uint c=pixel(x,y);
                        int red=(int)(c&255),green=(int)(c>>8&255),blue=(int)(c>>16&255);
                        // Ceramic starts near row 17 and carries the
                        // blue-green tones absent from the planted stems.
                        return y<17 || !(blue>=green && green>red+10) &&
                            (c&0xffffff) is not (0x1f2437 or 0x263344 or 0x1e2f49);
                    }
                    rear=Math.Max(rear,added.AppendGrowth(w,h,Growth,8,23,4.75f));
                }
            }
            if(d==Design.TownTrough && w==16 && h==16 && SnowAbove(8))added.BluePotSnow();
            if(d==Design.TownPicnicPot && w==16 && h==32)
            {
                if(SnowAbove(10))added.PicnicSnow();
                else
                {
                    // One stamp has a vine in warm weather and red
                    // mushrooms in fall. The other is an empty vessel.
                    bool Growth(int x,int y)=>y<15 && Ink(x,y) &&
                        (pixel(x,y)&0xffffff) is not (0x072851 or 0x273169 or 0x234089 or
                            0x2556aa or 0x0071cd or 0x0f1b1f or 0x0b0e13);
                    rear=Math.Max(rear,added.AppendGrowth(w,h,Growth,8.05f,9,12.05f));
                }
            }
            bool SnowAbove(int lastRow)
            {
                int white=0;
                for(int y=0;y<lastRow;y++)
                for(int x=3;x<13;x++)
                {
                    uint c=pixel(x,y);
                    if((c>>24)>=128 && (c&255)>230 && (c>>8&255)>239 && (c>>16&255)>240)white++;
                }
                return white>=16;
            }
            // Merge contiguous pixels along a row. A transparent gap
            // divides the actual geometry and the shadow-casting surface.
            float Depth(int x,int y)
            {
                if(!Ink(x,y))return -1;
                uint c=pixel(x,y);
                int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
                bool green=g>r+8 && g>b-18;
                switch(d)
                {
                    case Design.MapTownSlide:
                        // The climbing holds are the warm, purple and
                        // green islands on the blue vertical panel.
                        return x is >=2 and <30 && y is >=34 and <79 &&
                            (r>g+15 || g>b+14 || r>70 && b>g+24)?1:-1;
                    case Design.TownDesk:
                        // Match the green leaves and blue flowers on the
                        // right-hand counter. Their pot remains seated.
                        return displayPlant && x>=48 && y is >=24 and <38 &&
                            (green || b>r+17 && b>g+8)?14.25f:-1;
                    case Design.MapSaloon:
                        // The end trim and ivy extend past the wall
                        // at the left foot. Keep their painted edge.
                        return h==144 && x<4 && y>=87?0:-1;
                    case Design.MapCommunityHall:
                        // Only the inset maroon panes, leaving the mullions,
                        // vertical posts, climbing ivy and lintel intact.
                        return h==160 && y is >=103 and <=130 &&
                            (x is >=32 and <49 or >=148 and <166) &&
                            r<92 && g<32 && b<42 && r>g+15 ?18:-1;
                }
                return -1;
            }
            for(int y=0;y<h;y++)
            for(int x=0;x<w;)
            {
                float depth=Depth(x,y);
                if(depth<0){x++;continue;}
                int l=x++;
                while(x<w && Depth(x,y)==depth)x++;
                float back=Math.Min(shape.RearDepth,depth+(d==Design.MapTownSlide?2:1.5f));
                added.PaintedStrip(l,x,depth,back,h-y);
            }
        }
        added.AppendTown(faces,d!=Design.MapTownSlide);
        return faces.Count==0?shape:new Structure(faces.ToArray(),w,h,rear,true,separateShadowParts:true);
    }
}

internal sealed partial class Builder
{
    internal void ClinicBalconyPlant(Func<int,int,uint> pixel)
    {
        const int w=239,h=163,first=91,last=106;
        bool Leaf(int x,int y)
        {
            if(x is <166 or >=178 || y>=7)return false;
            uint c=pixel(x,y+first);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return c>>24>=128 && g>=r+16 && g>=b+8;
        }
        bool Pot(int x,int y)
        {
            if(x is <169 or >=178 || y<2)return false;
            uint c=pixel(x,y+first);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return c>>24>=128 && r>=g+20 && r>=b+18;
        }
        AppendPaintedVolume(w,last-first,Leaf,(x,y,neighbors)=>
        {
            float z=61.1f+(7-y)*.78f+(neighbors-1)*.12f;
            return (z,z-.42f);
        },compact:true,origin:last-h);
        AppendPaintedVolume(w,last-first,Pot,(x,y,_)=>
        {
            float span=(x-173.5f)/4.5f;
            float round=1.7f*MathF.Sqrt(Math.Max(0,1-span*span));
            float z=h-first-y-5.4f;
            return (Math.Max(53.55f,z+round),Math.Max(53.55f,z-round));
        },compact:true,origin:last-h);
    }

    internal void TownHallClock(Func<int,int,uint> pixel)
    {
        const int w=192,h=160,top=74,end=101,left=79,right=113;
        var dial=new (int Left,int Right)[end-top];
        for(int y=top;y<end;y++)
        {
            int start=right,stop=left;
            for(int x=left;x<right;x++)
                if(ClockFace(pixel(x,y)))
                {
                    start=Math.Min(start,x);
                    stop=x+1;
                }
            dial[y-top]=(start,stop);
        }
        // The light face traces the painted dial. Include the dark and
        // copper bezel in the immediately adjacent rows and columns,
        // without pulling the broad wooden pediment off the siding.
        bool Rim(int x,int y)
        {
            if(x<left || x>=right || y<top || y>=end)return false;
            uint c=pixel(x,y);
            if(c>>24<128)return false;
            if(ClockFace(c))return true;
            if((c&0xffffff) is not (0x1a3e99 or 0x0b1143))return false;
            for(int row=Math.Max(top,y-2);row<=Math.Min(end-1,y+2);row++)
            {
                var (a,b)=dial[row-top];
                if(a<b && x>=a-2 && x<b+2)return true;
            }
            return false;
        }
        AppendPaintedVolume(w,h,Rim,(x,y,neighbors)=>
        {
            bool inset=x is >=85 and <=106 && y is >=78 and <=97 && neighbors==4;
            float z=h-y-(inset?9.4f:8.55f);
            return (z,h-y-11.35f);
        },compact:true);

        static bool ClockFace(uint c)=>(c>>24)>=128 &&
            (c&0xffffff) is 0xf5ffff or 0x96a5cd;
    }

    internal void TownHallPlinth(int left,int right,int front)
    {
        Box(left,right,front,12,0,9.2f);
    }

    internal void PaintedStrip(int left,int right,float near,float far,int row)
    {
        if(far<=near || row<=near)return;
        Box(left,right,near,far,MathF.Max(0,row-1-near),row-near);
    }

    internal void TownRider(Func<int,int,bool> ink,Func<int,int,uint> pixel)
    {
        const int size=32;
        // The loaded palette separates the narrow blue tail and amber
        // bill from the thick purple body, including the two tail tips
        // that extend past the body in the last painted tail rows.
        bool Tail(int x,int y)
        {
            if(x<18 || y>=23 || y<8)return false;
            uint c=pixel(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return b>r+35 && g>r+10 || x>=24 && b>r+24;
        }
        bool Bill(int x,int y)
        {
            if(x>=9 || y is <9 or >15)return false;
            uint c=pixel(x,y);
            return (c&255)>(c>>16&255)+28;
        }
        RiderSection((x,y)=>ink(x,y) && y<24 && !Tail(x,y) && !Bill(x,y),4.4f,2.7f);
        RiderSection((x,y)=>ink(x,y) && Bill(x,y),3.9f,1.25f);
        RiderSection((x,y)=>ink(x,y) && Tail(x,y),4.15f,1.1f);

        int left=size,right=0,top=size,bottom=0;
        for(int y=24;y<size;y++)
        for(int x=11;x<=21;x++)
        {
            if(!ink(x,y))continue;
            left=Math.Min(left,x);
            right=Math.Max(right,x+1);
            top=Math.Min(top,y);
            bottom=Math.Max(bottom,y+1);
        }
        if(right-left<2)return;
        // Fit the two painted silver turns and their dark foot in the
        // native camera, preserving a continuous wire and a hollow axis.
        float center=(left+right)*.5f-.024f,radius=(right-left)*.5f-.528f;
        float lowest=Math.Max(.9f,size-bottom-.059f);
        float highest=Math.Max(lowest+.9f,size-top-1.79f);
        Turn(center,2.1f,radius*.90f,1.24f,16,(0,.90f),(.64f,1),(1.15f,.88f));
        Vector3 Coil(float t)
        {
            float angle=t*MathF.Tau*2-.085f;
            float axial=t-.5f;
            return P(center-.275f*axial+(radius+.05f*axial)*MathF.Cos(angle),
                2.181f+1.339f*MathF.Sin(angle),lowest+(highest-lowest)*t);
        }
        const int segments=40;
        for(int j=0;j<segments;j++)TownRod(Coil(j/(float)segments),Coil((j+1f)/segments),.596f,.596f);
        Turn(center,3.381f,radius*.81f,1.22f,16,(highest-.65f,.93f),(highest+.15f,.82f));
    }

    void RiderSection(Func<int,int,bool> belongs,float centerDepth,float thickness)
    {
        const int size=32;
        var columns=new (int First,int End)[size];
        for(int x=0;x<size;x++)
        {
            int first=size,end=0;
            for(int y=0;y<24;y++)
                if(belongs(x,y)){first=Math.Min(first,y);end=y+1;}
            columns[x]=(first,end);
        }
        AppendPaintedVolume(size,size,belongs,(x,y,_)=>
        {
            var left=columns[Math.Max(0,x-1)];
            var right=columns[Math.Min(size-1,x)];
            if(left.End==0)left=right;
            if(right.End==0)right=left;
            float start=(left.First+right.First)*.5f,end=(left.End+right.End)*.5f;
            float t=Math.Clamp((2*y-start-end)/Math.Max(1,end-start),-1,1);
            float curve=thickness*MathF.Sqrt(Math.Max(.035f,1-t*t));
            float z=size-y-centerDepth;
            return(Math.Max(0,z+curve),Math.Max(0,z-curve));
        },compact:true);
    }

    internal static Structure TownGroundPlant(Design d,int w,int h,byte[] mask)
    {
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        int bottom=Array.FindLastIndex(mask,p=>p!=0);
        if(bottom<0)return new(Array.Empty<Facet>(),w,h,1);
        int toe=bottom/w+1;
        int left=0,right=w;
        while(left<w && !Ink(left,toe-1))left++;
        while(right>left && !Ink(right-1,toe-1))right--;
        float root=(left+right)*.5f;
        float soil=d==Design.TownFlowerCluster?7:0;
        int depth=d==Design.TownSeed?builder.AppendKernel(w,h,Ink,root,toe,Array.FindIndex(mask,p=>p!=0)/w):
            builder.AppendGrowth(w,h,Ink,root,toe,soil);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,depth,true,separateShadowParts:true){NativeContacts=true};
    }

    int AppendKernel(int w,int h,Func<int,int,bool> ink,float root,int toe,int top)
    {
        float radius=.5f;
        for(int y=top;y<toe;y++)
        for(int x=0;x<w;x++)
            if(ink(x,y))radius=Math.Max(radius,.5f+MathF.Abs(x+.5f-root));
        return AppendPaintedVolume(w,h,ink,(x,y,_) =>
        {
            // The dark pixels at both ends belong to the husk. The
            // lower point touches ground beneath the rounded kernel.
            float u=(x-root)/radius;
            float v=2f*(y-top)/(toe-top)-1;
            float round=MathF.Sqrt(Math.Max(0,1-u*u-v*v));
            float rise=toe-y;
            float front=Math.Min(rise,.48f*rise+1.65f*round);
            return(front,Math.Max(0,front-.28f-1.65f*round));
        },compact:true);
    }

    internal int AppendGrowth(int w,int h,Func<int,int,bool> ink,float root,float toe,float soil)
    {
        return AppendPaintedVolume(w,h,ink,Profile);

        (float Front,float Rear) Profile(int x,int y,int neighbors)
        {
            float rise=toe-y;
            float taper=Math.Clamp(rise*.5f,0,1);
            float spread=Math.Clamp(MathF.Abs(x-root)/8f,0,1);
            // The low outer tips bend away from the root, while broad
            // areas have more body than a one-pixel blade or petal edge.
            float rootZ=Math.Min(soil,h-y), floor=rise>=0?rootZ:0;
            float z=Math.Clamp(rootZ+rise*(.88f-.23f*spread)+Math.Max(neighbors-1,0)*.19f*taper,floor,h-y);
            return (z,Math.Max(floor,z-(.23f+.10f*neighbors)*Math.Max(.33f,taper)));
        }
    }

    int AppendPaintedVolume(int w,int h,Func<int,int,bool> ink,
        Func<int,int,int,(float Front,float Rear)> profile,bool compact=false,int origin=0)
    {
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && ink(x,y);
        int depth=1;
        int stride=w+1;
        var frontDepth=new float[stride*(h+1)];
        var rearDepth=new float[frontDepth.Length];
        for(int y=0;y<=h;y++)
        for(int x=0;x<=w;x++)
        {
            int neighbors=(Ink(x-1,y-1)?1:0)+(Ink(x,y-1)?1:0)+(Ink(x-1,y)?1:0)+(Ink(x,y)?1:0);
            if(neighbors==0)continue;
            var (z,baseZ)=profile(x,y,neighbors);
            int i=y*stride+x;
            frontDepth[i]=z;
            rearDepth[i]=baseZ;
            depth=Math.Max(depth,(int)MathF.Ceiling(h-y-origin-baseZ));
        }
        if(compact)
        {
            MergeFenceFaces(w,h,Ink,frontDepth,rearDepth,origin);
            return depth;
        }
        Vector3 At(int x,int y,float[] profileZ)=>ArtCamera.Surface(x,y-h+origin,profileZ[y*stride+x]);
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!Ink(x,y))continue;
            var a=At(x,y,frontDepth);var b=At(x+1,y,frontDepth);
            var c=At(x+1,y+1,frontDepth);var e=At(x,y+1,frontDepth);
            var ar=At(x,y,rearDepth);var br=At(x+1,y,rearDepth);
            var cr=At(x+1,y+1,rearDepth);var er=At(x,y+1,rearDepth);
            Quad(a,b,c,e,Vector3.UnitY+Vector3.UnitZ);
            Quad(ar,er,cr,br,-Vector3.UnitY-Vector3.UnitZ);
            if(!Ink(x,y-1))Quad(ar,br,b,a,-Vector3.UnitY);
            if(!Ink(x+1,y))Quad(br,cr,c,b,Vector3.UnitX);
            if(!Ink(x,y+1))Quad(cr,er,e,c,Vector3.UnitY);
            if(!Ink(x-1,y))Quad(er,ar,a,e,-Vector3.UnitX);
        }
        return depth;
    }

    internal void TownDebris(Func<int,int,bool> ink,Func<int,int,uint> pixel)
    {
        // Tile 47 contains a hollow silver part and a low red scrap.
        // Both taper to the path in the native projection. A transparent
        // slot in the silver edge stays open in the physical mesh.
        int Part(int x,int y)
        {
            if(!ink(x,y))return 0;
            uint color=pixel(x,y);
            return (color&255)>(color>>8&255)+15?2:1;
        }
        Vector3 Surface(int x,int row,int part,bool back=false)
        {
            float z=part==1
                ?Math.Clamp(5.8f-.49f*(row-3)-.09f*(x-7),.8f,6.3f)
                :Math.Clamp(1.35f-.16f*(row-9)+.05f*(x-10),.38f,1.65f);
            if(back)z=MathF.Max(0,z-(part==1?1.4f:.45f));
            return ArtCamera.Surface(x,row-16,z);
        }
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            int part=Part(x,y);
            if(part==0)continue;
            var a=Surface(x,y,part);var b=Surface(x+1,y,part);
            var c=Surface(x+1,y+1,part);var d=Surface(x,y+1,part);
            var e=Surface(x,y,part,true);var f=Surface(x+1,y,part,true);
            var g=Surface(x+1,y+1,part,true);var h=Surface(x,y+1,part,true);
            Quad(a,b,c,d,Vector3.UnitY+Vector3.UnitZ);
            Quad(e,h,g,f,-Vector3.UnitY-Vector3.UnitZ);
            if(Part(x-1,y)!=part)Quad(a,d,h,e,-Vector3.UnitX);
            if(Part(x+1,y)!=part)Quad(b,f,g,c,Vector3.UnitX);
            if(Part(x,y-1)!=part)Quad(a,e,f,b,-Vector3.UnitY);
            if(Part(x,y+1)!=part)Quad(d,c,g,h,Vector3.UnitY);
        }
    }

    internal void SideFenceCap((int Start,int End)[] columns,int height,int depth)
    {
        for(int x=0;x<columns.Length;x++)
        {
            var (start,end)=columns[x];
            if(end-start<2)continue;
            float front=Math.Clamp(height-end,0,Math.Max(0,depth-2.2f));
            float rear=Math.Min(depth,front+3.1f);
            float top=Math.Clamp(height-start-rear,.5f,height-front);
            Box(x,x+1,front,rear,0,top);
        }
    }

    internal void TownCurb((int Start,int End)[] columns)
    {
        (float Near,float Far,float Rise) Course((int Start,int End) painted)
        {
            float front=16-painted.End;
            float rise=Math.Clamp((painted.End-painted.Start)*.54f,.6f,3.45f);
            return(front,Math.Max(front+.25f,16-painted.Start-rise),rise);
        }
        for(int x=0;x<columns.Length;x++)
        {
            var cut=columns[x];
            if(cut.End<=cut.Start)continue;
            var (near,far,rise)=Course(cut);
            var a=P(x,near,0);var b=P(x+1,near,0);
            var c=P(x+1,far,0);var d=P(x,far,0);
            var z=Vector3.UnitZ*rise;
            Quad(a,b,b+z,a+z,Vector3.UnitY);
            Quad(c,d,d+z,c+z,-Vector3.UnitY);
            Quad(a+z,b+z,c+z,d+z,Vector3.UnitZ);
            Quad(a,d,c,b,-Vector3.UnitZ);
            Quad(a,a+z,d+z,d,-Vector3.UnitX);
            Quad(b,c,c+z,b+z,Vector3.UnitX);
        }
    }

    internal void ShapedTownPebble((int Top,int End)[] columns)
    {
        // Extract the two visible edges. From the toe to the crown,
        // raise the profile by the measured column length. The cap is
        // consequently low at the skinny ends and high in the center.
        (float Top,float Toe,float Rise) Slice(int x)
        {
            var a=x>0?columns[x-1]:(Top:16,End:0);
            var b=x<columns.Length?columns[x]:(Top:16,End:0);
            float top,edge;
            if(a.End==0 || b.End==0)
            {
                var near=a.End>0?a:b;
                top=edge=(near.Top+near.End)*.5f;
            }
            else
            {
                top=(a.Top+b.Top)*.5f;
                edge=(a.End+b.End)*.5f;
            }
            return(top,edge,MathF.Min(3.5f,(edge-top)*.44f));
        }
        (Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 E) Section(int x)
        {
            var (top,toe,rise)=Slice(x);
            float ridge=(top+toe)*.5f;
            return(P(x,16-toe,0),P(x,16-ridge-rise,rise),
                P(x,16-top-rise*.32f,rise*.32f),P(x,16-top-rise*.32f,0),P(x,16-ridge-rise,0));
        }
        for(int x=0;x<columns.Length;x++)
        {
            if(columns[x].End==0)continue;
            var (a,b,c,d,e)=Section(x);
            var (r,s,t,u,v)=Section(x+1);
            Quad(a,r,s,b,Vector3.UnitZ);
            Quad(b,s,t,c,Vector3.UnitZ);
            Quad(c,t,u,d,-Vector3.UnitY);
            Quad(a,e,v,r,-Vector3.UnitZ);
            Quad(e,d,u,v,-Vector3.UnitZ);
        }
    }

    internal void CutTownStump(int[] toes)
    {
        const float trunkX=8.65f,trunkDepth=5.75f;
        Turn(trunkX,trunkDepth,3.95f,2.65f,24,
            (0,.97f),(3.5f,1.08f),(7,.91f),(15.75f,1.02f),(16.25f,.98f));
        var shoulder=P(trunkX,trunkDepth,5.5f);
        var foot=P(trunkX,trunkDepth,0);
        float Edge(int column)
        {
            int a=column>0?toes[column-1]:0,b=column<toes.Length?toes[column]:0;
            return 32-(a==0?b:b==0?a:Math.Min(a,b));
        }
        for(int x=0;x<toes.Length;x++)
        {
            if(toes[x]==0)continue;
            var a=P(x,Edge(x),0);var b=P(x+1,Edge(x+1),0);
            Tri(shoulder,a,b,Vector3.UnitZ);
            Tri(foot,b,a,-Vector3.UnitZ);
            if(x==0 || toes[x-1]==0)Tri(foot,a,shoulder,-Vector3.UnitX);
            if(x+1==toes.Length || toes[x+1]==0)Tri(foot,shoulder,b,Vector3.UnitX);
        }
        // The two higher lobes in tile 129 are rear root toes, not
        // branches suspended at the elevation of the cut surface.
        RootLobe(P(7,6,9.2f),2.9f,11.9f,3.4f);
        RootLobe(P(10,5.7f,9),13.55f,11.6f,4.2f);
        RootLobe(P(7.4f,5.75f,7.75f),2f,7.7f,3.3f);
        RootLobe(P(9.8f,5.6f,7.65f),14.1f,6.7f,3.3f);

        void RootLobe(Vector3 crest,float x,float depth,float width)
        {
            var a=P(x-width*.55f,depth,0);
            var b=P(x+width*.55f,depth+1.45f,0);
            var c=P(x+width*.48f,depth-1.9f,0);
            Tri(crest,a,b,Vector3.UnitZ);
            Tri(crest,b,c,Vector3.UnitZ);
            Tri(crest,c,a,Vector3.UnitZ);
            Tri(a,c,b,-Vector3.UnitZ);
        }
    }

    internal static Structure FitLooseTownFixtures(Design design,byte[] mask,Func<int,int,uint> pixel)
    {
        int w=design==Design.TownBrokenFence?48:16,h=design==Design.TownBrokenFence?32:16;
        var b=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        if(design==Design.TownBrokenFence)
        {
            // Split the upright, projecting crossbar, two diagonal
            // braces and short loose boards at their actual paint breaks.
            int Piece(int x,int y)
            {
                if(!Ink(x,y))return 0;
                if(x<=24 && y is >=4 and <=12)return 1;
                if(x is >=2 and <=9)return 2;
                if(x>=21 && MathF.Abs(y-(8+.88f*(x-21)))<3.9f)return 3;
                if(x<23 && y<24 || x>=36 && y<25)return 4;
                return 5;
            }
            for(int part=1;part<=5;part++)
            {
                int current=part;
                b.AppendPaintedVolume(w,h,(x,y)=>Piece(x,y)==current,(x,y,_)=>
                {
                    float z=current switch
                    {
                        1=>h-y-3.4f,
                        2=>h-y-3.95f,
                        3=>h-y-4.1f,
                        4=>h-y-6.2f,
                        _=>MathF.Min(y<26?2.35f:1.25f,h-y-.35f)
                    };
                    return(Math.Max(0,z),Math.Max(0,z-(current==2?3.5f:current==5?1:2.3f)));
                },compact:true);
            }
        }
        else if(design==Design.TownClayPot)
        {
            bool Snow(int x,int y)=>(pixel(Math.Clamp(x,0,15),Math.Clamp(y,0,15))&0xffffff) is
                0xfbfbf9 or 0xffaa51 or 0xffd574;
            bool Mouth(int x,int y)=>x is >=4 and <=11 && y is >=3 and <=7 && !Snow(x,y);
            b.AppendPaintedVolume(w,h,Ink,(x,y,neighbors)=>
            {
                float z=y<=8?MathF.Min(h-y,Mouth(x,y)?3.1f:7.1f):MathF.Max(0,h-y-1);
                if(Snow(x,y) && y<8)z+=.25f*neighbors;
                return(z,Math.Max(0,z-(Mouth(x,y)?1:2.7f)));
            },compact:true);
        }
        else
        {
            bool Food(int x,int y)
            {
                uint c=pixel(Math.Clamp(x,0,15),Math.Clamp(y,0,15));
                return (c&255)>(c>>8&255)+28;
            }
            b.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
            {
                float z=MathF.Min(h-y,Food(x,y)?1.65f:3.15f);
                return(z,Math.Max(0,z-1.25f));
            },compact:true);
        }
        var faces=new List<Facet>();
        b.AppendTown(faces,true);
        var fitted=new Structure(faces.ToArray(),w,h,design==Design.TownBrokenFence?15:10,true,separateShadowParts:true);
        fitted.UsePaintedContacts();
        return fitted;
    }

    internal static Structure FitBridgeRail(byte[] mask,Func<int,int,uint> pixel)
    {
        const int w=128,h=16;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        var edge=new int[w];
        for(int x=0;x<w;x++)
        {
            // White or golden coping marks the corner of the near
            // face. Read the depth change through the end mitres too.
            edge[x]=7;
            for(int y=3;y<=8;y++)
                if(Ink(x,y) && TownDetails.BridgeCoping(pixel(x,y)))edge[x]=y+1;
        }
        builder.AppendPaintedVolume(w,h,Ink,(x,y,_)=>
        {
            float cap=(edge[Math.Max(0,x-1)]+edge[Math.Min(w-1,x)])*.5f;
            float top=Math.Clamp(h-Math.Max(y,cap)-.25f,0,h-y);
            return (top,Math.Max(0,top-(y<cap?1.85f:3.35f)));
        },compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        var mesh=new Structure(faces.ToArray(),w,h,10,true,separateShadowParts:true);
        mesh.UsePaintedContacts();
        return mesh;
    }

    internal void ArchStones(int[] foot,int[] cap)
    {
        // Connect the inside outline to a recessed underside. The light
        // cap is level, with cutbacks at the two angled bridge returns.
        for(int i=0;i<foot.Length;i++)
        {
            if(foot[i]>=cap[i] || cap[i]<2)continue;
            float x=i,r=i+1,edge=Math.Min(i,foot.Length-1-i);
            // The two end returns lose up to 12 rows of rear depth.
            // The bottom outline must stay at h-foot, even on the mitre.
            float back=Math.Clamp(cap[i]-16,1,12);
            float top=Math.Min(16,cap[i]-back);
            float left=i==0?foot[i]:(foot[i]+foot[i-1])*.5f;
            float right=i+1==foot.Length?foot[i]:(foot[i]+foot[i+1])*.5f;
            left=Math.Clamp(left,0,top);right=Math.Clamp(right,0,top);
            void Course(float l,float r,float lowLeft,float lowRight,bool leftEnd,bool rightEnd)
            {
                var a=P(l,0,lowLeft);var b=P(r,0,lowRight);
                var c=P(r,back,lowRight);var e=P(l,back,lowLeft);
                var u=P(l,0,top);var v=P(r,0,top);
                var s=P(r,back,top);var t=P(l,back,top);
                Quad(a,b,c,e,-Vector3.UnitZ);Quad(u,v,s,t,Vector3.UnitZ);
                Quad(a,b,v,u,Vector3.UnitY);Quad(e,c,s,t,-Vector3.UnitY);
                if(leftEnd)Quad(a,e,t,u,-Vector3.UnitX);
                if(rightEnd)Quad(b,c,s,v,Vector3.UnitX);
            }
            bool closesLeft=i==0 || cap[i-1]<cap[i],closesRight=i+1==foot.Length || cap[i+1]<cap[i];
            float measured=Math.Clamp(foot[i],0,top);
            // An arch toe can have one last painted ground pixel before
            // the opening rises. Retain its measured center while still
            // joining the two adjacent courses at their shared edge.
            if(MathF.Abs((left+right)*.5f-measured)>=.5f)
            {
                Course(x,x+.5f,left,measured,closesLeft,false);
                Course(x+.5f,r,measured,right,false,closesRight);
            }
            else Course(x,r,left,right,closesLeft,closesRight);
            float lip=Math.Min(4,Math.Min(edge,back-1));
            if(lip>0)Box(x,r,0,back-lip,top,top+lip);
        }
    }

    internal void AppendTown(List<Facet> target,bool casts)
    {
        for(int i=0;i<faces.Count;i++)
        {
            var (a,b,c,outside)=faces[i];
            var cross=Vector3.Cross(b-a,c-a);
            if(cross.LengthSquared()<1e-8f)continue;
            var n=Vector3.Normalize(cross);
            target.Add(new(a,b,c,Vector3.Dot(n,outside)<0?-n:n,casts && transparentFaces?.Contains(i)!=true));
        }
    }
}
