namespace StardewPBR;

internal static class BeachPierArt
{
    internal const int Columns=17;
    internal const int DeckRise=4;
    internal static bool BedRock(int index)=>index is 129 or 131 or >=233 and <=235 or >=250 and <=252;
    internal static bool Pebble(int r,int g,int b)=>r>g && g>b && r<225 && b<125;
    internal static bool Sheet(string name)=>name.Replace((char)92,'/').EndsWith("_beach",StringComparison.OrdinalIgnoreCase);

    // Two independent timber runs authenticate the deck atlas. Open water
    // outside the timber may be repainted without changing either structure.
    internal static bool Native(Func<int,int,int> back)=>
        back(11,17)==453 && back(12,23)==488 || back(24,21)==453 && back(24,36)==504;

    internal static bool Board(int index)=>index is 334 or >=419 and <=421 or >=453 and <=455 or
        >=470 and <=472 or >=487 and <=489 or 491 or >=504 and <=506 or 508 or >=512 and <=515;

    // The top course includes sand or snow and the narrow lips include
    // water. The corresponding spring ink supplies the winter silhouette.
    internal static bool BoardInk(int index,int red,int green,int blue,int alpha)=>
        alpha>=128 && Board(index) && red>green+12 && red>blue+20 &&
        !SandInk(index,red,green,blue,alpha);

    internal static bool SandInk(int index,int red,int green,int blue,int alpha)=>
        alpha>=128 && index is >=453 and <=455 && red>=215 && red>green && green>blue;

    internal static Design Trim(int index)=>index switch
    {
        418 or 435 or 469 or 486 or 503=>Design.MapPierLeft,
        422 or 439 or 473 or 490 or 507=>Design.MapPierRight,
        521 or 523 or 525 or 526=>Design.MapPierPiling,
        520 or 522 or 524=>Design.MapPierFascia,
        _=>Design.None
    };

    internal static bool Leaves(int id)=>id is >=29 and <=33 or >=46 and <=49 or >=64 and <=67 or 83 or 84;

    // Leave 14 pixels for the run of the side boards and 10 for
    // the front piling course within each 16-pixel tile.
    internal const int SideRise=2,FrontRise=6;

    internal static bool MarineSupport(Design design)=>design is
        Design.MapPierLeft or Design.MapPierRight or Design.MapPierPiling or Design.MapPierFascia;

    internal static bool Model(Design design)=>MarineSupport(design) || Fixture(design) ||
        design is Design.MapPierBench or Design.MapPierLamp or Design.MapPierBarrel;

    internal static bool Fixture(Design design)=>design is >=Design.CoastCrate and <=Design.ValleyCases;
    internal static bool DryBridge(int back,int wall)=>back==336 && wall is 260 or 209;

    // The gable overlaps the dock and its furniture. Only claim the
    // shop's original atlas cells, even where two layers share a tile.
    internal static bool Shop(int x,int y,int index)=>(uint)x<10 && (uint)y<10 &&
        index==357+17*y+x && (y>=3 || x!=0) && (y!=9 || x==1 || x is >=6 and <=8);

    internal static bool Accessory(Design design,int x,int y,int index)=>design switch
    {
        Design.MapPierBench=>(uint)x<3 && (y==0 && index==370+x || y==1 && index==318+x),
        Design.MapPierLamp=>x==0 && (y,index) is (0,369) or (1,367) or (2,384) or (3,401),
        Design.MapPierBarrel=>x==0 && (y,index) is (0,457) or (1,474),
        _=>x==0 && y==0 && Trim(index)==design
    };
}

