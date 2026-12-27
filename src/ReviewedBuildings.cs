using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The roof, gable and chimney measurements use the unscaled game art
    // camera (screen Y = world Y - Z).
    void BigShed()
    {
        var roof=new (float X,float Z)[]{(0,41),(12,53),(18,59),(44,82),(55,87),(57,87),
            (68,82),(94,59),(100,53),(112,41)};
        var front=new (float X,float Z)[]{(3,38),(13,49),(18,55),(44,78),(55,83),
            (57,83),(68,78),(94,55),(99,49),(109,38)};
        // The outer timber stops at rows 118 and 119, while the middle
        // footer reaches row 125 of the 127-row draw. Both the body and
        // the overhang turn inward at the far corners.
        float Foot(float x)=>Math.Max(1,12-Math.Min(x,112-x));
        float Back(float x)=>42-Math.Max(0,15-Math.Min(x,112-x));
        Extrude(1,42,0,0,front,Foot,Back);
        // At x0 the roof spans rows 48–69. It sits nine rows
        // behind the lower timber corner rather than sharing its foot.
        float RoofTurn(float x)=>Math.Max(0,10-Math.Min(x,112-x));
        Extrude(0,42,0,4,roof,x=>Foot(x)+RoofTurn(x),x=>Back(x)+RoofTurn(x));
        HollowFlue(80,94,28,35,69,57,91,2,5);
    }

    void StoneCabin()
    {
        // The planked deck is shallow, with an upright stone wall set back
        // behind it. Nothing raises the painted grain to the wall height.
        Box(0,80,0,24,0,4);
        // The dark eave under the shingle rows runs from 69 to 30
        // and back to 70 in the 111-row native draw.
        Gable(12,38,4,2,10,40,2,(0,32),(38,71),(42,71),(80,31));
        Box(32,47,5,12,0,6);
        Box(71,75,3,8,4,17);
        Box(67,79,3,10,16,22);
        Box(77,79,4,6,20,30);
        HollowFlue(55,68,19,28,58,47,77,2,5);
    }

    void HousePorch()
    {
        // The near wall cap begins at 127.5. The painted stairs
        // span rows 129–143, with the three tread edges at 133,
        // 137 and 140. The rear of the last tread meets the deck.
        Box(0,63,2,12,0,14.5f);
        Box(112,128,2,12,0,14.5f);
        Box(0,128,6,52,0,9);
        Box(63,112,0,1.5f,0,2.25f);
        Box(63,112,1.5f,3,0,4.5f);
        Box(63,112,3,4.5f,0,6.75f);
        Box(63,112,4.5f,6,0,9);
    }

    void HollowFlue(float left,float right,float front,float rear,float leftSeat,float rightSeat,
        float top,float rim,float recess)
    {
        // The footing follows the roof pitch across the masonry. The
        // projected edge is the diagonal from the painted chimney base.
        var seat=new[]{P(left,front,leftSeat),P(right,front,rightSeat),
            P(right,rear,rightSeat),P(left,rear,leftSeat)};
        var walls=new[]{Vector3.UnitY,Vector3.UnitX,-Vector3.UnitY,-Vector3.UnitX};
        var mouth=new[]{P(left+rim,front+rim,top),P(right-rim,front+rim,top),
            P(right-rim,rear-rim,top),P(left+rim,rear-rim,top)};
        float bottom=top-recess;
        for(int i=0;i<4;i++)
        {
            int j=(i+1)%4;
            var a=seat[i] with {Z=top};
            var b=seat[j] with {Z=top};
            Quad(seat[i],seat[j],b,a,walls[i]);
            Quad(a,b,mouth[j],mouth[i],Vector3.UnitZ);
            Quad(mouth[i] with {Z=bottom},mouth[j] with {Z=bottom},mouth[j],mouth[i],-walls[i]);
        }
        Quad(seat[0],seat[3],seat[2],seat[1],-Vector3.UnitZ);
        Quad(mouth[0] with {Z=bottom},mouth[1] with {Z=bottom},
            mouth[2] with {Z=bottom},mouth[3] with {Z=bottom},Vector3.UnitZ);
    }

    void BarnVent()
    {
        // The metal outline spans x89–95, with the lip at rows 8–12
        // and the slanted roof join at rows 25–29 of the deluxe frame.
        const float x=92.5f,d=29.5f,top=72.5f;
        const int sides=24;
        Vector3 Point(int i,float radius,float z)
        {
            float angle=i*(2*MathF.PI/sides);
            return P(x+3.5f*radius*MathF.Cos(angle),d+2.25f*radius*MathF.Sin(angle),z);
        }
        Vector3 Seat(int i)
        {
            var point=Point(i,.94f,55);
            return point with {Z=point.Z-.28f*(point.X-x)};
        }
        for(int i=0;i<sides;i++)
        {
            int j=i+1;
            var a=Seat(i);var b=Seat(j);
            var c=Point(j,1,top-1);var e=Point(i,1,top-1);
            var f=Point(j,1,top);var g=Point(i,1,top);
            var innerI=Point(i,.70f,top);var innerJ=Point(j,.70f,top);
            var normal=(a+b)*.5f-P(x,d,55);
            normal.Z=0;
            Quad(a,b,c,e,normal);
            Quad(e,c,f,g,normal);
            Quad(g,f,innerJ,innerI,Vector3.UnitZ);
            Tri(P(x,d,top-1),Point(i,.70f,top-1),Point(j,.70f,top-1),Vector3.UnitZ);
            Quad(innerI,innerJ,Point(j,.70f,top-1),Point(i,.70f,top-1),-normal);
        }
    }

    void CoopShell(Design design,int width)
    {
        (float X,float Z)[] roof=design switch
        {
            Design.Coop=>new[]{(0f,37f),(16f,51f),(30f,65f),(34f,65f),(48f,52f),(64f,35f)},
            // Rows 2 and 49 bound the crown; the eaves run to
            // about row 80 at both tips. Keep each roof pitch planar.
            Design.DeluxeCoop=>new[]{(0f,31f),(31f,62f),(65f,62f),(96f,30f)},
            _=>new[]{(0f,32f),(30f,63f),(50f,63f),(80f,32f)}
        };
        const float lip=3;
        float door=design==Design.DeluxeCoop?25:32;
        var wall=roof.Select(p=>(p.X,Z:p.Z-lip)).ToArray();
        // Under the deluxe coop's projecting horizontal rail, panels
        // return into the wall on both sides of the actual animal opening.
        if(design==Design.DeluxeCoop)
        {
            Roof(0,3,16,wall.Select(p=>(Math.Clamp(p.X,3,93),p.Z)).ToArray());
            Box(3,door,0,6,0,2);
            Box(door+16,93,0,6,0,2);
        }
        else if(design!=Design.Coop) Roof(0,3,16,wall);
        if(design==Design.DeluxeCoop)
        {
            // At the marked left shoe the wood and straw are behind
            // the return. The uprights at x6 and x20 frame that pocket.
            Box(4,20,5,7,0,16);
            Box(20,door,1,5,0,16);
            Box(door+16,84,4,6,0,16);
            Box(84,width-3,5,7,0,16);
            Box(5,7,1,5,0,16);
            Box(19,21,1,5,0,16);
            Box(83,86,1,5,0,16);
            Box(width-5,width-3,1,5,0,16);
            Box(4,door,1,4,15,18);
            Box(door+16,width-3,1,4,15,18);
        }
        else
        {
            if(design==Design.Coop)
            {
                // The native left toe ends on rows 101, 103, 104,
                // 105, 106, 107, and 108 as it turns into the front.
                // Fit one rounding on the wall, from the shoe to the gable.
                (float X,float D)[] toe={(2,7.75f),(3.5f,5.55f),(4.5f,4.35f),(5.5f,3.38f),
                    (6.5f,2.43f),(7.5f,1.65f),(8.5f,1.02f),(9.5f,.48f),(11,.1f),(13,0)};
                float Front(float x)=>toe.FirstOrDefault(p=>p.X==x).D;
                // The gable eaves remain independent of the rounded wall.
                var left=toe.Select(p=>(p.X,34+14*p.X/16)).Append((16f,48f))
                    .Append((30f,62f)).Append((door,62f)).ToArray();
                Extrude(0,0,0,0,left,Front,x=>Front(x)+3);
                Roof(0,3,16,(door,62),(34,62),(48,49),(64,32));
                Extrude(0,40,0,0,new[]{(2f,29f),(3.5f,29f)},x=>Front(x)+2);
            }
            else Box(1,door,0,3,0,16);
            Box(door+16,width-1,0,3,0,16);
        }
        if(design!=Design.Coop)Box(1,3,3,45,0,29);
        Box(width-3,width-1,3,design==Design.Coop?40:45,0,29);
        int roofBack=design==Design.Coop?43:48;
        Roof(roofBack-3,roofBack-1,0,wall);
        if(design==Design.DeluxeCoop)
            Extrude(0,roofBack,0,lip,roof,x=>Math.Max(0,5-Math.Min(x,width-x)));
        else Eaves(0,roofBack,lip,roof);
    }

    void ObeliskShaft()
    {
        // Trace the complete 44 × 128 native contour at source-pixel
        // centers. Both skins have these same upper and lower rows.
        // The lower boundary gives the near edge of the footprint;
        // the upper boundary gives the far edge at the measured Z96 lip.
        ReadOnlySpan<byte> upper=new byte[]{12,9,7,6,5,4,3,3,2,2,1,1,1,0,0,0,0,0,0,0,0,0,
            0,0,0,0,0,0,0,0,0,1,1,1,2,2,3,3,4,5,6,7,9,12};
        ReadOnlySpan<byte> lower=new byte[]{118,119,120,121,122,123,124,124,125,125,126,126,126,127,127,127,127,127,127,127,127,127,
            127,127,127,127,127,127,127,127,127,126,126,126,126,125,125,124,123,122,121,120,119,118};
        const float lip=96;
        var outline=new Vector3[90];
        for(int i=0;i<44;i++)
        {
            outline[i+1]=P(i+.5f,127-lower[i],0);
            outline[89-i]=P(i+.5f,32-upper[i],0);
        }
        outline[0]=P(0,16,0);
        outline[45]=P(44,16,0);
        var center=P(22,16,0);
        for(int i=0;i<outline.Length;i++)
        {
            int j=(i+1)%outline.Length;
            var a=outline[i];var b=outline[j];
            var c=b with {Z=lip};var d=a with {Z=lip};
            var inward=P(22,16,lip)-(c+d)*.5f;
            Quad(a,b,c,d,-inward);
            Tri(center,b,a,-Vector3.UnitZ);
            // The captured gold band ends at x9 and x35. A short
            // bevel leads down to the purple spiral inside that rim.
            Vector3 Inset(Vector3 p,float rx,float ry,float z)=>
                new(center.X+(p.X-center.X)*rx,center.Y+(p.Y-center.Y)*ry,z);
            var e=Inset(d,14f/22,9f/16,lip);var f=Inset(c,14f/22,9f/16,lip);
            var g=Inset(d,13f/22,8f/16,94.5f);var h=Inset(c,13f/22,8f/16,94.5f);
            Quad(d,c,f,e,Vector3.UnitZ);
            Quad(e,f,h,g,inward+Vector3.UnitZ);
            Tri(center with {Z=94.5f},g,h,Vector3.UnitZ);
        }
    }

    void ShedShell()
    {
        var eaves=new[]{(2f,33f),(10f,41f),(38f,69f),(55f,77f),(57f,77f),(74f,69f),(102f,41f),(110f,33f)};
        // Front-boot silhouette: x3 starts at row 116, x11 reaches
        // row 123. The right toe returns from x100 to x108 on the same grade.
        var walls=new[]{(3f,28f),(11f,36f),(38f,63f),(55f,71f),(57f,71f),
            (74f,63f),(101f,36f),(109f,28f)};
        float Front(float x)=>1+Math.Max(0,Math.Max(11-x,x-101));
        Extrude(1,46,0,0,walls,Front);
        Box(24,32,0,2,0,1);
        Box(81,89,0,2,0,1);
        Eaves(0,48,6,eaves);
    }

    void GoldClock()
    {
        // The gold plinth starts at row 48 beside the narrower case.
        // Its bevel leaves three clear pixels on either side of its toe.
        var edge=new[]{(0f,6f),(3f,6f),(45f,6f),(48f,6f)};
        float Bevel(float x)=>Math.Max(0,3-Math.Min(x,48-x));
        Extrude(0,26,0,0,edge,x=>Bevel(x)*1.15f,x=>26-Bevel(x)*1.33f);
        Box(8,39,8,27,6,31);
        var hood=new[]{(7f,46f),(14f,54f),(33f,54f),(40f,46f)};
        Roof(9,26,30,hood);
        // White face: x12–35, rows 27–49. The gold bezel extends
        // out to x7–40 and rows 23–54, separate from the flat case.
        Dial(23.5f,38.5f);
    }

    void Dial(float x,float row)
    {
        const int height=80,sides=32;
        Vector3 Ring(int i,float depth,float rx,float rz)
        {
            float a=i*(2*MathF.PI/sides);
            return P(x+rx*MathF.Cos(a),depth,height-row-depth+rz*MathF.Sin(a));
        }
        for(int i=0;i<sides;i++)
        {
            int j=i+1;
            var a=Ring(i,8,18.5f,14.5f);var b=Ring(j,8,18.5f,14.5f);
            var c=Ring(j,5,15,14);var d=Ring(i,5,15,14);
            var e=Ring(i,6,12,11.5f);var f=Ring(j,6,12,11.5f);
            var radial=(a+b)*.5f-P(x,8,height-row-8);
            Quad(a,b,c,d,radial+Vector3.UnitY);
            Quad(d,c,f,e,Vector3.UnitY-radial*.3f);
            Tri(P(x,6,height-row-6),e,f,Vector3.UnitY);
        }
    }

    void JunimoHut()
    {
        // The open doorway, woody stump and leaf canopy meet at the
        // roof hem but have separate slopes and casting surfaces.
        Box(3,15,4,30,0,19);
        Box(32,45,4,30,0,19);
        Box(14,33,22,32,0,19);
        Roof(1,24,13,(13,17),(17,22),(30,22),(35,17));
        Turn(23.5f,18,23.5f,17,28,(17,.98f),(22,1),(30,.82f),(42,.56f),(49,.31f));
        Turn(14,16,7,8,12,(31,.72f),(38,1),(46,.42f));
        Turn(32,17,7,8,12,(29,.74f),(36,1),(44,.4f));
    }

    void ShippingBin()
    {
        // The boards step back above the front rim into the recessed
        // opening. The narrow rear panel holds the hinges.
        Box(1,31,1,15,0,4);
        Box(1,31,0,3,4,10);
        Box(0,3,3,15,4,10);
        Box(29,32,3,15,4,10);
        Across(1,31,8,(12,10),(15,13));
    }

    void SlimeHutch()
    {
        const int width=112;
        var terrace=new[]{(0f,45f),(9f,48f),(103f,48f),(112f,45f)};
        float Return(float x)=>2+Math.Max(0,9-Math.Min(x,width-x));
        Extrude(2,62,0,0,terrace,Return);
        Eaves(3,13,3,(0,45),(9,51),(44,51),(50,58),(60,58),(68,51),(103,51),(112,45));
        foreach(int x in new[]{1,16,31,72,88,104})
        {
            Box(x,x+7,57,64,41,47);
            Box(x,x+7,8,13,47,53);
        }
        Roof(56,64,41,(45,47),(52,55),(60,55),(67,47));
        Turn(26,36,4.4f,3.3f,20,(46,.86f),(52,.86f),(54,1),(55,1),(55,.67f),(49,.61f));
        Roof(0,7,37,(41,40),(46,44),(64,44),(70,40));
        foreach(int x in new[]{7,105})
        {
            Turn(x,4,5,4,20,(1,.78f),(4,1),(24,1),(28,.65f));
            Turn(x,4,2.65f,2.65f,12,(24,1),(31,1));
        }
    }

    // Trace the native water boundary at the prominent changes in the
    // painted stone course. At Z4, source row v gives setback 76-v.
    // The ring is shared by the stone walls and the flat basin surface.
    static readonly (float X,float D)[] PondInside={
        (19,9),(22.5f,9),(26,9),(31,9),(34,9),(38,9),(41,8.75f),(46,8.33f),
        (50,8),(55,8.75f),(59,9.38f),(63,10),(65,17),
        (66,28),(65,39),(66,53),(64,60),(60,62),(52,63.5f),
        (51,64.45f),(43,64.45f),(42,63.5f),(31,63),(24,62),(17,60),(16,50),
        (14.5f,39),(15,25),(15,16)
    };
    void PondRim()
    {
        // Rear cap follows the painted stone silhouettes rather than
        // connecting the two outer corners with a single raised strip.
        // Each rear crest height is projected against the same row as its
        // stone in the native 80px composite.
        (float X,float D,float Z)[] outline={
            (4,0,7),(10,.5f,7.5f),(16,1.2f,7),(20,.45f,8.1f),(24,.45f,8.3f),
            (29,1.2f,7),(34,.45f,8.6f),(39,1.1f,7.4f),(44,.5f,8.1f),
            (50,1.1f,7.4f),(56,.4f,8.55f),(76,0,7),(80,5,7),
            (80,20,8),(79,36,8),(80,59,8),(77,66,8),(69,72,8),(53,72,8.75f),
            (51,72,8.65f),(43,72,8.1f),(42,72,8),(34,72,9),(23,71.5f,8),(9,70,9),(3,61,8),
            (1,47,8),(.5f,23,8),(0,5,7)
        };
        var center=P(40,36,0);
        const float bevel=.25f;
        for(int i=0;i<outline.Length;i++)
        {
            int j=(i+1)%outline.Length;
            Vector3 Outer(int k)=>P(outline[k].X,outline[k].D,outline[k].Z);
            Vector3 Inner(int k)=>P(PondInside[k].X,PondInside[k].D,PondWaterZ);
            var a=Outer(i);var b=Outer(j);var c=Inner(j);var d=Inner(i);
            var topI=Vector3.Lerp(d,a,.015f) with {Z=a.Z-bevel};
            var topJ=Vector3.Lerp(c,b,.015f) with {Z=b.Z-bevel};
            var outwards=(a+b)/2-center;outwards.Z=0;
            Quad(a,b,topJ,topI,Vector3.UnitZ);
            Quad(topI,topJ,c,d,Vector3.UnitZ);
            // Follow the leading face and low toe of the individual
            // painted front stones. The seams sit behind their crowns.
            var footA=a with {Y=i<=11?0:a.Y,Z=0};
            var footB=b with {Y=j<=11?0:b.Y,Z=0};
            if(i<11)
            {
                var edgeA=a with {Y=a.Y+(i>0?.68f:0),Z=a.Z*.64f};
                var edgeB=b with {Y=b.Y+(j<11?.68f:0),Z=b.Z*.64f};
                Quad(footA,footB,edgeB,edgeA,outwards);
                Quad(edgeA,edgeB,b,a,outwards);
            }
            else Quad(footA,footB,b,a,outwards);
            Quad(d,c,c with {Z=0},d with {Z=0},-outwards);
            Quad(footA,d with {Z=0},c with {Z=0},footB,-Vector3.UnitZ);
        }
        PondBucket();
    }

    void PondBucket()
    {
        // The rim appears at rows 59–66. The wider staves below it
        // reach x65–79, and the low shoe reaches x68–76 at row 73.
        const float x=72.5f,d=3.75f;
        const int sides=32;
        (float Z,float X,float D)[] rings={
            (6.75f,5.65f,6.25f),(7.6f,6.4f,5.25f),(10.2f,7.25f,4.1f),
            (12.2f,7.05f,3.8f),(13.25f,6.5f,3.75f),(13.25f,4.65f,2.65f),
            (9.5f,4.3f,2.45f)
        };
        Vector3 Point(int i,int ring)
        {
            float a=i*(2*MathF.PI/sides);
            var r=rings[ring];
            return P(x+r.X*MathF.Cos(a),Math.Max(-.95f,d+r.D*MathF.Sin(a)),r.Z);
        }
        for(int i=0;i<sides;i++)
        {
            for(int k=1;k<rings.Length;k++)
            {
                var a=Point(i,k-1);var b=Point(i+1,k-1);
                var c=Point(i+1,k);var e=Point(i,k);
                var outward=(a+b+c+e)*.25f-P(x,d,(a.Z+c.Z)*.5f);
                Quad(a,b,c,e,k==5?Vector3.UnitZ:k==6?-outward:outward);
            }
            Tri(P(x,d,rings[0].Z),Point(i,0),Point(i+1,0),-Vector3.UnitZ);
            Tri(P(x,d,rings[^1].Z),Point(i,rings.Length-1),Point(i+1,rings.Length-1),Vector3.UnitZ);
        }
    }

    internal const float PondWaterZ=4;
    static void PondWater(List<Facet> triangles,Vector3 scale)
    {
        var center=P(40,36,PondWaterZ)*scale;
        for(int i=0;i<PondInside.Length;i++)
        {
            var a=PondInside[i];var b=PondInside[(i+1)%PondInside.Length];
            triangles.Add(new(center,P(a.X,a.D,PondWaterZ)*scale,P(b.X,b.D,PondWaterZ)*scale,
                Vector3.UnitZ,CastsShadow:false));
        }
    }
}
