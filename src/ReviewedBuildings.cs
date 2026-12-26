using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The roof, gable and chimney measurements use the unscaled game art
    // camera (screen Y = world Y - Z).
    void BigShed()
    {
        var roof=new (float X,float Z)[]{(0,41),(18,59),(44,82),(55,87),(57,87),
            (68,82),(94,59),(112,41)};
        var front=new (float X,float Z)[]{(2,39),(12,49),(18,55),(44,78),(55,83),
            (57,83),(68,78),(94,55),(100,49),(110,39)};
        // The corner boards turn into the two side walls, with the same
        // diagonal at both ends of the facade.
        Extrude(1,43,0,0,front,x=>1+Math.Max(0,10-Math.Min(x-2,110-x)));
        Eaves(0,40,4,roof);
        HollowFlue(80,94,35,42,43,85,2,5);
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
        HollowFlue(55,68,33,39,33,67,2,5);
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

    void HollowFlue(float left,float right,float front,float rear,float bottom,float top,float rim,float recess)
    {
        // The shallow recess also registers the dark mouth in the sprite.
        // Its front lip projects to the first light brick row below it.
        Box(left,right,front,rear,bottom,top-recess);
        Box(left,right,front,front+rim,top-recess,top);
        Box(left,right,rear-rim,rear,top-recess,top);
        Box(left,left+rim,front+rim,rear-rim,top-recess,top);
        Box(right-rim,right,front+rim,rear-rim,top-recess,top);
    }

    void CoopShell(Design design,int width)
    {
        float middle=width*.5f;
        float crown=design==Design.Coop?61:63;
        float flat=design==Design.Coop?3:10;
        var roof=new (float X,float Z)[]{(0,32),(middle-flat,crown),(middle+flat,crown),(width,32)};
        var wall=roof.Select(p=>(p.X,Z:p.Z-3)).ToArray();
        // The siding is one plane beneath the roof. The two sides and
        // lintel frame the painted 16-pixel door opening.
        const float door=32;
        Roof(0,3,16,wall);
        Box(1,door,0,3,0,16);
        Box(door+16,width-1,0,3,0,16);
        Box(1,3,3,45,0,29);
        Box(width-3,width-1,3,45,0,29);
        Roof(45,47,0,wall);
        Eaves(0,48,3,roof);
    }

    void DesertObelisk()
    {
        // The swirl is painted in a shallow bowl inside an oval gold rim.
        Turn(24,16,21.5f,14.5f,24,(0,.88f),(5,1),(82,1),(94,1));
        var up=Vector3.UnitZ;
        for(int i=0;i<24;i++)
        {
            Vector3 At(int j,float radius,float z)
            {
                float a=j*(2*MathF.PI/24);
                return P(24+21.5f*radius*MathF.Cos(a),16+14.5f*radius*MathF.Sin(a),z);
            }
            var outer=At(i,1,94);var outerNext=At(i+1,1,94);
            var ridge=At(i,.97f,98);var ridgeNext=At(i+1,.97f,98);
            var inner=At(i,.77f,98);var innerNext=At(i+1,.77f,98);
            var dish=At(i,.65f,94);var dishNext=At(i+1,.65f,94);
            Quad(outer,outerNext,ridgeNext,ridge,(outer+outerNext)/2-P(24,16,94)+up);
            Quad(ridge,ridgeNext,innerNext,inner,up);
            Quad(inner,innerNext,dishNext,dish,P(24,16,98)-(inner+innerNext)/2+up);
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
        Turn(74,7,5,4,10,(8,.74f),(16,1));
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
