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
        Design.MineCrate=>(16,12),Design.IceCrate=>(16,13),Design.SandCrate=>(16,11),
        Design.MineBarrel or Design.IceBarrel or Design.SandBarrel=>(16,12),
        Design.CavernBarrel=>(16,13),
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
                if(frameHeight==23)
                {
                    // One flat moss-covered face. The projecting half-log
                    // above it is separate from the painted plank seams.
                    Extrude(0,10,0,0,new[]{(0f,11f),(1f,11f),(15f,11f),(16f,11f)},
                        x=>x is 0 or 16?1.5f:0,x=>x is 0 or 16?8.5f:10);
                }
                else if(frameHeight==20)
                {
                    // The blue crate has three four-row lid boards.
                    // Its first vertical rail is atlas row 21.
                    Extrude(0,12,0,0,new[]{(0f,8f),(1f,8f),(15f,8f),(16f,8f)},
                        x=>x is 0 or 16?1.5f:0,x=>x is 0 or 16?10.5f:12);
                }
                else Crate(frameHeight==19?9.1f:11.1f);
                // The mossy crate has an eight-pixel half log running
                // north to south. Its lower half is buried in the lid.
                if(frameHeight==23)
                    Roof(.65f,10,9,Enumerable.Range(0,17).Select(i=>
                    {
                        float a=i*MathF.PI/16;
                        return (8-4*MathF.Cos(a),11+2*MathF.Sin(a));
                    }).ToArray());
                break;
            case Design.IceCrate:
            case Design.SandCrate:
                // The frost rolls over the light lip at row 22. The
                // upright course starts at 23. Both variants end at 28.
                float edge=shape==Design.IceCrate?6:8;
                Extrude(0,19-edge,0,0,new[]{(0f,edge),(1f,edge),(15f,edge),(16f,edge)},
                    x=>x is 0 or 16?1.5f:0,x=>19-edge-(x is 0 or 16?1.5f:0));
                break;
            case Design.MineBarrel:
                // The two wide dark lines are paint, not projecting hoops.
                BarrelFoot();
                Turn(8,4.35f,8,4.35f,32,(3.3f,1),(18.35f,1),(18.35f,.8f),(16.55f,.75f));
                break;
            case Design.IceBarrel:Barrel(16.7f,1.25f,.77f);break;
            case Design.SandBarrel:
                // Solid sand reaches the upper rim. The base tapers to
                // the six opaque pixels at the bottom of the frame.
                SandTub();
                break;
            case Design.CavernBarrel:
                // The full width persists from row 8 through 22. Seat
                // the staves at row 29 and the outer rim at rows 5..17.
                RoundedStock(6.5f,12,true);
                break;
            case Design.UprightTimber:
                // The native crop is 12 x 20. The bark is as wide as
                // the cut surface, including the two lower corners.
                RoundedStock(4.5f,Max(1,frameHeight-9),false);
                break;
            case Design.SawnLog:Log();break;
            case Design.StoneHeap:Stones();break;
        }
    }

    // A circular section loses the two shoulders of the cut grain.
    // A slightly squarer continuous arc matches the 8/10/12 log rows
    // and 8/12/14/16 barrel rows without adding false edge panels.
    void RoundedStock(float radius,float top,bool barrel)
    {
        const int sides=48;
        float Bend(float t)=>CopySign(Pow(Abs(t),barrel?.79f:.70f),t);
        Vector3 At(int i,float scale,float height)
        {
            var (s,c)=SinCos(i*Tau/sides);
            return P(8+8*scale*Bend(c),radius*(1+scale*Bend(s)),height);
        }
        for(int i=0;i<sides;i++)
        {
            var direction=At(i,1,0)-P(8,radius,0);
            var a=At(i,1,0);var b=At(i+1,1,0);
            var c=At(i,1,top);var d=At(i+1,1,top);
            if(barrel)
            {
                Vector3 Foot(int k,float z)
                {
                    var v=At(k,1,z);
                    return v with {X=8+(v.X-8)*.93f,Y=-radius+(v.Y+radius)*.97f};
                }
                a=Foot(i,0);b=Foot(i+1,0);
                var p=Foot(i,2);var q=Foot(i+1,2);
                Quad(a,b,q,p,direction);
                Quad(p,q,At(i+1,1,4),At(i,1,4),direction);
                Quad(At(i,1,4),At(i+1,1,4),d,c,direction);
                var e=At(i,.76f,top);var g=At(i+1,.76f,top);
                Quad(c,d,g,e,Vector3.UnitZ);
                c=At(i,.71f,top-1.3f);d=At(i+1,.71f,top-1.3f);
                Quad(c,d,g,e,-direction);
            }
            else Quad(a,b,d,c,direction);
            Tri(P(8,radius,c.Z),c,d,Vector3.UnitZ);
            Tri(P(8,radius,0),a,b,-Vector3.UnitZ);
        }
    }

    void Crate(float top)
    {
        const float front=.4f,back=9.6f;
        // Leave the grooves visible between the side boards and seat
        // the lid inside the edge rails of the crate.
        CornerBody(.52f,15.48f,front,back,.55f,top-1.3f,1.85f,1.2f,3,.9f);
        Box(1,15,0,9.3f,0,1.4f);
        Box(1.1f,14.9f,1.15f,8.85f,top-1.65f,top-.84f);

        const float post=1.85f;
        foreach(float rail in new[]{.46f,15.54f-post})
        {
            Box(rail,rail+post,front,back,.4f,top-.4f);
            Box(rail,rail+post,.14f,1.55f,.5f,top);
            Box(rail,rail+post,8.45f,9.89f,.2f,top-.55f);
        }
        foreach(float edge in new[]{.14f,8.65f})
        {
            const float z=1.15f;
            const float middleInset=.38f;
            Box(.65f,15.35f,edge,edge+1.25f,top-z,top);
            for(int course=0;course<3;course++)
            {
                float start=1.28f+(top-1.85f)*course/3;
                float end=start+(top-1.85f)/3-.49f;
                float inset=course==1?middleInset:0;
                Box(1.92f,14.08f,edge+inset,edge+1.21f-inset,start,end);
            }
        }
    }

    // Rim spans rows 3..14 in the tile. Its back arc follows the same
    // four-pixel sweep as the mine barrel. The ochre front starts lower.
    void SandTub()
    {
        Vector3 Ring(int i,int level)
        {
            float angle=i*MathF.Tau/32;
            float x=MathF.Cos(angle),d=MathF.Sin(angle);
            return level switch {
                0=>P(8+6.9f*x,4.7f*(1+d),0),
                1=>P(8+8*x,4.35f*(1+d),3.3f),
                _=>P(8+8*x,7.65f+(d>0?4.35f:7.65f)*d,15)
            };
        }
        for(int i=0;i<32;i++)
        {
            var a=Ring(i,0);var b=Ring(i+1,0);
            var c=Ring(i,1);var d=Ring(i+1,1);
            var e=Ring(i,2);var f=Ring(i+1,2);
            var outward=c-P(8,4.35f,3.3f);
            Quad(a,b,d,c,outward);
            Quad(c,d,f,e,outward);
            Tri(P(8,6,15),e,f,Vector3.UnitZ);
            Tri(P(8,4.7f,0),b,a,-Vector3.UnitZ);
        }
    }

    void BarrelFoot()=>Turn(8,4.7f,6.9f,4.7f,32,(0,1),(3.5f,1));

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
