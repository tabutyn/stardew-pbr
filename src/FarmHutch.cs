using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const int HutchWidth=112;
    const float HutchTerrace=36,HutchGrateBed=33,HutchFront=2,HutchRear=64;
    internal static bool HutchToeShadow(int row,byte alpha)=>row is >=109 and <112 && alpha<255;
    static readonly (float Left,float Right)[] hutchMerlons={(16,25),(32,41),(71,80),(87,96)};

    void SlimeHutch()
    {
        // The corner courses turn 45 degrees in plan before meeting the
        // broad wall. Above that wall, the parapet is set behind the door.
        const float shoulder=15;
        float Foot(float x)=>HutchFront+Math.Max(0,shoulder-Math.Min(x,HutchWidth-x));
        // The grate has a lower stone bed under the open gaps.
        var lower=new[]{(0f,HutchGrateBed),(shoulder,HutchGrateBed),
            (HutchWidth-shoulder,HutchGrateBed),(112f,HutchGrateBed)};
        Extrude(HutchFront,HutchRear,0,0,lower,x=>Foot(x)+3);
        Extrude(HutchFront,HutchRear,HutchGrateBed,0,new[]{(0f,HutchTerrace),(shoulder,HutchTerrace),(45f,HutchTerrace)},x=>Foot(x)+3);
        Extrude(HutchFront,HutchRear,HutchGrateBed,0,new[]{(67f,HutchTerrace),(112f-shoulder,HutchTerrace),(112f,HutchTerrace)},x=>Foot(x)+3);
        Box(45,67,5,42,HutchGrateBed,HutchTerrace);
        Box(45,67,54,HutchRear,HutchGrateBed,HutchTerrace);
        HutchWall(Foot);
        HutchRoof();

        // The lower terrace cap does not replace the plumb stone face.
        // Continue the diagonal course right up to the crenellations.
        // The front stones below them are a single upright face.
        Extrude(HutchFront,20,HutchTerrace,0,
            new[]{(0f,43f),(shoulder,43f),(HutchWidth-shoulder,43f),(112f,43f)},Foot);
        HutchParapets();
        HutchFacade();
        HutchChimney();
        int firstTank=faces.Count;
        HutchTank();
        int endTank=faces.Count;
        static Vector3 Mirror(Vector3 p)=>p with {X=HutchWidth-p.X};
        for(int i=firstTank;i<endTank;i++)
        {
            var (a,b,c,normal)=faces[i];
            Tri(Mirror(a),Mirror(c),Mirror(b),normal with {X=-normal.X});
        }
    }

    void HutchWall(Func<float,float> foot)
    {
        const float wall=HutchTerrace;
        float Recess(float x)=>foot(x)+3;
        (float X,float Z)[] left={(0,wall),(15,wall),(18,wall)};
        (float X,float Z)[] right={(94,wall),(97,wall),(112,wall)};
        Extrude(HutchFront,5,0,0,left,foot,Recess);
        Extrude(HutchFront,5,0,0,right,foot,Recess);
        Box(36,46,2,5,0,wall);
        Box(66,76,2,5,0,wall);
        Box(46,66,4.5f,5.5f,2,wall);

        foreach(int x in new[]{18,76})
        {
            Box(x,x+18,2,5,0,17.5f);
            Box(x,x+18,2,5,32.5f,wall);
            Box(x,x+2,2,5,17.5f,32.5f);
            Box(x+16,x+18,2,5,17.5f,32.5f);
            foreach(int bar in new[]{4,9,14})Box(x+bar,x+bar+1.75f,2.65f,5,17.5f,32.5f);
        }

        // Follow the last opaque stone row along the toe. The dim,
        // translucent fringe beyond it remains ground color.
        (float X,float Z)[] plinth={(0,3),(16,3),(96,3),(112,3)};
        float Toe(float x)=>Math.Max(0,8-Math.Min(x,112-x)*.5f);
        Extrude(0,19,0,0,plinth,Toe);
        Box(46,66,0,5,0,2);
    }

    void HutchRoof()
    {
        // The two roof fixtures are mostly horizontal. The grate uses
        // separate bars and the wood hatch sits on its inset stone frame.
        const float grateLeft=45,grateRight=67,grateNear=42,grateFar=54;
        const float hatchLeft=75,hatchRight=95,hatchNear=32,hatchFar=51;
        Box(grateLeft,grateRight,grateNear,grateNear+1,HutchGrateBed,37);
        Box(grateLeft,grateRight,grateFar-1,grateFar,HutchGrateBed,37);
        Box(grateLeft,grateLeft+2,grateNear+1,grateFar-1,HutchGrateBed,37);
        Box(grateRight-2,grateRight,grateNear+1,grateFar-1,HutchGrateBed,37);
        foreach(float x in new[]{48.5f,54.5f,60.5f})
            Box(x,x+1.5f,grateNear+1,grateFar-1,HutchGrateBed,37);

        Box(hatchLeft,hatchRight,hatchNear,hatchFar,HutchTerrace,37.25f);
        Box(77,93,34,49,37.25f,38.25f);
    }

    void HutchParapets()
    {
        Box(2,110,57,64,HutchTerrace,37);
        Box(11,101,13,19,HutchTerrace,38);
        // The front corners turn through the painted 45-degree courses.
        // Both walls have vertical faces and a common roofward course.
        (float X,float Z)[] west={(0,50),(15,50)};
        (float X,float Z)[] east={(97,50),(112,50)};
        Extrude(2,6,43,0,west,x=>17-x,x=>21-x);
        Extrude(2,6,43,0,east,x=>x-95,x=>x-91);
        foreach(var (left,right) in hutchMerlons)
        {
            Box(left,right,57,63,37,44.25f);
            Box(left,right,14,18,38,46);
        }

        (float X,float Z)[] arch={(44,39),(47,42),(48,45),(52,50),(60,50),(64,45),(65,42),(68,39)};
        Roof(57,62,37,arch);
        Roof(13,18,38,arch.Select(p=>(p.X,p.Z+1.5f)).ToArray());
        foreach(float x in new[]{0,105})
        {
            Box(x,x+7,20,61,HutchTerrace,39);
            if(x==0)Roof(55,63,39,(0,39.75f),(2,42),(7,42));
            else Roof(55,63,39,(105,42),(110,42),(112,39.75f));
            Box(x,x+7,42,49,39,44);
            // The side finial reaches above the 50-high front corner.
            // Its back edge still ends on the native stone course.
            Box(x,x+7,18,25,39,51);
            Box(x,x+7,18,23,38,41);
        }
    }

    void HutchFacade()
    {
        // A shallow projecting stone hood sits above the centered doors.
        // The dark grille and timber door paint stay on the upright wall.
        Roof(.25f,4,32,(39,32),(44,37),(68,37),(73,32));
        // At the centre the crest starts on row 42. Leave the roof
        // above it clear and align the shallow lip with the next course.
        Roof(2,9,43,(44,43),(48,49),(52,60.5f),(60,60.5f),(64,49),(68,43));
        Box(43,47,1,3,0,32);
        Box(65,69,1,3,0,32);
    }

    void HutchChimney()
    {
        const float x=25.5f,d=37.5f,rim=51.5f;
        const int sides=20;
        for(int i=0;i<sides;i++)
        {
            Vector3 At(int j,float rx,float rd,float z)
            {
                float angle=2*MathF.PI*j/sides;
                return P(x+rx*MathF.Cos(angle),d+rd*MathF.Sin(angle),z);
            }
            var a=At(i,3.2f,2.65f,HutchTerrace);var b=At(i+1,3.2f,2.65f,HutchTerrace);
            var c=At(i+1,4.25f,3.4f,rim);var e=At(i,4.25f,3.4f,rim);
            var f=At(i+1,2.45f,2.1f,rim);var g=At(i,2.45f,2.1f,rim);
            var h=At(i+1,2.45f,2.1f,46);var k=At(i,2.45f,2.1f,46);
            var outward=(c+e)*.5f-P(x,d,rim);
            Quad(a,b,c,e,outward);
            Quad(e,c,f,g,Vector3.UnitZ);
            Quad(g,f,h,k,-outward);
            Tri(P(x,d,HutchTerrace),b,a,-Vector3.UnitZ);
            Tri(P(x,d,46),k,h,Vector3.UnitZ);
        }
    }

    void HutchTank()
    {
        const float center=8;
        Turn(center,4.2f,7.75f,4.2f,24,(0,1),(2.75f,1),(4.5f,.77f));
        Turn(center,4.7f,5.4f,3.8f,24,(3,.75f),(6,1),(23.5f,1),(26.5f,.76f),(27.5f,.62f));
        Turn(center,5,2.65f,2.6f,16,(26,1),(29,1));

        // The painted inlet rises off the tank, then turns into the stone.
        // Only the pipe is curved. Its connection has the same yaw as
        // the chamfered wall it meets.
        var path=new[]{P(center,5,27),P(7,5.5f,31),P(7.4f,7.25f,35),
            P(11.5f,9.75f,36.5f),P(14,10.5f,36.5f)};
        const int sides=12;
        Vector3 At(int k,int side)
        {
            var along=Vector3.Normalize(path[Math.Min(k+1,path.Length-1)]-path[Math.Max(0,k-1)]);
            var across=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,along));
            var up=Vector3.Cross(along,across);
            float a=2*MathF.PI*side/sides;
            return path[k]+1.65f*(across*MathF.Cos(a)+up*MathF.Sin(a));
        }
        for(int i=0;i<sides;i++)
        {
            for(int j=1;j<path.Length;j++)
            {
                var a=At(j-1,i);var b=At(j-1,i+1);var c=At(j,i+1);var e=At(j,i);
                Quad(a,b,c,e,(a+b+c+e)*.25f-(path[j-1]+path[j])*.5f);
            }
            Tri(path[0],At(0,i),At(0,i+1),path[0]-path[1]);
            Tri(path[^1],At(path.Length-1,i),At(path.Length-1,i+1),path[^1]-path[^2]);
        }
    }
}
