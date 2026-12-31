using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    const int HutchWidth=112;
    const float HutchTerrace=46,HutchGrateBed=43,HutchFront=2,HutchRear=50,
        HutchCourse=50,HutchPeg=57;
    internal static bool HutchToeShadow(int row,byte alpha)=>row is >=109 and <112 && alpha<255;
    static readonly (float Left,float Right)[] hutchMerlons={(16,25),(32,41),(71,80),(87,96)};

    void SlimeHutch()
    {
        // The corner courses turn 45 degrees in plan before meeting the
        // broad wall. Above that wall, the parapet follows the same outline.
        const float shoulder=15;
        float Foot(float x)=>HutchFront+Math.Max(0,shoulder-Math.Min(x,HutchWidth-x));
        // The grate has a lower stone bed under the open gaps.
        var lower=new[]{(0f,HutchGrateBed),(shoulder,HutchGrateBed),
            (HutchWidth-shoulder,HutchGrateBed),(112f,HutchGrateBed)};
        Extrude(HutchFront,HutchRear,0,0,lower,x=>Foot(x)+3);
        Extrude(HutchFront,HutchRear,HutchGrateBed,0,new[]{(0f,HutchTerrace),(shoulder,HutchTerrace),(45f,HutchTerrace)},x=>Foot(x)+3);
        Extrude(HutchFront,HutchRear,HutchGrateBed,0,new[]{(67f,HutchTerrace),(112f-shoulder,HutchTerrace),(112f,HutchTerrace)},x=>Foot(x)+3);
        Box(45,67,5,32,HutchGrateBed,HutchTerrace);
        Box(45,67,44,HutchRear,HutchGrateBed,HutchTerrace);
        HutchWall(Foot);
        HutchRoof();

        HutchParapets(Foot);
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
        // The emblem above the door is painted on the same masonry
        // course as both sides. Recess only the doorway below the hood.
        Box(46,66,4.5f,5.5f,2,32);
        Box(46,66,2,5,32,wall);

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
        const float grateLeft=45,grateRight=67,grateNear=32,grateFar=44;
        const float hatchLeft=75,hatchRight=95,hatchNear=22,hatchFar=41;
        Box(grateLeft,grateRight,grateNear,grateNear+1,HutchGrateBed,47);
        Box(grateLeft,grateRight,grateFar-1,grateFar,HutchGrateBed,47);
        Box(grateLeft,grateLeft+2,grateNear+1,grateFar-1,HutchGrateBed,47);
        Box(grateRight-2,grateRight,grateNear+1,grateFar-1,HutchGrateBed,47);
        foreach(float x in new[]{48.5f,54.5f,60.5f})
            Box(x,x+1.5f,grateNear+1,grateFar-1,HutchGrateBed,47);

        Box(hatchLeft,hatchRight,hatchNear,hatchFar,HutchTerrace,47.25f);
        Box(77,93,24,39,47.25f,48.25f);
    }

    void HutchParapets(Func<float,float> foot)
    {
        // Pale diagonals run from the side merlons at x7/105 to the
        // first front merlons at x16/96. They are the LOW course.
        // At Z50 the back edge follows source row 43 + (x - 7).
        // Leave the dark roof behind that line and rise only at the ends.
        (float X,float Z)[] course={(0,HutchCourse),(7,HutchCourse),(15,HutchCourse),
            (16,HutchCourse),(18,HutchCourse),(94,HutchCourse),(96,HutchCourse),
            (97,HutchCourse),(105,HutchCourse),(112,HutchCourse)};
        float Rear(float x)=>x is >=18 and <=94 ? 6 : Math.Min(19,26-Math.Min(x,HutchWidth-x));
        Extrude(2,10,HutchTerrace,0,course,foot,Rear);
        Box(7,105,45,HutchRear,HutchTerrace,HutchCourse);
        foreach(var (left,right) in hutchMerlons)
        {
            Box(left,right,HutchFront,5,HutchCourse,HutchPeg);
            Box(left,right,45,HutchRear,HutchCourse,HutchPeg);
        }
        foreach(int side in new[]{0,105})
        {
            // The three pale runs are at d=13..18, 27..34 and
            // 42..47. The dark run before the middle cap is its face.
            (float X,float Z)[] Edge(float z)=>new[]{((float)side,z),(side+7f,z)};
            Extrude(0,HutchRear,HutchTerrace,0,Edge(HutchCourse),x=>foot(x)+4);
            Extrude(0,19,HutchCourse,0,Edge(HutchPeg),foot);
            Box(side,side+7,27,35,HutchCourse,HutchPeg);
            Box(side,side+7,42,48,HutchCourse,HutchPeg);
        }
        // Matching arched keystones sit proud of the two straight runs.
        (float X,float Z)[] arch={(44,50),(48,54),(49,59),(52,63),(60,63),(63,59),(64,54),(68,50)};
        Roof(HutchFront,7,HutchCourse,arch);
        Roof(44,49,HutchCourse,arch);
    }

    void HutchFacade()
    {
        // A shallow projecting stone hood sits above the centered doors.
        // The dark grille and timber door paint stay on the upright wall.
        Roof(.25f,4,32,(39,32),(44,37),(68,37),(73,32));
        Box(43,47,1,3,0,32);
        Box(65,69,1,3,0,32);
    }

    void HutchChimney()
    {
        const float x=25.5f,d=27.5f,rim=61.5f;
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
            var h=At(i+1,2.45f,2.1f,56);var k=At(i,2.45f,2.1f,56);
            var outward=(c+e)*.5f-P(x,d,rim);
            Quad(a,b,c,e,outward);
            Quad(e,c,f,g,Vector3.UnitZ);
            Quad(g,f,h,k,-outward);
            Tri(P(x,d,HutchTerrace),b,a,-Vector3.UnitZ);
            Tri(P(x,d,56),k,h,Vector3.UnitZ);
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
