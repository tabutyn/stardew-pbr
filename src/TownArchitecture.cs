using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // These plans describe the structures in source pixels. The main
    // ridges and the near eaves follow the artwork at the game camera.
    // Fixtures such as signs and painted window trim stay on the walls.
    void MapSamHouse()
    {
        // Painted roof apex x56, flue x36..42. The flue disappears
        // into the rear slope 29 rows below the cap.
        TaperedGable(0,0,4,(0,47,41),(54,92,72),(58,92,72),(128,44,49));
        Box(4,124,4,41,0,5);
        Turn(39,57,3.2f,3.2f,12,(73,1),(101,1));
        Turn(39,57,5.5f,4,12,(99,.64f),(101,1),(103,1));
    }

    void MapHaleyHouse()
    {
        // Recess the foundation with the facade. Only the two real door
        // treads and the separate flower box project in front of it.
        Gable(18,77,0,2,6,79,3,(0,53),(23,76),(26,76),(48,52));
        Gable(18,66,0,2,7,75,3,(45,53),(72,83),(102,83),(128,49));
        Box(108,122,44,60,49,91);
        Box(106,124,43,61,89,94);
        Box(109,121,46,58,94,95);
        Box(16,34,6,19,0,3);Box(16,34,11,19,3,5);
        Box(64,113,0,12,0,10);

        // The brass sun is centered over the small door, not on the roof.
        var center=P(24.5f,15,46);
        for(int i=0;i<16;i++)
        {
            Vector3 Tip(int j)
            {
                float a=j*MathF.PI/8, r=j%2==0?8:5;
                return P(24.5f+r*MathF.Cos(a),16,46+r*MathF.Sin(a));
            }
            var a=Tip(i);var b=Tip(i+1);
            Tri(center,a,b,Vector3.UnitY);
            var stem=Vector3.UnitY*2;
            Quad(a,b,b-stem,a-stem,(a+b)/2-center);
        }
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
        // Keep the central clapboard on one plane and meet it with the
        // smaller roof only over the entry. The two pale columns stand
        // at x23 and x72 in the native 144-wide sprite.
        TaperedGable(22,0,5,(0,75,78),(70,139,84),(74,139,84),(144,73,82));
        Eaves(12,28,4,(15,60),(45,86),(51,86),(80,60));
        Roof(23,32,54,(17,55),(47,85),(50,85),(78,55));
        foreach(int x in new[]{23,72})
        {
            Box(x-6,x+6,14,25,0,6);
            Turn(x,19,5,5,12,(5,1),(9,.78f),(50,.78f),(54,1),(58,1));
            Box(x-6,x+6,14,25,52,58);
        }
        Box(30,66,16,28,0,4);Box(30,66,21,28,4,7);
        Box(98,114,55,62,95,141);Box(97,115,54,64,140,145);
        Box(80,143,0,40,0,7);
    }

    void MapMuseum()
    {
        // Green gable and wall share a front plane. A log canopy over
        // the stone stair stands clear of the recessed door.
        Eaves(4,42,4,(0,54),(70,86),(74,86),(144,54));
        Roof(10,40,0,(4,51),(71,82),(74,82),(140,51));
        for(int x=53;x<125;x+=6)
            Across(x,x+6,38,(0,46),(2,48),(11,48));
        foreach(int x in new[]{72,105})
            Turn(x,5,6,5,12,(0,1),(6,.82f),(36,.82f),(39,1));
        Box(79,99,0,11,0,3);Box(79,99,4,11,3,6);
        Box(15,28,35,41,44,62);Box(13,30,34,42,61,65);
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
        Roof(4,23,4,(0,19),(4,31),(11,40),(117,40),(124,32),(128,18));
        Eaves(3,23,3,(0,20),(4,32),(11,41),(117,41),(124,33),(128,19));
        // Raised skylight with lip and a distinct capped exhaust stack.
        Box(35,54,11,19,40,45);Box(37,52,12,18,45,46);
        Turn(96,11,4,3.5f,12,(40,.7f),(45,.7f),(46,1),(48,1));
        Box(4,123,0,7,2,6);
        Box(49,66,0,8,0,4);Box(51,65,3,10,4,7);
        foreach(int x in new[]{16,100})
        foreach(int y in new[]{3,18})Box(x,x+9,y,y+6,0,6);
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
