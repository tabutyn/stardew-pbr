using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // These plans describe the structures in source pixels. The main
    // ridges and the near eaves follow the artwork at the game camera.
    // Fixtures such as signs and painted window trim stay on the walls.
    void MapSamHouse()
    {
        Box(2,126,0,65,0,7);
        TaperedGable(5,4,4,(0,47,65),(54,92,72),(58,92,72),(128,44,49));
        Box(33,45,43,52,70,103);
        Box(31,46,42,53,100,105);
    }

    void MapHaleyHouse()
    {
        // A smaller cross gable meets the longer right-hand wing.
        Box(3,125,19,73,0,7);
        Gable(18,77,6,2,6,79,3,(0,53),(23,76),(26,76),(48,52));
        Gable(19,66,6,2,7,75,3,(45,53),(72,83),(102,83),(128,49));
        Box(108,122,54,67,52,82);
        Box(106,124,52,68,80,85);
        Box(13,36,7,20,0,3);
        Box(15,35,12,21,3,5);
        Box(64,113,0,12,0,10);
    }

    void MapAlexHouse()
    {
        Box(2,141,0,61,0,6);
        Gable(7,64,6,2,4,71,4,(0,45),(55,89),(60,89),(113,42));
        Roof(4,59,6,(92,44),(117,42),(127,42),(144,25));
        Eaves(2,63,4,(92,46),(117,44),(128,44),(144,27));
        Box(8,18,40,53,41,80);
        Box(6,20,38,54,77,82);
    }

    void MapMayorHouse()
    {
        Box(3,142,43,81,0,11);
        TaperedGable(22,15,5,(0,75,78),(70,139,84),(74,139,84),(144,73,82));
        // The porch is a separate front gable, with a recessed door
        // and a path for light between the posts.
        Eaves(3,35,4,(14,68),(45,99),(51,99),(79,66));
        Roof(22,34,19,(17,65),(47,95),(50,95),(77,64));
        Box(15,21,8,13,8,72);
        Box(73,79,8,13,8,72);
        Box(20,78,32,42,0,7);
        Box(29,65,30,36,0,3);
        Box(32,62,32,38,3,5);
        Box(98,114,55,62,95,141);
        Box(97,115,54,64,140,145);
        Box(64,143,0,12,0,6);
        Box(128,143,12,44,0,5);
    }

    void MapMuseum()
    {
        Box(4,140,10,51,0,6);
        Box(4,80,0,12,0,12);
        Box(96,140,0,12,0,12);
        TaperedGable(7,5,4,(0,48,42),(70,76,52),(74,76,52),(144,47,43));
        Eaves(2,22,3,(52,39),(126,39));
        foreach(int x in new[]{65,115})Box(x-3,x+3,4,10,2,38);
        Box(77,104,16,22,0,6);
        Box(80,103,15,20,0,3);
        Box(15,28,35,44,44,62);
        Box(13,30,34,45,61,65);
    }

    void MapBlacksmith()
    {
        Box(3,76,0,46,0,6);
        TaperedGable(4,4,4,(0,47,41),(37,80,47),(41,80,47),(80,42,42));
        Box(60,74,32,40,45,71);
        Box(59,75,31,41,68,73);
        Box(80,95,39,52,0,13);
        Box(7,29,0,9,0,26);
        Box(32,50,0,13,0,12);
    }

    void MapTrailer()
    {
        Roof(3,25,3,(0,19),(4,29),(11,39),(118,39),(124,32),(128,18));
        Eaves(2,25,3,(0,20),(4,30),(11,41),(118,41),(124,33),(128,19));
        Box(39,55,12,19,40,44);
        Box(93,100,14,20,40,46);
        Box(4,123,0,7,2,6);
        Box(49,66,0,8,0,4);
        Box(51,65,3,10,4,7);
        Box(16,25,3,10,0,6);
        Box(100,109,3,10,0,6);
        Box(16,25,19,24,0,6);
        Box(100,109,19,24,0,6);
    }

    void MapBeachCabin()
    {
        Box(3,77,1,57,0,5);
        TaperedGable(2,4,4,(0,44,32),(38,51,61),(42,51,61),(80,44,31));
    }

    // A roof can run deeper at the ridge than at the corners. The side
    // walls follow those receding ends instead of forming a tall square.
    void TaperedGable(float front,float floor,float lip,params (float X,float Z,float Back)[] outline) =>
        TaperedGable(front,floor,lip,3,3,outline);

    void TaperedGable(float front,float floor,float lip,float westInset,float eastInset,
        params (float X,float Z,float Back)[] outline)
    {
        for(int i=1;i<outline.Length;i++)
        {
            var left=outline[i-1];var right=outline[i];
            var a=P(left.X,front,left.Z);var b=P(right.X,front,right.Z);
            var c=P(right.X,right.Back,right.Z);var d=P(left.X,left.Back,left.Z);
            var drop=lip*Vector3.UnitZ;
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(a-drop,b-drop,c-drop,d-drop,-Vector3.UnitZ);
            Quad(a,b,b-drop,a-drop,Vector3.UnitY);
            Quad(c,d,d-drop,c-drop,-Vector3.UnitY);
            if(i==1)Quad(a,d,d-drop,a-drop,-Vector3.UnitX);
            if(i==outline.Length-1)Quad(b,c,c-drop,b-drop,Vector3.UnitX);

            // Continue the walls to the underside of the roof, with the
            // eaves projecting beyond their edge on all four sides.
            float x=left.X+(i==1?westInset:0),y=right.X-(i==outline.Length-1?eastInset:0);
            float u=(x-left.X)/(right.X-left.X),v=(y-left.X)/(right.X-left.X);
            var g=Vector3.Lerp(a,b,u)-drop;
            var h=Vector3.Lerp(a,b,v)-drop;
            var j=Vector3.Lerp(d,c,u)-drop;
            var k=Vector3.Lerp(d,c,v)-drop;
            g.Y-=4;h.Y-=4;j.Y+=4;k.Y+=4;
            var g0=g with { Z=floor };var h0=h with { Z=floor };
            var j0=j with { Z=floor };var k0=k with { Z=floor };
            Quad(g,h,h0,g0,Vector3.UnitY);
            Quad(j,k,k0,j0,-Vector3.UnitY);
            Quad(g0,h0,k0,j0,-Vector3.UnitZ);
            if(i==1)Quad(g,j,j0,g0,-Vector3.UnitX);
            if(i==outline.Length-1)Quad(h,k,k0,h0,Vector3.UnitX);
        }
    }
}
