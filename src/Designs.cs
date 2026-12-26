namespace StardewPBR;

// Drawing families, independent of translated display names. Unknown
// placeables still receive a volume based on their measured proportions.
internal enum Design
{
    None, House, Cottage, Manor, Cabin, Lodge, Trailer, Barn, LargeBarn, DeluxeBarn,
    Coop, BigCoop, DeluxeCoop, Shed, BigShed, Greenhouse, Stable, Silo, Mill, Hutch,
    Clock, Hut, Pond, Well, Obelisk, Bowl, Bin, Mailbox,
    Chest, Drum, Kiln, Jar, Pot, Hive, Press, Loom, Trough, Bench, Arcade,
    Post, Lamp, Sign, Scarecrow, Brazier, Hopper, Furnace, Smoker, Solar,
    Machine, Box, Vase, Plant, Log, Figure, Rod, Pedestal, Anvil, Flat, Sprinkler, Fence, Tapper, Cane, HookRight, Canes, RedCanes,
    MixedCanes, Spears, CheesePress, Textile, FancyTable, Chair, Door, DarkSign, Spout, Stool
}

internal static class Designs
{
    internal static bool FootprintMatches(float center,float width,float height,float delta,
        int tileX,int tilesWide,int tilesHigh) =>
        tilesWide>0 && tilesHigh>0 && delta<=.51f &&
        Math.Abs(center-tileX-tilesWide*.5f)<=.51f &&
        Math.Abs(width-tilesWide*16)<=16 && height>=tilesHigh*16;

    internal static Design Building(string asset,int frame=0) => asset switch
    {
        "houses" or "farmhouse" => frame>=288?Design.Manor:frame>=144?Design.Cottage:Design.House,
        "big barn"=>Design.LargeBarn, "deluxe barn"=>Design.DeluxeBarn, "barn"=>Design.Barn,
        "coop"=>Design.Coop, "big coop"=>Design.BigCoop, "deluxe coop"=>Design.DeluxeCoop,
        "stable"=>Design.Stable, "greenhouse"=>Design.Greenhouse,
        "shed"=>Design.Shed, "big shed"=>Design.BigShed, "silo"=>Design.Silo,
        "junimo hut"=>Design.Hut, "mill"=>Design.Mill, "gold clock"=>Design.Clock,
        "well"=>Design.Well, "shipping bin"=>Design.Bin, "fish pond"=>Design.Pond,
        "slime hutch"=>Design.Hutch, "mailbox"=>Design.Mailbox,
        "log cabin" or "neighbor cabin"=>Design.Lodge, "trailer cabin"=>Design.Trailer,
        _ when asset.EndsWith("pet bowl",StringComparison.Ordinal)=>Design.Bowl,
        _ when asset.EndsWith("obelisk",StringComparison.Ordinal)=>Design.Obelisk,
        _ when asset.EndsWith("cabin",StringComparison.Ordinal)=>Design.Cabin,
        _=>Design.Shed
    };

