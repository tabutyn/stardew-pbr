namespace StardewPBR;

internal sealed partial class Builder
{
    void MapWizardTower()
    {
        Turn(32,21,27,21,20,(0,.98f),(59,.97f),(82,.93f),(88,.92f));
        Box(8,57,0,5,0,5);
        Turn(32,22,31,21,20,(88,.86f),(95,1),(103,.91f),(113,.64f),(124,.45f),
            (134,.29f),(143,.15f),(152,.03f));
        Roof(1,10,0,(21,29),(26,35),(34,35),(40,28));
        Box(47,55,16,22,110,122);
        Box(48,61,16,20,120,124);
        Box(56,61,16,20,122,137);
        Box(1,6,3,8,88,101);
    }

    void MapLeahCabin()
    {
        Box(3,77,0,30,0,5);
        TaperedGable(3,4,3,(0,34,41),(38,51,29),(43,51,29),(80,34,41));
        Box(77,80,0,23,0,30);
        Box(49,68,0,7,0,4);
    }

    void MapLeahAnnex()
    {
        // This wing reaches a tile forward but joins the cabin's rear
        // wall. The circular window is painted on the front siding.
        TaperedGable(2,3,3,1,3,(0,31,43),(19,47,55),(26,47,55),(48,31,49));
        Box(3,45,0,31,0,4);
    }

    void MapCarpenter()
    {
        // The rear annex opens on the upper landing. The main entrance
        // opens below it and sits farther forward on the hillside.
        Box(5,87,87,100,0,8);
        Gable(72,94,8,2,66,95,3,(1,55),(19,73),(78,73),(92,55));
        Box(15,25,91,98,62,80);
        Box(74,88,82,93,59,71);
        Box(48,142,0,71,0,8);
        TaperedGable(6,6,4,3,16,(41,55,30),(95,94,58),(100,94,58),(160,50,38));
        Box(65,103,47,70,8,62);
        Box(125,139,36,49,42,92);
        Box(124,141,35,50,88,94);
        Box(74,121,0,10,0,5);
        Box(11,54,75,86,0,6);
    }

    void MapCarpenterGarage()
    {
        // The shutter and its two jambs face the yard. The blue roof
        // pitches away from it and stops before the trees at the toe.
        Across(4,92,0,(4,40),(40,50));
        Box(3,13,0,6,0,42);
        Box(83,93,0,6,0,42);
        Box(13,83,2,5,0,40);
        Box(2,94,0,5,39,43);
        Extrude(0,42,0,4,new (float,float)[]{(0,43),(96,43)},rearRise:_=>11);
    }

    void MapAdventureGuild()
    {
        Box(4,108,17,60,0,6);
        TaperedGable(5,8,4,(0,57,49),(53,92,66),(57,92,66),(112,57,48));
        foreach(int x in new[]{15,98})
        {
            Box(x-4,x+4,0,12,0,55);
            Box(x-7,x+7,0,13,0,7);
        }
        Box(34,80,15,25,0,5);
        Box(4,30,0,12,0,7);
        Box(82,108,0,12,0,7);
        Box(16,32,36,49,72,93);
        Box(14,33,35,50,91,96);
    }

    void MapSpa()
    {
        Box(4,255,38,90,0,8);
        TaperedGable(19,20,4,(0,63,82),(39,96,82),(217,96,82),(256,62,82));
        Gable(6,42,2,3,3,51,4,(12,48),(53,79),(94,79),(129,47));
        Box(16,127,0,11,0,9);
        Box(43,93,0,14,0,4);
        Box(41,96,4,18,4,7);
        Box(174,253,0,33,0,46);
        Box(174,254,1,36,46,51);
        Box(131,173,0,15,0,3);
        Box(153,160,28,34,4,21);
        Box(151,162,27,35,20,23);
    }
}


internal static class LeahAnnexArt
{
    internal static bool Match(int x,int y,int tile)
    {
        int start=y switch
        {
            0=>1170, 1=>1195, 2=>1220, 3=>1189, 4=>1214, 5=>1192, 6=>1217, _=>-4
        };
        return (uint)x<3 && start>0 && tile==start+x;
    }
}
