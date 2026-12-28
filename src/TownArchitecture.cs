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
        Gable(0,62,0,3,0,65,4,(0,46),(54,99),(58,99),(128,32));
        Turn(39,56,3.2f,3.2f,12,(73,1),(101,1));
        Turn(39,56,5,4,12,(99,.64f),(101,1),(103,1));
    }

    void MapHaleyHouse()
    {
        // Recess the foundation with the facade. Only the two real door
        // treads and the separate flower box project in front of it.
        Gable(17,77,0,2,6,79,3,(0,53),(23,76),(26,76),(48,52));
        Gable(4,66,0,2,4,75,3,(45,56),(72,83),(102,83),(128,52));
        Box(108,122,44,60,49,91);
        Box(106,124,43,61,89,94);
        Box(109,121,46,58,94,95);
        Box(16,34,6,19,0,3);Box(16,34,11,19,3,5);
        Box(64,113,0,4,0,10);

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
        // The main roof is one pitch on either side of its high ridge.
        // The small east wing starts at row 52, then slopes to row 69.
        Eaves(0,53.75f,3.75f,(0,52.25f),(54.5f,105.25f),(57.5f,105.25f),(60,104.25f),(80,85.5f),(112,52));
        Roof(.35f,52,0,(2,51.75f),(54.5f,101.5f),(57.5f,101.5f),(112,50));
        Eaves(0,53.5f,3.6f,(109,53.5f),(124,53.5f),(142,36.5f));
        Roof(.35f,52,0,(109,50.5f),(124,50.5f),(139.9f,36.5f));
        // The front sill is against the grass. Only the gray chimney
        // projects out above the left roof slope.
        Box(4.75f,18.75f,36.5f,47,43,82);
        Box(4.5f,19.25f,36.5f,47,82,84.25f);
    }

    void MapMayorHouse()
    {
        // Native Manor: dormer return projects to x11..48 at row 49.
        // The small front ridge runs through to the main roof and has
        // no vertical step halfway up its west face.
        Gable(55,95,0,3,54,103,4,(0,53),(70,120),(74,120),(144,52));
        Eaves(10,82,4,(15,57),(45,87),(51,87),(80,57));
        Roof(26,56,0,(17,55),(47,85),(50,85),(78,55));
        Box(11,49,65,77,94,97);
        Box(13,44,67,79,64,94);
        foreach(int x in new[]{23,72})
        {
            Box(x-6,x+6,14,25,0,6);
            Turn(x,19,5,5,12,(5,1),(9,.78f),(50,.78f),(54,1),(58,1));
            Box(x-6,x+6,14,25,52,58);
        }
        Box(30,66,16,27,0,4);Box(30,66,21,28,4,7);
        Box(98,114,62,72,66,138);Box(97,115,62,72,138,140);
        // The four-tile soil patch stands above the boards at the foot.
        Box(80,143,0,47,0,7);
        Box(80,143,0,3,7,9);
    }

    void MapMuseum()
    {
        // The north edge of the purple roof runs from global sprite row
        // 36 at the left end to row zero at the ridge. The front lip
        // runs 34 rows below it, plus the thickness of the fascia.
        Eaves(-1.4f,32.5f,3.0f,(0,59.5f),(71.5f,95.5f),(73,95.5f),(144,60.75f));
        Roof(.35f,32,45.5f,(4,59),(71.5f,92.5f),(73,92.5f),(140,59));
        // The lower siding meets the grass on both sides. Only the
        // doorway withdraws into the two angled returns at the center.
        Extrude(.35f,32,0,0,new (float X,float Z)[]{
            (4,46),(52,46),(64,46),(79,46),(97,46),(112,46),(126,46),(140,46)},
            x=>x switch {64=>5.5f,79 or 97=>16,112=>5.5f,_=>.35f});
        // The painted log ends are in front of the posts and leave a
        // true opening below them. Their back ends meet the siding.
        Box(51,126,6,17,42.5f,47);
        for(int x=55;x<=121;x+=6)
            TownRod(P(x,-2.75f,45.9f),P(x,9,45.9f),3,3);
        foreach(float x in new[]{71.5f,103.5f})
        {
            Turn(x,5.75f,6.1f,5.2f,20,(0,1),(3.5f,1),(8,.82f),(41.25f,.82f),(43.5f,1));
            Box(x-6.25f,x+6.25f,.25f,11,0,2.75f);
        }
        // The dark rectangle at x80–96 ends 16 rows above the feet.
        // Keep its porch open below the painted sill.
        Box(80,96,15.75f,20,0,2.75f);
        Box(52,64,.5f,13,0,5.0f);
        Box(76,80,.5f,16,0,4.25f);
        Box(96,98,.45f,15.5f,0,4.25f);
        Box(110,126,.5f,14,0,6.5f);
        Roof(20,30,64,(16,67.5f),(29,74));
        Box(17,29,20,30,64,79);
        Box(16,30,20,30,79,80);
    }

    void MapBlacksmith()
    {
        // The five-tile gable rises 38 rows above the painted eave.
        // Roof overhang, siding and recessed bays use distinct planes.
        Eaves(0,40,3.5f,(0,49),(39,87),(41,87),(80,48.5f));
        Roof(.35f,39,32,(3,48),(39,83.4f),(41,83.4f),(77,47.5f));
        Extrude(.35f,39,0,0,new (float X,float Z)[]{
            (3,33),(8,33),(14,33),(32,33),(39,33),(42,33),(46,33),(60,33),(67,33),(74.85f,33)},
            x=>x switch {14 or 32=>7,46 or 60=>8.75f,_=>.35f});
        // The coal bay retains its outer sill and the doorway keeps a
        // separate threshold. The front of the opposite wing is stone.
        Box(8,39,.85f,10,0,2.25f);
        Box(42,67,.5f,11,0,1.9f);
        Box(76.25f,79.4f,.5f,38,36,46);
        Box(60,73,27.5f,38.25f,48,77.5f);
        Box(60,73.25f,27.25f,38.25f,77.5f,78.75f);
        Turn(24,5,6,4,14,(0,.8f),(11,1),(19,.9f),(21,1));
        Turn(16,3,4,3,12,(0,.8f),(5,1),(9,.84f));
        Turn(30,3,5,3,12,(0,.65f),(6,1),(11,.8f),(13,.51f),(14,.75f));
        Box(5,10,3,7,0,23);
    }

    void MapTrailer()
    {
        Roof(4,23,0,(0,19),(4,31),(11,40),(117,40),(124,32),(128,18));
        Eaves(3,23,3,(0,20),(4,32),(11,41),(117,41),(124,33),(128,19));
        Box(35,54,11,19,40,45);Box(37,52,12,18,45,46);
        Turn(96,11,4,3.5f,12,(40,.7f),(45,.7f),(46,1),(48,1));
        Box(49,66,0,8,0,3);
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
