using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    void MapWizardTower()
    {
        Turn(32,21,27,21,20,(0,.98f),(59,.97f),(82,.93f),(88,.92f));
        Box(8,57,0,5,0,5);
        // The pitched roof meets the eave on a full circular course.
        Turn(32,22,31,21,36,(88,.86f),(94,1),(97,.98f),(113,.64f),
            (125,.42f),(141,.17f),(152,.035f),(152.5f,0));
        Roof(1,10,0,(21,29),(26,35),(34,35),(40,28));
        Box(1,6,3,8,88,101);

        // The brass tube leaves the dormer at (38,58) and turns
        // towards the viewer before the larger objective at (56,44).
        var socket=P(37,16,118);
        var elbow=P(51.5f,11,126);
        var lens=P(56,7,141);
        Barrel(socket,elbow,2.7f,3.15f);
        Barrel(elbow,lens,3.2f,3.75f);
        Barrel(Vector3.Lerp(elbow,lens,.86f),lens,4.05f,4.05f);
        void Barrel(Vector3 a,Vector3 b,float start,float end)
        {
            var axis=Vector3.Normalize(b-a);
            var u=Vector3.Normalize(Vector3.Cross(axis,Vector3.UnitY));
            var v=Vector3.Cross(axis,u);
            Vector3 Rim(int k)=>u*MathF.Cos(k*MathF.Tau/20)+v*MathF.Sin(k*MathF.Tau/20);
            for(int i=0;i<20;i++)
            {
                var s=Rim(i);
                var t=Rim((i+1)%20);
                Quad(a+s*start,b+s*end,b+t*end,a+t*start,s+t);
                Tri(a,a+t*start,a+s*start,-axis);
                Tri(b,b+s*end,b+t*end,axis);
            }
        }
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

    // The ridge runs away from the entrance. Only the canvas and the
    // recessed back intercept light through the open triangular door.
    void MapCampTent()
    {
        var ridge=P(24,3,43);
        var rear=P(24,52,43);
        var door=P(24,3,32);
        foreach(int side in new[]{-1,1})
        {
            int x=24+side*24;
            var corner=P(x,3,0);
            Quad(corner,ridge,rear,P(x,52,0),P(side,0,1));
            Quad(corner,ridge,door,P(24+side*9,3,0),P(0,-1,0));
            Tri(P(x,52,0),rear,P(24,52,0),P(0,1,0));
            Box(side<0?0:46,side<0?2:48,0,6,0,7);
        }
        Quad(P(0,3,0),P(48,3,0),P(48,52,0),P(0,52,0),P(0,0,1));
    }

    void MapCarpenter()
    {
        // The rear annex opens on the upper landing. The main entrance
        // opens below it and sits farther forward on the hillside.
        Box(5,87,87,100,0,8);
        Gable(72,94,8,2,66,95,3,(1,61),(19,68),(78,68),(101,57));
        Eaves(76,101,3,(53,61),(80,77),(103,61));
        Box(15,25,91,98,62,75);
        Turn(19,96,1.6f,1.6f,8,(74,1),(82,1));
        Box(74,88,82,93,59,71);
        Box(48,142,0,71,0,8);
        TaperedGable(6,6,4,3,16,(41,47,36),(95,84,64),(100,84,64),(160,45,40));
        Box(65,103,47,70,8,62);
        Box(125,139,36,49,42,92);
        Box(124,141,35,50,88,94);
        Box(72,136,0,13,0,6);
        Box(76,131,3,12,6,10);
        foreach(int x in new[]{77,125})Box(x,x+5,3,9,10,49);
        Across(70,135,48,(2,51),(13,55));
        Box(11,54,75,86,0,6);
    }

    void MapCarpenterGarage()
    {
        // The shutter and its two jambs face the yard. The blue roof
        // pitches away from it and stops before the trees at the toe.
        Across(0,96,0,(4,46),(40,54));
        Box(0,13,0,6,0,46);
        Box(83,96,0,6,0,46);
        Box(13,83,2,5,0,44);
        Box(0,96,0,5,43,47);
        Extrude(0,42,0,4,new (float,float)[]{(0,47),(96,47)},rearRise:_=>7);
    }

    void MapAdventureGuild()
    {
        Box(4,108,17,60,0,6);
        Gable(17,59,8,4,1,66,4,(0,42),(53,88),(57,88),(112,42));
        foreach(int x in new[]{20,92})
        {
            Turn(x,7,6,6,10,(5,1),(9,.9f),(10,.8f),(51,.8f),(54,1),(56,1));
            foreach(int row in new[]{9,25,43,53})Box(x-7,x+7,0,14,row,row+3);
            Box(x-7,x+7,0,13,0,7);
        }
        Box(34,80,15,25,0,5);
        Box(4,30,0,12,0,7);
        Box(82,108,0,12,0,7);
        // The flue emerges from the left pitch. Cut the foot to the
        // pitch, so the base disappears diagonally into the shingles.
        // A thin lip leaves the dark chimney aperture recessed.
        Box(17,32,34,48,56,92);
        Box(16,33,33,49,90,93);
        Box(16,33,33,35,93,96);
        Box(16,33,47,49,93,96);
        Box(16,18,35,47,93,96);
        Box(31,33,35,47,93,96);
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
