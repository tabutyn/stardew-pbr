using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool AuthoredMachine(Design design)=>MachineShell(design).Width>0;

    static (int Width,int Depth) MachineShell(Design design)=>design switch {
        Design.StandardFurnace=>(14,12), Design.Keg=>(16,12),
        Design.PreservesJar=>(16,15), Design.MayonnaiseMachine=>(14,11),
        Design.CheesePress=>(14,10), Design.Hive=>(16,10),
        Design.FarmTapper=>(11,7), Design.SeedMaker=>(14,8),
        Design.Textile=>(16,8), Design.RecyclingMachine=>(14,8),
        Design.OilMaker=>(14,8), Design.Dehydrator=>(16,10),
        Design.Smoker=>(15,12), _=>default
    };

    // Source-pixel profiles use the cropped sprite's lower edge as the
    // origin. A point at depth d and height z is painted d+z rows above it.
    void ReviewedMachine(Design design)
    {
        switch(design)
        {
            case Design.StandardFurnace:
                Turn(7,6,7,6,16,(0,.77f),(2,.96f),(14,1),(16,.93f));
                Box(1.5f,12.5f,.1f,3,3,15);
                break;
            case Design.Keg:
                KegBarrel();
                foreach(int x in new[]{.75f,12})
                {
                    Box(x,x+3.25f,0,3,0,9);
                    Box(x,x+3.25f,8,11,0,9);
                }
                Box(6,10,0,2,3,6);
                break;
            case Design.PreservesJar:
                Turn(8,7,7,6.4f,24,(0,.73f),(2,.9f),(7,1),(12,.98f));
                Turn(8,7,8,6.5f,24,(10.5f,.90f),(11.5f,1),(12.5f,1));
                break;
            case Design.MayonnaiseMachine:
                Turn(7,5.5f,7,5.5f,20,(0,.86f),(2,1),(12.5f,1),(14,.92f));
                Turn(7,5,3.6f,3.2f,16,(13,.98f),(17.8f,1),(17.8f,.62f),(15.7f,.62f));
                break;
            case Design.CheesePress:
                Turn(7,5,7,5,20,(0,.86f),(1.5f,1),(12,1),(13,.89f));
                Turn(7,4.8f,4.9f,4.1f,20,(12,1),(18.5f,1),(19.5f,.88f));
                Turn(7,4.5f,1.5f,1.35f,12,(18.5f,1),(23.2f,1));
                break;
            case Design.Hive:
                foreach(int x in new[]{1,12})
                {
                    Box(x,x+3,.5f,2.5f,0,7);
                    Box(x,x+3,7,9,0,7);
                }
                Box(1,15,.5f,9,6,14);
                // Follow the near gable first. The colored face below its
                // eaves is vertical and the two shingle slopes run back.
                Roof(.25f,9,13.5f,(0,14.5f),(8,22),(16,14.5f));
                break;
            case Design.FarmTapper:
                Turn(5.5f,3.5f,5.5f,3.5f,20,(0,.66f),(2,.9f),(10,1),(12,1));
                Turn(5.5f,3.5f,.85f,1,10,(11,1),(19,1));
                Eaves(1.25f,6.75f,2,(0,16.15f),(2.25f,18.25f),(8.75f,18.25f),(11,16.15f));
                break;
            case Design.SeedMaker:
                Box(.5f,13.5f,0,7.75f,0,11);
                Across(0,14,8,(0,11),(3,13),(7.75f,13));
                Turn(7,4,3.55f,2.9f,20,(12.5f,.86f),(14,1),(17.1f,1),(17.1f,.68f),(14.5f,.68f));
                break;
            case Design.Textile:
                Box(3,13,.25f,7.75f,0,5);
                Box(5.5f,10.5f,4.5f,7,5,13);
                LoomWheel();
                break;
            case Design.RecyclingMachine:
                Box(0,3,0,7.5f,0,4);
                Box(11,14,0,7.5f,0,4);
                Box(.75f,13.25f,.5f,7.5f,3,16);
                Across(0,14,14,(.5f,16),(2.75f,16.75f),(7,16.75f),(7.5f,16));
                break;
            case Design.OilMaker:
                Box(.5f,13.5f,0,7.75f,0,12);
                Turn(3.7f,2.4f,3.4f,2.4f,16,(8,1),(13,1),(15.25f,.58f));
                Turn(4.4f,3.5f,1.15f,1.1f,12,(13.5f,1),(18.35f,1));
                Turn(9.5f,3.5f,1.1f,1.05f,12,(9,1),(18.35f,1));
                Box(4,10,2.5f,4.5f,17.25f,18.35f);
                break;
            case Design.Dehydrator:
                Box(.5f,3.5f,0,9.5f,0,4);
                Box(12.5f,15.5f,0,9.5f,0,4);
                Box(.5f,15.5f,.5f,9.5f,2,18);
                Across(0,16,16,(.5f,18),(2.5f,21),(7.75f,21),(9.5f,18));
                break;
            case Design.Smoker:
                Box(.75f,14.25f,0,11.5f,0,19);
                Across(1,14,18,(0,19),(5,22),(10.5f,22),(11.5f,19));
                Box(4.5f,10.5f,5,9,21,23);
                break;
        }
    }

    void KegBarrel()
    {
        const int steps=20;
        (float Depth,float Scale)[] rings={(.8f,.86f),(2,.95f),(5,1),(8,1),(10,.95f),(11.25f,.86f)};
        Vector3 Rim(int ring,int step)
        {
            var (d,scale)=rings[ring];
            float angle=MathF.Tau*step/steps;
            return P(8+8*scale*MathF.Cos(angle),d,12.7f+6.9f*scale*MathF.Sin(angle));
        }
        for(int step=0;step<steps;step++)
        {
            for(int ring=1;ring<rings.Length;ring++)
            {
                var a=Rim(ring-1,step);var b=Rim(ring-1,step+1);
                var c=Rim(ring,step+1);var d=Rim(ring,step);
                var radial=(a+b+c+d)*.25f;
                Quad(a,b,c,d,new Vector3(radial.X-8,0,radial.Z-12.7f));
            }
            int last=rings.Length-1;
            Tri(P(8,rings[0].Depth,12.7f),Rim(0,step),Rim(0,step+1),Vector3.UnitY);
            Tri(P(8,rings[last].Depth,12.7f),Rim(last,step),Rim(last,step+1),-Vector3.UnitY);
        }
    }

    void LoomWheel()
    {
        const int steps=24;
        const float z=12.75f,front=1.5f,back=4.1f,outer=7.25f,inner=5.65f;
        Vector3 Rim(int step,float d,float radius)
        {
            float a=MathF.Tau*step/steps;
            return P(8+radius*MathF.Cos(a),d,z+radius*MathF.Sin(a));
        }
        for(int step=0;step<steps;step++)
        {
            var a=Rim(step,front,outer);var b=Rim(step+1,front,outer);
            var c=Rim(step+1,back,outer);var d=Rim(step,back,outer);
            var e=Rim(step,front,inner);var f=Rim(step+1,front,inner);
            var g=Rim(step+1,back,inner);var h=Rim(step,back,inner);
            var radial=(a+b)*.5f-P(8,front,z);
            Quad(a,b,c,d,radial);Quad(e,f,g,h,-radial);
            Quad(a,b,f,e,Vector3.UnitY);Quad(d,c,g,h,-Vector3.UnitY);
        }
        Box(6.65f,9.35f,1.25f,5,11.4f,14.1f);
        for(int i=0;i<4;i++)
        {
            float angle=MathF.PI*(.15f+.5f*i);
            int first=faces.Count;
            Box(8,14,front+.2f,back-.2f,z-.65f,z+.65f);
            Vector3 Rotate(Vector3 p)
            {
                float x=p.X-8,dz=p.Z-z;
                return new(8+x*MathF.Cos(angle)-dz*MathF.Sin(angle),p.Y,
                    z+x*MathF.Sin(angle)+dz*MathF.Cos(angle));
            }
            for(int j=first;j<faces.Count;j++)
            {
                var (a,b,c,n)=faces[j];
                faces[j]=(Rotate(a),Rotate(b),Rotate(c),Rotate(P(8,0,z)+n)-P(8,0,z));
            }
        }
    }
}
