using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal const int HutWidth=48,HutHeight=64,HutDepth=32;

    // The first three atlas slots have open doors. In winter only
    // substitute the last exhibit, so the others keep their note anchors.
    internal const int HutCount=3,HutStride=HutWidth+16;
    internal static int HutReviewU(int index,bool winter)=>
        (winter && index==HutCount-1?3:index)*HutWidth;

    internal static bool HutFrame(string texture,float u,float v,float width,float height)
    {
        float frame=MathF.Round(u/HutWidth);
        return texture=="buildings/junimo hut" && frame is >=0 and <4 &&
            MathF.Abs(u-frame*HutWidth)<.02f && MathF.Abs(v)<.02f &&
            MathF.Abs(width-HutWidth)<.02f && MathF.Abs(height-HutHeight)<.02f;
    }

    // The ground shadow and the darkness inside the empty entrance are
    // translucent. The leaves themselves also have alpha 253 in spring.
    internal static bool HutFloorInk(int row,byte alpha)=>row>=47 && alpha<250;

    static readonly Vector2[] hutFoot={
        new(0,8.55f),new(3,5),new(7,2.45f),new(10,1.35f),new(17,1.05f),
        new(19,1.05f),new(29,1.05f),new(31,1.05f),new(38,1.4f),new(41,2.5f),
        new(45,5),new(48,8.55f),new(46.5f,16),new(42,23),new(36,27.5f),
        new(24,29.5f),new(12,27.5f),new(6,23),new(1.5f,16)
    };

    void JunimoHut(bool closed)
    {
        HutWalls(closed);
        HutCanopy();
    }

    void HutWalls(bool closed)
    {
        // Plan facets follow the angled ends of the painted logs. The
        // six pixels either side of the entry sit on a straight front.
        var center=new Vector2(24,15);
        Vector3 At(int i,bool inner,float z)
        {
            var p=hutFoot[i];
            // The outer buttresses widen near the ground, then draw
            // inward below the leaves. The sides of the arch stay plumb.
            float lean=Math.Clamp((z-5)*.78f,0,4)*Math.Clamp((16-MathF.Min(p.X,HutWidth-p.X))/16,0,1);
            p.X+=p.X<center.X?lean:-lean;
            if(inner)
            {
                p=Vector2.Lerp(p,center,.16f);
                if(i is >=4 and <=7)p.X=hutFoot[i].X;
            }
            return P(p.X,p.Y,z);
        }
        const float wallTop=21;
        float Arch(int i)=>i is 5 or 6?11.8f:9.8f;
        for(int i=0;i<hutFoot.Length;i++)
        {
            int j=(i+1)%hutFoot.Length;
            bool opening=i is >=4 and <7;
            float lowA=opening?Arch(i):0,lowB=opening?Arch(j):0;
            // Both shells, including the lintel underside, participate
            // in shadow intervals. Keep the room behind the arch clear.
            var outwards=At(i,false,0)+At(j,false,0)-2*P(center.X,center.Y,0);
            var a=At(i,false,lowA);var b=At(j,false,lowB);
            var c=At(i,true,lowA);var d=At(j,true,lowB);
            var u=At(i,false,wallTop);var v=At(j,false,wallTop);
            var s=At(i,true,wallTop);var t=At(j,true,wallTop);
            const float toeTop=5;
            if(opening)
            {
                Quad(a,b,v,u,outwards);
                Quad(c,s,t,d,-outwards);
            }
            else
            {
                var e=At(i,false,toeTop);var f=At(j,false,toeTop);
                var g=At(i,true,toeTop);var h=At(j,true,toeTop);
                Quad(a,b,f,e,outwards);
                Quad(e,f,v,u,outwards);
                Quad(c,g,h,d,-outwards);
                Quad(g,s,t,h,-outwards);
            }
            Quad(u,v,t,s,Vector3.UnitZ);
            Quad(a,c,d,b,-Vector3.UnitZ);
        }
        foreach(int i in new[]{4,7})
        {
            var a=At(i,false,0);var b=At(i,true,0);
            Quad(a,b,b with {Z=Arch(i)},a with {Z=Arch(i)},i==4?Vector3.UnitX:-Vector3.UnitX);
        }
        if(closed)
        {
            // Winter paints a solid wooden panel in the otherwise open
            // arch. Reuse the measured opening shape for its top edge.
            var panel=Enumerable.Range(4,4).Select(i=>(hutFoot[i].X,Arch(i))).ToArray();
            Roof(1.35f,2.55f,0,panel);
        }
    }

    void HutCanopy()
    {
        // The three front leaves reach row 42. The widest left/right
        // leaves project at rows 25–27 because they sit farther back.
        // The rear band stays behind that lip and curls up to the crown.
        Vector3[] lip={
            P(24,1.1f,20.8f),P(17,1.2f,20.5f),P(13,2.4f,23.1f),
            P(9,4.1f,23.8f),P(4,6.5f,22.9f),P(2.2f,9.6f,23.4f),
            P(0,13.3f,23.55f),P(1.5f,17.2f,22),P(5.4f,19.8f,21.8f),
            P(8.3f,22.4f,21.3f),P(12,25.9f,20.9f),P(18,29,20),
            P(25,31.5f,20),P(33,29.1f,20.6f),P(40.2f,24.75f,20.8f),
            P(43.4f,21.3f,21.3f),P(46.2f,17.7f,22.15f),
            P(48,13.85f,24.05f),P(45.5f,8.7f,24.15f),P(43,5.7f,23.2f),
            P(38,4,23.7f),P(32,1.65f,20.85f),P(28,2,23.6f)
        };
        var hip=P(25.1f,17.5f,23);
        var crown=P(24.7f,18.25f,41.2f);
        Vector3 Mid(Vector3 edge)=>Vector3.Lerp(edge,crown,.34f) with {Z=edge.Z+10};
        Vector3 Rise(Vector3 edge)=>Vector3.Lerp(edge,crown,.62f) with {Z=37.55f};
        for(int i=0;i<lip.Length;i++)
        {
            int j=(i+1)%lip.Length;
            var a=lip[i];var b=lip[j];
            var c=Mid(a);var d=Mid(b);var e=Rise(a);var f=Rise(b);
            Tri(hip,b,a,-Vector3.UnitZ);
            Quad(a,b,d,c,Vector3.UnitZ);
            Quad(c,d,f,e,Vector3.UnitZ);
            Tri(e,f,crown,Vector3.UnitZ);
        }
        // The small woody knot on the crown has its own rounded sides.
        // Its crest sits under atlas columns 19–29, above the upper leaves.
        Turn(24.6f,18.5f,6.35f,2.9f,12,(36.9f,.72f),(39.6f,1),(41.9f,.69f),(42.55f,.17f));
        Turn(25,19.15f,1.4f,1.05f,8,(41.55f,.67f),(42.6f,1),(43.0f,.37f));
        // The little paired shoots are attached to the knot. They sit
        // at different depths and do not form a horizontal roof ledge.
        Turn(19.0f,17.1f,2.65f,2.1f,8,(37.7f,.55f),(39.25f,1),(40.1f,.68f));
        Turn(31.2f,18.1f,4.15f,2.15f,10,(36.5f,.46f),(38.8f,1),(40.1f,.61f));

        // The native tips break the outline above each side of the crown
        // and midway down the eave. Each point specifies the painted row
        // and a setback so the draped leaf has real thickness and pitch.
        HutLeaf((20,18,21),(13,10.4f,24),(8.3f,14.4f,22.7f),(13,17.3f,20.7f));
        HutLeaf((33,19,23),(35.3f,12.15f,23.2f),(41.8f,12.4f,23.9f),(39.75f,17.6f,23.7f));
        HutLeaf((7.9f,32.5f,11),(3.5f,35,8.8f),(1.05f,37.8f,9.35f),(8.75f,38.5f,6.35f));
        HutLeaf((41.5f,28.8f,12.5f),(46.4f,30.7f,12.4f),(47.2f,37.5f,10.1f),(42.3f,38.8f,7.7f));
    }

    void HutLeaf((float X,float Row,float D) stem,(float X,float Row,float D) left,
        (float X,float Row,float D) tip,(float X,float Row,float D) right)
    {
        static Vector3 At((float X,float Row,float D) p)=>P(p.X,p.D,HutHeight-p.Row-p.D);
        var a=At(stem);var b=At(left);var c=At(tip);var d=At(right);
        var back=(a+b+c+d)/4-Vector3.UnitZ*.8f;
        var crest=back+Vector3.UnitZ*1.45f;
        Tri(a,b,crest,Vector3.UnitZ);Tri(b,c,crest,Vector3.UnitZ);
        Tri(c,d,crest,Vector3.UnitZ);Tri(d,a,crest,Vector3.UnitZ);
        Tri(a,back,b,-Vector3.UnitZ);Tri(b,back,c,-Vector3.UnitZ);
        Tri(c,back,d,-Vector3.UnitZ);Tri(d,back,a,-Vector3.UnitZ);
    }
}