    // Sprite indices are also available during a draw with no object lookup
    // (lids, animation frames, or the map renderer drawing tile fragments).
    internal static Design Craft(int index,string? name=null,bool chest=false)
    {
        if(chest)return Design.Chest;
        return name switch
        {
            "Bee House"=>Design.Hive, "Keg" or "Cask"=>Design.Drum,
            "Furnace" or "Heavy Furnace" or "Mini-Forge"=>Design.Furnace,
            "Charcoal Kiln"=>Design.Kiln, "Fish Smoker"=>Design.Smoker,
            "Preserves Jar" or "Mayonnaise Machine" or "Oil Maker"=>Design.Jar,
            "Cheese Press"=>Design.CheesePress, "Slime Egg-Press" or "Geode Crusher"=>Design.Press,
            "Loom"=>Design.Textile, "Sewing Machine"=>Design.Loom, "Auto-Petter"=>Design.Rod,
            "Lightning Rod"=>Design.Post, "Solar Panel"=>Design.Solar,
            "Scarecrow" or "Rarecrow" or "Deluxe Scarecrow"=>Design.Scarecrow,
            "Garden Pot"=>Design.Pot, "Workbench"=>Design.Bench,
            "Dark Sign"=>Design.DarkSign, "Wood Sign" or "Stone Sign" or "Text Sign"=>Design.Sign,
            "Mini-Shipping Bin"=>Design.Bin, "Bait Maker" or "Worm Bin" or "Deluxe Worm Bin"=>Design.Trough,
            "Dehydrator" or "Recycling Machine" or "Seed Maker" or "Crystalarium"=>Design.Machine,
            "Wood Chipper" or "Hopper" or "Bone Mill" or "Deconstructor"=>Design.Hopper,
            "Iridium Sprinkler" or "Quality Sprinkler" or "Sprinkler"=>Design.Sprinkler,
            "Torch"=>Design.Post, "Anvil"=>Design.Anvil,
            _=>index switch
            {
                >=0 and <=7 or >=184 and <=207 or 108 or 109 or 112=>Design.Plant,
                8 or 110 or 113 or 126 or >=136 and <=140 or 167=>Design.Scarecrow,
                40=>Design.Cane, 44=>Design.HookRight, 41=>Design.Canes, 42=>Design.MixedCanes,
                43=>Design.RedCanes, 76=>Design.Spears, 82=>Design.Door, 105 or 264=>Design.Tapper,
                9 or 72=>Design.Post, 10 or 11=>Design.Hive,
                12 or 118 or 120 or 122 or 124 or 163 or 262=>Design.Drum, 174=>Design.Spout,
                13 or 14 or 288 or 289 or 294 or 295=>Design.Furnace,
                15 or 19 or 24 or 96 or 97 or 98 or 101 or 156 or 254=>Design.Jar,
                16=>Design.CheesePress, 158 or 182=>Design.Press, 17 or 18=>Design.Textile, 247=>Design.Loom,
                20 or 21 or 25 or 104 or 165 or 209 or 239 or 246 or 286=>Design.Machine,
                22 or 23 or 26 or 66 or 208=>Design.Bench, 67=>Design.Stool, 27=>Design.Chair, 65=>Design.FancyTable,
                29 or 238=>Design.Obelisk, 35 or 46 or 283=>Design.Log,
                37 or 38 or 281=>Design.Sign, 39=>Design.DarkSign, 62=>Design.Pot,
                68=>Design.Clock, 71 or 128 or 45=>Design.Flat,
                74 or >=143 and <=151 or 278=>Design.Brazier, 75 or 89 or 111=>Design.Vase,
                90 or 211 or 212 or 213 or 265 or 275=>Design.Hopper,
                99 or 154 or 285 or 298=>Design.Trough, 114 or 115=>Design.Kiln,
                >=130 and <=135 or >=232 and <=237 or >=256 and <=261 or >=304 and <=351=>Design.Chest,
                141 or 142 or 159 or 219=>Design.Arcade, 152 or 153=>Design.Lamp,
                221=>Design.Pedestal, 231=>Design.Solar, 248=>Design.Bin, 272 or 273 or 274=>Design.Rod,
                293=>Design.Anvil, 296 or 297=>Design.Smoker,
                64 or 79 or 80 or 81 or 117 or 119 or 121 or 123 or 125 or 175 or 216 or 263=>Design.Box,
                _=>Design.Figure
            }
        };
    }

    internal static Design Small(string? name) => name switch
    {
        "Sprinkler" or "Quality Sprinkler" or "Iridium Sprinkler"=>Design.Sprinkler,
        "Drum Block" or "Flute Block"=>Design.Box, "Crab Pot"=>Design.Trough,
        "Torch"=>Design.Post, _=>Design.None
    };

