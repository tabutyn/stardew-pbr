using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // The hub is at (24,17) in the 64×128 native body frame.
    // The shaft reaches the blade plane one pixel ahead of the cap.
    const int MillHeight=128,MillHubRow=17,MillCapFront=7;
    const float MillFootHeight=2.25f,MillWallTop=46;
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
        // Wood ends at row 121. Front depth 3.75 + foot rise 2.25
        // puts the first pale stone at 122. These are continuous
        // vertical boards. Only the actual doorway has a threshold.
        MillWall();

        // The carved band has a lower front edge, then a short overhanging
        // shelf. The roof meets it at the native full-width shoulder.
        var eave=MillOutline(23,2.5f,30.5f,8,8,16.8f);
        var soffit=MillOutline(22,3.75f,29.25f,7,8,14);
        var neck=MillOutline(9,MillCapFront,20,2,3,3);
        // The painted horizontal boards run continuously to the two
        // outer columns. Keep the taper in X, without a second bevel
        // cutting diagonally through the face at x12 and x35.
        var roofTip=MillOutline(9.25f,MillCapFront,20,.75f,3,3);
        MillCourses((soffit,44),(eave,47),(eave,49));
        // At x20 the gold band at rows 70..75 is a walk-back in
        // depth between two upright courses, before the roof slope.
        var upper=MillOutline(21.5f,8,29,.75f,7,12);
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
        // Round the rear of the opening into the sill with a quarter circle.
        var fillet=Enumerable.Range(0,9).Select(i=>{
            float a=i*MathF.PI/16;
            return (inner-2.5f+2.5f*MathF.Sin(a),9.5f-2.5f*MathF.Cos(a));
        }).ToArray();
        Across(17,31,7,fillet);
        var arch=Enumerable.Range(0,15).Select(i=>{
            float a=i*MathF.PI/14;
            return (X:24-7*MathF.Cos(a),Z:17.5f+3*MathF.Sin(a));
        }).ToArray();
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
        // The wall at x39..47 has depth x-35.25. Outward is +X,+Y,
        // across is +X,-Y. Move the bed and both lips together along
        // that normal, ending at the pale diagonal over the bin.
        var outward=new Vector3(1,1,0);
        var across=new Vector3(1,-1,0);
        Vector3 At(float run,float u,float z)=>P(42.5f,7.25f,z)+outward*run+across*u;
        void Plank(float left,float right,float bottom,float top)
        {
            const float end=5.5f;
            var a=At(0,left,bottom);var b=At(0,right,bottom);
            var c=At(end,right,bottom);var d=At(end,left,bottom);
            var up=Vector3.UnitZ*(top-bottom);
            Quad(a,b,c,d,-Vector3.UnitZ);
            Quad(a+up,b+up,c+up,d+up,Vector3.UnitZ);
            Quad(a,b,b+up,a+up,-outward);
            Quad(d,c,c+up,d+up,outward);
            Quad(a,d,d+up,a+up,-across);
            Quad(b,c,c+up,b+up,across);
        }
        Plank(-2.5f,2.5f,22,23.5f);
        Plank(-2.5f,-1.45f,23.5f,25.25f);
        Plank(1.45f,2.5f,23.5f,25.25f);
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
