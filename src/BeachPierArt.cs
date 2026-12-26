namespace StardewPBR;

internal static class BeachPierArt
{
    internal const int Columns=17;
    internal static bool Sheet(string name)=>name.Replace((char)92,'/').EndsWith("_beach",StringComparison.OrdinalIgnoreCase);

    internal static bool Native(Func<int,int,int> back)=>back(11,17)==453 && back(12,23)==488 &&
        back(24,21)==453 && back(24,36)==504 && back(25,37)==89;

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

    internal static bool MarineSupport(Design design)=>design is
        Design.MapPierLeft or Design.MapPierRight or Design.MapPierPiling or Design.MapPierFascia;

    internal static bool Model(Design design)=>MarineSupport(design) ||
        design is Design.MapPierBench or Design.MapPierLamp or Design.MapPierBarrel;

    internal static bool Accessory(Design design,int x,int y,int index)=>design switch
    {
        Design.MapPierBench=>(uint)x<3 && (y==0 && index==370+x || y==1 && index==318+x),
        Design.MapPierLamp=>x==0 && (y,index) is (0,369) or (1,367) or (2,384) or (3,401),
        Design.MapPierBarrel=>x==0 && y==0 && index==474,
        _=>x==0 && y==0 && Trim(index)==design
    };
}

internal sealed partial class Builder
{
    void MapPierEdge(bool left)
    {
        float x=left?14:2;
        Box(x-2,x+2,0,14,5,8);
        Turn(x,7,2,2,12,(0,.68f),(1.5f,1),(6,1),(8,.86f));
    }

    void MapPierPiling()
    {
        // The near fascia sits under the leading board. Its pile rises
        // from the water below the deck edge at the same world position.
        Box(0,16,7,11,7,9.5f);
        Turn(8,9.5f,3.5f,2.8f,16,(0,.67f),(2,.95f),(7,1),(9,.93f));
    }

    void MapPierBench()
    {
        Box(2,46,3,13,12,15);
        Box(1,47,10,14,17,27);
        foreach(float x in new[]{3f,41f})
        {
            Box(x,x+4,3,7,0,13);
            Box(x,x+4,10,14,0,23);
        }
    }

    void MapPierLamp()
    {
        Turn(8,6,3.5f,3.5f,14,(0,.94f),(4,1),(9,.74f),(13,.55f),(40,.51f),(44,.73f));
        Turn(8,6,5.5f,5.5f,16,(41,.55f),(44,.82f),(54,.84f),(57,1),(59,.55f),(61,.2f));
    }

    void MapPierBarrel()=>Turn(8,7,7,6.4f,18,(0,.7f),(2,.83f),(7,1),(13,1),(16,.83f),(17,.79f));
}