    internal static int Depth(Design design,int w,int h,int footprint)
    {
        float size=design switch
        {
            Design.Pond or Design.Bowl=>h*.83f, Design.Bin=>h*.56f,
            Design.Post or Design.Lamp or Design.Rod or Design.Cane or Design.Canes=>Math.Min(w*.46f,h*.22f),
            Design.Figure or Design.Tapper or Design.Plant or Design.Brazier or Design.Sprinkler=>h*.27f,
            Design.Jar or Design.Vase=>h*.32f,
            Design.Sign or Design.Scarecrow or Design.Solar=>h*.22f,
            Design.Pot or Design.Stool=>h*.28f,
            Design.Fence or Design.DarkSign=>w*.26f,
            Design.Spears or Design.Door=>w*.21f,
            Design.CheesePress or Design.Textile or Design.FancyTable=>h*.32f,
            Design.HookRight or Design.RedCanes or Design.MixedCanes=>w*.32f,
            Design.Flat=>h*.65f,
            _=>footprint>0?footprint:Math.Min(w,h*.48f)
        };
        return Math.Clamp((int)MathF.Round(size),1,Math.Max(1,(int)(h*.84f)));
    }
}

internal sealed partial class Builder
{
    void Build(Design shape)
    {
        // The facade is recessed behind the drip edge. Projecting jambs,
        // sills and lintels need actual returns where they meet the wall.
        void Entry(float x,float width,float z,float wall=7)
        {
            float l=x-width/2,r=x+width/2;
            Box(l,r,0,wall+1,0,5);
            Box(l+1,r-1,wall*.48f,wall+1,4,z);
            Box(l,l+2.4f,0,wall+1,5,z);
            Box(r-2.4f,r,0,wall+1,5,z);
            Box(l-1,r+1,0,wall+1,z,z+4);
            if(width>27)Box(x-.8f,x+.8f,.6f,wall,4,z);
        }
        void Window(float center,float width,float bottom,float top,float wall)
        {
            float l=center-width*.5f,r=center+width*.5f;
            Box(l-1,r+1,Math.Max(0,wall-4),wall+1,bottom-2,bottom+1);
            Box(l,r,wall-3,wall+1,top,top+2);
            foreach(float x in new[]{l,center-.6f,r-1.2f})Box(x,x+1.2f,wall-2.5f,wall+1,bottom,top);
            Box(l,r,wall-2.5f,wall+1,(bottom+top)*.5f,(bottom+top)*.5f+1.5f);
        }
        void Chimney(float x)
        {
            Box(x-5,x+5,46,68,42,105);
            Box(x-6,x+6,44,70,102,109);
        }
        switch(shape)
        {
            case Design.House: case Design.Cottage: case Design.Manor:
            {
                bool large=shape==Design.Manor;
                float start=large?0:shape==Design.Cottage?16:30;
                float mid=(start+92)*.5f;
                // Recessed facade, wrap-around porch, lower side wing,
                // front-facing gable, rake overhang and brick chimney.
                Box(0,100,0,72,0,10);
                Box(0,100,8,70,8,16);
                if(!large)
                {
                    Box(0,start+5,22,78,14,49);
                    Across(0,start+6,48,(17,50),(77,61),(81,52));
                }
                float plateau=large?19:shape==Design.Cottage?7:1;
                Gable(25,96,10,3,20,100,6,(start,49),(mid-plateau,100),(mid+plateau,100),(94,49));
                Box(92,100,18,73,43,48);
                Box(96,99,18,23,10,44);
                if(large)
                {
                    // Dormers and a sloping canopy over the upper porch.
                    foreach(int x in new[]{38,60})
                        Roof(12,36,47,(x-9,65),(x,79),(x+9,65));
                    Across(16,85,37,(6,40),(27,46));
                }
                else Roof(11,31,36,(42,40),(59,61),(76,40));
                Chimney(78);
                Entry(56,16,38,25);
                Window(76,14,21,36,25);
                Window(large?32:shape==Design.Cottage?10:19,12,22,37,large?25:22);
                if(large)
                {
                    Window(38,12,50,63,12);Window(60,12,50,63,12);
                }
                else Window(59,10,43,52,11);
                Box(1,99,1,7,10,15);
                foreach(int x in new[]{3,36,88})
                    Box(x,x+2,2,7,14,23);
                Box(3,38,3,6,22,24);Box(88,98,3,6,22,24);
                break;
            }
            case Design.Cabin: case Design.Lodge:
                Gable(16,92,0,3,11,100,8,(0,52),(50,100),(100,52));
                Box(0,100,0,28,0,9);Chimney(shape==Design.Lodge?82:73);
                Entry(50,25,39,16);
                Window(20,16,16,32,16);Window(80,16,16,32,16);
                Window(50,12,56,69,11);
                break;
            case Design.Trailer:
                Box(0,100,0,90,0,11);
                Roof(10,94,9,(0,70),(9,85),(91,85),(100,70));
                Entry(37,18,39,10);Window(70,28,23,45,10);
                Box(68,74,50,58,85,120);Box(60,82,50,58,117,122);
                break;
            case Design.Barn: case Design.LargeBarn: case Design.DeluxeBarn:
            {
                float r=shape==Design.Barn?86:100;
                float mid=r*.5f;
                // Gambrel slopes turn twice. Keep both knees and the central ridge.
                float ridge=shape==Design.Barn?3:11;
                Gable(4,94,0,2,0,100,7,(0,39),(12,74),(mid-ridge,100),(mid+ridge,100),(r-12,74),(r,39));
                if(shape==Design.DeluxeBarn)
                {
                    Chimney(79);
                    Across(5,95,38,(0,41),(18,48));
                }
                if(r<100)Roof(5,73,0,(84,61),(100,48));
                Entry(shape==Design.Barn?55:71,32,33,5);
                Entry(20,16,32,5);
                Window(mid,14,56,68,4);
                // Project the hay-loft hood in front of the broad roof.
                Roof(0,10,68,(mid-13,70),(mid,81),(mid+13,70));
                Box(1,r-1,0,7,36,39);
                foreach(float x in new[]{3,r-6})Box(x,x+3,1,6,0,37);
                if(shape!=Design.Barn)
                    Box(34,37,1,6,0,37);
                break;
            }
            case Design.Coop: case Design.BigCoop: case Design.DeluxeCoop:
            {
                float end=shape==Design.Coop?67:shape==Design.BigCoop?83:100;
                float x=end*.5f;
                Gable(4,93,0,2,0,100,7,(0,53),(x-5,100),(x+5,100),(end,53));
                if(end<100)Roof(7,70,0,(end-2,63),(100,46));
                if(shape!=Design.Coop)Chimney(12);
                Entry(41,16,24,5);
                Entry(18,15,36,5);
                Window(x,11,59,71,4);
                Window(83,13,20,34,end==100?4:7);
                Box(0,end,0,5,45,48);
                break;
            }
            case Design.Shed: case Design.BigShed:
                if(shape==Design.BigShed)
                {
                    Chimney(75);
                    Across(2,98,32,(0,34),(14,42));
                    Box(3,6,0,7,0,34);Box(94,97,0,7,0,34);
                }
                Gable(6,92,0,3,0,100,7,(0,44),(47,100),(53,100),(100,44));
                Entry(50,23,33);
                Window(19,15,14,29,6);Window(81,15,14,29,6);
                Window(50,14,51,66,6);
                Box(0,100,0,6,37,40);
                break;
            case Design.Greenhouse:
                Roof(4,100,0,(0,55),(27,100),(73,100),(100,55));
                // A projecting vestibule and raised glazing ribs.
                for(int d=12;d<=96;d+=28)
                    Roof(d,d+2,54,(0,58),(27,103),(73,103),(100,58));
                Roof(3,36,0,(27,41),(50,78),(73,41));
                foreach(int x in new[]{2,14,26,72,84,96})
                    Box(x,x+1.5f,1,5,1,54);
                Box(1,99,1,5,26,28);
                Box(1,99,1,5,1,5);
                Eaves(0,34,4,(26,43),(50,81),(74,43));
                Entry(50,20,30,4);
                Window(50,11,43,57,3);
                break;
            case Design.Stable:
                foreach(int x in new[]{1,89})Box(x,x+10,0,97,0,61);
                Box(0,100,0,46,0,12);
                Box(1,99,87,96,0,54);
                Roof(0,100,51,(0,61),(84,100),(100,100));
                Box(10,90,1,11,44,52);
                Box(10,29,0,18,12,24);Box(72,90,0,18,12,24);
                Box(26,30,1,18,24,37);Box(70,74,1,18,24,37);
                break;
            case Design.Mill:
                Turn(37,50,37,50,16,(0,.96f),(9,1),(45,1),(50,.9f),(88,.48f),(100,.45f));
                Box(66,100,0,70,0,16);
                Across(66,100,15,(0,16),(70,22));
                Entry(37,17,19,5);
                Window(37,11,31,40,5);
                Box(25,49,25,78,89,100);
                break;
            case Design.Hutch:
                Box(0,100,4,99,0,78);
                foreach(int x in new[]{0,77}) {
                    Box(x,x+23,0,100,0,83);
                    Box(x,x+23,0,100,78,87);
                }
                for(int x=0;x<100;x+=16)Box(x,x+4,87,100,76,92);
                Box(42,58,60,100,75,100);
                Entry(50,27,45);
                Window(12,10,33,57,3);Window(88,10,33,57,3);
                break;
            case Design.Silo:
                Entry(51,23,17,6);
                foreach(int z in new[]{9,39,68})
                    Turn(50,50,50,50,24,(z,1),(z+1.6f,1));
                Turn(50,50,50,50,24,(0,1),(7,.96f),(72,.96f),(73,.98f),(75,1),(87,1),(97,.86f),(100,.57f));
                break;
            case Design.Obelisk:
                Turn(50,50,50,50,12,(0,1),(9,1),(12,.96f),(75,.96f),(77,1),(95,1),(100,.65f));
                break;
            case Design.Clock:
                Box(0,100,0,100,0,13);Box(1,99,1,72,13,51);
                Box(0,100,2,45,45,55);Box(13,87,14,86,55,96);
                Roof(10,89,91,(12,93),(30,100),(70,100),(88,93));break;
            case Design.Well:
                Turn(50,50,50,50,16,(0,1),(36,1),(48,1));
                Box(6,15,42,55,31,78);Box(85,94,42,55,31,78);
                Roof(8,94,68,(0,77),(45,100),(55,100),(100,77));break;
            case Design.Hut:
                Turn(50,50,50,50,12,(0,1),(38,1),(45,1),(70,.78f),(100,.33f));break;
            case Design.Pond:
                // The open basin belongs to the water, never a solid floor.
                Box(0,17,0,100,0,83);Box(83,100,0,100,0,83);
                Box(17,83,0,10,0,72);Box(17,83,91,100,0,82);
                foreach(int x in new[]{1,92})foreach(int d in new[]{1,92})Box(x,x+7,d,d+8,70,100);
                break;
            default: BuildItem(shape);break;
        }
    }
}