internal sealed partial class Builder
{
    void CoastFixture(Design design,int height)
    {
        switch(design)
        {
            case Design.CoastStone:
                Turn(8,5,6.5f,5,10,(0,.92f),(1,1),(3,.70f),(4,.34f));break;
            case Design.CoastBollard:
                Turn(8,4,2.7f,2.6f,16,(0,.9f),(6,.85f),(7,1));
                Turn(8,4,4,3.7f,20,(5,.6f),(6.5f,.95f),(8,1),(9.5f,.8f),(10.5f,.4f));break;
            case Design.CoastCrate:
                // Six rows of top boards, ten rows of vertical walls.
                Box(0,16,0,6,0,1);
                Box(0,1.5f,0,6,1,10);Box(14.5f,16,0,6,1,10);
                Box(1.5f,14.5f,0,1,1,10);Box(1.5f,14.5f,5,6,1,10);
                break;
            case Design.CoastPail:
                TurnRings(8,6,6,5,20,false,(0,.68f),(9,1),(10,1),(10,.81f),(2,.54f),(2,0));
                break;
            case Design.CoastRope:
                for(int i=0;i<3;i++)
                {
                    float radius=7-1.8f*i;
                    TurnRings(8,6,radius,radius*.8f,18,false,(0,.95f),(1,1),(2,.92f),(2,.76f),(0,.72f));
                }
                break;
            case Design.CoastFireRing:
                TurnRings(16,14,15,13,24,false,(0,1),(3,.93f),(3,.73f),(.6f,.67f),(.6f,0));
                break;
            case Design.CoastStack:
                Turn(24,14,23,14,11,(-22,.89f),(0,1),(12,.9f),(23,.57f),(29,.22f));
                Turn(34,12,12,11,9,(-21,.9f),(3,1),(12,.72f),(16,.3f));
                break;
            case Design.CoastTimber:
                for(int i=0;i<4;i++)Turn(40,6+i*10,39,5.3f,12,(0,.8f),(3,1),(7,.91f),(9,.5f));
                Box(13,18,2,41,7,10);Box(62,67,2,41,7,10);
                break;
            case Design.CoastDrift:
                Box(0,16,2,12,0,3);break;
            case Design.CoastTrunk:
                Turn(16,5,15,5,14,(0,1),(6,.64f),(14,.53f),(28,.66f));break;
            case Design.CoastLeaves:
                Box(0,16,1,6,0,Math.Max(1,height-6));break;
            case Design.CoastTotem:
                Turn(8,5,7,5,10,(0,.75f),(5,.99f),(7,.67f),(20,.86f),(25,.5f));break;
            case Design.ValleyPlanter:
                Box(0,16,0,10,0,8);
                Box(1,15,2,9,8,21);Box(3,13,3,7,21,26);break;
            case Design.ValleyCases:
                Box(0,16,0,10,0,12);Box(2,15,1,9,12,24);break;
            case Design.ValleyHay:
                for(int i=0;i<2;i++)Box(i*16,i*16+16,0,17,0,14);
                Box(7,25,3,16,14,20);break;
        }
    }

    void MapPierEdge(bool left)
    {
        // The staggered board ends extend up to seven pixels beyond
        // the main row. Their paint mask trims the outer corners.
        float x=left?12.5f:3.5f;
        Box(x-3.5f,x+3.5f,0,14,0,BeachPierArt.SideRise);
        Turn(x,7,2,2,12,(-22,.94f),(-4,1),(0,1),(1,.86f));
    }

    void MapPierPiling()
    {
        // The near fascia sits under the leading board. Its pile rises
        // from the water below the deck edge at the same world position.
        Box(0,16,7,10,3.5f,BeachPierArt.FrontRise);
        Turn(8,7.5f,3.5f,2.5f,16,(-22,.94f),(0,.95f),(4,1),(5.5f,.93f));
    }

    void MapPierBench()
    {
        // Seat boards occupy rows 16..27, backrest 4..13, with
        // visible daylight between the seat and the back.
        Box(0,48,0,4.7f,5.5f,7);
        Box(0,48,5,9,5.5f,7);
        Box(1,47,10,13,8,15);
        foreach(float x in new[]{4f,41f})
        {
            Box(x,x+3,1,5.6f,0,6);
            Box(x+1,x+4,10,12,0,13);
        }
    }

    void MapPierLamp()
    {
        Turn(8,6,3.5f,3.5f,14,(0,.94f),(4,1),(9,.74f),(13,.55f),(40,.51f),(44,.73f));
        Turn(8,6,6,6,16,(41,.5f),(44,.76f),(54,.9f),(55,1),(56,1),(59,.49f),(61,.15f));
        Box(2,14,5,7,43,45);
        foreach(float x in new[]{3f,12f})Box(x,x+1,3,9,44,55);
    }

    void MapPierBarrel()
    {
        TurnRings(8,7,7.6f,6,24,true,(0,.8f),(2,.94f),(6,1),(16,1),(17,.95f),
            (19,1),(20,1),(20,.8f),(18,.78f));
        foreach(float z in new[]{3f,11f})Turn(8,7,8,6.4f,24,(z,.99f),(z+1,1));
    }
}
