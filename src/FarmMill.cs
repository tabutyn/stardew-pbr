using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The hub is at (24,17) in the 64×128 native body frame.
    // The shaft reaches the blade plane one pixel ahead of the cap.
    const int MillHeight=128,MillHubRow=17,MillCapFront=7;
    const float MillFootHeight=5,MillWallTop=46;
    internal static int MillPlane(float hubY)=>(int)MathF.Round(hubY)+MillHeight-MillHubRow-MillCapFront+1;
    internal static bool MillSail(float u,float v,float width,float height)=>
        Math.Abs(width-32)<.02f && Math.Abs(height-32)<.02f &&
        u>=63.98f && v>=-.02f && v<64;

    internal static bool MillFootShadow(int row,byte alpha)=>row is >=116 and <MillHeight && alpha<255;

    void FarmMill()
    {
        // The pale plinth stays horizontal. Its last opaque row is 126
        // across x10–37, then recedes by about one row per pixel at the ends.
        Vector2[] foot={new(10,1),new(38,1),new(48,12),new(48,23),
            new(39,31),new(9,31),new(0,23),new(0,12)};
        MillCourses((foot,0),(foot,MillFootHeight));
        var toe=MillOutline(24,2.75f,28,9,8,4);
        var sill=MillOutline(23,3.75f,29,8,8,5);
        MillCourses((toe,MillFootHeight),(toe,8.2f),(sill,10));

        MillWall();

        // The carved band has a lower front edge, then a short overhanging
        // shelf. The roof meets it at the native full-width shoulder.
        var eave=MillOutline(23,2.5f,30.5f,8,8,16.8f);
        var soffit=MillOutline(22,3.75f,29.25f,7,8,14);
        var neck=MillOutline(9,MillCapFront,20,2,3,3);
        var roofTip=MillOutline(9.25f,MillCapFront,20,2,3,3);
        MillCourses((soffit,44),(eave,47),(eave,49));
        // At x20 the gold band at rows 70..75 is a walk-back in
        // depth between two upright courses, before the roof slope.
        var upper=MillOutline(21.5f,8,29,7,7,12);
        MillCourses((eave,49),(eave,50),(upper,50),(upper,54),(roofTip,89));

        // The crown's first row is the rear edge of its narrow top. Its
        // straight front carries the hub and the small projecting axle.
        MillCourses((neck,88),(neck,107),
            (MillOutline(8,7.5f,19.5f,1.5f,2,2),109),
            (MillOutline(7,8.5f,19,1,2,2),109));
        const int hubZ=MillHeight-MillHubRow-(MillCapFront-1);
        Box(22.5f,25.5f,MillCapFront-1,MillCapFront+2,hubZ-1.5f,hubZ+1.5f);

        MillChute();
        MillBin();
    }

    void MillWall()
    {
        const float near=3.75f,inner=8;
        // Paint changes direction at x9 and 39. These are separate wall
        // planes. The dark patch x17–30 at rows 104–118 is a recess.
        (float X,float Z)[] left={(1,MillWallTop),(9,MillWallTop),(17,MillWallTop)};
        (float X,float Z)[] right={(31,MillWallTop),(39,MillWallTop),(47,MillWallTop)};
        float Front(float x)=>near+Math.Max(0,Math.Abs(x-24)-15);
        float Back(float x)=>30-Math.Max(0,Math.Abs(x-24)-15);
        Extrude(near,30,MillFootHeight,0,left,Front,Back);
        Extrude(near,30,MillFootHeight,0,right,Front,Back);
        Box(17,31,inner,30,MillFootHeight,MillWallTop);
        Box(17,31,near,inner,MillFootHeight,7);
        (float X,float Z)[] arch={(17,17.5f),(20,20.5f),(28,20.5f),(31,17.5f)};
        Extrude(near,inner,0,0,arch.Select(p=>(p.X,MillWallTop)).ToArray(),underside:arch);
    }

    static Vector2[] MillOutline(float half,float front,float back,float cut,float foreCut,float rearCut)
    {
        float left=24-half,right=24+half;
        return new[]{new Vector2(left+cut,front),new(right-cut,front),
            new(right,front+foreCut),new(right,back-rearCut),new(right-cut,back),
            new(left+cut,back),new(left,back-rearCut),new(left,front+foreCut)};
    }

    void MillCourses(params (Vector2[] Outline,float Z)[] courses)
    {
        var (bottom,low)=courses[0];
        var (top,high)=courses[^1];
        for(int i=0;i<bottom.Length;i++)
        {
            int j=(i+1)%bottom.Length;
            Vector3 At(Vector2 p,float z)=>P(p.X,p.Y,z);
            for(int k=1;k<courses.Length;k++)
            {
                var (a,z)=courses[k-1];var (b,rise)=courses[k];
                var side=At((a[i]+a[j])*.5f-new Vector2(24,16),0);
                Quad(At(a[i],z),At(a[j],z),At(b[j],rise),At(b[i],rise),z==rise?Vector3.UnitZ:side);
            }
            Tri(P(24,16,low),At(bottom[i],low),At(bottom[j],low),-Vector3.UnitZ);
            Tri(P(24,16,high),At(top[i],high),At(top[j],high),Vector3.UnitZ);
        }
    }

    void MillChute()
    {
        // The tan channel begins at x37, row94 and falls diagonally
        // toward the bin opening. Leave the dark channel between its lips.
        // The dark slot is x41–49, between two parallel raised edges.
        // Its floor descends into the opening and the outer lip steps
        // in towards the bin, leaving the underside clear.
        (float X,float Z)[] top={(37,24),(40,22),(42,20),(48,14),(50,12.5f),(51,12.25f)};
        float Near(float x)=>5+Math.Clamp(x-40,0,11)*.47f;
        float Far(float x)=>Near(x)+5;
        Extrude(5,10,0,1.5f,top,Near,Far);
        var lips=top.Select(p=>(p.X,p.Z+2)).ToArray();
        Extrude(3,5,0,4.5f,lips,x=>Near(x)-2,Near);
        Extrude(10,12,0,3.5f,lips,Far,x=>Far(x)+1.5f);
    }

    void MillBin()
    {
        // The bin roofline (x50–63 at row98) is the back rim of an open
        // trough. The front planks begin below its lower, nearer rim.
        Vector2[] outer={new(51,0),new(61,0),new(63,2.5f),new(64,4),new(64,18),
            new(50,18),new(47,16),new(47,12),new(49,2.25f)};
        var center=new Vector2(56,9);
        var inner=outer.Select(p=>center+(p-center)*new Vector2(.74f,.74f)).ToArray();
        for(int i=0;i<outer.Length;i++)
        {
            int j=(i+1)%outer.Length;
            Vector3 Along(Vector2 p,float z)=>P(p.X,p.Y,z);
            var a=outer[i];var b=outer[j];var c=inner[j];var d=inner[i];
            var side=Along((a+b)*.5f-center,0);
            // The two-row band at rows 112–113 is the front rim.
            // Keep the back rim at 98 and the floor below both rims.
            float Rim(Vector2 p)=>p.Y<=4?14:12;
            float za=Rim(a),zb=Rim(b);
            Quad(Along(a,0),Along(b,0),Along(b,zb),Along(a,za),side);
            Quad(Along(a,za),Along(b,zb),Along(c,zb),Along(d,za),Vector3.UnitZ);
            Quad(Along(d,2.5f),Along(c,2.5f),Along(c,zb),Along(d,za),-side);
            Tri(Along(center,2.5f),Along(d,2.5f),Along(c,2.5f),Vector3.UnitZ);
            Tri(Along(center,0),Along(a,0),Along(b,0),-Vector3.UnitZ);
        }
    }
}
