using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal static class MinePropArt
{
    internal static Design Frame(int index)=>index switch {
        35=>Design.UprightTimber,46=>Design.SawnLog,78=>Design.StoneHeap,
        118 or 122=>Design.MineBarrel,120=>Design.IceBarrel,
        124=>Design.SandBarrel,262=>Design.CavernBarrel,
        119 or 123 or 263=>Design.MineCrate,121=>Design.IceCrate,125=>Design.SandCrate,
        _=>Design.None
    };

    internal static bool Model(Design shape)=>Shell(shape).Width>0;

    internal static (int Width,int Depth) Shell(Design shape)=>shape switch {
        Design.MineCrate or Design.IceCrate or Design.SandCrate=>(16,10),
        Design.MineBarrel or Design.IceBarrel or Design.SandBarrel or Design.CavernBarrel=>(16,12),
        Design.UprightTimber=>(16,9),Design.SawnLog=>(16,12),Design.StoneHeap=>(16,11),
        _=>default
    };

    // Cavern variants have opaque slime highlights at alpha 253,
    // and all variants share softer paint underneath their feet.
    internal static bool Solid(byte alpha)=>alpha>=248;
}

internal sealed partial class Builder
{
    void MineProp(Design shape,int frameHeight)
    {
        switch(shape)
        {
            case Design.MineCrate:
                // The green crate shares the plank layout but its moss
                // projects two rows above the raised rear board.
                bool moss=frameHeight==23;
                Crate(frameHeight==19?9.1f:11.1f,false,false);
                if(moss)CornerBody(4,12,6,10,10.5f,13,1.9f,2,2);
                break;
            case Design.IceCrate:Crate(11.65f,true,false);break;
            case Design.SandCrate:Crate(9.1f,false,true);break;
            case Design.MineBarrel:FullBarrel(1.8f);break;
            case Design.IceBarrel:Barrel(16.7f,1.25f,.77f);break;
            case Design.SandBarrel:FullBarrel(.78f);break;
            case Design.CavernBarrel:Barrel(15.9f,2.15f,1.18f);break;
            case Design.UprightTimber:
                Turn(8,4.4f,7.45f,4.3f,18,(0,.93f),(1.1f,1.0f),(3.4f,.94f),
                    (10.3f,.92f),(12.3f,.97f),(13.2f,.91f),(13.65f,.83f),(13.65f,.63f),(13.4f,.59f));
                break;
            case Design.SawnLog:Log();break;
            case Design.StoneHeap:Stones();break;
        }
    }

    void Crate(float top,bool ice,bool sand)
    {
        const float front=.4f,back=9.6f;
        // Leave the grooves visible between the side boards and seat
        // the lid inside the edge rails of the crate.
        CornerBody(.52f,15.48f,front,back,.55f,top-1.3f,1.85f,1.2f,3,.9f);
        Box(1,15,0,9.3f,0,1.4f);
        Box(1.1f,14.9f,1.15f,8.85f,top-1.65f,top-(sand?.20f:.84f));

        float post=ice?2.3f:1.85f;
        foreach(float rail in new[]{.46f,15.54f-post})
        {
            Box(rail,rail+post,front,back,.4f,top-.4f);
            Box(rail,rail+post,.14f,1.55f,.5f,top);
            Box(rail,rail+post,8.45f,9.89f,.2f,top-.55f);
        }
        foreach(float edge in new[]{.14f,8.65f})
        {
            float z=ice?1.55f:1.15f;
            float middleInset=ice || sand?.17f:.38f;
            Box(.65f,15.35f,edge,edge+1.25f,top-z,top);
            for(int course=0;course<3;course++)
            {
                float start=1.28f+(top-1.85f)*course/3;
                float end=start+(top-1.85f)/3-.49f;
                float inset=course==1?middleInset:0;
                Box(1.92f,14.08f,edge+inset,edge+1.21f-inset,start,end);
            }
        }
        if(sand)
        {
            // Short lateral slats stay just proud of the sun-baked lid.
            Box(2.3f,13.7f,2.65f,3.28f,top-.4f,top-.03f);
            Box(2.3f,13.7f,6.65f,7.25f,top-.4f,top-.03f);
        }
    }

    void FullBarrel(float inset)
    {
        // Full-width staves between the hoops. Only the center
        // six pixels touch the floor. The cap closes the rear arc.
        Turn(8,4.7f,6.9f,4.7f,32,(0,1),(3.5f,1));
        Turn(8,4.35f,8,4.35f,32,(3.3f,1),(4.4f,1),(4.65f,.97f),
            (11.8f,.97f),(12.1f,1),(13.1f,1),(13.35f,.97f),
            (18.35f,1),(18.35f,.80f),(18.35f-inset,.75f));
    }

    void Barrel(float top,float inset,float band)
    {
        float lower=3.04f,upper=top-4.85f;
        // The ends taper, the two hoops stand proud of the staves,
        // and the enclosed top sits below the actual rim.
        Turn(8,6,7.98f,5.91f,24,(0,.76f),(1.08f,.87f),(lower,.93f),
            (lower+.24f,.96f+band*.025f),(lower+1.35f,.96f+band*.025f),
            (lower+1.61f,.94f),(top*.55f,.975f),(upper,.95f),
            (upper+.25f,.98f+band*.015f),(upper+1.15f,.98f+band*.015f),
            (upper+1.37f,.94f),(top-.90f,.88f),(top,.85f),(top,.65f),
            (top-inset,.61f));
    }

    void Log()
    {
        const int sides=20;
        Vector3 Rim(int side,float depth,float radius)
        {
            float a=side*Tau/sides;
            return P(8+7.5f*radius*Cos(a),depth,Max(0,4.65f+5.25f*radius*Sin(a)));
        }
        for(int i=0;i<sides;i++)
        {
            var a=Rim(i,.8f,.93f);var b=Rim(i+1,.8f,.93f);
            var c=Rim(i+1,3.1f,1);var d=Rim(i,3.1f,1);
            var e=Rim(i+1,10.8f,.88f);var f=Rim(i,10.8f,.88f);
            var outward=new Vector3((a.X+b.X)*.5f-8,0,(a.Z+b.Z)*.5f-4.65f);
            Quad(a,b,c,d,outward);
            Quad(d,c,e,f,outward);
            Tri(P(8,.8f,4.65f),a,b,Vector3.UnitY);
            Tri(P(8,10.8f,4.65f),e,f,-Vector3.UnitY);
        }
    }

    void Stones()
    {
        Turn(7.7f,5.8f,6.9f,5.1f,11,(0,.69f),(1.95f,1),(5.6f,.94f),(8.5f,.67f),(10.15f,.38f));
        Turn(11.6f,3.2f,3.5f,2.75f,9,(0,.71f),(2.3f,1),(5.25f,.9f),(7.65f,.43f));
        Turn(4.15f,2.55f,3.6f,2.53f,9,(0,.74f),(2.1f,1),(4.1f,.79f),(5.3f,.40f));
        Turn(10.25f,7.4f,3.7f,3.48f,9,(4.8f,.58f),(7.45f,1),(10.05f,.92f),(12.75f,.59f),(13.45f,.23f));
        Turn(5.4f,6.6f,2.8f,2.65f,8,(5.25f,.63f),(8.4f,1),(10.85f,.7f),(12.75f,.29f));
    }
}
