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
        var front=new (float X,float Z)[]{(2,39),(12,49),(18,55),(44,78),(55,83),
            (57,83),(68,78),(94,55),(100,49),(110,39)};
        // Carry the clipped corners through both the wall and the roof
        // so the shadow field uses the same outline as the visible solid.
        float Corner(float x)=>Math.Max(0,12-Math.Min(x,112-x));
        Extrude(1,43,0,0,front,x=>1+Corner(x),x=>43-Corner(x));
        Extrude(0,40,0,4,roof,Corner,x=>40-Corner(x));
        HollowFlue(80,94,28,35,69,57,91,2,5);
    }

    void StoneCabin()
    {
        // The planked deck is shallow, with an upright stone wall set back
        // behind it. Nothing raises the painted grain to the wall height.
        Box(0,80,0,24,0,4);
        Gable(12,38,4,2,10,40,4,(0,31),(38,72),(42,72),(80,31));
        Box(32,47,5,12,0,6);
        Box(71,75,3,8,4,17);
        Box(67,79,3,10,16,22);
        Box(77,79,4,6,20,30);
        HollowFlue(55,68,22,28,56,42,77,2,5);
    }

    void HousePorch()
    {
        Box(0,63,2,15,0,10);
        Box(112,128,2,15,0,10);
        Box(0,128,15,52,0,12);
        Box(63,112,0,4,0,4);
        Box(63,112,4,9,0,8);
        Box(63,112,9,15,0,12);
        Box(1,63,7,15,10,12);
        Box(112,128,7,15,10,12);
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
        const float x=91.5f,d=30;
        const int sides=16;
        Turn(x,d,2.65f,2.2f,sides,(55,.88f),(69,.88f),(70,1),(71,1));
        for(int i=0;i<sides;i++)
        {
            Vector3 Foot(int j,float radius,float lift)
            {
                float angle=j*(2*MathF.PI/sides);
                float dx=radius*MathF.Cos(angle);
                return P(x+dx,d+radius*MathF.Sin(angle),58.125f-dx*.25f+lift);
            }
            var a=Foot(i,2.8f,-.6f);var b=Foot(i+1,2.8f,-.6f);
            var c=Foot(i+1,2.75f,1.1f);var e=Foot(i,2.75f,1.1f);
            Quad(a,b,c,e,(a+b)*.5f-P(x,d,58));
            Quad(e,c,Foot(i+1,1.8f,1.1f),Foot(i,1.8f,1.1f),Vector3.UnitZ);
        }
    }

    void CoopShell(Design design,int width)
    {
        (float X,float Z)[] roof=design switch
        {
            Design.Coop=>new[]{(0f,37f),(16f,51f),(30f,65f),(34f,65f),(48f,52f),(64f,36f)},
            Design.DeluxeCoop=>new[]{(0f,35f),(16f,46f),(30f,64f),(66f,64f),(82f,47f),(96f,35f)},
            _=>new[]{(0f,32f),(30f,63f),(50f,63f),(80f,32f)}
        };
        const float lip=3,door=32;
        var wall=roof.Select(p=>(p.X,Z:p.Z-lip)).ToArray();
        // Under the deluxe coop's projecting horizontal rail, panels
        // return into the wall on both sides of the actual animal opening.
        Roof(0,3,16,wall);
        if(design==Design.DeluxeCoop)
        {
            Box(1,8,3,6,0,16);
            Box(8,22,0,4,0,16);
            Box(22,door,3,6,0,16);
            Box(door+16,width-1,3,6,0,16);
            Box(1,door,0,3,15,18);
            Box(door+16,width-1,0,3,15,18);
            Box(2,4,0,4,0,16);
            Box(width-4,width-2,0,4,0,16);
        }
        else
        {
            Box(1,door,0,3,0,16);
            Box(door+16,width-1,0,3,0,16);
        }
        Box(1,3,3,45,0,29);
        Box(width-3,width-1,3,45,0,29);
        int roofBack=design==Design.Coop?43:48;
        Roof(roofBack-3,roofBack-1,0,wall);
        Eaves(0,roofBack,lip,roof);
    }

    void DesertObelisk()
    {
        Turn(24,16,21.5f,14.5f,24,(0,.88f),(5,1),(82,1),(94,1));
        ObeliskBowl(24,94,98,94,21.5f,14.5f);
    }

    void EarthObelisk()
    {
        // Fine radial steps keep the painted shaft cylindrical in side
        // lighting. The swirl remains paint inside a lowered bowl.
        const int sides=48;
        TurnRings(24,16,24,15,sides,false,(0,.92f),(3,.96f),(94,.96f),(96,1));
        ObeliskBowl(sides,96,98,92,24,15);
    }

    void ObeliskBowl(int sides,float shoulder,float crest,float bottom,float rx,float rd)
    {
        for(int i=0;i<sides;i++)
        {
            Vector3 At(int j,float radius,float z)
            {
                float a=j*(2*MathF.PI/sides);
                return P(24+rx*radius*MathF.Cos(a),16+rd*radius*MathF.Sin(a),z);
            }
            var outer=At(i,1,shoulder);var outerNext=At(i+1,1,shoulder);
            var ridge=At(i,.97f,crest);var ridgeNext=At(i+1,.97f,crest);
            var inner=At(i,.77f,crest);var innerNext=At(i+1,.77f,crest);
            var dish=At(i,.64f,bottom);var dishNext=At(i+1,.64f,bottom);
            Quad(outer,outerNext,ridgeNext,ridge,(outer+outerNext)/2-P(24,16,shoulder)+Vector3.UnitZ);
            Quad(ridge,ridgeNext,innerNext,inner,Vector3.UnitZ);
            Quad(inner,innerNext,dishNext,dish,P(24,16,crest)-(inner+innerNext)/2+Vector3.UnitZ);
            Tri(P(24,16,bottom),dish,dishNext,Vector3.UnitZ);
        }
    }

    void ShedShell()
    {
        var eaves=new[]{(2f,33f),(10f,41f),(38f,69f),(55f,77f),(57f,77f),(74f,69f),(102f,41f),(110f,33f)};
        var walls=eaves.Select(p=>(p.Item1,p.Item2-6)).ToArray();
        float Front(float x)=>1+Math.Max(0,10-Math.Min(x,112-x));
        Extrude(1,46,0,0,walls,Front);
        Eaves(0,48,6,eaves);
    }

    void GoldClock()
    {
        // The wide gold panels at the foot are seen on the top of a
        // shallow plinth. The narrower case and dial rise behind them.
        var baseEdge=new[]{(0f,6f),(6f,6f),(42f,6f),(48f,6f)};
        Extrude(0,30,0,0,baseEdge,x=>Math.Max(0,6-Math.Min(x,48-x)),
            x=>30-Math.Max(0,6-Math.Min(x,48-x)));
        Box(6,42,8,28,6,39);
        Roof(9,27,38,(7,60),(14,68),(34,68),(41,60));
        Dial(24,8,37,19,19);
    }

    void Dial(float x,float d,float z,float rx,float rz)
    {
        const int sides=28;
        Vector3 Ring(int i,float depth)
        {
            float angle=i*(2*MathF.PI/sides);
            return P(x+rx*MathF.Cos(angle),depth,z+rz*MathF.Sin(angle));
        }
        for(int i=0;i<sides;i++)
        {
            var a=Ring(i,d);var b=Ring(i+1,d);
            Tri(P(x,d,z),a,b,Vector3.UnitY);
            Quad(a,Ring(i,d+2),Ring(i+1,d+2),b,(a+b)*.5f-P(x,d,z));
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

    void PondRim()
    {
        // One continuous chamfered masonry ring around the stock water
        // layer. The near stones are lower than the rear lip in the art.
        var outline=new (float X,float D)[]{(9,0),(71,0),(79,8),(79,63),
            (71,72),(9,72),(1,63),(1,8)};
        var inner=new (float X,float D)[]{(14,9),(66,9),(69,14),(69,60),
            (66,64),(14,64),(11,60),(11,14)};
        var center=P(40,36,0);
        for(int i=0;i<outline.Length;i++)
        {
            int j=(i+1)%outline.Length;
            Vector3 Point((float X,float D) p,float rise)=>P(p.X,p.D,rise);
            float Height(int k)=>outline[k].D<=8?8:9;
            var a=Point(outline[i],Height(i));var b=Point(outline[j],Height(j));
            var c=Point(inner[j],Height(j));var d=Point(inner[i],Height(i));
            var floor=new Vector3(0,0,1);
            var outwards=(a+b)/2-center;outwards.Z=0;
            Quad(a,b,c,d,floor);
            Quad(a with {Z=0},b with {Z=0},b,a,outwards);
            Quad(d,c,c with {Z=0},d with {Z=0},-outwards);
            Quad(a with {Z=0},d with {Z=0},c with {Z=0},b with {Z=0},-floor);
        }
        // The native bucket sits on the front-right stone course.
        Turn(73,9,6,5,28,(8,.78f),(14,.93f),(16,1),(16,.73f),(11,.68f));
    }

    internal const float PondWaterZ=4;
    static void PondWater(List<Facet> triangles,Vector3 scale)
    {
        var a=P(11,9,PondWaterZ)*scale;var b=P(69,9,PondWaterZ)*scale;
        var c=P(69,64,PondWaterZ)*scale;var d=P(11,64,PondWaterZ)*scale;
        triangles.Add(new(a,b,c,Vector3.UnitZ,CastsShadow:false));
        triangles.Add(new(c,d,a,Vector3.UnitZ,CastsShadow:false));
    }
}