internal sealed partial class Builder
{
    void BuildItem(Design shape)
    {
        void RoundBody(params (float Z,float R)[] rings)=>Turn(50,50,50,50,12,rings);
        void Legs(float z)
        {
            foreach(int x in new[]{4,80})foreach(int d in new[]{2,77})Box(x,x+16,d,d+19,0,z);
        }
        switch(shape)
        {
            case Design.Cane:case Design.HookRight:case Design.Canes:case Design.RedCanes:case Design.MixedCanes:
                void Hook(float x,float w,float z,float d)
                {
                    Box(x,x+.36f*w,d,d+44,0,.87f*z);
                    Box(x+.65f*w,x+w,d,d+44,.56f*z,.85f*z);
                    Roof(d,d+44,.80f*z,(x,.84f*z),(x+w*.23f,z),(x+w*.78f,z),(x+w,.84f*z));
                }
                if(shape==Design.Cane)Hook(0,100,100,4);
                else if(shape==Design.HookRight)
                {
                    Box(61,100,4,48,0,87);Box(0,33,4,48,57,87);
                    Roof(4,48,80,(0,84),(24,100),(76,100),(100,84));
                }
                else
                {
                    bool red=shape==Design.RedCanes;
                    bool mixed=shape==Design.MixedCanes;
                    float x=red?50:0,y=red?0:50;
                    Box(x+(red?0:28),x+(red?22:50),44,74,0,90);
                    Box(x+(red?30:0),x+(red?50:20),44,74,67,90);
                    Roof(44,74,83,(x,87),(x+14,100),(x+36,100),(x+50,87));
                    Box(y+(red?26:0),y+(red?50:24),4,31,20,mixed?87:75);
                    Box(y+(red?0:27),y+(red?21:48),4,31,mixed?50:42,mixed?83:73);
                    Box(y+10,y+41,4,31,mixed?78:65,mixed?91:78);
                    Box(x,x+50,2,31,23,40);
                    Box(x+(red?29:0),x+(red?48:20),2,31,10,29);
                }
                break;
            case Design.Fence:
                Box(39,61,0,100,0,100);
                Box(0,100,22,78,62,83);Box(0,100,22,78,23,42);break;
            case Design.Chest:
                Box(3,97,1,99,0,60);
                Across(0,100,56,(0,63),(5,79),(15,90),(31,98),(50,100),
                    (69,98),(85,90),(95,79),(100,63));
                Box(40,60,0,6,37,71);break;
            case Design.Drum:
                RoundBody((0,.80f),(5,.94f),(13,.94f),(15,.88f),(44,1),(61,1),(85,.88f),(87,.94f),(96,.94f),(100,.77f));break;
            case Design.Tapper: case Design.Jar: case Design.Vase:
                RoundBody((0,.8f),(12,.94f),(31,1),(67,1),(79,.75f),(86,.67f),(87,.85f),(100,.85f));break;
            case Design.Kiln: case Design.Furnace:
                RoundBody((0,1),(48,1),(74,.81f),(83,.47f),(100,.47f));
                Box(21,79,0,25,0,35);break;
            case Design.Bowl:
                // Low stone apron and raised round rim.
                Roof(2,99,0,(0,8),(11,18),(90,18),(100,8));
                Turn(50,49,33,34,16,(15,.75f),(51,1),(67,1),(67,.78f),(45,.67f));
                break;
            case Design.Pot:case Design.Brazier:
                RoundBody((0,.74f),(12,.84f),(67,.95f),(68,1),(96,1),(100,.89f));break;
            case Design.Stool:
                Legs(58);RoundBody((6,.81f),(61,1),(94,1),(100,.83f));break;
            case Design.DarkSign:
                Box(0,100,0,100,24,100);Box(1,25,3,64,0,25);Box(75,99,3,64,0,25);break;
            case Design.Spout:
                RoundBody((0,.9f),(48,1),(56,.91f));Box(26,55,28,65,53,85);
                Box(45,94,37,63,75,87);Box(73,96,34,64,82,100);break;
            case Design.Hive:
                Legs(25);Box(9,91,6,94,22,72);
                Roof(0,100,66,(0,70),(50,100),(100,70));
                Box(25,75,0,12,31,38);break;
            case Design.Textile:
                // The loom's inclined warp sits between two narrow uprights.
                Box(14,84,7,93,0,16);
                Box(14,28,8,91,12,72);Box(76,90,8,91,12,72);
                Across(22,77,13,(12,35),(82,100));
                Box(0,100,34,86,47,73);Box(18,89,70,94,78,89);
                break;
            case Design.CheesePress:
                Turn(50,50,50,50,12,(0,.86f),(12,1),(48,1),(58,.75f));
                Box(19,81,25,78,44,71);Box(43,57,31,68,63,100);
                Box(37,63,29,72,91,100);break;
            case Design.FancyTable:
                Turn(50,50,50,50,12,(0,.77f),(10,.93f),(17,.55f),(25,.23f),
                    (58,.23f),(63,.84f),(72,1),(93,1),(100,.87f));break;
            case Design.Chair:
                Legs(25);Box(0,100,0,100,21,40);
                Box(0,26,0,100,30,100);break;
            case Design.Door:
                Box(25,75,1,98,0,100);Box(0,100,0,100,30,68);break;
            case Design.Spears:
                foreach(int x in new[]{23,76})
                {
                    Box(x-10,x+10,29,76,0,75);
                    Turn(x,50,23,49,8,(61,.89f),(72,1),(82,.68f),(100,.24f));
                }
                break;
            case Design.Press:case Design.Loom:
                Box(0,100,0,100,0,18);
                Box(3,17,16,82,15,94);Box(83,97,16,82,15,94);
                Box(0,100,10,90,84,96);
                if(shape==Design.Press){
                    Turn(50,50,31,41,10,(13,1),(50,1));
                    Box(42,58,44,56,48,100);
                }else Box(16,84,33,65,24,76);
                break;
            case Design.Mailbox:case Design.Sign:
                Box(39,61,40,60,0,69);
                Roof(0,100,49,(0,87),(14,100),(86,100),(100,87));break;
            case Design.Post:case Design.Lamp:case Design.Rod:
                RoundBody((0,.68f),(14,.71f),(19,.32f),(80,.28f),(83,1),(96,.86f),(100,.35f));break;
            case Design.Scarecrow:
                Box(41,59,37,63,0,59);Box(0,100,26,74,50,60);
                Box(24,76,20,80,33,72);
                Turn(50,50,33,46,10,(66,.8f),(81,.86f),(88,1),(100,.55f));break;
            case Design.Bench:
                Legs(64);Box(0,100,0,100,54,88);Box(0,100,84,100,86,100);break;
            case Design.Arcade:
                Box(4,96,0,90,0,45);Box(9,91,23,100,45,86);
                Box(0,100,0,100,40,48);Box(0,100,0,100,83,100);break;
            case Design.Smoker:
                Box(1,99,1,99,0,61);Roof(0,100,58,(0,60),(48,80),(100,60));
                Box(57,83,59,84,65,100);break;
            case Design.Solar:
                Box(6,94,4,96,0,7);Box(37,63,35,65,0,57);
                // Two sloped planes enclose a thin photovoltaic panel.
                int plate=faces.Count;
                Box(0,100,0,100,9,19);
                static System.Numerics.Vector3 Tilt(System.Numerics.Vector3 v)=>new(v.X,v.Y,v.Z-.81f*v.Y);
                for(int i=plate;i<faces.Count;i++)
                {
                    var (a,b,c,n)=faces[i];faces[i]=(Tilt(a),Tilt(b),Tilt(c),n);
                }
                break;
            case Design.Hopper:
                Box(4,96,8,92,0,59);RoundBody((51,.47f),(89,1),(100,1));break;
            case Design.Bin: case Design.Trough:
                Box(2,98,3,97,0,64);Box(0,100,0,100,62,74);
                Box(0,100,79,100,72,100);break;
            case Design.Machine:
                Box(1,99,0,100,0,69);Box(8,92,14,94,68,92);
                Box(19,67,19,70,91,100);break;
            case Design.Box:case Design.Flat:
                Box(0,100,0,100,0,100);break;
            case Design.Pedestal:case Design.Anvil:
                Box(4,96,6,94,0,21);Box(26,74,19,81,21,75);Box(0,100,0,100,74,100);break;
            case Design.Log: RoundBody((0,1),(100,.94f));break;
            case Design.Sprinkler:
                RoundBody((0,.71f),(43,1),(56,.94f),(72,.4f),(100,.38f));break;
            case Design.Plant:
                RoundBody((0,.51f),(25,.66f),(31,.71f),(36,.41f),(72,1),(91,.79f),(100,.3f));break;
            case Design.Figure:
                RoundBody((0,.72f),(17,.88f),(33,.71f),(60,1),(86,.78f),(100,.43f));break;
            default: throw new ArgumentOutOfRangeException(nameof(shape));
        }
    }
}
