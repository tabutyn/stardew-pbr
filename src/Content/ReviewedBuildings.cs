using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The roof, gable and chimney measurements use the unscaled game art
    // camera (screen Y = world Y - Z).
    void BigShed()
    {
        var roof=new (float X,float Z)[]{(0,41),(8,49),(12,53),(18,59),(44,82),(55,87),(57,87),
            (68,82),(94,59),(100,53),(104,49),(112,41)};
        var front=new (float X,float Z)[]{(3,38),(13,49),(18,55),(44,78),(55,83),
            (57,83),(68,78),(94,55),(99,49),(109,38)};
        // The outer timber stops at rows 118 and 119, while the middle
        // footer reaches row 125 of the 127-row draw. Both the body and
        // the overhang turn inward at the far corners.
        float Foot(float x)=>Math.Max(1,12-Math.Min(x,112-x));
        float Back(float x)=>42-Math.Max(0,15-Math.Min(x,112-x));
        Extrude(1,42,0,0,front,Foot,Back);
        // Both shingled ends run continuously to the drip line. Pull
        // only the rear corners in, keeping the front of the pitched
        // tiles ahead of the chamfered wall all the way to the eave.
        float RoofBack(float x)=>Back(x)+Math.Max(0,10-Math.Min(x,112-x));
        // The dark drip line levels out over the ochre fascia for
        // the outer eight columns on either side of the shed.
        float RoofFront(float x)=>1+Math.Max(0,7.6f-Math.Min(x,112-x));
        Extrude(1,42,0,2,roof,RoofFront,RoofBack);
        // Rows zero through five contain the recessed mouth. At
        // row six the chimney is already a straight brick face.
        HollowFlue(80,94,32.5f,38,69,57,91,2,5);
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
        // Row 13 is the weathered lip. Row 14 is already vertical.
        // Chamfer their common edge without moving either masonry course.
        HollowFlue(55,68,20,28,57,46,77,1.5f,5,bevel:.75f);
    }

    void HousePorch()
    {
        // Rows 128–141 are fourteen upright board pixels. The toe
        // is two pixels behind the step and the top is level across both
        // sides, including the six-pixel strip under the right railing.
        Box(0,63,2,52,0,14);
        Box(112,128,2,52,0,14);
        Box(63,112,0,2,0,6);
        Box(63,112,2,52,0,14);
    }

    void HouseFirewood()
    {
        Across(0,50,51,(16,51),(43,57));
        Box(0,49,38,43,14,51);
        Box(0,2,16,38,14,51);
        Box(46,49,16,38,14,51);

        // The painted rounds are packed in alternating rows. Each tuple
        // gives the end grain's centre in the 144px frame and its radius.
        // Derive the depth from the cut face so an end never floats off
        // the log or slides when the camera turns.
        (float x,float y,float radius)[][] courses={
            new[]{(5f,109f,1.65f),(10.5f,108f,2.9f),(16f,109f,1.8f),(21.5f,108f,2.85f),(27f,109f,1.75f),(31f,109f,1.7f),(37f,108f,2.85f),(43f,109f,1.85f)},
            new[]{(6.5f,104f,2.8f),(12f,103f,1.6f),(17f,103f,2.75f),(23f,102f,1.9f),(27f,103f,1.8f),(35f,105f,2.1f),(40f,104f,1.6f),(45f,105f,2.4f)},
            new[]{(5.5f,98f,2.3f),(11f,99f,2.9f),(17f,99f,1.7f),(22f,100f,2.85f),(28f,99f,1.7f),(33f,100f,2.9f),(38f,99f,1.7f),(43f,100f,2.25f)},
            new[]{(5f,94f,1.75f),(9f,94f,1.75f),(15f,95f,2.75f),(20f,93f,1.8f),(26f,94f,2.85f),(32f,94f,1.6f),(36f,94f,1.6f),(42f,95f,2.9f)},
            new[]{(4f,91f,1.55f),(7f,91f,1.55f),(10f,91f,1.55f),(14.5f,91f,2.8f),(20f,88f,1.7f),(23f,90f,2.85f),(28f,88f,1.7f),(32f,88f,1.7f),(39f,91f,2.8f),(45f,92f,1.75f)},
            new[]{(6.5f,83f,2.8f),(11f,83f,1.8f),(15f,87f,1.7f),(18f,87f,1.7f),(26f,85f,1.8f),(30f,88f,1.7f),(35.5f,85f,2.9f),(40f,88f,1.75f),(44f,88f,1.65f)}
        };
        for(int row=0;row<courses.Length;row++)
        foreach(var (x,y,r) in courses[row])
        {
            float z=row==0?14+r:16+4.65f*row;
            float front=144-y-z;
            var center=P(x,front,z);
            var back=P(x,38,z);
            static Vector3 Rim(int step)
            {
                float angle=step*MathF.PI/4;
                return new(MathF.Cos(angle),0,MathF.Sin(angle));
            }
            for(int k=0;k<8;k++)
            {
                var a=Rim(k);
                var b=Rim(k+1);
                var radial=Vector3.Normalize(a+b);
                var shoulder=center-Vector3.UnitY*.45f;
                Tri(center,center+a*(r-.32f),center+b*(r-.32f),Vector3.UnitY);
                Quad(center+a*(r-.32f),center+b*(r-.32f),shoulder+b*r,shoulder+a*r,
                    Vector3.Normalize(Vector3.UnitY+radial));
                Quad(shoulder+a*r,shoulder+b*r,back+b*r,back+a*r,radial);
                Tri(back,back+a*r,back+b*r,-Vector3.UnitY);
            }
        }
    }

    void HouseMailbox()
    {
        // Local 12 x 32. The red flag occupies the rightmost column
        // of the lid alone. The timber post stops short of either side.
        Box(3,8,1,5,0,17);
        Box(2,7,1,4,0,2);
        Box(2,10,0,6,17,19);
        Roof(0,8,18,(0,22),(1,24),(10,24),(11,22));
        Box(10,12,1,7,23,25);
    }

    void HollowFlue(float left,float right,float front,float rear,float leftSeat,float rightSeat,
        float top,float rim,float recess,float bevel=0)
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
            if(bevel>0 && i==0)
            {
                var lo=a-Vector3.UnitZ*(bevel*.5f);
                var hi=b-Vector3.UnitZ*(bevel*.5f);
                Quad(seat[i],seat[j],hi,lo,walls[i]);
                a-=Vector3.UnitY*bevel;b-=Vector3.UnitY*bevel;
                Quad(lo,hi,b,a,Vector3.UnitY+Vector3.UnitZ);
            }
            else if(bevel>0 && i is 1 or 3)
            {
                // Both ends share the beveled front corner.
                var corner=i==1?a:b;
                var outer=corner-Vector3.UnitZ*(bevel*.5f);
                if(i==1)a-=Vector3.UnitY*bevel;
                else b-=Vector3.UnitY*bevel;
                Quad(seat[i],seat[j],b,a,walls[i]);
                Tri(i==1?seat[i]:seat[j],outer,i==1?a:b,walls[i]);
            }
            else Quad(seat[i],seat[j],b,a,walls[i]);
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

    void DeluxeCoop()
    {
        // At native x=2..7 the last occupied rows are 107,108,109,
        // 110,110,111. Mirror that turn at the right end of the facade.
        // The long horizontal rails are paint on the same flat boards.
        (float X,float D)[] toe={(2,4.6f),(3.5f,2.95f),(4.5f,1.95f),(5.5f,1.24f),
            (6.5f,.65f),(7.5f,.28f),(9,0)};
        float Turn(float x)=>toe.FirstOrDefault(p=>p.X==MathF.Min(x,96-x)).D;
        float Wall(float x)=>MathF.Min(60,32+MathF.Min(x,96-x));
        var edge=toe.Select(p=>p.X).ToArray();
        var opposite=edge.Reverse().Select(x=>96-x).ToArray();
        void Panel(float bottom,IEnumerable<float> xs)
        {
            var profile=xs.Select(x=>(x,Wall(x))).ToArray();
            Extrude(0,0,bottom,0,profile,Turn,x=>Turn(x)+3);
        }
        var door=AnimalDoor(Design.DeluxeCoop);
        float right=door.Left+door.Width;
        Panel(0,edge.Append((float)door.Left));
        Panel(door.Height,new[]{(float)door.Left,28,right});
        Panel(0,new[]{right,68}.Concat(opposite));
        // Side walls start behind the rounded returns. No full-depth
        // box or projecting posts run through the corners of the facade.
        Extrude(0,40,0,0,edge.Take(4).Select(x=>(x,Wall(x))).ToArray(),x=>Turn(x)+3);
        Extrude(0,40,0,0,opposite.TakeLast(4).Select(x=>(x,Wall(x))).ToArray(),x=>Turn(x)+3);
        Roof(40,43,0,(2,34),(28,60),(68,60),(94,34));

        // Rows 3 and 50 are the far and near edges of the central
        // shingle course. The soffit clears the gable on both slopes.
        Extrude(-3,44,0,5,new[]{(0f,37f),(28f,65f),(68f,65f),(96f,37f)},
            x=>x is 0 or 96?0:-3, x=>x is 0 or 96?43:44);
        Box(9,10,43,44,46,61);
        Box(1,17,43,44,55,56);
        Roof(43,44,59,(4,64),(6,67),(10,61),(15,65));
    }

    const int CoopPostEnd=61,BigCoopPostEnd=77;

    void CoopShell(Design design,int width)
    {
        if(design==Design.DeluxeCoop){DeluxeCoop();return;}
        (float X,float Z)[] roof=design==Design.Coop
            ?new[]{(0f,33f),(4f,36f),(16f,49f),(30f,65f),(34f,65f),(48f,52f),(64f,35f)}
            :new[]{(0f,32f),(30f,63f),(50f,63f),(80f,32f)};
        const float lip=3,door=32;
        var wall=roof.Select(p=>(p.X,Z:p.Z-lip)).ToArray();
        if(design==Design.BigCoop)
        {
            // End the timber post at the dark line x76. Keep the full
            // roof width, including the unsupported lip above the straw.
            float height=wall[^1].Z+(width-BigCoopPostEnd)*
                (wall[^2].Z-wall[^1].Z)/(width-wall[^2].X);
            width=BigCoopPostEnd;
            wall[^1]=(width,height);
            Roof(0,3,16,wall);
        }
        if(design==Design.Coop)
        {
            // The native left toe ends on rows 101, 103, 104,
            // 105, 106, 107, and 108 as it turns into the front.
            // Fit one rounding on the wall, from the shoe to the gable.
            (float X,float D)[] toe={(2,7.75f),(3.5f,5.55f),(4.5f,4.35f),(5.5f,3.38f),
                (6.5f,2.43f),(7.5f,1.65f),(8.5f,1.02f),(9.5f,.48f),(11,.1f),(13,0)};
            float Front(float x)=>toe.FirstOrDefault(p=>p.X==x).D;
            // The gable eaves remain independent of the rounded wall.
            var left=toe.Select(p=>(p.X,30+Math.Min(4,p.X)*.75f+
                Math.Max(0,p.X-4)*13/12)).Append((16f,46f))
                .Append((30f,62f)).Append((door,62f)).ToArray();
            Extrude(0,0,0,0,left,Front,x=>Front(x)+3);
            width=CoopPostEnd;
            Roof(0,3,16,(door,62),(34,62),(48,49),(width,32+3*17f/16));
            Extrude(0,40,0,0,new[]{(2f,29f),(3.5f,29f)},x=>Front(x)+2);
        }
        else Box(1,door,0,3,0,16);
        if(design==Design.BigCoop)
        {
            Box(door+16,width,0,3,0,16);
            Box(1,3,3,45,0,29);
            float slope=(wall[^2].Z-wall[^1].Z)/(width-wall[^2].X);
            Roof(3,45,0,(width-3,wall[^1].Z+3*slope),wall[^1]);
        }
        else
        {
            Box(door+16,width,0,3,0,16);
            Box(width-4,width,3,40,0,29);
        }
        int roofBack=design==Design.Coop?43:48;
        // Extend the short west pitch without scaling the ridge or the
        // adjoining pen. The exposed rear edge recedes into the main roof.
        if(design==Design.Coop)
            Extrude(43,48,0,lip,new (float X,float Z)[]{(0,33),(4,36),(16,49),(24,58)},
                backAt:x=>48-Math.Max(0,x-8)*5/16);
        Roof(roofBack-3,roofBack-1,0,wall);
        Eaves(0,roofBack,lip,roof);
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
        // Move the irregular silhouette into plan. Row differences
        // describe each block's depth, never a slope across its top.
        static float Rim(int k)=>k<=11?5:8;
        (float X,float D)[] outline={
            (4,0),(10,0),(16,0),(20,0),(24,0),(29,0),(34,0),(39,0),(44,0),
            (50,0),(56,0),(76,0),(80,5),(80,20),(79,36),(80,59),(77,66),
            (69,72),(53,72),(51,72),(43,72),(42,72),(34,72),(23,71.5f),(9,70),
            (3,64),(1,47),(.5f,23),(0,5)
        };
        var center=P(40,36,0);
        for(int i=0;i<outline.Length;i++)
        {
            int j=(i+1)%outline.Length;
            Vector3 Outer(int k)=>P(outline[k].X,outline[k].D,Rim(k));
            Vector3 Inner(int k)
            {
                // The front stones occlude the water up to their inner
                // top edge. Keep that edge on the measured waterline.
                float z=Rim(k);
                float d=PondInside[k].D-(k<=11?z-PondWaterZ:0);
                return P(PondInside[k].X,d,z);
            }
            var a=Outer(i);var b=Outer(j);var c=Inner(j);var d=Inner(i);
            // The stones have a single cap and a plumb face.
            // Painted highlights are not a second lip around the rim.
            var outwards=(a+b)/2-center;outwards.Z=0;
            Quad(a,b,c,d,Vector3.UnitZ);
            var footA=a with {Z=0};
            var footB=b with {Z=0};
            Quad(footA,footB,b,a,outwards);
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
